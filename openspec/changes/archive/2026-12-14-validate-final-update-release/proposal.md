# Proposal

> **Superseded:** The ECDSA signed-manifest and mirror portions of this validation plan are superseded by `simplify-update-delivery` (2026-12-12). The simplified plan uses only GitHub metadata and SHA-256 and does not deploy mirrors or signing keys.

## Why

代码级和本地 fixture 测试不能证明正式框架依赖 ZIP 在真实 ECDSA 清单签名、HTTP 传输、进程重启、目录备份和回滚条件下可用。完成前三个子变更后，还需要一次端到端发行验证，并据此更新版本、变更日志和收尾父变更。项目不部署生产镜像，用户镜像能力只通过本地回环服务模拟。

## What Changes

- 对框架依赖发行包执行模拟慢 GitHub 和两个用户配置回环镜像的打包更新测试，使用真实回环 HTTP 和真实进程边界。
- 验证 SHA-256、ECDSA 签名清单、下载回退、进程重启、备份创建、目录切换、回滚点和重启失败退出码。
- 验证最终 GitHub Release 同时包含统一 ZIP、权威 GitHub 元数据、签名 `latest.json`、`latest.json.sig` 和完整 `SHA256SUMS.txt`，且不依赖任何生产镜像。
- 使用临时 ECDSA P-256 清单密钥验证发布门禁，不提交任何私钥。
- 验证未签名 EXE 在 ZIP 哈希和签名清单元数据匹配时可以安装，且项目不要求 PFX、Authenticode、发布者证书或用户证书安装。
- 按需要更新项目版本、CHANGELOG、README 和验证记录，并把前三个子变更的结果映射回父变更任务。
- 在最终发行验证通过后准备父 `add-resilient-update-delivery` 的规格同步和归档。

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. 本变更是最终发行验证和交付收尾，不改变 `update-delivery` 的产品要求；使用 `skip_specs: true` 保持规格由父变更统一归档。

## Impact

- 发布 ZIP、GitHub Release、ECDSA 签名元数据、校验文件和版本/变更日志。
- 打包进程、更新进程、备份目录、重启流程和故障回滚。
- `docs/development/unified-product-validation.md` 及最终验证记录。
- 父 OpenSpec 变更的状态、任务映射和归档准备。

## Dependencies

- `fix-update-delivery-review-findings` 已实施并归档。
- `add-update-delivery-failure-tests` 已实施并归档。
- `deploy-update-mirror-operations` 已确认不部署生产镜像、完成边界核查并归档。
