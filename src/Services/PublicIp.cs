// ghost.ggCHECKER — Определение внешнего IP-адреса.

using System;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GhostChecker.Services;

/// <summary>
/// Определение внешнего IP-адреса.
/// </summary>
public static class PublicIp
{
	private static readonly string[] Endpoints = new string[4] { "https://api.ipify.org", "https://icanhazip.com", "https://ifconfig.me/ip", "https://checkip.amazonaws.com" };

	private static readonly Regex IPv4 = new Regex("^(?:(?:25[0-5]|2[0-4]\\d|[01]?\\d\\d?)\\.){3}(?:25[0-5]|2[0-4]\\d|[01]?\\d\\d?)$", RegexOptions.Compiled);

	public static async Task<string> ResolveAsync()
	{
		string[] endpoints = Endpoints;
		foreach (string requestUri in endpoints)
		{
			try
			{
				using HttpClient http = new HttpClient
				{
					Timeout = TimeSpan.FromSeconds(4.0)
				};
				http.DefaultRequestHeaders.UserAgent.ParseAdd("GhostChecker/1.0");
				string text = (await http.GetStringAsync(requestUri))?.Trim();
				if (!string.IsNullOrWhiteSpace(text))
				{
					text = text.Split('\n', '\r', ' ')[0].Trim();
					if (IPv4.IsMatch(text))
					{
						return text;
					}
				}
			}
			catch
			{
			}
		}
		return "";
	}
}
