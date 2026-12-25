using System;

internal sealed partial class Board
{
    static double Frac(double x) { return x - Math.Floor(x); }
    static double Seed(int key, int cycle = 0)
    {
        // Stable procedural noise. Scrubbing the preview always reproduces a frame.
        unchecked
        {
            uint s = (uint)(key + 19) * 2654435761u + (uint)(cycle + 5) * 2246822519u;
            s = (s ^ (s >> 16)) * 3266489917u;
            s = (s ^ (s >> 13)) * 668265263u;
            return (s ^ (s >> 16)) / 4294967296.0;
        }
    }
    static double Band(double x, double width)
    {
        double a = Math.Abs(x) / width;
        return a >= 1 ? 0 : 1 - a * a * (3 - 2 * a);
    }
}
