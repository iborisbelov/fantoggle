using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

namespace FanToggle
{
    enum SetupResult { Done = 0, WrongModel = 2, BiosRefused = 3, OtherAccount = 4, Failed = 5, Cancelled = 1223 }

    /// <summary>
    /// Puts the program into Program Files and starts it at sign-in through Task Scheduler, which is
    /// how it gets administrator rights without a prompt every time.
    /// </summary>
    static class Installer
    {
        public const string Board = "878A";
        const string Name = Brand.Id, Title = Brand.Title;
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + Brand.Id;
        const string StateKey = @"SOFTWARE\" + Brand.Id;
        const string HubTasks = "OmenInstallMonitor"; // HP's sign-in task that launches the Hub in the background
        const string HubBackground = @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications\AD2F1837.OMENCommandCenter_v10z8vjag6ke6";
        static readonly string[] BackgroundValues = { "Disabled", "DisabledByUser" };

        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name);
        public static readonly string Exe = Path.Combine(Folder, Name + ".exe");
        public static readonly string LogFile = Path.Combine(Folder, "log.txt");
        static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Title + ".lnk");
        static readonly string Self = Assembly.GetExecutingAssembly().Location;

        public static bool RunningInstalled { get { return string.Equals(Self, Exe, StringComparison.OrdinalIgnoreCase); } }
        public static bool IsInstalled { get { return File.Exists(Exe); } }
        public static string UserSid { get { using (WindowsIdentity me = WindowsIdentity.GetCurrent()) return me.User.Value; } }
        public static bool IsElevated
        {
            get { using (WindowsIdentity me = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator); }
        }

        /// <summary>The motherboard id, such as 878A.</summary>
        public static string ReadBoard()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                    foreach (ManagementObject o in s.Get())
                        return (string)o["Manufacturer"] == "HP" ? ((string)o["Product"] ?? "").Trim() : "";
            }
            catch (ManagementException) { }
            return "";
        }

        /// <summary>Starts this same file again with administrator rights and waits for it.</summary>
        public static SetupResult RunElevated(string arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo(Self, arguments) { Verb = "runas", UseShellExecute = true };
            try
            {
                using (Process p = Process.Start(info)) { p.WaitForExit(); return (SetupResult)p.ExitCode; }
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                return e.NativeErrorCode == 1223 ? SetupResult.Cancelled : SetupResult.Failed;
            }
        }

        public static SetupResult Install(string userSid, string language, bool disableHub, bool selfTest)
        {
            if (ReadBoard() != Board) return SetupResult.WrongModel;
            if (userSid != UserSid) return SetupResult.OtherAccount;
            Omen omen = new Omen(new WmiBios());
            try { omen.GetDesignData(); }
            catch (BiosException) { return SetupResult.BiosRefused; }

            try
            {
                StopRunning();
                Directory.CreateDirectory(Folder);
                Log.File = LogFile;
                Log.Write("Install " + Version);
                if (!RunningInstalled) File.Copy(Self, Exe, true);
                ReplaceOldName();
                if (selfTest) SelfTest.Run(omen);

                if (language != null) new RegistrySettings().Set(Text.Setting, language == "auto" ? null : language);
                RegisterTask(userSid);
                MakeShortcut();
                RegisterUninstall();
                if (disableHub) DisableHubStart();
                SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // let Windows forget the icon of an earlier version
                StartTask();
                Log.Write("Install finished");
                return SetupResult.Done;
            }
            catch (Exception e)
            {
                Log.Write("ERROR install: " + e);
                return SetupResult.Failed;
            }
        }

        public static SetupResult Uninstall()
        {
            try
            {
                StopRunning(); // leaving Eco gives the power plan its own values back
                dynamic root = TaskRoot();
                try { root.DeleteTask(Name, 0); } catch (FileNotFoundException) { }
                RestoreHubStart(root);
                File.Delete(Shortcut);
                Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);
                Registry.LocalMachine.DeleteSubKeyTree(StateKey, false);
                Registry.CurrentUser.DeleteSubKeyTree(RegistrySettings.Path, false);
                // A running file cannot delete itself, so the folder goes a few seconds after this process ends.
                string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
                Process.Start(new ProcessStartInfo(Path.Combine(system, "cmd.exe"),
                    "/c \"\"" + Path.Combine(system, "ping.exe") + "\" -n 4 127.0.0.1 >nul & rmdir /s /q \"" + Folder + "\"\"")
                { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = system });
                return SetupResult.Done;
            }
            catch (Exception e)
            {
                Log.File = LogFile;
                Log.Write("ERROR uninstall: " + e);
                return SetupResult.Failed;
            }
        }

        public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        static extern void SHChangeNotify(int what, uint flags, IntPtr first, IntPtr second);

        /// <summary>Asks the running copy to quit, and insists after a few seconds.</summary>
        static void StopRunning()
        {
            TrayApp.Signal(TrayApp.QuitEvent);
            for (int i = 0; i < 40; i++)
            {
                List<Process> running = Running();
                if (running.Count == 0) return;
                if (i == 39) foreach (Process p in running) { p.Kill(); p.WaitForExit(3000); }
                Thread.Sleep(200);
            }
        }

        /// <summary>Removes ModeFan 1.0.0, the same program under its first name; two copies would fight over the fans.</summary>
        static void ReplaceOldName()
        {
            string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Brand.OldId, Brand.OldId + ".exe");
            if (!File.Exists(old)) return;
            new RegistrySettings().TakeOver();
            using (Process p = Process.Start(new ProcessStartInfo(old, "--uninstall --yes") { UseShellExecute = false }))
            {
                if (!p.WaitForExit(30000)) throw new TimeoutException("The uninstaller of " + Brand.OldId + " does not finish");
                if (p.ExitCode != 0) throw new InvalidOperationException("The uninstaller of " + Brand.OldId + " returned " + p.ExitCode);
            }
            Log.Write("Replaced " + Brand.OldId);
        }

        static List<Process> Running()
        {
            List<Process> found = new List<Process>();
            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName(Name))
            {
                try { if (p.Id != me && string.Equals(p.MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase)) found.Add(p); }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
            }
            return found;
        }

        static dynamic TaskRoot()
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            return service.GetFolder("\\");
        }

        public static void StartTask() { TaskRoot().GetTask(Name).Run(null); }

        static void RegisterTask(string sid)
        {
            string xml = "<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
                + "<RegistrationInfo><Description>" + Title + ": power mode and fans from the notification area</Description></RegistrationInfo>"
                + "<Triggers><LogonTrigger><UserId>" + sid + "</UserId></LogonTrigger></Triggers>"
                + "<Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
                + "<Settings><MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>"
                + "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>"
                + "<Actions Context=\"Author\"><Exec><Command>" + Exe + "</Command><Arguments>--tray</Arguments></Exec></Actions></Task>";
            TaskRoot().RegisterTask(Name, xml, 6 /* create or update */, null, null, 3 /* interactive token */);
        }

        static void MakeShortcut()
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(Shortcut);
            link.TargetPath = Exe;
            link.Description = Text.Get("Intro");
            link.Save();
        }

        static void RegisterUninstall()
        {
            using (RegistryKey k = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", Title);
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", Title);
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("InstallLocation", Folder);
                k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024));
                k.SetValue("NoModify", 1);
                k.SetValue("NoRepair", 1);
            }
        }

        static void DisableHubStart()
        {
            List<string> names = new List<string>();
            using (RegistryKey k = Registry.LocalMachine.CreateSubKey(StateKey))
            {
                string[] before = k.GetValue("DisabledTasks") as string[];
                if (before != null) names.AddRange(before);
                foreach (dynamic task in TaskRoot().GetTasks(1))
                {
                    string name = task.Name;
                    if (!name.StartsWith(HubTasks, StringComparison.OrdinalIgnoreCase) || !task.Enabled || !StartsAtLogon(task)) continue;
                    task.Enabled = false;
                    if (!names.Contains(name)) names.Add(name);
                    Log.Write("Hub autostart task disabled: " + name);
                }
                k.SetValue("DisabledTasks", names.ToArray(), RegistryValueKind.MultiString);
                if (ForbidBackground()) k.SetValue("BackgroundForbidden", 1);
            }
        }

        /// <summary>
        /// The Hub also has background tasks of its own that Windows starts at sign-in. This is the same switch as
        /// Settings, Apps, OMEN Gaming Hub, Advanced options, Background app permissions: Never.
        /// </summary>
        static bool ForbidBackground()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(HubBackground, true))
            {
                if (k == null || Equals(k.GetValue("Disabled"), 1)) return false; // no Hub, or the user did it already
                foreach (string name in BackgroundValues) k.SetValue(name, 1, RegistryValueKind.DWord);
                Log.Write("Hub background tasks forbidden");
                return true;
            }
        }

        static void AllowBackground()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(HubBackground, true))
                if (k != null) foreach (string name in BackgroundValues) k.DeleteValue(name, false);
        }

        static bool StartsAtLogon(dynamic task)
        {
            foreach (dynamic trigger in task.Definition.Triggers) if ((int)trigger.Type == 9) return true;
            return false;
        }

        static void RestoreHubStart(dynamic root)
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(StateKey))
            {
                if (k != null && k.GetValue("BackgroundForbidden") != null) AllowBackground();
                string[] names = k == null ? null : k.GetValue("DisabledTasks") as string[];
                if (names == null) return;
                foreach (string name in names)
                    try { root.GetTask(name).Enabled = true; } catch (FileNotFoundException) { }
            }
        }
    }
}
