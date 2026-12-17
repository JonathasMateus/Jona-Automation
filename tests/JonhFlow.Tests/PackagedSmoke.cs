using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using JonhFlow.Windows;

internal static class PackagedSmoke
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Startup
    {
        public uint Size; public string? Reserved, Desktop, Title; public uint X, Y, Width, Height, XChars, YChars, Fill, Flags;
        public ushort Show, ReservedSize; public nint ReservedBytes, StdIn, StdOut, StdErr;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Child { public nint Process, Thread; public uint Pid, Tid; }
    private delegate bool EnumWindow(nint hwnd, nint arg);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateDesktop(string name, nint device, nint mode, int flags, uint access, nint sa);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll")] private static extern bool EnumDesktopWindows(nint desktop, EnumWindow callback, nint arg);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint w, StringBuilder str, int len);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint w, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint w);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint w, uint msg, nint wp, nint lp);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool CreateProcess(string app, StringBuilder cmd, nint processAttrs, nint threadAttrs, bool inherit, uint flags, nint env, string cwd, ref Startup startup, out Child child);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(nint h, out uint code);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern nint GetThreadDesktop(uint id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetUserObjectInformation(nint handle, int index, StringBuilder buffer, int bytes, out int needed);
    internal static int HoldF6(string name)
    {
        using var ready = EventWaitHandle.OpenExisting(name + "ready"); using var done = EventWaitHandle.OpenExisting(name + "done");
        if (!Native.RegisterHotKey(0, 1, 0x4000, 117)) return 2;
        try { ready.Set(); return done.WaitOne(30000) ? 0 : 3; } finally { Native.UnregisterHotKey(0, 1); }
    }
    [DllImport("user32.dll",SetLastError=true)] private static extern nint OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool SwitchDesktop(nint desktop);
    private static Process Peer(string desktop,string mode,string directory)
    {
        string exe=Environment.ProcessPath!;
        string assembly=Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase)
            ? $" \"{typeof(PackagedSmoke).Assembly.Location}\"" : "";
        var startup=new Startup{Size=(uint)Marshal.SizeOf<Startup>(),Desktop=desktop};
        var command=new StringBuilder($"\"{exe}\"{assembly} {mode} \"{directory}\"");
        if(!CreateProcess(exe,command,0,0,false,0x08000000,0,Environment.CurrentDirectory,ref startup,out var child))throw new Win32Exception();
        try{return Process.GetProcessById((int)child.Pid);}
        finally{CloseHandle(child.Thread);CloseHandle(child.Process);}
    }
    internal static int NativeBatch()
    {
        string name="JonhFlowNative"+Guid.NewGuid().ToString("N");
        string dir=Path.GetFullPath(Path.Combine(".build","native",name));
        Directory.CreateDirectory(dir);Console.WriteLine("Evidence: "+dir);
        var original=OpenInputDesktop(0,false,0x101);if(original==0)throw new Win32Exception();
        var isolated=CreateDesktop(name,0,0,0,0x1ff,0);
        Process? receiver=null,driver=null;bool switched=false;
        try{
            if(isolated==0)throw new Win32Exception();
            receiver=Peer(name,"--native-receiver",dir);
            if(!SpinWait.SpinUntil(()=>File.Exists(Path.Combine(dir,"ready"))||receiver.HasExited,10000)||receiver.HasExited)
                throw new Exception("Receiver unavailable");
            if(!SwitchDesktop(isolated))throw new Win32Exception();
            switched=true;
            driver=Peer(name,"--native-driver",dir);
            if(!driver.WaitForExit(45000))throw new TimeoutException("Native batch");
            var results=File.ReadAllLines(Path.Combine(dir,"results.txt"));
            foreach(var result in results)Console.WriteLine(result);
            return results.LastOrDefault()=="PASS batch" ? 0 : 1;
        }finally{
            try{
                if(driver is {HasExited:false}){driver.Kill();driver.WaitForExit(3000);}
                if(receiver is {HasExited:false}){receiver.CloseMainWindow();if(!receiver.WaitForExit(800))receiver.Kill();}
            }finally{
                bool restored=!switched||SwitchDesktop(original);
                receiver?.Dispose();driver?.Dispose();CloseDesktop(original);if(isolated!=0)CloseDesktop(isolated);
                if(!restored)throw new Win32Exception();
            }
        }
    }
    internal static void WithReservedF6(Action test)
    {
        string name = "JonhFlow-test-" + Guid.NewGuid().ToString("N");
        using var ready = new EventWaitHandle(false, EventResetMode.AutoReset, name + "ready");
        using var done = new EventWaitHandle(false, EventResetMode.AutoReset, name + "done");
        var desktop = new StringBuilder(256);
        if (!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, desktop, 512, out _)) throw new Win32Exception();
        var startup = new Startup { Size = (uint)Marshal.SizeOf<Startup>(), Desktop = desktop.ToString() };
        string exe = Environment.ProcessPath!;
        string args = Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase) ?
            " \"" + typeof(PackagedSmoke).Assembly.Location + "\"" : "";
        if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\"" + args + " --hold-f6 " + name), 0, 0, false, 0x08000000, 0, Environment.CurrentDirectory, ref startup, out var child)) throw new Win32Exception();
        CloseHandle(child.Thread);
        try
        {
            using var proc = Process.GetProcessById((int)child.Pid);
            if (!ready.WaitOne(8000)) throw new Exception("Shortcut reservation helper did not start.");
            try { test(); } finally { done.Set(); if (!proc.WaitForExit(5000)) proc.Kill(); }
        }
        finally { done.Set(); CloseHandle(child.Process); }
    }
    internal static int Run(string executable)
    {
        string folder = Path.Combine(Path.GetTempPath(), "JonhFlow-package-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string exe = Path.Combine(folder, "Jona Automation.exe"); File.Copy(executable, exe);
        string name = "JonhFlowPackage" + Guid.NewGuid().ToString("N");
        var desktop = CreateDesktop(name, 0, 0, 0, 0x1ff, 0); if (desktop == 0) throw new Win32Exception();
        try
        {
            var start = new Startup { Size = (uint)Marshal.SizeOf<Startup>(), Desktop = name };
            var timer = Stopwatch.StartNew();
            if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\" --portable"), 0, 0, false, 0, 0, folder, ref start, out var child)) throw new Win32Exception();
            CloseHandle(child.Thread);
            using var proc = Process.GetProcessById((int)child.Pid);
            nint window = 0;
            try
            {
                while (window == 0 && timer.Elapsed.TotalSeconds < 60 && !proc.HasExited)
                {
                    EnumDesktopWindows(desktop, (w, _) =>
                    {
                        GetWindowThreadProcessId(w, out var pid); if (pid == child.Pid && IsWindowVisible(w))
                        {
                            var title = new StringBuilder(256); GetWindowText(w, title, 256); if (title.ToString() == "Jona Automation") window = w;
                        }
                        return window == 0;
                    }, 0); if (window == 0) Thread.Sleep(20);
                }
                if (window == 0) throw new Exception("Published hub did not appear.");
                Console.WriteLine($"METRIC portable_startup_ms={timer.Elapsed.TotalMilliseconds:F0}");
                Thread.Sleep(4000); proc.Refresh(); var cpu = proc.TotalProcessorTime; var idle = Stopwatch.StartNew();
                Thread.Sleep(10000); proc.Refresh(); double percent = (proc.TotalProcessorTime - cpu).TotalMilliseconds / idle.Elapsed.TotalMilliseconds * 100;
                Console.WriteLine($"METRIC hub_working_set_MiB={proc.WorkingSet64 / 1048576.0:F1} private_MiB={proc.PrivateMemorySize64 / 1048576.0:F1} idle_cpu_pct_one_core={percent:F2} idle_window_s={idle.Elapsed.TotalSeconds:F1}");
                PostMessage(window, 0x10, 0, 0);
                if (!proc.WaitForExit(10000) || !GetExitCodeProcess(child.Process, out var code) || code != 0 || !File.Exists(Path.Combine(folder, "JonhFlow-data", "settings.json"))) throw new Exception("Portable shutdown/settings");
                Console.WriteLine("PASS portable startup, offline hub and portable settings"); return 0;
            }
            finally { if (!proc.HasExited) proc.Kill(); CloseHandle(child.Process); }
        }
        finally { CloseDesktop(desktop); }
    }
}

