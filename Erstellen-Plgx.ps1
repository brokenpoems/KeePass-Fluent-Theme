# KeePass Fluent Theme - PLGX erstellen
# Packt den Quellcode in eine PLGX-Datei; KeePass kompiliert sie beim Laden selbst.
# Aufruf: powershell -NoProfile -ExecutionPolicy Bypass -File Erstellen-Plgx.ps1
# Optional: -KeePassExe "C:\Pfad\KeePass.exe" -Version "1.47.2026.1203"

param(
	[string]$KeePassExe = '',
	[string]$Version = ''
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$name = 'FluentTheme'
$srcDir = Join-Path $root 'Quellcode'
$resDir = Join-Path $root 'Resources'
$binDir = Join-Path $root 'Bin'
$stageRoot = Join-Path $binDir '_PlgxSrc'
$stage = Join-Path $stageRoot $name
$plgx = Join-Path $binDir ($name + '.plgx')

# KeePass finden (Installationsordner oder -KeePassExe)
if([string]::IsNullOrEmpty($KeePassExe)) {
	$candidates = @(
		(Join-Path $env:ProgramFiles 'KeePass Password Safe 2\KeePass.exe'),
		(Join-Path ${env:ProgramFiles(x86)} 'KeePass Password Safe 2\KeePass.exe'),
		(Join-Path ${env:ProgramFiles(x86)} 'KeePass\KeePass.exe'),
		(Join-Path $env:ProgramFiles 'KeePass\KeePass.exe')
	)
	foreach($c in $candidates) {
		if(Test-Path -LiteralPath $c) { $KeePassExe = $c; break }
	}
}
if([string]::IsNullOrEmpty($KeePassExe) -or -not (Test-Path -LiteralPath $KeePassExe)) {
	throw 'KeePass.exe nicht gefunden. Bitte -KeePassExe "C:\...\KeePass.exe" angeben.'
}

# Version: -Version hat Vorrang, sonst keepass.version.
# "Fluent Theme:" = kurze Nummer (Haupt.Neben, fuer KeePass und die Anzeige),
# "Fluent Theme Build:" = volle Nummer (Assembly- und Produktversion).
$shortVersion = ''
$buildVersion = $Version.Trim()
if([string]::IsNullOrEmpty($buildVersion)) {
	$versionFile = Join-Path $root 'keepass.version'
	if(Test-Path -LiteralPath $versionFile) {
		foreach($line in Get-Content -LiteralPath $versionFile) {
			if($line -match '^Fluent Theme:(.+)$') { $shortVersion = $Matches[1].Trim() }
			elseif($line -match '^Fluent Theme Build:(.+)$') { $buildVersion = $Matches[1].Trim() }
		}
	}
}
elseif($buildVersion -match '^\d+\.\d+$') {
	$shortVersion = $buildVersion
	$buildVersion = ''
}
if([string]::IsNullOrEmpty($buildVersion)) {
	$buildVersion = $shortVersion + '.0.0'
}
if([string]::IsNullOrEmpty($shortVersion)) {
	$shortVersion = ($buildVersion -split '\.')[0] + '.' + ($buildVersion -split '\.')[1]
}
if(($buildVersion -notmatch '^\d+(\.\d+){1,3}$') -or ($shortVersion -notmatch '^\d+\.\d+$')) {
	throw "Ungueltige Version: kurz '$shortVersion', Build '$buildVersion'"
}

Write-Host "KeePass:  $KeePassExe"
Write-Host "Version:  $shortVersion (Build $buildVersion)"
Write-Host "Ziel:     $plgx"

# Staging-Ordner neu aufbauen (nur Quellcode und Ressourcen, keine DLLs)
if(Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null

Copy-Item -Path (Join-Path $srcDir '*.cs') -Destination $stage -Force
Copy-Item -LiteralPath (Join-Path $resDir 'GS-Logo.png') -Destination $stage -Force
Copy-Item -LiteralPath (Join-Path $resDir 'FluentTheme.ico') -Destination $stage -Force

# VersionInfo.cs wie in Erstellen.bat erzeugen
$versionInfo = @(
	'[assembly: System.Reflection.AssemblyVersion("' + $buildVersion + '")]',
	'[assembly: System.Reflection.AssemblyFileVersion("' + $shortVersion + '")]',
	'[assembly: System.Reflection.AssemblyInformationalVersion("' + $buildVersion + '")]',
	'namespace FluentTheme { public static partial class AppInfo { public const string Version = "' + $buildVersion + '"; } }'
)
Set-Content -LiteralPath (Join-Path $stage 'VersionInfo.cs') -Value $versionInfo -Encoding UTF8

# Projektdatei erzeugen: KeePass liest Compile-, Reference- und EmbeddedResource-Eintraege daraus
$compile = (Get-ChildItem -LiteralPath $stage -Filter '*.cs' | Sort-Object Name | ForEach-Object {
	'    <Compile Include="' + $_.Name + '" />'
}) -join "`r`n"

$csprojTemplate = @'
<?xml version="1.0" encoding="utf-8"?>
<Project ToolsVersion="4.0" DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <PropertyGroup>
    <Configuration Condition=" '$(Configuration)' == '' ">Release</Configuration>
    <Platform Condition=" '$(Platform)' == '' ">AnyCPU</Platform>
    <OutputType>Library</OutputType>
    <RootNamespace>FluentTheme</RootNamespace>
    <AssemblyName>FluentTheme</AssemblyName>
    <TargetFrameworkVersion>v4.0</TargetFrameworkVersion>
    <LangVersion>5</LangVersion>
    <Optimize>true</Optimize>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="Accessibility" />
    <Reference Include="System" />
    <Reference Include="System.Core" />
    <Reference Include="System.Drawing" />
    <Reference Include="System.Windows.Forms" />
    <Reference Include="KeePass">
      <HintPath>__KEEPASS__</HintPath>
    </Reference>
  </ItemGroup>
  <ItemGroup>
__COMPILE__
  </ItemGroup>
  <ItemGroup>
    <EmbeddedResource Include="GS-Logo.png">
      <LogicalName>GS-Logo.png</LogicalName>
    </EmbeddedResource>
    <EmbeddedResource Include="FluentTheme.ico">
      <LogicalName>FluentTheme.ico</LogicalName>
    </EmbeddedResource>
  </ItemGroup>
</Project>
'@

$csproj = $csprojTemplate.Replace('__KEEPASS__', $KeePassExe).Replace('__COMPILE__', $compile)
Set-Content -LiteralPath (Join-Path $stage ($name + '.csproj')) -Value $csproj -Encoding UTF8

# Nur die Projektverweise verwenden: csc.rsp kann fehlende PLGX-Verweise verdecken.
$csc = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
$refs = ([xml]$csproj).Project.ItemGroup.Reference | Where-Object { $_.Include } | ForEach-Object {
	if ($_.HintPath) { '/r:' + $_.HintPath } else { '/r:' + $_.Include + '.dll' }
}
$checkDll = Join-Path $stageRoot 'CompileCheck.dll'
try {
	& $csc /nologo /noconfig /target:library /codepage:65001 "/out:$checkDll" $refs "$stage\*.cs"
	if ($LASTEXITCODE -ne 0) { throw 'PLGX-Kompilierung fehlgeschlagen.' }
} finally {
	if (Test-Path -LiteralPath $checkDll) { Remove-Item -LiteralPath $checkDll -Force }
}

# PLGX erzeugen. Wichtig: Quellordner innerhalb des Projekts (nicht unter %TEMP%),
# sonst schreibt KeePass Pfade mit "..\" in die PLGX-Datei und die Pruefung beim Laden schlaegt fehl.
$created = Join-Path $stageRoot ($name + '.plgx')
if(Test-Path -LiteralPath $created) { Remove-Item -LiteralPath $created -Force }

$arguments = @(
	'--plgx-create', $stage,
	'--plgx-prereq-kp:2.62',
	'--plgx-prereq-net:4.0',
	'--plgx-prereq-os:Windows'
)
$process = Start-Process -FilePath $KeePassExe -ArgumentList $arguments -Wait -PassThru
if($process.ExitCode -ne 0) { throw "KeePass --plgx-create fehlgeschlagen (ExitCode $($process.ExitCode))." }
if(-not (Test-Path -LiteralPath $created)) { throw "PLGX wurde nicht erstellt: $created" }

# Sicherheitspruefung: keine nach aussen zeigenden relativen Pfade in der PLGX-Datei
$ascii = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($created))
if([regex]::IsMatch($ascii, '\.\.[\\/][\x20-\x7E]*?\.(cs|csproj|png|ico)')) {
	throw 'PLGX enthaelt ungueltige relative Pfade. Bitte den Quellordner innerhalb des Projekts verwenden.'
}

Move-Item -LiteralPath $created -Destination $plgx -Force
Remove-Item -LiteralPath $stage -Recurse -Force
if((Test-Path -LiteralPath $stageRoot) -and -not (Get-ChildItem -LiteralPath $stageRoot)) {
	Remove-Item -LiteralPath $stageRoot -Force
}

Write-Host ''
Write-Host ("Fertig: {0} ({1:N0} Bytes)" -f $plgx, (Get-Item -LiteralPath $plgx).Length)
Write-Host 'Installation: die PLGX-Datei in den Plugins-Ordner von KeePass kopieren.'
