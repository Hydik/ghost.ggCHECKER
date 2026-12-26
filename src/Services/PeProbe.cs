// ghost.ggCHECKER — Разбор PE-заголовков.

using System;
using System.IO;

namespace GhostChecker.Services;

/// <summary>
/// Разбор PE-заголовков.
/// </summary>
internal static class PeProbe
{
	[ThreadStatic]
	private static string _path;

	[ThreadStatic]
	private static bool _ready;

	[ThreadStatic]
	private static bool _isPe;

	public static bool IsProbablyPe(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return false;
		}
		if (_ready && string.Equals(_path, path, StringComparison.OrdinalIgnoreCase))
		{
			return _isPe;
		}
		try
		{
			using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			bool flag = false;
			if (fileStream.Length >= 64 && fileStream.Length <= 62914560)
			{
				int num = fileStream.ReadByte();
				int num2 = fileStream.ReadByte();
				flag = num == 77 && num2 == 90;
			}
			_path = path;
			_isPe = flag;
			_ready = true;
			return flag;
		}
		catch
		{
			return false;
		}
	}

	public static bool IsPeishExtension(string extension)
	{
		if (string.IsNullOrEmpty(extension))
		{
			return true;
		}
		string text = extension.ToLowerInvariant();
		if (text != null)
		{
			int length = text.Length;
			if (length != 3)
			{
				if (length == 4)
				{
					switch (text[2])
					{
					case 'x':
						break;
					case 'l':
						goto IL_00a7;
					case 'y':
						goto IL_00bc;
					case 'i':
						goto IL_00d1;
					case 's':
						goto IL_00e0;
					case 'o':
						goto IL_00ef;
					case 'c':
						goto IL_00fe;
					case 'p':
						goto IL_011a;
					case 'r':
						goto IL_0129;
					case 'f':
						goto IL_0138;
					default:
						goto IL_0156;
					}
					if (text == ".exe")
					{
						goto IL_0154;
					}
				}
			}
			else if (text == ".so")
			{
				goto IL_0154;
			}
		}
		goto IL_0156;
		IL_00bc:
		if (text == ".sys")
		{
			goto IL_0154;
		}
		goto IL_0156;
		IL_00fe:
		if (text == ".ocx" || text == ".scr")
		{
			goto IL_0154;
		}
		goto IL_0156;
		IL_0138:
		if (text == ".efi")
		{
			goto IL_0154;
		}
		goto IL_0156;
		IL_0156:
		return false;
		IL_0154:
		return true;
		IL_00d1:
		if (text == ".bin")
		{
			goto IL_0154;
		}
		goto IL_0156;
		IL_00a7:
		if (text == ".dll")
		{
			goto IL_0154;
		}
		goto IL_0156;
		IL_00ef:
		if (text == ".mod")
		{
			goto IL_0154;
		}
		goto IL_0156;
		IL_011a:
		if (text == ".cpl")
		{
			goto IL_0154;
		}
		goto IL_0156;
		IL_0129:
		if (text == ".drv")
		{
			goto IL_0154;
		}
		goto IL_0156;
		IL_00e0:
		if (text == ".asi")
		{
			goto IL_0154;
		}
		goto IL_0156;
	}
}
