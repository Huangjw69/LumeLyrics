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
        public int Theme = 0;            // 0 = DeepSeek 蓝, 1 = Kimi 墨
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

        public Settings Copy()
        {
            return (Settings)MemberwiseClone();
        }

        // The overlay can move or be locked while the editor is open. Merge only
        // fields the user changed, preserving any concurrent context-menu edits.
        public void ApplyEdits(Settings before, Settings after)
        {
            if (after.Theme != before.Theme) Theme = after.Theme;
            if (after.FontSize != before.FontSize) FontSize = after.FontSize;
            if (after.Opacity != before.Opacity) Opacity = after.Opacity;
            if (after.CardOpacity != before.CardOpacity) CardOpacity = after.CardOpacity;
            if (after.Karaoke != before.Karaoke) Karaoke = after.Karaoke;
            if (after.ShowNext != before.ShowNext) ShowNext = after.ShowNext;
            if (after.ShowHeader != before.ShowHeader) ShowHeader = after.ShowHeader;
            if (after.ShowProgress != before.ShowProgress) ShowProgress = after.ShowProgress;
            if (after.HideOnPause != before.HideOnPause) HideOnPause = after.HideOnPause;
            if (after.HideOnStop != before.HideOnStop) HideOnStop = after.HideOnStop;
        }

        public static Settings Load(string path)
        {
            var s = new Settings();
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
                        case "Theme": int.TryParse(val, out s.Theme); break;
                        case "FontSize": float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out s.FontSize); break;
                        case "Karaoke": s.Karaoke = val == "1"; break;
                        case "ShowNext": s.ShowNext = val == "1"; break;
                        case "ShowHeader": s.ShowHeader = val == "1"; break;
                        case "ShowProgress": s.ShowProgress = val == "1"; break;
                        case "HideOnPause": s.HideOnPause = val == "1"; break;
                        case "HideOnStop": s.HideOnStop = val == "1"; break;
                        case "Opacity": int.TryParse(val, out s.Opacity); break;
                        case "CardOpacity": int.TryParse(val, out s.CardOpacity); break;
                        case "Locked": s.Locked = val == "1"; break;
                        case "Hidden": s.Hidden = val == "1"; break;
                        case "PosX": int.TryParse(val, out s.PosX); break;
                        case "PosY": int.TryParse(val, out s.PosY); break;
                    }
                }
            }
            catch
            {
                // fall back to defaults
            }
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
                "Theme=" + Theme.ToString(CultureInfo.InvariantCulture),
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
