# HaloDeck AI 插件开发速查手册 / AI Plugin Authoring Guide (SDK v1)

> **设计目标 / Purpose**：本手册为 **Claude / Cursor / Antigravity / ChatGPT / DeepSeek** 等 AI 编程助手量身定制。直接将本文件全文（或核心章节）粘贴给 AI，即可在 3 分钟内零踩坑生成符合 HaloDeck Plugin SDK v1 规范的掌机插件（支持主界面 `console` 与 `440px` 游戏内快捷侧栏 `qam`、深/浅双主题、中英双语、手柄方向键导航及独立后端子进程）。
>
> **English Summary**: Paste this single-file reference directly into any AI coding assistant to generate production-ready HaloDeck v0.6+ plugins (sandboxed iframe UI + optional UTF-8 stdio JSON-RPC 2.0 backend) with zero external runtime dependencies.

---

## 0. 直接启用跨 Agent 标准 Skill / Use the Standard Agent Skill

本仓库已内置符合开放 Agent Skills 规范的插件开发 Skill：[`/.agents/skills/halodeck-plugin-dev/SKILL.md`](../.agents/skills/halodeck-plugin-dev/SKILL.md)，可直接在主流 AI 编程工具中自动发现或一键安装：

- **Antigravity / Claude Code / Codex / Cursor / DeepSeek Harness (`dsh`)**：克隆或打开本仓库后，直接对 AI 说 **「帮我写一个 HaloDeck 掌机插件……」** 或 **「Create a HaloDeck plugin for ...」**，工具会自动加载 `.agents/skills/halodeck-plugin-dev/SKILL.md` 并按验证门禁自动执行 `node --check`、`pack-plugin.ps1 -AuditOnly`、后端冒烟与 `440×720` 双主题验收。
- **跨项目全局安装（`npx skills`）**：在任意终端执行 `npx skills add Lokilankaaa/HaloDeck --skill halodeck-plugin-dev` 即可安装到你的个人 Skill 库中复用。

---

## 1. 目录结构 / Directory Layout

```text
<plugin-id>/                    # 目录名必须与 plugin.json 的 id 完全一致
├── plugin.json                 # 必需 / Required: 插件清单
├── index.html                  # 必需 / Required: 前端入口 (entry 也可为 ui/index.html)
├── style.css                   # 推荐 / Recommended: 响应双主题与 440px QAM
├── app.js                      # 推荐 / Recommended: 业务逻辑与中英双语
├── pack.ps1                    # 可选 / Optional: 一键打 .zip 包
└── backend/                    # 可选 / Optional: 独立本地后端进程
    └── worker.ps1              # 支持 .ps1 / .cmd / .bat / .exe
```

- 安装路径：`%LOCALAPPDATA%\HaloDeck\plugins\<plugin-id>\`
- 私有数据目录：`%LOCALAPPDATA%\HaloDeck\plugin_data\<plugin-id>\`（卸载插件默认保留）

---

## 2. `plugin.json` 清单规范 / Manifest Schema (`schemaVersion: 1`)

```json
{
  "schemaVersion": 1,
  "id": "author.my-plugin",
  "name": "我的掌机插件 · My Plugin",
  "version": "1.0.0",
  "author": "yourname",
  "category": "utility",
  "description": "一句话说明插件功能 / One-line description",
  "homepage": "https://github.com/yourname/halodeck-my-plugin",
  "minHaloDeckVersion": "0.6.4",
  "icon": "",
  "mount": ["console", "qam"],
  "activation": ["onView"],
  "entry": "index.html",
  "backend": {
    "type": "stdio-jsonrpc",
    "executable": "backend/worker.ps1",
    "args": [],
    "idleTimeoutSeconds": 300
  },
  "permissions": ["storage", "shell:openFolder", "backend"]
}
```

### 严格校验规则 / Strict Validation Rules (`PluginManifest.cs`)
- `schemaVersion`: 必须为 `1`。
- `id`: 正则 `^[a-z0-9][a-z0-9._-]{2,63}$`，3–64 位小写字母/数字/`. _ -`，禁止 `..`。
- `mount`: 仅允许 `"console"`（主界面）与 `"qam"`（440px 侧栏抽屉）。
- `activation`: 仅允许 `"onView"`（默认，按需懒启动）与 `"onGameLaunch"`（游戏启动时唤醒后端，需同时声明 `events:game` + `backend`）。
- `entry` / `icon` / `backend.executable`: 必须是插件目录内的安全相对路径（禁止 `..`、盘符或以 `/` 开头）。
- `backend`:
  - `type`: 必须为 `"stdio-jsonrpc"`。
  - `executable`: 如 `"backend/worker.ps1"`；配置后**必须在 `permissions` 中包含 `"backend"`**。
  - `idleTimeoutSeconds`: 空闲回收秒数，宿主会限制在 `30..3600`（默认 `300`）。

### 合法权限白名单 / Allowed `permissions` (Exact 9 Values)

| 权限 / Permission | 能力说明 / Capability |
|---|---|
| `games:read` | 读取已扫描游戏库与当前运行游戏 (`getGames`, `getRunningGame`) |
| `telemetry:read` | 读取只读硬件遥测 FPS/功耗/温度/电量/刷新率 (`getTelemetry`) |
| `events:game` | 接收 `gameStarted` / `gameStopped` 生命周期事件 |
| `storage` | 读写本插件隔离 KV 持久化 (`storage.get/set/remove`) |
| `shell:openFolder` | 在资源管理器中打开本插件数据目录 (`shell.openDataFolder`) |
| `shell:openUrl` | 在默认浏览器打开安全 `https://` 链接 (`shell.openUrl`) |
| `ui:theme` | 覆写 HaloDeck 白名单主题 CSS 变量 (`theme.applyVariables/reset`) |
| `backend` | 启动并调用插件独立 `stdio-jsonrpc` 后端进程 (`backend.call`) |
| `input:sendKey` | 向当前前台游戏发送白名单功能键 (`Insert`/`Home`/`End`/`F1–F12`) |

> **Decky 安全审核规则 / Store Audit Rules (`scripts/pack-plugin.ps1`)**：
> 1. 源码仓禁止夹带预编译二进制（`.exe/.dll/.sys/.ocx/.msi/.pyd/.so/.dylib`）；
> 2. 禁止高危混淆/下载执行语句（`Invoke-Expression`、`IEX(`、`-EncodedCommand`、`DownloadString(`、`FromBase64String(`、`schtasks`、开机启动注册表项）。

---

## 3. 前端 SDK 速查 / `window.HaloDeckPlugin` API Cheatsheet

在 `index.html` 的 `<head>` 中引入宿主注入的官方 SDK：

```html
<script src="https://app.halodeck.local/plugin-sdk.js"></script>
```

| API | 返回值 / 说明 (Verified against `plugin-sdk.js`) |
|---|---|
| `await HaloDeckPlugin.ready()` | 初始化并返回上下文：`{ pluginId, pluginName, pluginVersion, permissions, theme, layout, language, haloDeckVersion, isElevated }` |
| `HaloDeckPlugin.whenReady` | 与 `ready()` 等价的 Promise |
| `await HaloDeckPlugin.getContext()` | 实时重新拉取上述上下文对象 |
| `HaloDeckPlugin.getLanguage()` / `.language` | 获取当前界面语言，如 `"zh-CN"` 或 `"en-US"` |
| `HaloDeckPlugin.onLanguageChange(fn)` | 监听语言实时切换，`fn(lang)`；返回取消订阅函数 |
| `HaloDeckPlugin.onThemeChange(fn)` | 监听主题/变量实时推送，`fn({ theme, surface, language, cssVars })`；返回取消订阅函数 |
| `HaloDeckPlugin.onGamepad(fn)` | 拦截手柄动作 (`"UP"\|"DOWN"\|"LEFT"\|"RIGHT"\|"A"\|"CONFIRM"`)；返回 `true` 消费，否则由 SDK 自动导航 |
| `await HaloDeckPlugin.getGames()` / `.games.list()` | 获取游戏数组（需 `games:read`） |
| `await HaloDeckPlugin.getRunningGame()` / `.games.getRunning()` | 获取当前运行游戏或 `null`：`{ id, title, platform, engine, installDirectory, targetRenderDirectory, mainExecutablePath, isCurrentlyRunning, runningPid, antiCheat }` |
| `await HaloDeckPlugin.getTelemetry()` / `.telemetry.get()` | 获取只读遥测对象（需 `telemetry:read`） |
| `await HaloDeckPlugin.storage.get(key)` | 读取插件隔离 KV 值，不存在返回 `null`（需 `storage`） |
| `await HaloDeckPlugin.storage.set(key, value)` | 保存任意可 JSON 序列化值（需 `storage`） |
| `await HaloDeckPlugin.storage.remove(key)` | 删除指定键（需 `storage`） |
| `await HaloDeckPlugin.backend.call(method, params, timeoutMs?)` | 调用独立后端 JSON-RPC 方法，默认超时 `30000`ms（需 `backend`） |
| `HaloDeckPlugin.onEvent(fn)` | 订阅所有宿主与后端事件：`fn(eventName, data)`；返回取消订阅函数 |
| `HaloDeckPlugin.on(eventName, fn)` | 订阅指定名称事件：`fn(data)`；返回取消订阅函数 |
| `HaloDeckPlugin.ui.toast(message, kind?)` / `.toast(...)` | 弹出原生提示框，`kind`: `"info" \| "success" \| "warn" \| "error"` |
| `await HaloDeckPlugin.shell.openDataFolder()` / `.openDataFolder()` | 打开本插件数据目录（需 `shell:openFolder`） |
| `await HaloDeckPlugin.shell.openUrl(url)` / `.openUrl(url)` | 打开安全 `https://` 网页（需 `shell:openUrl`） |
| `await HaloDeckPlugin.theme.applyVariables(vars)` / `.setVariables(vars)` / `.reset()` | 覆写或还原白名单主题 CSS 变量（需 `ui:theme`） |
| `await HaloDeckPlugin.sendKey(vk)` | 发送白名单虚拟键码（需 `input:sendKey`） |

---

## 4. 独立后端选型与协议 / Backend Options & JSON-RPC 2.0 Protocol

HaloDeck **v0.6.5+** 原生支持两类零外部依赖独立后端，按复杂度按需选用：

| 方案 / Option | 适用场景 / Best For | 打包体积与运行方式 / Runtime & Size |
|---|---|---|
| **C# 12 (`.NET 8`)** `backend-src/*.csproj` → `backend/*.dll` **(推荐 / Recommended)** | 完整功能/官方插件（HTTP 服务、XML/JSON 解析、Win32/WinRT P/Invoke、原生 `async/await`） | 仅需 `<UseAppHost>false</UseAppHost>`，zip 约 **30–50 KB**；由宿主自带 `HaloDeck.exe --plugin-worker <dll>` 隔离加载运行，**用户端零安装 .NET 运行时** |
| **PowerShell 5.1** `backend/worker.ps1` | `<150` 行轻量胶水脚本（无需编译，开箱即改即测，如 `plugins/template/`） | 纯文本脚本，由 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File` 启动 |

- 环境变量自动注入：`HALODECK_PLUGIN_ID`、`HALODECK_PLUGIN_DIR`、`HALODECK_PLUGIN_DATA_DIR`、`HALODECK_PLUGIN_API=1`。
- 所有后端进程绑定在 Win32 Job Object 下，主程序退出时自动零残留回收。
- C# 插件源码仓**仅提交 `backend-src/` 源码**（严禁提交 `.dll`/`.exe`）；本地调试可运行 `.\scripts\pack-plugin.ps1 -PluginDir <目录> -BuildInPlace`，发包与商店 CI 会自动编译并清理 `bin/`/`obj/`。

### 通信契约 / Line-Delimited UTF-8 JSON-RPC 2.0
1. **请求（Host → `stdin`）**：`{"jsonrpc":"2.0","id":"p_1","method":"ping","params":{...},"context":{...}}`
2. **成功响应（`stdout` → Host）**：`{"jsonrpc":"2.0","id":"p_1","result":{...}}`
3. **错误响应（`stdout` → Host）**：`{"jsonrpc":"2.0","id":"p_1","error":{"code":-32000,"message":"..."}}`
4. **主动推送前端事件（`stdout` → Host → `HaloDeckPlugin.on("myEvent", fn)`）**：
   **注意：`method` 必须固定为 `"event"`，`params` 必须含 `name` 与 `data`！**
   `{"jsonrpc":"2.0","method":"event","params":{"name":"myEvent","data":{"percent":50}}}`
5. **调试日志**：写入 `stderr`（C# `Console.Error.WriteLine` / PS `[Console]::Error.WriteLine`），不要向 `stdout` 打印非 JSON 文本！

### 方案 A：C# `.NET 8` 后端最小骨架（`backend-src/MyPlugin.csproj` + `Program.cs`，推荐）

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseAppHost>false</UseAppHost>
  </PropertyGroup>
</Project>
```

> 完整生产范例见仓库内置的 [`examples/plugins/halodeck.lan-drop/backend-src/`](../examples/plugins/halodeck.lan-drop/backend-src/) 与 [`examples/plugins/halodeck.lossless-scaling/backend-src/`](../examples/plugins/halodeck.lossless-scaling/backend-src/)。
>
> **真机避坑要点（C# `.NET 8` 插件必读）**：
> - **不要手动改 `Console.InputEncoding` / `OutputEncoding`**：`HaloDeck.exe` 是无控制台 `WinExe`，宿主 `PluginWorkerRunner` 已通过 `Console.SetIn/Out/Error` 预绑定无 BOM UTF-8 管道流（仍建议 `TrimStart('\uFEFF')` 防御）。
> - **调用 WinRT 接口零膨胀**：切勿把 `TargetFramework` 改成 `net8.0-windows10.0.19041.0`（会把 22 MB `Microsoft.Windows.SDK.NET.dll` 打进插件包）；请通过 `combase.dll` 原生 WinRT COM 激活（参考 `WiFiDirectHotspot.cs`），让插件包维持 ~65 KB。
> - **局域网监听记得临时放行防火墙**：Windows Wi-Fi 默认常为 `Public` 公用网络，监听 `HttpListener` 时应在启动时按需添加临时入站放行规则（`profile=any`），并在停止与 `finally` 中务必清理。
> - **用独立便携版验测**：测试 `.dll` 插件请针对 `dotnet publish --self-contained true` 产出的 `HaloDeck.exe --plugin-worker`（去除 `DOTNET_ROOT`、`CreateNoWindow = true`）并实测中文 UTF-8 往返。

### 方案 B：轻量 PowerShell 后端骨架（`backend/worker.ps1`）

```powershell
param()
$ErrorActionPreference = "Stop"
[Console]::InputEncoding  = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

$dataDir = if ($env:HALODECK_PLUGIN_DATA_DIR) { $env:HALODECK_PLUGIN_DATA_DIR } else { Join-Path $env:TEMP "halodeck_plugin_data" }
New-Item -ItemType Directory -Force -Path $dataDir | Out-Null

function Send-Json([hashtable]$Payload) {
    $line = ($Payload | ConvertTo-Json -Compress -Depth 10)
    [Console]::Out.WriteLine($line)
    [Console]::Out.Flush()
}

function Send-Event([string]$Name, $Data) {
    Send-Json @{
        jsonrpc = "2.0"
        method  = "event"
        params  = @{ name = $Name; data = $Data }
    }
}

[Console]::Error.WriteLine("[worker] started pid=$PID dataDir=$dataDir")

while ($null -ne ($line = [Console]::In.ReadLine())) {
    $line = $line.TrimStart([char]0xFEFF).Trim()
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $req = $null
    try {
        $req = $line | ConvertFrom-Json
        $id = $req.id
        $method = [string]$req.method
        $p = $req.params

        switch ($method) {
            "ping" {
                Send-Json @{ jsonrpc = "2.0"; id = $id; result = @{ pong = $true; workerPid = $PID } }
            }
            "echo" {
                Send-Event "progress" @{ percent = 100; text = "done" }
                Send-Json @{ jsonrpc = "2.0"; id = $id; result = @{ echoed = $p.message; time = (Get-Date).ToString("o") } }
            }
            default {
                Send-Json @{ jsonrpc = "2.0"; id = $id; error = @{ code = -32601; message = "Method not found: $method" } }
            }
        }
    } catch {
        [Console]::Error.WriteLine("[worker] error: $($_.Exception.Message)")
        $errId = if ($req -and $null -ne $req.id) { $req.id } else { $null }
        Send-Json @{ jsonrpc = "2.0"; id = $errId; error = @{ code = -32000; message = $_.Exception.Message } }
    }
}
```

---

## 5. 双主题 CSS 变量、440px QAM 布局与手柄导航 / Theming, 440px QAM & Gamepad Nav

### 宿主自动同步的 CSS 变量 / Injected Theme Tokens

`plugin-sdk.js` 会自动设置 `<html data-theme="aurora|frost" data-surface="console|qam">` 并同步以下 CSS 变量：

| CSS Variable | Aurora Dark (深色默认) | Frost Light (浅色凝霜) | 用途 / Usage |
|---|---|---|---|
| `--bg-base` / `--bg-app` | `#0e1014` | `#ebf1f9` | 页面主背景 |
| `--bg-elevated` | `rgba(20,23,29,0.88)` | `rgba(255,255,255,0.92)` | 悬浮层/顶栏 |
| `--bg-card` | `rgba(24,28,35,0.86)` | `#ffffff` | 卡片背景 |
| `--bg-row` / `--bg-subtile` | `rgba(31,36,45,0.72)` | `rgba(232,239,249,0.92)` | 次级按钮/列表行 |
| `--bg-well` | `rgba(11,13,17,0.88)` | `rgba(224,233,245,0.88)` | 凹槽/输入区/指标块 |
| `--text-primary` | `#f2f5fa` | `#0f172a` | 主文字 |
| `--text-secondary` | `#a7b1c2` | `#475569` | 次要说明 |
| `--text-muted` | `#6c7688` | `#64748b` | 弱化提示/时间戳 |
| `--border` | `rgba(255,255,255,0.09)` | `rgba(15,23,42,0.11)` | 细分割线/卡片描边 |
| `--border-strong` | `rgba(255,255,255,0.16)` | `rgba(15,23,42,0.20)` | 按钮/激活态描边 |
| `--accent` / `--accent-hover` | `#1a8cff` / `#3399ff` | `#2563eb` / `#1d4ed8` | 主题强调色 |
| `--accent-soft` | `rgba(26,140,255,0.16)` | `rgba(37,99,235,0.14)` | 浅强调底色 |
| `--radius-md` / `--radius-lg` | `10px` / `14px` | `10px` / `14px` | 控件/卡片圆角 |
| `--success` / `--warn` / `--danger` | `#22c55e` / `#f59e0b` / `#ef4444` | `#22c55e` / `#f59e0b` / `#ef4444` | 状态语义色 |

### 440px QAM 侧栏铁律 / QAM Layout Rules
1. `html, body { max-width: 100%; overflow-x: hidden; }`，绝不出现横向滚动条。
2. 所有 Flex/Grid 子项必须设 `min-width: 0;`，长路径/URL 使用 `overflow-wrap: anywhere` 或 `text-overflow: ellipsis`。
3. 按钮组使用 `flex-wrap: wrap` 或 `grid-template-columns: repeat(auto-fit, minmax(0, 1fr))`；避免原生 `<select>`（QAM 无焦点窗体下推荐用纯 DOM 分段按钮 / 芯片选择器）。
4. 控制台宽屏下可设 `max-width: 760px; margin: 0 auto;`，QAM 下自动撑满 `440px`。

### 掌机手柄导航 / Gamepad Navigation
- `plugin-sdk.js` 内置自动空间导航：所有可见的 `<button>`、`<input>`、`<textarea>`、`<select>` 以及带 `data-focusable="true"` 的自定义可点击元素，默认支持 **方向键移动焦点、`A` 确认/点击、左右键调节 `<input type="range">`、`B` 返回插件列表**。
- 焦点高亮样式由 SDK 自动注入 `.hd-gp-focus`。若需自定义局部快捷键，可注册 `HaloDeckPlugin.onGamepad((act) => { ... return true; })`。

---

## 6. 3 分钟 AI 提示词模板 / 3-Minute AI Prompt Template

### 中文版（直接复制发给 AI）

```text
请帮我基于 HaloDeck Plugin SDK v1 开发一个零外部运行依赖的掌机插件：
- 插件 ID：<author.my-plugin>（与目录名一致）
- 核心功能：<在这里描述你想要的功能，例如：一键切换某工具配置 / 快捷查攻略 / 局域网工具>
- 严格遵守以下规范：
  1. 输出目录包含 plugin.json、index.html、style.css、app.js（如需本地系统操作再加 backend/worker.ps1）。
  2. index.html 引入 <script src="https://app.halodeck.local/plugin-sdk.js"></script>，不引用任何外部 CDN。
  3. 完整支持中英双语（通过 HaloDeckPlugin.getLanguage() 与 onLanguageChange() 动态切换，英文模式零中文残留）。
  4. 使用 HaloDeck CSS 变量（--bg-base / --bg-card / --bg-well / --text-primary / --text-secondary / --accent / --border 等），同时适配 Aurora Dark 深色与 Frost Light 浅色主题。
  5. 完美适配 440px QAM 侧栏宽度（overflow-x: hidden、所有 flex/grid 子项 min-width: 0、零横向溢出），所有自定义可交互元素加 data-focusable="true"。
  6. 若含 PowerShell 后端 worker.ps1：使用 UTF-8 逐行 stdin/stdout JSON-RPC 2.0，推送事件固定用 {"jsonrpc":"2.0","method":"event","params":{"name":"...","data":{...}}}，禁止使用 Invoke-Expression / FromBase64String / 预编译二进制。
```

### English Version (Copy & Paste to AI)

```text
Build a zero-external-dependency HaloDeck Plugin SDK v1 handheld plugin for me:
- Plugin ID: <author.my-plugin> (matches folder name)
- Goal: <describe your feature>
- Strict requirements:
  1. Output plugin.json, index.html, style.css, app.js (and optional backend/worker.ps1 if local OS access is needed).
  2. Include <script src="https://app.halodeck.local/plugin-sdk.js"></script> with zero external CDNs.
  3. Full bilingual zh-CN / en-US UI reacting to HaloDeckPlugin.getLanguage() and HaloDeckPlugin.onLanguageChange() (zero Chinese leaks in English mode).
  4. Theme-reactive via HaloDeck CSS variables (--bg-base, --bg-card, --bg-well, --text-primary, --text-secondary, --accent, --border) for both Aurora Dark and Frost Light.
  5. Zero horizontal overflow at 440px QAM width (overflow-x: hidden, min-width: 0 on flex/grid children) and data-focusable="true" on custom interactive elements.
  6. If using backend/worker.ps1: line-delimited UTF-8 JSON-RPC 2.0 on stdin/stdout; push events strictly as {"jsonrpc":"2.0","method":"event","params":{"name":"...","data":{...}}}; no Invoke-Expression, FromBase64String, or prebuilt binaries.
```

---

## 7. 实时调试与打包 / Live Testing & Packaging

1. **起步模板**：直接复制仓库内的 `plugins/template/` 作为起点。
2. **HaloDeck 实机热调试**：
   - 打开 HaloDeck → **插件扩展（🔌）** → 开启顶部 **「🛠 开发者模式」**；
   - 点击 **「导入本地目录」** 选中你的插件文件夹（无需反复打包 `.zip`）；
   - 修改前端代码后点 **「热重载 UI」** 秒看效果；修改 `worker.ps1` 后点 **「重启后端」**；点击 **「日志」** 实时查看 `stderr` 输出。
3. **打包与合规检查**：
   - 在模板目录内运行 `.\pack.ps1` 一键生成 `<plugin-id>-<version>.zip`；
   - 或在仓库根目录运行 `powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir <路径>` 执行与官方商店一致的清单 + 零二进制 + 安全静态扫描。
