using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;
internal partial class Editor
{

    static string T(string ru, string en) { return L.Pick(ru, en); }
    internal Grid root = new Grid();
    Grid page;
    Border panel;
    Board board;
    double lightingTimeAtRedraw;
    readonly Board.Reactions ripples = new Board.Reactions();
    TextBlock saved;
    int tab, sel = -1, macro = -1, step = -1;
    readonly bool test;
    bool busy;
    internal readonly StartupRegistration startup;
    DispatcherTimer saver = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
    internal Editor(Settings data, bool testing = false, bool simulation = false)
    {
        test = testing;
        cfg = data;
        L.English = data.English;
        if (simulation)
            Simulate(true);
        startup = StartupRegistration.ForProgram(test);
        Title = Program.WindowCaption;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 15;
        InitializePlacement();
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Content = new Workspace(root);
        saver.Tick += (s, e) => SaveNow();
        SourceInitialized += (s, e) =>
        {
            DarkTitle(this);
            SetClientBackground();
            if (!test)
                AttachPreview();
        };
        PreviewKeyDown += (s, e) =>
        {
            if (busy)
                return;
            if (recording)
            {
                Record(e, true);
                return;
            }
            if (e.Key == Key.Escape && tab == 1 && choosingMode)
            {
                RefreshPanel();
                e.Handled = true;
            }
            if (e.Key == Key.Escape && tab == 0 && sel >= 0)
            {
                Choose(-1, false);
                e.Handled = true;
            }
            if (tab == 1 && Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.Z || e.Key == Key.Y) &&
                !(Keyboard.FocusedElement is TextBox))
            {
                Undo(e.Key == Key.Z);
                e.Handled = true;
            }
        };
        PreviewKeyUp += (s, e) =>
        {
            if (recording)
                Record(e, false);
        };
        Deactivated += (s, e) =>
        {
            if (board != null)
            {
                board.ClearKeys();
                board.ClearLight();
            }
            if (recording)
                EndRecording();
        };
        Closing += OnEditorClosing;
        Closed += OnEditorClosed;
        Draw();
        if (!test)
            WatchLocks(WindowsLocks.Read);
        Loaded += (s, e) =>
        {
            if (!test && Store.Notice != "")
                Error(Store.Notice == "bak" ? T("Загружена предыдущая копия настроек.", "Previous settings restored.")
                                            : T("Ошибка чтения настроек. Исходный файл сохранён.",
                                                "Cannot read settings. The original was retained."));
        };
    }
    bool SaveNow()
    {
        saver.Stop();
        if (test)
            return true;
        try
        {
            Store.Save(cfg);
            if (saved != null)
                saved.Text = T("Сохранено на диске", "Saved locally");
            return true;
        }
        catch (Exception e)
        {
            if (saved != null)
                saved.Text = T("Ошибка сохранения", "Save failed");
            if (!sessionEnding)
                Error(e.Message);
            return false;
        }
    }
    void Dirty()
    {
        if (armed)
            Disarm();
        QueueProfile();
#if CHECKS
        if (test && movieFile != null)
        {
            Store.Save(cfg);
            if (saved != null)
                saved.Text = T("Сохранено на диске", "Saved locally");
            return;
        }
#endif
        if (saved != null)
            saved.Text = T("Сохранение…", "Saving…");
        saver.Stop();
        if (!test)
            saver.Start();
    }
    void Changed()
    {
        Dirty();
        Draw();
    }
    internal static Grid Rows(params double[] sizes)
    {
        var g = new Grid();
        foreach (double n in sizes)
            g.RowDefinitions.Add(new RowDefinition { Height = n == 0  ? GridLength.Auto
                                                              : n < 0 ? new GridLength(-n, GridUnitType.Star)
                                                                      : new GridLength(n) });
        return g;
    }
    static Grid Cols(params double[] sizes)
    {
        var g = new Grid();
        foreach (double n in sizes)
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = n == 0  ? GridLength.Auto
                                                                   : n < 0 ? new GridLength(-n, GridUnitType.Star)
                                                                           : new GridLength(n) });
        return g;
    }
    static void Add(Grid g, UIElement child, int r = 0, int c = 0)
    {
        Grid.SetRow(child, r);
        Grid.SetColumn(child, c);
        g.Children.Add(child);
    }
    Border Card(UIElement content, int pad = 19) { return Box(content, surface, pad, 14, line); }
    TextBlock Head(string s) { return Text(s, 19, ink, true); }
    Button Option(string caption, bool selected, Action act)
    {
        var b = Btn(caption, act, selected ? "sel" : "flat", 36);
        b.Foreground = selected ? signal : ink;
        b.HorizontalContentAlignment = HorizontalAlignment.Left;
        return b;
    }
    Button Menu(string caption, string[] names, Action<int> pick, double width = double.NaN)
    {
        Button b = null;
        b = Btn(Pair(Text(caption, 14), Gap(Icon("\uE70D", muted, 12), 12)),
                () =>
                {
                    var s = Stack();
                    var pop = new Popup { PlacementTarget = b, Placement = PlacementMode.Bottom, StaysOpen = false,
                                          AllowsTransparency = true, VerticalOffset = 4 };
                    for (int i = 0; i < names.Length; i++)
                    {
                        int n = i;
                        var item = Option(names[n], names[n] == caption,
                                          () =>
                                          {
                                              pop.IsOpen = false;
                                              pick(n);
                                          });
                        s.Children.Add(item);
                    }
                    var sc = Scroll(s);
                    sc.MaxHeight = 326;
                    var border = Box(sc, surface, 5, 9, line);
                    border.MinWidth = Math.Max(b.ActualWidth, 170);
                    border.MaxWidth = 450;
                    border.Resources["Hover"] = Resources["Hover"];
                    border.Resources["Focus"] = signal;
                    border.Resources[typeof(ScrollBar)] = Resources[typeof(ScrollBar)];
#if CHECKS
                    if (test && previewMenu != null)
                    {
                        previewMenu(b, border);
                        return;
                    }
#endif
                    pop.Child = border;
                    pop.Opened += (o, a) => s.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                    pop.IsOpen = true;
                    border.PreviewKeyDown += (o, a) =>
                    {
                        if (a.Key == Key.Escape)
                        {
                            a.Handled = true;
                            pop.IsOpen = false;
                            b.Focus();
                        }
                        else if (a.Key == Key.Down || a.Key == Key.Up)
                        {
                            ((UIElement)a.OriginalSource)
                                .MoveFocus(new TraversalRequest(a.Key == Key.Down
                                                                    ? FocusNavigationDirection.Next
                                                                    : FocusNavigationDirection.Previous));
                            a.Handled = true;
                        }
                    };
                },
                "edge");
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.Width = width;
        return b;
    }
    void Navigate(int n)
    {
        if (recording)
            EndRecording();
        tab = n;
        sel = -1;
        pickSet.Clear();
        Draw();
    }
    internal void Draw()
    {
        choosingMode = false;
        L.English = cfg.English;
        Palette();
        if (board != null)
            lightingTimeAtRedraw = board.AnimationTime;
        root.Children.Clear();
        board = null;
        panel = null;
        var layout = Rows(72, -1, 76);
        root.Children.Add(layout);
        root.Background = bg;
        var tabs = Row();
        var names = T("Клавиши|Подсветка|Макросы|Профили|Устройство|Настройки",
                      "Keys|Lighting|Macros|Profiles|Device|Settings")
                        .Split('|');
        var symbols = new[] { "\uE765", "\uE706", "\uE8AB", "\uE8B7", "\uE88E", "\uE713" };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i;
            var c = tab == n ? signal : muted;
            var b = Btn(Row(Gap(Icon(symbols[n], c, 17), 0, 0, 8), Text(names[n], 15, c, true)),
                        () => Navigate(n), "flat", 48);
            tabs.Children.Add(new Border { BorderBrush = n == tab ? signal : clear,
                                           BorderThickness = new Thickness(0, 0, 0, 2), Child = b,
                                           VerticalAlignment = VerticalAlignment.Center });
        }
        var status = Btn(Row(Gap(Icon("\uE88E", wire != null ? signal : muted, 16), 0, -1, 7, 1),
                             Text(wire is ApasHid ? "USB" : ConnectionName(), 14, wire != null ? signal : muted)),
                         () => Navigate(4), "flat");
        status.Padding = new Thickness(10, 0, 10, 0);
        var tools = Row(status,
                        Glyph(cfg.Dark ? "\uE706" : "\uE708", T("Сменить тему", "Toggle theme"), () =>
                        {
                            cfg.Dark = !cfg.Dark;
                            Changed();
                        }),
                        Glyph("\uE790", T("Цвет интерфейса", "Accent colour"), () => Navigate(5)));
        ((TextBlock)((Button)tools.Children[2]).Content).Foreground = signal;
        var head = Box(Pair(tabs, tools), surface, 0, 0, line);
        head.Padding = new Thickness(21, 0, 20, 0);
        head.BorderThickness = new Thickness(0, 0, 0, 1);
        Add(layout, head);
        page = Rows(-1);
        Add(layout, Gap(page, 24, 16, 24, 16), 1);
        var select = Menu(P.Name, cfg.Profiles.Select(x => x.Name).ToArray(), Activate, 215);
        saved =
            Text(saver.IsEnabled ? T("Сохранение…", "Saving…") : T("Сохранено на диске", "Saved locally"), 14, muted);
        var write = WithIcon("\uE74E",
                             wire is SimWire ? T("Записать в имитатор", "Write to simulator")
                                             : T("Записать в клавиатуру", "Write to keyboard"),
                             WriteDialog, "main");
        var footer = Pair(Row(select, Gap(Glyph("\uE710", T("Создать профиль", "New profile"), NewProfile), 5, 0, 16),
                              Text(T("Слот ", "Slot ") + "P" + (P.Slot + 1), 14, muted, true)),
                          automatic ? Row(Gap(saved, 0, 0, 20), Text(T("Автозапись", "Auto-sync"), 14, signal, true))
                                    : Row(Gap(saved, 0, 0, 20), write));
        var foot = Box(footer, surface, 0, 0, line);
        foot.Padding = new Thickness(27, 0, 28, 0);
        foot.BorderThickness = new Thickness(0, 1, 0, 0);
        Add(layout, foot, 2);
        UIElement current;
        switch (tab)
        {
        case 0:
        case 1:
            current = Work();
            break;
        case 2:
            current = MacroTab();
            break;
        case 3:
            current = Profiles();
            break;
        case 4:
            current = Device();
            break;
        default:
            current = Prefs();
            break;
        }
        Add(page, current);
    }
    FrameworkElement Work()
    {
        bool lighting = tab == 1;
        // The overview is the same physical surface on both tabs, including the effect browser.
        var content = Rows(-1, 146);
        board = new Board { Ripples = ripples,   AnimationTime = lightingTimeAtRedraw,
                            Profile = P,         LockState = lockState,
                            Lighting = lighting, Selection = pickSet,
                            Pick = Choose,       Motion = cfg.Motion && SystemParameters.ClientAreaAnimation,
                            Play = playing,      Accent = Hex(cfg.Accent) };
        board.Zoom(sel, false);
        var stage = Rows(38, -1);
        var tile = new Rect(0, 0, 22, 22);
        var dots = new DrawingBrush(new GeometryDrawing(line, null, new RectangleGeometry(new Rect(5, 6, 1.5, 1.5))))
        {
            ViewboxUnits = BrushMappingMode.Absolute, Viewbox = tile,
            ViewportUnits = BrushMappingMode.Absolute, Viewport = tile, TileMode = TileMode.Tile, Opacity = .8
        };
        dots.Freeze();
        var src = ((SolidColorBrush)muted).Color;
        var glow = new RadialGradientBrush {
            Center = new Point(.5, .55), GradientOrigin = new Point(.5, .55), RadiusX = .57, RadiusY = .57
        };
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(36, src.R, src.G, src.B), 0));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(24, src.R, src.G, src.B), .62));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, src.R, src.G, src.B), 1));
        glow.Freeze();
        var frame = new Grid();
        var radius = new CornerRadius(13);
        frame.Children.Add(new Border { Background = glow, CornerRadius = radius, IsHitTestVisible = false });
        frame.Children.Add(new Border { Background = dots, CornerRadius = radius, IsHitTestVisible = false });
        stage.Margin = new Thickness(16);
        frame.Children.Add(stage);
        var back = WithIcon("\uE72B", T("Вся клавиатура", "Full keyboard"), () => Choose(-1, false), "edge");
        boardTitle = Head("");
        var label = Row(back, Gap(boardTitle, 17));
        label.Visibility = sel >= 0 ? Visibility.Visible : Visibility.Collapsed;
        selectionLabel = label;
        StackPanel extra;
        if (lighting)
        {
            effectTabs = Row();
            effectTabs.HorizontalAlignment = HorizontalAlignment.Left;
            Button pause = null;
            pause = Glyph(playing ? "\uE769" : "\uE768", T("Пауза / продолжить", "Pause / play"),
                          () =>
                          {
                              playing = !playing;
                              board.Pause(playing);
                              if (!choosingMode && Effects.Reactive(P.Light.Mode))
                                  RefreshPanel();
                              pause.Content = Icon(playing ? "\uE769" : "\uE768", muted);
                          });
            extra = Row(WithIcon("\uE8B5", T("Импорт", "Import"), ImportEffect, "flat"),
                        WithIcon("\uE74E", T("Экспорт", "Export"), ExportEffect, "flat"), Gap(pause, 10),
                        Glyph("\uE7A7", T("Отменить", "Undo"), () => Undo(true)),
                        Glyph("\uE7A6", T("Повторить", "Redo"), () => Undo(false)));
        }
        else
            extra = Row(Gap(Text("104 " + T("клавиши", "keys"), 14, muted), 0, 0, 17),
                        changedCount = Text(T("Изменено   ", "Changed   ") + P.Map.Count, 14, signal, true));
        var stageHeader = Pair(lighting ? effectTabs : label, extra);
        Grid.SetRowSpan(board, 2);
        Add(stage, Gap(board, 0, 42 - Board.Header));
        Add(stage, stageHeader);
        Add(content, Card(frame, 0));
        panel = Card(null, 16);
        if (lighting)
            panel.Padding = new Thickness(16, 5, 16, 5);
        Add(content, Gap(panel, 0, 12), 1);
        RefreshPanel();
        return content;
    }
    TextBlock boardTitle, changedCount;
    StackPanel selectionLabel;
    void RefreshPanel()
    {
        if (tab == 0)
        {
            boardTitle.Text = sel < 0 ? "" : Keys.All[sel].ToString();
            selectionLabel.Visibility = sel >= 0 ? Visibility.Visible : Visibility.Collapsed;
            panel.Child = KeyPanel();
        }
        else
            panel.Child = ColorPanel();
    }
    internal void Choose(int n, bool drag)
    {
        if (tab == 0)
        {
            sel = n;
            board.Zoom(n);
            RefreshPanel();
            return;
        }
        if (n >= 0 && Effects.Reactive(P.Light.Mode))
        {
            board.Strike(n);
            return;
        }
        if (n < 0 || P.Light.Mode != 20)
            return;
        if (!drag && (Keyboard.Modifiers & ModifierKeys.Control) == 0)
            pickSet.Clear();
        if (!drag && pickSet.Contains(n))
            pickSet.Remove(n);
        else
            pickSet.Add(n);
        board.InvalidateVisual();
        RefreshPanel();
    }
}
