using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace FanToggle
{
    public interface ISettings
    {
        string Get(string name);
        void Set(string name, string value); // null removes the value
    }

    public sealed class RegistrySettings : ISettings
    {
        public const string Path = @"Software\" + Brand.Id;
        const string OldPath = @"Software\" + Brand.OldId;

        /// <summary>Brings the choices of the program's previous name over, unless there are newer ones.</summary>
        public void TakeOver()
        {
            using (RegistryKey old = Registry.CurrentUser.OpenSubKey(OldPath))
            {
                if (old == null) return;
                foreach (string name in new[] { "Profile", "Language" })
                {
                    string value = old.GetValue(name) as string;
                    if (value != null && Get(name) == null) Set(name, value);
                }
            }
        }

        public string Get(string name)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Path))
                return k == null ? null : k.GetValue(name) as string;
        }

        public void Set(string name, string value)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Path))
            {
                if (value == null) k.DeleteValue(name, false);
                else k.SetValue(name, value);
            }
        }
    }

    public sealed class MemorySettings : ISettings
    {
        readonly Dictionary<string, string> _values = new Dictionary<string, string>();
        public string Get(string name) { string v; return _values.TryGetValue(name, out v) ? v : null; }
        public void Set(string name, string value) { if (value == null) _values.Remove(name); else _values[name] = value; }
    }

    /// <summary>A short log next to the program, so that a failure can be explained later.</summary>
    public static class Log
    {
        static readonly object Gate = new object();
        public static string File;

        public static void Write(string text)
        {
            if (File == null) return;
            lock (Gate)
            {
                try
                {
                    FileInfo f = new FileInfo(File);
                    if (f.Exists && f.Length > 256 * 1024) f.Delete();
                    System.IO.File.AppendAllText(File, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + text + Environment.NewLine);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
