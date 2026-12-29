using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace FanToggle
{
    /// <summary>The small window over the clock.</summary>
    sealed class Flyout : Window
    {
        const double Gap = 12;
        readonly Dictionary<PowerMode, RadioButton> _modes = new Dictionary<PowerMode, RadioButton>();
        readonly Dictionary<FanMode, RadioButton> _fans = new Dictionary<FanMode, RadioButton>();
        readonly Slider _step;
        readonly StepDots _dots = new StepDots();
        readonly UIElement _steps;
        readonly TextBlock _problem, _quiet, _loud, _quietOn, _cpuHeat;
        readonly Button _contact, _keepQuiet, _turnOff, _heatIcon;
        readonly Border _quietRow;
        readonly ToolTip _heatTip;
        Profile _shown = Profile.Default;
        bool _painting;
        int _extra; // steps the heat adds to the chosen one
        bool _keep; // the fans stay down although it is hot
        int? _heat;
        DateTime _hiddenAt;

        public event Action<Profile> Chosen;
        public event Action<bool> QuietChosen;

        public Flyout()
        {
            Title = Brand.Title;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            ShowInTaskbar = false;
            Topmost = true;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            Left = Top = -10000;

            FrameworkElement root = (FrameworkElement)Theme.LoadXaml("Flyout.xaml");
            Content = root;
            foreach (PowerMode m in Enum.GetValues(typeof(PowerMode)))
            {
                PowerMode mode = m;
                _modes[m] = (RadioButton)root.FindName(m.ToString());
                _modes[m].Checked += delegate { if (!_painting) Choose(_shown.WithMode(mode)); };
            }
            foreach (FanMode f in Enum.GetValues(typeof(FanMode)))
            {
                FanMode fan = f;
                _fans[f] = (RadioButton)root.FindName(f.ToString());
                _fans[f].Checked += delegate { if (!_painting) Choose(_shown.WithFan(fan)); };
            }
            _steps = (UIElement)root.FindName("Steps");
            _problem = (TextBlock)root.FindName("Problem");
            _quiet = (TextBlock)root.FindName("Quiet");
            _loud = (TextBlock)root.FindName("Loud");
            _quietOn = (TextBlock)root.FindName("QuietOn");
            _quietRow = (Border)root.FindName("QuietRow");
            _cpuHeat = (TextBlock)root.FindName("CpuTemperature");
            _keepQuiet = (Button)root.FindName("KeepQuiet");
            _keepQuiet.Click += delegate { AskQuiet(true); };
            _turnOff = (Button)root.FindName("TurnOff");
            _turnOff.Click += delegate { AskQuiet(false); };
            _heatIcon = (Button)root.FindName("HeatIcon");
            _heatTip = (ToolTip)_heatIcon.ToolTip;
            // Hovering opens the tooltip by itself; this is for a tap or the keyboard.
            _heatIcon.Click += delegate { _heatTip.PlacementTarget = _heatIcon; _heatTip.IsOpen = true; };
            _heatIcon.LostKeyboardFocus += delegate { _heatTip.IsOpen = false; };
            _heatIcon.MouseLeave += delegate { _heatTip.IsOpen = false; };
            IsVisibleChanged += delegate { if (!IsVisible) _heatTip.IsOpen = false; };
            _step = (Slider)root.FindName("Step");
            ((Grid)root.FindName("StepHost")).Children.Insert(0, _dots);
            _step.ValueChanged += delegate { if (!_painting) Choose(_shown.WithStep((int)Math.Round(_step.Value))); };
            // A click on the step that is already set changes no value, but still means "Manual".
            _step.PreviewMouseLeftButtonUp += delegate { if (_shown.Fan != FanMode.Manual) Choose(_shown.WithStep((int)Math.Round(_step.Value))); };

            Button site = (Button)root.FindName("Site");
            site.Content = Brand.Site;
            site.Click += delegate { HideNow(); Links.Open("https://" + Brand.Site); };
            _contact = (Button)root.FindName("Contact");
            _contact.Click += delegate { HideNow(); Links.Open("mailto:" + Brand.Mail + "?subject=" + Uri.EscapeDataString(Brand.Title + " " + Installer.Version)); };

            Deactivated += delegate { HideNow(); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) HideNow();
                if (e.Key == Key.Tab || (e.Key >= Key.Left && e.Key <= Key.Down)) Theme.ShowFocus(true);
            };
            PreviewMouseDown += delegate { Theme.ShowFocus(false); };
            SizeChanged += delegate { Place(); };
            FocusVisualStyle = null;
            SourceInitialized += delegate { Dress(); };
            Translate();
            Show(new Sample());
            Paint(_shown, null);
        }

        /// <summary>Puts all words in the current language, right to left where the language needs it.</summary>
        public void Translate()
        {
            Language = XmlLanguage.GetLanguage(Text.Code);
            FlowDirection = Text.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            foreach (KeyValuePair<PowerMode, RadioButton> m in _modes) Label(m.Value, Text.Get("Mode"), Text.Get(m.Key.ToString()));
            foreach (KeyValuePair<FanMode, RadioButton> f in _fans) Label(f.Value, Text.Get("Fans"), Text.Get(f.Key.ToString()));
            _quiet.Text = Text.Get("Quiet");
            _loud.Text = Text.Get("Loud");
            _contact.Content = Text.Get("Contact");
            _keepQuiet.Content = Text.Get("KeepQuiet");
            _quietOn.Text = Text.Get("QuietOn");
            _turnOff.Content = Text.Get("TurnOff");
            _heatTip.FlowDirection = FlowDirection;
            AutomationProperties.SetName(_step, Text.Get("Fans") + ": " + Text.Get("Manual"));
            PaintHeat();
        }

        static void Label(RadioButton button, string group, string text)
        {
            button.Content = text;
            AutomationProperties.SetName(button, group + ": " + text);
        }

        void Choose(Profile p)
        {
            if (p.Fan != FanMode.Manual && _keep) AskQuiet(false);
            Paint(p, null);
            Action<Profile> chosen = Chosen;
            if (chosen != null) chosen(p);
        }

        void AskQuiet(bool on)
        {
            ShowHeat(on ? 0 : _extra, on); // the answer of the hardware follows
            Action<bool> chosen = QuietChosen;
            if (chosen != null) chosen(on);
        }

        public void Show(Sample s)
        {
            _heat = s.CpuTemperature;
            PaintHeat();
            Put("CpuTemperature", s.CpuTemperature, " °C"); Put("CpuLoad", s.CpuLoad, " %"); Put("CpuFan", s.CpuFan, " " + Text.Get("Rpm"));
            Put("GpuTemperature", s.GpuTemperature, " °C"); Put("GpuLoad", s.GpuLoad, " %"); Put("GpuFan", s.GpuFan, " " + Text.Get("Rpm"));
        }

        void Put(string cell, int? value, string unit)
        {
            ((TextBlock)((FrameworkElement)Content).FindName(cell)).Text = value == null ? "–" : value + unit;
        }

        /// <summary>Shows a profile without sending anything.</summary>
        public void Paint(Profile p, string problem)
        {
            _painting = true;
            _shown = p;
            foreach (KeyValuePair<PowerMode, RadioButton> m in _modes) m.Value.IsChecked = m.Key == p.Mode;
            foreach (KeyValuePair<FanMode, RadioButton> f in _fans) f.Value.IsChecked = f.Key == p.Fan;
            bool manual = p.Fan == FanMode.Manual;
            int count = Profile.StepCount(p.Mode);
            _step.Maximum = count - 1;
            _step.Value = p.Step;
            _step.Tag = manual ? null : "idle";
            _steps.Opacity = manual ? 1 : 0.6;
            PaintHeat();
            _problem.Text = problem ?? "";
            _problem.Visibility = problem == null ? Visibility.Collapsed : Visibility.Visible;
            _painting = false;
        }

        /// <summary>How many steps the fans run above the chosen one because of the heat, and whether they were told not to.</summary>
        public void ShowHeat(int extraSteps, bool quiet)
        {
            _extra = extraSteps;
            _keep = quiet;
            PaintHeat();
        }

        /// <summary>Without this the slider says "quiet" while the fans roar, and nothing tells why.</summary>
        void PaintHeat()
        {
            bool manual = _shown.Fan == FanMode.Manual, quiet = manual && _keep, loud = manual && !quiet && _extra > 0;
            bool hot = loud || _heat >= Controller.Hot;
            _dots.Show(Profile.StepCount(_shown.Mode), manual ? _shown.Step : -1, loud ? _extra : 0);
            _keepQuiet.Visibility = loud ? Visibility.Visible : Visibility.Collapsed;
            _quietRow.Visibility = quiet ? Visibility.Visible : Visibility.Collapsed;
            _heatIcon.Visibility = hot ? Visibility.Visible : Visibility.Collapsed;
            _cpuHeat.SetResourceReference(TextBlock.ForegroundProperty, hot ? "Warm" : "Ink");
            _cpuHeat.FontWeight = hot ? FontWeights.SemiBold : FontWeights.Normal;
            string tip = Text.Get(quiet ? "HotQuiet" : loud ? "Hot" : "HotNow");
            if (!quiet && _shown.Mode != PowerMode.Eco) tip += " " + Text.Get("HotEco", Text.Get("Eco"));
            _heatTip.Content = tip;
            AutomationProperties.SetName(_heatIcon, tip);
        }

        public void Toggle()
        {
            // The click on the tray icon takes the focus first, so an open window is already hidden here.
            if (IsVisible) { HideNow(); return; }
            if ((DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 300) return;
            Open();
        }

        public void Open()
        {
            Theme.ShowFocus(false);
            Show();
            Place();
            Activate();
            Focus(); // the window itself: Tab goes to the first tile, and no frame shows until then
        }

        void HideNow()
        {
            if (!IsVisible) return;
            _hiddenAt = DateTime.UtcNow;
            Hide();
        }

        void Place()
        {
            Rect area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - Gap;
            Top = area.Bottom - ActualHeight - Gap;
        }

        /// <summary>Round corners, and the blurred see-through backdrop where Windows has it. Call again after a theme change.</summary>
        public void Dress()
        {
            Background = Theme.Glass ? Brushes.Transparent : Theme.Brush("Back");
            IntPtr window = new WindowInteropHelper(this).Handle;
            if (window == IntPtr.Zero) return;
            HwndSource.FromHwnd(window).CompositionTarget.BackgroundColor = Theme.Glass ? Colors.Transparent : ((SolidColorBrush)Theme.Brush("Back")).Color;
            Set(window, 20, Theme.Dark ? 1 : 0); // dark frame
            Set(window, 33, 2);                  // round corners
            Blur(window, Theme.Glass, Theme.Dark ? 0xB4282523 : 0xB4F5F4F3);
        }

        /// <summary>
        /// The documented backdrop (DWMWA_SYSTEMBACKDROP_TYPE) turns flat grey in a window without a caption,
        /// so this asks for acrylic the way other tray programs do. The tint is AABBGGRR.
        /// </summary>
        static void Blur(IntPtr window, bool on, uint tint)
        {
            AccentPolicy accent = new AccentPolicy { State = on ? 4 : 0, Tint = on ? tint : 0 };
            GCHandle pin = GCHandle.Alloc(accent, GCHandleType.Pinned);
            try
            {
                CompositionData data = new CompositionData { Attribute = 19, Data = pin.AddrOfPinnedObject(), Size = Marshal.SizeOf(typeof(AccentPolicy)) };
                SetWindowCompositionAttribute(window, ref data);
            }
            finally { pin.Free(); }
        }

        /// <summary>Older Windows versions simply ignore the attributes they do not know.</summary>
        static void Set(IntPtr window, int attribute, int value) { DwmSetWindowAttribute(window, attribute, ref value, sizeof(int)); }

        [StructLayout(LayoutKind.Sequential)]
        struct AccentPolicy { public int State, Flags; public uint Tint; public int Animation; }

        [StructLayout(LayoutKind.Sequential)]
        struct CompositionData { public int Attribute; public IntPtr Data; public int Size; }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr window, ref CompositionData data);
    }

    /// <summary>The line with dots under the slider's knob.</summary>
    sealed class StepDots : FrameworkElement
    {
        const double Inset = 16;
        int _count = 5, _step = -1, _extra;

        public StepDots() { IsHitTestVisible = false; }

        public void Show(int count, int step, int extra) { _count = count; _step = step; _extra = Math.Min(extra, count - 1 - step); InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            double y = ActualHeight / 2, length = ActualWidth - 2 * Inset;
            Brush off = Theme.Brush("TrackOff"), on = Theme.Brush("Accent"), warm = Theme.Brush("Warm");
            dc.DrawRoundedRectangle(off, null, new Rect(Inset, y - 2, length, 4), 2, 2);
            int real = _step + _extra; // where the fans are now
            if (_extra > 0) dc.DrawRoundedRectangle(warm, null, new Rect(Inset, y - 2, length * real / (_count - 1), 4), 2, 2);
            if (_step > 0) dc.DrawRoundedRectangle(on, null, new Rect(Inset, y - 2, length * _step / (_count - 1), 4), 2, 2);
            for (int i = 0; i < _count; i++)
                dc.DrawEllipse(i <= _step ? on : _extra > 0 && i <= real ? warm : off, null, new Point(Inset + length * i / (_count - 1), y), 4, 4);
        }
    }
}
