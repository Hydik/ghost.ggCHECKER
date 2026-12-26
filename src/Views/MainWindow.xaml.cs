// ghost.ggCHECKER — Главное окно приложения.

using System;
using System.CodeDom.Compiler;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using GhostChecker.Localization;
using GhostChecker.Models;
using GhostChecker.Services;
using Microsoft.Win32;

namespace GhostChecker.Views;

/// <summary>
/// Главное окно приложения.
/// </summary>
public partial class MainWindow : Window
{
	private struct POINTL
	{
		public int X;

		public int Y;
	}

	private struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private struct MINMAXINFO
	{
		public POINTL ptReserved;

		public POINTL ptMaxSize;

		public POINTL ptMaxPosition;

		public POINTL ptMinTrackSize;

		public POINTL ptMaxTrackSize;
	}

	private struct MONITORINFO
	{
		public int cbSize;

		public RECT rcMonitor;

		public RECT rcWork;

		public int dwFlags;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct SHFILEINFO
	{
		public nint hIcon;

		public int iIcon;

		public uint dwAttributes;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szDisplayName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
		public string szTypeName;
	}

	private readonly ProjectInfo _projectInfo;

	private readonly List<SteamAccount> _accounts;

	private readonly ApiClient _api;

	private readonly CheatDatabase _cheatDb;

	private FileScanner _scanner;

	private Timer _searchTimer;

	private Stopwatch _searchStopwatch;

	private List<string> _searchDirectories;

	private bool _useIconMatch;

	private bool _useSignatureMatch;

	private List<FoundedFile> _lastSearchResults;

	private ICollectionView _searchView;

	private ObservableCollection<FoundedFile> _searchResults;

	private readonly string _sessionId = Guid.NewGuid().ToString("N");

	private List<ActivityItem> _allActivity = new List<ActivityItem>();

	private bool _activityLoading;

	private ICollectionView _activityView;

	private string _currentTab = "Search";

	private double _zoom = 1.0;

	private const int WM_NCHITTEST = 132;

	private const int WM_GETMINMAXINFO = 36;

	private const int MONITOR_DEFAULTTONEAREST = 2;

	private const double ResizeBorder = 6.0;

	private Storyboard _lampPulse;

	private bool _tracesRunning;

	private bool _procRunning;

	private bool _syncingFilters;

	private bool _renamesLoading;

	private ICollectionView _renamesView;

	public MainWindow(ProjectInfo projectInfo, List<SteamAccount> accounts, ApiClient api, CheatDatabase cheatDb, ImageSource preloadedLogo = null)
	{
		InitializeComponent();
		AppIcon.ApplyToWindow(this);
		_projectInfo = projectInfo;
		base.Title = (string.IsNullOrWhiteSpace(_projectInfo?.CheckerName) ? base.Title : _projectInfo.CheckerName);
		_accounts = accounts;
		_api = api;
		_cheatDb = cheatDb;
		ProjectLogo.Source = Icon ?? preloadedLogo;
		base.Loaded += delegate
		{
			Populate();
		};
		Strings.LanguageChanged += OnLanguageChanged;
		base.Loaded += delegate
		{
			UpdateLocalization();
		};
		base.Closed += delegate
		{
			Strings.LanguageChanged -= OnLanguageChanged;
		};
		base.Loaded += delegate
		{
			AdminReloadBtn.Visibility = (IsElevated() ? Visibility.Collapsed : Visibility.Visible);
		};
		StartSessionClock();
	}

	private void StartSessionClock()
	{
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Expected O, but got Unknown
		DateTime start = DateTime.Now;
		DispatcherTimer t = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1.0)
		};
		t.Tick += delegate
		{
			if (SessionClock != null)
			{
				SessionClock.Text = (DateTime.Now - start).ToString("hh\\:mm\\:ss");
			}
		};
		t.Start();
		base.Closed += delegate
		{
			t.Stop();
		};
	}

	private void OnLanguageChanged()
	{
		UpdateLocalization();
		PopulateSystemInfo();
		PopulateCurrentAccount();
	}

	private async void Populate()
	{
		_ = 2;
		try
		{
			FooterVersion.Text = (_projectInfo?.CheckerName ?? "ghost.ggCHECKER") + " v.1.0.0";
			SoundIcon.Opacity = (SoundService.Enabled ? 0.7 : 0.3);
			await LoadLogoAsync();
			await LoadWindowIconAsync();
			PopulateCurrentAccount();
			List<SteamAccount> itemsSource = _accounts?.Where((SteamAccount a) => !a.IsCurrent).ToList() ?? new List<SteamAccount>();
			OtherAccountsList.ItemsSource = itemsSource;
			PopulateSystemInfo();
			await PopulateLinksAndBannerAsync();
			RunAutoDetectAsync();
		}
		catch (Exception ex)
		{
			AppDialog.Alert(this, Strings.Get("Title_Error"), Strings.Get("Msg_InitError", ex.Message), null, DialogKind.Danger);
		}
	}

	private void PopulateSystemInfo()
	{
		try
		{
			WindowsInfo windowsInfo = SystemInfo.Gather();
			SysWindows.Text = Strings.Get("Sys_Windows", windowsInfo.WindowsVersion);
			SysInstallDate.Text = Strings.Get("Sys_InstallDate", windowsInfo.WindowsInstallDate);
			SysUptime.Text = Strings.Get("Sys_Uptime", windowsInfo.WindowsStartupTime ?? "—");
			SysRam.Text = Strings.Get("Sys_Ram", windowsInfo.PcRAM);
			SysCpu.Text = Strings.Get("Sys_Cpu", windowsInfo.Processor);
			SysGpu.Text = Strings.Get("Sys_Gpu", windowsInfo.GPU);
			SysMotherboard.Text = Strings.Get("Sys_Motherboard", windowsInfo.Motherboard);
			SysScreens.Text = Strings.Get("Sys_Screens", windowsInfo.ScreensCount);
			SysVm.Text = (windowsInfo.DetectVM ? Strings.Get("Sys_VmYes", windowsInfo.VMName) : Strings.Get("Sys_VmNo"));
			if (windowsInfo.ObsRunning)
			{
				SysObs.Text = Strings.Get("Sys_ObsRunning");
			}
			else if (windowsInfo.ObsInstalled)
			{
				SysObs.Text = Strings.Get("Sys_ObsInstalled");
			}
			else
			{
				SysObs.Text = Strings.Get("Sys_ObsNo");
			}
		}
		catch (Exception)
		{
		}
	}

	private async Task LoadLogoAsync()
	{
		if (ProjectLogo.Source == null)
		{
			LogoSpinner.Visibility = Visibility.Visible;
			BitmapSource bitmapImage = AppIcon.LoadBitmap() ?? AppIcon.LoadBanner();
			if (bitmapImage != null)
			{
				LogoSpinner.Visibility = Visibility.Collapsed;
				ProjectLogo.Source = Monochrome.Image(bitmapImage);
			}
			else
			{
				LogoSpinner.Visibility = Visibility.Collapsed;
				await Task.CompletedTask;
			}
		}
	}

	private async Task PopulateLinksAndBannerAsync()
	{
		try
		{
			SetLink(LinkWebsite, Strings.Get("Link_Website"), _projectInfo?.LinkToWebsite);
			string text = _projectInfo?.LinkToDiscord;
			if (string.IsNullOrWhiteSpace(text))
			{
				text = "";
			}
			LinkDiscord.Text = Strings.Get("Link_Discord").ToUpperInvariant();
			LinkDiscordPanel.Tag = text;
			LinkDiscordPanel.Visibility = Visibility.Visible;
			SetLink(LinkVK, Strings.Get("Link_VK"), _projectInfo?.LinkToVK);
			if (_projectInfo != null && _projectInfo.IsShowBanner1 && !string.IsNullOrEmpty(_projectInfo.Banner1Url))
			{
				BitmapImage bitmapImage = await ImageLoader.DownloadAsync(_projectInfo.Banner1Url);
				if (bitmapImage != null)
				{
					BannerImage.Source = Monochrome.Image(bitmapImage);
					BannerTextTop.Text = _projectInfo.Banner1TextTop ?? "";
					BannerTextLink.Text = _projectInfo.Banner1TextLink ?? "";
					BannerPanel.Visibility = Visibility.Visible;
				}
			}
		}
		catch
		{
		}
	}

	private static void SetLink(TextBlock tb, string label, string url)
	{
		if (string.IsNullOrEmpty(url))
		{
			tb.Visibility = Visibility.Collapsed;
			return;
		}
		tb.Text = label;
		tb.Tag = url;
		tb.Visibility = Visibility.Visible;
	}

	private static void OpenUrl(string url)
	{
		if (!Safety.IsSafeWebUrl(url))
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(url)
			{
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}

	private void OpenSite_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Click();
		OpenUrl((sender as FrameworkElement)?.Tag as string);
	}

	private void OpenAllSites_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Click();
		string[] array = new string[12]
		{
			"https://xone.fun/", "https://ru.neverlose.cc/", "https://memesense.gg/auth/login", "https://fatality.win/login/", "https://midnight.im/", "https://select-place.ru/", "https://nixware.cc/", "https://oplata.info/info/", "https://e.mail.ru/inbox", "https://mail.google.com/mail/u/0/#inbox",
			"https://studio.youtube.com", "https://vk.ru/groups"
		};
		for (int i = 0; i < array.Length; i++)
		{
			OpenUrl(array[i]);
		}
	}

	private void BrandTitle_Click(object s, MouseButtonEventArgs e)
	{
		SoundService.Click();
		OpenUrl("");
	}

	private void LinkWebsite_Click(object s, MouseButtonEventArgs e)
	{
		SoundService.Click();
		OpenUrl((s as FrameworkElement)?.Tag as string);
	}

	private void LinkDiscord_Click(object s, MouseButtonEventArgs e)
	{
		SoundService.Click();
		string text = LinkDiscordPanel.Tag as string;
		if (string.IsNullOrWhiteSpace(text))
		{
			text = "";
		}
		OpenUrl(text);
	}

	private void LinkVK_Click(object s, MouseButtonEventArgs e)
	{
		SoundService.Click();
		OpenUrl((s as FrameworkElement)?.Tag as string);
	}

	private void Banner_Click(object s, MouseButtonEventArgs e)
	{
		SoundService.Click();
		OpenUrl(_projectInfo?.Banner1LinkUrl);
	}

	private async Task LoadWindowIconAsync()
	{
		AppIcon.ApplyToWindow(this);
		await Task.CompletedTask;
	}

	private async Task LoadFlagAsync()
	{
		string text = _projectInfo?.FlagURL;
		if (!string.IsNullOrEmpty(text))
		{
			BitmapImage bitmapImage = await ImageLoader.DownloadAsync(text);
			if (bitmapImage != null)
			{
				FlagImage.Source = bitmapImage;
				FlagImage.Visibility = Visibility.Visible;
			}
		}
	}

	private void PopulateCurrentAccount()
	{
		SteamAccount steamAccount = _accounts?.FirstOrDefault((SteamAccount a) => a.IsCurrent) ?? _accounts?.FirstOrDefault();
		if (steamAccount == null)
		{
			return;
		}
		CurrentNickname.Text = steamAccount.Nickname ?? "—";
		CurrentSteamId.Text = steamAccount.SteamID64 ?? "—";
		CurrentVac.Text = (steamAccount.Vac_Ban ? $"VAC: бан ({steamAccount.VAC_SinceBan} дн.)" : "VAC чист");
		CurrentProfileType.Text = "Профиль: " + (steamAccount.ProfileTypeFormatted ?? "—");
		string text = (string.IsNullOrWhiteSpace(_projectInfo?.IP) ? "—" : _projectInfo.IP);
		if (!string.IsNullOrEmpty(_projectInfo?.CountryCode) && text != "—")
		{
			text = text + " (" + _projectInfo.CountryCode + ")";
		}
		CurrentIp.Text = text;
		LoadFlagAsync();
		CurrentRealName.Text = ((string.IsNullOrEmpty(steamAccount.RealName) || steamAccount.RealName == "—") ? "—" : steamAccount.RealName);
		CurrentRegDate.Text = steamAccount.RegistrationDate ?? "—";
		CurrentCs2Date.Text = ((App.GameBuyDateUnix != 0) ? DateTimeOffset.FromUnixTimeSeconds(App.GameBuyDateUnix).LocalDateTime.ToString("dd.MM.yyyy") : "—");
		if (string.IsNullOrEmpty(steamAccount.Avatar))
		{
			return;
		}
		try
		{
			if (steamAccount.Avatar.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || steamAccount.Avatar.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
			{
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.UriSource = new Uri(steamAccount.Avatar, UriKind.Absolute);
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.EndInit();
				CurrentAvatar.Source = bitmapImage;
				return;
			}
			using MemoryStream streamSource = new MemoryStream(Convert.FromBase64String(steamAccount.Avatar));
			BitmapImage bitmapImage2 = new BitmapImage();
			bitmapImage2.BeginInit();
			bitmapImage2.StreamSource = streamSource;
			bitmapImage2.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage2.EndInit();
			CurrentAvatar.Source = bitmapImage2;
		}
		catch
		{
		}
	}

	private void CopyCurrentSteamId_Click(object sender, MouseButtonEventArgs e)
	{
		SteamAccount steamAccount = _accounts?.FirstOrDefault((SteamAccount a) => a.IsCurrent) ?? _accounts?.FirstOrDefault();
		if (steamAccount != null)
		{
			try
			{
				Clipboard.SetText(steamAccount.SteamID64 ?? "");
			}
			catch
			{
			}
		}
	}

	private void CopyOtherSteamId_Click(object sender, MouseButtonEventArgs e)
	{
		if (!((sender as FrameworkElement)?.DataContext is SteamAccount steamAccount))
		{
			return;
		}
		try
		{
			Clipboard.SetText(steamAccount.SteamID64 ?? "");
		}
		catch
		{
		}
	}

	private void NavScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
	{
		if (NavScroll.ScrollableWidth > 0)
		{
			NavScroll.ScrollToHorizontalOffset(NavScroll.HorizontalOffset - e.Delta);
			e.Handled = true;
		}
	}

	private void NavStrip_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		PositionIndicator(false);
	}

	private void PositionIndicator(bool animate)
	{
		var tab = NavStrip.Children.OfType<RadioButton>().FirstOrDefault(button => button.IsChecked == true);
		if (tab == null || tab.ActualWidth <= 0) return;

		tab.BringIntoView();
		double x = tab.TranslatePoint(new System.Windows.Point(), NavStrip).X + tab.Padding.Left;
		double width = Math.Max(0, tab.ActualWidth - tab.Padding.Left - tab.Padding.Right);
		double oldX = IndicatorOffset.X;
		double oldWidth = TabIndicator.Width;
		IndicatorOffset.X = x;
		TabIndicator.Width = width;
		if (animate && oldWidth > 0 && SystemParameters.ClientAreaAnimation)
		{
			var duration = TimeSpan.FromMilliseconds(230);
			var ease = (IEasingFunction)FindResource("EaseOutUI");
			IndicatorOffset.BeginAnimation(TranslateTransform.XProperty,
				new DoubleAnimation(oldX, x, duration) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
			TabIndicator.BeginAnimation(WidthProperty,
				new DoubleAnimation(oldWidth, width, duration) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
		}
	}

	private void RoundedPanel_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		var panel = (Border)sender;
		double radius = panel.CornerRadius.TopLeft;
		panel.Clip = new RectangleGeometry(new Rect(e.NewSize), radius, radius);
	}

	private void MenuTab_Checked(object sender, RoutedEventArgs e)
	{
		if (!(e.OriginalSource is RadioButton radioButton) || Tab_Search == null)
		{
			return;
		}
		SoundService.Click();
		PositionIndicator(true);
		Grid tab_Search = Tab_Search;
		Grid tab_Accounts = Tab_Accounts;
		Grid tab_USB = Tab_USB;
		Grid tab_LastActivity = Tab_LastActivity;
		Grid tab_Software = Tab_Software;
		Grid tab_Registry = Tab_Registry;
		Grid tab_Traces = Tab_Traces;
		Grid tab_Processes = Tab_Processes;
		Grid tab_System = Tab_System;
		Visibility visibility = (Tab_Sites.Visibility = Visibility.Collapsed);
		Visibility visibility3 = visibility;
		visibility = (Tab_Renames.Visibility = visibility3);
		Visibility visibility5 = visibility;
		visibility = (tab_System.Visibility = visibility5);
		Visibility visibility7 = visibility;
		visibility = (tab_Processes.Visibility = visibility7);
		Visibility visibility9 = visibility;
		visibility = (tab_Traces.Visibility = visibility9);
		Visibility visibility11 = visibility;
		visibility = (tab_Registry.Visibility = visibility11);
		Visibility visibility13 = visibility;
		visibility = (tab_Software.Visibility = visibility13);
		Visibility visibility15 = visibility;
		visibility = (tab_LastActivity.Visibility = visibility15);
		Visibility visibility17 = visibility;
		visibility = (tab_USB.Visibility = visibility17);
		Visibility visibility19 = visibility;
		visibility = (tab_Accounts.Visibility = visibility19);
		Visibility visibility21 = visibility;
		tab_Search.Visibility = visibility21;
		_currentTab = radioButton.Tag?.ToString() ?? "Search";
		string text = radioButton.Tag?.ToString();
		if (text == null)
		{
			return;
		}
		switch (text.Length)
		{
		case 6:
			switch (text[1])
			{
			case 'e':
				if (text == "Search")
				{
					Tab_Search.Visibility = Visibility.Visible;
					TabTitle.Text = Strings.Get("Tab_Search");
				}
				break;
			case 'r':
				if (text == "Traces")
				{
					Tab_Traces.Visibility = Visibility.Visible;
					TabTitle.Text = Strings.Get("Tab_Traces");
				}
				break;
			case 'y':
				if (text == "System")
				{
					Tab_System.Visibility = Visibility.Visible;
					TabTitle.Text = Strings.Get("Tab_Other");
				}
				break;
			}
			break;
		case 8:
			switch (text[0])
			{
			case 'A':
				if (text == "Accounts")
				{
					Tab_Accounts.Visibility = Visibility.Visible;
					TabTitle.Text = Strings.Get("Tab_Steam");
				}
				break;
			case 'S':
				if (text == "Software")
				{
					Tab_Software.Visibility = Visibility.Visible;
					TabTitle.Text = Strings.Get("Tab_Software");
				}
				break;
			case 'R':
				if (text == "Registry")
				{
					Tab_Registry.Visibility = Visibility.Visible;
					TabTitle.Text = Strings.Get("Tab_Registry");
				}
				break;
			}
			break;
		case 3:
			if (text == "USB")
			{
				Tab_USB.Visibility = Visibility.Visible;
				TabTitle.Text = Strings.Get("Tab_USB");
			}
			break;
		case 12:
			if (text == "LastActivity")
			{
				Tab_LastActivity.Visibility = Visibility.Visible;
				TabTitle.Text = Strings.Get("Tab_LastActivity");
			}
			break;
		case 9:
			if (text == "Processes")
			{
				Tab_Processes.Visibility = Visibility.Visible;
				TabTitle.Text = Strings.Get("Tab_Processes");
			}
			break;
		case 7:
			if (text == "Renames")
			{
				Tab_Renames.Visibility = Visibility.Visible;
				TabTitle.Text = Strings.Get("Tab_Renames");
			}
			break;
		case 5:
			if (text == "Sites")
			{
				Tab_Sites.Visibility = Visibility.Visible;
				TabTitle.Text = Strings.Get("Tab_Sites");
			}
			break;
		case 4:
		case 10:
		case 11:
			break;
		}
	}

	private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.ButtonState == MouseButtonState.Pressed)
		{
			try
			{
				DragMove();
			}
			catch
			{
			}
		}
	}

	private void SetZoom(double z)
	{
		_zoom = Math.Max(1.0, Math.Min(2.2, Math.Round(z, 2)));
		if (ZoomScale != null)
		{
			ZoomScale.ScaleX = _zoom;
			ZoomScale.ScaleY = _zoom;
		}
	}

	private void ZoomIn_Click(object sender, RoutedEventArgs e)
	{
		SetZoom(_zoom + 0.1);
	}

	private void ZoomOut_Click(object sender, RoutedEventArgs e)
	{
		SetZoom(_zoom - 0.1);
	}

	private void ZoomReset_Click(object sender, RoutedEventArgs e)
	{
		SetZoom(1.0);
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Invalid comparison between Unknown and I4
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Invalid comparison between Unknown and I4
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Invalid comparison between Unknown and I4
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Invalid comparison between Unknown and I4
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Invalid comparison between Unknown and I4
		//IL_007d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Invalid comparison between Unknown and I4
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Invalid comparison between Unknown and I4
		base.OnPreviewKeyDown(e);
		if ((int)Keyboard.Modifiers == 2)
		{
			if ((int)e.Key == 141 || (int)e.Key == 85)
			{
				SetZoom(_zoom + 0.1);
				e.Handled = true;
			}
			else if ((int)e.Key == 143 || (int)e.Key == 87)
			{
				SetZoom(_zoom - 0.1);
				e.Handled = true;
			}
			else if ((int)e.Key == 34 || (int)e.Key == 74)
			{
				SetZoom(1.0);
				e.Handled = true;
			}
		}
	}

	private void RootBorder_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		if (sender is Border border)
		{
			double num = WindowState == WindowState.Maximized ? 0 : 16;
			border.CornerRadius = new CornerRadius(num);
			border.Clip = new RectangleGeometry(new Rect(0.0, 0.0, border.ActualWidth, border.ActualHeight), num, num);
		}
	}

	private void MaxRestore_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Click();
		base.WindowState = ((base.WindowState != WindowState.Maximized) ? WindowState.Maximized : WindowState.Normal);
	}

	protected override void OnStateChanged(EventArgs e)
	{
		base.OnStateChanged(e);
		if (MaxRestorePath != null)
		{
			if (base.WindowState == WindowState.Maximized)
			{
				MaxRestorePath.Data = Geometry.Parse("M8,8 H19 V19 H8 Z M5,16 V5 H16 V8");
				MaxRestoreBtn.ToolTip = "Восстановить";
			}
			else
			{
				MaxRestorePath.Data = Geometry.Parse("M5,5 H19 V19 H5 Z");
				MaxRestoreBtn.ToolTip = "Развернуть";
			}
		}
		RootBorder_SizeChanged(RootBorder, null);
	}

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		(PresentationSource.FromVisual(this) as HwndSource)?.AddHook(WndProc);
	}

	private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		//IL_0063: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Unknown result type (might be due to invalid IL or missing references)
		switch (msg)
		{
		case 36:
			WmGetMinMaxInfo(hwnd, lParam);
			handled = true;
			return IntPtr.Zero;
		case 132:
			if (base.ResizeMode == ResizeMode.CanResize && base.WindowState != WindowState.Maximized)
			{
				nint num = lParam;
				long num2 = ((IntPtr)num).ToInt64();
				int num3 = (short)(num2 & 0xFFFF);
				int num4 = (short)((num2 >> 16) & 0xFFFF);
				System.Windows.Point val;
				try
				{
					val = PointFromScreen(new System.Windows.Point((double)num3, (double)num4));
				}
				catch
				{
					return IntPtr.Zero;
				}
				bool flag = val.X <= 6.0;
				bool flag2 = val.X >= base.ActualWidth - 6.0;
				bool flag3 = val.Y <= 6.0;
				bool flag4 = val.Y >= base.ActualHeight - 6.0;
				int num5 = ((flag3 && flag) ? 13 : ((flag3 && flag2) ? 14 : ((flag4 && flag) ? 16 : ((flag4 && flag2) ? 17 : (flag ? 10 : (flag2 ? 11 : (flag3 ? 12 : (flag4 ? 15 : 0))))))));
				if (num5 == 0)
				{
					return IntPtr.Zero;
				}
				handled = true;
				return new IntPtr(num5);
			}
			break;
		}
		return IntPtr.Zero;
	}

	private void WmGetMinMaxInfo(nint hwnd, nint lParam)
	{
		MINMAXINFO structure = Marshal.PtrToStructure<MINMAXINFO>(lParam);
		nint num = MonitorFromWindow(hwnd, 2);
		if (num != IntPtr.Zero)
		{
			MONITORINFO info = new MONITORINFO
			{
				cbSize = Marshal.SizeOf<MONITORINFO>()
			};
			if (GetMonitorInfo(num, ref info))
			{
				RECT rcWork = info.rcWork;
				RECT rcMonitor = info.rcMonitor;
				structure.ptMaxPosition.X = rcWork.Left - rcMonitor.Left;
				structure.ptMaxPosition.Y = rcWork.Top - rcMonitor.Top;
				structure.ptMaxSize.X = rcWork.Right - rcWork.Left;
				structure.ptMaxSize.Y = rcWork.Bottom - rcWork.Top;
			}
		}
		double num2 = 1.0;
		double num3 = 1.0;
		try
		{
			DpiScale dpi = VisualTreeHelper.GetDpi(this);
			num2 = dpi.DpiScaleX;
			num3 = dpi.DpiScaleY;
		}
		catch
		{
		}
		structure.ptMinTrackSize.X = (int)(base.MinWidth * num2);
		structure.ptMinTrackSize.Y = (int)(base.MinHeight * num3);
		Marshal.StructureToPtr(structure, lParam, fDeleteOld: true);
	}

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint hwnd, int flags);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	private static extern bool GetMonitorInfo(nint hMonitor, ref MONITORINFO info);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint hWnd, int nCmdShow);

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint hWnd);

	[DllImport("user32.dll")]
	private static extern bool IsIconic(nint hWnd);

	private void ExitBtn_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Click();
		if (AppDialog.Confirm(this, Strings.Get("Title_Exit"), Strings.Get("Msg_ExitConfirm"), null, Strings.Get("Exit_YesBtn"), Strings.Get("Btn_No"), DialogKind.Danger))
		{
			Hide();
			Application.Current.Shutdown();
		}
	}

	private void Minimize_Click(object sender, RoutedEventArgs e)
	{
		base.WindowState = WindowState.Minimized;
	}

	private void Settings_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Click();
		SettingsWindow settingsWindow = new SettingsWindow(_projectInfo);
		settingsWindow.Owner = this;
		settingsWindow.ShowDialog();
		SoundIcon.Opacity = (SoundService.Enabled ? 0.7 : 0.3);
	}

	private void ToggleSound_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Enabled = !SoundService.Enabled;
		SoundService.SaveConfig();
		SoundIcon.Opacity = (SoundService.Enabled ? 0.7 : 0.3);
		if (SoundService.Enabled)
		{
			SoundService.Soft();
		}
	}

	private void Language_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Click();
		LanguageWindow languageWindow = new LanguageWindow();
		languageWindow.Owner = this;
		languageWindow.ShowDialog();
	}

	private void UpdateLocalization()
	{
		foreach (string key in Strings.InterfaceKeys)
			RootBorder.Resources[key] = Strings.Get(key);
		LinkDiscord.Text = Strings.Get("Link_Discord").ToUpperInvariant();
		MenuText_Renames.Text = Strings.Get("Menu_Renames");
		MenuText_Search.Text = Strings.Get("Menu_Search");
		MenuText_USB.Text = Strings.Get("Menu_USB");
		MenuText_LastActivity.Text = Strings.Get("Menu_LastActivity");
		MenuText_Software.Text = Strings.Get("Menu_Software");
		MenuText_Registry.Text = Strings.Get("Menu_Registry");
		MenuText_Other.Text = Strings.Get("Menu_Other");
		MenuText_Steam.Text = Strings.Get("Menu_Steam");
		MenuText_Traces.Text = Strings.Get("Menu_Traces");
		MenuText_Sites.Text = Strings.Get("Menu_Sites");
		SitesTitle.Text = Strings.Get("Tab_Sites");
		SitesHint.Text = Strings.Get("Sites_Hint");
		SitesBreadcrumb.Text = Strings.Get("Sites_Breadcrumb").ToUpperInvariant();
		BtnText_OpenAllSites.Text = Strings.Get("Sites_OpenAll");
		CatText_CheatSites.Text = Strings.Get("Sites_CheatCat").ToUpperInvariant();
		CatText_AccountSites.Text = Strings.Get("Sites_AccountCat").ToUpperInvariant();
		AdminReloadText.Text = Strings.Get("Traces_RunAsAdmin");
		if (!_tracesRunning)
		{
			BtnText_Traces.Text = Strings.Get("Traces_Check");
		}
		MenuText_Processes.Text = Strings.Get("Menu_Processes");
		Dispatcher.InvokeAsync(() => PositionIndicator(false), DispatcherPriority.Loaded);
		if (!_procRunning)
		{
			BtnText_Proc.Text = Strings.Get("Proc_Scan");
		}
		PCol_Name.Header = Strings.Get("Proc_ColName");
		PCol_Path.Header = Strings.Get("Col_Path");
		PCol_Note.Header = Strings.Get("Proc_ColNote");
		PCol_Risk.Header = Strings.Get("Col_Risk");
		// Re-translate the current header without changing selection or firing Checked.
		TabTitle.Text = Strings.Get(_currentTab switch
		{
			"Accounts" => "Tab_Steam",
			"System" => "Tab_Other",
			_ => "Tab_" + _currentTab
		});
		BtnText_Folders.Text = Strings.Get("Btn_Folders");
		BtnText_Search.Text = Strings.Get("Btn_Search");
		BtnText_Stop.Text = Strings.Get("Btn_Stop");
		BtnText_SelectFolders.Text = Strings.Get("Btn_SelectFolders");
		BtnText_StartSearch.Text = Strings.Get("Btn_StartSearch");
		SCol_Name.Header = Strings.Get("Col_Name");
		SCol_Cheat.Header = Strings.Get("Col_Cheat");
		SCol_Type.Header = Strings.Get("Col_Type");
		SCol_Size.Header = Strings.Get("Col_Size");
		SCol_Mod.Header = Strings.Get("Col_Modified");
		SCol_Acc.Header = Strings.Get("Col_Access");
		SCol_Path.Header = Strings.Get("Col_Path");
		SCol_Verdict.Header = Strings.Get("Col_Risk");
		CurrentAccountLabel.Text = Strings.Current == "RU" ? "ТЕКУЩИЙ АККАУНТ" : "CURRENT ACCOUNT";
		RenamesNoise.Content = Strings.Current == "RU" ? "Показать системный мусор" : "Show system noise";
		SteamText_CurrentAccount.Text = Strings.Get("Steam_CurrentAccount").ToUpperInvariant();
		SteamText_OtherAccounts.Text = Strings.Get("Steam_OtherAccounts").ToUpperInvariant();
		BtnText_ExportAccounts.Text = Strings.Get("Btn_ExportAccounts");
		CatText_FileAnalysis.Text = Strings.Get("Cat_FileAnalysis").ToUpperInvariant();
		CatText_BrowserAnalysis.Text = Strings.Get("Cat_BrowserAnalysis").ToUpperInvariant();
		CatText_GameAnalysis.Text = Strings.Get("Cat_GameAnalysis").ToUpperInvariant();
		if (CatText_Experimental != null)
		{
			CatText_Experimental.Text = Strings.Get("Cat_Experimental").ToUpperInvariant();
		}
		if (BtnText_Cs2Memory != null)
		{
			BtnText_Cs2Memory.Text = Strings.Get("MemScan_Btn");
		}
		if (BtnSub_Cs2Memory != null)
		{
			BtnSub_Cs2Memory.Text = Strings.Get("MemScan_BtnSub");
		}
		CatText_RegistryAnalysis.Text = Strings.Get("Cat_RegistryAnalysis").ToUpperInvariant();
		CatText_SystemApps.Text = Strings.Get("Cat_SystemApps").ToUpperInvariant();
		BtnText_DataUsage.Text = Strings.Get("Btn_DataUsage");
		BtnText_Nvidia.Text = Strings.Get("Btn_Nvidia");
		BtnText_Services.Text = Strings.Get("Btn_Services");
		CatText_KeyEmulation.Text = Strings.Get("Cat_KeyEmulation").ToUpperInvariant();
		BtnText_AutoCheck.Text = Strings.Get("Btn_AutoCheck");
		BtnText_Keyboard.Text = Strings.Get("Btn_Keyboard");
		CatText_Macros.Text = Strings.Get("Cat_Macros").ToUpperInvariant();
		CatText_MacrosSubtitle.Text = Strings.Get("Cat_MacrosHint");
		BtnText_MouseApp.Text = Strings.Get("Btn_MouseApp");
		BtnText_MacroCheck.Text = Strings.Get("Btn_MacroCheck");
		BtnText_BackUSB.Text = Strings.Get("Btn_Back");
		BtnText_LoadUSB.Text = ((BackUsbBtn.Visibility == Visibility.Visible) ? Strings.Get("Traces_Recheck") : Strings.Get("Btn_LoadUSB"));
		UCol_Device.Header = Strings.Get("Col_Device");
		UCol_Type.Header = Strings.Get("Col_DevType");
		UCol_Letter.Header = Strings.Get("Col_Letter");
		UCol_Conn.Header = Strings.Get("Col_Connected");
		UCol_Disc.Header = Strings.Get("Col_Disconnected");
		BtnText_LoadToolbar.Text = Strings.Get("Btn_Load");
		BtnText_ResetToolbar.Text = Strings.Get("Btn_Reset");
		BtnText_LoadOverlay.Text = Strings.Get("Btn_Load");
		BtnText_ResetOverlay.Text = Strings.Get("Btn_Reset");
		ACol_Name.Header = Strings.Get("Col_FileName");
		ACol_Path.Header = Strings.Get("Col_Path");
		ACol_Source.Header = Strings.Get("Col_Source");
		ACol_Usb.Header = Strings.Get("Col_Usb");
		ACol_Date.Header = Strings.Get("Col_Date");
		if (ActivityHintText != null)
		{
			ActivityHintText.Text = Strings.Get("Activity_Hint");
		}
		if (ActivitySourceBadge != null)
		{
			ActivitySourceBadge.Text = Strings.Get("Activity_SourceBadge");
		}
		if (FilterRemovable != null)
		{
			FilterRemovable.Content = Strings.Get("Filter_RemovableOnly");
		}
		BtnText_BackRegistry.Text = Strings.Get("Btn_Back");
		BtnText_StartAnalysis.Text = ((BackRegistryBtn.Visibility == Visibility.Visible) ? Strings.Get("Traces_Recheck") : Strings.Get("Btn_StartAnalysis"));
		RCol_App.Header = Strings.Get("Col_Application");
		RCol_Path.Header = Strings.Get("Col_Path");
		NotifText_Title.Text = Strings.Get("Notif_Title").ToUpperInvariant();
		BtnSound.ToolTip = Strings.Get("Tip_Sound");
		BtnNotif.ToolTip = Strings.Get("Tip_Notifications");
		BtnSettings.ToolTip = Strings.Get("Tip_Settings");
		BtnLanguage.ToolTip = Strings.Get("Tip_Language");
		GameStatusText.Text = Strings.Get("Game_NotRunning");
		UsbStatus.Text = Strings.Get("Status_Loading");
		RegistryStatus.Text = Strings.Get("Status_Loading");
		ActivityStatus.Text = Strings.Get("Status_LoadingActivity");
		if (_scanner == null || !_scanner.IsRunning)
		{
			SearchCount2.Text = Strings.Get("Search_Found");
		}
	}

	private void OpenNotifications_Click(object sender, RoutedEventArgs e)
	{
		NotificationsPanel.Visibility = ((NotificationsPanel.Visibility == Visibility.Visible) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void CloseNotifications_Click(object sender, RoutedEventArgs e)
	{
		NotificationsPanel.Visibility = Visibility.Collapsed;
	}

	private async Task RunAutoDetectAsync()
	{
		try
		{
			List<AutoDetectResult> list = await AutoDetectService.DetectAllAsync();
			if (list == null || list.Count == 0)
			{
				NothingDetectedText.Visibility = Visibility.Visible;
				NotificationRedDot.Visibility = Visibility.Collapsed;
			}
			else
			{
				AutoDetectList.ItemsSource = list;
				NotificationRedDot.Visibility = Visibility.Visible;
			}
		}
		catch (Exception)
		{
		}
	}

	private void AutoDetectAction_Click(object sender, RoutedEventArgs e)
	{
		if (sender is FrameworkElement { Tag: var tag } && tag is int num && num == 2)
		{
			if (WindowsServices.Start("DusmSvc"))
			{
				AppDialog.Alert(this, Strings.Get("DataUsage_Title"), Strings.Get("AD_ServiceStarted"), null, DialogKind.Success);
			}
			else
			{
				AppDialog.Alert(this, Strings.Get("DataUsage_Title"), Strings.Get("AD_ServiceStartFail"), null, DialogKind.Warning);
			}
		}
	}

	private void SelectSearchFolders_Click(object sender, RoutedEventArgs e)
	{
		SearchOptionsWindow searchOptionsWindow = new SearchOptionsWindow
		{
			Owner = this
		};
		if (searchOptionsWindow.ShowDialog() == true)
		{
			_searchDirectories = searchOptionsWindow.SelectedDirectories;
			_useIconMatch = searchOptionsWindow.UseIconMatch;
			_useSignatureMatch = searchOptionsWindow.UseSignatureMatch;
		}
	}

	private async void StartSearch_Click(object sender, RoutedEventArgs e)
	{
		if (_searchDirectories == null || _searchDirectories.Count == 0)
		{
			SearchOptionsWindow searchOptionsWindow = new SearchOptionsWindow
			{
				Owner = this
			};
			if (searchOptionsWindow.ShowDialog() == true)
			{
				_searchDirectories = searchOptionsWindow.SelectedDirectories;
				_useIconMatch = searchOptionsWindow.UseIconMatch;
				_useSignatureMatch = searchOptionsWindow.UseSignatureMatch;
			}
			if (_searchDirectories == null || _searchDirectories.Count == 0)
			{
				return;
			}
		}
		if (_scanner != null && _scanner.IsRunning)
		{
			AppDialog.Alert(this, Strings.Get("Title_Search"), Strings.Get("Msg_SearchRunning"), null, DialogKind.Warning);
			return;
		}
		SearchBlur.Radius = 0.0;
		SearchOverlay.Visibility = Visibility.Collapsed;
		SearchToolbar.Visibility = Visibility.Visible;
		StopSearchBtn.Visibility = Visibility.Visible;
		StartSearchBtn.IsEnabled = false;
		SetVerdictState("scanning");
		VerdictTitle.Text = Strings.Get("UI_VerdictState3");
		VerdictSub.Text = Strings.Get("UI_VerdictState4");
		VerdictNum.Text = "0";
		VerdictCap.Text = "0% " + Strings.Get("Search_Checked");
		ObservableCollection<FoundedFile> results = new ObservableCollection<FoundedFile>();
		_searchResults = results;
		SearchResultsGrid.ItemsSource = results;
		ICollectionView val = (_searchView = CollectionViewSource.GetDefaultView(results));
		((Collection<SortDescription>)(object)val.SortDescriptions).Clear();
		((Collection<SortDescription>)(object)val.SortDescriptions).Add(new SortDescription("SeverityRank", ListSortDirection.Ascending));
		((Collection<SortDescription>)(object)val.SortDescriptions).Add(new SortDescription("Score", ListSortDirection.Descending));
		ICollectionViewLiveShaping val2 = (ICollectionViewLiveShaping)(object)((val is ICollectionViewLiveShaping) ? val : null);
		if (val2 != null)
		{
			val2.LiveSortingProperties.Add("SeverityRank");
			val2.LiveSortingProperties.Add("Score");
			val2.IsLiveSorting = true;
		}
		ApplyResultsFilter();
		_searchStopwatch = Stopwatch.StartNew();
		_searchTimer = new Timer(1000.0);
		_searchTimer.Elapsed += delegate
		{
			((DispatcherObject)this).Dispatcher.BeginInvoke(delegate
			{
				string text = $"⏱  {_searchStopwatch.Elapsed:hh\\:mm\\:ss}";
				SearchTimer2.Text = text;
			});
		};
		_searchTimer.Start();
		_scanner = new FileScanner();
		_scanner.FileFound += delegate(FoundedFile f)
		{
			((DispatcherObject)this).Dispatcher.BeginInvoke(delegate
			{
				results.Add(f);
				UpdateSearchCount();
			});
		};
		_scanner.Progress += delegate(long scanned, long pctDone, string dir)
		{
			((DispatcherObject)this).Dispatcher.BeginInvoke(delegate
			{
				VerdictNum.Text = scanned.ToString("N0", CultureInfo.CurrentCulture);
				VerdictSub.Text = dir + "\\…";
				long num = Math.Clamp(pctDone, 0L, 100L);
				VerdictCap.Text = num.ToString(CultureInfo.InvariantCulture) + "% " + Strings.Get("Search_Checked");
				VerdictBar.IsIndeterminate = false;
				VerdictBar.Maximum = 100.0;
				VerdictBar.Value = num;
			});
		};
		_scanner.SearchCompleted += delegate(bool cancelled, long ms)
		{
			((DispatcherObject)this).Dispatcher.Invoke((Action)delegate
			{
				_searchTimer?.Stop();
				SearchTimer2.Text = $"⏱  {_searchStopwatch.Elapsed:hh\\:mm\\:ss}";
				ApplyResultsFilter();
				StartSearchBtn.IsEnabled = true;
				StopSearchBtn.Visibility = Visibility.Collapsed;
				if (cancelled)
				{
					SetVerdictState("idle");
					VerdictTitle.Text = Strings.Get("UI_VerdictState5");
					VerdictSub.Text = Strings.Get("UI_VerdictState6");
					VerdictNum.Text = "—";
					VerdictCap.Text = Strings.Get("UI_VerdictState7");
				}
				else if (results.Count > 0)
				{
					int num = results.Count((FoundedFile x) => x.Severity == "red");
					int num2 = results.Count((FoundedFile x) => x.Severity == "amber");
					int value = results.Count((FoundedFile x) => x.Severity == "mint");
					if (num > 0)
					{
						SetVerdictState("found");
						VerdictTitle.Text = Strings.Get("UI_VerdictState8");
						VerdictSub.Text = Strings.Get("UI_VerdictState9", num, num2, value);
						VerdictNum.Text = num.ToString();
						VerdictCap.Text = Strings.Get("UI_VerdictState10");
					}
					else if (num2 > 0)
					{
						SetVerdictState("attention");
						VerdictTitle.Text = Strings.Get("UI_VerdictState11");
						VerdictSub.Text = Strings.Get("UI_VerdictState12", num2, value);
						VerdictNum.Text = num2.ToString();
						VerdictCap.Text = Strings.Get("UI_VerdictState13");
					}
					else
					{
						SetVerdictState("clean");
						VerdictTitle.Text = Strings.Get("UI_VerdictState14");
						VerdictSub.Text = Strings.Get("UI_VerdictState15", value);
						VerdictNum.Text = value.ToString();
						VerdictCap.Text = Strings.Get("UI_VerdictState16");
					}
				}
				else
				{
					SetVerdictState("clean");
					VerdictTitle.Text = Strings.Get("UI_VerdictState17");
					VerdictSub.Text = Strings.Get("UI_VerdictState18");
					VerdictNum.Text = "0";
					VerdictCap.Text = Strings.Get("UI_VerdictState19");
				}
				ExportSearchResults(results);
				_lastSearchResults = results.ToList();
			});
		};
		await _scanner.StartAsync(_searchDirectories, _cheatDb, _useIconMatch, _useSignatureMatch);
	}

	private void SetVerdictState(string state)
	{
		System.Windows.Media.Color Accent;
		SolidColorBrush Br(byte alpha)
		{
			return new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, Accent.R, Accent.G, Accent.B));
		}
		switch (state)
		{
		case "scanning":
			Accent = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#DEDEDE");
			break;
		case "attention":
			Accent = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#DEDEDE");
			break;
		case "found":
			Accent = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FFFFFF");
			break;
		case "clean":
			Accent = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#9A9A9A");
			break;
		default:
			Accent = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#585858");
			break;
		}
		SolidColorBrush solidColorBrush = new SolidColorBrush(Accent);
		if (state == "idle")
		{
			VerdictBorder.BorderBrush = (System.Windows.Media.Brush)FindResource("Brush_Line");
			VerdictLamp.Background = (System.Windows.Media.Brush)FindResource("Brush_Panel2");
			VerdictLamp.BorderBrush = (System.Windows.Media.Brush)FindResource("Brush_Line2");
			VerdictNum.Foreground = (System.Windows.Media.Brush)FindResource("Brush_Text");
		}
		else
		{
			VerdictBorder.BorderBrush = Br(102);
			VerdictLamp.Background = Br(31);
			VerdictLamp.BorderBrush = Br(153);
			VerdictNum.Foreground = solidColorBrush;
		}
		System.Windows.Shapes.Path verdictLampPath = VerdictLampPath;
		verdictLampPath.Data = Geometry.Parse(state switch
		{
			"scanning" => "M11,4 A7,7 0 1 0 11,18 A7,7 0 1 0 11,4 Z M20,20 L16.2,16.2", 
			"found" => "M10.29,3.86 L1.82,18 A2,2 0 0 0 3.54,21 H20.46 A2,2 0 0 0 22.18,18 L13.71,3.86 A2,2 0 0 0 10.29,3.86 Z M12,9 V13 M12,17 H12.01", 
			"attention" => "M10.29,3.86 L1.82,18 A2,2 0 0 0 3.54,21 H20.46 A2,2 0 0 0 22.18,18 L13.71,3.86 A2,2 0 0 0 10.29,3.86 Z M12,9 V13 M12,17 H12.01", 
			"clean" => "M22,11.08 V12 A10,10 0 1 1 12,2 M22,4 L12,14.01 L9,11.01", 
			_ => "M12,22 A10,10 0 1 0 12,2 A10,10 0 1 0 12,22 M12,16 V12 M12,8 H12.01", 
		});
		VerdictLampPath.Stroke = ((state == "idle") ? ((System.Windows.Media.Brush)FindResource("Brush_Faint")) : solidColorBrush);
		if (state == "scanning")
		{
			VerdictBar.Visibility = Visibility.Visible;
			VerdictBar.IsIndeterminate = true;
			StartLampPulse();
		}
		else
		{
			VerdictBar.IsIndeterminate = false;
			VerdictBar.Visibility = Visibility.Collapsed;
			StopLampPulse();
		}
	}

	private void StartLampPulse()
	{
		StopLampPulse();
		DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.4, new Duration(TimeSpan.FromMilliseconds(750.0)))
		{
			AutoReverse = true,
			RepeatBehavior = RepeatBehavior.Forever
		};
		_lampPulse = new Storyboard();
		_lampPulse.Children.Add(doubleAnimation);
		Storyboard.SetTarget((DependencyObject)(object)doubleAnimation, (DependencyObject)(object)VerdictLamp);
		Storyboard.SetTargetProperty((DependencyObject)(object)doubleAnimation, new PropertyPath("Opacity"));
		_lampPulse.Begin();
	}

	private void StopLampPulse()
	{
		_lampPulse?.Stop();
		_lampPulse = null;
		VerdictLamp.Opacity = 1.0;
	}

	private void ExportSearchResults(ObservableCollection<FoundedFile> results)
	{
		try
		{
			if (results == null || results.Count == 0)
			{
				return;
			}
			string text = System.IO.Path.Combine(AppContext.BaseDirectory, "logs");
			Directory.CreateDirectory(text);
			string path = System.IO.Path.Combine(text, $"ExportSearch_{DateTime.Now:yyyyMMdd-HH-mm-ss}.txt");
			StringBuilder stringBuilder = new StringBuilder();
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(15, 2, stringBuilder2);
			handler.AppendLiteral("===== ");
			handler.AppendFormatted(Strings.Get("Search_ExportTitle"));
			handler.AppendLiteral(" — ");
			handler.AppendFormatted(DateTime.Now, "dd.MM.yyyy HH:mm:ss");
			handler.AppendLiteral(" =====");
			stringBuilder3.AppendLine(ref handler);
			stringBuilder.AppendLine(Strings.Get("Search_ExportCount", results.Count));
			stringBuilder.AppendLine();
			foreach (FoundedFile result in results)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(12, 5, stringBuilder2);
				handler.AppendFormatted(result.Name);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(result.CheatName);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(result.Weight);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(result.LastChange);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(result.Path);
				stringBuilder4.AppendLine(ref handler);
			}
			File.WriteAllText(path, stringBuilder.ToString());
		}
		catch
		{
		}
	}

	private void StopSearch_Click(object sender, RoutedEventArgs e)
	{
		_scanner?.Stop();
	}

	private void SearchResult_DoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (SearchResultsGrid.SelectedItem is FoundedFile foundedFile)
		{
			try
			{
				Process.Start("explorer.exe", "/select,\"" + foundedFile.Path + "\"");
			}
			catch
			{
			}
		}
	}

	private SteamAccount GetSelectedAccount()
	{
		object obj = _accounts?.FirstOrDefault((SteamAccount a) => a.IsCurrent);
		if (obj == null)
		{
			List<SteamAccount> accounts = _accounts;
			if (accounts == null)
			{
				return null;
			}
			obj = accounts.FirstOrDefault();
		}
		return (SteamAccount)obj;
	}

	private void OpenSteamProfile_Click(object sender, RoutedEventArgs e)
	{
		SteamAccount selectedAccount = GetSelectedAccount();
		if (selectedAccount == null)
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo("https://steamcommunity.com/profiles/" + selectedAccount.SteamID64)
			{
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}

	private void CopySteamId_Click(object sender, RoutedEventArgs e)
	{
		SteamAccount selectedAccount = GetSelectedAccount();
		if (selectedAccount != null)
		{
			try
			{
				Clipboard.SetText(selectedAccount.SteamID64 ?? "");
			}
			catch
			{
			}
		}
	}

	private void ExportAccounts_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			List<string> list = new List<string>();
			foreach (SteamAccount item in _accounts ?? new List<SteamAccount>())
			{
				list.Add($"{item.Nickname}\t{item.SteamID64}\tVAC:{(item.Vac_Ban ? Strings.Get("Word_Yes") : Strings.Get("Word_No"))}\tLvl:{item.Lvl}");
			}
			string text = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"GhostChecker_Accounts_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
			File.WriteAllLines(text, list);
			AppDialog.Alert(this, Strings.Get("Title_Export"), Strings.Get("Msg_Exported", _accounts?.Count ?? 0, text), null, DialogKind.Success);
		}
		catch (Exception ex)
		{
			AppDialog.Alert(this, Strings.Get("Title_Error"), Strings.Get("Msg_Error", ex.Message), null, DialogKind.Danger);
		}
	}

	private async void StartUSB_Click(object sender, RoutedEventArgs e)
	{
		StartUsbBtn.IsEnabled = false;
		BackUsbBtn.Visibility = Visibility.Collapsed;
		UsbOverlay.Visibility = Visibility.Visible;
		UsbProgressPanel.Visibility = Visibility.Visible;
		UsbStatus.Text = Strings.Get("Status_UsbStart");
		try
		{
			List<FoundedUSB> list = await NirSoftTables.LoadUsbAsync();
			FoundedUSB foundedUSB = list.FirstOrDefault((FoundedUSB x) => x.HasDisconnectDate);
			if (foundedUSB != null)
			{
				foundedUSB.IsLastDisconnected = true;
			}
			UsbGrid.ItemsSource = list;
			UsbBlur.Radius = 0.0;
			UsbOverlay.Visibility = Visibility.Collapsed;
			BackUsbBtn.Visibility = Visibility.Visible;
			BtnText_LoadUSB.Text = Strings.Get("Traces_Recheck");
		}
		catch (Exception ex)
		{
			UsbStatus.Text = Strings.Get("Msg_Error", ex.Message);
			UsbControlsRestore();
		}
		finally
		{
			UsbProgressPanel.Visibility = Visibility.Collapsed;
			StartUsbBtn.IsEnabled = true;
		}
	}

	private void BackUSB_Click(object sender, RoutedEventArgs e)
	{
		UsbControlsRestore();
	}

	private void UsbControlsRestore()
	{
		UsbGrid.ItemsSource = null;
		UsbBlur.Radius = 0.0;
		UsbOverlay.Visibility = Visibility.Visible;
		UsbProgressPanel.Visibility = Visibility.Collapsed;
		BackUsbBtn.Visibility = Visibility.Collapsed;
		StartUsbBtn.Visibility = Visibility.Visible;
		StartUsbBtn.IsEnabled = true;
		BtnText_LoadUSB.Text = Strings.Get("Btn_LoadUSB");
	}

	private static bool IsElevated()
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

	private void RelaunchAsAdmin_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			string text = Process.GetCurrentProcess().MainModule?.FileName;
			if (!string.IsNullOrEmpty(text))
			{
				Process.Start(new ProcessStartInfo(text)
				{
					UseShellExecute = true,
					Verb = "runas"
				});
				Application.Current.Shutdown();
			}
		}
		catch
		{
		}
	}

	private async void StartProcScan_Click(object sender, RoutedEventArgs e)
	{
		if (_procRunning)
		{
			return;
		}
		_procRunning = true;
		SoundService.Click();
		BtnText_Proc.Text = Strings.Get("Proc_Scanning");
		ProcOverlay.Visibility = Visibility.Visible;
		ProcOverlayTitle.Text = Strings.Get("Proc_Scanning");
		ProcSummary.Visibility = Visibility.Collapsed;
		try
		{
			var (list, num) = await Task.Run(() => ProcessScanner.Scan(_cheatDb));
			ProcGrid.ItemsSource = list;
			int num2 = list.Count((ProcessItem i) => i.Level == "alert");
			int num3 = list.Count((ProcessItem i) => i.Level == "warn");
			ProcSummaryNum.Text = (num2 + num3).ToString();
			if (num2 > 0)
			{
				ProcSummaryTitle.Text = Strings.Get("Proc_FoundTitle");
				ProcSummarySub.Text = Strings.Get("Proc_FoundSub", num2, num3, num);
			}
			else if (num3 > 0)
			{
				ProcSummaryTitle.Text = Strings.Get("Proc_WarnTitle");
				ProcSummarySub.Text = Strings.Get("Proc_WarnSub", num3, num);
			}
			else
			{
				ProcSummaryTitle.Text = Strings.Get("Proc_CleanTitle");
				ProcSummarySub.Text = Strings.Get("Proc_CleanSub", num);
			}
			ProcSummary.Visibility = Visibility.Visible;
			ProcOverlay.Visibility = ((list.Count > 0) ? Visibility.Collapsed : Visibility.Visible);
			if (list.Count == 0)
			{
				ProcOverlayTitle.Text = Strings.Get("Proc_None");
			}
		}
		catch (Exception ex)
		{
			ProcOverlayTitle.Text = Strings.Get("Msg_Error", ex.Message);
		}
		finally
		{
			BtnText_Proc.Text = Strings.Get("Proc_Rescan");
			_procRunning = false;
		}
	}

	private void ProcGrid_DoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (ProcGrid.SelectedItem is ProcessItem processItem && !string.IsNullOrEmpty(processItem.Path) && File.Exists(processItem.Path))
		{
			try
			{
				Process.Start("explorer.exe", "/select,\"" + processItem.Path + "\"");
			}
			catch
			{
			}
		}
	}

	private void TraceDetails_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is TraceSignal { HasDetails: not false } traceSignal)
		{
			TraceDetailsWindow traceDetailsWindow = new TraceDetailsWindow(traceSignal.Title, traceSignal.Items, traceSignal.DetailCols, traceSignal.SortPaths);
			traceDetailsWindow.Owner = this;
			traceDetailsWindow.ShowDialog();
		}
	}

	private async void TraceRepair_Click(object sender, RoutedEventArgs e)
	{
		if (!((sender as FrameworkElement)?.DataContext is TraceSignal traceSignal) || traceSignal.RepairKind != "datausage")
		{
			return;
		}
		SoundService.Click();
		Button btn = sender as Button;
		TextBlock tb = btn?.Content as TextBlock;
		string prev = tb?.Text;
		if (tb != null)
		{
			tb.Text = "Восстанавливаю…";
		}
		if (btn != null)
		{
			btn.IsEnabled = false;
		}
		try
		{
			(bool, string) tuple = await Task.Run(() => SrumRepair.RestoreDataUsage());
			AppDialog.Alert(this, "Использование данных", tuple.Item1 ? "Учёт восстановлен" : "Не получилось", tuple.Item2, (!tuple.Item1) ? DialogKind.Warning : DialogKind.Success);
			if (tuple.Item1 && !_tracesRunning)
			{
				StartTraces_Click(this, null);
			}
		}
		finally
		{
			if (btn != null)
			{
				btn.IsEnabled = true;
			}
			if (tb != null && prev != null)
			{
				tb.Text = prev;
			}
		}
	}

	private async void StartTraces_Click(object sender, RoutedEventArgs e)
	{
		if (_tracesRunning)
		{
			return;
		}
		_tracesRunning = true;
		SoundService.Click();
		BtnText_Traces.Text = Strings.Get("Traces_Checking");
		TracesOverlay.Visibility = Visibility.Visible;
		TracesOverlayTitle.Text = Strings.Get("Traces_Checking");
		TracesSummary.Visibility = Visibility.Collapsed;
		try
		{
			List<TraceSignal> list = await Task.Run(() => CleanupDetector.Run(_cheatDb));
			TracesList.ItemsSource = list;
			int num = list.Count((TraceSignal s) => s.Level == "alert");
			int num2 = list.Count((TraceSignal s) => s.Level == "warn");
			TracesSummaryNum.Text = (num + num2).ToString();
			if (num > 0)
			{
				TracesSummaryTitle.Text = Strings.Get("Traces_FoundTitle");
				TracesSummarySub.Text = Strings.Get("Traces_FoundSub", num, num2);
			}
			else if (num2 > 0)
			{
				TracesSummaryTitle.Text = Strings.Get("Traces_WarnTitle");
				TracesSummarySub.Text = Strings.Get("Traces_WarnSub", num2);
			}
			else
			{
				TracesSummaryTitle.Text = Strings.Get("Traces_CleanTitle");
				TracesSummarySub.Text = Strings.Get("Traces_CleanSub");
			}
			TracesSummary.Visibility = Visibility.Visible;
			TracesOverlay.Visibility = ((list.Count > 0) ? Visibility.Collapsed : Visibility.Visible);
			if (list.Count == 0)
			{
				TracesOverlayTitle.Text = Strings.Get("Traces_None");
			}
		}
		catch (Exception ex)
		{
			TracesOverlayTitle.Text = Strings.Get("Msg_Error", ex.Message);
		}
		finally
		{
			BtnText_Traces.Text = Strings.Get("Traces_Recheck");
			_tracesRunning = false;
		}
	}

	private async void StartLastActivity_Click(object sender, RoutedEventArgs e)
	{
		if (_activityLoading)
		{
			return;
		}
		_activityLoading = true;
		ActivityControls.Visibility = Visibility.Collapsed;
		ActivityProgressPanel.Visibility = Visibility.Visible;
		ActivityStatus.Text = Strings.Get("Status_LoadingActivity");
		try
		{
			List<ActivityItem> loaded = await NirSoftTables.LoadMergedActivityAsync();
			loaded = (loaded ?? new List<ActivityItem>()).OrderByDescending((ActivityItem x) => x.DateValue).ToList();
			if (loaded.Count > 4000)
			{
				loaded = loaded.GetRange(0, 4000);
			}
			await Task.Run(delegate
			{
				MarkSuspiciousActivity(loaded);
			});
			_allActivity = loaded;
			AssignExtensionIcons(_allActivity);
			ObservableCollection<ActivityItem> source = new ObservableCollection<ActivityItem>(_allActivity);
			_activityView = CollectionViewSource.GetDefaultView(source);
			((Collection<SortDescription>)(object)_activityView.SortDescriptions).Clear();
			((Collection<SortDescription>)(object)_activityView.SortDescriptions).Add(new SortDescription("DateValue", ListSortDirection.Descending));
			ActivityGrid.ItemsSource = (IEnumerable)_activityView;
			ApplyActivityFilter();
			ActivityBlur.Radius = 0.0;
			ActivityOverlay.Visibility = Visibility.Collapsed;
			ActivityToolbar.Visibility = Visibility.Visible;
		}
		catch (Exception ex)
		{
			ActivityControls.Visibility = Visibility.Visible;
			ActivityStatus.Text = Strings.Get("Msg_Error", ex.Message);
		}
		finally
		{
			ActivityProgressPanel.Visibility = Visibility.Collapsed;
			if (ActivityOverlay.Visibility == Visibility.Visible)
			{
				ActivityControls.Visibility = Visibility.Visible;
			}
			_activityLoading = false;
		}
	}

	private void ResetActivityFilter_Click(object sender, RoutedEventArgs e)
	{
		_syncingFilters = true;
		try
		{
			CheckBox filterExe = FilterExe;
			CheckBox filterRar = FilterRar;
			CheckBox filterZip = FilterZip;
			CheckBox filterAhk = FilterAhk;
			bool? flag = (FilterCs2.IsChecked = false);
			bool? flag3 = flag;
			flag = (filterAhk.IsChecked = flag3);
			bool? flag5 = flag;
			flag = (filterZip.IsChecked = flag5);
			bool? flag7 = flag;
			flag = (filterRar.IsChecked = flag7);
			bool? isChecked = flag;
			filterExe.IsChecked = isChecked;
			CheckBox filterExe2 = FilterExe2;
			CheckBox filterRar2 = FilterRar2;
			CheckBox filterZip2 = FilterZip2;
			CheckBox filterAhk2 = FilterAhk2;
			flag = (FilterCs22.IsChecked = false);
			flag3 = flag;
			flag = (filterAhk2.IsChecked = flag3);
			flag5 = flag;
			flag = (filterZip2.IsChecked = flag5);
			flag7 = flag;
			flag = (filterRar2.IsChecked = flag7);
			isChecked = flag;
			filterExe2.IsChecked = isChecked;
			ActivityRegex.IsChecked = false;
			ActivityRegex2.IsChecked = false;
			FilterRemovable.IsChecked = false;
			FilterRemovable2.IsChecked = false;
			ActivitySearch.Text = "";
			ActivitySearch2.Text = "";
		}
		finally
		{
			_syncingFilters = false;
		}
		ApplyActivityFilter();
	}

	private void ActivityFilter_Changed(object sender, RoutedEventArgs e)
	{
		if (_syncingFilters)
		{
			return;
		}
		_syncingFilters = true;
		try
		{
			if (sender is CheckBox { IsChecked: var isChecked, Name: { } name })
			{
				switch (name.Length)
				{
				case 9:
					switch (name[6])
					{
					case 'E':
						if (name == "FilterExe")
						{
							FilterExe2.IsChecked = isChecked;
						}
						break;
					case 'R':
						if (name == "FilterRar")
						{
							FilterRar2.IsChecked = isChecked;
						}
						break;
					case 'Z':
						if (name == "FilterZip")
						{
							FilterZip2.IsChecked = isChecked;
						}
						break;
					case 'A':
						if (name == "FilterAhk")
						{
							FilterAhk2.IsChecked = isChecked;
						}
						break;
					case 'C':
						if (name == "FilterCs2")
						{
							FilterCs22.IsChecked = isChecked;
						}
						break;
					}
					break;
				case 10:
					switch (name[6])
					{
					case 'E':
						if (name == "FilterExe2")
						{
							FilterExe.IsChecked = isChecked;
						}
						break;
					case 'R':
						if (name == "FilterRar2")
						{
							FilterRar.IsChecked = isChecked;
						}
						break;
					case 'Z':
						if (name == "FilterZip2")
						{
							FilterZip.IsChecked = isChecked;
						}
						break;
					case 'A':
						if (name == "FilterAhk2")
						{
							FilterAhk.IsChecked = isChecked;
						}
						break;
					case 'C':
						if (name == "FilterCs22")
						{
							FilterCs2.IsChecked = isChecked;
						}
						break;
					}
					break;
				case 13:
					if (name == "ActivityRegex")
					{
						ActivityRegex2.IsChecked = isChecked;
					}
					break;
				case 14:
					if (name == "ActivityRegex2")
					{
						ActivityRegex.IsChecked = isChecked;
					}
					break;
				case 15:
					if (name == "FilterRemovable")
					{
						FilterRemovable2.IsChecked = isChecked;
					}
					break;
				case 16:
					if (name == "FilterRemovable2")
					{
						FilterRemovable.IsChecked = isChecked;
					}
					break;
				case 11:
				case 12:
					break;
				}
			}
		}
		finally
		{
			_syncingFilters = false;
		}
		ApplyActivityFilter();
	}

	private void ActivitySearch_Changed(object sender, TextChangedEventArgs e)
	{
		if (_syncingFilters)
		{
			return;
		}
		_syncingFilters = true;
		try
		{
			if (sender == ActivitySearch && ActivitySearch2 != null)
			{
				ActivitySearch2.Text = ActivitySearch.Text;
			}
			else if (sender == ActivitySearch2 && ActivitySearch != null)
			{
				ActivitySearch.Text = ActivitySearch2.Text;
			}
		}
		finally
		{
			_syncingFilters = false;
		}
		ApplyActivityFilter();
	}

	private void ApplyActivityFilter()
	{
		if (_activityView == null)
		{
			return;
		}
		string text = ActivitySearch.Text?.ToLowerInvariant() ?? "";
		List<string> exts = new List<string>();
		if (FilterExe.IsChecked == true)
		{
			exts.Add(".exe");
		}
		if (FilterRar.IsChecked == true)
		{
			exts.Add(".rar");
		}
		if (FilterZip.IsChecked == true)
		{
			exts.Add(".zip");
		}
		if (FilterAhk.IsChecked == true)
		{
			exts.Add(".ahk");
		}
		if (FilterCs2.IsChecked == true)
		{
			exts.Add("cs2");
		}
		bool onlyRemovable = FilterRemovable.IsChecked == true || (FilterRemovable2?.IsChecked == true);
		CheckBox activityRegex = ActivityRegex;
		bool num = (activityRegex != null && activityRegex.IsChecked == true) || (ActivityRegex2?.IsChecked == true);
		Regex rx = null;
		string text2 = ActivitySearch.Text ?? "";
		if (num && !string.IsNullOrEmpty(text2))
		{
			try
			{
				rx = new Regex(text2, RegexOptions.IgnoreCase);
			}
			catch
			{
				rx = null;
			}
		}
		_activityView.Filter = delegate(object obj2)
		{
			ActivityItem item = obj2 as ActivityItem;
			if (item == null)
			{
				return false;
			}
			if (onlyRemovable && !item.IsRemovable)
			{
				return false;
			}
			if (exts.Count > 0 && !exts.Any(delegate(string e)
			{
				string extension = item.Extension;
				return (extension != null && extension.Contains(e)) || (item.Path?.ToLowerInvariant().Contains(e) ?? false);
			}))
			{
				return false;
			}
			if (rx != null)
			{
				if (!rx.IsMatch(item.Path ?? ""))
				{
					return rx.IsMatch(item.Name ?? "");
				}
				return true;
			}
			if (!string.IsNullOrEmpty(text))
			{
				string name = item.Name;
				if (name == null || !name.ToLowerInvariant().Contains(text))
				{
					string path = item.Path;
					if (path == null || !path.ToLowerInvariant().Contains(text))
					{
						string source = item.Source;
						if (source == null || !source.ToLowerInvariant().Contains(text))
						{
							return false;
						}
					}
				}
			}
			return true;
		};
	}

	private void ActivityGrid_DoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (!(ActivityGrid.SelectedItem is ActivityItem activityItem) || string.IsNullOrEmpty(activityItem.Path))
		{
			return;
		}
		try
		{
			if (File.Exists(activityItem.Path))
			{
				Process.Start("explorer.exe", "/select,\"" + activityItem.Path + "\"");
				return;
			}
			string text = null;
			try
			{
				text = System.IO.Path.GetDirectoryName(activityItem.Path);
			}
			catch
			{
			}
			if (!string.IsNullOrEmpty(text) && Directory.Exists(text))
			{
				Process.Start("explorer.exe", "\"" + text + "\"");
			}
		}
		catch
		{
		}
	}

	private void Open_UserAssist_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("UserAssistView.exe");
	}

	private void Open_SystemInformer_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("SystemInformer\\SystemInformer.exe");
	}

	private void Open_Cs2MemoryScan_Click(object s, RoutedEventArgs e)
	{
		SoundService.Click();
		Cs2MemoryWindow cs2MemoryWindow = new Cs2MemoryWindow(_cheatDb);
		cs2MemoryWindow.Owner = this;
		cs2MemoryWindow.ShowDialog();
	}

	private void Open_EasyCheatDetector_Click(object s, RoutedEventArgs e)
	{
		if (!SelfIntegrity.IsIntactTool("EasyCheatDetector.exe"))
		{
			MessageBox.Show("Файл EasyCheatDetector отсутствует или его контрольная сумма изменилась.");
		}
		else
		{
			AppsLauncher.OpenFile("EasyCheatDetector.exe");
		}
	}

	private void Open_BrowserDownloads_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("BrowserDownloadsView.exe");
	}

	private void Open_ShellbagAnalyzer_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("ShellbagAnalyzer.exe");
	}

	private void Open_Everything_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("Everything.exe");
	}

	private void Open_BrowsingHistory_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("BrowsingHistoryView.exe");
	}

	private void Open_OpenedFiles_Click(object s, RoutedEventArgs e)
	{
		if (AppsLauncher.IsSecureBootEnabled())
		{
			if (AppDialog.Confirm(this, "Открытые файлы", "OpenedFilesView не работает при включённом Secure Boot.", "Это ограничение драйвера NirSoft (ошибка 100002), а не чекера.\n\nОткрыть System Informer? Там в окне процесса можно смотреть Handles — открытые файлы и дескрипторы.", "Открыть System Informer", "Отмена"))
			{
				AppsLauncher.OpenFile("SystemInformer\\SystemInformer.exe");
			}
		}
		else
		{
			AppsLauncher.OpenFile("OpenedFilesView.exe");
		}
	}

	private void Open_RegistryFinder_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("RegistryFinder.exe");
	}

	private void Open_ExecutedPrograms_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("ExecutedProgramsList.exe");
	}

	private void MarkSuspiciousActivity(List<ActivityItem> items)
	{
		if (items == null || _cheatDb == null)
		{
			return;
		}
		foreach (ActivityItem item in items)
		{
			string text = "";
			if (_cheatDb.NameLooksLikeCheat(item.Name, out var exact))
			{
				text = (exact ? "red" : "amber");
			}
			string path = item.Path;
			string onDisk = "";
			if (text != "" && !string.IsNullOrEmpty(path) && IsUserFolderPath(path) && IsFastLocalPath(path))
			{
				try
				{
					if (File.Exists(path))
					{
						onDisk = "есть";
						try
						{
							DetectionResult detectionResult = _cheatDb.Evaluate(path);
							if (detectionResult != null && detectionResult.Severity == "red")
							{
								text = "red";
							}
						}
						catch
						{
						}
					}
					else
					{
						onDisk = "нет";
					}
				}
				catch
				{
				}
			}
			item.Level = text;
			item.IsSuspicious = text != "";
			item.OnDisk = onDisk;
		}
	}

	private string FindRenamedCheat(string gonePath, string goneName, Dictionary<string, List<string>> cache)
	{
		try
		{
			string directoryName = System.IO.Path.GetDirectoryName(gonePath);
			if (string.IsNullOrEmpty(directoryName) || !Directory.Exists(directoryName))
			{
				return null;
			}
			if (!cache.TryGetValue(directoryName, out var value))
			{
				value = new List<string>();
				int num = 0;
				foreach (string item in Directory.EnumerateFiles(directoryName, "*.exe"))
				{
					if (++num > 60)
					{
						break;
					}
					try
					{
						if (_cheatDb.Evaluate(item) != null)
						{
							value.Add(System.IO.Path.GetFileName(item));
						}
					}
					catch
					{
					}
				}
				cache[directoryName] = value;
			}
			foreach (string item2 in value)
			{
				if (!string.Equals(item2, goneName, StringComparison.OrdinalIgnoreCase))
				{
					return item2;
				}
			}
			return null;
		}
		catch
		{
			return null;
		}
	}

	private static bool IsUserFolderPath(string p)
	{
		if (string.IsNullOrEmpty(p))
		{
			return false;
		}
		string text = p.ToLowerInvariant();
		if (!text.Contains("\\users\\") && !text.Contains("\\downloads\\") && !text.Contains("\\temp\\") && !text.Contains("\\appdata\\"))
		{
			return text.Contains("\\desktop\\");
		}
		return true;
	}

	private static bool IsFastLocalPath(string path)
	{
		if (!string.IsNullOrWhiteSpace(path) && path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':')
		{
			if (path[2] != '\\')
			{
				return path[2] == '/';
			}
			return true;
		}
		return false;
	}

	private IEnumerable<RadioButton> FindMenuRadioButtons()
	{
		return LogicalTreeHelperDescendants((DependencyObject)(object)this).OfType<RadioButton>();
	}

	private static IEnumerable<DependencyObject> LogicalTreeHelperDescendants(DependencyObject root)
	{
		foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
		{
			yield return child;
			foreach (DependencyObject item in LogicalTreeHelperDescendants(child))
			{
				yield return item;
			}
		}
	}

	private void Open_LastActivityView_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("LastActivityView.exe");
	}

	private void Open_JumpListsView_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("JumpListsView.exe");
	}

	private void Open_ShellBagsView_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("ShellBagsView.exe");
	}

	private void Open_ServiceExecution_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("Service-Execution.exe");
	}

	private void Open_JournalTrace_Click(object s, RoutedEventArgs e)
	{
		AppsLauncher.OpenFile("JournalTrace.exe");
	}

	private async void StartRegistry_Click(object sender, RoutedEventArgs e)
	{
		StartRegistryBtn.IsEnabled = false;
		BackRegistryBtn.Visibility = Visibility.Collapsed;
		RegistryOverlay.Visibility = Visibility.Visible;
		RegistryProgressPanel.Visibility = Visibility.Visible;
		RegistryStatus.Text = Strings.Get("Status_Loading");
		try
		{
			List<RegistryItem> itemsSource = await NirSoftTables.LoadMuiCacheAsync();
			RegistryGrid.ItemsSource = itemsSource;
			RegistryBlur.Radius = 0.0;
			RegistryOverlay.Visibility = Visibility.Collapsed;
			BackRegistryBtn.Visibility = Visibility.Visible;
			BtnText_StartAnalysis.Text = Strings.Get("Traces_Recheck");
		}
		catch (Exception ex)
		{
			RegistryStatus.Text = Strings.Get("Msg_Error", ex.Message);
			RegistryControlsRestore();
		}
		finally
		{
			RegistryProgressPanel.Visibility = Visibility.Collapsed;
			StartRegistryBtn.IsEnabled = true;
		}
	}

	private void BackRegistry_Click(object sender, RoutedEventArgs e)
	{
		RegistryControlsRestore();
	}

	private void RegistryControlsRestore()
	{
		RegistryGrid.ItemsSource = null;
		RegistryBlur.Radius = 0.0;
		RegistryOverlay.Visibility = Visibility.Visible;
		RegistryProgressPanel.Visibility = Visibility.Collapsed;
		BackRegistryBtn.Visibility = Visibility.Collapsed;
		StartRegistryBtn.Visibility = Visibility.Visible;
		StartRegistryBtn.IsEnabled = true;
		BtnText_StartAnalysis.Text = Strings.Get("Btn_StartAnalysis");
	}

	private void ResultsSearch_Changed(object sender, TextChangedEventArgs e)
	{
		ApplyResultsFilter();
	}

	private void ApplyResultsFilter()
	{
		if (_searchView == null)
		{
			return;
		}
		string t = ResultsSearch?.Text?.Trim().ToLowerInvariant() ?? "";
		if (string.IsNullOrEmpty(t))
		{
			_searchView.Filter = null;
		}
		else
		{
			_searchView.Filter = delegate(object obj)
			{
				if (!(obj is FoundedFile foundedFile))
				{
					return false;
				}
				return Contains(foundedFile.Name, t) || Contains(foundedFile.CheatName, t) || Contains(foundedFile.Type, t) || Contains(foundedFile.Path, t) || Contains(foundedFile.SeverityLabel, t) || Contains(foundedFile.MatchedSignals, t) || Contains(foundedFile.Source, t);
			};
		}
		UpdateSearchCount();
	}

	private static bool Contains(string value, string needle)
	{
		if (!string.IsNullOrEmpty(value))
		{
			return value.ToLowerInvariant().Contains(needle);
		}
		return false;
	}

	private void UpdateSearchCount()
	{
		int num = _searchResults?.Count ?? 0;
		if (_searchView == null)
		{
			SearchCount2.Text = Strings.Get("Search_FoundFmt", num);
			return;
		}
		int num2 = 0;
		foreach (object item in (IEnumerable)_searchView)
		{
			_ = item;
			num2++;
		}
		string value = ResultsSearch?.Text?.Trim() ?? "";
		SearchCount2.Text = ((string.IsNullOrEmpty(value) || num2 == num) ? Strings.Get("Search_FoundFmt", num) : $"Показано: {num2} / {num}");
	}

	private void RenamesSearch_Changed(object sender, TextChangedEventArgs e)
	{
		ApplyRenamesFilter();
	}

	private void RenamesNoise_Changed(object sender, RoutedEventArgs e)
	{
		if (!_renamesLoading && RenamesBox != null && RenamesBox.Visibility == Visibility.Visible)
		{
			LoadRenames_Click(sender, e);
		}
	}

	private void ApplyRenamesFilter()
	{
		if (_renamesView == null)
		{
			return;
		}
		string t = RenamesSearch.Text?.Trim().ToLowerInvariant() ?? "";
		if (string.IsNullOrEmpty(t))
		{
			_renamesView.Filter = null;
			return;
		}
		_renamesView.Filter = delegate(object obj)
		{
			if (!(obj is RenameEvent renameEvent))
			{
				return false;
			}
			return (renameEvent.OldName != null && renameEvent.OldName.ToLowerInvariant().Contains(t)) || (renameEvent.NewName != null && renameEvent.NewName.ToLowerInvariant().Contains(t)) || (renameEvent.CurrentPath != null && renameEvent.CurrentPath.ToLowerInvariant().Contains(t));
		};
	}

	private async void LoadRenames_Click(object sender, RoutedEventArgs e)
	{
		if (_renamesLoading)
		{
			return;
		}
		_renamesLoading = true;
		SoundService.Click();
		BtnRenames.IsEnabled = false;
		RenamesStatus.Text = "Чтение журнала NTFS…";
		try
		{
			bool includeNoise = RenamesNoise.IsChecked == true;
			List<RenameEvent> list = await Task.Run(() => UsnJournal.GetRenames(500, includeNoise));
			AssignExtensionIcons(list);
			_renamesView = CollectionViewSource.GetDefaultView(list);
			ApplyRenamesFilter();
			RenamesGrid.ItemsSource = (IEnumerable)_renamesView;
			RenamesBox.Visibility = ((list.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
			RenamesStatus.Text = ((list.Count > 0) ? $"Найдено переименований: {list.Count}" : "Переименований не найдено (или нужны права администратора).");
		}
		catch (Exception ex)
		{
			RenamesStatus.Text = Strings.Get("Msg_Error", ex.Message);
		}
		finally
		{
			BtnRenames.IsEnabled = true;
			_renamesLoading = false;
		}
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern nint SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool DestroyIcon(nint hIcon);

	private static ImageSource TryGetFileIcon(string path, string fallbackName = null)
	{
		try
		{
			if (!string.IsNullOrEmpty(path) && File.Exists(path))
			{
				using Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
				if (icon != null)
				{
					return FreezeHIcon(icon.Handle, destroy: false);
				}
			}
			string extension = System.IO.Path.GetExtension((!string.IsNullOrEmpty(path)) ? path : fallbackName);
			if (!string.IsNullOrEmpty(extension))
			{
				SHFILEINFO psfi = default(SHFILEINFO);
				SHGetFileInfo("_" + extension, 128u, ref psfi, (uint)Marshal.SizeOf<SHFILEINFO>(), 272u);
				if (psfi.hIcon != IntPtr.Zero)
				{
					return FreezeHIcon(psfi.hIcon, destroy: true);
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static void AssignExtensionIcons(IEnumerable<ActivityItem> items)
	{
		Dictionary<string, ImageSource> dictionary = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
		foreach (ActivityItem item in items ?? Enumerable.Empty<ActivityItem>())
		{
			try
			{
				string key = SafeExtension(item.Path) ?? SafeExtension(item.Name) ?? "";
				if (!dictionary.TryGetValue(key, out var value))
				{
					value = (dictionary[key] = ((dictionary.Count < 256) ? TryGetFileIcon(null, item.Name ?? item.Path) : null));
				}
				item.Icon = value;
			}
			catch
			{
			}
		}
	}

	private static void AssignExtensionIcons(IEnumerable<RenameEvent> items)
	{
		Dictionary<string, ImageSource> dictionary = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
		foreach (RenameEvent item in items ?? Enumerable.Empty<RenameEvent>())
		{
			try
			{
				string key = SafeExtension(item.CurrentPath) ?? SafeExtension(item.NewName) ?? "";
				if (!dictionary.TryGetValue(key, out var value))
				{
					value = (dictionary[key] = ((dictionary.Count < 256) ? TryGetFileIcon(null, item.NewName ?? item.CurrentPath) : null));
				}
				item.Icon = value;
			}
			catch
			{
			}
		}
	}

	private static string SafeExtension(string pathOrName)
	{
		if (string.IsNullOrWhiteSpace(pathOrName))
		{
			return null;
		}
		try
		{
			return System.IO.Path.GetExtension(pathOrName);
		}
		catch
		{
			int num = pathOrName.LastIndexOf('.');
			if (num < 0 || num >= pathOrName.Length - 1)
			{
				return "";
			}
			return pathOrName.Substring(num);
		}
	}

	private static ImageSource FreezeHIcon(nint hIcon, bool destroy)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			BitmapSource bitmapSource = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			bitmapSource.Freeze();
			return bitmapSource;
		}
		finally
		{
			if (destroy)
			{
				DestroyIcon(hIcon);
			}
		}
	}

	private void RenamesGrid_DoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (!(RenamesGrid.SelectedItem is RenameEvent renameEvent) || string.IsNullOrEmpty(renameEvent.CurrentPath))
		{
			return;
		}
		try
		{
			if (File.Exists(renameEvent.CurrentPath))
			{
				Process.Start("explorer.exe", "/select,\"" + renameEvent.CurrentPath + "\"");
				return;
			}
			string directoryName = System.IO.Path.GetDirectoryName(renameEvent.CurrentPath);
			if (!string.IsNullOrEmpty(directoryName) && Directory.Exists(directoryName))
			{
				Process.Start("explorer.exe", "\"" + directoryName + "\"");
			}
		}
		catch
		{
		}
	}

	private void OpenDataUsage_Click(object s, RoutedEventArgs e)
	{
		try
		{
			if (WindowsServices.IsStopped("DusmSvc") && AppDialog.Confirm(this, Strings.Get("DataUsage_Title"), Strings.Get("DataUsage_StartPrompt"), null, Strings.Get("Btn_Yes"), Strings.Get("Btn_No")))
			{
				WindowsServices.Start("DusmSvc");
			}
			Process.Start(new ProcessStartInfo("ms-settings:datausage")
			{
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}

	private void OpenServices_Click(object s, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo("services.msc")
			{
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}

	private void OpenKeyboard_Click(object s, RoutedEventArgs e)
	{
		try
		{
			SoundService.Click();
		}
		catch
		{
		}
		if (TryFocusExistingOsk())
		{
			return;
		}
		KillProcessesByName("osk");
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
		string[] array = new string[4]
		{
			System.IO.Path.Combine(folderPath, "Sysnative", "osk.exe"),
			System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "osk.exe"),
			System.IO.Path.Combine(folderPath, "System32", "osk.exe"),
			System.IO.Path.Combine(folderPath, "SysWOW64", "osk.exe")
		};
		foreach (string text in array)
		{
			try
			{
				if (!File.Exists(text))
				{
					continue;
				}
				Process.Start(new ProcessStartInfo(text)
				{
					UseShellExecute = true,
					WorkingDirectory = (System.IO.Path.GetDirectoryName(text) ?? folderPath)
				});
				return;
			}
			catch
			{
			}
		}
		try
		{
			Process.Start(new ProcessStartInfo("osk")
			{
				UseShellExecute = true
			});
		}
		catch
		{
			try
			{
				AppDialog.Alert(this, "ghost.ggCHECKER", "Не удалось открыть экранную клавиатуру.", "Попробуйте Win+Ctrl+O вручную.");
			}
			catch
			{
			}
		}
	}

	private static bool TryFocusExistingOsk()
	{
		Process[] processesByName = Process.GetProcessesByName("osk");
		foreach (Process process in processesByName)
		{
			try
			{
				process.Refresh();
				nint mainWindowHandle = process.MainWindowHandle;
				if (mainWindowHandle == IntPtr.Zero)
				{
					continue;
				}
				if (IsIconic(mainWindowHandle))
				{
					ShowWindow(mainWindowHandle, 9);
				}
				else
				{
					ShowWindow(mainWindowHandle, 5);
				}
				SetForegroundWindow(mainWindowHandle);
				return true;
			}
			catch
			{
			}
		}
		return false;
	}

	private static void KillProcessesByName(string name)
	{
		Process[] processesByName = Process.GetProcessesByName(name);
		foreach (Process process in processesByName)
		{
			try
			{
				if (!process.HasExited)
				{
					process.Kill();
					process.WaitForExit(2500);
				}
			}
			catch
			{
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

	private async void OpenNvidia_Click(object s, RoutedEventArgs e)
	{
		if (!(await Task.Run(() => TryLaunchNvidia())))
		{
			AppDialog.Alert(this, Strings.Get("Title_Nvidia"), Strings.Get("Msg_NvidiaNotFound"));
		}
	}

	private static bool TryLaunchNvidia()
	{
		RegistryHive[] array = new RegistryHive[2]
		{
			RegistryHive.LocalMachine,
			RegistryHive.CurrentUser
		};
		foreach (RegistryHive hKey in array)
		{
			try
			{
				using RegistryKey registryKey = RegistryKey.OpenBaseKey(hKey, RegistryView.Registry64).OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\App Paths\\nvcplui.exe");
				if (registryKey?.GetValue(null) is string text && File.Exists(text) && Run(text))
				{
					return true;
				}
			}
			catch
			{
			}
		}
		string[] array2 = new string[3] { "C:\\Program Files\\NVIDIA Corporation\\Control Panel Client\\nvcplui.exe", "C:\\Windows\\System32\\nvcplui.exe", "C:\\Windows\\SysWOW64\\nvcplui.exe" };
		foreach (string text2 in array2)
		{
			if (File.Exists(text2) && Run(text2))
			{
				return true;
			}
		}
		string text3 = ResolveNvidiaAumid();
		if (!string.IsNullOrEmpty(text3))
		{
			try
			{
				Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + text3)
				{
					UseShellExecute = true
				});
				return true;
			}
			catch
			{
			}
		}
		try
		{
			string path = "C:\\Program Files\\WindowsApps";
			if (Directory.Exists(path))
			{
				foreach (string item in Directory.EnumerateDirectories(path, "NVIDIACorp.NVIDIAControlPanel_*"))
				{
					string text4 = System.IO.Path.Combine(item, "nvcplui.exe");
					if (File.Exists(text4) && Run(text4))
					{
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return Run("nvcplui.exe");
		static bool Run(string fileName)
		{
			try
			{
				Process.Start(new ProcessStartInfo(fileName)
				{
					UseShellExecute = true
				});
				return true;
			}
			catch
			{
				return false;
			}
		}
	}

	private static string ResolveNvidiaAumid()
	{
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
			string text = System.IO.Path.Combine(folderPath, "Sysnative", "WindowsPowerShell", "v1.0", "powershell.exe");
			using Process process = Process.Start(new ProcessStartInfo(File.Exists(text) ? text : "powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"Get-StartApps | Where-Object { $_.Name -like '*NVIDIA*Control*' -or $_.AppID -like '*NVIDIAControlPanel*' } | Select-Object -First 1 -ExpandProperty AppID\"")
			{
				RedirectStandardOutput = true,
				UseShellExecute = false,
				CreateNoWindow = true
			});
			if (process == null)
			{
				return null;
			}
			string text2 = process.StandardOutput.ReadToEnd();
			if (!process.WaitForExit(6000))
			{
				try
				{
					process.Kill();
				}
				catch
				{
				}
				return null;
			}
			text2 = text2?.Trim();
			return string.IsNullOrWhiteSpace(text2) ? null : text2.Split('\n')[0].Trim();
		}
		catch
		{
			return null;
		}
	}

	private async void DetectMouse_Click(object s, RoutedEventArgs e)
	{
		try
		{
			MouseAppFinder.MouseSoftware mouseSoftware = await Task.Run(() => MouseAppFinder.Find());
			if (mouseSoftware != null && !string.IsNullOrEmpty(mouseSoftware.Path))
			{
				Process.Start(new ProcessStartInfo(mouseSoftware.Path)
				{
					UseShellExecute = true
				});
			}
			else
			{
				AppDialog.Alert(this, Strings.Get("Title_MouseDetect"), Strings.Get("Mouse_NoApp"));
			}
		}
		catch
		{
			AppDialog.Alert(this, Strings.Get("Title_MouseDetect"), Strings.Get("Mouse_Error"), null, DialogKind.Danger);
		}
	}

	private void CheckMacros_Click(object s, RoutedEventArgs e)
	{
		CheckMacrosWindow checkMacrosWindow = new CheckMacrosWindow();
		checkMacrosWindow.Owner = this;
		checkMacrosWindow.ShowDialog();
	}

	private void AutoDetect_Click(object s, RoutedEventArgs e)
	{
		EmulateKeyboardWindow emulateKeyboardWindow = new EmulateKeyboardWindow();
		emulateKeyboardWindow.Owner = this;
		emulateKeyboardWindow.ShowDialog();
	}

}
