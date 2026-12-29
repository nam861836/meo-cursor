using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace MeoCursor
{
    /// Says that the cat has left because a game started. Bottom right, never takes the keyboard from the game, goes away by itself.
    sealed class GamePopup : Form
    {
        static readonly Color Back = Color.FromArgb(250, 249, 246), Ink = Color.FromArgb(38, 36, 44), Soft = Color.FromArgb(108, 104, 116);
        readonly float s = Native.SystemDpiScale();
        readonly Bitmap cat;
        readonly string title, text;
        readonly Font big, small;

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW; c.ClassStyle |= 0x20000; return c; } }

        public GamePopup(Game game, Settings cfg, bool atStart, Action never)
        {
            title = Lang.Say(atStart ? "Chưa mở được mèo|The cat can't come out yet" : "Đã tắt mèo|The cat has left");
            text = string.Format(Lang.Say(atStart ? "{0} đang chạy và có anti-cheat. Tắt game rồi mở lại mèo nhé.|{0} is running and has anti-cheat. Close it, then open the cat again."
                : "Bạn vừa mở {0}. Chơi xong thì tự mở lại mèo nhé.|You just opened {0}. Open the cat again when you're done playing."), game.Title);
            big = new Font("Segoe UI Semibold", 16 * s, GraphicsUnit.Pixel); small = new Font("Segoe UI", 13 * s, GraphicsUnit.Pixel);
            cat = Portrait(cfg, s);

            Text = "Meo Cursor"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual; BackColor = Back; DoubleBuffered = true;
            ClientSize = new Size(Px(400), Px(132));
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - Px(16), area.Bottom - Height - Px(16));
            using (GraphicsPath p = Rounded(new RectangleF(0, 0, Width, Height), 14 * s)) Region = new Region(p);

            if (game.AntiCheat) return;
            LinkLabel link = new LinkLabel { Text = Lang.Say("Lần sau đừng tắt với game này|Don't exit for this game next time"), Font = small, LinkColor = Soft, ActiveLinkColor = Ink, LinkBehavior = LinkBehavior.HoverUnderline, AutoSize = true, Location = new Point(Px(113), Px(96)), BackColor = Back };
            link.LinkClicked += delegate { never(); Close(); };
            Controls.Add(link);
        }

        int Px(float v) { return (int)Math.Round(v * s); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(cat, Px(4), Px(10));
            TextRenderer.DrawText(g, title, big, new Rectangle(Px(113), Px(22), Width - Px(125), Px(26)), Ink, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, text, small, new Rectangle(Px(113), Px(50), Width - Px(125), Px(42)), Soft, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        static GraphicsPath Rounded(RectangleF r, float d)
        {
            d *= 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// The user's own cat, sitting.
        static Bitmap Portrait(Settings cfg, float s)
        {
            int w = (int)(108 * s), h = (int)(112 * s);
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            Cat c = new Cat { Scale = 1.35f * s };
            for (int i = 0; i < 60; i++) c.Step(.016f, 0, 0, 0, 0, 0);
            float ox = 60 * s, oy = 100 * s;
            Skin skin = Skin.All[cfg.Skin];
            if (cfg.Style > 0)
            {
                BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, b.PixelFormat);
                unsafe { new Cat3D(skin, w, h, cfg.Style == 2).Render(c, (uint*)d.Scan0, ox, oy); }
                b.UnlockBits(d);
            }
            else using (CatArt art = new CatArt(skin)) using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; art.Draw(g, c, ox, oy); }
            return b;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { cat.Dispose(); big.Dispose(); small.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
