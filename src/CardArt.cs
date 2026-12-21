using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MusicBeePlugin
{
    // Shared by the settings preview and the overlay. The caller owns the returned bitmap.
    internal static class CardArt
    {
        public static Bitmap Build(int width, int height, float scale, Theme theme,
            Bitmap image, int pictureOpacity, int cardOpacity)
        {
            var result = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            if (cardOpacity <= 0) return result;
            try
            {
                var bounds = new Rectangle(0, 0, width, height);
                float margin = 0.7f * scale;
                var box = new RectangleF(margin, margin, width - 2 * margin, height - 2 * margin);
                using (var layer = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
                using (var card = Rounded(box, Theme.CardRadius * scale))
                {
                    using (var g = Graphics.FromImage(layer))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var bg = new LinearGradientBrush(Point.Empty, new Point(width, height),
                                   Color.FromArgb(255, theme.CardTop), Color.FromArgb(255, theme.CardBottom)))
                            g.FillPath(bg, card);
                        g.SetClip(card);
                        if (image != null && pictureOpacity > 0)
                        {
                            // Cover, do not stretch. Keep a dark base even at maximum strength.
                            float zoom = Math.Max((float)width / image.Width, (float)height / image.Height);
                            float w = width / zoom, h = height / zoom;
                            using (var attrs = Alpha(Math.Min(100, pictureOpacity) * 0.0038f))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.DrawImage(image, bounds, (image.Width - w) / 2, (image.Height - h) / 2,
                                    w, h, GraphicsUnit.Pixel, attrs);
                            }
                        }
                        if (theme.TopStripe != null && theme.TopStripe.Length > 0)
                        {
                            float segment = (float)width / theme.TopStripe.Length;
                            for (int i = 0; i < theme.TopStripe.Length; i++)
                                using (var b = new SolidBrush(theme.TopStripe[i]))
                                    g.FillRectangle(b, i * segment, 0, segment + 0.6f, 3f * scale);
                        }
                        g.ResetClip();
                        using (var pen = new Pen(theme.Border, 1.4f * scale)) g.DrawPath(pen, card);
                    }
                    // Apply opacity once, not separately to each overlapping layer.
                    using (var g = Graphics.FromImage(result))
                    using (var attrs = Alpha(Math.Min(cardOpacity, 100) / 100f))
                        g.DrawImage(layer, bounds, 0, 0, width, height, GraphicsUnit.Pixel, attrs);
                }
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        private static ImageAttributes Alpha(float amount)
        {
            var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = amount });
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            return attributes;
        }

        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(2 * radius, Math.Min(r.Width, r.Height));
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
