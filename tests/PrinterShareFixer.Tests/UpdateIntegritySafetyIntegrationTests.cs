using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using PrinterShareFixer.Core.Update;
using PrinterShareFixer.Tests.TestSupport;

namespace PrinterShareFixer.Tests;

[Trait("Category", "UpdateIntegration")]
[Collection("UpdateIntegration")]
public sealed class UpdateIntegritySafetyIntegrationTests
{
    [Fact]
    public async Task HashMismatch_DeletesArtifactAndLeavesProductUntouched()
    {
        await using var server = new LoopbackHttpServer();
        var trustedPackage = UpdateDeliveryTestKit.CreatePackage();
        var alteredBytes = trustedPackage.Bytes.ToArray();
        alteredBytes[^1] ^= 0x5A;
        server.Map("/api/github", LoopbackHttpResponse.Text(
            200,
            UpdateDeliveryTestKit.CreateGitHubMetadata(
                trustedPackage,
                UpdateIntegrationRoutes.CanonicalAssetUrl(trustedPackage))));
        server.Map($"/github/{trustedPackage.Name}", new LoopbackHttpResponse(200, alteredBytes));
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));
        using var workspace = new UpdateIntegrationWorkspace();
        var release = await CheckReleaseAsync(server, client);

        var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
            DownloadAsync(client, workspace, release));

        Assert.Equal(UpdateIntegrityFailureCategories.Sha256Mismatch, Assert.Single(exception.Attempts).FailureCategory);
        AssertProductUntouched(workspace);
        AssertNoDownloadedPackage(workspace);
    }

    [Fact]
    public async Task TruncatedDownload_IsRejectedAndLeavesProductUntouched()
    {
        await using var server = new LoopbackHttpServer();
        var package = UpdateDeliveryTestKit.CreatePackage();
        server.Map("/api/github", LoopbackHttpResponse.Text(
            200,
            UpdateDeliveryTestKit.CreateGitHubMetadata(
                package,
                UpdateIntegrationRoutes.CanonicalAssetUrl(package))));
        server.Map($"/github/{package.Name}", new LoopbackHttpResponse(
            200,
            package.Bytes,
            DeclaredContentLength: package.Bytes.Length,
            BytesToSend: package.Bytes.Length / 2));
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));
        using var workspace = new UpdateIntegrationWorkspace();
        var release = await CheckReleaseAsync(server, client);

        var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
            DownloadAsync(client, workspace, release));

        Assert.Contains(
            Assert.Single(exception.Attempts).FailureCategory,
            new[] { "Network", UpdateIntegrityFailureCategories.Sha256Mismatch });
        AssertProductUntouched(workspace);
        AssertNoDownloadedPackage(workspace);
    }

    [Fact]
    public async Task UnsignedExecutableWithTrustedGitHubMetadata_IsAccepted()
    {
        await using var server = new LoopbackHttpServer();
        var package = UpdateDeliveryTestKit.CreatePackage();
        server.Map("/api/github", LoopbackHttpResponse.Text(
            200,
            UpdateDeliveryTestKit.CreateGitHubMetadata(
                package,
                UpdateIntegrationRoutes.CanonicalAssetUrl(package))));
        UpdateIntegrationRoutes.MapPackage(server, $"/github/{package.Name}", package);
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));
        using var workspace = new UpdateIntegrationWorkspace();
        var release = await CheckReleaseAsync(server, client);

        var staged = await DownloadAsync(client, workspace, release);

        Assert.True(File.Exists(Path.Combine(staged.AppDirectory, "PrinterShareFixer.exe")));
        Assert.Equal("MZ-new", await File.ReadAllTextAsync(Path.Combine(staged.AppDirectory, "PrinterShareFixer.exe")));
        Assert.Equal("unchanged", workspace.SentinelText);
    }

    [Fact]
    public async Task GitHubDownloadFailure_LeavesProductUntouchedAndShowsManualUrl()
    {
        await using var server = new LoopbackHttpServer();
        var package = UpdateDeliveryTestKit.CreatePackage();
        server.Map("/api/github", LoopbackHttpResponse.Text(
            200,
            UpdateDeliveryTestKit.CreateGitHubMetadata(
                package,
                UpdateIntegrationRoutes.CanonicalAssetUrl(package))));
        UpdateIntegrationRoutes.MapPackage(server, $"/github/{package.Name}", package, actualStatus: 500);
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));
        using var workspace = new UpdateIntegrationWorkspace();
        var release = await CheckReleaseAsync(server, client);

        var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
            DownloadAsync(client, workspace, release));
        var guidance = UpdateDeliveryMessages.FormatDownloadFailure(
            exception,
            UpdateChecker.ReleasesPageUrl,
            UpdateMessageSurface.Cli);

        Assert.Equal("Http", exception.FailureCategory);
        Assert.Contains(UpdateChecker.ReleasesPageUrl, guidance, StringComparison.Ordinal);
        AssertProductUntouched(workspace);
        AssertNoDownloadedPackage(workspace);
    }

    [Fact]
    public async Task ArchivePathTraversal_IsRejectedWithoutWritingEscapedFile()
    {
        await using var server = new LoopbackHttpServer();
        var package = CreateTraversalPackage();
        server.Map("/api/github", LoopbackHttpResponse.Text(
            200,
            UpdateDeliveryTestKit.CreateGitHubMetadata(
                package,
                UpdateIntegrationRoutes.CanonicalAssetUrl(package))));
        UpdateIntegrationRoutes.MapPackage(server, $"/github/{package.Name}", package);
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));
        using var workspace = new UpdateIntegrationWorkspace();
        var release = await CheckReleaseAsync(server, client);

        var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
            DownloadAsync(client, workspace, release));

        Assert.Equal(UpdateIntegrityFailureCategories.UnsafeArchivePath, exception.FailureCategory);
        AssertProductUntouched(workspace);
        Assert.False(Directory.EnumerateFiles(workspace.StagingRoot, "escaped.txt", SearchOption.AllDirectories).Any());
    }

    private static async Task<UpdateRelease> CheckReleaseAsync(
        LoopbackHttpServer server,
        HttpClient client)
    {
        var check = await UpdateChecker.CheckAsync(
            client,
            DateTimeOffset.UtcNow,
            CancellationToken.None,
            new Uri(server.Url("/api/github")));
        Assert.NotNull(check.Release);
        return check.Release;
    }

    private static Task<StagedUpdate> DownloadAsync(
        HttpClient client,
        UpdateIntegrationWorkspace workspace,
        UpdateRelease release) =>
        GitHubUpdateDownloader.DownloadAndStageAsync(
            release,
            false,
            client,
            new UpdateDownloadOptions { StagingRootDirectory = workspace.StagingRoot },
            progress: null,
            attemptObserver: null,
            CancellationToken.None);

    private static TestPackage CreateTraversalPackage()
    {
        const string name = "PrinterShareFixer-1.7.0-win-x64-requires-dotnet-malicious.zip";
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(archive.CreateEntry("PrinterShareFixer-win-x64/PrinterShareFixer.exe").Open()))
            {
                writer.Write("MZ");
            }

            using (var writer = new StreamWriter(archive.CreateEntry("../escaped.txt").Open()))
            {
                writer.Write("escape");
            }
        }

        var bytes = stream.ToArray();
        return new TestPackage(
            bytes,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            name);
    }

    private static void AssertProductUntouched(UpdateIntegrationWorkspace workspace)
    {
        Assert.Equal("unchanged", workspace.SentinelText);
        Assert.Equal("old", File.ReadAllText(Path.Combine(workspace.ProductDirectory, "PrinterShareFixer.exe")));
        Assert.Empty(Directory.EnumerateDirectories(workspace.Root, "*.old-*", SearchOption.AllDirectories));
    }

    private static void AssertNoDownloadedPackage(UpdateIntegrationWorkspace workspace)
    {
        if (!Directory.Exists(workspace.StagingRoot))
        {
            return;
        }

        Assert.Empty(Directory.EnumerateFiles(workspace.StagingRoot, "*.zip", SearchOption.AllDirectories));
        Assert.Empty(Directory.EnumerateFiles(workspace.StagingRoot, "*.partial", SearchOption.AllDirectories));
    }
}
