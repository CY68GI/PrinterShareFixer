using System.Text.Json;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Cli;

internal sealed record CliUpdateOptions(
    bool Stage,
    bool Json)
{
    public static CliUpdateOptions Parse(string[] args, out string? error)
    {
        error = null;
        var stage = false;
        var json = args.Any(argument => argument.Equals("--json", StringComparison.OrdinalIgnoreCase));

        for (var index = 1; index < args.Length; index++)
        {
            var argument = args[index];
            if (argument.Equals("--stage", StringComparison.OrdinalIgnoreCase))
            {
                stage = true;
                continue;
            }

            if (argument.Equals("--json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            error = $"未知的 update 参数：{argument}";
            return new CliUpdateOptions(stage, json);
        }

        return new CliUpdateOptions(stage, json);
    }
}

internal sealed record UpdateAttemptJson(
    int AttemptNumber,
    string Provider,
    string Url,
    string State,
    string FailureCategory,
    int? StatusCode,
    long BytesReceived,
    double ElapsedMilliseconds,
    double? ProbeLatencyMilliseconds,
    string? SelectionReason,
    string? IntegrityResult);

internal sealed record UpdateCommandJsonResult(
    string Command,
    string Status,
    int ExitCode,
    string Message,
    string CurrentVersion,
    string? LatestVersion,
    string? StagedDirectory,
    IReadOnlyList<UpdateAttemptJson> Attempts);

internal sealed record UpdateCommandResult(
    string Status,
    int ExitCode,
    string Message,
    UpdateRelease? Release = null,
    IReadOnlyList<UpdateDownloadAttempt>? Attempts = null,
    string? StagedDirectory = null);

internal static class UpdateCommandJson
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public static string Serialize(
        string status,
        int exitCode,
        string message,
        UpdateRelease? release = null,
        string? stagedDirectory = null,
        IEnumerable<UpdateDownloadAttempt>? attempts = null)
    {
        var result = new UpdateCommandJsonResult(
            "update",
            status,
            exitCode,
            message,
            UpdateChecker.CurrentVersionText,
            release?.Version.ToString(),
            stagedDirectory,
            (attempts ?? []).Select(attempt => new UpdateAttemptJson(
                attempt.AttemptNumber,
                attempt.Provider.ToString(),
                UpdateUrlSanitizer.SanitizeForDisplay(attempt.SanitizedUrl),
                attempt.State.ToString(),
                attempt.FailureCategory,
                attempt.StatusCode,
                attempt.BytesReceived,
                Math.Round(attempt.Elapsed.TotalMilliseconds, 1),
                attempt.ProbeLatency is null
                    ? null
                    : Math.Round(attempt.ProbeLatency.Value.TotalMilliseconds, 1),
                attempt.SelectionReason,
                attempt.IntegrityResult)).ToArray());
        return JsonSerializer.Serialize(result, SerializerOptions);
    }
}

internal static class UpdateCommandResultEmitter
{
    public static int Emit(
        CliUpdateOptions options,
        UpdateCommandResult result,
        TextWriter? standardOutput = null,
        TextWriter? standardError = null)
    {
        standardOutput ??= Console.Out;
        standardError ??= Console.Error;

        if (options.Json)
        {
            standardOutput.WriteLine(UpdateCommandJson.Serialize(
                result.Status,
                result.ExitCode,
                result.Message,
                result.Release,
                result.StagedDirectory,
                result.Attempts));
        }
        else if (result.ExitCode != 0)
        {
            standardError.WriteLine(result.Message);
        }

        return result.ExitCode;
    }
}
