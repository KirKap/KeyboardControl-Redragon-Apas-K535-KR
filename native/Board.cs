using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Diagnostics;

// All layers use the same camera, including inverse hit testing during the flight.
internal sealed partial class Board : FrameworkElement
{
    const double BW = 23.55, BH = 7.08;
    internal const double Header = 57;
    internal static readonly KeyboardPhoto Photo = new KeyboardPhoto();
    readonly Color[] lamps = new Color[104];
    readonly double[] travel = new double[104];
    internal Profile Profile;
    internal Locks LockState;
    internal Light Audition;
    Light Shown
    {
        get {
            return Audition ?? Profile.Light;
        }
    }
    internal int Selected = -1;
    internal bool Lighting, Play = true, Motion = true;
    internal double PreviewTime = -1;
    internal double AnimationTime;
    internal void Pause(bool play)
    {
        Play = play;
        lastFrame = clock.Elapsed.TotalSeconds;
        InvalidateVisual();
    }
    internal HashSet<int> Selection = new HashSet<int>();
    internal Color Accent;
    internal Action<int, bool> Pick;
    double zoom = 1, cx = BW / 2, cy = BH / 2, z0, x0, y0, z1 = 1, x1, y1, started = -2, lastFrame;
    int hover = -1;
    bool drag;
    int lastHit = -1;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
    static SolidColorBrush Ink(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
    internal static Color Hue(double h)
    {
        h = 6 * (h - Math.Floor(h));
        int n = (int)h;
        byte a = (byte)(42 + 213 * (h - n)), b = (byte)(255 - 213 * (h - n));
        switch (n)
        {
        case 0:
            return Color.FromRgb(255, a, 65);
        case 1:
            return Color.FromRgb(b, 255, 62);
        case 2:
            return Color.FromRgb(43, 255, a);
        case 3:
            return Color.FromRgb(50, b, 255);
        case 4:
            return Color.FromRgb(a, 55, 255);
        default:
            return Color.FromRgb(255, 45, b);
        }
    }
    static Color Dim(Color c, double v)
    {
        v = Math.Max(0, Math.Min(v, 1));
        return Color.FromRgb((byte)(v * c.R), (byte)(v * c.G), (byte)(v * c.B));
    }
    static double Pulse(double v) { return .5 + .5 * Math.Cos(v * 2 * Math.PI); }
    internal static Color Preview(Light l, int n, double time)
    {
        if (Effects.Reactive(l.Mode))
            return Colors.Black;
        var k = Keys.All[n];
        double x = k.Bounds.X / 23, y = k.Bounds.Y / 6.34, t = time * (.12 + .042 * (5 - l.Speed));
        if (Effects.Directional(l.Mode) && l.Direction == 1)
            x = 1 - x;
        if (Effects.Directional(l.Mode) && l.Direction >= 2)
        {
            double u = x;
            x = l.Direction == 2 ? y : 1 - y;
            y = u;
        }
        double r = Math.Sqrt((x - .5) * (x - .5) + (y - .5) * (y - .5) * .35);
        double v = 1, h = x * .89 - t;
        switch (l.Mode)
        {
        case 1:
            h = x * .86 + y * .13 - t;
            if (!l.Multi)
                v = .26 + .74 * Pulse(h);
            break;
        case 2:
            h = .52 + .3 * Pulse(x + y * .45 + t);
            v = .5 + .5 * Pulse(x - t);
            break;
        case 3:
            h = Math.Atan2(y - .5, x - .5) / (2 * Math.PI) - t;
            if (!l.Multi)
                v = .1 + .9 * Pulse(h);
            break;
        case 4:
            h = t;
            if (!l.Multi)
                v = .28 + .72 * Pulse(t);
            break;
        case 5:
            h = Math.Floor(t) * .21;
            v = .05 + .95 * Pulse(t);
            break;
        case 6:
            h = x;
            break;
        case 10:
            h = .5 + .14 * Seed(n);
            v = .04 + .96 * Math.Pow(Pulse(Seed(n, 1) + t * (1.2 + Seed(n) * 2.5)), 7);
            break;
        case 11:
            double bloom = Seed(n) * 5 + t * .76;
            h = Seed(n, (int)bloom);
            v = .05 + .95 * (1 - Pulse(bloom));
            break;
        case 12:
            h = y - t * 1.6;
            break;
        case 13:
            h = Math.Atan2(y - .5, x - .5) / Math.PI - r * 3 + t * 1.75;
            if (!l.Multi)
                v = .12 + .88 * Pulse(h);
            break;
        case 15:
            h = Seed(n, 3);
            v = .04 + .96 * Math.Pow(Pulse(Seed(n, 2) + t * (.45 + Seed(n))), 5);
            break;
        case 16:
            h = x;
            v = .025 + .975 * Band(x - Pulse(t), .155);
            break;
        case 18:
            h = r * 2.66 - t * 2.3;
            break;
        }
        Color col = l.Mode == 20 ? Rgb(l.Colors[n]) : (l.Multi || Effects.RainbowOnly(l.Mode)) ? Hue(h) : Rgb(l.Color);
        return Dim(col, v * l.Brightness / 5);
    }
    static Color Rgb(string h)
    {
        int p = int.Parse(h.Substring(1), NumberStyles.HexNumber);
        return Color.FromRgb((byte)(p >> 16), (byte)(p >> 8), (byte)p);
    }
    internal Board()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = false;
        Window owner = null;
        EventHandler updateClock = (s, e) =>
        {
            if (IsVisible && owner != null && owner.WindowState != WindowState.Minimized)
            {
                lastFrame = clock.Elapsed.TotalSeconds;
                timer.Start();
            }
            else
            {
                timer.Stop();
                ClearKeys();
            }
        };
        Loaded += (s, e) =>
        {
            owner = Window.GetWindow(this);
            if (owner != null)
                owner.StateChanged += updateClock;
            updateClock(this, EventArgs.Empty);
        };
        IsVisibleChanged += (s, e) => updateClock(this, EventArgs.Empty);
        Unloaded += (s, e) =>
        {
            if (owner != null)
                owner.StateChanged -= updateClock;
            owner = null;
            timer.Stop();
            ClearKeys();
        };
        timer.Tick += (s, e) =>
        {
            if (!IsVisible)
                return;
            double now = clock.Elapsed.TotalSeconds;
            if (started >= 0)
            {
                Advance((now - started) / .46);
                InvalidateVisual();
            }
            if (InTransit())
                InvalidateVisual();
            if (Motion && Play && Profile != null && !Effects.Steady(Shown.Mode) && now - lastFrame >= .030)
            {
                AnimationTime += Math.Min(now - lastFrame, .07);
                lastFrame = now;
                InvalidateVisual();
            }
        };
        bool keyboardNavigation = false;
        MouseMove += (s, e) =>
        {
            keyboardNavigation = false;
            int n = Hit(e.GetPosition(this));
            if (n != hover)
            {
                hover = n;
                InvalidateVisual();
            }
            if (drag && n >= 0 && lastHit != n)
            {
                lastHit = n;
                Pick(n, true);
            }
        };
        MouseLeave += (s, e) =>
        {
            hover = -1;
            InvalidateVisual();
        };
        MouseLeftButtonDown += (s, e) =>
        {
            Focus();
            int n = Hit(e.GetPosition(this));
            if (n < 0)
                return;
            if (Lighting && Profile.Light.Mode == 20)
            {
                drag = true;
                lastHit = n;
                CaptureMouse();
            }
            Pick(!Lighting && Selected == n ? -1 : n, false);
            e.Handled = true;
        };
        MouseLeftButtonUp += (s, e) =>
        {
            if (drag)
            {
                drag = false;
                ReleaseMouseCapture();
            }
        };
        LostMouseCapture += (s, e) => drag = false;
        MouseRightButtonDown += (s, e) =>
        {
            if (!Lighting)
                Pick(-1, false);
        };
        KeyDown += (s, e) =>
        {
            int n = hover >= 0 ? hover : Selected >= 0 ? Selected : 0;
            if (e.Key == Key.Enter && keyboardNavigation)
                Pick(n, false);
            else if (e.Key == Key.Right || e.Key == Key.Left || e.Key == Key.Up || e.Key == Key.Down)
            {
                keyboardNavigation = true;
                var p = Center(n);
                Vector v = e.Key == Key.Right  ? new Vector(1, 0)
                           : e.Key == Key.Left ? new Vector(-1, 0)
                           : e.Key == Key.Up   ? new Vector(0, -1)
                                               : new Vector(0, 1);
                hover =
                    Enumerable.Range(0, 104)
                        .Where(i => Vector.Multiply(Center(i) - p, v) > .5)
                        .OrderBy(i => (Center(i) - p).Length + Math.Abs(Vector.CrossProduct(Center(i) - p, v)) * 3)
                        .DefaultIfEmpty(n)
                        .First();
                InvalidateVisual();
            }
            else
                return;
            e.Handled = true;
        };
    }
    static Point Center(int n) { return KeyboardPhoto.Keys3D[n].Center; }
    internal void Zoom(int n, bool animate = true)
    {
        Selected = n;
        hover = -1;
        z0 = zoom;
        x0 = cx;
        y0 = cy;
        z1 = n < 0 ? 1 : 2.65;
        Point p = n < 0 ? new Point(BW / 2, BH / 2) : Center(n);
        x1 = Math.Max(BW / z1 * .5 - .8, Math.Min(BW - BW / z1 * .5 + .8, p.X));
        y1 = Math.Max(BH / z1 * .5 - .28, Math.Min(BH - BH / z1 * .5 + .28, p.Y));
        started = clock.Elapsed.TotalSeconds;
        if (!Motion || !animate)
            Advance(1);
        InvalidateVisual();
    }
    internal void Advance(double t)
    {
        if (t >= 1)
        {
            t = 1;
            started = -1;
        }
        double s = t * t * t * (10 + t * (-15 + 6 * t));
        zoom = z0 + (z1 - z0) * s;
        cx = x0 + (x1 - x0) * s;
        cy = y0 + (y1 - y0) * s;
        InvalidateVisual();
    }
    internal Matrix Camera
    {
        get {
            double unit = Math.Min(ActualWidth / BW, Math.Max(0, ActualHeight - Header) / BH) * zoom;
            return new Matrix(unit, 0, 0, unit, ActualWidth / 2 - cx * unit, (ActualHeight + Header) / 2 - cy * unit);
        }
    }
    internal Point Screen(int n) { return Camera.Transform(Center(n)); }
    internal int Hit(Point at)
    {
        if (at.Y < Header)
            return -1;
        var m = Camera;
        if (!m.HasInverse)
            return -1;
        m.Invert();
        var pt = m.Transform(at);
        for (int n = 0; n < KeyboardPhoto.Keys3D.Length; n++)
        {
            var shape = KeyboardPhoto.Keys3D[n].HitArea;
            if (shape.Bounds.Contains(pt) && shape.FillContains(pt))
                return n;
        }
        return -1;
    }
    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (Profile == null || ActualWidth < 1 || ActualHeight <= Header)
            return;
        double t = LightClock;
        var light = Shown;
        var reaction = PrepareReactions(light.Mode, t);
        bool reactive = Effects.Reactive(light.Mode);
        double now = clock.Elapsed.TotalSeconds;
        for (int i = 0; i < lamps.Length; i++)
        {
            lamps[i] = reactive ? reaction.At(light, i, t) : Preview(light, i, t);
            travel[i] = switches[i].Position(now);
            int baseReflection = Motion ? EdgeLight(light, i, t) : 100;
            // The keycap still moves in steady mode, but its light source stays fixed.
            reflections[i] = Effects.Steady(light.Mode) ? 100 : (int)(baseReflection * (1 + .35 * travel[i]));
        }
        var camera = Camera;
        // Reserve the header for the controls. Only the cable can extend into it.
        // Retract that extension as the camera travels away from the overview.
        double clip = Header * Math.Min(1, Math.Max(0, (zoom - 1) * 2.2));
        d.PushClip(new RectangleGeometry(new Rect(0, clip, ActualWidth, ActualHeight - clip)));
        d.PushTransform(new MatrixTransform(camera));
        d.DrawImage(Photo.Cord, KeyboardPhoto.CordBounds);
        d.Pop();
        d.Pop();
        d.PushClip(new RectangleGeometry(new Rect(0, Header, ActualWidth, ActualHeight - Header)));
        d.PushTransform(new MatrixTransform(camera));
        var bitmap = Photo.Shade(lamps, LockState, reflections);
        d.DrawImage(bitmap, KeyboardPhoto.Bounds);
        double stroke = Math.Max(.018, 1.45 / camera.M11);
        for (int i = 0; i < 104; i++)
        {
            bool active = Lighting ? Selection.Contains(i) : Selected == i;
            var cap = KeyboardPhoto.Keys3D[i];
            var face = cap.Outline;
            double depth = travel[i];
            if (depth > 0)
                PushSwitch(d, i, depth, bitmap);
            if (active || i == hover)
            {
                var c = active ? Accent : Colors.White;
                d.DrawGeometry(null, new Pen(Ink(Color.FromArgb(158, 0, 0, 0)), stroke * 1.65), face);
                d.DrawGeometry(Ink(Color.FromArgb((byte)(active ? 18 : 9), c.R, c.G, c.B)),
                               new Pen(Ink(c), active ? stroke : stroke * .67), face);
            }
            if (!Lighting && Profile.Get(Keys.All[i].Usb) != null)
            {
                var f = face.Bounds;
                d.DrawRoundedRectangle(Ink(Accent), null, new Rect(cap.Center.X - .116, f.Bottom - .094, .232, .041),
                                       .02, .02);
            }
            if (depth > 0)
                d.Pop();
        }
        d.Pop();
        d.Pop();
    }
}
