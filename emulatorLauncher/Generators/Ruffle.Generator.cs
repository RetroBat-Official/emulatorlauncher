using EmulatorLauncher.Common;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace EmulatorLauncher
{
    class RuffleGenerator : Generator
    {
        public RuffleGenerator()
        {
            DependsOnDesktopResolution = false;
        }
        protected override bool UseGenericScreenPlacement { get { return true; } }

        // Usual keys of Flash games (Ruffle maps buttons only, not the sticks)
        private static readonly string[] _gamepadToKeys = new string[]
        {
            "d-pad-up=up", "d-pad-down=down", "d-pad-left=left", "d-pad-right=right",
            "south=space", "east=x", "west=z", "north=c", "start=return"
        };

        public override System.Diagnostics.ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            string path = AppConfig.GetFullPath("ruffle");

            string exe = Path.Combine(path, "ruffle.exe");
            if (!File.Exists(exe))
                return null;

            bool fullscreen = ShouldRunFullscreen();

            var commandArray = new List<string>
            {
                "--graphics",
                SystemConfig.GetValueOrDefault("ruffle_renderer", "default"),
                "--force-align",
                "-q",
                SystemConfig.GetValueOrDefault("ruffle_quality", "high")
            };

            if (SystemConfig.getOptBoolean("ruffle_gui"))
            {
                // Maximized window with the Ruffle menu bar
                commandArray.Add("--width");
                commandArray.Add((resolution == null ? Screen.PrimaryScreen.Bounds.Width : resolution.Width).ToString());
                commandArray.Add("--height");
                commandArray.Add((resolution == null ? Screen.PrimaryScreen.Bounds.Height : resolution.Height).ToString());
                fullscreen = false;
            }
            else
            {
                commandArray.Add("--no-gui");
                if (fullscreen)
                    commandArray.Add("--fullscreen");
            }

            // Settings and cache in the emulator folder, game saves in RetroBat (default: %LOCALAPPDATA%\ruffle)
            commandArray.Add("--config");
            commandArray.Add("\"" + Path.Combine(path, "config") + "\"");
            commandArray.Add("--cache-directory");
            commandArray.Add("\"" + Path.Combine(path, "cache") + "\"");

            string savesPath = GetSavesPath();
            if (savesPath != null)
            {
                commandArray.Add("--save-directory");
                commandArray.Add("\"" + savesPath + "\"");
            }

            // No browser or prompt over the game (sponsor links, dead online servers)
            commandArray.Add("--open-url-mode");
            commandArray.Add("deny");
            commandArray.Add("--tcp-connections");
            commandArray.Add("deny");

            // Flash games only read the keyboard : controller buttons sent as keys
            if (!SystemConfig.isOptSet("ruffle_gamepad") || SystemConfig.getOptBoolean("ruffle_gamepad"))
            {
                foreach (string mapping in _gamepadToKeys)
                {
                    commandArray.Add("-B");
                    commandArray.Add(mapping);
                }
            }

            commandArray.Add("\"" + rom + "\"");

            string args = string.Join(" ", commandArray);

            var ret = new ProcessStartInfo()
            {
                FileName = exe,
                WorkingDirectory = path,
                Arguments = args,
            };

            if (!fullscreen)
                ret.WindowStyle = ProcessWindowStyle.Maximized;

            return ret;
        }

        /// <summary>saves\flash\ruffle, filled once with the saves made before in %LOCALAPPDATA%\ruffle\SharedObjects</summary>
        private string GetSavesPath()
        {
            try
            {
                string target = Path.Combine(PathHelper.ResolvePath(AppConfig.GetFullPath("saves")), "flash", "ruffle");

                string source = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ruffle", "SharedObjects");
                if (!Directory.Exists(target) && Directory.Exists(source))
                    FileTools.CopyDirectory(source, target, true);

                Directory.CreateDirectory(target);
                return target;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[RuffleGenerator] Unable to redirect saves : " + ex.Message);
                return null;
            }
        }
    }
}