using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.DependencyInjection;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Platform.Pointer;
using OpenTabletDriver.Plugin.Tablet;

namespace Gaomon180.Desktop;

[PluginName("Gaomon180 desktop taps (absolute mode)")]
[SupportedPlatform(PluginPlatform.Windows)]
public sealed class DesktopTap : IPositionedPipelineElement<IDeviceReport>, IDisposable
{
    public const string DefaultApps = "paintdotnet,mspaint,krita,Photoshop,CLIPStudioPaint,SAI,SAI2,firealpaca,medibangpaint,inkscape,gimp-3.0,gimp-2.10,Designer,Photo,Affinity,SketchBook,OneNote,Whiteboard,Drawpile,blender";

    [Property("Windows Ink apps"), DefaultPropertyValue(DefaultApps)]
    [PropertyUnvalidatedStringPlaceholder("Comma-separated process names")]
    public string InkApps { get; set; } = DefaultApps;

    [Resolved]
    public IAbsolutePointer? Pointer { get; set; }

    public PipelinePosition Position => PipelinePosition.PostTransform;
    public event Action<IDeviceReport>? Emit;

    private enum Contact { None, Pen, Mouse }
    private Contact contact;

    public void Consume(IDeviceReport report)
    {
        if (report is OutOfRangeReport)
            EndContact();

        if (report is ITabletReport pen && Pointer is IMouseButtonHandler buttons && Pointer is ISynchronousPointer sync)
        {
            // Pick the target at tip-down only. A drag may cross another app or open a menu.
            if (contact == Contact.None && pen.Pressure > 0)
            {
                if (WantsInk(pen.Position))
                    contact = Contact.Pen;
                else
                {
                    contact = Contact.Mouse;
                    Pointer.SetPosition(pen.Position);
                    buttons.MouseDown(MouseButton.Left);
                    sync.Flush();
                    return;
                }
            }
            if (contact == Contact.Mouse)
            {
                Pointer.SetPosition(pen.Position);
                if (pen.Pressure == 0)
                    EndContact();
                else
                    sync.Flush();
                return;
            }
            if (pen.Pressure == 0)
                contact = Contact.None;
        }
        // Preserve Ink hover, application pressure, express keys and proximity.
        Emit?.Invoke(report);
    }

    private bool WantsInk(Vector2 position)
    {
        var point = new Point(GetSystemMetrics(76) + (int)position.X, GetSystemMetrics(77) + (int)position.Y);
        // Skip the transparent ring, even if it belongs to the same process.
        var window = ChildWindowFromPointEx(GetDesktopWindow(), point, 1 | 2 | 4);
        if (window == 0 || GetWindowThreadProcessId(window, out var id) == 0)
            return true;
        try
        {
            using var process = Process.GetProcessById((int)id);
            string name = process.ProcessName;
            foreach (var app in InkApps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (name.Equals(app, StringComparison.OrdinalIgnoreCase) || (name + ".exe").Equals(app, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return true;
        }
    }

    private void EndContact()
    {
        if (contact == Contact.Mouse && Pointer is IMouseButtonHandler buttons && Pointer is ISynchronousPointer sync)
        {
            buttons.MouseUp(MouseButton.Left);
            sync.Flush();
        }
        contact = Contact.None;
    }

    public void Dispose() => EndContact();

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Point(int X, int Y);

    [DllImport("user32")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32")] private static extern nint GetDesktopWindow();
    [DllImport("user32")] private static extern nint ChildWindowFromPointEx(nint parent, Point point, uint skip);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}
