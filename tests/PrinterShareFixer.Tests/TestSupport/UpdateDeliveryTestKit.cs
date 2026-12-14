using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests.TestSupport;

internal sealed record TestPackage(byte[] Bytes, string Sha256, string Name)
{
    public long Size => Bytes.LongLength;
}

internal static class UpdateDeliveryTestKit
{
    public const string Repository = "CY68GI/PrinterShareFixer";
    public const string PackageName = "PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip";

    public static TestPackage CreatePackage(
        string executableContent = "MZ-new",
        string packageName = PackageName)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(archive, "PrinterShareFixer-win-x64/PrinterShareFixer.exe", executableContent);
            AddEntry(archive, "PrinterShareFixer-win-x64/PrinterShareFixer.dll", "managed");
            AddEntry(archive, "PrinterShareFixer-win-x64/PrinterShareFixer.runtimeconfig.json", "{}");
        }

        var bytes = stream.ToArray();
        return new TestPackage(
            bytes,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            packageName);
    }

    public static UpdateRelease CreateRelease(TestPackage package, string downloadUrl) => new(
        new Version(1, 7, 0),
        "v1.7.0",
        "v1.7.0",
        "integration fixture",
        [new UpdateAsset(package.Name, package.Size, package.Sha256, downloadUrl)],
        $"https://github.com/{Repository}/releases/tag/v1.7.0");

    public static string CreateGitHubMetadata(
        TestPackage package,
        string downloadUrl,
        string tag = "v1.7.0") => JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["tag_name"] = tag,
            ["name"] = $"Fixture {tag}",
            ["body"] = "Fixture release notes",
            ["html_url"] = $"https://github.com/{Repository}/releases/tag/{tag}",
            ["draft"] = false,
            ["prerelease"] = false,
            ["assets"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["name"] = package.Name,
                    ["browser_download_url"] = downloadUrl,
                    ["size"] = package.Size,
                    ["digest"] = $"sha256:{package.Sha256}",
                },
            },
        });

    public static string CreateGiteeMetadata(
        TestPackage package,
        string? downloadUrl = null,
        string tag = "v1.7.0") => JsonSerializer.Serialize(new Dictionary<string, object?>
    {
        ["id"] = 12345,
        ["tag_name"] = tag,
        ["name"] = $"Fixture {tag}",
        ["body"] = "Gitee transport fixture",
        ["prerelease"] = false,
        ["assets"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["name"] = package.Name,
                ["browser_download_url"] = downloadUrl
                    ?? $"https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/12345/download/{package.Name}",
                ["size"] = package.Size,
            },
        },
    });

    private static void AddEntry(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.SmallestSize);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}

internal sealed class UpdateIntegrationWorkspace : IDisposable
{
    public UpdateIntegrationWorkspace()
    {
        Id = Guid.NewGuid().ToString("N");
        Root = Directory.CreateTempSubdirectory($"psf-update-integration-{Id}-").FullName;
        StagingRoot = Path.Combine(UpdateDownloader.StagingRootDirectory, Id);
        ProductDirectory = CreateProductDirectory(Path.Combine(Root, "PrinterShareFixer-win-x64-requires-dotnet"), "old");
        SentinelPath = Path.Combine(ProductDirectory, "user-sentinel.txt");
        File.WriteAllText(SentinelPath, "unchanged");
    }

    public string Id { get; }

    public string Root { get; }

    public string StagingRoot { get; }

    public string ProductDirectory { get; }

    public string SentinelPath { get; }

    public string SentinelText => File.ReadAllText(SentinelPath);

    public string CreateProductDirectory(string path, string executableContent)
    {
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "PrinterShareFixer.exe"), executableContent);
        File.WriteAllText(Path.Combine(path, "PrinterShareFixer.dll"), "managed");
        File.WriteAllText(Path.Combine(path, "PrinterShareFixer.runtimeconfig.json"), "{}");
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }

        if (Directory.Exists(StagingRoot))
        {
            Directory.Delete(StagingRoot, recursive: true);
        }
    }
}
