using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using PrinterShareFixer.Core.Update;
using PrinterShareFixer.Tests.TestSupport;

namespace PrinterShareFixer.Tests;

public sealed class GitHubOnlyUpdateTests
{
    [Fact]
    public async Task TrustedGitHubAssetRedirect_IsFollowedAndStaged()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var handler = new RedirectHandler(
            package.Bytes,
            "https://release-assets.githubusercontent.com/releases/v1.7.0/package.zip");
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath();

        try
        {
            var staged = await GitHubUpdateDownloader.DownloadAndStageAsync(
                UpdateDeliveryTestKit.CreateRelease(package, UpdateIntegrationRoutes.CanonicalAssetUrl(package)),
                currentIsSelfContained: false,
                client,
                new UpdateDownloadOptions { StagingRootDirectory = staging });

            Assert.True(File.Exists(Path.Combine(staged.AppDirectory, "PrinterShareFixer.exe")));
            Assert.Equal(2, handler.RequestUris.Count);
            Assert.Equal("github.com", handler.RequestUris[0].Host);
            Assert.Equal("release-assets.githubusercontent.com", handler.RequestUris[1].Host);
        }
        finally
        {
            Cleanup(staging);
        }
    }

    [Fact]
    public async Task UntrustedRedirect_IsRejectedBeforePackageIsWritten()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var handler = new RedirectHandler(package.Bytes, "https://example.invalid/package.zip");
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath();

        try
        {
            var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                GitHubUpdateDownloader.DownloadAndStageAsync(
                    UpdateDeliveryTestKit.CreateRelease(package, UpdateIntegrationRoutes.CanonicalAssetUrl(package)),
                    currentIsSelfContained: false,
                    client,
                    new UpdateDownloadOptions { StagingRootDirectory = staging }));

            Assert.Equal(UpdateIntegrityFailureCategories.InvalidRedirect, exception.FailureCategory);
            Assert.Single(handler.RequestUris);
            Assert.False(Directory.Exists(staging)
                && Directory.EnumerateFiles(staging, "*.partial", SearchOption.AllDirectories).Any());
        }
        finally
        {
            Cleanup(staging);
        }
    }

    [Fact]
    public async Task SixTrustedRedirects_AreRejected()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var locations = Enumerable.Range(0, 6)
            .Select(index => $"https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/redirect-{index}.zip")
            .ToArray();
        var handler = new RedirectHandler(package.Bytes, locations);
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath();

        try
        {
            var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                GitHubUpdateDownloader.DownloadAndStageAsync(
                    UpdateDeliveryTestKit.CreateRelease(package, UpdateIntegrationRoutes.CanonicalAssetUrl(package)),
                    currentIsSelfContained: false,
                    client,
                    new UpdateDownloadOptions { StagingRootDirectory = staging }));

            Assert.Equal(UpdateIntegrityFailureCategories.InvalidRedirect, exception.FailureCategory);
            Assert.Equal(6, handler.RequestUris.Count);
        }
        finally
        {
            Cleanup(staging);
        }
    }

    [Fact]
    public async Task PackageMissingRequiredProductFiles_IsRejectedAfterHashValidation()
    {
        var package = CreatePackageWithoutManagedFiles();
        var handler = new RedirectHandler(package.Bytes);
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath();

        try
        {
            var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                GitHubUpdateDownloader.DownloadAndStageAsync(
                    UpdateDeliveryTestKit.CreateRelease(package, UpdateIntegrationRoutes.CanonicalAssetUrl(package)),
                    currentIsSelfContained: false,
                    client,
                    new UpdateDownloadOptions { StagingRootDirectory = staging }));

            Assert.Equal("MissingProductFile", exception.FailureCategory);
        }
        finally
        {
            Cleanup(staging);
        }
    }

    [Fact]
    public async Task ApiTimeout_IsReportedAsManualDownloadFailureInsteadOfThrowing()
    {
        using var client = new HttpClient(new TimeoutHandler());

        var result = await UpdateChecker.CheckAsync(
            client,
            DateTimeOffset.UtcNow,
            CancellationToken.None,
            new Uri("https://api.github.com/repos/CY68GI/PrinterShareFixer/releases/latest"));

        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
        Assert.Contains(UpdateChecker.ReleasesPageUrl, result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SourceTree_ContainsNoRemovedUpdateSourceOrSigningDependencies()
    {
        var root = FindRepositoryRoot();
        string[] forbidden =
        [
            "UpdateSource",
            "UpdatePreferences",
            "ResilientUpdateDownloadCoordinator",
            "SignedUpdateManifest",
            "UpdateManifestPublicKeyRegistry",
            "PSF_UPDATE_MIRROR",
            "PSF_UPDATE_MIRRORS",
            "PSF_UPDATE_SIGNING",
            "latest.json",
            "update-public-keys",
            "source-policy",
            "--mirror",
        ];

        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (var token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    private static TestPackage CreatePackageWithoutManagedFiles()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry("PrinterShareFixer-win-x64/PrinterShareFixer.exe").Open());
            writer.Write("MZ");
        }

        var bytes = stream.ToArray();
        return new TestPackage(
            bytes,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            UpdateDeliveryTestKit.PackageName);
    }

    private static string CreateStagingPath() =>
        Path.Combine(Path.GetTempPath(), $"PrinterShareFixer-github-only-{Guid.NewGuid():N}");

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PrinterShareFixer.sln")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Unable to locate the repository root.");
    }

    private static void Cleanup(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private sealed class RedirectHandler(byte[] content, params string[] locations) : HttpMessageHandler
    {
        private int _requestIndex;

        public List<Uri> RequestUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUris.Add(request.RequestUri!);
            cancellationToken.ThrowIfCancellationRequested();

            if (_requestIndex < locations.Length)
            {
                var response = new HttpResponseMessage(HttpStatusCode.Redirect);
                response.Headers.Location = new Uri(locations[_requestIndex++]);
                return Task.FromResult(response);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(content),
            });
        }
    }

    private sealed class TimeoutHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromException<HttpResponseMessage>(
                new TaskCanceledException("test timeout"));
    }
}
