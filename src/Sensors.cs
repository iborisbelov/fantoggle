using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

// The program runs with administrator rights, so system libraries may come only from the system folder.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace FanToggle
{
    /// <summary>One reading. A value that could not be read is null.</summary>
    sealed class Sample
    {
        public int? CpuTemperature, CpuLoad, CpuFan, GpuTemperature, GpuLoad, GpuFan;
    }

    /// <summary>
    /// Temperatures, load and fan speed, without a driver of our own. Read only while the window is open:
    /// asking the graphics card all the time would keep it from sleeping.
    /// </summary>
    sealed class Sensors
    {
        readonly Omen _omen;
        volatile bool _on;
        int _round;
        long _idle, _total;

        public event Action<Sample> Read;

        public Sensors(Omen omen) { _omen = omen; }

        public void Start()
        {
            if (_on) return;
            _on = true;
            int round = Interlocked.Increment(ref _round);
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool gpu = Nvml.Open();
                CpuLoad();
                Thread.Sleep(200); // load is a difference between two moments
                while (_on && round == _round)
                {
                    Sample s = Take(gpu);
                    Action<Sample> read = Read;
                    if (_on && read != null) read(s);
                    for (int i = 0; i < 10 && _on; i++) Thread.Sleep(100);
                }
                if (gpu) Nvml.nvmlShutdown();
            });
        }

        public void Stop() { _on = false; }

        Sample Take(bool gpu)
        {
            Sample s = new Sample { CpuLoad = CpuLoad(), CpuTemperature = CpuTemperature() };
            if (gpu) Nvml.Fill(s);
            try
            {
                byte[] fans = _omen.GetFanLevels();
                s.CpuFan = fans[0] * 100;
                s.GpuFan = fans[1] * 100;
            }
            catch (BiosException) { }
            return s;
        }

        int? CpuLoad()
        {
            long idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return null;
            long total = kernel + user, busy = total - _total - (idle - _idle), all = total - _total; // kernel time includes idle
            bool first = _total == 0;
            _idle = idle;
            _total = total;
            if (first || all <= 0) return null;
            return (int)Math.Max(0, Math.Min(100, Math.Round(100.0 * busy / all)));
        }

        /// <summary>The warmest ACPI thermal zone; on this laptop there is one, by the processor.</summary>
        public static int? CpuTemperature()
        {
            return Hottest(@"root\wmi", "MSAcpi_ThermalZoneTemperature", "CurrentTemperature")
                ?? Hottest(@"root\cimv2", "Win32_PerfRawData_Counters_ThermalZoneInformation", "HighPrecisionTemperature"); // no administrator rights needed
        }

        public static int? Hottest(string scope, string table, string column)
        {
            int? best = null;
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, "SELECT " + column + " FROM " + table))
                    foreach (ManagementObject o in s.Get())
                    {
                        int c = (int)Math.Round(Convert.ToDouble(o[column]) / 10 - 273.15);
                        if (c > 5 && c < 120 && (best == null || c > best)) best = c;
                    }
            }
            catch (ManagementException) { }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
            return best;
        }

        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    }

    /// <summary>NVIDIA's own library, part of the graphics driver.</summary>
    static class Nvml
    {
        [StructLayout(LayoutKind.Sequential)] struct Load { public uint Gpu, Memory; }

        public static bool Open()
        {
            try { return nvmlInit_v2() == 0; }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        public static void Fill(Sample s)
        {
            IntPtr card;
            uint temperature;
            Load load;
            if (nvmlDeviceGetHandleByIndex_v2(0, out card) != 0) return;
            if (nvmlDeviceGetTemperature(card, 0, out temperature) == 0) s.GpuTemperature = (int)temperature;
            if (nvmlDeviceGetUtilizationRates(card, out load) == 0) s.GpuLoad = (int)load.Gpu;
        }

        [DllImport("nvml.dll")] static extern int nvmlInit_v2();
        [DllImport("nvml.dll")] public static extern int nvmlShutdown();
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr card);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr card, int sensor, out uint temperature);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr card, out Load load);
    }
}
