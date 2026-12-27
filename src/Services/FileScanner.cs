// ghost.ggCHECKER — Сканер файлов и папок по правилам базы.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Сканер файлов и папок по правилам базы.
/// </summary>
public class FileScanner
{
	private CancellationTokenSource _cts;

	private long _scannedCount;

	private long _dirsDone;

	private long _dirsTotal;

	private int _activeWorkers;

	private long _lastProgressTick;

	private static readonly string SelfDir = SafeSelfDir();

	private const int MultiThreadThreshold = 50;

	private const int ProgressThrottleMs = 80;

	private static readonly HashSet<string> FallbackInterestingExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		".exe", ".dll", ".sys", ".bin", ".ahk", ".asar", ".dat", ".cfg", ".json", ".bat",
		".cmd", ".ps1", ".py", ".pyc", ".so", ".asi", ".mod", ".vbs", ".js", ".nix",
		".cpp", ".cs", ".h", ".hpp"
	};

	private static readonly string[] BulkSkipFragments = new string[22]
	{
		"\\rootfs\\usr\\", "\\rootfs\\lib", "\\rootfs\\etc\\", "\\rootfs\\var\\lib\\", "\\rootfs\\opt\\", "\\rootfs\\bin\\", "\\rootfs\\sbin\\", "\\rootfs\\snap\\", "\\ghostgg_zip_", "\\windows\\winsxs",
		"\\windows\\servicing", "\\windows\\installer", "\\windows\\assembly", "\\windows\\microsoft.net", "\\windows\\softwaredistribution", "\\windows\\system32\\driverstore", "\\windows\\system32\\catroot", "\\windows\\systemapps", "\\windows\\systemresources", "\\windows\\serviceprofiles",
		"\\system volume information", "\\windows.old"
	};

	private const int HddWorkers = 4;

	private const int SsdMaxWorkers = 24;

	private const int ThreadPriorityBelowNormal = -1;

	private const long FrnFileIdMask = 281474976710655L;

	private static readonly HashSet<string> MediaExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico", ".svg", ".tif", ".tiff",
		".mp3", ".wav", ".ogg", ".flac", ".m4a", ".mp4", ".mkv", ".avi", ".mov", ".webm"
	};

	private static readonly string[] BrowserCacheFragments = new string[8] { "\\code cache\\", "\\cache\\cache_data\\", "\\cache_data\\", "\\gpucache\\", "\\service worker\\cachestorage\\", "\\service worker\\scriptcache\\", "\\cache2\\entries\\", "\\inetcache\\" };

	private static readonly string SelfExeName = SafeSelfExeName();

	public bool IsRunning
	{
		get
		{
			if (_cts != null)
			{
				return !_cts.IsCancellationRequested;
			}
			return false;
		}
	}

	public event Action<FoundedFile> FileFound;

	public event Action<bool, long> SearchCompleted;

	public event Action<long, long, string> Progress;

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentThread();

	[DllImport("kernel32.dll")]
	private static extern bool SetThreadPriority(nint hThread, int nPriority);

	public async Task StartAsync(IEnumerable<string> directories, CheatDatabase cheatDb, bool useIconMatch = false, bool useSignatureMatch = false)
	{
		if (_cts != null)
		{
			return;
		}
		_cts = new CancellationTokenSource();
		CancellationToken token = _cts.Token;
		Stopwatch sw = Stopwatch.StartNew();
		Interlocked.Exchange(ref _scannedCount, 0L);
		Interlocked.Exchange(ref _dirsDone, 0L);
		Interlocked.Exchange(ref _dirsTotal, 0L);
		Interlocked.Exchange(ref _activeWorkers, 0);
		Interlocked.Exchange(ref _lastProgressTick, 0L);
		try
		{
			List<string> rootDirs = directories.Where((string d) => !string.IsNullOrEmpty(d) && Directory.Exists(d)).Select(delegate(string d)
			{
				try
				{
					return Path.GetFullPath(d);
				}
				catch
				{
					return d;
				}
			}).Distinct<string>(StringComparer.OrdinalIgnoreCase)
				.ToList();
			if (rootDirs.Count == 0)
			{
				sw.Stop();
				this.SearchCompleted?.Invoke(arg1: false, sw.ElapsedMilliseconds);
				_cts = null;
				return;
			}
			await Task.Run(delegate
			{
				HashSet<char> mftLetters = new HashSet<char>();
				List<string> list = new List<string>();
				bool flag = IsAdmin();
				foreach (string item in rootDirs)
				{
					if (token.IsCancellationRequested)
					{
						break;
					}
					if (flag && IsVolumeRoot(item) && item.Length >= 1 && MftEnumerator.IsNtfsVolume(char.ToUpperInvariant(item[0])))
					{
						mftLetters.Add(char.ToUpperInvariant(item[0]));
					}
					else
					{
						list.Add(item);
					}
				}
				if (mftLetters.Count > 0)
				{
					list = list.Where(delegate(string r)
					{
						string pathRoot = Path.GetPathRoot(r);
						return string.IsNullOrEmpty(pathRoot) || !mftLetters.Contains(char.ToUpperInvariant(pathRoot[0]));
					}).ToList();
				}
				List<Task> list2 = new List<Task>();
				foreach (char item2 in mftLetters)
				{
					char lv = item2;
					list2.Add(Task.Run(delegate
					{
						ScanVolumeMft(lv, cheatDb, useIconMatch, useSignatureMatch, token);
					}, token));
				}
				if (list.Count > 0)
				{
					List<string> roots = list;
					list2.Add(Task.Run(delegate
					{
						ScanWalk(roots, cheatDb, useIconMatch, useSignatureMatch, token);
					}, token));
				}
				if (list2.Count > 0)
				{
					Task.WaitAll(list2.ToArray());
				}
			}, token);
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception)
		{
		}
		finally
		{
			sw.Stop();
			bool isCancellationRequested = token.IsCancellationRequested;
			this.SearchCompleted?.Invoke(isCancellationRequested, sw.ElapsedMilliseconds);
			_cts = null;
		}
	}

	public void Stop()
	{
		_cts?.Cancel();
	}

	private void ScanVolumeMft(char letter, CheatDatabase db, bool useIconMatch, bool useSignatureMatch, CancellationToken token)
	{
		ReportProgress(letter + ":\\");
		if (!MftEnumerator.TryReadVolume(letter, token, out var idx) || idx == null)
		{
			ScanWalk(new List<string> { letter + ":\\" }, db, useIconMatch, useSignatureMatch, token);
			return;
		}
		string root = letter + ":\\";
		long num = idx.Files.Count;
		Interlocked.Add(ref _dirsTotal, Math.Max(1L, num / 1000));
		long doneLocal = 0L;
		int maxDegreeOfParallelism = MftWorkerCount(letter);
		ParallelOptions parallelOptions = new ParallelOptions
		{
			CancellationToken = token,
			MaxDegreeOfParallelism = maxDegreeOfParallelism
		};
		try
		{
			Parallel.ForEach(idx.Files, parallelOptions, delegate(MftFile f)
			{
				SetBelowNormal();
				if (token.IsCancellationRequested)
				{
					return;
				}
				try
				{
					if (!TryResolveMftDir(idx, f.Parent, root, out var dir) || string.IsNullOrEmpty(dir))
					{
						dir = root;
					}
					if (dir.Length == 2 && dir[1] == ':')
					{
						dir += "\\";
					}
					if (!ShouldSkipDirectory(dir))
					{
						string name = f.Name;
						if ((!IsUnderSelf(dir) || !IsOwnFile(Path.Combine(dir, name))) && TryPassFileGate(name, db, useIconMatch, useSignatureMatch, out var exactName, out var nameHit, out var fullEvaluate))
						{
							string path = Path.Combine(dir, name);
							EvaluatePath(path, db, useIconMatch, useSignatureMatch, exactName, nameHit, fullEvaluate);
						}
					}
				}
				catch
				{
				}
				finally
				{
					if ((Interlocked.Increment(ref doneLocal) & 0x3FF) == 0L)
					{
						Interlocked.Increment(ref _dirsDone);
						ReportProgress(root);
					}
				}
			});
		}
		catch (OperationCanceledException)
		{
		}
		Interlocked.Increment(ref _dirsDone);
		ReportProgress(root);
	}

	private void ScanWalk(List<string> rootDirs, CheatDatabase cheatDb, bool useIconMatch, bool useSignatureMatch, CancellationToken token)
	{
		if (rootDirs == null || rootDirs.Count == 0 || token.IsCancellationRequested)
		{
			return;
		}
		Interlocked.Add(ref _dirsTotal, rootDirs.Count);
		int num = Math.Clamp(Environment.ProcessorCount, 4, 24);
		if (CountDirectories(rootDirs, token) < 50)
		{
			foreach (string rootDir in rootDirs)
			{
				if (token.IsCancellationRequested)
				{
					break;
				}
				ScanDirectorySingle(rootDir, cheatDb, useIconMatch, useSignatureMatch, token);
			}
			return;
		}
		ConcurrentQueue<string> queue = new ConcurrentQueue<string>(rootDirs);
		Task[] array = new Task[num];
		for (int i = 0; i < num; i++)
		{
			array[i] = Task.Run(delegate
			{
				WorkerLoop(queue, cheatDb, useIconMatch, useSignatureMatch, token);
			}, token);
		}
		Task.WaitAll(array);
	}

	private void ScanDirectorySingle(string dir, CheatDatabase cheatDb, bool useIconMatch, bool useSignatureMatch, CancellationToken token)
	{
		if (token.IsCancellationRequested || ShouldSkipDirectory(dir))
		{
			MarkDirDone(dir);
			return;
		}
		try
		{
			ScanFiles(dir, cheatDb, useIconMatch, useSignatureMatch, token);
			foreach (string item in Directory.EnumerateDirectories(dir))
			{
				if (!token.IsCancellationRequested)
				{
					if (!ShouldSkipDirectory(item))
					{
						Interlocked.Increment(ref _dirsTotal);
						ScanDirectorySingle(item, cheatDb, useIconMatch, useSignatureMatch, token);
					}
					continue;
				}
				break;
			}
		}
		catch (UnauthorizedAccessException)
		{
		}
		catch (DirectoryNotFoundException)
		{
		}
		finally
		{
			MarkDirDone(dir);
		}
	}

	private void WorkerLoop(ConcurrentQueue<string> queue, CheatDatabase cheatDb, bool useIconMatch, bool useSignatureMatch, CancellationToken token)
	{
		SetBelowNormal();
		while (!token.IsCancellationRequested)
		{
			if (!queue.TryDequeue(out var result))
			{
				if (Volatile.Read(in _activeWorkers) != 0)
				{
					Thread.Sleep(1);
					continue;
				}
				break;
			}
			Interlocked.Increment(ref _activeWorkers);
			try
			{
				if (ShouldSkipDirectory(result))
				{
					MarkDirDone(result);
					continue;
				}
				try
				{
					ScanFiles(result, cheatDb, useIconMatch, useSignatureMatch, token);
					foreach (string item in Directory.EnumerateDirectories(result))
					{
						if (token.IsCancellationRequested)
						{
							return;
						}
						if (!ShouldSkipDirectory(item))
						{
							Interlocked.Increment(ref _dirsTotal);
							queue.Enqueue(item);
						}
					}
				}
				catch (UnauthorizedAccessException)
				{
				}
				catch (DirectoryNotFoundException)
				{
				}
				finally
				{
					MarkDirDone(result);
				}
			}
			finally
			{
				Interlocked.Decrement(ref _activeWorkers);
			}
		}
	}

	private void ScanFiles(string dir, CheatDatabase cheatDb, bool useIconMatch, bool useSignatureMatch, CancellationToken token)
	{
		if (token.IsCancellationRequested)
		{
			return;
		}
		bool flag = IsUnderSelf(dir);
		foreach (string item in Directory.EnumerateFiles(dir))
		{
			if (token.IsCancellationRequested)
			{
				return;
			}
			try
			{
				if (!flag || !IsOwnFile(item))
				{
					string fileName = Path.GetFileName(item);
					if (TryPassFileGate(fileName, cheatDb, useIconMatch, useSignatureMatch, out var exactName, out var nameHit, out var fullEvaluate))
					{
						EvaluatePath(item, cheatDb, useIconMatch, useSignatureMatch, exactName, nameHit, fullEvaluate);
					}
				}
			}
			catch
			{
			}
		}
		ReportProgress(dir);
	}

	private bool TryPassFileGate(string name, CheatDatabase db, bool useIconMatch, bool useSignatureMatch, out bool exactName, out bool nameHit, out bool fullEvaluate)
	{
		exactName = false;
		nameHit = false;
		fullEvaluate = false;
		if (db == null || !db.IsLoaded)
		{
			return FallbackInterestingExt.Contains(Path.GetExtension(name) ?? "");
		}
		bool flag = !useIconMatch && !useSignatureMatch && !db.HasHashes && !db.HasSignatureNames && db.ScanPrefilterUsable;
		fullEvaluate = !flag;
		string text = Path.GetExtension(name) ?? "";
		if (flag && !db.ScanPrefilter(name) && !text.Equals(".zip", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		nameHit = db.HasExactCheatName(name, out exactName);
		if (!nameHit)
		{
			nameHit = db.NameLooksLikeCheat(name, out exactName);
		}
		if (!nameHit && db.RuleEngine != null && db.RuleEngine.IsAnchorFileName(name))
		{
			nameHit = true;
		}
		return true;
	}

	private static bool TryResolveMftDir(MftVolumeIndex idx, long parentFrn, string root, out string dir)
	{
		if (idx.DirPaths.TryGetValue(parentFrn, out dir) && !string.IsNullOrEmpty(dir))
		{
			return true;
		}
		long num = parentFrn & 0xFFFFFFFFFFFFL;
		if (num != parentFrn && idx.DirPaths.TryGetValue(num, out dir) && !string.IsNullOrEmpty(dir))
		{
			return true;
		}
		dir = root;
		return false;
	}

	private static void SetBelowNormal()
	{
		try
		{
			SetThreadPriority(GetCurrentThread(), -1);
		}
		catch
		{
		}
	}

	private static bool IsProbablyPe(string path)
	{
		return PeProbe.IsProbablyPe(path);
	}

	private void EvaluatePath(string path, CheatDatabase cheatDb, bool useIconMatch, bool useSignatureMatch, bool exactName, bool nameHit, bool fullEvaluate = false)
	{
		Interlocked.Increment(ref _scannedCount);
		FileInfo fileInfo = new FileInfo(path);
		if (!fileInfo.Exists)
		{
			return;
		}
		if (cheatDb != null && string.Equals(fileInfo.Extension, ".zip", StringComparison.OrdinalIgnoreCase))
		{
			EvaluateZip(fileInfo, cheatDb, useIconMatch, useSignatureMatch, exactName);
		}
		else
		{
			if (fileInfo.Length > 62914560)
			{
				return;
			}
			string text = fileInfo.Extension ?? "";
			if ((fullEvaluate && CheatDatabase.IsNoiseMediaExtension(text) && !exactName && !nameHit && !IsProbablyPe(path)) || (!exactName && !nameHit && IsUnderWindows(path) && PeProbe.IsPeishExtension(text) && IsMicrosoftSigned(path)) || IsCheckerDatabase(fileInfo))
			{
				return;
			}
			bool nameGateHit = fullEvaluate || exactName || nameHit;
			DetectionResult detectionResult = cheatDb?.Evaluate(fileInfo, useIconMatch, useSignatureMatch, exactName, nameGateHit);
			if (detectionResult == null)
			{
				return;
			}
			if (detectionResult.Signals.All((string s) => s.StartsWith("name", StringComparison.Ordinal) || s == "path" || s == "timestomp" || s == "ext") && !CheatDatabase.IsRunnableExtension(text) && !CheatDatabase.IsArchiveExtension(text) && !IsProbablyPe(path))
			{
				if (MediaExt.Contains(text) || detectionResult.Severity != "red")
				{
					return;
				}
				detectionResult.Severity = "amber";
			}
			if (detectionResult.Severity == "red" && IsBrowserCache(path) && !detectionResult.Signals.Contains("hash"))
			{
				detectionResult.Severity = "amber";
				detectionResult.CheatName += " (кэш сайта)";
			}
			ReportFound(fileInfo, detectionResult);
		}
	}

	private void EvaluateZip(FileInfo fi, CheatDatabase db, bool useIconMatch, bool useSignatureMatch, bool exactName)
	{
		DetectionResult detectionResult = null;
		if (fi.Length <= 62914560)
		{
			try
			{
				detectionResult = db.Evaluate(fi, useIconMatch, useSignatureMatch, exactName);
			}
			catch
			{
			}
		}
		DetectionResult detectionResult2 = null;
		if (!IsBrowserCache(fi.FullName) && !CheatDatabase.IsVendorInstallPath(fi.FullName))
		{
			try
			{
				detectionResult2 = ArchiveInspector.Inspect(fi.FullName, db);
			}
			catch
			{
			}
		}
		DetectionResult detectionResult3 = ((SeverityRank(detectionResult2) > SeverityRank(detectionResult)) ? detectionResult2 : detectionResult);
		if (detectionResult3 != null)
		{
			ReportFound(fi, detectionResult3);
		}
	}

	private static int SeverityRank(DetectionResult r)
	{
		if (r == null)
		{
			return -1;
		}
		string severity = r.Severity;
		if (!(severity == "red"))
		{
			if (severity == "amber")
			{
				return 1;
			}
			return 0;
		}
		return 2;
	}

	private void ReportFound(FileInfo fileInfo, DetectionResult detectionResult)
	{
		this.FileFound?.Invoke(new FoundedFile
		{
			Name = fileInfo.Name,
			CheatName = detectionResult.CheatName,
			Type = fileInfo.Extension,
			Path = fileInfo.FullName,
			Weight = (fileInfo.Length / 1024).ToString("N0") + " KB",
			LastChange = fileInfo.LastWriteTime.ToString("dd.MM.yyyy HH:mm"),
			LastAccess = fileInfo.LastAccessTime.ToString("dd.MM.yyyy HH:mm"),
			IsDetected = true,
			Score = detectionResult.Score,
			Severity = detectionResult.Severity,
			MatchedSignals = string.Join(", ", detectionResult.Signals),
			Source = ReadZoneSource(fileInfo.FullName),
			FileIcon = GetFileIcon(fileInfo.FullName)
		});
	}

	private void MarkDirDone(string dir)
	{
		Interlocked.Increment(ref _dirsDone);
		ReportProgress(dir);
	}

	private void ReportProgress(string dir)
	{
		long tickCount = Environment.TickCount64;
		long num = Interlocked.Read(in _lastProgressTick);
		if ((tickCount - num >= 80 || num == 0L) && Interlocked.CompareExchange(ref _lastProgressTick, tickCount, num) == num)
		{
			long num2 = Interlocked.Read(in _dirsDone);
			long num3 = Interlocked.Read(in _dirsTotal);
			long arg = ((num3 > 0) ? Math.Min(100L, num2 * 100 / num3) : 0);
			this.Progress?.Invoke(Interlocked.Read(in _scannedCount), arg, dir);
		}
	}

	private static int MftWorkerCount(char letter)
	{
		try
		{
			if (new DriveInfo(letter + ":").DriveType != DriveType.Fixed)
			{
				return 4;
			}
			return Math.Clamp(Environment.ProcessorCount, 4, 24);
		}
		catch
		{
		}
		return 4;
	}

	private static bool IsVolumeRoot(string path)
	{
		try
		{
			string text = Path.GetFullPath(path).TrimEnd('\\');
			return text.Length == 2 && text[1] == ':';
		}
		catch
		{
			return false;
		}
	}

	private static bool IsAdmin()
	{
		try
		{
			using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
			return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
		}
		catch
		{
			return false;
		}
	}

	private static string SafeSelfDir()
	{
		try
		{
			return Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\') + "\\";
		}
		catch
		{
			return "";
		}
	}

	private static bool IsUnderSelf(string dir)
	{
		if (string.IsNullOrEmpty(SelfDir) || string.IsNullOrEmpty(dir))
		{
			return false;
		}
		try
		{
			return (Path.GetFullPath(dir).TrimEnd('\\') + "\\").StartsWith(SelfDir, StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	private static bool IsBrowserCache(string path)
	{
		string p = (path ?? "").ToLowerInvariant();
		return BrowserCacheFragments.Any((string f) => p.Contains(f));
	}

	private static bool IsCheckerDatabase(FileInfo fi)
	{
		if (!fi.Name.Equals("database.json", StringComparison.OrdinalIgnoreCase) || fi.Length > 16777216)
		{
			return false;
		}
		try
		{
			using FileStream fileStream = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			byte[] array = new byte[(int)Math.Min(fileStream.Length, 65536L)];
			int count = fileStream.Read(array, 0, array.Length);
			string text = Encoding.UTF8.GetString(array, 0, count);
			return text.Contains("\"files_names\"") && (text.Contains("\"cheat_rules\"") || text.Contains("\"files_hash\""));
		}
		catch
		{
			return false;
		}
	}

	private static string SafeSelfExeName()
	{
		try
		{
			return Path.GetFileName(Environment.ProcessPath) ?? "";
		}
		catch
		{
			return "";
		}
	}

	private static bool IsOwnFile(string path)
	{
		try
		{
			string fullPath = Path.GetFullPath(path);
			if (string.IsNullOrEmpty(SelfDir) || !fullPath.StartsWith(SelfDir, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			string text = fullPath.Substring(SelfDir.Length);
			string fileName = Path.GetFileName(fullPath);
			if (text.StartsWith("data\\", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			if (text.StartsWith("Apps\\", StringComparison.OrdinalIgnoreCase) && SelfIntegrity.IsIntactTool(text.Substring(5)))
			{
				return true;
			}
			if (!text.Contains('\\') && (fileName.Equals(SelfExeName, StringComparison.OrdinalIgnoreCase) || fileName.StartsWith("GhostChecker.", StringComparison.OrdinalIgnoreCase)))
			{
				return true;
			}
			if (!PeProbe.IsPeishExtension(Path.GetExtension(fullPath)))
			{
				return text.StartsWith("Apps\\", StringComparison.OrdinalIgnoreCase);
			}
			return Authenticode.IsSigned(fullPath);
		}
		catch
		{
			return false;
		}
	}

	private static bool IsUnderWindows(string path)
	{
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
			if (string.IsNullOrEmpty(folderPath) || string.IsNullOrEmpty(path))
			{
				return false;
			}
			string text = Path.GetFullPath(path).TrimEnd('\\') + "\\";
			string value = Path.GetFullPath(folderPath).TrimEnd('\\') + "\\";
			return text.StartsWith(value, StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	private static bool IsMicrosoftSigned(string path)
	{
		try
		{
			using X509Certificate2 x509Certificate = new X509Certificate2(path);
			return (x509Certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false) ?? "").StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	private static ImageSource GetFileIcon(string path)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			using Icon icon = Icon.ExtractAssociatedIcon(path);
			if (icon == null)
			{
				return null;
			}
			BitmapSource bitmapSource = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			bitmapSource.Freeze();
			return bitmapSource;
		}
		catch
		{
			return null;
		}
	}

	private static string ReadZoneSource(string filePath)
	{
		try
		{
			string text = File.ReadAllText(filePath + ":Zone.Identifier");
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			Match match = Regex.Match(text, "HostUrl=(.+)");
			if (match.Success)
			{
				return match.Groups[1].Value.Trim();
			}
			match = Regex.Match(text, "ReferrerUrl=(.+)");
			if (match.Success)
			{
				return match.Groups[1].Value.Trim();
			}
			if (text.Contains("ZoneId=3"))
			{
				return "интернет (источник не записан)";
			}
		}
		catch
		{
		}
		return null;
	}

	private static bool ShouldSkipDirectory(string dir)
	{
		if (string.IsNullOrWhiteSpace(dir))
		{
			return true;
		}
		try
		{
			string text = (Path.GetFullPath(dir).TrimEnd('\\') + "\\").ToLowerInvariant();
			string[] bulkSkipFragments = BulkSkipFragments;
			foreach (string value in bulkSkipFragments)
			{
				if (text.Contains(value))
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

	private static int CountDirectories(List<string> roots, CancellationToken token)
	{
		int num = 0;
		foreach (string root in roots)
		{
			if (token.IsCancellationRequested)
			{
				return num;
			}
			try
			{
				foreach (string item in Directory.EnumerateDirectories(root))
				{
					_ = item;
					num++;
					if (num > 50)
					{
						return num;
					}
				}
			}
			catch
			{
			}
		}
		return num;
	}
}
