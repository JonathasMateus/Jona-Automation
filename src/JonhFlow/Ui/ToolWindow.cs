using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Threading;
using JonhFlow.Core;
using JonhFlow.Windows;
using static JonhFlow.Ui.Kit;
using static JonhFlow.Ui.Labels;
namespace JonhFlow.Ui;

internal sealed partial class ToolWindow : Window
{
    private readonly App app;
    private readonly ToolViewModel vm;
    private Module M => vm.Module;
    private Project P => vm.Project;
    private Engine Engine => vm.Engine;
    internal bool Busy => Engine.Active;
    private Hotkeys? hotkeys;
    private readonly DispatcherTimer pulse;
    private StackPanel body = null!, edit = null!;
    private TextBlock state = null!, meter = null!, time = null!, hint = null!;
    private Button? run, pause, stop, record;
    internal bool Picking;
    private bool editingShortcut;
    private bool bound, closing, allowClose, compact;
    private Exception? shown;
    private readonly Stack<List<Step>> parents = new();
    private List<Step> level;
    private ListView? list;
    internal ToolWindow(App app, Module m)
    {
        this.app = app; vm = new(m, app.Prefs, app.Output); DataContext = vm; level = P.Steps;
        Title = Name(m) + " · Jona Automation"; Topmost = app.Prefs.Topmost;Brand(this);
        Fit(this,660, m is Module.Settings or Module.AutoClicker?664:724);
        pulse = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
        pulse.Tick += (_, _) => Refresh();
        StateChanged += (_, _) => { if(Picking)return; if (Engine.IsRecording && WindowState == WindowState.Minimized) WindowState = WindowState.Normal; else app.Minimized(this); };
        SourceInitialized += (_, _) => { if (m != Module.Settings) { hotkeys = new(new WindowInteropHelper(this).Handle, OnControl); Bind(); } };
        Closing += OnClosing; Closed += (_, _) => { pulse.Stop(); hotkeys?.Dispose(); app.Return(); };
        Build();
    }
    private void Bind()
    {
        try { hotkeys!.Bind(vm.Bindings); bound = true; }
        catch (Exception e) { bound = false; hint.Text = e.Message + "  " + L("Altere em Configurações.", "Change it in Settings."); }
        Refresh();
    }
    private void Modal(Action action)
    {
        if (Engine.Active || editingShortcut) return;
        editingShortcut=true;hotkeys?.Clear();
        try { action(); } catch (Exception e) { Error(this, e); } finally { editingShortcut=false; if (hotkeys != null && !closing) Bind(); }
    }
    internal void StoreProject() { if (M != Module.Settings) app.Prefs.Projects[M] = P; }
    internal void ShutdownSession()
    {
        try { FinishRecording(); } finally { Engine.StopAsync().GetAwaiter().GetResult(); hotkeys?.Clear(); pulse.Stop(); }
    }
    internal void RecoverSession()
    {
        try { ShutdownSession(); }
        finally { if (hotkeys != null && !closing) Bind(); }
    }
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (allowClose) return; e.Cancel = true; if (closing) return;
        if (Engine.Active && !Confirm(this, L("Interromper a atividade e voltar à central?", "Stop the current activity and return to the hub?"))) return;
        closing = true;
        try { FinishRecording(); await Engine.StopAsync(); hotkeys?.Clear(); app.Save(); allowClose = true; _ = Dispatcher.BeginInvoke(Close); }
        catch (Exception ex) { app.PendingStudio=null; closing = false; if (hotkeys != null) Bind(); Error(this, ex); }
    }
    private void OnControl(ControlKey command)
    {
        if (command == ControlKey.Emergency) { Stop(); return; }
        if (editingShortcut || Picking || closing || !IsEnabled) return;
        switch (command)
        {
            case ControlKey.Run: if (Engine.IsRecording) return; if (Engine.Active) Stop(); else Start(); break;
            case ControlKey.Pause: Pause(); break;
            case ControlKey.Record: Record(); break;
        }
    }
    private void Start(List<Step>? selection = null)
    {
        if (!bound || Engine.Active || closing || Picking) return;
        try
        {
            if(M==Module.AutoClicker && P.Steps[0].Interval<=0)throw new InvalidDataException(L("Informe um intervalo maior que zero","Enter an interval greater than zero"));
            if (!Valid(edit)) throw new InvalidDataException(L("Revise os campos em vermelho.", "Review the highlighted fields."));
            if ((selection ?? P.Steps).Count == 0) throw new InvalidDataException(L("Adicione ao menos uma ação.", "Add at least one action."));
            var plan = vm.PreparePlayback(selection);
            int index=0;
            foreach(var step in plan.Steps){
                index++;
                if((step.Fixed || step.Kind==ActionKind.Move) && !System.Windows.Forms.Screen.AllScreens.Any(m=>m.Bounds.Contains(step.X,step.Y)))
                    throw new InvalidDataException(L($"Etapa {index} fora dos monitores. Marque novamente.",$"Step {index} outside displays. Pick again."));
            }
            if (hotkeys!.Filtering) { Bind(); if (!bound) return; }
            hotkeys.BeginPlayback(plan, vm.Bindings);
            shown = null; Engine.StartSnapshot(plan); pulse.Start(); Refresh();
        }
        catch (Exception e) { if (hotkeys?.Filtering == true) Bind(); Error(this, e); }
    }
    private void Pause()
    {
        try
        {
            vm.TogglePause(); Refresh();
        }
        catch (Exception e) { Stop(); Error(this, e); }
    }
    private async void Stop()
    {
        try { FinishRecording(); await Engine.StopAsync(); Refresh(); } catch (Exception e) { Error(this, e); }
    }
    private void Record()
    {
        if (M != Module.MacroRecorder || !bound || closing) return;
        if (vm.Recording != null) { FinishRecording(); Refresh(); return; }
        if (Engine.Active || !Valid(edit)) return;
        bool consent = false; Modal(() => consent = Dialogs.Alert(this, L("O programa poderá registrar teclas, cliques, rolagem e movimentos em outras janelas. Feche dados privados e evite digitar senhas. Finalizar substituirá a sequência atual. Deseja começar?",
            "Start a new recording? Finishing replaces the current sequence. Avoid recording passwords or confidential information."),true,L("Começar gravação","Start recording")));
        if (!consent || !bound) return;
        try
        {
            vm.BeginRecording(new Recorder(vm.Bindings.Values)); Topmost = true;
            if (WindowState == WindowState.Minimized) { Show(); WindowState = WindowState.Normal; }
            pulse.Start(); Refresh();
        }
        catch (Exception e) { FinishRecording(); Error(this, e); }
    }
    private void FinishRecording()
    {
        if (vm.FinishRecording()) { level = P.Steps; Topmost = compact || app.Prefs.Topmost; app.Dirty(); if(!closing && IsLoaded)Build(); }
    }
    private void Refresh()
    {
        if (M == Module.Settings || state == null) return;
        if (vm.Recording is { } r && (r.Full || r.Failure != null)) { FinishRecording(); hint.Text = r.Failure?.Message ?? L("Limite da gravação atingido.", "Recording limit reached."); }
        var s = Engine.State; state.Text = "●  " + Text(s); state.Foreground = Brush(s is RunState.Error or RunState.Recording ? "Bad" : s==RunState.Paused ? "Warn" : Engine.Active ? "Good" : "Muted");
        vm.UpdateStatus();
        var elapsed = Engine.Elapsed;
        long count = vm.ActionCount;
        meter.Text = $"{count:N0} " + (M == Module.AutoClicker ? L("cliques", "clicks") : L("ações", "actions"));
        if (M == Module.AutoClicker) meter.Text += $"   ·   {Engine.Actions / Math.Max(.001, elapsed.TotalSeconds):0.0} CPS";
        if (run != null) run.IsEnabled = bound && !Engine.Active && P.Steps.Count>0;
        if (record != null) {
            record.Background=Brush(Engine.IsRecording?"DangerSurface":"Tint");
            record.Foreground=Brush(Engine.IsRecording?"Bad":"Accent");
        }
        if (stop != null) stop.IsEnabled = Engine.Active;
        if(M==Module.MacroRecorder && record!=null){
            if(!Engine.Active && s==RunState.Idle)state.Text=L("Gravação desligada","Recording off");
        }
        if (pause != null) { pause.IsEnabled = s is RunState.Running or RunState.Paused or RunState.Recording; pause.Content = s == RunState.Paused ? L("Retomar", "Resume") : L("Pausar", "Pause"); }
        if (record != null) {
            record.IsEnabled = bound && (!Engine.Active || Engine.IsRecording);
            record.ToolTip=record.Content = Engine.IsRecording ? L("Finalizar gravação", "Finish recording") : L("Preparar gravação", "Prepare recording");
            System.Windows.Automation.AutomationProperties.SetName(record,(string)record.Content);
        }
        if(pause!=null){pause.ToolTip=pause.Content;System.Windows.Automation.AutomationProperties.SetName(pause,(string)pause.Content);}
        if (!Engine.Active) { pulse.Stop(); if (hotkeys?.Filtering == true && !closing) Bind(); }
        if (Engine.Failure is { } failure && shown != failure) { shown = failure; hint.Text = failure.Message; }
    }
    private static FrameworkElement Equal(params UIElement[] items)
    {
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=items.Length};
        foreach(var item in items)grid.Children.Add(item);
        grid.SizeChanged+=(_,_)=>grid.Columns=Math.Max(1,Math.Min(items.Length,(int)(grid.ActualWidth/112)));
        return grid;
    }
    private Border Section(string title,UIElement content)
    {
        var caption=T(title,14,"Accent",true);caption.Margin=new(5,Dense?-5:-8,0,3);
        return Panel(Stack(caption,content));
    }
    private void Build()
    {
        Title=Name(M)+" · Jona Automation";
        Application.Current.Resources["Accent"]=Tone(M,app.Prefs.Light);
        var shell=new DockPanel{Background=Brush("Base")};
        var header=new DockPanel{Margin=new(14,5,12,5)};
        var back=B(L("‹  Voltar à central","‹  Back to hub"),Close);
        back.Background=Brush("Panel");back.BorderThickness=new(0);back.Foreground=Brush("Accent");
        DockPanel.SetDock(back,Dock.Right);header.Children.Add(back);
        header.Children.Add(Identity(false));
        var title=T(Name(M),17,"Ink",true);title.Margin=new(15,0,0,0);header.Children.Add(title);
        var bar=new Border{Background=Brush("Panel"),Child=header,BorderBrush=Brush("Line"),BorderThickness=new(0,0,0,1)};
        DockPanel.SetDock(bar,Dock.Top);shell.Children.Add(bar);
        body=Stack();body.Margin=new(16,Dense?8:16,16,0);
        edit=Stack();edit.SetBinding(IsEnabledProperty,new Binding(nameof(vm.CanEdit)));
        hint=T("",12,"Muted");hint.Margin=new(0,0,0,6);
        run=pause=stop=record=null;list=null;
        state=T("",14,"Good",true);meter=T("",13,"Muted");time=T("",13,"Muted");
        state.Margin=meter.Margin=new(0,0,12,0);
        time.SetBinding(TextBlock.TextProperty,new Binding(nameof(vm.Elapsed)));
        var foot=new DockPanel{Margin=new(16,9,16,9)};
        var status=Row(state,meter,time);
        DockPanel.SetDock(status,Dock.Right);foot.Children.Add(status);
        foot.Children.Add(T("JONA Automation   /   2.0",13,"Accent",true));
        var stripe=new Border{Child=foot,Background=Brush("Panel"),BorderBrush=Brush("Line"),BorderThickness=new(0,1,0,0)};
        DockPanel.SetDock(stripe,Dock.Bottom);shell.Children.Add(stripe);
        var deck=Stack(hint);deck.Margin=new(16,4,10,10);DockPanel.SetDock(deck,Dock.Bottom);shell.Children.Add(deck);
        if(M==Module.Settings){
            Settings();
            edit.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,new RoutedEventHandler((_,_)=>state.Text=""));
            edit.AddHandler(System.Windows.Controls.Primitives.Selector.SelectionChangedEvent,new SelectionChangedEventHandler((_,_)=>state.Text=""));
            hint.Text=L("Os atalhos mudam apenas na ferramenta escolhida.","Shortcuts change only for the selected tool.");
            deck.Children.Add(Equal(B(L("Concluído","Done"),()=>Modal(()=>{app.Save();state.Text=L("Salvo","Saved");}),true),
                B(L("Voltar à central","Back to hub"),Close)));
        }else{
            string start=M switch{
                Module.MacroRecorder=>L("Reproduzir macro","Play macro"),Module.MacroStudio=>L("Executar tudo","Run all"),
                Module.MultiClicker=>L("Iniciar sequência","Start sequence"),Module.AutoKeyboard=>L("Reproduzir teclas","Play keys"),_=>L("Iniciar","Start")};
            run=B(start,()=>Start(),true);pause=B(L("Pausar","Pause"),Pause);stop=B(L("Parar","Stop"),Stop);
            if(M==Module.MacroRecorder){
                record=B(L("Preparar gravação","Prepare recording"),Record);
                var toggle=B(compact?L("Expandir","Expand"):L("Modo compacto","Compact mode"),()=>{
                    compact=!compact;Topmost=compact || Engine.IsRecording || app.Prefs.Topmost;
                    Fit(this,660,compact?355:724);Build();
                });
                var transport=Section(L("Gravação","Recording"),Equal(record,pause,toggle));
                transport.Margin=new(16,10,16,0);DockPanel.SetDock(transport,Dock.Top);shell.Children.Add(transport);
            }
            if(!compact){
                if(M==Module.AutoClicker)Clicker();
                else if(M==Module.MacroRecorder)RecorderView();
                else Editor();
                if(M!=Module.AutoClicker)Repetition();
            }
            hint.Text=string.Join("    ·    ",vm.Bindings.Select(k=>Shortcut(k.Value)+" "+Text(k.Key)));
            if(M==Module.MacroStudio){
                var selection=B(L("Executar seleção","Run selection"),()=>{
                    var steps=Selection();
                    if(steps.Count>0)Start(steps);
                    else Error(this,new InvalidDataException(L("Selecione uma etapa.","Select a step.")));
                });
                selection.SetBinding(IsEnabledProperty,new Binding(nameof(vm.CanEdit)));
                deck.Children.Add(Equal(run,selection,pause,stop));
            }else deck.Children.Add(M==Module.MacroRecorder?Equal(run,stop):Equal(run,pause,stop));
            Refresh();
        }
        body.Children.Add(edit);
        shell.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Content=shell;
    }
}
