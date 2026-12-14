# Design

## Context

前三个子变更分别修复实现、建立本地失败矩阵并确认不部署生产镜像。最终验证必须跨进程验证真实 ZIP，而不是继续用内存包；同时不能把生产 ECDSA 清单私钥带入普通开发测试。产品已明确不使用 Authenticode 或其他代码签名证书。现有 `UpdateApplier` 已支持临时目录、备份、回滚和“新版本已安装但重启失败”部分成功退出码。

## Goals / Non-Goals

**Goals:**

- 使用真实框架依赖 ZIP、未签名 EXE、ECDSA 签名清单和两个用户配置回环镜像完成更新，不依赖生产镜像或证书。
- 证明备份、目录切换、重启和失败回滚在打包环境中仍成立。
- 证明最终 Release 的元数据和资产满足正式发布门禁。
- 将子变更结果映射回父任务并准备父变更归档。

**Non-Goals:**

- 不覆盖所有消费者打印机修复业务。
- 不使用生产 ECDSA 私钥、PFX、Authenticode 证书或用户证书安装步骤。
- 不把镜像供应商部署或价格合同重新纳入本变更。

## Decisions

### Use a disposable manifest key without installing certificates

本地/预发布测试只生成临时 ECDSA P-256 清单密钥，将公钥嵌入测试构建，并使用该密钥签署 `latest.json`。候选 ZIP 中的主程序可以保持未签名；接受条件由仓库绑定、版本、资产大小、ZIP SHA-256 和清单签名共同决定。测试结束删除所有临时密钥材料，不修改 Windows 证书存储。

不使用生产清单私钥，因为普通 CI、开发机和日志不应接触生产密钥。接受未签名 EXE 是已确认的产品边界；其代价是 Windows 可能显示“未知发布者”或 SmartScreen 警告，企业应用控制策略也可能阻止执行。

### Run the updater as a real process against disposable installations

为旧版本和新版本分别创建临时产品目录。启动旧版本进程，通过 ECDSA 签名清单发现新版本，从受控慢 GitHub 和两个模拟用户配置的回环镜像准备未签名 EXE 的 ZIP，再调用现有更新模式替换目标目录。测试覆盖成功重启、主动回滚和重启失败退出码，但使用测试入口而不是修改用户真实安装；回环地址不是产品默认值。

### Validate the release from published metadata only

最终校验先清空本地派生状态，再只使用权威 GitHub Release 的公开资产：GitHub 元数据或 ECDSA 签名 `latest.json`、`latest.json.sig`、`SHA256SUMS.txt` 和统一 ZIP。解压后验证 ZIP SHA-256、清单签名、仓库/版本绑定、文件布局和资源限制；不读取或验证 Authenticode。验证不得要求任何项目自有或第三方生产镜像 URL。

### Map child outcomes to the parent before archival

把前三个子变更的测试、失败矩阵和无生产镜像部署确认证据映射到父变更的 6.1–7.4 任务。父变更的 code/spec 验证通过后先同步规格，再分别归档子变更；父变更最后归档，避免主规格提前出现没有最终验证的能力。

## Risks / Trade-offs

- **临时 ECDSA 私钥可能泄漏** → 只保存在内存或受保护的临时文件，测试结束立即删除，并禁止输出密钥内容。
- **未签名 EXE 触发未知发布者或 SmartScreen** → 明确记录为已接受的产品限制，保留 GitHub 手动下载和日志说明，不承诺 Windows 发布者身份。
- **真实进程测试受桌面/控制台会话影响** → CLI 更新模式作为主验证，WinUI 只保留现有进程烟雾检查。
- **慢 GitHub fixture 可能引入测试不稳定** → 使用确定性的响应延迟门槛和长于阈值的超时，不依赖绝对网络速度。
- **GitHub 发布资产下载受缓存影响** → 为验证请求添加唯一查询参数或在 CI 中禁用缓存，同时不记录带凭据的 URL。
- **父变更与子变更任务重复计数** → 父任务只在子变更归档并映射证据后标记完成，不提前勾选。

## Migration Plan

1. 等待前三个子变更完成并归档，其中包括“不部署生产镜像”的边界确认。
2. 准备临时 ECDSA 清单密钥和一次性产品目录；不安装证书。
3. 执行框架依赖 ZIP 更新成功、回滚和重启失败场景。
4. 构建候选 Release，独立验证所有公开资产与元数据。
5. 更新版本和 CHANGELOG，记录验证证据。
6. 准备父变更同步/归档；任何失败都停止正式发行。

## Open Questions

None.
