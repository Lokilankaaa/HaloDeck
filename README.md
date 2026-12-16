<div align="center">

# HaloDeck

**简体中文** | [English](README.en.md)

**Windows 掌机总控台、440px 液态玻璃游戏内侧栏 (QAM)、700+ OptiScaler 超分管理、电池养护与 Decky 风格 C# 插件平台**
*GPD Win 5 (Strix Halo / Radeon 8060S) 旗舰原生满血适配 · 通用掌机原厂共存 & 全系 Windows PC（NVIDIA / AMD / Intel）零驱动轻量模式 · 中英双语热切换*

[![Release](https://img.shields.io/github/v/release/Lokilankaaa/HaloDeck?display_name=tag&style=flat-square&color=0A84FF)](https://github.com/Lokilankaaa/HaloDeck/releases)
[![License](https://img.shields.io/license/Lokilankaaa/HaloDeck?style=flat-square&color=30D158)](LICENSE)
[![Platform](https://img.shields.io/badge/.NET%208-Windows%2010%2F11%20x64-1f6feb?style=flat-square)](HaloDeck.sln)
[![Language](https://img.shields.io/badge/i18n-中文%20%2F%20English-7c3aed?style=flat-square)](README.en.md)
[![AI Skill](https://img.shields.io/badge/Agent%20Skill-halodeck--plugin--dev-ff7b00?style=flat-square)](.agents/skills/halodeck-plugin-dev/SKILL.md)
[![Awesome Plugins](https://img.shields.io/badge/Awesome-Plugins%20List-ec4899?style=flat-square)](https://github.com/Lokilankaaa/awesome-halodeck-plugins)
[![Bilibili](https://img.shields.io/badge/Bilibili-Lokilankaaa-FB7299?style=flat-square)](https://space.bilibili.com/1711256)

</div>

HaloDeck 将 **GPD Win 5 原生 SMU 功耗墙 / 双风扇 EC 控温 / 零冲突背键**、**零驱动 BMI160/BMI260 陀螺仪体感瞄准 & Cemuhook DSU**、**电池健康与智能充电养护**、**无钩子 ETW / NVML / RTSS 帧率悬浮窗**、**OptiScaler 超分管理（700+ 官方兼容库 · FSR 4.1.2 / XeSS 2.0 / XeFG 2X–4X / RTX 40/50 原生 DLSS-G）**、**自定义/非 Steam 游戏自动封面刮削**、**游戏冰箱一键冻结**、**Decky 风格插件商店（内置零依赖 `.NET 8` C# 插件运行器 `--plugin-worker`）** 以及 **应用内断点续传原地自我更新** 集于一身。在非 GPD 掌机（ROG Ally / Legion Go 等）与台式机/笔记本上自动启用 **零内核驱动共存/桌面轻量模式**，不与原厂控制中心冲突。

> [!IMPORTANT]
> **官方免费声明与后续开源策略公告**
> - **唯一官方免费发布渠道**：[GitHub Releases](https://github.com/Lokilankaaa/HaloDeck/releases)（软件内置免费国内下载加速线路与 SHA-256 校验自动更新）。HaloDeck 由 **Lokilankaaa** 原创开发，对个人玩家**永久免费、无广告、零遥测**，从未授权任何收费网盘、付费群或挂载个人收款码的换皮套壳版本；若通过此类渠道获取，请警惕二次打包风险。
> - **关于核心代码保护与后续演进（暂留评估空间）**：
>   - `v0.1.0 ~ v0.7.2` 历史开源快照（含完整合规的 [LICENSE](LICENSE) 与上游组件致谢 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)）永久保留于对应 Git Tag，欢迎基于对应协议规范学习、合规二次开发与交流；
>   - 鉴于近期公开源码遭遇直接搬运换皮、删除原作者署名与开源许可/第三方声明文件并挂载收款码分发的情况，为保护原创开发精力，**自下一阶段版本（`v0.8.0+`）起，主程序与官方第一方插件的核心源码暂先转入私有仓库封闭保护维护（并同步办理国家软件著作权登记）**，近期更新节奏也可能适当放缓以专注打磨体验；后续将视社区与生态发展动态评估开放范围，**不排除未来在条件成熟时重新开放部分模块**。
> - **始终不变的开放承诺**：
>   - 本公开仓库将继续作为 **官方安装包发布页、多机型兼容探针收集地与 Issue 反馈中心**；
>   - **插件 SDK、开发者模板与社区插件商店规范继续保持开源**，欢迎开发者贡献扩展插件；同时 `v0.7.1+` 已合入社区热心机主 PR 接入 **GPD Win Max 3 (`G1638-01`)** 功耗与风扇基础支持（因作者暂无全系真机长测，欢迎 Max 3 及其他机型机主免费试用并通过软件内探针提交 Issue 共同完善）。

---

## 界面与官方插件实拍

> 内置 **掌机大磁贴 (`Bento`) / 桌面仪表盘 (`Cockpit`)** 双布局、**极光深色 (`Aurora`) / 凝霜浅色 (`Frost`) / 液态暗玻璃 (`Liquid Dark`) / 液态冰晶 (`Liquid Light`)** 四套主题，以及 **简体中文 / English / 自动** 无损实时切换。

### 掌机总控台 (`HaloDeck Console`)

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/console-handheld.png" alt="掌机大磁贴布局" /><br />
      <sub><b>快捷总控 · 掌机大磁贴 (Bento)</b> · 大触控胶囊滑条、单游专属绑定与模式快切</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/console-cockpit.png" alt="桌面仪表盘布局" /><br />
      <sub><b>快捷总控 · 桌面仪表盘 (Cockpit)</b> · 动态负载条、60s 功耗曲线与风扇温控曲线</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/console-opti.png" alt="游戏专属档案与超分调优" /><br />
      <sub><b>游戏与超分</b> · 单游戏 TDP / 刷新率 / 次基频 + FSR 4.1.2 / XeSS 2.0 / XeFG 一站式调优</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/console-en.png" alt="完整英文双语界面" /><br />
      <sub><b>Full English Localization</b> · 中英双语实时热切换，涵盖主控台、QAM、托盘与插件 SDK</sub>
    </td>
  </tr>
</table>

### 440px 游戏内快捷侧栏 (`Quick Access Menu`) 与官方 C# 实用插件

<table>
  <tr>
    <td width="25%" align="center">
      <img src="docs/screenshots/qam-handheld.png" alt="QAM 快捷总控" /><br />
      <sub><b>快捷总控</b><br />TDP / 声光 / OSD / 冰箱</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/qam-gyro.png" alt="零驱动陀螺仪与 DSU" /><br />
      <sub><b>零驱动陀螺仪</b><br />体感瞄准 + DSU 模拟器</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/plugin-landrop-hotspot-zh.png" alt="扫码双向闪传 - 外出离线热点" /><br />
      <sub><b>扫码双向闪传 (68 KB)</b><br />局域网 + Switch 同款离线热点</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/plugin-ls-zh.png" alt="小黄鸭侧栏快控 LSFG 3.1" /><br />
      <sub><b>小黄鸭快控 (35 KB)</b><br />LSFG 3.1 倍率与单游配置</sub>
    </td>
  </tr>
</table>

---

## 多款 AMD Windows 掌机兼容矩阵

HaloDeck 动态识别主板型号与 AMD 核显（例如 `GPD WIN 5 · 8060S`、`GPD WIN MAX 3 · 8060S`、`ROG ALLY · 780M`），并在非 Win 5 机型上优雅降级专有 EC/背键能力，同时支持 **一键学习机身侧栏实体快捷键**。

| 能力模块 | GPD Win 5 / Win Max 3 (Strix Halo) | GPD Win 4 / Win Mini / Win Max 2 | ROG Ally / Ally X / Legion Go / Ayaneo / OneXPlayer |
| :--- | :---: | :---: | :---: |
| **开放 TDP 调控 (`PawnIO` SMU) & 稳帧省电** | 完整支持 (`8W–120W`) | 完整支持 | 完整支持（按机型 APU 自动匹配） |
| **无钩子 ETW 性能浮窗 & 刷新率 (`DRR / VRR`)** | 完整支持 | 完整支持 | 完整支持 |
| **OptiScaler (FSR 4.1.2 / XeSS 2.0 / XeFG 2X–4X)** | 完整支持 | 完整支持 | 完整支持 |
| **零驱动 BMI160/BMI260 陀螺仪 & Cemuhook DSU** | 完整支持（内置 90° `SwapXY`） | 具备 WinRT 传感器即支持 | 具备 WinRT 传感器即支持 |
| **侧栏呼出键 & 机身实体键学习** | 原生 `F13` + 自由学习 | 自由学习任意机身快捷键 | 自由学习任意机身快捷键 |
| **L4/R4 固件编程 & GPD 双风扇 EC 曲线** | 完整支持 | 自动识别 / 优雅提示 | 自动隐藏硬件专有项并提示 BIOS 自动控温 |
| **Decky 风格插件商店 & `.NET 8` C# 插件** | 完整支持 | 完整支持 | 完整支持 |

---

## 核心特性

### 1. 开放功耗、稳态锁、稳帧省电与双风扇温控
- **开放 TDP 调控 (`8W–120W`) 与稳态功耗锁 (`SPL = sPPT = fPPT`)**：支持 **1W 步进微调**、插拔电自动切换瓦数、按单款游戏独立绑定专属 TDP / 刷新率 / CPU 限频，并在休眠唤醒或 SMU 功耗漂移后自动锁回目标瓦数。
- **无钩子稳帧省电引擎 (`Steady Eco Mode`)**：零注入、反作弊友好，支持空闲核心 CC6 深睡、后台进程绑定尾核与 `2.6G / 3.0G / 3.2G` 次基频甜点限频。
- **GPD 双风扇 EC 与 Session 0 守护服务 (`HaloDeckHardwareSvc`)**：经签名 `PawnIO` 驱动直写 SMU/EC，支持自动静音、手动定速与 5 点 SVG 温控曲线，日常调功耗免 UAC 弹窗。

### 2. 零驱动 BMI160 / BMI260 陀螺仪体感瞄准 & Cemuhook DSU
- **完全免装第三方驱动**：直连 Windows 传感器管线读取 65Hz+ 原生角速度，独立拆分为 **「体感模拟鼠标」** 与 **「模拟器体感服务 (Cemuhook UDP DSU)」** 两个开关（均默认关闭）。
- **专业级压枪与微瞄手感**：支持 **按住启用 / 按住暂停 / 开关切换** 三种触发行为、**任意手柄键 + 键盘键录制**、**L4/R4 背键零冲突 `F17` 联动**、Win 5 90° 旋转芯片专用 **`交换 X/Y (SwapXY)`**、轴反转、死区、低通滤波与静止自动漂移校准。

### 3. 实时整机电源流、刷新率 (`DRR / VRR`) 与无钩子 ETW 浮窗
- **三态电源精确续航估算**：精准区分电池放电、快充与边充边玩净放电场景，即时反映瞬态整机功耗。
- **原生 Win11 动态刷新率 & 零注入 ETW HUD**：一键切换 `48–120Hz` / `VRR` / 分辨率；`PresentMon` 内核级零注入帧率采样 + 鼠标穿透顶层浮窗，支持 Steam Deck 风格 `0–4` 档位与按需单次临时提权穿透。

### 4. OptiScaler 超分、XeFG 多帧生成 (2X–4X) 与反作弊保护
- **一站式超分插帧**：内置针对 Strix Halo 调优的 **FSR 4.1.2 INT8 / Lite**、**XeSS 2.0**、**XeFG / OptiFG** 与 `Fakenvapi` (AMD Anti-Lag 2)，并支持一键安装 [**Universal MFG Unlocker**](https://github.com/dashdogy/MFG-Unlocker) 解锁单机游戏 **Intel XeSS 3 多帧生成 (`2X / 3X / 4X` & `Dynamic MFG`)**。
- **反作弊守护与无损还原**：自动识别 `EAC` / `BattlEye` 等内核反作弊游戏并拦截自动注入；所有注入均做 SHA-256 原版备份，随时一键还原纯净文件。

### 5. Decky 风格插件生态 & 内置零依赖 `.NET 8` 插件运行器 (`--plugin-worker`)
- **内置 C# `.NET 8` 独立进程运行器（`v0.6.5` 新增）**：插件源码只需几十 KB 的纯 C# `.csproj`，由 CI 洁净室编成 `.dll`，运行时通过 `HaloDeck.exe --plugin-worker <dll>` 在独立子进程 + `AssemblyLoadContext` 中运行，**复用主程序自带的 .NET 8 运行时——玩家零额外依赖，进程崩溃完全隔离**，同时继续兼容 `.ps1` / `.exe`。
- **5 款官方实用插件**：
  - **扫码双向闪传 (`halodeck.lan-drop`, 68.6 KB)**：手机免装 App 扫码互传原图截图、最高 2GB 流式 Mod 包与剪贴板；支持 **「同局域网」**（自动临时放行公用网络防火墙）与 **「外出离线热点」**（零依赖调用 Windows 原生 Wi-Fi Direct SoftAP，Switch 同款 ① 扫 Wi-Fi 码免密入网 + ② 扫传输码开网页，高铁/飞机离线满速直传）；
  - **小黄鸭侧栏快控 (`halodeck.lossless-scaling`, 34.9 KB)**：完美对齐 **LSFG 3.1** `Settings.xml` 格式，游戏内 440px 侧栏一键切换 `LSFG 3.1 / 2.3`、`2X / 3X / 4X / 自适应`、缩放算法、性能模式与当前游戏专属配置，支持一键触发补帧热键与未安装安全守卫；
  - **视觉主题工坊 (`halodeck.skin-studio`)**：Decky CSS Loader 风格全局换肤；
  - **掌机游玩计时与游戏备忘 (`halodeck.game-notes`)**：按游戏统计游玩时长与攻略/键位备忘；
  - **硬件曲线与一键诊断 (`halodeck.backend-demo`)**：APU 实时曲线与一键诊断报告导出。

---

## 用 AI Agent Skill 3 分钟开发你的 HaloDeck 插件

仓库内置跨 Agent 标准 Skill [**`.agents/skills/halodeck-plugin-dev/SKILL.md`**](.agents/skills/halodeck-plugin-dev/SKILL.md) 与一页式开发规范 [**`docs/AI_PLUGIN_GUIDE.md`**](docs/AI_PLUGIN_GUIDE.md)，开箱兼容 **Antigravity、Claude Code、Codex、Cursor、DeepSeek Harness (`dsh`)** 及 `npx skills add`：

1. 直接在你的 AI 编程工具里打开本仓库（或安装 Skill），说一句：*「用 halodeck-plugin-dev 帮我写一个掌机侧栏插件，实现 XXX」*；
2. AI 会自动按标准生成双语、双主题（`Aurora` / `Frost`）、手柄空间导航、零依赖 C# `.NET 8`（或轻量 `.ps1`）后端，并跑完 4 道安全与视觉验收门禁；
3. 本地一键审计、编译与打包：
   ```powershell
   # 仅合规与零二进制安全审计（与官方商店 CI 规则 100% 一致）
   powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\examples\plugins\halodeck.lan-drop -AuditOnly

   # 本地热调试：就地编译 C# .dll，然后在 HaloDeck「插件扩展 → 开发者模式 → 导入本地目录」
   powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\my-plugin -BuildInPlace

   # 一键洁净室编译并生成可分发 .zip 与 SHA-256
   powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir .\my-plugin
   ```
4. **Decky 风格全自动商店上架**：将源码推送到公开 GitHub 仓库（零黑盒二进制），在 [`plugins/submissions/`](plugins/submissions/README.md) 提交锁定 40 位 Commit SHA 的 JSON PR → GitHub Actions 自动洁净室重编译、审核并推送到全球客户端的官方商店。
5. **社区第三方源导航（非官方担保）**：不在官方纯净商店收录范围的开源插件（如单机修改器等）可登记至 [**`plugins/COMMUNITY_STORES.md`**](plugins/COMMUNITY_STORES.md)，由社区作者独立维护，玩家可按需复制 `store.json` 在 HaloDeck 商店中手动订阅。

---

## 安装与使用

### 方式一：下载绿色便携版（推荐）
1. 前往 [**GitHub Releases**](https://github.com/Lokilankaaa/HaloDeck/releases) 下载最新版 **`HaloDeck-win-x64-portable.zip`**。
2. 解压至任意非临时目录，双击 **`HaloDeck.exe`** 即可使用（日常普通权限运行，仅安装硬件守护服务或按需提权穿透时请求管理员权限）。
3. 后续可在 **「设置 → 更新与诊断」** 开启正式版 / `-rc` 测试版通道、可选加速镜像，一键流式下载并做 **SHA-256 校验**原子升级。

### 方式二：源码构建与一键部署
环境要求：**Windows 10 / 11 x64**、[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)、WebView2 Runtime（Win11 内置）。

```powershell
git clone https://github.com/Lokilankaaa/HaloDeck.git
cd HaloDeck

dotnet build HaloDeck.sln -c Release /warnaserror
dotnet test HaloDeck.sln -c Release

# 可选：发布独立便携版并安装到本地与开始菜单
powershell -ExecutionPolicy Bypass -File .\scripts\install-local.ps1
```

### 常用启动参数

| 参数 | 说明 |
| :--- | :--- |
| `--minimized` | 静默启动并驻留系统托盘 |
| `--qam` | 直接呼出或切换 440px 游戏内快捷侧栏 |
| `--install-hw-service` | 安装 `HaloDeckHardwareSvc` (Session 0 守护服务，日常调 TDP/风扇免 UAC) |
| `--uninstall-hw-service` | 停止并卸载 `HaloDeckHardwareSvc` 守护服务 |
| `--plugin-worker <dll>` | 内部参数：由 `PluginProcessHost` 调用，隔离运行 `.NET 8` C# 插件后端 |

---

## 项目结构

```text
HaloDeck/
├── HaloDeck.sln                         # .NET 8 解决方案
├── .agents/skills/halodeck-plugin-dev/  # 跨 Agent 标准插件开发 Skill (SKILL.md)
├── src/
│   ├── HaloDeck.Core/                   # SMU/EC/HID 硬件通信、零驱动陀螺仪/DSU、电源、ETW FPS、OptiScaler 与插件引擎
│   └── HaloDeck.App/                    # WPF 宿主、WebView2 双端视图、双语 i18n、穿透 HUD 与 --plugin-worker 运行器
├── tests/HaloDeck.Tests/                # 271+ xUnit 单元测试与真机级端到端集成测试
├── examples/plugins/                    # 5 款官方开源插件（扫码双向闪传 / 小黄鸭快控 / 主题工坊 / 游玩备忘 / 硬件诊断）
├── plugins/
│   ├── store.json                       # 官方纯净插件商店索引
│   ├── template/                        # 极简插件脚手架模板
│   └── submissions/                     # Decky 模式官方商店 PR 投稿清单与审核规范
├── scripts/                             # pack-plugin.ps1（审计/编译/打包）与 install-local.ps1
└── docs/                                # AI_PLUGIN_GUIDE.md、PLUGIN_SDK.md 与应用实拍截图
```

---

## 开源协议与致谢

本项目基于 **[GNU General Public License v3.0 (GPL-3.0)](LICENSE)** 开源（第三方组件与社区贡献声明详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)）。

> 依据 GPL-3.0 条款，任何基于 HaloDeck 进行修改、换皮或二次分发的衍生作品，**必须完整保留原版权与协议声明，并同步公开其修改后的全部完整源代码**。严禁抹除原作者署名进行闭源分发或收费套壳。

衷心感谢以下开源项目与作者：
- [**PawnIO**](https://github.com/namazso/PawnIO)（by `namazso`）— 签名内核驱动底座，支持 SMU/EC 硬件控制
- [**OptiScaler**](https://github.com/optiscaler/OptiScaler) — 通用超分与帧生成中间件核心
- [**Fakenvapi**](https://github.com/FakeMichau/fakenvapi)（by `FakeMichau`）— Reflex 至 AMD Anti-Lag 2 低延迟桥接
- [**Universal MFG Unlocker (MFG-Unlocker)**](https://github.com/dashdogy/MFG-Unlocker)（by `dashdogy`，MIT License）— OptiScaler `.asi` 插件，解锁单机游戏 Intel XeSS 3 多帧生成（2X / 3X / 4X & Dynamic MFG）
