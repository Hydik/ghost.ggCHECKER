// ghost.ggCHECKER — Элемент списка последней активности.

using System;
using System.Windows.Media;

namespace GhostChecker.Models;

/// <summary>
/// Элемент списка последней активности.
/// </summary>
public class ActivityItem
{
	public string Name { get; set; }

	public string Path { get; set; }

	public string Date { get; set; }

	public DateTime DateValue { get; set; }

	public string Extension { get; set; }

	public ImageSource Icon { get; set; }

	public bool IsSuspicious { get; set; }

	public string Level { get; set; } = "";

	public string OnDisk { get; set; } = "";

	public string Source { get; set; } = "";

	public bool IsRemovable { get; set; }

	public string RemovableLabel
	{
		get
		{
			if (!IsRemovable)
			{
				return "";
			}
			return "USB";
		}
	}

	public Brush RowBar
	{
		get
		{
			string level = Level;
			if (!(level == "red"))
			{
				if (level == "amber")
				{
					return new SolidColorBrush(Color.FromRgb(240, 169, 60));
				}
				return Brushes.Transparent;
			}
			return new SolidColorBrush(Color.FromRgb(byte.MaxValue, 40, 63));
		}
	}
}
