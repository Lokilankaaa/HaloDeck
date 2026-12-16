<div align="center">

# HaloDeck

[简体中文](README.md) | **English**

**All-in-One Control Center, 440px Liquid Glass In-Game Quick Access Menu (QAM), 700+ Game OptiScaler Manager, Battery Care & Decky-Style C# Plugin Platform for Windows Handhelds & PCs**
*Full native SMU/EC/Back-Button integration for GPD Win 5 (Strix Halo / Radeon 8060S) · Zero-Driver Coexist Mode for ROG Ally / Legion Go / other handhelds & Desktop PCs (NVIDIA / AMD / Intel) · Live Bilingual EN/ZH*

[![Release](https://img.shields.io/github/v/release/Lokilankaaa/HaloDeck?display_name=tag&style=flat-square&color=0A84FF)](https://github.com/Lokilankaaa/HaloDeck/releases)
[![License](https://img.shields.io/github/license/Lokilankaaa/HaloDeck?style=flat-square&color=30D158)](LICENSE)
[![Platform](https://img.shields.io/badge/.NET%208-Windows%2010%2F11%20x64-1f6feb?style=flat-square)](HaloDeck.sln)
[![Language](https://img.shields.io/badge/i18n-English%20%2F%20中文-7c3aed?style=flat-square)](README.md)
[![AI Skill](https://img.shields.io/badge/Agent%20Skill-halodeck--plugin--dev-ff7b00?style=flat-square)](.agents/skills/halodeck-plugin-dev/SKILL.md)
[![Awesome Plugins](https://img.shields.io/badge/Awesome-Plugins%20List-ec4899?style=flat-square)](https://github.com/Lokilankaaa/awesome-halodeck-plugins)
[![Bilibili](https://img.shields.io/badge/Bilibili-Lokilankaaa-FB7299?style=flat-square)](https://space.bilibili.com/1711256)

</div>

HaloDeck unifies **native GPD Win 5 open TDP / dual-fan EC curves / zero-ghost back buttons**, **zero-driver BMI160/BMI260 gyroscope aiming & Cemuhook DSU**, **Battery Health & Smart Charging Care**, **hook-free ETW / NVML / RTSS performance HUD**, **1-click OptiScaler management (700+ official Wiki compat catalog · FSR 4.1.2 / XeSS 2.0 / XeFG 2X–4X / RTX 40/50 native DLSS-G)**, **automatic cover scraping for custom & non-Steam games**, **Game Fridge instant process freeze**, a **Decky-style plugin ecosystem (`--plugin-worker`)**, and **atomic resumable SHA-256 self-updates**. On non-GPD handhelds (ROG Ally, Legion Go, etc.) and desktop/laptop PCs, HaloDeck automatically runs in **Zero-Driver Coexist / Desktop Mode** without conflicting with OEM thermal utilities.

> [!IMPORTANT]
> **Official Free Distribution & Upcoming Open-Core Policy Notice**
> - **Only Official Source**: [GitHub Releases](https://github.com/Lokilankaaa/HaloDeck/releases) (with built-in SHA-256 verified self-updates). HaloDeck is created by **Lokilankaaa** and remains **100% free, ad-free, and zero-telemetry** for personal use. We have never authorized paid netdisks, paid groups, or rebranded builds carrying payment/donation QR codes.
> - **Source Protection & Future Flexibility**:
>   - Historical open-source snapshots (`v0.1.0` – `v0.7.2`, including full [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) upstream attributions) remain permanently available at their respective Git tags.
>   - Following recent unauthorized rebrands that stripped original attribution and license/third-party notice files while distributing binaries with donation QR codes, **starting from upcoming releases (`v0.8.0+`), core application and first-party plugin source code will temporarily move to private maintenance (alongside official software copyright registration)**, and release cadence may slow slightly to focus on polish. We keep the door open to re-opening selected modules in the future as the community ecosystem matures.
> - **What Stays Open**:
>   - This public repository remains the official home for **Releases, Issue tracking, hardware compatibility probes, and multi-handheld feedback** (`v0.7.1+` already includes community-contributed **GPD Win Max 3 `G1638-01`** TDP & fan curve support — owners are welcome to test free and open Issues with probe logs).
>   - The **Plugin SDK, starter templates, and community plugin store specifications remain MIT open source**.

---

## Visual Showcase

> Includes **Bento / Cockpit** dual console layouts, **Aurora Dark / Frost Light / Liquid Glass Dark / Liquid Crystal Light** themes, and lossless live **English / Simplified Chinese / Auto** language switching.

### Handheld Console (`HaloDeck Console`)

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/console-en.png" alt="Full English Console Dashboard" /><br />
      <sub><b>Quick Control (English · Aurora Dark)</b> · 1W TDP stepping, Steady Eco, per-game binding & live telemetry</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/console-cockpit.png" alt="Cockpit Layout" /><br />
      <sub><b>Cockpit Dashboard</b> · Live load bars, 60s power graph & fan temperature curve</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/console-opti.png" alt="OptiScaler Upscaling & Frame Generation" /><br />
      <sub><b>Games & Upscaling</b> · Per-game TDP / Refresh Rate + FSR 4.1.2 / XeSS 2.0 / XeFG 2X–4X</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/console-monitor.png" alt="Hardware & Sensors" /><br />
      <sub><b>Hardware & HUD</b> · 5-point SVG fan curves, sub-base CPU clocks & zero-hook ETW overlay</sub>
    </td>
  </tr>
</table>

### 440px In-Game Quick Access Menu (`QAM`) & Official `.NET 8` C# Plugins

<table>
  <tr>
    <td width="25%" align="center">
      <img src="docs/screenshots/qam-handheld.png" alt="QAM Quick Control" /><br />
      <sub><b>Quick Control</b><br />TDP / Display / OSD / Freeze</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/qam-gyro.png" alt="Zero-Driver Gyro & DSU" /><br />
      <sub><b>Zero-Driver Gyro</b><br />Mouse Aim + Cemuhook DSU</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/plugin-landrop-hotspot-en.png" alt="LAN Drop Offline Hotspot" /><br />
      <sub><b>LAN Drop (68 KB)</b><br />LAN + Switch-Style Offline Hotspot</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/plugin-ls-en.png" alt="Lossless Scaling LSFG 3.1" /><br />
      <sub><b>Lossless Scaling (35 KB)</b><br />LSFG 3.1 Multiplier & Per-Game</sub>
    </td>
  </tr>
</table>

---

## AMD Windows Handheld Compatibility Matrix

HaloDeck dynamically detects your handheld model and AMD GPU (e.g. `GPD WIN 5 · 8060S`, `GPD WIN MAX 3 · 8060S`, `ROG ALLY · 780M`), gracefully hides GPD-exclusive hardware controls on other devices, and lets you **Learn any physical QAM shortcut key** on your handheld.

| Feature | GPD Win 5 / Win Max 3 (Strix Halo) | GPD Win 4 / Win Mini / Win Max 2 | ROG Ally / Ally X / Legion Go / Ayaneo / OneXPlayer |
| :--- | :---: | :---: | :---: |
| **Open TDP (`PawnIO` SMU) & Steady Eco** | Full (`8W–120W`) | Full | Full (auto-matched to APU) |
| **Zero-Hook ETW HUD & Display (`DRR / VRR`)** | Full | Full | Full |
| **OptiScaler (FSR 4.1.2 / XeSS 2.0 / XeFG 2X–4X)** | Full | Full | Full |
| **Zero-Driver BMI160/BMI260 Gyro & Cemuhook DSU** | Full (built-in 90° `SwapXY`) | Supported on WinRT IMU | Supported on WinRT IMU |
| **Physical QAM Hotkey & Key Learning** | Native `F13` + Learn Key | Learn Any Handheld Key | Learn Any Handheld Key |
| **L4/R4 Firmware Programming & Dual-Fan EC** | Full | Auto-detected / Graceful fallback | Graceful BIOS Auto Fan fallback |
| **Decky-Style Plugin Store & `.NET 8` C# Plugins** | Full | Full | Full |

---

## Key Features

### 1. Open TDP, Steady Eco & Dual-Fan Hardware Control
- **Open TDP (`8W–120W`) & Steady Power Lock (`SPL = sPPT = fPPT`)**: 1W fine stepping, AC/Battery auto profiles, per-game TDP / refresh rate / CPU clock binding, and automatic TDP re-application after Modern Standby / sleep resume.
- **Hook-Free Steady Eco Engine**: Anti-cheat safe CPU efficiency tuning with CC6 idle sleep, background process pinning, and sub-base clock sweet spots (`2.6G / 3.0G / 3.2G`) to give Radeon iGPU maximum power headroom.
- **Session 0 Hardware Daemon (`HaloDeckHardwareSvc`)**: Signed `PawnIO` kernel backend for UAC-free TDP & 5-point SVG fan curve adjustments.

### 2. Zero-Driver BMI160 / BMI260 Gyroscope Aiming & Cemuhook DSU
- **No Third-Party Motion Drivers Required**: Reads native 65Hz+ Windows sensor angular velocity directly, split into independent **Gyro to Mouse** and **Emulator Motion Service (Cemuhook UDP DSU)** toggles (both default OFF).
- **Tuned for Real Handheld FPS Play**: Supports `Hold` / `Hold Pause` / `Toggle` modes, arbitrary gamepad + keyboard `VK_*` trigger recording, conflict-free L4/R4 `F17` back-paddle linkage, `SwapXY` for 90°-rotated IMUs, deadzone, low-pass smoothing, and automatic stationary drift calibration.

### 3. Real-Time Power Flow, VRR/DRR & Zero-Hook ETW Overlay
- **Three-State Battery Estimator**: Accurately separates discharging, fast charging, and net-discharge play-while-charging states.
- **Zero-Hook ETW Performance HUD**: Kernel-level `PresentMon` frametime sampling with click-through `WS_EX_TRANSPARENT` Steam Deck-style `0–4` overlay levels and on-demand single-session elevation for elevated games.

### 4. OptiScaler Upscaling, XeFG 2X–4X Multi-Frame Gen & Anti-Cheat Safety
- **One-Screen Upscaling Management**: Strix Halo-tuned presets for **FSR 4.1.2 INT8 / Lite**, **XeSS 2.0**, **XeFG / OptiFG**, `Fakenvapi` (AMD Anti-Lag 2), plus one-click install of [**Universal MFG Unlocker**](https://github.com/dashdogy/MFG-Unlocker) for single-player **Intel XeSS 3 Multi-Frame Generation (`2X / 3X / 4X` & `Dynamic MFG`)**.
- **Anti-Cheat Guard & Lossless Restore**: Automatically flags `EAC` / `BattlEye` games to block auto-injection; backs up original DLLs with SHA-256 verification for instant one-click restore.

### 5. Decky-Style Plugin Store & Built-In Zero-Dependency `.NET 8` Worker Host
- **Zero-Dependency C# `.NET 8` Plugin Runtime (`v0.6.5`)**: Plugins ship as pure C# source (`backend-src/*.csproj`), clean-room compiled by CI into tiny ~35–70 KB `.dll` packages, and executed inside isolated OS child processes via `HaloDeck.exe --plugin-worker <dll>` reusing HaloDeck's bundled `.NET 8` runtime — **zero extra runtime install for players, zero crash propagation**, while still supporting lightweight `.ps1` / `.exe` workers.
- **5 Official Open-Source Plugins**:
  - **LAN Drop (`halodeck.lan-drop`, 68.6 KB)**: Phone-app-free QR bidirectional transfer for full-res screenshots, streaming Mod zips up to 2 GB, and clipboard sync — supports **Same Wi-Fi** (with automatic scoped temporary firewall allow rule) AND **Offline Handheld Hotspot** (zero-dependency native Windows Wi-Fi Direct SoftAP with Switch-style ① Join Wi-Fi QR → ② Open Drop QR for offline flights/trains!);
  - **Lossless Scaling Control (`halodeck.lossless-scaling`, 34.9 KB)**: Native **LSFG 3.1** `Settings.xml` integration inside the 440px QAM sidebar — toggle `LSFG 3.1 / 2.3`, `2X / 3X / 4X / Adaptive`, scaling type, Performance mode, per-game profiles, and one-click scale hotkey trigger (with safe uninstalled guard);
  - **Theme Studio (`halodeck.skin-studio`)**: Decky CSS Loader-style global theming;
  - **Playtime & Game Notes (`halodeck.game-notes`)**: Per-game session tracking & control/guide notes;
  - **Hardware Graphs & Diagnostics (`halodeck.backend-demo`)**: Live APU graphs & diagnostic export.

---

## Build a HaloDeck Plugin in 3 Minutes with AI Agent Skill

HaloDeck ships with a cross-agent standard Skill [**`.agents/skills/halodeck-plugin-dev/SKILL.md`**](.agents/skills/halodeck-plugin-dev/SKILL.md) and a one-page spec [**`docs/AI_PLUGIN_GUIDE.md`**](docs/AI_PLUGIN_GUIDE.md), compatible out of the box with **Antigravity, Claude Code, Codex, Cursor, DeepSeek Harness (`dsh`)**, and `npx skills add`:

```powershell
# Audit manifest, zero-binary policy & static security rules (identical to store CI)
powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\examples\plugins\halodeck.lan-drop -AuditOnly

# Local live debugging: compile C# .dll in place, then use Plugins -> Developer Mode -> Import Local Folder
powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\my-plugin -BuildInPlace

# Clean-room compile & package distributable .zip + SHA-256
powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\my-plugin
```

To publish to the official clean store, submit a PR adding your plugin's immutable 40-char commit SHA under [`plugins/submissions/`](plugins/submissions/README.md) — GitHub Actions automatically audits, clean-room compiles, and publishes to the global store. For community plugins outside the official clean-store scope (such as single-player trainers), authors can list their independent `store.json` feeds in [**`plugins/COMMUNITY_STORES.md`**](plugins/COMMUNITY_STORES.md) *(unverified third-party directory; users opt in manually at their own risk)*.

---

## Installation & Quick Start

### Option 1: Portable Release (Recommended)
1. Download **`HaloDeck-win-x64-portable.zip`** from [**GitHub Releases**](https://github.com/Lokilankaaa/HaloDeck/releases).
2. Extract to any non-temp folder and run **`HaloDeck.exe`**.
3. Use **Settings → Updates & Diagnostics** for in-app atomic self-updates with SHA-256 verification (Stable & `-rc` channels).

### Option 2: Build from Source
Requires **Windows 10 / 11 x64**, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and WebView2 Runtime (built into Win11).

```powershell
git clone https://github.com/Lokilankaaa/HaloDeck.git
cd HaloDeck

dotnet build HaloDeck.sln -c Release /warnaserror
dotnet test HaloDeck.sln -c Release

# Optional: publish self-contained portable build & install shortcuts locally
powershell -ExecutionPolicy Bypass -File .\scripts\install-local.ps1
```

---

## License & Acknowledgments

Released under the **[GNU General Public License v3.0 (GPL-3.0)](LICENSE)**. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for third-party component and contributor notices.

> Under GPL-3.0, any modified or rebranded distribution of HaloDeck **must retain original copyright notices and make its complete corresponding source code available under GPL-3.0**.

Special thanks to the open-source projects that make HaloDeck possible:
- [**PawnIO**](https://github.com/namazso/PawnIO) (by `namazso`) — Signed kernel driver for SMU/EC control
- [**OptiScaler**](https://github.com/optiscaler/OptiScaler) — Universal upscaling & frame generation middleware
- [**Fakenvapi**](https://github.com/FakeMichau/fakenvapi) (by `FakeMichau`) — Reflex to AMD Anti-Lag 2 low-latency bridge
- [**Universal MFG Unlocker (MFG-Unlocker)**](https://github.com/dashdogy/MFG-Unlocker) (by `dashdogy`, MIT License) — Single-player Intel XeSS 3 Multi-Frame Generation (`2X / 3X / 4X` & Dynamic MFG)
