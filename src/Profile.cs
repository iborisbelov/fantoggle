using System;
using System.Globalization;

namespace FanToggle
{
    public enum PowerMode { Eco, Balanced, Performance }
    public enum FanMode { Auto, Max, Manual }

    /// <summary>What the user picked, and the BIOS codes that stand for it on board 878A.</summary>
    public sealed class Profile : IEquatable<Profile>
    {
        public static readonly Profile Default = new Profile(PowerMode.Balanced, FanMode.Auto, 2);

        public readonly PowerMode Mode;
        public readonly FanMode Fan;
        public readonly int Step;

        public Profile(PowerMode mode, FanMode fan, int step)
        {
            Mode = mode;
            Fan = fan;
            Step = Math.Max(0, Math.Min(StepCount(mode) - 1, step));
        }

        public static int StepCount(PowerMode mode) { return mode == PowerMode.Performance ? 3 : 5; }

        /// <summary>Changes the power mode and keeps the manual step at the same share of the scale.</summary>
        public Profile WithMode(PowerMode mode)
        {
            double share = Step / (double)(StepCount(Mode) - 1);
            return new Profile(mode, Fan, (int)Math.Round(share * (StepCount(mode) - 1), MidpointRounding.AwayFromZero));
        }

        public Profile WithFan(FanMode fan) { return new Profile(Mode, fan, Step); }
        public Profile WithStep(int step) { return new Profile(Mode, FanMode.Manual, step); }

        public byte BiosMode { get { return (byte)(Mode == PowerMode.Performance ? 0x31 : 0x30); } }

        /// <summary>
        /// Speed of the processor and graphics fans in hundreds of rpm, or null when the laptop decides.
        /// The ends of the scale are what this model does when idle and with max fan on.
        /// </summary>
        public byte[] FanLevels
        {
            get
            {
                if (Fan != FanMode.Manual) return null;
                double share = Step / (double)(StepCount(Mode) - 1);
                return new byte[] { (byte)Math.Round(31 + 28 * share), (byte)Math.Round(26 + 31 * share) };
            }
        }

        public bool Loudest { get { return Fan == FanMode.Max || (Fan == FanMode.Manual && Step == StepCount(Mode) - 1); } }

        public bool MaxFan { get { return Fan == FanMode.Max; } }

        /// <summary>Same choice as the Hub: extended TGP in Performance, Dynamic Boost in plain Balanced.</summary>
        public void GpuPower(bool onAc, out bool tgp, out bool dynamicBoost)
        {
            tgp = Mode == PowerMode.Performance;
            if (tgp) dynamicBoost = false;
            else if (!onAc) dynamicBoost = true;
            else dynamicBoost = Mode == PowerMode.Balanced;
        }

        public string Describe()
        {
            string fan = Fan == FanMode.Manual
                ? string.Format(CultureInfo.InvariantCulture, "Manual {0}/{1}", Step + 1, StepCount(Mode))
                : Fan.ToString();
            return Mode + ", " + fan;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0};{1};{2}", Mode, Fan, Step);
        }

        public static Profile Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return Default;
            string[] p = text.Split(';');
            PowerMode mode;
            FanMode fan;
            int step;
            if (p.Length != 3
                || !Enum.TryParse(p[0], out mode) || !Enum.IsDefined(typeof(PowerMode), mode)
                || !Enum.TryParse(p[1], out fan) || !Enum.IsDefined(typeof(FanMode), fan)
                || !int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out step))
                return Default;
            return new Profile(mode, fan, step);
        }

        public bool Equals(Profile other)
        {
            return other != null && other.Mode == Mode && other.Fan == Fan && other.Step == Step;
        }
        public override bool Equals(object obj) { return Equals(obj as Profile); }
        public override int GetHashCode() { return (int)Mode * 100 + (int)Fan * 10 + Step; }
    }
}
