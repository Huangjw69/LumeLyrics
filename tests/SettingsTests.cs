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

                if (s.SkinFile != "HD-04-sea.lumeskin") throw new Exception("Legacy skin migration");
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

                if (copy.SkinFile != "") throw new Exception("Legacy photo lost priority");
                File.WriteAllText(path, "Theme=3\n");
                var duo = Settings.Load(path);
                if (duo.SkinFile != "08-mygo-ave-mujica.lumeskin" || duo.Theme != 7) throw new Exception("Combined theme migration");
                duo.Save(path);
                var savedDuo = Settings.Load(path);
                if (savedDuo.Theme != 7 || savedDuo.SkinFile != duo.SkinFile) throw new Exception("Combined palette or skin lost");
                CheckSkin(path, 2, null, 2, "HD-03-sansai.lumeskin");
                CheckSkin(path, 4, null, 4, "HD-05-phantom.lumeskin");
                CheckSkin(path, 5, null, 6, "HD-04-sea.lumeskin");
                CheckSkin(path, 2, "03-sansai.lumeskin", 2, "03-sansai.lumeskin");
                CheckSkin(path, 6, "04-sea.lumeskin", 6, "04-sea.lumeskin");
                CheckSkin(path, 4, "05-phantom.lumeskin", 4, "05-phantom.lumeskin");
                CheckSkin(path, 2, "Mygo_AveMujica.lumeskin", 2, "Mygo_AveMujica.lumeskin");
                CheckSkin(path, 3, "06-mygo.lumeskin", 3, "06-mygo.lumeskin");
                CheckSkin(path, 5, "07-ave.lumeskin", 5, "07-ave.lumeskin");
                File.WriteAllText(path, "SkinFile=../secret.lumeskin\n");
                if (Settings.Load(path).SkinFile != "") throw new Exception("Invalid file name");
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

        private static void CheckSkin(string path, int theme, string file, int expectedTheme, string expectedFile)
        {
            File.WriteAllText(path, "Theme=" + theme + "\n" + (file == null ? "" : "SkinFile=" + file + "\n"));
            var settings = Settings.Load(path);
            if (settings.Theme != expectedTheme || settings.SkinFile != expectedFile)
                throw new Exception("Incorrect skin migration: Theme=" + theme + ", SkinFile=" + (file ?? "<absent>"));
        }

        private static void CheckDefaults(Settings s)
        {
            if (s.PicturePath != "" || s.PictureOpacity != 55 || !s.AutoColor || s.LyricsOffsetMs != 0)
                throw new Exception("New settings defaults");
        }
    }
}
