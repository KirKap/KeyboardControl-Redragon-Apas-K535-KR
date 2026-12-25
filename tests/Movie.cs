using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Globalization;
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

    // The movie drives the real WPF controls in an isolated settings folder.
    // Only this test executable contains the off-screen dialog and cursor tracks.
    Func<Window, bool> previewPanel;
    Action<Button, Border> previewMenu;
    Action<int, ModifierKeys> previewCapture;
    string movieFile, movieBackup;
    int frame, clickAt = -50;
    const int MW = 1280, MH = 760, Footer = 50;
    Point cursor = new Point(1073, 509);
    byte[] pixels = new byte[MW * (MH + Footer) * 4], output = new byte[MW * (MH + Footer) * 4];
    byte[][] sprites = new byte[21][];
    Stream movie;
    bool draft;
    int shot;
    void TitleBar(string group, string label)
    {
        var d = new DrawingVisual();
        using (var ctx = d.RenderOpen())
        {
            ctx.DrawRectangle(B("#0C1014"), null, new Rect(0, 0, MW, Footer));
            ctx.DrawRectangle(B("#67EDAC"), null, new Rect(25, 14, 3, 23));
            var type = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold,
                                    FontStretches.Normal);
            var text = new FormattedText(group, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, type, 17,
                                         B("#67EDAC"), 1);
            ctx.DrawText(text, new Point(43, 13));
            var desc = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, type, 17,
                                         B("#E8EDEF"), 1);
            ctx.DrawText(desc, new Point(72 + text.Width, 13));
        }
        var bitmap = new RenderTargetBitmap(MW, Footer, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(d);
        bitmap.CopyPixels(pixels, 4 * MW, MW * MH * 4);
        Console.WriteLine("{0,6:F2}  {1}   {2}", frame / 60.0, group, label);
    }
    byte[] Pointer()
    {
        int n = Math.Min(20, frame - clickAt);
        if (sprites[n] != null)
            return sprites[n];
        var d = new DrawingVisual();
        using (var ctx = d.RenderOpen())
        {
            if (n < 20)
            {
                var c = Color.FromArgb((byte)(216 - n * 10), 125, 255, 202);
                ctx.DrawEllipse(Paint(Color.FromArgb((byte)(55 - 2 * n), 90, 240, 180)), new Pen(Paint(c), 2.5),
                                new Point(32, 32), 6 + n * 1.1, 6 + n * 1.1);
            }
            ctx.DrawGeometry(Brushes.White, new Pen(B("#080C12"), 1.6),
                             Geometry.Parse("M32,32 L32,53 37,48 41,57 45,55 41,46 48,46 Z"));
        }
        var bitmap = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(d);
        var buf = sprites[n] = new byte[64 * 64 * 4];
        bitmap.CopyPixels(buf, 256, 0);
        return buf;
    }
    void Emit()
    {
        Buffer.BlockCopy(pixels, 0, output, 0, pixels.Length);
        byte[] cur = Pointer();
        int x = (int)Math.Round(cursor.X) - 32, y = (int)Math.Round(cursor.Y) - 32;
        for (int row = 0; row < 64; row++)
            for (int col = 0; col < 64; col++)
            {
                int i = 4 * (row * 64 + col);
                int a = 255 - cur[i + 3];
                if (a == 255 || x + col < 0 || x + col >= MW || y + row < 0 || y + row >= MH)
                    continue;
                int j = 4 * ((row + y) * MW + x + col);
                for (int k = 0; k < 3; k++)
                    output[j + k] = (byte)(cur[i + k] + (output[j + k] * a + 127) / 255);
            }
        if (!draft)
        {
            movie.Write(output, 0, output.Length);
            return;
        }
        if (frame - clickAt == 0)
            return;
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(
            BitmapSource.Create(MW, MH + Footer, 96, 96, PixelFormats.Pbgra32, null, output, 4 * MW)));
        using (var file = File.Create("artifacts/story/" + (++shot).ToString("D3") + ".png")) png.Save(file);
    }
    double lightingTime;
    void Hold(int count, Action<double> animate = null)
    {
        var dynamicLed = board != null && board.Play && board.Motion && P.Light.Mode != 6 && P.Light.Mode != 20;
        RenderTargetBitmap bitmap = null;
        for (int i = 0; i < count; i++, frame++)
        {
            if (dynamicLed)
                lightingTime += 1.0 / 60;
            if (draft && i != count - 1)
                continue;
            if (animate != null)
                animate((i + 1.0) / count);
            if (board != null)
            {
                board.PreviewTime = lightingTime;
                if (dynamicLed)
                    board.InvalidateVisual();
            }
            if (i == 0 || draft || animate != null || dynamicLed)
            {
                LayoutAt();
                if (bitmap == null)
                    bitmap = new RenderTargetBitmap(MW, MH, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(root);
                bitmap.CopyPixels(pixels, MW * 4, 0);
            }
            Emit();
        }
    }
    static IEnumerable<T> Children<T>(DependencyObject el)
        where T : DependencyObject
    {
        if (el is T)
            yield return (T)el;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(el); i++)
            foreach (var sub in Children<T>(VisualTreeHelper.GetChild(el, i)))
                yield return sub;
    }
    Point Middle(FrameworkElement e)
    {
        return e.TranslatePoint(new Point(e.ActualWidth / 2, e.ActualHeight / 2), root);
    }
    void MoveTo(Point dest, int length = 23)
    {
        var p = cursor;
        var dif = dest - p;
        if (dest.X < 1 || dest.X >= MW || dest.Y < 1 || dest.Y > MH)
            throw new Exception("Off screen " + dest);
        int duration = Math.Max(9, (int)(length * Math.Min(1, .38 + dif.Length / 700.0)));
        var dynamicLed = board != null && board.Play && board.Motion && P.Light.Mode != 6 && P.Light.Mode != 20;
        for (int i = 1; i <= duration; i++)
        {
            double f = i / (double)duration;
            cursor = p + dif * (f * f * (3 - 2 * f));
            if (draft || (!dynamicLed && i != 1))
            {
                if (!draft)
                    Emit();
                frame++;
            }
            else
                Hold(1);
        }
    }
    void Press(Point dest)
    {
        MoveTo(dest);
        clickAt = frame;
        Hold(4);
    }
    Button Find(string caption, FrameworkElement area = null)
    {
        LayoutAt();
        var b = Children<Button>(area ?? root)
                    .FirstOrDefault(o => o.ActualWidth > 0 && (o.Tag as string == caption || o.ToolTip as string == caption ||
                                                               Children<TextBlock>(o).Any(z => z.Text == caption)));
        if (b == null)
            throw new Exception("Control not found " + caption);
        return b;
    }
    void Tap(string label, int wait = 37, FrameworkElement area = null)
    {
        var b = Find(label, area);
        if (!b.IsEnabled)
            throw new Exception("Disabled " + label);
        Press(Middle(b));
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Hold(wait);
    }
    void KeyZoom(string key)
    {
        LayoutAt();
        int k = Keys.All.FindIndex(c => c.Name == key);
        var pt = board.Screen(k);
        Press(board.TranslatePoint(pt, root));
        Checks.Ok(board.Hit(pt) == k, "movie hit");
        board.Motion = true;
        Choose(k, false);
        Hold(29, f =>
                 {
                     board.Advance(f);
                     cursor = board.TranslatePoint(board.Screen(k), root);
                 });
        MoveTo(cursor + new Vector(88, 74), 14);
        Hold(31);
    }
    void Out()
    {
        Tap("Вся клавиатура", 0);
        Hold(29, f => board.Advance(f));
        Hold(25);
    }
    void Allow(Action<FrameworkElement> action, string ok = "Готово")
    {
        previewPanel = w =>
        {
            var el = (FrameworkElement)w.Content;
            w.Content = null;
            var frameBody = Box(el, surface, 0, 13, line);
            frameBody.Width = w.Width;
            frameBody.HorizontalAlignment = HorizontalAlignment.Center;
            frameBody.VerticalAlignment = VerticalAlignment.Center;
            var scrim = Box(frameBody, B("#9E05080D"), 0, 0);
            root.Children.Add(scrim);
            LayoutAt();
            Hold(30);
            action(frameBody);
            Hold(25);
            var button = Find(ok, frameBody);
            Checks.Ok(button.IsEnabled, ok);
            Press(Middle(button));
            root.Children.Remove(scrim);
            previewPanel = null;
            return true;
        };
    }
    void Fill(string text, FrameworkElement area)
    {
        var box = Children<TextBox>(area).First();
        Press(Middle(box));
        box.Text = "";
        foreach (var ch in text)
        {
            box.Text += ch;
            Hold(5);
        }
    }
    void PickFrom(string selected)
    {
        previewMenu = (button, menu) =>
        {
            var c = new Canvas();
            var anchor = button.TranslatePoint(new Point(0, button.ActualHeight + 4), root);
            menu.Width = button.ActualWidth;
            menu.Measure(new Size(button.ActualWidth, 480));
            Canvas.SetLeft(menu, anchor.X);
            Canvas.SetTop(menu, anchor.Y + menu.DesiredSize.Height > MH
                                    ? anchor.Y - button.ActualHeight - menu.DesiredSize.Height - 8
                                    : anchor.Y);
            c.Children.Add(menu);
            root.Children.Add(c);
            LayoutAt();
            var target = Find(selected, menu);
            var sc = Children<ScrollViewer>(menu).First();
            var top = target.TranslatePoint(new Point(0, 0), sc);
            if (top.Y + target.ActualHeight > sc.ViewportHeight)
                sc.ScrollToBottom();
            Hold(26);
            Press(Middle(target));
            root.Children.Remove(c);
            target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            previewMenu = null;
        };
    }
    void Tick(FrameworkElement scope, int index)
    {
        var box = Children<CheckBox>(scope).ElementAt(index);
        Press(Middle(box));
        box.IsChecked = !box.IsChecked;
        box.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Hold(24);
    }
    void Slide(int index, int value)
    {
        var s = Children<Slider>(panel).ElementAt(index);
        Func<double, Point> pt = v =>
            s.TranslatePoint(new Point(8 + (s.ActualWidth - 16) * v / 5, s.ActualHeight / 2), root);
        Press(pt(s.Value));
        double start = s.Value;
        Hold(28, t =>
                 {
                     double n = start + t * (value - start);
                     s.Value = Math.Round(n);
                     cursor = pt(n);
                 });
        Hold(28);
    }

    void Demo()
    {
        TitleBar("01   Клавиши", "Выберите клавишу на фото, чтобы приблизить её и изменить назначение.");
        Hold(102);
        KeyZoom("W");
        Allow(
            el =>
            {
                previewCapture(22, ModifierKeys.Control);
                Hold(32);
            },
            "Выбрать");
        Tap("Клавиша или сочетание", 54);
        Out();
        TitleBar("01   Клавиши",
                 "Цифровой блок можно настроить отдельно. Для возврата нажмите Esc или «Вся клавиатура».");
        KeyZoom("Num Enter");
        PickFrom("Пуск / пауза");
        Tap("Мультимедиа", 48);
        Out();
        Allow(
            el =>
            {
                previewCapture(57, ModifierKeys.None);
                Hold(25);
            },
            "Выбрать");
        Tap("Найти по нажатию", 0);
        Hold(29, f => board.Advance(f));
        Hold(25);
        Tap("Отключить", 45);
        Tap("По умолчанию", 28);
        Out();
        TitleBar("02   Макросы", "Запись работает только в окне редактора. Esc завершает её.");
        Tap("Макросы", 46);
        Allow(el => Fill("Копировать", el));
        Tap("Создать макрос");
        Tap("Записать", 35);
        long tick = 1000;
        foreach (int code in new[] { 224, 6, -6, -224 })
        {
            RecordUsage(Math.Abs(code), code > 0, tick);
            tick += 180;
            Hold(21);
        }
        Tap("Остановить", 52);
        TitleBar("02   Макросы", "Задайте паузы между событиями и привяжите последовательность к F6.");
        Allow(el =>
              {});
        Tap("Паузы", 40);
        var row = Children<Button>(page).First(b => Children<TextBlock>(b).Any(t => t.Text == "Отпустить") &&
                                                    Children<TextBlock>(b).Any(t => t.Text == "Ctrl"));
        Press(Middle(row));
        Allow(el =>
              { Hold(23); });
        row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Hold(24);
        Tap("Клавиши");
        KeyZoom("F6");
        Allow(el =>
              {},
              "Копировать");
        Tap("Макрос", 0);
        Assign(new Binding { Kind = "macro", Value = M.Id });
        Hold(50);
        Out();
        TitleBar("03   Подсветка", "Скорость, яркость, направление и палитра меняют предпросмотр сразу.");
        Tap("Подсветка", 62);
        Tap(Modes[0], 36);
        TitleBar("03   Подсветка", "Наведите курсор для просмотра. Нажмите на название, чтобы выбрать эффект.");
        foreach (int item in new[] { 1, 7, 12 })
        {
            var option = Find(Modes[item]);
            MoveTo(Middle(option));
            option.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
            Hold(38);
            option.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
        }
        Tap(Modes[0], 24);
        TitleBar("03   Подсветка", "Приостановите анимацию, отрегулируйте яркость, скорость и цвета.");
        Tap("Пауза / продолжить", 40);
        Tap("Пауза / продолжить", 29);
        Slide(0, 2);
        Slide(0, 5);
        Slide(1, 4);
        Tap("#43DAFA", 50);
        Tap("Радужная палитра", 32);
        for (int i = 1; i < Effects.All.Length; i++)
        {
            TitleBar("03   Подсветка", i.ToString("D2") + " / 17     " + Modes[i - 1]);
            if (i > 1)
                Tap("Следующий эффект", 0);
            Checks.Ok(P.Light.Mode == Effects.All[i - 1], "effect " + i);
            Hold(77);
        }
        TitleBar("04   Свой рисунок", "Назначьте общий цвет, затем выделите WASD, стрелки и отдельные клавиши.");
        Tap("Следующий эффект", 36);
        Tap("Все", 25);
        Tap("#6192FF");
        Tap("WASD", 25);
        Tap("#FF994C", 54);
        Tap("Стрелки", 20);
        Tap("#FC76CB", 42);
        int idx = Keys.All.FindIndex(c => c.Name == "Space");
        Press(board.TranslatePoint(board.Screen(idx), root));
        Choose(idx, false);
        Hold(27);
        Fill("#5BF4CF", panel);
        Tap("Применить", 36);
        Tap("Отменить", 33);
        Tap("Повторить", 33);
        Tap("Снять", 44);
        TitleBar("05   Профили",
                 "Создайте копию, задайте имя и выберите слот. Переключение профиля вручную не меняет память.");
        Tap("Профили", 46);
        Tap("Дублировать");
        Allow(el => Fill("Игры", el));
        Tap("Переименовать");
        Tap("P2", 46);
        Tap("Основной", 36);
        Tap("Игры", 45);
        TitleBar("05   Профили", "Экспорт и импорт одного профиля в JSON. Для демонстрации выбрана временная папка.");
        Tap("Экспорт JSON");
        Tap("Импорт JSON", 45);
        Allow(el =>
              {},
              "Подтвердить");
        Tap("Удалить", 40);
        Tap("Игры", 36);
        TitleBar("06   Имитатор",
                 "Пока клавиатура в пути, все операции с памятью выполняются на виртуальном устройстве.");
        Tap("Устройство", 74);
        Tap("Имитатор", 78);
        TitleBar("06   Запись",
                 "Проверьте список изменений. Копия сохраняется перед записью, затем программа сверяет результат.");
        Allow(
            el =>
            {
                Tick(el, 2);
                Tick(el, 3);
                Hold(93);
            },
            "Подтвердить запись");
        Tap("Записать в имитатор", 95);
        Checks.Ok(current.Active == 1 && ((SimWire)wire).Writes > 0, "demo write");
        movieBackup = Directory.GetFiles(BackupDir).Single();
        TitleBar("06   Чтение",
                 "Содержимое слота открывается как новый профиль. Исходные настройки остаются на диске.");
        Tap("Считать в новый профиль", 53);
        Tap("Клавиши", 64);
        TitleBar("06   Восстановление", "Восстановление из сохранённой копии проверяется повторным чтением.");
        Tap("Устройство", 33);
        Allow(el =>
              { Hold(35); },
              "Подтвердить");
        Tap("Восстановить резервную копию", 69);
        Checks.Ok(current.Active == 0, "demo restore");
        Tap("Отключить", 33);
        TitleBar("07   Настройки",
                 "Переключение языка, темы и цвета интерфейса. Действия Windows ждут проверки F13–F24 на Apas.");
        Tap("Настройки", 57);
        Tap("Светлая");
        Tap("#6192FF");
        Tap("English", 49);
        Tap("Keys", 64);
        Tap("Settings");
        Tap("Русский");
        Tap("Тёмная");
        Tap("#67EDAC");
        TitleBar("KeyboardControl",
                 "Профиль хранится на компьютере. Для переноса на устройство нужна отдельная запись.");
        Tap("Клавиши", 33);
        MoveTo(new Point(1052, 611), 40);
        Hold(104);
    }
    internal void Movie(string[] args)
    {
        draft = args.Contains("draft");
        Store.Root = Path.GetFullPath("artifacts/movie-" + Guid.NewGuid().ToString("N") + "/Config");
        movieFile = Path.Combine(Path.GetDirectoryName(Store.Root), "Export.json");
        if (draft)
        {
            Directory.CreateDirectory("artifacts/story");
            Demo();
            return;
        }
        var start = new ProcessStartInfo(
            args[1], "-hide_banner -loglevel error -y -f rawvideo -pix_fmt bgra -s 1280x810 -r 60 -i pipe:0 -an " +
                     "-c:v libx264 -preset veryfast -crf 15 -pix_fmt yuv420p -movflags +faststart " +
                     "artifacts/KeyboardControl-60fps.mp4") { UseShellExecute = false, RedirectStandardInput = true,
                                                              CreateNoWindow = true };
        using (var encoder = Process.Start(start))
        {
            using (movie = encoder.StandardInput.BaseStream) Demo();
            encoder.WaitForExit();
            if (encoder.ExitCode != 0)
                throw new Exception("ffmpeg " + encoder.ExitCode);
        }
        Console.WriteLine("Frames: " + frame);
    }
}
