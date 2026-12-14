using System.Diagnostics;
using System.Text;

namespace PrinterShareFixer.Tests;

public sealed class CliProcessTests
{
    [Fact]
    public async Task Help_PrintsCommandHelpAndExitsZero()
    {
        var result = await RunCliAsync("help");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("打印机共享修复工具 - 命令行版", result.StandardOutput);
        Assert.Contains("--json", result.StandardOutput, StringComparison.Ordinal);
        Assert.Contains("130=用户取消", result.StandardOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("--source-policy", result.StandardOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("--mirror", result.StandardOutput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Version_PrintsVersionAndExitsZero()
    {
        var result = await RunCliAsync("version");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("打印机共享修复工具", result.StandardOutput);
        Assert.Contains("v1.7.0", result.StandardOutput);
    }

    [Fact]
    public async Task Plan_PrintsProviderPlanAndExitsZero()
    {
        var result = await RunCliAsync("plan", "win10-provider");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("修复方案：", result.StandardOutput);
        Assert.Contains("本机接有打印机", result.StandardOutput);
    }

    [Fact]
    public async Task UnknownCommand_PrintsErrorAndExitsOne()
    {
        var result = await RunCliAsync("unknown-command");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("未知命令", result.StandardError);
    }

    [Theory]
    [InlineData("plan")]
    [InlineData("run")]
    public async Task MissingRequiredArgument_PrintsErrorAndExitsOne(string command)
    {
        var result = await RunCliAsync(command);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("请指定方案", result.StandardError);
    }

    [Fact]
    public async Task Cancellation_TerminatesLongRunningCommandWithExit130()
    {
        var result = await RunCliAsync(
            TimeSpan.FromSeconds(30),
            new Dictionary<string, string?> { ["PSF_TEST_CANCEL_AFTER_MS"] = "250" },
            "diag", "--role", "provider");

        Assert.Equal(130, result.ExitCode);
        Assert.Contains("操作已取消", result.StandardError);
    }

    [Theory]
    [InlineData("--source-policy", "auto")]
    [InlineData("--mirror", "https://mirror.example/{asset}")]
    public async Task Update_RemovedSourceOptionWithJson_ExitsTwoAndEmitsOnlyJson(
        string option,
        string value)
    {
        var result = await RunCliAsync("update", option, value, "--json");

        Assert.Equal(2, result.ExitCode);
        Assert.True(string.IsNullOrWhiteSpace(result.StandardError));
        using var document = System.Text.Json.JsonDocument.Parse(result.StandardOutput);
        Assert.Equal("invalid-arguments", document.RootElement.GetProperty("status").GetString());
        Assert.Equal(2, document.RootElement.GetProperty("exitCode").GetInt32());
        Assert.Contains(option, document.RootElement.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_CancellationWithJson_EmitsOneJsonDocument()
    {
        var result = await RunCliAsync(
            TimeSpan.FromSeconds(30),
            new Dictionary<string, string?> { ["PSF_TEST_CANCEL_AFTER_MS"] = "1" },
            "update",
            "--json");

        Assert.Equal(130, result.ExitCode);
        Assert.True(string.IsNullOrWhiteSpace(result.StandardError));
        using var document = System.Text.Json.JsonDocument.Parse(result.StandardOutput);
        Assert.Equal("canceled", document.RootElement.GetProperty("status").GetString());
        Assert.Equal(130, document.RootElement.GetProperty("exitCode").GetInt32());
    }

    private static Task<ProcessOutput> RunCliAsync(params string[] arguments) =>
        RunCliAsync(TimeSpan.FromSeconds(30), environment: null, arguments);

    private static async Task<ProcessOutput> RunCliAsync(
        TimeSpan timeout,
        IReadOnlyDictionary<string, string?>? environment,
        params string[] arguments)
    {
        var assemblyPath = typeof(ApplicationEntryPoint).Assembly.Location;
        var productDirectory = Path.GetDirectoryName(assemblyPath)!;
        var executablePath = Path.Combine(productDirectory, "PrinterShareFixer.exe");
        var useExecutable = File.Exists(executablePath);
        var startInfo = new ProcessStartInfo(useExecutable ? executablePath : "dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = productDirectory,
        };
        if (!useExecutable)
        {
            startInfo.ArgumentList.Add(assemblyPath);
        }

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (environment is not null)
        {
            foreach (var pair in environment)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start CLI test process.");
        using var cancellation = new CancellationTokenSource(timeout);
        var stdout = process.StandardOutput.ReadToEndAsync(cancellation.Token);
        var stderr = process.StandardError.ReadToEndAsync(cancellation.Token);
        await process.WaitForExitAsync(cancellation.Token);

        return new ProcessOutput(process.ExitCode, await stdout, await stderr);
    }

    private sealed record ProcessOutput(int ExitCode, string StandardOutput, string StandardError);
}
