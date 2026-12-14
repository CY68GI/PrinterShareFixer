using PrinterShareFixer.Core;
using PrinterShareFixer.Core.Models;
using PrinterShareFixer.Core.Diagnostics;
using PrinterShareFixer.Core.Profiles;
using PrinterShareFixer.Core.Runtime;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Cli;

/// <summary>命令行宿主：不加载 WinUI，使用与界面相同的 Core 修复逻辑。</summary>
internal static class CliHost
{
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
        try
        {
            return command switch
            {
                "detect" => await DetectAsync(args, cancellationToken).ConfigureAwait(false),
                "plan" => Plan(args),
                "run" => await RunRepairAsync(args, cancellationToken).ConfigureAwait(false),
                "version" => Version(args),
                "update" => await UpdateAsync(args, cancellationToken).ConfigureAwait(false),
                "diag" => await DiagnoseAsync(args, cancellationToken).ConfigureAwait(false),
                "help" or "-h" or "--help" => Help(),
                _ => Unknown(command),
            };
        }
        catch (OperationCanceledException)
        {
            if (command == "update")
            {
                return UpdateCommandResultEmitter.Emit(
                    ParseUpdateOptionsForFailure(args),
                    new UpdateCommandResult("canceled", 130, "操作已取消。"));
            }

            Console.Error.WriteLine("操作已取消。");
            return 130;
        }
        catch (Exception ex)
        {
            if (command == "update")
            {
                var message = $"更新执行失败（{ex.GetType().Name}）。可手动下载：GitHub {UpdateChecker.ReleasesPageUrl}；Gitee {UpdateChecker.GiteeReleasesPageUrl}";
                return UpdateCommandResultEmitter.Emit(
                    ParseUpdateOptionsForFailure(args),
                    new UpdateCommandResult("unexpected-error", 1, message));
            }

            Console.Error.WriteLine($"执行失败：{ex.Message}");
            return 1;
        }
    }

    private static int Help()
    {
        Console.WriteLine("""
            打印机共享修复工具 - 命令行版

            psfix detect                     检测当前机器的打印机共享相关状态（只读）
            psfix version [--markdown]       显示版本号与各版本更新内容（--markdown 输出 GitHub 用的 Markdown）
            psfix update [--stage] [--json]
                                             检查最新版本；--stage 下载、校验并解压到临时目录（不替换当前程序）
            psfix diag [--role provider|consumer] [--target <电脑名或IP>] [--no-connect]
                                             生成详细诊断报告（系统/网络/SMB/注册表/打印机/事件日志/连接尝试）
            psfix plan <方案>                打印修复方案包含的步骤与等价命令
            psfix run <方案> [--yes] [--target <电脑名或IP>] [--opt key=value ...]
                                             执行修复（默认只做预演，加 --yes 才真正执行，需要管理员权限）

            方案（本机角色 × 本机系统）：
              win10-provider                   本机接有打印机，为 Windows 10 电脑开放共享
              win11-provider                   本机接有打印机，为 Windows 11 电脑开放共享
              win10-consumer                   本机没有打印机，连接 Windows 10 电脑上的共享打印机
              win11-consumer                   本机没有打印机，连接 Windows 11 电脑上的共享打印机
              （只写 win10 / win11 时按服务端处理，兼容旧用法）

            其它参数：
              --role provider|consumer         detect 时按角色生成检测项
              --target <电脑名或IP>            客户端模式下要连接的电脑，用于连通性测试

            update 专用参数：
              --json                          stdout 只输出单个 JSON 结果

            退出码：
              0=成功或已是最新  1=检查/下载/校验失败  2=参数或配置错误  130=用户取消

            高级选项（--opt）：
              backup=true|false              修复前备份注册表（默认 true）
              passwordless=true|false        关闭密码保护的共享（默认 true）
              guest=true|false               允许不安全来宾登录（默认 true）
              signing=true|false             取消 SMB 签名强制（默认 true）
              rpc-dynamic=true|false         放行 RPC 动态端口（默认 true）
              restart=true|false             修复后重启服务（默认 true）
              clean-cache=true|false         清理失效打印缓存与卡住的队列（默认 true，客户端）
              smb-cache=true|false           清理到目标电脑的旧 SMB 连接与名称解析缓存（默认 true，客户端）
              smb1=true|false                启用 SMB1（默认 false，仅 Windows 10）
              wpp=true|false                 关闭受保护的打印模式（默认 false，仅 Windows 11）
            """);
        return 0;
    }

    /// <summary>生成详细诊断报告（psfix diag）。</summary>
    private static async Task<int> DiagnoseAsync(string[] args, CancellationToken cancellationToken)
    {
        var role = RepairRoleExtensions.ParseRole(GetOption(args, "--role"));
        var target = GetOption(args, "--target");
        var skipConnect = args.Any(arg => arg.Equals("--no-connect", StringComparison.OrdinalIgnoreCase));

        Console.WriteLine($"{AppInfo.ProductName} v{AppInfo.Version} 详细诊断报告");
        Console.WriteLine($"  本机角色：{role.ToDisplayName()}");
        Console.WriteLine($"  目标电脑：{target ?? "（未填写）"}");
        Console.WriteLine();

        var progress = new Progress<string>(stage => Console.WriteLine($"  ... {stage}"));

        try
        {
            var result = await DiagnosticReport.GenerateAsync(
                new DiagnosticOptions
                {
                    Role = role,
                    TargetHost = target,
                    TryConnectPrinter = !skipConnect && role == RepairRole.Consumer,
                },
                progress,
                cancellationToken).ConfigureAwait(false);

            Console.WriteLine();
            Console.WriteLine($"报告已生成：{result.FilePath}");
            if (result.Highlights.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("自动判断：");
                foreach (var line in result.Highlights)
                {
                    Console.WriteLine($"  · {line}");
                }
            }

            return 0;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"生成诊断报告失败：{ex.Message}");
            return 1;
        }
    }
    private static async Task<int> UpdateAsync(string[] args, CancellationToken cancellationToken)
    {
        var options = CliUpdateOptions.Parse(args, out var parseError);
        if (!string.IsNullOrWhiteSpace(parseError))
        {
            return UpdateCommandResultEmitter.Emit(
                options,
                new UpdateCommandResult("invalid-arguments", 2, parseError));
        }

        if (!options.Json)
        {
            Console.WriteLine($"{AppInfo.ProductName} 当前版本 v{AppInfo.Version}");
            Console.WriteLine($"正在从 GitHub 检查更新…");
        }

        var result = await UpdateChecker.CheckAsync(cancellationToken).ConfigureAwait(false);
        if (!options.Json && result.Status != UpdateCheckStatus.Failed)
        {
            Console.WriteLine($"  {result.Message}");
        }

        if (result.Release is null)
        {
            var exitCode = result.Status == UpdateCheckStatus.Failed ? 1 : 0;
            return UpdateCommandResultEmitter.Emit(
                options,
                new UpdateCommandResult(
                    result.Status == UpdateCheckStatus.Failed ? "failed" : "up-to-date",
                    exitCode,
                    result.Message));
        }

        var release = result.Release;
        if (!options.Json)
        {
            Console.WriteLine($"  最新版本：v{release.Version}（{release.TagName}，发布于 {release.Assets.Count} 个文件）");
            foreach (var asset in release.Assets)
            {
                Console.WriteLine($"    · {asset.Name}  {asset.SizeText}{(asset.Sha256 is null ? string.Empty : "  已提供 SHA-256")}");
            }
        }

        if (result.Status == UpdateCheckStatus.UpToDate)
        {
            return UpdateCommandResultEmitter.Emit(
                options,
                new UpdateCommandResult("up-to-date", 0, result.Message, release));
        }

        if (!options.Json)
        {
            Console.WriteLine();
            Console.WriteLine("更新说明：");
            foreach (var line in release.Notes.Split('\n').Where(line => line.Trim().Length > 0).Take(15))
            {
                Console.WriteLine($"  {line.TrimEnd()}");
            }

            Console.WriteLine();
        }

        if (!options.Stage)
        {
            if (!options.Json)
            {
                Console.WriteLine("提示：加 --stage 参数可以下载并解压到临时目录（用于验证更新流程，不会替换当前程序）。");
                Console.WriteLine("     图形界面里点「设置 → 检查更新 → 立即更新并重启」即可完成自动更新。");
            }

            return UpdateCommandResultEmitter.Emit(
                options,
                new UpdateCommandResult("update-available", 0, result.Message, release));
        }

        var lastPercent = -1.0;
        IProgress<UpdateDownloadProgress>? progress = options.Json
            ? null
            : new Progress<UpdateDownloadProgress>(update =>
            {
                if (update.Percent is null)
                {
                    Console.WriteLine($"  {UpdateProgressFormatter.Format(update)}");
                    return;
                }

                if (update.Percent.Value - lastPercent < 10 && update.Percent.Value < 100)
                {
                    return;
                }

                lastPercent = update.Percent.Value;
                Console.WriteLine($"  {UpdateProgressFormatter.Format(update)}");
            });
        var attempts = new List<UpdateDownloadAttempt>();

        try
        {
            var staged = await UpdateDownloader.DownloadAndStageAsync(
                release,
                UpdateChecker.IsSelfContainedInstall,
                progress,
                cancellationToken,
                attempts.Add).ConfigureAwait(false);

            var message = $"下载和 SHA-256 完整性校验完成：{staged.Asset.Name}";
            if (!options.Json)
            {
                Console.WriteLine();
                Console.WriteLine(message);
                Console.WriteLine($"解压位置：{staged.AppDirectory}");
                Console.WriteLine("（--stage 只是准备更新，不会替换当前程序；真正替换由界面里的「立即更新」完成）");
            }

            return UpdateCommandResultEmitter.Emit(
                options,
                new UpdateCommandResult(
                    "staged",
                    0,
                    message,
                    release,
                    attempts,
                    staged.AppDirectory));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var message = UpdateDeliveryMessages.FormatDownloadFailure(
                ex,
                UpdateChecker.ReleasesPageUrl,
                UpdateChecker.GiteeReleasesPageUrl,
                options.Json ? UpdateMessageSurface.Gui : UpdateMessageSurface.Cli);
            var failureAttempts = ex is UpdateDownloadException downloadException
                ? downloadException.Attempts
                : attempts;
            return UpdateCommandResultEmitter.Emit(
                options,
                new UpdateCommandResult(
                    "download-failed",
                    1,
                    message,
                    release,
                    failureAttempts.ToArray()));
        }
    }

    private static CliUpdateOptions ParseUpdateOptionsForFailure(string[] args)
    {
        try
        {
            return CliUpdateOptions.Parse(args, out _);
        }
        catch
        {
            return new CliUpdateOptions(
                args.Any(argument => argument.Equals("--stage", StringComparison.OrdinalIgnoreCase)),
                args.Any(argument => argument.Equals("--json", StringComparison.OrdinalIgnoreCase)));
        }
    }

    private static int Version(string[] args)
    {
        if (args.Any(arg => arg.Equals("--markdown", StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine("<!-- 本文件由 tools/update-changelog.ps1 自动生成，内容来自 src/PrinterShareFixer/Core/AppInfo.cs -->");
            Console.WriteLine();
            Console.WriteLine("# 更新日志");
            Console.WriteLine();
            foreach (var note in AppInfo.ReleaseNotes)
            {
                Console.WriteLine($"## [{note.Version}] - {note.Date}");
                Console.WriteLine();
                foreach (var line in note.Highlights)
                {
                    Console.WriteLine($"- {line}");
                }

                Console.WriteLine();
            }

            return 0;
        }

        Console.WriteLine($"{AppInfo.ProductName}  v{AppInfo.Version}");
        Console.WriteLine();
        foreach (var note in AppInfo.ReleaseNotes)
        {
            Console.WriteLine($"v{note.Version}（{note.Date}）");
            foreach (var line in note.Highlights)
            {
                Console.WriteLine($"  · {line}");
            }

            Console.WriteLine();
        }

        return 0;
    }

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"未知命令：{command}");
        Help();
        return 1;
    }

    private static async Task<int> DetectAsync(string[] args, CancellationToken cancellationToken)
    {
        Console.WriteLine("正在读取系统状态…");
        Console.WriteLine();

        var verbose = args.Contains("--verbose", StringComparer.OrdinalIgnoreCase);
        using var log = new FileLogSink(mirror: verbose ? line => Console.WriteLine(line) : null);
        var snapshot = await Task.Run(
            () => SystemSnapshot.Load(log, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        var role = RepairRoleExtensions.ParseRole(GetOption(args, "--role"));

        Console.WriteLine($"系统：{snapshot.OsSummary}");
        Console.WriteLine($"管理员：{(snapshot.IsElevated ? "是" : "否")}");
        Console.WriteLine($"角色：{role.ToDisplayName()}（{role.ToActionText()}）");
        Console.WriteLine($"推荐方案：{RepairProfiles.Get(role, RepairProfiles.RecommendOsKey(snapshot.Build)).Key}");
        Console.WriteLine();

        foreach (var group in snapshot.ToDetectionItems(role).GroupBy(i => i.Category))
        {
            Console.WriteLine($"[{group.Key}]");
            foreach (var item in group)
            {
                var marker = item.Status switch
                {
                    DetectionStatus.Ok => "✔",
                    DetectionStatus.Warning => "!",
                    DetectionStatus.Problem => "✘",
                    _ => "·",
                };

                Console.WriteLine($"  {marker} {item.Title}");
                Console.WriteLine($"      {item.Detail}");
            }

            Console.WriteLine();
        }

        Console.WriteLine($"日志文件：{log.FilePath}");
        return 0;
    }

    private static int Plan(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("请指定方案：plan win10 或 plan win11");
            return 1;
        }

        var profile = RepairProfiles.Get(args[1]);
        Console.WriteLine($"修复方案：{profile.DisplayName}");
        Console.WriteLine(profile.Description);
        Console.WriteLine();

        var index = 1;
        foreach (var step in profile.Steps)
        {
            var option = step.OptionKey is null ? string.Empty : $"（选项 {step.OptionKey}，默认按设置执行）";
            Console.WriteLine($"{index++,2}. {step.Title}{option}");
            if (step.Description is { Length: > 0 })
            {
                Console.WriteLine($"    {step.Description}");
            }

            foreach (var command in step.Commands)
            {
                Console.WriteLine($"      $ {command}");
            }

            Console.WriteLine();
        }

        return 0;
    }

    private static async Task<int> RunRepairAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("请指定方案：run win10 或 run win11");
            return 1;
        }

        var profile = RepairProfiles.Get(args[1]);
        var options = BuildOptions(args);
        var confirmed = args.Contains("--yes", StringComparer.OrdinalIgnoreCase);

        if (!confirmed)
        {
            Console.WriteLine("预演模式：以下步骤将会执行，实际不会修改系统。确认无误后加 --yes 执行。");
            Console.WriteLine();
            return Plan(["plan", profile.Key]);
        }

        using var log = new FileLogSink(mirror: line => Console.WriteLine(line));
        var engine = new RepairEngine(log);
        var progress = new Progress<StepUpdate>(update =>
        {
            var symbol = update.State switch
            {
                StepState.Running => "…",
                StepState.Succeeded => "✔",
                StepState.Warning => "!",
                StepState.Failed => "✘",
                StepState.Skipped => "-",
                _ => "·",
            };

            if (update.State != StepState.Pending)
            {
                Console.WriteLine($"  {symbol} {update.Step.Title}：{update.Message}");
            }
        });

        var report = await engine.RunAsync(profile, options, progress, cancellationToken).ConfigureAwait(false);
        Console.WriteLine();
        Console.WriteLine($"完成：成功 {report.SucceededCount}，警告 {report.WarningCount}，失败 {report.FailedCount}，跳过 {report.SkippedCount}");
        Console.WriteLine($"日志：{report.LogFile}");
        if (report.HasFailures)
        {
            Console.WriteLine("存在失败项，请查看日志中的详细信息，必要时用备份目录中的 .reg 文件回滚。");
        }

        return report.HasFailures ? 2 : 0;
    }

    private static RepairOptions BuildOptions(string[] args)
    {
        var options = new RepairOptions();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (!args[i].Equals("--opt", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var pair = args[i + 1].Split('=', 2);
            if (pair.Length != 2 || !bool.TryParse(pair[1], out var value))
            {
                continue;
            }

            switch (pair[0].ToLowerInvariant())
            {
                case "backup":
                    options.BackupRegistry = value;
                    break;
                case "passwordless":
                    options.DisablePasswordProtectedSharing = value;
                    break;
                case "guest":
                    options.AllowInsecureGuestLogons = value;
                    break;
                case "signing":
                    options.DisableSmbSigningRequirement = value;
                    break;
                case "rpc-dynamic":
                    options.AllowRpcDynamicPorts = value;
                    break;
                case "restart":
                    options.RestartServicesAfterFix = value;
                    break;
                case "smb1":
                    options.EnableSmb1 = value;
                    break;
                case "wpp":
                    options.DisableProtectedPrintMode = value;
                    break;
                case "anyremote":
                    options.AllowAnyRemoteAddress = value;
                    break;
                case "clean-cache":
                    options.ClearStalePrintCache = value;
                    break;
                case "smb-cache":
                    options.CleanSmbSession = value;
                    break;
            }
        }

        options.TargetHost = GetOption(args, "--target");
        return options;
    }

    private static string? GetOption(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
