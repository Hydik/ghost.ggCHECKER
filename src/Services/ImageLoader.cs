// ghost.ggCHECKER — Загрузка изображений по URL.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace GhostChecker.Services;

/// <summary>
/// Загрузка изображений по URL.
/// </summary>
public static class ImageLoader
{
	private static readonly HttpClient _http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(15.0)
	};

	private static readonly ConcurrentDictionary<string, BitmapImage> _cache = new ConcurrentDictionary<string, BitmapImage>();

	public static async Task<BitmapImage> DownloadAsync(string url, int attempts = 3)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return null;
		}
		if (_cache.TryGetValue(url, out var value))
		{
			return value;
		}
		try
		{
			string localPath = null;
			if (url.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
			{
				localPath = new Uri(url).LocalPath;
			}
			else if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase) && File.Exists(url))
			{
				localPath = url;
			}
			else
			{
				string text = Path.Combine(Config.DataDirectory, url.Replace('/', Path.DirectorySeparatorChar).TrimStart('\\', '/'));
				if (File.Exists(text))
				{
					localPath = text;
				}
			}
			if (!string.IsNullOrEmpty(localPath) && File.Exists(localPath))
			{
				BitmapImage bitmapImage = FromBytes(await Task.Run(() => File.ReadAllBytes(localPath)));
				if (bitmapImage != null)
				{
					_cache[url] = bitmapImage;
					return bitmapImage;
				}
			}
		}
		catch
		{
		}
		string[] candidates = CandidateUrls(url);
		for (int i = 0; i < attempts; i++)
		{
			string[] array = candidates;
			foreach (string text2 in array)
			{
				try
				{
					if (text2.StartsWith("http", StringComparison.OrdinalIgnoreCase))
					{
						byte[] array2 = await _http.GetByteArrayAsync(text2);
						if (array2 == null || array2.Length == 0)
						{
							throw new Exception("empty");
						}
						BitmapImage bitmapImage2 = FromBytes(array2);
						if (bitmapImage2 != null)
						{
							_cache[url] = bitmapImage2;
							return bitmapImage2;
						}
					}
				}
				catch (Exception)
				{
				}
			}
			if (i < attempts - 1)
			{
				await Task.Delay(400 * (i + 1));
			}
		}
		return null;
	}

	private static BitmapImage FromBytes(byte[] array2)
	{
		try
		{
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.StreamSource = new MemoryStream(array2);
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

	private static string[] CandidateUrls(string url)
	{
		try
		{
			Uri uri = new Uri(url);
			if (!uri.Scheme.StartsWith("http", StringComparison.OrdinalIgnoreCase))
			{
				return new string[1] { url };
			}
			List<string> list = new List<string>();
			string[] apiUrls = Config.ApiUrls;
			if (apiUrls != null)
			{
				for (int i = 0; i < apiUrls.Length; i++)
				{
					try
					{
						string host = new Uri(apiUrls[i]).Host;
						if (!list.Contains(host))
						{
							list.Add(host);
						}
					}
					catch
					{
					}
				}
			}
			if (list.Count == 0 || !list.Contains(uri.Host))
			{
				return new string[1] { url };
			}
			List<string> list2 = new List<string>();
			foreach (string item in list)
			{
				UriBuilder uriBuilder = new UriBuilder(uri)
				{
					Host = item,
					Port = -1
				};
				list2.Add(uriBuilder.Uri.ToString());
			}
			return list2.ToArray();
		}
		catch
		{
			return new string[1] { url };
		}
	}
}
