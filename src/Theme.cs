using System.Drawing;

namespace MusicBeePlugin
{
    /// <summary>
    /// Colour palette + geometry for the floating lyric card.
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

        public const int CardRadius = 26;

        public static readonly string[] Names =
        {
            "深海蓝", "墨黑白", "三原色", "水色", "暗金", "绯紫", "潮青", "水色 × 臙脂"
        };

        public static Theme Get(int index)
        {
            switch (index)
            {
                case 1: return Kimi;
                case 2: return Sansai;
                case 3: return MyGo;
                case 4: return PhantomBlade;
                case 5: return AveMujica;
                case 6: return SeaOfSorrow;
                case 7: return MyGoMujica;
                default: return DeepSeek;
            }
        }

        public static readonly Theme DeepSeek = new Theme
        {
            Name = Names[0],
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
            Name = Names[1],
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
            Name = Names[2],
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
        };

        // MyGO!!!!! × Ave Mujica：MyGO 的水色与 Ave Mujica 的臙脂，卡片左蓝右红，逐字经紫色过渡。
        public static readonly Theme MyGoMujica = new Theme
        {
            Name = Names[7],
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
        };

        // MyGO!!!!!: sea glass, sky and white foam.
        public static readonly Theme MyGo = new Theme
        {
            Name = Names[3],
            CardTop = Color.FromArgb(13, 35, 53),
            CardBottom = Color.FromArgb(7, 21, 37),
            Border = Color.FromArgb(78, 92, 202, 239),
            SungA = Color.FromArgb(85, 205, 247),
            SungB = Color.FromArgb(151, 228, 246),
            SungC = Color.FromArgb(236, 251, 255),
            Unsung = Color.FromArgb(157, 183, 203),
            NextText = Color.FromArgb(229, 175, 202, 218),
            HeaderText = Color.FromArgb(208, 165, 200, 219),
            ProgressTrack = Color.FromArgb(26, Color.White),
            ProgressFill1 = Color.FromArgb(51, 170, 220),
            ProgressFill2 = Color.FromArgb(195, 246, 251),
            Equalizer = Color.FromArgb(235, 118, 210, 240),
            TopStripe = new[] { Color.FromArgb(51, 170, 220), Color.FromArgb(171, 233, 245) },
        };

        // 影之刃零：墨绿暗底，刀锋血红、斗笠赭金、霜白，封面为斗笠刀客。
        public static readonly Theme PhantomBlade = new Theme
        {
            Name = Names[4],
            CardTop = Color.FromArgb(249, 26, 30, 25),
            CardBottom = Color.FromArgb(248, 13, 16, 14),
            Border = Color.FromArgb(62, 208, 176, 108),
            SungA = Color.FromArgb(255, 214, 74, 56),    // 刀锋血红
            SungB = Color.FromArgb(255, 228, 172, 96),   // 斗笠赭金
            SungC = Color.FromArgb(255, 242, 232, 214),  // 霜白
            Unsung = Color.FromArgb(255, 206, 198, 178),
            NextText = Color.FromArgb(226, 176, 168, 148),
            HeaderText = Color.FromArgb(188, 184, 176, 156),
            ProgressTrack = Color.FromArgb(26, 255, 255, 255),
            ProgressFill1 = Color.FromArgb(255, 214, 74, 56),
            ProgressFill2 = Color.FromArgb(255, 228, 172, 96),
            Equalizer = Color.FromArgb(235, 228, 172, 96),
            TopStripe = new[]
            {
                Color.FromArgb(255, 214, 74, 56),
                Color.FromArgb(255, 228, 172, 96),
                Color.FromArgb(255, 242, 232, 214),
            },
        };

        // Ave Mujica: claret, violet and silver.
        public static readonly Theme AveMujica = new Theme
        {
            Name = Names[5],
            CardTop = Color.FromArgb(35, 16, 32),
            CardBottom = Color.FromArgb(14, 11, 24),
            Border = Color.FromArgb(66, 225, 146, 178),
            SungA = Color.FromArgb(255, 105, 143),
            SungB = Color.FromArgb(221, 170, 253),
            SungC = Color.FromArgb(250, 238, 236),
            Unsung = Color.FromArgb(199, 175, 196),
            NextText = Color.FromArgb(228, 198, 176, 193),
            HeaderText = Color.FromArgb(205, 204, 161, 186),
            ProgressTrack = Color.FromArgb(26, Color.White),
            ProgressFill1 = Color.FromArgb(198, 44, 83),
            ProgressFill2 = Color.FromArgb(234, 193, 255),
            Equalizer = Color.FromArgb(235, 235, 114, 153),
            TopStripe = new[] { Color.FromArgb(164, 33, 67), Color.FromArgb(162, 116, 201) },
        };

        // 悲恸之海（丝之歌 Sea of Sorrow）：深海青底，潮青、浪白、绯红，封面为黄蜂女与溅起的水花。
        public static readonly Theme SeaOfSorrow = new Theme
        {
            Name = Names[6],
            CardTop = Color.FromArgb(249, 12, 34, 44),
            CardBottom = Color.FromArgb(248, 6, 18, 28),
            Border = Color.FromArgb(60, 110, 205, 220),
            SungA = Color.FromArgb(255, 64, 199, 214),   // 潮青
            SungB = Color.FromArgb(255, 226, 246, 244),  // 浪白
            SungC = Color.FromArgb(255, 232, 70, 92),    // 绯红
            Unsung = Color.FromArgb(255, 184, 212, 218),
            NextText = Color.FromArgb(226, 160, 190, 200),
            HeaderText = Color.FromArgb(188, 165, 190, 204),
            ProgressTrack = Color.FromArgb(26, 255, 255, 255),
            ProgressFill1 = Color.FromArgb(255, 64, 199, 214),
            ProgressFill2 = Color.FromArgb(255, 232, 70, 92),
            Equalizer = Color.FromArgb(235, 95, 210, 220),
            TopStripe = new[]
            {
                Color.FromArgb(255, 64, 199, 214),
                Color.FromArgb(255, 226, 246, 244),
                Color.FromArgb(255, 232, 70, 92),
            },
        };
    }
}
