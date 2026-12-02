using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// A premultiplied BGRA DIB is shared by GDI+ and the native layered window.
internal sealed class LayeredSurface : IDisposable
{
    private readonly Size size;
    private IntPtr memoryDc, dib, previous;
    public Bitmap Canvas { get; private set; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int HeaderSize, Width, Height;
        public ushort Planes, BitCount;
        public int Compression, ImageSize, XPixelsPerMeter, YPixelsPerMeter, ColorsUsed, ColorsImportant;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Blend { public byte Operation, Flags, Alpha, Format; }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc, ref Point origin, ref Size size,
        IntPtr sourceDc, ref Point sourcePoint, int colorKey, ref Blend blend, int flags);

    public LayeredSurface(Size size)
    {
        this.size = size;
        try
        {
            memoryDc = CreateCompatibleDC(IntPtr.Zero);
            if (memoryDc == IntPtr.Zero) throw new Win32Exception();
            BitmapHeader header = new BitmapHeader {
                HeaderSize = Marshal.SizeOf(typeof(BitmapHeader)), Width = size.Width, Height = -size.Height,
                Planes = 1, BitCount = 32 };
            IntPtr pixels;
            dib = CreateDIBSection(memoryDc, ref header, 0, out pixels, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) throw new Win32Exception();
            previous = SelectObject(memoryDc, dib);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1)) throw new Win32Exception();
            Canvas = new Bitmap(size.Width, size.Height, 4 * size.Width, PixelFormat.Format32bppPArgb, pixels);
        }
        catch { Dispose(); throw; }
    }

    public void Present(IntPtr window, Point location)
    {
        Point source = Point.Empty;
        Size extent = size;
        Blend blend = new Blend { Alpha = 255, Format = 1 };
        if (!UpdateLayeredWindow(window, IntPtr.Zero, ref location, ref extent,
            memoryDc, ref source, 0, ref blend, 2)) throw new Win32Exception();
    }

    public void Dispose()
    {
        if (Canvas != null) { Canvas.Dispose(); Canvas = null; }
        if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(memoryDc, previous);
        if (dib != IntPtr.Zero) DeleteObject(dib);
        if (memoryDc != IntPtr.Zero) DeleteDC(memoryDc);
        previous = dib = memoryDc = IntPtr.Zero;
    }
}
