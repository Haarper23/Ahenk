using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.LyricsEngine
{
    internal enum LyricStoryEventType
    {
        None,
        Annotation,
        RepeatCounter,
        MemoryScan,
        Waveform,
        SearchCard,
        Notification
    }

    internal sealed class LyricStoryCue
    {
        public double Time { get; set; }
        public double Duration { get; set; }
        public double? End { get; set; }
        public LyricStoryEventType EventType { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public int RepeatCount { get; set; }
    }

    internal sealed class LyricStoryDocument
    {
        public int SchemaVersion { get; set; }
        public string TrackKey { get; set; }
        public List<LyricStoryCue> Cues { get; set; }

        public LyricStoryDocument()
        {
            SchemaVersion = 1;
            TrackKey = "";
            Cues = new List<LyricStoryCue>();
        }
    }

    internal sealed class StoryLoadResult
    {
        public bool Success { get; set; }
        public LyricStoryDocument Document { get; set; }
        public string ErrorMessage { get; set; }
        public bool FromCache { get; set; }
    }

    // Strict allowlisted Code Story schema parser & fallback auto-story synthesizer.
    // Rejects fractional/unknown schemaVersion, missing/non-array cues, negative/invalid timings,
    // external script/code fields, oversized inputs, and unsafe file paths.
    internal static class LyricStoryParser
    {
        public const int SupportedSchemaVersion = 1;
        public const int MaxJsonBytes = 65536;
        public const int MaxCueCount = 64;

        public static bool TryParseJson(string json, out LyricStoryDocument doc, out string error)
        {
            doc = null;
            error = "";
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Boş hikaye JSON verisi.";
                return false;
            }
            if (json.Length > MaxJsonBytes)
            {
                error = "Hikaye JSON boyutu sınırı (64 KB) aşıldı.";
                return false;
            }

            try
            {
                var ser = new JavaScriptSerializer();
                var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null)
                {
                    error = "Kök JSON nesnesi bekleniyordu.";
                    return false;
                }

                string unsafeKey;
                if (ContainsUnsafeKey(root, out unsafeKey))
                {
                    error = "Güvenli olmayan hikaye alanı reddedildi: " + unsafeKey;
                    return false;
                }

                object verObj;
                if (!root.TryGetValue("schemaVersion", out verObj) || verObj == null)
                {
                    error = "schemaVersion alanı eksik.";
                    return false;
                }
                // Reject fractional floats (e.g. 1.4), strings, booleans: require exact integer JSON token
                if (!(verObj is int || verObj is long))
                {
                    error = "schemaVersion tam sayı olmalıdır (ör. 1).";
                    return false;
                }
                long verLong = Convert.ToInt64(verObj);
                if (verLong != SupportedSchemaVersion)
                {
                    error = "Desteklenmeyen schemaVersion: " + verLong;
                    return false;
                }

                object cuesObj;
                if (!root.TryGetValue("cues", out cuesObj) || cuesObj == null)
                {
                    error = "cues dizisi eksik veya null.";
                    return false;
                }
                var arr = cuesObj as object[];
                if (arr == null)
                {
                    error = "cues alanı geçerli bir JSON dizisi olmalıdır.";
                    return false;
                }
                if (arr.Length > MaxCueCount)
                {
                    error = "Cue sayısı üst sınırı (64) aşıldı.";
                    return false;
                }

                var result = new LyricStoryDocument { SchemaVersion = (int)verLong };
                object keyObj;
                if (root.TryGetValue("trackKey", out keyObj) && keyObj != null)
                {
                    if (!(keyObj is string))
                    {
                        error = "trackKey alanı metin olmalıdır.";
                        return false;
                    }
                    result.TrackKey = SanitizeText((string)keyObj, 96);
                }

                for (int i = 0; i < arr.Length; i++)
                {
                    var item = arr[i] as Dictionary<string, object>;
                    if (item == null)
                    {
                        error = "cues[" + i + "] geçerli bir JSON nesnesi olmalıdır.";
                        return false;
                    }
                    LyricStoryCue cue;
                    string cueErr;
                    if (!TryParseCue(item, i, out cue, out cueErr))
                    {
                        error = cueErr;
                        return false;
                    }
                    result.Cues.Add(cue);
                }

                result.Cues.Sort((a, b) => a.Time.CompareTo(b.Time));
                doc = result;
                return true;
            }
            catch (Exception ex)
            {
                error = "JSON ayrıştırma hatası: " + ex.Message;
                return false;
            }
        }

        static bool ContainsUnsafeKey(Dictionary<string, object> dict, out string badKey)
        {
            badKey = "";
            if (dict == null) return false;
            foreach (var kv in dict)
            {
                string k = kv.Key ?? "";
                if (string.Equals(k, "script", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "eval", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "command", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "exec", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "shell", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "executable", StringComparison.OrdinalIgnoreCase))
                {
                    badKey = k;
                    return true;
                }
                var sub = kv.Value as Dictionary<string, object>;
                if (sub != null && ContainsUnsafeKey(sub, out badKey)) return true;
                var arr = kv.Value as object[];
                if (arr != null)
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var el = arr[i] as Dictionary<string, object>;
                        if (el != null && ContainsUnsafeKey(el, out badKey)) return true;
                    }
                }
            }
            return false;
        }

        static bool TryParseNumeric(object obj, out double val)
        {
            val = 0;
            if (obj == null || obj is bool || obj is string) return false;
            if (!(obj is int || obj is long || obj is double || obj is float || obj is decimal)) return false;
            val = Convert.ToDouble(obj);
            return !double.IsNaN(val) && !double.IsInfinity(val);
        }

        static bool TryParseCue(Dictionary<string, object> item, int index, out LyricStoryCue cue, out string error)
        {
            cue = null;
            error = "";
            object tObj;
            double time;
            if (!item.TryGetValue("time", out tObj) || !TryParseNumeric(tObj, out time) || time < 0)
            {
                error = "cues[" + index + "].time sıfır veya pozitif geçerli bir sayı olmalıdır.";
                return false;
            }

            object typeObj;
            if (!item.TryGetValue("eventType", out typeObj) || !(typeObj is string))
            {
                error = "cues[" + index + "].eventType eksik veya metin değil.";
                return false;
            }
            LyricStoryEventType ev = ParseEventType((string)typeObj);
            if (ev == LyricStoryEventType.None)
            {
                error = "cues[" + index + "].eventType desteklenmiyor: " + typeObj;
                return false;
            }

            double dur = 3.2;
            object durObj;
            if (item.TryGetValue("duration", out durObj) && durObj != null)
            {
                double d;
                if (!TryParseNumeric(durObj, out d) || d <= 0 || d > 3600.0)
                {
                    error = "cues[" + index + "].duration pozitif ve 3600 saniyeden küçük olmalıdır.";
                    return false;
                }
                dur = d;
            }

            double? endVal = null;
            object endObj;
            if (item.TryGetValue("end", out endObj) && endObj != null)
            {
                double e;
                if (!TryParseNumeric(endObj, out e) || e < time || (e - time) > 3600.0)
                {
                    error = "cues[" + index + "].end değeri time değerinden büyük/eşit ve en fazla 3600 sn uzunluğunda olmalıdır.";
                    return false;
                }
                endVal = e;
                // Explicit end always defines exact span without silent 15s clamping
                dur = Math.Max(0.05, e - time);
            }

            int rep = 0;
            object repObj;
            if (item.TryGetValue("repeatCount", out repObj) && repObj != null)
            {
                double r;
                if (!TryParseNumeric(repObj, out r) || r < 0)
                {
                    error = "cues[" + index + "].repeatCount geçersiz.";
                    return false;
                }
                rep = Math.Max(0, Math.Min(99, (int)Math.Round(r)));
            }

            object titleObj, subObj;
            string title = "";
            if (item.TryGetValue("title", out titleObj) && titleObj != null)
            {
                if (!(titleObj is string)) { error = "cues[" + index + "].title metin olmalıdır."; return false; }
                title = SanitizeText((string)titleObj, 48);
            }
            string sub = "";
            if (item.TryGetValue("subtitle", out subObj) && subObj != null)
            {
                if (!(subObj is string)) { error = "cues[" + index + "].subtitle metin olmalıdır."; return false; }
                sub = SanitizeText((string)subObj, 64);
            }

            cue = new LyricStoryCue
            {
                Time = time,
                Duration = dur,
                End = endVal,
                EventType = ev,
                Title = title,
                Subtitle = sub,
                RepeatCount = rep
            };
            return true;
        }

        static LyricStoryEventType ParseEventType(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return LyricStoryEventType.None;
            string s = raw.Trim();
            if (string.Equals(s, "Annotation", StringComparison.OrdinalIgnoreCase)) return LyricStoryEventType.Annotation;
            if (string.Equals(s, "RepeatCounter", StringComparison.OrdinalIgnoreCase)) return LyricStoryEventType.RepeatCounter;
            if (string.Equals(s, "MemoryScan", StringComparison.OrdinalIgnoreCase)) return LyricStoryEventType.MemoryScan;
            if (string.Equals(s, "Waveform", StringComparison.OrdinalIgnoreCase)) return LyricStoryEventType.Waveform;
            if (string.Equals(s, "SearchCard", StringComparison.OrdinalIgnoreCase)) return LyricStoryEventType.SearchCard;
            if (string.Equals(s, "Notification", StringComparison.OrdinalIgnoreCase)) return LyricStoryEventType.Notification;
            return LyricStoryEventType.None;
        }

        static string SanitizeText(string s, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string clean = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return clean.Length <= maxLen ? clean : clean.Substring(0, maxLen);
        }

        // Derives safe, zero-I/O decorative IDE story cues directly from track lyrics when no custom story exists.
        public static LyricStoryDocument BuildAutoStory(List<Line> lines, string trackKey)
        {
            var doc = new LyricStoryDocument { SchemaVersion = 1, TrackKey = trackKey ?? "" };
            if (lines == null || lines.Count == 0) return doc;

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Count && doc.Cues.Count < MaxCueCount; i++)
            {
                var line = lines[i];
                if (line == null) continue;
                if (line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text))
                {
                    doc.Cues.Add(new LyricStoryCue
                    {
                        Time = line.At,
                        Duration = 3.5,
                        EventType = LyricStoryEventType.Waveform,
                        Title = "Enstrümantal Geçiş",
                        Subtitle = "Akustik ara bölüm"
                    });
                    continue;
                }

                string norm = line.Text.Trim();
                int seen;
                counts.TryGetValue(norm, out seen);
                seen++;
                counts[norm] = seen;

                if (seen >= 2)
                {
                    doc.Cues.Add(new LyricStoryCue
                    {
                        Time = line.At,
                        Duration = 2.8,
                        EventType = LyricStoryEventType.RepeatCounter,
                        Title = "Nakarat Motifi",
                        Subtitle = "Tekrar eden dize",
                        RepeatCount = seen
                    });
                }
                else if (i > 0 && (line.At - lines[i - 1].At) >= 5.5)
                {
                    doc.Cues.Add(new LyricStoryCue
                    {
                        Time = Math.Max(0, lines[i - 1].At + 2.0),
                        Duration = Math.Min(4.5, (line.At - lines[i - 1].At) * 0.7),
                        EventType = LyricStoryEventType.Waveform,
                        Title = "Müzik Köprüsü",
                        Subtitle = "Enstrümantal geçiş"
                    });
                }
            }
            return doc;
        }
    }

    // Off-render-thread local JSON Story loader with path safety, mtime caching, and TrackKey verification.
    internal sealed class LyricStoryStore
    {
        struct CachedStory
        {
            public DateTime LastWriteUtc;
            public LyricStoryDocument Document;
        }

        readonly Dictionary<string, CachedStory> cache = new Dictionary<string, CachedStory>(StringComparer.OrdinalIgnoreCase);

        public void InvalidateAll()
        {
            cache.Clear();
        }

        public StoryLoadResult LoadFromFile(string path, string activeTrackKey)
        {
            if (string.IsNullOrWhiteSpace(path))
                return new StoryLoadResult { Success = false, ErrorMessage = "Dosya yolu boş." };

            try
            {
                string full = Path.GetFullPath(path);
                if (!string.Equals(Path.GetExtension(full), ".json", StringComparison.OrdinalIgnoreCase))
                    return new StoryLoadResult { Success = false, ErrorMessage = "Yalnızca .json hikaye dosyaları desteklenir." };

                Uri u = new Uri(full);
                if (u.IsUnc)
                    return new StoryLoadResult { Success = false, ErrorMessage = "Ağ (UNC) yolları güvenlik nedeniyle engellendi." };

                string root = Path.GetPathRoot(full);
                if (!string.IsNullOrEmpty(root) && new DriveInfo(root).DriveType == DriveType.Network)
                    return new StoryLoadResult { Success = false, ErrorMessage = "Ağ sürücüleri desteklenmiyor." };

                var fi = new FileInfo(full);
                if (!fi.Exists)
                    return new StoryLoadResult { Success = false, ErrorMessage = "Hikaye dosyası bulunamadı." };
                if (fi.Length <= 0 || fi.Length > LyricStoryParser.MaxJsonBytes)
                    return new StoryLoadResult { Success = false, ErrorMessage = "Hikaye dosyası boyutu geçersiz (maks. 64 KB)." };

                DateTime mtime = fi.LastWriteTimeUtc;
                CachedStory hit;
                if (cache.TryGetValue(full, out hit) && hit.LastWriteUtc == mtime && hit.Document != null)
                    return ValidateTrackKey(hit.Document, activeTrackKey, true);

                string json = File.ReadAllText(full, System.Text.Encoding.UTF8);
                LyricStoryDocument doc;
                string parseErr;
                if (!LyricStoryParser.TryParseJson(json, out doc, out parseErr))
                    return new StoryLoadResult { Success = false, ErrorMessage = parseErr };

                cache[full] = new CachedStory { LastWriteUtc = mtime, Document = doc };
                return ValidateTrackKey(doc, activeTrackKey, false);
            }
            catch (Exception ex)
            {
                return new StoryLoadResult { Success = false, ErrorMessage = "Hikaye dosyası okunamadı: " + ex.Message };
            }
        }

        public static StoryLoadResult ValidateTrackKey(LyricStoryDocument doc, string activeTrackKey, bool fromCache)
        {
            if (doc == null)
                return new StoryLoadResult { Success = false, ErrorMessage = "Boş hikaye belgesi." };

            if (!string.IsNullOrWhiteSpace(doc.TrackKey) && !string.IsNullOrWhiteSpace(activeTrackKey)
                && !string.Equals(doc.TrackKey.Trim(), activeTrackKey.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return new StoryLoadResult
                {
                    Success = false,
                    ErrorMessage = "Hikaye dosyasındaki parça kimliği ('" + doc.TrackKey + "') çalan parça ile eşleşmiyor."
                };
            }

            return new StoryLoadResult { Success = true, Document = doc, FromCache = fromCache };
        }
    }

    internal static class LyricStoryRenderer
    {
        public static LyricStoryCue FindActiveCue(LyricStoryDocument doc, double mediaTime)
        {
            if (doc == null || doc.Cues == null || doc.Cues.Count == 0) return null;
            for (int i = doc.Cues.Count - 1; i >= 0; i--)
            {
                var c = doc.Cues[i];
                if (c == null) continue;
                double cueEnd = c.End.HasValue ? c.End.Value : (c.Time + c.Duration);
                if (mediaTime >= c.Time && mediaTime < cueEnd)
                    return c;
            }
            return null;
        }

        // Renders clean Story badge only when an explicit cue or meaningful section change is present
        // (avoids showing distracting percentage debug telemetry during standard verse playback).
        public static void RenderWidget(
            DrawingContext dc,
            LyricSafeArea safe,
            LyricFrameContext ctx,
            LyricStoryCue cue,
            Color accent,
            Color muted,
            Typeface monoFace)
        {
            if (dc == null || safe == null || ctx == null || ctx.IsDesktopOverlay) return;
            if (safe.Bounds.Width < 360 || safe.Bounds.Height < 220) return;

            bool meaningfulSection = ctx.Direction != null
                && (ctx.Typography == null || ctx.Typography.ShowStageMetadata)
                && (ctx.Direction.Section == MusicVisualSection.ChorusCandidate
                    || ctx.Direction.Section == MusicVisualSection.Instrumental
                    || ctx.Direction.Section == MusicVisualSection.BuildUp);

            if (cue == null && !meaningfulSection) return;

            string title = cue != null && !string.IsNullOrEmpty(cue.Title)
                ? cue.Title
                : ctx.Direction.LabelTr;
            string sub = cue != null && !string.IsNullOrEmpty(cue.Subtitle)
                ? cue.Subtitle
                : (!string.IsNullOrWhiteSpace(ctx.TrackTitle) ? ctx.TrackTitle : "Söz Akışı");
            if (cue != null && cue.EventType == LyricStoryEventType.RepeatCounter && cue.RepeatCount >= 2)
                sub = string.Format("Tekrar x{0}", cue.RepeatCount);

            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double chipW = Math.Min(232.0, safe.Bounds.Width * 0.34);
            double chipH = 38.0;
            double left = safe.Bounds.Right - chipW;
            double top = safe.Bounds.Top + 4.0;

            var bgBrush = LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(16, 20, 30), 0.72);
            var borderPen = LyricTypographyEngine.GetFrozenPen(accent, 0.38, 1.0);
            dc.DrawRoundedRectangle(bgBrush, borderPen, new Rect(left, top, chipW, chipH), 9, 9);

            var dotBrush = LyricTypographyEngine.GetFrozenBrush(accent, 0.92);
            dc.DrawEllipse(dotBrush, null, new Point(left + 12, top + chipH * 0.5), 3.0, 3.0);

            var tBlk = LyricLayoutEngine.MeasureAndFitBlock(title, monoFace, 10.5, 9.5,
                LyricTypographyEngine.GetFrozenBrush(accent, 0.95), chipW - 34, 15, TextAlignment.Left, dpi, safe, true);
            dc.DrawText(tBlk.Formatted, new Point(left + 22, top + 5));

            var sBlk = LyricLayoutEngine.MeasureAndFitBlock(sub, monoFace, 9.5, 8.5,
                LyricTypographyEngine.GetFrozenBrush(muted, 0.80), chipW - 34, 14, TextAlignment.Left, dpi, safe, true);
            dc.DrawText(sBlk.Formatted, new Point(left + 22, top + 20));

            if (cue != null && cue.EventType == LyricStoryEventType.Waveform)
            {
                for (int b = 0; b < 5; b++)
                {
                    double pulse = ctx.ReducedMotion
                        ? 0.55
                        : 0.30 + 0.70 * Math.Abs(Math.Sin(ctx.MediaTime * 4.5 + b * 0.9));
                    double bh = 4.0 + pulse * 10.0;
                    dc.DrawRectangle(dotBrush, null, new Rect(left + chipW - 32 + b * 5, top + chipH * 0.5 - bh * 0.5, 2.5, bh));
                }
            }
        }
    }
}
