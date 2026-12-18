using System;
using System.IO;
using System.Diagnostics;
using EmulatorLauncher.Common;

namespace EmulatorLauncher
{
    class LoveGenerator : Generator
    {
        public override ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            string path = AppConfig.GetFullPath("love");

            string exe = Path.Combine(path, "love.exe");
            if (!File.Exists(exe))
                return null;

            ProcessStartInfo ret;

            // Fused game : LÖVE and the game in a single executable
            if (Path.GetExtension(rom).ToLower() == ".exe")
            {
                if (!File.Exists(rom))
                    return null;

                ret = new ProcessStartInfo()
                {
                    FileName = rom,
                    WorkingDirectory = Path.GetDirectoryName(rom),
                    UseShellExecute = false
                };
            }
            else
            {
                ret = new ProcessStartInfo()
                {
                    FileName = exe,
                    Arguments = "\"" + rom + "\"",
                    WorkingDirectory = path,
                    UseShellExecute = false
                };
            }

            // LÖVE writes its saves in %APPDATA% (Filesystem::getAppdataDirectory reads the variable) : redirected to saves\love
            string savesPath = GetSavesPath();
            if (savesPath != null)
                ret.EnvironmentVariables["APPDATA"] = savesPath;

            return ret;
        }

        /// <summary>saves\love, filled once with the saves made before in %APPDATA%\LOVE</summary>
        private string GetSavesPath()
        {
            try
            {
                string savesPath = Path.Combine(PathHelper.ResolvePath(AppConfig.GetFullPath("saves")), "love");
                string target = Path.Combine(savesPath, "LOVE");

                string appData = Environment.GetEnvironmentVariable("APPDATA");
                if (!Directory.Exists(target) && !string.IsNullOrEmpty(appData) && Directory.Exists(Path.Combine(appData, "LOVE")))
                    FileTools.CopyDirectory(Path.Combine(appData, "LOVE"), target, true);

                Directory.CreateDirectory(savesPath);
                return savesPath;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[LoveGenerator] Unable to redirect saves : " + ex.Message);
                return null;
            }
        }
    }
}