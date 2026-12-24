# HaloDeck AI 插件开发速查手册 / AI Plugin Authoring Guide (SDK v1)

> **设计目标 / Purpose**：本手册为 **Antigravity / Claude / Cursor / Codex / ChatGPT / DeepSeek** 等 AI 编程助手量身定制。直接将本文件全文（或核心章节）粘贴给 AI，即可在 3 分钟内零踩坑生成符合 **HaloDeck Plugin SDK v1（v0.6.5 ~ v0.8.5+）** 规范的掌机插件——完整支持主界面 `console` 与 `440px` 侧栏 `qam`、四套官方主题与液态玻璃、中英双语、2D 手柄与键盘方向键导航、独立零依赖后端，以及 **Halo AI 原生工具与 Skill 声明**。
>
> **English Summary**: Paste this single-file reference directly into any AI coding assistant to generate production-ready HaloDeck v0.6.5–v0.8.5+ plugins (sandboxed iframe UI + optional zero-dependency `.NET 8` C# or PowerShell stdio JSON-RPC 2.0 backend + Halo AI `agentTools`/`agentSkill` integration).

---

## 0. 直接启用跨 Agent 标准 Skill / Use the Standard Agent Skill

本仓库已内置符合开放 Agent Skills 规范的插件开发 Skill：[`/.agents/skills/halodeck-plugin-dev/SKILL.md`](../.agents/skills/halodeck-plugin-dev/SKILL.md)，可直接在主流 AI 编程工具中自动发现或一键安装：

- **Antigravity / Claude Code / Codex / Cursor / DeepSeek Harness (`dsh`)**：克隆或打开本仓库后，直接对 AI 说 **「帮我写一个 HaloDeck 掌机插件……」** 或 **「Create a HaloDeck plugin for ...」**，工具会自动加载 `.agents/skills/halodeck-plugin-dev/SKILL.md` 并执行语法检查、`pack-plugin.ps1 -AuditOnly`、后端冒烟与 `440×720` 双主题验收。
- **跨项目全局安装（`npx skills`）**：在任意终端执行 `npx skills add Lokilankaaa/HaloDeck --skill halodeck-plugin-dev` 即可安装复用。

---

## 1. 目录结构 / Directory Layout

```text
<plugin-id>/                    # 目录名必须与 plugin.json 的 id 完全一致
├── plugin.json                 # 必需 / Required: 插件清单 (schemaVersion: 1)
├── index.html                  # 必需 / Required: 前端入口 (entry 也可为 ui/index.html)
├── style.css                   # 推荐 / Recommended: 响应四主题/液态玻璃与 440px QAM
├── app.js                      # 推荐 / Recommended: 业务逻辑与中英双语
├── SKILL.md                    # 可选 / Optional: Halo AI 按需加载的详细操作指南
├── pack.ps1                    # 可选 / Optional: 一键打 .zip 包（支持 -AutoGenAgentTools）
├── backend-src/                # 推荐 / Recommended: C# .NET 8 后端源码（严禁提交 .dll/.exe）
│   ├── HaloDeck.Plugin.MyPlugin.csproj
│   └── Program.cs
└── backend/                    # 可选 / Optional: 轻量 PowerShell 后端 (worker.ps1) 或打包产物目录
    └── worker.ps1
```

- 安装路径：`%LOCALAPPDATA%\HaloDeck\plugins\<plugin-id>\`
- 私有数据目录：`%LOCALAPPDATA%\HaloDeck\plugin_data\<plugin-id>\`（卸载/更新默认保留）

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
  "minHaloDeckVersion": "0.6.5",
  "icon": "",
  "mount": ["console", "qam"],
  "activation": ["onView"],
  "entry": "index.html",
  "backend": {
    "type": "stdio-jsonrpc",
    "executable": "backend/HaloDeck.Plugin.MyPlugin.dll",
    "args": [],
    "idleTimeoutSeconds": 300
  },
  "permissions": ["storage", "shell:openFolder", "backend"],
  "agentSkill": {
    "title": "我的掌机插件 · My Plugin",
    "summary": "简短说明本插件能力，供 Halo AI 路由检索（<= 260 字）。",
    "instructions": "## 使用规范\n1. 先调用 get_status 确认当前状态。\n2. apply_action 为写操作，将通过确认卡执行。"
  },
  "agentTools": [
    {
      "name": "get_status",
      "description": "查询插件当前状态",
      "backendMethod": "getStatus",
      "parametersJsonSchema": "{\"type\":\"object\",\"properties\":{}}",
      "riskTier": "read",
      "intentTags": ["状态", "status"]
    },
    {
      "name": "apply_action",
      "description": "执行指定状态变更操作",
      "backendMethod": "applyAction",
      "parametersJsonSchema": "{\"type\":\"object\",\"properties\":{\"mode\":{\"type\":\"string\"}},\"required\":[\"mode\"]}",
      "riskTier": "write",
      "intentTags": ["执行", "切换模式", "apply"]
    }
  ]
}
```

### 严格校验规则 / Strict Validation Rules
- `schemaVersion`: 必须为 `1`。
- `id`: 正则 `^[a-z0-9][a-z0-9._-]{2,63}$`，3–64 位小写字母/数字/`. _ -`，禁止 `..`。
- `mount`: 仅允许 `"console"`（主界面）与 `"qam"`（440px 侧栏抽屉）。
- `activation`: 仅允许 `"onView"`（默认按需懒启动）与 `"onGameLaunch"`（游戏启动时唤醒后端，需同时声明 `events:game` + `backend`）。
- `entry` / `icon` / `backend.executable` / `agentSkill.skillFile`: 必须是插件目录内的安全相对路径（禁止 `..`、盘符或以 `/` 开头）。
- `backend`:
  - `type`: 必须为 `"stdio-jsonrpc"`。
  - `executable`: 如 `"backend/HaloDeck.Plugin.MyPlugin.dll"` 或 `"backend/worker.ps1"`；配置后**必须在 `permissions` 中包含 `"backend"`**。
  - `idleTimeoutSeconds`: 空闲回收秒数，宿主约束在 `30..3600`（默认 `300`）。
- `agentTools`（`v0.8.0+` 可选，旧版本宿主自动忽略）：
  - 单个插件最多 **12** 个；每项必须提供合法 `name`（`<= 48` 字符，正则 `^[a-z0-9_.-]+$`）与非空 `backendMethod`；
  - `riskTier` 仅支持 `"read"`（只读自动执行）或 `"write"`（变更操作，触发确认卡）；
  - `parametersJsonSchema` 为 JSON Schema 字符串（默认 `"{\"type\":\"object\",\"properties\":{}}"`）；
  - 宿主对外暴露的工具名为 `plugin__<id中._-转_>__<name>`。
- `agentSkill`（`v0.8.0+` 可选）：
  - `id`（默认 `plugin.<id>`，自动加 `plugin.` 前缀）、`title`、`summary`（上限 `260` 字符）、`instructions`（上限 `2400` 字符）、`skillFile`（可选安全相对路径，优先于 `instructions`；根目录存在 `SKILL.md` 时也会自动读取）。

### 合法权限白名单 / Allowed `permissions` (Exact 11 Values)

| 权限 / Permission | 能力说明 / Capability |
|---|---|
| `games:read` | 读取已扫描游戏库与当前运行游戏 (`getGames`, `getRunningGame`) |
| `telemetry:read` | 读取只读硬件遥测 FPS/功耗/温度/电量/刷新率 (`getTelemetry`) |
| `events:game` | 接收 `gameStarted` / `gameStopped` 生命周期事件 |
| `storage` | 读写本插件隔离 KV 持久化 (`storage.get/set/remove`) |
| `shell:openFolder` | 在资源管理器中打开本插件数据目录 (`shell.openDataFolder`) |
| `shell:openUrl` | 在默认浏览器打开安全 `https://` 链接 (`shell.openUrl`) |
| `ui:theme` | 覆写 HaloDeck 白名单主题 CSS 变量与 Win11 原生毛玻璃 (`theme.applyVariables/setBackdrop/reset`) |
| `backend` | 启动并调用插件独立 `stdio-jsonrpc` 后端进程 (`backend.call`) |
| `overlay:companion` | 读取伴侣实时状态与通知桌面伴侣刷新配置 (`companion.getState/notifyConfigUpdated`；触发桌面伴侣悬浮窗变更仅限官方或已认证签名插件，`v0.8.0+`) |
| `agent:invoke` | 从插件前端唤起 Halo AI 抽屉 (`agent.openDrawer`，`v0.8.0+`) |
| `input:sendKey` | 向当前前台游戏发送白名单功能键 (`Insert`/`Home`/`End`/`F1–F12`) |

> **Decky 安全审核规则 / Store Audit Rules (`scripts/pack-plugin.ps1`)**：
> 1. 源码仓禁止夹带预编译二进制（`.exe/.dll/.sys/.ocx/.scr/.com/.msi/.pyd/.so/.dylib`）；
> 2. 禁止高危混淆/下载执行语句（`Invoke-Expression`、`IEX(`、`-EncodedCommand`、`DownloadString(`、`FromBase64String(`、`schtasks`、开机启动注册表项）；
> 3. C# `.csproj` **禁止启用 `<UseWindowsForms>true</UseWindowsForms>`**（HaloDeck v0.8.5+ 主程序已移除 WinForms 运行时以轻量化）。

---

## 3. 前端 SDK 速查 / `window.HaloDeckPlugin` API Cheatsheet

在 `index.html` 的 `<head>` 中引入宿主注入的官方 SDK：

```html
<script src="https://app.halodeck.local/plugin-sdk.js"></script>
```

| API | 返回值 / 说明 |
|---|---|
| `await HaloDeckPlugin.ready()` / `.whenReady` | 初始化并返回上下文：`{ pluginId, pluginName, pluginVersion, permissions, theme, layout, language, haloDeckVersion, isElevated }` |
| `await HaloDeckPlugin.getContext()` | 实时重新拉取上述上下文对象 |
| `HaloDeckPlugin.getLanguage()` / `.language` | 获取当前界面语言，如 `"zh-CN"` 或 `"en-US"` |
| `HaloDeckPlugin.onLanguageChange(fn)` | 监听语言实时切换，`fn(lang)`；返回取消订阅函数 |
| `HaloDeckPlugin.onThemeChange(fn)` | 监听主题/变量实时推送，`fn({ theme, tone, glass, surface, language, cssVars })`；返回取消订阅函数 |
| `HaloDeckPlugin.onGamepad(fn)` | 拦截手柄或键盘方向键动作 (`"UP"\|"DOWN"\|"LEFT"\|"RIGHT"\|"A"\|"CONFIRM"`)；返回 `true` 消费，否则走内置 2D 空间导航 |
| `await HaloDeckPlugin.getGames()` / `.games.list()` | 获取游戏数组（需 `games:read`） |
| `await HaloDeckPlugin.getRunningGame()` / `.games.getRunning()` | 获取当前运行游戏或 `null`：`{ id, title, platform, engine, installDirectory, targetRenderDirectory, mainExecutablePath, isCurrentlyRunning, runningPid, antiCheat }` |
| `await HaloDeckPlugin.getTelemetry()` / `.telemetry.get()` | 获取只读遥测对象（需 `telemetry:read`） |
| `await HaloDeckPlugin.storage.get(key)` | 读取插件隔离 KV 值，不存在返回 `null`（需 `storage`） |
| `await HaloDeckPlugin.storage.set(key, value)` | 保存任意可 JSON 序列化值（需 `storage`） |
| `await HaloDeckPlugin.storage.remove(key)` | 删除指定键（需 `storage`） |
| `await HaloDeckPlugin.backend.call(method, params, timeoutMs?)` | 调用独立后端 JSON-RPC 方法，默认超时 `30000`ms（需 `backend`） |
| `HaloDeckPlugin.onEvent(fn)` / `.on(eventName, fn)` | 订阅所有或指定名称的宿主/后端事件；返回取消订阅函数 |
| `HaloDeckPlugin.ui.toast(message, kind?)` / `.toast(...)` | 弹出原生提示框，`kind`: `"info" \| "success" \| "warn" \| "error"` |
| `await HaloDeckPlugin.ui.hideQam()` | 收起 QAM 游戏内侧栏（`v0.8.0+`） |
| `await HaloDeckPlugin.ui.hideAndFocusGame(options?)` | 收起界面并将系统焦点交还给当前运行游戏，返回 `{ ok, focused, surface, reason, foregroundPid, foregroundProcessName }`（`v0.8.0+`） |
| `await HaloDeckPlugin.shell.openDataFolder()` / `.openDataFolder()` | 打开本插件数据目录（需 `shell:openFolder`） |
| `await HaloDeckPlugin.shell.openUrl(url)` / `.openUrl(url)` | 打开安全 `https://` 网页（需 `shell:openUrl`） |
| `await HaloDeckPlugin.theme.applyVariables(vars)` / `.setVariables(vars)` / `.reset()` | 覆写或还原白名单主题 CSS 变量（需 `ui:theme`） |
| `await HaloDeckPlugin.theme.setBackdrop(mode)` | 申请 Win11 原生毛玻璃背景：`"none" \| "acrylic-dark" \| "acrylic-light" \| "mica-dark" \| "mica-light"`（需 `ui:theme`，`v0.8.0+`） |
| `await HaloDeckPlugin.agent.openDrawer(mode?)` | 唤起 Halo AI 抽屉，支持 `"chat"`（默认）或 `"voice"`（需 `agent:invoke`，`v0.8.0+`） |
| `await HaloDeckPlugin.companion.getState()` | 获取伴侣实时状态快照（设备型号/温度/功耗/FPS/运行游戏等，需 `overlay:companion`，`v0.8.0+`） |
| `await HaloDeckPlugin.companion.notifyConfigUpdated()` | 通知桌面伴侣悬浮窗刷新配置（需 `overlay:companion` 且仅限官方/已认证签名插件，`v0.8.0+`） |
| `await HaloDeckPlugin.sendKey(vk)` | 发送白名单虚拟键码（需 `input:sendKey`） |

---

## 4. Halo AI 三层集成与 UI 代理 DOM 规范 / Halo AI 3-Tier Integration (`v0.8.0+`)

只有用户在插件页为单个插件开启 **「允许 AI」** 后，插件才会暴露给 Halo AI。宿主按以下 3 级优先级自动对接：

1. **Tier 1（推荐）：`plugin.json` 静态声明 `agentTools` + `agentSkill`**
   - 性能最佳、类型最准确，且支持 `load_skill` 按需加载说明，不影响日常对话速度与前缀缓存。
   - 如使用 `plugins/template/pack.ps1`，可加 `-AutoGenAgentTools` 自动扫描后端方法并生成初始工具草案。
2. **Tier 2（C 级）：后端实现可选 JSON-RPC `agent.listTools`**
   - 未声明 `agentTools` 时，宿主会探测 `agent.listTools`（2.5s 超时，返回 `{ "tools": [...] }` 或 `[...]`，最多 24 项，支持 `parametersJsonSchema` 或 `inputSchema` 对象）。
   - 未签名插件自省出的工具会被**强制升格为 `riskTier: "write"`**（确认卡保护）。
3. **Tier 3（B 级）：零代码 UI 控件代理（纯前端/旧插件自动生效）**
   - `plugin-sdk.js` 自动暴露最多 60 个可见交互控件（`type="password"` 硬拦截），让 AI 可直接操控你的页面。
   - **AI 友好 DOM 编写要点（强烈建议所有插件遵守）**：
     - 给主要按钮、输入框、开关提供稳定 `id` 与 `aria-label`（或 `<label for="...">`）。
     - 在列表卡片（`.card` / `.dl-row`）中把标题放在 `.t` / `.n` / `h3` / `h4` / `.title` 内，SDK 会将 `<= 8` 字的短按钮（如「下载」「启动」）自动补全为 `"下载 · <标题>"`。
     - 异步搜索/加载/下载时展示可见的 `.spinner` / `.skeleton` / `[aria-busy="true"]` / `<progress>`，或在 `#statusText` / `.statusbar` / `[role="status"]` / `[role="alert"]` 更新进度文本，以便宿主自动等待就绪。
     - 弹窗标题放在 `.modal h3` / `.modal-title` / `[role="dialog"] h2|h3`，空状态文案放在 `.empty`，激活页签标上 `class="active"` 或 `aria-selected="true"` / `aria-current="page"`。

---

## 5. 独立后端选型与协议 / Backend Options & JSON-RPC 2.0 Protocol

HaloDeck **v0.6.5+** 原生支持两类零外部依赖独立后端：

| 方案 / Option | 适用场景 / Best For | 打包体积与运行方式 / Runtime & Size |
|---|---|---|
| **C# 12 (`.NET 8`)** `backend-src/*.csproj` → `backend/*.dll` **(推荐 / Recommended)** | 完整功能/官方插件（HTTP 服务、XML/JSON 解析、Win32/WinRT P/Invoke、原生 `async/await`） | `<UseAppHost>false</UseAppHost>`，zip 约 **30–70 KB**；由宿主 `HaloDeck.exe --plugin-worker <dll>` 隔离运行，**用户端零安装 .NET 运行时** |
| **PowerShell 5.1** `backend/worker.ps1` | `<150` 行轻量胶水脚本（无需编译，开箱即改即测，如 `plugins/template/`） | 纯文本脚本，由 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File` 启动 |

- 环境变量自动注入：`HALODECK_PLUGIN_ID`、`HALODECK_PLUGIN_DIR`、`HALODECK_PLUGIN_DATA_DIR`、`HALODECK_PLUGIN_API=1`。
- 所有后端进程绑定在系统作业对象下，主程序退出时自动零残留回收。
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

> 完整开源范例见仓库内置的 [`examples/plugins/halodeck.lan-drop/backend-src/`](../examples/plugins/halodeck.lan-drop/backend-src/) 与 [`examples/plugins/halodeck.lossless-scaling/backend-src/`](../examples/plugins/halodeck.lossless-scaling/backend-src/)。
>
> **真机避坑要点（C# `.NET 8` 插件必读）**：
> - **严禁引用 `System.Windows.Forms`（`v0.8.5+` 强制）**：HaloDeck 主程序已移除 WinForms 运行时，切勿配置 `<UseWindowsForms>true</UseWindowsForms>` 或引用 `System.Windows.Forms.*`，请使用 `.NET 8` BCL、`System.Drawing.Common` 或纯 Win32 P/Invoke。
> - **不要手动改 `Console.InputEncoding` / `OutputEncoding`**：`HaloDeck.exe` 是无控制台 GUI 程序，宿主已预绑定无 BOM UTF-8 管道流，直接读写 `Console.In/Out/Error`（仍建议对每行 `TrimStart('\uFEFF')` 防御）。
> - **调用 WinRT 接口零膨胀**：切勿把 `TargetFramework` 改成 `net8.0-windows10.0.19041.0`（会把 22 MB `Microsoft.Windows.SDK.NET.dll` 打进插件包）；请通过 `combase.dll` 原生 WinRT COM 激活（参考 `WiFiDirectHotspot.cs`）。
> - **局域网监听记得临时放行防火墙**：Windows Wi-Fi 常默认为 `Public` 公用网络，监听 `HttpListener` 时按需添加临时入站放行规则（`profile=any`），并在停止与 `finally` 中务必清理。
> - **用独立便携版验测**：测试 `.dll` 插件请针对独立发布的 `HaloDeck.exe --plugin-worker <dll>`（去除 `DOTNET_ROOT`、`CreateNoWindow = true`）并实测中文 UTF-8 往返。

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

## 6. 四主题 CSS 变量、液态玻璃、440px QAM 与 2D 导航 / Theming, QAM & Navigation

### 宿主自动同步的语义属性与 CSS 变量 / Theme Attributes & Tokens

`plugin-sdk.js` 自动在 `<html>` 上同步：
`<html data-theme="aurora|frost|liquid-dark|liquid-light" data-tone="dark|light" data-glass="true|false" data-surface="console|qam">`

| CSS Variable | Dark (`aurora` / `liquid-dark`) | Light (`frost` / `liquid-light`) | 用途 / Usage |
|---|---|---|---|
| `--bg-base` / `--bg-app` | `#0e1014`（液态下为半透） | `#ebf1f9`（液态下为半透） | 页面主背景 |
| `--bg-elevated` | `rgba(20,23,29,0.88)` | `rgba(255,255,255,0.92)` | 悬浮层/顶栏 |
| `--bg-card` / `--bg-card-solid` | `rgba(24,28,35,0.86)` | `#ffffff` | 卡片背景（半透/实色） |
| `--bg-row` / `--bg-subtile` | `rgba(31,36,45,0.72)` | `rgba(232,239,249,0.92)` | 次级按钮/列表行 |
| `--bg-well` | `rgba(11,13,17,0.88)` | `rgba(224,233,245,0.88)` | 凹槽/输入区/指标块 |
| `--text-primary` | `#f2f5fa` | `#0f172a` | 主文字 |
| `--text-secondary` | `#a7b1c2` | `#475569` | 次要说明 |
| `--text-muted` | `#6c7688` | `#64748b` | 弱化提示/时间戳 |
| `--border` | `rgba(255,255,255,0.09)` | `rgba(15,23,42,0.11)` | 细分割线/卡片描边 |
| `--border-strong` | `rgba(255,255,255,0.16)` | `rgba(15,23,42,0.20)` | 按钮/激活态描边 |
| `--accent` / `--accent-hover` | `#1a8cff` / `#3399ff` | `#2563eb` / `#1d4ed8` | 主题强调色 |
| `--accent-soft` / `--accent-glow` | `rgba(26,140,255,0.16)` | `rgba(37,99,235,0.14)` | 浅强调底色/光晕 |
| `--radius-sm` / `--radius-md` / `--radius-lg` | `6px` / `10px` / `14px` | `6px` / `10px` / `14px` | 控件/卡片圆角 |
| `--success` / `--warn` / `--danger` | `#22c55e` / `#f59e0b` / `#ef4444` | `#22c55e` / `#f59e0b` / `#ef4444` | 状态语义色 |

> 如需针对浅色/深色或液态玻璃做定制微调，请使用 `:root[data-tone="light"]`、`:root[data-glass="true"]`，不要只硬编码匹配 `aurora` 与 `frost`。

### 440px QAM 侧栏铁律 / QAM Layout Rules
1. `html, body { max-width: 100%; overflow-x: hidden; }`，绝不出现横向滚动条。
2. 所有 Flex/Grid 子项必须设 `min-width: 0;`，长路径/URL 使用 `overflow-wrap: anywhere` 或 `text-overflow: ellipsis`。
3. 按钮组使用 `flex-wrap: wrap` 或 `grid-template-columns: repeat(auto-fit, minmax(0, 1fr))`；避免原生 `<select>`（QAM 无焦点窗体下推荐用纯 DOM 分段按钮 / 芯片选择器）。
4. 控制台宽屏下可设 `max-width: 760px; margin: 0 auto;`，QAM 下自动撑满 `440px`。

### 手柄与键盘 2D 空间导航 / Gamepad & Keyboard 2D Navigation
- `plugin-sdk.js` 内置自动 2D 空间导航：所有可见 `<button>`、`<input>`、`<textarea>`、`<select>` 及带 `data-focusable="true"` 的自定义元素，开箱支持 **手柄方向键 + A/B** 与 **键盘 `ArrowUp/Down/Left/Right`** 移动焦点，并支持左右键调节 `<input type="range">` 滑块。
- 焦点高亮样式由 SDK 自动注入 `.hd-gp-focus`。若需局部自定义快捷键，可注册 `HaloDeckPlugin.onGamepad((act) => { ... return true; })`。

---

## 7. 数字签名与信任分级 / ECDSA P-256 Trust Tiers (`v0.8.0+`)

HaloDeck 支持基于 **ECDSA P-256 (`halodeck.sig.json`)** 与商店级分离签名（`detachedSignatures`）的 4 级信任模型：
- **`official`**：官方第一方签名包；
- **`verified`**：官方审核认证的社区/第三方签名包；
- **`unverified`**：未签名本地或第三方插件（可正常安装使用；AI 授权与高危网游写操作有额外安全提醒，`agent.listTools` 自省强制 L2 确认卡，`companion.notifyConfigUpdated` 不可用）；
- **`tampered`**：签名损坏、文件缺失、内容被改或夹带未签名文件——**宿主硬拦截禁止加载**。

社区作者提交流程保持不变（开源 + 锁定 40 位 Commit SHA + 零黑盒二进制），无需自行持有私钥。

---

## 8. 3 分钟 AI 提示词模板 / 3-Minute AI Prompt Template

### 中文版（直接复制发给 AI）

```text
请帮我基于 HaloDeck Plugin SDK v1（v0.8.5+）开发一个零外部运行依赖的掌机插件：
- 插件 ID：<author.my-plugin>（与目录名一致）
- 核心功能：<在这里描述你想要的功能，例如：一键切换某工具配置 / 快捷查攻略 / 局域网工具>
- 严格遵守以下规范：
  1. 输出目录包含 plugin.json、index.html、style.css、app.js（复杂本地后端用 backend-src/*.csproj 纯 .NET 8 零 NuGet 零 WinForms；<150 行简单脚本可用 backend/worker.ps1）。
  2. index.html 引入 <script src="https://app.halodeck.local/plugin-sdk.js"></script>，不引用任何外部 CDN。
  3. 完整支持中英双语（通过 HaloDeckPlugin.getLanguage() 与 onLanguageChange() 动态切换，英文模式零中文残留）。
  4. 使用 HaloDeck CSS 变量（--bg-base / --bg-card / --bg-well / --text-primary / --text-secondary / --accent / --border 等）并兼容 data-tone="dark|light" 与 data-glass="true|false" 四套官方主题。
  5. 完美适配 440px QAM 侧栏宽度（overflow-x: hidden、所有 flex/grid 子项 min-width: 0、零横向溢出），自定义可交互元素加 data-focusable="true"，并遵循 AI 友好 DOM 规范（稳定 id、aria-label、.spinner/#statusText 异步态、激活页签 class="active"）。
  6. 若有独立后端：使用 UTF-8 逐行 stdin/stdout JSON-RPC 2.0，在 plugin.json 中声明精准的 agentTools（区分 read/write 风险分级）与 agentSkill；推送事件固定用 {"jsonrpc":"2.0","method":"event","params":{"name":"...","data":{...}}}；严禁引用 System.Windows.Forms、预编译二进制及 Invoke-Expression / FromBase64String 等高危模式。
```

### English Version (Copy & Paste to AI)

```text
Build a zero-external-dependency HaloDeck Plugin SDK v1 (v0.8.5+) handheld plugin for me:
- Plugin ID: <author.my-plugin> (matches folder name)
- Goal: <describe your feature>
- Strict requirements:
  1. Output plugin.json, index.html, style.css, app.js (use pure .NET 8 C# in backend-src/*.csproj with UseAppHost=false, zero NuGet, and NO System.Windows.Forms for rich backends; or backend/worker.ps1 for <150-line glue scripts).
  2. Include <script src="https://app.halodeck.local/plugin-sdk.js"></script> with zero external CDNs.
  3. Full bilingual zh-CN / en-US UI reacting to HaloDeckPlugin.getLanguage() and HaloDeckPlugin.onLanguageChange() (zero Chinese leaks in English mode).
  4. Theme-reactive via HaloDeck CSS variables (--bg-base, --bg-card, --bg-well, --text-primary, --text-secondary, --accent, --border) plus data-tone="dark|light" and data-glass="true|false" across all 4 official themes.
  5. Zero horizontal overflow at 440px QAM width (overflow-x: hidden, min-width: 0 on flex/grid children), data-focusable="true" on custom controls, and AI-friendly DOM semantics (stable IDs, aria-label, .spinner/#statusText loading state, active tab class="active").
  6. If using a backend: line-delimited UTF-8 JSON-RPC 2.0 on stdin/stdout; declare accurate agentTools (explicit read/write riskTier) and agentSkill in plugin.json; push events strictly as {"jsonrpc":"2.0","method":"event","params":{"name":"...","data":{...}}}; no System.Windows.Forms, prebuilt binaries, Invoke-Expression, or FromBase64String.
```

---

## 9. 实时调试与打包 / Live Testing & Packaging

1. **起步模板与参考示例**：直接复制 `plugins/template/`（内置 `agentSkill` + `agentTools`）作为起点；可参考 `examples/plugins/halodeck.pet-companion/`（`overlay:companion` + `agent:invoke`）、`examples/plugins/halodeck.backend-demo/`（`agentTools` 读写声明）及 `examples/plugins/halodeck.lan-drop/`（C# `.NET 8` 后端）。
2. **HaloDeck 实机热调试**：
   - 打开 HaloDeck → **插件扩展** → 开启顶部 **「开发者模式」**；
   - C# 后端先运行 `.\scripts\pack-plugin.ps1 -PluginDir <目录> -BuildInPlace` 原地编译到 `backend/`；
   - 点击 **「导入本地目录」** 选中插件文件夹（无需反复打包 `.zip`）；
   - 修改前端后点 **「热重载 UI」**；修改后端后点 **「重启后端」**；点 **「日志」** 实时查看 `stderr`。
3. **打包与合规检查**：
   - 模板目录内运行 `.\pack.ps1`（可附加 `-AutoGenAgentTools` 自动补充后端工具声明）一键生成 `<plugin-id>-<version>.zip`；
   - 或在仓库根目录运行 `powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir <路径>` 执行与官方商店 CI 一致的清单 + 11 项权限 + `agentTools` + 零二进制 + 无 WinForms + 安全静态扫描。
