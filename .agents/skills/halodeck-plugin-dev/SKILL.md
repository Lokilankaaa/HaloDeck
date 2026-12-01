---
name: halodeck-plugin-dev
description: Build, audit, and package Decky-style HaloDeck v0.6+ handheld plugins (sandboxed WebView2 iframe UI + optional .NET 8 C# or lightweight PowerShell stdio JSON-RPC 2.0 backend). Use when asked to 写 HaloDeck 插件, 开发 HaloDeck 插件, 做一个掌机侧栏插件, create HaloDeck plugin, build Decky-style plugin for HaloDeck, scaffold a HaloDeck QAM plugin, or convert a Windows handheld utility into a HaloDeck plugin.
---

# HaloDeck Plugin Development Skill (`Plugin SDK v1`)

Create production-ready, zero-dependency plugins for **HaloDeck** (Windows handheld console + `440px` in-game QAM sidebar) that pass strict manifest validation, Decky zero-binary security audits, bilingual/dual-theme visual checks, and gamepad spatial navigation out of the box.

## 1. Golden Rules (Non-Negotiable)

1. **Choose the Right Zero-Dependency Backend**:
   - **Rich / Official Plugins (`v0.6.5+`, Recommended)**: **C# 12 (`.NET 8`)** in `backend-src/*.csproj` (`UseAppHost=false`, zero third-party NuGet deps) compiled to `backend/<Assembly>.dll` and executed automatically by HaloDeck's built-in host `HaloDeck.exe --plugin-worker <dll>` (zero user runtime install, ~30 KB zip, true `async/await`, `XDocument`, Win32/WinRT P/Invoke).
   - **Lightweight Glue Scripts (<150 lines)**: Native Windows PowerShell 5.1 (`backend/worker.ps1`, zero compile step, e.g. `plugins/template/`).
   - Frontend must always be pure HTML/CSS/JS (no Node runtime required, zero external CDN URLs).
2. **Zero Pre-Compiled Binaries in Git**: Never commit `.exe`, `.dll`, `.sys`, `.ocx`, `.msi`, `.pyd`, `.so`, or `.dylib` inside plugin source directories (enforced by `scripts/pack-plugin.ps1` and store CI). Commit `backend-src/` source only; `pack-plugin.ps1` and CI compile `backend/*.dll` cleanly at package time.
3. **Zero Obfuscated / High-Risk Patterns**: Never use `Invoke-Expression`, `IEX(`, `-EncodedCommand`, `DownloadString(`, `FromBase64String(`, `schtasks`, or Windows `CurrentVersion\Run` persistence.
4. **Strict Permission Allowlist (`PluginManifest.cs`)**: Declare only the minimal subset of the 9 valid permissions:
   - `games:read`, `telemetry:read`, `events:game`, `storage`, `shell:openFolder`, `shell:openUrl`, `ui:theme`, `backend`, `input:sendKey`.
   - Any plugin with `backend.executable` **must** include `"backend"` in `permissions`.
5. **Dual Surface (`console` + `440px` QAM)**: Every plugin must render cleanly at `440px` width with zero horizontal overflow (`overflow-x: hidden`, `min-width: 0` on all flex/grid children) and expand gracefully up to `720px` in Console view.
6. **Bilingual + Dual Theme + Gamepad Native**:
   - Support both `zh-CN` and `en-US` via `HaloDeckPlugin.getLanguage()` and `onLanguageChange()` (**zero CJK leaks** in English mode).
   - Consume HaloDeck CSS variables (`--bg-base`, `--bg-card`, `--bg-row`, `--bg-well`, `--text-primary`, `--text-secondary`, `--text-muted`, `--border`, `--border-strong`, `--accent`, `--accent-soft`, `--success`, `--warn`, `--danger`) for both **Aurora Dark** and **Frost Light**.
   - Add `data-focusable="true"` to all custom interactive elements; avoid native `<select>` dropdowns in QAM (use pure DOM segmented buttons/chips).

---

## 2. Step-by-Step Build Runbook

### Step 1: Scaffold Plugin Directory
Start from `plugins/template/` or create `<plugin-id>/` where the folder name **exactly matches** `plugin.json`'s `id` (`^[a-z0-9][a-z0-9._-]{2,63}$`, no `..`):

```text
<plugin-id>/
├── plugin.json          # Required manifest (schemaVersion: 1)
├── index.html           # Frontend entry (<script src="https://app.halodeck.local/plugin-sdk.js">)
├── style.css            # Dual-theme CSS vars, 440px QAM safe, thin scrollbar
├── app.js               # Bilingual i18n, SDK bridge, UI state
└── backend/             # Optional stdio JSON-RPC 2.0 worker
    └── worker.ps1
```

### Step 2: Author `plugin.json`
```json
{
  "schemaVersion": 1,
  "id": "author.my-plugin",
  "name": "插件名称 · Plugin Name",
  "version": "1.0.0",
  "author": "yourname",
  "category": "utility",
  "description": "一句话说明功能",
  "homepage": "https://github.com/yourname/halodeck-my-plugin",
  "minHaloDeckVersion": "0.6.4",
  "mount": ["console", "qam"],
  "activation": ["onView"],
  "entry": "index.html",
  "backend": {
    "type": "stdio-jsonrpc",
    "executable": "backend/worker.ps1",
    "idleTimeoutSeconds": 300
  },
  "permissions": ["storage", "shell:openFolder", "backend"]
}
```
- `mount`: allowed values are `"console"` and `"qam"`.
- `activation`: `"onView"` (default lazy start) or `"onGameLaunch"` (requires `events:game` + `backend`).
- `backend`: omit completely for pure-frontend plugins.

### Step 3: Build Frontend UI (`index.html`, `style.css`, `app.js`)
1. Load `<script src="https://app.halodeck.local/plugin-sdk.js"></script>` in `<head>`.
2. Initialize via `const ctx = await HaloDeckPlugin.ready();` and subscribe to `onLanguageChange(fn)` and `onThemeChange(fn)`.
3. Verified `window.HaloDeckPlugin` methods:
   - Context & i18n: `ready()`, `whenReady`, `getContext()`, `getLanguage()`, `onLanguageChange(fn)`, `onThemeChange(fn)`, `onGamepad(fn)`.
   - Data & Host: `getGames()` / `games.list()`, `getRunningGame()` / `games.getRunning()`, `getTelemetry()` / `telemetry.get()`.
   - Isolated KV: `storage.get(key)`, `storage.set(key, val)`, `storage.remove(key)`.
   - Backend & Events: `backend.call(method, params, timeoutMs?)`, `onEvent((name, data) => ...)`, `on(eventName, (data) => ...)`.
   - Shell & UI: `ui.toast(msg, kind)`, `shell.openDataFolder()`, `shell.openUrl(httpsUrl)`, `theme.applyVariables(vars)`, `theme.reset()`, `sendKey(vk)`.
4. Guard empty/uninstalled states gracefully: disable unavailable action buttons and show an actionable hint + Re-check trigger.

### Step 4: Build Optional Backend (C# `.NET 8` Recommended or Lightweight `.ps1`)
Follow the line-delimited UTF-8 JSON-RPC 2.0 contract (`PluginProcessHost.cs`):

1. **Option A — C# 12 `.NET 8` (`backend-src/*.csproj` → `backend/<Name>.dll`, Recommended for `v0.6.5+`)**:
   - Set `<TargetFramework>net8.0-windows</TargetFramework>`, `<OutputType>Exe</OutputType>`, `<UseAppHost>false</UseAppHost>`, zero NuGet dependencies.
   - Declare `"minHaloDeckVersion": "0.6.5"` and `"backend": { "type": "stdio-jsonrpc", "executable": "backend/<Name>.dll", "idleTimeoutSeconds": 300 }`.
   - `HaloDeck.exe --plugin-worker <dll>` loads it in an isolated `AssemblyLoadContext` sharing HaloDeck's bundled .NET 8 BCL (UTF-8 stdin/stdout pre-configured, no BOM issues).
   - Use `scripts/pack-plugin.ps1 -PluginDir <dir> -BuildInPlace` for local developer-mode folder import; never commit `backend/*.dll` or `bin/`/`obj/`.
2. **Option B — Lightweight PowerShell (`backend/worker.ps1`, <150 lines)**:
   - Set `[Console]::InputEncoding = [System.Text.UTF8Encoding]::new($false)` and `[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)`.
   - Strip leading UTF-8 BOM on every stdin line: `$line = $line.TrimStart([char]0xFEFF).Trim()`.
3. **Strict Stdout vs Stderr Separation**:
   - Write **only** single-line JSON to stdout; send all logs to stderr (visible in HaloDeck's plugin Logs viewer).
4. **Exact Event Push Envelope**:
   - Push events strictly as `{"jsonrpc":"2.0","method":"event","params":{"name":"<eventName>","data":{...}}}` so `PluginProcessHost` routes them to `HaloDeckPlugin.on("<eventName>", fn)`.
5. **Security & Persistence**:
   - Persist plugin data strictly under `HALODECK_PLUGIN_DATA_DIR`.
   - Sanitize any external filenames/paths (`Path.GetFileName`, strip `..`, assert `FullName.StartsWith(rootPrefix)`) and never create folders for uninstalled third-party apps.

### Step 5: Mandatory Verification Gates
Run all four gates before shipping:

1. **JS Syntax Check**:
   ```powershell
   node --check <plugin-dir>\app.js
   ```
2. **Manifest, Zero-Binary & Static Security Audit**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir <plugin-dir> -AuditOnly
   ```
3. **Live Backend JSON-RPC Smoke / Integration Test** (if plugin has a backend):
   - For C# `.dll` backends: compile to temp dir and test via `PluginProcessHost.CallAsync(...)` (spawning real `HaloDeck.exe --plugin-worker <dll>`) or directly via `HaloDeck.exe --plugin-worker <dll>` stdio.
   - For `.ps1` backends: spawn `powershell.exe -NoProfile -ExecutionPolicy Bypass -File <plugin-dir>\backend\worker.ps1` with redirected UTF-8 stdin/stdout.
   - Exercise every RPC method, error handling, event pushes, file/XML round-trips, and clean exit on stdin EOF.
4. **Headless Edge Dual-Theme & Bilingual Visual QA (`440×720`)**:
   - Render both **Aurora Dark (`zh-CN`)** and **Frost Light (`en-US`)** at `440×720` (2× DPR).
   - Assert `overflowX === 0`, `jsErrors === 0`, and `cjkLeaks === 0` in English mode, then visually inspect screenshots.

### Step 6: Package & Deliver
- **Local Live Debugging**: For C# plugins run `powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir <dir> -BuildInPlace` first, then in HaloDeck → **插件扩展 (Plugins)** → enable **开发者模式 (Developer Mode)** → **导入本地目录 (Import Local Folder)**, use **热重载 UI**, **重启后端**, and **日志**.
- **Build Distributable `.zip`** (auto-compiles `*.csproj` into `backend/*.dll` and strips `bin`/`obj`):
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir <plugin-dir>
  ```
- **Official Store Submission**: Place the verified metadata JSON under `plugins/submissions/<plugin-id>.json` (pinned to a 40-char commit SHA with matching SHA-256) and open a PR.

---

## 3. Companion References in This Repository
- Full API & CSS token spec + copy-paste prompts: `docs/AI_PLUGIN_GUIDE.md`
- Minimal starter template: `plugins/template/`
- Reference plugin (HTTP listener + offline QR + events): `examples/plugins/halodeck.lan-drop/`
- Reference plugin (XML config patching + Win32 hotkey + per-game scope): `examples/plugins/halodeck.lossless-scaling/`
- Manifest validator & host runtime: `src/HaloDeck.Core/Plugins/PluginManifest.cs`, `src/HaloDeck.App/WebUI/plugin-sdk.js`, `src/HaloDeck.App/Plugins/PluginProcessHost.cs`
