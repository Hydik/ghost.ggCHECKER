// ghost.ggCHECKER — Определение съёмных носителей.

using System;
using System.Collections.Generic;
using System.IO;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Определение съёмных носителей.
/// </summary>
public static class RemovablePath
{
	private static readonly HashSet<char> FixedLetters = new HashSet<char>();

	private static readonly HashSet<char> RemovableLetters = new HashSet<char>();

	private static DateTime _cacheUtc = DateTime.MinValue;

	public static bool LooksRemovable(string path)
	{
		if (string.IsNullOrWhiteSpace(path) || path == "—" || path.Length < 2 || path[1] != ':')
		{
			return false;
		}
		char c = char.ToUpperInvariant(path[0]);
		if (c < 'A' || c > 'Z')
		{
			return false;
		}
		RefreshCache();
		if (RemovableLetters.Contains(c))
		{
			return true;
		}
		if (!FixedLetters.Contains(c) && c != GetSystemLetter())
		{
			return true;
		}
		return false;
	}

	public static void Tag(ActivityItem item)
	{
		if (item != null)
		{
			item.IsRemovable = LooksRemovable(item.Path);
		}
	}

	private static char GetSystemLetter()
	{
		try
		{
			string pathRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
			if (!string.IsNullOrEmpty(pathRoot))
			{
				return char.ToUpperInvariant(pathRoot[0]);
			}
		}
		catch
		{
		}
		return 'C';
	}

	private static void RefreshCache()
	{
		if ((DateTime.UtcNow - _cacheUtc).TotalSeconds < 30.0)
		{
			return;
		}
		_cacheUtc = DateTime.UtcNow;
		FixedLetters.Clear();
		RemovableLetters.Clear();
		try
		{
			DriveInfo[] drives = DriveInfo.GetDrives();
			foreach (DriveInfo driveInfo in drives)
			{
				try
				{
					if (!string.IsNullOrEmpty(driveInfo.Name))
					{
						char item = char.ToUpperInvariant(driveInfo.Name[0]);
						if (driveInfo.DriveType == DriveType.Removable || driveInfo.DriveType == DriveType.CDRom)
						{
							RemovableLetters.Add(item);
						}
						else if (driveInfo.DriveType == DriveType.Fixed && driveInfo.IsReady)
						{
							FixedLetters.Add(item);
						}
					}
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
	}
}
