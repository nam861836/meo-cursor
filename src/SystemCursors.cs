using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MeoCursor
{
    enum Marker { Paw, Dot, Own }

    /// Swaps the real Windows pointer. The hardware still draws it, so the click point has no added lag.
    /// Arrow, hand and the two busy shapes change; text, resize and forbidden shapes carry information and stay as they are.
    static class SystemCursors
    {
        const uint OCR_NORMAL = 32512, OCR_HAND = 32649, OCR_WAIT = 32514, OCR_APPSTARTING = 32650, SPI_SETCURSORS = 0x57;
        static readonly object gate = new object();
        static bool replaced;

        public static void Apply(Marker marker)
        {
            lock (gate)
            {
                if (marker == Marker.Own) { Restore(); return; }
                Set(OCR_NORMAL, marker, Color.FromArgb(32, 30, 38));
                Set(OCR_HAND, marker, Color.FromArgb(240, 120, 60));
                Set(OCR_WAIT, marker, Color.FromArgb(58, 134, 246)); // the cat and its ring show the waiting
                Set(OCR_APPSTARTING, marker, Color.FromArgb(58, 134, 246));
                replaced = true;
            }
        }

        /// Reloads the user's own scheme from the registry (this app never writes there).
        public static void Restore(bool force = false)
        {
            lock (gate)
            {
                if (!replaced && !force) return;
                Native.SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                replaced = false;
            }
        }

        static void Set(uint id, Marker marker, Color color)
        {
            int size = Math.Max(32, Native.GetSystemMetrics(13));
            using (Bitmap bmp = Draw(marker, color, size))
            {
                IntPtr icon = bmp.GetHicon();
                Native.ICONINFO ii;
                Native.GetIconInfo(icon, out ii);
                ii.fIcon = false; ii.xHotspot = size / 2; ii.yHotspot = size / 2;
                IntPtr cursor = Native.CreateIconIndirect(ref ii);
                Native.DeleteObject(ii.hbmColor); Native.DeleteObject(ii.hbmMask); Native.DestroyIcon(icon);
                if (cursor != IntPtr.Zero) Native.SetSystemCursor(cursor, id); // the system now owns the handle
            }
        }

        public static Bitmap Draw(Marker marker, Color color, int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            using (SolidBrush fill = new SolidBrush(color))
            using (Pen rim = new Pen(Color.White, 3.4f) { LineJoin = LineJoin.Round })
            using (GraphicsPath path = new GraphicsPath(FillMode.Winding))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / 32f, size / 32f);
                g.TranslateTransform(16, 16);
                if (marker == Marker.Dot) path.AddEllipse(-4.5f, -4.5f, 9, 9);
                else
                {
                    path.AddEllipse(-5.2f, -1.5f, 10.4f, 8.6f);
                    path.AddEllipse(-9.6f, -4.6f, 4.4f, 5.6f); path.AddEllipse(5.2f, -4.6f, 4.4f, 5.6f);
                    path.AddEllipse(-5, -9, 4.4f, 6); path.AddEllipse(.6f, -9, 4.4f, 6);
                }
                g.DrawPath(rim, path);
                g.FillPath(fill, path);
                if (marker == Marker.Paw) g.FillEllipse(Brushes.White, -1.4f, -.2f, 2.8f, 2.8f);
            }
            return bmp;
        }
    }
}
