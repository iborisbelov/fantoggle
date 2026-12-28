using System;
using System.Threading;

namespace FanToggle
{
    /// <summary>
    /// Owns the hardware. All BIOS calls run on one background thread; when several choices come in
    /// quickly (dragging the slider), only the latest one is sent.
    /// Manual sets the fan speed itself, so it also watches the temperature: when the processor gets hot, the fans go up
    /// step by step until it cools down. Handing them to the laptop is not enough: at 97 degrees in Balanced its own
    /// control stays between 3000 and 4200 rpm.
    /// </summary>
    public sealed class Controller : IDisposable
    {
        const string ProfileKey = "Profile";
        const int Hot = 90, Cool = 78;
        static readonly TimeSpan BeatEvery = TimeSpan.FromSeconds(30), WatchEvery = TimeSpan.FromSeconds(5);
        static readonly TimeSpan SensorLag = TimeSpan.FromSeconds(30);
        static readonly TimeSpan BiosForgets = TimeSpan.FromSeconds(100); // the BIOS reverts after 120 s of silence

        readonly Omen _omen;
        readonly IEcoLimit[] _limits;
        readonly ISettings _settings;
        readonly Func<bool> _onAc;
        readonly Func<DateTime> _now;
        readonly Func<int?> _temperature;

        readonly object _gate = new object();
        readonly AutoResetEvent _wake = new AutoResetEvent(false);
        Thread _thread;
        Profile _wanted;
        DateTime _reapplyAt = DateTime.MaxValue;
        bool _stop;

        DateTime _lastContact = DateTime.MinValue;
        bool _direct = true; // the fans follow our numbers; assumed at start, in case an earlier run was killed
        int _extra; // steps above the chosen one while the processor is hot
        DateTime _extraSince = DateTime.MinValue;

        /// <summary>The profile the BIOS accepted last.</summary>
        public Profile Applied { get; private set; }

        /// <summary>Raised on the background thread. The text is null when all went well.</summary>
        public event Action<Profile, string> Changed;

        public Controller(Omen omen, ISettings settings, Func<bool> onAc, Func<DateTime> now, Func<int?> temperature, params IEcoLimit[] limits)
        {
            _omen = omen; _settings = settings; _onAc = onAc; _now = now; _temperature = temperature; _limits = limits;
            Applied = Profile.Parse(settings.Get(ProfileKey));
        }

        public void Start()
        {
            _wanted = Applied;
            _thread = new Thread(Loop);
            _thread.IsBackground = true;
            _thread.Name = "BIOS";
            _thread.Start();
            _wake.Set();
        }

        public void Choose(Profile profile)
        {
            lock (_gate) _wanted = profile;
            _wake.Set();
        }

        /// <summary>After sleep or a change of power source the BIOS may have its own idea; say ours again.</summary>
        public void ReapplyIn(TimeSpan delay)
        {
            lock (_gate) _reapplyAt = _now() + delay;
            _wake.Set();
        }

        void Loop()
        {
            while (true)
            {
                Profile next;
                TimeSpan wait = Applied.Fan == FanMode.Manual ? WatchEvery : BeatEvery;
                lock (_gate)
                {
                    if (_stop) return;
                    next = _wanted;
                    _wanted = null;
                    if (_reapplyAt != DateTime.MaxValue)
                    {
                        TimeSpan left = _reapplyAt - _now();
                        if (left <= TimeSpan.Zero) { _reapplyAt = DateTime.MaxValue; if (next == null) next = Applied; }
                        else if (left < wait) wait = left;
                    }
                }
                if (next != null) Apply(next); else Beat();
                _wake.WaitOne(wait);
            }
        }

        /// <summary>Sends one profile now. Public so that tests and --selftest can call it without the thread.</summary>
        public bool Apply(Profile p)
        {
            string error = null;
            try
            {
                Send(p);
                Applied = p;
                _settings.Set(ProfileKey, p.ToString());
                Log.Write("OK " + p.Describe() + string.Format(" (0x{0:X2})", p.BiosMode));
            }
            catch (BiosException e)
            {
                error = Text.Get(e.Key, e.Detail);
                Log.Write("ERROR " + p.Describe() + ": " + e.Message);
                // Part of the new profile may have gone through: put the old one back whole.
                if (!p.Equals(Applied)) { try { Send(Applied); } catch (BiosException) { } }
            }
            SetLimits(Applied.Mode == PowerMode.Eco);
            Action<Profile, string> changed = Changed;
            if (changed != null) changed(Applied, error);
            return error == null;
        }

        void Send(Profile p)
        {
            bool tgp, boost;
            p.GpuPower(_onAc(), out tgp, out boost);
            _omen.SetMode(p.BiosMode);
            _omen.SetMaxFan(p.MaxFan);
            _omen.SetGpuPower(tgp, boost);
            _omen.Heartbeat();
            SetFans(p);
            _lastContact = _now();
        }

        void SetFans(Profile p)
        {
            byte[] levels = p.FanLevels;
            if (levels == null || p.Loudest) _extra = 0;
            else
            {
                int? t = _temperature();
                // Without a temperature nobody would notice the heat, so the laptop keeps control.
                levels = t == null ? null : p.WithStep(p.Step + ExtraSteps(p, t.Value)).FanLevels;
            }
            if (levels != null)
            {
                _omen.SetFanLevels(levels[0], levels[1]);
                _direct = true;
            }
            else if (_direct)
            {
                _omen.SetFanLevels(0, 0);
                _direct = false;
            }
        }

        /// <summary>Up a step at every check while hot; down a step only when the slow sensor had time to follow.</summary>
        int ExtraSteps(Profile p, int temperature)
        {
            int before = _extra;
            if (temperature >= Hot) _extra++;
            else if (temperature <= Cool && _now() - _extraSince >= SensorLag) _extra--;
            _extra = Math.Max(0, Math.Min(Profile.StepCount(p.Mode) - 1 - p.Step, _extra));
            if (_extra != before)
            {
                _extraSince = _now();
                Log.Write(string.Format("Processor {0} C, fans {1} above the chosen step", temperature, _extra));
            }
            return _extra;
        }

        /// <summary>Every 30 seconds, or 5 in Manual: keeps the mode alive, and repeats it when the BIOS had time to forget.</summary>
        public void Beat()
        {
            if (_now() - _lastContact > BiosForgets) { Apply(Applied); return; }
            try
            {
                _omen.Heartbeat();
                SetFans(Applied);
                _lastContact = _now();
            }
            catch (BiosException e) { Log.Write("ERROR heartbeat: " + e.Message); }
            if (Applied.Mode == PowerMode.Eco) SetLimits(true); // the user may have switched the power plan
        }

        void SetLimits(bool eco)
        {
            foreach (IEcoLimit limit in _limits)
            {
                try { limit.Set(eco); }
                catch (Exception e) { Log.Write("ERROR " + limit.GetType().Name + ": " + e.Message); }
            }
        }

        /// <summary>Stops the thread and takes the Eco limits off, since nobody will be left to do it.</summary>
        public void Dispose()
        {
            lock (_gate) _stop = true;
            _wake.Set();
            if (_thread != null) _thread.Join(5000);
            try { if (_direct) _omen.SetFanLevels(0, 0); } catch (BiosException) { }
            SetLimits(false);
        }
    }
}
