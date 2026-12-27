// ghost.ggCHECKER — Имя файла из базы сигнатур.

using Newtonsoft.Json;

namespace GhostChecker.Models;

/// <summary>
/// Имя файла из базы сигнатур.
/// </summary>
public class FileName
{
	[JsonProperty("name")]
	public string Name { get; set; }

	[JsonProperty("severity")]
	public string Severity { get; set; }

	[JsonProperty("match")]
	public string Match { get; set; }
}
