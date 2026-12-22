using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace MusicBeePlugin
{
    internal static class SkinStoreTests
    {
        private const string Ini = "Version=1\nName=山水\nPalette=0\nAutoColor=0\nX=0\nY=1\nZoom=8\nOpacity=100\n";

        private const string Plain = "Version=2\nStyle=Plain\nName=素色\nPalette=2\nAutoColor=0\nX=0.5\nY=0.5\nZoom=1\nOpacity=0\n";
        private const string Classic = "Version=2\nStyle=Classic\nName=旧版\nPalette=7\nAutoColor=0\nX=0.5\nY=0.5\nZoom=1\nOpacity=55\n";

        private static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        private static void Reject<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new Exception("Expected " + typeof(T).Name);
        }

        private static void Package(string path, string ini, string entry, byte[] bytes)
        {
            using (var file = File.Create(path))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                byte[] text = Encoding.UTF8.GetBytes(ini);
                using (var output = zip.CreateEntry("skin.ini").Open()) output.Write(text, 0, text.Length);
                if (entry != null)
                    using (var output = zip.CreateEntry(entry).Open()) output.Write(bytes, 0, bytes.Length);
            }
        }

        private static void CheckSaved(string path, bool v2)
        {
            using (var file = File.OpenRead(path))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
            using (var reader = new StreamReader(zip.GetEntry("skin.ini").Open()))
            {
                string[] lines = reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                Check(zip.Entries.Count == 2 && zip.GetEntry("background.png") != null, "Saved image package");
                Check(lines.Length == (v2 ? 9 : 8) && Array.IndexOf(lines, v2 ? "Version=2" : "Version=1") >= 0 &&
                    (Array.IndexOf(lines, "Style=Photo") >= 0) == v2, "Saved manifest version and keys");
            }
        }

        private static void CheckStyles(string dir, byte[] jpeg)
        {
            string path = Path.Combine(dir, "original.lumeskin");
            string moved = Path.Combine(dir, "改名.lumeskin");
            Package(path, Plain, null, null);
            File.Move(path, moved);
            Skin plain = SkinStore.Scan(dir)[0];
            Check(!plain.HasImage && plain.Classic && plain.Palette == 2 && plain.Opacity == 0 &&
                plain.FileName == "改名.lumeskin" && plain.LoadPicture() == null, "Plain without image");
            File.Delete(moved);

            Package(path, Classic, "background.jpg", jpeg);
            File.Move(path, moved);
            Skin classic = SkinStore.Scan(dir)[0];
            Check(classic.HasImage && classic.Classic && classic.Palette == 7 && classic.Opacity == 55, "Classic settings");
            using (var picture = classic.LoadPicture())
            {
                File.Delete(moved);
                Check(picture.Image.Width == 20, "Detached Classic JPEG");
            }

            using (var bitmap = new Bitmap(3, 5))
            {
                bitmap.SetPixel(1, 2, Color.Blue);
                Reject<InvalidDataException>(() => SkinStore.Save(path, "无效", bitmap, Theme.Names.Length, false, 0, 0, 1, 0));
                Skin saved = SkinStore.Save(path, "自选", bitmap, 7, true, .25f, .75f, 3, 42);
                Check(saved.HasImage && !saved.Classic, "Saved Photo flags");
            }
            CheckSaved(path, true);
            File.Move(path, moved);
            Skin photo = SkinStore.Scan(dir)[0];
            Check(photo.HasImage && !photo.Classic && photo.Name == "自选" && photo.Palette == 7 && photo.AutoColor &&
                photo.X == .25f && photo.Y == .75f && photo.Zoom == 3 && photo.Opacity == 42, "Portable Photo");
            using (var picture = photo.LoadPicture())
            {
                File.Delete(moved);
                Check(picture.Image.GetPixel(1, 2).ToArgb() == Color.Blue.ToArgb(), "Detached Photo pixels");
            }

            string ordinary = Ini.Replace("Version=1", "Version=2\nStyle=Photo");
            Package(path, ordinary, "background.jpg", jpeg);
            Check(SkinStore.Scan(dir)[0].Palette == 0, "Photo accepts old palettes");
            foreach (string bad in new[] { Ini, ordinary, Classic, Plain + "Extra=1", Plain.Replace("Style", "Other"),
                Plain.Replace("Plain", "plain"), Plain.Replace("Opacity=0", "Opacity=1"), Plain.Replace("Palette=2", "Palette=8") })
            {
                Package(path, bad, null, null);
                Check(SkinStore.Scan(dir).Count == 0, "Invalid one-entry skin: " + bad);
            }
            foreach (string bad in new[] { Plain, Classic.Replace("Palette=7", "Palette=6"), Classic.Replace("55", "54"),
                Classic.Replace("Classic", "Unknown"), ordinary.Replace("Palette=0", "Palette=8"), Ini + "Style=Photo\n",
                ordinary + "Style=Photo\n", ordinary.Replace("Version=2", "Version=3") })
            {
                Package(path, bad, "background.jpg", jpeg);
                Check(SkinStore.Scan(dir).Count == 0, "Invalid image skin: " + bad);
            }
            foreach (string ini in new[] { Plain, Classic })
                foreach (string bad in new[] { ini.Replace("AutoColor=0", "AutoColor=1"), ini.Replace("X=0.5", "X=0"),
                    ini.Replace("Y=0.5", "Y=1"), ini.Replace("Zoom=1", "Zoom=2") })
                {
                    Package(path, bad, ini == Plain ? null : "background.jpg", jpeg);
                    Check(SkinStore.Scan(dir).Count == 0, "Invalid fixed style settings: " + bad);
                }
            File.Delete(path);
        }

        public static void Run()
        {
            string root = Directory.CreateDirectory(Path.Combine("build", Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                string dir = Path.Combine(root, "移动后");
                Check(SkinStore.Scan(root).Count == 0 && SkinStore.Scan(dir).Count == 0, "Empty or absent folder");
                Reject<ArgumentException>(() => SkinStore.Scan("relative"));
                Reject<ArgumentException>(() => SkinStore.Scan(@"\\server\share"));
                string path = Path.Combine(root, "Z.lumeskin");
                byte[] jpeg;
                using (var bitmap = new Bitmap(20, 10))
                using (var buffer = new MemoryStream())
                {
                    using (var g = Graphics.FromImage(bitmap)) g.Clear(Color.Red);
                    bitmap.Save(buffer, ImageFormat.Jpeg);
                    jpeg = buffer.ToArray();
                    Reject<InvalidDataException>(() => SkinStore.Save(path, "a\nb", bitmap, 1, false, 0, 0, 1, 0));
                    Reject<InvalidDataException>(() => SkinStore.Save(path, "a", bitmap, 1, false, float.NaN, 0, 1, 0));
                    Skin saved = SkinStore.Save(path, "晚霞", bitmap, 6, true, .125f, .75f, 2.5f, 61);
                    Check(saved.FileName == "Z.lumeskin" && saved.ToString() == "晚霞", "Saved metadata");
                    Reject<IOException>(() => SkinStore.Save(path, "覆盖", bitmap, 0, false, 0, 1, 1, 0));
                    Check(Directory.GetFiles(root).Length == 1, "Partial file left behind");
                }
                CheckSaved(path, false);
                Directory.CreateDirectory(dir);
                string moved = Path.Combine(dir, "z.lumeskin");
                File.Move(path, moved);
                string other = Path.Combine(dir, "a.lumeskin");
                Package(other, Ini, "background.jpg", jpeg);
                var list = SkinStore.Scan(dir);
                Check(list.Count == 2 && list[0].FileName == "a.lumeskin" && !list[0].AutoColor, "Sorted JPEG");
                using (var picture = list[0].LoadPicture()) Check(picture.Image.Width == 20, "JPEG load");
                Skin skin = list[1];
                Check(skin.HasImage && !skin.Classic, "V1 flags");
                Check(skin.Name == "晚霞" && skin.AutoColor && skin.Palette == 6 && skin.X == .125f &&
                    skin.Y == .75f && skin.Zoom == 2.5f && skin.Opacity == 61, "Portable settings");
                using (var picture = skin.LoadPicture())
                {
                    File.Delete(moved);
                    Check(picture.Image.GetPixel(2, 2).R == 255 && SkinStore.Scan(dir).Count == 1, "Detached PNG and rescan");
                }
                Reject<FileNotFoundException>(() => skin.LoadPicture());
                File.WriteAllText(other, "not a zip");
                Check(SkinStore.Scan(dir).Count == 0, "Corrupt zip");
                foreach (string bad in new[] { Ini.Replace("X=0", "X=NaN"), Ini.Replace("Zoom=8", "Zoom=9"),
                    Ini.Replace("Palette=0", "Palette=7"), Ini.Replace("AutoColor=0", "AutoColor=2"),
                    Ini.Replace("Opacity=100", "Opacity=101"), Ini.Replace("Version=1", "Version=2"),
                    Ini.Replace("Y=1", "X=1"), Ini + "Path=bad", Ini.Replace("山水", new string('x', 4096)) })
                {
                    Package(other, bad, "background.jpg", jpeg);
                    Check(SkinStore.Scan(dir).Count == 0, "Invalid manifest");
                }
                foreach (string entry in new[] { "skin.ini", "../background.jpg", "background.jpeg" })
                {
                    Package(other, Ini, entry, jpeg);
                    Check(SkinStore.Scan(dir).Count == 0, "Invalid entry");
                }
                Package(other, Ini, "background.png", jpeg);
                list = SkinStore.Scan(dir);
                Check(list.Count == 1, "Scan must not decode the image");
                Reject<InvalidDataException>(() => list[0].LoadPicture());
                File.Delete(other);
                CheckStyles(dir, jpeg);
                Check(Directory.GetFileSystemEntries(dir).Length == 0 && SkinStore.Scan(dir).Count == 0, "No extraction");
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
