using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.Joysticks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TeknoParrotUi.Common;

namespace EmulatorLauncher
{
    /// <summary>
    /// TeknoParrotUI 2.x (.NET 8) : every gamepad is read with SDL3 (DirectInput and XInput are gone)
    /// and the bindings are read from InputBindings\[profile].json instead of the user profile.
    /// The classic UI (1.x) keeps using the bindings of UserProfiles\[profile].xml.
    /// </summary>
    partial class TeknoParrotGenerator : Generator
    {
        // Folder of TeknoParrotUI 2.x, null with the classic UI
        private static string _sdl3UIPath = null;

        private static bool IsSdl3UI { get { return _sdl3UIPath != null; } }

        private const int MaxSdl3Slots = 16;

        private static readonly Guid DirectInputKeyboardGuid = new Guid("6f1d2b61-d5a0-11cf-bfc7-444553540000");

        /// <summary>
        /// Detect the UI version. Must be called before any controller configuration.
        /// </summary>
        private static void DetectUIVersion(string path, string exe)
        {
            _sdl3UIPath = null;

            try
            {
                // Both are checked : files of the other version can remain after an update or a downgrade
                var version = FileVersionInfo.GetVersionInfo(exe);
                if (version.FileMajorPart >= 2 && File.Exists(Path.Combine(path, "TeknoParrotUi.dll")))
                    _sdl3UIPath = path;

                SimpleLogger.Instance.Info("[INFO] TeknoParrotUI version " + version.FileVersion + (IsSdl3UI ? " (SDL3 controls)" : " (classic)"));
            }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[WARNING] Unable to read TeknoParrotUI version : " + ex.Message); }

            if (!IsSdl3UI)
                return;

            // Same SDL3 view of the devices as TeknoParrotUI : SDL defaults, version of its own SDL3.dll
            Sdl3GameController.SetEnumerationHints(Sdl3GameController.Sdl3HintProfile.Sdl3Default);
            SetSdl3EmulatorVersion(Path.Combine(path, "Native", "SDL3", "win-x64", "SDL3.dll"));
        }

        /// <summary>
        /// "Input Device N" of TeknoParrotUI 2.x : rank of the device in the SDL3 joystick list. -1 if not usable.
        /// </summary>
        private static int GetSdl3Slot(Controller ctl)
        {
            string indexoverride = "tp_padindex" + ctl.PlayerIndex;
            if (Program.SystemConfig.isOptSet(indexoverride) && !string.IsNullOrEmpty(Program.SystemConfig[indexoverride]))
                return Program.SystemConfig[indexoverride].ToInteger();

            int slot;
            if (ctl.Sdl3Controller != null)
                slot = ctl.Sdl3Controller.EnumerationIndex;
            else
            {
                slot = ctl.XInput != null ? ctl.XInput.DeviceIndex : ctl.DeviceIndex;
                SimpleLogger.Instance.Warning("[WARNING] No SDL3 device found for " + ctl.ToShortString() + ", using index " + slot);
            }

            return slot >= 0 && slot < MaxSdl3Slots ? slot : -1;
        }

        // EmulationStation keys to the positions of an SDL gamepad (XINPUTMAPPING.Y is button index 2 = west, X is index 3 = north)
        private static readonly Dictionary<InputKey, XINPUTMAPPING> _sdl3Positions = new Dictionary<InputKey, XINPUTMAPPING>()
        {
            { InputKey.a, XINPUTMAPPING.A }, { InputKey.b, XINPUTMAPPING.B }, { InputKey.y, XINPUTMAPPING.Y }, { InputKey.x, XINPUTMAPPING.X },
            { InputKey.pageup, XINPUTMAPPING.LEFTSHOULDER }, { InputKey.pagedown, XINPUTMAPPING.RIGHTSHOULDER },
            { InputKey.l2, XINPUTMAPPING.LEFTTRIGGER }, { InputKey.r2, XINPUTMAPPING.RIGHTTRIGGER },
            { InputKey.l3, XINPUTMAPPING.LEFTSTICK }, { InputKey.r3, XINPUTMAPPING.RIGHTSTICK },
            { InputKey.select, XINPUTMAPPING.BACK }, { InputKey.start, XINPUTMAPPING.START },
            { InputKey.up, XINPUTMAPPING.DPAD_UP }, { InputKey.down, XINPUTMAPPING.DPAD_DOWN },
            { InputKey.left, XINPUTMAPPING.DPAD_LEFT }, { InputKey.right, XINPUTMAPPING.DPAD_RIGHT },
            { InputKey.joystick1left, XINPUTMAPPING.LEFTANALOG_LEFT }, { InputKey.joystick1right, XINPUTMAPPING.LEFTANALOG_RIGHT },
            { InputKey.joystick1up, XINPUTMAPPING.LEFTANALOG_UP }, { InputKey.joystick1down, XINPUTMAPPING.LEFTANALOG_DOWN },
            { InputKey.joystick2left, XINPUTMAPPING.RIGHTANALOG_LEFT }, { InputKey.joystick2right, XINPUTMAPPING.RIGHTANALOG_RIGHT },
            { InputKey.joystick2up, XINPUTMAPPING.RIGHTANALOG_UP }, { InputKey.joystick2down, XINPUTMAPPING.RIGHTANALOG_DOWN }
        };

        // Button flags and names used by TeknoParrotUI
        private static readonly Dictionary<XINPUTMAPPING, KeyValuePair<int, string>> _sdl3Buttons = new Dictionary<XINPUTMAPPING, KeyValuePair<int, string>>()
        {
            { XINPUTMAPPING.A, new KeyValuePair<int, string>(0x1000, "A") },
            { XINPUTMAPPING.B, new KeyValuePair<int, string>(0x2000, "B") },
            { XINPUTMAPPING.Y, new KeyValuePair<int, string>(0x4000, "X") },    // West
            { XINPUTMAPPING.X, new KeyValuePair<int, string>(0x8000, "Y") },    // North
            { XINPUTMAPPING.LEFTSHOULDER, new KeyValuePair<int, string>(0x100, "LeftShoulder") },
            { XINPUTMAPPING.RIGHTSHOULDER, new KeyValuePair<int, string>(0x200, "RightShoulder") },
            { XINPUTMAPPING.BACK, new KeyValuePair<int, string>(0x20, "Back") },
            { XINPUTMAPPING.START, new KeyValuePair<int, string>(0x10, "Start") },
            { XINPUTMAPPING.LEFTSTICK, new KeyValuePair<int, string>(0x40, "LeftThumb") },
            { XINPUTMAPPING.RIGHTSTICK, new KeyValuePair<int, string>(0x80, "RightThumb") },
            { XINPUTMAPPING.DPAD_UP, new KeyValuePair<int, string>(0x1, "DPadUp") },
            { XINPUTMAPPING.DPAD_DOWN, new KeyValuePair<int, string>(0x2, "DPadDown") },
            { XINPUTMAPPING.DPAD_LEFT, new KeyValuePair<int, string>(0x4, "DPadLeft") },
            { XINPUTMAPPING.DPAD_RIGHT, new KeyValuePair<int, string>(0x8, "DPadRight") }
        };

        private static void ImportSdl3Button(GameProfile userProfile, Controller ctl, InputKey key, params InputMapping[] mapping)
        {
            var row = userProfile.JoystickButtons.FirstOrDefault(j => !j.HideWithXInput && mapping.Contains(j.InputMapping));
            if (row == null || ctl.Config == null)
                return;

            int slot = GetSdl3Slot(ctl);
            if (slot < 0)
                return;

            string name;
            XInputButton button;

            // Devices unknown to SDL (arcade encoders...) have no gamepad layout : raw buttons and axes
            if (ctl.Sdl3Controller != null && !ctl.Sdl3Controller.IsGamepad)
                button = GetSdl3RawButton(ctl, key, out name);
            else
                button = GetSdl3GamepadButton(ctl, key, out name);

            if (button == null)
                return;

            button.XInputIndex = slot;

            row.DirectInputButton = null;
            row.BindNameDi = null;
            row.XInputButton = button;
            row.BindNameXi = "Input Device " + slot + " " + name;
            row.BindName = row.BindNameXi;
        }

        private static XInputButton GetSdl3GamepadButton(Controller ctl, InputKey key, out string name)
        {
            name = null;
            var mapping = XINPUTMAPPING.UNKNOWN;

            // XInput devices : keep the inputs configured in EmulationStation (arcade sticks)
            if (ctl.IsXInputDevice)
            {
                bool reverseAxis = false;
                InputKey configKey = ctl.Config[key] != null ? key : key.GetRevertedAxis(out reverseAxis);
                mapping = ctl.GetXInputMapping(configKey, reverseAxis);
            }
            else if (!_sdl3Positions.TryGetValue(key, out mapping))
                return null;

            KeyValuePair<int, string> flag;
            if (_sdl3Buttons.TryGetValue(mapping, out flag))
            {
                name = flag.Value;
                return new XInputButton { IsButton = true, ButtonCode = unchecked((short)flag.Key) };
            }

            switch (mapping)
            {
                case XINPUTMAPPING.LEFTTRIGGER:
                    name = "LeftTrigger";
                    return new XInputButton { IsLeftTrigger = true };
                case XINPUTMAPPING.RIGHTTRIGGER:
                    name = "RightTrigger";
                    return new XInputButton { IsRightTrigger = true };
                case XINPUTMAPPING.LEFTANALOG_LEFT:
                case XINPUTMAPPING.LEFTANALOG_RIGHT:
                    name = "LeftThumbX" + (mapping == XINPUTMAPPING.LEFTANALOG_LEFT ? "-" : "+");
                    return new XInputButton { IsLeftThumbX = true, IsAxisMinus = mapping == XINPUTMAPPING.LEFTANALOG_LEFT };
                case XINPUTMAPPING.LEFTANALOG_UP:
                case XINPUTMAPPING.LEFTANALOG_DOWN:
                    name = "LeftThumbY" + (mapping == XINPUTMAPPING.LEFTANALOG_DOWN ? "-" : "+");
                    return new XInputButton { IsLeftThumbY = true, IsAxisMinus = mapping == XINPUTMAPPING.LEFTANALOG_DOWN };
                case XINPUTMAPPING.RIGHTANALOG_LEFT:
                case XINPUTMAPPING.RIGHTANALOG_RIGHT:
                    name = "RightThumbX" + (mapping == XINPUTMAPPING.RIGHTANALOG_LEFT ? "-" : "+");
                    return new XInputButton { IsRightThumbX = true, IsAxisMinus = mapping == XINPUTMAPPING.RIGHTANALOG_LEFT };
                case XINPUTMAPPING.RIGHTANALOG_UP:
                case XINPUTMAPPING.RIGHTANALOG_DOWN:
                    name = "RightThumbY" + (mapping == XINPUTMAPPING.RIGHTANALOG_DOWN ? "-" : "+");
                    return new XInputButton { IsRightThumbY = true, IsAxisMinus = mapping == XINPUTMAPPING.RIGHTANALOG_DOWN };
            }

            return null;
        }

        private static XInputButton GetSdl3RawButton(Controller ctl, InputKey key, out string name)
        {
            name = null;

            bool reverseAxis = false;
            var input = ctl.Config[key] ?? ctl.Config[key.GetRevertedAxis(out reverseAxis)];
            if (input == null)
                return null;

            switch (input.Type)
            {
                case "button":
                    return CreateSdl3RawButton(SdlControlKind.Button, (int)input.Id, 0, out name);
                case "hat":
                    return CreateSdl3RawButton(SdlControlKind.Hat, (int)input.Id, (int)input.Value, out name);
                case "axis":
                    int direction = input.Value < 0 ? -1 : 1;
                    return CreateSdl3RawButton(SdlControlKind.Axis, (int)input.Id, reverseAxis ? -direction : direction, out name);
            }

            return null;
        }

        private static XInputButton CreateSdl3RawButton(SdlControlKind control, int index, int direction, out string name)
        {
            if (control == SdlControlKind.Button)
                name = "Button " + (index + 1);
            else if (control == SdlControlKind.Hat)
                name = "Hat " + (index + 1) + " direction " + direction;
            else
                name = "Axis " + (index + 1) + (direction < 0 ? "-" : "+");

            return new XInputButton
            {
                IsButton = control != SdlControlKind.Axis,
                IsAxisMinus = control == SdlControlKind.Axis && direction < 0,
                SdlControl = control,
                SdlControlIndex = index,
                SdlDirection = direction
            };
        }

        /// <summary>
        /// Wheels are configured with DirectInput objects : convert them to the raw SDL3 inputs.
        /// SDL opens wheels with its DirectInput driver (same buttons and hats, axes numbered without gap).
        /// </summary>
        private static void ConvertWheelToSdl3(GameProfile userProfile)
        {
            var axesByDevice = new Dictionary<Guid, int[]>();
            var rows = userProfile.JoystickButtons.Where(j => j.DirectInputButton != null).ToList();

            // Both pedals on a single axis, one on each side
            Func<JoystickButtons, bool> isPedal = j => j.AnalogType == AnalogType.Gas || j.AnalogType == AnalogType.Brake;
            var combinedPedals = rows.Where(r => isPedal(r) && r.DirectInputButton.IsAxis && rows.Any(o => o != r && isPedal(o) && o.DirectInputButton.IsAxis
                && o.DirectInputButton.JoystickGuid == r.DirectInputButton.JoystickGuid && o.DirectInputButton.Button == r.DirectInputButton.Button
                && o.DirectInputButton.IsAxisMinus != r.DirectInputButton.IsAxisMinus)).ToList();

            foreach (var row in rows)
            {
                var di = row.DirectInputButton;
                row.DirectInputButton = null;
                row.BindNameDi = null;
                row.BindName = row.BindNameRi;

                // Keyboard keys are already in RawInputButton
                if (di.JoystickGuid == DirectInputKeyboardGuid)
                    continue;

                var ctl = Program.Controllers.FirstOrDefault(c => !c.IsKeyboard && c.DirectInput != null && c.DirectInput.InstanceGuid == di.JoystickGuid);
                int slot = ctl == null ? -1 : ctl.Sdl3Controller != null ? ctl.Sdl3Controller.EnumerationIndex : ctl.DeviceIndex;
                if (slot < 0 || slot >= MaxSdl3Slots)
                {
                    SimpleLogger.Instance.Warning("[WHEELS] No SDL3 device for " + row.ButtonName);
                    continue;
                }

                string name;
                XInputButton button;

                if (di.IsAxis)
                {
                    int[] axes;
                    if (!axesByDevice.TryGetValue(di.JoystickGuid, out axes))
                    {
                        axes = axesByDevice[di.JoystickGuid] = Wheel.GetSdlAxisIndexes(ctl);

                        // Opened with another SDL driver (XInput, HIDAPI) : the axis order can differ
                        if (ctl.Sdl3Controller != null && ctl.Sdl3Controller.IsGamepad)
                            SimpleLogger.Instance.Warning("[WHEELS] " + ctl.Name + " is seen as a gamepad by SDL3, axes may need to be set in TeknoParrotUI.");
                    }

                    // DirectInput axis offsets : 4 bytes per axis (X, Y, Z, Rx, Ry, Rz, sliders)
                    int axis = di.Button / 4;
                    if (axis < 0 || axis >= axes.Length || axes[axis] < 0)
                    {
                        SimpleLogger.Instance.Warning("[WHEELS] Axis of " + row.ButtonName + " not found on the wheel.");
                        continue;
                    }

                    button = CreateSdl3RawButton(SdlControlKind.Axis, axes[axis], di.IsAxisMinus ? -1 : 1, out name);

                    // Pedals use their whole travel by default, the half of it when they share the axis
                    if (combinedPedals.Contains(row))
                        button.SdlAxisFullRange = false;
                }
                else if (di.Button >= 48)
                    button = CreateSdl3RawButton(SdlControlKind.Button, di.Button - 48, 0, out name);
                else
                {
                    int direction = di.PovDirection == 0 ? 1 : di.PovDirection == 9000 ? 2 : di.PovDirection == 18000 ? 4 : 8;
                    button = CreateSdl3RawButton(SdlControlKind.Hat, (di.Button - 32) / 4, direction, out name);
                }

                button.XInputIndex = slot;
                row.XInputButton = button;
                row.BindNameXi = "Input Device " + slot + " " + name;
                row.BindName = row.BindNameXi;
            }
        }

        /// <summary>
        /// Write the bindings of the profile in InputBindings\[profile].json (TeknoParrotUI 2.x only).
        /// </summary>
        private static void SaveInputBindings(GameProfile userProfile)
        {
            if (!IsSdl3UI)
                return;

            string folder = Path.Combine(_sdl3UIPath, "InputBindings");
            string file = Path.Combine(folder, Path.GetFileNameWithoutExtension(userProfile.FileName) + ".json");

            try
            {
                var entries = new JArray();

                foreach (var row in userProfile.JoystickButtons)
                {
                    if (row.XInputButton == null && row.RawInputButton == null)
                        continue;

                    entries.Add(new JObject
                    {
                        { "ButtonName", row.ButtonName },
                        { "InputMapping", row.InputMappingString },
                        { "XInputButton", GetSdl3ButtonJson(row.XInputButton) },
                        { "RawInputButton", GetRawInputButtonJson(row.RawInputButton) },
                        { "BindName", row.BindName },
                        { "BindNameXi", row.BindNameXi },
                        { "BindNameRi", row.BindNameRi }
                    });
                }

                // Voice / text chat keys are only set in TeknoParrotUI : keep them
                var chatButtons = userProfile.JoystickButtons.Where(j => j.InputMappingString != null && j.InputMappingString.StartsWith("Chat")).Select(j => j.ButtonName).ToList();
                if (chatButtons.Count > 0 && File.Exists(file))
                {
                    foreach (var entry in JArray.Parse(File.ReadAllText(file)).OfType<JObject>().Where(e => chatButtons.Contains((string)e["ButtonName"])))
                        entries.Add(entry.DeepClone());
                }

                Directory.CreateDirectory(folder);
                File.WriteAllText(file, entries.ToString(Formatting.Indented));
                SimpleLogger.Instance.Info("[INFO] " + entries.Count + " binding(s) written to " + file);
            }
            catch (Exception ex) { SimpleLogger.Instance.Error("[TeknoParrotGenerator] Unable to write " + file + " : " + ex.Message, ex); }
        }

        private static JToken GetSdl3ButtonJson(XInputButton button)
        {
            if (button == null)
                return JValue.CreateNull();

            var ret = new JObject
            {
                { "IsLeftThumbX", button.IsLeftThumbX },
                { "IsRightThumbX", button.IsRightThumbX },
                { "IsLeftThumbY", button.IsLeftThumbY },
                { "IsRightThumbY", button.IsRightThumbY },
                { "IsAxisMinus", button.IsAxisMinus },
                { "IsLeftTrigger", button.IsLeftTrigger },
                { "IsRightTrigger", button.IsRightTrigger },
                { "ButtonCode", button.ButtonCode },
                { "IsButton", button.IsButton },
                { "ButtonIndex", button.ButtonIndex },
                { "XInputIndex", button.XInputIndex }
            };

            if (button.SdlControl != SdlControlKind.None)
            {
                ret.Add("SdlControl", button.SdlControl.ToString());
                ret.Add("SdlControlIndex", button.SdlControlIndex);
                ret.Add("SdlDirection", button.SdlDirection);

                if (button.SdlAxisFullRange.HasValue)
                    ret.Add("SdlAxisFullRange", button.SdlAxisFullRange.Value);
            }

            return ret;
        }

        private static JToken GetRawInputButtonJson(RawInputButton button)
        {
            if (button == null)
                return JValue.CreateNull();

            return new JObject
            {
                { "DevicePath", button.DevicePath },
                { "DeviceType", button.DeviceType.ToString() },
                { "MouseButton", button.MouseButton.ToString() },
                { "KeyboardKey", (int)button.KeyboardKey }
            };
        }
    }
}
