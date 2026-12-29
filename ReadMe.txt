Fluent Theme for KeePass 2.x
============================

Author: Günther Schoder · www.westmc002.de
© 2026 Günther Schoder


What is it?
-----------
Fluent Theme is a plugin for KeePass 2.x that gives KeePass a modern
Windows 11 look. The familiar layout stays the same: group tree on the
left, entry list on the right, entry details below.


Installation
------------
1. Close KeePass.
2. Copy FluentTheme.dll into the "Plugins" folder of KeePass,
   e.g. C:\Program Files (x86)\KeePass\Plugins
   (administrator rights required).
3. Start KeePass.

Uninstall: close KeePass and delete FluentTheme.dll from the
"Plugins" folder.

Requirement: KeePass 2.62 or newer.

Building from source: run Erstellen.bat in the project folder.
It compiles the plugin, backs up the project to Backup, copies the
DLL to the Plugins folder and restarts KeePass.
The plugin is compiled against the oldest supported KeePass version
(2.62); for this, unpack the portable ZIP of that version into
Design\KeePass-Portable.


Features
--------
- Windows 11 colors, light and dark mode (follows Windows or fixed)
- Windows accent color or a custom accent color
- Modern menus, toolbar with colored Fluent icons in three sizes,
  tabs and slim scroll bars
- Modern search box with magnifier and clear button
- Messages and tooltips of the plugin in the same design (light and
  dark), including the toolbar tooltips
- Restyled KeePass dialogs (edit entry, options etc.): content on a
  card, consistent input fields with an accent line
- Group tree and entry list with rounded selection, accent bar and
  hover effect; adjustable row height
- Expiring entries are marked in the list: red badge "Expired",
  orange badge "in x days" (time span adjustable, default 14 days)
- Entry details as cards:
  - credentials with copy, show and open buttons
  - one-time code (TOTP) with countdown and copy button for entries
    with a 2FA secret (KeePass fields "TimeOtp-Secret-...", an "otp"
    field in KeePassXC/KeeOtp format or the KeeTrayTOTP fields
    "TOTP Seed" and "TOTP Settings", including Steam Guard codes).
    Two-factor login itself is still
    set up in KeePass or a TOTP plugin.
  - clickable tags: shows all entries with that tag
    (clicking a group removes the filter again)
  - password strength as a bar
  - other fields (e.g. "URL 2"), links are clickable
  - notes with copy button, long notes can be expanded; protected notes
    stay hidden until you show them
  - select text and copy parts of it (Ctrl+C or right-click): in the
    title, the notes, the user name and the other fields (not for passwords and
    protected fields)
  - open or save attachments with one click (saving briefly creates a temporary
    file in the target folder; if it is left behind after a crash, the next
    start removes it, noted in %LOCALAPPDATA%\KeePass Fluent Theme)
  - created / modified / expires
  - optionally more properties: last used, usage count, versions in the
    history, UUID (copyable) and the notes of the group
- After copying, "Copied" is shown briefly together with the number of
  seconds after which KeePass clears the clipboard
- A revealed password is hidden again after an adjustable time
  (default: 15 seconds)
- The height of the entry details adapts to the entry automatically
- The width of the three detail cards can be changed with the mouse
  (drag the gap between the cards, double-click = equal widths again)
- Update icons from folder (Tools > Icon management, with an open
  database):
  replaces custom icons with images of the same name from a folder
  (PNG, ICO, JPG, BMP, GIF). A preview shows the old and the new image;
  nothing is changed until you click "Apply". The database is not saved
  automatically. No icons are added or deleted.
  If the file has a different name ("User 1" instead of "User"), assign
  it with a right-click on the row; the same menu shows which entries and
  groups use the icon. Create a backup of the database first.
- Set icon for several groups (Tools > Icon management, menu Group or
  right-click in the group tree): assigns a built-in icon, an existing custom icon or an
  image file to many groups at once, with search and filter. Entries are
  not touched. Create a backup of the database first.
- Merge duplicate icons (Tools > Icon management): finds icons with the
  same image and merges them into one. Entries and groups, including the
  history and the recycle bin, get the icon that is kept; the others are
  deleted. Icons that are only similar are shown, but merged only if you
  tick them yourself.
  IMPORTANT: Create a backup of the database first and sync all PCs
  that use it. Then save and sync again before working on the other PCs.
  Entries changed later on another PC with the old icon would otherwise get the
  standard icon. KeePass may reset older versions in the history to the
  standard icon when synchronizing.
- About window: click "Fluent Theme x.y" at the bottom right of the
  status bar (or Tools > Fluent Design > About Fluent Theme)


Settings
--------
All settings are in the menu Tools > Fluent Design:

- Like Windows / Light / Dark
- Accent color (default: Windows accent color)
- Row height of the entry list (22, 24, 28 or 32 pixels)
- Toolbar: Normal (like KeePass), Large or Extra large
- Modern entry details (off = standard KeePass view)
- Adjust height of entry details automatically
- More protocols clickable in additional fields (ftp, ssh …; default: off –
  then only http, https and www are clickable)
- Show more properties (UUID, usage, group; default: off)
- Hide revealed password again (10, 15, 30, 60 seconds or never)
- Hover effect in the entry list and group tree
- Highlight expiring entries (7, 14, 30 days before or expired only)
- Strike through expired entries (default: on, as in KeePass)
- Dialog window frames like the main window (default: on; applies to
  windows opened afterwards)
- Modern toolbar icons
- Version in the status bar (show or hide)
- Language: Automatic, Deutsch, English, Français, Brazilian
  Portuguese or Simplified Chinese (applies after restarting KeePass;
  further languages appear here once they exist)
- Copy error report (only in case of problems; shows the report first,
  paths, user and database names are shortened by default)
- Turn off Fluent design (KeePass default; takes effect after restarting
  KeePass, afterwards the menu only offers "Turn on Fluent design")
- About Fluent Theme
- Developer options: only visible if you hold down Shift while opening
  the menu. Switches for narrowing down display problems of the entry
  list; normally not needed. If a switch is not at its default, the
  menu is always visible and the error report names it.

KeePass stores the settings in its configuration file
(KeePass.config.xml); keys start with "FluentTheme.".


Notes
-----
- Language: with "Automatic" the plugin follows the language of
  KeePass. If the plugin is available in that language, it appears in
  it, otherwise in English. Under Tools > Fluent Design > Language you
  can also set a language permanently. More languages are added when
  someone contributes a translation (offers welcome as a GitHub issue).
- Thanks to bibi9907 for the French translation.
- Thanks to Wanderlei Hüttel for the Brazilian Portuguese translation.
- Thanks to brokenpoems for the Chinese translation and the support
  for KeeTrayTOTP and Steam Guard.
- The plugin only changes the appearance, not the data in the database.
  The only exceptions are the three functions under Tools > Icon
  management, and only after you click "Apply".
- How long KeePass keeps copied data in the clipboard is set in KeePass
  itself: Tools > Options > Security.
- In case of problems: Tools > Fluent Design > Copy error report and
  send the text to Günther Schoder.
