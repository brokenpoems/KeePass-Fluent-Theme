// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

using KeePass.Forms;

namespace FluentTheme
{
	/// <summary>Sprache des Plugins. Es folgt der Sprache von KeePass: Deutsch, wenn KeePass auf
	/// Deutsch eingestellt ist, Chinesisch bei chinesischer KeePass-Sprache, sonst Englisch. Die
	/// Texte stehen im Code auf Deutsch; T() liefert die Übersetzung aus der Tabelle unten (fehlt
	/// ein Eintrag, bleibt der deutsche Text).</summary>
	internal static class L
	{
		private static string s_lang = "de"; // aktuelle Sprache: "de", "en", "zh"
		private static string s_auto = "de"; // Sprache von KeePass selbst

		/// <summary>KeePass selbst läuft auf Deutsch (für „Automatisch (Deutsch)“ im Menü).</summary>
		public static bool KeePassGerman
		{
			get { return (s_auto == "de"); }
		}

		public static bool KeePassChinese
		{
			get { return (s_auto == "zh"); }
		}

		public static bool English
		{
			get { return (s_lang == "en"); }
		}

		public static bool Chinese
		{
			get { return (s_lang == "zh"); }
		}

		/// <summary>Deutscher Schlüssel für den Menüeintrag „Automatisch (…)“ passend zur
		/// Sprache, die KeePass selbst verwendet.</summary>
		public static string AutoLanguageLabel
		{
			get
			{
				if(s_auto == "zh") return "Automatisch (Chinesisch)";
				if(s_auto == "de") return "Automatisch (Deutsch)";
				return "Automatisch (Englisch)";
			}
		}

		/// <summary>Sprache festlegen. setting: „de“ oder „en“ fest, sonst automatisch nach der Sprache
		/// von KeePass (KeePass.Program.Translation.Properties.Iso6391Code; ohne Sprachdatei ist KeePass
		/// englisch, „en“). Abweichung von der globalen Vorgabe (Windows-Anzeigesprache): Das Plugin ist
		/// Gast in KeePass und soll nicht in einer anderen Sprache erscheinen als KeePass selbst.</summary>
		public static void Init(string setting)
		{
			Init();
			if(string.Equals(setting, "de", StringComparison.OrdinalIgnoreCase)) s_lang = "de";
			else if(string.Equals(setting, "en", StringComparison.OrdinalIgnoreCase)) s_lang = "en";
			else if(string.Equals(setting, "zh", StringComparison.OrdinalIgnoreCase)) s_lang = "zh";
		}

		public static void Init()
		{
			try
			{
				Type prog = typeof(MainForm).Assembly.GetType("KeePass.Program");
				object tr = Get(prog, null, "Translation");
				object props = ((tr != null) ? Get(tr.GetType(), tr, "Properties") : null);
				string code = ((props != null) ? (Get(props.GetType(), props, "Iso6391Code") as string) : null);
				if(code == null) code = string.Empty;
				if(code.StartsWith("de", StringComparison.OrdinalIgnoreCase)) s_auto = "de";
				else if(code.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) s_auto = "zh";
				else s_auto = "en";
				s_lang = s_auto;
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				s_auto = "de";
				s_lang = "de";
			}
		}

		private static object Get(Type t, object o, string name)
		{
			if(t == null) return null;
			BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic |
				((o == null) ? BindingFlags.Static : BindingFlags.Instance);
			PropertyInfo pi = t.GetProperty(name, bf);
			if(pi != null) return pi.GetValue(o, null);
			FieldInfo fi = t.GetField(name, bf);
			return ((fi != null) ? fi.GetValue(o) : null);
		}

		/// <summary>Text in der aktuellen Sprache.</summary>
		public static string T(string de)
		{
			if((de == null) || (s_lang == "de")) return de;
			string s;
			if(s_lang == "zh")
			{
				if(s_zh.TryGetValue(de, out s)) return s;
				return (s_map.TryGetValue(de, out s) ? s : de); // fehlt Chinesisch: Englisch
			}
			return (s_map.TryGetValue(de, out s) ? s : de);
		}

		/// <summary>Text mit Platzhaltern {0}, {1} … in der aktuellen Sprache.</summary>
		public static string F(string de, params object[] args)
		{
			return string.Format(CultureInfo.CurrentCulture, T(de), args);
		}

		/// <summary>Datumsformat: deutsch TT.MM.JJJJ, sonst JJJJ-MM-TT (eindeutig).</summary>
		public static string DateFormat
		{
			get { return ((s_lang == "de") ? "dd.MM.yyyy" : "yyyy-MM-dd"); }
		}

		private static readonly Dictionary<string, string> s_map = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			// Menü Fluent-Design
			{ "Fluent-Design", "Fluent Design" },
			{ "Wie Windows (automatisch)", "Like Windows (automatic)" },
			{ "Hell", "Light" },
			{ "Dunkel", "Dark" },
			{ "Akzentfarbe", "Accent color" },
			{ "Windows-Akzentfarbe (Standard)", "Windows accent color (default)" },
			{ "Blau (wie Fensterpositionen)", "Blue" },
			{ "Dunkelblau", "Dark blue" },
			{ "Türkis", "Teal" },
			{ "Grün", "Green" },
			{ "Lila", "Purple" },
			{ "Rot", "Red" },
			{ "Orange", "Orange" },
			{ "Eigene Farbe …", "Custom color …" },
			{ "Zeilenhöhe", "Row height" },
			{ "Sehr kompakt", "Very compact" },
			{ "Kompakt", "Compact" },
			{ "Normal", "Normal" },
			{ "Groß", "Large" },
			{ "Moderne Detailansicht", "Modern entry details" },
			{ "Höhe der Detailansicht automatisch anpassen", "Adjust height of entry details automatically" },
			{ "Weitere Protokolle in Zusatzfeldern anklickbar (ftp, ssh …)", "More protocols clickable in additional fields (ftp, ssh …)" },
			{ "Weitere Eigenschaften anzeigen (UUID, Verwendung, Gruppe)", "Show more properties (UUID, usage, group)" },
			{ "Zuletzt verwendet", "Last used" },
			{ "Verwendungen", "Usage count" },
			{ "Versionen", "Versions" },
			{ "Ältere Versionen im Verlauf", "Older versions in the history" },
			{ "UUID kopieren", "Copy UUID" },
			{ "Notizen anzeigen", "Show notes" },
			{ "Notizen verbergen", "Hide notes" },
			{ "Notizen der Gruppe „{0}“", "Notes of group \u201C{0}\u201D" },
			{ "Angezeigtes Passwort wieder verbergen", "Hide revealed password again" },
			{ "Nie", "Never" },
			{ "Nach {0} Sekunden", "After {0} seconds" },
			{ " (Standard)", " (default)" },
			{ "Hover-Effekt in der Eintragsliste", "Hover effect in the entry list" },
			{ "Ablaufende Einträge hervorheben", "Highlight expiring entries" },
			{ "Abgelaufene Einträge durchstreichen", "Strike through expired entries" },
			{ "Fensterrahmen der Dialoge wie im Hauptfenster", "Dialog window frames like the main window" },
			{ "Nur abgelaufene", "Expired only" },
			{ "Bis {0} Tage vorher", "Up to {0} days before" },
			{ "Moderne Symbole in der Symbolleiste", "Modern toolbar icons" },
			{ "Version in der Statusleiste", "Version in the status bar" },
			{ "Fehlerbericht kopieren", "Copy error report" },
			{ "Fehlerbericht", "Error report" },
			{ "Diese Angaben helfen bei der Fehlersuche, z. B. in einem Issue auf GitHub. Bitte vor dem Teilen durchsehen.",
				"This information helps with troubleshooting, e.g. in a GitHub issue. Please review it before sharing." },
			{ "Pfade, Benutzer- und Datenbanknamen kürzen", "Shorten paths, user and database names" },
			{ "Der Bericht ließ sich nicht kürzen. Ohne Haken wird er vollständig angezeigt.",
				"The report could not be shortened. Clear the check box to show it in full." },
			{ "Kopieren", "Copy" },
			{ "Sprache", "Language" },
			{ "Automatisch (Deutsch)", "Automatic (German)" },
			{ "Automatisch (Englisch)", "Automatic (English)" },
			{ "Automatisch (Chinesisch)", "Automatic (Chinese)" },
			{ "Die neue Sprache gilt nach einem Neustart von KeePass.",
				"The new language applies after restarting KeePass." },
			{ "Die Datei „{0}“ gibt es dort schon. Ersetzen?",
				"The file \"{0}\" already exists there. Replace it?" },
			{ "Der Fehlerbericht wurde in die Zwischenablage kopiert.", "The error report has been copied to the clipboard." },
			{ "Info über Fluent Theme …", "About Fluent Theme …" },
			{ "Fluent-Design einschalten", "Turn on Fluent design" },
			{ "Fluent-Design ausschalten (KeePass-Standard)", "Turn off Fluent design (KeePass default)" },
			{ "Das Fluent-Design ab dem nächsten Start von KeePass ausschalten?", "Turn off the Fluent design from the next start of KeePass?" },
			{ "Das Fluent-Design ab dem nächsten Start von KeePass wieder einschalten?", "Turn the Fluent design back on from the next start of KeePass?" },
			{ "Die Änderung wird nach einem Neustart von KeePass wirksam.", "The change takes effect after restarting KeePass." },
			{ "Info über Fluent Theme", "About Fluent Theme" },

			// Kopfzeilen von Gruppenbaum und Eintragsliste
			{ "Gruppen", "Groups" },
			{ "Einträge", "Entries" },
			{ "Tag „{0}“", "Tag “{0}”" },
			{ "{0} Eintrag", "{0} entry" },
			{ "{0} Einträge", "{0} entries" },
			{ "{0} ausgewählt", "{0} selected" },
			{ "Tag: {0}", "Tag: {0}" },

			// Ablauf-Badges
			{ "Abgelaufen", "Expired" },
			{ "heute", "today" },
			{ "morgen", "tomorrow" },
			{ "in {0} Tagen", "in {0} days" },

			// Detailansicht
			{ "Kopiert · Zwischenablage wird nach {0} s geleert", "Copied · clipboard will be cleared in {0} s" },
			{ "Kopiert · wird nach {0} s geleert", "Copied · cleared in {0} s" },
			{ "Kopiert", "Copied" },
			{ "Detailansicht konnte nicht gezeichnet werden (Extras › Fluent-Design › Fehlerbericht kopieren).",
				"Entry details could not be drawn (Tools › Fluent Design › Copy error report)." },
			{ "{0} Einträge ausgewählt", "{0} entries selected" },
			{ "Kein Eintrag ausgewählt", "No entry selected" },
			{ "Alle Einträge mit dem Tag „{0}“ anzeigen", "Show all entries with the tag “{0}”" },
			{ "(ohne Titel)", "(no title)" },
			{ "Anmeldedaten", "Credentials" },
			{ "Benutzername", "User name" },
			{ "Passwort", "Password" },
			{ "URL", "URL" },
			{ "Benutzername kopieren", "Copy user name" },
			{ "Passwort verbergen", "Hide password" },
			{ "Passwort anzeigen", "Show password" },
			{ "Passwort kopieren", "Copy password" },
			{ "URL öffnen", "Open URL" },
			{ "URL kopieren", "Copy URL" },
			{ "Schwach", "Weak" },
			{ "Mittel", "Medium" },
			{ "Stark", "Strong" },
			{ "Sehr stark", "Very strong" },
			{ "Stärke nicht verfügbar", "Strength not available" },
			{ "Kann nicht angezeigt werden", "Cannot be displayed" },
			{ "Das Kopieren ist fehlgeschlagen. Der Wert liegt nicht in der Zwischenablage.", "Copying failed. The value is not in the clipboard." },
			{ "Das Kopieren ist fehlgeschlagen, und die Zwischenablage ließ sich nicht leeren. Der Wert kann noch in der Zwischenablage liegen – bitte dort etwas anderes kopieren.", "Copying failed, and the clipboard could not be cleared. The value may still be in the clipboard – please copy something else there." },
			{ "Die Adresse konnte nicht geöffnet werden.", "The address could not be opened." },
			{ "Einmalcode", "One-time code" },
			{ "Einmalcode kopieren", "Copy one-time code" },
			{ "Klicken zum Kopieren", "Click to copy" },
			{ "Weitere Felder", "Other fields" },
			{ "Keine weiteren Felder", "No other fields" },
			{ "Feld hinzufügen", "Add field" },
			{ "Name", "Name" },
			{ "Wert", "Value" },
			{ "Hinzufügen", "Add" },
			{ "Ein Feldname wird benötigt.", "A field name is required." },
			{ "Standardfelder können nicht als eigenes Feld angelegt werden.", "Standard fields cannot be added as custom fields." },
			{ "Dieser Feldname ist bereits vorhanden.", "This field name already exists." },
			{ "Wert verbergen (geschützt)", "Hide value (protected)" },
			{ "Verbergen", "Hide" },
			{ "Anzeigen", "Show" },
			{ "Öffnen", "Open" },
			{ "{0} kopieren", "Copy {0}" },
			{ "Notizen und Info", "Notes and info" },
			{ "Keine Notizen", "No notes" },
			{ "Notizen kopieren", "Copy notes" },
			{ "Notizen bearbeiten", "Edit notes" },
			{ "Weniger anzeigen", "Show less" },
			{ "Mehr anzeigen", "Show more" },
			{ "Erstellt", "Created" },
			{ "Geändert", "Modified" },
			{ "nie", "never" },
			{ " (abgelaufen)", " (expired)" },
			{ "Läuft ab", "Expires" },
			{ "Anhänge", "Attachments" },
			{ "Speichern unter …", "Save as …" },
			{ "Öffnen: {0}", "Open: {0}" },
			{ "Ziehen: Breite ändern · Doppelklick: gleich breit", "Drag: change width · Double-click: equal widths" },

			// Anhang speichern
			{ "Anhang speichern", "Save attachment" },
			{ "Anhang hinzufügen", "Add attachment" },
			{ "Keine Anhänge", "No attachments" },
			{ "Der Anhang konnte nicht hinzugefügt werden. Bitte prüfen, ob die Datei lesbar ist.",
				"The attachment could not be added. Please check that the file can be read." },
			{ "Alle Dateien (*.*)|*.*", "All files (*.*)|*.*" },
			{ "Der Anhang konnte nicht gespeichert werden. Bitte prüfen, ob der Ordner beschreibbar ist und die Datei nicht gerade geöffnet ist.",
				"The attachment could not be saved. Please check that the folder is writable and the file is not open." },

			// Meldungen
			{ "Ja", "Yes" },
			{ "Nein", "No" },
			{ "Abbrechen", "Cancel" },
			{ "Wiederholen", "Retry" },
			{ "Ignorieren", "Ignore" },

			// Info-Fenster
			{ "Info über {0}", "About {0}" },
			{ "Version {0}", "Version {0}" },
			{ "Entwickler", "Developer" },
			{ "Farbschema", "Color scheme" },
			{ "Plugin", "Plugin" },
			{ "Webseite", "Website" },
			{ "Plugin-Ordner", "Plugin folder" },
			{ "Schließen", "Close" },
			{ "hell", "light" },
			{ "dunkel", "dark" },
			{ " (folgt Windows)", " (follows Windows)" },
			{ " (fest eingestellt)", " (fixed)" }
		};

		// Chinesische Texte (Schlüssel ist der deutsche Text; fehlt ein Eintrag, wird Englisch genutzt)
		private static readonly Dictionary<string, string> s_zh = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			// Menü Fluent-Design
			{ "Fluent-Design", "Fluent Design" },
			{ "Wie Windows (automatisch)", "跟随 Windows（自动）" },
			{ "Hell", "浅色" },
			{ "Dunkel", "深色" },
			{ "Akzentfarbe", "强调色" },
			{ "Windows-Akzentfarbe (Standard)", "Windows 强调色（默认）" },
			{ "Blau (wie Fensterpositionen)", "蓝色（同窗口位置）" },
			{ "Dunkelblau", "深蓝色" },
			{ "Türkis", "青绿色" },
			{ "Grün", "绿色" },
			{ "Lila", "紫色" },
			{ "Rot", "红色" },
			{ "Orange", "橙色" },
			{ "Eigene Farbe …", "自定义颜色…" },
			{ "Zeilenhöhe", "行高" },
			{ "Sehr kompakt", "非常紧凑" },
			{ "Kompakt", "紧凑" },
			{ "Normal", "标准" },
			{ "Groß", "大" },
			{ "Moderne Detailansicht", "现代详情视图" },
			{ "Höhe der Detailansicht automatisch anpassen", "自动调整详情视图高度" },
			{ "Weitere Protokolle in Zusatzfeldern anklickbar (ftp, ssh …)", "其他字段中的更多协议可点击（ftp、ssh……）" },
			{ "Weitere Eigenschaften anzeigen (UUID, Verwendung, Gruppe)", "显示更多属性（UUID、使用情况、分组）" },
			{ "Zuletzt verwendet", "最近使用" },
			{ "Verwendungen", "使用次数" },
			{ "Versionen", "历史版本" },
			{ "Ältere Versionen im Verlauf", "历史记录中的旧版本" },
			{ "UUID kopieren", "复制 UUID" },
			{ "Notizen anzeigen", "显示备注" },
			{ "Notizen verbergen", "隐藏备注" },
			{ "Notizen der Gruppe „{0}“", "分组“{0}”的备注" },
			{ "Angezeigtes Passwort wieder verbergen", "重新隐藏已显示的密码" },
			{ "Nie", "从不" },
			{ "Nach {0} Sekunden", "{0} 秒后" },
			{ " (Standard)", "（默认）" },
			{ "Hover-Effekt in der Eintragsliste", "条目列表悬停效果" },
			{ "Ablaufende Einträge hervorheben", "突出显示即将到期的条目" },
			{ "Abgelaufene Einträge durchstreichen", "为已过期条目添加删除线" },
			{ "Fensterrahmen der Dialoge wie im Hauptfenster", "对话框窗口边框与主窗口一致" },
			{ "Nur abgelaufene", "仅已过期" },
			{ "Bis {0} Tage vorher", "最多提前 {0} 天" },
			{ "Moderne Symbole in der Symbolleiste", "工具栏现代图标" },
			{ "Version in der Statusleiste", "状态栏显示版本" },
			{ "Fehlerbericht kopieren", "复制错误报告" },
			{ "Fehlerbericht", "错误报告" },
			{ "Diese Angaben helfen bei der Fehlersuche, z. B. in einem Issue auf GitHub. Bitte vor dem Teilen durchsehen.",
				"这些信息有助于排查问题，例如在 GitHub 上提交 Issue 时。分享前请先检查。" },
			{ "Pfade, Benutzer- und Datenbanknamen kürzen", "缩短路径、用户名和数据库名称" },
			{ "Der Bericht ließ sich nicht kürzen. Ohne Haken wird er vollständig angezeigt.",
				"报告无法缩短。取消勾选后将显示完整内容。" },
			{ "Kopieren", "复制" },
			{ "Sprache", "语言" },
			{ "Automatisch (Deutsch)", "自动（德语）" },
			{ "Automatisch (Englisch)", "自动（英语）" },
			{ "Automatisch (Chinesisch)", "自动（中文）" },
			{ "Die neue Sprache gilt nach einem Neustart von KeePass.",
				"新语言将在重启 KeePass 后生效。" },
			{ "Die Datei „{0}“ gibt es dort schon. Ersetzen?",
				"文件“{0}”已存在。是否替换？" },
			{ "Der Fehlerbericht wurde in die Zwischenablage kopiert.", "错误报告已复制到剪贴板。" },
			{ "Info über Fluent Theme …", "关于 Fluent Theme…" },
			{ "Fluent-Design einschalten", "开启 Fluent Design" },
			{ "Fluent-Design ausschalten (KeePass-Standard)", "关闭 Fluent Design（KeePass 默认外观）" },
			{ "Das Fluent-Design ab dem nächsten Start von KeePass ausschalten?", "从下次启动 KeePass 起关闭 Fluent Design？" },
			{ "Das Fluent-Design ab dem nächsten Start von KeePass wieder einschalten?", "从下次启动 KeePass 起重新开启 Fluent Design？" },
			{ "Die Änderung wird nach einem Neustart von KeePass wirksam.", "更改将在重启 KeePass 后生效。" },
			{ "Info über Fluent Theme", "关于 Fluent Theme" },

			// Kopfzeilen von Gruppenbaum und Eintragsliste
			{ "Gruppen", "分组" },
			{ "Einträge", "条目" },
			{ "Tag „{0}“", "标签“{0}”" },
			{ "{0} Eintrag", "{0} 个条目" },
			{ "{0} Einträge", "{0} 个条目" },
			{ "{0} ausgewählt", "已选择 {0} 个" },
			{ "Tag: {0}", "标签：{0}" },

			// Ablauf-Badges
			{ "Abgelaufen", "已过期" },
			{ "heute", "今天" },
			{ "morgen", "明天" },
			{ "in {0} Tagen", "{0} 天后" },

			// Detailansicht
			{ "Kopiert · Zwischenablage wird nach {0} s geleert", "已复制 · 剪贴板将在 {0} 秒后清空" },
			{ "Kopiert · wird nach {0} s geleert", "已复制 · 将在 {0} 秒后清空" },
			{ "Kopiert", "已复制" },
			{ "Detailansicht konnte nicht gezeichnet werden (Extras › Fluent-Design › Fehlerbericht kopieren).",
				"无法绘制详情视图（工具 › Fluent Design › 复制错误报告）。" },
			{ "{0} Einträge ausgewählt", "已选择 {0} 个条目" },
			{ "Kein Eintrag ausgewählt", "未选择条目" },
			{ "Alle Einträge mit dem Tag „{0}“ anzeigen", "显示所有带标签“{0}”的条目" },
			{ "(ohne Titel)", "（无标题）" },
			{ "Anmeldedaten", "登录信息" },
			{ "Benutzername", "用户名" },
			{ "Passwort", "密码" },
			{ "URL", "URL" },
			{ "Benutzername kopieren", "复制用户名" },
			{ "Passwort verbergen", "隐藏密码" },
			{ "Passwort anzeigen", "显示密码" },
			{ "Passwort kopieren", "复制密码" },
			{ "URL öffnen", "打开 URL" },
			{ "URL kopieren", "复制 URL" },
			{ "Schwach", "弱" },
			{ "Mittel", "中" },
			{ "Stark", "强" },
			{ "Sehr stark", "很强" },
			{ "Stärke nicht verfügbar", "无法评估强度" },
			{ "Kann nicht angezeigt werden", "无法显示" },
			{ "Das Kopieren ist fehlgeschlagen. Der Wert liegt nicht in der Zwischenablage.", "复制失败。该值未写入剪贴板。" },
			{ "Das Kopieren ist fehlgeschlagen, und die Zwischenablage ließ sich nicht leeren. Der Wert kann noch in der Zwischenablage liegen – bitte dort etwas anderes kopieren.", "复制失败，且无法清空剪贴板。该值可能仍留在剪贴板中——请在那里复制其他内容。" },
			{ "Die Adresse konnte nicht geöffnet werden.", "无法打开该地址。" },
			{ "Einmalcode", "一次性验证码" },
			{ "Einmalcode kopieren", "复制一次性验证码" },
			{ "Klicken zum Kopieren", "点击复制" },
			{ "Weitere Felder", "其他字段" },
			{ "Keine weiteren Felder", "没有其他字段" },
			{ "Feld hinzufügen", "添加字段" },
			{ "Name", "名称" },
			{ "Wert", "值" },
			{ "Hinzufügen", "添加" },
			{ "Ein Feldname wird benötigt.", "需要填写字段名称。" },
			{ "Standardfelder können nicht als eigenes Feld angelegt werden.", "标准字段不能作为自定义字段添加。" },
			{ "Dieser Feldname ist bereits vorhanden.", "该字段名称已存在。" },
			{ "Wert verbergen (geschützt)", "隐藏值（受保护）" },
			{ "Verbergen", "隐藏" },
			{ "Anzeigen", "显示" },
			{ "Öffnen", "打开" },
			{ "{0} kopieren", "复制{0}" },
			{ "Notizen und Info", "备注与信息" },
			{ "Keine Notizen", "没有备注" },
			{ "Notizen kopieren", "复制备注" },
			{ "Notizen bearbeiten", "编辑备注" },
			{ "Weniger anzeigen", "收起" },
			{ "Mehr anzeigen", "展开" },
			{ "Erstellt", "创建时间" },
			{ "Geändert", "修改时间" },
			{ "nie", "从未" },
			{ " (abgelaufen)", "（已过期）" },
			{ "Läuft ab", "到期时间" },
			{ "Anhänge", "附件" },
			{ "Speichern unter …", "另存为…" },
			{ "Öffnen: {0}", "打开：{0}" },
			{ "Ziehen: Breite ändern · Doppelklick: gleich breit", "拖动：调整宽度 · 双击：等宽" },

			// Anhang speichern
			{ "Anhang speichern", "保存附件" },
			{ "Anhang hinzufügen", "添加附件" },
			{ "Keine Anhänge", "没有附件" },
			{ "Der Anhang konnte nicht hinzugefügt werden. Bitte prüfen, ob die Datei lesbar ist.",
				"无法添加附件。请检查文件是否可读取。" },
			{ "Alle Dateien (*.*)|*.*", "所有文件 (*.*)|*.*" },
			{ "Der Anhang konnte nicht gespeichert werden. Bitte prüfen, ob der Ordner beschreibbar ist und die Datei nicht gerade geöffnet ist.",
				"无法保存附件。请检查文件夹是否可写，以及文件是否正被打开。" },

			// Meldungen
			{ "Ja", "是" },
			{ "Nein", "否" },
			{ "Abbrechen", "取消" },
			{ "Wiederholen", "重试" },
			{ "Ignorieren", "忽略" },

			// Info-Fenster
			{ "Info über {0}", "关于 {0}" },
			{ "Version {0}", "版本 {0}" },
			{ "Entwickler", "开发者" },
			{ "Farbschema", "配色方案" },
			{ "Plugin", "插件" },
			{ "Webseite", "网站" },
			{ "Plugin-Ordner", "插件目录" },
			{ "Schließen", "关闭" },
			{ "hell", "浅色" },
			{ "dunkel", "深色" },
			{ " (folgt Windows)", "（跟随 Windows）" },
			{ " (fest eingestellt)", "（已固定）" }
		};
	}
}
