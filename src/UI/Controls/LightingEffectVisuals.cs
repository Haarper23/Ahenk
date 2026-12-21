using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Services.Lighting;
using Ahenk.UI.Theme;

namespace Ahenk.UI.Controls
{
    internal sealed class LightingEffectDescriptor
    {
        public string ModeName { get; set; }
        public string Category { get; set; }
        public string ShortSummary { get; set; }
        public string ActiveParametersLabel { get; set; }
        public Color PrimaryTint { get; set; }
        public Color SecondaryTint { get; set; }
    }

    // Shared procedural vector mini-previews and metadata for all 19 AHENK lighting effects (Phase 7.5.7).
    // Lightweight frozen DrawingImages ensure zero idle CPU/GPU cost on gallery cards.
    internal static class LightingEffectVisuals
    {
        static readonly Dictionary<string, LightingEffectDescriptor> Metadata = BuildMetadata();
        static readonly Dictionary<string, DrawingImage> PreviewCache = new Dictionary<string, DrawingImage>(StringComparer.OrdinalIgnoreCase);

        static Dictionary<string, LightingEffectDescriptor> BuildMetadata()
        {
            var d = new Dictionary<string, LightingEffectDescriptor>(StringComparer.OrdinalIgnoreCase);
            Action<string, string, string, string, string, string> add = delegate(string mode, string cat, string summary, string paramLbl, string c1, string c2)
            {
                d[mode] = new LightingEffectDescriptor
                {
                    ModeName = mode,
                    Category = cat,
                    ShortSummary = summary,
                    ActiveParametersLabel = paramLbl,
                    PrimaryTint = (Color)ColorConverter.ConvertFromString(c1),
                    SecondaryTint = (Color)ColorConverter.ConvertFromString(c2)
                };
            };

            add("Music Sync", "Ritmik", "Çok bantlı bas, orta ve tiz kenar tepkisi", "Bas · Vuruş · Hareket", "#63E6BE", "#8F84FF");
            add("Aurora", "Atmosferik", "Karşı yönlerde süzülen kuzey ışığı perdeleri", "Hız · Yayılım · Parıltı", "#5BE4C3", "#64B5FF");
            add("Silk Current", "Atmosferik", "Bas halesi ve iki yöne akan ipek şeritleri", "Hareket · Hız · Genişlik", "#58E0D4", "#F4A97A");
            add("Nebula", "Atmosferik", "Yavaş sürüklenen çok katmanlı kozmik bulutsu", "Yumuşaklık · Derinlik", "#A58BFF", "#55DFC7");
            add("Eclipse", "Sinematik", "Karanlık tutulma halkası etrafında dönen korona", "Kontrast · Yörünge · Parıltı", "#F4B06E", "#6F7AD9");
            add("Photon", "Ritmik", "Vuruşlarda kenar boyunca kayıp sönen enerji paketleri", "Vuruş · Hız · Hareket", "#7CF4D8", "#FF91C2");
            add("Solar Flare", "Ritmik", "Bas darbelerinde kutuplardan yayılan sıcak patlama", "Bas · Güç · Dalga Genişliği", "#FFB562", "#FF6E7F");
            add("Velvet", "Minimal", "OLED ekranlar için göz yormayan kadife hale", "Yumuşaklık · Düşük Çekirdek", "#C89BFF", "#6BC8D8");
            add("Horizon", "Uzamsal", "Çoklu monitörler arasında kesintisiz şafak ufku", "Yatay Akış · Yayılım", "#F4B878", "#65D8C6");
            add("Chromatic Tide", "Uzamsal", "Bas, orta ve tizi ayıran üçlü zıt renk akıntısı", "Çoklu Bant · Hız", "#64E8C6", "#FF7FB0");
            add("Twin Comets", "Uzamsal", "Zıt yönlerde dönen iki parlak kuyruklu iz", "Yörünge · Hareket · Parıltı", "#F5B870", "#76B6FF");
            add("Prism Tide", "Sinematik", "Üç renk şeridini ayrı ayrı süzen prizma dalgası", "Renk Sayısı · Yumuşaklık", "#7CE0FF", "#F08DFF");
            add("Bass Pulse", "Ritmik", "Seçili kaynaktan kenarlara yayılan bas halkası", "Kaynak · Yayılım Hızı", "#FF9B72", "#FFD180");
            add("Liquid Flow", "Atmosferik", "Birleşip ayrılan organik akışkan ışık kütleleri", "Hareket · Viskozite", "#68F0C4", "#5CA8FF");
            add("Spectrum", "Ritmik", "Gerçek 16 FFT bandının bölgesel kenar dağılımı", "16 Bant FFT · Düzen", "#5CE8CE", "#B085FF");
            add("Breathing", "Minimal", "Sakin nefes temposunda kalınlık ve parıltı döngüsü", "Nefes Süresi · Parıltı", "#8AD8FF", "#97E8C2");
            add("Cinematic", "Sinematik", "Derin karanlık boşluklarla yüksek sinematik kontrast", "Dinamik Aralık · Odak", "#F2A868", "#5E72C6");
            add("Ambient", "Minimal", "Çalışma odaklanması için ultra yumuşak arka plan", "Sakinlik · Düşük Çekirdek", "#8BC6D8", "#9CA6CE");
            add("Static", "Minimal", "Sıfır hareketli sabit 1–5 renkli gradyan çerçeve", "Renk · Parlaklık · Kalınlık", "#7ED8C2", "#9D8BF4");
            add("Polar Silk", "Atmosferik", "Üst ve alt kenarda zıt yönlü ipek bant akışı", "Karşıt Akım · İpek", "#8FE3FF", "#C4B5FD");
            add("Gravity Waves", "Dinamik", "Bas darbesiyle iki kanada açılan ağırlık dalgaları", "Bas Çekimi · Çift Dalga", "#5CD8A5", "#60A5FA");
            add("Liquid Metal", "Dinamik", "Hızlı speküler vurgulu gümüşi cıva yansıması", "Yüksek Vurgu · Akıcı", "#E2E8F0", "#38BDF8");
            add("Supernova", "Dinamik", "Patlama darbesi ve 4 ikincil ışık parçacığı", "Tepe Patlama · Yüksek Enerji", "#FDE047", "#F43F5E");
            add("Velvet Night", "Sinematik", "Gece dinlemeleri için düşük yorgunluklu kadife ışık", "Ultra Yumuşak · Konfor", "#7C3AED", "#EC4899");
            return d;
        }

        public static LightingEffectDescriptor GetDescriptor(string modeName)
        {
            LightingEffectDescriptor desc;
            if (!string.IsNullOrEmpty(modeName) && Metadata.TryGetValue(modeName, out desc))
                return desc;
            return new LightingEffectDescriptor
            {
                ModeName = modeName ?? "Music Sync",
                Category = "Ritmik",
                ShortSummary = "Müzikle uyumlu çevresel kenar aydınlatması",
                ActiveParametersLabel = "Parlaklık · Hareket",
                PrimaryTint = AhenkTokens.DefaultAccent,
                SecondaryTint = Color.FromRgb(108, 178, 224)
            };
        }

        public static string[] Categories
        {
            get { return new[] { "Tümü", "Favoriler", "Son Kullanılan", "Atmosferik", "Ritmik", "Sinematik", "Minimal", "Uzamsal" }; }
        }

        public static DrawingImage GetPreviewImage(string modeName)
        {
            string key = modeName ?? "Music Sync";
            DrawingImage img;
            if (PreviewCache.TryGetValue(key, out img))
                return img;

            var desc = GetDescriptor(key);
            Color c1 = desc.PrimaryTint;
            Color c2 = desc.SecondaryTint;
            var group = new DrawingGroup();

            using (var dc = group.Open())
            {
                const double w = 72.0;
                const double h = 28.0;
                dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(Color.FromRgb(8, 10, 15)), null, new Rect(0, 0, w, h), 5, 5);

                if (string.Equals(key, "Eclipse", StringComparison.OrdinalIgnoreCase))
                {
                    var ring = new LinearGradientBrush(c1, c2, 35);
                    ring.Freeze();
                    dc.DrawEllipse(null, new Pen(ring, 2.2), new Point(w * 0.5, h * 0.5), 9.5, 9.5);
                    dc.DrawEllipse(AhenkDesignSystem.FrozenBrush(Color.FromRgb(5, 6, 9)), null, new Point(w * 0.5, h * 0.5), 7.4, 7.4);
                }
                else if (string.Equals(key, "Nebula", StringComparison.OrdinalIgnoreCase) || string.Equals(key, "Velvet", StringComparison.OrdinalIgnoreCase))
                {
                    DrawGlowOrb(dc, w * 0.30, h * 0.45, 18, 12, c1, 0.72);
                    DrawGlowOrb(dc, w * 0.70, h * 0.58, 18, 11, c2, 0.65);
                }
                else if (string.Equals(key, "Photon", StringComparison.OrdinalIgnoreCase))
                {
                    var trail = new LinearGradientBrush(Color.FromArgb(0, c1.R, c1.G, c1.B), c1, 0);
                    trail.Freeze();
                    dc.DrawRoundedRectangle(trail, null, new Rect(10, 12, 34, 4), 2, 2);
                    dc.DrawEllipse(AhenkDesignSystem.FrozenBrush(Colors.White), null, new Point(45, 14), 3.0, 3.0);
                    dc.DrawEllipse(AhenkDesignSystem.FrozenBrush(c2, 0.85), null, new Point(58, 19), 2.2, 2.2);
                }
                else if (string.Equals(key, "Solar Flare", StringComparison.OrdinalIgnoreCase))
                {
                    DrawGlowOrb(dc, w * 0.5, h * 0.92, 26, 15, c1, 0.88);
                    DrawGlowOrb(dc, w * 0.5, h * 0.08, 18, 10, c2, 0.65);
                }
                else if (string.Equals(key, "Silk Current", StringComparison.OrdinalIgnoreCase) || string.Equals(key, "Aurora", StringComparison.OrdinalIgnoreCase))
                {
                    var g = Geometry.Parse("M 4,18 C 18,5 30,23 44,10 C 54,3 62,19 68,12");
                    g.Freeze();
                    var ribbon = new LinearGradientBrush(c1, c2, 0);
                    ribbon.Freeze();
                    dc.DrawGeometry(null, new Pen(ribbon, 3.2), g);
                    dc.DrawGeometry(null, new Pen(AhenkDesignSystem.FrozenBrush(Colors.White, 0.55), 1.1), g);
                }
                else if (string.Equals(key, "Horizon", StringComparison.OrdinalIgnoreCase))
                {
                    var hor = new LinearGradientBrush(c1, c2, 0);
                    hor.Freeze();
                    dc.DrawRectangle(hor, null, new Rect(4, h - 7, w - 8, 4));
                    DrawGlowOrb(dc, w * 0.5, h - 5, 28, 9, c1, 0.65);
                }
                else if (string.Equals(key, "Chromatic Tide", StringComparison.OrdinalIgnoreCase) || string.Equals(key, "Prism Tide", StringComparison.OrdinalIgnoreCase))
                {
                    dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(c1, 0.9), null, new Rect(6, 6, 42, 3.5), 1.5, 1.5);
                    dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(c2, 0.9), null, new Rect(22, 12.5, 44, 3.5), 1.5, 1.5);
                    dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(ColorScience.LerpOklab(c1, c2, 0.5), 0.9), null, new Rect(10, 19, 36, 3.5), 1.5, 1.5);
                }
                else if (string.Equals(key, "Spectrum", StringComparison.OrdinalIgnoreCase))
                {
                    double[] heights = { 8, 14, 19, 12, 17, 10, 15, 7 };
                    for (int i = 0; i < heights.Length; i++)
                    {
                        Color col = ColorScience.LerpOklab(c1, c2, i / 7.0);
                        double bh = heights[i];
                        dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(col, 0.95), null, new Rect(8 + i * 7.5, h - 4 - bh, 4.5, bh), 1.5, 1.5);
                    }
                }
                else if (string.Equals(key, "Twin Comets", StringComparison.OrdinalIgnoreCase))
                {
                    dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(c1, 0.9), null, new Rect(8, 7, 36, 3.5), 1.7, 1.7);
                    dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(c2, 0.9), null, new Rect(28, 17, 36, 3.5), 1.7, 1.7);
                }
                else if (string.Equals(key, "Static", StringComparison.OrdinalIgnoreCase))
                {
                    var borderGrad = new LinearGradientBrush(c1, c2, 0);
                    borderGrad.Freeze();
                    dc.DrawRoundedRectangle(null, new Pen(borderGrad, 2.2), new Rect(3, 3, w - 6, h - 6), 4, 4);
                }
                else if (string.Equals(key, "Polar Silk", StringComparison.OrdinalIgnoreCase))
                {
                    var g1 = new LinearGradientBrush(c1, Color.FromArgb(0, c1.R, c1.G, c1.B), 0);
                    g1.Freeze();
                    var g2 = new LinearGradientBrush(Color.FromArgb(0, c2.R, c2.G, c2.B), c2, 0);
                    g2.Freeze();
                    dc.DrawRoundedRectangle(g1, null, new Rect(5, 4, 46, 3.5), 1.7, 1.7);
                    dc.DrawRoundedRectangle(g2, null, new Rect(21, h - 7.5, 46, 3.5), 1.7, 1.7);
                }
                else if (string.Equals(key, "Gravity Waves", StringComparison.OrdinalIgnoreCase))
                {
                    DrawGlowOrb(dc, w * 0.5, h * 0.72, 20, 9, c1, 0.85);
                    DrawGlowOrb(dc, w * 0.20, h * 0.60, 11, 7, c2, 0.65);
                    DrawGlowOrb(dc, w * 0.80, h * 0.60, 11, 7, c2, 0.65);
                }
                else if (string.Equals(key, "Liquid Metal", StringComparison.OrdinalIgnoreCase))
                {
                    var sheen = new LinearGradientBrush(c1, c2, 18);
                    sheen.Freeze();
                    dc.DrawRoundedRectangle(sheen, null, new Rect(8, 10, w - 16, 8), 4, 4);
                    dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(Colors.White, 0.78), null, new Rect(18, 12, 26, 2.5), 1.2, 1.2);
                }
                else if (string.Equals(key, "Supernova", StringComparison.OrdinalIgnoreCase))
                {
                    DrawGlowOrb(dc, w * 0.5, h * 0.5, 16, 13, c1, 0.90);
                    dc.DrawEllipse(AhenkDesignSystem.FrozenBrush(Colors.White, 0.95), null, new Point(w * 0.5, h * 0.5), 3.6, 3.6);
                    dc.DrawEllipse(AhenkDesignSystem.FrozenBrush(c2, 0.85), null, new Point(w * 0.22, h * 0.30), 2.0, 2.0);
                    dc.DrawEllipse(AhenkDesignSystem.FrozenBrush(c2, 0.85), null, new Point(w * 0.78, h * 0.70), 2.0, 2.0);
                }
                else if (string.Equals(key, "Velvet Night", StringComparison.OrdinalIgnoreCase))
                {
                    DrawGlowOrb(dc, w * 0.34, h * 0.56, 22, 12, c1, 0.55);
                    DrawGlowOrb(dc, w * 0.68, h * 0.48, 18, 10, c2, 0.45);
                }
                else
                {
                    // Music Sync / Bass Pulse / Liquid Flow / Breathing / Cinematic / Ambient
                    DrawGlowOrb(dc, w * 0.25, h * 0.5, 15, 10, c1, 0.80);
                    DrawGlowOrb(dc, w * 0.72, h * 0.45, 15, 10, c2, 0.78);
                    dc.DrawEllipse(null, new Pen(AhenkDesignSystem.FrozenBrush(Colors.White, 0.42), 1.1), new Point(w * 0.5, h * 0.5), 10, 6);
                }
            }

            group.Freeze();
            img = new DrawingImage(group);
            img.Freeze();
            PreviewCache[key] = img;
            return img;
        }

        static void DrawGlowOrb(DrawingContext dc, double cx, double cy, double rx, double ry, Color c, double opacity)
        {
            var g = new RadialGradientBrush(
                Color.FromArgb((byte)Math.Round(255 * opacity), c.R, c.G, c.B),
                Color.FromArgb(0, c.R, c.G, c.B));
            g.Freeze();
            dc.DrawEllipse(g, null, new Point(cx, cy), rx, ry);
        }
    }

    // Shared 24 FPS live animated effect preview for Quick Controls & Light Studio cards (Phase 9.9.7).
    // Only ticks while at least one preview is visible & hovered/selected; honors ReducedMotion & cleans up on Unloaded.
    internal sealed class AnimatedEffectPreview : FrameworkElement
    {
        static readonly List<AnimatedEffectPreview> ActiveInstances = new List<AnimatedEffectPreview>();
        static System.Windows.Threading.DispatcherTimer sharedTimer;
        static double sharedPhaseSec;

        readonly string modeName;
        readonly Color c1;
        readonly Color c2;
        bool isAnimating;
        bool reducedMotion;
        double localPhase;

        public string ModeName { get { return modeName; } }

        public AnimatedEffectPreview(string mode)
        {
            modeName = mode ?? "Music Sync";
            var desc = LightingEffectVisuals.GetDescriptor(modeName);
            c1 = desc.PrimaryTint;
            c2 = desc.SecondaryTint;
            Height = 29;
            ClipToBounds = true;
            IsHitTestVisible = false;
            Unloaded += delegate { SetAnimating(false); };
        }

        public void SetReducedMotion(bool reduced)
        {
            reducedMotion = reduced;
            if (reduced) SetAnimating(false);
        }

        public void SetAnimating(bool animate)
        {
            bool want = animate && !reducedMotion && !string.Equals(modeName, "Static", StringComparison.OrdinalIgnoreCase);
            if (isAnimating == want) return;
            isAnimating = want;
            if (want)
            {
                if (!ActiveInstances.Contains(this)) ActiveInstances.Add(this);
                EnsureTimer();
            }
            else
            {
                ActiveInstances.Remove(this);
                StopTimerIfIdle();
            }
        }

        internal void SetPhaseForTest(double phaseSec)
        {
            localPhase = phaseSec;
            InvalidateVisual();
        }

        static void EnsureTimer()
        {
            if (sharedTimer != null) return;
            sharedTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(42) }; // ~24 FPS
            sharedTimer.Tick += delegate
            {
                sharedPhaseSec += 0.042;
                for (int i = ActiveInstances.Count - 1; i >= 0; i--)
                {
                    var inst = ActiveInstances[i];
                    if (!inst.IsVisible)
                    {
                        inst.isAnimating = false;
                        ActiveInstances.RemoveAt(i);
                        continue;
                    }
                    inst.localPhase = sharedPhaseSec;
                    inst.InvalidateVisual();
                }
                StopTimerIfIdle();
            };
            sharedTimer.Start();
        }

        static void StopTimerIfIdle()
        {
            if (ActiveInstances.Count == 0 && sharedTimer != null)
            {
                sharedTimer.Stop();
                sharedTimer = null;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth > 2 ? ActualWidth : 72.0;
            double h = ActualHeight > 2 ? ActualHeight : 29.0;
            dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(Color.FromRgb(8, 10, 15)), null, new Rect(0, 0, w, h), 5, 5);

            double p = localPhase;
            if (string.Equals(modeName, "Spectrum", StringComparison.OrdinalIgnoreCase))
            {
                int bars = 9;
                double bw = Math.Max(2.5, (w - 14) / bars - 2.0);
                for (int i = 0; i < bars; i++)
                {
                    double amp = 0.28 + 0.65 * Math.Abs(Math.Sin(p * 3.2 + i * 0.72));
                    double bh = Math.Max(4.0, (h - 6.0) * amp);
                    Color col = i % 2 == 0 ? c1 : c2;
                    dc.DrawRoundedRectangle(AhenkDesignSystem.FrozenBrush(col, 0.88), null,
                        new Rect(7 + i * (bw + 2.0), h - 3.0 - bh, bw, bh), 1.5, 1.5);
                }
            }
            else if (string.Equals(modeName, "Aurora", StringComparison.OrdinalIgnoreCase) || string.Equals(modeName, "Silk Current", StringComparison.OrdinalIgnoreCase))
            {
                double shift = Math.Sin(p * 1.8) * (w * 0.16);
                DrawOrb(dc, w * 0.32 + shift, h * 0.48, w * 0.34, h * 0.52, c1, 0.78);
                DrawOrb(dc, w * 0.68 - shift, h * 0.56, w * 0.34, h * 0.48, c2, 0.72);
            }
            else if (string.Equals(modeName, "Eclipse", StringComparison.OrdinalIgnoreCase))
            {
                double ang = p * 2.1;
                double cx = w * 0.5, cy = h * 0.5;
                dc.DrawEllipse(null, new Pen(AhenkDesignSystem.FrozenBrush(c1, 0.82), 2.0), new Point(cx, cy), 9.5, 9.5);
                dc.DrawEllipse(AhenkDesignSystem.FrozenBrush(c2, 0.95), null, new Point(cx + Math.Cos(ang) * 9.5, cy + Math.Sin(ang) * 9.5), 2.6, 2.6);
                dc.DrawEllipse(AhenkDesignSystem.FrozenBrush(Color.FromRgb(5, 6, 9)), null, new Point(cx, cy), 7.2, 7.2);
            }
            else if (string.Equals(modeName, "Photon", StringComparison.OrdinalIgnoreCase) || string.Equals(modeName, "Chromatic Tide", StringComparison.OrdinalIgnoreCase))
            {
                double t1 = ((p * 0.55) % 1.0) * (w - 16) + 8;
                double t2 = (((p * 0.55) + 0.5) % 1.0) * (w - 16) + 8;
                DrawOrb(dc, t1, h * 0.45, 12, 7, c1, 0.9);
                DrawOrb(dc, t2, h * 0.58, 12, 7, c2, 0.85);
            }
            else
            {
                // Music Sync, Bass Pulse, Nebula, Horizon, Velvet, Static
                double pulse = string.Equals(modeName, "Static", StringComparison.OrdinalIgnoreCase) ? 1.0 : (0.78 + 0.26 * Math.Sin(p * 3.6));
                double drift = string.Equals(modeName, "Static", StringComparison.OrdinalIgnoreCase) ? 0.0 : Math.Sin(p * 1.4) * 7.0;
                DrawOrb(dc, w * 0.30 + drift, h * 0.5, 16 * pulse, 10 * pulse, c1, 0.82);
                DrawOrb(dc, w * 0.72 - drift, h * 0.48, 16 * pulse, 10 * pulse, c2, 0.78);
                dc.DrawEllipse(null, new Pen(AhenkDesignSystem.FrozenBrush(Colors.White, 0.38 * pulse), 1.1), new Point(w * 0.5, h * 0.5), 10 * pulse, 6 * pulse);
            }
        }

        static void DrawOrb(DrawingContext dc, double cx, double cy, double rx, double ry, Color c, double opacity)
        {
            var g = new RadialGradientBrush(
                Color.FromArgb((byte)Math.Max(0, Math.Min(255, (int)Math.Round(255 * opacity))), c.R, c.G, c.B),
                Color.FromArgb(0, c.R, c.G, c.B));
            g.Freeze();
            dc.DrawEllipse(g, null, new Point(cx, cy), Math.Max(1.0, rx), Math.Max(1.0, ry));
        }
    }
}
