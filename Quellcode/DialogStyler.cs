// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

using KeePass.Forms;

namespace FluentTheme
{
	/// <summary>Gestaltet alle KeePass-Dialoge (Eintrag bearbeiten, Optionen, Datenbank öffnen …)
	/// im Windows-11-Stil: Hell/Dunkel wie Windows, Akzentfarbe, flache Eingabefelder,
	/// abgerundete Buttons, moderne Tabs.</summary>
	internal sealed class DialogStyler
	{
		private readonly Form m_main;
		private readonly HashSet<Form> m_styled = new HashSet<Form>();
		private readonly Dictionary<ButtonBase, ButtonSkin> m_buttons = new Dictionary<ButtonBase, ButtonSkin>();
		private readonly HashSet<Control> m_bgGuard = new HashSet<Control>();
		private readonly Dictionary<TabControl, TabStripPainter> m_tabs = new Dictionary<TabControl, TabStripPainter>();
		private readonly Dictionary<Control, QualityBarPainter> m_qbars = new Dictionary<Control, QualityBarPainter>();
		private readonly Dictionary<Control, EditFramePainter> m_frames = new Dictionary<Control, EditFramePainter>();
		private readonly Dictionary<ListView, HeaderTextFix> m_headers = new Dictionary<ListView, HeaderTextFix>();
		private readonly HashSet<Control> m_hookedContainers = new HashSet<Control>();
		private readonly HashSet<TabPage> m_cardPages = new HashSet<TabPage>();
		private readonly HashSet<Form> m_alignHooked = new HashSet<Form>();
		private Palette m_p;
		private float m_s = 1f;
		private readonly HashSet<TabControl> m_fitTabs = new HashSet<TabControl>();
		private EventInfo m_gwmEvent;
		private Delegate m_gwmHandler;

		public DialogStyler(Form mainForm)
		{
			m_main = mainForm;
		}

		internal Palette Palette
		{
			get { return m_p; }
		}

		internal float Scale
		{
			get { return m_s; }
		}

		public void Attach()
		{
			try
			{
				Type gwm = typeof(MainForm).Assembly.GetType("KeePass.UI.GlobalWindowManager");
				if(gwm == null) return;
				m_gwmEvent = gwm.GetEvent("WindowAdded", BindingFlags.Public | BindingFlags.Static);
				MethodInfo mi = typeof(DialogStyler).GetMethod("OnWindowAdded",
					BindingFlags.Instance | BindingFlags.NonPublic);
				if((m_gwmEvent == null) || (mi == null)) return;
				m_gwmHandler = Delegate.CreateDelegate(m_gwmEvent.EventHandlerType, this, mi);
				m_gwmEvent.AddEventHandler(null, m_gwmHandler);
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				m_gwmEvent = null;
				m_gwmHandler = null;
			}
		}

		public void Detach()
		{
			try
			{
				if((m_gwmEvent != null) && (m_gwmHandler != null)) m_gwmEvent.RemoveEventHandler(null, m_gwmHandler);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
			foreach(TabStripPainter tp in m_tabs.Values) tp.Detach();
			m_tabs.Clear();
			foreach(QualityBarPainter qp in m_qbars.Values) qp.Detach();
			m_qbars.Clear();
			foreach(EditFramePainter fp in m_frames.Values) fp.Detach();
			m_frames.Clear();
			foreach(HeaderTextFix hf in m_headers.Values) hf.Detach();
			m_headers.Clear();
		}

		public void Update(Palette p, float scale)
		{
			m_p = p;
			m_s = scale;
			foreach(Form f in new List<Form>(m_styled))
			{
				if(!f.IsDisposed) ApplyForm(f);
			}
		}

		/// <summary>Sicherheitsnetz: Fenster, die nicht über KeePass gemeldet wurden.</summary>
		public void Poll()
		{
			if(m_p == null) return;
			try
			{
				foreach(Form f in Application.OpenForms)
				{
					if((f != m_main) && !m_styled.Contains(f) && !f.IsDisposed) Style(f);
				}
			}
			catch(InvalidOperationException) { } // Auflistung während Änderung
		}

		private void OnWindowAdded(object sender, EventArgs e)
		{
			try
			{
				PropertyInfo pi = e.GetType().GetProperty("Form", BindingFlags.Instance | BindingFlags.Public);
				Form f = ((pi != null) ? (pi.GetValue(e, null) as Form) : null);
				if(f != null) Style(f);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		public void Style(Form f)
		{
			if((f == null) || (f == m_main) || f.IsDisposed || (m_p == null)) return;
			if((f is AboutDialog) || (f is FluentDialog)) return; // gestalten sich selbst
			if(!m_styled.Add(f)) return;
			f.Disposed += OnFormDisposed;
			f.HandleCreated += OnFormHandleCreated;
			HideUntilShown(f);
			if(this.NormalFrames) NormalFrame(f);
			ApplyForm(f);
		}

		private const int GWL_EXSTYLE_ = -20;
		private const int WS_EX_LAYERED = 0x00080000;
		private const uint LWA_ALPHA = 0x00000002;
		private const uint RDW_UPDATENOW = 0x0100, RDW_ALLCHILDREN = 0x0080;
		private const uint RDW_INVALIDATE = 0x0001, RDW_ERASE = 0x0004, RDW_FRAME = 0x0400;

		[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLong")]
		private static extern int GetWindowLongEx(IntPtr hWnd, int nIndex);

		[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLong")]
		private static extern int SetWindowLongEx(IntPtr hWnd, int nIndex, int dwNewLong);

		[System.Runtime.InteropServices.DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr hWnd);

		[System.Runtime.InteropServices.DllImport("user32.dll")]
		private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

		[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "RedrawWindow")]
		private static extern bool RedrawNow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

		/// <summary>Dialog unsichtbar lassen, bis er fertig umgefärbt und gezeichnet ist. Windows zeigt
		/// ihn sonst schon während des Aufbaus: kurz weiße bzw. leere Flächen (Issue #14). Sicherung:
		/// spätestens nach einer Sekunde wird er auf jeden Fall sichtbar.</summary>
		private void HideUntilShown(Form f)
		{
			try
			{
				// Nicht f.Visible prüfen: KeePass meldet den Dialog beim Laden, da ist Visible schon true,
				// das Fenster aber noch nicht auf dem Bildschirm
				if(!f.TopLevel || !f.IsHandleCreated || (f.Opacity < 1.0)) return;
				IntPtr h = f.Handle;
				if(IsWindowVisible(h)) return;
				int ex = GetWindowLongEx(h, GWL_EXSTYLE_);
				if((ex & WS_EX_LAYERED) != 0) return; // schon durchscheinend: nicht anfassen
				SetWindowLongEx(h, GWL_EXSTYLE_, ex | WS_EX_LAYERED);
				if(!SetLayeredWindowAttributes(h, 0, 0, LWA_ALPHA))
				{
					SetWindowLongEx(h, GWL_EXSTYLE_, ex);
					return;
				}

				bool done = false;
				Timer safety = new Timer();
				EventHandler reveal = null;
				reveal = delegate
				{
					if(done) return;
					done = true;
					safety.Stop();
					safety.Dispose();
					try
					{
						if(f.IsDisposed || !f.IsHandleCreated) return;
						// Erst alles zeichnen lassen, dann in einem Schritt einblenden. Die Ebene bleibt
						// (mit voller Deckkraft) erhalten: Sie zu entfernen, zeichnete das Fenster erneut.
						RedrawNow(f.Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_FRAME |
							RDW_UPDATENOW | RDW_ALLCHILDREN);
						SetLayeredWindowAttributes(f.Handle, 0, 255, LWA_ALPHA);
					}
					catch(Exception exR) { FluentThemeExt.Report(exR); }
				};
				safety.Interval = 1000;
				safety.Tick += reveal;
				safety.Start();
				f.Shown += delegate
				{
					// Einblenden, sobald nach dem Anzeigen nichts mehr ansteht (Application.Idle): Dann hat
					// KeePass auch die Felder gefüllt, die es erst danach setzt (z. B. Benutzername), und
					// alles ist gezeichnet – ohne feste Wartezeit. Die Sicherung oben bleibt.
					try
					{
						if(done || f.IsDisposed) return;
						EventHandler idle = null;
						idle = delegate
						{
							Application.Idle -= idle;
							reveal(f, EventArgs.Empty);
						};
						Application.Idle += idle;
						f.Disposed += delegate { Application.Idle -= idle; };
					}
					catch(Exception exS) { FluentThemeExt.Report(exS); reveal(f, EventArgs.Empty); }
				};
				f.Disposed += delegate { if(!done) { done = true; safety.Stop(); safety.Dispose(); } };
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Dialoge von KeePass mit normalem Fensterrahmen statt festem Rahmen anzeigen, damit
		/// das Symbol in der Titelleiste so sitzt wie im Hauptfenster. Die Größe bleibt gesperrt.
		/// Gilt für Fenster, die danach geöffnet werden.</summary>
		public bool NormalFrames { get; set; }

		private static void NormalFrame(Form f)
		{
			try
			{
				FormBorderStyle bs = f.FormBorderStyle;
				if((bs != FormBorderStyle.FixedDialog) && (bs != FormBorderStyle.FixedSingle) &&
					(bs != FormBorderStyle.Fixed3D)) return;
				if(f.IsHandleCreated)
				{
					// Fenster existiert schon (KeePass meldet Dialoge erst beim Laden): FormBorderStyle
					// würde das Fenster neu anlegen – es erschiene dann halb aufgebaut und alle Listen
					// würden neu befüllt (langsam). Deshalb nur den Rahmen direkt umstellen.
					FrameLock fl = new FrameLock(f);
					fl.ThickFrame = true;
					fl.ApplyThickFrame();
					return;
				}
				// Der Inhalt behält seine Größe, das Fenster wird außen um den breiteren Rahmen größer
				Size cs = f.ClientSize;
				f.FormBorderStyle = FormBorderStyle.Sizable;
				f.SizeGripStyle = SizeGripStyle.Hide;
				if(f.ClientSize != cs) f.ClientSize = cs;
				new FrameLock(f);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Sperrt bei einem Fenster mit normalem Rahmen das Ändern der Größe durch den
		/// Benutzer (Rand ziehen, Systemmenü). KeePass selbst darf die Größe weiterhin setzen.</summary>
		private sealed class FrameLock : NativeWindow
		{
			private const int WM_NCHITTEST = 0x0084;
			private const int WM_SYSCOMMAND = 0x0112;
			private const int SC_SIZE = 0xF000;
			private const int HTCAPTION = 2, HTLEFT = 10, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14,
				HTBOTTOMRIGHT = 17, HTBORDER = 18;

			private readonly Form m_f;

			private const int WM_STYLECHANGING = 0x007C;
			private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
			private const int WS_THICKFRAME = 0x00040000, WS_EX_DLGMODALFRAME = 0x00000001;
			private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004,
				SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020;

			[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
			private struct STYLESTRUCT { public int styleOld; public int styleNew; }

			[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
			private struct WRECT { public int Left, Top, Right, Bottom; }

			[System.Runtime.InteropServices.DllImport("user32.dll")]
			private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
			[System.Runtime.InteropServices.DllImport("user32.dll")]
			private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
			[System.Runtime.InteropServices.DllImport("user32.dll")]
			private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hAfter, int x, int y, int cx, int cy, uint flags);
			[System.Runtime.InteropServices.DllImport("user32.dll")]
			private static extern bool GetClientRect(IntPtr hWnd, out WRECT r);
			[System.Runtime.InteropServices.DllImport("user32.dll")]
			private static extern bool GetWindowRect(IntPtr hWnd, out WRECT r);

			/// <summary>Rahmen ohne FormBorderStyle umgestellt: bei späteren Stiländerungen durch
			/// Windows Forms den breiten Rahmen beibehalten.</summary>
			public bool ThickFrame;

			/// <summary>Breiten Rahmen direkt am Fenster setzen; der Inhalt behält seine Größe.</summary>
			public void ApplyThickFrame()
			{
				IntPtr h = m_f.Handle;
				WRECT c0, c1, w;
				GetClientRect(h, out c0);
				int st = GetWindowLong(h, GWL_STYLE);
				int ex = GetWindowLong(h, GWL_EXSTYLE);
				SetWindowLong(h, GWL_STYLE, st | WS_THICKFRAME);
				SetWindowLong(h, GWL_EXSTYLE, ex & ~WS_EX_DLGMODALFRAME);
				SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER |
					SWP_NOACTIVATE | SWP_FRAMECHANGED);
				GetClientRect(h, out c1);
				int dw = (c0.Right - c0.Left) - (c1.Right - c1.Left);
				int dh = (c0.Bottom - c0.Top) - (c1.Bottom - c1.Top);
				if((dw != 0) || (dh != 0))
				{
					GetWindowRect(h, out w);
					SetWindowPos(h, IntPtr.Zero, 0, 0, (w.Right - w.Left) + dw, (w.Bottom - w.Top) + dh,
						SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
				}
			}

			public FrameLock(Form f)
			{
				m_f = f;
				m_f.HandleCreated += OnHandleCreated;
				m_f.Disposed += OnDisposed;
				if(m_f.IsHandleCreated) AssignHandle(m_f.Handle);
			}

			private void OnHandleCreated(object sender, EventArgs e)
			{
				try
				{
					if(this.Handle == m_f.Handle) return;
					if(this.Handle != IntPtr.Zero) ReleaseHandle();
					AssignHandle(m_f.Handle);
				}
				catch(Exception ex) { FluentThemeExt.Report(ex); }
			}

			private void OnDisposed(object sender, EventArgs e)
			{
				m_f.HandleCreated -= OnHandleCreated;
				m_f.Disposed -= OnDisposed;
				try { if(this.Handle != IntPtr.Zero) ReleaseHandle(); }
				catch(Exception) { }
			}

			protected override void WndProc(ref Message m)
			{
				if((m.Msg == WM_SYSCOMMAND) && (((int)(m.WParam.ToInt64() & 0xFFF0)) == SC_SIZE)) return;
				if(this.ThickFrame && (m.Msg == WM_STYLECHANGING) && (m.LParam != IntPtr.Zero))
				{
					try
					{
						int which = (int)m.WParam.ToInt64();
						STYLESTRUCT ss = (STYLESTRUCT)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(STYLESTRUCT));
						if(which == GWL_STYLE) ss.styleNew |= WS_THICKFRAME;
						else if(which == GWL_EXSTYLE) ss.styleNew &= ~WS_EX_DLGMODALFRAME;
						System.Runtime.InteropServices.Marshal.StructureToPtr(ss, m.LParam, false);
					}
					catch(Exception ex) { FluentThemeExt.Report(ex); }
				}
				base.WndProc(ref m);
				if(m.Msg == WM_NCHITTEST)
				{
					int hit = (int)m.Result.ToInt64();
					if((hit >= HTLEFT) && (hit <= HTBOTTOMRIGHT))
					{
						// Oberer Rand zählt zur Titelleiste (Fenster bleibt dort verschiebbar), der Rest
						// ist nur Rand ohne Funktion
						bool top = ((hit == HTTOP) || (hit == HTTOPLEFT) || (hit == HTTOPRIGHT));
						m.Result = new IntPtr(top ? HTCAPTION : HTBORDER);
					}
				}
			}
		}

		private void OnFormDisposed(object sender, EventArgs e)
		{
			Form f = (sender as Form);
			if(f == null) return;
			m_styled.Remove(f);
		}

		private void OnFormHandleCreated(object sender, EventArgs e)
		{
			Form f = (sender as Form);
			if((f != null) && (m_p != null))
				NativeMethods.SetTitleBar(f.Handle, m_p.Dark, m_p.Bg, m_p.Text, m_p.Border);
		}

		private void ApplyForm(Form f)
		{
			try
			{
				f.SuspendLayout();
				f.BackColor = m_p.Bg;
				f.ForeColor = m_p.Text;
				if(f.IsHandleCreated) NativeMethods.SetTitleBar(f.Handle, m_p.Dark, m_p.Bg, m_p.Text, m_p.Border);
				foreach(Control c in f.Controls) ApplyControl(c, f);
				HookContainer(f, f);
				if(m_alignHooked.Add(f))
				{
					// Erst nach dem Laden ausrichten (KeePass setzt Positionen und DPI-Skalierung vorher)
					f.Shown += delegate { AlignLabels(f); };
					f.Disposed += delegate { m_alignHooked.Remove(f); };
				}
				if(f.Visible) AlignLabels(f);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
			finally { f.ResumeLayout(); }
		}

		private void HookContainer(Control c, Form f)
		{
			if(!m_hookedContainers.Add(c)) return;
			c.ControlAdded += delegate(object sender, ControlEventArgs e)
			{
				if((m_p != null) && (e.Control != null)) ApplyControl(e.Control, f);
			};
			c.Disposed += delegate { m_hookedContainers.Remove(c); };
		}

		private void OnHeaderListDisposed(object sender, EventArgs e)
		{
			ListView lv = (sender as ListView);
			if(lv == null) return;
			lv.Disposed -= OnHeaderListDisposed;
			HeaderTextFix hf;
			if(m_headers.TryGetValue(lv, out hf)) { hf.Detach(); m_headers.Remove(lv); }
		}

		private void ThemeNative(Control c, string darkTheme, string lightTheme)
		{
			if(c.IsHandleCreated) NativeMethods.ThemeControl(c, m_p.Dark, darkTheme, lightTheme);
			else
			{
				c.HandleCreated += delegate
				{
					if(m_p != null) NativeMethods.ThemeControl(c, m_p.Dark, darkTheme, lightTheme);
				};
			}
		}

		private void ApplyControl(Control c, Form f)
		{
			if((c == null) || c.IsDisposed) return;
			Palette p = m_p;

			try
			{
				if(IsSeparator(c))
				{
					// Trennlinie (z. B. über den Knöpfen): statt der hellen Doppellinie eine feine Linie
					SetBorderStyle(c, BorderStyle.None);
					if(c is Label) c.Text = string.Empty;
					if(c.Height <= c.Width) c.Height = 1; else c.Width = 1;
					c.BackColor = p.Border;
				}
				else if(c is PictureBox) { /* Banner und Bilder unverändert */ }
				else if(QualityBarPainter.IsQualityBar(c))
				{
					QualityBarPainter qp;
					if(!m_qbars.TryGetValue(c, out qp))
					{
						qp = new QualityBarPainter(c);
						if(qp.IsValid)
						{
							m_qbars[c] = qp;
							Control qc = c;
							c.Disposed += delegate
							{
								QualityBarPainter q;
								if(m_qbars.TryGetValue(qc, out q)) { q.Detach(); m_qbars.Remove(qc); }
							};
						}
						else { qp.Detach(); qp = null; }
					}
					if(qp != null) qp.Update(p, m_s);
				}
				else if(c is Button) StyleButton((Button)c);
				else if(((c is CheckBox) && (((CheckBox)c).Appearance == Appearance.Button)) ||
					((c is RadioButton) && (((RadioButton)c).Appearance == Appearance.Button)))
					StyleButton((ButtonBase)c); // Umschalt-Knöpfe wie „●●●“ (Passwort anzeigen)
				else if((c is TextBoxBase) || (c is NumericUpDown))
				{
					c.BackColor = FieldBg(p);
					c.ForeColor = p.Text;
					if(m_bgGuard.Add(c))
					{
						// KeePass setzt die Farbe teils zurück (z. B. „Passwort-Wdh.“ nach dem Vergleich auf
						// Weiß bzw. bei Abweichung auf Rot) – Weiß wird wieder Feldfarbe, Rot gedämpft
						Control gc = c;
						c.BackColorChanged += delegate { GuardFieldBg(gc); };
						c.Disposed += delegate { m_bgGuard.Remove(gc); };
					}
					// Einzeilige Felder ohne Windows-Design: Rahmen kommt von EditFramePainter. Das
					// Design würde beim Fokuswechsel seinen eigenen (im Dunkelmodus weißen) Rahmen animieren.
					if((c is TextBox) && EditFramePainter.Wants(c)) ThemeNative(c, " ", " ");
					else ThemeNative(c, "DarkMode_Explorer", "Explorer");
					if(EditFramePainter.Wants(c)) Frame(c, p);
				}
				else if(c is DateTimePicker) Frame(c, p);
				else if(c is ComboBox)
				{
					ComboBox cb = (ComboBox)c;
					cb.BackColor = p.Card;
					cb.ForeColor = p.Text;
					if(m_bgGuard.Add(c))
					{
						// KeePass setzt die Farbe zurück (z. B. Name im Dialog „Feld bearbeiten“ bei jeder
						// Eingabe: ResetBackColor bzw. Rot bei ungültigem Namen) – sonst weißes Feld (Issue #9)
						Control gc = c;
						c.BackColorChanged += delegate { GuardFieldBg(gc); };
						c.Disposed += delegate { m_bgGuard.Remove(gc); };
					}
					if(p.Dark) cb.FlatStyle = FlatStyle.Flat;
					ThemeNative(c, "DarkMode_CFD", "Explorer");
				}
				else if(c is ListView)
				{
					ListView lv = (ListView)c;
					lv.BackColor = p.Card;
					lv.ForeColor = p.Text;
					ThemeNative(c, "DarkMode_Explorer", "Explorer");
					if(lv.IsHandleCreated)
						NativeMethods.ThemeHandle(NativeMethods.GetListHeader(lv), p.Dark, "DarkMode_ItemsView", "ItemsView");
					// Spaltenköpfe und Gruppenüberschriften: Windows schreibt sie auch im dunklen Design
					// schwarz bzw. dunkelblau
					HeaderTextFix hf;
					if(!m_headers.TryGetValue(lv, out hf))
					{
						hf = new HeaderTextFix(lv);
						m_headers[lv] = hf;
						lv.Disposed += OnHeaderListDisposed;
					}
					hf.Update(p.Text, p.Sub, p.Card, p.Border, p.Dark);
				}
				else if(c is DataGridView)
				{
					// Parameter-Tabelle der Trigger: KeePass übernimmt beim Füllen diese Farben
					DataGridView dg = (DataGridView)c;
					dg.ForeColor = p.Text;
					dg.BackgroundColor = p.Card;
					dg.GridColor = p.Card;
					dg.DefaultCellStyle.BackColor = p.Card;
					dg.DefaultCellStyle.ForeColor = p.Text;
					dg.DefaultCellStyle.SelectionBackColor = p.Card;
					dg.DefaultCellStyle.SelectionForeColor = p.Text;
				}
				else if(c is TreeView)
				{
					c.BackColor = p.Card;
					c.ForeColor = p.Text;
					ThemeNative(c, "DarkMode_Explorer", "Explorer");
				}
				else if(c is ListBox)
				{
					c.BackColor = p.Card;
					c.ForeColor = p.Text;
					ThemeNative(c, "DarkMode_Explorer", "Explorer");
				}
				else if(c is TabControl)
				{
					TabControl tc = (TabControl)c;
					foreach(TabPage tp in tc.TabPages)
					{
						tp.UseVisualStyleBackColor = false;
						tp.BackColor = p.Card; // Inhalt auf einer Karte (siehe OnCardPaint)
						tp.ForeColor = p.Text;
						if(m_cardPages.Add(tp))
						{
							TabPage page = tp;
							tp.Paint += OnCardPaint;
							tp.Resize += delegate { page.Invalidate(); };
							tp.Disposed += delegate { m_cardPages.Remove(page); };
						}
						HookNestedPage(tc, tp);
					}
					TabStripPainter painter;
					if(!m_tabs.TryGetValue(tc, out painter))
					{
						painter = new TabStripPainter(tc);
						m_tabs[tc] = painter;
						tc.Disposed += delegate
						{
							TabStripPainter tsp;
							if(m_tabs.TryGetValue(tc, out tsp)) { tsp.Detach(); m_tabs.Remove(tc); }
						};
					}
					// Mehr Innenabstand, damit die Beschriftungen in den abgerundeten Tabs nicht
					// abgeschnitten werden und die Akzentlinie unter dem Text bleibt
					Font bold;
					try { bold = new Font("Segoe UI Semibold", tc.Font.SizeInPoints); }
					catch(ArgumentException) { bold = new Font(tc.Font, FontStyle.Bold); }
					// Bei vielen Tabs (z. B. Optionen) den seitlichen Abstand so weit verringern, dass alle
					// in die Breite passen – sonst blendet Windows Pfeile ein, die über den Tabs liegen.
					// Auch später noch, wenn Plugins Tabs hinzufügen oder der Dialog seine Größe ändert.
					bool firstFit = m_fitTabs.Add(tc);
					FitTabs(tc, firstFit);
					if(firstFit)
					{
						TabControl t2 = tc;
						// später hinzugefügte Tabs (Plugins): Abstand nur noch verkleinern, nie vergrößern –
						// das Ändern des Abstands legt das Steuerelement neu an, ein Hin und Her würde hängen
						Form f2 = f;
						tc.ControlAdded += delegate(object sender, ControlEventArgs e)
						{
							BeginFitTabs(t2);
							// Tab eines Plugins (z. B. Kee, WindowsHello): Seite samt Inhalt ebenfalls
							// gestalten – sonst bleibt sie hell, während die Schrift hell geerbt wird
							TabPage np = (e.Control as TabPage);
							if(np != null) BeginStylePage(t2, np, f2);
						};
						tc.Disposed += delegate { m_fitTabs.Remove(t2); };
					}
					painter.Underline = true;
					InsetNestedTabs(tc);
					if(m_shiftedTabs.Add(tc))
					{
						TabControl t4 = tc;
						tc.Disposed += delegate { m_shiftedTabs.Remove(t4); };
						ShiftPages(tc, painter);
					}
					BeginCenterPages(tc);
					painter.Update(p, m_s, tc.Font, bold);
				}
				else if(c is LinkLabel)
				{
					LinkLabel ll = (LinkLabel)c;
					ll.ForeColor = p.Text;
					ll.LinkColor = p.Link;
					ll.ActiveLinkColor = p.Link;
					ll.VisitedLinkColor = p.Link;
				}
				else if((c is Label) || (c is CheckBox) || (c is RadioButton) || (c is GroupBox))
				{
					c.ForeColor = p.Text;
					if(c.BackColor != Color.Transparent) c.BackColor = c.Parent.BackColor;
					if(c is GroupBox) HookGroupBox((GroupBox)c);
					if((c is CheckBox) || (c is RadioButton)) ThemeNative(c, "DarkMode_Explorer", "Explorer");
				}
				else if((c is Panel) || (c is TableLayoutPanel) || (c is FlowLayoutPanel) ||
					(c is SplitContainer) || (c is UserControl) || (c is TabPage))
				{
					if(!(c is TabPage)) c.BackColor = c.Parent.BackColor;
					c.ForeColor = p.Text;
				}
				else if(c is ToolStrip) ModernToolTip.AttachTo((ToolStrip)c); // Renderer ist global gesetzt
				else
				{
					c.ForeColor = p.Text;
				}
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }

			if((c.Controls.Count > 0) && !(c is NumericUpDown) && !(c is DataGridView) && !(c is UserControl && (c.GetType() != typeof(UserControl)) && c.GetType().Namespace == "System.Windows.Forms"))
			{
				foreach(Control child in c.Controls) ApplyControl(child, f);
			}
			if((c is Panel) || (c is TabPage) || (c is GroupBox) || (c is TableLayoutPanel) ||
				(c is FlowLayoutPanel) || (c is UserControl)) HookContainer(c, f);
		}

		/// <summary>Eigener Rahmen für Kommentar- und Datumsfeld (siehe EditFramePainter).</summary>
		private void Frame(Control c, Palette p)
		{
			EditFramePainter fp;
			if(!m_frames.TryGetValue(c, out fp))
			{
				fp = new EditFramePainter(c);
				m_frames[c] = fp;
				Control fc = c;
				c.Disposed += delegate
				{
					EditFramePainter e;
					if(m_frames.TryGetValue(fc, out e)) { e.Detach(); m_frames.Remove(fc); }
				};
			}
			fp.Update(p, m_s);
		}

		/// <summary>Hintergrund der Eingabefelder: auf der weißen Karte leicht abgesetzt (Windows 11).</summary>
		internal static Color FieldBg(Palette p)
		{
			return (p.Dark ? Palette.Blend(p.Card, Color.White, 0.04) : Palette.Blend(p.Card, p.Bg, 0.35));
		}

		/// <summary>Registerkarten-Inhalt als Karte: runde Ecken in Fensterfarbe, feiner Rahmen.</summary>
		private readonly HashSet<TabPage> m_centeredPages = new HashSet<TabPage>();

		/// <summary>Erst nach dem Laden ausführen, wenn KeePass und andere Plugins die endgültige
		/// Größe gesetzt haben.</summary>
		private void BeginCenterPages(TabControl tc)
		{
			try
			{
				if(tc.IsHandleCreated && !tc.IsDisposed)
					tc.BeginInvoke(new MethodInvoker(delegate
					{
						if((m_p == null) || tc.IsDisposed) return;
						foreach(TabPage tp in tc.TabPages) CenterPage(tc, tp);
					}));
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Inhalt einer Seite waagerecht mittig setzen: Wird das Fenster breiter als in der
		/// Vorlage, wachsen die Elemente nicht mit und rechts bleibt mehr Rand als links. Dann
		/// werden breite Elemente (über die Mitte hinaus) um die Differenz verbreitert und Elemente
		/// in der rechten Hälfte (Knöpfe) verschoben, so dass rechts derselbe Rand wie links bleibt.</summary>
		private void CenterPage(TabControl tc, TabPage tp)
		{
			try
			{
				if(tp.IsDisposed || !m_centeredPages.Add(tp)) return;
				tp.Disposed += delegate { m_centeredPages.Remove(tp); };

				int w = tc.DisplayRectangle.Width;
				if((w <= 0) || (tp.Controls.Count == 0)) return;
				int left = int.MaxValue, right = 0;
				foreach(Control c in tp.Controls)
				{
					// angedockte oder rechts verankerte Elemente: Seite ist schon flexibel angelegt
					if((c.Dock != DockStyle.None) || ((c.Anchor & AnchorStyles.Right) != 0)) return;
					// Beschriftungen zählen nicht mit: sie sind oft breiter angelegt als ihr Text
					if(c is Label) continue;
					right = Math.Max(right, c.Right);
					left = Math.Min(left, c.Left);
				}
				if((left == int.MaxValue) || (right <= 0)) return;
				int d = (w - right) - left;
				if((d < (int)Math.Round(3 * m_s)) || (d > w / 5)) return;

				int mid = w / 2;
				tp.SuspendLayout();
				try
				{
					foreach(Control c in tp.Controls)
					{
						if(c.Right <= mid) continue;
						if(c.Left >= mid) c.Left += d;
						else if(!c.AutoSize && !(c is Label))
						{
							// Listen: Spalten, die die Breite füllen, mitwachsen lassen (letzte Spalte)
							ListView lv = (c as ListView);
							int fill = -1;
							if((lv != null) && (lv.View == View.Details) && (lv.Columns.Count > 0))
							{
								int sum = 0;
								foreach(ColumnHeader ch in lv.Columns) sum += ch.Width;
								if(sum >= lv.ClientSize.Width - (int)Math.Round(30 * m_s)) fill = lv.Columns.Count - 1;
							}
							c.Width += d;
							if(fill >= 0) lv.Columns[fill].Width += d;
						}
					}
				}
				finally { tp.ResumeLayout(); }
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Nur die neue Seite gestalten (nicht den ganzen Dialog noch einmal).</summary>
		private void BeginStylePage(TabControl tc, TabPage tp, Form f)
		{
			try
			{
				if(tc.IsHandleCreated && !tc.IsDisposed)
					tc.BeginInvoke(new MethodInvoker(delegate
					{
						Palette p = m_p;
						if((p == null) || tc.IsDisposed || tp.IsDisposed) return;
						try
						{
							tp.UseVisualStyleBackColor = false;
							tp.BackColor = p.Card;
							tp.ForeColor = p.Text;
							if(m_cardPages.Add(tp))
							{
								tp.Paint += OnCardPaint;
								tp.Resize += delegate { tp.Invalidate(); };
								tp.Disposed += delegate { m_cardPages.Remove(tp); };
							}
							HookNestedPage(tc, tp);
							foreach(Control child in tp.Controls) ApplyControl(child, f);
							HookContainer(tp, f);
							CenterPage(tc, tp);
							tp.Invalidate(true);
							tc.Invalidate();
						}
						catch(Exception ex) { FluentThemeExt.Report(ex); }
					}));
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		private void BeginFitTabs(TabControl tc)
		{
			try
			{
				if(tc.IsHandleCreated && !tc.IsDisposed) tc.BeginInvoke(new MethodInvoker(delegate { FitTabs(tc, false); }));
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Seitlichen Innenabstand der Tabs so wählen, dass alle Tabs in eine Zeile passen
		/// (höchstens 12, mindestens 3 bei 100 %). Gemessen an den echten Tab-Breiten von Windows.</summary>
		private bool m_fitting;

		private void FitTabs(TabControl tc, bool allowGrow)
		{
			if(m_fitting) return;
			m_fitting = true;
			try
			{
				if(tc.IsDisposed) return;
				int maxPad = (int)Math.Round(12 * m_s);
				int minPad = (int)Math.Round(3 * m_s);
				int padY = Math.Max((int)Math.Round(8 * m_s), tc.Padding.Y);
				int n = tc.TabCount;
				int padX = maxPad;
				bool iconsHidden = false;
				if((n > 0) && tc.IsHandleCreated && (tc.ClientSize.Width > 0))
				{
					// Breite der Tabs ohne Innenabstand aus den aktuellen Tab-Rechtecken
					int total = 0;
					for(int i = 0; i < n; ++i)
					{
						int w = tc.GetTabRect(i).Width;
						if(w <= 0) return; // noch nicht angeordnet – nichts ändern
						total += w;
					}
					int text = total - 2 * tc.Padding.X * n;
					// Platz für den Rand und die halbfette Schrift des aktiven Tabs
					int avail = tc.ClientSize.Width - (int)Math.Round(16 * m_s);
					if(text + 2 * maxPad * n > avail)
					{
						// Reicht selbst der kleinste Abstand nicht: Windows hält für die Symbole Platz frei,
						// die hier ohnehin nicht gezeichnet werden. Symbole weglassen und neu messen.
						TabStripPainter tsp;
						if((text + 2 * minPad * n > avail) && (tc.ImageList != null) &&
							m_tabs.TryGetValue(tc, out tsp) && !tsp.HideIcons)
						{
							tsp.HideIcons = true;
							iconsHidden = true;
							// Anderer Abstand: Windows Forms legt die Leiste neu an und ordnet die Tabs neu
							tc.Padding = new Point((tc.Padding.X == minPad) ? (minPad + 1) : minPad,
								Math.Max(padY, tc.Padding.Y));
							total = 0;
							for(int i = 0; i < n; ++i) total += tc.GetTabRect(i).Width;
							text = total - 2 * tc.Padding.X * n;
						}
						padX = Math.Max(minPad, Math.Min(maxPad, (avail - text) / (2 * n)));
					}
				}
				else if(n > 0) return; // ohne Maße nichts ändern
				if(!allowGrow && !iconsHidden) padX = Math.Min(padX, tc.Padding.X);
				if((tc.Padding.X != padX) || (tc.Padding.Y < padY))
				{
					int before = (tc.IsHandleCreated ? tc.DisplayRectangle.Height : 0);
					tc.Padding = new Point(padX, Math.Max(padY, tc.Padding.Y));
					int after = (tc.IsHandleCreated ? tc.DisplayRectangle.Height : 0);
					// Die höhere Tab-Leiste nimmt den Seiten Höhe weg – ohne Ausgleich wird der untere
					// Rand eng gesetzter Seiten abgeschnitten (z. B. im Passwort-Generator)
					// Nur so viel ausgleichen, wie der Inhalt braucht (einheitlicher Rand unten), sonst
					// bleibt in manchen Dialogen unten zu viel Platz
					if((before > 0) && (after > 0) && (before > after) && m_grownTabs.Add(tc))
					{
						TabControl t3 = tc;
						tc.Disposed += delegate { m_grownTabs.Remove(t3); };
						int need = ContentBottom(tc) + (int)Math.Round(8 * m_s) - after;
						if(need > 0) GrowForTabs(tc, need);
					}
				}
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
			finally { m_fitting = false; }
		}

		private readonly HashSet<TabControl> m_grownTabs = new HashSet<TabControl>();

		/// <summary>Unterkante des tiefsten festen Elements auf allen Seiten (frei angeordnete
		/// Elemente; angedockte und unten verankerte passen sich selbst an).</summary>
		private static int ContentBottom(TabControl tc)
		{
			int b = 0;
			foreach(TabPage tp in tc.TabPages)
			{
				foreach(Control c in tp.Controls)
				{
					if((c.Dock != DockStyle.None) || ((c.Anchor & AnchorStyles.Bottom) != 0)) continue;
					b = Math.Max(b, c.Bottom);
				}
			}
			return b;
		}
		private readonly HashSet<TabControl> m_shiftedTabs = new HashSet<TabControl>();

		/// <summary>Seiten etwas tiefer beginnen lassen (mehr Luft unter der Trennlinie der Tab-Leiste)
		/// und die Registerkarten um denselben Wert nach unten verlängern, damit die Seiten ihre Höhe
		/// behalten. Der Abstand oben und unten wird so gleichmäßiger. Nur wenn unten genug Platz ist.</summary>
		private void ShiftPages(TabControl tc, TabStripPainter painter)
		{
			try
			{
				Control par = tc.Parent;
				if((par == null) || (tc.Dock != DockStyle.None) || !tc.IsHandleCreated) return;
				int k = (int)Math.Round(4 * m_s);
				int limit = par.ClientSize.Height;
				foreach(Control c in par.Controls)
				{
					if((c == tc) || !c.Visible) continue;
					if((c.Right <= tc.Left) || (c.Left >= tc.Right)) continue; // nicht unterhalb
					if(c.Top >= tc.Bottom - (int)Math.Round(2 * m_s)) limit = Math.Min(limit, c.Top);
				}
				if(limit - tc.Bottom >= k + (int)Math.Round(4 * m_s)) tc.Height += k;
				// zu eng (z. B. Suchfeld direkt unter den Optionen): stattdessen das Fenster höher machen
				// und alles darunter nach unten schieben – so ist der Abstand in allen Dialogen gleich
				else if(!GrowForTabs(tc, k)) return;
				painter.ExtraTop = k;
				tc.PerformLayout();
				tc.Invalidate();
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Fenster und Registerkarten um d höher machen und alles darunter um d nach unten
		/// schieben, damit die Seiten ihre ursprüngliche Höhe behalten. Nur wenn die Registerkarten
		/// direkt im Fenster liegen; verankerte Elemente ordnet Windows Forms selbst neu an.</summary>
		private bool GrowForTabs(TabControl tc, int d)
		{
			try
			{
				Form f = tc.FindForm();
				if((f == null) || (tc.Parent != f) || (d <= 0) || (d > (int)Math.Round(40 * m_s))) return false;
				if(f.WindowState != FormWindowState.Normal) return false;

				int oldBottom = tc.Bottom;
				List<Control> below = new List<Control>();
				foreach(Control c in f.Controls)
				{
					if((c == tc) || ((c.Anchor & AnchorStyles.Bottom) != 0) || (c.Dock != DockStyle.None)) continue;
					if(c.Top >= oldBottom - (int)Math.Round(2 * m_s)) below.Add(c);
				}
				bool tcAnchored = ((tc.Anchor & AnchorStyles.Bottom) != 0);

				// Über die Fensterhöhe, nicht über ClientSize: Windows Forms rechnet ClientSize mit dem
				// ursprünglichen festen Rahmen um und würde das Fenster sonst zu klein machen
				f.Height += d;
				if(!tcAnchored) tc.Height += d;
				foreach(Control c in below) c.Top += d;
				return true;
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
			return false;
		}

		private readonly HashSet<TabPage> m_nestedPages = new HashSet<TabPage>();

		/// <summary>Seiten von Registerkarten auf einer Registerkarte: Beschriftungen ausrichten,
		/// sobald die Seite zu sehen ist (beim Öffnen des Dialogs ist sie noch verdeckt).</summary>
		private void HookNestedPage(TabControl tc, TabPage tp)
		{
			if(!TabStripPainter.IsNested(tc) || !m_nestedPages.Add(tp)) return;
			tp.VisibleChanged += delegate { if(tp.Visible) AlignLabels(tp); };
			tp.Disposed += delegate { m_nestedPages.Remove(tp); };
			if(tp.Visible) AlignLabels(tp);
		}

		/// <summary>Füllt ein TabControl die ganze Karte (Plugin-Optionen), würde es deren runde Ecken
		/// und Rahmen verdecken – deshalb etwas Rand lassen.</summary>
		private void InsetNestedTabs(TabControl tc)
		{
			TabPage host = (tc.Parent as TabPage);
			if((host == null) || (tc.Dock != DockStyle.Fill) || TabStripPainter.IsNested(host.Parent)) return;
			int d = (int)Math.Round(5 * m_s);
			Padding pd = host.Padding;
			if(Math.Min(Math.Min(pd.Left, pd.Top), Math.Min(pd.Right, pd.Bottom)) >= d) return;
			host.Padding = new Padding(Math.Max(pd.Left, d), Math.Max(pd.Top, d), Math.Max(pd.Right, d), Math.Max(pd.Bottom, d));
			host.Invalidate();
		}

		private readonly HashSet<GroupBox> m_groups = new HashSet<GroupBox>();

		/// <summary>Gruppenrahmen mit runden Ecken in der Rahmenfarbe des Designs.</summary>
		private void HookGroupBox(GroupBox gb)
		{
			if(m_groups.Add(gb))
			{
				gb.Paint += OnGroupPaint;
				gb.Disposed += delegate { m_groups.Remove(gb); };
				PropertyInfo pi = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
				if(pi != null) pi.SetValue(gb, true, null);
			}
			gb.Invalidate();
		}

		private void OnGroupPaint(object sender, PaintEventArgs e)
		{
			GroupBox gb = (sender as GroupBox);
			Palette p = m_p;
			if((gb == null) || (p == null) || (gb.RightToLeft == RightToLeft.Yes)) return;
			try
			{
				Color bg = gb.BackColor;
				if((bg.A < 255) && (gb.Parent != null)) bg = gb.Parent.BackColor;
				if(bg.A < 255) return;
				Graphics g = e.Graphics;
				using(SolidBrush b = new SolidBrush(bg)) { g.FillRectangle(b, gb.ClientRectangle); }

				int top = gb.Font.Height / 2;
				Rectangle r = Rectangle.FromLTRB(0, top, gb.ClientSize.Width, gb.ClientSize.Height);
				if((r.Width < 4) || (r.Height < 4)) return;
				// Gruppe ohne Inhalt (EarlyUpdateCheck blendet ihn je nach KeePass-Version aus): nur die
				// Überschrift, sonst bliebe ein leerer, flacher Rahmen
				if(r.Height >= 2 * gb.Font.Height) Gfx.Stroke(g, r, (int)Math.Round(6 * m_s), p.Border);

				string text = gb.Text;
				if((text == null) || (text.Trim().Length == 0)) return;
				const TextFormatFlags tf = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis |
					TextFormatFlags.HidePrefix;
				int x = (int)Math.Round(10 * m_s), gap = (int)Math.Round(3 * m_s);
				int w = Math.Min(TextRenderer.MeasureText(g, text, gb.Font, new Size(int.MaxValue, int.MaxValue), tf).Width,
					r.Width - 2 * x);
				if(w <= 0) return;
				Rectangle tr = new Rectangle(x, 0, w, gb.Font.Height);
				using(SolidBrush b = new SolidBrush(bg)) { g.FillRectangle(b, Rectangle.Inflate(tr, gap, 0)); }
				TextRenderer.DrawText(g, text, gb.Font, tr, gb.Enabled ? p.Text : p.Sub, bg, tf);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		private void OnCardPaint(object sender, PaintEventArgs e)
		{
			TabPage tp = (sender as TabPage);
			Palette p = m_p;
			if((tp == null) || (p == null)) return;
			if(TabStripPainter.IsNested(tp.Parent)) return; // liegt schon auf einer Karte
			try
			{
				Rectangle full = tp.ClientRectangle;
				// Karte oben etwas tiefer beginnen lassen: mehr Abstand zur Trennlinie der Tab-Leiste
				int top = (int)Math.Round(2 * m_s);
				Rectangle r = Rectangle.FromLTRB(full.Left, full.Top + top, full.Right, full.Bottom);
				if((r.Width < 4) || (r.Height < 4)) return;
				int rad = (int)Math.Round(8 * m_s);
				using(GraphicsPath path = Gfx.Round(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), rad))
				using(Region outside = new Region(full))
				{
					outside.Exclude(path);
					using(SolidBrush b = new SolidBrush(p.Bg)) { e.Graphics.FillRegion(b, outside); }
				}
				Gfx.Stroke(e.Graphics, r, rad, p.Border);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Beschriftungen („Titel:“, „Benutzername:“ …) senkrecht mittig zum Feld daneben
		/// setzen. Nur kleine Korrekturen (höchstens 8 px), damit nichts verrutscht.</summary>
		private void AlignLabels(Control parent)
		{
			if((parent == null) || parent.IsDisposed || (m_p == null)) return;
			try
			{
				int maxShift = (int)Math.Round(8 * m_s);
				foreach(Control lb in parent.Controls)
				{
					if(!((lb is Label) || (lb is CheckBox)) || !lb.AutoSize) continue;
					if(lb.Height >= 2 * lb.Font.Height) continue; // mehrzeilig
					Control best = null;
					int bestDiff = int.MaxValue;
					int lbMid = lb.Top + lb.Height / 2;
					foreach(Control c in parent.Controls)
					{
						if((c == lb) || !c.Visible || !IsField(c) || (c.Left < lb.Right - 4)) continue;
						int diff = (c.Top + c.Height / 2) - lbMid;
						if(Math.Abs(diff) > Math.Max(c.Height, lb.Height) / 2) continue;
						if((best == null) || (Math.Abs(diff) < Math.Abs(bestDiff)) ||
							((Math.Abs(diff) == Math.Abs(bestDiff)) && (c.Left < best.Left)))
						{
							best = c;
							bestDiff = diff;
						}
					}
					if((best != null) && (bestDiff != 0) && (Math.Abs(bestDiff) <= maxShift))
						lb.Top += bestDiff;
				}
				foreach(Control child in parent.Controls)
				{
					if(child.Controls.Count > 0) AlignLabels(child);
				}
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		private static bool IsField(Control c)
		{
			TextBoxBase tb = (c as TextBoxBase);
			if(tb != null) return !tb.Multiline;
			return ((c is ComboBox) || (c is DateTimePicker) || (c is NumericUpDown) ||
				QualityBarPainter.IsQualityBar(c));
		}

		private void GuardFieldBg(Control c)
		{
			Palette p = m_p;
			if((p == null) || c.IsDisposed) return;
			// Auswahllisten haben die Kartenfarbe, Eingabefelder die etwas abgesetzte Feldfarbe
			Color want = ((c is ComboBox) ? p.Card : FieldBg(p));
			Color cur = c.BackColor;
			if(cur.ToArgb() == want.ToArgb()) return;
			Color target;
			if((cur.ToArgb() == SystemColors.Window.ToArgb()) || (cur.ToArgb() == Color.White.ToArgb()) ||
				(cur.ToArgb() == p.Card.ToArgb()) || (cur.ToArgb() == SystemColors.Control.ToArgb()))
				target = want;
			else target = Palette.Blend(want, cur, p.Dark ? 0.30 : 0.60); // z. B. Rot bei Abweichung
			if(cur.ToArgb() != target.ToArgb()) c.BackColor = target;
		}

		/// <summary>Schmale Linie mit 3D-Rahmen (Label, Panel o. Ä.), die KeePass als Trenner nutzt.</summary>
		private bool IsSeparator(Control c)
		{
			if((c.Controls.Count > 0) || (c is TextBoxBase) || (c is ButtonBase)) return false;
			int lim = (int)Math.Round(3 * m_s) + 1;
			bool thin = (((c.Height <= lim) && (c.Width > 4 * lim)) || ((c.Width <= lim) && (c.Height > 4 * lim)));
			if(!thin) return false;
			PropertyInfo pi = c.GetType().GetProperty("BorderStyle", BindingFlags.Instance | BindingFlags.Public);
			if((pi == null) || (pi.PropertyType != typeof(BorderStyle))) return (c.BackColor == SeparatorColor());
			return ((BorderStyle)pi.GetValue(c, null) != BorderStyle.None) || (c.BackColor == SeparatorColor());
		}

		private Color SeparatorColor()
		{
			return ((m_p != null) ? m_p.Border : Color.Empty);
		}

		private static void SetBorderStyle(Control c, BorderStyle bs)
		{
			PropertyInfo pi = c.GetType().GetProperty("BorderStyle", BindingFlags.Instance | BindingFlags.Public);
			if((pi != null) && (pi.PropertyType == typeof(BorderStyle)) && pi.CanWrite) pi.SetValue(c, bs, null);
		}

		private void StyleButton(ButtonBase b)
		{
			ButtonSkin skin;
			if(!m_buttons.TryGetValue(b, out skin))
			{
				skin = new ButtonSkin(b, this);
				m_buttons[b] = skin;
				b.Disposed += delegate { m_buttons.Remove(b); };
			}
			skin.Apply();
		}
	}

	/// <summary>Zeichnet einen Button abgerundet im Windows-11-Stil. Der Standard-Button (OK)
	/// bekommt die Akzentfarbe, alle anderen sind weiß bzw. dunkel mit feinem Rahmen.</summary>
	internal sealed class ButtonSkin
	{
		private readonly ButtonBase m_b;
		private readonly DialogStyler m_owner;
		private bool m_hot;
		private bool m_down;
		private bool m_applied;
		private bool m_shield;

		public ButtonSkin(ButtonBase b, DialogStyler owner)
		{
			m_b = b;
			m_owner = owner;
			b.Paint += OnPaint;
			b.MouseEnter += delegate { m_hot = true; m_b.Invalidate(); };
			b.MouseLeave += delegate { m_hot = false; m_down = false; m_b.Invalidate(); };
			b.MouseDown += delegate(object s, MouseEventArgs e) { if(e.Button == MouseButtons.Left) { m_down = true; m_b.Invalidate(); } };
			b.MouseUp += delegate { m_down = false; m_b.Invalidate(); };
			b.GotFocus += delegate { m_b.Invalidate(); };
			b.LostFocus += delegate { m_b.Invalidate(); };
			b.EnabledChanged += delegate { m_b.Invalidate(); };
			b.HandleCreated += OnHandleCreated;
			CheckBox cb = (b as CheckBox);
			if(cb != null) cb.CheckedChanged += delegate { m_b.Invalidate(); };
			RadioButton rb = (b as RadioButton);
			if(rb != null) rb.CheckedChanged += delegate { m_b.Invalidate(); };
		}

		private bool IsChecked()
		{
			CheckBox cb = (m_b as CheckBox);
			if(cb != null) return cb.Checked;
			RadioButton rb = (m_b as RadioButton);
			return ((rb != null) && rb.Checked);
		}

		/// <summary>KeePass stellt Knöpfe mit Administrator-Schild auf FlatStyle.System um (UIUtil.SetShield,
		/// auch durch Plugins); dabei legt Windows Forms sie neu an. Windows zeichnet sie dann selbst, im
		/// dunklen Design weiß. Deshalb zurückstellen und den Schild selbst zeichnen.</summary>
		private void OnHandleCreated(object sender, EventArgs e)
		{
			if(!m_applied || (m_owner.Palette == null) || (m_b.FlatStyle != FlatStyle.System) ||
				(m_b.GetType() != typeof(Button))) return; // nicht SplitButtonEx (Knopf mit Pfeil)
			try { m_b.BeginInvoke(new MethodInvoker(AdoptShield)); }
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		private void AdoptShield()
		{
			try
			{
				if(m_b.IsDisposed || (m_owner.Palette == null) || (m_b.FlatStyle != FlatStyle.System)) return;
				m_shield = true;
				Apply();

				// Platz für Schild und Text: nach links verbreitern, soweit dort frei ist
				if((m_b.Parent == null) || m_b.AutoSize || (m_b.Dock != DockStyle.None)) return;
				float s = m_owner.Scale;
				int need = TextRenderer.MeasureText(m_b.Text, m_b.Font, Size.Empty, TextFormatFlags.SingleLine |
					TextFormatFlags.HidePrefix).Width + (int)Math.Round((16 + 6 + 2 * 7) * s);
				int d = need - m_b.Width;
				if(d <= 0) return;
				int limit = (int)Math.Round(6 * s);
				foreach(Control c in m_b.Parent.Controls)
				{
					if((c == m_b) || !c.Visible || (c.Bottom <= m_b.Top) || (c.Top >= m_b.Bottom)) continue;
					if(c.Left < m_b.Left) limit = Math.Max(limit, c.Right + (int)Math.Round(6 * s));
				}
				d = Math.Min(d, m_b.Left - limit);
				if(d > 0) m_b.SetBounds(m_b.Left - d, m_b.Top, m_b.Width + d, m_b.Height);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		public void Apply()
		{
			Palette p = m_owner.Palette;
			if(p == null) return;
			m_applied = true;
			m_b.FlatStyle = FlatStyle.Flat;
			m_b.FlatAppearance.BorderSize = 0;
			m_b.UseVisualStyleBackColor = false;
			m_b.BackColor = ((m_b.Parent != null) ? m_b.Parent.BackColor : p.Bg);
			m_b.ForeColor = p.Text;
			m_b.Invalidate();
		}

		private bool IsPrimary()
		{
			Form f = m_b.FindForm();
			return ((f != null) && (m_b is IButtonControl) && (f.AcceptButton == (IButtonControl)m_b));
		}

		private void OnPaint(object sender, PaintEventArgs e)
		{
			Palette p = m_owner.Palette;
			if(p == null) return;
			try
			{
				float s = m_owner.Scale;
				int r6 = (int)Math.Round(5 * s);
				Graphics g = e.Graphics;
				Color parentBg = ((m_b.Parent != null) ? m_b.Parent.BackColor : p.Bg);
				g.Clear(parentBg);

				Rectangle rc = new Rectangle(1, 1, m_b.Width - 2, m_b.Height - 2);
				bool primary = IsPrimary();
				bool enabled = m_b.Enabled;
				Color fill, border, text;

				if(primary && enabled)
				{
					Color acc = p.Pill;
					fill = (m_down ? Palette.Blend(acc, p.Dark ? Color.Black : Color.Black, 0.18) :
						(m_hot ? Palette.Blend(acc, p.Dark ? Color.White : Color.Black, 0.10) : acc));
					border = fill;
					text = ((Palette.Contrast(fill, Color.White) >= 3.0) ? Color.White : Color.Black);
				}
				else
				{
					Color baseFill = (p.Dark ? p.BtnBg : p.Card);
					if(IsChecked() && enabled) baseFill = Palette.Blend(baseFill, p.Pill, p.Dark ? 0.30 : 0.16);
					fill = (!enabled ? Palette.Blend(baseFill, parentBg, 0.5) : (m_down ? p.Sel : (m_hot ? p.CardHover : baseFill)));
					border = p.Border;
					text = (enabled ? p.Text : Palette.Blend(p.Sub, fill, 0.35));
				}

				Gfx.Fill(g, rc, r6, fill);
				Gfx.Stroke(g, rc, r6, border);
				if(m_b.Focused && enabled)
				{
					Rectangle fr = new Rectangle(0, 0, m_b.Width, m_b.Height);
					Gfx.Stroke(g, fr, r6 + 1, p.Pill);
				}

				// Inhalt: optionales Bild links vom Text bzw. mittig
				Rectangle content = Rectangle.Inflate(rc, -(int)Math.Round(6 * s), -2);
				Image img = m_b.Image;
				string txt = m_b.Text;
				if(m_shield && (img == null))
				{
					int iw = (int)Math.Round(16 * s), gap = (int)Math.Round(6 * s);
					int tw = TextRenderer.MeasureText(g, txt, m_b.Font, Size.Empty, TextFormatFlags.SingleLine |
						TextFormatFlags.NoPadding | TextFormatFlags.HidePrefix).Width;
					if(iw + gap + tw > content.Width)
					{
						content = Rectangle.Inflate(rc, -(int)Math.Round(3 * s), -2);
						gap = (int)Math.Round(3 * s);
					}
					int ix = content.Left + Math.Max(0, (content.Width - iw - gap - tw) / 2);
					using(Icon ic = new Icon(SystemIcons.Shield, iw, iw))
					{
						g.DrawIcon(ic, new Rectangle(ix, content.Top + (content.Height - iw) / 2, iw, iw));
					}
					Rectangle tr = Rectangle.FromLTRB(ix + iw + gap, content.Top, content.Right, content.Bottom);
					TextRenderer.DrawText(g, txt, m_b.Font, tr, text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
						TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.HidePrefix);
				}
				else if(img != null)
				{
					int iw = img.Width, ih = img.Height;
					int tw = (string.IsNullOrEmpty(txt) ? 0 : TextRenderer.MeasureText(g, txt, m_b.Font).Width);
					int total = iw + ((tw > 0) ? ((int)Math.Round(6 * s) + tw) : 0);
					int ix = content.Left + Math.Max(0, (content.Width - total) / 2);
					int iy = content.Top + (content.Height - ih) / 2;
					if(enabled) g.DrawImage(img, new Rectangle(ix, iy, iw, ih));
					else ControlPaint.DrawImageDisabled(g, img, ix, iy, fill);
					if(tw > 0)
					{
						Rectangle tr = new Rectangle(ix + iw + (int)Math.Round(6 * s), content.Top, tw, content.Height);
						TextRenderer.DrawText(g, txt, m_b.Font, tr, text, TextFormatFlags.Left |
							TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
							TextFormatFlags.HidePrefix);
					}
				}
				else if(!string.IsNullOrEmpty(txt))
				{
					// Einzeilig, solange der Text in den Knopf passt (notfalls mit weniger Innenabstand);
					// umbrechen nur, wenn der Knopf hoch genug für zwei Zeilen ist
					int one = TextRenderer.MeasureText(g, txt, m_b.Font, Size.Empty,
						TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.HidePrefix).Width;
					Rectangle area = content;
					if((one > content.Width) && (one <= rc.Width - 4)) area = Rectangle.Inflate(rc, -2, -2);
					bool twoLines = (content.Height >= 2 * m_b.Font.Height);
					TextFormatFlags tf = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
						TextFormatFlags.EndEllipsis | TextFormatFlags.HidePrefix;
					if(twoLines && (one > area.Width)) tf |= TextFormatFlags.WordBreak;
					else tf |= TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
					TextRenderer.DrawText(g, txt, m_b.Font, area, text, tf);
				}
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}
	}
}
