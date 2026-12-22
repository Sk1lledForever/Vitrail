namespace Vitrail.Glass;

/// <summary>Image de fond en pixels physiques (BGRA), placée dans les coordonnées de l'écran virtuel.</summary>
public sealed class Backdrop(int[] pixels, int width, int height, int x, int y)
{
    public int[] Pixels => pixels;
    public int Width => width;
    public int Height => height;
    public int X => x;
    public int Y => y;

    /// <summary>Vrai si le fond est (presque) uni : la réfraction y serait invisible.</summary>
    public bool IsFlat { get; } = ComputeFlat(pixels);

    static bool ComputeFlat(int[] p)
    {
        int step = Math.Max(1, p.Length / 997);
        int min = 255, max = 0;
        for (int i = 0; i < p.Length; i += step)
        {
            int g = (p[i] >> 8) & 255;
            min = Math.Min(min, g); max = Math.Max(max, g);
        }
        return max - min < 12;
    }

    public BitmapSource Crop(int x0, int y0, int w, int h)
    {
        var o = new int[w * h];
        for (int j = 0; j < h; j++)
        {
            int sy = Math.Clamp(y0 - y + j, 0, height - 1) * width;
            for (int i = 0; i < w; i++) o[j * w + i] = pixels[sy + Math.Clamp(x0 - x + i, 0, width - 1)];
        }
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, o, w * 4);
        b.Freeze();
        return b;
    }

    public static Backdrop FromVisual(DrawingVisual v, int w, int h, int x, int y)
    {
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(v);
        var px = new int[w * h];
        rtb.CopyPixels(px, w * 4, 0);
        return new(px, w, h, x, y);
    }

    static Backdrop? _sample;

    /// <summary>Fond de démonstration, utilisé pour les aperçus quand le bureau est uni.</summary>
    public static Backdrop Sample => _sample ??= MakeSample(1920, 1080);

    static Backdrop MakeSample(int w, int h)
    {
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(20, 24, 82), Color.FromRgb(255, 138, 92), 62), null, new(0, 0, w, h));
            (double x, double y, double r, Color c)[] blobs =
            [
                (.16, .22, 460, Color.FromRgb(0, 190, 255)), (.52, .1, 420, Color.FromRgb(150, 60, 255)),
                (.85, .3, 500, Color.FromRgb(255, 70, 140)), (.3, .85, 520, Color.FromRgb(20, 214, 160)),
                (.72, .85, 480, Color.FromRgb(255, 196, 40)),
            ];
            foreach (var b in blobs)
                dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(235, b.c.R, b.c.G, b.c.B), Color.FromArgb(0, b.c.R, b.c.G, b.c.B)),
                    null, new(b.x * w, b.y * h), b.r, b.r);
            for (int i = 0; i < 9; i++)
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    double y = 80 + i * 125;
                    c.BeginFigure(new(-50, y), false, false);
                    c.BezierTo(new(w * .3, y - 260), new(w * .6, y + 300), new(w + 50, y - 70), true, false);
                }
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(105, 255, 255, 255)), 5 + i % 3 * 5), g);
            }
        }
        return FromVisual(v, w, h, 0, 0);
    }
}
