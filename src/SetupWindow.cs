using System;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace FanToggle
{
    /// <summary>What a person sees after opening the downloaded file.</summary>
    sealed class SetupWindow : Window
    {
        readonly string _board;
        readonly TextBlock _text = Paragraph("Ink", 14);
        readonly CheckBox _hub = new CheckBox();
        readonly TextBlock _hubLabel = Paragraph("Ink", 14);
        readonly TextBlock _hubNote = Paragraph("Mute", 13);
        readonly Button _button = new Button();
        readonly ComboBox _language = new ComboBox();
        SetupResult? _result;
        bool _busy;

        public SetupWindow(string board, string chosenLanguage)
        {
            _board = board;
            Icon = TrayIcon.Render(PowerMode.Balanced, false, 32);
            Width = 480;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            Background = Theme.Brush("Back");

            TextBlock name = Paragraph("Ink", 24);
            name.Text = Brand.Title;
            name.FontWeight = FontWeights.SemiBold;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(14, 0, 14, 0);
            StackPanel head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            head.Children.Add(new Image { Source = TrayIcon.Render(PowerMode.Balanced, Theme.Dark, 96), Width = 48, Height = 48 });
            head.Children.Add(name);

            _hub.IsChecked = true;
            _hub.Content = _hubLabel;
            _hub.VerticalContentAlignment = VerticalAlignment.Center;
            _hub.Margin = new Thickness(0, 18, 0, 4);
            _hubNote.Margin = new Thickness(20, 0, 0, 0);

            _language.Items.Add(new ComboBoxItem { Content = "Windows", Tag = "auto" });
            _language.SelectedIndex = 0;
            foreach (string code in Text.Codes)
            {
                _language.Items.Add(new ComboBoxItem { Content = Text.NameOf(code), Tag = code });
                if (code == chosenLanguage) _language.SelectedIndex = _language.Items.Count - 1;
            }
            _language.MinWidth = 150;
            _language.Height = 32;
            _language.VerticalContentAlignment = VerticalAlignment.Center;
            _language.VerticalAlignment = VerticalAlignment.Center;
            _language.SelectionChanged += delegate { Text.Use(LanguageCode); Refresh(); };

            _button.Style = (Style)Application.Current.Resources["MainButton"];
            _button.IsDefault = true;
            _button.Click += delegate { if (Finished) Close(); else Begin(); };

            DockPanel foot = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 24, 0, 0) };
            DockPanel.SetDock(_button, Dock.Right);
            foot.Children.Add(_button);
            foot.Children.Add(_language);

            StackPanel all = new StackPanel { Margin = new Thickness(24) };
            all.Children.Add(head);
            all.Children.Add(_text);
            all.Children.Add(_hub);
            all.Children.Add(_hubNote);
            all.Children.Add(foot);
            Content = all;
            Refresh();
        }

        string LanguageCode { get { return (string)((ComboBoxItem)_language.SelectedItem).Tag; } }
        bool Supported { get { return _board == Installer.Board; } }
        bool Finished { get { return !Supported || _result == SetupResult.Done; } }

        static TextBlock Paragraph(string brush, double size)
        {
            return new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = size, LineHeight = size * 1.45, Foreground = Theme.Brush(brush) };
        }

        /// <summary>Writes every word again for the current language and state.</summary>
        void Refresh()
        {
            Title = Brand.Title + ": " + Text.Get("Setup");
            Language = XmlLanguage.GetLanguage(Text.Code);
            FlowDirection = Text.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            AutomationProperties.SetName(_language, Text.Get("Language"));
            _language.ToolTip = Text.Get("Language");
            _hubLabel.Text = Text.Get("HubCheck");
            _hubNote.Text = Text.Get("HubNote", Brand.Title);
            _hub.Visibility = _hubNote.Visibility = Finished ? Visibility.Collapsed : Visibility.Visible;
            _button.IsEnabled = _hub.IsEnabled = _language.IsEnabled = !_busy;
            _button.Content = Text.Get(Finished ? "Close" : _busy ? "Installing" : "Install");
            _text.Text = Message();
        }

        string Message()
        {
            if (!Supported) return Text.Get("WrongModel", Installer.Board, _board == "" ? "?" : _board);
            if (_result == null) return Text.Get("Intro");
            switch (_result.Value)
            {
                case SetupResult.Done: return Text.Get("Done") + (_hub.IsChecked == true ? " " + Text.Get("DoneHub") : "");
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
    }
}
