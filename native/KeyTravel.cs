using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

// Only messages already delivered to this window. Nothing is intercepted globally.
// Scan codes distinguish the keypad and the two sides of each modifier pair.
internal static class KeyPosition
{
    static readonly int[] plain = new int[128], extended = new int[128];
    static KeyPosition()
    {
        Array.Copy(new[] { 41, 30, 31, 32, 33, 34, 35, 36,  37, 38, 39, 45,  46, 42,  43, 20, 26, 8,  21, 23, 28,
                           24, 12, 18, 19, 47, 48, 40, 224, 4,  22, 7,  9,   10, 11,  13, 14, 15, 51, 52, 53, 225,
                           49, 29, 27, 6,  25, 5,  17, 16,  54, 55, 56, 229, 85, 226, 44, 57, 58, 59, 60, 61, 62,
                           63, 64, 65, 66, 67, 83, 71, 95,  96, 97, 86, 92,  93, 94,  87, 89, 90, 91, 98, 99 },
                   0, plain, 1, 83);
        plain[0x57] = 68;
        plain[0x58] = 69;
        extended[0x1c] = 88;
        extended[0x1d] = 228;
        extended[0x35] = 84;
        extended[0x37] = 70;
        extended[0x38] = 230;
        extended[0x45] = 83;
        Array.Copy(new[] { 74, 82, 75, 0, 80, 0, 79, 0, 77, 81, 78, 73, 76 }, 0, extended, 0x47, 13);
        extended[0x5b] = 227;
        extended[0x5d] = 101;
    }
    internal static int Usb(int vk, int scan, bool extra)
    {
        if (vk == 0x13)
            return 72;
        if (vk == 0x2c)
            return 70;
        if (vk == 0x90)
            return 83;
        if (vk == 0x91)
            return 71;
        if (scan <= 0 || scan >= 128)
            return 0;
        return (extra ? extended : plain)[scan];
    }
}
internal partial class Editor
{
    void AttachPreview()
    {
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        source.AddHook(WindowKey);
        Closed += (s, e) =>
        {
            if (!source.IsDisposed)
                source.RemoveHook(WindowKey);
        };
    }
    IntPtr WindowKey(IntPtr hwnd, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        bool down = message == 0x100 || message == 0x104;
        if ((down || message == 0x101 || message == 0x105) && board != null && IsActive && !recording && !busy &&
            IsVisible)
        {
            long info = l.ToInt64();
            int usb = KeyPosition.Usb(w.ToInt32(), (int)((info >> 16) & 255), (info & 0x1000000) != 0);
            if (usb != 0)
            {
                // Windows may only deliver a release for Print Screen, or a down for Pause.
                if (usb == 70 && !down)
                    board.Actuate(usb, true);
                board.Actuate(usb, down);
                if (usb == 72 && down)
                    board.Actuate(usb, false);
            }
        }
        return IntPtr.Zero;
    }
}
internal sealed class SwitchMotion
{
    const double Stroke = .058, Return = .145;
    double began, release, from;
    internal bool Held, Moving;
    static double Smooth(double t) { return t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t); }
    internal void Change(bool down, double now, bool animate)
    {
        if (down == Held)
            return;
        if (down)
        {
            from = Position(now);
            began = now;
            release = double.PositiveInfinity;
        }
        else
        {
            // Even a tap shorter than a frame reaches the end of its travel.
            release = Math.Max(now, began + Stroke);
        }
        Held = down;
        Moving = animate;
    }
    internal double Position(double now)
    {
        if (!Moving)
            return Held ? 1 : 0;
        if (now < began + Stroke)
            return from + (1 - from) * Smooth((now - began) / Stroke);
        if (Held)
        {
            Moving = false;
            return 1;
        }
        double phase = (now - release) / Return;
        if (phase >= 1)
        {
            Moving = false;
            return 0;
        }
        return 1 - Smooth(1 - Math.Pow(1 - Math.Max(0, phase), 1.75));
    }
    internal void Reset()
    {
        Held = false;
        Moving = false;
    }
}
internal sealed partial class Board
{
    readonly SwitchMotion[] switches = CreateSwitches();
    readonly int[] reflections = new int[104];
    readonly ImageBrush[] keyTexture = new ImageBrush[104];
    static SwitchMotion[] CreateSwitches()
    {
        var result = new SwitchMotion[104];
        for (int i = 0; i < result.Length; i++)
            result[i] = new SwitchMotion();
        return result;
    }
    internal void Actuate(int usb, bool down)
    {
        if (usb <= 0)
            return;
        int i = Keys.All.FindIndex(k => k.Usb == usb);
        if (i < 0 || switches[i].Held == down)
            return;
        switches[i].Change(down, clock.Elapsed.TotalSeconds, Motion);
        if (down)
            Strike(i);
        InvalidateVisual();
    }
    internal void ClearKeys()
    {
        foreach (var key in switches)
            key.Reset();
        InvalidateVisual();
    }
    bool InTransit()
    {
        foreach (var key in switches)
            if (key.Moving)
                return true;
        return false;
    }
    internal static int EdgeLight(Light light, int n, double time)
    {
        if (Effects.Steady(light.Mode))
            return 100;
        var point = KeyboardPhoto.Keys3D[n].Center;
        double x = point.X / 23.55, y = point.Y / 7.08;
        double axis = light.Direction == 1 ? 1 - x : light.Direction == 2 ? y : light.Direction == 3 ? 1 - y : x;
        // The variation affects only grazing reflections in the recess, never
        // the colour of the selected legends or the values stored in the profile.
        double phase = .5 * time * (.47 + .087 * (5 - light.Speed)) - axis * 1.18 - y * .12;
        return (int)(81 + 36 * Pulse(phase) + 5 * Pulse(phase * 2.1 + x));
    }
    ImageBrush Texture(int n, BitmapSource photo)
    {
        if (keyTexture[n] != null)
            return keyTexture[n];
        var region = KeyboardPhoto.Keys3D[n].Skirt.Bounds;
        var all = KeyboardPhoto.Bounds;
        var b = new ImageBrush(photo) { ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
                                        Viewbox =
                                            new Rect((region.X - all.X) / all.Width, (region.Y - all.Y) / all.Height,
                                                     region.Width / all.Width, region.Height / all.Height),
                                        Stretch = Stretch.Fill };
        keyTexture[n] = b;
        return b;
    }
    // A single pose for the skirt, top, legend, outline and remap mark.
    // The projected front lip must clear the next row at full travel.
    internal static Matrix Pose(KeySurface cap, double depth)
    {
        double scale = 1 - .012 * depth;
        return new Matrix(scale, 0, 0, scale, cap.Center.X * (1 - scale), cap.Center.Y * (1 - scale) + .085 * depth);
    }
    void PushSwitch(DrawingContext d, int n, double depth, BitmapSource photo)
    {
        var cap = KeyboardPhoto.Keys3D[n];
        var shell = cap.Skirt;
        var c = lamps[n];
        var pose = Pose(cap, depth);
        // Replace the whole stationary footprint. The emitter stays on the plate
        // and lights the area exposed behind the moving key.
        var rim = shell.Bounds;
        double rise = pose.Transform(rim.TopLeft).Y - rim.Top;
        var well =
            new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute,
                                      RadiusX = Math.Min(.75, rim.Width * .64), RadiusY = Math.Max(.006, rise * .95),
                                      Center = new Point(cap.Center.X, rim.Top + rise * .36) };
        well.GradientOrigin = well.Center;
        well.GradientStops.Add(new GradientStop(Dim(c, .94), 0));
        well.GradientStops.Add(new GradientStop(Dim(c, .46), .56));
        well.GradientStops.Add(new GradientStop(Color.FromRgb(9, 11, 14), 1));
        d.DrawGeometry(well, null, shell);
        // A soft contact shadow follows the lower rim as it eclipses the slot.
        d.PushTransform(new MatrixTransform(pose));
        d.DrawGeometry(Texture(n, photo), new Pen(Ink(Color.FromArgb((byte)(depth * 132), 3, 4, 6)), .030), shell);
        var shade = new LinearGradientBrush { StartPoint = new Point(.5, 0), EndPoint = new Point(.5, 1) };
        double lip = (cap.Outline.Bounds.Bottom - rim.Top) / rim.Height;
        shade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(depth * 44), 5, 6, 9), 0));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(depth * 12), 5, 6, 9), lip));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(depth * 128), 4, 5, 7), 1));
        d.DrawGeometry(shade, null, shell);
        // The bevel reflects the LED at the back. Its front edge stays in shadow.
        double ambient = 1 - Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0;
        var reflected = Color.FromArgb((byte)(depth * 184), (byte)(119 * ambient + c.R), (byte)(127 * ambient + c.G),
                                       (byte)(136 * ambient + c.B));
        var bevel = new LinearGradientBrush(reflected, Color.FromArgb((byte)(depth * 168), 0, 0, 0), 90);
        d.DrawGeometry(null, new Pen(bevel, .026), cap.Outline);
    }
}
