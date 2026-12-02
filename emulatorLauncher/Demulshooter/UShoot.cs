using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Common.Lightguns;

namespace EmulatorLauncher
{
    /// <summary>
    /// U-Shoot (argonlefou) : lightgun inputs / outputs tool, successor of DemulShooter.
    /// U-Shoot starts the game itself : EmulatorLauncher writes the U-Shoot settings, then launches U-Shoot instead of the emulator.
    /// U-Shoot exits when the game is closed.
    /// </summary>
    static class UShoot
    {
        private const string StorePackage = "U-Shoot";
        private const string ConfigFileName = "RetroBat.xml";
        private static readonly XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";

        public static string Folder { get { return Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "system", "tools", "u-shoot"); } }
        public static string Executable { get { return Path.Combine(Folder, "U-Shoot.exe"); } }

        /// <summary>
        /// U-Shoot is selected in the "use_demulshooter" choice.
        /// </summary>
        public static bool IsSelected()
        {
            return Program.SystemConfig["use_demulshooter"] == "ushoot";
        }

        #region Game template

        /// <summary>
        /// Returns the U-Shoot template file for a RetroBat rom, or null if U-Shoot does not support the game.
        /// Order : system\tools\ushoot.yml (template, then romname), then RomName / Category of the U-Shoot templates.
        /// </summary>
        public static string FindTemplate(string category, string romName)
        {
            string templates = Path.Combine(Folder, "Data", "Templates", "Games");
            if (!Directory.Exists(templates) || string.IsNullOrEmpty(romName))
                return null;

            string ushootRomName = romName;

            // RetroBat overrides
            string ymlFile = Path.Combine(Program.AppConfig.GetFullPath("tools"), "ushoot.yml");
            if (File.Exists(ymlFile))
            {
                try
                {
                    var yml = YmlFile.Load(ymlFile);
                    var game = yml != null ? yml.GetContainer(romName) : null;
                    if (game != null)
                    {
                        foreach (var element in game.Elements.OfType<YmlElement>())
                        {
                            if (element.Name == "template" && !string.IsNullOrEmpty(element.Value))
                            {
                                string forced = Path.Combine(templates, element.Value + ".xml");
                                if (File.Exists(forced))
                                {
                                    SimpleLogger.Instance.Info("[U-SHOOT] Template forced by ushoot.yml : " + forced);
                                    return forced;
                                }
                            }
                            else if (element.Name == "romname" && !string.IsNullOrEmpty(element.Value))
                                ushootRomName = element.Value;
                        }
                    }
                }
                catch { SimpleLogger.Instance.Warning("[U-SHOOT] Unable to read ushoot.yml."); }
            }

            // U-Shoot templates
            foreach (var file in Directory.GetFiles(templates, "*.xml"))
            {
                try
                {
                    var root = XDocument.Load(file).Root;
                    if (root == null)
                        continue;

                    if (string.Equals((string)root.Element("RomName"), ushootRomName, StringComparison.InvariantCultureIgnoreCase) &&
                        string.Equals((string)root.Element("Category"), category, StringComparison.InvariantCultureIgnoreCase))
                    {
                        SimpleLogger.Instance.Info("[U-SHOOT] Template found : " + file);
                        return file;
                    }
                }
                catch { }
            }

            SimpleLogger.Instance.Info("[U-SHOOT] No template for " + category + " / " + ushootRomName);
            return null;
        }

        /// <summary>
        /// Returns the exact name of a template option starting with the given text (ex : "Game ELF" => "Game ELF [hod4M.elf]").
        /// </summary>
        public static string GetOptionName(string templateFile, string startsWith)
        {
            try
            {
                return XDocument.Load(templateFile).Descendants("Option")
                    .Select(o => (string)o.Element("Name"))
                    .FirstOrDefault(n => n != null && n.StartsWith(startsWith, StringComparison.InvariantCultureIgnoreCase));
            }
            catch { return null; }
        }

        /// <summary>
        /// Returns the file name given between brackets in an option name (ex : "Game ELF [hod4M.elf]" => "hod4M.elf").
        /// </summary>
        public static string GetBracketHint(string optionName)
        {
            if (string.IsNullOrEmpty(optionName))
                return null;

            int start = optionName.IndexOf('[');
            int end = optionName.LastIndexOf(']');
            if (start < 0 || end <= start + 1)
                return null;

            return optionName.Substring(start + 1, end - start - 1).Trim();
        }

        #endregion

        #region Launch

        /// <summary>
        /// Writes U-Shoot settings and returns the U-Shoot start info replacing the emulator one.
        /// options : template options to set (exact names from the template), values as U-Shoot expects them (True / False, text, path).
        /// Returns null if U-Shoot can't be used (caller then falls back to DemulShooter or to the emulator alone).
        /// </summary>
        public static ProcessStartInfo Prepare(string templateFile, string targetPath, Dictionary<string, string> options, UShootInputs inputs)
        {
            if (string.IsNullOrEmpty(templateFile) || !File.Exists(templateFile) || !File.Exists(targetPath))
            {
                SimpleLogger.Instance.Warning("[U-SHOOT] Missing template or target, U-Shoot not used.");
                return null;
            }

            try
            {
                string userData = Path.Combine(Folder, "UserData");
                string userGames = Path.Combine(userData, "Games");
                Directory.CreateDirectory(userGames);

                // Game settings : merged by U-Shoot over the template (options matched by name and type)
                var template = XDocument.Load(templateFile).Root;
                var gameOptions = new XElement("Options");

                foreach (var option in template.Element("Options").Elements("Option"))
                {
                    string name = (string)option.Element("Name");
                    if (name == null || !options.ContainsKey(name))
                        continue;

                    gameOptions.Add(new XElement("Option",
                        new XElement("Name", name),
                        new XElement("Type", (string)option.Element("Type")),
                        new XElement("Value", options[name])));
                }

                var game = new XDocument(new XDeclaration("1.0", "utf-8", null),
                    new XElement("GameConfig",
                        new XAttribute(XNamespace.Xmlns + "xsi", xsi.NamespaceName),
                        new XElement("Global_Inputs"),
                        new XElement("Players_Inputs"),
                        gameOptions,
                        new XElement("TargetPath", targetPath)));

                string gameFile = Path.Combine(userGames, Path.GetFileName(templateFile));
                game.Save(gameFile);
                SimpleLogger.Instance.Info("[U-SHOOT] Game settings written : " + gameFile);

                // Default inputs and outputs, used for every game input left empty
                string configFile = Path.Combine(userData, ConfigFileName);
                WriteProgramConfig(configFile, inputs);

                StartMameHooker();

                string args = "-game=" + Path.GetFileName(templateFile) + " -config=\"" + configFile + "\"";
                if (Program.SystemConfig.getOptBoolean("ds_verbose"))
                    args += " -v";

                SimpleLogger.Instance.Info("[U-SHOOT] Command line : " + args);

                return new ProcessStartInfo()
                {
                    FileName = Executable,
                    WorkingDirectory = Folder,
                    Arguments = args,
                };
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[U-SHOOT] Unable to write U-Shoot settings : " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Installs U-Shoot from the RetroBat store if missing.
        /// </summary>
        public static bool IsAvailable()
        {
            return Installer.InstallStorePackageIfMissing(StorePackage, Executable, "U-Shoot");
        }

        private static void WriteProgramConfig(string configFile, UShootInputs inputs)
        {
            bool outputs = Program.SystemConfig.isOptSet("ds_output") && !string.IsNullOrEmpty(Program.SystemConfig["ds_output"]);
            bool network = Program.SystemConfig["ds_output"] == "net";

            var players = new XElement("Players_Inputs");
            for (int p = 1; p <= 4; p++)
                players.Add(new XElement("Player", new XElement("Id", p), inputs.ToXml(p)));

            var doc = new XDocument(new XDeclaration("1.0", "utf-8", null),
                new XElement("ProgramConfig",
                    new XAttribute(XNamespace.Xmlns + "xsi", xsi.NamespaceName),
                    inputs.ToXml(0, "Global_Inputs"),
                    players,
                    new XElement("Options",
                        BoolOption("EnableOutputs", outputs),
                        BoolOption("WindowsOutputs", outputs && !network),
                        BoolOption("NetworkOutputs", outputs && network))));

            doc.Save(configFile);
            SimpleLogger.Instance.Info("[U-SHOOT] Default inputs written : " + configFile);
        }

        private static XElement BoolOption(string name, bool value)
        {
            return new XElement("Option",
                new XElement("Name", name),
                new XElement("Type", "Bool"),
                new XElement("Value", value ? "True" : "False"));
        }

        private static void StartMameHooker()
        {
            if (!Program.SystemConfig.getOptBoolean("use_mamehooker"))
            {
                MameHooker.KillMameHooker();
                return;
            }

            SimpleLogger.Instance.Info("[U-SHOOT] Starting MameHook before U-Shoot");

            var mameHookProcess = MameHooker.StartMameHooker();
            if (mameHookProcess != null)
            {
                mameHookProcess.WaitForInputIdle(2000);
                System.Threading.Thread.Sleep(2000);
            }
        }

        #endregion
    }

    /// <summary>
    /// U-Shoot inputs (RawInput devices, matched by device path).
    /// Player 0 = global inputs (coins, test, service...).
    /// </summary>
    class UShootInputs
    {
        // Scancodes of the RetroBat arcade keys (credit 5-8, start 1-4, test 0, service 9)
        public const int Key1 = 0x02;
        public const int Key5 = 0x06;
        public const int Key9 = 0x0A;
        public const int Key0 = 0x0B;

        // Mouse buttons
        public const int MouseLeft = 0;
        public const int MouseRight = 1;
        public const int MouseMiddle = 2;

        private readonly Dictionary<int, Dictionary<string, XElement>> _inputs = new Dictionary<int, Dictionary<string, XElement>>();
        private readonly RawInputDevice[] _keyboards;

        public UShootInputs()
        {
            _keyboards = RawInputDevice.GetRawInputDevices().Where(d => d.Type == RawInputDeviceType.Keyboard && !string.IsNullOrEmpty(d.DevicePath)).ToArray();
        }

        /// <summary>
        /// Gun axes of a player.
        /// </summary>
        public void AddGunAxes(int player, RawLightgun gun)
        {
            if (gun == null)
                return;

            GetKeys(player, "AXES", "InputAxes").Add(new XElement("InputAxesEntry",
                new XElement("DevicePath", gun.DevicePath),
                new XElement("DeviceName", gun.Name ?? ""),
                new XElement("DeviceType", "RIM_TYPEMOUSE"),
                new XElement("IsAbsolute", "true"),
                new XElement("OverrideCalibration", "false"),
                Axis("X", 0x30),
                Axis("Y", 0x31)));
        }

        /// <summary>
        /// Mouse button of a gun.
        /// </summary>
        public void AddGunButton(int player, string input, RawLightgun gun, int button)
        {
            if (gun == null)
                return;

            GetKeys(player, input, "InputButton").Add(ButtonEntry(gun.DevicePath, gun.Name, button, "RIM_TYPEMOUSE"));
        }

        /// <summary>
        /// Keyboard key, on every keyboard (guns like Sinden or Gun4IR send their buttons as a keyboard).
        /// </summary>
        public void AddKey(int player, string input, int scancode)
        {
            var keys = GetKeys(player, input, "InputButton");
            foreach (var keyboard in _keyboards)
                keys.Add(ButtonEntry(keyboard.DevicePath, keyboard.Name, scancode, "RIM_TYPEKEYBOARD"));
        }

        public bool HasKeyboard { get { return _keyboards.Length > 0; } }

        public XElement ToXml(int player, string elementName = "Inputs")
        {
            var ret = new XElement(elementName);

            Dictionary<string, XElement> inputs;
            if (_inputs.TryGetValue(player, out inputs))
                ret.Add(inputs.Values);

            return ret;
        }

        private XElement GetKeys(int player, string input, string type)
        {
            Dictionary<string, XElement> inputs;
            if (!_inputs.TryGetValue(player, out inputs))
                _inputs[player] = inputs = new Dictionary<string, XElement>();

            XElement item;
            if (!inputs.TryGetValue(input, out item))
            {
                item = new XElement("Input",
                    new XAttribute(XNamespace.Get("http://www.w3.org/2001/XMLSchema-instance") + "type", type),
                    new XElement("Name", input),
                    new XElement("Keys"));

                inputs[input] = item;
            }

            return item.Element("Keys");
        }

        private static XElement ButtonEntry(string devicePath, string deviceName, int buttonId, string deviceType)
        {
            return new XElement("InputButtonEntry",
                new XElement("DevicePath", devicePath),
                new XElement("DeviceName", deviceName ?? ""),
                new XElement("ButtonId", buttonId),
                new XElement("ButtonName", ""),
                new XElement("DeviceType", deviceType));
        }

        private static XElement Axis(string name, int id)
        {
            return new XElement(name,
                new XElement("ID", id),
                new XElement("IsInverted", "false"),
                new XElement("MinValue", 0),
                new XElement("MaxValue", 0xFFFF));
        }
    }
}