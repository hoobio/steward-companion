using Microsoft.Extensions.Logging.Abstractions;

namespace Steward.Core.Tests;

public sealed class AddOnsFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("steward-addons-").FullName;

    private string AddOns => Path.Combine(_root, "Interface", "AddOns");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static FileRetry Retry(Action? onPause = null) => new(FileRetry.InstallBudget, _ => onPause?.Invoke());

    private static void Write(string folder, params (string File, string Text)[] files)
    {
        foreach (var (file, text) in files)
        {
            var path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
    }

    private void Swap(FileRetry retry, params (string File, string Text)[] files)
    {
        using var staging = AddOnsStaging.Create(AddOns);
        Write(Path.Combine(staging.Incoming, "Questie"), files);
        AddOnsFolder.Swap(AddOns, staging, ["Questie"], retry, NullLogger.Instance);
    }

    private string Read(string file) => File.ReadAllText(Path.Combine(AddOns, "Questie", file));

    private static FileStream Hold(string file, FileShare share = FileShare.None) => new(file, FileMode.Open, FileAccess.Read, share);

    private static void NeedsWindowsLocks() => Assert.SkipUnless(OperatingSystem.IsWindows(), "An open file blocks a rename or delete only on Windows");

    [Fact]
    public void Swap_FolderFreedDuringTheRetries_IsReplacedWhole()
    {
        NeedsWindowsLocks();
        Write(Path.Combine(AddOns, "Questie"), ("Questie.toc", "1"), ("stale.lua", "1"));
        var held = Hold(Path.Combine(AddOns, "Questie", "stale.lua"));

        Swap(Retry(held.Dispose), ("Questie.toc", "2"));

        Assert.Equal("2", Read("Questie.toc"));
        Assert.False(File.Exists(Path.Combine(AddOns, "Questie", "stale.lua")));
    }

    [Fact]
    public void Swap_OldFileHeldThroughout_ReplacesTheRestInPlaceAndSucceeds()
    {
        NeedsWindowsLocks();
        Write(Path.Combine(AddOns, "Questie"), ("Questie.toc", "1"), ("Core.lua", "1"), ("stale.lua", "1"), ("Old/old.lua", "1"));
        File.SetAttributes(Path.Combine(AddOns, "Questie", "Core.lua"), FileAttributes.ReadOnly);
        using var held = Hold(Path.Combine(AddOns, "Questie", "stale.lua"));

        Swap(Retry(), ("Questie.toc", "2"), ("Core.lua", "2"), ("New/new.lua", "2"));

        Assert.Equal(["2", "2", "2"], new[] { Read("Questie.toc"), Read("Core.lua"), Read("New/new.lua") });
        Assert.False(Directory.Exists(Path.Combine(AddOns, "Questie", "Old")));
    }

    [Fact]
    public void Swap_ShippedFileHeldThroughout_FailsAndKeepsTheOldTocSoTheUpdateIsStillOffered()
    {
        NeedsWindowsLocks();
        Write(Path.Combine(AddOns, "Questie"), ("Questie.toc", "1"), ("Core.lua", "1"), ("Other.lua", "1"));
        using var held = Hold(Path.Combine(AddOns, "Questie", "Core.lua"));

        var error = Assert.Throws<IOException>(() => Swap(Retry(), ("Questie.toc", "2"), ("Core.lua", "2"), ("Other.lua", "2")));

        Assert.Contains("Core.lua", error.Message, StringComparison.Ordinal);
        Assert.Equal("1", Read("Questie.toc"));
        Assert.Equal("2", Read("Other.lua"));
    }

    [Fact]
    public void Swap_HeldFileThatDidNotChange_Succeeds()
    {
        NeedsWindowsLocks();
        Write(Path.Combine(AddOns, "Questie"), ("Questie.toc", "1"), ("Font.ttf", "same"));
        using var held = Hold(Path.Combine(AddOns, "Questie", "Font.ttf"), FileShare.Read);

        Swap(Retry(), ("Questie.toc", "2"), ("Font.ttf", "same"));

        Assert.Equal("2", Read("Questie.toc"));
    }

    private string Removed => Path.Combine(_root, "Removed addons");

    private string FailSwapWhileAScannerHoldsAPlacedFile(int releaseAfterPauses)
    {
        Write(Path.Combine(AddOns, "Questie"), ("Questie.toc", "1"), ("Core.lua", "1"));
        var placed = Path.Combine(AddOns, "Questie", "Other.lua");
        FileStream? scanner = null;
        var pauses = 0;
        var retry = Retry(() =>
        {
            scanner ??= File.Exists(placed) ? Hold(placed) : null;
            if (scanner is not null && ++pauses == releaseAfterPauses)
            {
                scanner.Dispose();
            }
        });
        using var staging = AddOnsStaging.Create(AddOns, Removed);
        var staged = Path.Combine(staging.Incoming, "Questie");
        Write(staged, ("Questie.toc", "2"), ("Core.lua", "2"), ("Other.lua", "2"));
        using (Hold(Path.Combine(staged, "Core.lua")))
        {
            Assert.Contains("Core.lua", Assert.Throws<IOException>(() => AddOnsFolder.Swap(AddOns, staging, ["Questie"], retry, NullLogger.Instance)).Message, StringComparison.Ordinal);
        }

        Assert.NotNull(scanner);
        scanner.Dispose();
        return Path.GetDirectoryName(staging.Incoming)!;
    }

    [Fact]
    public void Swap_PlacedFileHeldForAWhile_StillPutsTheOldFolderBack()
    {
        NeedsWindowsLocks();

        FailSwapWhileAScannerHoldsAPlacedFile(releaseAfterPauses: 7);

        Assert.Equal(["1", "1"], new[] { Read("Questie.toc"), Read("Core.lua") });
        Assert.False(File.Exists(Path.Combine(AddOns, "Questie", "Other.lua")));
        Assert.False(Directory.Exists(Removed));
    }

    [Fact]
    public void Swap_OldFolderCannotBePutBack_MovesItToTheRemovedAddons()
    {
        NeedsWindowsLocks();

        FailSwapWhileAScannerHoldsAPlacedFile(releaseAfterPauses: int.MaxValue);

        Assert.Equal("1", File.ReadAllText(Path.Combine(Assert.Single(Directory.GetDirectories(Removed)), "Questie", "Core.lua")));
    }

    [Fact]
    public void Swap_OldFolderCannotBePutBackOrMoved_StaysInStagingUntilItCanBeMoved()
    {
        NeedsWindowsLocks();
        File.WriteAllText(Removed, "not a folder");

        var root = FailSwapWhileAScannerHoldsAPlacedFile(releaseAfterPauses: int.MaxValue);

        var old = Path.Combine(root, "old", "Questie", "Core.lua");
        Assert.Equal("1", File.ReadAllText(old));
        void CreateLater()
        {
            Directory.SetLastWriteTimeUtc(root, DateTime.UtcNow - AddOnsStaging.StaleAfter - TimeSpan.FromMinutes(1));
            using var staging = AddOnsStaging.Create(AddOns, Removed);
        }

        CreateLater();
        Assert.Equal("1", File.ReadAllText(old));

        File.Delete(Removed);
        CreateLater();
        Assert.False(Directory.Exists(root));
        Assert.Equal("1", File.ReadAllText(Path.Combine(Assert.Single(Directory.GetDirectories(Removed)), "Questie", "Core.lua")));
    }

    [Fact]
    public void Swap_ListedNameDiffersOnlyInCase_KeepsTheShippedFolder()
    {
        using (var staging = AddOnsStaging.Create(AddOns, Removed))
        {
            Write(Path.Combine(staging.Incoming, "Questie"), ("Questie.toc", "2"));
            AddOnsFolder.Swap(AddOns, staging, ["questie"], Retry(), NullLogger.Instance);
        }

        Assert.Equal("2", Read("Questie.toc"));
    }

    [Fact]
    public void Overlay_NestedJunction_IsReplacedByARealFolderAndItsTargetSurvives()
    {
        var repo = Path.Combine(_root, "repo");
        Write(repo, ("lib.lua", "mine"));
        Write(Path.Combine(AddOns, "Questie"), ("Questie.toc", "1"));
        AddonUpdaterTests.Junction(Path.Combine(AddOns, "Questie", "Libs"), repo);
        var staged = Path.Combine(_root, "staged");
        Write(staged, ("Questie.toc", "2"), ("Libs/lib.lua", "2"));

        AddOnsFolder.Overlay(staged, Path.Combine(AddOns, "Questie"), Retry(), NullLogger.Instance);

        Assert.Equal("mine", File.ReadAllText(Path.Combine(repo, "lib.lua")));
        Assert.Equal("2", Read("Libs/lib.lua"));
        Assert.False(AddonUpdater.IsLink(Path.Combine(AddOns, "Questie", "Libs")));
    }

    [Fact]
    public void Swap_LinkedAddon_ReplacesTheLinkAndLeavesItsTarget()
    {
        var repo = Path.Combine(_root, "repo");
        Write(repo, ("Questie.toc", "mine"));
        Directory.CreateDirectory(AddOns);
        AddonUpdaterTests.Junction(Path.Combine(AddOns, "Questie"), repo);

        Assert.Throws<IOException>(() => AddOnsFolder.Overlay(repo, Path.Combine(AddOns, "Questie"), Retry(), NullLogger.Instance));
        Swap(Retry(), ("Questie.toc", "2"));

        Assert.Equal("mine", File.ReadAllText(Path.Combine(repo, "Questie.toc")));
        Assert.Equal("2", Read("Questie.toc"));
    }

    [Fact]
    public void Swap_OverALinkThatFails_PutsTheLinkBackAndLeavesItsTarget()
    {
        NeedsWindowsLocks();
        var repo = Path.Combine(_root, "repo");
        Write(repo, ("Questie.toc", "mine"), ("Core.lua", "mine"));
        Directory.CreateDirectory(AddOns);
        var link = Path.Combine(AddOns, "Questie");
        AddonUpdaterTests.Junction(link, repo);
        using (var staging = AddOnsStaging.Create(AddOns, Removed))
        {
            var staged = Path.Combine(staging.Incoming, "Questie");
            Write(staged, ("Questie.toc", "2"), ("Core.lua", "2"), ("Other.lua", "2"));
            using var held = Hold(Path.Combine(staged, "Core.lua"));

            Assert.Throws<IOException>(() => AddOnsFolder.Swap(AddOns, staging, ["Questie"], Retry(), NullLogger.Instance));
        }

        Assert.True(AddonUpdater.IsLink(link));
        Assert.Equal(["Core.lua", "Questie.toc"], Directory.GetFiles(repo).Select(Path.GetFileName).Order());
        Assert.Equal(["mine", "mine"], new[] { Read("Questie.toc"), Read("Core.lua") });
    }

    [Fact]
    public void Uninstall_FileHeldThroughout_DeletesTheTocAndEverythingElse()
    {
        NeedsWindowsLocks();
        Write(Path.Combine(AddOns, "Questie"), ("Questie.toc", "1"), ("Core.lua", "1"), ("held.ttf", "1"));
        using var held = Hold(Path.Combine(AddOns, "Questie", "held.ttf"));

        AddOnsFolder.Uninstall(AddOns, ["Questie"], Retry(), NullLogger.Instance);

        Assert.Equal(["held.ttf"], Directory.GetFiles(Path.Combine(AddOns, "Questie")).Select(Path.GetFileName));
    }

    [Fact]
    public void Uninstall_TocHeldThroughout_FailsAndLeavesTheAddonWhole()
    {
        NeedsWindowsLocks();
        Write(Path.Combine(AddOns, "Questie"), ("Questie.toc", "1"), ("Core.lua", "1"));
        using var held = Hold(Path.Combine(AddOns, "Questie", "Questie.toc"));

        Assert.Throws<IOException>(() => AddOnsFolder.Uninstall(AddOns, ["Questie"], Retry(), NullLogger.Instance));

        Assert.True(File.Exists(Path.Combine(AddOns, "Questie", "Core.lua")));
    }

    [Fact]
    public void Staging_DeletesOnlyStaleLeftoversAndNeverThroughALink()
    {
        var parent = AddOnsStaging.ParentFor(AddOns);
        var repo = Path.Combine(_root, "repo");
        Write(repo, ("lib.lua", "mine"));
        Write(Path.Combine(parent, "stale", "old", "Questie"), ("Questie.toc", "1"));
        AddonUpdaterTests.Junction(Path.Combine(parent, "stale", "old", "Questie", "Libs"), repo);
        Write(Path.Combine(parent, "fresh", "new"), ("Questie.toc", "1"));
        Directory.SetLastWriteTimeUtc(Path.Combine(parent, "stale"), DateTime.UtcNow - AddOnsStaging.StaleAfter - TimeSpan.FromMinutes(1));

        using (AddOnsStaging.Create(AddOns))
        {
        }

        Assert.Equal(["fresh"], Directory.GetDirectories(parent).Select(Path.GetFileName));
        Assert.True(File.Exists(Path.Combine(repo, "lib.lua")));
    }

    [Fact]
    public void WriteLock_IsSharedByALinkAndItsTargetOnly()
    {
        Directory.CreateDirectory(AddOns);
        var link = Path.Combine(_root, "Linked");
        AddonUpdaterTests.Junction(link, AddOns);

        lock (AddOnsFolder.WriteLock(link + Path.DirectorySeparatorChar))
        {
            Assert.True(AddOnsFolder.WriteLock(AddOns).IsHeldByCurrentThread);
            Assert.False(AddOnsFolder.WriteLock(Path.Combine(_root, "Other")).IsHeldByCurrentThread);
        }
    }

    [Fact]
    public void Replace_ReadOnlyTarget_IsOverwrittenWithoutATempFileLeft()
    {
        Write(_root, ("StewardSync.lua", "1"));
        var target = Path.Combine(_root, "StewardSync.lua");
        File.SetAttributes(target, FileAttributes.ReadOnly);

        Retry().Replace(target, "2"u8.ToArray());

        Assert.Equal("2", File.ReadAllText(target));
        Assert.False(File.Exists(target + ".tmp"));
    }

    [Fact]
    public void Replace_TargetHeldAgainstRenames_IsWrittenInPlace()
    {
        NeedsWindowsLocks();
        Write(_root, ("StewardSync.lua", "1"));
        var target = Path.Combine(_root, "StewardSync.lua");
        using (Hold(target, FileShare.ReadWrite))
        {
            Retry().Replace(target, "2"u8.ToArray());
        }

        Assert.Equal("2", File.ReadAllText(target));
    }

    [Fact]
    public void Replace_TempFileCannotBeWritten_FailsAndLeavesTheTargetWhole()
    {
        Write(_root, ("Config.wtf", "old"));
        var target = Path.Combine(_root, "Config.wtf");
        Directory.CreateDirectory(target + ".tmp");

        Assert.ThrowsAny<Exception>(() => Retry().Replace(target, "new"u8.ToArray()));

        Assert.Equal("old", File.ReadAllText(target));
    }

    [Theory]
    [InlineData(unchecked((int)0x80070070), true)]
    [InlineData(unchecked((int)0x80070027), true)]
    [InlineData(28, true)]
    [InlineData(unchecked((int)0x80070020), false)]
    public void IsDiskFull_KnowsEachPlatformsCode(int code, bool full) =>
        Assert.Equal(full, FileRetry.IsDiskFull(new IOException("write failed", code)));

    [Fact]
    public void Run_StopsWaitingWhenItsBudgetIsSpent()
    {
        var waited = TimeSpan.Zero;
        var retry = new FileRetry(FileRetry.ShortBudget, pause => waited += pause);

        for (var i = 0; i < 3; i++)
        {
            Assert.Throws<IOException>(() => retry.Run(() => throw new IOException("held")));
        }

        Assert.True(waited <= FileRetry.ShortBudget);
    }
}
