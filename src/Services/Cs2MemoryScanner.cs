// ghost.ggCHECKER — Сканирование памяти процесса CS2.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GhostChecker.Services;

/// <summary>
/// Сканирование памяти процесса CS2.
/// </summary>
public static class Cs2MemoryScanner
{
	public sealed class Finding
	{
		public string Level { get; set; } = "info";

		public string Kind { get; set; } = "";

		public string Title { get; set; } = "";

		public string Detail { get; set; } = "";

		public string Address { get; set; } = "";

		public string Size { get; set; } = "";

		public string Pathname { get; set; } = "";

		public int Count { get; set; } = 1;

		public double SizeKb { get; set; }

		public string TagText
		{
			get
			{
				string level = Level;
				if (!(level == "alert"))
				{
					if (level == "warn")
					{
						return "ВНИМАНИЕ";
					}
					return "ИНФО";
				}
				return "ЧИТ";
			}
		}
	}

	public sealed class Result
	{
		public bool Cs2Running { get; set; }

		public int Pid { get; set; }

		public string ProcessPath { get; set; } = "";

		public string Verdict { get; set; } = "clean";

		public string Summary { get; set; } = "";

		public string Error { get; set; }

		public List<Finding> Findings { get; set; } = new List<Finding>();

		public List<Finding> PatchedFiles { get; set; } = new List<Finding>();

		public List<Finding> OverlayPatches { get; set; } = new List<Finding>();

		public int OverlayPatchCount { get; set; }

		public int ModulesChecked { get; set; }

		public int RegionsScanned { get; set; }

		public bool UsedWow64Bridge { get; set; }

		public bool PebWalkOk { get; set; }

		public uint Score { get; set; }

		public IEnumerable<Finding> AllRows
		{
			get
			{
				foreach (Finding patchedFile in PatchedFiles)
				{
					yield return patchedFile;
				}
				foreach (Finding overlayPatch in OverlayPatches)
				{
					yield return overlayPatch;
				}
				foreach (Finding finding in Findings)
				{
					yield return finding;
				}
			}
		}
	}

	private sealed class RemoteModule
	{
		public ulong Base;

		public uint SizeOfImage;

		public string FullPath = "";

		public string Name = "";

		public bool OnDisk;
	}

	private sealed class ModuleMap
	{
		private readonly List<(ulong Base, ulong End, string Name)> _sorted = new List<(ulong, ulong, string)>();

		public static ModuleMap Build(IEnumerable<RemoteModule> modules)
		{
			ModuleMap moduleMap = new ModuleMap();
			foreach (RemoteModule module in modules)
			{
				ulong item = module.Base + module.SizeOfImage;
				moduleMap._sorted.Add((module.Base, item, (module.Name ?? "").ToLowerInvariant()));
			}
			moduleMap._sorted.Sort(((ulong Base, ulong End, string Name) a, (ulong Base, ulong End, string Name) b) => a.Base.CompareTo(b.Base));
			return moduleMap;
		}

		public string Owner(ulong address)
		{
			int num = 0;
			int num2 = _sorted.Count;
			while (num < num2)
			{
				int num3 = (num + num2) / 2;
				if (_sorted[num3].Base <= address)
				{
					num = num3 + 1;
				}
				else
				{
					num2 = num3;
				}
			}
			int num4 = num - 1;
			if (num4 < 0)
			{
				return null;
			}
			(ulong, ulong, string) tuple = _sorted[num4];
			if (address < tuple.Item1 || address >= tuple.Item2)
			{
				return null;
			}
			return tuple.Item3;
		}
	}

	private sealed class RegionInfo
	{
		public ulong Size;

		public bool Writable;

		public bool Owned;

		public double Entropy;

		public int Prologues;

		public int StrongPrologues;

		public bool HasPeHeader;
	}

	private sealed class Patch
	{
		public string Module;

		public string Path;

		public ulong Base;

		public bool JumpsOutside;

		public string HookOwner;
	}

	private sealed class PeInfo
	{
		public ulong ImageBase;

		public uint TextVa;

		public uint TextVSize;

		public uint TextRaw;

		public uint TextRawSize;

		public uint RelocRva;

		public uint RelocSize;

		public List<(uint Va, uint VSize, uint Raw, uint RawSize)> Sections = new List<(uint, uint, uint, uint)>();
	}

	private sealed class DiffResult
	{
		public List<Patch> Game = new List<Patch>();

		public List<Patch> OverlayPatches = new List<Patch>();

		public int Overlay;
	}

	private struct MEMORY_BASIC_INFORMATION
	{
		public nuint BaseAddress;

		public nuint AllocationBase;

		public uint AllocationProtect;

		public nuint RegionSize;

		public uint State;

		public uint Protect;

		public uint Type;
	}

	private struct SYSTEM_INFO
	{
		public ushort wProcessorArchitecture;

		public ushort wReserved;

		public uint dwPageSize;

		public nuint lpMinimumApplicationAddress;

		public nuint lpMaximumApplicationAddress;

		public nuint dwActiveProcessorMask;

		public uint dwNumberOfProcessors;

		public uint dwProcessorType;

		public uint dwAllocationGranularity;

		public ushort wProcessorLevel;

		public ushort wProcessorRevision;
	}

	private const uint ProcessVmRead = 16u;

	private const uint ProcessQueryInformation = 1024u;

	private const uint ProcessQueryLimitedInformation = 4096u;

	private const uint MemCommit = 4096u;

	private const uint MemPrivate = 131072u;

	private const uint PageExecute = 16u;

	private const uint PageExecuteRead = 32u;

	private const uint PageExecuteReadWrite = 64u;

	private const uint PageExecuteWriteCopy = 128u;

	private const uint PageNoAccess = 1u;

	private const uint PageGuard = 256u;

	private const uint ScoreCheat = 80u;

	private const uint ScoreSuspicious = 40u;

	private const int RegionMinBytes = 32768;

	private const double RegionMinEntropy = 4.0;

	private const int RwxPrologueLimit = 100;

	private const int SampleBytes = 65536;

	private const int MaxPerModule = 128;

	private const ulong MaxUserAddressFallback = 140737488289792uL;

	private static readonly string[] GameModules = new string[6] { "client.dll", "engine2.dll", "inputsystem.dll", "schemasystem.dll", "tier0.dll", "cs2.exe" };

	private static readonly string[] OverlayModules = new string[4] { "dxgi.dll", "d3d11.dll", "user32.dll", "ntdll.dll" };

	private static readonly byte[][] StrongProloguePatterns = new byte[4][]
	{
		new byte[4] { 72, 137, 92, 36 },
		new byte[5] { 64, 83, 72, 131, 236 },
		new byte[4] { 72, 137, 76, 36 },
		new byte[4] { 72, 137, 84, 36 }
	};

	private const int ForeignMinStrongPrologues = 16;

	private static readonly byte[][] ProloguePatterns = new byte[6][]
	{
		new byte[4] { 72, 137, 92, 36 },
		new byte[5] { 64, 83, 72, 131, 236 },
		new byte[3] { 72, 131, 236 },
		new byte[4] { 72, 137, 76, 36 },
		new byte[4] { 85, 72, 139, 236 },
		new byte[4] { 72, 137, 84, 36 }
	};

	private static readonly (string Marker, string Label)[] KnownOverlayHooks = new(string, string)[17]
	{
		("gameoverlayrenderer", "Steam"),
		("discordhook", "Discord"),
		("discord_hook", "Discord"),
		("nvspcap", "NVIDIA ShadowPlay"),
		("nvcamera", "NVIDIA Ansel"),
		("nvoverlay", "NVIDIA"),
		("rtsshooks", "RivaTuner / MSI Afterburner"),
		("graphics-hook", "OBS"),
		("overwolf", "Overwolf"),
		("medal", "Medal"),
		("bdcap", "Bandicam"),
		("action_x64", "Mirillis Action"),
		("fraps", "Fraps"),
		("xsplit", "XSplit"),
		("amdxc", "AMD"),
		("amdrs", "AMD Radeon Software"),
		("gameoverlay", "Steam")
	};

	private static bool IsGameOwnModule(string module)
	{
		if (string.IsNullOrEmpty(module))
		{
			return false;
		}
		if (!module.Equals("cs2.exe", StringComparison.OrdinalIgnoreCase))
		{
			return GameModules.Any((string g) => g.Equals(module, StringComparison.OrdinalIgnoreCase));
		}
		return true;
	}

	private static string OverlayLabel(string module)
	{
		if (string.IsNullOrEmpty(module))
		{
			return null;
		}
		string text = module.ToLowerInvariant();
		(string, string)[] knownOverlayHooks = KnownOverlayHooks;
		for (int i = 0; i < knownOverlayHooks.Length; i++)
		{
			var (value, result) = knownOverlayHooks[i];
			if (text.Contains(value))
			{
				return result;
			}
		}
		return null;
	}

	public static Result Scan(CheatDatabase db, Action<string> progress = null)
	{
		Result result = new Result();
		progress?.Invoke("Фаза: поиск cs2.exe…");
		if (!TryFindCs2(out var pid, out var path))
		{
			result.Cs2Running = false;
			result.Verdict = "clean";
			result.Error = "not_running";
			result.Summary = "CS2 не запущена. Запустите игру и повторите скан памяти.";
			return result;
		}
		result.Cs2Running = true;
		result.Pid = pid;
		result.ProcessPath = path ?? "";
		result.UsedWow64Bridge = false;
		if (!Environment.Is64BitProcess)
		{
			result.Error = "need_x64";
			result.Verdict = "clean";
			result.Summary = "Нужна x64-сборка чекера для полного скана памяти CS2.";
			result.Findings.Add(Warn("access", "need_x64", result.Summary));
			return result;
		}
		progress?.Invoke("Фаза: OpenProcess…");
		nint num = OpenProcess(5136u, inheritHandle: false, pid);
		if (num == IntPtr.Zero)
		{
			num = OpenProcess(1040u, inheritHandle: false, pid);
		}
		if (num == IntPtr.Zero)
		{
			num = OpenProcess(4112u, inheritHandle: false, pid);
		}
		if (num == IntPtr.Zero)
		{
			int lastWin32Error = Marshal.GetLastWin32Error();
			result.Error = ((lastWin32Error == 5) ? "access_denied" : "open_failed");
			result.Verdict = "clean";
			result.Summary = ((result.Error == "access_denied") ? "Нет доступа к cs2.exe (нужен админ / мешает античит)." : "Не удалось открыть cs2.exe.");
			result.Findings.Add(Warn("access", result.Error, result.Summary));
			return result;
		}
		try
		{
			progress?.Invoke("Фаза: модули…");
			List<RemoteModule> list = EnumRemoteModules(num, pid);
			result.PebWalkOk = list.Count > 0 && list.Any((RemoteModule m) => m.Base != 0);
			result.ModulesChecked = list.Count;
			if (list.Count == 0)
			{
				result.Error = "open_failed";
				result.Verdict = "clean";
				result.Summary = "Список модулей пуст — скан прерван.";
				return result;
			}
			ModuleMap map = ModuleMap.Build(list);
			progress?.Invoke("Фаза: text_diff (.text ↔ диск)…");
			DiffResult diffResult = ScanTextDiff(num, list, map);
			progress?.Invoke("Фаза: regions…");
			List<RegionInfo> source = ScanRegions(num, map, result);
			uint num2 = 0u;
			if (diffResult.Game.Count > 0)
			{
				num2 = SaturatingAdd(num2, 100u);
				foreach (string name in diffResult.Game.Select((Patch p) => p.Module).Distinct<string>(StringComparer.OrdinalIgnoreCase).OrderBy<string, string>((string n) => n, StringComparer.OrdinalIgnoreCase)
					.ToList())
				{
					Patch patch = diffResult.Game.First((Patch p) => string.Equals(p.Module, name, StringComparison.OrdinalIgnoreCase));
					int num3 = diffResult.Game.Count((Patch p) => string.Equals(p.Module, name, StringComparison.OrdinalIgnoreCase));
					result.PatchedFiles.Add(new Finding
					{
						Level = "alert",
						Kind = "patched_file",
						Title = name,
						Detail = $"patched_files: .text память ≠ диск ({num3} участок(ов))",
						Pathname = (patch.Path ?? ""),
						Address = FmtAddr(patch.Base),
						Count = num3
					});
				}
				result.Findings.Add(FindingKind("code_patched", (uint)diffResult.Game.Count, null, high: true));
				int num4 = diffResult.Game.Count((Patch p) => p.JumpsOutside);
				if (num4 > 0)
				{
					result.Findings.Add(FindingKind("code_redirected", (uint)num4, null, high: true));
				}
			}
			List<RegionInfo> list2 = source.Where((RegionInfo r) => !r.Owned && !r.Writable && r.Size >= 32768 && r.Entropy > 4.0).ToList();
			List<RegionInfo> list3 = list2.Where((RegionInfo r) => r.HasPeHeader || r.StrongPrologues >= 16).ToList();
			if (list3.Count > 0)
			{
				ulong num5 = 0uL;
				foreach (RegionInfo item in list3)
				{
					num5 += item.Size / 1024;
				}
				num2 = SaturatingAdd(num2, 80u);
				result.Findings.Add(FindingKind("foreign_code", (uint)list3.Count, (uint)Math.Min(num5, 4294967295uL), high: true));
			}
			int num6 = list2.Count - list3.Count;
			if (num6 > 0)
			{
				result.Findings.Add(Info("jit_code", "jit_code", $"jit_code: count={num6} — исполняемая память без признаков скомпилированного модуля (обычно JIT V8/драйвера). В вердикт не входит."));
			}
			int num7 = source.Count((RegionInfo r) => r.HasPeHeader && !r.Owned);
			if (num7 > 0)
			{
				num2 = SaturatingAdd(num2, 90u);
				result.Findings.Add(FindingKind("hidden_module", (uint)num7, null, high: true));
			}
			List<RegionInfo> list4 = source.Where((RegionInfo r) => r.Writable && r.Size >= 32768 && r.Prologues >= 100).ToList();
			if (list4.Count > 0)
			{
				num2 = SaturatingAdd(num2, 40u);
				result.Findings.Add(FindingKind("writable_code", (uint)list4.Count, null, high: false));
			}
			result.OverlayPatchCount = diffResult.Overlay;
			foreach (IGrouping<string, Patch> item2 in from p in diffResult.OverlayPatches
				group p by p.Module + "|" + (p.HookOwner ?? (p.JumpsOutside ? "<outside>" : "")))
			{
				Patch patch2 = item2.First();
				int num8 = item2.Count();
				string text = OverlayLabel(patch2.HookOwner);
				string level;
				string text2;
				if (text != null)
				{
					level = "info";
					text2 = $"overlay_patches: перехват оверлея {text} ({patch2.HookOwner}) — норма";
				}
				else if (IsGameOwnModule(patch2.HookOwner))
				{
					level = "info";
					text2 = "overlay_patches: перехват самой игры (" + patch2.HookOwner + ") — норма";
				}
				else if (patch2.JumpsOutside)
				{
					level = "warn";
					text2 = "overlay_patches: .text патч + прыжок в память вне модулей — владелец перехвата неизвестен";
				}
				else if (!string.IsNullOrEmpty(patch2.HookOwner) && !string.Equals(patch2.HookOwner, patch2.Module, StringComparison.OrdinalIgnoreCase))
				{
					level = "warn";
					text2 = "overlay_patches: перехват ведёт в модуль " + patch2.HookOwner + " — проверьте, что это за программа";
				}
				else
				{
					level = "warn";
					text2 = "overlay_patches: .text патч (dxgi/d3d11/user32/ntdll)";
				}
				result.OverlayPatches.Add(new Finding
				{
					Level = level,
					Kind = "overlay_patch",
					Title = patch2.Module,
					Detail = ((num8 > 1) ? (text2 + $" · {num8} шт.") : text2),
					Pathname = (patch2.Path ?? ""),
					Address = FmtAddr(patch2.Base),
					Count = num8
				});
			}
			result.Score = num2;
			switch (num2)
			{
			default:
				result.Verdict = "cheat";
				break;
			case 40u:
			case 41u:
			case 42u:
			case 43u:
			case 44u:
			case 45u:
			case 46u:
			case 47u:
			case 48u:
			case 49u:
			case 50u:
			case 51u:
			case 52u:
			case 53u:
			case 54u:
			case 55u:
			case 56u:
			case 57u:
			case 58u:
			case 59u:
			case 60u:
			case 61u:
			case 62u:
			case 63u:
			case 64u:
			case 65u:
			case 66u:
			case 67u:
			case 68u:
			case 69u:
			case 70u:
			case 71u:
			case 72u:
			case 73u:
			case 74u:
			case 75u:
			case 76u:
			case 77u:
			case 78u:
			case 79u:
				result.Verdict = "suspicious";
				break;
			case 0u:
			case 1u:
			case 2u:
			case 3u:
			case 4u:
			case 5u:
			case 6u:
			case 7u:
			case 8u:
			case 9u:
			case 10u:
			case 11u:
			case 12u:
			case 13u:
			case 14u:
			case 15u:
			case 16u:
			case 17u:
			case 18u:
			case 19u:
			case 20u:
			case 21u:
			case 22u:
			case 23u:
			case 24u:
			case 25u:
			case 26u:
			case 27u:
			case 28u:
			case 29u:
			case 30u:
			case 31u:
			case 32u:
			case 33u:
			case 34u:
			case 35u:
			case 36u:
			case 37u:
			case 38u:
			case 39u:
				result.Verdict = "clean";
				break;
			}
			result.Findings = Order(result.Findings);
			result.PatchedFiles = Order(result.PatchedFiles);
			result.OverlayPatches = Order(result.OverlayPatches);
			result.Summary = $"verdict={result.Verdict} · score={num2} · findings={result.Findings.Count} · patched_files={result.PatchedFiles.Count} · overlay_patches={result.OverlayPatchCount} · modules={result.ModulesChecked} · regions={result.RegionsScanned}";
			return result;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	private static Finding FindingKind(string kind, uint count, uint? sizeKb, bool high)
	{
		return new Finding
		{
			Level = (high ? "alert" : "warn"),
			Kind = kind,
			Title = kind,
			Detail = (sizeKb.HasValue ? $"{kind}: count={count}, size_kb={sizeKb.Value}" : $"{kind}: count={count}"),
			Count = (int)count,
			SizeKb = sizeKb.GetValueOrDefault(),
			Size = (sizeKb.HasValue ? $"{sizeKb.Value} KB" : "")
		};
	}

	private static Finding Warn(string kind, string title, string detail)
	{
		return new Finding
		{
			Level = "warn",
			Kind = kind,
			Title = title,
			Detail = detail
		};
	}

	private static Finding Info(string kind, string title, string detail)
	{
		return new Finding
		{
			Level = "info",
			Kind = kind,
			Title = title,
			Detail = detail
		};
	}

	private static List<Finding> Order(List<Finding> list)
	{
		return (from f in list
			orderby (!(f.Level == "alert")) ? ((f.Level == "warn") ? 1 : 2) : 0, f.Kind, f.Title
			select f).ToList();
	}

	private static uint SaturatingAdd(uint a, uint b)
	{
		if (a <= (uint)(-1 - (int)b))
		{
			return a + b;
		}
		return uint.MaxValue;
	}

	private static DiffResult ScanTextDiff(nint handle, List<RemoteModule> modules, ModuleMap map)
	{
		DiffResult diffResult = new DiffResult();
		HashSet<string> hashSet = new HashSet<string>(GameModules, StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet2 = new HashSet<string>(OverlayModules, StringComparer.OrdinalIgnoreCase);
		foreach (RemoteModule module in modules)
		{
			string item = (module.Name ?? "").ToLowerInvariant();
			if (hashSet.Contains(item))
			{
				diffResult.Game.AddRange(CompareModule(handle, module, map));
			}
			else if (hashSet2.Contains(item))
			{
				List<Patch> list = CompareModule(handle, module, map);
				diffResult.Overlay += list.Count;
				diffResult.OverlayPatches.AddRange(list);
			}
		}
		return diffResult;
	}

	private static List<Patch> CompareModule(nint handle, RemoteModule module, ModuleMap map)
	{
		List<Patch> list = new List<Patch>();
		if (!module.OnDisk || string.IsNullOrEmpty(module.FullPath) || module.Base == 0L)
		{
			return list;
		}
		byte[] bytes;
		byte[] memory;
		int start;
		HashSet<uint> relocated;
		PeInfo info;
		try
		{
			bytes = File.ReadAllBytes(module.FullPath);
		}
		catch
		{
			return list;
		}
		bool Same(int at)
		{
			if (at >= memory.Length || start + at >= bytes.Length || bytes[start + at] != memory[at])
			{
				return relocated.Contains(info.TextVa + (uint)at);
			}
			return true;
		}
		if (!TryParsePe(bytes, out info) || info.TextRawSize == 0)
		{
			return list;
		}
		int num = (int)Math.Min(info.TextRawSize, (info.TextVSize == 0) ? info.TextRawSize : info.TextVSize);
		if (num <= 0)
		{
			return list;
		}
		start = (int)info.TextRaw;
		if (start < 0 || start + num > bytes.Length)
		{
			return list;
		}
		ulong num2 = module.Base + info.TextVa;
		memory = ReadMemoryBytes(handle, num2, num);
		if (memory.Length == 0)
		{
			return list;
		}
		relocated = ((module.Base == info.ImageBase) ? new HashSet<uint>() : RelocatedRvas(info, bytes));
		int num3 = Math.Min(num, memory.Length);
		int i = 0;
		while (i < num3)
		{
			if (Same(i))
			{
				i++;
				continue;
			}
			int num4 = i;
			for (; i < num3 && !Same(i); i++)
			{
			}
			if (list.Count >= 128)
			{
				break;
			}
			int num5 = Math.Min(num4 + 8, num3);
			ulong? num6 = null;
			if (num5 > num4)
			{
				byte[] array = new byte[num5 - num4];
				Buffer.BlockCopy(memory, num4, array, 0, array.Length);
				num6 = JumpTarget(array, num2 + (ulong)num4);
			}
			string text = null;
			bool jumpsOutside = false;
			if (num6.HasValue)
			{
				ulong address = FollowTrampoline(handle, num2 + (ulong)num4, map);
				text = map.Owner(address);
				jumpsOutside = text == null;
			}
			list.Add(new Patch
			{
				Module = (module.Name ?? "").ToLowerInvariant(),
				Path = module.FullPath,
				Base = module.Base,
				JumpsOutside = jumpsOutside,
				HookOwner = text
			});
		}
		return list;
	}

	private static ulong FollowTrampoline(nint handle, ulong address, ModuleMap map)
	{
		ulong num = address;
		for (int i = 0; i < 4; i++)
		{
			if (i > 0 && map.Owner(num) != null)
			{
				return num;
			}
			byte[] array = ReadMemoryBytes(handle, num, 16);
			if (array.Length < 6)
			{
				return num;
			}
			ulong? num2 = null;
			if (array[0] == 233)
			{
				int num3 = BitConverter.ToInt32(array, 1);
				num2 = ((num3 >= 0) ? (num + 5 + (ulong)num3) : (num + 5 - (ulong)(-num3)));
			}
			else if (array[0] == byte.MaxValue && array[1] == 37)
			{
				int num4 = BitConverter.ToInt32(array, 2);
				ulong address2 = ((num4 >= 0) ? (num + 6 + (ulong)num4) : (num + 6 - (ulong)(-num4)));
				byte[] array2 = ReadMemoryBytes(handle, address2, 8);
				if (array2.Length == 8)
				{
					num2 = BitConverter.ToUInt64(array2, 0);
				}
			}
			else if (array.Length >= 12 && array[0] == 72 && array[1] == 184 && array[10] == byte.MaxValue && array[11] == 224)
			{
				num2 = BitConverter.ToUInt64(array, 2);
			}
			if (!num2.HasValue || num2.Value == 0L || num2.Value == num)
			{
				if (i != 0)
				{
					return num;
				}
				return address;
			}
			num = num2.Value;
		}
		return num;
	}

	private static ulong? JumpTarget(byte[] memory, ulong address)
	{
		if (memory == null || memory.Length == 0)
		{
			return null;
		}
		if (memory[0] == 233)
		{
			if (memory.Length < 5)
			{
				return null;
			}
			byte[] array = new byte[4];
			Buffer.BlockCopy(memory, 1, array, 0, 4);
			return Relative(address + 5, array);
		}
		if (memory[0] == byte.MaxValue && memory.Length >= 6 && memory[1] == 37)
		{
			byte[] array2 = new byte[4];
			Buffer.BlockCopy(memory, 2, array2, 0, 4);
			return Relative(address + 6, array2);
		}
		return null;
		static ulong? Relative(ulong baseAddr, byte[] raw)
		{
			if (raw == null || raw.Length < 4)
			{
				return null;
			}
			int num = BitConverter.ToInt32(raw, 0);
			return (num >= 0) ? (baseAddr + (ulong)num) : (baseAddr - (ulong)(-num));
		}
	}

	private static bool TryParsePe(byte[] bytes, out PeInfo info)
	{
		info = null;
		if (bytes == null || bytes.Length < 64 || bytes[0] != 77 || bytes[1] != 90)
		{
			return false;
		}
		int num = BitConverter.ToInt32(bytes, 60);
		if (num <= 0 || num + 24 >= bytes.Length)
		{
			return false;
		}
		if (bytes[num] != 80 || bytes[num + 1] != 69 || bytes[num + 2] != 0 || bytes[num + 3] != 0)
		{
			return false;
		}
		int num2 = num + 4;
		ushort val = BitConverter.ToUInt16(bytes, num2 + 2);
		ushort num3 = BitConverter.ToUInt16(bytes, num2 + 16);
		int num4 = num2 + 20;
		if (num4 + 2 > bytes.Length)
		{
			return false;
		}
		ulong imageBase;
		int num5;
		switch (BitConverter.ToUInt16(bytes, num4))
		{
		case 523:
			if (num4 + 32 > bytes.Length)
			{
				return false;
			}
			imageBase = BitConverter.ToUInt64(bytes, num4 + 24);
			num5 = num4 + 112;
			break;
		case 267:
			if (num4 + 32 > bytes.Length)
			{
				return false;
			}
			imageBase = BitConverter.ToUInt32(bytes, num4 + 28);
			num5 = num4 + 96;
			break;
		default:
			return false;
		}
		uint relocRva = 0u;
		uint relocSize = 0u;
		if (num5 + 48 <= bytes.Length)
		{
			relocRva = BitConverter.ToUInt32(bytes, num5 + 40);
			relocSize = BitConverter.ToUInt32(bytes, num5 + 44);
		}
		int num6 = num4 + num3;
		PeInfo peInfo = new PeInfo
		{
			ImageBase = imageBase,
			RelocRva = relocRva,
			RelocSize = relocSize
		};
		int num7 = Math.Min(val, (ushort)96);
		for (int i = 0; i < num7; i++)
		{
			int num8 = num6 + i * 40;
			if (num8 + 40 > bytes.Length)
			{
				break;
			}
			string text = Encoding.ASCII.GetString(bytes, num8, 8).TrimEnd('\0').ToLowerInvariant();
			uint num9 = BitConverter.ToUInt32(bytes, num8 + 8);
			uint num10 = BitConverter.ToUInt32(bytes, num8 + 12);
			uint num11 = BitConverter.ToUInt32(bytes, num8 + 16);
			uint num12 = BitConverter.ToUInt32(bytes, num8 + 20);
			peInfo.Sections.Add((num10, num9, num12, num11));
			if (text == ".text")
			{
				peInfo.TextVa = num10;
				peInfo.TextVSize = num9;
				peInfo.TextRaw = num12;
				peInfo.TextRawSize = num11;
			}
		}
		if (peInfo.TextRawSize == 0)
		{
			return false;
		}
		info = peInfo;
		return true;
	}

	private static int? RvaToOffset(PeInfo pe, uint rva)
	{
		foreach (var section in pe.Sections)
		{
			uint num = Math.Max(section.VSize, section.RawSize);
			if (rva >= section.Va && rva < section.Va + num)
			{
				return (int)(section.Raw + (rva - section.Va));
			}
		}
		return null;
	}

	private static HashSet<uint> RelocatedRvas(PeInfo pe, byte[] bytes)
	{
		HashSet<uint> hashSet = new HashSet<uint>();
		if (pe.RelocRva == 0 || pe.RelocSize == 0)
		{
			return hashSet;
		}
		int? num = RvaToOffset(pe, pe.RelocRva);
		if (!num.HasValue)
		{
			return hashSet;
		}
		int value = num.Value;
		int num2 = Math.Min(bytes.Length, value + (int)pe.RelocSize);
		int num3 = value;
		while (num3 + 8 <= num2)
		{
			uint num4 = BitConverter.ToUInt32(bytes, num3);
			uint num5 = BitConverter.ToUInt32(bytes, num3 + 4);
			if (num5 < 8)
			{
				break;
			}
			int num6 = Math.Min(num2, num3 + (int)num5);
			for (int i = num3 + 8; i + 2 <= num6; i += 2)
			{
				ushort num7 = BitConverter.ToUInt16(bytes, i);
				uint num8 = (num7 >> 12) switch
				{
					10 => 8u, 
					3 => 4u, 
					_ => 0u, 
				};
				uint num9 = num4 + (uint)(num7 & 0xFFF);
				for (uint num10 = 0u; num10 < num8; num10++)
				{
					hashSet.Add(num9 + num10);
				}
			}
			num3 = Math.Max(num6, num3 + 8);
		}
		return hashSet;
	}

	private static List<RegionInfo> ScanRegions(nint handle, ModuleMap map, Result result)
	{
		List<RegionInfo> list = new List<RegionInfo>();
		ulong maxUserAddress = GetMaxUserAddress();
		ulong num = 0uL;
		int num2 = 0;
		ulong baseAddr;
		ulong regionSize;
		uint state;
		uint protect;
		uint type;
		while (num < maxUserAddress && num2 < 400000 && QueryRegion(handle, num, out baseAddr, out regionSize, out state, out protect, out type) && regionSize != 0L)
		{
			ulong num3 = baseAddr + regionSize;
			if (num3 <= num)
			{
				break;
			}
			if (state == 4096 && type == 131072 && IsExecutable(protect) && (protect & 0x100) == 0 && (protect & 0xFF) != 1)
			{
				result.RegionsScanned++;
				int size = (int)Math.Min(regionSize, 65536uL);
				byte[] array = ReadMemoryBytes(handle, baseAddr, size);
				if (array.Length != 0)
				{
					list.Add(new RegionInfo
					{
						Size = regionSize,
						Writable = IsWritableExecutable(protect),
						Owned = (map.Owner(baseAddr) != null),
						Entropy = Entropy(array),
						Prologues = CountPrologues(array),
						StrongPrologues = CountPatterns(array, StrongProloguePatterns),
						HasPeHeader = HasPeHeader(array)
					});
				}
			}
			num = num3;
			num2++;
		}
		return list;
	}

	private static ulong GetMaxUserAddress()
	{
		try
		{
			GetSystemInfo(out var lpSystemInfo);
			ulong num = ((UIntPtr)lpSystemInfo.lpMaximumApplicationAddress).ToUInt64();
			return (num == 0L) ? 140737488289792uL : num;
		}
		catch
		{
			return 140737488289792uL;
		}
	}

	private static bool IsExecutable(uint protect)
	{
		uint num = protect & 0xFF;
		if (num != 16 && num != 32 && num != 64)
		{
			return num == 128;
		}
		return true;
	}

	private static bool IsWritableExecutable(uint protect)
	{
		uint num = protect & 0xFF;
		if (num != 64)
		{
			return num == 128;
		}
		return true;
	}

	private static double Entropy(byte[] buffer)
	{
		if (buffer == null || buffer.Length == 0)
		{
			return 0.0;
		}
		int[] array = new int[256];
		foreach (byte b in buffer)
		{
			array[b]++;
		}
		double num = buffer.Length;
		double num2 = 0.0;
		for (int j = 0; j < 256; j++)
		{
			if (array[j] != 0)
			{
				double num3 = (double)array[j] / num;
				num2 -= num3 * Math.Log(num3, 2.0);
			}
		}
		return num2;
	}

	private static int CountPrologues(byte[] buffer)
	{
		return CountPatterns(buffer, ProloguePatterns);
	}

	private static int CountPatterns(byte[] buffer, byte[][] patterns)
	{
		if (buffer == null || buffer.Length == 0)
		{
			return 0;
		}
		int num = 0;
		foreach (byte[] array in patterns)
		{
			if (buffer.Length < array.Length)
			{
				continue;
			}
			for (int j = 0; j <= buffer.Length - array.Length; j++)
			{
				bool flag = true;
				for (int k = 0; k < array.Length; k++)
				{
					if (buffer[j + k] != array[k])
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					num++;
				}
			}
		}
		return num;
	}

	private static bool HasPeHeader(byte[] buffer)
	{
		if (buffer == null || buffer.Length < 64 || buffer[0] != 77 || buffer[1] != 90)
		{
			return false;
		}
		int num = BitConverter.ToInt32(buffer, 60);
		if (num < 0 || num + 2 > buffer.Length)
		{
			return false;
		}
		if (buffer[num] == 80)
		{
			return buffer[num + 1] == 69;
		}
		return false;
	}

	private static List<RemoteModule> EnumRemoteModules(nint handle, int pid)
	{
		List<RemoteModule> list = new List<RemoteModule>();
		try
		{
			using Process process = Process.GetProcessById(pid);
			foreach (ProcessModule module in process.Modules)
			{
				try
				{
					string text = module.FileName ?? "";
					list.Add(new RemoteModule
					{
						Base = (ulong)((IntPtr)module.BaseAddress).ToInt64(),
						SizeOfImage = (uint)module.ModuleMemorySize,
						FullPath = text,
						Name = (module.ModuleName ?? Path.GetFileName(text) ?? "").ToLowerInvariant(),
						OnDisk = (!string.IsNullOrEmpty(text) && File.Exists(text))
					});
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		return (from m in list
			group m by m.Name + "|" + (m.FullPath ?? "").ToLowerInvariant() into g
			select g.First() into m
			orderby m.Base
			select m).ToList();
	}

	private static bool TryFindCs2(out int pid, out string path)
	{
		pid = 0;
		path = "";
		try
		{
			Process[] processesByName = Process.GetProcessesByName("cs2");
			try
			{
				if (processesByName.Length == 0)
				{
					return false;
				}
				pid = processesByName[0].Id;
				try
				{
					path = processesByName[0].MainModule?.FileName ?? "";
				}
				catch
				{
				}
				return pid > 0;
			}
			finally
			{
				Process[] array = processesByName;
				for (int i = 0; i < array.Length; i++)
				{
					array[i].Dispose();
				}
			}
		}
		catch
		{
			return false;
		}
	}

	private static string FmtAddr(ulong a)
	{
		if (a != 0L)
		{
			return "0x" + a.ToString("X");
		}
		return "";
	}

	private static byte[] ReadMemoryBytes(nint handle, ulong address, int size)
	{
		if (size <= 0)
		{
			return Array.Empty<byte>();
		}
		byte[] array = new byte[size];
		int num;
		for (int i = 0; i < size; i += num)
		{
			num = Math.Min(262144, size - i);
			byte[] array2 = new byte[num];
			if (!ReadMemory(handle, address + (ulong)i, array2, num))
			{
				if (i == 0)
				{
					return Array.Empty<byte>();
				}
				Array.Resize(ref array, i);
				return array;
			}
			Buffer.BlockCopy(array2, 0, array, i, num);
		}
		return array;
	}

	private static bool QueryRegion(nint handle, ulong address, out ulong baseAddr, out ulong regionSize, out uint state, out uint protect, out uint type)
	{
		baseAddr = 0uL;
		regionSize = 0uL;
		state = 0u;
		protect = 0u;
		type = 0u;
		MEMORY_BASIC_INFORMATION lpBuffer = default(MEMORY_BASIC_INFORMATION);
		if (VirtualQueryEx(handle, (nuint)address, out lpBuffer, (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION>()) == UIntPtr.Zero)
		{
			return false;
		}
		baseAddr = ((UIntPtr)lpBuffer.BaseAddress).ToUInt64();
		regionSize = ((UIntPtr)lpBuffer.RegionSize).ToUInt64();
		state = lpBuffer.State;
		protect = lpBuffer.Protect;
		type = lpBuffer.Type;
		return true;
	}

	private static bool ReadMemory(nint handle, ulong address, byte[] buffer, int size)
	{
		if (size <= 0 || buffer == null || size > buffer.Length)
		{
			return false;
		}
		if (ReadProcessMemory(handle, (nuint)address, buffer, size, out var lpNumberOfBytesRead))
		{
			return lpNumberOfBytesRead > 0;
		}
		return false;
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(nint hObject);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nuint VirtualQueryEx(nint hProcess, nuint lpAddress, out MEMORY_BASIC_INFORMATION lpBuffer, nuint dwLength);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool ReadProcessMemory(nint hProcess, nuint lpBaseAddress, byte[] lpBuffer, int nSize, out int lpNumberOfBytesRead);

	[DllImport("kernel32.dll")]
	private static extern void GetSystemInfo(out SYSTEM_INFO lpSystemInfo);
}
