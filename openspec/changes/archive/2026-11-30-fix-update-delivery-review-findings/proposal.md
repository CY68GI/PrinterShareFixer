# Proposal

## Why

`add-resilient-update-delivery` 已实现主要更新流程，但代码审查发现发布验签、镜像模板校验、发布校验文件、CLI JSON 异常路径、探测延迟展示和用户设置目录存在缺口。这些问题会让正式发布产生无法继续自动更新的包，或让用户保存实际无法使用的配置，因此需要先独立修复并归档。

## What Changes

- 对 `v*` 标签构建强制 Authenticode 签名，并验证签名者公钥指纹与程序内嵌发布者身份一致；缺少 PFX 或证书不匹配时停止发布。
- 要求 `SHA256SUMS.txt` 精确包含全部发布 ZIP、`latest.json` 和 `latest.json.sig`，拒绝空文件、缺失、重复或未知条目。
- 让设置页、环境变量和 CLI 使用同一套镜像模板校验，拒绝未知占位符及只含 `{tag}` 缺少 `{asset}` 的模板。
- 让 `update --json` 在取消、顶层异常和所有失败路径仍只输出一个结构化 JSON 文档。
- 在 GUI 和普通 CLI 更新进度中显示实际来源、探测延迟、回退步骤和完整性结果。
- 将用户更新源偏好存放在稳定的当前用户目录，避免提权状态或不同账号导致配置分叉。
- 增加针对上述问题的回归测试和发布脚本自检。

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. 本变更是 `add-resilient-update-delivery` 的实施拆分；`update-delivery` 的行为契约继续由父变更持有，子变更使用 `skip_specs: true`，不重复创建 capability。

## Impact

- GitHub Actions、`package.ps1`、Authenticode 签名与发布校验脚本。
- `UpdateSourceConfiguration`、`UpdatePreferencesStore`、Settings UI 和 CLI update 输出。
- 更新诊断、用户偏好路径及相关单元/进程测试。
