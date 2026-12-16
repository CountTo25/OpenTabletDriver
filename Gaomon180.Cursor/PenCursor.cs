using System;
using System.ComponentModel;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Tablet;

namespace Gaomon180.Cursor;

[PluginName("Gaomon180 pen cursor (absolute mode)")]
[SupportedPlatform(PluginPlatform.Windows)]
public sealed class PenCursor : IPositionedPipelineElement<IDeviceReport>, IDisposable
{
    public PipelinePosition Position => PipelinePosition.PostTransform;
    public event Action<IDeviceReport>? Emit;

    private readonly object gate = new();
    private Thread? worker;
    private Vector2? latest;
    private long lastUpdate;
    private bool stopped;

    public void Consume(IDeviceReport report)
    {
        // Only copy the point. Never hold up the pen pipeline on window rendering.
        if (report is ITabletReport or OutOfRangeReport)
        {
            lock (gate)
            {
                if (!stopped)
                {
                    latest = (report as ITabletReport)?.Position;
                    lastUpdate = Environment.TickCount64;
                    if (worker == null && latest != null)
                    {
                        worker = new Thread(Render) { IsBackground = true, Name = "Gaomon180 cursor" };
                        worker.Start();
                    }
                    Monitor.Pulse(gate);
                }
            }
        }
        Emit?.Invoke(report);
    }

    public void Dispose()
    {
        lock (gate)
        {
            stopped = true;
            Monitor.Pulse(gate);
        }
        worker?.Join(500);
    }

    private void Render()
    {
        nint window = 0;
        try
        {
            SetThreadDpiAwarenessContext(-4); // Per-monitor aware V2
            const uint topmost = 8, transparent = 0x20, toolWindow = 0x80, layered = 0x80000, noActivate = 0x08000000;
            window = CreateWindowExW(topmost | transparent | toolWindow | layered | noActivate,
                "STATIC", "Gaomon180 pen cursor", 0x80000000, 0, 0, Size, Size, 0, 0, 0, 0);
            if (window == 0)
                throw new Win32Exception();
            PaintRing(window);
            Vector2? shown = null;
            while (true)
            {
                while (PeekMessageW(out var message, 0, 0, 0, 1))
                    DispatchMessageW(ref message);

                Vector2? next;
                lock (gate)
                {
                    if (stopped)
                        break;
                    // Some tablets stop reporting without sending an out-of-range packet.
                    next = Environment.TickCount64 - lastUpdate < 140 ? latest : null;
                    if (next == shown)
                    {
                        Monitor.Wait(gate, next == null ? 250 : 25);
                        continue;
                    }
                }
                if (next is Vector2 point)
                {
                    int x = GetSystemMetrics(76) + (int)MathF.Round(point.X) - Size / 2;
                    int y = GetSystemMetrics(77) + (int)MathF.Round(point.Y) - Size / 2;
                    const uint noSize = 1, noActivateFlag = 0x10, showWindow = 0x40;
                    SetWindowPos(window, -1, x, y, 0, 0, noSize | noActivateFlag | showWindow);
                }
                else
                    ShowWindow(window, 0);
                shown = next;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Gaomon180", $"Cursor unavailable: {ex.Message}", LogLevel.Error);
        }
        finally
        {
            if (window != 0)
                DestroyWindow(window);
        }
    }

    private const int Size = 19;

    private static void PaintRing(nint window)
    {
        // Premultiplied BGRA, with a clear center and dark edges on both sides of the white ring.
        var pixels = new uint[Size * Size];
        for (int i = 0; i < pixels.Length; ++i)
        {
            double dx = i % Size - Size / 2, dy = i / Size - Size / 2;
            double d = Math.Abs(Math.Sqrt(dx * dx + dy * dy) - 6);
            uint alpha = (uint)(255 * Math.Clamp(2.3 - d, 0, 1));
            uint white = (uint)(255 * Math.Clamp(1.2 - d, 0, 1));
            pixels[i] = (alpha << 24) | (white * 0x010101);
        }
        nint dc = CreateCompatibleDC(0);
        nint bitmap = CreateBitmap(Size, Size, 1, 32, pixels);
        nint previous = SelectObject(dc, bitmap);
        try
        {
            Pair source = default, size = new(Size, Size);
            uint blend = 0x01FF0000; // AC_SRC_OVER, constant opacity 255, AC_SRC_ALPHA
            if (previous == 0 || !UpdateLayeredWindow(window, 0, 0, ref size, dc, ref source, 0, ref blend, 2))
                throw new Win32Exception();
        }
        finally
        {
            SelectObject(dc, previous);
            DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Pair(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public Pair Point;
        public uint Reserved;
    }

    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateWindowExW(uint flags, string cls, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(nint window, nint dst, nint pos, ref Pair size, nint source, ref Pair origin, uint key, ref uint blend, uint flags);
    [DllImport("user32")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32")] private static extern bool PeekMessageW(out Message msg, nint window, uint min, uint max, uint action);
    [DllImport("user32")] private static extern nint DispatchMessageW(ref Message msg);
    [DllImport("user32")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32")] private static extern bool DestroyWindow(nint window);
    [DllImport("gdi32")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32")] private static extern nint CreateBitmap(int width, int height, uint planes, uint bits, uint[] pixels);
    [DllImport("gdi32")] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32")] private static extern bool DeleteDC(nint dc);
}
