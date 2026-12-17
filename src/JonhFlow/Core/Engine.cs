using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace JonhFlow.Core;

public readonly record struct Stroke(int Code, bool Mouse = false, bool Extended = false);
public interface IOutput
{
    bool Change(Stroke stroke, bool down);
    void Move(int x, int y);
    void Scroll(int amount, bool horizontal);
}

// A private worker owns the schedule. All input transitions share the same lock as stop and pause.
public sealed class Engine(IOutput output)
{
    private readonly object gate = new();
    private readonly Stopwatch clock = new();
    private readonly List<Stroke> held = [];
    private List<Stroke> suspended = [];
    private Task worker = Task.CompletedTask;
    private CancellationTokenSource? cancel;
    private AutoResetEvent? wake;
    private RunState state;
    private bool recording;
    private long actions;
    private double due, deadline, started;
    public Exception? Failure { get; private set; }
    public RunState State { get { lock (gate) return state; } }
    public bool IsRecording { get { lock (gate) return recording; } }
    public long Actions => Interlocked.Read(ref actions);
    public TimeSpan Elapsed { get { lock (gate) return TimeSpan.FromMilliseconds(Math.Max(0, clock.Elapsed.TotalMilliseconds - started)); } }
    public bool Active => State is not (RunState.Idle or RunState.Error);
    public void Start(Project source)
    {
        Format.Validate(source);
        StartSnapshot(Format.Copy(source));
    }
    internal void StartSnapshot(Project p)
    {
        Format.Require(p.Steps.Count > 0);
        lock (gate)
        {
            EnsureIdle();
            state = RunState.Preparing;
            Failure = null;
            actions = 0; started = due = 0; deadline = double.PositiveInfinity;
            cancel = new(); wake = new(false);
            clock.Restart();
            worker = Task.Factory.StartNew(() => Run(p), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
    }
    private void EnsureIdle()
    {
        if (state is not (RunState.Idle or RunState.Error)) throw new InvalidOperationException("Ocupado / Busy");
        ReleaseAll();
    }
    public void BeginRecording()
    {
        lock (gate) { EnsureIdle(); recording = true; Failure = null; started = 0; clock.Restart(); actions = 0; state = RunState.Recording; }
    }
    public void EndRecording()
    {
        lock (gate) { if (!recording) return; recording = false; clock.Stop(); state = RunState.Idle; }
    }
    public void TogglePause()
    {
        lock (gate)
        {
            if (state is RunState.Running or RunState.Recording)
            {
                state = RunState.Paused; clock.Stop(); suspended = [.. held]; ReleaseAll();
            }
            else if (state == RunState.Paused)
            {
                foreach (var s in suspended) Change(s, true);
                suspended.Clear(); clock.Start(); state = recording ? RunState.Recording : RunState.Running;
            }
            wake?.Set();
        }
    }
    public Task StopAsync()
    {
        lock (gate)
        {
            if (recording) { EndRecording(); return Task.CompletedTask; }
            if (cancel == null) { ReleaseAll(); return Task.CompletedTask; }
            state = RunState.Stopping; cancel.Cancel(); wake!.Set();
            return worker;
        }
    }
    private void Run(Project p)
    {
        try
        {
            using var timer = new PrecisionWait();
            var token = cancel!.Token;
            void Sync(Action? action = null)
            {
                while (true)
                {
                    int ms;
                    lock (gate)
                    {
                        token.ThrowIfCancellationRequested();
                        double now = clock.Elapsed.TotalMilliseconds;
                        if (now >= deadline) throw new OperationCanceledException();
                        if (state == RunState.Paused) ms = Timeout.Infinite;
                        else if (now >= due)
                        {
                            if (now - due > 25) due = now;
                            action?.Invoke(); return;
                        }
                        else ms = (int)Math.Min(int.MaxValue, Math.Ceiling(Math.Min(due, deadline) - now));
                    }
                    timer.Wait(ms, wake!);
                }
            }
            void Delay(double milliseconds) { due += milliseconds / p.Speed; Sync(); }
            void Emit(Step s)
            {
                Sync();
                if (s.Kind is ActionKind.Group or ActionKind.Loop)
                {
                    for (int i = 0; i < (s.Kind == ActionKind.Loop ? s.Count : 1); i++)
                    {
                        double iterationStart = due;
                        Sync(); foreach (var child in s.Children) Emit(child);
                        if (s.Kind == ActionKind.Loop && due - iterationStart < 1) { due = iterationStart + 1; Sync(); }
                    }
                    Delay(s.Interval); return;
                }
                if (s.Kind == ActionKind.Delay) { Delay(s.Interval); return; }
                var mouse = new Stroke((int)s.Button, true);
                void Position() { if (s.Fixed || s.Kind == ActionKind.Move) output.Move(s.X, s.Y); }
                int repetitions = s.Kind == ActionKind.Click ? s.Count : 1;
                for (int i = 0; i < repetitions; i++)
                {
                    double begin = due;
                    bool delivered = true;
                    Sync(() =>
                    {
                        Position();
                        switch (s.Kind)
                        {
                            case ActionKind.Click: case ActionKind.MouseDown: delivered = Change(mouse, true); break;
                            case ActionKind.MouseUp: delivered = Change(mouse, false); break;
                            case ActionKind.Wheel: output.Scroll(s.Delta, s.Horizontal); break;
                            case ActionKind.Chord:
                            case ActionKind.KeyDown:
                                foreach (var key in s.Keys) delivered &= Change(new(key, false, s.Extended), true);
                                break;
                            case ActionKind.KeyUp: delivered = Change(new(s.Keys[0], false, s.Extended), false); break;
                        }
                    });
                    if (s.Kind is ActionKind.Click or ActionKind.Chord)
                    {
                        Delay(s.Hold);
                        Sync(() =>
                        {
                            if (s.Kind == ActionKind.Click) Change(mouse, false);
                            else foreach (int key in s.Keys.AsEnumerable().Reverse()) Change(new(key, false, s.Extended), false);
                        });
                    }
                    if (delivered) Interlocked.Increment(ref actions);
                    if (p.Module == Module.AutoClicker && p.ClickMode == ClickMode.Double)
                    {
                        Delay(35);
                        Sync(() => { delivered = Change(mouse, true); Change(mouse, false); });
                        if (delivered) Interlocked.Increment(ref actions);
                    }
                    due = Math.Max(due, begin + s.Interval / p.Speed);
                    if (repetitions > 1) due = Math.Max(due, begin + 1);
                    Sync();
                }
            }
            due = p.StartDelay; Sync();
            lock (gate) { token.ThrowIfCancellationRequested(); state = RunState.Running; started = clock.Elapsed.TotalMilliseconds; }
            due = started;
            if (p.End == EndMode.Duration) deadline = started + p.Duration;
            for (long pass = 0; p.End != EndMode.Count || pass < p.Count; pass++)
            {
                double begin = due;
                foreach (var s in p.Steps) Emit(s);
                if (due - begin < 1) { due = begin + 1; Sync(); }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Failure = e; }
        finally
        {
            lock (gate)
            {
                try { ReleaseAll(); } catch (Exception e) { Failure = e; }
                suspended.Clear(); clock.Stop(); cancel!.Dispose(); cancel = null; wake!.Dispose(); wake = null;
                state = Failure == null ? RunState.Idle : RunState.Error;
            }
        }
    }
    private bool Change(Stroke stroke, bool down)
    {
        if (down)
        {
            if (!output.Change(stroke, true)) return false;
            if (!held.Contains(stroke)) held.Add(stroke);
            return true;
        }
        else if (held.Contains(stroke))
        {
            output.Change(stroke, false); held.Remove(stroke);
            return true;
        }
        return false;
    }
    private void ReleaseAll()
    {
        Exception? failure = null;
        foreach (var s in held.AsEnumerable().Reverse().ToArray())
            try { Change(s, false); } catch (Exception e) { failure = e; }
        if (failure != null) throw failure;
    }
}

internal sealed class PrecisionWait : IDisposable
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern SafeWaitHandle CreateWaitableTimerEx(nint attributes, string? name, uint flags, uint access);
    [DllImport("kernel32.dll")]
    private static extern bool SetWaitableTimer(SafeWaitHandle handle, ref long due, int period, nint callback, nint arg, bool resume);
    private readonly EventWaitHandle timer = new(false, EventResetMode.AutoReset);
    public PrecisionWait() { timer.SafeWaitHandle = CreateWaitableTimerEx(0, null, 2, 0x1F0003); }
    public void Wait(int ms, WaitHandle wake)
    {
        long ticks = -Math.Max(1, ms) * 10000L;
        if (ms == Timeout.Infinite || timer.SafeWaitHandle.IsInvalid || !SetWaitableTimer(timer.SafeWaitHandle, ref ticks, 0, 0, 0, false))
            wake.WaitOne(ms);
        else WaitHandle.WaitAny([wake, timer]);
    }
    public void Dispose() => timer.Dispose();
}

