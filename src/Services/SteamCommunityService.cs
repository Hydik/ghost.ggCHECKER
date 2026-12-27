// ghost.ggCHECKER — Запрос профилей Steam Community.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;
using GhostChecker.Models;

namespace GhostChecker.Services;

/// <summary>
/// Запрос профилей Steam Community.
/// </summary>
public static class SteamCommunityService
{
	private static readonly HttpClient Http;

	private static readonly CultureInfo EnUs;

	static SteamCommunityService()
	{
		Http = new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(4.0)
		};
		EnUs = CultureInfo.GetCultureInfo("en-US");
		Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 GhostChecker/1.0");
		Http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/xml,text/xml,*/*");
	}

	public static async Task<Dictionary<string, SteamProfileJson>> GetProfilesAsync(IEnumerable<string> steamIds)
	{
		Dictionary<string, SteamProfileJson> result = new Dictionary<string, SteamProfileJson>(StringComparer.Ordinal);
		List<Task> list = new List<Task>();
		object gate = new object();
		foreach (string steamId2 in steamIds)
		{
			if (string.IsNullOrWhiteSpace(steamId2))
			{
				continue;
			}
			string steamId = steamId2.Trim();
			list.Add(Task.Run(async delegate
			{
				SteamProfileJson steamProfileJson = await FetchOneAsync(steamId);
				if (steamProfileJson == null)
				{
					return;
				}
				lock (gate)
				{
					result[steamId] = steamProfileJson;
				}
			}));
		}
		await Task.WhenAll(list);
		return result;
	}

	private static async Task<SteamProfileJson> FetchOneAsync(string steamId)
	{
		_ = 1;
		try
		{
			string requestUri = "https://steamcommunity.com/profiles/" + steamId + "/?xml=1";
			string text = await Http.GetStringAsync(requestUri);
			if (string.IsNullOrWhiteSpace(text) || text.IndexOf("<profile", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return null;
			}
			XDocument xDocument = XDocument.Parse(text);
			XElement root = xDocument.Root;
			if (root == null)
			{
				return null;
			}
			string avatarUrl = First(root, "avatarFull") ?? First(root, "avatarMedium") ?? First(root, "avatarIcon");
			string text2 = await DownloadAsBase64Async(avatarUrl);
			string text3 = First(root, "vacBanned");
			bool vacBanned = text3 == "1" || string.Equals(text3, "true", StringComparison.OrdinalIgnoreCase);
			string a = First(root, "privacyState");
			string text4 = First(root, "visibilityState");
			int communityVisibilityState = 1;
			if (string.Equals(a, "public", StringComparison.OrdinalIgnoreCase) || text4 == "3")
			{
				communityVisibilityState = 3;
			}
			long timeCreated = ParseMemberSince(root);
			string personaName = First(root, "steamID") ?? steamId;
			string realName = First(root, "realname") ?? First(root, "realName") ?? "";
			return new SteamProfileJson
			{
				SteamId = (First(root, "steamID64") ?? steamId),
				PersonaName = personaName,
				RealName = realName,
				Avatar = (text2 ?? ""),
				AvatarString = (text2 ?? ""),
				AvatarFull = (avatarUrl ?? ""),
				AvatarMedium = (First(root, "avatarMedium") ?? avatarUrl ?? ""),
				ProfileUrl = "https://steamcommunity.com/profiles/" + steamId,
				VacBanned = vacBanned,
				CommunityVisibilityState = communityVisibilityState,
				TimeCreated = timeCreated,
				Level = null,
				DaysSinceBan = null
			};
		}
		catch
		{
			return null;
		}
	}

	private static long ParseMemberSince(XElement root)
	{
		if (long.TryParse(First(root, "memberSinceUnix") ?? First(root, "timecreated"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result > 0)
		{
			return result;
		}
		string text = First(root, "memberSince");
		if (string.IsNullOrWhiteSpace(text))
		{
			return 0L;
		}
		if (DateTime.TryParse(text, EnUs, DateTimeStyles.AllowWhiteSpaces, out var result2) || DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out result2))
		{
			try
			{
				return new DateTimeOffset(DateTime.SpecifyKind(result2, DateTimeKind.Utc)).ToUnixTimeSeconds();
			}
			catch
			{
				return 0L;
			}
		}
		return 0L;
	}

	private static async Task<string> DownloadAsBase64Async(string imageUrl)
	{
		if (string.IsNullOrWhiteSpace(imageUrl) || !imageUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		try
		{
			byte[] array = await Http.GetByteArrayAsync(imageUrl);
			if (array == null || array.Length == 0)
			{
				return null;
			}
			return Convert.ToBase64String(array);
		}
		catch
		{
			return null;
		}
	}

	private static string First(XElement root, string name)
	{
		XElement xElement = root.Element(name);
		if (xElement == null)
		{
			xElement = root.Elements().FirstOrDefault((XElement e) => string.Equals(e.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
		}
		string text = xElement?.Value?.Trim();
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return null;
	}
}
