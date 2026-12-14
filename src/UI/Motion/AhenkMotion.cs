using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Ahenk.UI.Motion
{
    // Unified motion timing, easing curves, and generation-guarded transitions (Phase 7.5.8).
    internal static class AhenkMotion
    {
        public const int MicroMs = 140;
        public const int PanelMs = 220;
        public const int AlbumMs = 480;
        public const int AtmosphereMs = 750;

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
            page.BeginAnimation(UIElement.OpacityProperty, null);

            if (reducedMotion || !SystemParameters.ClientAreaAnimation)
            {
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

            var dur = TimeSpan.FromMilliseconds(PanelMs);
            var fade = new DoubleAnimation(0.0, 1.0, dur)
            {
                EasingFunction = EaseOutCubic,
                FillBehavior = FillBehavior.Stop
            };
            page.Opacity = 1.0;
            page.BeginAnimation(UIElement.OpacityProperty, fade);

            var glide = new DoubleAnimation(8.0, 0.0, dur)
            {
                EasingFunction = EaseOutCubic,
                FillBehavior = FillBehavior.Stop
            };
            tt.Y = 0.0;
            tt.BeginAnimation(TranslateTransform.YProperty, glide);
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
