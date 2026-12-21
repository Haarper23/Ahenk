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
        public static readonly Color BgObsidian = Color.FromRgb(6, 7, 10);        // #06070A
        public static readonly Color BgDeep = Color.FromRgb(9, 11, 16);           // #090B10
        public static readonly Color BgBase = Color.FromRgb(9, 11, 16);           // #090B10
        public static readonly Color SurfacePrimary = Color.FromRgb(16, 19, 26);  // #10131A
        public static readonly Color SurfaceElevated = Color.FromRgb(23, 27, 35); // #171B23
        public static readonly Color SurfaceSecondary = Color.FromRgb(34, 40, 50);// #222832
        public static readonly Color SurfaceGlass = Color.FromArgb(232, 16, 19, 26);
        public static readonly Color BorderSubtle = Color.FromArgb(46, 255, 255, 255);
        public static readonly Color BorderGlow = Color.FromArgb(88, 255, 255, 255);
        public static readonly Color TextPrimary = Color.FromRgb(244, 246, 250);  // #F4F6FA
        public static readonly Color TextSecondary = Color.FromRgb(171, 179, 193);// #ABB3C1
        public static readonly Color TextMuted = Color.FromRgb(133, 142, 159);    // #858E9F
        public static readonly Color DefaultAccent = Color.FromRgb(137, 232, 210);// #89E8D2
        public static readonly Color Success = Color.FromRgb(114, 214, 161);      // #72D6A1
        public static readonly Color Warning = Color.FromRgb(234, 182, 103);      // #EAB667
        public static readonly Color Error = Color.FromRgb(237, 119, 119);        // #ED7777

        public const double SpaceXS = 4.0;
        public const double SpaceSM = 8.0;
        public const double SpaceMD = 12.0;
        public const double SpaceLG = 16.0;
        public const double SpaceXL = 24.0;
        public const double Space2XL = 32.0;
        public const double Space3XL = 48.0;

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

        /// <summary>
        /// Applies AHENK Phase 9.8 unified dark-luxury control styles (Slider, Toggle CheckBox,
        /// ComboBox, TextBox, ToolTip, ScrollBar) to eliminating default WPF chrome artifacts.
        /// </summary>
        public static void ApplyDarkThemeResources(FrameworkElement root, Color accent)
        {
            if (root == null) return;
            var res = root.Resources;
            if (res == null) return;

            res[typeof(Slider)] = BuildDarkSliderStyle(accent);
            res[typeof(CheckBox)] = BuildDarkToggleCheckBoxStyle(accent);
            res[typeof(ComboBox)] = BuildDarkComboBoxStyle(accent);
            res[typeof(TextBox)] = BuildDarkTextBoxStyle(accent);
            res[typeof(ToolTip)] = BuildDarkToolTipStyle();
            res[typeof(ComboBoxItem)] = BuildDarkComboBoxItemStyle(accent);
            res[typeof(System.Windows.Controls.Primitives.ScrollBar)] = BuildDarkScrollBarStyle();
        }

        static Style BuildDarkSliderStyle(Color accent)
        {
            var style = new Style(typeof(Slider));
            style.Setters.Add(new Setter(Control.ForegroundProperty, FrozenBrush(accent)));
            style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 22.0));
            style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            style.Setters.Add(new Setter(Slider.IsMoveToPointEnabledProperty, true));

            string accentHex = string.Format("#{0:X2}{1:X2}{2:X2}", accent.R, accent.G, accent.B);
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>" +
                "  <Grid VerticalAlignment='Center'>" +
                "    <Border Height='4' CornerRadius='2' Background='#222631' VerticalAlignment='Center'/>" +
                "    <Track x:Name='PART_Track'>" +
                "      <Track.DecreaseRepeatButton>" +
                "        <RepeatButton Command='{x:Static Slider.DecreaseLarge}'>" +
                "          <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='4' CornerRadius='2' Background='" + accentHex + "'/></ControlTemplate></RepeatButton.Template>" +
                "        </RepeatButton>" +
                "      </Track.DecreaseRepeatButton>" +
                "      <Track.IncreaseRepeatButton>" +
                "        <RepeatButton Command='{x:Static Slider.IncreaseLarge}'>" +
                "          <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='4' Background='Transparent'/></ControlTemplate></RepeatButton.Template>" +
                "        </RepeatButton>" +
                "      </Track.IncreaseRepeatButton>" +
                "      <Track.Thumb>" +
                "        <Thumb Width='14' Height='14'>" +
                "          <Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='#F5F6FA' Stroke='" + accentHex + "' StrokeThickness='2'/></ControlTemplate></Thumb.Template>" +
                "        </Thumb>" +
                "      </Track.Thumb>" +
                "    </Track>" +
                "  </Grid>" +
                "</ControlTemplate>";
            var tpl = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
            style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return style;
        }

        static Style BuildDarkComboBoxStyle(Color accent)
        {
            var style = new Style(typeof(ComboBox));
            style.Setters.Add(new Setter(Control.ForegroundProperty, FrozenBrush(AhenkTokens.TextPrimary)));
            style.Setters.Add(new Setter(Control.BackgroundProperty, FrozenBrush(AhenkTokens.SurfaceElevated)));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, FrozenBrush(AhenkTokens.BorderSubtle)));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 26, 6)));
            style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));

            string accentHex = string.Format("#{0:X2}{1:X2}{2:X2}", accent.R, accent.G, accent.B);
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>" +
                "  <Grid>" +
                "    <ToggleButton Name='ToggleButton' Focusable='False' ClickMode='Press' " +
                "      IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>" +
                "      <ToggleButton.Template>" +
                "        <ControlTemplate TargetType='ToggleButton'>" +
                "          <Border x:Name='bd' CornerRadius='9' Background='#191C24' BorderBrush='#28FFFFFF' BorderThickness='1'>" +
                "            <Grid>" +
                "              <Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='26'/></Grid.ColumnDefinitions>" +
                "              <Path Grid.Column='1' HorizontalAlignment='Center' VerticalAlignment='Center' Data='M 0,0 L 4,4 L 8,0' Stroke='#A4A9B7' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round'/>" +
                "            </Grid>" +
                "          </Border>" +
                "          <ControlTemplate.Triggers>" +
                "            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='#222631'/><Setter TargetName='bd' Property='BorderBrush' Value='" + accentHex + "'/></Trigger>" +
                "          </ControlTemplate.Triggers>" +
                "        </ControlTemplate>" +
                "      </ToggleButton.Template>" +
                "    </ToggleButton>" +
                "    <ContentPresenter Name='ContentSite' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' " +
                "      ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='10,6,28,6' VerticalAlignment='Center' HorizontalAlignment='Left'/>" +
                "    <Popup Name='Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>" +
                "      <Border Margin='0,4,0,0' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}' " +
                "        CornerRadius='10' Background='#191C24' BorderBrush='#38FFFFFF' BorderThickness='1' Padding='4'>" +
                "        <ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel IsItemsHost='True'/></ScrollViewer>" +
                "      </Border>" +
                "    </Popup>" +
                "  </Grid>" +
                "</ControlTemplate>";
            var tpl = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
            style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return style;
        }

        static Style BuildDarkToggleCheckBoxStyle(Color accent)
        {
            var style = new Style(typeof(CheckBox));
            style.Setters.Add(new Setter(Control.ForegroundProperty, FrozenBrush(AhenkTokens.TextPrimary)));
            style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));

            var tpl = new ControlTemplate(typeof(CheckBox));
            var stack = new FrameworkElementFactory(typeof(StackPanel));
            stack.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            stack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var pill = new FrameworkElementFactory(typeof(Border), "pill");
            pill.SetValue(FrameworkElement.WidthProperty, 34.0);
            pill.SetValue(FrameworkElement.HeightProperty, 19.0);
            pill.SetValue(Border.CornerRadiusProperty, new CornerRadius(9.5));
            pill.SetValue(Border.BackgroundProperty, FrozenBrush(AhenkTokens.SurfaceSecondary));
            pill.SetValue(Border.BorderBrushProperty, FrozenBrush(AhenkTokens.BorderSubtle));
            pill.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            pill.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            pill.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var knob = new FrameworkElementFactory(typeof(Border), "knob");
            knob.SetValue(FrameworkElement.WidthProperty, 13.0);
            knob.SetValue(FrameworkElement.HeightProperty, 13.0);
            knob.SetValue(Border.CornerRadiusProperty, new CornerRadius(6.5));
            knob.SetValue(Border.BackgroundProperty, FrozenBrush(AhenkTokens.TextSecondary));
            knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            knob.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            knob.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 0, 2, 0));
            pill.AppendChild(knob);

            stack.AppendChild(pill);

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            stack.AppendChild(cp);

            tpl.VisualTree = stack;

            var checkedTrig = new Trigger { Property = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, Value = true };
            checkedTrig.Setters.Add(new Setter(Border.BackgroundProperty, FrozenBrush(accent, 0.88), "pill"));
            checkedTrig.Setters.Add(new Setter(Border.BorderBrushProperty, FrozenBrush(accent), "pill"));
            checkedTrig.Setters.Add(new Setter(Border.BackgroundProperty, FrozenBrush(AhenkTokens.BgDeep), "knob"));
            checkedTrig.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "knob"));
            tpl.Triggers.Add(checkedTrig);

            var focusTrig = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focusTrig.Setters.Add(new Setter(Border.BorderBrushProperty, FrozenBrush(AhenkTokens.TextPrimary), "pill"));
            tpl.Triggers.Add(focusTrig);

            var disTrig = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disTrig.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
            tpl.Triggers.Add(disTrig);

            style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return style;
        }

        static Style BuildDarkTextBoxStyle(Color accent)
        {
            var style = new Style(typeof(TextBox));
            style.Setters.Add(new Setter(Control.BackgroundProperty, FrozenBrush(AhenkTokens.SurfaceElevated)));
            style.Setters.Add(new Setter(Control.ForegroundProperty, FrozenBrush(AhenkTokens.TextPrimary)));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, FrozenBrush(AhenkTokens.BorderSubtle)));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
            style.Setters.Add(new Setter(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, FrozenBrush(accent)));
            style.Setters.Add(new Setter(System.Windows.Controls.Primitives.TextBoxBase.SelectionBrushProperty, FrozenBrush(accent, 0.35)));

            var focusTrig = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focusTrig.Setters.Add(new Setter(Control.BorderBrushProperty, FrozenBrush(accent, 0.85)));
            style.Triggers.Add(focusTrig);
            return style;
        }

        static Style BuildDarkToolTipStyle()
        {
            var style = new Style(typeof(ToolTip));
            style.Setters.Add(new Setter(Control.BackgroundProperty, FrozenBrush(AhenkTokens.SurfaceElevated, 0.98)));
            style.Setters.Add(new Setter(Control.ForegroundProperty, FrozenBrush(AhenkTokens.TextPrimary)));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, FrozenBrush(AhenkTokens.BorderSubtle, 0.9)));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));
            style.Setters.Add(new Setter(Control.FontSizeProperty, 11.5));
            return style;
        }

        static Style BuildDarkComboBoxItemStyle(Color accent)
        {
            var style = new Style(typeof(ComboBoxItem));
            style.Setters.Add(new Setter(Control.BackgroundProperty, FrozenBrush(AhenkTokens.SurfaceElevated)));
            style.Setters.Add(new Setter(Control.ForegroundProperty, FrozenBrush(AhenkTokens.TextPrimary)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));

            var hoverTrig = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrig.Setters.Add(new Setter(Control.BackgroundProperty, FrozenBrush(AhenkTokens.SurfaceSecondary)));
            style.Triggers.Add(hoverTrig);

            var selTrig = new Trigger { Property = System.Windows.Controls.ListBoxItem.IsSelectedProperty, Value = true };
            selTrig.Setters.Add(new Setter(Control.BackgroundProperty, FrozenBrush(accent, 0.22)));
            selTrig.Setters.Add(new Setter(Control.ForegroundProperty, FrozenBrush(AhenkTokens.TextPrimary)));
            style.Triggers.Add(selTrig);
            return style;
        }

        static Style BuildDarkScrollBarStyle()
        {
            var style = new Style(typeof(System.Windows.Controls.Primitives.ScrollBar));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(FrameworkElement.WidthProperty, 8.0));
            style.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 8.0));

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                "  <Grid Background='Transparent' SnapsToDevicePixels='True'>" +
                "    <Track x:Name='PART_Track' IsDirectionReversed='True' Focusable='False'>" +
                "      <Track.DecreaseRepeatButton>" +
                "        <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>" +
                "      </Track.DecreaseRepeatButton>" +
                "      <Track.IncreaseRepeatButton>" +
                "        <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>" +
                "      </Track.IncreaseRepeatButton>" +
                "      <Track.Thumb>" +
                "        <Thumb Margin='1,2,1,2'>" +
                "          <Thumb.Template>" +
                "            <ControlTemplate TargetType='Thumb'>" +
                "              <Border x:Name='thumbBd' CornerRadius='3' Background='#38ABB3C1'/>" +
                "              <ControlTemplate.Triggers>" +
                "                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='thumbBd' Property='Background' Value='#7889E8D2'/></Trigger>" +
                "                <Trigger Property='IsDragging' Value='True'><Setter TargetName='thumbBd' Property='Background' Value='#B089E8D2'/></Trigger>" +
                "              </ControlTemplate.Triggers>" +
                "            </ControlTemplate>" +
                "          </Thumb.Template>" +
                "        </Thumb>" +
                "      </Track.Thumb>" +
                "    </Track>" +
                "  </Grid>" +
                "</ControlTemplate>";
            var tpl = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
            style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return style;
        }
    }
}
