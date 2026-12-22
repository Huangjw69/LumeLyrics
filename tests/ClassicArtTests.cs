using System;
using System.Drawing;

namespace MusicBeePlugin
{
    internal static class ClassicArtTests
    {
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Classic art: " + message);
        }

        public static void Run()
        {
            foreach (int index in new[] { 0, 1 })
            {
                var theme = Theme.Get(index);
                using (var full = CardArt.Build(320, 80, 1, theme, null, 0, 100, classic: true))
                using (var half = CardArt.Build(320, 80, 1, theme, null, 0, 50, classic: true))
                {
                    var left = full.GetPixel(32, 40);
                    var right = full.GetPixel(288, 40);
                    Check(left.B > right.B && left.R > right.R, theme.Name + " gradient");
                    Check(left.A >= theme.CardBottom.A && left.A <= theme.CardTop.A, theme.Name + " base alpha");
                    Check(Math.Abs(half.GetPixel(160, 40).A - 124) <= 1, theme.Name + " faded base");
                    Check(full.GetPixel(160, 1).B > full.GetPixel(160, 8).B, theme.Name + " border");
                    Check(full.GetPixel(0, 0).A == 0, theme.Name + " corner");
                }
            }
            CheckCover(true);
            CheckCover(false);
        }

        private static void CheckCover(bool wide)
        {
            var theme = Theme.Get(7);
            using (var image = new Bitmap(wide ? 640 : 320, wide ? 80 : 160))
            {
                // The centered 320 x 80 crop has a white middle half and black outer quarters.
                using (var g = Graphics.FromImage(image))
                {
                    g.Clear(Color.Black);
                    g.FillRectangle(Brushes.White, wide ? new Rectangle(240, 0, 160, 80) : new Rectangle(0, 60, 320, 40));
                }
                using (var full = CardArt.Build(320, 80, 1, theme, image, 55, 100, 0, 1, 4, true))
                using (var half = CardArt.Build(320, 80, 1, theme, image, 55, 50, classic: true))
                using (var zero = CardArt.Build(320, 80, 1, theme, image, 55, 0, classic: true))
                using (var black = CardArt.Build(320, 80, 1, theme, image, 0, 100, classic: true))
                {
                    Check(zero.GetPixel(160, 40).A == 0 && zero.GetPixel(80, 1).A == 0, "zero opacity");
                    Check(full.GetPixel(0, 0).A == 0, "picture clip");
                    Check(full.GetPixel(80, 1).ToArgb() == Color.FromArgb(118, 210, 240).ToArgb(), "blue ribbon");
                    Check(full.GetPixel(240, 1).ToArgb() == Color.FromArgb(216, 74, 102).ToArgb(), "red ribbon");
                    // Source-over with base 124, picture 0.275 and veil 80/255.
                    Check(Math.Abs(half.GetPixel(160, 40).A - 190) <= 2, "layer opacity");
                    foreach (int offset in new[] { -2, -1, 1, 2 })
                    {
                        int x = wide ? 160 + offset * 48 : 160;
                        int y = wide ? 40 : 40 + offset * 12;
                        int source = Math.Abs(offset) == 1 ? 255 : 0;
                        int baseline = black.GetPixel(x, y).R;
                        double expected = (source - baseline) * 0.55 * (255 - 160) / 255;
                        int delta = full.GetPixel(x, y).R - baseline;
                        Check(Math.Abs(delta - expected) <= 3, "centered cover and veil at " + x + "," + y);
                    }
                }
            }
        }
    }
}
