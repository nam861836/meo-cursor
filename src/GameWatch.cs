using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MeoCursor
{
    sealed class Game { public string Title; public bool AntiCheat; }

    /// Notices that a game has started, from the list of running program names only.
    /// It never opens a handle to another process: anti-cheats watch for that.
    sealed unsafe class GameWatch
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Entry { public uint Size, Usage, Pid; public IntPtr Heap; public uint Module, Threads, Parent; public int Priority; public uint Flags; public fixed char Exe[260]; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll")] static extern bool Process32FirstW(IntPtr snap, ref Entry e);
        [DllImport("kernel32.dll")] static extern bool Process32NextW(IntPtr snap, ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        readonly Dictionary<string, Game> known = new Dictionary<string, Game>(StringComparer.OrdinalIgnoreCase);
        bool accepted;
        readonly List<Game> running = new List<Game>();
        volatile Dictionary<string, Game> installed = new Dictionary<string, Game>(); // from GameFinder, replaced as a whole
        volatile bool scanned;
        bool settled;
        int refresh, quiet, rescan;

        public GameWatch()
        {
            Add("VALORANT", "VALORANT.exe", "VALORANT-Win64-Shipping.exe");
            Add("Teamfight Tactics", "TFTClient.exe", "TFT.exe", "TFTClient-Win64-Shipping.exe");
            Add("League of Legends", "LeagueClient.exe", "LeagueClientUx.exe", "League of Legends.exe");
            Add("Apex Legends", "r5apex.exe", "r5apex_dx12.exe");
            Add("Delta Force", "DeltaForceClient-Win64-Shipping.exe");
            Add("Genshin Impact", "GenshinImpact.exe"); Add("Zenless Zone Zero", "ZenlessZoneZero.exe"); Add("Honkai: Star Rail", "StarRail.exe");
            Add("Counter-Strike 2", "cs2.exe"); Add("Fortnite", "FortniteClient-Win64-Shipping.exe"); Add("PUBG", "TslGame.exe");
            Add("Rainbow Six Siege", "RainbowSix.exe", "RainbowSix_DX11.exe"); Add("Overwatch", "Overwatch.exe"); Add("GTA V", "GTA5.exe", "GTA5_Enhanced.exe");
            Add("Escape from Tarkov", "EscapeFromTarkov.exe"); Add("Rust", "RustClient.exe");
        }

        void Add(string title, params string[] exes) { Game g = new Game { Title = title, AntiCheat = true }; foreach (string e in exes) known[e] = g; }

        /// Returns a game the cat should make way for, or null. atStart: games that are already open.
        /// Opening the cat next to an ordinary game is the user's choice, so only anti-cheat games count then, and they cannot be ignored.
        public Game Poll(ICollection<string> ignored, bool atStart)
        {
            if (refresh-- <= 0) { refresh = 60; LearnFromWindows(); }
            if (rescan-- <= 0)
            {
                rescan = 600; // about every ten minutes, to pick up newly installed games
                System.Threading.ThreadPool.QueueUserWorkItem(delegate { installed = GameFinder.Find(); scanned = true; });
            }
            if (!settled) { atStart = true; settled = scanned; } // games found by the first scan were already open
            Scan();
            if (running.Count == 0) { if (++quiet >= 3) accepted = false; return null; }
            quiet = 0;
            if (running[0].AntiCheat) return running[0]; // Scan puts these first
            if (atStart) accepted = true;
            if (accepted) return null;
            foreach (Game g in running) if (!ignored.Contains(g.Title)) return g;
            return null;
        }

        void Scan()
        {
            running.Clear();
            // Last resort for a game nothing else knows: whatever holds the screen in exclusive Direct3D mode.
            uint fullscreen = 0;
            int state;
            if (Native.SHQueryUserNotificationState(out state) == 0 && state == 3) GetWindowThreadProcessId(GetForegroundWindow(), out fullscreen);
            IntPtr snap = CreateToolhelp32Snapshot(2, 0);
            if (snap != new IntPtr(-1))
            {
                Entry e = new Entry { Size = (uint)sizeof(Entry) };
                for (bool ok = Process32FirstW(snap, ref e); ok; ok = Process32NextW(snap, ref e))
                {
                    Game g;
                    string exe = new string(e.Exe);
                    if (fullscreen != 0 && e.Pid == fullscreen && !known.ContainsKey(exe) && !installed.ContainsKey(exe)) known[exe] = new Game { Title = TitleFrom(exe) };
                    if ((known.TryGetValue(exe, out g) || installed.TryGetValue(exe, out g)) && !running.Contains(g)) { if (g.AntiCheat) running.Insert(0, g); else running.Add(g); }
                }
                CloseHandle(snap);
            }
            // Steam publishes which game it is running
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            {
                object id = k == null ? null : k.GetValue("RunningAppID");
                if (!(id is int) || (int)id == 0 || (int)id == 431960) return; // 431960 = Wallpaper Engine
                string key = "steam:" + id;
                Game g;
                if (!known.TryGetValue(key, out g))
                    using (RegistryKey app = k.OpenSubKey(@"Apps\" + id))
                        known[key] = g = new Game { Title = (app == null ? null : app.GetValue("Name") as string) ?? "Game trên Steam" };
                running.Add(g);
            }
        }

        /// Windows keeps its own list of programs it recognised as games (for Game Bar).
        void LearnFromWindows()
        {
            try
            {
                using (RegistryKey root = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
                {
                    if (root == null) return;
                    foreach (string name in root.GetSubKeyNames())
                        using (RegistryKey k = root.OpenSubKey(name))
                        {
                            string path = k == null ? null : k.GetValue("MatchedExeFullPath") as string;
                            if (string.IsNullOrEmpty(path)) continue;
                            string exe = path.Substring(path.LastIndexOf('\\') + 1);
                            if (exe.Length > 0 && !known.ContainsKey(exe)) known[exe] = new Game { Title = TitleFrom(path) };
                        }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
        }

        /// "...\common\Hollow Knight\hollow_knight.exe" -> "Hollow Knight"; otherwise the exe name.
        static string TitleFrom(string path)
        {
            string[] parts = path.Split('\\');
            int common = Array.FindIndex(parts, p => p.Equals("common", StringComparison.OrdinalIgnoreCase));
            if (common >= 0 && common + 2 < parts.Length) return parts[common + 1];
            string exe = parts[parts.Length - 1];
            return exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? exe.Substring(0, exe.Length - 4) : exe;
        }
    }
}
