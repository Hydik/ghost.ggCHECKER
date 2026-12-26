// ghost.ggCHECKER — Перечисление файлов через таблицу MFT.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace GhostChecker.Services;

/// <summary>
/// Перечисление файлов через таблицу MFT.
/// </summary>
public static class MftEnumerator
{
	private struct MftEnumDataV0
	{
		public long StartFileReferenceNumber;

		public long LowUsn;

		public long HighUsn;
	}

	private struct DirNode
	{
		public long Parent;

		public string Name;
	}

	private const uint FSCTL_ENUM_USN_DATA = 590003u;

	private const uint GENERIC_READ = 2147483648u;

	private const uint FILE_SHARE_ALL = 7u;

	private const uint OPEN_EXISTING = 3u;

	private const uint FILE_ATTRIBUTE_DIRECTORY = 16u;

	private const int ERROR_HANDLE_EOF = 38;

	private const int ERROR_NO_MORE_FILES = 18;

	private const int BufferSize = 1048576;

	private const long FrnFileIdMask = 281474976710655L;

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint sec, uint creation, uint flags, nint template);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool DeviceIoControl(SafeFileHandle h, uint code, nint inBuf, int inSize, nint outBuf, int outSize, out int bytesReturned, nint overlapped);

	public static bool IsNtfsVolume(char letter)
	{
		try
		{
			DriveInfo driveInfo = new DriveInfo(letter + ":");
			return driveInfo.IsReady && driveInfo.DriveType == DriveType.Fixed && string.Equals(driveInfo.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	public static bool TryReadVolume(char letter, CancellationToken token, out MftVolumeIndex index)
	{
		index = null;
		if (!IsNtfsVolume(letter))
		{
			return false;
		}
		SafeFileHandle safeFileHandle = null;
		try
		{
			safeFileHandle = CreateFile("\\\\.\\" + letter + ":", 2147483648u, 7u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
			if (safeFileHandle == null || safeFileHandle.IsInvalid)
			{
				return false;
			}
			if (token.IsCancellationRequested)
			{
				return false;
			}
			Dictionary<long, DirNode> dirs = new Dictionary<long, DirNode>(65536);
			List<MftFile> files = new List<MftFile>(1048576);
			if (!EnumRecords(safeFileHandle, token, delegate(long frn, long parent, uint attrs, string name)
			{
				if ((attrs & 0x10) != 0)
				{
					if (!(name == "."))
					{
						DirNode value = new DirNode
						{
							Parent = parent,
							Name = name
						};
						dirs[frn] = value;
						long num2 = frn & 0xFFFFFFFFFFFFL;
						if (num2 != frn)
						{
							dirs[num2] = value;
						}
					}
				}
				else
				{
					files.Add(new MftFile
					{
						Parent = parent,
						Name = name
					});
				}
			}))
			{
				return false;
			}
			if (token.IsCancellationRequested)
			{
				return false;
			}
			string root = letter + ":\\";
			Dictionary<long, string> dictionary = new Dictionary<long, string>(dirs.Count);
			foreach (long item in dirs.Keys.ToList())
			{
				ResolveDir(item, dirs, dictionary, root);
			}
			foreach (KeyValuePair<long, string> item2 in dictionary.ToList())
			{
				long num = item2.Key & 0xFFFFFFFFFFFFL;
				if (num != item2.Key && !dictionary.ContainsKey(num))
				{
					dictionary[num] = item2.Value;
				}
			}
			index = new MftVolumeIndex
			{
				DirPaths = dictionary,
				Files = files
			};
			return true;
		}
		catch
		{
			index = null;
			return false;
		}
		finally
		{
			safeFileHandle?.Dispose();
		}
	}

	private static string ResolveDir(long frn, Dictionary<long, DirNode> dirs, Dictionary<long, string> cache, string root)
	{
		if (cache.TryGetValue(frn, out var value))
		{
			return value;
		}
		List<long> list = new List<long>(16);
		long num = frn;
		for (int i = 0; i < 4096; i++)
		{
			if (cache.ContainsKey(num))
			{
				break;
			}
			long num2 = num;
			if (!dirs.TryGetValue(num, out var value2))
			{
				long num3 = num & 0xFFFFFFFFFFFFL;
				if (num3 == num || !dirs.TryGetValue(num3, out value2))
				{
					cache[num] = root;
					break;
				}
				num2 = num3;
			}
			list.Add(num2);
			if (value2.Parent == num || value2.Parent == num2)
			{
				cache[num2] = root;
				break;
			}
			num = value2.Parent;
		}
		if (!cache.TryGetValue(num, out var value3))
		{
			long key = num & 0xFFFFFFFFFFFFL;
			if (!cache.TryGetValue(key, out value3))
			{
				value3 = root;
				cache[num] = root;
			}
		}
		for (int num4 = list.Count - 1; num4 >= 0; num4--)
		{
			long key2 = list[num4];
			DirNode value5;
			if (cache.TryGetValue(key2, out var value4))
			{
				value3 = value4;
			}
			else if (!dirs.TryGetValue(key2, out value5))
			{
				cache[key2] = value3;
			}
			else
			{
				value3 = (cache[key2] = Path.Combine(value3, value5.Name));
			}
		}
		if (cache.TryGetValue(frn, out var value6))
		{
			return value6;
		}
		long key3 = frn & 0xFFFFFFFFFFFFL;
		if (!cache.TryGetValue(key3, out value6))
		{
			return root;
		}
		return value6;
	}

	private static bool EnumRecords(SafeFileHandle vol, CancellationToken token, Action<long, long, uint, string> onRec)
	{
		nint num = Marshal.AllocHGlobal(1048576);
		nint num2 = IntPtr.Zero;
		try
		{
			int num3 = Marshal.SizeOf<MftEnumDataV0>();
			num2 = Marshal.AllocHGlobal(num3);
			MftEnumDataV0 structure = new MftEnumDataV0
			{
				StartFileReferenceNumber = 0L,
				LowUsn = 0L,
				HighUsn = long.MaxValue
			};
			while (true)
			{
				if (token.IsCancellationRequested)
				{
					return false;
				}
				Marshal.StructureToPtr(structure, num2, fDeleteOld: false);
				if (!DeviceIoControl(vol, 590003u, num2, num3, num, 1048576, out var bytesReturned, IntPtr.Zero))
				{
					int lastWin32Error = Marshal.GetLastWin32Error();
					if (lastWin32Error == 38 || lastWin32Error == 18)
					{
						return true;
					}
					return false;
				}
				if (bytesReturned <= 8)
				{
					return true;
				}
				long num4 = Marshal.ReadInt64(num, 0);
				int num6;
				for (int i = 8; i + 60 <= bytesReturned; i += num6)
				{
					nint num5 = num + i;
					num6 = Marshal.ReadInt32(num5, 0);
					if (num6 <= 0)
					{
						break;
					}
					ushort num7 = (ushort)Marshal.ReadInt16(num5, 56);
					ushort num8 = (ushort)Marshal.ReadInt16(num5, 58);
					if (i + num8 + num7 <= bytesReturned && num7 > 0)
					{
						long arg = Marshal.ReadInt64(num5, 8);
						long arg2 = Marshal.ReadInt64(num5, 16);
						uint arg3 = (uint)Marshal.ReadInt32(num5, 52);
						string text = Marshal.PtrToStringUni(num5 + num8, num7 / 2);
						if (!string.IsNullOrEmpty(text))
						{
							onRec(arg, arg2, arg3, text);
						}
					}
				}
				if (num4 <= structure.StartFileReferenceNumber)
				{
					break;
				}
				structure.StartFileReferenceNumber = num4;
			}
			return true;
		}
		catch
		{
			return false;
		}
		finally
		{
			Marshal.FreeHGlobal(num);
			if (num2 != IntPtr.Zero)
			{
				Marshal.FreeHGlobal(num2);
			}
		}
	}
}
