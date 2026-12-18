using EmulatorLauncher.Common.EmulationStation;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using static EmulatorLauncher.Common.SDL;

namespace EmulatorLauncher.Common.Joysticks
{
    // Controllers known by SDL2 & Retroarch
    public class SdlGameController
    {
        static SdlGameController()
        {
            try
            {
                string callerName = new System.Diagnostics.StackTrace().GetFrame(1).GetMethod().Name;
                if (callerName == "ReloadWithHints")
                    return;
            }
            catch { }

            ReloadWithHints(null);
        }

        public static void ReloadWithHints(string hints)
        {
            _joyInfos = new StringBuilder();
            _controllersByGuid = new Dictionary<Guid, SdlGameController>();
            _controllersByPath = new Dictionary<string, SdlGameController>(StringComparer.InvariantCultureIgnoreCase);

            if (hints != null)
            {
                foreach (var hint in hints.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var keyValue = hint.Split(new char[] { '=' });
                    if (keyValue.Length == 2)
                        SDL.SDL_SetHint(keyValue[0].Trim(), keyValue[1].Trim());
                }
            }

            SDL.SDL_Init(SDL.SDL_INIT_JOYSTICK);
            SDL.SDL_InitSubSystem(SDL.SDL_INIT_JOYSTICK);
            
            int numJoysticks = SDL.SDL_NumJoysticks();
            SimpleLogger.Instance.Info("[SdlGameController] " + numJoysticks + " SDL controller(s) connected");

            var ver = SDL.Version;

            for (int i = 0; i < numJoysticks; i++)
            {
                var guid = SDL.SDL_JoystickGetDeviceGUID(i);
                var name = SDL.SDL_GameControllerNameForIndex(i);

                if (string.IsNullOrEmpty(name))
                    continue;

                SdlGameController ctl = new SdlGameController();
                ctl.Index = i;
                ctl.Guid = new SdlJoystickGuid(guid);
                ctl.Name = name;

                var oldGuid = ctl.Guid.ConvertSdlGuid(ctl.Name, SdlVersion.SDL2_0_X);
                var newGuid = ctl.Guid.ConvertSdlGuid(ctl.Name, SdlVersion.SDL2_26);

                string hidpath = SDL.SDL_JoystickPathForIndex(i);
                if (!string.IsNullOrEmpty(hidpath))
                {
                    _controllersByPath[hidpath] = ctl;

                    ctl.Path = InputDevices.GetInputDeviceParent(hidpath);
                    _controllersByPath[ctl.Path] = ctl;

                    var shortenPath = InputDevices.ShortenDevicePath(ctl.Path);
                    if (shortenPath != ctl.Path)
                        _controllersByPath[shortenPath] = ctl;
                }

                _controllersByPath[i.ToString().PadLeft(4, '0') + "@" + ctl.Guid.ToString()] = ctl;

                if (ctl.Guid != oldGuid)
                    _controllersByPath[i.ToString().PadLeft(4, '0') + "@" + oldGuid.ToString()] = ctl;

                if (ctl.Guid != newGuid)
                    _controllersByPath[i.ToString().PadLeft(4, '0') + "@" + newGuid.ToString()] = ctl;

                _joyInfos.AppendLine(ctl.Index + " -> " + ctl.ToString());

                if (SDL.SDL_IsGameController(i) != SDL.SDL_bool.SDL_TRUE)
                {
                    SimpleLogger.Instance.Info("[SdlGameController] Loading Unknown SDL controller mapping : " + i + " => " + ctl.ToString());
                    continue;
                }
                else
                    SimpleLogger.Instance.Info("[SdlGameController] Loading SDL controller mapping : " + i + " => " + ctl.ToString());
                
                var mappingString = SDL.SDL_GameControllerMappingForDeviceIndex(i);
                if (!string.IsNullOrEmpty(mappingString))
                {
                    string[] mapArray = mappingString.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    if (mapArray.Length > 2)
                    {
                        ctl.Mapping = ExtractMapping(mapArray.Skip(2));
                        ctl.SdlBinding = mappingString;
                    }
                }

                if (_controllersByGuid.ContainsKey(ctl.Guid))
                    continue;

                _controllersByGuid[ctl.Guid] = ctl;

                if (ctl.Guid != oldGuid)
                    _controllersByGuid[oldGuid] = ctl;
                
                if (ctl.Guid != newGuid)
                    _controllersByGuid[newGuid] = ctl;
            }

            // Add all other mappings ( Debug without physical controller )
            for (int i = 0; i < SDL.SDL_GameControllerNumMappings(); i++)
            {
                var mappingString = SDL.SDL_GameControllerMappingForIndex(i);

                string[] mapArray = mappingString.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToArray();
                if (mapArray.Length == 0)
                    continue;

                SdlGameController ctl = new SdlGameController();
                ctl.Guid = new SdlJoystickGuid(mapArray[0].FromSdlGuidString());
                if (_controllersByGuid.ContainsKey(ctl.Guid))
                    continue;

                ctl.Name = mapArray[1];
                ctl.Mapping = ExtractMapping(mapArray.Skip(2));
                ctl.SdlBinding = mappingString;

                _controllersByGuid[ctl.Guid] = ctl;

                var oldGuid = ctl.Guid.ConvertSdlGuid(ctl.Name, SdlVersion.SDL2_0_X);
                var newGuid = ctl.Guid.ConvertSdlGuid(ctl.Name, SdlVersion.SDL2_26);

                if (ctl.Guid != oldGuid)
                    _controllersByGuid[oldGuid] = ctl;

                if (ctl.Guid != newGuid)
                    _controllersByGuid[newGuid] = ctl;
            }
            
            SDL.SDL_QuitSubSystem(SDL.SDL_INIT_JOYSTICK);
            SDL.SDL_Quit();
        }

        public static string JoysticksInformation
        {
            get
            {
                return _joyInfos.ToString();
            }
        }

        public SdlGameController()
        {
            Mapping = new SdlControllerMapping[] { };
        }

        private static SdlControllerMapping[] ExtractMapping(IEnumerable<string> mapArray)
        {
            var sdlMapping = new List<SdlControllerMapping>();

            foreach (var tt in mapArray)
            {
                var map = tt.Split(new char[] { ':' });
                if (map.Length != 2)
                    continue;

                var sm = new SdlControllerMapping();

                char half_axis_output = ' ';

                string name = map[0];
                if (name.Length > 0 && (name[0] == '+' || name[0] == '-'))
                {
                    half_axis_output = name[0];
                    name = name.Substring(1);
                }

                if (half_axis_output == '+')
                {
                    sm.AxisMin = 0;
                    sm.AxisMax = 32767;
                }
                else if (half_axis_output == '-')
                {
                    sm.AxisMin = 0;
                    sm.AxisMax = -32768;
                }
                else
                {
                    sm.AxisMin = -32768;
                    sm.AxisMax = 32767;
                }

                sm.Button = SDL_CONTROLLER_BUTTON.INVALID;
                sm.Axis = SDL_CONTROLLER_AXIS.INVALID;

                switch (map[0])
                {
                    // Buttons
                    case "a": sm.Button = SDL_CONTROLLER_BUTTON.A; break;
                    case "b": sm.Button = SDL_CONTROLLER_BUTTON.B; break;
                    case "back": sm.Button = SDL_CONTROLLER_BUTTON.BACK; break;
                    case "dpdown": sm.Button = SDL_CONTROLLER_BUTTON.DPAD_DOWN; break;
                    case "dpleft": sm.Button = SDL_CONTROLLER_BUTTON.DPAD_LEFT; break;
                    case "dpright": sm.Button = SDL_CONTROLLER_BUTTON.DPAD_RIGHT; break;
                    case "dpup": sm.Button = SDL_CONTROLLER_BUTTON.DPAD_UP; break;
                    case "leftshoulder": sm.Button = SDL_CONTROLLER_BUTTON.LEFTSHOULDER; break;
                    case "rightstick": sm.Button = SDL_CONTROLLER_BUTTON.RIGHTSTICK; break;
                    case "leftstick": sm.Button = SDL_CONTROLLER_BUTTON.LEFTSTICK; break;
                    case "rightshoulder": sm.Button = SDL_CONTROLLER_BUTTON.RIGHTSHOULDER; break;
                    case "start": sm.Button = SDL_CONTROLLER_BUTTON.START; break;
                    case "x": sm.Button = SDL_CONTROLLER_BUTTON.X; break;
                    case "y": sm.Button = SDL_CONTROLLER_BUTTON.Y; break;
                    case "guide": sm.Button = SDL_CONTROLLER_BUTTON.GUIDE; break;

                    // Axis
                    case "lefttrigger": sm.Axis = SDL_CONTROLLER_AXIS.TRIGGERLEFT; break;
                    case "righttrigger": sm.Axis = SDL_CONTROLLER_AXIS.TRIGGERRIGHT; break;
                    case "leftx": sm.Axis = SDL_CONTROLLER_AXIS.LEFTX; break;
                    case "lefty": sm.Axis = SDL_CONTROLLER_AXIS.LEFTY; break;
                    case "rightx": sm.Axis = SDL_CONTROLLER_AXIS.RIGHTX; break;
                    case "righty": sm.Axis = SDL_CONTROLLER_AXIS.RIGHTY; break;

                    default:
                        continue;
                }

                Input cfg = new Input();

                if (map[1].StartsWith("b"))
                {
                    cfg.Type = "button";
                    cfg.Id = map[1].Substring(1).ToInteger();
                    cfg.Value = 1;
                }
                else if (map[1].StartsWith("a"))
                {
                    cfg.Type = "axis";
                    cfg.Id = map[1].Substring(1).ToInteger();
                    cfg.Value = 1;
                }
                else if (map[1].StartsWith("+a"))
                {
                    cfg.Type = "axis";
                    cfg.Id = map[1].Substring(2).ToInteger();
                    cfg.Value = 1;
                }
                else if (map[1].StartsWith("-a"))
                {
                    cfg.Type = "axis";
                    cfg.Id = map[1].Substring(2).ToInteger();
                    cfg.Value = -1;
                }
                else if (map[1].StartsWith("h"))
                {
                    var hatIds = map[1].Substring(1).Split(new char[] { '.' }).Select(v => v.ToInteger()).ToArray();
                    if (hatIds.Length > 1)
                    {
                        cfg.Type = "hat";
                        cfg.Id = hatIds[0];
                        cfg.Value = hatIds[1];
                    }
                }
                else
                    continue;

                sm.Input = cfg;
                sdlMapping.Add(sm);
            }

            return sdlMapping.ToArray();
        }
        
        public static SdlGameController GetGameController(Guid guid)
        {
            SdlGameController ctrl;
            if (_controllersByGuid.TryGetValue(guid, out ctrl))
                return ctrl;

            var oldGuid = new SdlJoystickGuid(guid).ConvertSdlGuid("", SdlVersion.SDL2_0_X);
            if (guid != oldGuid.ToGuid())
            {
                if (_controllersByGuid.TryGetValue(oldGuid, out ctrl))
                    return ctrl;
            }

            return null;
        }
        /*
        public static int GetControllerIndex(Controller ctrl)
        {
            var sdlDev = SdlGameController.GetGameControllerByPath(ctrl.DevicePath);
            return sdlDev != null ? sdlDev.Index : ctrl.DeviceIndex;
        }
        */
        public static SdlGameController GetGameControllerByPath(string path)
        {
            SdlGameController ctrl;

            if (_controllersByPath.TryGetValue(path, out ctrl))
                return ctrl;

            if (_controllersByPath.TryGetValue(InputDevices.ShortenDevicePath(path), out ctrl))
                return ctrl;            

            return null;
        }

        public static SdlGameController GetGameController(string name)
        {
            return _controllersByGuid.Values.Where(c => c.Name == name).FirstOrDefault();
        }

        public override string ToString()
        {
            if (!string.IsNullOrEmpty(Path))
                return Guid + ", " + Name + ", " + Path;

            return Guid + ", " + Name;
        }

        static Dictionary<Guid, SdlGameController> _controllersByGuid;
        static Dictionary<string, SdlGameController> _controllersByPath;
        static StringBuilder _joyInfos = new StringBuilder();

        public int Index { get; set; }
        public SdlJoystickGuid Guid { get; set; }
        public string Name { get; set; }
        public SdlControllerMapping[] Mapping { get; set; }
        public string SdlBinding { get; set; }
        public string Path { get; set; }
    }

    public class SdlControllerMapping
    {
        public SDL_CONTROLLER_BUTTON Button { get; set; }
        public SDL_CONTROLLER_AXIS Axis { get; set; }

        public int AxisMin { get; set; }
        public int AxisMax { get; set; }

        public Input Input { get; set; }

        public override string ToString()
        {
            if (Button == SDL_CONTROLLER_BUTTON.INVALID)
                return Axis.ToString() + " => " + Input.ToString();

            return Button.ToString() + "  => " + Input.ToString();
        }
    }

    public enum SDL_CONTROLLER_BUTTON
    {
        INVALID = -1,

        A = 0,
        B = 1,
        X = 2,
        Y = 3,
        BACK = 4,
        GUIDE = 5,
        START = 6,
        LEFTSTICK = 7,
        RIGHTSTICK = 8,
        LEFTSHOULDER = 9,
        RIGHTSHOULDER = 10,
        DPAD_UP = 11,
        DPAD_DOWN = 12,
        DPAD_LEFT = 13,
        DPAD_RIGHT = 14
    };

    public enum SDL_CONTROLLER_AXIS
    {
        INVALID = -1,

        LEFTX = 0,
        LEFTY = 1,
        RIGHTX = 2,
        RIGHTY = 3,
        TRIGGERLEFT = 4,
        TRIGGERRIGHT = 5
    }


    public class Sdl3GameController
    {
        [StructLayout(LayoutKind.Sequential, Size = 16)]
        public struct SdlJoystickGuid
        {
        }

        public int EnumerationIndex { get; set; }
        public int Index { get; set; }
        public int InstanceID { get; set; }
        public SdlJoystickGuid Guid { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public string RawPath { get; set; }
        public string Serial { get; set; }
        public bool IsGamepad { get; set; }
        public ushort VendorId { get; set; }
        public ushort ProductId { get; set; }
        public int PlayerSlot { get; set; } = -1;
        public int GamePadIndex { get; set; } = -1;
        public SdlJoystickType JoystickType { get; set; }
        public bool IsWheel { get { return JoystickType == SdlJoystickType.Wheel; } }
        public bool IsController { get; set; } = true;  // false: keyboard/mouse extra interface, touchpad, too few buttons

        private const string SDL3_DLL = "SDL3.dll";

        public const uint SDL_INIT_GAMECONTROLLER = 0x00002000;
        public const uint SDL_INIT_JOYSTICK = 0x00000200;

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SDL_InitSubSystem(uint flags);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_QuitSubSystem(uint flags);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SDL_SetHint(string name, string value);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetJoysticks(out int num_joysticks);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetGamepads(out int num_joysticks);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetJoystickNameForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetGamepadPlayerIndexForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetJoystickPlayerIndexForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetGamepadPlayerIndex(IntPtr gamepad);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetJoystickPathForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern ushort SDL_GetJoystickVendorForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern ushort SDL_GetJoystickProductForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_free(IntPtr ptr);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern SdlJoystickGuid SDL_GetJoystickGUIDForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_GUIDToString(
            SdlJoystickGuid guid,
            StringBuilder pszGUID,
            int cbGUID
        );

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_OpenGamepad(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_CloseGamepad(IntPtr gamepad);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetGamepadSerial(IntPtr gamepad);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SDL_IsGamepad(int instance_id);

        // The returned string is freed with SDL_free
        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_GetGamepadMappingForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetJoystickTypeForID(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SDL_OpenJoystick(int instance_id);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_CloseJoystick(IntPtr joystick);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetNumJoystickButtons(IntPtr joystick);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetNumJoystickAxes(IntPtr joystick);

        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetNumJoystickHats(IntPtr joystick);

        // SDL3 one (the static SDL class binds SDL2.dll)
        [DllImport(SDL3_DLL, CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_PumpEvents();

        // Joysticks without gamepad mapping that are not controllers (same rule as xbased)
        private static readonly string[] _notControllerWords = { "keyboard", "mouse", "system control", "consumer control", "touchpad", "trackpad", "wacom", "stylus" };

        private static bool IsNotAController(int instance_id, string name)
        {
            string lowerName = (name ?? string.Empty).ToLowerInvariant();
            if (_notControllerWords.Any(w => lowerName.Contains(w)))
                return true;

            IntPtr joystick = SDL_OpenJoystick(instance_id);
            if (joystick == IntPtr.Zero)
                return true;

            int buttons = SDL_GetNumJoystickButtons(joystick);
            int axes = SDL_GetNumJoystickAxes(joystick);
            int hats = SDL_GetNumJoystickHats(joystick);
            SDL_CloseJoystick(joystick);

            // Dance mats and arcade panels have their directions as buttons (8 and more)
            return buttons < 4 || (axes < 2 && hats < 1 && buttons < 8);
        }

        private static List<Sdl3GameController> _controllers;
        private static Sdl3HintProfile _hintProfile = Sdl3HintProfile.RetroBat;
        private static string _emulatorExe;
        private static Version _emulatorSdlVersion;
        private static bool _emulatorSdlVersionKnown;

        public static List<Sdl3GameController> GetControllers()
        {
            if (_controllers == null)
            {
                List<Sdl3GameController> list;
                if (ListJoysticks(out list))
                    _controllers = list;
                else
                    _controllers = new List<Sdl3GameController>();

                AssignPlayerSlots(_controllers);

                SimpleLogger.Instance.Info("[Sdl3GameController] " + _controllers.Count + " SDL3 controller(s) enumerated");
            }

            return _controllers;
        }

        private static void AssignPlayerSlots(List<Sdl3GameController> controllers)
        {
            var used = new HashSet<int>();

            foreach (var c in controllers.OrderBy(ct => ct.EnumerationIndex))
            {
                int slot;

                if (c.Index >= 0 && !used.Contains(c.Index))
                    slot = c.Index;
                else
                {
                    slot = 0;
                    while (used.Contains(slot))
                        slot++;
                }

                c.PlayerSlot = slot;
                used.Add(slot);
            }
        }

        public string GuidString
        {
            get
            {
                StringBuilder sb = new StringBuilder(33); // 32 chars + null
                SDL_GUIDToString(Guid, sb, sb.Capacity);
                return sb.ToString();
            }
        }

        #region Raw inputs
        // RetroBat controller positions (yml) and SDL names to SDL gamepad elements, with the half of a stick axis (-1 left / up, +1 right / down, 0 whole)
        private static readonly Dictionary<string, KeyValuePair<string, int>> _gamepadElements = new Dictionary<string, KeyValuePair<string, int>>(StringComparer.InvariantCultureIgnoreCase)
        {
            { "south", Element("a") }, { "east", Element("b") }, { "west", Element("x") }, { "north", Element("y") },
            { "l1", Element("leftshoulder") }, { "r1", Element("rightshoulder") }, { "l2", Element("lefttrigger") }, { "r2", Element("righttrigger") },
            { "l3", Element("leftstick") }, { "r3", Element("rightstick") }, { "select", Element("back") }, { "start", Element("start") }, { "guide", Element("guide") },
            { "leftshoulder", Element("leftshoulder") }, { "rightshoulder", Element("rightshoulder") },
            { "lefttrigger", Element("lefttrigger") }, { "righttrigger", Element("righttrigger") },
            { "leftstick", Element("leftstick") }, { "rightstick", Element("rightstick") }, { "back", Element("back") },
            { "up", Element("dpup") }, { "down", Element("dpdown") }, { "left", Element("dpleft") }, { "right", Element("dpright") },
            { "dpup", Element("dpup") }, { "dpdown", Element("dpdown") }, { "dpleft", Element("dpleft") }, { "dpright", Element("dpright") },
            { "leftx", Element("leftx") }, { "lefty", Element("lefty") }, { "rightx", Element("rightx") }, { "righty", Element("righty") },
            { "leftx-left", Element("leftx", -1) }, { "leftx-right", Element("leftx", 1) }, { "lefty-up", Element("lefty", -1) }, { "lefty-down", Element("lefty", 1) },
            { "rightx-left", Element("rightx", -1) }, { "rightx-right", Element("rightx", 1) }, { "righty-up", Element("righty", -1) }, { "righty-down", Element("righty", 1) }
        };

        private static KeyValuePair<string, int> Element(string name, int half = 0)
        {
            return new KeyValuePair<string, int>(name, half);
        }

        /// <summary>
        /// SDL3 mapping of the gamepad, without its GUID and name ("a:b0,b:b1,leftx:a0,dpup:h0.1..."). Null for a joystick.
        /// </summary>
        public string Mapping { get; set; }

        private Dictionary<string, string> _bindings;

        private Dictionary<string, string> GetBindings()
        {
            if (_bindings != null || string.IsNullOrEmpty(Mapping))
                return _bindings;

            _bindings = new Dictionary<string, string>(StringComparer.InvariantCultureIgnoreCase);

            // "<guid>,<name>,a:b0,b:b1,...,platform:Windows,"
            foreach (string item in Mapping.Split(',').Skip(2))
            {
                int sep = item.IndexOf(':');
                if (sep > 0 && sep < item.Length - 1)
                    _bindings[item.Substring(0, sep).Trim()] = item.Substring(sep + 1).Trim();
            }

            return _bindings;
        }

        /// <summary>
        /// Raw joystick input of a controller position (south, l2, leftx, lefty-up...) for the SDL3 driver of this gamepad, read from its SDL3 mapping.
        /// Same conventions as es_input.cfg : button Id from 0, hat Id + direction mask (1 up, 2 right, 4 down, 8 left),
        /// axis Id + the side that is pressed (whole stick axes : -1 when left / up is the negative side, +1 when inverted).
        /// Null when the position is unknown, not mapped, or for a joystick (no SDL3 mapping).
        /// </summary>
        public Input GetRawInput(string position)
        {
            KeyValuePair<string, int> element;
            if (string.IsNullOrEmpty(position) || !_gamepadElements.TryGetValue(position, out element))
                return null;

            var bindings = GetBindings();
            if (bindings == null)
                return null;

            int half = element.Value;
            string raw;

            // A half of a stick can be mapped on its own ("-leftx:b13"), the raw input is then the pressed one
            if (half != 0 && bindings.TryGetValue((half < 0 ? "-" : "+") + element.Key, out raw))
                half = 0;
            else if (!bindings.TryGetValue(element.Key, out raw))
                return null;

            return ParseRawInput(raw, element.Key, half);
        }

        private static Input ParseRawInput(string raw, string element, int half)
        {
            if (string.IsNullOrEmpty(raw))
                return null;

            bool inverted = raw.EndsWith("~");
            if (inverted)
                raw = raw.Substring(0, raw.Length - 1);

            int sign = 0;
            if (raw.StartsWith("+"))
            {
                sign = 1;
                raw = raw.Substring(1);
            }
            else if (raw.StartsWith("-"))
            {
                sign = -1;
                raw = raw.Substring(1);
            }

            if (raw.Length < 2)
                return null;

            int id;

            switch (raw[0])
            {
                case 'b':
                    if (!int.TryParse(raw.Substring(1), out id))
                        return null;
                    return new Input() { Type = "button", Id = id, Value = 1 };

                case 'h':
                    // h<hat>.<mask>
                    int dot = raw.IndexOf('.');
                    int mask;
                    if (dot < 2 || !int.TryParse(raw.Substring(1, dot - 1), out id) || !int.TryParse(raw.Substring(dot + 1), out mask))
                        return null;
                    return new Input() { Type = "hat", Id = id, Value = mask };

                case 'a':
                    if (!int.TryParse(raw.Substring(1), out id))
                        return null;

                    int side;
                    if (sign != 0)
                        side = sign;                    // half of the raw axis
                    else if (half != 0)
                        side = half;                    // half of a stick
                    else if (element.EndsWith("trigger"))
                        side = 1;                       // a trigger is pressed toward the positive side
                    else
                        side = -1;                      // whole stick : left / up on the negative side

                    if (inverted)
                        side = -side;

                    return new Input() { Type = "axis", Id = id, Value = side };
            }

            return null;
        }
        #endregion

        /// <summary>
        /// SDL 3.4 moved some controllers to new backends (HIDAPI 8BitDo, Flydigi, SInput, ZUIKI, Switch 2, GIP, GameInput raw instruments),
        /// which changes their GUID, name and enumeration order. Disabling them keeps the SDL 3.2 view of these devices,
        /// matching emulators that still ship SDL 3.2. A disabled HIDAPI driver leaves the device to XInput/DirectInput.
        /// SDL versions that do not know a hint ignore it.
        /// </summary>
        private static void DisableSdl34Drivers()
        {
            SDL_SetHint("SDL_JOYSTICK_HIDAPI_8BITDO", "0");
            SDL_SetHint("SDL_JOYSTICK_HIDAPI_FLYDIGI", "0");
            SDL_SetHint("SDL_JOYSTICK_HIDAPI_SINPUT", "0");
            SDL_SetHint("SDL_JOYSTICK_HIDAPI_ZUIKI", "0");
            SDL_SetHint("SDL_JOYSTICK_HIDAPI_SWITCH2", "0");
            SDL_SetHint("SDL_JOYSTICK_HIDAPI_GIP", "0");
            SDL_SetHint("SDL_JOYSTICK_HIDAPI_GAMESIR", "0"); // SDL 3.5
            SDL_SetHint("SDL_JOYSTICK_GAMEINPUT_RAW", "0");
            // LG4FF (3.4) is already disabled by default on Windows, STEAM_TRITON follows the STEAM hint (off)
        }


        public static bool ListJoysticks(out List<Sdl3GameController> controllers)
        {
            controllers = new List<Sdl3GameController>();
            try
            {
                switch (_hintProfile)
                {
                    case Sdl3HintProfile.Sdl3Default:
                        // (HIDAPI=1, RAWINPUT=0, ENHANCED_REPORTS=1, COMBINE_JOY_CONS=1),
                        break;

                    case Sdl3HintProfile.NoHidapi:
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI", "0");
                        break;

                    case Sdl3HintProfile.OpenGoal:
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS3_SIXAXIS_DRIVER", "1");
                        break;

                    case Sdl3HintProfile.Sdl3DefaultPs3:
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS3", "1");
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS3_SIXAXIS_DRIVER", "1");
                        break;

                    case Sdl3HintProfile.RetroBatSeparateJoyCons:
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI", "1");
                        SDL_SetHint("SDL_JOYSTICK_RAWINPUT", "1");
                        SDL_SetHint("SDL_JOYSTICK_ENHANCED_REPORTS", "0");
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI_COMBINE_JOY_CONS", "0");
                        break;

                    case Sdl3HintProfile.Legacy:
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI", "0");
                        SDL_SetHint("SDL_JOYSTICK_RAWINPUT", "0");
                        SDL_SetHint("SDL_JOYSTICK_ENHANCED_REPORTS", "0");
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI_COMBINE_JOY_CONS", "1");
                        break;

                    default:
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI", "1");
                        SDL_SetHint("SDL_JOYSTICK_RAWINPUT", "1");
                        SDL_SetHint("SDL_JOYSTICK_ENHANCED_REPORTS", "0");
                        SDL_SetHint("SDL_JOYSTICK_HIDAPI_COMBINE_JOY_CONS", "1");
                        break;
                }

                // Mirror the emulator's SDL generation: a newer SDL3.dll can still give the older view of the devices
                var emulatorSdlVersion = EmulatorSdlVersion;
                bool disable34 = ShouldDisableSdl34Drivers();
                SimpleLogger.Instance.Info("[Sdl3GameController] Profile " + _hintProfile + ", emulator SDL " + (emulatorSdlVersion != null ? emulatorSdlVersion.ToString() : "unknown") + ", SDL 3.4 drivers " + (disable34 ? "disabled" : "enabled"));

                if (disable34)
                    DisableSdl34Drivers();
                else if (emulatorSdlVersion != null && emulatorSdlVersion < new Version(3, 5))
                    SDL_SetHint("SDL_JOYSTICK_HIDAPI_GAMESIR", "0"); // driver added in SDL 3.5, ignored by older DLLs

                if (!SDL_InitSubSystem(SDL_INIT_GAMECONTROLLER))
                    return false;

                // Windows enumerates joysticks asynchronously after init: RawInput and
                // especially Bluetooth HIDAPI devices arrive as device-added events.
                // Querying immediately can return an empty or partial list.
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    SDL_PumpEvents();

                    SDL_GetJoysticks(out int probe);
                    if (probe > 0)
                        break;

                    Thread.Sleep(50);
                }

                int num_joysticks;
                IntPtr joysticksPtr = SDL_GetJoysticks(out num_joysticks);

                if (joysticksPtr != IntPtr.Zero)
                {
                    if (num_joysticks > 0)
                    {
                        int[] joystickIDs = new int[num_joysticks];
                        Marshal.Copy(joysticksPtr, joystickIDs, 0, num_joysticks);

                        for (int i = 0; i < num_joysticks; i++)
                        {
                            int instance_id = joystickIDs[i];

                            string name = Marshal.PtrToStringAnsi(SDL_GetJoystickNameForID(instance_id)) ?? "Unknown";
                            string path = Marshal.PtrToStringAnsi(SDL_GetJoystickPathForID(instance_id)) ?? "Unknown";

                            int index = SDL_GetGamepadPlayerIndexForID(instance_id);
                            int gamePadIndex = -1;

                            ushort vendorID = SDL_GetJoystickVendorForID(instance_id);
                            ushort productID = SDL_GetJoystickProductForID(instance_id);
                            bool isGamepad = SDL_IsGamepad(instance_id);
                            var joystickType = (SdlJoystickType)SDL_GetJoystickTypeForID(instance_id);
                            bool isController = isGamepad || joystickType == SdlJoystickType.Wheel || !IsNotAController(instance_id, name);
                            if (!isController)
                                SimpleLogger.Instance.Info("[Sdl3GameController] Not a controller: " + name);

                            // Raw inputs of the gamepad elements for the SDL3 driver of the device ("a:b0,leftx:a0,dpup:h0.1...")
                            string mapping = null;
                            if (isGamepad)
                            {
                                IntPtr mappingPtr = SDL_GetGamepadMappingForID(instance_id);
                                if (mappingPtr != IntPtr.Zero)
                                {
                                    mapping = Marshal.PtrToStringAnsi(mappingPtr);
                                    SDL_free(mappingPtr);
                                }
                            }

                            string serial = "Unknown";
                            IntPtr pad = SDL_OpenGamepad(instance_id);
                            if (pad != IntPtr.Zero)
                            {
                                IntPtr serialPtr = SDL_GetGamepadSerial(pad);
                                if (serialPtr != IntPtr.Zero)
                                    serial = Marshal.PtrToStringAnsi(serialPtr) ?? "Unknown";

                                int openIndex = SDL_GetGamepadPlayerIndex(pad);
                                if (openIndex >= 0)
                                    gamePadIndex = openIndex;

                                SDL_CloseGamepad(pad);
                            }

                            try
                            {
                                var guid = SDL_GetJoystickGUIDForID(instance_id);

                                controllers.Add(new Sdl3GameController
                                {
                                    EnumerationIndex = i,
                                    Index = index,
                                    Name = name,
                                    Path = path,
                                    InstanceID = instance_id,
                                    Serial = serial,
                                    Guid = guid,
                                    IsGamepad = isGamepad,
                                    VendorId = vendorID,
                                    ProductId = productID,
                                    GamePadIndex = gamePadIndex,
                                    Mapping = mapping,
                                    JoystickType = joystickType,
                                    IsController = isController,
                                });
                            }
                            catch
                            {
                                controllers.Add(new Sdl3GameController
                                {
                                    EnumerationIndex = i,
                                    Index = index,
                                    Name = name,
                                    Path = path,
                                    InstanceID = instance_id,
                                    Serial = serial,
                                    IsGamepad = isGamepad,
                                    VendorId = vendorID,
                                    ProductId = productID,
                                    GamePadIndex = gamePadIndex,
                                    Mapping = mapping,
                                    JoystickType = joystickType,
                                    IsController = isController,
                                });
                            }
                        }
                    }
                    SDL_free(joysticksPtr);
                }

                SDL_QuitSubSystem(SDL_INIT_GAMECONTROLLER);

                return controllers.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Controls whether RetroBat's own joystick hints are applied when enumerating.
        /// Emulators that use plain SDL3 defaults (e.g. JGenesis) need this off, otherwise
        /// their device list — and therefore their gamepad indices — will not match ours.
        /// Must be called before any SDL3 controller is resolved.
        /// </summary>
        public static void SetEnumerationHints(Sdl3HintProfile profile)
        {
            if (_controllers != null)
            {
                SimpleLogger.Instance.Warning("[Sdl3GameController] Enumeration hints changed after controllers were enumerated - ignored.");
                return;
            }
            _hintProfile = profile;
        }

        /// <summary>
        /// Executable of the emulator, whose SDL3 version (see SdlJoystickGuidManager.GetEmulatorSdl3Version) is read
        /// only when SDL3 controllers are actually enumerated. Below 3.4, the HIDAPI drivers added in 3.4 are disabled
        /// so devices get the SDL 3.2 GUID and path. Must be called before any SDL3 controller is resolved.
        /// </summary>
        public static void SetEmulatorExecutable(string exe)
        {
            if (_controllers != null)
            {
                SimpleLogger.Instance.Warning("[Sdl3GameController] Emulator executable set after controllers were enumerated - ignored.");
                return;
            }
            _emulatorExe = exe;
            _emulatorSdlVersionKnown = false;
        }

        /// <summary>
        /// SDL3 version linked by the emulator, resolved once on first use. Null keeps the profile behavior.
        /// </summary>
        private static Version EmulatorSdlVersion
        {
            get
            {
                if (!_emulatorSdlVersionKnown)
                {
                    _emulatorSdlVersionKnown = true;
                    _emulatorSdlVersion = string.IsNullOrEmpty(_emulatorExe) ? null : SdlJoystickGuidManager.GetEmulatorSdl3Version(_emulatorExe);
                }
                return _emulatorSdlVersion;
            }
        }

        private static bool ShouldDisableSdl34Drivers()
        {
            var emulatorSdlVersion = EmulatorSdlVersion;
            if (emulatorSdlVersion != null)
                return emulatorSdlVersion < new Version(3, 4);

            // Unknown emulator version: historical behavior of each profile
            return _hintProfile == Sdl3HintProfile.RetroBat || _hintProfile == Sdl3HintProfile.RetroBatSeparateJoyCons || _hintProfile == Sdl3HintProfile.Legacy;
        }

        // SDL_JoystickType (SDL3)
        public enum SdlJoystickType
        {
            Unknown,
            Gamepad,
            Wheel,
            ArcadeStick,
            FlightStick,
            DancePad,
            Guitar,
            DrumKit,
            ArcadePad,
            Throttle
        }

        public enum Sdl3HintProfile
        {
            Sdl3Default,    // HIDAPI=1, RAWINPUT=0, ENHANCED_REPORTS=1, COMBINE_JOY_CONS=1
            RetroBat,       // HIDAPI=1, RAWINPUT=1, ENHANCED_REPORTS=0, COMBINE_JOY_CONS=1
            Legacy,         // HIDAPI=0, RAWINPUT=0, ENHANCED_REPORTS=0, COMBINE_JOY_CONS=1
            OpenGoal,       // SDL3 default + HIDAPI PS3 SIXAXIS driver (OpenGOAL gk.exe)
            NoHidapi,       // HIDAPI=0, RAWINPUT=0, ENHANCED_REPORTS=1, COMBINE_JOY_CONS=1
            Sdl3DefaultPs3, // SDL3 default + HIDAPI PS3 and PS3 SIXAXIS drivers (xbased)
            RetroBatSeparateJoyCons // RetroBat with COMBINE_JOY_CONS=0 (Ryujinx pairs the Joy-Cons itself)
        }
    }
}
