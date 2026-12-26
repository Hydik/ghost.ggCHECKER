// ghost.ggCHECKER — Окно загрузки.

using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using GhostChecker.Localization;
using GhostChecker.Models;
using GhostChecker.Services;
using Newtonsoft.Json.Linq;

namespace GhostChecker.Views;

/// <summary>
/// Окно загрузки.
/// </summary>
public partial class LoadingWindow : Window
{
	private readonly ApiClient _api;

	private readonly CheatDatabase _cheatDb;

	private ProjectInfo _projectInfo;

	private BitmapImage _mainLogo;

	public LoadingWindow()
	{
		InitializeComponent();
		AppIcon.ApplyToWindow(this);
		_api = new ApiClient();
		_cheatDb = new CheatDatabase();
		base.Loaded += OnLoaded;
	}

	private async void OnLoaded(object sender, RoutedEventArgs e)
	{
		_ = 4;
		try
		{
			if (!PrivacyConsent.Ensure(this))
			{
				Application.Current.Shutdown();
				return;
			}
			SetStatus(Strings.Get("Load_GettingInfo"), 10);
			var (list, list2) = SelfIntegrity.CheckData();
			if (list.Count > 0 || list2.Count > 0)
			{
				List<string> list3 = new List<string>();
				if (list.Count > 0)
				{
					list3.Add(Strings.Get("Load_DataTampered", string.Join(", ", list)));
				}
				if (list2.Count > 0)
				{
					list3.Add(Strings.Get("Load_DataMissing", string.Join(", ", list2)));
				}
				AppDialog.Alert(this, "ghost.ggCHECKER", string.Join("\n\n", list3), Strings.Get("Load_DataIntegrityHint"), DialogKind.Danger);
				Application.Current.Shutdown();
				return;
			}
			_projectInfo = await _api.GetProjectInfoAsync();
			if (string.IsNullOrWhiteSpace(_projectInfo.IP))
			{
				_ = ResolveIpAsync();
			}
			if (_projectInfo.IsSoftwareBanned)
			{
				AppDialog.Alert(this, "ghost.ggCHECKER", _projectInfo.SoftwareBanReason ?? Strings.Get("Load_Blocked"), null, DialogKind.Danger);
				Application.Current.Shutdown();
				return;
			}
			VersionText.Text = "1.0.0";
			if (!string.IsNullOrWhiteSpace(_projectInfo.CheckerName))
			{
				base.Title = _projectInfo.CheckerName;
			}
			else
			{
				base.Title = "ghost.ggCHECKER";
			}
			await LoadBrandingAsync();
			SetStatus(Strings.Get("Load_CheatDB"), 35);
			await _cheatDb.LoadAsync(_api);
			SetStatus(Strings.Get("Load_SteamInit"), 55);
			try
			{
				App.CurrentSteamID = SteamLocal.GetCurrentSteamId64();
				App.GameBuyDateUnix = SteamLocal.GetCs2InstallUnixTime();
			}
			catch
			{
			}
			SetStatus(Strings.Get("Load_SteamAccounts"), 70);
			List<Account> allAccounts = SteamLocal.GetAllAccounts();
			try
			{
				foreach (string item in SteamCleaningDetector.CollectHiddenSteamIds(allAccounts.Select((Account a) => a.SteamId).ToList()))
				{
					allAccounts.Add(new Account(item, "0"));
				}
			}
			catch
			{
			}
			App.LocalAccounts = allAccounts;
			SetStatus(Strings.Get("Load_Profiles"), 85);
			List<SteamAccount> accounts = await ResolveAccountsAsync(allAccounts);
			SetStatus(Strings.Get("Load_HWID"), 95);
			_ = Task.Run(delegate
			{
				try
				{
					App.HWID = HwId.Generate();
				}
				catch
				{
				}
			});
			SetStatus(Strings.Get("Load_Done"), 100);
			App.CheatDatabase = _cheatDb;
			try
			{
				DiscordService.Initialize(_projectInfo);
			}
			catch
			{
			}
			MainWindow mainWindow = new MainWindow(_projectInfo, accounts, _api, _cheatDb, _mainLogo);
			mainWindow.Show();
			Application.Current.MainWindow = mainWindow;
			Close();
		}
		catch (Exception ex)
		{
			string text = ex.ToString();
			try
			{
				string path = Path.Combine(AppContext.BaseDirectory, "error.log");
				if (File.Exists(path))
				{
					text = text + "\n\n--- error.log ---\n" + File.ReadAllText(path);
				}
			}
			catch
			{
			}
			AppDialog.Alert(this, "ghost.ggCHECKER", Strings.Get("Load_Error"), ex.Message + "\n\n" + text, DialogKind.Danger);
			Application.Current.Shutdown();
		}
	}

	private async Task ResolveIpAsync()
	{
		try
		{
			string ip = await PublicIp.ResolveAsync();
			if (!string.IsNullOrWhiteSpace(ip))
			{
				_projectInfo.IP = ip;
			}
		}
		catch
		{
		}
	}

	private static async Task<bool> HasInternetAsync()
	{
		if (!NetworkInterface.GetIsNetworkAvailable())
		{
			return false;
		}
		try
		{
			using Ping ping = new Ping();
			if ((await ping.SendPingAsync("8.8.8.8", 2000)).Status == IPStatus.Success)
			{
				return true;
			}
		}
		catch
		{
		}
		try
		{
			using HttpClient http = new HttpClient
			{
				Timeout = TimeSpan.FromSeconds(4.0)
			};
			using (await http.GetAsync("https://steamcommunity.com/"))
			{
				return true;
			}
		}
		catch
		{
			return false;
		}
	}

	private void ProgressBar_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (ProgressFill != null)
		{
			ProgressFill.Width = Math.Max(0.0, Math.Min(1.0, e.NewValue / 100.0)) * 360.0;
		}
	}

	private void SetStatus(string text, int progress)
	{
		StatusText.Text = text;
		PercentText.Text = progress + "%";
		DoubleAnimation animation = new DoubleAnimation(ProgressBar.Value, progress, TimeSpan.FromMilliseconds(250.0));
		ProgressBar.BeginAnimation(RangeBase.ValueProperty, animation);
	}

	private async Task LoadBrandingAsync()
	{
		AppIcon.ApplyToWindow(this);
		BitmapImage bitmapImage = AppIcon.LoadBitmap();
		if (bitmapImage != null)
		{
			SplashLogo.Source = Monochrome.Image(bitmapImage);
			SplashLogo.Visibility = Visibility.Visible;
			SplashSpinner.Visibility = Visibility.Collapsed;
			_mainLogo = bitmapImage;
		}
		await Task.CompletedTask;
	}

	private async Task<List<SteamAccount>> ResolveAccountsAsync(List<Account> accounts)
	{
		List<SteamAccount> result = new List<SteamAccount>();
		if (accounts == null || accounts.Count == 0)
		{
			return result;
		}
		string value = string.Join(",", accounts.Select((Account a) => a.SteamId));
		Dictionary<string, string> extraData = new Dictionary<string, string>
		{
			["steamids"] = value,
			["checkonbanproject"] = "no"
		};
		JObject jObject = null;
		try
		{
			jObject = await _api.CallAsync("getsteaminfo", extraData).WaitAsync(TimeSpan.FromSeconds(3.0));
		}
		catch
		{
		}
		Dictionary<string, JToken> dictionary = new Dictionary<string, JToken>(StringComparer.Ordinal);
		if (jObject != null)
		{
			foreach (KeyValuePair<string, JToken> item2 in jObject)
			{
				dictionary[item2.Key] = item2.Value;
			}
		}
		foreach (Account account in accounts)
		{
			if (string.IsNullOrWhiteSpace(account?.SteamId))
			{
				continue;
			}
			if (dictionary.TryGetValue(account.SteamId, out var value2) && value2 != null)
			{
				try
				{
					SteamProfileJson steamProfileJson = value2.ToObject<SteamProfileJson>();
					if (steamProfileJson != null)
					{
						SteamAccount item = new SteamAccount
						{
							SteamID64 = (steamProfileJson.SteamId ?? account.SteamId),
							Nickname = (steamProfileJson.PersonaName ?? account.SteamId),
							Vac_Ban = steamProfileJson.VacBanned,
							Avatar = (steamProfileJson.AvatarString ?? steamProfileJson.Avatar ?? ""),
							RegistrationDate = ((steamProfileJson.TimeCreated > 0) ? DateTimeOffset.FromUnixTimeSeconds(steamProfileJson.TimeCreated).LocalDateTime.ToString("dd.MM.yyyy") : "—"),
							ProfileType = steamProfileJson.CommunityVisibilityState.ToString(),
							RealName = (string.IsNullOrEmpty(steamProfileJson.RealName) ? "—" : steamProfileJson.RealName),
							LastActivity = (account.Timestamp ?? "0"),
							Lvl = steamProfileJson.Level.GetValueOrDefault(),
							VAC_SinceBan = steamProfileJson.DaysSinceBan.GetValueOrDefault(),
							IsCurrent = (account.SteamId == App.CurrentSteamID),
							LevelColorHex = SteamLocal.GetLevelColorHex(steamProfileJson.Level.GetValueOrDefault())
						};
						result.Add(item);
						continue;
					}
				}
				catch
				{
				}
			}
			result.Add(new SteamAccount
			{
				SteamID64 = account.SteamId,
				Nickname = account.SteamId,
				Vac_Ban = false,
				Avatar = "",
				RegistrationDate = "—",
				ProfileType = "—",
				RealName = "—",
				LastActivity = (account.Timestamp ?? "0"),
				Lvl = 0,
				VAC_SinceBan = 0,
				IsCurrent = (account.SteamId == App.CurrentSteamID),
				LevelColorHex = SteamLocal.GetLevelColorHex(0)
			});
		}
		return result;
	}

}
