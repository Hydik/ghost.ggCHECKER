// ghost.ggCHECKER — Локальный API: чтение branding.json и database.json, профили Steam.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GhostChecker.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GhostChecker.Services;

/// <summary>
/// Локальный API: чтение branding.json и database.json, профили Steam.
/// </summary>
public class ApiClient : IDisposable
{
	public static Task SelectBaseAsync(int timeoutMs = 5000)
	{
		return Task.CompletedTask;
	}

	public async Task<JObject> CallAsync(string function, Dictionary<string, string> extraData = null)
	{
		return (function ?? "").Trim().ToLowerInvariant() switch
		{
			"checkinternet" => JObject.Parse("{\"ok\":true}"), 
			"getsteaminfo" => await BuildSteamInfoAsync(extraData), 
			"startcheck" => JObject.FromObject(await GetProjectInfoAsync()), 
			"searchdatabase" => JObject.FromObject(await GetDatabaseDataAsync()), 
			_ => null, 
		};
	}

	private static async Task<JObject> BuildSteamInfoAsync(Dictionary<string, string> extraData)
	{
		JObject root = new JObject();
		if (extraData == null || !extraData.TryGetValue("steamids", out var value) || string.IsNullOrWhiteSpace(value))
		{
			return root;
		}
		foreach (KeyValuePair<string, SteamProfileJson> item in await SteamCommunityService.GetProfilesAsync(value.Split(new char[3] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)))
		{
			root[item.Key] = JObject.FromObject(item.Value);
		}
		return root;
	}

	public Task<ProjectInfo> GetProjectInfoAsync()
	{
		try
		{
			if (File.Exists(Config.BrandingPath))
			{
				ProjectInfo? obj = JsonConvert.DeserializeObject<ProjectInfo>(File.ReadAllText(Config.BrandingPath)) ?? CreateDefaultBranding();
				NormalizeLocalUrls(obj);
				return Task.FromResult(obj);
			}
		}
		catch
		{
		}
		return Task.FromResult(CreateDefaultBranding());
	}

	public Task<DatabaseData> GetDatabaseDataAsync()
	{
		try
		{
			if (File.Exists(Config.DatabasePath))
			{
				return Task.FromResult(JsonConvert.DeserializeObject<DatabaseData>(File.ReadAllText(Config.DatabasePath)) ?? new DatabaseData());
			}
		}
		catch
		{
		}
		return Task.FromResult(new DatabaseData());
	}

	private static void NormalizeLocalUrls(ProjectInfo info)
	{
		info.MainLogoUrl = ToLocalUrl(info.MainLogoUrl);
		info.WhiteLogoUrl = ToLocalUrl(info.WhiteLogoUrl);
		info.SoftwareIcon = ToLocalUrl(info.SoftwareIcon);
		info.Banner1Url = ToLocalUrl(info.Banner1Url);
		info.Banner2Url = ToLocalUrl(info.Banner2Url);
		info.FlagURL = ToLocalUrl(info.FlagURL);
	}

	private static string ToLocalUrl(string url)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return url;
		}
		if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
		{
			return url;
		}
		string text = Path.Combine(Config.DataDirectory, url.Replace('/', Path.DirectorySeparatorChar).TrimStart('\\', '/'));
		if (File.Exists(text))
		{
			return new Uri(text).AbsoluteUri;
		}
		return url;
	}

	private static ProjectInfo CreateDefaultBranding()
	{
		return new ProjectInfo
		{
			CheckId = "LOCAL-001",
			Name = "ghost.ggCHECKER",
			CheckerName = "ghost.ggCHECKER",
			ProjectName = "ghost.gg",
			LastVersion = "1.0.0",
			BrandColor = "#7E9DFF",
			LogoWidth = 128,
			LogoHeight = 128,
			IsShowBanner1Raw = "0",
			IsShowBanner2Raw = "0",
			IsSoftBanned = "0",
			MainLogoUrl = "",
			WhiteLogoUrl = "",
			SoftwareIcon = ""
		};
	}

	public void Dispose()
	{
	}
}
