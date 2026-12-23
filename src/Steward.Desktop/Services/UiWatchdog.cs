using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;

using Microsoft.Extensions.Logging;

using Steward.App;
using Steward.Core;
using Steward.Core.Diagnostics;

namespace Steward.Desktop.Services;

public sealed class UiWatchdog(Window window, AppStateStore stateStore, ILogger logger)
{
    public const string RestartAfterArgument = "--restart-after=";
    private static readonly TimeSpan VisibleInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan HiddenInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RenderProbeInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WaitStep = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StallThreshold = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StallLogInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RestartThreshold = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan FlushLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RelaunchGuard = TimeSpan.FromMinutes(5);

    private static readonly ManualResetEventSlim UiAlive = new();
    private static readonly ManualResetEventSlim RenderAlive = new();

    private volatile bool _visible = true;
    private long? _lastStallLog;
    private int _unloggedStalls;
    private TimeSpan _longestUnlogged;

    public static int? RestartedFrom(string[] args) =>
        args.FirstOrDefault(arg => arg.StartsWith(RestartAfterArgument, StringComparison.Ordinal)) is { } arg
        && int.TryParse(arg[RestartAfterArgument.Length..], out var pid) ? pid : null;

    public static void WaitForPreviousInstance(string[] args)
    {
        if (RestartedFrom(args) is not { } pid)
        {
            return;
        }

        try
        {
            using var previous = Process.GetProcessById(pid);
            previous.WaitForExit(TimeSpan.FromSeconds(15));
        }
        catch (ArgumentException)
        {
        }
    }

    public void Start() => new Thread(Run) { IsBackground = true, Name = "UI watchdog" }.Start();

    private void Run()
    {
        var sinceRenderProbe = RenderProbeInterval;
        while (true)
        {
            var probeRender = sinceRenderProbe >= RenderProbeInterval;
            UiAlive.Reset();
            RenderAlive.Reset();
            Dispatcher.UIThread.Post(() => Beat(probeRender));
            if (!WaitFor(UiAlive, "UI thread") || (probeRender && !WaitFor(RenderAlive, "render thread")))
            {
                return;
            }

            var interval = _visible ? VisibleInterval : HiddenInterval;
            sinceRenderProbe = probeRender ? interval : sinceRenderProbe + interval;
            Thread.Sleep(interval);
        }
    }

    private bool WaitFor(ManualResetEventSlim alive, string thread)
    {
        var stalled = TimeSpan.Zero;
        while (true)
        {
            var started = Stopwatch.GetTimestamp();
            var answered = alive.Wait(WaitStep);
            var waited = Stopwatch.GetElapsedTime(started);
            // A wait far over its step spans a system sleep, not a stall.
            stalled += waited < WaitStep * 2 ? waited : WaitStep;
            if (answered)
            {
                ReportStall(thread, stalled);
                return true;
            }

            if (stalled >= RestartThreshold && !Debugger.IsAttached)
            {
                Restart(thread, stalled);
                return false;
            }
        }
    }

    private void Beat(bool probeRender)
    {
        _visible = window.IsVisible;
        UiAlive.Set();
        if (!probeRender)
        {
            return;
        }

        if (ElementComposition.GetElementVisual(window)?.Compositor is { } compositor)
        {
            _ = ProbeRenderThreadAsync(compositor);
        }
        else
        {
            RenderAlive.Set();
        }
    }

    // The GPU interop job runs on the render thread only once its graphics context is valid, so its completion shows both threads are alive.
    private static async Task ProbeRenderThreadAsync(Compositor compositor)
    {
        await compositor.TryGetCompositionGpuInterop();
        RenderAlive.Set();
    }

    private void ReportStall(string thread, TimeSpan stalled)
    {
        if (stalled <= StallThreshold)
        {
            return;
        }

        if (_lastStallLog is { } last && Stopwatch.GetElapsedTime(last) < StallLogInterval)
        {
            _unloggedStalls++;
            _longestUnlogged = stalled > _longestUnlogged ? stalled : _longestUnlogged;
            return;
        }

        var earlier = _unloggedStalls > 0 ? $"; {_unloggedStalls} more since the last report, the longest {_longestUnlogged.TotalSeconds:0.0}s" : "";
        logger.Warn(null, $"The {thread} did not respond for {stalled.TotalSeconds:0.0}s{earlier}");
        _lastStallLog = Stopwatch.GetTimestamp();
        _unloggedStalls = 0;
        _longestUnlogged = TimeSpan.Zero;
    }

    private void Restart(string thread, TimeSpan stalled)
    {
        var restarted = RestartedFrom(Environment.GetCommandLineArgs()) is not null
            && DateTime.Now - Process.GetCurrentProcess().StartTime < RelaunchGuard;
        if (restarted)
        {
            logger.Warn(null, $"The {thread} stopped responding again within {RelaunchGuard.TotalMinutes:0} minutes of a restart; not restarting again");
            return;
        }

        var mode = _visible ? StartupRegistration.NoActivateArgument : StartupRegistration.TrayArgument;
        logger.Err(null, $"The {thread} did not respond for {stalled.TotalSeconds:0}s; restarting with {mode}");
        FlushState();
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { mode, $"{RestartAfterArgument}{Environment.ProcessId}" } });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            logger.Warn(e, "Could not start a new Steward process; not restarting");
            return;
        }

        Process.GetCurrentProcess().Kill();
    }

    // The stalled thread can hold the state lock, so the flush gets a thread of its own and a time limit.
    private void FlushState()
    {
        var flush = new Thread(() =>
        {
            try
            {
                stateStore.Flush();
            }
            catch (Exception e)
            {
                logger.Err(e, "Could not save the pending state before the restart");
            }
        })
        { IsBackground = true, Name = "State flush" };
        flush.Start();
        if (!flush.Join(FlushLimit))
        {
            logger.Warn(null, $"Saving the pending state took over {FlushLimit.TotalSeconds:0}s; restarting without it");
        }
    }
}
