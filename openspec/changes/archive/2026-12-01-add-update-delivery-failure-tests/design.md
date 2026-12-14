# Design

## Context

现有更新测试已经覆盖多数单独组件，但多数 HTTP 行为由自定义 `HttpMessageHandler` 直接返回响应，未经过真实连接、回环地址、Range 请求、重定向和连接中断。最终发行验证需要在不依赖 GitHub 或生产镜像的情况下复现失败组合。

## Goals / Non-Goals

**Goals:**

- 提供稳定、快速、端口自动分配的本地 HTTP fixture。
- 通过真实 HTTP 请求验证来源策略、探测、回退、清单和完整性拒绝链。
- 对每个失败场景断言没有进入替换阶段或修改产品目录。
- 让 fixture 场景可以通过测试名称单独执行。

**Non-Goals:**

- 不模拟真实公网延迟分布、CDN 缓存行为或生产镜像供应商。
- 不使用真实生产签名证书或 GitHub API。
- 不替代最终打包程序和真实签名包的冒烟测试。

## Decisions

### Use a small TcpListener loopback fixture

测试 fixture 使用 `TcpListener` 绑定 `127.0.0.1:0`，由测试代码返回最小 HTTP/1.1 响应。它支持注册路径、状态码、响应头、Range、固定延迟、重定向和主动断开连接。

不使用 `HttpListener`，因为 Windows URL ACL 可能要求管理员权限；不新增 ASP.NET TestHost，因为测试项目当前不需要额外服务框架。小型 TcpListener fixture 更便于精确模拟连接重置和截断响应。

### Build scenario tables around observable outcomes

每个矩阵用例声明：策略、模拟来源响应、预期退出状态、预期尝试顺序、预期失败类别、是否允许进入 ZIP 解压/Authenticode 校验，以及产品目录标记文件是否保持不变。断言错误类别和外部状态，不只断言抛出异常。

### Use abstract signature inspector for matrix tests

确定性 HTTP 矩阵使用现有 `IAuthenticodeSignatureInspector` 注入 unsigned、wrong-signer、invalid 和 valid 结果。真实 WinVerifyTrust 签名链验证留给最终打包发行变更，避免测试项目依赖 PFX 或联网时间戳服务。

### Keep each fixture isolated and disposable

每个测试使用独立临时目录、独立监听端口和独立 HttpClient。fixture 在 `DisposeAsync` 中停止监听并释放请求任务，避免测试间端口、缓存或临时文件污染。

## Risks / Trade-offs

- **手写 HTTP fixture 本身可能有解析 bug** → 只实现测试需要的 GET/HEAD、Range 和固定头，并为 fixture 增加自测。
- **连接重置在不同 Windows 版本表现不同** → 将可观察断言定义为 `Network` 失败类别和有限回退，不依赖具体异常文本。
- **本地回环速度极快，不适合断言延迟排序** → 使用可控的响应头延迟，而不是依赖实际网络耗时。
- **抽象 Authenticode 无法证明真实证书链** → 明确保留在最终打包验证计划中。

## Migration Plan

1. 先加入 fixture 自测。
2. 再逐组加入策略、传输失败、元数据失败和签名失败矩阵。
3. 最后运行完整非 GUI 测试并确认旧测试无回归。
4. 本变更只新增测试和文档，回滚不会影响运行时更新行为。

## Open Questions

None.
