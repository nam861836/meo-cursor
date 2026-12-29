using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace MeoCursor
{
    /// Written by the tray thread, read by the cat thread; every field is a word-sized value, so reads are atomic.
    sealed class Settings
    {
        public volatile bool Enabled = true, HoldOnDrag = true, HideFullscreen = true, HideOverText, HideInCapture, AsPointer = true, GameAlert = true;
        public readonly List<string> IgnoredGames = new List<string>(); // tray thread only
        public volatile int Skin, Style; // Style: 0 = 2D, 1 = 3D, 2 = 3D chibi
        public volatile float Size = 1, Follow = 22;
        public volatile Marker Marker = Marker.Dot;

        static readonly string File = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MeoCursor", "settings.ini");

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!System.IO.File.Exists(File)) return s;
                Dictionary<string, string> d = new Dictionary<string, string>();
                foreach (string l in System.IO.File.ReadAllLines(File)) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); }
                s.Enabled = Bool(d, "enabled", s.Enabled); s.HoldOnDrag = Bool(d, "hold", s.HoldOnDrag);
                s.HideFullscreen = Bool(d, "hideFullscreen", s.HideFullscreen); s.HideOverText = Bool(d, "hideOverText", s.HideOverText);
                s.HideInCapture = Bool(d, "hideInCapture", s.HideInCapture); s.AsPointer = Bool(d, "asPointer", s.AsPointer); s.Style = (int)Num(d, "style", s.Style, 0, 2);
                s.GameAlert = Bool(d, "gameAlert", s.GameAlert);
                string games, lang;
                if (d.TryGetValue("language", out lang)) Lang.English = lang != "vi";
                if (d.TryGetValue("ignoredGames", out games)) s.IgnoredGames.AddRange(games.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
                s.Skin = (int)Num(d, "skin", s.Skin, 0, MeoCursor.Skin.All.Length - 1);
                s.Size = Num(d, "size", s.Size, .4f, 4); s.Follow = Num(d, "follow", s.Follow, 4, 80);
                s.Marker = (Marker)(int)Num(d, "pointer", (int)s.Marker, 0, 2);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(File));
                System.IO.File.WriteAllLines(File, new[]
                {
                    "enabled=" + Enabled, "hold=" + HoldOnDrag, "hideFullscreen=" + HideFullscreen, "hideOverText=" + HideOverText, "hideInCapture=" + HideInCapture,
                    "skin=" + Skin, "size=" + Size.ToString(CultureInfo.InvariantCulture), "follow=" + Follow.ToString(CultureInfo.InvariantCulture), "pointer=" + (int)Marker, "asPointer=" + AsPointer, "gameAlert=" + GameAlert, "ignoredGames=" + string.Join("|", IgnoredGames), "style=" + Style, "language=" + (Lang.English ? "en" : "vi")
                });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static bool Bool(Dictionary<string, string> d, string k, bool def) { string v; bool b; return d.TryGetValue(k, out v) && bool.TryParse(v, out b) ? b : def; }
        static float Num(Dictionary<string, string> d, string k, float def, float min, float max)
        {
            string v; float f;
            if (!d.TryGetValue(k, out v) || !float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) || float.IsNaN(f)) return def;
            return Math.Max(min, Math.Min(max, f));
        }
    }
}
