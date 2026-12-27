// ghost.ggCHECKER — Проверка содержимого архивов.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace GhostChecker.Services;

/// <summary>
/// Проверка содержимого архивов.
/// </summary>
internal static class ArchiveInspector
{
	private const long MaxArchiveSize = 157286400L;

	private const int MaxEntries = 5000;

	private const int MaxExtracted = 10;

	private const long MaxExtractedBytes = 157286400L;

	private const long MinEntrySize = 1024L;

	private static readonly HashSet<string> ExtractExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		".exe", ".dll", ".sys", ".asi", ".bin", ".dat", ".so", ".asar", ".mod", ".ahk",
		".py", ".pyc", ".bat", ".cmd", ".ps1", ".lua", ".cfg", ".json"
	};

	public static DetectionResult Inspect(string zipPath, CheatDatabase db)
	{
		FileInfo fileInfo = new FileInfo(zipPath);
		if (db == null || !fileInfo.Exists || fileInfo.Length > 157286400 || fileInfo.Length < 22)
		{
			return null;
		}
		DetectionResult best = null;
		string bestEntry = null;
		string text = null;
		int num = 0;
		long num2 = 0L;
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(zipPath);
			int num3 = 0;
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				if (++num3 > 5000)
				{
					break;
				}
				if (string.IsNullOrEmpty(entry.Name))
				{
					continue;
				}
				string extension = Path.GetExtension(entry.Name);
				Consider(db.EvaluateName(entry.Name), entry.FullName, ref best, ref bestEntry);
				if (best != null && best.Severity == "red")
				{
					break;
				}
				if (!ExtractExt.Contains(extension) || entry.Length < 1024 || entry.Length > 62914560 || num >= 10 || num2 + entry.Length > 157286400)
				{
					continue;
				}
				if (text == null)
				{
					text = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ghostgg_zip_" + Guid.NewGuid().ToString("N").Substring(0, 8))).FullName;
				}
				string text2 = Path.Combine(text, Guid.NewGuid().ToString("N").Substring(0, 12) + extension);
				try
				{
					entry.ExtractToFile(text2, overwrite: true);
					num++;
					num2 += entry.Length;
					DetectionResult detectionResult = db.Evaluate(text2);
					if (detectionResult != null && detectionResult.Severity == "red")
					{
						Consider(detectionResult, entry.FullName, ref best, ref bestEntry);
					}
				}
				catch
				{
				}
				finally
				{
					TryDelete(text2);
				}
				if (best != null && best.Severity == "red")
				{
					break;
				}
			}
		}
		catch
		{
		}
		finally
		{
			if (text != null)
			{
				try
				{
					Directory.Delete(text, recursive: true);
				}
				catch
				{
				}
			}
		}
		if (best == null)
		{
			return null;
		}
		DetectionResult detectionResult2 = new DetectionResult
		{
			CheatName = (best.CheatName ?? "Detected") + " → внутри архива: " + bestEntry,
			Severity = best.Severity
		};
		foreach (string signal in best.Signals)
		{
			detectionResult2.Add("archive:" + signal, 0);
		}
		detectionResult2.Add("archive", best.Score);
		return detectionResult2;
	}

	private static void Consider(DetectionResult r, string entry, ref DetectionResult best, ref string bestEntry)
	{
		if (r != null && (best == null || Rank(r) > Rank(best)))
		{
			best = r;
			bestEntry = entry;
		}
	}

	private static int Rank(DetectionResult r)
	{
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

	private static void TryDelete(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch
		{
		}
	}
}
