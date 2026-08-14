using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TwentyTwentyTwentyEyeReminder
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = "Local\\TwentyTwentyTwentyEyeReminderExe";
        internal const string ActivateEventName = "Local\\TwentyTwentyTwentyEyeReminderActivate";

        [STAThread]
        private static int Main(string[] args)
        {
            NativeMethods.TryEnableDpiAwareness();

            var options = ReminderOptions.Parse(args);
            bool createdNew;

            using (var mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    SignalExistingInstance();
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                NativeMethods.TryRegisterApplicationRestart("/quiet");
                if (!options.SelfTest)
                {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    Application.ThreadException += delegate { };
                }

                using (var context = new ReminderContext(options))
                {
                    if (options.SelfTest)
                    {
                        context.RunSelfTestWorkflow();
                        return context.IsReady ? 0 : 1;
                    }

                    Application.Run(context);
                }
            }

            return 0;
        }

        private static void SignalExistingInstance()
        {
            try
            {
                using (var activateEvent = EventWaitHandle.OpenExisting(ActivateEventName))
                {
                    activateEvent.Set();
                }
            }
            catch
            {
                // The existing instance may still be creating its activation event.
            }
        }
    }

    internal static class NativeMethods
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr handle);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterApplicationRestart(string commandLineArgs, int flags);

        public static void TryEnableDpiAwareness()
        {
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }
        }

        public static void TryDestroyIcon(IntPtr handle)
        {
            try
            {
                if (handle != IntPtr.Zero)
                {
                    DestroyIcon(handle);
                }
            }
            catch
            {
            }
        }

        public static void TryRegisterApplicationRestart(string args)
        {
            try
            {
                RegisterApplicationRestart(args, 0);
            }
            catch
            {
            }
        }
    }

    internal static class IconFactory
    {
        public static Icon CreateAppIcon()
        {
            using (var bitmap = new Bitmap(64, 64))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                DrawReminderBadge(graphics, new RectangleF(2, 2, 60, 60));

                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (var icon = Icon.FromHandle(handle))
                    {
                        return (Icon)icon.Clone();
                    }
                }
                finally
                {
                    NativeMethods.TryDestroyIcon(handle);
                }
            }
        }

        public static void DrawReminderBadge(Graphics graphics, RectangleF bounds)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (var background = new LinearGradientBrush(bounds, Color.FromArgb(33, 123, 112), Color.FromArgb(94, 181, 153), 45F))
            {
                graphics.FillEllipse(background, bounds);
            }

            using (var rim = new Pen(Color.FromArgb(232, 250, 242), Math.Max(2F, bounds.Width / 18F)))
            {
                graphics.DrawEllipse(rim, bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4);
            }

            string text = "20";
            using (var font = new Font("Segoe UI", bounds.Height * 0.43F, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(Color.White))
            using (var format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                var textBounds = new RectangleF(bounds.X, bounds.Y + bounds.Height * 0.05F, bounds.Width, bounds.Height * 0.55F);
                graphics.DrawString(text, font, brush, textBounds, format);
            }

            var horizon = new GraphicsPath();
            horizon.AddBezier(
                bounds.X + bounds.Width * 0.22F,
                bounds.Y + bounds.Height * 0.70F,
                bounds.X + bounds.Width * 0.38F,
                bounds.Y + bounds.Height * 0.62F,
                bounds.X + bounds.Width * 0.62F,
                bounds.Y + bounds.Height * 0.78F,
                bounds.X + bounds.Width * 0.78F,
                bounds.Y + bounds.Height * 0.66F);
            using (var line = new Pen(Color.FromArgb(228, 255, 248), Math.Max(2F, bounds.Width / 14F)))
            {
                line.StartCap = LineCap.Round;
                line.EndCap = LineCap.Round;
                graphics.DrawPath(line, horizon);
            }

            var leaf = new GraphicsPath();
            float leafX = bounds.X + bounds.Width * 0.62F;
            float leafY = bounds.Y + bounds.Height * 0.73F;
            float leafW = bounds.Width * 0.16F;
            float leafH = bounds.Height * 0.12F;
            leaf.AddBezier(leafX, leafY, leafX + leafW * 0.55F, leafY - leafH, leafX + leafW, leafY - leafH * 0.20F, leafX + leafW * 0.40F, leafY + leafH);
            leaf.AddBezier(leafX + leafW * 0.40F, leafY + leafH, leafX + leafW * 0.10F, leafY + leafH * 0.55F, leafX - leafW * 0.05F, leafY + leafH * 0.15F, leafX, leafY);
            leaf.CloseFigure();
            using (var leafBrush = new SolidBrush(Color.FromArgb(238, 255, 245)))
            {
                graphics.FillPath(leafBrush, leaf);
            }
        }
    }

    internal sealed class SoftSoundTheme : IDisposable
    {
        private readonly PcmSound needRestSound;
        private readonly PcmSound breakFinishedSound;

        public SoftSoundTheme()
        {
            needRestSound = SoftWaveFactory.CreateNeedRestChime();
            breakFinishedSound = SoftWaveFactory.CreateBreakFinishedChime();
        }

        public void PlayNeedRest()
        {
            WinmmAudio.PlayAsync(needRestSound, SettingsManager.GetAudioDeviceName());
        }

        public void PlayBreakFinished()
        {
            WinmmAudio.PlayAsync(breakFinishedSound, SettingsManager.GetAudioDeviceName());
        }

        public void Dispose()
        {
        }
    }

    internal static class SoftWaveFactory
    {
        private const int SampleRate = 44100;

        public static PcmSound CreateNeedRestChime()
        {
            return CreateCanonPianoWave(
                new NoteSegment(587.33, 0.00, 0.34, 0.18),
                new NoteSegment(440.00, 0.21, 0.36, 0.16),
                new NoteSegment(493.88, 0.43, 0.36, 0.15),
                new NoteSegment(369.99, 0.65, 0.34, 0.14));
        }

        public static PcmSound CreateBreakFinishedChime()
        {
            return CreateCanonPianoWave(
                new NoteSegment(440.00, 0.00, 0.32, 0.15),
                new NoteSegment(587.33, 0.22, 0.32, 0.14),
                new NoteSegment(739.99, 0.44, 0.34, 0.13),
                new NoteSegment(880.00, 0.66, 0.32, 0.11));
        }

        private static PcmSound CreateCanonPianoWave(params NoteSegment[] notes)
        {
            const double durationSeconds = 1.0;
            int sampleCount = (int)(durationSeconds * SampleRate);
            var pcm = new short[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                double time = i / (double)SampleRate;
                double value = 0.0;

                for (int noteIndex = 0; noteIndex < notes.Length; noteIndex++)
                {
                    var note = notes[noteIndex];
                    double local = time - note.StartSeconds;
                    if (local < 0 || local > note.DurationSeconds)
                    {
                        continue;
                    }

                    value += PianoSample(note.Frequency, local, note.DurationSeconds) * note.Volume;
                }

                double masterFade = MasterEnvelope(time, durationSeconds);
                value *= masterFade;
                value = Math.Max(-0.82, Math.Min(0.82, value));
                pcm[i] = (short)(value * short.MaxValue);
            }

            return new PcmSound(SampleRate, 1, 16, ShortsToBytes(pcm), (int)(durationSeconds * 1000));
        }

        private static double PianoSample(double frequency, double time, double duration)
        {
            double envelope = PianoEnvelope(time, duration);
            double phase = 2.0 * Math.PI * frequency * time;
            double value =
                Math.Sin(phase) * 0.78 +
                Math.Sin(phase * 2.0) * 0.22 +
                Math.Sin(phase * 3.0) * 0.12 +
                Math.Sin(phase * 4.0) * 0.06;
            return value * envelope;
        }

        private static double PianoEnvelope(double time, double duration)
        {
            double attack = SmoothStep(Math.Min(1.0, time / 0.018));
            double decay = Math.Exp(-4.2 * time);
            double release = SmoothStep(Math.Min(1.0, Math.Max(0.0, (duration - time) / 0.11)));
            return attack * decay * release;
        }

        private static double MasterEnvelope(double time, double duration)
        {
            double attack = SmoothStep(Math.Min(1.0, time / 0.020));
            double release = SmoothStep(Math.Min(1.0, Math.Max(0.0, (duration - time) / 0.080)));
            return attack * release;
        }

        private static byte[] ShortsToBytes(short[] pcm)
        {
            var bytes = new byte[pcm.Length * 2];
            for (int i = 0; i < pcm.Length; i++)
            {
                bytes[i * 2] = (byte)(pcm[i] & 0xff);
                bytes[i * 2 + 1] = (byte)((pcm[i] >> 8) & 0xff);
            }

            return bytes;
        }

        private static double SmoothStep(double x)
        {
            x = Math.Max(0.0, Math.Min(1.0, x));
            return x * x * (3.0 - 2.0 * x);
        }
    }

    internal sealed class PcmSound
    {
        public readonly int SampleRate;
        public readonly short Channels;
        public readonly short BitsPerSample;
        public readonly byte[] Data;
        public readonly int DurationMilliseconds;

        public PcmSound(int sampleRate, short channels, short bitsPerSample, byte[] data, int durationMilliseconds)
        {
            SampleRate = sampleRate;
            Channels = channels;
            BitsPerSample = bitsPerSample;
            Data = data;
            DurationMilliseconds = durationMilliseconds;
        }
    }

    internal sealed class NoteSegment
    {
        public readonly double Frequency;
        public readonly double StartSeconds;
        public readonly double DurationSeconds;
        public readonly double Volume;

        public NoteSegment(double frequency, double startSeconds, double durationSeconds, double volume)
        {
            Frequency = frequency;
            StartSeconds = startSeconds;
            DurationSeconds = durationSeconds;
            Volume = volume;
        }
    }

    internal sealed class AudioDeviceInfo
    {
        public readonly int Id;
        public readonly string Name;

        public AudioDeviceInfo(int id, string name)
        {
            Id = id;
            Name = name ?? string.Empty;
        }

        public override string ToString()
        {
            return Id < 0 ? ReminderContext.Text("\u7cfb\u7edf\u9ed8\u8ba4\u626c\u58f0\u5668") : Name;
        }
    }

    internal static class WinmmAudio
    {
        private const uint WAVE_MAPPER = 0xffffffff;
        private const int MMSYSERR_NOERROR = 0;
        private const uint WHDR_DONE = 0x00000001;
        private const uint CALLBACK_NULL = 0x00000000;

        [DllImport("winmm.dll")]
        private static extern uint waveOutGetNumDevs();

        [DllImport("winmm.dll", CharSet = CharSet.Auto)]
        private static extern int waveOutGetDevCaps(IntPtr uDeviceID, out WAVEOUTCAPS caps, int cbwoc);

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(out IntPtr hWaveOut, IntPtr uDeviceID, ref WAVEFORMATEX format, IntPtr callback, IntPtr instance, uint flags);

        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr waveHeader, uint waveHeaderSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr waveHeader, uint waveHeaderSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr waveHeader, uint waveHeaderSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr hWaveOut);

        public static AudioDeviceInfo[] GetOutputDevices()
        {
            var devices = new System.Collections.Generic.List<AudioDeviceInfo>();
            devices.Add(new AudioDeviceInfo(-1, string.Empty));

            uint count = waveOutGetNumDevs();
            for (int i = 0; i < count; i++)
            {
                WAVEOUTCAPS caps;
                int result = waveOutGetDevCaps(new IntPtr(i), out caps, Marshal.SizeOf(typeof(WAVEOUTCAPS)));
                if (result == MMSYSERR_NOERROR && !string.IsNullOrWhiteSpace(caps.szPname))
                {
                    devices.Add(new AudioDeviceInfo(i, caps.szPname));
                }
            }

            return devices.ToArray();
        }

        public static void PlayAsync(PcmSound sound, string deviceName)
        {
            ThreadPool.QueueUserWorkItem(delegate { Play(sound, deviceName); });
        }

        private static void Play(PcmSound sound, string deviceName)
        {
            try
            {
                int deviceId = ResolveDeviceId(deviceName);
                if (!TryPlay(sound, deviceId) && deviceId >= 0)
                {
                    TryPlay(sound, -1);
                }
            }
            catch
            {
            }
        }

        private static bool TryPlay(PcmSound sound, int deviceId)
        {
            IntPtr hWaveOut = IntPtr.Zero;
            IntPtr dataPtr = IntPtr.Zero;
            IntPtr headerPtr = IntPtr.Zero;
            bool prepared = false;

            try
            {
                var format = new WAVEFORMATEX();
                format.wFormatTag = 1;
                format.nChannels = (ushort)sound.Channels;
                format.nSamplesPerSec = (uint)sound.SampleRate;
                format.wBitsPerSample = (ushort)sound.BitsPerSample;
                format.nBlockAlign = (ushort)(format.nChannels * format.wBitsPerSample / 8);
                format.nAvgBytesPerSec = format.nSamplesPerSec * format.nBlockAlign;
                format.cbSize = 0;

                IntPtr nativeDeviceId = deviceId < 0 ? new IntPtr(unchecked((int)WAVE_MAPPER)) : new IntPtr(deviceId);
                int result = waveOutOpen(out hWaveOut, nativeDeviceId, ref format, IntPtr.Zero, IntPtr.Zero, CALLBACK_NULL);
                if (result != MMSYSERR_NOERROR || hWaveOut == IntPtr.Zero)
                {
                    return false;
                }

                dataPtr = Marshal.AllocHGlobal(sound.Data.Length);
                Marshal.Copy(sound.Data, 0, dataPtr, sound.Data.Length);

                var header = new WAVEHDR();
                header.lpData = dataPtr;
                header.dwBufferLength = (uint)sound.Data.Length;

                int headerSize = Marshal.SizeOf(typeof(WAVEHDR));
                headerPtr = Marshal.AllocHGlobal(headerSize);
                Marshal.StructureToPtr(header, headerPtr, false);

                result = waveOutPrepareHeader(hWaveOut, headerPtr, (uint)headerSize);
                if (result != MMSYSERR_NOERROR)
                {
                    return false;
                }

                prepared = true;
                result = waveOutWrite(hWaveOut, headerPtr, (uint)headerSize);
                if (result != MMSYSERR_NOERROR)
                {
                    return false;
                }

                DateTime deadline = DateTime.Now.AddMilliseconds(sound.DurationMilliseconds + 900);
                while (DateTime.Now < deadline)
                {
                    var current = (WAVEHDR)Marshal.PtrToStructure(headerPtr, typeof(WAVEHDR));
                    if ((current.dwFlags & WHDR_DONE) != 0)
                    {
                        break;
                    }

                    Thread.Sleep(12);
                }

                return true;
            }
            finally
            {
                if (hWaveOut != IntPtr.Zero)
                {
                    waveOutReset(hWaveOut);
                    if (prepared && headerPtr != IntPtr.Zero)
                    {
                        waveOutUnprepareHeader(hWaveOut, headerPtr, (uint)Marshal.SizeOf(typeof(WAVEHDR)));
                    }

                    waveOutClose(hWaveOut);
                }

                if (headerPtr != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(headerPtr);
                }

                if (dataPtr != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(dataPtr);
                }
            }
        }

        private static int ResolveDeviceId(string deviceName)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return -1;
            }

            var devices = GetOutputDevices();
            for (int i = 0; i < devices.Length; i++)
            {
                if (devices[i].Id >= 0 && string.Equals(devices[i].Name, deviceName, StringComparison.OrdinalIgnoreCase))
                {
                    return devices[i].Id;
                }
            }

            return -1;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct WAVEOUTCAPS
        {
            public ushort wMid;
            public ushort wPid;
            public uint vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint dwFormats;
            public ushort wChannels;
            public ushort wReserved1;
            public uint dwSupport;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }
    }

    internal sealed class ReminderOptions
    {
        public int IntervalMinutes { get; private set; }
        public int BreakSeconds { get; private set; }
        public int SnoozeMinutes { get; private set; }
        public bool QuietStartup { get; private set; }
        public bool SelfTest { get; private set; }

        private ReminderOptions()
        {
            IntervalMinutes = SettingsManager.GetIntervalMinutes();
            BreakSeconds = SettingsManager.GetBreakSeconds();
            SnoozeMinutes = 5;
        }

        public void UpdateTimings(int intervalMinutes, int breakSeconds)
        {
            IntervalMinutes = Math.Max(1, intervalMinutes);
            BreakSeconds = Math.Max(5, breakSeconds);
        }

        public static ReminderOptions Parse(string[] args)
        {
            var options = new ReminderOptions();

            foreach (var raw in args ?? new string[0])
            {
                var arg = raw.Trim();
                if (arg.Equals("/quiet", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-quiet", StringComparison.OrdinalIgnoreCase))
                {
                    options.QuietStartup = true;
                    continue;
                }

                if (arg.Equals("/selftest", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-selftest", StringComparison.OrdinalIgnoreCase))
                {
                    options.SelfTest = true;
                    options.QuietStartup = true;
                    continue;
                }

                SetIntOption(arg, "/interval:", delegate(int value) { options.IntervalMinutes = Math.Max(1, value); });
                SetIntOption(arg, "-interval:", delegate(int value) { options.IntervalMinutes = Math.Max(1, value); });
                SetIntOption(arg, "/break:", delegate(int value) { options.BreakSeconds = Math.Max(1, value); });
                SetIntOption(arg, "-break:", delegate(int value) { options.BreakSeconds = Math.Max(1, value); });
                SetIntOption(arg, "/snooze:", delegate(int value) { options.SnoozeMinutes = Math.Max(1, value); });
                SetIntOption(arg, "-snooze:", delegate(int value) { options.SnoozeMinutes = Math.Max(1, value); });
            }

            return options;
        }

        private static void SetIntOption(string arg, string prefix, Action<int> setter)
        {
            if (!arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            int value;
            if (int.TryParse(arg.Substring(prefix.Length), out value))
            {
                setter(value);
            }
        }
    }

    internal static class StartupManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "TwentyTwentyTwentyEyeReminder";
        private const string StartupScriptName = "TwentyTwentyTwentyEyeReminder.vbs";

        public static bool IsEnabled()
        {
            if (IsRegistryEnabled())
            {
                return true;
            }

            return File.Exists(GetStartupScriptPath());
        }

        public static bool Enable()
        {
            if (TryEnableRegistry())
            {
                TryDeleteStartupScript();
                return true;
            }

            return TryEnableStartupScript();
        }

        public static bool Disable()
        {
            bool registryDisabled = TryDisableRegistry();
            bool scriptDisabled = TryDeleteStartupScript();
            return registryDisabled && scriptDisabled;
        }

        private static bool IsRegistryEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    var value = key.GetValue(ValueName) as string;
                    return !string.IsNullOrWhiteSpace(value);
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool TryEnableRegistry()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    key.SetValue(ValueName, Quote(Application.ExecutablePath) + " /quiet", RegistryValueKind.String);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool TryDisableRegistry()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    if (key.GetValue(ValueName) != null)
                    {
                        key.DeleteValue(ValueName, false);
                    }

                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool TryEnableStartupScript()
        {
            try
            {
                string startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                if (string.IsNullOrWhiteSpace(startupFolder))
                {
                    return false;
                }

                if (!Directory.Exists(startupFolder))
                {
                    Directory.CreateDirectory(startupFolder);
                }

                string script =
                    "Set shell = CreateObject(\"WScript.Shell\")\r\n" +
                    "shell.Run \"\"\"" + Application.ExecutablePath.Replace("\"", "\"\"") + "\"\"\" /quiet\", 0, False\r\n";
                File.WriteAllText(GetStartupScriptPath(), script);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryDeleteStartupScript()
        {
            try
            {
                string path = GetStartupScriptPath();
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string GetStartupScriptPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupScriptName);
        }

        private static string Quote(string path)
        {
            return "\"" + path.Replace("\"", "\\\"") + "\"";
        }
    }

    internal static class SettingsManager
    {
        private const string SettingsKeyPath = @"Software\TwentyTwentyTwentyEyeReminder";
        private const string AudioDeviceValueName = "AudioDeviceName";
        private const string IntervalMinutesValueName = "IntervalMinutes";
        private const string BreakSecondsValueName = "BreakSeconds";
        private const string HotkeyModifiersValueName = "ResetHotkeyModifiers";
        private const string HotkeyKeyValueName = "ResetHotkeyKey";
        private const string TopCountdownEnabledValueName = "TopCountdownEnabled";

        public static string GetAudioDeviceName()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath, false))
                {
                    if (key == null)
                    {
                        return string.Empty;
                    }

                    return key.GetValue(AudioDeviceValueName) as string ?? string.Empty;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        public static void SetAudioDeviceName(string deviceName)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath))
                {
                    if (key == null)
                    {
                        return;
                    }

                    if (string.IsNullOrWhiteSpace(deviceName))
                    {
                        key.DeleteValue(AudioDeviceValueName, false);
                    }
                    else
                    {
                        key.SetValue(AudioDeviceValueName, deviceName, RegistryValueKind.String);
                    }
                }
            }
            catch
            {
            }
        }

        public static int GetIntervalMinutes()
        {
            return GetIntValue(IntervalMinutesValueName, 20, 1, 180);
        }

        public static int GetBreakSeconds()
        {
            return GetIntValue(BreakSecondsValueName, 20, 5, 600);
        }

        public static void SetTimingSettings(int intervalMinutes, int breakSeconds)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath))
                {
                    if (key == null)
                    {
                        return;
                    }

                    key.SetValue(IntervalMinutesValueName, Math.Max(1, Math.Min(180, intervalMinutes)), RegistryValueKind.DWord);
                    key.SetValue(BreakSecondsValueName, Math.Max(5, Math.Min(600, breakSeconds)), RegistryValueKind.DWord);
                }
            }
            catch
            {
            }
        }

        public static HotkeySetting GetHotkeySetting()
        {
            int modifiers = GetIntValue(HotkeyModifiersValueName, HotkeySetting.Default.Modifiers, 0, 15);
            int key = GetIntValue(HotkeyKeyValueName, (int)HotkeySetting.Default.Key, 0, 65535);
            var setting = new HotkeySetting(modifiers, (Keys)key);
            return setting.IsValid ? setting : HotkeySetting.Default;
        }

        public static void SetHotkeySetting(HotkeySetting setting)
        {
            if (setting == null || !setting.IsValid)
            {
                setting = HotkeySetting.Default;
            }

            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath))
                {
                    if (key == null)
                    {
                        return;
                    }

                    key.SetValue(HotkeyModifiersValueName, setting.Modifiers, RegistryValueKind.DWord);
                    key.SetValue(HotkeyKeyValueName, (int)setting.Key, RegistryValueKind.DWord);
                }
            }
            catch
            {
            }
        }

        public static bool IsTopCountdownEnabled()
        {
            return GetIntValue(TopCountdownEnabledValueName, 1, 0, 1) != 0;
        }

        public static void SetTopCountdownEnabled(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath))
                {
                    if (key == null)
                    {
                        return;
                    }

                    key.SetValue(TopCountdownEnabledValueName, enabled ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch
            {
            }
        }

        private static int GetIntValue(string valueName, int defaultValue, int minValue, int maxValue)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath, false))
                {
                    if (key == null)
                    {
                        return defaultValue;
                    }

                    object raw = key.GetValue(valueName);
                    if (raw == null)
                    {
                        return defaultValue;
                    }

                    int value;
                    if (raw is int)
                    {
                        value = (int)raw;
                    }
                    else if (!int.TryParse(raw.ToString(), out value))
                    {
                        return defaultValue;
                    }

                    return Math.Max(minValue, Math.Min(maxValue, value));
                }
            }
            catch
            {
                return defaultValue;
            }
        }
    }

    internal sealed class HotkeySetting
    {
        public const int ModAlt = 0x0001;
        public const int ModControl = 0x0002;
        public const int ModShift = 0x0004;
        public const int ModWin = 0x0008;

        private static readonly HotkeySetting defaultSetting = new HotkeySetting(ModControl | ModAlt, Keys.R);

        public HotkeySetting(int modifiers, Keys key)
        {
            Modifiers = modifiers & 0x000F;
            Key = key;
        }

        public static HotkeySetting Default
        {
            get { return defaultSetting; }
        }

        public int Modifiers { get; private set; }
        public Keys Key { get; private set; }

        public bool IsValid
        {
            get
            {
                return Key != Keys.None &&
                    Key != Keys.ControlKey &&
                    Key != Keys.ShiftKey &&
                    Key != Keys.Menu &&
                    Key != Keys.LWin &&
                    Key != Keys.RWin &&
                    (Modifiers != 0 || IsFunctionKey(Key));
            }
        }

        public string DisplayText
        {
            get
            {
                if (!IsValid)
                {
                    return ReminderContext.Text("未设置");
                }

                var parts = new System.Collections.Generic.List<string>();
                if ((Modifiers & ModControl) != 0) parts.Add("Ctrl");
                if ((Modifiers & ModAlt) != 0) parts.Add("Alt");
                if ((Modifiers & ModShift) != 0) parts.Add("Shift");
                if ((Modifiers & ModWin) != 0) parts.Add("Win");
                parts.Add(KeyToText(Key));
                return string.Join(" + ", parts.ToArray());
            }
        }

        public static HotkeySetting FromKeyEvent(Keys modifiers, Keys key)
        {
            int nativeModifiers = 0;
            if ((modifiers & Keys.Control) == Keys.Control) nativeModifiers |= ModControl;
            if ((modifiers & Keys.Alt) == Keys.Alt) nativeModifiers |= ModAlt;
            if ((modifiers & Keys.Shift) == Keys.Shift) nativeModifiers |= ModShift;
            return new HotkeySetting(nativeModifiers, key);
        }

        private static bool IsFunctionKey(Keys key)
        {
            return key >= Keys.F1 && key <= Keys.F24;
        }

        private static string KeyToText(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9)
            {
                return ((char)('0' + (key - Keys.D0))).ToString();
            }

            return key.ToString();
        }
    }

    internal sealed class ReminderContext : ApplicationContext
    {
        private readonly ReminderOptions options;
        private readonly NotifyIcon notifyIcon;
        private readonly System.Windows.Forms.Timer timer;
        private readonly ToolStripMenuItem statusItem;
        private readonly ToolStripMenuItem resumeItem;
        private readonly ToolStripMenuItem startupItem;
        private readonly Icon appIcon;
        private readonly SoftSoundTheme soundTheme;
        private readonly EventWaitHandle activateEvent;
        private readonly RegisteredWaitHandle activateWait;
        private CountdownOverlayForm countdownOverlay;
        private GlobalHotkeyWindow globalHotkey;
        private DateTime nextReminderAt;
        private DateTime? pausedUntil;
        private DateTime? breakEndsAt;
        private bool isPaused;
        private bool reminderPending;
        private volatile bool activateRequested;
        private ReminderPopup popup;
        private DashboardForm dashboard;

        public ReminderContext(ReminderOptions options)
        {
            this.options = options;
            appIcon = IconFactory.CreateAppIcon();
            soundTheme = new SoftSoundTheme();
            nextReminderAt = DateTime.Now.AddMinutes(options.IntervalMinutes);

            bool activateEventCreated;
            activateEvent = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                Program.ActivateEventName,
                out activateEventCreated);
            activateWait = ThreadPool.RegisterWaitForSingleObject(
                activateEvent,
                delegate { activateRequested = true; },
                null,
                Timeout.Infinite,
                false);

            statusItem = new ToolStripMenuItem { Enabled = false };
            resumeItem = new ToolStripMenuItem(Text("\u6062\u590d\u63d0\u9192"));
            resumeItem.Click += delegate { ResumeReminders(true); };

            startupItem = new ToolStripMenuItem(Text("\u5f00\u673a\u81ea\u52a8\u8fd0\u884c"));
            startupItem.CheckOnClick = true;
            startupItem.Click += delegate { ToggleStartup(); };

            var menu = new ContextMenuStrip();
            menu.Items.Add(statusItem);
            menu.Items.Add(new ToolStripSeparator());
            AddMenuItem(menu, Text("\u6253\u5f00\u9762\u677f"), delegate { ShowDashboard(); });
            AddMenuItem(menu, Text("\u6d4b\u8bd5\u63d0\u793a\u97f3"), delegate { PlayNeedRestSound(); });
            AddMenuItem(menu, Text("\u7acb\u5373\u63d0\u9192"), delegate { ShowReminderPrompt(); });
            AddMenuItem(menu, Text("\u7a0d\u540e {0} \u5206\u949f", options.SnoozeMinutes), delegate { Snooze(); });
            AddMenuItem(menu, Text("\u6682\u505c 1 \u5c0f\u65f6"), delegate { PauseFor(TimeSpan.FromHours(1), true); });
            menu.Items.Add(resumeItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(startupItem);
            AddMenuItem(menu, Text("\u9000\u51fa"), delegate { ExitThread(); });

            notifyIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = Text("20-20-20 \u62a4\u773c\u63d0\u9192"),
                ContextMenuStrip = menu,
                Visible = true
            };
            notifyIcon.DoubleClick += delegate { ShowDashboard(); };

            timer = new System.Windows.Forms.Timer { Interval = 1000 };
            timer.Tick += delegate { OnTick(); };

            if (!options.SelfTest)
            {
                if (SettingsManager.IsTopCountdownEnabled())
                {
                    ShowCountdownOverlay();
                }

                globalHotkey = new GlobalHotkeyWindow(delegate { ResetCountdownFromHotkey(); });
                globalHotkey.Register(SettingsManager.GetHotkeySetting());
                StartupManager.Enable();
            }

            RefreshStartupMenu();
            UpdateTrayText();

            if (!options.QuietStartup && !options.SelfTest)
            {
                ShowStartupPopup();
            }

            timer.Start();
        }

        public bool IsReady
        {
            get { return notifyIcon != null && timer != null && statusItem != null && resumeItem != null; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (timer != null)
                {
                    timer.Stop();
                    timer.Dispose();
                }

                if (activateWait != null)
                {
                    activateWait.Unregister(null);
                }

                if (activateEvent != null)
                {
                    activateEvent.Dispose();
                }

                if (popup != null)
                {
                    var currentPopup = popup;
                    popup = null;
                    if (!currentPopup.IsDisposed)
                    {
                        currentPopup.Close();
                        currentPopup.Dispose();
                    }
                }

                if (dashboard != null)
                {
                    var currentDashboard = dashboard;
                    dashboard = null;
                    if (!currentDashboard.IsDisposed)
                    {
                        currentDashboard.Close();
                        currentDashboard.Dispose();
                    }
                }

                if (globalHotkey != null)
                {
                    globalHotkey.Dispose();
                    globalHotkey = null;
                }

                if (countdownOverlay != null)
                {
                    if (!countdownOverlay.IsDisposed)
                    {
                        countdownOverlay.Close();
                        countdownOverlay.Dispose();
                    }

                    countdownOverlay = null;
                }

                if (notifyIcon != null)
                {
                    notifyIcon.Visible = false;
                    notifyIcon.Dispose();
                }

                if (appIcon != null)
                {
                    appIcon.Dispose();
                }

                if (soundTheme != null)
                {
                    soundTheme.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        private static void AddMenuItem(ContextMenuStrip menu, string text, EventHandler handler)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += handler;
            menu.Items.Add(item);
        }

        private void OnTick()
        {
            var now = DateTime.Now;

            if (activateRequested)
            {
                activateRequested = false;
                ShowDashboard();
            }

            if (isPaused)
            {
                if (pausedUntil.HasValue && pausedUntil.Value <= now)
                {
                    ResumeReminders(false);
                    ShowInfoPopup(Text("\u6682\u505c\u7ed3\u675f"), Text("\u5df2\u6062\u590d 20-20-20 \u62a4\u773c\u63d0\u9192\u3002"));
                }

                UpdateTrayText();
                return;
            }

            if (!reminderPending && !breakEndsAt.HasValue && nextReminderAt <= now)
            {
                ShowReminderPrompt();
            }

            if (breakEndsAt.HasValue && breakEndsAt.Value <= now)
            {
                breakEndsAt = null;
                ScheduleNextReminder();
                PlayBreakFinishedSound();
                ShowInfoPopup(Text("\u4f11\u606f\u5b8c\u6210"), Text("\u5df2\u8bb0\u5f55\u672c\u6b21\u4f11\u606f\uff0c\u4e0b\u6b21\u63d0\u9192\u5c06\u5728 {0} \u5206\u949f\u540e\u51fa\u73b0\u3002", options.IntervalMinutes));
            }

            UpdateTrayText();
        }

        private void ShowStartupPopup()
        {
            ShowInfoPopup(
                Text("20-20-20 \u62a4\u773c\u63d0\u9192\u5df2\u542f\u52a8"),
                Text("\u5df2\u52a0\u5165\u5f00\u673a\u81ea\u542f\u3002\u4e0b\u6b21\u63d0\u9192\u8ddd\u79bb\u73b0\u5728 {0} \u5206\u949f\u3002", options.IntervalMinutes));
        }

        private void ShowReminderPrompt()
        {
            reminderPending = true;
            ClosePopup();

            popup = new ReminderPopup();
            PlayNeedRestSound();
            popup.ShowReminder(
                Text("\u8be5\u8ba9\u773c\u775b\u4f11\u606f\u4e86"),
                Text("\u770b\u5411\u7ea6 6 \u7c73\u5916\u3002\u70b9\u201c\u5f00\u59cb\u4f11\u606f\u201d\u540e\u624d\u4f1a\u8ba1\u65f6 {0} \u79d2\u3002", options.BreakSeconds),
                Text("\u5f00\u59cb\u4f11\u606f"),
                Text("\u7a0d\u540e {0} \u5206\u949f", options.SnoozeMinutes),
                Text("\u8df3\u8fc7\u672c\u6b21"),
                delegate { StartBreak(); },
                delegate { Snooze(); },
                delegate { SkipReminder(); });
            popup.FormClosed += delegate(object sender, FormClosedEventArgs e)
            {
                if (ReferenceEquals(popup, sender))
                {
                    popup = null;
                }
            };
            popup.ShowInactiveNearTray();

            UpdateTrayText();
        }

        private void StartBreak()
        {
            reminderPending = false;
            breakEndsAt = DateTime.Now.AddSeconds(options.BreakSeconds);

            if (popup == null || popup.IsDisposed)
            {
                popup = new ReminderPopup();
                popup.ShowInactiveNearTray();
            }

            popup.ShowBreakCountdown(
                Text("\u6b63\u5728\u4f11\u606f"),
                Text("\u770b\u5411\u8fdc\u5904\uff0c\u8ba9\u773c\u775b\u653e\u677e\u3002"),
                Text("\u8df3\u8fc7\u4f11\u606f"),
                delegate { SkipReminder(); });

            UpdateTrayText();
        }

        private void Snooze()
        {
            reminderPending = false;
            breakEndsAt = null;
            isPaused = false;
            pausedUntil = null;
            ClosePopup();
            ScheduleReminderAfter(TimeSpan.FromMinutes(options.SnoozeMinutes));
            UpdateTrayText();
        }

        private void SkipReminder()
        {
            reminderPending = false;
            breakEndsAt = null;
            ClosePopup();
            ScheduleNextReminder();
            UpdateTrayText();
        }

        private void PauseFor(TimeSpan duration, bool showNotice)
        {
            isPaused = true;
            pausedUntil = DateTime.Now.Add(duration);
            reminderPending = false;
            breakEndsAt = null;
            ClosePopup();
            UpdateTrayText();

            if (showNotice)
            {
                if (duration.TotalMinutes >= 60)
                {
                    ShowInfoPopup(Text("\u5df2\u6682\u505c"), Text("\u63d0\u9192\u5df2\u6682\u505c 1 \u5c0f\u65f6\u3002"));
                }
                else
                {
                    ShowInfoPopup(Text("\u5df2\u6682\u505c"), Text("\u63d0\u9192\u5df2\u6682\u505c {0} \u5206\u949f\u3002", options.SnoozeMinutes));
                }
            }
        }

        private void ResumeReminders(bool showNotice)
        {
            isPaused = false;
            pausedUntil = null;
            reminderPending = false;
            breakEndsAt = null;
            ClosePopup();
            ScheduleNextReminder();
            UpdateTrayText();

            if (showNotice)
            {
                ShowInfoPopup(Text("\u5df2\u6062\u590d"), Text("\u4e0b\u6b21\u63d0\u9192\u5c06\u5728 {0} \u5206\u949f\u540e\u51fa\u73b0\u3002", options.IntervalMinutes));
            }
        }

        private void ScheduleNextReminder()
        {
            ScheduleReminderAfter(TimeSpan.FromMinutes(options.IntervalMinutes));
        }

        private void ScheduleReminderAfter(TimeSpan delay)
        {
            nextReminderAt = DateTime.Now.Add(delay);
        }

        private void ResetCountdown()
        {
            isPaused = false;
            pausedUntil = null;
            reminderPending = false;
            breakEndsAt = null;
            ClosePopup();
            ScheduleNextReminder();
            UpdateTrayText();
        }

        private void ResetCountdownFromHotkey()
        {
            ResetCountdown();
        }

        private void ShowDashboard()
        {
            if (dashboard == null || dashboard.IsDisposed)
            {
                dashboard = new DashboardForm(
                    delegate { return CurrentStatus(); },
                    delegate { ShowReminderPrompt(); },
                    delegate { PauseFor(TimeSpan.FromHours(1), true); },
                    delegate { ResumeReminders(true); },
                    delegate { ToggleStartup(); },
                    delegate { ExitThread(); },
                    appIcon,
                    delegate { return WinmmAudio.GetOutputDevices(); },
                    delegate { return SettingsManager.GetAudioDeviceName(); },
                    delegate(string deviceName) { SettingsManager.SetAudioDeviceName(deviceName); },
                    delegate { PlayNeedRestSound(); },
                    delegate { return options.IntervalMinutes; },
                    delegate { return options.BreakSeconds; },
                    delegate(int intervalMinutes, int breakSeconds) { UpdateTimingSettings(intervalMinutes, breakSeconds); },
                    delegate { return SettingsManager.GetHotkeySetting(); },
                    delegate(HotkeySetting setting) { UpdateHotkeySetting(setting); },
                    delegate { ResetCountdown(); },
                    delegate { return SettingsManager.IsTopCountdownEnabled(); },
                    delegate(bool enabled) { SetTopCountdownEnabled(enabled); });
                dashboard.FormClosed += delegate { dashboard = null; };
            }

            dashboard.UpdateStatus(CurrentStatus(), StartupManager.IsEnabled());
            dashboard.Show();
            dashboard.Activate();
        }

        private void ShowInfoPopup(string title, string message)
        {
            ClosePopup();
            popup = new ReminderPopup();
            popup.ShowInfo(title, message, Text("\u77e5\u9053\u4e86"));
            popup.FormClosed += delegate(object sender, FormClosedEventArgs e)
            {
                if (ReferenceEquals(popup, sender))
                {
                    popup = null;
                }
            };
            popup.ShowInactiveNearTray();
        }

        private void ClosePopup()
        {
            if (popup != null)
            {
                var currentPopup = popup;
                popup = null;
                if (!currentPopup.IsDisposed)
                {
                    currentPopup.Close();
                    currentPopup.Dispose();
                }
            }
        }

        private void ToggleStartup()
        {
            if (StartupManager.IsEnabled())
            {
                StartupManager.Disable();
            }
            else
            {
                StartupManager.Enable();
            }

            RefreshStartupMenu();
            if (dashboard != null && !dashboard.IsDisposed)
            {
                dashboard.UpdateStatus(CurrentStatus(), StartupManager.IsEnabled());
            }
        }

        private void UpdateTimingSettings(int intervalMinutes, int breakSeconds)
        {
            options.UpdateTimings(intervalMinutes, breakSeconds);
            SettingsManager.SetTimingSettings(options.IntervalMinutes, options.BreakSeconds);

            if (!breakEndsAt.HasValue)
            {
                ScheduleNextReminder();
            }

            UpdateTrayText();
            ShowInfoPopup(Text("\u8bbe\u7f6e\u5df2\u4fdd\u5b58"), Text("\u63d0\u9192\u95f4\u9694 {0} \u5206\u949f\uff0c\u4f11\u606f\u65f6\u957f {1} \u79d2\u3002", options.IntervalMinutes, options.BreakSeconds));
        }

        private void UpdateHotkeySetting(HotkeySetting setting)
        {
            if (setting == null || !setting.IsValid)
            {
                setting = HotkeySetting.Default;
            }

            SettingsManager.SetHotkeySetting(setting);
            if (globalHotkey != null)
            {
                globalHotkey.Register(setting);
            }

            ShowInfoPopup(Text("快捷键已保存"), Text("按 {0} 可直接重置提醒倒计时。", setting.DisplayText));
        }

        private void SetTopCountdownEnabled(bool enabled)
        {
            SettingsManager.SetTopCountdownEnabled(enabled);
            if (enabled)
            {
                ShowCountdownOverlay();
            }
            else
            {
                HideCountdownOverlay();
            }

            UpdateTrayText();
        }

        private void ShowCountdownOverlay()
        {
            if (countdownOverlay == null || countdownOverlay.IsDisposed)
            {
                countdownOverlay = new CountdownOverlayForm();
                countdownOverlay.ShowInactive();
            }
        }

        private void HideCountdownOverlay()
        {
            if (countdownOverlay != null)
            {
                var currentOverlay = countdownOverlay;
                countdownOverlay = null;
                if (!currentOverlay.IsDisposed)
                {
                    currentOverlay.Close();
                    currentOverlay.Dispose();
                }
            }
        }

        private void RefreshStartupMenu()
        {
            startupItem.Checked = StartupManager.IsEnabled();
        }

        private void UpdateTrayText()
        {
            var status = CurrentStatus();
            var text = Text("20-20-20 \u62a4\u773c\u63d0\u9192 - {0}", status);
            notifyIcon.Text = text.Length > 63 ? text.Substring(0, 63) : text;
            statusItem.Text = status;
            resumeItem.Enabled = isPaused;
            RefreshStartupMenu();

            if (dashboard != null && !dashboard.IsDisposed)
            {
                dashboard.UpdateStatus(status, StartupManager.IsEnabled());
            }

            if (popup != null && !popup.IsDisposed && breakEndsAt.HasValue)
            {
                popup.UpdateCountdown(FormatRemaining(breakEndsAt.Value - DateTime.Now));
            }

            if (SettingsManager.IsTopCountdownEnabled())
            {
                ShowCountdownOverlay();
                if (countdownOverlay != null && !countdownOverlay.IsDisposed)
                {
                    countdownOverlay.UpdateCountdown(CurrentCompactCountdown());
                }
            }
            else
            {
                HideCountdownOverlay();
            }
        }

        public void RunSelfTestWorkflow()
        {
            var devices = WinmmAudio.GetOutputDevices();
            if (devices == null || devices.Length == 0)
            {
                throw new InvalidOperationException("No audio output devices were returned.");
            }

            ShowReminderPrompt();
            SkipReminder();
            ShowReminderPrompt();
            StartBreak();
            SkipReminder();
            ShowInfoPopup(Text("\u81ea\u68c0"), Text("\u9762\u677f\u5173\u95ed\u6d41\u7a0b\u6b63\u5e38\u3002"));
            ClosePopup();
        }

        private string CurrentCompactCountdown()
        {
            var now = DateTime.Now;

            if (isPaused && pausedUntil.HasValue && pausedUntil.Value > now)
            {
                return FormatRemaining(pausedUntil.Value - now);
            }

            if (reminderPending)
            {
                return Text("待确认");
            }

            if (breakEndsAt.HasValue && breakEndsAt.Value > now)
            {
                return FormatRemaining(breakEndsAt.Value - now);
            }

            return FormatRemaining(nextReminderAt - now);
        }

        private string CurrentStatus()
        {
            var now = DateTime.Now;

            if (isPaused && pausedUntil.HasValue && pausedUntil.Value > now)
            {
                return Text("\u5df2\u6682\u505c\uff0c\u5269\u4f59 {0}", FormatRemaining(pausedUntil.Value - now));
            }

            if (reminderPending)
            {
                return Text("\u7b49\u5f85\u4f60\u786e\u8ba4\u5f00\u59cb\u4f11\u606f");
            }

            if (breakEndsAt.HasValue && breakEndsAt.Value > now)
            {
                return Text("\u4f11\u606f\u4e2d\uff0c\u5269\u4f59 {0}", FormatRemaining(breakEndsAt.Value - now));
            }

            return Text("\u4e0b\u6b21\u63d0\u9192 {0}", FormatRemaining(nextReminderAt - now));
        }

        private static string FormatRemaining(TimeSpan span)
        {
            if (span.TotalSeconds < 0)
            {
                return "00:00";
            }

            var totalSeconds = (int)Math.Ceiling(span.TotalSeconds);
            return string.Format("{0:00}:{1:00}", totalSeconds / 60, totalSeconds % 60);
        }

        internal static string Text(string value, params object[] args)
        {
            return args == null || args.Length == 0 ? value : string.Format(value, args);
        }

        private void PlayNeedRestSound()
        {
            if (options.SelfTest)
            {
                return;
            }

            try
            {
                soundTheme.PlayNeedRest();
            }
            catch
            {
            }
        }

        private void PlayBreakFinishedSound()
        {
            if (options.SelfTest)
            {
                return;
            }

            try
            {
                soundTheme.PlayBreakFinished();
            }
            catch
            {
            }
        }
    }

    internal sealed class CountdownOverlayForm : Form
    {
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WM_NCHITTEST = 0x0084;
        private const int HTTRANSPARENT = -1;
        private readonly Label countdownLabel;
        private string lastText = string.Empty;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        public CountdownOverlayForm()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Size = new Size(92, 22);
            BackColor = Color.FromArgb(250, 252, 252);
            Opacity = 0.34;
            Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);

            countdownLabel = new Label();
            countdownLabel.Dock = DockStyle.Fill;
            countdownLabel.TextAlign = ContentAlignment.MiddleCenter;
            countdownLabel.ForeColor = Color.FromArgb(52, 61, 68);
            countdownLabel.BackColor = BackColor;
            countdownLabel.UseCompatibleTextRendering = false;
            Controls.Add(countdownLabel);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST)
            {
                m.Result = new IntPtr(HTTRANSPARENT);
                return;
            }

            base.WndProc(ref m);
        }

        public void ShowInactive()
        {
            PositionAtTopCenter();
            Show();
        }

        public void UpdateCountdown(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                value = "--:--";
            }

            if (!string.Equals(lastText, value, StringComparison.Ordinal))
            {
                lastText = value;
                countdownLabel.Text = value;
            }

            if (!Visible)
            {
                ShowInactive();
                return;
            }

            TopMost = true;
            PositionAtTopCenter();
        }

        private void PositionAtTopCenter()
        {
            Rectangle area = ActiveWorkingArea();
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + 2);
        }

        private static Rectangle ActiveWorkingArea()
        {
            try
            {
                IntPtr foreground = GetForegroundWindow();
                if (foreground != IntPtr.Zero)
                {
                    return Screen.FromHandle(foreground).WorkingArea;
                }
            }
            catch
            {
            }

            return Screen.PrimaryScreen.WorkingArea;
        }
    }

    internal sealed class GlobalHotkeyWindow : Form
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HotkeyId = 202020;
        private readonly Action onHotkey;
        private bool registered;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public GlobalHotkeyWindow(Action onHotkey)
        {
            this.onHotkey = onHotkey;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(1, 1);
            Opacity = 0;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public void Register(HotkeySetting setting)
        {
            UnregisterCurrent();
            if (setting == null || !setting.IsValid)
            {
                return;
            }

            IntPtr handle = Handle;
            registered = RegisterHotKey(handle, HotkeyId, (uint)setting.Modifiers, (uint)setting.Key);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                if (onHotkey != null)
                {
                    onHotkey();
                }
                return;
            }

            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UnregisterCurrent();
            }

            base.Dispose(disposing);
        }

        private void UnregisterCurrent()
        {
            if (registered && IsHandleCreated)
            {
                UnregisterHotKey(Handle, HotkeyId);
                registered = false;
            }
        }
    }

    internal sealed class ReminderPopup : Form
    {
        private Label titleLabel;
        private Label messageLabel;
        private Label countdownLabel;
        private FlowLayoutPanel buttonPanel;
        private System.Windows.Forms.Timer autoCloseTimer;
        private EyeBadgeControl badge;
        private Panel contentPanel;

        public ReminderPopup()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(245, 248, 250);
            ForeColor = Color.FromArgb(29, 36, 45);
            Size = new Size(390, 230);
            Padding = new Padding(1);

            var borderPanel = new Panel();
            borderPanel.Dock = DockStyle.Fill;
            borderPanel.BackColor = Color.FromArgb(42, 120, 110);
            Controls.Add(borderPanel);

            contentPanel = new Panel();
            contentPanel.Dock = DockStyle.Fill;
            contentPanel.Padding = new Padding(22, 18, 22, 18);
            contentPanel.BackColor = Color.FromArgb(249, 251, 250);
            borderPanel.Controls.Add(contentPanel);

            titleLabel = new Label();
            titleLabel.AutoSize = false;
            titleLabel.AutoEllipsis = false;
            titleLabel.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
            titleLabel.ForeColor = Color.FromArgb(24, 73, 68);
            titleLabel.Location = new Point(22, 16);
            titleLabel.Size = new Size(282, 30);
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            contentPanel.Controls.Add(titleLabel);

            badge = new EyeBadgeControl();
            badge.Location = new Point(320, 17);
            badge.Size = new Size(42, 42);
            contentPanel.Controls.Add(badge);

            messageLabel = new Label();
            messageLabel.AutoSize = false;
            messageLabel.AutoEllipsis = false;
            messageLabel.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            messageLabel.ForeColor = Color.FromArgb(72, 84, 96);
            messageLabel.Location = new Point(22, 56);
            messageLabel.Size = new Size(336, 52);
            messageLabel.TextAlign = ContentAlignment.TopLeft;
            contentPanel.Controls.Add(messageLabel);

            countdownLabel = new Label();
            countdownLabel.AutoSize = false;
            countdownLabel.Font = new Font("Segoe UI", 26F, FontStyle.Bold);
            countdownLabel.ForeColor = Color.FromArgb(42, 120, 110);
            countdownLabel.Location = new Point(22, 108);
            countdownLabel.Size = new Size(336, 64);
            countdownLabel.TextAlign = ContentAlignment.MiddleLeft;
            countdownLabel.Visible = false;
            contentPanel.Controls.Add(countdownLabel);

            buttonPanel = new FlowLayoutPanel();
            buttonPanel.FlowDirection = FlowDirection.LeftToRight;
            buttonPanel.WrapContents = true;
            buttonPanel.AutoScroll = false;
            buttonPanel.TabStop = false;
            buttonPanel.Location = new Point(22, 162);
            buttonPanel.Size = new Size(336, 38);
            contentPanel.Controls.Add(buttonPanel);

            ApplyLayout();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_NOACTIVATE = 0x08000000;
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public void ShowInactiveNearTray()
        {
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            FitToArea(area);
            Location = ClampToArea(area, new Point(area.Right - Width - 18, area.Bottom - Height - 18));
            Show();
        }

        public void ShowReminder(string title, string message, string primaryText, string secondaryText, string tertiaryText, EventHandler primary, EventHandler secondary, EventHandler tertiary)
        {
            ResetButtons();
            titleLabel.Text = title;
            messageLabel.Text = message;
            countdownLabel.Visible = false;
            ConfigureButton(primaryText, primary, Color.FromArgb(42, 120, 110), Color.White);
            ConfigureButton(secondaryText, secondary, Color.FromArgb(232, 238, 236), Color.FromArgb(42, 62, 70));
            ConfigureButton(tertiaryText, tertiary, Color.FromArgb(249, 251, 250), Color.FromArgb(82, 94, 104));
            Size = new Size(440, 258);
            FitToArea(Screen.FromPoint(Cursor.Position).WorkingArea);
            ApplyLayout();
        }

        public void ShowBreakCountdown(string title, string message, string primaryText, EventHandler primary)
        {
            ResetButtons();
            titleLabel.Text = title;
            messageLabel.Text = message;
            countdownLabel.Text = "00:20";
            countdownLabel.Visible = true;
            ConfigureButton(primaryText, primary, Color.FromArgb(232, 238, 236), Color.FromArgb(42, 62, 70));
            Size = new Size(440, 292);
            FitToArea(Screen.FromPoint(Cursor.Position).WorkingArea);
            ApplyLayout();
        }

        public void ShowInfo(string title, string message, string primaryText)
        {
            ResetButtons();
            titleLabel.Text = title;
            messageLabel.Text = message;
            countdownLabel.Visible = false;
            ConfigureButton(primaryText, delegate { Close(); }, Color.FromArgb(42, 120, 110), Color.White);
            Size = new Size(440, 230);
            FitToArea(Screen.FromPoint(Cursor.Position).WorkingArea);
            ApplyLayout();

            autoCloseTimer = new System.Windows.Forms.Timer();
            autoCloseTimer.Interval = 9000;
            autoCloseTimer.Tick += delegate
            {
                autoCloseTimer.Stop();
                Close();
            };
            autoCloseTimer.Start();
        }

        public void UpdateCountdown(string value)
        {
            if (countdownLabel.Visible)
            {
                countdownLabel.Text = value;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && autoCloseTimer != null)
            {
                autoCloseTimer.Stop();
                autoCloseTimer.Dispose();
                autoCloseTimer = null;
            }

            base.Dispose(disposing);
        }

        private Button CreateButton(Color backColor, Color foreColor)
        {
            var button = new Button();
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = backColor;
            button.ForeColor = foreColor;
            button.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.MinimumSize = new Size(110, 36);
            button.Padding = new Padding(12, 0, 12, 0);
            button.Margin = new Padding(0, 0, 8, 8);
            button.Cursor = Cursors.Hand;
            button.TabStop = true;
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.MouseOverBackColor = Blend(backColor, Color.White, 0.16F);
            button.FlatAppearance.MouseDownBackColor = Blend(backColor, Color.Black, 0.08F);
            return button;
        }

        private void FitToArea(Rectangle area)
        {
            int maxWidth = Math.Max(300, area.Width - 24);
            int maxHeight = Math.Max(190, area.Height - 24);
            int targetWidth = Math.Min(Width, maxWidth);
            int targetHeight = Math.Min(Height, maxHeight);
            int requiredHeight = EstimateRequiredHeight(targetWidth);
            targetHeight = Math.Min(maxHeight, Math.Max(targetHeight, requiredHeight));

            if (targetWidth < 370 && buttonPanel != null && buttonPanel.Controls.Count > 1)
            {
                targetHeight = Math.Min(maxHeight, Math.Max(targetHeight, 314));
            }

            if (countdownLabel != null && countdownLabel.Visible)
            {
                targetHeight = Math.Min(maxHeight, Math.Max(targetHeight, 292));
            }

            Size = new Size(Math.Max(300, targetWidth), Math.Max(190, targetHeight));
            ApplyLayout();
        }

        private Point ClampToArea(Rectangle area, Point desired)
        {
            int x = Math.Max(area.Left + 8, Math.Min(desired.X, area.Right - Width - 8));
            int y = Math.Max(area.Top + 8, Math.Min(desired.Y, area.Bottom - Height - 8));
            return new Point(x, y);
        }

        private void ApplyLayout()
        {
            if (contentPanel == null || buttonPanel == null)
            {
                return;
            }

            int width = Math.Max(260, contentPanel.ClientSize.Width);
            int height = Math.Max(170, contentPanel.ClientSize.Height);
            int pad = width < 340 ? 16 : 22;
            int badgeSize = width < 340 ? 34 : 42;
            int contentWidth = Math.Max(220, width - pad * 2);
            int titleWidth = Math.Max(160, width - pad * 3 - badgeSize);
            int titleHeight = MeasureWrappedTextHeight(titleLabel.Text, titleLabel.Font, titleWidth, width < 340 ? 42 : 34);
            int buttonHeight = PreferredButtonHeight(contentWidth);
            int countdownHeight = Math.Max(64, (int)Math.Ceiling(countdownLabel.Font.GetHeight() + 22));

            titleLabel.Location = new Point(pad, 14);
            titleLabel.Size = new Size(titleWidth, titleHeight);
            badge.Location = new Point(width - pad - badgeSize, 15);
            badge.Size = new Size(badgeSize, badgeSize);

            messageLabel.Location = new Point(pad, titleLabel.Bottom + 8);
            int buttonTop = height - buttonHeight - 16;
            int reservedCountdown = countdownLabel.Visible ? countdownHeight + 14 : 0;
            int availableMessageHeight = Math.Max(42, buttonTop - reservedCountdown - messageLabel.Top);
            int measuredMessageHeight = MeasureWrappedTextHeight(messageLabel.Text, messageLabel.Font, contentWidth, 42);
            messageLabel.Size = new Size(contentWidth, Math.Min(availableMessageHeight, Math.Max(42, measuredMessageHeight)));

            if (countdownLabel.Visible)
            {
                countdownLabel.Location = new Point(pad, messageLabel.Bottom + 8);
                countdownLabel.Size = new Size(contentWidth, countdownHeight);
            }

            buttonPanel.WrapContents = true;
            buttonPanel.Location = new Point(pad, buttonTop);
            buttonPanel.Size = new Size(contentWidth, buttonHeight);
        }

        private int EstimateRequiredHeight(int totalWidth)
        {
            int width = Math.Max(260, totalWidth - 2);
            int pad = width < 340 ? 16 : 22;
            int badgeSize = width < 340 ? 34 : 42;
            int contentWidth = Math.Max(220, width - pad * 2);
            int titleWidth = Math.Max(160, width - pad * 3 - badgeSize);
            int titleHeight = MeasureWrappedTextHeight(titleLabel.Text, titleLabel.Font, titleWidth, width < 340 ? 42 : 34);
            int messageHeight = MeasureWrappedTextHeight(messageLabel.Text, messageLabel.Font, contentWidth, 42);
            int countdownBlock = countdownLabel.Visible ? Math.Max(64, (int)Math.Ceiling(countdownLabel.Font.GetHeight() + 22)) + 14 : 0;
            return 14 + titleHeight + 8 + messageHeight + countdownBlock + PreferredButtonHeight(contentWidth) + 34;
        }

        private int PreferredButtonHeight(int width)
        {
            if (buttonPanel == null || buttonPanel.Controls.Count == 0)
            {
                return 40;
            }

            var preferred = buttonPanel.GetPreferredSize(new Size(Math.Max(120, width), 0));
            return Math.Max(40, Math.Min(130, preferred.Height));
        }

        private static int MeasureWrappedTextHeight(string text, Font font, int width, int minimumHeight)
        {
            var measured = TextRenderer.MeasureText(
                string.IsNullOrEmpty(text) ? " " : text,
                font,
                new Size(Math.Max(80, width), 1000),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            return Math.Max(minimumHeight, measured.Height + 6);
        }

        private static Color Blend(Color baseColor, Color overlayColor, float amount)
        {
            amount = Math.Max(0F, Math.Min(1F, amount));
            int r = (int)Math.Round(baseColor.R + (overlayColor.R - baseColor.R) * amount);
            int g = (int)Math.Round(baseColor.G + (overlayColor.G - baseColor.G) * amount);
            int b = (int)Math.Round(baseColor.B + (overlayColor.B - baseColor.B) * amount);
            return Color.FromArgb(r, g, b);
        }

        private void ResetButtons()
        {
            if (autoCloseTimer != null)
            {
                autoCloseTimer.Stop();
                autoCloseTimer.Dispose();
                autoCloseTimer = null;
            }

            buttonPanel.Controls.Clear();
        }

        private void ConfigureButton(string text, EventHandler handler, Color backColor, Color foreColor)
        {
            var button = CreateButton(backColor, foreColor);
            button.Text = text;
            button.Click += handler;
            buttonPanel.Controls.Add(button);
        }
    }

    internal sealed class EyeBadgeControl : Control
    {
        public EyeBadgeControl()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            IconFactory.DrawReminderBadge(e.Graphics, new RectangleF(1, 1, Width - 2, Height - 2));
        }
    }

    internal sealed class DashboardForm : Form
    {
        private readonly Func<string> getStatus;
        private readonly Action remindNow;
        private readonly Action pauseHour;
        private readonly Action resume;
        private readonly Action toggleStartup;
        private readonly Action exit;
        private readonly Func<AudioDeviceInfo[]> getAudioDevices;
        private readonly Func<string> getSelectedAudioDevice;
        private readonly Action<string> selectAudioDevice;
        private readonly Action testAudio;
        private readonly Func<int> getIntervalMinutes;
        private readonly Func<int> getBreakSeconds;
        private readonly Action<int, int> saveTimingSettings;
        private readonly Func<HotkeySetting> getHotkeySetting;
        private readonly Action<HotkeySetting> saveHotkeySetting;
        private readonly Action resetCountdown;
        private readonly Func<bool> getTopCountdownEnabled;
        private readonly Action<bool> setTopCountdownEnabled;
        private Label statusLabel;
        private Label startupLabel;
        private ComboBox audioDeviceCombo;
        private NumericUpDown intervalInput;
        private NumericUpDown breakInput;
        private TextBox hotkeyBox;
        private Button topCountdownButton;
        private HotkeySetting pendingHotkey;
        private bool updatingAudioDevices;

        public DashboardForm(
            Func<string> getStatus,
            Action remindNow,
            Action pauseHour,
            Action resume,
            Action toggleStartup,
            Action exit,
            Icon appIcon,
            Func<AudioDeviceInfo[]> getAudioDevices,
            Func<string> getSelectedAudioDevice,
            Action<string> selectAudioDevice,
            Action testAudio,
            Func<int> getIntervalMinutes,
            Func<int> getBreakSeconds,
            Action<int, int> saveTimingSettings,
            Func<HotkeySetting> getHotkeySetting,
            Action<HotkeySetting> saveHotkeySetting,
            Action resetCountdown,
            Func<bool> getTopCountdownEnabled,
            Action<bool> setTopCountdownEnabled)
        {
            this.getStatus = getStatus;
            this.remindNow = remindNow;
            this.pauseHour = pauseHour;
            this.resume = resume;
            this.toggleStartup = toggleStartup;
            this.exit = exit;
            this.getAudioDevices = getAudioDevices;
            this.getSelectedAudioDevice = getSelectedAudioDevice;
            this.selectAudioDevice = selectAudioDevice;
            this.testAudio = testAudio;
            this.getIntervalMinutes = getIntervalMinutes;
            this.getBreakSeconds = getBreakSeconds;
            this.saveTimingSettings = saveTimingSettings;
            this.getHotkeySetting = getHotkeySetting;
            this.saveHotkeySetting = saveHotkeySetting;
            this.resetCountdown = resetCountdown;
            this.getTopCountdownEnabled = getTopCountdownEnabled;
            this.setTopCountdownEnabled = setTopCountdownEnabled;

            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Icon = appIcon;
            Text = ReminderContext.Text("20-20-20 \u62a4\u773c\u63d0\u9192");
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            ClientSize = FitDashboardClientSize();
            MinimumSize = new Size(430, 460);
            AutoScroll = true;
            AutoScrollMinSize = new Size(500, 600);
            BackColor = Color.FromArgb(249, 251, 250);
            Font = new Font("Microsoft YaHei UI", 9.5F);

            var title = new Label();
            title.Text = ReminderContext.Text("20-20-20 \u62a4\u773c\u63d0\u9192");
            title.Font = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(24, 73, 68);
            title.Location = new Point(24, 22);
            title.Size = new Size(360, 34);
            Controls.Add(title);

            var badge = new EyeBadgeControl();
            badge.Location = new Point(400, 20);
            badge.Size = new Size(46, 46);
            Controls.Add(badge);

            var subtitle = new Label();
            subtitle.Text = ReminderContext.Text("\u4e0d\u62a2\u7126\u70b9\u7684\u6258\u76d8\u63d0\u9192\uff0c\u4f11\u606f\u9700\u8981\u4f60\u786e\u8ba4\u540e\u624d\u5f00\u59cb\u8ba1\u65f6\u3002");
            subtitle.ForeColor = Color.FromArgb(72, 84, 96);
            subtitle.Location = new Point(26, 62);
            subtitle.Size = new Size(410, 42);
            Controls.Add(subtitle);

            statusLabel = new Label();
            statusLabel.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            statusLabel.ForeColor = Color.FromArgb(38, 73, 80);
            statusLabel.Location = new Point(26, 118);
            statusLabel.Size = new Size(410, 28);
            Controls.Add(statusLabel);

            startupLabel = new Label();
            startupLabel.ForeColor = Color.FromArgb(72, 84, 96);
            startupLabel.Location = new Point(26, 150);
            startupLabel.Size = new Size(410, 24);
            Controls.Add(startupLabel);

            var intervalLabel = new Label();
            intervalLabel.Text = ReminderContext.Text("\u63d0\u9192\u95f4\u9694\uff08\u5206\u949f\uff09");
            intervalLabel.ForeColor = Color.FromArgb(72, 84, 96);
            intervalLabel.Location = new Point(26, 184);
            intervalLabel.Size = new Size(130, 24);
            Controls.Add(intervalLabel);

            intervalInput = new NumericUpDown();
            intervalInput.Minimum = 1;
            intervalInput.Maximum = 180;
            intervalInput.Value = Math.Max(intervalInput.Minimum, Math.Min(intervalInput.Maximum, getIntervalMinutes()));
            intervalInput.Location = new Point(26, 212);
            intervalInput.Size = new Size(110, 30);
            Controls.Add(intervalInput);

            var breakLabel = new Label();
            breakLabel.Text = ReminderContext.Text("\u4f11\u606f\u65f6\u957f\uff08\u79d2\uff09");
            breakLabel.ForeColor = Color.FromArgb(72, 84, 96);
            breakLabel.Location = new Point(166, 184);
            breakLabel.Size = new Size(130, 24);
            Controls.Add(breakLabel);

            breakInput = new NumericUpDown();
            breakInput.Minimum = 5;
            breakInput.Maximum = 600;
            breakInput.Value = Math.Max(breakInput.Minimum, Math.Min(breakInput.Maximum, getBreakSeconds()));
            breakInput.Location = new Point(166, 212);
            breakInput.Size = new Size(110, 30);
            Controls.Add(breakInput);

            AddButton(ReminderContext.Text("\u4fdd\u5b58\u65f6\u95f4"), 306, 211, delegate
            {
                saveTimingSettings((int)intervalInput.Value, (int)breakInput.Value);
                UpdateStatus(getStatus(), StartupManager.IsEnabled());
            });

            var audioLabel = new Label();
            audioLabel.Text = ReminderContext.Text("\u63d0\u793a\u97f3\u8f93\u51fa");
            audioLabel.ForeColor = Color.FromArgb(72, 84, 96);
            audioLabel.Location = new Point(26, 254);
            audioLabel.Size = new Size(410, 24);
            Controls.Add(audioLabel);

            audioDeviceCombo = new ComboBox();
            audioDeviceCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            audioDeviceCombo.Location = new Point(26, 282);
            audioDeviceCombo.Size = new Size(330, 30);
            audioDeviceCombo.SelectedIndexChanged += delegate
            {
                if (updatingAudioDevices)
                {
                    return;
                }

                var item = audioDeviceCombo.SelectedItem as AudioDeviceComboItem;
                if (item != null)
                {
                    selectAudioDevice(item.DeviceName);
                }
            };
            Controls.Add(audioDeviceCombo);

            AddButton(ReminderContext.Text("\u6d4b\u8bd5"), 372, 281, delegate { testAudio(); });

            var hotkeyLabel = new Label();
            hotkeyLabel.Text = ReminderContext.Text("重置倒计时快捷键");
            hotkeyLabel.ForeColor = Color.FromArgb(72, 84, 96);
            hotkeyLabel.Location = new Point(26, 326);
            hotkeyLabel.Size = new Size(410, 24);
            Controls.Add(hotkeyLabel);

            pendingHotkey = getHotkeySetting();
            hotkeyBox = new TextBox();
            hotkeyBox.ReadOnly = true;
            hotkeyBox.TabStop = true;
            hotkeyBox.Location = new Point(26, 354);
            hotkeyBox.Size = new Size(250, 30);
            hotkeyBox.Text = pendingHotkey.DisplayText;
            hotkeyBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                var candidate = HotkeySetting.FromKeyEvent(e.Modifiers, e.KeyCode);
                if (candidate.IsValid)
                {
                    pendingHotkey = candidate;
                    hotkeyBox.Text = pendingHotkey.DisplayText;
                }
                else
                {
                    hotkeyBox.Text = ReminderContext.Text("请按 Ctrl/Alt/Shift + 按键");
                }

                e.SuppressKeyPress = true;
            };
            Controls.Add(hotkeyBox);

            AddButton(ReminderContext.Text("保存快捷键"), 306, 353, delegate
            {
                saveHotkeySetting(pendingHotkey);
                pendingHotkey = getHotkeySetting();
                hotkeyBox.Text = pendingHotkey.DisplayText;
            });

            AddButton(ReminderContext.Text("\u7acb\u5373\u63d0\u9192"), 26, 406, delegate { remindNow(); UpdateStatus(getStatus(), StartupManager.IsEnabled()); });
            AddButton(ReminderContext.Text("\u6682\u505c 1 \u5c0f\u65f6"), 150, 406, delegate { pauseHour(); UpdateStatus(getStatus(), StartupManager.IsEnabled()); });
            AddButton(ReminderContext.Text("\u6062\u590d"), 274, 406, delegate { resume(); UpdateStatus(getStatus(), StartupManager.IsEnabled()); });
            AddButton(ReminderContext.Text("重置计时"), 26, 450, delegate { resetCountdown(); UpdateStatus(getStatus(), StartupManager.IsEnabled()); });
            AddButton(ReminderContext.Text("\u5f00\u673a\u81ea\u542f"), 150, 450, delegate { toggleStartup(); UpdateStatus(getStatus(), StartupManager.IsEnabled()); });
            AddButton(ReminderContext.Text("\u9000\u51fa"), 274, 450, delegate { exit(); });
            topCountdownButton = AddButton(ReminderContext.Text("关闭倒计时"), 26, 494, delegate
            {
                setTopCountdownEnabled(!getTopCountdownEnabled());
                RefreshTopCountdownButton();
            });

            RefreshTopCountdownButton();
            RefreshAudioDevices();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            KeepInsideWorkingArea();
        }

        public void UpdateStatus(string status, bool startupEnabled)
        {
            statusLabel.Text = status;
            startupLabel.Text = startupEnabled
                ? ReminderContext.Text("\u5f00\u673a\u81ea\u542f\uff1a\u5df2\u5f00\u542f")
                : ReminderContext.Text("\u5f00\u673a\u81ea\u542f\uff1a\u5df2\u5173\u95ed");
            RefreshTopCountdownButton();
        }

        private void RefreshTopCountdownButton()
        {
            if (topCountdownButton != null)
            {
                topCountdownButton.Text = getTopCountdownEnabled()
                    ? ReminderContext.Text("关闭倒计时")
                    : ReminderContext.Text("开启倒计时");
            }
        }

        private void RefreshAudioDevices()
        {
            updatingAudioDevices = true;
            try
            {
                audioDeviceCombo.Items.Clear();
                string selectedName = getSelectedAudioDevice() ?? string.Empty;
                int selectedIndex = 0;

                var devices = getAudioDevices();
                for (int i = 0; i < devices.Length; i++)
                {
                    string deviceName = devices[i].Id < 0 ? string.Empty : devices[i].Name;
                    string displayName = devices[i].Id < 0 ? ReminderContext.Text("\u7cfb\u7edf\u9ed8\u8ba4\u626c\u58f0\u5668") : devices[i].Name;
                    var item = new AudioDeviceComboItem(deviceName, displayName);
                    int index = audioDeviceCombo.Items.Add(item);
                    if (string.Equals(deviceName, selectedName, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedIndex = index;
                    }
                }

                if (audioDeviceCombo.Items.Count > 0)
                {
                    audioDeviceCombo.SelectedIndex = selectedIndex;
                }
            }
            finally
            {
                updatingAudioDevices = false;
            }
        }

        private Button AddButton(string text, int x, int y, EventHandler handler)
        {
            var button = new Button();
            button.Text = text;
            button.Location = new Point(x, y);
            button.Size = new Size(112, 36);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.FromArgb(42, 120, 110);
            button.ForeColor = Color.White;
            button.Cursor = Cursors.Hand;
            button.TabStop = true;
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(54, 139, 128);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(31, 98, 91);
            button.Click += handler;
            Controls.Add(button);
            button.BringToFront();
            return button;
        }

        private static Size FitDashboardClientSize()
        {
            var area = Screen.PrimaryScreen.WorkingArea;
            return new Size(
                Math.Min(540, Math.Max(420, area.Width - 80)),
                Math.Min(620, Math.Max(460, area.Height - 80)));
        }

        private void KeepInsideWorkingArea()
        {
            var area = Screen.FromControl(this).WorkingArea;
            int x = Math.Max(area.Left + 8, Math.Min(Left, area.Right - Width - 8));
            int y = Math.Max(area.Top + 8, Math.Min(Top, area.Bottom - Height - 8));
            Location = new Point(x, y);
        }

        private sealed class AudioDeviceComboItem
        {
            public readonly string DeviceName;
            private readonly string displayName;

            public AudioDeviceComboItem(string deviceName, string displayName)
            {
                DeviceName = deviceName ?? string.Empty;
                this.displayName = displayName ?? string.Empty;
            }

            public override string ToString()
            {
                return displayName;
            }
        }
    }
}
