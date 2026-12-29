using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MeoCursor
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--restore") { SystemCursors.Restore(true); return 0; }
            if (args.Length > 1 && args[0] == "--sheet") { Sheet.Save(args[1], args.Length > 2 ? args[2] : "2d"); return 0; }
            if (args.Length > 1 && args[0] == "--gif") { Demo.Save(args[1]); return 0; }

            if (args.Length > 1 && args[0] == "--bench") { Bench.Run(args[1], args.Length > 2 ? args[2] : "2d"); return 0; }

            if (args.Length > 1 && args[0] == "--popup")
            {
                Application.EnableVisualStyles();
                Settings saved = Settings.Load();
                string kind = args.Length > 2 ? args[2] : ""; // "start": refused at start-up, "safe": a game without anti-cheat
                if (args.Length > 3) Lang.English = args[3] == "en";
                using (GamePopup p = new GamePopup(new Game { Title = kind == "safe" ? "Geometry Dash" : "VALORANT", AntiCheat = kind != "safe" }, saved, kind == "start", null))
                using (Bitmap b = new Bitmap(p.Width, p.Height)) { p.Location = new Point(-9000, -9000); p.Show(); Application.DoEvents(); p.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(args[1]); }
                return 0;
            }

            if (args.Length > 1 && args[0] == "--icon") { IconFile.Save(args[1]); return 0; }
            if (args.Length > 1 && args[0] == "--games")
            {
                System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
                System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
                foreach (System.Collections.Generic.KeyValuePair<string, Game> g in GameFinder.Find()) lines.Add((g.Value.AntiCheat ? "[anti-cheat] " : "") + g.Value.Title + " : " + g.Key);
                lines.Sort(); lines.Add("scan " + t.ElapsedMilliseconds + " ms");
                System.IO.File.WriteAllLines(args[1], lines);
                return 0;
            }

            bool first;
            using (Mutex one = new Mutex(true, "MeoCursor.SingleInstance", out first))
            {
                // Reopened while the last run is still saying goodbye: wait for it instead of silently doing nothing.
                try { if (!first && !one.WaitOne(6000)) return 0; }
                catch (AbandonedMutexException) { }
                SystemCursors.Restore(true); // clean up if an earlier run was killed
                AppDomain.CurrentDomain.ProcessExit += delegate { SystemCursors.Restore(); };
                AppDomain.CurrentDomain.UnhandledException += delegate { SystemCursors.Restore(); };
                Application.EnableVisualStyles();
                using (Tray tray = new Tray()) Application.Run();
            }
            return 0;
        }
    }

    sealed class Tray : NativeWindow, IDisposable
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly Settings cfg = Settings.Load();
        Overlay overlay;
        readonly NotifyIcon icon = new NotifyIcon();
        readonly GameWatch games = new GameWatch();
        readonly System.Windows.Forms.Timer gameTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        readonly ContextMenuStrip menu = new ContextMenuStrip();

        public Tray()
        {
            Game open = cfg.GameAlert ? games.Poll(cfg.IgnoredGames, true) : null;
            if (open != null) { MakeWay(open, true); return; }
            overlay = new Overlay(cfg);
            CreateHandle(new CreateParams());
            bool hotkey = Native.RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.K); // Ctrl+Alt+K, no auto-repeat

            Toggle(menu.Items, hotkey ? "Bật mèo  (Ctrl+Alt+K)|Show the cat  (Ctrl+Alt+K)" : "Bật mèo|Show the cat", () => cfg.Enabled, v => cfg.Enabled = v);
            menu.Items.Add(new ToolStripSeparator());

            ToolStripItemCollection look = Sub("Phong cách|Style");
            string[] looks = { "2D", "3D", "3D chibi" };
            for (int i = 0; i < 3; i++) { int n = i; Choice(look, looks[i], () => cfg.Style == n, () => cfg.Style = n); }
            ToolStripItemCollection mode = Sub("Kiểu|Mode");
            Choice(mode, "Mèo là trỏ chuột|The cat is the pointer", () => cfg.AsPointer, () => cfg.AsPointer = true);
            Choice(mode, "Mèo chạy theo sau: thong thả|The cat follows: relaxed", () => !cfg.AsPointer && cfg.Follow < 15, () => { cfg.AsPointer = false; cfg.Follow = 10; });
            Choice(mode, "Mèo chạy theo sau: nhanh|The cat follows: fast", () => !cfg.AsPointer && cfg.Follow >= 15, () => { cfg.AsPointer = false; cfg.Follow = 22; });
            ToolStripItemCollection skins = Sub("Chọn mèo|Cat");
            for (int i = 0; i < Skin.All.Length; i++) { int n = i; Choice(skins, Skin.All[i].Name, () => cfg.Skin == n, () => cfg.Skin = n); }
            ToolStripItemCollection size = Sub("Kích thước|Size");
            Pick(size, new[] { "Nhỏ|Small", "Vừa|Medium", "Lớn|Large", "Rất lớn|Extra large" }, new[] { .75f, 1f, 1.4f, 2f }, () => cfg.Size, v => cfg.Size = v);
            ToolStripItemCollection mark = Sub("Điểm click|Click point");
            string[] names = { "Dấu chân|Paw print", "Chấm tròn|Dot", "Con trỏ của bạn|Your own pointer" };
            for (int i = 0; i < 3; i++) { Marker m = (Marker)i; Choice(mark, names[i], () => cfg.Marker == m, () => cfg.Marker = m); }

            menu.Items.Add(new ToolStripSeparator());
            Toggle(menu.Items, "Đu theo khi kéo chuột|Hang on while dragging", () => cfg.HoldOnDrag, v => cfg.HoldOnDrag = v);
            Toggle(menu.Items, "Ẩn khi trỏ vào chữ|Hide over text", () => cfg.HideOverText, v => cfg.HideOverText = v);
            Toggle(menu.Items, "Ẩn khi có app toàn màn hình|Hide when an app is full screen", () => cfg.HideFullscreen, v => cfg.HideFullscreen = v);
            Toggle(menu.Items, "Ẩn khỏi ảnh chụp / quay màn hình|Hide from screenshots and recordings", () => cfg.HideInCapture, v => cfg.HideInCapture = v);
            Toggle(menu.Items, "Tự tắt mèo khi mở game|Exit when a game starts", () => cfg.GameAlert, v => cfg.GameAlert = v);
            Toggle(menu.Items, "Khởi động cùng Windows|Start with Windows", AutoStart, SetAutoStart);
            menu.Items.Add(new ToolStripSeparator());
            ToolStripItemCollection lang = Sub("Ngôn ngữ (Language)|Language (Ngôn ngữ)");
            Choice(lang, "Tiếng Việt", () => !Lang.English, () => Lang.English = false);
            Choice(lang, "English", () => Lang.English, () => Lang.English = true);
            Item("Thoát|Exit").Click += delegate { Application.Exit(); };
            Relabel(menu.Items);

            icon.ContextMenuStrip = menu;
            icon.Text = "Meo Cursor";
            icon.DoubleClick += delegate { cfg.Enabled = !cfg.Enabled; Changed(); };
            UpdateIcon();
            icon.Visible = true;
            gameTimer.Tick += delegate { CheckGames(); };
            gameTimer.Start();
        }

        /// Tag keeps the text in both languages, Relabel shows the current one.
        ToolStripMenuItem Item(string text) { ToolStripMenuItem m = new ToolStripMenuItem { Tag = text }; menu.Items.Add(m); return m; }
        ToolStripItemCollection Sub(string text) { return Item(text).DropDownItems; }
        static void Relabel(ToolStripItemCollection items)
        {
            foreach (ToolStripItem i in items)
            {
                ToolStripMenuItem m = i as ToolStripMenuItem;
                if (m == null) continue;
                m.Text = Lang.Say((string)m.Tag);
                Relabel(m.DropDownItems);
            }
        }

        void Choice(ToolStripItemCollection into, string text, Func<bool> on, Action pick)
        {
            ToolStripMenuItem m = new ToolStripMenuItem { Tag = text };
            m.Click += delegate { pick(); Changed(); };
            menu.Opening += delegate { m.Checked = on(); };
            into.Add(m);
        }
        void Toggle(ToolStripItemCollection into, string text, Func<bool> get, Action<bool> set) { Choice(into, text, get, () => set(!get())); }
        void Pick(ToolStripItemCollection into, string[] names, float[] values, Func<float> get, Action<float> set)
        {
            for (int i = 0; i < names.Length; i++) { float v = values[i]; Choice(into, names[i], () => Math.Abs(get() - v) < .01f, () => set(v)); }
        }

        void CheckGames()
        {
            Game game = cfg.GameAlert ? games.Poll(cfg.IgnoredGames, false) : null;
            if (game != null) MakeWay(game, false);
        }

        /// Stop everything first (window, mouse input, system cursor), then tell the user, then exit.
        void MakeWay(Game game, bool atStart)
        {
            gameTimer.Stop();
            icon.Visible = false;
            if (overlay != null) { overlay.Stop(); Native.UnregisterHotKey(Handle, 1); }
            SystemCursors.Restore();
            GamePopup popup = new GamePopup(game, cfg, atStart, () => { cfg.IgnoredGames.Add(game.Title); cfg.Save(); });
            popup.FormClosed += delegate { Application.Exit(); };
            gameTimer.Dispose();
            System.Windows.Forms.Timer leave = new System.Windows.Forms.Timer { Interval = 5000 };
            leave.Tick += delegate { leave.Dispose(); popup.Close(); };
            leave.Start();
            popup.Show();
        }

        void Changed() { cfg.Save(); Relabel(menu.Items); overlay.Refresh(); UpdateIcon(); }

        void UpdateIcon()
        {
            Icon old = icon.Icon;
            using (Bitmap b = CatArt.HeadIcon(Skin.All[cfg.Skin], 32)) icon.Icon = Icon.FromHandle(b.GetHicon());
            if (old != null) { Native.DestroyIcon(old.Handle); old.Dispose(); }
        }

        static bool AutoStart() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("MeoCursor") != null; }
        static void SetAutoStart(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue("MeoCursor", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("MeoCursor", false);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY) { cfg.Enabled = !cfg.Enabled; Changed(); }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            gameTimer.Dispose();
            icon.Visible = false;
            icon.Dispose(); menu.Dispose();
            Native.UnregisterHotKey(Handle, 1);
            if (overlay != null) overlay.Stop();
            DestroyHandle();
        }
    }
}
