# 更新故障排查

本文说明自动更新的来源、完整性校验、手动恢复和发布检查。

## 默认行为

- 自动更新以 `CY68GI/PrinterShareFixer` 的 GitHub Release 元数据为唯一版本和 SHA-256 权威。
- 更新器按 GitHub tag 和文件名查询 Gitee Release，Gitee 只提供同一 ZIP 的传输地址；Gitee 自身版本、大小或摘要不会被当作信任根。
- 更新器会同时探测 GitHub/Gitee 下载端点的实际连通性和延迟，不使用 IP 归属地、系统区域、语言或时区判断国内外。
- 下载后会重新计算 SHA-256。摘要缺失、格式错误或不一致时，更新器删除未验证文件并保留当前版本。
- 首选通道失败或 Gitee 下载字节与 GitHub SHA-256 不一致时，最多尝试另一个匹配通道一次；不使用任意镜像、公共代理或用户自定义源。
- GitHub API 不可用时不会启动下载或替换程序，界面和 CLI 会同时给出 GitHub 和 Gitee 手动下载入口。

自动更新失败不影响修复、检测、诊断和手动下载功能。

## 常见错误

| 现象/类别 | 含义 | 处理 |
| --- | --- | --- |
| `GitHub 403` | GitHub API 限流、网络限制或仓库访问异常 | 稍后重试，或打开 GitHub/Gitee Releases 手动下载 |
| `InvalidMetadata` | Release 元数据无法解析、版本/仓库不匹配或资产地址不规范 | 等待维护者修复 Release；客户端不会绕过 |
| `TrustedHashMissing` | GitHub 元数据没有提供 ZIP SHA-256 | 不下载；维护者必须重新发布资产并确认 API 提供 `digest` |
| `TrustedHashMalformed` / `TrustedHashTruncated` | GitHub 元数据中的 SHA-256 格式不正确 | 不下载；修正 Release 资产的摘要后重试 |
| `Sha256Mismatch` | 下载字节与 GitHub 元数据摘要不一致 | 文件已删除；检查网络/VPN、代缓存后重试或手动下载 |
| `Http` | GitHub 或 Gitee 资产下载返回 HTTP 错误 | 检查对应平台状态和网络；更新器可安全尝试另一个匹配通道 |
| `Network` | DNS、TLS、断网或连接被重置 | 检查网络和系统时间；关闭会拦截 TLS 的安全软件后重试 |
| `Timeout` | Gitee API、探测或资产下载超时 | 更换网络/VPN；Gitee 不可用时 GitHub 仍是可用回退 |
| `InvalidRedirect` | 下载被重定向到对应平台允许列表之外的地址或重定向过多 | 拒绝该响应；检查网络是否劫持下载地址 |
| `DownloadTooLarge` / `AssetTooLarge` | HTTP 响应或资产超过安全上限 | 视为不可信包；不要手工跳过 |
| `ExtractedSizeExceeded` / `ExtractedFileCountExceeded` | 解压总量或文件数异常 | 可能为 ZIP 炸弹；删除并手动下载官方包 |
| `UnsafeArchivePath` / `DuplicateArchivePath` | ZIP 含目录穿越、绝对路径或重复路径 | 拒绝该包并报告来源 |

主程序不要求 Authenticode、PFX 或用户安装证书。Windows 可能显示“未知发布者”或 SmartScreen 提示；只在确认来自本仓库 Release、且 GitHub 摘要校验通过后继续。

## CLI 结构化诊断

```powershell
psfix.cmd update --json
psfix.cmd update --stage --json
```

`--json` 在 stdout 只输出一个 JSON 文档。`--stage` 只检查、下载、校验并解压到暂存目录，不执行目录切换。

示例：

```json
{
  "command": "update",
  "status": "failed",
  "exitCode": 1,
  "message": "查询更新失败：GitHub API 不可用。可手动下载 GitHub/Gitee Releases。",
  "currentVersion": "1.8.0",
  "latestVersion": null,
  "stagedDirectory": null,
  "attempts": []
}
```

可能状态包括 `up-to-date`、`update-available`、`staged`、`invalid-arguments`、`failed`、`download-failed`、`canceled` 或 `unexpected-error`。取消退出码为 `130`，参数错误为 `2`，其他更新失败通常为 `1`。

下载尝试会记录提供方（GitHub/Gitee）、选择原因、探测延迟、规范化 URL、HTTP 状态码、接收字节数、耗时和失败类别。查询参数和凭据不会输出。

## 手动恢复

1. 打开「打开下载页」，或访问 <https://github.com/CY68GI/PrinterShareFixer/releases/latest> 或 <https://gitee.com/CY68EWZRY/PrinterShareFixer/releases>。
2. 下载与当前安装形态匹配的 ZIP。文件名带 `requires-dotnet` 的版本需要 .NET 10 运行时。
3. 退出 `PrinterShareFixer.exe` 和可能仍在运行的更新进程。
4. 解压并覆盖原程序目录，保留 `%ProgramData%\PrinterShareFixer` 下的日志和备份。
5. 如果新版本无法启动，确认主程序已退出后，把新目录改名，并将上次保留的 `.old-*` 目录恢复原名。
6. 启动后检查设置中的日志目录。完整性失败或目录切换错误会记录在 `update-*.log`。

不要从不明来源下载 DLL 或替换 EXE。Gitee 只是传输通道，自动更新仍只接受 GitHub 元数据摘要与本地 SHA-256 一致的 ZIP。

## 维护者发布检查

正式 `v*` 标签不要求更新签名密钥，但需要 GitHub Actions Secret `GITEE_ACCESS_TOKEN` 来创建/更新 Gitee Release。该 Token 只是发布凭据，不是更新签名密钥；不要把它写入源码或日志。

发布资产应恰好为：

```text
PrinterShareFixer-<version>-win-x64-requires-dotnet.zip
SHA256SUMS.txt
```

`SHA256SUMS.txt` 用于人工校验和发布检查，不是签名，也不是更新器的信任根。GitHub 仍是版本和 ZIP 摘要权威，Gitee 下载只在通过 GitHub SHA-256 后才被接受。

发布前运行：

```powershell
pwsh -NoProfile -File tools/check-release-workflow.ps1
pwsh -NoProfile -File tools/test-release-checksums.ps1
pwsh -NoProfile -File tools/test-release-artifacts.ps1
pwsh -NoProfile -File tools/create-release-checksums.ps1
pwsh -NoProfile -File tools/check-release-artifacts.ps1 -Version <version>
```

标签工作流会确认标签与产品版本一致、Release 仅含以上资产，并重新查询 GitHub API 和公开下载地址，验证大小、SHA-256 和 ZIP 的 GitHub `digest`。任一检查失败都应停止发布。完整步骤见 [发布指南](development/releasing.md)。
