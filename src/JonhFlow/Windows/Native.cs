using System.ComponentModel;
using System.Runtime.InteropServices;
using JonhFlow.Core;

namespace JonhFlow.Windows;

internal static class Native
{
    internal const nuint Marker = 0x4A464C57;
    [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] internal struct MouseData { public Point Point; public uint Data, Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)] internal struct KeyData { public uint Key, Scan, Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)] internal struct MouseInput { public int X, Y; public uint Data, Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)] internal struct KeyInput { public ushort Vk, Scan; public uint Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Explicit)]
    internal struct Payload
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyInput Key;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct Input { public uint Type; public Payload Data; }
    internal delegate nint Hook(int code, nint message, nint data);
    [DllImport("user32.dll", SetLastError = true)] internal static extern nint SetWindowsHookEx(int id, Hook callback, nint module, uint thread);
    [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(nint handle);
    [DllImport("user32.dll")] internal static extern nint CallNextHookEx(nint handle, int code, nint message, nint data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] internal static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll", SetLastError = true)] internal static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll", SetLastError = true)] internal static extern uint SendInput(uint count, ref Input input, int size);
    [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] internal static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern nuint GetMessageExtraInfo();
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    internal static bool Ours(nint hwnd) { GetWindowThreadProcessId(hwnd, out var pid); return pid == Environment.ProcessId; }
    internal static bool OwnPointer() => GetCursorPos(out var pt) && Ours(WindowFromPoint(pt));
    internal static void Send(Input input)
    {
        if (SendInput(1, ref input, Marshal.SizeOf<Input>()) != 1)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows recusou a entrada / Windows rejected input (UIPI).");
    }
}

internal sealed class WindowsOutput : IOutput
{
    private readonly HashSet<Stroke> delivered = [];
    private static readonly uint[] Downs = [2, 8, 32, 128, 128], Ups = [4, 16, 64, 256, 256];
    internal static int Normalize(int value, int origin, int span) =>
        (int)Math.Clamp(((long)value - origin) * 65536L / Math.Max(1, span) + 32768L / Math.Max(1, span), 0, 65535);
    public void Move(int x, int y)
    {
        if (!System.Windows.Forms.Screen.AllScreens.Any(m=>m.Bounds.Contains(x,y))) throw new InvalidOperationException(Ui.Labels.L("Posição fora dos monitores. Marque novamente.","Position outside displays. Pick again."));
        Mouse(0xC001, 0, Normalize(x, Native.GetSystemMetrics(76), Native.GetSystemMetrics(78)),
            Normalize(y, Native.GetSystemMetrics(77), Native.GetSystemMetrics(79)));
    }
    public void Scroll(int amount, bool horizontal) { if (!Native.OwnPointer()) Mouse(horizontal ? 4096u : 2048u, unchecked((uint)amount)); }
    public bool Change(Stroke s, bool down)
    {
        if (down && (s.Mouse ? Native.OwnPointer() : Native.Ours(Native.GetForegroundWindow()))) return false;
        if (!down && !delivered.Contains(s)) return false;
        int vk = s.Mouse ? s.Code switch { 0 => 1, 1 => 2, 2 => 4, 3 => 5, _ => 6 } : s.Code;
        if (down && !delivered.Contains(s) && Native.GetAsyncKeyState(vk) < 0) return false;
        if (s.Mouse) Mouse((down ? Downs : Ups)[s.Code], s.Code >= 3 ? (uint)(s.Code - 2) : 0);
        else
        {
            bool extended = s.Extended || s.Code is 33 or 34 or 35 or 36 or 37 or 38 or 39 or 40 or 45 or 46 or 91 or 92 or 111 or 163 or 165;
            Native.Send(new() { Type = 1, Data = new() { Key = new() { Vk = (ushort)s.Code, Flags = (down ? 0u : 2u) | (extended ? 1u : 0u), Extra = Native.Marker } } });
        }
        if (down) delivered.Add(s); else delivered.Remove(s);
        return true;
    }
    private static void Mouse(uint flags, uint data, int x = 0, int y = 0) =>
        Native.Send(new() { Data = new() { Mouse = new() { Flags = flags, Data = data, X = x, Y = y, Extra = Native.Marker } } });
}

