# Proposal

## Why

现有单元测试大量使用内存 HTTP handler，尚未通过真实回环 HTTP 请求验证三种来源策略、重定向、错误码、连接重置、签名清单回退和“不安全包绝不进入替换阶段”的完整组合。生产镜像部署之前需要一套确定性失败矩阵，以便后续改动可以逐项定位回归。

## What Changes

- 新增可复用的本地 HTTP fixture，在回环地址上模拟 GitHub API、签名清单、慢镜像、错误状态、重定向、连接中断和不同字节内容。
- 为 `Auto`、`GitHub only`、`Mirror preferred` 增加完整检查与下载路径测试，并断言实际来源顺序和脱敏日志。
- 增加 GitHub 限流/API 阻断、错误或篡改清单、慢镜像、403/404/5xx、连接重置、哈希不匹配、未签名、错误签名者和全部来源失败矩阵。
- 对每个安全失败场景断言临时文件被清理、`UpdateApplier` 未启动、现有产品目录未改变，并返回稳定失败类别。
- 将 fixture 使用方式、测试筛选命令和新增失败类别写入开发测试文档。

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. 本变更验证并强化 `add-resilient-update-delivery` 已定义的 `update-delivery` 行为，不新增独立产品能力；使用 `skip_specs: true` 保持规格由父变更统一持有。

## Impact

- `tests/PrinterShareFixer.Tests` 的本地 HTTP fixture、集成测试和测试辅助代码。
- 更新检查、签名清单、探测、下载、完整性校验和 `UpdateApplier` 的集成测试覆盖。
- `docs/development/testing.md` 和更新故障排查文档中的测试说明。
