using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.Theme
{
    internal static class AhenkTokens
    {
        public static readonly Color BgObsidian = Color.FromRgb(4, 5, 8);         // #040508
        public static readonly Color BgDeep = Color.FromRgb(6, 7, 9);             // #060709
        public static readonly Color BgBase = Color.FromRgb(9, 11, 16);           // #090B10
        public static readonly Color SurfacePrimary = Color.FromRgb(16, 19, 25);  // #101319
        public static readonly Color SurfaceSecondary = Color.FromRgb(23, 27, 34);// #171B22
        public static readonly Color SurfaceElevated = Color.FromRgb(32, 37, 46); // #20252E
        public static readonly Color SurfaceGlass = Color.FromArgb(204, 15, 18, 25);
        public static readonly Color BorderSubtle = Color.FromArgb(44, 255, 255, 255);
        public static readonly Color BorderGlow = Color.FromArgb(88, 255, 255, 255);
        public static readonly Color TextPrimary = Color.FromRgb(245, 245, 247);  // #F5F5F7
        public static readonly Color TextSecondary = Color.FromRgb(162, 168, 179);// #A2A8B3
        public static readonly Color TextMuted = Color.FromRgb(133, 140, 153);    // #858C99
        public static readonly Color DefaultAccent = Color.FromRgb(231, 184, 115);// #E7B873
        public static readonly Color Success = Color.FromRgb(114, 214, 161);      // #72D6A1
        public static readonly Color Warning = Color.FromRgb(234, 182, 103);      // #EAB667
        public static readonly Color Error = Color.FromRgb(237, 119, 119);        // #ED7777

        public const double SpaceXS = 4.0;
        public const double SpaceSM = 8.0;
        public const double SpaceMD = 12.0;
        public const double SpaceLG = 16.0;
        public const double SpaceXL = 24.0;
        public const double Space2XL = 32.0;

        public const double RadiusControl = 9.0;
        public const double RadiusCard = 16.0;
        public const double RadiusPanel = 20.0;
        public const double RadiusArt = 20.0;

        public const double FontHero = 36.0;
        public const double FontH1 = 22.0;
        public const double FontH2 = 16.0;
        public const double FontBody = 13.0;
        public const double FontCaption = 11.0;

        public const double IconSM = 14.0;
        public const double IconMD = 16.0;
        public const double IconLG = 20.0;

        public const int DurationMicroMs = 140;
        public const int DurationFocusMs = 240;
        public const int DurationLineMs = 420;
        public const int DurationAlbumMs = 620;
        public const int DurationAmbientMs = 1100;
    }

    internal struct AdaptivePaletteTokens
    {
        public Color PrimaryAccent;
        public Color SecondaryAccent;
        public Color DarkSupport;
        public Color ReadableOnDark;
        public Color SurfaceTint;
        public Color GlowTint;
        public double ContrastOnDark;
    }

    internal static class AhenkIcons
    {
        // Clean geometric wave-constellation emblem (24x24 viewbox) — zero emoji UI icons
        public const string WaveLogo = "M2,13 C5,5 7,19 10,12 C13,5 15,19 18,12 C20,7 21,11 22,10 M10,12 A1.3,1.3 0 1 1 9.9,12 M18,12 A1.3,1.3 0 1 1 17.9,12 M6,4 L10,12 L18,12";
        public const string NowPlaying = "M4,6 A2,2 0 0 1 6,4 L18,4 A2,2 0 0 1 20,6 L20,18 A2,2 0 0 1 18,20 L6,20 A2,2 0 0 1 4,18 Z M10,8.5 L16,12 L10,15.5 Z";
        public const string Lighting = "M12,3 L12,5 M5.6,5.6 L7,7 M3,12 L5,12 M19,12 L21,12 M17,7 L18.4,5.6 M8,12 A4,4 0 1 1 16,12 A4,4 0 0 1 14,15.5 L14,18 L10,18 L10,15.5 A4,4 0 0 1 8,12 Z";
        public const string Lyrics = "M4,7 L16,7 M4,12 L20,12 M4,17 L13,17";
        public const string Scenes = "M4,5 L10,5 L10,11 L4,11 Z M14,5 L20,5 L20,11 L14,11 Z M4,14 L10,14 L10,20 L4,20 Z M14,14 L20,14 L20,20 L14,20 Z";
        public const string Displays = "M2,5 L9,5 L9,15 L2,15 Z M10,4 L22,4 L22,16 L10,16 Z M8,19 L16,19";
        public const string MiniPlayer = "M3,5 L21,5 L21,19 L3,19 Z M12,11 L19,11 L19,17 L12,17 Z";
        public const string Settings = "M12,8 A4,4 0 1 1 12,16 A4,4 0 1 1 12,8 M12,2 L12,5 M12,19 L12,22 M2,12 L5,12 M19,12 L22,12 M4.9,4.9 L7.1,7.1 M16.9,16.9 L19.1,19.1 M4.9,19.1 L7.1,16.9 M16.9,7.1 L19.1,4.9";
        public const string Info = "M12,3 A9,9 0 1 1 12,21 A9,9 0 1 1 12,3 M12,10 L12,16 M12,7 L12,8";
        public const string Play = "M7,5 L19,12 L7,19 Z";
        public const string Pause = "M7,5 L10.5,5 L10.5,19 L7,19 Z M13.5,5 L17,5 L17,19 L13.5,19 Z";
        public const string Previous = "M6,6 L6,18 M18,6 L9,12 L18,18 Z";
        public const string Next = "M18,6 L18,18 M6,6 L15,12 L6,18 Z";
        public const string Fullscreen = "M4,9 L4,4 L9,4 M15,4 L20,4 L20,9 M20,15 L20,20 L15,20 M9,20 L4,20 L4,15";
        public const string PanelRight = "M3,4 L21,4 L21,20 L3,20 Z M14,4 L14,20";
        public const string Panorama = "M2,6 Q12,9 22,6 L22,18 Q12,15 2,18 Z";
        public const string Refresh = "M4,12 A8,8 0 0 1 19,8 M20,4 L20,9 L15,9 M20,12 A8,8 0 0 1 5,16 M4,20 L4,15 L9,15";
        public const string Search = "M10.5,4 A6.5,6.5 0 1 1 10.5,17 A6.5,6.5 0 1 1 10.5,4 M15.5,15.5 L20,20";
        public const string Folder = "M3,6 L9,6 L11,8 L21,8 L21,19 L3,19 Z";
        public const string Minimize = "M5,12 L19,12";
        public const string Maximize = "M5,5 L19,5 L19,19 L5,19 Z";
        public const string Close = "M6,6 L18,18 M18,6 L6,18";
        public const string Check = "M5,13 L10,18 L19,7";
    }

    internal static class AhenkDesignSystem
    {
        public static SolidColorBrush FrozenBrush(Color c, double opacity = 1.0)
        {
            byte a = (byte)Math.Max(0, Math.Min(255, Math.Round(c.A * opacity)));
            var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        public static Color ComputeAccessibleAccent(Color rawPrimary)
        {
            return ColorScience.LiftMinimumLuma(rawPrimary, 0.56);
        }

        // Derives WCAG-verified adaptive UI tokens from album art, guarding all-black, all-white,
        // washed-out monochrome, and over-saturated covers.
        public static AdaptivePaletteTokens ComputeAdaptivePaletteTokens(Ahenk.UI.Controls.AlbumPalette palette, bool useAlbum)
        {
            Color pRaw = (useAlbum && palette != null) ? palette.Primary : AhenkTokens.DefaultAccent;
            Color sRaw = (useAlbum && palette != null) ? palette.Secondary : Color.FromRgb(126, 178, 232);

            Oklab pLab = ColorScience.ToOklab(pRaw);
            Oklab sLab = ColorScience.ToOklab(sRaw);
            // Clamp extreme white blowout and ultra-crushed black
            pLab.L = Math.Max(0.42, Math.Min(0.84, pLab.L));
            sLab.L = Math.Max(0.38, Math.Min(0.82, sLab.L));
            // Lift nearly achromatic covers gently toward refined warm/cool tint while keeping restraint
            if (ColorScience.Chroma(pLab) < 0.025)
            {
                pLab.A = 0.028;
                pLab.B = 0.042;
            }
            if (ColorScience.Chroma(sLab) < 0.025)
            {
                sLab.A = -0.022;
                sLab.B = 0.036;
            }

            Color primary = ColorScience.FromOklab(pLab);
            Color secondary = ColorScience.FromOklab(sLab);
            Color readable = ColorScience.LiftMinimumLuma(primary, 0.62);
            double cr = ColorScience.ContrastRatio(readable, AhenkTokens.BgBase);
            if (cr < 4.5)
            {
                readable = ColorScience.LerpOklab(readable, AhenkTokens.TextPrimary, 0.55);
                cr = ColorScience.ContrastRatio(readable, AhenkTokens.BgBase);
            }

            Color darkSupport = ColorScience.LerpOklab(AhenkTokens.BgBase, secondary, 0.16);
            Color surfaceTint = ColorScience.LerpOklab(AhenkTokens.SurfacePrimary, primary, 0.10);
            return new AdaptivePaletteTokens
            {
                PrimaryAccent = primary,
                SecondaryAccent = secondary,
                DarkSupport = darkSupport,
                ReadableOnDark = readable,
                SurfaceTint = surfaceTint,
                GlowTint = ColorScience.AdjustColor(primary, 1.05, 1.02, 0.0),
                ContrastOnDark = cr
            };
        }

        public static Path CreateVectorIcon(string pathData, double size, Color color, double strokeThickness = 1.8)
        {
            var g = Geometry.Parse(pathData);
            g.Freeze();
            return new Path
            {
                Data = g,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Stroke = FrozenBrush(color),
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            };
        }

        public static Button CreatePrimaryButton(string text, Color accent)
        {
            var btn = new Button
            {
                Content = text,
                Foreground = FrozenBrush(AhenkTokens.BgDeep),
                Background = FrozenBrush(accent),
                BorderBrush = FrozenBrush(accent, 0.9),
                BorderThickness = new Thickness(1),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(14, 8, 14, 8),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            ApplyRoundedButtonTemplate(btn, accent, true);
            return btn;
        }

        public static Button CreateSecondaryButton(string text)
        {
            var btn = new Button
            {
                Content = text,
                Foreground = FrozenBrush(AhenkTokens.TextPrimary),
                Background = FrozenBrush(AhenkTokens.SurfaceElevated, 0.85),
                BorderBrush = FrozenBrush(AhenkTokens.BorderSubtle),
                BorderThickness = new Thickness(1),
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Padding = new Thickness(12, 7, 12, 7),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            ApplyRoundedButtonTemplate(btn, AhenkTokens.SurfaceElevated, false);
            return btn;
        }

        public static Button CreateIconButton(string iconData, string tooltip, double btnSize = 34, double iconSize = 15)
        {
            var btn = new Button
            {
                Width = btnSize,
                Height = btnSize,
                ToolTip = tooltip,
                Background = FrozenBrush(AhenkTokens.SurfaceSecondary, 0.72),
                BorderBrush = FrozenBrush(AhenkTokens.BorderSubtle),
                BorderThickness = new Thickness(1),
                Content = CreateVectorIcon(iconData, iconSize, AhenkTokens.TextPrimary),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            ApplyRoundedButtonTemplate(btn, AhenkTokens.SurfaceElevated, false);
            return btn;
        }

        public static void ApplyRoundedButtonTemplate(Button btn, Color baseAccent, bool isPrimary)
        {
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border), "bd");
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(AhenkTokens.RadiusControl));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            template.VisualTree = border;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty,
                FrozenBrush(isPrimary ? ColorScience.LerpOklab(baseAccent, Colors.White, 0.14) : AhenkTokens.SurfaceElevated, 1.0), "bd"));
            template.Triggers.Add(hoverTrigger);

            var focusTrigger = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focusTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, FrozenBrush(Color.FromRgb(130, 232, 192)), "bd"));
            template.Triggers.Add(focusTrigger);

            var disTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.48, "bd"));
            template.Triggers.Add(disTrigger);

            btn.Template = template;
        }

        public static Border CreateGlassPanel(double cornerRadius = AhenkTokens.RadiusPanel)
        {
            return new Border
            {
                Background = FrozenBrush(AhenkTokens.SurfacePrimary, 0.84),
                BorderBrush = FrozenBrush(Color.FromArgb(36, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(cornerRadius),
                Padding = new Thickness(AhenkTokens.SpaceLG)
            };
        }

        public static Border CreateSettingsCard(string title, string subtitle, UIElement content)
        {
            var stack = new StackPanel();
            if (!string.IsNullOrWhiteSpace(title))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = title,
                    FontSize = 15,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = FrozenBrush(AhenkTokens.TextPrimary),
                    Margin = new Thickness(0, 0, 0, string.IsNullOrWhiteSpace(subtitle) ? 8 : 2)
                });
            }
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = subtitle,
                    FontSize = 12,
                    Foreground = FrozenBrush(AhenkTokens.TextSecondary),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 10)
                });
            }
            if (content != null) stack.Children.Add(content);

            return new Border
            {
                Background = FrozenBrush(AhenkTokens.SurfaceSecondary, 0.78),
                BorderBrush = FrozenBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(AhenkTokens.RadiusCard),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 12),
                Child = stack
            };
        }

        public static Border CreateStatusBadge(out TextBlock textBlock, string initialText, Color accent)
        {
            textBlock = new TextBlock
            {
                Text = initialText,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = FrozenBrush(accent)
            };
            return new Border
            {
                Background = FrozenBrush(accent, 0.14),
                BorderBrush = FrozenBrush(accent, 0.35),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 4, 10, 4),
                Child = textBlock
            };
        }
    }
}
