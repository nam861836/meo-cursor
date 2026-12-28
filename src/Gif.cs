using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Text;

namespace MeoCursor
{
    /// Dev tool: `MeoCursor.exe --gif docs` plays scripted mouse input offline and saves the README animations.
    static class Demo
    {
        const float S = 1.7f;
        const int FrameCs = 3, Steps = 4; // 33 fps, 4 simulation steps per frame
        const float Dt = FrameCs / 100f / Steps;

        public static void Save(string folder)
        {
            Directory.CreateDirectory(folder);
            Play(Path.Combine(folder, "demo.gif"));
            Styles(Path.Combine(folder, "styles.gif"));
        }

        /// One renderer plus its cat, drawn at its real place in the scene.
        sealed class Actor : IDisposable
        {
            readonly CatArt art = new CatArt(Skin.All[0]);
            readonly Cat3D solid;
            readonly int w = (int)(Overlay.CanvasW * S), h = (int)(Overlay.CanvasH * S);
            public readonly Cat Cat = new Cat { Scale = S };
            public Actor(string style) { Cat.Round = style != "2d"; if (style != "2d") solid = new Cat3D(Skin.All[0], w, h, style == "chibi"); }

            public void Draw(Graphics g)
            {
                float ox = Overlay.OriginX * S, oy = Overlay.OriginY * S, x = Cat.X - ox, y = Cat.Y - oy;
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
                ox += x - ix; oy += y - iy;
                using (Bitmap one = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    if (solid != null)
                    {
                        BitmapData bits = one.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, one.PixelFormat);
                        unsafe { solid.Render(Cat, (uint*)bits.Scan0, ox, oy); }
                        one.UnlockBits(bits);
                    }
                    using (Graphics c = Graphics.FromImage(one))
                    {
                        c.SmoothingMode = SmoothingMode.AntiAlias; c.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        if (solid != null) art.DrawEffects(c, Cat, ox, oy); else art.Draw(c, Cat, ox, oy);
                    }
                    g.DrawImageUnscaled(one, ix, iy);
                }
            }
            public void Dispose() { art.Dispose(); }
        }

        static Graphics Scene(Bitmap b)
        {
            Graphics g = Graphics.FromImage(b);
            g.Clear(Color.FromArgb(204, 216, 228));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            return g;
        }

        static void Label(Graphics g, string text, float x, float y)
        {
            using (Font f = new Font("Segoe UI Semibold", 17, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(58, 66, 82)))
            using (StringFormat c = new StringFormat { Alignment = StringAlignment.Center }) g.DrawString(text, f, b, x, y, c);
        }

        static float Smooth(float t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        static void Play(string file)
        {
            const int W = 640, H = 290;
            const float ground = 225, high = 154, left = 150, right = 500, mid = 320;
            using (Actor a = new Actor("3d"))
            using (Gif gif = new Gif(W, H, FrameCs))
            using (Bitmap dot = SystemCursors.Draw(Marker.Dot, Color.FromArgb(32, 30, 38), 32))
            using (Bitmap frame = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                float x = left, y = ground;
                for (int i = 0; i < 200; i++) a.Cat.Step(Dt, x, y, 0, 0, 0);
                int was = 0;
                const float end = 19.7f, circle = 1.8f, petting = 2.3f; // the two scenes put in before clicking and before shaking
                int n = (int)(end / Dt);
                for (int i = 0; i < n; i++)
                {
                    float t = i * Dt, extra = 0;
                    if (t > 1.9f) { extra = Math.Min(circle, t - 1.9f); t -= extra; }
                    float stroke = -1;
                    if (t > 10.2f) { stroke = Math.Min(petting, t - 10.2f); t -= stroke; }
                    int down = 0, wheel = 0;
                    string say = "Follows your mouse";
                    if (extra > 0 && extra < circle)
                    {
                        double angle = extra / circle * 2 * Math.PI;
                        x = right - 62 * (float)Math.Sin(angle); y = ground - 48 * (1 - (float)Math.Cos(angle));
                    }
                    else if (stroke >= 0 && stroke < petting) { say = "Stroke gently"; x = mid + (stroke < 1.7f ? 16 * (float)Math.Sin(stroke * 24) : 0); }
                    else if (t < 2.4f) x = left + (right - left) * Smooth((t - .4f) / 1.3f);
                    else if (t < 5.4f)
                    {
                        say = t < 3.4f ? "Left click" : t < 4.4f ? "Right click" : "Middle click";
                        float u = (t - 2.4f) % 1f % .5f;
                        if (u > .1f && u < .25f) down = t < 3.4f ? Cat.Left : t < 4.4f ? Cat.Right : Cat.Middle;
                    }
                    else if (t < 7.3f) { say = "Scroll"; if (t < 6.7f && (int)(t / .09f) != (int)((t - Dt) / .09f)) wheel = -120; }
                    else if (t < 10.2f)
                    {
                        say = "Drag"; float u = t - 7.3f;
                        if (u > .1f && u < 2.1f) down = Cat.Left;
                        x = right + (mid - right) * Smooth((u - .3f) / 1.5f);
                        y = ground + (high - ground) * Smooth((u - .12f) / .4f);
                    }
                    else if (t < 14)
                    {
                        say = "Shake"; float u = t - 10.2f;
                        x = mid + (u < .9f ? (float)Math.Sin(u / .9f * Math.PI * 10) * 105 : 0);
                    }
                    else { float u = Smooth((t - 14) / .9f); x = mid + (left - mid) * u; y = high + (ground - high) * u; }
                    a.Cat.Step(Dt, x, y, down, down & ~was, wheel);
                    was = down;
                    if (i % Steps != Steps - 1) continue;
                    using (Graphics g = Scene(frame))
                    {
                        a.Draw(g);
                        g.DrawImage(dot, x - 16, y - 16, 32, 32);
                        Label(g, say, W / 2, 12);
                    }
                    gif.Add(frame);
                }
                gif.Save(file);
            }
        }

        static void Styles(string file)
        {
            const int W = 640, H = 215;
            const float Pace = 1.1f;
            string[] keys = { "2d", "3d", "chibi" }, names = { "2D", "3D", "Chibi" };
            Act[] acts = { Act.Yarn, Act.Lick };
            using (Gif gif = new Gif(W, H, FrameCs))
            using (Bitmap frame = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                Actor[] cats = new Actor[3];
                for (int c = 0; c < 3; c++)
                {
                    cats[c] = new Actor(keys[c]);
                    for (int i = 0; i < 60; i++) cats[c].Cat.Step(Dt, W * (2 * c + 1) / 6f + 48, 150, 0, 0, 0);
                }
                foreach (Act act in acts)
                {
                    foreach (Actor a in cats) a.Cat.Play(act, Pace);
                    int n = (int)((Cat.Length(act) / Pace + .2f) / Dt);
                    for (int i = 0; i < n; i++)
                    {
                        for (int c = 0; c < 3; c++) cats[c].Cat.Step(Dt, W * (2 * c + 1) / 6f + 48, 150, 0, 0, 0);
                        if (i % Steps != Steps - 1) continue;
                        using (Graphics g = Scene(frame))
                            for (int c = 0; c < 3; c++) { cats[c].Draw(g); Label(g, names[c], W * (2 * c + 1) / 6f, 184); }
                        gif.Add(frame);
                    }
                }
                foreach (Actor a in cats) a.Dispose();
                gif.Save(file);
            }
        }
    }

    /// Small GIF89a writer: one palette of the most used colours, and each frame stores only the pixels that changed.
    sealed class Gif : IDisposable
    {
        readonly int w, h, delay;
        readonly List<ushort[]> frames = new List<ushort[]>();
        readonly long[] count = new long[32768], sumR = new long[32768], sumG = new long[32768], sumB = new long[32768];
        public Gif(int width, int height, int centiseconds) { w = width; h = height; delay = centiseconds; }

        public void Add(Bitmap b)
        {
            ushort[] f = new ushort[w * h];
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            unsafe
            {
                for (int y = 0; y < h; y++)
                {
                    byte* p = (byte*)d.Scan0 + y * d.Stride;
                    for (int x = 0; x < w; x++, p += 4)
                    {
                        int k = p[2] >> 3 << 10 | p[1] >> 3 << 5 | p[0] >> 3;
                        f[y * w + x] = (ushort)k;
                        count[k]++; sumR[k] += p[2]; sumG[k] += p[1]; sumB[k] += p[0];
                    }
                }
            }
            b.UnlockBits(d);
            frames.Add(f);
        }

        public void Save(string file)
        {
            const int Clear = 255; // palette index meaning "same as the frame before"
            int[] order = new int[32768];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => count[b].CompareTo(count[a]));
            byte[] pal = new byte[768];
            for (int i = 0; i < Clear && count[order[i]] > 0; i++)
            {
                int k = order[i];
                pal[i * 3] = (byte)(sumR[k] / count[k]); pal[i * 3 + 1] = (byte)(sumG[k] / count[k]); pal[i * 3 + 2] = (byte)(sumB[k] / count[k]);
            }
            byte[] map = new byte[32768];
            for (int k = 0; k < map.Length; k++)
            {
                if (count[k] == 0) continue;
                int r = (int)(sumR[k] / count[k]), g = (int)(sumG[k] / count[k]), b = (int)(sumB[k] / count[k]), best = int.MaxValue;
                for (int i = 0; i < Clear; i++)
                {
                    int dr = r - pal[i * 3], dg = g - pal[i * 3 + 1], db = b - pal[i * 3 + 2], e = dr * dr + dg * dg + db * db;
                    if (e < best) { best = e; map[k] = (byte)i; }
                }
            }
            using (BinaryWriter o = new BinaryWriter(File.Create(file)))
            {
                o.Write(Encoding.ASCII.GetBytes("GIF89a"));
                o.Write((ushort)w); o.Write((ushort)h); o.Write(new byte[] { 0xF7, 0, 0 }); o.Write(pal);
                o.Write(new byte[] { 0x21, 0xFF, 11 }); o.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0")); o.Write(new byte[] { 3, 1, 0, 0, 0 });
                byte[] pix = new byte[w * h];
                for (int n = 0; n < frames.Count; n++)
                {
                    ushort[] f = frames[n], was = n > 0 ? frames[n - 1] : null;
                    for (int i = 0; i < pix.Length; i++) pix[i] = was != null && map[f[i]] == map[was[i]] ? (byte)Clear : map[f[i]];
                    o.Write(new byte[] { 0x21, 0xF9, 4, 5, (byte)delay, 0, Clear, 0, 0x2C, 0, 0, 0, 0 });
                    o.Write((ushort)w); o.Write((ushort)h); o.Write((byte)0);
                    Lzw(o, pix);
                }
                o.Write((byte)0x3B);
            }
        }

        static void Lzw(BinaryWriter o, byte[] pix)
        {
            o.Write((byte)8);
            List<byte> data = new List<byte>();
            Dictionary<int, int> table = new Dictionary<int, int>();
            int next = 258, size = 9, acc = 0, held = 0, cur = pix[0];
            Action<int> put = code => { acc |= code << held; held += size; while (held >= 8) { data.Add((byte)acc); acc >>= 8; held -= 8; } };
            put(256);
            for (int i = 1; i < pix.Length; i++)
            {
                int key = cur << 8 | pix[i], found;
                if (table.TryGetValue(key, out found)) { cur = found; continue; }
                put(cur);
                if (next < 4096) { if (next == 1 << size) size++; table[key] = next++; }
                else { put(256); table.Clear(); next = 258; size = 9; }
                cur = pix[i];
            }
            put(cur);
            if (next == 1 << size && size < 12) size++;
            put(257);
            if (held > 0) data.Add((byte)acc);
            byte[] all = data.ToArray();
            for (int i = 0; i < all.Length; i += 255) { int len = Math.Min(255, all.Length - i); o.Write((byte)len); o.Write(all, i, len); }
            o.Write((byte)0);
        }

        public void Dispose() { frames.Clear(); }
    }
}
