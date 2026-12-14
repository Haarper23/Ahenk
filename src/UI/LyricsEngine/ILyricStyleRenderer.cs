using System.Collections.Generic;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine
{
    internal interface ILyricStyleRenderer
    {
        LyricStyleId StyleId { get; }
        string DisplayName { get; }
        void SetLyrics(List<Line> lines, LyricTimingKind kind);
        void SetPalette(Color primary, Color secondary, Color accent);
        void InvalidateLayout();
        void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx);
    }
}
