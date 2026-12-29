# KeePass Fluent Theme

[Deutsche Fassung](README.md) · **English** · [中文版](README.zh.md)

<table>
  <tr>
    <td><img src="Screenshots/hell.png" alt="Main window, light mode"></td>
    <td><img src="Screenshots/dunkel.png" alt="Main window, dark mode"></td>
  </tr>
  <tr>
    <td align="center">Light</td>
    <td align="center">Dark</td>
  </tr>
</table>

Author: Günther Schoder · [www.westmc002.de](https://www.westmc002.de)

Modern Windows 11 look for [KeePass 2.x](https://keepass.info/) – light/dark mode, Windows accent color, entry details as cards, display of TOTP one-time codes and expiry hints. The familiar KeePass layout stays: group tree on the left, entry list on the right, entry details below.

The plugin speaks **German, English, French, Brazilian Portuguese and Simplified Chinese**: automatically like KeePass, or set permanently under **Tools › Fluent Design › Language**. More languages are added when someone contributes a translation – offers are welcome as an [issue](https://github.com/WestMc002/KeePass-Fluent-Theme/issues).

## Features

- **Windows 11 colors** in light and dark mode – follows Windows or fixed
- **Windows accent color** or a custom accent color
- **Modern interface:** menus with rounded corners, colored Fluent icons in the toolbar (Normal, Large or Extra large), tabs, slim scroll bars, modern search box with magnifier, messages and tooltips in the same design
- **Group tree and entry list** with rounded selection, accent bar and hover effect; adjustable row height
- **Double-clicking a value in the details view** edits it in place (title, user name, password, URL, notes, custom fields); Enter saves, Esc cancels – KeePass' entry list remains unchanged
- **Expiry hints:** red badge “Expired”, orange badge “in x days” (time span adjustable); striking through expired entries can be turned off
- **Entry details as cards**
  - credentials with copy, show and open buttons and password strength
  - **display of the one-time code (TOTP)** with countdown and copy button – reads KeePass' `TimeOtp-*` fields, an `otp` field in KeePassXC/KeeOtp format and the `TOTP Seed`/`TOTP Settings` fields of KeeTrayTOTP (including Steam Guard codes). Two-factor login is still set up in KeePass or a TOTP plugin; Fluent Theme only displays the code.
  - other fields (e.g. “URL 2”), clickable links
  - notes with copy button, long notes can be expanded
  - **select text and copy parts of it** (Ctrl+C or right-click) in the title, the notes, the user name and the other fields – not for passwords and protected fields
  - open or save attachments with one click
  - optionally more properties: last used, usage count, versions, UUID (copyable) and the notes of the group
  - clickable tags (shows all entries with that tag)
- **“Copied” hint** with the time after which KeePass clears the clipboard
- A revealed password is **hidden again automatically** after an adjustable time
- The height of the entry details **adapts automatically** to the entry
- **Adjustable card widths:** drag the gap between the cards; double-click resets to equal widths
- **Restyled KeePass dialogs:** header, tabs, content on a card, consistent input fields with accent line, quality bar in traffic-light colors, buttons – for all KeePass dialogs (entry, group, options, password generator …), with the same window frame as the main window; tabs added by other plugins are styled too
- **Update icons from folder** (**Tools › Icon management**, with an open database): replaces custom icons with images of the same name from a folder (PNG, ICO, JPG, BMP, GIF). A preview shows the old and the new image; nothing is changed until you click “Apply”, and the database is not saved automatically. **Create a backup of the database first.** Possible duplicates such as “GitHub1” and icons that are only used in the history or the recycle bin are replaced only if you tick them yourself. If the file has a different name (“User 1” instead of “User”), assign it with a right-click; the same menu shows which entries and groups use the icon.
- **Set icon for several groups** (**Tools › Icon management**, menu **Group** or right-click in the group tree): assigns a built-in icon, an existing custom icon or an image file to many groups at once, with search and filter. Entries are not touched; a new image is stored in the database only once. **Create a backup of the database first.**
- **Merge duplicate icons** (**Tools › Icon management**): finds icons with the same image and merges them into one. Entries and groups, including the history and the recycle bin, get the icon that is kept; the others are deleted. Icons that are only similar (same motif in a different size, same name) are hints and are merged only if you tick them yourself. **Create a backup of the database first and sync all PCs that use it**, then save and sync again. You are asked for confirmation before anything is deleted.

All settings: **Tools › Fluent Design**. There you can also turn the design off (KeePass default, after a restart of KeePass). If you hold down Shift while opening the menu, the **developer options** also appear – switches for narrowing down display problems, normally not needed.

## Installation

1. Close KeePass.
2. Copy `FluentTheme.dll` from the [Releases](https://github.com/WestMc002/KeePass-Fluent-Theme/releases) into the `Plugins` folder of KeePass, e.g. `C:\Program Files (x86)\KeePass\Plugins` (administrator rights required).
3. Start KeePass.

Requirements: KeePass 2.62 or newer on Windows 10 or 11 (rounded corners and some details only on Windows 11).

Updates: KeePass reports new versions under **Help › Check for Updates** (file `keepass.version`).

## Building from source

Run `Erstellen.bat` in the project folder. It

- compiles with the C# compiler of .NET Framework 4 (no other software needed),
- assigns the version number automatically (Major.Minor.Year.MonthDay),
- backs up the project to `Backup`,
- copies the DLL into the Plugins folder and restarts KeePass.

The KeePass path is set in `Erstellen.bat` in the block “Einstellungen” (`KPDIR`). The plugin is compiled against the oldest supported KeePass version (`REFVER`, currently 2.62), because KeePass only loads a plugin built against the same or an older version. For this, unpack the portable ZIP of exactly that KeePass version into `Design\KeePass-Portable` (`REFDIR`); the same copy is used for the screenshots.

## Screenshots

<table>
  <tr>
    <td><img src="Screenshots/details-hell.png" alt="Entry details, light"></td>
    <td><img src="Screenshots/details-dunkel.png" alt="Entry details, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">Entry details with one-time code and “Copied” hint</td></tr>
  <tr>
    <td><img src="Screenshots/ablauf-hell.png" alt="Expiry badges, light"></td>
    <td><img src="Screenshots/ablauf-dunkel.png" alt="Expiry badges, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">Expiry badges</td></tr>
  <tr>
    <td><img src="Screenshots/dialog-hell.png" alt="Edit entry dialog, light"></td>
    <td><img src="Screenshots/dialog-dunkel.png" alt="Edit entry dialog, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">Restyled dialogs</td></tr>
  <tr>
    <td><img src="Screenshots/menue-hell.png" alt="Settings menu, light"></td>
    <td><img src="Screenshots/menue-dunkel.png" alt="Settings menu, dark"></td>
  </tr>
  <tr><td colspan="2" align="center">Settings (Tools › Fluent Design)</td></tr>
</table>

The screenshots show the German interface with a demo database.

## Project structure

| Folder / file | Content |
|---|---|
| `Quellcode` | C# source code |
| `Resources` | embedded resources (logo, plugin icon) |
| `Screenshots` | images for this page (demo database) |
| `Erstellen.bat` | build script |
| `Liesmich.txt` / `ReadMe.txt` | manual (German / English) |
| `keepass.version` | version file for the KeePass update check |

## Thanks

- bibi9907 – French translation ([issue #17](https://github.com/WestMc002/KeePass-Fluent-Theme/issues/17))
- Wanderlei Hüttel – Brazilian Portuguese translation ([issue #14](https://github.com/WestMc002/KeePass-Fluent-Theme/issues/14))
- brokenpoems – Chinese translation and support for KeeTrayTOTP and Steam Guard ([PR #15](https://github.com/WestMc002/KeePass-Fluent-Theme/pull/15))

## License

GNU General Public License v3.0 or later – [LICENSE](LICENSE).

© 2026 Günther Schoder

**Exception:** The GS logo (`Resources/GS-Logo.png`) is excluded from the GPL. All rights reserved; it may only be redistributed unchanged together with this plugin.

KeePass is a project by Dominik Reichl. This plugin is an independent project and not affiliated with KeePass.

“Fluent” refers to the design style of Windows 11. This project is not affiliated with or endorsed by Microsoft; Windows is a trademark of Microsoft Corporation.
