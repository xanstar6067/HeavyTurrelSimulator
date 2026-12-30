using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HeavyTurrelSimulator.Controls;

// Both prints use the same height field, geology and waterways.
internal sealed class SectorTerrain
{
    private const int Width = 2500, Height = 1100;
    internal readonly BitmapSource Paper;
    internal readonly BitmapSource Film;

    internal SectorTerrain()
    {
        var paper = new byte[Width * Height * 3];
        var film = new byte[Width * Height];
        var height = new double[Width * Height];
        Parallel.For(0, Height, y =>
        {
            for (int x = 0; x < Width; x++)
            {
                double u = x + 110 * Noise(x, y, 184) + 32 * Noise(x, y, 60);
                double v = y + 100 * Noise(y, x, 161) + 29 * Noise(y, x, 51);
                height[y * Width + x] = 220 + 81 * Math.Sin(u / 176 + v / 142)
                    + 54 * Math.Cos(v / 94 - u / 236) + 54 * Noise(x, y, 123)
                    + 17 * Noise(x, y, 43) + 4 * Noise(x, y, 13);
            }
        });
        Parallel.For(0, Height, y =>
        {
            var random = new Random(559 + y);
            double river = 1850 + (y - 850) * .79 + 60 * Math.Sin((y - 850) / 82.0)
                + 12 * Math.Sin((y - 850) / 19.0);
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                double z = height[i];
                double dx = z - height[i - (x == 0 ? 0 : 1)];
                double dy = z - height[i - (y == 0 ? 0 : Width)];
                double shade = Math.Clamp((dx + dy) * 9, -35, 29);
                double grain = random.NextDouble() - .5;
                double tone = grain * 15 + shade * .5 + Noise(x, y, 90) * 10;
                double r = 232, g = 219, b = 179;
                double grey = 152 + shade * 1.8 + grain * 49 + Noise(x, y, 29) * 36;
                if (Noise(x, y, 161) + .42 * Noise(x, y, 44) + .13 * Noise(x, y, 9) > .31)
                {
                    r -= 53; g -= 24; b -= 28;
                    grey -= 48 + Noise(x, y, 5) * 39;
                    tone += grain * 24;
                }
                double level = Math.Round(z / 17);
                double distance = Math.Abs(z - level * 17) / Math.Max(.28, Math.Sqrt(dx * dx + dy * dy));
                double ink = Math.Clamp((level % 5 == 0 ? 1.8 : 1.15) - distance, 0, 1);
                r -= ink * 63; g -= ink * 83; b -= ink * 76;
                if (Math.Abs(x - river) < 9 + 5 * Math.Sin(y / 27.0))
                {
                    r = 103; g = 153; b = 164; grey = 54 + grain * 20;
                }
                // A broken escarpment with a narrower subsidiary fracture.
                double axis = 2150 - .66 * (y - 250) + 75 * Noise(y, 3, 83)
                    + 30 * Noise(y, 2, 21) + 14 * Noise(y, 6, 6);
                double edge = Math.Abs(x - axis) - (54 + 24 * Noise(y, 8, 53)) * Math.Sin((y + 60) / 775.0 * Math.PI);
                if (y is > 240 and < 542)
                    edge = Math.Min(edge, Math.Abs(x - (2200 + (y - 310) * .72 + 33 * Noise(y, 4, 33))) - 19 * Math.Sin((y - 240) * Math.PI / 302));
                if (y < 715 && edge < 30)
                {
                    double rock = edge < 0 ? 0 : Math.Clamp(edge / 30 + .24 * Noise(x, y, 5), 0, 1);
                    r = 43 + (r - 43) * rock; g = 39 + (g - 39) * rock; b = 33 + (b - 33) * rock;
                    grey = 20 + (grey - 20) * rock;
                }
                paper[i * 3] = Byte(r + tone);
                paper[i * 3 + 1] = Byte(g + tone);
                paper[i * 3 + 2] = Byte(b + tone);
                film[i] = Byte(grey);
            }
        });
        Paper = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Rgb24, null, paper, Width * 3);
        Film = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Gray8, null, film, Width);
        Paper.Freeze();
        Film.Freeze();
    }

    private static byte Byte(double value) => (byte)Math.Clamp(value, 0, 255);

    private static double Noise(int x, int y, int scale)
    {
        static double Sample(int a, int b)
        {
            uint n = unchecked((uint)(a * 374761393 + b * 668265263));
            n = (n ^ (n >> 13)) * 1274126177u;
            return (n ^ (n >> 16)) / (double)uint.MaxValue * 2 - 1;
        }
        static double Smooth(double t) => t * t * (3 - 2 * t);
        int a = x / scale, b = y / scale;
        double u = Smooth(x % scale / (double)scale), v = Smooth(y % scale / (double)scale);
        return (Sample(a, b) * (1 - u) + Sample(a + 1, b) * u) * (1 - v)
             + (Sample(a, b + 1) * (1 - u) + Sample(a + 1, b + 1) * u) * v;
    }
}
