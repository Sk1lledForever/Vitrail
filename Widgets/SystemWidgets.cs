using System.Runtime.InteropServices;

namespace Vitrail.Widgets;

/// <summary>Mesures partagées : un seul relevé par seconde, quel que soit le nombre de widgets.</summary>
public static class SystemStats
{
    static long _idle, _total, _at;
    static double _cpu, _mem;
    public static ulong MemTotal { get; private set; }
    public static ulong MemUsed { get; private set; }

    public static (double Cpu, double Mem) Read()
    {
        if (Environment.TickCount64 - _at < 900) return (_cpu, _mem);
        _at = Environment.TickCount64;
        if (Native.GetSystemTimes(out long idle, out long kernel, out long user))
        {
            long total = kernel + user; // « kernel » inclut déjà le temps inactif
            if (_total != 0 && total > _total) _cpu = Math.Clamp(1 - (double)(idle - _idle) / (total - _total), 0, 1);
            (_idle, _total) = (idle, total);
        }
        var m = new Native.MEMORYSTATUSEX { Length = (uint)Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
        if (Native.GlobalMemoryStatusEx(ref m) && m.TotalPhys > 0)
        {
            MemTotal = m.TotalPhys; MemUsed = m.TotalPhys - m.AvailPhys;
            _mem = (double)MemUsed / MemTotal;
        }
        return (_cpu, _mem);
    }

    public static (double Used, long Free) Disk()
    {
        try
        {
            var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            return (1 - (double)d.TotalFreeSpace / d.TotalSize, d.TotalFreeSpace);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (0, 0); }
    }
}

public sealed class SystemWidget : Widget
{
    static readonly Brush Green = new SolidColorBrush(Color.FromRgb(48, 209, 88)), Blue = new SolidColorBrush(Color.FromRgb(64, 156, 255));
    readonly List<(Ring ring, TextBlock val)> _g = [];
    Sparkline? _spark;
    TextBlock? _memText, _diskText;

    protected override void Build()
    {
        Grid Gauge(string label, Brush? color, double size, double font)
        {
            var ring = new Ring { Width = size, Height = size, Thickness = size * 0.105, Color = color };
            var val = Ui.Text("", font, "Fg", FontWeights.SemiBold, HorizontalAlignment.Center).V(VerticalAlignment.Center);
            _g.Add((ring, val));
            var g = Ui.Grid("auto auto", "*", ring, val, Ui.Text(label, 12, "Fg2", FontWeights.Medium, HorizontalAlignment.Center).Margin(0, 6).At(1));
            g.VerticalAlignment = VerticalAlignment.Center;
            return g;
        }

        if (Format == WidgetSize.S)
        {
            Grid Bar(string label, Brush? c)
            {
                var ring = new Ring { Width = 34, Height = 34, Thickness = 5, Color = c };
                var val = Ui.Text("", 18, "Fg", FontWeights.SemiBold);
                _g.Add((ring, val));
                var t = Ui.Stack(Orientation.Vertical, Ui.Text(label, 11, "Fg2", FontWeights.Medium), val.Margin(0, -3));
                return Ui.Grid("*", "auto *", ring, t.V(VerticalAlignment.Center).Margin(10).At(0, 1));
            }
            Children.Add(Ui.Grid("* * *", "*", Bar("Processeur", null), Bar("Mémoire", Green).At(1), Bar("Disque", Blue).At(2)));
            return;
        }
        var rings = Ui.Grid("*", "* * *", Gauge("Processeur", null, 80, 20), Gauge("Mémoire", Green, 80, 20).At(0, 1), Gauge("Disque", Blue, 80, 20).At(0, 2));
        if (Format == WidgetSize.M) { Children.Add(rings); return; }
        _spark = new Sparkline();
        _memText = Ui.Text("", 12.5, "Fg2", FontWeights.Medium);
        _diskText = Ui.Text("", 12.5, "Fg2", FontWeights.Medium, HorizontalAlignment.Right);
        Children.Add(Ui.Grid("auto auto * auto", "*", rings, Ui.Text("Activité du processeur", 13, "Fg", FontWeights.SemiBold).Margin(0, 18, 0, 8).At(1),
            _spark.At(2), Ui.Grid("auto", "* *", _memText, _diskText.At(0, 1)).Margin(0, 12).At(3)));
        if (Preview) for (int i = 0; i < 60; i++) _spark.Add(.35 + .2 * Math.Sin(i / 4.0) + .12 * Math.Sin(i / 1.7));
    }

    protected override void Tick()
    {
        var (cpu, mem) = Preview ? (0.37, 0.58) : SystemStats.Read();
        var (disk, free) = Preview ? (0.64, 182L << 30) : SystemStats.Disk();
        double[] v = [cpu, mem, disk];
        for (int i = 0; i < 3; i++) { _g[i].ring.Value = v[i]; _g[i].val.Text = $"{v[i] * 100:0} %"; }
        if (!Preview) _spark?.Add(cpu);
        const double gb = 1 << 30;
        if (_memText is not null) _memText.Text = Preview ? "9,3 / 16 Go" : $"{SystemStats.MemUsed / gb:0.0} / {SystemStats.MemTotal / gb:0} Go";
        if (_diskText is not null) _diskText.Text = $"{free / gb:0} Go libres";
    }
}

public sealed class BatteryWidget : Widget
{
    static readonly Brush Green = new SolidColorBrush(Color.FromRgb(48, 209, 88)), Red = new SolidColorBrush(Color.FromRgb(255, 69, 58));
    Ring _ring = null!; TextBlock _pct = null!, _state = null!, _icon = null!;
    protected override TimeSpan Interval => TimeSpan.FromSeconds(10);

    protected override void Build()
    {
        _ring = new Ring { Width = 74, Height = 74, Thickness = 8, HorizontalAlignment = HorizontalAlignment.Left };
        _icon = Ui.Icon("\uE945", 24);
        _pct = Ui.Text("", 26, "Fg", FontWeights.SemiBold);
        _state = Ui.Text("", 12, "Fg2", FontWeights.Medium);
        Children.Add(Ui.Grid("auto", "74", _ring, _icon).V(VerticalAlignment.Top));
        Children.Add(Ui.Stack(Orientation.Vertical, _pct, _state.Margin(0, -2)).V(VerticalAlignment.Bottom));
    }

    protected override void Tick()
    {
        Native.GetSystemPowerStatus(out var p);
        if (Preview) p = new() { AC = 1, Percent = 82, Flag = 8 };
        bool none = p.Percent > 100 || (p.Flag & 128) != 0, ac = p.AC == 1;
        double v = none ? 1 : p.Percent / 100.0;
        _ring.Color = !ac && v <= 0.2 ? Red : Green;
        _ring.Value = v;
        _icon.Text = none || ac ? "\uE945" : "\uE83F";
        _pct.Text = none ? "Secteur" : $"{p.Percent} %";
        _state.Text = none ? "Aucune batterie" : (p.Flag & 8) != 0 ? "En charge" : ac ? "Branché" : p.Life > 0 ? $"{p.Life / 3600} h {p.Life / 60 % 60:00} restantes" : "Sur batterie";
    }
}
