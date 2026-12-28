using System;
using System.Globalization;

namespace ModeFan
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

        /// <summary>The high digit is the fan level, the low digit is 1 for Performance.</summary>
        public byte BiosMode
        {
            get
            {
                int low = Mode == PowerMode.Performance ? 1 : 0;
                int level = Fan == FanMode.Manual ? Step + 1 : 3;
                return (byte)(level * 0x10 + low);
            }
        }

        public bool MaxFan { get { return Fan == FanMode.Max; } }

        /// <summary>Same choice as the Hub: extended TGP in Performance, Dynamic Boost in plain Balanced.</summary>
        public void GpuPower(bool onAc, out bool tgp, out bool dynamicBoost)
        {
            tgp = Mode == PowerMode.Performance;
            if (tgp) dynamicBoost = false;
            else if (!onAc) dynamicBoost = true;
            else dynamicBoost = Mode == PowerMode.Balanced && BiosMode == 0x30;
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
