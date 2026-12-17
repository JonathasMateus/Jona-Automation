using System.Windows.Input;
using JonhFlow.Core;
namespace JonhFlow.Ui;

internal static class Labels
{
    internal static bool English;
    public static string L(string pt, string en) => English ? en : pt;
    public static string Name(Module m) => m switch
    {
        Module.Settings => L("Configurações", "Settings"),
        Module.MacroStudio => "Macro Studio",
        Module.AutoClicker => "Auto Clicker",
        Module.MultiClicker => "Multi Clicker",
        Module.AutoKeyboard => "Auto Keyboard",
        _ => "Macro Recorder"
    };
    public static string Description(Module m) => m switch
    {
        Module.AutoClicker => L("Repita cliques em um ponto ou na posição do cursor.", "Repeat clicks at a point or at your cursor."),
        Module.MultiClicker => L("Crie uma sequência de pontos de clique.", "Build a sequence of click points."),
        Module.AutoKeyboard => L("Automatize teclas, combinações e sequências.", "Automate keys, shortcuts and sequences."),
        Module.MacroRecorder => L("Grave e reproduza os movimentos do mouse e do teclado.", "Record and replay mouse and keyboard input."),
        Module.MacroStudio => L("Combine ações, organize grupos e edite sua macro.", "Combine actions, organize groups and edit your macro."),
        _ => L("Personalize a aparência, os atalhos e as preferências.", "Customize appearance, shortcuts and preferences.")
    };
    public static string Text(object value) => value switch
    {
        ActionKind.Click => L("Clique", "Click"),
        ActionKind.Move => L("Mover cursor", "Move pointer"),
        ActionKind.Wheel => L("Rolagem", "Scroll"),
        ActionKind.Chord => L("Combinação", "Key combination"),
        ActionKind.Delay => L("Espera", "Delay"),
        ActionKind.Group => L("Grupo", "Group"),
        ActionKind.Loop => L("Loop", "Loop"),
        ActionKind.KeyDown => L("Pressionar tecla", "Key down"),
        ActionKind.KeyUp => L("Soltar tecla", "Key up"),
        ActionKind.MouseDown => L("Pressionar botão", "Mouse down"),
        ActionKind.MouseUp => L("Soltar botão", "Mouse up"),
        PointerButton.Left => L("Esquerdo", "Left"),
        PointerButton.Right => L("Direito", "Right"),
        PointerButton.Middle => L("Central", "Middle"),
        EndMode.Count => L("Por quantidade", "By count"),
        EndMode.Forever => L("Até parar", "Continuous"),
        EndMode.Duration => L("Por duração", "By duration"),
        ClickMode.Single => L("Simples", "Single"),
        ClickMode.Double => L("Duplo", "Double"),
        ClickMode.Hold => L("Manter", "Hold"),
        RunState.Idle => L("Inativo", "Idle"),
        RunState.Preparing => L("Preparando", "Preparing"),
        RunState.Running => L("Executando", "Running"),
        RunState.Paused => L("Pausado", "Paused"),
        RunState.Recording => L("Gravando", "Recording"),
        RunState.Stopping => L("Interrompendo", "Stopping"),
        RunState.Error => L("Erro", "Error"),
        ControlKey.Run => L("Iniciar / parar", "Start / stop"),
        ControlKey.Pause => L("Pausar / continuar", "Pause / resume"),
        ControlKey.Record => L("Gravar / finalizar", "Record / finish"),
        ControlKey.Emergency => L("Parada emergencial", "Emergency stop"),
        _ => value.ToString()!
    };
    public static string KeyName(int key) => KeyInterop.KeyFromVirtualKey(key).ToString();
    public static string Shortcut(Shortcut b) => string.Join(" + ", new[]{ (b.Modifiers&2)!=0?"Ctrl":null,(b.Modifiers&1)!=0?"Alt":null,
        (b.Modifiers&4)!=0?"Shift":null,(b.Modifiers&8)!=0?"Win":null,KeyName(b.Key) }.Where(s => s != null));
    public static string Keys(IEnumerable<int> keys) => string.Join(" + ", keys.Select(KeyName));
    public static string Detail(Step s) => s.Kind switch
    {
        ActionKind.Delay => $"{s.Interval:N0} ms",
        ActionKind.Group or ActionKind.Loop => $"{s.Children.Count} {L("ações", "actions")}  × {s.Count}",
        ActionKind.Chord or ActionKind.KeyDown or ActionKind.KeyUp => Keys(s.Keys) + (s.Hold > 0 ? $" · {s.Hold} ms" : ""),
        ActionKind.Move => $"{s.X}, {s.Y}",
        ActionKind.Wheel => $"{s.Delta:+0;-0;0}  {(s.Horizontal ? "↔" : "↕")}",
        _ => $"{Text(s.Button)}  ·  {(s.Fixed ? $"{s.X}, {s.Y}" : L("Cursor", "Cursor"))}  × {s.Count}"
    };
}

