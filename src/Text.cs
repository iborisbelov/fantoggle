using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace FanToggle
{
    /// <summary>Every word people see. Translations are the files in src\lang, one "Key=Text" per line.</summary>
    static class Text
    {
        public const string Setting = "Language";
        const string English = "en";
        static readonly Assembly Me = Assembly.GetExecutingAssembly();
        static readonly Dictionary<string, string> Fallback = Load(English);
        static Dictionary<string, string> _words = Fallback;

        /// <summary>The language in use, such as "ru" or "pt-BR".</summary>
        public static string Code = English;

        public static readonly string[] Codes = Me.GetManifestResourceNames()
            .Where(n => n.StartsWith("lang.")).Select(n => n.Substring(5, n.Length - 9)).OrderBy(n => n, StringComparer.Ordinal).ToArray();

        /// <summary>Takes a code from Codes; anything else means the language of Windows.</summary>
        public static void Use(string code)
        {
            Code = Array.IndexOf(Codes, code) >= 0 ? code : Closest(CultureInfo.CurrentUICulture);
            _words = Load(Code);
        }

        public static string Closest(CultureInfo culture)
        {
            string full = culture.Name;
            for (CultureInfo c = culture; c.Name.Length > 0; c = c.Parent)
            {
                if (Array.IndexOf(Codes, c.Name) >= 0) return c.Name;
                switch (c.Name)
                {
                    case "zh-Hant": return "zh-TW";
                    case "zh-Hans": case "zh": return "zh-CN";
                    case "pt": return "pt-PT";
                    case "sr": case "bs": return "sr-Latn";
                    case "nn": case "no": return "nb";
                }
            }
            return English;
        }

        public static string Get(string key, params object[] args)
        {
            string text;
            if (!_words.TryGetValue(key, out text)) text = Fallback[key];
            return args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
        }

        public static string Of(Profile p)
        {
            string fan = Get(p.Fan.ToString());
            if (p.Fan == FanMode.Manual) fan += " " + (p.Step + 1) + "/" + Profile.StepCount(p.Mode);
            return Get(p.Mode.ToString()) + ", " + fan;
        }

        public static bool RightToLeft { get { return CultureInfo.GetCultureInfo(Code).TextInfo.IsRightToLeft; } }

        /// <summary>The name of a language in that language, with a capital letter.</summary>
        public static string NameOf(string code)
        {
            CultureInfo c = CultureInfo.GetCultureInfo(code);
            string name = c.NativeName;
            return c.TextInfo.ToUpper(name.Substring(0, 1)) + name.Substring(1);
        }

        public static Dictionary<string, string> Load(string code)
        {
            Dictionary<string, string> words = new Dictionary<string, string>();
            using (StreamReader r = new StreamReader(Me.GetManifestResourceStream("lang." + code + ".txt")))
                for (string line = r.ReadLine(); line != null; line = r.ReadLine())
                {
                    int i = line.IndexOf('=');
                    if (i > 0) words[line.Substring(0, i)] = line.Substring(i + 1);
                }
            return words;
        }
    }
}
