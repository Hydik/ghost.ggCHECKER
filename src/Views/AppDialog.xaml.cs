// ghost.ggCHECKER — Универсальное диалоговое окно.

using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GhostChecker.Views;

/// <summary>
/// Универсальное диалоговое окно.
/// </summary>
public partial class AppDialog : Window
{

	public AppDialog()
	{
		InitializeComponent();
	}

	private static string IconGeometry(DialogKind kind)
	{
		return kind switch
		{
			DialogKind.Success => "M22,11.08 V12 A10,10 0 1 1 12,2 M22,4 L12,14.01 L9,11.01", 
			DialogKind.Warning => "M10.29,3.86 L1.82,18 A2,2 0 0 0 3.54,21 H20.46 A2,2 0 0 0 22.18,18 L13.71,3.86 A2,2 0 0 0 10.29,3.86 Z M12,9 V13 M12,17 H12.01", 
			DialogKind.Danger => "M10.29,3.86 L1.82,18 A2,2 0 0 0 3.54,21 H20.46 A2,2 0 0 0 22.18,18 L13.71,3.86 A2,2 0 0 0 10.29,3.86 Z M12,9 V13 M12,17 H12.01", 
			DialogKind.Info => "M12,22 A10,10 0 1 0 12,2 A10,10 0 1 0 12,22 M12,16 V12 M12,8 H12.01", 
			_ => "M12,22 A10,10 0 1 0 12,2 A10,10 0 1 0 12,22 M12,16 V12 M12,8 H12.01", 
		};
	}

	private static (Color stroke, Color fill, Color border) IconColors(DialogKind kind)
	{
		return kind switch
		{
			DialogKind.Success => (stroke: Color.FromRgb(154, 154, 154), fill: Color.FromArgb(36, 154, 154, 154), border: Color.FromArgb(102, 154, 154, 154)), 
			DialogKind.Warning => (stroke: Color.FromRgb(220, 220, 220), fill: Color.FromArgb(36, 220, 220, 220), border: Color.FromArgb(102, 220, 220, 220)), 
			DialogKind.Info => (stroke: Color.FromRgb(195, 195, 195), fill: Color.FromArgb(36, 195, 195, 195), border: Color.FromArgb(102, 195, 195, 195)), 
			_ => (stroke: Color.FromRgb(255, 255, 255), fill: Color.FromArgb(36, 255, 255, 255), border: Color.FromArgb(102, 255, 255, 255)), 
		};
	}

	private void Configure(string title, string heading, string message, string yesText, string noText, DialogKind kind, bool dangerPrimary)
	{
		HeaderTitle.Text = title ?? "";
		Heading.Text = heading ?? "";
		if (!string.IsNullOrEmpty(message))
		{
			Message.Text = message;
			Message.Visibility = Visibility.Visible;
		}
		var (color, color2, color3) = IconColors(kind);
		IconPath.Data = Geometry.Parse(IconGeometry(kind));
		IconPath.Stroke = new SolidColorBrush(color);
		IconBorder.Background = new SolidColorBrush(color2);
		IconBorder.BorderBrush = new SolidColorBrush(color3);
		YesText.Text = yesText ?? "OK";
		if (dangerPrimary && FindResource("DangerBtn") is Style style)
		{
			YesBtn.Style = style;
		}
		if (noText == null)
		{
			NoBtn.Visibility = Visibility.Collapsed;
		}
		else
		{
			NoText.Text = noText;
		}
	}

	private void Yes_Click(object sender, RoutedEventArgs e)
	{
		base.DialogResult = true;
		Close();
	}

	private void No_Click(object sender, RoutedEventArgs e)
	{
		base.DialogResult = false;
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

	public static bool Confirm(Window owner, string title, string heading, string message = null, string yesText = "Да", string noText = "Нет", DialogKind kind = DialogKind.Warning, bool dangerPrimary = false)
	{
		AppDialog appDialog = new AppDialog
		{
			Owner = ResolveOwner(owner)
		};
		if (appDialog.Owner == null)
		{
			appDialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		}
		appDialog.Configure(title, heading, message, yesText, noText, kind, dangerPrimary);
		return appDialog.ShowDialog() == true;
	}

	public static void Alert(Window owner, string title, string heading, string message = null, DialogKind kind = DialogKind.Info, string okText = "OK")
	{
		AppDialog appDialog = new AppDialog
		{
			Owner = ResolveOwner(owner)
		};
		if (appDialog.Owner == null)
		{
			appDialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		}
		appDialog.Configure(title, heading, message, okText, null, kind, dangerPrimary: false);
		appDialog.ShowDialog();
	}

	private static Window ResolveOwner(Window owner)
	{
		if (owner != null && owner.IsLoaded)
		{
			return owner;
		}
		WindowCollection windowCollection = Application.Current?.Windows;
		if (windowCollection != null)
		{
			foreach (Window item in windowCollection)
			{
				if (item.IsActive)
				{
					return item;
				}
			}
		}
		Window window2 = Application.Current?.MainWindow;
		if (window2 == null || !window2.IsLoaded)
		{
			return null;
		}
		return window2;
	}

}
