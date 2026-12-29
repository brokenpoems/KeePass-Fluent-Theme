@ECHO OFF
SETLOCAL EnableExtensions
ECHO #######################################
ECHO #  Fluent Theme erstellen             #
ECHO #                                     #
ECHO #  Autor: Guenther Schoder            #
ECHO #         www.westmc002.de            #
ECHO #                                     #
ECHO #  Datum: 29.10.2026 / 28.12.2026     #
ECHO #######################################
ECHO.

CD /D "%~dp0"
SET "RESULT=0"
SET "OFFEN="

REM Nicht aus einer Sicherung starten (Backup\<Name> v<Version>\Erstellen.bat)
FOR %%I IN ("%CD%\..") DO IF /I "%%~nxI"=="Backup" GOTO :ERR_INBACKUP

REM Einstellungen (projektspezifisch)
REM MAJOR     = Hauptversion
REM NAME      = Programmname = Name der DLL ohne .dll (auch Backup-Ordner)
REM NAMESPACE = C#-Namespace, in dem die Klasse AppInfo liegt
REM SRCDIR    = Ordner mit allen .cs-Dateien (VersionInfo.cs wird dort erzeugt)
REM RESDIR    = Ordner mit GS-Logo.png und FluentTheme.ico (Icon des Plugins)
REM KPDIR     = KeePass-Programmordner (dorthin wird das Plugin kopiert)
REM REFVER    = aelteste unterstuetzte KeePass-Version. Gegen sie wird kompiliert:
REM             KeePass laedt ein Plugin nur, wenn es gegen dieselbe oder eine
REM             aeltere Version gebaut wurde. Gleiche Version im Workflow auf GitHub.
REM REFDIR    = portable KeePass-Kopie in genau dieser Version
REM EXTRAREFS = zusaetzliche Verweise (hier KeePass.exe aus REFDIR)
REM Abweichung von der Vorlage: Plugin-DLL in Bin statt EXE, kein Icon,
REM danach Kopie in den KeePass-Plugins-Ordner und Start von KeePass
SET "MAJOR=1"
SET "NAME=FluentTheme"
SET "NAMESPACE=FluentTheme"
SET "SRCDIR=Quellcode"
SET "RESDIR=Resources"
SET "KPDIR=C:\Program Files (x86)\KeePass"
SET "REFVER=2.62"
SET "REFDIR=Design\KeePass-Portable"
SET "EXTRAREFS="/r:%REFDIR%\KeePass.exe""
SET "DLL=Bin\%NAME%.dll"
REM Eigener Ordner statt eigenem Namen: Der Dateiname steht auch in der DLL
SET "NEWDIR=Bin\Neu"
SET "NEWDLL=%NEWDIR%\%NAME%.dll"

REM Administratorrechte fuer den KeePass-Plugins-Ordner anfordern
NET SESSION >NUL 2>&1
IF ERRORLEVEL 1 GOTO :ELEVATE

REM C#-Compiler aus dem .NET Framework 4 suchen
SET "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
IF NOT EXIST "%CSC%" SET "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
IF NOT EXIST "%CSC%" GOTO :ERR_CSC
IF NOT EXIST "%KPDIR%\KeePass.exe" GOTO :ERR_KEEPASS

REM Verweis zum Kompilieren: portable Kopie in der aeltesten unterstuetzten Version
IF NOT EXIST "%REFDIR%\KeePass.exe" GOTO :ERR_REF
powershell -NoProfile -Command "if(-not ((Get-Item -LiteralPath '%REFDIR%\KeePass.exe').VersionInfo.FileVersion -like '%REFVER%.*')){exit 1}"
IF ERRORLEVEL 1 GOTO :ERR_REFVER

REM KeePass muss beendet sein (sonst ist die Plugin-DLL gesperrt)
:WAITEXE
powershell -NoProfile -Command "if(Get-Process -Name 'KeePass' -ErrorAction SilentlyContinue){exit 1}"
IF NOT ERRORLEVEL 1 GOTO :VERSION
ECHO KeePass laeuft noch. Bitte beenden und dann eine Taste druecken.
PAUSE >NUL
GOTO :WAITEXE

:VERSION
REM Versionsnummer: Haupt.Neben.Jahr.MonatTag
REM Nebenversion = hoechste vorhandene (aktuelle DLL und Backup) + 1
SET "MINOR="
FOR /F "usebackq delims=" %%M IN (`powershell -NoProfile -Command "$m=0; if(Test-Path -LiteralPath '%DLL%'){ $v=(Get-Item -LiteralPath '%DLL%').VersionInfo.FileVersion; if($v -match '^(\d+)\.(\d+)' -and [int]$Matches[1] -eq %MAJOR%){ $m=[int]$Matches[2]+1 } }; if(Test-Path -LiteralPath 'Backup'){ foreach($f in Get-ChildItem -LiteralPath 'Backup'){ if($f.Name -match ' v(\d+)\.(\d+)\.' -and [int]$Matches[1] -eq %MAJOR% -and [int]$Matches[2] -ge $m){ $m=[int]$Matches[2]+1 } } }; $m"`) DO SET "MINOR=%%M"
IF "%MINOR%"=="" GOTO :ERR_VERSION
FOR /F "usebackq delims=" %%V IN (`powershell -NoProfile -Command "Get-Date -Format 'yyyy.MMdd'"`) DO SET "DATEVER=%%V"
SET "VER=%MAJOR%.%MINOR%.%DATEVER%"
SET "SHORTVER=%MAJOR%.%MINOR%"
ECHO KeePass-Ordner: %KPDIR%
ECHO Gebaut gegen:   KeePass %REFVER% (%REFDIR%)
ECHO Neue Version:   %VER%
ECHO.

REM Versionsdatei fuer den Compiler erzeugen
REM Dateiversion kurz (Haupt.Neben): KeePass zeigt sie unter "Installiert" und vergleicht sie
REM mit keepass.version. Die volle Nummer steht in Assembly- und Produktversion.
> "%SRCDIR%\VersionInfo.cs" ECHO [assembly: System.Reflection.AssemblyVersion("%VER%")]
>> "%SRCDIR%\VersionInfo.cs" ECHO [assembly: System.Reflection.AssemblyFileVersion("%SHORTVER%")]
>> "%SRCDIR%\VersionInfo.cs" ECHO [assembly: System.Reflection.AssemblyInformationalVersion("%VER%")]
>> "%SRCDIR%\VersionInfo.cs" ECHO namespace %NAMESPACE% { public static partial class AppInfo { public const string Version = "%VER%"; } }

REM Kompilieren (zuerst in eine neue Datei, die alte DLL bleibt bei Fehlern erhalten)
IF NOT EXIST "%NEWDIR%" MKDIR "%NEWDIR%"
IF EXIST "%NEWDLL%" DEL /F /Q "%NEWDLL%"
ECHO Kompiliere %DLL% ...
"%CSC%" /nologo /target:library /optimize+ /codepage:65001 "/out:%NEWDLL%" "/resource:%RESDIR%\GS-Logo.png,GS-Logo.png" "/resource:%RESDIR%\FluentTheme.ico,FluentTheme.ico" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll %EXTRAREFS% "%SRCDIR%\*.cs" > Erstellen.log 2>&1
SET "RESULT=%ERRORLEVEL%"
TYPE Erstellen.log
IF NOT "%RESULT%"=="0" GOTO :ERR_BUILD

REM Bisherige DLL sichern, falls ihre Version noch keinen Ordner in Backup hat
IF NOT EXIST "%DLL%" GOTO :INSTALL
SET "OLDVER="
FOR /F "usebackq delims=" %%O IN (`powershell -NoProfile -Command "(Get-Item -LiteralPath '%DLL%').VersionInfo.ProductVersion"`) DO SET "OLDVER=%%O"
IF "%OLDVER%"=="" SET "OLDVER=unbekannt"
SET "OLDDIR=Backup\%NAME% v%OLDVER%"
IF EXIST "%OLDDIR%\" GOTO :INSTALL
MKDIR "%OLDDIR%\Bin"
MOVE /Y "%DLL%" "%OLDDIR%\%DLL%" >NUL
IF ERRORLEVEL 1 GOTO :ERR_BACKUP
ECHO Backup der bisherigen DLL: %OLDDIR%

:INSTALL
MOVE /Y "%NEWDLL%" "%DLL%" >NUL
IF ERRORLEVEL 1 GOTO :ERR_INSTALL
RD "%NEWDIR%" 2>NUL
COLOR A0
ECHO Erfolgreich erstellt: %DLL% (Version %SHORTVER%, Build %VER%)

REM Projektspezifisch: Versionsdatei fuer die Update-Pruefung von KeePass (liegt auf GitHub)
REM Name vor dem Doppelpunkt = AssemblyTitle des Plugins. KeePass sieht nur die kurze Nummer
REM (1.47 ist neuer als 1.46.x und gilt bei 1.47.x als aktuell). Die zweite Zeile nennt die
REM volle Nummer fuer den Release-Workflow; KeePass ignoriert unbekannte Namen.
> "keepass.version" ECHO :
>> "keepass.version" ECHO Fluent Theme:%SHORTVER%
>> "keepass.version" ECHO Fluent Theme Build:%VER%
>> "keepass.version" ECHO :

REM Projektspezifisch: DLL in den KeePass-Plugins-Ordner kopieren
IF NOT EXIST "%KPDIR%\Plugins" MKDIR "%KPDIR%\Plugins"
COPY /Y "%DLL%" "%KPDIR%\Plugins\%NAME%.dll" >NUL
IF ERRORLEVEL 1 GOTO :ERR_COPY
ECHO Kopiert nach: %KPDIR%\Plugins\%NAME%.dll

REM Auswahl am Ende: ohne Antwort nach 10 Sekunden nur ein Testbau, bei /nopause immer.
REM Bilder fuer GitHub und Pruefung laufen in der Test-VM mit der DLL aus Bin, nicht mehr auf diesem PC.
REM Ein Paket gibt es hier nicht: Das ZIP baut der Workflow auf GitHub.
SET "VMTEST="
IF /I "%~1"=="/nopause" GOTO :NOVMTEST
ECHO.
ECHO   1  Nur Testbau
ECHO   2  Release: danach Bilder und Pruefung in der Test-VM
CHOICE /C 12 /T 10 /D 1 /N /M "Auswahl (nach 10 s automatisch 1): "
REM Scheitert die Auswahl selbst (Rueckgabe 255), nur ein Testbau
IF ERRORLEVEL 3 GOTO :NOVMTEST
IF ERRORLEVEL 2 SET "VMTEST=1"
:NOVMTEST

REM Sicherung: komplettes Projekt nach Backup\<Projekt> v<Version>
REM (ohne die portable KeePass-Kopie)
SET "BAKDIR=Backup\%NAME% v%VER%"
ECHO.
ECHO Sichere nach %BAKDIR% ...
ROBOCOPY "%CD%" "%CD%\%BAKDIR%" /E /XD "%CD%\Backup" "%CD%\%REFDIR%" "%CD%\%NEWDIR%" /XF "Erstellen.log" /R:1 /W:1 /NFL /NDL /NJH /NJS /NP >NUL
IF ERRORLEVEL 8 GOTO :ERR_SNAPSHOT
ECHO Gesichert.

REM Projektspezifisch: KeePass ueber den Explorer starten (ohne Administratorrechte)
ECHO KeePass wird gestartet ...
START "" explorer.exe "%KPDIR%\KeePass.exe"

REM Release: Test-VM ebenfalls ueber den Explorer starten, VMware soll keine Administratorrechte bekommen
IF NOT DEFINED VMTEST GOTO :Ende
SET "VMSTART=%~dp0..\Globale Vorgaben\Werkzeuge\Test-VM KeePass.bat"
IF NOT EXIST "%VMSTART%" GOTO :NOVM
ECHO.
ECHO Test-VM wird gestartet: Bilder und Pruefung laufen dort von selbst.
START "" explorer.exe "%VMSTART%"
GOTO :Ende

:NOVM
ECHO.
SET "OFFEN=1"& ECHO Hinweis: Test-VM KeePass.bat nicht gefunden. Die DLL ist fertig, Bilder und Pruefung fehlen noch.
GOTO :Ende

:ELEVATE
ECHO Administratorrechte werden angefordert ...
IF "%~1"=="" (
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
) ELSE (
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -ArgumentList '%~1' -Verb RunAs"
)
ENDLOCAL & EXIT /B 0

:ERR_INBACKUP
COLOR C0
SET "RESULT=1"
ECHO Fehler: Diese Erstellen.bat liegt in einer Sicherung - bitte die im Projektordner starten.
GOTO :Ende

:ERR_CSC
COLOR C0
SET "RESULT=1"
ECHO Fehler: csc.exe aus .NET Framework 4 wurde nicht gefunden.
GOTO :Ende

:ERR_KEEPASS
COLOR C0
SET "RESULT=1"
ECHO Fehler: KeePass.exe wurde nicht gefunden in %KPDIR%
GOTO :Ende

:ERR_REF
COLOR C0
SET "RESULT=1"
ECHO Fehler: Die portable KeePass-Kopie fehlt: %REFDIR%\KeePass.exe
ECHO Bitte KeePass %REFVER% (portables ZIP) dorthin entpacken.
GOTO :Ende

:ERR_REFVER
COLOR C0
SET "RESULT=1"
ECHO Fehler: In %REFDIR% liegt nicht KeePass %REFVER%.
ECHO Gegen diese Version wird kompiliert (aelteste unterstuetzte Version).
ECHO Bitte KeePass %REFVER% (portables ZIP) dorthin entpacken.
GOTO :Ende

:ERR_VERSION
COLOR C0
SET "RESULT=1"
ECHO Fehler: Die neue Versionsnummer konnte nicht ermittelt werden.
GOTO :Ende

:ERR_BUILD
COLOR C0
ECHO.
ECHO Fehler beim Kompilieren - siehe Erstellen.log
GOTO :Ende

:ERR_BACKUP
COLOR C0
SET "RESULT=1"
ECHO Fehler: Die alte DLL konnte nicht nach Backup verschoben werden.
IF EXIST "%NEWDLL%" DEL /F /Q "%NEWDLL%"
GOTO :Ende

:ERR_INSTALL
COLOR C0
SET "RESULT=1"
ECHO Fehler: Die neue DLL konnte nicht an ihren Platz verschoben werden.
ECHO Sie liegt als "%NEWDLL%" im Projektordner.
GOTO :Ende

:ERR_COPY
COLOR C0
SET "RESULT=1"
ECHO Fehler: Kopieren in den KeePass-Plugins-Ordner fehlgeschlagen.
GOTO :Ende

:ERR_SNAPSHOT
COLOR C0
SET "RESULT=1"
ECHO Sicherung fehlgeschlagen.

:Ende
ECHO.
REM Ohne Fehler und Hinweise schliesst sich das Fenster nach 10 Sekunden, sonst bleibt es offen
IF /I "%~1"=="/nopause" GOTO :Schluss
IF NOT "%RESULT%"=="0" SET "OFFEN=1"
IF DEFINED OFFEN PAUSE
IF DEFINED OFFEN GOTO :Schluss
ECHO Fertig. Dieses Fenster schliesst sich nach 10 Sekunden, mit einer Taste sofort.
"%SystemRoot%\System32\timeout.exe" /T 10 >NUL

:Schluss
ENDLOCAL & EXIT /B %RESULT%