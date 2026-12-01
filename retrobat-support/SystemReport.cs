using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using EmulatorLauncher.Common;
using EmulatorLauncher.Common.Joysticks;
using Microsoft.Win32;

namespace retrobat_support
{
    // Text reports added at the root of the zip
    static class SystemReport
    {
        public static string GetSystemInformation(string retrobatPath, string romsPath, string savesPath)
        {
            var sb = new StringBuilder();

            sb.AppendLine("[RetroBat]");
            sb.AppendLine("Version : " + ReadFirstLine(Path.Combine(retrobatPath, "system", "version.info")));
            sb.AppendLine("Report  : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            sb.AppendLine("Path    : " + retrobatPath);
            sb.AppendLine("Roms    : " + romsPath);
            sb.AppendLine("Saves   : " + savesPath);

            sb.AppendLine();
            sb.AppendLine("[Windows]");
            AppendWmi(sb, "Win32_OperatingSystem", "Caption", "Version", "OSArchitecture");
            sb.AppendLine("UI language : " + CultureInfo.CurrentUICulture.Name);
            sb.AppendLine(".NET 4      : " + ReadRegistry(RegistryView.Registry64, @"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Version"));

            sb.AppendLine();
            sb.AppendLine("[Hardware]");
            AppendWmi(sb, "Win32_Processor", "Name", "NumberOfLogicalProcessors");
            AppendMemory(sb);

            sb.AppendLine();
            sb.AppendLine("[Video]");
            AppendWmi(sb, "Win32_VideoController", "Name", "DriverVersion", "DriverDate", "CurrentHorizontalResolution", "CurrentVerticalResolution", "CurrentRefreshRate");

            sb.AppendLine();
            sb.AppendLine("[Runtimes]");
            AppendRuntimes(sb);

            sb.AppendLine();
            sb.AppendLine("[Disks]");
            foreach (var path in new[] { retrobatPath, romsPath, savesPath }.Where(p => !string.IsNullOrEmpty(p)))
                AppendDisk(sb, path);

            return sb.ToString();
        }

        // DirectInput view (VID/PID, XInput or not). SDL GUIDs and indexes are in es_log.txt and emulatorLauncher.log
        public static string GetControllers()
        {
            var sb = new StringBuilder();

            try
            {
                var controllers = DirectInputInfo.Controllers;
                if (controllers == null || controllers.Length == 0)
                    sb.AppendLine("No controller found");
                else
                {
                    foreach (var c in controllers)
                    {
                        sb.AppendLine(c.Name);
                        sb.AppendLine("  VID/PID : " + c.VendorId.ToString("X4") + "/" + c.ProductId.ToString("X4") + (c.IsXInput ? "  (XInput)" : ""));
                        sb.AppendLine("  Path    : " + c.DevicePath);
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("Error : " + ex.Message);
            }

            return sb.ToString();
        }

        // Rom folders containing something (files or game folders), with their number of entries
        public static Dictionary<string, int> GetRomFolders(string romsPath)
        {
            var ret = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(romsPath) || !Directory.Exists(romsPath))
                return ret;

            string[] ignored = { "images", "videos", "manuals", "media", "downloaded_images", "downloaded_videos" };

            foreach (var dir in Directory.GetDirectories(romsPath))
            {
                try
                {
                    int files = Directory.GetFiles(dir).Count(f => !Path.GetFileName(f).Equals("gamelist.xml", StringComparison.OrdinalIgnoreCase));
                    int folders = Directory.GetDirectories(dir).Count(d => !ignored.Contains(Path.GetFileName(d).ToLowerInvariant()));

                    if (files + folders > 0)
                        ret[Path.GetFileName(dir)] = files + folders;
                }
                catch { }
            }

            return ret;
        }

        public static string FormatRomFolders(Dictionary<string, int> romFolders)
        {
            if (romFolders.Count == 0)
                return "No game found";

            var sb = new StringBuilder();
            foreach (var folder in romFolders.OrderBy(f => f.Key))
                sb.AppendLine(folder.Key.PadRight(24) + folder.Value);

            return sb.ToString();
        }

        // batocera-systems.exe output : missing / invalid files of the systems with games first
        public static string GetMissingBios(string tool, IEnumerable<string> systemsWithGames)
        {
            if (!File.Exists(tool))
                return "batocera-systems.exe not found";

            string output;
            try
            {
                var psi = new ProcessStartInfo(tool)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(tool)
                };

                using (var process = Process.Start(psi))
                {
                    output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(60000);
                }
            }
            catch (Exception ex)
            {
                return "Error : " + ex.Message;
            }

            // Sections : "> system" then "MISSING|INVALID|OPTIONAL <md5> <file>" lines
            var sections = new List<KeyValuePair<string, List<string>>>();
            int optional = 0;

            foreach (var line in output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("> "))
                    sections.Add(new KeyValuePair<string, List<string>>(line.Substring(2).Trim(), new List<string>()));
                else if (sections.Count > 0 && (line.StartsWith("MISSING") || line.StartsWith("INVALID")))
                    sections[sections.Count - 1].Value.Add(line);
                else if (line.StartsWith("OPTIONAL"))
                    optional++;
            }

            var games = new HashSet<string>(systemsWithGames, StringComparer.OrdinalIgnoreCase);
            var withGames = sections.Where(s => s.Value.Count > 0 && games.Contains(s.Key)).ToList();
            var others = sections.Where(s => s.Value.Count > 0 && !games.Contains(s.Key)).Select(s => s.Key).ToArray();

            var sb = new StringBuilder();
            sb.AppendLine("[Systems with games]");
            if (withGames.Count == 0)
                sb.AppendLine("No missing or invalid bios");

            foreach (var section in withGames)
            {
                sb.AppendLine("> " + section.Key);
                foreach (var line in section.Value)
                    sb.AppendLine(line);
            }

            sb.AppendLine();
            sb.AppendLine("[Other systems with missing or invalid bios]");
            sb.AppendLine(others.Length == 0 ? "None" : string.Join(", ", others));
            sb.AppendLine();
            sb.AppendLine("Optional files not found (not required) : " + optional);
            return sb.ToString();
        }

        static void AppendWmi(StringBuilder sb, string wmiClass, params string[] properties)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT " + string.Join(",", properties) + " FROM " + wmiClass))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        foreach (var property in properties)
                        {
                            object value = obj[property];
                            if (value != null)
                                sb.AppendLine(property + " : " + FormatWmiValue(value));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine(wmiClass + " : " + ex.Message);
            }
        }

        // WMI dates look like "20261107000000.000000-000"
        static string FormatWmiValue(object value)
        {
            string text = value.ToString();
            if (text.Length == 25 && text[14] == '.')
            {
                try { return ManagementDateTimeConverter.ToDateTime(text).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
                catch { }
            }

            return text;
        }

        static void AppendMemory(StringBuilder sb)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                        sb.AppendLine("Memory : " + (Convert.ToUInt64(obj["TotalPhysicalMemory"]) / (1024.0 * 1024 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " GB");
                }
            }
            catch { }
        }

        static void AppendRuntimes(StringBuilder sb)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string system64 = Path.Combine(windows, Environment.Is64BitProcess ? "System32" : "Sysnative");
            string system32 = Path.Combine(windows, Environment.Is64BitOperatingSystem ? "SysWOW64" : "System32");

            sb.AppendLine("Vulkan loader     : " + (File.Exists(Path.Combine(system64, "vulkan-1.dll")) ? "yes" : "no"));

            var drivers = ListRegistryValues(RegistryView.Registry64, @"SOFTWARE\Khronos\Vulkan\Drivers");
            if (drivers.Length > 0)
                sb.AppendLine("Vulkan drivers    : " + string.Join(", ", drivers.Select(d => Path.GetFileName(d)).ToArray()));

            sb.AppendLine("VC++ 2015-2022 x64: " + ReadRegistry(RegistryView.Registry64, @"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64", "Version"));
            sb.AppendLine("VC++ 2015-2022 x86: " + ReadRegistry(RegistryView.Registry32, @"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x86", "Version"));
            sb.AppendLine("DirectX 9 (x64)   : " + (File.Exists(Path.Combine(system64, "d3dx9_43.dll")) ? "yes" : "no"));
            sb.AppendLine("DirectX 9 (x86)   : " + (File.Exists(Path.Combine(system32, "d3dx9_43.dll")) ? "yes" : "no"));
        }

        static void AppendDisk(StringBuilder sb, string path)
        {
            try
            {
                if (path.StartsWith(@"\\"))
                {
                    sb.AppendLine(path + " : network path");
                    return;
                }

                var drive = new DriveInfo(Path.GetPathRoot(path));
                sb.AppendLine(path + " : " + drive.DriveFormat + ", " + (drive.AvailableFreeSpace / (1024 * 1024 * 1024)) + " GB free / " + (drive.TotalSize / (1024 * 1024 * 1024)) + " GB");
            }
            catch (Exception ex)
            {
                sb.AppendLine(path + " : " + ex.Message);
            }
        }

        static string ReadRegistry(RegistryView view, string keyPath, string valueName)
        {
            try
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (var key = root.OpenSubKey(keyPath))
                {
                    object value = key == null ? null : key.GetValue(valueName);
                    return value == null ? "not installed" : value.ToString();
                }
            }
            catch
            {
                return "unknown";
            }
        }

        static string[] ListRegistryValues(RegistryView view, string keyPath)
        {
            try
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (var key = root.OpenSubKey(keyPath))
                    return key == null ? new string[0] : key.GetValueNames();
            }
            catch
            {
                return new string[0];
            }
        }

        static string ReadFirstLine(string path)
        {
            try
            {
                if (File.Exists(path))
                    return File.ReadAllLines(path).FirstOrDefault() ?? "";
            }
            catch { }

            return "unknown";
        }
    }
}
