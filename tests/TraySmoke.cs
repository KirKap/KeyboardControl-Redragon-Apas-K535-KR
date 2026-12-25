using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

using System.Windows.Interop;

using System.Windows.Threading;

// Opt-in test against the desktop shell. No registry writes, config access or HID.
internal sealed partial class TrayIcon
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetMenuString(IntPtr menu, int id, StringBuilder text, int count, int flags);
    [DllImport("user32.dll")]
    static extern bool EndMenu();
    const int LeftDown = 0x201, LeftUp = 0x202, Select = 0x400;
    async Task SendTrayEvents(params int[] codes)
    {
        foreach (int code in codes)
            if (!PostMessage(data.Window, Callback, IntPtr.Zero, new IntPtr((data.Id << 16) | code)))
                throw new Exception("Could not queue tray event " + code);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }
    internal Task DoubleClick()
    {
        return SendTrayEvents(LeftDown, LeftUp, Select, LeftDoubleClick, LeftUp, Select);
    }
    internal async Task CheckMenu()
    {
        TraySmoke.Check(displayed && !disposed, "registered with Explorer");
        TraySmoke.Check(data.Tip == "Настройка клавиатуры" &&
                            (data.Flags & (TipFlag | ShowTipFlag)) == (TipFlag | ShowTipFlag),
                        "native tooltip with the window title");
        var commands = new List<string>();
        HwndSourceHook watch = delegate(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x0117) // WM_INITMENUPOPUP
            {
                foreach (int id in new[] { 1, 2, 3 })
                {
                    var buf = new StringBuilder(64);
                    GetMenuString(w, id, buf, buf.Capacity, 0);
                    commands.Add(buf.ToString());
                }
                EndMenu();
                PostMessage(hwnd, 0x001F, IntPtr.Zero, IntPtr.Zero);
            }
            return IntPtr.Zero;
        };
        source.AddHook(watch);
        try
        {
            await SendTrayEvents(LeftDown, LeftUp, Select);
            TraySmoke.Check(!menuOpen && commands.Count == 0, "single left-click never opens the menu");
            foreach (int[] events in new[] { new[] { RightUp, ContextMenu }, new[] { KeySelect } })
            {
                commands.Clear();
                await SendTrayEvents(events);
                string expected = L.English ? "Open window|Settings|Exit" : "Открыть окно|Настройки|Выход";
                TraySmoke.Check(!menuOpen && string.Join("|", commands) == expected,
                                "single menu for " + events[0] + " [" + string.Join("|", commands) + "]");
            }
        }
        finally
        {
            source.RemoveHook(watch);
        }
    }
}

internal partial class Editor
{
    // Real HWNDs, hidden from the taskbar and fully transparent. All config
    // changes are restricted to the in-memory settings of these test windows.
    static Editor PlacementWindow(Settings data)
    {
        // WPF requires ShowActivated for the first Show of a maximized window.
        return new Editor(data, true) { ShowInTaskbar = false,
                                        ShowActivated = data.Placement != null && data.Placement.Maximized,
                                        WindowStyle = WindowStyle.None,
                                        AllowsTransparency = true,
                                        Opacity = 0,
                                        IsHitTestVisible = false };
    }
    static bool SamePosition(Rect a, Rect b)
    {
        return Math.Abs(a.Left - b.Left) < 2 && Math.Abs(a.Top - b.Top) < 2 && Math.Abs(a.Width - b.Width) < 2 &&
               Math.Abs(a.Height - b.Height) < 2;
    }
    void LivePicker()
    {
        foreach (bool compact in new[] { false, true })
        {
            string value = null;
            previewPanel = w =>
            {
                w.Owner = this;
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = w.Top = -30000;
                w.Opacity = 0;
                w.ShowActivated = false;
                if (compact)
                    FitPicker(w, 760, 450);
                w.ContentRendered += (s, e) =>
                {
                    try
                    {
                        var buttons = Children<Button>(w).ToArray();
                        var ok = buttons.Single(b => b.IsDefault);
                        var view = (FrameworkElement)w.Content;
                        TraySmoke.Check(w.ActualWidth <= (compact ? 760 : 840) &&
                                            w.ActualHeight <= (compact ? 450 : 566) && view.ActualHeight > 300 &&
                                            buttons.Count(b => b.Tag != null) == 24 &&
                                            buttons.All(b => b.ActualHeight >= 32 &&
                                                             b.TranslatePoint(new Point(), w).Y + b.ActualHeight <=
                                                                 w.ActualHeight),
                                        "colour picker fits " + w.RenderSize);
                        var mint = buttons.Single(b => b.Tag as string == "#67EDAC");
                        mint.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        var rgb = Children<TextBox>(view).ToDictionary(x => (string)x.Tag);
                        rgb["R"].Text = "255";
                        rgb["G"].Text = rgb["B"].Text = "22";
                        view.UpdateLayout();
                        var label = Children<TextBlock>(view).Single(b => b.Name == "ChosenColorName");
                        var code = Children<TextBlock>(view).Single(b => b.Name == "ChosenColorCode");
                        TraySmoke.Check(label.Text == "≈ Красный" && code.Text == "#FF1616" &&
                                        label.IsVisible && code.IsVisible && label.ActualWidth > 0 &&
                                        label.TranslatePoint(new Point(), view).Y < code.TranslatePoint(new Point(), view).Y,
                                        "live approximate label and exact HEX");
                        if (compact)
                            buttons.Single(b => b.Content as string == "Отмена")
                                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        else
                            ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    finally
                    {
                        if (w.IsVisible)
                            w.Close();
                    }
                };
                return w.ShowDialog() == true;
            };
            try
            {
                PickColour("#FF5666", c => value = c, compact);
            }
            finally
            {
                previewPanel = null;
            }
            TraySmoke.Check(value == (compact ? null : "#FF1616"), "modal picker result");
        }
    }
    async Task LiveHover()
    {
        // One routed MouseEnter, then no pointer, click or key input at all.
        Navigate(1);
        SetEffect(6);
        P.Light.Speed = 0;
        P.Light.Multi = false;
        board.Motion = true;
        BrowseEffects(1);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var button = Children<Button>(panel).Single(b => (b.Content as string) == EffectName(Effects.Ripple));
        var g = Keys.All.FindIndex(k => k.Name == "G");
        button.RaiseEvent(
            new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,
                                                    0) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent });
        int waves = 0;
        bool previous = false;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (waves < 3 && watch.Elapsed.TotalSeconds < 8)
        {
            await Task.Delay(20);
            bool lit = board.HoverLamp(g) != System.Windows.Media.Colors.Black;
            if (lit && !previous)
                waves++;
            previous = lit;
        }
        TraySmoke.Check(waves == 3 && board.Audition != null && P.Light.Mode == 6,
                        "three waves on stationary hover " + waves);
        button.RaiseEvent(
            new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,
                                                    0) { RoutedEvent = System.Windows.Input.Mouse.MouseLeaveEvent });
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(board.Audition == null && board.HoverLamp(g) == Board.Preview(P.Light, g, 0),
                        "mouse leave restores steady light");
    }
    internal static async Task LiveResize()
    {
        // A native window with normal chrome on the desktop, off screen.
        var w =
            new Editor(new Settings { Motion = false }, true) { WindowStartupLocation = WindowStartupLocation.Manual,
                                                                ShowInTaskbar = false,
                                                                ShowActivated = false,
                                                                Opacity = 0,
                                                                Left = -30000,
                                                                Top = -30000 };
        try
        {
            w.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            w.LivePicker();
            await w.LiveHover();
            for (int tab = 0; tab < 6; tab++)
            {
                w.Navigate(tab);
                if (tab == 1)
                    w.BrowseEffects(1);
                var currentBoard = w.board;
                foreach (Size size in new[] { new Size(870, 594), new Size(1635, 877), new Size(971, 1063),
                                              new Size(2030, 673), new Size(1239, 723), new Size(877, 599) })
                {
                    w.Width = size.Width;
                    w.Height = size.Height;
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    w.CheckViewport();
                    TraySmoke.Check(w.board == currentBoard && (tab != 1 || w.choosingMode),
                                    "native resize tab " + tab + " at " + ((Workspace)w.Content).RenderSize);
                }
            }
            w.Navigate(1);
            w.SetEffect(Effects.Ripple);
            w.WindowState = WindowState.Maximized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            w.CheckViewport();
            w.WindowState = WindowState.Normal;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            w.CheckViewport();
            TraySmoke.Check(w.P.Light.Mode == Effects.Ripple, "maximize and restore preserves preview");
        }
        finally
        {
            w.Close();
        }
    }
    internal static async Task CheckPlacement()
    {
        var data = new Settings();
        var work = SystemParameters.WorkArea;
        var initial = PlacementWindow(data);
        initial.WindowStartupLocation = WindowStartupLocation.Manual;
        initial.Width = Math.Min(1176, work.Width);
        initial.Height = Math.Min(846, work.Height);
        initial.Left = work.Left + Math.Min(117, work.Width - initial.Width);
        initial.Top = work.Top + Math.Min(78, work.Height - initial.Height);
        initial.Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

        Rect expected = new Rect(initial.Left, initial.Top, initial.ActualWidth, initial.ActualHeight);
        initial.Close();
        TraySmoke.Check(data.Placement != null && !data.Placement.Maximized, "remember on ordinary close");

        data = Store.Copy(data);
        data.Tray = data.StartHidden = true;
        var reopened = PlacementWindow(data);
        reopened.Start(false);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(SamePosition(expected, reopened.RestoreBounds), "restore size and coordinates on next start");
        reopened.WindowState = WindowState.Maximized;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        reopened.Close();
        TraySmoke.Check(!reopened.IsVisible && data.Placement.Maximized, "remember maximized when hiding to tray");
        var saved = Store.Copy(data.Placement);
        reopened.TrayCommand(TrayIcon.Command.Exit);
        TraySmoke.Check(Store.Json(data.Placement) == Store.Json(saved), "exit from tray preserves normal bounds");

        var hidden = PlacementWindow(data);
        hidden.Start(true);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(!hidden.IsVisible, "maximized preference respects silent login");
        hidden.TrayCommand(TrayIcon.Command.Exit);
        TraySmoke.Check(Store.Json(data.Placement) == Store.Json(saved), "tray-only session keeps placement");

        data.Tray = false;
        var maximized = PlacementWindow(data);
        maximized.Start(false);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(maximized.WindowState == WindowState.Maximized &&
                            SamePosition(maximized.RestoreBounds, expected),
                        "maximized restart preserves restore bounds");
        maximized.WindowState = WindowState.Normal;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        maximized.WindowState = WindowState.Minimized;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        maximized.Close();
        var normal = PlacementWindow(data);
        TraySmoke.Check(normal.WindowState == WindowState.Normal &&
                            SamePosition(new Rect(normal.Left, normal.Top, normal.Width, normal.Height), expected),
                        "closing minimized restores normal window, not taskbar coordinates");
        normal.Close();
    }

    internal async Task CheckTray(bool login, bool hidden, bool closeToTray)
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = Top = -30000;
        ShowInTaskbar = ShowActivated = false;
        Opacity = 0;
        IsHitTestVisible = false;
        int visible = 0;
        IsVisibleChanged += (s, e) =>
        {
            if (IsVisible)
                visible++;
        };
        Start(login);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(wire == null && !startup.Enabled(), "no device or registry needed");
        TraySmoke.Check(IsVisible != hidden && visible == (hidden ? 0 : 1), "launch window state");
        if (hidden && closeToTray)
        {
            await tray.CheckMenu();
            cfg.English = true;
            Draw();
            await tray.CheckMenu();
            cfg.English = false;
            Draw();
            await tray.CheckMenu();
            TraySmoke.Check(!IsVisible && visible == 0, "single left-click and dismissed menu leave the editor hidden");
            await tray.DoubleClick();
            TraySmoke.Check(IsVisible && visible == 1 && tab == 0, "double-click opens the hidden editor");
            WindowState = WindowState.Minimized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await tray.DoubleClick();
            TraySmoke.Check(IsVisible && WindowState == WindowState.Normal, "double-click restores a minimized editor");
            Close();
            TraySmoke.Check(!IsVisible && !closed, "editor hidden again");
            TrayCommand(TrayIcon.Command.Preferences);
            TraySmoke.Check(IsVisible && tab == 5, "tray opens preferences");
            busy = true;
            Close();
            TraySmoke.Check(IsVisible && !closed && !CanAct(), "write guard");
            busy = false;
        }
        TrayCommand(TrayIcon.Command.Open);
        TraySmoke.Check(IsVisible && !closed, "open editor");
        Close();
        TraySmoke.Check(!IsVisible && closed != closeToTray, "X follows close option");
        if (closeToTray)
        {
            var originalTab = tab;
            await tray.DoubleClick();
            TraySmoke.Check(IsVisible && !closed && tab == originalTab, "double-click restores the same tab");
            Close();
            TrayCommand(TrayIcon.Command.Exit);
        }
        TraySmoke.Check(closed && !tray.Ensure(), "exit removes shell icon");
    }
}
internal static class TraySmoke
{
    internal static void Check(bool ok, string message)
    {
        if (!ok)
            throw new Exception("Failed: " + message);
        Console.WriteLine("PASS " + message);
    }
    [STAThread]
    public static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (s, e) =>
        {
            try
            {
                await Editor.LiveResize();
                await Editor.CheckPlacement();
                foreach (bool login in new[] { true, false })
                    foreach (bool hidden in new[] { true, false })
                        foreach (bool close in new[] { true, false })
                        {
                            var cfg = new Settings { StartHidden = hidden, Tray = close };
                            var window = new Editor(cfg, true);
                            app.MainWindow = window;
                            await window.CheckTray(login, login && hidden, cfg.Tray);
                        }
                app.Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                app.Shutdown(1);
            }
        };
        return app.Run();
    }
}
