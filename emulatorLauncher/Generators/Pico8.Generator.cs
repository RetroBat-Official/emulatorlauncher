using EmulatorLauncher.Common;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace EmulatorLauncher
{
    class Pico8Generator : Generator
    {
        protected override bool UseGenericScreenPlacement { get { return true; } }

        public override System.Diagnostics.ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            // Game exported by PICO-8 (binary export): runs without pico8.exe
            if (Path.GetExtension(rom).ToLower() == ".exe")
            {
                if (!File.Exists(rom))
                    return null;

                return new ProcessStartInfo()
                {
                    FileName = rom,
                    WorkingDirectory = Path.GetDirectoryName(rom)
                };
            }

            string path = AppConfig.GetFullPath("pico8");

            string exe = Path.Combine(path, "pico8.exe");
            if (!File.Exists(exe))
                throw new ApplicationException("PICO-8 is not included with RetroBat: copy pico8.exe and its files to the 'emulators\\pico8' folder.");

            bool fullscreen = ShouldRunFullscreen();

            List<string> commandArray = new List<string>();

            if (fullscreen)
                commandArray.Add("-windowed 0");
            else
                commandArray.Add("-windowed 1");

            commandArray.Add("-home " + '\u0022' + path + '\u0022');
            commandArray.Add("-root_path " + '\u0022' + Path.GetDirectoryName(rom) + '\u0022');
            commandArray.Add("-desktop " + '\u0022' + AppConfig.GetFullPath("screenshots") + "\\pico8" + '\u0022');

            // -run is followed by the cartridge (PICO-8 manual)
            commandArray.Add("-run");
            commandArray.Add('\u0022' + rom + '\u0022');

            string args = string.Join(" ", commandArray);
            return new ProcessStartInfo()
            {
                FileName = exe,
                WorkingDirectory = path,
                Arguments = args,
            };
        }
    }
}
