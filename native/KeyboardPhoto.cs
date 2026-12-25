using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

// All optical measurements use a single reference system, 800 units wide.
// The original 5184-pixel photograph is sampled at 6.48 pixels per unit.
internal sealed class KeySurface
{
    const double Pitch = 32.35;
    static readonly double[] Top = { 96.38, 133.82, 166.08, 198.23, 230.59, 262.6 };
    static readonly double[] Bottom = { 120.1, 157.6, 189.9, 222.1, 254.4, 286.7 };
    // Left edge of each key face in the photograph, by physical row.
    static readonly double[][] Edges = {
        new double[] { 36.5, 100.8, 132.9, 165.4, 197.7, 246.4, 278.4, 311.1, 343.0, 391.6, 424.2, 456.2, 488.9 },
        new double[] { 36.4, 68.4, 100.6, 132.9, 165.3, 197.6, 229.9, 262.4, 294.4, 326.9, 359.1, 391.9, 424.1,
                       456.7 },
        new double[] { 36.4, 84.4, 117.0, 149.1, 181.7, 213.7, 246.3, 278.4, 311.1, 342.9, 375.5, 407.6, 440.5,
                       472.6 },
        new double[] { 36.3, 92.6, 124.9, 157.6, 189.5, 222.0, 254.2, 286.8, 318.8, 351.6, 383.5, 416.1, 448.2 },
        new double[] { 36.3, 108.8, 141.1, 173.4, 205.9, 238.0, 270.6, 302.8, 335.3, 367.6, 400.1, 432.5 },
        new double[] { 36.3, 76.6, 116.9, 157.4, 359.8, 399.8, 440.5, 480.9 }
    };
    internal readonly Rect Face;
    internal readonly Geometry Outline, Skirt, HitArea;
    internal readonly Point Center;
    internal readonly double X, Y, Radius;
    internal static Point Local(double x, double y)
    {
        return new Point((x - 395.5) / Pitch + 11.775, (y - 194) / Pitch + 3.54);
    }
    internal static Rect Local(Rect r) { return new Rect(Local(r.Left, r.Top), Local(r.Right, r.Bottom)); }
    internal static KeySurface[] Measure()
    {
        var result = new KeySurface[104];
        var pos = new int[6];
        for (int i = 0; i < result.Length; i++)
        {
            var key = Keys.All[i];
            int row = (int)key.Bounds.Y;
            double x = key.Bounds.X;
            double left = x >= 18.5 ? new[] { 635.5, 668, 700.45, 733.0 }[(int)Math.Round(x - 18.55)]
                          : x >= 15 ? new[] { 529.55, 562, 594.4 }[(int)Math.Round(x - 15.26)]
                                    : Edges[row][pos[row]++];
            double width = 22.2 + (key.Bounds.Width - 1) * Pitch;
            if (x < 15 && x + key.Bounds.Width > 14.99)
                width = 511.1 - left;
            if (key.Usb == 44)
            {
                left = 157.8;
                width = 190.6;
            }
            if (key.Usb == 79)
                left -= .4;
            if (key.Usb == 88)
            {
                left = 732.75;
                width = 22.3;
            }
            double top = Top[row], bottom = Bottom[row + (int)key.Bounds.Height - 1];
            if (key.Usb == 44)
                bottom = 285.75;
            if (row == 0)
            {
                top -= Math.Min(.43, (left - 36) / 1200);
                bottom -= Math.Min(.39, (left - 36) / 1200);
            }
            if (row == 1)
            {
                top -= Math.Min(.27, (left - 36) / 1900);
                bottom -= Math.Min(.48, (left - 36) / 1200);
            }
            result[i] = new KeySurface(new Rect(left, top, width, bottom - top), key.Usb == 44 ? 2.0 : 2.75);
        }
        return result;
    }
    KeySurface(Rect face, double radius)
    {
        Face = face;
        Radius = radius;
        X = face.X + face.Width / 2;
        Y = face.Y + face.Height / 2;
        Center = Local(X, Y);
        Outline = CapContour(face, radius);
        Skirt = FullContour(face);
        // The front skirt projects farther than the rear lip in this camera view.
        var baseRect = new Rect(face.Left - 3.35, face.Top - 1.35, face.Width + 6.7, face.Height + 6.15);
        HitArea = new RectangleGeometry(Local(baseRect), 4.1 / Pitch, 4.1 / Pitch);
        HitArea.Freeze();
    }
    // The face ends above the flared side walls. Trace the outside of the
    // moulding down to its lower lip, leaving the bright rear slot on the plate.
    static Geometry FullContour(Rect face)
    {
        double x0 = face.Left, x1 = face.Right, top = face.Top - .28, bottom = face.Bottom + 4.75;
        double left = x0 - 3.25, right = x1 + 3.25;
        var path = new StreamGeometry();
        using (var c = path.Open())
        {
            c.BeginFigure(Local(x0 + 1.75, top), true, true);
            c.LineTo(Local(x1 - 1.75, top), true, true);
            c.BezierTo(Local(x1 + .7, top), Local(right - .45, top + 1.5), Local(right - .38, top + 4.7), true, true);
            c.LineTo(Local(right, bottom - 4), true, true);
            c.QuadraticBezierTo(Local(right, bottom), Local(right - 4.1, bottom), true, true);
            c.LineTo(Local(left + 4.1, bottom), true, true);
            c.QuadraticBezierTo(Local(left, bottom), Local(left, bottom - 4), true, true);
            c.LineTo(Local(left + .38, top + 4.7), true, true);
            c.BezierTo(Local(left + .45, top + 1.5), Local(x0 - .7, top), Local(x0 + 1.75, top), true, true);
        }
        path.Freeze();
        return path;
    }
    // Shallow curves follow the arched ends of the dish. Large keys are flatter.
    static Geometry CapContour(Rect face, double radius)
    {
        var rect = Local(face);
        double l = rect.Left, r = rect.Right, t = rect.Top, b = rect.Bottom;
        double corner = radius / Pitch, bow = (face.Width < 25 ? .54 : .16) / Pitch;
        double lift = face.Width < 25 ? .17 / Pitch : 0;
        var path = new StreamGeometry();
        using (var c = path.Open())
        {
            c.BeginFigure(new Point(l + corner, t + lift), true, true);
            c.QuadraticBezierTo(new Point((l + r) / 2, t - lift), new Point(r - corner, t + lift), true, true);
            c.QuadraticBezierTo(new Point(r, t + lift), new Point(r, t + corner), true, true);
            c.LineTo(new Point(r, b - bow - corner), true, true);
            c.QuadraticBezierTo(new Point(r, b - bow), new Point(r - corner, b - bow * .51), true, true);
            c.QuadraticBezierTo(new Point((l + r) / 2, b + bow * .66), new Point(l + corner, b - bow * .51), true,
                                true);
            c.QuadraticBezierTo(new Point(l, b - bow), new Point(l, b - bow - corner), true, true);
            c.LineTo(new Point(l, t + corner), true, true);
            c.QuadraticBezierTo(new Point(l, t + lift), new Point(l + corner, t + lift), true, true);
        }
        path.Freeze();
        return path;
    }
    internal double SignedDistance(double x, double y)
    {
        double u = Math.Abs(x - X) - Face.Width * .5 + Radius, v = Math.Abs(y - Y) - Face.Height * .5 + Radius;
        return (u > 0 && v > 0 ? Math.Sqrt(u * u + v * v) : Math.Max(u, v)) - Radius;
    }
}

internal sealed class KeyboardPhoto
{
    internal static readonly KeySurface[] Keys3D = KeySurface.Measure();
    const double Scale = 6.48;
    const int Left = 148, Top = 572, Width = 2422, Height = 691, Stride = Width * 4;
    internal static readonly Rect Bounds =
        KeySurface.Local(new Rect(Left / Scale, Top / Scale, Width * 2 / Scale, Height * 2 / Scale));
    // Bake the material and visible light paths once. Only the lamp colours change per frame.
    struct LightPath
    {
        internal byte first, second, energy, spill;
    }
    readonly LightPath[] paths = new LightPath[Width * Height];
    readonly int[] diffuse = new int[Width * Height];
    readonly int[] output = new int[Width * Height];
    readonly int[] table = new int[208 * 256];
    readonly int[] lastReflection = new int[104];
    readonly Color[] last = new Color[104];
    readonly WriteableBitmap frame = new WriteableBitmap(Width, Height, 96, 96, PixelFormats.Bgra32, null);
    bool ready;
    static double Saturate(double a) { return a <= 0 ? 0 : a >= 1 ? 1 : a; }
    static double Fade(double a)
    {
        a = Saturate(a);
        return a * a * (3 - 2 * a);
    }
    static int Level(double a) { return a < 0 ? 0 : a > 255 ? 255 : (int)(a + .5); }
    // The fixed cable is part of the same photo. It projects above the case, so
    // keep its original alpha and let the board camera position it across the header.
    const int CordLeft = 2360, CordWidth = 202, CordHeight = Top + 8;
    internal static readonly Rect CordBounds =
        KeySurface.Local(new Rect(CordLeft / Scale, 0, CordWidth / Scale, CordHeight / Scale));
    internal readonly BitmapSource Cord;
    static byte[] ReadPhoto(out BitmapSource cable)
    {
        using (var file = typeof(KeyboardPhoto).Assembly.GetManifestResourceStream("Apas.png"))
        {
            var photo = BitmapFrame.Create(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (photo.PixelWidth != 5184 || photo.PixelHeight != 1983)
                throw new InvalidDataException("Apas.png");
            var data = new byte[Width * Height * 16];
            var bgra = new FormatConvertedBitmap(photo, PixelFormats.Bgra32, null, 0);
            var lead = new byte[CordWidth * CordHeight * 4];
            bgra.CopyPixels(new Int32Rect(CordLeft, 0, CordWidth, CordHeight), lead, CordWidth * 4, 0);
            cable =
                BitmapSource.Create(CordWidth, CordHeight, 96, 96, PixelFormats.Bgra32, null, lead, CordWidth * 4);
            cable.Freeze();
            bgra.CopyPixels(new Int32Rect(Left, Top, Width * 2, Height * 2), data, Stride * 2, 0);
            return data;
        }
    }
    internal KeyboardPhoto()
    {
        var data = ReadPhoto(out Cord);
        // Index only the neighbouring caps for a small image tile.
        const int tile = 24, cols = (Width + tile - 1) / tile;
        var cells = new List<int>[cols * ((Height + tile - 1) / tile)];
        for (int i = 0; i < cells.Length; i++)
            cells[i] = new List<int>(6);
        for (int i = 0; i < 104; i++)
        {
            var r = Keys3D[i].Face;
            r.Inflate(12, 11);
            for (int y = Math.Max(0, (int)((r.Top * Scale - Top) / (2 * tile)));
                 y < cells.Length / cols && y * tile * 2 + Top < r.Bottom * Scale; y++)
                for (int x = Math.Max(0, (int)((r.Left * Scale - Left) / (2 * tile)));
                     x < cols && x * tile * 2 + Left < r.Right * Scale; x++)
                    cells[y * cols + x].Add(i);
        }
        System.Threading.Tasks.Parallel.For(
            0, Height, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 },
            row =>
            {
                for (int col = 0; col < Width; col++)
                {
                    int pixel = row * Width + col, src = row * Stride * 4 + col * 8;
                    double x = (Left + col * 2 + 1) / Scale, y = (Top + row * 2 + 1) / Scale;
                    var cell = cells[row / tile * cols + col / tile];
                    double nearest = 11, other = 11;
                    int first = -1, second = -1;
                    for (int n = 0; n < cell.Count; n++)
                    {
                        int i = cell[n];
                        double dist = Keys3D[i].SignedDistance(x, y);
                        if (dist < nearest)
                        {
                            second = first;
                            other = nearest;
                            first = i;
                            nearest = dist;
                        }
                        else if (dist < other)
                        {
                            second = i;
                            other = dist;
                        }
                    }
                    int b = 0, g = 0, r = 0, alpha = 0;
                    double legend = 0;
                    for (int s = 0; s < 4; s++)
                    {
                        int at = src + (s >> 1) * Stride * 2 + (s & 1) * 4;
                        int blue = data[at], green = data[at + 1], red = data[at + 2];
                        b += blue;
                        g += green;
                        r += red;
                        alpha += data[at + 3];
                        int lo = Math.Min(blue, Math.Min(green, red)), hi = Math.Max(blue, Math.Max(green, red));
                        // The white cores carry both alphabets. Measuring before downsampling
                        // preserves fine punctuation and the much smaller Cyrillic strokes.
                        legend += Fade((lo + hi - 258) / 113.0);
                    }
                    b >>= 2;
                    g >>= 2;
                    r >>= 2;
                    alpha >>= 2;
                    if (alpha < 250 || (x > 540 && x < 604 && y > 204 && y < 222 && r > g * 1.35) ||
                        (x > 632 && y < 126))
                    {
                        diffuse[pixel] = (alpha << 24) | (r << 16) | (g << 8) | b;
                        continue;
                    }
                    if (first < 0)
                    {
                        int shade = (r + g + b) * 4 / 15;
                        diffuse[pixel] =
                            unchecked((int)0xff000000) | (shade << 16) | ((shade + 1) << 8) | (shade + 3);
                        continue;
                    }
                    double hiC = Math.Max(b, Math.Max(g, r)), loC = Math.Min(b, Math.Min(g, r));
                    double hueSignal = Saturate((hiC - loC - 8) / 232);
                    var key = Keys3D[first];
                    double u = y - key.Face.Top;
                    double core = legend * .25 * Fade((-nearest - .25) / 1.1);
                    // Printed Fn functions are not transmissive.
                    int usb = Keys.All[first].Usb;
                    if ((usb >= 58 && usb <= 69 && u > 10.5) ||
                        ((usb == 45 || usb == 46 || usb >= 73 && usb <= 82) && u > 11.8))
                        core = 0;
                    if ((usb == 81 || usb == 82) && u < 13.5)
                        core = legend * .25;
                    double gray = (hiC + loC) * .5;
                    double energy, spill = 0;
                    if (nearest < 0)
                    {
                        double plastic = usb == 44 ? Math.Max(25, 122 - 4.6 * u) : u < 12 ? 82 : 75;
                        double loss = Fade((hiC - loC - 10) / 79);
                        gray = gray * (1 - loss) + plastic * loss;
                        gray = gray * (1 - core) + 147 * core;
                        // Preserve the photo's real diffusion around the translucent legends.
                        energy = 1.02 * core + .385 * hueSignal * (1 - core);
                        double lip = Fade(1 + nearest / 1.1);
                        if (lip > 0)
                            energy += lip * (.06 + .24 * hueSignal) * Lamp(key, x, y);
                    }
                    else
                    {
                        // Original light is strongest at the rear opening and between the two
                        // shoulders. Dark parts of the skirt occlude even a nearby emitter.
                        double direct = Lamp(key, x, y);
                        double incoming = second >= 0 ? Lamp(Keys3D[second], x, y) : 0;
                        double visible = Fade((11 - nearest) / 5.5);
                        double response =
                            visible * (1.08 * hueSignal + .105 * Math.Max(direct, incoming) * Fade(hiC / 96));
                        gray = (loC + .075 * (hiC - loC)) * (1 - .35 * hueSignal);
                        gray = gray * visible + (r + g + b) * (1 - visible) / 3.0;
                        if (second >= 0)
                        {
                            // Keep light from the next row under the lip of the cap that casts the shadow.
                            double reach = Fade((11 - other) / 4);
                            double w = incoming * reach / (direct + incoming * reach + .0001);
                            spill = response * w;
                        }
                        energy = response - spill;
                    }
                    int baseTone = Level(gray * .80);
                    diffuse[pixel] =
                        unchecked((int)0xff000000) | (baseTone << 16) | ((baseTone + 1) << 8) | (baseTone + 3);
                    paths[pixel] =
                        new LightPath { first = (byte)(first + (nearest < 0 ? 0 : 104)),
                                        second = (byte)(104 + Math.Max(0, second)),
                                        energy = (byte)Level(energy * 220), spill = (byte)Level(spill * 220) };
                }
            });
    }
    // A north-facing emitter under a raised key. Inverse-square attenuation and
    // the angle of incidence on the backplate give a smooth, directional falloff.
    static double Lamp(KeySurface key, double x, double y)
    {
        double dx = x - key.X;
        // The two tall keypad switches sit at the centre of their double-height caps.
        double dy = y - key.Face.Top - (key.Face.Height > 35 ? 19.5 : 4.9);
        double a = 1 / (1 + dx * dx / 190 + dy * dy / 42);
        double rear = dy + 6.7;
        double slot = 1 / (1 + dx * dx / 115 + rear * rear / 6.5);
        double edge = Math.Abs(dx) - key.Face.Width * .5;
        double side = 1 / (1 + edge * edge / 37 + dy * dy / 25);
        return a * Math.Sqrt(a) + slot * slot * 1.7 + side * side * .58;
    }
    // The reference exposure contains two glowing windows and one unlit lens.
    // Reuse both original appearances so all three respond independently of RGB.
    static readonly int[] LensX = { Lens(653.63), Lens(694.67), Lens(735.4) };
    static int Lens(double x) { return (int)((x * Scale - Left) / 2); }
    Locks displayed;
    void ApplyLenses(Locks state)
    {
        const int radius = 16;
        int centreY = (int)((116.74 * Scale - Top) / 2);
        for (int i = 0; i < 3; i++)
        {
            int source = ((int)state & (1 << i)) == 0 ? 2 : Math.Min(i, 1);
            for (int dy = -radius; dy <= radius; dy++)
            {
                int start = (centreY + dy) * Width - radius;
                Array.Copy(diffuse, start + LensX[source], output, start + LensX[i], radius * 2 + 1);
            }
        }
        displayed = state;
    }
    static int Radiance(Color c, int amount)
    {
        return ((c.R * amount / 237) << 20) | ((c.G * amount / 237) << 10) | (c.B * amount / 237);
    }
    internal BitmapSource Shade(Color[] lamps, Locks state = Locks.None, int[] reflections = null)
    {
        bool update = !ready;
        for (int i = 0; i < 104; i++)
        {
            var c = lamps[i];
            int gain = reflections == null || (c.R | c.G | c.B) == 0 ? 100 : reflections[i];
            if (ready && last[i] == c && lastReflection[i] == gain)
                continue;
            last[i] = c;
            lastReflection[i] = gain;
            update = true;
            for (int a = 0; a < 256; a++)
            {
                table[i * 256 + a] = Radiance(c, a);
                table[(104 + i) * 256 + a] = Radiance(c, (a * gain + 50) / 100);
            }
        }
        if (update)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                int body = diffuse[i];
                var path = paths[i];
                if ((path.energy | path.spill) == 0)
                {
                    output[i] = body;
                    continue;
                }
                int light = table[path.first * 256 + path.energy] + table[path.second * 256 + path.spill];
                int r = ((body >> 16) & 255) + (light >> 20), g = ((body >> 8) & 255) + ((light >> 10) & 1023),
                    b = (body & 255) + (light & 1023);
                output[i] = unchecked((int)0xff000000) | (Math.Min(255, r) << 16) | (Math.Min(255, g) << 8) |
                            Math.Min(255, b);
            }
        }
        if (update || state != displayed)
        {
            ApplyLenses(state);
            frame.WritePixels(new Int32Rect(0, 0, Width, Height), output, Stride, 0);
            ready = true;
        }
        return frame;
    }
}
