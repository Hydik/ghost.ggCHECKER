// ghost.ggCHECKER — Загрузка и сопоставление базы сигнатур.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Загрузка и сопоставление базы сигнатур.
/// </summary>
public class CheatDatabase
{
	private HashSet<string> _names;

	private List<string> _nameList;

	private Dictionary<string, string> _nameSeverity;

	private HashSet<string> _exactOnlyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private HashSet<string> _extensions;

	private HashSet<string> _icons;

	private List<FileHash> _signatures;

	private HashSet<string> _hashes;

	private Dictionary<string, (string cheat, string sev)> _hashInfo;

	private HashSet<long> _hashSizes;

	private bool _hasSigNames;

	private bool _loaded;

	private static readonly string[] _defaultTrustedSigners = new string[10] { "esl gaming", "faceit", "valve", "riot games", "vanguard", "easyanticheat", "easy anti-cheat", "epic games", "battleye", "esea" };

	private string[] _trustedSigners = _defaultTrustedSigners;

	private HashSet<string> _cheatDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	public CheatRuleEngine RuleEngine { get; private set; } = new CheatRuleEngine();

	public bool IsLoaded => _loaded;

	public bool LoadFailed { get; private set; }

	public bool HasHashes
	{
		get
		{
			if (_hashes != null)
			{
				return _hashes.Count > 0;
			}
			return false;
		}
	}

	public bool HasSignatureNames => _hasSigNames;

	public bool ScanPrefilterUsable
	{
		get
		{
			if (RuleEngine != null)
			{
				if (RuleEngine.AnchorExtensions.Count <= 0 && RuleEngine.AnchorNames.Count <= 0 && (_extensions == null || _extensions.Count <= 0))
				{
					if (_nameList != null)
					{
						return _nameList.Count > 0;
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}

	public IReadOnlyCollection<string> CheatDomainKeywords => _cheatDomains;

	public IEnumerable<string> GetMemoryScanNeedles(int minLength = 6, int maxCount = 80)
	{
		if (_nameList == null || _nameList.Count == 0)
		{
			return Array.Empty<string>();
		}
		return (from n in (from n in _nameList
				where !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= minLength
				select n.Trim()).Distinct<string>(StringComparer.OrdinalIgnoreCase)
			orderby n.Length descending
			select n).Take(maxCount).ToList();
	}

	public async Task LoadAsync(ApiClient api)
	{
		try
		{
			DatabaseData databaseData = await api.GetDatabaseDataAsync();
			_names = new HashSet<string>((databaseData.FilesNames ?? new List<FileName>()).Select((FileName n) => n.Name?.ToLowerInvariant()), StringComparer.OrdinalIgnoreCase);
			_nameList = new List<string>();
			_nameSeverity = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			_exactOnlyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (FileName item in databaseData.FilesNames ?? new List<FileName>())
			{
				string text = item.Name?.Trim();
				if (!string.IsNullOrEmpty(text))
				{
					_nameList.Add(text);
					if (string.Equals(item.Match, "exact", StringComparison.OrdinalIgnoreCase))
					{
						_exactOnlyNames.Add(text);
					}
					if (!string.IsNullOrEmpty(item.Severity))
					{
						_nameSeverity[text] = item.Severity;
					}
				}
			}
			_extensions = new HashSet<string>((databaseData.FilesExtensions ?? new List<FileExtension>()).Select(delegate(FileExtension e)
			{
				string text3 = e.Extension?.Trim().ToLowerInvariant();
				if (!string.IsNullOrEmpty(text3) && text3[0] != '.')
				{
					text3 = "." + text3;
				}
				return text3;
			}), StringComparer.OrdinalIgnoreCase);
			_icons = new HashSet<string>((databaseData.FilesIcons ?? new List<FileIcon>()).Select((FileIcon i) => i.Icon), StringComparer.OrdinalIgnoreCase);
			_signatures = databaseData.FilesHashes ?? new List<FileHash>();
			_hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			_hashInfo = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
			HashSet<long> hashSet = new HashSet<long>();
			bool flag = true;
			foreach (FileHash signature in _signatures)
			{
				string fileSha = signature.FileSha256;
				if (string.IsNullOrWhiteSpace(fileSha))
				{
					continue;
				}
				fileSha = new string(fileSha.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
				if (fileSha.Length == 64)
				{
					_hashes.Add(fileSha);
					_hashInfo[fileSha] = (signature.CheatName, signature.Severity);
					if (signature.FileSize.HasValue && signature.FileSize.Value > 0)
					{
						hashSet.Add(signature.FileSize.Value);
					}
					else
					{
						flag = false;
					}
				}
			}
			_hashSizes = ((flag && hashSet.Count > 0) ? hashSet : null);
			_hasSigNames = _signatures.Any((FileHash s) => !string.IsNullOrWhiteSpace(s.FileSignatureName));
			List<string> list = new List<string>(_defaultTrustedSigners);
			foreach (string item2 in databaseData.TrustedSigners ?? new List<string>())
			{
				if (!string.IsNullOrWhiteSpace(item2))
				{
					list.Add(item2.Trim().ToLowerInvariant());
				}
			}
			_trustedSigners = list.Distinct<string>(StringComparer.OrdinalIgnoreCase).ToArray();
			_cheatDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (CheatDomain item3 in databaseData.CheatDomains ?? new List<CheatDomain>())
			{
				string text2 = item3?.Domain?.Trim().ToLowerInvariant();
				if (!string.IsNullOrEmpty(text2))
				{
					_cheatDomains.Add(text2);
				}
			}
			_loaded = true;
			if (databaseData.CheatRules != null && databaseData.CheatRules.Count > 0)
			{
				List<(string, string, string)> list2 = (from r in databaseData.CheatRules
					where !string.IsNullOrWhiteSpace(r.Rule)
					select (Rule: r.Rule, r.CheatName ?? "Detected", Severity: r.Severity)).ToList();
				if (list2.Count > 0)
				{
					RuleEngine.Load(list2);
				}
			}
			LoadFailed = _nameList.Count == 0 && _hashes.Count == 0 && !RuleEngine.HasRules;
		}
		catch
		{
			LoadFailed = true;
			_exactOnlyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			_names = new HashSet<string>();
			_nameList = new List<string>();
			_nameSeverity = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			_extensions = new HashSet<string>();
			_icons = new HashSet<string>();
			_signatures = new List<FileHash>();
			_hashes = new HashSet<string>();
			_hashInfo = new Dictionary<string, (string, string)>();
			_trustedSigners = _defaultTrustedSigners;
			_cheatDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			_loaded = true;
		}
	}

	public bool MatchNameOrExtension(string fileName, string extension)
	{
		if (string.IsNullOrEmpty(fileName))
		{
			return false;
		}
		string lower = fileName.ToLowerInvariant();
		if (_names != null && _names.Any((string n) => lower.Contains(n, StringComparison.OrdinalIgnoreCase)))
		{
			return true;
		}
		if (!string.IsNullOrEmpty(extension) && _extensions != null && _extensions.Contains(extension))
		{
			return true;
		}
		return false;
	}

	public bool MatchIcon(string filePath)
	{
		if (_icons == null || _icons.Count == 0)
		{
			return false;
		}
		try
		{
			Icon icon = Icon.ExtractAssociatedIcon(filePath);
			if (icon == null)
			{
				return false;
			}
			using Bitmap bitmap = icon.ToBitmap();
			using MemoryStream memoryStream = new MemoryStream();
			bitmap.Save(memoryStream, ImageFormat.Png);
			string item = Convert.ToBase64String(memoryStream.ToArray());
			return _icons.Contains(item);
		}
		catch
		{
			return false;
		}
	}

	public string MatchSignature(string filePath)
	{
		string serverSeverity;
		return MatchSignature(filePath, out serverSeverity);
	}

	public string MatchSignature(string filePath, out string serverSeverity)
	{
		serverSeverity = null;
		if (_signatures.Count == 0)
		{
			return null;
		}
		try
		{
			string text = ExtractCommonName(new X509Certificate2(filePath).Subject);
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			foreach (FileHash signature in _signatures)
			{
				if (!string.IsNullOrEmpty(signature.FileSignatureName) && text.IndexOf(signature.FileSignatureName, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					serverSeverity = signature.Severity;
					return signature.CheatName ?? signature.FileSignatureName;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	public bool HasExactCheatName(string fileName, out bool exact)
	{
		exact = false;
		if (!_loaded || string.IsNullOrEmpty(fileName) || _names == null)
		{
			return false;
		}
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
		if (!string.IsNullOrEmpty(fileNameWithoutExtension) && _names.Contains(fileNameWithoutExtension))
		{
			exact = true;
			return true;
		}
		return false;
	}

	public bool NameLooksLikeCheat(string fileName, out bool exact)
	{
		if (HasExactCheatName(fileName, out exact))
		{
			return true;
		}
		exact = false;
		if (!_loaded || string.IsNullOrEmpty(fileName) || _nameList == null)
		{
			return false;
		}
		int num = 0;
		string text = null;
		foreach (string name in _nameList)
		{
			string kind;
			int num2 = NameScore(fileName, name, out kind);
			if (num2 > num)
			{
				num = num2;
				text = kind;
				if (kind == "exact")
				{
					break;
				}
			}
		}
		if (num <= 0)
		{
			return false;
		}
		exact = text == "exact";
		if (!(text == "exact") && !(text == "token"))
		{
			return text == "prefix";
		}
		return true;
	}

	public bool IsTrackedExtension(string extension)
	{
		if (string.IsNullOrEmpty(extension) || _extensions == null)
		{
			return false;
		}
		return _extensions.Contains(extension);
	}

	public bool ScanPrefilter(string fileName)
	{
		if (!_loaded || string.IsNullOrEmpty(fileName))
		{
			return false;
		}
		if (RuleEngine != null && RuleEngine.IsAnchorFileName(fileName))
		{
			return true;
		}
		if (HasExactCheatName(fileName, out var exact))
		{
			return true;
		}
		string extension = Path.GetExtension(fileName);
		if (!string.IsNullOrEmpty(extension))
		{
			if (RuleEngine != null && RuleEngine.IsAnchorExtension(extension))
			{
				return true;
			}
			if (_extensions != null && _extensions.Contains(extension))
			{
				return true;
			}
			if (!IsNoiseExtension(extension) && NameLooksLikeCheat(fileName, out exact))
			{
				return true;
			}
			return false;
		}
		return NameLooksLikeCheat(fileName, out exact);
	}

	private static bool IsNoiseExtension(string extension)
	{
		switch (extension.ToLowerInvariant())
		{
		case ".jpg":
		case ".png":
		case ".pdb":
		case ".pch":
		case ".gif":
		case ".bmp":
		case ".ico":
		case ".iso":
		case ".svg":
		case ".mp3":
		case ".mp4":
		case ".mkv":
		case ".mov":
		case ".avi":
		case ".wav":
		case ".ogg":
		case ".otf":
		case ".obj":
		case ".zip":
		case ".rar":
		case ".cab":
		case ".ttf":
		case ".jpeg":
		case ".webp":
		case ".flac":
		case ".woff":
		case ".ipch":
		case ".7z":
		case ".gz":
		case ".woff2":
			return true;
		default:
			return false;
		}
	}

	public static bool IsNoiseMediaExtension(string extension)
	{
		if (string.IsNullOrEmpty(extension))
		{
			return false;
		}
		return IsNoiseExtension(extension);
	}

	public static bool IsRunnableExtension(string extension)
	{
		if (string.IsNullOrEmpty(extension))
		{
			return false;
		}
		switch (extension.ToLowerInvariant())
		{
		case ".exe":
		case ".dll":
		case ".sys":
		case ".vbs":
		case ".asi":
		case ".msi":
		case ".scr":
		case ".jar":
		case ".com":
		case ".bat":
		case ".cmd":
		case ".ps1":
		case ".ahk":
		case ".pyc":
		case ".pyw":
		case ".lua":
		case ".py":
		case ".asar":
			return true;
		default:
			return false;
		}
	}

	public static bool IsArchiveExtension(string extension)
	{
		if (string.IsNullOrEmpty(extension))
		{
			return false;
		}
		switch (extension.ToLowerInvariant())
		{
		case ".zip":
		case ".rar":
		case ".7z":
		case ".tar":
		case ".gz":
			return true;
		default:
			return false;
		}
	}

	public static bool IsHashCandidateExtension(string extension)
	{
		if (string.IsNullOrEmpty(extension))
		{
			return false;
		}
		switch (extension.ToLowerInvariant())
		{
		case ".exe":
		case ".sys":
		case ".mod":
		case ".asi":
		case ".dat":
		case ".bin":
		case ".dll":
		case ".asar":
		case ".so":
			return true;
		default:
			return false;
		}
	}

	public string MatchHash(string filePath, out string serverSeverity)
	{
		serverSeverity = null;
		if (_hashes == null || _hashes.Count == 0)
		{
			return null;
		}
		try
		{
			using FileStream inputStream = File.OpenRead(filePath);
			using SHA256 sHA = SHA256.Create();
			string text = Convert.ToHexString(sHA.ComputeHash(inputStream));
			if (_hashes.Contains(text))
			{
				_hashInfo.TryGetValue(text, out (string, string) value);
				serverSeverity = value.Item2;
				object obj;
				if (!string.IsNullOrEmpty(value.Item1))
				{
					(obj, _) = value;
				}
				else
				{
					obj = "Detected (hash)";
				}
				return (string)obj;
			}
		}
		catch
		{
		}
		return null;
	}

	private int BestNameMatch(string fileName, out string cheatName, out string serverSeverity, out string kind)
	{
		cheatName = null;
		serverSeverity = null;
		kind = null;
		int num = 0;
		if (_nameList == null)
		{
			return 0;
		}
		foreach (string name in _nameList)
		{
			string kind2;
			int num2 = NameScore(fileName, name, out kind2);
			if (num2 > num)
			{
				num = num2;
				kind = kind2;
				cheatName = name;
				_nameSeverity.TryGetValue(name, out serverSeverity);
			}
		}
		return num;
	}

	public DetectionResult EvaluateName(string fileName)
	{
		if (!_loaded || string.IsNullOrEmpty(fileName))
		{
			return null;
		}
		string cheatName;
		string serverSeverity;
		string kind;
		int num = BestNameMatch(fileName, out cheatName, out serverSeverity, out kind);
		if (num <= 0 || (kind != "exact" && kind != "token" && kind != "prefix"))
		{
			return null;
		}
		string extension = Path.GetExtension(fileName);
		bool flag = IsRunnableExtension(extension);
		bool flag2 = cheatName != null && _exactOnlyNames.Contains(cheatName);
		bool flag3 = kind == "exact" && !flag2 && (CheatScoring.FromServer(serverSeverity) == null || flag);
		if (!flag && !IsArchiveExtension(extension))
		{
			if (!flag3)
			{
				return null;
			}
			flag3 = false;
		}
		DetectionResult detectionResult = new DetectionResult();
		detectionResult.Add("name:" + kind, num);
		detectionResult.CheatName = cheatName ?? "Detected";
		detectionResult.Severity = (flag3 ? "red" : "amber");
		return detectionResult;
	}

	private int NameScore(string fileName, string keyword, out string kind)
	{
		int num = CheatScoring.NameMatchScore(fileName, keyword, out kind);
		if (num > 0 && kind != "exact" && _exactOnlyNames.Contains(keyword))
		{
			kind = null;
			return 0;
		}
		if (num > 0 && kind == "prefix" && keyword.Length <= 4)
		{
			kind = null;
			return 0;
		}
		return num;
	}

	private static string ExtractCommonName(string subject)
	{
		if (string.IsNullOrEmpty(subject))
		{
			return null;
		}
		Match match = Regex.Match(subject, "CN\\s*=\\s*([^,]+)", RegexOptions.IgnoreCase);
		if (!match.Success)
		{
			return subject;
		}
		return match.Groups[1].Value.Trim();
	}

	public string GetCheatName(string filePath, bool useIconMatch = false, bool useSignatureMatch = false)
	{
		return Evaluate(filePath, useIconMatch, useSignatureMatch)?.CheatName;
	}

	public DetectionResult Evaluate(string filePath, bool useIconMatch = false, bool useSignatureMatch = false)
	{
		if (string.IsNullOrEmpty(filePath))
		{
			return null;
		}
		try
		{
			return Evaluate(new FileInfo(filePath), useIconMatch, useSignatureMatch, knownExactName: false);
		}
		catch
		{
			return null;
		}
	}

	public DetectionResult Evaluate(FileInfo fileInfo, bool useIconMatch, bool useSignatureMatch, bool knownExactName, bool nameGateHit = true)
	{
		if (!_loaded || fileInfo == null)
		{
			return null;
		}
		try
		{
			if (!fileInfo.Exists || fileInfo.Length > 62914560)
			{
				return null;
			}
			string fullName = fileInfo.FullName;
			DetectionResult detectionResult = new DetectionResult();
			string text = null;
			string extension = fileInfo.Extension ?? "";
			bool allowExpensive = nameGateHit || knownExactName || !IsVendorInstallPath(fullName) || (RuleEngine != null && RuleEngine.HasExpensiveRulesForExtension(extension));
			bool nameOnly = false;
			string severity = null;
			string text2 = null;
			if (RuleEngine.HasRules)
			{
				text2 = RuleEngine.Match(fileInfo, allowExpensive, out nameOnly, out severity);
			}
			bool flag = text2 != null && nameOnly;
			string text3 = CheatScoring.FromServer(severity);
			bool flag2 = text2 != null && !nameOnly && text3 != null && text3 != "red";
			bool flag3 = text2 != null && !nameOnly && !flag2;
			if (flag3)
			{
				detectionResult.Add("rule", 45);
				detectionResult.CheatName = text2;
			}
			else if (flag2)
			{
				detectionResult.Add("rule:" + text3, 20);
				detectionResult.CheatName = text2;
				text = severity;
			}
			else if (flag)
			{
				detectionResult.Add("name:rule", 35);
				detectionResult.CheatName = text2;
				if (_nameSeverity != null && _nameSeverity.TryGetValue(text2, out var value))
				{
					text = value;
				}
			}
			string name = fileInfo.Name;
			string extension2 = fileInfo.Extension;
			string cheatName = null;
			string serverSeverity = null;
			string kind = null;
			int num = 0;
			if (knownExactName || nameGateHit)
			{
				num = BestNameMatch(name, out cheatName, out serverSeverity, out kind);
			}
			bool flag4 = knownExactName || kind == "exact" || flag;
			if (num > 0)
			{
				detectionResult.Add("name:" + kind, num);
				if ((detectionResult.CheatName == "Detected" || string.IsNullOrEmpty(detectionResult.CheatName)) && !string.IsNullOrEmpty(cheatName))
				{
					detectionResult.CheatName = cheatName;
				}
				if (text == null)
				{
					text = serverSeverity;
				}
			}
			else if (!string.IsNullOrEmpty(extension2) && _extensions != null && _extensions.Contains(extension2))
			{
				detectionResult.Add("ext", 5);
			}
			bool flag5 = flag3 || flag4;
			if (useIconMatch && !flag5 && MatchIcon(fullName))
			{
				detectionResult.Add("icon", 25);
			}
			bool flag6 = false;
			if (!flag5 && (useSignatureMatch || (_hasSigNames && (num > 0 || IsHashCandidateExtension(extension2)))))
			{
				string serverSeverity2;
				string text4 = MatchSignature(fullName, out serverSeverity2);
				if (text4 != null)
				{
					detectionResult.Add("signature", 60);
					detectionResult.CheatName = text4;
					if (serverSeverity2 != null)
					{
						text = serverSeverity2;
					}
					flag6 = true;
				}
			}
			bool flag7 = false;
			if (!flag3 && !flag4 && !flag6 && (_hashSizes == null || _hashSizes.Contains(fileInfo.Length)) && (NeedsHashCheck(fullName, extension2, num) || ShouldHashDisguisedPe(fullName, extension2, num)))
			{
				string serverSeverity3;
				string text5 = MatchHash(fullName, out serverSeverity3);
				if (text5 != null)
				{
					detectionResult.Add("hash", 100);
					detectionResult.CheatName = text5;
					if (serverSeverity3 != null)
					{
						text = serverSeverity3;
					}
					flag7 = true;
				}
			}
			if (detectionResult.Signals.Count == 0)
			{
				return null;
			}
			if (!(flag3 || flag7 || flag6 || flag4) && IsTrustedPublisher(fullName))
			{
				return null;
			}
			if (IsSuspiciousPath(fullName))
			{
				detectionResult.Add("path", 10);
			}
			if (IsTimestomped(fileInfo))
			{
				detectionResult.Add("timestomp", 12);
			}
			detectionResult.Severity = CheatScoring.FromServer(text) ?? CheatScoring.Bucket(detectionResult.Score);
			string text6 = cheatName ?? text2;
			bool flag8 = text6 != null && _exactOnlyNames.Contains(text6);
			if (flag3 || flag7 || flag6 || (flag4 && !flag8 && (CheatScoring.FromServer(text) == null || IsRunnableExtension(extension2))))
			{
				detectionResult.Severity = "red";
			}
			else if (detectionResult.Severity == "red" && detectionResult.Signals.All((string s) => s.StartsWith("name", StringComparison.Ordinal) || s == "path" || s == "timestomp" || s == "ext"))
			{
				detectionResult.Severity = "amber";
			}
			return detectionResult;
		}
		catch
		{
			return null;
		}
	}

	private static bool NeedsHashCheck(string filePath, string extension, int nameScore)
	{
		if (nameScore > 0)
		{
			return true;
		}
		if (string.IsNullOrEmpty(extension))
		{
			return !IsVendorInstallPath(filePath);
		}
		switch (extension.ToLowerInvariant())
		{
		case ".exe":
		case ".bin":
		case ".asi":
		case ".dll":
		case ".sys":
		case ".mod":
		case ".asar":
		case ".so":
			return true;
		case ".ps1":
		case ".dat":
		case ".bat":
		case ".cfg":
		case ".ahk":
		case ".vbs":
		case ".cmd":
		case ".json":
		case ".js":
		case ".py":
			return !IsVendorInstallPath(filePath);
		default:
			return false;
		}
	}

	private static bool ShouldHashDisguisedPe(string filePath, string extension, int nameScore)
	{
		if (nameScore > 0)
		{
			return true;
		}
		return PeProbe.IsProbablyPe(filePath);
	}

	internal static bool IsVendorInstallPath(string filePath)
	{
		try
		{
			string fullPath = Path.GetFullPath(filePath);
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
			string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
			string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
			if (!string.IsNullOrEmpty(folderPath) && fullPath.StartsWith(Path.GetFullPath(folderPath).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			if (!string.IsNullOrEmpty(folderPath2) && fullPath.StartsWith(Path.GetFullPath(folderPath2).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			if (!string.IsNullOrEmpty(folderPath3) && fullPath.StartsWith(Path.GetFullPath(folderPath3).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private static bool IsTimestomped(FileInfo fi)
	{
		try
		{
			DateTime creationTimeUtc = fi.CreationTimeUtc;
			DateTime lastWriteTimeUtc = fi.LastWriteTimeUtc;
			if (creationTimeUtc == default(DateTime) || lastWriteTimeUtc == default(DateTime))
			{
				return false;
			}
			if (creationTimeUtc == lastWriteTimeUtc && creationTimeUtc.Ticks % 10000000 == 0L)
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private bool IsTrustedPublisher(string filePath)
	{
		try
		{
			if (!Authenticode.IsSigned(filePath))
			{
				return false;
			}
			using X509Certificate2 x509Certificate = new X509Certificate2(filePath);
			string text = ExtractCommonName(x509Certificate.Subject);
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}
			return _trustedSigners.Any((string t) => Regex.IsMatch(text, "(?<![\\p{L}\\p{N}])" + Regex.Escape(t) + "(?![\\p{L}\\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
		}
		catch
		{
			return false;
		}
	}

	private static bool IsSuspiciousPath(string path)
	{
		try
		{
			string text = path.ToLowerInvariant();
			if (text.Contains("\\temp\\") || text.Contains("\\appdata\\") || text.Contains("\\downloads\\"))
			{
				return true;
			}
			string[] array = text.Split('\\');
			foreach (string text2 in array)
			{
				if (text2.StartsWith(".") || text2.StartsWith("tmp_") || text2.Contains(".inj"))
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}
}
