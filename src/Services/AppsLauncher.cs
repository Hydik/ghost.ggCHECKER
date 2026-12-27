// ghost.ggCHECKER — Запуск внешних утилит из папки Apps.

using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Win32;

namespace GhostChecker.Services;

/// <summary>
/// Запуск внешних утилит из папки Apps.
/// </summary>
public static class AppsLauncher
{
	public static string AppsPath => Path.Combine(AppContext.BaseDirectory, "Apps");

	public static void OpenFile(string exeRelative)
	{
		string text = Path.Combine(AppsPath, exeRelative);
		if (!File.Exists(text))
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(text)
			{
				UseShellExecute = true,
				WorkingDirectory = Path.GetDirectoryName(text)
			});
		}
		catch (Exception)
		{
		}
	}

	public static bool IsSecureBootEnabled()
	{
		try
		{
			using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Control\\SecureBoot\\State");
			object obj = registryKey?.GetValue("UEFISecureBootEnabled");
			if (obj is int num)
			{
				return num != 0;
			}
			if (obj != null && int.TryParse(obj.ToString(), out var result))
			{
				return result != 0;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	public static async Task<XDocument> RunSxmlAsync(string exeName, string tmpName, int timeoutMs = 25000)
	{
		string exePath = Path.Combine(AppsPath, exeName);
		string tmpPath = Path.Combine(Path.GetTempPath(), tmpName);
		if (!File.Exists(exePath))
		{
			return null;
		}
		try
		{
			string text = await Task.Run(delegate
			{
				try
				{
					if (File.Exists(tmpPath))
					{
						File.Delete(tmpPath);
					}
				}
				catch
				{
				}
				Process process = null;
				try
				{
					process = Process.Start(new ProcessStartInfo(exePath, "/sxml \"" + tmpPath + "\"")
					{
						UseShellExecute = false,
						CreateNoWindow = true,
						WorkingDirectory = AppsPath
					});
					if (process == null)
					{
						return (string)null;
					}
					if (!process.WaitForExit(timeoutMs))
					{
						try
						{
							process.Kill(entireProcessTree: true);
						}
						catch
						{
							try
							{
								process.Kill();
							}
							catch
							{
							}
						}
						try
						{
							process.WaitForExit(3000);
						}
						catch
						{
						}
					}
				}
				finally
				{
					try
					{
						process?.Dispose();
					}
					catch
					{
					}
				}
				if (!File.Exists(tmpPath))
				{
					return (string)null;
				}
				try
				{
					using StreamReader streamReader = new StreamReader(tmpPath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
					return streamReader.ReadToEnd();
				}
				catch
				{
					return (string)null;
				}
			});
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}
			return XDocument.Parse(CleanInvalidXmlChars(text));
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static string CleanInvalidXmlChars(string text)
	{
		return Regex.Replace(text, "[^\n\r -\ud7ff\ue000-\ufffd]", string.Empty);
	}
}
