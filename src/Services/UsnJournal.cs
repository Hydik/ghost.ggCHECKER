// ghost.ggCHECKER — Чтение журнала USN.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GhostChecker.Models;
using Microsoft.Win32.SafeHandles;

namespace GhostChecker.Services;

/// <summary>
/// Чтение журнала USN.
/// </summary>
public static class UsnJournal
{
	private struct USN_JOURNAL_DATA_V0
	{
		public ulong UsnJournalID;

		public long FirstUsn;

		public long NextUsn;

		public long LowestValidUsn;

		public long MaxUsn;

		public ulong MaximumSize;

		public ulong AllocationDelta;
	}

	private struct READ_USN_JOURNAL_DATA_V0
	{
		public long StartUsn;

		public uint ReasonMask;

		public uint ReturnOnlyOnClose;

		public ulong Timeout;

		public ulong BytesToWaitFor;

		public ulong UsnJournalID;
	}

	private struct FILE_ID_DESCRIPTOR
	{
		public uint dwSize;

		public int Type;

		public long FileId;

		public long FileIdHi;
	}

	public class NameEvent
	{
		public string Name;

		public string Folder;

		public DateTime When;

		public string Kind;
	}

	private const uint FSCTL_QUERY_USN_JOURNAL = 590068u;

	private const uint FSCTL_READ_USN_JOURNAL = 590011u;

	private const uint USN_REASON_FILE_CREATE = 256u;

	private const uint USN_REASON_FILE_DELETE = 512u;

	private const uint USN_REASON_RENAME_OLD_NAME = 4096u;

	private const uint USN_REASON_RENAME_NEW_NAME = 8192u;

	private const uint USN_REASON_REMOVABLE_MASK = 13056u;

	private const uint GENERIC_READ = 2147483648u;

	private const uint FILE_SHARE_ALL = 7u;

	private const uint OPEN_EXISTING = 3u;

	private const uint FILE_FLAG_BACKUP_SEMANTICS = 33554432u;

	private static readonly string[] _noiseExt = new string[17]
	{
		".tmp", ".temp", ".log", ".old", ".bak", ".etl", ".dmp", ".part", ".partial", ".crdownload",
		".download", ".swp", ".swx", ".lock", ".ldb", ".pma", ".~tmp"
	};

	private static readonly Regex _rxTmpHex = new Regex("\\.tmp[-_.][0-9a-f]*$|~[0-9a-f]{4,}$|^[0-9a-f]{8,}\\.tmp$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex _rxLogRot = new Regex("\\.log[.\\-_]?\\d*$|\\.\\d+\\.(log|txt|etl)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex _rxGuid = new Regex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex _rxRenderSeg = new Regex("\\._\\d+_$", RegexOptions.Compiled);

	private static readonly Regex _rxNumSeg = new Regex("\\.\\d{3,}\\.\\d{3,}\\.\\w+$", RegexOptions.Compiled);

	private static readonly string[] _noiseNames = new string[17]
	{
		"temp-index", "the-real-index", "index-dir", "index", "data_0", "data_1", "data_2", "data_3", "manifest-000001", "current",
		"lock", "log", "log.old", "crx_install", "heartbeat", "temp", "new"
	};

	private static readonly string[] _noiseDirs = new string[24]
	{
		"\\cache\\", "\\cache2\\", "\\cachestorage\\", "\\service worker\\", "\\code cache\\", "\\gpucache\\", "\\dawncache\\", "\\graphitedawncache\\", "\\indexeddb\\", "\\blob_storage\\",
		"\\shadercache\\", "\\grshadercache\\", "\\component_crx_cache\\", "\\media cache\\", "\\inetcache\\", "\\thumbnails\\", "\\webcache\\", "\\tdata\\", "\\safe browsing\\", "\\extensions\\",
		"\\obj\\", "\\.git\\", "\\node_modules\\", "\\crashpad\\"
	};

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint sec, uint creation, uint flags, nint template);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool DeviceIoControl(SafeFileHandle h, uint code, nint inBuf, int inSize, nint outBuf, int outSize, out int bytesReturned, nint overlapped);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern SafeFileHandle OpenFileById(SafeFileHandle volumeHint, ref FILE_ID_DESCRIPTOR id, uint access, uint share, nint sec, uint flags);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern int GetFinalPathNameByHandle(SafeFileHandle h, StringBuilder path, int cch, uint flags);

	private static bool IsNoiseName(string n)
	{
		if (string.IsNullOrEmpty(n))
		{
			return true;
		}
		string text = n.ToLowerInvariant();
		string[] noiseExt = _noiseExt;
		foreach (string value in noiseExt)
		{
			if (text.EndsWith(value))
			{
				return true;
			}
		}
		noiseExt = _noiseNames;
		foreach (string text2 in noiseExt)
		{
			if (text == text2)
			{
				return true;
			}
		}
		if (text.StartsWith("todelete_") || text.StartsWith("scoped_dir"))
		{
			return true;
		}
		if (text.EndsWith("~"))
		{
			return true;
		}
		if (text.EndsWith(".store"))
		{
			return true;
		}
		string text3 = StripLastExt(text);
		if (text3.EndsWith("-new") || text3.EndsWith("_new") || text3.EndsWith("-old") || text3.EndsWith("_old") || text3.EndsWith("-bak"))
		{
			return true;
		}
		if (text.Contains(".tmp-") || text.Contains(".tmp.") || text.Contains("~tmp"))
		{
			return true;
		}
		if (text.Contains(".temp_") || text.Contains(".temp-") || text.Contains(".temp."))
		{
			return true;
		}
		if (text.StartsWith("~$") || text.StartsWith("~wrl"))
		{
			return true;
		}
		if (text.EndsWith("-wal") || text.EndsWith("-shm") || text.EndsWith("-journal"))
		{
			return true;
		}
		if (_rxTmpHex.IsMatch(text) || _rxLogRot.IsMatch(text))
		{
			return true;
		}
		if (_rxGuid.IsMatch(text) || _rxRenderSeg.IsMatch(text) || _rxNumSeg.IsMatch(text))
		{
			return true;
		}
		if (IsHexStem(text))
		{
			return true;
		}
		return false;
	}

	private static string StripLastExt(string n)
	{
		int num = n.LastIndexOf('.');
		if (num <= 0)
		{
			return n;
		}
		return n.Substring(0, num);
	}

	private static bool IsAtomicSave(string a, string b)
	{
		if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
		{
			return false;
		}
		string text = a.ToLowerInvariant();
		string text2 = b.ToLowerInvariant();
		if (!(StripLastExt(text) == text2))
		{
			return StripLastExt(text2) == text;
		}
		return true;
	}

	private static bool IsHexStem(string l)
	{
		int num = l.LastIndexOf('.');
		string text = ((num > 0) ? l.Substring(0, num) : l);
		if (text.Length < 12)
		{
			return false;
		}
		string text2 = text;
		foreach (char c in text2)
		{
			if ((c < '0' || c > '9') && (c < 'a' || c > 'f') && c != '_' && c != '-')
			{
				return false;
			}
		}
		return true;
	}

	private static bool IsNoisePath(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return false;
		}
		string text = path.ToLowerInvariant();
		string[] noiseDirs = _noiseDirs;
		foreach (string value in noiseDirs)
		{
			if (text.Contains(value))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsNoiseRename(string oldN, string newN)
	{
		if (!IsNoiseName(oldN) && !IsNoiseName(newN))
		{
			return IsAtomicSave(oldN, newN);
		}
		return true;
	}

	public static List<ActivityItem> GetRemovableFileEvents(int maxPerVolume = 400, int sinceDays = 14)
	{
		long cutoff = 0L;
		try
		{
			cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, sinceDays)).ToFileTimeUtc();
		}
		catch
		{
		}
		List<char> list = new List<char>();
		DriveInfo[] drives = DriveInfo.GetDrives();
		foreach (DriveInfo driveInfo in drives)
		{
			try
			{
				if (driveInfo.DriveType == DriveType.Removable && driveInfo.IsReady && string.Equals(driveInfo.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
				{
					list.Add(char.ToUpperInvariant(driveInfo.Name[0]));
				}
			}
			catch
			{
			}
		}
		ConcurrentBag<ActivityItem> bag = new ConcurrentBag<ActivityItem>();
		ParallelOptions parallelOptions = new ParallelOptions
		{
			MaxDegreeOfParallelism = Math.Min(2, Math.Max(1, Environment.ProcessorCount - 2))
		};
		Parallel.ForEach(list, parallelOptions, delegate(char letter)
		{
			try
			{
				List<ActivityItem> list3 = new List<ActivityItem>();
				ReadRemovableVolume(letter, list3, maxPerVolume, cutoff);
				foreach (ActivityItem item in list3)
				{
					bag.Add(item);
				}
			}
			catch
			{
			}
		});
		List<ActivityItem> list2 = new List<ActivityItem>(bag);
		list2.Sort((ActivityItem a, ActivityItem b) => b.DateValue.CompareTo(a.DateValue));
		return list2;
	}

	public static List<(char letter, DateTime created)> JournalCreationTimes()
	{
		List<(char, DateTime)> list = new List<(char, DateTime)>();
		foreach (char scanVolume in GetScanVolumes())
		{
			try
			{
				using SafeFileHandle safeFileHandle = CreateFile($"\\\\.\\{scanVolume}:", 2147483648u, 7u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
				if (safeFileHandle.IsInvalid)
				{
					continue;
				}
				int num = Marshal.SizeOf<USN_JOURNAL_DATA_V0>();
				nint num2 = Marshal.AllocHGlobal(num);
				try
				{
					if (DeviceIoControl(safeFileHandle, 590068u, IntPtr.Zero, 0, num2, num, out var _, IntPtr.Zero))
					{
						DateTime dateTime = DateTime.FromFileTimeUtc((long)Marshal.PtrToStructure<USN_JOURNAL_DATA_V0>(num2).UsnJournalID).ToLocalTime();
						if (dateTime.Year >= 2005 && dateTime <= DateTime.Now.AddDays(1.0))
						{
							list.Add((scanVolume, dateTime));
						}
					}
				}
				finally
				{
					Marshal.FreeHGlobal(num2);
				}
			}
			catch
			{
			}
		}
		return list;
	}

	public static List<NameEvent> FindNameEvents(Func<string, bool> match, int sinceDays = 30, int maxResults = 200)
	{
		long cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, sinceDays)).ToFileTimeUtc();
		ConcurrentDictionary<string, NameEvent> byName = new ConcurrentDictionary<string, NameEvent>(StringComparer.OrdinalIgnoreCase);
		Parallel.ForEach(GetScanVolumes(), new ParallelOptions
		{
			MaxDegreeOfParallelism = 2
		}, delegate(char letter)
		{
			try
			{
				ReadNameEvents(letter, match, cutoff, byName);
			}
			catch
			{
			}
		});
		List<NameEvent> list = new List<NameEvent>(byName.Values);
		list.Sort((NameEvent a, NameEvent b) => b.When.CompareTo(a.When));
		if (list.Count > maxResults)
		{
			list.RemoveRange(maxResults, list.Count - maxResults);
		}
		return list;
	}

	private static void ReadNameEvents(char letter, Func<string, bool> match, long cutoff, ConcurrentDictionary<string, NameEvent> byName)
	{
		using SafeFileHandle safeFileHandle = CreateFile($"\\\\.\\{letter}:", 2147483648u, 7u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
		if (safeFileHandle.IsInvalid)
		{
			return;
		}
		int num = Marshal.SizeOf<USN_JOURNAL_DATA_V0>();
		nint num2 = Marshal.AllocHGlobal(num);
		USN_JOURNAL_DATA_V0 uSN_JOURNAL_DATA_V;
		try
		{
			if (!DeviceIoControl(safeFileHandle, 590068u, IntPtr.Zero, 0, num2, num, out var _, IntPtr.Zero))
			{
				return;
			}
			uSN_JOURNAL_DATA_V = Marshal.PtrToStructure<USN_JOURNAL_DATA_V0>(num2);
		}
		finally
		{
			Marshal.FreeHGlobal(num2);
		}
		READ_USN_JOURNAL_DATA_V0 structure = new READ_USN_JOURNAL_DATA_V0
		{
			StartUsn = uSN_JOURNAL_DATA_V.FirstUsn,
			ReasonMask = 8960u,
			UsnJournalID = uSN_JOURNAL_DATA_V.UsnJournalID
		};
		int num3 = Marshal.SizeOf<READ_USN_JOURNAL_DATA_V0>();
		nint num4 = Marshal.AllocHGlobal(num3);
		nint num5 = Marshal.AllocHGlobal(262144);
		Dictionary<string, bool> dictionary = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
		List<(string, long, long, uint)> list = new List<(string, long, long, uint)>();
		try
		{
			int num6 = 0;
			while (num6++ < 40000)
			{
				Marshal.StructureToPtr(structure, num4, fDeleteOld: false);
				if (!DeviceIoControl(safeFileHandle, 590011u, num4, num3, num5, 262144, out var bytesReturned2, IntPtr.Zero) || bytesReturned2 <= 8)
				{
					break;
				}
				long num7 = Marshal.ReadInt64(num5, 0);
				int num9;
				for (int i = 8; i < bytesReturned2; i += num9)
				{
					nint num8 = num5 + i;
					num9 = Marshal.ReadInt32(num8, 0);
					if (num9 <= 0)
					{
						break;
					}
					long num10 = Marshal.ReadInt64(num8, 32);
					if (num10 < cutoff)
					{
						continue;
					}
					ushort num11 = (ushort)Marshal.ReadInt16(num8, 56);
					ushort num12 = (ushort)Marshal.ReadInt16(num8, 58);
					if (num11 == 0)
					{
						continue;
					}
					string text = Marshal.PtrToStringUni(num8 + num12, num11 / 2);
					if (!dictionary.TryGetValue(text, out var value))
					{
						value = false;
						try
						{
							value = match(text);
						}
						catch
						{
						}
						dictionary[text] = value;
					}
					if (value)
					{
						list.Add((text, Marshal.ReadInt64(num8, 16), num10, (uint)Marshal.ReadInt32(num8, 40)));
					}
				}
				if (num7 <= structure.StartUsn || num7 >= uSN_JOURNAL_DATA_V.NextUsn)
				{
					break;
				}
				structure.StartUsn = num7;
			}
		}
		finally
		{
			Marshal.FreeHGlobal(num4);
			Marshal.FreeHGlobal(num5);
		}
		Dictionary<long, string> dictionary2 = new Dictionary<long, string>();
		foreach (var item in list)
		{
			var (name, num13, fileTime, num14) = item;
			if (!dictionary2.TryGetValue(num13, out var folder))
			{
				folder = ResolvePath(safeFileHandle, num13) ?? "";
				dictionary2[num13] = folder;
			}
			DateTime when = DateTime.FromFileTimeUtc(fileTime).ToLocalTime();
			string kind = (((num14 & 0x200) != 0) ? "удалён" : (((num14 & 0x2000) != 0) ? "переименован в это имя" : "создан"));
			byName.AddOrUpdate(name, new NameEvent
			{
				Name = name,
				Folder = folder,
				When = when,
				Kind = kind
			}, (string _, NameEvent old) => (when < old.When) ? old : new NameEvent
			{
				Name = name,
				Folder = (string.IsNullOrEmpty(folder) ? old.Folder : folder),
				When = when,
				Kind = kind
			});
		}
	}

	private static List<char> GetScanVolumes()
	{
		string b = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "C:\\";
		List<char> list = new List<char>();
		DriveInfo[] drives = DriveInfo.GetDrives();
		foreach (DriveInfo driveInfo in drives)
		{
			try
			{
				if (driveInfo.DriveType != DriveType.Fixed || !driveInfo.IsReady || !string.Equals(driveInfo.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				bool flag = string.Equals(driveInfo.Name, b, StringComparison.OrdinalIgnoreCase);
				if (!flag)
				{
					try
					{
						flag = Directory.Exists(driveInfo.Name + "Users");
					}
					catch
					{
					}
				}
				if (flag)
				{
					list.Add(driveInfo.Name[0]);
				}
			}
			catch
			{
			}
		}
		return list;
	}

	public static List<RenameEvent> GetRenames(int maxPerVolume = 500, bool includeNoise = false, int sinceDays = 14)
	{
		long cutoff = 0L;
		try
		{
			cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, sinceDays)).ToFileTimeUtc();
		}
		catch
		{
		}
		string b = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "C:\\";
		List<char> list = new List<char>();
		DriveInfo[] drives = DriveInfo.GetDrives();
		foreach (DriveInfo driveInfo in drives)
		{
			try
			{
				if (driveInfo.DriveType != DriveType.Fixed || !driveInfo.IsReady || !string.Equals(driveInfo.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				bool flag = string.Equals(driveInfo.Name, b, StringComparison.OrdinalIgnoreCase);
				if (!flag)
				{
					try
					{
						flag = Directory.Exists(driveInfo.Name + "Users");
					}
					catch
					{
					}
				}
				if (flag)
				{
					list.Add(driveInfo.Name[0]);
				}
			}
			catch
			{
			}
		}
		ConcurrentBag<RenameEvent> bag = new ConcurrentBag<RenameEvent>();
		ParallelOptions parallelOptions = new ParallelOptions
		{
			MaxDegreeOfParallelism = Math.Min(2, Math.Max(1, Environment.ProcessorCount - 2))
		};
		Parallel.ForEach(list, parallelOptions, delegate(char letter)
		{
			try
			{
				List<RenameEvent> list3 = new List<RenameEvent>();
				ReadVolume(letter, list3, maxPerVolume, includeNoise, cutoff);
				foreach (RenameEvent item in list3)
				{
					bag.Add(item);
				}
			}
			catch
			{
			}
		});
		List<RenameEvent> list2 = new List<RenameEvent>(bag);
		list2.Sort((RenameEvent a, RenameEvent renameEvent) => renameEvent.WhenRaw.CompareTo(a.WhenRaw));
		return list2;
	}

	private static void ReadRemovableVolume(char letter, List<ActivityItem> result, int maxEvents, long cutoffFileTime)
	{
		using SafeFileHandle safeFileHandle = CreateFile($"\\\\.\\{letter}:", 2147483648u, 7u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
		if (safeFileHandle.IsInvalid)
		{
			return;
		}
		int num = Marshal.SizeOf<USN_JOURNAL_DATA_V0>();
		nint num2 = Marshal.AllocHGlobal(num);
		USN_JOURNAL_DATA_V0 uSN_JOURNAL_DATA_V;
		try
		{
			if (!DeviceIoControl(safeFileHandle, 590068u, IntPtr.Zero, 0, num2, num, out var _, IntPtr.Zero))
			{
				return;
			}
			uSN_JOURNAL_DATA_V = Marshal.PtrToStructure<USN_JOURNAL_DATA_V0>(num2);
		}
		finally
		{
			Marshal.FreeHGlobal(num2);
		}
		READ_USN_JOURNAL_DATA_V0 structure = new READ_USN_JOURNAL_DATA_V0
		{
			StartUsn = uSN_JOURNAL_DATA_V.FirstUsn,
			ReasonMask = 13056u,
			ReturnOnlyOnClose = 0u,
			Timeout = 0uL,
			BytesToWaitFor = 0uL,
			UsnJournalID = uSN_JOURNAL_DATA_V.UsnJournalID
		};
		int num3 = Marshal.SizeOf<READ_USN_JOURNAL_DATA_V0>();
		nint num4 = Marshal.AllocHGlobal(num3);
		nint num5 = Marshal.AllocHGlobal(262144);
		Dictionary<long, string> dictionary = new Dictionary<long, string>();
		List<(string, string, long, string)> list = new List<(string, string, long, string)>();
		int num6 = 0;
		try
		{
			while (num6++ < 20000)
			{
				Marshal.StructureToPtr(structure, num4, fDeleteOld: false);
				if (!DeviceIoControl(safeFileHandle, 590011u, num4, num3, num5, 262144, out var bytesReturned2, IntPtr.Zero) || bytesReturned2 <= 8)
				{
					break;
				}
				long num7 = Marshal.ReadInt64(num5, 0);
				int num9;
				for (int i = 8; i < bytesReturned2; i += num9)
				{
					nint num8 = num5 + i;
					num9 = Marshal.ReadInt32(num8, 0);
					if (num9 <= 0)
					{
						break;
					}
					long num10 = Marshal.ReadInt64(num8, 8);
					long num11 = Marshal.ReadInt64(num8, 32);
					uint num12 = (uint)Marshal.ReadInt32(num8, 40);
					ushort num13 = (ushort)Marshal.ReadInt16(num8, 56);
					ushort num14 = (ushort)Marshal.ReadInt16(num8, 58);
					string text = ((num13 > 0) ? Marshal.PtrToStringUni(num8 + num14, num13 / 2) : "");
					if (num11 < cutoffFileTime || string.IsNullOrEmpty(text) || IsNoiseName(text))
					{
						if ((num12 & 0x1000) != 0)
						{
							dictionary[num10] = text;
						}
						continue;
					}
					if ((num12 & 0x2000) != 0)
					{
						dictionary.TryGetValue(num10, out var value);
						dictionary.Remove(num10);
						string item = ((string.IsNullOrEmpty(value) || string.Equals(value, text, StringComparison.OrdinalIgnoreCase)) ? text : (value + " → " + text));
						string text2 = ResolvePath(safeFileHandle, num10) ?? $"{letter}:\\{text}";
						if (!IsNoisePath(text2))
						{
							list.Add((item, text2, num11, "rename"));
						}
					}
					else if ((num12 & 0x1000) != 0)
					{
						dictionary[num10] = text;
					}
					else if ((num12 & 0x100) != 0)
					{
						string text3 = ResolvePath(safeFileHandle, num10) ?? $"{letter}:\\{text}";
						if (!IsNoisePath(text3))
						{
							list.Add((text, text3, num11, "create"));
						}
					}
					else if ((num12 & 0x200) != 0)
					{
						string item2 = $"{letter}:\\{text}";
						list.Add((text, item2, num11, "delete"));
					}
					if (list.Count > maxEvents * 4)
					{
						list.RemoveRange(0, list.Count - maxEvents * 2);
					}
				}
				if (num7 <= structure.StartUsn || num7 >= uSN_JOURNAL_DATA_V.NextUsn)
				{
					break;
				}
				structure.StartUsn = num7;
			}
		}
		finally
		{
			Marshal.FreeHGlobal(num4);
			Marshal.FreeHGlobal(num5);
		}
		for (int j = Math.Max(0, list.Count - maxEvents); j < list.Count; j++)
		{
			(string, string, long, string) tuple = list[j];
			DateTime dateTime;
			try
			{
				dateTime = DateTime.FromFileTimeUtc(tuple.Item3).ToLocalTime();
			}
			catch
			{
				dateTime = DateTime.MinValue;
			}
			string extension = "";
			try
			{
				string path;
				if (!tuple.Item1.Contains('→'))
				{
					(path, _, _, _) = tuple;
				}
				else
				{
					path = tuple.Item2;
				}
				extension = Path.GetExtension(path)?.ToLowerInvariant() ?? "";
			}
			catch
			{
			}
			bool flag = false;
			try
			{
				flag = !string.IsNullOrEmpty(tuple.Item2) && File.Exists(tuple.Item2);
			}
			catch
			{
			}
			string text4 = tuple.Item4 switch
			{
				"create" => "[+] ", 
				"delete" => "[-] ", 
				"rename" => "[~] ", 
				_ => "", 
			};
			result.Add(new ActivityItem
			{
				Name = text4 + tuple.Item1,
				Path = tuple.Item2,
				Date = ((dateTime == DateTime.MinValue) ? "" : dateTime.ToString("dd.MM.yyyy HH:mm:ss")),
				DateValue = dateTime,
				Extension = extension,
				Source = "USB USN",
				IsRemovable = true,
				OnDisk = (flag ? "есть" : "нет")
			});
		}
	}

	private static void ReadVolume(char letter, List<RenameEvent> result, int maxEvents, bool includeNoise, long cutoffFileTime)
	{
		using SafeFileHandle safeFileHandle = CreateFile($"\\\\.\\{letter}:", 2147483648u, 7u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
		if (safeFileHandle.IsInvalid)
		{
			return;
		}
		int num = Marshal.SizeOf<USN_JOURNAL_DATA_V0>();
		nint num2 = Marshal.AllocHGlobal(num);
		USN_JOURNAL_DATA_V0 uSN_JOURNAL_DATA_V;
		try
		{
			if (!DeviceIoControl(safeFileHandle, 590068u, IntPtr.Zero, 0, num2, num, out var _, IntPtr.Zero))
			{
				return;
			}
			uSN_JOURNAL_DATA_V = Marshal.PtrToStructure<USN_JOURNAL_DATA_V0>(num2);
		}
		finally
		{
			Marshal.FreeHGlobal(num2);
		}
		READ_USN_JOURNAL_DATA_V0 structure = new READ_USN_JOURNAL_DATA_V0
		{
			StartUsn = uSN_JOURNAL_DATA_V.FirstUsn,
			ReasonMask = 12288u,
			ReturnOnlyOnClose = 0u,
			Timeout = 0uL,
			BytesToWaitFor = 0uL,
			UsnJournalID = uSN_JOURNAL_DATA_V.UsnJournalID
		};
		int num3 = Marshal.SizeOf<READ_USN_JOURNAL_DATA_V0>();
		nint num4 = Marshal.AllocHGlobal(num3);
		nint num5 = Marshal.AllocHGlobal(262144);
		Dictionary<long, string> dictionary = new Dictionary<long, string>();
		List<(long, string, string, long)> list = new List<(long, string, string, long)>();
		int num6 = 0;
		try
		{
			while (num6++ < 20000)
			{
				Marshal.StructureToPtr(structure, num4, fDeleteOld: false);
				if (!DeviceIoControl(safeFileHandle, 590011u, num4, num3, num5, 262144, out var bytesReturned2, IntPtr.Zero) || bytesReturned2 <= 8)
				{
					break;
				}
				long num7 = Marshal.ReadInt64(num5, 0);
				int num9;
				for (int i = 8; i < bytesReturned2; i += num9)
				{
					nint num8 = num5 + i;
					num9 = Marshal.ReadInt32(num8, 0);
					if (num9 <= 0)
					{
						break;
					}
					long num10 = Marshal.ReadInt64(num8, 8);
					long num11 = Marshal.ReadInt64(num8, 32);
					uint num12 = (uint)Marshal.ReadInt32(num8, 40);
					ushort num13 = (ushort)Marshal.ReadInt16(num8, 56);
					ushort num14 = (ushort)Marshal.ReadInt16(num8, 58);
					string text = ((num13 > 0) ? Marshal.PtrToStringUni(num8 + num14, num13 / 2) : "");
					if ((num12 & 0x2000) != 0)
					{
						if (!dictionary.TryGetValue(num10, out var value))
						{
							continue;
						}
						dictionary.Remove(num10);
						if (num11 >= cutoffFileTime && !string.IsNullOrEmpty(value) && !string.Equals(value, text, StringComparison.OrdinalIgnoreCase) && (includeNoise || !IsNoiseRename(value, text)))
						{
							list.Add((num10, value, text, num11));
							if (list.Count > maxEvents * 4)
							{
								list.RemoveRange(0, list.Count - maxEvents * 2);
							}
						}
					}
					else if ((num12 & 0x1000) != 0)
					{
						dictionary[num10] = text;
					}
				}
				if (num7 <= structure.StartUsn || num7 >= uSN_JOURNAL_DATA_V.NextUsn)
				{
					break;
				}
				structure.StartUsn = num7;
			}
		}
		finally
		{
			Marshal.FreeHGlobal(num4);
			Marshal.FreeHGlobal(num5);
		}
		int num15 = Math.Max(0, list.Count - maxEvents);
		for (int num16 = list.Count - 1; num16 >= num15; num16--)
		{
			(long, string, string, long) tuple = list[num16];
			RenameEvent renameEvent = BuildEvent(safeFileHandle, tuple.Item1, tuple.Item2, tuple.Item3, tuple.Item4);
			if (renameEvent != null && (includeNoise || !IsNoisePath(renameEvent.CurrentPath)))
			{
				result.Add(renameEvent);
			}
		}
	}

	private static RenameEvent BuildEvent(SafeFileHandle vol, long frn, string oldName, string newName, long ts)
	{
		RenameEvent renameEvent = new RenameEvent
		{
			OldName = oldName,
			NewName = newName
		};
		try
		{
			renameEvent.WhenRaw = DateTime.FromFileTimeUtc(ts).ToLocalTime();
			renameEvent.When = renameEvent.WhenRaw.ToString("dd.MM.yyyy HH:mm");
		}
		catch
		{
			renameEvent.When = "";
		}
		string text = ResolvePath(vol, frn);
		if (!string.IsNullOrEmpty(text) && string.Equals(Path.GetFileName(text), newName, StringComparison.OrdinalIgnoreCase))
		{
			renameEvent.CurrentPath = text;
			renameEvent.OnDisk = "есть";
		}
		else
		{
			renameEvent.CurrentPath = text ?? "";
			renameEvent.OnDisk = "нет";
		}
		return renameEvent;
	}

	private static string ResolvePath(SafeFileHandle vol, long frn)
	{
		FILE_ID_DESCRIPTOR id = new FILE_ID_DESCRIPTOR
		{
			dwSize = (uint)Marshal.SizeOf<FILE_ID_DESCRIPTOR>(),
			Type = 0,
			FileId = frn
		};
		try
		{
			using SafeFileHandle safeFileHandle = OpenFileById(vol, ref id, 0u, 7u, IntPtr.Zero, 33554432u);
			if (safeFileHandle.IsInvalid)
			{
				return null;
			}
			StringBuilder stringBuilder = new StringBuilder(1024);
			if (GetFinalPathNameByHandle(safeFileHandle, stringBuilder, stringBuilder.Capacity, 0u) <= 0)
			{
				return null;
			}
			string text = stringBuilder.ToString();
			if (text.StartsWith("\\\\?\\"))
			{
				text = text.Substring(4);
			}
			return text;
		}
		catch
		{
			return null;
		}
	}
}
