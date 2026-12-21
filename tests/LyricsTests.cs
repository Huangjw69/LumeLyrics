using System;
using System.Drawing;

namespace MusicBeePlugin
{
    internal static class LyricsTests
    {
        public static void Run()
        {
            var doc = LyricsDoc.Parse("\uFEFF[00:30][00:01.2][00:01.20]main\r\n" +
                "[00:01:200]main\n[00:01.200]translation\n[00:01.2]other\n" +
                "[00:60][00:01.201]second\n[00:30]main\n[00:30]last");
            if (doc == null || doc.Entries.Count != 3 || doc.Entries[0].Time != 1200 ||
                doc.Entries[0].Text != "main" || doc.Entries[0].Trans != "translation" ||
                doc.Entries[1].Time != 1201 || doc.Entries[1].Text != "second" ||
                doc.Entries[1].Trans != null || doc.Entries[2].Time != 30000 ||
                doc.Entries[2].Text != "main" || doc.Entries[2].Trans != "last")
                throw new Exception("Timestamp order, duplicate or translation");

            if (LyricsDoc.Parse("[00:60]bad\n[00:01.1234]bad\n[\u0660:01]bad\n[00:01] ") != null)
                throw new Exception("Invalid timestamps or empty lyrics");
            var shifted = LyricsDoc.Parse("\uFEFF[offset:+250]\n[00:01.05]a\n[offset:NaN]\n" +
                "[offset:Infinity]\n[offset:2147483648]\n[offset:999\n[offset:bad]");
            if (shifted.Entries[0].Time != 1300 ||
                LyricsDoc.Parse("[00:00]a\n[OFFSET:-250]").Entries[0].Time != -250)
                throw new Exception("Offset direction or invalid override");

            double p;
            if (new LyricsDoc().Locate(0, out p) != -1 || p != 0 ||
                doc.Locate(1199, out p) != -1 || p != 0 ||
                doc.Locate(1200, out p) != 0 || p != 0 ||
                doc.Locate(1200.5, out p) != 0 || p != 0.5 ||
                doc.Locate(1201, out p) != 1 || p != 0 ||
                doc.Locate(7201, out p) != 1 || p != 0.5 ||
                doc.Locate(29999, out p) != 1 || p != 1 ||
                doc.Locate(30000, out p) != 2 || p != 0 ||
                doc.Locate(32000, out p) != 2 || p != 0.5 ||
                doc.Locate(35000, out p) != 2 || p != 1)
                throw new Exception("Locate boundary or progress");

            var gaps = LyricsDoc.Parse("[00:00]\n[00:01]one\n[00:02]\n[00:03]\n[00:05]\n[00:05]two\n[00:05]\n[00:05]deux");
            if (gaps.Entries.Count != 3 || gaps.Locate(999, out p) != -1 || gaps.Locate(2000, out p) != 1 ||
                gaps.Entries[1].Text != "" || gaps.Entries[2].Text != "two" || gaps.Entries[2].Trans != "deux")
                throw new Exception("Instrumental break or blank duplicate");

            var area = new Rectangle(-1920, -1080, 1920, 1080);
            var size = new Size(1912, 1072);
            if (Display.Constrain(new Point(-1912, -1072), size, area, 12) != new Point(-1912, -1072) ||
                Display.Constrain(new Point(-1913, -1079), size, area, 12) != new Point(-1912, -1080) ||
                Display.Constrain(new Point(-1916, -1076), size, area, 0) != new Point(-1916, -1076) ||
                Display.Constrain(Point.Empty, new Size(2000, 1100), area, 12) != area.Location)
                throw new Exception("Negative monitor coordinates or overlapping snap ranges");
        }
    }
}
