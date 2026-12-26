// ghost.ggCHECKER — Конвертер строки цвета в Color.

using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace GhostChecker;

/// <summary>
/// Конвертер строки цвета в Color.
/// </summary>
public class StringToColorConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		if (value is string text && text.StartsWith("#"))
		{
			try
			{
				var source = (Color)ColorConverter.ConvertFromString(text);
                byte tone = Math.Max(source.R, Math.Max(source.G, source.B));
                var gray = Color.FromArgb(source.A, tone, tone, tone);
                return gray;
			}
			catch
			{
			}
		}
		return Colors.White;
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
