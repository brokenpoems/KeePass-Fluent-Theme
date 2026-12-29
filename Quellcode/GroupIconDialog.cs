// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

using KeePassLib;

namespace FluentTheme
{
	/// <summary>„Icon für mehrere Gruppen setzen“: links das Icon, rechts die Gruppen. Ändert selbst
	/// nichts; mit „Übernehmen“ (DialogResult.OK) weist der Aufrufer Choice den angehakten Gruppen aus
	/// Nodes zu.</summary>
	internal sealed class GroupIconDialog : FluentDialog
	{
		private readonly PwDatabase m_pd;
		private readonly List<GroupNode> m_nodes;
		private readonly IconPictures m_pics;
		private readonly Label m_backup;
		private readonly Label m_head1;
		private readonly Label m_head2;
		private readonly Label m_chosen;
		private readonly Label m_note;
		private readonly Label m_checked;
		private readonly Label m_sum1;
		private readonly Label m_sum2;
		private readonly IconGrid m_grid;
		private readonly GroupListView m_list;
		private readonly FluentTextField m_findIcon;
		private readonly FluentTextField m_find;
		private readonly FluentDropDown m_filter;
		private readonly AboutDialog.InfoButton m_file;
		private readonly AboutDialog.InfoButton m_all;
		private readonly AboutDialog.InfoButton m_none;
		private readonly AboutDialog.InfoButton m_apply;
		private readonly AboutDialog.InfoButton m_cancel;
		private readonly string m_startDir;
		private GroupNode m_like; // Filter „mit demselben Icon wie die markierte Gruppe“
		private bool m_ready;

		/// <summary>current: im Baum markierte Gruppe; check: diese gleich anhaken (Rechtsklick).
		/// standard: eingebaute Symbole in der Reihenfolge von PwIcon.</summary>
		public GroupIconDialog(Palette p, PwDatabase pd, PwGroup current, bool check, IList<Image> standard, string startDir) :
			base(p, L.T("Icon für mehrere Gruppen setzen"), "FluentThemeGroupIcon")
		{
			m_pd = pd;
			m_startDir = startDir;
			m_nodes = GroupIcons.Load(pd);
			m_pics = new IconPictures(pd, standard);

			Font bold = new Font("Segoe UI Semibold", 10.5f);
			m_backup = MakeBackupNote();
			m_head1 = MakeLabel(L.T("1. Icon wählen"), p.Text);
			m_head1.Font = bold;
			m_head2 = MakeLabel(L.T("2. Gruppen anhaken"), p.Text);
			m_head2.Font = bold;
			m_chosen = MakeLabel(string.Empty, p.Text);
			m_note = MakeLabel(string.Empty, p.Sub);
			m_checked = MakeLabel(string.Empty, p.Sub);
			m_sum1 = MakeLabel(string.Empty, p.Text);
			m_sum1.Font = bold;
			m_sum2 = MakeLabel(string.Empty, p.Sub);

			m_grid = new IconGrid(p, k, m_pics);
			m_grid.TabIndex = 1;
			m_grid.ChoiceChanged += delegate { m_note.Text = string.Empty; UpdateState(); };
			m_file = new AboutDialog.InfoButton(L.T("Bilddatei wählen …"), "open", false, p, k);
			m_file.TabIndex = 2;
			m_file.Click += delegate { PickFile(); };

			m_findIcon = new FluentTextField(p, k, L.T("Icon suchen"));
			m_findIcon.TabIndex = 0;
			m_findIcon.TextChanged += delegate { m_grid.SetFilter(m_findIcon.Value); };

			m_find = new FluentTextField(p, k, L.T("Gruppe suchen"));
			m_find.TabIndex = 3;
			m_find.TextChanged += delegate { ApplyFilter(); };
			m_filter = new FluentDropDown(p, k, L.T("Filter"), new string[] { L.T("Alle"), L.T("Nur ohne eigenes Icon"),
				L.T("Nur mit demselben Icon wie die markierte Gruppe") });
			m_filter.TabIndex = 4;
			m_filter.SelectedIndexChanged += delegate
			{
				m_like = ((m_filter.SelectedIndex == 2) ? m_list.Current : null);
				ApplyFilter();
			};
			m_list = new GroupListView(p, k, m_nodes, m_pics);
			m_list.TabIndex = 5;
			m_list.Message = L.T("Keine Gruppe gefunden.");
			m_list.CheckedChanged += delegate { UpdateState(); };
			m_all = new AboutDialog.InfoButton(L.T("Alle sichtbaren anhaken"), "selectall", false, p, k);
			m_all.TabIndex = 6;
			m_all.Click += delegate { m_list.CheckVisible(); };
			m_none = new AboutDialog.InfoButton(L.T("Keine"), "clear", false, p, k);
			m_none.TabIndex = 7;
			m_none.Click += delegate { m_list.CheckNone(); };

			m_cancel = new AboutDialog.InfoButton(L.T("Abbrechen"), null, false, p, k);
			m_cancel.DialogResult = DialogResult.Cancel;
			m_cancel.TabIndex = 8;
			m_apply = new AboutDialog.InfoButton(L.T("Übernehmen"), "apply", true, p, k);
			m_apply.DialogResult = DialogResult.OK;
			m_apply.TabIndex = 9;
			AboutDialog.InfoButton.SameWidth(new AboutDialog.InfoButton[] { m_cancel, m_apply });
			this.Controls.AddRange(new Control[] { m_findIcon, m_grid, m_file, m_find, m_filter, m_list, m_all, m_none, m_cancel, m_apply });
			// Kein AcceptButton: Enter im Suchfeld soll nichts übernehmen
			this.CancelButton = m_cancel;

			this.MinSize = new Size(S(900), S(566));
			this.ClientSize = new Size(S(1040), S(746));
			m_ready = true;
			LayoutAll();

			GroupNode cur = m_nodes.Find(delegate(GroupNode n) { return (n.Group == current); });
			if((cur != null) && check) cur.Checked = true;
			ApplyFilter();
			m_list.Show(cur);
		}

		public IconChoice Choice
		{
			get { return m_grid.Choice; }
		}

		public List<GroupNode> Nodes
		{
			get { return m_nodes; }
		}

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);
			if(disposing) m_pics.Dispose();
		}

		private void LayoutAll()
		{
			if(!m_ready) return;
			int pad = S(24), gap = S(24), row = S(36);
			int w = this.ClientSize.Width - 2 * pad;
			int lw = S(300);
			int rx = pad + lw + gap, rw = w - lw - gap;
			int y = S(16);
			m_backup.Bounds = new Rectangle(pad, y, w, S(WarningBox.BoxHeight));
			y += S(WarningBox.BoxHeight) + S(10);
			m_head1.Bounds = new Rectangle(pad, y, lw, S(24));
			m_head2.Bounds = new Rectangle(rx, y, rw, S(24));
			y += S(32);

			int foot = S(44);
			int fy = this.ClientSize.Height - S(20) - foot;
			int by = fy - S(20) - row; // Knöpfe unter Raster und Liste

			m_findIcon.Bounds = new Rectangle(pad, y, lw, row);
			int fw = Math.Min(S(370), (int)(rw * 0.58));
			m_find.Bounds = new Rectangle(rx, y, rw - fw - S(10), row);
			m_filter.Bounds = new Rectangle(rx + rw - fw, y, fw, row);
			y += row + S(10);
			int h = Math.Max(S(120), by - S(10) - y);
			m_list.Bounds = new Rectangle(rx, y, rw, h);
			// Unter dem Raster zwei Zeilen: gewähltes Icon und Hinweis
			int two = S(38);
			m_grid.Bounds = new Rectangle(pad, y, lw, h - two - S(8));
			m_chosen.Bounds = new Rectangle(pad, m_grid.Bottom + S(8), lw, S(20));
			m_note.Bounds = new Rectangle(pad, m_chosen.Bottom, lw, S(18));

			// Knopfleisten linksbündig unter Raster und Liste (globale Regel)
			m_file.Location = new Point(pad, by);
			m_all.Location = new Point(rx, by);
			m_none.Location = new Point(m_all.Right + S(10), by);
			int cx = m_none.Right + S(16);
			m_checked.Bounds = new Rectangle(cx, by, Math.Max(S(40), rx + rw - cx), row);

			m_apply.Location = new Point(pad + w - m_apply.Width, fy + (foot - m_apply.Height) / 2);
			m_cancel.Location = new Point(m_apply.Left - S(10) - m_cancel.Width, m_apply.Top);
			int sw = m_cancel.Left - S(16) - pad;
			m_sum1.Bounds = new Rectangle(pad, fy, sw, S(24));
			m_sum2.Bounds = new Rectangle(pad, fy + S(23), sw, S(20));
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			LayoutAll();
		}

		// ---------------------------------------------------------------- Gruppen

		private void ApplyFilter()
		{
			string find = m_find.Value.Trim();
			int mode = m_filter.SelectedIndex;
			bool flat = ((find.Length > 0) || (mode != 0));
			List<int> l = new List<int>();
			for(int i = 0; i < m_nodes.Count; ++i)
			{
				PwGroup pg = m_nodes[i].Group;
				if((find.Length > 0) && (pg.Name.IndexOf(find, StringComparison.CurrentCultureIgnoreCase) < 0)) continue;
				if((mode == 1) && m_nodes[i].HasOwnIcon) continue;
				if((mode == 2) && (m_like != null) && !SameIcon(pg, m_like.Group)) continue;
				l.Add(i);
			}
			m_list.SetVisible(l, flat);
			UpdateState();
		}

		private static bool SameIcon(PwGroup a, PwGroup b)
		{
			if(!a.CustomIconUuid.Equals(b.CustomIconUuid)) return false;
			return (!a.CustomIconUuid.IsZero || (a.IconId == b.IconId));
		}

		private void UpdateState()
		{
			IconChoice ch = m_grid.Choice;
			m_list.Choice = ch;
			int all = 0, change = 0, own = 0, have = 0;
			foreach(GroupNode n in m_nodes)
			{
				if(!n.Checked) continue;
				++all;
				if(ch == null) continue;
				if(ch.IsIconOf(n.Group)) { ++have; continue; }
				++change;
				if(n.HasOwnIcon) ++own;
			}
			int hidden = all - m_list.CheckedVisible;
			m_checked.Text = L.F("Angehakt: {0}", all) + ((hidden > 0) ? (" · " + L.F("davon ausgeblendet: {0}", hidden)) : string.Empty);
			m_chosen.Text = ((ch == null) ? L.T("Noch kein Icon gewählt") : L.F("Gewählt: {0}", m_pics.NameOf(ch)));

			if((ch == null) || (all == 0))
			{
				m_sum1.Text = string.Empty;
				m_sum2.Text = ((ch == null) ? L.T("Bitte links ein Icon wählen.") : L.T("Bitte rechts Gruppen anhaken."));
			}
			else
			{
				m_sum1.Text = ((change == 1) ? L.T("1 Gruppe ändern") : L.F("{0} Gruppen ändern", change));
				string s = L.F("Davon mit eigenem Icon: {0}", own);
				if(have > 0) s += " · " + L.F("Haben das Icon schon: {0}", have);
				m_sum2.Text = s;
			}
			m_apply.Enabled = (change > 0);
		}

		// ---------------------------------------------------------------- Bilddatei

		private void PickFile()
		{
			try
			{
				using(OpenFileDialog d = new OpenFileDialog())
				{
					d.Title = L.T("Bilddatei wählen");
					d.Filter = L.T("Bilder") + "|*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.gif";
					d.RestoreDirectory = true;
					if(!string.IsNullOrEmpty(m_startDir) && Directory.Exists(m_startDir)) d.InitialDirectory = m_startDir;
					if(d.ShowDialog(this) == DialogResult.OK) UseFile(d.FileName);
				}
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				MessageBox.Show(this, ex.Message, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}

		/// <summary>Bild übernehmen: Gibt es dasselbe Bild schon, wird das vorhandene Icon gewählt. Gibt
		/// es nur den Namen schon, wird nachgefragt.</summary>
		internal void UseFile(string file)
		{
			byte[] pngKp;
			string err;
			byte[] png = IconTools.Convert(file, out pngKp, out err);
			if(png == null)
			{
				MessageBox.Show(this, Path.GetFileName(file) + ": " + err, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return;
			}
			string name = IconTools.StripExt(Path.GetFileName(file));
			PwCustomIcon same = GroupIcons.FindSameImage(m_pd.CustomIcons, png, pngKp, name);
			if(same != null)
			{
				ChooseExisting(same);
				m_note.Text = L.T("Bild ist schon in der Datenbank.");
				return;
			}
			PwCustomIcon other = GroupIcons.FindName(m_pd.CustomIcons, name);
			if(other != null)
			{
				using(IconNameDialog d = new IconNameDialog(P, m_pd, name, other, png))
				{
					DialogResult dr = d.ShowDialog(this);
					if(dr == DialogResult.Yes) // vorhandenes verwenden
					{
						ChooseExisting(other);
						return;
					}
					if(dr != DialogResult.OK) return;
					name = d.IconName;
				}
			}
			PwCustomIcon ci = new PwCustomIcon(new PwUuid(true), png);
			ci.Name = name;
			m_findIcon.Value = string.Empty; // sonst wäre das gewählte Icon evtl. ausgeblendet
			m_grid.SetNew(ci);
			m_note.Text = L.T("Neues Icon, wird beim Übernehmen angelegt.");
		}

		private void ChooseExisting(PwCustomIcon ci)
		{
			m_findIcon.Value = string.Empty;
			m_grid.Choose(ci);
		}
	}

	/// <summary>Bilder und Namen der Icons für Raster und Gruppenliste. Eigene Icons werden erst beim
	/// Anzeigen entpackt.</summary>
	internal sealed class IconPictures : IDisposable
	{
		private readonly PwDatabase m_pd;
		private readonly IList<Image> m_std;
		private readonly Dictionary<PwUuid, PwCustomIcon> m_custom = new Dictionary<PwUuid, PwCustomIcon>();
		private readonly Dictionary<string, Bitmap> m_cache = new Dictionary<string, Bitmap>();

		public IconPictures(PwDatabase pd, IList<Image> standard)
		{
			m_pd = pd;
			m_std = standard;
			foreach(PwCustomIcon ci in pd.CustomIcons) m_custom[ci.Uuid] = ci;
		}

		public void Dispose()
		{
			foreach(Bitmap b in m_cache.Values) if(b != null) b.Dispose();
			m_cache.Clear();
			foreach(Image img in m_std) if(img != null) img.Dispose();
			m_std.Clear();
		}

		public IList<PwCustomIcon> CustomIcons { get { return m_pd.CustomIcons; } }
		public int StandardCount { get { return m_std.Count; } }

		public static string NameOf(PwCustomIcon ci)
		{
			return (string.IsNullOrEmpty(ci.Name) ? L.T("(ohne Namen)") : ci.Name);
		}

		public string NameOf(IconChoice ch)
		{
			return ((ch.Custom != null) ? NameOf(ch.Custom) : L.F("Eingebautes Symbol {0}", (int)ch.Standard));
		}

		public string NameOf(PwGroup pg)
		{
			PwCustomIcon ci;
			if(pg.CustomIconUuid.IsZero) return L.T("Eingebautes Symbol");
			return (m_custom.TryGetValue(pg.CustomIconUuid, out ci) ? NameOf(ci) : L.T("(ohne Namen)"));
		}

		/// <summary>Bild mittig in das Rechteck zeichnen; size: Kantenlänge eigener Icons.</summary>
		public void Draw(Graphics g, Rectangle r, PwIcon standard, PwCustomIcon custom, int size)
		{
			Image img = null;
			if(custom != null)
			{
				Bitmap b;
				string key = custom.Uuid.ToHexString() + size.ToString();
				if(!m_cache.TryGetValue(key, out b))
				{
					using(Image src = IconTools.TryLoad(custom.ImageDataPng))
						b = ((src != null) ? IconTools.Thumb(src, size) : null);
					m_cache[key] = b;
				}
				img = b;
			}
			else if(((int)standard >= 0) && ((int)standard < m_std.Count)) img = m_std[(int)standard];
			if(img == null) return;
			g.DrawImage(img, new Rectangle(r.X + (r.Width - img.Width) / 2, r.Y + (r.Height - img.Height) / 2, img.Width, img.Height));
		}

		public void Draw(Graphics g, Rectangle r, PwGroup pg, int size)
		{
			PwCustomIcon ci = null;
			if(!pg.CustomIconUuid.IsZero) m_custom.TryGetValue(pg.CustomIconUuid, out ci);
			Draw(g, r, pg.IconId, ci, size);
		}
	}

	/// <summary>Raster mit neuem, eigenen und eingebauten Icons. Die Auswahl ist das gewählte
	/// Icon.</summary>
	internal sealed class IconGrid : ScrollCard
	{
		private readonly IconPictures m_pics;
		private readonly List<IconChoice> m_all = new List<IconChoice>();
		private readonly List<IconChoice> m_items = new List<IconChoice>(); // sichtbar (Suche)
		private IconChoice m_choice; // bleibt gewählt, auch wenn die Suche es ausblendet
		private string m_filter = string.Empty;
		private readonly List<Rectangle> m_rects = new List<Rectangle>();
		private readonly List<KeyValuePair<string, int>> m_heads = new List<KeyValuePair<string, int>>();
		private PwCustomIcon m_new;
		private int m_height;
		private int m_width = -1;

		public event EventHandler ChoiceChanged;

		public IconGrid(Palette p, float scale, IconPictures pics) : base(p, scale, L.T("Icon wählen"))
		{
			m_pics = pics;
			this.Message = L.T("Kein Icon gefunden.");
			Fill();
		}

		public IconChoice Choice
		{
			get { return m_choice; }
		}

		private void Fill()
		{
			m_all.Clear();
			if(m_new != null) m_all.Add(new IconChoice(m_new, true));
			List<PwCustomIcon> l = new List<PwCustomIcon>(m_pics.CustomIcons);
			l.Sort(delegate(PwCustomIcon a, PwCustomIcon b)
			{
				// Icons ohne Namen ans Ende
				bool ea = string.IsNullOrEmpty(a.Name), eb = string.IsNullOrEmpty(b.Name);
				if(ea != eb) return (ea ? 1 : -1);
				int c = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
				return ((c != 0) ? c : a.Uuid.CompareTo(b.Uuid));
			});
			foreach(PwCustomIcon ci in l) m_all.Add(new IconChoice(ci, false));
			for(int i = 0; i < m_pics.StandardCount; ++i) m_all.Add(new IconChoice((PwIcon)i));
			ApplyFilter();
		}

		/// <summary>Nur Icons zeigen, deren Name den Text enthält. Eingebaute Symbole haben in KeePass
		/// keinen Namen; bei ihnen zählen Nummer und englische Bezeichnung (PwIcon).</summary>
		public void SetFilter(string text)
		{
			m_filter = (text ?? string.Empty).Trim();
			ApplyFilter();
			SetTop(0);
		}

		private void ApplyFilter()
		{
			m_items.Clear();
			foreach(IconChoice c in m_all)
			{
				if((m_filter.Length == 0) || (SearchText(c).IndexOf(m_filter, StringComparison.CurrentCultureIgnoreCase) >= 0))
					m_items.Add(c);
			}
			m_width = -1;
			Arrange();
			ItemsChanged((m_choice != null) ? m_items.IndexOf(m_choice) : -1);
		}

		private static string SearchText(IconChoice c)
		{
			return ((c.Custom != null) ? c.Custom.Name : (((int)c.Standard).ToString() + " " + c.Standard.ToString()));
		}

		/// <summary>Neues, noch nicht gespeichertes Icon anzeigen und wählen.</summary>
		public void SetNew(PwCustomIcon ci)
		{
			m_new = ci;
			m_choice = null;
			m_filter = string.Empty;
			Fill();
			SelectItem(0);
		}

		/// <summary>Vorhandenes eigenes Icon wählen; es darf nicht ausgeblendet sein.</summary>
		public void Choose(PwCustomIcon ci)
		{
			int i = m_items.FindIndex(delegate(IconChoice c) { return (c.Custom == ci); });
			if(i >= 0) SelectItem(i);
		}

		private void Arrange()
		{
			if(m_width == this.Width) return;
			m_width = this.Width;
			m_rects.Clear();
			m_heads.Clear();
			int q = S(42), left = S(10);
			int cols = Math.Max(1, (this.Width - left - S(16)) / q);
			int y = 0, col = 0, kind = -1;
			for(int i = 0; i < m_items.Count; ++i)
			{
				int kn = (m_items[i].IsNew ? 0 : ((m_items[i].Custom != null) ? 1 : 2));
				if(kn != kind)
				{
					if(col > 0) { y += q; col = 0; }
					kind = kn;
					m_heads.Add(new KeyValuePair<string, int>((kn == 0) ? L.T("Neu") : ((kn == 1) ? L.T("Eigene Icons") :
						L.T("Eingebaute Symbole")), y));
					y += S(28);
				}
				m_rects.Add(new Rectangle(left + col * q, y, q, q));
				if(++col == cols) { col = 0; y += q; }
			}
			m_height = y + ((col > 0) ? q : 0);
		}

		protected override void OnResize(EventArgs e)
		{
			Arrange();
			base.OnResize(e);
		}

		protected override int ItemCount { get { return m_items.Count; } }
		protected override int ContentHeight { get { return m_height; } }
		protected override Rectangle ItemBounds(int i) { return m_rects[i]; }
		protected override AccessibleRole ItemRole { get { return AccessibleRole.RadioButton; } }
		protected override AccessibleStates ItemStates(int i) { return ((i == Selected) ? AccessibleStates.Checked : AccessibleStates.None); }
		protected override void ItemAction(int i) { }
		protected override string ItemTip(int i)
		{
			IconChoice c = m_items[i];
			// Englische Bezeichnung dazu: Danach lässt sich suchen
			return m_pics.NameOf(c) + ((c.Custom == null) ? (" (" + c.Standard.ToString() + ")") : string.Empty);
		}

		protected override string ItemAccName(int i) { return ItemTip(i); }

		protected override int ItemAt(int x, int y)
		{
			for(int i = 0; i < m_rects.Count; ++i) if(m_rects[i].Contains(x, y)) return i;
			return -1;
		}

		protected override void OnSelected()
		{
			m_choice = m_items[Selected];
			if(ChoiceChanged != null) ChoiceChanged(this, EventArgs.Empty);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			int q = S(42);
			switch(e.KeyData)
			{
				case Keys.Left: SelectItem(Selected - 1); break;
				case Keys.Right: SelectItem(Selected + 1); break;
				case Keys.Up: MoveRow(-1); break;
				case Keys.Down: MoveRow(1); break;
				case Keys.PageUp: for(int i = Body.Height / q; i > 1; --i) MoveRow(-1); break;
				case Keys.PageDown: for(int i = Body.Height / q; i > 1; --i) MoveRow(1); break;
				case Keys.Home: SelectItem(0); break;
				case Keys.End: SelectItem(ItemCount - 1); break;
				default: return;
			}
			e.Handled = true;
		}

		/// <summary>Eine Zeile nach oben oder unten, möglichst in derselben Spalte.</summary>
		private void MoveRow(int dir)
		{
			if(Selected < 0) { SelectItem(0); return; }
			Rectangle r = m_rects[Selected];
			int best = -1;
			for(int i = Selected + dir; (i >= 0) && (i < m_rects.Count); i += dir)
			{
				if(m_rects[i].Y == r.Y) continue;
				if((best >= 0) && (m_rects[i].Y != m_rects[best].Y)) break;
				if((best < 0) || (Math.Abs(m_rects[i].X - r.X) < Math.Abs(m_rects[best].X - r.X))) best = i;
			}
			if(best >= 0) SelectItem(best);
		}

		protected override void PaintContent(Graphics g, Rectangle body)
		{
			foreach(KeyValuePair<string, int> h in m_heads)
			{
				Rectangle r = OnScreen(new Rectangle(S(14), h.Value, this.Width - S(28), S(28)));
				if(r.IntersectsWith(body)) TextRenderer.DrawText(g, h.Key, SmallFont, r, P.Sub, Tf);
			}
			for(int i = 0; i < m_items.Count; ++i)
			{
				Rectangle r = OnScreen(m_rects[i]);
				if(!r.IntersectsWith(body)) continue;
				r.Inflate(-S(2), -S(2));
				if(i == Selected)
				{
					Gfx.Fill(g, r, S(4), P.Sel);
					Gfx.Stroke(g, r, S(4), P.Pill);
				}
				else if(i == Hover) Gfx.Fill(g, r, S(4), P.Hover);
				m_pics.Draw(g, r, m_items[i].Standard, m_items[i].Custom, S(24));
			}
		}
	}

	/// <summary>Gruppen mit Häkchen und aktuellem Icon. Ohne Filter eingerückt wie im Baum, mit Filter
	/// nur die Treffer samt Pfad.</summary>
	internal sealed class GroupListView : CheckListView
	{
		private readonly List<GroupNode> m_nodes;
		private readonly IconPictures m_pics;
		private readonly ContextMenuStrip m_menu;
		private readonly ToolStripMenuItem m_miSub;
		private List<int> m_vis = new List<int>();
		private bool m_flat;
		private GroupNode m_current; // zuletzt markierte Gruppe, auch wenn sie gerade ausgeblendet ist
		private IconChoice m_choice;

		public GroupListView(Palette p, float scale, List<GroupNode> nodes, IconPictures pics) :
			base(p, scale, L.T("Gruppen anhaken"))
		{
			m_nodes = nodes;
			m_pics = pics;
			m_menu = FluentMenu.Create(p, scale);
			m_miSub = new ToolStripMenuItem(L.T("Untergruppen mit anhaken"));
			m_miSub.Click += delegate { CheckWithSubgroups(); };
			m_menu.Items.Add(m_miSub);
		}

		protected override void Dispose(bool disposing)
		{
			if(disposing) m_menu.Dispose();
			base.Dispose(disposing);
		}

		public GroupNode Current { get { return m_current; } }

		public IconChoice Choice
		{
			set
			{
				if(m_choice == value) return;
				m_choice = value;
				Invalidate();
			}
		}

		public int CheckedVisible
		{
			get
			{
				int n = 0;
				foreach(int i in m_vis) if(m_nodes[i].Checked) ++n;
				return n;
			}
		}

		public void SetVisible(List<int> vis, bool flat)
		{
			m_vis = vis;
			m_flat = flat;
			ItemsChanged((m_current != null) ? vis.IndexOf(m_nodes.IndexOf(m_current)) : -1);
			if(Selected < 0) SetTop(0);
		}

		/// <summary>Gruppe markieren und in den sichtbaren Bereich holen.</summary>
		public void Show(GroupNode n)
		{
			int i = ((n != null) ? m_vis.IndexOf(m_nodes.IndexOf(n)) : -1);
			SelectItem(Math.Max(0, i));
		}

		public void CheckVisible()
		{
			foreach(int i in m_vis) m_nodes[i].Checked = true;
			RaiseCheckedChanged();
		}

		public void CheckNone()
		{
			foreach(GroupNode n in m_nodes) n.Checked = false;
			RaiseCheckedChanged();
		}

		/// <summary>Markierte Gruppe und alle Gruppen darunter anhaken, auch ausgeblendete.</summary>
		internal void CheckWithSubgroups()
		{
			if(m_current == null) return;
			for(int i = m_nodes.IndexOf(m_current); i < m_current.End; ++i) m_nodes[i].Checked = true;
			RaiseCheckedChanged();
		}

		protected override void ShowRowMenu(Point pt)
		{
			if((m_current == null) || (Selected < 0)) return;
			m_miSub.Enabled = (m_current.End > m_nodes.IndexOf(m_current) + 1);
			m_menu.Show(this, pt);
		}

		protected override int ItemCount { get { return m_vis.Count; } }
		protected override bool CanCheck(int i) { return true; }
		protected override bool IsChecked(int i) { return m_nodes[m_vis[i]].Checked; }
		protected override void SetChecked(int i, bool on) { m_nodes[m_vis[i]].Checked = on; }
		protected override void OnSelected() { m_current = ((Selected >= 0) ? m_nodes[m_vis[Selected]] : null); }

		protected override string[] Titles
		{
			get { return new string[] { L.T("Gruppe"), L.T("Aktuelles Icon") }; }
		}

		protected override int[] Columns()
		{
			int check = S(48), right = S(20);
			int icon = Math.Max(S(190), (int)((this.Width - check - right) * 0.34));
			return new int[] { 0, check, this.Width - right - icon, this.Width - right };
		}

		protected override void PaintCells(Graphics g, int i, Rectangle r, int[] c)
		{
			GroupNode n = m_nodes[m_vis[i]];
			// Sehr tief verschachtelte Gruppen nicht aus der Spalte schieben
			int x = c[1] + (m_flat ? 0 : Math.Min(n.Depth * S(18), (c[2] - c[1]) / 2));
			int q = S(24);
			m_pics.Draw(g, new Rectangle(x, r.Y + (r.Height - q) / 2, q, q), n.Group, S(20));
			x += q + S(8);
			TwoLines(g, new Rectangle(x, r.Y, Math.Max(1, c[2] - S(10) - x), r.Height), n.Group.Name, BoldFont,
				(m_flat ? n.Path : string.Empty), P.Text);
			TwoLines(g, new Rectangle(c[2], r.Y, c[3] - c[2], r.Height), m_pics.NameOf(n.Group), this.Font, HaveText(n), P.Text);
		}

		private string HaveText(GroupNode n)
		{
			return (((m_choice != null) && m_choice.IsIconOf(n.Group)) ? L.T("hat das gewählte Icon schon") : string.Empty);
		}

		protected override string ItemTip(int i)
		{
			GroupNode n = m_nodes[m_vis[i]];
			return ((n.Path.Length > 0) ? (n.Path + " › ") : string.Empty) + n.Group.Name;
		}

		protected override string ItemAccName(int i)
		{
			GroupNode n = m_nodes[m_vis[i]];
			string s = n.Group.Name + ", " + m_pics.NameOf(n.Group), h = HaveText(n);
			return ((h.Length > 0) ? (s + ", " + h) : s);
		}
	}

	/// <summary>Rückfrage, wenn es den Namen eines neuen Bildes schon mit anderem Bild gibt: vorhandenes
	/// Icon verwenden (Yes) oder das neue unter einem anderen Namen anlegen (OK).</summary>
	internal sealed class IconNameDialog : FluentDialog
	{
		private readonly PwDatabase m_pd;
		private readonly FluentTextField m_name;
		private readonly AboutDialog.InfoButton m_add;
		private readonly Bitmap m_old;
		private readonly Bitmap m_new;

		public IconNameDialog(Palette p, PwDatabase pd, string name, PwCustomIcon other, byte[] png) :
			base(p, L.T("Name schon vorhanden"), "FluentThemeIconName")
		{
			m_pd = pd;
			SetFixedSize();
			int pic = S(48);
			using(Image img = IconTools.TryLoad(other.ImageDataPng)) { if(img != null) m_old = IconTools.Thumb(img, pic); }
			using(Image img = IconTools.TryLoad(png)) { if(img != null) m_new = IconTools.Thumb(img, pic); }

			AboutDialog.InfoButton cancel = new AboutDialog.InfoButton(L.T("Abbrechen"), null, false, p, k);
			cancel.DialogResult = DialogResult.Cancel;
			AboutDialog.InfoButton use = new AboutDialog.InfoButton(L.T("Vorhandenes verwenden"), null, false, p, k);
			use.DialogResult = DialogResult.Yes;
			m_add = new AboutDialog.InfoButton(L.T("Neu anlegen"), "add", true, p, k);
			m_add.DialogResult = DialogResult.OK;

			int pad = S(24);
			int w = Math.Max(S(460), cancel.Width + use.Width + m_add.Width + 2 * S(10));
			Label text = MakeLabel(L.F("In der Datenbank gibt es schon ein Icon „{0}“ mit einem anderen Bild.", IconPictures.NameOf(other)), p.Text);
			text.TextAlign = ContentAlignment.TopLeft;
			text.Bounds = new Rectangle(pad, S(20), w, S(40));
			Label l1 = MakeLabel(L.T("Vorhanden"), p.Sub), l2 = MakeLabel(L.T("Neu"), p.Sub);
			int py = S(68), half = w / 2;
			l1.Bounds = new Rectangle(pad + pic + S(12), py, half - pic - S(20), pic);
			l2.Bounds = new Rectangle(pad + half + pic + S(12), py, half - pic - S(12), pic);
			int y = py + pic + S(18);
			Label l3 = MakeLabel(L.T("Anderer Name für das neue Icon:"), p.Text);
			l3.Bounds = new Rectangle(pad, y, w, S(22));
			y += S(26);
			m_name = new FluentTextField(p, k, L.T("Name"));
			m_name.Bounds = new Rectangle(pad, y, w, S(36));
			m_name.Value = name;
			m_name.TextChanged += delegate { UpdateState(); };
			y += S(36) + S(22);
			m_add.Location = new Point(pad + w - m_add.Width, y);
			use.Location = new Point(m_add.Left - S(10) - use.Width, y);
			cancel.Location = new Point(use.Left - S(10) - cancel.Width, y);
			m_name.TabIndex = 0;
			cancel.TabIndex = 1;
			use.TabIndex = 2;
			m_add.TabIndex = 3;
			this.Controls.AddRange(new Control[] { m_name, cancel, use, m_add });
			this.CancelButton = cancel;
			this.AcceptButton = m_add;
			this.ClientSize = new Size(w + 2 * pad, y + m_add.Height + S(20));
			this.Paint += delegate(object sender, PaintEventArgs e)
			{
				DrawPic(e.Graphics, m_old, new Rectangle(pad, py, pic, pic));
				DrawPic(e.Graphics, m_new, new Rectangle(pad + half, py, pic, pic));
			};
			this.Shown += delegate { m_name.SelectAll(); };
			UpdateState();
		}

		public string IconName
		{
			get { return m_name.Value.Trim(); }
			internal set { m_name.Value = value; }
		}

		private static void DrawPic(Graphics g, Bitmap b, Rectangle r)
		{
			if(b != null) g.DrawImage(b, new Rectangle(r.X + (r.Width - b.Width) / 2, r.Y + (r.Height - b.Height) / 2, b.Width, b.Height));
		}

		private void UpdateState()
		{
			m_add.Enabled = ((this.IconName.Length > 0) && (GroupIcons.FindName(m_pd.CustomIcons, this.IconName) == null));
		}

		protected override void Dispose(bool disposing)
		{
			if(disposing)
			{
				if(m_old != null) m_old.Dispose();
				if(m_new != null) m_new.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}