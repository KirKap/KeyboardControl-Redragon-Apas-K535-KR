using System;
using System.Windows;
using System.Windows.Media;

internal sealed partial class Board
{
    // Only transient light pulses and their positions. No key text, timestamps
    // from Windows or input outside this window. Nothing is stored in a profile.
    internal sealed class Reactions
    {
        struct PulseEvent
        {
            internal int Source;
            internal double Time, Hue;
        }
        readonly PulseEvent[] pulses = new PulseEvent[48];
        readonly double[] accumulated = new double[104];
        int count, mode, sequence;
        public void Clear()
        {
            count = 0;
            Array.Clear(pulses, 0, pulses.Length);
            Array.Clear(accumulated, 0, accumulated.Length);
        }
        internal void Select(int id)
        {
            if (mode == id)
                return;
            Clear();
            mode = id;
        }
        internal void Strike(int id, int key, double time)
        {
            Select(id);
            if (!Effects.Reactive(id) || key < 0 || key >= 104)
                return;
            double hue = .005 + ((sequence++ * .61803399 + key * .137) % 1);
            if (mode == 14)
            {
                accumulated[key] = hue;
                return;
            }
            if (count == pulses.Length)
            {
                count--;
                Array.Copy(pulses, 1, pulses, 0, count);
            }
            pulses[count++] = new PulseEvent { Source = key, Time = time, Hue = hue };
        }
        internal void Prepare(int id, double time)
        {
            Select(id);
            if (count == 0)
                return;
            int expired = 0;
            while (expired < count && time - pulses[expired].Time > 7)
                expired++;
            if (expired != 0)
            {
                count -= expired;
                Array.Copy(pulses, expired, pulses, 0, count);
                Array.Clear(pulses, count, expired);
            }
        }
        static double Fade(double t) { return t <= 0 ? 1 : t >= 1 ? 0 : 1 - t * t * (3 - 2 * t); }
        static double Wave(double at, double distance)
        {
            double delta = at - distance;
            return delta < 0 ? Fade(-delta / .85) : Fade(delta / 2.45);
        }
        // A ray crosses physical key widths, including staggered rows, Space
        // and the two tall keypad keys. Empty gaps still cost travel time.
        static double Axis(double displacement, double size)
        {
            return Fade(Math.Max(0, displacement - size * .5 + .22) / .47);
        }
        internal static double Rate(Light light) { return .64 + (5 - light.Speed) * .20; }
        internal Color At(Light light, int n, double now)
        {
            double brightness = light.Brightness * .2;
            if (brightness == 0 || (!light.Multi && light.Color == "#000000"))
                return Colors.Black;
            if (mode == 14)
                return accumulated[n] == 0 ? Colors.Black
                                           : Dim(light.Multi ? Hue(accumulated[n]) : Rgb(light.Color), brightness);
            double scale = Rate(light);
            double red = 0, green = 0, blue = 0;
            var pos = Center(n);
            var bounds = Keys.All[n].Bounds;
            for (int j = 0; j < count; j++)
            {
                var hit = pulses[j];
                double age = (now - hit.Time) * scale;
                if (age < 0 || age > 4.4)
                    continue;
                var origin = Center(hit.Source);
                double dx = Math.Abs(pos.X - origin.X), dy = Math.Abs(pos.Y - origin.Y);
                // Travel to the first part of a wide key touched by the pulse.
                double x = Math.Max(0, dx - (bounds.Width - 1) * .5);
                double y = Math.Max(0, dy - (bounds.Height - 1) * .5);
                double distance = Math.Sqrt(x * x + y * y);
                double row = Axis(dy, bounds.Height);
                double radius = age * 10.5;
                double energy = 0, hue = hit.Hue;
                switch (mode)
                {
                case 7:
                    if (n == hit.Source)
                        energy = Fade(age / 1.65);
                    break;
                case Effects.Ripple:
                    energy = Wave(radius, distance);
                    hue += distance * .084;
                    break;
                case 9:
                    energy = row * Wave(radius, x);
                    break;
                }
                if (energy <= 0)
                    continue;
                energy *= 1 - .35 * Math.Min(1, distance / 22);
                Color col = light.Multi ? Hue(hue) : Rgb(light.Color);
                red = Math.Max(red, col.R * energy);
                green = Math.Max(green, col.G * energy);
                blue = Math.Max(blue, col.B * energy);
            }
            return Color.FromRgb((byte)(red * brightness), (byte)(green * brightness), (byte)(blue * brightness));
        }
    }

    internal Reactions Ripples = new Reactions();
    readonly Reactions sample = new Reactions();
    double nextSampleAt;
    int sampleStep;
    double LightClock
    {
        get {
            return PreviewTime >= 0 ? PreviewTime : Motion ? AnimationTime : 0;
        }
    }
    Reactions Live
    {
        get {
            return Audition == null ? Ripples : sample;
        }
    }

    // Trigger only the preview layer. The board clock stops on pause and while
    // hidden. After a slow frame start one pulse, never a burst of missed ones.
    void PreviewStrike(double now)
    {
        int id = Audition.Mode;
        double interval;
        char key = 'G';
        switch (id)
        {
        case 14:
            // Accumulation never fades. Build up a row, then start it over.
            const string row = "GHJKL";
            if (sampleStep == 0)
                sample.Clear();
            key = row[sampleStep];
            sampleStep = (sampleStep + 1) % row.Length;
            interval = sampleStep == 0 ? 1.0 : .38;
            break;
        case 7:
            interval = 1.8;
            break;
        default:
            // Let the wave reach the number pad before launching the next one.
            interval = 2.0;
            break;
        }
        sample.Strike(id, Keys.All.FindIndex(k => k.Vk == key), now);
        nextSampleAt = now + interval / Reactions.Rate(Audition);
    }

    Reactions PrepareReactions(int mode, double now)
    {
        var reaction = Live;
        reaction.Prepare(mode, now);
        if (Audition != null && Effects.Reactive(mode) && Motion && Play && now >= nextSampleAt)
            PreviewStrike(now);
        return reaction;
    }

    internal void TryEffect(Light effect)
    {
        Audition = effect;
        sample.Clear();
        sampleStep = 0;
        if (effect != null && Effects.Reactive(effect.Mode))
            PreviewStrike(LightClock);
        InvalidateVisual();
    }
    internal void Strike(int n)
    {
        if (!Play || !Effects.Reactive(Shown.Mode))
            return;
        if (!Motion && Shown.Mode != 14)
            Live.Clear();
        Live.Strike(Shown.Mode, n, LightClock);
        InvalidateVisual();
    }
    internal void ClearLight()
    {
        Ripples.Clear();
        sample.Clear();
        InvalidateVisual();
    }
}
