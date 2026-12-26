// ghost.ggCHECKER — Точка входа приложения: запуск, одиночный экземпляр, обработка необработанных исключений.

using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using GhostChecker.Localization;
using GhostChecker.Models;
using GhostChecker.Services;
using GhostChecker.Views;

namespace GhostChecker;

/// <summary>
/// Точка входа приложения: запуск, одиночный экземпляр, обработка необработанных исключений.
/// </summary>
public partial class App : Application
{
	private static Mutex _mutex;

	public static string CurrentSteamID { get; set; }

	public static uint GameBuyDateUnix { get; set; }

	public static List<Account> LocalAccounts { get; set; } = new List<Account>();

	public static string HWID { get; set; }

	public static CheatDatabase CheatDatabase { get; set; }

	protected override async void OnStartup(StartupEventArgs e)
	{
		if (!TryTakeSingleInstance())
		{
			KillOtherCheckerProcesses();
			if (!TryTakeSingleInstance(15, 200))
			{
				AppDialog.Alert(null, "ghost.ggCHECKER", Strings.Get("Msg_AlreadyRunning"));
				Shutdown();
				return;
			}
		}
		base.OnStartup(e);
		base.ShutdownMode = ShutdownMode.OnExplicitShutdown;
		try
		{
			await ApiClient.SelectBaseAsync();
		}
		catch
		{
		}
		// Keep the theme independent of the project accent.
		if (FirstLaunchWindow.IsFirstLaunch)
		{
			try
			{
				if (new FirstLaunchWindow().ShowDialog() != true)
				{
					Shutdown();
					return;
				}
			}
			catch
			{
			}
		}
		new LoadingWindow().Show();
		base.ShutdownMode = ShutdownMode.OnLastWindowClose;
	}

	protected override void OnExit(ExitEventArgs e)
	{
		try
		{
			DiscordService.Shutdown();
		}
		catch
		{
		}
		base.OnExit(e);
	}

	private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		try
		{
			File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}\r\n\r\n");
		}
		catch
		{
		}
		e.Handled = true;
	}

	private static bool TryTakeSingleInstance(int retries = 1, int delayMs = 0)
	{
		for (int i = 0; i < retries; i++)
		{
			if (i > 0)
			{
				Thread.Sleep(delayMs);
			}
			try
			{
				_mutex?.Dispose();
			}
			catch
			{
			}
			_mutex = null;
			try
			{
				_mutex = new Mutex(initiallyOwned: true, "ghost.gg_CHECKER_SINGLE_INSTANCE", out var createdNew);
				if (createdNew)
				{
					return true;
				}
				try
				{
					_mutex.Dispose();
				}
				catch
				{
				}
				_mutex = null;
			}
			catch
			{
				_mutex = null;
			}
		}
		return false;
	}

	private static void KillOtherCheckerProcesses()
	{
		int id = Process.GetCurrentProcess().Id;
		string text = null;
		try
		{
			text = Process.GetCurrentProcess().MainModule?.FileName;
		}
		catch
		{
		}
		Process[] processesByName = Process.GetProcessesByName("ghost.ggCHECKER");
		foreach (Process process in processesByName)
		{
			try
			{
				if (process.Id == id)
				{
					continue;
				}
				if (!string.IsNullOrEmpty(text))
				{
					try
					{
						string text2 = process.MainModule?.FileName;
						if (!string.IsNullOrEmpty(text2) && !string.Equals(text2, text, StringComparison.OrdinalIgnoreCase))
						{
							continue;
						}
					}
					catch
					{
					}
				}
				process.Kill(entireProcessTree: true);
				process.WaitForExit(4000);
			}
			catch
			{
				try
				{
					process.Kill();
					process.WaitForExit(2000);
				}
				catch
				{
				}
			}
			finally
			{
				try
				{
					process.Dispose();
				}
				catch
				{
				}
			}
		}
	}

}
