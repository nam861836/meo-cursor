using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MeoCursor
{
    /// Two-finger scrolling on a precision touchpad never shows up as a raw mouse wheel, so it is read from the pad's own reports.
    /// Only the number of fingers and one finger's vertical position are used.
    sealed class TouchPad : IDisposable
    {
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint headerSize);
        [DllImport("user32.dll")] static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, IntPtr data, ref uint size);
        [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr preparsed, IntPtr report, uint length);
        [DllImport("hid.dll")] static extern int HidP_GetSpecificValueCaps(int type, ushort page, ushort link, ushort usage, IntPtr caps, ref ushort count, IntPtr preparsed);
        const int Ok = 0x00110000, CapsSize = 72;

        sealed class Pad { public IntPtr Preparsed; public ushort Finger; public float Range; }
        readonly Dictionary<IntPtr, Pad> pads = new Dictionary<IntPtr, Pad>();
        readonly int header = Marshal.SizeOf(typeof(Native.RAWINPUTHEADER));
        IntPtr buffer = Marshal.AllocHGlobal(1024);
        uint capacity = 1024, fingers, id, lastY;
        long lastTime;
        float travel, rest;
        bool tracking;

        /// Returns scrolling in mouse-wheel units (120 = one notch) for a WM_INPUT that is not from a mouse.
        public int Read(IntPtr input)
        {
            uint size = 0;
            GetRawInputData(input, 0x10000003, IntPtr.Zero, ref size, (uint)header);
            if (size > capacity) { Marshal.FreeHGlobal(buffer); buffer = Marshal.AllocHGlobal((int)size); capacity = size; }
            uint got = GetRawInputData(input, 0x10000003, buffer, ref size, (uint)header);
            if (got == uint.MaxValue || got < header + 8 || Marshal.ReadInt32(buffer) != 2) return 0;
            Pad pad = Find(Marshal.ReadIntPtr(buffer, 8));
            if (pad == null) return 0;

            int length = Marshal.ReadInt32(buffer, header), count = Marshal.ReadInt32(buffer, header + 4);
            if (length <= 0 || (long)length * count + header + 8 > got) return 0;
            float moved = 0;
            for (int i = 0; i < count; i++) moved += Report(pad, new IntPtr(buffer.ToInt64() + header + 8 + i * length), (uint)length);
            rest += moved;
            int whole = (int)rest;
            rest -= whole;
            return whole;
        }

        float Report(Pad pad, IntPtr report, uint length)
        {
            uint n, finger, y;
            // pads that send one finger per report give the total in the first and 0 in the others
            if (HidP_GetUsageValue(0, 0x0D, 0, 0x54, out n, pad.Preparsed, report, length) == Ok && n > 0) fingers = n;
            long now = Stopwatch.GetTimestamp();
            bool gap = now - lastTime > Stopwatch.Frequency / 10;
            lastTime = now;
            if (gap || fingers != 2) { tracking = false; travel = 0; }
            if (fingers != 2) return 0;
            if (HidP_GetUsageValue(0, 0x0D, pad.Finger, 0x51, out finger, pad.Preparsed, report, length) != Ok) finger = 0;
            if (HidP_GetUsageValue(0, 0x01, pad.Finger, 0x31, out y, pad.Preparsed, report, length) != Ok) return 0;
            if (!tracking) { tracking = true; id = finger; lastY = y; return 0; }
            if (finger != id) return 0;
            float d = ((float)y - lastY) / pad.Range;
            lastY = y;
            travel += Math.Abs(d);
            return travel < .03f ? 0 : d * 1500; // ignore two fingers that are resting or tapping
        }

        Pad Find(IntPtr device)
        {
            Pad pad;
            if (pads.TryGetValue(device, out pad)) return pad;
            pads[device] = pad = Open(device);
            return pad;
        }

        static Pad Open(IntPtr device)
        {
            uint size = 0;
            GetRawInputDeviceInfo(device, 0x20000005, IntPtr.Zero, ref size);
            if (size == 0) return null;
            IntPtr data = Marshal.AllocHGlobal((int)size), caps = Marshal.AllocHGlobal(CapsSize * 16);
            try
            {
                ushort n = 16;
                if (GetRawInputDeviceInfo(device, 0x20000005, data, ref size) != uint.MaxValue && HidP_GetSpecificValueCaps(0, 0x01, 0, 0x31, caps, ref n, data) == Ok)
                    for (int i = 0; i < n; i++)
                    {
                        int link = Marshal.ReadInt16(caps, i * CapsSize + 6), range = Marshal.ReadInt32(caps, i * CapsSize + 44) - Marshal.ReadInt32(caps, i * CapsSize + 40);
                        if (link <= 0 || range <= 0) continue;
                        Pad pad = new Pad { Preparsed = data, Finger = (ushort)link, Range = range };
                        data = IntPtr.Zero; // now owned by the pad
                        return pad;
                    }
                return null;
            }
            finally { Marshal.FreeHGlobal(caps); if (data != IntPtr.Zero) Marshal.FreeHGlobal(data); }
        }

        /// For --bench: does this machine's touchpad parse?
        public static string Describe()
        {
            uint n = 0, entry = (uint)IntPtr.Size * 2;
            GetRawInputDeviceList(IntPtr.Zero, ref n, entry);
            IntPtr list = Marshal.AllocHGlobal((int)(n * entry)), info = Marshal.AllocHGlobal(32);
            string result = "touchpad: none";
            n = GetRawInputDeviceList(list, ref n, entry);
            for (int i = 0; n != uint.MaxValue && i < n; i++)
            {
                IntPtr device = Marshal.ReadIntPtr(list, (int)(i * entry));
                uint size = 32;
                Marshal.WriteInt32(info, 32);
                GetRawInputDeviceInfo(device, 0x2000000b, info, ref size);
                if (Marshal.ReadInt32(info, 4) != 2 || Marshal.ReadInt16(info, 20) != 0x0D || Marshal.ReadInt16(info, 22) != 5) continue;
                Pad pad = Open(device);
                result = pad == null ? "touchpad: found, but its reports cannot be read" : "touchpad: ok, finger collection " + pad.Finger + ", vertical range " + pad.Range;
                if (pad != null) Marshal.FreeHGlobal(pad.Preparsed);
            }
            Marshal.FreeHGlobal(list); Marshal.FreeHGlobal(info);
            return result;
        }
        [DllImport("user32.dll")] static extern uint GetRawInputDeviceList(IntPtr list, ref uint n, uint size);

        public void Dispose()
        {
            foreach (Pad p in pads.Values) if (p != null) Marshal.FreeHGlobal(p.Preparsed);
            pads.Clear();
            Marshal.FreeHGlobal(buffer);
        }
    }
}
