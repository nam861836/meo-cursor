using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MeoCursor
{
    /// Click-through window that shows the cat. It has its own thread, so opening the tray menu never stalls the animation.
    sealed class Overlay : NativeWindow
    {
        // canvas in cat units, and where the cat's ground point sits on it
        public const float CanvasW = 156, CanvasH = 124, OriginX = 78, OriginY = 94;

        readonly Settings cfg;
        readonly Probe probe;
        readonly Cat cat = new Cat();
        readonly Thread thread;
        readonly AutoResetEvent ready = new AutoResetEvent(false);
        volatile bool quit;
        volatile int revision = 1;
        int clicks, wheel, seen, restSkip = 1;

        readonly TouchPad touchPad = new TouchPad();
        CatArt art;
        Cat3D solid;
        IntPtr pixels;
        Graphics g;
        Bitmap surface;
        IntPtr dc, dib, oldDib, ibeam;
        readonly System.Collections.Generic.Dictionary<IntPtr, Cue> cues = new System.Collections.Generic.Dictionary<IntPtr, Cue>();
        int w, h;
        float opacity;
        bool shown, cursorsOn;

        public Overlay(Settings s, Probe p = null)
        {
            cfg = s; probe = p;
            if (p != null) cat.SleepAfter = 5;
            thread = new Thread(Run) { IsBackground = true, Name = "cat", Priority = ThreadPriority.AboveNormal };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        /// Tell the cat thread that the settings changed.
        public void Refresh() { revision++; }
        public void Stop() { quit = true; thread.Join(1000); }

        void Run()
        {
            try { Loop(); }
            finally { SystemCursors.Restore(); Release(); touchPad.Dispose(); DestroyHandle(); }
        }

        void Loop()
        {
            CreateHandle(new CreateParams
            {
                Caption = "MeoCursorOverlay", Style = Native.WS_POPUP, Width = 1, Height = 1,
                ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE
            });
            // Raw input instead of a mouse hook: a hook would sit in the path of every mouse event and can delay the pointer.
            Native.RAWINPUTDEVICE rid = new Native.RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = Native.RIDEV_INPUTSINK, Target = Handle };
            Native.RegisterRawInputDevices(ref rid, 1, (uint)Marshal.SizeOf(rid));
            rid.UsagePage = 0x0D; rid.Usage = 5; // precision touchpad
            Native.RegisterRawInputDevices(ref rid, 1, (uint)Marshal.SizeOf(rid));
            ibeam = Native.LoadCursor(IntPtr.Zero, new IntPtr(32513));
            // The shared handles keep their value when SetSystemCursor swaps the picture, so they identify the shape.
            Teach(Cue.Link, 32649); Teach(Cue.Text, 32513); Teach(Cue.Wait, 32514); Teach(Cue.Busy, 32650); Teach(Cue.No, 32648);
            Teach(Cue.Wide, 32644, 32642, 32643); Teach(Cue.Tall, 32645, 32646);

            PanWatch pan = new PanWatch(OrdinaryShapes());
            Native.CURSORINFO ci = new Native.CURSORINFO { cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO)) };
            Stopwatch clock = Stopwatch.StartNew();
            double last = 0, nextCheck = 0;
            bool fullscreen = false;

            while (!quit)
            {
                Pump();
                if (seen != revision) { seen = revision; ApplySettings(); }

                double now = clock.Elapsed.TotalSeconds;
                if (now >= nextCheck)
                {
                    nextCheck = now + 1;
                    int state;
                    fullscreen = cfg.HideFullscreen && Native.SHQueryUserNotificationState(out state) == 0 && state >= 2 && state <= 4;
                    if (shown) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x413); // back above other topmost windows
                }

                bool on = cfg.Enabled && !fullscreen;
                if (on != cursorsOn && probe == null) { cursorsOn = on; if (on) SystemCursors.Apply(cfg.Marker); else SystemCursors.Restore(); }

                ci.cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO)); // the call may clobber it, and then every later call fails
                bool haveCursor = Native.GetCursorInfo(ref ci);
                float dt = (float)(now - last);
                last = now;
                int down = (Native.GetAsyncKeyState(1) < 0 ? Cat.Left : 0) | (Native.GetAsyncKeyState(2) < 0 ? Cat.Right : 0) | (Native.GetAsyncKeyState(4) < 0 ? Cat.Middle : 0);
                if (probe != null) { if (!haveCursor) probe.CursorFailures++; probe.Read(dt, ref ci, out down, ref clicks, ref wheel); lock (probe.Frames) probe.Frames.Add(dt * 1000); }
                if (probe == null) cat.Pan = pan.Update(now, ci.hCursor, down, clicks);
                bool visible = on && haveCursor && (ci.flags & 1) != 0 && !(cfg.HideOverText && ci.hCursor == ibeam);

                if (!visible && opacity <= 0)
                {
                    if (shown) { Native.ShowWindow(Handle, 0); shown = false; }
                    clicks = wheel = 0;
                    Wait(on ? 50u : 400u, on);
                    continue;
                }
                opacity = Math.Max(0, Math.Min(1, opacity + (visible ? dt : -dt) * 8));
                Cue cue;
                cat.Cue = probe != null ? probe.Cue : cat.Pan ? Cue.None : cues.TryGetValue(ci.hCursor, out cue) ? cue : Cue.None;
                cat.Step(dt, ci.pt.X, ci.pt.Y, down, clicks, wheel);
                clicks = wheel = 0;
                Present();

                // Always paced by the display, so motion stays even. At rest skip refreshes down to 60-72 fps, but react to input at once.
                int refreshes = cat.Calm && opacity >= 1 ? restSkip : 1;
                for (int i = 0; i < refreshes; i++)
                {
                    if (i > 0 && probe == null && Native.MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, 0, 0x04FF, 4) == 0) break;
                    if (Native.DwmFlush() != 0) Thread.Sleep(7);
                }
            }
        }

        static System.Collections.Generic.IEnumerable<IntPtr> OrdinaryShapes()
        {
            // not the four-way and up-down arrows: some programs use those for autoscroll
            foreach (int id in new[] { 32512, 32513, 32514, 32515, 32516, 32642, 32643, 32644, 32648, 32649, 32650, 32651 }) yield return Native.LoadCursor(IntPtr.Zero, new IntPtr(id));
        }

        void Teach(Cue cue, params int[] ids) { foreach (int id in ids) cues[Native.LoadCursor(IntPtr.Zero, new IntPtr(id))] = cue; }

        void Wait(uint ms, bool wakeOnInput)
        {
            if (wakeOnInput) Native.MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, ms, 0x04FF, 4);
            else Thread.Sleep((int)ms);
        }

        void Pump()
        {
            Native.MSG m;
            while (Native.PeekMessage(out m, IntPtr.Zero, 0, 0, 1)) Native.DispatchMessage(ref m);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_INPUT)
            {
                Native.RAWINPUT raw;
                uint size = (uint)Marshal.SizeOf(typeof(Native.RAWINPUT));
                uint n = Native.GetRawInputData(m.LParam, 0x10000003, out raw, ref size, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTHEADER)));
                if (n == uint.MaxValue || raw.Header.Type != 0) wheel += touchPad.Read(m.LParam); // larger than a mouse packet
                else if (n > 0)
                {
                    int b = raw.Mouse.ButtonFlags;
                    clicks |= ((b & 0x01) != 0 ? Cat.Left : 0) | ((b & 0x04) != 0 ? Cat.Right : 0) | ((b & 0x10) != 0 ? Cat.Middle : 0);
                    if ((raw.Mouse.ButtonFlags & 0x0400) != 0) wheel += (short)raw.Mouse.ButtonData;
                }
            }
            base.WndProc(ref m);
        }

        void ApplySettings()
        {
            Release();
            cat.Scale = cfg.Size * Native.SystemDpiScale();
            restSkip = Math.Max(1, (int)Math.Round(Native.RefreshRate() / 65.0));
            cat.PanDead = 15 * Native.SystemDpiScale();
            cat.FollowSpeed = cfg.Follow;
            cat.AsPointer = cfg.AsPointer;
            cat.Round = cfg.Style > 0;
            cat.AllowHold = cfg.HoldOnDrag;
            art = new CatArt(Skin.All[cfg.Skin]);
            w = (int)Math.Ceiling(CanvasW * cat.Scale); h = (int)Math.Ceiling(CanvasH * cat.Scale);

            Native.BITMAPINFO bi = new Native.BITMAPINFO { Size = 40, Width = w, Height = -h, Planes = 1, BitCount = 32 };
            IntPtr bits; 
            dc = Native.CreateCompatibleDC(IntPtr.Zero);
            dib = Native.CreateDIBSection(dc, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) throw new OutOfMemoryException("CreateDIBSection failed");
            oldDib = Native.SelectObject(dc, dib);
            surface = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits); // GDI+ draws straight into the window's bitmap
            pixels = bits;
            solid = cfg.Style > 0 ? new Cat3D(Skin.All[cfg.Skin], w, h, cfg.Style == 2) : null;
            g = Graphics.FromImage(surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            Native.SetWindowDisplayAffinity(Handle, cfg.HideInCapture ? 0x11u : 0u);
            if (cursorsOn) SystemCursors.Apply(cfg.Marker);
        }

        void Present()
        {
            float x = cat.X - OriginX * cat.Scale, y = cat.Y - OriginY * cat.Scale;
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float ox = OriginX * cat.Scale + (x - ix), oy = OriginY * cat.Scale + (y - iy);
            if (solid != null)
            {
                unsafe { solid.Render(cat, (uint*)pixels, ox, oy); }
                art.DrawEffects(g, cat, ox, oy);
            }
            else
            {
                g.ResetTransform();
                g.Clear(Color.Transparent);
                art.Draw(g, cat, ox, oy);
            }
            g.Flush(FlushIntention.Sync);

            Native.POINT dst = new Native.POINT(ix, iy), src = new Native.POINT(0, 0);
            Native.SIZE size = new Native.SIZE(w, h);
            Native.BLENDFUNCTION bf = new Native.BLENDFUNCTION { Alpha = (byte)(opacity * 255), Format = 1 };
            Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref size, dc, ref src, 0, ref bf, 2);
            if (!shown) { Native.ShowWindow(Handle, 8); shown = true; }
        }

        void Release()
        {
            if (g != null) { g.Dispose(); surface.Dispose(); art.Dispose(); g = null; }
            if (dc != IntPtr.Zero) { Native.SelectObject(dc, oldDib); Native.DeleteObject(dib); Native.DeleteDC(dc); dc = IntPtr.Zero; }
        }
    }
}
