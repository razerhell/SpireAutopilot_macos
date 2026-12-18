# SpireAutopilot macOS 适配计划

基线为完整版 `v0.5.34`（`a589e91`），目标游戏版本为《杀戮尖塔 2》`v0.115.0`。以下记录区分本机验证结果和待验证项。

本机实测基线为本地 Git 标签 `macos-arm64-baseline`（`a7140a0`）。用户已确认设置保存与重启读取、地图和事件决策、CombatSolver 自动战斗正常。使用 HTTP 直连模型与工坊版求解器。SpireAdvisor 本地推理和 Claude Code 可独立交付。

## 1. 构建和加载

- [x] Apple M3 Pro，游戏 v0.115.0，进程 arm64。Steam 默认游戏根目录为 `~/Library/Application Support/Steam/steamapps/common/Slay the Spire 2`。三个引用程序集均在 `SlayTheSpire2.app/Contents/Resources/data_sts2_macos_arm64`。
- [x] .NET SDK 9.0.124、Godot.NET.Sdk 4.5.1 的 Release 构建通过。主项目检查三个 DLL 并报告缺失路径。动画隔离测试通过 5 项。
- [x] 从本地清单加载主 DLL 和工坊版 CombatSolver 1.0.10.0。日志确认调用 `Entry.Initialize`、注册 Harmony 补丁并完成初始化。游戏根目录下的 `mods` 未生效，实际目录为 `SlayTheSpire2.app/Contents/MacOS/mods/SpireAutopilot`。
- [x] 用户实测本地构建 F8 设置、F9 启停、F10 监控均正常。Fn 组合未单独记录。
- [ ] [工坊脚本](../tools/Build-Workshop.ps1) 已加入 `-GameData` 和 `-SkipAdvisor`，保留 Windows 默认目录。仍需 PowerShell 和外部 Solver 源码验证。

### 本地构建和安装

在仓库根目录运行 [构建脚本](../tools/build-macos.sh)。默认只生成 `artifacts/macos/package.*/SpireAutopilot`，包含求解器及许可，不含 Advisor 资源。

```bash
tools/build-macos.sh
```

默认读取 Steam 工坊 `2868840/3839527748`。可以用 `STS2_SOLVER_DIR` 指向含求解器 DLL 和两份许可文件的本地备份。自定义 Steam 库可设置 `STS2_GAME_ROOT` 和 `STS2_SOLVER_DIR`。用 `STS2_ARCH=x86_64` 选择 Intel 数据目录，或用 `STS2_GAME_DATA` 直接指定程序集目录。Intel 运行情况未验证。

**签名风险** 　本机安装前严格签名校验通过，安装后 `codesign --verify --deep --strict` 报资源签名无效。Steam 本次仍可启动。确认接受风险后，退出游戏并运行以下命令。脚本拒绝覆盖已有模组。更新或卸载时，将本地 `SpireAutopilot` 目录移出应用包，若本次新建的 `mods` 目录已空也一并移出，再复查签名。

```bash
tools/build-macos.sh --install
```

从 Steam 启动后，在 `~/Library/Application Support/SlayTheSpire2/logs/godot.log` 中核对 `Loading assembly DLL` 指向本地目录，并检查 `Embedded combat solver ready`、`[SpireAutopilot] Initialized` 和 `HOTKEY` 记录。工坊版本的历史日志不能代替本地测试。

## 2. 首版战斗路径

- [x] 用户在 Apple Silicon 上验证工坊版 CombatSolver 1.0.10.0 自动战斗正常。
- [x] macOS 新配置默认使用 CombatSolver，关闭胜率预测和 SpireAdvisor 局外建议。启动未绑定 SpireAdvisor 时，旧配置中的 SpireAdvisor 战斗切换为 CombatSolver，保留已有 API 战斗选择和手动顾问模式。设置面板隐藏不可用引擎，禁用依赖项。迁移结果在下一次正常保存或 F9 启动时写入。升级后已验证游戏与求解器初始化。
- [ ] 独立发布前确认匹配版本的 CombatSolver 源码构建或二进制分发方案。当前构建仍需工坊文件或本地备份。
- [ ] 检查 [SolverMemoryGuard](../source/SolverMemoryGuard.cs) 的内存行为。当前仅在 Windows 调用 `GlobalMemoryStatusEx`，macOS 无有效采样时沿用求解器原始系统上限。记录长时间搜索的内存峰值，再决定是否补充 macOS 采样。
- [ ] 若求解器无法加载，提供仅用 API 战斗的包。[清单](../SpireAutopilot.json)目前通过 `extra_dlls` 声明求解器，入口也会调用初始化。为该包移除清单依赖，检查初始化、设置页和运行时调用，验证缺少求解器 DLL 时仍能进入游戏。选择 API 战斗前提示额外用量。

## 3. 模型连接和凭据

- [x] [凭据存储](../source/CredentialStore.cs) 在 macOS 使用登录钥匙串，按配置文件完整路径和接口地址隔离。JSON 的 `ApiKeyProtected` 仅保存随机引用。Windows 继续使用 DPAPI，尚未在 Windows 回归。
- [x] [设置面板](../source/AutopilotPanel.cs) 显示平台提示。修改接口地址会清空输入框中的密钥，测试或保存前需重新填写。旧凭据不可读时保留其他设置，同地址普通保存保留原引用。重新授权后重启游戏，或填入新密钥并保存。
- [x] 本机 .NET 9 运行 ProviderTests，61 项通过（含引擎配置迁移）。真实钥匙串验证保存、跨进程读取、更换、清除、配置和接口隔离。模拟拒绝访问，模拟 HTTP 验证 Responses、Chat Completions 请求路径与认证头。
- [x] 用户实测保存、启动领航、重启读取和局外决策正常。按 F8，先填接口地址、协议、模型 ID，再填 API Key 并保存。直连 HTTP 时关闭 Claude Code。点击“测试连接与兼容性”会发送模型请求，可能计费。清除已读出的密钥时，清空输入框并保存。

原版在 F9 启动前保存配置，非空 API Key 触发仅支持 Windows 的 DPAPI 调用，导致 macOS 保存失败并退出启动流程。旧版未成功保存的密钥需重新输入。

## 4. 可选功能

- [ ] **SpireAdvisor**。调整 [运行时构建](../tools/Build-SpireAdvisorRuntime.py)、[资源准备](../tools/Stage-SpireAdvisor.ps1)和[服务启动](../source/SpireAdvisorBridge.cs)。用 macOS Python 和对应架构的 PyTorch、NumPy 替换 Windows 嵌入包与 `python.exe`。检查上游 ManagedServer 启动逻辑、可执行权限和依赖校验。先用 CPU 验证六份权重加载、推理、胜率预测和退出清理。
- [ ] **Claude Code**。在 [ClaudeCodeTransport](../source/ClaudeCodeTransport.cs) 中查找 macOS 的 `claude` 可执行文件，覆盖 Steam 启动时 PATH 不完整的情况。验证缺失提示、请求取消和进程退出。

## 5. 验收与发布

- [x] 本机使用 .NET 9 SDK 临时指定 `net9.0` 运行五组离线测试。ProviderTests 61 项、PlanningTests 19 项、RunExperienceTests 88 项、MemoryTests 2713 项、VisualIsolationTests 5 项通过。项目原始目标框架未改动。内存策略测试不覆盖长时间实机峰值。
- [ ] 回归 Windows 构建和 DPAPI 保存流程。若发布无求解器版本，另测缺少求解器时的启动和 API 战斗。
- [ ] 在干净安装下完成加载、保存设置、重启、地图决策、自动战斗、暂停恢复、奖励选择和经验更新。分别记录游戏版本、macOS 版本、芯片、进程架构、战斗引擎和结果。
- [ ] 更新 [Package-Release.py](../tools/Package-Release.py) 的文件校验和包名，按实际包含的组件附带许可。更新 [README](../README.md) 的安装路径、功能限制和已验证平台。Apple Silicon 与 Intel Mac 分开记录，仅声明实测通过的组合。
