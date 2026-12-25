using System;
using System.IO;
using Microsoft.Win32;

// The Windows entry belongs to this installation, while the display mode
// travels with Config. Opening or copying a config never enables startup.
internal sealed class StartupRegistration
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "KeyboardControl";
    internal const string Argument = "--autostart";
    readonly string command;
    readonly Func<string> read;
    readonly Action<string> write;

    internal StartupRegistration(string path, Func<string> read, Action<string> write)
    {
        command = "\"" + path + "\" " + Argument;
        this.read = read;
        this.write = write;
    }

    internal static StartupRegistration ForProgram(bool preview)
    {
        string path = System.Reflection.Assembly.GetExecutingAssembly().Location;
        if (preview)
        {
            string value = null;
            return new StartupRegistration(path, () => value, x => value = x);
        }
        return WithShortcut(path, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), Name + ".lnk"));
    }
    internal static StartupRegistration WithShortcut(string path, string link)
    {
        Func<dynamic> shortcut = () => {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            return shell.CreateShortcut(link);
        };
        Func<string> legacy = () => {
            using (var key = Registry.CurrentUser.OpenSubKey(Run))
            {
                var value = key == null ? null : key.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                return value == null ? null : value as string ?? "";
            }
        };
        return new StartupRegistration(path, () => {
            string old = legacy();
            if (!File.Exists(link))
                return old;
            dynamic sc = shortcut();
            string cmd = "\"" + (string)sc.TargetPath + "\" " + (string)sc.Arguments;
            return old == null || old == cmd ? cmd : "";
        }, value => {
            if (value == null)
            {
                if (File.Exists(link))
                    File.Delete(link);
                if (legacy() == "\"" + path + "\" " + Argument)
                    using (var key = Registry.CurrentUser.OpenSubKey(Run, true))
                        key.DeleteValue(Name, false);
                return;
            }
            dynamic sc = shortcut();
            sc.TargetPath = path;
            sc.Arguments = Argument;
            sc.WorkingDirectory = Path.GetDirectoryName(path);
            sc.Description = Name;
            sc.IconLocation = path + ",0";
            sc.Save();
        });
    }

    internal bool Enabled()
    {
        string current = read();
        if (current == null)
            return false;
        if (!string.Equals(current, command, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                L.T("Запись автозапуска занята другой копией. Отключите её перед переносом программы."));
        return true;
    }

    internal void Set(bool enabled)
    {
        if (Enabled() == enabled)
            return;
        if (enabled && command.Length > 260)
            throw new InvalidOperationException(
                L.T("Для автозапуска переместите программу в папку с более коротким путём."));
        write(enabled ? command : null);
        if (Enabled() != enabled)
            throw new IOException(L.T("Windows не сохранила изменение автозапуска."));
    }
}
