using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal partial class Editor
{
    void InspectPicker(Window w, bool render)
    {
        var view = (FrameworkElement)w.Content;
        w.Content = null;
        view.Width = w.Width - 2;
        TextElement.SetFontFamily(view, w.FontFamily);
        view.Resources["Focus"] = signal;
        view.Resources["Hover"] = Resources["Hover"];
        view.Measure(new Size(view.Width, double.PositiveInfinity));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
        var fields = Children<TextBox>(view).ToDictionary(x => x.Tag.ToString());
        var buttons = Children<Button>(view).ToArray();
        var ok = buttons.Single(b => b.IsDefault);
        var named = buttons.Where(b => b.Tag != null).ToArray();
        Checks.Ok(named.Length == 24 && fields.Count == 4 && view.ActualHeight < 510, "compact picker");
        Checks.Ok(ok.ActualHeight >= 36 && buttons.All(x => x.ActualHeight >= 32), "picker action heights");
        var label = Children<TextBlock>(view).Single(x => x.Name == "ChosenColorName");
        var code = Children<TextBlock>(view).Single(x => x.Name == "ChosenColorCode");
        Checks.Ok(ColourLabel("#BBBBBB") == "≈ " + T("Серый", "Grey"), "neutral colour label");
        Checks.Ok(label.Text.StartsWith("≈ ") && palette.Any(x => label.Text == "≈ " + x.Name) &&
                  code.Text == "#FF5666", "initial colour comes from the visible list");
        foreach (var b in named)
        {
            var name = Children<TextBlock>(b).First(x => x.FontSize == 14);
            var natural = Text(name.Text, 14);
            natural.FontFamily = w.FontFamily;
            natural.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Checks.Ok(natural.DesiredSize.Width + 46 < b.ActualWidth + 1,
                      "named colour fits " + name.Text + " " + b.ActualWidth);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Checks.Ok(label.Text == name.Text && code.Text == (string)b.Tag && label.ToolTip == null,
                      "exact swatch has no approximation sign " + b.Tag);
            Checks.Ok(fields["HEX"].Text == (string)b.Tag && ok.IsEnabled &&
                          named.Count(x => x.Background == soft) == 1,
                      "named HEX " + b.Tag);
        }
        var hex = fields["HEX"];
        string approxRed = "≈ " + T("Красный", "Red");
        hex.Text = "#FF1616";
        view.UpdateLayout();
        Checks.Ok(label.Text == approxRed && code.Text == "#FF1616" && fields["R"].Text == "255" &&
                      fields["G"].Text == "22" && fields["B"].Text == "22" && label.ToolTip != null &&
                      named.All(x => x.Background != soft), "custom red and exact code");
        var labelAt = label.TranslatePoint(new Point(), view);
        var codeAt = code.TranslatePoint(new Point(), view);
        Checks.Ok(Math.Abs(labelAt.X - codeAt.X) < 1 && labelAt.X > 70 && labelAt.X < 90 &&
                      codeAt.Y >= labelAt.Y + label.ActualHeight - 1 && codeAt.Y > 340 &&
                      codeAt.Y + code.ActualHeight < ok.TranslatePoint(new Point(), view).Y,
                  "name and HEX stacked next to the lower-left preview");
        if (render)
        {
            var bitmap = new RenderTargetBitmap((int)view.ActualWidth, (int)Math.Ceiling(view.ActualHeight), 96, 96,
                                                PixelFormats.Pbgra32);
            bitmap.Render(view);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create("artifacts/Picker-FF1616" + (cfg.Dark ? "" : "-light") + ".png"))
                png.Save(file);
        }
        hex.Text = "#123";
        Checks.Ok(!ok.IsEnabled, "short HEX blocked");
        hex.Text = "#XX9999";
        Checks.Ok(!ok.IsEnabled, "non HEX blocked");
        hex.Text = "fa7c01";
        Checks.Ok(ok.IsEnabled && fields["R"].Text == "250" && fields["G"].Text == "124" && fields["B"].Text == "1",
                  "HEX input");
        fields["R"].Text = "256";
        Checks.Ok(!ok.IsEnabled, "RGB range");
        fields["R"].Text = "0";
        fields["G"].Text = "17";
        fields["B"].Text = "254";
        Checks.Ok(ok.IsEnabled && hex.Text == "#0011FE" &&
                      Children<TextBlock>(view).Any(b => b.Text == "≈ " + T("Синий", "Blue")),
                  "RGB input / approximate label");
        var pads = Children<Spectrum>(view).ToArray();
        var strip = pads.Single(x => x.Height < 40);
        var square = pads.Single(x => x.Height > 40);
        square.SelectPoint(new Point(square.ActualWidth, 0));
        strip.SelectPoint(new Point(strip.ActualWidth / 2, 0));
        Checks.Ok(hex.Text == "#00FFFF", "hue update");
        square.SelectPoint(new Point(6, 0));
        Checks.Ok(hex.Text == "#FFFFFF", "white point");
        square.SelectPoint(new Point(8, square.ActualHeight));
        Checks.Ok(hex.Text == "#000000", "black point");
        strip.SelectPoint(new Point(6, 0));
        square.SelectPoint(new Point(square.ActualWidth, 0));
        Checks.Ok(hex.Text == "#FF0000" && label.Text == T("Красный", "Red"), "red point");
        square.SelectPoint(new Point(6 + (square.ActualWidth - 12) * 233 / 255, 6));
        Checks.Ok(label.Text == approxRed && code.Text == "#FF1616" && hex.Text == code.Text, "spectrum updates name");
        buttons.Single(b => Children<TextBlock>(b).Any(x => x.Text == T("Вернуть", "Revert")))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Ok(hex.Text == "#FF5666", "revert restores initial colour");
        named.Single(b => (string)b.Tag == "#67EDAC").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        view.UpdateLayout();
    }

    internal void VerifyPicker(bool render)
    {
        var state = new ColourState();
        for (int i = 0; i < 256; i++)
        {
            var value = Color.FromRgb((byte)i, (byte)(255 - i), (byte)(93 * i));
            state.Read(value);
            Checks.Ok(state.Current == value, "RGB round trip " + i);
        }
        foreach (bool english in new[] { false, true })
        {
            cfg.Dark = !english;
            cfg.English = english;
            P.Light = new Light { Mode = 6, Multi = false, Color = "#FF5666" };
            Navigate(1);
            LayoutAt(1170, 700);
            CheckControls();
            Checks.Ok(Children<Slider>(panel).Count() == 1 &&
                          !Children<TextBlock>(page).Any(x => x.Text == "Apas" ||
                                                              x.Text == T("Направление", "Direction") ||
                                                              x.Text == T("Скорость", "Speed")),
                      "no direction/speed on steady light");
            board.Motion = true;
            foreach (bool multi in new[] { true, false })
            {
                P.Light.Multi = multi;
                board.PreviewTime = 0;
                board.InvalidateVisual();
                var start = SurfaceAt(1170, 700);
                P.Light.Speed = 0;
                P.Light.Direction = 3;
                board.PreviewTime = 3.796;
                board.InvalidateVisual();
                Checks.Ok(start.SequenceEqual(SurfaceAt(1170, 700)), "no steady shimmer " + multi);
                P.Light.Direction = 0;
            }
            var before = Store.Json(cfg);
            var pick = Find(T("Выбрать цвет", "Choose colour"));
            previewPanel = w =>
            {
                InspectPicker(w, render);
                return false;
            };
            pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Checks.Ok(Store.Json(cfg) == before, "cancel preserves profile and accent");
            previewPanel = w =>
            {
                InspectPicker(w, false);
                return true;
            };
            pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Checks.Ok(P.Light.Color == "#67EDAC" && !P.Light.Multi, "apply named colour");
            Undo(true);
            Checks.Ok(Store.Json(cfg) == before, "undo chosen colour");
            SetEffect(1);
            LayoutAt(1170, 700);
            CheckControls();
            Checks.Ok(Children<Slider>(panel).Count() == 2 &&
                          Children<TextBlock>(panel).Any(x => x.Text == T("Направление", "Direction")),
                      "direction menu for flow");
            SetEffect(20);
            Choose(0, false);
            previewPanel = w =>
            {
                var view = (FrameworkElement)w.Content;
                w.Content = null;
                view.Measure(new Size(w.Width, 550));
                view.Arrange(new Rect(view.DesiredSize));
                view.UpdateLayout();
                var input = Children<TextBox>(view).Single(x => (string)x.Tag == "HEX");
                input.Text = "ff1616";
                Checks.Ok(Children<TextBlock>(view).Single(x => x.Name == "ChosenColorName").Text ==
                              "≈ " + T("Красный", "Red") &&
                          Children<TextBlock>(view).Single(x => x.Name == "ChosenColorCode").Text == "#FF1616",
                          "key and accent show approximate red with exact code");
                return true;
            };
            string other = P.Light.Colors[1];
            Find(T("Выбрать цвет", "Choose colour")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Checks.Ok(P.Light.Colors[0] == "#FF1616" && P.Light.Colors[1] == other, "custom keys picker scope");
            Navigate(5);
            LayoutAt(1170, 700);
            Checks.Ok(!Children<TextBlock>(page).Any(b => b.Text.Contains("Windows x64") ||
                                                          b.Text.Contains(Program.Title) ||
                                                          b.Text == T("Открыть справку", "Open help")),
                      "no about row");
            string profile = Store.Json(P);
            Find(T("Свой цвет", "Custom colour")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Checks.Ok(cfg.Accent == "#FF1616" && Store.Json(P) == profile, "accent independent of profile");
            previewPanel = null;
        }
    }
}
