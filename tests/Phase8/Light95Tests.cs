using System;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;

namespace Ahenk.Tests
{
    internal static class Light95Tests
    {
        static Color Sample(int fps)
        {
            var engine = new LightingEngine();
            var s = new LightSettings { Mode = "Static", ColorMode = "AlbumAuto", TransitionDurationMs = 1000 };
            engine.SetTargetPalette(Colors.Red, Colors.Coral, true);
            engine.SetTargetPalette(Colors.Blue, Colors.Azure, false);
            var audio = new AudioFrame();
            Color color = Colors.Black;
            for (int i = 0; i < fps / 2; i++)
                color = engine.Update(audio, s, true, 1.0 / fps).Primary;
            return color;
        }

        public static void RunAll()
        {
            var a = Sample(30);
            var b = Sample(144);
            Assert.That(Math.Abs(a.R-b.R) + Math.Abs(a.G-b.G) + Math.Abs(a.B-b.B) <= 2,
                "9.5 Palette at 500ms is independent of refresh rate");
            var engine = new LightingEngine();
            var s = new LightSettings { Mode = "Static", TransitionDurationMs = 600 };
            var frame = new AudioFrame { Bass = .8, Energy = .7 };
            var state = engine.Update(frame, s, true, .01);
            foreach (string mode in new[] { "Aurora", "Twin Comets", "Static" })
            {
                var before = state.Spatial.Points[3];
                s.Mode = mode;
                state = engine.Update(frame, s, true, .008);
                var after = state.Spatial.Points[3];
                Assert.That(Math.Abs(before.Intensity-after.Intensity) < .01 &&
                    Math.Abs(before.Color.R-after.Color.R) < 5 && engine.IsColorTransitioning,
                    "9.5 Retarget from visible frame " + mode);
                state = engine.Update(frame, s, true, .12);
            }
            for (int i = 0; i < 30; i++) engine.Update(frame, s, true, .1);
            Assert.That(!engine.IsColorTransitioning, "9.5 Effect transition settles");
            s.Mode = "Aurora";
            engine.Update(frame, s, true, .01);
            s.ReducedMotion = true;
            engine.Update(frame, s, true, .01);
            Assert.That(!engine.IsColorTransitioning, "9.5 Reduced motion cancels active spatial tween");
        }
    }
}
