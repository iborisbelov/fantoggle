using System;
using System.Collections.Generic;
using System.Linq;

namespace FanToggle.Tests
{
    static class Tests
    {
        static int _failed, _run;

        static void Equal(object expected, object actual, string what)
        {
            _run++;
            if (Equals(expected, actual)) return;
            _failed++;
            Console.WriteLine("FAIL {0}\n     expected: {1}\n     actual:   {2}", what, expected, actual);
        }

        static Profile P(PowerMode m, FanMode f, int step) { return new Profile(m, f, step); }

        static int Main()
        {
            BiosCodes(); Steps(); Gpu(); Saved(); ApplySends(); Refused(); Sleep(); Heartbeat();
            Turbo(); TurboPlanSwitched(); TurboAfterCrash(); TurboAlreadyOff(); EcoLimitsFollowMode(); HeatGuard(); HeatGuardIsCalm(); KeepsQuiet(); HubStarts(); FansAreFreedAtExit();
            Translations(); LanguageOfWindows();
            Console.WriteLine("{0} checks, {1} failed", _run, _failed);
            return _failed == 0 ? 0 : 1;
        }

        static void BiosCodes()
        {
            Equal((byte)0x30, P(PowerMode.Eco, FanMode.Auto, 0).BiosMode, "Eco Auto");
            Equal((byte)0x30, P(PowerMode.Balanced, FanMode.Auto, 0).BiosMode, "Balanced Auto");
            Equal((byte)0x31, P(PowerMode.Performance, FanMode.Auto, 0).BiosMode, "Performance Auto");
            Equal((byte)0x30, P(PowerMode.Balanced, FanMode.Max, 4).BiosMode, "Balanced Max ignores the step");
            Equal((byte)0x31, P(PowerMode.Performance, FanMode.Max, 0).BiosMode, "Performance Max");
            Equal((byte)0x31, P(PowerMode.Performance, FanMode.Manual, 0).BiosMode, "Manual keeps the power mode");
            Equal("31,26 38,34 45,42 52,49 59,57", Levels(PowerMode.Balanced), "fan speeds of the five steps");
            Equal("31,26 38,34 45,42 52,49 59,57", Levels(PowerMode.Eco), "Eco has the same steps");
            Equal("31,26 45,42 59,57", Levels(PowerMode.Performance), "Performance: the last step is as loud as Max");
            Equal(null, P(PowerMode.Performance, FanMode.Auto, 2).FanLevels, "Auto leaves the fans to the laptop");
            Equal(true, P(PowerMode.Eco, FanMode.Max, 0).MaxFan, "Max turns max fan on");
            Equal(false, P(PowerMode.Eco, FanMode.Manual, 4).MaxFan, "Manual keeps max fan off");
        }

        static string Levels(PowerMode m)
        {
            return string.Join(" ", Enumerable.Range(0, Profile.StepCount(m)).Select(i => string.Join(",", P(m, FanMode.Manual, i).FanLevels)));
        }

        static void Steps()
        {
            Equal(2, P(PowerMode.Performance, FanMode.Manual, 9).Step, "step is capped");
            Equal(0, P(PowerMode.Balanced, FanMode.Manual, -3).Step, "step is not negative");
            Equal(2, P(PowerMode.Balanced, FanMode.Manual, 4).WithMode(PowerMode.Performance).Step, "loudest stays loudest");
            Equal(0, P(PowerMode.Balanced, FanMode.Manual, 0).WithMode(PowerMode.Performance).Step, "quietest stays quietest");
            Equal(2, P(PowerMode.Performance, FanMode.Manual, 1).WithMode(PowerMode.Eco).Step, "middle stays middle");
            Equal(FanMode.Manual, P(PowerMode.Eco, FanMode.Auto, 0).WithStep(1).Fan, "picking a step selects Manual");
        }

        static string GpuOf(Profile p, bool ac) { bool t, b; p.GpuPower(ac, out t, out b); return (t ? 1 : 0) + "," + (b ? 1 : 0); }

        static void Gpu()
        {
            Equal("1,0", GpuOf(P(PowerMode.Performance, FanMode.Auto, 0), true), "GPU Performance");
            Equal("1,0", GpuOf(P(PowerMode.Performance, FanMode.Manual, 0), false), "GPU Performance on battery");
            Equal("0,1", GpuOf(P(PowerMode.Balanced, FanMode.Auto, 0), true), "GPU Balanced Auto");
            Equal("0,1", GpuOf(P(PowerMode.Balanced, FanMode.Manual, 0), true), "GPU Balanced quiet");
            Equal("0,1", GpuOf(P(PowerMode.Balanced, FanMode.Manual, 0), false), "GPU Balanced quiet on battery");
            Equal("0,0", GpuOf(P(PowerMode.Eco, FanMode.Auto, 0), true), "GPU Eco");
            Equal("0,1", GpuOf(P(PowerMode.Eco, FanMode.Auto, 0), false), "GPU Eco on battery");
        }

        static void Saved()
        {
            Profile p = P(PowerMode.Eco, FanMode.Manual, 3);
            Equal(p, Profile.Parse(p.ToString()), "round trip");
            foreach (string bad in new[] { null, "", "Eco", "Turbo;Auto;1", "Eco;Auto;x", "7;Auto;1", "Eco;9;1", "Eco;Auto;-1", "Eco;Auto;1;2" })
                Equal(Profile.Default, Profile.Parse(bad), "damaged value '" + bad + "'");
        }

        sealed class Rig
        {
            public FakeBios Bios = new FakeBios();
            public MemorySettings Settings = new MemorySettings();
            public DateTime Now = new DateTime(2026, 1, 1);
            public Recorder Eco = new Recorder { Cools = true }, Screen = new Recorder();
            public int? Temperature = 60;
            public Controller Make() { return new Controller(new Omen(Bios), Settings, () => true, () => Now, () => Temperature, Eco, Screen); }
            public string Sent() { string s = string.Join(" ", Bios.Calls); Bios.Calls.Clear(); return s; }
        }

        sealed class Recorder : IEcoLimit
        {
            public List<bool> Seen = new List<bool>();
            public bool Cools { get; set; }
            public void Set(bool eco) { Seen.Add(eco); }
        }

        static void ApplySends()
        {
            Rig r = new Rig();
            Controller c = r.Make();
            Equal(true, c.Apply(P(PowerMode.Performance, FanMode.Max, 0)), "apply succeeds");
            Equal("1A:FF-31-00-00 27:01-00-00-00 22:01-00-01-57 10:00-00-00-00 2E:00-00-00-00", r.Sent(), "commands of Performance Max; leftovers of a killed run are cleared");
            c.Apply(P(PowerMode.Performance, FanMode.Manual, 2));
            Equal("1A:FF-31-00-00 27:00-00-00-00 22:01-00-01-57 10:00-00-00-00 2E:3B-39-00-00", r.Sent(), "Performance, loudest step: 5900 rpm at once");
            c.Apply(P(PowerMode.Performance, FanMode.Auto, 2));
            Equal(true, r.Sent().EndsWith("2E:00-00-00-00"), "Auto gives the fans back");
            c.Apply(P(PowerMode.Balanced, FanMode.Manual, 0));
            Equal("1A:FF-30-00-00 27:00-00-00-00 22:00-01-01-57 10:00-00-00-00 2E:1F-1A-00-00", r.Sent(), "commands of quiet Balanced");
            Equal(P(PowerMode.Balanced, FanMode.Manual, 0), r.Make().Applied, "choice survives a restart");
        }

        static void HeatGuard()
        {
            const string beat = "10:00-00-00-00";
            Rig r = new Rig(); Controller c = r.Make();
            c.Apply(P(PowerMode.Performance, FanMode.Manual, 0)); r.Sent();
            c.Beat(); Equal(beat + " 2E:1F-1A-00-00", r.Sent(), "a beat repeats the speed");
            r.Temperature = 90; c.Beat(); Equal(beat + " 2E:2D-2A-00-00", r.Sent(), "at 90 degrees the fans go one step up");
            r.Temperature = 97; c.Beat(); Equal(beat + " 2E:3B-39-00-00", r.Sent(), "still hot: up to the loudest step");
            c.Beat(); Equal(beat + " 2E:3B-39-00-00", r.Sent(), "never past the loudest step, never back to the laptop");
            r.Temperature = 85; r.Now = r.Now.AddSeconds(40); c.Beat(); Equal(beat + " 2E:3B-39-00-00", r.Sent(), "they stay up while it is still warm");
            r.Temperature = 78; c.Beat(); Equal(beat + " 2E:2D-2A-00-00", r.Sent(), "one step down after cooling");
            r.Now = r.Now.AddSeconds(5); c.Beat(); Equal(beat + " 2E:2D-2A-00-00", r.Sent(), "the next step down waits for the slow sensor");
            r.Now = r.Now.AddSeconds(30); c.Beat(); Equal(beat + " 2E:1F-1A-00-00", r.Sent(), "the chosen step returns");
            Equal(P(PowerMode.Performance, FanMode.Manual, 0), c.Applied, "the choice itself never changed");
            r.Temperature = null; c.Beat(); Equal(beat + " 2E:00-00-00-00", r.Sent(), "no temperature: the laptop decides");

            r = new Rig(); r.Temperature = 97; c = r.Make();
            c.Apply(P(PowerMode.Balanced, FanMode.Manual, 0)); r.Sent();
            c.Beat(); c.Beat(); r.Sent(); c.Beat();
            Equal(beat + " 2E:3B-39-00-00", r.Sent(), "from the quietest of five steps to the loudest in four checks");
            c.Apply(P(PowerMode.Balanced, FanMode.Auto, 0)); r.Sent(); r.Temperature = 60;
            c.Apply(P(PowerMode.Balanced, FanMode.Manual, 0));
            Equal(true, r.Sent().EndsWith("2E:1F-1A-00-00"), "Auto in between forgets the extra steps");

            r = new Rig(); r.Temperature = 97; c = r.Make();
            c.Apply(P(PowerMode.Performance, FanMode.Manual, 2));
            Equal(true, r.Sent().EndsWith("2E:3B-39-00-00"), "the loudest step stays on however hot it is");
        }

        static void HeatGuardIsCalm()
        {
            // The sensor of Windows changes every 15 to 30 seconds, so one short peak is seen by several checks.
            Rig r = new Rig(); Controller c = r.Make();
            List<int> told = new List<int>();
            c.Cooling += delegate(int steps, bool quietNow) { told.Add(steps); };
            Profile quiet = P(PowerMode.Balanced, FanMode.Manual, 0);
            c.Apply(quiet); r.Sent();
            Equal(0, told.Count, "nothing to tell while it is cool");
            Func<int, string> beat = delegate(int seconds) { r.Now = r.Now.AddSeconds(seconds); c.Beat(); return r.Sent().Split(' ').Last(); };
            r.Temperature = 91;
            Equal("2E:26-22-00-00", beat(5), "a warm peak adds one step");
            Equal("2E:26-22-00-00", beat(5), "the same reading adds no more");
            Equal("2E:26-22-00-00", beat(5), "still the same reading");
            Equal("2E:2D-2A-00-00", beat(5), "hot for 15 seconds: the next step");
            r.Temperature = 96;
            Equal("2E:34-31-00-00", beat(5), "95 and more: a step at every check");
            Equal("2E:3B-39-00-00", beat(5), "up to the loudest");
            r.Temperature = 77;
            Equal("2E:3B-39-00-00", beat(5), "going down waits for the sensor");
            Equal("2E:34-31-00-00", beat(25), "then one step down");
            r.Temperature = 66;
            Equal("2E:34-31-00-00", beat(5), "cold: still no jump");
            Equal("2E:2D-2A-00-00", beat(10), "cold: twice as fast");
            Equal("2E:26-22-00-00", beat(15), "and again");
            Equal("2E:1F-1A-00-00", beat(15), "back to the chosen step in a minute");
            Equal("1 2 3 4 3 2 1 0", string.Join(" ", told), "the window hears about every change");

            told.Clear(); r.Temperature = 97; c.Beat(); c.Apply(P(PowerMode.Balanced, FanMode.Auto, 0));
            Equal("1 0", string.Join(" ", told), "Auto ends the help, and the window hears it");
        }

        static void KeepsQuiet()
        {
            Rig r = new Rig { Temperature = 97 }; Controller c = r.Make();
            List<string> told = new List<string>();
            c.Cooling += delegate(int steps, bool quiet) { told.Add(steps + (quiet ? "q" : "")); };
            Func<string> fans = delegate { return r.Sent().Split(' ').Last(); };
            Func<string> beat = delegate { r.Now = r.Now.AddSeconds(5); c.Beat(); return fans(); };
            c.Apply(P(PowerMode.Balanced, FanMode.Manual, 0)); beat();
            c.SetQuiet(true);
            Equal("2E:1F-1A-00-00", fans(), "the fans drop to the chosen step at once");
            Equal(true, c.Quiet, "quiet is on");
            Equal(true, r.Eco.Seen.Last(), "the processor is slowed down instead");
            Equal(false, r.Screen.Seen.Last(), "the screen is left alone");
            Equal("1 2 0q", string.Join(" ", told), "the window hears it");
            Equal("2E:1F-1A-00-00", beat(), "still hot: the fans stay down");
            int before = r.Eco.Seen.Count; beat();
            Equal(true, r.Eco.Seen.Count > before && r.Eco.Seen.Last(), "the limit is repeated, in case the power plan was switched");
            c.Apply(P(PowerMode.Balanced, FanMode.Manual, 1));
            Equal("2E:26-22-00-00", fans(), "another step keeps the quiet");
            Equal(true, c.Quiet, "still on");
            c.Apply(P(PowerMode.Performance, FanMode.Manual, 0));
            Equal(true, c.Quiet && r.Eco.Seen.Last(), "so does another power mode");
            Equal(false, r.Make().Quiet, "a new start begins without it");

            c.SetQuiet(false);
            Equal(false, r.Eco.Seen.Last(), "turned off: full speed again");
            Equal("2E:2D-2A-00-00", fans(), "and the fans start to go up");
            c.SetQuiet(true); c.Apply(P(PowerMode.Balanced, FanMode.Auto, 0));
            Equal(false, c.Quiet || r.Eco.Seen.Last(), "leaving Manual ends it");
            c.SetQuiet(true); Equal(false, c.Quiet, "Auto and Max have nothing to keep quiet");
            c.Apply(P(PowerMode.Balanced, FanMode.Manual, 0)); Equal(false, c.Quiet, "and it does not come back by itself");

            c.Apply(P(PowerMode.Eco, FanMode.Manual, 0)); c.SetQuiet(true); c.SetQuiet(false);
            Equal(true, r.Eco.Seen.Last() && r.Screen.Seen.Last(), "Eco keeps its own limits");
            c.SetQuiet(true); r.Temperature = null; r.Sent();
            Equal("2E:00-00-00-00", beat(), "no temperature: the laptop decides, quiet or not");
            c.Dispose();
            Equal(false, r.Eco.Seen.Last(), "the limit goes away with the program");
        }

        static void HubStarts()
        {
            int? id = null;
            HubWatch w = new HubWatch(() => id);
            Equal(false, w.Started(), "no Hub");
            id = 5; Equal(true, w.Started(), "the Hub starts"); Equal(false, w.Started(), "the same Hub is reported once");
            id = 9; Equal(true, w.Started(), "it was restarted between two looks");
            id = null; Equal(false, w.Started(), "it ends"); id = 9; Equal(true, w.Started(), "and starts again");
        }

        static void FansAreFreedAtExit()
        {
            Rig r = new Rig(); Controller c = r.Make();
            c.Apply(P(PowerMode.Eco, FanMode.Manual, 1)); r.Sent();
            c.Dispose();
            Equal("2E:00-00-00-00", r.Sent(), "the laptop gets the fans back when the program ends");
        }

        static void Refused()
        {
            Rig r = new Rig();
            Controller c = r.Make();
            c.Apply(P(PowerMode.Balanced, FanMode.Auto, 0));
            Profile shown = null; string error = null;
            c.Changed += (p, e) => { shown = p; error = e; };
            r.Bios.FailOn = 0x27;
            Equal(false, c.Apply(P(PowerMode.Performance, FanMode.Max, 0)), "refused apply reports failure");
            Equal(PowerMode.Balanced, shown.Mode, "window goes back to the old mode");
            Equal(true, error != null, "window gets the error");
            Equal(PowerMode.Balanced, r.Make().Applied.Mode, "refused choice is not saved");
            Equal("1A:FF-30-00-00", r.Bios.Calls.Last(), "old mode is sent again");
        }

        static void Sleep()
        {
            Rig r = new Rig();
            Controller c = r.Make();
            c.Apply(P(PowerMode.Performance, FanMode.Auto, 0));
            r.Sent();
            r.Now = r.Now.AddMinutes(10);
            c.Beat();
            Equal(true, r.Sent().StartsWith("1A:FF-31"), "mode is repeated after a long silence");
        }

        static void Heartbeat()
        {
            Rig r = new Rig();
            Controller c = r.Make();
            c.Apply(P(PowerMode.Performance, FanMode.Auto, 0));
            r.Sent();
            r.Now = r.Now.AddSeconds(30);
            c.Beat();
            Equal("10:00-00-00-00", r.Sent(), "ordinary beat sends only the heartbeat");
        }

        sealed class Plans : IPowerPlans
        {
            public static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();
            public Dictionary<Guid, uint[]> Values = new Dictionary<Guid, uint[]> { { A, new uint[] { 2, 1 } }, { B, new uint[] { 3, 4 } } };
            public Guid Active { get; set; }
            public Plans() { Active = A; }
            public void ReadBoost(Guid p, out uint ac, out uint dc) { ac = Values[p][0]; dc = Values[p][1]; }
            public void WriteBoost(Guid p, uint ac, uint dc) { Values[p] = new[] { ac, dc }; }
            public string Of(Guid p) { return Values[p][0] + "," + Values[p][1]; }
        }

        static void Turbo()
        {
            Plans plans = new Plans(); TurboLimit t = new TurboLimit(plans, new MemorySettings());
            t.Set(false); Equal("2,1", plans.Of(Plans.A), "nothing to restore, nothing changes");
            t.Set(true); Equal("0,0", plans.Of(Plans.A), "Eco turns turbo off");
            t.Set(true); t.Set(false); Equal("2,1", plans.Of(Plans.A), "repeated Eco keeps the original values");
        }

        static void TurboPlanSwitched()
        {
            Plans plans = new Plans(); TurboLimit t = new TurboLimit(plans, new MemorySettings());
            t.Set(true); plans.Active = Plans.B; t.Set(true);
            Equal("2,1", plans.Of(Plans.A), "old plan gets its values back");
            Equal("0,0", plans.Of(Plans.B), "new plan is limited");
            t.Set(false); Equal("3,4", plans.Of(Plans.B), "new plan gets its values back");
        }

        static void TurboAfterCrash()
        {
            Plans plans = new Plans(); MemorySettings s = new MemorySettings();
            new TurboLimit(plans, s).Set(true);
            new TurboLimit(plans, s).Set(false);
            Equal("2,1", plans.Of(Plans.A), "a new process restores the values");
        }

        static void TurboAlreadyOff()
        {
            Plans plans = new Plans(); plans.Values[Plans.A] = new uint[] { 0, 0 };
            TurboLimit t = new TurboLimit(plans, new MemorySettings());
            t.Set(true); t.Set(false);
            Equal("0,0", plans.Of(Plans.A), "turbo that the user had off stays off");
        }

        static void EcoLimitsFollowMode()
        {
            Rig r = new Rig();
            Controller c = r.Make();
            c.Apply(P(PowerMode.Eco, FanMode.Auto, 0));
            c.Apply(P(PowerMode.Balanced, FanMode.Auto, 0));
            Equal("True,False", string.Join(",", r.Eco.Seen), "limits on in Eco, off after it");
        }

        static string Holes(string s) { return string.Join("", System.Text.RegularExpressions.Regex.Matches(s, @"\{\d\}").Cast<object>().Select(m => m.ToString()).OrderBy(x => x)); }

        static void Translations()
        {
            Dictionary<string, string> en = Text.Load("en");
            Equal(38, Text.Codes.Length, "number of languages");
            foreach (string code in Text.Codes)
            {
                Dictionary<string, string> words = Text.Load(code);
                Equal(string.Join(",", en.Keys), string.Join(",", words.Keys), code + ": same keys as English");
                foreach (string key in en.Keys)
                {
                    string w; words.TryGetValue(key, out w);
                    Equal(false, string.IsNullOrWhiteSpace(w), code + ": " + key + " is not empty");
                    Equal(Holes(en[key]), Holes(w ?? ""), code + ": " + key + " has the same placeholders");
                }
                Equal(true, Text.NameOf(code).Length > 1, code + " has a name");
            }
        }

        static void LanguageOfWindows()
        {
            string[] pairs = { "ru-RU ru", "en-CA en", "de-AT de", "es-MX es", "pt-BR pt-BR", "pt-PT pt-PT", "zh-CN zh-CN", "zh-TW zh-TW", "zh-HK zh-TW", "zh-SG zh-CN",
                "sr-Latn-RS sr-Latn", "sr-Cyrl-RS sr-Latn", "nb-NO nb", "nn-NO nb", "fr-CA fr", "ar-SA ar", "is-IS en" };
            foreach (string pair in pairs)
            {
                string[] p = pair.Split(' ');
                Equal(p[1], Text.Closest(new System.Globalization.CultureInfo(p[0])), "Windows in " + p[0]);
            }
            Text.Use("ru");
            Equal("Мощность, Вручную 2/3", Text.Of(P(PowerMode.Performance, FanMode.Manual, 1)), "tooltip in Russian");
            Text.Use("en");
        }
    }
}
