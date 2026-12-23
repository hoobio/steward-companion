using Steward.Core;
using Steward.Core.Diagnostics;

namespace Steward.App.Services;

public sealed partial class InstanceCoordination
{
    private const int MaxLinkLength = AddonSettingsPayload.MaxLinkLength;

    public string? Link { get; private init; }

    private static async void LogFailures(Task task, string work)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log(AppInfo.Train, ex, $"{work} failed");
        }
    }

    private static void Log(string ownTrain, Exception? exception, string message)
    {
        var logDirectory = Path.Combine(LocalData.Folder, "logs");
        using var provider = new FileLoggerProvider(logDirectory, ownTrain);
        provider.CreateLogger("Steward.App.Program").Warn(exception, message);
    }
}
