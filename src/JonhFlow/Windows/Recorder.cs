using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using JonhFlow.Core;
namespace JonhFlow.Windows;

// Hooks are installed on the UI message thread only for an explicitly started session.
internal sealed class Recorder(IEnumerable<Shortcut> controls) : IRecording
{
    private readonly HashSet<Shortcut> reserved = controls.ToHashSet();
    private readonly HashSet<int> modifiers = [];
    private readonly HashSet<Stroke> suppressed = [];
    private readonly List<Step> events = [];
    private readonly HashSet<Stroke> down = [];
    private readonly Stopwatch clock = new();
    private nint mouse, keyboard;
    private Native.Hook? mouseProc, keyProc;
    private long previous;
    public int Count => events.Count;
    public bool Full { get; private set; }
    public Exception? Failure { get; private set; }
    public void Resume()
    {
        if (mouse != 0 || keyboard != 0) throw new InvalidOperationException();
        mouseProc = Mouse; keyProc = Keyboard;
        try
        {
            var module = Native.GetModuleHandle(null);
            mouse = Native.SetWindowsHookEx(14, mouseProc, module, 0);
            if (mouse == 0) throw new Win32Exception();
            keyboard = Native.SetWindowsHookEx(13, keyProc, module, 0);
            if (keyboard == 0) throw new Win32Exception();
            modifiers.Clear();
            foreach (int key in new[] { 160, 161, 162, 163, 164, 165, 91, 92 })
                if (Native.GetAsyncKeyState(key) < 0) modifiers.Add(key);
            clock.Start();
        }
        catch { Dispose(); throw; }
    }
    private void Add(Step s)
    {
        if (Full || Failure != null) return;
        // Reserve space to close held inputs. Limit also bounds serialized project size.
        if (events.Count >= 175000) { Full = true; return; }
        long now = clock.ElapsedMilliseconds;
        int gap = (int)Math.Min(604800000, now - previous);
        if (events.Count == 0 && gap > 0) events.Add(new() { Kind = ActionKind.Delay, Interval = gap });
        else if (events.Count > 0) events[^1].Interval = gap;
        s.Interval = 0; events.Add(s); previous = now;
    }
    private nint Keyboard(int code, nint message, nint ptr)
    {
        try
        {
            if (code >= 0 && !Full && Failure == null)
            {
                var data = Marshal.PtrToStructure<Native.KeyData>(ptr);
                int key = (int)data.Key;
                bool pressed = message == 0x100 || message == 0x104;
                var stroke = new Stroke(key, false, (data.Flags & 1) != 0);
                if ((data.Flags & 16) == 0 && data.Extra != Native.Marker)
                    RecordKey(stroke, pressed, Native.Ours(Native.GetForegroundWindow()));
            }
        }
        catch (Exception e) { Failure = e; }
        return Native.CallNextHookEx(0, code, message, ptr);
    }
    internal void RecordKey(Stroke stroke, bool pressed, bool ownWindow)
    {
        int key = stroke.Code;
        if (key is >= 160 and <= 165 or 91 or 92)
        {
            if (pressed) modifiers.Add(key); else modifiers.Remove(key);
        }
        if (pressed)
        {
            if (suppressed.Contains(stroke) || ownWindow) return;
            if (!down.Contains(stroke) && reserved.Any(binding => binding.Key == key))
            {
                int mask = 0;
                foreach (int modifier in modifiers)
                    mask |= modifier switch { 160 or 161 => 4, 162 or 163 => 2, 164 or 165 => 1, _ => 8 };
                if (reserved.Contains(new Shortcut(key, mask))) { suppressed.Add(stroke); return; }
            }
            down.Add(stroke);
        }
        else if (suppressed.Remove(stroke) || !down.Remove(stroke)) return;
        Add(new() { Kind = pressed ? ActionKind.KeyDown : ActionKind.KeyUp, Keys = [key], Extended = stroke.Extended });
    }
    private nint Mouse(int code, nint message, nint ptr)
    {
        try
        {
            if (code >= 0 && !Full && Failure == null)
            {
                var d = Marshal.PtrToStructure<Native.MouseData>(ptr);
                if ((d.Flags & 1) == 0 && d.Extra != Native.Marker)
                {
                    int m = (int)message;
                    var kind = m switch
                    {
                        0x200 => ActionKind.Move,
                        0x20A or 0x20E => ActionKind.Wheel,
                        0x201 or 0x204 or 0x207 or 0x20B => ActionKind.MouseDown,
                        0x202 or 0x205 or 0x208 or 0x20C => ActionKind.MouseUp,
                        _ => (ActionKind?)null
                    };
                    var button = m switch
                    {
                        0x204 or 0x205 => PointerButton.Right,
                        0x207 or 0x208 => PointerButton.Middle,
                        0x20B or 0x20C => (d.Data >> 16) == 1 ? PointerButton.X1 : PointerButton.X2,
                        _ => PointerButton.Left
                    };
                    var stroke = new Stroke((int)button, true);
                    if (kind != null && (kind == ActionKind.MouseUp ? down.Contains(stroke) : !Native.Ours(Native.WindowFromPoint(d.Point))))
                    {
                        Add(new()
                        {
                            Kind = kind.Value,
                            Fixed = true,
                            X = d.Point.X,
                            Y = d.Point.Y,
                            Button = button,
                            Delta = (short)(d.Data >> 16),
                            Horizontal = m == 0x20E
                        });
                        if (kind == ActionKind.MouseDown) down.Add(stroke);
                        if (kind == ActionKind.MouseUp) down.Remove(stroke);
                    }
                }
            }
        }
        catch (Exception e) { Failure = e; }
        return Native.CallNextHookEx(0, code, message, ptr);
    }
    public void Pause()
    {
        clock.Stop(); Dispose();
        foreach (var s in down)
        {
            var release = s.Mouse ? new Step { Kind = ActionKind.MouseUp, Button = (PointerButton)s.Code }
                : new Step { Kind = ActionKind.KeyUp, Keys = [s.Code], Extended = s.Extended };
            if (Full || Failure != null) { release.Interval = 0; events.Add(release); }
            else Add(release);
        }
        down.Clear();
        suppressed.Clear();
        modifiers.Clear();
    }
    public List<Step> Finish()
    {
        Pause();
        if (events.Count > 0) events[^1].Interval = (int)Math.Min(604800000, clock.ElapsedMilliseconds - previous);
        return events;
    }
    public void Dispose()
    {
        if (mouse != 0) { Native.UnhookWindowsHookEx(mouse); mouse = 0; }
        if (keyboard != 0) { Native.UnhookWindowsHookEx(keyboard); keyboard = 0; }
    }
}

