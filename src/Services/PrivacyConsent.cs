// ghost.ggCHECKER — Согласие на проверку (подтверждается автоматически).

using System.Windows;

namespace GhostChecker.Services;

// Согласие на проверку больше не запрашивается: проверка запускается сразу.
/// <summary>
/// Согласие на проверку (подтверждается автоматически).
/// </summary>
public static class PrivacyConsent
{
	public static bool Granted => true;

	public static bool Ensure(Window owner)
	{
		return true;
	}
}
