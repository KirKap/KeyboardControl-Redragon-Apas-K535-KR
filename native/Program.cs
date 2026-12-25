using System;
using System.Linq;
using System.Windows;
using System.Threading;
using System.Reflection;
using System.ComponentModel;

[assembly:AssemblyTitle(Program.Title)]
[assembly:AssemblyProduct(Program.Title)]
[assembly:AssemblyVersion(Program.Version + ".0")]
internal static class Program
{
    internal const string Title = "KeyboardControl";
    internal const string WindowCaption = "Настройка клавиатуры";
    internal const string Version = "0.10.1";

    [STAThread]
    public static void Main(string[] args)
    {
        bool first;
        bool login = args.Contains(StartupRegistration.Argument, StringComparer.OrdinalIgnoreCase);
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Apas.KeyboardControl.Show",
                                              out first))
        {
            if (!first)
            {
                if (!login)
                    show.Set();
                return;
            }
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var w = new Editor(Store.Load(), false, args.Contains("--simulate"));
                app.MainWindow = w;
                app.Startup += (s, e) => w.Start(login);
                app.SessionEnding += (s, e) => w.EndSession();
                var watch =
                    ThreadPool.RegisterWaitForSingleObject(show,
                                                           (s, t) =>
                                                           {
                                                               if (!w.Dispatcher.HasShutdownStarted)
                                                                   w.Dispatcher.BeginInvoke(new Action(w.Reveal));
                                                           },
                                                           null, Timeout.Infinite, false);
                try
                {
                    app.Run();
                }
                finally
                {
                    watch.Unregister(null);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.GetBaseException().Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

internal partial class Editor
{
    TrayIcon tray;
    bool exiting, sessionEnding, closed;

    internal void Start(bool login)
    {
        // Give Explorer a callback handle without showing a window during a tray login.
        tray = new TrayIcon(this, TrayCommand, CanAct);
        bool ready = tray.Ensure();
        if (!login || !cfg.StartHidden || !ready || Store.Notice != "")
            Show();
        StartPairing();
    }
    internal void EndSession()
    {
        sessionEnding = true;
        RememberPlacement();
        SaveNow();
    }
    bool CanAct()
    {
        return !closed && !sessionEnding && !busy && IsEnabled && !OwnedWindows.Cast<Window>().Any(w => w.IsVisible);
    }
    internal void Reveal()
    {
        if (closed || sessionEnding)
            return;
        if (!IsVisible)
            Show();
        if (WindowState == WindowState.Minimized)
            WindowState = lastMaximized ? WindowState.Maximized : WindowState.Normal;
        var dialog = OwnedWindows.Cast<Window>().LastOrDefault(w => w.IsVisible);
        (dialog ?? this).Activate();
    }
    void TrayCommand(TrayIcon.Command action)
    {
        if (action == TrayIcon.Command.Exit)
        {
            if (!CanAct())
                return;
            exiting = true;
            try
            {
                Close();
            }
            finally
            {
                exiting = false;
            }
            return;
        }
        if (action == TrayIcon.Command.Preferences && CanAct())
            Navigate(5);
        Reveal();
    }
    void OnEditorClosing(object sender, CancelEventArgs e)
    {
        if (sessionEnding)
            return;
        if (busy)
        {
            e.Cancel = true;
            return;
        }
        if (recording)
            EndRecording();
        RememberPlacement();
        bool saved = SaveNow();
        if (saved && pending && wire is ApasHid)
        {
            e.Cancel = true;
            closeAfterSync = true;
            exitAfterSync = exiting;
            FlushProfile();
            return;
        }
        if (!exiting && cfg.Tray && tray != null)
        {
            e.Cancel = true;
            if (!tray.Ensure())
            {
                Error(T("Значок в трее недоступен. Чтобы выйти, отключите сворачивание в трей в настройках.",
                        "The tray icon is unavailable. Turn off Close to tray in Settings to exit."));
                return;
            }
            Hide();
            return;
        }
        if (!saved && !Confirm(T("Закрыть без сохранения?", "Close without saving?")))
        {
            e.Cancel = true;
            Reveal();
        }
    }
    void OnEditorClosed(object sender, EventArgs e)
    {
        closed = true;
        discovery.Stop();
        syncTimer.Stop();
        saver.Stop();
        if (tray != null)
            tray.Dispose();
        CloseDevice();
    }
}
