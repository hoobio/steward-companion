using System.Collections.Concurrent;

using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;

using FluentAvalonia.UI.Controls;

using Microsoft.Extensions.Hosting;

using Steward.App.Services;
using Steward.Desktop.Services;
using Steward.Desktop.Styles;

[assembly: AssemblyFixture(typeof(Steward.Desktop.Tests.AvaloniaSession))]
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Steward.Desktop.Tests;

public sealed class AvaloniaSession : IDisposable
{
    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(AvaloniaSession));
    private readonly string _root = Directory.CreateTempSubdirectory("steward-desktop-tests-").FullName;

    public AvaloniaSession()
    {
        ManifestIcon.Http = new HttpClient(new OfflineHandler(Requests));
        ManifestIcon.CacheFolder = Path.Combine(_root, "icons");
    }

    public ConcurrentQueue<Uri> Requests { get; } = new();

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UseSkia()
            .UseStewardFonts()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
        var headless = builder.WindowingSubsystemInitializer!;
        return builder.UseWindowingSubsystem(
            () =>
            {
                // Each test resets Avalonia's UI dispatcher, and the first thread to touch Dispatcher.UIThread after that owns it, so a late post from a thread-pool thread can take it from the session thread.
                if (!Dispatcher.UIThread.CheckAccess())
                {
                    throw new UiThreadTakenException();
                }

                headless();
            },
            builder.WindowingSubsystemName ?? "Headless");
    }

    public IHost NewHost(AvaloniaPlatform? platform = null) =>
        App.BuildHost(platform ?? new AvaloniaPlatform(), NewFolder(), () => new OfflineHandler(Requests));

    public IHost NewHost(Func<HttpMessageHandler> handler, string? dataFolder = null) => App.BuildHost(new AvaloniaPlatform(), dataFolder ?? NewFolder(), handler);

    public string NewFolder() => Directory.CreateDirectory(Path.Combine(_root, Guid.NewGuid().ToString("N"))).FullName;

    public T Run<T>(Func<T> action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return _session.Dispatch(action, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
            }
            catch (UiThreadTakenException) when (attempt < 5)
            {
            }
        }
    }

    public void Run(Action action) => Run(() =>
    {
        action();
        return 0;
    });

    public static void WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Yield();
        }

        Assert.True(condition());
    }

    public static void CloseDialog(FAContentDialog dialog, Task shown)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(shown);

        dialog.Hide();
        WaitFor(() => shown.IsCompleted);
    }

    public void Dispose()
    {
        _session.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private sealed class UiThreadTakenException() : InvalidOperationException("Another thread took the Avalonia UI dispatcher before the test session could set up");
}
