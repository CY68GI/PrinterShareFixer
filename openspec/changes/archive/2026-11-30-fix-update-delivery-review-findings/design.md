# Design

## Context

`update-delivery` 的主要实现已经存在，但当前发布工作流、配置验证和诊断输出由多个独立入口组成。审查确认：标签工作流可跳过 Authenticode 签名，发布检查不会比较签名者与内嵌发布者；设置保存和运行时使用了不同的模板校验程度；`update --json` 的顶层异常绕过 JSON 格式化。修复必须在保持现有下载、暂存、替换和回滚路径不变的前提下完成。

## Goals / Non-Goals

**Goals:**

- 让正式标签发布在任何签名配置缺失或不一致时失败关闭。
- 让配置保存阶段与运行时使用同一套镜像模板规则。
- 让机器可读输出和所有更新失败路径具有一致契约。
- 让用户设置具有稳定的按用户身份，并展示探测延迟。
- 为每个审查问题增加可重复的回归验证。

**Non-Goals:**

- 不改变 GitHub 作为权威发行源、镜像只运输资产或强制 SHA-256/Authenticode 的原则。
- 不引入新的更新策略、下载协议或安装器。
- 不改变 archive/目录替换/备份格式。
- 不在本子变更中部署生产镜像或执行最终真实发行验证。

## Decisions

### Enforce signing at the release boundary

标签构建使用显式“要求代码签名”模式；只要程序内嵌发布者身份非空或构建来自 `v*` 标签，就不得跳过签名。归档完成后，校验器解压主程序并执行 Authenticode 信任验证，再计算签名证书的 SubjectPublicKeyInfo SHA-256，与 `update-publisher-identities.json` 精确比较。

不在 `package.ps1` 内仅依据环境变量是否存在决定是否签名，因为 Secret 名称错误或空值会静默生成未签名包。另一个备选是只依赖 `signtool verify`，但它只能证明签名有效，不能证明签名者就是产品声明的发布者。

### Validate the complete release metadata set

发布校验器从 ZIP 清单、`latest.json` 和 `latest.json.sig` 构造精确的预期文件集合。`SHA256SUMS.txt` 必须每个预期文件恰好一条，不能为空、重复、缺项或含未知项。清单内 ZIP 的文件名、大小和哈希继续独立校验。

精确集合校验比“验证已有条目”更严格，因为空校验文件目前会被误判为成功。

### Share one mirror-template validator

将模板语法检查集中在 URL resolver：只允许 `{url}`、`{tag}`、`{asset}`；出现 `{tag}` 时必须同时出现 `{asset}`；包模板至少包含 `{url}` 或 `{asset}`。设置保存、环境变量合并、CLI 参数和运行时候选生成都调用同一规则。

替代方案是在设置存储层复制一组正则，但这会再次产生保存成功、下载时才失败的差异。

### Centralize CLI result emission

CLI 更新命令先在内部形成统一的 result 对象，再由单一出口决定文本或 JSON。取消、参数错误、检查失败、下载失败和未处理异常都走该出口；JSON 模式只允许该出口写 stdout。

不使用在每个 `catch` 中分别拼 JSON 的方式，因为新增异常路径时容易再次漏掉。

### Keep user preferences separate from shared application data

更新源偏好固定保存在当前用户的 `LocalApplicationData\PrinterShareFixer\update-preferences.json`，不沿用可能选择 `ProgramData` 的 `AppPaths.Root`。日志、备份和诊断继续使用原有共享路径。

这避免同一账号在提权前后读取不同策略，也避免不同 Windows 用户覆盖彼此的更新源选择。

### Surface all download diagnostics while work is running

GUI 和普通 CLI 的进度文本使用已有 `SourceDisplayName`、`ProbeLatencyMilliseconds`、`FailureCategory` 和 `IntegrityResult` 字段；JSON 继续输出结构化字段。成功页也显示实际来源与探测延迟。

## Risks / Trade-offs

- **更严格的发布门禁会使 Secret 尚未配置的标签发布失败** → 这是预期的 fail-closed 行为，并在文档中明确。
- **PFX 与公钥证书 Secret 可能分别更新** → 发布前进行指纹一致性校验，错误在创建公开 Release 之前暴露。
- **用户设置从共享目录迁移到用户目录后可能看不到旧设置** → 第一次读取时只做一次兼容迁移，不删除原文件；迁移失败则使用默认设置并记录提示。
- **统一 JSON 出口会改变部分现有错误文本的 stdout/stderr 位置** → 只在 `--json` 模式下改变；普通文本模式保持现有退出码。
- **模板验证更严格可能拒绝过去可保存但从未成功下载的配置** → 加载时将无效旧值降级为默认并显示诊断，不静默使用。

## Migration Plan

1. 先加入共享模板验证和失败测试。
2. 再修复 CLI 单一 JSON 出口、GUI 延迟展示和用户设置路径。
3. 强制标签签名并补齐发布校验器。
4. 使用临时自签名证书和临时 ECDSA 密钥执行脚本级完整验证，不提交私钥。
5. 若发布门禁误报，可回滚工作流和脚本提交；运行时更新代码不使用该回滚路径。

## Open Questions

None.
