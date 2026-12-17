using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using JonhFlow;
using JonhFlow.Core;
using JonhFlow.Ui;
using JonhFlow.Windows;
using Module = JonhFlow.Core.Module;

internal static class Program
{
    private static readonly string work = Path.Combine(Path.GetTempPath(), "JonhFlow-test-" + Guid.NewGuid().ToString("N"));
    private static int passed;
    private static Exception? error;
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateDesktop(string name, nint dev, nint mode, int flags, uint access, nint sa);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetThreadDesktop(nint desk);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desk);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint w, int msg, nint wp, nint lp);
    [DllImport("user32.dll")] private static extern uint GetGuiResources(nint process, uint flag);
    private delegate bool WindowCallback(nint w, nint p);
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, WindowCallback callback, nint param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint w, StringBuilder s, int length);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint w, uint command);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint w, int msg, nint wp, nint lp);
    private static Task AcceptDialog(ToolWindow owner)
    {
        var done=new TaskCompletionSource();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
        timer.Tick+=(_,_)=>{
            var dialog=Application.Current.Windows.OfType<Window>().FirstOrDefault(w=>w.Owner==owner &&
                (w.Title is "Confirm" or "Confirmar"));
            if(dialog==null)return;
            timer.Stop();dialog.DialogResult=true;done.SetResult();
        };
        timer.Start();return done.Task.WaitAsync(TimeSpan.FromSeconds(4));
    }
    private sealed class Probe : IOutput
    {
        public readonly HashSet<Stroke> Held = [];
        public readonly List<string> Events = [];
        public bool FailMove;
        public bool Change(Stroke s, bool down) { lock (Held) { if (down) Held.Add(s); else Held.Remove(s); Events.Add($"{s.Code}/{down}"); return true; } }
        public void Move(int x, int y) { if (FailMove) throw new IOException("test output failure"); lock (Held) Events.Add($"{x},{y}"); }
        public void Scroll(int a, bool h) { lock (Held) Events.Add($"wheel {a}"); }
        public int Down { get { lock (Held) return Held.Count; } }
    }
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    private static void Test(string name, Action action) { action(); Console.WriteLine("PASS " + name); passed++; }
    private static void Until(Func<bool> ready) { if (!SpinWait.SpinUntil(ready, 4000)) throw new TimeoutException(); }
    private static Project Plan(params Step[] steps) => new() { Module = Module.MacroStudio, Steps = [.. steps] };
    private static Step Key(int key, int hold) => new() { Kind = ActionKind.Chord, Keys = [key], Hold = hold, Interval = 0 };
    private static void Reject(Action action) { try { action(); } catch { return; } throw new Exception("Expected rejection"); }
    [STAThread]
    public static int Main(string[] args)
    {
        Directory.CreateDirectory(work);
        try
        {
            if (args is ["--package", var executable]) return PackagedSmoke.Run(executable);
            if (args is ["--native-batch"]) return PackagedSmoke.NativeBatch();
            if (args is ["--native-receiver", var receiverDir]) return InputReceiver.Run(receiverDir);
            if (args is ["--native-driver", var driverDir]) return NativeBatchChecks.Run(driverDir);
            if (args is ["--hold-f6", var name]) return PackagedSmoke.HoldF6(name);
            if (args is ["--recorder-shortcut"])
            {
                using var recorder = new Recorder([new Shortcut(65, 2), new Shortcut(117)]);
                void KeyEvent(int vk, bool pressed) => recorder.RecordKey(new Stroke(vk), pressed, false);
                KeyEvent(65,true); KeyEvent(162,true); KeyEvent(65,false); KeyEvent(162,false);
                KeyEvent(163,true); KeyEvent(65,true); KeyEvent(163,false); KeyEvent(65,true); KeyEvent(65,false);
                KeyEvent(160,true); KeyEvent(65,true); KeyEvent(65,false); KeyEvent(160,false);
                KeyEvent(117,true); KeyEvent(117,false);
                var recorded = recorder.Finish().Where(s=>s.Kind is ActionKind.KeyDown or ActionKind.KeyUp)
                    .Select(s=>s.Keys.Single() * (s.Kind==ActionKind.KeyDown ? 1 : -1));
                Check(recorded.SequenceEqual(new[]{65,162,-65,-162,163,-163,160,65,-65,-160}),"Recorder shortcut modifier regression");
                Console.WriteLine("PASS recorder: plain A, Ctrl+A, repeat after Ctrl release, Shift+A, bare F6 and paired releases");
                return 0;
            }
            Test("Nested loop, group, move, wheel and chords", () =>
            {
                var output = new Probe(); var e = new Engine(output);
                e.Start(Plan(new Step
                {
                    Kind = ActionKind.Loop,
                    Count = 3,
                    Interval = 0,
                    Children = [new(){Kind=ActionKind.Group,Interval=0,Children=[Key(65,0),
                    new(){Kind=ActionKind.Move,X=-1920,Y=320,Interval=0},new(){Kind=ActionKind.Wheel,Delta=-120,Interval=0}]}]
                }));
                Until(() => !e.Active); Check(e.State == RunState.Idle && e.Actions == 9 && output.Events.Count == 12 && output.Down == 0, "Nested execution");
            });
            Test("Pause releases inputs, resume restores, stop interrupts a 60 s hold", () =>
            {
                var o = new Probe(); var e = new Engine(o); e.Start(Plan(Key(65, 60000))); Until(() => o.Down == 1); e.TogglePause();
                Check(e.State == RunState.Paused && o.Down == 0, "Pause"); e.TogglePause(); Check(o.Down == 1, "Resume");
                var timer = Stopwatch.StartNew(); e.StopAsync().Wait(); Console.WriteLine($"METRIC stop_ms={timer.Elapsed.TotalMilliseconds:F2}"); Check(o.Down == 0 && timer.ElapsedMilliseconds < 500, "Stop");
            });
            Test("Duration, initial delay cancellation and concurrent start rejection", () =>
            {
                var o = new Probe(); var e = new Engine(o); var p = Plan(Key(65, 60000)); p.End = EndMode.Duration; p.Duration = 50; e.Start(p);
                Reject(() => e.Start(p)); Until(() => !e.Active); Check(o.Down == 0 && o.Events.Count == 2, "Deadline"); p.StartDelay = 60000; e.Start(p); e.StopAsync().Wait(); Check(o.Events.Count == 2, "Start delay");
            });
            Test("Handled failure releases button and subsequent execution succeeds", () =>
            {
                var o = new Probe { FailMove = true }; var e = new Engine(o); e.Start(Plan(new() { Kind = ActionKind.MouseDown, Interval = 0 }, new() { Kind = ActionKind.Move }));
                Until(() => !e.Active); Check(e.State == RunState.Error && o.Down == 0, "Cleanup"); e.Start(Plan(Key(66, 0))); Until(() => !e.Active); Check(e.State == RunState.Idle, "Recovery");
            });
            Test("Versioned JSON rejects code, bad limits, wrong modules and unknown versions", () =>
            {
                var file = Path.Combine(work, "bad.json");
                foreach (var json in new[]{"{}","{\"Version\":2,\"Module\":\"MacroStudio\",\"Steps\":[]}","{\"Version\":1,\"Module\":\"MacroStudio\",\"Steps\":[{\"Kind\":\"Process\"}]}",
                    "{\"Version\":1,\"Module\":\"MultiClicker\",\"Steps\":[{\"Kind\":\"KeyDown\",\"Keys\":[65]}]}","{\"Version\":1,\"Module\":\"MacroStudio\",\"Steps\":[{\"Interval\":-1}]}"})
                {
                    File.WriteAllText(file, json); Reject(() => Storage.Read<Project>(file));
                }
                var p = Plan(new Step()); var s = p.Steps[0]; for (int i = 0; i < 16; i++) { s.Kind = ActionKind.Group; s.Children.Add(new()); s = s.Children[0]; }
                Reject(() => Format.Validate(p));
            });
            Test("Profile round trip and atomic settings backup recovery", () =>
            {
                var store = new Storage(Path.Combine(work, "recovery")); var prefs = new Preferences { Light = true };
                store.Save(prefs); prefs.Light = false; store.Save(prefs); File.WriteAllText(Path.Combine(store.DirectoryPath, "settings.json"), "{");
                Check(store.Load().Light && store.RecoveryMessage != null, "Backup");
                var p = Plan(Key(65, 41)); var file = Path.Combine(work, "profile.json"); Storage.Write(file, p); Check(Storage.Read<Project>(file).Steps[0].Hold == 41, "Round trip");
            });
            Test("Virtual desktop coordinate mapping, negative origin, edges and DPI-independent pixels", () =>
            {
                Check(WindowsOutput.Normalize(-1920, -1920, 4480) == 7, "Left"); int r = WindowsOutput.Normalize(2559, -1920, 4480);
                Check(r * 4480L / 65536 == 4479, "Right"); foreach (int scale in new[] { 96, 120, 144, 192 })
                {
                    int x = 425 * scale / 96;
                    Check(WindowsOutput.Normalize(x, -1920, 4480) * 4480L / 65536 - 1920 == x, "DPI");
                }
            });
            Test("Lazy projects, atomic settings import and recovery of corrupt active revision", () =>
            {
                var dir = Path.Combine(work, "revision-test"); var store = new Storage(dir); var p = new Preferences();
                p.Projects[Module.MacroStudio] = Plan(Key(65, 100)); store.Save(p);
                p.Projects[Module.MacroStudio].Steps[0].Hold = 200; store.Save(p);
                var reopened = new Storage(dir); var settings = reopened.Load(); Check(settings.Projects.Count == 0, "Eager module load");
                var index = Storage.Read<Preferences>(Path.Combine(dir, "settings.json")); var id = index.LocalFiles![Module.MacroStudio];
                File.WriteAllText(Path.Combine(dir, "Projects", id.ToString("N") + ".json"), "{");
                reopened.Activate(settings, Module.MacroStudio); Check(settings.Projects[Module.MacroStudio].Steps[0].Hold == 100, "Module recovery");
                reopened.Save(settings); var export = reopened.Bundle(settings); Check(export.LocalFiles == null && export.Projects.Count == 1, "Portable bundle");
                reopened.Save(new Preferences(), true); var reset = reopened.Load(); reopened.Activate(reset, Module.MacroStudio); Check(reset.Projects.Count == 0, "Reset");
            });
            Test("Repeated click timing and measured count", () =>
            {
                var e = new Engine(new Probe()); var p = Project.New(Module.AutoClicker); p.End = EndMode.Count; p.Count = 100; p.Steps[0].Interval = 10;
                var sw = Stopwatch.StartNew(); e.Start(p); Until(() => !e.Active); Check(e.Actions == 100 && sw.ElapsedMilliseconds >= 950, "Count and schedule");
                Console.WriteLine($"METRIC 100_click_cycles_ms={sw.Elapsed.TotalMilliseconds:F1} output=probe");
            });
            var desktop = CreateDesktop("JonhFlowTest" + Guid.NewGuid().ToString("N"), 0, 0, 0, 0x01FF, 0);
            if (desktop == 0) throw new Win32Exception();
            var thread = new Thread(() => { try { if (!SetThreadDesktop(desktop)) throw new Win32Exception(); UiTests(args); } catch (Exception ex) { error = ex; } });
            thread.IsBackground = true; thread.SetApartmentState(ApartmentState.STA); thread.Start(); if (!thread.Join(TimeSpan.FromMinutes(8))) throw new TimeoutException("WPF integration tests"); CloseDesktop(desktop);
            if (error != null) throw error;
            Console.WriteLine($"PASS TOTAL {passed}"); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    private static void Pump() { var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => f.Continue = false); Dispatcher.PushFrame(f); }
    private static T Priv<T>(object instance, string name) => (T)instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(instance)!;
    private static void Fire(ToolWindow tool, ControlKey cmd)
    {
        var hk = Priv<Hotkeys>(tool, "hotkeys"); var ids = Priv<Dictionary<int, ControlKey>>(hk, "registered");
        int id = ids.Single(p => p.Value == cmd).Key; SendMessage(new WindowInteropHelper(tool).Handle, 0x312, id, 0);
    }
    private static void UiTests(string[] args)
    {
        var probe = new Probe(); var app = new App { Files = new Storage(Path.Combine(work, "ui")), Output = _ => probe };
        app.InitializeComponent();
        app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            try
            {
                var hub = (Hub)app.MainWindow; var handle = new WindowInteropHelper(hub).Handle;
                void Open(Module m) { app.Open(m); Pump(); Check(!hub.IsVisible && app.Tool!.IsVisible, "Exclusive window"); }
                void Back() { app.Tool!.Close(); Pump(); Check(app.Tool == null && hub.IsVisible, "Return"); }
                void Available() { Check(Native.RegisterHotKey(handle, 9282, 0x4000, 117), "Hub registered F6"); Native.UnregisterHotKey(handle, 9282); }
                void Capture(FrameworkElement el, string filename)
                {
                    if (args.Length < 2 || args[0] != "--renders") return; Directory.CreateDirectory(args[1]);
                    var bitmap = new RenderTargetBitmap((int)Math.Ceiling(el.ActualWidth), (int)Math.Ceiling(el.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(el); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap)); using var stream = File.Create(Path.Combine(args[1], filename + ".png")); png.Save(stream);
                }
                Capture((FrameworkElement)hub.Content, "Hub");
                Test("Hub has no hotkeys, F6 routes exclusively to active clicker then keyboard", () =>
                {
                    Available(); Open(Module.AutoClicker); var clicker = app.Tool!; var vm = (ToolViewModel)clicker.DataContext;
                    app.Open(Module.AutoKeyboard); Check(app.Tool == clicker, "Second tool");
                    vm.Project.End = EndMode.Count; vm.Project.Count = 1; vm.Project.Steps[0].Interval = 1;
                    Fire(clicker, ControlKey.Run); Until(() => !vm.Engine.Active); Check(vm.Engine.Actions == 1, "F6 clicker"); Back(); Available();
                    Open(Module.AutoKeyboard); var keyboard = app.Tool!; var k = (ToolViewModel)keyboard.DataContext; k.Project.Steps = [Key(65, 60000)];
                    Fire(keyboard, ControlKey.Run); Until(() => probe.Down == 1); Fire(keyboard, ControlKey.Emergency); Until(() => !k.Engine.Active);
                    Check(probe.Down == 0 && vm.Engine.Actions == 1, "F6 routing and emergency"); Back(); Available();
                });
                Test("Another process holding F6 blocks module activation and rolls back other shortcuts", () => PackagedSmoke.WithReservedF6(() =>
                {
                    Open(Module.AutoClicker);
                    Check(!Priv<bool>(app.Tool!, "bound"), "Conflict must disable start");
                    Check(Native.RegisterHotKey(handle, 9283, 0x4000, 118), "Partial rollback"); Native.UnregisterHotKey(handle, 9283); Back();
                }));
                Test("Picker minimizes, cancels on Escape and restores the maximized pinned tool", () =>
                {
                    Open(Module.AutoClicker); JonhFlow.Tests.EditorChecks.CancelPoint(app.Tool!);Back();Available();
                });
                Test("Every WPF module renders, minimizes and restores", () =>
                {
                    foreach (var m in Enum.GetValues<Module>())
                    {
                        Open(m); var t = app.Tool!; Capture((FrameworkElement)t.Content, m.ToString());
                        t.WindowState = WindowState.Minimized; Pump(); t.WindowState = WindowState.Normal; Pump(); Check(t.IsVisible, "Restore"); Back();
                    }
                });
                Test("A macro plays F6 without self-triggering, physical controls still stop it", () =>
                {
                    Open(Module.MacroStudio); var tool = app.Tool!; var model = (ToolViewModel)tool.DataContext;
                    model.Project.Steps = [Key(117, 60000)]; Fire(tool, ControlKey.Run); Until(() => probe.Down == 1);
                    var manager = Priv<Hotkeys>(tool, "hotkeys"); var filter = Priv<Native.Hook>(manager, "callback");
                    var ptr = Marshal.AllocHGlobal(Marshal.SizeOf<Native.KeyData>());
                    try
                    {
                        nint Feed(uint key, uint flags, nuint extra, bool down)
                        {
                            Marshal.StructureToPtr(new Native.KeyData { Key = key, Flags = flags, Extra = extra }, ptr, false);
                            return filter(0, down ? 0x100 : 0x101, ptr);
                        }
                        Check(!Priv<Dictionary<int, ControlKey>>(manager, "registered").ContainsValue(ControlKey.Run), "Target needs the F6 key");
                        Feed(117, 16, Native.Marker, true); Feed(117, 16, Native.Marker, false); Pump();
                        Check(model.Engine.State == RunState.Running && probe.Held.Contains(new(117)), "Synthetic F6 triggered stop");
                        Check(Feed(118, 0, 0, true) == 1 && Feed(118, 0, 0, true) == 1, "Physical F7"); Pump();
                        Check(model.Engine.State == RunState.Paused, "No-repeat"); Feed(118, 0, 0, false);
                        Feed(162, 0, 0, true); Feed(160, 0, 0, true); Check(Feed(123, 0, 0, true) == 1, "Emergency chord");
                        Pump(); Until(() => !model.Engine.Active); Check(probe.Down == 0, "Held F6 was not released");
                    }
                    finally { Marshal.FreeHGlobal(ptr); }
                    Back(); Available();
                });
                Test("Studio group editing, timeline ordering, selected playback and deletion", () =>
                {
                    Open(Module.MacroStudio); JonhFlow.Tests.EditorChecks.Studio(app.Tool!); Back();
                });
                Test("Keyboard capture dialog and per-point mouse parameters", () =>
                {
                    Open(Module.AutoKeyboard); JonhFlow.Tests.EditorChecks.Keyboard(app.Tool!); Back();
                    Open(Module.MultiClicker); JonhFlow.Tests.EditorChecks.Multi(app.Tool!); Back();
                });
                Test("Return while running confirms, releases keys and allows a new tool", () =>
                {
                    Open(Module.AutoKeyboard); var t = app.Tool!; var v = (ToolViewModel)t.DataContext; v.Project.Steps = [Key(68, 60000)];
                    Fire(t, ControlKey.Run); Until(() => probe.Down == 1); var accept = AcceptDialog(t); t.Close(); accept.Wait();
                    var timeout = Stopwatch.StartNew(); while (app.Tool != null && timeout.ElapsedMilliseconds < 3000) { Pump(); Thread.Sleep(5); }
                    Check(app.Tool == null && hub.IsVisible && probe.Down == 0 && !v.Engine.Active, "Interrupted navigation"); Open(Module.MacroStudio); Back();
                });
                Test("Settings language, theme, restore from tray and recorder indicator", () =>
                {
                    app.Prefs.Tray = true; app.Prefs.Light = true; app.Prefs.Language = "en"; Kit.Theme(app.Prefs);
                    Open(Module.MacroRecorder); var t = app.Tool!; Check(t.Title.StartsWith("Macro Recorder"), "Recorder");
                    t.WindowState = WindowState.Minimized; Pump(); Check(!t.IsVisible, "Tray hide"); t.Show(); t.WindowState = WindowState.Normal; Pump();
                    var accept = AcceptDialog(t); Fire(t, ControlKey.Record); accept.Wait(); Check(((ToolViewModel)t.DataContext).Engine.IsRecording && t.Topmost, "Recording indicator");
                    t.WindowState = WindowState.Minimized; Pump(); Check(t.IsVisible && t.WindowState != WindowState.Minimized, "Indicator hidden");
                    Fire(t, ControlKey.Pause); Fire(t, ControlKey.Pause); Fire(t, ControlKey.Record); Check(!((ToolViewModel)t.DataContext).Engine.Active, "F8 finish");
                    Back(); app.Prefs.Tray = false; app.Prefs.Light = false; app.Prefs.Language = "pt-BR"; Kit.Theme(app.Prefs);
                });
                Test("Recorder hooks install only on demand, pause, reacquire and dispose", () =>
                {
                    using var recorder = new Recorder(new Preferences().Bindings(Module.MacroRecorder).Values);
                    Check(Priv<nint>(recorder, "keyboard") == 0, "Inactive hook"); recorder.Resume(); Check(Priv<nint>(recorder, "keyboard") != 0, "Keyboard hook");
                    recorder.Pause(); Check(Priv<nint>(recorder, "mouse") == 0, "Pause"); recorder.Resume(); var events = recorder.Finish(); Check(events.Count == 0 && Priv<nint>(recorder, "keyboard") == 0, "Finish");
                });
                Test("Open and close 60 windows, release references and global registrations", () =>
                {
                    var proc = Process.GetCurrentProcess(); var before = GetGuiResources(proc.Handle, 1);
                    var refs = new List<WeakReference>(); for (int i = 0; i < 60; i++) { Open((Module)(i % 6)); refs.Add(new(app.Tool!)); Back(); }
                    Pump(); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Pump(); Available();
                    var after = GetGuiResources(proc.Handle, 1); Console.WriteLine($"METRIC user_handles_before={before} after={after} live_tools={refs.Count(r => r.IsAlive)}");
                    Check(refs.Count(r => r.IsAlive) <= 1 && after <= before + 6, "Window retention");
                });
                if (args is ["--soak", var seconds]) Test("Timed recorder session on a private Windows desktop", () =>
                {
                    int duration = Math.Clamp(int.Parse(seconds), 1, 300);
                    using var recorder = new Recorder(new Preferences().Bindings(Module.MacroRecorder).Values); recorder.Resume();
                    var mouse = Priv<Native.Hook>(recorder, "mouseProc"); var ptr = Marshal.AllocHGlobal(Marshal.SizeOf<Native.MouseData>());
                    var sw = Stopwatch.StartNew(); int sent = 0;
                    try
                    {
                        while (sw.Elapsed.TotalSeconds < duration)
                        {
                            var d = new Native.MouseData { Point = new() { X = -30000 + sent % 100, Y = -30000 } };
                            Marshal.StructureToPtr(d, ptr, false); mouse(0, 0x200, ptr); sent++; Pump(); Thread.Sleep(8);
                        }
                    }
                    finally { Marshal.FreeHGlobal(ptr); }
                    var actions = recorder.Finish(); int moves = actions.Count(x => x.Kind == ActionKind.Move);
                    Check(moves == sent && Math.Abs(actions.Sum(s => (long)s.Interval) - sw.ElapsedMilliseconds) < 250, "Recording duration or event loss");
                    var p = Plan(); p.Module = Module.MacroRecorder; p.Steps = actions; var file = Path.Combine(work, "soak.json"); Storage.Write(file, p);
                    Check(Storage.Read<Project>(file).Steps.Count == actions.Count, "Recorded round trip");
                    Console.WriteLine($"METRIC recorder_seconds={sw.Elapsed.TotalSeconds:F1} input_moves={sent} saved_moves={moves} bytes={new FileInfo(file).Length}");
                });
            }
            catch (Exception ex) { error = ex; }
            finally { app.Shutdown(); }
        });
        app.Run();
    }
}


