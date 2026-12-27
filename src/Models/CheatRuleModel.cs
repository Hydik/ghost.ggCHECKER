// ghost.ggCHECKER — Правило из базы сигнатур.

using Newtonsoft.Json;

namespace GhostChecker.Models;

/// <summary>
/// Правило из базы сигнатур.
/// </summary>
public class CheatRuleModel
{
	[JsonProperty("rule")]
	public string Rule { get; set; }

	[JsonProperty("cheat_name")]
	public string CheatName { get; set; }

	[JsonProperty("severity")]
	public string Severity { get; set; }
}
