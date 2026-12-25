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

    void Activate(int i)
    {
        ripples.Clear();
        cfg.Active = i;
        macro = -1;
        step = -1;
        sel = -1;
        pickSet.Clear();
        past.Clear();
        future.Clear();
        Disarm();
        Changed();
    }
    void Insert(Profile p)
    {
        p.Validate();
        string stem = p.Name.Substring(0, Math.Min(40, p.Name.Length));
        int n = 2;
        while (cfg.Profiles.Any(v => String.Equals(v.Name, p.Name, StringComparison.OrdinalIgnoreCase)))
            p.Name = stem + " (" + n++ + ")";
        cfg.Profiles.Add(p);
        Activate(cfg.Profiles.Count - 1);
    }
    void NewProfile()
    {
        Ask(T("Новый профиль", "New profile"), T("Профиль ", "Profile ") + (cfg.Profiles.Count + 1),
            s => Insert(new Profile { Name = s }));
    }
    void Export()
    {
        var w = new SaveFileDialog { Filter = "KeyboardControl (*.json)|*.json",
                                     FileName = "Apas-P" + (P.Slot + 1) + ".json" };
#if CHECKS
        if (test)
        {
            Store.Put(movieFile, P);
            return;
        }
#endif
        if (w.ShowDialog(this) == true)
        {
            Store.Require(
                !Path.GetFullPath(w.FileName)
                     .StartsWith(Store.Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
                T("Выберите папку за пределами Config.", "Choose a folder outside Config."));
            Store.Put(w.FileName, P);
        }
    }
    void Import()
    {
        var w = new OpenFileDialog { Filter = "KeyboardControl (*.json)|*.json" };
#if CHECKS
        if (test)
            w.FileName = movieFile;
        else
#endif
            if (w.ShowDialog(this) != true)
            return;
        var p = Store.Import(w.FileName);
        if (p.Map.Values.Any(b => b.Windows) &&
            !Confirm(
                T("Разрешить действия Windows из файла? При включённом режиме нажатия будут выполнять эти действия:",
                  "Allow imported Windows actions? When enabled, pressing the assigned keys will run these actions:") +
                "\n" +
                string.Join("\n", p.Map.Where(x => x.Value.Windows)
                                      .Select(x => Keys.Name(int.Parse(x.Key)) + " → " +
                                          (x.Value.Kind == "open" ? x.Value.Value : x.Value.Describe(p))))))
            return;
        Insert(p);
    }
    FrameworkElement Profiles()
    {
        var g = Cols(-2, 15, -3);
        var left = Rows(46, -1, 50);
        var list = Stack();
        for (int i = 0; i < cfg.Profiles.Count; i++)
        {
            int n = i;
            var v = cfg.Profiles[i];
            var b = Option("", i == cfg.Active, () => Activate(n));
            b.Content = Pair(Text(v.Name, 15, b.Foreground, true), Text("P" + (v.Slot + 1), 14, muted));
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Height = 46;
            list.Children.Add(Gap(b, 0, 4));
        }
        Add(left, WithIcon("\uE710", T("Создать профиль", "New profile"), NewProfile, "edge"));
        Add(left, Scroll(list), 1);
        Add(left,
            Row(WithIcon("\uE8B5", T("Импорт JSON", "Import JSON"), Import, "edge"),
                Gap(WithIcon("\uE74E", T("Экспорт JSON", "Export JSON"), Export, "edge"), 8)),
            2);
        Add(g, Card(left));
        var right = Stack(
            Pair(Head(P.Name),
                 Row(Glyph("\uE70F", T("Переименовать", "Rename"),
                           () => Ask(T("Имя профиля", "Profile name"), P.Name,
                                     s =>
                                     {
                                         Store.Require(!cfg.Profiles.Any(
                                             a => a != P && a.Name.Equals(s, StringComparison.OrdinalIgnoreCase)));
                                         P.Name = s;
                                         Changed();
                                     })),
                     Glyph("\uE8C8", T("Дублировать", "Duplicate"), () => Insert(Store.Copy(P))),
                     Glyph("\uE74D", T("Удалить", "Delete"),
                           () =>
                           {
                               if (cfg.Profiles.Count == 1)
                               {
                                   Error(T("Оставьте хотя бы один профиль.", "Keep at least one profile."));
                                   return;
                               }
                               if (Confirm(T("Удалить локальный профиль «", "Delete local profile “") + P.Name +
                                           T("»?", "”?")))
                               {
                                   cfg.Profiles.RemoveAt(cfg.Active);
                                   Activate(0);
                               }
                           },
                           "warn"))),
            Rule(), Head(T("Слот в клавиатуре", "Onboard slot")),
            Gap(Seg(new[] { "P1", "P2", "P3" }, P.Slot,
                    i =>
                    {
                        P.Slot = i;
                        Disarm();
                        Changed();
                    }),
                0, 12),
            Gap(Note(
                    T("На связанной Apas профиль записывается автоматически при выборе и изменении. Выбранный слот становится активным.",
                      "A paired Apas applies profile selections and edits automatically and activates this slot.")),
                0, 12),
            Rule(), Pair(Text(T("Подсветка", "Lighting")), Text(EffectName(P.Light.Mode), 15, signal)),
            Gap(Pair(Text(T("Назначения", "Assignments")), Text(P.Map.Count.ToString(), 15, signal)), 0, 14),
            Gap(Pair(Text(T("Макросы", "Macros")), Text(P.Macros.Count.ToString(), 15, signal)), 0, 14), Rule(),
            Btn(T("Вернуть стандартные назначения", "Reset local key assignments"),
                () =>
                {
                    if (Confirm(
                            T("Сбросить назначения этого профиля на диске?", "Reset bindings in the local profile?")))
                    {
                        P.Map.Clear();
                        Disarm();
                        Changed();
                    }
                },
                "edge"));
        Add(g, Card(Scroll(right)), 0, 2);
        return g;
    }
    void SetLoginMode(bool hidden)
    {
        if (hidden == cfg.StartHidden)
            return;
        cfg.StartHidden = hidden;
        Changed();
    }
    FrameworkElement Prefs()
    {
        Action<string> setAccent = value =>
        {
            cfg.Accent = value;
            Changed();
        };
        var g = Cols(-1, 15, -1);
        var a = Stack(Head(T("Оформление", "Appearance")), Rule(), Text(T("Язык", "Language")),
                      Gap(Seg(new[] { "Русский", "English" }, cfg.English ? 1 : 0,
                              i =>
                              {
                                  cfg.English = i == 1;
                                  Changed();
                              }),
                          0, 7),
                      Gap(Text(T("Тема", "Theme")), 0, 17),
                      Gap(Seg(new[] { T("Тёмная", "Dark"), T("Светлая", "Light") }, cfg.Dark ? 0 : 1,
                              i =>
                              {
                                  cfg.Dark = i == 0;
                                  Changed();
                              }),
                          0, 7),
                      Gap(Text(T("Акцент", "Accent colour")), 0, 18), Gap(Dots(cfg.Accent, setAccent, true), 0, 8),
                      Gap(Pair(Row(Swatch(cfg.Accent, false), Gap(Text(ColourLabel(cfg.Accent), 14), 8),
                                   Gap(Text(cfg.Accent, 14, muted), 10)),
                               WithIcon("\uE790", T("Свой цвет", "Custom colour"),
                                        () => PickColour(cfg.Accent, setAccent, true), "edge")),
                          0, 6),
                      Rule(),
                      Toggle(T("Анимации", "Animations"), cfg.Motion,
                             b =>
                             {
                                 cfg.Motion = b;
                                 Changed();
                             },
                             T("Плавный зум и предпросмотр подсветки", "Smooth zoom and animated lighting preview")));
        bool enabled = false;
        string err = null;
        try
        {
            enabled = startup.Enabled();
        }
        catch (Exception e)
        {
            err = e.Message;
        }
        var windowsActions =
            Toggle(T("Действия Windows для Apas", "Windows actions for Apas"), VerifiedMarkers && cfg.Background,
                   b =>
                   {
                       if (b && !VerifiedMarkers)
                           return;
                       cfg.Background = b;
                       Disarm();
                       Changed();
                   });
        windowsActions.IsEnabled = VerifiedMarkers;
        var auto = Toggle(T("Запускать вместе с Windows", "Start with Windows"), enabled,
                          b =>
                          {
                              try
                              {
                                  startup.Set(b);
                              }
                              catch (Exception ex)
                              {
                                  Error(T("Не удалось изменить автозапуск.\n\n", "Could not change startup.\n\n") +
                                        ex.Message);
                              }
                              Draw();
                          },
                          T("Только для текущего пользователя", "Only for the current user"));
        auto.IsEnabled = err == null;
        var modes = new UniformGrid { Rows = 1 };
        modes.Children.Add(WithIcon("\uE737", T("Открыть окно", "Open window"), () => SetLoginMode(false),
                                    cfg.StartHidden ? "flat" : "sel"));
        modes.Children.Add(
            WithIcon("\uE971", T("В трей", "To tray"), () => SetLoginMode(true), cfg.StartHidden ? "sel" : "flat"));
        var close = Toggle(T("Сворачивать в трей при закрытии", "Close to tray"), cfg.Tray,
                           b =>
                           {
                               cfg.Tray = b;
                               Changed();
                           },
                           cfg.Tray ? T("Крестик скроет окно, программа продолжит работать.",
                                        "The app keeps running when you close the window.")
                                    : T("Крестик завершит работу программы.", "Closing the window exits the app."));
        var symbol = new Image { Source = TrayIcon.Artwork(((SolidColorBrush)ink).Color), Width = 30, Height = 30,
                                 ToolTip = Program.WindowCaption };
        var hint = Note(T("Двойной щелчок по значку в трее открывает окно. Правый щелчок открывает меню с пунктом «Выход».",
                          "Double-click the tray icon to open the window. Right-click for the menu and Exit."));
        var b2 = Stack(Head(T("Запуск и закрытие", "Startup and closing")), Rule(9), auto,
                       Gap(Text(T("При автозапуске", "On startup"), 15, ink, true), 0, 9, 0, 8), Box(modes, bg, 3, 9),
                       Gap(Note(err ?? T("При запуске вручную всегда открывается окно.",
                                         "Starting the app manually always opens the window.")),
                           0, 7),
                       Rule(10), close, Gap(Box(Pair(hint, Gap(symbol, 12, 0, 7)), layer, 9), 0, 6), Rule(10),
                       windowsActions,
                       Note(VerifiedMarkers
                           ? T("Клавиши → Действие Windows. Доступны текст, программы, файлы, сайты и расширенные макросы. Работает и в трее.",
                               "Keys → Windows action. Type text, open apps, files and websites or play extended macros, including in the tray.")
                           : T("Подключите Apas. В разделе «Устройство» проверьте F13–F24 один раз.",
                               "Connect Apas and verify F13–F24 once under Device.")));
        Add(g, Card(Scroll(a)));
        Add(g, Card(Scroll(b2)), 0, 2);
        return g;
    }
}

