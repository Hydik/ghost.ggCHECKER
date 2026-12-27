// ghost.ggCHECKER — Событие переименования файла из журнала USN.

using System;
using System.Windows.Media;

namespace GhostChecker.Models;

/// <summary>
/// Событие переименования файла из журнала USN.
/// </summary>
public class RenameEvent
{
	public string OldName { get; set; }

	public string NewName { get; set; }

	public string When { get; set; }

	public string CurrentPath { get; set; }

	public string OnDisk { get; set; }

	public DateTime WhenRaw { get; set; }

	public ImageSource Icon { get; set; }
}
