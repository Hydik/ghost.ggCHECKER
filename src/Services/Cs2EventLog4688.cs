// ghost.ggCHECKER — Анализ журнала событий Windows 4688 (запуск процессов).

using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Анализ журнала событий Windows 4688 (запуск процессов).
/// </summary>
public static class Cs2EventLog4688
{
	private sealed class ProcEvent
	{
		public DateTime Time;

		public string ProcessName = "";

		public string ProcessPath = "";

		public string ParentName = "";

		public string ParentPath = "";

		public bool Suspicious;

		public string Reason = "";
	}

	private const int EventIdProcessCreate = 4688;

	private static readonly TimeSpan BeforeWindow = TimeSpan.FromMinutes(3.0);

	private static readonly TimeSpan AfterWindow = TimeSpan.FromMinutes(2.0);

	private const int MaxEventsToScan = 1200;

	private const int MaxDetailRows = 40;

	private static readonly string[] BenignParents = new string[9] { "steam.exe", "steamservice.exe", "steamwebhelper.exe", "explorer.exe", "svchost.exe", "services.exe", "csrss.exe", "wininit.exe", "winlogon.exe" };

	private static readonly string[] SuspiciousNameHints = new string[18]
	{
		"inject", "injector", "loader", "cheat", "hack", "spoofer", "mapper", "kdmapper", "vacbypass", "bypass",
		"aimbot", "wallhack", "internal", "external", "dma", "faceitbypass", "hvci", "manualmap"
	};

	private static readonly HashSet<string> NoiseNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"conhost.exe", "runtimebroker.exe", "searchhost.exe", "shellexperiencehost.exe", "startmenuexperiencehost.exe", "textinputhost.exe", "dllhost.exe", "backgroundtaskhost.exe", "applicationframehost.exe", "systemsettings.exe",
		"taskhostw.exe", "sihost.exe", "ctfmon.exe", "fontdrvhost.exe", "dwm.exe", "smartscreen.exe", "securityhealthservice.exe"
	};

	private const string ReasonCheatDb = "из базы читов";

	public static void Check(List<TraceSignal> list, CheatDatabase db = null)
	{
		List<ProcEvent> list2;
		try
		{
			list2 = ReadRecentProcessCreates();
		}
		catch (EventLogException)
		{
			list.Add(Info("CS2 · Event Log 4688 недоступен", "Нет доступа к журналу Security (нужны права администратора) или журнал отключён."));
			return;
		}
		catch (UnauthorizedAccessException)
		{
			list.Add(Info("CS2 · Event Log 4688 недоступен", "Запустите от администратора, чтобы читать события создания процессов (4688)."));
			return;
		}
		catch
		{
			list.Add(Info("CS2 · Event Log 4688 недоступен", "Не удалось прочитать журнал Security. Проверьте права и политику аудита."));
			return;
		}
		if (list2.Count == 0)
		{
			list.Add(Info("CS2 · аудит процессов (4688) пуст", "В журнале Security нет событий создания процессов. Обычно аудит Process Creation выключен — включите его, чтобы видеть лоадеры вокруг CS2."));
			return;
		}
		ProcEvent cs2 = list2.FirstOrDefault(IsCs2);
		if (cs2 == null)
		{
			list.Add(Info("CS2 · запуск не найден в 4688", $"Просмотрено событий создания процессов: {list2.Count}. cs2.exe среди них нет (игра не запускалась недавно или события уже вытеснены из журнала)."));
			return;
		}
		DateTime from = cs2.Time - BeforeWindow;
		DateTime to = cs2.Time + AfterWindow;
		List<ProcEvent> list3 = (from e in list2
			where e.Time >= @from && e.Time <= to
			orderby e.Time
			select e).ToList();
		foreach (ProcEvent item in list3)
		{
			Classify(item, cs2, db);
		}
		string text = (string.IsNullOrWhiteSpace(cs2.ParentName) ? "—" : cs2.ParentName);
		bool flag = !string.IsNullOrWhiteSpace(cs2.ParentName) && !BenignParents.Any((string p) => string.Equals(p, cs2.ParentName, StringComparison.OrdinalIgnoreCase));
		if (flag)
		{
			cs2.Suspicious = true;
			cs2.Reason = "необычный родитель";
		}
		List<MissingRunItem> items = (from e in list3.Where((ProcEvent e) => !NoiseNames.Contains(e.ProcessName)).Take(40)
			select ToRow(e, cs2.Time)).ToList();
		List<MissingRunItem> list4 = (from g in (from e in list3
				where e.Suspicious
				select ToRow(e, cs2.Time)).GroupBy<MissingRunItem, string>((MissingRunItem r) => r.Name + "|" + r.Path + "|" + r.LastRun, StringComparer.OrdinalIgnoreCase)
			select g.First()).ToList();
		list.Add(new TraceSignal
		{
			Level = "info",
			Title = "CS2 · последний запуск (Event Log 4688)",
			Detail = $"cs2.exe: {cs2.Time:dd.MM.yyyy HH:mm:ss}, родитель: {text}. Окно −{BeforeWindow.TotalMinutes:0}/+{AfterWindow.TotalMinutes:0} мин — процессов рядом: {list3.Count}.",
			Items = items,
			DetailCols = new string[5] { "Процесс", "Путь", "Время", "Родитель", "Метка" },
			SortPaths = new string[5] { null, null, "LastRunSort", null, null }
		});
		if (list4.Count > 0)
		{
			bool flag2 = list3.Any((ProcEvent e) => e.Suspicious && e.Reason == "из базы читов");
			list.Add(new TraceSignal
			{
				Level = ((flag || flag2) ? "alert" : "warn"),
				Title = "CS2 · подозрительные процессы около запуска",
				Detail = (flag2 ? "Рядом с запуском CS2 запускалась программа из базы читов — проверьте список." : (flag ? ("Родитель CS2 необычный (" + text + "). Рядом с запуском игры замечены потенциальные лоадеры/инжекторы — проверьте список.") : "Рядом с запуском CS2 замечены процессы из временных/пользовательских папок или с именами, похожими на лоадер/инжектор.")),
				Items = list4,
				DetailCols = new string[5] { "Процесс", "Путь", "Время", "Родитель", "Причина" },
				SortPaths = new string[5] { null, null, "LastRunSort", null, null }
			});
		}
	}

	private static TraceSignal Info(string title, string detail)
	{
		return new TraceSignal
		{
			Level = "info",
			Title = title,
			Detail = detail
		};
	}

	private static MissingRunItem ToRow(ProcEvent e, DateTime cs2Time)
	{
		string text = (IsCs2(e) ? "CS2" : ((e.Time < cs2Time) ? "до" : ((!(e.Time > cs2Time)) ? "CS2" : "после")));
		string extra = (string.IsNullOrEmpty(e.Reason) ? text : (text + " · " + e.Reason));
		return new MissingRunItem
		{
			Name = (string.IsNullOrWhiteSpace(e.ProcessName) ? FileNameOf(e.ProcessPath) : e.ProcessName),
			Path = e.ProcessPath,
			LastRun = e.Time.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture),
			LastRunSort = e.Time,
			Extra1 = (string.IsNullOrWhiteSpace(e.ParentName) ? e.ParentPath : e.ParentName),
			Extra2 = extra
		};
	}

	private static List<ProcEvent> ReadRecentProcessCreates()
	{
		List<ProcEvent> list = new List<ProcEvent>();
		using EventLogReader eventLogReader = new EventLogReader(new EventLogQuery("Security", PathType.LogName, "*[System[(EventID=" + 4688 + ")]]")
		{
			ReverseDirection = true
		});
		for (int i = 0; i < 1200; i++)
		{
			EventRecord eventRecord = eventLogReader.ReadEvent();
			if (eventRecord == null)
			{
				break;
			}
			using (eventRecord)
			{
				ProcEvent procEvent = Parse(eventRecord);
				if (procEvent != null)
				{
					list.Add(procEvent);
				}
			}
		}
		return list;
	}

	private static ProcEvent Parse(EventRecord record)
	{
		try
		{
			IList<EventProperty> props = record.Properties;
			if (props == null || props.Count == 0)
			{
				return null;
			}
			string text = At(5);
			string text2 = ((props.Count > 13) ? At(13) : "");
			if (string.IsNullOrWhiteSpace(text) || text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) < 0)
			{
				List<string> list = new List<string>();
				for (int i = 0; i < props.Count; i++)
				{
					string text3 = At(i);
					if (text3.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) >= 0 && text3.IndexOf('\\') >= 0)
					{
						list.Add(text3);
					}
				}
				if (list.Count == 0)
				{
					return null;
				}
				text = list[0];
				if (string.IsNullOrWhiteSpace(text2) && list.Count > 1)
				{
					text2 = list[1];
				}
			}
			return new ProcEvent
			{
				Time = (record.TimeCreated?.ToLocalTime() ?? DateTime.MinValue),
				ProcessPath = text,
				ProcessName = FileNameOf(text),
				ParentPath = text2,
				ParentName = FileNameOf(text2)
			};
			string At(int num)
			{
				if (num >= 0 && num < props.Count)
				{
					return props[num]?.Value?.ToString()?.Trim().Trim('"') ?? "";
				}
				return "";
			}
		}
		catch
		{
			return null;
		}
	}

	private static bool IsCs2(ProcEvent e)
	{
		if (!string.Equals(e.ProcessName, "cs2.exe", StringComparison.OrdinalIgnoreCase))
		{
			return e.ProcessPath.EndsWith("\\cs2.exe", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static void Classify(ProcEvent e, ProcEvent cs2, CheatDatabase db)
	{
		if (IsCs2(e))
		{
			e.Reason = "";
			return;
		}
		string name = (e.ProcessName ?? "").ToLowerInvariant();
		string text = (e.ProcessPath ?? "").Replace('/', '\\').ToLowerInvariant();
		if (db != null && !string.IsNullOrEmpty(e.ProcessName) && db.NameLooksLikeCheat(e.ProcessName, out var _))
		{
			e.Suspicious = true;
			e.Reason = "из базы читов";
		}
		else if (SuspiciousNameHints.Any((string h) => name.Contains(h)))
		{
			e.Suspicious = true;
			e.Reason = "подозрительное имя";
		}
		else if ((text.Contains("\\temp\\") || text.Contains("\\downloads\\") || text.Contains("\\desktop\\") || text.Contains("\\appdata\\local\\temp\\") || (text.Contains("\\users\\") && text.Contains("\\appdata\\") && !text.Contains("\\microsoft\\") && !text.Contains("\\discord\\") && !text.Contains("\\steam\\"))) && text.EndsWith(".exe", StringComparison.Ordinal) && !text.Contains("\\obs-studio\\") && !text.Contains("\\steam\\") && !text.Contains("\\discord\\") && !text.Contains("\\nvidia\\") && !text.Contains("\\windowsapps\\") && !text.Contains("\\program files"))
		{
			e.Suspicious = true;
			e.Reason = "из temp/user";
		}
		else if (!string.IsNullOrWhiteSpace(cs2.ParentName) && string.Equals(e.ProcessName, cs2.ParentName, StringComparison.OrdinalIgnoreCase) && !BenignParents.Any((string p) => string.Equals(p, cs2.ParentName, StringComparison.OrdinalIgnoreCase)))
		{
			e.Suspicious = true;
			e.Reason = "родитель CS2";
		}
	}

	private static string FileNameOf(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return "";
		}
		try
		{
			return Path.GetFileName(path.Trim().Trim('"'));
		}
		catch
		{
			return path;
		}
	}
}
