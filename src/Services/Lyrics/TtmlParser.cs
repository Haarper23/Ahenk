using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using Ahenk.Domain;

namespace Ahenk.Services.Lyrics
{
    // Safe XML parser for TTML timed lyrics (no DTD / external entities, bounded payload).
    internal static class TtmlParser
    {
        public const int MaxTtmlBytes = 512 * 1024;

        public static bool LooksLikeTtml(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            string trim = input.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            return trim.StartsWith("<", StringComparison.Ordinal)
                && (trim.IndexOf("<tt", StringComparison.OrdinalIgnoreCase) >= 0
                    || trim.IndexOf("http://www.w3.org/ns/ttml", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static List<Line> Parse(string xml)
        {
            var lines = new List<Line>();
            if (string.IsNullOrWhiteSpace(xml)) return lines;
            if (Encoding.UTF8.GetByteCount(xml) > MaxTtmlBytes) return lines;

            try
            {
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    IgnoreComments = true,
                    IgnoreProcessingInstructions = true,
                    MaxCharactersFromEntities = 1024,
                    MaxCharactersInDocument = MaxTtmlBytes
                };

                var doc = new XmlDocument { XmlResolver = null };
                using (var sr = new StringReader(xml))
                using (var reader = XmlReader.Create(sr, settings))
                {
                    doc.Load(reader);
                }

                double tickRate = 10000000.0;
                if (doc.DocumentElement != null)
                {
                    string tr = doc.DocumentElement.GetAttribute("tickRate") ?? doc.DocumentElement.GetAttribute("ttp:tickRate");
                    double parsedTr;
                    if (!string.IsNullOrWhiteSpace(tr) && double.TryParse(tr, NumberStyles.Float, CultureInfo.InvariantCulture, out parsedTr) && parsedTr > 0)
                        tickRate = parsedTr;
                }

                XmlNodeList pNodes = doc.GetElementsByTagName("p");
                if (pNodes == null || pNodes.Count == 0) return lines;

                for (int i = 0; i < pNodes.Count; i++)
                {
                    var p = pNodes[i] as XmlElement;
                    if (p == null) continue;

                    double pBegin, pEnd;
                    bool hasPBegin = TryParseTime(p.GetAttribute("begin"), tickRate, out pBegin);
                    bool hasPEnd = TryParseTime(p.GetAttribute("end"), tickRate, out pEnd);
                    double pDur;
                    if (!hasPEnd && hasPBegin && TryParseTime(p.GetAttribute("dur"), tickRate, out pDur) && pDur >= 0)
                    {
                        pEnd = pBegin + pDur;
                        hasPEnd = true;
                    }

                    var words = new List<Word>();
                    var lineTextSb = new StringBuilder();
                    CollectSpanWords(p, tickRate, hasPBegin ? pBegin : 0, words, lineTextSb);

                    string fullText = lineTextSb.Length > 0 ? lineTextSb.ToString().Trim() : (p.InnerText ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(fullText)) continue;

                    if (!hasPBegin && words.Count > 0)
                    {
                        pBegin = words[0].At;
                        hasPBegin = true;
                    }
                    if (!hasPBegin) continue;

                    if (!hasPEnd && words.Count > 0)
                    {
                        var last = words[words.Count - 1];
                        if (!double.IsInfinity(last.End))
                        {
                            pEnd = last.End;
                            hasPEnd = true;
                        }
                    }

                    var lineObj = new Line
                    {
                        At = Math.Max(0, pBegin),
                        End = hasPEnd ? Math.Max(pBegin, pEnd) : double.PositiveInfinity,
                        HasExplicitEnd = hasPEnd,
                        Text = fullText,
                        IsSilenceMarker = false,
                        TimingKind = words.Count > 0 ? LyricTimingKind.WordTimed : LyricTimingKind.LineTimed,
                        Words = words.ToArray()
                    };
                    lines.Add(lineObj);
                }

                lines.Sort((a, b) => a.At.CompareTo(b.At));
                for (int i = 0; i + 1 < lines.Count; i++)
                {
                    if (double.IsInfinity(lines[i].End))
                        lines[i].End = Math.Max(lines[i].At, lines[i + 1].At);
                }
            }
            catch (XmlException) { return new List<Line>(); }
            catch (InvalidOperationException) { return new List<Line>(); }

            return lines;
        }

        static void CollectSpanWords(XmlElement parent, double tickRate, double fallbackAt, List<Word> words, StringBuilder lineText)
        {
            foreach (XmlNode child in parent.ChildNodes)
            {
                if (child.NodeType == XmlNodeType.Text || child.NodeType == XmlNodeType.SignificantWhitespace)
                {
                    string txt = (child.Value ?? "").Trim();
                    if (txt.Length > 0)
                    {
                        if (lineText.Length > 0) lineText.Append(' ');
                        lineText.Append(txt);
                    }
                }
                else if (child is XmlElement)
                {
                    var el = (XmlElement)child;
                    if (string.Equals(el.LocalName, "span", StringComparison.OrdinalIgnoreCase))
                    {
                        double wStart, wEnd;
                        bool hasBegin = TryParseTime(el.GetAttribute("begin"), tickRate, out wStart);
                        bool hasEnd = TryParseTime(el.GetAttribute("end"), tickRate, out wEnd);
                        double wDur;
                        if (!hasEnd && hasBegin && TryParseTime(el.GetAttribute("dur"), tickRate, out wDur) && wDur >= 0)
                        {
                            wEnd = wStart + wDur;
                            hasEnd = true;
                        }

                        string spanText = (el.InnerText ?? "").Trim();
                        if (!string.IsNullOrWhiteSpace(spanText))
                        {
                            if (lineText.Length > 0) lineText.Append(' ');
                            lineText.Append(spanText);

                            if (hasBegin)
                            {
                                double prevAt = words.Count > 0 ? words[words.Count - 1].At : 0;
                                double safeAt = Math.Max(prevAt, wStart);
                                words.Add(new Word
                                {
                                    At = safeAt,
                                    End = hasEnd ? Math.Max(safeAt, wEnd) : double.PositiveInfinity,
                                    HasExplicitEnd = hasEnd,
                                    IsEstimated = false,
                                    Text = spanText
                                });
                            }
                        }
                    }
                    else
                    {
                        CollectSpanWords(el, tickRate, fallbackAt, words, lineText);
                    }
                }
            }
        }

        public static bool TryParseTime(string raw, double tickRate, out double seconds)
        {
            seconds = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim();

            if (s.EndsWith("ms", StringComparison.OrdinalIgnoreCase))
            {
                double ms;
                if (double.TryParse(s.Substring(0, s.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out ms) && ms >= 0)
                {
                    seconds = ms / 1000.0;
                    return true;
                }
                return false;
            }
            if (s.EndsWith("s", StringComparison.OrdinalIgnoreCase))
            {
                double sec;
                if (double.TryParse(s.Substring(0, s.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out sec) && sec >= 0)
                {
                    seconds = sec;
                    return true;
                }
                return false;
            }
            if (s.EndsWith("t", StringComparison.OrdinalIgnoreCase))
            {
                double ticks;
                if (double.TryParse(s.Substring(0, s.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out ticks) && ticks >= 0)
                {
                    seconds = ticks / Math.Max(1.0, tickRate);
                    return true;
                }
                return false;
            }

            string[] parts = s.Split(':');
            if (parts.Length == 3)
            {
                double hh, mm, ss;
                if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out hh)
                    && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out mm)
                    && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out ss)
                    && hh >= 0 && mm >= 0 && ss >= 0)
                {
                    seconds = hh * 3600.0 + mm * 60.0 + ss;
                    return true;
                }
            }
            else if (parts.Length == 2)
            {
                double mm, ss;
                if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out mm)
                    && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out ss)
                    && mm >= 0 && ss >= 0)
                {
                    seconds = mm * 60.0 + ss;
                    return true;
                }
            }
            else if (parts.Length == 1)
            {
                double secOnly;
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out secOnly) && secOnly >= 0)
                {
                    seconds = secOnly;
                    return true;
                }
            }
            return false;
        }
    }
}
