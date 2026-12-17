using System;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace DEV_TOOLS.Util;

public sealed class EditorErrorMarkerRenderer : IBackgroundRenderer
{
    private static readonly IBrush ErrorLineBackgroundBrush = new SolidColorBrush(Color.FromArgb(36, 241, 76, 76));
    private static readonly IBrush ErrorIndicatorBrush = new SolidColorBrush(Color.FromArgb(220, 229, 57, 53));
    private static readonly IPen SquigglePen = new Pen(new SolidColorBrush(Color.FromRgb(241, 76, 76)), 1.3);

    private readonly TextView _textView;
    private FormatDiagnostic? _diagnostic;

    public EditorErrorMarkerRenderer(TextView textView)
    {
        _textView = textView;
    }

    public KnownLayer Layer => KnownLayer.Selection;

    public FormatDiagnostic? Diagnostic => _diagnostic;

    public void SetDiagnostic(FormatDiagnostic? diagnostic)
    {
        if (Equals(_diagnostic, diagnostic))
        {
            return;
        }

        _diagnostic = diagnostic;
        _textView.InvalidateLayer(Layer);
    }

    public bool TryGetErrorLineNumber(out int lineNumber)
    {
        if (_diagnostic is null || _textView.Document is null || _textView.Document.LineCount == 0)
        {
            lineNumber = 0;
            return false;
        }

        lineNumber = Math.Clamp(_diagnostic.Line, 1, _textView.Document.LineCount);
        return true;
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_diagnostic is null || !textView.VisualLinesValid || textView.Document is null || textView.Document.LineCount == 0)
        {
            return;
        }

        TextDocument doc = textView.Document;
        int lineNumber = Math.Clamp(_diagnostic.Line, 1, doc.LineCount);
        DocumentLine docLine = doc.GetLineByNumber(lineNumber);

        // 1. Highlight full error line + right-edge red indicator bar
        VisualLine? visualLine = textView.GetVisualLine(lineNumber);
        if (visualLine is not null)
        {
            double top = visualLine.VisualTop - textView.VerticalOffset;
            double height = visualLine.Height;
            double width = Math.Max(textView.Bounds.Width, 0);

            if (width > 0 && height > 0)
            {
                drawingContext.FillRectangle(ErrorLineBackgroundBrush, new Rect(0, top, width, height));
                const double indicatorWidth = 4.0;
                drawingContext.FillRectangle(ErrorIndicatorBrush, new Rect(Math.Max(0, width - indicatorWidth), top, indicatorWidth, height));
            }
        }

        // 2. Compute squiggly segment on the error line
        TextSegment segment = BuildErrorSegment(doc, docLine, _diagnostic);
        bool drewSquiggle = false;

        if (segment.Length > 0)
        {
            foreach (Rect rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            {
                DrawSquiggle(drawingContext, rect.BottomLeft, rect.BottomRight);
                drewSquiggle = true;
            }
        }

        // Fallback when error is at an empty line or past end of line
        if (!drewSquiggle && visualLine is not null)
        {
            double top = visualLine.VisualTop - textView.VerticalOffset;
            double bottom = top + visualLine.Height;
            double startX = Math.Max(0, visualLine.GetVisualPosition(Math.Min(docLine.Length, Math.Max(0, _diagnostic.Column - 1)), VisualYPosition.LineBottom).X - textView.HorizontalOffset);
            DrawSquiggle(drawingContext, new Point(startX, bottom), new Point(startX + 10, bottom));
        }
    }

    private static TextSegment BuildErrorSegment(TextDocument doc, DocumentLine docLine, FormatDiagnostic diagnostic)
    {
        int lineLength = docLine.Length;
        if (lineLength == 0)
        {
            return new TextSegment { StartOffset = docLine.Offset, Length = 0 };
        }

        int colIndex = Math.Clamp(diagnostic.Column - 1, 0, lineLength);
        int startOffset = docLine.Offset + colIndex;

        // If column points at end of line, underline the last character so the marker stays visible
        if (colIndex >= lineLength)
        {
            return new TextSegment { StartOffset = docLine.EndOffset - 1, Length = 1 };
        }

        int length;
        if (diagnostic.Length > 0)
        {
            length = Math.Min(diagnostic.Length, lineLength - colIndex);
        }
        else
        {
            string lineText = doc.GetText(docLine);
            length = MeasureTokenLength(lineText, colIndex);
        }

        return new TextSegment
        {
            StartOffset = startOffset,
            Length = Math.Max(1, length)
        };
    }

    private static int MeasureTokenLength(string lineText, int startIndex)
    {
        int i = startIndex;
        // Skip leading whitespace if the parser pointed slightly before the offending token
        while (i < lineText.Length && char.IsWhiteSpace(lineText[i]))
        {
            i++;
        }

        if (i >= lineText.Length)
        {
            return Math.Max(1, lineText.Length - startIndex);
        }

        // Expand across the offending identifier/token up to whitespace or structural delimiter
        int tokenStart = i;
        while (i < lineText.Length && !char.IsWhiteSpace(lineText[i]))
        {
            i++;
        }

        return Math.Max(1, i - startIndex);
    }

    private static void DrawSquiggle(DrawingContext drawingContext, Point start, Point end)
    {
        double width = end.X - start.X;
        if (width < 4)
        {
            end = new Point(start.X + 8, end.Y);
            width = 8;
        }

        const double waveStep = 3.0;
        const double waveHeight = 2.0;
        double baseY = start.Y - 1.5;

        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(start.X, baseY), isFilled: false);
            int steps = Math.Max(2, (int)Math.Ceiling(width / waveStep));
            for (int i = 1; i <= steps; i++)
            {
                double x = Math.Min(start.X + i * waveStep, end.X);
                double y = (i % 2 == 1) ? baseY + waveHeight : baseY - waveHeight * 0.5;
                ctx.LineTo(new Point(x, y));
            }
        }

        drawingContext.DrawGeometry(null, SquigglePen, geometry);
    }
}
