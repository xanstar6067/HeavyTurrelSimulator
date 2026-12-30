using System.Windows;
using System.Windows.Media;
using HeavyTurrelSimulator.Models;

namespace HeavyTurrelSimulator.Controls;

public sealed partial class TacticalMapControl
{
    private static readonly Color Chalk = Color.FromRgb(218, 216, 185);
    private static readonly Color ContactChalk = Color.FromRgb(226, 189, 145);
    private static readonly Color OldContactChalk = Color.FromRgb(195, 178, 133);
    private readonly List<Rect> _annotationLabelBounds = [];

    private void DrawBriefingFeatures(DrawingContext dc)
    {
        foreach (var report in _session!.Briefing.Reports)
        {
            var highlighted = _session.Briefing.SelectedReport?.Number == report.Number;
            dc.PushOpacity(highlighted ? 1 : .65);
            foreach (var sketch in report.Sketches)
            {
                var points = sketch.Points.Select(WorldToScreen).ToArray();
                if (points.Length == 0)
                {
                    continue;
                }
                switch (sketch.Kind)
                {
                    case ReportSketchKind.Road:
                        DrawPencilPath(dc, points, Chalk, 1.8);
                        DrawPencilPath(dc, points.Select(point => point + new Vector(0, 5)).ToArray(), Chalk, .7);
                        DrawPencilLabel(dc, sketch.Caption, points[points.Length / 2] + new Vector(-20, 12), Chalk);
                        break;
                    case ReportSketchKind.Ravine:
                        DrawPencilPath(dc, points, Chalk);
                        DrawPencilPath(dc, points.Select((point, index) => point + new Vector(5 + Math.Sin(index) * 3, 10)).ToArray(), Chalk, .9);
                        for (var index = 0; index < points.Length; index++)
                        {
                            dc.DrawLine(CreatePen(Chalk, .8), points[index] + new Vector(1, 3), points[index] + new Vector(4, 8));
                        }
                        DrawPencilLabel(dc, sketch.Caption, points[2] + new Vector(15, 20), Chalk);
                        break;
                    case ReportSketchKind.Ridge:
                        DrawPencilPath(dc, points, Chalk);
                        foreach (var point in points)
                        {
                            dc.DrawLine(CreatePen(Chalk, 1), point, point + new Vector(-4, 10));
                        }
                        DrawPencilLabel(dc, sketch.Caption, points[1] + new Vector(5, -25), Chalk);
                        break;
                    case ReportSketchKind.ApproximateContact:
                        dc.PushOpacity(_session.Briefing.Reports.Count >= 3 ? .28 : 1);
                        var approximatePen = new Pen(new SolidColorBrush(OldContactChalk), 1.2) { DashStyle = DashStyles.Dash };
                        dc.DrawEllipse(null, approximatePen, points[0], 95 * _zoom, 65 * _zoom);
                        if (_session.Briefing.Reports.Count < 3)
                        {
                            DrawText(dc, "?", points[0] + new Vector(-4, -10), 17, OldContactChalk, LabelTypeface);
                            var end = points[0] + new Vector(-90 * _zoom, 100 * _zoom);
                            dc.DrawLine(approximatePen, points[0] + new Vector(-30 * _zoom, 45 * _zoom), end);
                            DrawArrowHead(dc, approximatePen.Brush, points[0], end);
                        }
                        dc.Pop();
                        break;
                    case ReportSketchKind.SuspectedRift:
                        var riftPen = new Pen(new SolidColorBrush(ContactChalk), 1) { DashStyle = DashStyles.Dash };
                        dc.DrawEllipse(null, riftPen, points[0], Math.Max(17, 75 * _zoom), Math.Max(12, 50 * _zoom));
                        DrawText(dc, "?", points[0] + new Vector(-4, -8), 13, ContactChalk, LabelTypeface);
                        DrawPencilLabel(dc, sketch.Caption, points[0] + new Vector(-20, -40), ContactChalk);
                        break;
                    case ReportSketchKind.Detour:
                        DrawPencilPath(dc, points, Chalk, 1.6);
                        DrawArrowHead(dc, new SolidColorBrush(Chalk), points[^2], points[^1]);
                        DrawPencilLabel(dc, sketch.Caption, points[2] + new Vector(8, 8), Chalk);
                        break;
                    case ReportSketchKind.BrokenBridge:
                        dc.DrawLine(CreatePen(Chalk, 1), points[0] + new Vector(-9, -6), points[0] + new Vector(-9, 6));
                        dc.DrawLine(CreatePen(Chalk, 1), points[0] + new Vector(9, -6), points[0] + new Vector(9, 6));
                        DrawPencilCross(dc, points[0], ContactChalk, 8);
                        DrawPencilLabel(dc, sketch.Caption, points[0] + new Vector(12, -23), ContactChalk);
                        break;
                    case ReportSketchKind.Convoy:
                        for (var index = 0; index < 3; index++)
                        {
                            dc.DrawRectangle(new SolidColorBrush(Chalk), null, new Rect(points[0] + new Vector(-index * 9, -3), new Size(6, 8)));
                        }
                        DrawPencilLabel(dc, sketch.Caption, points[0] + new Vector(-20, 14), Chalk);
                        break;
                }
            }
            dc.Pop();
        }
    }

    private void DrawPencilMarker(DrawingContext dc, MapMarker marker)
    {
        var position = WorldToScreen(marker.Position);
        var briefing = _session!.Briefing;
        var source = briefing.GetMarkerSource(marker.Id);
        dc.PushOpacity(source == 0 || briefing.SelectedReport?.Number == briefing.GetMarkerDisplaySource(marker) ? 1 : .72);
        if (marker.Type is MarkerType.EnemyDeath or MarkerType.FriendlyDeath)
        {
            DrawPencilCross(dc, position, marker.Type == MarkerType.EnemyDeath ? ContactChalk : Chalk, 8);
            dc.Pop();
            return;
        }
        var stale = briefing.IsStale(marker);
        var color = marker.Type == MarkerType.Enemy ? stale ? OldContactChalk : ContactChalk : Chalk;
        var brush = new SolidColorBrush(color);
        var pen = new Pen(brush, 1.4) { DashStyle = stale ? DashStyles.Dash : DashStyles.Solid };
        switch (marker.Type)
        {
            case MarkerType.Enemy:
                dc.DrawEllipse(null, pen, position, 8, 8);
                if (stale)
                {
                    dc.DrawEllipse(null, new Pen(brush, .8) { DashStyle = DashStyles.Dash }, position, 65 * _zoom, 50 * _zoom);
                    DrawText(dc, "?", position + new Vector(-3.5, -8), 12, color, LabelTypeface);
                }
                else
                {
                    dc.DrawEllipse(brush, null, position, 2, 2);
                }
                DrawPencilLabel(dc, $"ЦЕЛЬ {marker.Number}" + (source > 0 ? $" / {briefing.GetObservationTime(marker)}{(stale ? " · устарело" : "")}" : ""),
                    position + new Vector(13, -17), color);
                break;
            case MarkerType.OwnGun:
                var angle = _session.TurretAzimuth * Math.PI / 180;
                var direction = new Vector(Math.Sin(angle), -Math.Cos(angle));
                var side = new Vector(direction.Y, -direction.X) * 3;
                dc.DrawRectangle(null, pen, new Rect(position + new Vector(-7, -7), new Size(14, 14)));
                dc.DrawLine(pen, position + side, position + direction * 19 + side);
                dc.DrawLine(pen, position - side, position + direction * 19 - side);
                DrawPencilLabel(dc, "АРТМАШИНА / 07", position + new Vector(12, 6), color);
                break;
            default:
                var geometry = new StreamGeometry();
                using (var context = geometry.Open())
                {
                    context.BeginFigure(position + new Vector(0, -8), false, true);
                    context.LineTo(position + new Vector(-7, 6), true, false);
                    context.LineTo(position + new Vector(7, 6), true, false);
                }
                dc.DrawGeometry(null, pen, geometry);
                var caption = marker.Type == MarkerType.Observer && source > 0
                    ? $"«Сосна»{(stale ? " / нет связи" : "")}" : marker.Type.ToDisplayName() + (marker.Number > 0 ? $" {marker.Number}" : "");
                DrawPencilLabel(dc, caption, position + new Vector(12, -12), color);
                break;
        }
        dc.Pop();
    }

    private static void DrawPencilPath(DrawingContext dc, IReadOnlyList<Point> points, Color color, double width = 1.2)
    {
        var pen = CreatePen(color, width);
        var trace = CreatePen(Color.FromArgb(65, color.R, color.G, color.B), .7);
        for (var index = 1; index < points.Count; index++)
        {
            dc.DrawLine(pen, points[index - 1], points[index]);
            dc.DrawLine(trace, points[index - 1] + new Vector(.8, -.6), points[index] + new Vector(-.7, .8));
        }
    }

    private static void DrawPencilCross(DrawingContext dc, Point point, Color color, double radius)
    {
        var pen = CreatePen(color, 1.8);
        dc.DrawLine(pen, point + new Vector(-radius, -radius), point + new Vector(radius, radius));
        dc.DrawLine(pen, point + new Vector(radius, -radius), point + new Vector(-radius, radius));
    }

    private void DrawPencilLabel(DrawingContext dc, string caption, Point position, Color color)
    {
        var text = CreateText(caption, 11, color, LabelTypeface);
        var x = Math.Clamp(position.X, 6, Math.Max(6, ActualWidth - text.Width - 8));
        var y = Math.Clamp(position.Y, 6, Math.Max(6, ActualHeight - text.Height - 36));
        var bounds = new Rect(x - 3, y - 2, text.Width + 6, text.Height + 4);
        for (var attempt = 0; attempt < 6 && _annotationLabelBounds.Any(rect => rect.IntersectsWith(bounds)); attempt++)
        {
            bounds.Y = Math.Clamp(bounds.Y - text.Height - 4, 4, Math.Max(4, ActualHeight - bounds.Height - 36));
        }
        _annotationLabelBounds.Add(bounds);
        dc.DrawText(text, new Point(bounds.X + 3, bounds.Y + 2));
    }
}
