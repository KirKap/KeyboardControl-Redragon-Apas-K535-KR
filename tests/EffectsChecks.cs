using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Board
{
    internal void VerifyHoverLoop()
    {
        int g = Keys.All.FindIndex(k => k.Name == "G");
        int h = Keys.All.FindIndex(k => k.Name == "H");
        Profile = new Profile();
        PreviewTime = 0;
        foreach (int id in Effects.All.Where(Effects.Reactive))
        {
            var light = new Light { Mode = id, Color = "#FF0000", Brightness = 5, Multi = false };
            Profile.Light = light;
            var idle = new Reactions();
            idle.Select(id);
            Ripples.Select(id);
            foreach (int speed in new[] { 0, 3, 5 })
            {
                light.Speed = speed;
                TryEffect(Store.Copy(light));
                // Sample multiple periods without any further pointer or keyboard events.
                int increases = 0;
                int previous = 0;
                for (int i = 0; i <= 300; i++)
                {
                    double now = i * .05;
                    var frame = PrepareReactions(id, now);
                    int level = frame.At(light, id == 14 ? h : g, now).R;
                    if (level > previous)
                        increases++;
                    previous = level;
                }
                Checks.Ok(increases >= 3, "hover repeats " + id + " speed " + speed);
                TryEffect(null);
                Checks.Ok(PrepareReactions(id, 18) == Ripples && Ripples.At(light, g, 18) == idle.At(light, g, 18),
                          "hover stays separate " + id);
            }
        }
        var demo = new Light { Mode = Effects.Ripple, Multi = false, Color = "#FFFFFF" };
        TryEffect(demo);
        Pause(false);
        Checks.Ok(PrepareReactions(demo.Mode, 10).At(demo, g, 10) == Colors.Black, "paused hover does not retrigger");
        Pause(true);
        Motion = false;
        Checks.Ok(PrepareReactions(demo.Mode, 11).At(demo, g, 11) == Colors.Black,
                  "motion preference blocks repeats");
        Motion = true;
        Checks.Ok(PrepareReactions(demo.Mode, 12).At(demo, g, 12) != Colors.Black, "hover resumes");
        TryEffect(null);
    }
    internal Color HoverLamp(int n) { return lamps[n]; }
}

internal static partial class Checks
{
    static int KeyIndex(string name) { return Keys.All.FindIndex(k => k.Name == name); }
    internal static void EffectsTest()
    {
        new Board().VerifyHoverLoop();
        Ok(Effects.All.SequenceEqual(Enumerable.Range(1, 16).Concat(new[] { 18, 20 })) && !Effects.Onboard(17) &&
               Effects.Groups.SelectMany(group => group).All(Effects.Onboard) &&
               Effects.Groups[1].SequenceEqual(new[] { 7, 8, 9, 14 }),
           "only onboard effects");
        var b = new Protocol(new SimWire()).ReadAll();
        foreach (var id in Effects.All)
        {
            var l = new Light { Mode = id, Brightness = 5 };
            var p = new Profile { Light = l };
            p.Validate();
            Ok(Codec.Plan(b, p, Part.Light, false, false).Data[0] == id, "original byte " + id);
            foreach (bool multi in new[] { true, false })
            {
                var memory = new Board.Reactions();
                var g = KeyIndex("G");
                l.Multi = multi;
                l.Brightness = 5;
                l.Color = "#4096FF";
                memory.Strike(id, g, 0);
                Func<int, double, Color> sample = (i, t) =>
                    Effects.Reactive(id) ? memory.At(l, i, t) : Board.Preview(l, i, t);
                var all = Enumerable.Range(0, 104);
                var initial = all.Select(i => sample(i, 0)).ToArray();
                Ok(initial.Any(c => c != Colors.Black), "visible " + id + " " + multi);
                if (id != 6 && id != 14 && id != 20)
                    Ok(all.Any(i => sample(i, .43) != initial[i] || sample(i, 1.37) != initial[i]),
                       "movement " + id + " " + multi);
                l.Brightness = 0;
                Ok(all.All(i => sample(i, .05) == Colors.Black), "brightness off " + id);
                if (!multi && (id == 11 || id == 12 || id == 18))
                {
                    l.Brightness = 5;
                    l.Color = "#000000";
                    Ok(all.All(i => sample(i, 0) == initial[i]) && initial.Distinct().Count() > 1, "fixed rainbow " + id);
                    Ok(Codec.Plan(b, p, Part.Light, false, false).Data[4] != 0 && !l.Multi, "rainbow preference " + id);
                }
                else if (!multi && id != 20)
                {
                    l.Brightness = 5;
                    l.Color = "#000000";
                    Ok(all.All(i => sample(i, .05) == Colors.Black), "black off " + id);
                }
            }
        }
        Ok(EffectFiles.Load("Examples/Ripple.json", new Light()).Mode == Effects.Ripple, "onboard ripple example");
        var night = EffectFiles.Load("Examples/Night.conf", new Light());
        Ok(night.Mode == 20 && night.Colors[KeyIndex("W")] == "#67EDAC" &&
               night.Colors[KeyIndex("Num Enter")] == "#438AFF",
           "custom example");
        var wave = new Board.Reactions();
        var cross = new Light { Mode = Effects.Ripple, Multi = false, Color = "#00FF00", Brightness = 5, Speed = 3 };
        Func<string, double, int> green = (name, t) => wave.At(cross, KeyIndex(name), t).G;
        wave.Strike(cross.Mode, KeyIndex("G"), 0);
        Ok(green("G", 0) == 255 && green("H", 0) == 0, "origin only");
        foreach (string k in new[] { "F", "H", "T", "V" })
            Ok(green(k, .10) > 75, "four-way ray " + k + " " + green(k, .1));
        Ok(green("R", .14) > 0 && green("N", .14) > 0 && green("J", .1) == 0 && green("J", .19) > 200,
           "radial spread and delayed arrival");
        Ok(green("G", .43) == 0 && green("L", .43) > 120, "source fades while rays travel");
        wave.Strike(cross.Mode, KeyIndex("Num 5"), .40);
        Ok(green("Num 5", .43) > 200 && green("L", .43) > 120, "concurrent strokes");
        Ok(green("Num 5", 4.99) == 0 && green("L", 4.99) == 0, "tail expires");
        wave.Clear();
        wave.Strike(cross.Mode, KeyIndex("G"), 0);
        cross.Speed = 5;
        int slow = green("K", .16);
        cross.Speed = 0;
        Ok(slow == 0 && green("K", .16) > 160, "speed affects arrival");
        wave.Clear();
        Ok(green("G", 0) == 0, "clear");
        var path = Path.GetFullPath("artifacts/effect-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        string json = Path.Combine(path, "lighting.json");
        string conf = Path.Combine(path, "lighting.conf");
        var current = new Light { Mode = 1 };
        foreach (var l in Effects.All.Select(mode => new Light { Mode = mode, Color = "#0123FF", Speed = 4,
                                                                 Brightness = 2, Direction = 2, Multi = false }))
        {
            Store.Put(json, EffectFiles.Pack(l));
            var actual = EffectFiles.Load(json, current);
            // Reflection can enumerate fields in a different order after a collection.
            Ok(actual.Mode == l.Mode && actual.Brightness == l.Brightness && actual.Speed == l.Speed &&
                   actual.Direction == l.Direction && actual.Color == l.Color && actual.Multi == l.Multi &&
                   actual.Colors.SequenceEqual(l.Colors),
               "round-trip " + l.Mode);
        }
        Store.Put(json, new Profile { Light = cross, Name = "Source" });
        Ok(EffectFiles.Load(json, current).Mode == Effects.Ripple, "lighting-only profile import");
        Store.Put(json, new { rgb_matrix = new { animations = new { digital_rain = true } } });
        Reject(() => EffectFiles.Load(json, current), "unsupported animation list");
        foreach (int removed in Enumerable.Range(1001, 50))
        {
            var old =
                new Profile { Name = "Old", Light = new Light { Mode = removed, Color = "#1095FA", Brightness = 2 } };
            Store.Put(json, old);
            Reject(() => EffectFiles.Load(json, current), "no legacy effect " + removed);
            Reject(() => Codec.Plan(b, old, Part.Light, false, false), "never send removed id " + removed);
            var migrated = Store.Import(json);
            Ok(migrated.Light.Mode == 6 && migrated.Light.Color == "#1095FA" && migrated.Light.Brightness == 2 &&
                   migrated.Name == "Old",
               "preserve old profile " + removed);
        }
        var rootBefore = Store.Root;
        try
        {
            Store.Root = path;
            var prefs = new Settings { Tray = true, Active = 1, Accent = "#7D8D9D" };
            prefs.Profiles[0].Light.Mode = 20;
            var previous = new Profile { Light = new Light { Mode = 1041 }, Name = "Favourite" };
            previous.Macros.Add(Sample());
            previous.Map["4"] = new Binding { Kind = "key", Code = 6 };
            previous.Light.Colors[88] = "#AABBCC";
            prefs.Profiles.Add(previous);
            Store.Put(Store.FileName, prefs);
            var loaded = Store.Load();
            Ok(loaded.Tray && loaded.Active == 1 && loaded.Accent == prefs.Accent && loaded.Profiles.Count == 2 &&
                   loaded.Profiles[0].Light.Mode == 20 && loaded.Profiles[1].Light.Mode == 6 &&
                   loaded.Profiles[1].Map["4"].Code == 6 && loaded.Profiles[1].Macros.Count == 1 &&
                   loaded.Profiles[1].Light.Colors[88] == "#AABBCC" &&
                   Store.Read<Settings>(Store.FileName).Profiles[1].Light.Mode == 1041,
               "old settings survive in memory, source file unchanged");
        }
        finally
        {
            Store.Root = rootBefore;
        }
        Store.Put(json, new { Format = 1, Kind = "KeyboardControl.Light", Light = new Light { Mode = 19 } });
        Reject(() => EffectFiles.Load(json, current), "unassigned firmware code");
        Store.Put(json, new { Format = 1, Kind = "KeyboardControl.Light",
                              Light = new Light { Colors = new[] { "#000000" } } });
        Reject(() => EffectFiles.Load(json, current), "short colour list");
        File.WriteAllLines(conf,
                           Keys.All.Select((k, i) => EffectFiles.Label(k) + "\t" + (0x330000 + i).ToString("X6")));
        var painted = EffectFiles.Load(conf, current);
        Ok(painted.Mode == 20 &&
               painted.Colors.Select((s, i) => s == "#" + (0x330000 + i).ToString("X6")).All(x => x),
           "ANSI 104 colour slots");
        File.WriteAllText(conf, "# test\nw ff0000\nNum_Return 00fF00\n");
        var partial = EffectFiles.Load(conf, painted);
        Ok(partial.Colors[KeyIndex("W")] == "#FF0000" && partial.Colors[KeyIndex("Num Enter")] == "#00FF00" &&
               partial.Colors[0] == painted.Colors[0] && current.Mode == 1,
           "merge partial custom keys");
        foreach (var bad in new[] { "# empty", "invalid 001122", "w ff0000\nW 123456", "Num_0 INVALID", "a fffe" })
        {
            File.WriteAllText(conf, bad);
            Reject(() => EffectFiles.Load(conf, current), "invalid or duplicate key");
        }
        if (File.Exists("artifacts/effects094/example.conf"))
        {
            var rgb = EffectFiles.Load("artifacts/effects094/example.conf", current);
            Ok(rgb.Colors[0] == "#FF1111" && rgb.Colors[KeyIndex("A")] == "#888888", "upstream rgb_keyboard example");
        }
    }
}

internal partial class Editor
{
    internal void VerifyEffectUI()
    {
        Navigate(1);
        var source = Keys.All.FindIndex(k => k.Name == "G");
        foreach (bool english in new[] { false, true })
        {
            cfg.English = english;
            Navigate(1);
            for (int group = 0; group < Effects.Groups.Length; group++)
            {
                ((Button)effectTabs.Children[group]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                LayoutAt(1170, 700);
                CheckControls();
                Checks.Ok(choosingMode && effectTabs.ActualWidth < board.ActualWidth * .44, "group bar clears cable");
                foreach (int id in Effects.Groups[group])
                {
                    var item = Children<Button>(panel).Single(b => (string)(b.Content as string) == EffectName(id));
                    Checks.Ok(item.IsEnabled && item.ActualWidth > 180, "effect in group " + id);
                    item.RaiseEvent(new System.Windows.Input.MouseEventArgs(
                        System.Windows.Input.Mouse.PrimaryDevice,
                        0) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent });
                    Checks.Ok(board.Audition != null && board.Audition.Mode == id && P.Light.Mode == 1,
                              "hover only " + id);
                    item.RaiseEvent(new System.Windows.Input.MouseEventArgs(
                        System.Windows.Input.Mouse.PrimaryDevice,
                        0) { RoutedEvent = System.Windows.Input.Mouse.MouseLeaveEvent });
                    Checks.Ok(board.Audition == null, "end hover");
                }
            }
            RefreshPanel();
        }
        cfg.English = false;
        Navigate(1);
        Find("От нажатия").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        board.Motion = true;
        board.PreviewTime = 0;
        var ripple = Find("Волна от клавиши");
        var savedProfile = Store.Json(cfg);
        ripple.RaiseEvent(
            new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,
                                                    0) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent });
        ImageAt();
        Checks.Ok(board.HoverLamp(source) != Colors.Black, "hover lights G immediately");
        board.PreviewTime = 1.8;
        board.InvalidateVisual();
        ImageAt();
        Checks.Ok(board.HoverLamp(source) == Colors.Black, "wave moved off G");
        board.PreviewTime = 2;
        board.InvalidateVisual();
        ImageAt();
        Checks.Ok(board.HoverLamp(source) != Colors.Black && Store.Json(cfg) == savedProfile,
                  "second wave on idle hover, no saved changes");
        ripple.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        board.PreviewTime = 6;
        ImageAt();
        Checks.Ok(board.Audition == null && board.HoverLamp(source) == Colors.Black, "choice ends automatic hover");
        LayoutAt(1170, 700);
        CheckControls();
        Checks.Ok(P.Light.Mode == Effects.Ripple && !choosingMode, "reachable ripple mode");
        board.Motion = true;
        board.PreviewTime = 1;
        string snapshot = Store.Json(cfg);
        var dark = SurfaceAt(1170, 700);
        Choose(source, false);
        var bright = SurfaceAt(1170, 700);
        Checks.Ok(!dark.SequenceEqual(bright) && !pickSet.Any(), "mouse pulse, no paint selection");
        board.PreviewTime = 1.16;
        board.InvalidateVisual();
        Checks.Ok(!bright.SequenceEqual(SurfaceAt(1170, 700)), "rendered propagation");
        board.ClearLight();
        Checks.Ok(dark.SequenceEqual(SurfaceAt(1170, 700)), "clear returns to original");
        board.Pause(false);
        Choose(source, false);
        Checks.Ok(dark.SequenceEqual(SurfaceAt(1170, 700)), "pause blocks new light");
        board.Pause(true);
        board.PreviewTime = 2;
        board.Actuate(10, true);
        board.PreviewTime = 2.4;
        board.Actuate(10, true);
        Checks.Ok(board.Ripples.At(P.Light, source, 2.4) == Colors.Black, "key repeat not retriggered");
        board.Actuate(10, false);
        Checks.Ok(board.Ripples.At(P.Light, Keys.All.FindIndex(k => k.Name == "L"), 2.4) != Colors.Black,
                  "release keeps moving wave");
        Checks.Ok(Store.Json(cfg) == snapshot, "input does not change profile");
        var savedLight = Store.Copy(P.Light);
        ApplyEffect(new Light { Mode = 6, Color = "#000099" });
        Undo(true);
        Checks.Ok(Store.Json(savedLight) == Store.Json(P.Light), "undo import");
        Undo(false);
        Checks.Ok(P.Light.Mode == 6, "redo import");
        Simulate(true);
        bool verified = false;
        previewPanel = w =>
        {
            var node = (FrameworkElement)w.Content;
            node.Measure(new Size(500, 750));
            node.Arrange(new Rect(0, 0, 500, 750));
            node.UpdateLayout();
            var checks = Children<CheckBox>(node).ToArray();
            verified = checks.Length == 4 && checks.All(c => c.IsEnabled) && checks[0].IsChecked == true &&
                       checks.Skip(1).All(c => c.IsChecked == false);
            return false;
        };
        WriteDialog();
        previewPanel = null;
        Checks.Ok(verified && ((SimWire)wire).Writes == 0, "onboard write dialog cancelled");
        CloseDevice();
    }

    internal void CheckViewport()
    {
        var screen = (Workspace)Content;
        var layout = (Grid)root.Children[0];
        var header = (FrameworkElement)layout.Children[0];
        var footer = (FrameworkElement)layout.Children[2];
        Func<FrameworkElement, Rect> rect = x =>
            x.TransformToAncestor(screen).TransformBounds(new Rect(x.RenderSize));
        var top = rect(header);
        var bottom = rect(footer);
        var body = rect(page);
        double width = screen.ActualWidth, height = screen.ActualHeight;
        Checks.Ok(Math.Abs(top.X) < .6 && Math.Abs(top.Y) < .6 && top.Right >= width - .55 &&
                      Math.Abs(bottom.Left) < .6 && bottom.Right >= width - .55 && bottom.Bottom >= height - .55 &&
                      bottom.Bottom <= height + 3 && body.Width >= width - 52 * top.Height / 72,
                  "resize fills " + screen.RenderSize + " " + top + " " + body + " " + bottom);
        if (board != null)
        {
            Checks.Ok(Math.Abs(board.Camera.M11 - board.Camera.M22) < .001 && board.Camera.M11 > 1, "uniform camera");
            if (board.Selected < 0)
                Checks.Ok(Enumerable.Range(0, 104).All(i => board.Hit(board.Screen(i)) == i &&
                                                            new Rect(board.RenderSize).Contains(board.Screen(i))),
                          "all keys visible after resize");
        }
    }
    internal void ResizePixels()
    {
        var screen = (Workspace)Content;
        foreach (bool dark in new[] { true, false })
        {
            cfg.Dark = dark;
            for (int i = 0; i < 6; i++)
            {
                Navigate(i);
                if (i == 1)
                    BrowseEffects(1);
                var oldBoard = board;
                foreach (var size in new[] { new Size(870, 555), new Size(1003, 933), new Size(1373, 659),
                                             new Size(1920, 1040), new Size(2559, 851), new Size(1170, 700) })
                {
                    screen.Measure(size);
                    screen.Arrange(new Rect(size));
                    screen.UpdateLayout();
                    CheckViewport();
                    Checks.Ok(board == oldBoard && (i != 1 || choosingMode), "resize keeps state");
                    int w = (int)size.Width, h = (int)size.Height;
                    var img = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                    img.Render(screen);
                    var expected = ((SolidColorBrush)surface).Color;
                    var baseColour = ((SolidColorBrush)bg).Color;
                    foreach (var pos in new[] { new Point(1, 1), new Point(w - 2, 1), new Point(1, h - 2),
                                                new Point(w - 2, h - 2), new Point(w / 2, 1), new Point(w / 2, h - 2),
                                                new Point(1, h / 2), new Point(w - 2, h / 2) })
                    {
                        int rgb = AtPixel(img, pos);
                        var c = pos.Y == h / 2 ? baseColour : expected;
                        Checks.Ok((rgb >> 24 & 255) == 255 && Math.Abs((rgb >> 16 & 255) - c.R) < 3 &&
                                      Math.Abs((rgb & 255) - c.B) < 3,
                                  "edge colour " + pos + " " + size + " tab " + i + " " + rgb.ToString("X8"));
                    }
                }
            }
        }
    }
}
