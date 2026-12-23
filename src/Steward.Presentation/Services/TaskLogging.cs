using Microsoft.Extensions.Logging;

using Steward.Core.Diagnostics;

namespace Steward.App.Services;

internal static class TaskLogging
{
    public static async void LogFailures(this Task task, ILogger? logger, string work)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (ex.InnerException is not TimeoutException)
        {
        }
        catch (Exception ex)
        {
            logger?.Warn(ex, $"{work} failed");
        }
    }
}
