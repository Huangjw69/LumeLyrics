using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MusicBeePlugin
{
    // MusicBee owns the process. Only change the calling thread while creating our windows.
    internal sealed class DpiScope : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        private readonly IntPtr _previous;

        public DpiScope()
        {
            try
            {
                _previous = SetThreadDpiAwarenessContext(new IntPtr(-4)); // per-monitor v2
                if (_previous == IntPtr.Zero)
                    _previous = SetThreadDpiAwarenessContext(new IntPtr(-3)); // Windows 10 1607
            }
            catch (EntryPointNotFoundException) { } // Older Windows: retain host scaling.
        }

        public void Dispose()
        {
            if (_previous != IntPtr.Zero) SetThreadDpiAwarenessContext(_previous);
        }
    }

    internal static class Display
    {
        public const int DpiChanged = 0x02E0;

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        public static int WindowDpi(Control window)
        {
            try
            {
                int dpi = (int)GetDpiForWindow(window.Handle);
                if (dpi > 0) return dpi;
            }
            catch (EntryPointNotFoundException) { }
            using (var g = window.CreateGraphics()) return (int)Math.Round(g.DpiY);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        public static Rectangle SuggestedBounds(IntPtr ptr)
        {
            var r = (RECT)Marshal.PtrToStructure(ptr, typeof(RECT));
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }

        public static int Pixels(int logical, int dpi)
        {
            return (int)Math.Round(logical * dpi / 96.0);
        }

        private static int Fit(int value, int min, int max, int snap)
        {
            if (max <= min || value <= min) return min;
            if (value >= max) return max;
            long left = (long)value - min, right = (long)max - value;
            if (left <= snap && left <= right) return min;
            if (right <= snap) return max;
            return value;
        }

        public static Point Constrain(Point location, Size size, Rectangle area, int snap)
        {
            return new Point(Fit(location.X, area.Left, area.Right - size.Width, snap),
                             Fit(location.Y, area.Top, area.Bottom - size.Height, snap));
        }

        public static Point DragLocation(Point cursor, PointF grip, Size size, Rectangle area, int dpi)
        {
            // Keep the same relative grab point even if the card resizes mid-drag.
            var p = new Point(cursor.X - (int)Math.Round(grip.X * size.Width),
                              cursor.Y - (int)Math.Round(grip.Y * size.Height));
            return Constrain(p, size, area, Pixels(12, dpi));
        }
    }
}
