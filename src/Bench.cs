using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MeoCursor
{
    /// Stands in for the real mouse and records frame times. Used only by --bench.
    sealed class Probe
    {
        public volatile string Phase = "";
        public readonly List<double> Frames = new List<double>(20000);
        public Point Centre;
        public Cue Cue { get { return Phase == "wait" ? Cue.Wait : Cue.None; } }
        public volatile int CursorFailures;
        double t;
        int wasDown;

        public void Read(float dt, ref Native.CURSORINFO ci, out int down, ref int clicks, ref int wheel)
        {
            t += dt; clicks = wheel = 0; down = 0;
            ci.flags = 1;
            if (Phase == "move" || Phase == "drag") ci.pt = new Native.POINT(Centre.X + (int)(Math.Sin(t * 3) * 110), Centre.Y + (int)(Math.Sin(t * 4.3) * 25));
            else ci.pt = new Native.POINT(Centre.X, Centre.Y);
            down = Phase == "drag" ? Cat.Left : Phase == "click" && t % .5 < .25 ? 1 << (int)(t * 2 % 3) : 0; // left, right, middle in turn
            clicks = Phase == "click" ? down & ~wasDown : 0;
            wasDown = down;
        }
    }

    /// Dev tool: `MeoCursor.exe --bench dir` runs the real overlay with a scripted pointer over its own small backdrop.
    /// It never touches the real mouse or the system cursor, and only captures that backdrop.
    static class Bench
    {
        [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr p, out ulong cycles);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int op);

        sealed class Backdrop : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST; return c; } }
        }

        public static void Run(string dir, string style)
        {
            double mhz = Convert.ToDouble(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0));
            List<string> log = new List<string>();
            int state; Native.SHQueryUserNotificationState(out state);
            Native.CURSORINFO ci = new Native.CURSORINFO { cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO)) };
            Native.GetCursorInfo(ref ci);
            log.Add("desktop: notification state " + state + ", cursor flags " + ci.flags + ", dpi scale " + Native.SystemDpiScale());

            log.Add(TouchPad.Describe());
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Rectangle box = new Rectangle(area.Right - 520, area.Bottom - 340, 500, 320);
            using (Backdrop back = new Backdrop { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = box, BackColor = Color.FromArgb(196, 208, 220) })
            {
                back.Show();
                Application.DoEvents();
                Probe probe = new Probe { Centre = new Point(box.X + 250, box.Y + 170) };
                Overlay o = new Overlay(new Settings { Style = style == "chibi" ? 2 : style == "3d" ? 1 : 0, HideFullscreen = false }, probe);
                Wait(700);
                foreach (string phase in new[] { "move", "click", "drag", "wait", "sit", "doze", "sleep" })
                {
                    probe.Phase = phase;
                    Wait(phase == "sit" ? 1500 : 300);
                    if (phase == "doze") { back.Hide(); Wait(2500); continue; }
                    lock (probe.Frames) probe.Frames.Clear();
                    ulong c0, c1; long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    QueryProcessCycleTime(new IntPtr(-1), out c0);
                    Wait(3000);
                    QueryProcessCycleTime(new IntPtr(-1), out c1);
                    double sec = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) / (double)System.Diagnostics.Stopwatch.Frequency;
                    double[] f; lock (probe.Frames) f = probe.Frames.ToArray();
                    Array.Sort(f);
                    log.Add(string.Format("{0,-6} {1,4:0} fps | frame ms median {2:0.0}, p99 {3:0.0}, max {4:0.0} | cpu {5:0.0}% of one core ({6:0.00}% of machine)",
                        phase, f.Length / sec, f[f.Length / 2], f[(int)(f.Length * .99)], f[f.Length - 1], (c1 - c0) / sec / mhz / 1e4, (c1 - c0) / sec / mhz / 1e4 / Environment.ProcessorCount));
                    if (back.Visible) Shot(box, Path.Combine(dir, "bench-" + style + "-" + phase + ".png"));
                }
                using (System.Diagnostics.Process p = System.Diagnostics.Process.GetCurrentProcess())
                    log.Add(string.Format("GetCursorInfo failures: " + probe.CursorFailures + "; memory: private {0:0} MB, working set {1:0} MB; gen0 GCs {2}", p.PrivateMemorySize64 / 1048576.0, p.WorkingSet64 / 1048576.0, GC.CollectionCount(0)));
                o.Stop();
            }
            File.WriteAllLines(Path.Combine(dir, "bench-" + style + ".txt"), log);
        }

        static void Wait(int ms) { int end = Environment.TickCount + ms; while (Environment.TickCount - end < 0) { Application.DoEvents(); Thread.Sleep(50); } }

        static void Shot(Rectangle r, string file)
        {
            using (Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    IntPtr d = g.GetHdc(), s = Native.GetDC(IntPtr.Zero);
                    BitBlt(d, 0, 0, r.Width, r.Height, s, r.X, r.Y, 0x40CC0020); // CAPTUREBLT: include layered windows
                    Native.ReleaseDC(IntPtr.Zero, s); g.ReleaseHdc(d);
                }
                b.Save(file, ImageFormat.Png);
            }
        }
    }
}
