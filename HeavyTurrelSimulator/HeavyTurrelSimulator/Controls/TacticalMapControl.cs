using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using HeavyTurrelSimulator.Models;
using HeavyTurrelSimulator.ViewModels;

namespace HeavyTurrelSimulator.Controls;

public sealed class TacticalMapControl : FrameworkElement
{
    private static readonly Brush MapBrush = new SolidColorBrush(Color.FromRgb(31, 36, 31));
    private static readonly Brush MapAltBrush = new SolidColorBrush(Color.FromRgb(35, 41, 34));
    private static readonly Pen MajorGridPen = CreatePen(Color.FromArgb(185, 138, 151, 132), 1.1);
    private static readonly Pen MinorGridPen = CreatePen(Color.FromArgb(105, 109, 134, 118), 0.7);
    private static readonly Pen BorderPen = CreatePen(Color.FromRgb(183, 198, 173), 1.8);
    private static readonly Typeface LabelTypeface = new("Consolas");
    private static readonly Typeface StrongTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private GameSessionViewModel? _session;
    private double _zoom = 0.45;
    private Vector _offset;
    private bool _viewportInitialized;
    private bool _isPanning;
    private Point _panMouseStart;
    private Vector _panOffsetStart;
    private Point _mouseScreen;
    private Point? _draftStart;

    public TacticalMapControl()
    {
        Focusable = true;
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        Loaded += (_, _) => FitMap();
        SizeChanged += (_, _) =>
        {
            if (!_viewportInitialized)
            {
                FitMap();
            }
        };
        DataContextChanged += OnDataContextChanged;
    }

    public void FitMap()
    {
        if (_session is null || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var settings = _session.MapSettings;
        _zoom = Math.Min(ActualWidth / settings.Width, ActualHeight / settings.Height) * 0.92;
        _zoom = Math.Clamp(_zoom, 0.12, 4.0);
        _offset = new Vector(
            (ActualWidth - settings.Width * _zoom) / 2.0,
            (ActualHeight - settings.Height * _zoom) / 2.0);
        _viewportInitialized = true;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        drawingContext.DrawRectangle(new SolidColorBrush(Color.FromRgb(15, 18, 17)), null, new Rect(RenderSize));
        if (_session is null)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        DrawMap(drawingContext);
        DrawImpacts(drawingContext);
        DrawConstructions(drawingContext);
        DrawIntersections(drawingContext);
        DrawMarkers(drawingContext);
        DrawProjectiles(drawingContext);
        DrawDraft(drawingContext);
        DrawHover(drawingContext);
        DrawViewportBadge(drawingContext);
        drawingContext.Pop();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (_session is null)
        {
            return;
        }

        var screen = e.GetPosition(this);
        var world = ScreenToWorld(screen);
        var factor = e.Delta > 0 ? 1.16 : 1.0 / 1.16;
        _zoom = Math.Clamp(_zoom * factor, 0.12, 4.0);
        _offset = new Vector(screen.X - world.X * _zoom, screen.Y - world.Y * _zoom);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        if (e.ChangedButton == MouseButton.Middle)
        {
            _isPanning = true;
            _panMouseStart = e.GetPosition(this);
            _panOffsetStart = _offset;
            CaptureMouse();
            Cursor = Cursors.ScrollAll;
            e.Handled = true;
            return;
        }

        if (e.ChangedButton == MouseButton.Right)
        {
            _draftStart = null;
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (e.ChangedButton != MouseButton.Left || _session is null)
        {
            return;
        }

        var world = ClampToMap(ScreenToWorld(e.GetPosition(this)));
        if (_session.SelectedTool == MapTool.PlaceMarker)
        {
            _session.AddMarker(world);
            return;
        }

        if (_draftStart is null)
        {
            _draftStart = world;
            InvalidateVisual();
            return;
        }

        var type = _session.SelectedTool switch
        {
            MapTool.FiringLine => ConstructionType.FiringLine,
            MapTool.ReferenceLine => ConstructionType.ReferenceLine,
            MapTool.Radius => ConstructionType.Radius,
            _ => ConstructionType.ReferenceLine
        };
        _session.AddConstruction(type, _draftStart.Value, world);
        _draftStart = null;
        InvalidateVisual();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && _isPanning)
        {
            _isPanning = false;
            ReleaseMouseCapture();
            Cursor = Cursors.Arrow;
            e.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _mouseScreen = e.GetPosition(this);
        if (_isPanning)
        {
            var movement = _mouseScreen - _panMouseStart;
            _offset = _panOffsetStart + movement;
        }

        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        if (!_isPanning)
        {
            _mouseScreen = new Point(double.NaN, double.NaN);
            InvalidateVisual();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _draftStart = null;
            InvalidateVisual();
            e.Handled = true;
        }
        else if (e.Key == Key.F)
        {
            FitMap();
            e.Handled = true;
        }
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_session is not null)
        {
            _session.SceneChanged -= OnSceneChanged;
        }

        _session = e.NewValue as GameSessionViewModel;
        if (_session is not null)
        {
            _session.SceneChanged += OnSceneChanged;
        }

        _viewportInitialized = false;
        FitMap();
    }

    private void OnSceneChanged(object? sender, EventArgs e) => InvalidateVisual();

    private void DrawMap(DrawingContext dc)
    {
        var settings = _session!.MapSettings;
        var topLeft = WorldToScreen(new Point(0, 0));
        var mapRect = new Rect(topLeft, new Size(settings.Width * _zoom, settings.Height * _zoom));
        dc.DrawRectangle(MapBrush, null, mapRect);

        for (var row = 0; row < settings.Rows; row++)
        {
            for (var column = 0; column < settings.Columns; column++)
            {
                if ((row + column) % 2 == 0)
                {
                    var cellTopLeft = WorldToScreen(new Point(column * settings.MajorCellWorldSize, row * settings.MajorCellWorldSize));
                    dc.DrawRectangle(
                        MapAltBrush,
                        null,
                        new Rect(cellTopLeft, new Size(settings.MajorCellWorldSize * _zoom, settings.MajorCellWorldSize * _zoom)));
                }
            }
        }

        for (var column = 0; column <= settings.Columns; column++)
        {
            var x = WorldToScreen(new Point(column * settings.MajorCellWorldSize, 0)).X;
            dc.DrawLine(MajorGridPen, new Point(x, topLeft.Y), new Point(x, topLeft.Y + settings.Height * _zoom));
        }

        for (var row = 0; row <= settings.Rows; row++)
        {
            var y = WorldToScreen(new Point(0, row * settings.MajorCellWorldSize)).Y;
            dc.DrawLine(MajorGridPen, new Point(topLeft.X, y), new Point(topLeft.X + settings.Width * _zoom, y));
        }

        dc.DrawRectangle(null, BorderPen, mapRect);

        var labelSize = Math.Clamp(11 * Math.Sqrt(_zoom / 0.45), 9, 18);
        for (var row = 0; row < settings.Rows; row++)
        {
            for (var column = 0; column < settings.Columns; column++)
            {
                var coordinateRow = settings.Rows - 1 - row;
                var cellName = $"{ColumnName(column)}{coordinateRow}";
                var labelPoint = WorldToScreen(new Point(
                    column * settings.MajorCellWorldSize + 6 / _zoom,
                    row * settings.MajorCellWorldSize + 4 / _zoom));
                DrawText(dc, cellName, labelPoint, labelSize, Color.FromArgb(210, 210, 218, 202), LabelTypeface);
            }
        }
    }

    private void DrawHover(DrawingContext dc)
    {
        if (_session is null || double.IsNaN(_mouseScreen.X) || _isPanning)
        {
            return;
        }

        var world = ScreenToWorld(_mouseScreen);
        var settings = _session.MapSettings;
        if (!IsInsideMap(world, settings))
        {
            return;
        }

        var column = Math.Clamp((int)(world.X / settings.MajorCellWorldSize), 0, settings.Columns - 1);
        var rowTop = Math.Clamp((int)(world.Y / settings.MajorCellWorldSize), 0, settings.Rows - 1);
        var coordinateRow = settings.Rows - 1 - rowTop;
        var cellOrigin = new Point(column * settings.MajorCellWorldSize, rowTop * settings.MajorCellWorldSize);

        if (_zoom >= 0.72)
        {
            var cellTopLeft = WorldToScreen(cellOrigin);
            var size = settings.MajorCellWorldSize * _zoom;
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(25, 177, 223, 194)), null, new Rect(cellTopLeft, new Size(size, size)));
            for (var index = 1; index < settings.Subdivisions; index++)
            {
                var offsetWorld = index * settings.MajorCellWorldSize / settings.Subdivisions;
                var x = WorldToScreen(new Point(cellOrigin.X + offsetWorld, cellOrigin.Y)).X;
                var y = WorldToScreen(new Point(cellOrigin.X, cellOrigin.Y + offsetWorld)).Y;
                dc.DrawLine(MinorGridPen, new Point(x, cellTopLeft.Y), new Point(x, cellTopLeft.Y + size));
                dc.DrawLine(MinorGridPen, new Point(cellTopLeft.X, y), new Point(cellTopLeft.X + size, y));
            }
        }

        var localX = world.X - cellOrigin.X;
        var localY = world.Y - cellOrigin.Y;
        var subSize = settings.MajorCellWorldSize / settings.Subdivisions;
        var subX = Math.Clamp((int)(localX / subSize), 0, settings.Subdivisions - 1);
        var subY = settings.Subdivisions - 1 - Math.Clamp((int)(localY / subSize), 0, settings.Subdivisions - 1);
        var caption = $"{ColumnName(column)}{coordinateRow}  ·  {subX}:{subY}";

        var text = CreateText(caption, 13, Color.FromRgb(230, 238, 219), StrongTypeface);
        var tooltipPoint = new Point(
            Math.Min(_mouseScreen.X + 15, ActualWidth - text.Width - 24),
            Math.Min(_mouseScreen.Y + 18, ActualHeight - text.Height - 18));
        var background = new Rect(tooltipPoint.X - 7, tooltipPoint.Y - 4, text.Width + 14, text.Height + 8);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(235, 20, 25, 22)), new Pen(new SolidColorBrush(Color.FromRgb(105, 153, 126)), 1), background, 3, 3);
        dc.DrawText(text, tooltipPoint);
    }

    private void DrawConstructions(DrawingContext dc)
    {
        foreach (var construction in _session!.Scene.Constructions)
        {
            DrawConstruction(dc, construction.Type, construction.Start, construction.End, false);
        }
    }

    private void DrawConstruction(DrawingContext dc, ConstructionType type, Point start, Point end, bool isDraft)
    {
        var startScreen = WorldToScreen(start);
        var endScreen = WorldToScreen(end);
        var color = type switch
        {
            ConstructionType.FiringLine => Color.FromRgb(255, 76, 76),
            ConstructionType.ReferenceLine => Color.FromRgb(239, 207, 74),
            _ => Color.FromRgb(229, 236, 232)
        };
        var brush = new SolidColorBrush(isDraft ? Color.FromArgb(165, color.R, color.G, color.B) : color);
        var pen = new Pen(brush, isDraft ? 1.5 : 2.0)
        {
            DashStyle = type == ConstructionType.Radius
                ? new DashStyle([7.0, 5.0], 0)
                : new DashStyle([10.0, 3.0, 2.0, 3.0], 0)
        };

        if (type == ConstructionType.Radius)
        {
            var radius = (endScreen - startScreen).Length;
            dc.DrawEllipse(null, pen, startScreen, radius, radius);
            dc.DrawEllipse(brush, null, startScreen, 3.5, 3.5);
            dc.DrawLine(pen, startScreen, endScreen);
        }
        else
        {
            dc.DrawLine(pen, startScreen, endScreen);
            DrawArrowHead(dc, brush, startScreen, endScreen);
            dc.DrawEllipse(brush, null, startScreen, 3.5, 3.5);
        }

        var distance = _session!.GetDistanceKm(start, end);
        var caption = type == ConstructionType.Radius
            ? $"R {distance:0.00} км"
            : $"{GameSessionViewModel.GetAzimuth(start, end):000.0}°  {distance:0.00} км";
        var labelAt = new Point((startScreen.X + endScreen.X) / 2 + 8, (startScreen.Y + endScreen.Y) / 2 - 23);
        DrawConstructionLabel(dc, caption, labelAt, color);
    }

    private void DrawDraft(DrawingContext dc)
    {
        if (_draftStart is null || _session is null || double.IsNaN(_mouseScreen.X) || _session.SelectedTool == MapTool.PlaceMarker)
        {
            return;
        }

        var end = ClampToMap(ScreenToWorld(_mouseScreen));
        var type = _session.SelectedTool switch
        {
            MapTool.FiringLine => ConstructionType.FiringLine,
            MapTool.ReferenceLine => ConstructionType.ReferenceLine,
            _ => ConstructionType.Radius
        };
        DrawConstruction(dc, type, _draftStart.Value, end, true);
    }

    private void DrawMarkers(DrawingContext dc)
    {
        foreach (var marker in _session!.Scene.Markers)
        {
            if (marker.IsDestroyed && marker.Type == MarkerType.Enemy)
            {
                continue;
            }

            DrawMarker(dc, marker);
        }
    }

    private void DrawMarker(DrawingContext dc, MapMarker marker)
    {
        var tip = WorldToScreen(marker.Position);
        if (marker.Type is MarkerType.FriendlyDeath or MarkerType.EnemyDeath)
        {
            var color = marker.Type == MarkerType.EnemyDeath ? Color.FromRgb(241, 77, 68) : Color.FromRgb(76, 157, 226);
            var pen = new Pen(new SolidColorBrush(color), 3.2);
            dc.DrawLine(pen, new Point(tip.X - 9, tip.Y - 9), new Point(tip.X + 9, tip.Y + 9));
            dc.DrawLine(pen, new Point(tip.X + 9, tip.Y - 9), new Point(tip.X - 9, tip.Y + 9));
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(150, color.R, color.G, color.B)), 1), tip, 13, 13);
            return;
        }

        var colorValue = marker.Type switch
        {
            MarkerType.Enemy => Color.FromRgb(225, 68, 61),
            MarkerType.Evacuation => Color.FromRgb(66, 194, 106),
            MarkerType.Observer or MarkerType.Friendly => Color.FromRgb(64, 149, 225),
            MarkerType.OwnGun => Color.FromRgb(75, 206, 216),
            _ => Color.FromRgb(218, 220, 209)
        };
        var brush = new SolidColorBrush(colorValue);
        var outline = new Pen(new SolidColorBrush(Color.FromArgb(235, 12, 18, 18)), 1.6);

        var bodyCenter = new Point(tip.X, tip.Y - 17);
        var triangle = new StreamGeometry();
        using (var context = triangle.Open())
        {
            context.BeginFigure(tip, true, true);
            context.LineTo(new Point(tip.X - 8, tip.Y - 12), true, false);
            context.LineTo(new Point(tip.X + 8, tip.Y - 12), true, false);
        }
        triangle.Freeze();
        dc.DrawGeometry(brush, outline, triangle);
        dc.DrawEllipse(brush, outline, bodyCenter, marker.Type == MarkerType.OwnGun ? 14 : 12, marker.Type == MarkerType.OwnGun ? 14 : 12);

        if (marker.Type == MarkerType.OwnGun)
        {
            var angle = _session!.TurretAzimuth * Math.PI / 180.0;
            var direction = new Vector(Math.Sin(angle), -Math.Cos(angle));
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(10, 40, 45)), 4), bodyCenter, bodyCenter + direction * 20);
            DrawText(dc, "II", new Point(bodyCenter.X - 5.5, bodyCenter.Y - 8), 11, Color.FromRgb(6, 30, 33), StrongTypeface);
        }
        else
        {
            var label = marker.Number > 0 ? marker.Number.ToString() : marker.Type == MarkerType.Friendly ? "F" : "•";
            var text = CreateText(label, 12, Color.FromRgb(12, 23, 25), StrongTypeface);
            dc.DrawText(text, new Point(bodyCenter.X - text.Width / 2, bodyCenter.Y - text.Height / 2));
        }
    }

    private void DrawProjectiles(DrawingContext dc)
    {
        foreach (var projectile in _session!.Scene.Projectiles)
        {
            const int segments = 40;
            var basePoints = Enumerable.Range(0, segments + 1)
                .Select(index => GetProjectileScreenPoint(projectile, index / (double)segments))
                .ToList();
            var fullPen = new Pen(new SolidColorBrush(Color.FromArgb(90, 225, 232, 218)), 1)
            {
                DashStyle = new DashStyle([4.0, 5.0], 0)
            };
            for (var index = 1; index < basePoints.Count; index++)
            {
                dc.DrawLine(fullPen, basePoints[index - 1], basePoints[index]);
            }

            var traveledPen = new Pen(
                new SolidColorBrush(projectile.Shell == ShellType.HE ? Color.FromRgb(255, 142, 72) : Color.FromRgb(255, 238, 135)),
                2.5);
            var traveledSegments = Math.Max(1, (int)Math.Floor(projectile.Progress * segments));
            for (var index = 1; index <= traveledSegments; index++)
            {
                dc.DrawLine(traveledPen, basePoints[index - 1], basePoints[index]);
            }

            var shellPoint = GetProjectileScreenPoint(projectile, projectile.Progress);
            dc.DrawEllipse(traveledPen.Brush, new Pen(Brushes.White, 1), shellPoint, 5.5, 5.5);
            var altitude = 4 * projectile.Progress * (1 - projectile.Progress);
            DrawText(dc, $"{projectile.Shell}  {altitude * 100:0}%", shellPoint + new Vector(9, -21), 10, Colors.White, LabelTypeface);
        }
    }

    private Point GetProjectileScreenPoint(ProjectileState projectile, double progress)
    {
        var start = WorldToScreen(projectile.Start);
        var end = WorldToScreen(projectile.Target);
        var basePoint = start + (end - start) * progress;
        var delta = end - start;
        if (delta.LengthSquared < 0.001)
        {
            return basePoint;
        }

        delta.Normalize();
        var perpendicular = new Vector(-delta.Y, delta.X) * (projectile.WeaponIndex == 0 ? -1 : 1);
        var bow = Math.Min(100, (end - start).Length * 0.14) * 4 * progress * (1 - progress);
        return basePoint + perpendicular * bow;
    }

    private void DrawImpacts(DrawingContext dc)
    {
        foreach (var impact in _session!.Scene.Impacts)
        {
            var center = WorldToScreen(impact.Position);
            var revealRadius = impact.RevealRadiusWorld * _zoom;
            var revealColor = impact.Shell == ShellType.STAR
                ? Color.FromArgb(30, 255, 241, 163)
                : Color.FromArgb(20, 211, 221, 199);
            dc.DrawEllipse(new SolidColorBrush(revealColor), new Pen(new SolidColorBrush(Color.FromArgb(80, revealColor.R, revealColor.G, revealColor.B)), 1), center, revealRadius, revealRadius);

            if (impact.Shell == ShellType.HE)
            {
                var lethalRadius = 1.5 * _session.MapSettings.MajorCellWorldSize / _session.MapSettings.Subdivisions * _zoom;
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(75, 229, 78, 44)), new Pen(new SolidColorBrush(Color.FromRgb(239, 111, 68)), 1.5), center, lethalRadius, lethalRadius);
                DrawText(dc, "HE", center + new Vector(7, 5), 10, Color.FromRgb(255, 187, 132), StrongTypeface);
            }
            else
            {
                var rays = new Pen(new SolidColorBrush(Color.FromRgb(255, 237, 159)), 2);
                dc.DrawLine(rays, center + new Vector(-9, 0), center + new Vector(9, 0));
                dc.DrawLine(rays, center + new Vector(0, -9), center + new Vector(0, 9));
                dc.DrawLine(rays, center + new Vector(-6, -6), center + new Vector(6, 6));
                dc.DrawLine(rays, center + new Vector(6, -6), center + new Vector(-6, 6));
            }
        }
    }

    private void DrawIntersections(DrawingContext dc)
    {
        var radii = _session!.Scene.Constructions.Where(item => item.Type == ConstructionType.Radius).ToList();
        var references = _session.Scene.Constructions.Where(item => item.Type == ConstructionType.ReferenceLine).ToList();
        var points = new List<Point>();

        for (var first = 0; first < radii.Count; first++)
        {
            for (var second = first + 1; second < radii.Count; second++)
            {
                points.AddRange(GetCircleCircleIntersections(radii[first], radii[second]));
            }

            foreach (var line in references)
            {
                points.AddRange(GetCircleLineIntersections(radii[first], line));
            }
        }

        var pen = new Pen(new SolidColorBrush(Color.FromRgb(110, 239, 211)), 2);
        foreach (var point in points.Where(point => IsInsideMap(point, _session.MapSettings)))
        {
            var screen = WorldToScreen(point);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(60, 110, 239, 211)), pen, screen, 8, 8);
            dc.DrawLine(pen, screen + new Vector(-11, 0), screen + new Vector(11, 0));
            dc.DrawLine(pen, screen + new Vector(0, -11), screen + new Vector(0, 11));
        }
    }

    private void DrawViewportBadge(DrawingContext dc)
    {
        var caption = $"МАСШТАБ {_zoom * 100:0}%   ·   F — показать всю карту   ·   ПКМ/Esc — отменить точку";
        var text = CreateText(caption, 10.5, Color.FromRgb(172, 191, 178), LabelTypeface);
        var rect = new Rect(12, ActualHeight - 32, text.Width + 18, 23);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(210, 14, 19, 17)), null, rect, 3, 3);
        dc.DrawText(text, new Point(21, ActualHeight - 29));
    }

    private void DrawConstructionLabel(DrawingContext dc, string caption, Point point, Color color)
    {
        var text = CreateText(caption, 11, color, StrongTypeface);
        var rect = new Rect(point.X - 5, point.Y - 2, text.Width + 10, text.Height + 4);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(215, 19, 22, 20)), new Pen(new SolidColorBrush(Color.FromArgb(130, color.R, color.G, color.B)), 1), rect, 2, 2);
        dc.DrawText(text, point);
    }

    private static void DrawArrowHead(DrawingContext dc, Brush brush, Point start, Point end)
    {
        var direction = end - start;
        if (direction.LengthSquared < 1)
        {
            return;
        }

        direction.Normalize();
        var perpendicular = new Vector(-direction.Y, direction.X);
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(end, true, true);
            context.LineTo(end - direction * 13 + perpendicular * 6, true, false);
            context.LineTo(end - direction * 13 - perpendicular * 6, true, false);
        }
        geometry.Freeze();
        dc.DrawGeometry(brush, null, geometry);
    }

    private static IEnumerable<Point> GetCircleCircleIntersections(MapConstruction first, MapConstruction second)
    {
        var radiusA = (first.End - first.Start).Length;
        var radiusB = (second.End - second.Start).Length;
        var centerDelta = second.Start - first.Start;
        var distance = centerDelta.Length;
        if (distance < 0.0001 || distance > radiusA + radiusB || distance < Math.Abs(radiusA - radiusB))
        {
            yield break;
        }

        var along = (radiusA * radiusA - radiusB * radiusB + distance * distance) / (2 * distance);
        var heightSquared = radiusA * radiusA - along * along;
        if (heightSquared < -0.001)
        {
            yield break;
        }

        var direction = centerDelta / distance;
        var basePoint = first.Start + direction * along;
        var height = Math.Sqrt(Math.Max(0, heightSquared));
        var perpendicular = new Vector(-direction.Y, direction.X);
        yield return basePoint + perpendicular * height;
        if (height > 0.001)
        {
            yield return basePoint - perpendicular * height;
        }
    }

    private static IEnumerable<Point> GetCircleLineIntersections(MapConstruction circle, MapConstruction line)
    {
        var direction = line.End - line.Start;
        var a = direction * direction;
        if (a < 0.0001)
        {
            yield break;
        }

        var fromCenter = line.Start - circle.Start;
        var radius = (circle.End - circle.Start).Length;
        var b = 2 * (fromCenter * direction);
        var c = fromCenter * fromCenter - radius * radius;
        var discriminant = b * b - 4 * a * c;
        if (discriminant < 0)
        {
            yield break;
        }

        var root = Math.Sqrt(discriminant);
        var first = (-b - root) / (2 * a);
        var second = (-b + root) / (2 * a);
        if (first is >= 0 and <= 1)
        {
            yield return line.Start + direction * first;
        }
        if (second is >= 0 and <= 1 && Math.Abs(second - first) > 0.0001)
        {
            yield return line.Start + direction * second;
        }
    }

    private Point WorldToScreen(Point world) => new(world.X * _zoom + _offset.X, world.Y * _zoom + _offset.Y);

    private Point ScreenToWorld(Point screen) => new((screen.X - _offset.X) / _zoom, (screen.Y - _offset.Y) / _zoom);

    private Point ClampToMap(Point point)
    {
        var settings = _session!.MapSettings;
        return new Point(Math.Clamp(point.X, 0, settings.Width), Math.Clamp(point.Y, 0, settings.Height));
    }

    private static bool IsInsideMap(Point point, MapSettings settings) =>
        point.X >= 0 && point.Y >= 0 && point.X <= settings.Width && point.Y <= settings.Height;

    private static string ColumnName(int zeroBasedColumn)
    {
        var result = string.Empty;
        var value = zeroBasedColumn + 1;
        while (value > 0)
        {
            value--;
            result = (char)('A' + value % 26) + result;
            value /= 26;
        }
        return result;
    }

    private static Pen CreatePen(Color color, double thickness)
    {
        var pen = new Pen(new SolidColorBrush(color), thickness);
        pen.Freeze();
        return pen;
    }

    private FormattedText CreateText(string text, double fontSize, Color color, Typeface typeface) =>
        new(
            text,
            System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            new SolidColorBrush(color),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private void DrawText(DrawingContext dc, string text, Point point, double fontSize, Color color, Typeface typeface) =>
        dc.DrawText(CreateText(text, fontSize, color, typeface), point);
}
