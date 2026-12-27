// ghost.ggCHECKER — Загрузка таблиц из утилит NirSoft.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Загрузка таблиц из утилит NirSoft.
/// </summary>
public static class NirSoftTables
{
	private static readonly string[] DateFormats = new string[12]
	{
		"dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy H:mm:ss", "d.M.yyyy HH:mm:ss", "d.M.yyyy H:mm:ss", "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy H:mm:ss", "d/M/yyyy HH:mm:ss", "d/M/yyyy H:mm:ss", "M/d/yyyy h:mm:ss tt", "M/d/yyyy hh:mm:ss tt",
		"yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd H:mm:ss"
	};

	public static async Task<List<FoundedUSB>> LoadUsbAsync()
	{
		XDocument xDocument = await AppsLauncher.RunSxmlAsync("USBDeview.exe", "GhostChecker_USB.xml");
		if (xDocument == null)
		{
			return new List<FoundedUSB>();
		}
		List<FoundedUSB> list = new List<FoundedUSB>();
		foreach (XElement item in xDocument.Descendants("item"))
		{
			list.Add(new FoundedUSB
			{
				Device_name = Val(item, "description"),
				Description = Val(item, "device_type"),
				Created_date = NormalizeDate(Val(item, "connect_time"), out var value),
				Last_plug_unplug_date = NormalizeDate(Val(item, "disconnect_time"), out value),
				DriverLetter = Val(item, "drive_letter"),
				Vendorid = Val(item, "vendorid"),
				Productid = Val(item, "productid")
			});
		}
		DateTime value2;
		return list.OrderByDescending((FoundedUSB x) => (!TryParseDate(x.Last_plug_unplug_date, out value2)) ? DateTime.MinValue : value2).ToList();
	}

	public static async Task<List<ActivityItem>> LoadLastActivityAsync()
	{
		XDocument xDocument = await AppsLauncher.RunSxmlAsync("LastActivityView.exe", "GhostChecker_LastActivity.xml");
		if (xDocument == null)
		{
			return new List<ActivityItem>();
		}
		List<ActivityItem> list = new List<ActivityItem>();
		foreach (XElement item2 in xDocument.Descendants("item"))
		{
			string text = Val(item2, "filename");
			string path = Val(item2, "full_path");
			string text2 = Val(item2, "action_time");
			if (string.IsNullOrWhiteSpace(text2))
			{
				text2 = Val(item2, "modified_time");
			}
			if (string.IsNullOrWhiteSpace(text))
			{
				text = Val(item2, "description");
			}
			DateTime value;
			string date = NormalizeDate(text2, out value);
			ActivityItem item = new ActivityItem
			{
				Name = text,
				Path = path,
				Date = date,
				DateValue = value,
				Extension = SafeExtension(path).ToLowerInvariant(),
				Source = "LastActivity"
			};
			RemovablePath.Tag(item);
			list.Add(item);
		}
		return list.OrderByDescending((ActivityItem x) => x.DateValue).ToList();
	}

	public static async Task<List<ActivityItem>> LoadExecutedProgramsAsync()
	{
		XDocument xDocument = await AppsLauncher.RunSxmlAsync("ExecutedProgramsList.exe", "GhostChecker_Executed.xml");
		if (xDocument == null)
		{
			return new List<ActivityItem>();
		}
		List<ActivityItem> list = new List<ActivityItem>();
		foreach (XElement item2 in xDocument.Descendants("item"))
		{
			string text = Val(item2, "executed_file");
			DateTime value;
			string date = NormalizeDate(Val(item2, "last_executed_on"), out value);
			ActivityItem item = new ActivityItem
			{
				Name = Path.GetFileName((text == "—") ? "" : text),
				Path = text,
				Date = date,
				DateValue = value,
				Extension = SafeExtension(text).ToLowerInvariant(),
				Source = "Executed"
			};
			RemovablePath.Tag(item);
			list.Add(item);
		}
		return list.OrderByDescending((ActivityItem x) => x.DateValue).ToList();
	}

	public static async Task<List<ActivityItem>> LoadMergedActivityAsync()
	{
		Task<List<ActivityItem>> lastTask = LoadLastActivityAsync();
		Task<List<ActivityItem>> execTask = LoadExecutedProgramsAsync();
		await Task.WhenAll<List<ActivityItem>>(lastTask, execTask).ConfigureAwait(continueOnCapturedContext: false);
		List<ActivityItem> merged = new List<ActivityItem>();
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		AddRange(await lastTask.ConfigureAwait(continueOnCapturedContext: false));
		AddRange(await execTask.ConfigureAwait(continueOnCapturedContext: false));
		AddRange(await Task.Run(() => UsnJournal.GetRemovableFileEvents()).ConfigureAwait(continueOnCapturedContext: false));
		return merged.OrderByDescending((ActivityItem x) => x.DateValue).ToList();
		void AddRange(IEnumerable<ActivityItem> items)
		{
			foreach (ActivityItem item2 in items ?? Enumerable.Empty<ActivityItem>())
			{
				string item = $"{item2.Path}|{item2.DateValue:O}|{item2.Name}";
				if (seen.Add(item))
				{
					RemovablePath.Tag(item2);
					merged.Add(item2);
				}
			}
		}
	}

	public static async Task<List<RegistryItem>> LoadMuiCacheAsync()
	{
		XDocument xDocument = await AppsLauncher.RunSxmlAsync("MUICacheView.exe", "GhostChecker_MUICache.xml");
		if (xDocument == null)
		{
			return new List<RegistryItem>();
		}
		List<RegistryItem> list = new List<RegistryItem>();
		foreach (XElement item in xDocument.Descendants("item"))
		{
			string name = Val(item, "application_name").Replace(".FriendlyAppName", "");
			string path = Val(item, "application_path").Replace(".ApplicationCompany", "");
			list.Add(new RegistryItem
			{
				Name = name,
				Path = path
			});
		}
		return list;
	}

	private static string Val(XElement el, string tag)
	{
		string text = el.Element(tag)?.Value;
		if (!string.IsNullOrWhiteSpace(text))
		{
			return text.Trim();
		}
		return "—";
	}

	private static string NormalizeDate(string raw, out DateTime value)
	{
		if (TryParseDate(raw, out value))
		{
			return value.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
		}
		value = DateTime.MinValue;
		if (!string.IsNullOrWhiteSpace(raw) && !(raw == "—"))
		{
			return raw.Trim();
		}
		return "—";
	}

	private static bool TryParseDate(string raw, out DateTime value)
	{
		value = DateTime.MinValue;
		if (string.IsNullOrWhiteSpace(raw) || raw == "—")
		{
			return false;
		}
		string s = raw.Trim();
		if (DateTime.TryParseExact(s, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
		{
			return true;
		}
		if (DateTime.TryParseExact(s, DateFormats, CultureInfo.CurrentCulture, DateTimeStyles.None, out value))
		{
			return true;
		}
		if (!DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal, out value))
		{
			return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out value);
		}
		return true;
	}

	private static string SafeExtension(string path)
	{
		if (string.IsNullOrWhiteSpace(path) || path == "—")
		{
			return "";
		}
		try
		{
			return Path.GetExtension(path) ?? "";
		}
		catch
		{
			return "";
		}
	}
}
