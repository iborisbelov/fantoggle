using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace FanToggle
{
    /// <summary>Loads the embedded XAML and paints it light or dark, the way the taskbar is.</summary>
    static class Theme
    {
        static bool _ready;
        public static bool Dark { get; private set; }

        /// <summary>True when the window lets the blurred desktop through, like the panels of Windows 11.</summary>
        public static bool Glass { get; private set; }

        public static object LoadXaml(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return XamlReader.Load(s);
        }

        /// <summary>The icon of the program, 256 pixels wide.</summary>
        public static ImageSource AppIcon()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.png"))
                return BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }

        public static void Attach(Application app)
        {
            app.Resources.MergedDictionaries.Add((ResourceDictionary)LoadXaml("Theme.xaml"));
            Refresh();
        }

        /// <summary>Follows the settings of Windows. Returns false when nothing has changed.</summary>
        public static bool Refresh()
        {
            bool dark = Setting("SystemUsesLightTheme") == 0;
            // The blurred backdrop appeared in Windows 11 22H2; people can turn transparency off.
            bool glass = Environment.OSVersion.Version.Build >= 22621 && Setting("EnableTransparency") != 0 && !SystemParameters.HighContrast;
            if (_ready && dark == Dark && glass == Glass) return false;
            Use(dark, glass);
            return true;
        }

        static int Setting(string name)
        {
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", name, 1);
            return v is int ? (int)v : 1;
        }

        public static void Use(bool dark, bool glass)
        {
            _ready = true;
            Dark = dark;
            Glass = glass;
            Put("Back", "#F4F3F1", "#25282A");
            Put("Ink", "#15191B", "#F2F4F4");
            Put("Mute", glass ? "#454D51" : "#555D61", glass ? "#C3CACC" : "#A9B1B4");
            Put("Tile", glass ? "#B3FFFFFF" : "#FFFFFF", glass ? "#17FFFFFF" : "#34383B");
            Put("TileHover", glass ? "#73FFFFFF" : "#EBEAE7", glass ? "#26FFFFFF" : "#3F4448");
            Put("Knob", "#FFFFFF", "#454A4E");
            Put("Edge", "#1A000000", "#1CFFFFFF");
            Put("Accent", "#0A63B8", "#0A63B8");
            Put("AccentHover", "#0B73D4", "#0B73D4");
            Put("OnAccent", "#FFFFFF", "#FFFFFF");
            Put("SegBack", glass ? "#14000000" : "#E3E2E0", glass ? "#33000000" : "#1B1D1F");
            Put("SegOn", glass ? "#D9FFFFFF" : "#FFFFFF", glass ? "#26FFFFFF" : "#3A3F42");
            Put("TrackOff", glass ? "#8A8F92" : "#B9BCBE", glass ? "#8B9396" : "#5C6164");
            Put("Warm", "#C4241A", "#FF8D80");
            Put("OnWarm", "#FFFFFF", "#25282A");
            Put("Link", "#0A57A0", "#7DBCF5");
            Put("Tip", "#FFFFFF", "#3A3F42");
            Put("Error", "#B3261E", "#FFB4A9");
            ShowFocus(true);
        }

        /// <summary>The frame around the focused control helps with the keyboard and only gets in the way with a mouse.</summary>
        public static void ShowFocus(bool on) { Application.Current.Resources["FocusFrame"] = on ? Brush("Ink") : Brushes.Transparent; }

        static void Put(string key, string light, string dark)
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Dark ? dark : light));
            b.Freeze();
            Application.Current.Resources[key] = b;
        }

        public static Brush Brush(string key) { return (Brush)Application.Current.Resources[key]; }
    }
}
