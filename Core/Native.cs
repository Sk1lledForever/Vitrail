using System.Runtime.InteropServices;
using System.Text;

namespace Vitrail.Core;

[StructLayout(LayoutKind.Sequential)]
public struct RectI
{
    public int Left, Top, Right, Bottom;
    public RectI(int l, int t, int w, int h) { Left = l; Top = t; Right = l + w; Bottom = t + h; }
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
    public readonly bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
    public readonly bool Intersects(RectI o, int gap = 0) =>
        Left < o.Right + gap && o.Left < Right + gap && Top < o.Bottom + gap && o.Top < Bottom + gap;
}

[StructLayout(LayoutKind.Sequential)]
public struct PointI { public int X, Y; }

public static partial class Native
{
    public const int WM_WINDOWPOSCHANGING = 0x46, WM_DISPLAYCHANGE = 0x7E;
    public const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;
    public static readonly nint HWND_BOTTOM = 1, HWND_TOPMOST = -1, HWND_NOTOPMOST = -2;

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPOS { public nint hwnd, after; public int x, y, cx, cy; public uint flags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO { public int cbSize; public RectI Monitor, Work; public uint Flags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MEMORYSTATUSEX
    {
        public uint Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExt;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POWERSTATUS { public byte AC, Flag, Percent, Saver; public int Life, FullLife; }

    public delegate void WinEventProc(nint hook, uint ev, nint hwnd, int obj, int child, uint thread, uint time);

    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out PointI p);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLongPtr(nint h, int i, nint v);
    [DllImport("user32.dll")] public static extern nint GetWindow(nint h, uint cmd);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern nint MonitorFromPoint(PointI p, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(nint m, ref MONITORINFO i);
    [DllImport("user32.dll")] public static extern nint SetWinEventHook(uint min, uint max, nint mod, WinEventProc p, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(nint h);
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out POWERSTATUS s);
    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string cls, string? title);

    /// <summary>Barres des tâches de tous les écrans.</summary>
    public static List<nint> Taskbars()
    {
        var l = new List<nint>();
        foreach (var c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            for (nint h = 0; (h = FindWindowExW(0, h, c, null)) != 0;) l.Add(h);
        return l;
    }

    [DllImport("user32.dll")] static extern nint WindowFromPoint(PointI p);
    delegate bool MonitorProc(nint m, nint dc, ref RectI r, nint l);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorProc p, nint l);

    public static RectI[] Monitors()
    {
        var l = new List<RectI>();
        EnumDisplayMonitors(0, 0, (nint _, nint _, ref RectI r, nint _) => { l.Add(r); return true; }, 0);
        return [.. l];
    }

    /// <summary>Vrai si au moins un point du rectangle appartient à la fenêtre (elle n'est pas entièrement recouverte).</summary>
    public static bool IsExposed(nint h, RectI r)
    {
        for (int j = 1; j <= 3; j++)
            for (int i = 1; i <= 3; i++)
                if (WindowFromPoint(new() { X = r.Left + r.Width * (2 * i - 1) / 6, Y = r.Top + r.Height * (2 * j - 1) / 6 }) == h) return true;
        return false;
    }

    public static string ClassName(nint h)
    {
        var s = new StringBuilder(64);
        GetClassNameW(h, s, 64);
        return s.ToString();
    }

    public static bool IsDesktop(nint h) => ClassName(h) is "Progman" or "WorkerW";

    /// <summary>Vrai si le bureau est passé au-dessus de la fenêtre (Win+D).</summary>
    public static bool IsDesktopAbove(nint h)
    {
        for (h = GetWindow(h, 3); h != 0; h = GetWindow(h, 3))
            if (IsWindowVisible(h) && IsDesktop(h)) return true;
        return false;
    }

    public static (RectI Bounds, RectI Work) MonitorAt(int x, int y)
    {
        var i = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfoW(MonitorFromPoint(new PointI { X = x, Y = y }, 2), ref i);
        return (i.Monitor, i.Work);
    }
}
