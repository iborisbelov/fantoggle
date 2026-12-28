using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;

namespace FanToggle
{
    /// <summary>
    /// Opens a link in the user's browser or mail program. FanToggle has administrator rights and the browser must not
    /// inherit them, so the desktop, which runs without them, is asked to open the link.
    /// </summary>
    static class Links
    {
        static readonly Guid ShellWindows = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");

        public static void Open(string address)
        {
            try
            {
                object windows = Activator.CreateInstance(Type.GetTypeFromCLSID(ShellWindows));
                object[] find = { 0, null, 8, 0, 1 }; // the desktop window, as an object that takes commands
                ParameterModifier byRef = new ParameterModifier(5);
                byRef[0] = byRef[1] = byRef[3] = true;
                dynamic desktop = windows.GetType().InvokeMember("FindWindowSW", BindingFlags.InvokeMethod, null, windows, find, new[] { byRef }, null, null);
                desktop.Document.Application.ShellExecute(address);
            }
            catch (Exception e)
            {
                Log.Write("ERROR opening a link: " + e.Message);
                try { using (Process.Start("explorer.exe", "\"" + address + "\"")) { } } catch (Win32Exception) { }
            }
        }
    }
}
