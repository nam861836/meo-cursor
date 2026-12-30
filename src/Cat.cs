using System;

namespace MeoCursor
{
    enum Mood { Sit, Move, Sleep, Swat, Roll, Hold, Dizzy, Rise, Drop }

    /// What the Windows pointer is saying right now; the cat acts it out when it is not busy moving or tapping.
    enum Cue { None, Link, Text, Wait, Busy, Wide, Tall, No }

    /// Little things a cat does by itself between the last mouse movement and falling asleep. The last two only come right before sleep.
    enum Act { None, Lick, Scratch, Stretch, Look, Tail, Knead, Yarn, Rub, Yawn, Drowse }

    /// Indices into the pose vector. Units: 1 = 1px at size 1.0; ground is y=0, up is negative, the cat faces +x.
    static class P
    {
        public const int HipX = 0, HipY = 1, HipR = 2, ChX = 3, ChY = 4, ChR = 5, HdX = 6, HdY = 7, HdA = 8,
            F1X = 9, F1Y = 10, F2X = 11, F2Y = 12, B1X = 13, B1Y = 14, B2X = 15, B2Y = 16,
            TailA = 17, TailC = 18, Eye = 19, Ear = 20, Rot = 21, PivX = 22, PivY = 23, Count = 24;
    }

    /// The simulation only: no drawing and no Win32, so it can be run offline.
    /// Every mood is a target pose that the current pose eases towards, so any mood can be interrupted smoothly.
    sealed class Cat
    {
        //                                   Hip          Chest        Head          F1        F2        B1        B2        Tail     Eye Ear  Rot  Pivot
        static readonly float[] Sit   = { -7,-13,13,   3,-25,10,   6,-41,0,    10,-3,    5,-3,    2,-3,   -3,-3,   172, 9,   1, 0,    0,  0,-14 };
        static readonly float[] Walk  = { -14,-19,10.5f, 8,-20,10, 17,-32,0,   11,-3,    7,-3,  -13,-3,  -17,-3,   232, 9,   1, 0,    0,  0,-14 };
        static readonly float[] Run   = { -18,-18,10,  12,-18,9.5f, 25,-27,4,  15,-3,   11,-3,  -17,-3,  -21,-3,   195, 4,   1, .8f,  0,  0,-14 };
        static readonly float[] Sleep = { -8,-12,12,   6,-10,10.5f, 13,-14,10, 12,-3,    8,-3,   -2,-3,   -7,-3,   38,-8,    0, .35f, 0,  0,-14 };
        static readonly float[] Ball  = { -4,-15,14,   4,-15,14,   6,-17,20,   10,-6,    6,-4,   -1,-3,   -5,-4,   105,-22,  0, .7f,  0,  0,-15 };
        static readonly float[] Swat  = { -7,-13,12.5f, 5,-27,10,  7,-43,-5,   10,-4,    5,-4,    3,-3,   -3,-3,   195, 11,  1, 0,    0,  0,-14 };
        static readonly float[] Pounce= { -8,-14,12.5f, 3,-30,10,  4,-46,-8,   11,-14,   7,-14,   2,-3,   -4,-3,   185, 10,  1, 0,    0,  0,-14 };
        static readonly float[] Hold  = { 0,-22,11,    0,-34,9.5f, 1,-47,-6,   6,-67,   -6,-67,   5,-5,   -4,-4,    95, 5,   1, .3f,  0,  0,-68 };
        static readonly float[] Dizzy = { -12,-14,11,  8,-13,10.5f, 21,-14,-8, 13,4,     5,5,   -10,4,   -17,3,    195,-7,   1, .5f, 180, 0,-14 };

        static readonly float[] Low   = { -9,-12,12,    5,-11,10,  12,-20,0,    13,-3,    9,-3,   -3,-3,   -8,-3,   190, 10,  1, 0,    0,  0,-14 };
        static readonly float[] Stretch={ -14,-20,11.5f,7,-10,9.5f, 16,-17,-8,  23,-3,   19,-3,  -12,-3,  -16,-3,   238, 9, .45f,.3f, 0,  0,-14 };
        static readonly float[] Tall  = { -4,-14,12,    1,-31,9.5f, 3,-48,-8,   8,-25,    4,-25,   3,-3,   -4,-3,   172, 9,   1, 0,    0,  0,-14 };

        static readonly float[] Drop  = { -9,-18,11,    6,-25,10,  14,-37,6,    14,-5,   10,-4,   -9,-4,  -14,-5,   215, 10,  1, .5f,  0,  0,-14 };

        static readonly float[] Lean  = { -9,-16,12,    9,-19,10,  17,-23,0,    13,-3,    9,-3,   -5,-3,  -11,-3,   236, 5,   1, .15f, 0,  0,-14 };

        public Cue Cue;

        // --- autoscroll: a ball that waits at the middle and rolls the way the page goes ---
        static readonly float[] Curl  = { -4,-14,13.5f, 4,-15,13.5f, 9,-21,6,   11,-4,    7,-3,   -1,-3,   -5,-3,   60,-16,   1, .2f,  0,  0,-15 };
        public bool Pan;
        public float PanDead = 15; // pixels round the click point where nothing scrolls
        /// Which way and how fast the page is moving: -1 up, 0 still, 1 down.
        public float PanV;
        float panY, panTo;
        bool wasPan;

        // --- idle tricks ---
        static readonly float[] ActTime = { 0, 3.3f, 2, 2.2f, 3.4f, 3.4f, 2.7f, 4.6f, 3.75f, 4, 5.2f },
            WindDown = { 0, 1.1f, 1.2f, 1.5f, .9f, 1.3f, 1.1f, 1.3f, 1.5f, 0, 0 }; // after the trick itself: how it gets back to just sitting
        readonly Act[] bag = { Act.Lick, Act.Scratch, Act.Stretch, Act.Look, Act.Tail, Act.Knead, Act.Yarn, Act.Rub };
        int drawn = 8;
        Act act, bedtime;
        float actT, pace = 1, nextAct = 9, headYaw, lids, dip;
        const float Bedtime = 6; // seconds before sleep that are kept for the yawn or the nodding off
        /// How wide the mouth is open; only ever while yawning.
        public float Mouth;
        float NextGap() { return 8 + 2 * (float)rnd.NextDouble(); }
        /// PawUp, HindUp: how far the near front / hind paw is brought to the face; the spots are on a unit disc, u towards the near ear, v down.
        public float PawUp, PawU, PawV = .7f, HindUp, HindU = .8f, HindV, Tongue, HeadTilt;
        /// 1 = face and eyes straight at the person in front of the screen instead of the pointer.
        public float Stare;
        public float HeadYaw { get { return headYaw + shakeYaw + 16 * rubSide; } }
        public static float Length(Act a) { return ActTime[(int)a] + WindDown[(int)a]; }
        /// Seconds since the trick itself was over; negative while it is still at it.
        float After { get { return act == Act.None || act >= Act.Yawn ? -1 : actT - ActTime[(int)act]; } }
        bool Chasing { get { return act == Act.Tail && After < 0; } }
        static float Bump(float a, float b, float t) { t = Clamp((t - a) / (b - a), 0, 1); return .5f - .5f * (float)Math.Cos(t * 2 * Math.PI); } // 0, up to 1, back to 0
        static float Shut(float at, float t) { return Smooth(at, at + .07f, t) * (1 - Smooth(at + .14f, at + .21f, t)); } // one blink
        public void Play(Act a, float speed = 1) { act = a; actT = 0; pace = speed; }
        /// A trick is never played at quite the same speed: from lazy to brisk, slower and faster equally likely.
        float Pace(float slowest, float fastest) { return slowest * (float)Math.Pow(fastest / slowest, rnd.NextDouble()); }
        float bedPace;

        // --- chasing the tail: three laps round the pointer ---
        /// How far round the pointer the cat is (degrees; 0 = its usual place, 90 = in front of it) and how much it is on that track at all.
        float orbit;
        public float OrbitW;
        /// +1 at the front of the track, -1 at the back: the head turns that way, so the face can be seen on both sides.
        public float Front { get { return Sin(orbit * Math.PI / 180); } }
        /// Extra turn of the body, so that it always points along the track.
        public float Heading { get { return Spin + Facing * (60 * OrbitW - orbit); } }
        /// The same for the flat cat: 1 = facing its usual way, -1 = the other way.
        public float Across { get { return (float)Math.Cos(Spin * Math.PI / 180) * (1 - OrbitW) + Sin(orbit * Math.PI / 180) * OrbitW; } }
        void Orbit(float dt)
        {
            bool on = Chasing;
            if (on)
            {
                // speeds up, runs evenly, and slows down exactly at its usual place
                const float ramp = .5f;
                float all = ActTime[(int)Act.Tail], t = Clamp(actT, 0, all), left = all - t, v = 1 / (all - ramp);
                orbit = 1080 * (t < ramp ? t * t / (2 * ramp) * v : left < ramp ? 1 - left * left / (2 * ramp) * v : (t - ramp / 2) * v) % 360;
            }
            else { orbit += ((orbit > 180 ? 360 : 0) - orbit) * Ease(11, dt); if (orbit > 359.9f) orbit = 0; } // interrupted: the short way back
            OrbitW += ((on ? 1 : 0) - OrbitW) * Ease(on ? 7 * pace : act == Act.Tail ? 5 : 10, dt);
        }

        // --- rubbing its cheeks on the pointer ---
        /// How much it is at it; rubSide: which cheek, from -1 to 1.
        public float RubW;
        float rubSide, begging; // begging: seconds left in which it asks for more after having been petted
        const float RubStart = .55f, RubEnd = 3.75f, RubTime = (RubEnd - RubStart) / 4; // four strokes, changing cheeks
        void Rub(float dt)
        {
            bool on = act == Act.Rub && actT > RubStart - .25f && actT < RubEnd;
            RubW += ((on ? 1 : 0) - RubW) * Ease((on ? 8 : 5) * pace, dt);
            float to = on ? ((int)Math.Max(0, (actT - RubStart) / RubTime) & 1) == 0 ? 1 : -1 : 0;
            rubSide += (to - rubSide) * Ease(9 * pace, dt);
        }
        void ComposeRub()
        {
            if (RubW < .01f) return;
            // each stroke starts low with the forehead, pushes forward and up along the cheek, and comes back a little further away
            double a = (actT - RubStart) / RubTime * 2 * Math.PI;
            float up = -(float)Math.Cos(a), push = Sin(a);
            Out[P.HdX] += (push * 3 + 1) * RubW; Out[P.HdY] += (2 - up * 5) * RubW; Out[P.HdA] += (-1 - up * 11) * RubW;
            Out[P.ChX] += push * 1.8f * RubW; Out[P.ChY] -= up * 1.6f * RubW; Out[P.HipX] += push * RubW;
            Out[P.TailA] += (Sin(Time * 26) * 1.5f + push * 5) * RubW; Out[P.Eye] *= 1 - Smooth(.1f, .4f, RubW); Out[P.Ear] += Math.Max(0, push) * .3f * RubW;
        }

        // --- playing with a ball of yarn ---
        /// Where the ball is, from the ground point of the cat (size 1, x already turned to the side the cat faces), how far it has rolled, and how visible it is.
        public float YarnX, YarnY, YarnRoll, YarnW;
        const float YarnR = 7, YarnNear = 33;
        static readonly float[] YarnTap = { 1, 2.05f, 3.1f, 3.95f };
        bool Reached(float t, float dt) { return actT >= t && actT - dt * pace < t; }
        void Yarn(float dt)
        {
            YarnW += ((act == Act.Yarn && actT < 4.6f ? 1 : 0) - YarnW) * Ease(14, dt);
            if (act != Act.Yarn) return;
            const float lag = Strike; // from the start of a tap to the paw touching the ball
            float x = YarnNear, y = 0, a = actT - YarnTap[0] - lag, b = actT - YarnTap[1] - lag, d = actT - YarnTap[3] - lag;
            if (actT < .8f) x += 38 * (1 - actT / .8f) * (1 - actT / .8f);                       // rolls in
            else if (a > 0 && a < .85f) x += 21 * Sin(a / .85f * Math.PI);                       // pushed away, rolls back
            else if (b > 0 && b < .85f) { float u = b / .85f; x += 9 * Sin(u * Math.PI); y = u < .62f ? 27 * Sin(u / .62f * Math.PI) : 7 * Sin((u - .62f) / .38f * Math.PI); } // tossed up, one small bounce
            else if (d > 0) x += 62 * d;                                                         // and off it goes
            else if (actT > YarnTap[2] + lag && d < 0) x += Sin(actT * 22) * .8f;                // held between both paws
            YarnRoll += (x * dir - YarnX) / YarnR;
            YarnX = x * dir; YarnY = -YarnR - y;
            for (int i = 0; i < 4; i++)
                if (Reached(YarnTap[i], dt))
                {
                    if (i != 1) swat[0] = 0;
                    if (i == 1 || i == 2) swat[1] = 0;
                }
        }
        bool wokenUp;

        // --- the paw coming down on a click ---
        /// The last hit: 0 = just now, 1 = gone; where it was, from the ground point of the cat (size 1); 1 = one paw, 1.35 = both.
        public float Hit = 1, HitPower = 1;
        public float HitX { get { return (hitX - X) / Scale; } }
        public float HitY { get { return (hitY - Y) / Scale; } }
        float hitX, hitY;
        const float Strike = .075f, Recover = .15f; // seconds until the paw is down, and until it is back
        void Impact(float x, float y, bool both)
        {
            float power = both ? 1.35f : 1;
            squashV = Math.Max(squashV, 0) + 12 * power; // the whole cat goes into it
            swayV += 34 * power * (Round ? 1 : Facing);
            if (act == Act.Yarn) return; // on the ball it only shows in the body
            Hit = 0; HitPower = power; hitX = x; hitY = y;
        }

        // --- the spine: the torso is a curve from the hips to the chest, not a straight tube ---
        /// Bend: sideways, chest towards the side the cat is turning to. Arch: the back up (+) or sagging (-). Both in pixels at size 1.
        public float Bend, Arch;
        float bendV, archV;
        void Flex(float dt)
        {
            float turning = Round ? Clamp(trackV * .022f, -8, 8) + rubSide * 4 : 0, gallop = Sin(phase * 2 * Math.PI) * MoveW * runW;
            float to = turning + Sin(phase * 2 * Math.PI) * 1.5f * MoveW * (1 - runW);
            float back = Mood == Mood.Sit || Mood == Mood.Swat ? 4 : Mood == Mood.Sleep || Mood == Mood.Roll ? 3 : Mood == Mood.Move ? 1 : 0;
            if (act == Act.Stretch && Mood == Mood.Sit) back = After < 0 ? -5 : After < .62f ? 13 : 4;
            back += gallop * 8 + Sin(phase * 4 * Math.PI) * 1.2f * MoveW * (1 - runW) - squash * 5;
            for (int i = 0; i < 4; i++)
            {
                float t = dt / 4;
                bendV += ((to - Bend) * 300 - bendV * 17) * t; Bend += bendV * t;
                archV += ((back - Arch) * 420 - archV * 22) * t; Arch += archV * t;
            }
        }
        /// A point of the spine and how thick the torso is there. t: 0 = hips, 1 = chest; p: the pose being drawn.
        public void Spine(float[] p, float t, out float x, out float y, out float r)
        {
            float dx = p[P.ChX] - p[P.HipX], dy = p[P.ChY] - p[P.HipY], l = (float)Math.Sqrt(dx * dx + dy * dy) + .01f, hump = 2 * t * (1 - t) * Arch;
            x = p[P.HipX] + dx * t + dy / l * hump; y = p[P.HipY] + dy * t - dx / l * hump;
            // slim waist; the longer it reaches, the thinner it gets, like dough
            r = (p[P.HipR] + (p[P.ChR] - p[P.HipR]) * t) * (1 - .56f * t * (1 - t) * Clamp((l - 12) / 10, 0, 1.4f)) * Clamp((float)Math.Pow(21 / l, .22), .9f, 1.07f);
        }

        // --- jelly: the body gives a little when the speed changes and wobbles once or twice before it is still ---
        const float Jelly = 1; // 0 = stiff, 1 = light, 2 = pudding
        float sway, swayV, nod, nodV, oldUx, oldUy, oldSpeed; // sway: the body, nod: the head, which trails behind it; pixels at size 1
        bool wasMoving;
        static float Soft(float v, float max) { return max * (float)Math.Tanh(v / max); }
        // --- walking in any direction (3D only; the flat cat just has a left and a right) ---
        /// Turn the whole way round with the mouse: its back when going up, its face when coming down.
        public bool Round;
        float track, trackV, resting; // track: where the cat is heading; 0 = right, 90 = towards the viewer, 180 = left, 270 = away
        bool heading;
        float TrackX { get { return Round ? (float)Math.Cos(track * Math.PI / 180) : Facing; } }
        float TrackY { get { return Round ? Sin(track * Math.PI / 180) : 0; } }
        /// Which way the 3D body points. Sideways it is turned 30 degrees towards the viewer, so the face can be seen.
        public float BodyYaw { get { return Round ? track + 30 * TrackX : 90 - 60 * Facing; } }
        /// How far the head turns on from there to the viewer: not at all when walking straight up or down.
        public float HeadSide { get { return Round ? TrackX * (1 - OrbitW) + Facing * OrbitW : Facing; } }
        // --- coming round after being dizzy: roll over, lie there for a moment, push up on shaky legs, shake it off ---
        const float RiseTime = 2.1f, OnBelly = .85f, ShakeOff = 1.5f;
        float rise = RiseTime, shakeT = 1, shakeYaw; // rise: seconds since it came to; shakeT: 0 = starts shaking its head, 1 = done
        bool Rising { get { return rise < RiseTime; } }
        /// Spirals instead of eyes, and how much of the stars is left; Up: 0 = still on its back, 1 = the right way up.
        public bool Spirals { get { return Mood == Mood.Dizzy || Mood == Mood.Rise && rise < .6f; } }
        public float DizzyW;
        public float Up { get { return Mood == Mood.Dizzy ? 0 : Mood == Mood.Rise ? Smooth(.4f, OnBelly, rise) : 1; } }
        void Rise(float dt, bool hurry, bool away)
        {
            if (Rising)
            {
                float before = rise;
                rise += dt * (hurry ? 1.8f : 1);
                if (before < OnBelly && rise >= OnBelly) squashV += 11;          // flops onto its belly
                if (away && rise > OnBelly + .1f) rise = RiseTime;               // no time to lie around: shakes its head on the way
                if (before < ShakeOff && rise >= ShakeOff) shakeT = 0;
            }
            shakeT = Math.Min(1, shakeT + dt / .6f);
            shakeYaw = shakeT < 1 ? 30 * Sin(shakeT * 4 * 2 * Math.PI) * Sin(shakeT * Math.PI) : 0;
            DizzyW += ((dizzy > 0 || Rising && rise < ShakeOff ? 1 : 0) - DizzyW) * Ease(8, dt);
        }
        void RisePose()
        {
            float tuck = Smooth(.08f, .4f, rise), belly = Smooth(.4f, OnBelly, rise), up = Smooth(1.05f, 1.5f, rise);
            for (int i = 0; i < P.Count; i++)
            {
                float v = Dizzy[i] + (Ball[i] - Dizzy[i]) * tuck;
                v += (Sleep[i] - v) * belly;
                want[i] = v + (Sit[i] - v) * up;
            }
            // the tail comes to lie behind it straight away: from the sleeping pose it would sweep through the ground
            want[P.TailA] = Ball[P.TailA] + (Sit[P.TailA] - Ball[P.TailA]) * belly; want[P.TailC] = Ball[P.TailC] + (Sit[P.TailC] - Ball[P.TailC]) * belly;
            want[P.Rot] = 180 * (1 - Smooth(.35f, OnBelly, rise)) + 18 * Sin(Clamp(rise / .4f, 0, 1) * Math.PI); // swings back a little first
            want[P.Eye] = Smooth(1, 1.1f, rise) * (1 - Smooth(1.2f, 1.26f, rise) * (1 - Smooth(1.32f, 1.38f, rise))); // opens its eyes, blinks
        }
        void ComposeRise()
        {
            if (Mood == Mood.Rise)
            {
                float kick = Smooth(.05f, .15f, rise) * (1 - Smooth(.4f, .55f, rise)) * 4, sway = Smooth(.95f, 1.2f, rise) * (1 - Smooth(1.45f, 1.75f, rise)), a = Sin(rise * 13) * sway;
                Out[P.F1X] += Sin(rise * 26) * kick; Out[P.F2X] -= Sin(rise * 26) * kick; Out[P.B1X] -= Sin(rise * 26) * kick; Out[P.B2X] += Sin(rise * 26) * kick;
                Out[P.ChX] += a * 2.2f; Out[P.HdX] += a * 4.5f; Out[P.HdA] += a * 9 + sway * 5;
            }
            if (shakeT >= 1) return;
            Out[P.HdA] += Math.Abs(shakeYaw) * .2f; Out[P.HdX] += shakeYaw * .07f; Out[P.Ear] += Math.Abs(shakeYaw) * .025f;
            Out[P.Eye] *= 1 - Smooth(0, .12f, shakeT) * (1 - Smooth(.8f, .92f, shakeT));
        }

        // --- on a lead: the pointer pulls the cat along ---
        // Inside the lead the pointer moves freely, so when it crosses over the cat, the cat stays put and turns after it instead of sliding backwards.
        const float Lead = 30, Flat = 17 / 30f; // pixels at size 1; the ground is seen at an angle, so up and down it is shorter
        float leadX = -Lead, leadY, handX, handY, settle, goal; // lead: from the pointer to the cat, on the ground; hand: speed of the pointer
        void Follow(float dx, float dy, bool free, float dt)
        {
            dx /= Scale; dy /= Scale;
            handX += (dx / dt - handX) * Ease(20, dt); handY += (dy / dt - handY) * Ease(20, dt);
            float hand = (float)Math.Sqrt(handX * handX + handY * handY);
            leadX -= dx; leadY = Round ? leadY - dy / Flat : 0;
            float len = (float)Math.Sqrt(leadX * leadX + leadY * leadY);
            if (len > Lead) { leadX *= Lead / len; leadY *= Lead / len; }

            // where the pointer will be in a moment, seen from the cat: that is where it turns, so it is ready when the lead gets tight
            float ahead = Math.Min(.09f, 45 / (hand + 1)), toX = handX * ahead - leadX, toY = Round ? handY * ahead - leadY * Flat : 0;
            if (free && toX * dir < -8) dir = -dir;
            if (!free) heading = false;
            else if (hand > 40) { heading = true; resting = 0; }
            else if ((resting += dt) > .22f) heading = false; // stopped: back to the side view, where it can look at you

            // the pointer rests: make room, so the cat does not sit on what is being pointed at
            settle += (1 - Smooth(5, 25, hand) - settle) * Ease(8, dt);
            float back = Ease(8 * settle, dt);
            leadX += (-Lead * dir - leadX) * back; leadY -= leadY * back;

            if (!Round) return;
            if (toX * toX + toY * toY > 64) goal = (float)(Math.Atan2(toY, toX) * 180 / Math.PI);
            float left = (float)Math.IEEERemainder((heading ? goal : dir > 0 ? 0 : 180) - track, 360);
            if (Math.Abs(left) > 130)
            {
                // about turn: keep turning the way it already does, otherwise past the viewer
                bool more = Math.Abs(trackV) > 90 ? trackV > 0 : TrackX > 0;
                if (more != left > 0) left += more ? 360 : -360;
            }
            Spring(ref track, ref trackV, track + left, heading ? 19 + 13 * Smooth(300, 1200, hand) : 11, dt);
            if (track > 360) track -= 360; else if (track < 0) track += 360;
        }
        void Wobble(float ux, float uy, float speed, bool off, bool pressed, float dt)
        {
            if (!off)
            {
                float change = speed - oldSpeed;
                swayV -= ((ux - oldUx) * (Round ? TrackX : 1) + (uy - oldUy) * TrackY) * .19f * Jelly;
                squashV += (Clamp(uy - oldUy, -60, 60) * .006f + (change < 0 ? -change * .009f : -change * .004f)) * Jelly * (1 - Math.Min(1, Math.Abs(squash) * 1.6f));
                if (pressed) squashV -= 5; // draws itself up first
                bool moving = MoveW > .5f;
                if (wasMoving && !moving) squashV += 2.5f * Jelly; // sits down with a small bounce
                wasMoving = moving;
            }
            oldUx = ux; oldUy = uy; oldSpeed = speed;
            for (int i = 0; i < 4; i++)
            {
                float t = dt / 4;
                swayV += (-sway * 330 - swayV * 12) * t; sway += swayV * t;
                nodV += ((sway - nod) * 210 - nodV * 8.5f) * t; nod += nodV * t;
            }
        }
        void ComposeWobble()
        {
            float f = (Round ? 1 : Facing) * (1 - HoldW), body = Soft(sway, 6) * f, head = Soft(nod, 8) * f;
            Out[P.HipX] += body * .2f; Out[P.ChX] += body * .55f; Out[P.HdX] += head;
            Out[P.HdA] += head * 1.1f; Out[P.HdY] += Math.Abs(head) * .15f;
            Out[P.TailA] += (head - body * .4f) * 2.2f; Out[P.TailC] += (head - body) * .7f;
        }

        // --- winding down: no trick ends in a jump back to sitting ---
        static readonly float[] Arched = { -7,-21,11.5f, 5,-22,10,  14,-25,8,   10,-3,    6,-3,   -5,-3,   -9,-3,   222, 8,   1, .25f, 0,  0,-14 };
        float unroll = 9; // seconds since it came out of a roll
        float[] Ending(float t)
        {
            if (act == Act.Stretch) return t < .62f ? Arched : Sit;  // up from the bow into a round back, then down
            if (act == Act.Knead) return t < .2f ? Low : Sit;
            if (act == Act.Rub) return t < .15f ? Lean : Sit;
            return Sit;
        }
        void EndTricks(float dt)
        {
            float t = After, was = t - dt * pace;
            unroll += dt;
            if (t < 0) return;
            if (act == Act.Scratch && was < .4f && t >= .4f) shakeT = 0;                                      // shakes its fur back in place
            float seat = act == Act.Stretch ? .95f : act == Act.Rub || act == Act.Knead ? .5f : act == Act.Tail ? .3f : 9;
            if (was < seat && t >= seat) squashV += 5;                                                         // sits down, softly
        }
        void ComposeEnding()
        {
            if (unroll < .7f && Mood == Mood.Sit) { Out[P.Eye] *= 1 - Shut(.22f, unroll); Out[P.Ear] += Bump(.1f, .5f, unroll) * .4f; Out[P.HdA] += Bump(.1f, .6f, unroll) * 5; }
            float t = After, w;
            if (t < 0) return;
            switch (act)
            {
                case Act.Lick: // licks its lips, blinks
                    Out[P.HdA] -= Bump(.15f, .8f, t) * 7; Out[P.HdY] -= Bump(.15f, .8f, t) * 1.5f;
                    Out[P.Eye] *= 1 - Shut(.75f, t); break;
                case Act.Stretch: // round back with the eyes still shut, then wriggles into its seat
                    w = Smooth(.05f, .35f, t) * (1 - Smooth(.55f, .85f, t));
                    Out[P.HdA] += w * 6; Out[P.HipX] += Sin(t * 24) * 1.1f * Bump(.8f, 1.4f, t); break;
                case Act.Look: // cocks its head and lets it go
                    Out[P.Ear] += Bump(.1f, .5f, t) * .3f; Out[P.HdY] += Bump(.1f, .7f, t) * 1.5f; Out[P.Eye] *= 1 - Shut(.45f, t); break;
                case Act.Tail: // a little giddy
                    w = 1 - Smooth(.4f, 1.25f, t); w *= Smooth(0, .25f, t);
                    Out[P.HdX] += Sin(t * 10) * 4 * w; Out[P.ChX] += Sin(t * 10) * 1.8f * w; Out[P.HdA] += Sin(t * 10 - .5) * 8 * w;
                    Out[P.Eye] *= (1 - Shut(.35f, t)) * (1 - Shut(.7f, t)); break;
                case Act.Knead: // brings its paws back in, one after the other
                    Out[P.F1Y] -= Bump(.15f, .45f, t) * 5; Out[P.F2Y] -= Bump(.4f, .7f, t) * 5;
                    Out[P.HipX] += Sin(t * 24) * 1.1f * Bump(.5f, 1, t); break;
                case Act.Yarn: // cranes its neck after the ball, then lets it be
                    w = Smooth(0, .25f, t) * (1 - Smooth(.55f, .95f, t));
                    Out[P.HdY] -= w * 4; Out[P.HdX] += w * 4; Out[P.ChY] -= w * 2; Out[P.ChX] += w * 2;
                    Out[P.HdY] += Bump(.7f, 1.3f, t) * 2.5f; Out[P.HdA] += Bump(.7f, 1.3f, t) * 6; Out[P.Eye] *= 1 - Shut(.8f, t); break;
                case Act.Rub: // looks up at you with a slow blink
                    Out[P.HipX] += Sin(t * 24) * 1.1f * Bump(.4f, .85f, t); break;
            }
        }

        void Tricks(float dt, bool free)
        {
            if (!free) { act = Act.None; nextAct = idle + NextGap(); }
            else if (act != Act.None)
            {
                actT += dt * pace;
                if (actT > Length(act) && act < Act.Yawn) act = Act.None; // yawning and nodding off end in sleep, eyes shut
            }
            else if (SleepAfter > 2 * Bedtime && idle > SleepAfter - Bedtime)
            {
                if (bedtime == Act.None) { bedtime = rnd.Next(2) == 0 ? Act.Yawn : Act.Drowse; bedPace = Pace(.88f, 1.3f); } // slower than this would not fit in Bedtime
                if (idle >= SleepAfter - Length(bedtime) / bedPace) { Play(bedtime, bedPace); bedtime = Act.None; }
            }
            else if (begging > 0 && idle > .5f) { begging = 0; Play(Act.Rub, Pace(.85f, 1.15f)); nextAct = idle + NextGap(); } // more, please
            else if (wokenUp && idle > 1.2f) { wokenUp = false; Play(Act.Stretch, Pace(.7f, 1)); nextAct = idle + NextGap(); } // just out of bed
            else if (idle > nextAct)
            {
                // every trick once in random order before any repeats
                if (drawn == bag.Length)
                {
                    drawn = 0;
                    for (int i = bag.Length - 1; i > 0; i--) { int j = rnd.Next(i + 1); Act t = bag[i]; bag[i] = bag[j]; bag[j] = t; }
                }
                float speed = Pace(.7f, 1.4f);
                if (idle + Length(bag[drawn]) / speed < SleepAfter - Bedtime) Play(bag[drawn++], speed);
                nextAct = idle + Math.Max(NextGap(), act == Act.None ? 0 : Length(act) / pace + 1.5f); // from start to start, never without a pause
            }

            bool lick = act == Act.Lick && actT < 3.3f, wash = lick && actT > 1.9f, scratch = act == Act.Scratch && After < 0, over = After >= 0;
            float stroke = Sin(actT * 2 * Math.PI * 2.1), lap = (actT - 1.9f) / .7f;
            PawUp += ((lick ? 1 : 0) - PawUp) * Ease(over ? 5.5f : 11, dt);
            PawU += ((wash ? .55f : .4f) - PawU) * Ease(14, dt);
            PawV += ((wash ? .55f * (float)Math.Cos(lap * 2 * Math.PI) : .72f + .1f * stroke) - PawV) * Ease(18, dt);
            Tongue += ((lick && !wash && actT > .25f ? .55f + .45f * stroke : act == Act.Lick && over ? Bump(.3f, .75f, After) : 0) - Tongue) * Ease(22, dt);
            HindUp += ((scratch ? 1 : 0) - HindUp) * Ease(over ? 6 : 12, dt);
            HindV = .1f + .26f * Sin(actT * 2 * Math.PI * 7);
            HeadTilt += ((scratch ? 17 : wash ? 9 : 13 * PetW * Sin(Time * 5) + 15 * rubSide + (act == Act.Look ? 10 * Bump(.05f, .8f, After) : 0)) - HeadTilt) * Ease(over ? 7 : 10, dt);
            float mouth = 0, lid = idle >= SleepAfter && BusyW < .5f ? lids : 0, nodOff = 0; // asleep: keep the eyes as they were, the pose closes them
            if (act == Act.Yawn)
            {
                mouth = Smooth(.4f, 1.1f, actT) * (1 - Smooth(1.9f, 2.5f, actT));
                lid = Math.Max(Smooth(.2f, .8f, actT) * (1 - Smooth(2.3f, 2.6f, actT)), Smooth(3.1f, 3.5f, actT));
                nodOff = Smooth(3, 4, actT) * .5f;
            }
            else if (act == Act.Drowse)
            {
                // a long blink, the head drops, a small start, then it really goes; the eyes never stay half open, which looks sullen
                float start = Smooth(2.4f, 2.65f, actT);
                lid = Math.Max(Math.Max(Smooth(.1f, .4f, actT) * (1 - Smooth(.75f, 1.05f, actT)), Smooth(1.4f, 1.8f, actT) * (1 - start)), Smooth(3.4f, 3.9f, actT));
                nodOff = Smooth(1.3f, 2.3f, actT) * (1 - start) + Smooth(3.4f, 5, actT);
            }
            else if (act == Act.Look) lid = Smooth(2.1f, 2.35f, actT) * (1 - Smooth(2.5f, 2.8f, actT)); // a slow blink at you
            else if (act == Act.Rub && over) lid = Smooth(.7f, .85f, After) * (1 - Smooth(1, 1.2f, After));
            Stare += ((act == Act.Look && actT > 1.1f && over == false || act == Act.Rub && After > .35f && After < 1.25f ? 1 : 0) - Stare) * Ease(over ? 6 : 9, dt);
            Mouth += (mouth - Mouth) * Ease(20, dt);
            lids += (lid - lids) * Ease(20, dt);
            dip += (nodOff - dip) * Ease(16, dt);
            headYaw += ((act != Act.Look ? 0 : actT < 1.1f ? -34 : 0) - headYaw) * Ease(9, dt);
        }

        /// Small movements on top of the pose.
        void ComposeTricks()
        {
            float nod = Sin(actT * 2 * Math.PI * 2.1);
            Out[P.HdA] += Tongue * 7 + HindUp * 6; Out[P.HdY] += PawUp * 2 + HindUp * 4; Out[P.HdX] += HindUp * 2;
            Out[P.Eye] *= (1 - Smooth(.2f, .5f, PawUp)) * (1 - Smooth(.2f, .5f, HindUp)); // eyes closed: half open looks grumpy
            if (act == Act.Stretch) Out[P.Eye] *= 1 - Smooth(.1f, .3f, actT) * (1 - Smooth(.7f, .85f, After));
            Out[P.ChX] += HindUp * Sin(actT * 2 * Math.PI * 7) * .5f;
            Out[P.Eye] *= 1 - lids;
            Out[P.HdA] += dip * 13 - Mouth * 13; Out[P.HdY] += dip * 5 - Mouth * 2; Out[P.HdX] += dip * 2.5f - Mouth;
            Out[P.ChY] += dip * 1.5f - Mouth; Out[P.Ear] += Mouth * .55f + dip * .25f;
            if (act == Act.Knead)
            {
                float on = Smooth(0, .3f, actT) * (1 - Smooth(2.7f, 3, actT));
                Out[P.F1Y] -= Math.Max(0, nod) * 6 * on; Out[P.F2Y] -= Math.Max(0, -nod) * 6 * on;
                Out[P.F1X] += nod * 2 * on; Out[P.F2X] -= nod * 2 * on;
                Out[P.ChY] += Math.Abs(nod) * 1.5f * on; Out[P.HdY] += Math.Abs(nod) * 2 * on; Out[P.HipX] += nod * .8f * on;
                Out[P.Eye] *= 1 - on;
            }
        }
        public float Spin, BusyW, HeadShake; // Spin: degrees of tail chasing
        float hover, spinV;
        public readonly float[] Pose = (float[])Sit.Clone();
        readonly float[] poseV = new float[P.Count];
        readonly float[] want = new float[P.Count];

        public float Scale = 1, FollowSpeed = 22, SleepAfter = 60;
        public bool AllowHold = true, AsPointer = true; // AsPointer: glued to the pointer; otherwise it runs after it
        public Mood Mood = Mood.Sit;
        public float X, Y, Facing = 1, LookX, LookY, Time, TapW, TapSide, PointerX, PointerY, Tilt, HoldW, TailLag, MoveW, SleepW;
        public bool PawsInFront { get { return Swatting || hover > .3f || HoldW > .3f || PawUp > .3f; } }
        /// Button bits passed to Step: the left button taps the paw on the left of the screen, the right one the other, middle both.
        public const int Left = 1, Right = 2, Middle = 4;
        bool Swatting { get { return swat[0] < 1 || swat[1] < 1; } }
        public bool TailInFront { get { return Mood == Mood.Sleep || Mood == Mood.Roll; } }
        /// Nothing but breathing and tail sway is going on: the caller may lower the frame rate.
        public bool Calm { get { return calm > .6f; } }

        float px, py, vx, vy, faceV, runW, phase, idle, calm, dizzy, shake, shakeTravel, roll, rollV, ballT, swing, swingV,
            tailV, blink = 2, pressX, pressY, lastX, lastY;
        int dir = 1, shakeDir;
        readonly float[] swat = { 1, 1 }; // per paw: 0 = just pressed, .5 = touching the pointer, 1 = done
        int wasDown;
        bool placed, holding, rolling;
        // Letting go of a drag: a small hop from where the cat was hanging to its usual spot, then a soft landing.
        const float DropTime = .32f, HopHeight = 26;
        float drop = 1, dropX, dropY, hop, grab, squash, squashV; // drop: 0 = just let go, 1 = on the ground
        bool Dropping { get { return drop < 1; } }
        /// How grounded the cat is (contact shadow), and the dust of the last landing: 0 = just touched down, 1 = gone.
        public float Ground { get { return (1 - HoldW) * drop * drop; } }
        public float Dust = 1;
        /// How much the cat is enjoying being petted (small strokes to and fro with the mouse).
        public float PetW;
        float pet, petT;
        const float RollSpeed = 640; // degrees per second
        readonly Random rnd = new Random();

        static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        static float Smooth(float a, float b, float v) { v = Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }
        static float Ease(float k, float dt) { return 1 - (float)Math.Exp(-k * dt); }
        static float Sin(double a) { return (float)Math.Sin(a); }

        /// Exact critically damped spring: same motion at 60, 144 or 240 Hz and never unstable.
        static void Spring(ref float x, ref float v, float target, float w, float dt)
        {
            float e = (float)Math.Exp(-w * dt), d = x - target, t = (v + w * d) * dt;
            x = target + (d + t) * e;
            v = (v - w * t) * e;
        }

        public void Step(float dt, float cx, float cy, int down, int clicks, int wheel)
        {
            dt = Clamp(dt, .0005f, .05f);
            Time += dt;
            if (!placed) { placed = true; lastX = cx; lastY = cy; px = cx - 30 * Scale; py = cy + 12 * Scale; }
            float dx = cx - lastX, dy = cy - lastY;
            lastX = cx; lastY = cy;
            bool active = dx != 0 || dy != 0 || clicks != 0 || wheel != 0 || down != 0;
            idle = active ? 0 : idle + dt;
            if (active && Mood == Mood.Sleep)
            {
                wokenUp = true;
                if (clicks == 0 && wheel == 0 && down == 0) { drop = 0; dropX = dropY = 0; hop = 13; } // startled: a little jump
            }

            // --- read gestures ---
            int pressed = down & ~wasDown;
            if ((clicks | pressed) != 0) { pressX = cx; pressY = cy; }
            for (int i = 0; i < 2; i++) // clicks catches presses shorter than a frame; pressed covers windows that hide raw input from us
                if ((clicks & PawBits(i)) != 0 || ((pressed & PawBits(i)) != 0 && swat[i] >= 1)) swat[i] = 0;
            wasDown = down;
            if (AllowHold && (down & (Left | Right)) != 0 && dizzy <= 0 && Math.Abs(cx - pressX) + Math.Abs(cy - pressY) > 14 * Scale) holding = true;
            if ((down & (Left | Right)) == 0 && holding)
            {
                holding = false; swat[0] = swat[1] = 1; vx = vy = 0;
                if (AsPointer) { dropX = X - px; dropY = Y - py; } else { px = X; py = Y; dropX = dropY = 0; }
                drop = 0; hop = HopHeight * grab; grab = 0; Dust = 1;
            }

            if (wheel != 0)
            {
                float push = Math.Min(1000, Math.Max(Math.Abs(rollV), RollSpeed) + Math.Abs(wheel) / 120f * 90);
                rollV = wheel * dir > 0 ? -push : push;
                ballT = .3f; rolling = true;
            }
            if (Pan && !wasPan) { panY = pressY; swat[0] = swat[1] = 1; } // the click turned out to start scrolling: curl up instead of tapping
            if (wasPan && !Pan) { rolling = Math.Abs(rollV) > 200; if (!rolling) unroll = 0; } // finish the turn, or just get up
            wasPan = Pan;
            float off = cy - panY, beyond = Math.Abs(off) - PanDead;
            panTo = Pan && beyond > 0 ? Math.Sign(off) * Math.Min(1, .25f + beyond / (PanDead * 16)) : 0;
            PanV += (panTo - PanV) * Ease(10, dt);
            if (Pan && dizzy <= 0 && !holding) { rolling = true; ballT = 0; }

            ballT -= dt;

            shake = Math.Max(0, shake - 2.5f * dt);
            if (dx != 0)
            {
                int s = Math.Sign(dx);
                if (s != shakeDir) { if (shakeTravel > 60 * Scale) { if (down == 0) shake++; pet = petT = 0; }
                    else if (shakeTravel > 9 * Scale && down == 0 && ++pet >= 4) petT = 1.1f; // small strokes to and fro: being petted
                     shakeDir = s; shakeTravel = 0; }
                shakeTravel += Math.Abs(dx);
            }
            if (shakeTravel > 130 * Scale || clicks != 0 || down != 0 || wheel != 0) pet = petT = 0;
            pet = Clamp(pet - 1.6f * dt, 0, 6);
            petT -= dt;
            if (shake > 4) { dizzy = 2.4f; shake = 0; }
            if (dizzy > 0 && dizzy <= dt) rise = 0; // coming round
            dizzy -= dt;
            if (dizzy > 0 || holding || rolling) rise = RiseTime;
            Rise(dt, handX * handX + handY * handY > 3600 || down != 0 || clicks != 0, handX * handX + handY * handY > 14400 || Swatting);
            bool floored = dizzy > 0 || rise < OnBelly;

            if (dizzy > 0 || holding) rolling = false;

            // --- follow the pointer, staying behind it ---
            bool petted = petT > 0 && dizzy <= 0 && !Rising && !holding && !rolling && !Dropping;
            begging = petted ? 3 : begging - dt;
            PetW += ((petted ? 1 : 0) - PetW) * Ease(petted ? 9 : 5, dt);
            Follow(dx, dy, !floored && !holding && !rolling && !petted && !Swatting && !Chasing, dt);
            Spring(ref Facing, ref faceV, dir, 24, dt);

            float oldX = X, toX = cx + leadX * Scale, toY = cy + (12 + leadY * Flat) * Scale;
            if (AsPointer)
            {
                vx += ((toX - px) / dt - vx) * Ease(14, dt); vy += ((toY - py) / dt - vy) * Ease(14, dt);
                px = toX; py = toY;
            }
            else if (floored) { vx *= 1 - Ease(9, dt); vy *= 1 - Ease(9, dt); px += vx * dt; py += vy * dt; }
            else
            {
                Spring(ref px, ref vx, toX, FollowSpeed, dt);
                Spring(ref py, ref vy, toY, FollowSpeed, dt);
            }
            HoldW += ((holding ? 1 : 0) - HoldW) * Ease(20, dt);
            grab += ((holding ? 1 : 0) - grab) * Ease(20, dt);
            Dust = Math.Min(1, Dust + dt / .4f);
            if (Dropping)
            {
                drop = Math.Min(1, drop + dt / DropTime);
                if (!Dropping && !holding && dizzy <= 0) { squashV = 34 * hop / HopHeight; Dust = 1 - hop / HopHeight; }
            }
            float left = (1 - drop) * (1 - drop);
            X = px + dropX * left; Y = py + dropY * left - 4 * hop * drop * (1 - drop) * Scale;
            X += Facing * (30 - (30 + 16 * OrbitW) * (float)Math.Cos(orbit * Math.PI / 180)) * Scale;
            Y += 19 * OrbitW * Sin(orbit * Math.PI / 180) * Scale;
            X += (cx - X) * grab;
            Y += (cy + 68 * Scale - Y) * grab;
            // underdamped on purpose: down, a little up, still
            for (int i = 0; i < 4; i++) { squashV += (-squash * 420 - squashV * 17) * dt / 4; squash += squashV * dt / 4; }

            float ux = vx / Scale, uy = vy / Scale, speed = (float)Math.Sqrt(ux * ux + uy * uy);
            bool still = holding || Dropping || dizzy > 0 || Rising || rolling;
            Wobble(ux, uy, speed, still, pressed != 0, dt);
            EndTricks(dt);
            Tricks(dt, !still && !active && (!Swatting || act == Act.Yarn) && speed < 12 && idle < SleepAfter && BusyW < .1f && (Cue == Cue.None || Cue == Cue.Link || Cue == Cue.Text));
            Orbit(dt);
            Yarn(dt);
            Rub(dt);
            bool chase = (Cue == Cue.Wait || Chasing) && !still && !Swatting && speed < 60;
            MoveW += ((still || petted ? 0 : chase ? 1 : Smooth(12, 70, speed)) - MoveW) * Ease(16, dt);
            runW += (Math.Max(Smooth(420, 900, speed), .85f * OrbitW) - runW) * Ease(10, dt);
            float along = chase || speed < 1 ? 1 : Clamp((ux * TrackX + uy * TrackY) / speed * 3, -1, 1); // stepping back: the legs go backwards too
            phase += dt * along * Math.Min((act == Act.Tail ? 230 * pace : chase ? 95 : speed) / (26 + 60 * runW), 4.5f);
            phase -= (float)Math.Floor(phase);

            // chase the tail while Windows is busy, and always end a lap facing the right way
            spinV += ((chase && act != Act.Tail ? 430 : 0) - spinV) * Ease(6, dt);
            Spin += spinV * dt;
            if (Spin >= 360) Spin -= 360;
            if (!chase) { Spin += ((Spin > 120 ? 360 : 0) - Spin) * Ease(9, dt); }
            BusyW += ((Cue == Cue.Wait || Cue == Cue.Busy ? 1 : 0) - BusyW) * Ease(10, dt);

            // --- choose the mood and its pose ---
            if (dizzy > 0) Mood = Mood.Dizzy;
            else if (holding) Mood = Mood.Hold;
            else if (rolling) Mood = Mood.Roll;
            else if (Rising) Mood = Mood.Rise;
            else if (Dropping) Mood = Mood.Drop;
            else if (MoveW > .35f) Mood = Mood.Move;
            else if (Swatting) Mood = Mood.Swat;
            else Mood = idle > SleepAfter && BusyW < .5f ? Mood.Sleep : Mood.Sit;

            float[] a = Mood == Mood.Dizzy ? Dizzy : Mood == Mood.Hold ? Hold : Mood == Mood.Roll ? (Pan && panTo == 0 && Math.Abs(roll) < 40 ? Curl : Ball) : Mood == Mood.Drop ? Drop : Mood == Mood.Move ? Walk
                : Mood == Mood.Swat ? (swat[0] < 1 && swat[1] < 1 ? Pounce : Swat) : Mood == Mood.Sleep ? Sleep
                : After >= 0 ? Ending(After) : unroll < .16f ? Low : act == Act.Stretch ? Stretch : act == Act.Rub ? Lean : act == Act.Yarn ? (actT < .85f ? Low : Sit) : act == Act.Lick || act == Act.Scratch || act == Act.Look || act == Act.Yawn || act == Act.Drowse ? Sit
                : Cue == Cue.Text || act == Act.Knead ? Low : Cue == Cue.Wide ? Stretch : Cue == Cue.Tall ? Tall : Sit;
            for (int i = 0; i < P.Count; i++) want[i] = a == Walk ? Walk[i] + (Run[i] - Walk[i]) * runW : a[i];
            if (Mood == Mood.Rise) RisePose();
            // A spring keeps the speed the body already has, so a new pose starts gently instead of with a jerk. Quick where it answers the mouse, slow when settling down.
            float haste = Mood == Mood.Rise ? 50 : Mood == Mood.Sleep ? 7 : Mood == Mood.Swat || Mood == Mood.Roll ? 42 : Mood != Mood.Sit ? 26
                : After >= 0 ? 11 * pace : act == Act.Stretch ? 10 * pace : unroll < .7f ? 16 : 18;
            for (int i = 0; i < P.Count; i++) Spring(ref Pose[i], ref poseV[i], want[i], haste, dt);
            SleepW += ((Mood == Mood.Sleep ? 1 : 0) - SleepW) * Ease(Mood == Mood.Sleep ? 3 : 10, dt);

            bool resting = Mood == Mood.Sit && act == Act.None;
            hover += ((Cue == Cue.Link && (resting || swat[0] < 1) ? 1 : 0) - hover) * Ease(14, dt);
            HeadShake += ((Cue == Cue.No && resting ? 1 : 0) - HeadShake) * Ease(10, dt);

            // --- secondary motion ---
            if (rolling && Pan)
            {
                if (panTo != 0) { rollV += (Math.Sign(panTo) * dir * (260 + 740 * Math.Abs(panTo)) - rollV) * Ease(8, dt); roll += rollV * dt; }
                else { roll = (float)Math.IEEERemainder(roll, 360); Spring(ref roll, ref rollV, 0, 10, dt); } // back in the middle: settle upright
            }
            else if (rolling)
            {
                // Always finish the turn: even one small notch gives a whole somersault.
                double before = Math.Floor(roll / 360);
                roll += rollV * dt;
                rollV -= (rollV - Math.Sign(rollV) * RollSpeed) * Ease(3, dt);
                if (ballT <= 0 && Math.Floor(roll / 360) != before) { rolling = false; roll = 0; unroll = 0; squashV += 9; }
            }
            else { roll = (float)Math.IEEERemainder(roll, 360); roll -= roll * Ease(14, dt); rollV = 0; }

            float swingTo = holding ? Clamp(dx / dt / Scale * .05f, -65, 65) : 0;
            swingV += ((swingTo - swing) * 90 - swingV * 5) * dt;
            swing = Clamp(swing + swingV * dt, -75, 75);
            if (!holding) { swing *= 1 - Ease(14, dt); swingV *= 1 - Ease(14, dt); }

            float climb = speed > 1 ? uy / (speed + 60) * (Round ? 0 : 28) * MoveW : 0;
            Tilt += (climb - Tilt) * Ease(12, dt);
            Spring(ref TailLag, ref tailV, Clamp((Round ? ux * TrackX + uy * TrackY : (X - oldX) / dt / Scale * dir) * .05f, -40, 40), 11, dt);

            bool struck = false; // both paws land together: one hit
            // paw press: goes to the pointer, stays there while the button is held, then returns
            for (int i = 0; i < 2; i++)
                if (swat[i] < 1)
                {
                    bool above = swat[i] < .5f;
                    swat[i] += dt * .5f / (above ? Strike : Recover);
                    if (above && swat[i] >= .5f) { if (i == 0 || !struck) Impact(cx, cy, swat[1 - i] < 1); struck = true; }
                    if ((down & PawBits(i)) != 0 && swat[i] > .5f) swat[i] = .5f;
                }
            Hit = Math.Min(1, Hit + dt / .32f);

            TapW += ((HoldW > .5f ? 0 : Swatting ? 1 : hover * .5f) - TapW) * Ease(18, dt);
            TapSide += ((swat[0] < 1 ? 1 : 0) - (swat[1] < 1 ? 1 : 0) - TapSide) * Ease(18, dt); // +1 left paw, -1 right paw
            PointerX = (cx - X) / Scale; PointerY = (cy - Y) / Scale;
            if (act == Act.Yarn) { PointerX = YarnX; PointerY = YarnY; } // eyes and paws go for the ball instead
            float lx = PointerX * dir, ly = PointerY;
            float gx = lx - Pose[P.HdX], gy = ly - Pose[P.HdY], gl = (float)Math.Sqrt(gx * gx + gy * gy) + 12;
            LookX += (gx / gl * (1 - OrbitW) - LookX) * Ease(14, dt);
            LookY += (gy / gl * (1 - OrbitW) - LookY) * Ease(14, dt);

            blink -= dt;
            if (blink < -.15f) blink = 2 + 4 * (float)rnd.NextDouble();

            bool settled = shakeT >= 1 && DizzyW < .02f && act == Act.None && PawUp + HindUp < .01f && (Mood == Mood.Sit || Mood == Mood.Sleep) && !active && speed < 1.5f && Math.Abs(squash) < .02f && Math.Abs(nod) < .15f && Math.Abs(nodV) < 3 && Math.Abs(trackV) < 2;
            calm = settled ? calm + dt : 0;
            Flex(dt);
            Compose(lx, ly);
            MoveEars(dt);
        }

        /// Final pose for drawing: eased pose + gait, breathing, paw press and rotation.
        public readonly float[] Out = new float[P.Count];
        public float Breath;
        /// For the 3D cat, which reaches in screen space: how far each front paw is stretched, and where the feet are without the tap.
        public readonly float[] Tapping = new float[2], Rest = new float[4];

        /// How far each ear is folded back: the pose, a light bounce with every step, and now and then a flick of one ear.
        public readonly float[] Ears = new float[2];
        float flick = 1, nextFlick = 1.5f; // flick: 0 = starting, 1 = done
        int flickEar;                      // 0, 1, or 2 for both

        void MoveEars(float dt)
        {
            nextFlick -= dt;
            flick = Math.Min(1, flick + dt / .42f);
            if (nextFlick < 0)
            {
                flick = 0;
                flickEar = rnd.Next(5) / 2;
                nextFlick = (2 + 3.5f * (float)rnd.NextDouble()) * (1 + SleepW);
            }
            float beat = Sin(flick * 2 * Math.PI), kick = beat * beat * (1 - .5f * flick) * .55f; // two quick beats, the second softer
            for (int i = 0; i < 2; i++)
            {
                float walk = Sin(phase * 4 * Math.PI - 1 - i * .5), run = Sin(phase * 2 * Math.PI - 1 - i * .4);
                float sway = Sin(Time * 1.7 + i * 1.3) * .05f * (1 - MoveW) * (1 - SleepW);
                Ears[i] = Out[P.Ear] + Clamp(-nodV * (Round ? 1 : Facing) * .0016f, -.12f, .22f) + MoveW * (walk * .15f * (1 - runW) + run * .22f * runW) + sway
                    + (flickEar == i || flickEar == 2 ? kick * (1 - MoveW) : 0);
            }
        }

        void Compose(float lx, float ly)
        {
            Array.Copy(Pose, Out, P.Count);
            float w = MoveW;
            Foot(P.F1X, 0, 0, w); Foot(P.F2X, .5f, .14f, w); Foot(P.B1X, .55f, .5f, w); Foot(P.B2X, .05f, .62f, w);
            float bob = Sin(phase * 4 * Math.PI) * 1.1f * w * (1 - runW), gallop = Sin(phase * 2 * Math.PI) * w * runW;
            Out[P.HipY] += bob + gallop * 3; Out[P.ChY] -= bob * .6f + gallop * 3; Out[P.HdY] -= bob * .8f + gallop * 2.5f;
            Out[P.HipX] += gallop * 3; Out[P.ChX] -= gallop * 2;

            Breath = Sin(Time * (SleepW > .5f ? 1.7 : 2.6)) * (1 - w);
            Out[P.ChY] -= Breath * .5f; Out[P.HdY] -= Breath * .8f; Out[P.HipR] += Breath * (.3f + .5f * SleepW);

            Out[P.HipY] += squash * 4; Out[P.ChY] += squash * 8; Out[P.HdY] += squash * 13; Out[P.HdX] += squash * 2;
            Out[P.HipR] += squash * 1.6f; Out[P.ChR] += squash; Out[P.Ear] += Math.Max(0, squash) * .5f;
            Out[P.F1X] += squash * 4; Out[P.F2X] += squash * 3; Out[P.B1X] -= squash * 2; Out[P.B2X] -= squash * 3; Out[P.TailA] += squash * 22;

            if (Mood == Mood.Dizzy)
            {
                Out[P.F1X] += Sin(Time * 9) * 3; Out[P.F2X] += Sin(Time * 9 + 2) * 3;
                Out[P.B1X] += Sin(Time * 9 + 4) * 3; Out[P.B2X] += Sin(Time * 9 + 1) * 3;
                Out[P.HdA] += Sin(Time * 5) * 8;
            }
            if (Mood == Mood.Hold) { Out[P.B1X] += Sin(Time * 7) * 2.5f; Out[P.B2X] -= Sin(Time * 7) * 2.5f; }

            ComposeWobble();
            ComposeTricks();
            ComposeRise();
            ComposeRub();
            ComposeEnding();
            Array.Copy(Out, P.F1X, Rest, 0, 4);
            Tapping[0] = Tapping[1] = 0;
            if (HoldW < .5f) { Tap(0, P.F1X, lx, ly); Tap(1, P.F2X, lx, ly); }
            if (blink < 0) Out[P.Eye] *= Math.Abs(blink + .075f) / .075f;
            Out[P.Ear] += HeadShake * .8f; Out[P.HdX] += Sin(Time * 15) * 1.6f * HeadShake;
            if (hover > .01f) { Out[P.HdY] -= hover; Out[P.TailA] += Sin(Time * 6) * 9 * hover; }
            Out[P.TailA] += TailLag * .6f + Sin(Time * 2.1) * 7 * (1 - SleepW);
            Out[P.TailC] += Sin(Time * 2.1 - 1.1) * 3.5f * (1 - SleepW);
            if (PetW > .01f)
            {
                // purring: leans into the hand, tail straight up and quivering
                Out[P.HdA] += (Sin(Time * 5 + 1) * 5 - 7) * PetW; Out[P.HdX] += Sin(Time * 5) * 1.6f * PetW; Out[P.HdY] += Sin(Time * 10) * .8f * PetW;
                Out[P.ChY] += Sin(Time * 75) * .3f * PetW; Out[P.Eye] *= 1 - Smooth(.2f, .5f, PetW);
                Out[P.TailA] += (236 + Sin(Time * 26) * 2.5f - Out[P.TailA]) * PetW; Out[P.TailC] += (5 - Out[P.TailC]) * PetW;
            }
            // running after it, the tail just trails behind
            Out[P.TailA] += (151 + Sin(Time * 9) * 5 - Out[P.TailA]) * OrbitW;
            Out[P.TailC] += (4.5f - Sin(Time * 9 - .9) * 2.5f - Out[P.TailC]) * OrbitW;
            Out[P.Rot] += roll + swing * dir + Tilt;
        }

        /// How much of the pink pads a paw shows: none while it stands on the ground. foot: P.F1X, P.F2X, P.B1X or P.B2X.
        public float Sole(int foot)
        {
            bool front = foot < P.B1X;
            float lift = Smooth(4.5f, 8, -Out[foot + 1]), over = .5f - .5f * (float)Math.Cos(Out[P.Rot] * Math.PI / 180);
            return Math.Max(Math.Max(lift, over), Math.Max(HoldW, foot == P.F1X ? PawUp : foot == P.B1X ? HindUp : 0));
        }

        static int PawBits(int paw) { return Middle | (paw == 0 ? Left : Right); }

        /// Vertical offset of a paw from the pointer: a hint for one paw, side by side for two.
        public float Lane(int paw) { return (paw == 0 ? 1 : -1) * (5 - 3.8f * Math.Min(1, Math.Abs(TapSide))); }
        /// The paw comes down from above.
        public float Arc(int paw) { return Math.Max(swat[paw] < .5f ? Sin(swat[paw] * 2 * Math.PI) * 9 : 0, paw == 0 ? hover * (1 - Press(0)) * (11 + Sin(Time * 6) * 2) : 0); }
        float Press(int paw) { return swat[paw] >= 1 ? 0 : Sin(Clamp(swat[paw], 0, 1) * Math.PI); }

        void Tap(int paw, int foot, float lx, float ly)
        {
            float ready = paw == 0 ? hover * .62f : 0;
            if (swat[paw] >= 1 && ready < .01f) return;
            float r = Math.Max(Press(paw), ready);
            float dx = lx - Out[P.ChX], dy = ly + Lane(paw) - Out[P.ChY], d = (float)Math.Sqrt(dx * dx + dy * dy), m = Math.Min(1, 36 / (d + .01f));
            Tapping[paw] = r;
            Out[foot] += (Out[P.ChX] + dx * m - Out[foot]) * r;
            Out[foot + 1] += (Out[P.ChY] + dy * m - Out[foot + 1]) * r - Arc(paw);
        }

        void Foot(int i, float walkOffset, float runOffset, float w)
        {
            float f = phase + walkOffset + (runOffset - walkOffset) * (runW > .5f ? 1 : 0);
            f -= (float)Math.Floor(f);
            float reach = 6 + 7 * runW, stance = .58f - .2f * runW, x, lift;
            if (f < stance) { x = reach * (1 - 2 * f / stance); lift = 0; }
            else { float s = (f - stance) / (1 - stance); x = -reach * (float)Math.Cos(s * Math.PI); lift = Sin(s * Math.PI) * (5 + 3 * runW); }
            Out[i] += x * w;
            Out[i + 1] -= lift * w;
        }
    }
}
