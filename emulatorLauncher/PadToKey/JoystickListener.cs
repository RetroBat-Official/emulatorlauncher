using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Management;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common;

namespace EmulatorLauncher.PadToKeyboard
{    
    class KeyboardListener : IDisposable
    {
        public const int VK_F12 = 0x7B;
        private const int VK_CONTROL = 0x11;

        public event Action _keyPressed;

        private Thread _thread;
        private volatile bool _running = true;
        private bool _isKeyDown;

        private int _vkKey;
        private int _vkCtrl = 0;

        public KeyboardListener(Controller keyboardSettings, Action keyPressed)
        {
            var bButton = keyboardSettings?.Config[InputKey.b];
            _vkKey = bButton == null ? VK_F12 : SDL2ToVk.SdlKeycodeToVk((int)bButton.Id);

            var hotKey = keyboardSettings?.Config[InputKey.hotkey];
            _vkCtrl = hotKey == null ? VK_CONTROL : SDL2ToVk.SdlKeycodeToVk((int)hotKey.Id);

             _keyPressed = keyPressed;

            _thread = new Thread(KeyboardLoop) { IsBackground = true, Name = "KeyboardListener" };
            _thread.Start();
        }

        public KeyboardListener(int virtualKey, bool ctrl, Action keyPressed)
        {
            _vkKey = virtualKey;
            _keyPressed = keyPressed;
            _vkCtrl = ctrl ? VK_CONTROL : 0;

            _thread = new Thread(KeyboardLoop) { IsBackground = true, Name = "KeyboardListener" };
            _thread.Start();
        }

        private void KeyboardLoop()
        {
            while (_running)
            {
                bool isDown = (GetAsyncKeyState(_vkKey) & 0x8000) != 0;
                bool ctrlDown = _vkCtrl != 0 ? (GetAsyncKeyState(_vkCtrl) & 0x8000) != 0 : true;

                if (ctrlDown && isDown && !_isKeyDown)
                {
                    _isKeyDown = true;
                    _keyPressed?.Invoke();
                }
                else if (!isDown)
                {
                    _isKeyDown = false;
                }

                Thread.Sleep(40);
            }
        }

        public void Dispose()
        {
            _running = false;

            if (!_thread.Join(1000))
                _thread.Abort();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
    }

    class JoystickListener : IDisposable
    {
        private volatile bool _processKilled;
        public bool ProcessKilled { get { return _processKilled; } private set { _processKilled = value; } }

        private PadToKey _mapping;
        private Controller[] _inputList;

        private AutoResetEvent _waitHandle;
        private Thread _thread;

        private HashSet<PadToKeyInput> _pressedKeys = new HashSet<PadToKeyInput>();

        private IntPtr _lastForegroundHwnd = IntPtr.Zero;
        private uint _lastForegroundPid = 0;
        private string _lastForegroundProcess = null;

        // Executable started by emulatorLauncher (lower case, no extension), used by the safety exit
        private string _launchedProcessName;

        public JoystickListener(Controller[] inputList, PadToKey mapping, string launchedProcessName = null)
        {
            _launchedProcessName = string.IsNullOrEmpty(launchedProcessName) ? null : launchedProcessName.ToLowerInvariant();

            bool joy2Key = Process.GetProcessesByName("JoyToKey").Length > 0;

            if (joy2Key)
            {
                SimpleLogger.Instance.Info("[JoystickListener] JoyToKey is running : disabling pad2key");
                return;
            }

            _inputList = inputList;
            _mapping = mapping;

            if (_mapping != null && _inputList != null && _inputList.Length > 0)
            {
                _waitHandle = new AutoResetEvent(false);
                Start();
            }
        }

        public void Start()
        {
            if (_thread != null)
                return;

            _thread = new Thread(this.DoWork);
            _thread.IsBackground = true;
            _thread.Start();
        }

        public void Dispose()
        {
            // Fix vpinball/Esc key : if any key kills the process. We need to simulate the key is released ( or dragndrop does not work anymore when ESC )
            if (_pressedKeys.Any())
            {
                foreach (var input in _pressedKeys)
                {
                    if (input.ScanCodes.Length != 0)
                    {
                        foreach (uint sc in input.ScanCodes)
                            SendKey.SendScanCode(sc, false);
                    }
                    else if (input.Keys != Keys.None)
                        SendKey.Send(input.Keys, false);
                }

                _pressedKeys.Clear();
            }

            if (_waitHandle != null)
                _waitHandle.Set();

            if (_thread != null)
            {
                if (!_thread.Join(1000))
                    _thread.Abort();

                _thread = null;
            }
        }

        public static InputKey RevertedAxis(InputKey key)
        {
            if (key == InputKey.left)
                return InputKey.right;

            if (key == InputKey.right)
                return InputKey.left;

            if (key == InputKey.up)
                return InputKey.down;

            if (key == InputKey.down)
                return InputKey.up;

            if (key == InputKey.joystick1left)
                return InputKey.joystick1right;

            else if (key == InputKey.joystick1up)
                return InputKey.joystick1down;

            if (key == InputKey.joystick2left)
                return InputKey.joystick2right;

            if (key == InputKey.joystick2up)
                return InputKey.joystick2down;

            return key;
        }

        public void DoWork()
        {
            Joysticks joysticks = new Joysticks(_inputList);

            SDL.SDL_SetHint(SDL.SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1");

            SDL.SDL_Init(SDL.SDL_INIT_JOYSTICK | SDL.SDL_INIT_VIDEO); // Since SDL 2.0.16, SDL_INIT_VIDEO is required or joystick events are not received....
            SDL.SDL_InitSubSystem(SDL.SDL_INIT_JOYSTICK);
            SDL.SDL_JoystickEventState(SDL.SDL_ENABLE);

            int numJoysticks = SDL.SDL_NumJoysticks();
            for (int i = 0; i < numJoysticks; i++)
                joysticks.AddJoystick(i);

            SimpleLogger.Instance.Info("[PadToKey] Start listening");

            // Wake up every 5 ms instead of 1 ms: still responsive for pad-to-key gameplay mappings,
            // but far fewer SDL_PumpEvents calls competing with the emulator for CPU and controllers
            const int pollIntervalMs = 5;
            bool quit = false;

            while (!quit)
            {
                if (_waitHandle.WaitOne(pollIntervalMs))
                    break;

                try
                {
                    // Drain the whole SDL queue on each wake-up.
                    // Reading a single event per pass lets analog stick noise pile up in the queue and delays hotkeys.
                    SDL.SDL_Event evt;

                    while (SDL.SDL_PollEvent(out evt) != 0)
                    {
                        if (evt.type == SDL.SDL_EventType.SDL_QUIT)
                        {
                            quit = true;
                            break;
                        }

                        switch (evt.type)
                        {
                            case SDL.SDL_EventType.SDL_JOYAXISMOTION:
                                {
                                    const int DEADZONE = 500;
                                    int initialValue = 0;

                                    int normValue = 0;

                                    if (Math.Abs(evt.jaxis.axisValue - initialValue) > DEADZONE)
                                    {
                                        if (evt.jaxis.axisValue - initialValue > 0)
                                            normValue = 1;
                                        else
                                            normValue = -1;
                                    }

                                    var joy = joysticks[evt.jaxis.which];
                                    if (joy != null)
                                    {
                                        var axis = joy.GetInput("axis", evt.jaxis.axis);
                                        if (axis != null)
                                        {
                                            var axisName = axis.Name;
                                            var revertedAxis = RevertedAxis(axisName);
                                            int value = evt.jaxis.axisValue;

                                            if (value != 0 && (Math.Abs(value) / value) == -axis.Value)
                                            {
                                                if (revertedAxis != axisName)
                                                {
                                                    axisName = revertedAxis;
                                                    revertedAxis = axis.Name;
                                                    value = -value;
                                                }
                                                else
                                                {
                                                    normValue = 0;
                                                    value = 0;
                                                }
                                            }

                                            if (normValue != 0)
                                            {
                                                joy.State.Remove(revertedAxis);
                                                joy.State.Add(axisName, value, true);
                                            }
                                            else
                                            {
                                                joy.State.Remove(revertedAxis);
                                                joy.State.Remove(axisName);
                                            }
                                        }
                                    }
                                }
                                break;

                            case SDL.SDL_EventType.SDL_JOYBUTTONDOWN:
                            case SDL.SDL_EventType.SDL_JOYBUTTONUP:
                                {
                                    var joy = joysticks[evt.jbutton.which];
                                    if (joy != null)
                                    {
                                        foreach (var conf in joy.GetButtons(evt.jbutton.button))
                                        {
                                            if (evt.jbutton.state == SDL.SDL_PRESSED)
                                                joy.State.Add(conf.Name);
                                            else
                                                joy.State.Remove(conf.Name);
                                        }
                                    }
                                }
                                break;

                            case SDL.SDL_EventType.SDL_JOYHATMOTION:
                                {
                                    var joy = joysticks[evt.jhat.which];
                                    if (joy != null)
                                    {
                                        var up = joy.GetInput("hat", evt.jhat.hat, (int)SDL.SDL_HAT_UP);
                                        if (up != null)
                                        {
                                            if ((evt.jhat.hatValue & SDL.SDL_HAT_UP) == SDL.SDL_HAT_UP)
                                                joy.State.Add(up.Name);
                                            else
                                                joy.State.Remove(up.Name);
                                        }

                                        var right = joy.GetInput("hat", evt.jhat.hat, (int)SDL.SDL_HAT_RIGHT);
                                        if (right != null)
                                        {
                                            if ((evt.jhat.hatValue & SDL.SDL_HAT_RIGHT) == SDL.SDL_HAT_RIGHT)
                                                joy.State.Add(right.Name);
                                            else
                                                joy.State.Remove(right.Name);
                                        }

                                        var down = joy.GetInput("hat", evt.jhat.hat, (int)SDL.SDL_HAT_DOWN);
                                        if (down != null)
                                        {
                                            if ((evt.jhat.hatValue & SDL.SDL_HAT_DOWN) == SDL.SDL_HAT_DOWN)
                                                joy.State.Add(down.Name);
                                            else
                                                joy.State.Remove(down.Name);
                                        }

                                        var left = joy.GetInput("hat", evt.jhat.hat, (int)SDL.SDL_HAT_LEFT);
                                        if (left != null)
                                        {
                                            if ((evt.jhat.hatValue & SDL.SDL_HAT_LEFT) == SDL.SDL_HAT_LEFT)
                                                joy.State.Add(left.Name);
                                            else
                                                joy.State.Remove(left.Name);
                                        }
                                    }
                                }
                                break;

                            case SDL.SDL_EventType.SDL_JOYDEVICEREMOVED:
                                joysticks.RemoveJoystick(evt.jdevice.which);
                                break;

                            case SDL.SDL_EventType.SDL_JOYDEVICEADDED:
                                joysticks.AddJoystick(evt.jdevice.which);
                                break;

                            //case SDL.SDL_EventType.SDL_JOYBATTERYUPDATED:
                            default:
                                continue;
                        }

                        foreach (var joy in joysticks)
                        {
                            if (joy.State == joy.OldState)
                                continue;

                            ProcessJoystickState(joy.Controller, joy.State, joy.OldState);

                            joy.OldState = joy.State.Clone();
                        }

                        //Thread.Sleep(1);
                    }
                }
                catch { }
            }

            foreach (var joy in joysticks)
                joy.Close();

            SimpleLogger.Instance.Info("[PadToKey] Exit listening");
            SDL.SDL_QuitSubSystem(SDL.SDL_INIT_JOYSTICK);
            SDL.SDL_Quit();
        }

        private static readonly InputKey ExitInputKey = InputKey.hotkey | InputKey.start;

        private void ProcessJoystickState(Controller controller, JoyInputState keyState, JoyInputState prevState)
        {
            //Debug.WriteLine("ProcessJoystickState : " + keyState.ToString() + " - OldState : " + prevState.ToString());

            int targetPid;
            IntPtr foregroundWnd;
            string process = GetActiveProcessFileName(out targetPid, out foregroundWnd);

            var hWndProcess = new Lazy<IntPtr>(() => ResolveMainWindow(targetPid, foregroundWnd));

            var mapping = _mapping[process];
            if (mapping != null)
            {
                foreach (var keyMap in mapping.Input)
                {
                    if (!keyMap.IsValid())
                        continue;

                    if (keyMap.ControllerIndex >= 0 && keyMap.ControllerIndex != controller.DeviceIndex)
                        continue;

                    SendInput(controller, keyState, prevState, hWndProcess, process, keyMap);
                }
            }

            var commonMapping = _mapping["*"];
            if (commonMapping != null)
            {
                foreach (var keyMap in commonMapping.Input)
                {
                    if (!keyMap.IsValid())
                        continue;

                    if (keyMap.ControllerIndex >= 0 && keyMap.ControllerIndex != controller.DeviceIndex)
                        continue;

                    if (mapping != null && mapping[keyMap.Name] != null)
                        continue;

                    SendInput(controller, keyState, prevState, hWndProcess, process, keyMap);
                }
            }

            // Safety exit : the foreground process has no 'hotkey start' entry (focus on the desktop, a backglass, a bezel, another window...)
            if (keyState.HasNewInput(ExitInputKey, prevState) &&
                (mapping == null || mapping[ExitInputKey] == null) &&
                (commonMapping == null || commonMapping[ExitInputKey] == null))
                ExitLaunchedEmulator(process);
        }

        private void SendInput(Controller controller, JoyInputState newState, JoyInputState oldState, Lazy<IntPtr> hWndProcess, string process, PadToKeyInput input)
        {
            if (input.Type == PadToKeyType.Mouse && (input.Code == "CLICK" || input.Code == "RCLICK" || input.Code == "MCLICK"))
            {
                if (oldState.HasNewInput(input.Name, newState)) // Released
                {
                    if (input.Code == "CLICK")
                        SendKey.SendMouseInput(SendKey.MouseInput.Click, false);
                    else if (input.Code == "RCLICK")
                        SendKey.SendMouseInput(SendKey.MouseInput.RClick, false);
                    else if (input.Code == "MCLICK")
                        SendKey.SendMouseInput(SendKey.MouseInput.MClick, false);
                }
                else if (newState.HasNewInput(input.Name, oldState)) // Pressed
                {
                    if (input.Code == "CLICK")
                        SendKey.SendMouseInput(SendKey.MouseInput.Click, true);
                    else if (input.Code == "RCLICK")
                        SendKey.SendMouseInput(SendKey.MouseInput.RClick, true);
                    else if (input.Code == "MCLICK")
                        SendKey.SendMouseInput(SendKey.MouseInput.MClick, true);
                }

                return;
            }

            if (input.Type == PadToKeyType.Mouse && (input.Code == "X" || input.Code == "Y"))
            {
                if (!newState.HasFlag(input.Name) && !newState.HasFlag(RevertedAxis(input.Name)))
                {
                    // Debug.WriteLine("STOP MOUSE MOVE " + input.Code);

                    // Stop 
                    if (input.Code == "X")
                        _mouseMove.X = 0;
                    else
                        _mouseMove.Y = 0;

                    if (_mouseMove.IsEmpty && _mouseTimer != null)
                    {
                        _mouseTimer.Dispose();
                        _mouseTimer = null;
                    }
                }
                else if (newState.HasNewInput(input.Name, oldState, true))
                {
                    // Moving
                    if (input.Code == "X")
                        _mouseMove.X = newState.GetMouseInputValue(input.Name);
                    else
                        _mouseMove.Y = newState.GetMouseInputValue(input.Name);

                    // Debug.WriteLine("Mouse @ " + _mouseMove.ToString());

                    if (_mouseMove.IsEmpty)
                    {
                        if (_mouseTimer != null)
                            _mouseTimer.Dispose();

                        _mouseTimer = null;
                    }
                    else if (_mouseTimer == null)
                        _mouseTimer = new System.Threading.Timer(new TimerCallback(OnMouseTimerProc), this, 0, 1);
                }
                else if (newState.HasNewInput(RevertedAxis(input.Name), oldState, true))
                {
                    // Moving
                    if (input.Code == "X")
                        _mouseMove.X = newState.GetMouseInputValue(RevertedAxis(input.Name));
                    else
                        _mouseMove.Y = newState.GetMouseInputValue(RevertedAxis(input.Name));

                    //  Debug.WriteLine("Mouse @ " + _mouseMove.ToString());

                    if (_mouseMove.IsEmpty)
                    {
                        if (_mouseTimer != null)
                            _mouseTimer.Dispose();

                        _mouseTimer = null;
                    }
                    else if (_mouseTimer == null)
                        _mouseTimer = new System.Threading.Timer(new TimerCallback(OnMouseTimerProc), this, 0, 5);
                }

                return;
            }

            if (input.Action != null)
            {
                if (newState.HasNewInput(input.Name, oldState))
                    input.Action();

                return;
            }

            if (input.Key != null && (input.Key.StartsWith("(") || input.Key.StartsWith("{")))
            {
                if (newState.HasNewInput(input.Name, oldState))
                {
                    if (input.Keys != 0)
                    {
                        if (process == null)
                            SimpleLogger.Instance.Info("[SendKey] " + input.Key + " to <unknown process>");
                        else
                            SimpleLogger.Instance.Info("[SendKey] " + input.Key + " to " + process);
                    }

                    if (input.Key == "(%{CLOSE})" && hWndProcess.Value != IntPtr.Zero)
                    {
                        SimpleLogger.Instance.Info("[SendKey] Send WM_CLOSE to " + process);

                        // Set before sending : the emulator may exit while SendMessage is still blocking
                        ProcessKilled = true;

                        const int WM_CLOSE = 0x0010;
                        User32.SendMessage(hWndProcess.Value, WM_CLOSE, 0, 0);
                    }
                    else if (input.Key == "(%{KILL})" && hWndProcess.Value != IntPtr.Zero)
                    {
                        SimpleLogger.Instance.Info("[SendKey] Kill " + process);
                        ProcessKilled = true;
                        KillProcess(hWndProcess.Value);
                    }
                    else if (input.Key == "(%{PRTSC})" && hWndProcess.Value != IntPtr.Zero)
                    {
                        SimpleLogger.Instance.Info("[SendKey] Print Screen " + process);
                        SendKeys.SendWait("{PRTSC}");
                    }
                    else if (input.Key == "(%{F4})" && process == "emulationstation")
                    {
                        SimpleLogger.Instance.Info("[SendKey] Send Alt+F4 to " + process);

                        SendKey.Send(Keys.Alt, true);
                        SendKey.Send(Keys.F4, true);
                        SendKey.Send(Keys.Alt, false);
                        SendKey.Send(Keys.F4, false);
                        ProcessKilled = true;
                    }
                    else
                    {
                        SimpleLogger.Instance.Info("[SendKey] Send " + input.Key + " to " + process);
                        SendKeys.SendWait(input.Key);
                        if (input.Key == "(%{F4})")
                            ProcessKilled = true;
                    }
                }
            }
            else if (input.Keys != 0 || input.ScanCodes.Length != 0)
                SendKeyMap(controller, input, oldState, newState, process);
        }

        private System.Threading.Timer _mouseTimer = null;
        private System.Drawing.Point _mouseMove = new System.Drawing.Point();

        private double EaseMouse(double x)
        {
            double v = x / 32768.0f;

            if (v < 0)
                return -(1 - Math.Sqrt(1 - Math.Pow(v, 2))) * 24.0;

            return (1 - Math.Sqrt(1 - Math.Pow(v, 2))) * 24.0;
        }

        private void OnMouseTimerProc(object state)
        {
            JoystickListener t = (JoystickListener)state;

            int x = (int)EaseMouse((double)t._mouseMove.X); ;
            int y = (int)EaseMouse((double)t._mouseMove.Y); ;
            SendKey.MoveMouseBy(x, y);
        }

        private void SendKeyMap(Controller controller, PadToKeyInput input, JoyInputState oldState, JoyInputState newState, string processName)
        {
            if (oldState.HasNewInput(input.Name, newState))
            {
                if (input.ScanCodes.Length != 0)
                {
                    foreach (uint sc in input.ScanCodes)
                    {
                        if (processName == null)
                            SimpleLogger.Instance.Info("[SendKey] [" + controller.ToShortString() + "] Release '" + ((LinuxScanCode)sc).ToString() + "' to <unknown process>");
                        else
                            SimpleLogger.Instance.Info("[SendKey] [" + controller.ToShortString() + "] Release '" + ((LinuxScanCode)sc).ToString() + "' to " + processName);

                        SendKey.SendScanCode(sc, false);
                        _pressedKeys.Remove(input);
                    }
                }
                else if (input.Keys != Keys.None)
                {
                    if (processName == null)
                        SimpleLogger.Instance.Info("[SendKey] [" + controller.ToShortString() + "] Release '" + input.Keys + "' to <unknown process>");
                    else
                        SimpleLogger.Instance.Info("[SendKey] [" + controller.ToShortString() + "] Release '" + input.Keys + "' to " + processName);

                    SendKey.Send(input.Keys, false);
                    _pressedKeys.Remove(input);
                }
            }
            else if (newState.HasNewInput(input.Name, oldState))
            {
                if (input.ScanCodes.Length != 0)
                {
                    foreach (uint sc in input.ScanCodes)
                    {
                        if (processName == null)
                            SimpleLogger.Instance.Info("[SendKey] [" + controller.ToShortString() + "] Press '" + ((LinuxScanCode)sc).ToString() + "' to <unknown process>");
                        else
                            SimpleLogger.Instance.Info("[SendKey] [" + controller.ToShortString() + "] Press '" + ((LinuxScanCode)sc).ToString() + "' to " + processName);

                        SendKey.SendScanCode(sc, true);

                        _pressedKeys.Add(input);
                    }
                }
                else if (input.Keys != Keys.None)
                {
                    if (processName == null)
                        SimpleLogger.Instance.Info("[SendKey] [" + controller.ToShortString() + "] Press '" + input.Keys + "' to <unknown process>");
                    else
                        SimpleLogger.Instance.Info("[SendKey] [" + controller.ToShortString() + "] Press '" + input.Keys + "' to " + processName);

                    SendKey.Send(input.Keys, true);
                    _pressedKeys.Add(input);
                }
            }
        }

        void KillProcess(IntPtr hWndProcess)
        {
            if (User32.GetWindowThreadProcessId(hWndProcess, out uint pxi) != 0)
                KillProcessTree((int)pxi);
        }

        static void KillProcessTree(int pid)
        {
            foreach (var processId in ProcessExtensions.GetChildrenProcessIds(pid).Union(new int[] { pid }).Reverse())
            {
                try
                {
                    using (var proc = Process.GetProcessById(processId))
                        proc.Kill();
                }
                catch { }
            }
        }

        string GetActiveProcessFileName(out int targetPid, out IntPtr foregroundWnd)
        {
            IntPtr hwnd = User32.GetForegroundWindow();
            foregroundWnd = hwnd;

            uint pid;
            User32.GetWindowThreadProcessId(hwnd, out pid);
            targetPid = (int)pid;

            bool useCache = _mapping.ForceApplyToProcess == null;

            if (useCache && hwnd == _lastForegroundHwnd && pid == _lastForegroundPid && _lastForegroundProcess != null)
                return _lastForegroundProcess;

            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                {
                    Process target = p;
                    Process forced = null;

                    try
                    {
                        if (_mapping.ForceApplyToProcess != null)
                        {
                            forced = Process.GetProcessesByName(_mapping.ForceApplyToProcess).FirstOrDefault();
                            if (forced != null)
                            {
                                target = forced;
                                targetPid = forced.Id;
                            }
                        }

                        string fn;
                        try { fn = Path.GetFileNameWithoutExtension(target.MainModule.FileName).ToLower(); }
                        catch { fn = target.ProcessName.ToLower(); }

                        if (useCache)
                        {
                            _lastForegroundHwnd = hwnd;
                            _lastForegroundPid = pid;
                            _lastForegroundProcess = fn;
                        }

                        return fn;
                    }
                    finally
                    {
                        forced?.Dispose();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static IntPtr ResolveMainWindow(int targetPid, IntPtr foregroundWnd)
        {
            IntPtr desktop = User32.GetDesktopWindow();
            IntPtr ret = foregroundWnd != desktop ? foregroundWnd : IntPtr.Zero;

            try
            {
                using (var p = Process.GetProcessById(targetPid))
                {
                    IntPtr mainWnd = p.MainWindowHandle;
                    if (mainWnd != IntPtr.Zero && mainWnd != desktop)
                        ret = mainWnd;
                }
            }
            catch { }

            return ret;
        }

        private void ExitLaunchedEmulator(string foregroundProcess)
        {
            // Control center shown : the emulator is suspended, and the control center has its own kill button
            if (EmulatorLauncher.ControlCenter.ControlCenterManager.IsRunning)
                return;

            var exitApps = _mapping.Applications
                .Where(app => !app.ProcessNames.Contains("*"))
                .Select(app => new { App = app, Input = app[ExitInputKey] })
                .Where(a => a.Input != null && (a.Input.Action != null || a.Input.Key == "(%{CLOSE})" || a.Input.Key == "(%{KILL})"))
                .ToList();

            if (exitApps.Count == 0)
                return;

            Process[] processes;
            try { processes = Process.GetProcesses(); }
            catch { return; }

            try
            {
                var candidates = new List<KeyValuePair<Process, PadToKeyInput>>();

                foreach (var p in processes)
                {
                    string name;
                    try { name = p.ProcessName.ToLowerInvariant(); }
                    catch { continue; }

                    var exitApp = exitApps.FirstOrDefault(a => a.App.ProcessNames.Contains(name));
                    if (exitApp == null)
                        continue;

                    if (name == _launchedProcessName || Job.IsInCurrentJob(p.Id))
                        candidates.Add(new KeyValuePair<Process, PadToKeyInput>(p, exitApp.Input));
                }

                string from = foregroundProcess ?? "<unknown process>";

                if (candidates.Count == 0)
                {
                    SimpleLogger.Instance.Info("[PadToKey] Safety exit : focus on '" + from + "', no launched emulator with an exit mapping found");
                    return;
                }

                // Several candidates (launcher + emulator...) : take the most recent one, i.e. the deepest in the process tree
                var target = candidates.OrderByDescending(c => GetStartTime(c.Key)).First();
                var targetProcess = target.Key;
                var input = target.Value;

                SimpleLogger.Instance.Info("[PadToKey] Safety exit : focus on '" + from + "', applying '" + (input.Action != null ? "action" : input.Key) + "' to " + targetProcess.ProcessName);

                // Set before acting : the emulator may exit before the action returns
                ProcessKilled = true;

                if (input.Action != null)
                    input.Action();
                else if (input.Key == "(%{KILL})")
                    KillProcessTree(targetProcess.Id);
                else
                {
                    // CloseMainWindow posts WM_CLOSE : never blocks pad2key, even if the emulator is not responding
                    bool closed = false;
                    try { closed = targetProcess.CloseMainWindow(); }
                    catch { }

                    // No main window to close : kill the emulator
                    if (!closed)
                        KillProcessTree(targetProcess.Id);
                }
            }
            finally
            {
                foreach (var p in processes)
                    p.Dispose();
            }
        }

        private static DateTime GetStartTime(Process p)
        {
            try { return p.StartTime; }
            catch { return DateTime.MinValue; }
        }
    }
}
