using System;
using System.Drawing;

namespace MusicBeePlugin
{
    internal static class FramingTests
    {
        private static void Check(string name, RectangleF actual, float x, float y, float w, float h)
        {
            if (!(Math.Abs(actual.X - x) < .001 && Math.Abs(actual.Y - y) < .001 &&
                  Math.Abs(actual.Width - w) < .001 && Math.Abs(actual.Height - h) < .001))
                throw new Exception(name + ": " + actual);
        }

        public static void Run()
        {
            var image = new Size(840, 630);
            Check("reference", Framing.Source(image, 420, 84, 1, .5f, .5f, 1), 0, 231, 840, 168);
            Check("short", Framing.Source(image, 300, 84, 1, .5f, .5f, 1), 120, 231, 600, 168);
            Check("taller", Framing.Source(image, 300, 120, 1, .5f, .5f, 1), 120, 195, 600, 240);
            Check("wide limit", Framing.Source(image, 630, 84, 1, .5f, .5f, 1), 0, 259, 840, 112);
            Check("height limit", Framing.Source(image, 300, 450, 1, .5f, .5f, 1), 210, 0, 420, 630);
            Check("panorama", Framing.Source(new Size(1200, 84), 420, 84, 1, .5f, .5f, 1), 390, 0, 420, 84);
            Check("zoom before fit", Framing.Source(image, 600, 100, 1, .5f, .5f, 2), 120, 265, 600, 100);
            Check("off center", Framing.Source(image, 300, 84, 1, .25f, .75f, 2), 60, 430.5f, 300, 84);
            Check("150% DPI", Framing.Source(image, 450, 126, 1.5f, .25f, .75f, 2), 60, 430.5f, 300, 84);
            Check("top left", Framing.Source(image, 420, 84, 1, .01f, .01f, 2), 0, 0, 420, 84);
            Check("bottom right", Framing.Source(image, 420, 84, 1, 1, 1, 2), 420, 546, 420, 84);
            Check("limits", Framing.Source(image, 420, 84, 0, -2, 3, 42), 0, 609, 105, 21);
            Check("NaN", Framing.Source(image, 420, 84, float.NaN, float.NaN, float.NaN, float.NaN), 0, 231, 840, 168);
            Check("infinite", Framing.Source(image, 420, 84, float.PositiveInfinity, 0, 0, -1), 0, 0, 840, 168);
            Check("empty", Framing.Source(Size.Empty, 420, 84, 1, 0, 0, 1), 0, 0, 0, 0);
            Check("invalid target", Framing.Source(image, -1, 84, 1, 0, 0, 1), 0, 0, 0, 0);

            for (int i = 1; i <= 100; i++)
            {
                int width = 97 * i, height = 103 - i;
                var r = Framing.Source(image, width, height, 1.25f, i / 100f, 1 - i / 100f, i / 12f);
                if (!(r.Left >= 0 && r.Top >= 0 && r.Right <= image.Width + .001 &&
                      r.Bottom <= image.Height + .001 && r.Width > 0 && r.Height > 0 &&
                      Math.Abs(r.Width / width - r.Height / height) < .00001))
                    throw new Exception("Bounds or aspect ratio at " + i + ": " + r);
            }
        }
    }
}
