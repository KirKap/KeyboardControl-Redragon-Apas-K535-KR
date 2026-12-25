using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

internal partial class Editor
{
    sealed class ColourSample
    {
        internal readonly string Code, Ru, En;
        internal readonly Color Value;
        internal readonly Point3D Lab;
        internal string Name
        {
            get {
                return T(Ru, En);
            }
        }
        internal ColourSample(string code, string ru, string en)
        {
            Code = "#" + code;
            Ru = ru;
            En = en;
            Value = Hex(Code);
            Lab = ToLab(Value);
        }
    }
    static readonly ColourSample[] palette = {
        new ColourSample("FF0000", "Красный", "Red"),         new ColourSample("DC143C", "Малиновый", "Crimson"),
        new ColourSample("800020", "Бордовый", "Burgundy"),   new ColourSample("FF7F50", "Коралловый", "Coral"),
        new ColourSample("FFA500", "Оранжевый", "Orange"),    new ColourSample("FFD700", "Золотой", "Gold"),
        new ColourSample("FFFF00", "Жёлтый", "Yellow"),       new ColourSample("00FF00", "Лаймовый", "Lime"),
        new ColourSample("008000", "Зелёный", "Green"),       new ColourSample("67EDAC", "Мятный", "Mint"),
        new ColourSample("40E0D0", "Бирюзовый", "Turquoise"), new ColourSample("00FFFF", "Циан", "Cyan"),
        new ColourSample("00BFFF", "Голубой", "Sky blue"),    new ColourSample("0000FF", "Синий", "Blue"),
        new ColourSample("000080", "Тёмно-синий", "Navy"),    new ColourSample("8A2BE2", "Фиолетовый", "Violet"),
        new ColourSample("C8A2C8", "Сиреневый", "Lilac"),     new ColourSample("FF00FF", "Фуксия", "Magenta"),
        new ColourSample("FFC0CB", "Розовый", "Pink"),        new ColourSample("8B4513", "Коричневый", "Brown"),
        new ColourSample("F5F5DC", "Бежевый", "Beige"),       new ColourSample("FFFFFF", "Белый", "White"),
        new ColourSample("808080", "Серый", "Grey"),          new ColourSample("000000", "Чёрный", "Black")
    };
    // Match the visible swatches in CIE Lab (D65). WPF ScRGB channels are linear.
    // This affects the label only. Keep the original sRGB bytes for the profile.
    static double LabCurve(double x) { return x > .00885645 ? Math.Pow(x, 1.0 / 3) : 7.787037 * x + 16.0 / 116; }
    static Point3D ToLab(Color c)
    {
        double r = c.ScR, g = c.ScG, b = c.ScB;
        double x = LabCurve((.4124564 * r + .3575761 * g + .1804375 * b) / .95047);
        double y = LabCurve(.2126729 * r + .7151522 * g + .072175 * b);
        double z = LabCurve((.0193339 * r + .119192 * g + .9503041 * b) / 1.08883);
        return new Point3D(116 * y - 16, 500 * (x - y), 200 * (y - z));
    }
    static string ColourCode(Color c)
    {
        return String.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
    }
    static string ColourLabel(string code) { return ColourLabel(Hex(code)); }
    static string ColourLabel(Color c)
    {
        var target = ToLab(c);
        var nearest = palette[0];
        bool grey = c.R == c.G && c.G == c.B;
        double best = double.MaxValue;
        foreach (var sample in palette)
        {
            var swatch = sample.Value;
            if (c == swatch)
                return sample.Name;
            if (grey && (swatch.R != swatch.G || swatch.G != swatch.B))
                continue;
            double distance = (target - sample.Lab).LengthSquared;
            if (distance < best)
            {
                nearest = sample;
                best = distance;
            }
        }
        return "≈ " + nearest.Name;
    }
    Border Swatch(string code, bool selected)
    {
        var value = Hex(code);
        var fg = Contrast(value, Colors.White) > Contrast(value, Colors.Black) ? Brushes.White : Brushes.Black;
        var tick = Icon("\uE73E", fg, 13);
        tick.HorizontalAlignment = HorizontalAlignment.Center;
        tick.FontWeight = FontWeights.Bold;
        tick.Visibility = selected ? Visibility.Visible : Visibility.Hidden;
        return Size(Box(tick, Paint(value), 0, 12, selected ? ink : line), 24, 24);
    }

    // Keep HSV in double precision during a drag, including when the colour
    // reaches black or grey and RGB alone can no longer identify the hue.
    sealed class ColourState
    {
        internal double Hue, Saturation, Value;
        internal void Read(Color c)
        {
            int max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
            double delta = max - min;
            Value = max / 255.0;
            if (max > 0)
                Saturation = delta / max;
            if (delta == 0)
                return;
            double sector = max == c.R   ? (c.G - c.B) / delta
                            : max == c.G ? 2 + (c.B - c.R) / delta
                                         : 4 + (c.R - c.G) / delta;
            Hue = (sector + (sector < 0 ? 6 : 0)) / 6;
        }
        static byte Channel(double h, double s, double v, int offset)
        {
            double k = (offset + h * 6) % 6;
            return (byte)Math.Round(255 * v * (1 - s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k)))));
        }
        internal static Color RGB(double h, double s, double v)
        {
            return Color.FromRgb(Channel(h, s, v, 5), Channel(h, s, v, 3), Channel(h, s, v, 1));
        }
        internal Color Current
        {
            get {
                return RGB(Hue, Saturation, Value);
            }
        }
    }

    sealed class Spectrum : FrameworkElement
    {
        readonly ColourState state;
        readonly bool strip;
        readonly Action changed;
        readonly Brush focus;
        internal Spectrum(ColourState state, bool strip, Action changed, Brush focus)
        {
            this.state = state;
            this.strip = strip;
            this.changed = changed;
            this.focus = focus;
            Focusable = true;
            Height = strip ? 30 : 184;
            Cursor = Cursors.Cross;
            AutomationProperties.SetName(this, strip ? T("Оттенок", "Hue")
                                                     : T("Насыщенность и яркость", "Saturation and value"));
            ToolTip = strip ? T("Оттенок · ← →", "Hue · ← →")
                            : T("Насыщенность ← →   Яркость ↑ ↓", "Saturation ← →   Value ↑ ↓");
            IsKeyboardFocusedChanged += (s, e) => InvalidateVisual();
        }
        static double Clamp(double value) { return Math.Min(1, Math.Max(0, value)); }
        internal void SelectPoint(Point p)
        {
            double x = Clamp((p.X - 6) / Math.Max(1, ActualWidth - 12));
            if (strip)
                state.Hue = x;
            else
            {
                state.Saturation = x;
                state.Value = 1 - Clamp((p.Y - 6) / Math.Max(1, ActualHeight - 12));
            }
            changed();
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            CaptureMouse();
            SelectPoint(e.GetPosition(this));
            e.Handled = true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
                SelectPoint(e.GetPosition(this));
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!IsMouseCaptured)
                return;
            ReleaseMouseCapture();
            SelectPoint(e.GetPosition(this));
            e.Handled = true;
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            double step = (e.KeyboardDevice.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
            if (e.Key == Key.Left || e.Key == Key.Right)
            {
                step *= e.Key == Key.Left ? -1 : 1;
                if (strip)
                    state.Hue = Clamp(state.Hue + step / 360);
                else
                    state.Saturation = Clamp(state.Saturation + step / 255);
            }
            else if (!strip && (e.Key == Key.Up || e.Key == Key.Down))
                state.Value = Clamp(state.Value + (e.Key == Key.Up ? step : -step) / 255);
            else
                return;
            e.Handled = true;
            changed();
        }
        protected override void OnRender(DrawingContext dc)
        {
            if (ActualWidth <= 12 || ActualHeight <= 12)
                return;
            var rect = new Rect(6, 6, ActualWidth - 12, ActualHeight - 12);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            if (IsKeyboardFocused)
                dc.DrawRoundedRectangle(null, new Pen(focus, 1.5), new Rect(1, 1, ActualWidth - 2, ActualHeight - 2),
                                        11, 11);
            Point mark;
            if (strip)
            {
                var spectrum = new LinearGradientBrush { StartPoint = new Point(), EndPoint = new Point(1, 0) };
                for (int i = 0; i <= 6; i++)
                    spectrum.GradientStops.Add(new GradientStop(ColourState.RGB(i / 6.0, 1, 1), i / 6.0));
                dc.DrawRoundedRectangle(spectrum, null, rect, 9, 9);
                mark = new Point(rect.X + rect.Width * state.Hue, ActualHeight / 2);
            }
            else
            {
                var full = ColourState.RGB(state.Hue, 1, 1);
                dc.DrawRoundedRectangle(new LinearGradientBrush(Colors.White, full, 0), null, rect, 8, 8);
                var shade = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90);
                dc.DrawRoundedRectangle(shade, null, rect, 8, 8);
                mark = new Point(rect.X + rect.Width * state.Saturation, rect.Y + rect.Height * (1 - state.Value));
            }
            // Keep the whole ring over the colour field without limiting the selected value.
            double inset = Math.Min(8, Math.Min(rect.Width, rect.Height) / 2);
            mark.X = Math.Max(rect.Left + inset, Math.Min(mark.X, rect.Right - inset));
            mark.Y = Math.Max(rect.Top + inset, Math.Min(mark.Y, rect.Bottom - inset));
            dc.DrawEllipse(null, new Pen(Brushes.Black, 4), mark, 6, 6);
            dc.DrawEllipse(null, new Pen(Brushes.White, 2), mark, 6, 6);
        }
    }

    static void FitPicker(Window dialog, double width, double height)
    {
        double scale = Math.Min((width - 16) / 838, (height - 52) / 510);
        if (scale < 1 && scale > 0)
        {
            ((FrameworkElement)dialog.Content).LayoutTransform = new ScaleTransform(scale, scale);
            dialog.Width = 836 * scale + 2;
        }
    }
    void PickColour(string initial, Action<string> accept, bool theme)
    {
        var state = new ColourState();
        Window dialog = null;
        var apply = Btn(T("Применить", "Apply"), () => dialog.DialogResult = true, "main");
        apply.IsDefault = true;
        var cancel = Btn(T("Отмена", "Cancel"), () => dialog.Close(), "edge");
        var fields = new[] { Field(""), Field(""), Field(""), Field("") };
        var names = new[] { "HEX", "R", "G", "B" };
        var labels = new[] { "HEX", T("Красный", "Red"), T("Зелёный", "Green"), T("Синий", "Blue") };
        var codes = Cols(113, -1, -1, -1);
        for (int i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            field.Tag = names[i];
            field.ToolTip = labels[i] + (i == 0 ? "   #RRGGBB" : "   0–255");
            AutomationProperties.SetName(field, labels[i]);
            field.MaxLength = i == 0 ? 7 : 3;
            field.CharacterCasing = CharacterCasing.Upper;
            field.FontFamily = new FontFamily("Consolas");
            field.FontSize = 14;
            Add(codes, Gap(Stack(Text(names[i], 12, muted, true), Gap(field, 0, 5)), i == 0 ? 0 : 8), 0, i);
        }
        var selected = Text("", 15, ink, true);
        selected.Name = "ChosenColorName";
        var code = Text("", 13, muted);
        code.Name = "ChosenColorCode";
        var sample = Size(Box(null, clear, 0, 8, line), 46, 46);
        var status = Text("", 13, danger);
        var named = new UniformGrid { Columns = 3, Rows = 8 };
        var checks = new Border[palette.Length];
        var choices = new Button[palette.Length];
        Spectrum square = null, strip = null;
        bool updating = false;
        string chosen = null;

        Action<Color, int> set = (value, source) =>
        {
            updating = true;
            try
            {
                if (source != -2)
                    state.Read(value);
                chosen = ColourCode(value);
                if (source != 0)
                    fields[0].Text = chosen;
                byte[] channels = { value.R, value.G, value.B };
                for (int j = 1; j <= 3; j++)
                    if (source != j)
                        fields[j].Text = channels[j - 1].ToString(CultureInfo.InvariantCulture);
                sample.Background = Paint(value);
                sample.BorderBrush = Contrast(value, ((SolidColorBrush)surface).Color) < 1.8 ? muted : line;
                code.Text = chosen;
                selected.Text = ColourLabel(value);
                selected.ToolTip = selected.Text.StartsWith("≈")
                    ? T("Ближайший цвет из списка. Сохранится точный код.",
                        "Closest named colour. Your exact code will be saved.") : null;
                AutomationProperties.SetName(sample, selected.Text + "  ·  " + chosen);
                for (int j = 0; j < palette.Length; j++)
                {
                    bool match = palette[j].Code == chosen;
                    choices[j].Background = match ? soft : clear;
                    choices[j].BorderBrush = match ? signal : clear;
                    checks[j].Child.Visibility = match ? Visibility.Visible : Visibility.Hidden;
                }
                square.InvalidateVisual();
                strip.InvalidateVisual();
                status.Text = "";
                apply.IsEnabled = true;
            }
            finally
            {
                updating = false;
            }
        };
        Action update = () => set(state.Current, -2);
        square = new Spectrum(state, false, update, signal);
        strip = new Spectrum(state, true, update, signal);
        for (int j = 0; j < palette.Length; j++)
        {
            var item = palette[j];
            var swatch = checks[j] = Swatch(item.Code, false);
            var b = choices[j] = Btn(Row(swatch, Gap(Text(item.Name, 14), 8)), () => set(item.Value, -1), "flat", 38);
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Padding = new Thickness(7, 0, 5, 0);
            b.BorderThickness = new Thickness(1);
            b.Tag = item.Code;
            b.ToolTip = item.Name + "   " + item.Code;
            AutomationProperties.SetName(b, (string)b.ToolTip);
            named.Children.Add(Gap(b, 1, 1, 1, 1));
        }
        for (int j = 0; j < fields.Length; j++)
        {
            int index = j;
            fields[j].TextChanged += (s, e) =>
            {
                if (updating)
                    return;
                if (index == 0)
                {
                    string raw = fields[0].Text.Trim();
                    if (!raw.StartsWith("#"))
                        raw = "#" + raw;
                    if (Store.Rgb(raw))
                    {
                        set(Hex(raw), 0);
                        return;
                    }
                    status.Text =
                        T("Введите шесть знаков HEX, например #67EDAC.", "Enter six HEX digits, e.g. #67EDAC.");
                }
                else
                {
                    byte r, g, b;
                    if (byte.TryParse(fields[1].Text, NumberStyles.None, CultureInfo.InvariantCulture, out r) &&
                        byte.TryParse(fields[2].Text, NumberStyles.None, CultureInfo.InvariantCulture, out g) &&
                        byte.TryParse(fields[3].Text, NumberStyles.None, CultureInfo.InvariantCulture, out b))
                    {
                        set(Color.FromRgb(r, g, b), index);
                        return;
                    }
                    status.Text = T("Введите целые значения RGB от 0 до 255.", "Enter RGB integers from 0 to 255.");
                }
                apply.IsEnabled = false;
            };
        }
        set(Hex(initial), -1);
        var revert = Btn(Row(Swatch(initial, false), Gap(Text(T("Вернуть", "Revert"), 14), 8)),
                         () => set(Hex(initial), -1), "edge", 36);
        revert.ToolTip = ColourLabel(initial) + "   " + initial;
        revert.Padding = new Thickness(10, 0, 10, 0);
        var current = Pair(Row(sample, Gap(Stack(selected, code), 12, 2)), revert);
        var grid = Cols(317, 24, -1);
        var custom = Stack(Head(T("Свой цвет", "Custom colour")), Gap(square, -6, 9, -6), Gap(strip, -6, 2, -6),
                           Gap(codes, 0, 10), Gap(current, 0, 18));
        Add(grid, custom);
        Add(grid, Stack(Head(T("Цвета по названию", "Colours by name")), Gap(named, -5, 10, -2)), 0, 2);
        var buttons = Row(Size(cancel, 104, 36), Gap(Size(apply, 125, 36), 10));
        var body = Stack(grid, Rule(17), Pair(status, buttons));
        var title = theme ? T("Цвет акцента", "Accent colour") : T("Цвет подсветки", "Lighting colour");
        dialog = Dialog(title, body, 838);
        if (IsLoaded)
        {
            var screen =
                System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            var dpi = VisualTreeHelper.GetDpi(this);
            FitPicker(dialog, screen.WorkingArea.Width / dpi.DpiScaleX, screen.WorkingArea.Height / dpi.DpiScaleY);
        }
        dialog.Loaded += (s, e) => fields[0].Focus();
        if (ShowPanel(dialog) && apply.IsEnabled)
            accept(chosen);
    }
}
