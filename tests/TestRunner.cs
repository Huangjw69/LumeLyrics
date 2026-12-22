using System;
using System.Drawing;
using System.IO;
using System.Reflection;

namespace MusicBeePlugin
{
    internal static class TestRunner
    {
        [STAThread]
        public static int Main()
        {
            try
            {
                string temp = Directory.CreateDirectory("build").FullName;
                Environment.SetEnvironmentVariable("TMP", temp);
                Environment.SetEnvironmentVariable("TEMP", temp);
                if (IntPtr.Size != 4) throw new Exception("Expected x86");
                LyricsTests.Run(); Console.WriteLine("PASS lyrics and display edges");
                SettingsTests.Run(); Console.WriteLine("PASS settings");
                PictureTests.Run(); Console.WriteLine("PASS image loading and palette");
                SkinStoreTests.Run(); Console.WriteLine("PASS portable skins");
                FramingTests.Run(); Console.WriteLine("PASS adaptive framing");
                BundledSkinTests.Run(); Console.WriteLine("PASS packaged skins and settings");
                EditorTests.Run(); Console.WriteLine("PASS crop controls, cancel, save, remove and import");
                CheckArt(); Console.WriteLine("PASS compositing and opacity");
                ClassicArtTests.Run(); Console.WriteLine("PASS v1.3.5 classic backgrounds");
                CheckBackgroundDpi(); Console.WriteLine("PASS background DPI transitions");
                CheckFrames(); Console.WriteLine("PASS simulated playback, retries and frame cache");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }

        private static void CheckArt()
        {
            using (var image = new Bitmap(64, 64))
            {
                using (var g = Graphics.FromImage(image)) g.Clear(Color.White);
                for (int i = 0; i < Theme.Names.Length; ++i)
                foreach (int alpha in new int[] { 0, 50, 100 })
                {
                    using (var a = CardArt.Build(320, 70, 1, Theme.Get(i), image, 100, alpha))
                    using (var b = CardArt.Build(320, 70, 1, Theme.Get(i), image, 0, alpha))
                    {
                        var p = a.GetPixel(160, 35);
                        var q = b.GetPixel(160, 35);
                        if (a.GetPixel(0, 0).A != 0 || Math.Abs(p.A - alpha * 2.55) > 1 || p.A != q.A)
                            throw new Exception("Layer opacity changed with image strength");
                        if (alpha != 0 && (p.R <= q.R || p.R > 130)) throw new Exception("Image strength or veil");
                    }
                }
            }
        }

        private static T Read<T>(OverlayForm form, string name)
        {
            return (T)typeof(OverlayForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
        }

        private static void CheckBackgroundDpi()
        {
            var plugin = new Plugin { Settings = new Settings { SkinFile = "", PicturePath = "", PictureOpacity = 0 } };
            plugin.Api.NowPlaying_GetFileUrl = () => "test:dpi";
            plugin.Api.NowPlaying_GetFileTag = key => "Test";
            plugin.Api.NowPlaying_GetLyrics = () => "[00:00]Test";
            plugin.Api.Player_GetPosition = () => 1000;
            plugin.Api.NowPlaying_GetDuration = () => 10000;
            using (var form = new OverlayForm(plugin))
            {
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                var refresh = typeof(OverlayForm).GetMethod("RefreshDisplay", flags);
                var frame = typeof(OverlayForm).GetMethod("UpdateFrame", flags);
                var area = new Rectangle(0, 0, 2560, 1440);
                long now = 0;
                foreach (int dpi in new int[] { 96, 120, 144, 168, 192, 96 })
                {
                    refresh.Invoke(form, new object[] { dpi, area, Point.Empty });
                    frame.Invoke(form, new object[] { now });
                    now += 500;
                    if (form.IsHandleCreated) throw new Exception("Unexpected overlay handle at DPI " + dpi);
                    foreach (string field in new string[] { "_background", "_canvas" })
                    {
                        var bitmap = Read<Bitmap>(form, field);
                        string context = field + " at DPI " + dpi;
                        if (bitmap == null || bitmap.Size != form.Size) throw new Exception("Missing or wrong size: " + context);
                        if (bitmap.HorizontalResolution != dpi || bitmap.VerticalResolution != dpi)
                            throw new Exception("Wrong resolution: " + context + ": " + bitmap.HorizontalResolution + " x " + bitmap.VerticalResolution);
                        int right = bitmap.Width - 1, bottom = bitmap.Height - 1;
                        if (bitmap.GetPixel(0, 0).A != 0 || bitmap.GetPixel(right, 0).A != 0 ||
                            bitmap.GetPixel(0, bottom).A != 0 || bitmap.GetPixel(right, bottom).A != 0)
                            throw new Exception("Nontransparent corner: " + context);
                        if (bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2).A == 0)
                            throw new Exception("Empty card: " + context);
                    }
                }
            }
        }

        private static void CheckFrames()
        {
            var plugin = new Plugin { Settings = new Settings { ShowHeader = true } };
            int reads = 0, position = 0;
            string url = "test:1";
            plugin.Api.NowPlaying_GetFileUrl = () => url;
            plugin.Api.NowPlaying_GetFileTag = key => key == Plugin.MetaDataType.TrackTitle ? "Test" : "Music";
            plugin.Api.NowPlaying_GetLyrics = () => {
                ++reads;
                if (reads == 1 || url == "test:3") throw new IOException();
                return url == "test:2" ? null : "[00:01]青山\n[00:01]Hills\n[00:05]明月";
            };
            plugin.Api.Player_GetPosition = () => position;
            plugin.Api.NowPlaying_GetDuration = () => 10000;
            using (var form = new OverlayForm(plugin))
            {
                if (form.IsHandleCreated) throw new Exception("Unexpected overlay handle");
                var method = typeof(OverlayForm).GetMethod("UpdateFrame", BindingFlags.NonPublic | BindingFlags.Instance);
                Action<long> frame = now => method.Invoke(form, new object[] { now });
                frame(0); frame(499);
                if (reads != 1) throw new Exception("Early retry");
                frame(500);
                if (reads != 2 || Read<string>(form, "_curText") != "Music · Test" || Read<string>(form, "_nextText") != "青山")
                    throw new Exception("Intro or retry");
                position = 900;
                plugin.Settings.LyricsOffsetMs = 100;
                frame(600); frame(800);
                if (Read<string>(form, "_curText") != "青山" || Read<string>(form, "_nextText") != "Hills" ||
                    Read<bool>(form, "_dirty")) throw new Exception("Offset, translation or final frame");
                var cached = Read<Bitmap>(form, "_background");
                var canvas = Read<Bitmap>(form, "_canvas");
                canvas.SetPixel(0, 0, Color.Red);
                frame(1000);
                if (canvas.GetPixel(0, 0).ToArgb() != Color.Red.ToArgb()) throw new Exception("Static frame repainted");
                position = 3000;
                frame(1300);
                if (cached != Read<Bitmap>(form, "_background") || canvas.GetPixel(0, 0).A != 0)
                    throw new Exception("Card cache or progress repaint");
                position = 0; frame(1400);
                if (Read<int>(form, "_lastIdx") != -1) throw new Exception("Reverse seek");
                url = "test:2"; frame(1600); frame(9000);
                if (reads != 3 || Read<string>(form, "_nextText") != "") throw new Exception("No-lyrics fallback");
                url = "test:3"; frame(10000); frame(10500); frame(11500); frame(13500); frame(20000);
                if (reads != 7) throw new Exception("Retry limit");
            }
        }
    }
}
