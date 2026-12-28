using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Shapes = System.Windows.Shapes;

namespace FanToggle
{
    /// <summary>What a person sees after opening the downloaded file. The layout is in Setup.xaml.</summary>
    sealed class SetupWindow : Window
    {
        readonly string _board;
        readonly FrameworkElement _root = (FrameworkElement)Theme.LoadXaml("Setup.xaml");
        readonly RotateTransform _turn = new RotateTransform(), _turnBack = new RotateTransform();
        readonly CheckBox _hub;
        readonly ComboBox _language;
        readonly Button _go, _cross;
        SetupResult? _result;
        bool _busy;

        public SetupWindow(string board, string chosenLanguage)
        {
            _board = board;
            Icon = Theme.AppIcon();
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanMinimize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            Background = Theme.Brush("Back");
            Content = _root;

            Geometry fan = TrayIcon.Fan();
            Shapes.Path big = Find<Shapes.Path>("BigFan"), small = Find<Shapes.Path>("Fan");
            big.Data = small.Data = fan;
            big.RenderTransform = _turnBack;
            small.RenderTransform = _turn;

            _hub = Find<CheckBox>("Hub");
            _go = Find<Button>("Go");
            _cross = Find<Button>("Cross");
            _language = Find<ComboBox>("Language");
            _language.Items.Add(new ComboBoxItem { Content = "Windows", Tag = "auto" });
            _language.SelectedIndex = 0;
            foreach (string code in Text.Codes)
            {
                _language.Items.Add(new ComboBoxItem { Content = Text.NameOf(code), Tag = code });
                if (code == chosenLanguage) _language.SelectedIndex = _language.Items.Count - 1;
            }

            _language.SelectionChanged += delegate { Text.Use(LanguageCode); Refresh(); };
            _go.Click += delegate { if (Finished) Close(); else Begin(); };
            _cross.Click += delegate { Close(); };
            Find<Grid>("Top").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = _busy; }; // the installation would go on unseen
            SourceInitialized += delegate
            {
                int round = 2; // Windows 11 rounds the corners and adds the shadow
                DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, sizeof(int));
            };
            Refresh();
        }

        string LanguageCode { get { return (string)((ComboBoxItem)_language.SelectedItem).Tag; } }
        bool Supported { get { return _board == Installer.Board; } }
        bool Finished { get { return !Supported || _result == SetupResult.Done; } }

        T Find<T>(string name) where T : FrameworkElement { return (T)_root.FindName(name); }

        static Visibility If(bool shown) { return shown ? Visibility.Visible : Visibility.Collapsed; }

        /// <summary>Puts the window into a state without installing anything, for pictures.</summary>
        public void Pretend(string state)
        {
            _busy = state == "busy";
            if (state == "done") _result = SetupResult.Done;
            if (state == "cancelled") _result = SetupResult.Cancelled;
            Refresh();
        }

        /// <summary>Writes every word again for the current language and state.</summary>
        void Refresh()
        {
            bool done = _result == SetupResult.Done;
            Title = Brand.Title + ": " + Text.Get("Setup");
            Language = XmlLanguage.GetLanguage(Text.Code);
            FlowDirection = Text.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            Find<TextBlock>("Heading").Text = done ? Text.Get("DoneTitle") : _busy ? Text.Get("Installing") : Brand.Title;
            Find<TextBlock>("Words").Text = Message();
            Find<TextBlock>("HubLabel").Text = Text.Get("HubCheck");
            Find<TextBlock>("HubNote").Text = Text.Get("HubNote");
            Find<Border>("HubBox").Visibility = If(!Finished && !_busy);
            Find<Border>("Bar").Visibility = If(_busy);
            Find<Shapes.Path>("Fan").Visibility = If(!done);
            Find<Viewbox>("Check").Visibility = If(done);

            _go.Content = Text.Get(Finished ? "Close" : "Install");
            _go.Visibility = _cross.Visibility = If(!_busy);
            _language.Visibility = If(!_busy && !done);
            AutomationProperties.SetName(_cross, Text.Get("Close"));
            AutomationProperties.SetName(_language, Text.Get("Language"));
            AutomationProperties.SetName(_hub, Text.Get("HubCheck"));
            Move();
        }

        /// <summary>The fans turn slowly, and fast while installing. People who switched animation off in Windows get a still picture.</summary>
        void Move()
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            Turn(_turn, _busy ? 0.8 : 9, 360);
            Turn(_turnBack, _busy ? 3 : 26, -360);
            TranslateTransform run = new TranslateTransform();
            Find<Border>("Runner").RenderTransform = run;
            if (_busy) run.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-130, 352, TimeSpan.FromSeconds(1.3)) { RepeatBehavior = RepeatBehavior.Forever });
        }

        static void Turn(RotateTransform fan, double seconds, double by)
        {
            double from = fan.Angle % 360;
            fan.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(from, from + by, TimeSpan.FromSeconds(seconds)) { RepeatBehavior = RepeatBehavior.Forever });
        }

        string Message()
        {
            if (!Supported) return Text.Get("WrongModel", Installer.Board, _board == "" ? "?" : _board);
            if (_result == null || _busy) return Text.Get("Intro");
            switch (_result.Value)
            {
                case SetupResult.Done: return Text.Get("Done") + (_hub.IsChecked == true ? "\n\n" + Text.Get("DoneHub") : "");
                case SetupResult.Cancelled: return Text.Get("Cancelled");
                case SetupResult.BiosRefused: return Text.Get("BiosSilent");
                case SetupResult.OtherAccount: return Text.Get("OtherAccount");
                default: return Text.Get("Failed", Installer.LogFile);
            }
        }

        void Begin()
        {
            string arguments = "--install --user " + Installer.UserSid + " --lang " + LanguageCode + (_hub.IsChecked == true ? " --disable-hub" : "");
            _busy = true;
            Refresh();
            ThreadPool.QueueUserWorkItem(delegate
            {
                SetupResult result = Installer.RunElevated(arguments);
                Dispatcher.BeginInvoke(new Action(delegate { _busy = false; _result = result; Refresh(); }));
            });
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
