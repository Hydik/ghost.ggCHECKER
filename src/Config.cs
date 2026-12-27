// ghost.ggCHECKER — Константы и пути приложения.

using System;
using System.IO;

namespace GhostChecker;

/// <summary>
/// Константы и пути приложения.
/// </summary>
public static class Config
{
	public const bool UseVendorApi = false;

	public const bool RequireInternet = false;

	public const uint AppId = 730u;

	public const int AppIdInt = 730;

	public const int ProjectId = 1;

	public const string Version = "1.0.0";

	public const string AppName = "ghost.ggCHECKER";

	public const long MaxScanFileSize = 62914560L;

	public static readonly string[] ApiUrls = new string[0];

	public static readonly string[] CertPinsSha256 = new string[0];

	public const string ClientKey = "LOCAL";

	private static string _activeApiUrl = "https://localhost/";

	public static string ApiUrl => _activeApiUrl;

	public static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

	public static string DatabasePath => Path.Combine(DataDirectory, "database.json");

	public static string BrandingPath => Path.Combine(DataDirectory, "branding.json");

	public static void SetActiveApiUrl(string url)
	{
		if (!string.IsNullOrWhiteSpace(url))
		{
			_activeApiUrl = url;
		}
	}
}
