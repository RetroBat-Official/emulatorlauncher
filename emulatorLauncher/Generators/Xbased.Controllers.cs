using EmulatorLauncher.Common;
using EmulatorLauncher.Common.Joysticks;
using EmulatorLauncher.Common.Lightguns;
using System.Collections.Generic;
using System.Linq;

namespace EmulatorLauncher
{
    partial class XbasedGenerator : Generator
    {
        // Duke inputs as xbased names them (map.p<N>.<input> and mode.p<N>.<input>, app/ui/input_map.c)
        private static readonly string[] _xbasedInputs =
        {
            "a", "b", "x", "y", "black", "white", "lt", "rt", "start", "back", "ls", "rs",
            "up", "down", "left", "right", "lup", "ldown", "lleft", "lright", "rup", "rdown", "rleft", "rright", "press"
        };

        /// <summary>
        /// pad.p<N>=pad<K>: K is the rank of the gamepad in the order xbased opens them (SDL_EVENT_GAMEPAD_ADDED),
        /// i.e. the SDL3 order of the recognized gamepads, then the joysticks xbased gives a generic mapping.
        /// Wheels are not gamepads for xbased (1.3.0): pad.p<N>=wheel<K>, K their rank in the SDL joystick order.
        /// The default xbased mapping is positional (A south, Black RB, White LB...): the map.* and mode.* keys are removed.
        /// </summary>
        private void ConfigureControllers(XbasedIniFile ini)
        {
            if (SystemConfig.getOptBoolean("disableautocontrollers"))
            {
                SimpleLogger.Instance.Info("[INFO] Auto controller configuration disabled.");
                return;
            }

            // xbased enables SDL's PS3 drivers on Windows (DualShock 3 button pressure)
            Sdl3GameController.SetEnumerationHints(Sdl3GameController.Sdl3HintProfile.Sdl3DefaultPs3);

            var sdl3 = Sdl3GameController.GetControllers();

            // Joysticks that are not controllers (keyboard or mouse extra interfaces, touchpads...) are left out by xbased
            var padOrder = sdl3.Where(c => c.IsGamepad && !c.IsWheel).OrderBy(c => c.EnumerationIndex)
                .Concat(sdl3.Where(c => !c.IsGamepad && !c.IsWheel && c.IsController).OrderBy(c => c.EnumerationIndex))
                .ToList();

            var wheelOrder = sdl3.Where(c => c.IsWheel).OrderBy(c => c.EnumerationIndex).ToList();

            var pads = this.Controllers.Where(c => !c.IsKeyboard && c.Config != null).OrderBy(c => c.PlayerIndex).ToList();

            // ENABLE WHEEL: the first usable wheel takes player 1
            var wheel = GetWheelController();
            if (wheel != null)
            {
                pads.Remove(wheel);
                pads.Insert(0, wheel);
            }

            pads = pads.Take(4).ToList();

            // ENABLE GUN: player 1 on auto, the only player the mouse (light gun) aims for; the first gamepad keeps Start / Coin
            bool useGuns = SystemConfig.getOptBoolean("use_guns");

            for (int player = 1; player <= 4; player++)
            {
                foreach (string input in _xbasedInputs)
                {
                    ini.Remove("map.p" + player + "." + input);
                    ini.Remove("mode.p" + player + "." + input);
                }

                string device = GetPadDevice(player, pads, padOrder, wheelOrder);
                if (useGuns && player == 1 && !device.StartsWith("wheel"))
                    device = "auto";

                ini.Set("pad.p" + player, device);
            }

            // Light gun sight: hidden for a real gun, shown when a mouse aims
            if (useGuns)
                ini.Set("gun.sight", RawLightgun.GetRawLightguns().Any(g => g.Type != RawLighGunType.Mouse) ? "stick" : "on");

            // Stick dead zone (one per stick since 1.2.22, the shared key is only a fallback) and rumble
            string deadzone = SystemConfig.GetValueOrDefault("xbased_deadzone", "10");
            ini.Remove("deadzone");
            ini.Set("stick.ldeadzone", deadzone);
            ini.Set("stick.rdeadzone", deadzone);
            ini.Set("rumble", SystemConfig.isOptSet("xbased_rumble") && !SystemConfig.getOptBoolean("xbased_rumble") ? "0" : "1");

            // Inverted stick axes: off, x, y, xy
            ini.Set("stick.linvert", SystemConfig.GetValueOrDefault("xbased_invert_left", "off"));
            ini.Set("stick.rinvert", SystemConfig.GetValueOrDefault("xbased_invert_right", "off"));
        }

        private static string GetPadDevice(int player, List<Controller> pads, List<Sdl3GameController> padOrder, List<Sdl3GameController> wheelOrder)
        {
            // No controller: player 1 on keyboard (auto also takes the first gamepad plugged later)
            if (player > pads.Count)
                return player == 1 ? "auto" : "none";

            var controller = pads[player - 1];
            var sdl3 = controller.Sdl3Controller;

            int wheelRank = sdl3 != null && sdl3.IsWheel ? wheelOrder.IndexOf(sdl3) : -1;
            if (wheelRank >= 0)
            {
                SimpleLogger.Instance.Info("[Generator] xbased player " + player + " = " + controller.ToShortString() + " -> wheel" + (wheelRank + 1));
                return "wheel" + (wheelRank + 1);
            }

            // xbased opens 4 gamepads at most
            int rank = sdl3 == null ? -1 : padOrder.IndexOf(sdl3);
            if (rank < 0 || rank > 3)
            {
                // auto gives player N the N-th gamepad opened by xbased
                SimpleLogger.Instance.Warning("[Generator] xbased : no SDL3 match for " + controller.ToShortString() + ", player " + player + " set to auto.");
                return "auto";
            }

            SimpleLogger.Instance.Info("[Generator] xbased player " + player + " = " + controller.ToShortString() + " -> pad" + (rank + 1));
            return "pad" + (rank + 1);
        }

        /// <summary>
        /// Controller of the first usable wheel (priority order of Wheel.GetConnectedWheels), when ENABLE WHEEL is on.
        /// </summary>
        private Controller GetWheelController()
        {
            if (!SystemConfig.getOptBoolean("use_wheel"))
                return null;

            var wheels = Wheel.GetConnectedWheels(this.Controllers);
            if (wheels.Count == 0)
            {
                SimpleLogger.Instance.Info("[WHEELS] No usable wheel found.");
                return null;
            }

            var wheel = this.Controllers.FirstOrDefault(c => !c.IsKeyboard && c.DeviceIndex == wheels[0].ControllerIndex);
            if (wheel != null)
                SimpleLogger.Instance.Info("[WHEELS] Wheel " + wheels[0].Name + " (" + wheels[0].Type + ") on player 1");

            return wheel;
        }
    }
}