using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
internal partial class Editor
{

    IWire wire;
    Snapshot current;
    Part allowed;
    bool legacy;
    string notice = "", scan = "";
    DispatcherTimer watcher;
    readonly DispatcherTimer discovery = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer syncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
    bool automatic, paused, pending, closeAfterSync, exitAfterSync;
    string lastProfile;
    internal sealed class Pairing
    {
        public int Format;
        public string Identity;
        public bool FunctionKeys;
        public bool Matches(string id)
        {
            return Format == 1 && Identity == id && Protocol.IsApas0103(id);
        }
    }
    static string PairFile { get { return Path.Combine(Store.Root, "Apas.json"); } }
    void StartPairing()
    {
        if (test)
            return;
        syncTimer.Tick += (s, e) => FlushProfile();
        discovery.Tick += (s, e) => FindPaired();
        discovery.Start();
        FindPaired();
    }
    void FindPaired()
    {
        if (wire != null || closed || paused || busy || recording || !CanAct() || Store.Notice != "" ||
            !File.Exists(PairFile))
            return;
        try
        {
            var pair = Store.Read<Pairing>(PairFile);
            var list = ApasHid.Scan();
            if (list.Count == 1 && list[0].ContainerId != Guid.Empty &&
                pair.Matches(list[0].Id + ":" + list[0].ContainerId.ToString("N")))
                OpenDevice(list[0]);
        }
        catch (Exception e)
        {
            paused = true;
            CloseDevice();
            notice = e.GetBaseException().Message;
            Draw();
        }
    }
    void QueueProfile()
    {
        if (!automatic || busy || current == null || closed || sessionEnding)
            return;
        syncTimer.Stop();
        pending = lastProfile != Store.Json(P);
        if (pending)
            syncTimer.Start();
        else
            ResumeActions();
    }
    void SyncFinished()
    {
        if (!closeAfterSync)
            return;
        closeAfterSync = false;
        Dispatcher.BeginInvoke(new Action(() => {
            exiting = exitAfterSync;
            try { Close(); } finally { exiting = false; }
        }));
    }
    void FlushProfile()
    {
        if (!pending || !automatic || busy || recording || !CanAct() ||
            (!closeAfterSync && Mouse.LeftButton == MouseButtonState.Pressed))
            return;
        syncTimer.Stop();
        pending = false;
        try
        {
            if (!SaveNow())
            {
                closeAfterSync = false;
                return;
            }
            var next = Codec.Plan(current, P, Part.All, legacy, VerifiedMarkers, true);
            if (current.Same(next))
            {
                lastProfile = Store.Json(P);
                ResumeActions();
                Draw();
                SyncFinished();
                return;
            }
            Send(next);
        }
        catch (Exception e)
        {
            closeAfterSync = false;
            notice = e.GetBaseException().Message;
            if (saved != null)
                saved.Text = T("Только на диске", "Local only");
            Error(notice);
        }
    }
    string ConnectionName()
    {
        return wire == null ? T("Не подключена", "Disconnected")
               : wire.Sim   ? T("Имитатор", "Simulator")
                            : "Apas   USB";
    }
    void CloseDevice()
    {
        syncTimer.Stop();
        automatic = pending = closeAfterSync = false;
        lastProfile = null;
        Disarm();
        if (watcher != null)
            watcher.Stop();
        markers.Clear();
        if (wire != null)
            wire.Dispose();
        wire = null;
        current = null;
        allowed = 0;
        legacy = false;
    }
    void Simulate(bool on)
    {
        CloseDevice();
        if (on)
        {
            wire = new SimWire();
            allowed = Part.All;
            current = new Protocol(wire).ReadAll();
        }
        notice = "";
        scan = "";
    }
    static string Parts(Part p)
    {
        var fields = new List<string>();
        if (p.HasFlag(Part.Light))
            fields.Add(T("эффект", "effect"));
        if (p.HasFlag(Part.Colors))
            fields.Add("RGB");
        if (p.HasFlag(Part.Keys))
            fields.Add(T("клавиши", "keys"));
        if (p.HasFlag(Part.Macros))
            fields.Add(T("макросы", "macros"));
        if (p.HasFlag(Part.Active))
            fields.Add(T("слот", "slot"));
        return p == 0 ? T("нет", "none") : string.Join(", ", fields);
    }
    void Scan()
    {
        var list = ApasHid.Scan();
        scan = list.Count == 0 ? T("Нет совместимых интерфейсов USB.", "No matching USB interfaces.")
                               : string.Join("\n", list.Select(v => v.Id + "     FF1C:0092     HID 64 B"));
        Draw();
    }
    bool ConfirmKey(ApasHid.Candidate device, bool all)
    {
        Window prompt = null;
        var seen = new HashSet<int>();
        var msg = Head(all ? "F1 — F12" : "F12");
        string header =
            all ? T("Проверка F13–F24", "Check F13–F24") : T("Подтвердите модель K535-KR", "Confirm model K535-KR");
        var info = all ? T("Нажмите по очереди F1–F12 на Apas без Fn. После проверки или отмены назначения вернутся. Не отключайте клавиатуру.",
                           "Press F1–F12 on Apas without Fn. Bindings return on completion or cancellation. Keep the keyboard connected.")
                       : T("Убедитесь, что это именно Redragon Apas K535-KR. Если подключена другая модель, " +
                            "отмените проверку. Нажмите F12 на Apas. Для ревизии 0103 программа запомнит устройство " +
                            "и автоматически применит текущий профиль, включая назначения и макросы.",
                           "Verify the label says Redragon Apas K535-KR. Cancel if another model is connected. " +
                               "Press F12 to pair. On 0103 the current profile, bindings and macros will be applied automatically.");
        prompt = Dialog(header,
                        Stack(Head(header), Gap(Note(info), 0, 14), Gap(msg, 0, 14),
                              Gap(Btn(L.T("Отмена"), () => prompt.Close(), "edge"), 0, 14)),
                        465);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
        timer.Tick += (s,e) => prompt.Close();
        if (all) timer.Start();
        try
        {
            if (host == null)
                InitInput();
            host.Listen(
                device.ContainerId,
                vk =>
                {
                    if (!prompt.IsActive)
                        return;
                    if (!all && vk == 123)
                    {
                        prompt.DialogResult = true;
                        return;
                    }
                    if (all && vk >= 124)
                    {
                        seen.Add(vk);
                        msg.Text = String.Join(
                            " ",
                            Enumerable.Range(124, 12).Where(k => !seen.Contains(k)).Select(k => "F" + (k - 123)));
                        if (seen.Count == 12)
                            prompt.DialogResult = true;
                    }
                });
            bool ok = prompt.ShowDialog() == true;
            if (ok && all)
                markers = seen;
            return ok;
        }
        finally
        {
            timer.Stop();
            host.Dispose();
        }
    }
    void CheckFunctionKeys()
    {
        Store.Require(!pending && !busy && wire is ApasHid && allowed.HasFlag(Part.Keys));
        if (Confirm(T("Временно заменить F1–F12 на F13–F24? После проверки назначения вернутся.", "Temporarily map F1–F12 to F13–F24, then restore?")))
            ProbeKeys((ApasHid)wire);
        Draw();
    }
    internal static Snapshot MarkerTest(Snapshot before, bool old)
    {
        var temp = before.Clone();
        for (int i = 0; i < 12; i++)
            Codec.Key(104 + i).CopyTo(temp.Maps[temp.Active], 3 * Codec.KeyIndex(before, Keys.By[58 + i], old));
        return temp;
    }
    void ProbeKeys(ApasHid usb)
    {
        var proto = new Protocol(usb);
        var before = current;
        var temp = MarkerTest(before, legacy);
        Disarm();
        busy = true;
        try
        {
            proto.Apply(before, temp, Part.Keys, b => Backup(b));
            bool ok;
            try { ok = ConfirmKey(usb.Device, true); }
            finally { proto.Apply(temp, before, Part.Keys, b => {}); }
            if (ok && automatic)
                Store.Put(PairFile, new Pairing { Format = 1, Identity = before.Identity, FunctionKeys = true });
            notice = ok ? T("F13–F24 проверены. Назначения восстановлены.", "F13–F24 verified. Bindings restored.")
                        : T("Проверка отменена. Назначения восстановлены.", "Cancelled. Bindings restored.");
        }
        catch
        {
            paused = true;
            CloseDevice();
            throw;
        }
        finally { busy = false; }
    }
    void Connect()
    {
        var list = ApasHid.Scan();
        Store.Require(list.Count == 1 && list[0].ContainerId != Guid.Empty,
                      T("Подключите только одну Apas и отключите другие клавиатуры с тем же идентификатором.",
                        "Connect one Apas and unplug other keyboards sharing its USB ID."));
        if (!ConfirmKey(list[0], false))
            return;
        paused = false;
        OpenDevice(list[0]);
    }
    void OpenDevice(ApasHid.Candidate device)
    {
        wire = new ApasHid(device);
        watcher = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        watcher.Tick += (s, e) =>
        {
            if (!busy && wire is ApasHid)
            {
                try
                {
                    var ids = ApasHid.Scan();
                    if (ids.Count == 1 && ids[0].ContainerId == device.ContainerId && ids[0].Path == device.Path &&
                        ids[0].Id == device.Id)
                        return;
                }
                catch
                {
                }
                CloseDevice();
                notice = T("Подключение изменилось.", "Connection changed.");
                Draw();
            }
        };
        watcher.Start();
        Read(false);
    }
    internal string BackupDir
    {
        get {
            return Path.Combine(Store.Root, "Backups", wire.Sim ? "Simulation" : "Apas");
        }
    }
    internal string Backup(Snapshot data)
    {
        string path = Path.Combine(BackupDir, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" +
                                                  data.Fingerprint() + ".json");
        Store.Put(path, data);
        Store.Require(data.Same(Store.Read<Snapshot>(path)));
        return path;
    }
    async void IO(Func<Snapshot> job, Action<Snapshot> done, bool writing = false)
    {
        if (busy)
            return;
#if CHECKS
        if (test && wire is SimWire)
        {
            done(job());
            Draw();
            return;
        }
#endif
        Disarm();
        busy = true;
        root.IsEnabled = false;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            var b = await Task.Run(job);
            done(b);
        }
        catch (Exception ex)
        {
            bool sim = wire != null && wire.Sim;
            paused = true;
            CloseDevice();
            notice = ex.GetBaseException().Message;
            if (!sim && writing)
                notice += "\n" + T("Операция прервана. Проверьте состояние перед повторной записью.",
                                   "Operation interrupted. Inspect device state before writing again.");
            Error(notice);
        }
        finally
        {
            Mouse.OverrideCursor = null;
            root.IsEnabled = true;
            busy = false;
            Draw();
            if (automatic)
            {
                QueueProfile();
                if (armed && tab == 4)
                    Draw();
                saved.Text = pending ? T("Синхронизация…", "Syncing…") : T("Сверено с Apas", "Synced with Apas");
                SyncFinished();
            }
        }
    }
    void Read(bool intoProfile)
    {
        var channel = wire;
        var proto = new Protocol(channel);
        int slot = P.Slot;
        IO(() => proto.ReadAll(),
           b =>
           {
               current = b;
               Backup(b);
               legacy = Codec.Legacy(b);
               if (!wire.Sim)
                   Store.Require(
                        Codec.CompatibleLayout(b, legacy),
                        T("Не совпала схема клавиш Apas. Копия сохранена.",
                          "Unexpected Apas key layout. Backup saved."));
               notice = T("Данные считаны. Резервная копия сохранена.", "Read complete. Backup saved.");
                if (wire is ApasHid && Protocol.IsApas0103(b.Identity) && !automatic)
                {
                    var pair = new Pairing { Format = 1, Identity = b.Identity };
                    if (File.Exists(PairFile))
                    {
                        var old = Store.Read<Pairing>(PairFile);
                        pair.FunctionKeys = old.Matches(b.Identity) && old.FunctionKeys;
                    }
                    Store.Put(PairFile, pair);
                    if (pair.FunctionKeys)
                        markers = new HashSet<int>(Enumerable.Range(124,12));
                    automatic = true;
                    allowed = ((ApasHid)wire).Allowed = Part.All;
                }
               if (intoProfile)
               {
                   int unknown;
                   var p = Codec.Extract(b, slot, legacy, out unknown);
                   Insert(p);
                    if (automatic)
                        lastProfile = Store.Json(P);
                   if (unknown > 0)
                       notice += T(" Не расшифровано полей — ", " Unknown fields — ") + unknown;
               }
           });
    }
    // Unlock only sections for which another source produced the predicted bytes.
    // A read from a similar device, an imported file or a simulator cannot grant this.
    void CompareReference()
    {
        Store.Require(wire is ApasHid && current != null);
        if (!Confirm(T("Сравнить с предыдущим чтением? В профиле задайте ожидаемое изменение, сделайте его на Apas " +
                           "штатными средствами и закройте ПО Redragon. Проверка ничего не записывает.",
                       "Compare with the last read? Set the expected edit in this profile, make it on Apas using " +
                           "vendor controls, then close Redragon software. This check is read-only.")))
            return;
        var before = current;
        var p = Store.Copy(P);
        var proto = new Protocol(wire);
        IO(() => proto.ReadAll(),
           after =>
           {
               var part = before.Changed(after);
               Backup(after);
               current = after;
               Store.Require(Codec.FactoryLayout(after, legacy) && Codec.Legacy(after) == legacy);
               if (part == 0)
               {
                   notice = T("На устройстве нет изменений.", "No device changes.");
                   return;
               }
               var predicted =
                   Codec.Plan(before, p, part | ((part & Part.Macros) != 0 ? Part.Keys : Part.None), legacy, false);
               if (!predicted.Same(after))
               {
                   allowed &= ~part;
                   ((ApasHid)wire).Allowed = allowed;
                   notice = T("Расхождение данных. Запись раздела остаётся закрытой.",
                              "Data mismatch. Writing this section stays locked.");
                   return;
               }
               allowed |= part;
               ((ApasHid)wire).Allowed = allowed;
               notice = T("Подтверждено чтением — ", "Verified by readback — ") + Parts(part);
           });
    }
    void Send(Snapshot next)
    {
        var before = current;
        Part changes = before.Changed(next);
        if (changes == 0)
        {
            Error(T("Нет изменений для записи.", "No changes to write."));
            return;
        }
        Store.Require((changes & ~allowed) == 0,
                      T("Сначала сверьте эти разделы на Apas — ", "Verify these sections on Apas first — ") +
                          Parts(changes & ~allowed));
        if (!wire.Sim)
            Store.Require(Codec.CompatibleLayout(next, legacy),
                          T("Оставьте один слот с исходными назначениями для проверки при подключении.",
                            "Keep one slot with factory bindings for the connection check."));
        var protocol = new Protocol(wire);
        var permit = allowed;
        var sim = wire.Sim;
        IO(
            () =>
            {
                protocol.Apply(before, next, permit, b => Backup(b));
                return next;
            },
            b =>
            {
                current = b;
                notice = sim ? T("Имитатор подтвердил запись. Создана резервная копия.",
                                 "Simulator verified the write. Backup saved.")
                             : T("Запись проверена чтением.", "Write verified by readback.");
                if (automatic)
                    lastProfile = Store.Json(P);
                else
                {
                    tab = 4;
                    sel = -1;
                }
            }, writing: true);
    }
    internal static void ValidateBackup(Snapshot data, string file, Snapshot destination)
    {
        data.Check();
        Store.Require(data.Identity == destination.Identity &&
                          Path.GetFileName(file).EndsWith("-" + data.Fingerprint() + ".json",
                                                          StringComparison.OrdinalIgnoreCase),
                      L.Pick("Копия изменена или относится к другому устройству.",
                             "Backup has changed or belongs to a different device."));
    }
    void Restore()
    {
        var dlg = new OpenFileDialog { InitialDirectory = BackupDir, Filter = "KeyboardControl (*.json)|*.json" };
#if CHECKS
        if (test)
            dlg.FileName = movieBackup;
        else
#endif
            if (dlg.ShowDialog(this) != true)
            return;
        Store.Require(
            string.Equals(Path.GetDirectoryName(dlg.FileName), BackupDir, StringComparison.OrdinalIgnoreCase));
        var b = Store.Read<Snapshot>(dlg.FileName);
        ValidateBackup(b, dlg.FileName, current);
        if (!wire.Sim)
        Store.Require(Codec.CompatibleLayout(b, legacy) && Codec.Legacy(b) == legacy);
        if (Confirm(T("Восстановить копию? Будут изменены разделы — ", "Restore backup? Sections affected — ") +
                    Parts(current.Changed(b))))
            Send(b);
    }
    void WriteDialog()
    {
        if (wire == null || current == null)
        {
            Navigate(4);
            notice = T("Сначала подключите Apas или включите имитатор.",
                       "Connect your Apas or enable the simulator first.");
            Draw();
            return;
        }
        var parts = new[] { Part.Light, Part.Colors, Part.Keys | Part.Macros, Part.Active };
        var list = Stack();
        var summary = Note("");
        Window d = null;
        var checks = new List<CheckBox>();
        Snapshot target = null;
        Button ok = Btn(T("Подтвердить запись", "Confirm write"), () => d.DialogResult = true, "main");
        Action sync = () =>
        {
            try
            {
                Part mask = 0;
                for (int i = 0; i < checks.Count; i++)
                    if (checks[i].IsChecked == true)
                        mask |= parts[i];
                target = Codec.Plan(current, P, mask, legacy, VerifiedMarkers);
                Part changed = current.Changed(target);
                var diffs =
                    Keys.All
                        .Where(k =>
                        {
                            int offset = 3 * Codec.KeyIndex(current, k, legacy);
                            return !current.Maps[P.Slot].Skip(offset).Take(3)
                                        .SequenceEqual(target.Maps[P.Slot].Skip(offset).Take(3));
                        })
                        .Select(k => k.Name)
                        .ToArray();
                string report = T("Изменения — ", "Changes — ") + Parts(changed);
                if (changed.HasFlag(Part.Light))
                    report += "\n" + EffectName(P.Light.Mode) +
                              (P.Light.Mode == 20 || P.Light.Multi || Effects.RainbowOnly(P.Light.Mode) ? "" : "   " + P.Light.Color) +
                              T("   Яркость ", "   Brightness ") + P.Light.Brightness;
                if (changed.HasFlag(Part.Colors))
                    report += "\nRGB   " + Enumerable.Range(0, current.Count)
                                               .Count(k => Codec.Html(current.Leds[P.Slot], 3 * k) !=
                                                           Codec.Html(target.Leds[P.Slot], 3 * k));
                if (diffs.Length > 0)
                    report += "\n" + string.Join(", ", diffs.Take(20)) + (diffs.Length > 20 ? "…" : "");
                if (changed.HasFlag(Part.Macros))
                    report += "\n" + T("Память макросов ", "Macro memory ") + target.Macros.Length + " / " +
                              current.Limit + " B";
                if ((changed & ~allowed) != 0)
                    report += "\n" + T("Требуется сверка — ", "Verification required — ") + Parts(changed & ~allowed);
                summary.Text = report;
                ok.IsEnabled = changed != 0 && (changed & ~allowed) == 0;
            }
            catch (Exception e)
            {
                summary.Text = e.Message;
                ok.IsEnabled = false;
            }
        };
        var labels = T("Встроенный эффект и параметры|Цвета отдельных клавиш|Назначения и связанные " +
                           "макросы|Сделать слот активным",
                       "Effect and parameters|Per-key colours|Bindings and linked macros|Activate slot")
                         .Split('|');
        for (int i = 0; i < 4; i++)
        {
            var x = new CheckBox { Content = Text(labels[i]),
                                   IsChecked = i == 0 || i == 1 && P.Light.Mode == 20,
                                   Template = CheckLook,
                                   Foreground = onAccent,
                                   Background = layer,
                                   BorderBrush = muted };
            x.Click += (s, e) => sync();
            checks.Add(x);
            list.Children.Add(x);
        }
        sync();
        var title = (wire.Sim ? T("Имитатор", "Simulator") : "Apas") + "   /   P" + (P.Slot + 1);
        d = Dialog(title,
                   Stack(Head(title), Gap(Text(P.Name, 15, signal), 0, 6), Gap(list, 0, 12), Rule(), summary,
                         Gap(Note(T("Перед записью создаётся резервная копия. Не отключайте устройство.",
                                    "A backup is saved first. Keep the device connected.")),
                             0, 13),
                         Gap(Pair(Btn(L.T("Отмена"), () => d.Close(), "flat"), ok), 0, 19)),
                   500);
        var original = current;
        if (ShowPanel(d) && current == original && target != null)
            Send(target);
    }

    FrameworkElement Device()
    {
        var g = Cols(-1, 15, -1);
        var a = Stack(Pair(Head("Redragon Apas"), Text(ConnectionName(), 14, signal, true)),
                      Gap(Text("K535-KR    /    USB HID    /    104", 15, muted), 0, 10), Rule());
        if (wire == null)
        {
            a.Children.Add(
                Note(T("Знакомая Apas подключается автоматически. При первом подключении или смене USB-порта " +
                           "закройте ПО Redragon и подтвердите устройство клавишей F12.",
                       "Paired devices reconnect automatically. For a first connection or new USB port, close Redragon software and press F12 when prompted.")));
            a.Children.Add(Gap(Row(Btn(T("Найти USB", "Scan USB"), Scan, "edge"),
                                   Gap(Btn(T("Подключить Apas", "Connect Apas"), Connect, "sel"), 10)),
                               0, 16));
            if (scan != "")
                a.Children.Add(Gap(Note(scan), 0, 10));
        }
        else
        {
            a.Children.Add(Note(wire.Sim ? T("Виртуальная клавиатура. Настройки исчезнут при отключении имитатора.",
                                             "Virtual keyboard. Its state is reset when disconnected.")
                                         : wire.Identity.Substring(0, 14) + "     FF1C:0092"));
            a.Children.Add(Gap(Text(T("Доступно для записи — ", "Writable — ") + Parts(allowed), 14, signal), 0, 10));
            if (current != null)
                a.Children.Add(
                    Gap(Text(T("Активен P", "Active P") + (current.Active + 1) + "     /     " +
                             T("Макросы  ", "Macros  ") + current.Macros.Length + " / " + current.Limit + " B"),
                        0, 10));
            a.Children.Add(
                Gap(Row(Btn(T("Обновить", "Refresh"), () => Read(false)), Gap(Btn(T("Отключить", "Disconnect"),
                                                                                  () =>
                                                                                  {
                                                                                      paused = true;
                                                                                      Simulate(false);
                                                                                      Draw();
                                                                                  },
                                                                                  "edge"),
                                                                              10)),
                    0, 14));
        }
        a.Children.Add(Rule());
        a.Children.Add(Toggle(T("Имитатор", "Simulator"), wire is SimWire,
                              b =>
                              {
                                  Simulate(b);
                                  Draw();
                              },
                              T("Запись и проверка без USB", "Test reading and writing without USB")));
        if (notice != "")
            a.Children.Add(Gap(Note(notice), 0, 14));
        var b2 = Stack(
            Head(T("Память и копии", "Memory and backups")), Rule(),
            Seg(new[] { "P1", "P2", "P3" }, P.Slot,
                i =>
                {
                    P.Slot = i;
                    Disarm();
                    Changed();
                }),
            Gap(Note(T("Чтение добавляет локальный профиль и сохраняет отдельную копию памяти всех трёх слотов.",
                       "Reading creates a local profile and saves a separate backup of all three slots.")),
                0, 12));
        var buttons = Stack(Btn(T("Считать в новый профиль", "Read into new profile"), () => Read(true), "sel"),
                            Gap(Btn(T("Восстановить резервную копию", "Restore backup"), Restore, "edge"), 0, 9));
        buttons.IsEnabled = current != null;
        b2.Children.Add(Gap(buttons, 0, 14));
        if (wire is ApasHid)
        {
            if (!automatic)
                b2.Children.Add(
                    Gap(Btn(T("Сверить с устройством", "Verify against device"), CompareReference, "edge"), 0, 9));
            if (!VerifiedMarkers && allowed.HasFlag(Part.Keys))
                b2.Children.Add(Gap(Btn(T("Проверить F13–F24", "Verify F13–F24"), CheckFunctionKeys, "edge"), 0, 9));

            if (VerifiedMarkers && P.Map.Values.Any(x => x.Windows))
                b2.Children.Add(Gap(
                    Btn(armed ? T("Остановить действия", "Disarm actions") : T("Включить действия", "Arm actions"),
                        () =>
                        {
                            cfg.Background = !armed;
                            Disarm();
                            Changed();
                        }),
                    0, 9));
        }
        b2.Children.Add(Rule());
        b2.Children.Add(Note(automatic
            ? T("При запуске и переключении профиля применяется весь профиль. Изменения записываются автоматически после короткой паузы.",
                "The full profile is applied on startup and selection. Edits sync automatically after a short pause.")
            : T("Перед записью программа сохраняет резервную копию.", "A backup is saved before writing.")));
        Add(g, Card(Scroll(a)));
        Add(g, Card(Scroll(b2)), 0, 2);
        return g;
    }
}
