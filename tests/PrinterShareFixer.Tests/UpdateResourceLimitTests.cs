using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateResourceLimitTests
{
    private const string Repository = "CY68GI/PrinterShareFixer";
    private const string AssetName = "PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip";

    [Fact]
    public async Task Download_ContentLengthOverLimit_IsRejectedAndPartialFileIsDeleted()
    {
        var content = new byte[256];
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(content),
        }));
        var staging = CreateTempPath("download-limit");

        try
        {
            var exception = await RunExpectFailure(
                handler,
                CreateRelease(content, declaredSize: 1),
                new UpdateDownloadOptions
                {
                    StagingRootDirectory = staging,
                    MaximumDownloadBytes = 100,
                });

            Assert.Equal(UpdateIntegrityFailureCategories.DownloadTooLarge, exception.FailureCategory);
            Assert.False(Directory.Exists(staging) &&
                Directory.EnumerateFiles(staging, "*.partial", SearchOption.AllDirectories).Any());
        }
        finally
        {
            Cleanup(staging);
        }
    }

    [Fact]
    public async Task Zip_ExtractedSizeOverLimit_IsRejectedBeforeAnyFilesAreInstalled()
    {
        var package = CreateZip(("PrinterShareFixer-win-x64/PrinterShareFixer.exe", new byte[4096]));
        var handler = ContentHandler(package);
        var staging = CreateTempPath("zip-size-limit");
        var product = CreateTempPath("product-sentinel");
        Directory.CreateDirectory(product);
        var sentinel = Path.Combine(product, "user-file.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        try
        {
            var exception = await RunExpectFailure(
                handler,
                CreateRelease(package),
                new UpdateDownloadOptions
                {
                    StagingRootDirectory = staging,
                    MaximumExtractedBytes = 1024,
                });

            Assert.Equal(UpdateIntegrityFailureCategories.ExtractedSizeExceeded, exception.FailureCategory);
            Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
        }
        finally
        {
            Cleanup(staging);
            Cleanup(product);
        }
    }

    [Fact]
    public async Task Zip_TooManyEntries_IsRejected()
    {
        var package = CreateZip(
            ("PrinterShareFixer-win-x64/PrinterShareFixer.exe", [0x4d, 0x5a]),
            ("PrinterShareFixer-win-x64/one.dll", [0x01]),
            ("PrinterShareFixer-win-x64/two.dll", [0x02]));
        var staging = CreateTempPath("zip-count-limit");

        try
        {
            var exception = await RunExpectFailure(
                ContentHandler(package),
                CreateRelease(package),
                new UpdateDownloadOptions
                {
                    StagingRootDirectory = staging,
                    MaximumExtractedFiles = 2,
                });

            Assert.Equal(UpdateIntegrityFailureCategories.ExtractedFileCountExceeded, exception.FailureCategory);
        }
        finally
        {
            Cleanup(staging);
        }
    }

    [Fact]
    public async Task Zip_PathTraversal_IsRejectedWithoutWritingOutsideArchiveRoot()
    {
        var package = CreateZip(
            ("PrinterShareFixer-win-x64/PrinterShareFixer.exe", [0x4d, 0x5a]),
            ("../escaped.txt", [0x45]));
        var staging = CreateTempPath("zip-path-limit");
        var escapedFile = Path.Combine(Path.GetDirectoryName(staging)!, "escaped.txt");

        try
        {
            var exception = await RunExpectFailure(
                ContentHandler(package),
                CreateRelease(package),
                new UpdateDownloadOptions { StagingRootDirectory = staging });

            Assert.Equal(UpdateIntegrityFailureCategories.UnsafeArchivePath, exception.FailureCategory);
            Assert.False(File.Exists(escapedFile));
        }
        finally
        {
            Cleanup(staging);
            if (File.Exists(escapedFile))
            {
                File.Delete(escapedFile);
            }
        }
    }

    private static async Task<UpdateDownloadException> RunExpectFailure(
        HttpMessageHandler handler,
        UpdateRelease release,
        UpdateDownloadOptions options)
    {
        using var client = new HttpClient(handler);
        return await Assert.ThrowsAsync<UpdateDownloadException>(() =>
            GitHubUpdateDownloader.DownloadAndStageAsync(
                release,
                currentIsSelfContained: false,
                client,
                options));
    }

    private static UpdateRelease CreateRelease(byte[] package, long? declaredSize = null) => new(
        new Version(1, 7, 0),
        "v1.7.0",
        "v1.7.0",
        string.Empty,
        [new UpdateAsset(
            AssetName,
            declaredSize ?? package.LongLength,
            Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant(),
            $"https://github.com/{Repository}/releases/download/v1.7.0/{AssetName}")],
        $"https://github.com/{Repository}/releases/tag/v1.7.0");

    private static StubHandler ContentHandler(byte[] content) => new((_, _) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(content),
        }));

    private static byte[] CreateZip(params (string Name, byte[] Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name, CompressionLevel.SmallestSize);
                using var target = entry.Open();
                target.Write(content);
            }
        }

        return stream.ToArray();
    }

    private static string CreateTempPath(string purpose) =>
        Path.Combine(Path.GetTempPath(), $"PrinterShareFixer-{purpose}-{Guid.NewGuid():N}");

    private static void Cleanup(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(request, cancellationToken);
    }
}
