using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class Ambient
{
    private const int ExtendedStyle = -20, WindowStyle = -16;
    private const int Transparent = 0x20, Caption = 0x00c00000, SizingFrame = 0x00040000;
    private const uint NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 0x10, FrameChanged = 0x20;

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput { public uint Size, Tick; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowLong(IntPtr window, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    public static int IdleSeconds()
    {
        LastInput info = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
        if (!GetLastInputInfo(ref info)) return 0;
        uint elapsed = unchecked((uint)Environment.TickCount - info.Tick);
        // An injected input event can carry a timestamp slightly ahead of this clock.
        return elapsed > UInt32.MaxValue - 60000U ? 0 : (int)(elapsed / 1000U);
    }

    public static bool FullscreenOn(Screen screen)
    {
        return screen != null && CoversScreen(GetForegroundWindow(), screen.Bounds);
    }

    private static bool CoversScreen(IntPtr window, Rectangle target)
    {
        if (window == IntPtr.Zero || window == GetDesktopWindow() || window == GetShellWindow() ||
            !IsWindowVisible(window) || IsIconic(window)) return false;

        StringBuilder name = new StringBuilder(128);
        GetClassName(window, name, name.Capacity);
        switch (name.ToString())
        {
            case "WorkerW":
            case "Progman":
            case "Shell_TrayWnd":
            case "Shell_SecondaryTrayWnd":
                return false;
        }
        // A normal maximized application may fill the display when the taskbar auto-hides.
        int style = GetWindowLong(window, WindowStyle);
        if (IsZoomed(window) && (style & (Caption | SizingFrame)) != 0) return false;
        NativeRect client;
        if (!GetClientRect(window, out client)) return false;
        Point a = new Point(client.Left, client.Top), b = new Point(client.Right, client.Bottom);
        if (!ClientToScreen(window, ref a) || !ClientToScreen(window, ref b)) return false;
        // Client pixels exclude invisible resize borders and the title bar. Allow
        // only a pixel for DPI rounding, so a window leaving a taskbar is not fullscreen.
        return a.X <= target.Left + 1 && a.Y <= target.Top + 1 &&
               b.X >= target.Right - 1 && b.Y >= target.Bottom - 1;
    }

    public static void ClickThrough(Form form, bool value)
    {
        if (form == null || form.IsDisposed || form.Disposing) return;
        IntPtr window = form.Handle;
        int style = GetWindowLong(window, ExtendedStyle);
        int changed = value ? style | Transparent : style & ~Transparent;
        if (changed == style) return;
        SetWindowLong(window, ExtendedStyle, changed);
        SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoZOrder | NoActivate | FrameChanged);
    }

    public static void PlaceBehind(Form back, Form front)
    {
        const uint NoOwnerZOrder = 0x0200;
        SetWindowPos(back.Handle, front.Handle, 0, 0, 0, 0, NoSize | NoMove | NoActivate | NoOwnerZOrder);
    }
}
