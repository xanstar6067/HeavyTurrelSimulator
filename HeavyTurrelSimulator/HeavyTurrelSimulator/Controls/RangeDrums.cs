using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace HeavyTurrelSimulator.Controls;

public sealed class RangeDrums : FrameworkElement
{
    public static readonly DependencyProperty DistanceProperty = DependencyProperty.Register(
        nameof(Distance), typeof(double), typeof(RangeDrums),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender, OnDistanceChanged));
    public double Distance { get => (double)GetValue(DistanceProperty); set => SetValue(DistanceProperty, value); }

    private static readonly DependencyProperty TravelProperty = DependencyProperty.Register(
        "Travel", typeof(double), typeof(RangeDrums),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));
    private double _previous;

    private static void OnDistanceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var counter = (RangeDrums)sender;
        if (!counter.IsLoaded) return;
        counter._previous = (double)args.OldValue;
        counter.BeginAnimation(TravelProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(440))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        });
    }

    private static readonly LinearGradientBrush Cylinder = new(new GradientStopCollection
    {
        new(Color.FromRgb(8, 8, 7), 0), new(Color.FromRgb(79, 76, 64), .26),
        new(Color.FromRgb(47, 47, 41), .49), new(Color.FromRgb(24, 25, 22), .8),
        new(Colors.Black, 1)
    }, 90);

    protected override void OnRender(DrawingContext dc)
    {
        var box = new Rect(RenderSize);
        if (box.Width < 30 || box.Height < 20) return;
        var rim = new LinearGradientBrush(Color.FromRgb(26, 28, 23), Color.FromRgb(173, 165, 139), 84);
        dc.DrawRoundedRectangle(Brushes.Black, new Pen(rim, 3), box, 4, 4);
        box.Inflate(-5, -4);
        var digits = Distance.ToString("00.00", CultureInfo.InvariantCulture);
        var old = _previous.ToString("00.00", CultureInfo.InvariantCulture);
        int separator = digits.IndexOf('.');
        if (separator < 0 || digits.Length > 7)
        {
            DrawGlyph(dc, new Point(RenderSize.Width / 2, RenderSize.Height / 2), "— — —", 18, Brushes.Tan);
            return;
        }
        double width = (box.Width - 8) / (digits.Length - 1);
        double pitch = box.Height * .78;
        double travel = (double)GetValue(TravelProperty);
        double x = box.Left;
        for (int i = 0; i < digits.Length; i++)
        {
            if (i == separator)
            {
                DrawGlyph(dc, new Point(x + 4, box.Top + box.Height * .58), ",", 20, Brushes.Wheat);
                x += 8;
                continue;
            }
            var reel = new Rect(x + 1, box.Top, width - 2, box.Height);
            dc.DrawRectangle(Cylinder, null, reel);
            dc.PushClip(new RectangleGeometry(reel));
            int target = digits[i] - '0';
            int from = old.Length == digits.Length ? old[i] - '0' : 0;
            int sign = Distance >= _previous ? 1 : -1;
            int steps = ((target - from) * sign + 10) % 10;
            double offset = sign * steps * (1 - travel);
            for (int k = -1; k <= 1; k++)
            {
                int shift = k - (int)Math.Round(offset);
                double y = box.Top + box.Height / 2 + (shift + offset) * pitch;
                var number = ((target + shift + 20) % 10).ToString();
                DrawGlyph(dc, new Point(x + width / 2, y), number, Math.Min(26, width * 1.24),
                    i > separator ? Brushes.Wheat : Brushes.Ivory);
            }
            dc.Pop();
            x += width;
        }
        var glass = new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(230, 0, 0, 0), 0), new(Color.FromArgb(30, 255, 246, 202), .25),
            new(Colors.Transparent, .4), new(Colors.Transparent, .7), new(Color.FromArgb(220, 0, 0, 0), 1)
        }, 90);
        dc.DrawRectangle(glass, null, box);
    }

    private void DrawGlyph(DrawingContext dc, Point center, string glyph, double size, Brush color)
    {
        var text = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
            size, color, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, center - new Vector(text.Width / 2, text.Height / 2));
    }
}
