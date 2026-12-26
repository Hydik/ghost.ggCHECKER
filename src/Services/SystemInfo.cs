// ghost.ggCHECKER — Сбор сведений о системе.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Windows.Forms;
using GhostChecker.Localization;
using GhostChecker.Models;
using Microsoft.Win32;

namespace GhostChecker.Services;

/// <summary>
/// Сбор сведений о системе.
/// </summary>
public static class SystemInfo
{
	private enum WTS_INFO_CLASS
	{
		WTSSessionInfo = 24
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct WTSINFO
	{
		public int State;

		public int SessionId;

		public int IncomingBytes;

		public int OutgoingBytes;

		public int IncomingFrames;

		public int OutgoingFrames;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 33)]
		public string WinStationName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 18)]
		public string Domain;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 21)]
		public string UserName;

		public long ConnectTime;

		public long DisconnectTime;

		public long LastInputTime;

		public long LogonTime;

		public long CurrentTime;
	}

	private delegate bool MonitorEnumProc(nint hMonitor, nint hdcMonitor, nint lprcMonitor, nint dwData);

	private const int WTS_CURRENT_SESSION = -1;

	private const int SM_CMONITORS = 80;

	public static WindowsInfo Gather()
	{
		WindowsInfo windowsInfo = new WindowsInfo();
		try
		{
			using (ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT Caption,InstallDate,LastBootUpTime FROM Win32_OperatingSystem"))
			{
				foreach (ManagementBaseObject item in managementObjectSearcher.Get())
				{
					windowsInfo.WindowsVersion = item["Caption"]?.ToString() ?? Strings.Get("Word_Unknown");
					if (item["InstallDate"] is string { Length: >=8 } text)
					{
						windowsInfo.WindowsInstallDate = $"{text.Substring(0, 4)}-{text.Substring(4, 2)}-{text.Substring(6, 2)}";
					}
					windowsInfo.WindowsStartupTime = GetCurrentSessionLogonTime() ?? FormatBootTime(item["LastBootUpTime"]?.ToString()) ?? FormatBootTimeFromTickCount();
				}
			}
			if (string.IsNullOrWhiteSpace(windowsInfo.WindowsStartupTime))
			{
				windowsInfo.WindowsStartupTime = GetCurrentSessionLogonTime() ?? FormatBootTimeFromTickCount() ?? "—";
			}
			using (ManagementObjectSearcher managementObjectSearcher2 = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem"))
			{
				foreach (ManagementBaseObject item2 in managementObjectSearcher2.Get())
				{
					if (item2["TotalVisibleMemorySize"] is ulong num)
					{
						windowsInfo.PcRAM = $"{(double)(num / 1024) / 1024.0:F1} GB";
					}
				}
			}
			using (ManagementObjectSearcher managementObjectSearcher3 = new ManagementObjectSearcher("SELECT Name,NumberOfCores FROM Win32_Processor"))
			{
				using ManagementObjectCollection.ManagementObjectEnumerator managementObjectEnumerator2 = managementObjectSearcher3.Get().GetEnumerator();
				if (managementObjectEnumerator2.MoveNext())
				{
					ManagementBaseObject current2 = managementObjectEnumerator2.Current;
					windowsInfo.Processor = current2["Name"]?.ToString()?.Trim() ?? "N/A";
				}
			}
			using (ManagementObjectSearcher managementObjectSearcher4 = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
			{
				List<string> list = new List<string>();
				foreach (ManagementBaseObject item3 in managementObjectSearcher4.Get())
				{
					string text2 = item3["Name"]?.ToString()?.Trim();
					if (!string.IsNullOrEmpty(text2))
					{
						list.Add(text2);
					}
				}
				string[] virtualMarks = new string[18]
				{
					"parsec", "virtual", "spacedesk", "displaylink", "idd", "sunshine", "microsoft basic", "microsoft remote", "rdp", "meta",
					"usb display", "citrix", "vmware", "virtualbox", "hyper-v", "mirror", "duetdisplay", "amyuni"
				};
				string[] realVendors = new string[8] { "nvidia", "geforce", "rtx", "gtx", "radeon", "amd", "intel", "arc" };
				string text3 = list.FirstOrDefault((string n) => realVendors.Any((string v) => n.ToLowerInvariant().Contains(v))) ?? list.FirstOrDefault((string n) => !IsVirtual(n)) ?? list.FirstOrDefault();
				windowsInfo.GPU = (string.IsNullOrEmpty(text3) ? "N/A" : text3);
				bool IsVirtual(string n)
				{
					return virtualMarks.Any((string m) => n.ToLowerInvariant().Contains(m));
				}
			}
			using (ManagementObjectSearcher managementObjectSearcher5 = new ManagementObjectSearcher("SELECT Manufacturer,Product FROM Win32_BaseBoard"))
			{
				using ManagementObjectCollection.ManagementObjectEnumerator managementObjectEnumerator3 = managementObjectSearcher5.Get().GetEnumerator();
				if (managementObjectEnumerator3.MoveNext())
				{
					ManagementBaseObject current3 = managementObjectEnumerator3.Current;
					string text4 = current3["Manufacturer"]?.ToString() ?? "";
					string text5 = current3["Product"]?.ToString() ?? "";
					windowsInfo.Motherboard = (text4 + " " + text5).Trim();
				}
			}
			try
			{
				windowsInfo.ScreensCount = CountDisplays();
			}
			catch
			{
				windowsInfo.ScreensCount = 1;
			}
			windowsInfo.DetectVM = DetectVirtualMachine(out var name);
			windowsInfo.VMName = name;
			DetectObs(out var installed, out var running, out var path);
			windowsInfo.ObsInstalled = installed;
			windowsInfo.ObsRunning = running;
			windowsInfo.ObsPath = path;
		}
		catch
		{
		}
		return windowsInfo;
	}

	private static void DetectObs(out bool installed, out bool running, out string path)
	{
		installed = false;
		running = false;
		path = "";
		try
		{
			string[] array = new string[3] { "obs64", "obs32", "obs" };
			for (int i = 0; i < array.Length; i++)
			{
				Process[] processesByName = Process.GetProcessesByName(array[i]);
				try
				{
					if (processesByName.Length == 0)
					{
						continue;
					}
					running = true;
					installed = true;
					Process[] array2 = processesByName;
					foreach (Process process in array2)
					{
						try
						{
							string text = process.MainModule?.FileName;
							if (!string.IsNullOrWhiteSpace(text))
							{
								path = text;
								break;
							}
						}
						catch
						{
						}
					}
					break;
				}
				finally
				{
					Process[] array2 = processesByName;
					for (int j = 0; j < array2.Length; j++)
					{
						array2[j].Dispose();
					}
				}
			}
		}
		catch
		{
		}
		if (string.IsNullOrWhiteSpace(path))
		{
			path = FindObsInstallPath();
		}
		if (!string.IsNullOrWhiteSpace(path))
		{
			installed = true;
		}
	}

	private static string FindObsInstallPath()
	{
		string[] array = new string[4]
		{
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "obs-studio", "bin", "64bit", "obs64.exe"),
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "obs-studio", "bin", "64bit", "obs64.exe"),
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "obs-studio", "bin", "32bit", "obs32.exe"),
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "obs-studio", "bin", "32bit", "obs32.exe")
		};
		foreach (string text in array)
		{
			try
			{
				if (File.Exists(text))
				{
					return text;
				}
			}
			catch
			{
			}
		}
		array = new string[2] { "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall", "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Uninstall" };
		foreach (string name in array)
		{
			try
			{
				using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(name);
				if (registryKey == null)
				{
					continue;
				}
				string[] subKeyNames = registryKey.GetSubKeyNames();
				foreach (string name2 in subKeyNames)
				{
					try
					{
						using RegistryKey registryKey2 = registryKey.OpenSubKey(name2);
						string text2 = registryKey2?.GetValue("DisplayName")?.ToString() ?? "";
						if (text2.IndexOf("OBS Studio", StringComparison.OrdinalIgnoreCase) < 0 && text2.IndexOf("Open Broadcaster", StringComparison.OrdinalIgnoreCase) < 0)
						{
							continue;
						}
						string text3 = registryKey2.GetValue("InstallLocation")?.ToString()?.Trim().Trim('"') ?? "";
						if (string.IsNullOrWhiteSpace(text3))
						{
							string text4 = registryKey2.GetValue("DisplayIcon")?.ToString()?.Trim().Trim('"') ?? "";
							if (!string.IsNullOrWhiteSpace(text4) && File.Exists(text4))
							{
								return text4;
							}
							continue;
						}
						string[] array2 = new string[4]
						{
							Path.Combine(text3, "bin", "64bit", "obs64.exe"),
							Path.Combine(text3, "bin", "32bit", "obs32.exe"),
							Path.Combine(text3, "obs64.exe"),
							Path.Combine(text3, "obs.exe")
						};
						foreach (string text5 in array2)
						{
							if (File.Exists(text5))
							{
								return text5;
							}
						}
						return text3;
					}
					catch
					{
					}
				}
			}
			catch
			{
			}
		}
		return "";
	}

	private static string FormatBootTime(string wmiDate)
	{
		if (string.IsNullOrWhiteSpace(wmiDate))
		{
			return null;
		}
		try
		{
			return ManagementDateTimeConverter.ToDateTime(wmiDate).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
		}
		catch
		{
			return null;
		}
	}

	private static string FormatBootTimeFromTickCount()
	{
		try
		{
			return (DateTime.Now - TimeSpan.FromMilliseconds(Environment.TickCount64)).ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
		}
		catch
		{
			return null;
		}
	}

	private static string GetCurrentSessionLogonTime()
	{
		try
		{
			if (WTSQuerySessionInformation(IntPtr.Zero, -1, WTS_INFO_CLASS.WTSSessionInfo, out var ppBuffer, out var pBytesReturned) && ppBuffer != IntPtr.Zero && pBytesReturned >= Marshal.SizeOf<WTSINFO>())
			{
				try
				{
					WTSINFO wTSINFO = Marshal.PtrToStructure<WTSINFO>(ppBuffer);
					if (wTSINFO.LogonTime > 0)
					{
						DateTime dateTime = DateTime.FromFileTime(wTSINFO.LogonTime);
						if (dateTime <= DateTime.Now.AddMinutes(5.0) && dateTime > DateTime.Now.AddDays(-60.0))
						{
							return dateTime.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
						}
					}
				}
				finally
				{
					WTSFreeMemory(ppBuffer);
				}
			}
		}
		catch
		{
		}
		try
		{
			string userName = Environment.UserName;
			DateTime? dateTime2 = null;
			Dictionary<string, DateTime> dictionary = new Dictionary<string, DateTime>(StringComparer.Ordinal);
			using (ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT LogonId,StartTime FROM Win32_LogonSession WHERE LogonType=2 OR LogonType=10 OR LogonType=11"))
			{
				foreach (ManagementBaseObject item in managementObjectSearcher.Get())
				{
					string text = item["LogonId"]?.ToString();
					string text2 = item["StartTime"]?.ToString();
					if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(text2))
					{
						dictionary[text] = ManagementDateTimeConverter.ToDateTime(text2).ToLocalTime();
					}
				}
			}
			using (ManagementObjectSearcher managementObjectSearcher2 = new ManagementObjectSearcher("SELECT Antecedent,Dependent FROM Win32_LoggedOnUser"))
			{
				foreach (ManagementBaseObject item2 in managementObjectSearcher2.Get())
				{
					string text3 = item2["Antecedent"]?.ToString() ?? "";
					string text4 = item2["Dependent"]?.ToString() ?? "";
					if (text3.IndexOf("Name=\"" + userName + "\"", StringComparison.OrdinalIgnoreCase) < 0)
					{
						continue;
					}
					int num = text4.IndexOf("LogonId=\"", StringComparison.OrdinalIgnoreCase);
					if (num < 0)
					{
						continue;
					}
					int num2 = num + "LogonId=\"".Length;
					int num3 = text4.IndexOf('"', num2);
					if (num3 <= num2)
					{
						continue;
					}
					string key = text4.Substring(num2, num3 - num2);
					if (!dictionary.TryGetValue(key, out var value) || value > DateTime.Now.AddMinutes(5.0) || value < DateTime.Now.AddDays(-60.0))
					{
						continue;
					}
					if (dateTime2.HasValue)
					{
						DateTime value2 = value;
						DateTime? dateTime3 = dateTime2;
						if (!(value2 > dateTime3))
						{
							continue;
						}
					}
					dateTime2 = value;
				}
			}
			if (dateTime2.HasValue)
			{
				return dateTime2.Value.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
			}
		}
		catch
		{
		}
		return null;
	}

	[DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool WTSQuerySessionInformation(nint hServer, int sessionId, WTS_INFO_CLASS wtsInfoClass, out nint ppBuffer, out int pBytesReturned);

	[DllImport("wtsapi32.dll")]
	private static extern void WTSFreeMemory(nint pMemory);

	private static int CountDisplays()
	{
		int val = 0;
		try
		{
			Screen[] allScreens = Screen.AllScreens;
			val = ((allScreens != null) ? allScreens.Length : 0);
		}
		catch
		{
		}
		int val2 = 0;
		try
		{
			val2 = GetSystemMetrics(80);
		}
		catch
		{
		}
		int enumerated = 0;
		try
		{
			EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate
			{
				enumerated++;
				return true;
			}, IntPtr.Zero);
		}
		catch
		{
		}
		int num = Math.Max(val, Math.Max(val2, enumerated));
		if (num <= 0)
		{
			return 1;
		}
		return num;
	}

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int nIndex);

	[DllImport("user32.dll")]
	private static extern bool EnumDisplayMonitors(nint hdc, nint lprcClip, MonitorEnumProc lpfnEnum, nint dwData);

	private static bool DetectVirtualMachine(out string name)
	{
		name = "";
		try
		{
			using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT Manufacturer,Model FROM Win32_ComputerSystem");
			foreach (ManagementBaseObject item in managementObjectSearcher.Get())
			{
				string text = (item["Manufacturer"]?.ToString() ?? "").ToLowerInvariant();
				string text2 = (item["Model"]?.ToString() ?? "").ToLowerInvariant();
				if (text.Contains("vmware") || text.Contains("virtualbox") || (text.Contains("microsoft") && text.Contains("virtual")) || text.Contains("xen"))
				{
					name = text;
					return true;
				}
				if (text2.Contains("virtual") || text2.Contains("vmware") || text2.Contains("virtualbox"))
				{
					name = text2;
					return true;
				}
			}
		}
		catch
		{
		}
		if (DetectHypervisorVendor(out var vendor))
		{
			name = vendor;
			return true;
		}
		return false;
	}

	private static bool DetectHypervisorVendor(out string vendor)
	{
		vendor = "";
		try
		{
			if (!X86Base.IsSupported)
			{
				return false;
			}
			if ((X86Base.CpuId(1, 0).Ecx & int.MinValue) == 0)
			{
				return false;
			}
			(int Eax, int Ebx, int Ecx, int Edx) tuple = X86Base.CpuId(1073741824, 0);
			StringBuilder sb = new StringBuilder();
			Append(tuple.Ebx);
			Append(tuple.Ecx);
			Append(tuple.Edx);
			string text = sb.ToString().Trim('\0', ' ').ToLowerInvariant();
			if (text.Contains("vmware"))
			{
				vendor = "VMware";
				return true;
			}
			if (text.Contains("vbox"))
			{
				vendor = "VirtualBox";
				return true;
			}
			if (text.Contains("kvm"))
			{
				vendor = "KVM";
				return true;
			}
			if (text.Contains("xen"))
			{
				vendor = "Xen";
				return true;
			}
			if (text.Contains("prl") || text.Contains("parallels"))
			{
				vendor = "Parallels";
				return true;
			}
			if (text.Contains("qemu") || text.Contains("tcg"))
			{
				vendor = "QEMU";
				return true;
			}
			void Append(int v)
			{
				for (int i = 0; i < 4; i++)
				{
					sb.Append((char)((v >> i * 8) & 0xFF));
				}
			}
		}
		catch
		{
		}
		return false;
	}
}
