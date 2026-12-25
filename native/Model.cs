using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Text;

static class L
{
    internal static bool English;
    internal static string Pick(string r, string e) { return English ? e : r; }
    internal static string T(string r)
    {
        if (!English)
            return r;
        switch (r)
        {
        case "Отмена":
            return "Cancel";
        case "Готово":
            return "Done";
        case "Подтверждение":
            return "Confirm";
        case "Запись автозапуска занята другой копией. Отключите её перед переносом программы.":
            return "Disable autostart in the other copy first.";
        case "Для автозапуска переместите программу в папку с более коротким путём.":
            return "Use a shorter path for startup.";
        default:
            return "Windows could not save the startup setting.";
        }
    }
}
public class Stroke
{
    public int Key, Delay = 50;
    public bool Down;
}
public class Macro
{
    public string Id = Guid.NewGuid().ToString("N"), Name = "Macro";
    public int Repeat = 1;
    public List<Stroke> Steps = new List<Stroke>();
    internal bool Balanced()
    {
        var held = new HashSet<int>();
        foreach (var s in Steps)
            if (!(s.Down ? held.Add(s.Key) : held.Remove(s.Key)))
                return false;
        return Steps.Count > 0 && held.Count == 0;
    }
}
public class Binding
{
    public string Kind = "key", Value = "";
    public int Code, Mods;
    internal bool Windows
    {
        get {
            return Kind == "open" || Kind == "text" || Kind == "extended";
        }
    }
    internal string Describe(Profile p)
    {
        switch (Kind)
        {
        case "off":
            return L.Pick("Отключена", "Disabled");
        case "media":
            return Keys.MediaNames[Array.IndexOf(Keys.Media, Code)];
        case "macro":
        case "extended":
            return (Windows ? "Windows / " : "") + p.Macros.First(m => m.Id == Value).Name;
        case "text":
            return L.Pick("Ввести текст", "Type text");
        case "open":
            return Value;
        default:
            return ((Mods & 1) > 0 ? "Ctrl + " : "") + ((Mods & 2) > 0 ? "Shift + " : "") +
                   ((Mods & 4) > 0 ? "Alt + " : "") + ((Mods & 8) > 0 ? "Win + " : "") + Keys.Name(Code);
        }
    }
}
public class Light
{
    public int Mode = 1, Brightness = 4, Speed = 3, Direction = 0;
    public string Color = "#60EDAF";
    public bool Multi = true;
    public string[] Colors = Enumerable.Repeat("#60EDAF", 104).ToArray();
}
public class Profile
{
    public int Format = 1, Slot = 0;
    public string Model = "K535-KR", Name = "Apas";
    public Light Light = new Light();
    public Dictionary<string, Binding> Map = new Dictionary<string, Binding>();
    public List<Macro> Macros = new List<Macro>();
    internal Binding Get(int k)
    {
        Binding b;
        return Map.TryGetValue(k.ToString(), out b) ? b : null;
    }
    internal void Bind(int key, Binding b)
    {
        if (key == 0)
            throw new InvalidOperationException("Fn");
        if (b == null)
            Map.Remove(key.ToString());
        else
            Map[key.ToString()] = b;
    }
    internal void Validate()
    {
        Store.Require(Format == 1 && Model == "K535-KR" && Store.NameOk(Name) && Slot >= 0 && Slot < 3 &&
                      Light != null && Map != null && Macros != null);
        var t = Light;
        Store.Require(Effects.Onboard(t.Mode) && t.Brightness >= 0 && t.Brightness <= 5 && t.Direction >= 0 &&
                      t.Direction <= 3 && t.Speed >= 0 && t.Speed <= 5 && Store.Rgb(t.Color) && t.Colors != null &&
                      t.Colors.Length == 104 && t.Colors.All(Store.Rgb));
        var ids = new HashSet<string>();
        Store.Require(Macros.Count <= 512);
        foreach (var m in Macros)
        {
            Store.Require(m != null && Store.NameOk(m.Name) && m.Id != null &&
                          Regex.IsMatch(m.Id, @"\A[a-zA-Z0-9_-]{1,48}\z") && ids.Add(m.Id) && m.Repeat >= 1 &&
                          m.Repeat <= 255 && m.Steps != null && m.Steps.Count <= 4096);
            foreach (var s in m.Steps)
                Store.Require(s != null && s.Delay >= 0 && s.Delay <= 600000 && s.Key > 0 &&
                              Keys.By.ContainsKey(s.Key));
        }
        foreach (var pair in Map)
        {
            int key;
            var b = pair.Value;
            Store.Require(int.TryParse(pair.Key, out key) && key > 0 && Keys.By.ContainsKey(key) &&
                          key.ToString() == pair.Key && b != null && b.Value != null && b.Value.Length <= 8192);
            switch (b.Kind)
            {
            case "key":
                Store.Require(b.Code > 0 && Keys.By.ContainsKey(b.Code) && b.Mods >= 0 && b.Mods < 16);
                break;
            case "media":
                Store.Require(Keys.Media.Contains(b.Code));
                break;
            case "off":
                break;
            case "extended":
            case "macro":
                Store.Require(ids.Contains(b.Value));
                break;
            case "open":
            case "text":
                Store.Require(!String.IsNullOrWhiteSpace(b.Value) && !b.Value.Contains('\0'));
                if (b.Kind == "open")
                    Store.Require(!b.Value.Any(char.IsControl));
                break;
            default:
                Store.Require(false);
                break;
            }
        }
        Store.Require(Map.Values.Count(b => b.Windows) <= 12);
    }
}
public class Settings
{
    public int Active, Format = 1;
    public bool Dark = true, English, Tray, StartHidden, Motion = true, Background;
    public string Accent = "#67EDAC";
    public double W = 1280, H = 790;
    public WindowPlacement Placement;
    public List<Profile> Profiles = new List<Profile> { new Profile { Name = "Основной" } };
    internal void Validate()
    {
        Store.Require(Format == 1 && Profiles != null && Active >= 0 && Active < Profiles.Count &&
                      Store.Rgb(Accent) && W >= 800 && W <= 10000 && H >= 500 && H <= 10000);
        foreach (var p in Profiles)
            p.Validate();
    }
}
internal static class Store
{
    internal static string Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config");
    internal static string FileName
    {
        get {
            return Path.Combine(Root, "KeyboardControl.json");
        }
    }
    internal static string Notice = "";
    internal static bool NameOk(string s)
    {
        return !string.IsNullOrWhiteSpace(s) && s.Length <= 48 && !s.Any(char.IsControl);
    }
    internal static bool Rgb(string s) { return s != null && Regex.IsMatch(s, @"\A#[0-9A-Fa-f]{6}\z"); }
    internal static void Require(bool ok, string msg = null)
    {
        if (!ok)
            throw new InvalidDataException(msg ?? L.Pick("Некорректные данные или несовместимый формат.",
                                                         "Invalid data or incompatible format."));
    }
    static JavaScriptSerializer Serializer()
    {
        return new JavaScriptSerializer { MaxJsonLength = 16000000, RecursionLimit = 30 };
    }
    internal static string Json(object p) { return Serializer().Serialize(p); }
    internal static T Parse<T>(string s) { return Serializer().Deserialize<T>(s); }
    internal static T Copy<T>(T p) { return Parse<T>(Json(p)); }
    internal static T Read<T>(string path)
    {
        string s;
        using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Require(input.Length > 0 && input.Length <= 16000000);
            using (var reader = new StreamReader(input, new UTF8Encoding(false, true), true)) s = reader.ReadToEnd();
        }
        var obj = Serializer().DeserializeObject(s) as Dictionary<string, object>;
        Require(obj != null && obj.ContainsKey("Format"));
        if (typeof(T) == typeof(Profile))
            Require(new[] { "Model", "Light", "Map", "Macros", "Name", "Slot" }.All(obj.ContainsKey));
        if (typeof(T) == typeof(Settings))
            Require(obj.ContainsKey("Profiles") && obj.ContainsKey("Active"));
        if (typeof(T) == typeof(Snapshot))
            Require(new[] { "Identity", "Config", "Data", "Macros", "Maps", "Leds" }.All(obj.ContainsKey));
        return Serializer().ConvertToType<T>(obj);
    }
    // Old profiles may refer to a removed preview. Only translate known legacy
    // IDs on file input. Never reinterpret an unknown device response.
    static void UpgradeProfile(Profile profile)
    {
        if (profile != null && profile.Light != null && profile.Light.Mode >= 1001 && profile.Light.Mode <= 1050)
            profile.Light.Mode = 6;
    }
    internal static Profile Import(string path)
    {
        var p = Read<Profile>(path);
        UpgradeProfile(p);
        p.Validate();
        return p;
    }
    internal static void Put(string path, object data, bool bak = false)
    {
        var raw = Encoding.UTF8.GetBytes(Json(data));
        Require(raw.Length <= 16000000);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var f = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                f.Write(raw, 0, raw.Length);
                f.Flush(true);
            }
            if (File.Exists(path))
                File.Replace(tmp, path, bak ? path + ".bak" : null);
            else
                File.Move(tmp, path);
        }
        finally
        {
            if (File.Exists(tmp))
                File.Delete(tmp);
        }
    }
    internal static Settings Load()
    {
        foreach (var f in new[] { FileName, FileName + ".bak" })
            if (File.Exists(f))
            {
                try
                {
                    var d = Read<Settings>(f);
                    if (d.Profiles != null)
                        d.Profiles.ForEach(UpgradeProfile);
                    d.Validate();
                    if (f != FileName)
                        Notice = "bak";
                    return d;
                }
                catch (Exception)
                {
                    Notice = "bad";
                    try
                    {
                        File.Move(f, f + ".invalid-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
                    }
                    catch
                    {
                        Notice = "readonly";
                        break;
                    }
                }
            }
        return new Settings();
    }
    internal static void Save(Settings s)
    {
        s.Validate();
        Require(Notice != "readonly", FileName);
        Put(FileName, s, true);
    }
}
