using System;

namespace MeoCursor
{
    enum Mood { Sit, Move, Sleep, Swat, Roll, Hold, Dizzy, Drop }

    /// What the Windows pointer is saying right now; the cat acts it out when it is not busy moving or tapping.
    enum Cue { None, Link, Text, Wait, Busy, Wide, Tall, No }

    /// Little things a cat does by itself between the last mouse movement and falling asleep. The last two only come right before sleep.
    enum Act { None, Lick, Scratch, Stretch, Look, Tail, Knead, Yawn, Drowse }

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
        static readonly float[] ActTime = { 0, 3.6f, 2.3f, 2.4f, 3.8f, 3.4f, 3, 4, 5.2f };
        readonly Act[] bag = { Act.Lick, Act.Scratch, Act.Stretch, Act.Look, Act.Tail, Act.Knead };
        int drawn = 6;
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
        public float HeadYaw { get { return headYaw; } }
        public static float Length(Act a) { return ActTime[(int)a]; }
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
            bool on = act == Act.Tail;
            if (on)
            {
                // speeds up, runs evenly, and slows down exactly at its usual place
                const float ramp = .5f;
                float t = Clamp(actT, 0, Length(Act.Tail)), left = Length(Act.Tail) - t, v = 1 / (Length(Act.Tail) - ramp);
                orbit = 1080 * (t < ramp ? t * t / (2 * ramp) * v : left < ramp ? 1 - left * left / (2 * ramp) * v : (t - ramp / 2) * v) % 360;
            }
            else { orbit += ((orbit > 180 ? 360 : 0) - orbit) * Ease(11, dt); if (orbit > 359.9f) orbit = 0; } // interrupted: the short way back
            OrbitW += ((on ? 1 : 0) - OrbitW) * Ease(on ? 7 * pace : 10, dt);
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
                nextAct = idle + NextGap(); // from start to start
            }

            bool lick = act == Act.Lick && actT < 3.3f, wash = lick && actT > 1.9f, scratch = act == Act.Scratch && actT < 2;
            float stroke = Sin(actT * 2 * Math.PI * 2.1), lap = (actT - 1.9f) / .7f;
            PawUp += ((lick ? 1 : 0) - PawUp) * Ease(11, dt);
            PawU += ((wash ? .55f : .4f) - PawU) * Ease(14, dt);
            PawV += ((wash ? .55f * (float)Math.Cos(lap * 2 * Math.PI) : .72f + .1f * stroke) - PawV) * Ease(18, dt);
            Tongue += ((lick && !wash && actT > .25f ? .55f + .45f * stroke : 0) - Tongue) * Ease(22, dt);
            HindUp += ((scratch ? 1 : 0) - HindUp) * Ease(12, dt);
            HindV = .1f + .26f * Sin(actT * 2 * Math.PI * 7);
            HeadTilt += ((scratch ? 17 : wash ? 9 : 0) - HeadTilt) * Ease(10, dt);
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
            Stare += ((act == Act.Look && actT > 1.1f && actT < 3.5f ? 1 : 0) - Stare) * Ease(9, dt);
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
            Out[P.Eye] *= (1 - PawUp) * (1 - HindUp); // eyes closed: half open looks grumpy
            if (act == Act.Stretch) Out[P.Eye] *= 1 - Smooth(.1f, .4f, actT);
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
            tailV, blink = 2, turn, pressX, pressY, lastX, lastY;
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
            if (wasPan && !Pan) rolling = Math.Abs(rollV) > 200; // finish the turn, or just get up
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
                if (s != shakeDir) { if (shakeTravel > 60 * Scale && down == 0) shake++; shakeDir = s; shakeTravel = 0; }
                shakeTravel += Math.Abs(dx);
            }
            if (shake > 4) { dizzy = 2.4f; shake = 0; }
            dizzy -= dt;

            if (dizzy > 0 || holding) rolling = false;

            // --- follow the pointer, staying behind it ---
            turn = Clamp(turn * (float)Math.Exp(-1.5f * dt) + dx / Scale, -40, 40);
            if (dizzy <= 0 && !holding && turn * dir < -28) dir = -dir;
            Spring(ref Facing, ref faceV, dir, 24, dt);

            float oldX = X;
            if (AsPointer)
            {
                // The offset turns with Facing, so the cat swings round the click point when the direction changes.
                px = cx - Facing * 30 * Scale; py = cy + 12 * Scale;
                vx += (dx / dt - vx) * Ease(14, dt); vy += (dy / dt - vy) * Ease(14, dt);
            }
            else if (dizzy > 0) { vx *= 1 - Ease(9, dt); vy *= 1 - Ease(9, dt); px += vx * dt; py += vy * dt; }
            else
            {
                Spring(ref px, ref vx, cx - dir * 30 * Scale, FollowSpeed, dt);
                Spring(ref py, ref vy, cy + 12 * Scale, FollowSpeed, dt);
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
            bool still = holding || Dropping || dizzy > 0 || rolling;
            Tricks(dt, !still && !active && !Swatting && speed < 12 && idle < SleepAfter && BusyW < .1f && (Cue == Cue.None || Cue == Cue.Link || Cue == Cue.Text));
            Orbit(dt);
            bool chase = (Cue == Cue.Wait || act == Act.Tail) && !still && !Swatting && speed < 60;
            MoveW += ((still ? 0 : chase ? 1 : Smooth(12, 70, speed)) - MoveW) * Ease(16, dt);
            runW += (Math.Max(Smooth(420, 900, speed), .85f * OrbitW) - runW) * Ease(10, dt);
            phase += dt * Math.Min((act == Act.Tail ? 230 * pace : chase ? 95 : speed) / (26 + 60 * runW), 4.5f);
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
            else if (Dropping) Mood = Mood.Drop;
            else if (MoveW > .35f) Mood = Mood.Move;
            else if (Swatting) Mood = Mood.Swat;
            else Mood = idle > SleepAfter && BusyW < .5f ? Mood.Sleep : Mood.Sit;

            float[] a = Mood == Mood.Dizzy ? Dizzy : Mood == Mood.Hold ? Hold : Mood == Mood.Roll ? (Pan && panTo == 0 && Math.Abs(roll) < 40 ? Curl : Ball) : Mood == Mood.Drop ? Drop : Mood == Mood.Move ? Walk
                : Mood == Mood.Swat ? (swat[0] < 1 && swat[1] < 1 ? Pounce : Swat) : Mood == Mood.Sleep ? Sleep
                : act == Act.Stretch ? Stretch : act == Act.Lick || act == Act.Scratch || act == Act.Look || act == Act.Yawn || act == Act.Drowse ? Sit
                : Cue == Cue.Text || act == Act.Knead ? Low : Cue == Cue.Wide ? Stretch : Cue == Cue.Tall ? Tall : Sit;
            for (int i = 0; i < P.Count; i++) want[i] = a == Walk ? Walk[i] + (Run[i] - Walk[i]) * runW : a[i];
            float ease = Ease(Mood == Mood.Sleep ? 4 : Mood == Mood.Swat || Mood == Mood.Roll ? 26 : act == Act.Stretch ? 6 * pace : 15, dt);
            for (int i = 0; i < P.Count; i++) Pose[i] += (want[i] - Pose[i]) * ease;
            SleepW += ((Mood == Mood.Sleep ? 1 : 0) - SleepW) * Ease(3, dt);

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
                if (ballT <= 0 && Math.Floor(roll / 360) != before) { rolling = false; roll = 0; }
            }
            else { roll = (float)Math.IEEERemainder(roll, 360); roll -= roll * Ease(14, dt); rollV = 0; }

            float swingTo = holding ? Clamp(dx / dt / Scale * .05f, -65, 65) : 0;
            swingV += ((swingTo - swing) * 90 - swingV * 5) * dt;
            swing = Clamp(swing + swingV * dt, -75, 75);
            if (!holding) { swing *= 1 - Ease(14, dt); swingV *= 1 - Ease(14, dt); }

            float climb = speed > 1 ? uy / (speed + 60) * 28 * MoveW : 0;
            Tilt += (climb - Tilt) * Ease(12, dt);
            Spring(ref TailLag, ref tailV, Clamp((X - oldX) / dt / Scale * dir * .05f, -40, 40), 11, dt);

            // paw press: goes to the pointer, stays there while the button is held, then returns
            for (int i = 0; i < 2; i++)
                if (swat[i] < 1) { swat[i] += dt / .22f; if ((down & PawBits(i)) != 0 && swat[i] > .5f) swat[i] = .5f; }

            TapW += ((HoldW > .5f ? 0 : Swatting ? 1 : hover * .5f) - TapW) * Ease(18, dt);
            TapSide += ((swat[0] < 1 ? 1 : 0) - (swat[1] < 1 ? 1 : 0) - TapSide) * Ease(18, dt); // +1 left paw, -1 right paw
            PointerX = (cx - X) / Scale; PointerY = (cy - Y) / Scale;
            float lx = (cx - X) / Scale * dir, ly = (cy - Y) / Scale;
            float gx = lx - Pose[P.HdX], gy = ly - Pose[P.HdY], gl = (float)Math.Sqrt(gx * gx + gy * gy) + 12;
            LookX += (gx / gl * (1 - OrbitW) - LookX) * Ease(14, dt);
            LookY += (gy / gl * (1 - OrbitW) - LookY) * Ease(14, dt);

            blink -= dt;
            if (blink < -.15f) blink = 2 + 4 * (float)rnd.NextDouble();

            bool settled = act == Act.None && PawUp + HindUp < .01f && (Mood == Mood.Sit || Mood == Mood.Sleep) && !active && speed < 1.5f && Math.Abs(squash) < .02f;
            calm = settled ? calm + dt : 0;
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
                Ears[i] = Out[P.Ear] + MoveW * (walk * .15f * (1 - runW) + run * .22f * runW) + sway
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

            ComposeTricks();
            Array.Copy(Out, P.F1X, Rest, 0, 4);
            Tapping[0] = Tapping[1] = 0;
            if (HoldW < .5f) { Tap(0, P.F1X, lx, ly); Tap(1, P.F2X, lx, ly); }
            if (blink < 0) Out[P.Eye] *= Math.Abs(blink + .075f) / .075f;
            Out[P.Ear] += HeadShake * .8f; Out[P.HdX] += Sin(Time * 15) * 1.6f * HeadShake;
            if (hover > .01f) { Out[P.HdY] -= hover; Out[P.TailA] += Sin(Time * 6) * 9 * hover; }
            Out[P.TailA] += TailLag * .6f + Sin(Time * 2.1) * 7 * (1 - SleepW);
            Out[P.TailC] += Sin(Time * 2.1 - 1.1) * 3.5f * (1 - SleepW);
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
