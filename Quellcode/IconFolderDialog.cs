// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

using KeePassLib;

namespace FluentTheme
{
	/// <summary>Vorschau zu „Icons aus Ordner aktualisieren“. Ändert selbst nichts; mit „Übernehmen“
	/// (DialogResult.OK) ersetzt der Aufrufer die angehakten Icons aus Rows.</summary>
	internal sealed class IconFolderDialog : FluentDialog
	{
		private readonly IconFolderUpdate m_update;
		private readonly string m_folder;
		private readonly Label m_path;
		private readonly Label m_backup;
		private readonly Label m_info;
		private readonly FluentTextField m_find;
		private readonly FluentDropDown m_filter;
		private readonly ContextMenuStrip m_menu;
		private volatile int m_menuRun; // zählt weiter, sobald laufendes Nachladen überholt ist
		private readonly IconListView m_list;
		private readonly CheckBox m_showNoMatch;
		private readonly CheckBox m_showSame;
		private readonly AboutDialog.InfoButton m_apply;
		private readonly AboutDialog.InfoButton m_cancel;
		private readonly BackgroundWorker m_worker;
		private List<IconRow> m_rows;
		private readonly HashSet<string> m_taken = new HashSet<string>(); // von Hand zugeordnete Dateien
		// Gerade zugeordnet: bleibt sichtbar, bis ein anderer Filter gewählt wird
		private readonly HashSet<IconRow> m_keep = new HashSet<IconRow>();
		private bool m_ready; // Aufbau abgeschlossen, Layout darf laufen

		public IconFolderDialog(Palette p, IconFolderUpdate update, string folder) :
			base(p, L.T("Icons aus Ordner aktualisieren"), "FluentThemeIconFolder")
		{
			m_update = update;
			m_folder = folder;
			m_path = MakeLabel(L.F("Ordner: {0}", folder), p.Text);
			m_backup = MakeBackupNote();
			m_info = MakeLabel(string.Empty, p.Sub);
			ToolTip tip = new ModernToolTip();
			this.Disposed += delegate { tip.Dispose(); };
			tip.SetToolTip(m_path, folder);

			m_find = new FluentTextField(p, k, L.T("Icon suchen"));
			m_find.TabIndex = 5;
			m_find.TextChanged += delegate { ApplyFilter(); };
			this.Controls.Add(m_find);
			m_filter = new FluentDropDown(p, k, L.T("Filter"), FilterTexts());
			m_filter.TabIndex = 6;
			m_filter.SelectedIndexChanged += delegate { m_keep.Clear(); ApplyFilter(); };
			this.Controls.Add(m_filter);

			m_list = new IconListView(p, k);
			m_list.TabIndex = 0;
			m_list.CheckedChanged += delegate { UpdateState(); };
			m_menu = FluentMenu.Create(p, k);
			m_menu.Closed += delegate { ++m_menuRun; };
			this.Disposed += delegate { ++m_menuRun; m_menu.Dispose(); };
			m_list.RowMenu += OnRowMenu;
			this.Controls.Add(m_list);

			m_showNoMatch = MakeCheck(1);
			m_showSame = MakeCheck(2);

			m_cancel = new AboutDialog.InfoButton(L.T("Abbrechen"), null, false, p, k);
			m_cancel.DialogResult = DialogResult.Cancel;
			m_cancel.TabIndex = 3;
			m_apply = new AboutDialog.InfoButton(L.T("Übernehmen"), "apply", true, p, k);
			m_apply.DialogResult = DialogResult.OK;
			m_apply.TabIndex = 4;
			AboutDialog.InfoButton.SameWidth(new AboutDialog.InfoButton[] { m_cancel, m_apply });
			this.Controls.Add(m_cancel);
			this.Controls.Add(m_apply);
			this.CancelButton = m_cancel;
			// Kein AcceptButton: Enter im Suchfeld soll nichts übernehmen

			m_worker = new BackgroundWorker();
			m_worker.WorkerReportsProgress = true;
			m_worker.WorkerSupportsCancellation = true;
			m_worker.DoWork += OnWork;
			m_worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
			{
				if(!this.IsDisposed) m_list.Message = L.F("Bilder werden verglichen … {0} %", e.ProgressPercentage);
			};
			m_worker.RunWorkerCompleted += OnWorkDone;

			this.MinSize = new Size(S(760), S(464));
			this.ClientSize = new Size(S(940), S(664));
			m_ready = true;
			UpdateState();
			LayoutAll();
		}

		/// <summary>Alle Zeilen; null, solange der Vergleich läuft.</summary>
		public List<IconRow> Rows
		{
			get { return m_rows; }
		}

		private CheckBox MakeCheck(int tab)
		{
			CheckBox cb = new FluentCheckBox(P, k);
			cb.TabIndex = tab;
			cb.CheckedChanged += delegate { ApplyFilter(); };
			this.Controls.Add(cb);
			return cb;
		}

		private void LayoutAll()
		{
			if(!m_ready) return;
			int pad = S(24);
			int w = this.ClientSize.Width - 2 * pad;
			int y = S(16);
			int fw = S(290);
			m_path.Bounds = new Rectangle(pad, y, w, S(22));
			y += S(22) + S(6);
			m_backup.Bounds = new Rectangle(pad, y, w, S(WarningBox.BoxHeight));
			y += S(WarningBox.BoxHeight) + S(10);
			m_find.Bounds = new Rectangle(pad, y, w - fw - S(10), S(36));
			m_filter.Bounds = new Rectangle(pad + w - fw, y, fw, S(36));
			y += S(36) + S(8);
			m_info.Bounds = new Rectangle(pad, y, w, S(22));
			y += S(22) + S(10);

			int foot = S(52);
			int fy = this.ClientSize.Height - S(20) - foot;
			m_list.Bounds = new Rectangle(pad, y, w, Math.Max(S(80), fy - S(14) - y));
			m_showNoMatch.Location = new Point(pad, fy);
			m_showSame.Location = new Point(pad, fy + S(28));
			int by = fy + (foot - m_apply.Height) / 2;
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
			m_worker.RunWorkerAsync(S(IconListView.ThumbSize));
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
				m_list.SetRows(new List<IconRow>());
				if(m_rows != null)
				{
					foreach(IconRow r in m_rows) r.Dispose();
				}
			}
			base.Dispose(disposing);
		}

		private void OnWork(object sender, DoWorkEventArgs e)
		{
			int last = 0;
			e.Result = m_update.Scan(m_folder, (int)e.Argument, delegate(int done, int all)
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
			List<IconRow> rows = ((e.Error == null) ? (e.Result as List<IconRow>) : null);
			if(this.IsDisposed || !this.Visible) // inzwischen geschlossen
			{
				if(rows != null) foreach(IconRow r in rows) r.Dispose();
				return;
			}
			if(rows == null)
			{
				if((e.Error != null) && !(e.Error is System.IO.IOException) && !(e.Error is UnauthorizedAccessException))
					FluentThemeExt.Report(e.Error);
				m_list.Message = L.T("Der Ordner lässt sich nicht lesen.");
				return;
			}
			m_rows = rows;
			m_filter.SetTexts(FilterTexts());
			ApplyFilter();
			m_list.Focus();
		}

		private int Count(IconState s)
		{
			int n = 0;
			if(m_rows != null) foreach(IconRow r in m_rows) if((r.State == s) && !IsTaken(r)) ++n;
			return n;
		}

		/// <summary>Filter 1 bis 3 gehen nur nach der Verwendung, egal ob es eine passende Datei gibt: So
		/// findet man alle Icons, die in der Datenbank nur noch mitgeschleppt werden. Was in Chronik und
		/// Papierkorb vorkommt, erscheint bei beiden.</summary>
		private static bool Matches(IconRow r, int filter)
		{
			if((filter >= 1) && (filter <= 3))
			{
				if((r.Icon == null) || ((r.Entries + r.Groups) > 0)) return false;
				if(filter == 1) return (r.History > 0);
				if(filter == 2) return (r.Bin > 0);
				return ((r.History + r.Bin) == 0);
			}
			return ((filter == 0) || (r.State == s_filterStates[filter - 4]));
		}

		private static readonly IconState[] s_filterStates = new IconState[] { IconState.Replace, IconState.Duplicate,
			IconState.Ambiguous, IconState.Error, IconState.NoFile, IconState.Same, IconState.NoMatch };

		/// <summary>Beschriftungen des Filters, nach dem Vergleich mit Anzahl.</summary>
		private string[] FilterTexts()
		{
			List<string> l = new List<string>();
			l.Add(L.T("Alle"));
			l.Add(L.T("Nur noch in der Chronik"));
			l.Add(L.T("Nur noch im Papierkorb"));
			l.Add(L.T("Nirgends verwendet"));
			foreach(IconState s in s_filterStates) l.Add(IconListView.StateText(s));
			for(int i = 1; (m_rows != null) && (i < l.Count); ++i)
			{
				int n = 0;
				foreach(IconRow r in m_rows) if(Matches(r, i) && !IsTaken(r)) ++n;
				l[i] += " (" + n.ToString() + ")";
			}
			return l.ToArray();
		}

		/// <summary>Datei ohne Icon, die inzwischen von Hand einem Icon zugeordnet ist.</summary>
		private bool IsTaken(IconRow r)
		{
			return ((r.State == IconState.NoMatch) && m_taken.Contains(r.FilePath));
		}

		private static bool Contains(string s, string find)
		{
			return ((s != null) && (s.IndexOf(find, StringComparison.CurrentCultureIgnoreCase) >= 0));
		}

		private bool IsShown(IconRow r)
		{
			if(IsTaken(r)) return false;
			string find = m_find.Value.Trim();
			if((find.Length > 0) && !Contains(r.Name, find) &&
				((r.FilePath == null) || !Contains(Path.GetFileName(r.FilePath), find))) return false;
			if(m_keep.Contains(r)) return true; // auch wenn der Status jetzt ein anderer ist
			int filter = m_filter.SelectedIndex;
			if((filter == 0) && (find.Length == 0))
			{
				// Standardmäßig ausgeblendet; Suche oder Filter zeigen sie trotzdem
				if((r.State == IconState.NoMatch) && !m_showNoMatch.Checked) return false;
				if((r.State == IconState.Same) && !m_showSame.Checked) return false;
			}
			return Matches(r, filter);
		}

		private void ApplyFilter()
		{
			if(m_rows == null) return;
			int filter = m_filter.SelectedIndex;
			List<IconRow> l = new List<IconRow>();
			foreach(IconRow r in m_rows) if(IsShown(r)) l.Add(r);
			m_list.Message = ((l.Count > 0) ? string.Empty : (m_find.Value.Trim().Length > 0) ? L.T("Kein Icon gefunden.") : ((filter == 0) ? L.T("Nichts zu ersetzen.") :
				L.T("Keine Icons für diesen Filter.")));
			m_list.SetRows(l);
			UpdateState();
		}

		private void UpdateState()
		{
			int sel = 0, hidden = 0;
			if(m_rows != null)
			{
				foreach(IconRow r in m_rows)
				{
					if(!r.CanCheck || !r.Checked) continue;
					++sel;
					if(!IsShown(r)) ++hidden;
				}
			}
			m_apply.Enabled = (sel > 0);
			m_filter.Enabled = (m_rows != null);
			// Bei Suche oder Filter ohne Wirkung: ausblenden (gesperrt wäre im dunklen Design kaum lesbar)
			m_showNoMatch.Visible = m_showSame.Visible = ((m_rows != null) && (m_filter.SelectedIndex == 0) &&
				(m_find.Value.Trim().Length == 0));
			m_showNoMatch.Text = L.F("„Kein Treffer“ anzeigen ({0})", Count(IconState.NoMatch));
			m_showSame.Text = L.F("„Unverändert“ anzeigen ({0})", Count(IconState.Same));
			if(m_rows == null)
			{
				m_info.Text = string.Empty;
				return;
			}
			List<string> parts = new List<string>();
			parts.Add(L.F("Ausgewählt: {0}", sel) + ((hidden > 0) ? (" (" + L.F("davon ausgeblendet: {0}", hidden) + ")") : string.Empty));
			if(m_update.Searched < m_update.Searchable)
				parts.Add(L.F("Bildvergleich nur mit {0} von {1} Dateien", m_update.Searched, m_update.Searchable));
			IconState[] order = new IconState[] { IconState.Duplicate, IconState.Error, IconState.Ambiguous,
				IconState.Unused, IconState.NoFile, IconState.Same, IconState.NoMatch };
			foreach(IconState s in order)
			{
				int n = Count(s);
				if(n > 0) parts.Add(IconListView.StateText(s) + ": " + n.ToString());
			}
			m_info.Text = string.Join("  ·  ", parts.ToArray());
		}

		// ---------------------------------------------------------------- Menü einer Zeile

		private void OnRowMenu(IconRow row, Point pt)
		{
			BuildMenu(row);
			if(m_menu.Items.Count > 0) m_menu.Show(m_list, pt);
		}

		internal ContextMenuStrip BuildMenu(IconRow row)
		{
			++m_menuRun;
			while(m_menu.Items.Count > 0)
			{
				ToolStripItem ti = m_menu.Items[0];
				m_menu.Items.RemoveAt(0);
				if(ti.Image != null) ti.Image.Dispose();
				ti.Dispose();
			}
			if(row.Icon == null) return m_menu;

			ToolStripMenuItem mi = new ToolStripMenuItem(L.T("Verwendung anzeigen …"));
			mi.Enabled = (row.Uses.Count > 0);
			mi.Click += delegate { ShowUsage(row); };
			m_menu.Items.Add(mi);
			m_menu.Items.Add(new ToolStripSeparator());

			bool can = (row.Uses.Count > 0); // unbenutzte Icons werden nie ersetzt
			const int max = 12;
			List<KeyValuePair<ToolStripMenuItem, string>> pics = new List<KeyValuePair<ToolStripMenuItem, string>>();
			for(int i = 0; can && (i < row.Similar.Count) && (i < max); ++i)
			{
				string file = row.Similar[i];
				mi = new ToolStripMenuItem(L.F("„{0}“ zuordnen", Path.GetFileName(file)).Replace("&", "&&"));
				// Leeres Bild hält den Platz frei, sonst ändert das Menü später seine Größe
				mi.Image = new Bitmap(S(16), S(16));
				pics.Add(new KeyValuePair<ToolStripMenuItem, string>(mi, file));
				mi.Click += delegate { Assign(row, file); };
				m_menu.Items.Add(mi);
			}
			mi = new ToolStripMenuItem(L.T("Andere Datei zuordnen …"));
			mi.Enabled = can;
			mi.Click += delegate { PickFile(row); };
			m_menu.Items.Add(mi);
			if(row.IsAssigned)
			{
				mi = new ToolStripMenuItem(L.T("Zuordnung aufheben"));
				mi.Click += delegate { row.Unassign(); AssignmentChanged(); };
				m_menu.Items.Add(mi);
			}
			if(pics.Count > 0) LoadMenuPictures(pics, m_menuRun);
			return m_menu;
		}

		/// <summary>Kleine Bilder im Menü nachladen: Große Dateien oder ein langsamer Netzordner sollen
		/// das Menü nicht aufhalten. Endet, sobald das Menü zu ist oder neu aufgebaut wird.</summary>
		private void LoadMenuPictures(List<KeyValuePair<ToolStripMenuItem, string>> pics, int run)
		{
			int q = S(16);
			ThreadPool.QueueUserWorkItem(delegate
			{
				foreach(KeyValuePair<ToolStripMenuItem, string> kvp in pics)
				{
					if(run != m_menuRun) return;
					ToolStripMenuItem mi = kvp.Key;
					Bitmap bmp = null;
					try
					{
						bmp = IconTools.ThumbFromFile(kvp.Value, q);
						if(bmp == null) continue;
						Bitmap b = bmp;
						BeginInvoke(new MethodInvoker(delegate
						{
							if((run != m_menuRun) || mi.IsDisposed) { b.Dispose(); return; }
							Image empty = mi.Image;
							mi.Image = b;
							if(empty != null) empty.Dispose();
						}));
					}
					catch(InvalidOperationException) { if(bmp != null) bmp.Dispose(); return; } // Fenster schon zu
					catch(Exception ex) { FluentThemeExt.Report(ex); }
				}
			});
		}

		private void ShowUsage(IconRow row)
		{
			try
			{
				using(IconUsageDialog d = new IconUsageDialog(P, row)) d.ShowDialog(this);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		private void PickFile(IconRow row)
		{
			try
			{
				using(OpenFileDialog d = new OpenFileDialog())
				{
					d.Title = L.T("Bilddatei wählen");
					d.Filter = L.T("Bilder") + "|*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.gif";
					d.RestoreDirectory = true;
					if(Directory.Exists(m_folder)) d.InitialDirectory = m_folder;
					if(d.ShowDialog(this) == DialogResult.OK) Assign(row, d.FileName);
				}
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				MessageBox.Show(this, ex.Message, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}

		internal void Assign(IconRow row, string file)
		{
			string err = row.Assign(file, S(IconListView.ThumbSize));
			if(err != null)
			{
				MessageBox.Show(this, Path.GetFileName(file) + ": " + err, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return;
			}
			m_keep.Add(row);
			AssignmentChanged();
		}

		private void AssignmentChanged()
		{
			m_taken.Clear();
			foreach(IconRow r in m_rows) if(r.IsAssigned) m_taken.Add(r.FilePath);
			m_filter.SetTexts(FilterTexts());
			ApplyFilter();
		}
	}

	/// <summary>Liste der Vorschau: Häkchen, Name, altes und neues Bild, Status, Verwendung.</summary>
	internal sealed class IconListView : CheckListView
	{
		public const int ThumbSize = 32;

		private List<IconRow> m_rows = new List<IconRow>();

		/// <summary>Menü für eine Zeile gewünscht (Rechtsklick, Menütaste).</summary>
		public event Action<IconRow, Point> RowMenu;

		public IconListView(Palette p, float scale) : base(p, scale, L.T("Icons aus Ordner aktualisieren")) { }

		public void SetRows(List<IconRow> rows)
		{
			IconRow old = (((Selected >= 0) && (Selected < m_rows.Count)) ? m_rows[Selected] : null);
			m_rows = rows;
			int i = ((old != null) ? rows.IndexOf(old) : -1);
			ItemsChanged((i < 0) ? 0 : i);
		}

		protected override int ItemCount { get { return m_rows.Count; } }
		protected override bool CanCheck(int i) { return m_rows[i].CanCheck; }
		protected override bool IsChecked(int i) { return m_rows[i].Checked; }
		protected override void SetChecked(int i, bool on) { m_rows[i].Checked = on; }

		protected override string HeadCheckTip { get { return L.T("Alle gezeigten an- oder abhaken (Strg+A)"); } }

		protected override void ShowRowMenu(Point pt)
		{
			if((RowMenu != null) && (Selected >= 0) && (Selected < m_rows.Count)) RowMenu(m_rows[Selected], pt);
		}

		protected override string[] Titles
		{
			get { return new string[] { L.T("Name"), L.T("Alt"), L.T("Neu"), L.T("Status"), L.T("Verwendung") }; }
		}

		public static string StateText(IconState s)
		{
			switch(s)
			{
				case IconState.NoMatch: return L.T("Kein Treffer");
				case IconState.NoFile: return L.T("Keine Datei");
				case IconState.Unused: return L.T("Nicht verwendet");
				case IconState.Ambiguous: return L.T("Mehrdeutig");
				case IconState.Error: return L.T("Fehler");
				case IconState.Same: return L.T("Unverändert");
				case IconState.Duplicate: return L.T("Mögliche Dublette");
				default: return L.T("Wird ersetzt");
			}
		}

		private Color StateColor(IconState s)
		{
			switch(s)
			{
				case IconState.Replace: return P.Pill;
				case IconState.Duplicate:
				case IconState.Ambiguous: return P.Mid;
				case IconState.Error: return P.Weak;
				case IconState.Same: return P.Good;
				default: return P.Sub;
			}
		}

		private static string ShownName(IconRow r)
		{
			return (string.IsNullOrEmpty(r.Name) ? L.T("(ohne Namen)") : r.Name);
		}

		private static string UsageText(IconRow r)
		{
			if(r.Icon == null) return string.Empty;
			return L.F("Einträge: {0} · Gruppen: {1}", r.Entries, r.Groups);
		}

		private static string OtherUsageText(IconRow r)
		{
			if((r.Icon == null) || ((r.History == 0) && (r.Bin == 0))) return string.Empty;
			return L.F("Chronik: {0} · Papierkorb: {1}", r.History, r.Bin);
		}

		protected override int[] Columns()
		{
			int check = S(48), pic = S(64), right = S(20);
			int rest = this.Width - check - 2 * pic - right;
			int usage = Math.Max(S(150), (int)(rest * 0.25));
			int state = Math.Max(S(190), (int)(rest * 0.46));
			int name = Math.Max(S(120), rest - usage - state);
			return new int[] { 0, check, check + name, check + name + pic, check + name + 2 * pic,
				check + name + 2 * pic + state, check + name + 2 * pic + state + usage };
		}

		protected override void PaintCells(Graphics g, int i, Rectangle r, int[] c)
		{
			IconRow row = m_rows[i];
			// Name, bei Bedarf mit Plakette
			Color text = (row.CanCheck ? P.Text : P.Sub);
			int nameW = c[2] - c[1] - S(10);
			if(row.IsDuplicate)
			{
				string bt = L.T("Dublette?");
				Size bs = TextRenderer.MeasureText(g, bt, SmallFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
				int bw = bs.Width + S(14), bh = bs.Height + S(4);
				int nw = Math.Min(TextRenderer.MeasureText(g, ShownName(row), BoldFont, new Size(int.MaxValue, int.MaxValue),
					TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width, Math.Max(S(40), nameW - bw - S(8)));
				Color bg = Palette.Blend(P.Card, P.Mid, 0.22);
				Rectangle rb = new Rectangle(c[1] + nw + S(8), r.Y + (r.Height - bh) / 2, bw, bh);
				Gfx.Fill(g, rb, bh / 2, bg);
				TextRenderer.DrawText(g, bt, SmallFont, rb, Palette.EnsureContrast(P.Mid, bg, P.Text),
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
					TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);
				nameW = nw + 1;
			}
			TextRenderer.DrawText(g, ShownName(row), BoldFont, new Rectangle(c[1], r.Y, nameW, r.Height), text, Tf);

			DrawPicture(g, row.OldThumb, c[2], r);
			if((row.State == IconState.NoMatch) && (row.NewThumb == null) && !row.ThumbRequested) RequestThumb(row);
			DrawPicture(g, row.NewThumb, c[3], r);

			// Status mit farbigem Punkt, darunter der Hinweis
			int dot = S(8);
			int sx = c[4] + dot + S(8), sw = c[5] - c[4] - dot - S(18);
			TwoLines(g, new Rectangle(sx, r.Y, sw, r.Height), StateText(row.State), this.Font, row.Hint, text);
			int dy = r.Y + r.Height / 2 - ((row.Hint.Length > 0) ? S(9) : 0) - dot / 2;
			Gfx.Fill(g, new Rectangle(c[4], dy, dot, dot), dot / 2, StateColor(row.State));

			TwoLines(g, new Rectangle(c[5], r.Y, c[6] - c[5], r.Height), UsageText(row), this.Font, OtherUsageText(row), text);
		}

		private void DrawPicture(Graphics g, Bitmap bmp, int x, Rectangle r)
		{
			if(bmp == null) return;
			int q = S(ThumbSize);
			g.DrawImage(bmp, new Rectangle(x + (q - bmp.Width) / 2, r.Y + (r.Height - bmp.Height) / 2, bmp.Width, bmp.Height));
		}

		/// <summary>Bild einer Datei ohne Icon erst laden, wenn die Zeile zu sehen ist: Der Ordner kann
		/// Tausende Dateien enthalten.</summary>
		private void RequestThumb(IconRow row)
		{
			row.ThumbRequested = true;
			int q = S(ThumbSize);
			ThreadPool.QueueUserWorkItem(delegate
			{
				Bitmap bmp = null;
				try
				{
					if(Closed) return;
					bmp = IconTools.ThumbFromFile(row.FilePath, q);
					if(bmp == null) return;
					BeginInvoke(new MethodInvoker(delegate
					{
						if(Closed) { bmp.Dispose(); return; }
						row.NewThumb = bmp;
						Invalidate();
					}));
				}
				catch(InvalidOperationException) { if(bmp != null) bmp.Dispose(); } // Fenster schon zu
				catch(Exception ex) { FluentThemeExt.Report(ex); }
			});
		}

		protected override string ItemTip(int i)
		{
			IconRow r = m_rows[i];
			string s = ShownName(r);
			if(r.FilePath != null) s += "\n" + L.F("Datei: {0}", Path.GetFileName(r.FilePath));
			s += "\n" + StateText(r.State) + ((r.Hint.Length > 0) ? (": " + r.Hint) : string.Empty);
			return s;
		}

		protected override string ItemAccName(int i)
		{
			IconRow r = m_rows[i];
			string s = ShownName(r) + ", " + StateText(r.State);
			if(r.Hint.Length > 0) s += ", " + r.Hint;
			if(r.IsDuplicate && (r.State != IconState.Duplicate)) s += ", " + L.T("Mögliche Dublette");
			string u = UsageText(r), o = OtherUsageText(r);
			if(u.Length > 0) s += ", " + u;
			if(o.Length > 0) s += ", " + o;
			return s;
		}
	}

	/// <summary>Wo ein Icon verwendet wird: Einträge und Gruppen mit Pfad. Reine Anzeige.</summary>
	internal sealed class IconUsageDialog : FluentDialog
	{
		private readonly Label m_head;
		private readonly IconUseList m_list;
		private readonly AboutDialog.InfoButton m_close;
		private readonly bool m_ready;

		public IconUsageDialog(Palette p, IconRow row) : base(p, L.T("Verwendung des Icons"), "FluentThemeIconUsage")
		{
			m_head = MakeLabel(L.F("Icon „{0}“", string.IsNullOrEmpty(row.Name) ? L.T("(ohne Namen)") : row.Name) + "  ·  " +
				L.F("Einträge: {0} · Gruppen: {1}", row.Entries, row.Groups) + " · " +
				L.F("Chronik: {0} · Papierkorb: {1}", row.History, row.Bin), p.Text);
			m_list = new IconUseList(p, k, row.Uses);
			m_list.TabIndex = 0;
			this.Controls.Add(m_list);
			m_close = new AboutDialog.InfoButton(L.T("Schließen"), null, true, p, k);
			m_close.DialogResult = DialogResult.Cancel;
			m_close.TabIndex = 1;
			this.Controls.Add(m_close);
			this.CancelButton = m_close;
			this.AcceptButton = m_close;
			this.MinSize = new Size(S(520), S(320));
			this.ClientSize = new Size(S(720), S(440));
			m_ready = true;
			LayoutAll();
		}

		private void LayoutAll()
		{
			if(!m_ready) return;
			int pad = S(24), w = this.ClientSize.Width - 2 * pad;
			m_head.Bounds = new Rectangle(pad, S(16), w, S(22));
			int by = this.ClientSize.Height - S(20) - m_close.Height, y = S(48);
			m_close.Location = new Point(pad + w - m_close.Width, by);
			m_list.Bounds = new Rectangle(pad, y, w, Math.Max(S(80), by - S(14) - y));
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			LayoutAll();
		}
	}

	internal sealed class IconUseList : CheckListView
	{
		private sealed class Item
		{
			public string Title;
			public string Path;
			public string Kind;
		}

		private readonly List<Item> m_items = new List<Item>();

		public IconUseList(Palette p, float scale, List<IconUse> uses) : base(p, scale, L.T("Verwendung des Icons"))
		{
			foreach(IconUse u in uses)
			{
				Item it = new Item();
				it.Title = ((u.Entry != null) ? u.Entry.Strings.ReadSafe(PwDefs.TitleField) : u.Group.Name);
				if(it.Title.Length == 0) it.Title = L.T("(ohne Titel)");
				PwGroup pg = ((u.Entry != null) ? u.Group : (u.Group.ParentGroup ?? u.Group));
				it.Path = pg.GetFullPath(" › ", true);
				it.Kind = (u.Bin ? L.T("Papierkorb") : u.History ? L.T("Chronik") : (u.Entry != null) ? L.T("Eintrag") : L.T("Gruppe"));
				m_items.Add(it);
			}
			ItemsChanged(0);
		}

		protected override bool HasChecks { get { return false; } }
		protected override int ItemCount { get { return ((m_items != null) ? m_items.Count : 0); } }
		protected override bool CanCheck(int i) { return false; }
		protected override bool IsChecked(int i) { return false; }
		protected override void SetChecked(int i, bool on) { }

		protected override string[] Titles
		{
			get { return new string[] { L.T("Name"), L.T("Liegt in"), L.T("Art") }; }
		}

		protected override int[] Columns()
		{
			int left = S(16), kind = S(120), rest = Math.Max(S(200), this.Width - left - kind - S(20));
			int name = (int)(rest * 0.45);
			return new int[] { 0, left, left + name, left + rest, left + rest + kind };
		}

		protected override void PaintCells(Graphics g, int i, Rectangle r, int[] c)
		{
			Item it = m_items[i];
			TextRenderer.DrawText(g, it.Title, BoldFont, new Rectangle(c[1], r.Y, c[2] - c[1] - S(12), r.Height), P.Text, Tf);
			TextRenderer.DrawText(g, it.Path, this.Font, new Rectangle(c[2], r.Y, c[3] - c[2] - S(12), r.Height), P.Sub, Tf);
			TextRenderer.DrawText(g, it.Kind, this.Font, new Rectangle(c[3], r.Y, c[4] - c[3], r.Height), P.Text, Tf);
		}

		protected override string ItemTip(int i)
		{
			return m_items[i].Title + "\n" + m_items[i].Path;
		}

		protected override string ItemAccName(int i)
		{
			return m_items[i].Title + ", " + m_items[i].Path + ", " + m_items[i].Kind;
		}
	}
}