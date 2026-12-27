// ghost.ggCHECKER — Чтение локальных Steam-аккаунтов и данных CS2.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GhostChecker.Models;
using Microsoft.Win32;

namespace GhostChecker.Services;

/// <summary>
/// Чтение локальных Steam-аккаунтов и данных CS2.
/// </summary>
public static class SteamLocal
{
	public static string FindSteamInstallPath()
	{
		using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey("SOFTWARE\\Wow6432Node\\Valve\\Steam");
		if (registryKey?.GetValue("InstallPath") is string text && Directory.Exists(text))
		{
			return text;
		}
		using RegistryKey registryKey2 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32).OpenSubKey("Software\\Valve\\Steam");
		string text2 = (registryKey2?.GetValue("InstallPath") as string) ?? (registryKey2?.GetValue("SourceModInstallPath") as string);
		if (!string.IsNullOrEmpty(text2) && Directory.Exists(text2))
		{
			return text2;
		}
		using RegistryKey registryKey3 = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64).OpenSubKey("Software\\Valve\\Steam");
		text2 = registryKey3?.GetValue("SteamPath") as string;
		if (!string.IsNullOrEmpty(text2))
		{
			text2 = text2.Replace('/', '\\');
			if (Directory.Exists(text2))
			{
				return text2;
			}
		}
		return null;
	}

	public static string GetCurrentSteamId64()
	{
		try
		{
			using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64).OpenSubKey("Software\\Valve\\Steam\\ActiveProcess");
			object obj = registryKey?.GetValue("ActiveUser");
			if (obj != null && long.TryParse(Convert.ToString(obj, CultureInfo.InvariantCulture), out var result) && result > 0)
			{
				return SteamId.FromSteam32ToSteam64(result);
			}
		}
		catch
		{
		}
		string result2 = null;
		long num = -1L;
		string text = FindSteamInstallPath();
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		string path = Path.Combine(text, "config", "loginusers.vdf");
		if (!File.Exists(path))
		{
			return null;
		}
		try
		{
			foreach (Match item in Regex.Matches(File.ReadAllText(path), "\"(7656119\\d{10})\"\\s*\\{([^{}]*(?:\\{[^{}]*\\}[^{}]*)*)\\}", RegexOptions.Singleline))
			{
				string value = item.Groups[1].Value;
				string value2 = item.Groups[2].Value;
				bool flag = Regex.IsMatch(value2, "\"MostRecent\"\\s+\"1\"", RegexOptions.IgnoreCase);
				long result3 = 0L;
				Match match = Regex.Match(value2, "\"Timestamp\"\\s+\"(\\d+)\"");
				if (match.Success)
				{
					long.TryParse(match.Groups[1].Value, out result3);
				}
				if (flag)
				{
					return value;
				}
				if (result3 >= num)
				{
					num = result3;
					result2 = value;
				}
			}
		}
		catch
		{
		}
		return result2;
	}

	public static uint GetCs2InstallUnixTime()
	{
		try
		{
			string text = FindAppManifest(730u);
			if (text == null || !File.Exists(text))
			{
				return 0u;
			}
			Match match = Regex.Match(File.ReadAllText(text), "\"LastUpdated\"\\s+\"(\\d+)\"");
			if (match.Success && uint.TryParse(match.Groups[1].Value, out var result))
			{
				return result;
			}
		}
		catch
		{
		}
		return 0u;
	}

	public static string FindAppManifest(uint appId)
	{
		string text = FindSteamInstallPath();
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		List<string> list = new List<string> { text };
		string path = Path.Combine(text, "steamapps", "libraryfolders.vdf");
		if (File.Exists(path))
		{
			try
			{
				foreach (Match item in Regex.Matches(File.ReadAllText(path), "\"path\"\\s+\"([^\"]+)\""))
				{
					string text2 = item.Groups[1].Value.Replace("\\\\", "\\");
					if (Directory.Exists(text2))
					{
						list.Add(text2);
					}
				}
			}
			catch
			{
			}
		}
		string path2 = "appmanifest_" + appId + ".acf";
		foreach (string item2 in list.Distinct<string>(StringComparer.OrdinalIgnoreCase))
		{
			string text3 = Path.Combine(item2, "steamapps", path2);
			if (File.Exists(text3))
			{
				return text3;
			}
		}
		return null;
	}

	public static List<Account> GetAllAccounts()
	{
		HashSet<string> hashSet = new HashSet<string>();
		List<Account> list = new List<Account>();
		string text = FindSteamInstallPath();
		if (string.IsNullOrEmpty(text) || !Directory.Exists(text))
		{
			return list;
		}
		string path = Path.Combine(text, "config", "loginusers.vdf");
		if (File.Exists(path))
		{
			string input = File.ReadAllText(path);
			foreach (Match item in new Regex("\"(\\d+)[\\s\\S]*?\"Timestamp\"\\s+\"(\\d+)\"").Matches(input))
			{
				string value = item.Groups[1].Value;
				string value2 = item.Groups[2].Value;
				if (hashSet.Add(value))
				{
					list.Add(new Account(value, value2));
				}
			}
		}
		using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64).OpenSubKey("SOFTWARE\\Valve\\Steam\\Users");
		if (registryKey != null)
		{
			string[] subKeyNames = registryKey.GetSubKeyNames();
			for (int i = 0; i < subKeyNames.Length; i++)
			{
				if (long.TryParse(subKeyNames[i], out var result))
				{
					string text2 = SteamId.FromSteam32ToSteam64(result);
					if (hashSet.Add(text2))
					{
						list.Add(new Account(text2, "0"));
					}
				}
			}
		}
		string path2 = Path.Combine(text, "userdata");
		if (Directory.Exists(path2))
		{
			foreach (string item2 in Directory.EnumerateDirectories(path2))
			{
				if (long.TryParse(Path.GetFileName(item2), out var result2))
				{
					string text3 = SteamId.FromSteam32ToSteam64(result2);
					if (hashSet.Add(text3))
					{
						list.Add(new Account(text3, "0"));
					}
				}
			}
		}
		return list;
	}

	public static string GetLevelColorHex(int lvl)
	{
		switch (lvl)
		{
		case 0:
		case 1:
		case 2:
		case 3:
		case 4:
		case 5:
		case 6:
		case 7:
		case 8:
		case 9:
			return "#9c9e9c";
		case 10:
		case 11:
		case 12:
		case 13:
		case 14:
		case 15:
		case 16:
		case 17:
		case 18:
		case 19:
			return "#c02942";
		case 20:
		case 21:
		case 22:
		case 23:
		case 24:
		case 25:
		case 26:
		case 27:
		case 28:
		case 29:
			return "#d95b43";
		case 30:
		case 31:
		case 32:
		case 33:
		case 34:
		case 35:
		case 36:
		case 37:
		case 38:
		case 39:
			return "#fecc23";
		case 40:
		case 41:
		case 42:
		case 43:
		case 44:
		case 45:
		case 46:
		case 47:
		case 48:
		case 49:
			return "#467a3c";
		case 50:
		case 51:
		case 52:
		case 53:
		case 54:
		case 55:
		case 56:
		case 57:
		case 58:
		case 59:
			return "#4e8ddb";
		case 60:
		case 61:
		case 62:
		case 63:
		case 64:
		case 65:
		case 66:
		case 67:
		case 68:
		case 69:
			return "#7652c9";
		case 70:
		case 71:
		case 72:
		case 73:
		case 74:
		case 75:
		case 76:
		case 77:
		case 78:
		case 79:
			return "#c252c9";
		case 80:
		case 81:
		case 82:
		case 83:
		case 84:
		case 85:
		case 86:
		case 87:
		case 88:
		case 89:
			return "#542437";
		default:
			return "#997c52";
		}
	}
}
