using System;
using System.IO;
using System.Text;

namespace MusicBeePlugin
{
    internal static class SettingsTests
    {
        public static void Run()
        {
            string dir = Directory.CreateDirectory("build").FullName;
            string path = Path.Combine(dir, "settings-" + Guid.NewGuid().ToString("N") + ".ini");
            try
            {
                var s = Settings.Load(path);
                CheckDefaults(s);
                File.WriteAllText(path, "Theme=6\nFontSize=18.5\nKaraoke=0\nLocked=1\nPosX=-260\nPosY=42\nUnknown=x", Encoding.UTF8);
                s = Settings.Load(path);
                CheckDefaults(s);
                if (s.Theme != 6 || s.FontSize != 18.5f || s.Karaoke || !s.Locked || s.PosX != -260 || s.PosY != 42)
                    throw new Exception("Legacy settings");

                s.PicturePath = @"C:\本地图片\山 = 海.png";
                s.PictureOpacity = 0;
                s.AutoColor = false;
                s.LyricsOffsetMs = 1300;
                s.Save(path);
                string raw = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(path));
                var copy = Settings.Load(path);
                if (!raw.Contains("PicturePath=" + s.PicturePath) || copy.PicturePath != s.PicturePath ||
                    copy.PictureOpacity != 0 || copy.AutoColor || copy.LyricsOffsetMs != 1300 ||
                    copy.Theme != 6 || copy.FontSize != 18.5f || copy.Karaoke || !copy.Locked || copy.PosX != -260)
                    throw new Exception("UTF-8 settings round trip");

                File.WriteAllText(path, "Theme=7\nFontSize=NaN\nAutoColor=?\nPictureOpacity=-2\nLyricsOffsetMs=10001\nOpacity=1\nCardOpacity=300");
                s = Settings.Load(path);
                if (s.Theme != 0 || s.FontSize != 22f || !s.AutoColor || s.PictureOpacity != 0 ||
                    s.LyricsOffsetMs != 10000 || s.Opacity != 30 || s.CardOpacity != 100)
                    throw new Exception("Invalid values and upper offset limit");

                File.WriteAllText(path, "Theme=-1\nFontSize=Infinity\nPictureOpacity=101\nLyricsOffsetMs=-10001\nPosX=bad\nKaraoke=?");
                s = Settings.Load(path);
                if (s.Theme != 0 || s.FontSize != 22f || s.PictureOpacity != 100 || s.LyricsOffsetMs != -10000 ||
                    s.PosX != int.MinValue || !s.Karaoke) throw new Exception("Lower offset limit and malformed fields");
                s.Save(path);
                if (Settings.Load(path).LyricsOffsetMs != -10000) throw new Exception("Negative offset round trip");

                File.WriteAllText(path, "PictureOpacity=bad\nLyricsOffsetMs=2147483648\nAutoColor=\nFontSize=bad");
                s = Settings.Load(path);
                CheckDefaults(s);
                if (s.FontSize != 22f) throw new Exception("Malformed font size");
            }
            finally { File.Delete(path); }
        }

        private static void CheckDefaults(Settings s)
        {
            if (s.PicturePath != "" || s.PictureOpacity != 55 || !s.AutoColor || s.LyricsOffsetMs != 0)
                throw new Exception("New settings defaults");
        }
    }
}
