using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace KenForge;

public class Sparkline : FrameworkElement
{
    public List<double> Values { get; } = new();
    public Brush Stroke { get; set; } = Brushes.LimeGreen;
    public int Capacity { get; set; } = 60;

    private static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x14));
    private static readonly Pen GridPen = new(new SolidColorBrush(Color.FromRgb(0x21, 0x26, 0x2D)), 1);

    public void Push(double v)
    {
        Values.Add(v);
        while (Values.Count > Capacity) Values.RemoveAt(0);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 2 || h < 2) return;
        dc.DrawRectangle(Bg, null, new Rect(0, 0, w, h));
        for (int i = 1; i < 4; i++)
        {
            double y = h * i / 4.0;
            dc.DrawLine(GridPen, new Point(0, y), new Point(w, y));
        }
        if (Values.Count < 2) return;

        double step = w / (Capacity - 1);
        double x0 = w - (Values.Count - 1) * step;
        var fig = new PathFigure { IsClosed = false };
        for (int i = 0; i < Values.Count; i++)
        {
            double val = Math.Min(100, Math.Max(0, Values[i]));
            var p = new Point(x0 + i * step, h - 1 - val / 100.0 * (h - 2));
            if (i == 0) fig.StartPoint = p;
            else fig.Segments.Add(new LineSegment(p, true));
        }
        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        dc.DrawGeometry(null, new Pen(Stroke, 1.6), geo);
    }
}
