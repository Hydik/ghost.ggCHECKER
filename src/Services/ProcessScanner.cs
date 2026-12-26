// ghost.ggCHECKER — Сканер запущенных процессов.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Сканер запущенных процессов.
/// </summary>
public static class ProcessScanner
{
	private struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private delegate bool EnumWindowsProc(nint hWnd, nint p);

	private const int GWL_EXSTYLE = -20;

	private const uint WS_EX_TOPMOST = 8u;

	private const uint WS_EX_TRANSPARENT = 32u;

	private const uint WS_EX_LAYERED = 524288u;

	private const int ProcessProtectionLevelInfo = 7;

	private const uint PROTECTION_LEVEL_NONE = 4294967294u;

	private static readonly string[] HandleHolderSigners = new string[30]
	{
		"Valve", "Microsoft", "NVIDIA", "Advanced Micro Devices", "Intel", "Discord", "FACEIT", "ESL ", "Overwolf", "Medal",
		"Kaspersky", "AO Kaspersky", "ESET", "Avast", "AVG", "Bitdefender", "Malwarebytes", "Doctor Web", "Gen Digital", "NortonLifeLock",
		"McAfee", "Avira", "Logitech", "Razer", "SteelSeries", "Corsair", "Micro-Star", "OBS Project", "Elgato", "Riot Games"
	};

	private static readonly HashSet<string> CoreSystemNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"System", "Registry", "smss.exe", "csrss.exe", "wininit.exe", "services.exe", "lsass.exe", "svchost.exe", "MsMpEng.exe", "NisSrv.exe",
		"MemCompression", "audiodg.exe", "SecurityHealthService.exe", "MpDefenderCoreService.exe"
	};

	public static (List<ProcessItem> items, int total) Scan(CheatDatabase db)
	{
		List<ProcessItem> list = new List<ProcessItem>();
		List<(int, string, string)> list2 = new List<(int, string, string)>();
		try
		{
			using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT ProcessId,Name,ExecutablePath FROM Win32_Process");
			foreach (ManagementObject item4 in managementObjectSearcher.Get())
			{
				int item = ToInt(item4["ProcessId"]);
				string item2 = item4["Name"]?.ToString() ?? "";
				string item3 = item4["ExecutablePath"]?.ToString();
				list2.Add((item, item2, item3));
			}
		}
		catch
		{
		}
		Dictionary<int, List<string>> dictionary = EstablishedByPid();
		bool exact;
		foreach (var (num, text, text2) in list2)
		{
			if (num <= 4 || db == null)
			{
				continue;
			}
			string text3 = null;
			if (db.NameLooksLikeCheat(text, out exact))
			{
				text3 = "Имя процесса совпадает с базой читов";
			}
			else if (!string.IsNullOrEmpty(text2) && IsUserPath(text2) && File.Exists(text2) && db.Evaluate(text2) != null)
			{
				text3 = "Процесс опознан по содержимому (правило/подпись/хеш)";
			}
			if (text3 != null)
			{
				if (dictionary.TryGetValue(num, out var value) && value.Count > 0)
				{
					text3 = text3 + " · соединения: " + string.Join(", ", value.Take(3));
				}
				list.Add(new ProcessItem
				{
					Name = text,
					Pid = num.ToString(),
					Path = (text2 ?? "—"),
					Note = text3,
					Level = "alert"
				});
			}
		}
		(int, string, string) tuple2 = list2.FirstOrDefault<(int, string, string)>(((int pid, string name, string path) p) => p.name.Equals("cs2.exe", StringComparison.OrdinalIgnoreCase));
		if (tuple2.Item1 > 0)
		{
			foreach (string item5 in ModulesOf(tuple2.Item1))
			{
				if (string.IsNullOrEmpty(item5))
				{
					continue;
				}
				string fileName = Path.GetFileName(item5);
				string text4 = null;
				string note = null;
				if (db != null && db.NameLooksLikeCheat(fileName, out exact))
				{
					text4 = "alert";
					note = "Модуль в cs2 совпадает с базой читов";
				}
				else if (!InTrustedLocation(item5))
				{
					if (!File.Exists(item5))
					{
						text4 = "alert";
						note = "Модуль загружен в cs2, но файла на диске нет — инъекция/подчистка";
					}
					else if (db != null && db.Evaluate(item5) != null)
					{
						text4 = "alert";
						note = "Модуль в cs2 опознан по содержимому (правило/подпись/хеш)";
					}
					else if (!Authenticode.IsSigned(item5))
					{
						if (IsHotPath(item5))
						{
							text4 = "alert";
							note = "Неподписанный модуль в cs2 из Temp/Downloads — инъекция";
						}
						else
						{
							text4 = "warn";
							note = "Неподписанный модуль в cs2 вне системных папок";
						}
					}
				}
				if (text4 != null)
				{
					list.Add(new ProcessItem
					{
						Name = fileName,
						Pid = tuple2.Item1.ToString(),
						Path = item5,
						Note = note,
						Level = text4
					});
				}
			}
		}
		if (tuple2.Item1 > 0)
		{
			try
			{
				ScanHandleHolders(tuple2.Item1, list2, list);
			}
			catch
			{
			}
			try
			{
				ScanOverlays(tuple2.Item1, list2, list);
			}
			catch
			{
			}
		}
		else
		{
			list.Add(new ProcessItem
			{
				Name = "cs2.exe",
				Pid = "—",
				Path = "—",
				Note = "CS2 не запущена — проверка модулей игры, доступа к её памяти и оверлеев пропущена. Попросите запустить игру и повторите проверку.",
				Level = "info"
			});
		}
		if (db != null)
		{
			try
			{
				foreach (string item6 in Directory.EnumerateFiles("\\\\.\\pipe\\"))
				{
					string fileName2 = Path.GetFileName(item6);
					if (fileName2.Length >= 4 && db.NameLooksLikeCheat(fileName2, out exact))
					{
						list.Add(new ProcessItem
						{
							Name = fileName2,
							Pid = "—",
							Path = "\\\\.\\pipe\\" + fileName2,
							Note = "Именованный канал совпадает с базой читов",
							Level = "alert"
						});
					}
				}
			}
			catch
			{
			}
		}
		return (items: (from i in list
			orderby i.Rank, i.Name
			select i).ToList(), total: list2.Count);
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, int pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(nint h);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool QueryFullProcessImageNameW(nint process, uint flags, StringBuilder name, ref uint size);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool GetProcessInformation(nint process, int infoClass, out uint info, uint size);

	private static bool IsProtectedProcess(int pid)
	{
		nint num = OpenProcess(4096u, inherit: false, pid);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		try
		{
			uint info;
			return GetProcessInformation(num, 7, out info, 4u) && info != 4294967294u;
		}
		catch
		{
			return false;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	private static string ImagePathOf(int pid)
	{
		nint num = OpenProcess(4096u, inherit: false, pid);
		if (num == IntPtr.Zero)
		{
			return null;
		}
		try
		{
			StringBuilder stringBuilder = new StringBuilder(1024);
			uint size = (uint)stringBuilder.Capacity;
			return QueryFullProcessImageNameW(num, 0u, stringBuilder, ref size) ? stringBuilder.ToString() : null;
		}
		catch
		{
			return null;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumWindowsProc cb, nint p);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint h);

	[DllImport("user32.dll")]
	private static extern int GetWindowLong(nint h, int idx);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint h, out RECT r);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint h, out uint pid);

	private static void ScanOverlays(int cs2Pid, List<(int pid, string name, string path)> procs, List<ProcessItem> items)
	{
		int self = 0;
		try
		{
			self = Process.GetCurrentProcess().Id;
		}
		catch
		{
		}
		HashSet<int> flagged = new HashSet<int>();
		EnumWindows(delegate(nint hWnd, nint _)
		{
			try
			{
				if (!IsWindowVisible(hWnd))
				{
					return true;
				}
				uint windowLong = (uint)GetWindowLong(hWnd, -20);
				if ((windowLong & 0x80000) == 0 || (windowLong & 0x20) == 0 || (windowLong & 8) == 0)
				{
					return true;
				}
				if (!GetWindowRect(hWnd, out var r))
				{
					return true;
				}
				int num = r.Right - r.Left;
				int num2 = r.Bottom - r.Top;
				if (num < 400 || num2 < 300)
				{
					return true;
				}
				GetWindowThreadProcessId(hWnd, out var pid);
				int pid2 = (int)pid;
				if (pid2 <= 4 || pid2 == cs2Pid || pid2 == self || !flagged.Add(pid2))
				{
					return true;
				}
				(int, string, string) tuple = procs.FirstOrDefault(((int pid, string name, string path) p) => p.pid == pid2);
				if (string.IsNullOrEmpty(tuple.Item3))
				{
					return true;
				}
				bool flag = Authenticode.IsSigned(tuple.Item3);
				if (InTrustedLocation(tuple.Item3) && flag)
				{
					return true;
				}
				string overlaySigner = (flag ? SignerName(tuple.Item3) : "");
				if (flag && HandleHolderSigners.Any((string s) => overlaySigner.StartsWith(s, StringComparison.OrdinalIgnoreCase)))
				{
					return true;
				}
				items.Add(new ProcessItem
				{
					Name = tuple.Item2,
					Pid = pid2.ToString(),
					Path = tuple.Item3,
					Note = (flag ? ("Прозрачный оверлей поверх игры от подписанной программы (" + (string.IsNullOrEmpty(overlaySigner) ? "издатель неизвестен" : overlaySigner) + ") — запись/стрим/FPS-счётчик или внешний ESP; уточните, что это") : "Прозрачный оверлей поверх игры (click-through, topmost) от неподписанного процесса — возможен внешний ESP"),
					Level = (flag ? "warn" : "alert")
				});
			}
			catch
			{
			}
			return true;
		}, IntPtr.Zero);
	}

	private static void ScanHandleHolders(int cs2Pid, List<(int pid, string name, string path)> procs, List<ProcessItem> items)
	{
		foreach (HandleScanner.Holder holder in HandleScanner.FindHoldersOf(cs2Pid))
		{
			(int pid, string name, string path) tuple = procs.FirstOrDefault(((int pid, string name, string path) p) => p.pid == holder.Pid);
			string text = tuple.name;
			string text2 = tuple.path;
			if (string.IsNullOrEmpty(text))
			{
				try
				{
					using Process process = Process.GetProcessById(holder.Pid);
					text = process.ProcessName + ".exe";
				}
				catch
				{
					text = "PID " + holder.Pid;
				}
			}
			string text3;
			bool flag = HandleScanner.Describe(holder.Access, out text3);
			if (IsProtectedProcess(holder.Pid))
			{
				continue;
			}
			if (string.IsNullOrEmpty(text2))
			{
				text2 = ImagePathOf(holder.Pid);
			}
			Authenticode.SignState signState = (string.IsNullOrEmpty(text2) ? Authenticode.SignState.Unknown : Authenticode.Check(text2));
			string level;
			string note;
			if (string.IsNullOrEmpty(text2))
			{
				if (CoreSystemNames.Contains(text))
				{
					continue;
				}
				level = "warn";
				note = "Держит доступ к памяти cs2 (" + text3 + "), путь к файлу скрыт — проверьте процесс вручную (System Informer → Handles)";
			}
			else
			{
				if (text2.ToLowerInvariant().Contains("\\windows\\"))
				{
					continue;
				}
				switch (signState)
				{
				case Authenticode.SignState.Valid:
				{
					string signer = SignerName(text2);
					if (HandleHolderSigners.Any((string s) => signer.StartsWith(s, StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}
					level = "warn";
					note = "Подписанная программа (" + (string.IsNullOrEmpty(signer) ? "издатель неизвестен" : signer) + ") держит доступ к памяти cs2: " + text3 + ". Оверлей/запись/мониторинг — или внешний чит; уточните, что это";
					break;
				}
				case Authenticode.SignState.Unknown:
					level = "warn";
					note = "Держит доступ к памяти cs2 (" + text3 + "), подпись файла проверить не удалось (файл заблокирован/защищён) — проверьте процесс вручную";
					break;
				default:
					level = "alert";
					note = "Неподписанный процесс держит доступ к памяти cs2: " + text3 + (flag ? " — так работают инжекторы и внешние читы" : " — так работают внешние читы (ESP/аим/триггер)");
					break;
				}
			}
			items.Add(new ProcessItem
			{
				Name = text,
				Pid = holder.Pid.ToString(),
				Path = (text2 ?? "—"),
				Note = note,
				Level = level
			});
		}
	}

	private static string SignerName(string path)
	{
		try
		{
			using X509Certificate2 x509Certificate = new X509Certificate2(path);
			return x509Certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false) ?? "";
		}
		catch
		{
			return "";
		}
	}

	private static Dictionary<int, List<string>> EstablishedByPid()
	{
		Dictionary<int, List<string>> dictionary = new Dictionary<int, List<string>>();
		try
		{
			using Process process = Process.Start(new ProcessStartInfo("netstat", "-ano")
			{
				RedirectStandardOutput = true,
				UseShellExecute = false,
				CreateNoWindow = true
			});
			if (process == null)
			{
				return dictionary;
			}
			string text = process.StandardOutput.ReadToEnd();
			if (!process.WaitForExit(6000))
			{
				try
				{
					process.Kill();
				}
				catch
				{
				}
				return dictionary;
			}
			string[] array = text.Split('\n');
			for (int i = 0; i < array.Length; i++)
			{
				string text2 = array[i].Trim();
				if (!text2.StartsWith("TCP", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				string[] array2 = Regex.Split(text2, "\\s+");
				if (array2.Length < 5 || !array2[3].Equals("ESTABLISHED", StringComparison.OrdinalIgnoreCase) || !int.TryParse(array2[4], out var result))
				{
					continue;
				}
				string text3 = array2[2];
				if (!text3.StartsWith("127.") && !text3.StartsWith("[::1]") && !text3.StartsWith("0.0.0.0") && !text3.StartsWith("[::]"))
				{
					if (!dictionary.TryGetValue(result, out var value))
					{
						List<string> list = (dictionary[result] = new List<string>());
						value = list;
					}
					if (!value.Contains(text3))
					{
						value.Add(text3);
					}
				}
			}
		}
		catch
		{
		}
		return dictionary;
	}

	private static IEnumerable<string> ModulesOf(int pid)
	{
		List<string> list = new List<string>();
		try
		{
			using ManagementObject managementObject = new ManagementObject($"Win32_Process.Handle='{pid}'");
			foreach (ManagementObject item in managementObject.GetRelated("CIM_DataFile"))
			{
				string text = item["Name"]?.ToString();
				if (!string.IsNullOrEmpty(text))
				{
					list.Add(text);
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static bool InTrustedLocation(string p)
	{
		string text = p.ToLowerInvariant();
		if (!text.Contains("\\windows\\") && !text.Contains("\\program files") && !text.Contains("\\programdata\\microsoft\\") && !text.Contains("\\steam\\"))
		{
			return text.Contains("\\steamapps\\");
		}
		return true;
	}

	private static bool IsUserPath(string p)
	{
		if (string.IsNullOrEmpty(p))
		{
			return false;
		}
		string text = p.ToLowerInvariant();
		if (!text.Contains("\\users\\") && !text.Contains("\\downloads\\") && !text.Contains("\\temp\\") && !text.Contains("\\appdata\\"))
		{
			return text.Contains("\\desktop\\");
		}
		return true;
	}

	private static bool IsHotPath(string p)
	{
		string text = p.ToLowerInvariant();
		if (text.Contains("\\temp\\") || text.Contains("\\downloads\\") || text.Contains("\\desktop\\"))
		{
			return true;
		}
		string[] array = text.Split('\\');
		foreach (string text2 in array)
		{
			if (text2.StartsWith(".") || text2.StartsWith("tmp_"))
			{
				return true;
			}
		}
		return false;
	}

	private static int ToInt(object o)
	{
		try
		{
			return Convert.ToInt32(o);
		}
		catch
		{
			return 0;
		}
	}
}
