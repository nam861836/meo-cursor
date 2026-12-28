using System;
using System.Drawing;

namespace MeoCursor
{
    /// Draws the same Cat as a lit 3D model, in software: no GPU device, so no driver memory.
    /// The body is a set of tapered capsules seen by an orthographic camera. Each one is solved per pixel (depth + normal),
    /// and neighbours are blended by depth so they read as one soft shape. Silhouette distance gives the edge smoothing and outline.
    /// Model axes: f = forward, y = down, s = the cat's side. Screen axes: x right, y down, z towards the viewer.
    sealed unsafe class Cat3D
    {
        const float Rim = 1.9f, None = -1e9f, Fringe = -1e8f, Side = 1.12f;
        const byte Plain = 0, HeadId = 1, BodyId = 2;

        struct V { public float X, Y, Z; public V(float x, float y, float z) { X = x; Y = y; Z = z; } }
        /// Rotation matrix; the columns are where the model axes f, y, s point.
        struct M
        {
            public float A, B, C, D, E, F, G, H, I;
            public V Mul(float x, float y, float z) { return new V(A * x + B * y + C * z, D * x + E * y + F * z, G * x + H * y + I * z); }
            public V Inv(float x, float y, float z) { return new V(A * x + D * y + G * z, B * x + E * y + H * z, C * x + F * y + I * z); }
            public static M operator *(M p, M q)
            {
                V a = p.Mul(q.A, q.D, q.G), b = p.Mul(q.B, q.E, q.H), c = p.Mul(q.C, q.F, q.I);
                return new M { A = a.X, B = b.X, C = c.X, D = a.Y, E = b.Y, F = c.Y, G = a.Z, H = b.Z, I = c.Z };
            }
            static float Cos(float d) { return (float)Math.Cos(d * Math.PI / 180); }
            static float Sin(float d) { return (float)Math.Sin(d * Math.PI / 180); }
            /// In the f-y plane (nose down is positive).
            public static M Nod(float d) { float c = Cos(d), s = Sin(d); return new M { A = c, B = -s, D = s, E = c, I = 1 }; }
            /// Tilts towards +s, like a cocked head.
            public static M Roll(float d) { float c = Cos(d), s = Sin(d); return new M { A = 1, E = c, F = s, H = -s, I = c }; }
            /// About the vertical (positive turns the nose towards +s / the viewer).
            public static M Yaw(float d) { float c = Cos(d), s = Sin(d); return new M { A = c, C = -s, E = 1, G = s, I = c }; }
            /// Camera looking down on the cat.
            public static M Camera(float d) { float c = Cos(d), s = Sin(d); return new M { A = 1, E = c, F = s, H = -s, I = c }; }
        }
        struct Rgb { public float R, G, B; public Rgb(Color c) { R = c.R / 255f; G = c.G / 255f; B = c.B / 255f; } }

        readonly Skin skin;
        readonly Rgb fur, light, points, stripe, eye, line, pink, dark, patch;
        readonly bool black;
        readonly int w, h;
        readonly float[] z, sd, nx, ny, nz, cr, cg, cb;
        readonly byte[] id;
        readonly V[] tail = new V[9];
        int x0, y0, x1, y1;                 // touched area
        float scale, ox, oy;
        M view, body, head;
        V pivot, headAt;

        // proportions; the defaults are the slim cat, the constructor swaps in the chibi set
        readonly bool chibi;
        readonly float headR = 12.6f, headW = 3.2f, eyeS = 6.6f, eyeY = -.3f, eyeRx = 4.1f, eyeRy = 5, pupilRx = 2.5f, pupilRy = 3.6f, shine = 1.05f,
            footR = 3.2f, legR = 1, tailR = 3.4f, tailStep = 4.3f, headTurn = 40;
        readonly float[] q = new float[P.Count];

        public Cat3D(Skin s, int width, int height, bool chibiStyle = false)
        {
            if (chibiStyle)
            {
                chibi = true;
                headR = 17; headW = 4.6f; eyeS = 9.6f; eyeY = 3.4f; eyeRx = 5.1f; eyeRy = 6.2f; pupilRx = 3.9f; pupilRy = 5.1f; shine = 1.4f;
                footR = 4.1f; legR = 1.12f; tailR = 4.3f; tailStep = 3.7f; headTurn = 46;
            }
            skin = s; w = width; h = height;
            fur = new Rgb(s.Fur); light = new Rgb(s.Light); points = new Rgb(s.Points); stripe = new Rgb(s.Stripe); eye = new Rgb(s.Eye); line = new Rgb(s.Line);
            pink = new Rgb(Color.FromArgb(244, 154, 160)); dark = new Rgb(Color.FromArgb(20, 16, 22)); patch = new Rgb(Color.FromArgb(62, 54, 58));
            black = s.EyesOnly;
            int n = w * h;
            z = new float[n]; sd = new float[n]; nx = new float[n]; ny = new float[n]; nz = new float[n]; cr = new float[n]; cg = new float[n]; cb = new float[n]; id = new byte[n];
        }

        /// target: w*h premultiplied BGRA pixels; ox, oy: where the cat's ground point goes, in pixels.
        public void Render(Cat cat, uint* target, float originX, float originY)
        {
            float[] p = Squash(cat);
            float face = Math.Max(-1, Math.Min(1, cat.Facing));
            scale = cat.Scale; ox = originX; oy = originY;
            for (int i = 0; i < z.Length; i++) { z[i] = None; sd[i] = None; }
            x0 = w; y0 = h; x1 = y1 = 0;

            // Turning is a real rotation past the viewer, from three-quarter right to three-quarter left.
            // The three-quarter part follows cos(Rot), which keeps the face on the viewer's side when the cat is upside down.
            float upright = (float)Math.Cos(p[P.Rot] * Math.PI / 180);
            view = M.Camera(14) * M.Yaw(cat.BodyYaw + 30 * face * (upright - 1) + 28 * face * cat.TapW + cat.Heading); // and it faces the viewer to tap, so left and right read clearly
            body = view * M.Nod(p[P.Rot]);
            pivot = view.Mul(p[P.PivX] * Side, p[P.PivY], 0);
            float px = p[P.PivX] * Side, py = p[P.PivY];
            float stare = cat.Stare, turn = headTurn - cat.LookX * 14 - 26 * cat.TapW + cat.HeadYaw, nod = p[P.HdA] + cat.LookY * 10;
            turn += (32 * cat.Front - turn) * cat.OrbitW;
            turn += (60 - turn) * stare; nod += (-14 - nod) * stare; // undo the three-quarter view and the camera looking down
            head = body * M.Yaw(cat.HeadSide * turn + (float)Math.Sin(cat.Time * 15) * 24 * cat.HeadShake) * M.Roll(cat.TapSide * 11 + cat.HeadTilt * face) * M.Nod(nod);

            Build(cat, p, px, py, face);
            Shade(cat, p, target, face);
        }

        /// Same animation, baby proportions: short low body, stubby legs, and a big head that rests on the ground instead of sinking in.
        float[] Squash(Cat cat)
        {
            Array.Copy(cat.Out, q, P.Count);
            Array.Copy(cat.Rest, 0, q, P.F1X, 4); // taps are added in screen space, see Leg
            if (!chibi) return q;
            float mid = (q[P.HipX] + q[P.ChX]) / 2, hip = (mid - q[P.HipX]) * .4f, chest = (mid - q[P.ChX]) * .4f, low = .85f + .15f * cat.HoldW;
            float headX = q[P.HdX] - q[P.ChX], headY = q[P.HdY] - q[P.ChY];
            q[P.HipX] += hip; q[P.B1X] += hip; q[P.B2X] += hip; q[P.ChX] += chest;
            q[P.F1X] += chest * (1 - Reach(q[P.F1Y])); q[P.F2X] += chest * (1 - Reach(q[P.F2Y]));
            q[P.HipY] *= low; q[P.ChY] *= low; q[P.HipR] *= 1.04f; q[P.ChR] *= 1.08f;
            q[P.HdX] = q[P.ChX] + headX * .5f;
            float y = q[P.ChY] + headY * .9f - 2 + 3 * cat.HoldW, over = .5f - .5f * (float)Math.Cos(q[P.Rot] * Math.PI / 180);
            q[P.HdY] = Math.Min(y, 1 - headR) * (1 - over) + Math.Max(y, 2 * q[P.PivY] + headR) * over;
            return q;
        }
        /// 0 = paw on the ground, 1 = paw stretched out to the pointer.
        static float Reach(float footY) { return Sat((-3 - footY) / 8); }

        V At(float f, float y, float s, float px, float py)
        {
            V v = body.Mul(f * Side - px, y - py, s);
            return new V(ox + (v.X + pivot.X) * scale, oy + (v.Y + pivot.Y) * scale, (v.Z + pivot.Z) * scale);
        }
        V OnHead(float f, float y, float s)
        {
            V v = head.Mul(f, y, s);
            return new V(headAt.X + v.X * scale, headAt.Y + v.Y * scale, headAt.Z + v.Z * scale);
        }

        float bend, arch;
        void Build(Cat cat, float[] p, float px, float py, float face)
        {
            // torso
            bend = cat.Bend * (chibi ? .7f : 1); arch = cat.Arch;
            for (int i = 0; i <= Links; i++)
            {
                float t = i / (float)Links, sx, sy, sr;
                cat.Spine(p, t, out sx, out sy, out sr);
                spine[i] = At(sx, sy, bend * (t * t * 1.5f - t * 1.5f + .55f * t), px, py); // the middle swings out, the chest goes in
                thick[i] = sr * scale;
            }
            Trunk();

            headAt = At(p[P.HdX], p[P.HdY], bend * .85f, px, py);

            // legs: slightly apart, socks where the skin has them
            Leg(cat, p, P.B1X, P.HipX, P.HipY, 1, 5.5f, 5.2f, px, py, face); Leg(cat, p, P.B2X, P.HipX, P.HipY, 1, -5.5f, 5.2f, px, py, face);
            float hang = 1 - cat.HoldW * .5f;
            Leg(cat, p, P.F1X, P.ChX, P.ChY, 2, 4.6f * hang + bend * .5f, 4, px, py, face); Leg(cat, p, P.F2X, P.ChX, P.ChY, 2, -4.6f * hang + bend * .5f, 4, px, py, face);

            // tail: same curve as in 2D, brought round to the viewer's side when asleep
            double a = p[P.TailA] * Math.PI / 180, x = p[P.HipX] - p[P.HipR] * .7, y = p[P.HipY] + p[P.HipR] * .3;
            float curve = -tailStep * tailStep / 90; // on the round track the tail follows the curve
            for (int i = 0; i < tail.Length; i++)
            {
                tail[i] = At((float)x, (float)y, cat.SleepW * face * Math.Min(1, i / 2.5f) * 11 + cat.OrbitW * face * curve * i * i - cat.Bend * .05f * i * i, px, py);
                x += Math.Cos(a) * tailStep; y += Math.Sin(a) * tailStep; a += p[P.TailC] * Math.PI / 180;
            }
            for (int i = 0; i < 8; i++)
            {
                Rgb c = skin.Striped && (i & 1) == 0 && i > 0 ? stripe : skin.Patched && i > 5 ? patch : points;
                Cone(tail[i], tailR - i * .11f, tail[i + 1], tailR - .1f - i * .11f, i == 0 ? 3 : chibi ? 3 : 1.6f, c, Plain);
            }

            // head
            if (cat.Tongue > .05f) Cone(OnHead(headR - 1.5f, headR * .5f, 0), 2, OnHead(headR - 1 + 2 * cat.Tongue, headR * .5f + 3.2f * cat.Tongue, 0), 1.9f, .5f, pink, Plain);
            for (int side = -1; side <= 1; side += 2)
            {
                float back = cat.Ears[side < 0 ? 0 : 1];
                Rgb c = skin.Patched ? (side < 0 ? stripe : patch) : points;
                if (chibi)
                {
                    // a wide, soft triangle: three cones fanned out from the skull to one rounded tip
                    V top = OnHead(-1 - back * 7, -21.5f + back * 6, side * (15.5f + back * 2));
                    Cone(OnHead(-1, -13.5f, side * 5.5f), 3.4f, top, 2.5f, 3, c, Plain);
                    Cone(OnHead(-1, -10, side * 11), 5, top, 2.5f, 3, c, Plain);
                    Cone(OnHead(-1, -6, side * 17.5f), 3.4f, top, 2.5f, 3, c, Plain);
                    Cone(OnHead(3, -13, side * 11.8f), 4, OnHead(1 - back * 7, -19 + back * 6, side * (14.6f + back * 2)), 1.6f, .8f, black ? light : pink, Plain);
                    continue;
                }
                V tip = OnHead(-1 - back * 7, -21 + back * 5, side * (10.5f + back * 2));
                Cone(OnHead(-1, -8, side * 7.6f), 5.6f, tip, 1.4f, 2, c, Plain);
                Cone(OnHead(2.6f, -9.5f, side * 8), 2.9f, OnHead(.6f - back * 6, -18.3f + back * 4.5f, side * (10 + back * 2)), .75f, .6f, black ? light : pink, Plain);
            }
            Cone(OnHead(0, 0, -headW), headR, OnHead(0, 0, headW), headR, 3, fur, HeadId);
            if (!black) Cone(OnHead(headR - 3.4f, eyeY + 5.3f, -1.8f), 4.3f, OnHead(headR - 3.4f, eyeY + 5.3f, 1.8f), 4.3f, 1.5f, light, HeadId);
        }

        void Leg(Cat cat, float[] p, int foot, int jx, int jy, float forward, float s, float r, float px, float py, float face)
        {
            float raised = 0;
            if (jx == P.ChX) raised = Reach(p[foot + 1]) * (1.6f + s * .21f * face); // hanging: undo the camera tilt
            raised += footR - 3.2f;
            V top = At(p[jx] + forward, p[jy] + 3, s * .78f, px, py), end = At(p[foot], p[foot + 1] - .4f - raised, s, px, py), toe = At(p[foot] + 1.8f, p[foot + 1] - .1f - raised, s, px, py);
            int paw = foot == P.F1X ? 0 : 1;
            float reach = jx == P.ChX ? cat.Tapping[paw] : 0;
            if (reach > 0)
            {
                // Straight to the pointer on screen, and a little in front of the chest.
                V hit = new V(ox + cat.PointerX * scale, oy + (cat.PointerY + cat.Lane(paw) * face * .9f) * scale, top.Z + 7 * scale);
                float dx = hit.X - top.X, dy = hit.Y - top.Y, far = (float)Math.Sqrt(dx * dx + dy * dy), max = 38 * scale;
                if (far > max) { hit.X = top.X + dx * max / far; hit.Y = top.Y + dy * max / far; }
                float lift = cat.Arc(paw) * scale;
                end = new V(end.X + (hit.X - end.X) * reach, end.Y + (hit.Y - end.Y) * reach - lift, end.Z + (hit.Z - end.Z) * reach);
                toe = new V(toe.X + (hit.X - toe.X) * reach, toe.Y + (hit.Y - toe.Y) * reach - lift, toe.Z + (hit.Z - toe.Z) * reach);
            }
            bool near = (s > 0) == (face >= 0), front = jx == P.ChX;
            Rgb coat = fur;
            float up = !near ? 0 : front ? cat.PawUp : cat.HindUp;
            if (up > .001f)
            {
                if (black) Mix(ref coat, new Rgb(Color.FromArgb(104, 99, 118)), up * .6f); // black on black would vanish
                // To a spot on the surface of the head, whichever way the head is turned.
                float u = front ? cat.PawU : cat.HindU, v = front ? cat.PawV : cat.HindV, side = face >= 0 ? 1 : -1;
                if (front) u = Math.Max(.05f, .05f + (u - .4f) * 3.3f); // licking: in front of the mouth, where the tongue is; washing: out by the cheek
                float f = (float)Math.Sqrt(Math.Max(0, 1 - u * u - v * v)), r0 = headR + footR * .55f;
                V hit = OnHead(f * r0, v * r0, side * u * (r0 + headW));
                end = new V(end.X + (hit.X - end.X) * up, end.Y + (hit.Y - end.Y) * up, end.Z + (hit.Z - end.Z) * up);
                hit = OnHead(f * r0, v * r0 - 1.8f, side * u * (r0 + headW));
                toe = new V(toe.X + (hit.X - toe.X) * up, toe.Y + (hit.Y - toe.Y) * up, toe.Z + (hit.Z - toe.Z) * up);
            }
            Rgb sock = skin.Points != skin.Fur ? points : skin.Striped ? light : coat;
            Cone(top, r * legR, end, footR, 6, coat, Plain); // melts into the body

            Cone(end, footR, toe, footR - .2f, 1, sock, Plain);
            // the pads belong to whichever paw is really up: the far one stands in when the cat faces left
            Pads(top, new V((end.X + toe.X) / 2, (end.Y + toe.Y) / 2, (end.Z + toe.Z) / 2), up > .001f ? up : front && cat.PawUp > .01f || !front && cat.HindUp > .01f ? 0 : cat.Sole(foot));
        }

        /// One big pad and three toe beans at the end of a leg, turned a little towards the viewer.
        void Pads(V from, V paw, float show)
        {
            if (show < .05f) return;
            V a = Unit(paw.X - from.X, paw.Y - from.Y, paw.Z - from.Z), n = Unit(a.X, a.Y, a.Z + 1.5f);
            float d = a.X * n.X + a.Y * n.Y + a.Z * n.Z;
            V t = Unit(a.X - n.X * d, a.Y - n.Y * d, a.Z - n.Z * d), s = new V(n.Y * t.Z - n.Z * t.Y, n.Z * t.X - n.X * t.Z, n.X * t.Y - n.Y * t.X);
            float r = footR * scale;
            V big = new V(paw.X + (n.X - t.X * .3f) * r * .72f, paw.Y + (n.Y - t.Y * .3f) * r * .72f, paw.Z + (n.Z - t.Z * .3f) * r * .72f);
            Cone(big, footR * .5f * show, big, footR * .5f * show, .3f, pink, Plain);
            for (int k = -1; k <= 1; k++)
            {
                float up = .72f - .12f * k * k, side = k * .62f;
                V b = new V(paw.X + (n.X * .62f + t.X * up + s.X * side) * r * .92f, paw.Y + (n.Y * .62f + t.Y * up + s.Y * side) * r * .92f, paw.Z + (n.Z * .62f + t.Z * up + s.Z * side) * r * .92f);
                Cone(b, footR * .31f * show, b, footR * .31f * show, .2f, pink, Plain);
            }
        }
        static V Unit(float x, float y, float z) { float l = 1 / ((float)Math.Sqrt(x * x + y * y + z * z) + 1e-5f); return new V(x * l, y * l, z * l); }

        const int Links = 24;
        readonly V[] spine = new V[Links + 1];
        readonly float[] thick = new float[Links + 1];

        /// Rasterises the torso: a ball swept along the spine, in one piece so that no joints show. Must be the first shape.
        void Trunk()
        {
            float rim = Rim * scale + 1.5f, l = w, t = h, r = 0, b = 0;
            for (int i = 0; i <= Links; i++)
            {
                float big = thick[i] + rim;
                l = Math.Min(l, spine[i].X - big); r = Math.Max(r, spine[i].X + big); t = Math.Min(t, spine[i].Y - big); b = Math.Max(b, spine[i].Y + big);
            }
            int left = Math.Max(0, (int)l), right = Math.Min(w, (int)r + 1), top = Math.Max(0, (int)t), bottom = Math.Min(h, (int)b + 1);
            if (left >= right || top >= bottom) return;
            x0 = Math.Min(x0, left); y0 = Math.Min(y0, top); x1 = Math.Max(x1, right); y1 = Math.Max(y1, bottom);
            {
                V p = spine[0], q = spine[Links];
                axisX = q.X - p.X; axisY = q.Y - p.Y; half = (float)Math.Sqrt(axisX * axisX + axisY * axisY) + .01f; axisX /= half; axisY /= half; half /= 2;
                midX = (p.X + q.X) / 2; midY = (p.Y + q.Y) / 2; fat = 0;
                for (int i = 0; i <= Links; i++)
                {
                    float ex = spine[i].X - midX, ey = spine[i].Y - midY, u = Math.Max(0, Math.Abs(ex * axisX + ey * axisY) - half), v = ey * axisX - ex * axisY;
                    fat = Math.Max(fat, thick[i] + (float)Math.Sqrt(u * u + v * v));
                }
            }
            for (int y = top; y < bottom; y++)
                for (int x = left, i = y * w + left; x < right; x++, i++)
                {
                    float fx = x + .5f, fy = y + .5f, dx, dy, rad;
                    // outline: how far inside the silhouette
                    float edge = -1e9f; int at = 0;
                    if (Far(fx, fy, rim)) continue;
                    for (int k = 0; k <= Links; k += 4) { float e = Inside(k, fx, fy); if (e > edge) { edge = e; at = k; } }
                    if (edge < -rim - 3) continue;
                    float u = Peak(at, fx, fy, false, ref edge);
                    if (edge > sd[i]) sd[i] = edge;
                    if (edge < -.8f) continue;
                    float depth = Fringe, nzz = 0;
                    if (edge > 0)
                    {
                        // surface: the frontmost ball at this pixel
                        float best = -1e9f; int near = 0;
                        for (int k = 0; k <= Links; k += 4) { float e = Front(k, fx, fy); if (e > best) { best = e; near = k; } }
                        if (best > -1e8f) u = Peak(near, fx, fy, true, ref best);
                    }
                    int j = Math.Min(Links - 1, (int)u); float m = u - j;
                    V p = spine[j], q = spine[j + 1];
                    dx = fx - p.X - (q.X - p.X) * m; dy = fy - p.Y - (q.Y - p.Y) * m; rad = thick[j] + (thick[j + 1] - thick[j]) * m;
                    if (edge > 0) { nzz = (float)Math.Sqrt(Math.Max(0, rad * rad - dx * dx - dy * dy)); depth = p.Z + (q.Z - p.Z) * m + nzz; }
                    z[i] = depth; id[i] = BodyId;
                    nx[i] = dx / rad; ny[i] = dy / rad; nz[i] = nzz / rad;
                    cr[i] = fur.R; cg[i] = fur.G; cb[i] = fur.B;
                }
        }
        /// Cheap test: outside the capsule round the straight line from hips to chest, however much the spine bends.
        bool Far(float x, float y, float rim)
        {
            float dx = x - midX, dy = y - midY, u = dx * axisX + dy * axisY, v = dy * axisX - dx * axisY;
            u = Math.Abs(u) - half; if (u < 0) u = 0;
            float reach = fat + rim;
            return u * u + v * v > reach * reach;
        }
        float midX, midY, axisX, axisY, half, fat;
        float Inside(int k, float x, float y) { float dx = x - spine[k].X, dy = y - spine[k].Y; return thick[k] - (float)Math.Sqrt(dx * dx + dy * dy); }
        /// Depth of ball k here; falls away steeply outside it, so the search still knows which way to go.
        float Front(int k, float x, float y)
        {
            float dx = x - spine[k].X, dy = y - spine[k].Y, d = thick[k] * thick[k] - dx * dx - dy * dy;
            return d >= 0 ? spine[k].Z + (float)Math.Sqrt(d) : -1e9f;
        }
        /// Finds the best place between the balls: walks to the best one, then a parabola through its neighbours.
        float Peak(int k, float x, float y, bool front, ref float best)
        {
            // uphill from the coarse guess; a and c end up as the two neighbours of the best ball
            float a = k > 0 ? front ? Front(k - 1, x, y) : Inside(k - 1, x, y) : -1e9f, c = k < Links ? front ? Front(k + 1, x, y) : Inside(k + 1, x, y) : -1e9f;
            while (c > best) { a = best; best = c; k++; c = k < Links ? front ? Front(k + 1, x, y) : Inside(k + 1, x, y) : -1e9f; }
            while (a > best) { c = best; best = a; k--; a = k > 0 ? front ? Front(k - 1, x, y) : Inside(k - 1, x, y) : -1e9f; }
            float bow = a - 2 * best + c;
            if (a < -1e8f || c < -1e8f || bow > -1e-5f) return k;
            float off = .5f * (a - c) / bow;
            if (off > .5f) off = .5f; else if (off < -.5f) off = -.5f;
            best -= .25f * (a - c) * off;
            return k + off;
        }

        /// Rasterises one tapered capsule. Radii and blend are in cat units.
        void Cone(V a, float ra, V b, float rb, float blend, Rgb c, byte part)
        {
            ra *= scale; rb *= scale;
            float k = blend * scale, rim = Rim * scale + 1.5f, big = Math.Max(ra, rb) + rim;
            int left = Math.Max(0, (int)(Math.Min(a.X, b.X) - big)), right = Math.Min(w, (int)(Math.Max(a.X, b.X) + big) + 1);
            int top = Math.Max(0, (int)(Math.Min(a.Y, b.Y) - big)), bottom = Math.Min(h, (int)(Math.Max(a.Y, b.Y) + big) + 1);
            if (left >= right || top >= bottom) return;
            x0 = Math.Min(x0, left); y0 = Math.Min(y0, top); x1 = Math.Max(x1, right); y1 = Math.Max(y1, bottom);

            float dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z, len = (float)Math.Sqrt(dx * dx + dy * dy), ux = 1, uy = 0;
            if (len > .01f) { ux = dx / len; uy = dy / len; } else len = .01f;
            float slope = dz / len, lean = slope / (float)Math.Sqrt(1 + slope * slope), inv = 1 / len, dr = rb - ra;

            fixed (float* Z = z, S = sd, NX = nx, NY = ny, NZ = nz, R = cr, G = cg, B = cb)
            fixed (byte* I = id)
                for (int y = top; y < bottom; y++)
                {
                    float wy = y + .5f - a.Y;
                    int i = y * w + left;
                    for (int x = left; x < right; x++, i++)
                    {
                        float wx = x + .5f - a.X, along = wx * ux + wy * uy, perp = wy * ux - wx * uy;
                        float t = along * inv; if (t < 0) t = 0; else if (t > 1) t = 1;
                        float r = ra + dr * t, e = along - t * len, d2 = e * e + perp * perp, reach = r + rim;
                        if (d2 > reach * reach) continue;
                        float edge = r - (float)Math.Sqrt(d2);
                        if (edge > S[i]) S[i] = edge;
                        if (edge < -.8f) continue;

                        float depth, qx, qy, qz;
                        if (edge <= 0)
                        {
                            if (Z[i] > None) continue; // just outside the edge: only gives a colour to half-covered pixels
                            depth = Fringe; qz = 0;
                        }
                        else
                        {
                            // the frontmost point of a tilted capsule is not straight above the nearest axis point
                            t = (along + (float)Math.Sqrt(Math.Max(0, r * r - perp * perp)) * lean) * inv; if (t < 0) t = 0; else if (t > 1) t = 1;
                            r = ra + dr * t; e = along - t * len;
                            qz = (float)Math.Sqrt(Math.Max(0, r * r - e * e - perp * perp));
                            depth = a.Z + dz * t + qz;
                        }
                        float ir = 1 / r;
                        qx = (e * ux - perp * uy) * ir; qy = (e * uy + perp * ux) * ir; qz *= ir;

                        float m;
                        if (Z[i] <= Fringe) { m = 1; Z[i] = depth; }
                        else
                        {
                            m = .5f + .5f * (depth - Z[i]) / k;
                            if (m <= 0) continue;
                            if (m >= 1) { m = 1; Z[i] = depth; } else Z[i] += (depth - Z[i]) * m + k * m * (1 - m);
                        }
                        NX[i] += (qx - NX[i]) * m; NY[i] += (qy - NY[i]) * m; NZ[i] += (qz - NZ[i]) * m;
                        R[i] += (c.R - R[i]) * m; G[i] += (c.G - G[i]) * m; B[i] += (c.B - B[i]) * m;
                        if (m > .5f) I[i] = part;
                    }
                }
        }

        static float Sat(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static void Mix(ref Rgb a, Rgb b, float t) { a.R += (b.R - a.R) * t; a.G += (b.G - a.G) * t; a.B += (b.B - a.B) * t; }

        void Shade(Cat cat, float[] p, uint* target, float face)
        {
            for (int i = 0; i < w * h; i++) target[i] = 0;

            // soft contact shadow
            V mid = view.Mul((p[P.HipX] + p[P.ChX]) / 2 * Side, 0, 0);
            float sx = ox + mid.X * scale, sy = oy + (mid.Y - .5f) * scale, rx = 23 * scale, ry = 7.5f * scale, strength = .34f * cat.Ground;
            for (int y = Math.Max(0, (int)(sy - ry)); y < Math.Min(h, sy + ry); y++)
                for (int x = Math.Max(0, (int)(sx - rx)); x < Math.Min(w, sx + rx); x++)
                {
                    float qx = (x + .5f - sx) / rx, qy = (y + .5f - sy) / ry, q = 1 - qx * qx - qy * qy;
                    if (q > 0) target[y * w + x] = (uint)(q * strength * 255) << 24;
                }

            mouth = cat.Mouth; swirl = cat.Time * 1.5f % 1;
            float rim = Rim * scale, soft = 1 / scale;
            float gazeS = -cat.LookX * face * 1.3f * (1 - cat.Stare), gazeY = cat.LookY * 1.2f * (1 - cat.Stare), open = p[P.Eye];
            bool dizzy = cat.Mood == Mood.Dizzy;
            float px = p[P.PivX] * Side, py = p[P.PivY];

            for (int y = y0; y < y1; y++)
                for (int x = x0, i = y * w + x0; x < x1; x++, i++)
                {
                    float edge = sd[i];
                    float outline = Sat(edge + rim + .5f);
                    if (outline <= 0) continue;
                    float cover = z[i] > None ? Sat(edge + .5f) : 0;
                    Rgb c = new Rgb { R = 1, G = 1, B = 1 };
                    if (cover > 0)
                    {
                        Rgb k = new Rgb { R = cr[i], G = cg[i], B = cb[i] };
                        float glow = 0; // 1 = eye: brighter and less shaded than fur
                        if (z[i] > Fringe)
                        {
                            if (id[i] == HeadId)
                            {
                                V q = head.Inv((x + .5f - headAt.X) * soft, (y + .5f - headAt.Y) * soft, (z[i] - headAt.Z) * soft);
                                if (q.X > 0) Face(ref k, ref glow, q, gazeS, gazeY, open, dizzy, soft);
                            }
                            else if (id[i] == BodyId && (skin.Striped || skin.Patched))
                            {
                                V q = body.Inv((x + .5f - ox) * soft - pivot.X, (y + .5f - oy) * soft - pivot.Y, z[i] * soft - pivot.Z);
                                Coat(ref k, q.X + px, q.Y + py, q.Z, p);
                            }
                        }
                        float ax = nx[i], ay = ny[i], az = nz[i], il = 1 / ((float)Math.Sqrt(ax * ax + ay * ay + az * az) + 1e-4f);
                        ax *= il; ay *= il; az *= il;
                        float sun = ax * -.42f + ay * -.70f + az * .58f;                 // key light: above left, in front
                        float lit = .56f + .56f * Sat(sun * .75f + .25f);                // wrapped, so shadows stay soft
                        float spec = ax * -.26f + ay * -.44f + az * .86f;                // half vector
                        spec = Sat(spec); spec *= spec; spec *= spec; spec *= spec; spec *= spec;
                        float back = 1 - Sat(az); back = back * back * (.55f - .45f * ay); // sky light on the rim
                        float sheen = black ? .13f : .07f, sky = black ? .20f : .10f;
                        lit += (1.02f - lit) * glow * .75f; float fade = 1 - glow;
                        k.R = k.R * lit + (spec * sheen + back * sky * .80f) * fade;
                        k.G = k.G * lit + (spec * sheen + back * sky * .88f) * fade;
                        k.B = k.B * lit + (spec * sheen + back * sky * 1.1f) * fade;
                        Mix(ref c, k, cover);
                    }
                    float under = (target[i] >> 24) / 255f, alpha = outline + under * (1 - outline);
                    float s = outline * 255;
                    target[i] = ((uint)(alpha * 255 + .5f) << 24) | ((uint)(Sat(c.R) * s + .5f) << 16) | ((uint)(Sat(c.G) * s + .5f) << 8) | (uint)(Sat(c.B) * s + .5f);
                }
        }

        /// Distance-based coverage of an ellipse on the face, smoothed over about one pixel.
        static float Oval(float dx, float dy, float rx, float ry, float soft)
        {
            float q = (float)Math.Sqrt(dx * dx / (rx * rx) + dy * dy / (ry * ry));
            return Sat((1 - q) * Math.Min(rx, ry) / soft + .5f);
        }

        /// Paints the face straight onto the head surface. q is in head coordinates.
        float mouth, swirl;
        void Face(ref Rgb c, ref float glow, V q, float gazeS, float gazeY, float open, bool dizzy, float soft)
        {
            float s = Math.Abs(q.Z) - eyeS, y = q.Y - eyeY, sign = q.Z < 0 ? -1 : 1;
            Rgb lid = black ? eye : line;
            if (skin.Striped && q.Y < -5)
                Mix(ref c, stripe, Math.Max(Oval(q.Z, q.Y + headR * .72f, 1.1f, 3.4f, soft), Oval(Math.Abs(q.Z) - 4.6f, q.Y + headR * .72f, 1, 2.6f, soft)));
            if (skin.Points != skin.Fur) Mix(ref c, light, Oval(q.Z, q.Y - eyeY - 2.3f, headR * .72f, headR * .64f, soft * 4));

            if (dizzy)
            {
                // a turning spiral; s is mirrored, so the two eyes turn against each other
                float R = eyeRx + .7f, r = (float)Math.Sqrt(s * s + y * y);
                if (r < R + 1.6f)
                {
                    const float gap = 2.5f;
                    float disc = Sat((R - r) / soft + .5f), arm = r / gap - (float)(Math.Atan2(y, s) / (2 * Math.PI)) + swirl;
                    arm = Math.Abs(arm - (float)Math.Floor(arm) - .5f) * gap; // distance to the nearest arm
                    Mix(ref c, dark, Sat((R + .8f - r) / soft + .5f));
                    Mix(ref c, eye, disc);
                    Mix(ref c, dark, disc * Sat((.55f - arm) / soft + .5f));
                    glow = disc;
                }
            }
            else if (Math.Abs(s) < eyeRx + 1.4f)
            {
                // Closing, the eye keeps its round top and a cheek rises over it, down to a happy arc. Squashing it flat looks human.
                float o = Math.Min(1, open), ry = eyeRy * (.8f + .2f * o), sg = s * sign; // sg: signed so gaze and highlight shift both eyes the same way
                y -= 2.2f * (1 - o);
                float cheek = o > .98f ? 1 : Sat((ry - 1.8f - (2 * ry + 1) * o - s * s * 1.1f / eyeRx + y) / -soft + .5f), bend = -y - ry + 1 + s * s * .62f / eyeRx;
                float shut = Math.Abs(s) < eyeRx * .88f ? Sat((.8f - Math.Abs(bend)) / soft + .5f) * Sat((.2f - o) / .04f) : 0;
                cheek *= Sat((o - .16f) / .04f);
                float rim = Oval(s, y, eyeRx + .8f, ry + .8f, soft) * cheek, iris = Oval(s, y, eyeRx, ry, soft) * cheek;
                gazeY -= 1.6f * (1 - o); // the pupil goes up with the cheek instead of being cut in half
                Mix(ref c, dark, rim); Mix(ref c, eye, iris);
                Mix(ref c, new Rgb { R = 1, G = .93f, B = .62f }, iris * Sat(y / 9 + .1f) * .8f);  // lighter towards the bottom, like glass
                Mix(ref c, dark, iris * Oval(sg - gazeS, y - gazeY, pupilRx, Math.Min(pupilRy, ry * .82f), soft));
                Mix(ref c, new Rgb { R = 1, G = 1, B = 1 }, iris * Oval(sg - gazeS - 1.15f * shine, y - gazeY + 1.6f * shine, shine, shine, soft));
                Mix(ref c, lid, shut); glow = Math.Max(iris, shut);
            }
            if (mouth > .03f)
            {
                float my = q.Y - eyeY - 7.4f, mx = 2.2f + 1.3f * mouth, mh = 4.4f * mouth, hole = Oval(q.Z, my, mx, mh, soft);
                Mix(ref c, new Rgb(Color.FromArgb(112, 36, 50)), hole);
                Mix(ref c, pink, hole * Oval(q.Z, my - mh * .62f, mx * .8f, mh * .6f, soft));
                glow = Math.Max(glow, hole * .7f);
            }
            if (black) return;
            if (chibi) Mix(ref c, pink, Oval(Math.Abs(q.Z) - eyeS - 3, y - 7, 3.2f, 1.9f, soft * 5) * .6f); // blush
            Mix(ref c, pink, Oval(q.Z, q.Y - eyeY - 3.3f, 1.8f, 1.2f, soft));
            if (mouth <= .03f && q.Y > eyeY + 4.3f && Math.Abs(q.Z) < 3.6f)
            {
                float m = Math.Abs(q.Z) - 1.8f, d = Math.Abs(q.Y - eyeY - 6.9f + m * m * .45f);
                Mix(ref c, line, Sat((.45f - d) / soft + .5f) * .85f);
            }
        }

        /// Stripes and patches on the torso, in body coordinates.
        void Coat(ref Rgb c, float f, float y, float s, float[] p)
        {
            float hx = p[P.HipX] * Side, cx = p[P.ChX] * Side, dx = cx - hx, dy = p[P.ChY] - p[P.HipY], l = (float)Math.Sqrt(dx * dx + dy * dy) + .01f;
            dx /= l; dy /= l;
            float along = (f - hx) * dx + (y - p[P.HipY]) * dy, over = (f - hx) * dy - (y - p[P.HipY]) * dx, u = Sat(along / l); // over > 0 is the back
            over -= 2 * u * (1 - u) * arch;
            if (skin.Striped) Mix(ref c, stripe, Sat(((float)Math.Cos(along * .85) - .45f) * 3) * Sat((over - 1.5f) * .5f));
            else
            {
                float a = along - 1, b = over - 5, e = Math.Abs(s) - 6;
                Mix(ref c, stripe, Sat((6.5f - (float)Math.Sqrt(a * a + b * b + e * e)) * .9f));
                a = along - l + 1; b = over - 6; e = s - 4;
                Mix(ref c, patch, Sat((5 - (float)Math.Sqrt(a * a + b * b + e * e)) * .9f));
            }
        }
    }
}
