using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HeavyTurrelSimulator.Controls;

public enum InstrumentKind { Panel, Azimuth, Elevation, Charges, Lamp, Selector, Fire, Key }

public sealed class Instrument : FrameworkElement
{
    public InstrumentKind Kind { get; set; }
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(Instrument), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    private static Color Rgb(int c) => Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c);
    private static Brush Ink(int c) => new SolidColorBrush(Rgb(c));
    private static Brush Metal(int a, int b) => new LinearGradientBrush(Rgb(a), Rgb(b), 78);
    private static Brush Dome(int a, int b) => new RadialGradientBrush(Rgb(a), Rgb(b))
    {
        GradientOrigin = new Point(.34, .18), RadiusX = .65, RadiusY = .8
    };
    private static readonly Brush Steel = new LinearGradientBrush(new GradientStopCollection
    {
        new(Rgb(0x48483e), 0), new(Rgb(0xd5cdb1), .22), new(Rgb(0x77776b), .44),
        new(Rgb(0x363830), .7), new(Rgb(0xa6a692), 1)
    }, 54);
    private static readonly Brush Grain = CreateGrain();

    private static Brush CreateGrain()
    {
        const int size = 128;
        var pixels = new byte[size * size * 4];
        var random = new Random(1954);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = pixels[i + 1] = pixels[i + 2] = (byte)(random.Next(2) * 255);
            pixels[i + 3] = (byte)random.Next(17);
        }
        var bitmap = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4);
        return new ImageBrush(bitmap) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, size, size) };
    }

    private static void Disc(DrawingContext dc, Point p, double radius, Brush fill) =>
        dc.DrawEllipse(fill, null, p, radius, radius);

    private static Vector Ray(double degrees, double length)
    {
        var radians = degrees * Math.PI / 180;
        return new Vector(Math.Sin(radians) * length, -Math.Cos(radians) * length);
    }

    private void Label(DrawingContext dc, Point p, string label, double size, int color)
    {
        var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Consolas"), size, Ink(color), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, p - new Vector(text.Width / 2, text.Height / 2));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var box = new Rect(RenderSize);
        var c = new Point(box.Width / 2, box.Height / 2);
        double r = Math.Min(c.X, c.Y);
        if (r < 1) return;
        switch (Kind)
        {
            case InstrumentKind.Panel:
                dc.DrawRoundedRectangle(Metal(0x59645b, 0x303931), new Pen(Ink(0x899083), 1), box, 5, 5);
                dc.DrawRectangle(Grain, null, box);
                DrawWear(dc, box, 1954 + (int)Value, 65);
                foreach (double x in new[] { 10d, box.Width - 10 })
                foreach (double y in new[] { 10d, box.Height - 10 })
                {
                    var p = new Point(x, y);
                    Disc(dc, p, 5.2, Ink(0x242823));
                    Disc(dc, p, 4.3, Steel);
                    var v = Ray(x + y, 3.6);
                    dc.DrawLine(new Pen(Brushes.Black, 1.3), p - v, p + v);
                }
                break;
            case InstrumentKind.Elevation:
            case InstrumentKind.Azimuth:
                dc.PushTransform(new MatrixTransform(r / 60, 0, 0, r / 60, c.X, c.Y));
                Dial(dc, Kind == InstrumentKind.Azimuth);
                dc.Pop();
                break;
            case InstrumentKind.Charges:
                for (int i = 0; i < 6; i++)
                    Lamp(dc, new Point((i + .5) * box.Width / 6, c.Y), Math.Min(r, box.Width / 13), i < Value ? 1 : 0);
                break;
            case InstrumentKind.Lamp:
                Lamp(dc, c, r, Value);
                break;
            case InstrumentKind.Selector:
                Disc(dc, c, 16, Steel);
                Disc(dc, c, 13, Ink(0x161914));
                Disc(dc, c, 10, Dome(0xb7af94, 0x423e32));
                var tip = c + new Vector(Value > 0 ? 20 : -20, -5);
                dc.DrawLine(new Pen(Ink(0x14140f), 10), c, tip);
                dc.DrawLine(new Pen(Steel, 8), c, tip);
                Disc(dc, tip, 9, Dome(0x65655b, 0x0d0e0b));
                Disc(dc, tip + new Vector(-2, -3), 2, Ink(0xbbbaa6));
                break;
            case InstrumentKind.Fire:
                Disc(dc, c, r, Ink(0x181a15));
                Disc(dc, c, r - 2, Steel);
                Disc(dc, c, r - 6, Ink(0x230f09));
                Disc(dc, c - new Vector(0, Value > 0 ? 0 : 2), r - 9,
                    Value > 0 ? Dome(0xbf3926, 0x5c120b) : Dome(0xff6750, 0x8e1309));
                break;
            case InstrumentKind.Key:
                dc.DrawRoundedRectangle(Steel, new Pen(Ink(0x111410), 2), box, 6, 6);
                box.Inflate(-3, -3);
                dc.DrawRoundedRectangle(Ink(0x10120f), null, box, 4, 4);
                box.Inflate(-2, -2);
                box.Offset(0, Value > 0 ? 1 : -1);
                dc.DrawRoundedRectangle(Value > 0 ? Metal(0x171913, 0x363933) : Metal(0x51534a, 0x1d201b),
                    new Pen(Ink(0x64665b), 1), box, 3, 3);
                var key = TemplatedParent as System.Windows.Controls.Button;
                int seed = (key?.Content as string)?.FirstOrDefault() ?? 0;
                if (key?.DataContext is ViewModels.WeaponStationViewModel station) seed += station.Index;
                DrawWear(dc, box, seed, 6);
                break;
        }
    }

    // Keep chips fixed when a control is redrawn or a key is depressed.
    private static void DrawWear(DrawingContext dc, Rect box, int seed, int count)
    {
        var random = new Random(seed);
        var bareMetal = new Pen(new SolidColorBrush(Color.FromArgb(130, 212, 195, 154)), .9);
        var oxide = new Pen(new SolidColorBrush(Color.FromArgb(140, 39, 27, 16)), 1.6);
        dc.PushClip(new RectangleGeometry(box, 4, 4));
        for (int i = 0; i < count; i++)
        {
            bool vertical = random.Next(4) == 0;
            double edge = random.Next(2);
            var p = new Point(box.Left + box.Width * (vertical ? edge : random.NextDouble()),
                              box.Top + box.Height * (vertical ? random.NextDouble() : edge));
            for (int j = 0; j < 11; j++)
            {
                double d = random.NextDouble() * 4 * (1 - 2 * edge);
                double t = random.NextDouble() * 13 - 6;
                var start = p + (vertical ? new Vector(d, t) : new Vector(t, d));
                var end = start + Ray((vertical ? 0 : 90) + random.Next(-18, 19), random.Next(1, 7));
                dc.DrawLine(oxide, start, end);
                dc.DrawLine(bareMetal, start + new Vector(.4, .7), end);
            }
        }
        dc.PushOpacity(.42);
        for (int i = 0; i < count; i++)
        {
            var p = new Point(box.Left + random.NextDouble() * box.Width, box.Top + random.NextDouble() * box.Height);
            dc.DrawLine(bareMetal, p, p + Ray(random.Next(180), random.Next(2, 19)));
        }
        dc.Pop();
        dc.Pop();
    }

    private static void Lamp(DrawingContext dc, Point p, double r, double state)
    {
        Disc(dc, p, r, Steel);
        Disc(dc, p, r * .83, Ink(0x141710));
        if (state > 0)
        {
            var glow = state == 2 ? 0x77ff95 : 0xffae24;
            Disc(dc, p, r * 1.65, new RadialGradientBrush(Rgb(glow), Color.FromArgb(0, 255, 206, 90)));
            Disc(dc, p, r * .64, Dome(0xfffdd8, glow));
        }
        else Disc(dc, p, r * .65, Dome(0x605847, 0x201e18));
        Disc(dc, p - new Vector(r * .22, r * .31), r * .13, Ink(0xd3cdb3));
    }

    private void Dial(DrawingContext dc, bool compass)
    {
        Point origin = new();
        Disc(dc, origin, 60, Ink(0x171a17));
        Disc(dc, origin, 58, Steel);
        Disc(dc, origin, 56, Metal(0x41433c, 0x101310));
        Disc(dc, origin, 51, Steel);
        Disc(dc, origin, 49, Ink(0x141510));
        Disc(dc, origin, 47, Dome(0xfff4ce, 0xb9ae8e));
        const int black = 0x25231c;
        int steps = compass ? 72 : 60;
        for (int i = 0; i <= steps; i++)
        {
            double angle = compass ? i * 5 : i * 4.5 - 135;
            bool major = i % (compass ? 6 : 10) == 0;
            int color = !compass && i >= 55 ? 0x9d2519 : black;
            dc.DrawLine(new Pen(Ink(color), major ? 1.65 : .8), origin + Ray(angle, 44),
                origin + Ray(angle, major ? 36 : 40));
            if (major && (!compass || (i != steps && i % 12 == 0)))
                Label(dc, origin + Ray(angle, 29), (compass ? i * 5 : i).ToString(), 9.5, color);
        }
        if (!compass) Label(dc, new Point(0, 32), "ГРАД", 8, black);
        double needle = compass ? Value : Value * 4.5 - 135;
        dc.DrawLine(new Pen(Ink(0x8e2013), 2.3), origin - Ray(needle, 10), origin + Ray(needle, 42));
        Disc(dc, origin, 5, Ink(black));
        Disc(dc, origin, 3, Steel);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(34, 255, 255, 255)), null, new Point(-6, -23), 33, 14);
    }
}
