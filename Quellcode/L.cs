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
	/// <summary>Sprache des Plugins. Die Texte stehen im Code auf Deutsch; T() liefert die Übersetzung
	/// aus der Tabelle der aktuellen Sprache. Fehlt dort ein Eintrag, gilt der englische Text, fehlt
	/// auch der, der deutsche.
	///
	/// Referenz für die Regel „Texte und weitere Sprachen“ und die einheitliche Technik in L.cs
	/// (Globale Richtlinien › Sprachen): L.cs enthält nur die Technik, jede Sprache hat ihre Tabelle
	/// (deutscher Text → Übersetzung) in einer eigenen Datei L.&lt;Code&gt;.cs als Methode mit dem Code
	/// ohne Bindestrich, Anfang groß (L.en.cs: En(), L.pt-BR.cs: PtBR(), L.zh-Hans.cs: ZhHans()), und
	/// wird unten in s_languages eingetragen. Ein Eintrag steht in einer Zeile: { "Text", "…" }, (mit
	/// Komma, auch der letzte; so liest ihn Globale Vorgaben\Werkzeuge\Uebersetzung.py).
	/// Codes, Namen und Reihenfolge immer: de Deutsch, en English, fr Français, es Español,
	/// pt-BR Português (Brasil), pt-PT Português (Portugal), it Italiano, ru Русский, pl Polski,
	/// sk Slovenčina, nl Nederlands, zh-Hans 简体中文, ja 日本語, tr Türkçe – nur die, die es gibt.
	/// Eine Sprache, die hier fehlt, ordnet vorher der Master-Chat ein.
	/// Gespeichert wird der Code oder „Auto“ (AutoSetting); ParseSetting liest auch alte Werte.
	/// „Automatisch“ folgt der Sprache von KeePass (das Plugin ist Gast in KeePass); ist sie nicht
	/// vorhanden oder nicht lesbar, gilt Englisch. Meldet KeePass nur „pt“, gilt die erste vorhandene
	/// Fassung (Brasilien vor Portugal); mit beiden Fassungen den englischen Namen der
	/// KeePass-Sprachdatei auswerten.
	/// Gleicher deutscher Text, verschiedene Übersetzung: T("Text", "Kontext") bzw. mit Platzhaltern
	/// FC("Text {0}", "Kontext", wert); Eintrag in der Tabelle { K("Text", "Kontext"), "…" },. Der
	/// Kontext wird nicht angezeigt.</summary>
	internal static partial class L
	{
		/// <summary>Eine Sprache: Code (z. B. „en“, „pt-BR“), Name in der Sprache selbst (für das
		/// Menü) und Tabelle (null für Deutsch, die Sprache des Codes).</summary>
		internal sealed class Language
		{
			public readonly string Code;
			public readonly string Name;
			public readonly Dictionary<string, string> Table;

			public Language(string code, string name, Dictionary<string, string> table)
			{
				Code = code;
				Name = name;
				Table = table;
			}
		}

		/// <summary>Gespeicherter Wert für „Automatisch“.</summary>
		public const string AutoSetting = "Auto";

		private static readonly Language[] s_languages;
		private static readonly Language s_en;
		private static Language s_cur;

		static L()
		{
			// Reihenfolge siehe oben. Neue Sprachen hier eintragen, die Tabelle als Methode aus
			// L.<Code>.cs.
			s_languages = new Language[] {
				new Language("de", "Deutsch", null),
				new Language("en", "English", En()),
				new Language("fr", "Français", Fr()),
				new Language("pt-BR", "Português (Brasil)", PtBR()),
				new Language("zh-Hans", "简体中文", ZhHans())
			};
			s_en = s_languages[1];
			s_cur = s_languages[0];
		}

		/// <summary>Alle Sprachen in der festen Reihenfolge (für das Menü).</summary>
		public static Language[] Languages
		{
			get { return (Language[])s_languages.Clone(); }
		}

		/// <summary>Aktuelle Sprache.</summary>
		public static Language Current
		{
			get { return s_cur; }
		}

		/// <summary>Aktuelle Sprache ist Deutsch.</summary>
		public static bool German
		{
			get { return (s_cur.Table == null); }
		}

		/// <summary>Unterstützte Sprache zu einem Code, sonst null. Vergleicht den ganzen Code, dann den
		/// Teil vor dem Bindestrich („en-US“ → „en“), dann für einen Code ohne Region die erste Sprache
		/// dieses Codes („pt“ → „pt-BR“).</summary>
		public static Language Find(string code)
		{
			if(string.IsNullOrEmpty(code)) return null;
			string c = code.Trim();
			foreach(Language l in s_languages)
				if(string.Equals(l.Code, c, StringComparison.OrdinalIgnoreCase)) return l;
			int dash = c.IndexOfAny(new char[] { '-', '_' });
			if(dash > 0)
			{
				string head = c.Substring(0, dash);
				foreach(Language l in s_languages)
					if(string.Equals(l.Code, head, StringComparison.OrdinalIgnoreCase)) return l;
			}
			else
			{
				string prefix = c + "-";
				foreach(Language l in s_languages)
					if(l.Code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return l;
			}
			return null;
		}

		/// <summary>Gespeicherten Wert in die Schreibweise der Einstellung bringen: Code einer
		/// unterstützten Sprache („de“, „en“ …) oder AutoSetting. Liest auch alte Werte: leer
		/// (bis 1.81 für „Automatisch“) und Großschreibung wie „DE“/„EN“. Unbekanntes gilt als
		/// automatisch.</summary>
		public static string ParseSetting(string value)
		{
			if(string.IsNullOrEmpty(value)) return AutoSetting;
			string v = value.Trim();
			if(string.Equals(v, AutoSetting, StringComparison.OrdinalIgnoreCase)) return AutoSetting;
			Language l = Find(v);
			return ((l != null) ? l.Code : AutoSetting);
		}

		/// <summary>Sprache, die eine Einstellung ergibt. „Auto“: die Sprache von KeePass
		/// (KeePass.Program.Translation.Properties.Iso6391Code; ohne Sprachdatei ist KeePass
		/// englisch, „en“), ist sie nicht vorhanden oder nicht lesbar, Englisch.</summary>
		public static Language Resolve(string setting)
		{
			string s = ParseSetting(setting);
			if(!string.Equals(s, AutoSetting, StringComparison.Ordinal))
			{
				Language l = Find(s);
				if(l != null) return l;
			}
			try
			{
				Type prog = typeof(MainForm).Assembly.GetType("KeePass.Program");
				object tr = Get(prog, null, "Translation");
				object props = ((tr != null) ? Get(tr.GetType(), tr, "Properties") : null);
				string code = ((props != null) ? (Get(props.GetType(), props, "Iso6391Code") as string) : null);
				return (Find(code) ?? s_en);
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				return s_en;
			}
		}

		/// <summary>Sprache nach einer Einstellung festlegen (Code oder AutoSetting).</summary>
		public static void Set(string setting)
		{
			s_cur = Resolve(setting);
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

		/// <summary>Text in der aktuellen Sprache (fehlt er, englisch, sonst deutsch).</summary>
		public static string T(string de)
		{
			if(de == null) return null;
			return Lookup(de, de);
		}

		/// <summary>Text mit Kontext, wenn derselbe deutsche Text je nach Stelle verschieden übersetzt
		/// werden muss (z. B. „Neu“ als Menüpunkt und als Zustand). Der Kontext wird nie angezeigt, er
		/// trennt nur die Einträge in der Tabelle; dort steht der Eintrag als { K("Text", "Kontext"),
		/// "Übersetzung" },. Rückfall wie bei T: Zielsprache, Englisch (beide mit Kontext), dann der
		/// deutsche Text.</summary>
		public static string T(string de, string context)
		{
			if(de == null) return null;
			if(string.IsNullOrEmpty(context)) return T(de);
			return Lookup(K(de, context), de);
		}

		/// <summary>Tabellenschlüssel für einen Text mit Kontext: Kontext, Trennzeichen U+0004
		/// (wie bei gettext), Text. Ohne Kontext ist der Schlüssel der deutsche Text selbst.</summary>
		internal static string K(string de, string context)
		{
			return (context + "\u0004" + de);
		}

		private static string Lookup(string key, string de)
		{
			if(s_cur.Table == null) return de;
			string s;
			if(s_cur.Table.TryGetValue(key, out s)) return s;
			if((s_cur != s_en) && s_en.Table.TryGetValue(key, out s)) return s;
			return de;
		}

		/// <summary>Text mit Platzhaltern {0}, {1} … in der aktuellen Sprache.</summary>
		public static string F(string de, params object[] args)
		{
			return string.Format(CultureInfo.CurrentCulture, T(de), args);
		}

		/// <summary>Text mit Kontext und Platzhaltern (eigener Name, weil F("Text", "Kontext")
		/// mehrdeutig wäre).</summary>
		public static string FC(string de, string context, params object[] args)
		{
			return string.Format(CultureInfo.CurrentCulture, T(de, context), args);
		}

		/// <summary>Datum: deutsch TT.MM.JJJJ, französisch und brasilianisches Portugiesisch TT/MM/JJJJ,
		/// sonst JJJJ-MM-TT.</summary>
		public static string Date(DateTime value)
		{
			string f = "yyyy-MM-dd";
			if(German) f = "dd.MM.yyyy";
			else if((s_cur.Code == "fr") || (s_cur.Code == "pt-BR")) f = "dd'/'MM'/'yyyy";
			return value.ToString(f, CultureInfo.InvariantCulture);
		}

		/// <summary>Datum mit Uhrzeit (HH:mm), Datum wie Date.</summary>
		public static string DateTimeText(DateTime value)
		{
			return (Date(value) + " " + value.ToString("HH:mm", CultureInfo.InvariantCulture));
		}
	}
}
