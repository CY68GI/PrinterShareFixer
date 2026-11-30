using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateReleaseTests
{
    [Fact]
    public void FindPackage_FrameworkDependentInstall_PrefersRequiresDotnet()
    {
        var release = CreateRelease(
            new UpdateAsset("PrinterShareFixer-1.6.0-win-x64.zip", 1, null, "full"),
            new UpdateAsset("PrinterShareFixer-1.6.0-win-x64-requires-dotnet.zip", 1, null, "slim"));

        var asset = release.FindPackage(currentIsSelfContained: false);

        Assert.NotNull(asset);
        Assert.Contains("requires-dotnet", asset.Name);
    }

    [Fact]
    public void FindPackage_SelfContainedInstall_PrefersFullPackage()
    {
        var release = CreateRelease(
            new UpdateAsset("PrinterShareFixer-1.6.0-win-x64-requires-dotnet.zip", 1, null, "slim"),
            new UpdateAsset("PrinterShareFixer-1.6.0-win-x64.zip", 1, null, "full"));

        var asset = release.FindPackage(currentIsSelfContained: true);

        Assert.NotNull(asset);
        Assert.DoesNotContain("requires-dotnet", asset.Name);
    }

    [Fact]
    public void FindPackage_OnlyOnePackage_IsUsedAsFallback()
    {
        var release = CreateRelease(
            new UpdateAsset("PrinterShareFixer-1.6.0-win-x64.zip", 1, null, "full"));

        var asset = release.FindPackage(currentIsSelfContained: false);

        Assert.Equal("PrinterShareFixer-1.6.0-win-x64.zip", asset?.Name);
    }

    [Fact]
    public void FindPackage_NoZipAssets_ReturnsNull()
    {
        var release = CreateRelease(
            new UpdateAsset("PrinterShareFixer-1.6.0-win-x64.exe", 1, null, "exe"));

        Assert.Null(release.FindPackage(currentIsSelfContained: false));
    }

    private static UpdateRelease CreateRelease(params UpdateAsset[] assets) => new(
        new Version(1, 6, 0),
        "v1.6.0",
        "v1.6.0",
        string.Empty,
        assets,
        "https://example.invalid/release");
}
