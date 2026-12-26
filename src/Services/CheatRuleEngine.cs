// ghost.ggCHECKER — Движок применения правил базы.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GhostChecker.Services;

/// <summary>
/// Движок применения правил базы.
/// </summary>
public class CheatRuleEngine
{
	private List<CheatRule> _cheapRules = new List<CheatRule>();

	private List<CheatRule> _expensiveRules = new List<CheatRule>();

	private Dictionary<string, List<CheatRule>> _expensiveByExt = new Dictionary<string, List<CheatRule>>(StringComparer.OrdinalIgnoreCase);

	private List<CheatRule> _expensiveAnyExt = new List<CheatRule>();

	private HashSet<string> _anchorExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private HashSet<string> _anchorNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private HashSet<string> _expensiveExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly ContentMatcher _contentMatcher = new ContentMatcher();

	private static readonly HashSet<string> AnyExtCandidateExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		".exe", ".dll", ".sys", ".bin", ".ahk", ".asar", ".dat", ".cfg", ".json", ".bat",
		".cmd", ".ps1", ".py", ".pyc", ".so", ".asi", ".mod", ".vbs", ".js", ".nix",
		".cpp", ".cs", ".h", ".hpp", ".txt", ".log", ".ini"
	};

	public bool HasRules
	{
		get
		{
			if (_cheapRules.Count <= 0)
			{
				return _expensiveRules.Count > 0;
			}
			return true;
		}
	}

	public IReadOnlyCollection<string> AnchorExtensions => _anchorExts;

	public IReadOnlyCollection<string> AnchorNames => _anchorNames;

	public void Load(IEnumerable<string> ruleTexts)
	{
		Load(from r in ruleTexts
			where !string.IsNullOrWhiteSpace(r)
			select (r.Trim(), "Detected"));
	}

	public void Load(IEnumerable<(string Rule, string CheatName)> rules)
	{
		Load(rules.Select(((string Rule, string CheatName) r) => ((string Rule, string CheatName, string))(Rule: r.Rule, CheatName: r.CheatName, null)));
	}

	public void Load(IEnumerable<(string Rule, string CheatName, string Severity)> rules)
	{
		List<CheatRule> list = new List<CheatRule>();
		_anchorExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		_anchorNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		_expensiveExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var (text, text2, severity) in rules)
		{
			if (!string.IsNullOrWhiteSpace(text))
			{
				CheatRule cheatRule = new CheatRule
				{
					RuleText = text.Trim(),
					CheatName = (text2 ?? "Detected"),
					Severity = severity
				};
				cheatRule.Prepare();
				if (!cheatRule.IsEmpty)
				{
					list.Add(cheatRule);
					CollectAnchors(cheatRule.RuleText, cheatRule.RequiredExtension, cheatRule.IsExpensive);
				}
			}
		}
		_cheapRules = list.Where((CheatRule r) => !r.IsExpensive).ToList();
		_expensiveRules = list.Where((CheatRule r) => r.IsExpensive).ToList();
		_expensiveByExt = new Dictionary<string, List<CheatRule>>(StringComparer.OrdinalIgnoreCase);
		_expensiveAnyExt = new List<CheatRule>();
		foreach (CheatRule expensiveRule in _expensiveRules)
		{
			if (string.IsNullOrEmpty(expensiveRule.RequiredExtension))
			{
				_expensiveAnyExt.Add(expensiveRule);
				continue;
			}
			if (!_expensiveByExt.TryGetValue(expensiveRule.RequiredExtension, out var value))
			{
				value = new List<CheatRule>();
				_expensiveByExt[expensiveRule.RequiredExtension] = value;
			}
			value.Add(expensiveRule);
		}
		_contentMatcher.Build(_expensiveRules);
	}

	public bool IsAnchorExtension(string extension)
	{
		if (string.IsNullOrEmpty(extension))
		{
			return false;
		}
		return _anchorExts.Contains(extension);
	}

	public bool HasExpensiveRulesForExtension(string extension)
	{
		if (string.IsNullOrEmpty(extension))
		{
			return _expensiveAnyExt.Count > 0;
		}
		if (_expensiveExts.Contains(extension))
		{
			return true;
		}
		if (_expensiveAnyExt.Count > 0)
		{
			if (!AnyExtCandidateExt.Contains(extension))
			{
				return CheatDatabase.IsNoiseMediaExtension(extension);
			}
			return true;
		}
		return false;
	}

	private bool IsAnyExtCandidate(FileInfo file)
	{
		string text = file.Extension ?? "";
		if (string.IsNullOrEmpty(text))
		{
			return true;
		}
		if (AnyExtCandidateExt.Contains(text))
		{
			return true;
		}
		if (_expensiveExts.Contains(text) || _anchorExts.Contains(text))
		{
			return true;
		}
		return CheatDatabase.IsNoiseMediaExtension(text);
	}

	public bool IsAnchorFileName(string fileName)
	{
		if (string.IsNullOrEmpty(fileName) || _anchorNames.Count == 0)
		{
			return false;
		}
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
		if (!string.IsNullOrEmpty(fileNameWithoutExtension) && _anchorNames.Contains(fileNameWithoutExtension))
		{
			return true;
		}
		return _anchorNames.Contains(fileName);
	}

	public string Match(FileInfo file, bool allowExpensive = true)
	{
		return MatchRule(file, allowExpensive)?.CheatName;
	}

	public string Match(FileInfo file, bool allowExpensive, out bool nameOnly)
	{
		string severity;
		return Match(file, allowExpensive, out nameOnly, out severity);
	}

	public string Match(FileInfo file, bool allowExpensive, out bool nameOnly, out string severity)
	{
		CheatRule cheatRule = MatchRule(file, allowExpensive);
		nameOnly = cheatRule?.IsNameOnly ?? false;
		severity = cheatRule?.Severity;
		return cheatRule?.CheatName;
	}

	private CheatRule MatchRule(FileInfo file, bool allowExpensive)
	{
		if (file == null)
		{
			return null;
		}
		CheatRule cheatRule = null;
		foreach (CheatRule cheapRule in _cheapRules)
		{
			try
			{
				if (cheapRule.IsMatch(file))
				{
					if (!IsWeak(cheapRule))
					{
						return cheapRule;
					}
					if (cheatRule == null)
					{
						cheatRule = cheapRule;
					}
				}
			}
			catch
			{
			}
		}
		if (!allowExpensive)
		{
			return cheatRule;
		}
		string key = file.Extension ?? "";
		List<CheatRule> value;
		bool flag = _expensiveByExt.TryGetValue(key, out value) && value.Count > 0;
		bool flag2 = IsAnyExtCandidate(file) && _expensiveAnyExt.Count > 0;
		if (!flag && !flag2)
		{
			return cheatRule;
		}
		try
		{
			CheatRule.SharedMatcher = _contentMatcher;
			CheatRule.SharedMatcherPath = file.FullName;
			CheatRule.SharedScanAttempted = false;
			CheatRule.SharedContentReady = false;
			CheatRule.SharedUtf8Hits = null;
			CheatRule.SharedUtf16Hits = null;
			if (flag)
			{
				foreach (CheatRule item in value)
				{
					try
					{
						if (item.IsMatch(file))
						{
							if (!IsWeak(item))
							{
								return item;
							}
							if (cheatRule == null)
							{
								cheatRule = item;
							}
						}
					}
					catch
					{
					}
				}
			}
			if (flag2)
			{
				foreach (CheatRule item2 in _expensiveAnyExt)
				{
					try
					{
						if (item2.IsMatch(file))
						{
							if (!IsWeak(item2))
							{
								return item2;
							}
							if (cheatRule == null)
							{
								cheatRule = item2;
							}
						}
					}
					catch
					{
					}
				}
			}
			return cheatRule;
		}
		finally
		{
			CheatRule.SharedMatcher = null;
			CheatRule.SharedMatcherPath = null;
			CheatRule.SharedScanAttempted = false;
			CheatRule.SharedContentReady = false;
			CheatRule.SharedUtf8Hits = null;
			CheatRule.SharedUtf16Hits = null;
		}
	}

	private static bool IsWeak(CheatRule rule)
	{
		if (rule.IsNameOnly)
		{
			return true;
		}
		string text = CheatScoring.FromServer(rule.Severity);
		if (text != null)
		{
			return text != "red";
		}
		return false;
	}

	private void CollectAnchors(string ruleText, string requiredExt, bool expensive)
	{
		if (!string.IsNullOrEmpty(requiredExt))
		{
			_anchorExts.Add(requiredExt);
			if (expensive)
			{
				_expensiveExts.Add(requiredExt);
			}
		}
		if (string.IsNullOrWhiteSpace(ruleText))
		{
			return;
		}
		if (!HasStructuredPrefix(ruleText))
		{
			string text = ruleText.Trim();
			_anchorNames.Add(text);
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text);
			if (!string.IsNullOrEmpty(fileNameWithoutExtension) && fileNameWithoutExtension.Length >= 4)
			{
				_anchorNames.Add(fileNameWithoutExtension);
			}
			return;
		}
		string[] array = ruleText.Split(new char[4] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string text2 in array)
		{
			if (text2.StartsWith("ext:", StringComparison.OrdinalIgnoreCase))
			{
				string text3 = text2.Substring(4).Trim().Trim('"');
				if (!string.IsNullOrEmpty(text3))
				{
					if (text3[0] != '.')
					{
						text3 = "." + text3;
					}
					_anchorExts.Add(text3);
					if (expensive)
					{
						_expensiveExts.Add(text3);
					}
				}
			}
			else if (text2.StartsWith("whole:", StringComparison.OrdinalIgnoreCase))
			{
				string text4 = text2.Substring(6).Trim().Trim('"');
				if (!string.IsNullOrEmpty(text4))
				{
					_anchorNames.Add(text4);
				}
			}
		}
	}

	private static bool HasStructuredPrefix(string ruleText)
	{
		if (ruleText.IndexOf("ext:", StringComparison.OrdinalIgnoreCase) < 0 && ruleText.IndexOf("size:", StringComparison.OrdinalIgnoreCase) < 0 && ruleText.IndexOf("utf8content:", StringComparison.OrdinalIgnoreCase) < 0 && ruleText.IndexOf("utf16content:", StringComparison.OrdinalIgnoreCase) < 0 && ruleText.IndexOf("!sig:", StringComparison.OrdinalIgnoreCase) < 0)
		{
			return ruleText.IndexOf("whole:", StringComparison.OrdinalIgnoreCase) >= 0;
		}
		return true;
	}
}
