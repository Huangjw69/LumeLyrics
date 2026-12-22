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
            Bitmap image, int pictureOpacity, int cardOpacity,
            float x = 0.5f, float y = 0.5f, float zoom = 1f, bool classic = false)
        {
            var result = new Bitmap(width, height, classic ? PixelFormat.Format32bppArgb : PixelFormat.Format32bppPArgb);
            if (cardOpacity <= 0) return result;
            try
            {
                var bounds = new Rectangle(0, 0, width, height);
                float margin = 0.7f * scale;
                var box = new RectangleF(margin, margin, width - 2 * margin, height - 2 * margin);
                if (classic)
                {
                    using (var g = Graphics.FromImage(result))
                    using (var path = Rounded(box, Theme.CardRadius * scale, true))
                        DrawClassic(g, path, bounds, scale, theme, image, pictureOpacity, Math.Min(cardOpacity, 100) / 100f);
                    return result;
                }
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
                            var source = Framing.Source(image.Size, width, height, scale, x, y, zoom);
                            using (var attrs = Alpha(Math.Min(100, pictureOpacity) * 0.0038f))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.DrawImage(image, bounds, source.X, source.Y,
                                    source.Width, source.Height, GraphicsUnit.Pixel, attrs);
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

        private static Color Fade(Color color, float alpha)
        {
            return Color.FromArgb((int)Math.Round(color.A * alpha), color);
        }

        // v1.3.5 fades each layer separately and paints the ribbon over the outline.
        private static void DrawClassic(Graphics g, GraphicsPath card, Rectangle bounds, float scale,
            Theme theme, Bitmap image, int pictureOpacity, float alpha)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            var end = new Point(bounds.Width, bounds.Height);
            using (var bg = new LinearGradientBrush(Point.Empty, end,
                       Fade(theme.CardTop, alpha), Fade(theme.CardBottom, alpha)))
                g.FillPath(bg, card);

            if (image != null)
            {
                var state = g.Save();
                g.SetClip(card, CombineMode.Intersect);
                float aspect = (float)bounds.Width / bounds.Height;
                float w = image.Width, h = image.Height;
                if (w / h > aspect) w = h * aspect;
                else h = w / aspect;
                using (var attrs = new ImageAttributes())
                {
                    float strength = Math.Max(0, Math.Min(100, pictureOpacity)) / 100f;
                    attrs.SetColorMatrix(new ColorMatrix { Matrix33 = strength * alpha });
                    g.DrawImage(image, bounds, (image.Width - w) / 2f, (image.Height - h) / 2f,
                        w, h, GraphicsUnit.Pixel, attrs);
                }
                int va = (int)Math.Round(160 * alpha);
                using (var veil = new LinearGradientBrush(Point.Empty, end,
                           Color.FromArgb(va, theme.CardTop), Color.FromArgb(va, theme.CardBottom)))
                    g.FillRectangle(veil, bounds);
                g.Restore(state);
            }

            using (var pen = new Pen(Fade(theme.Border, alpha), 1.4f * scale)) g.DrawPath(pen, card);
            if (theme.TopStripe != null && theme.TopStripe.Length > 0)
            {
                var state = g.Save();
                g.SetClip(card, CombineMode.Intersect);
                float segment = (float)bounds.Width / theme.TopStripe.Length;
                for (int i = 0; i < theme.TopStripe.Length; i++)
                    using (var brush = new SolidBrush(Fade(theme.TopStripe[i], alpha)))
                        g.FillRectangle(brush, i * segment, 0, segment + 0.6f, 3f * scale);
                g.Restore(state);
            }
        }

        private static ImageAttributes Alpha(float amount)
        {
            var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = amount });
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            return attributes;
        }

        private static GraphicsPath Rounded(RectangleF r, float radius, bool classic = false)
        {
            var path = new GraphicsPath();
            float d = classic ? 2 * radius : Math.Min(2 * radius, Math.Min(r.Width, r.Height));
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
