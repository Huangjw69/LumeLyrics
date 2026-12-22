using System;
using System.Drawing;

namespace MusicBeePlugin
{
    internal static class Framing
    {
        internal static float Focus(float value)
        {
            return float.IsNaN(value) ? 0.5f : Math.Max(0f, Math.Min(1f, value));
        }

        internal static float Magnification(float value)
        {
            return float.IsNaN(value) ? 1f : Math.Max(1f, Math.Min(8f, value));
        }

        public static RectangleF Source(Size image, int width, int height, float scale,
            float x, float y, float zoom)
        {
            if (image.Width <= 0 || image.Height <= 0 || width <= 0 || height <= 0)
                return RectangleF.Empty;
            if (!(scale > 0) || float.IsInfinity(scale)) scale = 1;

            // Lock sampling to the reference card. Only zoom in further if a side runs out.
            double unit = Math.Min(image.Width / 420.0, image.Height / 84.0) / scale / Magnification(zoom);
            unit = Math.Min(unit, Math.Min((double)image.Width / width, (double)image.Height / height));
            float w = (float)(width * unit), h = (float)(height * unit);
            float left = Math.Max(0, Math.Min(image.Width - w, Focus(x) * image.Width - w / 2));
            float top = Math.Max(0, Math.Min(image.Height - h, Focus(y) * image.Height - h / 2));
            return new RectangleF(left, top, w, h);
        }
    }
}
