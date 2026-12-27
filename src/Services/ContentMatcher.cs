// ghost.ggCHECKER — Поиск сигнатур в содержимом файлов.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GhostChecker.Services;

/// <summary>
/// Поиск сигнатур в содержимом файлов.
/// </summary>
internal sealed class ContentMatcher
{
	internal const int ScanLimit = 4194304;

	private AhoCorasick _utf8 = AhoCorasick.Build(Array.Empty<string>());

	private AhoCorasick _utf16 = AhoCorasick.Build(Array.Empty<string>());

	public bool HasNeedles
	{
		get
		{
			if (_utf8.IsEmpty)
			{
				return !_utf16.IsEmpty;
			}
			return true;
		}
	}

	public void Build(IEnumerable<CheatRule> rules)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		foreach (CheatRule rule in rules)
		{
			if (rule?.Utf8Needles != null)
			{
				list.AddRange(rule.Utf8Needles);
			}
			if (rule?.Utf16Needles != null)
			{
				list2.AddRange(rule.Utf16Needles);
			}
		}
		_utf8 = AhoCorasick.Build(list);
		_utf16 = AhoCorasick.Build(list2);
	}

	public bool TryScan(string path, out HashSet<string> utf8Hits, out HashSet<string> utf16Hits)
	{
		utf8Hits = null;
		utf16Hits = null;
		if (!HasNeedles || string.IsNullOrEmpty(path))
		{
			return false;
		}
		try
		{
			using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			int num = (int)Math.Min(fileStream.Length, 4194304L);
			if (num <= 0)
			{
				utf8Hits = new HashSet<string>(StringComparer.Ordinal);
				utf16Hits = new HashSet<string>(StringComparer.Ordinal);
				return true;
			}
			byte[] array = new byte[num];
			int i;
			int num2;
			for (i = 0; i < num; i += num2)
			{
				num2 = fileStream.Read(array, i, num - i);
				if (num2 <= 0)
				{
					break;
				}
			}
			string text = Encoding.UTF8.GetString(array, 0, i);
			utf8Hits = (_utf8.IsEmpty ? new HashSet<string>(StringComparer.Ordinal) : _utf8.Search(text));
			if (_utf16.IsEmpty)
			{
				utf16Hits = new HashSet<string>(StringComparer.Ordinal);
			}
			else
			{
				utf16Hits = _utf16.Search(Encoding.Unicode.GetString(array, 0, i));
				if (i > 1)
				{
					utf16Hits.UnionWith(_utf16.Search(Encoding.Unicode.GetString(array, 1, i - 1)));
				}
			}
			return true;
		}
		catch
		{
			utf8Hits = new HashSet<string>(StringComparer.Ordinal);
			utf16Hits = new HashSet<string>(StringComparer.Ordinal);
			return false;
		}
	}
}
