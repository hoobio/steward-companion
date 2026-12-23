using Steward.Core.Diagnostics;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Steward.Core;

public static class GuildRosterSync
{
    public static bool WriteIfChanged(WowInstall install, SyncPayload payload, AppStateStore stateStore, bool force = false, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(install);
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(stateStore);
        logger ??= NullLogger.Instance;

        if (install.IsMissing || !ForeverLaunch.IsForever(install.ProductCode))
        {
            return false;
        }

        var fingerprint = StewardSyncFile.Fingerprint(payload);
        var avatarIndex = stateStore.Load().PersonAvatars.GetValueOrDefault(install.FlavourPath);
        if (!force
            && StewardSyncFile.ReadFingerprint(install.AddOnsPath) == fingerprint
            && (payload.Avatar is null || File.Exists(StewardSyncFile.AvatarPathFor(install.AddOnsPath)))
            && !PersonAvatars.HasPendingWrite(install.AddOnsPath, payload, avatarIndex))
        {
            logger.Info($"StewardSync.lua skipped, unchanged for {install.FlavourPath}");
            return false;
        }

        try
        {
            StewardSyncFile.Write(install.AddOnsPath, payload, fingerprint, avatarIndex);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            logger.Warn(ex, $"StewardSync.lua write failed for {install.FlavourPath}");
            return false;
        }

        stateStore.Update(current =>
        {
            PersonAvatars.Record(current, install, payload);
            current.GuildRosterSync[install.FlavourPath] = fingerprint;
            return current;
        });
        logger.Info($"StewardSync.lua written for {install.FlavourPath}");
        return true;
    }
}
