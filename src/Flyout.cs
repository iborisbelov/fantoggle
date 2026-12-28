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
        readonly TextBlock _problem, _quiet, _loud;
        readonly Button _contact;
        Profile _shown = Profile.Default;
        bool _painting;
        DateTime _hiddenAt;

        public event Action<Profile> Chosen;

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
            AutomationProperties.SetName(_step, Text.Get("Fans") + ": " + Text.Get("Manual"));
        }

        static void Label(RadioButton button, string group, string text)
        {
            button.Content = text;
            AutomationProperties.SetName(button, group + ": " + text);
        }

        void Choose(Profile p)
        {
            Paint(p, null);
            Action<Profile> chosen = Chosen;
            if (chosen != null) chosen(p);
        }

        public void Show(Sample s)
        {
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
            _dots.Show(count, manual ? p.Step : -1);
            _problem.Text = problem ?? "";
            _problem.Visibility = problem == null ? Visibility.Collapsed : Visibility.Visible;
            _painting = false;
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
        int _count = 5, _step = -1;

        public StepDots() { IsHitTestVisible = false; }

        public void Show(int count, int step) { _count = count; _step = step; InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            double y = ActualHeight / 2, length = ActualWidth - 2 * Inset;
            Brush off = Theme.Brush("TrackOff"), on = Theme.Brush("Accent");
            dc.DrawRoundedRectangle(off, null, new Rect(Inset, y - 2, length, 4), 2, 2);
            if (_step > 0) dc.DrawRoundedRectangle(on, null, new Rect(Inset, y - 2, length * _step / (_count - 1), 4), 2, 2);
            for (int i = 0; i < _count; i++)
                dc.DrawEllipse(i <= _step ? on : off, null, new Point(Inset + length * i / (_count - 1), y), 4, 4);
        }
    }
}
