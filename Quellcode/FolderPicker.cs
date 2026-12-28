// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FluentTheme
{
	/// <summary>Ordner auswählen mit dem modernen Windows-Dialog (IFileOpenDialog mit
	/// FOS_PICKFOLDERS), FolderBrowserDialog nur als Rückfall (globale Regel „Ordner auswählen“).</summary>
	internal static class FolderPicker
	{
		private const uint FOS_NOCHANGEDIR = 0x8, FOS_PICKFOLDERS = 0x20, FOS_FORCEFILESYSTEM = 0x40, FOS_PATHMUSTEXIST = 0x800;
		private const uint SIGDN_FILESYSPATH = 0x80058000;
		private const int ERROR_CANCELLED = unchecked((int)0x800704C7);

		[ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
		private class FileOpenDialogRCW { }

		[ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IShellItem
		{
			void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
			void GetParent(out IShellItem ppsi);
			void GetDisplayName(uint sigdnName, out IntPtr ppszName);
			void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
			void Compare(IShellItem psi, uint hint, out int piOrder);
		}

		// Reihenfolge wie in shobjidl_core.h (IModalWindow, IFileDialog); benutzt wird nur ein Teil
		[ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IFileDialog
		{
			[PreserveSig]
			int Show(IntPtr hwndOwner);
			void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
			void SetFileTypeIndex(uint iFileType);
			void GetFileTypeIndex(out uint piFileType);
			void Advise(IntPtr pfde, out uint pdwCookie);
			void Unadvise(uint dwCookie);
			void SetOptions(uint fos);
			void GetOptions(out uint pfos);
			void SetDefaultFolder(IShellItem psi);
			void SetFolder(IShellItem psi);
			void GetFolder(out IShellItem ppsi);
			void GetCurrentSelection(out IShellItem ppsi);
			void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
			void GetFileName(out IntPtr pszName);
			void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
			void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
			void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
			void GetResult(out IShellItem ppsi);
		}

		[DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
		private static extern int SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItem ppv);

		/// <summary>Gewählter Ordner; null bei Abbruch.</summary>
		public static string Pick(IWin32Window owner, string title, string start)
		{
			object dlg = null;
			try
			{
				dlg = new FileOpenDialogRCW();
				IFileDialog fd = (IFileDialog)dlg;
				uint fos;
				fd.GetOptions(out fos);
				fd.SetOptions(fos | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST | FOS_NOCHANGEDIR);
				fd.SetTitle(title);
				if(!string.IsNullOrEmpty(start))
				{
					Guid iid = typeof(IShellItem).GUID;
					IShellItem si;
					// Gibt es den Ordner nicht mehr, öffnet Windows den zuletzt benutzten
					if((SHCreateItemFromParsingName(start, IntPtr.Zero, ref iid, out si) == 0) && (si != null)) fd.SetFolder(si);
				}
				int hr = fd.Show((owner != null) ? owner.Handle : IntPtr.Zero);
				if(hr == ERROR_CANCELLED) return null;
				if(hr != 0) Marshal.ThrowExceptionForHR(hr);
				IShellItem res;
				fd.GetResult(out res);
				IntPtr psz;
				res.GetDisplayName(SIGDN_FILESYSPATH, out psz);
				try { return Marshal.PtrToStringUni(psz); }
				finally { Marshal.FreeCoTaskMem(psz); }
			}
			catch(Exception ex) { FluentThemeExt.Report(ex); }
			finally
			{
				if(dlg != null) Marshal.ReleaseComObject(dlg);
			}

			using(FolderBrowserDialog fbd = new FolderBrowserDialog())
			{
				fbd.Description = title;
				fbd.ShowNewFolderButton = false;
				if(!string.IsNullOrEmpty(start) && Directory.Exists(start)) fbd.SelectedPath = start;
				return ((fbd.ShowDialog(owner) == DialogResult.OK) ? fbd.SelectedPath : null);
			}
		}
	}
}