# 打印机共享修复工具

[![build](https://github.com/CY68GI/PrinterShareFixer/actions/workflows/build.yml/badge.svg)](https://github.com/CY68GI/PrinterShareFixer/actions/workflows/build.yml)
![platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4)
![license](https://img.shields.io/badge/license-MIT-blue)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)

**Windows 10 / Windows 11 局域网打印机共享一键修复工具。**
按「这台电脑是提供打印机还是使用打印机」分两套界面，点一下按钮就自动完成服务启用、
网络发现、防火墙放行、来宾访问、打印 RPC 兼容性等一系列设置，并逐项显示结果。

A WinUI 3 desktop tool that fixes LAN printer sharing problems on Windows 10 / 11
with one click, from either side (the PC that shares the printer, or the PC that
connects to it).

<img src="assets/icon/app-icon-256.png" width="120" alt="应用图标">

## 功能

- **两套界面按角色划分**：`本机接有打印机`（开放共享，让别的电脑连上来）与
  `本机没有打印机`（修复客户端，解决连不上、连上打不开）。
- **左侧导航**：修复打印机共享 / 打印机信息 / 设置（设置固定在左下角）；「打印机信息」
  页可以查看本机装了哪些打印机、哪些已共享，以及计算机名、用户类型与 IP 地址。
- **覆盖常见故障**：共享服务、网络发现、防火墙放行、密码保护的共享、SMB 来宾访问与签名、
  打印 RPC 隐私认证（`0x0000011b`）、驱动安装限制（`0x00000740`）、打印缓存与卡住的任务。
- **Windows 11 24H2+ 专项**：打印后台处理程序 RPC 传输、`AllowInsecureGuestAuth` 策略、
  受保护的打印模式（WPP）。
- **可观测**：修复前检测、逐项进度、每步耗时、完整日志；修改前自动备份注册表，可回滚。
- **客户端连通性诊断**：填入对方电脑名或 IP，自动测试名称解析、ping、TCP 445/135、共享列表。
- **应用内自动更新**：设置里「检查更新」→「立即更新并重启」，自动从 GitHub/Gitee Release 选择更快通道下载，使用 GitHub 的 SHA-256 校验、替换并重启，不用重新下载整个包。
- **命令行兼容入口 `psfix.cmd`**：`detect` / `plan` / `run` / `version` / `diag`，与 GUI 共用同一个 `PrinterShareFixer.exe`，适合批量部署与远程排查。
- 界面使用 WinUI 3（Windows App SDK 2.4 + .NET 10），自带应用图标，支持深浅色主题。

## 下载

到 [GitHub Releases](https://github.com/CY68GI/PrinterShareFixer/releases) 页面下载（`Releases → 最新版本 → Assets`）。
国内网络也可以使用 [Gitee Releases](https://gitee.com/CY68EWZRY/PrinterShareFixer/releases) 手动下载同一 ZIP：

| 压缩包 | 体积 | 说明 |
| --- | --- | --- |
| `PrinterShareFixer-<版本>-win-x64-requires-dotnet.zip` | 约 55 MB | 解压即用；**首次使用需要安装 [.NET 10 运行时](https://dotnet.microsoft.com/download/dotnet/10.0)（x64）**，包内附「运行前必读」与 `启动程序.bat`：没装运行时会用中文提示并自动打开下载页 |

发行版刻意**只提供不带运行时和其他依赖的精简包**（体积约为完整包的一半以下），
Windows App SDK 已随程序打包，所以唯一的额外依赖就是 .NET 运行时。
系统要求：Windows 10 1809 及以上 / Windows 11，64 位（x64）。

## 使用方法

1. 解压压缩包（**整个文件夹一起**，不要只拷 exe）。
2. 推荐双击包内的 **`启动程序.bat`**：它会先检查 .NET 10 运行时，装了就直接启动程序，没装就用中文提示并打开下载页。
   直接双击 `PrinterShareFixer.exe` 也可以，运行时缺失时 Windows 会弹出「必须安装 .NET」的提示框。
3. 程序默认以普通用户权限启动，可先查看状态、打印机信息和诊断报告；点击修复时会提示"以管理员身份重新启动"，在 UAC 中选"是"即可。
4. 界面第一步选这台电脑的角色，第二步选这台电脑的系统（会自动标出推荐项），点按钮开始修复。

> 用打印机的那台电脑连不上时，一般两台电脑各跑一次最稳妥：
> 接打印机的那台选"本机接有打印机"，要用打印机的那台选"本机没有打印机"。

更详细的图文步骤、排查清单和常见问题见 [docs/使用说明.txt](docs/使用说明.txt)。
右上角 **设置** 里可以看到当前版本号与每个版本的更新内容。

## 界面

程序采用左侧导航，共三个入口，**设置固定在最左下方**：

**① 修复打印机共享**

- 第一步选角色：`本机接有打印机`（开放共享）/ `本机没有打印机`（连接共享）；
- 第二步选本机系统（Windows 10 / 11，会自动标出推荐项）；
- 客户端模式可填对方电脑名或 IP，修复最后一步自动测试连通性；
- 高级选项：注册表备份、来宾访问、SMB 签名、RPC 动态端口、防火墙范围、清理打印缓存、SMB1、受保护的打印模式；
- 修复进度逐项显示，可随时取消；「系统状态检测」展开可见服务、防火墙、SMB、打印 RPC、NetBIOS 等检查结果。

**② 打印机信息**

- 这台电脑：计算机名、当前用户与账号类型（管理员 / 标准用户、是否已提权）、IPv4 地址，
  以及每块网卡的名称、描述、IP、MAC 与速率；
- 本机打印机：列出全部打印机（含 OneNote、Print to PDF 这类虚拟打印机），
  标明**哪些已共享**、哪些是网络连接，并显示驱动、端口与状态；
- 顶部汇总「共 N 台 / 已共享 M 台 / 网络连接 K 台」，可「刷新」或一键「打开打印机设置」。

**③ 设置**（最左下方）

- 版本号与运行环境；
- 检查更新 / 立即更新并重启 / 打开下载页（见下方「自动更新」）；
- 各版本更新内容；
- 日志与备份目录，以及「打开日志目录 / 打开备份目录」按钮。

## 自动更新

免安装的应用没有安装程序帮忙升级，所以更新是自己做的：

1. 打开 **设置 → 更新 → 检查更新**（程序启动时也会每天静默检查一次，有新版本会在「设置」按钮上显示提示点）。
2. 有新版本时对话框会列出该版本的更新内容，点 **「立即更新并重启」**。
3. 程序自动完成：下载更新包 → 用 Release 里的 **SHA-256 校验** → 解压到临时目录 → 启动更新程序 → 等待主程序退出 → 复制新版本、把旧版本改名备份 → 切换到新版本 → 重新启动。

细节与安全设计：

- 自动更新以 GitHub Release 元数据为唯一版本和 SHA-256 权威；Gitee Release 只提供同一版本、同一文件名的 ZIP 下载通道；
- 会在下载前同时探测 GitHub 与 Gitee 下载端点，按实际连通性和延迟选择；不使用 IP、系统区域或语言判断国内外；
- 如果首选通道失败或 Gitee 文件哈希不匹配，最多回退到另一个匹配通道一次；所有下载都必须取得 GitHub Release 元数据中的可信 SHA-256，缺少哈希、摘要格式错误或摘要不符时，更新会在替换前停止；
- 下载后还会检查 ZIP 路径、文件数量、解压总量和暂存目录，拒绝目录穿越、ZIP 炸弹及不符合产品布局的内容；
- 校验失败会删除未验证文件并报错，**不会替换**正在使用的程序；
- 切换失败会自动还原成旧版本，整个过程记录在 `%ProgramData%\PrinterShareFixer\Logs\update-*.log`；
- 只替换程序目录，日志与注册表备份都在 `%ProgramData%` 下，**用户数据不受影响**；
- 老版本目录会保留为 `<目录名>.old-<时间戳>` 作为回滚点，下次更新时自动清理更早的备份；
- GitHub 元数据不可用时，程序仍可正常使用，界面和 CLI 会给出手动下载入口：`https://github.com/CY68GI/PrinterShareFixer/releases/latest` 和 `https://gitee.com/CY68EWZRY/PrinterShareFixer/releases`；
- 更新 ZIP 不要求 Authenticode 或其他代码签名证书。GitHub 仓库权限与 HTTPS 是自动更新的版本/摘要信任边界；Gitee 仓库只承担传输，Gitee 自身摘要不作为信任根；
- EXE 未做数字签名，Windows 可能显示“未知发布者”或 SmartScreen 提示；只在确认来源是本仓库 Release 且 SHA-256 匹配后继续运行；
- 程序目录不可写（只读介质、网络共享）时会失败并提示手动更新，不会破坏现有安装。

命令行等价用法：

```powershell
psfix.cmd update --json
psfix.cmd update --stage
```

`--json` 在 stdout 只输出一个 JSON 文档；`--stage` 只下载、校验和解压到暂存目录。退出码：`0` 成功或已最新，`1` 检查/下载/校验失败，`2` 参数错误，`130` 取消。完整字段和常见错误见 [更新故障排查](docs/update-troubleshooting.md)。

维护者打 `v*` 标签时，工作流会编译、测试并打包唯一的框架依赖 ZIP，同时生成 `SHA256SUMS.txt`，校验标签与产品版本后发布到 GitHub Release 和 Gitee Release，再从公开 API/下载地址复核两个平台的文件名、大小和 SHA-256。Gitee 的 `GITEE_ACCESS_TOKEN` 仅是发布凭据，不是更新签名密钥；GitHub 自身提供的 Release 元数据和 ZIP 摘要仍是更新检查使用的信任数据。发布步骤见 [发布指南](docs/development/releasing.md)。

## 1.8.0 更新说明

- 自动更新新增 Gitee Release 传输通道；GitHub 继续提供版本号、文件名和 SHA-256，Gitee 只负责国内 ZIP 下载。
- 下载前同时探测 GitHub/Gitee 端点，按实际延迟和连通性选择；不使用 IP、系统区域或语言判断国内外。
- 首选通道失败或 Gitee 哈希不匹配时只做一次安全回退，所有字节最终仍须匹配 GitHub SHA-256。
- Gitee Release 按精确 tag 和文件名定位，Gitee 自身摘要不作为信任根；GitHub 元数据和 HTTPS 仍是版本/完整性信任边界。
- 发布流程同步上传同一个 ZIP 和 `SHA256SUMS.txt` 到两个平台；发布凭据不是更新签名密钥，SMB 签名诊断和打印机共享修复保持不变。

## 详细诊断报告

遇到连不上、报错又看不出原因时（例如 `0x00000709`、`0x00000040`），
可以直接生成一份**完整诊断报告**发给别人帮忙分析：

- 界面：「修复打印机共享」页底部点 **「生成诊断报告」**（会按当前选的角色采集；客户端模式填上对方电脑名/IP 更完整）；
- 命令行：`psfix diag --role provider`（服务端）或 `psfix diag --role consumer --target 192.168.1.10`（客户端）。

报告保存在 `%ProgramData%\PrinterShareFixer\Diagnostics\diagnostic-*.txt`，包含 11 个章节、40 多项查询：

| 章节 | 主要内容 |
| --- | --- |
| 1 操作系统与账号 | 版本/内部版本/UBR、补丁级别、账号类型、是否提权 |
| 2 网络适配器与 IP | 网卡、IPv4、网关、DNS、网络位置、完整 `ipconfig /all` |
| 3 服务 | 共享/打印/RPC/发现相关服务的状态与启动类型、Spooler 依赖 |
| 4 SMB 客户端 | `Get-SmbClientConfiguration`、当前 SMB 连接（方言/签名）、`net use`、已保存凭据 |
| 5 SMB 服务端 | `Get-SmbServerConfiguration`、会话与打开文件、SMB1 状态 |
| 6 注册表关键项 | 来宾/匿名、SMB 签名、打印 RPC 隐私认证、驱动安装限制、RPC 传输、受保护的打印模式、网络提供程序顺序 |
| 7 防火墙 | 三个配置文件、内置共享规则组统计、本工具规则明细、第三方防火墙 |
| 8 打印机/驱动/端口 | `Get-Printer`、`Win32_Printer`、驱动版本、端口、卡住的任务 |
| 9 共享与权限 | 共享列表、**每个共享的访问控制**、WMI 共享视图 |
| 10 安全软件 | Defender 状态、已注册杀毒软件 |
| 11 事件日志 | 打印服务、SMB 客户端/服务端、系统与应用日志中的相关错误 |
| 12 连接尝试（客户端） | 枚举对方共享、识别打印共享名、`Add-Printer` 尝试并输出原始错误码 |

报告结尾附「自动判断与建议」，例如会直接指出共享名含空格/中文（0x00000709 常见成因）、
RPC 隐私认证未关闭、驱动安装受限、受保护的打印模式开启等。

> 注意：报告包含计算机名、用户名、IP、共享名等信息，转发前请自行确认。

## 修复方案一览

| 角色 | 本机 Windows 10 | 本机 Windows 11 |
| --- | --- | --- |
| 本机接有打印机（服务端） | `win10-provider` | `win11-provider` |
| 本机没有打印机（客户端） | `win10-consumer` | `win11-consumer` |

两者共用的主要步骤：

| 步骤 | 说明 |
| --- | --- |
| 权限与系统检查 | 校验管理员权限并读取系统信息 |
| 备份注册表 | 导出将要修改的注册表分支，便于回滚 |
| 服务配置 | 服务端启用 `LanmanServer`/`FDResPub`/`SSDPSRV` 等；客户端只启用连接所需服务 |
| 网络位置 / NetBIOS | 网络改为"专用"，启用 NetBIOS over TCP/IP |
| 防火墙 | 启用内置"文件和打印机共享"规则组，并创建 `PSF-*` 入站规则（SMB 445、NetBIOS、RPC 135、打印 RPC 动态端口、WSD） |
| 来宾与 SMB | 关闭"密码保护的共享"、允许 SMB 来宾登录、取消签名强制 |
| 打印兼容性 | 关闭打印 RPC 隐私认证（`0x0000011b`）、放宽驱动安装限制（`0x00000740`） |
| 复核 | 重新读取状态，给出仍需处理的项 |

服务端额外检查本机是否真的勾了共享；客户端额外清理失效打印缓存、做目标电脑连通性测试。

## 仓库结构

按 .NET / GitHub 常见约定组织（和 `dotnet/runtime`、`aspnetcore` 等仓库一致，源码放在 `src/`）：

```
.
├─ src/                                  源代码（不含任何可执行文件）
│  └─ PrinterShareFixer/                 唯一产品项目
│     ├─ UI/                             WinUI 3 界面
│     ├─ Core/                           修复、检测、诊断与更新逻辑
│     └─ Cli/                            命令行宿主与兼容入口
├─ tests/PrinterShareFixer.Tests/        独立测试项目（不进入发布包）
├─ docs/                                 文档
│  └─ 使用说明.txt                       给最终用户的使用说明
├─ packaging/                            打包时附带的文件（运行前必读、启动脚本）
├─ tools/                                开发用脚本（内嵌 PowerShell 脚本语法自检等）
├─ assets/icon/                          图标母版与生成脚本
├─ .github/workflows/build.yml           GitHub Actions：编译、测试、打包并同步发布到 GitHub/Gitee
├─ build.ps1                             编译（输出到 build/）
├─ package.ps1                           打包（默认精简版；-Variant All 可生成两种版本）
├─ preview-ui.ps1                        免提权的界面预览版（开发调试用）
├─ CHANGELOG.md                          更新日志（由 tools/update-changelog.ps1 生成）
├─ LICENSE                               MIT 许可证
└─ PrinterShareFixer.sln
```

`build/` 和解压后的 `release/` 产品目录不入库；为便于交付，当前版本的可分发 zip
保存在 `release/` 并纳入 Git。新的发布包仍由 `package.ps1` 生成，并可上传到 GitHub Releases。

## 构建与打包

需要 .NET 10 SDK（Windows 10 2004 及以上）。

```powershell
# 编译（输出到 build/）
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 打包默认的不带运行时版本（输出到 release/）
powershell -ExecutionPolicy Bypass -File .\package.ps1
powershell -ExecutionPolicy Bypass -File .\package.ps1 -Variant FrameworkDependent   # 只打不自带运行时的版本
dotnet test .\PrinterShareFixer.sln -c Release --no-restore --filter "FullyQualifiedName!~GuiProcessTests"   # 非 GUI 测试
pwsh -NoProfile -File .\tools\check-gui-package.ps1 -SelfTest                  # GUI 包静态检查
pwsh -NoProfile -File .\tools\check-architecture.ps1           # 检查 UI/Core/Cli 边界

# 提交前自检：把源码里所有内嵌 PowerShell 脚本过一遍语法
powershell -ExecutionPolicy Bypass -File .\tools\check-scripts.ps1

# 修改更新内容后重新生成 CHANGELOG.md
powershell -ExecutionPolicy Bypass -File .\tools\update-changelog.ps1
```

也可以在 Visual Studio 打开 `PrinterShareFixer.sln`（解决方案平台选 **x64**）。

## 命令行工具

```powershell
psfix.cmd version [--markdown]    # 版本号与各版本更新内容（--markdown 输出 GitHub 用格式）
psfix.cmd detect                  # 只读检测（--role consumer 按客户端视角，--verbose 打印日志）
psfix.cmd plan win11-consumer     # 查看某个方案包含哪些动作
psfix.cmd run win11-consumer --yes --target 192.168.1.10
                                  # 真正执行（需管理员命令行；--opt key=value 传高级选项）
```

方案键：`win10-provider` / `win11-provider` / `win10-consumer` / `win11-consumer`。

也可以直接运行 `PrinterShareFixer.exe help`。旧命令名 `psfix` 通过同目录的 `psfix.cmd` 兼容；不再单独发布 `psfix.exe`。

## 日志与回滚

- 日志：`%ProgramData%\PrinterShareFixer\Logs\printer-share-fix-<时间戳>.log`
  （无写入权限时退回 `%LOCALAPPDATA%\PrinterShareFixer\Logs`），日志里记录每个步骤的耗时。
- 备份：`%ProgramData%\PrinterShareFixer\Backups\<时间戳>\*.reg`，
  双击对应 `.reg` 文件即可恢复到修复前的状态。

自动更新前的旧程序目录会保留为同级的
`PrinterShareFixer-win-x64[-requires-dotnet].old-<时间戳>`。如果新版本无法启动：

1. 关闭所有 `PrinterShareFixer.exe` 进程；
2. 把当前产品目录改名为 `*.failed-<时间戳>`；
3. 把同级的 `*.old-<时间戳>` 改回原产品目录名；
4. 如果备份里有 `legacy-psfix-cli` 且需要旧版独立 `psfix.exe`，把它移到上级并改名为对应的 `psfix-cli-win-x64[-requires-dotnet]`。

新版统一目录通常不需要第 4 步，直接运行恢复目录中的 `PrinterShareFixer.exe` 或 `psfix.cmd` 即可。

如果更新器提示“新版本已经安装，但无法自动重新启动”，不要回滚文件：直接运行产品目录中的
`PrinterShareFixer.exe` 即可。该提示同时会给出更新备份和日志路径；只有新版本本身无法运行时才需要按上述步骤恢复 `.old-*` 目录。

## 常见报错对照

| 报错 / 现象 | 主要原因 | 对应步骤 |
| --- | --- | --- |
| `0x0000011b` 无法连接到打印机 | 打印 RPC 隐私认证 | 关闭 `RpcAuthnLevelPrivacyEnabled` |
| `0x00000740` 需要管理员权限安装驱动 | PointAndPrint 驱动安装限制 | 放宽 `RestrictDriverInstallationToAdministrators` |
| `0x00000709` 无法设置默认打印机 | 打印后台处理程序 / RPC 通道 | 服务配置 + 打印 RPC 兼容性 |
| 提示"不允许不安全的来宾登录" | 客户端默认拒绝来宾访问 | SMB 兼容性 + `AllowInsecureGuestAuth` |
| 在网络中看不到对方电脑或打印机 | 网络发现、`FDResPub`、防火墙 | 服务配置 + 防火墙 + 专用网络 |
| 能 ping 通但访问 `\\电脑名` 提示无权限 | 密码保护的共享 / 本地账号远程令牌 | 来宾访问策略 |
| 能连上但打不开 / `0x0000007c` | 失效的打印缓存、卡住的打印任务 | 客户端：清理打印缓存与队列 |
| 连接时提示**指定的网络名不再可用（`0x00000040`）** | 到对方的旧 SMB 会话已失效，或名称还指向旧 IP（DHCP 变更、缓存未刷新） | 客户端：清理旧 SMB 连接 + 刷新 DNS / NetBIOS 缓存；并用 `\\IP\共享名` 验证 |
| 提示同一台电脑存在**多重连接冲突**（`1219`） | 到对方存在多条凭据不同的连接 | 客户端：先删掉到它的旧连接再连 |
| 连接时提示**打印机名称无效（`0x00000709`）**，其他电脑却正常 | 共享名含空格/中文/括号或超过 32 字符；客户端残留同名打印机条目；凭据不匹配 | 服务端：把共享名改成简短英文（如 `LenovoM7615`）；客户端：删除旧打印机条目、清理旧 SMB 连接后用 `\\IP\新共享名` 重连 |
| 修复后仍连不上，想知道卡在哪 | — | 客户端模式填对方电脑名，自动测试连通性 |

## 更新日志

见 [CHANGELOG.md](CHANGELOG.md)（内容与程序内"设置 → 更新内容"完全一致）。

## 许可证与免责声明

- 本项目使用 [MIT 许可证](LICENSE)。
- 程序会修改本机的服务、防火墙与注册表设置，请先确认已勾选"修复前备份相关注册表项"。
- 关闭"密码保护的共享""允许不安全的来宾登录"会降低局域网安全性，建议只在可信内网使用。
- 程序未做数字签名，SmartScreen 可能提示"未知发布者"，选择"仍要运行"即可。
