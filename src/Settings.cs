using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MusicBeePlugin
{
    /// <summary>Plain key=value settings; no external serializer dependency.</summary>
    internal sealed class Settings
    {
        // Persist a file name, never a directory index. The palette is also the missing-file fallback.
        public string SkinFile = "01-deepseek.lumeskin";
        public int Theme = 0;
        private static readonly string[] LegacySkins = {
            "01-deepseek.lumeskin", "02-kimi.lumeskin", "HD-03-sansai.lumeskin",
            "08-mygo-ave-mujica.lumeskin", "HD-05-phantom.lumeskin", "HD-04-sea.lumeskin", "HD-04-sea.lumeskin"
        };

        public Skin FindSkin(List<Skin> skins)
        {
            return skins.Find(item => string.Equals(item.FileName, SkinFile, StringComparison.OrdinalIgnoreCase));
        }

        public void SelectSkin(Skin skin)
        {
            PicturePath = "";
            SkinFile = skin == null ? "" : skin.FileName;
            if (skin == null) return;
            Theme = skin.Palette;
            AutoColor = skin.AutoColor;
            PictureOpacity = skin.Opacity;
        }

        public string PicturePath = "";
        public int PictureOpacity = 55;
        public bool AutoColor = true;
        public int LyricsOffsetMs = 0;    // positive = lyrics ahead of playback
        public float FontSize = 22f;
        public bool Karaoke = true;
        public bool ShowNext = true;
        public bool ShowHeader = false;
        public bool ShowProgress = true;
        public bool HideOnPause = false;
        public bool HideOnStop = true;
        public int Opacity = 100;         // whole-window opacity, 30..100
        public int CardOpacity = 70;      // card background opacity, 0..100
        public bool Locked = false;       // position locked: mouse click-through (WS_EX_TRANSPARENT)
        public bool Hidden = false;
        public int PosX = int.MinValue;
        public int PosY = int.MinValue;

        private static int ReadInt(string value, int fallback)
        {
            int n;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }

        private static bool ReadBool(string value, bool fallback)
        {
            return value == "1" || (value != "0" && fallback);
        }

        public static Settings Load(string path)
        {
            var s = new Settings();
            bool hasSkin = false;
            try
            {
                if (!File.Exists(path)) return s;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    var line = raw.Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var key = line.Substring(0, eq).Trim();
                    var val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "SkinFile":
                            hasSkin = true;
                            s.SkinFile = val.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                                val.EndsWith(".lumeskin", StringComparison.OrdinalIgnoreCase) ? val : "";
                            break;
                        case "Theme": s.Theme = ReadInt(val, s.Theme); break;
                        case "PicturePath": s.PicturePath = val; break;
                        case "PictureOpacity": s.PictureOpacity = ReadInt(val, s.PictureOpacity); break;
                        case "AutoColor": s.AutoColor = ReadBool(val, s.AutoColor); break;
                        case "LyricsOffsetMs": s.LyricsOffsetMs = ReadInt(val, s.LyricsOffsetMs); break;
                        case "FontSize":
                            float size;
                            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out size)
                                && !float.IsNaN(size) && !float.IsInfinity(size)) s.FontSize = size;
                            break;
                        case "Karaoke": s.Karaoke = ReadBool(val, s.Karaoke); break;
                        case "ShowNext": s.ShowNext = ReadBool(val, s.ShowNext); break;
                        case "ShowHeader": s.ShowHeader = ReadBool(val, s.ShowHeader); break;
                        case "ShowProgress": s.ShowProgress = ReadBool(val, s.ShowProgress); break;
                        case "HideOnPause": s.HideOnPause = ReadBool(val, s.HideOnPause); break;
                        case "HideOnStop": s.HideOnStop = ReadBool(val, s.HideOnStop); break;
                        case "Opacity": s.Opacity = ReadInt(val, s.Opacity); break;
                        case "CardOpacity": s.CardOpacity = ReadInt(val, s.CardOpacity); break;
                        case "Locked": s.Locked = ReadBool(val, s.Locked); break;
                        case "Hidden": s.Hidden = ReadBool(val, s.Hidden); break;
                        case "PosX": s.PosX = ReadInt(val, s.PosX); break;
                        case "PosY": s.PosY = ReadInt(val, s.PosY); break;
                    }
                }
            }
            catch
            {
                // fall back to defaults
            }
            if (s.Theme < 0 || s.Theme >= MusicBeePlugin.Theme.Names.Length) s.Theme = 0;
            if (!hasSkin)
            {
                // Only pre-Beta 2 configs used 3 for the duet. Named MyGO skins keep palette 3.
                if (s.Theme >= LegacySkins.Length) s.Theme = 0;
                s.SkinFile = string.IsNullOrEmpty(s.PicturePath) ? LegacySkins[s.Theme] : "";
                if (s.Theme == 3) s.Theme = 7;
                else if (s.Theme == 5) s.Theme = 6;
            }
            if (!string.IsNullOrEmpty(s.PicturePath)) s.SkinFile = "";
            s.PictureOpacity = Math.Max(0, Math.Min(100, s.PictureOpacity));
            s.LyricsOffsetMs = Math.Max(-10000, Math.Min(10000, s.LyricsOffsetMs));
            if (s.FontSize < 12f) s.FontSize = 12f;
            if (s.FontSize > 48f) s.FontSize = 48f;
            if (s.Opacity < 30) s.Opacity = 30;
            if (s.Opacity > 100) s.Opacity = 100;
            if (s.CardOpacity < 0) s.CardOpacity = 0;
            if (s.CardOpacity > 100) s.CardOpacity = 100;
            return s;
        }

        public void Save(string path)
        {
            var lines = new List<string>
            {
                "SkinFile=" + (SkinFile ?? "").Replace("\r", "").Replace("\n", ""),
                "Theme=" + Theme.ToString(CultureInfo.InvariantCulture),
                "PicturePath=" + (PicturePath ?? "").Replace("\r", "").Replace("\n", ""),
                "PictureOpacity=" + PictureOpacity.ToString(CultureInfo.InvariantCulture),
                "AutoColor=" + (AutoColor ? "1" : "0"),
                "LyricsOffsetMs=" + LyricsOffsetMs.ToString(CultureInfo.InvariantCulture),
                "FontSize=" + FontSize.ToString("0.#", CultureInfo.InvariantCulture),
                "Karaoke=" + (Karaoke ? "1" : "0"),
                "ShowNext=" + (ShowNext ? "1" : "0"),
                "ShowHeader=" + (ShowHeader ? "1" : "0"),
                "ShowProgress=" + (ShowProgress ? "1" : "0"),
                "HideOnPause=" + (HideOnPause ? "1" : "0"),
                "HideOnStop=" + (HideOnStop ? "1" : "0"),
                "Opacity=" + Opacity.ToString(CultureInfo.InvariantCulture),
                "CardOpacity=" + CardOpacity.ToString(CultureInfo.InvariantCulture),
                "Locked=" + (Locked ? "1" : "0"),
                "Hidden=" + (Hidden ? "1" : "0"),
                "PosX=" + PosX.ToString(CultureInfo.InvariantCulture),
                "PosY=" + PosY.ToString(CultureInfo.InvariantCulture),
            };
            try
            {
                File.WriteAllLines(path, lines.ToArray(), new UTF8Encoding(false));
            }
            catch
            {
                // ignore write failure
            }
        }
    }
}
