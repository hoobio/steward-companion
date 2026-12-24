using System.Text.Json;
using System.Text.Json.Serialization;

namespace Steward.Core;

public sealed record ManagedAddon(string Id, string FolderName, string? ManifestBaseUrl = null, bool AutoInstall = false, string? Name = null, IReadOnlyList<string>? Features = null, string Source = "Steward")
{
    public IReadOnlyList<string> Features { get; init; } = Features ?? [];

    public string DisplayName => Name ?? FolderName;

    public IReadOnlyList<string> Channels { get; } = AddonChannelStatus.Ordered;

    public IReadOnlyList<string> DefaultPreference { get; } = AddonChannelStatus.DefaultPreference;

    public string? IconUrl { get; init; }

    public IReadOnlyList<string>? Folders { get; init; }

    public string? Website { get; init; }

    public string? Parent { get; init; }

    public IReadOnlyList<AddonRequirement>? Requires { get; init; }

    public string? ManifestAuth { get; init; }

    public bool? ZipRelative { get; init; }

    public bool? UpdatesWhileUnreachable { get; init; }

    public string? SourceLabel { get; init; }

    public bool? CurseForge { get; init; }

    public AddonNotice? Notice { get; init; }

    public IReadOnlyList<string>? Products { get; init; }

    // A row from an older server or the cached catalogue has no products, and Steward rows auto-install, so it stays on Forever.
    public bool RunsOn(string? productCode) => Products is null
        ? ForeverLaunch.IsForever(productCode)
        : Products.Any(product => product == "*" || string.Equals(product, productCode, StringComparison.OrdinalIgnoreCase));

    public bool ManifestNeedsSession => ManifestAuth is { } auth
        ? string.Equals(auth, "session", StringComparison.OrdinalIgnoreCase)
        : Source is CurseForgeAddons.Source or AddonCatalogue.ProtectedSource;

    public bool ZipResolvesAgainstManifest => ZipRelative ?? Source != AddonCatalogue.ProtectedSource;

    public bool MayUpdateWhileUnreachable => UpdatesWhileUnreachable ?? Source == AddonCatalogue.StewardSource;

    public string DisplaySource => SourceLabel ?? (Source == AddonCatalogue.ProtectedSource ? AddonCatalogue.StewardSource : Source);

    public bool IsCurseForge => CurseForge ?? Source == CurseForgeAddons.Source;

    // Without icon_url the icon is the manifest base's icon.png, which answers only with the manifest's session cookie.
    public bool IconNeedsSession => IconUrl is null && ManifestNeedsSession;

    public Uri IconUri => IconUrl is not null
        ? new Uri(IconUrl)
        : new(new Uri(ManifestBaseUrl ?? throw new InvalidOperationException($"{Id} has no ManifestBaseUrl")), "icon.png");
}

public sealed record CatalogueAddon(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("folder_name")] string FolderName,
    [property: JsonPropertyName("manifest_base_url")] string ManifestBaseUrl,
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("source")] string? Source = null,
    [property: JsonPropertyName("auto_install")] bool? AutoInstall = null,
    [property: JsonPropertyName("features")] IReadOnlyList<string>? Features = null,
    [property: JsonPropertyName("parent")] string? Parent = null,
    [property: JsonPropertyName("icon_url")] string? IconUrl = null,
    [property: JsonPropertyName("requires"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AddonRequirement>? Requires = null,
    [property: JsonPropertyName("manifest_auth"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ManifestAuth = null,
    [property: JsonPropertyName("zip_auth"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ZipAuth = null,
    [property: JsonPropertyName("zip_relative"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? ZipRelative = null,
    [property: JsonPropertyName("updates_while_unreachable"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? UpdatesWhileUnreachable = null,
    [property: JsonPropertyName("source_label"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SourceLabel = null,
    [property: JsonPropertyName("curseforge"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? CurseForge = null,
    [property: JsonPropertyName("notice"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AddonNotice? Notice = null,
    [property: JsonPropertyName("products"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Products = null)
{
    public ManagedAddon ToManagedAddon() =>
        new(Id, FolderName, ManifestBaseUrl, AutoInstall ?? false, Name, Features, Source ?? AddonCatalogue.StewardSource)
        {
            Parent = Parent,
            IconUrl = IconUrl,
            Requires = Requires,
            ManifestAuth = ManifestAuth,
            ZipRelative = ZipRelative,
            UpdatesWhileUnreachable = UpdatesWhileUnreachable,
            SourceLabel = SourceLabel,
            CurseForge = CurseForge,
            Notice = Notice,
            Products = Products,
        };
}

public sealed record AddonNotice(
    [property: JsonPropertyName("icon"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Icon = null,
    [property: JsonPropertyName("text"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Text = null);

public sealed record ProviderAddonRecord(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("folder_name")] string FolderName,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("mod_id")] int ModId,
    [property: JsonPropertyName("version_type")] int VersionType,
    [property: JsonPropertyName("folders")] IReadOnlyList<string> Folders,
    [property: JsonPropertyName("icon_url")] string? IconUrl = null,
    [property: JsonPropertyName("website_url")] string? WebsiteUrl = null);

public sealed record CurseForgeResult(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("summary")] string? Summary,
    [property: JsonPropertyName("author")] string? Author,
    [property: JsonPropertyName("iconUrl")] string? IconUrl,
    [property: JsonPropertyName("websiteUrl")] string? WebsiteUrl,
    [property: JsonPropertyName("latestVersion")] string? LatestVersion,
    [property: JsonPropertyName("allowDistribution")] bool AllowDistribution = true);

public sealed record CurseForgeDiscover(
    [property: JsonPropertyName("popular")] IReadOnlyList<CurseForgeResult>? Popular,
    [property: JsonPropertyName("recentlyUpdated")] IReadOnlyList<CurseForgeResult>? RecentlyUpdated);

public sealed record CurseForgeSearch(
    [property: JsonPropertyName("results")] IReadOnlyList<CurseForgeResult>? Results);

public sealed record CurseForgeDeclared(
    [property: JsonPropertyName("folder")] string Folder,
    [property: JsonPropertyName("modId")] int ModId);

public sealed record CurseForgeFolderFingerprint(
    [property: JsonPropertyName("folder")] string Folder,
    [property: JsonPropertyName("fingerprint")] uint Fingerprint);

public sealed record CurseForgeMatchRequest(
    [property: JsonPropertyName("declared")] IReadOnlyList<CurseForgeDeclared> Declared,
    [property: JsonPropertyName("fingerprints")] IReadOnlyList<CurseForgeFolderFingerprint> Fingerprints);

public sealed record CurseForgeDownloadFailure(
    [property: JsonPropertyName("modId")] int ModId,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("status")] int? Status,
    [property: JsonPropertyName("error")] string Error);

public sealed record CurseForgeMatch(
    [property: JsonPropertyName("folder")] string Folder,
    [property: JsonPropertyName("modId")] int ModId,
    [property: JsonPropertyName("fileId")] long? FileId,
    [property: JsonPropertyName("folders")] IReadOnlyList<string>? Folders,
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("websiteUrl")] string? WebsiteUrl = null,
    [property: JsonPropertyName("iconUrl")] string? IconUrl = null);

public sealed record CurseForgeModFile(
    [property: JsonPropertyName("modId")] int ModId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("iconUrl")] string? IconUrl,
    [property: JsonPropertyName("websiteUrl")] string? WebsiteUrl,
    [property: JsonPropertyName("allowDistribution")] bool AllowDistribution,
    [property: JsonPropertyName("file")] AddonRelease File,
    [property: JsonPropertyName("releaseType")] int? ReleaseType,
    [property: JsonPropertyName("gameVersionTypeIds")] IReadOnlyList<int>? GameVersionTypeIds,
    [property: JsonPropertyName("author")] string? Author = null);

public sealed record CurseForgeLatestFile(
    [property: JsonPropertyName("fileId")] long FileId,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("gameVersionTypeId")] int GameVersionTypeId,
    [property: JsonPropertyName("client")] string Client,
    [property: JsonPropertyName("releaseType")] int ReleaseType);

public sealed record CurseForgeLatestFiles(
    [property: JsonPropertyName("files")] IReadOnlyList<CurseForgeLatestFile>? Files);

public sealed record AddonRelease(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("zip")] string? Zip,
    [property: JsonPropertyName("sha256")] string? Sha256,
    [property: JsonPropertyName("size")] long Size,
    [property: JsonPropertyName("released")] DateTimeOffset Released,
    [property: JsonPropertyName("notes")] IReadOnlyList<string>? Notes = null,
    [property: JsonPropertyName("folders")] IReadOnlyList<string>? Folders = null,
    [property: JsonPropertyName("website")] string? Website = null,
    [property: JsonPropertyName("distributable")] bool Distributable = true,
    [property: JsonPropertyName("changelog")] IReadOnlyList<ChangelogBlock>? Changelog = null,
    [property: JsonPropertyName("requires")] IReadOnlyList<AddonRequirement>? Requires = null)
{
    [JsonIgnore]
    public long DirectFileId { get; init; }

    [JsonIgnore]
    public bool Direct => DirectFileId > 0;

    [JsonIgnore]
    public int? TukUiProjectId { get; init; }
}

public sealed record ChangelogBlock(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("level")] int Level,
    [property: JsonPropertyName("depth")] int Depth,
    [property: JsonPropertyName("runs")] IReadOnlyList<ChangelogRun>? Runs)
{
    [JsonIgnore]
    public bool Muted { get; init; }
}

public sealed record ChangelogRun(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("href")] string? Href = null);

public sealed record AdminUser(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("username")] string? Username,
    [property: JsonPropertyName("avatar_url")] string? AvatarUrl,
    [property: JsonPropertyName("role")] string? Role,
    [property: JsonPropertyName("features")] IReadOnlyList<string>? Features = null);

public sealed record AdminGuild(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("icon_url")] string? IconUrl,
    [property: JsonPropertyName("member_count")] int MemberCount,
    [property: JsonPropertyName("nick")] string? Nick,
    [property: JsonPropertyName("features")] IReadOnlyList<string>? Features = null,
    [property: JsonPropertyName("sync_guild_names")] IReadOnlyList<string>? SyncGuildNames = null);

public sealed record AdminMe(
    [property: JsonPropertyName("user")] AdminUser User,
    [property: JsonPropertyName("guilds")] IReadOnlyList<AdminGuild> Guilds,
    [property: JsonPropertyName("addons")] IReadOnlyList<CatalogueAddon>? Addons = null,
    [property: JsonPropertyName("retired_addons")] IReadOnlyList<RetiredAddon>? RetiredAddons = null)
{
    public AdminGuild? ResolveGuild(string? guildId) =>
        Guilds.FirstOrDefault(guild => string.Equals(guild.Id, guildId, StringComparison.Ordinal))
        ?? (Guilds.Count > 0 ? Guilds[0] : null);
}

public sealed record AccessEventFrame(
    [property: JsonPropertyName("type")] string? Type);

public sealed record DesktopExchangeRequest(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("verifier")] string Verifier);

public sealed record DesktopToken(
    [property: JsonPropertyName("token")] string Token);

public sealed record SelectedGuildRequest(
    [property: JsonPropertyName("guild_id")] string GuildId);

public sealed record RestedXpHarvest(string Token, string RefreshToken, long ExpiresAt, string? Username);

public sealed record RestedXpCredentials(
    [property: JsonPropertyName("username")] string Username,
    [property: JsonPropertyName("password")] string Password,
    [property: JsonPropertyName("failed")] bool Failed = false,
    [property: JsonPropertyName("totp_secret")] string? TotpSecret = null);

public enum RestedXpSignInOutcome
{
    SignedIn,
    Cancelled,
    NeedsUser,
    Rejected,
}

public sealed record RestedXpSignInResult(
    RestedXpSignInOutcome Outcome,
    RestedXpHarvest? Harvest = null,
    RestedXpCredentials? Typed = null,
    bool Remember = false,
    RestedXpPendingSignIn? Pending = null);

public sealed record RestedXpPendingSignIn(Func<Task<RestedXpSignInResult>> RevealAsync, Action Close);

public sealed record RestedXpSessionRequest(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("refreshToken")] string RefreshToken,
    [property: JsonPropertyName("expiresAt")] long ExpiresAt);

public sealed record RestedXpAccessToken(
    [property: JsonPropertyName("accessToken")] string AccessToken,
    [property: JsonPropertyName("expiresAt")] long ExpiresAt);

public sealed record RestedXpCookie(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("refreshToken")] string RefreshToken,
    [property: JsonPropertyName("user")] Dictionary<string, string> User,
    [property: JsonPropertyName("expiresAt")] long ExpiresAt);

public sealed record RestedXpProduct(
    [property: JsonPropertyName("productName")] string ProductName,
    [property: JsonPropertyName("productImageUrl")] string? ProductImageUrl);

public sealed record RestedXpTimestamps(
    [property: JsonPropertyName("timestamps")] Dictionary<string, long> Timestamps);

public sealed record RestedXpGuide(
    [property: JsonPropertyName("guideName")] string GuideName,
    [property: JsonPropertyName("guide")] string Guide,
    [property: JsonPropertyName("bnetTag")] string? BnetTag);

public sealed record RestedXpGuideResponse(
    [property: JsonPropertyName("encryptedGuides")] RestedXpGuide[] EncryptedGuides);

public sealed record RestedXpSession(
    [property: JsonPropertyName("username")] string Username);

public sealed record RestedXpCachedGuide(
    [property: JsonPropertyName("timestamp")] long Timestamp,
    [property: JsonPropertyName("bnet_tag")] string? BnetTag);

public sealed record RestedXpGuideRecord(
    [property: JsonPropertyName("timestamp")] long Timestamp,
    [property: JsonPropertyName("written_at")] DateTimeOffset WrittenAt);

public enum AutoUpdateMode
{
    Always,
    OutOfGame,
    Never,
}

public sealed record WowInstall(
    string Root,
    string Flavour,
    string FlavourPath,
    string AddOnsPath,
    string? ProductCode,
    string? ClientVersion,
    string DisplayName,
    bool IsMissing = false);

public sealed record InstalledAddonRecord(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("channel")] string Channel,
    [property: JsonPropertyName("sha256"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Sha256,
    [property: JsonPropertyName("installed_at")] DateTimeOffset? InstalledAt = null,
    [property: JsonPropertyName("folders"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Folders = null,
    [property: JsonPropertyName("requires"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AddonRequirement>? Requires = null);

public sealed record AppState(
    [property: JsonPropertyName("channels")] Dictionary<string, string> Channels,
    [property: JsonPropertyName("installs")] Dictionary<string, InstalledAddonRecord> Installs,
    [property: JsonPropertyName("session_token")] string? EncryptedSessionToken = null,
    [property: JsonPropertyName("added_installs")] List<string> AddedInstalls = null!,
    [property: JsonPropertyName("keep_in_tray")] bool MinimizeToTray = true,
    [property: JsonPropertyName("hidden_addons")] List<string> HiddenAddons = null!,
    [property: JsonPropertyName("restedxp_session")] string? EncryptedRestedXpSession = null,
    [property: JsonPropertyName("restedxp_guides")] Dictionary<string, RestedXpGuideRecord> RestedXpGuides = null!,
    [property: JsonPropertyName("restedxp_guide_choices")] Dictionary<string, List<string>> RestedXpGuideChoices = null!,
    [property: JsonPropertyName("restedxp_guides_generation")] Dictionary<string, long> RestedXpGuidesGeneration = null!,
    [property: JsonPropertyName("guild_roster_sync")] Dictionary<string, string> GuildRosterSync = null!,
    [property: JsonPropertyName("guild_id")] string? GuildId = null,
    [property: JsonPropertyName("close_to_tray")] bool CloseToTray = false,
    [property: JsonPropertyName("curseforge_enabled")] bool CurseForgeEnabled = true,
    [property: JsonPropertyName("restedxp_enabled")] bool RestedXpEnabled = true,
    [property: JsonPropertyName("auto_update")] string AutoUpdate = "out-of-game",
    [property: JsonPropertyName("character_sync"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, CharacterPushRecord> CharacterSync = null!,
    [property: JsonPropertyName("character_sync_batches"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, CharacterSyncBatch> CharacterSyncBatches = null!,
    [property: JsonPropertyName("install_labels")] Dictionary<string, string> InstallLabels = null!,
    [property: JsonPropertyName("install_products")] Dictionary<string, string> InstallProducts = null!,
    [property: JsonPropertyName("selected_install")] string? SelectedInstall = null,
    [property: JsonPropertyName("ignored_addons")] List<string> IgnoredAddons = null!,
    [property: JsonPropertyName("restedxp_forced_guides")] Dictionary<string, List<string>> RestedXpForcedGuides = null!,
    [property: JsonPropertyName("restedxp_credentials")] string? EncryptedRestedXpCredentials = null,
    [property: JsonPropertyName("restedxp_signed_in_before")] bool RestedXpSignedInBefore = false,
    [property: JsonPropertyName("restedxp_signed_in_at")] DateTimeOffset? RestedXpSignedInAt = null)
{
    [JsonPropertyName("channel")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyChannel { get; init; }

    [JsonPropertyName("restedxp_guide_choice")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? LegacyRestedXpGuideChoice { get; init; }

    [JsonPropertyName("dismissed_banners")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, int>? DismissedBanners { get; init; }

    [JsonPropertyName("app_update_check")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AppUpdateCheck? AppUpdateCheck { get; init; }

    [JsonPropertyName("provider_addons")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, List<ProviderAddonRecord>> ProviderAddons { get; init; } = null!;

    [JsonPropertyName("journey_uploads")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, JourneyUploadRecord> JourneyUploads { get; init; } = null!;

    [JsonPropertyName("missing_since")]
    public Dictionary<string, DateTimeOffset> MissingSince { get; init; } = null!;

    [JsonPropertyName("person_avatars")]
    public Dictionary<string, Dictionary<string, string>> PersonAvatars { get; init; } = null!;

    [JsonPropertyName("kept_local_addons")]
    public List<string> KeptLocalAddons { get; init; } = null!;

    [JsonPropertyName("offered_sub_addons")]
    public List<string> OfferedSubAddons { get; init; } = null!;

    [JsonPropertyName("addon_catalogue")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CatalogueAddon>? AddonCatalogue { get; init; }

    [JsonPropertyName("product_overrides")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProductOverride>? ProductOverrides { get; init; }

    [JsonPropertyName("lost_access")]
    public Dictionary<string, LostAccessAddon> LostAccess { get; init; } = null!;

    [JsonPropertyName("retired_addons")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RetiredAddon>? RetiredAddons { get; init; }

    [JsonPropertyName("declined_retired_addons")]
    public List<string> DeclinedRetiredAddons { get; init; } = null!;

    [JsonPropertyName("forever_selection_moved")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ForeverSelectionMoved { get; init; }
}

public sealed record AppUpdateCheck(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("update_available")] bool UpdateAvailable,
    [property: JsonPropertyName("checked_at")] DateTimeOffset CheckedAt);

public sealed record CharacterSyncState(
    [property: JsonPropertyName("character_sync")] Dictionary<string, CharacterPushRecord> CharacterSync,
    [property: JsonPropertyName("character_sync_batches")] Dictionary<string, CharacterSyncBatch> CharacterSyncBatches);

public sealed record ProviderAddonsState(
    [property: JsonPropertyName("provider_addons")] Dictionary<string, List<ProviderAddonRecord>> ProviderAddons);

[JsonSerializable(typeof(AccessEventFrame))]
[JsonSerializable(typeof(AddonRelease))]
[JsonSerializable(typeof(AdminMe))]
[JsonSerializable(typeof(AdminUser))]
[JsonSerializable(typeof(AppState))]
[JsonSerializable(typeof(Banner))]
[JsonSerializable(typeof(IReadOnlyList<CatalogueAddon>))]
[JsonSerializable(typeof(ChangelogBlock))]
[JsonSerializable(typeof(CharacterPushRecord))]
[JsonSerializable(typeof(CharacterSyncRequest))]
[JsonSerializable(typeof(GuildInvite))]
[JsonSerializable(typeof(CharacterSyncResponse))]
[JsonSerializable(typeof(CharacterSyncState))]
[JsonSerializable(typeof(ProviderAddonsState))]
[JsonSerializable(typeof(JourneyUploadsState))]
[JsonSerializable(typeof(JourneyUploadResponse))]
[JsonSerializable(typeof(CurseForgeDiscover))]
[JsonSerializable(typeof(CurseForgeDownloadFailure))]
[JsonSerializable(typeof(CurseForgeMatch[]))]
[JsonSerializable(typeof(CurseForgeMatchRequest))]
[JsonSerializable(typeof(CurseForgeModFile))]
[JsonSerializable(typeof(CurseForgeLatestFiles))]
[JsonSerializable(typeof(CurseForgeSearch))]
[JsonSerializable(typeof(DesktopExchangeRequest))]
[JsonSerializable(typeof(DesktopToken))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(RestedXpCachedGuide))]
[JsonSerializable(typeof(RestedXpCookie))]
[JsonSerializable(typeof(RestedXpCredentials))]
[JsonSerializable(typeof(RestedXpGuideResponse))]
[JsonSerializable(typeof(RestedXpAccessToken))]
[JsonSerializable(typeof(RestedXpProduct[]))]
[JsonSerializable(typeof(RestedXpSession))]
[JsonSerializable(typeof(RestedXpSessionRequest))]
[JsonSerializable(typeof(RestedXpTimestamps))]
[JsonSerializable(typeof(SelectedGuildRequest))]
[JsonSerializable(typeof(SettingsSchema))]
[JsonSerializable(typeof(TukUiAddon[]))]
public sealed partial class CompanionJsonContext : JsonSerializerContext;
