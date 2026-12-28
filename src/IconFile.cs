using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace MeoCursor
{
    /// Dev tool: `MeoCursor.exe --icon src\app.ico` draws the program icon from the 3D cat.
    static class IconFile
    {
        public static void Save(string file)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 256 };
            byte[][] png = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
                using (Bitmap b = Draw(sizes[i])) using (MemoryStream m = new MemoryStream()) { if (sizes[i] == 256) b.Save(m, ImageFormat.Png); else Dib(b, m); png[i] = m.ToArray(); }
            using (BinaryWriter w = new BinaryWriter(File.Create(file)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32); // 256 is stored as 0
                    w.Write(png[i].Length); w.Write(offset);
                    offset += png[i].Length;
                }
                foreach (byte[] p in png) w.Write(p);
            }
        }

        /// Classic icon image: 32-bit bottom-up pixels, then an empty mask. Some readers cannot take PNG at small sizes.
        static void Dib(Bitmap b, Stream to)
        {
            BinaryWriter w = new BinaryWriter(to);
            int n = b.Width;
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(new byte[24]);
            for (int y = n - 1; y >= 0; y--) for (int x = 0; x < n; x++) w.Write(b.GetPixel(x, y).ToArgb());
            w.Write(new byte[(n + 31) / 32 * 4 * n]);
            w.Flush();
        }

        static Bitmap Draw(int size)
        {
            float s = size / 74f;
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            Cat c = new Cat { Scale = s };
            for (int i = 0; i < 60; i++) c.Step(.016f, 0, 0, 0, 0, 0);
            BitmapData d = b.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, b.PixelFormat);
            unsafe { new Cat3D(Skin.All[0], size, size).Render(c, (uint*)d.Scan0, 47 * s, 68 * s); }
            b.UnlockBits(d);
            return b;
        }
    }
}
