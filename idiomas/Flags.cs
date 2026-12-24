using System;
using System.Windows;
using System.Windows.Media;

namespace MacBar;

/// <summary>Bandeiras em vetor: o Windows nao desenha as dos emojis.</summary>
public static class Flags
{
    const double W = 28, H = 20;

    /// <summary>code: um de Lang.All.</summary>
    public static DrawingImage Get(string code)
    {
        var flag = new DrawingGroup { ClipGeometry = new RectangleGeometry(new Rect(0, 0, W, H), 4, 4) };
        void Fill(string color, Geometry shape) => flag.Children.Add(new GeometryDrawing(Paint(color), null, shape));
        void Box(string color, double x, double y, double w, double h) => Fill(color, new RectangleGeometry(new Rect(x, y, w, h)));
        void Dot(string color, double x, double y, double r) => Fill(color, new EllipseGeometry(new Point(x, y), r, r));
        switch (code)
        {
            case "pt":
                Box("#009B3A", 0, 0, W, H);
                Fill("#FEDF00", Geometry.Parse("M14,2L25.5,10L14,18L2.5,10Z"));
                Dot("#002776", 14, 10, 4.4);
                Fill("#FFFFFF", new CombinedGeometry(GeometryCombineMode.Intersect, new EllipseGeometry(new Point(14, 10), 4.4, 4.4), Geometry.Parse("M9,8.3C12,7.7 16,8.8 19,11.6L18.6,12.7C16,10.2 12,9 9,9.5Z")));
                break;
            case "en":
                Box("#FFFFFF", 0, 0, W, H);
                for (var i = 0; i < 13; i += 2) Box("#B22234", 0, i * H / 13, W, H / 13);
                Box("#3C3B6E", 0, 0, 12, H * 7 / 13);
                for (var y = 0; y < 4; y++) for (var x = 0; x < 5 - y % 2; x++) Dot("#FFFFFF", 1.7 + y % 2 * 1.08 + x * 2.16, 1.7 + y * 2.45, 0.55);
                break;
            case "es":
                Box("#AA151B", 0, 0, W, H);
                Box("#F1BF00", 0, H / 4, W, H / 2);
                break;
            case "fr":
                Box("#FFFFFF", 0, 0, W, H);
                Box("#0055A4", 0, 0, W / 3, H);
                Box("#EF4135", W * 2 / 3, 0, W / 3, H);
                break;
            case "zh":
                Box("#DE2910", 0, 0, W, H);
                Fill("#FFDE00", Star(6, 6.2, 3.4, 0));
                foreach (var (x, y, turn) in new[] { (11.6, 2.6, 20.0), (14, 5, 45), (14, 8.3, 0), (11.6, 10.8, 20) }) Fill("#FFDE00", Star(x, y, 1.25, turn));
                break;
            case "ja":
                Box("#FFFFFF", 0, 0, W, H);
                Dot("#BC002D", 14, 10, 5.8);
                break;
            case "ru":
                Box("#FFFFFF", 0, 0, W, H);
                Box("#0039A6", 0, H / 3, W, H / 3);
                Box("#D52B1E", 0, H * 2 / 3, W, H / 3);
                break;
        }
        // Um fio em volta, para o branco nao sumir no fundo claro.
        flag.Children.Add(new GeometryDrawing(null, new Pen(Paint("#30000000"), 1), new RectangleGeometry(new Rect(0.5, 0.5, W - 1, H - 1), 3.5, 3.5)));
        var image = new DrawingImage(flag);
        image.Freeze();
        return image;
    }

    static SolidColorBrush Paint(string color) => new((Color)ColorConverter.ConvertFromString(color));

    static Geometry Star(double x, double y, double size, double turn)
    {
        var star = new StreamGeometry { FillRule = FillRule.Nonzero };
        using var pen = star.Open();
        for (var i = 0; i < 5; i++)
        {
            var angle = (i * 144 - 90 + turn) * Math.PI / 180;
            var point = new Point(x + size * Math.Cos(angle), y + size * Math.Sin(angle));
            if (i == 0) pen.BeginFigure(point, true, true); else pen.LineTo(point, false, false);
        }
        return star;
    }
}
