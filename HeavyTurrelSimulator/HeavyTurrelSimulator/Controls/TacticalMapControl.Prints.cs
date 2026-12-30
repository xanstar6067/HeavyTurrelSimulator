using System.Windows;
using System.Windows.Media;
using HeavyTurrelSimulator.Models;

namespace HeavyTurrelSimulator.Controls;

public sealed partial class TacticalMapControl
{
    private static readonly Lazy<SectorTerrain> Terrain = new(() => new SectorTerrain());
    private static readonly Typeface MapFace = new(new FontFamily("Georgia"), FontStyles.Italic, FontWeights.Normal, FontStretches.Normal);

    private void DrawTerrain(DrawingContext dc, Rect sheet)
    {
        if (sheet.Left > 86)
        {
            var c = new Point(sheet.Left / 2, sheet.Top + 76);
            var inkColor = Color.FromRgb(84, 74, 52);
            var compass = CreatePen(inkColor, 1);
            dc.DrawEllipse(null, compass, c, 23, 23);
            dc.DrawEllipse(null, compass, c, 19, 19);
            for (int i = 0; i < 32; i++)
            {
                double angle = i * Math.PI / 16;
                var dir = new Vector(Math.Sin(angle), Math.Cos(angle));
                dc.DrawLine(compass, c + dir * 19, c + dir * (i % 8 == 0 ? 29 : 23));
            }
            dc.DrawLine(compass, c + new Vector(-19, 0), c + new Vector(19, 0));
            dc.DrawLine(compass, c + new Vector(0, -29), c + new Vector(0, 29));
            DrawArrowHead(dc, compass.Brush, c, c + new Vector(0, -29));
            DrawText(dc, "С", c + new Vector(-5, -49), 15, inkColor, MapFace);
        }
        dc.DrawImage(Terrain.Value.Paper, sheet);
        dc.PushClip(new RectangleGeometry(sheet));
        DrawRoad(dc, false);
        var ink = Color.FromRgb(76, 62, 42);
        void Caption(string label, double x, double y, double angle, Color color)
        {
            var point = WorldToScreen(new Point(x, y));
            dc.PushTransform(new RotateTransform(angle, point.X, point.Y));
            DrawText(dc, label, point, Math.Clamp(30 * _zoom, 11, 23), color, MapFace);
            dc.Pop();
        }
        Caption("С е в е р н а я   г р я д а", 510, 166, -7, ink);
        Caption("р. Талая", 1290, 204, 51, Color.FromRgb(32, 82, 103));
        Caption("Р А З Л О М", 2290, 156, 59, ink);
        Caption("Борки", 350, 682, 0, ink);
        Caption("ст. Лесная", 1090, 880, 0, ink);
        Caption("Сухое русло", 1540, 513, -24, ink);
        dc.Pop();
    }

    private void DrawRoad(DrawingContext dc, bool film)
    {
        var road = Geometry.Parse("M0,593 L240,618 371,727 600,765 750,850 1050,830 1350,870 1850,850 2080,817 2250,850 2500,761 M1050,830 L941,660 917,530 750,350 505,260 248,0");
        dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _offset.X, _offset.Y));
        dc.DrawGeometry(null, new Pen(film ? Brushes.DimGray : Brushes.SaddleBrown, 10), road);
        dc.DrawGeometry(null, new Pen(film ? Brushes.LightGray : Brushes.Wheat, 6), road);
        var random = new Random(7);
        foreach (var village in new Point[] { new(371, 727), new(1060, 841), new(2240, 823) })
        {
            for (int i = 0; i < 21; i++)
            {
                var place = village + new Vector(random.Next(-60, 61), random.Next(-39, 40));
                dc.DrawRectangle(film ? Brushes.Black : Brushes.DarkSlateGray, null, new Rect(place, new Size(10, 6)));
            }
        }
        dc.Pop();
    }

    private void DrawImpacts(DrawingContext dc)
    {
        if (!_session!.ShowPhotos) return;
        var sheet = new Rect(WorldToScreen(new Point()), new Size(_session.MapSettings.Width * _zoom, _session.MapSettings.Height * _zoom));
        int index = 0;
        foreach (var photo in _session.Scene.Impacts)
        {
            index++;
            var center = WorldToScreen(photo.Position);
            var radius = photo.RevealRadiusWorld * _zoom;
            var frame = new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2);
            var card = new Rect(frame.X - 4, frame.Y - 4, frame.Width + 8, frame.Height + 20);
            if (!card.IntersectsWith(new Rect(RenderSize))) continue;
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(95, 37, 26, 18)), null,
                new Rect(card.X + 3, card.Y + 4, card.Width, card.Height));
            dc.DrawRectangle(Brushes.FloralWhite, new Pen(Brushes.Tan, 1), card);
            dc.DrawRectangle(Brushes.Black, null, frame);
            dc.PushClip(new RectangleGeometry(frame));
            dc.PushClip(new RectangleGeometry(sheet));
            dc.DrawImage(Terrain.Value.Film, sheet);
            DrawRoad(dc, true);
            // The corners of the square print lie outside the circular observation area.
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(190, 22, 21, 20)), null,
                new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(frame), new EllipseGeometry(center, radius, radius)));
            if (photo.Shell == ShellType.HE)
                dc.DrawEllipse(Brushes.Black, new Pen(Brushes.Silver, 1), center, radius / 10, radius / 10);
            foreach (var mark in photo.Marks)
            {
                var p = WorldToScreen(mark.Position);
                bool enemy = mark.Type is MarkerType.Enemy or MarkerType.EnemyDeath;
                var color = enemy ? ContactChalk : Chalk;
                var pen = CreatePen(color, 2);
                dc.DrawEllipse(Brushes.FloralWhite, pen, p, 8, 8);
                if (mark.Type == MarkerType.EnemyDeath) DrawPencilCross(dc, p, color, 5);
                else if (enemy && mark.Number == 1) dc.DrawEllipse(pen.Brush, null, p, 3, 3);
                else
                {
                    dc.DrawLine(pen, p - new Vector(5, 0), p + new Vector(5, 0));
                    if (enemy) dc.DrawLine(pen, p - new Vector(0, 5), p + new Vector(0, 5));
                }
            }
            dc.Pop();
            dc.Pop();
            DrawText(dc, $"{index:00}  {photo.Time}  {photo.Shell}", new Point(frame.Left, frame.Bottom + 2),
                Math.Min(10, frame.Width / 8.5), Colors.Black, LabelTypeface);
        }
    }
}
