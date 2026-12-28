using System;
using System.Collections.Generic;

namespace MeoCursor
{
    /// Tells when a program is in "autoscroll": middle click, a round marker appears, and the page scrolls towards the pointer.
    /// Windows does not announce it, but the program swaps in a pointer of its own right after the click and puts the old one back at the end.
    sealed class PanWatch
    {
        readonly HashSet<IntPtr> ordinary;
        IntPtr last, before;
        double pressed = -9;
        int wasDown;
        public bool On;

        public PanWatch(IEnumerable<IntPtr> ordinaryShapes) { ordinary = new HashSet<IntPtr>(ordinaryShapes) { IntPtr.Zero }; }

        public bool Update(double now, IntPtr shape, int down, int clicks)
        {
            int press = clicks | (down & ~wasDown);
            wasDown = down;
            bool own = !ordinary.Contains(shape) && shape != before;
            if (On)
            {
                // a click ends it; the click that began it may be reported twice, a frame apart
                if (!own || (press != 0 && now - pressed > .15)) { On = false; pressed = -9; }
            }
            else
            {
                if ((press & Cat.Middle) != 0 && now - pressed > .15) { pressed = now; before = last; own = !ordinary.Contains(shape) && shape != before; }
                if (now - pressed < .5 && own) On = true;
            }
            last = shape;
            return On;
        }
    }
}
