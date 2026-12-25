using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using JsonMap = System.Collections.Generic.Dictionary<string, object>;

// Data only. Neither firmware code nor application-launch bindings are interpreted.
internal static class EffectFiles
{
    const string Kind = "KeyboardControl.Light";
    internal static object Pack(Light light)
    {
        new Profile { Light = light }.Validate();
        return new { Format = 1, Kind = Kind, Light = light };
    }
    static object Get(JsonMap obj, string key)
    {
        object value;
        return obj != null && obj.TryGetValue(key, out value) ? value : null;
    }
    internal static Light Load(string path, Light current)
    {
        string content;
        using (var stream = File.OpenRead(path))
        {
            Store.Require(stream.Length > 0 && stream.Length <= 1024 * 1024,
                          L.Pick("Файл эффекта должен быть от 1 байта до 1 МБ.",
                                 "Effect files must be between 1 byte and 1 MB."));
            using (var reader = new StreamReader(stream, new UTF8Encoding(false, true), true)) content =
                reader.ReadToEnd();
        }
        if (string.Equals(Path.GetExtension(path), ".conf", StringComparison.OrdinalIgnoreCase))
            return Pattern(content, current);
        var obj = Store.Parse<JsonMap>(content);
        var light = Get(obj, "Light") as JsonMap;
        Store.Require(
            object.Equals(Get(obj, "Format"), 1) &&
            (object.Equals(Get(obj, "Kind"), Kind) || object.Equals(Get(obj, "Model"), "K535-KR")) && light != null &&
            new[] { "Mode", "Brightness", "Speed", "Direction", "Multi", "Color", "Colors" }.All(light.ContainsKey));
        Store.Require(new[] { "Mode", "Brightness", "Speed", "Direction" }.All(k => light[k] is int) &&
                      light["Multi"] is bool && light["Color"] is string);
        var result = Store.Parse<Light>(Store.Json(light));
        new Profile { Light = result }.Validate();
        return result;
    }

    // rgb_keyboard custom-pattern labels refer to physical ANSI positions.
    internal static string Label(Cap key)
    {
        switch (key.Name)
        {
        case "~":
            return "Tilde";
        case "-":
            return "Minus";
        case "=":
            return "Equals";
        case "[":
            return "Bracket_l";
        case "]":
            return "Bracket_r";
        case "\\":
            return "Backslash";
        case "Ins":
            return "Insert";
        case "Del":
            return "Delete";
        case "↑":
            return "Up";
        case "↓":
            return "Down";
        case "←":
            return "Left";
        case "→":
            return "Right";
        case "Caps Lock":
            return "Caps_Lock";
        case ";":
            return "Semicolon";
        case "'":
            return "Apostrophe";
        case "Enter":
            return "Return";
        case "Shift":
            return "Shift_l";
        case ",":
            return "Comma";
        case ".":
            return "Period";
        case "/":
            return "Slash";
        case "RShift":
            return "Shift_r";
        case "Ctrl":
            return "Ctrl_l";
        case "Win":
            return "Super_l";
        case "Alt":
            return "Alt_l";
        case "RAlt":
            return "Alt_r";
        case "RCtrl":
            return "Ctrl_r";
        case "NumLock":
            return "Num_Lock";
        case "Num /":
            return "Num_Slash";
        case "Num *":
            return "Num_Asterisk";
        case "Num -":
            return "Num_Minus";
        case "Num +":
            return "Num_Plus";
        case "Num .":
            return "Num_Period";
        case "Num Enter":
            return "Num_Return";
        }
        return key.Name.Length == 1 ? key.Name.ToLowerInvariant() : key.Name.Replace(' ', '_');
    }
    static Light Pattern(string content, Light current)
    {
        var result = Store.Copy(current);
        if (result.Mode != 20)
            result.Colors = Enumerable.Repeat("#000000", 104).ToArray();
        result.Mode = 20;
        int lineNo = 0;
        var seen = new HashSet<int>();
        foreach (string raw in content.Split('\n'))
        {
            lineNo++;
            var s = raw.Trim();
            if (s.Length == 0 || s.StartsWith("#"))
                continue;
            var fields = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int index =
                Keys.All.FindIndex(k => string.Equals(Label(k), fields[0], StringComparison.OrdinalIgnoreCase));
            string hex =
                fields.Length == 2 ? (fields[1].StartsWith("#") ? "" : "#") + fields[1].ToUpperInvariant() : "";
            Store.Require(index >= 0 && seen.Add(index) && hex.Length == 7 && Store.Rgb(hex),
                          L.Pick("Проверьте имя клавиши и цвет в строке ", "Check key name and colour on line ") +
                              lineNo);
            result.Colors[index] = hex;
        }
        Store.Require(seen.Count > 0);
        new Profile { Light = result }.Validate();
        return result;
    }
}

internal partial class Editor
{
    void ApplyEffect(Light value)
    {
        Checkpoint();
        P.Light = Store.Copy(value);
        pickSet.Clear();
        board.ClearLight();
        Dirty();
        RefreshPanel();
    }
    void ImportEffect()
    {
        var dialog =
            new OpenFileDialog { Title = T("Импорт подсветки", "Import lighting"),
                                 Filter =
                                     T("Подсветка", "Lighting") +
                                     " (*.json, *.conf)|*.json;*.conf|KeyboardControl|*.json|rgb_keyboard|*.conf" };
        if (dialog.ShowDialog(this) != true)
            return;
        ApplyEffect(EffectFiles.Load(dialog.FileName, P.Light));
    }
    void ExportEffect()
    {
        var dialog = new SaveFileDialog { Title = T("Экспорт подсветки", "Export lighting"),
                                          FileName = "KeyboardControl-Light.json",
                                          Filter = "KeyboardControl (*.json)|*.json", DefaultExt = ".json" };
        if (dialog.ShowDialog(this) != true)
            return;
        Store.Require(!Path.GetFullPath(dialog.FileName)
                           .StartsWith(Store.Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
                      T("Выберите папку за пределами Config.", "Choose a folder outside Config."));
        Store.Put(dialog.FileName, EffectFiles.Pack(P.Light));
    }
}
