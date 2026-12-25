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

    bool recording;
    HashSet<int> held = new HashSet<int>();
    long lastInput;
    TextBlock counter;
    Macro M
    {
        get {
            return P.Macros[macro];
        }
    }
    FrameworkElement MacroTab()
    {
        var g = Cols(289, 15, -1);
        if (P.Macros.Count == 0)
            macro = -1;
        else
            macro = Math.Max(0, Math.Min(P.Macros.Count - 1, macro));
        var list = Stack();
        var col = Rows(48, -1, 43);
        var add = Glyph("\uE710", T("Создать макрос", "Add macro"),
                        () => Ask(T("Новый макрос", "New macro"), "Macro " + (P.Macros.Count + 1),
                                  s =>
                                  {
                                      Store.Require(P.Macros.Count < 512);
                                      P.Macros.Add(new Macro { Name = s });
                                      macro = P.Macros.Count - 1;
                                      step = -1;
                                      Changed();
                                  }));
        Add(col, Pair(Head(T("Библиотека", "Library")), add));
        for (int i = 0; i < P.Macros.Count; i++)
        {
            int n = i;
            var b = Option(P.Macros[i].Name, n == macro,
                           () =>
                           {
                               macro = n;
                               step = -1;
                               Draw();
                           });
            b.Content = Text(P.Macros[i].Name, 14, b.Foreground, true);
            list.Children.Add(Gap(b, 0, 3));
        }
        Add(col, Scroll(list), 1);
        if (macro >= 0)
            Add(col,
                Row(Glyph("\uE70F", T("Имя", "Rename"),
                          () => Ask(T("Имя макроса", "Macro name"), M.Name,
                                    s =>
                                    {
                                        M.Name = s;
                                        Changed();
                                    })),
                    Glyph("\uE8C8", T("Дублировать", "Duplicate"),
                          () =>
                          {
                              Store.Require(P.Macros.Count < 512);
                              var m = Store.Copy(M);
                              m.Id = Guid.NewGuid().ToString("N");
                              m.Name = M.Name.Substring(0, Math.Min(42, M.Name.Length)) + " (2)";
                              P.Macros.Add(m);
                              macro = P.Macros.Count - 1;
                              Changed();
                          }),
                    Glyph("\uE74D", T("Удалить", "Delete"),
                          () =>
                          {
                              if (!Confirm(T("Удалить макрос и связанные назначения?",
                                             "Delete macro and its assignments?")))
                                  return;
                              foreach (var k in P.Map
                                           .Where(x => x.Value.Value == M.Id &&
                                                       (x.Value.Kind == "macro" || x.Value.Kind == "extended"))
                                           .Select(x => x.Key)
                                           .ToArray())
                                  P.Map.Remove(k);
                              P.Macros.RemoveAt(macro);
                              step = -1;
                              Changed();
                          },
                          "warn")),
                2);
        Add(g, Card(col));
        if (macro < 0)
        {
            var start = Stack(Head(T("Первый макрос", "Your first macro")),
                              Gap(Note(T("Запишите последовательность клавиш или добавьте шаги вручную. Затем " +
                                         "назначьте макрос на вкладке «Клавиши».",
                                         "Record a sequence or add steps manually, then assign it on the Keys tab."),
                                       388),
                                  0, 10),
                              Gap(WithIcon("\uE710", T("Создать макрос", "Create macro"),
                                           () => add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), "main"),
                                  0, 22));
            start.HorizontalAlignment = HorizontalAlignment.Center;
            start.VerticalAlignment = VerticalAlignment.Center;
            Add(g, Card(start), 0, 2);
            return g;
        }
        var area = Rows(50, 46, -1, 56, 42);
        var run = WithIcon("\uE7C8", T("Записать", "Record"), StartRecording, "sel");
        var reps = Number(M.Repeat, 1, 255,
                          n =>
                          {
                              M.Repeat = n;
                              Dirty();
                          },
                          1, 62);
        Add(area, Pair(Head(M.Name), Row(Text(T("Повторов", "Loops"), 14, muted), Gap(reps, 10, 0, 16), run)));
        Add(area,
            Pair(Row(Btn(T("Добавить шаг", "Add step"), () => EditStep(null), "edge", 34),
                     Gap(Btn(T("Паузы", "Delays"), SetDelays, "edge", 34), 6)),
                 Row(Glyph("\uE74A", T("Вверх", "Move up"), () => MoveStep(-1)),
                     Glyph("\uE74B", T("Вниз", "Move down"), () => MoveStep(1)),
                     Glyph("\uE74D", T("Удалить шаг", "Delete step"),
                           () =>
                           {
                               if (step >= 0 && step < M.Steps.Count)
                               {
                                   M.Steps.RemoveAt(step);
                                   step = Math.Min(step, M.Steps.Count - 1);
                                   Changed();
                               }
                           },
                           "warn"))),
            1);
        var rows = Stack();
        Button target = null;
        for (int i = 0; i < M.Steps.Count; i++)
        {
            int n = i;
            var ev = M.Steps[i];
            var cells = Cols(48, -1, -1, 120);
            Add(cells, Text((n + 1).ToString(), 14, muted));
            Add(cells, Text(Keys.Name(ev.Key), 15, ink, true), 0, 1);
            Add(cells, Text(ev.Down ? T("Нажать", "Press") : T("Отпустить", "Release"), 14, ev.Down ? signal : muted),
                0, 2);
            Add(cells, Text(ev.Delay + T(" мс", " ms"), 14), 0, 3);
            var b = Btn(cells,
                        () =>
                        {
                            if (n == step)
                            {
                                EditStep(ev);
                                return;
                            }
                            step = n;
                            Draw();
                        },
                        step == i ? "sel" : "flat", 36);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            rows.Children.Add(b);
            if (step == i)
                target = b;
        }
        if (target != null)
        {
            var focus = target;
            focus.Loaded += (s, e) => focus.BringIntoView();
        }
        if (M.Steps.Count == 0)
            rows.Children.Add(Gap(Note(T("Запись работает только в этом окне. Для остановки нажмите Esc.",
                                         "Recording is limited to this window. Press Esc to stop.")),
                                  10, 20));
        Add(area, Gap(Scroll(rows), 0, 12), 2);
        Add(area,
            Pair(Text(M.Balanced() ? T("Шагов  ", "Steps  ") + M.Steps.Count + "     /     " +
                                         (M.Steps.Sum(v => (long)v.Delay) * M.Repeat) + T(" мс", " ms")
                      : M.Steps.Count == 0
                          ? T("Нет шагов", "No steps")
                          : T("Проверьте пары нажатий и отпусканий", "Check press and release pairs"),
                      14, M.Steps.Count == 0 || M.Balanced() ? muted : danger),
                 Btn(T("Очистить", "Clear"),
                     () =>
                     {
                         if (Confirm(T("Удалить все шаги?", "Remove all steps?")))
                         {
                             M.Steps.Clear();
                             step = -1;
                             Changed();
                         }
                     },
                     "flat")),
            3);
        Add(area,
            Note(T("Щёлкните выбранный шаг ещё раз для правки. Аппаратные паузы задаются с шагом 10 мс.",
                   "Click a selected step again to edit. Onboard delays use 10 ms increments.")),
            4);
        Add(g, Card(area), 0, 2);
        return g;
    }
    void StartRecording()
    {
        Store.Require(M.Steps.Count < 3980);
        held.Clear();
        recording = true;
        lastInput = 0;
        counter = Head(T("Запись клавиш", "Recording keys"));
        var block = Stack(counter,
                          Gap(Note(T("Esc завершает запись. При потере фокуса запись остановится.",
                                     "Esc finishes recording. Losing focus stops it.")),
                              0, 8),
                          Gap(Btn(T("Остановить", "Stop"), EndRecording, "main"), 0, 18));
        block.HorizontalAlignment = HorizontalAlignment.Center;
        block.VerticalAlignment = VerticalAlignment.Center;
        root.Children.Add(Box(block, bg));
        root.Focusable = true;
        root.Focus();
    }
    void Record(KeyEventArgs e, bool down)
    {
        e.Handled = true;
        if (e.Key == Key.Escape)
        {
            if (down)
                EndRecording();
            return;
        }
        int u = Keys.Capture(e);
        if (!e.IsRepeat)
            RecordUsage(u, down, DateTime.UtcNow.Ticks / 10000);
    }
    void RecordUsage(int u, bool down, long now)
    {
        if (u < 1 || !(down ? held.Add(u) : held.Remove(u)))
            return;
        if (lastInput != 0)
            M.Steps.Last().Delay = (int)Math.Max(10, Math.Min(40950, (now - lastInput + 5) / 10 * 10));
        lastInput = now;
        M.Steps.Add(new Stroke { Key = u, Down = down, Delay = 20 });
        counter.Text = Keys.Name(u) + "     /     " + M.Steps.Count;
        if (M.Steps.Count >= 3980)
            EndRecording();
    }
    void EndRecording()
    {
        if (!recording)
            return;
        recording = false;
        foreach (int u in held)
            M.Steps.Add(new Stroke { Key = u, Down = false, Delay = 20 });
        held.Clear();
        step = M.Steps.Count - 1;
        Changed();
    }
    void MoveStep(int d)
    {
        if (step < 0 || step >= M.Steps.Count || step + d < 0 || step + d >= M.Steps.Count)
            return;
        var a = M.Steps[step];
        M.Steps.RemoveAt(step);
        M.Steps.Insert(step += d, a);
        Changed();
    }
    void SetDelays()
    {
        int ms = 50;
        Window w = null;
        w = Dialog(T("Паузы", "Delays"),
                   Stack(Head(T("Пауза после каждого шага", "Delay after each step")),
                         Gap(Number(ms, 0, 600000, v => ms = v, 1, 120), 0, 16),
                         Gap(Btn(L.T("Готово"), () => w.DialogResult = true, "main"), 0, 16)),
                   385);
        if (ShowPanel(w))
        {
            foreach (var ev in M.Steps)
                ev.Delay = ms;
            Changed();
        }
    }
    void EditStep(Stroke old)
    {
        var ev = old == null ? new Stroke { Key = 4, Down = true } : Store.Copy(old);
        var list = Keys.All.Where(k => k.Usb != 0).ToArray();
        Window w = null;
        Button choose = null;
        choose = Menu(Keys.Name(ev.Key), list.Select(k => k.ToString()).ToArray(),
                      i =>
                      {
                          ev.Key = list[i].Usb;
                          ((TextBlock)((DockPanel)choose.Content).Children[1]).Text = Keys.Name(ev.Key);
                      });
        var mode = new CheckBox { Content = T("Нажать вместо отпускания", "Press instead of release"),
                                  IsChecked = ev.Down, Foreground = ink };
        var body =
            Stack(Head(T("Шаг макроса", "Macro step")), Gap(choose, 0, 16), Gap(mode, 0, 14),
                  Gap(Pair(Text(T("Пауза, мс", "Delay, ms")), Number(ev.Delay, 0, 600000, v => ev.Delay = v, 1, 112)),
                      0, 15),
                  Gap(Btn(L.T("Готово"), () => w.DialogResult = true, "main"), 0, 18));
        w = Dialog(M.Name, body, 380);
        if (!ShowPanel(w))
            return;
        ev.Down = mode.IsChecked == true;
        if (old == null)
        {
            Store.Require(M.Steps.Count < 4096);
            step = step < 0 ? M.Steps.Count : step + 1;
            M.Steps.Insert(step, ev);
        }
        else
            M.Steps[step] = ev;
        Changed();
    }
}
