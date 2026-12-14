using System.Text.Json;
using PrinterShareFixer.Cli;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateCommandSupportTests
{
    [Fact]
    public void Parse_AcceptsStageAndJson()
    {
        var options = CliUpdateOptions.Parse(
            ["update", "--stage", "--json"],
            out var error);

        Assert.Null(error);
        Assert.True(options.Stage);
        Assert.True(options.Json);
    }

    [Theory]
    [InlineData("--source-policy", "auto")]
    [InlineData("--mirror", "https://mirror.example/{asset}")]
    public void Parse_RejectsRemovedSourceOptions(string option, string value)
    {
        _ = CliUpdateOptions.Parse(
            ["update", option, value, "--json"],
            out var error);

        Assert.Contains(option, error, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_ContainsSanitizedGitHubAttemptSummary()
    {
        var json = UpdateCommandJson.Serialize(
            "download-failed",
            1,
            "manual download required",
            attempts:
            [
                new UpdateDownloadAttempt(
                    1,
                    "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/package.zip?token=secret",
                    UpdateDownloadAttemptState.HttpError,
                    503,
                    0,
                    TimeSpan.FromMilliseconds(42),
                    "Http",
                    "server failed"),
            ]);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var attempt = root.GetProperty("attempts")[0];

        Assert.Equal("download-failed", root.GetProperty("status").GetString());
        Assert.Equal(1, root.GetProperty("exitCode").GetInt32());
        Assert.Equal("Http", attempt.GetProperty("failureCategory").GetString());
        Assert.Equal(
            "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/package.zip",
            attempt.GetProperty("url").GetString());
        Assert.DoesNotContain("secret", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("failed", 1)]
    [InlineData("canceled", 130)]
    [InlineData("unexpected-error", 1)]
    public void ResultEmitter_JsonModeWritesExactlyOneDocumentForEveryExitPath(
        string status,
        int exitCode)
    {
        var options = new CliUpdateOptions(false, true);
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var emittedExitCode = UpdateCommandResultEmitter.Emit(
            options,
            new UpdateCommandResult(status, exitCode, "failure"),
            stdout,
            stderr);

        Assert.Equal(exitCode, emittedExitCode);
        Assert.Empty(stderr.ToString());
        using var document = JsonDocument.Parse(stdout.ToString());
        Assert.Equal(status, document.RootElement.GetProperty("status").GetString());
        Assert.Equal(exitCode, document.RootElement.GetProperty("exitCode").GetInt32());
    }

    [Fact]
    public void ResultEmitter_TextModeWritesErrorsOnlyToStderr()
    {
        var options = new CliUpdateOptions(false, false);
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        _ = UpdateCommandResultEmitter.Emit(
            options,
            new UpdateCommandResult("unexpected-error", 1, "failure"),
            stdout,
            stderr);

        Assert.Empty(stdout.ToString());
        Assert.Contains("failure", stderr.ToString(), StringComparison.Ordinal);
    }
}
