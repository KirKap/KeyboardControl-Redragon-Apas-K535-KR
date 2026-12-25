using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Linq;
using System.Runtime.InteropServices;

// Geometry in key widths. USB usage, Windows virtual key and device matrix index
// are separate identifiers. Fn has no keyboard-page usage.
internal sealed class Cap
{
    internal int Usb, Index, Vk;
    internal string Name, Ru, Legend;
    internal Rect Bounds;
    public override string ToString() { return Name + (Ru == "" ? "" : "  " + Ru); }
}
internal static class Keys
{
    internal static readonly List<Cap> All = new List<Cap>();
    internal static readonly Dictionary<int, Cap> By = new Dictionary<int, Cap>();
    internal static readonly int[] Media = { 0xcd,  0xb5,  0xb6,  0xb7,  0xe2,  0xe9, 0xea,
                                             0x183, 0x18a, 0x192, 0x224, 0x225, 0x223 };
    internal static string[] MediaNames
    {
        get {
            return L
                .Pick("Пуск / пауза|Следующий трек|Предыдущий трек|Стоп|Без " +
                      "звука|Громче|Тише|Проигрыватель|Почта|Калькулятор|Назад|Вперёд|Домашняя страница",
                      "Play / pause|Next track|Previous track|Stop|Mute|Volume up|Volume down|Media " +
                      "player|Mail|Calculator|Back|Forward|Home page")
                .Split('|');
        }
    }
    static double x, y;
    static void At(double left, double top)
    {
        x = left;
        y = top;
    }
    static void Add(string name, int usb, int ix, int vk, double w = 1, double h = 1, string ru = "",
                    string label = null)
    {
        var k = new Cap {
            Name = name, Usb = usb, Index = ix, Vk = vk, Bounds = new Rect(x, y, w, h), Legend = label ?? name,
            Ru = ru
        };
        All.Add(k);
        By.Add(usb, k);
        x += w;
    }
    static void Letters(string en, string ru, int ix)
    {
        for (int i = 0; i < en.Length; i++)
            Add(en[i].ToString(), en[i] - 'A' + 4, ix + i, en[i], 1, 1, ru[i].ToString());
    }
    static Keys()
    {
        At(0, 0);
        Add("Esc", 41, 0, 27);
        for (int i = 0; i < 12; i++)
        {
            if (i % 4 == 0)
                x += i == 0 ? 1 : .5;
            Add("F" + (i + 1), 58 + i, 1 + i, 112 + i);
        }
        At(15.26, 0);
        Add("PrtSc", 70, 14, 44);
        Add("ScrLk", 71, 15, 145);
        Add("Pause", 72, 16, 19);
        At(0, 1.17);
        Add("~", 53, 21, 192, 1, 1, "Ё");
        for (int i = 0; i < 10; i++)
            Add(((i + 1) % 10).ToString(), 30 + i, 22 + i, 48 + (i + 1) % 10, 1, 1, "!@#$%^&*()" [i].ToString());
        Add("-", 45, 32, 189, 1, 1, "_");
        Add("=", 46, 33, 187, 1, 1, "+");
        Add("Backspace", 42, 34, 8, 2, 1, "", "←");
        At(0, 2.17);
        Add("Tab", 43, 42, 9, 1.5);
        Letters("QWERTYUIOP", "ЙЦУКЕНГШЩЗ", 43);
        Add("[", 47, 53, 219, 1, 1, "Х");
        Add("]", 48, 54, 221, 1, 1, "Ъ");
        Add("\\", 49, 55, 220, 1.5, 1, "/");
        At(0, 3.17);
        Add("Caps Lock", 57, 63, 20, 1.75);
        Letters("ASDFGHJKL", "ФЫВАПРОЛД", 64);
        Add(";", 51, 73, 186, 1, 1, "Ж");
        Add("'", 52, 74, 222, 1, 1, "Э");
        Add("Enter", 40, 76, 13, 2.25, 1, "", "Enter  ↵");
        At(0, 4.17);
        Add("Shift", 225, 84, 160, 2.25);
        Letters("ZXCVBNM", "ЯЧСМИТЬ", 86);
        Add(",", 54, 93, 188, 1, 1, "Б");
        Add(".", 55, 94, 190, 1, 1, "Ю");
        Add("/", 56, 95, 191, 1, 1, "?");
        Add("RShift", 229, 97, 161, 2.75, 1, "", "↑  Shift");
        At(0, 5.17);
        Add("Ctrl", 224, 105, 162, 1.25);
        Add("Win", 227, 106, 91, 1.25);
        Add("Alt", 226, 107, 164, 1.25);
        Add("Space", 44, 108, 32, 6.25, 1, "", "━━");
        Add("RAlt", 230, 109, 165, 1.25, 1, "", "Alt");
        Add("Fn", 0, 112, 0, 1.25);
        Add("Menu", 101, 111, 93, 1.25, 1, "", "☰");
        Add("RCtrl", 228, 113, 163, 1.25, 1, "", "Ctrl");
        At(15.26, 1.17);
        Add("Ins", 73, 35, 45);
        Add("Home", 74, 36, 36);
        Add("PgUp", 75, 37, 33);
        At(15.26, 2.17);
        Add("Del", 76, 56, 46);
        Add("End", 77, 57, 35);
        Add("PgDn", 78, 58, 34);
        At(16.26, 4.17);
        Add("↑", 82, 99, 38);
        At(15.26, 5.17);
        Add("←", 80, 119, 37);
        Add("↓", 81, 120, 40);
        Add("→", 79, 121, 39);
        At(18.55, 1.17);
        Add("NumLock", 83, 38, 144, 1, 1, "", "Num");
        Add("Num /", 84, 39, 111, 1, 1, "", "/");
        Add("Num *", 85, 40, 106, 1, 1, "", "*");
        Add("Num -", 86, 41, 109, 1, 1, "", "−");
        for (int row = 0; row < 3; row++)
        {
            At(18.55, 2.17 + row);
            for (int c = 0; c < 3; c++)
            {
                int n = 7 - row * 3 + c;
                Add("Num " + n, 88 + n, 59 + 21 * row + c, 96 + n, 1, 1, "", n.ToString());
            }
        }
        At(21.55, 2.17);
        Add("Num +", 87, 62, 107, 1, 2, "", "+");
        At(21.55, 4.17);
        Add("Num Enter", 88, 104, 13, 1, 2, "", "Enter");
        At(18.55, 5.17);
        Add("Num 0", 98, 123, 96, 2, 1, "", "0");
        Add("Num .", 99, 124, 110, 1, 1, "", ".");
    }
    internal static string Name(int usb)
    {
        return usb == 44                  ? L.Pick("Пробел", "Space")
               : By.ContainsKey(usb)      ? By[usb].Name
               : usb >= 104 && usb <= 115 ? "F" + (usb - 91)
                                          : "?";
    }
    internal static int Capture(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        int v = KeyInterop.VirtualKeyFromKey(key);
        var c = All.FirstOrDefault(k => k.Vk == v && k.Usb != 0);
        return c == null ? -1 : c.Usb;
    }
}
