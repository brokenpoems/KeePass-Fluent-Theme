// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

using KeePassLib;

namespace FluentTheme
{
	/// <summary>Status einer Zeile in der Vorschau. Treffen mehrere zu, gilt der oberste
	/// (Reihenfolge der Prüfung in IconFolderUpdate.Scan).</summary>
	internal enum IconState
	{
		NoMatch,    // Datei ohne passendes Icon
		NoFile,     // Icon ohne passende Datei
		Unused,     // Icon wird nicht (mehr) verwendet
		Ambiguous,  // mehrere Icons oder Dateien gleichen Namens
		Error,      // Datei nicht lesbar oder kein Bild
		Same,       // Bild ist bereits identisch
		Duplicate,  // mögliche Dublette (Zahl am Ende), nur von Hand
		Replace     // wird ersetzt
	}

	/// <summary>Eine Stelle, an der ein Icon verwendet wird: Eintrag oder Gruppe.</summary>
	internal sealed class IconUse
	{
		public PwEntry Entry; // null: Gruppe
		public PwGroup Group; // Gruppe selbst bzw. Gruppe des Eintrags
		public bool History;  // nur in älteren Versionen des Eintrags
		public bool Bin;
	}

	/// <summary>Verwendung eines Icons in der ganzen Datenbank.</summary>
	internal sealed class IconUsage
	{
		public int Entries; // aktuelle Einträge außerhalb des Papierkorbs
		public int Groups;
		public int History; // Einträge außerhalb des Papierkorbs, in deren Chronik das Icon vorkommt
		public int Bin;     // Einträge (samt Chronik) und Gruppen im Papierkorb, jeweils einmal
		public readonly List<IconUse> Uses = new List<IconUse>();

		/// <summary>Alle benutzerdefinierten Icons der Datenbank zählen (nur im Thread der Oberfläche).</summary>
		public static Dictionary<PwUuid, IconUsage> Count(PwDatabase pd)
		{
			Dictionary<PwUuid, IconUsage> d = new Dictionary<PwUuid, IconUsage>();
			foreach(PwCustomIcon ci in pd.CustomIcons) d[ci.Uuid] = new IconUsage();
			if(pd.RootGroup != null) CountGroup(d, pd.RootGroup, pd.RecycleBinUuid, false);
			return d;
		}

		private static IconUsage Find(Dictionary<PwUuid, IconUsage> d, PwUuid pu)
		{
			IconUsage u;
			if((pu == null) || pu.IsZero) return null;
			return (d.TryGetValue(pu, out u) ? u : null);
		}

		private static void CountGroup(Dictionary<PwUuid, IconUsage> d, PwGroup pg, PwUuid puBin, bool inBin)
		{
			// Die Gruppe „Papierkorb“ selbst liegt nicht im Papierkorb, nur ihr Inhalt
			IconUsage u = Find(d, pg.CustomIconUuid);
			if(u != null) u.Add(null, pg, false, inBin);
			if(!inBin && IconTools.IsRecycleBin(pg, puBin)) inBin = true;

			foreach(PwEntry pe in pg.Entries)
			{
				u = Find(d, pe.CustomIconUuid);
				if(u != null) u.Add(pe, pg, false, inBin);
				// Chronik: jeder Eintrag zählt je Icon nur einmal, egal wie viele Versionen es nutzen
				List<IconUsage> seen = new List<IconUsage>();
				if(inBin && (u != null)) seen.Add(u); // im Papierkorb zählt der Eintrag samt Chronik nur einmal
				foreach(PwEntry peH in pe.History)
				{
					u = Find(d, peH.CustomIconUuid);
					if((u == null) || seen.Contains(u)) continue;
					seen.Add(u);
					u.Add(pe, pg, true, inBin);
				}
			}

			foreach(PwGroup pgSub in pg.Groups) CountGroup(d, pgSub, puBin, inBin);
		}

		private void Add(PwEntry pe, PwGroup pg, bool history, bool bin)
		{
			if(bin) ++Bin;
			else if(history) ++History;
			else if(pe != null) ++Entries;
			else ++Groups;
			IconUse iu = new IconUse();
			iu.Entry = pe;
			iu.Group = pg;
			iu.History = history;
			iu.Bin = bin;
			Uses.Add(iu);
		}
	}

	/// <summary>Eine Zeile der Vorschau: ein Icon der Datenbank oder eine Datei ohne Icon.</summary>
	internal sealed class IconRow : IDisposable
	{
		public IconState State;
		public bool IsDuplicate;      // Markierung, auch wenn ein anderer Status Vorrang hat
		public bool Checked;
		public string Name = string.Empty;
		public string FilePath;       // null: keine eindeutige Datei
		public string Hint = string.Empty;

		public PwCustomIcon Icon;     // null: Datei ohne Icon
		public byte[] NewPng;         // umgewandeltes Bild, nur wenn die Zeile angehakt werden kann
		public Size OldSize;
		public Size NewSize;
		public Bitmap OldThumb;
		public Bitmap NewThumb;
		public bool ThumbRequested;   // Datei ohne Icon: Bild wird erst beim Anzeigen geladen

		public int Entries;           // aktuelle Einträge außerhalb des Papierkorbs
		public int Groups;
		public int History;           // Einträge, in deren Chronik das Icon vorkommt
		public int Bin;               // Einträge und Gruppen im Papierkorb
		public List<IconUse> Uses;    // dieselben Stellen einzeln

		public readonly List<string> Similar = new List<string>(); // Dateien, die gemeint sein könnten
		public string SimilarIcon;    // Datei ohne Icon: Name eines ähnlichen Icons
		private IconRow m_before;     // Stand vor der Zuordnung von Hand

		public void SetUsage(IconUsage u)
		{
			Entries = u.Entries;
			Groups = u.Groups;
			History = u.History;
			Bin = u.Bin;
			Uses = u.Uses;
		}

		public bool IsAssigned { get { return (m_before != null); } }

		/// <summary>Nur noch in Chronik oder Papierkorb: von Hand anhaken erlaubt, wenn es genau eine Datei
		/// mit anderem Bild gibt (nur dann ist NewPng gesetzt).</summary>
		public bool CanCheck
		{
			get { return ((NewPng != null) && ((State == IconState.Replace) || (State == IconState.Duplicate) || (State == IconState.Unused))); }
		}

		/// <summary>Datei von Hand zuordnen; Rückgabe: Fehlertext oder null. Danach angehakt, wenn das Bild
		/// anders ist.</summary>
		public string Assign(string file, int thumbSize)
		{
			byte[] kp;
			string err;
			byte[] png = IconTools.Convert(file, out kp, out err);
			if(png == null) return err;
			Unassign();
			IconRow b = new IconRow();
			b.State = State;
			b.Checked = Checked;
			b.FilePath = FilePath;
			b.Hint = Hint;
			b.NewPng = NewPng;
			b.NewSize = NewSize;
			b.NewThumb = NewThumb;
			m_before = b;

			FilePath = file;
			byte[] match = IconTools.Matching(Icon.ImageDataPng, png, kp);
			using(Image img = IconTools.TryLoad(png)) { NewSize = ((img != null) ? img.Size : Size.Empty); }
			NewThumb = IconTools.ThumbFromPng(match ?? png, thumbSize);
			string name = Path.GetFileName(file);
			bool same = (match != null);
			NewPng = (same ? null : png);
			Checked = !same;
			string hint = (same ? L.F("gleiches Bild: {0}", name) : L.F("von Hand zugeordnet: {0}", name));
			if((Entries + Groups) > 0)
			{
				State = (same ? IconState.Same : IconState.Replace);
				Hint = hint;
			}
			else
			{
				State = IconState.Unused;
				Hint = IconFolderUpdate.UnusedText(this) + " · " + hint;
			}
			return null;
		}

		/// <summary>Zuordnung von Hand zurücknehmen.</summary>
		public void Unassign()
		{
			if(m_before == null) return;
			if(NewThumb != null) NewThumb.Dispose();
			State = m_before.State;
			Checked = m_before.Checked;
			FilePath = m_before.FilePath;
			Hint = m_before.Hint;
			NewPng = m_before.NewPng;
			NewSize = m_before.NewSize;
			NewThumb = m_before.NewThumb;
			m_before = null;
		}

		public void Dispose()
		{
			if(m_before != null) { m_before.Dispose(); m_before = null; }
			if(OldThumb != null) { OldThumb.Dispose(); OldThumb = null; }
			if(NewThumb != null) { NewThumb.Dispose(); NewThumb = null; }
		}
	}

	internal sealed class IconApplyResult
	{
		public int Replaced;
		public int Unchanged;
		public int NotSelected; // ohne Haken oder gesperrt
		public readonly List<string> Errors = new List<string>();
	}

	/// <summary>„Icons aus Ordner aktualisieren“ ohne Oberfläche: benutzerdefinierte Icons der
	/// Datenbank über den Namen Bilddateien zuordnen, vergleichen und ersetzen. Der Konstruktor liest
	/// die Datenbank (nur im Thread der Oberfläche), Scan arbeitet danach nur mit diesen Angaben und
	/// darf in einem anderen Thread laufen, Apply ändert die Datenbank.</summary>
	internal sealed class IconFolderUpdate
	{
		private readonly List<PwCustomIcon> m_icons = new List<PwCustomIcon>();
		private readonly Dictionary<PwUuid, IconUsage> m_usage;

		public IconFolderUpdate(PwDatabase pd)
		{
			if(pd == null) throw new ArgumentNullException("pd");
			m_icons.AddRange(pd.CustomIcons);
			m_usage = IconUsage.Count(pd);
		}

		// ---------------------------------------------------------------- Namen

		/// <summary>Schlüssel ohne die einstellige Zahl am Ende („GITHUB 2“ → „GITHUB“); null ohne Zahl, bei mehreren Ziffern oder wenn
		/// der Name nur aus Ziffern besteht.</summary>
		internal static string BaseKey(string key)
		{
			int i = key.Length;
			while((i > 0) && (key[i - 1] >= '0') && (key[i - 1] <= '9')) --i;
			// Nur einstellig: „Windows 10“ oder „Office 2019“ sind Namen, keine Dubletten
			if((key.Length - i != 1) || (i == 0)) return null;
			string s = key.Substring(0, i).TrimEnd();
			return ((s.Length == 0) ? null : s);
		}

		private static bool IsDup(string key, Dictionary<string, List<PwCustomIcon>> icons,
			Dictionary<string, List<string>> files)
		{
			string b = BaseKey(key);
			return ((b != null) && (icons.ContainsKey(b) || files.ContainsKey(b)));
		}

		private static void AddTo<T>(Dictionary<string, List<T>> d, string key, T value)
		{
			List<T> l;
			if(!d.TryGetValue(key, out l))
			{
				l = new List<T>();
				d[key] = l;
			}
			l.Add(value);
		}

		// ---------------------------------------------------------------- Vorschau

		/// <summary>Ordner mit den Icons vergleichen. progress(fertig, gesamt) gibt false zurück, wenn
		/// abgebrochen werden soll; dann ist das Ergebnis null.</summary>
		public List<IconRow> Scan(string folder, int thumbSize, Func<int, int, bool> progress)
		{
			Dictionary<string, List<string>> files = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			foreach(string f in Directory.GetFiles(folder))
			{
				if(IconTools.IsImageExt(Path.GetExtension(f))) AddTo(files, IconTools.Key(Path.GetFileName(f)), f);
			}
			Dictionary<string, List<PwCustomIcon>> icons = new Dictionary<string, List<PwCustomIcon>>(StringComparer.Ordinal);
			foreach(PwCustomIcon ci in m_icons)
			{
				string key = IconTools.Key(ci.Name);
				if(key.Length > 0) AddTo(icons, key, ci);
			}

			List<IconRow> rows = new List<IconRow>();
			bool ok = false;
			try
			{
				int n = 0, loose = 0;
				foreach(KeyValuePair<string, List<string>> kvp in files)
					if(!icons.ContainsKey(kvp.Key)) loose += kvp.Value.Count;
				int total = m_icons.Count + loose;
				foreach(PwCustomIcon ci in m_icons)
				{
					if((progress != null) && !progress(n++, total)) return null;
					rows.Add(IconToRow(ci, icons, files, thumbSize));
				}
				foreach(KeyValuePair<string, List<string>> kvp in files)
				{
					if(icons.ContainsKey(kvp.Key)) continue;
					foreach(string f in kvp.Value)
					{
						IconRow r = new IconRow();
						r.State = IconState.NoMatch;
						r.IsDuplicate = IsDup(kvp.Key, icons, files);
						r.Name = Path.GetFileName(f);
						r.FilePath = f;
						rows.Add(r);
					}
				}
				if(!MatchByImage(rows, files, thumbSize, delegate(int i) { return ((progress == null) || progress(m_icons.Count + Math.Min(i, loose), total)); }))
					return null;
				FindSimilar(rows);
				rows.Sort(CompareRows);
				ok = true;
				return rows;
			}
			finally
			{
				if(!ok) foreach(IconRow r in rows) r.Dispose();
			}
		}

		/// <summary>Höchstens so viele Dateien werden beim Bildvergleich gelesen.</summary>
		internal const int MaxImageSearch = 2000;

		private int m_searched;
		private int m_searchable;

		/// <summary>Beim letzten Scan über das Bild verglichene Dateien.</summary>
		public int Searched { get { return m_searched; } }
		/// <summary>Dateien, die dafür in Frage kamen; größer als Searched: nur ein Teil verglichen.</summary>
		public int Searchable { get { return m_searchable; } }

		/// <summary>Icons ohne eindeutige Datei über das Bild suchen: Heißt die Datei anders
		/// („Benutzer 1“ statt „Benutzer“) oder gibt es den Namen mehrfach, ist das Bild aber schon
		/// gleich, gibt es nichts zu ersetzen. Die Datei steht dann nicht mehr unter „Kein Treffer“.
		/// false: abgebrochen.</summary>
		private bool MatchByImage(List<IconRow> rows, Dictionary<string, List<string>> files, int thumbSize, Func<int, bool> progress)
		{
			List<IconRow> open = new List<IconRow>();
			List<string> own = new List<string>(), cand = new List<string>();
			foreach(IconRow r in rows)
			{
				if(r.State == IconState.NoMatch) cand.Add(r.FilePath);
				else if((r.State == IconState.NoFile) || (r.State == IconState.Ambiguous)) open.Add(r);
			}
			m_searched = m_searchable = 0;
			if(open.Count == 0) return true;
			foreach(IconRow r in open) // bei „Mehrdeutig“ auch die Dateien dieses Namens
			{
				List<string> lf;
				if((r.State != IconState.Ambiguous) || !files.TryGetValue(IconTools.Key(r.Name), out lf)) continue;
				foreach(string f in lf) if(!own.Contains(f)) own.Add(f);
			}
			// Riesige Bildersammlung: zuerst Dateien mit ähnlichem Namen, dann die übrigen bis zur Grenze
			if((own.Count + cand.Count) > MaxImageSearch)
			{
				HashSet<string> stems = new HashSet<string>();
				foreach(IconRow r in open) stems.Add(IconTools.Stem(IconTools.Key(r.Name)) ?? string.Empty);
				List<string> rest = new List<string>();
				foreach(string f in cand)
					(stems.Contains(IconTools.Stem(IconTools.Key(Path.GetFileName(f))) ?? "?") ? own : rest).Add(f);
				cand = rest;
			}
			own.AddRange(cand);
			cand = own;
			m_searchable = cand.Count;
			if(cand.Count > MaxImageSearch) cand.RemoveRange(MaxImageSearch, cand.Count - MaxImageSearch);
			m_searched = cand.Count;

			List<IconTools.PixelImage> px = new List<IconTools.PixelImage>();
			foreach(IconRow r in open) px.Add(IconTools.LoadPixels(r.Icon.ImageDataPng));
			Dictionary<IconRow, string> found = new Dictionary<IconRow, string>();
			Dictionary<IconRow, byte[]> pics = new Dictionary<IconRow, byte[]>(); // Bild des Treffers, für die Vorschau
			for(int i = 0; i < cand.Count; ++i)
			{
				if(!progress(i)) return false;
				byte[] kp;
				string err;
				byte[] png = IconTools.Convert(cand[i], out kp, out err);
				if(png == null) continue;
				IconTools.PixelImage a = IconTools.LoadPixels(png), b = ((kp != null) ? IconTools.LoadPixels(kp) : null);
				string stem = IconTools.Stem(IconTools.Key(Path.GetFileName(cand[i])));
				for(int j = 0; j < open.Count; ++j)
				{
					if(px[j] == null) continue;
					byte[] match = (px[j].Same(a) ? png : px[j].Same(b) ? kp : null);
					if(match == null) continue;
					// Mehrere gleiche Bilder: die Datei mit ähnlichem Namen gewinnt
					if(found.ContainsKey(open[j]) && (stem != IconTools.Stem(IconTools.Key(open[j].Name)))) continue;
					found[open[j]] = cand[i];
					pics[open[j]] = match; // genau die Fassung, die gleich ist
				}
			}

			HashSet<string> used = new HashSet<string>();
			foreach(KeyValuePair<IconRow, string> kvp in found)
			{
				IconRow r = kvp.Key;
				used.Add(kvp.Value);
				r.FilePath = kvp.Value;
				if(r.NewThumb != null) r.NewThumb.Dispose();
				// Nicht neu aus der Datei: Sie kann sich inzwischen geändert haben
				r.NewThumb = IconTools.ThumbFromPng(pics[r], thumbSize);
				r.NewSize = r.OldSize;
				string hint = L.F("gleiches Bild: {0}", Path.GetFileName(kvp.Value));
				if((r.Entries + r.Groups) > 0)
				{
					r.State = IconState.Same;
					r.Hint = hint;
				}
				else
				{
					r.State = IconState.Unused;
					r.Hint = UnusedText(r) + " · " + hint;
				}
			}
			rows.RemoveAll(delegate(IconRow r) { return ((r.State == IconState.NoMatch) && used.Contains(r.FilePath)); });
			return true;
		}

		/// <summary>Hinweis bei ähnlichen Namen („Benutzer“ und „Benutzer 1“). Zugeordnet wird nur von
		/// Hand: Welche der Dateien gemeint ist, lässt sich nicht erraten.</summary>
		private static void FindSimilar(List<IconRow> rows)
		{
			Dictionary<string, List<IconRow>> loose = new Dictionary<string, List<IconRow>>(StringComparer.Ordinal);
			foreach(IconRow r in rows)
			{
				if(r.State != IconState.NoMatch) continue;
				string s = IconTools.Stem(IconTools.Key(r.Name));
				if(s != null) AddTo(loose, s, r);
			}
			foreach(IconRow r in rows)
			{
				if((r.State != IconState.NoFile) && (r.State != IconState.Ambiguous)) continue;
				string s = IconTools.Stem(IconTools.Key(r.Name));
				List<IconRow> l;
				if((s == null) || !loose.TryGetValue(s, out l)) continue;
				List<string> names = new List<string>();
				foreach(IconRow f in l)
				{
					r.Similar.Add(f.FilePath);
					names.Add(f.Name);
					if(f.SimilarIcon == null)
					{
						f.SimilarIcon = r.Name;
						f.IsDuplicate = false; // der Hinweis sagt es genauer
						f.Hint = L.F("ähnlich: Icon „{0}“", r.Name);
					}
				}
				names.Sort(StringComparer.CurrentCultureIgnoreCase);
				r.Similar.Sort(StringComparer.CurrentCultureIgnoreCase);
				if(r.State == IconState.NoFile) r.Hint = L.F("ähnlich: {0}", string.Join(", ", names.ToArray()));
			}
		}

		private IconRow IconToRow(PwCustomIcon ci, Dictionary<string, List<PwCustomIcon>> icons,
			Dictionary<string, List<string>> files, int thumbSize)
		{
			IconRow r = new IconRow();
			r.Icon = ci;
			r.Name = ci.Name;
			IconUsage u = m_usage[ci.Uuid];
			r.Entries = u.Entries;
			r.Groups = u.Groups;
			r.History = u.History;
			r.Bin = u.Bin;
			r.Uses = u.Uses;

			string key = IconTools.Key(ci.Name);
			List<string> lf = null;
			List<PwCustomIcon> li = null;
			if(key.Length > 0)
			{
				files.TryGetValue(key, out lf);
				icons.TryGetValue(key, out li);
				r.IsDuplicate = IsDup(key, icons, files);
			}

			using(Image old = IconTools.TryLoad(ci.ImageDataPng))
			{
				if(old != null)
				{
					r.OldSize = old.Size;
					r.OldThumb = IconTools.Thumb(old, thumbSize);
				}

				if(lf == null)
				{
					r.State = IconState.NoFile;
					return r;
				}

				string err = null;
				byte[] png = null;
				if(lf.Count == 1)
				{
					r.FilePath = lf[0];
					byte[] pngKp;
					png = IconTools.Convert(r.FilePath, out pngKp, out err);
					if(png != null)
					{
						using(Image img = IconTools.TryLoad(png))
						{
							if(img == null)
							{
								png = null;
								err = L.T("Die Datei ist kein lesbares Bild.");
							}
							else
							{
								r.NewSize = img.Size;
								r.NewThumb = IconTools.Thumb(img, thumbSize);
							}
						}
					}

					byte[] match = (((old != null) && (png != null)) ? IconTools.Matching(ci.ImageDataPng, png, pngKp) : null);
					bool same = (match != null);
					if(same && (match != png)) // Vorschau: genau die Fassung, die gleich ist
					{
						if(r.NewThumb != null) r.NewThumb.Dispose();
						r.NewThumb = IconTools.ThumbFromPng(match, thumbSize);
					}
					if((u.Entries + u.Groups) == 0)
					{
						SetUnused(r);
						if((r.History + r.Bin) == 0) { } // nirgends verwendet: bleibt gesperrt
						else if(li.Count > 1) r.Hint += " · " + L.T("Name mehrdeutig");
						else if(png == null) r.Hint += " · " + err;
						else if(same) r.Hint += " · " + L.T("Bild ist schon gleich");
						else r.NewPng = png; // nie automatisch angehakt
					}
					else if(li.Count > 1) SetAmbiguous(r, li, lf);
					else if(png == null)
					{
						r.State = IconState.Error;
						r.Hint = err;
					}
					else if(same)
						r.State = IconState.Same;
					else
					{
						r.State = (r.IsDuplicate ? IconState.Duplicate : IconState.Replace);
						r.Checked = !r.IsDuplicate;
						r.NewPng = png;
						if(old == null) r.Hint = L.T("altes Bild nicht lesbar");
						else if((r.OldSize != r.NewSize) && IconTools.SameMotif(ci.ImageDataPng, png))
							r.Hint = L.F("nur Größe unterschiedlich: {0} → {1}", IconTools.SizeText(r.OldSize), IconTools.SizeText(r.NewSize));
					}
				}
				else if((u.Entries + u.Groups) == 0)
				{
					SetUnused(r);
					if((r.History + r.Bin) > 0) r.Hint += " · " + L.T("Name mehrdeutig");
				}
				else SetAmbiguous(r, li, lf);
			}
			return r;
		}

		private static void SetUnused(IconRow r)
		{
			r.State = IconState.Unused;
			r.Hint = UnusedText(r);
		}

		internal static string UnusedText(IconRow r)
		{
			if((r.History > 0) && (r.Bin > 0)) return L.T("nur noch in Chronik und Papierkorb");
			if(r.History > 0) return L.T("nur noch in der Chronik");
			if(r.Bin > 0) return L.T("nur noch im Papierkorb");
			return L.T("von keinem Eintrag und keiner Gruppe");
		}

		private static void SetAmbiguous(IconRow r, List<PwCustomIcon> li, List<string> lf)
		{
			r.State = IconState.Ambiguous;
			r.Similar.AddRange(lf);
			List<string> names = new List<string>();
			if(lf.Count > 1)
			{
				foreach(string f in lf) names.Add(Path.GetFileName(f));
				names.Sort(StringComparer.CurrentCultureIgnoreCase);
			}
			string s = ((li.Count > 1) ? L.F("{0} Icons mit diesem Namen", li.Count) : string.Empty);
			if(names.Count > 0) s += ((s.Length > 0) ? " · " : string.Empty) + L.F("mehrere Dateien: {0}", string.Join(", ", names.ToArray()));
			r.Hint = s;
		}

		private static int CompareRows(IconRow a, IconRow b)
		{
			int c = Rank(a.State).CompareTo(Rank(b.State));
			if(c != 0) return c;
			c = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
			if(c != 0) return c;
			return string.CompareOrdinal(a.FilePath, b.FilePath);
		}

		/// <summary>Reihenfolge in der Liste: zuerst, was sich ändern lässt.</summary>
		private static int Rank(IconState s)
		{
			switch(s)
			{
				case IconState.Replace: return 0;
				case IconState.Duplicate: return 1;
				case IconState.Error: return 2;
				case IconState.Ambiguous: return 3;
				case IconState.Unused: return 4;
				case IconState.NoFile: return 5;
				case IconState.Same: return 6;
				default: return 7;
			}
		}

		// ---------------------------------------------------------------- Übernehmen

		/// <summary>Angehakte Icons ersetzen. UUID und Name bleiben gleich, damit alle Einträge und
		/// Gruppen das neue Bild zeigen; die Änderungszeit wird gesetzt, damit es beim Synchronisieren
		/// erhalten bleibt. Speichert nicht.</summary>
		public static IconApplyResult Apply(PwDatabase pd, List<IconRow> rows)
		{
			IconApplyResult res = new IconApplyResult();
			foreach(IconRow r in rows)
			{
				if(r.State == IconState.Error)
				{
					res.Errors.Add(Path.GetFileName(r.FilePath) + ": " + r.Hint);
					continue;
				}
				if((r.State == IconState.NoMatch) || (r.State == IconState.NoFile)) continue;
				if(!r.CanCheck || !r.Checked)
				{
					if(r.State == IconState.Same) ++res.Unchanged;
					else ++res.NotSelected;
					continue;
				}

				// Nur ersetzen, wenn das Icon noch genau das aus der Vorschau ist
				int idx = (pd.IsOpen ? pd.CustomIcons.IndexOf(r.Icon) : -1);
				if((idx < 0) || (r.NewPng == null))
				{
					res.Errors.Add(r.Name + ": " + L.T("Das Icon wurde inzwischen geändert."));
					continue;
				}
				PwCustomIcon ci = new PwCustomIcon(r.Icon.Uuid, r.NewPng);
				ci.Name = r.Icon.Name;
				DateTime dt = DateTime.UtcNow;
				DateTime? odtOld = r.Icon.LastModificationTime;
				// Uhr eines anderen PCs ging vor: trotzdem neuer als das alte Bild
				if(odtOld.HasValue && (odtOld.Value >= dt))
				{
					// Fehlerhafte Zeit ganz am Ende des Wertebereichs: nicht überlaufen lassen
					dt = ((odtOld.Value < DateTime.MaxValue.AddSeconds(-1)) ? odtOld.Value.AddSeconds(1) : odtOld.Value);
				}
				ci.LastModificationTime = dt;
				pd.CustomIcons[idx] = ci;
				++res.Replaced;
				// Sofort markieren: Bricht ein späteres Icon ab, fragt KeePass trotzdem nach dem Speichern
				pd.UINeedsIconUpdate = true;
				pd.Modified = true;
			}

			return res;
		}
	}
}