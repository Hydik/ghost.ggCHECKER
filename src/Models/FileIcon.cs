// ghost.ggCHECKER — Иконка файла из базы.

using Newtonsoft.Json;

namespace GhostChecker.Models;

/// <summary>
/// Иконка файла из базы.
/// </summary>
public class FileIcon
{
	[JsonProperty("icon")]
	public string Icon { get; set; }
}
