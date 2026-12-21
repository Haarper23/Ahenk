using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Ahenk.UI.Motion
{
    // Unified motion timing, easing curves, and generation-guarded transitions (Phase 9.8.1).
    internal static class AhenkMotion
    {
        public const int HoverMs = 110;
        public const int ButtonPressMs = 80;
        public const int ToggleMs = 160;
        public const int DropdownMs = 170;
        public const int MicroMs = 110;
        public const int PanelMs = 220;
        public const int PageMs = 240;
        public const int ThemeMs = 450;
        public const int AlbumMs = 550;
        public const int AtmosphereMs = 800;

        public static readonly CubicEase EaseOutCubic = CreateCubicEase(EasingMode.EaseOut);
        public static readonly QuinticEase EaseOutQuint = CreateQuinticEase(EasingMode.EaseOut);
        public static readonly SineEase EaseInOutSine = CreateSineEase(EasingMode.EaseInOut);

        static CubicEase CreateCubicEase(EasingMode mode)
        {
            var e = new CubicEase { EasingMode = mode };
            e.Freeze();
            return e;
        }

        static QuinticEase CreateQuinticEase(EasingMode mode)
        {
            var e = new QuinticEase { EasingMode = mode };
            e.Freeze();
            return e;
        }

        static SineEase CreateSineEase(EasingMode mode)
        {
            var e = new SineEase { EasingMode = mode };
            e.Freeze();
            return e;
        }

        public static int EffectiveDurationMs(int nominalMs, bool reducedMotion)
        {
            if (nominalMs <= 0) return 0;
            return reducedMotion ? Math.Min(40, nominalMs) : nominalMs;
        }

        public static void AnimatePageEntrance(UIElement page, bool reducedMotion)
        {
            if (page == null) return;
            double fromOpacity = page.HasAnimatedProperties ? page.Opacity : .72;
            page.BeginAnimation(UIElement.OpacityProperty, null);

            if (reducedMotion || !SystemParameters.ClientAreaAnimation)
            {
                var previousShift = page.RenderTransform as TranslateTransform;
                if (previousShift != null && !previousShift.IsFrozen)
                {
                    previousShift.BeginAnimation(TranslateTransform.YProperty, null);
                    previousShift.Y = 0;
                }
                page.Opacity = 1.0;
                return;
            }

            TranslateTransform tt = page.RenderTransform as TranslateTransform;
            if (tt == null)
            {
                tt = new TranslateTransform();
                page.RenderTransform = tt;
            }
            tt.BeginAnimation(TranslateTransform.YProperty, null);

            var dur = TimeSpan.FromMilliseconds(PageMs);
            var fade = new DoubleAnimation(fromOpacity, 1.0, dur)
            {
                EasingFunction = EaseOutCubic,
                FillBehavior = FillBehavior.Stop
            };
            page.Opacity = 1.0;
            page.BeginAnimation(UIElement.OpacityProperty, fade);

            var glide = new DoubleAnimation(6.0, 0.0, dur)
            {
                EasingFunction = EaseOutCubic,
                FillBehavior = FillBehavior.Stop
            };
            tt.Y = 0.0;
            tt.BeginAnimation(TranslateTransform.YProperty, glide);
        }

        public static void AnimateOpacity(UIElement target, double toOpacity, int durationMs, bool reducedMotion)
        {
            if (target == null) return;
            target.BeginAnimation(UIElement.OpacityProperty, null);
            int eff = EffectiveDurationMs(durationMs, reducedMotion);
            if (eff <= 0 || !SystemParameters.ClientAreaAnimation)
            {
                target.Opacity = toOpacity;
                return;
            }
            double from = target.Opacity;
            var anim = new DoubleAnimation(from, toOpacity, TimeSpan.FromMilliseconds(eff))
            {
                EasingFunction = EaseOutCubic,
                FillBehavior = FillBehavior.Stop
            };
            target.Opacity = toOpacity;
            target.BeginAnimation(UIElement.OpacityProperty, anim);
        }

        public static void AnimateWindowFadeIn(Window window, bool reducedMotion)
        {
            if (window == null) return;
            window.BeginAnimation(UIElement.OpacityProperty, null);
            if (reducedMotion || !SystemParameters.ClientAreaAnimation)
            {
                window.Opacity = 1.0;
                return;
            }
            var anim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(PanelMs))
            {
                EasingFunction = EaseOutCubic,
                FillBehavior = FillBehavior.Stop
            };
            window.Opacity = 1.0;
            window.BeginAnimation(UIElement.OpacityProperty, anim);
        }
    }

    // Generation guard ensuring rapid track skips cancel stale transition callbacks cleanly.
    internal sealed class CancelableTransitionToken
    {
        long generation;

        public long CurrentGeneration { get { return System.Threading.Interlocked.Read(ref generation); } }

        public long NextGeneration()
        {
            return System.Threading.Interlocked.Increment(ref generation);
        }

        public void Cancel()
        {
            System.Threading.Interlocked.Increment(ref generation);
        }

        public bool IsValid(long capturedGeneration)
        {
            return capturedGeneration == System.Threading.Interlocked.Read(ref generation);
        }
    }
}
