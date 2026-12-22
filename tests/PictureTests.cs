using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace MusicBeePlugin
{
    internal static class PictureTests
    {
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        private static void Reject(string path, Type expected)
        {
            try { using (Picture.Load(path)) { } }
            catch (Exception e)
            {
                if (expected.IsInstanceOfType(e)) return;
                throw;
            }
            throw new Exception("Unexpectedly accepted " + path);
        }

        private static void Save(string path, int width, int height, Color color, ImageFormat format)
        {
            using (var bitmap = new Bitmap(width, height))
            {
                using (var g = Graphics.FromImage(bitmap)) g.Clear(color);
                bitmap.Save(path, format);
            }
        }

        public static void Run()
        {
            Check(Theme.Names.Length == 8 && Theme.Get(-1) == Theme.DeepSeek && Theme.Get(8) == Theme.DeepSeek, "Theme indices");
            Check(Theme.Get(7) == Theme.MyGoMujica && Theme.Get(3) == Theme.MyGo, "Duet must not replace MyGO");
            for (int i = 0; i < Theme.Names.Length; i++) Check(Theme.Get(i).Name == Theme.Names[i], "Theme name");
            Color original = Theme.DeepSeek.SungA;
            string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                string png = Path.Combine(dir, "test.PNG"), jpg = Path.Combine(dir, "test.jpeg");
                Reject("relative.png", typeof(ArgumentException));
                Reject(@"C:relative.png", typeof(ArgumentException));
                Reject(@"\\server\share\file.jpg", typeof(ArgumentException));
                Reject(@"\\?\C:\file.png", typeof(ArgumentException));
                Reject(@"\\.\device.jpg", typeof(ArgumentException));
                Reject(Path.Combine(dir, "NUL.png"), typeof(ArgumentException));
                Reject(png + ":stream.png", typeof(ArgumentException));
                Reject(png + ".gif", typeof(InvalidDataException));

                Save(jpg, 4096, 32, Color.Red, ImageFormat.Jpeg);
                byte[] before = File.ReadAllBytes(jpg);
                DateTime stamp = File.GetLastWriteTimeUtc(jpg);
                File.SetAttributes(jpg, FileAttributes.ReadOnly);
                try
                {
                    using (var p = Picture.Load(jpg))
                    using (File.Open(jpg, FileMode.Open, FileAccess.Read, FileShare.None))
                    {
                        Check(p.Image.Size == new Size(2048, 16) && p.Image.GetPixel(5, 5).R > 240, "Detached JPEG");
                        Check(p.Palette.SungA.R > p.Palette.SungA.B && p.Palette.SungA.B > 120 && p.Palette.CardTop.R < 60, "Red contrast");
                        for (int i = 0; i < Theme.Names.Length; i++) Check(p.Palette != Theme.Get(i), "Shared theme");
                    }
                }
                finally { File.SetAttributes(jpg, FileAttributes.Normal); }
                Check(stamp == File.GetLastWriteTimeUtc(jpg) && Convert.ToBase64String(before) == Convert.ToBase64String(File.ReadAllBytes(jpg)), "Original modified");

                // Insert a minimal little-endian EXIF orientation=6 into a generated JPEG.
                byte[] exif = { 255,225,0,34,69,120,105,102,0,0,73,73,42,0,8,0,0,0,
                                1,0,18,1,3,0,1,0,0,0,6,0,0,0,0,0,0,0 };
                using (var stream = File.Create(jpg))
                {
                    stream.Write(before, 0, 2);
                    stream.Write(exif, 0, exif.Length);
                    stream.Write(before, 2, before.Length - 2);
                }
                using (var rotated = Picture.Load(jpg))
                    Check(rotated.Image.Size == new Size(16, 2048), "EXIF orientation");

                using (var bitmap = new Bitmap(64, 4096))
                {
                    using (var g = Graphics.FromImage(bitmap))
                    {
                        g.Clear(Color.FromArgb(0, Color.Red));
                        g.FillRectangle(Brushes.Blue, 0, 0, 64, 512);
                    }
                    bitmap.Save(png, ImageFormat.Png);
                }
                using (var p = Picture.Load(png))
                using (File.Open(png, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(p.Image.Size == new Size(32, 2048) && p.Image.GetPixel(5, 1000).A == 0, "PNG alpha");
                    Check(p.Palette.SungA.B > p.Palette.SungA.R, "Blue sample");
                }
                Save(png, 1, 1, Color.Gray, ImageFormat.Png);
                Color fallback;
                using (var p = Picture.Load(png)) fallback = p.Palette.SungA;
                Save(png, 2, 2, Color.Transparent, ImageFormat.Png);
                using (var p = Picture.Load(png)) Check(fallback == p.Palette.SungA && fallback.GetBrightness() > 0.6f, "Fallback");
                Check(Theme.DeepSeek.SungA == original, "Theme mutated");

                File.WriteAllBytes(png, before);
                Reject(png, typeof(InvalidDataException));
                File.WriteAllBytes(jpg, new byte[] { 255, 216, 255, 225, 255, 255 });
                Reject(jpg, typeof(InvalidDataException));
                Save(jpg, 8193, 1, Color.Black, ImageFormat.Jpeg);
                Reject(jpg, typeof(InvalidDataException));
                Save(png, 1, 8193, Color.Black, ImageFormat.Png);
                Reject(png, typeof(InvalidDataException));
                // Header alone must trip the pixel cap without decoding a large bitmap.
                byte[] data = File.ReadAllBytes(png);
                data[18] = data[22] = 0x13;
                data[19] = data[23] = 0x88;
                File.WriteAllBytes(png, data);
                Reject(png, typeof(InvalidDataException));
                Save(png, 1, 1, Color.Blue, ImageFormat.Png);
                using (var file = File.OpenWrite(png)) file.SetLength(16 * 1024 * 1024 + 1);
                Reject(png, typeof(InvalidDataException));
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
