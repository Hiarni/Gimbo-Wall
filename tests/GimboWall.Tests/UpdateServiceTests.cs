using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public sealed class UpdateServiceTests : IDisposable
{
    private const string ReleaseRoot = "https://github.com/Hiarni/Gimbo-Wall/releases";
    private readonly string _directory = Directory.CreateTempSubdirectory("GimboWall-update-test-").FullName;
    private string Destination => Path.Combine(_directory, "GimboWall-Setup-test.exe");

    [Fact]
    public void ParseRelease_PrefersInstallerAndUsesItsOwnPublishedHash()
    {
        var installer = "Gimbo-Wall-Setup-v2.0.0.exe";
        var portable = $"Gimbo-Wall-v2.0.0-Portable-{UpdateService.GetRuntimeChannel()}.zip";
        var installerHash = new string('b', 64);
        var portableHash = new string('c', 64);
        var notes = $"### Highlights\n- New release\n**Portable**: https://www.virustotal.com/gui/file/{portableHash}\n" +
                    $"**Installer**: https://www.virustotal.com/gui/file/{installerHash}";
        notes = Signed(notes, (portable, portableHash), (installer, installerHash));
        var json = ReleaseJson(notes, [Asset(portable, $"sha256:{portableHash}"), Asset(installer)]);
        var result = UpdateService.ParseRelease(json, new Version(1, 0, 0, 0), installedCopy: true, TestPublicKey);

        Assert.True(result.IsUpdateAvailable);
        Assert.Equal(notes, result.ReleaseNotes);
        Assert.Equal(installer, result.AssetName);
        Assert.Equal(installerHash, result.AssetSha256);
        Assert.Null(result.PackageError);

        // A portable copy must not run the setup: it gets the ZIP for its own runtime.
        var portableResult = UpdateService.ParseRelease(json, new Version(1, 0, 0, 0), installedCopy: false, TestPublicKey);
        Assert.Equal(portable, portableResult.AssetName);
        Assert.Equal(portableHash, portableResult.AssetSha256);

        var setupOnly = UpdateService.ParseRelease(ReleaseJson(notes, [Asset(installer)]), new Version(1, 0, 0, 0), installedCopy: false);
        Assert.Equal("UpdateNoPackage", setupOnly.PackageError);
    }

    [Fact]
    public void PurgeDownloads_RemovesOnlyInstalledAndOlderVersions()
    {
        foreach (var name in new[] { "1.9.0.0", "2.0.0.0", "2.1.0.0", "notes" })
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_directory, name)).FullName, "package"), "x");

        UpdateService.PurgeDownloads(_directory, new Version(2, 0, 0, 0));

        Assert.Equal(["2.1.0.0", "notes"], new DirectoryInfo(_directory).GetDirectories().Select(d => d.Name).Order());
    }

    [Fact]
    public void ParseRelease_DoesNotUseSourceArchiveOrTreatEquivalentVersionsAsAnUpdate()
    {
        var json = ReleaseJson(null, [Asset("Gimbo-Wall-Setup-v2.0.0-win-invalid.exe")]);
        var update = UpdateService.ParseRelease(json, new Version(1, 0), installedCopy: true);
        var installed = UpdateService.ParseRelease(json, new Version(2, 0, 0, 0), installedCopy: true);

        Assert.True(update.IsUpdateAvailable);
        Assert.Null(update.DownloadUrl);
        Assert.Equal("UpdateNoPackage", update.PackageError);
        Assert.False(installed.IsUpdateAvailable);
        Assert.False(installed.IsCheckError);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Download_PublishesOnlyVerifiedFiles(bool knownSize)
    {
        byte[] bytes = [10, 20, 30, 40];
        using var content = new StreamContent(new NonSeekableStream(bytes));
        if (knownSize) content.Headers.ContentLength = bytes.Length;
        using var http = new HttpClient(new StaticResponse(content));
        var progress = new ProgressRecorder();
        await UpdateService.DownloadAssetAsync(http, new Uri(ReleaseRoot), Destination,
            Convert.ToHexString(SHA256.HashData(bytes)), progress);

        Assert.Equal(bytes, await File.ReadAllBytesAsync(Destination));
        Assert.Equal(new UpdateDownloadProgress(bytes.Length, knownSize ? bytes.Length : null), progress.Values.Last());
        Assert.Empty(Directory.GetFiles(_directory, "*.download"));
    }

    [Fact]
    public async Task Download_BadChecksumKeepsPreviousFileAndDiscardsPartial()
    {
        byte[] previous = [44, 55];
        await File.WriteAllBytesAsync(Destination, previous);
        using var http = new HttpClient(new StaticResponse(new ByteArrayContent([1, 2, 3])));

        await Assert.ThrowsAsync<InvalidDataException>(() => UpdateService.DownloadAssetAsync(
            http, new Uri(ReleaseRoot), Destination, new string('0', 64), new ProgressRecorder()));

        Assert.Equal(previous, await File.ReadAllBytesAsync(Destination));
        Assert.Empty(Directory.GetFiles(_directory, "*.download"));
    }

    [Fact]
    public async Task Download_CancelsDuringTransferAndDiscardsPartial()
    {
        using var cancel = new CancellationTokenSource();
        using var http = new HttpClient(new StaticResponse(new StreamContent(new CancellableStream(cancel))));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => UpdateService.DownloadAssetAsync(
            http, new Uri(ReleaseRoot), Destination, new string('a', 64), new ProgressRecorder(), cancel.Token));

        Assert.False(File.Exists(Destination));
        Assert.Empty(Directory.GetFiles(_directory, "*.download"));
    }

    [Fact]
    public async Task OpenVerified_LocksThePackageUntilDisposedAndRejectsAMismatch()
    {
        byte[] bytes = [7, 8, 9];
        await File.WriteAllBytesAsync(Destination, bytes);

        Assert.Null(await UpdateService.OpenVerifiedAsync(Destination, new string('0', 64)));

        await using (var verified = await UpdateService.OpenVerifiedAsync(Destination, Convert.ToHexString(SHA256.HashData(bytes))))
        {
            Assert.NotNull(verified);
            Assert.Throws<IOException>(() => File.WriteAllBytes(Destination, [1]));
            Assert.Throws<IOException>(() => File.Move(Destination, Destination + ".moved"));
            Assert.Throws<IOException>(() => File.Delete(Destination));
        }

        File.Delete(Destination);
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void ParseRelease_RefusesAChecksumWithoutAMatchingSignature()
    {
        var installer = "Gimbo-Wall-Setup-v2.0.0.exe";
        var hash = new string('d', 64);
        UpdateCheckResult Parse(string notes, string? key = TestPublicKeyMarker) => UpdateService.ParseRelease(
            ReleaseJson(notes, [Asset(installer, $"sha256:{hash}")]), new Version(1, 0, 0, 0), installedCopy: true,
            key == TestPublicKeyMarker ? TestPublicKey : key);

        Assert.Null(Parse(Signed("x", (installer, hash))).PackageError);

        foreach (var notes in new[]
        {
            "no signature block",
            Signed("x", (installer, new string('e', 64))),            // signature over another checksum
            Signed("x", ("Gimbo-Wall-Setup-v1.0.0.exe", hash)),      // signature of an older package
        })
        {
            var result = Parse(notes);
            Assert.Equal("UpdateNotSigned", result.PackageError);
            Assert.Null(result.AssetSha256);
        }

        // Signed with a key that is not the one built into the app.
        var foreign = Parse(Signed("x", (installer, hash)), key: null);
        Assert.Equal("UpdateNotSigned", foreign.PackageError);

        // A package named for another version cannot ride on this release's signature.
        var renamed = UpdateService.ParseRelease(ReleaseJson(Signed("x", ("Gimbo-Wall-Setup-v1.0.0.exe", hash)),
            [Asset("Gimbo-Wall-Setup-v1.0.0.exe", $"sha256:{hash}")]), new Version(0, 9), installedCopy: true, TestPublicKey);
        Assert.Equal("UpdateNotSigned", renamed.PackageError);
    }

    private const string TestPublicKeyMarker = "test";
    private static readonly ECDsa TestKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static readonly string TestPublicKey = Convert.ToBase64String(TestKey.ExportSubjectPublicKeyInfo());

    /// <summary>Appends the hidden signature block the release tool writes.</summary>
    private static string Signed(string notes, params (string Name, string Sha256)[] packages) =>
        notes + "\n\n<!-- gimbo-signature\n" + string.Concat(packages.Select(p => p.Name + " " + Convert.ToBase64String(
            TestKey.SignData(System.Text.Encoding.UTF8.GetBytes($"{p.Name}\n{p.Sha256}"), HashAlgorithmName.SHA256)) + "\n")) + "-->";

    private static object Asset(string name, string? digest = null) =>
        new { name, browser_download_url = $"{ReleaseRoot}/download/v2.0.0/{name}", digest };

    private static string ReleaseJson(string? body, object[] assets) => JsonSerializer.Serialize(new
    {
        tag_name = "v2.0.0",
        html_url = $"{ReleaseRoot}/tag/v2.0.0",
        zipball_url = "https://api.github.com/repos/Hiarni/Gimbo-Wall/zipball/v2.0.0",
        body,
        assets
    });

    private sealed class StaticResponse(HttpContent content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }

    private sealed class ProgressRecorder : IProgress<UpdateDownloadProgress>
    {
        public List<UpdateDownloadProgress> Values { get; } = [];
        public void Report(UpdateDownloadProgress value) => Values.Add(value);
    }

    private class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    private sealed class CancellableStream(CancellationTokenSource cancel) : NonSeekableStream([1, 2, 3])
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancel.Cancel();
            return ValueTask.FromCanceled<int>(cancellationToken);
        }
    }

    [Fact]
    public void ANewerReleaseReplacesADownloadedPackage()
    {
        var ready = new Version(3, 3, 0);
        Assert.True(GimboWall.UI.MainWindow.SupersedesReadyPackage(GimboWall.UI.Dialogs.UpdatePhase.Ready, ready, new Version(3, 3, 1), installing: false));
        Assert.False(GimboWall.UI.MainWindow.SupersedesReadyPackage(GimboWall.UI.Dialogs.UpdatePhase.Ready, ready, ready, installing: false));
        Assert.False(GimboWall.UI.MainWindow.SupersedesReadyPackage(GimboWall.UI.Dialogs.UpdatePhase.Ready, ready, new Version(3, 3, 1), installing: true));
        Assert.False(GimboWall.UI.MainWindow.SupersedesReadyPackage(GimboWall.UI.Dialogs.UpdatePhase.Downloading, ready, new Version(3, 3, 1), installing: false));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
