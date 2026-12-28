// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

using KeePassLib;
using KeePassLib.Utility;

namespace FluentTheme
{
	/// <summary>Bilder und Namen benutzerdefinierter Icons: Datei wie KeePass importieren, Bilder
	/// vergleichen, Namen vergleichen. Gemeinsam für „Icons aus Ordner aktualisieren“ und „Icon für
	/// mehrere Gruppen setzen“.</summary>
	internal static class IconTools
	{
		// Wie beim Import von KeePass (PwCustomIcon.MaxWidth und MaxHeight, dort nicht öffentlich)
		private const int MaxSide = 128;
		private const long MaxFileSize = 32L * 1024 * 1024;
		private const long MaxPixels = 64L * 1000 * 1000;

		private static readonly string[] s_ext = new string[] { ".png", ".ico", ".jpg", ".jpeg", ".bmp", ".gif" };

		internal static bool IsImageExt(string ext)
		{
			foreach(string s in s_ext)
				if(string.Equals(s, ext, StringComparison.OrdinalIgnoreCase)) return true;
			return false;
		}

		/// <summary>Name ohne Bildendung. Andere Endungen bleiben stehen („Outlook.com“).</summary>
		internal static string StripExt(string name)
		{
			string s = (name ?? string.Empty).Trim();
			int i = s.LastIndexOf('.');
			return (((i > 0) && IsImageExt(s.Substring(i))) ? s.Substring(0, i).TrimEnd() : s);
		}

		/// <summary>Schlüssel für den Vergleich: ohne Bildendung, ohne Groß-/Kleinschreibung.</summary>
		internal static string Key(string name)
		{
			string s = StripExt(name);
			try { s = s.Normalize(NormalizationForm.FormC); }
			catch(ArgumentException) { } // ungültige Zeichen: unverändert vergleichen
			return s.ToUpperInvariant();
		}

		internal static string SizeText(Size s)
		{
			return s.Width.ToString() + " × " + s.Height.ToString();
		}

		// ---------------------------------------------------------------- Bilder

		internal static Image TryLoad(byte[] pb)
		{
			if((pb == null) || (pb.Length == 0)) return null;
			try { return GfxUtil.LoadImage(pb); }
			catch(Exception) { return null; }
		}

		/// <summary>Datei wie beim Import von KeePass laden, bei Bedarf verkleinern und als PNG liefern;
		/// null bei einem Fehler. KeePass verzerrt zu große, nicht quadratische Bilder auf 128 × 128;
		/// hier bleibt das Seitenverhältnis erhalten (mittig auf durchsichtigem Quadrat). pngKeePass ist
		/// in diesem Fall das Bild, das KeePass selbst anlegen würde – so wird auch ein schon von Hand
		/// importiertes Icon erkannt.</summary>
		internal static byte[] Convert(string file, out byte[] pngKeePass, out string error)
		{
			pngKeePass = null;
			error = null;
			try
			{
				byte[] pb;
				using(FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					if(fs.Length > MaxFileSize)
					{
						error = L.T("Die Datei ist zu groß.");
						return null;
					}
					pb = new byte[(int)fs.Length];
					int pos = 0;
					while(pos < pb.Length)
					{
						int n = fs.Read(pb, pos, pb.Length - pos);
						if(n <= 0) throw new EndOfStreamException();
						pos += n;
					}
				}
				if(TooManyPixels(pb))
				{
					error = L.T("Die Datei ist zu groß.");
					return null;
				}

				using(Image img = GfxUtil.LoadImage(pb))
				{
					if((img.Width <= MaxSide) && (img.Height <= MaxSide)) return ToPng(img);
					using(Image sq = GfxUtil.ScaleImage(img, MaxSide, MaxSide))
					{
						if(img.Width == img.Height) return ToPng(sq);
						pngKeePass = ToPng(sq);
					}
					double f = (double)MaxSide / Math.Max(img.Width, img.Height);
					int w = Math.Max(1, (int)Math.Round(img.Width * f));
					int h = Math.Max(1, (int)Math.Round(img.Height * f));
					using(Image sc = GfxUtil.ScaleImage(img, w, h))
					using(Bitmap bmp = new Bitmap(MaxSide, MaxSide, PixelFormat.Format32bppArgb))
					{
						using(Graphics g = Graphics.FromImage(bmp))
						{
							g.Clear(Color.Transparent);
							g.InterpolationMode = InterpolationMode.NearestNeighbor;
							g.PixelOffsetMode = PixelOffsetMode.Half;
							g.DrawImage(sc, new Rectangle((MaxSide - w) / 2, (MaxSide - h) / 2, w, h));
						}
						return ToPng(bmp);
					}
				}
			}
			catch(IOException) { error = L.T("Die Datei lässt sich nicht lesen."); }
			catch(UnauthorizedAccessException) { error = L.T("Die Datei lässt sich nicht lesen."); }
			catch(Exception) { error = L.T("Die Datei ist kein lesbares Bild."); } // GDI+: verschiedene Typen
			return null;
		}

		/// <summary>Maße aus dem Kopf lesen, ohne das Bild zu entpacken: Eine kleine Datei kann sonst
		/// Gigabytes belegen.</summary>
		private static bool TooManyPixels(byte[] pb)
		{
			try
			{
				using(MemoryStream ms = new MemoryStream(pb, false))
				using(Image img = Image.FromStream(ms, false, false))
				{
					return (((long)img.Width * img.Height) > MaxPixels);
				}
			}
			catch(Exception) { return false; } // ICO mit PNG kennt GDI+ nicht immer, KeePass schon
		}

		private static byte[] ToPng(Image img)
		{
			using(MemoryStream ms = new MemoryStream())
			{
				img.Save(ms, ImageFormat.Png);
				return ms.ToArray();
			}
		}

		/// <summary>Verkleinertes Bild für die Vorschau, Seitenverhältnis bleibt.</summary>
		internal static Bitmap Thumb(Image img, int size)
		{
			double f = Math.Min(1.0, (double)size / Math.Max(img.Width, img.Height));
			int w = Math.Max(1, (int)Math.Round(img.Width * f));
			int h = Math.Max(1, (int)Math.Round(img.Height * f));
			return (Bitmap)GfxUtil.ScaleImage(img, w, h, ScaleTransformFlags.UIIcon);
		}

		/// <summary>Vorschaubild einer Datei ohne Icon; null, wenn sie nicht lesbar ist.</summary>
		internal static Bitmap ThumbFromFile(string file, int size)
		{
			byte[] kp;
			string err;
			using(Image img = TryLoad(Convert(file, out kp, out err)))
			{
				return ((img != null) ? Thumb(img, size) : null);
			}
		}

		/// <summary>Pixel als vormultiplizierte Werte (B, G, R, A). Damit zählt die Farbe vollständig
		/// durchsichtiger Pixel nicht.</summary>
		private static byte[] Pixels(Image img)
		{
			using(Bitmap bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb))
			{
				Bitmap src = (img as Bitmap);
				bool own = ((src == null) || (src.PixelFormat != PixelFormat.Format32bppArgb));
				if(own)
				{
					using(Graphics g = Graphics.FromImage(bmp))
					{
						g.Clear(Color.Transparent);
						g.DrawImage(img, new Rectangle(0, 0, bmp.Width, bmp.Height));
					}
					src = bmp;
				}
				int w = src.Width, h = src.Height;
				byte[] pb = new byte[w * h * 4];
				BitmapData bd = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
				try
				{
					for(int y = 0; y < h; ++y)
						Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), pb, y * w * 4, w * 4);
				}
				finally { src.UnlockBits(bd); }
				for(int i = 0; i < pb.Length; i += 4)
				{
					int a = pb[i + 3];
					for(int c = 0; c < 3; ++c) pb[i + c] = (byte)((pb[i + c] * a + 127) / 255);
				}
				return pb;
			}
		}

		/// <summary>Gleiche Maße und gleiche Pixel samt Transparenz. Erlaubt ist ein Rundungsfehler von
		/// einer Stufe: GDI+ rundet bei halb durchsichtigen Pixeln je nach Weg (Import durch eine ältere
		/// KeePass-Version) anders.</summary>
		internal static bool SameImage(byte[] pngA, byte[] pngB)
		{
			if((pngA == null) || (pngB == null)) return false;
			// Maße aus dem PNG-Kopf: spart bei vielen Icons das Entpacken
			Size sa = PngSize(pngA), sb = PngSize(pngB);
			if(!sa.IsEmpty && !sb.IsEmpty && (sa != sb)) return false;
			if(pngA.Length == pngB.Length)
			{
				int i = 0;
				while((i < pngA.Length) && (pngA[i] == pngB[i])) ++i;
				if(i == pngA.Length) return true;
			}
			using(Image a = TryLoad(pngA))
			using(Image b = TryLoad(pngB))
			{
				if((a == null) || (b == null) || (a.Width != b.Width) || (a.Height != b.Height)) return false;
				byte[] pa = Pixels(a), pb = Pixels(b);
				for(int i = 0; i < pa.Length; ++i)
					if(Math.Abs(pa[i] - pb[i]) > 1) return false;
				return true;
			}
		}

		/// <summary>Zeigen beide Bilder dasselbe, nur in anderer Größe? Nur für den Hinweis in der
		/// Vorschau: beide auf höchstens 32 Pixel verkleinern und die mittlere Abweichung prüfen.</summary>
		internal static bool SameMotif(Image old, byte[] png)
		{
			using(Image img = TryLoad(png))
			{
				if(img == null) return false;
				double ra = (double)old.Width / old.Height, rb = (double)img.Width / img.Height;
				if(Math.Abs(ra - rb) > 0.03 * Math.Max(ra, rb)) return false;
				int w = Math.Min(32, Math.Min(old.Width, img.Width));
				int h = Math.Min(32, Math.Min(old.Height, img.Height));
				using(Image a = GfxUtil.ScaleImage(old, w, h))
				using(Image b = GfxUtil.ScaleImage(img, w, h))
				{
					byte[] pa = Pixels(a), pb = Pixels(b);
					long sum = 0;
					int far = 0;
					for(int i = 0; i < pa.Length; ++i)
					{
						int d = Math.Abs(pa[i] - pb[i]);
						sum += d;
						if(d > 64) ++far;
					}
					return ((sum <= 8L * pa.Length) && (far <= pa.Length / 25));
				}
			}
		}

		/// <summary>Welche der beiden Fassungen aus Convert dem Icon gleicht; null: keine. Für die
		/// Vorschau zählt genau diese Fassung, sonst sähe „gleiches Bild“ anders aus.</summary>
		internal static byte[] Matching(byte[] icon, byte[] png, byte[] pngKeePass)
		{
			if(SameImage(icon, png)) return png;
			return (((pngKeePass != null) && SameImage(icon, pngKeePass)) ? pngKeePass : null);
		}

		/// <summary>Kleines Bild aus PNG-Daten; null, wenn nicht lesbar.</summary>
		internal static Bitmap ThumbFromPng(byte[] png, int size)
		{
			using(Image img = TryLoad(png)) { return ((img != null) ? Thumb(img, size) : null); }
		}

		/// <summary>Entpacktes Bild für viele Vergleiche hintereinander.</summary>
		internal sealed class PixelImage
		{
			public Size Size;
			public byte[] Data;

			/// <summary>Gleiches Bild? Regeln wie SameImage.</summary>
			public bool Same(PixelImage o)
			{
				if((o == null) || (o.Size != Size)) return false;
				for(int i = 0; i < Data.Length; ++i)
					if(Math.Abs(Data[i] - o.Data[i]) > 1) return false;
				return true;
			}
		}

		internal static PixelImage LoadPixels(byte[] png)
		{
			using(Image img = TryLoad(png))
			{
				if(img == null) return null;
				PixelImage p = new PixelImage();
				p.Size = img.Size;
				p.Data = Pixels(img);
				return p;
			}
		}

		/// <summary>Wortstamm für „ähnlicher Name“: ohne Zahlen, Klammern und Trennzeichen am Ende
		/// („BENUTZER 2“, „BENUTZER-1“, „BENUTZER (3)“ → „BENUTZER“); null, wenn nichts bleibt.</summary>
		internal static string Stem(string key)
		{
			string s = key.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ', '-', '_', '.', '(', ')');
			return ((s.Length == 0) ? null : s);
		}

		private static Size PngSize(byte[] pb)
		{
			if((pb.Length < 24) || (pb[0] != 0x89) || (pb[1] != 0x50) || (pb[12] != 0x49) || (pb[13] != 0x48)) return Size.Empty;
			return new Size((pb[16] << 24) | (pb[17] << 16) | (pb[18] << 8) | pb[19],
				(pb[20] << 24) | (pb[21] << 16) | (pb[22] << 8) | pb[23]);
		}

		// ---------------------------------------------------------------- Datenbank

		/// <summary>Ist die Gruppe der Papierkorb? Auch bei abgeschaltetem Papierkorb bleibt die
		/// vorhandene Gruppe der Papierkorb.</summary>
		internal static bool IsRecycleBin(PwGroup pg, PwUuid puBin)
		{
			return ((pg.ParentGroup != null) && (puBin != null) && !puBin.IsZero && pg.Uuid.Equals(puBin));
		}
	}
}