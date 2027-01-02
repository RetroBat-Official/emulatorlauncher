using System.IO;
using System.Linq;
using EmulatorLauncher.Common.FileFormats;

namespace EmulatorLauncher.Common
{  
    class SystemShaders
    {
        class YmlShader
        {
            [YmlName]
            public string system { get; set; }

            public string shader { get; set; }
            public string scanline { get; set; }
        }

        public static string GetShader(string yml, string system, string emulator, string core, bool isOpenGL = false, bool dx12 = false)
        {
            if (_ymlShadersCache == null)
                _ymlShadersCache = YmlFile.Parse(yml);

            retryWithDefault:

            var container = _ymlShadersCache.GetContainer(system);
            if (container != null)
            {
                bool found = false;

				foreach (var si in container.OfType<YmlElement>())
				{
                    if (emulator == "libretro" && si.Name == "shaderdx12" && dx12)
                        found = true;
                    if (emulator == "libretro" && si.Name == "shaderGL" && isOpenGL)
                        found = true;
                    else if (emulator == "libretro" && si.Name == "shader" && !isOpenGL && !dx12)
                        found = true;
                    else if (emulator == "libretro" && si.Name == "shader")
                        found = true;
                    else if (!string.IsNullOrEmpty(emulator) && !string.IsNullOrEmpty(core) && si.Name == emulator + "." + core)
                        found = true;
                    else if (!string.IsNullOrEmpty(emulator) && si.Name == emulator)
                        found = true;

                    if (found)
                    {
                        if (si.Value != null && si.Value.Contains("disabled"))
                            found = false;

                        return si.Value;
                    }
				}				
            }

            if (system != "default")
            {
                system = "default";
                goto retryWithDefault;
            }

            return GetDefaultShader();
        }

        /// <summary>
        /// Full path of the RetroArch preset (.slangp) of the selected shader set. Null if there is none.
        /// </summary>
        public static string GetSlangPreset()
        {
            string shader = Program.SystemConfig["shader"]; // Set by Program.ImportShaderOverrides
            if (!Program.AppConfig.isOptSet("shaders") || string.IsNullOrEmpty(shader) || shader == "None" || shader.Contains("disabled"))
                return null;

            string shaders = Program.AppConfig.GetFullPath("shaders");
            string retroarch = Program.AppConfig.GetFullPath("retroarch");

            var folders = new string[]
            {
                shaders,
                Path.Combine(shaders, "shaders_slang"),
                Path.Combine(shaders, "slang"),
                string.IsNullOrEmpty(retroarch) ? null : Path.Combine(retroarch, "shaders", "shaders_slang")
            };

            string preset = folders.Where(f => f != null).Select(f => Path.GetFullPath(Path.Combine(f, shader + ".slangp"))).FirstOrDefault(File.Exists);
            if (preset == null)
                SimpleLogger.Instance.Warning("[Shaders] Preset not found: " + shader + ".slangp");

            return preset;
        }

        private static string GetDefaultShader()
        {
            var def = _ymlShadersCache.GetContainer("default");
            if (def != null)
                return def["shader"];

            return "";
        }

        private static YmlFile _ymlShadersCache;
    }
}
