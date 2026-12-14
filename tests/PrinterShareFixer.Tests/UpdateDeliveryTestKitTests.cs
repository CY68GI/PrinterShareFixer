using System.IO.Compression;
using PrinterShareFixer.Core.Update;
using PrinterShareFixer.Tests.TestSupport;

namespace PrinterShareFixer.Tests;

public sealed class UpdateDeliveryTestKitTests
{
    [Fact]
    public void GitHubMetadataAndPackageHelpers_AreValid()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var release = UpdateDeliveryTestKit.CreateRelease(
            package,
            UpdateIntegrationRoutes.CanonicalAssetUrl(package));
        var metadata = UpdateDeliveryTestKit.CreateGitHubMetadata(package, release.Assets[0].DownloadUrl);

        var parsed = GitHubReleaseMetadataConverter.Convert(metadata, UpdateDeliveryTestKit.Repository);

        Assert.NotNull(parsed);
        Assert.Equal(package.Sha256, parsed.Assets[0].Sha256);
        Assert.Equal("Fixture release notes", parsed.Notes);
    }

    [Fact]
    public void PackageHelper_ContainsUnsignedExecutable()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        using var archive = new ZipArchive(new MemoryStream(package.Bytes), ZipArchiveMode.Read);

        Assert.NotNull(archive.GetEntry("PrinterShareFixer-win-x64/PrinterShareFixer.exe"));
        Assert.NotNull(archive.GetEntry("PrinterShareFixer-win-x64/PrinterShareFixer.dll"));
    }

    [Fact]
    public void Workspace_CreatesExpectedFixtureAndCleansUp()
    {
        using var workspace = new UpdateIntegrationWorkspace();

        Assert.Equal("unchanged", workspace.SentinelText);
        Assert.True(Directory.Exists(workspace.Root));
        Assert.True(Directory.Exists(workspace.ProductDirectory));

        var root = workspace.Root;
        var staging = workspace.StagingRoot;
        workspace.Dispose();
        Assert.False(Directory.Exists(root));
        Assert.False(Directory.Exists(staging));
    }
}
