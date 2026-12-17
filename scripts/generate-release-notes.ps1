param(
    [Parameter(Mandatory = $true)]
    [string]$Version,
    [string]$ChangelogPath = 'CHANGELOG.md',
    [string]$OutFile = 'release\RELEASE_NOTES.md'
)
$ErrorActionPreference = 'Stop'

$notes = ''
if (Test-Path -LiteralPath $ChangelogPath) {
    $lines = Get-Content -LiteralPath $ChangelogPath -Encoding UTF8
    $escapedTag = [regex]::Escape($Version)
    $capture = $false
    $buf = [System.Collections.Generic.List[string]]::new()
    foreach ($line in $lines) {
        if ($line -match "^##\s+$escapedTag(?:\s|$)") {
            $capture = $true
            continue
        }
        if ($capture -and $line -match '^##\s+') {
            break
        }
        if ($capture) {
            $buf.Add($line)
        }
    }
    $notes = ($buf -join "`n").Trim()
}

if (-not $notes) {
    $notes = '详见 [CHANGELOG.md](https://github.com/QuakeSkye/miniapp-pc-helper/blob/main/CHANGELOG.md)。'
}

$template = @'
## 本次更新

__NOTES__

> 完整更新记录见 [CHANGELOG.md](https://github.com/QuakeSkye/miniapp-pc-helper/blob/main/CHANGELOG.md)。

## 免安装单文件应用（推荐，双击即用）

直接下载下方 **`miniapp-pc-helper-__TAG__-win-x64.exe`**，**无需解压、无需安装 Node.js、无需配置代理**，双击即可打开原生中文控制面板（全程零命令行黑窗）。

- **首次双击**：自动将内置运行环境静默缓存到 `%LocalAppData%\miniapp-pc-helper\`（约 2～4 秒），随后自动打开控制面板。
- **后续使用**：每次双击直接秒开控制面板；点击右上角 `×` 自动最小化到右下角系统托盘并保持后台运行，左键托盘图标或再次双击 `.exe` 可唤回窗口，右键托盘菜单支持一键启动 / 停止 / 停止并退出。
- 同时提供绿色目录版 `miniapp-pc-helper-__TAG__-win-x64.zip`，供需要直接查看或修改脚本的高级用户选用。

### 当前支持范围
- **系统架构**：Windows 10 / 11 x64
- **已验证微信 WMPF 运行时**：`26073`、`26308`、`26318`（不匹配时程序会主动停止保护）
- **支持白名单小程序**：
  - 盒马鲜生（`wx26a31270d9ab25e0`）
  - 超盒算 NB（`wx28be50015b0f8a29`）
  - 山姆会员商店（`wxb344a8513eaaf849`）
- 普通非目标小程序保持原生启动，不进入调试通道。

### 快速使用
1. 登录官方电脑微信，进入 **发现 → 小程序** 列表。
2. 双击 `miniapp-pc-helper-__TAG__-win-x64.exe` 打开控制面板，点击 **启动 / 修复**。
3. 从微信打开盒马鲜生、超盒算 NB 或山姆会员商店（如仍被拦截，点右上角 `…` → **重新进入小程序**）。
4. 一次请只打开一个目标小程序；切换目标前请先用右上角圆形关闭按钮关闭当前目标。

### 安全与校验提示
- 本发布包由 GitHub Actions 在干净云端环境自动构建，可使用 `SHA256SUMS.txt` 校验文件完整性。
- 因个人开源项目未购买商业代码签名证书，且内置开源动态插桩组件 `frida_binding.node`，首次双击时 Windows SmartScreen 可能提示“Windows 已保护你的电脑”，核对 `SHA256` 后点 **更多信息 → 仍要运行** 即可。
- 仅监听本机 `127.0.0.1:9421` 与 `127.0.0.1:62000`，不修改磁盘上的微信或小程序包，不代用户同意协议、不读取导出账号凭据。
- 遵循 `GPL-2.0-only` 开源许可，程序内置完整源码与许可说明（可在面板左下角点“查看运行目录”随时审计）。
'@

$releaseBody = $template.Replace('__TAG__', $Version).Replace('__NOTES__', $notes)
$fullOut = if ([System.IO.Path]::IsPathRooted($OutFile)) { $OutFile } else { Join-Path (Get-Location) $OutFile }
$outDir = Split-Path -Parent $fullOut
if ($outDir -and -not (Test-Path -LiteralPath $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}
[System.IO.File]::WriteAllText($fullOut, $releaseBody, [System.Text.UTF8Encoding]::new($false))
Write-Host "[release] Generated release notes -> $fullOut"
