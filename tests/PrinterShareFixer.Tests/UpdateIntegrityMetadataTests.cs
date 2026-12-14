using System.Net;
using System.Net.Http;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateIntegrityMetadataTests
{
    [Theory]
    [InlineData(null, UpdateIntegrityFailureCategories.TrustedHashMissing)]
    [InlineData("not-a-hash", UpdateIntegrityFailureCategories.TrustedHashMalformed)]
    [InlineData("0123456789abcdef", UpdateIntegrityFailureCategories.TrustedHashTruncated)]
    public async Task Download_InvalidTrustedHash_IsRejectedBeforeAnyRequest(
        string? sha256,
        string expectedCategory)
    {
        var calls = 0;
        var handler = new StubHandler((_, _) =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath();

        try
        {
            var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                GitHubUpdateDownloader.DownloadAndStageAsync(
                    CreateRelease(sha256),
                    currentIsSelfContained: false,
                    client,
                    new UpdateDownloadOptions { StagingRootDirectory = staging }));

            Assert.Equal(expectedCategory, exception.FailureCategory);
            Assert.Empty(exception.Attempts);
            Assert.Equal(0, calls);
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Download_HashMismatch_DeletesPackageAndReportsStableCategory()
    {
        var bytes = CreatePackage();
        var wrongHash = new string('A', 64);
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(bytes),
        }));
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath();

        try
        {
            var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                GitHubUpdateDownloader.DownloadAndStageAsync(
                    CreateRelease(wrongHash),
                    currentIsSelfContained: false,
                    client,
                    new UpdateDownloadOptions { StagingRootDirectory = staging }));

            var attempt = Assert.Single(exception.Attempts);
            Assert.Equal(UpdateDownloadAttemptState.IntegrityFailure, attempt.State);
            Assert.Equal(UpdateIntegrityFailureCategories.Sha256Mismatch, attempt.FailureCategory);
            Assert.False(Directory.Exists(staging) &&
                Directory.EnumerateFiles(staging, "*.partial", SearchOption.AllDirectories).Any());
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static UpdateRelease CreateRelease(string? sha256)
    {
        const string name = "PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip";
        return new UpdateRelease(
            new Version(1, 7, 0),
            "v1.7.0",
            "v1.7.0",
            string.Empty,
            [new UpdateAsset(
                name,
                1,
                sha256,
                $"https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/{name}")],
            "https://github.com/CY68GI/PrinterShareFixer/releases/tag/v1.7.0");
    }

    private static byte[] CreatePackage() => [0x50, 0x4b, 0x03, 0x04, 0x00];

    private static string CreateStagingPath() =>
        Path.Combine(Path.GetTempPath(), $"PrinterShareFixer-integrity-test-{Guid.NewGuid():N}");

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(request, cancellationToken);
    }
}
