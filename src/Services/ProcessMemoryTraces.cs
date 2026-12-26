// ghost.ggCHECKER — Поиск следов процессов в памяти и путях.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Поиск следов процессов в памяти и путях.
/// </summary>
public static class ProcessMemoryTraces
{
	private struct MEMORY_BASIC_INFORMATION
	{
		public nint BaseAddress;

		public nint AllocationBase;

		public uint AllocationProtect;

		public ushort PartitionId;

		public nint RegionSize;

		public uint State;

		public uint Protect;

		public uint Type;
	}

	private sealed class Hit
	{
		public string Name;

		public string Path;

		public string Source;

		public bool Execution;

		public string When;
	}

	private const uint PROCESS_QUERY_INFORMATION = 1024u;

	private const uint PROCESS_VM_READ = 16u;

	private const uint MEM_COMMIT = 4096u;

	private const uint MEM_PRIVATE = 131072u;

	private const uint PAGE_GUARD = 256u;

	private const uint PAGE_NOACCESS = 1u;

	private const long MaxBytesPerProcess = 536870912L;

	private const int ChunkSize = 1048576;

	private const int MaxStrings = 30000;

	private const double BudgetSeconds = 30.0;

	private const int MaxContentChecks = 150;

	private static readonly Regex DpsEntry = new Regex("!!([^!\\\\/:*?\"<>|]{1,200}?\\.exe)!(\\d{4}/\\d{2}/\\d{2}:\\d{2}:\\d{2}:\\d{2})!", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex DrivePath = new Regex("[A-Za-z]:\\\\[^\\x00-\\x1F\"<>|*?]{1,300}?\\.exe", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex DevicePath = new Regex("\\\\Device\\\\HarddiskVolume\\d+\\\\[^\\x00-\\x1F\"<>|*?]{1,300}?\\.exe", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, int pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(nint h);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint VirtualQueryEx(nint process, nint address, out MEMORY_BASIC_INFORMATION info, nint length);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool ReadProcessMemory(nint process, nint address, byte[] buffer, nint size, out nint read);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern uint QueryDosDeviceW(string device, StringBuilder target, int max);

	public static void Run(List<TraceSignal> list, CheatDatabase db)
	{
		if (db == null || db.LoadFailed)
		{
			return;
		}
		if (!IsElevated())
		{
			list.Add(new TraceSignal
			{
				Level = "info",
				Title = "Память системных процессов не проверена",
				Detail = "Проверка запусков по памяти служб DPS / PcaSvc и Проводника требует прав администратора."
			});
			return;
		}
		try
		{
			Process.EnterDebugMode();
		}
		catch
		{
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		Dictionary<string, string> devices = DeviceMap();
		Dictionary<string, Hit> dictionary = new Dictionary<string, Hit>(StringComparer.OrdinalIgnoreCase);
		List<(int, string, bool)> list2 = new List<(int, string, bool)>();
		(string, string)[] array = new(string, string)[2]
		{
			("DPS", "служба диагностики (DPS)"),
			("PcaSvc", "помощник совместимости (PcaSvc)")
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, string) tuple = array[i];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			int num = ServicePid(item);
			if (num > 4)
			{
				list2.Add((num, item2, true));
			}
		}
		Process[] array2 = SafeProcesses("explorer");
		foreach (Process process in array2)
		{
			list2.Add((process.Id, "Проводник (explorer.exe)", false));
			process.Dispose();
		}
		int num2 = 0;
		foreach (var (pid, label, execution) in from t in list2
			group t by t.Item1 into g
			select g.First())
		{
			if (stopwatch.Elapsed.TotalSeconds >= 30.0 || dictionary.Count >= 30000)
			{
				break;
			}
			try
			{
				if (ScanProcess(pid, label, execution, devices, dictionary, stopwatch))
				{
					num2++;
				}
			}
			catch
			{
			}
		}
		if (num2 == 0)
		{
			list.Add(new TraceSignal
			{
				Level = "info",
				Title = "Память системных процессов не прочитана",
				Detail = "Не удалось открыть службы DPS / PcaSvc и Проводник для чтения (служба остановлена или доступ запрещён)."
			});
		}
		else
		{
			Classify(list, db, dictionary, stopwatch);
		}
	}

	private static bool ScanProcess(int pid, string label, bool execution, Dictionary<string, string> devices, Dictionary<string, Hit> hits, Stopwatch budget)
	{
		nint num = OpenProcess(1040u, inherit: false, pid);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		try
		{
			long num2 = 0L;
			nint num3 = IntPtr.Zero;
			byte[] array = new byte[1048576];
			int num4 = Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();
			MEMORY_BASIC_INFORMATION info;
			while (num2 < 536870912 && budget.Elapsed.TotalSeconds < 30.0 && hits.Count < 30000 && VirtualQueryEx(num, num3, out info, num4) != IntPtr.Zero)
			{
				long num5 = info.RegionSize;
				if (num5 <= 0)
				{
					break;
				}
				if (info.State == 4096 && info.Type == 131072 && (info.Protect & 0x100) == 0 && (info.Protect & 0xFF) != 1 && info.Protect != 0)
				{
					for (long num6 = 0L; num6 < num5; num6 += 1048576)
					{
						if (num2 >= 536870912)
						{
							break;
						}
						int num7 = (int)Math.Min(1048576L, num5 - num6);
						if (ReadProcessMemory(num, (nint)(info.BaseAddress + num6), array, num7, out var read) && (long)read > 0L)
						{
							num2 += read;
							ExtractStrings(array, (int)read, label, execution, devices, hits);
						}
					}
				}
				long num8 = info.BaseAddress + num5;
				if (num8 <= num3)
				{
					break;
				}
				num3 = (nint)num8;
			}
			return true;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	private static void ExtractStrings(byte[] b, int len, string label, bool execution, Dictionary<string, string> devices, Dictionary<string, Hit> hits)
	{
		for (int i = 0; i + 8 <= len; i++)
		{
			if (b[i] != 46)
			{
				continue;
			}
			if (IsE(b[i + 1]) && IsX(b[i + 2]) && IsE(b[i + 3]))
			{
				int num = i;
				while (num > 0 && i - num < 320 && b[num - 1] >= 32 && b[num - 1] < 127)
				{
					num--;
				}
				int j;
				for (j = i + 4; j < len && j - i < 48 && b[j] >= 32 && b[j] < 127; j++)
				{
				}
				Parse(Encoding.ASCII.GetString(b, num, j - num), label, execution, devices, hits);
				i += 3;
			}
			else if (b[i + 1] == 0 && IsE(b[i + 2]) && b[i + 3] == 0 && IsX(b[i + 4]) && b[i + 5] == 0 && IsE(b[i + 6]) && b[i + 7] == 0)
			{
				int num2 = i;
				while (num2 >= 2 && i - num2 < 640 && IsTextChar(b[num2 - 2], b[num2 - 1]))
				{
					num2 -= 2;
				}
				int k;
				for (k = i + 8; k + 1 < len && k - i < 96 && IsTextChar(b[k], b[k + 1]); k += 2)
				{
				}
				Parse(Encoding.Unicode.GetString(b, num2, k - num2), label, execution, devices, hits);
				i += 7;
			}
		}
	}

	private static bool IsE(byte c)
	{
		if (c != 101)
		{
			return c == 69;
		}
		return true;
	}

	private static bool IsX(byte c)
	{
		if (c != 120)
		{
			return c == 88;
		}
		return true;
	}

	private static bool IsTextChar(byte lo, byte hi)
	{
		int num = lo | (hi << 8);
		if (num >= 32 && num != 127)
		{
			return num < 55296;
		}
		return false;
	}

	private static void Parse(string s, string label, bool execution, Dictionary<string, string> devices, Dictionary<string, Hit> hits)
	{
		if (hits.Count >= 30000 || string.IsNullOrEmpty(s))
		{
			return;
		}
		foreach (Match item in DpsEntry.Matches(s))
		{
			string value = item.Groups[1].Value;
			Add(hits, value, null, label, execution: true, item.Groups[2].Value);
		}
		foreach (Match item2 in DrivePath.Matches(s))
		{
			Add(hits, Path.GetFileName(item2.Value), item2.Value, label, execution, null);
		}
		foreach (Match item3 in DevicePath.Matches(s))
		{
			string text = item3.Value;
			foreach (KeyValuePair<string, string> device in devices)
			{
				if (text.StartsWith(device.Value + "\\", StringComparison.OrdinalIgnoreCase))
				{
					text = device.Key + text.Substring(device.Value.Length);
					break;
				}
			}
			Add(hits, Path.GetFileName(text), text.StartsWith("\\", StringComparison.Ordinal) ? null : text, label, execution, null);
		}
	}

	private static void Add(Dictionary<string, Hit> hits, string name, string path, string source, bool execution, string when)
	{
		if (string.IsNullOrEmpty(name) || name.Length > 200)
		{
			return;
		}
		string key = path ?? ("?" + name);
		if (hits.TryGetValue(key, out var value))
		{
			if (execution && !value.Execution)
			{
				value.Execution = true;
				value.Source = source;
			}
			if (value.When == null && when != null)
			{
				value.When = when;
			}
		}
		else
		{
			hits[key] = new Hit
			{
				Name = name,
				Path = path,
				Source = source,
				Execution = execution,
				When = when
			};
		}
	}

	private static void Classify(List<TraceSignal> list, CheatDatabase db, Dictionary<string, Hit> hits, Stopwatch budget)
	{
		List<MissingRunItem> list2 = new List<MissingRunItem>();
		List<MissingRunItem> list3 = new List<MissingRunItem>();
		List<MissingRunItem> list4 = new List<MissingRunItem>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet3 = new HashSet<string>(from h in hits.Values
			where h.Path != null && SafeExists(h.Path)
			select h.Name, StringComparer.OrdinalIgnoreCase);
		int num = 0;
		foreach (Hit value in hits.Values)
		{
			bool flag = value.Path != null && SafeExists(value.Path);
			if (db.NameLooksLikeCheat(value.Name, out var _))
			{
				if (hashSet.Add(value.Name + "|" + value.Path))
				{
					list2.Add(Row(value, flag));
				}
			}
			else
			{
				if (value.Path == null)
				{
					continue;
				}
				string text = value.Path.ToLowerInvariant();
				if (!IsUserArea(text))
				{
					continue;
				}
				if (flag)
				{
					if (num >= 150 || !(budget.Elapsed.TotalSeconds < 50.0))
					{
						continue;
					}
					num++;
					try
					{
						if (Authenticode.Check(value.Path) != Authenticode.SignState.Valid)
						{
							DetectionResult detectionResult = db.Evaluate(value.Path);
							if (detectionResult != null && detectionResult.Severity == "red" && detectionResult.Signals.Any((string s) => !s.StartsWith("name", StringComparison.Ordinal)))
							{
								MissingRunItem missingRunItem = Row(value, exists: true);
								missingRunItem.Extra2 = "опознан: " + detectionResult.CheatName;
								list3.Add(missingRunItem);
							}
						}
					}
					catch
					{
					}
				}
				else if (value.Execution && !IsSelfDeletingArea(text) && !hashSet3.Contains(value.Name) && !text.Contains("\\app-") && hashSet2.Add(value.Path))
				{
					list4.Add(Row(value, exists: false));
				}
			}
		}
		string[] detailCols = new string[5] { "Программа", "Путь", "Где найдено / время DPS", "Статус", "Примечание" };
		if (list2.Count > 0 || list3.Count > 0)
		{
			List<MissingRunItem> list5 = list3.Concat(list2).ToList();
			list.Add(new TraceSignal
			{
				Level = "alert",
				Title = "Запуски читов в этой сессии (память системных процессов)",
				Items = list5,
				DetailCols = detailCols,
				Detail = "В памяти служб DPS / PcaSvc или Проводника остались записи о программах из базы читов или о файлах, которые опознаются как чит: " + string.Join(", ", from i in list5.Take(6)
					select i.Name) + ". Эти записи живут до перезагрузки и не стираются чистильщиками Prefetch/журналов."
			});
		}
		if (list4.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "warn",
				Title = "Запускались программы, которых уже нет на диске (эта сессия)",
				Items = list4,
				DetailCols = detailCols,
				Detail = $"С момента включения ПК запускались {list4.Count} программ(ы) из пользовательских папок, файлов которых сейчас нет. Удаление запущенного файла перед проверкой — повод уточнить, что это было: " + string.Join(", ", from i in list4.Take(6)
					select i.Name) + "."
			});
		}
	}

	private static MissingRunItem Row(Hit hit, bool exists)
	{
		return new MissingRunItem
		{
			Name = hit.Name,
			Path = (hit.Path ?? "(путь не записан)"),
			LastRun = hit.Source + ((hit.When != null) ? (" · " + hit.When) : ""),
			Extra1 = ((hit.Path == null) ? "" : (exists ? "на диске" : "нет на диске")),
			Extra2 = (hit.Execution ? "запуск" : "упоминание в Проводнике")
		};
	}

	private static bool IsUserArea(string low)
	{
		if (low.Contains("\\windows\\") || low.Contains("\\program files") || low.Contains("\\programdata\\microsoft\\"))
		{
			return false;
		}
		if (!low.Contains("\\users\\"))
		{
			if (low.Length > 2 && low[1] == ':')
			{
				return !low.StartsWith(SystemDriveLower(), StringComparison.Ordinal);
			}
			return false;
		}
		return true;
	}

	private static bool IsSelfDeletingArea(string low)
	{
		if (!low.Contains("\\temp\\") && !low.Contains("\\appdata\\local\\microsoft\\") && !low.Contains("\\appdata\\local\\packages\\") && !low.Contains("\\$recycle.bin\\") && !low.Contains("\\steam\\") && !low.Contains("\\steamapps\\"))
		{
			return low.Contains("\\ghostgg_");
		}
		return true;
	}

	private static string SystemDriveLower()
	{
		try
		{
			return (Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "c:\\").ToLowerInvariant();
		}
		catch
		{
			return "c:\\";
		}
	}

	private static Dictionary<string, string> DeviceMap()
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		DriveInfo[] drives = DriveInfo.GetDrives();
		foreach (DriveInfo driveInfo in drives)
		{
			try
			{
				string text = driveInfo.Name.Substring(0, 2);
				StringBuilder stringBuilder = new StringBuilder(512);
				if (QueryDosDeviceW(text, stringBuilder, stringBuilder.Capacity) != 0)
				{
					dictionary[text] = stringBuilder.ToString();
				}
			}
			catch
			{
			}
		}
		return dictionary;
	}

	private static int ServicePid(string service)
	{
		try
		{
			using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT ProcessId FROM Win32_Service WHERE Name='" + service + "'");
			using ManagementObjectCollection.ManagementObjectEnumerator managementObjectEnumerator = managementObjectSearcher.Get().GetEnumerator();
			if (managementObjectEnumerator.MoveNext())
			{
				return Convert.ToInt32(managementObjectEnumerator.Current["ProcessId"]);
			}
		}
		catch
		{
		}
		return 0;
	}

	private static Process[] SafeProcesses(string name)
	{
		try
		{
			return Process.GetProcessesByName(name);
		}
		catch
		{
			return Array.Empty<Process>();
		}
	}

	private static bool SafeExists(string path)
	{
		try
		{
			return File.Exists(path);
		}
		catch
		{
			return false;
		}
	}

	private static bool IsElevated()
	{
		try
		{
			using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
			return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
		}
		catch
		{
			return false;
		}
	}
}
