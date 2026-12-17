# miniapp-pc-helper

Windows 电脑微信**微信小程序桌面端兼容助手**（原 `hema-wechat-desktop`），基于 [evi0s/WMPFDebugger](https://github.com/evi0s/WMPFDebugger)，目前支持**盒马鲜生**、**超盒算 NB**、**山姆会员商店**。

这些小程序在 Windows 电脑微信上会检测桌面端平台，并提示“当前环境不支持使用”或“为保障您的账号安全，本小程序目前仅支持个人移动设备访问（暂不支持Windows系统设备）”。本项目在官方微信小程序运行时中，仅为显式白名单目标按各自的前端门控逻辑应用最小化运行时补丁，保留全局设备 API 报告真实 `windows`，且不修改磁盘上的任何微信或小程序包文件。关闭重开目标小程序时，后台程序会自动重新应用。

**已验证环境：Windows x64、WMPF `26073` / `26308` / `26318`、Node.js 24 x64。** 尚未验证其他电脑、其他 WMPF 版本、下单或支付。详见[验证记录](docs/VALIDATION.md)。

支持列表由 `hema-targets.json` 统一维护（`hema-targets.mjs` 导出目标与策略映射）：

| 小程序 | AppID | 策略 |
|---|---|---|
| 盒马鲜生 | `wx26a31270d9ab25e0` | 调整 `isBannedPlatform` / `bannedPlatformCache` 并继续原有协议队列 |
| 超盒算 NB | `wx28be50015b0f8a29` | 调整 `isBannedPlatform` / `bannedPlatformCache` 并继续原有协议队列 |
| 山姆会员商店 | `wxb344a8513eaaf849` | 调整 `utils/platformGuard.js`（及 `onlineConfig` 的 `allowComputerAccess` 标记），必要时从 `pages/pcGuide/index` 恢复首页初始化 |

各目标保持各自的协议、登录与业务流程；不会对任意其他小程序放行。

如果让 AI 操作，请把本仓库链接交给它，并要求先完整阅读 [AGENTS.md](AGENTS.md)。

## 界面预览

![小程序电脑端助手控制面板](assets/screenshot-panel.png)

> 采用双栏 Bento 控制面板与「玻璃鲜购」托盘图标；点击窗口右上角 `×` 会最小化到右下角系统托盘保持后台运行，左键托盘图标可重新打开，右键支持一键停止辅助或退出。

## 快速开始

### 方式 A：下载免安装单文件程序 `.exe`（最推荐，双击即用）

1. 前往 [Releases 页面](https://github.com/QuakeSkye/miniapp-pc-helper/releases) 下载最新版 **`miniapp-pc-helper-v*-win-x64.exe`**（可选用同页 `SHA256SUMS.txt` 校验完整性，各版本更新内容见 [更新日志](CHANGELOG.md)）。
2. 登录官方电脑微信，进入“发现 → 小程序”列表。
3. 直接双击下载的 `.exe` 打开中文控制面板（首次运行会自动静默初始化约 2～4 秒，全程无命令行黑窗；如遇 Windows SmartScreen 未签名提示，核对 SHA256 后点“更多信息 → 仍要运行”）。
4. 在面板点击 **启动 / 修复**，随后从微信打开**盒马鲜生**、**超盒算 NB** 或**山姆会员商店**（若仍被挡住，点右上角 `…` → **重新进入小程序**）。
5. 点击窗口右上角 `×` 后程序会自动缩入右下角系统托盘继续在后台生效；需要还原面板时左键点击托盘图标或再次双击 `.exe`，需要停用时可右键托盘菜单选择 **停止辅助** 或 **停止辅助并退出**。

> 单文件程序已内置匹配的 Windows x64 Node.js 运行时、预编译脚本和官方 Frida 原生组件，无需安装 Node.js 或手动解压；如需直接查看/修改脚本，也可在同页下载便携目录版 `.zip`，或点击面板左下角“查看运行目录”。

### 方式 B：从源码安装运行

#### 1. 准备

- Windows x64 与官方电脑微信，使用你自己的账号。
- 安装 [Node.js](https://nodejs.org/) 22 或更高版本的 **x64** 版本；本项目实测 Node.js 24。
- 下载本仓库 ZIP 并完整解压，或使用 Git：

```powershell
git clone https://github.com/QuakeSkye/miniapp-pc-helper.git
cd miniapp-pc-helper
```

不要只下载 `start-hema.cmd`：它需要项目源码和依赖。

#### 2. 首次安装

双击 `install.cmd`。也可在项目目录执行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\setup.ps1
```

安装脚本按 `package-lock.json` 安装依赖，随后明确执行 Frida 原生组件安装并检查源码。它不会启动注入、修改系统代理或安装证书。执行策略参数只作用于本次 PowerShell 进程。

安装需要能访问 npm 官方仓库及 GitHub Releases。如果网络必须使用你自己的 HTTP 代理：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\setup.ps1 -Proxy http://127.0.0.1:你的代理端口
```

把端口替换成你的实际配置。不要原样复制占位文字，也不需要为了使用目标小程序而开启 VPN。

### 3. 启动

推荐双击 `open-hema-panel.cmd` 打开中文控制面板，点击“启动 / 修复”。面板会核实进程是否仍存在，显示“未运行／等待目标小程序连接／已放行”，并提供停止按钮。关闭面板不停止后台；完全退出微信或重启电脑后，可再次打开面板自行启动，不需要 AI 参与。

如果显示等待连接而小程序仍被挡住，请在小程序右上角“…”菜单选择“重新进入小程序”；仅关闭窗口有时会复用旧缓存。修复按钮会先停止旧辅助再重新挂载，可能关闭当前调试中的目标小程序窗口。

原有的无界面启动方式仍可用：

1. 登录电脑微信，打开“发现 → 小程序”，先停留在小程序列表。
2. 双击 `start-hema.cmd`，等待启动成功。
3. 从微信中打开**盒马鲜生**、**超盒算 NB** 或**山姆会员商店**。
4. 需要时，由你自己阅读并确认对应小程序的协议、完成登录或其他授权。

本项目的启动器只允许已验证的 **WMPF `26073`、`26308` 与 `26318`**。这里的版本是微信的小程序框架版本，**不是微信主程序版本，也不是小程序包版本**。不匹配时会停止，不会自动换用其他版本偏移。

辅助程序持续运行期间，可以关闭、重开目标小程序；首次画面可能短暂显示限制页，随后自动放行。完全退出微信或重启电脑后，重新按上述启动步骤操作。没有设置开机自启或计划任务。

目前请一次只打开一个目标小程序。切换鲜生、NB 或山姆时，用小程序右上角圆形关闭按钮结束当前目标，再打开另一个；仅隐藏/最小化窗口可能保留调试连接。上游桥接共享 CDP 会话，尚未支持多个目标同时调试。普通非目标小程序不进入该调试通道。

原生启动钩子在修改启动标志、场景和调试连接之前，会先核对两个独立的 AppID 字段（在 `26073`、`26308` 与 `26318` 上均已核实位于偏移 `176` 与 `208`），只有白名单目标匹配时才切换调试模式；未知标识、字段不一致或无法读取时均保持原样。

### 4. 检查是否真的成功

- 首页能够操作，而不只是遮罩消失。
- 搜索“牛奶”等普通商品，能得到商品名称、价格与规格。
- 能进入商品详情。
- 点击右上角关闭，再从微信打开，仍能恢复。
- 本地 `hema-watch-status.json` 的 `state` 应为 `patched`。

只看到调试端口、`script loaded` 或 `miniapp client connected`，**不能据此认定功能已经恢复**。这些步骤分别验证不同阶段。

### 5. 停止与恢复

双击 `stop-hema.cmd`，然后关闭重开目标小程序。

程序会先停止自动重应用，再尝试恢复本次内存中的原方法，最后停止本地调试器。停止调试器可能同时关闭当前调试中的目标小程序窗口。官方安装包及磁盘上的小程序包均不作修改。

## 工作原理

```text
官方电脑微信 / WMPF 26073、26308 或 26318
  → 原生启动层先核对双字段 AppID，仅为白名单目标启用本机 CDP
  → watcher 核对逻辑层 AppID 并按目标策略分发
    ├─ 盒马鲜生 / 超盒算 NB：在周期检查处临时修改 isBannedPlatform 及缓存，继续原有协议队列
    └─ 山姆会员商店：临时调整 utils/platformGuard.js（及 onlineConfig.allowComputerAccess），
       若已跳至 pages/pcGuide/index 则切回 pages/membership/index 并恢复原始初始化
  → 新会话创建后自动重复
```

原生调试钩子挂载的是微信小程序的公共运行时，但在修改启动标志、场景和调试连接之前，先通过已验证的启动结构核对 AppID；其他小程序不改变启动参数。JavaScript 平台补丁再独立检查 AppID。设备 API 仍会报告真实的 `windows`，不会全局伪造手机信息。程序不会替你接受协议，不读取或导出账号 token，不自动加购、下单或支付。

调试服务仅监听 `127.0.0.1:9421` 与 `127.0.0.1:62000`。不要将其映射或转发到外网。

## 文件与文档

| 文件 | 用途 |
|---|---|
| `install.cmd` / `setup.ps1` | 首次依赖安装与源码检查 |
| `open-hema-panel.cmd` / `hema-panel.ps1` | 自助中文状态面板、启动修复及停止 |
| `get-hema-status.ps1` | 检查真实监听和 watcher 进程，忽略已退出进程的旧状态 |
| `start-hema.cmd` / `start-hema.ps1` | 启动本地调试器及 watcher |
| `stop-hema.cmd` / `stop-hema-debug.ps1` | 停止与恢复 |
| `hema-watch.mjs` | 新会话识别、策略分发与自动重应用 |
| `hema-targets.json` / `hema-targets.mjs` | 原生层与客户端共用的 AppID 白名单与策略映射 |
| `hema-session.mjs` | 停止恢复与诊断使用的单次客户端 |
| `frida/config/win32/addresses.26073.json` | WMPF `26073` 已验证原生偏移 |
| `frida/config/win32/addresses.26308.json` | WMPF `26308` 已验证原生偏移 |
| `frida/config/win32/addresses.26318.json` | WMPF `26318` 已验证原生偏移 |
| [AGENTS.md](AGENTS.md) | AI 操作顺序、边界和成功判据 |
| [更新日志](CHANGELOG.md) | 各版本功能升级与问题修复记录 |
| [故障处理](docs/TROUBLESHOOTING.md) | 安装、连接、白屏及签名变化 |
| [验证记录](docs/VALIDATION.md) | 已测范围及未测范围 |
| [上游来源](UPSTREAM.md) | 原始项目、版本配置来源和修改说明 |

`logs/` 和 `hema-watch-status.json` 是本机生成文件，已加入 `.gitignore`。提交 issue 时只提供必要的脱敏错误信息。

## 版本变化

微信或目标小程序更新后可能失效。出现 `unsupported_module_signature` 时，程序会保留原有限制并停止该次修改。不要把“有一个 JSON 偏移文件”等同于已适配；新版本需要独立验证，不能盲用旧版本偏移。

## 许可与致谢

沿用上游 **GPL-2.0-only**，见 [LICENSE](LICENSE)。核心调试框架来自 evi0s/WMPFDebugger；`26073` 配置由 cdpidan 在 [issue #306](https://github.com/evi0s/WMPFDebugger/issues/306#issuecomment-6658603423) 提供。完整来源与本项目修改见 [UPSTREAM.md](UPSTREAM.md)。
