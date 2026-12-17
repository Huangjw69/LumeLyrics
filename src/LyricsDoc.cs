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
            @"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);

        public static LyricsDoc Parse(string lrc)
        {
            if (string.IsNullOrEmpty(lrc) || lrc.IndexOf('[') < 0) return null;

            double offset = 0;
            var raw = new List<KeyValuePair<double, string>>();

            foreach (var lineRaw in lrc.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = lineRaw.Trim();
                if (line.Length == 0 || line[0] != '[') continue;

                if (line.StartsWith("[offset:", StringComparison.OrdinalIgnoreCase))
                {
                    var v = line.Substring(8).TrimEnd(']').Trim();
                    double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out offset);
                    continue;
                }

                var matches = TimeRx.Matches(line);
                if (matches.Count == 0) continue;

                var text = TimeRx.Replace(line, "").Trim();
                if (text.Length == 0) continue;

                foreach (Match m in matches)
                {
                    int min = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    int sec = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    int ms = 0;
                    if (m.Groups[3].Success)
                    {
                        var f = m.Groups[3].Value;
                        int.TryParse(f, NumberStyles.Integer, CultureInfo.InvariantCulture, out ms);
                        if (f.Length == 1) ms *= 100;
                        else if (f.Length == 2) ms *= 10;
                    }
                    double t = min * 60000.0 + sec * 1000.0 + ms;
                    raw.Add(new KeyValuePair<double, string>(t, text));
                }
            }

            if (raw.Count == 0) return null;
            raw.Sort((a, b) => a.Key.CompareTo(b.Key));

            var doc = new LyricsDoc();
            for (int i = 0; i < raw.Count; i++)
            {
                var time = raw[i].Key;
                var text = raw[i].Value;
                string trans = null;
                if (i + 1 < raw.Count && Math.Abs(raw[i + 1].Key - time) < 1.0)
                {
                    if (!string.Equals(raw[i + 1].Value, text, StringComparison.Ordinal))
                        trans = raw[i + 1].Value;
                    i++;
                }
                if (doc.Entries.Count > 0 && Math.Abs(doc.Entries[doc.Entries.Count - 1].Time - time) < 1.0)
                    continue; // stray third duplicate
                doc.Entries.Add(new Entry { Time = time, Text = text, Trans = trans });
            }

            for (int i = 0; i < doc.Entries.Count; i++)
                doc.Entries[i].Time += offset;

            return doc.Entries.Count > 0 ? doc : null;
        }

        /// <summary>Index of the line active at <paramref name="timeMs"/> and how much of it is sung (0..1).</summary>
        public int Locate(double timeMs, out double progress)
        {
            progress = 0;
            if (Entries.Count == 0) return -1;

            int idx = 0;
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Time <= timeMs) idx = i;
                else break;
            }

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
