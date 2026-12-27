// ghost.ggCHECKER — Дополнительные проверки следов.

using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using GhostChecker.Models;
using Microsoft.Win32;

namespace GhostChecker.Services;

/// <summary>
/// Дополнительные проверки следов.
/// </summary>
public static class ExtraTraceChecks
{
	private sealed class HwMarker
	{
		public string Prefix;

		public string Label;

		public bool Dma;
	}

	private static readonly string[] CheatThreatMarkers = new string[10] { "hacktool", "gamehack", "cheat", "injector", "kdmapper", "vulndriver", "vulnerabledriver", "trainer", "aimbot", "wallhack" };

	private static readonly HwMarker[] HwMarkers = new HwMarker[7]
	{
		new HwMarker
		{
			Prefix = "PCI\\VEN_10EE",
			Label = "FPGA Xilinx — так определяются DMA-карты для читов",
			Dma = true
		},
		new HwMarker
		{
			Prefix = "VID_2341",
			Label = "Arduino"
		},
		new HwMarker
		{
			Prefix = "VID_2A03",
			Label = "Arduino"
		},
		new HwMarker
		{
			Prefix = "VID_1B4F",
			Label = "SparkFun (ATmega32u4)"
		},
		new HwMarker
		{
			Prefix = "VID_239A",
			Label = "Adafruit"
		},
		new HwMarker
		{
			Prefix = "VID_16C0",
			Label = "Teensy / V-USB"
		},
		new HwMarker
		{
			Prefix = "VID_1A86",
			Label = "WCH CH340/CH9329 — USB-мост, CH9329 умеет эмулировать мышь"
		}
	};

	private const int SQLITE_OPEN_READWRITE = 2;

	private const int SQLITE_ROW = 100;

	private static readonly HashSet<string> ForumDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "unknowncheats.me", "mpgh.net", "elitepvpers.com", "hackvshack.net" };

	private static readonly HashSet<string> LegitSites = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "csnades.gg" };

	public static void Run(List<TraceSignal> list, CheatDatabase db)
	{
		try
		{
			CheckDefenderDetections(list, db);
		}
		catch
		{
		}
		try
		{
			CheckCheatHardware(list);
		}
		catch
		{
		}
		try
		{
			CheckRecentFiles(list, db);
		}
		catch
		{
		}
		try
		{
			CheckBrowserHistory(list, db);
		}
		catch
		{
		}
	}

	private static void CheckDefenderDetections(List<TraceSignal> list, CheatDatabase db)
	{
		EventLogQuery eventQuery = new EventLogQuery("Microsoft-Windows-Windows Defender/Operational", PathType.LogName, "*[System[(EventID=1116 or EventID=1117)]]")
		{
			ReverseDirection = true
		};
		List<MissingRunItem> list2 = new List<MissingRunItem>();
		List<MissingRunItem> list3 = new List<MissingRunItem>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		using (EventLogReader eventLogReader = new EventLogReader(eventQuery))
		{
			for (int i = 0; i < 1500; i++)
			{
				using EventRecord eventRecord = eventLogReader.ReadEvent();
				if (eventRecord == null)
				{
					break;
				}
				Dictionary<string, string> dictionary = EventData(eventRecord);
				dictionary.TryGetValue("Threat Name", out var value);
				dictionary.TryGetValue("Path", out var value2);
				dictionary.TryGetValue("Action Name", out var value3);
				if (value == null)
				{
					value = "";
				}
				List<string> source = DefenderPaths(value2);
				string text = source.FirstOrDefault() ?? value2 ?? "";
				if (hashSet.Add(value + "|" + text))
				{
					string lowThreat = value.ToLowerInvariant();
					bool num = CheatThreatMarkers.Any((string m) => lowThreat.Contains(m));
					bool exact;
					bool flag = db != null && source.Any((string f) => db.NameLooksLikeCheat(Path.GetFileName(f), out exact));
					DateTime lastRunSort = eventRecord.TimeCreated ?? DateTime.MinValue;
					MissingRunItem item = new MissingRunItem
					{
						Name = value,
						Path = text,
						LastRun = ((lastRunSort.Year > 1990) ? lastRunSort.ToString("dd.MM.yyyy HH:mm") : ""),
						LastRunSort = lastRunSort,
						Extra1 = ((!string.IsNullOrEmpty(value3)) ? value3 : ((eventRecord.Id == 1116) ? "обнаружено" : "")),
						Extra2 = (SafeExists(text) ? "на диске" : "нет на диске")
					};
					if (num || flag)
					{
						list2.Add(item);
					}
					else if (list3.Count < 30)
					{
						list3.Add(item);
					}
				}
				continue;
			}
		}
		string[] detailCols = new string[5] { "Угроза", "Файл", "Когда", "Действие", "Статус файла" };
		string[] sortPaths = new string[5] { null, null, "LastRunSort", null, null };
		if (list2.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "alert",
				Title = "Windows Defender обнаруживал читы / инжекторы",
				Items = list2,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = "В истории Defender есть срабатывания на хак-инструменты или файлы из базы читов: " + string.Join(", ", from missingRunItem in list2.Take(5)
					select missingRunItem.Name) + ". Запись остаётся, даже если файл удалили, а папку потом добавили в исключения."
			});
		}
		if (list3.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "info",
				Title = "Другие обнаружения Windows Defender",
				Items = list3,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = $"Defender находил угрозы, не похожие на читы ({list3.Count}). Посмотрите пути — лоадеры иногда детектятся как обычные трояны."
			});
		}
	}

	private static Dictionary<string, string> EventData(EventRecord record)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			foreach (XElement item in from e in XDocument.Parse(record.ToXml()).Descendants()
				where e.Name.LocalName == "Data"
				select e)
			{
				string text = item.Attribute("Name")?.Value;
				if (!string.IsNullOrEmpty(text))
				{
					dictionary[text] = item.Value ?? "";
				}
			}
		}
		catch
		{
		}
		return dictionary;
	}

	private static List<string> DefenderPaths(string raw)
	{
		List<string> list = new List<string>();
		if (string.IsNullOrEmpty(raw))
		{
			return list;
		}
		string[] array = raw.Split(';');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			int num = text.IndexOf(":_", StringComparison.Ordinal);
			if (num <= 0)
			{
				continue;
			}
			string text2 = text.Substring(0, num).ToLowerInvariant();
			if (text2 == "file" || text2 == "containerfile")
			{
				string text3 = text.Substring(num + 2).Trim();
				int num2 = text3.IndexOf("->", StringComparison.Ordinal);
				if (num2 > 0)
				{
					text3 = text3.Substring(0, num2);
				}
				if (text3.Length > 0)
				{
					list.Add(text3);
				}
			}
		}
		return list;
	}

	private static HwMarker MatchHw(string deviceId)
	{
		if (string.IsNullOrEmpty(deviceId))
		{
			return null;
		}
		string text = deviceId.ToUpperInvariant();
		HwMarker[] hwMarkers = HwMarkers;
		foreach (HwMarker hwMarker in hwMarkers)
		{
			if (hwMarker.Dma ? text.StartsWith(hwMarker.Prefix, StringComparison.Ordinal) : text.Contains("\\" + hwMarker.Prefix))
			{
				return hwMarker;
			}
		}
		return null;
	}

	private static void CheckCheatHardware(List<TraceSignal> list)
	{
		List<MissingRunItem> list2 = new List<MissingRunItem>();
		List<MissingRunItem> list3 = new List<MissingRunItem>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT Name, PNPDeviceID, PNPClass FROM Win32_PnPEntity");
			foreach (ManagementBaseObject item4 in managementObjectSearcher.Get())
			{
				string text = item4["PNPDeviceID"]?.ToString() ?? "";
				HwMarker hwMarker = MatchHw(text);
				if (hwMarker != null)
				{
					string text2 = item4["PNPClass"]?.ToString() ?? "";
					string name = item4["Name"]?.ToString() ?? text;
					string item = VidPid(text);
					hashSet.Add(item);
					bool flag = text2.Equals("Mouse", StringComparison.OrdinalIgnoreCase);
					bool flag2 = flag || text2.Equals("Keyboard", StringComparison.OrdinalIgnoreCase) || text.StartsWith("HID\\", StringComparison.OrdinalIgnoreCase);
					MissingRunItem item2 = new MissingRunItem
					{
						Name = name,
						Path = text,
						LastRun = "подключено сейчас",
						Extra1 = hwMarker.Label,
						Extra2 = (flag ? "представилось мышью" : (flag2 ? "представилось HID-устройством" : text2))
					};
					if (hwMarker.Dma || flag)
					{
						list2.Add(item2);
					}
					else
					{
						list3.Add(item2);
					}
				}
			}
		}
		catch
		{
		}
		string[] array = new string[3] { "USB", "HID", "PCI" };
		foreach (string text3 in array)
		{
			try
			{
				using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey("SYSTEM\\CurrentControlSet\\Enum\\" + text3);
				if (registryKey == null)
				{
					continue;
				}
				string[] subKeyNames = registryKey.GetSubKeyNames();
				foreach (string text4 in subKeyNames)
				{
					string text5 = text3 + "\\" + text4;
					HwMarker hwMarker2 = MatchHw(text5);
					if (hwMarker2 != null && hashSet.Add(VidPid(text5)))
					{
						MissingRunItem item3 = new MissingRunItem
						{
							Name = hwMarker2.Label,
							Path = text5,
							LastRun = "подключалось ранее",
							Extra1 = hwMarker2.Label,
							Extra2 = "сейчас не подключено"
						};
						if (hwMarker2.Dma)
						{
							list2.Add(item3);
						}
						else
						{
							list3.Add(item3);
						}
					}
				}
			}
			catch
			{
			}
		}
		string[] detailCols = new string[5] { "Устройство", "ID", "Когда", "Что это", "Примечание" };
		if (list2.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "alert",
				Title = "Железо для читов: DMA-карта или эмулятор мыши",
				Items = list2,
				DetailCols = detailCols,
				Detail = "Найдено оборудование, которым пользуются аппаратные читы: FPGA-плата (DMA-чит читает память игры с другого ПК) или микроконтроллер, выдающий себя за мышь (аппаратный аимбот / KMBox). Программно такие читы не видны — важен сам факт устройства."
			});
		}
		if (list3.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "warn",
				Title = "Микроконтроллеры / USB-мосты (Arduino, CH340…)",
				Items = list3,
				DetailCols = detailCols,
				Detail = "Подключались платы-микроконтроллеры или USB-мосты. Это бывает у любителей электроники и в 3D-принтерах, но на таких же платах собирают аппаратные аимботы. Уточните, что это за устройство."
			});
		}
	}

	private static string VidPid(string deviceId)
	{
		string[] array = (deviceId ?? "").Split('\\');
		if (array.Length < 2)
		{
			return (deviceId ?? "").ToUpperInvariant();
		}
		return array[1].ToUpperInvariant();
	}

	private static void CheckRecentFiles(List<TraceSignal> list, CheatDatabase db)
	{
		if (db == null || db.LoadFailed)
		{
			return;
		}
		List<MissingRunItem> list2 = new List<MissingRunItem>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
		bool exact;
		if (!string.IsNullOrEmpty(folderPath) && Directory.Exists(folderPath))
		{
			foreach (string item in Directory.EnumerateFiles(folderPath, "*.lnk"))
			{
				string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(item);
				if (!string.IsNullOrEmpty(fileNameWithoutExtension) && db.NameLooksLikeCheat(fileNameWithoutExtension, out exact) && hashSet.Add(fileNameWithoutExtension))
				{
					DateTime lastRunSort = SafeWriteTime(item);
					list2.Add(new MissingRunItem
					{
						Name = fileNameWithoutExtension,
						Path = item,
						LastRun = ((lastRunSort.Year > 1990) ? lastRunSort.ToString("dd.MM.yyyy HH:mm") : ""),
						LastRunSort = lastRunSort,
						Extra1 = "ярлык в «Недавних»"
					});
				}
			}
		}
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\RecentDocs");
			if (registryKey != null)
			{
				string[] valueNames = registryKey.GetValueNames();
				foreach (string text in valueNames)
				{
					if (registryKey.GetValue(text) is byte[] array && !(text == "MRUListEx"))
					{
						int j;
						for (j = 0; j + 1 < array.Length && (array[j] != 0 || array[j + 1] != 0); j += 2)
						{
						}
						string text2 = Encoding.Unicode.GetString(array, 0, j);
						if (!string.IsNullOrEmpty(text2) && db.NameLooksLikeCheat(text2, out exact) && hashSet.Add(text2))
						{
							list2.Add(new MissingRunItem
							{
								Name = text2,
								Path = "HKCU\\...\\Explorer\\RecentDocs",
								Extra1 = "реестр RecentDocs",
								RegKey = "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\RecentDocs"
							});
						}
					}
				}
			}
		}
		catch
		{
		}
		if (list2.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "alert",
				Title = "Открывались файлы из базы читов (недавние документы)",
				Items = list2,
				DetailCols = new string[5] { "Файл", "Где найдено", "Когда", "Источник", null },
				SortPaths = new string[5] { null, null, "LastRunSort", null, null },
				Detail = "В списке недавно открытых файлов есть имена из базы читов: " + string.Join(", ", from missingRunItem in list2.Take(6)
					select missingRunItem.Name) + ". Запись остаётся после удаления самого файла."
			});
		}
	}

	[DllImport("winsqlite3.dll")]
	private static extern int sqlite3_open_v2(byte[] filename, out nint db, int flags, nint vfs);

	[DllImport("winsqlite3.dll")]
	private static extern int sqlite3_prepare_v2(nint db, byte[] sql, int nByte, out nint stmt, nint tail);

	[DllImport("winsqlite3.dll")]
	private static extern int sqlite3_step(nint stmt);

	[DllImport("winsqlite3.dll")]
	private static extern nint sqlite3_column_text(nint stmt, int col);

	[DllImport("winsqlite3.dll")]
	private static extern long sqlite3_column_int64(nint stmt, int col);

	[DllImport("winsqlite3.dll")]
	private static extern int sqlite3_finalize(nint stmt);

	[DllImport("winsqlite3.dll")]
	private static extern int sqlite3_close(nint db);

	private static void CheckBrowserHistory(List<TraceSignal> list, CheatDatabase db)
	{
		if (db == null || db.LoadFailed)
		{
			return;
		}
		List<string> domains = (from d in db.CheatDomainKeywords
			where !string.IsNullOrWhiteSpace(d)
			select d.Trim().ToLowerInvariant() into d
			where !LegitSites.Contains(d)
			select d).ToList();
		List<MissingRunItem> vendorHits = new List<MissingRunItem>();
		List<MissingRunItem> forumHits = new List<MissingRunItem>();
		List<MissingRunItem> downloadHits = new List<MissingRunItem>();
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string text = Path.Combine(Path.GetTempPath(), "ghostgg_hist_" + Guid.NewGuid().ToString("N").Substring(0, 8));
		try
		{
			Directory.CreateDirectory(text);
			int num = 0;
			foreach (var item4 in HistoryFiles())
			{
				string browser = item4.browser;
				string item = item4.path;
				bool item2 = item4.firefox;
				string text2 = Path.Combine(text, num++ + ".db");
				if (!CopyLocked(item, text2))
				{
					continue;
				}
				if (item2)
				{
					ReadRows(text2, "SELECT url, last_visit_date FROM moz_places WHERE last_visit_date IS NOT NULL", delegate(string url, long t)
					{
						AddVisit(browser, url, UnixMicros(t));
					});
					continue;
				}
				ReadRows(text2, "SELECT url, last_visit_time FROM urls", delegate(string url, long t)
				{
					AddVisit(browser, url, WebkitMicros(t));
				});
				ReadRows(text2, "SELECT target_path, start_time, tab_url FROM downloads", delegate(string target, long t, string tabUrl)
				{
					string text3 = SafeFileName(target);
					string host = Host(tabUrl);
					bool exact;
					bool num2 = !string.IsNullOrEmpty(text3) && db.NameLooksLikeCheat(text3, out exact);
					string text4 = MatchDomain(host, tabUrl, domains);
					if ((num2 || text4 != null) && seen.Add("dl|" + target))
					{
						DateTime lastRunSort = WebkitMicros(t);
						downloadHits.Add(new MissingRunItem
						{
							Name = (string.IsNullOrEmpty(text3) ? target : text3),
							Path = target,
							LastRun = ((lastRunSort.Year > 1990) ? lastRunSort.ToString("dd.MM.yyyy HH:mm") : ""),
							LastRunSort = lastRunSort,
							Extra1 = browser,
							Extra2 = (SafeExists(target) ? "на диске" : "нет на диске")
						});
					}
				});
			}
		}
		catch
		{
		}
		finally
		{
			try
			{
				Directory.Delete(text, recursive: true);
			}
			catch
			{
			}
		}
		string[] detailCols = new string[5] { "Сайт", "Адрес", "Последнее посещение", "Браузер", null };
		string[] sortPaths = new string[5] { null, null, "LastRunSort", null, null };
		if (downloadHits.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "alert",
				Title = "Скачивались файлы читов (история загрузок браузера)",
				Items = downloadHits,
				DetailCols = new string[5] { "Файл", "Куда сохранён", "Когда", "Браузер", "Статус файла" },
				SortPaths = sortPaths,
				Detail = "В истории загрузок есть файлы из базы читов или скачанные с сайтов читов: " + string.Join(", ", from i in downloadHits.Take(6)
					select i.Name) + "."
			});
		}
		if (vendorHits.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "alert",
				Title = "Посещались сайты читов (история браузера)",
				Items = vendorHits,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = "В истории браузера есть сайты продавцов/разработчиков читов: " + string.Join(", ", vendorHits.Select((MissingRunItem i) => i.Name).Distinct<string>(StringComparer.OrdinalIgnoreCase).Take(6)) + "."
			});
		}
		if (forumHits.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "warn",
				Title = "Посещались чит-форумы",
				Items = forumHits,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = "В истории браузера есть форумы про читы: " + string.Join(", ", forumHits.Select((MissingRunItem i) => i.Name).Distinct<string>(StringComparer.OrdinalIgnoreCase).Take(6)) + ". Само по себе не доказательство — смотрите вместе с остальными уликами."
			});
		}
		void AddVisit(string text4, string url, DateTime when)
		{
			string text3 = MatchDomain(Host(url), url, domains);
			if (text3 != null && seen.Add(text4 + "|" + text3))
			{
				MissingRunItem item3 = new MissingRunItem
				{
					Name = text3,
					Path = ((url.Length > 200) ? url.Substring(0, 200) : url),
					LastRun = ((when.Year > 1990) ? when.ToString("dd.MM.yyyy HH:mm") : ""),
					LastRunSort = when,
					Extra1 = text4
				};
				if (ForumDomains.Contains(text3))
				{
					forumHits.Add(item3);
				}
				else
				{
					vendorHits.Add(item3);
				}
			}
		}
	}

	private static string MatchDomain(string host, string url, List<string> domains)
	{
		string text = (url ?? "").ToLowerInvariant();
		foreach (string domain in domains)
		{
			if (domain.Contains('/'))
			{
				if (text.Contains(domain))
				{
					return domain;
				}
			}
			else if (!string.IsNullOrEmpty(host) && (host == domain || host.EndsWith("." + domain, StringComparison.Ordinal)))
			{
				return domain;
			}
		}
		return null;
	}

	private static string Host(string url)
	{
		try
		{
			if (!string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out Uri result))
			{
				return result.Host.ToLowerInvariant();
			}
		}
		catch
		{
		}
		return "";
	}

	private static IEnumerable<(string browser, string path, bool firefox)> HistoryFiles()
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		(string, string)[] array = new(string, string)[6]
		{
			("Chrome", Path.Combine(folderPath, "Google", "Chrome", "User Data")),
			("Edge", Path.Combine(folderPath, "Microsoft", "Edge", "User Data")),
			("Яндекс", Path.Combine(folderPath, "Yandex", "YandexBrowser", "User Data")),
			("Brave", Path.Combine(folderPath, "BraveSoftware", "Brave-Browser", "User Data")),
			("Vivaldi", Path.Combine(folderPath, "Vivaldi", "User Data")),
			("Chromium", Path.Combine(folderPath, "Chromium", "User Data"))
		};
		(string name, string dir)[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			var (name, text) = array2[i];
			if (!Directory.Exists(text))
			{
				continue;
			}
			foreach (string item in SafeDirs(text))
			{
				string fileName = Path.GetFileName(item);
				if (fileName.Equals("Default", StringComparison.OrdinalIgnoreCase) || fileName.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase))
				{
					string text2 = Path.Combine(item, "History");
					if (File.Exists(text2))
					{
						yield return (browser: name, path: text2, firefox: false);
					}
				}
			}
		}
		array2 = new(string, string)[2]
		{
			("Opera", Path.Combine(roaming, "Opera Software", "Opera Stable")),
			("Opera GX", Path.Combine(roaming, "Opera Software", "Opera GX Stable"))
		};
		for (int i = 0; i < array2.Length; i++)
		{
			(string, string) tuple2 = array2[i];
			string name = tuple2.Item1;
			string dir = tuple2.Item2;
			string text3 = Path.Combine(dir, "History");
			if (File.Exists(text3))
			{
				yield return (browser: name, path: text3, firefox: false);
			}
			string text4 = Path.Combine(dir, "Default", "History");
			if (File.Exists(text4))
			{
				yield return (browser: name, path: text4, firefox: false);
			}
		}
		string text5 = Path.Combine(roaming, "Mozilla", "Firefox", "Profiles");
		if (!Directory.Exists(text5))
		{
			yield break;
		}
		foreach (string item2 in SafeDirs(text5))
		{
			string text6 = Path.Combine(item2, "places.sqlite");
			if (File.Exists(text6))
			{
				yield return (browser: "Firefox", path: text6, firefox: true);
			}
		}
	}

	private static IEnumerable<string> SafeDirs(string dir)
	{
		try
		{
			return Directory.GetDirectories(dir);
		}
		catch
		{
			return Array.Empty<string>();
		}
	}

	private static bool CopyLocked(string src, string dst)
	{
		try
		{
			CopyShared(src, dst);
			string[] array = new string[2] { "-wal", "-journal" };
			foreach (string text in array)
			{
				if (File.Exists(src + text))
				{
					try
					{
						CopyShared(src + text, dst + text);
					}
					catch
					{
					}
				}
			}
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static void CopyShared(string src, string dst)
	{
		using FileStream fileStream = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		using FileStream destination = new FileStream(dst, FileMode.Create, FileAccess.Write);
		fileStream.CopyTo(destination);
	}

	private static void ReadRows(string dbPath, string sql, Action<string, long> onRow)
	{
		Query(dbPath, sql, delegate(nint stmt)
		{
			onRow(ColumnText(stmt, 0), sqlite3_column_int64(stmt, 1));
		});
	}

	private static void ReadRows(string dbPath, string sql, Action<string, long, string> onRow)
	{
		Query(dbPath, sql, delegate(nint stmt)
		{
			onRow(ColumnText(stmt, 0), sqlite3_column_int64(stmt, 1), ColumnText(stmt, 2));
		});
	}

	private static void Query(string dbPath, string sql, Action<nint> onRow)
	{
		nint db = IntPtr.Zero;
		nint stmt = IntPtr.Zero;
		try
		{
			if (sqlite3_open_v2(Utf8z(dbPath), out db, 2, IntPtr.Zero) != 0 || sqlite3_prepare_v2(db, Utf8z(sql), -1, out stmt, IntPtr.Zero) != 0)
			{
				return;
			}
			int num = 0;
			while (num++ < 500000 && sqlite3_step(stmt) == 100)
			{
				try
				{
					onRow(stmt);
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		finally
		{
			if (stmt != IntPtr.Zero)
			{
				sqlite3_finalize(stmt);
			}
			if (db != IntPtr.Zero)
			{
				sqlite3_close(db);
			}
		}
	}

	private static string ColumnText(nint stmt, int col)
	{
		nint num = sqlite3_column_text(stmt, col);
		object obj;
		if (num != IntPtr.Zero)
		{
			obj = Marshal.PtrToStringUTF8(num);
			if (obj == null)
			{
				return "";
			}
		}
		else
		{
			obj = "";
		}
		return (string)obj;
	}

	private static byte[] Utf8z(string s)
	{
		return Encoding.UTF8.GetBytes(s + "\0");
	}

	private static DateTime WebkitMicros(long v)
	{
		try
		{
			return (v <= 0) ? DateTime.MinValue : DateTime.FromFileTimeUtc(v * 10).ToLocalTime();
		}
		catch
		{
			return DateTime.MinValue;
		}
	}

	private static DateTime UnixMicros(long v)
	{
		try
		{
			return (v <= 0) ? DateTime.MinValue : DateTimeOffset.FromUnixTimeMilliseconds(v / 1000).LocalDateTime;
		}
		catch
		{
			return DateTime.MinValue;
		}
	}

	private static string SafeFileName(string path)
	{
		try
		{
			return Path.GetFileName(path ?? "") ?? "";
		}
		catch
		{
			return "";
		}
	}

	private static bool SafeExists(string path)
	{
		try
		{
			return !string.IsNullOrEmpty(path) && path.Length > 2 && path[1] == ':' && File.Exists(path);
		}
		catch
		{
			return false;
		}
	}

	private static DateTime SafeWriteTime(string path)
	{
		try
		{
			return File.GetLastWriteTime(path);
		}
		catch
		{
			return DateTime.MinValue;
		}
	}
}
