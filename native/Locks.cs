using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

// Order follows the "1 / A / arrow" indicators above the numeric keypad.
[Flags]
internal enum Locks
{
    None = 0,
    Num = 1,
    Caps = 2,
    Scroll = 4
}

internal static class WindowsLocks
{
    [DllImport("user32.dll", ExactSpelling = true)]
    static extern short GetKeyState(int vk);
    static readonly Func<int, short> Query = GetKeyState;
    internal static Locks Read() { return Sample(Query); }
    internal static Locks Sample(Func<int, short> state)
    {
        // Bit zero is the current toggle. The high bit only describes a held key.
        Locks value = Locks.None;
        if ((state(0x90) & 1) != 0)
            value |= Locks.Num;
        if ((state(0x14) & 1) != 0)
            value |= Locks.Caps;
        if ((state(0x91) & 1) != 0)
            value |= Locks.Scroll;
        return value;
    }
}

internal partial class Editor
{
    Locks lockState;
    // Read Windows flags on the UI dispatcher. No HID session, hooks or key simulation.
    void WatchLocks(Func<Locks> read)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background,
                                        Dispatcher) { Interval = TimeSpan.FromMilliseconds(100) };
        Action refresh = () =>
        {
            if (!IsVisible || WindowState == WindowState.Minimized)
            {
                timer.Stop();
                return;
            }
            SetLocks(read());
            if (!timer.IsEnabled)
                timer.Start();
        };
        timer.Tick += (s, e) => refresh();
        IsVisibleChanged += (s, e) => refresh();
        StateChanged += (s, e) => refresh();
        Activated += (s, e) => refresh();
        Closed += (s, e) => timer.Stop();
    }
    void SetLocks(Locks current)
    {
        if (current == lockState)
            return;
        lockState = current;
        if (board != null)
        {
            board.LockState = current;
            board.InvalidateVisual();
        }
    }
}
