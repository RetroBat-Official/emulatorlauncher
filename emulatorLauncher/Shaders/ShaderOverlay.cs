using EmulatorLauncher.Common;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace EmulatorLauncher
{
    /// <summary>
    /// Draws the game with a RetroArch shader (.slangp), for the emulators that accept neither these shaders nor ReShade.
    /// It uses an optional 64-bit library, LibraryName, located next to emulatorLauncher.exe. The library captures the window
    /// of the emulator and displays the result just above it, below the bezel. Nothing is injected in the emulator.
    /// A failure never stops the game: the reason is written to the log, and the game stays visible without shader.
    /// </summary>
    class ShaderOverlay
    {
        private const string LibraryName = "ShaderBay";
        private const int WindowTimeout = 30000; // ms
        private const int FullscreenTimeout = 5000; // ms, once a window exists

        /// <summary>
        /// Shader to use, full path of a .slangp file
        /// </summary>
        public string Preset { get; set; }

        /// <summary>
        /// Proportions of the image, for example 4 x 3
        /// </summary>
        public Size Aspect { get; set; }

        /// <summary>
        /// Displayed bezel. The image is placed in its transparent opening. Null if there is none
        /// </summary>
        public string BezelPath { get; set; }

        /// <summary>
        /// Video modes of the emulated machine, to find the image when the game draws black borders. Can be null
        /// </summary>
        public Size[] Modes { get; set; }

        /// <summary>
        /// Size of the emulator window in full screen, to wait for it. Empty in windowed mode
        /// </summary>
        public Size FullscreenSize { get; set; }

        #region Library interface
        private const int LOG_INFO = 2;
        private const int CODE_OK = 0;
        private const int CODE_NOT_RUNNING = 20;

        [StructLayout(LayoutKind.Sequential)]
        private struct Mode
        {
            public int Width;
            public int Height;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AutoLayout
        {
            public int AspectWidth;
            public int AspectHeight;
            public float PixelSize; // 0: measured
            [MarshalAs(UnmanagedType.LPWStr)]
            public string BezelPath;
            public IntPtr Modes;
            public int ModeCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out Rect rect);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate int SetLogDelegate(string path, int level);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int StartDelegate(IntPtr gameWindow);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate int PathDelegate(string path);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SetAutoLayoutDelegate(ref AutoLayout layout);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate int GetLastErrorDelegate(StringBuilder buffer, int bufferChars);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int StopDelegate();

        private SetLogDelegate _setLog;
        private StartDelegate _start;
        private PathDelegate _setCacheFolder;
        private PathDelegate _preparePreset;
        private PathDelegate _loadPreset;
        private SetAutoLayoutDelegate _setAutoLayout;
        private GetLastErrorDelegate _getLastError;
        private StopDelegate _stop;
        #endregion

        private readonly ManualResetEvent _stopping = new ManualResetEvent(false);
        private Thread _thread;

        /// <summary>
        /// Loads the library. The shader is displayed later, by another thread, when the emulator has opened its window.
        /// Returns false if the library is not available.
        /// </summary>
        public bool Start(string processName)
        {
            try
            {
                if (!Load())
                    return false;

                // The shader compiles while the emulator starts. The result is kept for the next games
                Check("use the cache", _setCacheFolder(Path.Combine(Path.GetTempPath(), LibraryName)));
                Check("prepare " + Preset, _preparePreset(Preset));

                // An emulator that was already running is not the one of this game
                var running = Process.GetProcessesByName(processName).Select(p => p.Id).ToArray();

                _thread = new Thread(() => Run(processName, running)) { IsBackground = true, Name = LibraryName };
                _thread.Start();
                return true;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[ShaderOverlay] Unable to load the library: " + ex.Message, ex);
                return false;
            }
        }

        /// <summary>
        /// Removes the shader. Call it once, when the emulator has ended.
        /// </summary>
        public void Stop()
        {
            if (_thread == null)
                return;

            _stopping.Set();

            try
            {
                _stop();
                _thread.Join(2000); // A preset can still be compiling. This thread does not keep the process alive
                _stop(); // If it was starting at the same time
                SimpleLogger.Instance.Info("[ShaderOverlay] Shader stopped.");
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[ShaderOverlay] Unable to stop the shader: " + ex.Message, ex);
            }

            _thread = null;
        }

        private void Run(string processName, int[] ignoredProcesses)
        {
            try
            {
                IntPtr hWnd = WaitForWindow(processName, ignoredProcesses);
                if (hWnd == IntPtr.Zero)
                {
                    if (!_stopping.WaitOne(0))
                        SimpleLogger.Instance.Warning("[ShaderOverlay] The window of " + processName + " was not found.");

                    return;
                }

                SetLayout();

                if (_stopping.WaitOne(0) || !Check("start", _start(hWnd)))
                    return;

                if (Check("load " + Preset, _loadPreset(Preset)))
                    SimpleLogger.Instance.Info("[ShaderOverlay] Shader started: " + Preset);
                else
                    _stop();
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[ShaderOverlay] Unable to start the shader: " + ex.Message, ex);
            }
        }

        private void SetLayout()
        {
            var modes = (Modes ?? new Size[0]).Select(m => new Mode() { Width = m.Width, Height = m.Height }).ToArray();
            var pinned = GCHandle.Alloc(modes, GCHandleType.Pinned);

            try
            {
                var layout = new AutoLayout()
                {
                    AspectWidth = Aspect.Width,
                    AspectHeight = Aspect.Height,
                    BezelPath = BezelPath,
                    Modes = modes.Length > 0 ? pinned.AddrOfPinnedObject() : IntPtr.Zero,
                    ModeCount = modes.Length
                };

                if (Check("use the bezel", _setAutoLayout(ref layout)) || BezelPath == null)
                    return;

                layout.BezelPath = null;
                Check("set the layout", _setAutoLayout(ref layout));
            }
            finally
            {
                pinned.Free();
            }
        }

        /// <summary>
        /// Largest window of the emulator, in full screen if it has to be. Zero if there is none, or if the game ends.
        /// </summary>
        private IntPtr WaitForWindow(string processName, int[] ignoredProcesses)
        {
            var time = Stopwatch.StartNew();
            long found = -1;

            while (!_stopping.WaitOne(50))
            {
                IntPtr best = IntPtr.Zero;
                var bestSize = Size.Empty;

                foreach (var process in Process.GetProcessesByName(processName).Where(p => !ignoredProcesses.Contains(p.Id)))
                {
                    foreach (IntPtr hWnd in User32.FindHwnds(process.Id))
                    {
                        Rect rect;
                        if (GetClientRect(hWnd, out rect) && (long)rect.Right * rect.Bottom > (long)bestSize.Width * bestSize.Height)
                        {
                            best = hWnd;
                            bestSize = new Size(rect.Right, rect.Bottom);
                        }
                    }
                }

                if (best != IntPtr.Zero)
                {
                    if (found < 0)
                        found = time.ElapsedMilliseconds;

                    if (FullscreenSize.IsEmpty || bestSize == FullscreenSize || time.ElapsedMilliseconds - found > FullscreenTimeout)
                        return best;
                }
                else if (time.ElapsedMilliseconds > WindowTimeout)
                    break;
            }

            return IntPtr.Zero;
        }

        private static string LibraryPath { get { return Path.Combine(Program.LocalPath, LibraryName + ".dll"); } }

        /// <summary>
        /// Without the library, the emulator must be configured as if no shader was selected.
        /// </summary>
        public static bool IsAvailable()
        {
            string dll = LibraryPath;
            if (!File.Exists(dll))
            {
                SimpleLogger.Instance.Warning("[ShaderOverlay] Library not found: " + dll);
                return false;
            }

            if (!Environment.Is64BitProcess)
            {
                SimpleLogger.Instance.Warning("[ShaderOverlay] The library needs the 64-bit version of emulatorLauncher.");
                return false;
            }

            return true;
        }

        private bool Load()
        {
            if (!IsAvailable())
                return false;

            // Never unloaded: the library has to stay in memory until the end of the process
            IntPtr module = LoadLibrary(LibraryPath);
            if (module == IntPtr.Zero)
                throw new Win32Exception();

            _setLog = GetFunction<SetLogDelegate>(module, "Shader_SetLog");
            _start = GetFunction<StartDelegate>(module, "Shader_Start");
            _loadPreset = GetFunction<PathDelegate>(module, "Shader_LoadPreset");
            _setCacheFolder = GetFunction<PathDelegate>(module, "Shader_SetCacheFolder");
            _preparePreset = GetFunction<PathDelegate>(module, "Shader_PreparePreset");
            _setAutoLayout = GetFunction<SetAutoLayoutDelegate>(module, "Shader_SetAutoLayout");
            _getLastError = GetFunction<GetLastErrorDelegate>(module, "Shader_GetLastError");
            _stop = GetFunction<StopDelegate>(module, "Shader_Stop");

            string logFile = Path.Combine(Program.LocalPath, LibraryName + ".log");
            if (_setLog(logFile, LOG_INFO) != CODE_OK)
                SimpleLogger.Instance.Warning("[ShaderOverlay] Unable to write " + logFile);

            return true;
        }

        private static T GetFunction<T>(IntPtr module, string name) where T : class
        {
            IntPtr address = GetProcAddress(module, name);
            if (address == IntPtr.Zero)
                throw new Win32Exception();

            return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
        }

        /// <summary>
        /// Logs a failure, except when the game has just ended.
        /// </summary>
        private bool Check(string action, int code)
        {
            if (code == CODE_OK)
                return true;

            if (code == CODE_NOT_RUNNING)
                return false;

            var text = new StringBuilder(4096);
            _getLastError(text, text.Capacity);
            SimpleLogger.Instance.Warning("[ShaderOverlay] Unable to " + action + ". Error " + code + ": " + text);
            return false;
        }
    }
}
