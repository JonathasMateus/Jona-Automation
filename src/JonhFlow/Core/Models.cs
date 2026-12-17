using System.Text.Json;
using System.Text.Json.Serialization;

namespace JonhFlow.Core;

public enum Module { AutoClicker, MultiClicker, AutoKeyboard, MacroRecorder, MacroStudio, Settings }
public enum ActionKind { Click, Move, Wheel, Chord, Delay, Loop, Group, KeyDown, KeyUp, MouseDown, MouseUp }
public enum PointerButton { Left, Right, Middle, X1, X2 }
public enum EndMode { Count, Forever, Duration }
public enum ClickMode { Single, Double, Hold }
public enum RunState { Idle, Preparing, Running, Paused, Recording, Stopping, Error }
public enum ControlKey { Run, Pause, Record, Emergency }

public sealed record Shortcut(int Key, int Modifiers = 0);
public sealed class Step
{
    [JsonRequired] public ActionKind Kind { get; set; } = ActionKind.Click;
    public bool Fixed { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public PointerButton Button { get; set; }
    public int Count { get; set; } = 1;
    public int Interval { get; set; } = 100;
    public int Hold { get; set; }
    public int Delta { get; set; } = 120;
    public bool Horizontal { get; set; }
    public bool Extended { get; set; }
    public List<int> Keys { get; set; } = [];
    public List<Step> Children { get; set; } = [];
}
public sealed class Project
{
    public int Version { get; set; } = 1;
    public Module Module { get; set; }
    public List<Step> Steps { get; set; } = [];
    public EndMode End { get; set; } = EndMode.Count;
    public int Count { get; set; } = 1;
    public int Duration { get; set; } = 10000;
    public int StartDelay { get; set; }
    public double Speed { get; set; } = 1;
    public ClickMode ClickMode { get; set; }
    public static Project New(Module module) => new()
    {
        Module = module,
        End = module == Module.AutoClicker ? EndMode.Forever : EndMode.Count,
        Steps = module == Module.AutoClicker ? [new Step()] : []
    };
}
public sealed class Preferences
{
    public int Version { get; set; } = 1;
    public string Language { get; set; } = "pt-BR";
    public bool Compact { get; set; }
    public bool Light { get; set; }
    public bool Topmost { get; set; }
    public bool Tray { get; set; }
    public Dictionary<Module, Dictionary<ControlKey, Shortcut>> Shortcuts { get; set; } = [];
    public Dictionary<Module, Project> Projects { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<Module, Guid>? LocalFiles { get; set; }
    internal Preferences Header() => new() { Language = Language, Compact = Compact, Light = Light, Tray = Tray, Topmost = Topmost, Shortcuts = Shortcuts };

    public Dictionary<ControlKey, Shortcut> Bindings(Module module)
    {
        var keys = new Dictionary<ControlKey, Shortcut>
        {
            [ControlKey.Run] = new(0x75),
            [ControlKey.Pause] = new(0x76),
            [ControlKey.Emergency] = new(0x7B, 6)
        };
        if (module == Module.MacroRecorder) keys[ControlKey.Record] = new(0x77);
        if (Shortcuts.TryGetValue(module, out var overrides))
            foreach (var (command, binding) in overrides) if (keys.ContainsKey(command)) keys[command] = binding;
        return keys;
    }
}

public static class Format
{
    public const int MaxSteps = 250_000;
    public const int MaxBytes = 64 * 1024 * 1024;
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = false,
        MaxDepth = 40,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };
    public static T Copy<T>(T source) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(source, Json), Json)!;
    public static void Require(bool valid) { if (!valid) throw new InvalidDataException("Formato ou valores inválidos / Invalid format or values."); }
    public static void Validate(Project p)
    {
        Require(p.Version == 1 && Enum.IsDefined(p.Module) && p.Module != Module.Settings && p.Steps != null);
        Require(Enum.IsDefined(p.End) && Enum.IsDefined(p.ClickMode) && p.Count is >= 1 and <= 1_000_000 &&
            p.Duration is >= 1 and <= 604800000 && p.StartDelay is >= 0 and <= 86400000 && p.Speed is >= 0.1 and <= 16);
        int size = 0;
        void Walk(List<Step> list, int level)
        {
            Require(level <= 12);
            foreach (var s in list)
            {
                Require(s != null && ++size <= MaxSteps);
                Require(Enum.IsDefined(s!.Kind) && Enum.IsDefined(s.Button) && s.Count is >= 1 and <= 1_000_000 &&
                    s.Interval is >= 0 and <= 604800000 && s.Hold is >= 0 and <= 604800000 &&
                    s.Keys != null && s.Children != null && s.Keys.Count <= 12 && s.Keys.All(k => k is >= 8 and <= 254)
                    && s.Keys.Distinct().Count() == s.Keys.Count);
                if (s.Kind is ActionKind.KeyDown or ActionKind.KeyUp) Require(s.Keys!.Count == 1);
                if (s.Kind == ActionKind.Chord) Require(s.Keys!.Count > 0);
                if (p.Module is Module.MultiClicker or Module.AutoClicker) Require(s.Kind == ActionKind.Click);
                if (p.Module == Module.AutoKeyboard) Require(s.Kind is ActionKind.Chord or ActionKind.KeyDown or ActionKind.KeyUp or ActionKind.Delay);
                if (s.Kind is ActionKind.Group or ActionKind.Loop) Walk(s.Children!, level + 1);
                else Require(s.Children!.Count == 0);
            }
        }
        Walk(p.Steps!, 0);
        if (p.Module == Module.AutoClicker) Require(p.Steps!.Count == 1);
    }
    public static void Validate(Preferences s)
    {
        Require(s.Version == 1 && s.Language is "pt-BR" or "en" && s.Shortcuts != null && s.Projects != null);
        if (s.LocalFiles != null) Require(s.LocalFiles.All(k => Enum.IsDefined(k.Key) && k.Key != Module.Settings && k.Value != Guid.Empty));
        foreach (var (module, p) in s.Projects!) { Require(p != null && module == p.Module); Validate(p!); }
        foreach (var (module, map) in s.Shortcuts!)
        {
            Require(Enum.IsDefined(module) && module != Module.Settings && map != null);
            var bindings = s.Bindings(module);
            foreach (var (key, b) in map!) Require(bindings.ContainsKey(key) && b != null && b.Key is >= 8 and <= 254 &&
                b.Key is not (16 or 17 or 18 or 91 or 92 or >= 160 and <= 165) && b.Modifiers is >= 0 and <= 15);
            Require(bindings.Values.Distinct().Count() == bindings.Count);
        }
    }
}

