using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateTransportModelTests
{
    private const string Sha256 = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    [Fact]
    public void GitHubOnlyAsset_ExposesOnlyGitHubTransportAndKeepsTrustedIdentity()
    {
        var asset = CreateAsset();

        Assert.Equal(UpdateTransportProvider.GitHub, asset.GitHubTransport.Provider);
        Assert.Equal("GitHub", asset.GitHubTransport.DisplayName);
        Assert.Null(asset.GiteeTransport);
        Assert.Equal("v1.8.0", CreateRelease(asset).TagName);
        Assert.Equal(Sha256, asset.Sha256);
    }

    [Fact]
    public void GiteeCandidate_CannotReplaceTrustedReleaseIdentityOrHash()
    {
        var trusted = CreateAsset();
        var withGitee = trusted with
        {
            GiteeTransport = new UpdateTransport(
                UpdateTransportProvider.Gitee,
                new Uri("https://gitee.com/example/repository/attach_files/42/download/package.zip")),
        };

        Assert.Equal(trusted.Name, withGitee.Name);
        Assert.Equal(trusted.SizeBytes, withGitee.SizeBytes);
        Assert.Equal(trusted.Sha256, withGitee.Sha256);
        Assert.Equal(trusted.DownloadUrl, withGitee.DownloadUrl);
        Assert.Equal(UpdateTransportProvider.Gitee, withGitee.GiteeTransport?.Provider);
        Assert.Equal("v1.8.0", CreateRelease(withGitee).TagName);
    }

    private static UpdateAsset CreateAsset() => new(
        "PrinterShareFixer-1.8.0-win-x64-requires-dotnet.zip",
        1234,
        Sha256,
        "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.8.0/PrinterShareFixer-1.8.0-win-x64-requires-dotnet.zip");

    private static UpdateRelease CreateRelease(UpdateAsset asset) => new(
        new Version(1, 8, 0),
        "v1.8.0",
        "v1.8.0",
        string.Empty,
        [asset],
        "https://github.com/CY68GI/PrinterShareFixer/releases/tag/v1.8.0");
}
