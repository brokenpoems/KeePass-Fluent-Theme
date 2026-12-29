// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;

using KeePass.UI;

using KeePassLib;
using KeePassLib.Utility;

namespace FluentTheme
{
	/// <summary>Ein Icon in einer Gruppe. In Gruppen mit ähnlichen Icons kann es für eine ganze Gruppe
	/// gleicher Bilder stehen (Cluster); dann zählt das Icon, das dort bleibt.</summary>
	internal sealed class MergeNode
	{
		public IconRow Own;
		public MergeGroup Cluster;
		public bool Checked;            // wird mit dem Icon zusammengeführt, das bleibt
		public string Relation = string.Empty;

		public IconRow Row { get { return ((Cluster != null) ? Cluster.Keep.Own : Own); } }
	}

	/// <summary>Icons, die dasselbe zeigen (Similar = false) oder sich nur ähneln (true). Nur gleiche
	/// Bilder sind von sich aus angehakt.</summary>
	internal sealed class MergeGroup
	{
		public bool Similar;
		public MergeNode Keep;
		public readonly List<MergeNode> Nodes = new List<MergeNode>();

		/// <summary>Ein anderes Icon soll bleiben; das bisherige tritt an dessen Stelle.</summary>
		public void SetKeep(MergeNode n)
		{
			if((n == Keep) || !Nodes.Contains(n)) return;
			Keep.Checked = (!Similar || n.Checked);
			n.Checked = false;
			Keep = n;
		}
	}

	internal sealed class MergeResult
	{
		public int Merged;   // entfernte Icons
		public int Changed;  // Einträge und Gruppen mit neuem Verweis
		public readonly List<string> Errors = new List<string>();
	}

	/// <summary>„Doppelte Icons zusammenführen“ ohne Oberfläche. Der Konstruktor liest die Datenbank
	/// (Thread der Oberfläche), Scan darf danach in einem anderen Thread laufen, Apply ändert die
	/// Datenbank.</summary>
	internal sealed class IconMerge
	{
		private const int Small = 16; // Kantenlänge für den schnellen Vorvergleich

		private sealed class Unit
		{
			public MergeNode Node;  // in der Gruppe ähnlicher Icons
			public IconRow Row;
			public byte[] Pic;
			public int Index;
			public IconTools.Motif Motif;
			public readonly HashSet<string> Names = new HashSet<string>();
			public bool Used;       // steht schon in einer Gruppe ähnlicher Icons
		}

		private readonly List<IconRow> m_rows = new List<IconRow>();

		public IconMerge(PwDatabase pd)
		{
			if(pd == null) throw new ArgumentNullException("pd");
			Dictionary<PwUuid, IconUsage> usage = IconUsage.Count(pd);
			foreach(PwCustomIcon ci in pd.CustomIcons)
			{
				IconRow r = new IconRow();
				r.Icon = ci;
				r.Name = (ci.Name ?? string.Empty);
				r.SetUsage(usage[ci.Uuid]);
				m_rows.Add(r);
			}
		}

		// ---------------------------------------------------------------- Suchen

		/// <summary>Gruppen gleicher und ähnlicher Icons; null: abgebrochen. Die Zeilen gehören danach
		/// dem Aufrufer (Dispose über Rows).</summary>
		public List<MergeGroup> Scan(int thumbSize, Func<int, int, bool> progress)
		{
			int total = m_rows.Count * 2, done = 0;
			List<IconRow> rows = new List<IconRow>();
			List<byte[]> pics = new List<byte[]>();
			foreach(IconRow r in m_rows)
			{
				if((progress != null) && !progress(done++, total)) return null;
				using(Image img = IconTools.TryLoad(r.Icon.ImageDataPng))
				{
					if(img == null) continue; // nicht lesbar: lässt sich nicht beurteilen
					r.OldSize = img.Size;
					r.OldThumb = IconTools.Thumb(img, thumbSize);
					using(Image s = GfxUtil.ScaleImage(img, Small, Small)) pics.Add(IconTools.Pixels(s));
				}
				rows.Add(r);
			}

			// 1. Gleiche Bilder: nur genau gleiche, denn sie sind schon angehakt
			List<Unit> units = new List<Unit>();
			List<MergeGroup> same = new List<MergeGroup>();
			for(int i = 0; i < rows.Count; ++i)
			{
				if((progress != null) && !progress(m_rows.Count + i, total)) return null;
				Unit hit = null;
				foreach(Unit u in units)
				{
					if((u.Row.OldSize != rows[i].OldSize) || !Near(u.Pic, pics[i], 2)) continue;
					if(!IconTools.IdenticalImage(u.Row.Icon.ImageDataPng, rows[i].Icon.ImageDataPng)) continue;
					hit = u;
					break;
				}
				if(hit == null)
				{
					hit = new Unit();
					hit.Row = rows[i];
					hit.Pic = pics[i];
					hit.Node = new MergeNode();
					hit.Node.Own = rows[i];
					hit.Index = units.Count;
					units.Add(hit);
					continue;
				}
				if(hit.Node.Cluster == null)
				{
					MergeGroup g = new MergeGroup();
					g.Nodes.Add(hit.Node);
					hit.Node = new MergeNode();
					hit.Node.Cluster = g;
					same.Add(g);
				}
				MergeNode n = new MergeNode();
				n.Own = rows[i];
				hit.Node.Cluster.Nodes.Add(n);
			}
			foreach(MergeGroup g in same)
			{
				Finish(g);
				foreach(MergeNode n in g.Nodes) n.Checked = (n != g.Keep);
			}

			// 2. Ähnliche: gleiches Motiv oder gleicher Name. Jedes Icon muss dem Vorschlag der Gruppe
			// selbst ähneln: Über Ketten (A wie B, B wie C) kämen fremde Icons zusammen.
			foreach(Unit u in units) u.Row = u.Node.Row; // bei gleichen Bildern das, das bleibt
			units.Sort(delegate(Unit a, Unit b)
			{
				return (Better(a.Row, b.Row) ? -1 : Better(b.Row, a.Row) ? 1 : a.Index.CompareTo(b.Index));
			});
			foreach(Unit u in units)
			{
				u.Motif = new IconTools.Motif(u.Row.Icon.ImageDataPng);
				foreach(IconRow r in RowsOf(u.Node))
				{
					string key = IconTools.Key(r.Name);
					if(key.Length > 0) u.Names.Add(key);
				}
			}
			List<MergeGroup> similar = new List<MergeGroup>();
			for(int i = 0; i < units.Count; ++i)
			{
				if((progress != null) && !progress(m_rows.Count + rows.Count, total)) return null;
				if(units[i].Used) continue;
				MergeGroup g = null;
				for(int j = i + 1; j < units.Count; ++j)
				{
					if(units[j].Used) continue;
					if(!units[i].Names.Overlaps(units[j].Names) && !units[i].Motif.Matches(units[j].Motif)) continue;
					if(g == null)
					{
						g = new MergeGroup();
						g.Similar = true;
						g.Keep = units[i].Node;
						g.Nodes.Add(units[i].Node);
						similar.Add(g);
					}
					units[j].Used = true;
					g.Nodes.Add(units[j].Node);
				}
			}

			Comparison<MergeGroup> byName = delegate(MergeGroup a, MergeGroup b)
			{
				return string.Compare(a.Keep.Row.Name, b.Keep.Row.Name, StringComparison.CurrentCultureIgnoreCase);
			};
			same.Sort(byName);
			similar.Sort(byName);
			same.AddRange(similar);
			foreach(MergeGroup g in same) UpdateRelations(g);
			return same;
		}

		/// <summary>Alle gelesenen Icons, zum Freigeben der Bilder.</summary>
		public List<IconRow> Rows { get { return m_rows; } }

		private static List<IconRow> RowsOf(MergeNode n)
		{
			List<IconRow> l = new List<IconRow>();
			if(n.Cluster == null) l.Add(n.Own);
			else foreach(MergeNode c in n.Cluster.Nodes) l.Add(c.Own);
			return l;
		}

		/// <summary>Mittlere Abweichung zweier Kleinbilder höchstens max?</summary>
		private static bool Near(byte[] a, byte[] b, int max)
		{
			long sum = 0, lim = (long)max * a.Length;
			for(int i = 0; i < a.Length; ++i)
			{
				sum += Math.Abs(a[i] - b[i]);
				if(sum > lim) return false;
			}
			return true;
		}

		/// <summary>Vorschlag, welches Icon bleibt: das größte, sonst das meistverwendete.</summary>
		private static void Finish(MergeGroup g)
		{
			g.Keep = g.Nodes[0];
			foreach(MergeNode n in g.Nodes) if(Better(n.Row, g.Keep.Row)) g.Keep = n;
		}

		private static bool Better(IconRow a, IconRow b)
		{
			int c = (a.OldSize.Width * a.OldSize.Height).CompareTo(b.OldSize.Width * b.OldSize.Height);
			if(c == 0) c = (a.Entries + a.Groups).CompareTo(b.Entries + b.Groups);
			if(c == 0) c = (a.History + a.Bin).CompareTo(b.History + b.Bin);
			// „GitHub“ vor „GitHub 2“, mit Namen vor ohne
			if(c == 0) c = (a.Name.Length > 0).CompareTo(b.Name.Length > 0);
			if(c == 0) c = (IconFolderUpdate.BaseKey(IconTools.Key(a.Name)) == null).CompareTo(IconFolderUpdate.BaseKey(IconTools.Key(b.Name)) == null);
			return (c > 0);
		}

		/// <summary>Texte „gleiches Bild“ usw., bezogen auf das Icon, das bleibt.</summary>
		public static void UpdateRelations(MergeGroup g)
		{
			IconRow keep = g.Keep.Row;
			foreach(MergeNode n in g.Nodes)
			{
				if(n == g.Keep) n.Relation = string.Empty;
				else if(!g.Similar) n.Relation = L.T("gleiches Bild");
				else n.Relation = Compare(keep, n.Row);
			}
		}

		private static string Compare(IconRow keep, IconRow r)
		{
			if(IconTools.SameMotif(keep.Icon.ImageDataPng, r.Icon.ImageDataPng))
				return ((keep.OldSize != r.OldSize) ? L.T("gleiches Motiv, andere Größe") : L.T("fast gleiches Bild"));
			string a = IconTools.Key(keep.Name), b = IconTools.Key(r.Name);
			if((a.Length > 0) && (a == b)) return L.T("gleicher Name, anderes Bild");
			return L.T("anderes Bild");
		}

		// ---------------------------------------------------------------- Zusammenführen

		/// <summary>Verweise umstellen und die überzähligen Icons löschen. Reihenfolge: erst alle Verweise
		/// (auch Chronik und Papierkorb), dann prüfen, dann löschen; KeePass setzt sonst Einträge mit
		/// gelöschtem Icon auf das Standardsymbol zurück. Speichert nicht.</summary>
		public static MergeResult Apply(PwDatabase pd, List<MergeGroup> groups)
		{
			MergeResult res = new MergeResult();
			if((pd == null) || !pd.IsOpen || (pd.RootGroup == null)) return res;

			Dictionary<PwUuid, PwUuid> map = new Dictionary<PwUuid, PwUuid>();
			foreach(MergeGroup g in groups)
			{
				IconRow keep = g.Keep.Row;
				foreach(MergeNode n in g.Nodes)
				{
					if((n == g.Keep) || !n.Checked) continue;
					if((pd.CustomIcons.IndexOf(keep.Icon) < 0) || (pd.CustomIcons.IndexOf(n.Row.Icon) < 0))
						res.Errors.Add(n.Row.Name + ": " + L.T("Das Icon wurde inzwischen geändert."));
					else map[n.Row.Icon.Uuid] = keep.Icon.Uuid;
				}
			}
			if(map.Count == 0) return res;

			// Vor der ersten Änderung markieren: Bei einem Abbruch fragt KeePass trotzdem nach dem Speichern
			pd.Modified = true;
			pd.UINeedsIconUpdate = true;
			DateTime now = DateTime.UtcNow;
			MapGroup(pd.RootGroup, map, now, res);

			// Nur löschen, was wirklich nirgends mehr vorkommt
			List<PwUuid> del = new List<PwUuid>();
			foreach(KeyValuePair<PwUuid, IconUsage> kvp in IconUsage.Count(pd))
				if(map.ContainsKey(kvp.Key) && (kvp.Value.Uses.Count == 0)) del.Add(kvp.Key);
			pd.DeleteCustomIcons(del);
			res.Merged = del.Count;
			return res;
		}

		/// <summary>Ziel eines Icons, auch über mehrere Schritte (Dublette einer Dublette).</summary>
		private static bool Target(Dictionary<PwUuid, PwUuid> map, PwUuid pu, out PwUuid to)
		{
			to = pu;
			if((pu == null) || pu.IsZero) return false;
			PwUuid next;
			for(int i = 0; (i <= map.Count) && map.TryGetValue(to, out next); ++i) to = next;
			return !to.Equals(pu);
		}

		private static void MapGroup(PwGroup pg, Dictionary<PwUuid, PwUuid> map, DateTime now, MergeResult res)
		{
			PwUuid to;
			if(Target(map, pg.CustomIconUuid, out to))
			{
				pg.CustomIconUuid = to;
				pg.LastModificationTime = Later(pg.LastModificationTime, now);
				++res.Changed;
			}
			foreach(PwEntry pe in pg.Entries)
			{
				bool changed = false;
				if(Target(map, pe.CustomIconUuid, out to))
				{
					pe.CustomIconUuid = to;
					// Beim Synchronisieren gewinnt der neuere Eintrag: Mit altem Datum bliebe auf dem anderen
					// PC der Verweis auf das gelöschte Icon, und KeePass setzte es dort zurück
					pe.LastModificationTime = Later(pe.LastModificationTime, now);
					changed = true;
				}
				foreach(PwEntry peH in pe.History) // Datum bleibt: daran erkennt KeePass die Versionen
				{
					if(!Target(map, peH.CustomIconUuid, out to)) continue;
					peH.CustomIconUuid = to;
					changed = true;
				}
				if(changed) ++res.Changed;
			}
			foreach(PwGroup pgSub in pg.Groups) MapGroup(pgSub, map, now, res);
		}

		/// <summary>Jetzt, aber immer später als bisher (Uhr eines anderen PCs ging vor).</summary>
		private static DateTime Later(DateTime old, DateTime now)
		{
			if(old < now) return now;
			return ((old < DateTime.MaxValue.AddSeconds(-1)) ? old.AddSeconds(1) : old);
		}
	}
}