using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
namespace JonhFlow.Core;

internal interface IRecording : IDisposable
{
    int Count { get; }
    bool Full { get; }
    Exception? Failure { get; }
    void Resume();
    void Pause();
    List<Step> Finish();
}

internal sealed class Command(Action<object?> execute) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? p) => true;
    public void Execute(object? p) => execute(p);
}

internal sealed class ToolViewModel : INotifyPropertyChanged
{
    public Module Module { get; }
    public Project Project { get; private set; }
    public Engine Engine { get; }
    public IRecording? Recording { get; private set; }
    public long ActionCount => Recording?.Count ?? (Module == Module.MacroRecorder && !Engine.Active ? Project.Steps.Count : Engine.Actions);
    public string Elapsed => Engine.Elapsed.ToString(@"hh\:mm\:ss");
    public bool CanEdit => !Engine.Active;
    public Dictionary<ControlKey, Shortcut> Bindings { get; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public ToolViewModel(Module module, Preferences preferences, Func<IReadOnlyCollection<Shortcut>, IOutput> output)
    {
        Module = module; Bindings = preferences.Bindings(module);
        Project = preferences.Projects.GetValueOrDefault(module) ?? Project.New(module);
        Engine = new Engine(output(Bindings.Values));
    }
    public void Replace(Project project)
    {
        Format.Validate(project); Format.Require(project.Module == Module && !Engine.Active);
        Project = project; Changed(nameof(Project));
    }
    public Project PreparePlayback(List<Step>? selection)
    {
        var plan = Project;
        if (selection != null) { plan = Format.Copy(Project); plan.Steps = Format.Copy(selection); plan.Count = 1; plan.End = EndMode.Count; }
        else plan = Format.Copy(Project);
        Format.Validate(plan);
        return plan;
    }
    public void BeginRecording(IRecording capture)
    {
        try { capture.Resume(); Engine.BeginRecording(); Recording = capture; }
        catch { capture.Dispose(); throw; }
    }
    public void TogglePause()
    {
        if (Recording != null)
        {
            if (Engine.State == RunState.Recording) Recording.Pause();
            else if (Engine.State == RunState.Paused) Recording.Resume();
        }
        Engine.TogglePause();
    }
    public bool FinishRecording()
    {
        if (Recording is not { } capture) return false;
        try { Project.Steps = capture.Finish(); return true; }
        finally { capture.Dispose(); Recording = null; Engine.EndRecording(); Changed(nameof(Project)); }
    }
    public void UpdateStatus() { Changed(nameof(Elapsed)); Changed(nameof(ActionCount)); Changed(nameof(CanEdit)); }
    public void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}

