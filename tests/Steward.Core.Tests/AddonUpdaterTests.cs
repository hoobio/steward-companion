using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;

namespace Steward.Core.Tests;

public sealed class AddonUpdaterTests : IDisposable
{
    private const string FolderName = "HoobiScripts";

    private readonly string _tempDir = Directory.CreateTempSubdirectory("steward-updater-").FullName;

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private string CreateZip(Action<ZipArchive> populate)
    {
        var zipPath = Path.Combine(_tempDir, $"{Guid.NewGuid():N}.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            populate(archive);
        }

        return zipPath;
    }

    private static void WriteEntry(ZipArchive archive, string entryName, string content)
    {
        var entry = archive.CreateEntry(entryName);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    [Fact]
    public void ExtractZip_ExtractsFilesUnderAddOnsPath()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(addOnsPath);
        var zipPath = CreateZip(a => WriteEntry(a, "HoobiScripts/HoobiScripts.toc", "## Version: 1.0.0"));

        AddonUpdater.ExtractZip(zipPath, addOnsPath);

        var extractedPath = Path.Combine(addOnsPath, "HoobiScripts", "HoobiScripts.toc");
        Assert.True(File.Exists(extractedPath));
        Assert.Equal("## Version: 1.0.0", File.ReadAllText(extractedPath));
    }

    [Fact]
    public void ExtractZip_Rejects_EscapingEntry()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(addOnsPath);
        var zipPath = CreateZip(a => WriteEntry(a, "../escape.txt", "nope"));

        Assert.Throws<InvalidOperationException>(() => AddonUpdater.ExtractZip(zipPath, addOnsPath));
    }

    [Fact]
    public async Task VerifyChecksumAsync_Throws_AndDeletesFile_OnMismatch()
    {
        var filePath = Path.Combine(_tempDir, "payload.zip");
        await File.WriteAllTextAsync(filePath, "payload", TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AddonUpdater.VerifyChecksumAsync(filePath, new string('0', 64), TestContext.Current.CancellationToken));

        Assert.StartsWith("SHA-256 mismatch", ex.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(filePath));
    }

    [Fact]
    public async Task VerifyChecksumAsync_NoHash_Throws()
    {
        var filePath = Path.Combine(_tempDir, "payload.zip");
        await File.WriteAllTextAsync(filePath, "payload", TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => AddonUpdater.VerifyChecksumAsync(filePath, null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task VerifyChecksumAsync_Succeeds_OnMatch()
    {
        var filePath = Path.Combine(_tempDir, "payload.zip");
        await File.WriteAllTextAsync(filePath, "payload", TestContext.Current.CancellationToken);
        var expectedHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(filePath)));

        await AddonUpdater.VerifyChecksumAsync(filePath, expectedHash, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(filePath));
    }

    [Fact]
    public void RemoveExistingInstall_Deletes_WhenExistingFolderHasNoToc()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(Path.Combine(addOnsPath, FolderName));
        File.WriteAllText(Path.Combine(addOnsPath, FolderName, "notes.txt"), "hi");

        AddonUpdater.RemoveExistingInstall(addOnsPath, FolderName);

        Assert.False(Directory.Exists(Path.Combine(addOnsPath, FolderName)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData(@"a\b")]
    public void RemoveExistingInstall_Throws_OnAnUnsafeFolderName(string folderName)
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(addOnsPath).FullName, "keep.txt"), "hi");

        Assert.Throws<InvalidOperationException>(() => AddonUpdater.RemoveExistingInstall(addOnsPath, folderName));
        Assert.True(File.Exists(Path.Combine(addOnsPath, "keep.txt")));
    }

    [Fact]
    public void RemoveExistingInstall_Deletes_AFolderHoldingOnlyEmptyFolders()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(Path.Combine(addOnsPath, FolderName, "Libs"));

        AddonUpdater.RemoveExistingInstall(addOnsPath, FolderName);

        Assert.False(Directory.Exists(Path.Combine(addOnsPath, FolderName)));
    }

    [Fact]
    public void ExtractZip_Handles_BackslashSeparatorsAndDirectoryEntries()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(addOnsPath);
        var zipPath = CreateZip(a =>
        {
            a.CreateEntry(@"AtlasLootClassic\Libs\");
            WriteEntry(a, @"AtlasLootClassic\AtlasLootClassic.toc", "## Version: 1.2.7");
            WriteEntry(a, @"AtlasLootClassic\Libs\LibStub.lua", "x");
        });

        AddonUpdater.ExtractZip(zipPath, addOnsPath);

        Assert.True(File.Exists(Path.Combine(addOnsPath, "AtlasLootClassic", "AtlasLootClassic.toc")));
        Assert.True(File.Exists(Path.Combine(addOnsPath, "AtlasLootClassic", "Libs", "LibStub.lua")));
    }

    [Fact]
    public void RemoveExistingInstall_Deletes_AGitWorkingTreeWithReadOnlyFiles()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        var existing = Path.Combine(addOnsPath, FolderName);
        var objectsDir = Path.Combine(existing, ".git", "objects", "ab");
        Directory.CreateDirectory(objectsDir);
        File.WriteAllText(Path.Combine(existing, $"{FolderName}.toc"), "## Version: 0.9.0");
        var objectFile = Path.Combine(objectsDir, "cd1234");
        File.WriteAllText(objectFile, "object");
        File.SetAttributes(objectFile, FileAttributes.ReadOnly);

        AddonUpdater.RemoveExistingInstall(addOnsPath, FolderName);

        Assert.False(Directory.Exists(existing));
    }

    [Fact]
    public void RemoveExistingInstall_Deletes_WhenTocPresent()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        var existing = Path.Combine(addOnsPath, FolderName);
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, $"{FolderName}.toc"), "## Version: 0.9.0");

        AddonUpdater.RemoveExistingInstall(addOnsPath, FolderName);

        Assert.False(Directory.Exists(existing));
    }

    [Fact]
    public void RemoveExistingInstall_Deletes_WhenOnlyAFlavourTocPresent()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        var existing = Path.Combine(addOnsPath, FolderName);
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, $"{FolderName}_Forever.toc"), "## Version: 0.9.0");

        AddonUpdater.RemoveExistingInstall(addOnsPath, FolderName);

        Assert.False(Directory.Exists(existing));
    }

    [Fact]
    public void RemoveExistingInstall_Deletes_WhenOnlyAHyphenFlavourTocPresent()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        var existing = Path.Combine(addOnsPath, FolderName);
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, $"{FolderName}-Camelot.toc"), "## Version: 0.9.0");

        AddonUpdater.RemoveExistingInstall(addOnsPath, FolderName);

        Assert.False(Directory.Exists(existing));
    }

    private sealed class ZipBytesStubHandler(Uri expectedUri, byte[] zipBytes) : HttpMessageHandler
    {
        public Uri? RequestedUri { get; private set; }

        public long Size => zipBytes.Length;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUri = request.RequestUri;
            if (request.RequestUri != expectedUri)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(zipBytes),
            });
        }
    }

    [Fact]
    public async Task InstallAsync_AbsoluteZipUrl_DownloadsItAsIs()
    {
        var zipPath = CreateZip(a => WriteEntry(a, "RXPGuides/RXPGuides.toc", "## Version: v1.0.0"));
        var zipBytes = await File.ReadAllBytesAsync(zipPath, TestContext.Current.CancellationToken);
        var sha256 = Convert.ToHexString(SHA256.HashData(zipBytes));
        var zipUri = new Uri("https://github.com/RestedXP/RXPGuides/releases/download/v1.0.0/RXPGuides-v1.0.0.zip");

        var handler = new ZipBytesStubHandler(zipUri, zipBytes);
        var updater = new AddonUpdater(new HttpClient(handler));
        var addon = new ManagedAddon("restedxp", "RXPGuides", "https://addon.example/restedxp/");
        var release = new AddonRelease("v1.0.0", zipUri.ToString(), sha256, zipBytes.Length, DateTimeOffset.UtcNow);
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(addOnsPath);

        await updater.InstallAsync(addon, "release", release, addOnsPath, null, TestContext.Current.CancellationToken);

        Assert.Equal(zipUri, handler.RequestedUri);
        Assert.True(File.Exists(Path.Combine(addOnsPath, "RXPGuides", "RXPGuides.toc")));
    }

    private sealed class RepublishedHandler(Uri oldZip, Uri newZip, byte[] newZipBytes, string manifestJson) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(request.RequestUri switch
            {
                var uri when uri == newZip => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(newZipBytes) },
                var uri when uri == oldZip => new HttpResponseMessage(HttpStatusCode.NotFound),
                var uri when uri!.AbsolutePath.EndsWith("latest-release.json", StringComparison.Ordinal) =>
                    new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(manifestJson) },
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            });
        }
    }

    private async Task<(RepublishedHandler Handler, AddonUpdater Updater, ManagedAddon Addon, AddonRelease Stale, string AddOnsPath)> RepublishedSetupAsync(bool manifestHasNewBuild)
    {
        var zipBytes = await File.ReadAllBytesAsync(CreateZip(a => WriteEntry(a, "RXPGuides/RXPGuides.toc", "## Version: v2")), TestContext.Current.CancellationToken);
        var sha256 = Convert.ToHexString(SHA256.HashData(zipBytes));
        var oldZip = new Uri("https://api.example/zips/RXPGuides-v1.zip");
        var newZip = new Uri("https://api.example/zips/RXPGuides-v2.zip");
        var manifest = manifestHasNewBuild
            ? $$"""{"version":"v2","zip":"{{newZip}}","sha256":"{{sha256}}","size":{{zipBytes.Length}},"released":"2026-10-12T00:00:00+00:00"}"""
            : "null";
        var handler = new RepublishedHandler(oldZip, newZip, zipBytes, manifest);
        var addon = new ManagedAddon("restedxp", "RXPGuides", "https://api.example/addons/restedxp/");
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(addOnsPath);
        return (handler, new AddonUpdater(new HttpClient(handler)), addon, new AddonRelease("v1", oldZip.ToString(), sha256, zipBytes.Length, DateTimeOffset.UtcNow), addOnsPath);
    }

    [Fact]
    public async Task InstallRefetchingOn404Async_Zip404_RefetchesTheManifestAndInstallsTheNewBuild()
    {
        var (handler, updater, addon, stale, addOnsPath) = await RepublishedSetupAsync(manifestHasNewBuild: true);

        var (folders, installed) = await updater.InstallRefetchingOn404Async(addon, "release", stale, addOnsPath, null, TestContext.Current.CancellationToken);

        Assert.Equal("v2", installed.Version);
        Assert.Equal(["RXPGuides"], folders);
        Assert.True(File.Exists(Path.Combine(addOnsPath, "RXPGuides", "RXPGuides.toc")));
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task InstallRefetchingOn404Async_StillMissingAfterTheRefetch_FailsWithTheOriginal404()
    {
        var (handler, updater, addon, stale, addOnsPath) = await RepublishedSetupAsync(manifestHasNewBuild: false);

        var error = await Assert.ThrowsAsync<HttpRequestException>(
            () => updater.InstallRefetchingOn404Async(addon, "release", stale, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
        Assert.Equal(2, handler.Requests.Count);
    }

    private static readonly Uri QuestieZip = new("https://edge.forgecdn.net/files/1/2/Questie.zip");
    private static readonly ManagedAddon Questie = new("questie", "Questie", "https://steward.example/api/addons/curseforge/334372/88568/");

    private async Task<(AddonUpdater Updater, ZipBytesStubHandler Handler, string AddOnsPath, string Sha256)> QuestieSetupAsync(params string[] entries)
    {
        var zipPath = CreateZip(a =>
        {
            foreach (var entry in entries)
            {
                WriteEntry(a, entry, "## Version: 2");
            }
        });
        var zipBytes = await File.ReadAllBytesAsync(zipPath, TestContext.Current.CancellationToken);
        var handler = new ZipBytesStubHandler(QuestieZip, zipBytes);
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(addOnsPath);
        return (new AddonUpdater(new HttpClient(handler)), handler, addOnsPath, Convert.ToHexString(SHA256.HashData(zipBytes)));
    }

    private static void WriteInstalled(string addOnsPath, string folder, string tocName)
    {
        Directory.CreateDirectory(Path.Combine(addOnsPath, folder));
        File.WriteAllText(Path.Combine(addOnsPath, folder, tocName), "## Version: 1");
        File.WriteAllText(Path.Combine(addOnsPath, folder, "stale.lua"), "old");
    }

    [Fact]
    public async Task InstallAsync_MultiFolderSha1Manifest_ReplacesEveryFolder()
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("QuestieDB/QuestieDB.toc", "Questie/Questie.toc");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        WriteInstalled(addOnsPath, "QuestieDB", "QuestieDB.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Folders: ["QuestieDB", "Questie"]);

        await updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken);

        Assert.Equal("## Version: 2", File.ReadAllText(Path.Combine(addOnsPath, "Questie", "Questie.toc")));
        Assert.Equal("## Version: 2", File.ReadAllText(Path.Combine(addOnsPath, "QuestieDB", "QuestieDB.toc")));
        Assert.False(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
        Assert.False(File.Exists(Path.Combine(addOnsPath, "QuestieDB", "stale.lua")));
    }

    [Fact]
    public async Task InstallAsync_ExtractsWhileAnotherWriterHoldsTheLock_AndSwapsAfterIt()
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("QuestieDB/QuestieDB.toc", "Questie/Questie.toc");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Folders: ["QuestieDB", "Questie"]);
        var staging = AddOnsStaging.ParentFor(addOnsPath);
        bool Staged() => Directory.Exists(staging) && Directory.EnumerateFiles(staging, "Questie.toc", SearchOption.AllDirectories).Any();
        Task install;
        bool staged;
        bool stillOld;

        lock (AddOnsFolder.WriteLock(addOnsPath))
        {
            install = updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken);
            staged = SpinWait.SpinUntil(Staged, TimeSpan.FromSeconds(10));
            stillOld = File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua"));
        }

        await install;

        Assert.True(staged);
        Assert.True(stillOld);
        Assert.False(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
        Assert.False(Directory.Exists(staging));
    }

    [Fact]
    public async Task InstallAsync_IsNotBlockedByAWriterInAnotherAddOnsFolder()
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow);
        bool finished;

        lock (AddOnsFolder.WriteLock(Path.Combine(_tempDir, "Other", "AddOns")))
        {
            var install = updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken);
            finished = SpinWait.SpinUntil(() => install.IsCompletedSuccessfully, TimeSpan.FromSeconds(10));
        }

        Assert.True(finished);
    }

    [Fact]
    public async Task InstallAsync_DoesNoWorkOnTheCallersThread()
    {
        var (_, inner, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc");
        var handler = new ThreadRecordingHandler(inner);
        var updater = new AddonUpdater(new HttpClient(handler));
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow);
        var caller = 0;
        Task? install = null;
        var thread = new Thread(() =>
        {
            caller = Environment.CurrentManagedThreadId;
            install = updater.InstallAsync(Questie, "release", release, addOnsPath, null, CancellationToken.None);
            install.Wait();
        });

        thread.Start();
        thread.Join();
        await install!;

        Assert.NotEqual(caller, handler.ThreadId);
    }

    private sealed class ThreadRecordingHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        public int ThreadId { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            ThreadId = Environment.CurrentManagedThreadId;
            return base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class FlakyHandler(int failures, Func<HttpResponseMessage> fail, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            ++Requests <= failures ? Task.FromResult(fail()) : base.SendAsync(request, cancellationToken);
    }

    private sealed class ErrorCountingLogger : Microsoft.Extensions.Logging.ILogger<AddonUpdater>
    {
        private int _errors;

        public int Errors => _errors;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == Microsoft.Extensions.Logging.LogLevel.Error)
            {
                Interlocked.Increment(ref _errors);
            }
        }
    }

    [Theory]
    [InlineData(2, true, 3)]
    [InlineData(3, false, 3)]
    public async Task InstallAsync_TransientDownloadErrors_AreRetriedAndLoggedOnlyWhenTheInstallFails(int failures, bool installs, int requests)
    {
        var (_, inner, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc");
        var handler = new FlakyHandler(failures, () => failures == 2 ? throw new HttpIOException(HttpRequestError.ResponseEnded) : new HttpResponseMessage(HttpStatusCode.BadGateway), inner);
        var logger = new ErrorCountingLogger();
        var updater = new AddonUpdater(new HttpClient(handler), logger) { RetryDelay = (_, _) => Task.CompletedTask };
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow);

        var error = await Record.ExceptionAsync(() => updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.Equal(installs, error is null);
        Assert.Equal(installs, File.Exists(Path.Combine(addOnsPath, "Questie", "Questie.toc")));
        Assert.Equal(installs ? 0 : 1, logger.Errors);
        Assert.Equal(requests, handler.Requests);
    }

    [Fact]
    public async Task InstallRefetchingOn404Async_RecoveredFrom404_LogsNoError()
    {
        var (handler, _, addon, stale, addOnsPath) = await RepublishedSetupAsync(manifestHasNewBuild: true);
        var logger = new ErrorCountingLogger();

        await new AddonUpdater(new HttpClient(handler), logger).InstallRefetchingOn404Async(addon, "release", stale, addOnsPath, null, TestContext.Current.CancellationToken);

        Assert.Equal(0, logger.Errors);
    }

    private sealed class ProgressRecorder : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }

    [Fact]
    public async Task DownloadAsync_ReportsProgressAtMostOncePerPercentAndAlwaysTheEnd()
    {
        var payload = new byte[81920 * 300 + 1];
        var progress = new ProgressRecorder();

        await AddonUpdater.DownloadAsync(
            new HttpClient(new ZipBytesStubHandler(QuestieZip, payload)), QuestieZip, Path.Combine(_tempDir, "big.zip"), payload.Length, progress, TestContext.Current.CancellationToken);

        Assert.InRange(progress.Values.Count, 2, 101);
        Assert.Equal(1, progress.Values[^1]);
    }

    [Fact]
    public async Task InstallAsync_ZipWithFolderOutsideFolders_IsRefused_AndNothingDeleted()
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc", "Intruder/Intruder.toc");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Folders: ["Questie"]);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.True(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
        Assert.False(Directory.Exists(Path.Combine(addOnsPath, "Intruder")));
    }

    [Fact]
    public async Task InstallAsync_KeepsEveryFolderTheReleaseDoesNotShip()
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc");
        WriteInstalled(addOnsPath, "QuestieOld", "QuestieOld.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Folders: ["Questie"]);

        await updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(Path.Combine(addOnsPath, "Questie", "Questie.toc")));
        Assert.True(File.Exists(Path.Combine(addOnsPath, "QuestieOld", "stale.lua")));
    }

    [Fact]
    public async Task InstallAsync_CurseForgeZipWithUnlistedFolder_InstallsAndReportsIt()
    {
        var (updater, handler, addOnsPath, _) = await QuestieSetupAsync("Questie/Questie.toc", "QuestieExtra/QuestieExtra.toc");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), null, handler.Size, DateTimeOffset.UtcNow, Folders: ["Questie"]);

        var folders = await updater.InstallAsync(CurseForgeQuestie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken);

        Assert.Equal(["Questie", "QuestieExtra"], folders);
        Assert.True(File.Exists(Path.Combine(addOnsPath, "QuestieExtra", "QuestieExtra.toc")));
        Assert.False(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
    }

    [Theory]
    [InlineData("Questie/../WeakAuras/WeakAuras.lua")]
    [InlineData("Questie\\..\\WeakAuras\\WeakAuras.lua")]
    [InlineData("Questie/./Questie.lua")]
    [InlineData("Questie//Questie.lua")]
    [InlineData("Questie/C:/Questie.lua")]
    [InlineData("/WeakAuras/WeakAuras.lua")]
    public async Task InstallAsync_ZipEntryWithUnsafePath_IsRefused_AndNothingWritten(string entry)
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc", entry);
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        WriteInstalled(addOnsPath, "WeakAuras", "WeakAuras.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Folders: ["Questie"]);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.True(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
        Assert.False(File.Exists(Path.Combine(addOnsPath, "WeakAuras", "WeakAuras.lua")));
        Assert.True(File.Exists(Path.Combine(addOnsPath, "WeakAuras", "stale.lua")));
    }

    [Fact]
    public void ExtractZip_Rejects_DotSegmentEntry()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        Directory.CreateDirectory(addOnsPath);
        var zipPath = CreateZip(a => WriteEntry(a, "Questie/../WeakAuras/WeakAuras.lua", "nope"));

        Assert.Throws<InvalidOperationException>(() => AddonUpdater.ExtractZip(zipPath, addOnsPath));
        Assert.False(Directory.Exists(Path.Combine(addOnsPath, "WeakAuras")));
    }

    [Fact]
    public async Task InstallAsync_CurseForgeZipWithForeignFolder_InstallsAndReplacesIt()
    {
        var (updater, handler, addOnsPath, _) = await QuestieSetupAsync("Questie/Questie.toc", "HoobiScripts/HoobiScripts.toc");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        WriteInstalled(addOnsPath, "HoobiScripts", "HoobiScripts.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), null, handler.Size, DateTimeOffset.UtcNow, Folders: ["Questie"]);

        var folders = await updater.InstallAsync(CurseForgeQuestie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken, ["hoobiscripts"]);

        Assert.Equal(["Questie", "HoobiScripts"], folders);
        Assert.False(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
        Assert.False(File.Exists(Path.Combine(addOnsPath, "HoobiScripts", "stale.lua")));
        Assert.Equal("## Version: 2",File.ReadAllText(Path.Combine(addOnsPath, "HoobiScripts", "HoobiScripts.toc")));
    }

    [Fact]
    public async Task InstallAsync_ListedForeignFolderTheZipDoesNotShip_IsLeftAloneAndNotRecorded()
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc");
        WriteInstalled(addOnsPath, "HoobiScripts", "HoobiScripts.toc");
        WriteInstalled(addOnsPath, "QuestieOld", "QuestieOld.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Folders: ["Questie", "HoobiScripts", "QuestieOld"]);

        var folders = await updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken, ["hoobiscripts"]);

        Assert.Equal(["Questie", "QuestieOld"], folders);
        Assert.True(File.Exists(Path.Combine(addOnsPath, "HoobiScripts", "stale.lua")));
        Assert.False(Directory.Exists(Path.Combine(addOnsPath, "QuestieOld")));
    }

    [Fact]
    public async Task InstallAsync_ZipWithRootFile_IsRefused()
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc", "readme.txt");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Folders: ["Questie"]);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.False(File.Exists(Path.Combine(addOnsPath, "readme.txt")));
    }

    [Fact]
    public async Task InstallAsync_OneUnsafeFolderName_DeletesNone()
    {
        var (updater, _, addOnsPath, sha256) = await QuestieSetupAsync("QuestieDB/QuestieDB.toc", "Questie/Questie.toc");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        WriteInstalled(addOnsPath, "QuestieDB", "notes.txt");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Folders: ["Questie", "QuestieDB", ".."]);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.True(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
        Assert.True(File.Exists(Path.Combine(addOnsPath, "QuestieDB", "stale.lua")));
    }

    [Fact]
    public async Task InstallAsync_NonDistributable_IsRefused_WithoutDownloading()
    {
        var (updater, handler, addOnsPath, sha256) = await QuestieSetupAsync("Questie/Questie.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), sha256, 0, DateTimeOffset.UtcNow, Website: "https://www.curseforge.com/wow/addons/dbm", Distributable: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.Contains("not distributable", ex.Message, StringComparison.Ordinal);
        Assert.Null(handler.RequestedUri);
    }

    [Fact]
    public async Task InstallAsync_NoHash_IsRefused_WithoutDownloading()
    {
        var (updater, handler, addOnsPath, _) = await QuestieSetupAsync("Questie/Questie.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), null, 0, DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => updater.InstallAsync(Questie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.Null(handler.RequestedUri);
    }

    [Fact]
    public void InstallFolders_FallsBackToFolderName_WhenReleaseListsNone()
    {
        Assert.Equal(["Questie"], AddonUpdater.InstallFolders(Questie, null));
        Assert.Equal(["Questie"], AddonUpdater.InstallFolders(Questie, new AddonRelease("v", "z", "s", 0, DateTimeOffset.UtcNow, Folders: [])));
        Assert.Equal(["QuestieDB", "Questie"], AddonUpdater.InstallFolders(Questie, new AddonRelease("v", "z", "s", 0, DateTimeOffset.UtcNow, Folders: ["QuestieDB", "Questie"])));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("")]
    public void InstallFolders_InvalidName_Throws(string folder)
    {
        Assert.Throws<InvalidOperationException>(
            () => AddonUpdater.InstallFolders(Questie, new AddonRelease("v", "z", "s", 0, DateTimeOffset.UtcNow, Folders: [folder])));
    }

    [Fact]
    public void Uninstall_RemovesEveryFolder()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        WriteInstalled(addOnsPath, "QuestieDB", "QuestieDB.toc");

        AddonUpdater.Uninstall(addOnsPath, ["Questie", "QuestieDB", "NotInstalled"]);

        Assert.False(Directory.Exists(Path.Combine(addOnsPath, "Questie")));
        Assert.False(Directory.Exists(Path.Combine(addOnsPath, "QuestieDB")));
    }

    [Fact]
    public void Uninstall_AnyUnsafeFolderName_DeletesNone()
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        WriteInstalled(addOnsPath, "QuestieDB", "Questie_Forever.toc");

        Assert.Throws<InvalidOperationException>(() => AddonUpdater.Uninstall(addOnsPath, ["Questie", "QuestieDB", ".."]));

        Assert.True(Directory.Exists(Path.Combine(addOnsPath, "Questie")));
        Assert.True(Directory.Exists(Path.Combine(addOnsPath, "QuestieDB")));
    }

    [Theory]
    [InlineData("...")]
    [InlineData("....")]
    [InlineData(". .")]
    [InlineData(".. ")]
    [InlineData("Foo.")]
    [InlineData("Foo ")]
    [InlineData(" Foo")]
    [InlineData("Fo*")]
    [InlineData("F?o")]
    [InlineData("CON")]
    [InlineData("nul")]
    [InlineData("COM1")]
    [InlineData("LPT9.txt")]
    public void Uninstall_NameWindowsNormalises_IsRefusedAndTheSiblingAndAddOnsSurvive(string folder)
    {
        var addOnsPath = Path.Combine(_tempDir, "outer", "Interface", "AddOns");
        WriteInstalled(addOnsPath, "Foo", "Foo.toc");

        var thrown = Record.Exception(() => AddonUpdater.Uninstall(addOnsPath, [folder]));

        Assert.True(File.Exists(Path.Combine(addOnsPath, "Foo", "Foo.toc")));
        Assert.IsType<InvalidOperationException>(thrown);
        Assert.NotNull(AddonUpdater.RemovalRefusal(addOnsPath, folder));
        Assert.Throws<InvalidOperationException>(() => AddonUpdater.InstallFolders(Questie, new AddonRelease("v", "z", "s", 0, DateTimeOffset.UtcNow, Folders: [folder])));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveExistingInstall_Junction_LeavesTheTargetAndItsAttributes(bool topLevel)
    {
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        var target = Directory.CreateDirectory(Path.Combine(_tempDir, "outside")).FullName;
        var kept = Path.Combine(target, "kept.lua");
        File.WriteAllText(kept, "x");
        File.SetAttributes(kept, FileAttributes.ReadOnly);
        Directory.CreateDirectory(addOnsPath);
        if (!topLevel)
        {
            Directory.CreateDirectory(Path.Combine(addOnsPath, FolderName));
        }

        Junction(topLevel ? Path.Combine(addOnsPath, FolderName) : Path.Combine(addOnsPath, FolderName, "Libs"), target);

        var thrown = Record.Exception(() => AddonUpdater.RemoveExistingInstall(addOnsPath, FolderName));

        var attributes = File.GetAttributes(kept);
        File.SetAttributes(kept, FileAttributes.Normal);
        Assert.True(attributes.HasFlag(FileAttributes.ReadOnly));
        Assert.True(File.Exists(kept));
        Assert.Null(thrown);
        Assert.False(Directory.Exists(Path.Combine(addOnsPath, FolderName)));
    }

    [Fact]
    public void RemovalRefusal_ShortNameAlias_IsRefusedAndTheFolderSurvives()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "8.3 short names exist only on Windows");
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        var folder = Directory.CreateDirectory(Path.Combine(addOnsPath, "StewardLongFolderName")).FullName;
        File.WriteAllText(Path.Combine(folder, "kept.toc"), "x");
        var buffer = new char[1024];
        var length = GetShortPathName(folder, buffer, buffer.Length);
        var shortName = Path.GetFileName(new string(buffer, 0, length));
        Assert.SkipWhen(length == 0 || shortName == "StewardLongFolderName", "8.3 short names are off on this volume");

        Assert.NotNull(AddonUpdater.RemovalRefusal(addOnsPath, shortName));
        Assert.Throws<InvalidOperationException>(() => AddonUpdater.RemoveExistingInstall(addOnsPath, shortName));
        Assert.True(File.Exists(Path.Combine(folder, "kept.toc")));
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetShortPathNameW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int GetShortPathName(string longPath, [System.Runtime.InteropServices.Out] char[] shortPath, int length);

    internal static void Junction(string link, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            using var mklink = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target]) { CreateNoWindow = true, UseShellExecute = false })!;
            mklink.WaitForExit();
        }
        else
        {
            Directory.CreateSymbolicLink(link, target);
        }

        Assert.True(Directory.Exists(link));
    }

    private sealed class StatusHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status));
    }

    private static readonly ManagedAddon CurseForgeQuestie = new(
        "curseforge-334372-88568", "Questie", "https://steward.example/api/addons/curseforge/334372/88568/", Source: CurseForgeAddons.Source);

    private static readonly AddonRelease QuestieRelease = new("v2", QuestieZip.ToString(), new string('0', 64), 1, DateTimeOffset.UtcNow);

    private static (AddonUpdater Updater, List<CurseForgeDownloadFailure> Reports, SemaphoreSlim Signal) ReportingUpdater(
        HttpMessageHandler handler, Func<CurseForgeDownloadFailure, Task>? report = null)
    {
        var reports = new List<CurseForgeDownloadFailure>();
        var signal = new SemaphoreSlim(0);
        var updater = new AddonUpdater(new HttpClient(handler), reportDownloadFailure: async (failure, _) =>
        {
            lock (reports)
            {
                reports.Add(failure);
            }

            signal.Release();
            if (report is not null)
            {
                await report(failure);
            }
        });
        return (updater, reports, signal);
    }

    [Fact]
    public async Task InstallAsync_CurseForgeZipForbidden_ReportsTheFailure()
    {
        var (updater, reports, signal) = ReportingUpdater(new StatusHandler(HttpStatusCode.Forbidden));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => updater.InstallAsync(CurseForgeQuestie, "release", QuestieRelease, _tempDir, null, TestContext.Current.CancellationToken));
        await signal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
        var report = Assert.Single(reports);
        Assert.Equal(334372, report.ModId);
        Assert.Equal("v2", report.Version);
        Assert.Equal(QuestieZip.AbsoluteUri, report.Url);
        Assert.Equal(403, report.Status);
        Assert.Contains("403", report.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallAsync_CurseForgeSizeMismatch_ReportsWithNullStatus()
    {
        var (setupUpdater, handler, addOnsPath, _) = await QuestieSetupAsync("Questie/Questie.toc");
        _ = setupUpdater;
        var (updater, reports, signal) = ReportingUpdater(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => updater.InstallAsync(CurseForgeQuestie, "release", QuestieRelease, addOnsPath, null, TestContext.Current.CancellationToken));
        await signal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var report = Assert.Single(reports);
        Assert.Null(report.Status);
        Assert.StartsWith("Size mismatch", report.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallAsync_DirectReleaseSizeMismatch_ReportsNothing()
    {
        var (_, handler, addOnsPath, _) = await QuestieSetupAsync("Questie/Questie.toc");
        var (updater, reports, signal) = ReportingUpdater(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => updater.InstallAsync(CurseForgeQuestie, "release", QuestieRelease with { DirectFileId = 1 }, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.False(await signal.WaitAsync(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken));
        Assert.Empty(reports);
    }

    [Fact]
    public async Task InstallAsync_CurseForgeWithoutHash_InstallsWhenTheSizeMatches()
    {
        var (updater, handler, addOnsPath, _) = await QuestieSetupAsync("Questie/Questie.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), null, handler.Size, DateTimeOffset.UtcNow, Folders: ["Questie"]);

        var folders = await updater.InstallAsync(CurseForgeQuestie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken);

        Assert.Equal(["Questie"], folders);
        Assert.True(File.Exists(Path.Combine(addOnsPath, "Questie", "Questie.toc")));
    }

    [Fact]
    public async Task InstallAsync_CurseForgeZipFailingItsCrc_IsRefused_AndNothingDeleted()
    {
        var zipPath = CreateZip(a =>
        {
            var entry = a.CreateEntry("Questie/Questie.toc", CompressionLevel.NoCompression);
            using var writer = new StreamWriter(entry.Open());
            writer.Write("## Version: 2 ORIGINAL");
        });
        var zipBytes = await File.ReadAllBytesAsync(zipPath, TestContext.Current.CancellationToken);
        var payload = System.Text.Encoding.ASCII.GetBytes("ORIGINAL");
        var at = zipBytes.AsSpan().IndexOf(payload);
        System.Text.Encoding.ASCII.GetBytes("TAMPERED").CopyTo(zipBytes, at);
        var addOnsPath = Path.Combine(_tempDir, "AddOns");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        var updater = new AddonUpdater(new HttpClient(new ZipBytesStubHandler(QuestieZip, zipBytes)));
        var release = new AddonRelease("v2", QuestieZip.ToString(), null, zipBytes.Length, DateTimeOffset.UtcNow, Folders: ["Questie"]);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => updater.InstallAsync(CurseForgeQuestie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken));

        Assert.True(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
    }

    [Fact]
    public async Task InstallAsync_DirectRelease_TakesTheZipFoldersThatHoldAToc()
    {
        var (updater, handler, addOnsPath, _) = await QuestieSetupAsync("Questie/Questie.toc", "QuestieDB/QuestieDB.toc", "QuestieDB/Data/db.lua");
        WriteInstalled(addOnsPath, "Questie", "Questie.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), null, handler.Size, DateTimeOffset.UtcNow) { DirectFileId = 1 };

        var folders = await updater.InstallAsync(CurseForgeQuestie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken);

        Assert.Equal(["Questie", "QuestieDB"], folders);
        Assert.True(File.Exists(Path.Combine(addOnsPath, "QuestieDB", "Data", "db.lua")));
        Assert.False(File.Exists(Path.Combine(addOnsPath, "Questie", "stale.lua")));
    }

    [Fact]
    public async Task InstallAsync_DirectReleaseShippingAForeignFolder_ReplacesIt()
    {
        var (updater, handler, addOnsPath, _) = await QuestieSetupAsync("Questie/Questie.toc", "HoobiScripts/HoobiScripts.toc");
        WriteInstalled(addOnsPath, "HoobiScripts", "HoobiScripts.toc");
        var release = new AddonRelease("v2", QuestieZip.ToString(), null, handler.Size, DateTimeOffset.UtcNow) { DirectFileId = 1 };

        await updater.InstallAsync(CurseForgeQuestie, "release", release, addOnsPath, null, TestContext.Current.CancellationToken, ["HoobiScripts"]);

        Assert.False(File.Exists(Path.Combine(addOnsPath, "HoobiScripts", "stale.lua")));
    }

    [Fact]
    public async Task InstallAsync_NonCurseForgeAddon_ReportsNothing()
    {
        var (updater, reports, signal) = ReportingUpdater(new StatusHandler(HttpStatusCode.Forbidden));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => updater.InstallAsync(Questie, "release", QuestieRelease, _tempDir, null, TestContext.Current.CancellationToken));

        Assert.False(await signal.WaitAsync(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken));
        Assert.Empty(reports);
    }

    [Fact]
    public async Task InstallAsync_SameAddonAndVersionFailingTwice_ReportsOnce()
    {
        var (updater, reports, signal) = ReportingUpdater(new StatusHandler(HttpStatusCode.Forbidden));

        for (var i = 0; i < 2; i++)
        {
            await Assert.ThrowsAsync<HttpRequestException>(
                () => updater.InstallAsync(CurseForgeQuestie, "release", QuestieRelease, _tempDir, null, TestContext.Current.CancellationToken));
        }

        await signal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(await signal.WaitAsync(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken));
        Assert.Single(reports);
    }

    [Fact]
    public async Task InstallAsync_ReportItselfFailing_LeavesTheInstallFailureUnchanged()
    {
        var (updater, _, signal) = ReportingUpdater(
            new StatusHandler(HttpStatusCode.Forbidden), _ => throw new SessionExpiredException());

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => updater.InstallAsync(CurseForgeQuestie, "release", QuestieRelease, _tempDir, null, TestContext.Current.CancellationToken));
        await signal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
    }

    private static readonly ManagedAddon ProtectedScripts = new(
        "hoobiscripts", "HoobiScripts", "https://api.hoobi.io/guild/api/addons/protected/hoobiscripts/", Source: AddonCatalogue.ProtectedSource);

    [Theory]
    [InlineData("Protected", null, true)]
    [InlineData("CurseForge", null, true)]
    [InlineData("Steward", null, false)]
    [InlineData("Steward", "session", true)]
    [InlineData("Protected", "none", false)]
    public async Task GetLatestAsync_UsesTheSessionClientOnlyWhenTheManifestNeedsIt(string source, string? manifestAuth, bool session)
    {
        var addon = Questie with { Source = source, ManifestAuth = manifestAuth };
        var updater = new AddonUpdater(
            new HttpClient(new StatusHandler(HttpStatusCode.NotFound)), sessionClient: new HttpClient(new StatusHandler(HttpStatusCode.Unauthorized)));

        Func<Task> fetch = () => updater.GetLatestAsync(addon, "release", TestContext.Current.CancellationToken);

        if (session)
        {
            await Assert.ThrowsAsync<SessionExpiredException>(fetch);
        }
        else
        {
            await Assert.ThrowsAsync<HttpRequestException>(fetch);
        }
    }

    [Fact]
    public void ZipUri_RelativeZipOnTheStaticSite_ResolvesAgainstTheManifest()
    {
        Assert.Equal(
            "https://addon.hoobi.io/questie/questie-1.0.zip",
            AddonUpdater.ZipUri(Questie with { ManifestBaseUrl = "https://addon.hoobi.io/questie/" }, "release", "questie-1.0.zip").AbsoluteUri);
    }

    [Fact]
    public void ZipUri_AbsoluteZip_IsUsedAsGivenWhateverZipRelativeSays()
    {
        const string signed = "https://api.hoobi.io/guild/api/addons/protected/hoobiscripts/hoobiscripts-1.0.zip?t=1.2.abc";

        Assert.Equal(signed, AddonUpdater.ZipUri(ProtectedScripts, "release", signed).AbsoluteUri);
        Assert.Equal(signed, AddonUpdater.ZipUri(Questie with { ZipRelative = true }, "release", signed).AbsoluteUri);
    }

    [Fact]
    public void ZipUri_RelativeZipWhenNotZipRelative_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => AddonUpdater.ZipUri(ProtectedScripts, "release", "hoobiscripts-1.0.zip"));
        Assert.Throws<InvalidOperationException>(() => AddonUpdater.ZipUri(Questie with { ZipRelative = false }, "release", "questie-1.0.zip"));
    }
}
