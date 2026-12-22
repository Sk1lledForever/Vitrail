using System.Globalization;
using System.Text.Json;

namespace Vitrail.Widgets;

public enum Sky { Clear, Partly, Cloudy, Fog, Rain, Snow, Storm }

public sealed record HourInfo(DateTime Time, double Temp, Sky Sky, bool Day);
public sealed record DayInfo(DateTime Date, double Min, double Max, Sky Sky);
public sealed record WeatherData(string City, double Temp, double Feels, double Wind, double Humidity, Sky Sky, bool Day, HourInfo[] Hours, DayInfo[] Days);

public static class WeatherService
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
    static readonly Dictionary<string, (DateTime at, Task<WeatherData?> data)> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Renvoie null si la ville est introuvable ; lève une exception réseau sinon. Appelé depuis le fil d'interface.</summary>
    public static Task<WeatherData?> Get(string city)
    {
        if (Cache.TryGetValue(city, out var c))
        {
            var ttl = c.data.IsFaulted || c.data.IsCanceled ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(15);
            if (DateTime.UtcNow - c.at < ttl) return c.data;
        }
        var t = Fetch(city);
        Cache[city] = (DateTime.UtcNow, t);
        return t;
    }

    static async Task<WeatherData?> Fetch(string city)
    {
        using var geo = JsonDocument.Parse(await Http.GetStringAsync(
            $"https://geocoding-api.open-meteo.com/v1/search?count=1&language=fr&name={Uri.EscapeDataString(city)}"));
        if (!geo.RootElement.TryGetProperty("results", out var res) || res.GetArrayLength() == 0) return null;
        string name = res[0].GetProperty("name").GetString() ?? city;
        string lat = res[0].GetProperty("latitude").GetRawText(), lon = res[0].GetProperty("longitude").GetRawText();

        using var doc = JsonDocument.Parse(await Http.GetStringAsync(
            $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&timezone=auto&forecast_days=6" +
            "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day" +
            "&hourly=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min,weather_code"));
        var r = doc.RootElement;
        var cur = r.GetProperty("current");
        double D(JsonElement e, string k) => e.GetProperty(k).ValueKind == JsonValueKind.Number ? e.GetProperty(k).GetDouble() : 0;
        double[] Arr(JsonElement e, string k) => [.. e.GetProperty(k).EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Number ? x.GetDouble() : 0)];
        DateTime[] Times(JsonElement e) => [.. e.GetProperty("time").EnumerateArray().Select(x => DateTime.Parse(x.GetString()!, CultureInfo.InvariantCulture))];

        var h = r.GetProperty("hourly"); var d = r.GetProperty("daily");
        var (ht, hc, hd, hh) = (Arr(h, "temperature_2m"), Arr(h, "weather_code"), Arr(h, "is_day"), Times(h));
        var (dx, dn, dc, dd) = (Arr(d, "temperature_2m_max"), Arr(d, "temperature_2m_min"), Arr(d, "weather_code"), Times(d));
        var now = DateTime.Parse(cur.GetProperty("time").GetString()!, CultureInfo.InvariantCulture);
        return new(name, D(cur, "temperature_2m"), D(cur, "apparent_temperature"), D(cur, "wind_speed_10m"), D(cur, "relative_humidity_2m"),
            Code(D(cur, "weather_code")), D(cur, "is_day") == 1,
            [.. hh.Select((t, i) => new HourInfo(t, ht[i], Code(hc[i]), hd[i] == 1)).Where(x => x.Time > now).Take(6)],
            [.. dd.Select((t, i) => new DayInfo(t, dn[i], dx[i], Code(dc[i])))]);
    }

    static Sky Code(double c) => (int)c switch
    {
        0 or 1 => Sky.Clear, 2 => Sky.Partly, 3 => Sky.Cloudy, 45 or 48 => Sky.Fog,
        (>= 71 and <= 77) or 85 or 86 => Sky.Snow, >= 95 => Sky.Storm, >= 51 => Sky.Rain, _ => Sky.Cloudy
    };

    public static WeatherData Demo()
    {
        var t = DateTime.Today.AddHours(DateTime.Now.Hour);
        Sky[] s = [Sky.Partly, Sky.Clear, Sky.Clear, Sky.Cloudy, Sky.Rain, Sky.Rain];
        return new("Paris", 21, 20, 14, 52, Sky.Partly, true,
            [.. s.Select((k, i) => new HourInfo(t.AddHours(i + 1), 21 + 2 * Math.Sin(i), k, true))],
            [.. s.Select((k, i) => new DayInfo(DateTime.Today.AddDays(i), 11 + i % 3, 23 + i * 5 % 7, k))]);
    }

    public static string Label(Sky s, bool day) => s switch
    {
        Sky.Clear => day ? "Ensoleillé" : "Ciel dégagé", Sky.Partly => "Éclaircies", Sky.Cloudy => "Nuageux", Sky.Fog => "Brouillard",
        Sky.Rain => "Pluie", Sky.Snow => "Neige", _ => "Orage"
    };
}

public sealed class WeatherIcon : Drawn
{
    static readonly Brush Sun = new SolidColorBrush(Color.FromRgb(255, 200, 30)), RainBrush = new SolidColorBrush(Color.FromRgb(70, 165, 255));
    public Sky Sky { get; init; }
    public bool Day { get; init; } = true;

    protected override void OnRender(DrawingContext dc)
    {
        double k = Math.Min(ActualWidth, ActualHeight) / 24;
        if (k <= 0) return;
        dc.PushTransform(new MatrixTransform(k, 0, 0, k, (ActualWidth - 24 * k) / 2, (ActualHeight - 24 * k) / 2));
        if (Sky == Sky.Clear) Star(dc, new(12, 12), Day ? 5 : 8);
        else
        {
            if (Sky == Sky.Partly) Star(dc, new(15.5, 8.5), Day ? 4 : 5.5);
            bool low = Sky is Sky.Rain or Sky.Snow or Sky.Storm or Sky.Fog;
            dc.PushTransform(new TranslateTransform(0, low ? -3 : Sky == Sky.Partly ? 2.5 : 0.5));
            var g = new GeometryGroup { FillRule = FillRule.Nonzero };
            g.Children.Add(new EllipseGeometry(new(7.5, 13.5), 4.5, 4.5));
            g.Children.Add(new EllipseGeometry(new(12.5, 10.5), 5.5, 5.5));
            g.Children.Add(new EllipseGeometry(new(17.3, 13.8), 4.2, 4.2));
            g.Children.Add(new RectangleGeometry(new(7.5, 12, 9.8, 6)));
            dc.DrawGeometry(Cloud, null, g);
            dc.Pop();
            if (Sky == Sky.Rain) foreach (double x in new[] { 7.5, 12, 16.5 }) dc.DrawLine(Pen(RainBrush, 1.7), new(x + .8, 17.5), new(x - .8, 21.5));
            if (Sky == Sky.Snow) foreach (double x in new[] { 7.5, 12, 16.5 }) dc.DrawEllipse(RainBrush, null, new(x, x == 12 ? 21 : 18.5), 1.2, 1.2);
            if (Sky == Sky.Fog) foreach (double y in new[] { 18, 21.2 }) dc.DrawLine(Pen(Cloud, 1.7), new(5, y), new(19, y));
            if (Sky == Sky.Storm) dc.DrawGeometry(Sun, null, System.Windows.Media.Geometry.Parse("M13.5,13 L9,19 L12,19 L10.5,23.5 L15.8,17 L12.6,17 Z"));
        }
        dc.Pop();
    }

    void Star(DrawingContext dc, Point c, double r)
    {
        if (!Day)
        {
            dc.DrawGeometry(Sun, null, new CombinedGeometry(GeometryCombineMode.Exclude,
                new EllipseGeometry(c, r, r), new EllipseGeometry(new(c.X + r * .55, c.Y - r * .4), r * .85, r * .85)));
            return;
        }
        dc.DrawEllipse(Sun, null, c, r, r);
        for (int i = 0; i < 8; i++)
        {
            var v = new Vector(Math.Cos(i * Math.PI / 4), Math.Sin(i * Math.PI / 4));
            dc.DrawLine(Pen(Sun, r * .32), c + v * r * 1.5, c + v * r * 1.95);
        }
    }
}

public sealed class WeatherWidget : Widget
{
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);
    WeatherData? _shown;
    bool _f;

    protected override void Build()
    {
        _f = Model.Get("unit", "°C") == "°F";
        Children.Add(Ui.Text("Chargement…", 13, "Fg2"));
    }

    protected override async void Tick()
    {
        if (Preview) { Show(WeatherService.Demo()); return; }
        try
        {
            string city = Model.Get("city", "Paris").Trim();
            var d = city.Length == 0 ? null : await WeatherService.Get(city);
            if (d is null) Message("Ville introuvable", "Clic droit › Modifier");
            else if (!ReferenceEquals(d, _shown)) Show(d);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or FormatException or InvalidOperationException or IndexOutOfRangeException)
        {
            if (_shown is null) Message("Météo indisponible", "Nouvel essai dans une minute");
        }
    }

    void Message(string a, string b)
    {
        _shown = null;
        Children.Clear();
        var hint = Ui.Text(b, 12, "Fg2");
        hint.TextWrapping = TextWrapping.Wrap;
        Children.Add(Ui.Stack(Orientation.Vertical, Ui.Text(a, 14, "Fg", FontWeights.SemiBold), hint.Margin(0, 4)));
    }

    string T(double c) => Math.Round(_f ? c * 9 / 5 + 32 : c) + "°";

    void Show(WeatherData d)
    {
        _shown = d;
        Children.Clear();
        string range = d.Days.Length > 0 ? $"↑ {T(d.Days[0].Max)}  ↓ {T(d.Days[0].Min)}" : "";
        var temp = Ui.Text(T(d.Temp), 46, "Fg", FontWeights.Light);
        temp.LineHeight = 50; temp.LineStacking();
        var city = Ui.Text(d.City, 15, "Fg", FontWeights.SemiBold);
        WeatherIcon Icon(Sky s, bool day, double size) => new() { Sky = s, Day = day, Width = size, Height = size };

        if (Format == WidgetSize.S)
        {
            Children.Add(Ui.Stack(Orientation.Vertical, city, temp.Margin(-2)));
            Children.Add(Ui.Stack(Orientation.Vertical, Icon(d.Sky, d.Day, 24).H(HorizontalAlignment.Left).Margin(-2, 0, 0, 2),
                Ui.Text(WeatherService.Label(d.Sky, d.Day), 12.5, "Fg", FontWeights.Medium), Ui.Text(range, 12, "Fg2")).V(VerticalAlignment.Bottom));
            return;
        }

        var right = Ui.Stack(Orientation.Vertical, Icon(d.Sky, d.Day, 26).H(HorizontalAlignment.Right),
            Ui.Text(WeatherService.Label(d.Sky, d.Day), 12.5, "Fg", FontWeights.Medium, HorizontalAlignment.Right).Margin(0, 2),
            Ui.Text(range, 12, "Fg2", null, HorizontalAlignment.Right));
        var head = Ui.Grid("auto", "* auto", Ui.Stack(Orientation.Vertical, city, temp.Margin(-2)), right.At(0, 1));
        var hours = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        foreach (var h in d.Hours)
            hours.Children.Add(Ui.Stack(Orientation.Vertical, Ui.Text(h.Time.ToString("HH") + " h", 11, "Fg2", FontWeights.Medium, HorizontalAlignment.Center),
                Icon(h.Sky, h.Day, 20).Margin(0, 3, 0, 3), Ui.Text(T(h.Temp), 12.5, "Fg", FontWeights.SemiBold, HorizontalAlignment.Center)));
        if (Format == WidgetSize.M)
        {
            Children.Add(Ui.Grid("auto *", "*", head, hours.V(VerticalAlignment.Bottom).At(1)));
            return;
        }

        var days = Ui.Grid(string.Join(' ', Enumerable.Repeat("*", 5)), "56 30 40 * 36");
        var next = d.Days.Skip(1).Take(5).ToArray();
        double lo = next.Length > 0 ? next.Min(x => x.Min) : 0, hi = next.Length > 0 ? next.Max(x => x.Max) : 1, span = Math.Max(1, hi - lo);
        for (int i = 0; i < next.Length; i++)
        {
            var x = next[i];
            days.Children.Add(Ui.Text(Fr.Cap(x.Date.ToString("ddd").TrimEnd('.')), 13.5, "Fg", FontWeights.SemiBold).V(VerticalAlignment.Center).At(i));
            days.Children.Add(Icon(x.Sky, true, 20).At(i, 1));
            days.Children.Add(Ui.Text(T(x.Min), 13, "Fg2", FontWeights.Medium, HorizontalAlignment.Right).V(VerticalAlignment.Center).Margin(0, 0, 8).At(i, 2));
            var track = new Border { Height = 4, CornerRadius = new(2) };
            track.SetResourceReference(Border.BackgroundProperty, "Fg3");
            var bar = new Border { Height = 4, CornerRadius = new(2) };
            bar.SetResourceReference(Border.BackgroundProperty, "Accent");
            var inner = new Grid();
            inner.ColumnDefinitions.Add(new() { Width = new(x.Min - lo, GridUnitType.Star) });
            inner.ColumnDefinitions.Add(new() { Width = new(Math.Max(.1, x.Max - x.Min), GridUnitType.Star) });
            inner.ColumnDefinitions.Add(new() { Width = new(hi - x.Max, GridUnitType.Star) });
            inner.Children.Add(bar.At(0, 1));
            days.Children.Add(track.At(i, 3));
            days.Children.Add(inner.At(i, 3));
            days.Children.Add(Ui.Text(T(x.Max), 13, "Fg", FontWeights.SemiBold, HorizontalAlignment.Right).V(VerticalAlignment.Center).At(i, 4));
        }
        var line = new Border { Height = 1, Margin = new(0, 12, 0, 6) };
        line.SetResourceReference(Border.BackgroundProperty, "Fg3");
        Children.Add(Ui.Grid("auto auto auto *", "*", head, hours.Margin(0, 10).At(1), line.At(2), days.At(3)));
    }
}
