// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FluentTheme
{
	/// <summary>Einzeiliges Eingabefeld für die eigenen Fenster: runder Rahmen, Akzentlinie bei Fokus,
	/// Hinweistext im leeren Feld.</summary>
	internal sealed class FluentTextField : Control
	{
		private readonly Palette m_p;
		private readonly float k;
		private readonly TextBox m_tb;

		public FluentTextField(Palette p, float scale, string cue)
		{
			m_p = p;
			k = scale;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
				ControlStyles.ResizeRedraw, true);
			SetStyle(ControlStyles.Selectable, false); // den Fokus bekommt das innere Feld
			this.BackColor = p.Bg;
			this.Cursor = Cursors.IBeam;
			m_tb = new CueBox(cue, p.Sub);
			m_tb.BorderStyle = BorderStyle.None;
			m_tb.BackColor = p.Card;
			m_tb.ForeColor = p.Text;
			m_tb.Font = new Font("Segoe UI", 10f);
			m_tb.AccessibleName = cue;
			m_tb.TextChanged += delegate { OnTextChanged(EventArgs.Empty); };
			m_tb.GotFocus += delegate { Invalidate(); };
			m_tb.LostFocus += delegate { Invalidate(); };
			this.Controls.Add(m_tb);
			this.Height = S(36);
		}

		private int S(float v)
		{
			return (int)Math.Round(v * k);
		}

		public string Value
		{
			get { return m_tb.Text; }
			set { m_tb.Text = value; }
		}

		public void SelectAll()
		{
			m_tb.SelectAll();
			m_tb.Focus();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			m_tb.Focus();
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			base.OnLayout(e);
			if(m_tb != null) m_tb.Bounds = new Rectangle(S(12), (this.Height - m_tb.Height) / 2, Math.Max(1, this.Width - S(24)), m_tb.Height);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(m_p.Bg);
			Rectangle r = new Rectangle(0, 0, this.Width, this.Height);
			Gfx.Fill(g, r, S(4), m_p.Card);
			Gfx.Stroke(g, r, S(4), m_p.Border);
			bool f = m_tb.Focused;
			int h = (f ? S(2) : 1);
			using(SolidBrush b = new SolidBrush(f ? m_p.Pill : m_p.Sub))
				g.FillRectangle(b, S(3), this.Height - h, this.Width - S(6), h);
		}

		/// <summary>Eingabefeld, das seinen Hinweis selbst zeichnet: Die Farbe des Hinweises von Windows
		/// (EM_SETCUEBANNER) steht fest und ist im dunklen Design kaum lesbar.</summary>
		private sealed class CueBox : TextBox
		{
			private readonly string m_cue;
			private readonly Color m_color;
			private bool m_empty = true;

			public CueBox(string cue, Color color)
			{
				m_cue = cue;
				m_color = color;
			}

			protected override void OnTextChanged(EventArgs e)
			{
				base.OnTextChanged(e);
				bool empty = (this.TextLength == 0);
				if(empty != m_empty) Invalidate(); // Hinweis zeigen oder ganz entfernen
				m_empty = empty;
			}

			// Wie bisher: Hinweis nur ohne Fokus
			protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
			protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

			protected override void WndProc(ref Message m)
			{
				const int WM_PAINT = 0x000F;
				base.WndProc(ref m);
				if((m.Msg != WM_PAINT) || this.Focused || (this.TextLength > 0)) return;
				using(Graphics g = Graphics.FromHwnd(this.Handle))
				{
					Rectangle r = this.ClientRectangle;
					r.X += 1; // sonst ist der erste Buchstabe links angeschnitten
					r.Width -= 1;
					TextRenderer.DrawText(g, m_cue, this.Font, r, m_color, this.BackColor,
						TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
						TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
				}
			}
		}
	}

	/// <summary>Kontrollkästchen der eigenen Fenster, gezeichnet wie die Kästchen in den Listen. Das von
	/// Windows bleibt im dunklen Design weiß und ist kleiner.</summary>
	internal sealed class FluentCheckBox : CheckBox
	{
		private const TextFormatFlags Tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
			TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

		private readonly Palette m_p;
		private readonly float k;

		public FluentCheckBox(Palette p, float scale)
		{
			m_p = p;
			k = scale;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
				ControlStyles.ResizeRedraw, true);
			this.UseMnemonic = false;
			this.ForeColor = p.Text;
			this.BackColor = p.Bg;
			this.AutoSize = true;
		}

		private int S(float v)
		{
			return (int)Math.Round(v * k);
		}

		public override Size GetPreferredSize(Size proposedSize)
		{
			Size sz = TextRenderer.MeasureText(this.Text, this.Font, new Size(int.MaxValue, int.MaxValue), Tf);
			return new Size(S(18) + S(8) + sz.Width + S(4), Math.Max(S(22), sz.Height + 2));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(m_p.Bg);
			int q = S(18), x = q + S(8);
			DrawBox(g, new Rectangle(0, (this.Height - q) / 2, q, q), m_p, k, this.Enabled, this.Checked);
			TextRenderer.DrawText(g, this.Text, this.Font, new Rectangle(x, 0, this.Width - x, this.Height),
				this.Enabled ? m_p.Text : m_p.Sub, Tf);
			if(this.Focused && this.ShowFocusCues)
				Gfx.Stroke(g, new Rectangle(x - S(4), 0, this.Width - x + S(4), this.Height), S(4), m_p.Pill);
		}

		/// <summary>Kästchen zeichnen, auch für die Zeilen von CheckListView.</summary>
		internal static void DrawBox(Graphics g, Rectangle r, Palette p, float k, bool can, bool on)
		{
			int rad = (int)Math.Round(4 * k);
			if(!can) // gesperrt
			{
				Gfx.Fill(g, r, rad, p.Bg);
				Gfx.Stroke(g, r, rad, p.Border);
				return;
			}
			if(!on)
			{
				Gfx.Fill(g, r, rad, p.Card);
				Gfx.Stroke(g, r, rad, p.Sub);
				return;
			}
			Gfx.Fill(g, r, rad, p.Accent);
			Color mark = MarkColor(p);
			SmoothingMode sm = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using(Pen pen = new Pen(mark, 1.6f * k))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				pen.LineJoin = LineJoin.Round;
				g.DrawLines(pen, new PointF[] { new PointF(r.X + r.Width * 0.26f, r.Y + r.Height * 0.52f),
					new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.68f),
					new PointF(r.X + r.Width * 0.75f, r.Y + r.Height * 0.34f) });
			}
			g.SmoothingMode = sm;
		}

		/// <summary>Kästchen für „teilweise“: gefüllt mit Strich.</summary>
		internal static void DrawMixed(Graphics g, Rectangle r, Palette p, float k)
		{
			Gfx.Fill(g, r, (int)Math.Round(4 * k), p.Accent);
			int h = Math.Max(2, (int)Math.Round(1.6f * k)), w = r.Width / 2;
			using(SolidBrush b = new SolidBrush(MarkColor(p)))
				g.FillRectangle(b, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
		}

		internal static Color MarkColor(Palette p)
		{
			return ((Palette.Contrast(p.Accent, Color.White) >= 3.0) ? Color.White : Color.FromArgb(20, 20, 20));
		}
	}

	/// <summary>Auswahlfeld im Windows-11-Stil: Knopf mit Text links und Pfeil rechts, Auswahl über ein
	/// Menü mit Auswahlpunkt (globale Regel „Auswahlfelder“).</summary>
	internal sealed class FluentDropDown : Button
	{
		private readonly Palette m_p;
		private readonly float k;
		private readonly ContextMenuStrip m_menu;
		private bool m_hover;
		private int m_index;

		public event EventHandler SelectedIndexChanged;

		public FluentDropDown(Palette p, float scale, string accName, string[] items)
		{
			m_p = p;
			k = scale;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
				ControlStyles.ResizeRedraw, true);
			this.FlatStyle = FlatStyle.Flat;
			this.FlatAppearance.BorderSize = 0;
			this.BackColor = p.Bg;
			this.UseMnemonic = false;
			this.Font = new Font("Segoe UI", 10f);
			this.AccessibleName = accName;
			this.Height = S(36);
			m_menu = FluentMenu.Create(p, k);
			for(int i = 0; i < items.Length; ++i)
			{
				int n = i;
				ToolStripMenuItem mi = new ToolStripMenuItem(items[i]);
				mi.Click += delegate { Choose(n); };
				m_menu.Items.Add(mi);
			}
			Mark();
		}

		protected override void Dispose(bool disposing)
		{
			if(disposing) m_menu.Dispose();
			base.Dispose(disposing);
		}

		private int S(float v)
		{
			return (int)Math.Round(v * k);
		}

		public int SelectedIndex
		{
			get { return m_index; }
		}

		/// <summary>Beschriftungen ändern (z. B. mit Anzahl), die Auswahl bleibt.</summary>
		public void SetTexts(string[] items)
		{
			for(int i = 0; i < items.Length; ++i) m_menu.Items[i].Text = items[i];
			Mark();
			Invalidate();
		}

		/// <summary>Gilt auch, wenn derselbe Punkt noch einmal gewählt wird: „wie die markierte Gruppe“
		/// kann sich dann auf eine andere Gruppe beziehen.</summary>
		internal void Choose(int i)
		{
			m_index = i;
			Mark();
			Invalidate();
			if(SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
		}

		private void Mark()
		{
			for(int i = 0; i < m_menu.Items.Count; ++i)
				((ToolStripMenuItem)m_menu.Items[i]).Checked = (i == m_index);
			this.Text = m_menu.Items[m_index].Text;
			this.AccessibleDescription = this.Text;
		}

		protected override void OnClick(EventArgs e)
		{
			base.OnClick(e);
			m_menu.Show(this, new Point(0, this.Height + S(2)));
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if((e.KeyData != Keys.F4) && (e.KeyData != (Keys.Alt | Keys.Down))) return;
			e.Handled = true;
			OnClick(EventArgs.Empty);
		}

		protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); m_hover = true; Invalidate(); }
		protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); m_hover = false; Invalidate(); }

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(m_p.Bg);
			Rectangle r = new Rectangle(0, 0, this.Width, this.Height);
			Gfx.Fill(g, r, S(4), m_hover ? Palette.Blend(m_p.Card, m_p.Text, 0.05) : m_p.Card);
			Gfx.Stroke(g, r, S(4), this.Focused ? m_p.Pill : m_p.Border);
			TextRenderer.DrawText(g, this.Text, this.Font, new Rectangle(S(12), 0, this.Width - S(44), this.Height),
				this.Enabled ? m_p.Text : m_p.Sub,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
				TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
			float x = this.Width - S(20), y = this.Height / 2f;
			SmoothingMode sm = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using(Pen pen = new Pen(m_p.Sub, 1.3f * k))
				g.DrawLines(pen, new PointF[] { new PointF(x - 4 * k, y - 2 * k), new PointF(x, y + 2 * k), new PointF(x + 4 * k, y - 2 * k) });
			g.SmoothingMode = sm;
		}
	}

	/// <summary>Kontextmenü der eigenen Fenster im Design der KeePass-Menüs.</summary>
	internal static class FluentMenu
	{
		public static ContextMenuStrip Create(Palette p, float scale)
		{
			ContextMenuStrip cms = new ContextMenuStrip();
			cms.Font = new Font("Segoe UI", 9.5f);
			cms.Renderer = new FluentRenderer(p, scale);
			MenuStyler ms = new MenuStyler();
			ms.Update(p, scale);
			ms.HookDropDown(cms);
			return cms;
		}
	}
}