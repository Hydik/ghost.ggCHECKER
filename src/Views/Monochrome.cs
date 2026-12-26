// ghost.ggCHECKER — Приведение фирменной графики к монохромной палитре.

using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GhostChecker.Views;

/// <summary>
/// Преобразование отображаемой графики (логотипа и баннера) в оттенки серого без изменения исходных файлов.
/// </summary>
internal static class Monochrome
{
	internal static ImageSource Image(ImageSource source)
	{
		if (source is not BitmapSource bitmap)
		{
			return source;
		}
		FormatConvertedBitmap input = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0.0);
		int stride = input.PixelWidth * 4;
		byte[] pixels = new byte[stride * input.PixelHeight];
		input.CopyPixels(pixels, stride, 0);
		for (int i = 0; i < pixels.Length; i += 4)
		{
			byte gray = (byte)((29 * pixels[i] + 150 * pixels[i + 1] + 77 * pixels[i + 2]) >> 8);
			pixels[i] = (pixels[i + 1] = (pixels[i + 2] = gray));
		}
		BitmapSource result = BitmapSource.Create(input.PixelWidth, input.PixelHeight, input.DpiX, input.DpiY, PixelFormats.Bgra32, null, pixels, stride);
		result.Freeze();
		return result;
	}
}
