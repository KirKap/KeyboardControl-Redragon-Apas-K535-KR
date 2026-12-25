using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text;
using System.Windows.Interop;
using System.Linq;

// Raw Input is subscribed only during device identification, marker verification
// or an armed Windows mapping. It never suppresses other keyboard events.
internal class Host : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct RawDevice
    {
        public ushort Page, Usage;
        public uint Flags;
        public IntPtr Window;
    }
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(RawDevice[] a, uint count, uint cb);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr h, uint what, IntPtr data, ref uint n, uint header);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint GetRawInputDeviceInfo(IntPtr h, uint cmd, StringBuilder str, ref uint size);
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)]
        public int Type;
        [FieldOffset(8)]
        public ushort Vk;
        [FieldOffset(10)]
        public ushort Scan;
        [FieldOffset(12)]
        public uint Flags;
    }
    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, Input[] a, int size);
    IntPtr hwnd;
    Guid id;
    Action<int> callback;
    HashSet<int> held = new HashSet<int>();
    internal Host(IntPtr h)
    {
        hwnd = h;
        HwndSource.FromHwnd(h).AddHook(Wnd);
    }
    internal void Listen(Guid source, Action<int> hit)
    {
        Dispose();
        Store.Require(source != Guid.Empty);
        var r = new RawDevice { Page = 1, Usage = 6, Window = hwnd, Flags = 0x2100 };
        if (!RegisterRawInputDevices(new[] { r }, 1, (uint)Marshal.SizeOf(r)))
            throw new Win32Exception();
        id = source;
        callback = hit;
    }
    public void Dispose()
    {
        if (callback != null)
        {
            callback = null;
            var dev = new RawDevice { Page = 1, Usage = 6, Flags = 1 };
            RegisterRawInputDevices(new[] { dev }, 1, (uint)Marshal.SizeOf(dev));
        }
        held.Clear();
    }
    internal void Trigger(Guid source, int key, bool up)
    {
        if (id != source || source == Guid.Empty || key < 123 || key > 135 || callback == null)
            return;
        if (up)
            held.Remove(key);
        else if (held.Add(key))
            callback(key);
    }
    IntPtr Wnd(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done)
    {
        if (msg != 0xff || callback == null)
            return IntPtr.Zero;
        uint len = 40;
        var p = Marshal.AllocHGlobal(40);
        try
        {
            if (GetRawInputData(l, 0x10000003, p, ref len, 24) != 40 || Marshal.ReadInt32(p) != 1)
                return IntPtr.Zero;
            int vk = Marshal.ReadInt16(p, 30);
            if (vk < 123 || vk > 135)
                return IntPtr.Zero;
            IntPtr dev = Marshal.ReadIntPtr(p, 8);
            uint size = 1024;
            var path = new StringBuilder(1024);
            if (GetRawInputDeviceInfo(dev, 0x20000007, path, ref size) == uint.MaxValue)
                return IntPtr.Zero;
            var source = ApasHid.Container(path.ToString());
            Trigger(source, vk, (Marshal.ReadInt16(p, 26) & 1) != 0);
        }
        finally
        {
            Marshal.FreeHGlobal(p);
        }
        return IntPtr.Zero;
    }
    internal static bool ValidTarget(string s)
    {
        Uri u;
        if (Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") && u.Host != "")
            return true;
        return !String.IsNullOrWhiteSpace(s) && s.Length > 3 && s[1] == ':' && s[2] == '\\' && File.Exists(s);
    }
    static void Send(int value, bool release, bool text = false, bool ext = false)
    {
        var input = new Input { Type = 1, Vk = (ushort)(text ? 0 : value), Scan = (ushort)(text ? value : 0),
                                Flags = (uint)((release ? 2 : 0) | (text ? 4 : 0) | (ext ? 1 : 0)) };
        if (SendInput(1, new[] { input }, 40) != 1)
            throw new Win32Exception();
    }
    internal static async Task Play(Profile profile, Binding b, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if (b.Kind == "open")
        {
            Store.Require(ValidTarget(b.Value));
            Process.Start(new ProcessStartInfo { FileName = b.Value, UseShellExecute = true });
            return;
        }
        if (b.Kind == "text")
        {
            int i = 0;
            foreach (char ch in b.Value.Replace("\r\n", "\n").Replace('\r', '\n'))
            {
                cancel.ThrowIfCancellationRequested();
                bool enter = ch == '\n';
                Send(enter ? 13 : ch, false, !enter);
                Send(enter ? 13 : ch, true, !enter);
                if (++i % 20 == 0)
                    await Task.Delay(10, cancel);
            }
            return;
        }
        var m = profile.Macros.First(x => x.Id == b.Value);
        Store.Require(m.Balanced());
        var down = new HashSet<int>();
        try
        {
            for (int r = 0; r < m.Repeat; r++)
                foreach (var ev in m.Steps)
                {
                    cancel.ThrowIfCancellationRequested();
                    var k = Keys.By[ev.Key];
                    Send(k.Vk, !ev.Down, false, k.Usb == 88);
                    if (ev.Down)
                        down.Add(ev.Key);
                    else
                        down.Remove(ev.Key);
                    await Task.Delay(ev.Delay, cancel);
                }
        }
        finally
        {
            foreach (int key in down)
                try
                {
                    Send(Keys.By[key].Vk, true, false, key == 88);
                }
                catch (Win32Exception)
                {
                }
        }
    }
}
internal partial class Editor
{
    Host host;
    CancellationTokenSource run;
    bool armed;
    HashSet<int> markers = new HashSet<int>();
    bool VerifiedMarkers
    {
        get {
            return wire is ApasHid && markers.Count == 12 && allowed.HasFlag(Part.Keys);
        }
    }
    void InitInput() { host = new Host(new WindowInteropHelper(this).EnsureHandle()); }
    void Disarm()
    {
        armed = false;
        if (host != null)
            host.Dispose();
        if (run != null)
            run.Cancel();
    }
    void ResumeActions()
    {
        if (armed || pending || busy || !cfg.Background || !VerifiedMarkers || current == null ||
            current.Active != P.Slot || !P.Map.Values.Any(x => x.Windows))
            return;
        try { Arm(); }
        catch (Exception e) { Disarm(); notice = e.GetBaseException().Message; }
    }
    void Arm()
    {
        var usb = wire as ApasHid;
        Store.Require(cfg.Background && VerifiedMarkers && current != null && current.Active == P.Slot &&
                      usb != null);
        var p = Store.Copy(P);
        var bindings = p.Map.Where(x => x.Value.Windows).ToArray();
        Store.Require(bindings.Length != 0);
        foreach (var a in bindings)
        {
            int k = int.Parse(a.Key);
            var entry = Codec.Key(Codec.Marker(p, k));
            Store.Require(
                current.Maps[p.Slot].Skip(3 * Codec.KeyIndex(current, Keys.By[k], legacy)).Take(3).SequenceEqual(entry),
                T("Сначала запишите назначения в активный слот.", "Write the bindings to the active slot first."));
        }
        Disarm();
        if (host == null)
            InitInput();
        host.Listen(usb.Device.ContainerId,
                    vk =>
                    {
                        if (!armed || busy || recording || run != null || vk < 124 || !CanAct())
                            return;
                        var kv = bindings.FirstOrDefault(x => Codec.Marker(p, int.Parse(x.Key)) == vk - 20);
                        if (kv.Value != null)
                            RunBinding(p, kv.Value);
                    });
        armed = true;
    }
    async void RunBinding(Profile p, Binding b)
    {
        run = new CancellationTokenSource();
        try
        {
            await Host.Play(p, b, run.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e)
        {
            Error(e.Message);
        }
        finally
        {
            run.Dispose();
            run = null;
        }
    }
}
