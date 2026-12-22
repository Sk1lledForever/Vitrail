using System.Runtime.InteropServices;

namespace Vitrail.Core;

/// <summary>
/// Fonds animés (Wallpaper Engine, Lively…) : ces logiciels dessinent dans une fenêtre placée sous les icônes,
/// que l'on relit avec PrintWindow. Seule cette fenêtre est lue, jamais les applications ni les icônes.
/// </summary>
static class LiveWallpaper
{
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
        public int Size, Width, Height; public short Planes, BitCount;
        public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant;
    }

    delegate bool EnumProc(nint h, nint l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowW(string cls, string? title);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RectI r);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint flags);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, ref BITMAPINFOHEADER bi, uint usage, out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);

    static nint _dc, _bmp, _old, _bits;
    static (int W, int H) _size;
    static readonly Dictionary<RectI, int[][]> _buffers = [];
    static int _flip;

    /// <summary>Fenêtre qui contient un fond dessiné par un autre logiciel que l'Explorateur, ou 0.</summary>
    static nint FindHost()
    {
        nint progman = FindWindowW("Progman", null);
        if (progman == 0) return 0;
        GetWindowThreadProcessId(progman, out uint shell);
        bool Hosts(nint h)
        {
            if (!Native.IsWindowVisible(h)) return false;
            for (nint c = Native.GetWindow(h, 5); c != 0; c = Native.GetWindow(c, 2))
            {
                GetWindowThreadProcessId(c, out uint pid);
                if (pid != shell && Native.IsWindowVisible(c)) return true;
            }
            return false;
        }
        // Windows 11 récent : WorkerW est un enfant de Progman. Versions antérieures : fenêtre de premier niveau.
        for (nint c = Native.GetWindow(progman, 5); c != 0; c = Native.GetWindow(c, 2))
            if (Native.ClassName(c) == "WorkerW" && Hosts(c)) return c;
        nint found = 0;
        EnumWindows((h, _) =>
        {
            if (Native.ClassName(h) != "WorkerW" || !Hosts(h)) return true;
            found = h;
            return false;
        }, 0);
        return found;
    }

    /// <summary>Lit une image du fond animé, découpée par moniteur ; null s'il n'y en a pas. Un seul appel à la fois.</summary>
    public static unsafe List<Backdrop>? Capture(RectI[] monitors)
    {
        nint host = FindHost();
        if (host == 0 || !GetWindowRect(host, out var r) || r.Width <= 0 || r.Height <= 0) { Release(); return null; }
        if (_size != (r.Width, r.Height))
        {
            Release();
            var bi = new BITMAPINFOHEADER { Size = sizeof(BITMAPINFOHEADER), Width = r.Width, Height = -r.Height, Planes = 1, BitCount = 32 };
            _dc = CreateCompatibleDC(0);
            _bmp = CreateDIBSection(_dc, ref bi, 0, out _bits, 0, 0);
            if (_bmp == 0) { DeleteDC(_dc); _dc = 0; return null; }
            _old = SelectObject(_dc, _bmp);
            _size = (r.Width, r.Height);
        }
        if (!PrintWindow(host, _dc, 2)) return null;

        int* src = (int*)_bits;
        long total = (long)r.Width * r.Height;
        bool black = true;
        for (long i = 0; i < total && black; i += 4801) black = (src[i] & 0xFFFFFF) == 0;
        if (black) return null; // capture refusée par le pilote ou le logiciel : on garde l'image statique

        _flip ^= 1; // double tampon : l'interface lit l'un pendant que l'on remplit l'autre
        var list = new List<Backdrop>();
        foreach (var m in monitors)
        {
            if (m.Left < r.Left || m.Top < r.Top || m.Right > r.Right || m.Bottom > r.Bottom) continue;
            if (!_buffers.TryGetValue(m, out var pair)) _buffers[m] = pair = [new int[m.Width * m.Height], new int[m.Width * m.Height]];
            var dst = pair[_flip];
            for (int y = 0; y < m.Height; y++)
                new ReadOnlySpan<int>(src + (long)(y + m.Top - r.Top) * r.Width + (m.Left - r.Left), m.Width).CopyTo(dst.AsSpan(y * m.Width));
            list.Add(new(dst, m.Width, m.Height, m.Left, m.Top));
        }
        return list.Count == 0 ? null : list;
    }

    static void Release()
    {
        if (_dc != 0) { SelectObject(_dc, _old); DeleteObject(_bmp); DeleteDC(_dc); }
        (_dc, _bmp, _bits, _size) = (0, 0, 0, (0, 0));
        _buffers.Clear();
    }
}
