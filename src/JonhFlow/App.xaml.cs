using System.Windows;
using System.Windows.Threading;
using JonhFlow.Core;
using JonhFlow.Ui;
using Forms = System.Windows.Forms;
namespace JonhFlow;

public partial class App : Application
{
    internal Preferences Prefs = new();
    internal Storage Files = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jonh Labs", "JonhFlow"));
    internal ToolWindow? Tool { get; private set; }
    internal Func<IReadOnlyCollection<Shortcut>, IOutput> Output { get; init; } = _ => new Windows.WindowsOutput();
    private Hub hub = null!;
    private Forms.NotifyIcon? tray;
    private Mutex? instance;
    private DispatcherTimer? autosave;
    public App() { DispatcherUnhandledException += Error; }
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(true, @"Local\JonhLabs.JonhFlow.Desktop", out bool first);
        if (!first) { Shutdown(); return; }
        if (e.Args.Contains("--portable", StringComparer.OrdinalIgnoreCase) ||
            string.Equals(Path.GetFileName(Environment.ProcessPath), "Jona Automation.exe", StringComparison.OrdinalIgnoreCase))
            Files = new Storage(Path.Combine(AppContext.BaseDirectory, "JonhFlow-data"));
        Prefs = Files.Load(); Kit.Theme(Prefs);
        if (Prefs.Projects.Count > 0) { Files.Save(Prefs); Prefs.Projects.Clear(); }
        autosave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        autosave.Tick += (_, _) => { if (Tool?.Busy == true) return; autosave.Stop(); Save(); };
        hub = new Hub(this); MainWindow = hub; hub.Show();
        if (Files.RecoveryMessage is string msg) MessageBox.Show(hub, msg, "Jona Automation");
        SessionEnding += (_, _) => Tool?.ShutdownSession();
    }
    internal void Dirty() { autosave?.Stop(); autosave?.Start(); }
    internal void Save() { if (Tool is { } t) t.StoreProject(); Files.Save(Prefs); }
    internal void ReplacePreferences(Preferences incoming)
    {
        Files.Save(incoming, replaceAll: true); incoming.Projects.Clear(); incoming.LocalFiles = null; Prefs = incoming;
    }
    internal void Open(Module module)
    {
        if (Tool != null) return;
        string? previous = Files.RecoveryMessage;
        if (module != Module.Settings) Files.Activate(Prefs, module);
        if (Files.RecoveryMessage is { } warning && warning != previous) MessageBox.Show(hub, warning, "Jona Automation");
        var tool = new ToolWindow(this, module); Tool = tool;
        hub.Hide();
        try { tool.Show(); } catch { tool.Close(); Tool = null; hub.Show(); throw; }
    }
    internal Project? PendingStudio;
    internal void Return()
    {
        Tool = null; Prefs.Projects.Clear(); tray?.Dispose(); tray = null;
        Kit.Theme(Prefs); hub.Rebuild(); hub.Topmost = Prefs.Topmost; hub.Show(); hub.Activate();
        if(PendingStudio is {} project){
            PendingStudio=null;
            Prefs.Projects[Module.MacroStudio]=project;
            Save();
            Dispatcher.BeginInvoke(()=>Open(Module.MacroStudio));
        }
    }
    internal void Minimized(Window w)
    {
        if (!Prefs.Tray || w.WindowState != WindowState.Minimized) return;
        tray?.Dispose();
        var file = Environment.ProcessPath!;
        tray = new Forms.NotifyIcon { Text = "Jona Automation", Icon = System.Drawing.Icon.ExtractAssociatedIcon(file) ?? System.Drawing.SystemIcons.Application, Visible = true };
        void Restore() { w.Show(); w.WindowState = WindowState.Normal; w.Activate(); tray?.Dispose(); tray = null; }
        tray.Click += (_, _) => Dispatcher.Invoke(Restore); w.Hide();
    }
    private void Error(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (e.Exception is OutOfMemoryException) return;
        Tool?.RecoverSession();
        MessageBox.Show(e.Exception.Message, "Jona Automation", MessageBoxButton.OK, MessageBoxImage.Error); e.Handled = true;
    }
    protected override void OnExit(ExitEventArgs e)
    {
        autosave?.Stop(); Tool?.ShutdownSession(); tray?.Dispose(); instance?.Dispose(); base.OnExit(e);
    }
}

