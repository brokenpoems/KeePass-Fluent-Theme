// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

using KeePass.Plugins;

using KeePassLib;
using KeePassLib.Security;

namespace FluentTheme
{
	/// <summary>Moderne Detailansicht unter der Eintragsliste: Anmeldedaten, weitere Felder
	/// (z. B. URL 2) sowie Notizen und Info als Karten.</summary>
	internal sealed class DetailsPanel : Panel
	{
		private enum Glyph
		{
			Copy,
			Eye,
			EyeOff,
			Open,
			Save,
			Check,
			Plus,
			Edit
		}

		private sealed class Btn
		{
			public readonly Glyph Glyph;
			public readonly string Tip;
			public readonly Action Click;

			public Btn(Glyph g, string tip, Action click)
			{
				this.Glyph = g;
				this.Tip = tip;
				this.Click = click;
			}
		}

		private sealed class Hit
		{
			public Rectangle Rect;
			public Action Click;
			public Action DoubleClick;
			public string Tip;
			public bool IsCopy;
			public bool IsReveal;   // Auge „Passwort anzeigen“ – auch während des Bearbeitens erlaubt
		}

		private const TextFormatFlags TfLine = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
			TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
		private const string Mask = "\u25CF\u25CF\u25CF\u25CF\u25CF\u25CF\u25CF\u25CF\u25CF\u25CF";

		// Schriftgrößen in Punkt (werden von Windows mit der Anzeigeskalierung vergrößert)
		private const float SizeBase = 9.75f;
		private const float SizeLabel = 9f;
		private const float SizeTitle = 13f;
		private const float SizeHead = 10.5f;

		private readonly IPluginHost m_host;
		private readonly ListView m_lv;
		private readonly EntryListPainter m_painter;
		private readonly List<Hit> m_hits = new List<Hit>();
		private readonly Dictionary<string, Rectangle> m_valueRects = new Dictionary<string, Rectangle>(StringComparer.Ordinal);
		private readonly ToolTip m_tip = new ModernToolTip();

		private Palette m_p;
		private float m_s = 1f;
		private Font m_fBase;
		private Font m_fLink;
		private Font m_fLabel;
		private Font m_fTitle;
		private Font m_fHead;
		private Font m_fMono;
		private int m_rowH = 32;

		private PwEntry m_entry;
		private DateTime m_entryMod = DateTime.MinValue;
		private ulong m_entryUse;
		private int m_selCount = -1;
		private bool m_reveal;
		private int m_bits = -1;
		private Rectangle m_hotRect = Rectangle.Empty;
		private string m_tipText = string.Empty;
		private int m_contentH;

		// Passwort automatisch wieder verbergen, Rückmeldung beim Kopieren, Notizen aufklappen
		private readonly Timer m_timer = new Timer();
		private int m_revealSeconds = 15;
		private DateTime m_revealUntil = DateTime.MaxValue;
		private Rectangle m_copiedRect = Rectangle.Empty;
		private Rectangle m_shotHead = Rectangle.Empty;   // Kopfzeile (Symbol, Titel) – für Screenshots
		private Rectangle m_shotCard = Rectangle.Empty;   // erste Karte „Anmeldedaten“
		private DateTime m_copiedUntil = DateTime.MinValue;
		private int m_clearSeconds;
		private bool m_notesExpanded;
		private NotesBox m_notesBox;      // Notizen als markierbarer Text (einzelne Teile kopieren)
		private bool m_notesPlaced;       // beim Zeichnen gesetzt; sonst wird das Feld ausgeblendet
		private Rectangle m_notesEmptyRect = Rectangle.Empty; // Fläche von „Keine Notizen“ (Inhaltskoordinaten)
		private Rectangle m_notesHole = Rectangle.Empty;   // Aussparung für „Kopiert“ (siehe SetNotesHole)
		private Rectangle m_notesHoleBounds = Rectangle.Empty;
		// Markierbare Werte (Benutzername, weitere Felder): je Zeile ein Textfeld, beim Zeichnen gesetzt
		private readonly List<NotesBox> m_fieldBoxes = new List<NotesBox>();
		private int m_fieldUsed;
		private Totp m_totp;
		private bool m_totpBad; // Einmalcode-Feld vorhanden, aber kein Code berechenbar
		private CopyResult m_copyRes = CopyResult.Ok; // Ergebnis des letzten Kopierens (für die Rückmeldung „Kopiert“)
		private long m_totpTick = -1;

		// Direktes Bearbeiten in der Detailansicht (Doppelklick auf einen Wert)
		private NotesBox m_editBox;      // gerade bearbeitete Notizen (mehrzeilig)
		private NotesBox m_editHiddenBox; // beim Bearbeiten ausgeblendetes Wertfeld
		private ValueBox m_valueEdit;    // Editor für direkt gezeichnete Werte (Passwort, URL, geschützte Felder)
		private string m_editField;
		private string m_editOriginal;
		private PwEntry m_editEntry;
		private bool m_editOn;
		private bool m_editTouched;      // wurde im Feld etwas eingegeben/gelöscht?
		private Rectangle m_editContent; // Wertfläche in Inhaltskoordinaten (ohne Bildlauf)
		private bool m_editProtected;    // bearbeiteter Wert ist geschützt
		private Font m_editFont;         // Schrift des Werts (für die Maske)
		private bool m_revealDown;       // Auge-Klick im WndProc bereits verarbeitet (eigener Klickpfad)
		private bool m_maskChanging;     // Maske wird umgeschaltet (TextBox baut Handle neu)
		private int m_revealTick = int.MinValue; // Schutz vor doppeltem Umschalten pro Klick
		private readonly Timer m_clickTimer = new Timer(); // hält den Einzelklick zurück, wenn ein Doppelklick möglich ist
		private Hit m_pendingClick;

		/// <summary>Klick auf einen Tag-Chip im Kopf der Detailansicht.</summary>
		public event EventHandler<TagEventArgs> TagClicked;

		/// <summary>Sekunden, nach denen ein angezeigtes Passwort wieder verborgen wird (0 = nie).</summary>
		public int RevealSeconds
		{
			get { return m_revealSeconds; }
			set
			{
				m_revealSeconds = Math.Max(0, value);
				if(m_reveal) m_revealUntil = ((m_revealSeconds > 0) ? DateTime.Now.AddSeconds(m_revealSeconds) :
					DateTime.MaxValue);
				UpdateTimer();
			}
		}

		// Breiten der drei Karten (Anteile), per Maus zwischen den Karten verstellbar
		private readonly float[] m_colRatio = new float[] { 1f / 3f, 1f / 3f, 1f / 3f };
		private readonly Rectangle[] m_splitters = new Rectangle[2];
		private int m_splitHot = -1;
		private int m_splitDrag = -1;
		private int m_splitAvail;   // Breite aller Karten ohne Lücken beim Ziehen
		private int m_splitLeft;    // linker Rand der ersten Karte beim Ziehen

		/// <summary>Kartenbreiten wurden mit der Maus geändert (zum Speichern).</summary>
		public event EventHandler ColumnsChanged;

		/// <summary>Anteile der drei Karten als Text „a;b;c“ (invariant), z. B. zum Speichern.</summary>
		public string ColumnRatios
		{
			get
			{
				return string.Join(";", new string[] {
					m_colRatio[0].ToString("0.####", CultureInfo.InvariantCulture),
					m_colRatio[1].ToString("0.####", CultureInfo.InvariantCulture),
					m_colRatio[2].ToString("0.####", CultureInfo.InvariantCulture) });
			}
			set
			{
				float[] r = new float[] { 1f / 3f, 1f / 3f, 1f / 3f };
				try
				{
					string[] parts = (value ?? string.Empty).Split(';');
					if(parts.Length == 3)
					{
						float a, b, c;
						if(float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out a) &&
							float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out b) &&
							float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out c) &&
							(a > 0.05f) && (b > 0.05f) && (c > 0.05f))
						{
							float sum = a + b + c;
							r = new float[] { a / sum, b / sum, c / sum };
						}
					}
				}
				catch(Exception) { }
				for(int i = 0; i < 3; ++i) m_colRatio[i] = r[i];
				Invalidate();
			}
		}

		/// <summary>Benötigte Höhe des Inhalts hat sich geändert (für die automatische Höhe).</summary>
		public event EventHandler ContentHeightChanged;

		/// <summary>Benötigte Höhe für den aktuellen Eintrag (0 = kein Eintrag ausgewählt).</summary>
		public int ContentHeight
		{
			get { return m_contentH; }
		}

		public DetailsPanel(IPluginHost host, ListView lv, EntryListPainter painter)
		{
			m_host = host;
			m_lv = lv;
			m_painter = painter;

			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
			this.AutoScroll = true;
			this.Dock = DockStyle.Fill;
			this.Name = "FluentThemeDetails";

			m_timer.Interval = 250;
			m_timer.Tick += OnTimerTick;

			m_clickTimer.Interval = Math.Max(200, SystemInformation.DoubleClickTime);
			m_clickTimer.Tick += OnClickTimerTick;
			this.Resize += delegate { CancelEdit(); };
			// Beim Scrollen (Mausrad, Fokus) bleibt der Editor auf der Wertzeile
			this.Scroll += delegate { RelayoutValueEditor(); };
		}

		private void UpdateTimer()
		{
			bool need = ((m_reveal && (m_revealSeconds > 0)) || !m_copiedRect.IsEmpty || (m_totp != null));
			if(need != m_timer.Enabled) m_timer.Enabled = need;
		}

		/// <summary>Für Screenshots: keine Aktualisierung (Countdown des Einmalcodes) zwischen den
		/// beiden Aufnahmen vor schwarzem und weißem Hintergrund.</summary>
		public bool Frozen;

		private void OnTimerTick(object sender, EventArgs e)
		{
			if(this.Frozen) return;
			try
			{
				DateTime now = DateTime.Now;
				if(m_reveal && (m_revealSeconds > 0) && (now >= m_revealUntil))
				{
					m_reveal = false;
					m_revealUntil = DateTime.MaxValue;
					UpdateEditorMask();
					Invalidate();
				}
				if(m_totp != null)
				{
					long tick = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond;
					if(tick != m_totpTick)
					{
						m_totpTick = tick;
						Invalidate();
					}
				}
				if(!m_copiedRect.IsEmpty && (now >= m_copiedUntil))
				{
					m_copiedRect = Rectangle.Empty;
					Invalidate();
				}
				UpdateTimer();
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		protected override void Dispose(bool disposing)
		{
			if(disposing)
			{
				DisposeFonts();
				m_timer.Dispose();
				m_clickTimer.Dispose();
				m_tip.Dispose();
			}
			base.Dispose(disposing);
		}

		private int D(int v)
		{
			return (int)Math.Round(v * m_s);
		}

		private void DisposeFonts()
		{
			if(m_fBase != null) { m_fBase.Dispose(); m_fBase = null; }
			if(m_fLink != null) { m_fLink.Dispose(); m_fLink = null; }
			if(m_fLabel != null) { m_fLabel.Dispose(); m_fLabel = null; }
			if(m_fTitle != null) { m_fTitle.Dispose(); m_fTitle = null; }
			if(m_fHead != null) { m_fHead.Dispose(); m_fHead = null; }
			if(m_fMono != null) { m_fMono.Dispose(); m_fMono = null; }
		}

		private static Font MakeFont(string family, float size, FontStyle style, FontStyle fallbackStyle)
		{
			try
			{
				using(FontFamily ff = new FontFamily(family)) { }
				return new Font(family, size, style);
			}
			catch(ArgumentException)
			{
				return new Font(SystemFonts.MessageBoxFont.FontFamily, size, style | fallbackStyle);
			}
		}

		public void SetPalette(Palette p, float scale)
		{
			m_p = p;
			m_s = scale;
			this.BackColor = p.Bg;
			this.ForeColor = p.Text;

			DisposeFonts();
			m_fBase = MakeFont("Segoe UI", SizeBase, FontStyle.Regular, FontStyle.Regular);
			m_fLink = MakeFont("Segoe UI", SizeBase, FontStyle.Underline, FontStyle.Regular);
			m_fLabel = MakeFont("Segoe UI", SizeLabel, FontStyle.Regular, FontStyle.Regular);
			m_fTitle = MakeFont("Segoe UI Semibold", SizeTitle, FontStyle.Regular, FontStyle.Bold);
			m_fHead = MakeFont("Segoe UI Semibold", SizeHead, FontStyle.Regular, FontStyle.Bold);
			m_fMono = MakeFont("Consolas", SizeBase + 0.5f, FontStyle.Regular, FontStyle.Regular);
			m_rowH = Math.Max(D(30), m_fBase.Height + D(14));
			if(m_notesBox != null) StyleNotesBox();
			foreach(NotesBox fb in m_fieldBoxes) { fb.Font = m_fBase; fb.SetNoMargins(); }
			ThemeScrollBars();
			Invalidate();
		}

		public void RefreshIfChanged(bool force)
		{
			// Ohne offene Datenbank (geschlossen oder gesperrt) wird nie ein Eintrag übernommen –
			// auch dann nicht, wenn KeePass die Auswahl noch einen Moment lang zurückgibt
			if((m_host.Database == null) || !m_host.Database.IsOpen)
			{
				if(m_entry != null) ClearEntry();
				else if(force) Invalidate();
				return;
			}

			PwEntry pe = null;
			int cnt = m_lv.SelectedIndices.Count;
			if(cnt == 1)
			{
				try { pe = m_host.MainWindow.GetSelectedEntry(true); }
				catch(Exception) { pe = null; }
			}

			DateTime mod = ((pe != null) ? pe.LastModificationTime : DateTime.MinValue);
			// Verwendungen ändern sich ohne Änderungszeit (z. B. nach dem Kopieren) – für die
			// weiteren Eigenschaften mit vergleichen
			ulong use = (((pe != null) && this.MoreProps) ? pe.UsageCount : 0);
			if(!force && (pe == m_entry) && (mod == m_entryMod) && (use == m_entryUse) && (cnt == m_selCount)) return;

			if(pe != m_entry)
			{
				m_reveal = false;
				m_notesExpanded = false;
				// Markierungen des vorherigen Eintrags aufheben
				if(m_notesBox != null) m_notesBox.Select(0, 0);
				foreach(NotesBox fb in m_fieldBoxes) fb.Select(0, 0);
				m_copiedRect = Rectangle.Empty;
				UpdateTimer();
				this.AutoScrollPosition = new Point(0, 0);
			}
			m_entry = pe;
			m_entryMod = mod;
			m_entryUse = use;
			m_totp = Totp.FromEntry(pe);
			m_totpBad = ((m_totp == null) && Totp.HasTotpField(pe));
			UpdateTimer();
			m_selCount = cnt;
			m_bits = -1;
			Invalidate();
		}

		private void ToggleReveal()
		{
			// Ein Klick darf nur einmal umschalten (Mauspfad und WndProc dürfen sich nicht
			// gegenseitig aufheben).
			int now = Environment.TickCount;
			if(unchecked((uint)(now - m_revealTick)) < 220u) return;
			m_revealTick = now;
			m_reveal = !m_reveal;
			m_revealUntil = ((m_reveal && (m_revealSeconds > 0)) ? DateTime.Now.AddSeconds(m_revealSeconds) :
				DateTime.MaxValue);
			UpdateTimer();
			UpdateEditorMask();
			Invalidate();
		}

		/// <summary>Maske/Farbe des laufenden Editors an den Knopf „Passwort anzeigen“ anpassen.</summary>
		private void UpdateEditorMask()
		{
			if((m_valueEdit == null) || !m_editOn || (m_editFont == null)) return;
			bool wasFocused = m_valueEdit.Focused;
			int selStart = m_valueEdit.SelectionStart;
			int selLen = m_valueEdit.SelectionLength;
			m_maskChanging = true;
			try
			{
				m_valueEdit.Font = ((m_editProtected && m_reveal) ? m_fMono : m_editFont);
				// Das Umschalten baut intern das Handle neu (ES_PASSWORD) und kostet den Fokus.
				// Der dadurch ausgelöste LostFocus darf nicht als „Bearbeiten beendet“ gelten.
				m_valueEdit.UseSystemPasswordChar = (m_editProtected && !m_reveal);
			}
			finally { m_maskChanging = false; }
			if(wasFocused && m_editOn)
			{
				m_valueEdit.Focus();
				m_valueEdit.Select(selStart, selLen);
			}
			if(m_valueEdit.Visible) RelayoutValueEditor();
		}

		/// <summary>Beginnt die Bearbeitung eines direkt gezeichneten Werts (Passwort, URL, …).</summary>
		private void BeginValueEdit(string field, Rectangle r)
		{
			CommitEdit();
			// r ist in der Zeichenansicht (mit damaligem Bildlauf) – für die dauerhafte
			// Position aber in Inhaltskoordinaten umrechnen (ohne Bildlauf).
			Rectangle content;
			if(string.IsNullOrEmpty(field) || !m_valueRects.TryGetValue(field, out content))
				content = ToContent(r);
			OpenValueEditor(field, content, m_fBase, m_p.Card);
		}

		/// <summary>Feldtextfeld (Titel, Benutzername, eigenes Feld) ausblenden und den Editor
		/// darüberlegen – so bleiben keine Zeichenreste des alten Werts stehen.</summary>
		private void BeginBoxEdit(NotesBox b)
		{
			if((b == null) || string.IsNullOrEmpty(b.Field)) return;
			CommitEdit();
			// Gemerkte Wertzelle (Inhaltskoordinaten) bevorzugen: b.Bounds kann nach einem
			// Bildlauf veraltet sein, weil ausgeblendete Felder nicht mitscrollen.
			Rectangle content;
			if(!m_valueRects.TryGetValue(b.Field, out content))
				content = ToContent(b.Bounds);
			Font f = b.Font;
			Color back = b.BackColor;
			m_editHiddenBox = b;
			b.Visible = false;
			if(!OpenValueEditor(b.Field, content, f, back))
			{
				b.Visible = true;
				m_editHiddenBox = null;
			}
		}

		/// <summary>Zeichenkoordinaten (mit Bildlauf) → Inhaltskoordinaten (ohne Bildlauf).</summary>
		private Rectangle ToContent(Rectangle r)
		{
			Point sp = this.AutoScrollPosition;
			r.Offset(-sp.X, -sp.Y);
			return r;
		}

		/// <summary>Inhaltskoordinaten (ohne Bildlauf) → aktuelle Zeichenkoordinaten.</summary>
		private Rectangle ToClient(Rectangle content)
		{
			Point sp = this.AutoScrollPosition;
			content.Offset(sp.X, sp.Y);
			return content;
		}

		/// <summary>Position und Höhe des Editors für die gemerkte Wertfläche.</summary>
		private Rectangle EditorBounds()
		{
			Rectangle rc = ToClient(m_editContent);
			// TextBoxen erzwingen ihre PreferredHeight; mit dieser Höhe exakt mittig setzen,
			// sonst rutscht der Editor bei hohen Zeilen (Passwort/URL) nach oben.
			int h = m_valueEdit.PreferredHeight;
			return new Rectangle(rc.Left - D(2), rc.Top + (rc.Height - h) / 2,
				Math.Max(D(80), rc.Width + D(4)), h);
		}

		/// <summary>Editor nach einem Bildlauf bzw. nach dem Fokus erneut ausrichten.</summary>
		private void RelayoutValueEditor()
		{
			try
			{
				if(!m_editOn || (m_valueEdit == null) || !m_valueEdit.Visible) return;
				Rectangle rb = EditorBounds();
				if(m_valueEdit.Bounds == rb) return;
				Rectangle old = m_valueEdit.Bounds;
				m_valueEdit.Bounds = rb;
				Invalidate(Rectangle.Union(Rectangle.Inflate(old, D(2), D(2)),
					Rectangle.Inflate(rb, D(2), D(2))));
				Update();
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		private bool OpenValueEditor(string field, Rectangle content, Font font, Color back)
		{
			try
			{
				if((m_entry == null) || string.IsNullOrEmpty(field)) return false;
				if(m_valueEdit == null)
				{
					m_valueEdit = new ValueBox();
					m_valueEdit.BorderStyle = BorderStyle.FixedSingle;
					m_valueEdit.Visible = false;
					m_valueEdit.EditCancel = CancelEdit;
					m_valueEdit.EditCommit = CommitEdit;
					m_valueEdit.KeyDown += OnValueEditKeyDown;
					m_valueEdit.LostFocus += OnValueEditLostFocus;
					m_valueEdit.TextChanged += OnEditTextChanged;
					this.Controls.Add(m_valueEdit);
				}
				ProtectedString ps = m_entry.Strings.Get(field);
				bool prot = ((ps != null) && ps.IsProtected);
				m_editOn = true;
				m_editField = field;
				m_editOriginal = m_entry.Strings.ReadSafe(field);
				m_editEntry = m_entry;
				m_editContent = content;
				// Geschützte Werte bleiben beim Bearbeiten maskiert – nur der Knopf
				// „Passwort anzeigen“ (m_reveal) zeigt den Klartext.
				m_editProtected = prot;
				m_editFont = font;
				m_valueEdit.Font = ((prot && m_reveal) ? m_fMono : font);
				m_valueEdit.UseSystemPasswordChar = (prot && !m_reveal);
				m_valueEdit.BackColor = back;
				m_valueEdit.ForeColor = m_p.Text;
				m_valueEdit.Text = m_editOriginal;
				m_editTouched = false;
				Rectangle rb = EditorBounds();
				m_valueEdit.Bounds = rb;
				// Bereich großzügig neu zeichnen und sofort ausführen, damit keine alten
				// Zeichenreste unter/neben dem Editor stehen bleiben
				Rectangle cover = Rectangle.Inflate(rb, D(2), D(2));
				Invalidate(cover);
				Update();
				m_valueEdit.Visible = true;
				m_valueEdit.BringToFront();
				m_valueEdit.SelectAllOnNextFocus = true;
				// Erst Fokus, dann alles markieren: Focus setzt die Auswahl sonst auf den Anfang
				// zurück, und neu getippte Zeichen würden neben dem alten Wert stehen bleiben.
				m_valueEdit.Focus();
				m_valueEdit.SelectAll();
				// Fokussieren kann die Ansicht scrollen (AutoScroll). Erst danach steht die
				// endgültige Position fest – dann den Editor exakt auf die Wertzeile setzen.
				if(this.IsHandleCreated)
				{
					this.BeginInvoke(new MethodInvoker(delegate
					{
						if(this.IsDisposed) return;
						RelayoutValueEditor();
					}));
				}
				return true;
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				m_editOn = false;
				m_editField = null;
				m_editOriginal = null;
				m_editEntry = null;
				if(m_valueEdit != null) m_valueEdit.Visible = false;
				return false;
			}
		}

		/// <summary>Notizen bearbeiten: mehrzeilig, Enter macht eine neue Zeile, Strg+Enter speichert.</summary>
		private void BeginNotesEdit()
		{
			try
			{
				CommitEdit();
				if(m_entry == null) return;
				// Noch keine Notizen: ein leeres Feld an der Stelle der Anzeige öffnen
				if((m_notesBox == null) || !m_notesBox.Visible)
				{
					if(m_notesEmptyRect.IsEmpty) return;
					EnsureNotesBox();
					Rectangle rc = ToClient(m_notesEmptyRect);
					rc.Height = Math.Max(rc.Height, m_fBase.Height * 3 + D(8));
					m_notesBox.Text = string.Empty;
					m_notesBox.Bounds = rc;
					m_notesBox.Visible = true;
				}
				m_editOn = true;
				m_editBox = m_notesBox;
				m_editField = PwDefs.NotesField;
				m_editOriginal = m_notesBox.Text;
				m_editEntry = m_entry;
				m_notesBox.ReadOnly = false;
				m_notesBox.BorderStyle = BorderStyle.FixedSingle;
				m_notesBox.KeyDown += OnNotesEditKeyDown;
				m_notesBox.LostFocus += OnBoxEditLostFocus;
				m_editTouched = false;
				m_notesBox.Select(m_notesBox.TextLength, 0);
				m_notesBox.Focus();
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		private void OnNotesEditKeyDown(object sender, KeyEventArgs e)
		{
			if(e.KeyCode == Keys.Escape) { e.Handled = e.SuppressKeyPress = true; CancelEdit(); }
			else if((e.KeyCode == Keys.Enter) && ((Control.ModifierKeys & Keys.Control) == Keys.Control))
			{
				e.Handled = e.SuppressKeyPress = true;
				CommitEdit();
			}
		}

		private void OnValueEditKeyDown(object sender, KeyEventArgs e)
		{
			if((e.KeyCode == Keys.Delete) || (e.KeyCode == Keys.Back)) m_editTouched = true;
			if(e.KeyCode == Keys.Escape) { e.Handled = e.SuppressKeyPress = true; CancelEdit(); }
			else if(e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; CommitEdit(); }
		}

		private void OnBoxEditLostFocus(object sender, EventArgs e) { CommitEdit(); }
		private void OnValueEditLostFocus(object sender, EventArgs e)
		{
			if(m_maskChanging) return; // Handle-Neuaufbau beim Maskenwechsel, kein Abbruch
			CommitEdit();
		}

		private void OnEditTextChanged(object sender, EventArgs e)
		{
			if(!m_editOn) return;
			if(object.ReferenceEquals(sender, m_editBox) || object.ReferenceEquals(sender, m_valueEdit))
				m_editTouched = true;
		}

		/// <summary>Übernimmt die Eingabe (Enter oder Fokusverlust) und schreibt sie in den Eintrag.</summary>
		private void CommitEdit()
		{
			if(!m_editOn) return;
			m_editOn = false;

			NotesBox box = m_editBox;
			TextBox val = (((box == null) && (m_valueEdit != null) && m_valueEdit.Visible) ? m_valueEdit : null);
			string text = ((box != null) ? box.Text : ((val != null) ? val.Text : null));
			string field = m_editField;
			PwEntry src = m_editEntry;
			bool touched = m_editTouched;

			if(box != null)
			{
				box.KeyDown -= OnNotesEditKeyDown;
				box.LostFocus -= OnBoxEditLostFocus;
				box.ReadOnly = true;
				box.BorderStyle = BorderStyle.None;
				if(!box.Multiline) box.Height = box.PreferredHeight;
			}
			if(val != null) val.Visible = false;
			if(m_editHiddenBox != null) { m_editHiddenBox.Visible = true; m_editHiddenBox = null; }

			m_editBox = null;
			m_editField = null;
			m_editOriginal = null;
			m_editEntry = null;
			m_editTouched = false;
			Invalidate();

			// Leer geöffnet und nichts eingegeben: alten Wert behalten
			if(!touched && string.IsNullOrEmpty(text)) return;
			if((text == null) || string.IsNullOrEmpty(field) || (src == null)) return;
			try
			{
				PwDatabase pd = m_host.Database;
				if((pd == null) || !pd.IsOpen) return;
				PwEntry pe = pd.RootGroup.FindEntry(src.Uuid, true);
				if(pe == null) return;
				if(string.Equals(pe.Strings.ReadSafe(field), text, StringComparison.Ordinal)) return;

				pe.CreateBackup(pd);
				pe.Touch(true, false);
				SetFieldValue(pd, pe, field, text);
				pd.Modified = true;

				m_host.MainWindow.RefreshEntriesList();
				m_host.MainWindow.UpdateUI(false, null, false, null, false, null, true);
				RefreshIfChanged(true);
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Verwirft die Eingabe (Esc).</summary>
		private void CancelEdit()
		{
			if(!m_editOn) return;
			m_editOn = false;
			if(m_editBox != null)
			{
				m_editBox.KeyDown -= OnNotesEditKeyDown;
				m_editBox.LostFocus -= OnBoxEditLostFocus;
				m_editBox.ReadOnly = true;
				m_editBox.BorderStyle = BorderStyle.None;
				if(!m_editBox.Multiline) m_editBox.Height = m_editBox.PreferredHeight;
				if(m_editOriginal != null) m_editBox.Text = m_editOriginal;
			}
			if(m_valueEdit != null) m_valueEdit.Visible = false;
			if(m_editHiddenBox != null) { m_editHiddenBox.Visible = true; m_editHiddenBox = null; }
			m_editBox = null;
			m_editField = null;
			m_editOriginal = null;
			m_editEntry = null;
			m_editTouched = false;
			Invalidate();
		}

		/// <summary>Feld schreiben, Schutzstatus wie in KeePass (Standardfelder) bzw. wie bisher (eigene Felder).</summary>
		private static void SetFieldValue(PwDatabase pd, PwEntry pe, string field, string text)
		{
			bool prot;
			if(string.Equals(field, PwDefs.TitleField, StringComparison.Ordinal)) prot = pd.MemoryProtection.ProtectTitle;
			else if(string.Equals(field, PwDefs.UserNameField, StringComparison.Ordinal)) prot = pd.MemoryProtection.ProtectUserName;
			else if(string.Equals(field, PwDefs.PasswordField, StringComparison.Ordinal)) prot = pd.MemoryProtection.ProtectPassword;
			else if(string.Equals(field, PwDefs.UrlField, StringComparison.Ordinal)) prot = pd.MemoryProtection.ProtectUrl;
			else if(string.Equals(field, PwDefs.NotesField, StringComparison.Ordinal)) prot = pd.MemoryProtection.ProtectNotes;
			else
			{
				ProtectedString old = pe.Strings.Get(field);
				prot = ((old != null) && old.IsProtected);
			}
			pe.Strings.Set(field, new ProtectedString(prot, text));
		}

		/// <summary>Eigenes Feld über den „+“-Knopf in der Karte „Weitere Felder“ anlegen.</summary>
		private void AddField()
		{
			if(m_entry == null) return;
			CommitEdit();
			try
			{
				PwDatabase pd = m_host.Database;
				if((pd == null) || !pd.IsOpen) return;
				PwEntry pe = pd.RootGroup.FindEntry(m_entry.Uuid, true);
				if(pe == null) return;
				using(AddFieldForm dlg = new AddFieldForm(m_p,
					delegate(string name) { return CheckNewFieldName(pe, name); }))
				{
					Form owner = this.FindForm();
					DialogResult r = ((owner != null) ? dlg.ShowDialog(owner) : dlg.ShowDialog());
					if(r != DialogResult.OK) return;

					string name = dlg.FieldName;
					string value = dlg.FieldValue;
					pe.CreateBackup(pd);
					pe.Touch(true, false);
					pe.Strings.Set(name, new ProtectedString(dlg.ProtectField, value));
					pd.Modified = true;

					m_host.MainWindow.RefreshEntriesList();
					m_host.MainWindow.UpdateUI(false, null, false, null, false, null, true);
					RefreshIfChanged(true);
				}
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Dateien als Anhänge an den Eintrag hängen (wie im Bearbeitungsdialog von KeePass).</summary>
		private void AddAttachments()
		{
			if(m_entry == null) return;
			CommitEdit();
			try
			{
				PwDatabase pd = m_host.Database;
				if((pd == null) || !pd.IsOpen) return;
				PwEntry pe = pd.RootGroup.FindEntry(m_entry.Uuid, true);
				if(pe == null) return;

				string[] files;
				using(OpenFileDialog dlg = new OpenFileDialog())
				{
					dlg.Title = L.T("Anhang hinzufügen");
					dlg.Filter = L.T("Alle Dateien (*.*)|*.*");
					dlg.Multiselect = true;
					Form owner = this.FindForm();
					DialogResult r = ((owner != null) ? dlg.ShowDialog(owner) : dlg.ShowDialog());
					if(r != DialogResult.OK) return;
					files = dlg.FileNames;
				}

				// Erst alles einlesen: Schlägt eine Datei fehl, bleibt der Eintrag unverändert
				List<string> names = new List<string>();
				List<byte[]> datas = new List<byte[]>();
				foreach(string file in files)
				{
					names.Add(Path.GetFileName(file));
					datas.Add(File.ReadAllBytes(file));
				}
				if(datas.Count == 0) return;

				pe.CreateBackup(pd);
				pe.Touch(true, false);
				for(int i = 0; i < datas.Count; ++i)
				{
					string name = UniqueAttachmentName(pe, names[i]);
					pe.Binaries.Set(name, new ProtectedBinary(false, datas[i]));
				}
				pd.Modified = true;

				m_host.MainWindow.RefreshEntriesList();
				m_host.MainWindow.UpdateUI(false, null, false, null, false, null, true);
				RefreshIfChanged(true);
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				MessageBox.Show(this.FindForm(), L.T("Der Anhang konnte nicht hinzugefügt werden. Bitte prüfen, ob die Datei lesbar ist."),
					"Fluent Theme", MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}

		/// <summary>Freien Anhangsnamen finden (vorhandene Namen bleiben unverändert).</summary>
		private static string UniqueAttachmentName(PwEntry pe, string name)
		{
			if(string.IsNullOrEmpty(name)) name = "Anhang";
			string candidate = name;
			int n = 1;
			while(HasBinary(pe, candidate))
			{
				++n;
				candidate = Path.GetFileNameWithoutExtension(name) + " (" + n.ToString(CultureInfo.InvariantCulture) + ")" +
					Path.GetExtension(name);
			}
			return candidate;
		}

		private static bool HasBinary(PwEntry pe, string name)
		{
			foreach(KeyValuePair<string, ProtectedBinary> kvp in pe.Binaries)
			{
				if(string.Equals(kvp.Key, name, StringComparison.OrdinalIgnoreCase)) return true;
			}
			return false;
		}

		/// <summary>Prüft einen neuen Feldnamen; Rückgabe null = in Ordnung, sonst Meldung.</summary>
		private static string CheckNewFieldName(PwEntry pe, string name)
		{
			if(string.IsNullOrEmpty(name)) return L.T("Ein Feldname wird benötigt.");
			if(PwDefs.IsStandardField(name) ||
				name.Equals(PwDefs.TitleField, StringComparison.OrdinalIgnoreCase) ||
				name.Equals(PwDefs.UserNameField, StringComparison.OrdinalIgnoreCase) ||
				name.Equals(PwDefs.PasswordField, StringComparison.OrdinalIgnoreCase) ||
				name.Equals(PwDefs.UrlField, StringComparison.OrdinalIgnoreCase) ||
				name.Equals(PwDefs.NotesField, StringComparison.OrdinalIgnoreCase))
				return L.T("Standardfelder können nicht als eigenes Feld angelegt werden.");
			foreach(KeyValuePair<string, ProtectedString> kvp in pe.Strings)
			{
				if(string.Equals(kvp.Key, name, StringComparison.OrdinalIgnoreCase))
					return L.T("Dieser Feldname ist bereits vorhanden.");
			}
			return null;
		}

		private void OnTagClick(string tag)
		{
			EventHandler<TagEventArgs> h = TagClicked;
			if(h != null) h(this, new TagEventArgs(tag));
		}

		private void CopyTotp()
		{
			if((m_totp == null) || (m_entry == null)) return;
			int left;
			string code = m_totp.Generate(DateTime.UtcNow, out left);
			m_copyRes = KpCompat.Copy(m_host, new ProtectedString(true, code), m_entry);
		}

		private void ToggleNotes()
		{
			m_notesExpanded = !m_notesExpanded;
			Invalidate();
		}

		/// <summary>Setzt das markierbare Notizenfeld an die gezeichnete Stelle. false = nicht möglich,
		/// dann wird der Text wie bisher gezeichnet.</summary>
		private bool PlaceNotesBox(Rectangle rn, string notes)
		{
			try
			{
				EnsureNotesBox();
				// Gerade bearbeitete Notizen nicht überschreiben
				if(object.ReferenceEquals(m_notesBox, m_editBox)) { m_notesPlaced = true; return true; }
				// Zeilenumbrüche wie im Eingabefeld (CRLF), sonst zeigt das Feld sie nicht an
				string t = notes.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
				if(m_notesBox.Text != t)
				{
					m_notesBox.Text = t;
					m_notesBox.Select(0, 0);
				}
				if(m_notesBox.Bounds != rn)
				{
					bool hChanged = (m_notesBox.Height != rn.Height);
					m_notesBox.Bounds = rn;
					// Auf-/Zuklappen: wieder ab der ersten Zeile anzeigen
					if(hChanged && (m_notesBox.SelectionLength == 0)) { m_notesBox.Select(0, 0); m_notesBox.ScrollToCaret(); }
				}
				if(!m_notesBox.Visible) m_notesBox.Visible = true;
				m_notesPlaced = true;
				return true;
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				return false;
			}
		}

		/// <summary>Mehrzeiliges, markierbares Textfeld für die Notizen einmalig anlegen.</summary>
		private void EnsureNotesBox()
		{
			if(m_notesBox != null) return;
			m_notesBox = new NotesBox(true);
			m_notesBox.CopyHandler = CopySelection;
			m_notesBox.EditRequest = delegate { BeginNotesEdit(); };
			m_notesBox.TextChanged += OnEditTextChanged;
			m_notesBox.EditCancel = CancelEdit;
			m_notesBox.EditCommit = CommitEdit;
			StyleNotesBox();
			this.Controls.Add(m_notesBox);
		}

		/// <summary>Spart im Notizenfeld die Fläche der Rückmeldung „Kopiert“ aus (Rectangle.Empty = nichts).</summary>
		private void SetNotesHole(Rectangle hole)
		{
			try
			{
				if(m_notesBox == null) return;
				if((hole == m_notesHole) && (m_notesBox.Bounds == m_notesHoleBounds)) return;
				m_notesHole = hole;
				m_notesHoleBounds = m_notesBox.Bounds;
				Region old = m_notesBox.Region;
				if(hole.IsEmpty) m_notesBox.Region = null;
				else
				{
					Region rg = new Region(new Rectangle(Point.Empty, m_notesBox.Size));
					hole.Offset(-m_notesBox.Left, -m_notesBox.Top);
					rg.Exclude(hole);
					m_notesBox.Region = rg;
				}
				if(old != null) old.Dispose();
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Setzt ein einzeiliges, markierbares Textfeld über den Wert einer Zeile. false = nicht
		/// möglich, dann wird der Wert wie bisher gezeichnet.</summary>
		private bool PlaceFieldBox(Graphics g, Rectangle rv, string text, Font font, Color color, string tip)
		{
			return PlaceFieldBox(g, rv, text, font, color, tip, m_p.Card, null);
		}

		private bool PlaceFieldBox(Graphics g, Rectangle rv, string text, Font font, Color color, string tip, string field)
		{
			return PlaceFieldBox(g, rv, text, font, color, tip, m_p.Card, field);
		}

		private bool PlaceFieldBox(Graphics g, Rectangle rv, string text, Font font, Color color, string tip, Color back)
		{
			return PlaceFieldBox(g, rv, text, font, color, tip, back, null);
		}

		private bool PlaceFieldBox(Graphics g, Rectangle rv, string text, Font font, Color color, string tip, Color back, string field)
		{
			try
			{
				// TextRenderer rückt Text um diesen Zuschlag ein; das Textfeld hat keinen Rand
				int pad = (int)Math.Ceiling(font.Height / 6f);
				int tw = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix |
					TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
				int avail = rv.Width - pad;
				if(avail < D(12)) return false;
				// Nur so breit wie der Text: rechts daneben bleibt Platz für die Rückmeldung „Kopiert“
				int w = Math.Min(avail, tw + D(2));

				NotesBox b;
				if(m_fieldUsed < m_fieldBoxes.Count) b = m_fieldBoxes[m_fieldUsed];
				else
				{
					b = new NotesBox(false);
					b.CopyHandler = CopySelection;
					b.EditRequest = delegate { BeginBoxEdit(b); };
					b.TextChanged += OnEditTextChanged;
					b.EditCancel = CancelEdit;
					b.EditCommit = CommitEdit;
					m_fieldBoxes.Add(b);
					this.Controls.Add(b);
				}
				b.Field = field;
				// Gerade bearbeitetes Feld nicht überschreiben (Text und Sichtbarkeit bleiben, wie sie sind)
				if(object.ReferenceEquals(b, m_editBox) || object.ReferenceEquals(b, m_editHiddenBox))
				{
					++m_fieldUsed;
					return true;
				}
				if(!object.ReferenceEquals(b.Font, font)) { b.Font = font; b.SetNoMargins(); }
				if(b.BackColor != back) b.BackColor = back;
				if(b.ForeColor != color) b.ForeColor = color;
				if(b.Text != text)
				{
					b.Text = text;
					b.Select(0, 0);
				}
				int h = b.PreferredHeight;
				Rectangle rb = new Rectangle(rv.Left + pad, rv.Top + (rv.Height - h) / 2, w, h);
				if(b.Bounds != rb) b.Bounds = rb;
				// Abgeschnittener Wert: ganzer Text als Tooltip
				string want = (((tw + D(2)) > avail) ? (tip ?? string.Empty) : string.Empty);
				if(m_tip.GetToolTip(b) != want) m_tip.SetToolTip(b, want);
				if(!b.Visible) b.Visible = true;
				++m_fieldUsed;
				return true;
			}
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				return false;
			}
		}

		private void StyleNotesBox()
		{
			m_notesBox.Font = m_fBase;
			m_notesBox.BackColor = m_p.Card;
			m_notesBox.ForeColor = m_p.Text;
			m_notesBox.SetNoMargins();
		}

		/// <summary>Schreibgeschütztes, randloses Textfeld für die Notizen (mehrzeilig) und für einzelne
		/// Werte (einzeilig): Text mit der Maus markieren und mit Strg+C oder dem Kontextmenü kopieren.</summary>
		private sealed class NotesBox : TextBox
		{
			private const int EM_SETMARGINS = 0xD3, EC_LEFTMARGIN = 1, EC_RIGHTMARGIN = 2;

			[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
			private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

			private const int WM_COPY = 0x0301;
			private const int WM_LBUTTONDBLCLK = 0x0203;

			/// <summary>Übernimmt das Kopieren der Markierung (über KeePass, mit Löschfrist).</summary>
			public Func<string, bool> CopyHandler;

			/// <summary>Doppelklick auf den Wert: Bearbeitung beginnen (null = nicht bearbeitbar).
			/// Das TextBox-Steuerelement löst kein DoubleClick-Ereignis aus, daher hier direkt.</summary>
			public Action EditRequest;

			/// <summary>Feldname, zu dem der Wert gehört (null = nicht bearbeitbar).</summary>
			public string Field;

			/// <summary>Während des Bearbeitens: Abbrechen (Esc) und Übernehmen (Enter/Strg+Enter).</summary>
			public Action EditCancel;
			public Action EditCommit;

			/// <summary>Markierten Text kopieren – nie direkt über Windows, sondern über KeePass, damit
			/// die Zwischenablage wie bei den Kopieren-Knöpfen nach der Frist geleert wird.</summary>
			private void CopySelected()
			{
				if(this.SelectionLength <= 0) return;
				Func<string, bool> h = this.CopyHandler;
				if(h != null) h(this.SelectedText);
			}

			protected override void WndProc(ref Message m)
			{
				// Auch „Kopieren“ aus dem Kontextmenü des Textfelds kommt hier an
				if(m.Msg == WM_COPY)
				{
					CopySelected();
					return;
				}
				// Doppelklick beginnt die Bearbeitung. Das Ereignis DoubleClick wird vom
				// TextBox-Steuerelement nicht ausgelöst (es verarbeitet den Doppelklick selbst
				// als Wortauswahl), deshalb hier abfangen und nicht weiterreichen.
				if(m.Msg == WM_LBUTTONDBLCLK)
				{
					Action h = this.EditRequest;
					if(h != null) { h(); return; }
				}
				base.WndProc(ref m);
			}

			public NotesBox(bool multiline)
			{
				this.ReadOnly = true;
				this.Multiline = multiline;
				this.WordWrap = multiline;
				this.ScrollBars = ScrollBars.None;
				this.BorderStyle = BorderStyle.None;
				this.TabStop = false;
				this.Cursor = Cursors.IBeam;
				this.HideSelection = true;
				this.Visible = false;
			}

			public void SetNoMargins()
			{
				if(this.IsHandleCreated)
					SendMessage(this.Handle, EM_SETMARGINS, new IntPtr(EC_LEFTMARGIN | EC_RIGHTMARGIN), IntPtr.Zero);
			}

			protected override void OnHandleCreated(EventArgs e)
			{
				base.OnHandleCreated(e);
				SetNoMargins();
			}

			protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
			{
				// Esc nie an die Hauptform weitergeben: die blendet das KeePass-Fenster sonst
				// aus, wenn nur ein (schreibgeschütztes) Wertfeld den Fokus hat.
				if(keyData == Keys.Escape)
				{
					if(!this.ReadOnly)
					{
						Action c = this.EditCancel;
						if(c != null) c();
					}
					return true;
				}
				// Während des Bearbeitens: Enter hier abfangen. Sonst greift die Hauptform von
				// KeePass und das KeyDown-Ereignis des Felds kommt nie an.
				if(!this.ReadOnly)
				{
					if(keyData == (Keys.Control | Keys.Enter))
					{
						Action c = this.EditCommit;
						if(c != null) { c(); return true; }
					}
					if((keyData == Keys.Enter) && !this.Multiline)
					{
						Action c = this.EditCommit;
						if(c != null) { c(); return true; }
					}
				}
				// Strg+C/Strg+A hier selbst behandeln – sonst greifen die Tastenkürzel von KeePass
				// (z. B. Passwort kopieren) und nicht die Markierung
				if((keyData == (Keys.Control | Keys.C)) || (keyData == (Keys.Control | Keys.Insert)))
				{
					CopySelected();
					return true;
				}
				if(keyData == (Keys.Control | Keys.A))
				{
					SelectAll();
					return true;
				}
				return base.ProcessCmdKey(ref msg, keyData);
			}
		}

		/// <summary>Eingabefeld für Passwort/URL: Esc/Enter abfangen, bevor die KeePass-Hauptform
		/// sie verarbeitet (sonst kommt KeyDown nie an).</summary>
		private sealed class ValueBox : TextBox
		{
			public Action EditCancel;
			public Action EditCommit;
			public bool SelectAllOnNextFocus;

			protected override void OnGotFocus(EventArgs e)
			{
				base.OnGotFocus(e);
				// Beim Öffnen des Editors den alten Wert vollständig markieren. Das passiert erst
				// hier, weil Windows die Auswahl beim Fokussieren sonst auf den Anfang setzt.
				if(this.SelectAllOnNextFocus)
				{
					this.SelectAllOnNextFocus = false;
					this.SelectAll();
				}
			}

			protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
			{
				if(keyData == Keys.Escape)
				{
					Action c = this.EditCancel;
					if(c != null) { c(); return true; }
				}
				if(keyData == Keys.Enter)
				{
					Action c = this.EditCommit;
					if(c != null) { c(); return true; }
				}
				return base.ProcessCmdKey(ref msg, keyData);
			}
		}

		/// <summary>Kleines Fenster zum Anlegen eines eigenen Felds (Name und Wert).</summary>
		private sealed class AddFieldForm : Form
		{
			private readonly Func<string, string> m_validate;
			private readonly TextBox m_name;
			private readonly TextBox m_value;
			private readonly CheckBox m_prot;
			private readonly Label m_err;
			private readonly float k;

			public string FieldName { get { return m_name.Text.Trim(); } }
			public string FieldValue { get { return m_value.Text; } }
			public bool ProtectField { get { return m_prot.Checked; } }

			public AddFieldForm(Palette p, Func<string, string> validate)
			{
				m_validate = validate;
				this.Text = L.T("Feld hinzufügen");
				this.Name = "FluentThemeAddField";
				this.FormBorderStyle = FormBorderStyle.FixedDialog;
				this.StartPosition = FormStartPosition.CenterParent;
				this.ShowInTaskbar = false;
				this.MaximizeBox = false;
				this.MinimizeBox = false;
				this.AutoScaleMode = AutoScaleMode.None;
				this.BackColor = p.Bg;
				this.ForeColor = p.Text;
				this.Font = new Font("Segoe UI", 9.5f);
				try
				{
					Icon ico = AppIcon.GetIcon(AppIcon.SmallSize);
					if(ico != null) this.Icon = ico;
				}
				catch(Exception) { }
				using(Graphics g = CreateGraphics()) { k = g.DpiX / 96f; }

				int pad = S(20);
				int width = S(460);
				int lw = S(86);
				int tx = pad + lw;
				int tw = width - tx - pad;

				Label ln = MakeLabel(L.T("Name"), p.Sub);
				ln.Bounds = new Rectangle(pad, pad + S(3), lw - S(8), S(22));
				this.Controls.Add(ln);
				m_name = MakeBox(p, tx, pad, tw);
				this.Controls.Add(m_name);

				Label lv = MakeLabel(L.T("Wert"), p.Sub);
				lv.Bounds = new Rectangle(pad, pad + S(39), lw - S(8), S(22));
				this.Controls.Add(lv);
				m_value = MakeBox(p, tx, pad + S(36), tw);
				this.Controls.Add(m_value);

				m_prot = new CheckBox();
				m_prot.Text = L.T("Wert verbergen (geschützt)");
				m_prot.UseMnemonic = false;
				m_prot.AutoSize = false;
				m_prot.ForeColor = p.Text;
				m_prot.BackColor = p.Bg;
				m_prot.Bounds = new Rectangle(pad, pad + S(72), width - 2 * pad, S(24));
				this.Controls.Add(m_prot);

				m_err = MakeLabel(string.Empty, p.Weak);
				m_err.Bounds = new Rectangle(pad, pad + S(104), width - 2 * pad, S(36));
				m_err.Visible = false;
				this.Controls.Add(m_err);

				AboutDialog.InfoButton cancel = new AboutDialog.InfoButton(L.T("Abbrechen"), null, false, p, k);
				cancel.DialogResult = DialogResult.Cancel;
				this.Controls.Add(cancel);
				AboutDialog.InfoButton add = new AboutDialog.InfoButton(L.T("Hinzufügen"), null, true, p, k);
				this.Controls.Add(add);
				int by = pad + S(146);
				add.Location = new Point(width - pad - add.Width, by);
				cancel.Location = new Point(add.Left - S(8) - cancel.Width, by);
				int bottom = by + Math.Max(add.Height, cancel.Height) + pad;
				this.ClientSize = new Size(width, bottom);
				this.AcceptButton = add;
				this.CancelButton = cancel;
				add.Click += delegate
				{
					string name = this.FieldName;
					string err = ((name.Length == 0) ? L.T("Ein Feldname wird benötigt.") :
						((m_validate != null) ? m_validate(name) : null));
					if(!string.IsNullOrEmpty(err))
					{
						m_err.Text = err;
						m_err.Visible = true;
						return;
					}
					this.DialogResult = DialogResult.OK;
					this.Close();
				};
				this.Shown += delegate { m_name.Focus(); };
			}

			private int S(float v)
			{
				return (int)Math.Round(v * k);
			}

			private static Label MakeLabel(string text, Color c)
			{
				Label l = new Label();
				l.Text = text;
				l.AutoSize = false;
				l.UseMnemonic = false;
				l.ForeColor = c;
				l.BackColor = Color.Transparent;
				l.TextAlign = ContentAlignment.MiddleLeft;
				return l;
			}

			private TextBox MakeBox(Palette p, int x, int y, int w)
			{
				TextBox b = new TextBox();
				b.BorderStyle = BorderStyle.FixedSingle;
				b.BackColor = p.Card;
				b.ForeColor = p.Text;
				b.Font = this.Font;
				int h = Math.Max(S(26), b.PreferredHeight);
				b.Bounds = new Rectangle(x, y, w, h);
				return b;
			}
		}

		private void CopyField(PwEntry pe, string key)
		{
			if(pe == null) return;
			ProtectedString ps = pe.Strings.Get(key);
			if(ps == null) return;
			m_copyRes = KpCompat.Copy(m_host, ps, pe);
		}

		/// <summary>Markierten Text aus Notizen oder einem Feld über KeePass kopieren.</summary>
		private bool CopySelection(string text)
		{
			if(string.IsNullOrEmpty(text) || (m_entry == null)) return false;
			CopyResult res = KpCompat.Copy(m_host, new ProtectedString(true, text), m_entry);
			if(res != CopyResult.Ok) ShowCopyError(res);
			return (res == CopyResult.Ok);
		}

		/// <summary>Meldung nach fehlgeschlagenem Kopieren – sagt nur dann „liegt nicht in der
		/// Zwischenablage“, wenn das nachgeprüft ist.</summary>
		private void ShowCopyError(CopyResult res)
		{
			if(res == CopyResult.FailedMayRemain)
				ShowWarning(L.T("Das Kopieren ist fehlgeschlagen, und die Zwischenablage ließ sich nicht leeren. Der Wert kann noch in der Zwischenablage liegen – bitte dort etwas anderes kopieren."));
			else
				ShowWarning(L.T("Das Kopieren ist fehlgeschlagen. Der Wert liegt nicht in der Zwischenablage."));
		}

		/// <summary>Zeigt die Ansicht gerade einen Eintrag?</summary>
		public bool HasEntry
		{
			get { return (m_entry != null); }
		}

		/// <summary>Beim Schließen oder Sperren der Datenbank: Eintrag, Texte, Hinweise und Klickflächen
		/// sofort verwerfen, damit nichts vom zuletzt gezeigten Eintrag in der Ansicht zurückbleibt.</summary>
		public void ClearEntry()
		{
			m_entry = null;
			m_entryMod = DateTime.MinValue;
			m_selCount = 0;
			m_totp = null;
			m_totpBad = false;
			m_bits = -1;
			m_reveal = false;
			m_notesExpanded = false;
			m_copiedRect = Rectangle.Empty;
			m_hotRect = Rectangle.Empty;
			m_hits.Clear();
			if(m_notesBox != null)
			{
				m_notesBox.Text = string.Empty;
				m_notesBox.Visible = false;
			}
			foreach(NotesBox fb in m_fieldBoxes)
			{
				fb.Text = string.Empty;
				fb.Visible = false;
				m_tip.SetToolTip(fb, null);
			}
			m_tipText = string.Empty;
			m_tip.SetToolTip(this, null);
			UpdateTimer();
			Invalidate();
		}

		private void OpenEntryUrl(PwEntry pe)
		{
			if(!KpCompat.OpenEntryUrl(m_host, pe)) ShowWarning(L.T("Die Adresse konnte nicht geöffnet werden."));
		}

		private void OpenFieldUrl(string url, PwEntry pe)
		{
			if(!KpCompat.OpenUrl(m_host, url, pe)) ShowWarning(L.T("Die Adresse konnte nicht geöffnet werden."));
		}

		private void ShowWarning(string text)
		{
			MessageBox.Show(this.FindForm(), text, "Fluent Theme", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}

		private void SetContentHeight(int h)
		{
			h = Math.Max(0, h);
			Size s = new Size(0, h);
			if(this.AutoScrollMinSize != s) this.AutoScrollMinSize = s;
			if(h == m_contentH) return;
			m_contentH = h;
			EventHandler eh = ContentHeightChanged;
			if((eh != null) && this.IsHandleCreated)
				BeginInvoke(new MethodInvoker(delegate
				{
					try { eh(this, EventArgs.Empty); }
					catch(Exception ex) { FluentThemeExt.Report(ex); }
				}));
		}

		private void AddHit(Rectangle r, Action click, string tip)
		{
			AddHit(r, click, tip, false);
		}

		private void AddHit(Rectangle r, Action click, string tip, bool isCopy)
		{
			Hit h = new Hit();
			h.Rect = r;
			h.Click = click;
			h.Tip = tip;
			h.IsCopy = isCopy;
			m_hits.Add(h);
		}

		/// <summary>Bereich, der per Doppelklick bearbeitet wird (zusätzlich zum Einzelklick).</summary>
		private void AddEditHit(Rectangle r, Action dbl)
		{
			Hit h = new Hit();
			h.Rect = r;
			h.DoubleClick = dbl;
			m_hits.Add(h);
		}

		private int ButtonSize
		{
			get { return Math.Max(D(28), m_fBase.Height + D(8)); }
		}

		/// <summary>Symbol-Knopf (Kopieren, Anzeigen, Öffnen …) inkl. Hover und „Kopiert“-Häkchen.</summary>
		private void DrawIconButton(Graphics g, Rectangle rb, Btn b)
		{
			bool copied = ((b.Glyph == Glyph.Copy) && (rb == m_copiedRect));
			bool hot = (rb == m_hotRect);
			Color bg = m_p.Card;
			if(copied)
			{
				bg = Palette.Blend(m_p.Card, m_p.Good, m_p.Dark ? 0.25 : 0.14);
				Gfx.Fill(g, rb, D(6), bg);
				Gfx.Stroke(g, rb, D(6), Palette.Blend(m_p.Card, m_p.Good, 0.45));
			}
			else if(hot)
			{
				bg = m_p.BtnBg;
				Gfx.Fill(g, rb, D(6), bg);
				Gfx.Stroke(g, rb, D(6), m_p.Border);
			}
			DrawGlyph(g, copied ? Glyph.Check : b.Glyph, rb, copied ? m_p.Good : m_p.Text, bg);
			AddHit(rb, b.Click, b.Tip, b.Glyph == Glyph.Copy);
			// Auge-Knöpfe dürfen auch während des Bearbeitens geklickt werden
			if((b.Glyph == Glyph.Eye) || (b.Glyph == Glyph.EyeOff))
				m_hits[m_hits.Count - 1].IsReveal = true;
		}

		/// <summary>„Kopiert ✓ · wird nach x s geleert“ links neben dem gedrückten Kopieren-Knopf.</summary>
		private Rectangle DrawCopiedLabel(Graphics g, Rectangle rb, int minX)
		{
			// Lange Fassung, wenn Platz ist, sonst kürzer – nie über den Wert schreiben oder abschneiden
			List<string> variants = new List<string>();
			if(m_clearSeconds > 0)
			{
				variants.Add(L.F("Kopiert · Zwischenablage wird nach {0} s geleert", m_clearSeconds));
				variants.Add(L.F("Kopiert · wird nach {0} s geleert", m_clearSeconds));
			}
			variants.Add(L.T("Kopiert"));

			int avail = rb.Left - D(6) - minX;
			string txt = null;
			int tw = 0;
			foreach(string v in variants)
			{
				tw = TextWidth(g, v, m_fLabel) + D(16);
				if(tw <= avail) { txt = v; break; }
			}
			if(txt == null) return Rectangle.Empty; // nicht einmal „Kopiert“ passt – der Haken am Knopf genügt

			int h = m_fLabel.Height + D(8);
			Rectangle r = new Rectangle(rb.Left - D(6) - tw, rb.Top + (rb.Height - h) / 2, tw, h);
			Color bg = Palette.Blend(m_p.Card, m_p.Good, m_p.Dark ? 0.25 : 0.14);
			Gfx.Fill(g, r, h / 2, bg);
			TextRenderer.DrawText(g, txt, m_fLabel, r, m_p.Dark ? m_p.Good : Palette.Blend(m_p.Good, Color.Black, 0.15),
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
				TextFormatFlags.NoPrefix);
			return r;
		}

		private Hit HitAt(Point pt)
		{
			foreach(Hit h in m_hits)
			{
				if((h.Click != null) && h.Rect.Contains(pt)) return h;
			}
			foreach(Hit h in m_hits)
			{
				if(h.Rect.Contains(pt)) return h;
			}
			return null;
		}

		private Hit EditHitAt(Point pt)
		{
			foreach(Hit h in m_hits)
			{
				if((h.DoubleClick != null) && h.Rect.Contains(pt)) return h;
			}
			return null;
		}

		private static int TextWidth(Graphics g, string text, Font f)
		{
			if(string.IsNullOrEmpty(text)) return 0;
			return TextRenderer.MeasureText(g, text, f, Size.Empty, TextFormatFlags.NoPrefix |
				TextFormatFlags.SingleLine).Width;
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			ThemeScrollBars();
		}

		// Die Bildlaufleiste der Detailansicht (erscheint bei kleinem Fenster) ist eine native
		// Leiste und bliebe im Dunkelmodus hell (Issue #10)
		private void ThemeScrollBars()
		{
			if(m_p == null) return;
			NativeMethods.ThemeControl(this, m_p.Dark, "DarkMode_Explorer", "Explorer");
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			if((m_p == null) || (m_fBase == null))
			{
				base.OnPaint(e);
				return;
			}

			Graphics g = e.Graphics;
			g.Clear(m_p.Bg);
			m_hits.Clear();
			m_valueRects.Clear();
			m_notesPlaced = false;
			m_fieldUsed = 0;
			try { PaintContent(g); }
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				TextRenderer.DrawText(g, L.T("Detailansicht konnte nicht gezeichnet werden " +
					"(Extras › Fluent-Design › Fehlerbericht kopieren)."), m_fBase,
					this.ClientRectangle, m_p.Sub, TextFormatFlags.HorizontalCenter |
					TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
			}
			// Wertflächen in Inhaltskoordinaten umrechnen (ohne Bildlauf): der Bildlauf kann sich
			// nach dem Zeichnen durch den Fokus des Editors noch ändern.
			if(m_valueRects.Count > 0)
			{
				Point sp = this.AutoScrollPosition;
				if((sp.X != 0) || (sp.Y != 0))
				{
					List<string> keys = new List<string>(m_valueRects.Keys);
					foreach(string k in keys)
					{
						Rectangle r = m_valueRects[k];
						r.Offset(-sp.X, -sp.Y);
						m_valueRects[k] = r;
					}
				}
			}
			// Nicht mehr gebrauchte Textfelder ausblenden und leeren (kein alter Inhalt im Hintergrund)
			if(!m_notesPlaced && (m_notesBox != null) && m_notesBox.Visible)
			{
				m_notesBox.Visible = false;
				m_notesBox.Text = string.Empty;
			}
			for(int i = m_fieldUsed; i < m_fieldBoxes.Count; ++i)
			{
				if(m_fieldBoxes[i] == m_editBox) continue;
				if(m_fieldBoxes[i].Visible)
				{
					m_fieldBoxes[i].Visible = false;
					m_fieldBoxes[i].Text = string.Empty;
				}
			}
		}

		private void PaintContent(Graphics g)
		{
			int pad = D(6);
			int x0 = pad;
			int w = this.ClientSize.Width - 2 * pad;
			int y = D(10) + this.AutoScrollPosition.Y;

			if(m_entry == null)
			{
				string msg = ((m_selCount > 1) ? L.F("{0} Einträge ausgewählt", m_selCount) :
					L.T("Kein Eintrag ausgewählt"));
				TextRenderer.DrawText(g, msg, m_fBase, this.ClientRectangle, m_p.Sub,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
				SetContentHeight(0);
				return;
			}
			if(w < D(160)) return;

			PwEntry pe = m_entry;

			// Kopfzeile: Symbol, Titel, Gruppenpfad, Tags
			int titleH = m_fTitle.Height + D(2);
			int pathH = m_fLabel.Height + D(2);
			int tile = Math.Max(D(40), titleH + pathH);
			Rectangle rTile = new Rectangle(x0, y, tile, tile);
			m_shotHead = rTile;
			Gfx.Fill(g, rTile, D(8), m_p.Card);
			Gfx.Stroke(g, rTile, D(8), m_p.Border);
			DrawEntryIcon(g, rTile);

			int tx = rTile.Right + D(12);
			int cx = x0 + w;
			int minX = tx + D(160);
			int chipH = m_fLabel.Height + D(10);
			List<string> tags = new List<string>();
			foreach(string t in pe.Tags) tags.Add(t);
			for(int i = tags.Count - 1; i >= 0; --i)
			{
				int cw = TextWidth(g, tags[i], m_fLabel) + D(14);
				if(cx - cw < minX) break;
				Rectangle rc = new Rectangle(cx - cw, y + (tile - chipH) / 2, cw, chipH);
				bool hotChip = (rc == m_hotRect);
				Gfx.Fill(g, rc, chipH / 2, hotChip ? Palette.Blend(m_p.BadgeBg, m_p.Accent, 0.15) : m_p.BadgeBg);
				Gfx.Stroke(g, rc, chipH / 2, hotChip ? m_p.Pill : m_p.BadgeBorder);
				TextRenderer.DrawText(g, tags[i], m_fLabel, rc, m_p.BadgeText, TextFormatFlags.HorizontalCenter |
					TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
				string tag = tags[i];
				AddHit(rc, delegate { OnTagClick(tag); }, L.F("Alle Einträge mit dem Tag „{0}“ anzeigen", tag));
				cx = rc.Left - D(6);
			}

			int titleW = Math.Max(D(40), cx - tx - D(8));
			int ty = y + (tile - titleH - pathH) / 2;
			string title = pe.Strings.ReadSafe(PwDefs.TitleField);
			Rectangle rTitle = new Rectangle(tx, ty, titleW, titleH);
			m_valueRects[PwDefs.TitleField] = rTitle;
			// Titel markierbar (Strg+C oder Rechtsklick), wie Benutzername und Notizen
			if(title.Length == 0)
			{
				TextRenderer.DrawText(g, L.T("(ohne Titel)"), m_fTitle, rTitle, m_p.Sub, TfLine);
				AddEditHit(rTitle, delegate { BeginValueEdit(PwDefs.TitleField, rTitle); });
			}
			else if(!PlaceFieldBox(g, rTitle, title, m_fTitle, m_p.Text, title, m_p.Bg, PwDefs.TitleField))
			{
				TextRenderer.DrawText(g, title, m_fTitle, rTitle, m_p.Text, TfLine);
				AddEditHit(rTitle, delegate { BeginValueEdit(PwDefs.TitleField, rTitle); });
			}
			TextRenderer.DrawText(g, GroupPath(pe), m_fLabel, new Rectangle(tx, ty + titleH, titleW, pathH),
				m_p.Sub, TfLine);
			y += tile + D(12);

			// Karten
			int gap = D(12);
			int minW = D(300);
			int cols = Math.Max(1, Math.Min(3, (w + gap) / (minW + gap)));
			int cardW = (w - (cols - 1) * gap) / cols;
			m_splitters[0] = Rectangle.Empty;
			m_splitters[1] = Rectangle.Empty;

			if(cols == 3)
			{
				// Eine Reihe: Breiten nach den gespeicherten Anteilen, dazwischen ziehbare Lücken
				int avail = w - 2 * gap;
				int[] cw = ColumnWidths(avail);
				int[] hs = new int[3];
				for(int i = 0; i < 3; ++i) hs[i] = DrawCard(g, i, new Rectangle(0, 0, cw[i], 0), false);
				int rowH = Math.Max(hs[0], Math.Max(hs[1], hs[2]));
				int x = x0;
				for(int k = 0; k < 3; ++k)
				{
					DrawCard(g, k, new Rectangle(x, y, cw[k], rowH), true);
					if(k == 0) m_shotCard = new Rectangle(x, y, cw[k], rowH);
					x += cw[k];
					if(k < 2)
					{
						m_splitters[k] = new Rectangle(x, y, gap, rowH);
						if((m_splitHot == k) || (m_splitDrag == k))
						{
							// Griff als Hinweis: schmaler, abgerundeter Balken mitten in der Lücke
							int gh = Math.Min(D(40), rowH - D(16));
							Color gc = ((m_splitDrag == k) ? m_p.Pill : Palette.Blend(m_p.Sub, m_p.Bg, 0.35));
							Gfx.Fill(g, new Rectangle(x + gap / 2 - D(2), y + (rowH - gh) / 2, D(4), gh), D(2), gc);
						}
						x += gap;
					}
				}
				m_splitAvail = avail;
				m_splitLeft = x0;
				y += rowH + gap;
			}
			else
			{
				int[] hs = new int[3];
				for(int i = 0; i < 3; ++i) hs[i] = DrawCard(g, i, new Rectangle(0, 0, cardW, 0), false);

				for(int i = 0; i < 3; i += cols)
				{
					int last = Math.Min(3, i + cols);
					int rowH = 0;
					for(int k = i; k < last; ++k) rowH = Math.Max(rowH, hs[k]);
					for(int k = i; k < last; ++k)
					{
						Rectangle rk = new Rectangle(x0 + (k - i) * (cardW + gap), y, cardW, rowH);
						DrawCard(g, k, rk, true);
						if(k == 0) m_shotCard = rk;
					}
					y += rowH + gap;
				}
			}

			SetContentHeight(y - this.AutoScrollPosition.Y - gap + D(8));
		}

		private void DrawEntryIcon(Graphics g, Rectangle rTile)
		{
			ImageList il = ((m_painter != null) ? m_painter.OriginalImages : null);
			if((il == null) || (m_lv.SelectedItems.Count != 1)) return;
			int idx = m_lv.SelectedItems[0].ImageIndex;
			if((idx < 0) || (idx >= il.Images.Count)) return;
			Size isz = il.ImageSize;
			il.Draw(g, rTile.Left + (rTile.Width - isz.Width) / 2, rTile.Top + (rTile.Height - isz.Height) / 2, idx);
		}

		private static string GroupPath(PwEntry pe)
		{
			PwGroup pg = pe.ParentGroup;
			if(pg == null) return string.Empty;
			try { return pg.GetFullPath(" › ", true); }
			catch(Exception) { return pg.Name; }
		}

		private int MinCardWidth
		{
			get { return D(220); }
		}

		/// <summary>Breiten der drei Karten aus den Anteilen, jede mindestens MinCardWidth.</summary>
		private int[] ColumnWidths(int avail)
		{
			int min = Math.Min(MinCardWidth, avail / 3);
			int w0 = Math.Max(min, (int)Math.Round(avail * m_colRatio[0]));
			int w1 = Math.Max(min, (int)Math.Round(avail * m_colRatio[1]));
			if(w0 + w1 > avail - min)
			{
				int over = w0 + w1 - (avail - min);
				int take0 = Math.Min(over, Math.Max(0, w0 - min));
				w0 -= take0;
				w1 = Math.Max(min, w1 - (over - take0));
			}
			return new int[] { w0, w1, Math.Max(0, avail - w0 - w1) };
		}

		private int SplitterAt(Point pt)
		{
			for(int i = 0; i < 2; ++i)
			{
				Rectangle r = m_splitters[i];
				if(!r.IsEmpty && Rectangle.Inflate(r, D(2), 0).Contains(pt)) return i;
			}
			return -1;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if(e.Button != MouseButtons.Left) return;
			int s = SplitterAt(e.Location);
			if(s < 0) return;
			m_splitDrag = s;
			this.Capture = true;
			Invalidate();
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if(m_splitDrag < 0) return;
			m_splitDrag = -1;
			this.Capture = false;
			Invalidate();
			EventHandler h = ColumnsChanged;
			if(h != null) h(this, EventArgs.Empty);
		}

		protected override void OnMouseDoubleClick(MouseEventArgs e)
		{
			base.OnMouseDoubleClick(e);
			// Einzelklick (z. B. URL öffnen) nicht ausführen, wenn ein Doppelklick kommt
			m_clickTimer.Stop();
			m_pendingClick = null;
			if(e.Button != MouseButtons.Left) return;
			if(SplitterAt(e.Location) >= 0)
			{
				// Doppelklick auf die Lücke: alle Karten wieder gleich breit
				for(int i = 0; i < 3; ++i) m_colRatio[i] = 1f / 3f;
				Invalidate();
				EventHandler h = ColumnsChanged;
				if(h != null) h(this, EventArgs.Empty);
				return;
			}
			Hit ed = EditHitAt(e.Location);
			if(ed != null)
			{
				try { ed.DoubleClick(); }
				catch(Exception ex) { FluentThemeExt.Report(ex); }
			}
		}

		/// <summary>Beim Ziehen: Grenze zwischen Karte k und k+1 auf die Mausposition setzen.</summary>
		private void DragSplitter(int x)
		{
			int avail = m_splitAvail;
			if(avail <= 0) return;
			int gap = D(12);
			int min = Math.Min(MinCardWidth, avail / 3);
			int[] cw = ColumnWidths(avail);
			int pos = x - m_splitLeft - gap / 2; // Mausposition relativ zur ersten Karte
			if(m_splitDrag == 0)
			{
				int w0 = Math.Max(min, Math.Min(pos, cw[0] + cw[1] - min));
				cw[1] = cw[0] + cw[1] - w0;
				cw[0] = w0;
			}
			else
			{
				int left = cw[0] + gap;
				int w1 = Math.Max(min, Math.Min(pos - left, cw[1] + cw[2] - min));
				cw[2] = cw[1] + cw[2] - w1;
				cw[1] = w1;
			}
			for(int i = 0; i < 3; ++i) m_colRatio[i] = (float)cw[i] / avail;
			Invalidate();
		}

		private int DrawCard(Graphics g, int index, Rectangle r, bool draw)
		{
			if(index == 0) return CardLogin(g, r, draw);
			if(index == 1) return CardFields(g, r, draw);
			return CardInfo(g, r, draw);
		}

		private int DrawCardFrame(Graphics g, Rectangle r, string title, bool draw)
		{
			int hh = Math.Max(D(38), m_fHead.Height + D(20));
			if(draw)
			{
				Gfx.Fill(g, r, D(8), m_p.Card);
				Gfx.Stroke(g, r, D(8), m_p.Border);
				TextRenderer.DrawText(g, title, m_fHead, new Rectangle(r.Left + D(16), r.Top + D(2),
					r.Width - D(32), hh), m_p.Text, TfLine);
			}
			return r.Top + hh;
		}

		/// <summary>Breite der Beschriftungsspalte: so breit wie die längste Beschriftung,
		/// höchstens 40 % der Karte.</summary>
		private int LabelWidth(Graphics g, Rectangle r, IEnumerable<string> labels)
		{
			int mx = 0;
			foreach(string s in labels) mx = Math.Max(mx, TextWidth(g, s, m_fLabel));
			return Math.Max(D(90), Math.Min(mx + D(14), (r.Width * 2) / 5));
		}

		private int Row(Graphics g, Rectangle r, int y, int lw, string label, string value, Font font,
			Color color, bool draw, bool lineBelow, string valueTip, Action valueClick, bool selectable, Btn[] btns,
			string boxField, string editField)
		{
			int rowH = m_rowH;
			if(!draw) return y + rowH;

			int lx = r.Left + D(16);
			TextRenderer.DrawText(g, label, m_fLabel, new Rectangle(lx, y, lw - D(8), rowH), m_p.Sub, TfLine);
			if(TextWidth(g, label, m_fLabel) > lw - D(8)) AddHit(new Rectangle(lx, y, lw - D(8), rowH), null, label);

			int bs = this.ButtonSize;
			int bx = r.Right - D(10);
			Rectangle copiedBtn = Rectangle.Empty;
			for(int i = btns.Length - 1; i >= 0; --i)
			{
				bx -= bs;
				Rectangle rb = new Rectangle(bx, y + (rowH - bs) / 2, bs, bs);
				DrawIconButton(g, rb, btns[i]);
				if((btns[i].Glyph == Glyph.Copy) && (rb == m_copiedRect)) copiedBtn = rb;
				bx -= D(2);
			}

			int vx = lx + lw;
			Rectangle rv = new Rectangle(vx, y, Math.Max(0, bx - vx - D(6)), rowH);
			// Vollständige Wertfläche merken: der Editor soll die ganze Zelle überdecken
			if(!string.IsNullOrEmpty(editField)) m_valueRects[editField] = rv;
			else if(!string.IsNullOrEmpty(boxField)) m_valueRects[boxField] = rv;
			string shown = (value ?? string.Empty).Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
			if(shown.Length == 0) TextRenderer.DrawText(g, "–", font, rv, m_p.Sub, TfLine);
			else if(valueClick != null)
			{
				// Anklickbarer Link: unterstrichen beim Überfahren
				int tw = Math.Min(rv.Width, TextWidth(g, shown, font));
				Rectangle rl = new Rectangle(rv.Left, y + D(4), tw, rowH - D(8));
				bool hotLink = (rl == m_hotRect);
				TextRenderer.DrawText(g, shown, hotLink ? m_fLink : font, rv, color, TfLine);
				AddHit(rl, valueClick, valueTip);
			}
			else if(selectable && PlaceFieldBox(g, rv, shown, font, color, valueTip, boxField))
			{
				// Wert steht in einem markierbaren Textfeld (einzelne Teile kopieren, Doppelklick bearbeitet)
			}
			else
			{
				TextRenderer.DrawText(g, shown, font, rv, color, TfLine);
				if(!string.IsNullOrEmpty(valueTip) && (TextWidth(g, shown, font) > rv.Width))
					AddHit(rv, null, valueTip);
			}
			// Doppelklick auf den Wert (Passwort, URL, geschützte/eigene Felder) bearbeitet ihn
			if(!string.IsNullOrEmpty(editField))
				AddEditHit(rv, delegate { BeginValueEdit(editField, rv); });
			else if(!string.IsNullOrEmpty(boxField))
				AddEditHit(rv, delegate { BeginValueEdit(boxField, rv); });

			if(!copiedBtn.IsEmpty)
			{
				// Rückmeldung erst hinter dem Wert – der Wert bleibt ganz lesbar. Reicht der Platz nicht,
				// wählt DrawCopiedLabel eine kürzere Fassung oder lässt nur den Haken am Knopf stehen
				int valueW = TextWidth(g, (shown.Length > 0) ? shown : "–", font);
				int minX = vx + Math.Min(rv.Width, valueW) + D(8);
				DrawCopiedLabel(g, new Rectangle(bx + D(2), copiedBtn.Top, copiedBtn.Width, copiedBtn.Height), minX);
			}

			if(lineBelow)
			{
				using(Pen p = new Pen(m_p.RowLine))
				{
					g.DrawLine(p, r.Left + D(10), y + rowH - 1, r.Right - D(10), y + rowH - 1);
				}
			}
			return y + rowH;
		}

		private int CardLogin(Graphics g, Rectangle r, bool draw)
		{
			PwEntry pe = m_entry;
			int y = DrawCardFrame(g, r, L.T("Anmeldedaten"), draw);
			int lw = LabelWidth(g, r, new string[] { L.T("Benutzername"), L.T("Passwort"), L.T("URL") });

			string user = pe.Strings.ReadSafe(PwDefs.UserNameField);
			// Das Passwort wird nur entschlüsselt, wenn es sichtbar sein soll oder einmalig bewertet wird
			ProtectedString psPw = pe.Strings.GetSafe(PwDefs.PasswordField);
			bool hasPw = !psPw.IsEmpty;
			string url = pe.Strings.ReadSafe(PwDefs.UrlField);

			y = Row(g, r, y, lw, L.T("Benutzername"), user, m_fBase, m_p.Text, draw, true, user, null, true, new Btn[] {
				new Btn(Glyph.Copy, L.T("Benutzername kopieren"), delegate { CopyField(pe, PwDefs.UserNameField); }) },
				PwDefs.UserNameField, null);

			string pwShown = (!hasPw ? string.Empty : (m_reveal ? psPw.ReadString() : Mask));
			y = Row(g, r, y, lw, L.T("Passwort"), pwShown, m_reveal ? m_fMono : m_fBase, m_p.Text, draw, true, null, null,
				false, new Btn[] {
					new Btn(m_reveal ? Glyph.EyeOff : Glyph.Eye, m_reveal ? L.T("Passwort verbergen") :
						L.T("Passwort anzeigen"), ToggleReveal),
					new Btn(Glyph.Copy, L.T("Passwort kopieren"), delegate { CopyField(pe, PwDefs.PasswordField); }) },
				null, PwDefs.PasswordField);

			Action openUrl = null;
			if(url.Trim().Length > 0) openUrl = delegate { OpenEntryUrl(pe); };
			y = Row(g, r, y, lw, L.T("URL"), url, m_fBase, m_p.Link, draw, hasPw || (m_totp != null) || m_totpBad, url, openUrl,
				false, new Btn[] {
				new Btn(Glyph.Open, L.T("URL öffnen"), delegate { OpenEntryUrl(pe); }),
				new Btn(Glyph.Copy, L.T("URL kopieren"), delegate { CopyField(pe, PwDefs.UrlField); }) },
				null, PwDefs.UrlField);

			if(m_totp != null) y = TotpRow(g, r, y, lw, draw, hasPw);
			else if(m_totpBad)
				y = Row(g, r, y, lw, L.T("Einmalcode"), L.T("Kann nicht angezeigt werden"), m_fBase, m_p.Sub, draw, hasPw,
					null, null, false, new Btn[0], null, null);

			if(hasPw)
			{
				int sh = Math.Max(D(32), m_fLabel.Height + D(14));
				if(draw)
				{
					if(m_bits == -1)
					{
						// Einmal je Eintrag bewerten, das Zeichenfeld danach leeren
						char[] v = psPw.ReadChars();
						try
						{
							int est = KpCompat.EstimateBits(v);
							m_bits = ((est < 0) ? -2 : est);
						}
						finally { Array.Clear(v, 0, v.Length); }
					}
					int bits = m_bits;
					if(bits < 0)
					{
						int sx = r.Left + D(16) + lw;
						TextRenderer.DrawText(g, L.T("Stärke nicht verfügbar"), m_fLabel, new Rectangle(sx, y,
							Math.Max(0, r.Right - D(14) - sx), sh), m_p.Sub, TextFormatFlags.Left |
							TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
					}
					else
					{
						Color c;
						string lbl;
						if(bits < 50) { c = m_p.Weak; lbl = L.T("Schwach"); }
						else if(bits < 80) { c = m_p.Mid; lbl = L.T("Mittel"); }
						else if(bits < 112) { c = m_p.Good; lbl = L.T("Stark"); }
						else { c = m_p.Good; lbl = L.T("Sehr stark"); }

						string txt = lbl + " · " + bits.ToString(CultureInfo.CurrentCulture) + " Bit";
						int tw = TextWidth(g, txt, m_fLabel) + D(4);
						int lx = r.Left + D(16) + lw;
						int textX = r.Right - D(14) - tw;
						Rectangle track = new Rectangle(lx, y + sh / 2 - D(2), Math.Max(0, textX - D(12) - lx), D(4));
						Gfx.Fill(g, track, D(2), m_p.Border);
						Rectangle fill = track;
						fill.Width = (int)(track.Width * Math.Min(1.0, bits / 128.0));
						Gfx.Fill(g, fill, D(2), c);
						TextRenderer.DrawText(g, txt, m_fLabel, new Rectangle(textX, y, tw, sh), c,
							TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
							TextFormatFlags.NoPrefix);
					}
				}
				y += sh;
			}
			return y + D(4) - r.Top;
		}

		/// <summary>Einmalcode (TOTP) mit Countdown-Ring und Kopieren-Knopf.</summary>
		private int TotpRow(Graphics g, Rectangle r, int y, int lw, bool draw, bool lineBelow)
		{
			int rowH = m_rowH + D(8);
			if(!draw) return y + rowH;

			int left;
			string code;
			try { code = m_totp.Generate(DateTime.UtcNow, out left); }
			catch(Exception ex)
			{
				FluentThemeExt.Report(ex);
				code = "–";
				left = 0;
			}

			int lx = r.Left + D(16);
			TextRenderer.DrawText(g, L.T("Einmalcode"), m_fLabel, new Rectangle(lx, y, lw - D(8), rowH), m_p.Sub, TfLine);

			int bs = this.ButtonSize;
			int bx = r.Right - D(10) - bs;
			Rectangle rb = new Rectangle(bx, y + (rowH - bs) / 2, bs, bs);
			DrawIconButton(g, rb, new Btn(Glyph.Copy, L.T("Einmalcode kopieren"), CopyTotp));

			// Code
			int vx = lx + lw;
			string shown = Totp.Pretty(code);
			int codeRight = vx;
			using(Font fc = MakeFont("Consolas", SizeTitle - 1f, FontStyle.Bold, FontStyle.Bold))
			{
				int cw = TextWidth(g, shown, fc);
				Rectangle rc = new Rectangle(vx, y, Math.Min(cw + D(4), Math.Max(0, bx - vx)), rowH);
				TextRenderer.DrawText(g, shown, fc, rc, m_p.Text, TfLine);
				AddHit(rc, CopyTotp, L.T("Klicken zum Kopieren"));
				codeRight = rc.Right;

				// Countdown-Ring
				int rs = D(18);
				int rx = rc.Right + D(14);
				if(rx + rs + D(40) < bx)
				{
					Rectangle ring = new Rectangle(rx, y + (rowH - rs) / 2, rs, rs);
					SmoothingMode old = g.SmoothingMode;
					g.SmoothingMode = SmoothingMode.AntiAlias;
					float pw = Math.Max(2f, 2.5f * m_s);
					RectangleF rf = new RectangleF(ring.X + pw / 2f, ring.Y + pw / 2f, ring.Width - pw, ring.Height - pw);
					using(Pen bg = new Pen(m_p.Border, pw)) { g.DrawEllipse(bg, rf); }
					Color rcol = ((left <= 5) ? m_p.Mid : m_p.Pill);
					float sweep = 360f * left / Math.Max(1, m_totp.Period);
					using(Pen fg = new Pen(rcol, pw))
					{
						fg.StartCap = LineCap.Round;
						fg.EndCap = LineCap.Round;
						if(sweep > 0.5f) g.DrawArc(fg, rf, -90f, sweep);
					}
					g.SmoothingMode = old;
					string sec = left.ToString(CultureInfo.CurrentCulture) + " s";
					TextRenderer.DrawText(g, sec, m_fLabel, new Rectangle(ring.Right + D(6), y, D(40), rowH),
						(left <= 5) ? m_p.Mid : m_p.Sub, TfLine);
				}
			}

			if(rb == m_copiedRect) DrawCopiedLabel(g, rb, codeRight + D(8)); // Code bleibt lesbar

			if(lineBelow)
			{
				using(Pen p = new Pen(m_p.RowLine))
				{
					g.DrawLine(p, r.Left + D(10), y + rowH - 1, r.Right - D(10), y + rowH - 1);
				}
			}
			return y + rowH;
		}

		/// <summary>Zusatzfelder: Neben Webadressen auch andere Protokolle (ftp://, ssh:// …) als Link
		/// anbieten. cmd:// und file:// bleiben immer reiner Text, weil ein Klick Programme starten kann.</summary>
		public bool MoreLinks { get; set; }

		/// <summary>Weitere Eigenschaften in „Notizen und Info“: zuletzt verwendet, Verwendungen,
		/// Versionen im Verlauf, UUID und die Notizen der Gruppe (Standard: aus).</summary>
		public bool MoreProps { get; set; }

		private bool LooksLikeUrl(string s)
		{
			if(string.IsNullOrEmpty(s)) return false;
			s = s.Trim();
			if((s.IndexOf(' ') >= 0) || (s.IndexOf('\n') >= 0)) return false;
			if(s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
				s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
				s.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) return true;
			if(!this.MoreLinks) return false;

			int p = s.IndexOf("://", StringComparison.Ordinal);
			if(p <= 0) return false;
			string scheme = s.Substring(0, p);
			foreach(char ch in scheme)
			{
				if(!(((ch >= 'a') && (ch <= 'z')) || ((ch >= 'A') && (ch <= 'Z')) || ((ch >= '0') && (ch <= '9')) ||
					(ch == '+') || (ch == '-') || (ch == '.'))) return false;
			}
			return (!scheme.Equals("cmd", StringComparison.OrdinalIgnoreCase) &&
				!scheme.Equals("file", StringComparison.OrdinalIgnoreCase));
		}

		private int CardFields(Graphics g, Rectangle r, bool draw)
		{
			PwEntry pe = m_entry;
			int y = DrawCardFrame(g, r, L.T("Weitere Felder"), draw);
			if(draw)
			{
				// Kopfzeile: „+“ (Kreis mit Kreuz) legt ein eigenes Feld an
				int hh = Math.Max(D(38), m_fHead.Height + D(20));
				int bs = this.ButtonSize;
				Rectangle rb = new Rectangle(r.Right - D(10) - bs, r.Top + (hh - bs) / 2, bs, bs);
				DrawIconButton(g, rb, new Btn(Glyph.Plus, L.T("Feld hinzufügen"), AddField));
			}

			List<KeyValuePair<string, ProtectedString>> list = new List<KeyValuePair<string, ProtectedString>>();
			foreach(KeyValuePair<string, ProtectedString> kvp in pe.Strings)
			{
				if(PwDefs.IsStandardField(kvp.Key)) continue;
				if(Totp.IsSecretField(kvp.Key)) continue; // Einmalcode-Schlüssel nie anzeigen
				if((m_totp != null) && m_totp.SourceFields.Contains(kvp.Key)) continue;
				list.Add(kvp);
			}
			list.Sort(delegate(KeyValuePair<string, ProtectedString> a, KeyValuePair<string, ProtectedString> b)
			{
				return string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase);
			});

			if(list.Count == 0)
			{
				if(draw)
					TextRenderer.DrawText(g, L.T("Keine weiteren Felder"), m_fLabel, new Rectangle(r.Left + D(16), y,
						r.Width - D(32), m_rowH), m_p.Sub, TfLine);
				return y + m_rowH + D(4) - r.Top;
			}

			List<string> labels = new List<string>();
			foreach(KeyValuePair<string, ProtectedString> kvp in list) labels.Add(kvp.Key);
			int lw = LabelWidth(g, r, labels);

			for(int i = 0; i < list.Count; ++i)
			{
				string key = list[i].Key;
				ProtectedString ps = list[i].Value;
				bool prot = ps.IsProtected;
				bool masked = (prot && !m_reveal);
				// Geschützte Felder nur entschlüsseln, wenn sie sichtbar sein sollen
				string val = (masked ? string.Empty : ps.ReadString());
				bool hasVal = !ps.IsEmpty;
				bool isUrl = (!masked && LooksLikeUrl(val));

				List<Btn> bl = new List<Btn>();
				if(prot)
					bl.Add(new Btn(m_reveal ? Glyph.EyeOff : Glyph.Eye, m_reveal ? L.T("Verbergen") : L.T("Anzeigen"),
						ToggleReveal));
				Action open = null;
				if(isUrl)
				{
					string u = val.Trim();
					open = delegate { OpenFieldUrl(u, pe); };
					bl.Add(new Btn(Glyph.Open, L.T("Öffnen"), open));
				}
				string k = key;
				bl.Add(new Btn(Glyph.Copy, L.F("{0} kopieren", key), delegate { CopyField(pe, k); }));

				y = Row(g, r, y, lw, key, masked ? (hasVal ? Mask : string.Empty) : val,
					(prot && m_reveal) ? m_fMono : m_fBase, isUrl ? m_p.Link : m_p.Text, draw,
					i < list.Count - 1, masked ? null : val, open, !prot && !isUrl, bl.ToArray(),
					((!prot && !isUrl) ? key : null), ((!prot && !isUrl) ? null : key));
			}
			return y + D(4) - r.Top;
		}

		private static string FmtDate(DateTime utc)
		{
			return utc.ToLocalTime().ToString(L.DateFormat, CultureInfo.CurrentCulture);
		}

		private static string FmtDateTime(DateTime utc)
		{
			return utc.ToLocalTime().ToString(L.DateFormat + " HH:mm", CultureInfo.CurrentCulture);
		}

		private int MetaHeight
		{
			get { return D(10) + m_fLabel.Height + D(4) + m_fBase.Height + D(12); }
		}

		private void MetaCell(Graphics g, int x, int y, int w, string label, string value, Color c, string tip)
		{
			int ly = y + D(10);
			TextRenderer.DrawText(g, label, m_fLabel, new Rectangle(x, ly, w - D(4), m_fLabel.Height + D(2)),
				m_p.Sub, TfLine);
			int vy = ly + m_fLabel.Height + D(4);
			TextRenderer.DrawText(g, value, m_fBase, new Rectangle(x, vy, w - D(4), m_fBase.Height + D(2)), c, TfLine);
			if(!string.IsNullOrEmpty(tip)) AddHit(new Rectangle(x, y, w, this.MetaHeight), null, tip);
		}

		private int CardInfo(Graphics g, Rectangle r, bool draw)
		{
			PwEntry pe = m_entry;
			int y = DrawCardFrame(g, r, L.T("Notizen und Info"), draw);
			int innerX = r.Left + D(16);
			int innerW = Math.Max(D(40), r.Width - D(32));

			// Speichergeschützte Notizen wie geschützte Zusatzfelder: verdeckt anzeigen und erst
			// entschlüsseln, wenn sie bewusst angezeigt werden
			ProtectedString psNotes = pe.Strings.Get(PwDefs.NotesField);
			bool notesProt = ((psNotes != null) && psNotes.IsProtected);
			bool notesMasked = (notesProt && !m_reveal);
			bool hasNotes = ((psNotes != null) && !psNotes.IsEmpty);
			string notes = ((hasNotes && !notesMasked) ? psNotes.ReadString() : string.Empty);
			TextFormatFlags nf = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
				TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis;
			if(hasNotes && notesMasked)
			{
				int bs = this.ButtonSize;
				int lh = Math.Max(m_rowH, bs + D(4));
				if(draw)
				{
					m_notesEmptyRect = Rectangle.Empty;
					Rectangle rb = new Rectangle(r.Right - D(10) - bs, y + (lh - bs) / 2, bs, bs);
					Rectangle re = new Rectangle(rb.Left - D(2) - bs, rb.Top, bs, bs);
					TextRenderer.DrawText(g, Mask, m_fBase, new Rectangle(innerX, y, Math.Max(0, re.Left - D(8) - innerX), lh),
						m_p.Text, TfLine);
					DrawIconButton(g, re, new Btn(Glyph.Eye, L.T("Notizen anzeigen"), ToggleReveal));
					DrawIconButton(g, rb, new Btn(Glyph.Copy, L.T("Notizen kopieren"),
						delegate { CopyField(pe, PwDefs.NotesField); }));
					if(rb == m_copiedRect) DrawCopiedLabel(g, rb, innerX + D(40));
				}
				y += lh + D(4);
			}
			else if(notes.Length == 0)
			{
				int bs = this.ButtonSize;
				Rectangle rb = new Rectangle(r.Right - D(10) - bs, y + (m_rowH - bs) / 2, bs, bs);
				Rectangle rn = new Rectangle(innerX, y, Math.Max(D(40), rb.Left - D(8) - innerX), m_rowH);
				if(draw)
				{
					m_notesEmptyRect = ToContent(rn);
					if(object.ReferenceEquals(m_notesBox, m_editBox))
					{
						// Gerade leere Notizen in Bearbeitung: Fläche belegen, Text nicht überschreiben
						PlaceNotesBox(rn, string.Empty);
					}
					else
					{
						TextRenderer.DrawText(g, L.T("Keine Notizen"), m_fLabel, rn, m_p.Sub, TfLine);
						DrawIconButton(g, rb, new Btn(Glyph.Edit, L.T("Notizen bearbeiten"), BeginNotesEdit));
					}
				}
				y += m_rowH;
			}
			else
			{
				// Kopieren- und Bearbeiten-Knopf rechts neben den Notizen
				int bs = this.ButtonSize;
				Rectangle rb = new Rectangle(r.Right - D(10) - bs, y, bs, bs);
				// Notizen direkt bearbeiten (Stift)
				Rectangle redit = new Rectangle(rb.Left - D(2) - bs, y, bs, bs);
				// Geschützte, gerade angezeigte Notizen: Knopf zum Verbergen links neben dem Stift
				Rectangle re = (notesProt ? new Rectangle(redit.Left - D(2) - bs, y, bs, bs) : Rectangle.Empty);
				int textW = Math.Max(D(40), (notesProt ? re.Left : redit.Left) - D(8) - innerX);

				Size ns = TextRenderer.MeasureText(g, notes, m_fBase, new Size(textW, int.MaxValue), nf);
				int collapsed = m_fBase.Height * 6;
				bool canExpand = (ns.Height > collapsed);
				int nh = ((canExpand && !m_notesExpanded) ? collapsed : ns.Height);
				if(draw)
				{
					m_notesEmptyRect = Rectangle.Empty;
					Rectangle rn = new Rectangle(innerX, y + D(4), textW, nh);
					// Als markierbares Textfeld, damit sich auch einzelne Teile kopieren lassen
					if(!PlaceNotesBox(rn, notes)) TextRenderer.DrawText(g, notes, m_fBase, rn, m_p.Text, nf);
					if(notesProt) DrawIconButton(g, re, new Btn(Glyph.EyeOff, L.T("Notizen verbergen"), ToggleReveal));
					DrawIconButton(g, redit, new Btn(Glyph.Edit, L.T("Notizen bearbeiten"), BeginNotesEdit));
					DrawIconButton(g, rb, new Btn(Glyph.Copy, L.T("Notizen kopieren"),
						delegate { CopyField(pe, PwDefs.NotesField); }));
					// „Kopiert“ liegt über der ersten Notizzeile – das Textfeld dort aussparen, sonst verdeckt es die Rückmeldung
					Rectangle hole = Rectangle.Empty;
					if(rb == m_copiedRect) hole = DrawCopiedLabel(g, rb, innerX + D(40));
					SetNotesHole(hole);
				}
				y += nh + D(8);

				if(canExpand)
				{
					string more = (m_notesExpanded ? L.T("Weniger anzeigen") : L.T("Mehr anzeigen"));
					int lh = m_fLabel.Height + D(6);
					if(draw)
					{
						int mw = TextWidth(g, more, m_fLabel) + D(18);
						Rectangle rm = new Rectangle(innerX, y, mw, lh);
						bool hot = (rm == m_hotRect);
						TextRenderer.DrawText(g, more, m_fLabel, new Rectangle(rm.Left, rm.Top, rm.Width - D(14), rm.Height),
							m_p.Link, TfLine);
						Gfx.Chevron(g, rm.Right - D(7), rm.Top + rm.Height / 2f, D(8), m_notesExpanded, m_p.Link,
							Math.Max(1f, 1.3f * m_s));
						if(hot)
							using(Pen p = new Pen(m_p.Link))
							{
								int tw = TextWidth(g, more, m_fLabel);
								g.DrawLine(p, rm.Left, rm.Bottom - D(3), rm.Left + tw, rm.Bottom - D(3));
							}
						AddHit(rm, ToggleNotes, null);
					}
					y += lh;
				}
				y += D(6);
			}

			if(draw)
			{
				using(Pen p = new Pen(m_p.RowLine)) { g.DrawLine(p, r.Left + D(10), y, r.Right - D(10), y); }

				int colW = innerW / 3;
				MetaCell(g, innerX, y, colW, L.T("Erstellt"), FmtDate(pe.CreationTime), m_p.Text,
					FmtDateTime(pe.CreationTime));
				MetaCell(g, innerX + colW, y, colW, L.T("Geändert"), FmtDate(pe.LastModificationTime), m_p.Text,
					FmtDateTime(pe.LastModificationTime));

				string exp = L.T("nie");
				string expTip = null;
				Color ec = m_p.Text;
				if(pe.Expires)
				{
					exp = FmtDate(pe.ExpiryTime);
					expTip = FmtDateTime(pe.ExpiryTime);
					if(pe.ExpiryTime <= DateTime.UtcNow)
					{
						ec = m_p.Weak;
						expTip += L.T(" (abgelaufen)");
					}
				}
				MetaCell(g, innerX + 2 * colW, y, innerW - 2 * colW, L.T("Läuft ab"), exp, ec, expTip);
			}
			y += this.MetaHeight;

			if(this.MoreProps) y = MoreProperties(g, r, y, innerX, innerW, draw);

			// Anhänge: Überschrift mit Knopf „Anhang hinzufügen“, darunter die Liste (oder ein Hinweis)
			int abtn = this.ButtonSize;
			int alineH = Math.Max(m_fBase.Height + D(8), abtn + D(4));
			int aheadH = Math.Max(alineH, m_fLabel.Height + D(12));
			if(draw)
			{
				using(Pen p = new Pen(m_p.RowLine)) { g.DrawLine(p, r.Left + D(10), y, r.Right - D(10), y); }
				Rectangle ra = new Rectangle(r.Right - D(10) - abtn, y + (aheadH - abtn) / 2, abtn, abtn);
				TextRenderer.DrawText(g, L.T("Anhänge"), m_fLabel,
					new Rectangle(innerX, y, Math.Max(0, ra.Left - D(8) - innerX), aheadH), m_p.Sub, TfLine);
				DrawIconButton(g, ra, new Btn(Glyph.Plus, L.T("Anhang hinzufügen"), AddAttachments));
			}
			y += aheadH;

			if(pe.Binaries.UCount == 0)
			{
				if(draw)
					TextRenderer.DrawText(g, L.T("Keine Anhänge"), m_fLabel, new Rectangle(innerX, y, innerW, alineH),
						m_p.Sub, TfLine);
				y += alineH;
			}
			else
			{
				foreach(KeyValuePair<string, ProtectedBinary> kvp in pe.Binaries)
				{
					if(draw)
					{
						string name = kvp.Key;
						ProtectedBinary pb = kvp.Value;
						Btn[] ab = new Btn[] {
							new Btn(Glyph.Open, L.T("Öffnen"), delegate { OpenAttachment(name, pb); }),
							new Btn(Glyph.Save, L.T("Speichern unter …"), delegate { KpCompat.SaveBinary(this.FindForm(), name, pb); }) };
						int bx = r.Right - D(10);
						for(int i = ab.Length - 1; i >= 0; --i)
						{
							bx -= abtn;
							DrawIconButton(g, new Rectangle(bx, y + (alineH - abtn) / 2, abtn, abtn), ab[i]);
							bx -= D(2);
						}
						string sz = FormatSize(pb.Length);
						int sw = TextWidth(g, sz, m_fLabel);
						Rectangle rName = new Rectangle(innerX, y, Math.Max(0, bx - D(10) - sw - D(10) - innerX), alineH);
						TextRenderer.DrawText(g, name, m_fBase, rName, m_p.Text, TfLine);
						TextRenderer.DrawText(g, sz, m_fLabel, new Rectangle(bx - D(10) - sw, y, sw + D(2), alineH), m_p.Sub, TfLine);
						AddHit(rName, delegate { OpenAttachment(name, pb); }, L.F("Öffnen: {0}", name));
					}
					y += alineH;
				}
			}
			y += D(6);
			return y + D(2) - r.Top;
		}

		/// <summary>Weitere Eigenschaften (Option): zweite Zeile mit Verwendung und Verlauf, die UUID
		/// zum Kopieren und die Notizen der Gruppe. Nur Anzeige – bearbeitet wird in KeePass.</summary>
		private int MoreProperties(Graphics g, Rectangle r, int y, int innerX, int innerW, bool draw)
		{
			PwEntry pe = m_entry;
			if(draw)
			{
				using(Pen p = new Pen(m_p.RowLine)) { g.DrawLine(p, r.Left + D(10), y, r.Right - D(10), y); }
				int colW = innerW / 3;
				MetaCell(g, innerX, y, colW, L.T("Zuletzt verwendet"), FmtDate(pe.LastAccessTime), m_p.Text,
					FmtDateTime(pe.LastAccessTime));
				MetaCell(g, innerX + colW, y, colW, L.T("Verwendungen"),
					pe.UsageCount.ToString(CultureInfo.CurrentCulture), m_p.Text, null);
				MetaCell(g, innerX + 2 * colW, y, innerW - 2 * colW, L.T("Versionen"),
					pe.History.UCount.ToString(CultureInfo.CurrentCulture), m_p.Text, L.T("Ältere Versionen im Verlauf"));
			}
			y += this.MetaHeight;

			// UUID mit Kopieren-Knopf
			int bs = this.ButtonSize;
			int lineH = Math.Max(m_fBase.Height + D(8), bs + D(4));
			if(draw)
			{
				using(Pen p = new Pen(m_p.RowLine)) { g.DrawLine(p, r.Left + D(10), y, r.Right - D(10), y); }
				string uuid = pe.Uuid.ToHexString();
				int ly = y + D(4);
				string lab = L.T("UUID");
				int lw = TextWidth(g, lab, m_fLabel) + D(12);
				TextRenderer.DrawText(g, lab, m_fLabel, new Rectangle(innerX, ly, lw, lineH), m_p.Sub, TfLine);
				Rectangle rb = new Rectangle(r.Right - D(10) - bs, ly + (lineH - bs) / 2, bs, bs);
				int vx = innerX + lw;
				Rectangle rv = new Rectangle(vx, ly, Math.Max(0, rb.Left - D(8) - vx), lineH);
				TextRenderer.DrawText(g, uuid, m_fBase, rv, m_p.Text, TfLine);
				AddHit(rv, null, uuid);
				DrawIconButton(g, rb, new Btn(Glyph.Copy, L.T("UUID kopieren"), delegate
				{
					m_copyRes = KpCompat.Copy(m_host, new ProtectedString(false, uuid), pe);
				}));
				if(rb == m_copiedRect) DrawCopiedLabel(g, rb, vx + D(40));
			}
			y += lineH + D(8);

			// Notizen der Gruppe, in der der Eintrag liegt
			PwGroup pg = pe.ParentGroup;
			string gn = ((pg != null) ? (pg.Notes ?? string.Empty).Trim() : string.Empty);
			if(gn.Length > 0)
			{
				TextFormatFlags nf = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
					TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis;
				int maxH = m_fBase.Height * 4;
				Size ns = TextRenderer.MeasureText(g, gn, m_fBase, new Size(innerW, int.MaxValue), nf);
				int nh = Math.Min(ns.Height, maxH);
				int labH = m_fLabel.Height + D(2);
				if(draw)
				{
					using(Pen p = new Pen(m_p.RowLine)) { g.DrawLine(p, r.Left + D(10), y, r.Right - D(10), y); }
					TextRenderer.DrawText(g, L.F("Notizen der Gruppe „{0}“", pg.Name), m_fLabel,
						new Rectangle(innerX, y + D(8), innerW, labH), m_p.Sub, TfLine);
					Rectangle rn = new Rectangle(innerX, y + D(8) + labH + D(4), innerW, nh);
					TextRenderer.DrawText(g, gn, m_fBase, rn, m_p.Text, nf);
					// Gekürzt: ganzer Text als Hinweis
					if(ns.Height > maxH) AddHit(rn, null, (gn.Length > 1000) ? (gn.Substring(0, 1000) + " …") : gn);
				}
				y += D(8) + labH + D(4) + nh + D(10);
			}
			return y;
		}

		private void OpenAttachment(string name, ProtectedBinary pb)
		{
			if(!KpCompat.OpenBinary(m_host, name, pb)) KpCompat.SaveBinary(this.FindForm(), name, pb);
		}

		private static string FormatSize(uint bytes)
		{
			if(bytes < 1024) return bytes.ToString(CultureInfo.CurrentCulture) + " B";
			double kb = bytes / 1024.0;
			if(kb < 1024) return kb.ToString("0.#", CultureInfo.CurrentCulture) + " KB";
			return (kb / 1024.0).ToString("0.#", CultureInfo.CurrentCulture) + " MB";
		}

		private void DrawGlyph(Graphics g, Glyph gl, Rectangle r, Color c, Color bg)
		{
			SmoothingMode old = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			float u = 13f * m_s;
			float cx = r.Left + r.Width / 2f;
			float cy = r.Top + r.Height / 2f;
			float h = u / 2f;

			using(Pen p = new Pen(c, Math.Max(1f, 1.3f * m_s)))
			{
				p.LineJoin = LineJoin.Round;
				p.StartCap = LineCap.Round;
				p.EndCap = LineCap.Round;

				if(gl == Glyph.Copy)
				{
					float s = u * 0.64f;
					RectangleF back = new RectangleF(cx - h, cy - h, s, s);
					RectangleF front = new RectangleF(cx - h + u * 0.36f, cy - h + u * 0.36f, s, s);
					g.DrawRectangle(p, back.X, back.Y, back.Width, back.Height);
					using(SolidBrush b = new SolidBrush(bg)) { g.FillRectangle(b, front); }
					g.DrawRectangle(p, front.X, front.Y, front.Width, front.Height);
				}
				else if((gl == Glyph.Eye) || (gl == Glyph.EyeOff))
				{
					g.DrawEllipse(p, cx - h, cy - u * 0.32f, u, u * 0.64f);
					float rr = u * 0.15f;
					using(SolidBrush b = new SolidBrush(c)) { g.FillEllipse(b, cx - rr, cy - rr, 2f * rr, 2f * rr); }
					if(gl == Glyph.EyeOff) g.DrawLine(p, cx - h, cy + h, cx + h, cy - h);
				}
				else if(gl == Glyph.Check)
				{
					g.DrawLines(p, new PointF[] { new PointF(cx - h * 0.8f, cy + h * 0.05f),
						new PointF(cx - h * 0.2f, cy + h * 0.65f), new PointF(cx + h * 0.85f, cy - h * 0.6f) });
				}
				else if(gl == Glyph.Plus)
				{
					// Kreis mit Kreuz: „Feld hinzufügen“
					float rr = u * 0.42f;
					g.DrawEllipse(p, cx - rr, cy - rr, 2f * rr, 2f * rr);
					g.DrawLine(p, cx - rr * 0.55f, cy, cx + rr * 0.55f, cy);
					g.DrawLine(p, cx, cy - rr * 0.55f, cx, cy + rr * 0.55f);
				}
				else if(gl == Glyph.Edit)
				{
					// Stift, schräg: Spitze unten links, Schaftende oben rechts
					PointF tip = new PointF(cx - h * 0.9f, cy + h * 0.9f);
					PointF side = new PointF(cx - h * 0.25f, cy + h * 0.7f);
					PointF top = new PointF(cx + h * 0.85f, cy - h * 0.35f);
					PointF end = new PointF(cx + h * 0.35f, cy - h * 0.85f);
					g.DrawLines(p, new PointF[] { tip, side, top, end, tip });
					// Trennlinie zum Schaftende (Radiergummi/Metallhülse)
					g.DrawLine(p, cx - h * 0.17f, cy - h * 0.56f, cx + h * 0.24f, cy - h * 0.27f);
				}
				else if(gl == Glyph.Save)
				{
					// Pfeil nach unten in eine Ablage
					g.DrawLine(p, cx, cy - h, cx, cy + h * 0.35f);
					g.DrawLines(p, new PointF[] { new PointF(cx - h * 0.5f, cy - h * 0.1f), new PointF(cx, cy + h * 0.4f),
						new PointF(cx + h * 0.5f, cy - h * 0.1f) });
					g.DrawLines(p, new PointF[] { new PointF(cx - h, cy + h * 0.35f), new PointF(cx - h, cy + h),
						new PointF(cx + h, cy + h), new PointF(cx + h, cy + h * 0.35f) });
				}
				else if(gl == Glyph.Open)
				{
					g.DrawLines(p, new PointF[] { new PointF(cx - h * 0.1f, cy - h), new PointF(cx - h, cy - h),
						new PointF(cx - h, cy + h), new PointF(cx + h, cy + h), new PointF(cx + h, cy + h * 0.1f) });
					g.DrawLine(p, cx - h * 0.05f, cy + h * 0.05f, cx + h, cy - h);
					g.DrawLines(p, new PointF[] { new PointF(cx + h * 0.25f, cy - h), new PointF(cx + h, cy - h),
						new PointF(cx + h, cy - h * 0.25f) });
				}
			}
			g.SmoothingMode = old;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if(m_splitDrag >= 0)
			{
				DragSplitter(e.X);
				this.Cursor = Cursors.VSplit;
				return;
			}
			int sp = SplitterAt(e.Location);
			if(sp != m_splitHot)
			{
				m_splitHot = sp;
				Invalidate();
			}
			if(sp >= 0)
			{
				this.Cursor = Cursors.VSplit;
				if(m_tipText != L.T("Ziehen: Breite ändern · Doppelklick: gleich breit"))
				{
					m_tipText = L.T("Ziehen: Breite ändern · Doppelklick: gleich breit");
					m_tip.SetToolTip(this, m_tipText);
				}
				return;
			}
			Hit h = HitAt(e.Location);
			bool clickable = ((h != null) && (h.Click != null));
			Rectangle hot = (clickable ? h.Rect : Rectangle.Empty);
			if(hot != m_hotRect)
			{
				Rectangle old = m_hotRect;
				m_hotRect = hot;
				if(!old.IsEmpty) Invalidate(old);
				if(!hot.IsEmpty) Invalidate(hot);
			}
			this.Cursor = (clickable ? Cursors.Hand : Cursors.Default);

			string tip = (((h != null) && (h.Tip != null)) ? h.Tip : string.Empty);
			if(tip != m_tipText)
			{
				m_tipText = tip;
				m_tip.SetToolTip(this, tip);
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if((m_splitHot >= 0) && (m_splitDrag < 0))
			{
				m_splitHot = -1;
				Invalidate();
			}
			if(!m_hotRect.IsEmpty)
			{
				Rectangle old = m_hotRect;
				m_hotRect = Rectangle.Empty;
				Invalidate(old);
			}
		}

		/// <summary>Liegt der Klick auf dem gerade offenen Editor (Wert oder Notizen)?</summary>
		private bool IsInsideEditor(Point pt)
		{
			if((m_valueEdit != null) && m_valueEdit.Visible && m_valueEdit.Bounds.Contains(pt)) return true;
			if((m_editBox != null) && m_editBox.Visible && m_editBox.Bounds.Contains(pt)) return true;
			return false;
		}

		/// <summary>Auge-Knopf direkt beim Mausabsetzen verarbeiten: kein Fokuswechsel (Editor bleibt
		/// offen), und der Klick wird nicht zusätzlich über OnMouseClick umgeschaltet.</summary>
		protected override void WndProc(ref Message m)
		{
			const int WM_LBUTTONDOWN = 0x0201;
			if(m.Msg == WM_LBUTTONDOWN)
			{
				m_revealDown = false;
				long lp = m.LParam.ToInt64();
				Point pt = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
				Hit h = HitAt(pt);
				if((h != null) && h.IsReveal && (h.Click != null))
				{
					m_revealDown = true;
					try { ExecuteClick(h); }
					catch(Exception ex) { FluentThemeExt.Report(ex); }
					return;
				}
				// Klick außerhalb des Editors beendet die Bearbeitung (wie Enter: übernehmen)
				if(m_editOn && !IsInsideEditor(pt)) CommitEdit();
			}
			base.WndProc(ref m);
		}

		protected override void OnMouseClick(MouseEventArgs e)
		{
			base.OnMouseClick(e);
			if(e.Button != MouseButtons.Left) return;
			// Auge wurde bereits im WndProc auf Mausabsetzen umgeschaltet – nicht noch einmal.
			if(m_revealDown)
			{
				m_revealDown = false;
				return;
			}
			Hit h = HitAt(e.Location);
			if((h == null) || (h.Click == null)) return;
			// Während des Bearbeitens nur den Auge-Knopf zulassen (Passwort anzeigen/verbergen),
			// sonst würden Kopieren/Öffnen die Eingabe stören.
			if(m_editOn && !h.IsReveal) return;
			// Ist die Stelle auch per Doppelklick bearbeitbar, den Einzelklick kurz zurückhalten
			if(EditHitAt(e.Location) != null)
			{
				m_pendingClick = h;
				m_clickTimer.Stop();
				m_clickTimer.Start();
				return;
			}
			ExecuteClick(h);
		}

		private void OnClickTimerTick(object sender, EventArgs e)
		{
			m_clickTimer.Stop();
			Hit h = m_pendingClick;
			m_pendingClick = null;
			if(h != null) ExecuteClick(h);
		}

		private void ExecuteClick(Hit h)
		{
			if((h == null) || (h.Click == null)) return;
			try
			{
				m_copyRes = CopyResult.Ok;
				h.Click();
				if(h.IsCopy && (m_copyRes != CopyResult.Ok)) ShowCopyError(m_copyRes);
				else if(h.IsCopy)
				{
					m_clearSeconds = KpCompat.ClipboardClearSeconds();
					m_copiedRect = h.Rect;
					m_copiedUntil = DateTime.Now.AddSeconds(2.5);
					UpdateTimer();
					Invalidate();
				}
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
		}

		/// <summary>Bereich für den Screenshot der Detailansicht: Kopfzeile und erste Karte.</summary>
		public Rectangle ScreenshotArea
		{
			get
			{
				if((m_entry == null) || m_shotHead.IsEmpty || m_shotCard.IsEmpty) return Rectangle.Empty;
				Rectangle r = Rectangle.FromLTRB(m_shotCard.Left, m_shotHead.Top, m_shotCard.Right, m_shotCard.Bottom);
				r.Inflate(D(8), D(8));
				r.Intersect(this.ClientRectangle);
				return r;
			}
		}

		/// <summary>Für Screenshots: „Kopiert“-Hinweis am Passwort zeigen, ohne etwas in die
		/// Zwischenablage zu kopieren.</summary>
		public void ShowCopiedDemo(int clearSeconds)
		{
			int n = 0;
			foreach(Hit h in m_hits)
			{
				if(!h.IsCopy) continue;
				if(++n < 2) continue; // 1. Kopieren-Knopf = Benutzername, 2. = Passwort
				m_clearSeconds = clearSeconds;
				m_copiedRect = h.Rect;
				m_copiedUntil = DateTime.Now.AddSeconds(4);
				UpdateTimer();
				Invalidate();
				return;
			}
		}

		/// <summary>Beim Klick in die Notizen nicht automatisch scrollen (sonst springt die Ansicht).</summary>
		protected override Point ScrollToControl(Control activeControl)
		{
			return this.DisplayRectangle.Location;
		}

		protected override void OnScroll(ScrollEventArgs se)
		{
			base.OnScroll(se);
			Invalidate();
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			Invalidate();
		}
	}

	internal sealed class TagEventArgs : EventArgs
	{
		public readonly string Tag;

		public TagEventArgs(string tag)
		{
			this.Tag = tag;
		}
	}
}
