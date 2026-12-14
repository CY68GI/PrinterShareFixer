using System.Net;
using System.Net.Http;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateTransportPolicyTests
{
    private const string Repository = "CY68GI/PrinterShareFixer";
    private const string GiteeRepository = "CY68EWZRY/PrinterShareFixer";
    private const string AssetName = "PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip";

    [Fact]
    public void CanonicalProviderUrls_AreAcceptedOnlyByTheirProvider()
    {
        var github = $"https://github.com/{Repository}/releases/download/v1.7.0/{AssetName}";
        var gitee = $"https://gitee.com/{GiteeRepository}/attach_files/42/download/{AssetName}";

        Assert.True(UpdateTransportPolicy.TryCreateGitHubTransport(github, Repository, "v1.7.0", AssetName, out var githubTransport));
        Assert.True(UpdateTransportPolicy.TryCreateGiteeTransport(gitee, GiteeRepository, AssetName, out var giteeTransport));
        Assert.Equal(UpdateTransportProvider.GitHub, githubTransport.Provider);
        Assert.Equal(UpdateTransportProvider.Gitee, giteeTransport.Provider);
        Assert.False(UpdateTransportPolicy.TryCreateGiteeTransport(github, GiteeRepository, AssetName, out _));
        Assert.False(UpdateTransportPolicy.TryCreateGitHubTransport(gitee, Repository, "v1.7.0", AssetName, out _));
    }

    [Theory]
    [InlineData("http://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/file.zip")]
    [InlineData("https://example.invalid/CY68GI/PrinterShareFixer/releases/download/v1.7.0/file.zip")]
    [InlineData("https://user:secret@github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/file.zip")]
    [InlineData("https://github.com/someone/PrinterShareFixer/releases/download/v1.7.0/file.zip")]
    [InlineData("https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/other.zip")]
    public void NonCanonicalGitHubUrl_IsRejected(string url)
    {
        Assert.False(UpdateTransportPolicy.TryCreateGitHubTransport(url, Repository, "v1.7.0", AssetName, out _));
    }

    [Theory]
    [InlineData("https://release-assets.githubusercontent.com/releases/package.zip", false)]
    [InlineData("https://objects.githubusercontent.com/package.zip", false)]
    [InlineData("https://file.gitee.com/releases/package.zip", true)]
    [InlineData("https://assets.gitee.com/package.zip", true)]
    [InlineData("https://example.invalid/package.zip", false)]
    [InlineData("http://file.gitee.com/package.zip", false)]
    [InlineData("https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/file.zip", false)]
    public void GiteeRedirectValidation_FailsClosedOutsideGiteeDomains(string url, bool expected)
    {
        Assert.Equal(expected, UpdateTransportPolicy.IsTrustedRedirect(UpdateTransportProvider.Gitee, new Uri(url)));
    }

    [Fact]
    public async Task GiteeTrustedRedirect_IsFollowed()
    {
        var handler = new RedirectHandler(
            new[]
            {
                new HttpResponseMessage(HttpStatusCode.Redirect)
                {
                    Headers = { Location = new Uri("https://file.gitee.com/objects/package.zip") },
                },
            },
            finalResponse: new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);

        using var response = await UpdateTransportPolicy.SendAsync(
            client,
            CreateGiteeTransport(),
            HttpMethod.Get,
            HttpCompletionOption.ResponseHeadersRead,
            configureRequest: null,
            CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task GiteeUntrustedOrDowngradeRedirect_IsRejectedBeforeFollowing()
    {
        foreach (var location in new[] { "https://example.invalid/file.zip", "http://gitee.com/file.zip" })
        {
            var handler = new RedirectHandler(
                new[]
                {
                    new HttpResponseMessage(HttpStatusCode.Redirect)
                    {
                        Headers = { Location = new Uri(location) },
                    },
                },
                finalResponse: null);
            using var client = new HttpClient(handler);

            var exception = await Assert.ThrowsAsync<UpdatePackageValidationException>(() =>
                UpdateTransportPolicy.SendAsync(
                    client,
                    CreateGiteeTransport(),
                    HttpMethod.Get,
                    HttpCompletionOption.ResponseHeadersRead,
                    configureRequest: null,
                    CancellationToken.None));

            Assert.Equal(UpdateIntegrityFailureCategories.InvalidRedirect, exception.FailureCategory);
            Assert.Single(handler.Requests);
        }
    }

    [Fact]
    public async Task SixGiteeRedirects_AreRejected()
    {
        var redirects = Enumerable.Range(0, 6)
            .Select(index => new HttpResponseMessage(HttpStatusCode.Redirect)
            {
                Headers = { Location = new Uri($"https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/{index + 1}/download/redirect.zip") },
            })
            .ToArray();
        var handler = new RedirectHandler(redirects, finalResponse: null);
        using var client = new HttpClient(handler);

        var exception = await Assert.ThrowsAsync<UpdatePackageValidationException>(() =>
            UpdateTransportPolicy.SendAsync(
                client,
                CreateGiteeTransport(),
                HttpMethod.Get,
                HttpCompletionOption.ResponseHeadersRead,
                configureRequest: null,
                CancellationToken.None));

        Assert.Equal(UpdateIntegrityFailureCategories.InvalidRedirect, exception.FailureCategory);
        Assert.Equal(6, handler.Requests.Count);
    }

    [Fact]
    public async Task RedirectWithoutLocation_IsRejected()
    {
        var handler = new RedirectHandler(
            new[] { new HttpResponseMessage(HttpStatusCode.Redirect) },
            finalResponse: null);
        using var client = new HttpClient(handler);

        var exception = await Assert.ThrowsAsync<UpdatePackageValidationException>(() =>
            UpdateTransportPolicy.SendAsync(
                client,
                CreateGiteeTransport(),
                HttpMethod.Get,
                HttpCompletionOption.ResponseHeadersRead,
                configureRequest: null,
                CancellationToken.None));

        Assert.Equal(UpdateIntegrityFailureCategories.InvalidRedirect, exception.FailureCategory);
    }

    private static UpdateTransport CreateGiteeTransport()
    {
        Assert.True(UpdateTransportPolicy.TryCreateGiteeTransport(
            $"https://gitee.com/{GiteeRepository}/attach_files/42/download/{AssetName}",
            GiteeRepository,
            AssetName,
            out var transport));
        return transport;
    }

    private sealed class RedirectHandler(
        IReadOnlyList<HttpResponseMessage> redirects,
        HttpResponseMessage? finalResponse) : HttpMessageHandler
    {
        private int _index;

        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request.RequestUri!);
            if (_index < redirects.Count)
            {
                return Task.FromResult(redirects[_index++]);
            }

            return Task.FromResult(finalResponse ?? new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }
}
