// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace FluentTheme
{
	/// <summary>Vorschau von „Doppelte Icons zusammenführen“: Gruppen gleicher und ähnlicher Icons,
	/// in jeder wählt man das Icon, das bleibt.</summary>
	internal sealed class IconMergeDialog : FluentDialog
	{
		private readonly IconMerge m_merge;
		private readonly Label m_text1;
		private readonly Label m_text2;
		private readonly Label m_info;
		private readonly IconMergeList m_list;
		private readonly ContextMenuStrip m_menu;
		private readonly AboutDialog.InfoButton m_cancel;
		private readonly AboutDialog.InfoButton m_apply;
		private readonly BackgroundWorker m_worker;
		private List<MergeGroup> m_groups; // null, solange gesucht wird
		private readonly bool m_ready;

		public IconMergeDialog(Palette p, IconMerge merge) : base(p, L.T("Doppelte Icons zusammenführen"), "FluentThemeIconMerge")
		{
			m_merge = merge;
			m_text1 = MakeLabel(L.T("Einträge und Gruppen bekommen das Icon, das bleibt. Die übrigen Icons werden gelöscht."), p.Text);
			m_text2 = MakeBackupNote();
			m_info = MakeLabel(string.Empty, p.Sub);

			m_list = new IconMergeList(p, k);
			m_list.TabIndex = 0;
			m_list.CheckedChanged += delegate { UpdateState(); };
			m_list.RowMenu += OnRowMenu;
			this.Controls.Add(m_list);
			m_menu = FluentMenu.Create(p, k);
			this.Disposed += delegate { m_menu.Dispose(); };

			m_cancel = new AboutDialog.InfoButton(L.T("Abbrechen"), null, false, p, k);
			m_cancel.DialogResult = DialogResult.Cancel;
			m_cancel.TabIndex = 1;
			m_apply = new AboutDialog.InfoButton(L.T("Übernehmen"), "apply", true, p, k);
			m_apply.Click += delegate { if(Confirm()) this.DialogResult = DialogResult.OK; };
			m_apply.TabIndex = 2;
			AboutDialog.InfoButton.SameWidth(new AboutDialog.InfoButton[] { m_cancel, m_apply });
			this.Controls.Add(m_cancel);
			this.Controls.Add(m_apply);
			this.CancelButton = m_cancel;
			// Kein AcceptButton: Enter in der Liste wählt das Icon, das bleibt

			m_worker = new BackgroundWorker();
			m_worker.WorkerReportsProgress = true;
			m_worker.WorkerSupportsCancellation = true;
			m_worker.DoWork += OnWork;
			m_worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
			{
				if(!this.IsDisposed) m_list.Message = L.F("Bilder werden verglichen … {0} %", e.ProgressPercentage);
			};
			m_worker.RunWorkerCompleted += OnWorkDone;

			this.MinSize = new Size(S(760), S(440));
			this.ClientSize = new Size(S(900), S(640));
			m_ready = true;
			UpdateState();
			LayoutAll();
		}

		/// <summary>Gefundene Gruppen; null, solange gesucht wird.</summary>
		public List<MergeGroup> Groups { get { return m_groups; } }

		private void LayoutAll()
		{
			if(!m_ready) return;
			int pad = S(24), w = this.ClientSize.Width - 2 * pad, y = S(16);
			m_text1.Bounds = new Rectangle(pad, y, w, S(22));
			y += S(22) + S(6);
			m_text2.Bounds = new Rectangle(pad, y, w, S(WarningBox.BoxHeight));
			y += S(WarningBox.BoxHeight) + S(8);
			m_info.Bounds = new Rectangle(pad, y, w, S(22));
			y += S(22) + S(10);
			int by = this.ClientSize.Height - S(20) - m_apply.Height;
			m_list.Bounds = new Rectangle(pad, y, w, Math.Max(S(80), by - S(14) - y));
			m_apply.Location = new Point(pad + w - m_apply.Width, by);
			m_cancel.Location = new Point(m_apply.Left - S(10) - m_cancel.Width, by);
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			LayoutAll();
		}

		protected override void OnLoad(EventArgs e)
		{
			base.OnLoad(e);
			m_list.Message = L.F("Bilder werden verglichen … {0} %", 0);
			m_worker.RunWorkerAsync(S(IconMergeList.ThumbSize));
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			if(m_worker.IsBusy) m_worker.CancelAsync();
			base.OnFormClosed(e);
		}

		protected override void Dispose(bool disposing)
		{
			if(disposing)
			{
				m_list.SetGroups(new List<MergeGroup>());
				// Läuft die Suche noch, gibt OnWorkDone die Bilder frei
				if(!m_worker.IsBusy) FreeRows();
			}
			base.Dispose(disposing);
		}

		private void FreeRows()
		{
			foreach(IconRow r in m_merge.Rows) r.Dispose();
		}

		private void OnWork(object sender, DoWorkEventArgs e)
		{
			int last = 0;
			e.Result = m_merge.Scan((int)e.Argument, delegate(int done, int all)
			{
				if(m_worker.CancellationPending) return false;
				int pc = ((all > 0) ? (done * 100 / all) : 0);
				if(pc != last)
				{
					last = pc;
					m_worker.ReportProgress(pc);
				}
				return true;
			});
		}

		private void OnWorkDone(object sender, RunWorkerCompletedEventArgs e)
		{
			if(this.IsDisposed || !this.Visible) // inzwischen geschlossen
			{
				FreeRows();
				return;
			}
			if(e.Error != null)
			{
				FluentThemeExt.Report(e.Error);
				m_list.Message = e.Error.Message;
				return;
			}
			m_groups = (e.Result as List<MergeGroup>);
			if(m_groups == null) return;
			m_list.Message = L.T("Keine doppelten Icons gefunden.");
			m_list.SetGroups(m_groups);
			UpdateState();
			m_list.Focus();
		}

		/// <summary>Warnung vor dem Löschen; „Nein“ (Vorauswahl) führt zurück in die Vorschau.</summary>
		private bool Confirm()
		{
			int sel = 0;
			if(m_groups != null) foreach(MergeGroup g in m_groups)
				foreach(MergeNode n in g.Nodes) if((n != g.Keep) && n.Checked) ++sel;
			if(sel == 0) return false;
			string text = L.F("Icons, die gelöscht werden: {0}", sel) + "\n\n" + L.T("Bitte vorher:") + "\n" +
				"•  " + L.T("Ein Backup der Datenbank erstellen. Nach dem Speichern lässt sich das nicht mehr rückgängig machen.") + "\n" +
				"•  " + L.T("Alle PCs und Geräte abgleichen, die diese Datenbank verwenden, und sie dort schließen.") + "\n\n" +
				L.T("Einträge, die dort später noch mit einem gelöschten Icon geändert werden, bekommen sonst das Standardsymbol.") + "\n\n" +
				L.T("Jetzt zusammenführen?");
			return (MessageBox.Show(this, text, this.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
				MessageBoxDefaultButton.Button2) == DialogResult.Yes);
		}

		private void UpdateState()
		{
			int same = 0, similar = 0, sel = 0;
			if(m_groups != null) foreach(MergeGroup g in m_groups)
			{
				if(g.Similar) similar += g.Nodes.Count - 1;
				else same += g.Nodes.Count - 1;
				foreach(MergeNode n in g.Nodes) if((n != g.Keep) && n.Checked) ++sel;
			}
			m_apply.Enabled = (sel > 0);
			m_info.Text = ((m_groups == null) ? string.Empty : (L.F("Ausgewählt: {0}", sel) + "  ·  " +
				L.F("Gleiches Bild: {0}", same) + "  ·  " + L.F("Nur ähnlich: {0}", similar)));
		}

		private void OnRowMenu(Point pt)
		{
			MergeNode n = m_list.SelectedNode;
			if(n == null) return;
			while(m_menu.Items.Count > 0)
			{
				ToolStripItem ti = m_menu.Items[0];
				m_menu.Items.RemoveAt(0);
				ti.Dispose();
			}
			ToolStripMenuItem mi = new ToolStripMenuItem(L.T("Dieses Icon behalten"));
			mi.Enabled = !m_list.IsKeep(n);
			mi.Click += delegate { m_list.KeepSelected(); };
			m_menu.Items.Add(mi);
			mi = new ToolStripMenuItem(L.T("Verwendung anzeigen …"));
			mi.Enabled = (n.Row.Uses.Count > 0);
			mi.Click += delegate
			{
				try
				{
					using(IconUsageDialog d = new IconUsageDialog(P, n.Row)) d.ShowDialog(this);
				}
				catch(Exception ex) { FluentThemeExt.Report(ex); }
			};
			m_menu.Items.Add(mi);
			m_menu.Show(m_list, pt);
		}
	}

	/// <summary>Liste dazu: je Gruppe eine Überschrift, darunter die Icons. Der Punkt in der Spalte
	/// „Bleibt“ bestimmt das Icon, das erhalten bleibt.</summary>
	internal sealed class IconMergeList : CheckListView
	{
		internal const int ThumbSize = 32;

		private struct Line
		{
			public MergeGroup Group;
			public MergeNode Node; // null: Überschrift
		}

		private List<Line> m_lines = new List<Line>();
		private List<MergeGroup> m_groups = new List<MergeGroup>();

		public event Action<Point> RowMenu;

		public IconMergeList(Palette p, float scale) : base(p, scale, L.T("Doppelte Icons zusammenführen")) { }

		public void SetGroups(List<MergeGroup> groups)
		{
			m_groups = groups;
			m_lines = new List<Line>();
			foreach(MergeGroup g in groups)
			{
				Line l = new Line();
				l.Group = g;
				m_lines.Add(l);
				foreach(MergeNode n in g.Nodes)
				{
					l.Node = n;
					m_lines.Add(l);
				}
			}
			ItemsChanged((m_lines.Count > 1) ? 1 : -1);
		}

		public MergeNode SelectedNode
		{
			get { return (((Selected >= 0) && (Selected < m_lines.Count)) ? m_lines[Selected].Node : null); }
		}

		public bool IsKeep(MergeNode n)
		{
			foreach(MergeGroup g in m_groups) if(g.Keep == n) return true;
			return false;
		}

		public void KeepSelected()
		{
			if(SelectedNode != null) Keep(Selected);
		}

		private void Keep(int i)
		{
			Line l = m_lines[i];
			if((l.Node == null) || (l.Node == l.Group.Keep)) return;
			l.Group.SetKeep(l.Node);
			// Auch Gruppen, in denen diese Gruppe nur für ein Icon steht
			foreach(MergeGroup g in m_groups)
			{
				bool hit = (g == l.Group);
				foreach(MergeNode n in g.Nodes) hit |= (n.Cluster == l.Group);
				if(hit) IconMerge.UpdateRelations(g);
			}
			RaiseCheckedChanged();
		}

		private bool IsKeepLine(int i)
		{
			return ((m_lines[i].Node != null) && (m_lines[i].Node == m_lines[i].Group.Keep));
		}

		protected override int ItemCount { get { return ((m_lines != null) ? m_lines.Count : 0); } }
		protected override bool ShowCheck(int i) { return CanCheck(i); }
		protected override bool CanCheck(int i) { return ((m_lines[i].Node != null) && !IsKeepLine(i)); }
		protected override bool IsChecked(int i) { return ((m_lines[i].Node != null) && m_lines[i].Node.Checked); }
		protected override void SetChecked(int i, bool on) { m_lines[i].Node.Checked = on; }
		protected override void ShowRowMenu(Point pt) { if(RowMenu != null) RowMenu(pt); }

		protected override string[] Titles
		{
			get { return new string[] { L.T("Bleibt"), string.Empty, L.T("Name"), L.T("Status"), L.T("Verwendung") }; }
		}

		protected override int[] Columns()
		{
			int check = S(48), keep = S(64), pic = S(52), right = S(20);
			int rest = Math.Max(S(300), this.Width - check - keep - pic - right);
			int usage = Math.Max(S(170), (int)(rest * 0.27)), state = Math.Max(S(210), (int)(rest * 0.40));
			int name = Math.Max(S(100), rest - usage - state), x = check + keep + pic;
			return new int[] { 0, check, check + keep, x, x + name, x + name + state, x + name + state + usage };
		}

		protected override void ItemMouseDown(int i, MouseEventArgs e)
		{
			int[] c = Columns();
			if((e.Button == MouseButtons.Left) && (e.X >= c[1]) && (e.X < c[2])) Keep(i);
			else base.ItemMouseDown(i, e);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if((e.KeyData == Keys.Enter) && (SelectedNode != null))
			{
				e.Handled = true;
				KeepSelected();
				return;
			}
			base.OnKeyDown(e);
		}

		private static string ShownName(IconRow r)
		{
			return (string.IsNullOrEmpty(r.Name) ? L.T("(ohne Namen)") : r.Name);
		}

		private string HeadText(MergeGroup g)
		{
			return (g.Similar ? L.T("Nur ähnlich – bitte prüfen") : L.T("Gleiches Bild")) + "  ·  " + L.F("{0} Icons", g.Nodes.Count);
		}

		private string StateText(int i)
		{
			if(IsKeepLine(i)) return L.T("Bleibt erhalten");
			return (m_lines[i].Node.Checked ? L.T("Wird zusammengeführt") : L.T("Bleibt getrennt"));
		}

		private static string Hint(MergeNode n)
		{
			string s = IconTools.SizeText(n.Row.OldSize);
			return ((n.Relation.Length > 0) ? (n.Relation + " · " + s) : s);
		}

		protected override void PaintCells(Graphics g, int i, Rectangle r, int[] c)
		{
			Line l = m_lines[i];
			if(l.Node == null)
			{
				TextRenderer.DrawText(g, HeadText(l.Group), BoldFont, new Rectangle(S(18), r.Y + S(6), r.Width - S(36), r.Height - S(6)),
					l.Group.Similar ? Palette.EnsureContrast(P.Mid, P.Card, P.Text) : P.Text, Tf);
				return;
			}
			IconRow row = l.Node.Row;
			bool keep = IsKeepLine(i);
			DrawRadio(g, new Rectangle(c[1] + S(10), r.Y + (r.Height - S(18)) / 2, S(18), S(18)), keep);
			if(row.OldThumb != null)
			{
				Bitmap b = row.OldThumb;
				int q = S(ThumbSize);
				g.DrawImage(b, new Rectangle(c[2] + (q - b.Width) / 2, r.Y + (r.Height - b.Height) / 2, b.Width, b.Height));
			}
			TextRenderer.DrawText(g, ShownName(row), BoldFont, new Rectangle(c[3], r.Y, c[4] - c[3] - S(10), r.Height), P.Text, Tf);

			int dot = S(8), sx = c[4] + dot + S(8);
			TwoLines(g, new Rectangle(sx, r.Y, c[5] - sx - S(10), r.Height), StateText(i), this.Font, Hint(l.Node), P.Text);
			Gfx.Fill(g, new Rectangle(c[4], r.Y + r.Height / 2 - S(9) - dot / 2, dot, dot), dot / 2,
				keep ? P.Good : l.Node.Checked ? P.Pill : P.Sub);

			string o = (((row.History > 0) || (row.Bin > 0)) ? L.F("Chronik: {0} · Papierkorb: {1}", row.History, row.Bin) : string.Empty);
			TwoLines(g, new Rectangle(c[5], r.Y, c[6] - c[5], r.Height), L.F("Einträge: {0} · Gruppen: {1}", row.Entries, row.Groups), this.Font, o, P.Text);
		}

		private void DrawRadio(Graphics g, Rectangle r, bool on)
		{
			int rad = r.Width / 2;
			if(!on)
			{
				Gfx.Fill(g, r, rad, P.Card);
				Gfx.Stroke(g, r, rad, P.Sub);
				return;
			}
			Gfx.Fill(g, r, rad, P.Accent);
			int d = S(8);
			Gfx.Fill(g, new Rectangle(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d), d / 2, FluentCheckBox.MarkColor(P));
		}

		protected override string ItemTip(int i)
		{
			if(m_lines[i].Node == null) return string.Empty;
			return ShownName(m_lines[i].Node.Row) + "\n" + StateText(i) + ": " + Hint(m_lines[i].Node);
		}

		protected override string ItemAccName(int i)
		{
			Line l = m_lines[i];
			if(l.Node == null) return HeadText(l.Group);
			IconRow r = l.Node.Row;
			return ShownName(r) + ", " + StateText(i) + ", " + Hint(l.Node) + ", " + L.F("Einträge: {0} · Gruppen: {1}", r.Entries, r.Groups);
		}
	}
}