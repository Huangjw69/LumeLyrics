using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MusicBeePlugin
{
    /// <summary>Synced-lyrics document parsed from an LRC string.</summary>
    internal sealed class LyricsDoc
    {
        internal sealed class Entry
        {
            public double Time;   // milliseconds
            public string Text;   // main line
            public string Trans;  // translation (duplicate timestamp line), may be null
        }

        public readonly List<Entry> Entries = new List<Entry>();

        private static readonly Regex TimeRx = new Regex(
            @"\[([0-9]{1,3}):([0-9]{1,2})(?:[.:]([0-9]{1,3}))?\]", RegexOptions.Compiled);

        public static LyricsDoc Parse(string lrc)
        {
            if (string.IsNullOrEmpty(lrc) || lrc.IndexOf('[') < 0) return null;

            int offset = 0;
            var byTime = new SortedDictionary<int, Entry>();

            foreach (var lineRaw in lrc.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = lineRaw.Trim().TrimStart('\uFEFF').TrimStart();
                if (line.Length == 0 || line[0] != '[') continue;

                if (line.StartsWith("[offset:", StringComparison.OrdinalIgnoreCase))
                {
                    int parsed;
                    if (line[line.Length - 1] == ']' &&
                        int.TryParse(line.Substring(8, line.Length - 9), NumberStyles.Integer,
                                     CultureInfo.InvariantCulture, out parsed))
                        offset = parsed;
                    continue;
                }

                var matches = TimeRx.Matches(line);
                if (matches.Count == 0) continue;

                var text = TimeRx.Replace(line, "").Trim();
                // A bare timestamp after a lyric marks an instrumental break.

                foreach (Match m in matches)
                {
                    int min = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    int sec = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    if (sec >= 60) continue;
                    int ms = 0;
                    if (m.Groups[3].Success)
                    {
                        var f = m.Groups[3].Value;
                        int.TryParse(f, NumberStyles.Integer, CultureInfo.InvariantCulture, out ms);
                        if (f.Length == 1) ms *= 100;
                        else if (f.Length == 2) ms *= 10;
                    }
                    int t = min * 60000 + sec * 1000 + ms;
                    Entry entry;
                    if (!byTime.TryGetValue(t, out entry))
                        byTime.Add(t, new Entry { Time = t, Text = text });
                    else if (entry.Text.Length == 0) entry.Text = text;
                    else if (text.Length != 0 && entry.Trans == null && entry.Text != text)
                        entry.Trans = text;
                }
            }

            if (byTime.Count == 0) return null;
            var doc = new LyricsDoc();
            foreach (var entry in byTime.Values)
            {
                if (entry.Text.Length == 0 && (doc.Entries.Count == 0 ||
                    doc.Entries[doc.Entries.Count - 1].Text.Length == 0)) continue;
                entry.Time += offset;
                doc.Entries.Add(entry);
            }
            return doc.Entries.Count == 0 ? null : doc;
        }

        /// <summary>Index of the line active at <paramref name="timeMs"/> and how much of it is sung (0..1).</summary>
        public int Locate(double timeMs, out double progress)
        {
            progress = 0;
            int lo = 0, hi = Entries.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (Entries[mid].Time <= timeMs) lo = mid + 1;
                else hi = mid;
            }
            int idx = lo - 1;
            if (idx < 0) return -1;

            var cur = Entries[idx];
            double next = idx + 1 < Entries.Count ? Entries[idx + 1].Time : cur.Time + 4000;
            double span = next - cur.Time;
            if (span <= 0) span = 4000;
            if (span > 12000) span = 12000; // do not let a long instrumental crawl for half a minute
            progress = (timeMs - cur.Time) / span;
            if (progress < 0) progress = 0;
            if (progress > 1) progress = 1;
            return idx;
        }
    }
}
