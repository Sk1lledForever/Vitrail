using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;

namespace Vitrail.Views;

/// <summary>Transparent window on the desktop, behind all the others.</summary>
public sealed class WidgetWindow : Window
{
    /// <summary>The desktop is shown (Win+D): the widgets move in front of it.</summary>
    static bool _raised;

    readonly nint _hwnd;
    WidgetSurface _surface = null!;
    internal WidgetSurface Surface => _surface;
    PointI _grab, _start;
    bool _pressed, _dragging;
    (double t0, int x0, int y0, int x1, int y1)? _glide;
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    public WidgetModel Model { get; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public RectI Rect => new(X, Y, _surface.GlassW, _surface.GlassH);

    GlassStyle EffectiveStyle => Model.Style ?? Store.Current.Style;

    public WidgetWindow(WidgetModel model)
    {
        Model = model;
        Title = "Vitrail – " + (WidgetCatalog.Find(model.Kind)?.Name ?? "Widget");
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        UseLayoutRounding = true;

        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW);
        HwndSource.FromHwnd(_hwnd)!.AddHook(Hook);

        // Move to the right screen first, to know its scale.
        var (_, wa) = Model is { X: int mx, Y: int my } ? Native.MonitorAt(mx + 20, my + 20) : Native.MonitorAt(0, 0);
        Native.SetWindowPos(_hwnd, 0, Model.X ?? wa.Right - 400, Model.Y ?? wa.Top + 40, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        Rebuild();
        MouseRightButtonUp += (_, e) => { e.Handled = true; OpenMenu(); };
        Closed += (_, _) => CompositionTarget.Rendering -= Glide;
    }

    /// <summary>Recreates the content (size, options or scale changed).</summary>
    public void Rebuild()
    {
        _surface = new WidgetSurface(Model, EffectiveStyle, Store.Current.Scale, false);
        Content = _surface;
        if (IsLoaded) _surface.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(220)));
        ApplyStyle();
        WidgetManager.OnRebuilt(this);
    }

    public void ApplyStyle()
    {
        _surface.Configure(EffectiveStyle, VisualTreeHelper.GetDpi(this).DpiScaleX);
        Width = _surface.Width;
        Height = _surface.Height;
        MoveTo(X, Y);
    }

    protected override void OnDpiChanged(DpiScale o, DpiScale n)
    {
        base.OnDpiChanged(o, n);
        if (_surface is null) return;
        _surface.Configure(EffectiveStyle, n.DpiScaleX);
        Width = _surface.Width;
        Height = _surface.Height;
        Paint();
    }

    public void MoveTo(int x, int y)
    {
        (X, Y) = (x, y);
        Paint();
        Native.SetWindowPos(_hwnd, 0, x - _surface.Pad, y - _surface.Pad, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    }

    public bool Exposed => IsVisible && Native.IsExposed(_hwnd, Rect);

    public void Paint() => _surface.Render(Wallpaper.At(X + _surface.GlassW / 2, Y + _surface.GlassH / 2), X, Y);

    /// <summary>Glides to the final position with a slight ease-out, then saves it.</summary>
    public void GlideTo(int x, int y)
    {
        (Model.X, Model.Y) = (x, y);
        Store.SaveSoon();
        CompositionTarget.Rendering -= Glide;
        _glide = (_clock.Elapsed.TotalSeconds, X, Y, x, y);
        CompositionTarget.Rendering += Glide;
    }

    void Glide(object? s, EventArgs e)
    {
        if (_glide is not { } g) return;
        double t = Math.Min(1, (_clock.Elapsed.TotalSeconds - g.t0) / 0.24), k = 1 - Math.Pow(1 - t, 3);
        if (t >= 1) { _glide = null; CompositionTarget.Rendering -= Glide; }
        MoveTo((int)Math.Round(g.x0 + (g.x1 - g.x0) * k), (int)Math.Round(g.y0 + (g.y1 - g.y0) * k));
        if (t >= 1) WidgetManager.OnRebuilt(this); // the background behind the widget has changed
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Store.Current.Locked) return;
        CompositionTarget.Rendering -= Glide;
        _glide = null;
        Native.GetCursorPos(out _grab);
        _start = new() { X = X, Y = Y };
        _pressed = CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_pressed) return;
        Native.GetCursorPos(out var p);
        int dx = p.X - _grab.X, dy = p.Y - _grab.Y;
        if (!_dragging && Math.Abs(dx) + Math.Abs(dy) < 5) return;
        _dragging = true;
        MoveTo(_start.X + dx, _start.Y + dy);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_pressed) ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_dragging)
        {
            var (x, y) = Store.Current.Snap ? WidgetManager.FindSlot(this, X, Y) : (X, Y);
            GlideTo(x, y);
        }
        _pressed = _dragging = false;
    }

    void OpenMenu()
    {
        var m = BuildMenu();
        m.PlacementTarget = this;
        m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        m.IsOpen = true;
    }

    internal ContextMenu BuildMenu()
    {
        var m = new ContextMenu();
        m.Resources.MergedDictionaries.Add(Theme.Fluent);
        MenuItem Item(string text, string? glyph, Action? act, bool check = false)
        {
            var i = new MenuItem { Header = text, IsChecked = check, Icon = glyph is null ? null : new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 14 } };
            if (act is not null) i.Click += (_, _) => act();
            return i;
        }
        m.Items.Add(Item("Edit widget…", "\uE70F", () => MainWindow.Edit(this)));
        var kind = WidgetCatalog.Find(Model.Kind);
        if (kind?.Sizes.Length > 1)
        {
            var sizes = Item("Size", "\uE740", null);
            foreach (var s in kind.Sizes) sizes.Items.Add(Item(Theme.SizeName(s), null, () => Resize(s), s == Model.Size));
            m.Items.Add(sizes);
        }
        var mats = Item("Material", "\uE790", null);
        mats.Items.Add(Item("Global style", null, () => { Model.Style = null; Store.SaveSoon(); ApplyStyle(); }, Model.Style is null));
        mats.Items.Add(new Separator());
        foreach (var k in Enum.GetValues<Material>())
            mats.Items.Add(Item(Theme.MaterialName(k), null, () =>
            {
                Model.Style ??= Store.Current.Style.Clone();
                Model.Style.ApplyMaterial(k);
                Store.SaveSoon(); ApplyStyle();
            }, Model.Style?.Material == k));
        m.Items.Add(mats);
        m.Items.Add(new Separator());
        m.Items.Add(Item("Add widgets…", "\uE710", () => MainWindow.Open(AppPage.Gallery)));
        m.Items.Add(Item("Lock positions", "\uE72E", () => WidgetManager.SetLocked(!Store.Current.Locked), Store.Current.Locked));
        m.Items.Add(new Separator());
        m.Items.Add(Item("Remove this widget", "\uE74D", () => WidgetManager.Remove(Model)));
        return m;
    }

    public void Resize(WidgetSize s)
    {
        if (Model.Size == s) return;
        Model.Size = s;
        Rebuild();
        var (x, y) = WidgetManager.FindSlot(this, X, Y);
        GlideTo(x, y);
    }

    nint Hook(nint h, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == Native.WM_WINDOWPOSCHANGING)
        {
            var p = Marshal.PtrToStructure<Native.WINDOWPOS>(l);
            p.after = _raised ? Native.HWND_TOPMOST : Native.HWND_BOTTOM;
            p.flags &= ~Native.SWP_NOZORDER;
            Marshal.StructureToPtr(p, l, false);
        }
        return 0;
    }

    void Restack()
    {
        const uint f = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE;
        Native.SetWindowPos(_hwnd, _raised ? Native.HWND_TOPMOST : Native.HWND_BOTTOM, 0, 0, 0, 0, f);
    }

    /// <summary>Called when the active window changes, to follow “Show desktop”.</summary>
    public static void OnForegroundChanged(IReadOnlyCollection<WidgetWindow> all)
    {
        if (all.Count == 0) return;
        nint fg = Native.GetForegroundWindow();
        if (all.Any(w => w._hwnd == fg)) return;
        bool raise = Native.IsDesktop(fg) && (_raised || Native.IsDesktopAbove(all.First()._hwnd));
        if (raise == _raised) return;
        _raised = raise;
        foreach (var w in all) w.Restack();
    }
}
