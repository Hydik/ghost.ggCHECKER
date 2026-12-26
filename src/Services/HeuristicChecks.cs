// ghost.ggCHECKER — Эвристические проверки.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Эвристические проверки.
/// </summary>
public static class HeuristicChecks
{
	private sealed class Walk
	{
		public Stopwatch Budget = Stopwatch.StartNew();

		public int Files;

		public string SelfDir;

		public List<MissingRunItem> External = new List<MissingRunItem>();

		public List<MissingRunItem> ExternalWeak = new List<MissingRunItem>();

		public List<MissingRunItem> Packed = new List<MissingRunItem>();

		public List<MissingRunItem> Dumps = new List<MissingRunItem>();

		public List<MissingRunItem> DumpsWeak = new List<MissingRunItem>();

		public List<MissingRunItem> Sources = new List<MissingRunItem>();

		public bool Exhausted
		{
			get
			{
				if (Files < 80000)
				{
					return Budget.Elapsed.TotalSeconds >= 40.0;
				}
				return true;
			}
		}
	}

	private sealed class ContentMarks
	{
		public bool MemoryApi;

		public bool Cs2Target;

		public bool Cs2Module;

		public int Offsets;

		public List<string> OffsetNames = new List<string>();
	}

	private const int MaxFiles = 80000;

	private const double BudgetSeconds = 40.0;

	private const long MinExeSize = 16384L;

	private const long MaxExeSize = 62914560L;

	private const int ReadLimit = 16777216;

	private const long MaxTextSize = 4194304L;

	private static readonly string[] MemoryApis = new string[5] { "ReadProcessMemory", "NtReadVirtualMemory", "ZwReadVirtualMemory", "WriteProcessMemory", "NtWriteVirtualMemory" };

	private static readonly string[] Cs2Targets = new string[1] { "cs2.exe" };

	private static readonly string[] Cs2Modules = new string[2] { "client.dll", "engine2.dll" };

	private static readonly string[] Cs2Offsets = new string[12]
	{
		"dwEntityList", "dwViewMatrix", "dwLocalPlayerPawn", "dwLocalPlayerController", "m_iHealth", "m_iTeamNum", "m_pGameSceneNode", "m_hPlayerPawn", "m_vOldOrigin", "m_iIDEntIndex",
		"dwGameRules", "m_aimPunchAngle"
	};

	private static readonly string[] ProtectorSections = new string[9] { ".vmp0", ".vmp1", ".vmp2", ".themida", ".winlice", ".enigma1", ".enigma2", ".boot", ".oreans" };

	private static readonly string[] DumperStems = new string[6] { "offsets", "client_dll", "engine2_dll", "buttons", "interfaces", "schemas" };

	private static readonly HashSet<string> DumperExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".json", ".hpp", ".h", ".cs", ".rs", ".py", ".txt" };

	private static readonly HashSet<string> SourceExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		".cpp", ".c", ".cc", ".h", ".hpp", ".cs", ".py", ".rs", ".go", ".js",
		".ts", ".ahk", ".lua", ".au3"
	};

	private static readonly HashSet<string> SkipDirNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"node_modules", ".git", ".vs", "obj", "Cache", "Code Cache", "GPUCache", "CachedData", "Packages", "WindowsApps",
		"Microsoft", "Temporary Internet Files", "INetCache"
	};

	public static void Run(List<TraceSignal> list)
	{
		Walk walk = new Walk();
		try
		{
			walk.SelfDir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\') + "\\";
		}
		catch
		{
			walk.SelfDir = "";
		}
		foreach (var (root, maxDepth) in Roots())
		{
			if (walk.Exhausted)
			{
				break;
			}
			try
			{
				WalkDir(root, maxDepth, walk);
			}
			catch
			{
			}
		}
		Report(list, walk);
	}

	private static List<(string root, int depth)> Roots()
	{
		List<(string, int)> source = new List<(string, int)>
		{
			(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), 6),
			(KnownFolders.GetDownloads(), 6),
			(Environment.GetFolderPath(Environment.SpecialFolder.Personal), 5),
			(Path.GetTempPath(), 3),
			(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), 3),
			(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 2),
			(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), 3)
		};
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		return source.Where(((string, int) r) => !string.IsNullOrEmpty(r.Item1) && Directory.Exists(r.Item1) && seen.Add(r.Item1)).ToList();
	}

	private static void WalkDir(string root, int maxDepth, Walk w)
	{
		Stack<(string, int)> stack = new Stack<(string, int)>();
		stack.Push((root, 0));
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		while (stack.Count > 0 && !w.Exhausted)
		{
			var (text, num) = stack.Pop();
			if (!hashSet.Add(text) || IsSelf(text, w))
			{
				continue;
			}
			List<string> list;
			try
			{
				list = Directory.EnumerateFiles(text).ToList();
			}
			catch
			{
				continue;
			}
			int num2 = 0;
			foreach (string item in list)
			{
				if (DumperExt.Contains(Path.GetExtension(item)) && DumperStems.Contains<string>(Path.GetFileNameWithoutExtension(item), StringComparer.OrdinalIgnoreCase))
				{
					num2++;
				}
			}
			foreach (string item2 in list)
			{
				if (w.Exhausted)
				{
					return;
				}
				w.Files++;
				try
				{
					CheckFile(item2, num2, w);
				}
				catch
				{
				}
			}
			if (num >= maxDepth)
			{
				continue;
			}
			try
			{
				foreach (string item3 in Directory.EnumerateDirectories(text))
				{
					try
					{
						if (!SkipDirNames.Contains(Path.GetFileName(item3)) && (File.GetAttributes(item3) & FileAttributes.ReparsePoint) == 0)
						{
							stack.Push((item3, num + 1));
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

	private static bool IsSelf(string dir, Walk w)
	{
		if (string.IsNullOrEmpty(w.SelfDir))
		{
			return false;
		}
		try
		{
			return (Path.GetFullPath(dir).TrimEnd('\\') + "\\").StartsWith(w.SelfDir, StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	private static void CheckFile(string file, int dumperFilesInDir, Walk w)
	{
		string extension = Path.GetExtension(file);
		FileInfo fileInfo = new FileInfo(file);
		if (!fileInfo.Exists)
		{
			return;
		}
		bool num = extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) || extension.Equals(".dll", StringComparison.OrdinalIgnoreCase);
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(file);
		bool flag = DumperExt.Contains(extension) && DumperStems.Contains<string>(fileNameWithoutExtension, StringComparer.OrdinalIgnoreCase);
		bool flag2 = SourceExt.Contains(extension);
		if (num)
		{
			if (fileInfo.Length >= 16384 && fileInfo.Length <= 62914560)
			{
				CheckBinary(fileInfo, w);
			}
		}
		else if ((flag || flag2) && fileInfo.Length > 0 && fileInfo.Length <= 4194304)
		{
			CheckText(fileInfo, flag, dumperFilesInDir, w);
		}
	}

	private static void CheckBinary(FileInfo fi, Walk w)
	{
		int len;
		byte[] array = ReadHead(fi.FullName, 16777216, out len);
		if (len < 512 || array[0] != 77 || array[1] != 90)
		{
			return;
		}
		ContentMarks contentMarks = Scan(array, len);
		string text = ProtectorSection(array, len);
		bool flag = contentMarks.MemoryApi && contentMarks.Cs2Target && (contentMarks.Cs2Module || contentMarks.Offsets >= 1);
		bool flag2 = flag && contentMarks.Offsets >= 2;
		if (!flag && text == null)
		{
			return;
		}
		Authenticode.SignState signState = Authenticode.Check(fi.FullName);
		object obj;
		switch (signState)
		{
		case Authenticode.SignState.Valid:
			return;
		default:
			obj = "без подписи";
			break;
		case Authenticode.SignState.Unknown:
			obj = "подпись не проверена";
			break;
		}
		string text2 = (string)obj;
		if (flag)
		{
			MissingRunItem item = Item(fi, Describe(contentMarks) + " · " + text2, (text != null) ? ("протектор " + text) : "");
			if (flag2 && signState == Authenticode.SignState.Invalid)
			{
				w.External.Add(item);
			}
			else
			{
				w.ExternalWeak.Add(item);
			}
		}
		else if (text != null)
		{
			w.Packed.Add(Item(fi, "протектор " + text + " · " + text2, ""));
		}
	}

	private static void CheckText(FileInfo fi, bool dumperName, int dumperFilesInDir, Walk w)
	{
		int len;
		byte[] buf = ReadHead(fi.FullName, (int)Math.Min(fi.Length, 4194304L), out len);
		if (len != 0)
		{
			ContentMarks contentMarks = Scan(buf, len);
			if (dumperName && contentMarks.Offsets >= 2)
			{
				string text = ((dumperFilesInDir >= 2) ? $"дамп оффсетов CS2 (cs2-dumper, файлов рядом: {dumperFilesInDir})" : "файл оффсетов CS2");
				w.Dumps.Add(Item(fi, text + " · " + string.Join(", ", contentMarks.OffsetNames.Take(3)), ""));
			}
			else if (dumperName && dumperFilesInDir >= 3 && contentMarks.Offsets >= 1)
			{
				w.DumpsWeak.Add(Item(fi, "похоже на вывод cs2-dumper", ""));
			}
			else if (!dumperName && contentMarks.MemoryApi && (contentMarks.Cs2Target || contentMarks.Cs2Module) && contentMarks.Offsets >= 2)
			{
				w.Sources.Add(Item(fi, "исходник: " + Describe(contentMarks), ""));
			}
		}
	}

	private static ContentMarks Scan(byte[] buf, int len)
	{
		byte[] array = new byte[len];
		for (int i = 0; i < len; i++)
		{
			byte b = buf[i];
			array[i] = ((b >= 65 && b <= 90) ? ((byte)(b + 32)) : b);
		}
		ContentMarks contentMarks = new ContentMarks
		{
			MemoryApi = AnyOf(array, len, MemoryApis),
			Cs2Target = AnyOf(array, len, Cs2Targets),
			Cs2Module = AnyOf(array, len, Cs2Modules)
		};
		string[] cs2Offsets = Cs2Offsets;
		foreach (string text in cs2Offsets)
		{
			if (Has(array, len, text))
			{
				contentMarks.Offsets++;
				contentMarks.OffsetNames.Add(text);
			}
		}
		return contentMarks;
	}

	private static bool AnyOf(byte[] lowered, int len, string[] needles)
	{
		foreach (string needle in needles)
		{
			if (Has(lowered, len, needle))
			{
				return true;
			}
		}
		return false;
	}

	private static bool Has(byte[] lowered, int len, string needle)
	{
		ReadOnlySpan<byte> span = new ReadOnlySpan<byte>(lowered, 0, len);
		string s = needle.ToLowerInvariant();
		if (span.IndexOf(Encoding.ASCII.GetBytes(s)) >= 0)
		{
			return true;
		}
		return span.IndexOf(Encoding.Unicode.GetBytes(s)) >= 0;
	}

	private static string ProtectorSection(byte[] buf, int len)
	{
		try
		{
			int num = BitConverter.ToInt32(buf, 60);
			if (num <= 0 || num + 24 >= len || buf[num] != 80 || buf[num + 1] != 69)
			{
				return null;
			}
			int val = BitConverter.ToUInt16(buf, num + 6);
			int num2 = BitConverter.ToUInt16(buf, num + 20);
			int num3 = num + 24 + num2;
			for (int i = 0; i < Math.Min(val, 96); i++)
			{
				int num4 = num3 + i * 40;
				if (num4 + 8 > len)
				{
					break;
				}
				string text = Encoding.ASCII.GetString(buf, num4, 8).TrimEnd('\0').ToLowerInvariant();
				string[] protectorSections = ProtectorSections;
				foreach (string text2 in protectorSections)
				{
					if (text == text2)
					{
						string result;
						switch (text2.TrimStart('.').TrimEnd('0', '1', '2'))
						{
						case "vmp":
							result = "VMProtect";
							break;
						case "themida":
						case "winlice":
						case "oreans":
							result = "Themida/WinLicense";
							break;
						case "enigma":
							result = "Enigma";
							break;
						default:
							result = text;
							break;
						}
						return result;
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static byte[] ReadHead(string path, int limit, out int len)
	{
		len = 0;
		try
		{
			using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			int num = (int)Math.Min(fileStream.Length, limit);
			byte[] array = new byte[num];
			while (len < num)
			{
				int num2 = fileStream.Read(array, len, num - len);
				if (num2 <= 0)
				{
					break;
				}
				len += num2;
			}
			return array;
		}
		catch
		{
			len = 0;
			return Array.Empty<byte>();
		}
	}

	private static string Describe(ContentMarks m)
	{
		List<string> list = new List<string>();
		if (m.MemoryApi)
		{
			list.Add("чтение/запись чужой памяти");
		}
		if (m.Cs2Target)
		{
			list.Add("цель cs2.exe");
		}
		if (m.Cs2Module)
		{
			list.Add("client/engine2");
		}
		if (m.Offsets > 0)
		{
			list.Add("оффсеты: " + string.Join(", ", m.OffsetNames.Take(3)));
		}
		return string.Join(" · ", list);
	}

	private static MissingRunItem Item(FileInfo fi, string why, string extra)
	{
		DateTime lastRunSort = DateTime.MinValue;
		try
		{
			lastRunSort = fi.LastWriteTime;
		}
		catch
		{
		}
		return new MissingRunItem
		{
			Name = fi.Name,
			Path = fi.FullName,
			LastRun = ((lastRunSort.Year > 1990) ? lastRunSort.ToString("dd.MM.yyyy HH:mm") : ""),
			LastRunSort = lastRunSort,
			Extra1 = why,
			Extra2 = extra
		};
	}

	private static void Report(List<TraceSignal> list, Walk w)
	{
		string[] detailCols = new string[5] { "Файл", "Путь", "Изменён", "Признаки", "Дополнительно" };
		string[] sortPaths = new string[5] { null, null, "LastRunSort", null, null };
		if (w.External.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "alert",
				Title = "Программа читает память CS2 (эвристика внешнего чита)",
				Items = w.External,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = "Неподписанные программы, которые одновременно работают с памятью чужого процесса, нацелены на cs2.exe и знают внутренние оффсеты игры (dwEntityList, m_iHealth…). Так устроен внешний чит — даже если его нет ни в одной базе: " + string.Join(", ", from i in w.External.Take(5)
					select i.Name) + "."
			});
		}
		if (w.ExternalWeak.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "warn",
				Title = "Программа может работать с памятью CS2",
				Items = w.ExternalWeak,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = "Найдены программы с функциями чтения чужой памяти и упоминанием cs2.exe, но без набора оффсетов игры (или подпись не удалось проверить). Это могут быть радары, тренеры, отладочные утилиты — проверьте вручную."
			});
		}
		if (w.Dumps.Count > 0 || w.Sources.Count > 0)
		{
			List<MissingRunItem> list2 = w.Dumps.Concat(w.Sources).ToList();
			list.Add(new TraceSignal
			{
				Level = "alert",
				Title = "Следы разработки чита для CS2",
				Items = list2,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = "Найдены дампы оффсетов CS2 (cs2-dumper) или исходный код программы, читающей память CS2. Они нужны только для написания или обновления чита: " + string.Join(", ", from i in list2.Take(5)
					select i.Name) + "."
			});
		}
		if (w.DumpsWeak.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "warn",
				Title = "Похоже на файлы cs2-dumper",
				Items = w.DumpsWeak,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = "В одной папке лежат файлы с именами вывода cs2-dumper (offsets / client_dll / buttons…). Проверьте содержимое."
			});
		}
		if (w.Packed.Count > 0)
		{
			list.Add(new TraceSignal
			{
				Level = "warn",
				Title = "Неподписанные программы под протектором (VMProtect / Themida / Enigma)",
				Items = w.Packed,
				DetailCols = detailCols,
				SortPaths = sortPaths,
				Detail = "Такими протекторами закрывают платные читы и лоадеры, чтобы их не разобрали и не опознали по сигнатурам. Встречаются и в легальных программах, поэтому это только повод проверить файл: " + string.Join(", ", from i in w.Packed.Take(5)
					select i.Name) + "."
			});
		}
	}
}
