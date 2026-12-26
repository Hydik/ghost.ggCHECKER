// ghost.ggCHECKER — Домен, связанный с читом.

using Newtonsoft.Json;

namespace GhostChecker.Models;

/// <summary>
/// Домен, связанный с читом.
/// </summary>
public class CheatDomain
{
	[JsonProperty("domain")]
	public string Domain { get; set; }

	[JsonProperty("cheat_name")]
	public string CheatName { get; set; }
}
