// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FluentTheme
{
	/// <summary>Zeichnet die Datenbank-Tabs komplett selbst (ersetzt das Windows-Zeichnen),
	/// damit kein eckiger Balken hinter den abgerundeten Tabs bleibt.</summary>
	internal sealed class TabStripPainter : NativeWindow
	{
		private const int WM_PAINT = 0x000F;
		private const int WM_ERASEBKGND = 0x0014;
		// Nachrichten, mit denen sich die Tab-Leiste ändert (Tab hinzugefügt/entfernt, Symbolliste …)
		private const int TCM_SETIMAGELIST = 0x1303;
		private const int TCM_SETITEMA = 0x1306;
		private const int TCM_SETPADDING = 0x132B;
		private const int TCM_INSERTITEMA = 0x1307;
		private const int TCM_DELETEITEM = 0x1308;
		private const int TCM_DELETEALLITEMS = 0x1309;
		private const int TCM_ADJUSTRECT = 0x1328;
		private const int TCM_SETITEMW = 0x133D;
		private const int TCM_INSERTITEMW = 0x133E;

		[StructLayout(LayoutKind.Sequential)]
		private struct RECT
		{
			public int Left, Top, Right, Bottom;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct PAINTSTRUCT
		{
			public IntPtr hdc;
			public int fErase;
			public RECT rcPaint;
			public int fRestore;
			public int fIncUpdate;
			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
			public byte[] rgbReserved;
		}

		[DllImport("user32.dll")]
		private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT lpPaint);

		[DllImport("user32.dll")]
		private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT lpPaint);

		[DllImport("user32.dll")]
		private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr FindWindowEx(IntPtr hParent, IntPtr hAfter, string cls, string title);

		[DllImport("user32.dll")]
		private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hAfter, int x, int y, int cx, int cy, uint flags);

		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hWnd, out RECT rc);

		[DllImport("user32.dll")]
		private static extern bool InvalidateRect(IntPtr hWnd, IntPtr rc, bool erase);

		[StructLayout(LayoutKind.Sequential)]
		private struct WINDOWPOS
		{
			public IntPtr hwnd;
			public IntPtr hwndInsertAfter;
			public int x, y, cx, cy;
			public uint flags;
		}

		private readonly TabControl m_tc;
		private Palette m_p;
		private float m_s = 1f;
		private Font m_font;
		private Font m_fontSel;
		private int m_hot = -1;
		private bool m_active = true;

		/// <summary>Dialog-Stil wie Windows 11: kein Kasten, nur Text und ein kurzer Akzentstrich
		/// unter dem aktiven Tab (statt der abgerundeten Tabs im Hauptfenster).</summary>
		public bool Underline;

		/// <summary>So weit (bei 100 %) liegen Text, Akzentstrich und Trennlinie im Dialog-Stil
		/// höher als die Unterkante der Tabs.</summary>
		private const int LineUp = 3;

		/// <summary>Höhe der Trennlinie im Steuerelement (-1 = keine). Das übergeordnete Fenster
		/// verlängert sie links und rechts bis zum Fensterrand, wie die Linie über den Schaltflächen.</summary>
		private int m_lineY = -1;

		/// <summary>Zusätzlicher Abstand (Pixel) zwischen Tab-Leiste und Seiten. Die Seiten beginnen
		/// um diesen Wert tiefer; wer ihn setzt, macht die Registerkarten entsprechend höher.</summary>
		public int ExtraTop;
		private Control m_parent;

		private bool m_hideIcons;
		private TabScroller m_scroller;

		/// <summary>Symbole der Tabs weglassen. Windows hält für sie Platz frei, auch wenn sie bei
		/// vielen Tabs gar nicht gezeichnet werden; dadurch passten die Tabs nicht in die Breite.
		/// TabControl.ImageList bleibt gesetzt, weil Plugins noch Symbole hinzufügen.</summary>
		public bool HideIcons
		{
			get { return m_hideIcons; }
			set
			{
				if(m_hideIcons == value) return;
				m_hideIcons = value;
				try
				{
					if(!m_tc.IsHandleCreated || m_tc.IsDisposed || m_tc.Disposing || (m_tc.ImageList == null)) return;
					// Beim Ausblenden setzt WndProc die Symbolliste auf 0
					SendMessage(m_tc.Handle, TCM_SETIMAGELIST, IntPtr.Zero, m_tc.ImageList.Handle);
				}
				catch(Exception ex) { FluentThemeExt.Report(ex); }
			}
		}

		/// <summary>Liegen die Registerkarten auf einer Seite anderer Registerkarten (z. B. die
		/// Optionen von EarlyUpdateCheck)? Dann stehen sie schon auf einer Karte.</summary>
		internal static bool IsNested(Control tc)
		{
			for(Control c = ((tc != null) ? tc.Parent : null); c != null; c = c.Parent)
				if(c is TabPage) return true;
			return false;
		}

		/// <summary>Farbe hinter den Tabs: im Fenster die Fensterfarbe, auf einer Karte deren Farbe.</summary>
		private Color Surface()
		{
			if(this.Underline && (m_tc.Parent != null) && IsNested(m_tc)) return m_tc.Parent.BackColor;
			return m_p.Bg;
		}

		public TabStripPainter(TabControl tc)
		{
			m_tc = tc;
			m_tc.HandleCreated += OnHandleCreated;
			m_tc.HandleDestroyed += OnHandleDestroyed;
			m_tc.MouseMove += OnMouseMove;
			m_tc.MouseLeave += OnMouseLeave;
			m_tc.ParentChanged += OnParentChanged;
			m_tc.LocationChanged += OnBoundsChanged;
			m_tc.SizeChanged += OnBoundsChanged;
			m_tc.VisibleChanged += OnBoundsChanged;
			AttachParent();
			if(m_tc.IsHandleCreated) AssignHandle(m_tc.Handle);
		}

		private void AttachParent()
		{
			if(m_parent != null) m_parent.Paint -= OnParentPaint;
			m_parent = m_tc.Parent;
			if(m_parent != null) m_parent.Paint += OnParentPaint;
		}

		private void OnParentChanged(object sender, EventArgs e)
		{
			AttachParent();
		}

		private void OnBoundsChanged(object sender, EventArgs e)
		{
			InvalidateParentLine();
		}

		private void InvalidateParentLine()
		{
			try
			{
				if((m_parent != null) && !m_parent.IsDisposed) m_parent.Invalidate();
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Trennlinie links und rechts neben den Registerkarten bis zum Rand fortsetzen.</summary>
		private void OnParentPaint(object sender, PaintEventArgs e)
		{
			if(!m_active || !this.Underline || (m_p == null) || (m_lineY < 0) || !m_tc.Visible) return;
			try
			{
				Control par = (sender as Control);
				if(par == null) return;
				int y = m_tc.Top + m_lineY;
				using(Pen p = new Pen(m_p.Border)) { e.Graphics.DrawLine(p, 0, y, par.ClientSize.Width, y); }
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		private int D(int v)
		{
			return (int)Math.Round(v * m_s);
		}

		public void Update(Palette p, float scale, Font font, Font fontSel)
		{
			m_p = p;
			m_s = scale;
			m_font = font;
			m_fontSel = fontSel;
			m_active = true;
			// Tabs mit Datenbank-Farbe, die es schon gibt: Platz neu bemessen (siehe WndProc)
			if(!this.Underline && m_tc.IsHandleCreated && (m_tc.ImageList != null))
				SendMessage(m_tc.Handle, TCM_SETIMAGELIST, IntPtr.Zero, m_tc.ImageList.Handle);
			m_tc.Invalidate();
		}

		public void Detach()
		{
			m_active = false;
			m_tc.HandleCreated -= OnHandleCreated;
			m_tc.HandleDestroyed -= OnHandleDestroyed;
			m_tc.MouseMove -= OnMouseMove;
			m_tc.MouseLeave -= OnMouseLeave;
			m_tc.ParentChanged -= OnParentChanged;
			m_tc.LocationChanged -= OnBoundsChanged;
			m_tc.SizeChanged -= OnBoundsChanged;
			m_tc.VisibleChanged -= OnBoundsChanged;
			if(m_parent != null) { m_parent.Paint -= OnParentPaint; m_parent.Invalidate(); m_parent = null; }
			m_lineY = -1;
			this.ExtraTop = 0;
			if(m_scroller != null) { m_scroller.Detach(); m_scroller = null; }
			this.HideIcons = false;
			if(this.Handle != IntPtr.Zero) ReleaseHandle();
			m_tc.Invalidate();
		}

		private void OnHandleCreated(object sender, EventArgs e)
		{
			if(this.Handle == IntPtr.Zero) AssignHandle(m_tc.Handle);
		}

		private void OnHandleDestroyed(object sender, EventArgs e)
		{
			if(this.Handle != IntPtr.Zero) ReleaseHandle();
		}

		private void OnMouseMove(object sender, MouseEventArgs e)
		{
			int hot = -1;
			for(int i = 0; i < m_tc.TabCount; ++i)
			{
				if(m_tc.GetTabRect(i).Contains(e.Location)) { hot = i; break; }
			}
			if(hot != m_hot)
			{
				m_hot = hot;
				m_tc.Invalidate();
			}
		}

		private void OnMouseLeave(object sender, EventArgs e)
		{
			if(m_hot >= 0)
			{
				m_hot = -1;
				m_tc.Invalidate();
			}
		}

		/// <summary>Unterkante der Tab-Leiste (0, wenn noch nicht bekannt).</summary>
		private int StripBottom()
		{
			int strip = 0;
			try
			{
				if(!m_tc.IsHandleCreated) return 0;
				for(int i = 0; i < m_tc.TabCount; ++i) strip = Math.Max(strip, m_tc.GetTabRect(i).Bottom);
			}
			catch(Exception) { return 0; }
			return strip;
		}

		/// <summary>Windows Forms merkt sich den Bereich der Seiten und rechnet ihn nur bei einer
		/// Größenänderung neu aus. Wird die Leiste nachträglich höher (ein Plugin setzt Symbole),
		/// läge die Seite sonst über der Trennlinie – deshalb die Größe einmal kurz anstoßen.</summary>
		private void Relayout()
		{
			try
			{
				if(m_tc.IsDisposed || !m_tc.IsHandleCreated) return;
				Size sz = m_tc.Size;
				m_tc.Size = new Size(sz.Width + 1, sz.Height);
				m_tc.Size = sz;
				m_tc.Invalidate();
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		protected override void WndProc(ref Message m)
		{
			if(m_active && this.Underline && (this.ExtraTop > 0) && (m.Msg == TCM_ADJUSTRECT) && (m.LParam != IntPtr.Zero))
			{
				base.WndProc(ref m);
				try
				{
					RECT rc = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
					// wParam 0: Fenster -> Seitenbereich (Seiten tiefer), sonst umgekehrt
					if(m.WParam == IntPtr.Zero) rc.Top += this.ExtraTop;
					else rc.Top -= this.ExtraTop;
					Marshal.StructureToPtr(rc, m.LParam, false);
				}
				catch(Exception ex) { FluentThemeExt.Report(ex); }
				return;
			}
			if(m_active && ((m.Msg == TCM_SETIMAGELIST) || (m.Msg == TCM_SETITEMA) || (m.Msg == TCM_SETITEMW) ||
				(m.Msg == TCM_INSERTITEMA) || (m.Msg == TCM_INSERTITEMW) || (m.Msg == TCM_DELETEITEM) ||
				(m.Msg == TCM_DELETEALLITEMS)))
			{
				// Windows erklärt danach nur einen Teil der Leiste für ungültig; die Trennlinie liefe
				// dann nur bis zum neuen Tab. Deshalb alles neu zeichnen.
				int before = StripBottom();
				if((m.Msg == TCM_SETIMAGELIST) && !this.Underline)
				{
					// Hauptfenster: KeePass setzt Symbole nur bei Datenbanken mit eigener Farbe, so groß wie
					// der Tab. Gezeichnet wird hier ein kleiner Punkt – statt des Symbols nur dafür Platz.
					int px = ((m.LParam != IntPtr.Zero) ? D(19) : m_tc.Padding.X);
					SendMessage(m_tc.Handle, TCM_SETPADDING, IntPtr.Zero, new IntPtr((m_tc.Padding.Y << 16) | px));
					m.LParam = IntPtr.Zero;
				}
				else if((m.Msg == TCM_SETIMAGELIST) && m_hideIcons) m.LParam = IntPtr.Zero;
				base.WndProc(ref m);
				try
				{
					m_tc.Invalidate();
					int after = StripBottom();
					if((before > 0) && (after > 0) && (before != after) && m_tc.IsHandleCreated)
						m_tc.BeginInvoke(new MethodInvoker(Relayout));
				}
				catch(Exception ex) { FluentThemeExt.Report(ex); }
				return;
			}
			if(m_active && (m_p != null) && (m_font != null))
			{
				if(m.Msg == WM_ERASEBKGND)
				{
					m.Result = new IntPtr(1);
					return;
				}
				if(m.Msg == WM_PAINT)
				{
					PAINTSTRUCT ps;
					IntPtr hdc = BeginPaint(m.HWnd, out ps);
					try { PaintAll(hdc); }
					catch(Exception ex) { FluentThemeExt.Report(ex); }
					finally { EndPaint(m.HWnd, ref ps); }
					m.Result = IntPtr.Zero;
					return;
				}
			}
			base.WndProc(ref m);
		}

		private int TabImage(int i)
		{
			try
			{
				ImageList il = m_tc.ImageList;
				if(il == null) return -1;
				TabPage tp = m_tc.TabPages[i];
				int idx = tp.ImageIndex;
				if((idx < 0) && !string.IsNullOrEmpty(tp.ImageKey)) idx = il.Images.IndexOfKey(tp.ImageKey);
				if((idx < 0) || (idx >= il.Images.Count)) return -1;
				return idx;
			}
			catch(Exception) { return -1; }
		}

		private const int IconGap = 4;

		private bool IconsFit(Graphics g, TextFormatFlags tf)
		{
			try
			{
				if((m_tc.ImageList == null) || m_hideIcons) return false;
				int iw = m_tc.ImageList.ImageSize.Width + D(IconGap);
				for(int i = 0; i < m_tc.TabCount; ++i)
				{
					if(TabImage(i) < 0) continue;
					Rectangle r = m_tc.GetTabRect(i);
					int tw = TextRenderer.MeasureText(g, m_tc.TabPages[i].Text, m_fontSel, new Size(int.MaxValue, r.Height), tf).Width;
					if(iw + tw > r.Width - D(2)) return false;
				}
				return true;
			}
			catch(Exception) { return false; }
		}

		private void PaintUnderline(Graphics g)
		{
			const TextFormatFlags tf = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
				TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
			int strip = 0;
			// Symbole nur zeigen, wenn bei allen Tabs Symbol und voller Text Platz haben (gemessen mit
			// der halbfetten Schrift des aktiven Tabs). Sonst – z. B. in den Optionen mit vielen Tabs –
			// lieber nur den vollständigen Text, wie bisher.
			bool icons = IconsFit(g, tf);
			for(int i = 0; i < m_tc.TabCount; ++i)
			{
				Rectangle r = m_tc.GetTabRect(i);
				strip = Math.Max(strip, r.Bottom);
				bool sel = (i == m_tc.SelectedIndex);
				bool hot = (i == m_hot);

				// Text oberhalb der Mitte, darunter der Akzentstrich – mit etwas Luft nach unten,
				// damit der Strich nicht direkt auf der Trennlinie sitzt. Alles samt Trennlinie um
				// LineUp nach oben, damit zwischen Linie und Karte darunter mehr Abstand bleibt.
				Rectangle tr = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom - D(9) - D(LineUp));
				if(hot && !sel)
					Gfx.Fill(g, Rectangle.FromLTRB(r.Left + D(2), r.Top + D(1), r.Right - D(2), r.Bottom - D(9) - D(LineUp)), D(4),
						Palette.Blend(Surface(), m_p.Text, m_p.Dark ? 0.08 : 0.05));
				string text = m_tc.TabPages[i].Text;
				Font tfnt = (sel ? m_fontSel : m_font);
				// Symbol eines Tabs (setzen manche Plugins): links vom Text, beides zusammen mittig
				int img = (icons ? TabImage(i) : -1);
				if(img >= 0)
				{
					Size isz = m_tc.ImageList.ImageSize;
					Size ts = TextRenderer.MeasureText(g, text, tfnt, tr.Size, tf);
					int gap = D(IconGap);
					int total = Math.Min(tr.Width, isz.Width + gap + ts.Width);
					int x = tr.Left + (tr.Width - total) / 2;
					m_tc.ImageList.Draw(g, x, tr.Top + (tr.Height - isz.Height) / 2, img);
					tr = Rectangle.FromLTRB(x + isz.Width + gap, tr.Top, Math.Max(x + isz.Width + gap, x + total), tr.Bottom);
				}
				TextFormatFlags tft = tf;
				if(img < 0)
				{
					// Windows bemisst die Tabs mit der normalen Schrift; die halbfette des aktiven Tabs ist
					// breiter. Statt zu kürzen, den Innenabstand der Nachbarn etwas mitbenutzen.
					int need = TextRenderer.MeasureText(g, text, tfnt, new Size(int.MaxValue, tr.Height),
						TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width + 2;
					if(need > tr.Width - D(6))
					{
						tft |= TextFormatFlags.NoPadding;
						if(need > tr.Width) tr.Inflate(Math.Min((need - tr.Width + 1) / 2, Math.Max(D(3), m_tc.Padding.X)), 0);
					}
				}
				TextRenderer.DrawText(g, text, tfnt, tr, sel ? m_p.Text : m_p.Sub, tft);

				if(sel)
				{
					int w = D(16), h = Math.Max(2, D(3));
					Gfx.Fill(g, new Rectangle(r.Left + (r.Width - w) / 2, r.Bottom - D(7) - D(LineUp) - h, w, h), h / 2, m_p.Pill);
				}
			}
			// feine Trennlinie unter der Tab-Leiste
			int ly = -1;
			if(strip > 0)
			{
				ly = strip - D(LineUp);
				using(Pen p = new Pen(m_p.Border)) { g.DrawLine(p, 0, ly, m_tc.ClientSize.Width, ly); }
			}
			// Position hat sich geändert: Fortsetzung im Fenster neu zeichnen
			if(ly != m_lineY)
			{
				m_lineY = ly;
				InvalidateParentLine();
			}
		}

		/// <summary>Passen die Tabs trotz allem nicht in die Breite, legt Windows zwei Pfeile an –
		/// auch sie im Fluent-Stil.</summary>
		private void AttachScroller()
		{
			IntPtr h = FindWindowEx(m_tc.Handle, IntPtr.Zero, "msctls_updown32", null);
			if(h == IntPtr.Zero) return;
			if(m_scroller == null) m_scroller = new TabScroller(this);
			m_scroller.Attach(h);
		}

		/// <summary>Die beiden Pfeile zum Blättern in der Tab-Leiste: auf Höhe der Beschriftungen,
		/// in der Farbe der Leiste, ohne Kästen.</summary>
		private sealed class TabScroller : NativeWindow
		{
			private const int WM_WINDOWPOSCHANGING = 0x0046;
			private const int WM_MOUSEMOVE = 0x0200;
			private const int WM_LBUTTONDOWN = 0x0201;
			private const int WM_LBUTTONUP = 0x0202;
			private const int WM_LBUTTONDBLCLK = 0x0203;
			private const int WM_MOUSELEAVE = 0x02A3;
			private const int UDM_GETRANGE32 = 0x0470;
			private const int UDM_GETPOS32 = 0x0472;
			private const uint SWP_NOSIZE = 0x0001;
			private const uint SWP_NOMOVE = 0x0002;
			private const uint SWP_NOZORDER = 0x0004;
			private const uint SWP_NOACTIVATE = 0x0010;

			private readonly TabStripPainter m_o;
			private int m_hot = -1;

			public TabScroller(TabStripPainter owner)
			{
				m_o = owner;
			}

			public void Attach(IntPtr h)
			{
				if(this.Handle == h) return;
				if(this.Handle != IntPtr.Zero) ReleaseHandle();
				AssignHandle(h);
				RECT rc;
				if(!GetWindowRect(h, out rc)) return;
				Point p = m_o.m_tc.PointToClient(new Point(rc.Left, rc.Top));
				// Höhe setzt WM_WINDOWPOSCHANGING
				SetWindowPos(h, IntPtr.Zero, p.X, p.Y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
				InvalidateRect(h, IntPtr.Zero, true);
			}

			public void Detach()
			{
				if(this.Handle == IntPtr.Zero) return;
				IntPtr h = this.Handle;
				ReleaseHandle();
				InvalidateRect(h, IntPtr.Zero, true);
			}

			private Size GetSize()
			{
				RECT rc;
				if(!GetWindowRect(this.Handle, out rc)) return Size.Empty;
				return new Size(rc.Right - rc.Left, rc.Bottom - rc.Top);
			}

			private void SetHot(int hot)
			{
				if(hot == m_hot) return;
				m_hot = hot;
				InvalidateRect(this.Handle, IntPtr.Zero, false);
			}

			protected override void WndProc(ref Message m)
			{
				if(!m_o.m_active || (m_o.m_p == null)) { base.WndProc(ref m); return; }
				if(m.Msg == WM_ERASEBKGND)
				{
					m.Result = new IntPtr(1);
					return;
				}
				if(m.Msg == WM_PAINT)
				{
					PAINTSTRUCT ps;
					IntPtr hdc = BeginPaint(m.HWnd, out ps);
					try { Paint(hdc); }
					catch(Exception ex) { FluentThemeExt.Report(ex); }
					finally { EndPaint(m.HWnd, ref ps); }
					m.Result = IntPtr.Zero;
					return;
				}
				if(m.Msg == WM_WINDOWPOSCHANGING)
				{
					try
					{
						WINDOWPOS wp = (WINDOWPOS)Marshal.PtrToStructure(m.LParam, typeof(WINDOWPOS));
						if(((wp.flags & SWP_NOMOVE) == 0) && (m_o.m_tc.TabCount > 0))
						{
							int cy = (((wp.flags & SWP_NOSIZE) == 0) ? wp.cy : GetSize().Height);
							Rectangle r = m_o.m_tc.GetTabRect(Math.Max(0, m_o.m_tc.SelectedIndex));
							int h = r.Height - m_o.D(9) - m_o.D(LineUp); // Bereich der Beschriftung
							wp.y = Math.Max(0, r.Top + (h - cy) / 2);
							Marshal.StructureToPtr(wp, m.LParam, false);
						}
					}
					catch(Exception ex) { FluentThemeExt.Report(ex); }
				}
				base.WndProc(ref m);
				if(m.Msg == WM_MOUSEMOVE)
				{
					int x = (short)(m.LParam.ToInt64() & 0xFFFF);
					SetHot((x < GetSize().Width / 2) ? 0 : 1);
				}
				else if(m.Msg == WM_MOUSELEAVE) SetHot(-1);
				else if((m.Msg == WM_LBUTTONDOWN) || (m.Msg == WM_LBUTTONUP) || (m.Msg == WM_LBUTTONDBLCLK))
					InvalidateRect(this.Handle, IntPtr.Zero, false);
			}

			private void Paint(IntPtr hdc)
			{
				Size sz = GetSize();
				if((sz.Width <= 0) || (sz.Height <= 0)) return;
				Palette p = m_o.m_p;
				Color bg = m_o.Surface();
				int pos = SendMessage(this.Handle, UDM_GETPOS32, IntPtr.Zero, IntPtr.Zero).ToInt32();
				int max = int.MaxValue;
				IntPtr mem = Marshal.AllocHGlobal(4);
				try
				{
					Marshal.WriteInt32(mem, int.MaxValue);
					SendMessage(this.Handle, UDM_GETRANGE32, IntPtr.Zero, mem);
					max = Marshal.ReadInt32(mem);
				}
				finally { Marshal.FreeHGlobal(mem); }

				using(BufferedGraphics buf = BufferedGraphicsManager.Current.Allocate(hdc, new Rectangle(Point.Empty, sz)))
				{
					Graphics g = buf.Graphics;
					g.Clear(bg);
					for(int i = 0; i < 2; ++i)
					{
						int half = sz.Width / 2;
						Rectangle r = new Rectangle(i * half, 0, half, sz.Height);
						bool on = ((i == 0) ? (pos > 0) : (pos < max));
						if(on && (i == m_hot))
							Gfx.Fill(g, Rectangle.Inflate(r, -1, -1), m_o.D(4), Palette.Blend(bg, p.Text, p.Dark ? 0.08 : 0.05));
						float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f;
						float a = 3f * m_o.m_s, dir = ((i == 0) ? 1f : -1f);
						System.Drawing.Drawing2D.SmoothingMode sm = g.SmoothingMode;
						g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
						using(Pen pen = new Pen(on ? p.Text : Palette.Blend(p.Sub, bg, 0.55), Math.Max(1f, 1.3f * m_o.m_s)))
						{
							g.DrawLines(pen, new PointF[] { new PointF(cx + dir * a / 2, cy - a),
								new PointF(cx - dir * a / 2, cy), new PointF(cx + dir * a / 2, cy + a) });
						}
						g.SmoothingMode = sm;
					}
					buf.Render();
				}
			}
		}

		/// <summary>Benutzerdefinierte Farbe der Datenbank (Datenbankeinstellungen); leer, wenn keine
		/// gesetzt oder die Datenbank gesperrt ist – wie bei KeePass.</summary>
		private static Color DatabaseColor(TabPage tp)
		{
			KeePass.UI.PwDocument doc = (tp.Tag as KeePass.UI.PwDocument);
			if((doc == null) || (doc.Database == null) || !doc.Database.IsOpen) return Color.Empty;
			Color c = doc.Database.Color;
			return ((c.A == 0) ? Color.Empty : Color.FromArgb(255, c));
		}

		private void PaintAll(IntPtr hdc)
		{
			Rectangle cr = m_tc.ClientRectangle;
			if((cr.Width <= 0) || (cr.Height <= 0)) return;

			using(BufferedGraphics bg = BufferedGraphicsManager.Current.Allocate(hdc, cr))
			{
				Graphics g = bg.Graphics;
				g.Clear(Surface());

				if(this.Underline)
				{
					AttachScroller();
					PaintUnderline(g);
					bg.Render();
					return;
				}

				// Alle Flächen so weit nach rechts, dass die erste mit den Karten darunter beginnt (D(6) vom
				// Rand); höchstens D(2), damit jede Fläche in ihrem anklickbaren Bereich bleibt
				int dx = ((m_tc.TabCount > 0) ? Math.Max(0, Math.Min(D(2), D(6) - D(2) - m_tc.GetTabRect(0).Left)) : 0);

				for(int i = 0; i < m_tc.TabCount; ++i)
				{
					Rectangle r = m_tc.GetTabRect(i);
					r.X += dx;
					bool sel = (i == m_tc.SelectedIndex);
					// KeePass legt die Höhe der Leiste fest; die Tabs können unten darüber hinausragen.
					// Die Fläche deshalb an der sichtbaren Höhe ausrichten, oben und unten gleicher Abstand.
					int bottom = Math.Min(r.Bottom, m_tc.ClientSize.Height) - D(3);
					Rectangle pill = Rectangle.FromLTRB(r.Left + D(2), r.Top + D(3), r.Right - D(2), bottom);

					// Aktive Datenbank blau hinterlegt wie die Auswahl in Liste und Gruppenbaum
					if(sel) Gfx.Fill(g, pill, D(6), m_p.Sel);
					else if(i == m_hot)
						Gfx.Fill(g, pill, D(6), Palette.Blend(m_p.Bg, m_p.Text, m_p.Dark ? 0.08 : 0.05));

					string text = m_tc.TabPages[i].Text;
					Font fnt = (sel ? m_fontSel : m_font);
					Color fc = (sel ? m_p.Text : m_p.Sub);
					Color db = DatabaseColor(m_tc.TabPages[i]);
					if(db.IsEmpty)
					{
						TextRenderer.DrawText(g, text, fnt, pill, fc,
							TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
							TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
						continue;
					}

					// Punkt in der Datenbank-Farbe vor dem Namen, beides zusammen mittig
					const TextFormatFlags tfn = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
						TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
					int dot = D(11), gap = D(7), pad = D(6);
					int tw = TextRenderer.MeasureText(g, text, fnt, new Size(int.MaxValue, pill.Height), tfn).Width;
					// D(1): Ausgleich, die gemessene Textbreite enthält hinten etwas Luft
					int x = pill.Left + Math.Max(pad, (pill.Width - dot - gap - tw) / 2 + D(1));
					Rectangle rd = new Rectangle(x, pill.Top + (pill.Height - dot) / 2, dot, dot);
					System.Drawing.Drawing2D.SmoothingMode sm = g.SmoothingMode;
					g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
					using(SolidBrush b = new SolidBrush(db)) { g.FillEllipse(b, rd); }
					// Feiner Rand, damit auch sehr helle und sehr dunkle Farben zu erkennen sind
					using(Pen pen = new Pen(Color.FromArgb(70, m_p.Text), Math.Max(1f, m_s))) { g.DrawEllipse(pen, rd); }
					g.SmoothingMode = sm;
					Rectangle rt = Rectangle.FromLTRB(rd.Right + gap, pill.Top, Math.Max(rd.Right + gap + 1, pill.Right - D(3)), pill.Bottom);
					TextRenderer.DrawText(g, text, fnt, rt, fc, tfn);
				}

				bg.Render();
			}
		}
	}
}
