// ghost.ggCHECKER — Конвертер Base64 или URL в изображение для XAML-привязок.

using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace GhostChecker;

/// <summary>
/// Конвертер Base64 или URL в изображение для XAML-привязок.
/// </summary>
public class Base64ToImageConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		if (value is string text && !string.IsNullOrEmpty(text))
		{
			try
			{
				if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
				{
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.UriSource = new Uri(text, UriKind.Absolute);
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.EndInit();
					return bitmapImage;
				}
				byte[] buffer = System.Convert.FromBase64String(text);
				BitmapImage bitmapImage2 = new BitmapImage();
				bitmapImage2.BeginInit();
				bitmapImage2.StreamSource = new MemoryStream(buffer);
				bitmapImage2.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage2.EndInit();
				return bitmapImage2;
			}
			catch
			{
			}
		}
		return null;
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
