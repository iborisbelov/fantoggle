using System;
using System.ComponentModel;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;

namespace FanToggle
{
    /// <summary>Something that Eco switches on and every other mode switches off.</summary>
    public interface IEcoLimit
    {
        /// <summary>True when the limit keeps the processor cooler, so that the fans can stay quiet.</summary>
        bool Cools { get; }
        void Set(bool eco);
    }

    public interface IPowerPlans
    {
        Guid Active { get; }
        void ReadBoost(Guid plan, out uint ac, out uint dc);
        void WriteBoost(Guid plan, uint ac, uint dc);
    }

    /// <summary>
    /// Turns Turbo Boost off in the active Windows power plan. The original values are saved first,
    /// so that they come back even if the program was killed while in Eco.
    /// </summary>
    public sealed class TurboLimit : IEcoLimit
    {
        const string Key = "TurboBackup";
        readonly IPowerPlans _plans;
        readonly ISettings _settings;

        public bool Cools { get { return true; } }

        public TurboLimit(IPowerPlans plans, ISettings settings) { _plans = plans; _settings = settings; }

        public void Set(bool eco)
        {
            Guid saved;
            uint ac, dc;
            bool have = TryParse(_settings.Get(Key), out saved, out ac, out dc);
            Guid active = _plans.Active;

            if (have && (!eco || saved != active))
            {
                _plans.WriteBoost(saved, ac, dc);
                _settings.Set(Key, null);
                have = false;
            }
            if (!eco) return;

            uint nowAc, nowDc;
            _plans.ReadBoost(active, out nowAc, out nowDc);
            if (nowAc == 0 && nowDc == 0) return;
            if (!have)
                _settings.Set(Key, string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}", active, nowAc, nowDc));
            _plans.WriteBoost(active, 0, 0);
        }

        static bool TryParse(string text, out Guid plan, out uint ac, out uint dc)
        {
            plan = Guid.Empty; ac = 0; dc = 0;
            if (text == null) return false;
            string[] p = text.Split('|');
            return p.Length == 3 && Guid.TryParse(p[0], out plan)
                && uint.TryParse(p[1], out ac) && uint.TryParse(p[2], out dc) && ac <= 6 && dc <= 6;
        }
    }

    public sealed class WindowsPowerPlans : IPowerPlans
    {
        static Guid Processor = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        static Guid Boost = new Guid("be337238-0d82-4146-a960-4f3749d470c7");

        public Guid Active
        {
            get
            {
                IntPtr p;
                Check(PowerGetActiveScheme(IntPtr.Zero, out p));
                try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); }
                finally { LocalFree(p); }
            }
        }

        public void ReadBoost(Guid plan, out uint ac, out uint dc)
        {
            Check(PowerReadACValueIndex(IntPtr.Zero, ref plan, ref Processor, ref Boost, out ac));
            Check(PowerReadDCValueIndex(IntPtr.Zero, ref plan, ref Processor, ref Boost, out dc));
        }

        public void WriteBoost(Guid plan, uint ac, uint dc)
        {
            Check(PowerWriteACValueIndex(IntPtr.Zero, ref plan, ref Processor, ref Boost, ac));
            Check(PowerWriteDCValueIndex(IntPtr.Zero, ref plan, ref Processor, ref Boost, dc));
            // Windows picks the new value up only when the plan is activated again.
            if (Active == plan) Check(PowerSetActiveScheme(IntPtr.Zero, ref plan));
        }

        static void Check(uint error) { if (error != 0) throw new Win32Exception((int)error); }

        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    }

    /// <summary>
    /// Puts the built-in screen at 60 Hz. The change is temporary: Windows keeps the user's own
    /// rate in its settings, and leaving Eco simply goes back to it.
    /// </summary>
    public sealed class RefreshLimit : IEcoLimit
    {
        const string Key = "RefreshLowered";
        const int Hz = 60, Current = -1, Saved = -2, Test = 2;
        const int FrequencyField = 0x400000;
        readonly ISettings _settings;

        public bool Cools { get { return false; } }

        public RefreshLimit(ISettings settings) { _settings = settings; }

        public void Set(bool eco)
        {
            bool lowered = _settings.Get(Key) != null;
            if (!eco && !lowered) return;
            string screen = BuiltInScreen();
            if (screen == null) return;
            DevMode now = NewMode();
            if (!EnumDisplaySettings(screen, Current, ref now)) return;

            if (eco)
            {
                if (now.Frequency <= Hz) return;
                now.Frequency = Hz;
                now.Fields = FrequencyField;
                if (ChangeDisplaySettingsEx(screen, ref now, IntPtr.Zero, Test, IntPtr.Zero) != 0) return;
                if (ChangeDisplaySettingsEx(screen, ref now, IntPtr.Zero, 0, IntPtr.Zero) == 0) _settings.Set(Key, "1");
            }
            else
            {
                DevMode own = NewMode();
                if (now.Frequency == Hz && EnumDisplaySettings(screen, Saved, ref own) && own.Frequency != Hz)
                {
                    now.Frequency = own.Frequency;
                    now.Fields = FrequencyField;
                    ChangeDisplaySettingsEx(screen, ref now, IntPtr.Zero, 0, IntPtr.Zero);
                }
                _settings.Set(Key, null);
            }
        }

        /// <summary>\\.\DISPLAYn of the laptop panel, or null when it is off.</summary>
        static string BuiltInScreen()
        {
            string panel = null; // hardware id such as LGD065D
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorConnectionParams"))
                    foreach (ManagementObject o in s.Get())
                    {
                        uint kind = Convert.ToUInt32(o["VideoOutputTechnology"]);
                        // 6 LVDS, 11 embedded DisplayPort, 13 embedded UDI, 0x80000000 internal
                        if (kind != 6 && kind != 11 && kind != 13 && kind != 0x80000000) continue;
                        string[] parts = ((string)o["InstanceName"]).Split('\\');
                        if (parts.Length > 1) { panel = parts[1]; break; }
                    }
            }
            catch (ManagementException) { return null; }
            if (panel == null) return null;

            DisplayDevice card = NewDevice();
            for (uint i = 0; EnumDisplayDevices(null, i, ref card, 0); i++, card = NewDevice())
            {
                if ((card.State & 1) == 0) continue; // not part of the desktop
                DisplayDevice monitor = NewDevice();
                for (uint m = 0; EnumDisplayDevices(card.Name, m, ref monitor, 0); m++, monitor = NewDevice())
                    if (monitor.Id.IndexOf("\\" + panel + "\\", StringComparison.OrdinalIgnoreCase) >= 0) return card.Name;
            }
            return null;
        }

        static DevMode NewMode() { DevMode m = new DevMode(); m.Size = (short)Marshal.SizeOf(typeof(DevMode)); return m; }
        static DisplayDevice NewDevice() { DisplayDevice d = new DisplayDevice(); d.Size = Marshal.SizeOf(typeof(DisplayDevice)); return d; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public short SpecVersion, DriverVersion, Size, DriverExtra;
            public int Fields, X, Y, Orientation, FixedOutput;
            public short Color, Duplex, YResolution, TTOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
            public short LogPixels;
            public int BitsPerPel, Width, Height, Flags, Frequency;
            public int IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public int State;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string RegistryKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DevMode info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, ref DevMode mode, IntPtr window, int flags, IntPtr param);
    }
}
