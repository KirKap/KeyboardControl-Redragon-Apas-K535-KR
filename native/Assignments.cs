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
using Forms = System.Windows.Forms;
internal partial class Editor
{

    FrameworkElement KeyPanel()
    {
        if (sel < 0)
        {
            var grid = Cols(-1, 20, -1, 20, -1);
            Add(grid, Stack(Head(T("Назначения", "Key assignments")),
                            Gap(Note(T("Выберите клавишу на схеме, чтобы приблизить её и изменить действие.",
                                       "Choose a key to zoom in and change its action.")),
                                0, 6)));
            var entries = P.Map.Select(x => Keys.Name(int.Parse(x.Key)) + "   →   " + x.Value.Describe(P)).ToArray();
            Add(grid,
                Stack(Text(T("Изменённые клавиши", "Remapped keys"), 15, ink, true),
                      Gap(entries.Length > 0
                              ? (FrameworkElement)Menu(
                                    entries[0], entries,
                                    i => Choose(Keys.All.FindIndex(q => q.Usb == int.Parse(P.Map.Keys.ElementAt(i))),
                                                false))
                              : Note(T("Стандартная раскладка", "Default layout")),
                          0, 9)),
                0, 2);
            Add(grid,
                Stack(WithIcon("\uE721", T("Найти по нажатию", "Find by pressing a key"), () => CaptureKey(true)),
                      Gap(Text(T("Стрелки — выбор, Enter — приблизить", "Arrow keys select, Enter zooms in"), 13,
                               muted),
                          0, 8)),
                0, 4);
            return grid;
        }
        var k = Keys.All[sel];
        int u = k.Usb;
        var b = P.Get(u);
        if (u == 0)
            return Stack(
                Head("Fn"),
                Gap(Note(
                        T("Клавиша управляет встроенными функциями Apas. Её назначение защищено. Для изменения " +
                          "цвета откройте «Подсветка».",
                          "Apas handles Fn internally. Its action is protected. Use Lighting to change its colour.")),
                    0, 10));
        var g = Cols(245, -1, 50);
        var assigned = Text(b == null ? Keys.Name(u) : b.Describe(P), 19, signal, true);
        assigned.ToolTip = assigned.Text;
        Add(g, Stack(Text(T("Назначено", "Assigned"), 14, muted), Gap(assigned, 0, 6),
                     Gap(Text(T("Esc — общий вид", "Esc returns to full view"), 13, muted), 0, 7)));
        var actions = new UniformGrid { Columns = 3, Rows = 2 };
        Action<Button> put = button => actions.Children.Add(Gap(button, 0, 2, 8, 2));
        put(Btn(T("Клавиша или сочетание", "Key or shortcut"), () => CaptureKey(false)));
        put(Menu(T("Мультимедиа", "Media controls"), Keys.MediaNames,
                 i => Assign(new Binding { Kind = "media", Code = Keys.Media[i] })));
        put(Btn(T("Макрос", "Macro"), () => PickMacro(false)));
        var hostButton = Btn(T("Действие Windows", "Windows action"), HostDialog, "edge");
        hostButton.IsEnabled = VerifiedMarkers;
        if (!VerifiedMarkers)
        {
            hostButton.ToolTip = T("Требуется проверка F13–F24 на Apas", "Verify F13–F24 on Apas first");
            ToolTipService.SetShowOnDisabled(hostButton, true);
        }
        put(hostButton);
        put(Btn(T("Отключить", "Disable key"), () => Assign(new Binding { Kind = "off" }), "edge"));
        put(Btn(T("По умолчанию", "Default action"), () => Assign(null), "edge"));
        Add(g, actions, 0, 1);
        Add(g, Glyph("\uE711", T("Общий вид", "Zoom out"), () => Choose(-1, false)), 0, 2);
        return g;
    }
    void Assign(Binding b)
    {
        int u = Keys.All[sel].Usb;
        var prev = P.Get(u);
        P.Bind(u, b);
        try
        {
            P.Validate();
        }
        catch
        {
            P.Bind(u, prev);
            throw;
        }
        Dirty();
        RefreshPanel();
        board.InvalidateVisual();
        if (changedCount != null)
            changedCount.Text = T("Изменено   ", "Changed   ") + P.Map.Count;
    }
    void CaptureKey(bool find)
    {
        Window w = null;
        int code = -1, mods = 0;
        var desc = Text(T("Ожидание нажатия…", "Waiting for a key…"), 20, signal, true);
        var check = Box(Seg(new[] { "Ctrl", "Shift", "Alt", "Win" }, -1,
                            i =>
                            {}),
                        layer, 3);
        check.Visibility = Visibility.Collapsed;
        var options = Keys.All.Where(k => k.Usb != 0).ToList();
        Action update = () => desc.Text = code > 0 ? new Binding { Code = code, Mods = mods }.Describe(P) : "—";
        var menu = Menu(T("Выбрать из списка", "Choose from list"), options.Select(x => x.ToString()).ToArray(),
                        i =>
                        {
                            code = options[i].Usb;
                            mods = 0;
                            update();
                        });
        var combo = new UniformGrid { Rows = 1 };
        Action refresh = null;
        refresh = () =>
        {
            combo.Children.Clear();
            for (int i = 0; i < 4; i++)
            {
                int bit = 1 << i;
                combo.Children.Add(Btn(new[] { "Ctrl", "Shift", "Alt", "Win" }[i],
                                       () =>
                                       {
                                           mods ^= bit;
                                           update();
                                           refresh();
                                       },
                                       (mods & bit) != 0 ? "sel" : "flat"));
            }
        };
        refresh();
        string title = find ? T("Нажмите клавишу", "Press a key") : T("Новое назначение", "New binding");
        var accept = Btn(T("Выбрать", "Select"),
                         () =>
                         {
                             if (code <= 0)
                                 return;
                             w.DialogResult = true;
                         },
                         "main");
        w = Dialog(
            title,
            Stack(
                Head(title), Gap(desc, 0, 18, 0, 16), menu, find ? null : Gap(combo, 0, 10),
                Gap(Note(T("Для Esc и Num Enter используйте список.", "Use the list for Esc and Num Enter.")), 0, 10),
                Gap(Pair(Btn(L.T("Отмена"), () => w.Close(), "flat"), accept), 0, 20)),
            450);
        Action<int, ModifierKeys> capture = (n, m) =>
        {
            code = n;
            mods = find || n >= 224
                       ? 0
                       : ((m.HasFlag(ModifierKeys.Control) ? 1 : 0) | (m.HasFlag(ModifierKeys.Shift) ? 2 : 0) |
                          (m.HasFlag(ModifierKeys.Alt) ? 4 : 0) | (m.HasFlag(ModifierKeys.Windows) ? 8 : 0));
            update();
            refresh();
        };
        w.PreviewKeyDown += (s, e) =>
        {
            if (e.Handled || e.IsRepeat)
                return;
            int n = Keys.Capture(e);
            if (n < 1)
                return;
            e.Handled = true;
            capture(n, Keyboard.Modifiers);
        };
#if CHECKS
        if (test)
            previewCapture = capture;
#endif
        if (!ShowPanel(w))
            return;
        if (find)
            Choose(Keys.All.FindIndex(k => k.Usb == code), false);
        else if (code >= 224 && mods != 0)
            Error(T("Выберите основную клавишу сочетания.", "Choose a non-modifier key."));
        else
            Assign(new Binding { Code = code, Mods = mods });
    }
    void PickMacro(bool host)
    {
        var list = Stack();
        Window w = null;
        foreach (var v in P.Macros)
        {
            var m = v;
            var b = Option(m.Name, false,
                           () =>
                           {
                               if (!m.Balanced())
                               {
                                   Error(T("Завершите макрос в редакторе.", "Finish this macro first."));
                                   return;
                               }
                               w.Close();
                               Assign(new Binding { Kind = host ? "extended" : "macro", Value = m.Id });
                           });
            list.Children.Add(b);
        }
        var sc = Scroll(list);
        sc.MaxHeight = 290;
        w = Dialog(T("Макрос", "Macro"),
                   Stack(Head(T("Назначить макрос", "Assign macro")), Gap(sc, 0, 12, 0, 12),
                         Btn(T("Перейти в редактор", "Open macro editor"),
                             () =>
                             {
                                 w.Close();
                                 Navigate(2);
                             },
                             "edge")),
                   382);
        ShowPanel(w);
    }
    void HostDialog()
    {
        if (!VerifiedMarkers)
        {
            Error(T("Сначала нужно проверить F13–F24 на подключённой Apas. До этого действия Windows недоступны.",
                    "First verify F13–F24 on the connected Apas. Windows actions are unavailable until then."));
            return;
        }
        Window w = null;
        var existing = P.Get(Keys.All[sel].Usb);
        var tb = Field(existing != null && (existing.Kind == "text" || existing.Kind == "open") ? existing.Value : "");
        tb.MaxLength = 8192;
        tb.Height = 90;
        tb.AcceptsReturn = true;
        tb.TextWrapping = TextWrapping.Wrap;
        tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var label = Head(T("Действие Windows", "Windows action"));
        var kinds = T("Ввод текста|Открыть файл, программу или сайт|Расширенный макрос",
                      "Type text|Open file, app or website|Extended macro")
                        .Split('|');
        int which = existing == null ? 0 : existing.Kind == "open" ? 1 : existing.Kind == "extended" ? 2 : 0;
        tb.IsEnabled = which != 2;
        Button choose = null;
        choose = Menu(kinds[which], kinds,
                      i =>
                      {
                          which = i;
                          label.Text = kinds[i];
                          ((TextBlock)((DockPanel)choose.Content).Children[1]).Text = kinds[i];
                          tb.IsEnabled = i != 2;
                      });
        var open = Btn(T("Обзор…", "Browse…"), () =>
                                               {
                                                   var f = new OpenFileDialog();
                                                   if (f.ShowDialog(w) == true)
                                                   {
                                                       which = 1;
                                                       label.Text = kinds[1];
                                                       tb.IsEnabled = true;
                                                       tb.Text = f.FileName;
                                                       ((TextBlock)((DockPanel)choose.Content).Children[1]).Text =
                                                           kinds[1];
                                                   }
                                               });
        w = Dialog("Windows",
                   Stack(label, Gap(choose, 0, 12), Gap(tb, 0, 10),
                         Gap(Pair(open, Btn(L.T("Готово"), () => w.DialogResult = true, "main")), 0, 14)),
                   448);
        if (!ShowPanel(w))
            return;
        if (which == 2)
            PickMacro(true);
        else
        {
            if (which == 1)
                Store.Require(Host.ValidTarget(tb.Text));
            Assign(new Binding { Kind = which == 0 ? "text" : "open", Value = tb.Text });
        }
    }
}
