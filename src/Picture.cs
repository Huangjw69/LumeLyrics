using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;

namespace MusicBeePlugin
{
    internal sealed class Picture : IDisposable
    {
        public Bitmap Image { get; private set; }
        public Theme Palette { get; private set; }

        private Picture(Bitmap bitmap)
        {
            Image = bitmap;
            Palette = MakePalette(bitmap);
        }

        public void Dispose()
        {
            Image.Dispose();
        }

        internal const int MaxBytes = 16 * 1024 * 1024;

        internal static string LocalPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !Regex.IsMatch(path, @"^[A-Za-z]:[\\/]") || path.IndexOf(':', 2) >= 0)
                throw new ArgumentException("Expected a local absolute file path.", "path");
            // Framework may normalize DOS device names to a device path.
            if (Regex.IsMatch(path, @"[\\/](CON|PRN|AUX|NUL|COM[0-9\u00B9\u00B2\u00B3]|LPT[0-9\u00B9\u00B2\u00B3]|CONIN\$|CONOUT\$) *(\.|[\\/]|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new ArgumentException("Device paths are not supported.", "path");
            path = Path.GetFullPath(path);
            if (path[1] != ':') throw new ArgumentException("Invalid local path.", "path");
            string part = Path.GetPathRoot(path);
            if (new DriveInfo(part).DriveType == DriveType.Network)
                throw new ArgumentException("Network drives are not supported.", "path");
            foreach (string name in path.Substring(part.Length).Split('\\'))
            {
                part = Path.Combine(part, name);
                FileAttributes attributes;
                try { attributes = File.GetAttributes(part); }
                catch (FileNotFoundException) { break; }
                catch (DirectoryNotFoundException) { break; }
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new ArgumentException("Linked paths are not supported.", "path");
            }
            return path;
        }

        public static Picture Load(string path)
        {
            path = LocalPath(path);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            bool png = ext == ".png";
            if (!png && ext != ".jpg" && ext != ".jpeg")
                throw new InvalidDataException("Expected JPG or PNG.");
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                return Decode(file, png);
        }

        internal static void CheckSize(Size size)
        {
            if (size.Width <= 0 || size.Height <= 0 || size.Width > 8192 || size.Height > 8192 ||
                size.Width * size.Height > 20000000)
                throw new InvalidDataException("Image dimensions exceed limits.");
        }

        // Check the same seekable stream that GDI+ will decode, before allocating pixels.
        internal static Picture Decode(Stream file, bool png)
        {
            if (file.Length > MaxBytes) throw new InvalidDataException("Image exceeds 16 MiB.");
            Size size = ReadSize(file, png);
            CheckSize(size);
            file.Position = 0;
            using (var source = System.Drawing.Image.FromStream(file, false, true))
            {
                if (source.Size != size || source.RawFormat.Guid != (png ? ImageFormat.Png : ImageFormat.Jpeg).Guid)
                    throw new InvalidDataException("Image header mismatch.");
                if (!png) Orient(source);
                size = source.Size;
                double scale = Math.Min(1.0, 2048.0 / Math.Max(size.Width, size.Height));
                var bitmap = new Bitmap(Math.Max(1, (int)Math.Round(size.Width * scale)),
                    Math.Max(1, (int)Math.Round(size.Height * scale)), PixelFormat.Format32bppArgb);
                try
                {
                    using (var g = Graphics.FromImage(bitmap))
                    using (var attributes = new ImageAttributes())
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        attributes.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(source, new Rectangle(Point.Empty, bitmap.Size), 0, 0,
                            size.Width, size.Height, GraphicsUnit.Pixel, attributes);
                    }
                    return new Picture(bitmap);
                }
                catch
                {
                    bitmap.Dispose();
                    throw;
                }
            }
        }

        private static void Orient(Image source)
        {
            const int orientation = 0x0112;
            if (Array.IndexOf(source.PropertyIdList, orientation) < 0) return;
            var value = source.GetPropertyItem(orientation).Value;
            if (value == null || value.Length != 2) return;
            switch (BitConverter.ToUInt16(value, 0))
            {
                case 2: source.RotateFlip(RotateFlipType.RotateNoneFlipX); break;
                case 3: source.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
                case 4: source.RotateFlip(RotateFlipType.RotateNoneFlipY); break;
                case 5: source.RotateFlip(RotateFlipType.Rotate90FlipX); break;
                case 6: source.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
                case 7: source.RotateFlip(RotateFlipType.Rotate270FlipX); break;
                case 8: source.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
            }
        }

        private static int Word(BinaryReader reader)
        {
            return (reader.ReadByte() << 8) | reader.ReadByte();
        }

        private static Size ReadSize(Stream stream, bool png)
        {
            var reader = new BinaryReader(stream);
            if (png)
            {
                // PNG signature, 13-byte IHDR and big-endian dimensions.
                if (reader.ReadUInt64() != 0x0A1A0A0D474E5089UL || reader.ReadUInt32() != 0x0D000000 ||
                    reader.ReadUInt32() != 0x52444849) throw new InvalidDataException("Invalid PNG.");
                return new Size((Word(reader) << 16) | Word(reader), (Word(reader) << 16) | Word(reader));
            }
            if (Word(reader) != 0xFFD8) throw new InvalidDataException("Invalid JPEG.");
            // Skip metadata by segment length, not by searching for markers inside thumbnails.
            while (reader.ReadByte() == 0xFF)
            {
                int marker;
                do { marker = reader.ReadByte(); } while (marker == 0xFF);
                if (marker == 0 || (marker >= 0xD0 && marker <= 0xDA)) break;
                int length = Word(reader);
                if (length < 2 || length - 2 > stream.Length - stream.Position) break;
                if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                {
                    if (length < 8) break;
                    reader.ReadByte();
                    int height = Word(reader);
                    return new Size(Word(reader), height);
                }
                stream.Position += length - 2;
            }
            throw new InvalidDataException("Invalid JPEG frame.");
        }

        private static Color Tint(Color color, int floor, int range)
        {
            return Color.FromArgb(floor + color.R * range / 255, floor + color.G * range / 255,
                floor + color.B * range / 255);
        }

        private static Theme MakePalette(Bitmap bitmap)
        {
            // Vote by hue so a second colour cannot cancel out the dominant one.
            int[] votes = new int[24], red = new int[24], green = new int[24], blue = new int[24];
            int best = 0;
            int dx = (bitmap.Width + 63) / 64, dy = (bitmap.Height + 63) / 64;
            for (int y = dy / 2; y < bitmap.Height; y += dy)
            for (int x = dx / 2; x < bitmap.Width; x += dx)
            {
                Color c = bitmap.GetPixel(x, y);
                if (c.A < 32) continue;
                int low = Math.Min(c.R, Math.Min(c.G, c.B));
                int spread = Math.Max(c.R, Math.Max(c.G, c.B)) - low;
                if (spread < 20) continue;
                int bin = (int)((c.GetHue() + 7.5f) / 15) % votes.Length;
                votes[bin] += c.A;
                red[bin] += (c.R - low) * 255 * c.A / spread;
                green[bin] += (c.G - low) * 255 * c.A / spread;
                blue[bin] += (c.B - low) * 255 * c.A / spread;
                if (votes[bin] > votes[best]) best = bin;
            }
            int n = votes[best];
            Color accent = n == 0 ? Color.FromArgb(155, 182, 220) :
                Color.FromArgb(red[best] / n, green[best] / n, blue[best] / n);
            Color a = Tint(accent, 148, 107), b = Tint(accent, 215, 40);
            return new Theme
            {
                Name = "Picture", CardTop = Tint(accent, 19, 24), CardBottom = Tint(accent, 10, 12),
                Border = Color.FromArgb(80, a), SungA = a, SungB = b,
                Unsung = Tint(accent, 153, 28), NextText = Tint(accent, 175, 26),
                HeaderText = Tint(accent, 162, 35), ProgressTrack = Color.FromArgb(30, Color.White),
                ProgressFill1 = a, ProgressFill2 = b, Equalizer = a
            };
        }
    }
}
