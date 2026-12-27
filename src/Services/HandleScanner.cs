// ghost.ggCHECKER — Сканер открытых дескрипторов процессов.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GhostChecker.Services;

/// <summary>
/// Сканер открытых дескрипторов процессов.
/// </summary>
public static class HandleScanner
{
	public struct Holder
	{
		public int Pid;

		public uint Access;
	}

	private const int SystemExtendedHandleInformation = 64;

	private const uint STATUS_INFO_LENGTH_MISMATCH = 3221225476u;

	private const uint PROCESS_CREATE_THREAD = 2u;

	private const uint PROCESS_VM_OPERATION = 8u;

	private const uint PROCESS_VM_READ = 16u;

	private const uint PROCESS_VM_WRITE = 32u;

	private const uint PROCESS_DUP_HANDLE = 64u;

	private const uint PROCESS_QUERY_LIMITED_INFORMATION = 4096u;

	public const uint MemoryAccessMask = 58u;

	[DllImport("ntdll.dll")]
	private static extern uint NtQuerySystemInformation(int cls, nint buf, int len, out int retLen);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, int pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(nint h);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool DuplicateHandle(nint srcProc, nint srcHandle, nint dstProc, out nint dstHandle, uint access, bool inherit, uint options);

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentProcess();

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern int GetProcessId(nint h);

	public static bool Describe(uint access, out string text)
	{
		List<string> list = new List<string>();
		if ((access & 0x10) != 0)
		{
			list.Add("чтение памяти");
		}
		if ((access & 0x20) != 0)
		{
			list.Add("запись в память");
		}
		if ((access & 2) != 0)
		{
			list.Add("создание потоков");
		}
		if ((access & 8) != 0 && list.Count == 0)
		{
			list.Add("операции с памятью");
		}
		text = string.Join(", ", list);
		return (access & 0x22) != 0;
	}

	public static List<Holder> FindHoldersOf(int targetPid)
	{
		Dictionary<int, uint> dictionary = new Dictionary<int, uint>();
		int processId = Environment.ProcessId;
		try
		{
			Process.EnterDebugMode();
		}
		catch
		{
		}
		nint num = OpenProcess(4096u, inherit: false, targetPid);
		if (num == IntPtr.Zero)
		{
			return new List<Holder>();
		}
		nint num2 = IntPtr.Zero;
		Dictionary<int, nint> dictionary2 = new Dictionary<int, nint>();
		try
		{
			num2 = QueryHandles(out var size);
			if (num2 == IntPtr.Zero)
			{
				return new List<Holder>();
			}
			int size2 = IntPtr.Size;
			int num3 = size2 * 3 + 16;
			long num4 = ((size2 == 8) ? Marshal.ReadInt64(num2) : Marshal.ReadInt32(num2));
			int num5 = size2 * 2;
			long num6 = (size - num5) / num3;
			if (num4 > num6)
			{
				num4 = num6;
			}
			int num7 = -1;
			long num8 = 0L;
			for (long num9 = 0L; num9 < num4; num9++)
			{
				nint num10 = num2 + (nint)(num5 + num9 * num3);
				if (ReadPtr(num10, size2, size2) == processId && ReadPtr(num10, size2 * 2, size2) == num)
				{
					num8 = ReadPtr(num10, 0, size2);
					num7 = (ushort)Marshal.ReadInt16(num10 + size2 * 3 + 6);
					break;
				}
			}
			if (num7 < 0)
			{
				return new List<Holder>();
			}
			for (long num11 = 0L; num11 < num4; num11++)
			{
				nint num12 = num2 + (nint)(num5 + num11 * num3);
				if ((ushort)Marshal.ReadInt16(num12 + size2 * 3 + 6) != num7)
				{
					continue;
				}
				uint num13 = (uint)Marshal.ReadInt32(num12 + size2 * 3);
				if ((num13 & 0x3A) == 0)
				{
					continue;
				}
				int num14 = (int)ReadPtr(num12, size2, size2);
				if (num14 == processId || num14 == targetPid || num14 <= 4)
				{
					continue;
				}
				long num15 = ReadPtr(num12, 0, size2);
				long num16 = ReadPtr(num12, size2 * 2, size2);
				bool? flag = PointsTo(num14, (nint)num16, targetPid, dictionary2);
				bool num17;
				if (!flag.HasValue)
				{
					if (num8 == 0L)
					{
						continue;
					}
					num17 = num15 == num8;
				}
				else
				{
					num17 = flag == true;
				}
				if (num17)
				{
					dictionary[num14] = (dictionary.TryGetValue(num14, out var value) ? value : 0) | num13;
				}
			}
		}
		catch
		{
		}
		finally
		{
			if (num2 != IntPtr.Zero)
			{
				Marshal.FreeHGlobal(num2);
			}
			foreach (nint value2 in dictionary2.Values)
			{
				if (value2 != IntPtr.Zero)
				{
					CloseHandle(value2);
				}
			}
			CloseHandle(num);
		}
		List<Holder> list = new List<Holder>();
		foreach (KeyValuePair<int, uint> item in dictionary)
		{
			list.Add(new Holder
			{
				Pid = item.Key,
				Access = item.Value
			});
		}
		return list;
	}

	private static bool? PointsTo(int pid, nint handle, int targetPid, Dictionary<int, nint> dupSources)
	{
		if (!dupSources.TryGetValue(pid, out var value))
		{
			value = (dupSources[pid] = OpenProcess(64u, inherit: false, pid));
		}
		if (value == IntPtr.Zero)
		{
			return null;
		}
		if (!DuplicateHandle(value, handle, GetCurrentProcess(), out var dstHandle, 4096u, inherit: false, 0u))
		{
			return null;
		}
		try
		{
			return GetProcessId(dstHandle) == targetPid;
		}
		finally
		{
			CloseHandle(dstHandle);
		}
	}

	private static long ReadPtr(nint baseAddr, int offset, int ptrSize)
	{
		if (ptrSize != 8)
		{
			return (uint)Marshal.ReadInt32(baseAddr + offset);
		}
		return Marshal.ReadInt64(baseAddr + offset);
	}

	private static nint QueryHandles(out int size)
	{
		size = 4194304;
		for (int i = 0; i < 8; i++)
		{
			nint num = Marshal.AllocHGlobal(size);
			int retLen;
			uint num2 = NtQuerySystemInformation(64, num, size, out retLen);
			if (num2 == 0)
			{
				return num;
			}
			Marshal.FreeHGlobal(num);
			if (num2 != 3221225476u)
			{
				return IntPtr.Zero;
			}
			size = Math.Max(retLen + 1048576, size * 2);
			if (size > 536870912)
			{
				break;
			}
		}
		size = 0;
		return IntPtr.Zero;
	}
}
