using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MeoCursor
{
    /// Dev tool: `MeoCursor.exe --sheet out.png` plays each mood offline and saves the frames as a contact sheet.
    static class Sheet
    {
        public static void Save(string file, string style)
        {
            const int cols = 8;
            const float S = 1.5f;
            string[] rows = { "sit", "walk", "run", "turn", "swat", "roll", "hold", "dizzy", "sleep", "walk", "sit", "swat", "sleep", "right", "both", "swat <", "right <", "both <", "notch", "Link", "Text", "Wait", "Busy", "Wide", "Tall", "No", "tap link", "land", "land run", "ears", "Lick", "Lick <", "Scratch", "Scratch <", "Stretch", "Look", "Look <", "Tail", "Knead", "Yarn", "Yarn <", "pet", "pet <", "wake", "Yawn", "Drowse", "pan down", "pan up", "pan up <", "rise", "rise more", "rise run", "Rub", "Rub <" };
            int cw = (int)(Overlay.CanvasW * S), ch = (int)(Overlay.CanvasH * S);
            using (Bitmap bmp = new Bitmap(cw * cols, ch * rows.Length, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            using (Font font = new Font("Segoe UI", 11))
            {
                g.Clear(Color.FromArgb(196, 208, 220));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                Stopwatch draw = new Stopwatch();
                int drawn = 0;
                for (int r = 0; r < rows.Length; r++)
                {
                    Skin skin = Skin.All[r < 9 || r > 12 ? 0 : r - 8];
                    Cat3D solid = style != "2d" ? new Cat3D(skin, cw, ch, style == "chibi") : null;
                    using (CatArt art = new CatArt(skin))
                    {
                        Cat cat = new Cat { Scale = S, Round = solid != null };
                        float x = 0, y = 0, t = 0;
                        const float dt = 1 / 144f;
                        string k = rows[r].Replace(" <", "");
                        if (k != rows[r]) for (int i = 0; i < 100; i++) cat.Step(dt, x -= 2, y, 0, 0, 0); // facing left
                        Act trick = Act.None;
                        bool plays = r > 29 && Enum.TryParse(k, out trick);
                        Cue cue;
                        if (!plays && Enum.TryParse(k, out cue)) cat.Cue = cue; else if (k == "tap link") { cat.Cue = Cue.Link; k = "swat"; }
                        for (int i = 0; i < 100; i++) cat.Step(dt, x, y, 0, 0, 0);
                        if (plays) cat.Play(trick);
                        int warm = k == "walk" || k == "run" ? 100 : k == "pet" ? 110 : k == "wake" ? 9010 : k == "sleep" ? 9000 : k.StartsWith("pan") ? 20 : k == "ears" ? 115 : k == "dizzy" ? 95 : k == "rise more" ? 90 + 340 + 150 : k.StartsWith("rise") ? 90 + 340 : k == "hold" || k.StartsWith("land") ? 50 : 0;
                        int every = plays ? (int)(Cat.Length(trick) * 144 / cols) : k == "sleep" ? 40 : k == "wake" ? 9 : k == "pet" ? 14 : k.StartsWith("pan") ? 17 : k == "ears" ? 8 : k == "sit" ? 40 : k == "notch" ? 12 : k == "hold" ? 14 : k.StartsWith("land") ? 9 : k == "dizzy" ? 12 : k == "rise more" ? 13 : k.StartsWith("rise") ? 20 : 6;
                        for (int i = 0; i < warm + every * cols; i++)
                        {
                            t += dt;
                            int down = 0, click = 0, wheel = 0;
                            if (k == "walk") x += 180 * S * dt;
                            if (k == "run") { x += 1300 * S * dt; y -= 250 * S * dt; }
                            if (k == "turn") x -= 500 * S * dt;
                            int button = k == "swat" ? Cat.Left : k == "right" ? Cat.Right : k == "both" ? Cat.Middle : 0;
                            if (button != 0) { down = i < 22 ? button : 0; click = i == 0 ? button : 0; }
                            if (k == "notch" && i == 0) wheel = -120;
                            if (k == "roll" && i % 12 == 0) wheel = -120;
                            if (k == "hold") { down = Cat.Left; click = i == 0 ? Cat.Left : 0; x = (float)Math.Sin(t * 5) * 160 * S; }
                            if (k.StartsWith("pan"))
                            {
                                click = i == 0 ? Cat.Middle : 0; cat.Pan = i > 2;
                                y = (k == "pan up" ? -1 : 1) * 200 * Math.Max(0, Math.Min(1, Math.Min((i - 50) / 25f, (130 - i) / 20f)));
                            }
                            if (k.StartsWith("land"))
                            {
                                if (i < warm) { down = Cat.Left; click = i == 0 ? Cat.Left : 0; x -= 2; }
                                else if (k == "land run") x += 500 * S * dt;
                            }
                            if (k == "pet") x = (float)Math.Sin(t * 14) * 13 * S;
                            if (k == "wake" && i > 9010 && i < 9020) x += 1;
                            if (k == "rise run" && i > 470) x += 500 * S * dt;
                            if ((k == "dizzy" || k.StartsWith("rise")) && i < 90) x = (float)Math.Sin(t * 34) * 120 * S;
                            cat.Step(dt, x, y, down, click, wheel);
                            int n = i - warm;
                            if (n < 0 || n % every != every - 1) continue;
                            int cx = n / every * cw, cy = r * ch;
                            g.ResetTransform();
                            g.SetClip(new Rectangle(cx, cy, cw, ch));
                            draw.Start();
                            if (solid == null) art.Draw(g, cat, cx + Overlay.OriginX * S, cy + Overlay.OriginY * S);
                            else using (Bitmap one = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb))
                            {
                                BitmapData bits = one.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                                unsafe { solid.Render(cat, (uint*)bits.Scan0, Overlay.OriginX * S, Overlay.OriginY * S); }
                                one.UnlockBits(bits);
                                draw.Stop();
                                g.DrawImageUnscaled(one, cx, cy);
                                art.DrawEffects(g, cat, cx + Overlay.OriginX * S, cy + Overlay.OriginY * S);
                            }
                            draw.Stop(); drawn++;
                            g.ResetTransform();
                            float mx = cx + Overlay.OriginX * S + x - cat.X, my = cy + Overlay.OriginY * S + y - cat.Y;
                            g.FillEllipse(Brushes.Crimson, mx - 3, my - 3, 6, 6);
                            g.DrawString(rows[r] + " / " + cat.Mood, font, Brushes.Black, cx + 4, cy + 2);
                            g.DrawRectangle(Pens.LightSlateGray, cx, cy, cw - 1, ch - 1);
                        }
                    }
                }
                g.ResetClip();
                g.DrawString("avg draw " + (draw.Elapsed.TotalMilliseconds / drawn).ToString("0.00") + " ms", font, Brushes.Black, 120, 2);
                bmp.Save(file, ImageFormat.Png);
            }
        }
    }
}
