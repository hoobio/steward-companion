using System.Runtime.CompilerServices;

using Microsoft.Extensions.Logging;

namespace Steward.Core.Tests;

internal static class AppStateStoreTestDefaults
{
    // Most tests read the files or delete their folder straight after Save, which the background writer would race.
    [ModuleInitializer]
    internal static void FlushOnSave() => AppStateStore.FlushesOnSaveByDefault = true;
}

public sealed class AppStateStoreWriterTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("steward-state-writer-").FullName;

    private string StatePath => Path.Combine(_root, "state.json");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private AppStateStore NewStore(Action? onWarning = null) =>
        new(["steward"], StatePath, new WarningHook(onWarning ?? (() => { }))) { FlushesOnSave = false };

    private string BlockWritesTo(string fileName) =>
        Directory.CreateDirectory(Path.Combine(_root, fileName + ".tmp")).FullName;

    private string? GuildIdOnDisk()
    {
        using var reader = new AppStateStore(["steward"], StatePath);
        return reader.Load().GuildId;
    }

    [Fact]
    public void Save_WhileTheDiskRefusesWrites_ReturnsAndTheLatestStateWins()
    {
        using var store = NewStore();
        var block = BlockWritesTo("state.json");

        store.Save(store.Load() with { GuildId = "first" });
        store.Save(store.Load() with { GuildId = "second" });

        Assert.Equal("second", store.Load().GuildId);
        Assert.False(File.Exists(StatePath));

        Directory.Delete(block);
        store.Flush();

        Assert.Equal("second", GuildIdOnDisk());
    }

    [Fact]
    public void Save_RetriesAFailedWrite_WithoutAnotherSave()
    {
        var block = BlockWritesTo("state.json");
        var warnings = 0;
        using var store = NewStore(() =>
        {
            warnings++;
            Directory.Delete(block);
        });

        store.Save(store.Load() with { GuildId = "kept" });
        store.Flush();

        Assert.Equal(1, warnings);
        Assert.Equal("kept", GuildIdOnDisk());
    }

    [Fact]
    public void Save_WhileASideFileIsBlocked_StillWritesTheOthers()
    {
        var block = BlockWritesTo("character_sync.json");
        string? written = null;
        using var store = NewStore(() =>
        {
            written = File.Exists(StatePath) ? File.ReadAllText(StatePath) : "";
            Directory.Delete(block);
        });

        store.Save(store.Load() with { GuildId = "kept" });
        store.Flush();

        Assert.Contains("kept", written, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_root, "character_sync.json")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Save_WhileASideFileIsBlocked_KeepsTheLegacyDataInStateUntilItsOwnFileExists(bool sideFileExists)
    {
        File.WriteAllText(StatePath, """{"channels":{},"installs":{},"provider_addons":{"wow":[{"id":"curseforge-1-2","folder_name":"Atlas","name":"Atlas","source":"CurseForge","mod_id":1,"version_type":2,"folders":["Atlas"]}]}}""");
        var sidePath = Path.Combine(_root, "provider_addons.json");
        if (sideFileExists)
        {
            File.WriteAllText(sidePath, """{"provider_addons":{}}""");
        }

        var block = BlockWritesTo("provider_addons.json");
        string? written = null;
        using var store = NewStore(() =>
        {
            written = File.ReadAllText(StatePath);
            Directory.Delete(block);
        });

        store.Save(store.Load() with { GuildId = "kept" });
        store.Flush();

        Assert.NotNull(written);
        Assert.Equal(!sideFileExists, written.Contains("curseforge-1-2", StringComparison.Ordinal));
        Assert.Equal("kept", GuildIdOnDisk());
        Assert.Equal(!sideFileExists, File.ReadAllText(sidePath).Contains("curseforge-1-2", StringComparison.Ordinal));
        Assert.DoesNotContain("curseforge-1-2", File.ReadAllText(StatePath), StringComparison.Ordinal);
    }

    [Fact]
    public void Flush_PastItsTimeout_ReturnsWithTheWriteStillPending()
    {
        using var store = NewStore();
        var block = BlockWritesTo("state.json");
        store.Save(store.Load() with { GuildId = "late" });

        store.Flush(TimeSpan.Zero);
        Assert.False(File.Exists(StatePath));

        Directory.Delete(block);
        store.Flush();
        Assert.Equal("late", GuildIdOnDisk());
    }

    [Fact]
    public void Save_WritesOnlyTheFilesWhoseContentChanged()
    {
        var warnings = 0;
        using var store = NewStore(() => warnings++);
        store.Save(store.Load());
        store.Flush();
        BlockWritesTo("character_sync.json");
        BlockWritesTo("provider_addons.json");
        BlockWritesTo("journey_uploads.json");

        store.Save(store.Load() with { GuildId = "changed" });
        store.Flush();

        Assert.Equal(0, warnings);
        Assert.Equal("changed", GuildIdOnDisk());
    }

    [Fact]
    public void Save_RewritesAnUnchangedFile_ThatAnotherProcessTouched()
    {
        using var store = NewStore();
        var state = store.Load() with { GuildId = "ours" };
        store.Save(state);
        store.Flush();
        File.WriteAllText(StatePath, """{"channels":{},"installs":{},"guild_id":"another"}""");

        store.Save(state);
        store.Flush();

        Assert.Equal("ours", GuildIdOnDisk());
    }

    [Fact]
    public void Load_AfterAFlushedSave_StillPicksUpAnExternalChange()
    {
        using var store = NewStore();
        store.Save(store.Load() with { GuildId = "ours" });
        store.Flush();
        Assert.Equal("ours", store.Load().GuildId);

        File.WriteAllText(StatePath, """{"channels":{},"installs":{},"guild_id":"another"}""");

        Assert.Equal("another", store.Load().GuildId);
    }

    [Fact]
    public void Load_AfterSave_DoesNotProbeTheAddonFoldersAgain()
    {
        using var store = NewStore();
        var addOns = Path.Combine(_root, "wow", "Interface", "AddOns");
        var state = store.Load();
        state.ProviderAddons[Path.Combine(_root, "wow")] = [new ProviderAddonRecord("curseforge-1-2", "Atlas_Options", "Atlas", "CurseForge", 1, 2, ["Atlas_Options", "Atlas"])];
        Directory.CreateDirectory(Path.Combine(addOns, "Atlas"));
        File.WriteAllText(Path.Combine(addOns, "Atlas", "Atlas.toc"), "## Title: Atlas\n");

        store.Save(state);
        store.Flush();

        Assert.Equal("Atlas_Options", store.Load().ProviderAddons[Path.Combine(_root, "wow")][0].FolderName);
    }

    [Fact]
    public void Save_KeepsItsOwnCopy_OfNestedCollections()
    {
        using var store = NewStore();
        var state = store.Load();
        state.RestedXpForcedGuides["wow"] = ["guide"];
        state.PersonAvatars["wow"] = new Dictionary<string, string> { ["1"] = "a" };
        store.Save(state);

        state.RestedXpForcedGuides["wow"].Clear();
        state.PersonAvatars["wow"].Clear();
        store.Load().RestedXpForcedGuides["wow"].Clear();

        Assert.Equal(["guide"], store.Load().RestedXpForcedGuides["wow"]);
        Assert.Equal("a", store.Load().PersonAvatars["wow"]["1"]);
    }

    [Fact]
    public void Update_FromManyThreads_LosesNoChange()
    {
        using var store = NewStore();

        Parallel.For(0, 200, i => store.Update(state =>
        {
            state.HiddenAddons.Add($"addon-{i}");
            return state;
        }));

        Assert.Equal(200, store.Load().HiddenAddons.Count);
    }

    [Fact]
    public void Dispose_WritesWhatIsPending_AndALaterSaveStillReachesTheDisk()
    {
        var store = NewStore();
        store.Save(store.Load() with { GuildId = "pending" });
        store.Dispose();
        Assert.Equal("pending", GuildIdOnDisk());

        store.Save(store.Load() with { GuildId = "late" });
        Assert.Equal("late", GuildIdOnDisk());
    }

    private sealed class WarningHook(Action onWarning) : ILogger<AppStateStore>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => onWarning();
    }
}
