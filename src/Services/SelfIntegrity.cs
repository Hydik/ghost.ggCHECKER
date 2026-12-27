// ghost.ggCHECKER — Проверка целостности файлов данных и утилит.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace GhostChecker.Services;

/// <summary>
/// Проверка целостности файлов данных и утилит.
/// </summary>
public static class SelfIntegrity
{
	private static readonly Dictionary<string, string> _known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["browserdownloadsview.exe"] = "7034EBFB236C1CDF85CDAC041BC80F6143A55680AF32CC4AF22A3379C9A71B4A",
		["browsinghistoryview.exe"] = "9F65528998B39F2E7239F89A56DED47EA865EEA2D6B82B300CD5DE7E62072CF0",
		["devmanview.exe"] = "269F9C9A117508EB62B1E5C4F0AA5AB75307A36FADEFCA3DACD39C1C9BB56343",
		["easycheatdetector.exe"] = "213CC6B9AE24F32F55BD6B0130D87DF38868FE419E6354EE29167523A66CC2C1",
		["everything.exe"] = "4DBEF2EC558CAFB81C626C1DCC5B818DFB5778922528D4B04E535CADE18BEA55",
		["executedprogramslist.exe"] = "E3AF98717BF1CDA7DC4AACB5B34D111AC237604161CD96F7929EC33F2FF260B6",
		["jumplistsview.exe"] = "E000C782AF989E016EFCEF1664B9D652B0FEE59B011E28154072F7B6001B124D",
		["lastactivityview.exe"] = "B1B7A772C927B4D3E2E4D59BA69E3FE955506FF80CEE0947D54C6B3FABEF6860",
		["muicacheview.exe"] = "02E28FA849121A1FFCE2CCCDFAED4974636253C3A8D5F16207D0FD13C0EA72D5",
		["openedfilesview.exe"] = "BFB1A374772CCCC06440EE3DEF14D6556D3B51C9E6DE95B69917798B235E733B",
		["registryfinder.exe"] = "A6128839289730E45E1AB3412CE546D32E3C1F97D950EF8FABAECD4C362A3096",
		["shellbaganalyzer.exe"] = "C93A0F4C6B5F24EE31CDDB92B0EA3337021B5FB91FAAE8A381D3BD2C9B6ADD54",
		["shellbagsview.exe"] = "624A01ED209F21E55AECD2C81E818401CFAA5CB82AAAF62DE5142FC8F1DEF6F4",
		["systeminformer/peview.exe"] = "52ACBAF304003EFB249FCFC012FF75231685A290BA9367D63598D8BB93A30086",
		["systeminformer/systeminformer.exe"] = "0684D5382C346850EB2378CAAA73606671CA579DDA624C3D4D042AD514A50B32",
		["systeminformer/x86/systeminformer.exe"] = "7DB25C79BB98F9B4BF4FAE722BE6286B0FA3E152CCABD780D4EF1CFDFC04CA69",
		["usbdeview.exe"] = "D9C7C59BBCAEA076172F87C4E6FD042E891306BA08A55A007BB58657818F7902",
		["userassistview.exe"] = "BC11C4150BBC6F8B2CF7BC96BEDBB183C61D53AB8E4052B15D58BAD6B6D1BEFA"
	};

	private static readonly Dictionary<string, string> _knownData = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["database.json"] = "148830B410E150B42EE554CA595AC976F425B6016A0AC251F437B0E6EDF6F0A5",
		["branding.json"] = "7E43E8AE22A5DA6CD0F8EA22BB08FBEC0754098EA68E26EEBC20DC7EE615F49B",
		["banner.png"] = "DE5C49672D5740F53AAB021419F074D87E1F7BDCB71AE6641D4D769C2944CDD9",
		["app.ico"] = "A019E6B2CFBBCFD58016A4D2839DEC6D28A4C83753535B74E5E7772B954AE515"
	};

	public static (List<string> tampered, List<string> missing) Check()
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		string path;
		try
		{
			path = Path.Combine(AppContext.BaseDirectory, "Apps");
		}
		catch
		{
			return (tampered: list, missing: list2);
		}
		foreach (KeyValuePair<string, string> item in _known)
		{
			string text = Path.Combine(path, item.Key.Replace('/', '\\'));
			if (!File.Exists(text))
			{
				list2.Add(text);
			}
			else if (!HashMatches(text, item.Value))
			{
				list.Add(text);
			}
		}
		return (tampered: list, missing: list2);
	}

	public static (List<string> tampered, List<string> missing) CheckData()
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		foreach (KeyValuePair<string, string> knownDatum in _knownData)
		{
			string path = Path.Combine(Config.DataDirectory, knownDatum.Key);
			if (!File.Exists(path))
			{
				list2.Add(knownDatum.Key);
			}
			else if (!HashMatches(path, knownDatum.Value))
			{
				list.Add(knownDatum.Key);
			}
		}
		return (tampered: list, missing: list2);
	}

	public static bool IsIntactTool(string relativeToApps)
	{
		if (string.IsNullOrEmpty(relativeToApps))
		{
			return false;
		}
		string text = relativeToApps.Replace('\\', '/').TrimStart('/');
		if (!_known.TryGetValue(text, out var value))
		{
			return false;
		}
		try
		{
			return HashMatches(Path.Combine(AppContext.BaseDirectory, "Apps", text.Replace('/', '\\')), value);
		}
		catch
		{
			return false;
		}
	}

	public static bool DataIsIntact()
	{
		var (list, list2) = CheckData();
		if (list.Count == 0)
		{
			return list2.Count == 0;
		}
		return false;
	}

	private static bool HashMatches(string path, string expectedHex)
	{
		try
		{
			using FileStream inputStream = File.OpenRead(path);
			using SHA256 sHA = SHA256.Create();
			return Convert.ToHexString(sHA.ComputeHash(inputStream)).Equals(expectedHex, StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}
}
