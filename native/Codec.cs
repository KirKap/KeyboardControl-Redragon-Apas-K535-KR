using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.IO;
using System.Globalization;

internal static class MacroCodec
{
    static ushort U(byte[] b, int n) { return BitConverter.ToUInt16(b, n); }
    internal static byte[] Build(List<Macro> list)
    {
        Store.Require(list.Count <= 255);
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        {
            w.Write((ushort)0x55aa);
            w.Write((ushort)0);
            w.Write((ushort)list.Count);
            w.Write((ushort)1);
            w.Write(new byte[8 + 2 * list.Count]);
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                Store.Require(m.Balanced() && m.Steps.Count <= 255 && m.Repeat >= 1 && m.Repeat <= 255,
                              L.Pick("Проверьте пары нажатий и отпусканий и длину макроса ",
                                     "Check down/up pairs and the length of ") +
                                  m.Name);
                int pos = (int)ms.Length;
                ms.Position = 16 + 2 * i;
                w.Write(checked((ushort)pos));
                ms.Position = pos;
                w.Write((ushort)m.Steps.Count);
                w.Write((byte)m.Repeat);
                w.Write((byte)m.Name.Length);
                foreach (var s in m.Steps)
                {
                    Store.Require(s.Delay >= 10 && s.Delay <= 40950 && s.Delay % 10 == 0,
                                  L.Pick("Аппаратная пауза должна быть от 10 до 40950 мс с шагом 10 мс.",
                                         "Hardware delay must be 10–40950 ms in steps of 10 ms."));
                    w.Write((ushort)((s.Down ? 0xa000 : 0x2000) | (s.Delay / 10)));
                    var a = Codec.Key(s.Key);
                    w.Write(a[1]);
                    w.Write(a[2]);
                }
                w.Write(Encoding.Unicode.GetBytes(m.Name));
            }
            ms.Position = 2;
            w.Write(checked((ushort)ms.Length));
            return ms.ToArray();
        }
    }
    internal static List<Macro> Parse(byte[] t)
    {
        var l = new List<Macro>();
        if (t.All(x => x == 0) || t.All(x => x == 255))
            return l;
        Store.Require(t.Length >= 16 && U(t, 0) == 0x55aa && U(t, 2) == t.Length && U(t, 4) <= 255 && U(t, 6) <= 1);
        for (int i = 0; i < U(t, 4); i++)
        {
            int at = U(t, 16 + i * 2), n = U(t, at), len = t[at + 3] * 2;
            Store.Require(at >= 16 + U(t, 4) * 2 && at + 4 + 4 * n + len <= t.Length && n <= 255);
            var m = new Macro { Id = "memory-" + i, Repeat = t[at + 2],
                                Name = len > 0 ? Encoding.Unicode.GetString(t, at + 4 + 4 * n, len)
                                               : "Macro " + (i + 1) };
            for (int j = 0; j < n; j++)
            {
                int k = at + 4 + j * 4, flags = U(t, k);
                Store.Require((flags & 0x7000) == 0x2000);
                int u = Codec.Usage(t[k + 2], t[k + 3]);
                Store.Require(Keys.By.ContainsKey(u) && u != 0);
                m.Steps.Add(new Stroke { Key = u, Down = (flags & 0x8000) != 0, Delay = 10 * (flags & 0xfff) });
            }
            l.Add(m);
        }
        return l;
    }
}
internal static class Codec
{
    internal static byte[] Key(int usb)
    {
        if (usb == 0)
            return new byte[] { 5, 0, 0 };
        return usb >= 224 ? new byte[] { 2, 1, (byte)(1 << (usb - 224)) } : new byte[] { 2, 2, (byte)usb };
    }
    internal static int Usage(int tag, int value)
    {
        if (tag == 2)
            return value;
        for (int i = 0; i < 8; i++)
            if (tag == 1 && value == (1 << i))
                return 224 + i;
        return -1;
    }
    internal static string Html(byte[] b, int offset)
    {
        return "#" + BitConverter.ToString(b, offset, 3).Replace("-", "");
    }
    static void Color(string c, byte[] b, int i)
    {
        for (int j = 0; j < 3; j++)
            b[i + j] = byte.Parse(c.Substring(1 + j * 2, 2), NumberStyles.HexNumber);
    }
    // 0103 stores bindings in 16 columns of eight. LEDs keep their 21-column order.
    // Each row below is indexed by the LED position in Layout.cs. -1 is an unused position.
    static readonly int[] Map0103 = {
        0,   8, 16, 24, 32, 40, 48, 56, 64, 72, 80, 88, 96,  -1, 104, 112, 120,  -1,  -1,  -1,  -1,
        1,   9, 17, 25, 33, 41, 49, 57, 65, 73, 81, 89, 97, 105, 113, 121, 115,   6,  14,  22,  30,
        2,  10, 18, 26, 34, 42, 50, 58, 66, 74, 82, 90, 98, 106, 114, 122, 123,  38,  46,  54,  86,
        3,  11, 19, 27, 35, 43, 51, 59, 67, 75, 83, 91, -1, 107,  -1,  -1,  -1,  62,  70,  78,  -1,
        4,  -1, 20, 28, 36, 44, 52, 60, 68, 76, 84, 92, -1, 108,  -1, 116,  -1, 124,  94, 102, 126,
        5,  13, 21, 45, 77, -1, 93, 85, 101, -1, -1, -1, -1, -1, 109, 117, 125,  -1, 110, 118,  -1
    };
    static int LedIndex(Cap k, bool legacy) { return legacy && k.Usb == 49 ? 75 : k.Index; }
    internal static int KeyIndex(Snapshot b, Cap k, bool legacy)
    {
        return Protocol.IsApas0103(b.Identity) ? Map0103[k.Index] : LedIndex(k, legacy);
    }
    static bool IsDefault(byte[] a, int i, Cap k) { return Key(k.Usb).SequenceEqual(a.Skip(i).Take(3)); }
    internal static bool Legacy(Snapshot b)
    {
        if (Protocol.IsApas0103(b.Identity))
            return false;
        var slash = Keys.By[49];
        int old = b.Maps.Count(x => IsDefault(x, 225, slash));
        int modern = b.Maps.Count(x => IsDefault(x, 165, slash));
        Store.Require((old == 0) != (modern == 0), L.Pick("Не удалось определить расположение клавиши \\.",
                                                          "Cannot identify the backslash position."));
        return old > 0;
    }
    internal static bool CompatibleLayout(Snapshot b, bool legacy)
    {
        if (!Protocol.IsApas0103(b.Identity))
            return FactoryLayout(b, legacy);
        // Fn and the eight reserved entries cannot be assigned in the editor.
        return !legacy && b.Config[8] == 3 && b.Config[9] == 1 && b.Maps.All(map =>
            map[255] == 5 && map[256] == 2 && map[257] == 2 && Enumerable.Range(0, 8).All(column =>
            {
                int i = 3 * (8 * column + 7);
                return map[i] == 208 && map[i + 1] == 162 && map[i + 2] == column + 1;
            }));
    }
    internal static bool FactoryLayout(Snapshot b, bool legacy)
    {
        bool checkFn = Protocol.IsApas0103(b.Identity);
        return b.Maps.Any(map => Keys.All.All(k =>
        {
            int i = 3 * KeyIndex(b, k, legacy);
            if (k.Usb == 0)
                return !checkFn || (map[i] == 5 && map[i + 1] == 2 && map[i + 2] == 2);
            return IsDefault(map, i, k);
        }));
    }
    internal static Binding Decode(byte[] a, int i, List<Macro> list)
    {
        if (a[i] == 0 && a[i + 1] == 0 && a[i + 2] == 0)
            return new Binding { Kind = "off" };
        if (a[i] == 2)
        {
            int code = Usage(a[i + 1], a[i + 2]);
            if (code > 0 && Keys.By.ContainsKey(code))
                return new Binding { Code = code };
        }
        if (a[i] == 3)
        {
            int code = a[i + 1] + 256 * a[i + 2];
            if (Keys.Media.Contains(code))
                return new Binding { Kind = "media", Code = code };
        }
        if (a[i] == 5 && a[i + 1] == 1 && a[i + 2] < list.Count)
            return new Binding { Kind = "macro", Value = list[a[i + 2]].Id };
        return null;
    }
    internal static Profile Extract(Snapshot b, int s, bool legacy, out int unknown)
    {
        unknown = 0;
        var p = new Profile { Slot = s, Name = "Apas P" + (s + 1) };
        var t = p.Light;
        int a = s * 42;
        t.Mode = b.Data[a];
        t.Brightness = b.Data[a + 1];
        t.Speed = b.Data[a + 2];
        t.Direction = b.Data[a + 3] == 255 ? 1 : b.Data[a + 3];
        t.Multi = b.Data[a + 4] != 0;
        t.Color = Html(b.Data, a + 5);
        try
        {
            p.Macros = MacroCodec.Parse(b.Macros);
        }
        catch
        {
            unknown++;
        }
        foreach (var k in Keys.All)
        {
            int i = KeyIndex(b, k, legacy) * 3;
            var m = b.Maps[s];
            t.Colors[Keys.All.IndexOf(k)] = Html(b.Leds[s], LedIndex(k, legacy) * 3);
            if (k.Usb == 0 || IsDefault(m, i, k))
                continue;
            var item = Decode(m, i, p.Macros);
            if (item != null)
                p.Bind(k.Usb, item);
            else
                unknown++;
        }
        p.Validate();
        return p;
    }
    static Macro Chord(Binding b)
    {
        var m = new Macro { Name = b.Describe(new Profile()) };
        var keys = new List<int>();
        for (int i = 0; i < 4; i++)
            if ((b.Mods & (1 << i)) != 0)
                keys.Add(224 + i);
        keys.Add(b.Code);
        foreach (var x in keys)
            m.Steps.Add(new Stroke { Key = x, Down = true, Delay = 20 });
        keys.Reverse();
        foreach (var x in keys)
            m.Steps.Add(new Stroke { Key = x, Delay = 20 });
        return m;
    }
    internal static int Marker(Profile p, int key)
    {
        return 104 +
               p.Map.Where(q => q.Value.Windows).Select(q => int.Parse(q.Key)).OrderBy(v => v).ToList().IndexOf(key);
    }
    static byte[] BindingBytes(Profile p, Binding b, Cap k, List<Macro> list, bool markers)
    {
        if (b == null)
            return Key(k.Usb);
        if (b.Windows)
        {
            Store.Require(markers, L.Pick("F13–F24 ещё не проверены.", "F13–F24 have not been verified."));
            return Key(Marker(p, k.Usb));
        }
        if (b.Kind == "off")
            return new byte[3];
        if (b.Kind == "media")
            return new byte[] { 3, (byte)b.Code, (byte)(b.Code >> 8) };
        if (b.Kind == "key" && b.Mods == 0)
            return Key(b.Code);
        var m = b.Kind == "macro" ? p.Macros.First(x => x.Id == b.Value) : Chord(b);
        var found = list.FindIndex(o => o.Name == m.Name && o.Repeat == m.Repeat &&
                                        Store.Json(m.Steps) == Store.Json(o.Steps));
        if (found < 0)
        {
            found = list.Count;
            list.Add(m);
        }
        return new byte[] { 5, 1, checked((byte)found) };
    }
    internal static Snapshot Plan(Snapshot b, Profile p, Part parts, bool legacy, bool markers, bool auto = false)
    {
        p.Validate();
        b.Check();
        var t = b.Clone();
        int s = p.Slot, a = s * 42;
        if (parts.HasFlag(Part.Active))
            t.Config[10] = (byte)s;
        if (parts.HasFlag(Part.Light))
        {
            var l = p.Light;
            t.Data[a] = (byte)l.Mode;
            t.Data[a + 1] = (byte)l.Brightness;
            t.Data[a + 2] = (byte)l.Speed;
            t.Data[a + 3] = (byte)(l.Direction == 1 ? 255 : l.Direction);
            bool rainbow = l.Multi || Effects.RainbowOnly(l.Mode);
            if (rainbow != (b.Data[a + 4] != 0))
                t.Data[a + 4] = (byte)(rainbow ? 1 : 0);
            Color(l.Color, t.Data, a + 5);
        }
        if (parts.HasFlag(Part.Colors))
        {
            for (int n = 0; n < 104; n++)
                Color(p.Light.Colors[n], t.Leds[s], 3 * LedIndex(Keys.All[n], legacy));
        }
        if (parts.HasFlag(Part.Keys))
        {
            var list = MacroCodec.Parse(b.Macros);
            int count = list.Count;
            bool edited = false;
            if (auto)
            {
                // The macro pool is shared. Never replace an entry used in another slot.
                var keep = new HashSet<int>();
                for (int slot = 0; slot < 3; slot++)
                    if (slot != s)
                        for (int i = 0; i < b.Count * 3; i += 3)
                            if (b.Maps[slot][i] == 5 && b.Maps[slot][i + 1] == 1)
                                keep.Add(b.Maps[slot][i + 2]);
                foreach (var m in p.Macros.Where(v => v.Balanced() && v.Steps.Count <= 255 &&
                             v.Steps.All(x => x.Delay >= 10 && x.Delay <= 40950 && x.Delay % 10 == 0)))
                {
                    int index = list.FindIndex(x => x.Name == m.Name && x.Repeat == m.Repeat &&
                                                    Store.Json(x.Steps) == Store.Json(m.Steps));
                    if (index < 0)
                    {
                        index = list.FindIndex(x => x.Name == m.Name && !keep.Contains(list.IndexOf(x)));
                        if (index < 0)
                        {
                            index = list.Count;
                            list.Add(m);
                        }
                        else
                            list[index] = m;
                        edited = true;
                    }
                    keep.Add(index);
                }
            }
            foreach (var k in Keys.All)
            {
                if (k.Usb == 0)
                    continue;
                int i = 3 * KeyIndex(b, k, legacy);
                var entry = p.Get(k.Usb);
                var map = b.Maps[s];
                if (!IsDefault(map, i, k) && Decode(map, i, list) == null)
                {
                    if (markers && map[i] == 2 && map[i + 1] == 2 && map[i + 2] >= 104 && map[i + 2] <= 115)
                    {
                    }
                    else
                    {
                        Store.Require(entry == null, L.Pick("Защищённое назначение ", "Protected binding ") + k.Name);
                        continue;
                    }
                }
                BindingBytes(p, entry, k, list, markers).CopyTo(t.Maps[s], i);
            }
            if (edited || list.Count > count)
            {
                Store.Require(count == 0 || MacroCodec.Build(MacroCodec.Parse(b.Macros)).SequenceEqual(b.Macros),
                              L.Pick("Неизвестные данные в таблице макросов.", "Unrecognized macro data."));
                t.Macros = MacroCodec.Build(list);
                Store.Require(t.Macros.Length <= b.Limit,
                              L.Pick("Не хватает памяти макросов.", "Not enough macro memory."));
            }
        }
        t.Check();
        return t;
    }
}
