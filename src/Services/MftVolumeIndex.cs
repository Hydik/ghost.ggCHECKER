// ghost.ggCHECKER — Индекс томов и файлов MFT.

using System.Collections.Generic;

namespace GhostChecker.Services;

/// <summary>
/// Индекс томов и файлов MFT.
/// </summary>
public sealed class MftVolumeIndex
{
	public Dictionary<long, string> DirPaths;

	public List<MftFile> Files;
}
