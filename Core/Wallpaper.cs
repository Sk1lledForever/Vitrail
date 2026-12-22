using System.Runtime.InteropServices;

namespace Vitrail.Core;

/// <summary>Reconstitue le fond d'écran de chaque moniteur, en pixels physiques, et signale ses changements.</summary>
public static class Wallpaper
{
    enum Pos { Center, Tile, Stretch, Fit, Fill, Span }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor, [MarshalAs(UnmanagedType.LPWStr)] string file);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out RectI rect);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(Pos p);
        Pos GetPosition();
    }

    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class DesktopWallpaper { }

    record struct Screen(RectI Rect, string File, DateTime Stamp);
    record State(Pos Position, uint Color, Screen[] Screens)
    {
        public string Signature => $"{Position}|{Color}|" + string.Join(";", Screens.Select(s =>
            $"{s.Rect.Left},{s.Rect.Top},{s.Rect.Width},{s.Rect.Height},{s.File},{s.Stamp.Ticks}"));
    }

    static readonly Dictionary<(int, int), Backdrop> _cache = [];
    static List<Backdrop>? _live;
    static State? _state;
    static bool _busy;

    public static event Action? Changed;

    /// <summary>Une nouvelle image d'un fond animé est disponible.</summary>
    public static event Action? Frame;

    /// <summary>Premier relevé, avant d'afficher quoi que ce soit.</summary>
    public static void Init() => _live = LiveWallpaper.Capture(Native.Monitors());

    /// <summary>Relit le fond animé en tâche de fond tant que <paramref name="needed"/> le demande.</summary>
    public static async void RunLive(Func<bool> needed)
    {
        while (true)
        {
            // Sans fond animé, on se contente de vérifier de temps en temps s'il en apparaît un.
            await Task.Delay(TimeSpan.FromSeconds(_live is null ? 5 : Store.Current.LivePeriod));
            if (_live is not null && !needed()) continue;
            try
            {
                var monitors = Native.Monitors();
                var next = await Task.Run(() => LiveWallpaper.Capture(monitors));
                if (next is null && _live is null) continue;
                _live = next;
                Frame?.Invoke();
            }
            catch (Exception e) { Log.Write(e); }
        }
    }

    static State? Read()
    {
        object? com = null;
        try
        {
            var w = (IDesktopWallpaper)(com = new DesktopWallpaper());
            var list = new List<Screen>();
            for (uint i = 0, n = w.GetMonitorDevicePathCount(); i < n; i++)
            {
                string id = w.GetMonitorDevicePathAt(i);
                if (string.IsNullOrEmpty(id) || w.GetMonitorRECT(id, out var r) != 0 || r.Width <= 0) continue;
                string f = w.GetWallpaper(id) ?? "";
                list.Add(new(r, f, File.Exists(f) ? File.GetLastWriteTimeUtc(f) : default));
            }
            return new(w.GetPosition(), w.GetBackgroundColor(), [.. list]);
        }
        catch (Exception e) when (e is COMException or InvalidCastException or IOException or UnauthorizedAccessException) { return null; }
        finally { if (com is not null) Marshal.FinalReleaseComObject(com); }
    }

    /// <summary>À appeler périodiquement : recharge si le fond ou la disposition des écrans a changé.</summary>
    public static async Task PollAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var s = await Task.Run(Read);
            if (s is null || s.Signature == _state?.Signature) return;
            _state = s;
            _cache.Clear();
            Changed?.Invoke();
        }
        finally { _busy = false; }
    }

    public static Backdrop At(int x, int y)
    {
        var m = Native.MonitorAt(x, y).Bounds;
        if (_live?.Find(l => l.X == m.Left && l.Y == m.Top && l.Width == m.Width && l.Height == m.Height) is { } live) return live;
        _state ??= Read() ?? new(Pos.Fill, 0x503020, []);
        if (_cache.TryGetValue((m.Left, m.Top), out var b)) return b;
        return _cache[(m.Left, m.Top)] = Load(m);
    }

    /// <summary>Fond pour les aperçus : le vrai s'il a du relief, sinon une image de démonstration.</summary>
    public static Backdrop ForPreview
    {
        get { var b = At(0, 0); return b.IsFlat ? Backdrop.Sample : b; }
    }

    static Backdrop Load(RectI m)
    {
        var st = _state!;
        var c = Color.FromRgb((byte)st.Color, (byte)(st.Color >> 8), (byte)(st.Color >> 16));
        string file = st.Screens.FirstOrDefault(s => s.Rect.Left == m.Left && s.Rect.Top == m.Top).File
                      ?? st.Screens.FirstOrDefault().File ?? "";
        BitmapSource? img = File.Exists(file) ? TryDecode(file) : null;

        var v = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var dc = v.RenderOpen())
        {
            var full = new Rect(0, 0, m.Width, m.Height);
            dc.DrawRectangle(new SolidColorBrush(c), null, full);
            if (img is not null)
            {
                double iw = img.PixelWidth, ih = img.PixelHeight;
                if (st.Position == Pos.Tile)
                    dc.DrawRectangle(new ImageBrush(img)
                    {
                        TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new(0, 0, iw, ih)
                    }, null, full);
                else
                {
                    var area = full;
                    if (st.Position == Pos.Span && st.Screens.Length > 0)
                    {
                        int l = st.Screens.Min(s => s.Rect.Left), t = st.Screens.Min(s => s.Rect.Top);
                        area = new(l - m.Left, t - m.Top, st.Screens.Max(s => s.Rect.Right) - l, st.Screens.Max(s => s.Rect.Bottom) - t);
                    }
                    double kx = area.Width / iw, ky = area.Height / ih;
                    (kx, ky) = st.Position switch
                    {
                        Pos.Center => (1, 1),
                        Pos.Stretch => (kx, ky),
                        Pos.Fit => (Math.Min(kx, ky), Math.Min(kx, ky)),
                        _ => (Math.Max(kx, ky), Math.Max(kx, ky)),
                    };
                    dc.PushClip(new RectangleGeometry(full));
                    dc.DrawImage(img, new(area.X + (area.Width - iw * kx) / 2, area.Y + (area.Height - ih * ky) / 2, iw * kx, ih * ky));
                    dc.Pop();
                }
            }
        }
        return Backdrop.FromVisual(v, m.Width, m.Height, m.Left, m.Top);
    }

    static BitmapSource? TryDecode(string file)
    {
        try { return Images.Load(file, 0); }
        catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or COMException or ArgumentException or OverflowException) { return null; }
    }
}

public static class Images
{
    /// <summary>Charge une image sans verrouiller le fichier, en appliquant l'orientation EXIF.</summary>
    public static BitmapSource Load(string file, int maxWidth)
    {
        using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Load(fs, maxWidth);
    }

    public static BitmapSource Load(Stream s, int maxWidth)
    {
        int angle = 0;
        try
        {
            var meta = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Metadata as BitmapMetadata;
            angle = meta?.GetQuery("System.Photo.Orientation") switch { (ushort)3 => 180, (ushort)6 => 90, (ushort)8 => 270, _ => 0 };
        }
        catch (Exception e) when (e is NotSupportedException or COMException or IOException or ArgumentException or InvalidOperationException or FileFormatException) { }
        s.Position = 0;
        var b = new BitmapImage();
        b.BeginInit();
        b.CacheOption = BitmapCacheOption.OnLoad;
        b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        if (maxWidth > 0) b.DecodePixelWidth = maxWidth;
        b.StreamSource = s;
        b.EndInit();
        b.Freeze();
        if (angle == 0) return b;
        var t = new TransformedBitmap(b, new RotateTransform(angle));
        t.Freeze();
        return t;
    }
}
