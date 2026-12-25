using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
internal partial class Editor
{
    internal void LayoutAt(int w = 1280, int h = 760)
    {
        root.LayoutTransform = Transform.Identity;
        root.Measure(new Size(w, h));
        root.Arrange(new Rect(0, 0, w, h));
        root.UpdateLayout();
    }
    internal RenderTargetBitmap ImageAt(int w = 1280, int h = 760)
    {
        LayoutAt(w, h);
        var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        return bitmap;
    }
    internal void Picture(string name, int w = 1280, int h = 760)
    {
        var b = ImageAt(w, h);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(b));
        using (var s = File.Create("artifacts/" + name + ".png")) png.Save(s);
    }
    static int AtPixel(BitmapSource bitmap, Point point)
    {
        var pixel = new int[1];
        bitmap.CopyPixels(new Int32Rect((int)point.X, (int)point.Y, 1, 1), pixel, 4, 0);
        return pixel[0];
    }
    byte[] SurfaceAt(int w, int h)
    {
        var bmp = ImageAt(w, h);
        Point p = board.TranslatePoint(new Point(0, Board.Header), root);
        int width = (int)board.ActualWidth, height = (int)(board.ActualHeight - Board.Header);
        byte[] pixels = new byte[width * height * 4];
        bmp.CopyPixels(new Int32Rect((int)p.X, (int)p.Y, width, height), pixels, width * 4, 0);
        return pixels;
    }
    void CheckControls()
    {
        foreach (var c in Children<Control>(panel).Where(x => x is Button || x is TextBox || x is Slider))
        {
            var p = c.TranslatePoint(new Point(), panel);
            Checks.Ok(p.Y >= 1 && p.Y + c.ActualHeight <= panel.ActualHeight - 1 && p.X >= 1 &&
                          p.X + c.ActualWidth <= panel.ActualWidth - 1 && c.ActualHeight >= 26,
                      "control clipped " + c + " at " + p + " " + c.RenderSize);
        }
    }
    internal void VerifyOverview()
    {
        foreach (bool english in new[] { false, true })
            foreach (var size in new[] { new[] { 1170, 700 }, new[] { 1280, 760 }, new[] { 1760, 990 },
                                         new[] { 1850, 720 } })
            {
                cfg.English = english;
                int w = size[0], h = size[1];
                Point[] positions = null;
                for (int pageIndex = 0; pageIndex < 6; pageIndex++)
                {
                    Navigate(pageIndex);
                    LayoutAt(w, h);
                    var labels = Children<TextBlock>(root).Where(x => x.ActualWidth > 0 &&
                        x.TranslatePoint(new Point(), root).Y < 70).Take(12)
                        .Select(x => x.TranslatePoint(new Point(), root)).ToArray();
                    if (positions == null)
                        positions = labels;
                    Checks.Ok(labels.Length == 12 && positions.SequenceEqual(labels), "stable header " + pageIndex);
                }
                Navigate(0);
                board.AnimationTime = 3.57;
                var pixels = SurfaceAt(w, h);
                var matrix = board.Camera;
                var origin = board.TranslatePoint(new Point(), root);
                var centers =
                    Enumerable.Range(0, 104).Select(i => board.TranslatePoint(board.Screen(i), root)).ToArray();
                Action identical = () =>
                {
                    LayoutAt(w, h);
                    Checks.Ok(board.Camera == matrix && board.TranslatePoint(new Point(), root) == origin &&
                                  Enumerable.Range(0, 104).All(i => board.TranslatePoint(board.Screen(i), root) ==
                                                                    centers[i]),
                              "fixed keyboard placement, all 104 keys " + w + "x" + h);
                    Checks.Ok(board.AnimationTime == 3.57, "lighting phase preserved");
                    CheckControls();
                };
                Navigate(1);
                identical();
                Checks.Ok(pixels.SequenceEqual(SurfaceAt(w, h)), "same overview pixels on Lighting");
                Find(Modes[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                identical();
        Checks.Ok(choosingMode && Children<Button>(panel).Count() == Effects.All.Length + 1, "all effect choices fit");
                Checks.Ok(pixels.SequenceEqual(SurfaceAt(w, h)), "same overview pixels while browsing");
        Find(Modes.Last()).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                identical();
                Choose(0, false);
                identical();
                Undo(true);
                identical();
                Navigate(0);
                identical();
                Checks.Ok(pixels.SequenceEqual(SurfaceAt(w, h)), "identical after round trip");
                Choose(26, false);
                board.Advance(1);
                Checks.Ok(board.Camera.M11 > matrix.M11 * 2, "intentional close-up retained");
                Choose(-1, false);
                board.Advance(1);
                identical();
            }
        cfg.English = false;
        Navigate(0);
    }
    internal void VerifySettings()
    {
        Action<string> click = name =>
        {
            var b = Find(name);
            Checks.Ok(b.IsEnabled && b.Content != null, "enabled: " + name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        foreach (bool english in new[] { false, true })
        {
            cfg.English = english;
            Navigate(5);
            Checks.Ok(!cfg.StartHidden && !cfg.Tray && !startup.Enabled(), "default startup");
            click(T("В трей", "To tray"));
            Checks.Ok(cfg.StartHidden && !cfg.Tray && !startup.Enabled(), "configure before enabling");
            click(T("Запускать вместе с Windows", "Start with Windows"));
            click(T("Сворачивать в трей при закрытии", "Close to tray"));
            Checks.Ok(startup.Enabled() && cfg.StartHidden && cfg.Tray, "independent options on");
            click(T("Открыть окно", "Open window"));
            click(T("Запускать вместе с Windows", "Start with Windows"));
            Checks.Ok(!startup.Enabled() && !cfg.StartHidden && cfg.Tray, "close to tray alone");
            click(T("Сворачивать в трей при закрытии", "Close to tray"));
            LayoutAt(1170, 700);
            Checks.Ok(!cfg.Tray && Children<Image>(page).Any(im => im.Source is DrawingImage &&
                                                                   im.ToolTip as string == Program.WindowCaption),
                      "symbol preview");
            Checks.Ok(Children<ScrollViewer>(page).All(s => s.ScrollableHeight < 1), "settings fit");
        }
        cfg.English = false;
        Navigate(0);
    }
    internal static void VerifyRefresh()
    {
        var w =
            new Editor(new Settings { Motion = false }, true) { WindowStartupLocation = WindowStartupLocation.Manual,
                                                                Left = -30000,
                                                                Top = -30000,
                                                                Opacity = 0,
                                                                ShowActivated = false,
                                                                ShowInTaskbar = false };
        int calls = 0;
        Locks current = Locks.Num;
        w.WatchLocks(() =>
                     {
                         calls++;
                         return current;
                     });
        Action<int> pump = ms =>
        {
            var loop = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                loop.Continue = false;
            };
            timer.Start();
            Dispatcher.PushFrame(loop);
        };
        try
        {
            w.Show();
            pump(120);
            Checks.Ok(w.lockState == Locks.Num, "first visible sample");
            current = Locks.Scroll | Locks.Caps;
            pump(280);
            Checks.Ok(w.board.LockState == current, "timer refresh");
            w.Hide();
            int before = calls;
            current = Locks.None;
            pump(230);
            Checks.Ok(calls == before, "no polling in tray");
            w.Show();
            pump(120);
            Checks.Ok(w.board.LockState == Locks.None, "resample after tray");
        }
        finally
        {
            w.Close();
        }
    }
    void LockChecks()
    {
        string json = Store.Json(cfg);
        board.Pause(false);
        for (int combo = 0; combo < 8; combo++)
        {
            int queries = 0;
            var state = WindowsLocks.Sample(vk =>
                                            {
                                                int bit = vk == 144 ? 1 : vk == 20 ? 2 : vk == 145 ? 4 : 0;
                                                if (bit == 0)
                                                    throw new Exception("Unexpected key " + vk);
                                                queries++;
                                                return unchecked((short)(0x8000 + ((combo & bit) != 0 ? 1 : 0)));
                                            });
            Checks.Ok((int)state == combo && queries == 3, "toggle bits");
            SetLocks(state);
            var bitmap = ImageAt(1170, 700);
            for (int i = 0; i < 3; i++)
            {
                bool expected = (combo & (1 << i)) != 0;
                var lens = KeySurface.Local(new[] { 653.63, 694.67, 735.4 }[i], 116.74);
                var pos = board.TranslatePoint(board.Camera.Transform(lens), root);
                int p = AtPixel(bitmap, pos), red = (p >> 16) & 255, blue = p & 255;
                Checks.Ok(expected ? red > 210 && red - blue > 75 : Math.Abs(red - blue) < 10,
                          "photographic Lock lamp " + i + " mask " + combo + " rgb " + p.ToString("X8"));
            }
        }
        Checks.Ok(Store.Json(cfg) == json && !saver.IsEnabled, "locks do not edit a profile");
        Navigate(1);
        Checks.Ok((int)board.LockState == 7, "state across tabs");
        foreach (var size in new[] { new[] { 1170, 700 }, new[] { 1280, 760 }, new[] { 1760, 990 } })
        {
            var bmp = ImageAt(size[0], size[1]);
            Point origin = board.TranslatePoint(new Point(0, 0), root);
            double top = origin.Y + board.Camera.Transform(KeySurface.Local(379.8, 88.3)).Y;
            int baseColour = AtPixel(bmp, new Point(origin.X + board.ActualWidth * .6, origin.Y + 9));
            int visible = 0;
            for (int y = (int)Math.Ceiling(origin.Y + 1); y < (int)top; y++)
            {
                double x = origin.X + board.Camera.Transform(KeySurface.Local(379.8, 75)).X;
                int c = AtPixel(bmp, new Point(x, y));
                if (Math.Abs((c & 255) - (baseColour & 255)) > 3)
                    visible++;
            }
            Checks.Ok(visible >= 36, "cable visible " + size[0] + " " + visible);
            Checks.Ok(top > origin.Y + Board.Header, "body below header");
            Checks.Ok(board.Hit(board.Camera.Transform(KeySurface.Local(379.8, 75))) < 0, "cable is not a key");
        }
        Navigate(3);
        SetLocks(Locks.Caps);
        LayoutAt(1170, 700);
        Checks.Ok(lockState == Locks.Caps && board == null, "state on profiles");
        Navigate(0);
        board.Zoom(0, false);
        SetLocks(Locks.Scroll);
        Checks.Ok(board.LockState == Locks.Scroll && board.Selected == 0, "zoom preserves status");
        SetLocks(Locks.None);
        Navigate(0);
    }
    static byte[] Region(BitmapSource source, Point p, int radius)
    {
        int w = radius * 2;
        var bytes = new byte[w * w * 4];
        source.CopyPixels(new Int32Rect((int)p.X - radius, (int)p.Y - radius, w, w), bytes, w * 4, 0);
        return bytes;
    }
    void CheckSkirt()
    {
        var all = KeyboardPhoto.Keys3D;
        foreach (var cap in all)
        {
            var rest = cap.Skirt.Bounds;
            var pose = Board.Pose(cap, 1);
            var pressed = new Rect(pose.Transform(rest.TopLeft), pose.Transform(rest.BottomRight));
            var lip = new Point(cap.Center.X, rest.Bottom - .02);
            Checks.Ok(cap.Skirt.FillContains(lip, .0001, ToleranceType.Absolute) &&
                          !cap.Outline.FillContains(lip, .0001, ToleranceType.Absolute) &&
                          pressed.Bottom > rest.Bottom + .07 && pressed.Top > rest.Top + .085 &&
                          pressed.Contains(pose.Transform(cap.Center)),
                      "base travels with cap " + cap.Center);
            Checks.Ok(all.Where(k => k != cap).All(k => !k.Skirt.Bounds.IntersectsWith(pressed)) &&
                          KeyboardPhoto.Bounds.Contains(pressed),
                      "full key clears adjacent rows and case " + cap.Center);
        }
        // Sample the newly covered area BELOW the old base. Disabling all LEDs
        // isolates the motion of the plastic from changes in light intensity.
        var light = P.Light;
        P.Light = new Light { Mode = 6, Brightness = 0 };
        board.Motion = false;
        foreach (int code in new[] { 26, 7, 44, 88, 225 })
        {
            int i = Keys.All.FindIndex(k => k.Usb == code);
            board.Zoom(i, false);
            var cap = all[i];
            var rest = ImageAt();
            board.Actuate(code, true);
            var down = ImageAt();
            board.Actuate(code, false);
            var released = ImageAt();
            int changed = 0;
            for (int x = -20; x <= 20; x++)
            {
                var sample = new Point(cap.Center.X + x * .012, cap.Skirt.Bounds.Bottom + .037);
                Point pixel = board.TranslatePoint(board.Camera.Transform(sample), root);
                if (AtPixel(rest, pixel) != AtPixel(down, pixel))
                    changed++;
                if (AtPixel(rest, pixel) != AtPixel(released, pixel))
                    throw new Exception("Residual edge after release " + code);
            }
            Checks.Ok(changed >= 25, "visible lip motion " + code + " pixels " + changed);
        }
        board.Zoom(-1, false);
        P.Light = light;
    }
    void PressChecks()
    {
        var keys = new HashSet<int>();
        for (int code = 1; code < 128; code++)
        {
            keys.Add(KeyPosition.Usb(0, code, false));
            keys.Add(KeyPosition.Usb(0, code, true));
        }
        keys.Add(KeyPosition.Usb(0x13, 0x45, false));
        keys.Remove(0);
        Checks.Ok(keys.Count == 103 && Keys.All.Where(k => k.Usb != 0).All(k => keys.Contains(k.Usb)),
                  "all ordinary PC scan codes");
        Checks.Ok(KeyPosition.Usb(13, 28, false) == 40 && KeyPosition.Usb(13, 28, true) == 88, "two enter keys");
        Checks.Ok(KeyPosition.Usb(0x26, 72, false) == 96 && KeyPosition.Usb(0x26, 72, true) == 82,
                  "numpad and navigation");
        Checks.Ok(KeyPosition.Usb(0, 0, false) == 0 && KeyPosition.Usb(0, 200, true) == 0, "unknown scan");
        var key = new SwitchMotion();
        key.Change(true, 0, true);
        double a = key.Position(.030);
        key.Change(true, .032, true);
        Checks.Ok(a > .2 && a < .9 && key.Position(.040) > a && key.Position(.15) == 1, "physical travel");
        Checks.Ok(key.Position(2.2) == 1 && !key.Moving, "hold without repeats");
        key.Change(false, 2.3, true);
        Checks.Ok(key.Position(2.34) > 0 && key.Position(2.34) < 1 && key.Position(2.5) == 0, "release");
        key.Change(true, 3, true);
        key.Change(false, 3.002, true);
        Checks.Ok(key.Position(3.058) > .98 && key.Position(3.3) == 0, "quick tap");
        key.Change(true, 4, true);
        key.Reset();
        Checks.Ok(!key.Held && !key.Moving && key.Position(4.1) == 0, "deactivate");
        string before = Store.Json(cfg);
        CheckSkirt();
        board.Motion = false;
        var rest = ImageAt();
        var w = board.TranslatePoint(board.Screen(Keys.All.FindIndex(k => k.Usb == 26)), root);
        var q = board.TranslatePoint(board.Screen(Keys.All.FindIndex(k => k.Usb == 20)), root);
        var n = board.TranslatePoint(board.Screen(Keys.All.FindIndex(k => k.Usb == 88)), root);
        board.Actuate(26, true);
        board.Actuate(88, true);
        var held = ImageAt();
        Checks.Ok(!Region(rest, w, 17).SequenceEqual(Region(held, w, 17)), "rendered W");
        Checks.Ok(!Region(rest, n, 17).SequenceEqual(Region(held, n, 17)), "concurrent keypad press");
        Checks.Ok(Region(rest, q, 14).SequenceEqual(Region(held, q, 14)), "Q stays level");
        board.Actuate(26, false);
        var up = ImageAt();
        Checks.Ok(Region(rest, w, 17).SequenceEqual(Region(up, w, 17)) &&
                      Region(held, n, 17).SequenceEqual(Region(up, n, 17)),
                  "independent release");
        board.ClearKeys();
        Checks.Ok(Region(rest, n, 17).SequenceEqual(Region(ImageAt(), n, 17)), "clear after focus loss");
        Checks.Ok(Store.Json(cfg) == before && sel == -1 && !saver.IsEnabled, "press never edits");
        board.Motion = true;
        int[] cycle = new int[104];
        var levels = new Color[104];
        foreach (int mode in Effects.All)
        {
            foreach (bool multi in new[] { true, false })
            {
                var light = new Light { Mode = mode, Multi = multi, Color = "#FF0066" };
                var pulses = new Board.Reactions();
                pulses.Strike(mode, Keys.All.FindIndex(x => x.Name == "G"), 1.21);
                for (int i = 0; i < 104; i++)
                {
                    levels[i] = Board.Preview(light, i, 0);
                    cycle[i] = Board.EdgeLight(light, i, 0);
                }
                var off = Region(Board.Photo.Shade(levels, Locks.None, cycle), new Point(810, 355), 270);
                for (int i = 0; i < 104; i++)
                {
                    levels[i] = Effects.Reactive(mode) ? pulses.At(light, i, 1.26) : Board.Preview(light, i, 1.26);
                    cycle[i] = Board.EdgeLight(light, i, 1.26);
                }
                var live = Region(Board.Photo.Shade(levels, Locks.None, cycle), new Point(810, 355), 270);
                Checks.Ok(off.SequenceEqual(live) == (mode == 6), "light over time " + mode + " multi=" + multi);
            }
        }
        var unlit = new Color[104];
        var noLight = Region(Board.Photo.Shade(unlit, Locks.None, cycle), new Point(810, 355), 270);
        Array.Clear(cycle, 0, 104);
        Checks.Ok(
            noLight.SequenceEqual(Region(Board.Photo.Shade(unlit, Locks.None, cycle), new Point(810, 355), 270)),
            "no glow at zero");
    }
    internal void UiChecks(bool render)
    {
        LockChecks();
        PressChecks();
        if (render)
            Picture("Apas");
        LayoutAt();
        var original = board.Camera;
        Checks.LightChecks();
        for (int n = 0; n < 104; n++)
        {
            var cap = KeyboardPhoto.Keys3D[n];
            var bounds = cap.Outline.Bounds;
            Checks.Ok(cap.Outline.FillContains(cap.Center) && cap.HitArea.FillContains(cap.Center), "contour " + n);
            Checks.Ok(KeyboardPhoto.Bounds.Contains(cap.HitArea.Bounds), "body " + n);
            for (int side = 0; side < 4; side++)
            {
                var p = new Point((side % 2 == 0 ? bounds.Left : bounds.Right) + (side % 2 == 0 ? .04 : -.04),
                                  (side < 2 ? bounds.Top : bounds.Bottom) + (side < 2 ? .04 : -.04));
                Checks.Ok(board.Hit(original.Transform(p)) == n, "edge " + n + " " + side);
            }
        }
        foreach (var p in new[] { new Point(588, 215), new Point(659, 108), new Point(85, 107), new Point(390, 92) })
        {
            Checks.Ok(board.Hit(original.Transform(KeySurface.Local(p.X, p.Y))) == -1, "nonkey " + p);
        }
        for (int i = 0; i < 104; i++)
        {
            board.Zoom(i, false);
            var pt = board.Screen(i);
            Checks.Ok(board.Hit(pt) == i && new Rect(board.RenderSize).Contains(pt), "zoom " + i);
            board.Zoom(-1, false);
            Checks.Ok(board.Hit(board.Screen(i)) == i &&
                          (board.Camera.Transform(new Point(0, 0)) - original.Transform(new Point(0, 0))).Length <
                              .001,
                      "back");
        }
        Choose(Keys.All.FindIndex(k => k.Name == "W"), false);
        board.Motion = true;
        board.Zoom(sel);
        board.Advance(.5);
        if (render)
            Picture("Mid");
        board.Advance(1);
        if (render)
            Picture("Zoom");
        Assign(new Binding { Kind = "media", Code = 0xcd });
        Choose(Keys.All.FindIndex(k => k.Name == "Num Enter"), false);
        board.Advance(1);
        if (render)
            Picture("ZoomRight");
        Choose(-1, false);
        board.Advance(1);
        Navigate(1);
        EditLight(l => l.Mode = 20);
        Choose(0, false);
        ApplyColor("#EFEFEF");
        Checks.Ok(P.Light.Colors[0] == "#EFEFEF", "paint");
        Undo(true);
        Checks.Ok(P.Light.Colors[0] == "#60EDAF", "undo");
        Undo(false);
        Checks.Ok(P.Light.Colors[0] == "#EFEFEF", "redo");
        if (render)
            Picture("Paint");
        P.Light.Mode = 1;
        RefreshPanel();
        LayoutAt();
        var view = board.Camera;
        var button = Find(Modes[0]);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        LayoutAt();
        Checks.Ok(choosingMode && board.Camera == view && Children<Button>(panel).Count() == Effects.All.Length + 1,
                  "effects stay below keyboard");
        if (render)
            Picture("Chooser");
        RefreshPanel();
        P.Macros.Add(Checks.Sample());
        Simulate(true);
        for (int j = 0; j < 2; j++)
        {
            cfg.Dark = j == 0;
            cfg.English = j == 1;
            for (int i = 0; i < 6; i++)
            {
                Navigate(i);
                LayoutAt(1170, 700);
                var bottom = (Border)((Grid)root.Children[0]).Children[2];
                Checks.Ok(!Children<TextBlock>(bottom).Any(x => x.Text.Contains("Lock")), "no Lock labels in footer");
                string title = T("Клавиши|Подсветка|Макросы|Профили|Устройство|Настройки",
                                 "Keys|Lighting|Macros|Profiles|Device|Settings")
                                   .Split('|')[i];
                Checks.Ok(!Children<TextBlock>(page).Any(x => x.Text == title), "no repeated tab title " + title);
                Checks.Ok(root.DesiredSize.Width <= 1170 && root.DesiredSize.Height <= 700, "size");
                if (render)
                    Picture((j == 1 ? "EN" : "RU") + i, 1170, 700);
            }
        }
        CloseDevice();
    }
}
internal static partial class Checks
{
    static int count;
    static int[] Expose(Color[] palette)
    {
        var b = Board.Photo.Shade(palette);
        var px = new int[b.PixelWidth * b.PixelHeight];
        b.CopyPixels(px, 4 * b.PixelWidth, 0);
        return px;
    }
    // Compare the rendered lamp response against fixed positions in the source photograph.
    static double Delta(int[] basePixels, int[] px, Rect region)
    {
        var bounds = KeyboardPhoto.Bounds;
        var box = KeySurface.Local(region);
        int w = 2422, h = 691;
        int x0 = (int)((box.X - bounds.X) / bounds.Width * w), y0 = (int)((box.Y - bounds.Y) / bounds.Height * h);
        int x1 = (int)((box.Right - bounds.X) / bounds.Width * w),
            y1 = (int)((box.Bottom - bounds.Y) / bounds.Height * h);
        double total = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                total += (px[y * w + x] & 255) - (basePixels[y * w + x] & 255);
        return total / ((x1 - x0) * (y1 - y0));
    }
    internal static void LightChecks()
    {
        var lamps = Enumerable.Repeat(Colors.Black, 104).ToArray();
        var dark = Expose(lamps);
        var bright = Expose(Enumerable.Repeat(Colors.White, 104).ToArray());
        for (int i = 0; i < 104; i++)
        {
            var face = KeyboardPhoto.Keys3D[i].Face;
            var legend = face;
            legend.Inflate(-1, -1);
            double level = Delta(dark, bright, legend);
            Ok(level > .35, "transmission " + Keys.All[i].Name + " " + level);
        }
        var w = Keys.All.FindIndex(c => c.Name == "W");
        lamps[w] = Colors.Blue;
        var single = Expose(lamps);
        Func<double, double, double, double, double> measure = (x, y, width, height) =>
            Delta(dark, single, new Rect(x, y, width, height));
        double rear = measure(122, 162.5, 12, 3), front = measure(122, 190, 12, 2.5),
               left = measure(111.7, 167, 5.3, 10), right = measure(139.4, 167, 5.5, 10);
        Console.WriteLine("W response. Top {0:F2}, bottom {1:F2}, sides {2:F2}/{3:F2}", rear, front, left, right);
        Ok(rear > 16 && rear > front * 2 && left > 10 && right > 10, "direction");
        Ok(measure(120, 169, 8, 8) > 20 && measure(130, 172, 6, 7) > 20, "W and Cyrillic counterpart");
        Ok(measure(88, 169, 14, 10) < .5 && measure(153, 169, 14, 10) < .5, "adjacent letters not lit");
        lamps[w] = Colors.Black;
        lamps[Keys.All.FindIndex(c => c.Usb == 44)] = Colors.White;
        single = Expose(lamps);
        Ok(measure(246, 259, 14, 3) > measure(185, 259, 14, 3) * 4, "spacebar source");
        lamps = Enumerable.Repeat(Colors.Black, 104).ToArray();
        lamps[Keys.All.FindIndex(c => c.Usb == 88)] = Colors.White;
        single = Expose(lamps);
        Ok(measure(736, 250, 16, 6) > measure(736, 230, 16, 6) * 2, "numpad enter");
        Ok(dark.SequenceEqual(Expose(Enumerable.Repeat(Colors.Black, 104).ToArray())), "no residual colour");
    }
    internal static void Ok(bool check, string name)
    {
        if (!check)
            throw new Exception(name);
        count++;
    }
    internal static void Reject(Action a, string name)
    {
        try
        {
            a();
        }
        catch
        {
            count++;
            return;
        }
        throw new Exception("Did not reject " + name);
    }
    internal static Macro Sample()
    {
        var m = new Macro { Name = "Ctrl + C", Repeat = 2 };
        foreach (var k in new[] { 224, 6, -6, -224 })
            m.Steps.Add(new Stroke { Key = Math.Abs(k), Down = k > 0, Delay = 50 });
        return m;
    }
    static void Core()
    {
        Ok(Keys.All.Count == 104 && Keys.All.Select(k => k.Index).Distinct().Count() == 104, "layout");
        foreach (var a in Keys.All)
            foreach (var b in Keys.All)
                if (a != b)
                {
                    var r = a.Bounds;
                    r.Inflate(-.01, -.01);
                    if (r.IntersectsWith(b.Bounds))
                        throw new Exception(a.Name + " and " + b.Name);
                }
        foreach (bool alt in new[] { false, true })
        {
            var w = new SimWire(alt);
            var q = new Protocol(w);
            var b = q.ReadAll();
            Ok(Codec.FactoryLayout(b, false) && w.Writes == 0 && !Codec.Legacy(b), "read");
            var p = new Profile { Slot = 2 };
            p.Macros.Add(Sample());
            p.Light.Mode = 20;
            p.Bind(4, new Binding { Kind = "macro", Value = p.Macros[0].Id });
            p.Bind(5, new Binding { Code = 8, Mods = 3 });
            p.Bind(6, new Binding { Kind = "media", Code = 0xcd });
            var t = Codec.Plan(b, p, Part.All, false, false);
            Ok(b.Changed(t) == Part.All, "delta");
            Reject(() => q.Apply(b, t, Part.Light,
                                 z =>
                                 {}),
                   "denied");
            Ok(w.Writes == 0, "zero");
            Snapshot backed = null;
            q.Apply(b, t, Part.All, z => backed = z.Clone());
            Ok(q.ReadAll().Same(t) && backed.Same(b) && t.Data[28 + 84] == 179, "write");
            int unknown;
            var v = Codec.Extract(t, 2, false, out unknown);
            Ok(unknown == 0 && v.Get(4).Kind == "macro" && v.Get(6).Code == 0xcd && v.Macros.Count == 2, "decode");
            q.Apply(t, b, Part.All,
                    z =>
                    {});
            Ok(q.ReadAll().Same(b), "restore");
            w.Drop = true;
            Reject(() => q.Apply(b, t, Part.All,
                                 z =>
                                 {}),
                   "verify");
            w.Drop = false;
            w.Fault = 8;
            Reject(() => q.Apply(b, t, Part.All,
                                 z =>
                                 {}),
                   "fault");
            w.Fault = -1;
            Ok(q.ReadAll().Same(b), "no commit after a failed transfer");
            w.Memory.Data[9] = 12;
            Reject(() => q.Apply(b, t, Part.All,
                                 z =>
                                 {}),
                   "stale");
        }
    }
    sealed class Noisy : IWire
    {
        readonly SimWire sim = new SimWire();
        public string Identity
        {
            get {
                return sim.Identity;
            }
        }
        public bool Sim
        {
            get {
                return true;
            }
        }
        public int Error;
        public byte[] Exchange(byte[] request)
        {
            var r = sim.Exchange(request);
            if (Error == 0)
            {
                r[10]++;
                return r;
            }
            if (Error == 1)
                r[3] = 5;
            if (Error == 2)
                r[4] = 45;
            if (Error == 3)
                r[5] = 8;
            if (Error == 4)
                r[7] = 255;
            if (Error == 5)
                r[0] = 1;
            var sum = Protocol.Sum(r);
            r[1] = (byte)sum;
            r[2] = (byte)(sum >> 8);
            return r;
        }
        public void Dispose() {}
    }
    sealed class Echo0103 : IWire
    {
        readonly SimWire sim = new SimWire(true);
        internal int Corrupt = -1, Calls;
        public string Identity { get { return sim.Identity; } }
        public bool Sim { get { return true; } }
        public void Dispose() { sim.Dispose(); }
        internal Echo0103()
        {
            var b = sim.Memory;
            b.Identity = "320F:5000:0103:TEST";
            b.Config[8] = 3;
            b.Config[11] = 80;
            // Factory usages by controller column, independent of the editor's LED order.
            int[] usb = {
                41, 53, 43, 57, 225, 224, 83, -1,   58, 30, 20,  4,  -1, 227, 84, -1,
                59, 31, 26, 22,  29, 226, 85, -1,   60, 32,  8,  7,  27,  -1, 86, -1,
                61, 33, 21,  9,   6,  -1, 95, -1,   62, 34, 23, 10,  25,  44, 96, -1,
                63, 35, 28, 11,   5,  -1, 97, -1,   64, 36, 24, 13,  17,  -1, 92, -1,
                65, 37, 12, 14,  16,  -1, 93, -1,   66, 38, 18, 15,  54, 230, 94, -1,
                67, 39, 19, 51,  55,   0, 87, -1,   68, 45, 47, 52,  56, 101, 90, -1,
                69, 46, 48, -1,  -1, 228, 91, -1,   70, 42, 49, 40, 229,  80, 98, -1,
                71, 73, 76, 75,  82,  81, 99, -1,   72, 74, 77, 78,  89,  79, 88, -1
            };
            for (int s = 0; s < 3; s++)
            {
                b.Maps[s] = new byte[512];
                for (int j = 0; j < 8; j++)
                    new byte[] { 208, 162, (byte)(j + 1) }.CopyTo(b.Maps[s], 3 * (8 * j + 7));
                for (int i = 0; i < usb.Length; i++)
                    if (usb[i] >= 0)
                        (usb[i] == 0 ? new byte[] { 5, 2, 2 } : Codec.Key(usb[i])).CopyTo(b.Maps[s], 3 * i);
                b.Data[s * 42 + 4] = 255;
                b.Leds[s][3 * 64] = 123;
            }
        }
        public byte[] Exchange(byte[] request)
        {
            var r = sim.Exchange(request);
            if (sim.Writes != 0)
                throw new Exception("Unexpected write");
            r[1] = request[1];
            r[2] = request[2];
            if (++Calls == 2 && Corrupt >= 0)
                r[Corrupt] ^= 1;
            return r;
        }
    }
    static void Check0103()
    {
        var w = new Echo0103();
        var b = new Protocol(w).ReadAll();
        Ok(!Codec.Legacy(b) && Codec.FactoryLayout(b, false), "0103 factory");
        Ok(Codec.CompatibleLayout(b, false), "0103 signature");
        var probe = Editor.MarkerTest(b, false);
        Ok(probe.Changed(b) == Part.Keys, "marker test changes only keys");
        for (int i = 0; i < 12; i++)
            Ok(probe.Maps[b.Active][(i + 1) * 24 + 2] == 104 + i, "physical F key " + i);
        Ok(Host.ValidTarget("https://example.org/") && Host.ValidTarget(typeof(Checks).Assembly.Location) &&
           !Host.ValidTarget("javascript:alert(1)") && !Host.ValidTarget("file:///C:/unknown"), "Windows targets");
        var verified = Store.Copy(new Editor.Pairing { Identity = b.Identity, Format = 1, FunctionKeys = true });
        Ok(verified.FunctionKeys && verified.Matches(b.Identity) && !verified.Matches(b.Identity + "2"),
           "remember markers for paired device only");
        var paired = new Editor.Pairing { Identity = b.Identity, Format = 1 };
        Ok(paired.Matches(b.Identity) && !paired.Matches(b.Identity + "2"), "pairing scoped to container");
        paired.Format++;
        Ok(!paired.Matches(b.Identity), "unknown pairing version");
        var auto = new Profile { Slot = 1 };
        var sample = Sample();
        auto.Macros.Add(sample);
        var first = Codec.Plan(b, auto, Part.All, false, false, true);
        Ok(first.Active == 1 && MacroCodec.Parse(first.Macros).Count == 1, "auto library");
        auto.Bind(4, new Binding { Kind = "macro", Value = sample.Id });
        var second = Codec.Plan(first, auto, Part.All, false, false, true);
        Ok(second.Maps[1][33] == 5 && second.Changed(first) == Part.Keys, "auto binding");
        sample.Repeat++;
        var third = Codec.Plan(second, auto, Part.All, false, false, true);
        Ok(third.Changed(second) == Part.Macros && MacroCodec.Parse(third.Macros).Count == 1, "edit in place");
        auto.Slot = 2;
        sample.Repeat++;
        var fourth = Codec.Plan(third, auto, Part.All, false, false, true);
        Ok(MacroCodec.Parse(fourth.Macros).Count == 2 && fourth.Maps[1][35] == 0 &&
           fourth.Maps[2][35] == 1 && fourth.Active == 2, "auto shared macro pool");
        Ok(Codec.Plan(fourth, auto, Part.All, false, false, true).Same(fourth), "reconnect no rewrite");
        foreach (var map in fourth.Maps)
            map[33] = 0;
        Ok(Codec.CompatibleLayout(fourth, false) && !Codec.FactoryLayout(fourth, false), "three edited slots");
        fourth.Maps[2][21] = 0;
        Ok(!Codec.CompatibleLayout(fourth, false), "wrong model signature");
        Ok(Keys.All.Select(k => Codec.KeyIndex(b, k, false)).Distinct().Count() == 104, "0103 indices");
        for (int i = 0; i < 3; i++)
        {
            int unknown;
            var p = Codec.Extract(b, i, false, out unknown);
            Ok(unknown == 0 && p.Map.Count == 0 && p.Light.Colors[Keys.All.IndexOf(Keys.By[4])] == "#7B0000",
               "0103 LED order");
            Ok(Codec.Plan(b, p, Part.All & ~Part.Active, false, false).Same(b), "0103 unchanged");
            p.Bind(4, new Binding { Code = 5 });
            var t = Codec.Plan(b, p, Part.Keys, false, false);
            Ok(t.Maps[i][3 * 11 + 2] == 5 && t.Changed(b) == Part.Keys, "0103 key order");
        }
        foreach (var map in b.Maps)
            map[3 * 85] = 0;
        Ok(!Codec.FactoryLayout(b, false), "0103 unknown Fn");
        foreach (int i in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 20 })
            Reject(() => new Protocol(new Echo0103 { Corrupt = i }).ReadAll(), "0103 read mismatch " + i);
    }
    static void Extra()
    {
        Check0103();
        var data = Protocol.Packet(3, 0, 44);
        Ok(data.Length == 64 && data.Take(8).SequenceEqual(new byte[] { 4, 47, 0, 3, 44, 0, 0, 0 }) &&
               data.Skip(8).All(z => z == 0),
           "config vector");
        var rgb = Protocol.Packet(17, 512 + 3 * 86, 3, new byte[] { 255, 32, 96 });
        Ok(rgb.Take(11).SequenceEqual(new byte[] { 4, 152, 1, 17, 3, 2, 3, 0, 255, 32, 96 }), "RGB vector");
        Reject(() => Protocol.Packet(5, 0, 57), "oversize");
        for (int i = 0; i < 6; i++)
            Reject(() => new Protocol(new Noisy { Error = i }).ReadAll(), "bad answer " + i);
        Ok(ApasHid.Matches(@"\\?\hid#vid_0c45&pid_5004&mi_01&col04#1"), "id");
        Ok(!ApasHid.Matches(@"\\?\hid#vid_0c45&pid_5004&mi_00#1"), "boot");
        Ok(!ApasHid.Matches(@"\\?\hid#vid_0c45&pid_5000&mi_01&col04#1"), "wrong VID/PID pair");
        var w = new SimWire();
        var q = new Protocol(w);
        var b = q.ReadAll();
        var p = new Profile();
        var m = Sample();
        p.Macros.Add(m);
        var target = Codec.Plan(b, p, Part.Light, false, false);
        Reject(() => q.Apply(b, target, Part.All,
                             z =>
                             { throw new IOException(); }),
               "cannot backup");
        Ok(w.Writes == 0, "no backup no write");
        var bad = b.Clone();
        bad.Config[2] ^= 1;
        Reject(() => q.Apply(b, bad, Part.All,
                             z =>
                             {}),
               "protected byte");
        var legacy = b.Clone();
        foreach (var map in legacy.Maps)
        {
            Codec.Key(49).CopyTo(map, 225);
            Array.Clear(map, 165, 3);
        }
        Ok(Codec.Legacy(legacy) && Codec.FactoryLayout(legacy, true), "legacy");
        p.Bind(49, new Binding { Kind = "off" });
        p.Light.Mode = 20;
        var t = Codec.Plan(legacy, p, Part.All, true, false);
        Ok(t.Maps[0][225] == 0 && t.Leds[0][225] == 96 && t.Leds[0][165] == 0, "legacy LED");
        p.Bind(49, null);
        var sig = Sample();
        sig.Steps.RemoveAt(0);
        Reject(() => MacroCodec.Build(new List<Macro> { sig }), "unbalanced");
        sig = Sample();
        sig.Steps[1].Delay = 31;
        Reject(() => MacroCodec.Build(new List<Macro> { sig }), "delay");
        sig = Sample();
        sig.Steps = Enumerable.Range(0, 64).SelectMany(i => Sample().Steps).ToList();
        Reject(() => MacroCodec.Build(new List<Macro> { sig }), "too long");
        p.Bind(4, new Binding { Kind = "text", Value = "Клавиатура" });
        Reject(() => Codec.Plan(b, p, Part.Keys, false, false), "no Windows");
        Ok(Codec.Plan(b, p, Part.Light, false, false).Changed(b) == Part.Light, "light only");
        for (int i = 5; i <= 15; i++)
            p.Bind(i, new Binding { Kind = "text", Value = i.ToString() });
        var marked = Codec.Plan(b, p, Part.Keys, false, true);
        for (int i = 4; i <= 15; i++)
            Ok(marked.Maps[0][Keys.By[i].Index * 3 + 2] == 100 + i, "marker " + i);
        p.Bind(16, new Binding { Kind = "text", Value = "limit" });
        Reject(() => p.Validate(), "max bindings");
        p.Map.Clear();
        p.Bind(4, new Binding { Kind = "macro", Value = m.Id });
        for (int i = 0; i < 104; i++)
            p.Light.Colors[i] = "#" + (0x100000 + 4297 * i).ToString("X6");
        foreach (bool alt in new[] { false, true })
            for (int slot = 0; slot < 3; slot++)
            {
                var proto = new Protocol(new SimWire(alt));
                p.Slot = slot;
                var before = proto.ReadAll();
                var planned = Codec.Plan(before, p, Part.All, false, false);
                proto.Apply(before, planned, Part.All,
                            z =>
                            {});
                var after = proto.ReadAll();
                int other;
                var restored = Codec.Extract(after, slot, false, out other);
                Ok(other == 0 && after.Active == slot && p.Light.Colors.SequenceEqual(restored.Light.Colors) &&
                       restored.Macros.Count == 1,
                   "all colours " + slot);
                Ok(Codec.Plan(after, restored, Part.All, false, false).Same(after), "idempotence");
                for (int s = 0; s < 3; s++)
                    if (s != slot)
                        Ok(before.Maps[s].SequenceEqual(after.Maps[s]) && before.Leds[s].SequenceEqual(after.Leds[s]),
                           "other slot " + s);
            }
        foreach (int i in Effects.All.Where(id => id != 20))
        {
            var l = new Light { Mode = i };
            bool moved = Enumerable.Range(0, 104).Any(n => Board.Preview(l, n, 0) != Board.Preview(l, n, .61));
            Ok(moved == (i != 6 && !Effects.Reactive(i)), "automatic or triggered " + i);
            l.Brightness = 0;
            Ok(Enumerable.Range(0, 104).All(n => Board.Preview(l, n, 1) == Colors.Black), "dark " + i);
        }
        var path = Path.GetFullPath("artifacts/tests-" + Guid.NewGuid().ToString("N"));
        string old = Store.Root;
        try
        {
            Store.Root = path;
            var file = Path.Combine(path, "profile.json");
            Store.Put(file, p);
            Ok(Store.Json(p) == Store.Json(Store.Import(file)), "JSON round trip");
            Store.Put(file, new { Format = 1, Model = "K535-KR", Light = new Light(), Map = new object() });
            Reject(() => Store.Import(file), "incomplete");
            p.Light.Colors[95] = "FFFFFF";
            Store.Put(file, p);
            Reject(() => Store.Import(file), "invalid RGB");
            Store.Put(file, b);
            var snap = Store.Read<Snapshot>(file);
            string backup = "unit-" + snap.Fingerprint() + ".json";
            Editor.ValidateBackup(snap, backup, b);
            snap.Data[1]++;
            Reject(() => Editor.ValidateBackup(snap, backup, b), "edited backup");
            var cfg = new Settings();
            cfg.W = 1110;
            cfg.H = 740;
            cfg.Tray = cfg.StartHidden = true;
            File.WriteAllText(Store.FileName, Store.Json(cfg).Replace("\"Placement\":null,", ""));
            var oldConfig = Store.Load();
            Ok(oldConfig.Placement == null && oldConfig.W == 1110 && oldConfig.H == 740 && oldConfig.StartHidden &&
                   oldConfig.Tray,
               "legacy size and tray preferences");
            var pos = new WindowPlacement { Left = -1400, Top = 85.5, Width = 1168, Height = 765, Maximized = true };
            cfg.Placement = pos;
            Store.Save(cfg);
            var readback = Store.Load();
            Ok(Store.Json(readback.Placement) == Store.Json(pos) && readback.Tray && readback.StartHidden,
               "placement JSON");
            Rect chosen;
            var primary = new Rect(0, 0, 1920, 1040);
            var secondary = new Rect(-1600, 0, 1600, 960);
            var screens = new[] { primary, secondary };
            Ok(pos.Fit(screens, out chosen) == new Rect(-1400, 85.5, 1168, 765) && chosen == secondary,
               "left display");
            Ok(pos.Fit(new[] { primary }, out chosen) == new Rect(376, 137.5, 1168, 765), "lost monitor");
            pos.Left = -568;
            Ok(pos.Fit(screens, out chosen).Left == -568, "spanning displays");
            pos.Left = 1740;
            pos.Top = 947;
            Ok(pos.Fit(screens, out chosen) == new Rect(752, 275, 1168, 765), "resolution change");
            var small = new Rect(31, 22, 805, 535);
            Ok(pos.Fit(new[] { small }, out chosen) == small, "small work area");
            Ok(!new WindowPlacement { Width = double.NaN, Height = 740 }.Valid, "invalid coordinates");
            cfg.Dark = false;
            Store.Save(cfg);
            Ok(!Store.Load().Dark, "save");
            File.WriteAllText(Store.FileName, "{\"Format\":1}");
            Ok(Store.Load().Dark && Store.Notice == "bak", "backup fallback");
        }
        finally
        {
            Store.Root = old;
            Store.Notice = "";
        }
        var registration = StartupRegistration.ForProgram(true);
        registration.Set(true);
        Ok(registration.Enabled(), "startup on");
        registration.Set(false);
        Ok(!registration.Enabled(), "startup off");
        string entry = null;
        var exePath = @"D:\Каталог с пробелом\KeyboardControl.exe";
        var reg = new StartupRegistration(exePath, () => entry, v => entry = v);
        reg.Set(true);
        Ok(entry == "\"" + exePath + "\" --autostart", "quoted startup path");
        entry = "another install";
        Reject(() => reg.Set(false), "do not remove other copy");
        Reject(() => reg.Set(true), "do not replace other copy");
        Ok(entry == "another install", "foreign startup intact");
        foreach (int size in new[] { 16, 20, 24, 32, 48, 64 })
            foreach (Color color in new[] { Colors.White, Colors.Black })
            {
                var icon = TrayIcon.Symbol(size, color);
                var px = new int[size * size];
                icon.CopyPixels(px, 4 * size, 0);
                Ok(px[0] == 0 && px.Any(pixel => (pixel >> 24 & 255) > 225) &&
                       (px[(size * 10 / 16) * size + size / 2] >> 24 & 255) > 85,
                   "tray glyph " + size);
                var h = TrayIcon.CreateSymbol(size, color);
                Ok(h != IntPtr.Zero && TrayIcon.DestroyIcon(h), "native icon " + size);
            }
        foreach (int code in new[] { 0x205, 0x7B, 0x401 })
            Ok(TrayIcon.OpensMenu(code), "tray menu " + code);
        foreach (int code in new[] { 0x200, 0x201, 0x202, 0x203, 0x400 })
            Ok(!TrayIcon.OpensMenu(code), "no menu for hover or left button " + code);
    }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            Core();
            Extra();
            var window = new Editor(new Settings(), true);
            if (args.Contains("movie"))
                window.Movie(args);
            else
            {
                new Editor(new Settings(), true).VerifyPicker(args.Contains("render"));
                EffectsTest();
                new Editor(new Settings(), true).VerifyEffectUI();
                new Editor(new Settings(), true).ResizePixels();
                window.UiChecks(args.Contains("render"));
                new Editor(new Settings(), true).VerifyOverview();
                new Editor(new Settings(), true).VerifySettings();
                Editor.VerifyRefresh();
            }
            Console.WriteLine("PASS " + count);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
