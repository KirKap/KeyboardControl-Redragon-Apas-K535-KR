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

    bool playing = true;
    readonly HashSet<int> pickSet = new HashSet<int>();
    readonly Stack<Light> past = new Stack<Light>(), future = new Stack<Light>();
    string brush = "#67EDAC";
    static string[] Modes
    {
        get {
            return T("Следование с потоком|Летящие облака|Блуждающие тропинки|Испытание светом|Дыхание|Постоянный " +
                         "свет|Прохождение без следа|Волна от клавиши|Волна по ряду|Белоснежный жасмин|Цветущие " +
                         "цветы|Быстрое " +
                         "действие|Ураган|Аккумуляция|Цифровое время|В обе стороны|Быстро и " +
                         "яростно|Свой " + "рисунок",
                     "Flow|Flying clouds|Winding paths|Trial of light|Breathing|Steady light|Fade away|Ripple|Row " +
                         "wave|Winter jasmine|Blossom|Swift action|Hurricane|Accumulate|Digital time|Both " +
                     "ways|Fast and furious|Custom keys")
                .Split('|');
        }
    }
    void Undo(bool back)
    {
        var from = back ? past : future;
        if (from.Count == 0)
            return;
        (back ? future : past).Push(P.Light);
        P.Light = from.Pop();
        pickSet.Clear();
        Dirty();
        RefreshPanel();
        board.InvalidateVisual();
    }
    void Checkpoint()
    {
        if (past.Count >= 128)
        {
            var a = past.Take(100).Reverse().ToList();
            past.Clear();
            foreach (var v in a)
                past.Push(v);
        }
        past.Push(Store.Copy(P.Light));
        future.Clear();
    }
    void EditLight(Action<Light> action)
    {
        Checkpoint();
        action(P.Light);
        Dirty();
        RefreshPanel();
        board.InvalidateVisual();
    }
    void ApplyColor(string s)
    {
        if (!Store.Rgb(s))
            throw new Exception(T("Введите цвет в виде #12AB34.", "Enter a colour such as #12AB34."));
        brush = s;
        EditLight(t =>
                  {
                      if (t.Mode == 20)
                      {
                          foreach (int n in pickSet)
                              t.Colors[n] = s;
                      }
                      else
                      {
                          t.Multi = false;
                          t.Color = s;
                      }
                  });
    }
    static readonly string[] dots = { "#FF5666", "#FF994C", "#FFDB56", "#92F15A", "#67EDAC", "#43DAFA",
                                      "#6192FF", "#A787FF", "#FC76CB", "#F5FAFF", "#000000" };
    FrameworkElement Dots(string chosen, Action<string> select, bool theme = false)
    {
        var r = Row();
        foreach (string col in theme ? dots.Take(9) : dots)
        {
            string color = col;
            var mark = Swatch(color, String.Equals(col, chosen, StringComparison.OrdinalIgnoreCase));
            var b = Btn(mark, () => select(color), "flat", 32);
            b.Padding = new Thickness(2);
            b.Width = 29;
            b.Tag = color;
            b.ToolTip = ColourLabel(color) + "   " + color;
            System.Windows.Automation.AutomationProperties.SetName(b, (string)b.ToolTip);
            r.Children.Add(b);
        }
        return r;
    }
    FrameworkElement SliderRow(string title, int v, int min, int max, Action<int> set)
    {
        var t = Text(v.ToString(), 14, signal, true);
        var slider = new Slider {
            Minimum = min,         Maximum = max, Value = v,       TickFrequency = 1, IsSnapToTickEnabled = true,
            Template = SliderLook, Height = 32,   SmallChange = 1, LargeChange = 1
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, title);
        bool started = false;
        slider.ValueChanged += (s, e) =>
        {
            if (!started)
            {
                Checkpoint();
                started = true;
            }
            int val = (int)Math.Round(slider.Value);
            t.Text = val.ToString();
            set(val);
            board.InvalidateVisual();
            Dirty();
        };
        slider.PreviewMouseLeftButtonUp += (s, e) => started = false;
        slider.KeyUp += (s, e) => started = false;
        var g = Cols(90, -1, 25);
        Add(g, Text(title, 14));
        Add(g, slider, 0, 1);
        Add(g, Gap(t, 10), 0, 2);
        return g;
    }
    bool choosingMode;
    StackPanel effectTabs;
    void UpdateEffectTabs(int group)
    {
        effectTabs.Children.Clear();
        var names = T("Все эффекты|От нажатия", "All effects|On press").Split('|');
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var tabButton = Btn(names[i], () => BrowseEffects(index), i == group ? "sel" : "flat", 34);
            tabButton.Padding = new Thickness(11, 0, 11, 0);
            tabButton.Foreground = i == group ? signal : muted;
            effectTabs.Children.Add(tabButton);
        }
    }
    void SetEffect(int mode)
    {
        pickSet.Clear();
        if (P.Light.Mode == mode)
        {
            RefreshPanel();
            return;
        }
        EditLight(a => a.Mode = mode);
    }
    void BrowseEffects(int group)
    {
        UpdateEffectTabs(group);
        var choices =
            new UniformGrid { Columns = 5, Rows = group == 0 ? 4 : 1, VerticalAlignment = VerticalAlignment.Center };
        choosingMode = true;
        var canvas = board;
        canvas.TryEffect(null);
        foreach (int id in Effects.Groups[group])
        {
            int mode = id;
            var item = Btn(EffectName(mode), () => SetEffect(mode), mode == P.Light.Mode ? "sel" : "flat", 28);
            item.Padding = new Thickness(3);
            item.ToolTip =
                Effects.Reactive(id) ? T("По нажатию", "On press") : T("Встроенный эффект", "Built-in effect");
            item.MouseEnter += (s, e) =>
            {
                var preview = Store.Copy(P.Light);
                preview.Mode = mode;
                canvas.TryEffect(preview);
            };
            item.MouseLeave += (s, e) => canvas.TryEffect(null);
            choices.Children.Add(Gap(item, 2, 1, 2, 1));
        }
        var backButton = WithIcon("\uE72B", T("Назад", "Back"), RefreshPanel, "edge");
        backButton.Height = 28;
        choices.Children.Add(Gap(backButton, 2, 1, 2, 1));
        panel.Child = choices;
    }
    internal FrameworkElement ColorPanel()
    {
        choosingMode = false;
        board.TryEffect(null);
        var l = P.Light;
        board.Ripples.Select(l.Mode);
        UpdateEffectTabs(0);
        bool custom = l.Mode == 20;
        var g = Cols(-1, 24, -1, 24, 350);
        int selected = Array.IndexOf(Effects.All, l.Mode);
        Action<int> change = offset =>
            SetEffect(Effects.All[(selected + offset + Effects.All.Length) % Effects.All.Length]);
        var mode = Cols(-1, 38, 38);
        var browse = Btn(Pair(Text(EffectName(l.Mode), 14), Gap(Icon("\uE70D", muted, 12), 8)),
                         () => BrowseEffects(0), "edge");
        browse.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Add(mode, browse);
        Add(mode, Glyph("\uE76B", T("Предыдущий эффект", "Previous effect"), () => change(-1)), 0, 1);
        Add(mode, Glyph("\uE76C", T("Следующий эффект", "Next effect"), () => change(1)), 0, 2);
        var info = Text(custom ? T("Выбрано   ", "Selected   ") + pickSet.Count : "", 14, signal, true);
        bool fixedRainbow = Effects.RainbowOnly(l.Mode);
        var rainbow = Toggle(T("Радужная палитра", "Rainbow colours"), fixedRainbow || l.Multi, b => EditLight(a => a.Multi = b));
        rainbow.IsEnabled = !fixedRainbow;
        var tools = Stack(
            Pair(Head(T("Эффект", "Effect")), info), Gap(mode, 0, 5),
            Gap(custom ? Note(T("Выделяйте клавиши мышью. Ctrl добавляет к выделению.",
                                "Drag to select keys. Hold Ctrl to add keys."))
                       : rainbow,
                0, 3));
        tools.VerticalAlignment = VerticalAlignment.Center;
        Add(g, tools);
        var middle = Stack(SliderRow(T("Яркость", "Brightness"), l.Brightness, 0, 5, v => l.Brightness = v));
        if (custom)
        {
            var sets =
                new[] { T("Все", "All"), "WASD", T("Стрелки", "Arrows"), "F1–F12", "Num", T("Снять", "Clear") };
            var segments = new UniformGrid { Rows = 2, Columns = 3 };
            for (int j = 0; j < 6; j++)
            {
                int index = j;
                var b = Btn(sets[j],
                            () =>
                            {
                                pickSet.Clear();
                                for (int n = 0; n < 104; n++)
                                {
                                    int u = Keys.All[n].Usb;
                                    if (index == 0 || index == 1 && new[] { 26, 4, 22, 7 }.Contains(u) ||
                                        index == 2 && u >= 79 && u <= 82 || index == 3 && u >= 58 && u <= 69 ||
                                        index == 4 && u >= 83 && u <= 99)
                                        pickSet.Add(n);
                                }
                                board.InvalidateVisual();
                                RefreshPanel();
                            },
                            "edge", 28);
                b.Padding = new Thickness(9, 0, 9, 0);
                segments.Children.Add(Gap(b, 0, 3, 4));
            }
            middle.Children.Add(segments);
            middle.Children.Add(
                Gap(Text(T("Цвет применяется к выделению", "Colour applies to the selection"), 13, muted), 0, 5));
        }
        else
        {
            if (!Effects.Steady(l.Mode))
                middle.Children.Add(
                    Gap(SliderRow(T("Скорость", "Speed"), 5 - l.Speed, 0, 5, v => l.Speed = 5 - v), 0, 6));
            if (Effects.Reactive(l.Mode))
            {
                var reset = Glyph("\uE75C", T("Очистить свечение", "Clear light"), board.ClearLight, "edge");
                var hint = Text(!playing ? T("Эффект на паузе", "Preview paused")
                                         : T("Нажмите клавишу или щёлкните по ней", "Press a key or click it above"),
                                13, muted);
                middle.Children.Add(Gap(Pair(hint, reset), 0, 5));
            }
            else if (Effects.Directional(l.Mode))
            {
                var directions = T("Вправо|Влево|Вниз|Вверх", "Right|Left|Down|Up").Split('|');
                var direction = Menu(directions[l.Direction], directions, i => EditLight(a => a.Direction = i), 151);
                middle.Children.Add(Gap(Pair(Text(T("Направление", "Direction"), 14), direction), 0, 5));
            }
        }
        middle.VerticalAlignment = VerticalAlignment.Center;
        Add(g, middle, 0, 2);
        string chosen = custom ? (pickSet.Count > 0 ? l.Colors[pickSet.First()] : brush) : l.Color;
        var hex = Field(chosen, 101);
        hex.MaxLength = 7;
        Action commit = () => ApplyColor("#" + hex.Text.Trim().TrimStart('#').ToUpperInvariant());
        hex.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                try
                {
                    commit();
                }
                catch (Exception ex)
                {
                    Error(ex.Message);
                }
            }
        };
        var picker = WithIcon("\uE790", T("Палитра", "Palette"), () => PickColour(chosen, ApplyColor, false), "edge");
        picker.ToolTip = T("Выбрать цвет", "Choose colour");
        var colors =
            Stack(Pair(Head(T("Цвет", "Colour")), Text(ColourLabel(chosen) + "   ·   HEX / RGB", 13, muted)),
                  Gap(Dots(chosen, ApplyColor), 0, 6),
                  Gap(Row(hex, Gap(picker, 8, 0, 8), Btn(T("Применить", "Apply"), commit, "sel")), 0, 7));
        colors.VerticalAlignment = VerticalAlignment.Center;
        colors.IsEnabled = !fixedRainbow && (!custom || pickSet.Count > 0);
        if (fixedRainbow)
        {
            colors = Stack(Head(T("Цвет", "Colour")), Gap(Note(T("Только радужная палитра", "Rainbow colours only")), 0, 8));
            colors.VerticalAlignment = VerticalAlignment.Center;
        }
        Add(g, colors, 0, 4);
        return g;
    }
}
