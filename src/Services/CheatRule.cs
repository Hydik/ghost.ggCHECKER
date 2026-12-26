// ghost.ggCHECKER — Правило обнаружения чита.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace GhostChecker.Services;

/// <summary>
/// Правило обнаружения чита.
/// </summary>
public class CheatRule
{
	private const int ContentScanLimit = 4194304;

	[ThreadStatic]
	private static string _cachePath;

	[ThreadStatic]
	private static byte[] _cacheBytes;

	[ThreadStatic]
	private static int _cacheLen;

	[ThreadStatic]
	private static string _cacheUtf8;

	[ThreadStatic]
	private static string _cacheUtf16;

	[ThreadStatic]
	internal static HashSet<string> SharedUtf8Hits;

	[ThreadStatic]
	internal static HashSet<string> SharedUtf16Hits;

	[ThreadStatic]
	internal static bool SharedContentReady;

	[ThreadStatic]
	internal static ContentMatcher SharedMatcher;

	[ThreadStatic]
	internal static string SharedMatcherPath;

	[ThreadStatic]
	internal static bool SharedScanAttempted;

	private List<Func<FileInfo, bool>> _conditions;

	private bool _expensive;

	private List<string> _utf8Needles;

	private List<string> _utf16Needles;

	[ThreadStatic]
	private static string _sigCachePath;

	[ThreadStatic]
	private static bool _sigCacheValue;

	public string RuleText { get; set; }

	public string CheatName { get; set; }

	public string Severity { get; set; }

	public string RequiredExtension { get; private set; }

	public bool IsExpensive => _expensive;

	public bool IsNameOnly { get; private set; }

	public IReadOnlyList<string> Utf8Needles
	{
		get
		{
			if (_utf8Needles == null)
			{
				return Array.Empty<string>();
			}
			return _utf8Needles;
		}
	}

	public IReadOnlyList<string> Utf16Needles
	{
		get
		{
			if (_utf16Needles == null)
			{
				return Array.Empty<string>();
			}
			return _utf16Needles;
		}
	}

	public bool IsEmpty
	{
		get
		{
			if (_conditions != null)
			{
				if (_conditions.Count == 0)
				{
					return string.IsNullOrWhiteSpace(RuleText);
				}
				return false;
			}
			return true;
		}
	}

	public void Prepare()
	{
		_utf8Needles = new List<string>();
		_utf16Needles = new List<string>();
		_conditions = Parse(RuleText, _utf8Needles, _utf16Needles);
		_expensive = RuleText != null && (RuleText.IndexOf("utf8content:", StringComparison.OrdinalIgnoreCase) >= 0 || RuleText.IndexOf("utf16content:", StringComparison.OrdinalIgnoreCase) >= 0 || RuleText.IndexOf("!sig:", StringComparison.OrdinalIgnoreCase) >= 0);
		string text = RuleText ?? "";
		IsNameOnly = text.IndexOf("ext:", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("size:", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("utf8content:", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("utf16content:", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("!sig:", StringComparison.OrdinalIgnoreCase) < 0;
		RequiredExtension = null;
		if (_conditions == null)
		{
			return;
		}
		string[] array = (RuleText ?? "").Split(new char[4] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string text2 in array)
		{
			if (!text2.StartsWith("ext:", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string text3 = text2.Substring(4).Trim().Trim('"');
			if (!string.IsNullOrEmpty(text3))
			{
				if (text3[0] != '.')
				{
					text3 = "." + text3;
				}
				RequiredExtension = text3;
			}
			break;
		}
	}

	public bool IsMatch(FileInfo file)
	{
		if (_conditions == null)
		{
			Prepare();
		}
		if (_conditions.Count == 0)
		{
			if (!string.IsNullOrEmpty(RuleText))
			{
				return file.Name.IndexOf(RuleText, StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return false;
		}
		foreach (Func<FileInfo, bool> condition in _conditions)
		{
			if (!condition(file))
			{
				return false;
			}
		}
		return true;
	}

	private static List<Func<FileInfo, bool>> Parse(string rule, List<string> utf8Needles, List<string> utf16Needles)
	{
		if (string.IsNullOrWhiteSpace(rule))
		{
			return new List<Func<FileInfo, bool>>();
		}
		List<(int, Func<FileInfo, bool>)> list = new List<(int, Func<FileInfo, bool>)>();
		int i = 0;
		while (i < rule.Length)
		{
			for (; i < rule.Length && char.IsWhiteSpace(rule[i]); i++)
			{
			}
			if (i >= rule.Length)
			{
				break;
			}
			if (StartsWithAt(rule, i, "ext:", out var value))
			{
				string text = value.Trim();
				if (!string.IsNullOrEmpty(text))
				{
					if (text[0] != '.')
					{
						text = "." + text;
					}
					string captured = text;
					list.Add((0, (FileInfo f) => f.Extension.Equals(captured, StringComparison.OrdinalIgnoreCase)));
				}
				i = AdvancePastToken(rule, i, 4);
				continue;
			}
			if (StartsWithAt(rule, i, "size:", out var value2))
			{
				string range = value2.Trim().ToLowerInvariant();
				list.Add((1, ParseSizeCondition(range)));
				i = AdvancePastToken(rule, i, 5);
				continue;
			}
			if (StartsWithAt(rule, i, "utf8content:", out var value3))
			{
				string text2 = ExtractQuotedString(value3);
				if (!string.IsNullOrEmpty(text2) && text2.Length >= 3)
				{
					string captured2 = text2;
					utf8Needles?.Add(captured2);
					list.Add((4, (FileInfo f) => FileContainsUtf8(f.FullName, captured2)));
				}
				i = AdvancePastToken(rule, i, 12);
				continue;
			}
			if (StartsWithAt(rule, i, "utf16content:", out var value4))
			{
				string text3 = ExtractQuotedString(value4);
				if (!string.IsNullOrEmpty(text3) && text3.Length >= 3)
				{
					string captured3 = text3;
					utf16Needles?.Add(captured3);
					list.Add((4, (FileInfo f) => FileContainsUtf16(f.FullName, captured3)));
				}
				i = AdvancePastToken(rule, i, 13);
				continue;
			}
			if (StartsWithAt(rule, i, "!sig:", out var _))
			{
				list.Add((5, (FileInfo f) => !HasValidSignature(f.FullName)));
				i += 5;
				continue;
			}
			if (!StartsWithAt(rule, i, "whole:", out var value6))
			{
				if (list.Count > 0)
				{
					list.Add((-1, (FileInfo f) => false));
				}
				break;
			}
			string text4 = value6.Trim();
			if (!string.IsNullOrEmpty(text4))
			{
				string captured4 = text4;
				list.Add((2, (FileInfo f) => Path.GetFileNameWithoutExtension(f.Name).Equals(captured4, StringComparison.OrdinalIgnoreCase) || f.Name.Equals(captured4, StringComparison.OrdinalIgnoreCase)));
			}
			i = AdvancePastToken(rule, i, 6);
		}
		list.Sort(((int order, Func<FileInfo, bool> fn) a, (int order, Func<FileInfo, bool> fn) b) => a.order.CompareTo(b.order));
		return list.ConvertAll(((int order, Func<FileInfo, bool> fn) x) => x.fn);
	}

	private static bool StartsWithAt(string s, int pos, string prefix, out string value)
	{
		value = null;
		if (pos + prefix.Length > s.Length)
		{
			return false;
		}
		for (int i = 0; i < prefix.Length; i++)
		{
			if (char.ToLowerInvariant(s[pos + i]) != char.ToLowerInvariant(prefix[i]))
			{
				return false;
			}
		}
		int num = pos + prefix.Length;
		if (num >= s.Length)
		{
			value = "";
			return true;
		}
		if (s[num] == '"')
		{
			int num2 = s.IndexOf('"', num + 1);
			if (num2 < 0)
			{
				num2 = s.Length;
			}
			value = s.Substring(num + 1, num2 - num - 1);
		}
		else
		{
			int j;
			for (j = num; j < s.Length && !char.IsWhiteSpace(s[j]); j++)
			{
			}
			value = s.Substring(num, j - num);
		}
		return true;
	}

	private static int AdvancePastToken(string rule, int pos, int prefixLen)
	{
		int i = pos + prefixLen;
		if (i >= rule.Length)
		{
			return rule.Length;
		}
		if (rule[i] == '"')
		{
			int num = rule.IndexOf('"', i + 1);
			if (num >= 0)
			{
				return num + 1;
			}
			return rule.Length;
		}
		for (; i < rule.Length && !char.IsWhiteSpace(rule[i]); i++)
		{
		}
		return i;
	}

	private static string ExtractQuotedString(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		s = s.Trim();
		if (s.Length >= 2 && s[0] == '"')
		{
			int num = s.IndexOf('"', 1);
			if (num > 0)
			{
				return s.Substring(1, num - 1);
			}
		}
		return s;
	}

	private static Func<FileInfo, bool> ParseSizeCondition(string range)
	{
		int num = range.IndexOf('-');
		if (num > 0)
		{
			string s = range.Substring(0, num).Trim();
			string s2 = range.Substring(num + 1).Trim();
			long min = ParseSize(s);
			long max = ParseSize(s2);
			return (FileInfo f) => f.Length >= min && f.Length <= max;
		}
		long exact = ParseSize(range);
		return (FileInfo f) => f.Length == exact;
	}

	private static long ParseSize(string s)
	{
		s = s.Trim().ToLowerInvariant();
		Match match = Regex.Match(s, "^([\\d.]+)");
		if (!match.Success)
		{
			return 0L;
		}
		double num = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
		if (s.EndsWith("gb"))
		{
			return (long)(num * 1024.0 * 1024.0 * 1024.0);
		}
		if (s.EndsWith("mb"))
		{
			return (long)(num * 1024.0 * 1024.0);
		}
		if (s.EndsWith("kb"))
		{
			return (long)(num * 1024.0);
		}
		return (long)num;
	}

	private static bool EnsureFileCache(string path)
	{
		if (_cachePath == path && _cacheBytes != null)
		{
			return true;
		}
		try
		{
			using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			int num = (int)Math.Min(fileStream.Length, 4194304L);
			byte[] array = new byte[num];
			int cacheLen = ReadFull(fileStream, array, num);
			_cachePath = path;
			_cacheBytes = array;
			_cacheLen = cacheLen;
			_cacheUtf8 = null;
			_cacheUtf16 = null;
			return true;
		}
		catch
		{
			_cachePath = null;
			_cacheBytes = null;
			_cacheLen = 0;
			_cacheUtf8 = null;
			_cacheUtf16 = null;
			return false;
		}
	}

	private static void EnsureSharedContent(string path)
	{
		if (SharedContentReady || SharedScanAttempted)
		{
			return;
		}
		SharedScanAttempted = true;
		ContentMatcher sharedMatcher = SharedMatcher;
		if (sharedMatcher != null && sharedMatcher.HasNeedles)
		{
			string text = ((!string.IsNullOrEmpty(path)) ? path : SharedMatcherPath);
			if (!string.IsNullOrEmpty(text) && sharedMatcher.TryScan(text, out var utf8Hits, out var utf16Hits))
			{
				SharedUtf8Hits = utf8Hits;
				SharedUtf16Hits = utf16Hits;
				SharedContentReady = true;
			}
		}
	}

	private static bool FileContainsUtf8(string path, string search)
	{
		if (string.IsNullOrEmpty(search) || search.Length < 3)
		{
			return false;
		}
		EnsureSharedContent(path);
		if (SharedContentReady)
		{
			if (SharedUtf8Hits != null)
			{
				return SharedUtf8Hits.Contains(search.ToLowerInvariant());
			}
			return false;
		}
		if (!EnsureFileCache(path))
		{
			return false;
		}
		if (_cacheUtf8 == null)
		{
			_cacheUtf8 = Encoding.UTF8.GetString(_cacheBytes, 0, _cacheLen);
		}
		return _cacheUtf8.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static bool FileContainsUtf16(string path, string search)
	{
		if (string.IsNullOrEmpty(search) || search.Length < 3)
		{
			return false;
		}
		EnsureSharedContent(path);
		if (SharedContentReady)
		{
			if (SharedUtf16Hits != null)
			{
				return SharedUtf16Hits.Contains(search.ToLowerInvariant());
			}
			return false;
		}
		if (!EnsureFileCache(path))
		{
			return false;
		}
		if (_cacheUtf16 == null)
		{
			_cacheUtf16 = Encoding.Unicode.GetString(_cacheBytes, 0, _cacheLen);
		}
		return _cacheUtf16.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static int ReadFull(Stream fs, byte[] buf, int count)
	{
		int i;
		int num;
		for (i = 0; i < count; i += num)
		{
			num = fs.Read(buf, i, count - i);
			if (num <= 0)
			{
				break;
			}
		}
		return i;
	}

	private static bool HasValidSignature(string path)
	{
		if (_sigCachePath == path)
		{
			return _sigCacheValue;
		}
		bool flag;
		try
		{
			flag = Authenticode.IsSigned(path);
		}
		catch
		{
			flag = false;
		}
		_sigCachePath = path;
		_sigCacheValue = flag;
		return flag;
	}
}
