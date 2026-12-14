using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.UI.Controls
{
    // Every visual value is derived from media time, including when seeking backwards.
    internal sealed class KaraokeRenderer
    {
        readonly TextBlock text;
        readonly TranslateTransform entry = new TranslateTransform();
        readonly LinearGradientBrush sweep = new LinearGradientBrush();
        readonly GradientStop front = new GradientStop(), tail = new GradientStop();
        readonly SolidColorBrush sung = new SolidColorBrush();
        readonly Brush waiting = Brushes.LightGray;
        Line line;
        Run[] runs = new Run[0];
        int active = -1;

        public KaraokeRenderer(TextBlock target)
        {
            text = target;
            text.RenderTransform = entry;
            sweep.StartPoint = new Point(0, .5);
            sweep.EndPoint = new Point(1, .5);
            sweep.GradientStops.Add(front);
            sweep.GradientStops.Add(tail);
            tail.Color = Colors.LightGray;
            SetColor(Colors.PaleTurquoise);
        }

        public void SetColor(Color color)
        {
            sung.Color = color;
            front.Color = color;
        }

        internal static int ActiveIndex(Line current, double time)
        {
            if (current == null || !current.HasWordTiming || time >= current.End) return -1;
            for (int i = current.Words.Length - 1; i >= 0; i--)
            {
                var word = current.Words[i];
                if (time >= word.At) return word.HasPlaybackEnd && time >= word.End ? -1 : i;
            }
            return -1;
        }

        public void Draw(Line current, double time)
        {
            if (current != line)
            {
                line = current;
                active = -1;
                text.Inlines.Clear();
                runs = new Run[line == null ? 0 : line.Words.Length];
                if (line != null && runs.Length == 0)
                    text.Inlines.Add(new Run(line.Text) { Foreground = sung });

                for (int i = 0; i < runs.Length; i++)
                {
                    string wText = line.Words[i].Text ?? "";
                    if (i + 1 < runs.Length && wText.Length > 0 && !char.IsWhiteSpace(wText[wText.Length - 1]))
                    {
                        string nextText = line.Words[i + 1].Text ?? "";
                        if (nextText.Length == 0 || !char.IsWhiteSpace(nextText[0]))
                            wText = wText + " ";
                    }
                    runs[i] = new Run(wText) { Foreground = waiting };
                    text.Inlines.Add(runs[i]);
                }
            }

            if (line == null) return;

            double entrance = Math.Max(0, 1 - Math.Max(0, time - line.At) / .16);
            entry.Y = 4 * entrance * entrance;
            text.Opacity = 1 - .24 * entrance;

            int index = Array.FindLastIndex(line.Words, w => w.At <= time);
            if (index != active)
            {
                for (int i = 0; i < runs.Length; i++)
                    runs[i].Foreground = i < index ? sung : i == index ? sweep : waiting;
                active = index;
            }

            if (index < 0) return;

            double start = line.Words[index].At;
            double end = index + 1 < runs.Length ? line.Words[index + 1].At : line.End;
            if (line.Words[index].HasPlaybackEnd) end = Math.Min(end, line.Words[index].End);
            if (time >= end)
            {
                runs[index].Foreground = sung;
                return;
            }
            if (runs[index].Foreground != sweep) runs[index].Foreground = sweep;
            // Untimed trailing holds use a short visual release.
            if (double.IsInfinity(end)) end = start + .45;

            double fraction = Math.Max(0, Math.Min(1, (time - start) / Math.Max(.001, end - start)));
            front.Offset = Math.Max(0, fraction - .06);
            tail.Offset = Math.Min(1, fraction + .06);
        }
    }
}
