// ghost.ggCHECKER — Интеграция с Discord Rich Presence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using GhostChecker.Localization;
using GhostChecker.Models;
using DiscordRPC;
using DiscordRPC.Logging;

namespace GhostChecker.Services;

/// <summary>
/// Интеграция с Discord Rich Presence.
/// </summary>
public static class DiscordService
{
	private static DiscordRpcClient _client;

	private static readonly object Gate;

	private static Timer _rotateTimer;

	private static ProjectInfo _info;

	private static int _memeIndex;

	private static readonly Random Rng;

	private static readonly string[] MemeStatuses;

	private static string EnabledCfgPath => Path.Combine(AppContext.BaseDirectory, "discord.cfg");

	private static string AppIdCfgPath => Path.Combine(AppContext.BaseDirectory, "discord_app_id.cfg");

	public static bool Enabled { get; set; }

	static DiscordService()
	{
		Gate = new object();
		Rng = new Random();
		MemeStatuses = new string[9] { "ghost.gg — Ищу читеров", "ghost.gg — Охочусь на скамеров", "ghost.gg — Защищаю честных игроков", "ghost.gg — Читы не пройдут!", "ghost.gg — Банхаммер готов", "ghost.gg — Банить или не банить?", "ghost.gg — Сканирую подозрительное", "ghost.gg — Справедливость близко", "ghost.gg — Вак дерьмо" };
		Enabled = true;
		try
		{
			if (File.Exists(EnabledCfgPath))
			{
				Enabled = File.ReadAllText(EnabledCfgPath).Trim() == "1";
			}
		}
		catch
		{
		}
	}

	public static void SaveConfig()
	{
		try
		{
			File.WriteAllText(EnabledCfgPath, Enabled ? "1" : "0");
		}
		catch
		{
		}
	}

	public static void SetEnabled(bool enabled, ProjectInfo info = null)
	{
		if (info != null)
		{
			_info = info;
		}
		Enabled = enabled;
		SaveConfig();
		if (Enabled)
		{
			Initialize(_info);
		}
		else
		{
			Shutdown();
		}
	}

	public static void Initialize(ProjectInfo info)
	{
		lock (Gate)
		{
			ShutdownUnlocked();
			if (!Enabled || info == null)
			{
				return;
			}
			string text = ResolveAppId(info);
			if (string.IsNullOrWhiteSpace(text))
			{
				return;
			}
			try
			{
				_info = info;
				_memeIndex = Rng.Next(MemeStatuses.Length);
				DiscordRpcClient obj = new DiscordRpcClient(text.Trim())
				{
					Logger = new NullLogger()
				};
				_client = obj;
				obj.OnReady += delegate
				{
					try
					{
						ApplyPresence();
					}
					catch
					{
					}
				};
				obj.Initialize();
				ApplyPresence();
				_rotateTimer = new Timer(delegate
				{
					try
					{
						_memeIndex = (_memeIndex + 1) % MemeStatuses.Length;
						ApplyPresence();
					}
					catch
					{
					}
				}, null, TimeSpan.FromSeconds(20.0), TimeSpan.FromSeconds(20.0));
			}
			catch
			{
				ShutdownUnlocked();
			}
		}
	}

	private static string ResolveAppId(ProjectInfo info)
	{
		if (!string.IsNullOrWhiteSpace(info.DiscordRTC_ID))
		{
			return info.DiscordRTC_ID.Trim();
		}
		try
		{
			if (File.Exists(AppIdCfgPath))
			{
				string text = File.ReadAllText(AppIdCfgPath).Trim();
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static void ApplyPresence()
	{
		DiscordRpcClient client = _client;
		ProjectInfo info = _info;
		if (client != null && client.IsInitialized && info != null)
		{
			Button[] array = BuildButtons(info);
			string state = (string.IsNullOrWhiteSpace(info.CheckerName) ? "ghost.ggCHECKER" : info.CheckerName);
			string details = MemeStatuses[Math.Abs(_memeIndex % MemeStatuses.Length)];
			client.SetPresence(new RichPresence
			{
				Details = details,
				State = state,
				Timestamps = Timestamps.Now,
				Buttons = ((array.Length != 0) ? array : null)
			});
		}
	}

	private static Button[] BuildButtons(ProjectInfo info)
	{
		List<Button> list = new List<Button>();
		if (!string.IsNullOrWhiteSpace(info.LinkToWebsite) && IsHttp(info.LinkToWebsite))
		{
			list.Add(new Button
			{
				Label = Strings.Get("Discord_OpenSite"),
				Url = info.LinkToWebsite.Trim()
			});
		}
		if (!string.IsNullOrWhiteSpace(info.LinkToDiscord) && IsHttp(info.LinkToDiscord))
		{
			list.Add(new Button
			{
				Label = "Discord",
				Url = info.LinkToDiscord.Trim()
			});
		}
		if (list.Count <= 2)
		{
			return list.ToArray();
		}
		return list.GetRange(0, 2).ToArray();
	}

	private static bool IsHttp(string url)
	{
		if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
		{
			return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	public static void Shutdown()
	{
		lock (Gate)
		{
			ShutdownUnlocked();
		}
	}

	private static void ShutdownUnlocked()
	{
		try
		{
			_rotateTimer?.Dispose();
		}
		catch
		{
		}
		_rotateTimer = null;
		try
		{
			_client?.ClearPresence();
			_client?.Dispose();
		}
		catch
		{
		}
		_client = null;
		_info = null;
	}
}
