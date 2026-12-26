// ghost.ggCHECKER — Сведения о системе Windows.

using Newtonsoft.Json;

namespace GhostChecker.Models;

/// <summary>
/// Сведения о системе Windows.
/// </summary>
public class WindowsInfo
{
	[JsonProperty("screens_count")]
	public int ScreensCount { get; set; }

	[JsonProperty("windows_startup_time")]
	public string WindowsStartupTime { get; set; }

	[JsonProperty("windows_version")]
	public string WindowsVersion { get; set; }

	[JsonProperty("windows_install_date")]
	public string WindowsInstallDate { get; set; }

	[JsonProperty("pc_ram")]
	public string PcRAM { get; set; }

	[JsonProperty("processor")]
	public string Processor { get; set; }

	[JsonProperty("gpu")]
	public string GPU { get; set; }

	[JsonProperty("motherboard")]
	public string Motherboard { get; set; }

	[JsonProperty("detect_vm")]
	public bool DetectVM { get; set; }

	[JsonProperty("vm_name")]
	public string VMName { get; set; }

	[JsonProperty("obs_installed")]
	public bool ObsInstalled { get; set; }

	[JsonProperty("obs_running")]
	public bool ObsRunning { get; set; }

	[JsonProperty("obs_path")]
	public string ObsPath { get; set; }
}
