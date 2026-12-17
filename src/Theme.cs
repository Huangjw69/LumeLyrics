using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;

namespace MusicBeePlugin
{
    /// <summary>
    /// Colour palette + geometry for the floating lyric card.
    /// 0 DeepSeek 蓝 · 1 Kimi 墨 · 2 三色绘恋 · 3 MyGO × Ave Mujica.
    /// All themes keep the same layout; only colours (and an optional thin top stripe) change.
    /// </summary>
    internal sealed class Theme
    {
        public string Name;
        public Color CardTop;
        public Color CardBottom;
        public Color Border;
        public Color SungA;        // karaoke fill gradient start
        public Color SungB;        // second stop (or end at the singing head)
        public Color SungC;        // optional third stop at the singing head (A=0 -> not used)
        public Color Unsung;       // glyphs not yet sung
        public Color NextText;
        public Color HeaderText;
        public Color ProgressTrack;
        public Color ProgressFill1;
        public Color ProgressFill2;
        public Color Equalizer;
        public Color[] TopStripe;  // optional 2-3px accent ribbon at the top edge of the card
        public string BgResource;  // optional embedded image name used as a masked picture background
        public float BgImageOpacity = 0.55f;
        public int BgVeilAlpha = 150;

        public const int CardRadius = 26;

        private static readonly Dictionary<string, Image> BgCache = new Dictionary<string, Image>();
        private static readonly List<Stream> BgStreams = new List<Stream>();

        public static Image GetBackground(Theme t)
        {
            if (string.IsNullOrEmpty(t.BgResource)) return null;
            Image img;
            if (BgCache.TryGetValue(t.BgResource, out img)) return img;
            try
            {
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(t.BgResource))
                {
                    if (st == null) { BgCache[t.BgResource] = null; return null; }
                    var ms = new MemoryStream();
                    st.CopyTo(ms);
                    ms.Position = 0;
                    BgStreams.Add(ms);
                    img = new Bitmap(ms);
                }
            }
            catch
            {
                img = null;
            }
            BgCache[t.BgResource] = img;
            return img;
        }

        public static Theme Get(int index)
        {
            switch (index)
            {
                case 1: return Kimi;
                case 2: return Sansai;
                case 3: return MyGoMujica;
                default: return DeepSeek;
            }
        }

        public static readonly Theme DeepSeek = new Theme
        {
            Name = "DeepSeek 蓝",
            CardTop = Color.FromArgb(248, 16, 25, 46),
            CardBottom = Color.FromArgb(247, 11, 18, 36),
            Border = Color.FromArgb(78, 106, 140, 255),
            SungA = Color.FromArgb(255, 77, 107, 254),   // #4D6BFE
            SungB = Color.FromArgb(255, 58, 197, 255),   // #3AC5FF
            Unsung = Color.FromArgb(255, 138, 156, 190),
            NextText = Color.FromArgb(228, 118, 138, 174),
            HeaderText = Color.FromArgb(190, 124, 146, 190),
            ProgressTrack = Color.FromArgb(30, 255, 255, 255),
            ProgressFill1 = Color.FromArgb(255, 77, 107, 254),
            ProgressFill2 = Color.FromArgb(255, 58, 197, 255),
            Equalizer = Color.FromArgb(235, 86, 140, 255),
        };

        public static readonly Theme Kimi = new Theme
        {
            Name = "Kimi 墨",
            CardTop = Color.FromArgb(247, 15, 15, 16),
            CardBottom = Color.FromArgb(246, 10, 10, 11),
            Border = Color.FromArgb(30, 255, 255, 255),
            SungA = Color.FromArgb(255, 245, 245, 245),
            SungB = Color.FromArgb(255, 255, 255, 255),
            Unsung = Color.FromArgb(112, 255, 255, 255),
            NextText = Color.FromArgb(122, 255, 255, 255),
            HeaderText = Color.FromArgb(108, 255, 255, 255),
            ProgressTrack = Color.FromArgb(24, 255, 255, 255),
            ProgressFill1 = Color.FromArgb(225, 245, 245, 245),
            ProgressFill2 = Color.FromArgb(225, 255, 255, 255),
            Equalizer = Color.FromArgb(230, 245, 245, 245),
        };

        // 三色绘恋：美术班的三原色（珊瑚红 / 暖黄 / 天蓝）+ 暖调深底色纸感。
        public static readonly Theme Sansai = new Theme
        {
            Name = "三色绘恋",
            CardTop = Color.FromArgb(248, 34, 27, 34),
            CardBottom = Color.FromArgb(247, 24, 19, 26),
            Border = Color.FromArgb(70, 255, 168, 184),
            SungA = Color.FromArgb(255, 255, 107, 129),
            SungB = Color.FromArgb(255, 255, 194, 75),
            SungC = Color.FromArgb(255, 85, 184, 242),
            Unsung = Color.FromArgb(255, 226, 214, 220),
            NextText = Color.FromArgb(226, 204, 194, 204),
            HeaderText = Color.FromArgb(190, 210, 192, 206),
            ProgressTrack = Color.FromArgb(26, 255, 255, 255),
            ProgressFill1 = Color.FromArgb(255, 255, 107, 129),
            ProgressFill2 = Color.FromArgb(255, 85, 184, 242),
            Equalizer = Color.FromArgb(235, 255, 194, 75),
            TopStripe = new[]
            {
                Color.FromArgb(255, 255, 107, 129),
                Color.FromArgb(255, 255, 194, 75),
                Color.FromArgb(255, 85, 184, 242),
            },
            BgResource = "bg_sansai.jpg",
            BgImageOpacity = 0.55f,
            BgVeilAlpha = 160,
        };

        // MyGO!!!!! × Ave Mujica：MyGO 的水色与 Ave Mujica 的臙脂，卡片左蓝右红，逐字经紫色过渡。
        public static readonly Theme MyGoMujica = new Theme
        {
            Name = "MyGO × Ave Mujica",
            CardTop = Color.FromArgb(248, 14, 22, 36),
            CardBottom = Color.FromArgb(247, 28, 14, 22),
            Border = Color.FromArgb(40, 190, 205, 235),
            SungA = Color.FromArgb(255, 118, 210, 240),   // MyGO 水色
            SungB = Color.FromArgb(255, 152, 126, 232),   // 过渡紫
            SungC = Color.FromArgb(255, 216, 74, 102),    // Ave Mujica 臙脂（提亮版）
            Unsung = Color.FromArgb(255, 155, 170, 192),
            NextText = Color.FromArgb(225, 140, 150, 170),
            HeaderText = Color.FromArgb(185, 150, 162, 186),
            ProgressTrack = Color.FromArgb(26, 255, 255, 255),
            ProgressFill1 = Color.FromArgb(255, 118, 210, 240),
            ProgressFill2 = Color.FromArgb(255, 216, 74, 102),
            Equalizer = Color.FromArgb(235, 118, 210, 240),
            TopStripe = new[]
            {
                Color.FromArgb(255, 118, 210, 240),
                Color.FromArgb(255, 216, 74, 102),
            },
            BgResource = "bg_mygo_mujica.jpg",
            BgImageOpacity = 0.55f,
            BgVeilAlpha = 160,
        };
    }
}
