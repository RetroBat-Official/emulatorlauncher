using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Common.Joysticks;
using System.Linq;

namespace EmulatorLauncher
{
    partial class EmusyneGenerator : Generator
    {
        /// <summary>
        /// Xbox ports by controller name: p<N>_device = "SDL3 GUID#ordinal" (ordinal among the devices sharing that GUID,
        /// in SDL order), ahead of Emusyne's saved padN_player. Gamepads only (SDL3 mapping); the default mapping is
        /// positional (A south, White LB, Black RB...): no binding is written.
        /// </summary>
        private void ConfigureControllers(IniFile ini)
        {
            if (SystemConfig.getOptBoolean("disableautocontrollers"))
            {
                SimpleLogger.Instance.Info("[INFO] Auto controller configuration disabled.");
                return;
            }

            string section = "input." + XboxCoreKey + ".devices";

            // Emusyne sets no SDL joystick hint on Windows
            Sdl3GameController.SetEnumerationHints(Sdl3GameController.Sdl3HintProfile.Sdl3Default);

            var devices = Sdl3GameController.GetControllers().OrderBy(c => c.InstanceID).ToList();
            var pads = this.Controllers.Where(c => !c.IsKeyboard && c.Config != null).OrderBy(c => c.PlayerIndex).Take(4).ToList();

            // Assignments saved by Emusyne would compete with the named ones
            for (int i = 0; i < 16; i++)
                ini.Remove(section, "pad" + i + "_player");

            for (int port = 1; port <= 4; port++)
            {
                string key = "p" + port + "_device";
                var controller = port <= pads.Count ? pads[port - 1] : null;
                var sdl = controller == null ? null : controller.Sdl3Controller;

                if (sdl == null || string.IsNullOrEmpty(sdl.GuidString))
                {
                    if (controller != null)
                        SimpleLogger.Instance.Warning("[Generator] Emusyne : no SDL3 device for " + controller.ToShortString() + ", port " + port + " left to Emusyne.");

                    ini.Remove(section, key);
                    continue;
                }

                if (!sdl.IsGamepad)
                    SimpleLogger.Instance.Warning("[Generator] Emusyne : " + controller.ToShortString() + " has no SDL gamepad mapping, Emusyne will not use it.");

                string guid = sdl.GuidString.ToLowerInvariant();
                int ordinal = devices.Count(d => d.InstanceID < sdl.InstanceID && string.Equals(d.GuidString, sdl.GuidString, System.StringComparison.OrdinalIgnoreCase));

                SimpleLogger.Instance.Info("[Generator] Emusyne port " + port + " = " + controller.ToShortString() + " -> " + guid + "#" + ordinal);
                ini.WriteValue(section, key, guid + "#" + ordinal);
            }

            // Keyboard on port 1 (Emusyne default)
            ini.WriteValue(section, "kbd_player", "1");
        }
    }
}
