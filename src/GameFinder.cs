using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MeoCursor
{
    /// Finds installed games from the launchers' own records and from game-engine files, so new games need no manual entry.
    /// Reads the registry and lists files on disk; it never looks at running processes.
    static class GameFinder
    {
        const string Wow = @"SOFTWARE\WOW6432Node\";
        static readonly Regex NotTheGame = new Regex("unins|setup|install|crash|helper|redist|update|service|report|launcher|cef|webview|editor|server|diagnos|benchmark|createdump|config|dotnet|python|^java|^node|^7z|^ue4prereq|^ueprereq", RegexOptions.IgnoreCase);
        static readonly Regex SkipFolder = new Regex("^(engine|plugins|content|_commonredist|redist.*|directx|mono.*|.*_data|locales|logs|wallpaper_engine|steamworks shared|steamvr)$", RegexOptions.IgnoreCase);
        static readonly Regex AntiCheatFile = new Regex("easyanticheat|^eac|battleye|^beservice|anticheat|vanguard|gameguard|xigncode|^mhyprot|hoyokprotect", RegexOptions.IgnoreCase);

        /// exe name -> game
        public static Dictionary<string, Game> Find()
        {
            Dictionary<string, Game> found = new Dictionary<string, Game>(StringComparer.OrdinalIgnoreCase);
            Try(() => Riot(found)); Try(() => Steam(found)); Try(() => Epic(found));
            Try(() => Installs(found, Registry.LocalMachine, Wow + @"Ubisoft\Launcher\Installs", "InstallDir", null));
            Try(() => Installs(found, Registry.LocalMachine, Wow + @"GOG.com\Games", "path", "gameName"));
            Try(() => Installs(found, Registry.LocalMachine, Wow + "EA Games", "Install Dir", "DisplayName"));
            Try(() => Installs(found, Registry.LocalMachine, @"SOFTWARE\EA Games", "Install Dir", "DisplayName"));
            foreach (string publisher in new[] { @"Software\Cognosphere\HYP", @"Software\miHoYo\HYP" }) { string p = publisher; Try(() => HoYo(found, p)); }
            const string uninstall = @"Microsoft\Windows\CurrentVersion\Uninstall";
            Try(() => AnyInstalled(found, Registry.LocalMachine, @"SOFTWARE\" + uninstall)); Try(() => AnyInstalled(found, Registry.LocalMachine, Wow + uninstall)); Try(() => AnyInstalled(found, Registry.CurrentUser, @"SOFTWARE\" + uninstall));
            return found;
        }

        static void Try(Action a)
        {
            try { a(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (ArgumentException) { }       // malformed path in someone's registry entry
            catch (NotSupportedException) { }
        }

        static void Riot(Dictionary<string, Game> found)
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata");
            if (!Directory.Exists(root)) return;
            foreach (string file in Directory.GetFiles(root, "*.product_settings.yaml", SearchOption.AllDirectories))
            {
                Match m = Regex.Match(File.ReadAllText(file), "product_install_full_path:\\s*\"?([^\"\\r\\n]+)");
                if (!m.Success) continue;
                string path = m.Groups[1].Value.Trim().Replace('/', '\\').TrimEnd('\\'), name = Path.GetFileName(path);
                if (name.Equals("live", StringComparison.OrdinalIgnoreCase)) name = Path.GetFileName(Path.GetDirectoryName(path));
                if (!name.Equals("Riot Client", StringComparison.OrdinalIgnoreCase)) Folder(found, path, name, true); // the launcher may run all day
            }
        }

        static void Steam(Dictionary<string, Game> found)
        {
            string steam;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) steam = k == null ? null : k.GetValue("SteamPath") as string;
            if (steam == null) return;
            string list = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (!File.Exists(list)) return;
            foreach (Match m in Regex.Matches(File.ReadAllText(list), "\"path\"\\s*\"([^\"]+)\""))
            {
                string common = Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), @"steamapps\common");
                if (Directory.Exists(common)) foreach (string game in Directory.GetDirectories(common)) if (!SkipFolder.IsMatch(Path.GetFileName(game))) Folder(found, game, Path.GetFileName(game), false);
            }
        }

        static void Epic(Dictionary<string, Game> found)
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(root)) return;
            foreach (string file in Directory.GetFiles(root, "*.item"))
            {
                string json = File.ReadAllText(file);
                if (!Regex.IsMatch(json, "\"games\"", RegexOptions.IgnoreCase)) continue; // engine and tools live here too
                string path = Json(json, "InstallLocation"), name = Json(json, "DisplayName");
                if (path != null) Folder(found, path, name ?? Path.GetFileName(path), false);
            }
        }
        static string Json(string text, string key) { Match m = Regex.Match(text, "\"" + key + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""); return m.Success ? Regex.Unescape(m.Groups[1].Value) : null; }

        static void Installs(Dictionary<string, Game> found, RegistryKey hive, string key, string pathValue, string nameValue)
        {
            using (RegistryKey root = hive.OpenSubKey(key))
                if (root != null) foreach (string sub in root.GetSubKeyNames())
                    using (RegistryKey k = root.OpenSubKey(sub))
                    {
                        string path = k.GetValue(pathValue) as string;
                        if (string.IsNullOrEmpty(path)) continue;
                        path = path.Replace('/', '\\').TrimEnd('\\');
                        Folder(found, path, (nameValue == null ? null : k.GetValue(nameValue) as string) ?? Path.GetFileName(path), false);
                    }
        }

        static void HoYo(Dictionary<string, Game> found, string key)
        {
            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(key)) if (root != null) HoYoKey(found, root, 0);
        }
        static void HoYoKey(Dictionary<string, Game> found, RegistryKey k, int depth)
        {
            string path = k.GetValue("GameInstallPath") as string;
            if (!string.IsNullOrEmpty(path)) Folder(found, path, Path.GetFileName(path.TrimEnd('\\')), true);
            if (depth < 3) foreach (string sub in k.GetSubKeyNames()) using (RegistryKey s = k.OpenSubKey(sub)) HoYoKey(found, s, depth + 1);
        }

        /// Anything else in "Apps & features" counts only if a game engine is visible in its folder.
        static void AnyInstalled(Dictionary<string, Game> found, RegistryKey hive, string key)
        {
            using (RegistryKey root = hive.OpenSubKey(key))
                if (root != null) foreach (string sub in root.GetSubKeyNames())
                    using (RegistryKey k = root.OpenSubKey(sub))
                    {
                        string path = k.GetValue("InstallLocation") as string, name = k.GetValue("DisplayName") as string;
                        if (string.IsNullOrEmpty(path) || name == null) continue;
                        path = path.Trim('"', ' ').Replace('/', '\\').TrimEnd('\\');
                        if (path.Split('\\').Length < 3 && !Regex.IsMatch(path, @"^[A-Z]:\\(?!Program Files|Windows|Users)[^\\]+$", RegexOptions.IgnoreCase)) continue; // too broad to be one app
                        Try(() => Engine(found, path, name));
                    }
        }

        static void Engine(Dictionary<string, Game> found, string path, string name)
        {
            List<string> exes = new List<string>();
            bool antiCheat = false;
            Walk(path, 3, dir =>
            {
                bool unity = File.Exists(Path.Combine(dir, "UnityPlayer.dll"));
                foreach (string e in Directory.GetFiles(dir, "*.exe")) if (unity || e.EndsWith("-Shipping.exe", StringComparison.OrdinalIgnoreCase)) exes.Add(e);
                antiCheat |= HasAntiCheat(dir);
            });
            Record(found, exes, name, antiCheat);
        }

        static void Folder(Dictionary<string, Game> found, string path, string name, bool antiCheat)
        {
            List<string> exes = new List<string>();
            Walk(path, 4, dir => { exes.AddRange(Directory.GetFiles(dir, "*.exe")); antiCheat |= HasAntiCheat(dir); });
            Record(found, exes, name, antiCheat);
        }

        static bool HasAntiCheat(string dir)
        {
            foreach (string e in Directory.GetFileSystemEntries(dir)) if (AntiCheatFile.IsMatch(Path.GetFileName(e))) return true;
            return false;
        }

        static void Record(Dictionary<string, Game> found, List<string> exes, string name, bool antiCheat)
        {
            Game game = new Game { Title = name, AntiCheat = antiCheat };
            foreach (string e in exes)
            {
                string exe = Path.GetFileName(e);
                if (!NotTheGame.IsMatch(exe) && !AntiCheatFile.IsMatch(exe) && !found.ContainsKey(exe)) found[exe] = game;
            }
        }

        static void Walk(string dir, int depth, Action<string> visit)
        {
            if (!Directory.Exists(dir)) return;
            Try(() => visit(dir));
            if (depth == 0) return;
            Try(() =>
            {
                foreach (string sub in Directory.GetDirectories(dir))
                    if (!SkipFolder.IsMatch(Path.GetFileName(sub)) && (File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) Walk(sub, depth - 1, visit);
            });
        }
    }
}
