// Selected decompiled model excerpts for review. Not a complete project.
using System.Collections.Generic;
using Newtonsoft.Json;
namespace Review.Models {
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

		public System.Windows.Media.Brush RowBar
		{
			get
			{
				string level = Level;
				if (!(level == "red"))
				{
					if (level == "amber")
					{
						return new SolidColorBrush(System.Windows.Media.Color.FromRgb(240, 169, 60));
					}
					return System.Windows.Media.Brushes.Transparent;
				}
				return new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 40, 63));
			}
		}
	}
	public class CheatDomain
	{
		[JsonProperty("domain")]
		public string Domain { get; set; }

		[JsonProperty("cheat_name")]
		public string CheatName { get; set; }
	}
	public class CheatRuleModel
	{
		[JsonProperty("rule")]
		public string Rule { get; set; }

		[JsonProperty("cheat_name")]
		public string CheatName { get; set; }

		[JsonProperty("severity")]
		public string Severity { get; set; }
	}
	public class DatabaseData
	{
		[JsonProperty("files_names")]
		public List<FileName> FilesNames { get; set; } = new List<FileName>();

		[JsonProperty("files_extensions")]
		public List<FileExtension> FilesExtensions { get; set; } = new List<FileExtension>();

		[JsonProperty("files_hash")]
		public List<FileHash> FilesHashes { get; set; } = new List<FileHash>();

		[JsonProperty("files_icons")]
		public List<FileIcon> FilesIcons { get; set; } = new List<FileIcon>();

		[JsonProperty("cheat_rules")]
		public List<CheatRuleModel> CheatRules { get; set; } = new List<CheatRuleModel>();

		[JsonProperty("trusted_signers")]
		public List<string> TrustedSigners { get; set; } = new List<string>();

		[JsonProperty("cheat_domains")]
		public List<CheatDomain> CheatDomains { get; set; } = new List<CheatDomain>();
	}
	public class FileExtension
	{
		[JsonProperty("extension")]
		public string Extension { get; set; }
	}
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
	public class FileIcon
	{
		[JsonProperty("icon")]
		public string Icon { get; set; }
	}
	public class FileName
	{
		[JsonProperty("name")]
		public string Name { get; set; }

		[JsonProperty("severity")]
		public string Severity { get; set; }

		[JsonProperty("match")]
		public string Match { get; set; }
	}
	public class FoundedFile
	{
		public string Name { get; set; }

		public string CheatName { get; set; }

		public string Type { get; set; }

		public string Path { get; set; }

		public string Weight { get; set; }

		public string LastChange { get; set; }

		public string LastAccess { get; set; }

		public string Source { get; set; }

		public ImageSource FileIcon { get; set; }

		public bool IsDetected { get; set; }

		public int Score { get; set; }

		public string Severity { get; set; } = "mint";

		public string MatchedSignals { get; set; } = "";

		public string SeverityLabel
		{
			get
			{
				string severity = Severity;
				if (!(severity == "red"))
				{
					if (severity == "amber")
					{
						return "Средний";
					}
					return "Низкий";
				}
				return "Критический";
			}
		}

		public int SeverityRank
		{
			get
			{
				string severity = Severity;
				if (!(severity == "red"))
				{
					if (severity == "amber")
					{
						return 1;
					}
					return 2;
				}
				return 0;
			}
		}

		public System.Windows.Media.Brush SeverityBrush
		{
			get
			{
				string severity = Severity;
				if (!(severity == "red"))
				{
					if (severity == "amber")
					{
						return new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 190, 107));
					}
					return new SolidColorBrush(System.Windows.Media.Color.FromRgb(95, 224, 180));
				}
				return new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 128, 134));
			}
		}

		public System.Windows.Media.Brush SeverityFill
		{
			get
			{
				string severity = Severity;
				if (!(severity == "red"))
				{
					if (severity == "amber")
					{
						return new SolidColorBrush(System.Windows.Media.Color.FromArgb(36, 240, 169, 60));
					}
					return new SolidColorBrush(System.Windows.Media.Color.FromArgb(31, 52, 211, 153));
				}
				return new SolidColorBrush(System.Windows.Media.Color.FromArgb(38, byte.MaxValue, 40, 63));
			}
		}

		public System.Windows.Media.Brush SeverityBar
		{
			get
			{
				string severity = Severity;
				if (!(severity == "red"))
				{
					if (severity == "amber")
					{
						return new SolidColorBrush(System.Windows.Media.Color.FromRgb(240, 169, 60));
					}
					return new SolidColorBrush(System.Windows.Media.Color.FromArgb(128, 52, 211, 153));
				}
				return new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 40, 63));
			}
		}
	}
	public class FoundedUSB
	{
		private static readonly string[] _fmts = new string[2] { "dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy H:mm:ss" };

		public ImageSource Icon { get; set; }

		public string Device_name { get; set; }

		public string Description { get; set; }

		public string Created_date { get; set; }

		public string DriverLetter { get; set; }

		public string Last_plug_unplug_date { get; set; }

		public string Vendorid { get; set; }

		public string Productid { get; set; }

		public bool IsLastDisconnected { get; set; }

		private DateTime? DisconnectDate
		{
			get
			{
				if (!DateTime.TryParseExact(Last_plug_unplug_date, _fmts, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
				{
					return null;
				}
				return result;
			}
		}

		public bool HasDisconnectDate => DisconnectDate.HasValue;

		public bool IsDisconnectedToday
		{
			get
			{
				DateTime? disconnectDate = DisconnectDate;
				if (disconnectDate.HasValue)
				{
					return disconnectDate.GetValueOrDefault().Date == DateTime.Now.Date;
				}
				return false;
			}
		}

		public System.Windows.Media.Brush RowBar
		{
			get
			{
				if (!IsDisconnectedToday)
				{
					if (!IsLastDisconnected)
					{
						return System.Windows.Media.Brushes.Transparent;
					}
					return new SolidColorBrush(System.Windows.Media.Color.FromRgb(240, 169, 60));
				}
				return new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 40, 63));
			}
		}
	}
	public class MissingRunItem
	{
		public string Name { get; set; }

		public string Path { get; set; }

		public string LastRun { get; set; }

		public string Extra1 { get; set; }

		public string Extra2 { get; set; }

		public string RegKey { get; set; }

		public DateTime LastRunSort { get; set; } = DateTime.MinValue;

		public long Extra1Sort { get; set; }

		public long Extra2Sort { get; set; }
	}
	public class ProcessItem
	{
		public string Name { get; set; }

		public string Pid { get; set; }

		public string Path { get; set; }

		public string Note { get; set; }

		public string Level { get; set; } = "warn";

		public int Rank
		{
			get
			{
				string level = Level;
				if (!(level == "alert"))
				{
					if (level == "warn")
					{
						return 1;
					}
					return 2;
				}
				return 0;
			}
		}

		public string TagText
		{
			get
			{
				string level = Level;
				if (!(level == "alert"))
				{
					if (level == "warn")
					{
						return "ВНИМАНИЕ";
					}
					return "ИНФО";
				}
				return "ЧИТ";
			}
		}

		public System.Windows.Media.Brush RowBar
		{
			get
			{
				string level = Level;
				if (!(level == "alert"))
				{
					if (level == "warn")
					{
						return Rgb(240, 169, 60);
					}
					return Rgb(36, 30, 36);
				}
				return Rgb(byte.MaxValue, 40, 63);
			}
		}

		public System.Windows.Media.Brush TagFill
		{
			get
			{
				string level = Level;
				if (!(level == "alert"))
				{
					if (level == "warn")
					{
						return Argb(36, 240, 169, 60);
					}
					return Rgb(28, 24, 28);
				}
				return Argb(38, byte.MaxValue, 40, 63);
			}
		}

		public System.Windows.Media.Brush TagBrush
		{
			get
			{
				string level = Level;
				if (!(level == "alert"))
				{
					if (level == "warn")
					{
						return Rgb(245, 190, 107);
					}
					return Rgb(154, 142, 150);
				}
				return Rgb(byte.MaxValue, 128, 134);
			}
		}

		private static SolidColorBrush Rgb(byte r, byte g, byte b)
		{
			return new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
		}

		private static SolidColorBrush Argb(byte a, byte r, byte g, byte b)
		{
			return new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
		}
	}
	public class ProjectInfo
	{
		[JsonProperty("checkid")]
		public string CheckId { get; set; } = "";

		[JsonProperty("Name")]
		public string Name { get; set; } = "ghost.ggCHECKER";

		[JsonProperty("CheckerName")]
		public string CheckerName { get; set; } = "ghost.ggCHECKER";

		[JsonProperty("project_name")]
		public string ProjectName { get; set; } = "";

		[JsonProperty("LastVersion")]
		public string LastVersion { get; set; } = "1.1";

		[JsonProperty("LinkToWebsite")]
		public string LinkToWebsite { get; set; } = "";

		[JsonProperty("update_url")]
		public string UpdateUrl { get; set; } = "";

		[JsonProperty("LinkToDiscord")]
		public string LinkToDiscord { get; set; } = "";

		[JsonProperty("LinkToVK")]
		public string LinkToVK { get; set; } = "";

		[JsonProperty("DiscordRTC_ID")]
		public string DiscordRTC_ID { get; set; } = "";

		[JsonProperty("ip")]
		public string IP { get; set; } = "";

		[JsonProperty("country_code")]
		public string CountryCode { get; set; } = "";

		[JsonProperty("flag_url")]
		public string FlagURL { get; set; } = "";

		[JsonProperty("main_logourl")]
		public string MainLogoUrl { get; set; } = "";

		[JsonProperty("white_logourl")]
		public string WhiteLogoUrl { get; set; } = "";

		[JsonProperty("software_icon")]
		public string SoftwareIcon { get; set; } = "";

		[JsonProperty("brand_color")]
		public string BrandColor { get; set; } = "";

		[JsonProperty("logoMargin")]
		public string LogoMargin { get; set; } = "0,0,0,0";

		[JsonProperty("logowidth")]
		public int LogoWidth { get; set; }

		[JsonProperty("logoheight")]
		public int LogoHeight { get; set; }

		[JsonProperty("banner1_url")]
		public string Banner1Url { get; set; } = "";

		[JsonProperty("banner2_url")]
		public string Banner2Url { get; set; } = "";

		[JsonProperty("banner1_linkurl")]
		public string Banner1LinkUrl { get; set; } = "";

		[JsonProperty("banner2_linkurl")]
		public string Banner2LinkUrl { get; set; } = "";

		[JsonProperty("is_show_banner1")]
		public string IsShowBanner1Raw { get; set; } = "0";

		[JsonProperty("is_show_banner2")]
		public string IsShowBanner2Raw { get; set; } = "0";

		[JsonProperty("banner1_texttop")]
		public string Banner1TextTop { get; set; } = "";

		[JsonProperty("banner1_textlink")]
		public string Banner1TextLink { get; set; } = "";

		[JsonProperty("banner2_texttop")]
		public string Banner2TextTop { get; set; } = "";

		[JsonProperty("banner2_textdown")]
		public string Banner2TextDown { get; set; } = "";

		[JsonProperty("banner2_textlink")]
		public string Banner2TextLink { get; set; } = "";

		[JsonIgnore]
		public bool IsShowBanner1
		{
			get
			{
				if (!(IsShowBanner1Raw == "1"))
				{
					return IsShowBanner1Raw == "true";
				}
				return true;
			}
		}

		[JsonIgnore]
		public bool IsShowBanner2
		{
			get
			{
				if (!(IsShowBanner2Raw == "1"))
				{
					return IsShowBanner2Raw == "true";
				}
				return true;
			}
		}

		[JsonProperty("is_soft_banned")]
		public string IsSoftBanned { get; set; } = "0";

		[JsonProperty("ban_reason")]
		public string SoftwareBanReason { get; set; } = "";

		[JsonIgnore]
		public bool IsSoftwareBanned
		{
			get
			{
				if (!(IsSoftBanned == "1"))
				{
					return IsSoftBanned == "true";
				}
				return true;
			}
		}
	}
	public class RegistryItem
	{
		public string Name { get; set; }

		public string Path { get; set; }
	}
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
}
