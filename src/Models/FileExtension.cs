// ghost.ggCHECKER — Расширение файла из базы сигнатур.

using Newtonsoft.Json;

namespace GhostChecker.Models;

/// <summary>
/// Расширение файла из базы сигнатур.
/// </summary>
public class FileExtension
{
	[JsonProperty("extension")]
	public string Extension { get; set; }
}
