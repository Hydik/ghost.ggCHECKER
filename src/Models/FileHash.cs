// ghost.ggCHECKER — Хеш файла из базы сигнатур.

using Newtonsoft.Json;

namespace GhostChecker.Models;

/// <summary>
/// Хеш файла из базы сигнатур.
/// </summary>
public class FileHash
{
	[JsonProperty("File_Sha256")]
	public string FileSha256 { get; set; }

	[JsonProperty("File_SignatureName")]
	public string FileSignatureName { get; set; }

	[JsonProperty("CheatName")]
	public string CheatName { get; set; }

	[JsonProperty("severity")]
	public string Severity { get; set; }

	[JsonProperty("File_Size")]
	public long? FileSize { get; set; }
}
