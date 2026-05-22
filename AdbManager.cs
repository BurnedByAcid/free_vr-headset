using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace vr
{
    /// <summary>
    /// Manages ADB process lifecycle, device detection, and TCP port forwarding.
    ///
    /// Port layout:
    ///   27183 — video stream  : adb reverse tcp:27183 tcp:27183
    ///                           Android connects to localhost:27183 to receive H.264 stream
    ///   27184 — IMU data      : adb forward  tcp:27184 tcp:27184
    ///                           Windows connects to localhost:27184 to receive IMU JSON packets
    /// </summary>
    public class AdbManager : IDisposable
    {
        public const int VideoPort = 27183;
        public const int ImuPort   = 27184;

        public event Action<string> DeviceConnected;
        public event Action         DeviceDisconnected;
        public event Action<string> LogMessage;

        public string AdbPath      { get; private set; }
        public string DeviceSerial { get; private set; }
        public bool   IsConnected  => DeviceSerial != null;

        private CancellationTokenSource _pollCts;
        private bool _portsForwarded;

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>
        /// Locates adb.exe on PATH or beside the executable.
        /// Returns true if found.
        /// </summary>
        public bool DetectAdb()
        {
            // 1. Check beside the exe
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "adb.exe");
            if (File.Exists(local)) { AdbPath = local; return true; }

            // 2. Check PATH
            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim(), "adb.exe");
                    if (File.Exists(candidate)) { AdbPath = candidate; return true; }
                }
                catch { /* skip bad path entries */ }
            }

            AdbPath = null;
            return false;
        }

        /// <summary>
        /// Starts the ADB server and begins polling for a connected device.
        /// </summary>
        public void StartPolling()
        {
            if (AdbPath == null && !DetectAdb())
            {
                Log("adb.exe not found. Install Android Platform Tools and add to PATH.");
                return;
            }

            RunAdb("start-server");
            _pollCts = new CancellationTokenSource();
            Task.Run(() => PollLoop(_pollCts.Token));
        }

        /// <summary>
        /// Tears down port forwarding, stops polling.
        /// </summary>
        public void Stop()
        {
            _pollCts?.Cancel();
            TeardownPorts();
        }

        // ── Port forwarding ───────────────────────────────────────────────────

        public bool SetupPorts()
        {
            if (!IsConnected) return false;

            // adb reverse: Android localhost:VideoPort → PC localhost:VideoPort
            string rev = RunAdb($"-s {DeviceSerial} reverse tcp:{VideoPort} tcp:{VideoPort}");

            // adb forward: PC localhost:ImuPort → Android localhost:ImuPort
            string fwd = RunAdb($"-s {DeviceSerial} forward tcp:{ImuPort} tcp:{ImuPort}");

            _portsForwarded = true;
            Log($"Ports forwarded — video:{VideoPort} (reverse)  imu:{ImuPort} (forward)");
            return true;
        }

        public void TeardownPorts()
        {
            if (!_portsForwarded || AdbPath == null) return;
            try
            {
                if (DeviceSerial != null)
                {
                    RunAdb($"-s {DeviceSerial} reverse --remove tcp:{VideoPort}");
                    RunAdb($"-s {DeviceSerial} forward --remove tcp:{ImuPort}");
                }
            }
            catch { /* best‑effort */ }
            _portsForwarded = false;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private async Task PollLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    string output = RunAdb("devices");
                    string serial = ParseFirstDevice(output);

                    if (serial != null && serial != DeviceSerial)
                    {
                        DeviceSerial = serial;
                        Log($"Device connected: {serial}");
                        SetupPorts();
                        DeviceConnected?.Invoke(serial);
                    }
                    else if (serial == null && DeviceSerial != null)
                    {
                        Log("Device disconnected.");
                        TeardownPorts();
                        DeviceSerial = null;
                        DeviceDisconnected?.Invoke();
                    }
                }
                catch (Exception ex)
                {
                    Log($"Poll error: {ex.Message}");
                }

                await Task.Delay(2000, ct).ConfigureAwait(false);
            }
        }

        private static string ParseFirstDevice(string adbDevicesOutput)
        {
            foreach (string line in adbDevicesOutput.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("List of devices")) continue;

                // line format: "<serial>\t<state>"
                Match m = Regex.Match(trimmed, @"^(\S+)\s+device$");
                if (m.Success) return m.Groups[1].Value;
            }
            return null;
        }

        private string RunAdb(string args)
        {
            var psi = new ProcessStartInfo(AdbPath, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError  = true,
                UseShellExecute        = false,
                CreateNoWindow         = true
            };

            using (var proc = Process.Start(psi))
            {
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit();
                return stdout + stderr;
            }
        }

        private void Log(string msg) => LogMessage?.Invoke(msg);

        public void Dispose() => Stop();
    }
}
