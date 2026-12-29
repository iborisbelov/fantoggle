using System;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle(FanToggle.Brand.Title)]
[assembly: AssemblyProduct(FanToggle.Brand.Title)]
[assembly: AssemblyDescription("Power mode and fans of the OMEN 15-ek0xxx from the notification area")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace FanToggle
{
    /// <summary>
    /// One file, several roles:
    ///   no arguments   downloaded copy: the setup window; installed copy: opens the running program
    ///   --tray         the program itself, started by Task Scheduler
    ///   --install, --uninstall   the parts that need administrator rights
    ///   --demo         the window without any hardware
    ///   --lang xx      a language from src\lang instead of the one Windows uses
    /// </summary>
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Func<string, bool> has = delegate(string name) { return Array.IndexOf(args, name) >= 0; };
            Func<string, string> after = delegate(string name)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            };

            RegistrySettings saved = new RegistrySettings();
            if (!has("--uninstall") && !has("--demo") && !has("--shot")) saved.TakeOver();
            Text.Use(after("--lang") ?? saved.Get(Text.Setting));
            if (has("--install"))
                return (int)Installer.Install(after("--user"), after("--lang"), has("--disable-hub"), has("--selftest"));
            if (has("--uninstall")) return Uninstall(has("--yes"));
            if (has("--shot")) return Shot(after("--shot"), has("--dark"), Profile.Parse(after("--profile")), after("--setup"), has("--hot"), has("--quiet"));
            if (has("--demo")) { RunTray(true, new FakeBios(), new MemorySettings(), has("--hot") ? () => 96 : new Func<int?>(Sensors.CpuTemperature)); return 0; }
            if (has("--tray")) return Tray();

            if (Installer.RunningInstalled) { Installer.StartTask(); return 0; }
            Application app = NewApp(ShutdownMode.OnMainWindowClose);
            return app.Run(new SetupWindow(Installer.ReadBoard(), after("--lang") ?? saved.Get(Text.Setting)));
        }

        static Application NewApp(ShutdownMode mode)
        {
            Application app = new Application { ShutdownMode = mode };
            Theme.Attach(app);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--dark") >= 0) Theme.Use(true, Theme.Glass); // for --demo and --shot
            return app;
        }

        static int Tray()
        {
            if (!Installer.IsElevated) { Installer.StartTask(); return 0; }
            bool first;
            using (Mutex one = new Mutex(true, TrayApp.MutexName, out first))
            {
                if (!first) { TrayApp.Signal(TrayApp.ShowEvent); return 0; }
                Log.File = Installer.LogFile;
                Log.Write("Start " + Installer.Version + ", language " + Text.Code);
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write("CRASH " + e.ExceptionObject); };
                RegistrySettings settings = new RegistrySettings();
                RunTray(false, new WmiBios(), settings, Sensors.CpuTemperature, new TurboLimit(new WindowsPowerPlans(), settings), new RefreshLimit(settings));
                Log.Write("Exit");
                return 0;
            }
        }

        static void RunTray(bool open, IBios bios, ISettings settings, Func<int?> temperature, params IEcoLimit[] limits)
        {
            Application app = NewApp(ShutdownMode.OnExplicitShutdown);
            Omen omen = new Omen(bios);
            new TrayApp(app, new Controller(omen, settings, TrayApp.OnAc, () => DateTime.UtcNow, temperature, limits), settings, new Sensors(omen)).Run(open);
        }

        static int Uninstall(bool confirmed)
        {
            if (!confirmed && MessageBox.Show(Text.Get("UninstallAsk", Brand.Title), Brand.Title,
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return 0;
            SetupResult result = Installer.IsElevated ? Installer.Uninstall() : Installer.RunElevated("--uninstall --yes");
            if (!confirmed && result == SetupResult.Failed)
                MessageBox.Show(Text.Get("Failed", Installer.LogFile), Brand.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return (int)result;
        }

        /// <summary>Saves a picture of the window at double size, for checks and for the README. With setup: the setup window in that state.</summary>
        static int Shot(string file, bool dark, Profile profile, string setup, bool hot, bool quiet)
        {
            NewApp(ShutdownMode.OnExplicitShutdown);
            Theme.Use(dark, false);
            Window window;
            if (setup == null)
            {
                Flyout flyout = new Flyout();
                flyout.Paint(profile, null);
                if (hot || quiet) flyout.ShowHeat(quiet ? 0 : Profile.StepCount(profile.Mode) - 1 - profile.Step, quiet);
                flyout.Show(hot ? new Sample { CpuTemperature = 92, CpuLoad = 29, CpuFan = quiet ? 3100 : 5900, GpuTemperature = 53, GpuLoad = 4, GpuFan = quiet ? 2600 : 5700 }
                    : new Sample { CpuTemperature = 68, CpuLoad = 23, CpuFan = 3100, GpuTemperature = 53, GpuLoad = 9, GpuFan = 2600 });
                window = flyout;
            }
            else
            {
                SetupWindow installer = new SetupWindow(setup == "unsupported" ? "8BAD" : Installer.Board, Text.Code) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = 0, ShowInTaskbar = false };
                installer.Pretend(setup);
                window = installer;
            }
            window.ShowActivated = false;
            window.Show();
            window.UpdateLayout();
            FrameworkElement content = (FrameworkElement)window.Content;
            RenderTargetBitmap b = new RenderTargetBitmap((int)(content.ActualWidth * 2), (int)(content.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            DrawingVisual back = new DrawingVisual();
            using (DrawingContext dc = back.RenderOpen()) dc.DrawRectangle(Theme.Brush("Back"), null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
            b.Render(back);
            b.Render(content);
            PngBitmapEncoder png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(b));
            using (FileStream s = File.Create(file)) png.Save(s);
            window.Close();
            return 0;
        }
    }
}
