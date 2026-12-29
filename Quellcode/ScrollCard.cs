// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using KeePass.UI;

namespace FluentTheme
{
	/// <summary>Grundlage der eigenen Fenster mit Listen: Fluent-Farben, veränderbare Größe (wird nicht
	/// gemerkt), höchstens so groß wie der Arbeitsbereich. Sperrt sich KeePass, schließt es das Fenster
	/// vorher (IGwmWindow) – geändert wird immer erst nach dem Schließen mit OK.</summary>
	internal abstract class FluentDialog : Form, IGwmWindow
	{
		protected readonly Palette P;
		protected readonly float k;
		private Size m_min;
		private bool m_fixed;

		protected FluentDialog(Palette p, string title, string name)
		{
			P = p;
			this.Text = title;
			this.Name = name;
			try
			{
				Icon ico = AppIcon.GetIcon(AppIcon.SmallSize);
				if(ico != null) this.Icon = ico;
			}
			catch(Exception) { }
			this.FormBorderStyle = FormBorderStyle.Sizable;
			this.SizeGripStyle = SizeGripStyle.Hide;
			this.MinimizeBox = false;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.CenterParent;
			this.AutoScaleMode = AutoScaleMode.None;
			this.BackColor = p.Bg;
			this.ForeColor = p.Text;
			this.Font = new Font("Segoe UI", 9.5f);
			using(Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { k = g.DpiX / 96f; }
		}

		public bool CanCloseWithoutDataLoss
		{
			get { return true; }
		}

		/// <summary>Kleinste Größe (skaliert); leer: feste Größe.</summary>
		protected Size MinSize
		{
			set { m_min = value; }
		}

		/// <summary>Feste Größe mit normalem Rahmen (globale Regel „Fensterrahmen“: kein
		/// FixedDialog).</summary>
		protected void SetFixedSize()
		{
			m_fixed = true;
			this.MaximizeBox = false;
		}

		protected override void WndProc(ref Message m)
		{
			base.WndProc(ref m);
			const int WM_NCHITTEST = 0x0084, HTCLIENT = 1, HTLEFT = 10, HTBOTTOMRIGHT = 17;
			if(!m_fixed || (m.Msg != WM_NCHITTEST)) return;
			// Keine Größenänderungs-Pfeile am Rand
			long hit = m.Result.ToInt64();
			if((hit >= HTLEFT) && (hit <= HTBOTTOMRIGHT)) m.Result = new IntPtr(HTCLIENT);
		}

		protected int S(float v)
		{
			return (int)Math.Round(v * k);
		}

		protected Label MakeLabel(string text, Color c)
		{
			Label l = new Label();
			l.Text = text;
			l.UseMnemonic = false;
			l.AutoSize = false;
			l.AutoEllipsis = true;
			l.TextAlign = ContentAlignment.MiddleLeft;
			l.ForeColor = c;
			l.BackColor = P.Bg;
			this.Controls.Add(l);
			return l;
		}

		/// <summary>Hinweis in allen Fenstern, die Icons in der Datenbank ändern.</summary>
		protected Label MakeBackupNote()
		{
			Label l = new WarningBox(P, k);
			l.Text = L.T("Vorher bitte ein Backup der Datenbank erstellen und alle PCs abgleichen, die sie verwenden.");
			this.Controls.Add(l);
			return l;
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			NativeMethods.SetTitleBar(this.Handle, P.Dark, P.Bg, P.Text, P.Border);
		}

		protected override void OnLoad(EventArgs e)
		{
			base.OnLoad(e);
			if(!m_min.IsEmpty)
			{
				Rectangle wa = Screen.FromControl(this).WorkingArea;
				this.MinimumSize = new Size(Math.Min(m_min.Width, wa.Width), Math.Min(m_min.Height, wa.Height));
				if((this.Width > wa.Width) || (this.Height > wa.Height))
					this.Size = new Size(Math.Min(this.Width, wa.Width), Math.Min(this.Height, wa.Height));
			}
			if(m_fixed)
			{
				this.MinimumSize = this.Size;
				this.MaximumSize = this.Size;
			}
			GlobalWindowManager.AddWindow(this, this);
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			GlobalWindowManager.RemoveWindow(this);
			base.OnFormClosed(e);
		}
	}

	/// <summary>Warnung in einem Kasten, Aussehen wie die Infozeile (globale Regel „Info- und
	/// Statuszeilen“): Fläche 8 %, Rand 28 % der Warnfarbe, links das Warnsymbol.</summary>
	internal sealed class WarningBox : Label
	{
		public const int BoxHeight = 36;
		private static readonly Color s_warn = Color.FromArgb(230, 140, 20);

		private readonly Palette m_p;
		private readonly float k;
		private readonly Font m_glyphFont; // null: Symbolschrift fehlt

		public WarningBox(Palette p, float scale)
		{
			m_p = p;
			k = scale;
			this.AutoSize = false;
			this.UseMnemonic = false;
			this.BackColor = p.Bg;
			this.ForeColor = p.Text;
			m_glyphFont = (AboutDialog.InfoButton.TryFont("Segoe Fluent Icons", 16f * k, FontStyle.Regular, GraphicsUnit.Pixel) ??
				AboutDialog.InfoButton.TryFont("Segoe MDL2 Assets", 16f * k, FontStyle.Regular, GraphicsUnit.Pixel));
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
				ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		}

		protected override void Dispose(bool disposing)
		{
			if(disposing && (m_glyphFont != null)) m_glyphFont.Dispose();
			base.Dispose(disposing);
		}

		private int S(float v)
		{
			return (int)Math.Round(v * k);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(m_p.Bg);
			Rectangle r = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
			if((r.Width < 8) || (r.Height < 8)) return;
			SmoothingMode sm = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			Color fill = Palette.Blend(m_p.Bg, s_warn, 0.08);
			using(GraphicsPath gp = Gfx.Round(r, S(4)))
			using(SolidBrush b = new SolidBrush(fill))
			using(Pen pen = new Pen(Palette.Blend(m_p.Bg, s_warn, 0.28)))
			{
				g.FillPath(b, gp);
				g.DrawPath(pen, gp);
			}
			g.SmoothingMode = sm;

			const TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
			int x = S(12);
			if(m_glyphFont != null)
			{
				TextRenderer.DrawText(g, "\uE7BA", m_glyphFont, new Rectangle(x, 0, S(20), this.Height), s_warn,
					tf | TextFormatFlags.HorizontalCenter);
				x += S(20) + S(10);
			}
			TextRenderer.DrawText(g, this.Text, this.Font, new Rectangle(x, 0, this.Width - x - S(12), this.Height),
				this.ForeColor, tf | TextFormatFlags.EndEllipsis);
		}
	}

	/// <summary>Karte mit eigenem Bildlauf (schmale Leiste, globale Regel „Listen in Karten“), einer
	/// Auswahl und Elementen, die für Bildschirmleser als Unterelemente sichtbar sind. Was die Elemente
	/// sind und wo sie liegen, legen die abgeleiteten Klassen fest.</summary>
	internal abstract class ScrollCard : Control
	{
		protected const TextFormatFlags Tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
			TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;

		protected readonly Palette P;
		protected readonly float k;
		protected readonly Font SmallFont;
		protected readonly Font BoldFont;
		private readonly ToolTip m_tip;
		private string m_message = string.Empty;
		private int m_top;           // Bildlauf in Pixeln
		private int m_sel = -1;
		private int m_hover = -1;
		private int m_wheel;
		private bool m_barHot;
		private int m_dragY = -1;    // Schieber wird gezogen: Mausposition beim Start
		private int m_dragTop;
		private volatile bool m_closed;

		protected ScrollCard(Palette p, float scale, string accName)
		{
			P = p;
			k = scale;
			SmallFont = new Font("Segoe UI", 8.5f);
			BoldFont = new Font("Segoe UI Semibold", 9.5f);
			m_tip = new ModernToolTip();
			this.Font = new Font("Segoe UI", 9.5f);
			this.BackColor = p.Bg;
			this.TabStop = true;
			this.AccessibleName = accName;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
				ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
		}

		protected override void Dispose(bool disposing)
		{
			m_closed = true;
			if(disposing)
			{
				m_tip.Dispose();
				SmallFont.Dispose();
				BoldFont.Dispose();
			}
			base.Dispose(disposing);
		}

		// ---------------------------------------------------------------- Von den Klassen festzulegen

		protected abstract int ItemCount { get; }
		protected abstract int ContentHeight { get; }
		/// <summary>Lage eines Elements im Inhalt, ohne Bildlauf.</summary>
		protected abstract Rectangle ItemBounds(int i);
		/// <summary>Element an einer Stelle im Inhalt; -1: keines.</summary>
		protected abstract int ItemAt(int x, int y);
		protected abstract void PaintContent(Graphics g, Rectangle body);
		protected abstract string ItemTip(int i);
		protected void SetTip(string text) { m_tip.SetToolTip(this, text); }
		protected abstract string ItemAccName(int i);
		protected abstract AccessibleRole ItemRole { get; }
		protected abstract AccessibleStates ItemStates(int i);
		protected abstract void ItemAction(int i);
		protected virtual int HeadHeight { get { return 0; } }
		protected virtual void PaintHead(Graphics g, int height) { }
		protected virtual void ItemMouseDown(int i, MouseEventArgs e) { }
		protected virtual void OnSelected() { }

		// ---------------------------------------------------------------- Maße und Bildlauf

		protected int S(float v)
		{
			return (int)Math.Round(v * k);
		}

		protected bool Closed { get { return m_closed; } }
		protected int Hover { get { return m_hover; } }
		protected int ScrollTop { get { return m_top; } }
		public int Selected { get { return m_sel; } }

		/// <summary>Text in der Mitte, solange kein Element da ist.</summary>
		public string Message
		{
			set
			{
				m_message = (value ?? string.Empty);
				Invalidate();
			}
		}

		/// <summary>Bereich des Inhalts: je 4 Luft oben und unten.</summary>
		protected Rectangle Body
		{
			get
			{
				int h = HeadHeight;
				return new Rectangle(1, h + S(4), this.Width - 2, Math.Max(0, this.Height - h - S(8)));
			}
		}

		private int MaxTop
		{
			get { return Math.Max(0, ContentHeight - Body.Height); }
		}

		protected void SetTop(int v)
		{
			v = Math.Max(0, Math.Min(MaxTop, v));
			if(v == m_top) return;
			m_top = v;
			Invalidate();
		}

		/// <summary>Nach einer Änderung der Elemente: Auswahl neu setzen, Bildlauf begrenzen.</summary>
		protected void ItemsChanged(int sel)
		{
			m_sel = ((sel < ItemCount) ? sel : -1);
			m_hover = -1;
			SetTop(m_top);
			if(!m_closed) Invalidate();
		}

		protected Rectangle OnScreen(Rectangle content)
		{
			Rectangle b = Body;
			content.Offset(b.X, b.Y - m_top);
			return content;
		}

		private int HitItem(Point pt)
		{
			Rectangle b = Body;
			return (b.Contains(pt) ? ItemAt(pt.X - b.X, pt.Y - b.Y + m_top) : -1);
		}

		public void SelectItem(int i)
		{
			if(ItemCount == 0) return;
			i = Math.Max(0, Math.Min(ItemCount - 1, i));
			m_sel = i;
			Rectangle r = ItemBounds(i);
			if(r.Y < m_top) SetTop(r.Y);
			else if(r.Bottom > m_top + Body.Height) SetTop(r.Bottom - Body.Height);
			Invalidate();
			OnSelected();
			AccessibilityNotifyClients(AccessibleEvents.Focus, i);
		}

		private Rectangle ThumbRect()
		{
			int max = MaxTop;
			if(max <= 0) return Rectangle.Empty;
			Rectangle b = Body;
			int h = Math.Min(b.Height, Math.Max(S(28), (int)((long)b.Height * b.Height / ContentHeight)));
			int y = b.Y + (int)((long)(b.Height - h) * m_top / max);
			int w = Math.Max(2, S((m_barHot || (m_dragY >= 0)) ? 6 : 3));
			return new Rectangle(this.Width - S(4) - w, y, w, h);
		}

		private bool OnBar(Point pt)
		{
			return ((MaxTop > 0) && (pt.X >= this.Width - S(14)) && (pt.Y >= Body.Y) && (pt.Y < Body.Bottom));
		}

		// ---------------------------------------------------------------- Zeichnen

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(P.Bg);
			Rectangle all = new Rectangle(0, 0, this.Width, this.Height);
			int rad = S(8);
			int head = HeadHeight;
			// Kopf und Karte teilen sich Rahmen und runde Ecken
			if(head > 0)
			{
				Gfx.Fill(g, all, rad, Palette.Blend(P.Card, P.Bg, 0.5));
				g.SetClip(new Rectangle(0, head, this.Width, this.Height - head));
			}
			Gfx.Fill(g, all, rad, P.Card);
			g.ResetClip();
			if(head > 0)
			{
				PaintHead(g, head);
				using(Pen pen = new Pen(P.Border)) { g.DrawLine(pen, 1, head - 1, this.Width - 2, head - 1); }
			}

			Rectangle body = Body;
			if(ItemCount == 0)
			{
				TextRenderer.DrawText(g, m_message, this.Font, body, P.Sub, TextFormatFlags.HorizontalCenter |
					TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
			}
			else
			{
				g.SetClip(body);
				PaintContent(g, body);
				g.ResetClip();
				Rectangle t = ThumbRect();
				if(!t.IsEmpty) Gfx.Fill(g, t, t.Width / 2, Palette.Blend(P.Card, P.Text, 0.45));
			}
			Gfx.Stroke(g, all, rad, P.Border);
		}

		// ---------------------------------------------------------------- Bedienung

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			Focus();
			if((e.Button == MouseButtons.Left) && OnBar(e.Location))
			{
				Rectangle t = ThumbRect();
				if(e.Y < t.Top) SetTop(m_top - Body.Height);
				else if(e.Y >= t.Bottom) SetTop(m_top + Body.Height);
				else
				{
					m_dragY = e.Y;
					m_dragTop = m_top;
				}
				return;
			}
			int i = HitItem(e.Location);
			if(i < 0) return;
			SelectItem(i);
			ItemMouseDown(i, e);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if(m_dragY >= 0)
			{
				int way = Body.Height - ThumbRect().Height;
				if(way > 0) SetTop(m_dragTop + (int)((long)(e.Y - m_dragY) * MaxTop / way));
				return;
			}
			bool hot = OnBar(e.Location);
			int h = (hot ? -1 : HitItem(e.Location));
			if((h == m_hover) && (hot == m_barHot)) return;
			m_barHot = hot;
			if(h != m_hover)
			{
				m_hover = h;
				m_tip.SetToolTip(this, (h >= 0) ? ItemTip(h) : string.Empty);
			}
			Invalidate();
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if(m_dragY < 0) return;
			m_dragY = -1;
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			m_hover = -1;
			m_barHot = false;
			Invalidate();
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			m_wheel += e.Delta;
			int steps = m_wheel / 120;
			if(steps == 0) return; // feines Mausrad: sammeln
			m_wheel -= steps * 120;
			m_hover = -1;
			int lines = SystemInformation.MouseWheelScrollLines;
			SetTop(m_top - steps * ((lines < 0) ? Body.Height : (S(26) * Math.Max(1, lines))));
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			SetTop(m_top);
		}

		protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
		protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

		protected override bool IsInputKey(Keys keyData)
		{
			switch(keyData)
			{
				case Keys.Up:
				case Keys.Down:
				case Keys.Left:
				case Keys.Right:
				case Keys.PageUp:
				case Keys.PageDown:
				case Keys.Home:
				case Keys.End:
					return true;
				default:
					return base.IsInputKey(keyData);
			}
		}

		// ---------------------------------------------------------------- Bildschirmleser

		protected override AccessibleObject CreateAccessibilityInstance()
		{
			return new CardAccessible(this);
		}

		private sealed class CardAccessible : ControlAccessibleObject
		{
			private readonly ScrollCard m_v;

			public CardAccessible(ScrollCard v) : base(v)
			{
				m_v = v;
			}

			public override AccessibleRole Role
			{
				get { return AccessibleRole.List; }
			}

			public override int GetChildCount()
			{
				return m_v.ItemCount;
			}

			public override AccessibleObject GetChild(int index)
			{
				return (((index >= 0) && (index < m_v.ItemCount)) ? new ItemAccessible(m_v, index) : null);
			}

			public override AccessibleObject GetFocused()
			{
				return (m_v.Focused ? GetChild(m_v.m_sel) : null);
			}

			public override AccessibleObject HitTest(int x, int y)
			{
				int i = m_v.HitItem(m_v.PointToClient(new Point(x, y)));
				return ((i >= 0) ? GetChild(i) : this);
			}
		}

		private sealed class ItemAccessible : AccessibleObject
		{
			private readonly ScrollCard m_v;
			private readonly int m_i;

			public ItemAccessible(ScrollCard v, int index)
			{
				m_v = v;
				m_i = index;
			}

			private bool Valid
			{
				get { return (m_i < m_v.ItemCount); }
			}

			public override AccessibleObject Parent
			{
				get { return m_v.AccessibilityObject; }
			}

			public override AccessibleRole Role
			{
				get { return m_v.ItemRole; }
			}

			public override string Name
			{
				get { return (Valid ? m_v.ItemAccName(m_i) : string.Empty); }
				set { }
			}

			public override AccessibleStates State
			{
				get
				{
					if(!Valid) return AccessibleStates.Unavailable;
					AccessibleStates st = (AccessibleStates.Focusable | AccessibleStates.Selectable | m_v.ItemStates(m_i));
					if(m_i == m_v.m_sel) st |= (AccessibleStates.Selected | (m_v.Focused ? AccessibleStates.Focused : AccessibleStates.None));
					if(!m_v.Body.IntersectsWith(m_v.OnScreen(m_v.ItemBounds(m_i)))) st |= AccessibleStates.Offscreen;
					return st;
				}
			}

			public override Rectangle Bounds
			{
				get
				{
					if(!Valid) return Rectangle.Empty;
					return m_v.RectangleToScreen(Rectangle.Intersect(m_v.Body, m_v.OnScreen(m_v.ItemBounds(m_i))));
				}
			}

			public override string DefaultAction
			{
				get { return L.T("Auswählen"); }
			}

			public override void DoDefaultAction()
			{
				if(!Valid) return;
				m_v.SelectItem(m_i);
				m_v.ItemAction(m_i);
			}
		}
	}

	/// <summary>Liste mit Häkchen und Spaltenkopf, Zeilen fest 44 × Skalierung. Häkchen mit Klick oder
	/// Leertaste. Gezeichnet werden nur die sichtbaren Zeilen, die Anzahl spielt keine Rolle.</summary>
	internal abstract class CheckListView : ScrollCard
	{
		public event EventHandler CheckedChanged;

		protected CheckListView(Palette p, float scale, string accName) : base(p, scale, accName) { }

		/// <summary>Linke Kanten der Spalten; die erste ist das Häkchen, die letzte Zahl das Ende.</summary>
		protected abstract int[] Columns();
		/// <summary>Überschriften ab der zweiten Spalte.</summary>
		protected abstract string[] Titles { get; }
		protected abstract void PaintCells(Graphics g, int i, Rectangle row, int[] c);
		protected abstract bool CanCheck(int i);
		protected abstract bool IsChecked(int i);
		protected abstract void SetChecked(int i, bool on);
		/// <summary>false: reine Anzeige ohne Kästchen.</summary>
		protected virtual bool HasChecks { get { return true; } }
		/// <summary>false: in dieser Zeile kein Kästchen zeichnen.</summary>
		protected virtual bool ShowCheck(int i) { return true; }
		/// <summary>Rechtsklick oder Menütaste auf der markierten Zeile.</summary>
		protected virtual void ShowRowMenu(Point pt) { }
		/// <summary>Hinweis zum Kästchen im Kopf (alle an- oder abhaken); null: kein Kästchen dort.</summary>
		protected virtual string HeadCheckTip { get { return null; } }
		private bool m_overHead;

		private int RowH { get { return S(44); } }
		protected override int HeadHeight { get { return S(34); } }
		protected override int ContentHeight { get { return ItemCount * RowH; } }
		protected override AccessibleRole ItemRole { get { return (HasChecks ? AccessibleRole.CheckButton : AccessibleRole.ListItem); } }
		protected override void ItemAction(int i) { Toggle(i); }

		protected override Rectangle ItemBounds(int i)
		{
			return new Rectangle(0, i * RowH, Body.Width, RowH);
		}

		protected override int ItemAt(int x, int y)
		{
			int i = y / RowH;
			return ((i < ItemCount) ? i : -1);
		}

		protected override AccessibleStates ItemStates(int i)
		{
			if(!HasChecks) return AccessibleStates.None;
			if(!CanCheck(i)) return AccessibleStates.Unavailable;
			return (IsChecked(i) ? AccessibleStates.Checked : AccessibleStates.None);
		}

		protected void RaiseCheckedChanged()
		{
			Invalidate();
			if(CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
		}

		private void Toggle(int i)
		{
			if((i < 0) || (i >= ItemCount) || !CanCheck(i)) return;
			SetChecked(i, !IsChecked(i));
			AccessibilityNotifyClients(AccessibleEvents.StateChange, i);
			RaiseCheckedChanged();
		}

		private void CountChecks(out int can, out int on)
		{
			can = on = 0;
			for(int i = 0; i < ItemCount; ++i)
			{
				if(!CanCheck(i)) continue;
				++can;
				if(IsChecked(i)) ++on;
			}
		}

		/// <summary>Alle gezeigten Zeilen anhaken; sind schon alle angehakt, alle abhaken. Gesperrte
		/// Zeilen bleiben, wie sie sind.</summary>
		private void ToggleAll()
		{
			int can, on;
			CountChecks(out can, out on);
			if(can == 0) return;
			for(int i = 0; i < ItemCount; ++i)
				if(CanCheck(i)) SetChecked(i, on < can);
			RaiseCheckedChanged();
		}

		private bool IsHeadCheck(Point pt)
		{
			return ((HeadCheckTip != null) && (pt.Y >= 0) && (pt.Y < HeadHeight) && (pt.X >= 0) && (pt.X < Columns()[1]));
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if((e.Button == MouseButtons.Left) && IsHeadCheck(e.Location)) ToggleAll();
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			bool over = IsHeadCheck(e.Location);
			if(over == m_overHead) return;
			m_overHead = over;
			if(over) SetTip(HeadCheckTip);
			else if(Hover < 0) SetTip(string.Empty); // sonst steht dort schon der Hinweis der Zeile
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			m_overHead = false;
		}

		protected override void ItemMouseDown(int i, MouseEventArgs e)
		{
			if((e.Button == MouseButtons.Left) && (e.X < Columns()[1])) Toggle(i);
			else if(e.Button == MouseButtons.Right) ShowRowMenu(e.Location);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			int page = Math.Max(1, Body.Height / RowH - 1);
			switch(e.KeyData)
			{
				case Keys.Up: SelectItem(Selected - 1); break;
				case Keys.Down: SelectItem(Selected + 1); break;
				case Keys.PageUp: SelectItem(Selected - page); break;
				case Keys.PageDown: SelectItem(Selected + page); break;
				case Keys.Home: SelectItem(0); break;
				case Keys.End: SelectItem(ItemCount - 1); break;
				case Keys.Space: Toggle(Selected); break;
				case (Keys.Control | Keys.A):
					if(HeadCheckTip == null) return;
					ToggleAll();
					break;
				case Keys.Apps:
				case (Keys.Shift | Keys.F10):
					if(Selected >= 0)
					{
						SelectItem(Selected); // in den sichtbaren Bereich
						Rectangle r = OnScreen(ItemBounds(Selected));
						ShowRowMenu(new Point(r.X + S(48), r.Bottom));
					}
					break;
				default: return;
			}
			e.Handled = true;
		}

		protected override void PaintHead(Graphics g, int height)
		{
			int[] c = Columns();
			string[] t = Titles;
			for(int i = 0; i < t.Length; ++i)
				TextRenderer.DrawText(g, t[i], this.Font, new Rectangle(c[i + 1], 0, c[i + 2] - c[i + 1] - S(8), height), P.Sub, Tf);
			if(HeadCheckTip == null) return;
			int can, on, q = S(18);
			CountChecks(out can, out on);
			Rectangle r = new Rectangle(S(18), (height - q) / 2, q, q);
			if((on > 0) && (on < can)) FluentCheckBox.DrawMixed(g, r, P, k);
			else FluentCheckBox.DrawBox(g, r, P, k, can > 0, on > 0);
		}

		protected override void PaintContent(Graphics g, Rectangle body)
		{
			int[] c = Columns();
			for(int i = ScrollTop / RowH; i < ItemCount; ++i)
			{
				Rectangle r = OnScreen(ItemBounds(i));
				if(r.Y >= body.Bottom) break;
				if(i > 0)
				{
					using(Pen pen = new Pen(P.RowLine)) { g.DrawLine(pen, S(12), r.Y, this.Width - S(12), r.Y); }
				}
				bool sel = (i == Selected);
				if(sel || (i == Hover))
				{
					Rectangle h = new Rectangle(S(4), r.Y + S(1) + 1, this.Width - S(8), r.Height - S(2) - 1);
					Gfx.Fill(g, h, S(4), (sel && this.Focused) ? P.Sel : P.Hover);
					if(sel && this.Focused)
						Gfx.Fill(g, new Rectangle(S(4), r.Y + r.Height / 2 - S(8), S(3), S(16)), S(1.5f), P.Pill);
				}
				int q = S(18);
				if(HasChecks && ShowCheck(i)) FluentCheckBox.DrawBox(g, new Rectangle(S(18), r.Y + (r.Height - q) / 2, q, q), P, k, CanCheck(i), IsChecked(i));
				PaintCells(g, i, r, c);
			}
		}

		/// <summary>Eine oder zwei Textzeilen, zusammen senkrecht mittig.</summary>
		protected void TwoLines(Graphics g, Rectangle r, string a, Font fa, string b, Color text)
		{
			if(b.Length == 0)
			{
				TextRenderer.DrawText(g, a, fa, r, text, Tf);
				return;
			}
			int mid = r.Y + r.Height / 2;
			TextRenderer.DrawText(g, a, fa, new Rectangle(r.X, mid - S(19), r.Width, S(20)), text, Tf);
			TextRenderer.DrawText(g, b, SmallFont, new Rectangle(r.X, mid, r.Width, S(17)), P.Sub, Tf);
		}
	}
}