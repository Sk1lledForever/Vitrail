namespace Vitrail.Glass;

/// <summary>Rectangle à coins « continus » (norme p), comme sur macOS.</summary>
public static class Squircle
{
    const double N = 2.5;

    /// <summary>Distance signée approchée (négative à l'intérieur) et normale sortante. p est relatif au centre.</summary>
    public static double Sdf(double px, double py, double hx, double hy, double r, out double nx, out double ny)
    {
        double qx = Math.Abs(px) - (hx - r), qy = Math.Abs(py) - (hy - r);
        double d;
        if (qx > 0 && qy > 0)
        {
            double len = Math.Pow(Math.Pow(qx, N) + Math.Pow(qy, N), 1 / N);
            double gx = Math.Pow(qx / len, N - 1), gy = Math.Pow(qy / len, N - 1);
            double g = Math.Sqrt(gx * gx + gy * gy);
            d = (len - r) / g; nx = gx / g; ny = gy / g;
        }
        else if (qx > qy) { d = qx - r; nx = 1; ny = 0; }
        else { d = qy - r; nx = 0; ny = 1; }
        if (px < 0) nx = -nx;
        if (py < 0) ny = -ny;
        return d;
    }

    public static Geometry Geometry(double w, double h, double r)
    {
        r = Math.Min(r, Math.Min(w, h) / 2);
        const int steps = 14;
        var pts = new List<Point>();
        (double cx, double cy, int sx, int sy, bool rev)[] corners =
            [(w - r, r, 1, -1, true), (w - r, h - r, 1, 1, false), (r, h - r, -1, 1, true), (r, r, -1, -1, false)];
        foreach (var (cx, cy, sx, sy, rev) in corners)
            for (int i = 0; i <= steps; i++)
            {
                double a = (rev ? steps - i : i) * Math.PI / 2 / steps;
                pts.Add(new(cx + sx * r * Math.Pow(Math.Max(0, Math.Cos(a)), 2 / N),
                            cy + sy * r * Math.Pow(Math.Max(0, Math.Sin(a)), 2 / N)));
            }
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(pts[0], true, true);
            c.PolyLineTo(pts.Skip(1).ToList(), true, true);
        }
        g.Freeze();
        return g;
    }
}
