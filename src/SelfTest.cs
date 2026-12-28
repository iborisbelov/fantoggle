using System;
using System.Threading;

namespace FanToggle
{
    /// <summary>Goes through real modes for about a minute and writes down what the hardware answers.</summary>
    static class SelfTest
    {
        public static void Run(Omen omen)
        {
            WindowsPowerPlans plans = new WindowsPowerPlans();
            RegistrySettings settings = new RegistrySettings();
            Controller c = new Controller(omen, settings, TrayApp.OnAc, () => DateTime.UtcNow, Sensors.CpuTemperature,
                new TurboLimit(plans, settings), new RefreshLimit(settings));
            Profile before = c.Applied;
            Log.Write("Self-test: design data " + BitConverter.ToString(omen.GetDesignData(), 0, 9) + ", fans " + omen.Heartbeat());
            Report(omen, plans, "before");

            Step(c, omen, plans, new Profile(PowerMode.Performance, FanMode.Manual, 2), 8);
            Step(c, omen, plans, new Profile(PowerMode.Performance, FanMode.Manual, 0), 7);
            Step(c, omen, plans, new Profile(PowerMode.Balanced, FanMode.Manual, 2), 6);
            Step(c, omen, plans, new Profile(PowerMode.Eco, FanMode.Auto, 0), 4);

            // A quiet step under full load: the laptop has to take over when it gets hot.
            bool stop = false;
            for (int i = 0; i < Environment.ProcessorCount; i++)
                new Thread(delegate() { while (!Volatile.Read(ref stop)) { } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
            Log.Write("   processor load on");
            c.Apply(new Profile(PowerMode.Performance, FanMode.Manual, 0));
            for (int i = 0; i < 5; i++) { Thread.Sleep(5000); c.Beat(); Report(omen, plans, "quiet step under load"); }
            Volatile.Write(ref stop, true);
            Step(c, omen, plans, before, 2);
            Log.Write("Self-test finished");
        }

        static void Step(Controller c, Omen omen, IPowerPlans plans, Profile p, int seconds)
        {
            c.Apply(p);
            Thread.Sleep(seconds * 1000);
            Report(omen, plans, p.Describe());
        }

        static void Report(Omen omen, IPowerPlans plans, string title)
        {
            try
            {
                byte[] fans = omen.GetFanLevels();
                uint ac, dc;
                plans.ReadBoost(plans.Active, out ac, out dc);
                Log.Write(string.Format("   {0}: max fan {1}, fan levels {2}/{3}, turbo {4}/{5}, temperature: ACPI {6}, Windows {7}, BIOS {8}", title,
                    omen.GetMaxFan() ? "on" : "off", fans[0], fans[1], ac, dc,
                    Sensors.Hottest(@"root\wmi", "MSAcpi_ThermalZoneTemperature", "CurrentTemperature"),
                    Sensors.Hottest(@"root\cimv2", "Win32_PerfRawData_Counters_ThermalZoneInformation", "HighPrecisionTemperature"), omen.GetTemperature()));
            }
            catch (BiosException e) { Log.Write("   " + title + ": cannot read back, " + e.Message); }
        }
    }
}
