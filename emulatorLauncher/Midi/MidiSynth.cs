using EmulatorLauncher.Common;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace EmulatorLauncher
{
    /// <summary>
    /// Values of the library, do not change them.
    /// </summary>
    enum MidiSynthMode
    {
        Mt32 = 0,
        GeneralMidi = 1
    }

    /// <summary>
    /// Plays the MIDI music of an emulator with an optional 64-bit library, LibraryName, located next to emulatorLauncher.exe.
    /// The library creates a Windows MIDI output, that the emulator has to select, and plays what it receives.
    /// A failure never stops the game: the reason is written to the log, and the game starts without this music.
    /// </summary>
    class MidiSynth
    {
        private const string LibraryName = "SynthBay";

        // Folders searched in the bios folder, in this order. The library recognizes the MT-32 ROMs by their content,
        // and takes the first .sf2 soundfont in alphabetical order.
        private static readonly string[] _romFolders = new string[] { "mt32", Path.Combine("scummvm", "extra") };
        private static readonly string[] _soundFontFolders = new string[] { "soundfonts", Path.Combine("scummvm", "extra") };

        #region Library interface
        private const int LOG_INFO = 2;
        private const int CODE_OK = 0;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate int SetLogDelegate(string path, int level);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate int StartDelegate(int mode, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr)] string[] dataPaths, int dataPathCount, string portName);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate int GetPortInfoDelegate(StringBuilder name, int nameChars, out int number);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate int GetLastErrorDelegate(StringBuilder buffer, int bufferChars);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int StopDelegate();

        private SetLogDelegate _setLog;
        private StartDelegate _start;
        private GetPortInfoDelegate _getPortInfo;
        private GetLastErrorDelegate _getLastError;
        private StopDelegate _stop;
        #endregion

        private bool _started;

        /// <summary>
        /// Starts the music. Returns the number of the MIDI output to select, as Windows counts them from 0, or -1 if the music is not available.
        /// </summary>
        public int Start(MidiSynthMode mode)
        {
            try
            {
                if (!Load())
                    return -1;

                string bios = Program.AppConfig.GetFullPath("bios");
                if (string.IsNullOrEmpty(bios))
                {
                    SimpleLogger.Instance.Warning("[MidiSynth] The bios folder was not found.");
                    return -1;
                }

                string[] folders = (mode == MidiSynthMode.GeneralMidi ? _soundFontFolders : _romFolders).Select(f => Path.Combine(bios, f)).ToArray();

                int code = _start((int)mode, folders, folders.Length, null);
                if (code != CODE_OK)
                {
                    SimpleLogger.Instance.Warning("[MidiSynth] The " + mode + " music did not start. " + GetError(code));
                    return -1;
                }

                _started = true;

                int number;
                var name = new StringBuilder(64);
                code = _getPortInfo(name, name.Capacity, out number);
                if (code == CODE_OK)
                {
                    SimpleLogger.Instance.Info("[MidiSynth] " + mode + " music started on MIDI output " + number + ": " + name);
                    return number;
                }

                SimpleLogger.Instance.Error("[MidiSynth] The MIDI output was not found. " + GetError(code));
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[MidiSynth] Unable to start the music: " + ex.Message, ex);
            }

            Stop();
            return -1;
        }

        /// <summary>
        /// Stops the music and removes the MIDI output. Does nothing if the music is not started.
        /// </summary>
        public void Stop()
        {
            if (!_started)
                return;

            _started = false;

            try
            {
                int code = _stop();
                if (code == CODE_OK)
                    SimpleLogger.Instance.Info("[MidiSynth] Music stopped.");
                else
                    SimpleLogger.Instance.Error("[MidiSynth] The music did not stop correctly. " + GetError(code));
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[MidiSynth] Unable to stop the music: " + ex.Message, ex);
            }
        }

        private bool Load()
        {
            string dll = Path.Combine(Program.LocalPath, LibraryName + ".dll");
            if (!File.Exists(dll))
            {
                SimpleLogger.Instance.Warning("[MidiSynth] Library not found: " + dll);
                return false;
            }

            if (!Environment.Is64BitProcess)
            {
                SimpleLogger.Instance.Warning("[MidiSynth] The library needs the 64-bit version of emulatorLauncher.");
                return false;
            }

            // Never unloaded: the library has to stay in memory until the end of the process
            IntPtr module = LoadLibrary(dll);
            if (module == IntPtr.Zero)
                throw new Win32Exception();

            _setLog = GetFunction<SetLogDelegate>(module, "Synth_SetLog");
            _start = GetFunction<StartDelegate>(module, "Synth_Start");
            _getPortInfo = GetFunction<GetPortInfoDelegate>(module, "Synth_GetPortInfo");
            _getLastError = GetFunction<GetLastErrorDelegate>(module, "Synth_GetLastError");
            _stop = GetFunction<StopDelegate>(module, "Synth_Stop");

            string logFile = Path.Combine(Program.LocalPath, LibraryName + ".log");
            if (_setLog(logFile, LOG_INFO) != CODE_OK)
                SimpleLogger.Instance.Warning("[MidiSynth] Unable to write " + logFile);

            return true;
        }

        private static T GetFunction<T>(IntPtr module, string name) where T : class
        {
            IntPtr address = GetProcAddress(module, name);
            if (address == IntPtr.Zero)
                throw new Win32Exception();

            return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
        }

        private string GetError(int code)
        {
            var text = new StringBuilder(4096);
            if (_getLastError(text, text.Capacity) != CODE_OK || text.Length == 0)
                return "Error " + code;

            return "Error " + code + ": " + text;
        }
    }
}
