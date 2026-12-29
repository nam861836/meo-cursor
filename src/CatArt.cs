using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MeoCursor
{
    sealed class Skin
    {
        public string Name;
        public Color Fur, Far, Light, Points, Stripe, Eye, Line;
        public bool Striped, Patched, EyesOnly;
        static Color C(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }
        static Skin Make(string name, int fur, int far, int light, int points, int stripe, int eye, int line, bool striped, bool patched)
        {
            return new Skin { Name = name, Fur = C(fur), Far = C(far), Light = C(light), Points = C(points), Stripe = C(stripe), Eye = C(eye), Line = C(line), Striped = striped, Patched = patched, EyesOnly = fur == 0x2B2A33 };
        }
        public static readonly Skin[] All =
        {
            //                                    fur       far leg   muzzle    points    stripe    eye       line
            Make("Mun (đen)|Black",              0x2B2A33, 0x1D1C24, 0x3D3B48, 0x2B2A33, 0x1D1C24, 0xFFC83D, 0x0E0D12, false, false),
            Make("Cam (mướp cam)|Orange tabby",  0xF4A24C, 0xD9832F, 0xFFE9CF, 0xF4A24C, 0xD0752A, 0x8CCB5E, 0x5A2E12, true, false),
            Make("Xám (mướp xám)|Grey tabby",    0x9AA3B2, 0x7C8595, 0xE9ECF1, 0x9AA3B2, 0x69717F, 0xF2C14E, 0x2E333D, true, false),
            Make("Xiêm|Siamese",                 0xF3E6D3, 0xCDB79C, 0xE0C9AC, 0x6B4A3A, 0xF3E6D3, 0x63B4EE, 0x35231B, false, false),
            Make("Tam thể|Calico",               0xFFFAF2, 0xE3D8CA, 0xFFFFFF, 0xFFFAF2, 0xF0953F, 0x7CC46A, 0x3B2A22, false, true),
        };
    }

    /// Draws a Cat. All GDI+ objects are created once per skin and reused, so a frame leaves almost nothing for the GC.
    sealed class CatArt : IDisposable
    {
        const float Rim = 2.1f;
        readonly Skin skin;
        readonly SolidBrush white = new SolidBrush(Color.White), pink = new SolidBrush(Color.FromArgb(244, 154, 160)), dark = new SolidBrush(Color.FromArgb(24, 20, 26)),
            shadow = new SolidBrush(Color.FromArgb(38, 0, 0, 0)), headShade = new SolidBrush(Color.FromArgb(36, 0, 0, 0)), star = new SolidBrush(Color.FromArgb(255, 200, 50)),
            ring = new SolidBrush(Color.White),
            patch = new SolidBrush(Color.FromArgb(62, 54, 58));
        readonly SolidBrush fur, light, points, stripe, eye;
        readonly Pen limb, rimPen, line, detail, whisker, starRim, zPen, zRim;
        readonly PointF[] ear = new PointF[3], tail = new PointF[9], starPts = new PointF[10], zPts = new PointF[4];

        public CatArt(Skin s)
        {
            skin = s;
            fur = new SolidBrush(s.Fur); light = new SolidBrush(s.Light); points = new SolidBrush(s.Points); stripe = new SolidBrush(s.Stripe); eye = new SolidBrush(s.Eye);
            limb = Round(s.Fur, 7); rimPen = Round(Color.White, Rim * 2); line = Round(s.Line, 1.3f); detail = Round(s.Stripe, 2);
            whisker = Round(Color.FromArgb(120, s.Fur.GetBrightness() < .3f ? Color.White : s.Line), .6f);
            starRim = Round(Color.White, 2); zPen = Round(Color.FromArgb(70, 76, 100), 1.8f); zRim = Round(Color.White, 4.2f);
        }

        static Pen Round(Color c, float w) { return new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }; }

        public void Dispose()
        {
            foreach (IDisposable d in new IDisposable[] { cheek, trunk, heart, burst, detailYarn, white, pink, dark, shadow, headShade, star, ring, patch, fur, light, points, stripe, eye, limb, rimPen, line, detail, whisker, starRim, zPen, zRim }) d.Dispose();
        }

        readonly GraphicsPath cheek = new GraphicsPath(), heart = new GraphicsPath();
        readonly Pen burst = Round(Color.White, 2);
        readonly Pen detailYarn = Round(Color.White, 1.1f);
        readonly float[] sole = new float[4];
        readonly float[] posed = new float[P.Count];
        /// The pose with a licking or scratching paw moved to its spot on the head.
        float[] ToFace(Cat cat)
        {
            Array.Copy(cat.Out, posed, P.Count);
            posed[P.HdA] += cat.HeadTilt;
            ToFace(P.F1X, cat.PawUp, cat.PawU * 16 + 2, cat.PawV * 13);
            ToFace(P.B1X, cat.HindUp, -cat.HindU * 17, cat.HindV * 13);
            return posed;
        }
        void ToFace(int foot, float up, float x, float y)
        {
            double a = posed[P.HdA] * Math.PI / 180;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            posed[foot] += (posed[P.HdX] + x * c - y * s - posed[foot]) * up;
            posed[foot + 1] += (posed[P.HdY] + x * s + y * c - posed[foot + 1]) * up;
        }

        /// ox, oy: where the cat's ground point goes on the surface, in pixels (fractions give sub-pixel motion).
        public void Draw(Graphics g, Cat cat, float ox, float oy)
        {
            float[] p = ToFace(cat);
            float s = cat.Scale, f = cat.Facing * cat.Across;
            f = f < 0 ? -.45f + .55f * f : .45f + .55f * f; // never paper-thin while turning

            g.ResetTransform();
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(s, s);
            GraphicsState flat = g.Save();

            if (cat.Ground > .1f)
            {
                shadow.Color = Color.FromArgb((int)(38 * cat.Ground), 0, 0, 0);
                float c = (p[P.HipX] + p[P.ChX]) / 2 * f, r = 17 + Math.Abs(p[P.ChX] - p[P.HipX]) * .4f;
                g.FillEllipse(shadow, c - r, -3.5f, r * 2, 7);
            }

            g.ScaleTransform(f, 1);
            g.TranslateTransform(p[P.PivX], p[P.PivY]);
            g.RotateTransform(p[P.Rot]);
            g.TranslateTransform(-p[P.PivX], -p[P.PivY]);

            BuildTail(p);
            for (int i = 0; i < 4; i++) sole[i] = cat.Sole(P.F1X + i * 2);
            Layer(g, cat, p, true);
            Layer(g, cat, p, false);

            g.Restore(flat);
            Effects(g, cat);
        }

        void Effects(Graphics g, Cat cat)
        {
            float f = cat.Facing;
            if (cat.DizzyW > .25f) Stars(g, cat, f);
            if (cat.SleepW > .3f) Zs(g, cat, f);
            if (cat.BusyW > .02f) Ring(g, cat);
            if (cat.Dust < 1) Puffs(g, cat);
            if (cat.Hit < 1) Burst(g, cat);
            if (cat.PetW > .03f || cat.RubW > .03f) Hearts(g, cat, f);
            if (cat.YarnW > .03f) Yarn(g, cat);
            if (Math.Abs(cat.PanV) >= .05f) Wake(g, cat);
        }

        /// Speed lines streaming off the ball while a page autoscrolls: below it on the way up, above it on the way down.
        void Wake(Graphics g, Cat cat)
        {
            float v = Math.Abs(cat.PanV), way = -Math.Sign(cat.PanV);
            for (int i = 0; i < 3; i++)
            {
                float t = cat.Time * (1.6f + 1.6f * v) + i * .37f;
                t -= (float)Math.Floor(t);
                float x = (i - 1) * 10, y = -15 + way * (19 - Math.Abs(i - 1) * 3 + t * 9), len = (4 + 5 * v) * (float)Math.Sin(t * Math.PI);
                int alpha = (int)(255 * Math.Min(1, v * 3) * Math.Sin(t * Math.PI));
                zRim.Color = Color.FromArgb(alpha, 255, 255, 255); zPen.Color = Color.FromArgb(alpha, 122, 118, 136);
                g.DrawLine(zRim, x, y, x, y + way * len); g.DrawLine(zPen, x, y, x, y + way * len);
            }
        }

        /// Dust kicked out to both sides on landing; hidden when the cat runs off, since it would be dragged along.
        void Puffs(Graphics g, Cat cat)
        {
            float t = cat.Dust, o = 1 - (1 - t) * (1 - t);
            int alpha = (int)(210 * (1 - t) * (1 - cat.MoveW));
            if (alpha <= 0) return;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++)
                {
                    float r = (4.2f - i * .8f) * (.55f + .6f * o), x = side * (17 + (9 + i * 6) * o), y = -1.5f - (2 - i) * 4 * o;
                    ring.Color = Color.FromArgb(alpha, 226, 220, 210);
                    g.FillEllipse(ring, x - r, y - r, r * 2, r * 2);
                }
        }

        /// A click: three short, thick sparks above the spot, so what was clicked stays visible.
        void Burst(Graphics g, Cat cat)
        {
            float t = cat.Hit, o = 1 - (1 - t) * (1 - t) * (1 - t), k = cat.HitPower, x = cat.HitX, y = cat.HitY;
            int alpha = (int)(255 * Math.Min(1, (1 - t) * 1.6f));
            for (int pass = 0; pass < 2; pass++)
            {
                burst.Width = pass == 0 ? 4.8f : 2.7f;
                burst.Color = pass == 0 ? Color.FromArgb(alpha, Color.White) : Color.FromArgb(alpha, 255, 184, 46);
                for (int i = -1; i <= 1; i++)
                {
                    double a = -Math.PI / 2 + i * .5;
                    float c = (float)Math.Cos(a), s = (float)Math.Sin(a), from = (8 + 5 * o) * k, to = from + (i == 0 ? 5.5f : 4) * k * (1 - t);
                    g.DrawLine(burst, x + c * from, y + s * from, x + c * to, y + s * to);
                }
            }
        }

        /// Loading ring round the click point.
        void Ring(Graphics g, Cat cat)
        {
            const int dots = 8;
            float turn = cat.Time * 1.15f, radius = 10.5f * cat.BusyW;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < dots; i++)
                {
                    double a = i * Math.PI * 2 / dots;
                    float age = turn - i / (float)dots, r;
                    age -= (float)Math.Floor(age);                  // 0 = the head of the comet
                    r = (2.5f - 1.5f * age) * cat.BusyW + (pass == 0 ? 1.1f : 0);
                    float x = cat.PointerX + (float)Math.Cos(a) * radius, y = cat.PointerY + (float)Math.Sin(a) * radius;
                    ring.Color = pass == 0 ? Color.White : Color.FromArgb(255, (int)(58 + 120 * age), (int)(134 + 70 * age), (int)(246 - 10 * age));
                    g.FillEllipse(ring, x - r, y - r, r * 2, r * 2);
                }
        }

        /// Stars and Zs only, on top of the 3D cat.
        public void DrawEffects(Graphics g, Cat cat, float ox, float oy)
        {
            if (cat.DizzyW <= .25f && cat.SleepW <= .3f && cat.BusyW <= .02f && cat.Dust >= 1 && cat.Hit >= 1 && cat.PetW <= .03f && cat.RubW <= .03f && cat.YarnW <= .03f && Math.Abs(cat.PanV) < .05f) return;
            g.ResetTransform();
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(cat.Scale, cat.Scale);
            Effects(g, cat);
        }

        void Layer(Graphics g, Cat cat, float[] p, bool rim)
        {
            bool front = cat.PawsInFront;
            if (rim || !cat.TailInFront) Tail(g, rim);
            Limb(g, p[P.HipX] - 1, p[P.HipY] + 2, p[P.B2X], p[P.B2Y], skin.Far, rim, sole[3]);
            if (rim || cat.HoldW <= .3f) Limb(g, p[P.ChX], p[P.ChY] + 3, p[P.F2X], p[P.F2Y], skin.Far, rim, sole[1]);
            Body(g, cat, p, rim);
            Limb(g, p[P.HipX] + 1, p[P.HipY] + 3, p[P.B1X], p[P.B1Y], skin.Fur, rim, sole[2]);
            if (rim || !front) Limb(g, p[P.ChX] + 1, p[P.ChY] + 3, p[P.F1X], p[P.F1Y], skin.Fur, rim, sole[0]);
            if (!rim && cat.TailInFront) Tail(g, false);
            bool hang = cat.HoldW > .3f;
            if (!rim && hang) { Limb(g, p[P.ChX] - 5, p[P.ChY], p[P.F2X], p[P.F2Y], skin.Far, false, sole[1]); Limb(g, p[P.ChX] + 5, p[P.ChY], p[P.F1X], p[P.F1Y], skin.Far, false, sole[0]); }
            Head(g, cat, p, rim);
            if (!rim && cat.HindUp > .3f) Over(g, p[P.HipX] + (p[P.B1X] - p[P.HipX]) * .45f - 1, p[P.HipY] + (p[P.B1Y] - p[P.HipY]) * .45f, p[P.B1X], p[P.B1Y], sole[2]);
            if (rim || !front) return;
            if (hang) { Paw(g, p[P.F2X], p[P.F2Y]); Paw(g, p[P.F1X], p[P.F1Y]); Pads(g, p[P.ChX] - 5, p[P.ChY], p[P.F2X], p[P.F2Y], sole[1]); Pads(g, p[P.ChX] + 5, p[P.ChY], p[P.F1X], p[P.F1Y], sole[0]); }
            else if (cat.PawUp > .3f) Over(g, p[P.ChX] + 3, p[P.ChY] + 2, p[P.F1X], p[P.F1Y], sole[0]);
            else Limb(g, p[P.ChX] + 3, p[P.ChY] + 2, p[P.F1X], p[P.F1Y], skin.Fur, false, sole[0]);
        }

        /// A leg across the head: a thin edge keeps it readable, fur on fur.
        void Over(Graphics g, float x0, float y0, float x1, float y1, float pads)
        {
            limb.Width = 9; limb.Color = skin.EyesOnly ? Color.FromArgb(78, 74, 90) : skin.Far;
            g.DrawLine(limb, x0, y0, x1, y1);
            Limb(g, x0, y0, x1, y1, skin.Fur, false, pads);
        }

        void Limb(Graphics g, float x0, float y0, float x1, float y1, Color c, bool rim, float pads)
        {
            limb.Width = rim ? 7 + Rim * 2 : 7;
            limb.Color = rim ? Color.White : c;
            g.DrawLine(limb, x0, y0, x1, y1);
            if (rim) return;
            SolidBrush sock = skin.Points != skin.Fur ? points : skin.Striped ? light : null;
            if (sock != null) g.FillEllipse(sock, x1 - 3.5f, y1 - 3.3f, 7, 6.8f);
            Pads(g, x0, y0, x1, y1, pads);
        }

        /// One big pad and three toe beans, pointing the way the leg does.
        void Pads(Graphics g, float x0, float y0, float x1, float y1, float show)
        {
            if (show < .05f) return;
            float dx = x1 - x0, dy = y1 - y0, l = (float)Math.Sqrt(dx * dx + dy * dy) + .01f, r = 1.65f * show, b = .75f * show;
            dx /= l; dy /= l;
            g.FillEllipse(pink, x1 - dx * .5f - r, y1 - dy * .5f - r, r * 2, r * 2);
            for (int k = -1; k <= 1; k++)
            {
                float a = 2.3f - .5f * k * k, s = k * 1.9f, x = x1 + dx * a - dy * s, y = y1 + dy * a + dx * s;
                g.FillEllipse(pink, x - b, y - b, b * 2, b * 2);
            }
        }

        void Paw(Graphics g, float x, float y) { g.FillEllipse(skin.Points != skin.Fur ? points : skin.Striped ? light : fur, x - 3.8f, y - 3.8f, 7.6f, 7.6f); }

        void Circle(Graphics g, Brush b, float x, float y, float r, bool rim)
        {
            if (rim) g.DrawEllipse(rimPen, x - r, y - r, r * 2, r * 2);
            g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        }

        readonly PointF[] torso = new PointF[14];
        readonly GraphicsPath trunk = new GraphicsPath();
        void Body(Graphics g, Cat cat, float[] p, bool rim)
        {
            float hx = p[P.HipX], hy = p[P.HipY], hr = p[P.HipR], cx = p[P.ChX], cy = p[P.ChY], cr = p[P.ChR];
            float dx = cx - hx, dy = cy - hy, d = (float)Math.Sqrt(dx * dx + dy * dy) + .01f, nx = -dy / d, ny = dx / d;
            Brush b = rim ? white : fur;
            float x0, y0, r0, x1, y1, r1;
            cat.Spine(p, 0, out x0, out y0, out r0); cat.Spine(p, 1, out x1, out y1, out r1);
            for (int i = 0; i < 7; i++)
            {
                float sx, sy, sr, ax, ay, bx, by, no;
                cat.Spine(p, i / 6f, out sx, out sy, out sr);
                cat.Spine(p, i / 6f - .02f, out ax, out ay, out no); cat.Spine(p, i / 6f + .02f, out bx, out by, out no);
                float tx = bx - ax, ty = by - ay, tl = (float)Math.Sqrt(tx * tx + ty * ty) + 1e-4f;
                tx /= tl; ty /= tl;
                torso[i] = new PointF(sx - ty * sr, sy + tx * sr); torso[13 - i] = new PointF(sx + ty * sr, sy - tx * sr);
            }
            trunk.Reset(); trunk.AddCurve(torso, 0, 6, .5f); trunk.AddCurve(torso, 7, 6, .5f); trunk.CloseFigure();
            if (rim) g.DrawPath(rimPen, trunk);
            Circle(g, b, x0, y0, r0, rim); Circle(g, b, x1, y1, r1, rim);
            g.FillPath(b, trunk);
            if (rim) return;
            // the back is the side away from +normal (the belly) when the cat stands
            if (skin.Striped)
            {
                detail.Width = 2.4f;
                for (int i = 0; i < 3; i++)
                {
                    float t = -.15f + i * .42f, r = hr + (cr - hr) * t, x = hx + dx * t, y = hy + dy * t;
                    g.DrawLine(detail, x - nx * (r - 1.5f), y - ny * (r - 1.5f), x - nx * r * .35f, y - ny * r * .35f);
                }
            }
            else if (skin.Patched)
            {
                g.FillEllipse(stripe, hx - nx * hr * .35f - 6.5f, hy - ny * hr * .35f - 5.5f, 13, 11);
                g.FillEllipse(patch, cx - nx * cr * .4f - 4.5f, cy - ny * cr * .4f - 4, 9, 8);
            }
        }

        void BuildTail(float[] p)
        {
            double a = p[P.TailA] * Math.PI / 180, x = p[P.HipX] - p[P.HipR] * .75, y = p[P.HipY] + p[P.HipR] * .35;
            for (int i = 0; i < tail.Length; i++)
            {
                tail[i] = new PointF((float)x, (float)y);
                x += Math.Cos(a) * 4.3; y += Math.Sin(a) * 4.3; a += p[P.TailC] * Math.PI / 180;
            }
        }

        void Tail(Graphics g, bool rim)
        {
            limb.Width = rim ? 6 + Rim * 2 : 6;
            limb.Color = rim ? Color.White : skin.Points;
            g.DrawCurve(limb, tail, .5f);
            if (rim) return;
            if (skin.Striped) { limb.Color = skin.Stripe; limb.StartCap = limb.EndCap = LineCap.Flat; for (int i = 2; i < 8; i += 2) g.DrawLine(limb, tail[i], Mid(tail[i], tail[i + 1])); limb.StartCap = limb.EndCap = LineCap.Round; }
            if (skin.Patched) { limb.Color = patch.Color; g.DrawLine(limb, tail[7], tail[8]); }
        }

        static PointF Mid(PointF a, PointF b) { return new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2); }

        void Ear(Graphics g, float side, float back, bool rim)
        {
            float tipX = side * 10.5f - back * 4, tipY = -19.9f + back * 6;
            ear[0] = new PointF(side * 13.1f, -4); ear[1] = new PointF(tipX, tipY); ear[2] = new PointF(side * 3, -10.8f);
            limb.Width = rim ? 3.5f + Rim * 2 : 3.5f;
            limb.Color = rim ? Color.White : skin.Patched ? (side < 0 ? skin.Stripe : patch.Color) : skin.Points;
            g.DrawPolygon(limb, ear);
            if (rim) return;
            g.FillPolygon(skin.Patched ? (side < 0 ? stripe : patch) : points, ear);
            for (int i = 0; i < 3; i++) ear[i] = new PointF(side * 9 + (ear[i].X - side * 9) * .5f, -10.5f + (ear[i].Y + 10.5f) * .55f);
            g.FillPolygon(skin.EyesOnly ? light : pink, ear);
        }

        void Head(Graphics g, Cat cat, float[] p, bool rim)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(p[P.HdX], p[P.HdY]);
            g.RotateTransform(p[P.HdA]);
            Ear(g, -1, cat.Ears[0], rim); Ear(g, 1, cat.Ears[1], rim);
            if (rim) { g.DrawEllipse(rimPen, -16, -13, 32, 26); g.Restore(st); return; }

            g.FillEllipse(headShade, -14, -9, 28, 24);
            g.FillEllipse(fur, -16, -13, 32, 26);
            float away = 1 - cat.Stare, lx = (cat.LookX * 1.2f + 2) * away - cat.HeadYaw * .13f, ly = cat.LookY * .8f * away; // the whole face turns slightly towards the pointer

            if (skin.Striped)
            {
                detail.Width = 2;
                g.DrawLine(detail, lx, -11.5f, lx, -7); g.DrawLine(detail, lx - 4.5f, -10.8f, lx - 4, -7.5f); g.DrawLine(detail, lx + 4.5f, -10.8f, lx + 4, -7.5f);
                g.DrawLine(detail, -14.5f, 1.5f, -11.5f, 2);
            }
            if (cat.Tongue > .05f) g.FillEllipse(pink, lx - 2, ly + 5.5f, 4, 5.5f * cat.Tongue);
            if (skin.EyesOnly)
            {
                Yawn(g, cat, lx, ly);
                Eye(g, cat, lx - 6.8f, ly + 1, p[P.Eye], -1); Eye(g, cat, lx + 6.8f, ly + 1, p[P.Eye], 1);
                g.Restore(st);
                return;
            }
            if (skin.Points != skin.Fur) { g.FillEllipse(light, lx - 9, ly - 4, 18, 16); }
            else g.FillEllipse(light, lx - 6, ly + 2.5f, 12, 8.5f);

            Eye(g, cat, lx - 6.8f, ly, p[P.Eye], -1); Eye(g, cat, lx + 6.8f, ly, p[P.Eye], 1);
            g.FillEllipse(pink, lx - 1.6f, ly + 3.6f, 3.2f, 2.3f);
            line.Width = 1;
            line.Color = skin.Fur.GetBrightness() < .3f ? Color.FromArgb(150, 148, 165) : skin.Line;
            g.DrawArc(line, lx - 3.4f, ly + 4.8f, 3.4f, 3, 20, 140); g.DrawArc(line, lx, ly + 4.8f, 3.4f, 3, 20, 140);
            Yawn(g, cat, lx, ly);
            g.DrawLine(whisker, lx - 9, ly + 5, lx - 17, ly + 3.8f); g.DrawLine(whisker, lx - 9, ly + 7, lx - 16.5f, ly + 8);
            g.DrawLine(whisker, lx + 9, ly + 5, lx + 15, ly + 3.8f); g.DrawLine(whisker, lx + 9, ly + 7, lx + 14.5f, ly + 8);
            g.Restore(st);
        }

        void Yawn(Graphics g, Cat cat, float x, float y)
        {
            float m = cat.Mouth, w = 2 + 1.2f * m, h = 3.8f * m;
            if (m < .03f) return;
            y += 8.2f;
            ring.Color = Color.FromArgb(112, 36, 50);
            g.FillEllipse(ring, x - w, y - h, w * 2, h * 2);
            g.FillEllipse(pink, x - w * .75f, y + h * .05f, w * 1.5f, h * .9f);
        }

        readonly PointF[] swirl = new PointF[27];
        void Eye(Graphics g, Cat cat, float x, float y, float open, int side)
        {
            const float rx = 3.9f, ry = 4.7f;
            line.Width = 1.4f;
            line.Color = skin.Fur.GetBrightness() < .3f ? skin.Eye : skin.Line;
            if (cat.Spirals)
            {
                const float R = 4.6f;
                g.FillEllipse(dark, x - R - .7f, y - R - .7f, R * 2 + 1.4f, R * 2 + 1.4f);
                g.FillEllipse(eye, x - R, y - R, R * 2, R * 2);
                for (int i = 0; i < swirl.Length; i++)
                {
                    double a = i * .42 - cat.Time * 9.4;
                    float r = i * (R - .5f) / (swirl.Length - 1);
                    swirl[i] = new PointF(x + (float)Math.Cos(a) * r * side, y + (float)Math.Sin(a) * r);
                }
                line.Width = 1.1f; line.Color = dark.Color;
                g.DrawLines(line, swirl);
                return;
            }
            // Closing, the eye keeps its round top and a cheek rises over it, down to a happy arc. Squashing it flat looks human.
            float o = Math.Min(1, open), h = ry * (.8f + .2f * o);
            y += 2 * (1 - o);
            if (o < .2f) { g.DrawArc(line, x - 3.4f, y - h + .6f, 6.8f, 4.6f, 195, 150); return; }
            GraphicsState whole = null;
            if (o < .98f)
            {
                whole = g.Save();
                float top = y - h + 1.8f + (2 * h + 1) * o;
                cheek.Reset(); cheek.AddEllipse(x - 7, top, 14, 18);
                g.SetClip(cheek, CombineMode.Exclude);
            }
            g.FillEllipse(dark, x - rx - .7f, y - h - .7f, rx * 2 + 1.4f, h * 2 + 1.4f);
            g.FillEllipse(eye, x - rx, y - h, rx * 2, h * 2);
            float ax = x + cat.LookX * 1.1f * (1 - cat.Stare), ay = y + cat.LookY * 1.1f * (1 - cat.Stare) - 1.4f * (1 - o), ph = Math.Min(3.5f, h * .8f);
            g.FillEllipse(dark, ax - 2.4f, ay - ph, 4.8f, ph * 2);
            g.FillEllipse(white, ax - 1.9f, ay - ph * .75f, 1.9f, Math.Min(1.9f, ph));
            if (whole != null) g.Restore(whole);
        }

        void Stars(Graphics g, Cat cat, float f)
        {
            // round the head: beside the cat while it lies on its back, above it once it is up again
            float mx = -20 + (cat.Out[P.HdX] + 20) * cat.Up, my = -35 + (cat.Out[P.HdY] - 17 + 35) * cat.Up;
            for (int i = 0; i < 3; i++)
            {
                double a = cat.Time * 4.5 + i * Math.PI * 2 / 3;
                float x = mx * f + (float)Math.Cos(a) * 15, y = my + (float)Math.Sin(a) * 4.5f, r = (3.6f + (float)Math.Sin(a) * .8f) * cat.DizzyW;
                for (int k = 0; k < 10; k++)
                {
                    double b = k * Math.PI / 5 - Math.PI / 2 + cat.Time;
                    float q = (k & 1) == 0 ? r : r * .48f;
                    starPts[k] = new PointF(x + (float)Math.Cos(b) * q, y + (float)Math.Sin(b) * q);
                }
                g.DrawPolygon(starRim, starPts);
                g.FillPolygon(star, starPts);
            }
        }

        void Hearts(Graphics g, Cat cat, float f)
        {
            for (int i = 0; i < 3; i++)
            {
                float t = cat.Time * .75f + i / 3f;
                t -= (float)Math.Floor(t);
                int alpha = (int)(255 * Math.Min(1, 1.6 * Math.Sin(t * Math.PI)) * Math.Max(cat.PetW, cat.RubW));
                float r = 2.6f + t * 1.6f, x = 6 * f + (i - 1) * 13 + (float)Math.Sin(t * 5 + i * 2) * 2.5f, y = -54 - t * 22;
                heart.Reset();
                heart.AddBezier(x, y + r, x - r * 2.1f, y - r * .3f, x - r * 1.1f, y - r * 1.7f, x, y - r * .5f);
                heart.AddBezier(x, y - r * .5f, x + r * 1.1f, y - r * 1.7f, x + r * 2.1f, y - r * .3f, x, y + r);
                zRim.Color = Color.FromArgb(alpha, Color.White); ring.Color = Color.FromArgb(alpha, 242, 104, 128);
                g.DrawPath(zRim, heart); g.FillPath(ring, heart);
            }
        }

        /// A ball of yarn with its loose end trailing on the ground.
        void Yarn(Graphics g, Cat cat)
        {
            const float R = 7;
            float x = cat.YarnX, y = cat.YarnY, side = cat.Facing >= 0 ? 1 : -1, w = cat.YarnW * Math.Max(0, Math.Min(1, (70 - Math.Abs(x)) / 10));
            if (w <= .03f) return;
            int alpha = (int)(255 * w);
            shadow.Color = Color.FromArgb((int)(38 * w), 0, 0, 0);
            g.FillEllipse(shadow, x - R, -2, R * 2, 4);
            // the loose end
            float wave = (float)Math.Sin(cat.YarnRoll * 1.4f) * 2;
            zRim.Color = Color.FromArgb(alpha, Color.White); zPen.Color = Color.FromArgb(alpha, 226, 92, 116);
            for (int pass = 0; pass < 2; pass++)
                g.DrawBezier(pass == 0 ? zRim : zPen, x, y + R - 1, x + side * 6, 1 + wave, x + side * 10, -3 - wave, x + side * 15, 0);
            ring.Color = Color.FromArgb(alpha, Color.White); g.FillEllipse(ring, x - R - 1.9f, y - R - 1.9f, R * 2 + 3.8f, R * 2 + 3.8f);
            ring.Color = Color.FromArgb(alpha, 240, 118, 138); g.FillEllipse(ring, x - R, y - R, R * 2, R * 2);
            GraphicsState st = g.Save();
            g.TranslateTransform(x, y); g.RotateTransform(cat.YarnRoll * 57.3f);
            detailYarn.Color = Color.FromArgb(alpha, 200, 70, 98);
            for (int i = -1; i <= 1; i++) g.DrawArc(detailYarn, -R - 3 + i * 3.2f, -R * .8f, 9, R * 1.6f, -62, 124);
            for (int i = 0; i < 2; i++) g.DrawArc(detailYarn, -1.5f + i * 2.4f, -5.2f + i * 2.8f, 6, 5, 170, 120);
            g.Restore(st);
        }

        void Zs(Graphics g, Cat cat, float f)
        {
            for (int i = 0; i < 2; i++)
            {
                float t = cat.Time * .38f + i * .5f;
                t -= (float)Math.Floor(t);
                int alpha = (int)(255 * Math.Sin(t * Math.PI) * Math.Min(1, cat.SleepW));
                float r = 2 + t * 2.2f, x = 24 * f + (float)Math.Sin(t * 5) * 2.5f + t * 6, y = -43 - t * 20;
                zPts[0] = new PointF(x - r, y - r); zPts[1] = new PointF(x + r, y - r); zPts[2] = new PointF(x - r, y + r); zPts[3] = new PointF(x + r, y + r);
                zRim.Color = Color.FromArgb(alpha, Color.White); zPen.Color = Color.FromArgb(alpha, 70, 76, 100);
                g.DrawLines(zRim, zPts); g.DrawLines(zPen, zPts);
            }
        }

        /// Head only, used for the tray icon.
        public static Bitmap HeadIcon(Skin skin, int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            Cat cat = new Cat();
            Array.Copy(cat.Pose, cat.Out, P.Count);
            using (CatArt art = new CatArt(skin))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size / 40f, size / 40f);
                g.TranslateTransform(20 - cat.Out[P.HdX], 25 - cat.Out[P.HdY]);
                art.Head(g, cat, cat.Out, true);
                art.Head(g, cat, cat.Out, false);
            }
            return bmp;
        }
    }
}
