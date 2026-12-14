using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateDeliveryDiagnosticsTests
{
    [Fact]
    public async Task DownloadProgress_ShowsGitHubAttemptAndIntegrity()
    {
        var package = CreatePackage();
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(package),
        }));
        using var client = new HttpClient(handler);
        var progress = new SynchronousProgress<UpdateDownloadProgress>();
        var attempts = new List<UpdateDownloadAttempt>();
        var staging = Path.Combine(Path.GetTempPath(), $"PrinterShareFixer-progress-test-{Guid.NewGuid():N}");

        try
        {
            _ = await GitHubUpdateDownloader.DownloadAndStageAsync(
                CreateRelease(package),
                currentIsSelfContained: false,
                client,
                new UpdateDownloadOptions { StagingRootDirectory = staging },
                progress,
                attempts.Add);

            var singleAttempt = Assert.Single(attempts);
            Assert.True(singleAttempt.Succeeded);
            Assert.Equal(
                "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip",
                singleAttempt.SanitizedUrl);
            Assert.Contains(progress.Values, update =>
                UpdateProgressFormatter.Format(update).Contains("正在从 GitHub 下载", StringComparison.Ordinal));
            Assert.Contains(progress.Values, update =>
                update.IntegrityResult == "SHA-256"
                && UpdateProgressFormatter.Format(update).Contains("完整性：SHA-256", StringComparison.Ordinal));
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
    public void UrlSanitizer_RemovesCredentialsQueryAndFragment()
    {
        var safe = UpdateUrlSanitizer.SanitizeForDisplay(
            "https://user:password@github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/package.zip?token=secret#fragment");

        Assert.Equal(
            "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/package.zip",
            safe);
    }

    private static UpdateRelease CreateRelease(byte[] package)
    {
        const string name = "PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip";
        return new UpdateRelease(
            new Version(1, 7, 0),
            "v1.7.0",
            "v1.7.0",
            string.Empty,
            [new UpdateAsset(
                name,
                package.LongLength,
                Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant(),
                $"https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/{name}")],
            "https://github.com/CY68GI/PrinterShareFixer/releases/tag/v1.7.0");
    }

    private static byte[] CreatePackage()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(archive, "PrinterShareFixer-win-x64/PrinterShareFixer.exe", "MZ");
            AddEntry(archive, "PrinterShareFixer-win-x64/PrinterShareFixer.dll", "managed");
            AddEntry(archive, "PrinterShareFixer-win-x64/PrinterShareFixer.runtimeconfig.json", "{}");
        }

        return stream.ToArray();
    }

    private static void AddEntry(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    private sealed class SynchronousProgress<T> : IProgress<T>
    {
        public List<T> Values { get; } = [];

        public void Report(T value) => Values.Add(value);
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(request, cancellationToken);
    }
}
