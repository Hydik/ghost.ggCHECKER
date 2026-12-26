// ghost.ggCHECKER — Запись локального Steam-аккаунта.

namespace GhostChecker.Models;

/// <summary>
/// Запись локального Steam-аккаунта.
/// </summary>
public class Account
{
	public string SteamId { get; set; }

	public string Timestamp { get; set; }

	public Account()
	{
	}

	public Account(string steamId, string timestamp)
	{
		SteamId = steamId;
		Timestamp = timestamp;
	}
}
