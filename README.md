# KeePass Fluent Theme

**Deutsch** · [English version](README.en.md) · [中文版](README.zh.md)

<table>
  <tr>
    <td><img src="Screenshots/hell.png" alt="Hauptfenster, hell"></td>
    <td><img src="Screenshots/dunkel.png" alt="Hauptfenster, dunkel"></td>
  </tr>
  <tr>
    <td align="center">Hell</td>
    <td align="center">Dunkel</td>
  </tr>
</table>

Autor: Günther Schoder · [www.westmc002.de](https://www.westmc002.de)

Modernes Windows-11-Design für [KeePass 2.x](https://keepass.info/) – Hell/Dunkel, Windows-Akzentfarbe, Detailansicht mit Karten, Anzeige von TOTP-Einmalcodes und Ablauf-Hinweisen. Das gewohnte KeePass-Layout bleibt erhalten: Gruppenbaum links, Eintragsliste rechts, Detailansicht darunter.

Das Plugin spricht **Deutsch, Englisch, Französisch, brasilianisches Portugiesisch und vereinfachtes Chinesisch**: automatisch wie KeePass oder fest eingestellt unter **Extras › Fluent-Design › Sprache**. Weitere Sprachen kommen dazu, wenn jemand eine Übersetzung beisteuert – Angebote gern als [Issue](https://github.com/WestMc002/KeePass-Fluent-Theme/issues).

## Funktionen

- **Windows-11-Farben** im hellen und dunklen Modus – folgt Windows oder fest eingestellt
- **Windows-Akzentfarbe** oder eine eigene Akzentfarbe
- **Moderne Oberfläche:** Menüs mit abgerundeten Ecken, farbige Fluent-Symbole in der Symbolleiste (Normal, Groß oder Sehr groß), Registerkarten, schmale Scrollleisten, modernes Suchfeld mit Lupe, Meldungen und Tooltips im selben Design
- **Gruppenbaum und Eintragsliste** mit abgerundeter Auswahl, Akzentstreifen und Hover-Effekt; Zeilenhöhe einstellbar
- **Doppelklick auf einen Wert in der Detailansicht** bearbeitet ihn direkt (Titel, Benutzername, Passwort, URL, Notizen, eigene Felder); Enter speichert, Esc bricht ab – die Eintragsliste von KeePass bleibt unverändert
- **Ablauf-Hinweise:** rotes Badge „Abgelaufen“, oranges Badge „in x Tagen“ (Zeitspanne einstellbar); Durchstreichen abgelaufener Einträge abschaltbar
- **Detailansicht als Karten**
  - Anmeldedaten mit Kopieren-, Anzeigen- und Öffnen-Knöpfen und Passwortstärke
  - **Anzeige des Einmalcodes (TOTP)** mit Countdown und Kopieren-Knopf – liest die `TimeOtp-*`-Felder von KeePass, ein Feld `otp` im Format von KeePassXC/KeeOtp sowie die Felder `TOTP Seed`/`TOTP Settings` von KeeTrayTOTP (auch Steam-Guard-Codes). Eingerichtet wird die Zwei-Faktor-Anmeldung weiterhin in KeePass bzw. einem TOTP-Plugin; das Fluent Theme zeigt den Code nur an.
  - weitere Felder (z. B. „URL 2“), Links anklickbar
  - Notizen mit Kopieren-Knopf, lange Notizen aufklappbar
  - **Text markieren und einzeln kopieren** (Strg+C oder Rechtsklick) im Titel, in den Notizen, beim Benutzernamen und in den weiteren Feldern – nicht bei Passwörtern und geschützten Feldern
  - Anhänge per Klick öffnen oder speichern
  - auf Wunsch weitere Eigenschaften: zuletzt verwendet, Verwendungen, Versionen, UUID (kopierbar) und die Notizen der Gruppe
  - Tags anklickbar (zeigt alle Einträge mit diesem Tag)
- **„Kopiert“-Hinweis** mit der Zeit, nach der KeePass die Zwischenablage leert
- Angezeigtes Passwort wird nach einstellbarer Zeit **automatisch wieder verborgen**
- Höhe der Detailansicht passt sich **automatisch** an den Eintrag an
- **Kartenbreiten verstellbar:** Lücke zwischen den Karten mit der Maus ziehen; Doppelklick macht sie wieder gleich breit
- **Gestaltete KeePass-Dialoge:** Kopfbereich, Registerkarten, Inhalt auf einer Karte, einheitliche Eingabefelder mit Akzentlinie, Qualitätsbalken in Ampelfarben, Knöpfe – gilt für alle KeePass-Dialoge (Eintrag, Gruppe, Optionen, Passwort-Generator …), mit demselben Fensterrahmen wie das Hauptfenster; auch Registerkarten anderer Plugins werden gestaltet
- **Icons aus Ordner aktualisieren** (**Extras › Icon-Verwaltung**, bei geöffneter Datenbank): ersetzt benutzerdefinierte Icons durch gleichnamige Bilder aus einem Ordner (PNG, ICO, JPG, BMP, GIF). Eine Vorschau zeigt altes und neues Bild; geändert wird erst mit „Übernehmen“, gespeichert wird nicht automatisch. **Vorher ein Backup der Datenbank erstellen.** Mögliche Dubletten wie „GitHub1“ und Icons, die nur noch in Chronik oder Papierkorb vorkommen, werden nur ersetzt, wenn man sie selbst anhakt. Heißt die Datei anders („Benutzer 1“ statt „Benutzer“), lässt sie sich per Rechtsklick zuordnen; dort steht auch, welche Einträge und Gruppen das Icon verwenden.
- **Icon für mehrere Gruppen setzen** (**Extras › Icon-Verwaltung**, Menü **Gruppe** oder Rechtsklick im Gruppenbaum): weist ein eingebautes Symbol, ein vorhandenes eigenes Icon oder eine Bilddatei vielen Gruppen auf einmal zu, mit Suche und Filter. Einträge bleiben unberührt; ein neues Bild liegt nur einmal in der Datenbank. **Vorher ein Backup der Datenbank erstellen.**
- **Doppelte Icons zusammenführen** (**Extras › Icon-Verwaltung**): findet Icons mit gleichem Bild und legt sie auf eines zusammen. Einträge und Gruppen, auch in Chronik und Papierkorb, bekommen das Icon, das bleibt; die übrigen werden gelöscht. Nur ähnliche Icons (gleiches Motiv in anderer Größe, gleicher Name) sind Hinweise und werden nur zusammengeführt, wenn man sie selbst anhakt. **Vorher ein Backup der Datenbank erstellen und alle PCs abgleichen, die sie verwenden**, danach speichern und wieder abgleichen. Vor dem Löschen kommt eine Rückfrage.

Alle Einstellungen: **Extras › Fluent-Design**. Dort lässt sich das Design auch ausschalten (KeePass-Standard, nach einem Neustart von KeePass). Hält man beim Öffnen des Menüs die Umschalttaste gedrückt, erscheinen zusätzlich die **Entwickleroptionen** – Schalter zum Eingrenzen von Darstellungsproblemen, normalerweise nicht nötig.

## Installation

1. KeePass beenden.
2. `FluentTheme.dll` aus den [Releases](https://github.com/WestMc002/KeePass-Fluent-Theme/releases) in den Ordner `Plugins` von KeePass kopieren, z. B. `C:\Program Files (x86)\KeePass\Plugins` (Administratorrechte nötig).
3. KeePass starten.

Voraussetzungen: KeePass 2.62 oder neuer unter Windows 10 oder 11 (runde Ecken und einige Details nur unter Windows 11).

Updates: KeePass meldet neue Versionen unter **Hilfe › Nach Updates suchen** (Datei `keepass.version`).

## Selbst kompilieren

`Erstellen.bat` im Projektordner starten. Sie

- kompiliert mit dem C#-Compiler des .NET Framework 4 (keine weitere Software nötig),
- vergibt die Versionsnummer automatisch (Haupt.Neben.Jahr.MonatTag),
- sichert das Projekt unter `Backup`,
- kopiert die DLL in den Plugins-Ordner und startet KeePass neu.

Der KeePass-Pfad ist in der `Erstellen.bat` im Block „Einstellungen“ hinterlegt (`KPDIR`). Kompiliert wird gegen die älteste unterstützte KeePass-Version (`REFVER`, derzeit 2.62), weil KeePass ein Plugin nur lädt, wenn es gegen dieselbe oder eine ältere Version gebaut wurde. Dafür das portable ZIP genau dieser KeePass-Version nach `Design\KeePass-Portable` entpacken (`REFDIR`); dieselbe Kopie dient auch für die Screenshots.

## Screenshots

<table>
  <tr>
    <td><img src="Screenshots/details-hell.png" alt="Detailansicht, hell"></td>
    <td><img src="Screenshots/details-dunkel.png" alt="Detailansicht, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Detailansicht mit Einmalcode und „Kopiert“-Hinweis</td></tr>
  <tr>
    <td><img src="Screenshots/ablauf-hell.png" alt="Ablauf-Hinweise, hell"></td>
    <td><img src="Screenshots/ablauf-dunkel.png" alt="Ablauf-Hinweise, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Ablauf-Hinweise</td></tr>
  <tr>
    <td><img src="Screenshots/dialog-hell.png" alt="Eintrag bearbeiten, hell"></td>
    <td><img src="Screenshots/dialog-dunkel.png" alt="Eintrag bearbeiten, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Gestaltete Dialoge</td></tr>
  <tr>
    <td><img src="Screenshots/menue-hell.png" alt="Menü Fluent-Design, hell"></td>
    <td><img src="Screenshots/menue-dunkel.png" alt="Menü Fluent-Design, dunkel"></td>
  </tr>
  <tr><td colspan="2" align="center">Einstellungen (Extras › Fluent-Design)</td></tr>
</table>

Die Bilder zeigen die deutsche Oberfläche mit einer Demo-Datenbank.

## Projektaufbau

| Ordner / Datei | Inhalt |
|---|---|
| `Quellcode` | C#-Quellcode |
| `Resources` | eingebettete Ressourcen (Logo, Plugin-Icon) |
| `Screenshots` | Bilder für diese Seite (Demo-Datenbank) |
| `Erstellen.bat` | Build-Skript |
| `Liesmich.txt` / `ReadMe.txt` | Anleitung (Deutsch / Englisch) |
| `keepass.version` | Versionsdatei für die Update-Prüfung von KeePass |

## Dank

- bibi9907 – französische Übersetzung ([Issue #17](https://github.com/WestMc002/KeePass-Fluent-Theme/issues/17))
- Wanderlei Hüttel – brasilianisch-portugiesische Übersetzung ([Issue #14](https://github.com/WestMc002/KeePass-Fluent-Theme/issues/14))
- brokenpoems – chinesische Übersetzung und Unterstützung für KeeTrayTOTP und Steam Guard ([PR #15](https://github.com/WestMc002/KeePass-Fluent-Theme/pull/15))

## Lizenz

GNU General Public License v3.0 oder später – [LICENSE](LICENSE).

© 2026 Günther Schoder

**Ausnahme:** Das GS-Logo (`Resources/GS-Logo.png`) ist von der GPL ausgenommen. Alle Rechte vorbehalten; es darf nur zusammen mit diesem Plugin in unveränderter Form weitergegeben werden.

KeePass ist ein Projekt von Dominik Reichl. Dieses Plugin ist ein unabhängiges Projekt und nicht mit KeePass verbunden.

„Fluent“ bezieht sich auf den Gestaltungsstil von Windows 11. Dieses Projekt ist nicht mit Microsoft verbunden und wird nicht von Microsoft unterstützt; Windows ist eine Marke der Microsoft Corporation.
