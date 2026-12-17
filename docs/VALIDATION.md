# Validation record

## 2026-11-11 — one Windows x64 computer

| Item | Observed result |
|---|---|
| WeChat mini-program runtime | flue.dll 2.5.8.26073 |
| Hema AppID | wx26a31270d9ab25e0 |
| Hema page package | 169 during the successful run; initial static research used 168 |
| Node.js | 24.18.0 x64 |
| Frida | 17.18.0 |
| Upstream base | 9be0b2d0bd9875bd21a104a2279ad4304b46388b |
| Loopback listeners | 127.0.0.1:9421 and 127.0.0.1:62000 |
| Native debug connection | successful with issue #306 26073 config |
| Logic context identity | exact Hema AppID confirmed |
| Device platform after patch | still windows |
| Agreement | normal dialog appeared; human confirmed through the UI |
| Homepage | current commodity content loaded |
| Search | 牛奶 returned actual product names/prices |
| Product detail | 盒马日日鲜 屋型鲜牛奶 950ml opened, price/specifications/reviews visible |
| Reopen | ordinary close/reopen and top-right close/reopen observed; watcher reapplied |
| Fresh helper startup | stop script followed by launcher observed; Hema patched and homepage operable |

No chat content, account tokens, phone numbers, delivery addresses, machine-specific paths or screenshots are part of this published record.

## Not established

- Compatibility on a second computer, Windows ARM64, macOS or Linux.
- Compatibility with another WMPF version or future Hema module signatures.
- Cart, orders, payment, or all possible login/permission flows.
- Unattended operation across OS reboots. No automatic startup was configured.

## 2026-11-12 — 超盒算 NB extension

Verified identity: `wx28be50015b0f8a29`, title `超盒算NB 真实惠 够放心`, mini-program page package 148, same WMPF 26073 / Windows x64 environment.

- Local source inspection confirmed the same `isBannedPlatform` / `bannedPlatformCache` / agreement-queue design, with a distinct AppID.
- Added an explicit shared target allowlist instead of permitting arbitrary mini-programs; both session client and watcher use it.
- Runtime patch removed the unsupported-environment screen and showed the normal NB privacy agreement. The human user confirmed it through the UI.
- Homepage loaded; searching `纯牛奶` returned real products and prices. Opened `NB 纯牛奶 1L` detail with price, specification and ingredient/detail sections.
- Closed NB using its top-right close button and reopened it through its official entry; the watcher identified the new NB session, reapplied, and the homepage remained operable without repeating the consent prompt.
- Multiple simultaneous mini-program debug sessions are not established: the upstream CDP bridge shares IDs/state. Tests and instructions use one supported target at a time; switch by closing the current one first.
- No cart/order/payment actions were taken. No account, address, phone, traffic dump or screenshot is published.

Source/lockfile/installer checks in CI are separate from these live observations. Do not mark another environment supported until native connection, UI behavior, live search, product detail and reopen are independently verified there.

## Publication checks — 2026-11-11

- Repeated setup in a separate clean directory using Windows PowerShell 5.1, public-registry npm lockfile, and a locally configured proxy for downloads: dependency install, Frida local runtime loading, TypeScript and JavaScript syntax checks passed.
- Corrected native-argument quoting exposed by that clean-directory PowerShell 5.1 test.
- Local PowerShell parser checks and idempotent start while helpers were already running passed.
- Checked publication files for machine-specific user paths and token patterns; runtime output and dependencies are ignored.
- CI is intended to repeat source/PowerShell parsing checks on Node.js 22/24; it does not replace live WeChat validation.

## 2026-11-12 — native launch scope correction

User reported an unrelated ordinary mini-program (WorkBuddy) showing a developer-permission error. Static review confirmed the previous hook changed the native debug flag/scene for all qualifying launches, before the JS-level allowlist could act. The previous helper was stopped before further verification.

- A read-only native launch probe identified two inline AppID strings at offsets 176 and 208 in the resolved 26073 launch config. Both matched for Hema; the same fields held a non-target identity for WorkBuddy. No other application identities or user data were logged/published.
- Added a fail-closed gate before any native launch writes. The two strings must be valid, equal and allowlisted. Unreadable/unknown layouts and unrelated identities leave args[1] and launch configuration untouched.
- WorkBuddy ordinary entry opened normally with the old helper stopped. With the corrected helper running, used its normal "re-enter mini-program" action to force a new launch: UI normal, no developer-permission error, native log confirmed non-target launch unchanged. Did not submit messages or interact with its account tasks.
- Regressed Hema Fresh: native gate logged the exact allowlisted target, CDP connected, watcher patched and homepage operable.
- Regressed NB: native gate logged NB, watcher patched and homepage operable. Its bridge must be tested without an old hidden Fresh debug connection; using the top-right mini-program close button ended that connection. WorkBuddy remained a normal non-debug target.
- Five simulated native mutation-order regression tests passed: unrelated ID, malformed/mismatched/unreadable identity, unsupported scene, and both supported targets. These tests do not substitute for the live observations above.
- Helper remains running with native gating; no automatic startup configured and no WeChat/mini-program package files changed.

## 2026-11-12 — self-service controls

Observed both background helper processes absent while an old status file still existed. The exact cause of their exit was not established. Added a process-aware status script, a visible Chinese WinForms panel and a `-Repair` launch option; no longer rely on stale state files as proof of liveness.

Windows PowerShell 5.1 CLI checks observed stopped → repair/start → waiting-for-miniapp. Panel processes exposed the expected window title and were responsive. The panel uses UTF-8 BOM for Windows PowerShell 5.1 and a per-session mutex to prevent duplicate panels. No startup task or new native-hook changes were made by this UI addition.

## 2026-12-01 — WMPF 26308 adaptation & Sam's Club (山姆会员商店) extension

Same Windows x64 computer after official WeChat runtime upgraded to WMPF **26308** (`RadiumWMPF\26308\extracted\runtime`).

| Item | Observed result |
|---|---|
| WeChat mini-program runtime | WMPF 26308 (`flue.dll`) |
| Sam's Club AppID | `wxb344a8513eaaf849` (main package `403` during static analysis) |
| Native offset derivation | Read-only `frida/autodetect/win32.js` produced `LoadStartHookOffset: 0x2e86700`, `CDPFilterHookOffset: 0x3a8fd70`, `CastToJsonHookOffset: 0xbbfeaa0` and identical struct offsets; read-only launch probe verified inline AppID strings at offsets `[176, 208]` |
| Additional launch scenes | Observed scenes `1065` and `1183` on PC WeChat entry for `wxb344a8513eaaf849`; added common entry scenes while keeping `1000` strictly excluded and `1101` silently ignored |
| Loopback listeners | `127.0.0.1:9421` and `127.0.0.1:62000` only |
| Sam's Club patch mechanism | `utils/platformGuard.js` (`isPCBlocked`, `shouldGuardPlatform`, `redirectIfPC`) + `common/onlineConfig/index.js` (`allowComputerAccess: true`) + recovery from `/pages/pcGuide/index` back to `/pages/membership/index`; global `wx.getSystemInfoSync()` / `wx.getDeviceInfo()` left reporting Windows |
| Live verification (user-confirmed) | Sam's Club bypassed `/pages/pcGuide/index` and opened normally (including close/reopen); Hema Fresh (`wx26a31270d9ab25e0`) and 超盒算 NB (`wx28be50015b0f8a29`) regressed and patched cleanly on WMPF 26308; non-target mini-program logged `[scope] non-target launch left unchanged` |
| Automated checks | `npm run check` (TypeScript, JS syntax, 24 native-scope unit tests covering both 26073 and 26308) and PowerShell `Parser.ParseFile` checks passed |

### Still not established

- Compatibility on other computers, Windows ARM64, macOS, Linux, or future WMPF / mini-program package updates.
- Cart, checkout, orders, payment, or sensitive risk-control/challenge flows (such as Tongdun/Turing/gateway-challenge triggers during checkout or account mutations).
- Multiple simultaneous target debug sessions remain unsupported; switch targets by closing the active one with its top-right close button first.

## 2026-12-07 — WMPF 26318 adaptation

Same Windows x64 computer after official WeChat runtime upgraded to WMPF **26318** (`RadiumWMPF\26318\extracted\runtime`).

| Item | Observed result |
|---|---|
| WeChat mini-program runtime | WMPF 26318 (`flue.dll`) |
| Native offset derivation | Read-only `frida/autodetect/win32.js` produced `LoadStartHookOffset: 0x2e876c0`, `CDPFilterHookOffset: 0x3a90ea0`, `CastToJsonHookOffset: 0xbbff8c0` and identical struct offsets; read-only launch probe verified inline AppID strings at offsets `[176, 208]` |
| Loopback listeners | `127.0.0.1:9421` and `127.0.0.1:62000` only |
| Live verification (user-confirmed) | All three allowlisted targets — Hema Fresh (`wx26a31270d9ab25e0`), Sam's Club (`wxb344a8513eaaf849`), and 超盒算 NB (`wx28be50015b0f8a29`) — connected via native gate, patched, and opened normally on WMPF 26318 |
| Automated checks | `npm run check` (36 native-scope unit tests covering 26073, 26308, and 26318), C# launcher build check, and PowerShell `Parser.ParseFile` checks passed |

Still not established: cart/order/payment flows, non-x64/other OS environments, or future WMPF/package updates.

## 2026-12-17 — Hema popup z-index reset fix

Same Windows x64 computer on WMPF **26318** with Hema Fresh (`wx26a31270d9ab25e0`, page package `176`).

| Item | Observed result |
|---|---|
| Issue & root cause | On Windows launch, Hema's platform-ban dialog (`zIndex: 9999999`) could run before `hema-watch.mjs` applied the JS patch, leaving `getApp().globalZIndex` polluted at `>= 9999999`. Once `globalZIndex` exceeded `10000000`, WeChat WebView's `rpx` style rewriter clamped `.mot-popup` inline `z-index` values (when `style` contained `rpx`, such as the product-parameter sheet's `--mM: 36rpx`) down to `10000000`, while `.mot-overlay` (without `rpx`) stayed above `10000000` and covered the dialog. |
| Patch update | Updated `hema-watch.mjs` and `hema-session.mjs` to reset `getApp().globalZIndex` back to `1000` whenever `>= 9999999` (immediately after `popup.clear()` and with a `50ms` follow-up timer cleared on `restore()`), preserving the pre-reset value in `__HEMA_DESKTOP_DIAG__.originalGlobalZIndex`. |
| Live verification (user-confirmed + read-only CDP) | Reopening Hema Fresh observed `originalGlobalZIndex: 10000000` reset to `1000` (`1001` on popup open); clicking "成分配料" opened the "商品参数" sheet with both `.mot-overlay` and `.mot-popup` at `z-index: 1001` and interactive popup content on top. User confirmed 超盒算 NB (`wx28be50015b0f8a29`) and 山姆会员商店 (`wxb344a8513eaaf849`) do not exhibit this product-parameter popup issue. |
| Automated checks | `npm run check`, PowerShell `Parser.ParseFile` checks across `*.ps1`, and `scripts/build-release.ps1 -Version v1.0.4 -ReuseLocalFrida` (including bundled Node/Frida and single-file `.exe --smoke-test`) passed. |

## 2026-12-17 — v1.0.5 Desktop GUI redesign, Glass Fresh icon & system tray

Windows x64 desktop launcher (`launcher/MiniappPcHelper.cs`), icon assets (`assets/logo.png`, `assets/app.ico`), screenshot (`assets/screenshot-panel.png`), and release workflow (`.github/workflows/release.yml`, `CHANGELOG.md`, `README.md`).

| Item | Observed result |
|---|---|
| UI & brand assets | Redesigned `ControlPanelForm` and `ExtractSplashForm` with a spacious two-column Bento layout (`740×456`, DPI-scaled, double-buffered custom controls), non-technical user copy, embedded `miniapp.logo.png`, and multi-size `assets/app.ico` derived from the chosen "玻璃鲜购" icon. |
| System tray behavior | Added `NotifyIcon` and `ContextMenuStrip` on `ControlPanelForm`: clicking `×` (`CloseReason.UserClosing`) cancels close and hides to the Windows notification area with a one-time balloon tip; left-clicking the tray icon or relaunching the `.exe` (`RegisterWindowMessage("MiniappPcHelper_ShowMainWindow_v1")` + `PostMessage`) restores and focuses the window; tray context menu exposes status, `打开主窗口`, `启动 / 修复`, `停止辅助`, and `停止辅助并退出`. |
| Live user verification | User launched local `miniapp-pc-helper-v1.0.5-win-x64.exe` and confirmed closing minimizes cleanly to the system tray, restoring works, and mini-program helper controls work normally. |
| Automated checks | `npm run check` (`tsc --noEmit`, `node --check`, 36/36 `native-scope.test.cjs`), `Parser.ParseFile` across all `*.ps1`, `CHANGELOG.md` release-note extraction check, and `scripts/build-release.ps1 -Version v1.0.5 -ReuseLocalFrida` (bundled Frida + Node tests + `.exe --smoke-test`) passed. |
