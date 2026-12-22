using System.Globalization;

namespace Vitrail.Widgets;

public sealed class ClockFace : Drawn
{
    DateTime _time;
    public DateTime Time { get => _time; set { _time = value; InvalidateVisual(); } }
    public bool Numbers { get; init; } = true;
    public bool Seconds { get; init; } = true;

    protected override void OnRender(DrawingContext dc)
    {
        double r = Math.Min(ActualWidth, ActualHeight) / 2;
        if (r < 4) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        Point P(double turn, double len) => new(c.X + Math.Sin(turn * 2 * Math.PI) * len, c.Y - Math.Cos(turn * 2 * Math.PI) * len);

        bool small = r < 40;
        if (small) dc.DrawEllipse(Fg3, null, c, r, r);
        for (int i = 0; i < 60; i++)
        {
            bool major = i % 5 == 0;
            if (small && !major) continue;
            dc.DrawLine(Pen(major ? Fg : Fg3, r * (major ? 0.022 : 0.014)), P(i / 60.0, r * 0.985), P(i / 60.0, r * (major ? 0.9 : 0.935)));
        }
        if (Numbers && !small)
            for (int h = 1; h <= 12; h++)
            {
                var t = Fmt(h.ToString(), r * 0.215, Fg, FontWeights.SemiBold);
                var p = P(h / 12.0, r * 0.735);
                dc.DrawText(t, new(p.X - t.Width / 2, p.Y - t.Height / 2));
            }

        double s = _time.Second, m = _time.Minute + s / 60, hh = _time.Hour % 12 + m / 60;
        void Hand(double turn, double len, double w)
        {
            dc.DrawLine(Pen(Fg, w * 0.5), c, P(turn, len));
            dc.DrawLine(Pen(Fg, w), P(turn, r * 0.16), P(turn, len));
        }
        Hand(hh / 12, r * 0.5, r * 0.082);
        Hand(m / 60, r * 0.82, r * 0.082);
        dc.DrawEllipse(Fg, null, c, r * 0.06, r * 0.06);
        if (!Seconds) return;
        dc.DrawLine(Pen(Accent, r * 0.026), P(s / 60 + 0.5, r * 0.17), P(s / 60, r * 0.9));
        dc.DrawEllipse(Accent, null, c, r * 0.042, r * 0.042);
    }
}

public sealed class ClockWidget : Widget
{
    ClockFace _face = null!;
    protected override void Build() => Children.Add(_face = new ClockFace
    {
        Numbers = Model.Get("numbers", "1") == "1", Seconds = Model.Get("seconds", "1") == "1", Margin = new(-6),
    });
    protected override void Tick() => _face.Time = Preview ? DateTime.Today.AddHours(10).AddMinutes(9).AddSeconds(36) : DateTime.Now;
}

public sealed class DigitalWidget : Widget
{
    TextBlock _time = null!, _day = null!, _date = null!;

    protected override void Build()
    {
        bool m = Format == WidgetSize.M;
        _day = Ui.Text("", m ? 17 : 14, "AccentText", FontWeights.SemiBold);
        _date = Ui.Text("", m ? 17 : 14, "Fg2", FontWeights.Medium);
        _time = Ui.Text("", m ? 84 : 46, "Fg", FontWeights.SemiBold);
        _time.LineHeight = m ? 88 : 50;
        _time.LineStacking();
        Children.Add(m ? Ui.Stack(Orientation.Horizontal, _day, _date.Margin(6)) : Ui.Stack(Orientation.Vertical, _day, _date));
        Children.Add(_time.V(VerticalAlignment.Bottom).Margin(-2, 0, 0, -4));
    }

    protected override void Tick()
    {
        var n = Preview ? DateTime.Today.AddHours(10).AddMinutes(9) : DateTime.Now;
        _time.Text = n.ToString(Model.Get("h12") == "1" ? "h:mm" : "HH:mm", CultureInfo.InvariantCulture);
        _day.Text = Fr.Cap(n.ToString("dddd"));
        _date.Text = n.ToString("d MMMM");
    }
}

public sealed class WorldClockWidget : Widget
{
    public static readonly Dictionary<string, string> Zones = new()
    {
        ["Paris"] = "Europe/Paris", ["Londres"] = "Europe/London", ["Bruxelles"] = "Europe/Brussels", ["Genève"] = "Europe/Zurich",
        ["Madrid"] = "Europe/Madrid", ["Berlin"] = "Europe/Berlin", ["Athènes"] = "Europe/Athens", ["Istanbul"] = "Europe/Istanbul",
        ["Moscou"] = "Europe/Moscow", ["Casablanca"] = "Africa/Casablanca", ["Alger"] = "Africa/Algiers", ["Tunis"] = "Africa/Tunis",
        ["Dakar"] = "Africa/Dakar", ["Abidjan"] = "Africa/Abidjan", ["Le Caire"] = "Africa/Cairo", ["Johannesburg"] = "Africa/Johannesburg",
        ["Dubaï"] = "Asia/Dubai", ["Téhéran"] = "Asia/Tehran", ["Mumbai"] = "Asia/Kolkata", ["Bangkok"] = "Asia/Bangkok",
        ["Pékin"] = "Asia/Shanghai", ["Singapour"] = "Asia/Singapore", ["Séoul"] = "Asia/Seoul", ["Tokyo"] = "Asia/Tokyo",
        ["Sydney"] = "Australia/Sydney", ["Auckland"] = "Pacific/Auckland", ["Montréal"] = "America/Toronto", ["New York"] = "America/New_York",
        ["Chicago"] = "America/Chicago", ["Los Angeles"] = "America/Los_Angeles", ["Mexico"] = "America/Mexico_City", ["São Paulo"] = "America/Sao_Paulo",
    };

    readonly List<(ClockFace face, TextBlock time, TextBlock diff, TimeZoneInfo zone)> _items = [];

    protected override void Build()
    {
        Ui.Define(this, "*", "* * * *");
        string[] def = ["Paris", "New York", "Tokyo", "Sydney"];
        for (int i = 0; i < 4; i++)
        {
            string city = Model.Get($"c{i + 1}", def[i]);
            TimeZoneInfo z;
            try { z = TimeZoneInfo.FindSystemTimeZoneById(Zones.GetValueOrDefault(city, "UTC")); }
            catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { z = TimeZoneInfo.Utc; }
            var face = new ClockFace { Width = 62, Height = 62, Numbers = false };
            var time = Ui.Text("", 14, "Fg", FontWeights.SemiBold, HorizontalAlignment.Center);
            var diff = Ui.Text("", 11, "Fg2", null, HorizontalAlignment.Center);
            Children.Add(Ui.Stack(Orientation.Vertical, face, Ui.Text(city, 12, "Fg", FontWeights.Medium, HorizontalAlignment.Center).Margin(0, 9), time, diff)
                .V(VerticalAlignment.Center).At(0, i));
            _items.Add((face, time, diff, z));
        }
    }

    protected override void Tick()
    {
        var now = DateTimeOffset.Now;
        foreach (var (face, time, diff, zone) in _items)
        {
            var t = TimeZoneInfo.ConvertTime(now, zone);
            face.Time = t.DateTime;
            time.Text = t.ToString("HH:mm", CultureInfo.InvariantCulture);
            var d = t.Offset - now.Offset;
            int days = (t.Date - now.Date).Days;
            string h = d == TimeSpan.Zero ? "Ici" : (d > TimeSpan.Zero ? "+" : "−") + Math.Abs(d.TotalHours).ToString("0.##") + " h";
            diff.Text = days switch { > 0 => $"Demain {h}", < 0 => $"Hier {h}", _ => h };
        }
    }
}

public static class Fr
{
    public static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
    public static void LineStacking(this TextBlock t) => t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
}

public sealed class CalendarWidget : Widget
{
    DateTime _shown;
    protected override TimeSpan Interval => TimeSpan.FromSeconds(20);
    protected override void Build() { }

    protected override void Tick()
    {
        if (_shown == DateTime.Today) return;
        _shown = DateTime.Today;
        Children.Clear();
        if (Format == WidgetSize.S) { Children.Add(Month()); return; }
        var big = Ui.Text(_shown.Day.ToString(), 62, "Fg", FontWeights.SemiBold);
        big.LineHeight = 64; big.LineStacking();
        Children.Add(Ui.Grid("*", "* 142",
            Ui.Stack(Orientation.Vertical, Ui.Text(Fr.Cap(_shown.ToString("dddd")), 16, "AccentText", FontWeights.SemiBold), big.Margin(-2, 2)),
            Ui.Text($"Semaine {ISOWeek.GetWeekOfYear(_shown)}", 13, "Fg2", FontWeights.Medium).V(VerticalAlignment.Bottom),
            Month().At(0, 1)));
    }

    Grid Month()
    {
        var g = Ui.Grid("auto * * * * * * *", "* * * * * * *");
        g.Margin = new(-3, -2, -3, -4);
        g.Children.Add(Ui.Text(_shown.ToString("MMMM").ToUpper(), 11.5, "AccentText", FontWeights.Bold).Margin(5, 0, 0, 2).At(0, 0, 7));
        for (int i = 0; i < 7; i++)
            g.Children.Add(Ui.Text("LMMJVSD"[i].ToString(), 10, i > 4 ? "Fg2" : "Fg", FontWeights.SemiBold, HorizontalAlignment.Center).V(VerticalAlignment.Center).At(1, i));
        var first = new DateTime(_shown.Year, _shown.Month, 1);
        int lead = ((int)first.DayOfWeek + 6) % 7;
        for (int d = 1; d <= DateTime.DaysInMonth(_shown.Year, _shown.Month); d++)
        {
            int k = lead + d - 1, row = k / 7 + 2, col = k % 7;
            bool today = d == _shown.Day;
            var t = Ui.Text(d.ToString(), 10.5, col > 4 ? "Fg2" : "Fg", today ? FontWeights.Bold : FontWeights.Medium, HorizontalAlignment.Center).V(VerticalAlignment.Center);
            if (today)
            {
                var dot = new System.Windows.Shapes.Ellipse { Width = 18, Height = 18, Margin = new(-2) };
                dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Accent");
                g.Children.Add(dot.At(row, col));
                t.SetResourceReference(TextBlock.ForegroundProperty, "OnAccent");
            }
            g.Children.Add(t.At(row, col));
        }
        return g;
    }
}

public sealed class CountdownWidget : Widget
{
    TextBlock _n = null!, _unit = null!, _date = null!;
    protected override TimeSpan Interval => TimeSpan.FromSeconds(20);

    protected override void Build()
    {
        _n = Ui.Text("", 56, "Fg", FontWeights.SemiBold);
        _n.LineHeight = 58; _n.LineStacking();
        _unit = Ui.Text("", 14, "Fg", FontWeights.Medium);
        _date = Ui.Text("", 12, "Fg2");
        Children.Add(Ui.Text(Model.Get("title", "Nouvel An"), 15, "AccentText", FontWeights.SemiBold));
        Children.Add(Ui.Stack(Orientation.Vertical, _n.Margin(-2), _unit, _date).V(VerticalAlignment.Bottom));
    }

    protected override void Tick()
    {
        var target = DateTime.TryParse(Model.Get("date"), CultureInfo.InvariantCulture, out var d) ? d.Date : new DateTime(DateTime.Today.Year + 1, 1, 1);
        int days = (target - DateTime.Today).Days;
        _n.Text = days == 0 ? "J" : Math.Abs(days).ToString();
        _unit.Text = days switch { 0 => "C'est aujourd'hui !", 1 => "jour restant", > 1 => "jours restants", -1 => "jour écoulé", _ => "jours écoulés" };
        _date.Text = target.ToString("d MMMM yyyy");
    }
}
