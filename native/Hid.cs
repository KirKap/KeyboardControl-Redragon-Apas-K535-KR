using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Linq;

// One HID interface may be split into several top-level collections by Windows.
// Only open data handles for the validated vendor collection, never the boot keyboard.
internal sealed class ApasHid : IWire
{
    const string K = "kernel32.dll", H = "hid.dll", S = "setupapi.dll";
    [DllImport(H)]
    static extern void HidD_GetHidGuid(out Guid id);
    [DllImport(S, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr parent, uint flags);
    [DllImport(S, SetLastError = true)]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr h, IntPtr dev, ref Guid g, uint index, IntPtr data);
    [DllImport(S, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr h, IntPtr data, IntPtr detail, uint length,
                                                       out uint need, IntPtr dev);
    [DllImport(S)]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
    [DllImport(K, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition,
                                            uint flags, IntPtr tpl);
    [DllImport(H)]
    static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pp);
    [DllImport(H)]
    static extern bool HidD_FreePreparsedData(IntPtr pp);
    [DllImport(H)]
    static extern int HidP_GetCaps(IntPtr pp, [Out] ushort[] caps);
    [DllImport(H)]
    static extern int HidP_GetButtonCaps(int type, [Out] byte[] buf, ref ushort len, IntPtr pp);
    [DllImport(H)]
    static extern int HidP_GetValueCaps(int type, [Out] byte[] buf, ref ushort len, IntPtr pp);
    [DllImport(H)]
    static extern bool HidD_GetAttributes(SafeFileHandle h, [In, Out] ushort[] a);
    static SafeFileHandle Open(string path, uint access, bool async = false)
    {
        var h = CreateFile(path, access, 3, IntPtr.Zero, 3, async ? 0x40000000u : 0, IntPtr.Zero);
        if (h.IsInvalid)
            throw new Win32Exception();
        return h;
    }
    internal static bool Matches(string path)
    {
        return Regex.IsMatch(path, @"^\\\\\?\\hid#vid_(0c45&pid_5004|320f&pid_5000)&mi_01[&#]",
                             RegexOptions.IgnoreCase);
    }
    internal static List<string> Paths()
    {
        Guid g;
        HidD_GetHidGuid(out g);
        var ret = new List<string>();
        var h = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 18);
        if (h.ToInt64() == -1)
            throw new Win32Exception();
        var info = Marshal.AllocHGlobal(32);
        try
        {
            Marshal.WriteInt32(info, 32);
            for (uint i = 0; SetupDiEnumDeviceInterfaces(h, IntPtr.Zero, ref g, i, info); i++)
            {
                uint n;
                SetupDiGetDeviceInterfaceDetail(h, info, IntPtr.Zero, 0, out n, IntPtr.Zero);
                if (n < 8 || n > 65536)
                    continue;
                var b = Marshal.AllocHGlobal((int)n);
                try
                {
                    Marshal.WriteInt32(b, 8);
                    if (!SetupDiGetDeviceInterfaceDetail(h, info, b, n, out n, IntPtr.Zero))
                        continue;
                    string path = Marshal.PtrToStringUni(IntPtr.Add(b, 4)).ToLowerInvariant();
                    if (Matches(path))
                        ret.Add(path);
                }
                finally
                {
                    Marshal.FreeHGlobal(b);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(info);
            SetupDiDestroyDeviceInfoList(h);
        }
        return ret;
    }
    static HashSet<byte> Ids(IntPtr pp, ushort[] caps, int type)
    {
        var ids = new HashSet<byte>();
        for (int k = 0; k < 2; k++)
        {
            ushort count = caps[23 + type * 3 + k];
            if (count == 0 || count > 4000)
                continue;
            var bytes = new byte[count * 72];
            int result = k == 0 ? HidP_GetButtonCaps(type, bytes, ref count, pp)
                                : HidP_GetValueCaps(type, bytes, ref count, pp);
            if (result >= 0)
                for (int n = 0; n < count; n++)
                    ids.Add(bytes[n * 72 + 2]);
        }
        return ids;
    }

    [DllImport(S, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiOpenDeviceInterface(IntPtr set, string path, uint flags, IntPtr info);
    [DllImport(S, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceProperty(IntPtr set, IntPtr data, ref DeviceProp key, out uint kind,
                                                out Guid value, uint size, out uint need, uint flags);
    [StructLayout(LayoutKind.Sequential)]
    struct DeviceProp
    {
        public Guid fmt;
        public uint pid;
    }
    internal static Guid Container(string path)
    {
        Guid g;
        HidD_GetHidGuid(out g);
        var set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 18);
        if (set == new IntPtr(-1))
            return Guid.Empty;
        var info = Marshal.AllocHGlobal(32);
        var data = Marshal.AllocHGlobal(32);
        try
        {
            Marshal.WriteInt32(info, 32);
            Marshal.WriteInt32(data, 32);
            if (!SetupDiOpenDeviceInterface(set, path, 0, info))
                return Guid.Empty;
            uint need, kind;
            SetupDiGetDeviceInterfaceDetail(set, info, IntPtr.Zero, 0, out need, data);
            var key = new DeviceProp { fmt = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), pid = 2 };
            Guid v;
            if (SetupDiGetDeviceProperty(set, data, ref key, out kind, out v, 16, out need, 0) && kind == 13)
                return v;
            return Guid.Empty;
        }
        finally
        {
            Marshal.FreeHGlobal(info);
            Marshal.FreeHGlobal(data);
            SetupDiDestroyDeviceInfoList(set);
        }
    }
    internal class Candidate
    {
        internal string Path, Id;
        internal Guid ContainerId;
    }
    internal static List<Candidate> Scan()
    {
        var list = new List<Candidate>();
        foreach (var p in Paths())
        {
            try
            {
                using (var h = Open(p, 0))
                {
                    ushort[] a = { 12, 0, 0, 0, 0, 0 };
                    IntPtr pp;
                    if (!HidD_GetAttributes(h, a) ||
                        !((a[2] == 0xc45 && a[3] == 0x5004) || (a[2] == 0x320f && a[3] == 0x5000)) ||
                        !HidD_GetPreparsedData(h, out pp))
                        continue;
                    try
                    {
                        var c = new ushort[32];
                        if (HidP_GetCaps(pp, c) < 0 || c[0] != 0x92 || c[1] != 0xff1c || c[2] != 64 || c[3] != 64 ||
                            !Ids(pp, c, 0).Contains(4) || !Ids(pp, c, 1).Contains(4))
                            continue;
                        var id = Container(p);
                        list.Add(new Candidate { Path = p, ContainerId = id,
                                                 Id = String.Format("{0:X4}:{1:X4}:{2:X4}", a[2], a[3], a[4]) });
                    }
                    finally
                    {
                        HidD_FreePreparsedData(pp);
                    }
                }
            }
            catch (Win32Exception)
            {
                continue;
            }
        }
        return list;
    }
    FileStream stream;
    public string Identity { get; private set; }
    public bool Sim
    {
        get {
            return false;
        }
    }
    internal readonly Candidate Device;
    internal Part Allowed;
    internal ApasHid(Candidate c)
    {
        var all = Scan();
        Store.Require(c.ContainerId != Guid.Empty && all.Count == 1 && all[0].ContainerId == c.ContainerId &&
                      all[0].Path == c.Path && all[0].Id == c.Id);
        Device = c;
        Identity = c.Id + ":" + c.ContainerId.ToString("N");
        stream = new FileStream(Open(c.Path, 0xc0000000, true), FileAccess.ReadWrite, 64, true);
    }
    [DllImport("kernel32.dll")]
    static extern bool CancelIoEx(SafeFileHandle handle, IntPtr ov);
    void Wait(System.Threading.Tasks.Task t)
    {
        if (!t.Wait(1300))
        {
            CancelIoEx(stream.SafeFileHandle, IntPtr.Zero);
            throw new TimeoutException(L.Pick("Нет ответа от Apas.", "Apas did not respond."));
        }
    }
    public byte[] Exchange(byte[] b)
    {
        var rx = new byte[64];
        switch (b[3])
        {
        case 3:
        case 5:
        case 7:
        case 9:
        case 16:
            break;
        case 1:
        case 2:
            Store.Require(Allowed != 0);
            break;
        case 4:
            Store.Require(Allowed.HasFlag(Part.Active));
            break;
        case 6:
            Store.Require(Allowed.HasFlag(Part.Light));
            break;
        case 8:
            Store.Require(Allowed.HasFlag(Part.Keys));
            break;
        case 10:
            Store.Require(Allowed.HasFlag(Part.Macros));
            break;
        case 17:
            Store.Require(Allowed.HasFlag(Part.Colors));
            break;
        default:
            throw new InvalidOperationException("HID");
        }
        Wait(stream.WriteAsync(b, 0, 64));
        var task = stream.ReadAsync(rx, 0, 64);
        Wait(task);
        Store.Require(task.Result == 64);
        return rx;
    }
    public void Dispose()
    {
        if (stream != null)
        {
            stream.Dispose();
            stream = null;
        }
    }
}
