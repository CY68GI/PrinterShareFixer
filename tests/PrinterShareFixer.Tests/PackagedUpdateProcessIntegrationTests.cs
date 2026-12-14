using System.Diagnostics;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

[Trait("Category", "UpdateIntegration")]
[Collection("UpdateIntegration")]
public sealed class PackagedUpdateProcessIntegrationTests
{
    [Fact]
    public async Task FrameworkDependentProduct_RealUpdateProcessReplacesDirectoryAndCreatesBackup()
    {
        var id = Guid.NewGuid().ToString("N");
        var staged = Path.Combine(UpdateDownloader.StagingRootDirectory, $"process-{id}");
        var installationRoot = Path.Combine(Path.GetTempPath(), $"PrinterShareFixer-process-test-{id}");
        var target = Path.Combine(installationRoot, "PrinterShareFixer-win-x64-requires-dotnet");

        try
        {
            CopyProduct(ProductDirectory, staged);
            CopyProduct(ProductDirectory, target);
            await File.WriteAllTextAsync(Path.Combine(staged, "version.txt"), "new-version");
            await File.WriteAllTextAsync(Path.Combine(target, "version.txt"), "old-version");

            var executable = Path.Combine(staged, "PrinterShareFixer.exe");
            var startInfo = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                WorkingDirectory = staged,
            };
            startInfo.ArgumentList.Add("--apply-update");
            startInfo.ArgumentList.Add(staged);
            startInfo.ArgumentList.Add("--target");
            startInfo.ArgumentList.Add(target);
            startInfo.ArgumentList.Add("--no-relaunch");

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start packaged updater.");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            Assert.Equal(0, process.ExitCode);
            Assert.Equal("new-version", await File.ReadAllTextAsync(Path.Combine(target, "version.txt")));
            Assert.True(File.Exists(Path.Combine(target, "PrinterShareFixer.exe")));

            var backup = Assert.Single(
                Directory.EnumerateDirectories(installationRoot, "PrinterShareFixer-win-x64-requires-dotnet.old-*"));
            Assert.Equal("old-version", await File.ReadAllTextAsync(Path.Combine(backup, "version.txt")));
        }
        finally
        {
            DeleteDirectory(staged);
            DeleteDirectory(installationRoot);
        }
    }

    [Fact]
    public async Task InstalledButRelaunchFailed_ReturnsRestartFailedExitCodeAndKeepsUpgrade()
    {
        var id = Guid.NewGuid().ToString("N");
        var staged = Path.Combine(UpdateDownloader.StagingRootDirectory, $"relaunch-{id}");
        var installationRoot = Path.Combine(Path.GetTempPath(), $"PrinterShareFixer-relaunch-test-{id}");
        var target = Path.Combine(installationRoot, "PrinterShareFixer-win-x64-requires-dotnet");

        try
        {
            CopyProduct(ProductDirectory, staged);
            CopyProduct(ProductDirectory, target);
            await File.WriteAllTextAsync(Path.Combine(staged, "version.txt"), "new-version");
            await File.WriteAllTextAsync(Path.Combine(target, "version.txt"), "old-version");

            // A malformed replacement executable makes Process.Start fail after the directory switch.
            await File.WriteAllBytesAsync(Path.Combine(staged, "PrinterShareFixer.exe"), [0x4D, 0x5A]);

            var startInfo = new ProcessStartInfo(Path.Combine(ProductDirectory, "PrinterShareFixer.exe"))
            {
                UseShellExecute = false,
                WorkingDirectory = ProductDirectory,
            };
            startInfo.Environment["PSF_TEST_SUPPRESS_UPDATE_DIALOGS"] = "1";
            startInfo.ArgumentList.Add("--apply-update");
            startInfo.ArgumentList.Add(staged);
            startInfo.ArgumentList.Add("--target");
            startInfo.ArgumentList.Add(target);

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start packaged updater.");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            Assert.Equal(UpdateApplier.RestartFailedExitCode, process.ExitCode);
            Assert.Equal("new-version", await File.ReadAllTextAsync(Path.Combine(target, "version.txt")));
            var backup = Assert.Single(
                Directory.EnumerateDirectories(installationRoot, "PrinterShareFixer-win-x64-requires-dotnet.old-*"));
            Assert.Equal("old-version", await File.ReadAllTextAsync(Path.Combine(backup, "version.txt")));
        }
        finally
        {
            DeleteDirectory(staged);
            DeleteDirectory(installationRoot);
        }
    }

    private static string ProductDirectory =>
        Path.GetDirectoryName(typeof(ApplicationEntryPoint).Assembly.Location)
        ?? throw new InvalidOperationException("Unable to locate the framework-dependent product directory.");

    private static void CopyProduct(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.TopDirectoryOnly))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
        }
    }

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
