// ghost.ggCHECKER — Окно результатов сканирования памяти CS2.

using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using GhostChecker.Localization;
using GhostChecker.Services;

namespace GhostChecker.Views;

/// <summary>
/// Окно результатов сканирования памяти CS2.
/// </summary>
public partial class Cs2MemoryWindow : Window
{
	private const int WM_NCHITTEST = 132;

	private const double ResizeBorder = 6.0;

	private readonly CheatDatabase _db;

	private bool _busy;

	private Cs2MemoryScanner.Result _last;

	public Cs2MemoryWindow(CheatDatabase db)
	{
		InitializeComponent();
		_db = db;
		HeaderTitle.Text = Strings.Get("MemScan_Title").ToUpperInvariant();
		HeaderSub.Text = Strings.Get("MemScan_Experimental");
		HintText.Text = Strings.Get("MemScan_Hint");
		RescanText.Text = Strings.Get("MemScan_Rescan");
		CloseText.Text = Strings.Get("Btn_Close");
		base.Loaded += async delegate
		{
			await RunScanAsync();
		};
	}

	private async void Rescan_Click(object sender, RoutedEventArgs e)
	{
		await RunScanAsync();
	}

	private void Tab_Checked(object sender, RoutedEventArgs e)
	{
		if (base.IsLoaded)
		{
			ApplyTab();
		}
	}

	private void ApplyTab()
	{
		if (_last == null)
		{
			ItemsGrid.ItemsSource = null;
			return;
		}
		RadioButton tabPatched = TabPatched;
		IEnumerable<Cs2MemoryScanner.Finding> source;
		if (tabPatched != null && tabPatched.IsChecked == true)
		{
			source = _last.PatchedFiles;
		}
		else
		{
			RadioButton tabOverlay = TabOverlay;
			if (tabOverlay != null && tabOverlay.IsChecked == true)
			{
				source = _last.OverlayPatches;
			}
			else
			{
				RadioButton tabFindings = TabFindings;
				source = ((tabFindings == null || tabFindings.IsChecked != true) ? _last.AllRows : _last.Findings);
			}
		}
		ItemsGrid.ItemsSource = source.ToList();
		TabFindings.Content = $"findings ({_last.Findings.Count})";
		TabPatched.Content = $"patched_files ({_last.PatchedFiles.Count})";
		TabOverlay.Content = $"overlay_patches ({_last.OverlayPatchCount})";
		TabAll.Content = $"All ({_last.AllRows.Count()})";
	}

	private async Task RunScanAsync()
	{
		if (_busy)
		{
			return;
		}
		_busy = true;
		BusyOverlay.Visibility = Visibility.Visible;
		BusyText.Text = Strings.Get("MemScan_Scanning");
		RescanBtn.IsEnabled = false;
		StatusText.Text = "";
		SummaryText.Text = Strings.Get("MemScan_Working");
		ItemsGrid.ItemsSource = null;
		try
		{
			Cs2MemoryScanner.Result result = (_last = await Task.Run(() => Cs2MemoryScanner.Scan(_db, delegate(string msg)
			{
				((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)delegate
				{
					StatusText.Text = msg;
				}, Array.Empty<object>());
			})));
			SummaryText.Text = result.Summary;
			if (result.Cs2Running)
			{
				StatusText.Text = Strings.Get("MemScan_StatusRunning", result.Pid, result.Verdict) + $" · modules={result.ModulesChecked} · regions={result.RegionsScanned}";
			}
			else
			{
				StatusText.Text = Strings.Get("MemScan_StatusIdle");
			}
			ApplyTab();
		}
		catch (Exception ex)
		{
			SummaryText.Text = Strings.Get("MemScan_Error", ex.Message);
			StatusText.Text = "";
		}
		finally
		{
			BusyOverlay.Visibility = Visibility.Collapsed;
			RescanBtn.IsEnabled = true;
			_busy = false;
		}
	}

	private void Close_Click(object sender, RoutedEventArgs e)
	{
		Close();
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

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		(PresentationSource.FromVisual(this) as HwndSource)?.AddHook(WndProc);
	}

	private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		if (msg != 132 || base.ResizeMode != ResizeMode.CanResize)
		{
			return IntPtr.Zero;
		}
		long num = ((IntPtr)lParam).ToInt64();
		int num2 = (short)(num & 0xFFFF);
		int num3 = (short)((num >> 16) & 0xFFFF);
		Point val;
		try
		{
			val = PointFromScreen(new Point((double)num2, (double)num3));
		}
		catch
		{
			return IntPtr.Zero;
		}
		bool flag = val.X <= 6.0;
		bool flag2 = val.X >= base.ActualWidth - 6.0;
		bool flag3 = val.Y <= 6.0;
		bool flag4 = val.Y >= base.ActualHeight - 6.0;
		int num4 = ((flag3 && flag) ? 13 : ((flag3 && flag2) ? 14 : ((flag4 && flag) ? 16 : ((flag4 && flag2) ? 17 : (flag ? 10 : (flag2 ? 11 : (flag3 ? 12 : (flag4 ? 15 : 0))))))));
		if (num4 == 0)
		{
			return IntPtr.Zero;
		}
		handled = true;
		return new IntPtr(num4);
	}

}
