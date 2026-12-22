using System.Buffers;

namespace Vitrail.Glass;

/// <summary>
/// Renders a glass plate: blur, saturation, refraction on the bezel, dispersion, tint, highlights, shadow.
/// The geometry (displacement maps) is computed once; each move only resamples.
/// </summary>
public sealed unsafe class GlassRenderer
{
    int _w, _h, _m, _fw, _fh, _box;
    float[] _alpha = [], _dx = [], _dy = [], _light = [], _shade = [];
    float _disp, _sat, _tintA, _tr, _tg, _tb;
    bool _modulate;

    public WriteableBitmap? Bitmap { get; private set; }

    /// <summary>Average luminance (0..1) of the rendered glass, used to choose light or dark text.</summary>
    public double Luminance { get; private set; }

    /// <param name="w">Glass width, in pixels.</param>
    /// <param name="h">Glass height, in pixels.</param>
    /// <param name="margin">Margin for the shadow, in pixels.</param>
    /// <param name="s">Pixels per DIP.</param>
    /// <param name="st">Style to apply.</param>
    public void Configure(int w, int h, int margin, double s, GlassStyle st)
    {
        (_w, _h, _m) = (w, h, margin);
        (_fw, _fh) = (w + 2 * margin, h + 2 * margin);
        int n = _fw * _fh;
        if (_alpha.Length != n)
        {
            _alpha = new float[n]; _dx = new float[n]; _dy = new float[n]; _light = new float[n]; _shade = new float[n];
            Bitmap = new WriteableBitmap(_fw, _fh, 96, 96, PixelFormats.Pbgra32, null);
        }
        else if (Bitmap!.PixelWidth != _fw) Bitmap = new WriteableBitmap(_fw, _fh, 96, 96, PixelFormats.Pbgra32, null);

        _box = (int)Math.Round(st.Blur * s / 2);
        _disp = (float)st.Dispersion;
        _sat = (float)st.Saturation;
        _tintA = (float)st.TintOpacity;
        var t = st.TintColor;
        (_tr, _tg, _tb) = (t.R, t.G, t.B);
        _modulate = st.Resolved == Material.Tinted;

        double hx = w / 2.0, hy = h / 2.0, half = Math.Min(hx, hy);
        double r = Math.Clamp(st.Radius * s, 1, half);
        double bezel = Math.Clamp(st.Bezel * s, 1, half);
        double rn = Math.Min(half, Math.Max(r, bezel * 1.25)); // normal radius: avoids an edge along the diagonals
        double rim = 1.3 * s, sigma = 18 * s, off = 6 * s;
        double spec = st.Specular, shadow = st.Shadow * 0.75;
        var lut = RefractionLut(bezel, st.Refraction);

        Parallel.For(0, _fh, y =>
        {
            double py = y + 0.5 - margin - hy;
            for (int x = 0; x < _fw; x++)
            {
                int i = y * _fw + x;
                double px = x + 0.5 - margin - hx;
                double d = Squircle.Sdf(px, py, hx, hy, r, out double ex, out double ey);
                double a = Math.Clamp(0.5 - d, 0, 1);
                _alpha[i] = (float)a;
                _dx[i] = _dy[i] = _light[i] = 0;

                if (a < 1)
                {
                    double f = Math.Clamp(0.5 - Squircle.Sdf(px, py - off, hx, hy, r, out _, out _) / (2 * sigma), 0, 1);
                    _shade[i] = (float)(f * f * (3 - 2 * f) * shadow);
                }
                if (a <= 0) continue;

                double depth = Math.Max(0, -d);
                if (depth < bezel)
                {
                    Squircle.Sdf(px, py, hx, hy, rn, out double nx, out double ny);
                    double u = depth / bezel * (lut.Length - 1);
                    int k = Math.Min((int)u, lut.Length - 2);
                    double m = lut[k] + (lut[k + 1] - lut[k]) * (u - k);
                    _dx[i] = (float)(-nx * m);
                    _dy[i] = (float)(-ny * m);
                }
                // Light from the top left, with the opposite counter-highlight typical of Liquid Glass.
                double dot = ex * -0.55 + ey * -0.835;
                double edge = Math.Pow(Math.Abs(dot), 1.6) * (dot > 0 ? 1 : 0.7);
                double line = Math.Clamp(1 - Math.Abs(depth - rim * 0.5) / rim, 0, 1);
                double glow = Math.Exp(-depth / (7 * s));
                double sheen = Math.Max(0, 1 - (y - margin) / (h * 0.6)) * 0.05;
                _light[i] = (float)Math.Clamp(spec * (line * (0.16 + 0.75 * edge) + glow * 0.20 * edge + sheen), 0, 1);
            }
        });
    }

    /// <summary>Displacement (in pixels) by depth in the bezel, from Snell's law (n = 1.5).</summary>
    static double[] RefractionLut(double bezel, double strength)
    {
        var lut = new double[129];
        for (int i = 0; i < lut.Length; i++)
        {
            double x = Math.Clamp(i / 128.0, 0.004, 1), c = 1 - x;
            double height = Math.Pow(1 - Math.Pow(c, 4), 0.25);
            double slope = Math.Pow(c, 3) * Math.Pow(1 - Math.Pow(c, 4), -0.75);
            double inc = Math.Atan(slope), refr = Math.Asin(Math.Sin(inc) / 1.5);
            lut[i] = Math.Tan(inc - refr) * bezel * (height + 0.6) * strength;
        }
        lut[^1] = 0;
        return lut;
    }

    /// <summary>Redraws the glass whose top-left corner is at screen pixel (x, y).</summary>
    public void Render(Backdrop bd, int x, int y)
    {
        if (Bitmap is null) return;
        int pad = _box * 3 + 2, pw = _w + 2 * pad, ph = _h + 2 * pad, len = pw * ph;
        int[] a = ArrayPool<int>.Shared.Rent(len), b = ArrayPool<int>.Shared.Rent(len);
        try
        {
            int sx0 = x - pad - bd.X, sy0 = y - pad - bd.Y;
            for (int j = 0; j < ph; j++)
            {
                int row = Math.Clamp(sy0 + j, 0, bd.Height - 1) * bd.Width, o = j * pw;
                if (sx0 >= 0 && sx0 + pw <= bd.Width) Array.Copy(bd.Pixels, row + sx0, a, o, pw);
                else for (int i = 0; i < pw; i++) a[o + i] = bd.Pixels[row + Math.Clamp(sx0 + i, 0, bd.Width - 1)];
            }
            if (_box > 0)
                for (int p = 0; p < 3; p++)
                {
                    BoxTranspose(a, b, pw, ph, _box);
                    BoxTranspose(b, a, ph, pw, _box);
                }

            Bitmap.Lock();
            try
            {
                uint* dst = (uint*)Bitmap.BackBuffer;
                int stride = Bitmap.BackBufferStride / 4;
                double sum = 0; long count = 0;
                object gate = new();
                Parallel.For(0, _fh, () => (s: 0.0, c: 0L), (yy, _, acc) =>
                {
                    fixed (int* src = a) Row(yy, dst + yy * stride, src, pw, ph, pad, ref acc.s, ref acc.c);
                    return acc;
                }, acc => { lock (gate) { sum += acc.s; count += acc.c; } });
                Luminance = count == 0 ? 0 : sum / count / 255;
                Bitmap.AddDirtyRect(new Int32Rect(0, 0, _fw, _fh));
            }
            finally { Bitmap.Unlock(); }
        }
        finally { ArrayPool<int>.Shared.Return(a); ArrayPool<int>.Shared.Return(b); }
    }

    void Row(int yy, uint* dst, int* src, int pw, int ph, int pad, ref double sum, ref long count)
    {
        for (int xx = 0; xx < _fw; xx++)
        {
            int i = yy * _fw + xx;
            float al = _alpha[i], sh = al < 1 ? _shade[i] * (1 - al) : 0;
            if (al <= 0) { dst[xx] = (uint)(sh * 255 + 0.5f) << 24; continue; }

            float r, g, b, dx = _dx[i], dy = _dy[i];
            float cx = xx - _m + pad, cy = yy - _m + pad;
            if (dx == 0 && dy == 0)
            {
                int p = src[Math.Clamp((int)cy, 0, ph - 1) * pw + Math.Clamp((int)cx, 0, pw - 1)];
                r = (p >> 16) & 255; g = (p >> 8) & 255; b = p & 255;
            }
            else if (_disp > 0)
            {
                r = Sample(src, pw, ph, cx + dx * (1 - _disp), cy + dy * (1 - _disp), 16);
                g = Sample(src, pw, ph, cx + dx, cy + dy, 8);
                b = Sample(src, pw, ph, cx + dx * (1 + _disp), cy + dy * (1 + _disp), 0);
            }
            else
            {
                r = Sample(src, pw, ph, cx + dx, cy + dy, 16);
                g = Sample(src, pw, ph, cx + dx, cy + dy, 8);
                b = Sample(src, pw, ph, cx + dx, cy + dy, 0);
            }

            float l = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            r = l + (r - l) * _sat; g = l + (g - l) * _sat; b = l + (b - l) * _sat;

            float k = _modulate ? 0.72f + 0.5f * l / 255 : 1; // the tint keeps the background's detail
            r += (_tr * k - r) * _tintA; g += (_tg * k - g) * _tintA; b += (_tb * k - b) * _tintA;

            float w = _light[i];
            r += (255 - r) * w; g += (255 - g) * w; b += (255 - b) * w;
            r = Math.Clamp(r, 0, 255); g = Math.Clamp(g, 0, 255); b = Math.Clamp(b, 0, 255);

            if (al >= 1) { sum += 0.2126f * r + 0.7152f * g + 0.0722f * b; count++; }
            dst[xx] = (uint)((al + sh) * 255 + 0.5f) << 24 | (uint)(r * al + 0.5f) << 16 | (uint)(g * al + 0.5f) << 8 | (uint)(b * al + 0.5f);
        }
    }

    static float Sample(int* src, int w, int h, float x, float y, int shift)
    {
        x = Math.Clamp(x, 0, w - 1.001f); y = Math.Clamp(y, 0, h - 1.001f);
        int ix = (int)x, iy = (int)y;
        float fx = x - ix, fy = y - iy;
        int* p = src + iy * w + ix;
        float a = (p[0] >> shift) & 255, b = (p[1] >> shift) & 255, c = (p[w] >> shift) & 255, d = (p[w + 1] >> shift) & 255;
        float t = a + (b - a) * fx, u = c + (d - c) * fx;
        return t + (u - t) * fy;
    }

    /// <summary>Horizontal box blur that writes its result transposed: two calls = a 2D blur.</summary>
    static void BoxTranspose(int[] src, int[] dst, int w, int h, int rad)
    {
        int mul = 65536 / (2 * rad + 1);
        Parallel.For(0, h, y =>
        {
            int o = y * w, first = src[o], last = src[o + w - 1];
            int r = 0, g = 0, b = 0;
            for (int i = -rad; i <= rad; i++)
            {
                int p = i < 0 ? first : i >= w ? last : src[o + i];
                r += (p >> 16) & 255; g += (p >> 8) & 255; b += p & 255;
            }
            for (int x = 0; x < w; x++)
            {
                dst[x * h + y] = ((r * mul + 32768) >> 16) << 16 | ((g * mul + 32768) >> 16) << 8 | ((b * mul + 32768) >> 16);
                int pa = x + rad + 1 < w ? src[o + x + rad + 1] : last, pr = x - rad >= 0 ? src[o + x - rad] : first;
                r += ((pa >> 16) & 255) - ((pr >> 16) & 255);
                g += ((pa >> 8) & 255) - ((pr >> 8) & 255);
                b += (pa & 255) - (pr & 255);
            }
        });
    }
}
