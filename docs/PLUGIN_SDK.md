# HaloDeck 社区插件开发指南（Decky 风格 · Plugin SDK v1）

HaloDeck 从 **v0.6.0** 起提供类似 **Steam Deck Decky Loader** 的社区插件框架，并在 **v0.6.5 ~ v0.8.5+** 持续演进了 **零依赖 `.NET 8` C# 插件运行器**、**Halo AI 三层自动接入（`agentTools` + `agentSkill` / 后端自省 / UI 代理）**、**液态玻璃四主题与 Win11 原生毛玻璃** 以及 **ECDSA P-256 非对称数字签名信任体系**。

插件运行在 **WebView2 沙箱 `iframe` + 进程级隔离的 `stdio JSON-RPC 2.0` 独立后端** 中：
- 无需修改 HaloDeck 主程序源码，前端使用纯 HTML/CSS/JS，后端支持 **零依赖 `.NET 8` C# `.dll`**（推荐）或 `.ps1` / `.cmd` / `.exe`；
- 插件崩溃仅影响自身子进程，绝不干扰主控台的功耗 / 风扇 / OSD / 手柄导航；
- 可同时挂载到 **主界面插件中心** 与 **440px 游戏内 QAM 快捷侧栏**，并可在用户显式授权后被 **Halo AI** 调用。

> 如果你希望用 AI 编程助手（Antigravity / Claude Code / Codex / Cursor 等）在 3 分钟内生成合规插件，推荐直接阅读单文件速查手册 [`docs/AI_PLUGIN_GUIDE.md`](AI_PLUGIN_GUIDE.md) 或使用仓库内置的跨 Agent Skill [`.agents/skills/halodeck-plugin-dev/SKILL.md`](../.agents/skills/halodeck-plugin-dev/SKILL.md)。

---

## 1. 目录结构与安装方式

每个插件是一个以 `id` 命名的文件夹（或打包为 `.zip` 后通过 HaloDeck **插件扩展 →「导入 .zip 插件」** 一键安装）：

```text
%LOCALAPPDATA%\HaloDeck\plugins\<plugin-id>\
├── plugin.json         # 必需：插件清单（schemaVersion: 1）
├── icon.svg            # 可选：图标（SVG / PNG）
├── SKILL.md            # 可选：Halo AI 按需加载的插件使用说明书（或通过 agentSkill.skillFile 指定）
├── ui\
│   └── index.html      # 必需：前端入口（也可置于根目录 index.html，需与 entry 一致）
├── backend-src\        # 推荐：C# .NET 8 源码目录（源码仓仅提交源码，禁止提交预编译二进制）
│   ├── MyPlugin.csproj
│   └── Program.cs
└── backend\            # 可选：独立后端产物（由打包脚本/CI 洁净编译生成 .dll，或放置 worker.ps1）
    └── worker.ps1
```

插件私有数据目录自动分配在 `%LOCALAPPDATA%\HaloDeck\plugin_data\<plugin-id>\`（卸载或更新插件时默认保留用户数据）。

---

## 2. `plugin.json` 清单规范

```json
{
  "schemaVersion": 1,
  "id": "author.my-plugin",
  "name": "我的掌机插件",
  "version": "1.0.0",
  "author": "yourname",
  "category": "utility",
  "description": "一句话介绍插件用途",
  "homepage": "https://github.com/yourname/halodeck-my-plugin",
  "minHaloDeckVersion": "0.6.5",
  "icon": "icon.svg",
  "mount": ["console", "qam"],
  "activation": ["onView"],
  "entry": "ui/index.html",
  "backend": {
    "type": "stdio-jsonrpc",
    "executable": "backend/MyPlugin.dll",
    "args": [],
    "idleTimeoutSeconds": 300
  },
  "permissions": [
    "games:read",
    "events:game",
    "storage",
    "backend"
  ],
  "agentSkill": {
    "title": "我的掌机插件",
    "summary": "简述本插件能帮玩家完成什么任务（供 Halo AI 路由检索，建议 <= 260 字）。",
    "instructions": "## 使用规范\n1. 先调用 get_status 查询当前状态。\n2. apply_preset 为写操作，会触发确认卡。"
  },
  "agentTools": [
    {
      "name": "get_status",
      "description": "查询插件当前运行状态与配置",
      "backendMethod": "getStatus",
      "parametersJsonSchema": "{\"type\":\"object\",\"properties\":{}}",
      "riskTier": "read",
      "intentTags": ["状态", "查询", "status"]
    },
    {
      "name": "apply_preset",
      "description": "应用指定插件预设",
      "backendMethod": "applyPreset",
      "parametersJsonSchema": "{\"type\":\"object\",\"properties\":{\"preset\":{\"type\":\"string\",\"description\":\"预设名称\"}},\"required\":[\"preset\"]}",
      "riskTier": "write",
      "intentTags": ["切换预设", "应用设置", "preset"]
    }
  ]
}
```

### 字段说明
- `schemaVersion`：必填，当前固定为 `1`。
- `id`：必填，3–64 位小写字母/数字/`. _ -`（正则 `^[a-z0-9][a-z0-9._-]{2,63}$`，禁止 `..`）。**目录名必须与 `id` 一致**。
- `mount`：支持 `"console"`（主界面大画布）、`"qam"`（440px 游戏内快捷侧栏抽屉），可同时声明。
- `activation`：
  - `"onView"`（默认）：用户打开插件界面或触发后端调用时懒启动；
  - `"onGameLaunch"`：检测到游戏启动时自动唤醒后端并推送 `gameStarted` 通知（需同时声明 `events:game` 与 `backend`）。
- `backend`：可选；纯前端插件可直接省略。若配置了 `backend.executable`，必须在 `permissions` 中声明 `"backend"`；`idleTimeoutSeconds` 由宿主约束在 `30..3600` 秒（默认 `300`）。
- `agentTools` / `agentSkill`（`v0.8.0+` 新增，可选）：声明供 **Halo AI** 调用的后端工具与按需加载的 Skill 说明书；旧版本 HaloDeck 会自动忽略这两个字段，保持向下兼容。详见第 6 节。

---

## 3. 分级权限白名单（`permissions`，共 11 项）

| 权限 | 说明 | 风险等级 | 最低版本 |
|---|---|---|---|
| `games:read` | 读取已扫描全平台游戏库（含 `installDirectory`、`targetRenderDirectory`、`mainExecutablePath`、`engine`、`antiCheat.hasAntiCheat`、`antiCheat.riskLevel`、`isCurrentlyRunning`、`runningPid`） | Tier 1 | v0.6.0 |
| `telemetry:read` | 读取只读硬件遥测（FPS、APU 功耗、GPU/CPU 温度与负载、显存/内存、风扇、电量、分辨率与刷新率） | Tier 1 | v0.6.0 |
| `events:game` | 接收 `gameStarted` / `gameStopped` 游戏生命周期事件 | Tier 1 | v0.6.0 |
| `storage` | 读写本插件隔离 KV 存储（`plugin_data/<id>/kv.json`） | Tier 1 | v0.6.0 |
| `shell:openFolder` | 在资源管理器中打开本插件专属数据目录 | Tier 1 | v0.6.0 |
| `shell:openUrl` | 在系统默认浏览器中打开安全的 `https://` 外部网页（如攻略或项目主页） | Tier 1 | v0.6.0 |
| `ui:theme` | 安全覆写 HaloDeck 白名单主题 CSS 变量与 Win11 原生毛玻璃背景（停用/卸载自动还原） | Tier 1 | v0.6.0 |
| `backend` | 启动并调用插件自带的独立 `stdio JSON-RPC` 后端子进程 | Tier 2 | v0.6.0 |
| `overlay:companion` | 读取伴侣实时状态快照（`companion.getState()`）并通知桌面伴侣悬浮窗刷新配置（`companion.notifyConfigUpdated()`，**触发桌面伴侣悬浮窗变更仅限官方或已认证签名插件**） | Tier 2 | v0.8.0 |
| `agent:invoke` | 从插件前端唤起 Halo AI 对话抽屉（`agent.openDrawer(mode?)`） | Tier 2 | v0.8.0 |
| `input:sendKey` | 向当前前台游戏发送白名单功能键（`Insert` `0x2D`、`Home` `0x24`、`End` `0x23`、`F1–F12` `0x70–0x7B`） | Tier 3 | v0.6.0 |

> 为保障硬件与系统安全，插件 API **不开放** 原始内核驱动 / 硬件寄存器写权限、系统设置静默篡改或隐蔽提权。

---

## 4. 前端 SDK（`window.HaloDeckPlugin`）与四主题自适应

在你的前端入口 HTML `<head>` 中引入宿主注入的官方 SDK：

```html
<script src="https://app.halodeck.local/plugin-sdk.js"></script>
```

### 4.1 四套官方主题与液态玻璃属性（`v0.8.0+`）
SDK 会自动同步宿主当前主题，并在插件页面 `<html>` 根节点上维护以下属性：
- `data-theme`：`"aurora"`（极光深色）| `"frost"`（凝霜浅色）| `"liquid-dark"`（液态深色毛玻璃）| `"liquid-light"`（液态浅色毛玻璃）
- `data-tone`：`"dark"` | `"light"`（**推荐优先按 `data-tone` 区分深浅配色**，同时兼容实色与液态玻璃）
- `data-glass`：`"true"` | `"false"`（当前是否启用液态玻璃材质）
- `data-surface`：`"console"` | `"qam"`（当前挂载位置：主界面或 440px 游戏内侧栏）

同时自动同步核心 CSS 变量到 `:root`（`--bg-base`、`--bg-app`、`--bg-elevated`、`--bg-card`、`--bg-card-solid`、`--bg-row`、`--bg-subtile`、`--bg-well`、`--text-primary`、`--text-secondary`、`--text-muted`、`--border`、`--border-strong`、`--accent`、`--accent-hover`、`--accent-soft`、`--accent-glow`、`--accent-grad`、`--radius-sm`、`--radius-md`、`--radius-lg`、`--radius-card`、`--radius-inner`、`--success`、`--warn`、`--danger`）。

### 4.2 `ui:theme` 白名单与 Win11 原生毛玻璃（`v0.8.0+`）
声明 `ui:theme` 权限的皮肤插件可通过 `HaloDeckPlugin.theme.applyVariables(vars)` 安全覆写白名单 CSS 变量（仅允许安全色值/尺寸/标识符，禁止 `url()` 等表达式），并可通过以下令牌控制整机材质：
- `--hd-window-backdrop`（或便捷方法 `HaloDeckPlugin.theme.setBackdrop(mode)`）：支持 `"none"`、`"acrylic-dark"`、`"acrylic-light"`、`"mica-dark"`、`"mica-light"`；
- `--hd-skin-pack`：可选结构化皮肤包标识。

### 4.3 常用 API
```js
const ctx = await HaloDeckPlugin.ready();
// ctx: { pluginId, pluginName, pluginVersion, permissions, theme, layout, language, haloDeckVersion, isElevated }

// 中英双语与主题热切换监听
const lang = HaloDeckPlugin.getLanguage(); // "zh-CN" | "en-US"
HaloDeckPlugin.onLanguageChange((nextLang) => { /* 重新渲染文案 */ });
HaloDeckPlugin.onThemeChange((payload) => { /* payload: { theme, tone, glass, surface, language, cssVars } */ });

// 读取游戏库与当前运行游戏（需 games:read）
const games = await HaloDeckPlugin.getGames();
const running = await HaloDeckPlugin.getRunningGame();
// 反作弊信息位于 game.antiCheat: { hasAntiCheat, riskLevel, detectedSystems }

// 读取实时遥测（需 telemetry:read）
const tel = await HaloDeckPlugin.getTelemetry();

// 私有 KV 持久化（需 storage）
await HaloDeckPlugin.storage.set("notes", { "steam:1245620": "先打恶兆" });
const notes = await HaloDeckPlugin.storage.get("notes");
await HaloDeckPlugin.storage.remove("notes");

// 调用插件独立后端（需 backend）
const res = await HaloDeckPlugin.backend.call("ping", { message: "hello" });

// 弹出原生 Toast、收起侧栏并将焦点交还给游戏（适合触发补帧/录屏热键前调用）
HaloDeckPlugin.ui.toast("操作完成", "success");
await HaloDeckPlugin.ui.hideQam();
const handoff = await HaloDeckPlugin.ui.hideAndFocusGame();
// handoff: { ok, focused, surface, reason, foregroundPid, foregroundProcessName }

// 在默认浏览器打开安全 https:// 链接或打开插件数据目录
await HaloDeckPlugin.shell.openUrl("https://www.pcgamingwiki.com/");
await HaloDeckPlugin.shell.openDataFolder();

// 应用/重置皮肤变量与 Win11 原生毛玻璃（需 ui:theme）
await HaloDeckPlugin.theme.applyVariables({ "--accent": "#ec4899", "--bg-base": "#090714" });
await HaloDeckPlugin.theme.setBackdrop("acrylic-dark");
await HaloDeckPlugin.theme.reset();

// 唤起 Halo AI 抽屉（需 agent:invoke，mode 支持 "chat" | "voice"）
await HaloDeckPlugin.agent.openDrawer("chat");
await HaloDeckPlugin.agent.openDrawer("voice");

// 读取伴侣实时状态 / 通知伴侣刷新配置（需 overlay:companion；后者需官方或已认证签名插件）
const petState = await HaloDeckPlugin.companion.getState();
await HaloDeckPlugin.companion.notifyConfigUpdated();

// 发送白名单功能键（需 input:sendKey）
await HaloDeckPlugin.sendKey(0x2D); // Insert

// 监听事件（含 gameStarted / gameStopped 以及后端推送的自定义事件）
HaloDeckPlugin.onEvent((eventName, data) => console.log(eventName, data));
HaloDeckPlugin.on("progress", (data) => console.log(data));

// 监听掌机手柄或键盘方向键导航（返回 true 表示自定义消费，否则走内置 2D 空间导航）
HaloDeckPlugin.onGamepad((action) => {
  // action: "UP" | "DOWN" | "LEFT" | "RIGHT" | "A"
});
```

### 4.4 内置 2D 空间手柄与键盘方向键导航
`plugin-sdk.js` 内置二维空间焦点引擎：所有可见 `<button>`、`<input>`、`<textarea>`、`<select>` 及带 `data-focusable="true"` 的自定义元素，默认同时支持 **掌机手柄 D-Pad + A/B** 以及 **键盘 `ArrowUp/Down/Left/Right`** 导航（并自动避让文本框输入与 `<input type="range">` 滑块左右调节）。

---

## 5. 独立后端选型、运行约束与 `stdio JSON-RPC 2.0` 协议

HaloDeck 支持两类零外部依赖独立后端：
1. **C# 12 (`.NET 8`)**（`backend-src/*.csproj` → `backend/*.dll`，**推荐**）：设置 `<UseAppHost>false</UseAppHost>`，打包体积极小（~35–70 KB），运行时由宿主通过 `HaloDeck.exe --plugin-worker <dll>` 在独立子进程中隔离加载，玩家无需单独安装 .NET 运行时。
2. **PowerShell 5.1**（`backend/worker.ps1`）：适合 `<150` 行的轻量胶水脚本，免编译即改即测。

> **重要兼容性约束（`v0.8.5+` C# `.NET 8` 插件必读）**
> - **严禁引用 `System.Windows.Forms`**：为大幅缩减主程序体积与内存占用，HaloDeck 主程序自 v0.8.5 起不再随包分发 `System.Windows.Forms` 运行时组件。C# 插件 `.csproj` **禁止启用 `<UseWindowsForms>true</UseWindowsForms>`**，也不要引用 `System.Windows.Forms.*` 命名空间；请仅使用 `.NET 8` 标准 BCL、按需使用 `System.Drawing.Common` 或纯 Win32 P/Invoke。
> - **不要手动修改 `Console.InputEncoding` / `OutputEncoding`**：宿主已为 `--plugin-worker` 预绑定无 BOM UTF-8 管道流，直接读写 `Console.In` / `Console.Out` 即可（建议对入参行执行 `TrimStart('\uFEFF')` 防御）。
> - **避免把 `TargetFramework` 设为 `net8.0-windows10.0.*`**：这会把 ~22 MB 的 WinRT 投影库打入插件包；如需调用 WinRT API，推荐使用轻量 COM 激活。

### 注入环境变量
- `HALODECK_PLUGIN_ID`：插件 ID
- `HALODECK_PLUGIN_DIR`：插件安装目录
- `HALODECK_PLUGIN_DATA_DIR`：插件专属数据目录（持久化文件请统一写在此目录）
- `HALODECK_PLUGIN_API`：`1`

### 通信契约（UTF-8 逐行单行 JSON）
调试日志请一律输出到 `stderr`（可在 HaloDeck 插件「日志」弹窗直接查看），切勿向 `stdout` 打印非 JSON 文本：

- **请求（HaloDeck → `stdin`）**：
  ```json
  {"jsonrpc":"2.0","id":"p_1","method":"search","params":{"query":"Elden Ring"},"context":{"pluginId":"author.demo","pluginDataDir":"C:\\...\\plugin_data\\author.demo","runningGame":null}}
  ```
- **成功响应（`stdout` → HaloDeck）**：
  ```json
  {"jsonrpc":"2.0","id":"p_1","result":{"ok":true,"items":[]}}
  ```
- **错误响应（`stdout` → HaloDeck）**：
  ```json
  {"jsonrpc":"2.0","id":"p_1","error":{"code":-32000,"message":"具体错误原因"}}
  ```
- **主动推送事件（`stdout` → HaloDeck → 插件前端 `onEvent` / `on`）**：
  `method` 必须固定为 `"event"`，`params` 必须含 `name` 与 `data`：
  ```json
  {"jsonrpc":"2.0","method":"event","params":{"name":"progress","data":{"percent":60}}}
  ```

---

## 6. Halo AI 插件集成规范（三层自动发现，`v0.8.0+`）

HaloDeck 内置的 **Halo AI** 支持按三层优先级自动发现并操控已安装的插件。

> **安全授权前提**：所有插件默认对 AI **不可见**；只有在用户在插件中心为某个插件显式开启 **「允许 AI」** 开关后，宿主才会将该插件暴露给 Halo AI。写操作（`riskTier: "write"`）默认受安全护栏保护并生成确认卡（高危操作或未认证插件在运行内核反作弊网游时将附加额外安全告警）。

### 6.1 第一层（推荐）：清单声明 `agentTools` + `agentSkill`

在 `plugin.json` 中声明 `agentTools`（需同时配置 `backend`）与可选的 `agentSkill`：

#### `agentTools` 字段规则
- 单个插件最多声明 **12** 个工具。
- `name`（必填）：工具短名，长度 `<= 48`，正则 `^[a-z0-9_.-]+$`。宿主对外注册为 `plugin__<plugin_id_slug>__<name>`（ID 中的 `.` 和 `-` 自动转为 `_`）。
- `description`（推荐）：简明中文/双语描述，说明何时调用及返回内容。
- `backendMethod`（必填）：对应独立后端 `stdio JSON-RPC 2.0` 的 `method` 名称。
- `parametersJsonSchema`（可选）：标准 JSON Schema **字符串**，默认 `"{\"type\":\"object\",\"properties\":{}}"`。
- `riskTier`（可选）：`"read"`（只读查询，自动放行）或 `"write"`（状态修改/文件写入/热键触发等，默认触发确认卡；未填时按 `"read"` 处理，**请务必为所有变更类操作如实标注 `"write"`**）。
- `intentTags`（可选）：中英文触发关键词数组（如 `["录屏", "截图", "recorder"]`），帮助 AI 更精准检索与命中本插件。

#### `agentSkill` 字段规则（按需加载，避免污染常驻上下文）
- `id`（可选）：Skill 标识，默认 `plugin.<plugin-id>`（自定义值会自动加 `plugin.` 前缀）。
- `title`（可选）：Skill 标题，默认插件 `name`。
- `summary`（推荐）：简短功能摘要（宿主裁剪上限 `260` 字符），出现在 AI 的技能索引目录中。
- `instructions`（可选）：内联 Markdown 使用规范、调用顺序与避坑边界（宿主裁剪上限 `2400` 字符）。
- `skillFile`（可选）：插件目录内的安全相对路径（如 `"SKILL.md"` 或 `"AGENT_SKILL.md"`），优先级高于 `instructions`；即使不填 `skillFile`，若插件根目录存在 `SKILL.md` 也会自动读取。

> **快捷辅助**：模板内置脚本 `plugins/template/pack.ps1` 支持 `-AutoGenAgentTools` 参数，可自动扫描 `.ps1`/`.js` 中的后端方法名，在打包产物中生成初版 `agentTools`（默认 `riskTier: "write"`），方便快速起稿后再手调 Schema 与读写分级。

### 6.2 第二层（C 级）：后端自省 `agent.listTools`

若后端插件未在 `plugin.json` 中静态声明 `agentTools`，宿主在同步已授权插件时会向后端发送一次可选 JSON-RPC 请求 `agent.listTools`（超时 `2.5` 秒）：
- 返回格式可为 `{ "tools": [ ... ] }` 或顶层数组 `[ ... ]`（最多采纳 `24` 个）；
- 每个元素支持 `name`、`backendMethod`（省略时默认取 `name`）、`description`、`parametersJsonSchema`（字符串或对象）或 `inputSchema`（对象）、`riskTier`、`intentTags`；
- **安全降权规则**：对于未通过官方/认证数字签名的插件，通过 `agent.listTools` 动态自省出的所有工具都会被**强制按 `write`（确认卡）处理**。

### 6.3 第三层（B 级）：零代码 UI 控件代理与 AI 友好 DOM 规范

对于纯前端插件或未声明 `agentTools` / `agent.listTools` 的插件，只要用户开启了「允许 AI」，`plugin-sdk.js` 内置的 B 级 UI 代理即可自动列出页面可见控件（最多 60 个）并执行点击/输入/开关操作（`type="password"` 密码框被硬拦截禁止访问）。

为了让 AI 操控你的插件页面 **零误点、少轮询、一步直达**，请遵守以下 5 条 DOM 规范：
1. **稳定 ID 与清晰标签**：给核心按钮、输入框、开关加上语义化 `id` 与 `aria-label`（或 `<label for="...">`）。
2. **卡片内短按钮自动语义化**：在 `.card` 或 `.dl-row` 容器内，将条目标题放在 `.t` / `.n` / `h3` / `h4` / `.title` 中；长度 `<= 8` 字的短按钮（如「下载」「启动」「删除」）会被 SDK 自动识别为 `"下载 · <条目标题>"`，避免多个同名按钮歧义。
3. **显式加载态与状态栏**：异步搜索/下载期间展示可见的 `.spinner` / `.skeleton` / `[aria-busy="true"]` / `<progress>`，并将进度文案写在 `#statusText` / `.statusbar` / `[role="status"]` / `[role="alert"]` 中，宿主可自动识别 `loading` 状态并等待操作完成。
4. **弹窗与空态标记**：模态框标题使用 `.modal h3` / `.modal-title` / `[role="dialog"] h2|h3`，空列表提示使用 `.empty`。
5. **激活页签标识**：当前选中的页签或导航按钮加上 `class="active"` 或 `aria-selected="true"` / `aria-current="page"`，便于 AI 判断当前所在子页及一键直达目标子页。

---

## 7. 数字签名、信任分级与安全撤回（`v0.8.0+`）

HaloDeck 使用 **ECDSA P-256（`ECDSA-P256-SHA256`）** 非对称数字签名保护插件供应链完整性，所有已安装插件划分为 4 个信任状态：

| 信任状态 | 含义 | 客户端行为 |
|---|---|---|
| `official` | HaloDeck 官方第一方签名插件（内置 `halodeck.sig.json` 对包内全部文件逐一做 SHA-256 签名） | 显示官方认证标识，正常加载与运行 |
| `verified` | 经官方审核认证的社区/第三方插件（支持包内 `halodeck.sig.json` 或商店索引级 `detachedSignatures` 分离签名，无需重打包原 zip） | 显示已认证标识，支持正常加载与安全授权 |
| `unverified` | 未签名的本地开发或第三方来源插件 | 允许正常安装与使用；启用、AI 授权及高危反作弊网游运行期写操作会显示额外风险提示；`agent.listTools` 自省工具强制确认卡；不可触发桌面伴侣悬浮窗变更 |
| `tampered` | 含 `halodeck.sig.json` 但公钥验签失败、已签名文件缺失、文件哈希变更或存在未签名的额外注入文件 | **宿主直接硬拦截禁止加载** |

- **远程安全熔断（`revokedIds`）**：官方商店清单支持对确认存在恶意代码或严重隐患的插件 ID 下发远程撤回标记，客户端同步后会自动停用并提示风险。
- **社区作者说明**：社区开发者无需管理私钥；按第 9 节提交开源 PR 过审发布后，由官方审核与发布流程负责完整性校验与认证背书。

---

## 8. 起步模板、公开参考示例与本地调试

公开仓库保留了开箱即用的起步模板与代表性参考示例：
- **`plugins/template/`** — 最小化起步模板（含四主题、中英双语、440px QAM、`agentSkill` + `agentTools` 声明与 PowerShell JSON-RPC 后端）。
- **`examples/plugins/halodeck.pet-companion`** — Halo Pet 桌面悬浮入口（演示 `overlay:companion` + `agent:invoke` 权限、配置同步与 Halo AI 对话/语音抽屉唤起）。
- **`examples/plugins/halodeck.lan-drop`** — 扫码双向闪传（C# `.NET 8` 独立后端：异步 HTTP 服务、零依赖原生 WinRT Wi-Fi Direct 热点、临时防火墙放行与离线二维码）。
- **`examples/plugins/halodeck.lossless-scaling`** — 小黄鸭侧栏快控（C# `.NET 8` 独立后端：XML 配置读写、单游戏专属档位与未安装态引导）。
- **`examples/plugins/halodeck.backend-demo`** — 硬件曲线与诊断报告（PowerShell JSON-RPC 后端、事件推送与 `agentTools` 读写工具声明示例）。
- **`examples/plugins/halodeck.game-notes`** — 游玩计时与游戏备忘（纯前端零后端示例）。
- **`examples/plugins/halodeck.skin-studio`** — 基础换肤入门示例（`ui:theme` 权限白名单 CSS 变量覆写）。

### 合规自检与打包（与官方 CI 规则一致）
```powershell
# 1. 仅执行清单校验、11 项权限白名单、agentTools 校验、零黑盒二进制与安全静态扫描
powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\plugins\template -AuditOnly

# 2. C# 插件本地热调试：原地编译到 backend/ 后在开发者模式「导入本地目录」
powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\my-plugin -BuildInPlace

# 3. 洁净室编译并生成可分发 .zip + SHA-256
powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\my-plugin
```

调试技巧：在 HaloDeck **「插件扩展」** 顶部开启 **「开发者模式」**，即可直接 **「导入本地目录」**（无需反复打 `.zip`）、一键 **「重启后端」**、**「热重载 UI」** 与查看 **`stderr` 实时日志**。

---

## 9. 发布与分发（官方商店 Decky 审核 / 社区独立源）

1. **提交上架官方纯净商店（推荐，Decky 审核模式）**：
   - 开源仓库 + 锁定 40 位不可变 `commit` SHA + 禁止源码夹带预编译二进制 + GitHub Actions 干净环境重编译与 `SHA-256` 核验；
   - 完整提交流程与 JSON 登记模板见 [`plugins/submissions/README.md`](../plugins/submissions/README.md)。
2. **GitHub 仓库直装（最快）**：
   - 将你的插件打包为 `.zip`（根目录或单层子目录含 `plugin.json`）上传至自己仓库的 GitHub Release；
   - 用户只需在 HaloDeck「插件中心 → **链接 / GitHub 直装**」输入你的 `owner/repo` 或 `.zip` 链接即可一键安装。
3. **搭建第三方社区商店源（`store.json`）**：
   - 在 GitHub / Gitee 托管静态 `store.json`（格式参考 [`plugins/store.json`](../plugins/store.json)），用户可在「插件中心 → **插件商店**」粘入 `https://...` 订阅源地址，或按 [`plugins/COMMUNITY_STORES.md`](../plugins/COMMUNITY_STORES.md) 登记社区第三方导航目录。
