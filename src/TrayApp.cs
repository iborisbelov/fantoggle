using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace FanToggle
{
    /// <summary>The running program: the icon by the clock, the window, and the hardware behind them.</summary>
    sealed class TrayApp
    {
        public const string MutexName = @"Local\" + Brand.Id, ShowEvent = MutexName + ".Show", QuitEvent = MutexName + ".Quit";

        readonly Application _app;
        readonly Controller _controller;
        readonly ISettings _settings;
        readonly Sensors _sensors;
        readonly Flyout _flyout = new Flyout();
        readonly Forms.NotifyIcon _icon = new Forms.NotifyIcon();
        Profile _profile;
        readonly DispatcherTimer _hubTimer = new DispatcherTimer { Interval = HubWatch.Every };
        bool _onAc = OnAc();

        public static bool OnAc() { return Forms.SystemInformation.PowerStatus.PowerLineStatus != Forms.PowerLineStatus.Offline; }

        public TrayApp(Application app, Controller controller, ISettings settings, Sensors sensors)
        {
            _sensors = sensors;
            _app = app;
            _settings = settings;
            _controller = controller;
            _profile = controller.Applied;
        }

        public void Run(bool open)
        {
            // Without this an elevated program never hears that Explorer restarted, and its icon is lost.
            ChangeWindowMessageFilter(RegisterWindowMessage("TaskbarCreated"), 1);

            _flyout.Chosen += delegate(Profile p) { ShowInTray(p); _controller.Choose(p); };
            _sensors.Read += delegate(Sample s) { _app.Dispatcher.BeginInvoke(new Action(delegate { _flyout.Show(s); })); };
            _flyout.IsVisibleChanged += delegate { if (_flyout.IsVisible) _sensors.Start(); else _sensors.Stop(); };
            _controller.Changed += delegate(Profile p, string problem)
            {
                _app.Dispatcher.BeginInvoke(new Action(delegate { OnChanged(p, problem); }));
            };

            _flyout.QuietChosen += _controller.KeepQuiet;
            _controller.Cooling += delegate(int steps, bool quiet) { _app.Dispatcher.BeginInvoke(new Action(delegate { _flyout.ShowHeat(steps, quiet); })); };

            _icon.MouseClick += delegate(object s, Forms.MouseEventArgs e) { if (e.Button == Forms.MouseButtons.Left) _flyout.Toggle(); };
            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            menu.Opening += delegate { FillMenu(menu); };
            FillMenu(menu);
            _icon.ContextMenuStrip = menu;
            _flyout.Paint(_profile, null);
            ShowInTray(_profile);
            _icon.Visible = true;

            SystemEvents.PowerModeChanged += OnPower;
            SystemEvents.UserPreferenceChanged += OnPreference;
            Listen(ShowEvent, delegate { _flyout.Open(); });
            Listen(QuitEvent, delegate { _app.Shutdown(); });

            _controller.Start();
            HubWatch hub = new HubWatch(HubWatch.Find);
            _hubTimer.Tick += delegate { if (hub.Started()) _controller.ReapplyIn(HubWatch.HubNeeds); };
            _hubTimer.Start();
            if (open) _app.Dispatcher.BeginInvoke(new Action(_flyout.Open));
            _app.Run();

            _hubTimer.Stop();
            SystemEvents.PowerModeChanged -= OnPower;
            SystemEvents.UserPreferenceChanged -= OnPreference;
            _icon.Visible = false;
            _icon.Dispose();
            _controller.Dispose();
        }

        void FillMenu(Forms.ContextMenuStrip menu)
        {
            menu.Items.Clear();
            menu.RightToLeft = Text.RightToLeft ? Forms.RightToLeft.Yes : Forms.RightToLeft.No;
            menu.Items.Add(Text.Get("Open"), null, delegate { _flyout.Open(); });
            Forms.ToolStripMenuItem languages = new Forms.ToolStripMenuItem(Text.Get("Language"));
            string chosen = _settings.Get(Text.Setting);
            AddLanguage(languages, "Windows", null, chosen == null);
            languages.DropDownItems.Add(new Forms.ToolStripSeparator());
            foreach (string code in Text.Codes) AddLanguage(languages, Text.NameOf(code), code, code == chosen);
            menu.Items.Add(languages);
            menu.Items.Add(Text.Get("Quit"), null, delegate { _app.Shutdown(); });
        }

        void AddLanguage(Forms.ToolStripMenuItem parent, string name, string code, bool current)
        {
            Forms.ToolStripMenuItem item = new Forms.ToolStripMenuItem(name, null, delegate
            {
                _settings.Set(Text.Setting, code);
                Text.Use(code);
                _flyout.Translate();
                ShowInTray(_profile);
            });
            item.Checked = current;
            parent.DropDownItems.Add(item);
        }

        void OnChanged(Profile applied, string problem)
        {
            // While the slider moves, answers to earlier steps arrive late; they must not pull it back.
            if (problem == null && !applied.Equals(_profile)) return;
            ShowInTray(applied);
            _flyout.Paint(applied, problem);
            if (problem != null && !_flyout.IsVisible)
                _icon.ShowBalloonTip(5000, Text.Get("NotSwitched"), problem, Forms.ToolTipIcon.Warning);
        }

        void ShowInTray(Profile p)
        {
            _profile = p;
            System.Drawing.Icon old = _icon.Icon;
            _icon.Icon = TrayIcon.Make(p.Mode, Theme.Dark, Forms.SystemInformation.SmallIconSize.Width);
            string tip = Brand.Title + ": " + Text.Of(p);
            _icon.Text = tip.Length < 64 ? tip : tip.Substring(0, 63); // Windows allows no more
            if (old != null) old.Dispose();
        }

        void OnPower(object sender, PowerModeChangedEventArgs e)
        {
            bool ac = OnAc();
            if (e.Mode == PowerModes.Suspend) return;
            if (e.Mode == PowerModes.StatusChange && ac == _onAc) return; // only the battery percentage moved
            _onAc = ac;
            // The BIOS and Windows need a moment after waking up or changing the power source.
            _controller.ReapplyIn(TimeSpan.FromSeconds(e.Mode == PowerModes.Resume ? 6 : 3));
        }

        void OnPreference(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General) return;
            _app.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (!Theme.Refresh()) return;
                _flyout.Dress();
                ShowInTray(_profile);
                _flyout.Paint(_profile, null);
            }));
        }

        void Listen(string name, Action action)
        {
            EventWaitHandle handle = new EventWaitHandle(false, EventResetMode.AutoReset, name);
            ThreadPool.RegisterWaitForSingleObject(handle, delegate { _app.Dispatcher.BeginInvoke(action, DispatcherPriority.Normal); }, null, -1, false);
        }

        public static bool Signal(string name)
        {
            EventWaitHandle handle;
            if (!EventWaitHandle.TryOpenExisting(name, out handle)) return false;
            using (handle) return handle.Set();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilter(uint message, uint action);
    }
}
