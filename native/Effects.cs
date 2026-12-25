using System.Linq;

internal static class Effects
{
    internal const int Ripple = 8;
    internal static readonly int[] All = Enumerable.Range(1, 16).Concat(new[] { 18, 20 }).ToArray();
    internal static readonly int[][] Groups = { All, All.Where(Reactive).ToArray() };
    internal static bool Onboard(int id) { return All.Contains(id); }
    internal static bool Steady(int id) { return id == 6; }
    internal static bool RainbowOnly(int id) { return id == 11 || id == 12 || id == 18; }
    internal static bool Directional(int id) { return id == 1 || id == 2; }
    internal static bool Reactive(int id) { return id == 7 || id == Ripple || id == 9 || id == 14; }
}
internal partial class Editor
{
    static string EffectName(int id) { return Modes[System.Array.IndexOf(Effects.All, id)]; }
}
