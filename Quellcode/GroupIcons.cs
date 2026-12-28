// KeePass Fluent Theme – Windows-11-Design für KeePass 2.x
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

using KeePassLib;

namespace FluentTheme
{
	/// <summary>Icon, das mehrere Gruppen bekommen sollen: eingebautes Symbol, vorhandenes eigenes Icon
	/// oder ein neues, das erst beim Übernehmen in die Datenbank kommt.</summary>
	internal sealed class IconChoice
	{
		public readonly PwIcon Standard;
		public readonly PwCustomIcon Custom; // null: eingebautes Symbol
		public readonly bool IsNew;

		public IconChoice(PwIcon standard)
		{
			Standard = standard;
		}

		public IconChoice(PwCustomIcon custom, bool isNew)
		{
			Custom = custom;
			IsNew = isNew;
		}

		/// <summary>Zeigt die Gruppe dieses Icon schon?</summary>
		public bool IsIconOf(PwGroup pg)
		{
			if(Custom != null) return pg.CustomIconUuid.Equals(Custom.Uuid);
			return (pg.CustomIconUuid.IsZero && (pg.IconId == Standard));
		}
	}

	/// <summary>Eine Gruppe in der Auswahl. Die Liste steht in der Reihenfolge des Baums, die
	/// Untergruppen einer Gruppe folgen ihr also direkt (bis End).</summary>
	internal sealed class GroupNode
	{
		public PwGroup Group;
		public int Depth;
		public int End;       // Index hinter der letzten Untergruppe
		public string Path;   // übergeordnete Gruppen
		public bool Checked;

		public bool HasOwnIcon
		{
			get { return !Group.CustomIconUuid.IsZero; }
		}
	}

	/// <summary>„Icon für mehrere Gruppen setzen“ ohne Oberfläche.</summary>
	internal static class GroupIcons
	{
		/// <summary>Alle Gruppen in Baumreihenfolge, auch leere; ohne Papierkorb samt Inhalt.</summary>
		public static List<GroupNode> Load(PwDatabase pd)
		{
			List<GroupNode> l = new List<GroupNode>();
			if(pd.RootGroup != null) Add(l, pd.RootGroup, 0, string.Empty, pd.RecycleBinUuid);
			return l;
		}

		private static void Add(List<GroupNode> l, PwGroup pg, int depth, string path, PwUuid puBin)
		{
			if(IconTools.IsRecycleBin(pg, puBin)) return;
			GroupNode n = new GroupNode();
			n.Group = pg;
			n.Depth = depth;
			n.Path = path;
			l.Add(n);
			string sub = ((path.Length > 0) ? (path + " › ") : string.Empty) + pg.Name;
			foreach(PwGroup pgSub in pg.Groups) Add(l, pgSub, depth + 1, sub, puBin);
			n.End = l.Count;
		}

		/// <summary>Icon mit demselben Bild; bei mehreren bevorzugt das mit demselben Namen. pngKeePass:
		/// das Bild, wie KeePass selbst es importiert (siehe IconTools.Convert), oder null.</summary>
		public static PwCustomIcon FindSameImage(IList<PwCustomIcon> icons, byte[] png, byte[] pngKeePass, string name)
		{
			PwCustomIcon first = null;
			string key = IconTools.Key(name);
			foreach(PwCustomIcon ci in icons)
			{
				if((first != null) && (IconTools.Key(ci.Name) != key)) continue;
				if(!IconTools.SameImage(ci.ImageDataPng, png) &&
					((pngKeePass == null) || !IconTools.SameImage(ci.ImageDataPng, pngKeePass))) continue;
				if(IconTools.Key(ci.Name) == key) return ci;
				first = ci;
			}
			return first;
		}

		public static PwCustomIcon FindName(IList<PwCustomIcon> icons, string name)
		{
			string key = IconTools.Key(name);
			if(key.Length == 0) return null;
			foreach(PwCustomIcon ci in icons)
				if(IconTools.Key(ci.Name) == key) return ci;
			return null;
		}

		/// <summary>Icon den Gruppen zuweisen; Rückgabe: Anzahl der geänderten Gruppen. Einträge bleiben
		/// unberührt, Gruppen mit diesem Icon ebenso. Ein neues Icon kommt genau einmal in die
		/// Datenbank, und nur, wenn sich eine Gruppe ändert. Alte Icons bleiben erhalten. Speichert
		/// nicht.</summary>
		public static int Apply(PwDatabase pd, IconChoice icon, List<GroupNode> nodes)
		{
			if((icon == null) || !pd.IsOpen) return 0;
			// Nur Gruppen, die es noch gibt
			HashSet<PwGroup> alive = new HashSet<PwGroup>();
			foreach(GroupNode n in Load(pd)) alive.Add(n.Group);
			List<PwGroup> l = new List<PwGroup>();
			foreach(GroupNode n in nodes)
			{
				if(n.Checked && alive.Contains(n.Group) && !icon.IsIconOf(n.Group)) l.Add(n.Group);
			}
			if(l.Count == 0) return 0;

			if((icon.Custom != null) && !icon.IsNew && (pd.GetCustomIconIndex(icon.Custom.Uuid) < 0)) return 0; // inzwischen gelöscht

			// Vor der ersten Änderung markieren: Bei einem Abbruch fragt KeePass trotzdem nach dem Speichern
			pd.Modified = true;
			if((icon.Custom != null) && icon.IsNew)
			{
				icon.Custom.LastModificationTime = DateTime.UtcNow;
				pd.CustomIcons.Add(icon.Custom);
				pd.UINeedsIconUpdate = true;
			}
			foreach(PwGroup pg in l)
			{
				if(icon.Custom != null) pg.CustomIconUuid = icon.Custom.Uuid;
				else
				{
					pg.IconId = icon.Standard;
					pg.CustomIconUuid = PwUuid.Zero;
				}
				pg.Touch(true, false); // wie der Dialog „Gruppe bearbeiten“
			}
			return l.Count;
		}
	}
}