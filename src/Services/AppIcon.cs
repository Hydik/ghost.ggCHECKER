// ghost.ggCHECKER — Загрузка иконки и баннера приложения.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;

namespace GhostChecker.Services;

/// <summary>
/// Загрузка иконки и баннера приложения.
/// </summary>
public static class AppIcon
{
	public static BitmapSource LoadBitmap()
	{
		foreach (string path in CandidatePaths("app.ico"))
		{
			if (File.Exists(path) && TryLoadIcon(new Uri(path)) is { } icon)
			{
				return icon;
			}
		}
		return TryLoadIcon(new Uri("pack://application:,,,/app.ico"));
	}

	private static BitmapFrame TryLoadIcon(Uri uri)
	{
		try
		{
			// WIC can sort ICO frames smallest first. Keep the decoder for Window.Icon
			// and supply the full-resolution frame to the header and splash images.
			var decoder = new IconBitmapDecoder(uri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
			return decoder.Frames.MaxBy(frame => frame.PixelWidth);
		}
		catch
		{
			return null;
		}
	}

	public static BitmapImage LoadBanner()
	{
		foreach (string item in CandidatePaths("banner.png", Path.Combine("assets", "banner.png")))
		{
			BitmapImage bitmapImage = TryLoadFile(item);
			if (bitmapImage != null)
			{
				return bitmapImage;
			}
		}
		try
		{
			Uri uriSource = new Uri("pack://application:,,,/assets/banner.png", UriKind.Absolute);
			BitmapImage bitmapImage2 = new BitmapImage();
			bitmapImage2.BeginInit();
			bitmapImage2.UriSource = uriSource;
			bitmapImage2.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage2.EndInit();
			bitmapImage2.Freeze();
			return bitmapImage2;
		}
		catch
		{
			return null;
		}
	}

	private static IEnumerable<string> CandidatePaths(params string[] relativeNames)
	{
		string data = Config.DataDirectory;
		string root = AppContext.BaseDirectory;
		string[] array = relativeNames;
		foreach (string path in array)
		{
			yield return Path.Combine(data, Path.GetFileName(path));
		}
		array = relativeNames;
		foreach (string path2 in array)
		{
			yield return Path.Combine(root, path2);
		}
	}

	private static BitmapImage TryLoadFile(string path)
	{
		try
		{
			if (!File.Exists(path))
			{
				return null;
			}
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.UriSource = new Uri(path, UriKind.Absolute);
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			return bitmapImage;
		}
		catch
		{
			return null;
		}
	}

	public static void ApplyToWindow(Window window)
	{
		if (window != null)
		{
			BitmapSource bitmapImage = LoadBitmap();
			if (bitmapImage != null)
			{
				window.Icon = bitmapImage;
			}
		}
	}
}
