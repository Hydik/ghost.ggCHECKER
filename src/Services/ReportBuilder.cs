// ghost.ggCHECKER — Формирование текстового отчёта.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GhostChecker.Models;
using Newtonsoft.Json;

namespace GhostChecker.Services;

/// <summary>
/// Формирование текстового отчёта.
/// </summary>
public static class ReportBuilder
{
	public static async Task<string> BuildAsync(ApiClient api, CheatDatabase db, ProjectInfo pi, List<SteamAccount> accounts, IEnumerable<FoundedFile> searchResults)
	{
		List<TraceSignal> traces = await Task.Run(() => CleanupDetector.Run(db));
		List<ProcessItem> item = (await Task.Run(() => ProcessScanner.Scan(db))).Item1;
		List<object> list = new List<object>();
		foreach (SteamAccount item2 in accounts ?? new List<SteamAccount>())
		{
			list.Add(new
			{
				nick = item2.Nickname,
				steamid = item2.SteamID64,
				vac = item2.Vac_Ban
			});
		}
		var list2 = (searchResults ?? Enumerable.Empty<FoundedFile>()).Select((FoundedFile f) => new
		{
			name = f.Name,
			cheat = f.CheatName,
			type = f.Type,
			size = f.Weight,
			modified = f.LastChange,
			path = f.Path,
			severity = f.Severity,
			severityLabel = f.SeverityLabel,
			source = f.Source
		}).ToList();
		return JsonConvert.SerializeObject(new Dictionary<string, object>
		{
			["checkid"] = pi?.CheckId ?? "",
			["project"] = pi?.ProjectName ?? "",
			["created"] = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"),
			["hwid"] = App.HWID ?? "",
			["steam"] = App.CurrentSteamID ?? accounts?.FirstOrDefault((SteamAccount x) => x.IsCurrent)?.SteamID64 ?? "",
			["windows"] = SystemInfo(),
			["vm"] = DetectVm(),
			["summary"] = new
			{
				filesCritical = list2.Count(f => f.severity == "red"),
				filesTotal = list2.Count,
				tracesAlerts = traces.Count((TraceSignal t) => t.Level == "alert"),
				tracesWarns = traces.Count((TraceSignal t) => t.Level == "warn"),
				procAlerts = item.Count((ProcessItem p) => p.Level == "alert"),
				procWarns = item.Count((ProcessItem p) => p.Level == "warn")
			},
			["sections"] = new
			{
				files = list2,
				processes = item.Select((ProcessItem p) => new
				{
					level = p.Level,
					name = p.Name,
					pid = p.Pid,
					path = p.Path,
					note = p.Note,
					tag = p.TagText
				}).ToList(),
				traces = traces.Select((TraceSignal t) => new
				{
					level = t.Level,
					title = t.Title,
					detail = t.Detail,
					tag = t.TagText
				}).ToList(),
				accounts = list
			}
		});
	}

	private static string SystemInfo()
	{
		try
		{
			return $"{Environment.OSVersion.VersionString} · {Environment.MachineName}\\{Environment.UserName} · CPU x{Environment.ProcessorCount}";
		}
		catch
		{
			return "";
		}
	}

	private static string DetectVm()
	{
		try
		{
			WindowsInfo windowsInfo = GhostChecker.Services.SystemInfo.Gather();
			return (windowsInfo == null || !windowsInfo.DetectVM) ? "" : (string.IsNullOrEmpty(windowsInfo.VMName) ? "да" : windowsInfo.VMName);
		}
		catch
		{
			return "";
		}
	}
}
