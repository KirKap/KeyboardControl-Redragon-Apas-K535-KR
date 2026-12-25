using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Text;

[Flags]
internal enum Part
{
    None = 0,
    Light = 1,
    Colors = 2,
    Keys = 4,
    Macros = 8,
    Active = 16,
    All = 31
}
internal interface IWire : IDisposable
{
    string Identity { get; }
    bool Sim { get; }
    byte[] Exchange(byte[] bytes);
}
public class Snapshot
{
    public int Format = 1;
    public string Identity;
    public byte[] Config, Data, Macros;
    public byte[][] Maps, Leds;
    internal int Span
    {
        get {
            return Identity.StartsWith("0C45:5004") ? 378 : 512;
        }
    }
    internal int Limit
    {
        get {
            return Config[11] * 128;
        }
    }
    internal int Count
    {
        get {
            return Span == 378 ? 126 : 128;
        }
    }
    internal int Active
    {
        get {
            return Config[10];
        }
    }
    internal Snapshot Clone() { return Store.Copy(this); }
    internal string Fingerprint()
    {
        using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter
            .ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Store.Json(this))))
            .Replace("-", "")
            .ToLowerInvariant();
    }
    internal void Check()
    {
        Store.Require(Format == 1 && !string.IsNullOrEmpty(Identity) && Config != null && Config.Length == 44 &&
                      Config[0] == 85 && Config[1] == 170 && Active < 3 && Limit >= 128 && Limit <= 16384 &&
                      Identity.StartsWith(BitConverter.ToUInt16(Config, 4).ToString("X4") + ":" +
                                              BitConverter.ToUInt16(Config, 6).ToString("X4") + ":",
                                          StringComparison.Ordinal));
        Store.Require(Data != null && Data.Length == 126 && Maps != null && Leds != null && Macros != null &&
                      Maps.Length == 3 && Leds.Length == 3 && Maps.All(x => x != null && x.Length == Span) &&
                      Leds.All(x => x != null && x.Length == Count * 3) && Macros.Length <= Limit &&
                      Macros.Length >= 16);
        Store.Require(Macros.Length == 16 && (Macros.All(v => v == 0) || Macros.All(v => v == 255)) ||
                      Macros[0] == 170 && Macros[1] == 85 && BitConverter.ToUInt16(Macros, 2) == Macros.Length);
    }
    internal bool Same(Snapshot b)
    {
        return Identity == b.Identity && Config.SequenceEqual(b.Config) && Data.SequenceEqual(b.Data) &&
               Macros.SequenceEqual(b.Macros) &&
               Enumerable.Range(0, 3).All(i => Maps[i].SequenceEqual(b.Maps[i]) && Leds[i].SequenceEqual(b.Leds[i]));
    }
    internal Part Changed(Snapshot t)
    {
        Part r = 0;
        if (!Config.SequenceEqual(t.Config))
            r |= Part.Active;
        if (!Data.SequenceEqual(t.Data))
            r |= Part.Light;
        if (!Macros.SequenceEqual(t.Macros))
            r |= Part.Macros;
        for (int i = 0; i < 3; i++)
        {
            if (!Maps[i].SequenceEqual(t.Maps[i]))
                r |= Part.Keys;
            if (!Leds[i].SequenceEqual(t.Leds[i]))
                r |= Part.Colors;
        }
        return r;
    }
}
internal sealed class Protocol
{
    readonly IWire wire;
    internal Protocol(IWire w) { wire = w; }
    internal static bool IsApas0103(string id) { return id.StartsWith("320F:5000:0103:", StringComparison.Ordinal); }
    internal static int Sum(byte[] b)
    {
        int n = 0;
        for (int i = 3; i < 64; i++)
            n += b[i];
        return n;
    }
    internal static byte[] Packet(int cmd, int addr = 0, int length = 0, byte[] src = null, int at = 0)
    {
        Store.Require(cmd >= 1 && cmd <= 17 && addr >= 0 && addr <= 65535 && length >= 0 && length <= 56);
        var b = new byte[64];
        b[0] = 4;
        b[3] = (byte)cmd;
        b[4] = (byte)length;
        b[5] = (byte)addr;
        b[6] = (byte)(addr >> 8);
        if (src != null)
            Buffer.BlockCopy(src, at, b, 8, length);
        int n = Sum(b);
        b[1] = (byte)n;
        b[2] = (byte)(n >> 8);
        return b;
    }
    byte[] Ask(int cmd, int pos = 0, int len = 0, byte[] src = null, int at = 0, bool verifyEcho = false)
    {
        var request = Packet(cmd, pos, len, src, at);
        byte[] b = wire.Exchange(request);
        string error = L.Pick("Неверный ответ HID на команду ", "Invalid HID response to ") + cmd.ToString("X2");
        Store.Require(b != null && b.Length == 64 && b[0] == 4 && b[3] == cmd && b[7] == 0, error);
        // Apas 0103 echoes the request checksum. Check the entire header and read the payload twice.
        if (verifyEcho)
        {
            Store.Require(request.Take(8).SequenceEqual(b.Take(8)), error);
            var again = wire.Exchange(request);
            Store.Require(again != null && again.Length == 64 && b.Take(8 + len).SequenceEqual(again.Take(8 + len)),
                          L.Pick("Повторное чтение не совпало. Команда ", "Inconsistent read for command ") +
                              cmd.ToString("X2"));
        }
        else
            Store.Require(Sum(b) == BitConverter.ToUInt16(b, 1), error);
        return b;
    }
    byte[] Read(int cmd, int len, int start = 0)
    {
        var data = new byte[len];
        for (int i = 0; i < len; i += 56)
        {
            int n = Math.Min(56, len - i);
            var b = Ask(cmd, start + i, n, verifyEcho: IsApas0103(wire.Identity));
            Store.Require(b[4] == n && BitConverter.ToUInt16(b, 5) == start + i,
                          L.Pick("Не совпадает адрес или размер ответа.", "Unexpected reply address or length."));
            Buffer.BlockCopy(b, 8, data, i, n);
        }
        return data;
    }
    internal Snapshot ReadAll()
    {
        var b = new Snapshot { Identity = wire.Identity, Config = Read(3, 44), Maps = new byte[3][],
                               Leds = new byte[3][] };
        Store.Require(b.Config[0] == 85 && b.Config[1] == 170 && b.Active < 3 && b.Limit >= 128 && b.Limit <= 16384 &&
                          b.Identity.StartsWith(BitConverter.ToUInt16(b.Config, 4).ToString("X4") + ":" +
                                                    BitConverter.ToUInt16(b.Config, 6).ToString("X4") + ":",
                                                StringComparison.Ordinal),
                      L.Pick("Ответ устройства не совпадает с K535.", "The response does not match K535."));
        b.Data = Read(5, 126);
        for (int i = 0; i < 3; i++)
        {
            b.Maps[i] = Read(7, b.Span, i * b.Span);
            b.Leds[i] = Read(16, b.Count * 3, i * 512);
        }
        var head = Read(9, 16);
        int size = BitConverter.ToUInt16(head, 2);
        if (head.All(z => z == 0) || head.All(z => z == 255))
            b.Macros = head;
        else
        {
            Store.Require(head[0] == 170 && head[1] == 85 && size >= 16 && size <= b.Limit,
                          L.Pick("Неизвестная таблица макросов.", "Unknown macro table."));
            b.Macros = Read(9, size);
        }
        b.Check();
        return b;
    }
    void Push(int cmd, int addr, byte[] data, int chunk = 56)
    {
        for (int n = 0; n < data.Length; n += chunk)
            Ask(cmd, addr + n, Math.Min(chunk, data.Length - n), data, n);
    }
    internal void Apply(Snapshot original, Snapshot target, Part allowed, Action<Snapshot> backup)
    {
        original.Check();
        target.Check();
        var changed = original.Changed(target);
        Store.Require(target.Identity == wire.Identity && original.Identity == target.Identity &&
                      (changed & ~allowed) == 0 &&
                      Enumerable.Range(0, 44).All(i => i == 10 || target.Config[i] == original.Config[i]));
        if (changed == Part.None)
            return;
        Store.Require(original.Same(ReadAll()),
                      L.Pick("Данные изменились. Считайте их ещё раз.", "State changed. Read the device again."));
        backup(original);
        Ask(1);
        // Commit only when every transfer has been acknowledged. A failure requires a fresh connection.
        if (!original.Macros.SequenceEqual(target.Macros))
            Push(10, 0, target.Macros);
        for (int s = 0; s < 3; s++)
        {
            if (!original.Maps[s].SequenceEqual(target.Maps[s]))
                Push(8, s * original.Span, target.Maps[s]);
            for (int i = 0; i < target.Leds[s].Length; i += 3)
            {
                if (!Enumerable.Range(i, 3).All(k => original.Leds[s][k] == target.Leds[s][k]))
                    Ask(17, s * 512 + i, 3, target.Leds[s], i);
            }
            for (int i = 42 * s; i < 42 * (s + 1);)
            {
                if (original.Data[i] == target.Data[i])
                {
                    i++;
                    continue;
                }
                int first = i++;
                while (i < 42 * (s + 1) && original.Data[i] != target.Data[i])
                    i++;
                Ask(6, first, i - first, target.Data, first);
            }
        }
        if (original.Active != target.Active)
            Push(4, 0, target.Config);
        if (!wire.Sim)
            Thread.Sleep(10);
        Ask(2);
        Store.Require(ReadAll().Same(target), L.Pick("Проверка чтением не прошла. Проверьте резервную копию.",
                                                     "Readback mismatch. Check the backup."));
    }
}
// An independent byte-level device that models staged writes and power loss.
internal sealed class SimWire : IWire
{
    internal Snapshot Memory;
    Snapshot staged;
    internal int Writes, Fault = -1;
    internal bool Drop = false;
    public bool Sim
    {
        get {
            return true;
        }
    }
    public string Identity
    {
        get {
            return Memory.Identity;
        }
    }
    public void Dispose() {}
    internal SimWire(bool alt = false)
    {
        var b = Memory = new Snapshot { Identity = alt ? "320F:5000:TEST" : "0C45:5004:TEST",
                                        Config = new byte[44],
                                        Maps = new byte[3][],
                                        Leds = new byte[3][],
                                        Data = new byte[126],
                                        Macros = MacroCodec.Build(new List<Macro>()) };
        Array.Copy(alt ? new byte[] { 85, 170, 255, 2, 15, 50, 0, 80, 4, 1, 0, 24 }
                       : new byte[] { 85, 170, 255, 2, 69, 12, 4, 80, 4, 1, 0, 24 },
                   b.Config, 12);
        for (int i = 0; i < 3; i++)
        {
            b.Maps[i] = new byte[b.Span];
            b.Leds[i] = new byte[b.Count * 3];
            foreach (var k in Keys.All)
                Codec.Key(k.Usb).CopyTo(b.Maps[i], k.Index * 3);
            new byte[] { 6, 3, 2, 0, 1, 50, 190, 210 }.CopyTo(b.Data, i * 42);
            b.Data[i * 42 + 28] = 179; // reserved field must survive
        }
    }
    public byte[] Exchange(byte[] req)
    {
        Store.Require(req.Length == 64 && req[0] == 4 && Protocol.Sum(req) == BitConverter.ToUInt16(req, 1));
        var r = (byte[])req.Clone();
        int c = req[3], n = req[4], a = BitConverter.ToUInt16(req, 5);
        if (Fault == c)
        {
            staged = null;
            throw new IOException("USB " + c);
        }
        byte[] buf = null;
        if (c == 1)
        {
            Store.Require(staged == null);
            staged = Memory.Clone();
            Writes++;
        }
        else if (c == 2)
        {
            Store.Require(staged != null);
            if (!Drop)
                Memory = staged;
            staged = null;
        }
        else
        {
            bool writing = c == 4 || c == 6 || c == 8 || c == 10 || c == 17;
            Snapshot b = writing ? staged : Memory;
            Store.Require(b != null);
            switch (c)
            {
            case 3:
            case 4:
                buf = b.Config;
                break;
            case 5:
            case 6:
                buf = b.Data;
                break;
            case 7:
            case 8:
                buf = b.Maps[a / b.Span];
                a %= b.Span;
                break;
            case 16:
            case 17:
                buf = b.Leds[a / 512];
                a %= 512;
                break;
            case 9:
            case 10:
                if (c == 10 && a == 0)
                    b.Macros = new byte[req[8] == 170 ? BitConverter.ToUInt16(req, 10) : 16];
                buf = b.Macros;
                break;
            default:
                throw new InvalidOperationException();
            }
            if (writing)
            {
                Buffer.BlockCopy(req, 8, buf, a, n);
                Writes++;
            }
            else
                Buffer.BlockCopy(buf, a, r, 8, n);
        }
        int ck = Protocol.Sum(r);
        r[1] = (byte)ck;
        r[2] = (byte)(ck >> 8);
        return r;
    }
}
