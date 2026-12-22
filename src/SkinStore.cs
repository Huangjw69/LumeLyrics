using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace MusicBeePlugin
{
    internal sealed class Skin
    {
        public string FileName, Name;
        public int Palette;
        public float X, Y, Zoom;
        public int Opacity;
        public bool AutoColor, HasImage, Classic;
        internal string PackagePath;

        public Picture LoadPicture() { return HasImage ? SkinStore.ReadPicture(PackagePath) : null; }
        public override string ToString() { return Name; }
    }

    internal static class SkinStore
    {
        private const int MaxManifest = 4096;
        private const int MaxPackage = 17 * 1024 * 1024;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static string Folder
        {
            get
            {
                string location = typeof(SkinStore).Assembly.Location;
                string plugins = string.IsNullOrEmpty(location)
                    ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins")
                    : Path.GetDirectoryName(location);
                return Path.Combine(plugins, "LumeLyrics", "Skins");
            }
        }

        public static List<Skin> Scan(string folder)
        {
            var result = new List<Skin>();
            folder = Picture.LocalPath(folder);
            if (!Directory.Exists(folder)) return result;
            string[] files = Directory.GetFiles(folder, "*.lumeskin");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string path in files)
            {
                if (!IsSkin(path)) continue;
                try { result.Add(ReadManifest(path)); }
                catch (InvalidDataException) { }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
            }
            return result;
        }

        private static bool IsSkin(string path)
        {
            return string.Equals(Path.GetExtension(path), ".lumeskin", StringComparison.OrdinalIgnoreCase);
        }

        private static void Require(bool valid)
        {
            if (!valid) throw new InvalidDataException("Invalid skin package or settings.");
        }

        private static void Validate(string name, int palette, float x, float y, float zoom, int opacity)
        {
            Require(!string.IsNullOrWhiteSpace(name) && name.Length <= 80 && palette >= 0 && palette < Theme.Names.Length &&
                x >= 0 && x <= 1 && y >= 0 && y <= 1 && zoom >= 1 && zoom <= 8 &&
                opacity >= 0 && opacity <= 100);
            foreach (char c in name) Require(!char.IsControl(c) && c != '\u2028' && c != '\u2029');
        }

        private static int Integer(Dictionary<string, string> items, string key)
        {
            string text;
            int value;
            if (!items.TryGetValue(key, out text) || !int.TryParse(text, NumberStyles.None, Invariant, out value))
                throw new InvalidDataException(key);
            return value;
        }

        private static float Number(Dictionary<string, string> items, string key)
        {
            string text;
            float value;
            if (!items.TryGetValue(key, out text) || !float.TryParse(text, NumberStyles.Float, Invariant, out value))
                throw new InvalidDataException(key);
            return value;
        }

        private static Skin ReadManifest(string path)
        {
            bool png, hasImage;
            byte[] bytes = ReadEntry(path, false, out png, out hasImage);
            string text = Utf8.GetString(bytes);
            if (text.StartsWith("\uFEFF", StringComparison.Ordinal)) text = text.Substring(1);
            Require(text.IndexOf('\0') < 0);
            var items = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    int split = line.IndexOf('=');
                    Require(split > 0);
                    string key = line.Substring(0, split);
                    Require(!items.ContainsKey(key));
                    items.Add(key, line.Substring(split + 1));
                }
            }
            string version, auto, style = "Photo";
            Require(items.TryGetValue("Version", out version) && items.ContainsKey("Name"));
            if (version == "1") Require(items.Count == 8);
            else Require(version == "2" && items.Count == 9 && items.TryGetValue("Style", out style) &&
                (style == "Plain" || style == "Classic" || style == "Photo"));
            Require(hasImage == (style != "Plain"));
            Require(items.TryGetValue("AutoColor", out auto) && (auto == "0" || auto == "1"));
            var skin = new Skin {
                PackagePath = path, FileName = Path.GetFileName(path), Name = items["Name"],
                HasImage = hasImage, Classic = style != "Photo",
                Palette = Integer(items, "Palette"), AutoColor = auto == "1", Opacity = Integer(items, "Opacity"),
                X = Number(items, "X"), Y = Number(items, "Y"), Zoom = Number(items, "Zoom")
            };
            Validate(skin.Name, skin.Palette, skin.X, skin.Y, skin.Zoom, skin.Opacity);
            if (version == "1") Require(skin.Palette <= 6);
            if (skin.Classic)
            {
                Require(!skin.AutoColor && skin.X == .5f && skin.Y == .5f && skin.Zoom == 1);
                Require(hasImage ? skin.Palette == 7 && skin.Opacity == 55 : skin.Opacity == 0);
            }
            return skin;
        }

        internal static Picture ReadPicture(string path)
        {
            bool png, hasImage;
            byte[] bytes = ReadEntry(path, true, out png, out hasImage);
            using (var stream = new MemoryStream(bytes, false)) return Picture.Decode(stream, png);
        }

        private static byte[] ReadEntry(string path, bool background, out bool png, out bool hasImage)
        {
            using (var file = File.OpenRead(Picture.LocalPath(path)))
            {
                Require(file.Length <= MaxPackage);
                using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
                {
                    var ini = zip.GetEntry("skin.ini");
                    var image = zip.GetEntry("background.png");
                    png = image != null;
                    if (!png) image = zip.GetEntry("background.jpg");
                    hasImage = image != null;
                    Require(zip.Entries.Count == (hasImage ? 2 : 1) && (!background || hasImage));
                    Require(ini != null && ini.Length > 0 && ini.Length <= MaxManifest &&
                        ini.CompressedLength > 0 && ini.CompressedLength <= MaxManifest * 2);
                    if (hasImage) Require(image.Length > 0 && image.Length <= Picture.MaxBytes &&
                        image.CompressedLength > 0 && image.CompressedLength <= MaxPackage);
                    var entry = background ? image : ini;
                    // Do not trust the central directory to bound the inflater's actual output.
                    byte[] bytes = new byte[(int)entry.Length];
                    using (var stream = entry.Open())
                    {
                        int offset = 0;
                        while (offset < bytes.Length)
                        {
                            int count = stream.Read(bytes, offset, bytes.Length - offset);
                            Require(count > 0);
                            offset += count;
                        }
                        Require(stream.ReadByte() == -1);
                    }
                    return bytes;
                }
            }
        }

        public static Skin Save(string path, string name, Bitmap image, int palette, bool autoColor,
            float x, float y, float zoom, int opacity)
        {
            path = Picture.LocalPath(path);
            Require(IsSkin(path));
            Validate(name, palette, x, y, zoom, opacity);
            if (image == null) throw new ArgumentNullException("image");
            Picture.CheckSize(image.Size);
            byte[] ini = Utf8.GetBytes(string.Format(Invariant,
                (palette <= 6 ? "Version=1\n" : "Version=2\nStyle=Photo\n") +
                "Name={0}\nPalette={1}\nAutoColor={2}\nX={3:R}\nY={4:R}\nZoom={5:R}\nOpacity={6}\n",
                name, palette, autoColor ? 1 : 0, x, y, zoom, opacity));
            Require(ini.Length <= MaxManifest);

            string dir = Path.GetDirectoryName(path);
            Directory.CreateDirectory(dir);
            string temp = Path.Combine(dir, Path.GetRandomFileName());
            bool owned = false;
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    owned = true;
                    using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
                    {
                        using (var output = zip.CreateEntry("skin.ini").Open()) output.Write(ini, 0, ini.Length);
                        // Draw pixels only; never serialize properties from the original image.
                        using (var clean = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb))
                        using (var data = new MemoryStream())
                        {
                            using (var g = Graphics.FromImage(clean))
                            {
                                g.CompositingMode = CompositingMode.SourceCopy;
                                g.DrawImageUnscaled(image, 0, 0);
                            }
                            clean.Save(data, ImageFormat.Png);
                            Require(data.Length <= Picture.MaxBytes);
                            using (var output = zip.CreateEntry("background.png", CompressionLevel.NoCompression).Open())
                                data.WriteTo(output);
                        }
                    }
                }
                Skin skin = ReadManifest(temp);
                skin.PackagePath = path;
                skin.FileName = Path.GetFileName(path);
                File.Move(temp, path);
                owned = false;
                return skin;
            }
            finally { if (owned) File.Delete(temp); }
        }
    }
}
