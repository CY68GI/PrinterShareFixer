using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateApplierTests
{
    [Theory]
    [InlineData("v1.6.0", 1, 6, 0)]
    [InlineData("1.6.0", 1, 6, 0)]
    [InlineData("V2.0.1", 2, 0, 1)]
    public void ParseVersion_StableTag_ReturnsVersion(string text, int major, int minor, int build)
    {
        var version = UpdateChecker.ParseVersion(text);

        Assert.Equal(new Version(major, minor, build), version);
    }

    [Theory]
    [InlineData("v1.6.0-beta.1")]
    [InlineData("release")]
    [InlineData("")]
    [InlineData(null)]
    public void ParseVersion_PrereleaseOrInvalid_ReturnsNull(string? text)
    {
        Assert.Null(UpdateChecker.ParseVersion(text));
    }

    [Fact]
    public async Task ComputeSha256Async_ReturnsLowercaseHash()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "payload.bin");
        await File.WriteAllTextAsync(path, "abc");

        var hash = await UpdateDownloader.ComputeSha256Async(path, CancellationToken.None);

        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hash);
    }

    [Fact]
    public void ApplyDirectories_SuccessSwapsTargetAndRelaunches()
    {
        using var temp = new TempDirectory();
        var staged = CreateStagedProduct(temp, "new");
        var target = CreateProductDirectory(Path.Combine(temp.Path, "PrinterShareFixer-win-x64-requires-dotnet"), "old");
        File.WriteAllText(Path.Combine(staged, "new.txt"), "new");
        File.WriteAllText(Path.Combine(target, "old.txt"), "old");
        string? relaunched = null;

        var result = UpdateApplier.ApplyDirectories(
            staged,
            target,
            relaunch: true,
            _ => { },
            startApplication: path =>
            {
                relaunched = path;
                return true;
            });

        Assert.Null(result.RelaunchError);
        Assert.Equal(Path.Combine(target, "PrinterShareFixer.exe"), result.TargetApplicationPath);
        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "PrinterShareFixer.exe")));
        Assert.True(File.Exists(Path.Combine(target, "new.txt")));
        Assert.False(File.Exists(Path.Combine(target, "old.txt")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(result.BackupPath, "PrinterShareFixer.exe")));
        Assert.Equal(Path.Combine(target, "PrinterShareFixer.exe"), relaunched);
    }

    [Fact]
    public void ApplyDirectories_RelaunchFailure_ReturnsPartialSuccessAndKeepsInstalledFiles()
    {
        using var temp = new TempDirectory();
        var staged = CreateStagedProduct(temp, "new");
        var target = CreateProductDirectory(Path.Combine(temp.Path, "PrinterShareFixer-win-x64-requires-dotnet"), "old");

        var result = UpdateApplier.ApplyDirectories(
            staged,
            target,
            relaunch: true,
            _ => { },
            startApplication: _ => false);

        Assert.NotNull(result.RelaunchError);
        Assert.NotEqual(0, UpdateApplier.RestartFailedExitCode);
        Assert.NotEqual(1, UpdateApplier.RestartFailedExitCode);
        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "PrinterShareFixer.exe")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(result.BackupPath, "PrinterShareFixer.exe")));
    }

    [Fact]
    public void ApplyDirectories_SwitchFailure_RollsBackOriginalTarget()
    {
        using var temp = new TempDirectory();
        var staged = CreateStagedProduct(temp, "new");
        var target = CreateProductDirectory(Path.Combine(temp.Path, "PrinterShareFixer-win-x64-requires-dotnet"), "old");

        void MoveDirectory(string source, string destination)
        {
            if (source.Contains(".new-", StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("injected switch failure");
            }

            Directory.Move(source, destination);
        }

        Assert.Throws<IOException>(() => UpdateApplier.ApplyDirectories(
            staged,
            target,
            relaunch: false,
            _ => { },
            moveDirectory: MoveDirectory));

        Assert.Equal("old", File.ReadAllText(Path.Combine(target, "PrinterShareFixer.exe")));
        Assert.NotEmpty(Directory.EnumerateFiles(target, "PrinterShareFixer.exe", SearchOption.TopDirectoryOnly));
    }

    [Fact]
    public void ApplyDirectories_MovesOnlyExactLegacyCliSiblingIntoBackup()
    {
        using var temp = new TempDirectory();
        var staged = CreateStagedProduct(temp, "new");
        var target = CreateProductDirectory(Path.Combine(temp.Path, "PrinterShareFixer-win-x64-requires-dotnet"), "old");
        var legacy = Path.Combine(temp.Path, "psfix-cli-win-x64-requires-dotnet");
        var unrelated = Path.Combine(temp.Path, "psfix-cli-custom");
        Directory.CreateDirectory(legacy);
        Directory.CreateDirectory(unrelated);
        File.WriteAllText(Path.Combine(legacy, "psfix.exe"), "legacy");
        File.WriteAllText(Path.Combine(unrelated, "keep.txt"), "keep");

        var result = UpdateApplier.ApplyDirectories(staged, target, relaunch: false, _ => { });

        Assert.False(Directory.Exists(legacy));
        Assert.True(File.Exists(Path.Combine(result.BackupPath, "legacy-psfix-cli", "psfix.exe")));
        Assert.True(Directory.Exists(unrelated));
    }

    [Fact]
    public void ApplyDirectories_SwitchFailure_DoesNotMoveLegacyCliDirectory()
    {
        using var temp = new TempDirectory();
        var staged = CreateStagedProduct(temp, "new");
        var target = CreateProductDirectory(Path.Combine(temp.Path, "PrinterShareFixer-win-x64-requires-dotnet"), "old");
        var legacy = Path.Combine(temp.Path, "psfix-cli-win-x64-requires-dotnet");
        Directory.CreateDirectory(legacy);

        void MoveDirectory(string source, string destination)
        {
            if (source.Contains(".new-", StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("injected switch failure");
            }

            Directory.Move(source, destination);
        }

        Assert.Throws<IOException>(() => UpdateApplier.ApplyDirectories(
            staged,
            target,
            relaunch: false,
            _ => { },
            moveDirectory: MoveDirectory));

        Assert.True(Directory.Exists(legacy));
    }

    [Fact]
    public void ApplyDirectories_UpgradesPreviousTwoDirectoryPackageToUnifiedLayout()
    {
        using var temp = new TempDirectory();
        var staged = CreateStagedProduct(temp, "new");
        var target = CreateProductDirectory(Path.Combine(temp.Path, "PrinterShareFixer-win-x64-requires-dotnet"), "old");
        var legacy = Path.Combine(temp.Path, "psfix-cli-win-x64-requires-dotnet");
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(staged, "psfix.cmd"), "@echo off");
        File.WriteAllText(Path.Combine(staged, "运行前必读.txt"), "guide");
        File.WriteAllText(Path.Combine(staged, "RestartAgent.exe"), "supporting executable");
        File.WriteAllText(Path.Combine(legacy, "psfix.exe"), "old cli");

        var result = UpdateApplier.ApplyDirectories(staged, target, relaunch: false, _ => { });

        var primaryExecutables = Directory.EnumerateFiles(target, "PrinterShareFixer.exe", SearchOption.AllDirectories).ToList();
        Assert.Single(primaryExecutables);
        Assert.Equal(Path.Combine(target, "PrinterShareFixer.exe"), primaryExecutables[0]);
        Assert.True(File.Exists(Path.Combine(target, "psfix.cmd")));
        Assert.True(File.Exists(Path.Combine(target, "运行前必读.txt")));
        Assert.False(Directory.Exists(legacy));
        Assert.True(File.Exists(Path.Combine(result.BackupPath, "legacy-psfix-cli", "psfix.exe")));
    }

    [Fact]
    public void ApplyDirectories_RejectsArbitraryWritableTargetWithoutChangingIt()
    {
        using var temp = new TempDirectory();
        var staged = CreateStagedProduct(temp, "new");
        var target = Path.Combine(temp.Path, "ordinary-user-folder");
        Directory.CreateDirectory(target);
        var marker = Path.Combine(target, "important.txt");
        File.WriteAllText(marker, "keep");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            UpdateApplier.ApplyDirectories(staged, target, relaunch: false, _ => { }));

        Assert.Contains("目标目录缺少产品文件", exception.Message);
        Assert.Equal("keep", File.ReadAllText(marker));
        Assert.Empty(Directory.EnumerateDirectories(temp.Path, "*.old-*"));
        Assert.Empty(Directory.EnumerateDirectories(temp.Path, "*.new-*"));
    }

    [Fact]
    public void ApplyDirectories_RejectsStagingOutsideUpdateRoot()
    {
        using var temp = new TempDirectory();
        var staged = CreateProductDirectory(Path.Combine(temp.Path, "not-an-update-stage"), "new");
        var target = CreateProductDirectory(Path.Combine(temp.Path, "PrinterShareFixer-win-x64-requires-dotnet"), "old");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            UpdateApplier.ApplyDirectories(staged, target, relaunch: false, _ => { }));

        Assert.Contains("暂存目录必须位于应用的更新临时目录中", exception.Message);
        Assert.True(File.Exists(Path.Combine(target, "PrinterShareFixer.exe")));
    }

    private static string CreateStagedProduct(TempDirectory temp, string exeContent)
    {
        var path = Path.Combine(temp.StagingPath, "staged");
        return CreateProductDirectory(path, exeContent);
    }

    private static string CreateProductDirectory(string path, string exeContent)
    {
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "PrinterShareFixer.exe"), exeContent);
        File.WriteAllText(Path.Combine(path, "PrinterShareFixer.dll"), "dll");
        File.WriteAllText(Path.Combine(path, "PrinterShareFixer.runtimeconfig.json"), "{}");
        return path;
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Id = Guid.NewGuid().ToString("N");
            Path = Directory.CreateTempSubdirectory($"printer-share-fixer-test-{Id}-").FullName;
            StagingPath = System.IO.Path.Combine(UpdateDownloader.StagingRootDirectory, "tests", Id);
        }

        public string Id { get; }

        public string Path { get; }

        public string StagingPath { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }

            if (Directory.Exists(StagingPath))
            {
                Directory.Delete(StagingPath, recursive: true);
            }
        }
    }
}
