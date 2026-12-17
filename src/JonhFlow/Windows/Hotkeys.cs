using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using JonhFlow.Core;

namespace JonhFlow.Windows;

internal sealed class Hotkeys : IDisposable
{
    private readonly HwndSource source;
    private readonly Action<ControlKey> dispatch;
    private readonly Dictionary<int, ControlKey> registered = [];
    private static int nextId = 100;
    private nint playbackHook;
    private Native.Hook? callback;
    private Dictionary<ControlKey, Shortcut> playbackKeys = [];
    private readonly HashSet<int> modifiers = [];
    private readonly HashSet<int> pressed = [];
    internal bool Filtering => playbackHook != 0;
    public Hotkeys(nint hwnd, Action<ControlKey> dispatch)
    {
        source = HwndSource.FromHwnd(hwnd);
        this.dispatch = dispatch;
        source.AddHook(Message);
    }
    public void Bind(IReadOnlyDictionary<ControlKey, Shortcut> bindings)
    {
        Clear();
        Format.Require(bindings.Values.Distinct().Count() == bindings.Count);
        try
        {
            foreach (var (command, binding) in bindings)
            {
                int id = nextId++;
                if (nextId >= 0xBFFF) nextId = 100;
                if (!Native.RegisterHotKey(source.Handle, id, (uint)binding.Modifiers | 0x4000, (uint)binding.Key))
                    throw new Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error(),
                        "Atalho indisponível / Shortcut unavailable: " + Ui.Labels.Shortcut(binding));
                registered[id] = command;
            }
        }
        catch { Clear(); throw; }
    }
    private nint Message(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == 0x312 && registered.TryGetValue((int)w, out var key)) { handled = true; dispatch(key); }
        return 0;
    }
    // Keep native reservations wherever possible. Temporarily release the trigger keys present
    // in this project's keyboard stream so Windows can deliver those keys to the target.
    public void BeginPlayback(Project project, Dictionary<ControlKey, Shortcut> bindings)
    {
        var sent = new HashSet<int>();
        void Visit(IEnumerable<Step> steps)
        {
            foreach (var step in steps)
            {
                if (step.Kind is ActionKind.KeyDown or ActionKind.Chord) sent.UnionWith(step.Keys);
                if (step.Children.Count > 0) Visit(step.Children);
            }
        }
        Visit(project.Steps);
        if (sent.Count == 0) return;
        playbackKeys = bindings;
        foreach (var vk in new[] { 160, 161, 162, 163, 164, 165, 91, 92 })
            if (Native.GetAsyncKeyState(vk) < 0) modifiers.Add(vk);
        foreach (var binding in bindings.Values)
            if (Native.GetAsyncKeyState(binding.Key) < 0) pressed.Add(binding.Key);
        callback = Keyboard;
        playbackHook = Native.SetWindowsHookEx(13, callback, Native.GetModuleHandle(null), 0);
        if (playbackHook == 0) throw new Win32Exception();
        foreach (var pair in registered.ToArray())
        {
            if (!sent.Contains(bindings[pair.Value].Key)) continue;
            Native.UnregisterHotKey(source.Handle, pair.Key);
            registered.Remove(pair.Key);
        }
    }
    private nint Keyboard(int code, nint message, nint data)
    {
        if (code >= 0)
        {
            var key = Marshal.PtrToStructure<Native.KeyData>(data);
            if ((key.Flags & 16) == 0 && key.Extra != Native.Marker && Physical((int)key.Key, message == 0x100 || message == 0x104)) return 1;
        }
        return Native.CallNextHookEx(0, code, message, data);
    }
    private bool Physical(int key, bool down)
    {
        if (key is >= 160 and <= 165 or 91 or 92)
        {
            if (down) modifiers.Add(key); else modifiers.Remove(key);
            return false;
        }
        if (!down) return pressed.Remove(key);
        if (pressed.Contains(key)) return true;
        int mask = 0;
        foreach (int mod in modifiers) mask |= mod switch { 160 or 161 => 4, 162 or 163 => 2, 164 or 165 => 1, _ => 8 };
        foreach (var (command, binding) in playbackKeys)
        {
            if (binding.Key != key || binding.Modifiers != mask) continue;
            pressed.Add(key);
            var current = playbackHook;
            source.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Send, () =>
            {
                if (current != 0 && current == playbackHook) dispatch(command);
            });
            return true;
        }
        return false;
    }
    public void Clear()
    {
        foreach (int id in registered.Keys) Native.UnregisterHotKey(source.Handle, id);
        registered.Clear();
        if (playbackHook != 0) { Native.UnhookWindowsHookEx(playbackHook); playbackHook = 0; }
        pressed.Clear(); modifiers.Clear();
    }
    public void Dispose() { Clear(); source.RemoveHook(Message); }
}

