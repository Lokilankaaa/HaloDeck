(() => {
  "use strict";

  // Global error tracking for GUI self-verify diagnostics
  window.__hoErrors = [];
  window.addEventListener("error", (e) => window.__hoErrors.push(e.message || String(e)));
  window.addEventListener("unhandledrejection", (e) => window.__hoErrors.push(String(e.reason || e)));

  // Lightweight compositor repaint nudge used by QamWindow/MainWindow after cold boot, DPI switch, or DWM resume
  window.__hoForceRepaint = () => {
    try {
      const root = document.documentElement;
      if (!root) return;
      root.style.transform = "translateZ(0)";
      void root.offsetHeight;
      requestAnimationFrame(() => {
        root.style.transform = "";
      });
    } catch {
      // Ignore transient style errors
    }
  };

  const IS_QAM = new URLSearchParams(window.location.search).get("mode") === "qam";
  document.body.classList.toggle("mode-qam", IS_QAM);
  document.body.classList.toggle("mode-console", !IS_QAM);

  const CONSOLE_TABS = ["handheld", "opti", "monitor", "controls", "plugins"];
  const OPTI_SUB_TABS = ["tune", "library"];
  const SETTINGS_SUB_TABS = ["gamepad", "system", "components", "about", "community"];
  const QAM_TABS = ["handheld", "opti", "osd", "controls", "plugins"];

  const MIRROR_PRESETS = [
    { id: "direct", label: "GitHub 官方直连", desc: "默认直连 github.com，适合海外或代理网络环境", prefix: "" },
    { id: "ghproxy", label: "GH-Proxy · gh-proxy.com", desc: "国内常用 GitHub Releases 与组件加速节点", prefix: "https://gh-proxy.com/" },
    { id: "ghfast", label: "GHFast · ghfast.top", desc: "国内备用 GitHub 下载加速镜像节点", prefix: "https://ghfast.top/" },
    { id: "custom", label: "自定义镜像前缀...", desc: "使用自建或自定义 HTTPS 代理前缀", prefix: null }
  ];

  const COMPONENT_LICENSE_META = {
    OptiScalerNightly: { license: "MIT", author: "OptiScaler Team", url: "https://github.com/optiscaler/OptiScaler" },
    OptiScalerStable: { license: "MIT", author: "OptiScaler Team", url: "https://github.com/optiscaler/OptiScaler" },
    OptiPatcher: { license: "MIT", author: "OptiScaler Team", url: "https://github.com/optiscaler/OptiPatcher" },
    Fakenvapi: { license: "MIT", author: "FakeMichau", url: "https://github.com/optiscaler/fakenvapi" },
    MfgUnlocker: { license: "MIT", author: "dashdogy", url: "https://github.com/dashdogy/MFG-Unlocker" },
    NukemDlssgToFsr3: { license: "GPL-3.0", author: "Nukem9", url: "https://www.nexusmods.com/site/mods/738" }
  };

  const EXPERIENCE_MODES = [
    { id: "auto", icon: "✨", label: "自动适配", desc: "按本机硬件形态自动匹配，非 GPD 设备自动降级" },
    { id: "desktop", icon: "🖥️", label: "桌面模式", desc: "台式机 / 笔记本专用：隐藏掌机项，零驱动专注超分、冰箱、混音与监控" },
    { id: "coexist", icon: "🎮", label: "通用掌机", desc: "ROG Ally / Legion Go 等：不冲突原厂温控，保留超分、陀螺仪与工具箱" },
    { id: "full", icon: "⚡", label: "GPD 专享", desc: "仅 GPD 掌机可用：解锁 SMU 功耗墙、EC 风扇曲线与实体背键直控" }
  ];

  const DEFAULT_CONFIG = {
    proxyDllName: "auto",
    srMode: "fsr4_int8",
    dx12Upscaler: "ffx",
    dx11Upscaler: "ffx_12",
    vulkanUpscaler: "ffx_12",
    fgType: "xefg",
    fgInputMode: "auto",
    enableOptiPatcher: true,
    enableFakenvapi: true,
    enableCustomDlls: true,
    spoofDxgi: true,
    dxgiVramGb: 0,
    spoofedVendorId: "auto",
    spoofedDeviceId: "auto",
    spoofedGpuName: "",
    streamlineSpoofing: true,
    shortcutKeyHex: "0x2D",
    enableFsr4Int8Hint: true,
    fsr4Watermark: false,
    framerateLimit: 0,
    vsyncMode: "on",
    xeFgMultiplier: 2,
    xeFgDynamicMfg: false,
    xeFgDynamicTargetFps: 0
  };

  const GPD_BACK_GAMEPAD_OPTIONS = [
    { value: 0x800F, label: "手柄 L3" },
    { value: 0x8010, label: "手柄 R3" },
    { value: 0x8007, label: "手柄 A" },
    { value: 0x8008, label: "手柄 B" },
    { value: 0x8009, label: "手柄 X" },
    { value: 0x800A, label: "手柄 Y" },
    { value: 0x800B, label: "手柄 LB" },
    { value: 0x800C, label: "手柄 RB" },
    { value: 0x800D, label: "手柄 LT" },
    { value: 0x800E, label: "手柄 RT" },
    { value: 0x8000, label: "十字 ↑" },
    { value: 0x8001, label: "十字 ↓" },
    { value: 0x8002, label: "十字 ←" },
    { value: 0x8003, label: "十字 →" },
    { value: 0x8004, label: "Start" },
    { value: 0x8005, label: "Select" }
  ];

  const GPD_BACK_KEYBOARD_OPTIONS = [
    { value: 0x0000, label: "恢复原厂 / 清空背键 (NC)" },
    { value: 0x002C, label: "Space 跳跃" },
    { value: 0x00E1, label: "Shift 冲刺" },
    { value: 0x00E0, label: "Ctrl 下蹲" },
    { value: 0x0008, label: "E 互动" },
    { value: 0x0009, label: "F 互动" },
    { value: 0x0015, label: "R 换弹" },
    { value: 0x002B, label: "Tab" },
    { value: 0x0029, label: "Esc" },
    { value: 0x0068, label: "F13 (呼出侧栏)" },
    { value: 0x006D, label: "F18 (切换帧率窗 · 零冲突)" },
    { value: 0x006E, label: "F19 (超分菜单 · 零冲突)" },
    { value: 0x006F, label: "F20 (打开主界面 · 零冲突)" },
    { value: 0x006C, label: "F17 (体感触发 · 零冲突)" },
    { value: 0x0069, label: "F14 (帧率窗 · 旧)" },
    { value: 0x006A, label: "F15 (超分 · 旧)" },
    { value: 0x006B, label: "F16 (打开主界面)" },
    { value: 0x0049, label: "Insert (超分菜单)" }
  ];

  const GPD_FULL_KEYBOARD_GROUPS = (() => {
    const letters = [];
    for (let i = 0; i < 26; i++) {
      letters.push({ value: 0x0004 + i, label: String.fromCharCode(65 + i) });
    }
    const numbers = [];
    for (let i = 1; i <= 9; i++) {
      numbers.push({ value: 0x001E + (i - 1), label: String(i) });
    }
    numbers.push({ value: 0x0027, label: "0" });
    numbers.push({ value: 0x002D, label: "-" }, { value: 0x002E, label: "=" }, { value: 0x0035, label: "`" });

    const fnKeys = [];
    for (let i = 1; i <= 12; i++) {
      fnKeys.push({ value: 0x003A + (i - 1), label: `F${i}` });
    }
    fnKeys.push(
      { value: 0x0068, label: "F13 侧栏", special: true },
      { value: 0x006D, label: "F18 帧率窗", special: true },
      { value: 0x006E, label: "F19 超分", special: true },
      { value: 0x006F, label: "F20 主界面", special: true },
      { value: 0x006C, label: "F17 体感", special: true },
      { value: 0x0069, label: "F14" },
      { value: 0x006A, label: "F15" },
      { value: 0x006B, label: "F16" }
    );

    const modifiers = [
      { value: 0x00E0, label: "LCtrl" },
      { value: 0x00E1, label: "LShift" },
      { value: 0x00E2, label: "LAlt" },
      { value: 0x00E3, label: "LWin" },
      { value: 0x00E4, label: "RCtrl" },
      { value: 0x00E5, label: "RShift" },
      { value: 0x00E6, label: "RAlt" },
      { value: 0x00E7, label: "RWin" }
    ];

    const controls = [
      { value: 0x0029, label: "Esc" },
      { value: 0x002B, label: "Tab" },
      { value: 0x002C, label: "Space" },
      { value: 0x0028, label: "Enter" },
      { value: 0x002A, label: "Backspace" },
      { value: 0x0049, label: "Insert" },
      { value: 0x004C, label: "Delete" },
      { value: 0x004A, label: "Home" },
      { value: 0x004D, label: "End" },
      { value: 0x004B, label: "PgUp" },
      { value: 0x004E, label: "PgDn" },
      { value: 0x0046, label: "PrtSc" },
      { value: 0x0052, label: "↑" },
      { value: 0x0051, label: "↓" },
      { value: 0x0050, label: "←" },
      { value: 0x004F, label: "→" }
    ];

    return [
      { title: "字母键 (A–Z)", keys: letters },
      { title: "数字与符号", keys: numbers },
      { title: "功能键 (F1–F20 · 零冲突)", keys: fnKeys },
      { title: "修饰键", keys: modifiers },
      { title: "控制与方向键", keys: controls }
    ];
  })();

  const CODE_TO_HID_MAP = (() => {
    const m = {
      ControlLeft: 0x00E0, ShiftLeft: 0x00E1, AltLeft: 0x00E2, MetaLeft: 0x00E3,
      ControlRight: 0x00E4, ShiftRight: 0x00E5, AltRight: 0x00E6, MetaRight: 0x00E7,
      Enter: 0x0028, Escape: 0x0029, Backspace: 0x002A, Tab: 0x002B, Space: 0x002C,
      Insert: 0x0049, Home: 0x004A, PageUp: 0x004B, Delete: 0x004C, End: 0x004D, PageDown: 0x004E,
      ArrowRight: 0x004F, ArrowLeft: 0x0050, ArrowDown: 0x0051, ArrowUp: 0x0052
    };
    for (let i = 0; i < 26; i++) {
      m[`Key${String.fromCharCode(65 + i)}`] = 0x0004 + i;
    }
    for (let i = 1; i <= 9; i++) {
      m[`Digit${i}`] = 0x001E + (i - 1);
    }
    m.Digit0 = 0x0027;
    for (let i = 1; i <= 12; i++) {
      m[`F${i}`] = 0x003A + (i - 1);
    }
    m.F13 = 0x0068;
    m.F14 = 0x0069;
    m.F15 = 0x006A;
    m.F16 = 0x006B;
    m.F17 = 0x006C;
    m.F18 = 0x006D;
    m.F19 = 0x006E;
    m.F20 = 0x006F;
    return m;
  })();

  const SHORT_HID_LABELS = (() => {
    const map = new Map([
      [0x8000, "↑"], [0x8001, "↓"], [0x8002, "←"], [0x8003, "→"],
      [0x8004, "Start"], [0x8005, "Select"], [0x8006, "Guide"],
      [0x8007, "A"], [0x8008, "B"], [0x8009, "X"], [0x800A, "Y"],
      [0x800B, "LB"], [0x800C, "RB"], [0x800D, "LT"], [0x800E, "RT"],
      [0x800F, "L3"], [0x8010, "R3"],
      [0x0028, "Enter"], [0x0029, "Esc"], [0x002A, "Backspace"], [0x002B, "Tab"], [0x002C, "Space"],
      [0x0049, "Insert"], [0x004A, "Home"], [0x004B, "PgUp"], [0x004C, "Del"], [0x004D, "End"], [0x004E, "PgDn"],
      [0x004F, "→"], [0x0050, "←"], [0x0051, "↓"], [0x0052, "↑"],
      [0x00E0, "Ctrl"], [0x00E1, "Shift"], [0x00E2, "Alt"], [0x00E3, "Win"],
      [0x00E4, "RCtrl"], [0x00E5, "RShift"], [0x00E6, "RAlt"], [0x00E7, "RWin"],
      [0x0068, "F13"], [0x0069, "F14"], [0x006A, "F15"], [0x006B, "F16"], [0x006C, "F17"],
      [0x006D, "F18"], [0x006E, "F19"], [0x006F, "F20"]
    ]);
    for (let i = 0; i < 26; i++) map.set(0x0004 + i, String.fromCharCode(65 + i));
    for (let i = 1; i <= 9; i++) map.set(0x001E + (i - 1), String(i));
    map.set(0x0027, "0");
    for (let i = 1; i <= 12; i++) map.set(0x003A + (i - 1), `F${i}`);
    return map;
  })();

  function resolveShortHidLabel(code) {
    if (SHORT_HID_LABELS.has(code)) return SHORT_HID_LABELS.get(code);
    return `0x${Number(code || 0).toString(16).toUpperCase().padStart(4, "0")}`;
  }

  function resolveBackKeyLabel(code) {
    if (typeof code !== "number" || code < 0) return "保持现有多步宏";
    if (code === 0) return "未映射 (NC)";
    const match = GPD_BACK_GAMEPAD_OPTIONS.find((o) => o.value === code) ||
      GPD_BACK_KEYBOARD_OPTIONS.find((o) => o.value === code);
    if (match) return match.label;
    if (SHORT_HID_LABELS.has(code)) return SHORT_HID_LABELS.get(code);
    return `HID 0x${code.toString(16).toUpperCase().padStart(4, "0")}`;
  }

  function normalizeComboCodesList(codes) {
    const list = [];
    (codes || []).forEach((c) => {
      const n = Number(c);
      if (Number.isFinite(n) && n > 0 && !list.includes(n) && list.length < 4) {
        list.push(n);
      }
    });
    const mods = list.filter((c) => c >= 0x00E0 && c <= 0x00E7);
    const others = list.filter((c) => c < 0x00E0 || c > 0x00E7);
    return [...mods, ...others];
  }

  function resolveBackSlotLabel(singleCode, comboCodes) {
    if (Array.isArray(comboCodes) && comboCodes.length >= 2) {
      return comboCodes.map(resolveShortHidLabel).join(" + ");
    }
    if (Array.isArray(comboCodes) && comboCodes.length === 1) {
      return resolveBackKeyLabel(comboCodes[0]);
    }
    return resolveBackKeyLabel(singleCode);
  }

  const UI_THEMES = [
    { id: "aurora", shortLabel: "极光", label: "极光深色", desc: "冰蓝青绿沉浸暗色 · OLED 掌机护眼稳重" },
    { id: "frost", shortLabel: "凝霜", label: "凝霜浅色", desc: "陶瓷云母白昼质感 · 室内强光清晰高对比" },
    { id: "liquid-dark", shortLabel: "暗透", label: "液态暗玻璃", desc: "iOS 液态光学暗玻璃 · Win11 实时穿透毛玻璃" },
    { id: "liquid-light", shortLabel: "冰透", label: "液态冰晶", desc: "iOS 液态高透冰晶 · 镜面折光与实时穿透毛玻璃" }
  ];

  function normalizeUiTheme(raw) {
    const v = String(raw || "aurora").trim().toLowerCase();
    if (v === "frost") return "frost";
    if (v === "liquid-dark" || v === "liquid" || v === "glass" || v === "glass-dark") return "liquid-dark";
    if (v === "liquid-light" || v === "glass-light") return "liquid-light";
    return "aurora";
  }

  function isLightTheme(raw) {
    const n = normalizeUiTheme(raw);
    return n === "frost" || n === "liquid-light";
  }

  function isGlassTheme(raw) {
    const n = normalizeUiTheme(raw);
    return n === "liquid-dark" || n === "liquid-light";
  }

  const UI_LAYOUTS = [
    { id: "bento", shortLabel: "磁贴", label: "掌机大磁贴风", desc: "一屏零滚动 · 大触控胶囊滑条与情景磁贴" },
    { id: "cockpit", shortLabel: "仪表盘", label: "桌面仪表盘风", desc: "顶部实时遥测带 · 三栏高密度参数矩阵" }
  ];

  const UI_LANGUAGES = [
    { id: "auto", label: "跟随系统", desc: "按 Windows 系统语言自动选择", noI18nLabel: false },
    { id: "zh-CN", label: "简体中文", desc: "固定显示简体中文界面", noI18nLabel: true },
    { id: "en-US", label: "English", desc: "Display interface in English", noI18nLabel: true }
  ];

  function tr(text) {
    return window.HD_I18N ? window.HD_I18N.tr(text) : String(text ?? "");
  }

  function localizeSubtree(el, options) {
    if (el && window.HD_I18N) {
      window.HD_I18N.localizeElement(el, options);
    }
  }

  function syncLanguageDom(pref, sysLang) {
    if (!window.HD_I18N) return "zh-CN";
    return window.HD_I18N.setLanguage(
      pref !== undefined ? pref : (state.snapshot?.settings?.uiLanguage || "auto"),
      sysLang !== undefined ? sysLang : state.snapshot?.systemLanguage
    );
  }

  function resolveTdpSceneLabel(w) {
    if (w <= 12) return "长续航";
    if (w <= 20) return "省电模式";
    if (w <= 30) return "均衡模式";
    if (w <= 50) return "性能模式";
    if (w <= 75) return "满血模式";
    return "极速释放";
  }

  function getHwProfile() {
    return state.snapshot?.hardwareProfile || {};
  }

  function getExperienceModeKey() {
    return getHwProfile().experienceModeKey || "full";
  }

  function isDesktopCompanionMode() {
    return getExperienceModeKey() === "desktop";
  }

  function canManageTdpAndFan() {
    return getHwProfile().shouldManageTdpAndFan !== false;
  }

  function getDisplayModel() {
    return getHwProfile().displayModel || "GPD WIN 5";
  }

  function getShortGpuName() {
    return getHwProfile().shortGpuName || "8060S";
  }

  function getRealGpuLabel() {
    return getHwProfile().shortGpuName || getHwProfile().gpuTierLabel || "8060S";
  }

  function getRealCpuLabel() {
    return getHwProfile().shortCpuName || "";
  }

  function getRealRamLabel() {
    return getHwProfile().ramSummary || "";
  }

  function formatCompactTempPair(sys, manageHw) {
    if (manageHw || (sys?.cpuTempC || 0) > 0) {
      return `C${sys?.cpuTempC || "--"}°/G${sys?.gpuTempC || "--"}°`;
    }
    return `G${sys?.gpuTempC || "--"}°`;
  }

  function formatSpacedTempPair(sys, manageHw) {
    if (manageHw || (sys?.cpuTempC || 0) > 0) {
      return `C ${sys?.cpuTempC || "--"}° · G ${sys?.gpuTempC || "--"}°`;
    }
    return `GPU ${sys?.gpuTempC || "--"}°C`;
  }

  function formatCpuClockSub(sys) {
    const cpuLabel = getRealCpuLabel() || sys?.cpuName || "CPU";
    return sys?.cpuClockMhz > 0 ? `${sys.cpuClockMhz} MHz · ${cpuLabel}` : cpuLabel;
  }

  function resolvePowerCeiling(arr) {
    const peak = Array.isArray(arr) && arr.length ? Math.max(...arr.map((v) => Number(v) || 0)) : 0;
    return Math.max(120, Math.ceil(Math.max(peak * 1.15, 100) / 50) * 50);
  }

  function supportsGpdBackKeysUi(gpd) {
    const hp = getHwProfile();
    if (hp.experienceModeKey === "desktop") return false;
    return !!(gpd && gpd.connected) || hp.supportsGpdBackKeys !== false;
  }

  function syncExperienceModeDom() {
    const hp = getHwProfile();
    const expKey = hp.experienceModeKey || "full";
    document.body.dataset.experienceMode = expKey;

    const modeChip = document.getElementById("topModeChip");
    if (modeChip) {
      modeChip.classList.remove("is-desktop", "is-coexist", "is-full");
      modeChip.classList.add(`is-${expKey}`);
      modeChip.textContent = tr(expKey === "desktop" ? "🖥️ 桌面模式" : (expKey === "coexist" ? "🎮 通用掌机" : "⚡ GPD 专享"));
    }

    const devEl = document.getElementById("deviceTag");
    if (devEl) {
      if (expKey === "desktop") {
        const vramTag = hp.dedicatedVramMb > 0 ? ` ${Math.round(hp.dedicatedVramMb / 1024)}GB` : "";
        const cpuTag = hp.shortCpuName ? ` · ${hp.shortCpuName}` : "";
        devEl.textContent = tr(`${getRealGpuLabel()}${vramTag}${cpuTag}`);
        devEl.title = hp.desktopSpecSummary || hp.gpuName || "";
      } else if (expKey === "coexist") {
        devEl.textContent = tr(`${getDisplayModel()} · 通用掌机模式`);
        devEl.title = hp.gpuName || "";
      } else {
        devEl.textContent = hp.headerSubtitle || `${getDisplayModel()} · ${getShortGpuName()}`;
        devEl.title = hp.gpuName || "";
      }
    }

    const navHome = document.querySelector('.tab-btn[data-nav="handheld"]');
    if (navHome) {
      navHome.textContent = tr(expKey === "desktop" ? "桌面工作台" : (expKey === "coexist" ? "掌机主页" : "快捷总控"));
    }
    const navOpti = document.querySelector('.tab-btn[data-nav="opti"]');
    if (navOpti) {
      navOpti.textContent = tr("游戏与超分");
    }
    const navMon = document.querySelector('.tab-btn[data-nav="monitor"]');
    if (navMon) {
      navMon.textContent = tr(expKey === "full" ? "硬件与监控" : "性能监控");
    }

    // Hide handheld LB/RB bumper prompts in Desktop Companion mode when no gamepad is attached
    const hasGamepad = (state.snapshot?.connectedControllers || 0) > 0;
    const hideBumpers = expKey === "desktop" && !hasGamepad;
    document.querySelectorAll(".top-nav .bumper-cap, .qam-rail .qam-bumper").forEach((el) => {
      el.classList.toggle("hidden", hideBumpers);
    });
  }

  function isBiosAutoFanMode(hw) {
    const hp = getHwProfile();
    return !!hw?.serviceRunning && !hw?.ecReady && hp.supportsEcFan === false;
  }

  function stopLearnQamCountdown() {
    if (state.learnQamTimer) {
      clearInterval(state.learnQamTimer);
      state.learnQamTimer = null;
    }
    state.learningQamKey = false;
    state.learnQamSecLeft = 0;
  }

  const state = {
    tab: "handheld",
    optiSubTab: "tune",
    settingsSubTab: "gamepad",
    qamTab: "handheld",
    qamOptiSubView: "tune",
    libraryLayout: "posters",
    snapshot: null,
    activeGameId: null,
    selectedPresetId: "strix-halo-quality",
    _userModifiedConfig: false,
    _desktopInitialTabApplied: false,
    audioMixerOpen: false,
    audioSessions: [],
    audioSessionsLoading: false,
    _audioAutoFetched: false,
    config: { ...DEFAULT_CONFIG },
    advancedOpen: false,
    powerAdvancedOpen: false,
    fanNodesOpen: false,
    cpuAdvancedOpen: false,
    controlsAdvancedOpen: false,
    learningQamKey: false,
    learnQamSecLeft: 0,
    learnQamTimer: null,
    mirrorDropdownOpen: false,
    mirrorCustomOpen: false,
    mirrorCustomDraft: "",
    searchQuery: "",
    libraryFilter: "all",
    activePluginId: null,
    pluginReloadNonce: 0,
    pluginsSubTab: "installed",
    qamPluginSubTab: "enabled",
    pluginStoreData: null,
    pluginStoreLoading: false,
    pluginStoreSearch: "",
    pluginStoreCategory: "all",
    pluginCustomSourceDraft: "",
    pluginDirectUrlDraft: "",
    pluginMirrorDraft: null,
    pluginDownloadProgress: null,
    appUpdateChecking: false,
    appUpdateProgress: null,
    appUpdateIncludePrerelease: false,
    focusIndex: 0,
    lastInputModality: "pointer",
    isDraggingRange: false,
    activeSliderDrag: null,
    dragCooldownUntil: 0,
    pendingSnapshot: null,
    scrollPositions: {},
    lastScrollRouteKey: "",
    recordingTarget: null,
    progressBySlot: {},
    busy: false,
    killArmed: false,
    killArmTimer: null,
    gpdLoaded: false,
    gpdFetching: false,
    gpdSaving: false,
    menuKeyDiagRunning: false,
    menuKeyDiagSecLeft: 0,
    menuKeyDiagReport: null,
    gyroLive: null,
    gyroCalibrating: false,
    gyroRecordingTrigger: false,
    gyroPollTimer: null,
    gyroSaveTimer: null,
    lastSyncedGpdSig: "",
    gpdDraft: {
      l4Key: -1,
      r4Key: -1,
      l4Combo: [],
      r4Combo: [],
      rumble: 1,
      leftDeadzone: 0,
      rightDeadzone: 0
    },
    backModal: {
      open: false,
      slot: "l4",
      tab: "single",
      recordingActive: false,
      recordedCodes: [],
      comboCodes: []
    }
  };

  // ---------------- WebView2 JSON-RPC ----------------
  // Browser preview iframe bridge (only active when WebView2 host is absent)
  if ((!window.chrome || !window.chrome.webview) && window.parent && window.parent !== window) {
    const mockListeners = [];
    window.addEventListener("message", (ev) => {
      if (ev.data && ev.data.__halodeckMockReply) {
        mockListeners.forEach((fn) => fn({ data: ev.data.payload }));
      }
    });
    window.chrome = window.chrome || {};
    window.chrome.webview = {
      postMessage(msg) {
        window.parent.postMessage({ __halodeckMockRpc: true, payload: msg }, "*");
      },
      addEventListener(type, fn) {
        if (type === "message") mockListeners.push(fn);
      }
    };
  }

  let reqSeq = 0;
  const pendingRpc = new Map();

  function rpc(method, payload = {}) {
    return new Promise((resolve, reject) => {
      if (!window.chrome || !window.chrome.webview) {
        reject(new Error("WebView2 通道尚未就绪"));
        return;
      }
      const id = `r_${++reqSeq}`;
      pendingRpc.set(id, { resolve, reject });
      window.chrome.webview.postMessage({ id, method, payload });
    });
  }

  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener("message", (event) => {
      const msg = event.data;
      if (!msg) return;
      if (msg.type === "response" && msg.id && pendingRpc.has(msg.id)) {
        const { resolve, reject } = pendingRpc.get(msg.id);
        pendingRpc.delete(msg.id);
        if (msg.ok) resolve(msg.result);
        else reject(new Error(msg.error || "操作失败"));
      } else if (msg.type === "event") {
        handleHostEvent(msg.eventName, msg.data);
      }
    });
  }

  function handleHostEvent(name, data) {
    if (name === "stateChanged") {
      applySnapshot(data);
    } else if (name === "navigateConsoleTab" && data && !IS_QAM) {
      if (data.tab && CONSOLE_TABS.includes(data.tab)) {
        state.tab = data.tab;
        state.activePluginId = null;
        if (data.tab === "plugins" && data.subtab) {
          state.pluginsSubTab = data.subtab;
        } else if (data.tab === "controls" && data.subtab && SETTINGS_SUB_TABS.includes(data.subtab)) {
          state.settingsSubTab = data.subtab;
        }
        state.focusIndex = 0;
        render();
        if (state.tab === "plugins" && state.pluginsSubTab === "store" && !state.pluginStoreData) {
          ensurePluginStoreLoaded(false);
        }
      }
    } else if (name === "navigateQamTab" && data && IS_QAM) {
      if (data.tab && QAM_TABS.includes(data.tab)) {
        state.qamTab = data.tab;
        state.activePluginId = null;
        state.qamOptiSubView = "tune";
        state.focusIndex = 0;
        render();
      }
    } else if (name === "powerSettingsPatched" && data) {
      if (state.snapshot?.settings) {
        if (typeof data.currentTdpWatts === "number") state.snapshot.settings.currentTdpWatts = data.currentTdpWatts;
        if (typeof data.flatPowerLock === "boolean") state.snapshot.settings.flatPowerLock = data.flatPowerLock;
        if (typeof data.unlockThreeStagePower === "boolean") state.snapshot.settings.unlockThreeStagePower = data.unlockThreeStagePower;
        if (typeof data.slowPptWatts === "number") state.snapshot.settings.slowPptWatts = data.slowPptWatts;
        if (typeof data.fastPptWatts === "number") state.snapshot.settings.fastPptWatts = data.fastPptWatts;
      }
      if (state.snapshot?.systemControl?.hardwareService) {
        const hw = state.snapshot.systemControl.hardwareService;
        if (typeof data.appliedTdpWatts === "number") {
          hw.appliedTdpWatts = data.appliedTdpWatts;
          hw.hwStapmLimitWatts = typeof data.hwStapmLimitWatts === "number" ? data.hwStapmLimitWatts : data.appliedTdpWatts;
        }
        if (typeof data.appliedSlowWatts === "number") {
          hw.appliedSlowWatts = data.appliedSlowWatts;
          hw.hwSlowLimitWatts = typeof data.hwSlowLimitWatts === "number" ? data.hwSlowLimitWatts : data.appliedSlowWatts;
        }
        if (typeof data.appliedFastWatts === "number") {
          hw.appliedFastWatts = data.appliedFastWatts;
          hw.hwFastLimitWatts = typeof data.hwFastLimitWatts === "number" ? data.hwFastLimitWatts : data.appliedFastWatts;
        }
      }
      if (state.activeSliderDrag !== "tdp" && typeof data.currentTdpWatts === "number") {
        updateTdpUiImmediate(data.currentTdpWatts);
      }
    } else if (name === "controlValuePatched" && data) {
      if (state.snapshot?.systemControl) {
        const sys = state.snapshot.systemControl;
        if (typeof data.brightnessPercent === "number") sys.brightnessPercent = data.brightnessPercent;
        if (typeof data.volumePercent === "number") sys.volumePercent = data.volumePercent;
        if (typeof data.isMuted === "boolean") sys.isMuted = data.isMuted;
        if (typeof data.systemDrawWatts === "number") sys.systemDrawWatts = data.systemDrawWatts;
        if (data.estimatedStandbyMinutes !== undefined) sys.estimatedStandbyMinutes = data.estimatedStandbyMinutes;
        if (data.estimatedChargerWatts !== undefined) sys.estimatedChargerWatts = data.estimatedChargerWatts;
        if (typeof data.batteryEtaMinutes === "number") sys.batteryEtaMinutes = data.batteryEtaMinutes;
      }
      if (data.kind === "brightness" && state.activeSliderDrag !== "bright") {
        updateBrightnessUiImmediate(data.brightnessPercent);
        if (state.snapshot?.systemControl) patchLiveTelemetryDom(state.snapshot.systemControl);
      } else if (data.kind === "volume" && state.activeSliderDrag !== "vol") {
        updateVolumeUiImmediate(data.volumePercent, data.isMuted);
      }
    } else if (name === "backButtonGamepadRecorded" && Array.isArray(data?.codes)) {
      if (state.backModal.open && state.backModal.tab === "record" && data.codes.length > 0) {
        state.backModal.recordedCodes = normalizeComboCodesList(data.codes);
        state.backModal.recordingActive = false;
        if (typeof window.__hoRefreshBackModal === "function") window.__hoRefreshBackModal();
      }
    } else if (name === "componentProgress" && data?.slot) {
      state.progressBySlot[data.slot] = data.percent;
      if ((state.tab === "opti" && state.optiSubTab === "components") || (state.tab === "controls" && state.settingsSubTab === "components")) render();
    } else if (name === "gamepadStatus") {
      const count = typeof data?.connectedCount === "number" ? data.connectedCount : data?.connected;
      if (typeof count === "number") updateControllerChip(count);
    } else if (name === "gamepadComboRecorded" && Array.isArray(data?.buttons)) {
      finishGamepadComboRecord(data.buttons);
    } else if (name === "gyroTriggerRecorded" && data) {
      state.gyroRecordingTrigger = false;
      if (!data.cancelled && data.activation) {
        rpc("updateGyroSettings", { activation: data.activation }).then((res) => {
          if (res?.gyro && state.snapshot?.settings) state.snapshot.settings.gyro = res.gyro;
          if (res?.gyroStatus && state.snapshot) state.snapshot.gyroStatus = res.gyroStatus;
          showToast(`已绑定体感触发键：${data.label || data.activation}`, "success");
          render();
        }).catch((err) => {
          showToast(err.message || "绑定触发键失败", "error");
          render();
        });
      } else {
        showToast("已取消体感触发键录制", "info");
        render();
      }
    } else if (name === "qamKeyLearned" && data) {
      if (data.rejected) {
        showToast(data.reason || "该按键暂不可单独绑定，请换用功能键或组合键", "warn");
        return;
      }
      stopLearnQamCountdown();
      if (data.learned && data.displayText) {
        if (state.snapshot?.settings) {
          state.snapshot.settings.qamHotkey = {
            modifiers: data.modifiers || 0,
            virtualKey: data.virtualKey || 0,
            displayText: data.displayText
          };
        }
        showToast(`已绑定本机侧栏快捷键：${data.displayText}`, "success");
      } else if (data.timedOut) {
        showToast("学习快捷键超时（6 秒内未检测到有效按键）", "info");
      } else {
        showToast("已取消侧栏快捷键学习", "info");
      }
      render();
    } else if (name === "gamepadAction" && data?.action) {
      const expectedTarget = IS_QAM ? "qam" : "console";
      if (!data.target || data.target === expectedTarget) {
        handleGamepadAction(data.action);
      }
    } else if (name === "systemTelemetry" && data) {
      if (state.snapshot) state.snapshot.systemControl = data;
      patchLiveTelemetryDom(data);
    } else if (name === "pluginEvent" && data?.pluginId) {
      forwardEventToPluginFrame(data.pluginId, data.eventName || "message", data.data);
    } else if (name === "pluginThemeUpdated") {
      if (state.snapshot) state.snapshot.activePluginTheme = data?.variables && Object.keys(data.variables).length ? data : null;
      applyPluginThemeOverride(state.snapshot?.activePluginTheme);
      pushThemeToActivePluginFrame();
    } else if (name === "pluginDownloadProgress" && data) {
      state.pluginDownloadProgress = data.status === "done" ? null : { label: data.label || "正在下载插件...", percent: data.percent || 0 };
      const bar = document.getElementById("pluginDlProgressBanner");
      if (bar) {
        if (data.status === "done") {
          bar.classList.add("hidden");
        } else {
          bar.classList.remove("hidden");
          bar.textContent = `正在下载：${data.label || "插件"} · ${Math.round(data.percent || 0)}%`;
        }
      }
    } else if (name === "appUpdateProgress" && data) {
      state.appUpdateProgress = data.status === "idle" ? null : { version: data.version || "", percent: data.percent || 0, status: data.status || "downloading" };
      syncTopAppVersionChip();
      const btn = document.getElementById("btnApplyAppUpdate");
      const modalBtn = document.getElementById("btnModalApplyAppUpdate");
      const modalProg = document.getElementById("appUpdateModalProg");
      if (data.status === "idle") {
        if (state.snapshot?.latestUpdate && typeof data.cachedPartialBytes === "number") {
          state.snapshot.latestUpdate.cachedPartialBytes = data.cachedPartialBytes;
        }
        const upd = state.snapshot?.latestUpdate;
        const latestVer = upd?.latestVersion;
        const cachedMb = upd?.cachedPartialBytes > 0 ? (upd.cachedPartialBytes / 1048576).toFixed(1) : null;
        if (btn) {
          btn.textContent = latestVer
            ? (cachedMb ? `继续更新 v${latestVer} (已缓存 ${cachedMb} MB)` : `一键更新 v${latestVer}`)
            : "一键更新";
          btn.disabled = false;
        }
        if (modalBtn) {
          modalBtn.textContent = latestVer
            ? (cachedMb ? `继续下载并更新 v${latestVer} (已缓存 ${cachedMb} MB)` : `一键下载并更新 v${latestVer}`)
            : "一键更新";
          modalBtn.disabled = false;
        }
        if (modalProg) {
          modalProg.classList.add("hidden");
        }
      } else {
        const text = data.status === "applying"
          ? "校验通过，正在重启更新..."
          : `下载中 ${Math.round(data.percent || 0)}%`;
        if (btn) {
          btn.textContent = text;
          btn.disabled = true;
        }
        if (modalBtn) {
          modalBtn.textContent = text;
          modalBtn.disabled = true;
        }
        if (modalProg) {
          modalProg.classList.remove("hidden");
          modalProg.textContent = text;
        }
      }
    } else if (name === "toast" && data?.message) {
      showToast(data.message, data.kind || "info");
    }
  }

  // ---------------- Formatters & Live Telemetry ----------------
  function syncTopAppVersionChip() {
    if (IS_QAM) return;
    const topVerBtn = document.getElementById("btnTopAppVersion");
    if (!topVerBtn) return;
    const curVer = state.snapshot?.appVersion || "0.6.3";
    const upd = state.snapshot?.latestUpdate;
    const hasUpd = !!(upd && upd.hasUpdate);
    const prog = state.appUpdateProgress;
    if (prog) {
      topVerBtn.classList.add("has-update");
      const targetVer = prog.version || upd?.latestVersion || "";
      if (prog.status === "applying") {
        topVerBtn.textContent = "更新中…";
        topVerBtn.title = `正在校验并重启应用${targetVer ? ` v${targetVer}` : ""}，点击前往「设置 → 更新与诊断」`;
      } else {
        const pct = Math.max(0, Math.min(100, Math.round(prog.percent || 0)));
        topVerBtn.textContent = `↓ ${pct}%`;
        topVerBtn.title = `正在后台下载${targetVer ? ` v${targetVer}` : "更新"}（${pct}%），下载期间可自由切换页面，点击返回「设置 → 更新与诊断」`;
      }
      return;
    }
    topVerBtn.classList.toggle("has-update", hasUpd);
    topVerBtn.textContent = hasUpd ? `↑ v${upd.latestVersion}` : `v${curVer}`;
    topVerBtn.title = hasUpd
      ? `发现新版本 v${upd.latestVersion}，点击前往「设置 → 更新与诊断」`
      : `当前版本 v${curVer}，点击前往「设置 → 更新与诊断」`;
    localizeSubtree(topVerBtn, { cacheOriginal: true });
  }

  function formatRefreshTag(sys) {
    if (!sys) return "--Hz";
    if (sys.isDynamicRefreshRate) {
      const baseHz = sys.baseRefreshRateHz || Math.round((sys.refreshRateHz || 120) / 2);
      return `动态 ${baseHz}–${sys.refreshRateHz || 120}Hz`;
    }
    return `${sys.refreshRateHz || "--"}Hz`;
  }

  function buildRefreshOptions(sys, forQam = false) {
    const raw = (sys?.supportedRefreshRates && sys.supportedRefreshRates.length)
      ? sys.supportedRefreshRates
      : [60, 120];
    let chosen = raw;
    if (forQam && raw.length > 5) {
      const activeHz = Number(sys?.refreshRateHz) || 0;
      const picked = new Set();
      [60, 120, 144, activeHz, raw[raw.length - 1]].forEach((h) => {
        if (h > 0 && raw.includes(h)) picked.add(h);
      });
      for (const h of raw) {
        if (picked.size >= 5) break;
        picked.add(h);
      }
      chosen = Array.from(picked).sort((a, b) => a - b);
    }
    const baseRates = chosen.map((h) => ({ value: String(h), label: `${h}Hz` }));
    if (sys?.dynamicRefreshSupported || sys?.isDynamicRefreshRate) {
      return [...baseRates, { value: "drr", label: "动态" }];
    }
    return baseRates;
  }

  function buildGamePerfRefreshOptions(sys, compact = false) {
    const raw = (sys?.supportedRefreshRates && sys.supportedRefreshRates.length)
      ? sys.supportedRefreshRates
      : [60, 120];
    const maxHz = raw[raw.length - 1] || 120;
    const opts = [{ value: "0", label: "跟随全局" }];
    if (raw.includes(60) || maxHz < 120) opts.push({ value: "60", label: "60Hz" });
    if (raw.includes(120) || maxHz === 120) opts.push({ value: "120", label: "120Hz" });
    if (maxHz > 120 && !compact) {
      opts.push({ value: String(maxHz), label: `${maxHz}Hz` });
    } else if (maxHz > 120 && compact && !opts.some((o) => o.value === "120")) {
      opts.push({ value: String(maxHz), label: `${maxHz}Hz` });
    } else if (maxHz > 120 && compact) {
      opts.push({ value: String(maxHz), label: `${maxHz}Hz` });
    }
    opts.push({ value: "-1", label: "动态" });
    return opts;
  }

  function computeVrrFpsCap(hz) {
    const n = Math.round(Number(hz) || 0);
    if (n < 50) return 0;
    return Math.max(40, n - Math.max(3, Math.round(n * 0.03)));
  }

  function getMonitorRefreshProfile(sys) {
    const supported = Array.isArray(sys?.supportedRefreshRates)
      ? sys.supportedRefreshRates.map((h) => Number(h) || 0).filter((h) => h >= 40)
      : [];
    const activeHz = Math.max(60, Number(sys?.refreshRateHz) || (supported.length ? supported[supported.length - 1] : 60));
    const maxHz = Math.max(activeHz, Number(sys?.maxMonitorRefreshRateHz) || 0, ...(supported.length ? supported : [activeHz]));
    const vrrCap = computeVrrFpsCap(activeHz);
    const maxVrrCap = computeVrrFpsCap(maxHz);
    const name = (sys?.primaryMonitorName || "").trim();
    return { name, activeHz, maxHz, vrrCap, maxVrrCap };
  }

  function buildRtssCapPresets(sys, expanded = false) {
    const { activeHz, vrrCap } = getMonitorRefreshProfile(sys);
    let raw;
    if (activeHz >= 200) {
      raw = expanded ? [0, 60, 90, 120, 180, vrrCap] : [0, 60, 120, 180, vrrCap];
    } else if (activeHz >= 135) {
      raw = expanded ? [0, 45, 60, 90, 120, vrrCap] : [0, 60, 90, 120, vrrCap];
    } else if (activeHz >= 100) {
      raw = expanded ? [0, 40, 45, 60, 90, vrrCap] : [0, 40, 60, 90, vrrCap];
    } else {
      raw = expanded ? [0, 30, 40, 45, 50, vrrCap || 60] : [0, 30, 40, 50, vrrCap || 60];
    }
    const seen = new Set();
    return raw.filter((v) => {
      if (v < 0 || seen.has(v)) return false;
      seen.add(v);
      return true;
    });
  }

  function buildOptiFpsLimitOptions(sys, compact = false) {
    const { activeHz, vrrCap } = getMonitorRefreshProfile(sys);
    const vals = activeHz >= 200
      ? [60, 120, 180, vrrCap]
      : (activeHz >= 135 ? [60, 120, vrrCap] : (activeHz >= 100 ? [60, 90, vrrCap] : [45, vrrCap || 60]));
    const uniq = Array.from(new Set(vals.filter((v) => v > 0))).sort((a, b) => a - b);
    return [
      { value: "0", label: compact ? "不限" : "不限帧" },
      ...uniq.map((v) => ({
        value: String(v),
        label: v === vrrCap ? (compact ? `${v}` : `${v} (VRR)`) : (compact ? `${v}` : `${v} 帧`)
      }))
    ];
  }

  function buildDmfgTargetOptions(sys, compact = false) {
    const { activeHz, vrrCap } = getMonitorRefreshProfile(sys);
    const vals = activeHz >= 135 ? [60, 120, vrrCap] : [60, 90, vrrCap || 120];
    const uniq = Array.from(new Set(vals.filter((v) => v > 0))).sort((a, b) => a - b);
    return [
      { value: "0", label: compact ? "DMFG 自动" : "自动贴合" },
      ...uniq.map((v) => ({ value: String(v), label: String(v) }))
    ];
  }

  function formatFgInputBadge(mode) {
    const m = (mode || "auto").toLowerCase();
    if (m === "dlssg") return "DLSS-G";
    if (m === "upscaler") return "通用光流";
    return "智能自动";
  }

  function formatStandbyEta(sys) {
    if (!sys?.hasBattery) return "无电池";
    const mins = (typeof sys.estimatedStandbyMinutes === "number" && sys.estimatedStandbyMinutes > 0)
      ? sys.estimatedStandbyMinutes
      : (sys.batteryEtaMinutes > 0 ? sys.batteryEtaMinutes : 0);
    if (!mins) return "计算中...";
    const h = Math.floor(mins / 60);
    const m = mins % 60;
    return h > 0 ? `${h}h ${String(m).padStart(2, "0")}m` : `${m} 分钟`;
  }

  function computePowerFlowUi(sys, curTdp = 45) {
    if (!sys) {
      return {
        sysDrawNow: 0,
        modeText: "读取中",
        modeClass: "",
        sysVal: "-- W",
        sysSub: "读取电源传感器...",
        batVal: "--%",
        batSub: "--",
        batWarn: false,
        etaVal: "--",
        etaSub: "正在采样",
        badge: "--%",
        kpiBatSub: "整机功耗读取中"
      };
    }

    const apuPowerText = sys.apuPowerWatts != null ? `${sys.apuPowerWatts.toFixed(1)} W` : `目标 ${curTdp}W`;
    const fallbackApu = sys.apuPowerWatts != null ? Math.max(1.5, sys.apuPowerWatts) : 0;
    const sysDrawNow = typeof sys.systemDrawWatts === "number" && sys.systemDrawWatts > 0
      ? sys.systemDrawWatts
      : (fallbackApu > 0 ? fallbackApu * 1.18 + 3.4 + 5.2 * Math.max(0, Math.min(1, (fallbackApu - 9) / 14)) : 0);
    const sysValExact = sysDrawNow > 0 ? `${sysDrawNow.toFixed(1)} W` : "-- W";
    const sysValEst = sysDrawNow > 0 ? `≈${sysDrawNow.toFixed(1)} W` : "-- W";

    const mode = sys.powerRuntimeMode || (
      !sys.hasBattery
        ? "no_battery"
        : (sys.isAcOnline
          ? (sys.isBatteryDischarging && (sys.batteryDischargeWatts > 0.35 || sys.batteryPowerWatts > 0.35)
            ? "ac_discharging"
            : (sys.isCharging ? "charging" : "ac_sustained"))
          : "battery")
    );

    if (mode === "no_battery") {
      return {
        apuPowerText,
        sysDrawNow,
        modeText: "AC 直连 (无电池)",
        modeClass: "live",
        sysVal: sysValEst,
        sysSub: "AC 直供估算整机功耗",
        batVal: "无电池",
        batSub: "外接供电直连",
        batWarn: false,
        etaVal: "持续供电",
        etaSub: "未安装电池组",
        badge: "AC 直连 (无电池)",
        kpiBatSub: `整机 ≈${sysDrawNow.toFixed(1)}W · AC 无电池直连`
      };
    }

    if (mode === "charging") {
      const chgW = Math.max(0, Number(sys.batteryPowerWatts || 0));
      const estIn = sys.estimatedChargerWatts ?? (sysDrawNow + chgW);
      const chgEta = sys.chargeEtaMinutes > 0 ? formatEta(sys.chargeEtaMinutes) : "";
      return {
        apuPowerText,
        sysDrawNow,
        modeText: "正在充电",
        modeClass: "live",
        sysVal: sysValEst,
        sysSub: `不含充电估算 · 充电器 ≈${estIn.toFixed(1)}W`,
        batVal: chgW > 0 ? `+${chgW.toFixed(1)} W` : `${sys.batteryPercent}%`,
        batSub: `${sys.batteryPercent}% · 净充入电池${chgEta ? ` (${chgEta})` : ""}`,
        batWarn: false,
        etaVal: "正在充电",
        etaSub: chgEta ? `供电充足 · ${chgEta}充满` : "充电功率 > 整机功耗 · 持续供电",
        badge: `${sys.batteryPercent}% 正在充电${chgW > 0.5 ? ` (+${chgW.toFixed(0)}W)` : ""}`,
        kpiBatSub: `整机 ≈${sysDrawNow.toFixed(1)}W · 充电器 ≈${estIn.toFixed(1)}W`
      };
    }

    if (mode === "ac_sustained") {
      return {
        apuPowerText,
        sysDrawNow,
        modeText: sys.isBypassPower ? "AC 旁路直供" : "AC 持续供电",
        modeClass: "live",
        sysVal: sysValEst,
        sysSub: sys.isBypassPower ? "AC 旁路估算整机功耗" : "AC 外接估算整机功耗",
        batVal: `${sys.batteryPercent}%`,
        batSub: `电池未放电 · ${(sys.batteryRemainingWh || 0).toFixed(1)} Wh`,
        batWarn: false,
        etaVal: "插电长续航",
        etaSub: sys.isBypassPower ? "充电器功率充足 · 零损耗旁路" : "充电器功率充足 · 持续供电不掉电",
        badge: `${sys.batteryPercent}% ${sys.isBypassPower ? "旁路持续供电" : "插电长续航"}`,
        kpiBatSub: `整机 ≈${sysDrawNow.toFixed(1)}W · 充电器 ≈${(sys.estimatedChargerWatts ?? sysDrawNow).toFixed(1)}W`
      };
    }

    if (mode === "ac_discharging") {
      const disW = Number(sys.batteryDischargeWatts || 0);
      const hasRate = disW > 0.35;
      const estIn = hasRate ? (sys.estimatedChargerWatts ?? Math.max(0, sysDrawNow - disW)) : null;
      const eta = hasRate ? formatStandbyEta(sys) : "掉电中";
      const etaPart = hasRate && eta && eta !== "计算中..." ? ` · 续航${eta}` : "";
      return {
        apuPowerText,
        sysDrawNow,
        modeText: "供电不足 · 电池补电",
        modeClass: "warn",
        sysVal: sysValEst,
        sysSub: hasRate
          ? `充电器 ≈${estIn.toFixed(1)}W + 电池补电 ${disW.toFixed(1)}W`
          : "外接供电低于整机功耗 · 电池正在掉电",
        batVal: hasRate ? `-${disW.toFixed(1)} W` : "掉电中",
        batSub: `${sys.batteryPercent}% · 充电器低于整机功耗，正在掉电`,
        batWarn: true,
        etaVal: eta,
        etaSub: hasRate
          ? `充电器不足 · 按电池净放电 ${disW.toFixed(1)}W 计算`
          : "充电器功率不足 · 正在估算净放电速率",
        badge: hasRate
          ? `${sys.batteryPercent}% 补电-${disW.toFixed(1)}W${etaPart}`
          : `${sys.batteryPercent}% 供电不足掉电中`,
        kpiBatSub: hasRate
          ? `整机 ≈${sysDrawNow.toFixed(1)}W · 补电-${disW.toFixed(1)}W 续航${eta}`
          : `整机 ≈${sysDrawNow.toFixed(1)}W · 供电不足正在掉电`
      };
    }

    const disW = Number(sys.batteryDischargeWatts || sysDrawNow || 0);
    const batShownW = sys.batteryPowerWatts > 0 ? sys.batteryPowerWatts : disW;
    const eta = formatStandbyEta(sys);
    const etaPart = eta && eta !== "计算中..." ? ` · 续航${eta}` : "";
    return {
      apuPowerText,
      sysDrawNow,
      modeText: "便携电池供电",
      modeClass: "",
      sysVal: sysValExact,
      sysSub: "APU + 外围即时融合功耗",
      batVal: batShownW > 0 ? `-${batShownW.toFixed(1)} W` : `${sys.batteryPercent}%`,
      batSub: `${sys.batteryPercent}% · ${sys.voltageVolts > 0 ? `${sys.voltageVolts.toFixed(1)}V` : "离线放电"}`,
      batWarn: false,
      etaVal: eta,
      etaSub: `余电 ${(sys.batteryRemainingWh || 0).toFixed(1)} / ${(sys.batteryFullWh || 0).toFixed(1)} Wh`,
      badge: `${sys.batteryPercent}%${sysDrawNow > 0 ? ` -${sysDrawNow.toFixed(1)}W` : " 电池"}${etaPart}`,
      kpiBatSub: `整机 ${sysDrawNow.toFixed(1)}W · 预计续航 ${eta}`
    };
  }

  function formatPowerBadge(sys) {
    return computePowerFlowUi(sys, state.snapshot?.settings?.currentTdpWatts || 45).badge;
  }

  function formatResShort(resStr) {
    if (!resStr) return "1080p";
    if (resStr.startsWith("3840x")) return "4K";
    if (resStr.startsWith("3440x")) return "带鱼2K";
    if (resStr.startsWith("2560x")) return "2K";
    if (resStr.startsWith("1920x")) return "1080p";
    if (resStr.startsWith("1600x")) return "900p";
    if (resStr.startsWith("1280x")) return "720p";
    return resStr;
  }

  function buildResolutionOptions(sys, maxCount = 4) {
    const curRes = `${sys?.screenWidth || 1920}x${sys?.screenHeight || 1080}`;
    const raw = (sys?.supportedResolutions && sys.supportedResolutions.length)
      ? sys.supportedResolutions
      : ["2560x1440", "1920x1080", "1600x900", "1280x720"];
    const picked = raw.slice(0, maxCount);
    if (curRes && !picked.includes(curRes)) {
      if (picked.length >= maxCount) picked[picked.length - 1] = curRes;
      else picked.unshift(curRes);
    }
    return picked.map((r) => ({ value: r, label: formatResShort(r) }));
  }

  function formatEta(minutes) {
    if (!minutes || minutes <= 0) return "";
    const h = Math.floor(minutes / 60);
    const m = minutes % 60;
    return h > 0 ? `约 ${h}h ${m}m` : `约 ${m} 分钟`;
  }

  function normalizeFanModeUi(mode) {
    const m = String(mode || "auto").toLowerCase();
    if (m === "manual") return "manual";
    if (m === "curve" || m === "silent" || m === "balanced" || m === "turbo") return "curve";
    return "auto";
  }

  function formatFanModeLabel(mode) {
    switch (normalizeFanModeUi(mode)) {
      case "manual": return "直接百分比";
      case "curve": return "温度曲线";
      default: return "EC 自动";
    }
  }

  function getDefaultFanCurves() {
    return [
      {
        id: "low_rpm",
        name: "低噪温控 (30–80%)",
        points: [
          { tempC: 40, fanPercent: 30 },
          { tempC: 55, fanPercent: 38 },
          { tempC: 68, fanPercent: 52 },
          { tempC: 76, fanPercent: 68 },
          { tempC: 82, fanPercent: 85 }
        ]
      },
      {
        id: "linear_60",
        name: "标准线性 (35–92%)",
        points: [
          { tempC: 40, fanPercent: 35 },
          { tempC: 55, fanPercent: 48 },
          { tempC: 65, fanPercent: 62 },
          { tempC: 75, fanPercent: 78 },
          { tempC: 82, fanPercent: 92 }
        ]
      },
      {
        id: "max_cool",
        name: "低温优先 (45–100%)",
        points: [
          { tempC: 35, fanPercent: 45 },
          { tempC: 50, fanPercent: 60 },
          { tempC: 62, fanPercent: 78 },
          { tempC: 72, fanPercent: 92 },
          { tempC: 80, fanPercent: 100 }
        ]
      }
    ];
  }

  function getActiveFanCurve(settings) {
    const curves = (settings?.fanCurves && settings.fanCurves.length) ? settings.fanCurves : getDefaultFanCurves();
    const id = settings?.activeFanCurveId;
    return curves.find((c) => c.id === id) || curves[0];
  }

  function evaluateFanCurvePct(tempC, points) {
    const pts = (points && points.length ? [...points] : getDefaultFanCurves()[1].points)
      .slice()
      .sort((a, b) => a.tempC - b.tempC);
    const t = Math.max(0, Math.min(115, Number(tempC) || 48));
    let pct;
    if (t <= pts[0].tempC) pct = pts[0].fanPercent;
    else if (t >= pts[pts.length - 1].tempC) pct = pts[pts.length - 1].fanPercent;
    else {
      pct = pts[pts.length - 1].fanPercent;
      for (let i = 0; i < pts.length - 1; i++) {
        const p0 = pts[i];
        const p1 = pts[i + 1];
        if (t >= p0.tempC && t <= p1.tempC) {
          const ratio = p1.tempC === p0.tempC ? 1 : (t - p0.tempC) / (p1.tempC - p0.tempC);
          pct = Math.round(p0.fanPercent + (p1.fanPercent - p0.fanPercent) * ratio);
          break;
        }
      }
    }
    pct = Math.max(20, Math.min(100, pct));
    if (t >= 86) pct = 100;
    else if (t >= 82 && pct < 80) pct = 80;
    return pct;
  }

  function computeFanCurveSvgCoord(tempC, evalPct) {
    const W = 360;
    const H = 148;
    const padL = 32;
    const padR = 14;
    const padT = 14;
    const padB = 22;
    const iw = W - padL - padR;
    const ih = H - padT - padB;
    const minT = 30;
    const maxT = 95;
    const minF = 20;
    const maxF = 100;
    const x = padL + ((Math.max(minT, Math.min(maxT, Number(tempC) || 48)) - minT) / (maxT - minT)) * iw;
    const y = padT + (1 - (Math.max(minF, Math.min(maxF, Number(evalPct) || 20)) - minF) / (maxF - minF)) * ih;
    return { x: x.toFixed(1), y: y.toFixed(1) };
  }

  function renderFanCurveSvg(curve, curTempC, evalPct) {
    const W = 360;
    const H = 148;
    const padL = 32;
    const padR = 14;
    const padT = 14;
    const padB = 22;
    const iw = W - padL - padR;
    const ih = H - padT - padB;
    const minT = 30;
    const maxT = 95;
    const minF = 20;
    const maxF = 100;

    const mapX = (t) => padL + ((Math.max(minT, Math.min(maxT, t)) - minT) / (maxT - minT)) * iw;
    const mapY = (f) => padT + (1 - (Math.max(minF, Math.min(maxF, f)) - minF) / (maxF - minF)) * ih;

    const pts = (curve?.points || getDefaultFanCurves()[1].points)
      .slice()
      .sort((a, b) => a.tempC - b.tempC);
    const coordStr = pts.map((p) => `${mapX(p.tempC).toFixed(1)},${mapY(p.fanPercent).toFixed(1)}`).join(" ");
    const areaStr = pts.length
      ? `${mapX(pts[0].tempC).toFixed(1)},${(padT + ih).toFixed(1)} ${coordStr} ${mapX(pts[pts.length - 1].tempC).toFixed(1)},${(padT + ih).toFixed(1)}`
      : "";

    const safetyX = mapX(82).toFixed(1);
    const safetyY = mapY(80).toFixed(1);
    const livePt = computeFanCurveSvgCoord(curTempC || 48, evalPct);
    const liveX = livePt.x;
    const liveY = livePt.y;

    const isFrost = isLightTheme(document.body.dataset.theme || "aurora");
    const gridStroke = isFrost ? "rgba(15,23,42,0.09)" : "rgba(255,255,255,0.08)";
    const axisFill = isFrost ? "#475569" : "#7f8da3";
    const nodeLabelFill = isFrost ? "#0f172a" : "#cbd5e1";
    const nodeCenterFill = isFrost ? "#ffffff" : "#0f1722";
    const curveColor = isFrost ? "#2563eb" : "#2dd4bf";

    return `
      <svg class="fan-curve-svg" viewBox="0 0 ${W} ${H}" role="img" aria-label="温度与风扇占空比曲线图">
        <defs>
          <linearGradient id="fanCurveArea" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="${curveColor}" stop-opacity="0.28" />
            <stop offset="100%" stop-color="${curveColor}" stop-opacity="0.02" />
          </linearGradient>
        </defs>
        ${[40, 60, 80, 100].map((f) => {
          const y = mapY(f).toFixed(1);
          return `<line x1="${padL}" y1="${y}" x2="${W - padR}" y2="${y}" stroke="${gridStroke}" stroke-width="1" />
                  <text x="4" y="${Number(y) + 3}" fill="${axisFill}" font-size="9">${f}%</text>`;
        }).join("")}
        ${[40, 55, 70, 82].map((t) => {
          const x = mapX(t).toFixed(1);
          return `<line x1="${x}" y1="${padT}" x2="${x}" y2="${padT + ih}" stroke="${gridStroke}" stroke-width="1" />
                  <text x="${Number(x) - 9}" y="${H - 6}" fill="${t >= 82 ? "#d97706" : axisFill}" font-size="9">${t}°</text>`;
        }).join("")}
        <rect x="${safetyX}" y="${padT}" width="${(W - padR - Number(safetyX)).toFixed(1)}" height="${(Number(safetyY) - padT).toFixed(1)}" fill="rgba(245,158,11,0.12)" stroke="rgba(245,158,11,0.4)" stroke-dasharray="3,3" stroke-width="1" />
        ${areaStr ? `<polygon points="${areaStr}" fill="url(#fanCurveArea)" />` : ""}
        ${coordStr ? `<polyline points="${coordStr}" fill="none" stroke="${curveColor}" stroke-width="2.2" stroke-linejoin="round" />` : ""}
        ${pts.map((p) => `
          <circle cx="${mapX(p.tempC).toFixed(1)}" cy="${mapY(p.fanPercent).toFixed(1)}" r="4.2" fill="${nodeCenterFill}" stroke="${curveColor}" stroke-width="2" />
          <text x="${mapX(p.tempC).toFixed(1)}" y="${Math.max(11, mapY(p.fanPercent) - 7).toFixed(1)}" text-anchor="middle" fill="${nodeLabelFill}" font-size="8.5" font-weight="600">${p.fanPercent}%</text>
        `).join("")}
        <circle data-fan-curve-live-dot="true" cx="${liveX}" cy="${liveY}" r="5" fill="#f59e0b" stroke="#111827" stroke-width="1.5" />
      </svg>
    `;
  }

  function buildSvgChart(seriesA, seriesB, maxA, maxB, colorA, colorB, labelA, labelB) {
    const W = 360;
    const H = 110;
    const padX = 8;
    const padY = 12;
    const innerW = W - padX * 2;
    const innerH = H - padY * 2;

    const toPts = (arr, cap) => {
      if (!Array.isArray(arr) || arr.length === 0) return "";
      const list = arr.length === 1 ? [arr[0], arr[0]] : arr;
      const safeCap = Math.max(1, cap || 100);
      return list.map((v, idx) => {
        const x = padX + (idx / (list.length - 1)) * innerW;
        const clamped = Math.max(0, Math.min(safeCap, Number(v) || 0));
        const y = padY + innerH - (clamped / safeCap) * innerH;
        return `${x.toFixed(1)},${y.toFixed(1)}`;
      }).join(" ");
    };

    const ptsA = toPts(seriesA, maxA);
    const ptsB = seriesB ? toPts(seriesB, maxB) : "";
    const lastA = Array.isArray(seriesA) && seriesA.length ? seriesA[seriesA.length - 1] : 0;
    const lastB = Array.isArray(seriesB) && seriesB.length ? seriesB[seriesB.length - 1] : 0;

    const isFrost = isLightTheme(document.body.dataset.theme || "aurora");
    const gridDash = isFrost ? "rgba(15,23,42,0.09)" : "rgba(255,255,255,0.07)";
    const gridBase = isFrost ? "rgba(15,23,42,0.14)" : "rgba(255,255,255,0.09)";
    const safeColorA = isFrost && colorA === "#2dd4bf" ? "#0d9488" : (isFrost && colorA === "#38bdf8" ? "#2563eb" : colorA);
    const safeColorB = isFrost && colorB === "#fbbf24" ? "#d97706" : colorB;

    const areaA = ptsA
      ? `<polygon points="${padX},${padY + innerH} ${ptsA} ${W - padX},${padY + innerH}" fill="${safeColorA}" fill-opacity="0.14" />`
      : "";

    return `
      <div class="sparkline-wrap">
        <div class="sparkline-legend">
          <span class="sparkline-legend-item" style="color:${safeColorA};">${esc(labelA)}: ${esc(Math.round(lastA))}</span>
          ${seriesB ? `<span class="sparkline-legend-item" style="color:${safeColorB};">${esc(labelB)}: ${esc(Math.round(lastB))}</span>` : ""}
        </div>
        <svg class="sparkline-svg" viewBox="0 0 ${W} ${H}" preserveAspectRatio="none" aria-hidden="true">
          <line x1="${padX}" y1="${padY}" x2="${W - padX}" y2="${padY}" stroke="${gridDash}" stroke-dasharray="3 3" />
          <line x1="${padX}" y1="${padY + innerH / 2}" x2="${W - padX}" y2="${padY + innerH / 2}" stroke="${gridDash}" stroke-dasharray="3 3" />
          <line x1="${padX}" y1="${padY + innerH}" x2="${W - padX}" y2="${padY + innerH}" stroke="${gridBase}" />
          ${areaA}
          ${ptsA ? `<polyline fill="none" stroke="${safeColorA}" stroke-width="2.1" stroke-linecap="round" stroke-linejoin="round" points="${ptsA}" />` : ""}
          ${ptsB ? `<polyline fill="none" stroke="${safeColorB}" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" stroke-dasharray="4 2" points="${ptsB}" />` : ""}
        </svg>
      </div>
    `;
  }

  function formatSteadyBadge(sys, settings) {
    const mode = String(settings?.steadyEcoMode || "off").toLowerCase();
    if (sys?.steadyEcoActive) {
      const cnt = sys.isolatedProcessCount || 0;
      return {
        text: cnt > 0 ? `生效中 · 已收敛 ${cnt} 项后台` : "优化生效中",
        live: true
      };
    }
    if (mode === "auto") {
      return { text: "待命中", live: false };
    }
    return { text: "已关闭", live: false };
  }

  function patchLiveTelemetryDom(sys) {
    if (!sys) return;
    const hw = sys.hardwareService || {};
    const maxTemp = Math.max(sys.gpuTempC || 0, sys.cpuTempC || 0);
    const apuText = sys.apuPowerWatts != null ? `${sys.apuPowerWatts.toFixed(1)}W` : "--W";
    const vramUsedGb = ((sys.vramUsedMb || 0) / 1024).toFixed(1);
    const vramTotalGb = sys.vramTotalMb > 0 ? (sys.vramTotalMb / 1024).toFixed(0) : "16";
    const sharedGb = ((sys.sharedVramUsedMb || 0) / 1024).toFixed(1);
    const fpsText = sys.currentFps > 0 ? `${sys.currentFps} FPS` : "待检测游戏";
    const frameTimeText = sys.frameTimeMs > 0
      ? `${sys.frameTimeMs.toFixed(1)} ms · ETW 无钩子`
      : (!canManageTdpAndFan()
        ? (sys.rtssRunning ? "RTSS 帧率采集就绪" : "启动 RTSS 可采集游戏帧率")
        : ((hw.daemonVersion || 0) >= 3 ? "DX11 / DX12 / Vulkan 就绪" : "升级硬件服务 v3 解锁"));

    const topApuLabel = document.getElementById("topApuLabel");
    if (topApuLabel) {
      const fpsPrefix = sys.currentFps > 0 ? `${sys.currentFps}FPS · ` : "";
      if (canManageTdpAndFan()) {
        topApuLabel.textContent = `${fpsPrefix}${apuText} · C${sys.cpuTempC || "--"}°/G${sys.gpuTempC || "--"}°`;
      } else {
        topApuLabel.textContent = `${fpsPrefix}${getRealGpuLabel()} ${sys.gpuUsagePercent || 0}% · ${formatCompactTempPair(sys, false)}`;
      }
    }

    const curTdp = state.snapshot?.settings?.currentTdpWatts || 45;
    const pfUi = computePowerFlowUi(sys, curTdp);

    const topSysLabel = document.getElementById("topSysLabel");
    if (topSysLabel) {
      const hzShort = sys.isDynamicRefreshRate ? `动态${sys.refreshRateHz || 120}Hz` : `${sys.refreshRateHz || "--"}Hz`;
      if (isDesktopCompanionMode()) {
        topSysLabel.textContent = `${hzShort} · ${formatResShort(`${sys.screenWidth || 1920}x${sys.screenHeight || 1080}`)}`;
      } else {
        topSysLabel.textContent = `${hzShort} · ${sys.hasBattery ? `${sys.batteryPercent}%` : "AC直供"}`;
      }
      localizeSubtree(topSysLabel, { cacheOriginal: true });
    }

    const dispRefreshSub = document.getElementById("dispRefreshSub");
    if (dispRefreshSub) {
      const monPrefix = sys.primaryMonitorName ? `${sys.primaryMonitorName} · ` : "";
      dispRefreshSub.textContent = tr(`${monPrefix}${formatRefreshTag(sys)}${sys.dynamicRefreshSupported ? " · VRR 自适应" : ""}`);
    }

    const ckFps = document.getElementById("ckFps");
    if (ckFps) ckFps.textContent = tr(sys.currentFps > 0 ? `${sys.currentFps} FPS` : "待机");
    const ckFpsSub = document.getElementById("ckFpsSub");
    if (ckFpsSub) {
      ckFpsSub.textContent = tr(sys.frameTimeMs > 0
        ? `${sys.frameTimeMs.toFixed(1)} ms`
        : (!canManageTdpAndFan() ? (sys.rtssRunning ? "RTSS 就绪" : "需 RTSS") : "DX12/VK 就绪"));
    }
    const ckTemp = document.getElementById("ckTemp");
    if (ckTemp) ckTemp.textContent = tr(formatSpacedTempPair(sys, canManageTdpAndFan()));
    const ckCpuSub = document.getElementById("ckCpuSub");
    if (ckCpuSub) ckCpuSub.textContent = `CPU ${sys.cpuUsagePercent || 0}% · ${sys.cpuClockMhz || "--"}MHz`;
    const ckGpuClk = document.getElementById("ckGpuClk");
    if (ckGpuClk) ckGpuClk.textContent = `${sys.gpuUsagePercent || 0}% · ${sys.gfxClockMhz || 0}MHz`;
    const ckVramSub = document.getElementById("ckVramSub");
    if (ckVramSub) ckVramSub.textContent = tr(`显存 ${vramUsedGb}/${vramTotalGb}G`);
    const ckApuBar = document.getElementById("ckApuBar");
    if (ckApuBar) ckApuBar.style.width = `${Math.max(4, Math.min(100, ((sys.apuPowerWatts || 0) / Math.max(15, curTdp)) * 100)).toFixed(0)}%`;
    const ckGpuBar = document.getElementById("ckGpuBar");
    if (ckGpuBar) ckGpuBar.style.width = `${Math.max(4, Math.min(100, sys.gpuUsagePercent || 0))}%`;
    const ckTempBar = document.getElementById("ckTempBar");
    if (ckTempBar) ckTempBar.style.width = `${Math.max(8, Math.min(100, ((maxTemp || 35) / 95) * 100)).toFixed(0)}%`;
    const ckFanBar = document.getElementById("ckFanBar");
    if (ckFanBar) {
      const pwmP = hw.appliedFanPwm > 0 ? Math.round((hw.appliedFanPwm / 244) * 100) : (hw.fanRpm > 0 ? Math.min(100, Math.round((hw.fanRpm / 5200) * 100)) : 12);
      ckFanBar.style.width = `${Math.max(6, pwmP)}%`;
    }

    const qamDispSummary = document.getElementById("qamDispSummary");
    if (qamDispSummary) {
      qamDispSummary.textContent = tr(`${formatRefreshTag(sys)} · ${formatResShort(`${sys.screenWidth}x${sys.screenHeight}`)}`);
    }

    const pfModeBadge = document.getElementById("pfModeBadge");
    if (pfModeBadge) {
      pfModeBadge.textContent = tr(pfUi.modeText);
      pfModeBadge.className = `hh-card-badge ${pfUi.modeClass}`.trim();
    }

    const pfApuVal = document.getElementById("pfApuVal");
    if (pfApuVal) pfApuVal.textContent = tr(pfUi.apuPowerText);

    const pfApuSub = document.getElementById("pfApuSub");
    if (pfApuSub) pfApuSub.textContent = `GPU ${sys.gpuUsagePercent || 0}% · CPU ${sys.cpuTempC || "--"}° / GPU ${sys.gpuTempC || "--"}°C`;

    const pfSysVal = document.getElementById("pfSysVal");
    if (pfSysVal) pfSysVal.textContent = tr(pfUi.sysVal);

    const pfSysSub = document.getElementById("pfSysSub");
    if (pfSysSub) pfSysSub.textContent = tr(pfUi.sysSub);

    const pfBatVal = document.getElementById("pfBatVal");
    if (pfBatVal) {
      pfBatVal.textContent = tr(pfUi.batVal);
      pfBatVal.classList.toggle("warn-amber", !!pfUi.batWarn);
    }

    const pfBatSub = document.getElementById("pfBatSub");
    if (pfBatSub) pfBatSub.textContent = tr(pfUi.batSub);

    const pfEtaVal = document.getElementById("pfEtaVal");
    if (pfEtaVal) pfEtaVal.textContent = tr(pfUi.etaVal);

    const pfEtaSub = document.getElementById("pfEtaSub");
    if (pfEtaSub) pfEtaSub.textContent = tr(pfUi.etaSub);

    const biosAutoFan = isBiosAutoFanMode(hw);
    const fanRpmBadge = document.getElementById("fanRpmBadge");
    if (fanRpmBadge) {
      const pwmPct = hw.appliedFanPwm > 0 ? Math.round((hw.appliedFanPwm / 244) * 100) : 0;
      fanRpmBadge.textContent = tr(hw.ecReady && hw.fanRpm > 0
        ? `${hw.fanRpm} RPM · PWM ${pwmPct}%`
        : (biosAutoFan ? "BIOS 自动温控" : (hw.serviceRunning ? "仅 SMU 就绪" : "EC 未授权")));
    }

    const fanCurveLiveBadges = document.querySelectorAll("[data-fan-curve-live-badge]");
    const fanCurveLiveDots = document.querySelectorAll("[data-fan-curve-live-dot]");
    if (fanCurveLiveBadges.length || fanCurveLiveDots.length) {
      const liveTempEval = maxTemp || 48;
      const activeCurve = getActiveFanCurve(state.snapshot?.settings);
      const liveCurvePct = evaluateFanCurvePct(liveTempEval, activeCurve?.points);
      const badgeText = `${liveTempEval}°C → ${liveCurvePct}%`;
      fanCurveLiveBadges.forEach((el) => { el.textContent = badgeText; });
      const livePt = computeFanCurveSvgCoord(liveTempEval, liveCurvePct);
      fanCurveLiveDots.forEach((dot) => {
        dot.setAttribute("cx", livePt.x);
        dot.setAttribute("cy", livePt.y);
      });
    }

    const pmReadback = document.getElementById("pmReadbackLine");
    if (pmReadback) {
      if (hw.hwStapmLimitWatts != null) {
        const sStr = hw.hwSlowLimitWatts != null ? hw.hwSlowLimitWatts.toFixed(1) : "--";
        const fStr = hw.hwFastLimitWatts != null ? hw.hwFastLimitWatts.toFixed(1) : "--";
        pmReadback.textContent = tr(`PM 实读 (${hw.pmTableVersion || "SMU"})：SPL ${hw.hwStapmLimitWatts.toFixed(1)}W · sPPT ${sStr}W · fPPT ${fStr}W`);
      }
    }

    const steadyUi = formatSteadyBadge(sys, state.snapshot?.settings);
    const steadyBadge = document.getElementById("steadyStatusBadge");
    if (steadyBadge) {
      steadyBadge.textContent = steadyUi.text;
      steadyBadge.classList.toggle("live", steadyUi.live);
    }
    const qamSteadyBadge = document.getElementById("qamSteadyBadge");
    if (qamSteadyBadge) {
      qamSteadyBadge.textContent = steadyUi.text;
      qamSteadyBadge.classList.toggle("live", steadyUi.live);
    }

    const setEl = (id, text) => {
      const el = document.getElementById(id);
      if (el) el.textContent = tr(text);
    };

    setEl("kpiFps", fpsText);
    setEl("kpiFpsSub", frameTimeText);
    setEl("kpiApuW", sys.apuPowerWatts != null ? `${sys.apuPowerWatts.toFixed(1)} W` : "-- W");
    setEl("kpiApuSub", `设定 ${state.snapshot?.settings?.currentTdpWatts || 40}W · ${sys.adlAvailable ? "ADL2 采样" : "待命"}`);
    setEl("kpiGpuLoad", `${sys.gpuUsagePercent || 0}%`);
    setEl("kpiGpuSub", `${sys.gfxClockMhz || 0} MHz · 显存频率 ${sys.memClockMhz || 0} MHz`);
    setEl("kpiVram", `${vramUsedGb} / ${vramTotalGb} GB`);
    setEl("kpiVramSub", `专用 ${sys.vramUsedMb || 0}MB · 共享 ${sys.sharedVramUsedMb || 0}MB (${sharedGb}G)`);
    setEl("kpiCpuLoad", `${sys.cpuUsagePercent || 0}%`);
    setEl("kpiCpuSub", formatCpuClockSub(sys));
    if (!canManageTdpAndFan() && (sys.cpuTempC || 0) <= 0) {
      setEl("kpiCpuTemp", `GPU ${sys.gpuTempC || "--"}°C`);
      setEl("kpiGpuTempSub", sys.apuPowerWatts > 0 ? `GPU 功耗 ${sys.apuPowerWatts}W` : "CPU 温度需硬件监控驱动");
    } else {
      setEl("kpiCpuTemp", `CPU ${sys.cpuTempC || "--"}°C`);
      setEl("kpiGpuTempSub", canManageTdpAndFan()
        ? `GPU ${sys.gpuTempC || "--"}°C · 风扇 ${hw.fanRpm || 0} RPM`
        : `GPU ${sys.gpuTempC || "--"}°C`);
    }
    setEl("kpiMem", sys.totalRamGb > 0 ? `${sys.usedRamGb} / ${sys.totalRamGb} GB` : "-- GB");
    setEl("kpiBat", pfUi.badge);
    setEl("kpiBatSub", pfUi.kpiBatSub);

    // Bento live telemetry strip
    setEl("bentoLiveFps", sys.currentFps > 0 ? `${sys.currentFps} FPS` : "桌面待命");
    setEl("bentoLiveTemp", formatSpacedTempPair(sys, canManageTdpAndFan()));
    setEl("bentoLiveGpu", `${sys.gpuUsagePercent || 0}% · ${sys.gfxClockMhz || 0}MHz`);
    setEl("bentoLiveFan", hw.ecReady && hw.fanRpm > 0 ? `${hw.fanRpm} RPM` : (biosAutoFan ? "BIOS 自动温控" : (hw.serviceRunning ? "自动温控" : "待授权")));

    // QAM live tiles & monitor grid
    setEl("qamStripApu", sys.apuPowerWatts != null ? `${sys.apuPowerWatts.toFixed(1)}W / ${state.snapshot?.settings?.currentTdpWatts || 40}W` : "--W");
    setEl("qamStripBat", formatPowerBadge(sys));
    setEl("qamStripTherm", `C${sys.cpuTempC || "--"}° G${sys.gpuTempC || "--"}° · ${hw.fanRpm || 0}R`);
    if (state.activeSliderDrag !== "bright" && typeof sys.brightnessPercent === "number" && sys.brightnessSupported) {
      updateBrightnessUiImmediate(sys.brightnessPercent);
    }
    if (state.activeSliderDrag !== "vol" && typeof sys.volumePercent === "number") {
      updateVolumeUiImmediate(sys.volumePercent, !!sys.isMuted);
    }
    setEl("qamKpiFps", sys.currentFps > 0 ? `${sys.currentFps} FPS` : "-- FPS");
    setEl("qamKpiApu", sys.apuPowerWatts != null ? `${sys.apuPowerWatts.toFixed(1)} W` : "-- W");
    setEl("qamKpiGpu", `${sys.gpuUsagePercent || 0}% · ${sys.gfxClockMhz || 0}M`);
    setEl("qamKpiTemp", (canManageTdpAndFan() || (sys.cpuTempC || 0) > 0)
      ? `C ${sys.cpuTempC || "--"}° / G ${sys.gpuTempC || "--"}°`
      : `GPU ${sys.gpuTempC || "--"}°C`);
    setEl("qamKpiVram", `${vramUsedGb}/${vramTotalGb}G (+${sharedGb}G)`);
    setEl("qamKpiMem", canManageTdpAndFan()
      ? `${sys.usedRamGb || "--"}G · ${hw.fanRpm || 0}RPM`
      : `${sys.usedRamGb || "--"} / ${sys.totalRamGb || "--"}G`);

    const chartPower = document.getElementById("svgChartPowerTemp");
    if (chartPower) {
      chartPower.innerHTML = buildSvgChart(sys.apuWattsHistory || [], sys.tempHistory || [], 120, 100, "#2dd4bf", "#fbbf24", "APU W", "Temp °C");
    }
    const ckChartPower = document.getElementById("ckChartPowerTemp");
    if (ckChartPower) {
      ckChartPower.innerHTML = buildSvgChart(sys.apuWattsHistory || [], sys.tempHistory || [], 100, 95, "#2dd4bf", "#fbbf24", "APU W", "Temp °C");
    }
    const chartLoad = document.getElementById("svgChartGpuCpu");
    if (chartLoad) {
      chartLoad.innerHTML = buildSvgChart(sys.gpuUsageHistory || [], sys.cpuUsageHistory || [], 100, 100, "#38bdf8", "#a78bfa", "GPU %", "CPU %");
    }
    const qamSpark = document.getElementById("qamOsdSparkline");
    if (qamSpark) {
      const manageHw = canManageTdpAndFan();
      const wattCap = manageHw ? 85 : resolvePowerCeiling(sys.apuWattsHistory);
      qamSpark.innerHTML = buildSvgChart(sys.apuWattsHistory || [], sys.gpuUsageHistory || [], wattCap, 100, "#2dd4bf", "#38bdf8", manageHw ? "APU W" : "GPU W", "GPU %");
    }
    const qamSpark2 = document.getElementById("qamOsdSparkline2");
    if (qamSpark2) {
      qamSpark2.innerHTML = buildSvgChart(sys.cpuUsageHistory || [], sys.tempHistory || [], 100, 100, "#a78bfa", "#fbbf24", "CPU %", "Temp °C");
    }
    const qamPowerChip = document.getElementById("qamPowerChip");
    if (qamPowerChip) {
      const fpsBadge = sys.currentFps > 0 ? `${sys.currentFps} FPS · ` : "";
      qamPowerChip.textContent = `${fpsBadge}APU ${apuText}`;
    }
    const qamRibbonLeft = document.getElementById("qamRibbonLeft");
    if (qamRibbonLeft) {
      const fpsBadge = sys.currentFps > 0 ? `${sys.currentFps} FPS · ` : "";
      qamRibbonLeft.textContent = canManageTdpAndFan()
        ? `${fpsBadge}APU ${apuText} / ${curTdp}W`
        : `${fpsBadge}${getRealGpuLabel()}`;
    }
    const qamRibbonRight = document.getElementById("qamRibbonRight");
    if (qamRibbonRight) {
      const rpm = hw.fanRpm || 0;
      qamRibbonRight.textContent = canManageTdpAndFan()
        ? `C${sys.cpuTempC || "--"}°/G${sys.gpuTempC || "--"}° · ${rpm}R`
        : `${formatCompactTempPair(sys, false)} · ${sys.usedRamGb || "--"}G`;
    }
  }

  function formatConfigSummary(cfg, compact = false) {
    if (!cfg) return compact ? "已注入" : "OptiScaler 已生效";
    const srLabels = compact
      ? { dlss: "DLSS", fsr4_native: "FSR4 FP8", fsr4_int8: "FSR4", fsr4_int8_lite: "4 Lite", xess: "XeSS", fsr31: "FSR3.1" }
      : { dlss: "NVIDIA DLSS", fsr4_native: "FSR 4 原生 FP8", fsr4_int8: "FSR 4.1.2", fsr4_int8_lite: "FSR 4.1.2 Lite", xess: "XeSS 2 / 3", fsr31: "FSR 3.1" };
    const fgLabels = { xefg: "XeFG", optifg: "OptiFG", nukems: "Nukem", dlssg_native: "原生DLSS插帧", nofg: "无插帧" };
    const sr = srLabels[cfg.srMode] || cfg.srMode || "FSR";
    let fg = fgLabels[cfg.fgType] || cfg.fgType || "XeFG";
    if ((cfg.fgType || "xefg") === "xefg") {
      const mult = Math.min(4, Math.max(2, Number(cfg.xeFgMultiplier) || 2));
      const dmfg = !!cfg.xeFgDynamicMfg;
      const dmfgTarget = dmfg && (Number(cfg.xeFgDynamicTargetFps) || 0) >= 10 ? Number(cfg.xeFgDynamicTargetFps) : 0;
      if (compact) {
        if (dmfg) fg = `XeFG ${mult}X·DMFG`;
        else if (mult > 2) fg = `XeFG ${mult}X`;
      } else {
        if (dmfg) fg = dmfgTarget >= 10 ? `XeFG ${mult}X · DMFG ${dmfgTarget}帧` : `XeFG ${mult}X · DMFG`;
        else if (mult > 2) fg = `XeFG ${mult}X`;
      }
    }
    if (compact) {
      const cap = cfg.framerateLimit > 0 ? `·${cfg.framerateLimit}` : "";
      return `${sr}+${fg}${cap}`;
    }
    const parts = [sr, fg];
    if (cfg.framerateLimit > 0) parts.push(`${cfg.framerateLimit}帧`);
    if (cfg.vsyncMode === "on") parts.push("防撕裂");
    else if (cfg.vsyncMode === "off") parts.push("关垂直同步");
    return parts.join(" · ");
  }

  function syncConfigFromActiveGame(snap) {
    const active = snap?.activeInspectGame || snap?.runningGame || (snap?.games || [])[0] || null;
    const nextGameId = active?.id || null;
    const gameChanged = nextGameId !== state.activeGameId;

    if (gameChanged) {
      state.activeGameId = nextGameId;
      state._userModifiedConfig = false;
    }

    if (!gameChanged && state._userModifiedConfig) {
      return;
    }

    if (active?.injection?.isInjected && active.injection.appliedConfig) {
      state.config = { ...DEFAULT_CONFIG, ...active.injection.appliedConfig };
      state.selectedPresetId = active.injection.presetId || "custom";
    } else {
      const presets = snap?.presets || [];
      const savedDefaultId = snap?.settings?.defaultPresetId;
      const gpuDefaultId = snap?.defaultPresetId;
      const effectiveDefaultId =
        gpuDefaultId && (!savedDefaultId || savedDefaultId === "strix-halo-quality")
          ? gpuDefaultId
          : (savedDefaultId || gpuDefaultId);
      const preset = presets.find((x) => x.id === effectiveDefaultId) || presets[0];
      if (preset) {
        state.selectedPresetId = preset.id;
        state.config = { ...DEFAULT_CONFIG, ...preset.config };
      } else {
        state.selectedPresetId = "strix-halo-quality";
        state.config = { ...DEFAULT_CONFIG };
      }
    }
  }

  function resolveGpdSlotState(mode, slots, keyCode, comboCodes) {
    const isMacroMode = mode === 2 || mode === 6;
    const combo = isMacroMode && Array.isArray(comboCodes) && comboCodes.length >= 2
      ? normalizeComboCodesList(comboCodes)
      : [];
    const safeSlots = typeof slots === "number" ? slots : 0;
    const safeKey = typeof keyCode === "number" ? keyCode : 0;
    if (combo.length >= 2) {
      return { key: 0, combo, legacyMode0: false };
    }
    if (isMacroMode) {
      if (safeSlots <= 0 || safeKey === 0) {
        return { key: 0, combo: [], legacyMode0: false };
      }
      if (safeSlots === 1) {
        return { key: safeKey, combo: [], legacyMode0: false };
      }
      // Multi-slot custom/factory macro with gaps or pauses: preserve unless user explicitly edits
      return { key: -1, combo: [], legacyMode0: false };
    }
    // Legacy v0.5.x HaloDeck wrote mode=0; show its key so user can re-apply in fixed V2 mode=2 format
    return { key: safeKey, combo: [], legacyMode0: mode === 0 && safeKey > 0 };
  }

  function syncGpdDraft(gpd) {
    if (!gpd) return;
    if (!gpd.connected) {
      state.gpdDraft = {
        l4Key: -1,
        r4Key: -1,
        l4Combo: [],
        r4Combo: [],
        rumble: typeof gpd.rumbleLevel === "number" ? gpd.rumbleLevel : 1,
        leftDeadzone: typeof gpd.leftDeadzone === "number" ? gpd.leftDeadzone : 0,
        rightDeadzone: typeof gpd.rightDeadzone === "number" ? gpd.rightDeadzone : 0
      };
      return;
    }
    const l4 = resolveGpdSlotState(gpd.l4Mode, gpd.l4Slots, gpd.l4KeyCode, gpd.l4ComboCodes);
    const r4 = resolveGpdSlotState(gpd.r4Mode, gpd.r4Slots, gpd.r4KeyCode, gpd.r4ComboCodes);
    state.gpdDraft = {
      l4Key: l4.key,
      r4Key: r4.key,
      l4Combo: l4.combo,
      r4Combo: r4.combo,
      rumble: typeof gpd.rumbleLevel === "number" ? gpd.rumbleLevel : 1,
      leftDeadzone: typeof gpd.leftDeadzone === "number" ? gpd.leftDeadzone : 0,
      rightDeadzone: typeof gpd.rightDeadzone === "number" ? gpd.rightDeadzone : 0
    };
  }

  function syncThemeDom(rawTheme) {
    const norm = normalizeUiTheme(rawTheme);
    const light = isLightTheme(norm);
    const glass = isGlassTheme(norm);
    const nativeWin11 = !!(state.snapshot?.win11BackdropSupported && glass);
    document.body.dataset.theme = norm;
    document.body.dataset.tone = light ? "light" : "dark";
    document.body.dataset.glass = glass ? "true" : "false";
    document.body.dataset.nativeBackdrop = nativeWin11 ? "true" : "false";
    const found = UI_THEMES.find((t) => t.id === norm) || UI_THEMES[0];
    const lbl = document.getElementById("topThemeLabel");
    if (lbl) {
      lbl.textContent = found.shortLabel;
      localizeSubtree(lbl, { cacheOriginal: true });
    }
  }

  function syncLayoutDom(rawLayout) {
    const norm = rawLayout === "cockpit" ? "cockpit" : "bento";
    document.body.dataset.layout = norm;
    const found = UI_LAYOUTS.find((l) => l.id === norm) || UI_LAYOUTS[0];
    const lbl = document.getElementById("topLayoutLabel");
    if (lbl) {
      lbl.textContent = found.shortLabel;
      localizeSubtree(lbl, { cacheOriginal: true });
    }
  }

  const PLUGIN_THEME_VAR_ALLOWLIST = [
    "--bg-base", "--bg-elevated", "--bg-card", "--bg-card-solid", "--bg-subtile", "--bg-row", "--bg-well",
    "--text-primary", "--text-secondary", "--text-muted",
    "--border", "--border-strong",
    "--accent", "--accent-hover", "--accent-soft", "--accent-glow", "--accent-grad",
    "--radius-sm", "--radius-md", "--radius-lg", "--radius-card", "--radius-inner",
    "--hd-window-backdrop",
    "--bg-app", "--bg-panel", "--surface-subtle"
  ];

  function detectColorBrightness(colorStr) {
    if (typeof colorStr !== "string") return null;
    const s = colorStr.trim();
    const hex = /^#([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(s);
    if (hex) {
      return 0.299 * parseInt(hex[1], 16) + 0.587 * parseInt(hex[2], 16) + 0.114 * parseInt(hex[3], 16);
    }
    const rgb = /^rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)/i.exec(s);
    if (rgb) {
      return 0.299 * Number(rgb[1]) + 0.587 * Number(rgb[2]) + 0.114 * Number(rgb[3]);
    }
    return null;
  }

  function applyPluginThemeOverride(themeObj) {
    const target = document.body.style;
    for (const k of PLUGIN_THEME_VAR_ALLOWLIST) {
      target.removeProperty(k);
    }
    const vars = themeObj?.variables;
    if (!vars || typeof vars !== "object") {
      document.body.classList.remove("has-plugin-theme");
      // Restore user's base Aurora/Frost mode when plugin theme is cleared
      syncThemeDom(state.snapshot?.settings?.uiTheme || "aurora");
      return;
    }
    document.body.classList.add("has-plugin-theme");
    // Automatically align surface contrast & glass backdrop with the plugin skin's base luminance / backdrop request
    const backdropReq = String(vars["--hd-window-backdrop"] || "").trim().toLowerCase();
    const wantsGlass = backdropReq && backdropReq !== "none" && backdropReq !== "solid" && backdropReq !== "off";
    const bgSample = vars["--bg-base"] || vars["--bg-app"];
    const luma = detectColorBrightness(bgSample);
    if (wantsGlass) {
      const lightGlass = backdropReq.includes("light") || (luma !== null && luma > 145);
      document.body.dataset.theme = lightGlass ? "liquid-light" : "liquid-dark";
      document.body.dataset.tone = lightGlass ? "light" : "dark";
      document.body.dataset.glass = "true";
      document.body.dataset.nativeBackdrop = state.snapshot?.win11BackdropSupported ? "true" : "false";
    } else if (luma !== null) {
      const lightSolid = luma > 145;
      document.body.dataset.theme = lightSolid ? "frost" : "aurora";
      document.body.dataset.tone = lightSolid ? "light" : "dark";
      document.body.dataset.glass = "false";
      document.body.dataset.nativeBackdrop = "false";
    }
    for (const k of PLUGIN_THEME_VAR_ALLOWLIST) {
      if (typeof vars[k] === "string" && vars[k].trim()) {
        target.setProperty(k, vars[k].trim());
      }
    }
    // Keep --accent-grad synced with custom --accent so active pills/tabs never stay hardcoded blue
    if (vars["--accent"] && !vars["--accent-grad"]) {
      target.setProperty("--accent-grad", vars["--accent"].trim());
    }
  }

  function buildGpdHardwareSig(gpd) {
    if (!gpd) return "";
    return JSON.stringify([
      !!gpd.connected, gpd.l4Mode, gpd.l4Slots, gpd.l4KeyCode, gpd.l4ComboCodes || [],
      gpd.r4Mode, gpd.r4Slots, gpd.r4KeyCode, gpd.r4ComboCodes || [],
      gpd.rumbleLevel, gpd.leftDeadzone, gpd.rightDeadzone
    ]);
  }

  function applySnapshot(snap) {
    state.snapshot = snap;
    if (!IS_QAM && !state._desktopInitialTabApplied && snap?.hardwareProfile) {
      state._desktopInitialTabApplied = true;
      if (snap.hardwareProfile.experienceModeKey === "desktop") {
        if (state.tab === "handheld") state.tab = "opti";
        state.settingsSubTab = "system";
      }
    }
    syncLanguageDom(snap?.settings?.uiLanguage || "auto", snap?.systemLanguage);
    syncThemeDom(snap?.settings?.uiTheme || "aurora");
    applyPluginThemeOverride(snap?.activePluginTheme || null);
    syncLayoutDom(snap?.settings?.uiLayout || "bento");
    syncConfigFromActiveGame(snap);
    if (snap?.gpdController) {
      const sig = buildGpdHardwareSig(snap.gpdController);
      if (!state.gpdLoaded || (snap.gpdController.connected && sig !== state.lastSyncedGpdSig)) {
        syncGpdDraft(snap.gpdController);
        state.lastSyncedGpdSig = sig;
        if (snap.gpdController.connected) state.gpdLoaded = true;
      }
    }
    updateControllerChip(snap?.connectedControllers || 0);
    syncExperienceModeDom();
    patchLiveTelemetryDom(snap?.systemControl);
    if (!canManageTdpAndFan() && !state._audioAutoFetched) {
      state._audioAutoFetched = true;
      state.audioMixerOpen = true;
      refreshAudioSessions(true);
    }
    if (state.isDraggingRange || Date.now() < state.dragCooldownUntil) {
      state.pendingSnapshot = snap;
      return;
    }
    render();
  }

  function updateControllerChip(count) {
    const chip = document.getElementById("controllerChip");
    const label = document.getElementById("controllerLabel");
    if (!chip || !label) return;
    chip.classList.toggle("connected", count > 0);
    label.textContent = count > 0 ? `已连接手柄 (${count})` : "键鼠 / 触摸";
    localizeSubtree(label, { cacheOriginal: true });
    if (state.snapshot?.hardwareProfile) {
      const hideBumpers = isDesktopCompanionMode() && count <= 0;
      document.querySelectorAll(".top-nav .bumper-cap, .qam-rail .qam-bumper").forEach((el) => {
        el.classList.toggle("hidden", hideBumpers);
      });
    }
  }

  function showToast(message, kind = "info") {
    const stack = document.getElementById("toastStack");
    if (!stack) return;
    const text = tr(message);
    if (!text) return;
    const existing = Array.from(stack.children).find((node) => node.textContent === text);
    if (existing) {
      if (existing.__toastTimer) clearTimeout(existing.__toastTimer);
      existing.className = `toast-item ${kind}`;
      existing.__toastTimer = setTimeout(() => existing.remove(), 3400);
      return;
    }
    while (stack.children.length >= 4) {
      const oldest = stack.firstElementChild;
      if (oldest?.__toastTimer) clearTimeout(oldest.__toastTimer);
      oldest?.remove();
    }
    const el = document.createElement("div");
    el.className = `toast-item ${kind}`;
    el.textContent = text;
    stack.appendChild(el);
    el.__toastTimer = setTimeout(() => el.remove(), 3400);
  }

  // ---------------- Helpers ----------------
  function esc(str) {
    return String(str ?? "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function getRunningGame() {
    const g = state.snapshot?.runningGame;
    return g && g.isCurrentlyRunning ? g : null;
  }

  function getActiveGame() {
    const snap = state.snapshot;
    if (!snap) return null;
    if (snap.activeInspectGame) return snap.activeInspectGame;
    if (snap.runningGame && snap.runningGame.isCurrentlyRunning) return snap.runningGame;
    return (snap.games || [])[0] || null;
  }

  function isCustomGame(game) {
    return !!game && (game.platform === "Custom" || String(game.id || "").startsWith("custom:"));
  }

  function findGameById(gameId) {
    if (!gameId) return null;
    const snap = state.snapshot;
    const fromList = (snap?.games || []).find((g) => g.id === gameId);
    if (fromList) return fromList;
    if (snap?.activeInspectGame?.id === gameId) return snap.activeInspectGame;
    if (snap?.runningGame?.id === gameId) return snap.runningGame;
    return null;
  }

  function syncAmbientBackdrop(game) {
    const img = document.getElementById("ambientHeroImg");
    if (!img) return;
    const src = game?.heroBlurImageUrl || game?.heroImageUrl || game?.coverImageUrl || "";
    if (!src) {
      img.classList.add("is-empty");
      img.removeAttribute("src");
      return;
    }
    if (img.getAttribute("src") !== src) {
      img.src = src;
    }
    img.classList.remove("is-empty");
  }

  function getActiveKernelInfo() {
    const slot = state.snapshot?.settings?.activeOptiScalerSlot || "OptiScalerNightly";
    const comps = state.snapshot?.components || [];
    return comps.find((c) => c.slot === slot) || { slot, displayName: slot, installedVersion: "" };
  }

  function isMfgUnlockerInstalled() {
    const comps = state.snapshot?.components || [];
    return comps.some((c) => c.slot === "MfgUnlocker" && c.isInstalled);
  }

  function getMissingComponentsForConfig(cfg) {
    const comps = state.snapshot?.components || [];
    const activeSlot = state.snapshot?.settings?.activeOptiScalerSlot || "OptiScalerNightly";
    const isInstalled = (slot) => comps.some((c) => c.slot === slot && c.isInstalled);

    const hasNightly = isInstalled("OptiScalerNightly");
    const hasStable = isInstalled("OptiScalerStable");
    const hasAnyOpti = hasNightly || hasStable;

    const xeFgMult = Math.min(4, Math.max(2, Number(cfg?.xeFgMultiplier) || 2));
    const xeFgDmfg = !!cfg?.xeFgDynamicMfg;
    const needsMfgUnlocker = cfg?.fgType === "xefg" && (xeFgMult > 2 || xeFgDmfg);

    const items = [];
    const installSlots = [];
    let needsNightlySwitch = false;
    let hasMissingCore = false;

    const addInstall = (slot, severity, name, desc) => {
      items.push({ kind: "install", severity, slot, name, desc });
      if (!installSlots.includes(slot)) installSlots.push(slot);
    };

    if (!hasAnyOpti) {
      hasMissingCore = true;
      const targetCoreSlot = needsMfgUnlocker
        ? "OptiScalerNightly"
        : (activeSlot === "OptiScalerStable" ? "OptiScalerStable" : "OptiScalerNightly");
      addInstall(
        targetCoreSlot,
        "required",
        "OptiScaler 超分内核",
        "新装机需先下载主内核后才能部署 FSR 4 / XeFG"
      );
      if (needsMfgUnlocker && activeSlot === "OptiScalerStable") {
        needsNightlySwitch = true;
      }
    } else if (needsMfgUnlocker && !hasNightly) {
      needsNightlySwitch = true;
      addInstall(
        "OptiScalerNightly",
        "feature",
        "OptiScaler Nightly v10+",
        "XeFG 3X / 4X 多帧与动态多帧 (DMFG) 需安装 Nightly v10+ 主内核"
      );
    } else if (needsMfgUnlocker && activeSlot === "OptiScalerStable") {
      needsNightlySwitch = true;
      items.push({
        kind: "switch_kernel",
        severity: "feature",
        slot: "OptiScalerNightly",
        name: "切换至 Nightly v10+ 内核",
        desc: "XeFG 3X / 4X 多帧与动态多帧 (DMFG) 需使用 Nightly v10+ 主内核"
      });
    }

    if (needsMfgUnlocker && !isInstalled("MfgUnlocker")) {
      addInstall(
        "MfgUnlocker",
        "feature",
        "MFG Unlocker (by dashdogy)",
        "解锁 XeFG 3X / 4X 多帧与动态多帧 (DMFG)"
      );
    }

    if (cfg?.enableOptiPatcher && !isInstalled("OptiPatcher")) {
      addInstall(
        "OptiPatcher",
        "recommended",
        "OptiPatcher",
        "免显卡伪装直接解锁游戏内置 DLSS / DLSS-G 选项"
      );
    }

    if (cfg?.enableFakenvapi && !isInstalled("Fakenvapi")) {
      addInstall(
        "Fakenvapi",
        "recommended",
        "Fakenvapi",
        "提供 AMD Anti-Lag 2 低延迟与 Reflex 桥接"
      );
    }

    if (cfg?.fgType === "nukems" && !isInstalled("NukemDlssgToFsr3")) {
      items.push({
        kind: "manual",
        severity: "feature",
        slot: "NukemDlssgToFsr3",
        name: "Nukem9 dlssg-to-fsr3 (需离线导入)",
        desc: "请前往「组件与许可」从 NexusMods 下载并导入离线包，或切换免下载的 XeFG / OptiFG"
      });
    }

    return { items, installSlots, needsNightlySwitch, hasMissingCore };
  }

  function renderMissingComponentsCard(cfg, compact = false) {
    const missing = getMissingComponentsForConfig(cfg);
    if (!missing.items.length) return "";

    const installing = !!state.installingMissingComps;
    const isRequired = missing.hasMissingCore;
    const primaryLabel = installing
      ? (compact ? "补齐中..." : "正在补齐安装...")
      : (missing.installSlots.length > 0
        ? (compact ? "一键补齐" : "一键补齐安装")
        : "切换至 Nightly");

    if (compact) {
      const namesLine = missing.items.map((item) => item.name).join(" · ");
      return `
        <div class="comp-missing-card is-qam ${isRequired ? "is-required" : "is-warn"}">
          <div class="comp-missing-head">
            <div class="comp-missing-title-wrap">
              <span class="comp-missing-dot" aria-hidden="true"></span>
              <strong class="comp-missing-title">${isRequired ? "缺少超分主内核，暂无法注入" : `当前方案缺少 ${missing.items.length} 项组件`}</strong>
            </div>
          </div>
          <div class="comp-missing-qam-names">${esc(namesLine)}</div>
          <div class="comp-missing-actions">
            <button id="btnInstallMissingComps" class="btn btn-sm btn-primary" style="flex:1;" data-focusable="true" ${installing || state.busy ? "disabled" : ""}>${primaryLabel}</button>
            <button id="btnQamGoMissingComps" class="btn btn-sm" data-focusable="true">前往安装</button>
          </div>
        </div>
      `;
    }

    return `
      <div class="comp-missing-card ${isRequired ? "is-required" : "is-warn"}">
        <div class="comp-missing-head">
          <div class="comp-missing-title-wrap">
            <span class="comp-missing-dot" aria-hidden="true"></span>
            <strong class="comp-missing-title">${isRequired ? "尚未安装超分主内核，暂无法注入" : `当前方案缺少 ${missing.items.length} 项所需组件`}</strong>
          </div>
          <div class="comp-missing-actions">
            <button id="btnInstallMissingComps" class="btn btn-sm btn-primary" data-focusable="true" ${installing || state.busy ? "disabled" : ""}>${primaryLabel}</button>
            <button id="btnGoMissingComps" class="btn btn-sm" data-focusable="true">前往组件与许可 ▸</button>
          </div>
        </div>
        <div class="comp-missing-list">
          ${missing.items.map((item) => `
            <div class="comp-missing-item">
              <span class="comp-missing-name">${esc(item.name)}</span>
              <span class="comp-missing-desc">${esc(item.desc)}</span>
            </div>
          `).join("")}
        </div>
      </div>
    `;
  }

  async function installMissingComponentsForCurrentConfig() {
    if (state.installingMissingComps || state.busy) return;
    const missing = getMissingComponentsForConfig(state.config);
    if (!missing.items.length) return;

    state.installingMissingComps = true;
    render();
    try {
      for (let i = 0; i < missing.installSlots.length; i += 1) {
        const slot = missing.installSlots[i];
        showToast(`正在下载并安装 ${slot} (${i + 1}/${missing.installSlots.length})...`, "info");
        await rpc("installComponent", { slot });
      }
      if (missing.needsNightlySwitch && state.snapshot?.settings) {
        await rpc("saveSettings", {
          ...state.snapshot.settings,
          activeOptiScalerSlot: "OptiScalerNightly"
        });
      }
      const snap = await rpc("getSnapshot");
      if (snap) applySnapshot(snap);
      showToast(
        missing.installSlots.length > 0 ? "所需超分组件已全部补齐就绪" : "已切换至 OptiScaler Nightly v10+ 内核",
        "success"
      );
    } catch (err) {
      showToast(err?.message || "补齐安装组件失败，请检查下载加速线路后重试", "error");
    } finally {
      state.installingMissingComps = false;
      render();
    }
  }

  function syncSrModeConfig(srMode) {
    state.selectedPresetId = "custom";
    state._userModifiedConfig = true;
    state.config.srMode = srMode;
    switch (srMode) {
      case "dlss":
        state.config.dx12Upscaler = "dlss";
        state.config.dx11Upscaler = "dlss";
        state.config.vulkanUpscaler = "dlss";
        state.config.enableFsr4Int8Hint = false;
        break;
      case "fsr4_native":
        state.config.dx12Upscaler = "ffx";
        state.config.dx11Upscaler = "ffx_12";
        state.config.vulkanUpscaler = "ffx_12";
        state.config.enableFsr4Int8Hint = false;
        break;
      case "fsr4_int8":
      case "fsr4_int8_lite":
        state.config.dx12Upscaler = "ffx";
        state.config.dx11Upscaler = "ffx_12";
        state.config.vulkanUpscaler = "ffx_12";
        state.config.enableFsr4Int8Hint = true;
        break;
      case "xess":
        state.config.dx12Upscaler = "xess";
        state.config.dx11Upscaler = "xess_12";
        state.config.vulkanUpscaler = "xess_12";
        state.config.enableFsr4Int8Hint = false;
        break;
      case "fsr31":
        state.config.dx12Upscaler = "ffx";
        state.config.dx11Upscaler = "ffx_12";
        state.config.vulkanUpscaler = "ffx_12";
        state.config.enableFsr4Int8Hint = false;
        break;
    }
  }

  function getSrOptionsForGpu(compact = false) {
    const hp = getHwProfile();
    const vendor = hp.gpuVendor || "";
    const tier = hp.gpuTier || "";
    const curSr = state.config?.srMode || "";

    let list;
    if (vendor === "NVIDIA") {
      list = compact
        ? [
            { value: "dlss", label: "DLSS" },
            { value: "xess", label: "XeSS" },
            { value: "fsr31", label: "FSR3" }
          ]
        : [
            { value: "dlss", label: "NVIDIA DLSS" },
            { value: "xess", label: "XeSS 2 / 3" },
            { value: "fsr31", label: "FSR 3.1" }
          ];
    } else if (tier === "AmdRdna4") {
      list = compact
        ? [
            { value: "fsr4_native", label: "FSR4" },
            { value: "xess", label: "XeSS" },
            { value: "fsr31", label: "FSR3" }
          ]
        : [
            { value: "fsr4_native", label: "FSR 4 FP8" },
            { value: "xess", label: "XeSS 2 / 3" },
            { value: "fsr31", label: "FSR 3.1" }
          ];
    } else if (vendor === "Intel") {
      list = compact
        ? [
            { value: "xess", label: "XeSS" },
            { value: "fsr31", label: "FSR3" },
            { value: "fsr4_int8", label: "FSR4" }
          ]
        : [
            { value: "xess", label: "XeSS 2 / 3" },
            { value: "fsr31", label: "FSR 3.1" },
            { value: "fsr4_int8", label: "FSR 4 INT8" }
          ];
    } else {
      list = compact
        ? [
            { value: "fsr4_int8", label: "FSR4" },
            { value: "fsr4_int8_lite", label: "4 Lite" },
            { value: "xess", label: "XeSS" },
            { value: "fsr31", label: "FSR3" }
          ]
        : [
            { value: "fsr4_int8", label: "FSR 4.1.2" },
            { value: "fsr4_int8_lite", label: "4.1.2 Lite" },
            { value: "xess", label: "XeSS 2 / 3" },
            { value: "fsr31", label: "FSR 3.1" }
          ];
    }

    if (curSr && !list.some((o) => o.value === curSr)) {
      const labelMap = {
        dlss: compact ? "DLSS" : "NVIDIA DLSS",
        fsr4_native: compact ? "FSR4" : "FSR 4 FP8",
        fsr4_int8: compact ? "FSR4" : "FSR 4.1.2",
        fsr4_int8_lite: compact ? "4 Lite" : "4.1.2 Lite",
        xess: compact ? "XeSS" : "XeSS 2 / 3",
        fsr31: compact ? "FSR3" : "FSR 3.1"
      };
      list = [{ value: curSr, label: labelMap[curSr] || curSr }, ...list];
    }
    return list;
  }

  function getFgOptionsForGpu(compact = false) {
    const hp = getHwProfile();
    const showDlssNative = hp.gpuTier === "NvidiaRtx40Plus" || state.config?.fgType === "dlssg_native";
    const showNukem = hp.gpuTier === "NvidiaRtx20_30" || state.config?.fgType === "nukems";
    const opts = compact
      ? [
          ...(showDlssNative ? [{ value: "dlssg_native", label: "原生DLSS" }] : []),
          { value: "xefg", label: "XeFG" },
          { value: "optifg", label: "OptiFG" },
          ...(showNukem ? [{ value: "nukems", label: "Nukem" }] : []),
          { value: "nofg", label: "关插帧" }
        ]
      : [
          ...(showDlssNative ? [{ value: "dlssg_native", label: "原生 DLSS FG/MFG" }] : []),
          { value: "xefg", label: "XeFG (XeSS 3)" },
          { value: "optifg", label: "OptiFG" },
          ...(showNukem ? [{ value: "nukems", label: "Nukem 桥接" }] : []),
          { value: "nofg", label: "关闭插帧" }
        ];
    return opts;
  }

  function renderFrozenGamesCapsule(frozen, compact = false) {
    if (!Array.isArray(frozen) || frozen.length === 0) return "";
    const first = frozen[0];
    const ramTag = first.releasedRamMb >= 10 ? ` · 释放 ${first.releasedRamMb} MB 内存` : "";
    const extraCount = frozen.length > 1 ? ` (+${frozen.length - 1})` : "";
    return `
      <div class="fridge-pro-capsule ${compact ? "is-compact" : ""}">
        <div class="fridge-pro-copy">
          <span class="fridge-pro-title">❄️ 已冻结「${esc(first.gameName || first.processName)}」${extraCount}</span>
          <span class="fridge-pro-sub">GPU 归零 · 已自动静音${ramTag}</span>
        </div>
        <button class="btn btn-sm btn-primary fridge-pro-btn" data-resume-pid="${first.pid}" data-focusable="true">一键秒回</button>
      </div>
    `;
  }

  function renderAudioMixerListItems() {
    const sessions = state.audioSessions || [];
    if (state.audioSessionsLoading) {
      return `<div class="audio-mixer-empty">正在读取发声应用...</div>`;
    }
    if (sessions.length === 0) {
      return `<div class="audio-mixer-empty">当前没有正在发声的应用（打开游戏、浏览器或音乐即可独立调音）</div>`;
    }
    return sessions.map((s) => `
      <div class="audio-mixer-row">
        <button class="audio-mute-chip ${s.isMuted ? "is-muted" : ""}" data-app-mute-pid="${s.pid}" data-app-muted="${s.isMuted ? "1" : "0"}" data-focusable="true" title="${s.isMuted ? "取消静音" : "静音"}">${s.isMuted ? "🔇" : "🔊"}</button>
        <span class="audio-app-name" title="${esc(s.displayName)}">${s.isActive ? `<i class="audio-live-dot"></i>` : ""}${esc(s.displayName)}</span>
        <input class="hh-range audio-app-range" type="range" min="0" max="100" step="1" value="${s.volumePercent}" data-app-vol-pid="${s.pid}" />
        <span class="audio-app-pct" data-app-vol-label="${s.pid}">${s.volumePercent}%</span>
      </div>
    `).join("");
  }

  function renderAudioMixerDrawer(compact = false, alwaysOpen = false) {
    const sessions = state.audioSessions || [];
    const open = alwaysOpen || !!state.audioMixerOpen;
    return `
      <div class="audio-mixer-wrap ${compact ? "is-compact" : ""} ${alwaysOpen ? "is-embedded" : ""}">
        <div class="audio-mixer-bar">
          ${alwaysOpen
            ? `<span class="audio-mixer-heading">应用独立音量${sessions.length ? ` (${sessions.length})` : ""}</span>`
            : `<button id="btnToggleAudioMixer" class="bento-link-pill audio-mixer-toggle" data-focusable="true">
                <span>应用独立音量${sessions.length ? ` (${sessions.length})` : ""}</span>
                <span>${open ? "▴" : "▾"}</span>
              </button>`}
          ${open ? `<button id="btnRefreshAudioMixer" class="bento-link-pill" data-focusable="true" title="刷新发声应用">↻ 刷新</button>` : ""}
        </div>
        ${open ? `<div class="audio-mixer-list">${renderAudioMixerListItems()}</div>` : ""}
      </div>
    `;
  }

  async function refreshAudioSessions(silent = false) {
    if (!silent) {
      state.audioSessionsLoading = true;
      render();
    }
    try {
      const res = await rpc("getAudioSessions", {});
      state.audioSessions = Array.isArray(res?.sessions) ? res.sessions : [];
    } catch {
      state.audioSessions = [];
    } finally {
      state.audioSessionsLoading = false;
      render();
    }
  }

  function applyPreset(presetId) {
    const preset = (state.snapshot?.presets || []).find((p) => p.id === presetId);
    if (!preset) return;
    state.selectedPresetId = preset.id;
    state._userModifiedConfig = true;
    state.config = { ...state.config, ...preset.config };
    render();
  }

  function svgIcon(kind) {
    switch (kind) {
      case "bolt":
        return `<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"></polygon></svg>`;
      case "play":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="currentColor"><polygon points="6 4 20 12 6 20 6 4"></polygon></svg>`;
      case "restart":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polyline points="23 4 23 10 17 10"></polyline><path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"></path></svg>`;
      case "undo":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 7v6h6"></path><path d="M21 17a9 9 0 0 0-9-9 9 9 0 0 0-6 2.3L3 13"></path></svg>`;
      case "folder":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"></path></svg>`;
      case "doc":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"></path><polyline points="14 2 14 8 20 8"></polyline><line x1="8" y1="13" x2="16" y2="13"></line><line x1="8" y1="17" x2="13" y2="17"></line></svg>`;
      case "search":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="11" cy="11" r="7"></circle><line x1="21" y1="21" x2="16.65" y2="16.65"></line></svg>`;
      case "menu":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="16" rx="2"></rect><line x1="7" y1="9" x2="17" y2="9"></line><line x1="7" y1="14" x2="13" y2="14"></line></svg>`;
      case "chevron":
        return `<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polyline points="6 9 12 15 18 9"></polyline></svg>`;
      case "fridge":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><line x1="12" y1="2" x2="12" y2="22"></line><line x1="2" y1="12" x2="22" y2="12"></line><line x1="4.93" y1="4.93" x2="19.07" y2="19.07"></line><line x1="19.07" y1="4.93" x2="4.93" y2="19.07"></line></svg>`;
      case "osk":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="5" width="20" height="14" rx="2"></rect><line x1="6" y1="9" x2="6.01" y2="9"></line><line x1="10" y1="9" x2="10.01" y2="9"></line><line x1="14" y1="9" x2="14.01" y2="9"></line><line x1="18" y1="9" x2="18.01" y2="9"></line><line x1="8" y1="15" x2="16" y2="15"></line></svg>`;
      case "mouse":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="6" y="2" width="12" height="20" rx="6"></rect><line x1="12" y1="6" x2="12" y2="10"></line></svg>`;
      case "shot":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2z"></path><circle cx="12" cy="13" r="4"></circle></svg>`;
      case "switchwin":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="3" width="11" height="11" rx="2"></rect><path d="M10 17v2a2 2 0 0 0 2 2h7a2 2 0 0 0 2-2v-7a2 2 0 0 0-2-2h-2"></path></svg>`;
      case "desktop":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="3" width="20" height="14" rx="2"></rect><line x1="8" y1="21" x2="16" y2="21"></line><line x1="12" y1="17" x2="12" y2="21"></line></svg>`;
      case "wifi":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12.55a11 11 0 0 1 14.08 0"></path><path d="M1.42 9a16 16 0 0 1 21.16 0"></path><path d="M8.53 16.11a6 6 0 0 1 6.95 0"></path><line x1="12" y1="20" x2="12.01" y2="20"></line></svg>`;
      case "closegame":
        return `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="9"></circle><line x1="9" y1="9" x2="15" y2="15"></line><line x1="15" y1="9" x2="9" y2="15"></line></svg>`;
      case "taskmgr":
        return `<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="16" rx="2"></rect><polyline points="6 14 9 14 11 9 13.5 16 15.5 12 18 12"></polyline></svg>`;
      case "customapp":
        return `<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="3" width="7" height="7" rx="1.5"></rect><rect x="14" y="3" width="7" height="7" rx="1.5"></rect><rect x="3" y="14" width="7" height="7" rx="1.5"></rect><path d="M17.5 14v7M14 17.5h7"></path></svg>`;
      default:
        return "";
    }
  }

  function renderCapabilities(game) {
    const caps = game?.nativeUpscalers || {};
    const tags = [];
    if (caps.hasDlss) tags.push(`<span class="pill-badge blue">DLSS</span>`);
    if (caps.hasDlssG) tags.push(`<span class="pill-badge blue">DLSS-G</span>`);
    if (caps.hasXeSs) tags.push(`<span class="pill-badge">XeSS</span>`);
    if (caps.hasFsr) tags.push(`<span class="pill-badge">FSR</span>`);
    const ac = game?.antiCheat;
    if (ac && ac.riskLevel === "HighRisk") {
      tags.push(`<span class="pill-badge danger">反作弊拦截 · ${esc(ac.detectedSystems?.[0] || "AC")}</span>`);
    } else if (ac && ac.riskLevel === "Warning") {
      tags.push(`<span class="pill-badge warn">存在风控提示</span>`);
    } else {
      tags.push(`<span class="pill-badge">离线可注入</span>`);
    }
    return tags.join("");
  }

  function renderSegmented(attrName, options, currentVal, extraClass = "") {
    return `
      <div class="seg-group ${extraClass}">
        ${options.map((opt) => `
          <button class="seg-btn ${currentVal === opt.value ? "active" : ""}"
                  ${attrName}="${esc(opt.value)}"
                  data-focusable="true">${esc(opt.label)}</button>
        `).join("")}
      </div>
    `;
  }

  function renderSwitch(id, checked) {
    return `
      <button id="${id}" class="cw-switch ${checked ? "on" : ""}" role="switch" aria-checked="${checked}" data-focusable="true">
        <span class="cw-switch-thumb"></span>
      </button>
    `;
  }

  function renderStepSlider({ idPrefix, value, min = 0, displayText = null, disabled = false, muted = false, muteBtnId = null, iconHtml = "" }) {
    const pct = Math.max(min, Math.min(100, Number(value) || 0));
    const text = displayText || (muted ? "静音" : `${pct}%`);
    return `
      <div class="step-slider cc-slider-wrap">
        <button id="${idPrefix}Dec" class="step-btn cc-step-btn" data-focusable="true" ${disabled ? "disabled" : ""} aria-label="减小">−</button>
        <div class="step-track cc-track" data-slider-track="${esc(idPrefix)}">
          <div id="${idPrefix}Fill" class="step-fill cc-fill" style="width:${muted ? 0 : pct}%;"></div>
          ${iconHtml ? `<span class="cc-track-icon" aria-hidden="true">${iconHtml}</span>` : ""}
          <span id="${idPrefix}Val" class="step-val cc-val">${esc(text)}</span>
          <input id="${idPrefix}Range" class="step-range-input" type="range" min="${min}" max="100" step="1" value="${pct}" ${disabled ? "disabled" : ""} aria-label="${esc(idPrefix)}" />
        </div>
        <button id="${idPrefix}Inc" class="step-btn cc-step-btn" data-focusable="true" ${disabled ? "disabled" : ""} aria-label="增大">+</button>
        ${muteBtnId ? `<button id="${muteBtnId}" class="step-btn cc-mute-btn ${muted ? "active" : ""}" data-focusable="true" title="静音切换">${muted ? "静音" : "🔊"}</button>` : ""}
      </div>
    `;
  }

  function renderKeycaps(items) {
    if (!items || !items.length) return `<span class="keycap-pill">未设置</span>`;
    return `<div class="keycap-combo">${items.map((k) => `<span class="keycap-pill">${esc(k)}</span>`).join(`<span class="keycap-plus">+</span>`)}</div>`;
  }

  // ---------------- Console View 1: Quick Control Center (Bento Tile Mode vs Desktop Cockpit Mode) ----------------
  function renderHandheldView() {
    const snap = state.snapshot || {};
    const sys = snap.systemControl || {};
    const hw = sys.hardwareService || {};
    const settings = snap.settings || {};
    const frozen = snap.frozenGames || [];
    const active = getRunningGame();
    const layoutMode = settings.uiLayout === "cockpit" ? "cockpit" : "bento";

    const curTdp = settings.currentTdpWatts || 40;
    const customPresets = (settings.customTdpPresets && settings.customTdpPresets.length)
      ? settings.customTdpPresets
      : [10, 15, 20, 25, 30, 45, 60];
    const flatLock = !!settings.flatPowerLock;
    const tdpFillPct = Math.max(0, Math.min(100, ((curTdp - 8) / (120 - 8)) * 100));

    const fanMode = normalizeFanModeUi(settings.fanMode);
    const manualFanPct = settings.manualFanPercent || 55;

    const hzOptions = buildRefreshOptions(sys, layoutMode === "cockpit");
    const activeRefreshVal = sys.isDynamicRefreshRate ? "drr" : String(sys.refreshRateHz || 120);
    const resOptions = buildResolutionOptions(sys, 4);
    const curRes = `${sys.screenWidth || 1920}x${sys.screenHeight || 1080}`;

    const pfUi = computePowerFlowUi(sys, curTdp);
    const osdLevel = settings.overlayLevel ?? 0;
    const osdPos = settings.overlayPosition || "top-center";
    const osdPosLabel = osdPos === "top-left" ? "左上" : osdPos === "top-right" ? "右上" : "顶中";
    const rtssLimit = sys.rtssInstalled ? (sys.rtssFpsLimit ?? settings.rtssFpsLimit ?? 0) : (settings.rtssFpsLimit ?? 0);
    const rtssInstalled = !!sys.rtssInstalled;
    const customApps = Array.isArray(settings.customQuickActions) ? settings.customQuickActions : [];

    const perGameProfiles = settings.perGameProfiles || {};
    const gamePerf = active ? (perGameProfiles[active.id] || {
      gameId: active.id,
      gameName: active.title,
      enabled: false,
      tdpWatts: curTdp,
      refreshRateHz: 0,
      cpuMaxFreqMhz: 0
    }) : null;

    const hp = getHwProfile();
    const expModeKey = hp.experienceModeKey || "full";
    const manageTdpAndFan = hp.shouldManageTdpAndFan !== false;
    const daemonVer = hw.daemonVersion || 0;
    const expectedDaemonVer = hw.expectedDaemonVersion || 8;
    const hwDriverMissing = hw.serviceRunning && !hw.smuReady;
    const hwNeedsUpgrade = hw.serviceRunning && !hwDriverMissing && daemonVer < expectedDaemonVer;
    const showSvcAlert = manageTdpAndFan && (!hw.serviceRunning || hwDriverMissing || hwNeedsUpgrade);
    const svcAlertText = !hw.serviceRunning
      ? "当前普通用户态运行（开启硬件服务可免 UAC 直控 8–120W 功耗与双风扇）"
      : hwDriverMissing
        ? (hw.lastError || "PawnIO 内核驱动未就绪，请先安装或启动官方 PawnIO 驱动后重试")
        : `检测到新版 PawnIO 硬件协议 v${expectedDaemonVer}（免提权 RTSS 锁帧写入 + 3 秒 TDP 超限快纠），点击右侧可热升级`;
    const svcAlertHtml = !manageTdpAndFan
      ? `
        <div class="bento-svc-strip ${expModeKey === "desktop" ? "is-desktop" : "is-coexist"}">
          <span>${esc(expModeKey === "desktop"
            ? `🖥️ 桌面模式（零驱动运行 · ${hp.desktopSpecSummary || getRealGpuLabel()}）— 专注全系超分、游戏冰箱、独立混音与性能悬浮窗`
            : `🎮 通用掌机模式（${getDisplayModel()}）— 不冲突原厂温控与 TDP，专注超分 / 体感陀螺仪 / 冰箱 / 独立混音`)}</span>
          <button id="btnSwitchExpMode" class="btn btn-sm" data-focusable="true">切换模式</button>
        </div>
      `
      : (!showSvcAlert ? "" : `
        <div class="bento-svc-strip">
          <span>${esc(svcAlertText)}</span>
          <div style="display:flex;gap:6px;flex-shrink:0;">
            ${hwDriverMissing ? `<button id="btnOpenPawnIo" class="btn btn-sm" data-focusable="true">下载 PawnIO</button>` : ""}
            <button id="btnInstallHwSvc" class="btn btn-sm btn-primary" data-focusable="true">${!hw.serviceRunning ? "一键启用直控" : (hwDriverMissing ? "重试启动驱动" : `热升级 v${expectedDaemonVer}`)}</button>
          </div>
        </div>
      `);

    const gyroCfg = getGyroSettings();
    const gyroStatusNow = snap.gyroStatus || {};
    const gyroActiveNow = !!(gyroCfg.mouseEnabled || gyroCfg.dsuEnabled);
    const gyroQuickLabel = gyroActiveNow
      ? `🎯 体感已开 · ${gyroCfg.mouseEnabled ? (gyroCfg.aimOutputTarget === "mouse" ? "鼠标" : (gyroCfg.aimOutputTarget === "right_stick" ? "右摇杆" : "左摇杆")) : ""}${gyroCfg.mouseEnabled && gyroCfg.dsuEnabled ? "+" : ""}${gyroCfg.dsuEnabled ? "DSU" : ""}`
      : (gyroStatusNow.sensorAvailable ? "🎯 体感 IMU 就绪 ▸" : "🎮 体感与按键 ▸");

    const shortGpu = getShortGpuName();
    const biosAutoFan = isBiosAutoFanMode(hw);
    const dmiBoard = hp.dmiBoard || "";
    const biosFanNoteText = dmiBoard
      ? `当前主板（${dmiBoard}）已安全保持 BIOS 自动温控，可复制诊断提交适配`
      : "当前主板已安全保持 BIOS 自动温控，可复制诊断提交适配";
    const pwmPctNow = hw.appliedFanPwm > 0 ? Math.round((hw.appliedFanPwm / 244) * 100) : 0;
    const fanBadgeText = hw.ecReady && hw.fanRpm > 0
      ? `${hw.fanRpm} RPM`
      : (biosAutoFan ? "BIOS 自动温控" : (hw.serviceRunning ? "SMU 就绪" : "待授权"));
    const boostMode = sys.cpuBoostMode || "off";
    const boostBadgeText = boostMode === "off" ? "已关睿频" : (boostMode === "efficient" ? "智能平衡" : "积极满血");
    const savedProfileCount = Object.values(perGameProfiles).filter((p) => p && p.enabled).length;

    const sunSvg = `<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="4"></circle><path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41"></path></svg>`;
    const volSvg = `<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="2"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"></polygon><path d="M15.54 8.46a5 5 0 0 1 0 7.07"></path></svg>`;

    if (layoutMode === "cockpit") {
      const fanCurves = (settings.fanCurves && settings.fanCurves.length) ? settings.fanCurves : getDefaultFanCurves();
      const activeCurve = getActiveFanCurve(settings);
      const maxTemp = Math.max(sys.gpuTempC || 0, sys.cpuTempC || 0);
      const curTempEval = maxTemp > 0 ? maxTemp : 42;
      const curveEvalPct = evaluateFanCurvePct(curTempEval, activeCurve.points);
      const vramUsedGb = ((sys.vramUsedMb || 0) / 1024).toFixed(1);
      const vramTotalGb = sys.vramTotalMb > 0 ? (sys.vramTotalMb / 1024).toFixed(0) : (hp.dedicatedVramMb > 0 ? Math.round(hp.dedicatedVramMb / 1024) : "16");
      const apuBarPct = Math.max(5, Math.min(100, ((sys.apuPowerWatts || 0) / Math.max(15, curTdp)) * 100));
      const sysBarPct = Math.max(6, Math.min(100, ((pfUi.sysDrawNow || 0) / 110) * 100));
      const gpuBarPct = Math.max(5, Math.min(100, sys.gpuUsagePercent || 0));
      const tempBarPct = Math.max(8, Math.min(100, ((maxTemp || 35) / 95) * 100));
      const fanBarPct = Math.max(8, pwmPctNow > 0 ? pwmPctNow : (hw.fanRpm > 0 ? Math.min(100, Math.round((hw.fanRpm / 5200) * 100)) : 18));
      const ramPct = sys.totalRamGb > 0 ? Math.max(8, Math.min(100, Math.round((sys.usedRamGb / sys.totalRamGb) * 100))) : 30;
      const inj = active?.injection;
      const isDesktop = expModeKey === "desktop";

      return `
        <div class="cockpit-home-shell">
          ${svcAlertHtml}
          ${renderFrozenGamesCapsule(frozen, false)}
          <div class="cockpit-telemetry-ribbon ${manageTdpAndFan ? "" : "is-companion"}">
            <div class="ck-cell">
              <div class="ck-cell-top">
                <span class="ck-label">实时帧率</span>
                <span id="ckFpsSub" class="ck-mini-sub">${sys.frameTimeMs > 0 ? `${sys.frameTimeMs.toFixed(1)} ms` : (!manageTdpAndFan ? (sys.rtssRunning ? "RTSS 就绪" : "需 RTSS") : "DX12/VK 就绪")}</span>
              </div>
              <strong id="ckFps" class="ck-val accent-blue">${sys.currentFps > 0 ? `${sys.currentFps} FPS` : "待机"}</strong>
              <div class="ck-meter"><div class="ck-meter-fill blue" style="width:${sys.currentFps > 0 ? Math.min(100, Math.round((sys.currentFps / 120) * 100)) : 12}%;"></div></div>
            </div>

            ${manageTdpAndFan ? `
              <div class="ck-cell">
                <div class="ck-cell-top">
                  <span class="ck-label">APU 封装功耗</span>
                  <span class="ck-mini-sub">上限 ${curTdp}W</span>
                </div>
                <strong id="pfApuVal" class="ck-val">${esc(pfUi.apuPowerText || "-- W")}</strong>
                <div class="ck-meter"><div id="ckApuBar" class="ck-meter-fill teal" style="width:${apuBarPct.toFixed(0)}%;"></div></div>
              </div>

              <div class="ck-cell">
                <div class="ck-cell-top">
                  <span class="ck-label">整机功耗</span>
                  <span id="pfEtaVal" class="ck-mini-sub accent-teal">${esc(pfUi.etaVal)}</span>
                </div>
                <strong id="pfSysVal" class="ck-val">${esc(pfUi.sysVal)}</strong>
                <span id="pfBatVal" style="display:none;">${esc(pfUi.batVal)}</span>
                <span id="pfModeBadge" class="hh-card-badge ${pfUi.modeClass}" style="display:none;">${esc(pfUi.modeText)}</span>
                <div class="ck-meter"><div class="ck-meter-fill teal" style="width:${sysBarPct.toFixed(0)}%;"></div></div>
              </div>
            ` : ""}

            <div class="ck-cell">
              <div class="ck-cell-top">
                <span class="ck-label">${esc(shortGpu)} ${isDesktop ? "显卡" : "核显频率"}</span>
                <span id="ckVramSub" class="ck-mini-sub">显存 ${vramUsedGb}/${vramTotalGb}G</span>
              </div>
              <strong id="ckGpuClk" class="ck-val">${sys.gpuUsagePercent || 0}% · ${sys.gfxClockMhz || 0}MHz</strong>
              <div class="ck-meter"><div id="ckGpuBar" class="ck-meter-fill blue" style="width:${gpuBarPct}%;"></div></div>
            </div>

            <div class="ck-cell">
              <div class="ck-cell-top">
                <span class="ck-label">核心温度 / CPU</span>
                <span id="ckCpuSub" class="ck-mini-sub">CPU ${sys.cpuUsagePercent || 0}%</span>
              </div>
              <strong id="ckTemp" class="ck-val">${formatSpacedTempPair(sys, manageTdpAndFan)}</strong>
              <div class="ck-meter"><div id="ckTempBar" class="ck-meter-fill amber" style="width:${tempBarPct.toFixed(0)}%;"></div></div>
            </div>

            ${manageTdpAndFan ? `
              <div class="ck-cell">
                <div class="ck-cell-top">
                  <span class="ck-label">双风扇转速</span>
                  <span class="ck-mini-sub">${esc(biosAutoFan ? "BIOS 自动温控" : formatFanModeLabel(settings.fanMode))}</span>
                </div>
                <strong id="fanRpmBadge" class="ck-val">${hw.ecReady && hw.fanRpm > 0 ? `${hw.fanRpm} RPM` : fanBadgeText}</strong>
                <div class="ck-meter"><div id="ckFanBar" class="ck-meter-fill teal" style="width:${fanBarPct}%;"></div></div>
              </div>
            ` : `
              <div class="ck-cell">
                <div class="ck-cell-top">
                  <span class="ck-label">${!isDesktop && sys.hasBattery ? "电池续航" : "系统内存"}</span>
                  <span class="ck-mini-sub">${!isDesktop && sys.hasBattery ? esc(pfUi.etaVal) : `共 ${sys.totalRamGb || "--"} GB`}</span>
                </div>
                <strong class="ck-val">${!isDesktop && sys.hasBattery ? `${sys.batteryPercent}%` : `${sys.usedRamGb || "--"} / ${sys.totalRamGb || "--"}G`}</strong>
                <div class="ck-meter"><div class="ck-meter-fill teal" style="width:${!isDesktop && sys.hasBattery ? (sys.batteryPercent || 50) : ramPct}%;"></div></div>
              </div>
            `}
          </div>

          <div class="cockpit-matrix-3">
            <!-- Col 1: Full Power Engine OR Companion Audio Mixer + GPU Status -->
            ${manageTdpAndFan ? `
              <section class="hh-card ck-panel">
                <div class="hh-card-head" style="margin-bottom:0;">
                  <span class="hh-card-title">功耗与睿频</span>
                  <span id="consoleTdpBadge" class="hh-card-badge live">${hw.hwStapmLimitWatts != null ? `PM实读 ${hw.hwStapmLimitWatts.toFixed(0)}W` : `目标 ${curTdp}W`}</span>
                </div>

                <div class="tdp-chip-grid compact">
                  ${customPresets.map((w) => `
                    <button class="tdp-chip-btn ${curTdp === w ? "active" : ""}" data-tdp-watt="${w}" data-focusable="true">${w}W</button>
                  `).join("")}
                </div>

                <div class="ck-tdp-bar">
                  <button id="btnTdpDec" class="step-btn ck-step-h" data-focusable="true">−1W</button>
                  <div class="bento-tdp-track-wrap ck-tdp-track">
                    <div id="tdpTrackFill" class="bento-tdp-track-fill" style="width:${tdpFillPct.toFixed(1)}%;"></div>
                    <span class="bento-tdp-track-hint">滑动直调 8–120W</span>
                    <input id="tdpRangeInput" class="bento-tdp-range-overlay" type="range" min="8" max="120" step="1" value="${curTdp}" aria-label="目标 TDP 滑块" />
                  </div>
                  <input id="tdpNumberInput" class="num-mini-input ck-num-h" type="number" min="8" max="120" value="${curTdp}" aria-label="目标瓦数" />
                  <button id="btnTdpInc" class="step-btn ck-step-h" data-focusable="true">+1W</button>
                </div>

                <div class="ck-group-box">
                  <div class="ck-group-row">
                    <span class="ck-seg-label">CPU 睿频模式</span>
                    ${renderSegmented("data-cpu-boost", [
                      { value: "off", label: "关睿频" },
                      { value: "efficient", label: "平衡" },
                      { value: "aggressive", label: "满血" }
                    ], boostMode, "compact")}
                  </div>
                  <div class="ck-group-row">
                    <div>
                      <span class="ck-seg-label">插拔电自动切功耗</span>
                      <button id="btnEditPowerLinkage" class="ck-muted link-inline-btn" style="margin-left:5px;" data-focusable="true" title="点击前往设置调整离电与插电两档瓦数">电池 ${settings.batteryTdpWatts || 25}W / 插电 ${settings.acTdpWatts || 55}W ▸</button>
                    </div>
                    ${renderSwitch("swPowerLinkage", !!settings.powerLinkageEnabled)}
                  </div>
                  <div class="ck-group-row">
                    <div>
                      <span class="ck-seg-label">稳态功耗锁</span>
                      <span class="ck-muted" style="margin-left:5px;">SPL = sPPT = fPPT</span>
                    </div>
                    ${renderSwitch("swFlatLock", flatLock)}
                  </div>
                </div>

                <div class="ck-chart-widget">
                  <div class="ck-widget-head">
                    <span>60s APU 功耗与核心温度趋势</span>
                    <span id="pmReadbackLine" class="ck-muted">${hw.hwStapmLimitWatts != null ? `SPL ${hw.hwStapmLimitWatts.toFixed(0)}W · fPPT ${(hw.hwFastLimitWatts ?? curTdp).toFixed(0)}W` : `目标 ${curTdp}W`}</span>
                  </div>
                  <div id="ckChartPowerTemp" class="ck-spark-wrap">
                    ${buildSvgChart(sys.apuWattsHistory || [], sys.tempHistory || [], 100, 95, "#2dd4bf", "#fbbf24", "APU W", "Temp °C")}
                  </div>
                </div>
              </section>
            ` : `
              <section class="hh-card ck-panel bento-companion-card ${isDesktop ? "is-desktop" : "is-coexist"}">
                <div class="hh-card-head" style="margin-bottom:0;">
                  <span class="hh-card-title">${isDesktop ? "🖥️ 独立混音与工作台" : "🎮 通用掌机与独立混音"}</span>
                  <span class="hh-card-badge live">${esc(isDesktop ? `${getRealGpuLabel()}${getRealCpuLabel() ? ` · ${getRealCpuLabel()}` : ""}` : (hp.gpuTierLabel || shortGpu))}</span>
                </div>
                <div class="companion-quick-bar">
                  ${isDesktop ? `
                    <button id="btnDesktopQuickFridge" class="btn btn-sm" data-focusable="true">❄️ ${frozen.length > 0 ? `解冻 (${frozen.length})` : "游戏冰箱"}</button>
                    <button id="btnHomeGoOpti" class="btn btn-sm btn-primary" data-go-opti="true" data-focusable="true">超分管家 ▸</button>
                  ` : `
                    <button id="btnCoexistGoGyro" class="btn btn-sm coexist-gyro-pill ${gyroActiveNow ? "is-live" : ""}" data-focusable="true">${esc(gyroQuickLabel)}</button>
                    <button id="btnHomeGoOpti" class="btn btn-sm btn-primary" data-go-opti="true" data-focusable="true">超分管家 ▸</button>
                  `}
                </div>
                ${renderAudioMixerDrawer(false, true)}
                <div class="ck-chart-widget" style="margin-top:auto;">
                  <div class="ck-widget-head">
                    <span>60s GPU & CPU 利用率趋势</span>
                    <span class="ck-muted">${isDesktop ? "纯软件零驱动" : "原厂温控接管"}</span>
                  </div>
                  <div id="svgChartGpuCpu" class="ck-spark-wrap">
                    ${buildSvgChart(sys.gpuUsageHistory || [], sys.cpuUsageHistory || [], 100, 100, "#38bdf8", "#a78bfa", "GPU %", "CPU %")}
                  </div>
                </div>
              </section>
            `}

            <!-- Col 2: Display, Audio, OSD (& Live Dual-Fan only in Full Mode) -->
            <section class="hh-card ck-panel">
              <div class="hh-card-head" style="margin-bottom:0;">
                <span class="hh-card-title">${manageTdpAndFan ? "显示、音量与风扇" : "显示、音量与悬浮窗"}</span>
                <span id="dispRefreshSub" class="ck-muted" title="${esc(sys.primaryMonitorName || "")}">${esc(sys.primaryMonitorName ? `${sys.primaryMonitorName} · ${formatRefreshTag(sys)}` : formatRefreshTag(sys))}</span>
              </div>

              <div class="ck-group-box">
                <div class="ck-group-row">
                  <span class="ck-seg-label">刷新率</span>
                  ${renderSegmented("data-refresh-hz", hzOptions, activeRefreshVal, "compact")}
                </div>
                <div class="ck-group-row">
                  <span class="ck-seg-label">分辨率</span>
                  ${renderSegmented("data-res-mode", resOptions, curRes, "compact")}
                </div>
                <div class="ck-group-row">
                  <div style="display:flex;align-items:center;gap:5px;">
                    <span class="ck-seg-label">悬浮窗</span>
                    <button id="btnCycleOsdPos" class="bento-link-pill" data-focusable="true">${osdPosLabel} ▸</button>
                  </div>
                  <div class="seg-group compact">
                    ${[
                      { v: 0, label: "关闭" },
                      { v: 1, label: "极简" },
                      { v: 2, label: "紧凑" },
                      { v: 3, label: "详细" },
                      { v: 4, label: "图表" }
                    ].map((o) => `
                      <button class="seg-btn ${osdLevel === o.v ? "active" : ""}" data-osd-level="${o.v}" data-focusable="true">${o.label}</button>
                    `).join("")}
                  </div>
                </div>
                <div class="ck-group-row">
                  <div style="display:flex;align-items:center;gap:5px;">
                    <span class="ck-seg-label">RTSS 锁帧</span>
                    ${!rtssInstalled
                      ? `<button class="bento-link-pill" data-rtss-install="true" data-focusable="true">装 RTSS</button>`
                      : (rtssLimit > 0 ? `<button class="hh-card-badge live rtss-badge-btn" data-rtss-custom="true" data-focusable="true" title="点击自定义帧率上限">${rtssLimit} FPS</button>` : "")}
                  </div>
                  <div class="seg-group compact">
                    ${(() => {
                      const rtssPresets = buildRtssCapPresets(sys, false);
                      const isCustom = rtssLimit > 0 && !rtssPresets.includes(rtssLimit);
                      return rtssPresets.map((v) => `
                        <button class="seg-btn ${rtssLimit === v ? "active" : ""}" data-rtss-limit="${v}" data-focusable="true">${v === 0 ? "不限" : v}</button>
                      `).join("") + `<button class="seg-btn ${isCustom ? "active" : ""}" data-rtss-custom="true" data-focusable="true" title="自定义任意锁帧上限 (15–500 FPS)">${isCustom ? `${rtssLimit}✎` : "自定义"}</button>`;
                    })()}
                  </div>
                </div>
              </div>

              <div class="ck-sliders-pair ${isDesktop && !sys.brightnessSupported ? "single-slider" : ""}">
                ${(!isDesktop || sys.brightnessSupported) ? renderStepSlider({
                  idPrefix: "bright",
                  value: sys.brightnessPercent ?? 70,
                  min: 5,
                  displayText: sys.brightnessSupported ? `亮度 ${sys.brightnessPercent}%` : "外接屏",
                  disabled: !sys.brightnessSupported,
                  iconHtml: sunSvg
                }) : ""}
                ${renderStepSlider({
                  idPrefix: "vol",
                  value: sys.volumePercent ?? 50,
                  min: 0,
                  muted: !!sys.isMuted,
                  muteBtnId: "btnToggleMute",
                  iconHtml: volSvg
                })}
              </div>
              ${manageTdpAndFan ? renderAudioMixerDrawer(false) : ""}

              ${manageTdpAndFan ? `
                <div class="ck-fan-widget">
                  <div class="ck-widget-head">
                    <div style="display:flex;align-items:center;gap:6px;">
                      <span>风扇控制</span>
                      <span class="hh-card-badge ${biosAutoFan ? "" : "live"}">${biosAutoFan ? "BIOS 自动温控" : `${curTempEval}°C → ${fanMode === "manual" ? `${manualFanPct}%` : `${curveEvalPct}%`}`}</span>
                    </div>
                    <div class="seg-group compact">
                      ${[
                        { value: "auto", label: "自动静音" },
                        { value: "curve", label: "温控曲线" },
                        { value: "manual", label: "手动定速" }
                      ].map((opt) => {
                        const activeOpt = biosAutoFan ? opt.value === "auto" : fanMode === opt.value;
                        const softDis = biosAutoFan && opt.value !== "auto";
                        return `
                          <button class="seg-btn ${activeOpt ? "active" : ""} ${softDis ? "is-soft-disabled" : ""}" data-fan-mode="${opt.value}" data-focusable="true">${opt.label}</button>
                        `;
                      }).join("")}
                    </div>
                  </div>

                  ${biosAutoFan ? `
                    <div class="bios-fan-note">${esc(biosFanNoteText)}</div>
                  ` : (fanMode === "manual" ? `
                    <div class="ck-fan-manual-body">
                      <div style="display:flex;align-items:center;gap:6px;">
                        <button id="btnFanPctDec" class="step-btn" data-focusable="true">−5%</button>
                        <input id="fanManualRange" class="hh-range" type="range" min="20" max="100" step="1" value="${manualFanPct}" style="flex:1;" />
                        <strong id="fanManualVal" style="min-width:36px;text-align:right;">${manualFanPct}%</strong>
                        <button id="btnFanPctInc" class="step-btn" data-focusable="true">+5%</button>
                      </div>
                      <div style="display:grid;grid-template-columns:repeat(6,1fr);gap:5px;">
                        ${[30, 45, 60, 75, 90, 100].map((p) => `
                          <button class="pill-btn small ${manualFanPct === p ? "active" : ""}" data-fan-quick-pct="${p}" data-focusable="true">${p}%</button>
                        `).join("")}
                      </div>
                    </div>
                  ` : `
                    <div class="ck-fan-curve-body">
                      <div class="ck-curve-pills">
                        ${fanCurves.map((c) => `
                          <button class="bento-link-pill ${activeCurve.id === c.id ? "is-sel" : ""}" data-select-fan-curve="${esc(c.id)}" data-focusable="true">${esc(c.name.split(" ")[0])}</button>
                        `).join("")}
                      </div>
                      <div class="ck-fan-svg-wrap">
                        ${renderFanCurveSvg(activeCurve, curTempEval, curveEvalPct)}
                      </div>
                      <div class="ck-fan-delay-row" style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-top:6px;">
                        <span style="font-size:11px;color:var(--text-muted);" title="避免短时高负载导致风扇频繁变速；温度 ≥82°C 安全红线始终即时响应">响应延迟</span>
                        <div style="display:flex;gap:4px;">
                          ${[0, 3, 5, 8, 10].map((sec) => {
                            const curDelay = typeof settings.fanCurveResponseDelaySeconds === "number" ? settings.fanCurveResponseDelaySeconds : 5;
                            return `<button class="bento-link-pill ${curDelay === sec ? "is-sel" : ""}" data-fan-curve-delay="${sec}" data-focusable="true">${sec === 0 ? "即时" : `${sec}s`}</button>`;
                          }).join("")}
                        </div>
                      </div>
                    </div>
                  `)}
                </div>
              ` : `
                <div class="companion-info-note ${isDesktop ? "is-desktop" : "is-coexist"}">
                  <span>${isDesktop ? "🖥️ 桌面模式：零驱动纯软件驻留，按 Ctrl+Alt+F 一键冻结单机游戏，按 Ctrl+Alt+O 随时呼出侧栏。" : "🎮 通用掌机模式：功耗与风扇交由原厂软件管理，保留完整体感陀螺仪、屏幕键盘、Wi-Fi 与手柄快捷键。"}</span>
                  <button class="btn btn-sm btn-primary" data-go-opti="true" data-focusable="true">前往全系超分管家 ▸</button>
                </div>
              `}
            </section>

            <!-- Col 3: Running Game Status & Quick Actions -->
            <section class="hh-card ck-panel">
              <div class="hh-card-head" style="margin-bottom:0;">
                <span class="hh-card-title">游戏与快捷操作</span>
                <span class="hh-card-badge ${active ? "live" : ""}">${active ? "游戏运行中" : "桌面待命"}</span>
              </div>

              ${active && gamePerf ? `
                <div class="ck-game-hero-box">
                  <div class="ck-game-hero-top">
                    ${active.coverImageUrl
                      ? `<img class="ck-game-poster" src="${esc(active.coverImageUrl)}" alt="" onerror="this.style.display='none'" />`
                      : `<div class="ck-game-poster placeholder">🎮</div>`}
                    <div class="ck-game-hero-meta">
                      <strong class="ck-game-title">${esc(active.title)}</strong>
                      <span class="ck-muted">${inj?.isInjected ? `已注入 ${formatConfigSummary(inj.appliedConfig || state.config, true)}` : `${active.platform} · 原生未注入`}</span>
                    </div>
                    <div style="display:flex;align-items:center;gap:5px;flex-shrink:0;">
                      <button class="pill-btn small active" data-go-opti="true" data-focusable="true">超分 ▸</button>
                      ${renderSwitch("swGamePerfEnabled", !!gamePerf.enabled)}
                    </div>
                  </div>
                  <div class="ck-game-hero-ctrl">
                    ${manageTdpAndFan ? `
                      <div class="bento-inline-stepper">
                        <button id="btnGamePerfTdpDec" class="step-btn" data-focusable="true">−</button>
                        <span>${gamePerf.tdpWatts || curTdp}W</span>
                        <button id="btnGamePerfTdpInc" class="step-btn" data-focusable="true">+</button>
                      </div>
                    ` : `<span class="bento-ctrl-tag">专属刷新率</span>`}
                    ${renderSegmented("data-game-perf-hz", buildGamePerfRefreshOptions(sys, true), String(gamePerf.refreshRateHz || 0), "compact")}
                  </div>
                </div>
              ` : `
                <div class="ck-game-hero-box" style="justify-content:center;gap:6px;">
                  <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
                    <div>
                      <strong style="font-size:13px;">当前处于桌面待命状态</strong>
                      <span class="ck-muted" style="display:block;margin-top:2px;">${manageTdpAndFan ? "启动游戏后可在此绑定独立功耗与刷新率" : "启动游戏后可一键冻结 (Ctrl+Alt+F) 或独立混音"}${savedProfileCount > 0 ? `（已保存 ${savedProfileCount} 款专属方案）` : ""}</span>
                    </div>
                    <button class="pill-btn small active" data-go-opti="true" data-focusable="true">游戏与超分 ▸</button>
                  </div>
                </div>
              `}

              <div class="ck-tools-widget">
                <div class="ck-widget-head">
                  <span>${isDesktop ? "🖥️ 桌面快捷操作" : "掌机快捷操作"}</span>
                  <button class="bento-link-pill" data-open-custom-apps="true" data-focusable="true">自定义程序 (${customApps.length}/4) ⚙</button>
                </div>
                <div class="ck-tools-grid-4 ${isDesktop ? "is-desktop-tools" : ""}">
                  <button class="toolbox-tile compact ${frozen.length > 0 ? "active" : ""}" data-toolbox="toggle_fridge" data-focusable="true">${svgIcon("fridge")}<span>${frozen.length > 0 ? `解冻(${frozen.length})` : "游戏冰箱"}</span></button>
                  ${!isDesktop ? `<button class="toolbox-tile compact" data-toolbox="osk" data-focusable="true">${svgIcon("osk")}<span>屏幕键盘</span></button>` : ""}
                  <button class="toolbox-tile compact" data-toolbox="screenshot" data-focusable="true">${svgIcon("shot")}<span>区域截屏</span></button>
                  ${!isDesktop ? `<button id="btnToolboxMouse" class="toolbox-tile compact ${settings.gamepadMouseModeEnabled ? "active" : ""}" data-focusable="true">${svgIcon("mouse")}<span>手柄鼠标</span></button>` : ""}
                  <button class="toolbox-tile compact" data-toolbox="taskmgr" data-focusable="true">${svgIcon("taskmgr")}<span>任务管理</span></button>
                  <button class="toolbox-tile compact" data-toolbox="task_view" data-focusable="true">${svgIcon("switchwin")}<span>切换窗口</span></button>
                  <button class="toolbox-tile compact" data-toolbox="show_desktop" data-focusable="true">${svgIcon("desktop")}<span>返回桌面</span></button>
                  ${!isDesktop ? `<button id="btnToggleOfflineWifi" class="toolbox-tile compact ${sys.wifiRadioOff ? "active" : ""}" data-focusable="true" ${sys.wifiRadioSupported === false ? "disabled" : ""}>${svgIcon("wifi")}<span>${sys.wifiRadioOff ? "开 Wi-Fi" : "关 Wi-Fi"}</span></button>` : ""}
                  <button id="btnKillGame" class="toolbox-tile compact ${state.killArmed ? "armed" : ""}" data-focusable="true">${svgIcon("closegame")}<span>${state.killArmed ? "确认关闭" : "关闭游戏"}</span></button>
                  ${!isDesktop ? (customApps.length > 0
                    ? `<button class="toolbox-tile compact custom-app-tile" data-custom-app="${esc(customApps[0].id)}" data-focusable="true" title="${esc(customApps[0].path)}">${svgIcon("customapp")}<span>${esc(customApps[0].name)}</span></button>`
                    : `<button class="toolbox-tile compact" data-open-custom-apps="true" data-focusable="true">${svgIcon("customapp")}<span>自定义</span></button>`) : ""}
                </div>
                ${(isDesktop ? customApps.length > 0 : customApps.length > 1) ? `
                  <div class="custom-apps-strip">
                    ${(isDesktop ? customApps : customApps.slice(1)).map((a) => `
                      <button class="custom-app-chip" data-custom-app="${esc(a.id)}" data-focusable="true" title="${esc(a.path)}">${svgIcon("customapp")}<span>${esc(a.name)}</span></button>
                    `).join("")}
                  </div>
                ` : ""}
              </div>
            </section>
          </div>
        </div>
      `;
    }

    // Default Layout: Handheld Bento Tile Deck (adapts cleanly for Desktop Companion & Handheld Coexist!)
    const isDesktopBento = expModeKey === "desktop";
    const vramGbBadge = hp.dedicatedVramMb > 0
      ? `${Math.round(hp.dedicatedVramMb / 1024)} GB 显存`
      : (sys.vramTotalMb > 0 ? `${Math.round(sys.vramTotalMb / 1024)} GB 显存` : "");
    return `
      <div class="bento-home-shell">
        ${svcAlertHtml}
        ${renderFrozenGamesCapsule(frozen, false)}

        <div class="bento-balanced-grid">
          <!-- Left Column: Full TDP Deck (GPD Full) OR Companion GPU + Live WASAPI Audio Mixer Deck (Desktop / Coexist) -->
          <div class="bento-col-left">
            ${manageTdpAndFan ? `
              <section class="hh-card bento-power-card">
                <div class="bento-power-top">
                  <div class="bento-tdp-hero">
                    <span class="bento-eyebrow">TDP 目标封装功耗</span>
                    <div class="bento-tdp-hero-line">
                      <strong id="bentoTdpHeroVal" class="bento-big-watts">${curTdp}</strong>
                      <span class="bento-big-unit">W</span>
                      <span id="consoleTdpBadge" class="hh-card-badge live">${esc(resolveTdpSceneLabel(curTdp))}</span>
                    </div>
                  </div>

                  <div class="bento-live-metrics">
                    <div class="bento-metric">
                      <span class="bento-metric-label">APU 实测</span>
                      <strong id="pfApuVal" class="bento-metric-val">${esc(pfUi.apuPowerText || "-- W")}</strong>
                    </div>
                    <div class="bento-metric">
                      <span class="bento-metric-label">整机功耗</span>
                      <strong id="pfSysVal" class="bento-metric-val">${esc(pfUi.sysVal)}</strong>
                    </div>
                    <div class="bento-metric">
                      <span class="bento-metric-label">供电状态</span>
                      <strong id="pfEtaVal" class="bento-metric-val accent-teal">${esc(pfUi.etaVal)}</strong>
                      <span id="pfBatVal" style="display:none;">${esc(pfUi.batVal)}</span>
                      <span id="pfModeBadge" class="hh-card-badge ${pfUi.modeClass}" style="display:none;">${esc(pfUi.modeText)}</span>
                    </div>
                  </div>
                </div>

                <div class="bento-watt-row">
                  ${customPresets.map((w) => `
                    <button class="bento-watt-chip tdp-chip-btn ${curTdp === w ? "active" : ""}" data-tdp-watt="${w}" data-focusable="true">${w}W</button>
                  `).join("")}
                </div>

                <div class="bento-tdp-slider-bar">
                  <button id="btnTdpDec" class="step-btn bento-step-lg" data-focusable="true" title="降低 1W">−1W</button>
                  <div class="bento-tdp-track-wrap">
                    <div id="tdpTrackFill" class="bento-tdp-track-fill" style="width:${tdpFillPct.toFixed(1)}%;"></div>
                    <span class="bento-tdp-track-hint">滑动调节功耗 (8–120W)</span>
                    <input id="tdpRangeInput" class="bento-tdp-range-overlay" type="range" min="8" max="120" step="1" value="${curTdp}" aria-label="目标 TDP 滑块" />
                  </div>
                  <button id="btnTdpInc" class="step-btn bento-step-lg" data-focusable="true" title="提高 1W">+1W</button>
                </div>

                <div class="bento-power-subbar">
                  <div class="bento-subbar-item">
                    <button id="btnEditPowerLinkage" class="bento-subbar-label link-inline-btn" data-focusable="true" title="点击前往设置修改离电与插电两档固定瓦数">插拔电自动切 (${settings.batteryTdpWatts || 25}W/${settings.acTdpWatts || 55}W) ▸</button>
                    ${renderSwitch("swPowerLinkage", !!settings.powerLinkageEnabled)}
                  </div>
                  <div class="bento-subbar-divider"></div>
                  <div class="bento-subbar-item">
                    <span class="bento-subbar-label" title="锁定 SPL = sPPT = fPPT">稳态功耗锁</span>
                    ${renderSwitch("swFlatLock", flatLock)}
                  </div>
                </div>

                <div class="bento-telemetry-strip">
                  <div class="bento-tele-cell">
                    <span class="bento-tele-label">实时帧率</span>
                    <strong id="bentoLiveFps" class="bento-tele-val accent-blue">${sys.currentFps > 0 ? `${sys.currentFps} FPS` : "桌面待命"}</strong>
                  </div>
                  <div class="bento-tele-cell">
                    <span class="bento-tele-label">核心温度</span>
                    <strong id="bentoLiveTemp" class="bento-tele-val">${formatSpacedTempPair(sys, false)}</strong>
                  </div>
                  <div class="bento-tele-cell">
                    <span class="bento-tele-label">${esc(shortGpu)} 核显</span>
                    <strong id="bentoLiveGpu" class="bento-tele-val">${sys.gpuUsagePercent || 0}% · ${sys.gfxClockMhz || 0}MHz</strong>
                  </div>
                  <div class="bento-tele-cell">
                    <span class="bento-tele-label">双风扇转速</span>
                    <strong id="bentoLiveFan" class="bento-tele-val">${hw.ecReady && hw.fanRpm > 0 ? `${hw.fanRpm} RPM` : (biosAutoFan ? "BIOS 自动温控" : (hw.serviceRunning ? "自动温控" : "待授权"))}</strong>
                  </div>
                </div>
              </section>
            ` : `
              <section class="hh-card bento-companion-card ${isDesktopBento ? "is-desktop" : "is-coexist"}">
                <div class="bento-companion-head">
                  <div>
                    <span class="bento-eyebrow">${isDesktopBento ? "🖥️ 桌面模式 · 零驱动工作台" : "🎮 通用掌机模式 · 保留原厂温控"}</span>
                    <div class="bento-companion-title-row">
                      <strong class="bento-companion-gpu">${esc(getRealGpuLabel())}</strong>
                      ${vramGbBadge ? `<span class="hh-card-badge live">${esc(vramGbBadge)}</span>` : ""}
                      ${isDesktopBento && getRealCpuLabel() ? `<span class="hh-card-badge">${esc(getRealCpuLabel())}</span>` : ""}
                      ${isDesktopBento && getRealRamLabel() ? `<span class="hh-card-badge">${esc(getRealRamLabel())}</span>` : ""}
                    </div>
                  </div>
                  <div class="bento-companion-actions">
                    ${isDesktopBento ? `
                      <button id="btnDesktopQuickFridge" class="btn btn-sm" data-focusable="true">❄️ ${frozen.length > 0 ? `解冻(${frozen.length})` : "一键冻结"}</button>
                    ` : `
                      <button id="btnCoexistGoGyro" class="btn btn-sm coexist-gyro-pill ${gyroActiveNow ? "is-live" : ""}" data-focusable="true">${esc(gyroQuickLabel)}</button>
                    `}
                    <button id="btnHomeGoOpti" class="btn btn-sm btn-primary" data-go-opti="true" data-focusable="true">超分管家 ▸</button>
                  </div>
                </div>

                <div class="bento-telemetry-strip is-3col">
                  <div class="bento-tele-cell">
                    <span class="bento-tele-label">实时帧率</span>
                    <strong id="bentoLiveFps" class="bento-tele-val accent-blue">${sys.currentFps > 0 ? `${sys.currentFps} FPS` : "桌面待命"}</strong>
                  </div>
                  <div class="bento-tele-cell">
                    <span class="bento-tele-label">核心温度</span>
                    <strong id="bentoLiveTemp" class="bento-tele-val">${formatSpacedTempPair(sys, false)}</strong>
                  </div>
                  <div class="bento-tele-cell">
                    <span class="bento-tele-label">${!isDesktopBento && sys.hasBattery ? "电池续航" : "系统内存"}</span>
                    <strong class="bento-tele-val accent-teal">${!isDesktopBento && sys.hasBattery ? `${sys.batteryPercent}% · ${esc(pfUi.etaVal)}` : `${sys.usedRamGb || "--"} / ${sys.totalRamGb || "--"} GB`}</strong>
                  </div>
                </div>

                ${renderAudioMixerDrawer(false, true)}
              </section>
            `}

            <section class="hh-card bento-game-card ${active && gamePerf ? "" : "bento-quicklaunch-card"}">
              ${active && gamePerf ? `
                <div class="bento-game-card-top">
                  ${active.coverImageUrl
                    ? `<img class="bento-game-poster" src="${esc(active.coverImageUrl)}" alt="" onerror="this.style.display='none'" />`
                    : `<div class="bento-game-poster placeholder">🎮</div>`}
                  <div class="bento-game-meta">
                    <div class="bento-game-title-row">
                      <strong class="bento-game-fulltitle">${esc(active.title)}</strong>
                      <span class="hh-card-badge live">正在运行</span>
                    </div>
                    <span class="bento-game-desc">${active.injection?.isInjected
                      ? `已启用超分：${formatConfigSummary(active.injection.appliedConfig || state.config, true)}`
                      : `${active.platform} · ${active.engine || "原生渲染"}`}</span>
                    <span class="bento-game-desc">${gamePerf.enabled
                      ? (manageTdpAndFan
                        ? `专属硬件档已开启（${gamePerf.tdpWatts}W${gamePerf.refreshRateHz === -1 ? " · 动态刷新率" : (gamePerf.refreshRateHz > 0 ? ` · ${gamePerf.refreshRateHz}Hz` : "")}），退出自动恢复全局`
                        : `游戏专属刷新率已开启（${gamePerf.refreshRateHz === -1 ? "动态刷新率" : (gamePerf.refreshRateHz > 0 ? `${gamePerf.refreshRateHz}Hz` : "跟随全局")}），退出自动恢复`)
                      : (manageTdpAndFan ? "开启右侧开关或调整瓦数，即可自动保存当前游戏专属性能档" : (isDesktopBento ? "开启右侧开关即可保存当前游戏的专属刷新率" : "开启右侧开关即可保存当前游戏的专属刷新率与体感策略"))}</span>
                  </div>
                  <div class="bento-game-top-actions">
                    <button class="pill-btn small active" data-go-opti="true" data-focusable="true">超分与插帧 ▸</button>
                    ${renderSwitch("swGamePerfEnabled", !!gamePerf.enabled)}
                  </div>
                </div>

                <div class="bento-game-card-controls">
                  <div class="bento-game-ctrl-left">
                    <span class="bento-ctrl-tag">${manageTdpAndFan ? "专属档位" : "专属刷新率"}</span>
                    ${manageTdpAndFan ? `
                      <div class="bento-inline-stepper">
                        <button id="btnGamePerfTdpDec" class="step-btn" data-focusable="true">−</button>
                        <span>${gamePerf.tdpWatts || curTdp}W</span>
                        <button id="btnGamePerfTdpInc" class="step-btn" data-focusable="true">+</button>
                      </div>
                    ` : ""}
                    ${renderSegmented("data-game-perf-hz", buildGamePerfRefreshOptions(sys, true), String(gamePerf.refreshRateHz || 0), "compact")}
                  </div>
                </div>
              ` : (() => {
                const allGames = snap.games || [];
                const topGames = allGames.slice(0, 3);
                return `
                  <div class="bento-ql-head">
                    <div class="bento-standby-title-group">
                      <span class="hh-card-title">快速启动</span>
                      <span class="bento-inline-sub" style="margin-left:0;">${allGames.length > 0 ? `游戏库 ${allGames.length} 款` : "尚未扫描游戏"}</span>
                    </div>
                    <button id="btnHomeGoLibrary" class="bento-link-pill" data-focusable="true">全部游戏 →</button>
                  </div>
                  ${topGames.length === 0 ? `
                    <div class="bento-ql-empty">
                      <span class="bento-game-desc">暂未发现本地游戏，点击右侧扫描 Steam 与本地游戏库</span>
                      <button id="btnHomeScanGames" class="btn btn-sm btn-primary" data-focusable="true">扫描 Steam 游戏库</button>
                    </div>
                  ` : `
                    <div class="bento-ql-list">
                      ${topGames.map((g) => {
                        const isInj = !!g.injection?.isInjected;
                        return `
                          <div class="bento-ql-row">
                            ${g.coverImageUrl
                              ? `<img class="bento-ql-thumb" src="${esc(g.coverImageUrl)}" alt="" onerror="this.style.display='none'" />`
                              : `<div class="bento-ql-thumb placeholder">🎮</div>`}
                            <div class="bento-ql-meta">
                              <strong class="bento-ql-title">${esc(g.title)}</strong>
                              <span class="pill-badge ${isInj ? "blue" : ""}">${isInj ? "已注入" : "原生"}</span>
                            </div>
                            <div class="bento-ql-actions">
                              <button class="btn btn-sm btn-primary" data-ql-launch="${esc(g.id)}" data-focusable="true">启动</button>
                              <button class="btn btn-sm" data-open-game="${esc(g.id)}" data-focusable="true">超分 ▸</button>
                            </div>
                          </div>
                        `;
                      }).join("")}
                    </div>
                  `}
                `;
              })()}
            </section>
          </div>

          <!-- Right Column: Display & Audio + OSD/RTSS (+ Boost/Fan only in Full Mode) + Toolbox -->
          <div class="bento-col-right">
            <section class="hh-card bento-av-card">
              <div class="bento-av-head">
                <div>
                  <span class="hh-card-title">显示与音量</span>
                  <span id="dispRefreshSub" class="bento-inline-sub" title="${esc(sys.primaryMonitorName || "")}">${esc(sys.primaryMonitorName ? `${sys.primaryMonitorName} · ${formatRefreshTag(sys)}` : formatRefreshTag(sys))}${sys.dynamicRefreshSupported ? " · VRR" : ""}</span>
                </div>
                ${renderSegmented("data-refresh-hz", hzOptions, activeRefreshVal, "compact")}
              </div>
              ${resOptions.length > 1 ? `
                <div class="bento-av-head" style="margin-top:-2px;">
                  <span class="bento-ctrl-title" style="font-size:11px;color:var(--text-secondary);">分辨率</span>
                  ${renderSegmented("data-res-mode", resOptions, curRes, "compact")}
                </div>
              ` : ""}

              <div class="bento-sliders-pair ${isDesktopBento && !sys.brightnessSupported ? "single-slider" : ""}">
                ${(!isDesktopBento || sys.brightnessSupported) ? renderStepSlider({
                  idPrefix: "bright",
                  value: sys.brightnessPercent ?? 70,
                  min: 5,
                  displayText: sys.brightnessSupported ? `亮度 ${sys.brightnessPercent}%` : "外接屏",
                  disabled: !sys.brightnessSupported,
                  iconHtml: sunSvg
                }) : ""}
                ${renderStepSlider({
                  idPrefix: "vol",
                  value: sys.volumePercent ?? 50,
                  min: 0,
                  muted: !!sys.isMuted,
                  muteBtnId: "btnToggleMute",
                  iconHtml: volSvg
                })}
              </div>
              ${manageTdpAndFan ? renderAudioMixerDrawer(false) : ""}
            </section>

            <section class="hh-card bento-modes-card">
              <div class="bento-ctrl-row">
                <div class="bento-ctrl-meta">
                  <span class="bento-ctrl-title">性能悬浮窗</span>
                  <button id="btnCycleOsdPos" class="bento-link-pill" data-focusable="true">停靠: ${osdPosLabel} ▸</button>
                </div>
                <div class="seg-group compact">
                  ${[
                    { v: 0, label: "关闭" },
                    { v: 1, label: "极简" },
                    { v: 2, label: "紧凑" },
                    { v: 3, label: "详细" },
                    { v: 4, label: "图表" }
                  ].map((o) => `
                    <button class="seg-btn ${osdLevel === o.v ? "active" : ""}" data-osd-level="${o.v}" data-focusable="true">${o.label}</button>
                  `).join("")}
                </div>
              </div>

              <div class="bento-ctrl-row">
                <div class="bento-ctrl-meta">
                  <span class="bento-ctrl-title">RTSS 锁帧</span>
                  ${!rtssInstalled
                    ? `<button class="bento-link-pill" data-rtss-install="true" data-focusable="true">安装 RTSS ▸</button>`
                    : `<button class="hh-card-badge ${rtssLimit > 0 ? "live" : ""} rtss-badge-btn" data-rtss-custom="true" data-focusable="true" title="点击自定义帧率上限">${rtssLimit > 0 ? `${rtssLimit} FPS` : "不限帧"}</button>`}
                </div>
                <div class="seg-group compact">
                  ${(() => {
                    const rtssPresets = buildRtssCapPresets(sys, true);
                    const isCustom = rtssLimit > 0 && !rtssPresets.includes(rtssLimit);
                    return rtssPresets.map((v) => `
                      <button class="seg-btn ${rtssLimit === v ? "active" : ""}" data-rtss-limit="${v}" data-focusable="true">${v === 0 ? "不限" : v}</button>
                    `).join("") + `<button class="seg-btn ${isCustom ? "active" : ""}" data-rtss-custom="true" data-focusable="true" title="自定义任意锁帧上限 (15–500 FPS)">${isCustom ? `${rtssLimit}✎` : "自定义"}</button>`;
                  })()}
                </div>
              </div>

              ${manageTdpAndFan ? `
                <div class="bento-ctrl-row">
                  <div class="bento-ctrl-meta">
                    <span class="bento-ctrl-title">CPU 睿频</span>
                    <span class="hh-card-badge ${boostMode !== "off" ? "live" : ""}">${boostBadgeText}</span>
                  </div>
                  ${renderSegmented("data-cpu-boost", [
                    { value: "off", label: "关闭睿频" },
                    { value: "efficient", label: "智能平衡" },
                    { value: "aggressive", label: "积极满血" }
                  ], boostMode, "compact")}
                </div>

                <div class="bento-ctrl-row ${biosAutoFan || fanMode === "manual" ? "has-subnote" : ""}">
                  <div class="bento-ctrl-meta">
                    <span class="bento-ctrl-title">风扇控制</span>
                    <span id="fanRpmBadge" class="hh-card-badge ${hw.ecReady ? "live" : ""}">${fanBadgeText}</span>
                  </div>
                  <div class="seg-group compact">
                    ${[
                      { value: "auto", label: "自动静音" },
                      { value: "curve", label: "温控曲线" },
                      { value: "manual", label: "手动定速" }
                    ].map((opt) => {
                      const activeOpt = biosAutoFan ? opt.value === "auto" : fanMode === opt.value;
                      const softDis = biosAutoFan && opt.value !== "auto";
                      return `
                        <button class="seg-btn ${activeOpt ? "active" : ""} ${softDis ? "is-soft-disabled" : ""}" data-fan-mode="${opt.value}" data-focusable="true">${opt.label}</button>
                      `;
                    }).join("")}
                  </div>
                  ${biosAutoFan ? `
                    <div class="bios-fan-note">${esc(biosFanNoteText)}</div>
                  ` : (fanMode === "manual" ? `
                    <div style="display:flex;align-items:center;gap:6px;margin-top:6px;">
                      <button id="btnFanPctDec" class="step-btn" data-focusable="true">−5%</button>
                      <input id="fanManualRange" class="hh-range" type="range" min="20" max="100" step="1" value="${manualFanPct}" style="flex:1;" />
                      <strong id="fanManualVal" style="font-size:12px;min-width:34px;text-align:right;">${manualFanPct}%</strong>
                      <button id="btnFanPctInc" class="step-btn" data-focusable="true">+5%</button>
                    </div>
                  ` : "")}
                </div>
              ` : ""}
            </section>

            <section class="hh-card bento-toolbox-card">
              <div class="bento-toolbox-head">
                <span class="hh-card-title">${isDesktopBento ? "🖥️ 桌面快捷操作" : "掌机快捷操作"}</span>
                <button class="bento-link-pill" data-open-custom-apps="true" data-focusable="true">自定义程序 (${customApps.length}/4) ⚙</button>
              </div>
              <div class="bento-toolbox-grid ${isDesktopBento ? "is-desktop-tools" : ""}">
                <button class="toolbox-tile bento-action-btn ${frozen.length > 0 ? "active" : ""}" data-toolbox="toggle_fridge" data-focusable="true">${svgIcon("fridge")}<span>${frozen.length > 0 ? `解冻(${frozen.length})` : "游戏冰箱"}</span></button>
                ${!isDesktopBento ? `<button class="toolbox-tile bento-action-btn" data-toolbox="osk" data-focusable="true">${svgIcon("osk")}<span>屏幕键盘</span></button>` : ""}
                <button class="toolbox-tile bento-action-btn" data-toolbox="screenshot" data-focusable="true">${svgIcon("shot")}<span>区域截屏</span></button>
                ${!isDesktopBento ? `<button id="btnToolboxMouse" class="toolbox-tile bento-action-btn ${settings.gamepadMouseModeEnabled ? "active" : ""}" data-focusable="true">${svgIcon("mouse")}<span>手柄鼠标</span></button>` : ""}
                <button class="toolbox-tile bento-action-btn" data-toolbox="taskmgr" data-focusable="true">${svgIcon("taskmgr")}<span>任务管理</span></button>
                <button class="toolbox-tile bento-action-btn" data-toolbox="task_view" data-focusable="true">${svgIcon("switchwin")}<span>切换窗口</span></button>
                <button class="toolbox-tile bento-action-btn" data-toolbox="show_desktop" data-focusable="true">${svgIcon("desktop")}<span>返回桌面</span></button>
                ${!isDesktopBento ? `<button id="btnToggleOfflineWifi" class="toolbox-tile bento-action-btn ${sys.wifiRadioOff ? "active" : ""}" data-focusable="true" ${sys.wifiRadioSupported === false ? "disabled" : ""}>${svgIcon("wifi")}<span>${sys.wifiRadioOff ? "开启 Wi-Fi" : "关闭 Wi-Fi"}</span></button>` : ""}
                <button id="btnKillGame" class="toolbox-tile bento-action-btn ${state.killArmed ? "armed" : ""}" data-focusable="true">${svgIcon("closegame")}<span>${state.killArmed ? "确认关闭" : "关闭游戏"}</span></button>
                ${!isDesktopBento ? (customApps.length > 0
                  ? `<button class="toolbox-tile bento-action-btn custom-app-tile" data-custom-app="${esc(customApps[0].id)}" data-focusable="true" title="${esc(customApps[0].path)}">${svgIcon("customapp")}<span>${esc(customApps[0].name)}</span></button>`
                  : `<button class="toolbox-tile bento-action-btn" data-open-custom-apps="true" data-focusable="true">${svgIcon("customapp")}<span>自定义</span></button>`) : ""}
              </div>
              ${(isDesktopBento ? customApps.length > 0 : customApps.length > 1) ? `
                <div class="custom-apps-strip">
                  ${(isDesktopBento ? customApps : customApps.slice(1)).map((a) => `
                    <button class="custom-app-chip" data-custom-app="${esc(a.id)}" data-focusable="true" title="${esc(a.path)}">${svgIcon("customapp")}<span>${esc(a.name)}</span></button>
                  `).join("")}
                </div>
              ` : ""}
            </section>
          </div>
        </div>
      </div>
    `;
  }

  // ---------------- Console View 3: Deep Hardware Tuning & Live Sensor Monitor ----------------
  function renderMonitorView() {
    const snap = state.snapshot || {};
    const sys = snap.systemControl || {};
    const hw = sys.hardwareService || {};
    const settings = snap.settings || {};
    const level = settings.overlayLevel ?? 0;
    const pos = settings.overlayPosition || "top-center";
    const opacity = settings.overlayOpacity ?? 0.86;
    const osdRenderer = settings.overlayRenderer || "native";
    const rtssInstalled = !!sys.rtssInstalled;
    const rtssRunning = !!sys.rtssRunning;
    const activeBackend = sys.activeOverlayBackend || "native";
    const daemonVer = hw.daemonVersion || 0;
    const vramUsedGb = ((sys.vramUsedMb || 0) / 1024).toFixed(1);
    const vramTotalGb = sys.vramTotalMb > 0 ? (sys.vramTotalMb / 1024).toFixed(0) : "16";
    const sharedGb = ((sys.sharedVramUsedMb || 0) / 1024).toFixed(1);
    const hp = getHwProfile();
    const monManageHw = hp.shouldManageTdpAndFan !== false;
    const fpsText = sys.currentFps > 0 ? `${sys.currentFps} FPS` : "待检测游戏";
    const fpsSubText = sys.frameTimeMs > 0
      ? `${sys.frameTimeMs.toFixed(1)} ms · ETW 无钩子`
      : (!monManageHw
        ? (rtssRunning ? "RTSS 帧率采集就绪" : "启动 RTSS 可采集游戏帧率")
        : (daemonVer >= 3 ? "DX11 / DX12 / Vulkan 就绪" : "升级硬件服务 v4 解锁"));
    const shortGpu = getShortGpuName();
    const biosAutoFan = isBiosAutoFanMode(hw);
    const dmiBoard = hp.dmiBoard || "";
    const biosFanNoteText = dmiBoard
      ? `当前主板（${dmiBoard}）已安全保持 BIOS 自动温控，可复制诊断提交适配`
      : "当前主板已安全保持 BIOS 自动温控，可复制诊断提交适配";
    const curTdp = settings.currentTdpWatts || 40;
    const fanMode = normalizeFanModeUi(settings.fanMode);
    const manualFanPct = settings.manualFanPercent || 55;
    const fanCurves = (settings.fanCurves && settings.fanCurves.length) ? settings.fanCurves : getDefaultFanCurves();
    const activeCurve = getActiveFanCurve(settings);
    const maxTemp = Math.max(sys.gpuTempC || 0, sys.cpuTempC || 0);
    const curTempEval = maxTemp > 0 ? maxTemp : 48;
    const curveEvalPct = evaluateFanCurvePct(curTempEval, activeCurve.points);
    const pwmPctNow = hw.appliedFanPwm > 0 ? Math.round((hw.appliedFanPwm / 244) * 100) : 0;

    const steadyMode = String(settings.steadyEcoMode || "off").toLowerCase();
    const steadyCpuOn = settings.steadyEcoCpuEnabled !== false;
    const steadyBgOn = settings.steadyEcoBackgroundEnabled !== false;
    const steadyPerOn = settings.steadyEcoPeripheralEnabled !== false;
    const steadyEpp = settings.steadyEcoCpuEpp || 70;
    const steadyEppSnap = steadyEpp <= 66 ? "65" : (steadyEpp >= 77 ? "80" : "70");
    const unlockThreeStage = !!settings.unlockThreeStagePower;
    const flatLock = !!settings.flatPowerLock;
    const slowPpt = settings.slowPptWatts || curTdp;
    const fastPpt = settings.fastPptWatts || (flatLock ? curTdp : Math.min(140, curTdp + 2));

    const previewLines = level === 0
      ? ["悬浮窗已关闭（开启后鼠标点击完全穿透）"]
      : level === 1
        ? [`${sys.currentFps > 0 ? `${sys.currentFps} FPS · ` : ""}${monManageHw ? `APU ${sys.apuPowerWatts?.toFixed(1) || "--"}W · C${sys.cpuTempC || "--"}°/G${sys.gpuTempC || "--"}° · ${sys.hasBattery ? `${sys.batteryPercent}%` : "AC"}` : `GPU ${sys.apuPowerWatts?.toFixed(0) || "--"}W · G${sys.gpuTempC || "--"}° · RAM ${sys.usedRamGb || "--"}G`}`]
        : [
            `${getActiveGame()?.title || "HaloDeck"} · ${fpsText}`,
            `${monManageHw ? `APU ${sys.apuPowerWatts?.toFixed(1) || "--"}W` : `GPU ${sys.apuPowerWatts?.toFixed(0) || "--"}W`} · GPU ${sys.gpuUsagePercent || 0}% (${sys.gpuTempC || "--"}°C) · CPU ${sys.cpuUsagePercent || 0}%${monManageHw || (sys.cpuTempC || 0) > 0 ? ` (${sys.cpuTempC || "--"}°C)` : ""}`,
            `VRAM ${vramUsedGb}/${vramTotalGb}G (共享${sharedGb}G) · ${monManageHw ? formatPowerBadge(sys) : `RAM ${sys.usedRamGb || "--"}/${sys.totalRamGb || "--"}G`}`
          ];

    return `
      <div class="page-scroll">
        ${monManageHw ? `
        <!-- Top Row: Fan 5-Point Curve Studio + CPU Sub-Base & 3-Stage Power Precision -->
        <div class="mon-top-grid">
          <div class="hh-card">
            <div class="hh-card-head">
              <span class="hh-card-title">风扇温控曲线</span>
              <span id="fanRpmBadge" class="hh-card-badge ${hw.ecReady ? "live" : ""}">${hw.ecReady && hw.fanRpm > 0 ? `${hw.fanRpm} RPM · PWM ${pwmPctNow}%` : (biosAutoFan ? "BIOS 自动温控" : "EC 待命")}</span>
            </div>

            <div class="fan-mode-pills" style="grid-template-columns:repeat(3,minmax(0,1fr));margin-bottom:8px;">
              ${[
                { value: "auto", label: "EC 自动静音" },
                { value: "curve", label: "温度曲线" },
                { value: "manual", label: "手动定速 %" }
              ].map((opt) => {
                const activeOpt = biosAutoFan ? opt.value === "auto" : fanMode === opt.value;
                const softDis = biosAutoFan && opt.value !== "auto";
                return `
                  <button class="pill-btn ${activeOpt ? "active" : ""} ${softDis ? "is-soft-disabled" : ""}" data-fan-mode="${opt.value}" data-focusable="true">${opt.label}</button>
                `;
              }).join("")}
            </div>
            ${biosAutoFan ? `<div class="bios-fan-note" style="margin-bottom:8px;">${esc(biosFanNoteText)}</div>` : ""}

            ${fanMode === "manual" ? `
              <div class="fan-direct-box is-active">
                <div class="slider-header">
                  <span>定速风扇占空比</span>
                  <div style="display:flex;align-items:center;gap:6px;">
                    <button id="btnFanPctDec" class="step-btn" data-focusable="true">−5%</button>
                    <strong id="fanManualVal">${manualFanPct}%</strong>
                    <button id="btnFanPctInc" class="step-btn" data-focusable="true">+5%</button>
                  </div>
                </div>
                <input id="fanManualRange" class="hh-range" type="range" min="20" max="100" step="1" value="${manualFanPct}" />
                <div class="fan-quick-grid">
                  ${[30, 45, 60, 75, 90, 100].map((p) => `
                    <button class="pill-btn small ${manualFanPct === p ? "active" : ""}" data-fan-quick-pct="${p}" data-focusable="true">${p}%</button>
                  `).join("")}
                </div>
              </div>
            ` : `
              <div class="fan-curve-box is-active" style="margin-bottom:0;">
                <div class="fan-curve-head">
                  <div class="fan-curve-selector" style="margin:0;">
                    ${fanCurves.map((c) => `
                      <button class="pill-btn small ${activeCurve.id === c.id ? "active" : ""}" data-select-fan-curve="${esc(c.id)}" data-focusable="true">${esc(c.name.split(" ")[0])}</button>
                    `).join("")}
                  </div>
                  <div style="display:flex;align-items:center;gap:5px;">
                    <span class="hh-card-badge live" data-fan-curve-live-badge="true">${curTempEval}°C → ${curveEvalPct}%</span>
                    <button id="btnToggleCurveNodes" class="pill-btn small" data-focusable="true">${state.fanNodesOpen ? "收起节点 ▴" : "编辑5点 ▾"}</button>
                  </div>
                </div>
                ${renderFanCurveSvg(activeCurve, curTempEval, curveEvalPct)}
                <div class="fan-delay-row" style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-top:8px;padding-top:8px;border-top:1px solid rgba(255,255,255,0.06);">
                  <span style="font-size:11.5px;color:var(--text-muted);" title="避免打开软件等短时脉冲导致风扇频繁拉转；≥82°C 安全红线始终即时响应">温控响应延迟</span>
                  <div style="display:flex;gap:4px;flex-wrap:wrap;">
                    ${[0, 3, 5, 8, 10].map((sec) => {
                      const curDelay = typeof settings.fanCurveResponseDelaySeconds === "number" ? settings.fanCurveResponseDelaySeconds : 5;
                      return `<button class="pill-btn small ${curDelay === sec ? "active" : ""}" data-fan-curve-delay="${sec}" data-focusable="true">${sec === 0 ? "即时" : `${sec}s`}</button>`;
                    }).join("")}
                  </div>
                </div>
                ${state.fanNodesOpen ? `
                  <div style="display:flex;justify-content:flex-end;gap:6px;margin:6px 0;">
                    <button id="btnAddFanCurve" class="pill-btn small" data-focusable="true">+ 新建曲线</button>
                    ${fanCurves.length > 1 ? `<button id="btnDelFanCurve" class="pill-btn small" data-focusable="true">删除当前</button>` : ""}
                  </div>
                  <div class="fan-node-list">
                    ${(activeCurve.points || []).map((pt, idx) => `
                      <div class="fan-node-row">
                        <span class="fan-node-idx">P${idx + 1}</span>
                        <div class="fan-node-ctrl">
                          <button class="step-btn" data-curve-node-adj="${idx}:tempC:-2" data-focusable="true">−2°</button>
                          <strong>${pt.tempC}°C</strong>
                          <button class="step-btn" data-curve-node-adj="${idx}:tempC:2" data-focusable="true">+2°</button>
                        </div>
                        <span style="color:var(--text-muted);font-size:11px;">→</span>
                        <div class="fan-node-ctrl">
                          <button class="step-btn" data-curve-node-adj="${idx}:fanPercent:-5" data-focusable="true">−5%</button>
                          <strong>${pt.fanPercent}%</strong>
                          <button class="step-btn" data-curve-node-adj="${idx}:fanPercent:5" data-focusable="true">+5%</button>
                        </div>
                      </div>
                    `).join("")}
                  </div>
                ` : ""}
              </div>
            `}
          </div>

          <div class="hh-card mon-cpu-card">
            <div class="hh-card-head">
              <span class="hh-card-title">CPU 睿频与功耗上限</span>
              <span class="hh-card-badge">${esc(sys.cpuTopologyBadge || "单CCD 8核 · 32MB L3")}</span>
            </div>

            <div class="cw-group">
              <div class="cw-row" style="min-height:46px;padding:9px 12px;">
                <div class="cw-row-copy">
                  <span class="cw-row-title">CPU 睿频模式</span>
                  ${sys.cpuBoostSuppressedByThrottleCap
                    ? `<span class="cw-row-sub" style="color:#fbbf24;">⚠ 检测到系统「最大处理器状态」被锁在 ${esc(sys.cpuMaxProcessorStatePercent ?? 99)}%，睿频已被 Windows 拦截；点选「智能平衡 / 积极满血」将自动恢复为 100%</span>`
                    : `<span class="cw-row-sub">掌机游玩建议关闭睿频，降低发热并将功耗预算优先分配给 ${esc(shortGpu)} 核显</span>`}
                </div>
                ${renderSegmented("data-cpu-boost", [
                  { value: "off", label: "关闭睿频" },
                  { value: "efficient", label: "智能平衡" },
                  { value: "aggressive", label: "积极满血" }
                ], sys.cpuBoostMode || "off", "compact")}
              </div>

              <div class="cw-row" style="min-height:46px;padding:9px 12px;">
                <div class="cw-row-copy">
                  <span class="cw-row-title">独立三段功耗调节 (SPL / sPPT / fPPT)</span>
                  <span class="cw-row-sub">${unlockThreeStage ? `独立精调：SPL ${curTdp}W · sPPT ${slowPpt}W · fPPT ${fastPpt}W` : `默认联动：SPL ${curTdp}W · sPPT ${slowPpt}W · fPPT ${fastPpt}W`}</span>
                </div>
                ${renderSwitch("swUnlockThreeStage", unlockThreeStage)}
              </div>

              ${unlockThreeStage ? `
                <div class="cw-disclosure-body" style="padding:9px 12px;">
                  <div class="tdp-three-stage">
                    <div class="stage-row">
                      <span>sPPT 慢速升压</span>
                      <div style="display:flex;align-items:center;gap:6px;">
                        <button class="step-btn" data-stage-step="slow:-1" data-focusable="true">−1</button>
                        <strong id="slowPptVal">${slowPpt} W</strong>
                        <button class="step-btn" data-stage-step="slow:1" data-focusable="true">+1</button>
                      </div>
                    </div>
                    <input id="slowPptRange" class="hh-range" type="range" min="8" max="130" step="1" value="${slowPpt}" />
                    <div class="stage-row" style="margin-top:4px;">
                      <span>fPPT 瞬时峰值</span>
                      <div style="display:flex;align-items:center;gap:6px;">
                        <button class="step-btn" data-stage-step="fast:-1" data-focusable="true">−1</button>
                        <strong id="fastPptVal">${fastPpt} W</strong>
                        <button class="step-btn" data-stage-step="fast:1" data-focusable="true">+1</button>
                      </div>
                    </div>
                    <input id="fastPptRange" class="hh-range" type="range" min="8" max="140" step="1" value="${fastPpt}" />
                  </div>
                </div>
              ` : ""}
            </div>

            <div class="mon-smu-readback">
              <div class="mon-smu-pill">
                <span>PM 实读 SPL</span>
                <strong>${hw.hwStapmLimitWatts != null ? `${hw.hwStapmLimitWatts.toFixed(0)}W` : `${curTdp}W`}</strong>
              </div>
              <div class="mon-smu-pill">
                <span>慢速 sPPT</span>
                <strong>${hw.hwSlowLimitWatts != null ? `${hw.hwSlowLimitWatts.toFixed(0)}W` : `${slowPpt}W`}</strong>
              </div>
              <div class="mon-smu-pill">
                <span>瞬时 fPPT</span>
                <strong>${hw.hwFastLimitWatts != null ? `${hw.hwFastLimitWatts.toFixed(0)}W` : `${fastPpt}W`}</strong>
              </div>
              <div class="mon-smu-pill">
                <span>硬件通道</span>
                <strong>${hw.serviceRunning ? `PawnIO v${daemonVer || 5}` : "待授权"}</strong>
              </div>
            </div>
          </div>
        </div>
        ` : `
        <div class="bento-svc-strip ${hp.experienceModeKey === "desktop" ? "is-desktop" : "is-coexist"}" style="margin-bottom:10px;">
          <span>${esc(hp.experienceModeKey === "desktop"
            ? `🖥️ 桌面模式：已自动隐藏掌机功耗墙与 EC 风扇调校，保留实时传感器监控与游戏内悬浮窗 (OSD)`
            : `🎮 通用掌机模式：功耗与风扇曲线由原厂软件接管，此处保留实时传感器监控与悬浮窗 (OSD)`)}</span>
          <button id="btnSwitchExpMode" class="btn btn-sm" data-focusable="true">切换模式</button>
        </div>
        `}

        <!-- Live Hardware Sensor Matrix -->
        <div class="mon-kpi-grid ${!monManageHw && !(hp.experienceModeKey !== "desktop" && sys.hasBattery) ? "is-companion" : ""}">
          <div class="mon-kpi-card">
            <span class="pf-label">当前游戏帧率</span>
            <span id="kpiFps" class="mon-kpi-val accent-blue">${esc(fpsText)}</span>
            <span id="kpiFpsSub" class="mon-kpi-sub">${esc(fpsSubText)}</span>
          </div>
          ${monManageHw ? `
            <div class="mon-kpi-card">
              <span class="pf-label">APU 封装功耗</span>
              <span id="kpiApuW" class="mon-kpi-val">${sys.apuPowerWatts != null ? `${sys.apuPowerWatts.toFixed(1)} W` : "-- W"}</span>
              <span id="kpiApuSub" class="mon-kpi-sub">设定 ${curTdp}W · ${hw.hwStapmLimitWatts != null ? `PM ${hw.hwStapmLimitWatts.toFixed(0)}W` : "ADL2"}</span>
            </div>
          ` : ""}
          <div class="mon-kpi-card">
            <span class="pf-label">${esc(shortGpu)} 负载与频率</span>
            <span id="kpiGpuLoad" class="mon-kpi-val">${sys.gpuUsagePercent || 0}%</span>
            <span id="kpiGpuSub" class="mon-kpi-sub">${sys.gfxClockMhz || 0} MHz · 显存 ${sys.memClockMhz || 0} MHz</span>
          </div>
          <div class="mon-kpi-card">
            <span class="pf-label">显存占用</span>
            <span id="kpiVram" class="mon-kpi-val">${vramUsedGb} / ${vramTotalGb} GB</span>
            <span id="kpiVramSub" class="mon-kpi-sub">专用 ${sys.vramUsedMb || 0}MB · 共享 ${sharedGb}G</span>
          </div>
          <div class="mon-kpi-card">
            <span class="pf-label">CPU 占用与主频</span>
            <span id="kpiCpuLoad" class="mon-kpi-val">${sys.cpuUsagePercent || 0}%</span>
            <span id="kpiCpuSub" class="mon-kpi-sub">${esc(formatCpuClockSub(sys))}</span>
          </div>
          <div class="mon-kpi-card">
            <span class="pf-label">${!monManageHw && (sys.cpuTempC || 0) <= 0 ? "GPU 温度与功耗" : "CPU / GPU 温度"}</span>
            <span id="kpiCpuTemp" class="mon-kpi-val">${!monManageHw && (sys.cpuTempC || 0) <= 0 ? `GPU ${sys.gpuTempC || "--"}°C` : `CPU ${sys.cpuTempC || "--"}°C`}</span>
            <span id="kpiGpuTempSub" class="mon-kpi-sub">${!monManageHw && (sys.cpuTempC || 0) <= 0 ? (sys.apuPowerWatts > 0 ? `GPU 功耗 ${sys.apuPowerWatts}W` : "CPU 温度需硬件监控驱动") : `GPU ${sys.gpuTempC || "--"}°C${monManageHw ? ` · ${hw.fanRpm || 0} RPM` : ""}`}</span>
          </div>
          <div class="mon-kpi-card">
            <span class="pf-label">系统内存</span>
            <span id="kpiMem" class="mon-kpi-val">${sys.totalRamGb > 0 ? `${sys.usedRamGb} / ${sys.totalRamGb} GB` : "-- GB"}</span>
            <span class="mon-kpi-sub">${getRealRamLabel() ? `${esc(getRealRamLabel())} · ` : ""}提交上限 ${snap.memoryHealth?.commitLimitGb || "--"} GB</span>
          </div>
          ${monManageHw || (hp.experienceModeKey !== "desktop" && sys.hasBattery) ? `
            <div class="mon-kpi-card">
              <span class="pf-label">整机电源状态</span>
              <span id="kpiBat" class="mon-kpi-val" style="font-size:15px;">${esc(formatPowerBadge(sys))}</span>
              <span id="kpiBatSub" class="mon-kpi-sub">${sys.estimatedChargerWatts != null ? `外接输入 ≈ ${sys.estimatedChargerWatts.toFixed(1)}W` : "实时电源估算"}</span>
            </div>
          ` : ""}
        </div>

        <!-- 60s Live Sparklines -->
        <div class="charts-grid ${monManageHw ? "" : "is-single"}">
          ${monManageHw ? `
            <div class="chart-card">
              <div class="hh-card-head" style="margin-bottom:4px;"><span class="hh-card-title">60s APU 功耗 (W) & 温度 (°C)</span></div>
              <div id="svgChartPowerTemp">
                ${buildSvgChart(sys.apuWattsHistory || [], sys.tempHistory || [], 120, 100, "#2dd4bf", "#fbbf24", "APU W", "Temp °C")}
              </div>
            </div>
          ` : ""}
          <div class="chart-card">
            <div class="hh-card-head" style="margin-bottom:4px;"><span class="hh-card-title">60s GPU (%) & CPU (%) 利用率</span></div>
            <div id="svgChartGpuCpu">
              ${buildSvgChart(sys.gpuUsageHistory || [], sys.cpuUsageHistory || [], 100, 100, "#38bdf8", "#a78bfa", "GPU %", "CPU %")}
            </div>
          </div>
        </div>

        ${sys.hasBattery ? (() => {
          const bc = snap.batteryCare || {};
          const healthPctRaw = Number(bc.healthPercent || sys.batteryHealthPercent || 0);
          const healthDisp = healthPctRaw > 0
            ? (healthPctRaw >= 100 ? "100%" : `${healthPctRaw.toFixed(1)}%`)
            : "--";
          const designWh = Number(bc.designWh || sys.batteryDesignWh || 0);
          const fullWh = Number(bc.fullWh || sys.batteryFullWh || 0);
          const capSub = designWh > 0 && fullWh > 0
            ? `${fullWh.toFixed(1)} / ${designWh.toFixed(1)} Wh · ${esc(bc.healthGrade || "正常")}`
            : (fullWh > 0 ? `满充 ${fullWh.toFixed(1)} Wh` : "等待电池信息");
          const cycles = Number(bc.cycleCount ?? sys.batteryCycleCount ?? 0);
          const volt = Number(bc.voltageVolts || sys.voltageVolts || 0);
          const chem = bc.chemistry || sys.batteryChemistry || "Li-Ion";
          const pwrFlowText = sys.powerRuntimeMode === "charging"
            ? `+${(sys.batteryPowerWatts || 0).toFixed(1)} W`
            : (sys.batteryDischargeWatts > 0.3
              ? `-${sys.batteryDischargeWatts.toFixed(1)} W`
              : (sys.isAcOnline ? "0.0 W 旁路" : "待机"));
          const remEnabled = !!(bc.reminderEnabled ?? settings.batteryChargeReminderEnabled);
          const remPct = Number(bc.reminderPercent ?? settings.batteryChargeReminderPercent ?? 80);
          const protEnabled = !!(bc.playProtectEnabled ?? settings.batteryPlayProtectEnabled);
          const protTemp = Number(bc.playProtectMaxTempC ?? settings.batteryPlayProtectMaxTempC ?? 82);
          const protActive = !!bc.playProtectActive;
          const statusLabel = bc.chargingStatusLabel || formatPowerBadge(sys);
          return `
            <div class="hh-card battery-care-card">
              <div class="hh-card-head">
                <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
                  <span class="hh-card-title">🔋 电池养护与智能充电</span>
                  ${protActive ? `<span class="hh-card-badge warn">🛡️ 护电池降载生效中</span>` : ""}
                </div>
                <span id="battCareStatusBadge" class="hh-card-badge ${sys.isAcOnline ? "live" : ""}">${esc(statusLabel)}</span>
              </div>

              <div class="batt-care-metrics">
                <div class="batt-care-cell">
                  <span class="pf-label">电池健康度</span>
                  <strong class="batt-care-val accent-teal">${esc(healthDisp)}</strong>
                  <span class="mon-kpi-sub">${capSub}</span>
                </div>
                <div class="batt-care-cell">
                  <span class="pf-label">循环次数 / 电压</span>
                  <strong class="batt-care-val">${cycles} 次</strong>
                  <span class="mon-kpi-sub">${volt > 0 ? `${volt.toFixed(2)} V · ` : ""}${esc(chem)}</span>
                </div>
                <div class="batt-care-cell">
                  <span class="pf-label">实时充放电功率</span>
                  <strong id="battCarePowerVal" class="batt-care-val accent-blue">${esc(pwrFlowText)}</strong>
                  <span class="mon-kpi-sub">电量 ${sys.batteryPercent}% · 剩余 ${(sys.batteryRemainingWh || 0).toFixed(1)} Wh</span>
                </div>
                <div class="batt-care-cell">
                  <span class="pf-label">硬件限充管理</span>
                  <strong class="batt-care-val" style="font-size:13px;">${bc.isGpdBiosChargeCap ? "BIOS 硬件限充" : "固件旁路管理"}</strong>
                  <div style="margin-top:2px;">
                    ${bc.isGpdBiosChargeCap
                      ? `<button id="btnBatteryRebootBios" class="bento-link-pill" data-focusable="true">重启进 BIOS 设 80% ▸</button>`
                      : `<span class="mon-kpi-sub">支持下方提醒与温控护电池</span>`}
                  </div>
                </div>
              </div>

              <div class="cw-group" style="margin-top:8px;">
                <div class="cw-row" style="min-height:44px;padding:8px 12px;">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">目标电量提醒（充至 ${remPct}% 轻提醒）</span>
                    <span class="cw-row-sub">插电充电达到目标电量时在托盘与界面提醒一次（拔电或掉电后自动重置，不刷屏）</span>
                  </div>
                  <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;justify-content:flex-end;">
                    ${renderSegmented("data-batt-reminder-pct", [
                      { value: "75", label: "75%" },
                      { value: "80", label: "80%" },
                      { value: "85", label: "85%" },
                      { value: "90", label: "90%" }
                    ], String(remPct), "compact")}
                    ${renderSwitch("swBatteryReminder", remEnabled)}
                  </div>
                </div>

                <div class="cw-row" style="min-height:44px;padding:8px 12px;">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">边充边玩护电池联动（核心 ≥ ${protTemp}°C / 供电不足）</span>
                    <span class="cw-row-sub">${bc.canThrottleTdpOnProtect
                      ? "插电充电高热或充电器功率不足倒掉电时，温和下调 5W 功耗保护电池，降温后自动恢复"
                      : "插电高热或充电器供电不足倒掉电时发出养护提醒，降低长期高温充放电损耗"}</span>
                  </div>
                  <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;justify-content:flex-end;">
                    ${renderSegmented("data-batt-protect-temp", [
                      { value: "78", label: "78°C" },
                      { value: "82", label: "82°C" },
                      { value: "86", label: "86°C" }
                    ], String(protTemp), "compact")}
                    ${renderSwitch("swBatteryPlayProtect", protEnabled)}
                  </div>
                </div>
              </div>
            </div>
          `;
        })() : ""}

        <!-- OSD Overlay Position, Opacity & Live Preview -->
        <div class="mon-top-grid">
          <div class="hh-card">
            <div class="hh-card-head">
              <span class="hh-card-title">悬浮窗样式</span>
              <span class="hh-card-badge ${level > 0 ? "live" : ""}">${level === 0 ? "已关闭" : `档位 ${level}${activeBackend === "rtss" ? " · RTSS" : ""}`}</span>
            </div>
            <div class="osd-level-pills" style="margin-bottom:8px;">
              ${[
                { v: 0, label: "关闭" },
                { v: 1, label: "极简" },
                { v: 2, label: "紧凑" },
                { v: 3, label: "详细" },
                { v: 4, label: "图表" }
              ].map((o) => `
                <button class="pill-btn ${level === o.v ? "active" : ""}" data-osd-level="${o.v}" data-focusable="true">${o.label}</button>
              `).join("")}
            </div>
            <div class="cw-group">
              <div class="cw-row" style="min-height:42px;padding:7px 12px;">
                <div class="cw-row-copy">
                  <span class="cw-row-title">悬浮窗显示方式</span>
                  <span class="cw-row-sub">${rtssRunning ? "RTSS 运行中 · 支持独占全屏穿透" : (rtssInstalled ? "已安装 RTSS（未启动）· 点击下方模式自动启动" : "未安装 RTSS · 点击穿透模式将自动安装并启动")}</span>
                </div>
                <div style="display:flex;align-items:center;gap:6px;">
                  ${!rtssRunning && osdRenderer !== "native" ? `<button id="btnEnsureRtss" class="btn btn-sm btn-primary" data-focusable="true">${rtssInstalled ? "启动 RTSS" : "安装 RTSS"}</button>` : ""}
                  ${renderSegmented("data-osd-renderer", [
                    { value: "native", label: "原生悬浮窗" },
                    { value: "auto_rtss", label: "智能回退" },
                    { value: "rtss", label: "RTSS 穿透" }
                  ], osdRenderer, "compact")}
                </div>
              </div>
              <div class="cw-row" style="min-height:40px;padding:7px 12px;">
                <span class="cw-row-title">停靠位置</span>
                ${renderSegmented("data-osd-pos", [
                  { value: "top-left", label: "左上角" },
                  { value: "top-center", label: "顶部居中" },
                  { value: "top-right", label: "右上角" }
                ], pos, "compact")}
              </div>
              <div class="cw-row" style="min-height:40px;padding:7px 12px;">
                <span class="cw-row-title">背景不透明度</span>
                ${renderSegmented("data-osd-opacity", [
                  { value: "0.55", label: "55%" },
                  { value: "0.75", label: "75%" },
                  { value: "0.88", label: "88%" },
                  { value: "1", label: "100%" }
                ], String(opacity >= 0.95 ? 1 : opacity >= 0.82 ? 0.88 : opacity >= 0.65 ? 0.75 : 0.55), "compact")}
              </div>
            </div>
          </div>

          <div class="hh-card">
            <div class="hh-card-head">
              <span class="hh-card-title">悬浮窗实时预览</span>
              <span class="hh-card-badge">${esc(pos)} · ${Math.round(opacity * 100)}%</span>
            </div>
            <div class="osd-preview-box pos-${esc(pos)}">
              <div class="osd-preview-hud" style="opacity:${opacity};">
                ${previewLines.map((line) => `<span>${esc(line)}</span>`).join("")}
              </div>
            </div>
          </div>
        </div>
      </div>
    `;
  }

  function ensureGpdControllerLoaded() {
    if (state.gpdLoaded || state.gpdFetching) return;
    state.gpdFetching = true;
    setTimeout(async () => {
      try {
        const res = await rpc("getGpdController", { forceRefresh: false });
        if (state.snapshot && res) {
          state.snapshot.gpdController = res;
          syncGpdDraft(res);
        }
      } catch {
        // Non-fatal when device disconnected
      } finally {
        state.gpdLoaded = true;
        state.gpdFetching = false;
        if ((!IS_QAM && state.tab === "controls") || (IS_QAM && state.qamTab === "controls")) {
          render();
        }
      }
    }, 30);
  }

  // ---------------- Console View 4: Controller Mapping, Appearance Studio & System Settings ----------------
  function hasPendingGpdChanges(gpd, draft) {
    if (!gpd?.connected) return false;
    const origL4 = resolveGpdSlotState(gpd.l4Mode, gpd.l4Slots, gpd.l4KeyCode, gpd.l4ComboCodes);
    const origR4 = resolveGpdSlotState(gpd.r4Mode, gpd.r4Slots, gpd.r4KeyCode, gpd.r4ComboCodes);
    const comboEq = (a, b) => JSON.stringify(normalizeComboCodesList(a || [])) === JSON.stringify(b || []);
    return (
      origL4.legacyMode0 ||
      origR4.legacyMode0 ||
      draft.l4Key !== origL4.key ||
      draft.r4Key !== origR4.key ||
      !comboEq(draft.l4Combo, origL4.combo) ||
      !comboEq(draft.r4Combo, origR4.combo) ||
      draft.rumble !== (gpd.rumbleLevel ?? 1) ||
      draft.leftDeadzone !== (gpd.leftDeadzone ?? 0) ||
      draft.rightDeadzone !== (gpd.rightDeadzone ?? 0)
    );
  }

  function resolveMirrorInfo(prefix) {
    const clean = String(prefix || "").trim();
    if (!clean) return { id: "direct", label: "GitHub 官方直连", shortLabel: "GitHub 官方直连", prefix: "" };
    const matched = MIRROR_PRESETS.find((p) => p.prefix && p.prefix.toLowerCase() === clean.toLowerCase());
    if (matched) return { id: matched.id, label: matched.label, shortLabel: matched.label, prefix: matched.prefix };
    const host = clean.replace(/^https?:\/\//i, "").replace(/\/.*$/, "");
    return { id: "custom", label: `自定义镜像 · ${host || clean}`, shortLabel: host || clean, prefix: clean };
  }

  function getParentDirPath(filePath, fallback = "%LocalAppData%\\HaloDeck") {
    const raw = String(filePath || "").trim();
    if (!raw) return fallback;
    const idx = Math.max(raw.lastIndexOf("\\"), raw.lastIndexOf("/"));
    return idx > 0 ? raw.slice(0, idx) : fallback;
  }

  function navigateToSettings(subTab = "gamepad") {
    state.tab = "controls";
    state.settingsSubTab = SETTINGS_SUB_TABS.includes(subTab) ? subTab : "gamepad";
    state.activePluginId = null;
    state.mirrorDropdownOpen = false;
    state.focusIndex = 0;
    render();
  }

  async function copyTextToClipboard(text) {
    if (navigator.clipboard?.writeText) {
      await navigator.clipboard.writeText(text);
      return;
    }
    const ta = document.createElement("textarea");
    ta.value = text;
    ta.style.position = "fixed";
    ta.style.opacity = "0";
    document.body.appendChild(ta);
    ta.select();
    document.execCommand("copy");
    ta.remove();
  }

  function buildDiagnosticSummaryText() {
    const snap = state.snapshot || {};
    const sys = snap.systemControl || {};
    const hw = sys.hardwareService || {};
    const settings = snap.settings || {};
    const gpd = snap.gpdController || {};
    const comps = snap.components || [];
    const plugins = snap.plugins || [];
    const installedComps = comps.filter((c) => c.isInstalled).map((c) => `${c.slot}@${c.installedVersion || "ok"}`);
    const enabledPlugins = plugins.filter((p) => p.enabled && p.isValid).map((p) => `${p.id}@${p.version || "?"}`);
    const mirror = resolveMirrorInfo(settings.pluginDownloadMirrorPrefix);
    const vramMb = snap.dedicatedVramMb > 0 ? snap.dedicatedVramMb : (sys.vramTotalMb || 16384);
    const vramTotalGb = (vramMb / 1024).toFixed(0);
    return [
      "=== HaloDeck 环境诊断报告 ===",
      `版本与权限: HaloDeck v${snap.appVersion || "0.6.3"} (${snap.isElevated ? "管理员权限" : "标准用户权限"})`,
      `硬件守护与驱动: HaloDeckHardwareSvc running=${!!hw.serviceRunning} v${hw.daemonVersion || 0} | PawnIO/SMU=${!!hw.smuReady} | EC=${!!hw.ecReady}`,
      `功耗与散热: TDP=${settings.currentTdpWatts || 40}W (PM SPL=${hw.hwStapmLimitWatts ?? "--"}W) | Fan=${settings.fanMode || "auto"} (${hw.fanRpm || 0} RPM)`,
      `显示与显存: ${sys.screenWidth || 1920}x${sys.screenHeight || 1080}@${sys.refreshRateHz || 120}Hz${sys.isDynamicRefreshRate ? " DRR" : ""} | VRAM=${vramTotalGb}GB | RAM=${sys.totalRamGb || "--"}GB`,
      `手柄与菜单键: connected=${!!gpd.connected} FW=X${gpd.firmwareX || "?"}/K${gpd.firmwareK || "?"} | 0xFF00/F13=${settings.interceptPhysicalMenuButton !== false} | Guide=${settings.interceptGuideMenuButton === true}`,
      `核心组件 (${installedComps.length}/${comps.length}, 默认 ${settings.activeOptiScalerSlot || "OptiScalerNightly"}): ${installedComps.join(", ") || "无"}`,
      `社区插件 (${enabledPlugins.length}/${plugins.length} 已启用): ${enabledPlugins.join(", ") || "无"}`,
      `全局下载线路: ${mirror.prefix || "GitHub 官方直连"}`
    ].join("\n");
  }

  function getGyroSettings() {
    const raw = state.snapshot?.settings?.gyro || {};
    const mode = String(raw.mode || "off").toLowerCase();
    let activation = String(raw.activation || "lt").trim();
    let triggerBehavior = String(raw.triggerBehavior || "hold").toLowerCase();
    if (activation.toLowerCase() === "lt_pause") {
      activation = "lt";
      triggerBehavior = "hold_pause";
    }
    if (!activation.toLowerCase().startsWith("vk:")) {
      activation = activation.toLowerCase();
    } else {
      const hex = activation.slice(3).replace(/^0x/i, "").toUpperCase();
      activation = `vk:0x${hex.padStart(2, "0")}`;
    }
    if (!["hold", "hold_pause", "toggle"].includes(triggerBehavior)) triggerBehavior = "hold";
    let aimOutputTarget = String(raw.aimOutputTarget || "mouse").toLowerCase();
    if (!["mouse", "right_stick", "left_stick"].includes(aimOutputTarget)) aimOutputTarget = "mouse";
    const sensX = Math.max(0.1, Math.min(15.0, Number(raw.sensitivityX ?? 1.0) || 1.0));
    const sensY = Math.max(0.1, Math.min(15.0, Number(raw.sensitivityY ?? sensX) || sensX));
    const mouseEnabled = mode === "mouse" || mode === "both";
    const stickEnabled = mouseEnabled && (aimOutputTarget === "right_stick" || aimOutputTarget === "left_stick");
    return {
      mode,
      aimOutputTarget,
      mouseEnabled,
      stickEnabled,
      dsuEnabled: mode === "dsu" || mode === "both",
      triggerBehavior,
      activation,
      horizontalAxis: String(raw.horizontalAxis || "yaw").toLowerCase(),
      sensitivityX: sensX,
      sensitivityY: sensY,
      deadzoneDegPerSec: Math.max(0, Math.min(5.0, Number(raw.deadzoneDegPerSec ?? 0.8) || 0)),
      stickAntiDeadzone: Math.max(0, Math.min(0.45, Number(raw.stickAntiDeadzone ?? 0.15) || 0)),
      stickPassthrough: raw.stickPassthrough !== false,
      smoothing: Math.max(0, Math.min(0.85, Number(raw.smoothing ?? 0.25) || 0)),
      invertX: !!raw.invertX,
      invertY: !!raw.invertY,
      swapXY: raw.swapXY !== false,
      dsuPort: Math.max(1024, Math.min(65535, Number(raw.dsuPort || 26760) || 26760)),
      biasX: Number(raw.biasX || 0),
      biasY: Number(raw.biasY || 0),
      biasZ: Number(raw.biasZ || 0)
    };
  }

  function formatGyroTargetLabel(target) {
    if (target === "right_stick") return "右摇杆";
    if (target === "left_stick") return "左摇杆";
    return "模拟鼠标";
  }

  function composeGyroMode(mouseEnabled, dsuEnabled) {
    if (mouseEnabled && dsuEnabled) return "both";
    if (mouseEnabled) return "mouse";
    if (dsuEnabled) return "dsu";
    return "off";
  }

  function formatGyroTriggerLabel(activation) {
    const act = String(activation || "lt").trim();
    if (/^vk:/i.test(act)) {
      const vk = parseInt(act.slice(3), 16);
      if (!Number.isFinite(vk)) return act;
      if (vk === 0x80) return "F17 (背键)";
      if (vk >= 0x70 && vk <= 0x87) return `F${vk - 0x6F}`;
      if (vk >= 0x41 && vk <= 0x5A) return String.fromCharCode(vk);
      if (vk >= 0x30 && vk <= 0x39) return String.fromCharCode(vk);
      const vkMap = {
        0x08: "Backspace", 0x09: "Tab", 0x0D: "Enter", 0x14: "CapsLock",
        0x20: "Space", 0x21: "PgUp", 0x22: "PgDn", 0x23: "End", 0x24: "Home",
        0x25: "←", 0x26: "↑", 0x27: "→", 0x28: "↓", 0x2C: "PrtSc",
        0x2D: "Insert", 0x2E: "Delete", 0x5B: "LWin", 0x5C: "RWin",
        0xA0: "LShift", 0xA1: "RShift", 0xA2: "LCtrl", 0xA3: "RCtrl",
        0xA4: "LAlt", 0xA5: "RAlt"
      };
      return vkMap[vk] || `VK 0x${vk.toString(16).toUpperCase().padStart(2, "0")}`;
    }
    const padMap = {
      always: "常开", lt: "LT", rt: "RT", lb: "LB", rb: "RB",
      ls: "L3", rs: "R3", a: "手柄 A", b: "手柄 B", x: "手柄 X", y: "手柄 Y",
      start: "Start", back: "Back", dpad_up: "十字 ↑", dpad_down: "十字 ↓",
      dpad_left: "十字 ←", dpad_right: "十字 →"
    };
    return padMap[act.toLowerCase()] || act.toUpperCase();
  }

  function formatGyroBehaviorLabel(behavior, compact = false) {
    if (behavior === "hold_pause") return compact ? "按住暂停" : "按住暂停";
    if (behavior === "toggle") return compact ? "单按开关" : "单按开关";
    return compact ? "按住开启" : "按住开启";
  }

  function detectBackButtonF17Slot(gpd, draft) {
    const l4 = (draft?.l4Key != null && draft.l4Key >= 0 ? draft.l4Key : (gpd?.l4KeyCode ?? gpd?.l4Key)) || 0;
    const r4 = (draft?.r4Key != null && draft.r4Key >= 0 ? draft.r4Key : (gpd?.r4KeyCode ?? gpd?.r4Key)) || 0;
    if (l4 === 0x006C && r4 === 0x006C) return "L4/R4";
    if (l4 === 0x006C) return "L4";
    if (r4 === 0x006C) return "R4";
    return null;
  }

  function formatGyroSensorBadge(status) {
    if (!status?.sensorAvailable) return { text: "未检测到传感器", live: false };
    const name = String(status.sensorName || "");
    const model = /BMI260/i.test(name) ? "BMI260" : (/BMI160/i.test(name) ? "BMI160" : "IMU");
    return { text: `${model} · 就绪`, live: true };
  }

  function formatSignedDegPerSec(val) {
    const num = Number(val) || 0;
    const absText = Math.abs(num).toFixed(1);
    return `${num >= 0 ? "+" : "−"}${absText}°/s`;
  }

  function resolveGyroLiveSummary(gyro, live, st) {
    const isCal = !!(live?.isCalibrating || st?.isCalibrating || state.gyroCalibrating);
    if (isCal) {
      const pct = Math.round(((live?.calibrationProgress ?? st?.calibrationProgress ?? 0) || 0) * 100);
      return { text: `校准中 ${pct}%`, live: true, warn: false };
    }
    if (!gyro.mouseEnabled && gyro.dsuEnabled) {
      const listening = !!(live?.dsuListening ?? st?.dsuListening);
      return { text: listening ? "DSU 广播中" : "DSU 待命", live: listening, warn: false };
    }
    if (gyro.stickEnabled) {
      const vigemOk = !!(live?.viGEmInstalled ?? st?.viGEmInstalled);
      if (!vigemOk) {
        return { text: "缺少 ViGEmBus 驱动", live: false, warn: true };
      }
    }
    if (live?.pausedByUiFocus) {
      return { text: "界面聚焦已暂停 · 切回游戏/桌面生效", live: false, warn: true };
    }
    if (live?.mouseOutputActive) {
      if (gyro.stickEnabled) {
        return { text: `${formatGyroTargetLabel(gyro.aimOutputTarget)}输出中`, live: true, warn: false };
      }
      return { text: gyro.triggerBehavior === "toggle" ? "单按已激活" : "体感瞄准激活", live: true, warn: false };
    }
    if (gyro.activation === "always") return { text: "常开输出中", live: true, warn: false };
    if (gyro.triggerBehavior === "toggle") return { text: "待单按切换", live: false, warn: false };
    if (gyro.triggerBehavior === "hold_pause") return { text: "已暂停输出", live: false, warn: false };
    return { text: "待触发键按下", live: false, warn: false };
  }

  function patchGyroLiveDom(live) {
    if (!live) return;
    const yawEl = document.getElementById("gyroLiveYaw");
    const pitchEl = document.getElementById("gyroLivePitch");
    const rollEl = document.getElementById("gyroLiveRoll");
    const stickEl = document.getElementById("gyroLiveStick");
    if (yawEl) yawEl.textContent = formatSignedDegPerSec(live.yawDegPerSec);
    if (pitchEl) pitchEl.textContent = formatSignedDegPerSec(live.pitchDegPerSec);
    if (rollEl) rollEl.textContent = formatSignedDegPerSec(live.rollDegPerSec);
    if (stickEl) {
      const sxPct = Math.round(((Number(live.stickX) || 0) / 32767) * 100);
      const syPct = Math.round(((Number(live.stickY) || 0) / 32767) * 100);
      stickEl.textContent = `${sxPct >= 0 ? "+" : ""}${sxPct}% / ${syPct >= 0 ? "+" : ""}${syPct}%`;
    }

    const gyro = getGyroSettings();
    const actBadge = document.getElementById("gyroLiveActBadge");
    if (actBadge) {
      const info = resolveGyroLiveSummary(gyro, live, state.snapshot?.gyroStatus);
      actBadge.textContent = tr(info.text);
      actBadge.classList.toggle("live", info.live);
      actBadge.classList.toggle("warn", !!info.warn);
    }

    const dsuLine = document.getElementById("gyroDsuLineText");
    if (dsuLine) {
      const port = live.dsuPort || gyro.dsuPort || 26760;
      const clients = live.dsuClientCount || 0;
      dsuLine.textContent = tr(live.dsuError
        ? `端口异常：${live.dsuError}`
        : `UDP 127.0.0.1:${port} · ${live.dsuListening ? "已监听" : "待命"} · ${clients} 客户端`);
    }

    const calBtn = document.getElementById("btnGyroCalibrate");
    if (calBtn && (live.isCalibrating || state.gyroCalibrating)) {
      const pct = Math.round((live.calibrationProgress || 0) * 100);
      calBtn.textContent = tr(`校准中 ${pct}%...`);
    }
  }

  function shouldPollGyroLive() {
    if (typeof document !== "undefined" && document.hidden) return false;
    const gyro = getGyroSettings();
    if (!gyro.mouseEnabled && !gyro.dsuEnabled) return false;
    if (IS_QAM) return state.qamTab === "controls";
    return state.tab === "controls" && (SETTINGS_SUB_TABS.includes(state.settingsSubTab) ? state.settingsSubTab : "gamepad") === "gamepad";
  }

  function syncGyroLivePolling() {
    const active = shouldPollGyroLive();
    if (!active) {
      if (state.gyroPollTimer) {
        clearInterval(state.gyroPollTimer);
        state.gyroPollTimer = null;
      }
      return;
    }
    if (state.gyroPollTimer) return;

    const tick = async () => {
      if (!shouldPollGyroLive()) {
        syncGyroLivePolling();
        return;
      }
      try {
        const reading = await rpc("getGyroLiveReading");
        if (reading) {
          state.gyroLive = reading;
          patchGyroLiveDom(reading);
        }
      } catch {
        // Ignore transient bridge polling timeouts while UI transitions
      }
    };
    tick();
    state.gyroPollTimer = setInterval(tick, 120);
  }

  function renderGyroConsoleCard(gyro, status, live, gpd, draft) {
    const mouseOn = gyro.mouseEnabled;
    const stickOn = gyro.stickEnabled;
    const dsuOn = gyro.dsuEnabled;
    const anyOn = mouseOn || dsuOn;
    const sensorBadge = formatGyroSensorBadge(status);
    const ratioPct = Math.round(Math.max(0.4, Math.min(1.6, gyro.sensitivityY / Math.max(0.1, gyro.sensitivityX))) * 100);
    const smoothPct = Math.round(gyro.smoothing * 100);
    const antiDzPct = Math.round(gyro.stickAntiDeadzone * 100);
    const liveData = live || {};
    const liveState = resolveGyroLiveSummary(gyro, liveData, status);
    const port = status?.dsuPort || gyro.dsuPort || 26760;
    const dsuListening = !!(liveData.dsuListening ?? status?.dsuListening);
    const dsuClients = liveData.dsuClientCount ?? status?.dsuClientCount ?? 0;
    const dsuErr = liveData.dsuError || status?.dsuError || "";
    const vigemInstalled = !!(liveData.viGEmInstalled ?? status?.viGEmInstalled);
    const vigemConnected = !!(liveData.viGEmConnected ?? status?.viGEmConnected);
    const vigemUserIndex = liveData.viGEmUserIndex ?? status?.viGEmUserIndex;
    const vigemErr = liveData.viGEmError || status?.viGEmError || "";
    const hidHideInstalled = !!(liveData.hidHideInstalled ?? status?.hidHideInstalled);
    const f17Slot = detectBackButtonF17Slot(gpd, draft);
    const triggerLabel = formatGyroTriggerLabel(gyro.activation);
    const isAlways = gyro.activation === "always";
    const sensSliderVal = Math.max(0.2, Math.min(10.0, gyro.sensitivityX));
    const liveStickXPct = Math.round(((Number(liveData.stickX) || 0) / 32767) * 100);
    const liveStickYPct = Math.round(((Number(liveData.stickY) || 0) / 32767) * 100);

    return `
      <div class="hh-card gyro-card ${!anyOn ? "is-off" : "is-on"}">
        <div class="gyro-head-row">
          <div class="gyro-title-wrap">
            <span class="hh-card-title">体感陀螺仪</span>
            <span class="hh-card-badge ${sensorBadge.live ? "live" : ""}">${esc(sensorBadge.text)}</span>
          </div>
          ${anyOn ? `<span class="cw-row-sub">直读机身 IMU · 支持鼠标 / 左摇杆 / 右摇杆与 DSU</span>` : ""}
        </div>

        <div class="cw-group gyro-toggle-group">
          <div class="cw-row" style="min-height:42px;padding:8px 12px;">
            <div class="cw-row-copy">
              <span class="cw-row-title">体感模拟（鼠标 / 左右摇杆）</span>
              <span class="cw-row-sub">给 PC 游戏用：转动掌机模拟鼠标微调准星，或模拟 Xbox 360 左/右摇杆，关闭时不占资源</span>
            </div>
            ${renderSwitch("swGyroMouse", mouseOn)}
          </div>
          <div class="cw-row" style="min-height:42px;padding:8px 12px;">
            <div class="cw-row-copy">
              <span class="cw-row-title">模拟器体感服务 (DSU)</span>
              <span class="cw-row-sub">给 Switch / WiiU 模拟器用（Ryujinx / Yuzu / Cemu / Dolphin）：通过本地 UDP 26760 输出 6 轴体感，不会移动鼠标</span>
            </div>
            ${renderSwitch("swGyroDsu", dsuOn)}
          </div>
        </div>

        ${anyOn ? `
          <div class="gyro-expand-body">
            ${mouseOn ? `
              <div class="gyro-row-block">
                <div class="gyro-target-row">
                  <div class="gyro-axis-left">
                    <span class="gyro-mini-label">输出目标</span>
                    ${renderSegmented("data-gyro-target", [
                      { value: "mouse", label: "模拟鼠标" },
                      { value: "right_stick", label: "右摇杆 (视角)" },
                      { value: "left_stick", label: "左摇杆 (方向)" }
                    ], gyro.aimOutputTarget, "compact")}
                  </div>
                  ${stickOn ? `
                    <div class="gyro-axis-right">
                      <span class="hh-card-badge ${vigemConnected ? "live" : (vigemInstalled ? "" : "warn")}">${vigemConnected
                        ? (vigemUserIndex != null ? `虚拟手柄 P${vigemUserIndex + 1}` : "虚拟手柄已连接")
                        : (vigemInstalled ? "ViGEmBus 就绪" : "需安装 ViGEmBus")}</span>
                    </div>
                  ` : ""}
                </div>

                ${stickOn ? `
                  <div class="gyro-stick-driver-box ${vigemInstalled ? "" : "is-warn"}">
                    ${!vigemInstalled ? `
                      <div class="gyro-stick-driver-top">
                        <div>
                          <span class="cw-row-title">摇杆模拟需要 ViGEmBus 虚拟手柄驱动</span>
                          <span class="cw-row-sub" style="display:block;">安装官方签名驱动 v1.22.0 后，即可把体感直接映射为标准 Xbox 360 左/右摇杆（赛车方向盘推荐左摇杆 + 横滚 Roll）。</span>
                        </div>
                        <div style="display:flex;align-items:center;gap:6px;flex-shrink:0;">
                          <button id="btnInstallViGEmBus" class="btn btn-sm btn-primary" data-focusable="true" ${state.vigemInstalling ? "disabled" : ""}>${state.vigemInstalling ? "下载安装中..." : "一键下载安装 ViGEmBus"}</button>
                          <button id="btnRefreshViGEm" class="btn btn-sm" data-focusable="true">刷新状态</button>
                        </div>
                      </div>
                    ` : `
                      <div class="gyro-stick-driver-top">
                        <div style="min-width:0;">
                          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                            <span class="cw-row-title">虚拟手柄输出策略</span>
                            <span class="hh-card-badge ${hidHideInstalled ? "live" : ""}">${hidHideInstalled ? "HidHide 已安装" : "HidHide 未安装"}</span>
                            ${vigemErr ? `<span class="hh-card-badge warn">${esc(vigemErr)}</span>` : ""}
                          </div>
                          <span class="cw-row-sub" style="display:block;margin-top:2px;">${gyro.stickPassthrough
                            ? "已融合实体按键与陀螺仪到虚拟 Xbox 360；单手柄游戏建议在 HidHide 隐藏实体手柄并放行 HaloDeck.exe 防双输入"
                            : "轻量模式：虚拟手柄仅输出陀螺仪摇杆，不重复发送按键（免双按键冲突，适合支持多手柄合并的游戏）"}</span>
                        </div>
                        <div style="display:flex;align-items:center;gap:6px;flex-shrink:0;flex-wrap:wrap;">
                          <button id="btnGyroStickPassthrough" class="pill-btn small ${gyro.stickPassthrough ? "active" : ""}" data-focusable="true">融合实体按键</button>
                          <button id="btnOpenHidHide" class="btn btn-sm" data-focusable="true">${hidHideInstalled ? "打开 HidHide" : "下载 HidHide ↗"}</button>
                        </div>
                      </div>
                    `}
                  </div>
                ` : ""}

                <div class="gyro-behavior-row">
                  <div class="gyro-axis-left">
                    <span class="gyro-mini-label">触发方式</span>
                    ${renderSegmented("data-gyro-behavior", [
                      { value: "hold", label: "按住开启" },
                      { value: "hold_pause", label: "按住暂停" },
                      { value: "toggle", label: "单按开关" }
                    ], gyro.triggerBehavior, "compact")}
                  </div>
                  <div class="gyro-custom-bind-wrap">
                    <span class="gyro-mini-label">当前触发键</span>
                    <span class="keycap-pill gyro-keycap">${esc(triggerLabel)}</span>
                    <button id="btnRecordGyroTrigger" class="btn btn-sm ${state.gyroRecordingTrigger ? "btn-primary gyro-rec-active" : ""}" data-focusable="true">${state.gyroRecordingTrigger ? "请按手柄或键盘键... (Esc取消)" : "录制按键"}</button>
                    ${gyro.activation !== "lt" ? `<button id="btnResetGyroTrigger" class="btn btn-sm" data-focusable="true" title="重置为 LT">重置</button>` : ""}
                  </div>
                </div>

                <div class="gyro-preset-bar">
                  <span class="gyro-mini-label">快捷预设</span>
                  <div class="gyro-preset-pills">
                    ${[
                      { value: "lt", label: "LT" },
                      { value: "rt", label: "RT" },
                      { value: "lb", label: "LB" },
                      { value: "rb", label: "RB" },
                      { value: "always", label: "常开（无需按键）" }
                    ].map((opt) => `
                      <button class="pill-btn small ${gyro.activation === opt.value ? "active" : ""}" data-gyro-act="${opt.value}" data-focusable="true">${esc(opt.label)}</button>
                    `).join("")}
                    ${f17Slot ? `
                      <button class="pill-btn small gyro-f17-pill ${gyro.activation === "vk:0x80" ? "active" : ""}" data-gyro-act="vk:0x80" data-focusable="true">${esc(f17Slot)} · F17</button>
                    ` : ""}
                  </div>
                </div>

                <span class="cw-row-sub">${f17Slot
                  ? `已检测到 ${esc(f17Slot)} 背键绑定 F17（零冲突专用键），可直接一键选用或录制任意手柄 / 键盘键${isAlways ? "；当前为常开输出模式" : ""}`
                  : "支持录制任意手柄键或键盘键（含 F1–F24 / Shift 等）；推荐在上方 L4 / R4 背键绑定「F17 体感触发」"}</span>
              </div>

              <div class="gyro-slider-grid">
                <div class="gyro-slider-cell">
                  <div class="gyro-slider-label">
                    <span>灵敏度</span>
                    <strong id="gyroSensVal">${gyro.sensitivityX.toFixed(2)}×</strong>
                  </div>
                  <input id="gyroSensRange" class="hh-range gyro-range" type="range" min="0.2" max="10.0" step="0.1" value="${sensSliderVal.toFixed(2)}" style="--pct:${(((sensSliderVal - 0.2) / 9.8) * 100).toFixed(1)}%;" aria-label="陀螺仪灵敏度" />
                </div>
                <div class="gyro-slider-cell">
                  <div class="gyro-slider-label">
                    <span>竖轴比例</span>
                    <strong id="gyroRatioVal">${ratioPct}%</strong>
                  </div>
                  <input id="gyroRatioRange" class="hh-range gyro-range" type="range" min="0.4" max="1.6" step="0.05" value="${(ratioPct / 100).toFixed(2)}" style="--pct:${(((ratioPct / 100 - 0.4) / 1.2) * 100).toFixed(1)}%;" aria-label="陀螺仪竖轴比例" />
                </div>
                <div class="gyro-slider-cell">
                  <div class="gyro-slider-label">
                    <span>平滑滤波</span>
                    <strong id="gyroSmoothVal">${smoothPct}%</strong>
                  </div>
                  <input id="gyroSmoothRange" class="hh-range gyro-range" type="range" min="0" max="0.85" step="0.05" value="${gyro.smoothing.toFixed(2)}" style="--pct:${((gyro.smoothing / 0.85) * 100).toFixed(1)}%;" aria-label="陀螺仪平滑滤波" />
                </div>
                <div class="gyro-slider-cell">
                  <div class="gyro-slider-label">
                    <span>防抖死区</span>
                    <strong id="gyroDeadzoneVal">${gyro.deadzoneDegPerSec.toFixed(1)} °/s</strong>
                  </div>
                  <input id="gyroDeadzoneRange" class="hh-range gyro-range" type="range" min="0" max="4.0" step="0.1" value="${gyro.deadzoneDegPerSec.toFixed(1)}" style="--pct:${((gyro.deadzoneDegPerSec / 4.0) * 100).toFixed(1)}%;" aria-label="陀螺仪防抖死区" />
                </div>
                ${stickOn ? `
                  <div class="gyro-slider-cell gyro-slider-wide">
                    <div class="gyro-slider-label">
                      <span>摇杆抗死区（补偿游戏内默认摇杆死区）</span>
                      <strong id="gyroAntiDzVal">${antiDzPct}%</strong>
                    </div>
                    <input id="gyroAntiDzRange" class="hh-range gyro-range" type="range" min="0" max="0.45" step="0.01" value="${gyro.stickAntiDeadzone.toFixed(2)}" style="--pct:${((gyro.stickAntiDeadzone / 0.45) * 100).toFixed(1)}%;" aria-label="摇杆抗死区" />
                  </div>
                ` : ""}
              </div>

              <div class="gyro-axis-row">
                <div class="gyro-axis-left">
                  <span class="gyro-mini-label">水平映射</span>
                  ${renderSegmented("data-gyro-axis", [
                    { value: "yaw", label: "偏航 Yaw" },
                    { value: "roll", label: "横滚 Roll" },
                    { value: "combined", label: "混合" }
                  ], gyro.horizontalAxis, "compact")}
                </div>
                <div class="gyro-axis-right">
                  <button id="btnGyroInvertX" class="pill-btn small ${gyro.invertX ? "active" : ""}" data-focusable="true">反转 X</button>
                  <button id="btnGyroInvertY" class="pill-btn small ${gyro.invertY ? "active" : ""}" data-focusable="true">反转 Y</button>
                  <button id="btnGyroSwapXY" class="pill-btn small ${gyro.swapXY ? "active" : ""}" data-focusable="true">交换 X/Y</button>
                </div>
              </div>
            ` : ""}

            ${dsuOn ? `
              <div class="gyro-dsu-row">
                <div class="gyro-dsu-copy">
                  <span class="gyro-dsu-dot ${dsuListening && !dsuErr ? "live" : (dsuErr ? "err" : "")}"></span>
                  <div>
                    <span class="cw-row-title">Cemuhook DSU 服务</span>
                    <span id="gyroDsuLineText" class="cw-row-sub" style="display:block;">${esc(dsuErr ? `端口异常：${dsuErr}` : `UDP 127.0.0.1:${port} · ${dsuListening ? "已监听" : "待命"} · ${dsuClients} 客户端`)}</span>
                  </div>
                </div>
                <div class="gyro-dsu-port-wrap">
                  <label for="gyroDsuPortInput" class="gyro-mini-label">端口</label>
                  <input id="gyroDsuPortInput" class="num-mini-input gyro-port-input" type="number" min="1024" max="65535" value="${gyro.dsuPort}" aria-label="DSU UDP 端口" />
                  <button id="btnGyroDsuApply" class="btn btn-sm" data-focusable="true">应用</button>
                </div>
              </div>
            ` : ""}

            <div class="gyro-calib-footer">
              <div class="gyro-posture-strip">
                <span id="gyroLiveActBadge" class="hh-card-badge ${liveState.live ? "live" : (liveState.warn ? "warn" : "")}">${esc(liveState.text)}</span>
                <div class="gyro-posture-axes">
                  <span>偏航 <strong id="gyroLiveYaw">${formatSignedDegPerSec(liveData.yawDegPerSec)}</strong></span>
                  <span>俯仰 <strong id="gyroLivePitch">${formatSignedDegPerSec(liveData.pitchDegPerSec)}</strong></span>
                  <span>横滚 <strong id="gyroLiveRoll">${formatSignedDegPerSec(liveData.rollDegPerSec)}</strong></span>
                  ${stickOn ? `<span>摇杆 <strong id="gyroLiveStick">${liveStickXPct >= 0 ? "+" : ""}${liveStickXPct}% / ${liveStickYPct >= 0 ? "+" : ""}${liveStickYPct}%</strong></span>` : ""}
                </div>
              </div>
              <button id="btnGyroCalibrate" class="btn btn-sm btn-primary" data-focusable="true" ${!status?.sensorAvailable || state.gyroCalibrating ? "disabled" : ""}>${state.gyroCalibrating ? "校准中..." : "平放零漂校准"}</button>
            </div>
          </div>
        ` : ""}
      </div>
    `;
  }

  function renderControlsView() {
    const snap = state.snapshot || {};
    const sys = snap.systemControl || {};
    const hw = sys.hardwareService || {};
    const settings = snap.settings || {};
    const gpd = snap.gpdController || {};
    const draft = state.gpdDraft;
    const sub = SETTINGS_SUB_TABS.includes(state.settingsSubTab) ? state.settingsSubTab : "gamepad";

    ensureGpdControllerLoaded();

    const curVer = snap.appVersion || "0.6.3";
    const upd = snap.latestUpdate;
    const hasUpd = !!(upd && upd.hasUpdate);
    const mirrorInfo = resolveMirrorInfo(settings.pluginDownloadMirrorPrefix);
    const comps = snap.components || [];
    const customExts = snap.customExtensions || [];
    const plugins = snap.plugins || [];
    const activeSlot = settings.activeOptiScalerSlot || "OptiScalerNightly";
    const userDataDir = snap.userDataDirectory || getParentDirPath(snap.settingsFilePath, "C:\\Users\\***\\AppData\\Local\\HaloDeck");
    const logsDir = snap.logDirectory || `${userDataDir}\\logs`;

    const isDesktop = isDesktopCompanionMode();
    const expKeyNow = getHwProfile().experienceModeKey || "full";
    const navIcons = {
      gamepad: isDesktop
        ? `<svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="5" width="20" height="14" rx="2.5"></rect><path d="M6 9h.01M10 9h.01M14 9h.01M18 9h.01M6 13h.01M10 13h.01M14 13h.01M18 13h.01M8 16h8"></path></svg>`
        : `<svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="6" width="20" height="12" rx="5"></rect><path d="M7 12h4M9 10v4"></path><circle cx="15.5" cy="11" r="0.9" fill="currentColor"></circle><circle cx="17.5" cy="13" r="0.9" fill="currentColor"></circle></svg>`,
      system: `<svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="3"></circle><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9c.26.6.85 1 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"></path></svg>`,
      components: `<svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><polygon points="12 2 2 7 12 12 22 7 12 2"></polygon><polyline points="2 17 12 22 22 17"></polyline><polyline points="2 12 12 17 22 12"></polyline></svg>`,
      about: `<svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M21 12a9 9 0 1 1-2.64-6.36"></path><polyline points="21 3 21 9 15 9"></polyline></svg>`,
      community: `<svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M20.84 4.61a5.5 5.5 0 0 0-7.78 0L12 5.67l-1.06-1.06a5.5 5.5 0 0 0-7.78 7.78l1.06 1.06L12 21.23l7.78-7.78 1.06-1.06a5.5 5.5 0 0 0 0-7.78z"></path></svg>`
    };

    const navItems = [
      { id: "gamepad", label: isDesktop ? "快捷键" : "手柄与按键", desc: isDesktop ? "键盘热键 · 侧栏 · 冰箱" : "背键 · 陀螺仪 · 菜单键" },
      { id: "system", label: "外观与系统", desc: isDesktop ? "运行模式 · 主题 · 电源" : "布局 · 主题 · 电源偏好" },
      { id: "components", label: "组件与许可", desc: isDesktop ? "超分内核 · 开源许可" : "驱动 · 超分内核 · 许可" },
      { id: "about", label: "更新与诊断", desc: "版本 · 镜像 · 诊断信息", dot: hasUpd },
      { id: "community", label: "社区与支持", desc: "开源仓库 · 作者主页" }
    ];

    let paneHtml = "";

    if (sub === "gamepad" && isDesktop) {
      const consoleButtons = Array.isArray(settings.consoleGamepadCombo?.buttons) ? settings.consoleGamepadCombo.buttons : ["BACK", "LB"];
      const qamButtons = Array.isArray(settings.qamGamepadCombo?.buttons) ? settings.qamGamepadCombo.buttons : ["BACK", "RB"];
      const osdButtons = Array.isArray(settings.osdGamepadCombo?.buttons) ? settings.osdGamepadCombo.buttons : ["BACK", "Y"];
      const insButtons = Array.isArray(settings.insertGamepadCombo?.buttons) ? settings.insertGamepadCombo.buttons : ["BACK", "START"];
      const qamHotkeyText = settings.qamHotkey?.displayText || "Ctrl + Alt + O";
      const fridgeHkLabel = settings.gameFridgeHotkey?.displayText || "Ctrl + Alt + F";

      paneHtml = `
        <div class="settings-section-head">
          <div>
            <h2>快捷键</h2>
            <p>自定义桌面主控台、快捷侧栏、游戏冰箱、性能悬浮窗与游戏内超分菜单的全局键盘热键</p>
          </div>
          <span class="hh-card-badge live">🖥️ 桌面模式</span>
        </div>

        <div class="hh-card">
          <div class="hh-card-head">
            <span class="hh-card-title">全局键盘热键</span>
            <span class="hh-card-badge">无需管理员即可全局生效</span>
          </div>
          <div class="cw-group">
            <div class="cw-row" style="min-height:44px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">呼出快捷侧栏 (QAM)</span>
                <span class="cw-row-sub">在任意全屏或无边框游戏中呼出右侧伴侣侧栏，支持点击「按一下学习」自定义单键或组合键</span>
              </div>
              <div class="qam-learn-controls">
                <button id="btnHotkeyQam" class="btn btn-sm" data-focusable="true">${esc(qamHotkeyText)}</button>
                <button id="btnLearnQamKey" class="btn btn-sm ${state.learningQamKey ? "btn-primary" : ""}" data-focusable="true">${state.learningQamKey ? `请按快捷键 (${state.learnQamSecLeft || 6}s)...` : "按一下学习"}</button>
                <button id="btnResetQamKey" class="btn btn-sm" data-focusable="true" title="恢复默认 Ctrl + Alt + O">重置</button>
              </div>
            </div>
            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">游戏冰箱一键冻结 (${esc(fridgeHkLabel)})</span>
                <span class="cw-row-sub">老板键 / 临时离开时一键冻结前台单机游戏（静音 + 释放内存 + GPU 归零），再按秒回</span>
              </div>
              ${renderSwitch("swGameFridgeHotkey", settings.enableGameFridgeHotkey !== false)}
            </div>
            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">呼出 / 隐藏桌面主界面</span>
                <span class="cw-row-sub">点击按钮在常用组合键之间循环切换</span>
              </div>
              <button id="btnHotkeyConsole" class="btn btn-sm" data-focusable="true">主界面: ${esc(settings.consoleHotkey?.displayText || "Ctrl + Shift + O")}</button>
            </div>
            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">切换性能悬浮窗 (OSD)</span>
                <span class="cw-row-sub">在极简 / 紧凑 / 详细 / 图表 / 关闭之间循环切换</span>
              </div>
              <button id="btnHotkeyOsd" class="btn btn-sm" data-focusable="true">OSD: ${esc(settings.osdHotkey?.displayText || "Ctrl + Alt + M")}</button>
            </div>
            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">呼出游戏内 OptiScaler 菜单</span>
                <span class="cw-row-sub">向游戏窗口发送 Insert 热键，实时微调超分与插帧参数</span>
              </div>
              <button id="btnHotkeyIns" class="btn btn-sm" data-focusable="true">菜单: ${esc(settings.insertHotkey?.displayText || "Ctrl + Alt + I")}</button>
            </div>
          </div>
        </div>

        <div class="cw-group settings-disclosure-card">
          <button id="btnToggleControlsAdv" class="cw-disclosure-btn" data-focusable="true">
            <span>外接手柄组合键（可选）</span>
            <span style="display:inline-flex;align-items:center;gap:8px;">
              <span class="cw-disclosure-summary">${(snap.connectedControllers || 0) > 0 ? `已连接 ${snap.connectedControllers} 个手柄` : "未连接手柄"} · ${state.controlsAdvancedOpen ? "收起" : "展开"}</span>
              ${svgIcon("chevron")}
            </span>
          </button>
          ${state.controlsAdvancedOpen ? `
            <div class="cw-disclosure-body" style="padding:10px 12px;display:flex;flex-direction:column;gap:10px;">
              <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
                <span class="cw-row-sub">连接外接 Xbox / XInput 手柄时，也可用手柄组合键呼出侧栏、悬浮窗与超分菜单</span>
                <button id="btnResetGamepadCombos" class="btn btn-sm" data-focusable="true">恢复默认组合键</button>
              </div>
              <div class="hotkey-list">
                <div class="hotkey-row">
                  <div class="cw-row-title">打开主界面</div>
                  <div class="comp-actions">
                    ${renderKeycaps(consoleButtons)}
                    <button id="btnRecordConsoleCombo" class="btn btn-sm" data-focusable="true">${state.recordingTarget === "console" ? "请按键..." : "录制"}</button>
                    <button id="btnClearConsoleCombo" class="btn btn-sm" data-focusable="true" ${consoleButtons.length === 0 ? "disabled" : ""}>清除</button>
                  </div>
                </div>
                <div class="hotkey-row">
                  <div class="cw-row-title">呼出快捷侧栏</div>
                  <div class="comp-actions">
                    ${renderKeycaps(qamButtons)}
                    <button id="btnRecordQamCombo" class="btn btn-sm" data-focusable="true">${state.recordingTarget === "qam" ? "请按键..." : "录制"}</button>
                    <button id="btnClearQamCombo" class="btn btn-sm" data-focusable="true" ${qamButtons.length === 0 ? "disabled" : ""}>清除</button>
                  </div>
                </div>
                <div class="hotkey-row">
                  <div class="cw-row-title">切换性能悬浮窗</div>
                  <div class="comp-actions">
                    ${renderKeycaps(osdButtons)}
                    <button id="btnRecordOsdCombo" class="btn btn-sm" data-focusable="true">${state.recordingTarget === "osd" ? "请按键..." : "录制"}</button>
                    <button id="btnClearOsdCombo" class="btn btn-sm" data-focusable="true" ${osdButtons.length === 0 ? "disabled" : ""}>清除</button>
                  </div>
                </div>
                <div class="hotkey-row">
                  <div class="cw-row-title">呼出游戏内超分菜单</div>
                  <div class="comp-actions">
                    ${renderKeycaps(insButtons)}
                    <button id="btnRecordInsCombo" class="btn btn-sm" data-focusable="true">${state.recordingTarget === "insert" ? "请按键..." : "录制"}</button>
                    <button id="btnClearInsCombo" class="btn btn-sm" data-focusable="true" ${insButtons.length === 0 ? "disabled" : ""}>清除</button>
                  </div>
                </div>
              </div>
              <div class="cw-group">
                <div class="cw-row" style="min-height:40px;padding:8px 12px;">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">侧栏开启时屏蔽游戏后台手柄</span>
                    <span class="cw-row-sub">用手柄操作侧栏时避免游戏画面同时误触</span>
                  </div>
                  ${renderSwitch("swMuteGameGamepad", !!settings.muteGameGamepadInOverlay)}
                </div>
              </div>
            </div>
          ` : ""}
        </div>
      `;
    } else if (sub === "gamepad") {
      const consoleButtons = Array.isArray(settings.consoleGamepadCombo?.buttons) ? settings.consoleGamepadCombo.buttons : ["BACK", "LB"];
      const qamButtons = Array.isArray(settings.qamGamepadCombo?.buttons) ? settings.qamGamepadCombo.buttons : ["BACK", "RB"];
      const osdButtons = Array.isArray(settings.osdGamepadCombo?.buttons) ? settings.osdGamepadCombo.buttons : ["BACK", "Y"];
      const insButtons = Array.isArray(settings.insertGamepadCombo?.buttons) ? settings.insertGamepadCombo.buttons : ["BACK", "START"];
      const interceptOsk = settings.interceptPhysicalOskButton !== false;
      const interceptMenuBtn = settings.interceptPhysicalMenuButton !== false;
      const interceptGuideBtn = !!settings.interceptGuideMenuButton;
      const dirtyGpd = hasPendingGpdChanges(gpd, draft);
      const displayModel = getDisplayModel();
      const hasGpdBackKeys = supportsGpdBackKeysUi(gpd);
      const qamHotkeyText = settings.qamHotkey?.displayText || "Ctrl + Alt + O";

      paneHtml = `
        <div class="settings-section-head">
          <div>
            <h2>手柄与按键</h2>
            <p>自定义实体背键映射、马达震动强度与机身快捷键行为</p>
          </div>
          <span class="hh-card-badge ${gpd.connected ? "live" : ""}">${hasGpdBackKeys
            ? (gpd.connected ? `已连接 · FW X${gpd.firmwareX || "?"}${gpd.firmwareK ? ` / K${gpd.firmwareK}` : ""}` : "未检测到手柄")
            : "通用兼容模式"}</span>
        </div>

        ${hasGpdBackKeys ? `
        <div class="hh-card">
          <div class="hh-card-head">
            <span class="hh-card-title">L4 / R4 实体背键与马达震动</span>
            <div style="display:flex;align-items:center;gap:6px;">
              <button id="btnResetGpdFactory" class="btn btn-sm" data-focusable="true" ${!gpd.connected || state.gpdSaving ? "disabled" : ""} title="清空 L4/R4 映射并恢复原厂震动与死区">恢复原厂</button>
              <button id="btnReadGpd" class="btn btn-sm" data-focusable="true" ${state.gpdSaving ? "disabled" : ""}>刷新读取</button>
              <button id="btnSaveGpd" class="btn btn-sm btn-primary" data-focusable="true" ${!gpd.connected || state.gpdSaving ? "disabled" : ""}>${state.gpdSaving ? "写入中..." : (dirtyGpd ? "应用修改到手柄" : "应用到手柄")}</button>
            </div>
          </div>

          <div class="settings-backkey-grid">
            ${gpd.connected && gpd.firmwareHasLeftAltBug ? `
              <div style="grid-column:1 / -1;font-size:11.5px;line-height:1.45;padding:7px 10px;border-radius:8px;background:rgba(245,158,11,0.12);border:1px solid rgba(245,158,11,0.35);color:#fcd34d;">
                ⚠ 检测到手柄键盘固件为较旧的 K${esc(gpd.firmwareK)}，该版本存在将组合键中的 Left Alt (0xE2) 硬件错发为 Ctrl 的已知原厂 Bug；建议升级至官方 K1.08+ 固件（或暂用 RAlt 替代）。
              </div>
            ` : ""}
            <div class="backkey-slot-row">
              <div class="backkey-slot-meta">
                <strong>L4 左背键</strong>
                <span>硬件当前：${esc(gpd.l4KeyLabel || "未映射")}</span>
              </div>
              <div class="comp-actions">
                <span id="l4SlotBadge" class="pill-badge">${esc(resolveBackSlotLabel(draft.l4Key, draft.l4Combo))}</span>
                <button id="btnPickL4" class="btn btn-sm" data-focusable="true">修改 ▸</button>
              </div>
            </div>
            <div class="backkey-slot-row">
              <div class="backkey-slot-meta">
                <strong>R4 右背键</strong>
                <span>硬件当前：${esc(gpd.r4KeyLabel || "未映射")}</span>
              </div>
              <div class="comp-actions">
                <span id="r4SlotBadge" class="pill-badge">${esc(resolveBackSlotLabel(draft.r4Key, draft.r4Combo))}</span>
                <button id="btnPickR4" class="btn btn-sm" data-focusable="true">修改 ▸</button>
              </div>
            </div>
          </div>

          ${(draft.r4Key === 0x0069 || draft.l4Key === 0x006A || draft.l4Key === 0x0069 || draft.r4Key === 0x006A) ? `
            <div class="bento-svc-strip" style="margin-top:8px;">
              <span>⚡ 检测到旧版 F14 / F15 背键映射；建议一键升级为零冲突 F18（帧率窗）/ F19（超分菜单），彻底避免与 Win 5 固件幽灵键串键。</span>
              <button id="btnUpgradeLegacyFnBackKeys" class="btn btn-sm btn-primary" data-focusable="true" ${!gpd.connected || state.gpdSaving ? "disabled" : ""}>一键升级零冲突键</button>
            </div>
          ` : ""}

          <div class="cw-group" style="margin-top:10px;">
            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">马达震动强度</span>
                <span class="cw-row-sub">写入手柄主板固件，游戏内实时生效</span>
              </div>
              ${renderSegmented("data-gpd-rumble", [
                { value: "0", label: "关闭" },
                { value: "1", label: "柔和" },
                { value: "2", label: "强劲" }
              ], String(draft.rumble), "compact")}
            </div>
          </div>
        </div>
        ` : `
        <div class="hh-card compat-fallback-card">
          <div class="hh-card-head">
            <span class="hh-card-title">机身背键与主板震动</span>
            <span class="hh-card-badge">通用兼容模式</span>
          </div>
          <p class="compat-fallback-copy">当前机型（${esc(displayModel)}）暂未接入厂商背键协议，超分 / 功耗 / 悬浮窗 / 陀螺仪 / 侧栏与插件均可正常使用。</p>
          <div class="compat-fallback-actions">
            <button class="btn btn-sm btn-primary" data-run-hw-probe="true" data-focusable="true">运行只读探针</button>
            <button id="btnCopyCompatDiag" class="btn btn-sm" data-focusable="true">复制诊断帮助适配</button>
            <button id="btnReadGpd" class="btn btn-sm" data-focusable="true" ${state.gpdSaving ? "disabled" : ""}>仍尝试读取 GPD V2</button>
          </div>
        </div>
        `}

        <div class="hh-card">
          <div class="hh-card-head">
            <span class="hh-card-title">机身按键</span>
            <button id="btnTestOsk" class="btn btn-sm btn-primary" data-focusable="true">呼出屏幕键盘</button>
          </div>

          <div class="cw-group">
            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">机身切换鼠标键呼出侧栏</span>
                <span class="cw-row-sub">短按机身切换鼠标键直接呼出或收起 HaloDeck 快捷侧栏，不占用手柄 Menu 键</span>
              </div>
              ${renderSwitch("swPhysicalMenuQam", interceptMenuBtn)}
            </div>
            <div class="cw-row" style="min-height:44px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">自定义侧栏快捷键</span>
                <span class="cw-row-sub">适配 Win Max 3 / Ally / Legion Go 等任意掌机：点「按一下学习」按下机身快捷键或组合键即可呼出侧栏</span>
              </div>
              <div class="qam-learn-controls">
                <span id="qamHotkeyPill" class="pill-badge blue">${esc(qamHotkeyText)}</span>
                <button id="btnLearnQamKey" class="btn btn-sm ${state.learningQamKey ? "btn-primary" : ""}" data-focusable="true">${state.learningQamKey ? `请按快捷键 (${state.learnQamSecLeft || 6}s)...` : "按一下学习"}</button>
                <button id="btnResetQamKey" class="btn btn-sm" data-focusable="true" title="恢复默认 Ctrl + Alt + O">重置</button>
              </div>
            </div>
            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">机身键盘键呼出屏幕键盘</span>
                <span class="cw-row-sub">按下机身键盘键时呼出 Windows 触摸与手柄虚拟键盘</span>
              </div>
              ${renderSwitch("swInterceptOsk", interceptOsk)}
            </div>
            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">侧栏开启时屏蔽游戏后台手柄</span>
                <span class="cw-row-sub">操作快捷侧栏时隔离游戏端手柄响应，避免菜单与游戏画面同时误触</span>
              </div>
              ${renderSwitch("swMuteGameGamepad", !!settings.muteGameGamepadInOverlay)}
            </div>
          </div>
        </div>

        ${renderGyroConsoleCard(getGyroSettings(), snap.gyroStatus || {}, state.gyroLive, gpd, draft)}

        <div class="cw-group settings-disclosure-card">
          <button id="btnToggleControlsAdv" class="cw-disclosure-btn" data-focusable="true">
            <span>高级：组合快捷键、键盘热键、死区与 F14–F16</span>
            <span style="display:inline-flex;align-items:center;gap:8px;">
              <span class="cw-disclosure-summary">死区 L ${draft.leftDeadzone} / R ${draft.rightDeadzone} · ${state.controlsAdvancedOpen ? "收起" : "展开"}</span>
              ${svgIcon("chevron")}
            </span>
          </button>
          ${state.controlsAdvancedOpen ? `
            <div class="cw-disclosure-body" style="padding:10px 12px;display:flex;flex-direction:column;gap:10px;">
              <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
                <span class="cw-row-sub">自定义手柄组合键快速呼出主界面、侧栏、悬浮窗与超分菜单</span>
                <button id="btnResetGamepadCombos" class="btn btn-sm" data-focusable="true">恢复默认组合键</button>
              </div>
              <div class="hotkey-list">
                <div class="hotkey-row">
                  <div class="cw-row-title">打开主界面</div>
                  <div class="comp-actions">
                    ${renderKeycaps(consoleButtons)}
                    <button id="btnRecordConsoleCombo" class="btn btn-sm" data-focusable="true">${state.recordingTarget === "console" ? "请按键..." : "录制"}</button>
                    <button id="btnClearConsoleCombo" class="btn btn-sm" data-focusable="true" ${consoleButtons.length === 0 ? "disabled" : ""}>清除</button>
                  </div>
                </div>
                <div class="hotkey-row">
                  <div class="cw-row-title">呼出快捷侧栏</div>
                  <div class="comp-actions">
                    ${renderKeycaps(qamButtons)}
                    <button id="btnRecordQamCombo" class="btn btn-sm" data-focusable="true">${state.recordingTarget === "qam" ? "请按键..." : "录制"}</button>
                    <button id="btnClearQamCombo" class="btn btn-sm" data-focusable="true" ${qamButtons.length === 0 ? "disabled" : ""}>清除</button>
                  </div>
                </div>
                <div class="hotkey-row">
                  <div class="cw-row-title">切换性能悬浮窗</div>
                  <div class="comp-actions">
                    ${renderKeycaps(osdButtons)}
                    <button id="btnRecordOsdCombo" class="btn btn-sm" data-focusable="true">${state.recordingTarget === "osd" ? "请按键..." : "录制"}</button>
                    <button id="btnClearOsdCombo" class="btn btn-sm" data-focusable="true" ${osdButtons.length === 0 ? "disabled" : ""}>清除</button>
                  </div>
                </div>
                <div class="hotkey-row">
                  <div class="cw-row-title">呼出游戏内超分菜单</div>
                  <div class="comp-actions">
                    ${renderKeycaps(insButtons)}
                    <button id="btnRecordInsCombo" class="btn btn-sm" data-focusable="true">${state.recordingTarget === "insert" ? "请按键..." : "录制"}</button>
                    <button id="btnClearInsCombo" class="btn btn-sm" data-focusable="true" ${insButtons.length === 0 ? "disabled" : ""}>清除</button>
                  </div>
                </div>
              </div>
              <div class="cw-group">
                <div class="cw-row" style="min-height:40px;padding:8px 12px;">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">手柄 Menu / Guide 键呼出侧栏</span>
                    <span class="cw-row-sub">默认关闭；开启后单独短按手柄 Menu / Guide 键也可呼出侧栏（保留长按与组合键功能）</span>
                  </div>
                  ${renderSwitch("swInterceptGuideBtn", interceptGuideBtn)}
                </div>
                <div class="cw-row" style="min-height:40px;padding:8px 12px;">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">启用背键快捷热键 (F14–F20)</span>
                    <span class="cw-row-sub">开启后可将固件 F18/F19/F20（零冲突）或旧版 F14–F16 背键映射为切换悬浮窗、超分菜单或主界面</span>
                  </div>
                  ${renderSwitch("swBackButtonHotkeys", !!settings.enableBackButtonHotkeys)}
                </div>
                <div class="cw-row" style="min-height:40px;padding:8px 12px;">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">左 / 右摇杆中心死区 (-10..10)</span>
                    <span class="cw-row-sub">调整后点击上方「应用修改到手柄」写入固件</span>
                  </div>
                  <div style="display:flex;align-items:center;gap:5px;">
                    <button id="btnGpdLdzDec" class="step-btn" data-focusable="true">L−</button>
                    <span style="font-size:11.5px;min-width:26px;text-align:center;font-weight:700;">${draft.leftDeadzone}</span>
                    <button id="btnGpdLdzInc" class="step-btn" data-focusable="true">L+</button>
                    <button id="btnGpdRdzDec" class="step-btn" data-focusable="true">R−</button>
                    <span style="font-size:11.5px;min-width:26px;text-align:center;font-weight:700;">${draft.rightDeadzone}</span>
                    <button id="btnGpdRdzInc" class="step-btn" data-focusable="true">R+</button>
                  </div>
                </div>
                <div class="cw-row" style="min-height:40px;padding:8px 12px;">
                  <span class="cw-row-title">键盘全局热键</span>
                  <div style="display:flex;gap:6px;flex-wrap:wrap;justify-content:flex-end;">
                    <button id="btnHotkeyConsole" class="btn btn-sm" data-focusable="true">主界面: ${esc(settings.consoleHotkey?.displayText || "Ctrl+Shift+O")}</button>
                    <button id="btnHotkeyQam" class="btn btn-sm" data-focusable="true">侧栏: ${esc(settings.qamHotkey?.displayText || "Ctrl+Alt+O")}</button>
                    <button id="btnHotkeyOsd" class="btn btn-sm" data-focusable="true">OSD: ${esc(settings.osdHotkey?.displayText || "Ctrl+Alt+M")}</button>
                    <button id="btnHotkeyIns" class="btn btn-sm" data-focusable="true">菜单: ${esc(settings.insertHotkey?.displayText || "Ctrl+Alt+I")}</button>
                  </div>
                </div>
              </div>
            </div>
          ` : ""}
        </div>
      `;
    } else if (sub === "system") {
      const curTheme = normalizeUiTheme(settings.uiTheme);
      const curLayout = settings.uiLayout === "cockpit" ? "cockpit" : "bento";
      const curLangPref = window.HD_I18N
        ? window.HD_I18N.normalizePref(settings.uiLanguage || "auto")
        : (settings.uiLanguage || "auto");
      const curTdp = settings.currentTdpWatts || 40;
      const customPresets = (settings.customTdpPresets && settings.customTdpPresets.length)
        ? settings.customTdpPresets
        : [10, 15, 20, 25, 30, 45, 60];
      const hasCurrentPreset = customPresets.includes(curTdp);

      paneHtml = `
        <div class="settings-section-head">
          <div>
            <h2>外观与系统</h2>
            <p>切换掌机大磁贴与桌面仪表盘布局、深浅配色以及全局启动和电源策略</p>
          </div>
          <span class="hh-card-badge ${canManageTdpAndFan() ? (hw.serviceRunning ? "live" : "") : "live"}">${canManageTdpAndFan()
            ? (hw.serviceRunning ? `PawnIO v${hw.daemonVersion || 5}` : "标准用户态")
            : (isDesktop ? "🖥️ 桌面模式" : "🎮 通用掌机")}</span>
        </div>

        <div class="hh-card">
          <div class="hh-card-head">
            <span class="hh-card-title">外观与布局</span>
            <span class="hh-card-badge">主控台与侧栏实时同步</span>
          </div>
          <div class="style-studio-label">1. 首页布局形态</div>
          <div class="layout-choice-grid">
            ${UI_LAYOUTS.map((l) => `
              <button class="layout-choice-card ${curLayout === l.id ? "active" : ""}" data-ui-layout="${l.id}" data-focusable="true">
                <div class="layout-choice-head">
                  <strong>${esc(l.label)}</strong>
                  <span class="hh-card-badge ${curLayout === l.id ? "live" : ""}">${curLayout === l.id ? "当前使用" : "点击切换"}</span>
                </div>
                <span class="layout-choice-desc">${esc(l.desc)}</span>
              </button>
            `).join("")}
          </div>

          <div class="style-studio-label" style="margin-top:11px;">2. 主题配色方案</div>
          <div class="theme-choice-grid">
            ${UI_THEMES.map((t) => `
              <button class="theme-choice-card skin-swatch-btn ${curTheme === t.id ? "active" : ""}" data-ui-theme="${t.id}" data-focusable="true">
                <span class="skin-dot ${t.id}"></span>
                <div class="theme-choice-copy">
                  <strong>${esc(t.label)}</strong>
                  <span>${esc(t.desc)}</span>
                </div>
              </button>
            `).join("")}
          </div>

          <div class="style-studio-label" style="margin-top:11px;">3. 界面语言</div>
          <div class="lang-choice-grid">
            ${UI_LANGUAGES.map((l) => `
              <button class="lang-choice-card ${curLangPref === l.id ? "active" : ""}" data-ui-lang="${l.id}" data-focusable="true">
                <div class="layout-choice-head">
                  <strong${l.noI18nLabel ? ` data-no-i18n="true"` : ""}>${esc(l.label)}</strong>
                  <span class="hh-card-badge ${curLangPref === l.id ? "live" : ""}">${curLangPref === l.id ? "当前使用" : "点击切换"}</span>
                </div>
                <span class="layout-choice-desc">${esc(l.desc)}</span>
              </button>
            `).join("")}
          </div>

          ${(() => {
            const hpNow = getHwProfile();
            const supportsFullHw = hpNow.supportsFullHardwareControl === true;
            const rawExpPref = (settings.appExperienceMode || "auto").toLowerCase();
            const curExpPref = (!supportsFullHw && rawExpPref === "full") ? "auto" : rawExpPref;
            const visibleModes = supportsFullHw
              ? EXPERIENCE_MODES
              : EXPERIENCE_MODES.filter((m) => m.id !== "full");
            return `
              <div class="style-studio-label" style="margin-top:11px;">
                <span>4. 设备运行模式</span>
                <span class="hh-card-badge live" style="margin-left:8px;">当前生效：${esc(hpNow.experienceModeLabel || "自动适配")}</span>
                ${!supportsFullHw ? `<span class="hh-card-badge" style="margin-left:6px;">非 GPD 设备已自动降级</span>` : ""}
              </div>
              <div class="mode-choice-grid ${visibleModes.length === 3 ? "is-3col" : "is-4col"}">
                ${visibleModes.map((m) => `
                  <button class="lang-choice-card mode-choice-card is-mode-${m.id} ${curExpPref === m.id ? "active" : ""}" data-exp-mode="${m.id}" data-focusable="true">
                    <div class="layout-choice-head">
                      <strong>${m.icon ? `${m.icon} ` : ""}${esc(m.label)}</strong>
                      <span class="hh-card-badge ${curExpPref === m.id ? "live" : ""}">${curExpPref === m.id ? "已选用" : "点击切换"}</span>
                    </div>
                    <span class="layout-choice-desc">${esc(m.desc)}</span>
                  </button>
                `).join("")}
              </div>
            `;
          })()}
        </div>

        <div class="hh-card">
          <div class="hh-card-head">
            <span class="hh-card-title">电源与系统偏好</span>
          </div>
          <div class="cw-group">
            ${(() => {
              const ps = snap.powerStandbySettings || {};
              const isHib = ps.powerButtonAction === "hibernate";
              const standbyNetOff = ps.standbyNetworkEnabled === false;
              const fridgeHkLabel = settings.gameFridgeHotkey?.displayText || "Ctrl+Alt+F";
              return `
                ${!isDesktop || sys.hasBattery ? `
                <div class="cw-row" style="min-height:46px;padding:9px 12px;">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">Win11 电源键与待机防坑</span>
                    <span class="cw-row-sub">按电源键改「深度休眠」可彻底杜绝包内闷烧与睡眠风扇乱转；关待机联网显著省电</span>
                  </div>
                  <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;justify-content:flex-end;">
                    ${renderSegmented("data-power-btn-hibernate", [
                      { value: "false", label: "标准睡眠" },
                      { value: "true", label: "深度休眠 (防闷烧)" }
                    ], isHib ? "true" : "false", "compact")}
                    <button id="btnToggleStandbyNet" class="pill-btn small ${standbyNetOff ? "active" : ""}" data-focusable="true">${standbyNetOff ? "待机已断网" : "关闭待机联网"}</button>
                  </div>
                </div>
                ` : ""}

                <div class="cw-row" style="min-height:42px;padding:8px 12px;">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">游戏冰箱全局快捷键 (${esc(fridgeHkLabel)})</span>
                    <span class="cw-row-sub">随时一键冻结前台单机游戏（静音 + 释放内存 + GPU 归零），再按秒回</span>
                  </div>
                  ${renderSwitch("swGameFridgeHotkey", settings.enableGameFridgeHotkey !== false)}
                </div>

                ${sys.hasBattery ? (() => {
                  const bc = snap.batteryCare || {};
                  const hPct = Number(bc.healthPercent || sys.batteryHealthPercent || 0);
                  const hStr = hPct > 0 ? `${Math.min(100, hPct).toFixed(0)}%` : "--";
                  const remStr = settings.batteryChargeReminderEnabled ? `${settings.batteryChargeReminderPercent || 80}% 提醒已开` : "提醒未开";
                  const protStr = settings.batteryPlayProtectEnabled ? `护电池 ≥${settings.batteryPlayProtectMaxTempC || 82}°C` : "护电池未开";
                  return `
                    <div class="cw-row" style="min-height:42px;padding:8px 12px;">
                      <div class="cw-row-copy">
                        <span class="cw-row-title">🔋 电池养护与智能充电（健康度 ${esc(hStr)}）</span>
                        <span class="cw-row-sub">${esc(remStr)} · ${esc(protStr)} · 查看容量循环与 BIOS 80% 限充引导</span>
                      </div>
                      <button id="btnGoBatteryCare" class="btn btn-sm" data-focusable="true">前往配置 ▸</button>
                    </div>
                  `;
                })() : ""}
              `;
            })()}
            ${canManageTdpAndFan() ? `
              <div class="cw-row" style="min-height:46px;padding:9px 12px;">
                <div class="cw-row-copy">
                  <span class="cw-row-title">插拔电自动切换 TDP</span>
                  <span class="cw-row-sub">离电续航 ${settings.batteryTdpWatts || 25}W · 外接电源 ${settings.acTdpWatts || 55}W</span>
                </div>
                <div style="display:flex;align-items:center;gap:5px;">
                  <button id="btnBatTdpDec" class="step-btn" data-focusable="true" title="离电 −1W">电−</button>
                  <button id="btnBatTdpInc" class="step-btn" data-focusable="true" title="离电 +1W">电+</button>
                  <button id="btnAcTdpDec" class="step-btn" data-focusable="true" title="插电 −1W">AC−</button>
                  <button id="btnAcTdpInc" class="step-btn" data-focusable="true" title="插电 +1W">AC+</button>
                  ${renderSwitch("swPowerLinkage", !!settings.powerLinkageEnabled)}
                </div>
              </div>

              <div class="cw-row" style="min-height:42px;padding:8px 12px;">
                <div class="cw-row-copy">
                  <span class="cw-row-title">快捷瓦数档位收藏（当前 ${curTdp}W）</span>
                  <span class="cw-row-sub">常用档位：${customPresets.map((w) => `${w}W`).join(" · ")}</span>
                </div>
                <div style="display:flex;gap:6px;">
                  ${!hasCurrentPreset
                    ? `<button id="btnAddTdpPreset" class="pill-btn small active" data-focusable="true">+ 收藏 ${curTdp}W</button>`
                    : (customPresets.length > 1 ? `<button id="btnDelTdpPreset" class="pill-btn small" data-focusable="true">− 移除 ${curTdp}W</button>` : `<span class="hh-card-badge">已收藏</span>`)}
                </div>
              </div>
            ` : ""}

            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">开机静默自启</span>
                <span class="cw-row-sub">随 Windows 登录自动启动并最小化驻留系统托盘</span>
              </div>
              ${renderSwitch("setStartup", !!settings.launchAtWindowsStartup)}
            </div>

            ${!isDesktop ? `
              <div class="cw-row" style="min-height:42px;padding:8px 12px;">
                <div class="cw-row-copy">
                  <span class="cw-row-title">启动时默认全屏掌机模式</span>
                  <span class="cw-row-sub">呼出主控台时直接以全屏大视图呈现，便于手柄直达</span>
                </div>
                ${renderSwitch("setFullscreenBoot", !!settings.launchConsoleFullscreen)}
              </div>
            ` : ""}

            <div class="cw-row" style="min-height:46px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">管理员权限运行 <span class="hh-card-badge ${snap.isElevated ? "live" : ""}" style="margin-left:4px;">${snap.isElevated ? "当前管理员" : "标准权限"}</span></span>
                <span class="cw-row-sub">标准权限可流畅配合 Steam 大屏幕使用；游玩高权限游戏时可点右侧临时提权穿透</span>
              </div>
              <div style="display:flex;align-items:center;gap:6px;">
                ${!snap.isElevated ? `<button id="btnRelaunchAdmin" class="btn btn-sm btn-primary" data-focusable="true">临时提权重启</button>` : ""}
                ${renderSwitch("swRunAsAdmin", !!settings.runAsAdministrator)}
              </div>
            </div>

            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">后台自动注入 OptiScaler</span>
                <span class="cw-row-sub">检测游戏库中的受支持作品并按推荐超分配置自动部署</span>
              </div>
              <div style="display:flex;align-items:center;gap:6px;">
                <button id="btnRunAutoInject" class="btn btn-sm" data-focusable="true">立即扫描</button>
                ${renderSwitch("setAutoInject", !!settings.backgroundAutoInjectEnabled)}
              </div>
            </div>

            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">配置文件与维护</span>
                <span class="cw-row-sub">管理 Win11 窗口化 VRR、硬件服务与本地 JSON 配置</span>
              </div>
              <div style="display:flex;gap:6px;flex-wrap:wrap;justify-content:flex-end;">
                <button id="btnSysEnableVrr" class="pill-btn small ${snap.vrrWindowedEnabled ? "active" : ""}" data-focusable="true">${snap.vrrWindowedEnabled ? "窗口化 VRR 已开" : "开启窗口化 VRR"}</button>
                ${canManageTdpAndFan() && hw.gpdServiceExists ? `<button id="btnToggleGpdSvc" class="pill-btn small" data-focusable="true">${hw.gpdServiceRunning ? "暂停 GPDTools" : "恢复 GPDTools"}</button>` : ""}
                <button id="btnOpenSettingsJson" class="pill-btn small" data-focusable="true">编辑 JSON</button>
                <button id="btnReloadSettingsJson" class="pill-btn small" data-focusable="true">重载配置</button>
              </div>
            </div>
          </div>
        </div>
      `;
    } else if (sub === "components") {
      const hasOptiInstalled = comps.some((c) => (c.slot === "OptiScalerNightly" || c.slot === "OptiScalerStable") && c.isInstalled);
      paneHtml = `
        <div class="settings-section-head">
          <div>
            <h2>组件与许可</h2>
            <p>查看 HaloDeck 使用的底层驱动、开源超分组件状态与开源协议致谢</p>
          </div>
          <div style="display:flex;gap:6px;">
            <button id="btnOpenComponentsDir" class="btn btn-sm" data-focusable="true">打开组件目录</button>
            <button id="btnRefreshComps" class="btn btn-sm btn-primary" data-focusable="true">检查组件更新</button>
          </div>
        </div>

        ${canManageTdpAndFan() ? `
        <div class="hh-card">
          <div class="hh-card-head">
            <span class="hh-card-title">硬件控制驱动</span>
            <span class="hh-card-badge ${hw.smuReady && hw.serviceRunning ? "live" : ""}">${hw.smuReady && hw.serviceRunning ? "直控已就绪" : "待启用"}</span>
          </div>
          <div class="cw-group">
            <div class="cw-row" style="min-height:48px;padding:9px 12px;">
              <div class="cw-row-copy">
                <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
                  <span class="cw-row-title">PawnIO 内核驱动</span>
                  <span class="pill-badge ${hw.smuReady ? "live" : "warn"}">${hw.smuReady ? "已加载" : "未就绪"}</span>
                  <span class="comp-license-pill">BSD-2-Clause</span>
                </div>
                <span class="cw-row-sub">微软签名安全内核模块，负责读写 AMD Strix Halo SMU 功耗寄存器与 EC 双风扇通道</span>
              </div>
              <div class="comp-actions">
                <button id="btnOpenPawnIo" class="btn btn-sm" data-focusable="true">驱动主页 ↗</button>
                ${!hw.smuReady ? `<button id="btnRetryPawnIoSvc" class="btn btn-sm btn-primary" data-focusable="true">启用驱动</button>` : ""}
              </div>
            </div>
            <div class="cw-row" style="min-height:48px;padding:9px 12px;">
              <div class="cw-row-copy">
                <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
                  <span class="cw-row-title">HaloDeckHardwareSvc (v${hw.daemonVersion || 5})</span>
                  <span class="pill-badge ${hw.serviceRunning ? "live" : "warn"}">${hw.serviceRunning ? "运行中" : "未启动"}</span>
                  <span class="comp-license-pill">MIT</span>
                </div>
                <span class="cw-row-sub">本地安全管道硬件守护进程，免 UAC 弹窗执行 8–120W 功耗调节、温控曲线与 ETW 帧率采样</span>
              </div>
              <div class="comp-actions">
                <button id="btnInstallHwSvc" class="btn btn-sm ${(!hw.serviceRunning || (hw.daemonVersion || 0) < (hw.expectedDaemonVersion || 8)) ? "btn-primary" : ""}" data-focusable="true">${!hw.serviceRunning ? "一键启用" : ((hw.daemonVersion || 0) < (hw.expectedDaemonVersion || 8) ? `热升级 v${hw.expectedDaemonVersion || 8}` : "检查 / 重连")}</button>
              </div>
            </div>
          </div>
        </div>
        ` : `
        <div class="bento-svc-strip ${isDesktop ? "is-desktop" : "is-coexist"}">
          <span>${isDesktop ? "🛡️ 桌面模式：零驱动纯软件运行，无需安装 PawnIO 内核驱动或硬件守护服务。" : "🛡️ 通用掌机模式：零驱动运行，功耗与风扇交由原厂软件控制，无需安装 PawnIO 驱动。"}</span>
          <button id="btnSwitchExpMode" class="btn btn-sm" data-focusable="true">模式设置</button>
        </div>
        `}

        <div class="hh-card">
          <div class="hh-card-head">
            <span class="hh-card-title">超分与帧生成开源组件</span>
            ${renderSegmented("data-active-slot", [
              { value: "OptiScalerNightly", label: "默认 Nightly v10+" },
              { value: "OptiScalerStable", label: "默认 Stable v0.9.4" }
            ], activeSlot, "compact")}
          </div>

          <div class="cw-group">
            ${comps.map((c) => {
              const fallbackMeta = COMPONENT_LICENSE_META[c.slot] || { license: "MIT", author: "Open Source", url: c.repoSlug ? `https://github.com/${c.repoSlug}` : "" };
              const license = c.license || fallbackMeta.license;
              const homepageUrl = c.homepageUrl || fallbackMeta.url;
              const pct = state.progressBySlot[c.slot];
              const statusTag = c.isInstalled
                ? (c.hasUpdate ? `<span class="pill-badge warn">可更新 ${esc(c.latestVersion || "")}</span>` : `<span class="pill-badge live">已安装</span>`)
                : `<span class="pill-badge">未安装</span>`;
              const displayTitle = c.slot === "MfgUnlocker"
                ? "MFG Unlocker (by dashdogy)"
                : c.slot === "Fakenvapi"
                  ? "Fakenvapi (by FakeMichau)"
                  : c.displayName;
              return `
                <div class="cw-row" style="min-height:50px;padding:9px 12px;">
                  <div class="cw-row-copy">
                    <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
                      <span class="cw-row-title">${esc(displayTitle)}</span>
                      ${statusTag}
                      <span class="comp-license-pill">${esc(license)}</span>
                      ${c.slot === activeSlot ? `<span class="pill-badge blue">默认内核</span>` : ""}
                    </div>
                    <span class="cw-row-sub">本地：${esc(c.installedVersion || "未安装")} · 最新：${esc(c.latestVersion || "待查询")}${c.repoSlug ? ` · ${esc(c.repoSlug)}` : ""}</span>
                    ${c.description ? `<span class="comp-desc">${esc(c.description)}</span>` : ""}
                  </div>
                  <div class="comp-actions">
                    ${typeof pct === "number" && pct > 0 && pct < 100
                      ? `<div class="comp-progress"><div class="comp-progress-fill" style="width:${pct}%"></div></div>`
                      : ""}
                    ${homepageUrl ? `<button class="btn btn-sm" data-open-url="${esc(homepageUrl)}" data-focusable="true">${c.repoSlug ? "主页 ↗" : "外部下载 ↗"}</button>` : ""}
                    ${c.repoSlug ? `
                      <button class="btn btn-sm" data-import-comp="${esc(c.slot)}" data-focusable="true">离线包</button>
                      <button class="btn btn-sm btn-primary" data-install-comp="${esc(c.slot)}" data-focusable="true">
                        ${c.isInstalled ? (c.hasUpdate ? "升级" : "重装") : "下载"}
                      </button>
                    ` : `
                      <button class="btn btn-sm btn-primary" data-import-comp="${esc(c.slot)}" data-focusable="true">${c.isInstalled ? "重新导入离线包" : "导入离线包"}</button>
                    `}
                  </div>
                </div>
              `;
            }).join("")}

            <div class="cw-row" style="min-height:46px;padding:8px 12px;">
              <div class="cw-row-copy">
                <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
                  <span class="cw-row-title">FSR 4.1.2 INT8 运行时</span>
                  <span class="pill-badge ${hasOptiInstalled ? "live" : ""}">${hasOptiInstalled ? "已内置" : "随内核部署"}</span>
                  <span class="comp-license-pill">AMD FidelityFX · MIT</span>
                </div>
                <span class="cw-row-sub">面向 RDNA 3.5 / 8060S 的 INT8 量化超分管线，随 OptiScaler 注入目录自动部署</span>
              </div>
              <button class="btn btn-sm" data-open-url="https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK" data-focusable="true">主页 ↗</button>
            </div>

            <div class="cw-row" style="min-height:46px;padding:8px 12px;">
              <div class="cw-row-copy">
                <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
                  <span class="cw-row-title">XeSS / XeFG 帧生成库</span>
                  <span class="pill-badge ${hasOptiInstalled ? "live" : ""}">${hasOptiInstalled ? "已内置" : "随内核部署"}</span>
                  <span class="comp-license-pill">Intel XeSS SDK · MIT</span>
                </div>
                <span class="cw-row-sub">Intel XeSS 2.0 超分与 XeFG 2X–4X 帧生成动态库（libxess.dll / libxess_fg.dll）</span>
              </div>
              <button class="btn btn-sm" data-open-url="https://github.com/intel/xess" data-focusable="true">主页 ↗</button>
            </div>
          </div>
        </div>

        <div class="hh-card">
          <div class="hh-card-head">
            <span class="hh-card-title">自定义附加 DLL / ASI 扩展</span>
            <button id="btnImportExt" class="btn btn-sm" data-focusable="true">+ 导入扩展文件</button>
          </div>
          <div class="cw-group">
            ${customExts.length === 0 ? `
              <div class="cw-row" style="min-height:42px;padding:8px 12px;">
                <div class="cw-row-copy">
                  <span class="cw-row-title">暂无自定义扩展</span>
                  <span class="cw-row-sub">支持导入第三方 DLL / ASI 插件，在注入游戏时随主内核自动同步加载</span>
                </div>
              </div>
            ` : customExts.map((ext) => `
              <div class="cw-row" style="min-height:42px;padding:8px 12px;">
                <div class="cw-row-copy">
                  <span class="cw-row-title">${esc(ext.fileName)}</span>
                  <span class="cw-row-sub">${Math.round((ext.sizeBytes || 0) / 1024)} KB</span>
                </div>
                <div class="comp-actions">
                  ${renderSwitch(`ext_${esc(ext.fileName)}`, !!ext.enabled)}
                  <button class="btn btn-sm btn-danger-soft" data-delete-ext="${esc(ext.fileName)}" data-focusable="true">删除</button>
                </div>
              </div>
            `).join("")}
          </div>
        </div>
      `;
    } else if (sub === "about") {
      const prog = state.appUpdateProgress;
      const autoCheckOn = settings.autoCheckUpdatesOnStartup !== false;
      const showCustomRow = state.mirrorCustomOpen || mirrorInfo.id === "custom";
      const customDraftVal = state.mirrorCustomDraft || (mirrorInfo.id === "custom" ? mirrorInfo.prefix : "");
      const vramMb = snap.dedicatedVramMb > 0 ? snap.dedicatedVramMb : (sys.vramTotalMb || 16384);
      const vramTotalGb = (vramMb / 1024).toFixed(0);
      const installedCompsCount = comps.filter((c) => c.isInstalled).length;
      const enabledPluginsCount = plugins.filter((p) => p.enabled && p.isValid).length;

      paneHtml = `
        <div class="settings-section-head">
          <div>
            <h2>更新与诊断</h2>
            <p>版本更新、全局下载线路配置、问题反馈与实体按键抓包诊断</p>
          </div>
        </div>

        <div class="hh-card about-brand-card ${state.mirrorDropdownOpen ? "has-open-menu" : ""}">
          <div class="about-brand-row">
            <div class="about-brand-left">
              <div class="about-brand-icon" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
                  <polygon points="12 2 20.5 7 20.5 17 12 22 3.5 17 3.5 7"></polygon>
                  <circle cx="12" cy="12" r="3.4"></circle>
                </svg>
              </div>
              <div>
                <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
                  <strong class="about-brand-name">HaloDeck</strong>
                  <span class="hh-card-badge">v${esc(curVer)}</span>
                  <span class="hh-card-badge">GPL-3.0 免费开源</span>
                  ${hasUpd
                    ? `<span class="hh-card-badge live">发现新版 v${esc(upd.latestVersion)}${upd.isPrerelease ? " RC" : ""}</span>`
                    : (upd ? `<span class="hh-card-badge live">已是最新版本</span>` : `<span class="hh-card-badge">点击检查更新</span>`)}
                </div>
                <span class="cw-row-sub">原作者 Lokilankaaa · 唯一官方免费地址 github.com/Lokilankaaa/HaloDeck（如花钱购买或遇付费网盘请立刻退款）</span>
              </div>
            </div>
            <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;justify-content:flex-end;">
              <button id="btnCheckAppUpdate" class="btn btn-sm ${hasUpd ? "" : "btn-primary"}" data-focusable="true" ${state.appUpdateChecking ? "disabled" : ""}>${state.appUpdateChecking ? "检查中..." : "立即检查更新"}</button>
              ${hasUpd && upd.downloadUrl ? `<button id="btnApplyAppUpdate" class="btn btn-sm btn-primary" data-focusable="true" ${prog ? "disabled" : ""}>${prog ? (prog.status === "applying" ? "正在更新..." : `下载中 ${Math.round(prog.percent || 0)}%`) : (upd.cachedPartialBytes > 0 ? `继续更新 v${esc(upd.latestVersion)} (已缓存 ${(upd.cachedPartialBytes / 1048576).toFixed(1)} MB)` : `一键更新 v${esc(upd.latestVersion)}`)}</button>` : ""}
              ${hasUpd && upd.htmlUrl ? `<button id="btnOpenUpdateNotes" class="btn btn-sm" data-focusable="true">更新日志 ↗</button>` : ""}
            </div>
          </div>

          <div class="cw-group mirror-group" style="margin-top:10px;">
            <div class="cw-row mirror-picker-row" style="min-height:46px;padding:9px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">下载加速线路</span>
                <span class="cw-row-sub">全局共享于应用更新、核心组件与社区插件下载，连接超时自动回退直连</span>
              </div>
              <div class="custom-select-wrap">
                <button id="btnMirrorSelect" class="custom-select-trigger ${state.mirrorDropdownOpen ? "is-open" : ""}" data-focusable="true" aria-expanded="${state.mirrorDropdownOpen}">
                  <span>${esc(mirrorInfo.label)}</span>
                  <svg viewBox="0 0 16 16" width="12" height="12" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><polyline points="4 6 8 10 12 6"></polyline></svg>
                </button>
                ${state.mirrorDropdownOpen ? `
                  <div class="custom-select-menu" role="listbox">
                    ${MIRROR_PRESETS.map((p) => {
                      const isSel = mirrorInfo.id === p.id;
                      return `
                        <button class="custom-select-option ${isSel ? "active" : ""}" data-mirror-preset="${esc(p.id)}" data-focusable="true" role="option" aria-selected="${isSel}">
                          <div class="custom-select-opt-copy">
                            <strong>${esc(p.label)}</strong>
                            <span>${esc(p.desc)}</span>
                          </div>
                          ${isSel ? `<span class="custom-select-check">✓</span>` : ""}
                        </button>
                      `;
                    }).join("")}
                  </div>
                ` : ""}
              </div>
            </div>

            ${showCustomRow ? `
              <div class="mirror-custom-row">
                <input id="settingsMirrorCustomInput" class="plugin-text-input" type="text" placeholder="请输入 HTTPS 镜像前缀，如 https://gh-proxy.com/" value="${esc(customDraftVal)}" />
                <button id="btnSaveSettingsMirror" class="btn btn-sm btn-primary" data-focusable="true">保存前缀</button>
                <button id="btnCancelSettingsMirror" class="btn btn-sm" data-focusable="true">取消</button>
              </div>
            ` : ""}

            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">更新通道</span>
                <span class="cw-row-sub">正式版稳定可靠；测试版 (-rc) 可抢先体验最新功能与硬件适配</span>
              </div>
              ${renderSegmented("data-update-channel", [
                { value: "stable", label: "仅正式版" },
                { value: "prerelease", label: "含测试版 (-rc)" }
              ], state.appUpdateIncludePrerelease ? "prerelease" : "stable", "compact")}
            </div>

            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">反馈问题（GitHub Issues）</span>
                <span class="cw-row-sub">自动复制脱敏环境诊断摘要并前往 GitHub 提交工单，加速定位问题</span>
              </div>
              <button id="btnReportIssue" class="btn btn-sm" data-focusable="true">复制诊断并反馈 ↗</button>
            </div>
          </div>
        </div>

        <div class="hh-card">
          <div class="hh-card-head">
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
              <span class="hh-card-title">系统诊断与本地目录</span>
              <span class="hh-card-badge ${getHwProfile().experienceModeKey === "full" || getHwProfile().isGpdWin5 !== false ? "live" : ""}">${esc(getDisplayModel())} · ${esc(getHwProfile().compatModeLabel || (getHwProfile().isGpdWin5 !== false ? "GPD Win 5 硬件直控" : "通用掌机模式"))}</span>
            </div>
            <button id="btnCopyFullDiag" class="btn btn-sm btn-primary" data-focusable="true">一键复制完整诊断信息</button>
          </div>
          <div class="cw-group">
            <div class="cw-row" style="min-height:44px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">多机型硬件只读探针（零写入）</span>
                <span class="cw-row-sub">安全探测主板 DMI、EC 芯片 ID / 风扇转速（Win Max 2 / Win Mini / Win 4 等）与手柄 HID V1/V2 协议，绝不改写任何硬件寄存器</span>
              </div>
              <button class="btn btn-sm btn-primary" data-run-hw-probe="true" data-focusable="true">运行只读探针</button>
            </div>
            <div class="cw-row" style="min-height:44px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">5 秒物理按键信号抓包</span>
                <span class="cw-row-sub">实时采集 0xFF00 HID / RawInput / XInputEx 原始报文，可用于排查 L4/R4 背键、手柄按键、组合键或机身菜单/切鼠键</span>
              </div>
              <button id="btnMenuKeyDiag" class="btn btn-sm ${state.menuKeyDiagRunning ? "btn-primary" : ""}" data-focusable="true" ${state.menuKeyDiagRunning ? "disabled" : ""}>
                ${state.menuKeyDiagRunning ? `抓包中 (${state.menuKeyDiagSecLeft || 5}s)... 请按待测按键` : "开始 5 秒抓包"}
              </button>
            </div>

            ${(() => {
              const rep = state.menuKeyDiagReport;
              if (!rep && !state.menuKeyDiagRunning) return "";
              if (state.menuKeyDiagRunning && !rep) {
                return `
                  <div class="diag-capture-panel" id="menuKeyDiagPanel" style="margin:0 12px 10px;">
                    <div class="diag-capture-head">
                      <span class="diag-capture-title">正在监听物理按键原始信号（剩余 ${state.menuKeyDiagSecLeft || 5}s）...</span>
                    </div>
                    <div class="diag-empty-hint">请在 5 秒内按下任意需要排查的物理按键（如 L4/R4 背键、机身菜单/切鼠键、手柄或键盘组合键），抓包期间已自动暂停侧栏弹出以免遮挡。</div>
                  </div>
                `;
              }
              const env = rep.environment || {};
              const evs = rep.events || [];
              return `
                <div class="diag-capture-panel" id="menuKeyDiagPanel" style="margin:0 12px 10px;">
                  <div class="diag-capture-head">
                    <span class="diag-capture-title">抓包诊断结果 · 捕获 ${evs.length} 条事件 (${rep.durationMs || 5000} ms)</span>
                    <div style="display:flex;gap:6px;">
                      <button id="btnCopyMenuKeyDiag" class="btn btn-sm btn-primary" data-focusable="true">复制抓包报告</button>
                      <button id="btnClearMenuKeyDiag" class="btn btn-sm" data-focusable="true">收起</button>
                    </div>
                  </div>
                  <div class="diag-capture-chips">
                    <span class="diag-chip ${env.gpdVendorHidConnected ? "ok" : "warn"}">0xFF00 HID: ${env.gpdVendorHidConnected ? esc(env.gpdVendorHidDevice || "已连接") : "未连接"}</span>
                    <span class="diag-chip ${env.registerHotKeyF13Ok ? "ok" : "warn"}">HotKey(F13): ${env.registerHotKeyF13Ok ? "就绪" : `占用(${env.registerHotKeyF13Error || 0})`}</span>
                    <span class="diag-chip">XInput: ${esc(env.xInputBackend || "unknown")} (${env.connectedXInputCount ?? 0})</span>
                    <span class="diag-chip ${env.gpdToolRunning ? "warn" : "ok"}">GPDTool: ${env.gpdToolRunning ? (env.gpdToolElevated ? "运行中(管理员)" : "运行中") : "未运行"}</span>
                    <span class="diag-chip">${env.selfElevated ? "HaloDeck: 管理员" : "HaloDeck: 标准权限"}</span>
                  </div>
                  <div class="diag-capture-log">
                    ${evs.length === 0
                      ? `<div class="diag-empty-hint">5 秒内未检测到按键事件；请确认按键未处于锁键盘状态，可点击上方「复制抓包报告」提交排查。</div>`
                      : evs.slice(0, 60).map((ev) => `
                          <div class="diag-log-row">
                            <span class="diag-log-offset">+${ev.offsetMs}ms</span>
                            <span class="diag-log-chan">${esc(ev.channel)}</span>
                            <span>${esc(ev.summary)}${ev.rawHex ? ` · RAW=${esc(ev.rawHex)}` : ""}</span>
                            ${ev.wouldTriggerQam ? `<span class="diag-log-trigger">可触发侧栏</span>` : ""}
                          </div>
                        `).join("")}
                  </div>
                </div>
              `;
            })()}

            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">运行日志目录</span>
                <span class="cw-row-sub diag-path-mono">${esc(logsDir)}</span>
              </div>
              <button id="btnOpenLogsDir" class="btn btn-sm" data-focusable="true">打开目录</button>
            </div>

            <div class="cw-row" style="min-height:42px;padding:8px 12px;">
              <div class="cw-row-copy">
                <span class="cw-row-title">用户数据目录</span>
                <span class="cw-row-sub diag-path-mono">${esc(userDataDir)}</span>
              </div>
              <button id="btnOpenUserDataDir" class="btn btn-sm" data-focusable="true">打开目录</button>
            </div>
          </div>

          <div class="diag-runtime-grid">
            <div class="diag-runtime-cell">
              <span class="diag-rt-label">运行权限与版本</span>
              <strong class="diag-rt-val">${snap.isElevated ? "管理员权限" : "标准用户权限"} · v${esc(curVer)}</strong>
            </div>
            <div class="diag-runtime-cell">
              <span class="diag-rt-label">硬件守护服务</span>
              <strong class="diag-rt-val">${hw.serviceRunning ? `v${hw.daemonVersion || 5} · SMU ${hw.smuReady ? "就绪" : "待机"} · EC ${hw.ecReady ? "就绪" : "待机"}` : "未启动（标准用户态）"}</strong>
            </div>
            <div class="diag-runtime-cell">
              <span class="diag-rt-label">物理显存与内存</span>
              <strong class="diag-rt-val">${vramTotalGb} GB 专用显存 · ${sys.totalRamGb || "--"} GB 统一内存</strong>
            </div>
            <div class="diag-runtime-cell">
              <span class="diag-rt-label">手柄固件与 0xFF00 通道</span>
              <strong class="diag-rt-val">${gpd.connected ? `FW X${gpd.firmwareX || "?"}/K${gpd.firmwareK || "?"}` : "未连接"} · 0xFF00 ${settings.interceptPhysicalMenuButton !== false ? "已启用" : "已关闭"}</strong>
            </div>
            <div class="diag-runtime-cell">
              <span class="diag-rt-label">核心超分组件</span>
              <strong class="diag-rt-val">${installedCompsCount} / ${comps.length} 已安装 · ${activeSlot === "OptiScalerNightly" ? "Nightly v10+" : "Stable v0.9.4"}</strong>
            </div>
            <div class="diag-runtime-cell">
              <span class="diag-rt-label">插件与下载线路</span>
              <strong class="diag-rt-val">${enabledPluginsCount} / ${plugins.length} 插件启用 · ${esc(mirrorInfo.shortLabel)}</strong>
            </div>
          </div>
        </div>
      `;
    } else {
      paneHtml = `
        <div class="settings-section-head">
          <div>
            <h2>社区与支持</h2>
            <p>关注开源项目进展、参与问题讨论与查看实机调优视频</p>
          </div>
        </div>

        <div class="hh-card community-hero-card">
          <div class="community-hero-top">
            <div class="about-brand-icon" aria-hidden="true">
              <svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
                <polygon points="12 2 20.5 7 20.5 17 12 22 3.5 17 3.5 7"></polygon>
                <circle cx="12" cy="12" r="3.4"></circle>
              </svg>
            </div>
            <div class="community-hero-copy">
              <h3>开源 · 免费 · 为掌机玩家而生</h3>
              <p>HaloDeck 由 Lokilankaaa 原创并遵循 GNU GPL-3.0 强开源协议永久免费发布。所有功耗调优、FSR 4 / XeFG 超分部署与社区插件沙箱均免费开放；任何修改、换皮或二次分发必须保留原作者署名并同步公开全部修改源码。</p>
              <div class="community-hero-pills">
                <span class="hh-card-badge live">GPL-3.0 开源协议</span>
                <span class="hh-card-badge">永久免费 · 无广告</span>
                <span class="hh-card-badge">本地运行 · 零遥测</span>
              </div>
              <div style="margin-top:10px;padding:8px 11px;border-radius:9px;background:rgba(245,158,11,0.10);border:1px solid rgba(245,158,11,0.32);font-size:12px;line-height:1.5;color:#fcd34d;">
                ⚠ 官方防倒卖声明：HaloDeck 唯一官方免费渠道为 github.com/Lokilankaaa/HaloDeck，从未授权任何收费网盘、付费群或第三方倒卖。若你是花钱购买或遇到抹除署名的换皮收款版本，请立即申请退款并警惕二次打包安全风险。
              </div>
            </div>
          </div>
        </div>

        <div class="community-social-grid cols-3">
          <button class="community-social-card is-vertical" data-open-url="https://github.com/Lokilankaaa/HaloDeck" data-focusable="true">
            <div class="social-card-head">
              <div class="social-icon is-github">
                <svg viewBox="0 0 24 24" width="20" height="20" fill="currentColor"><path d="M12 2C6.48 2 2 6.58 2 12.26c0 4.53 2.87 8.37 6.84 9.73.5.09.68-.22.68-.49 0-.24-.01-.88-.01-1.72-2.78.62-3.37-1.37-3.37-1.37-.45-1.18-1.11-1.5-1.11-1.5-.91-.64.07-.63.07-.63 1 .07 1.53 1.06 1.53 1.06.89 1.57 2.34 1.12 2.91.85.09-.66.35-1.12.63-1.38-2.22-.26-4.55-1.14-4.55-5.08 0-1.12.39-2.03 1.03-2.75-.1-.26-.45-1.31.1-2.73 0 0 .84-.28 2.75 1.05A9.38 9.38 0 0 1 12 6.84c.85 0 1.71.12 2.51.35 1.91-1.33 2.75-1.05 2.75-1.05.55 1.42.2 2.47.1 2.73.64.72 1.03 1.63 1.03 2.75 0 3.95-2.34 4.82-4.57 5.07.36.32.68.94.68 1.9 0 1.37-.01 2.48-.01 2.82 0 .27.18.59.69.49A10.25 10.25 0 0 0 22 12.26C22 6.58 17.52 2 12 2z"/></svg>
              </div>
              <span class="social-card-cta">前往 Star ↗</span>
            </div>
            <div class="social-card-copy">
              <strong>HaloDeck 项目仓库</strong>
              <span>浏览源码、点亮 Star、参与 Issue 反馈与 PR 贡献</span>
            </div>
            <span class="social-card-url">github.com/Lokilankaaa/HaloDeck</span>
          </button>

          <button class="community-social-card is-vertical" data-open-url="https://github.com/Lokilankaaa" data-focusable="true">
            <div class="social-card-head">
              <div class="social-icon is-author">
                <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"></path><circle cx="12" cy="7" r="4"></circle></svg>
              </div>
              <span class="social-card-cta">关注主页 ↗</span>
            </div>
            <div class="social-card-copy">
              <strong>作者 GitHub 主页</strong>
              <span>关注 Lokilankaaa 开源动态、插件生态与新工具发布</span>
            </div>
            <span class="social-card-url">github.com/Lokilankaaa</span>
          </button>

          <button class="community-social-card is-vertical" data-open-url="https://b23.tv/pANRtSc" data-focusable="true">
            <div class="social-card-head">
              <div class="social-icon is-bili">
                <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="6" width="18" height="13" rx="3.5"></rect><path d="M8 3l2.5 3M16 3l-2.5 3"></path><line x1="9" y1="11.5" x2="9" y2="14"></line><line x1="15" y1="11.5" x2="15" y2="14"></line></svg>
              </div>
              <span class="social-card-cta">前往 B 站 ↗</span>
            </div>
            <div class="social-card-copy">
              <strong>作者哔哩哔哩主页</strong>
              <span>Lokilankaaa · 版本演示、实机测帧与掌机调优视频</span>
            </div>
            <span class="social-card-url">b23.tv/pANRtSc</span>
          </button>
        </div>
      `;
    }

    return `
      <div class="settings-shell">
        <aside class="settings-nav" role="tablist" aria-label="设置分组">
          <div class="settings-nav-list">
            ${navItems.map((item) => `
              <button class="settings-nav-item ${sub === item.id ? "active" : ""}" data-settings-sub="${item.id}" data-focusable="true" role="tab" aria-selected="${sub === item.id}">
                <span class="settings-nav-icon">${navIcons[item.id]}</span>
                <span class="settings-nav-copy">
                  <strong>${esc(item.label)}${item.dot ? `<span class="settings-nav-dot" aria-label="有更新"></span>` : ""}</strong>
                  <span>${esc(item.desc)}</span>
                </span>
              </button>
            `).join("")}
          </div>
        </aside>
        <section class="settings-pane">
          <div class="settings-pane-scroll">
            ${paneHtml}
          </div>
        </section>
      </div>
    `;
  }

  // ---------------- Console View 2: Unified Game Hardware Profile + OptiScaler Suite ----------------
  function renderTuneView() {
    const snap = state.snapshot;
    const settings = snap?.settings || {};
    const sys = snap?.systemControl || {};
    const games = snap?.games || [];
    const active = getActiveGame();
    const presets = snap?.presets || [];
    const frozen = snap?.frozenGames || [];
    const hp = getHwProfile();
    const isNvidiaGpu = hp.gpuVendor === "NVIDIA";
    const compatEntry = active ? snap?.gameCompatMap?.[active.id] : null;
    const kernel = getActiveKernelInfo();
    const cfg = state.config;

    const curTdp = settings.currentTdpWatts || 40;
    const perGameProfiles = settings.perGameProfiles || {};
    const gamePerf = active ? (perGameProfiles[active.id] || {
      gameId: active.id,
      gameName: active.title,
      enabled: false,
      tdpWatts: curTdp,
      refreshRateHz: 0,
      cpuMaxFreqMhz: 0
    }) : null;

    const inj = active?.injection;
    const isUninjectedPreview = !inj?.isInjected && !state._userModifiedConfig;
    const injBadge = inj?.isInjected
      ? `<span class="pill-badge blue">已注入 · ${esc(formatConfigSummary(inj.appliedConfig || cfg, true))}</span>`
      : `<span class="pill-badge">原生未注入</span>`;

    const hasCustomAdvanced = cfg.fgInputMode !== "auto" || cfg.proxyDllName !== "auto" || cfg.fsr4Watermark || !cfg.spoofDxgi;
    const kernelShort = kernel.slot === "OptiScalerNightly" ? "Nightly v10+" : "Stable v0.9.4";
    const xeFgMult = Math.min(4, Math.max(2, Number(cfg.xeFgMultiplier) || 2));
    const xeFgDmfg = !!cfg.xeFgDynamicMfg;
    const xeFgDmfgTarget = (Number(cfg.xeFgDynamicTargetFps) || 0) >= 10 ? Number(cfg.xeFgDynamicTargetFps) : 0;
    const canLiveToggleFg = !!inj?.isInjected && ((inj.appliedConfig?.fgType || cfg.fgType) !== "nofg");

    return `
      <div class="tune-layout">
        <div class="tune-left">
          <div class="hero-card">
            <div class="hero-banner" style="height:100px;">
              ${active && (active.heroImageUrl || active.coverImageUrl)
                ? `<img class="hero-banner-img" src="${esc(active.heroImageUrl || active.coverImageUrl)}" alt="${esc(active.title)}" />`
                : `<div class="hero-banner-img" style="background:linear-gradient(135deg,#1c2330,#101319)"></div>`}
              <div class="hero-banner-scrim"></div>
              <div class="hero-top-pills">
                ${active?.isCurrentlyRunning
                  ? `<span class="pill-badge live">正在运行</span>`
                  : `<span class="pill-badge">${active ? esc(active.platform) : "未发现目标"}</span>`}
                ${injBadge}
              </div>
              <div class="hero-title-row">
                ${active?.logoImageUrl
                  ? `<img class="hero-logo" src="${esc(active.logoImageUrl)}" alt="${esc(active.title)}" onerror="this.style.display='none';this.nextElementSibling.style.display='block';" /><h2 class="hero-title" style="display:none">${esc(active?.title)}</h2>`
                  : `<h2 class="hero-title">${esc(active?.title || "请扫描或添加游戏目录")}</h2>`}
              </div>
            </div>

            <div class="hero-body" style="padding:8px 12px 10px;gap:7px;">
              <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
                <div class="cap-strip">${active ? renderCapabilities(active) : ""}</div>
                <div style="display:flex;gap:5px;flex-shrink:0;flex-wrap:wrap;justify-content:flex-end;">
                  ${active && (isCustomGame(active) || !active.coverImageUrl)
                    ? `<button id="btnEditGameCover" class="btn btn-sm" data-focusable="true" title="在线刮削或导入本地封面">${active.coverImageUrl ? "换封面" : "刮削封面"}</button>`
                    : ""}
                  ${isCustomGame(active)
                    ? `<button id="btnRemoveActiveCustomGame" class="btn btn-sm btn-danger-soft" data-focusable="true" title="从游戏库移除此自定义游戏">移除</button>`
                    : ""}
                  <button id="btnOpenConsoleGamePicker" class="btn btn-sm btn-primary" data-focusable="true">切换游戏 (${games.length}) ▸</button>
                  <button id="btnAddExeInline" class="btn btn-sm" data-focusable="true">+ EXE</button>
                </div>
              </div>
            </div>
          </div>

          <!-- Unified Per-Game Hardware Performance Profile Card -->
          ${active && gamePerf ? `
            <div class="hh-card" style="padding:9px 11px;display:flex;flex-direction:column;gap:6px;">
              <div style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:6px;">
                <span class="hh-card-title">${hp.shouldManageTdpAndFan !== false ? "游戏专属功耗、刷新率与陀螺仪" : (isDesktopCompanionMode() ? "游戏专属刷新率" : "游戏专属刷新率与陀螺仪")}</span>
                <div style="display:flex;align-items:center;flex-wrap:wrap;gap:5px;flex-shrink:0;">
                  ${hp.shouldManageTdpAndFan !== false ? `
                    <button class="pill-btn small" style="white-space:nowrap;" data-quick-game-scene="vn" data-focusable="true">10W 省电</button>
                    <button class="pill-btn small" style="white-space:nowrap;" data-quick-game-scene="act" data-focusable="true">25W 动作</button>
                  ` : ""}
                  ${renderSwitch("swGamePerfEnabled", !!gamePerf.enabled)}
                </div>
              </div>

              <div class="game-perf-tune-stack">
                <div class="game-perf-cell">
                  <span>${hp.shouldManageTdpAndFan !== false ? "功耗与刷新率" : "专属刷新率"}</span>
                  <div style="display:flex;align-items:center;flex-wrap:wrap;gap:5px;max-width:100%;min-width:0;">
                    ${hp.shouldManageTdpAndFan !== false ? `
                      <div class="bento-inline-stepper">
                        <button id="btnGamePerfTdpDec" class="step-btn" data-focusable="true">−</button>
                        <span>${gamePerf.tdpWatts || curTdp}W</span>
                        <button id="btnGamePerfTdpInc" class="step-btn" data-focusable="true">+</button>
                      </div>
                    ` : ""}
                    ${renderSegmented("data-game-perf-hz", buildGamePerfRefreshOptions(sys, true), String(gamePerf.refreshRateHz || 0), "compact")}
                  </div>
                </div>
                ${!isDesktopCompanionMode() ? `
                  <div class="game-perf-cell is-gyro">
                    <div class="game-perf-gyro-head">
                      <span>体感陀螺仪策略</span>
                      <span class="cw-row-sub">${gamePerf.gyroModeOverride ? "独立覆盖中" : "跟随全局设置"}</span>
                    </div>
                    ${renderSegmented("data-game-perf-gyro", [
                      { value: "", label: "跟随全局" },
                      { value: "off", label: "关闭" },
                      { value: "mouse", label: "模拟鼠标" },
                      { value: "right_stick", label: "右摇杆" },
                      { value: "left_stick", label: "左摇杆" },
                      { value: "dsu", label: "仅 DSU" },
                      { value: "both", label: "鼠标 + DSU" }
                    ], String(gamePerf.gyroModeOverride || ""), "compact")}
                  </div>
                ` : ""}
              </div>
            </div>
          ` : ""}

          <div class="action-dock" style="padding:10px 12px;gap:7px;">
            <button id="btnInject" class="btn btn-primary" data-focusable="true" ${!active || state.busy ? "disabled" : ""}>
              ${svgIcon("bolt")}
              <span>${inj?.isInjected ? "应用超分设置并重新注入" : "一键注入推荐超分"}</span>
            </button>

            <div class="action-row-2">
              ${active?.isCurrentlyRunning
                ? `<button id="btnInjectRestart" class="btn" data-focusable="true" ${state.busy ? "disabled" : ""}>${svgIcon("restart")}<span>注入并重开</span></button>`
                : `<button id="btnLaunchGame" class="btn" data-focusable="true" ${!active || state.busy ? "disabled" : ""}>${svgIcon("play")}<span>启动游戏</span></button>`}
              <button id="btnRestore" class="btn btn-danger-soft" data-focusable="true" ${!inj?.isInjected || state.busy ? "disabled" : ""}>
                ${svgIcon("undo")}
                <span>还原纯净原版</span>
              </button>
            </div>

            <div class="action-row-3">
              <button id="btnSendInsert" class="btn btn-sm" data-focusable="true">${svgIcon("menu")}<span>游戏内菜单</span></button>
              <button id="btnInspectLog" class="btn btn-sm" data-focusable="true" ${!active ? "disabled" : ""}>${svgIcon("doc")}<span>查看 INI</span></button>
              <button id="btnOpenFolder" class="btn btn-sm" data-focusable="true" ${!active ? "disabled" : ""}>${svgIcon("folder")}<span>游戏目录</span></button>
            </div>
          </div>

          <div class="tune-summary-card">
            <div class="tune-summary-row">
              <span>超分内核与方案</span>
              <strong>${esc(kernelShort)} · ${esc(formatConfigSummary(inj?.isInjected ? (inj.appliedConfig || cfg) : cfg, true))}</strong>
            </div>
            <div class="tune-summary-row">
              <span>游戏内快捷键</span>
              <strong>Insert 呼出菜单 · End 开关插帧</strong>
            </div>
          </div>
        </div>

        <div class="tune-right">
          ${renderFrozenGamesCapsule(frozen, false)}
          ${state.snapshot?.memoryHealth?.lowCommitHeadroom ? `
            <div class="mem-alert-card">
              <div class="mem-alert-copy">
                <div class="mem-alert-title">检测到虚拟内存偏小（提交上限 ${esc(state.snapshot.memoryHealth.commitLimitGb)} GB）</div>
                <div class="mem-alert-sub">大型 DX12 游戏易报显存不足，建议一键扩容分页文件。</div>
              </div>
              <button class="mem-alert-btn" id="btnExpandPagefile" data-focusable="true">扩容至 24–40GB</button>
            </div>` : ""}

          ${(() => {
            const catalogCount = Number(snap?.compatCatalogCount) || 0;
            const wikiCount = Number(snap?.compatWikiCount) || 0;
            if (compatEntry) {
              const isCaution = compatEntry.status === "caution";
              const isNotWorking = compatEntry.status === "not_working";
              return `
                <div class="compat-verified-card">
                  <div class="compat-verified-copy">
                    <div class="compat-verified-title">
                      <span>${isNotWorking ? "❌ 社区反馈暂不兼容" : (isCaution ? "⚠️ 社区实测适配方案（注意反作弊）" : "✅ 社区实测适配方案")}</span>
                      <span class="hh-card-badge live">推荐代理 ${esc(compatEntry.recommendedProxyDll || "dxgi.dll")}</span>
                      ${compatEntry.source === "optiscaler-wiki" ? `<span class="hh-card-badge">官方 Wiki</span>` : ""}
                    </div>
                    <div class="compat-param-chips">
                      <span class="compat-param-chip accent">代理 DLL: ${esc(compatEntry.recommendedProxyDll || "dxgi.dll")}</span>
                      ${compatEntry.supportedInputs ? `<span class="compat-param-chip">支持输入: ${esc(compatEntry.supportedInputs)}</span>` : ""}
                      <span class="compat-param-chip">插帧运动源: ${esc(formatFgInputBadge(compatEntry.recommendedFgInput))}</span>
                      <span class="compat-param-chip">OptiPatcher: ${isNvidiaGpu ? "N 卡自动跳过" : (compatEntry.enableOptiPatcher === false ? "关闭" : "开启")}</span>
                      <span class="compat-param-chip">Streamline: ${isNvidiaGpu ? "N 卡原生" : (compatEntry.streamlineSpoofing ? "开启" : "关闭")}</span>
                    </div>
                    <div class="compat-verified-note">${esc(compatEntry.note || "已验证稳定兼容，建议一键套用推荐代理与参数")}</div>
                  </div>
                  <div style="display:flex;flex-direction:column;gap:5px;flex-shrink:0;">
                    <button id="btnApplyGameCompat" class="btn btn-sm btn-primary" data-focusable="true">一键套用实测参数</button>
                    <div style="display:flex;gap:5px;">
                      <button id="btnOpenCompatBrowser" class="btn btn-sm" style="flex:1;" data-focusable="true">社区库 (${catalogCount}) ▸</button>
                      ${compatEntry.wikiUrl ? `<button class="btn btn-sm" data-open-wiki-url="${esc(compatEntry.wikiUrl)}" data-focusable="true">Wiki ↗</button>` : ""}
                    </div>
                  </div>
                </div>
              `;
            }
            return `
              <div class="compat-empty-strip">
                <span>📚 社区实测配置库已收录 <strong>${catalogCount}</strong> 款游戏${wikiCount > 0 ? `（含 OptiScaler 官方 Wiki ${wikiCount} 款）` : "（可一键同步官方 Wiki 720+ 款）"}</span>
                <button id="btnOpenCompatBrowser" class="btn btn-sm" data-focusable="true">浏览 / 同步社区库 ▸</button>
              </div>
            `;
          })()}

          ${presets.length > 0 ? `
            ${(() => {
              const topPresets = presets.slice(0, 4);
              const activePresetObj = topPresets.find((p) => p.id === state.selectedPresetId) || presets.find((p) => p.id === state.selectedPresetId) || topPresets[0];
              return `
                <div class="gpu-preset-strip">
                  <div class="gpu-preset-head">
                    <span class="gpu-preset-label">显卡智能预设（点击一键填入下方参数）</span>
                    <span class="hh-card-badge live">${esc(isDesktopCompanionMode() ? `${getRealGpuLabel()}${hp.dedicatedVramMb > 0 ? ` · ${Math.round(hp.dedicatedVramMb / 1024)}GB` : ""}` : (hp.gpuTierLabel || getShortGpuName()))}</span>
                  </div>
                  <div class="gpu-preset-pills">
                    ${topPresets.map((p) => `
                      <button class="gpu-preset-pill ${state.selectedPresetId === p.id ? "active" : ""}" data-preset="${esc(p.id)}" data-focusable="true" title="${esc(p.description || "")}">
                        <div class="gpu-preset-pill-top">
                          <span class="gpu-preset-name">${esc(p.name)}</span>
                          ${p.badge ? `<span class="gpu-preset-badge">${esc(p.badge)}</span>` : ""}
                        </div>
                        ${p.subtitle ? `<span class="gpu-preset-sub">${esc(p.subtitle)}</span>` : ""}
                      </button>
                    `).join("")}
                  </div>
                  ${activePresetObj ? `
                    <div class="gpu-preset-explain">
                      <strong>${state.selectedPresetId === "custom" ? "当前为自定义参数：" : `已选「${esc(activePresetObj.name)}」：`}</strong>${esc(activePresetObj.description || activePresetObj.subtitle || "")}${activePresetObj.recommendedFor ? ` · 适用：${esc(activePresetObj.recommendedFor)}` : ""}
                    </div>
                  ` : ""}
                </div>
              `;
            })()}
          ` : ""}

          ${renderMissingComponentsCard(cfg, false)}

          <div>
            <div class="section-label">
              <span>OptiScaler 超分辨率与插帧参数 (${esc(kernelShort)})</span>
              <span>${isUninjectedPreview ? "待注入预览" : `已生效：${esc(formatConfigSummary(inj?.appliedConfig || cfg))}`}</span>
            </div>
            <div class="cw-group ${isUninjectedPreview ? "uninjected-preview" : ""}">
              <div class="cw-row">
                <div class="cw-row-copy">
                  <span class="cw-row-title">超分辨率模型 (SR)</span>
                  <span class="cw-row-sub">${esc(isNvidiaGpu
                    ? `${getShortGpuName()} 推荐原生 DLSS；FSR 4.1 仅支持 AMD RDNA 2+，备选 XeSS 2 / 3 或 FSR 3.1`
                    : (hp.gpuTier === "AmdRdna4"
                      ? `${getShortGpuName()} 推荐原生 FP8 FSR 4 管线`
                      : (hp.gpuVendor === "Intel"
                        ? `${getShortGpuName()} 推荐硬件 XMX XeSS 2 / 3 超分`
                        : `${getShortGpuName()} 推荐 FSR 4.1.2；追求更高帧可选 Lite`)))}</span>
                </div>
                ${renderSegmented("data-sr-mode", getSrOptionsForGpu(false), cfg.srMode)}
              </div>

              <div class="cw-row">
                <div class="cw-row-copy">
                  <span class="cw-row-title">帧生成技术 (Frame Gen)</span>
                  <span class="cw-row-sub">${esc(isNvidiaGpu
                    ? (hp.gpuTier === "NvidiaRtx40Plus"
                      ? "游戏自带 DLSS-G 选「原生 DLSS FG/MFG」直通 50 系 2X–4X；无原生插帧选 XeFG (XeSS 3) / OptiFG"
                      : "RTX 20/30 免下载即享 XeFG (XeSS 3) / OptiFG 插帧；也支持离线导入 Nukem 桥接")
                    : "支持 DLSS-G 选 XeFG (XeSS 3)；无原生插帧选 OptiFG")}</span>
                </div>
                ${renderSegmented("data-fg-type", getFgOptionsForGpu(false), cfg.fgType)}
              </div>

              ${cfg.fgType === "dlssg_native" ? `
                <div class="cw-row">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">原生 DLSS FG / RTX 50 多倍帧生成直通中</span>
                    <span class="cw-row-sub">OptiScaler 不劫持游戏内置 DLSS-G，请在游戏内或 NVIDIA App 自由开关 2X / 3X / 4X 多倍帧生成（仅限原生支持 DLSS-G 的游戏）</span>
                  </div>
                  <span class="hh-card-badge live">硬件直通</span>
                </div>
              ` : ""}

              ${cfg.fgType === "xefg" ? `
                <div class="cw-row">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">XeFG 插帧倍率 (MFG)</span>
                    <span class="cw-row-sub">2X 甜点 · 3X 推荐多帧 · 4X 算力开销更高（改固定倍率需「注入并重开」）</span>
                  </div>
                  ${renderSegmented("data-xefg-mult", [
                    { value: "2", label: "2X" },
                    { value: "3", label: "3X" },
                    { value: "4", label: "4X" }
                  ], String(xeFgMult), "compact")}
                </div>

                <div class="cw-row">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">动态多帧 (DMFG)</span>
                    <span class="cw-row-sub">游戏内按目标帧率在 1X–${xeFgMult}X 间自动实时升降</span>
                  </div>
                  ${renderSwitch("swXeFgDmfg", xeFgDmfg)}
                </div>

                ${xeFgDmfg ? (() => {
                  const mon = getMonitorRefreshProfile(sys);
                  const dmfgOpts = buildDmfgTargetOptions(sys, false);
                  const isCustomDmfg = xeFgDmfgTarget > 0 && !dmfgOpts.some((o) => Number(o.value) === xeFgDmfgTarget);
                  return `
                  <div class="cw-row">
                    <div class="cw-row-copy">
                      <span class="cw-row-title">DMFG 目标帧率</span>
                      <span class="cw-row-sub">${xeFgDmfgTarget > 0 && isCustomDmfg ? `当前自定义 ${xeFgDmfgTarget} FPS · ` : ""}自动贴合当前主屏（${esc(mon.name || "主显示器")} ${mon.activeHz}Hz → 推荐 ${mon.vrrCap || mon.activeHz} FPS）</span>
                    </div>
                    <div class="seg-group compact">
                      ${dmfgOpts.map((o) => `
                        <button class="seg-btn ${String(xeFgDmfgTarget) === o.value ? "active" : ""}" data-xefg-dmfg-fps="${o.value}" data-focusable="true">${esc(o.label)}</button>
                      `).join("")}
                      <button class="seg-btn ${isCustomDmfg ? "active" : ""}" data-opti-fps-custom="dmfg" data-focusable="true" title="自定义 DMFG 目标帧率 (15–500 FPS)">${isCustomDmfg ? `${xeFgDmfgTarget}✎` : "自定义"}</button>
                    </div>
                  </div>
                `;
                })() : ""}
              ` : ""}

              ${canLiveToggleFg ? `
                <div class="cw-row">
                  <div class="cw-row-copy">
                    <span class="cw-row-title">游戏内实时插帧开关 (免菜单 / 免重启)</span>
                    <span class="cw-row-sub">直接触发 OptiScaler 原生热键 (End / FGShortcutKey) 实时开关 FG</span>
                  </div>
                  <button id="btnToggleLiveFg" class="btn btn-sm xefg-live-fg-btn" data-focusable="true">实时开关 FG</button>
                </div>
              ` : ""}

              ${(() => {
                const mon = getMonitorRefreshProfile(sys);
                const curCap = Number(cfg.framerateLimit) || 0;
                const fpsOpts = buildOptiFpsLimitOptions(sys, false);
                const isCustomCap = curCap > 0 && !fpsOpts.some((o) => Number(o.value) === curCap);
                const monHint = mon.name
                  ? `主显示器 ${mon.name} · 当前 ${mon.activeHz}Hz${mon.maxHz > mon.activeHz ? `（最高 ${mon.maxHz}Hz）` : ""}，VRR 推荐 ${mon.vrrCap} FPS；降分辨率更高刷可点「自定义」`
                  : `当前主屏 ${mon.activeHz}Hz，VRR 推荐 ${mon.vrrCap} FPS；降分辨率高刷可点「自定义」设至 500 FPS`;
                return `
                  <div class="cw-row">
                    <div class="cw-row-copy">
                      <span class="cw-row-title">平滑帧率上限 (Reflex / XeLL)</span>
                      <span class="cw-row-sub">${esc(monHint)}</span>
                    </div>
                    <div class="seg-group">
                      ${fpsOpts.map((o) => `
                        <button class="seg-btn ${String(curCap) === o.value ? "active" : ""}" data-fps-limit="${o.value}" data-focusable="true">${esc(o.label)}</button>
                      `).join("")}
                      <button class="seg-btn ${isCustomCap ? "active" : ""}" data-opti-fps-custom="framerateLimit" data-focusable="true" title="自定义任意锁帧上限 (15–500 FPS)">${isCustomCap ? `${curCap}✎` : "自定义"}</button>
                    </div>
                  </div>
                `;
              })()}

              <div class="cw-row">
                <div class="cw-row-copy">
                  <span class="cw-row-title">${isNvidiaGpu ? "Fakenvapi / Anti-Lag 2 (N 卡请保持关闭)" : "AMD Anti-Lag 2 低延迟映射"}</span>
                </div>
                ${renderSwitch("swFakenvapi", !!cfg.enableFakenvapi)}
              </div>

              <div class="cw-row">
                <div class="cw-row-copy">
                  <span class="cw-row-title">防撕裂同步 (V-Sync / VRR)</span>
                </div>
                <div class="comp-actions">
                  ${!snap?.vrrWindowedEnabled ? `<button id="btnEnableVrr" class="btn btn-sm" data-focusable="true">开启 VRR</button>` : ""}
                  ${renderSegmented("data-vsync-mode", [
                    { value: "on", label: "防撕裂" },
                    { value: "auto", label: "跟随游戏" },
                    { value: "off", label: "强制关" }
                  ], cfg.vsyncMode || "on", "compact")}
                </div>
              </div>
            </div>
          </div>

          <div class="cw-group">
            <button id="btnToggleAdvanced" class="cw-disclosure-btn" data-focusable="true">
              <span>底层兼容参数 ${hasCustomAdvanced ? "(已自定义)" : ""}</span>
              <span style="display:inline-flex;align-items:center;gap:8px;">
                <span class="cw-disclosure-summary">
                  FGInput: ${esc(cfg.fgInputMode)} · Proxy: ${esc(cfg.proxyDllName)} · DXGI: ${cfg.spoofDxgi ? "ON" : "OFF"}
                </span>
                ${svgIcon("chevron")}
              </span>
            </button>
            ${state.advancedOpen ? `
              <div class="cw-disclosure-body">
                <div class="cw-row">
                  <span class="cw-row-title">插帧运动源 (FGInput)</span>
                  ${renderSegmented("data-fg-input", [
                    { value: "auto", label: "智能自动" },
                    { value: "dlssg", label: "DLSS-G" },
                    { value: "upscaler", label: "通用光流" }
                  ], cfg.fgInputMode, "compact")}
                </div>
                <div class="cw-row">
                  <span class="cw-row-title">DLL 注入代理名</span>
                  ${renderSegmented("data-proxy-dll", [
                    { value: "auto", label: "auto" },
                    { value: "dxgi.dll", label: "dxgi.dll" },
                    { value: "version.dll", label: "version.dll" },
                    { value: "winmm.dll", label: "winmm.dll" }
                  ], cfg.proxyDllName, "compact")}
                </div>
                <div class="cw-row">
                  <span class="cw-row-title">FSR 4.1.2 验证水印</span>
                  ${renderSwitch("swWatermark", !!cfg.fsr4Watermark)}
                </div>
                <div class="cw-row">
                  <span class="cw-row-title">OptiPatcher 运行时解锁</span>
                  ${renderSwitch("swOptiPatcher", !!cfg.enableOptiPatcher)}
                </div>
                <div class="cw-row">
                  <span class="cw-row-title">DXGI 显卡身份伪装（真实显存直通）</span>
                  ${renderSwitch("swSpoofDxgi", !!cfg.spoofDxgi)}
                </div>
              </div>
            ` : ""}
          </div>
        </div>
      </div>
    `;
  }

  function renderLibraryView() {
    const games = state.snapshot?.games || [];
    const active = getActiveGame();
    const q = state.searchQuery.trim().toLowerCase();

    const filtered = games.filter((g) => {
      if (q && !g.title.toLowerCase().includes(q) && !g.targetRenderDirectory.toLowerCase().includes(q)) {
        return false;
      }
      if (state.libraryFilter === "upscaler") return !!g.nativeUpscalers?.hasAnyUpscaler;
      if (state.libraryFilter === "injected") return !!g.injection?.isInjected;
      if (state.libraryFilter === "running") return !!g.isCurrentlyRunning;
      return true;
    });

    return `
      <div class="library-shell">
        <div class="library-toolbar">
          <div class="toolbar-left">
            <button id="btnLibBackToTune" class="btn btn-sm" data-focusable="true">‹ 返回当前调优</button>
            <div class="search-box">
              ${svgIcon("search")}
              <input id="libSearchInput" type="text" placeholder="搜索已安装游戏..." value="${esc(state.searchQuery)}" />
            </div>
            ${renderSegmented("data-lib-filter", [
              { value: "all", label: `全部 (${games.length})` },
              { value: "upscaler", label: "支持超分" },
              { value: "injected", label: "已注入" },
              { value: "running", label: "运行中" }
            ], state.libraryFilter, "compact")}
          </div>

          <div class="toolbar-left">
            ${renderSegmented("data-lib-layout", [
              { value: "posters", label: "海报墙" },
              { value: "list", label: "列表" }
            ], state.libraryLayout, "compact")}
            <button id="btnScanGames" class="btn btn-sm" data-focusable="true">重新扫描目录</button>
            <button id="btnAddExeLib" class="btn btn-sm btn-primary" data-focusable="true">+ 添加本地 EXE</button>
          </div>
        </div>

        ${state.libraryLayout === "list" ? `
          <div class="lib-list-grid">
            ${filtered.length === 0 ? `
              <div class="cw-group" style="padding:28px;text-align:center;color:var(--text-secondary);">
                未找到匹配的游戏。点击右上角「重新扫描目录」或手动添加游戏主程序 (.exe)。
              </div>
            ` : filtered.map((g) => {
              const caps = g.nativeUpscalers || {};
              const capTag = caps.hasDlssG ? "DLSS-G" : caps.hasDlss ? "DLSS" : caps.hasXeSs ? "XeSS" : "常规";
              const isSel = active && active.id === g.id;
              const custom = isCustomGame(g);
              return `
                <div role="button" tabindex="0" class="lib-list-row ${isSel ? "active" : ""}" data-open-game="${esc(g.id)}" data-focusable="true">
                  <div class="lib-list-main">
                    <strong>${esc(g.title)}</strong>
                    <span class="lib-list-path">${esc(g.platform)} · ${esc(g.engine)} · ${esc(g.targetRenderDirectory)}</span>
                  </div>
                  <div class="lib-list-badges">
                    ${custom ? `<span class="pill-badge">自定义</span>` : ""}
                    <span class="pill-badge ${caps.hasDlss ? "blue" : ""}">${capTag}</span>
                    ${g.isCurrentlyRunning ? `<span class="pill-badge live">运行中</span>` : ""}
                    <span class="pill-badge ${g.injection?.isInjected ? "blue" : ""}">${g.injection?.isInjected ? "已注入" : "原生未注入"}</span>
                    ${custom || !g.coverImageUrl
                      ? `<button type="button" class="lib-row-act-btn" data-edit-cover="${esc(g.id)}" title="刮削 / 更换封面">${g.coverImageUrl ? "封面" : "刮封面"}</button>`
                      : ""}
                    ${custom
                      ? `<button type="button" class="lib-row-act-btn is-danger" data-remove-custom-game="${esc(g.id)}" title="从游戏库移除此自定义游戏">删除</button>`
                      : ""}
                  </div>
                </div>
              `;
            }).join("")}
          </div>
        ` : `
        <div class="poster-grid">
          ${filtered.length === 0 ? `
            <div class="cw-group" style="grid-column: 1 / -1; padding: 28px; text-align:center; color:var(--text-secondary);">
              未找到匹配的游戏。点击右上角「重新扫描目录」或手动添加游戏主程序 (.exe)。
            </div>
          ` : filtered.map((g) => {
            const caps = g.nativeUpscalers || {};
            const capTag = caps.hasDlssG ? "DLSS-G" : caps.hasDlss ? "DLSS" : caps.hasXeSs ? "XeSS" : "常规";
            const custom = isCustomGame(g);
            const statusText = g.injection?.isInjected ? "已注入 · 可配置" : g.isCurrentlyRunning ? "运行中" : (custom ? `自定义 · ${g.engine}` : `${g.engine}`);
            return `
              <div role="button" tabindex="0" class="poster-card ${active && active.id === g.id ? "active" : ""}"
                   data-open-game="${esc(g.id)}"
                   data-focusable="true">
                ${g.coverImageUrl
                  ? `<img class="poster-img" src="${esc(g.coverImageUrl)}" alt="${esc(g.title)}" onerror="this.style.display='none';this.nextElementSibling.style.display='flex';" />
                     <div class="poster-fallback" style="display:none"><span style="font-weight:700;color:#c7d2e4">${esc(g.title)}</span></div>`
                  : `<div class="poster-fallback"><span style="font-weight:700;color:#c7d2e4">${esc(g.title)}</span></div>`}
                <div class="poster-scrim"></div>
                <div class="poster-top">
                  <span class="pill-badge ${caps.hasDlss ? "blue" : ""}">${capTag}</span>
                  <div class="poster-top-right">
                    ${g.injection?.isInjected
                      ? `<span class="pill-badge blue">已注入</span>`
                      : g.isCurrentlyRunning ? `<span class="pill-badge live">运行中</span>` : ""}
                    ${custom || !g.coverImageUrl ? `
                      <button type="button" class="poster-icon-btn" data-edit-cover="${esc(g.id)}" title="在线刮削或导入本地封面" aria-label="刮削封面">
                        <svg viewBox="0 0 24 24" width="12" height="12" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                          <rect x="3" y="3" width="18" height="18" rx="2"></rect>
                          <circle cx="8.5" cy="8.5" r="1.5"></circle>
                          <polyline points="21 15 16 10 5 21"></polyline>
                        </svg>
                      </button>
                    ` : ""}
                    ${custom ? `
                      <button type="button" class="poster-icon-btn is-danger" data-remove-custom-game="${esc(g.id)}" title="移除自定义游戏" aria-label="删除自定义游戏">
                        <svg viewBox="0 0 24 24" width="12" height="12" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
                          <line x1="18" y1="6" x2="6" y2="18"></line>
                          <line x1="6" y1="6" x2="18" y2="18"></line>
                        </svg>
                      </button>
                    ` : ""}
                  </div>
                </div>
                <div class="poster-bottom">
                  <div class="poster-title">${esc(g.title)}</div>
                  <div class="poster-sub">${esc(statusText)}</div>
                </div>
              </div>
            `;
          }).join("")}
        </div>`}
      </div>
    `;
  }

  function renderComponentsView() {
    const snap = state.snapshot;
    const comps = snap?.components || [];
    const custom = snap?.customExtensions || [];
    const activeSlot = snap?.settings?.activeOptiScalerSlot || "OptiScalerNightly";

    return `
      <div class="page-scroll">
        <div>
          <div class="section-label"><span>默认注入内核版本</span></div>
          <div class="cw-group">
            <div class="cw-row">
              <div class="cw-row-copy">
                <span class="cw-row-title">OptiScaler 核心版本选择</span>
                <span class="cw-row-sub">Nightly v10+ 原生支持 FSR 4.1.2 INT8 / Lite 与新版 XeFG 参数；Stable 为 v0.9.4 保守版本</span>
              </div>
              ${renderSegmented("data-active-slot", [
                { value: "OptiScalerNightly", label: "Nightly v10+ (推荐)" },
                { value: "OptiScalerStable", label: "Stable v0.9.4" }
              ], activeSlot)}
            </div>
          </div>
        </div>

        <div>
          <div class="section-label">
            <span>官方核心组件缓存 (来自 GitHub Releases)</span>
            <button id="btnRefreshComps" class="btn btn-sm" data-focusable="true">检查最新版本</button>
          </div>
          <div class="cw-group">
            ${comps.map((c) => {
              const pct = state.progressBySlot[c.slot];
              const statusTag = c.isInstalled
                ? (c.hasUpdate ? `<span class="pill-badge warn">可更新 ${esc(c.latestVersion || "")}</span>` : `<span class="pill-badge live">已就绪</span>`)
                : `<span class="pill-badge">未安装</span>`;
              return `
                <div class="cw-row">
                  <div class="cw-row-copy">
                    <div style="display:flex;align-items:center;gap:8px;">
                      <span class="cw-row-title">${esc(c.displayName)}</span>
                      ${statusTag}
                      ${c.slot === activeSlot ? `<span class="pill-badge blue">默认使用</span>` : ""}
                    </div>
                    <span class="cw-row-sub">
                      本地版本：${esc(c.installedVersion || "未安装")} · 在线版本：${esc(c.latestVersion || "待查询")}
                    </span>
                    ${c.description ? `<span class="comp-desc">${esc(c.description)}</span>` : ""}
                  </div>
                  <div class="comp-actions">
                    ${typeof pct === "number" && pct > 0 && pct < 100
                      ? `<div class="comp-progress"><div class="comp-progress-fill" style="width:${pct}%"></div></div>`
                      : ""}
                    <button class="btn btn-sm" data-import-comp="${esc(c.slot)}" data-focusable="true">导入离线包</button>
                    <button class="btn btn-sm btn-primary" data-install-comp="${esc(c.slot)}" data-focusable="true">
                      ${c.isInstalled ? (c.hasUpdate ? "更新" : "重装") : "下载安装"}
                    </button>
                  </div>
                </div>
              `;
            }).join("")}
          </div>
        </div>

        <div>
          <div class="section-label">
            <span>自定义附加 DLL / ASI 扩展</span>
            <button id="btnImportExt" class="btn btn-sm" data-focusable="true">+ 导入扩展文件</button>
          </div>
          <div class="cw-group">
            ${custom.length === 0 ? `
              <div class="cw-row">
                <div class="cw-row-copy">
                  <span class="cw-row-title">暂无自定义扩展</span>
                  <span class="cw-row-sub">可导入第三方帧生成模组或自定义 ASI 插件，与主内核同步注入</span>
                </div>
              </div>
            ` : custom.map((ext) => `
              <div class="cw-row">
                <div class="cw-row-copy">
                  <span class="cw-row-title">${esc(ext.fileName)}</span>
                  <span class="cw-row-sub">${Math.round((ext.sizeBytes || 0) / 1024)} KB</span>
                </div>
                <div class="comp-actions">
                  ${renderSwitch(`ext_${esc(ext.fileName)}`, !!ext.enabled)}
                  <button class="btn btn-sm btn-danger-soft" data-delete-ext="${esc(ext.fileName)}" data-focusable="true">删除</button>
                </div>
              </div>
            `).join("")}
          </div>
        </div>
      </div>
    `;
  }

  function renderOptiContainerView() {
    const subContent = state.optiSubTab === "library"
      ? renderLibraryView()
      : renderTuneView();
    const optiSubtitle = canManageTdpAndFan()
      ? "专属功耗 · 刷新率 · FSR 4.1.2 · XeFG 一站式配置"
      : (isDesktopCompanionMode()
        ? "全系显卡超分 · 社区实测方案 · 游戏专属刷新率"
        : "全系超分 · 专属刷新率 · 体感陀螺仪一站式配置");

    return `
      <div style="display:flex;flex-direction:column;height:100%;min-height:0;">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;padding-top:2px;">
          <div class="sub-nav-bar" role="tablist" aria-label="游戏与超分子功能">
            <button class="sub-tab-btn ${state.optiSubTab !== "library" ? "active" : ""}" data-opti-sub="tune" data-focusable="true">游戏配置与超分</button>
            <button class="sub-tab-btn ${state.optiSubTab === "library" ? "active" : ""}" data-opti-sub="library" data-focusable="true">游戏海报库</button>
          </div>
          <div style="display:flex;align-items:center;gap:8px;">
            <span style="font-size:11.5px;color:var(--text-muted);">${esc(optiSubtitle)}</span>
            <button id="btnOptiGoSettingsComps" class="bento-link-pill" data-focusable="true">组件与许可 ▸</button>
          </div>
        </div>
        <div style="flex:1;min-height:0;display:flex;flex-direction:column;">
          ${subContent}
        </div>
      </div>
    `;
  }

  // ---------------- QAM Overlay Views (Strictly <= 440px total width, Tab 1 Zero-Scroll) ----------------
  function renderQamView() {
    const snap = state.snapshot || {};
    const sys = snap.systemControl || {};
    const hw = sys.hardwareService || {};
    const settings = snap.settings || {};
    const frozen = snap.frozenGames || [];
    const active = getActiveGame();
    const games = snap.games || [];
    const daemonVer = hw.daemonVersion || 0;
    const vramUsedGb = ((sys.vramUsedMb || 0) / 1024).toFixed(1);
    const vramTotalGb = sys.vramTotalMb > 0 ? (sys.vramTotalMb / 1024).toFixed(0) : "16";
    const sharedGb = ((sys.sharedVramUsedMb || 0) / 1024).toFixed(1);

    const sunSvg = `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="4"></circle><path d="M12 2v2M12 20v2M2 12h2M20 12h2"></path></svg>`;
    const volSvg = `<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"></polygon><path d="M15.54 8.46a5 5 0 0 1 0 7.07"></path></svg>`;

    if (state.qamTab === "handheld") {
      const curTdp = settings.currentTdpWatts || 40;
      const customPresets = (settings.customTdpPresets && settings.customTdpPresets.length)
        ? settings.customTdpPresets
        : [10, 15, 20, 25, 30, 45, 60];
      const fanMode = normalizeFanModeUi(settings.fanMode);
      const manualFanPct = settings.manualFanPercent || 55;
      const boostMode = sys.cpuBoostMode || "off";
      const osdLevel = settings.overlayLevel ?? 0;
      const rtssLimit = sys.rtssInstalled ? (sys.rtssFpsLimit ?? settings.rtssFpsLimit ?? 0) : (settings.rtssFpsLimit ?? 0);
      const rtssInstalled = !!sys.rtssInstalled;
      const customApps = Array.isArray(settings.customQuickActions) ? settings.customQuickActions : [];
      const apuStr = sys.apuPowerWatts != null ? `${sys.apuPowerWatts.toFixed(1)}W` : "--W";
      const rpm = hw.fanRpm || 0;
      const hzOptions = buildRefreshOptions(sys, true);
      const activeRefreshVal = sys.isDynamicRefreshRate ? "drr" : String(sys.refreshRateHz || 120);
      const runningNow = getRunningGame();

      const perGameProfiles = settings.perGameProfiles || {};
      const gamePerf = runningNow ? (perGameProfiles[runningNow.id] || {
        gameId: runningNow.id,
        gameName: runningNow.title,
        enabled: false,
        tdpWatts: curTdp,
        refreshRateHz: 0,
        cpuMaxFreqMhz: 0
      }) : null;

      const hpQam = getHwProfile();
      const qamManageHw = hpQam.shouldManageTdpAndFan !== false;
      const qamIsDesktop = hpQam.experienceModeKey === "desktop";

      return `
        <div class="qam-body qam-zero-scroll">
          <div class="qam-live-ribbon">
            <span id="qamRibbonLeft" style="color:var(--text-primary);">${sys.currentFps > 0 ? `${sys.currentFps} FPS · ` : ""}${qamManageHw ? `APU ${apuStr} / ${curTdp}W` : esc(getRealGpuLabel())}</span>
            <span id="qamRibbonRight" style="color:var(--text-secondary);">${qamManageHw ? `C${sys.cpuTempC || "--"}°/G${sys.gpuTempC || "--"}° · ${rpm}R` : `${formatCompactTempPair(sys, false)} · ${sys.usedRamGb || "--"}G`}</span>
          </div>

          ${renderFrozenGamesCapsule(frozen, true)}

          ${!qamManageHw ? `
            <div class="qam-mode-strip ${qamIsDesktop ? "is-desktop" : "is-coexist"}">
              <span>${esc(qamIsDesktop ? "🖥️ 桌面模式 · 纯软件零驱动" : "🎮 通用掌机模式 · 保留原厂温控")}</span>
              <button id="btnQamOpenModeSettings" class="bento-link-pill" data-focusable="true">切换</button>
            </div>
          ` : (!hw.serviceRunning ? `
            <button id="btnInstallHwSvc" class="btn btn-sm btn-primary" style="width:100%;" data-focusable="true">一键启用 TDP / 风扇直控</button>
          ` : !hw.smuReady ? `
            <div style="display:flex;gap:6px;width:100%;">
              <button id="btnInstallHwSvc" class="btn btn-sm btn-primary" style="flex:1;" data-focusable="true">重试启动 PawnIO 驱动</button>
              <button id="btnOpenPawnIo" class="btn btn-sm" data-focusable="true">下载驱动</button>
            </div>
          ` : "")}

          ${qamManageHw ? `
            <!-- 1. TDP Power Slider (Full Mode only) -->
            <div class="qam-section compact-pad">
              <div class="qam-section-title">
                <span>TDP 功耗设定</span>
                <strong id="qamTdpReadout">${curTdp}W · ${esc(resolveTdpSceneLabel(curTdp))}</strong>
              </div>
              <div class="qam-preset-row">
                ${customPresets.slice(0, 6).map((w) => `
                  <button class="pill-btn qam-pill ${curTdp === w ? "active" : ""}" data-tdp-watt="${w}" data-focusable="true">${w}W</button>
                `).join("")}
              </div>
              <div style="display:flex;align-items:center;gap:6px;">
                <button id="btnTdpDec" class="step-btn qam-step" data-focusable="true">−1W</button>
                <input id="tdpRangeInput" class="hh-range" type="range" min="8" max="120" step="1" value="${curTdp}" style="flex:1;" />
                <button id="btnTdpInc" class="step-btn qam-step" data-focusable="true">+1W</button>
              </div>
            </div>
          ` : ""}

          <!-- 2. Active Running Game Instant Binding -->
          ${runningNow && gamePerf ? `
            <div class="qam-section compact-pad qam-game-bind-card">
              <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:4px;">
                <strong style="font-size:11.5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">《${esc(runningNow.title)}》专属配置</strong>
                ${renderSwitch("swGamePerfEnabled", !!gamePerf.enabled)}
              </div>
              <div style="display:flex;align-items:center;justify-content:space-between;gap:5px;">
                ${qamManageHw ? `
                  <div class="bento-inline-stepper">
                    <button id="btnGamePerfTdpDec" class="step-btn" data-focusable="true">−</button>
                    <span>${gamePerf.tdpWatts || curTdp}W</span>
                    <button id="btnGamePerfTdpInc" class="step-btn" data-focusable="true">+</button>
                  </div>
                ` : `<span class="qam-row-label">刷新率</span>`}
                ${renderSegmented("data-game-perf-hz", buildGamePerfRefreshOptions(sys, true), String(gamePerf.refreshRateHz || 0), "compact")}
              </div>
            </div>
          ` : ""}

          <!-- 3. Refresh Rate + Brightness & Volume Sliders (+ Always-Open Per-App Audio Mixer in Companion Modes) -->
          <div class="qam-section compact-pad">
            <div class="qam-section-title">
              <span>显示与音量</span>
              <span id="qamDispSummary" style="font-size:10.5px;color:var(--text-secondary);">${esc(formatRefreshTag(sys))}</span>
            </div>
            <div style="display:flex;flex-direction:column;gap:5px;">
              ${renderSegmented("data-refresh-hz", hzOptions, activeRefreshVal, "compact full")}
              ${(!qamIsDesktop || sys.brightnessSupported) ? renderStepSlider({ idPrefix: "bright", value: sys.brightnessPercent ?? 70, min: 5, displayText: sys.brightnessSupported ? `亮度 ${sys.brightnessPercent}%` : "外接屏", disabled: !sys.brightnessSupported, iconHtml: sunSvg }) : ""}
              ${renderStepSlider({ idPrefix: "vol", value: sys.volumePercent ?? 50, min: 0, muted: !!sys.isMuted, muteBtnId: "btnToggleMute", iconHtml: volSvg })}
              ${renderAudioMixerDrawer(true, !qamManageHw)}
            </div>
          </div>

          <!-- 4. OSD + RTSS (+ CPU Boost & Fan only in Full Mode) -->
          <div class="qam-section compact-pad qam-modes-list">
            <div class="qam-labeled-row">
              <span class="qam-row-label">性能悬浮窗</span>
              <div class="seg-group compact">
                ${[
                  { v: 0, label: "关闭" },
                  { v: 1, label: "极简" },
                  { v: 2, label: "紧凑" },
                  { v: 3, label: "详细" },
                  { v: 4, label: "图表" }
                ].map((o) => `
                  <button class="seg-btn ${osdLevel === o.v ? "active" : ""}" data-osd-level="${o.v}" data-focusable="true">${o.label}</button>
                `).join("")}
              </div>
            </div>

            <div class="qam-labeled-row">
              <div style="display:flex;align-items:center;gap:5px;">
                <span class="qam-row-label">RTSS 锁帧</span>
                ${!rtssInstalled ? `<button class="bento-link-pill" data-rtss-install="true" data-focusable="true">安装</button>` : ""}
              </div>
              <div class="seg-group compact">
                ${(() => {
                  const rtssPresets = buildRtssCapPresets(sys, false);
                  const isCustom = rtssLimit > 0 && !rtssPresets.includes(rtssLimit);
                  return rtssPresets.map((v) => `
                    <button class="seg-btn ${rtssLimit === v ? "active" : ""}" data-rtss-limit="${v}" data-focusable="true">${v === 0 ? "不限" : v}</button>
                  `).join("") + `<button class="seg-btn ${isCustom ? "active" : ""}" data-rtss-custom="true" data-focusable="true" title="自定义任意锁帧上限 (15–500 FPS)">${isCustom ? `${rtssLimit}✎` : "自定义"}</button>`;
                })()}
              </div>
            </div>

            ${qamManageHw ? `
              <div class="qam-labeled-row">
                <span class="qam-row-label">CPU 睿频</span>
                ${renderSegmented("data-cpu-boost", [
                  { value: "off", label: "关睿频" },
                  { value: "efficient", label: "平衡" },
                  { value: "aggressive", label: "满血" }
                ], boostMode, "compact")}
              </div>

              <div class="qam-labeled-row">
                <div style="display:flex;align-items:center;gap:6px;">
                  <span class="qam-row-label">风扇控制</span>
                  ${isBiosAutoFanMode(hw) ? `<span class="hh-card-badge">BIOS 自动温控</span>` : ""}
                </div>
                <div class="seg-group compact">
                  ${[
                    { value: "auto", label: "自动静音" },
                    { value: "curve", label: "温控曲线" },
                    { value: "manual", label: "手动定速" }
                  ].map((opt) => {
                    const biosAuto = isBiosAutoFanMode(hw);
                    const activeOpt = biosAuto ? opt.value === "auto" : fanMode === opt.value;
                    const softDis = biosAuto && opt.value !== "auto";
                    return `
                      <button class="seg-btn ${activeOpt ? "active" : ""} ${softDis ? "is-soft-disabled" : ""}" data-fan-mode="${opt.value}" data-focusable="true">${opt.label}</button>
                    `;
                  }).join("")}
                </div>
              </div>
              ${!isBiosAutoFanMode(hw) && fanMode === "manual" ? `
                <div style="display:flex;align-items:center;gap:6px;margin-top:4px;">
                  <button id="btnFanPctDec" class="step-btn qam-step" data-focusable="true">−5%</button>
                  <input id="fanManualRange" class="hh-range" type="range" min="20" max="100" step="1" value="${manualFanPct}" style="flex:1;" />
                  <span id="fanManualVal" style="font-size:12px;font-weight:700;min-width:34px;text-align:right;">${manualFanPct}%</span>
                  <button id="btnFanPctInc" class="step-btn qam-step" data-focusable="true">+5%</button>
                </div>
              ` : ""}
            ` : ""}
          </div>

          <!-- 5. Quick Actions -->
          <div class="qam-quick-grid-8 ${qamIsDesktop ? "is-desktop-qam-grid" : "qam-quick-grid-9"}">
            <button class="toolbox-tile qam-action-tile ${frozen.length > 0 ? "active" : ""}" data-toolbox="toggle_fridge" data-focusable="true">${svgIcon("fridge")}<span>${frozen.length > 0 ? `解冻(${frozen.length})` : "游戏冰箱"}</span></button>
            ${!qamIsDesktop ? `<button class="toolbox-tile qam-action-tile" data-toolbox="osk" data-focusable="true">${svgIcon("osk")}<span>屏幕键盘</span></button>` : ""}
            <button class="toolbox-tile qam-action-tile" data-toolbox="screenshot" data-focusable="true">${svgIcon("shot")}<span>区域截屏</span></button>
            ${!qamIsDesktop ? `<button id="btnToolboxMouse" class="toolbox-tile qam-action-tile ${settings.gamepadMouseModeEnabled ? "active" : ""}" data-focusable="true">${svgIcon("mouse")}<span>手柄鼠标</span></button>` : ""}
            <button class="toolbox-tile qam-action-tile" data-toolbox="taskmgr" data-focusable="true">${svgIcon("taskmgr")}<span>任务管理</span></button>
            <button class="toolbox-tile qam-action-tile" data-toolbox="task_view" data-focusable="true">${svgIcon("switchwin")}<span>切换窗口</span></button>
            <button class="toolbox-tile qam-action-tile" data-toolbox="show_desktop" data-focusable="true">${svgIcon("desktop")}<span>返回桌面</span></button>
            ${!qamIsDesktop ? `<button id="btnToggleOfflineWifi" class="toolbox-tile qam-action-tile ${sys.wifiRadioOff ? "active" : ""}" data-focusable="true" ${sys.wifiRadioSupported === false ? "disabled" : ""}>${svgIcon("wifi")}<span>${sys.wifiRadioOff ? "开 Wi-Fi" : "关 Wi-Fi"}</span></button>` : ""}
            <button id="btnKillGame" class="toolbox-tile qam-action-tile ${state.killArmed ? "armed" : ""}" data-focusable="true">${svgIcon("closegame")}<span>${state.killArmed ? "确认关闭" : "关闭游戏"}</span></button>
          </div>
          <div class="qam-custom-apps-bar">
            ${customApps.map((a) => `
              <button class="custom-app-chip" data-custom-app="${esc(a.id)}" data-focusable="true" title="${esc(a.path)}">${svgIcon("customapp")}<span>${esc(a.name)}</span></button>
            `).join("")}
            <button class="custom-app-chip is-manage" data-open-custom-apps="true" data-focusable="true">${svgIcon("customapp")}<span>${customApps.length > 0 ? "管理" : "+ 自定义程序"}</span></button>
          </div>
        </div>
      `;
    }

    if (state.qamTab === "osd") {
      const level = settings.overlayLevel ?? 0;
      const pos = settings.overlayPosition || "top-center";
      const opacity = settings.overlayOpacity ?? 0.86;
      const osdRenderer = settings.overlayRenderer || "native";
      const rtssInstalled = !!sys.rtssInstalled;
      const rtssRunning = !!sys.rtssRunning;
      const manualFanPct = settings.manualFanPercent || 55;
      const fanMode = normalizeFanModeUi(settings.fanMode);
      return `
        <div class="qam-body">
          <div class="qam-section">
            <div class="qam-section-title"><span>实时硬件数据</span></div>
            <div class="qam-kpi-grid">
              <div class="qam-kpi-card">
                <span class="pf-label">当前帧率</span>
                <strong id="qamKpiFps" class="accent-blue">${sys.currentFps > 0 ? `${sys.currentFps} FPS` : "-- FPS"}</strong>
              </div>
              ${canManageTdpAndFan() ? `
                <div class="qam-kpi-card">
                  <span class="pf-label">APU 功耗</span>
                  <strong id="qamKpiApu">${sys.apuPowerWatts != null ? `${sys.apuPowerWatts.toFixed(1)} W` : "-- W"}</strong>
                </div>
              ` : ""}
              <div class="qam-kpi-card">
                <span class="pf-label">${esc(getShortGpuName())} 频率</span>
                <strong id="qamKpiGpu">${sys.gpuUsagePercent || 0}% · ${sys.gfxClockMhz || 0}M</strong>
              </div>
              <div class="qam-kpi-card">
                <span class="pf-label">${!canManageTdpAndFan() && (sys.cpuTempC || 0) <= 0 ? "GPU 温度" : "核心温度"}</span>
                <strong id="qamKpiTemp">${(canManageTdpAndFan() || (sys.cpuTempC || 0) > 0) ? `C ${sys.cpuTempC || "--"}° / G ${sys.gpuTempC || "--"}°` : `GPU ${sys.gpuTempC || "--"}°C`}</strong>
              </div>
              <div class="qam-kpi-card">
                <span class="pf-label">显存占用</span>
                <strong id="qamKpiVram">${vramUsedGb}/${vramTotalGb}G (+${sharedGb}G)</strong>
              </div>
              <div class="qam-kpi-card">
                <span class="pf-label">${canManageTdpAndFan() ? "内存 · 风扇" : "系统内存"}</span>
                <strong id="qamKpiMem">${canManageTdpAndFan() ? `${sys.usedRamGb || "--"}G · ${hw.fanRpm || 0}RPM` : `${sys.usedRamGb || "--"} / ${sys.totalRamGb || "--"}G`}</strong>
              </div>
            </div>
          </div>

          ${canManageTdpAndFan() ? `
            <div class="qam-section">
              <div class="qam-section-title"><span>CPU 睿频与定速风扇</span></div>
              <div style="display:flex;flex-direction:column;gap:7px;">
                ${renderSegmented("data-cpu-boost", [
                  { value: "off", label: "关闭睿频" },
                  { value: "efficient", label: "智能平衡" },
                  { value: "aggressive", label: "积极满血" }
                ], sys.cpuBoostMode || "off", "compact full")}
                ${fanMode === "manual" ? `
                  <div style="display:flex;align-items:center;gap:6px;">
                    <button id="btnFanPctDec" class="step-btn qam-step" data-focusable="true">−5%</button>
                    <input id="fanManualRange" class="hh-range" type="range" min="20" max="100" step="1" value="${manualFanPct}" style="flex:1;" />
                    <span id="fanManualVal" style="font-size:12px;font-weight:700;min-width:34px;text-align:right;">${manualFanPct}%</span>
                    <button id="btnFanPctInc" class="step-btn qam-step" data-focusable="true">+5%</button>
                  </div>
                ` : ""}
              </div>
            </div>
          ` : ""}

          <div class="qam-section">
            <div class="qam-section-title"><span>60s 功耗与负载曲线</span></div>
            <div id="qamOsdSparkline" style="margin-bottom:6px;">
              ${(() => {
                const manageHw = canManageTdpAndFan();
                const wattCap = manageHw ? 85 : resolvePowerCeiling(sys.apuWattsHistory);
                return buildSvgChart(sys.apuWattsHistory || [], sys.gpuUsageHistory || [], wattCap, 100, "#2dd4bf", "#38bdf8", manageHw ? "APU W" : "GPU W", "GPU %");
              })()}
            </div>
            <div id="qamOsdSparkline2">
              ${buildSvgChart(sys.cpuUsageHistory || [], sys.tempHistory || [], 100, 100, "#a78bfa", "#fbbf24", "CPU %", "Temp °C")}
            </div>
          </div>

          <div class="qam-section">
            <div class="qam-section-title">
              <span>悬浮窗显示与样式</span>
              <span style="font-size:10.5px;color:${rtssRunning ? "var(--accent-green,#4ade80)" : "var(--text-muted)"};">${rtssRunning ? "RTSS 已就绪" : (rtssInstalled ? "RTSS 未启动" : "未装 RTSS")}</span>
            </div>
            <div style="display:flex;flex-direction:column;gap:6px;">
              ${renderSegmented("data-osd-renderer", [
                { value: "native", label: "原生窗" },
                { value: "auto_rtss", label: "智能回退" },
                { value: "rtss", label: "RTSS穿透" }
              ], osdRenderer, "compact full")}
              ${!rtssRunning && osdRenderer !== "native" ? `
                <button id="btnEnsureRtss" class="btn btn-sm btn-primary" style="width:100%;" data-focusable="true">${rtssInstalled ? "立即启动本机 RTSS" : "一键安装并启动 RTSS"}</button>
              ` : ""}
              ${renderSegmented("data-osd-pos", [
                { value: "top-left", label: "左上" },
                { value: "top-center", label: "顶中" },
                { value: "top-right", label: "右上" }
              ], pos, "compact full")}
              ${renderSegmented("data-osd-opacity", [
                { value: "0.55", label: "55%" },
                { value: "0.75", label: "75%" },
                { value: "0.88", label: "88%" },
                { value: "1", label: "100%" }
              ], String(opacity >= 0.95 ? 1 : opacity >= 0.82 ? 0.88 : opacity >= 0.65 ? 0.75 : 0.55), "compact full")}
            </div>
          </div>
        </div>
      `;
    }

    if (state.qamTab === "plugins") {
      return renderQamPluginsView();
    }

    if (state.qamTab === "controls") {
      const qamIsDesktop = isDesktopCompanionMode();
      const qamManageHw = canManageTdpAndFan();
      const curTheme = normalizeUiTheme(settings.uiTheme);
      const curLayout = settings.uiLayout === "cockpit" ? "cockpit" : "bento";

      if (qamIsDesktop) {
        const qamHk = settings.qamHotkey?.displayText || "Ctrl+Alt+O";
        const fridgeHk = settings.gameFridgeHotkey?.displayText || "Ctrl+Alt+F";
        const osdHk = settings.osdHotkey?.displayText || "Ctrl+Alt+M";
        const hasExternalGp = (snap.connectedControllers || 0) > 0;

        return `
          <div class="qam-body">
            <div class="qam-compat-pill is-desktop">
              <span class="qam-compat-model">🖥️ 桌面模式 · ${esc(getRealGpuLabel())}</span>
              <button id="btnQamOpenModeSettings" class="bento-link-pill" data-focusable="true">切换模式</button>
            </div>

            <div class="qam-section">
              <div class="qam-section-title">
                <span>桌面全局快捷键</span>
                <button id="btnQamToDesktopHotkeys" class="bento-link-pill" data-focusable="true">自定义 ▸</button>
              </div>
              <div class="qam-desktop-hotkeys">
                <div class="qam-hk-chip"><span>快捷侧栏</span><strong>${esc(qamHk)}</strong></div>
                <div class="qam-hk-chip"><span>游戏冰箱</span><strong>${esc(fridgeHk)}</strong></div>
                <div class="qam-hk-chip"><span>性能悬浮</span><strong>${esc(osdHk)}</strong></div>
              </div>
              <div class="cw-row qam-compact-row" style="margin-top:6px;">
                <span class="cw-row-title">启用游戏冰箱热键 (${esc(fridgeHk)})</span>
                ${renderSwitch("swGameFridgeHotkey", settings.enableGameFridgeHotkey !== false)}
              </div>
              ${hasExternalGp ? `
                <div class="cw-row qam-compact-row">
                  <span class="cw-row-title">侧栏开启时屏蔽游戏手柄</span>
                  ${renderSwitch("swMuteGameGamepad", !!settings.muteGameGamepadInOverlay)}
                </div>
              ` : ""}
              ${!snap.isElevated ? `
                <div class="cw-row qam-compact-row">
                  <span class="cw-row-title">管理员权限运行</span>
                  <button id="btnRelaunchAdmin" class="btn btn-sm btn-primary" data-focusable="true">以管理员重启</button>
                </div>
              ` : ""}
            </div>

            <div class="qam-section">
              <div class="qam-section-title"><span>布局风格与深浅配色</span></div>
              <div style="display:grid;grid-template-columns:1fr 1fr;gap:6px;margin-bottom:6px;">
                ${UI_LAYOUTS.map((l) => `
                  <button class="pill-btn qam-pill ${curLayout === l.id ? "active" : ""}" data-ui-layout="${l.id}" data-focusable="true">${esc(l.label)}</button>
                `).join("")}
              </div>
              <div style="display:grid;grid-template-columns:1fr 1fr;gap:6px;margin-bottom:6px;">
                ${UI_THEMES.map((t) => `
                  <button class="skin-swatch-btn ${curTheme === t.id ? "active" : ""}" data-ui-theme="${t.id}" data-focusable="true">
                    <span class="skin-dot ${t.id}"></span>
                    <span>${esc(t.label)}</span>
                  </button>
                `).join("")}
              </div>
              <div class="qam-lang-row" style="display:grid;grid-template-columns:1fr 1fr;gap:6px;margin-bottom:8px;">
                <button class="pill-btn qam-pill ${(window.HD_I18N ? window.HD_I18N.getLang() : "zh-CN") === "zh-CN" ? "active" : ""}" data-ui-lang="zh-CN" data-no-i18n="true" data-focusable="true">简体中文</button>
                <button class="pill-btn qam-pill ${(window.HD_I18N ? window.HD_I18N.getLang() : "zh-CN") === "en-US" ? "active" : ""}" data-ui-lang="en-US" data-no-i18n="true" data-focusable="true">English</button>
              </div>
              <button id="btnQamToConsoleControls" class="btn btn-sm" style="width:100%;" data-focusable="true">打开主控台完整设置 ▸</button>
            </div>
          </div>
        `;
      }

      ensureGpdControllerLoaded();
      const gpd = snap.gpdController || {};
      const draft = state.gpdDraft;
      const interceptOsk = settings.interceptPhysicalOskButton !== false;
      const physicalMenuQam = settings.interceptPhysicalMenuButton !== false;
      const dirtyGpd = hasPendingGpdChanges(gpd, draft);
      const origL4State = gpd?.connected ? resolveGpdSlotState(gpd.l4Mode, gpd.l4Slots, gpd.l4KeyCode, gpd.l4ComboCodes) : null;
      const origR4State = gpd?.connected ? resolveGpdSlotState(gpd.r4Mode, gpd.r4Slots, gpd.r4KeyCode, gpd.r4ComboCodes) : null;
      const l4Dirty = !!origL4State && (origL4State.legacyMode0 || draft.l4Key !== origL4State.key || JSON.stringify(normalizeComboCodesList(draft.l4Combo || [])) !== JSON.stringify(origL4State.combo || []));
      const r4Dirty = !!origR4State && (origR4State.legacyMode0 || draft.r4Key !== origR4State.key || JSON.stringify(normalizeComboCodesList(draft.r4Combo || [])) !== JSON.stringify(origR4State.combo || []));
      const displayModel = getDisplayModel();
      const hasGpdBackKeys = supportsGpdBackKeysUi(gpd);

      return `
        <div class="qam-body">
          ${hasGpdBackKeys ? `
          <div class="qam-section">
            <div class="qam-section-title">
              <span>手柄背键 (L4 / R4)</span>
              <span class="hh-card-badge ${gpd.connected ? "live" : ""}">${gpd.connected ? `FW X${gpd.firmwareX || "?"}${gpd.firmwareK ? ` / K${gpd.firmwareK}` : ""}` : "未检测手柄"}</span>
            </div>
            <div class="backkey-slot-list compact" style="margin-bottom:8px;">
              <button id="btnPickL4" class="backkey-slot-row btn-like" data-focusable="true">
                <strong>L4 左背键</strong>
                <span id="l4SlotBadge" class="pill-badge">${esc(resolveBackSlotLabel(draft.l4Key, draft.l4Combo))}${l4Dirty ? " · 未写入" : ""} ▸</span>
              </button>
              <button id="btnPickR4" class="backkey-slot-row btn-like" data-focusable="true">
                <strong>R4 右背键</strong>
                <span id="r4SlotBadge" class="pill-badge">${esc(resolveBackSlotLabel(draft.r4Key, draft.r4Combo))}${r4Dirty ? " · 未写入" : ""} ▸</span>
              </button>
            </div>
            <div style="display:flex;gap:6px;">
              <button id="btnSaveGpd" class="btn btn-sm btn-primary" style="flex:1;" data-focusable="true" ${!gpd.connected || state.gpdSaving ? "disabled" : ""}>${state.gpdSaving ? "写入中..." : (dirtyGpd ? "应用修改到手柄" : "应用到手柄")}</button>
              <button id="btnResetGpdFactory" class="btn btn-sm" data-focusable="true" ${!gpd.connected || state.gpdSaving ? "disabled" : ""} title="清空 L4/R4 恢复原厂">恢复原厂</button>
            </div>
          </div>
          ` : `
          <div class="qam-compat-pill ${!qamManageHw ? "is-coexist" : ""}">
            <span class="qam-compat-model">${esc(displayModel)}</span>
            <span class="hh-card-badge ${!qamManageHw ? "live" : ""}">${!qamManageHw ? "🎮 通用掌机" : "通用兼容模式"}</span>
          </div>
          `}

          <div class="qam-section">
            <div class="qam-section-title">
              <span>常用快捷开关</span>
            </div>
            ${(() => {
              const gyro = getGyroSettings();
              const gStatus = snap.gyroStatus || {};
              const gLive = state.gyroLive || {};
              const mouseOn = gyro.mouseEnabled;
              const stickOn = gyro.stickEnabled;
              const dsuOn = gyro.dsuEnabled;
              const sensorBadge = formatGyroSensorBadge(gStatus);
              const qamDsuPort = gLive.dsuPort || gStatus.dsuPort || gyro.dsuPort || 26760;
              const qamDsuListen = !!(gLive.dsuListening ?? gStatus.dsuListening);
              const qamDsuClients = gLive.dsuClientCount ?? gStatus.dsuClientCount ?? 0;
              const qamVigemOk = !!(gLive.viGEmInstalled ?? gStatus.viGEmInstalled);
              const qamSensVal = Math.max(0.2, Math.min(10.0, gyro.sensitivityX));
              const qamAntiDzPct = Math.round(gyro.stickAntiDeadzone * 100);
              const f17Slot = detectBackButtonF17Slot(gpd, draft);
              const qamTriggerLabel = formatGyroTriggerLabel(gyro.activation);
              const qamBehaviorLabel = formatGyroBehaviorLabel(gyro.triggerBehavior, true);
              const qamPresets = [
                { value: "lt", label: "LT" },
                { value: "rt", label: "RT" },
                { value: "lb", label: "LB" },
                { value: "rb", label: "RB" },
                f17Slot ? { value: "vk:0x80", label: "F17" } : { value: "always", label: "常开" }
              ];
              return `
                <div class="qam-gyro-block">
                  <div class="cw-row qam-compact-row">
                    <span class="cw-row-title">体感模拟 (鼠标/摇杆)</span>
                    ${renderSwitch("swQamGyroMouse", mouseOn)}
                  </div>
                  ${mouseOn ? `
                    <div class="qam-gyro-expand">
                      ${renderSegmented("data-gyro-target", [
                        { value: "mouse", label: "鼠标" },
                        { value: "right_stick", label: "右摇杆" },
                        { value: "left_stick", label: "左摇杆" }
                      ], gyro.aimOutputTarget, "compact full")}
                      ${stickOn && !qamVigemOk ? `
                        <div class="qam-gyro-foot" style="margin-top:2px;">
                          <span class="hh-card-badge warn">需 ViGEmBus 驱动</span>
                          <div style="display:flex;gap:4px;">
                            <button id="btnInstallViGEmBus" class="btn btn-sm btn-primary" data-focusable="true" ${state.vigemInstalling ? "disabled" : ""}>${state.vigemInstalling ? "安装中..." : "一键安装"}</button>
                            <button id="btnRefreshViGEm" class="btn btn-sm" data-focusable="true">刷新</button>
                          </div>
                        </div>
                      ` : ""}
                      <div class="qam-gyro-slider-row">
                        <span class="qam-gyro-label">灵敏度</span>
                        <input id="gyroSensRange" class="hh-range gyro-range" type="range" min="0.2" max="10.0" step="0.1" value="${qamSensVal.toFixed(2)}" style="--pct:${(((qamSensVal - 0.2) / 9.8) * 100).toFixed(1)}%;flex:1;" aria-label="陀螺仪灵敏度" />
                        <strong id="gyroSensVal" class="qam-gyro-val">${gyro.sensitivityX.toFixed(2)}×</strong>
                      </div>
                      ${stickOn ? `
                        <div class="qam-gyro-slider-row">
                          <span class="qam-gyro-label">抗死区</span>
                          <input id="gyroAntiDzRange" class="hh-range gyro-range" type="range" min="0" max="0.45" step="0.01" value="${gyro.stickAntiDeadzone.toFixed(2)}" style="--pct:${((gyro.stickAntiDeadzone / 0.45) * 100).toFixed(1)}%;flex:1;" aria-label="摇杆抗死区" />
                          <strong id="gyroAntiDzVal" class="qam-gyro-val">${qamAntiDzPct}%</strong>
                        </div>
                      ` : ""}
                      <div class="qam-gyro-trigger-meta">
                        <span class="qam-gyro-label">触发：<strong style="color:var(--text-primary);">${esc(qamTriggerLabel)}</strong></span>
                        <div style="display:flex;align-items:center;gap:4px;">
                          <button id="btnQamCycleGyroBehavior" class="pill-btn small" data-focusable="true" title="点击切换按住/暂停/单按">${esc(qamBehaviorLabel)}</button>
                          <button id="btnRecordGyroTrigger" class="pill-btn small ${state.gyroRecordingTrigger ? "active" : ""}" data-focusable="true">${state.gyroRecordingTrigger ? "请按键..." : "录制"}</button>
                        </div>
                      </div>
                      ${renderSegmented("data-gyro-act", qamPresets, gyro.activation, "compact full")}
                      <div class="qam-gyro-foot">
                        <span class="hh-card-badge ${sensorBadge.live ? "live" : ""}">${esc(sensorBadge.text)}</span>
                        <button id="btnGyroCalibrate" class="btn btn-sm" data-focusable="true" ${!gStatus.sensorAvailable || state.gyroCalibrating ? "disabled" : ""}>${state.gyroCalibrating ? "校准中..." : "平放校准"}</button>
                      </div>
                    </div>
                  ` : ""}

                  <div class="cw-row qam-compact-row">
                    <span class="cw-row-title">模拟器 DSU 服务</span>
                    ${renderSwitch("swQamGyroDsu", dsuOn)}
                  </div>
                  ${dsuOn ? `
                    <div class="qam-gyro-dsu-box">
                      <div class="qam-gyro-dsu-line">
                        <span class="gyro-dsu-dot ${qamDsuListen ? "live" : ""}"></span>
                        <span id="gyroDsuLineText">UDP 127.0.0.1:${qamDsuPort} · ${qamDsuListen ? "已监听" : "待命"} · ${qamDsuClients} 客户端</span>
                      </div>
                      ${!mouseOn ? `
                        <button id="btnGyroCalibrate" class="btn btn-sm" data-focusable="true" ${!gStatus.sensorAvailable || state.gyroCalibrating ? "disabled" : ""}>${state.gyroCalibrating ? "校准中..." : "校准"}</button>
                      ` : ""}
                    </div>
                  ` : ""}
                </div>
              `;
            })()}
            <div class="cw-row qam-compact-row">
              <span class="cw-row-title">切换鼠标键呼出侧栏</span>
              ${renderSwitch("swInterceptMenuBtn", physicalMenuQam)}
            </div>
            <div class="cw-row qam-compact-row">
              <span class="cw-row-title">机身键盘键呼出屏幕键盘</span>
              ${renderSwitch("swInterceptOsk", interceptOsk)}
            </div>
            ${canManageTdpAndFan() ? `
              <div class="cw-row qam-compact-row">
                <span class="cw-row-title">插拔电自动切功耗 (${settings.batteryTdpWatts || 25}W / ${settings.acTdpWatts || 55}W)</span>
                ${renderSwitch("swPowerLinkage", !!settings.powerLinkageEnabled)}
              </div>
            ` : ""}
            ${!snap.isElevated ? `
            <div class="cw-row qam-compact-row">
              <span class="cw-row-title">管理员权限运行</span>
              <button id="btnRelaunchAdmin" class="btn btn-sm btn-primary" data-focusable="true">以管理员重启</button>
            </div>` : ""}
          </div>

          <div class="qam-section">
            <div class="qam-section-title"><span>布局风格与深浅配色</span></div>
            <div style="display:grid;grid-template-columns:1fr 1fr;gap:6px;margin-bottom:6px;">
              ${UI_LAYOUTS.map((l) => `
                <button class="pill-btn qam-pill ${curLayout === l.id ? "active" : ""}" data-ui-layout="${l.id}" data-focusable="true">${esc(l.label)}</button>
              `).join("")}
            </div>
            <div style="display:grid;grid-template-columns:1fr 1fr;gap:6px;margin-bottom:6px;">
              ${UI_THEMES.map((t) => `
                <button class="skin-swatch-btn ${curTheme === t.id ? "active" : ""}" data-ui-theme="${t.id}" data-focusable="true">
                  <span class="skin-dot ${t.id}"></span>
                  <span>${esc(t.label)}</span>
                </button>
              `).join("")}
            </div>
            <div class="qam-lang-row" style="display:grid;grid-template-columns:1fr 1fr;gap:6px;margin-bottom:8px;">
              <button class="pill-btn qam-pill ${(window.HD_I18N ? window.HD_I18N.getLang() : "zh-CN") === "zh-CN" ? "active" : ""}" data-ui-lang="zh-CN" data-no-i18n="true" data-focusable="true">简体中文</button>
              <button class="pill-btn qam-pill ${(window.HD_I18N ? window.HD_I18N.getLang() : "zh-CN") === "en-US" ? "active" : ""}" data-ui-lang="en-US" data-no-i18n="true" data-focusable="true">English</button>
            </div>
            <button id="btnQamToConsoleControls" class="btn btn-sm" style="width:100%;" data-focusable="true">打开主控台完整设置 ▸</button>
          </div>
        </div>
      `;
    }

    // QAM Tab 2: Unified Game Profile + OptiScaler Tuning <-> Game Picker Drill-Down
    if (state.qamOptiSubView === "games") {
      return `
        <div class="qam-body">
          <div class="qam-game-picker-view">
            <div class="qam-picker-head">
              <button id="btnQamBackToTune" class="btn btn-sm" data-focusable="true">‹ 返回调优</button>
              <strong style="font-size:12.5px;">选择目标 (${games.length})</strong>
              <button id="btnQamRescan" class="btn btn-sm" data-focusable="true">扫描</button>
            </div>
            <div class="qam-game-list">
              ${games.length === 0 ? `
                <div style="padding:18px;text-align:center;color:var(--text-secondary);font-size:12px;">
                  暂无游戏，请点击右上角「扫描」或在主控台添加本地 EXE。
                </div>
              ` : games.map((g) => {
                const isSel = active && active.id === g.id;
                const gInj = g.injection;
                const custom = isCustomGame(g);
                const gSub = gInj?.isInjected
                  ? `已注入 · ${formatConfigSummary(gInj.appliedConfig || DEFAULT_CONFIG, true)}`
                  : `${custom ? "自定义" : g.platform} · ${g.engine} · 原生未注入`;
                return `
                  <div role="button" tabindex="0" class="qam-game-row ${isSel ? "active" : ""}" data-select-game="${esc(g.id)}" data-focusable="true">
                    <div class="qam-game-row-top">
                      <span class="qam-game-row-title">${esc(g.title)}</span>
                      <div style="display:flex;gap:4px;flex-shrink:0;align-items:center;">
                        ${g.isCurrentlyRunning ? `<span class="hh-card-badge live">运行中</span>` : ""}
                        <span class="hh-card-badge ${gInj?.isInjected ? "live" : "warn"}">${gInj?.isInjected ? "已注入" : "未注入"}</span>
                        ${custom ? `<button type="button" class="qam-del-custom-btn" data-remove-custom-game="${esc(g.id)}" title="移除自定义游戏">✕</button>` : ""}
                      </div>
                    </div>
                    <span class="qam-game-row-sub">${esc(gSub)}</span>
                  </div>
                `;
              }).join("")}
            </div>
          </div>
        </div>
      `;
    }

    const inj = active?.injection;
    const cfg = state.config;
    const xeFgMult = Math.min(4, Math.max(2, Number(cfg.xeFgMultiplier) || 2));
    const xeFgDmfg = !!cfg.xeFgDynamicMfg;
    const xeFgDmfgTarget = (Number(cfg.xeFgDynamicTargetFps) || 0) >= 10 ? Number(cfg.xeFgDynamicTargetFps) : 0;
    const canLiveToggleFg = !!inj?.isInjected && ((inj.appliedConfig?.fgType || cfg.fgType) !== "nofg");
    const statusText = inj?.isInjected
      ? `已注入 · ${formatConfigSummary(inj.appliedConfig || cfg, true)}`
      : "当前目标原生未注入";

    return `
      <div class="qam-body">
        <div id="qamStatusBanner" class="qam-target-card ${inj?.isInjected ? "injected" : "uninjected"}">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;">
            <strong class="strong-title" style="font-size:13.5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(active?.title || "未选择游戏")}</strong>
            <span class="hh-card-badge ${inj?.isInjected ? "live" : "warn"}">${inj?.isInjected ? "已注入" : "原生未注入"}</span>
          </div>
          <span style="font-size:11px;color:var(--text-secondary);">${esc(statusText)}</span>
          <div style="display:flex;gap:6px;margin-top:4px;">
            ${canManageTdpAndFan() ? `
              <button class="pill-btn small" data-quick-game-scene="vn" data-focusable="true">10W 省电</button>
              <button class="pill-btn small" data-quick-game-scene="act" data-focusable="true">25W 动作</button>
            ` : ""}
            <button id="btnQamOpenGamePicker" class="btn btn-sm" style="flex:1;justify-content:space-between;" data-focusable="true">
              <span>切换 (${games.length})</span>
              <span>▸</span>
            </button>
          </div>
        </div>

        ${renderMissingComponentsCard(cfg, true)}

        ${(() => {
          const qamCompat = active ? snap?.gameCompatMap?.[active.id] : null;
          return qamCompat ? `
            <div class="compat-verified-card is-compact">
              <div class="compat-verified-copy">
                <span class="compat-verified-title">✅ 社区实测 · 代理 ${esc(qamCompat.recommendedProxyDll || "dxgi.dll")}</span>
                <span class="compat-verified-note">${esc(qamCompat.note || "")}</span>
              </div>
              <button id="btnApplyGameCompat" class="btn btn-sm btn-primary" data-focusable="true">套用</button>
            </div>
          ` : "";
        })()}

        <div class="qam-section">
          <div class="qam-section-title">
            <span>超分与插帧参数</span>
            <span class="hh-card-badge live">${esc(isDesktopCompanionMode() ? getRealGpuLabel() : (getHwProfile().gpuTierLabel || getShortGpuName()))}</span>
          </div>
          <div style="display:flex;flex-direction:column;gap:7px;">
            ${(() => {
              const qamPresets = (snap?.presets || []).slice(0, 3);
              return qamPresets.length > 0 ? `
                <div class="qam-preset-row">
                  ${qamPresets.map((p) => `
                    <button class="pill-btn qam-pill ${state.selectedPresetId === p.id ? "active" : ""}" data-preset="${esc(p.id)}" data-focusable="true" title="${esc(p.name)}">${esc(p.badge || p.name)}</button>
                  `).join("")}
                </div>
              ` : "";
            })()}
            ${renderSegmented("data-sr-mode", getSrOptionsForGpu(true), cfg.srMode, "compact")}
            ${renderSegmented("data-fg-type", getFgOptionsForGpu(true), cfg.fgType, "compact")}
            ${cfg.fgType === "xefg" ? `
              <div class="qam-xefg-mfg-row">
                ${renderSegmented("data-xefg-mult", [
                  { value: "2", label: "2X" },
                  { value: "3", label: "3X" },
                  { value: "4", label: "4X" }
                ], String(xeFgMult), "compact")}
                <button id="swXeFgDmfg" class="pill-btn small qam-dmfg-btn ${xeFgDmfg ? "active" : ""}" role="switch" aria-checked="${xeFgDmfg}" data-focusable="true">DMFG ${xeFgDmfg ? "开" : "关"}</button>
              </div>
              ${xeFgDmfg ? (() => {
                const dmfgOpts = buildDmfgTargetOptions(sys, true);
                const isCustomDmfg = xeFgDmfgTarget > 0 && !dmfgOpts.some((o) => Number(o.value) === xeFgDmfgTarget);
                return `<div class="seg-group compact">${dmfgOpts.map((o) => `<button class="seg-btn ${String(xeFgDmfgTarget) === o.value ? "active" : ""}" data-xefg-dmfg-fps="${o.value}" data-focusable="true">${esc(o.label)}</button>`).join("")}<button class="seg-btn ${isCustomDmfg ? "active" : ""}" data-opti-fps-custom="dmfg" data-focusable="true">${isCustomDmfg ? `${xeFgDmfgTarget}✎` : "自定义"}</button></div>`;
              })() : ""}
            ` : ""}
            ${(() => {
              const curCap = Number(cfg.framerateLimit) || 0;
              const fpsOpts = buildOptiFpsLimitOptions(sys, true);
              const isCustomCap = curCap > 0 && !fpsOpts.some((o) => Number(o.value) === curCap);
              return `<div class="seg-group compact">${fpsOpts.map((o) => `<button class="seg-btn ${String(curCap) === o.value ? "active" : ""}" data-fps-limit="${o.value}" data-focusable="true">${esc(o.label)}</button>`).join("")}<button class="seg-btn ${isCustomCap ? "active" : ""}" data-opti-fps-custom="framerateLimit" data-focusable="true">${isCustomCap ? `${curCap}✎` : "自定义"}</button></div>`;
            })()}
            ${renderSegmented("data-vsync-mode", [
              { value: "on", label: "防撕裂" },
              { value: "auto", label: "跟随" },
              { value: "off", label: "关VSync" }
            ], cfg.vsyncMode || "on", "compact")}
          </div>
        </div>

        <div style="display:flex;flex-direction:column;gap:7px;">
          <button id="btnInject" class="btn btn-primary" data-focusable="true" ${!active || state.busy ? "disabled" : ""}>
            ${svgIcon("bolt")}
            <span>${inj?.isInjected ? "应用参数并重新注入" : "一键注入推荐配置"}</span>
          </button>
          ${canLiveToggleFg ? `
            <div class="qam-live-fg-row ${active?.isCurrentlyRunning ? "has-restart" : ""}">
              <button id="btnToggleLiveFg" class="btn btn-sm xefg-live-fg-btn" data-focusable="true">${svgIcon("bolt")}<span>实时开关 FG (免菜单)</span></button>
              ${active?.isCurrentlyRunning ? `<button id="btnInjectRestart" class="btn btn-sm" data-focusable="true" ${state.busy ? "disabled" : ""}>应用并重开</button>` : ""}
            </div>
            <div class="xefg-mfg-note">开关 FG 游戏内即时生效；改固定倍率需重开，开 DMFG 自动实时变倍</div>
          ` : ""}
          <div style="display:grid;grid-template-columns:1fr 1fr 1fr;gap:6px;">
            <button id="btnLaunchGame" class="btn btn-sm" data-focusable="true" ${!active ? "disabled" : ""}>启动</button>
            <button id="btnSendInsert" class="btn btn-sm" data-focusable="true">游戏内菜单</button>
            <button id="btnRestore" class="btn btn-sm btn-danger-soft" data-focusable="true" ${!inj?.isInjected || state.busy ? "disabled" : ""}>还原原版</button>
          </div>
        </div>
      </div>
    `;
  }

  function renderFooterLegend() {
    const legend = document.getElementById("gamepadLegend");
    if (!legend) return;

    if (IS_QAM) {
      const inGamePicker = state.qamTab === "opti" && state.qamOptiSubView === "games";
      const showXInject = state.qamTab === "opti" && !inGamePicker;
      const expKey = getHwProfile().experienceModeKey || "full";
      const hasGamepad = (state.snapshot?.connectedControllers || 0) > 0;
      const desktopKbdOnly = expKey === "desktop" && !hasGamepad;
      const qamModeTag = expKey === "desktop" ? "🖥️ 桌面模式" : (expKey === "coexist" ? "🎮 通用掌机" : "⚡ GPD 专享");
      legend.innerHTML = `
        <div class="legend-group" style="gap:8px;">
          ${desktopKbdOnly ? `
            <span class="footer-mode-tag is-desktop">${qamModeTag}</span>
            <span class="legend-item"><span class="keycap-pill" style="height:18px;font-size:10px;">Esc</span><span data-i18n-en="Close">关闭</span></span>
          ` : `
            <span class="legend-item"><span class="gp-btn-glyph a">A</span>${inGamePicker ? "选定" : "确认"}</span>
            <span class="legend-item"><span class="gp-btn-glyph b">B</span><span ${inGamePicker ? "" : `data-i18n-en="Close"`}>${inGamePicker ? "返回" : "关闭"}</span></span>
            ${showXInject ? `<span class="legend-item"><span class="gp-btn-glyph x">X</span>注入</span>` : ""}
          `}
        </div>
        <div class="legend-group" style="gap:8px;">
          <button id="btnQamShowConsole" class="btn btn-sm" style="padding:3px 8px;font-size:10.5px;">${desktopKbdOnly ? "打开主控台" : "[START] 控制台"}</button>
          <button id="btnQamClose" class="win-btn" style="width:24px;height:24px;" aria-label="关闭侧栏">
            <svg viewBox="0 0 16 16" width="12" height="12" fill="none" stroke="currentColor" stroke-width="1.8"><line x1="4" y1="4" x2="12" y2="12"></line><line x1="12" y1="4" x2="4" y2="12"></line></svg>
          </button>
        </div>
      `;
      return;
    }

    const runningNow = getRunningGame();
    const inspectTarget = state.tab === "opti" ? getActiveGame() : runningNow;
    const settings = state.snapshot?.settings || {};
    const inOptiTune = state.tab === "opti" && state.optiSubTab === "tune";
    const expKey = getHwProfile().experienceModeKey || "full";
    const hasGamepad = (state.snapshot?.connectedControllers || 0) > 0;
    const desktopKbdOnly = expKey === "desktop" && !hasGamepad;
    const qamHk = settings.qamHotkey?.displayText || "Ctrl+Alt+O";
    const fridgeHk = settings.gameFridgeHotkey?.displayText || "Ctrl+Alt+F";
    const osdHk = settings.osdHotkey?.displayText || "Ctrl+Alt+M";
    const modeTagLabel = expKey === "desktop" ? "🖥️ 桌面模式" : (expKey === "coexist" ? "🎮 通用掌机" : "⚡ GPD 专享");
    const footerHwSummary = canManageTdpAndFan()
      ? `TDP: ${settings.currentTdpWatts || 45}W · 风扇: ${esc(formatFanModeLabel(settings.fanMode))}`
      : (expKey === "desktop"
        ? esc(getRealCpuLabel() ? `${getRealGpuLabel()} · ${getRealCpuLabel()}` : getRealGpuLabel())
        : esc(getDisplayModel()));
    legend.innerHTML = `
      <div class="legend-group ${desktopKbdOnly ? "desktop-kbd-legend" : ""}">
        ${desktopKbdOnly ? `
          <span class="legend-item"><span class="keycap-pill" style="height:18px;font-size:10px;">${esc(qamHk)}</span>快捷侧栏</span>
          <span class="legend-item"><span class="keycap-pill" style="height:18px;font-size:10px;">${esc(fridgeHk)}</span>游戏冰箱</span>
          <span class="legend-item"><span class="keycap-pill" style="height:18px;font-size:10px;">${esc(osdHk)}</span>性能悬浮窗</span>
          <span class="legend-item"><span class="keycap-pill" style="height:18px;font-size:10px;">Insert</span>游戏内菜单</span>
        ` : `
          <span class="legend-item"><span class="gp-btn-glyph a">A</span>确认 / 选择</span>
          <span class="legend-item"><span class="gp-btn-glyph b">B</span>返回 / 折叠</span>
          ${inOptiTune ? `<span class="legend-item"><span class="gp-btn-glyph x">X</span>一键注入</span>` : ""}
          <span class="legend-item"><span class="gp-btn-glyph y">Y</span>游戏内菜单</span>
          <span class="legend-item"><span class="keycap-pill" style="height:18px;font-size:10px;">LB/RB</span>切换分页</span>
        `}
      </div>
      <div class="legend-group" style="color:var(--text-muted);font-size:11px;">
        <span class="footer-mode-tag is-${expKey}">${modeTagLabel}</span>
        <span>${footerHwSummary}</span>
        <span>${inspectTarget ? (runningNow ? `正在运行: ${esc(runningNow.title)}` : `超分目标: ${esc(inspectTarget.title)}`) : "状态: 桌面待命"}</span>
      </div>
    `;
  }

  function getScrollRouteKey() {
    return IS_QAM
      ? `qam:${state.qamTab}:${state.qamOptiSubView}`
      : `con:${state.tab}:${state.tab === "controls" ? state.settingsSubTab : state.optiSubTab}`;
  }

  // ---------------- Main Render & Event Wiring ----------------
  function render() {
    const active = getActiveGame();
    syncAmbientBackdrop(active);

    const rail = document.getElementById("qamRail");
    if (rail) {
      rail.classList.toggle("hidden", !IS_QAM);
      rail.querySelectorAll(".qam-rail-btn").forEach((btn) => {
        btn.classList.toggle("active", btn.dataset.qamTab === state.qamTab);
      });
    }

    if (!IS_QAM) {
      document.querySelectorAll(".tab-btn").forEach((btn) => {
        btn.classList.toggle("active", btn.dataset.nav === state.tab);
      });
      const pluginCountEl = document.getElementById("topPluginCount");
      if (pluginCountEl) {
        const enabledCount = (state.snapshot?.plugins || []).filter((p) => p.enabled && p.isValid).length;
        pluginCountEl.textContent = String(enabledCount);
        pluginCountEl.classList.toggle("hidden", enabledCount === 0);
      }
      syncTopAppVersionChip();
    }

    const mainView = document.getElementById("mainView");
    const routeKey = getScrollRouteKey();
    const sameRoute = state.lastScrollRouteKey === routeKey;

    if (mainView && sameRoute && mainView.children.length > 0) {
      state.scrollPositions[routeKey] = {
        mainView: mainView.scrollTop,
        pageScroll: mainView.querySelector(".page-scroll")?.scrollTop || 0,
        settingsPane: mainView.querySelector(".settings-pane-scroll")?.scrollTop || 0,
        settingsNav: mainView.querySelector(".settings-nav")?.scrollTop || 0,
        tuneLeft: mainView.querySelector(".tune-left")?.scrollTop || 0,
        tuneRight: mainView.querySelector(".tune-right")?.scrollTop || 0,
        posterGrid: mainView.querySelector(".poster-grid")?.scrollTop || 0,
        qamBody: mainView.querySelector(".qam-body")?.scrollTop || 0,
        qamList: mainView.querySelector(".qam-game-list")?.scrollTop || 0
      };
    }

    if (mainView) {
      // Preserve live mounted plugin <iframe> across background stateChanged telemetry ticks!
      // Otherwise rebuilding innerHTML every 1-2s destroys <input type="color">, <select> popups, and form focus.
      const isViewingPlugin =
        !!state.activePluginId &&
        ((IS_QAM && state.qamTab === "plugins") || (!IS_QAM && state.tab === "plugins"));
      const existingFrame = isViewingPlugin ? document.getElementById("activePluginFrame") : null;
      const activePluginStillValid = isViewingPlugin
        ? (state.snapshot?.plugins || []).some((p) =>
            p.id === state.activePluginId && p.enabled && p.isValid && !p.revokedByStore &&
            (!IS_QAM || (p.mount || []).includes("qam")))
        : false;
      const keepMountedPluginFrame =
        !!existingFrame &&
        activePluginStillValid &&
        existingFrame.dataset.pluginId === state.activePluginId &&
        existingFrame.dataset.reloadNonce === String(state.pluginReloadNonce);

      if (keepMountedPluginFrame) {
        pushThemeToActivePluginFrame();
        renderFooterLegend();
        return;
      }

      if (IS_QAM) {
        mainView.innerHTML = renderQamView();
      } else if (state.tab === "handheld") {
        mainView.innerHTML = renderHandheldView();
      } else if (state.tab === "monitor") {
        mainView.innerHTML = renderMonitorView();
      } else if (state.tab === "controls") {
        mainView.innerHTML = renderControlsView();
      } else if (state.tab === "plugins") {
        mainView.innerHTML = renderPluginsConsoleView();
      } else {
        mainView.innerHTML = renderOptiContainerView();
      }

      const saved = sameRoute ? state.scrollPositions[routeKey] : null;
      if (saved) {
        mainView.scrollTop = saved.mainView;
        const ps = mainView.querySelector(".page-scroll");
        if (ps) ps.scrollTop = saved.pageScroll;
        const sp = mainView.querySelector(".settings-pane-scroll");
        if (sp) sp.scrollTop = saved.settingsPane || 0;
        const sn = mainView.querySelector(".settings-nav");
        if (sn) sn.scrollTop = saved.settingsNav || 0;
        const tl = mainView.querySelector(".tune-left");
        if (tl) tl.scrollTop = saved.tuneLeft || 0;
        const tr = mainView.querySelector(".tune-right");
        if (tr) tr.scrollTop = saved.tuneRight || 0;
        const pg = mainView.querySelector(".poster-grid");
        if (pg) pg.scrollTop = saved.posterGrid || 0;
        const qb = mainView.querySelector(".qam-body");
        if (qb) qb.scrollTop = saved.qamBody;
        const ql = mainView.querySelector(".qam-game-list");
        if (ql) ql.scrollTop = saved.qamList;
      } else {
        mainView.scrollTop = 0;
      }
      state.lastScrollRouteKey = routeKey;
    }

    renderFooterLegend();
    if (mainView) localizeSubtree(mainView);
    localizeSubtree(document.getElementById("gamepadLegend"));
    window.HD_I18N?.localizeChrome();
    bindViewEvents();
    bindPluginViewEvents();
    syncGyroLivePolling();
    applySpatialFocus(false);
  }

  // ---------------- Decky-Style Community Plugin Center & Sandbox Host ----------------

  const PLUGIN_PERM_META = {
    "games:read": { label: "读取游戏库", tier: "t1", desc: "读取已扫描游戏列表、安装路径、运行状态及反作弊标识（只读）。" },
    "telemetry:read": { label: "读取硬件遥测", tier: "t1", desc: "读取实时 FPS、功耗、温度、显存、风扇转速与电量（只读）。" },
    "events:game": { label: "订阅游戏启停事件", tier: "t1", desc: "接收游戏启动与退出通知，用于计时、备忘联动等。" },
    "storage": { label: "插件私有存储", tier: "t1", desc: "读写本插件隔离的数据文件，无法访问其他插件或系统设置。" },
    "shell:openFolder": { label: "打开插件数据目录", tier: "t1", desc: "在系统资源管理器中打开本插件专属数据文件夹。" },
    "shell:openUrl": { label: "打开安全外部链接", tier: "t1", desc: "在系统默认浏览器中打开安全的 https:// 网页（如攻略或项目主页）。" },
    "ui:theme": { label: "自定义界面皮肤", tier: "t1", desc: "安全覆写白名单 CSS 主题变量，停用或卸载自动恢复原样。" },
    "backend": { label: "独立后端进程", tier: "t2", desc: "运行隔离的本地子进程（随主程序退出销毁），具备本地脚本/程序执行能力。" },
    "input:sendKey": { label: "向游戏发送功能键", tier: "t3", desc: "向前台游戏发送白名单功能键（Insert / Home / End / F1–F12）。" }
  };

  const PLUGIN_CATEGORY_TABS = [
    { id: "all", label: "全部" },
    { id: "theme", label: "🎨 主题皮肤" },
    { id: "utility", label: "🧰 实用工具" },
    { id: "monitor", label: "📊 监控诊断" },
    { id: "developer", label: "🛠 开发模板" }
  ];

  function renderPluginTrustBadge(obj) {
    const perms = Array.isArray(obj?.permissions) ? obj.permissions : [];
    const hasBackend = !!obj?.hasBackend || perms.includes("backend");
    const hasInput = perms.includes("input:sendKey");
    const badges = [];
    if (obj?.revokedByStore || obj?.isRevoked) {
      badges.push(`<span class="plugin-trust-pill is-revoked">⚠ 已安全熔断下架</span>`);
    } else if (hasBackend) {
      badges.push(`<span class="plugin-trust-pill is-backend" title="包含独立本地子进程，请确认来源开源可信">含本地后端</span>`);
    } else if (hasInput) {
      badges.push(`<span class="plugin-trust-pill is-backend" title="申请了向游戏发送功能键权限">含输入控制</span>`);
    } else {
      badges.push(`<span class="plugin-trust-pill is-sandbox" title="纯前端运行在受限 iframe 沙箱，无法读写硬盘或执行系统命令">纯前端沙箱</span>`);
    }
    if (obj?.sourceCommit && obj?.isOfficialSource) {
      badges.push(`<span class="plugin-trust-pill is-verified" title="开源 Commit: ${esc(obj.sourceCommit)}">✓ 源码编译</span>`);
    }
    return badges.join("");
  }

  function collectPluginThemePayload() {
    const cs = getComputedStyle(document.body);
    const pick = (name, fallback) => (cs.getPropertyValue(name) || "").trim() || fallback;
    const theme = normalizeUiTheme(document.body.dataset.theme || "aurora");
    const isLight = isLightTheme(theme);
    const isGlass = isGlassTheme(theme);
    return {
      __halodeckPluginTheme: true,
      theme,
      tone: isLight ? "light" : "dark",
      glass: isGlass,
      surface: IS_QAM ? "qam" : "console",
      language: window.HD_I18N ? window.HD_I18N.getLang() : "zh-CN",
      cssVars: {
        "--bg-base": isGlass ? "transparent" : pick("--bg-base", isLight ? "#ebf1f9" : "#0e1014"),
        "--bg-app": isGlass ? "transparent" : pick("--bg-base", isLight ? "#ebf1f9" : "#0e1014"),
        "--bg-elevated": pick("--bg-elevated", isLight ? "rgba(255,255,255,0.92)" : "rgba(20,23,29,0.88)"),
        "--bg-card": isGlass
          ? (isLight ? "rgba(255,255,255,0.56)" : "rgba(18,26,42,0.48)")
          : pick("--bg-card-solid", isLight ? "#ffffff" : "rgba(24,28,35,0.86)"),
        "--bg-row": pick("--bg-row", isLight ? "rgba(232,239,249,0.92)" : "rgba(31,36,45,0.72)"),
        "--bg-subtile": pick("--bg-subtile", isLight ? "rgba(232,239,249,0.88)" : "rgba(31,36,45,0.72)"),
        "--bg-well": pick("--bg-well", isLight ? "rgba(224,233,245,0.88)" : "rgba(11,13,17,0.88)"),
        "--text-primary": pick("--text-primary", isLight ? "#0f172a" : "#f2f5fa"),
        "--text-secondary": pick("--text-secondary", isLight ? "#475569" : "#a7b1c2"),
        "--text-muted": pick("--text-muted", isLight ? "#64748b" : "#6c7688"),
        "--border": pick("--border", isLight ? "rgba(15,23,42,0.11)" : "rgba(255,255,255,0.09)"),
        "--border-strong": pick("--border-strong", isLight ? "rgba(15,23,42,0.20)" : "rgba(255,255,255,0.16)"),
        "--accent": pick("--accent", isLight ? "#2563eb" : "#1a8cff"),
        "--accent-hover": pick("--accent-hover", isLight ? "#1d4ed8" : "#3399ff"),
        "--accent-soft": pick("--accent-soft", isLight ? "rgba(37,99,235,0.14)" : "rgba(26,140,255,0.16)"),
        "--radius-md": pick("--radius-md", isGlass ? "14px" : "10px"),
        "--radius-lg": pick("--radius-lg", isGlass ? "18px" : "14px"),
        "--success": "#22c55e",
        "--warn": "#f59e0b",
        "--danger": "#ef4444"
      }
    };
  }

  let lastPushedPluginThemeSig = "";

  function pushThemeToActivePluginFrame(force = false) {
    const iframe = document.getElementById("activePluginFrame");
    if (!iframe?.contentWindow) return;
    const payload = collectPluginThemePayload();
    const sig = `${iframe.dataset.pluginId || ""}|${iframe.dataset.reloadNonce || ""}|${JSON.stringify(payload)}`;
    if (!force && sig === lastPushedPluginThemeSig) return;
    lastPushedPluginThemeSig = sig;
    try {
      iframe.contentWindow.postMessage(payload, "*");
    } catch {}
  }

  function forwardEventToPluginFrame(pluginId, eventName, data) {
    const iframe = document.getElementById("activePluginFrame");
    if (!iframe?.contentWindow || state.activePluginId !== pluginId) return;
    try {
      iframe.contentWindow.postMessage({ __halodeckPluginEvent: true, eventName, data }, "*");
    } catch {}
  }

  function forwardGamepadToPluginFrame(action) {
    const iframe = document.getElementById("activePluginFrame");
    if (!iframe?.contentWindow) return false;
    try {
      iframe.contentWindow.postMessage({ __halodeckPluginGamepad: true, action }, "*");
      return true;
    } catch {
      return false;
    }
  }

  function buildPluginIframeSrc(plugin) {
    const theme = state.snapshot?.settings?.uiTheme || "aurora";
    const surface = IS_QAM ? "qam" : "console";
    const lang = window.HD_I18N ? window.HD_I18N.getLang() : "zh-CN";
    const sep = plugin.entryUrl.includes("?") ? "&" : "?";
    return `${plugin.entryUrl}${sep}surface=${encodeURIComponent(surface)}&theme=${encodeURIComponent(theme)}&lang=${encodeURIComponent(lang)}&v=${state.pluginReloadNonce}`;
  }

  function renderPluginPermBadges(perms) {
    if (!perms || !perms.length) {
      return `<span class="plugin-perm-pill t1">无特殊权限</span>`;
    }
    return perms.map((p) => {
      const meta = PLUGIN_PERM_META[p] || { label: p, tier: "t2" };
      return `<span class="plugin-perm-pill ${meta.tier}">${esc(meta.label)}</span>`;
    }).join("");
  }

  function renderPluginSandboxShell(plugin, backLabel) {
    const devMode = !!state.snapshot?.settings?.pluginDeveloperMode;
    return `
      <div class="plugin-frame-shell ${IS_QAM ? "is-qam" : ""}">
        <div class="plugin-frame-bar">
          <div style="display:flex;align-items:center;gap:8px;min-width:0;">
            <button id="btnPluginBack" class="btn btn-sm" data-focusable="true">← ${esc(backLabel)} [B]</button>
            <strong class="plugin-frame-title">${esc(plugin.name)}</strong>
            <span class="hh-card-badge">v${esc(plugin.version)}</span>
          </div>
          <div style="display:flex;align-items:center;gap:6px;">
            ${plugin.hasBackend && devMode ? `<button id="btnPluginFrameRestartBackend" class="btn btn-sm" data-focusable="true">重启后端</button>` : ""}
            ${plugin.hasBackend ? `<button id="btnPluginFrameLogs" class="btn btn-sm" data-focusable="true">日志</button>` : ""}
            <button id="btnPluginFrameReload" class="btn btn-sm" data-focusable="true">重载</button>
          </div>
        </div>
        <iframe
          id="activePluginFrame"
          class="plugin-iframe"
          data-plugin-id="${esc(plugin.id)}"
          data-reload-nonce="${state.pluginReloadNonce}"
          sandbox="allow-scripts allow-forms"
          src="${esc(buildPluginIframeSrc(plugin))}"
          title="${esc(plugin.name)}">
        </iframe>
      </div>
    `;
  }

  async function ensurePluginStoreLoaded(force = false) {
    if (state.pluginStoreLoading) return;
    if (!force && state.pluginStoreData) return;
    state.pluginStoreLoading = true;
    render();
    try {
      state.pluginStoreData = await rpc("fetchPluginStore", {});
    } catch (err) {
      showToast(err.message || "拉取插件商店失败", "error");
    } finally {
      state.pluginStoreLoading = false;
      render();
    }
  }

  function renderPluginsConsoleView() {
    const plugins = state.snapshot?.plugins || [];
    if (state.activePluginId) {
      const active = plugins.find((p) => p.id === state.activePluginId && p.enabled && p.isValid);
      if (active) {
        return renderPluginSandboxShell(active, "插件中心");
      }
      state.activePluginId = null;
    }

    const sub = state.pluginsSubTab || "installed";
    const storeData = state.pluginStoreData;
    const settings = state.snapshot?.settings || {};
    const customUrls = settings.pluginStoreUrls || [];
    const communityIndexEnabled = storeData?.communityIndexEnabled !== undefined
      ? !!storeData.communityIndexEnabled
      : !!settings.enableCommunityPluginIndex;
    const devMode = !!settings.pluginDeveloperMode;
    const mirrorValue = state.pluginMirrorDraft !== null ? state.pluginMirrorDraft : (settings.pluginDownloadMirrorPrefix || "");
    const dlProg = state.pluginDownloadProgress;

    if (sub === "store" && !storeData && !state.pluginStoreLoading) {
      setTimeout(() => ensurePluginStoreLoaded(false), 0);
    }

    const updatableCount = (storeData?.items || []).filter((x) => x.hasUpdate && !x.isRevoked).length;
    const catFilter = state.pluginStoreCategory || "all";
    const q = (state.pluginStoreSearch || "").trim().toLowerCase();
    const storeItems = (storeData?.items || []).filter((item) => {
      if (catFilter !== "all" && (item.category || "utility").toLowerCase() !== catFilter) return false;
      if (!q) return true;
      return (item.name || "").toLowerCase().includes(q) ||
             (item.id || "").toLowerCase().includes(q) ||
             (item.description || "").toLowerCase().includes(q) ||
             (item.author || "").toLowerCase().includes(q) ||
             (item.sourceName || "").toLowerCase().includes(q) ||
             (item.category || "").toLowerCase().includes(q);
    });

    return `
      <div class="page-scroll">
        <div class="plugins-page">
          <div class="hh-card">
            <div class="hh-card-head">
              <div>
                <span class="hh-card-title">社区插件</span>
                <div class="cw-row-sub" style="margin-top:3px;">零服务器静态源商店 + 隔离前端与独立后端进程；支持开源 Commit 锁包与 SHA-256 校验。</div>
              </div>
              <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                <button id="btnTogglePluginDevMode" class="btn btn-sm ${devMode ? "btn-primary" : ""}" data-focusable="true" title="开启后显示本地目录直导、重启后端与快捷目录按钮">${devMode ? "🛠 开发者模式：开" : "🛠 开发者模式"}</button>
                ${devMode ? `<button id="btnInstallPluginFolder" class="btn btn-sm" data-focusable="true">导入本地目录</button>` : ""}
                <button id="btnInstallPluginZip" class="btn btn-sm btn-primary" data-focusable="true">导入本地 .zip</button>
                <button id="btnOpenPluginsFolder" class="btn btn-sm" data-focusable="true">插件目录</button>
                <button id="btnRefreshPlugins" class="btn btn-sm" data-focusable="true">刷新</button>
              </div>
            </div>

            <div class="plugin-subtabs-bar">
              <div class="plugin-subtabs" style="margin-bottom:0;">
                <button class="pill-btn small ${sub === "installed" ? "active" : ""}" data-plugin-subtab="installed" data-focusable="true">已安装 (${plugins.length})</button>
                <button class="pill-btn small ${sub === "store" ? "active" : ""}" data-plugin-subtab="store" data-focusable="true">插件商店${storeData?.items?.length ? ` (${storeData.items.length})` : ""}${updatableCount > 0 ? ` · ${updatableCount} 可更新` : ""}</button>
                <button class="pill-btn small ${sub === "url" ? "active" : ""}" data-plugin-subtab="url" data-focusable="true">链接直装</button>
              </div>
              <div class="global-mirror-bar">
                <span class="global-mirror-dot ${settings.pluginDownloadMirrorPrefix ? "is-mirror" : ""}"></span>
                <span class="global-mirror-text">下载线路：<strong>${esc(resolveMirrorInfo(settings.pluginDownloadMirrorPrefix).shortLabel)}</strong></span>
                <button id="btnPluginsGoMirror" class="bento-link-pill" data-focusable="true">切换线路 →</button>
              </div>
            </div>

            <div id="pluginDlProgressBanner" class="plugin-dl-banner ${dlProg ? "" : "hidden"}">
              ${dlProg ? `正在下载：${esc(dlProg.label)} · ${Math.round(dlProg.percent || 0)}%` : ""}
            </div>

            ${sub === "installed" ? (
              plugins.length === 0 ? `
                <div class="plugins-empty">
                  <div class="plugins-empty-icon">🔌</div>
                  <strong>暂未安装任何社区插件</strong>
                  <p>可切到「插件商店」一键安装官方皮肤/笔记插件，或在「链接直装」粘贴社区作者的 GitHub 仓库（<code>owner/repo</code>）。</p>
                </div>
              ` : `
                <div class="plugin-list">
                  ${plugins.map((p) => `
                    <div class="plugin-card ${p.enabled ? "is-enabled" : ""} ${!p.isValid ? "is-invalid" : ""}">
                      <div class="plugin-card-icon">
                        ${p.iconUrl ? `<img src="${esc(p.iconUrl)}" alt="" />` : `<span>🔌</span>`}
                      </div>
                      <div class="plugin-card-main">
                        <div class="plugin-card-head">
                          <strong>${esc(p.name)}</strong>
                          <span class="hh-card-badge">v${esc(p.version || "1.0.0")}</span>
                          ${p.author ? `<span class="cw-row-sub">by ${esc(p.author)}</span>` : ""}
                          ${renderPluginTrustBadge(p)}
                          ${p.hasBackend && p.backendRunning ? `<span class="hh-card-badge live">后端运行中</span>` : ""}
                        </div>
                        <div class="plugin-card-desc">${esc(p.description || p.id)}</div>
                        ${p.revokedByStore ? `<div class="plugin-card-err">安全熔断：${esc(p.revokedReason || "官方商店已下架此插件，已自动停用")}</div>` : !p.isValid ? `<div class="plugin-card-err">校验失败：${esc(p.validationError)}</div>` : `
                          <div class="plugin-perm-row">
                            ${(p.mount || []).map((m) => `<span class="plugin-mount-pill">${m === "qam" ? "侧栏" : "主界面"}</span>`).join("")}
                            ${renderPluginPermBadges(p.permissions)}
                          </div>
                        `}
                      </div>
                      <div class="plugin-card-actions">
                        ${p.isValid && p.enabled && !p.revokedByStore && (p.mount || []).includes("console") ? `<button class="btn btn-sm btn-primary" data-plugin-open="${esc(p.id)}" data-focusable="true">打开</button>` : ""}
                        ${devMode && p.isValid ? `<button class="btn btn-sm" data-plugin-open-dir="${esc(p.id)}" data-focusable="true">目录</button>` : ""}
                        ${devMode && p.isValid && p.hasBackend ? `<button class="btn btn-sm" data-plugin-restart-backend="${esc(p.id)}" data-focusable="true">重启后端</button>` : ""}
                        ${p.isValid && p.hasBackend ? `<button class="btn btn-sm" data-plugin-logs="${esc(p.id)}" data-focusable="true">日志</button>` : ""}
                        ${p.isValid && !p.revokedByStore ? renderSwitch(`swPlugin_${p.id}`, !!p.enabled) : ""}
                        <button class="btn btn-sm btn-danger-soft" data-plugin-uninstall="${esc(p.id)}" data-focusable="true">卸载</button>
                      </div>
                    </div>
                  `).join("")}
                </div>
              `
            ) : sub === "store" ? `
              <div class="plugin-store-toolbar">
                <input id="pluginStoreSearchInput" class="plugin-text-input" type="text" placeholder="搜索商店插件名称、作者或简介..." value="${esc(state.pluginStoreSearch)}" />
                <button id="btnToggleCommunityIndex" class="plugin-community-toggle ${communityIndexEnabled ? "is-on" : ""}" role="switch" aria-checked="${communityIndexEnabled ? "true" : "false"}" data-focusable="true">
                  <span class="plugin-community-toggle-label">包含社区第三方源（非官方）</span>
                  <span id="swCommunityIndex" class="cw-switch ${communityIndexEnabled ? "on" : ""}" aria-hidden="true"><span class="cw-switch-thumb"></span></span>
                </button>
                ${updatableCount > 0 ? `<button id="btnUpdateAllPlugins" class="btn btn-sm btn-primary" data-focusable="true">一键更新全部 (${updatableCount})</button>` : ""}
                <button id="btnRefreshPluginStore" class="btn btn-sm" data-focusable="true">${state.pluginStoreLoading ? "拉取中..." : "刷新商店"}</button>
              </div>

              <div class="plugin-category-row">
                ${PLUGIN_CATEGORY_TABS.map((cat) => `
                  <button class="pill-btn small ${catFilter === cat.id ? "active" : ""}" data-store-category="${esc(cat.id)}" data-focusable="true">${esc(cat.label)}</button>
                `).join("")}
              </div>

              <div class="plugin-sources-box">
                <div class="plugin-sources-list">
                  ${(storeData?.sources || []).map((s) => `
                    <span class="plugin-source-chip ${s.error ? "is-err" : (s.isOfficial ? "is-official" : (s.isCommunityIndex ? "is-community" : ""))}" title="${esc(s.error || s.sourceUrl)}">
                      ${s.isOfficial ? "官方源" : (s.isCommunityIndex ? "社区源" : "第三方源")} · ${esc(s.storeName)} (${s.count})${s.error ? " ⚠" : ""}
                      ${!s.isOfficial && !s.isCommunityIndex ? `<button class="plugin-source-del" data-remove-store-url="${esc(s.sourceUrl)}" title="移除该商店源">×</button>` : ""}
                    </span>
                  `).join("")}
                </div>
                <div class="plugin-store-add-row">
                  <input id="pluginAddSourceInput" class="plugin-text-input" type="text" placeholder="添加第三方社区 store.json 源地址 (https://...)" value="${esc(state.pluginCustomSourceDraft)}" />
                  <button id="btnAddPluginStoreUrl" class="btn btn-sm" data-focusable="true">+ 订阅源</button>
                </div>
              </div>

              ${communityIndexEnabled ? `
                <div class="plugin-community-disclaimer" role="note">
                  <span class="plugin-community-disclaimer-icon" aria-hidden="true">⚠</span>
                  <span>已开启社区第三方插件源检索：标注「社区第三方 · 非官方」的插件由外部作者独立维护，HaloDeck 不保证其纯净性、安全性或反作弊兼容性，请自行审查源码与权限后按需安装。</span>
                </div>
              ` : ""}

              ${state.pluginStoreLoading && !storeData ? `
                <div class="plugins-empty compact"><p>正在通过 jsDelivr / GitHub 拉取商店目录...</p></div>
              ` : storeItems.length === 0 ? `
                <div class="plugins-empty compact"><p>${storeData?.sources?.some((s) => s.error) ? esc(storeData.sources.find((s) => s.error)?.error || "拉取商店失败") : "暂无匹配的商店插件"}</p></div>
              ` : `
                <div class="plugin-list">
                  ${storeItems.map((item) => `
                    <div class="plugin-card ${item.isInstalled ? "is-enabled" : ""} ${item.isCommunityIndex ? "is-community" : ""}">
                      <div class="plugin-card-icon"><span>${item.category === "theme" ? "🎨" : item.category === "developer" ? "🛠" : item.category === "monitor" ? "📊" : item.category === "trainer" ? "🎮" : "🔌"}</span></div>
                      <div class="plugin-card-main">
                        <div class="plugin-card-head">
                          <strong>${esc(item.name)}</strong>
                          <span class="hh-card-badge">v${esc(item.version)}</span>
                          <span class="cw-row-sub">by ${esc(item.author || "社区")}</span>
                          ${item.isOfficialSource
                            ? `<span class="plugin-source-badge is-official">官方纯净</span>`
                            : item.isCommunityIndex
                              ? `<span class="plugin-source-badge is-community">社区第三方 · 非官方</span>`
                              : `<span class="plugin-mount-pill">${esc(item.sourceName)}</span>`}
                          ${renderPluginTrustBadge(item)}
                        </div>
                        <div class="plugin-card-desc">${esc(item.description || item.id)}</div>
                        ${item.isCommunityIndex && item.communityWarning ? `<div class="plugin-community-card-warn">⚠ ${esc(item.communityWarning)}</div>` : ""}
                        <div class="plugin-perm-row">
                          ${(item.mount || []).map((m) => `<span class="plugin-mount-pill">${m === "qam" ? "侧栏" : "主界面"}</span>`).join("")}
                          ${renderPluginPermBadges(item.permissions)}
                        </div>
                      </div>
                      <div class="plugin-card-actions">
                        <button class="btn btn-sm" data-store-detail="${esc(item.id)}" data-focusable="true">详情</button>
                        ${(() => {
                          const inst = plugins.find((x) => x.id === item.id);
                          if (item.isRevoked) {
                            return inst
                              ? `<button class="btn btn-sm btn-danger-soft" data-plugin-uninstall="${esc(inst.id)}" data-focusable="true">立即卸载</button>`
                              : `<span class="plugin-trust-pill is-revoked">禁止安装</span>`;
                          }
                          const updateBtn = item.hasUpdate
                            ? `<button class="btn btn-sm btn-primary" data-store-install="${esc(item.zipUrl)}" data-store-sha="${esc(item.sha256 || "")}" data-store-name="${esc(item.name)}" data-focusable="true">更新 v${esc(item.version)}</button>`
                            : "";
                          if (item.isInstalled && inst) {
                            return `${updateBtn}
                              <button class="btn btn-sm ${inst.enabled ? "" : "btn-primary"}" data-plugin-toggle="${esc(inst.id)}" data-focusable="true">${inst.enabled ? "停用" : "启用"}</button>
                              <button class="btn btn-sm btn-danger-soft" data-plugin-uninstall="${esc(inst.id)}" data-focusable="true">卸载</button>`;
                          }
                          return `<button class="btn btn-sm btn-primary" data-store-install="${esc(item.zipUrl)}" data-store-sha="${esc(item.sha256 || "")}" data-store-name="${esc(item.name)}" data-focusable="true">安装</button>`;
                        })()}
                      </div>
                    </div>
                  `).join("")}
                </div>
              `}
            ` : `
              <div class="plugin-url-panel">
                <div class="plugin-consent-warn">
                  支持直接粘贴任意社区插件的 <code>https://.../*.zip</code> 下载链接，或 GitHub 仓库名（如 <code>owner/repo</code>，自动解析最新 Release 中的 <code>.zip</code>）。安装后默认处于停用状态，确认权限后才会运行。
                </div>
                <div class="plugin-store-add-row" style="margin-top:8px;">
                  <input id="pluginDirectUrlInput" class="plugin-text-input" type="text" placeholder="例如：owner/halodeck-plugin 或 https://github.com/.../plugin.zip" value="${esc(state.pluginDirectUrlDraft)}" />
                  <button id="btnInstallPluginFromUrl" class="btn btn-sm btn-primary" data-focusable="true">下载并安装</button>
                </div>
                <div class="plugin-sources-box" style="margin-top:12px;">
                  <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;">
                    <div>
                      <div style="font-size:12.5px;font-weight:700;margin-bottom:2px;">当前下载线路：${esc(resolveMirrorInfo(settings.pluginDownloadMirrorPrefix).label)}</div>
                      <div class="cw-row-sub">插件压缩包与商店拉取均使用全局下载加速线路，并强制校验官方 SHA-256 哈希。</div>
                    </div>
                    <button id="btnPluginsGoMirrorUrl" class="btn btn-sm" data-focusable="true">切换线路 →</button>
                  </div>
                </div>
                <div class="cw-row-sub" style="margin-top:8px;">
                  自定义已订阅的第三方商店源（共 ${customUrls.length} 个）：可在「插件商店」页管理增删。
                </div>
              </div>
            `}
          </div>
        </div>
      </div>
    `;
  }

  function renderQamPluginsView() {
    const allPlugins = state.snapshot?.plugins || [];
    const enabledQam = allPlugins.filter((p) => p.enabled && p.isValid && (p.mount || []).includes("qam"));
    if (state.activePluginId) {
      const active = enabledQam.find((p) => p.id === state.activePluginId);
      if (active) {
        return renderPluginSandboxShell(active, "已启用插件");
      }
      state.activePluginId = null;
    }

    const qSub = state.qamPluginSubTab || "enabled";
    const storeData = state.pluginStoreData;
    const settings = state.snapshot?.settings || {};
    const communityIndexEnabled = storeData?.communityIndexEnabled !== undefined
      ? !!storeData.communityIndexEnabled
      : !!settings.enableCommunityPluginIndex;
    const dlProg = state.pluginDownloadProgress;
    if (qSub === "store" && !storeData && !state.pluginStoreLoading) {
      setTimeout(() => ensurePluginStoreLoaded(false), 0);
    }

    const q = (state.pluginStoreSearch || "").trim().toLowerCase();
    const storeItems = (storeData?.items || []).filter((item) => {
      if (!q) return true;
      return (item.name || "").toLowerCase().includes(q) ||
             (item.id || "").toLowerCase().includes(q) ||
             (item.description || "").toLowerCase().includes(q) ||
             (item.author || "").toLowerCase().includes(q) ||
             (item.sourceName || "").toLowerCase().includes(q) ||
             (item.category || "").toLowerCase().includes(q);
    });

    let bodyHtml = "";
    if (qSub === "enabled") {
      bodyHtml = enabledQam.length === 0 ? `
        <div class="plugins-empty compact">
          <p>${allPlugins.length > 0 ? `已安装 ${allPlugins.length} 个插件但尚未启用。` : "暂无已启用的侧栏插件。"}</p>
          <div style="display:flex;gap:6px;justify-content:center;margin-top:8px;flex-wrap:wrap;">
            ${allPlugins.length > 0 ? `<button class="btn btn-sm btn-primary" data-qam-plugin-subtab="manage" data-focusable="true">去管理启用 (${allPlugins.length})</button>` : ""}
            <button class="btn btn-sm" data-qam-plugin-subtab="store" data-focusable="true">逛插件商店</button>
          </div>
        </div>
      ` : `
        <div class="qam-plugin-list">
          ${enabledQam.map((p) => `
            <button class="qam-plugin-item" data-plugin-open="${esc(p.id)}" data-focusable="true">
              <div class="qam-plugin-icon">${p.iconUrl ? `<img src="${esc(p.iconUrl)}" alt="" />` : "🔌"}</div>
              <div class="qam-plugin-copy">
                <strong>${esc(p.name)}</strong>
                <span>${esc(p.description || `v${p.version}`)}</span>
              </div>
              <span class="qam-plugin-arrow">▸</span>
            </button>
          `).join("")}
        </div>
      `;
    } else if (qSub === "manage") {
      bodyHtml = `
        <div style="display:flex;gap:6px;margin-bottom:8px;">
          <button id="btnInstallPluginZip" class="btn btn-sm btn-primary" style="flex:1;" data-focusable="true">导入 .zip</button>
          <button id="btnRefreshPlugins" class="btn btn-sm" data-focusable="true">刷新</button>
        </div>
        ${allPlugins.length === 0 ? `
          <div class="plugins-empty compact">
            <p>尚未安装任何插件，可切到「商店」一键下载安装。</p>
            <button class="btn btn-sm btn-primary" style="margin-top:8px;" data-qam-plugin-subtab="store" data-focusable="true">浏览插件商店</button>
          </div>
        ` : `
          <div class="qam-plugin-list">
            ${allPlugins.map((p) => `
              <div class="qam-plugin-manage-row ${p.enabled ? "is-enabled" : ""}">
                <div class="qam-plugin-manage-top">
                  <div class="qam-plugin-copy">
                    <strong>${esc(p.name)}</strong>
                    <span>v${esc(p.version || "1.0.0")}${p.hasBackend ? " · 独立后端" : ""}${!p.isValid ? ` · ⚠ ${esc(p.validationError)}` : ""}</span>
                  </div>
                  ${p.isValid ? renderSwitch(`swPlugin_${p.id}`, !!p.enabled) : ""}
                </div>
                <div class="qam-plugin-manage-actions">
                  ${p.isValid && p.enabled && (p.mount || []).includes("qam") ? `<button class="btn btn-sm btn-primary" data-plugin-open="${esc(p.id)}" data-focusable="true">打开</button>` : ""}
                  ${p.isValid && p.hasBackend ? `<button class="btn btn-sm" data-plugin-logs="${esc(p.id)}" data-focusable="true">日志</button>` : ""}
                  <button class="btn btn-sm btn-danger-soft" data-plugin-uninstall="${esc(p.id)}" data-focusable="true">卸载</button>
                </div>
              </div>
            `).join("")}
          </div>
        `}
      `;
    } else {
      bodyHtml = `
        <div class="plugin-store-toolbar" style="margin-bottom:6px;">
          <input id="pluginStoreSearchInput" class="plugin-text-input" type="text" placeholder="搜索商店插件..." value="${esc(state.pluginStoreSearch)}" />
          <button id="btnRefreshPluginStore" class="btn btn-sm" data-focusable="true">${state.pluginStoreLoading ? "..." : "刷新"}</button>
        </div>
        <button id="btnToggleCommunityIndex" class="plugin-community-toggle is-qam ${communityIndexEnabled ? "is-on" : ""}" role="switch" aria-checked="${communityIndexEnabled ? "true" : "false"}" data-focusable="true">
          <span class="plugin-community-toggle-label">包含社区第三方源（非官方）</span>
          <span id="swCommunityIndex" class="cw-switch ${communityIndexEnabled ? "on" : ""}" aria-hidden="true"><span class="cw-switch-thumb"></span></span>
        </button>
        ${communityIndexEnabled ? `
          <div class="plugin-community-disclaimer is-qam" role="note">
            <span class="plugin-community-disclaimer-icon" aria-hidden="true">⚠</span>
            <span>已开启社区第三方插件源检索：标注「社区第三方 · 非官方」的插件由外部作者独立维护，HaloDeck 不保证其纯净性、安全性或反作弊兼容性，请自行审查源码与权限后按需安装。</span>
          </div>
        ` : ""}
        <div id="pluginDlProgressBanner" class="plugin-dl-banner ${dlProg ? "" : "hidden"}">
          ${dlProg ? `下载中：${esc(dlProg.label)} · ${Math.round(dlProg.percent || 0)}%` : ""}
        </div>
        ${state.pluginStoreLoading && !storeData ? `
          <div class="plugins-empty compact"><p>正在拉取插件商店目录...</p></div>
        ` : storeItems.length === 0 ? `
          <div class="plugins-empty compact"><p>${storeData?.sources?.some((s) => s.error) ? esc(storeData.sources.find((s) => s.error)?.error || "拉取商店失败") : "暂无匹配的商店插件"}</p></div>
        ` : `
          <div class="qam-plugin-list">
            ${storeItems.map((item) => `
              <div class="qam-plugin-manage-row ${item.isInstalled ? "is-enabled" : ""} ${item.isCommunityIndex ? "is-community" : ""}">
                <div class="qam-plugin-manage-top">
                  <div class="qam-plugin-copy">
                    <strong>${item.category === "theme" ? "🎨 " : item.category === "trainer" ? "🎮 " : "🔌 "}${esc(item.name)}</strong>
                    <span>v${esc(item.version)} · ${esc(item.author || "社区")}${item.isCommunityIndex ? " · 社区第三方 · 非官方" : ""}</span>
                  </div>
                  ${(() => {
                    const inst = allPlugins.find((x) => x.id === item.id);
                    if (item.hasUpdate) {
                      return `<button class="btn btn-sm btn-primary" data-store-install="${esc(item.zipUrl)}" data-store-sha="${esc(item.sha256 || "")}" data-store-name="${esc(item.name)}" data-focusable="true">更新</button>`;
                    }
                    if (item.isInstalled && inst) {
                      return `<div style="display:flex;gap:4px;">
                        <button class="btn btn-sm ${inst.enabled ? "" : "btn-primary"}" data-plugin-toggle="${esc(inst.id)}" data-focusable="true">${inst.enabled ? "停用" : "启用"}</button>
                        <button class="btn btn-sm btn-danger-soft" data-plugin-uninstall="${esc(inst.id)}" data-focusable="true">卸载</button>
                      </div>`;
                    }
                    return `<button class="btn btn-sm btn-primary" data-store-install="${esc(item.zipUrl)}" data-store-sha="${esc(item.sha256 || "")}" data-store-name="${esc(item.name)}" data-focusable="true">安装</button>`;
                  })()}
                </div>
                <div class="qam-plugin-store-desc">${esc(item.description || item.id)}</div>
                ${item.isCommunityIndex && item.communityWarning ? `<div class="plugin-community-card-warn">⚠ ${esc(item.communityWarning)}</div>` : ""}
              </div>
            `).join("")}
          </div>
        `}
      `;
    }

    return `
      <div class="qam-body">
        <div class="qam-section">
          <div class="qam-section-title">
            <span>插件扩展 (Decky)</span>
            <span class="hh-card-badge ${enabledQam.length ? "live" : ""}">${enabledQam.length}/${allPlugins.length} 已启用</span>
          </div>
          <div class="qam-plugin-subtabs">
            <button class="pill-btn qam-pill ${qSub === "enabled" ? "active" : ""}" data-qam-plugin-subtab="enabled" data-focusable="true">已启用 (${enabledQam.length})</button>
            <button class="pill-btn qam-pill ${qSub === "manage" ? "active" : ""}" data-qam-plugin-subtab="manage" data-focusable="true">管理 (${allPlugins.length})</button>
            <button class="pill-btn qam-pill ${qSub === "store" ? "active" : ""}" data-qam-plugin-subtab="store" data-focusable="true">商店</button>
          </div>
          ${bodyHtml}
          <button id="btnQamOpenPluginCenter" class="btn btn-sm" style="width:100%;margin-top:8px;" data-focusable="true">打开主界面「插件扩展」</button>
        </div>
      </div>
    `;
  }

  function openPluginConsentModal(plugin) {
    const modal = document.getElementById("modalBackdrop");
    const title = document.getElementById("modalTitle");
    const sub = document.getElementById("modalSubtitle");
    const body = document.getElementById("modalBody");
    if (!modal || !title || !sub || !body) return;

    title.textContent = `首次启用第三方社区插件：${plugin.name}`;
    sub.textContent = `${plugin.id} · v${plugin.version}${plugin.author ? ` · 作者 ${plugin.author}` : ""}`;
    body.innerHTML = `
      <div style="display:flex;flex-direction:column;gap:12px;">
        <div class="plugin-consent-warn">
          该插件由第三方社区开发者提供，并非 HaloDeck 官方内置功能。启用后请自行甄别其来源与用途，切勿在联机反作弊游戏中使用违规工具。
        </div>
        <div>
          <div style="font-size:12px;font-weight:700;margin-bottom:6px;">该插件申请的权限：</div>
          <div class="plugin-perm-row">${renderPluginPermBadges(plugin.permissions)}</div>
        </div>
        <div style="display:flex;justify-content:flex-end;gap:8px;margin-top:6px;">
          <button id="btnPluginConsentCancel" class="btn btn-sm" data-focusable="true">取消</button>
          <button id="btnPluginConsentConfirm" class="btn btn-sm btn-primary" data-focusable="true">我已知晓风险并启用</button>
        </div>
      </div>
    `;

    modal.classList.remove("hidden");
    localizeSubtree(modal);
    document.getElementById("btnPluginConsentCancel")?.addEventListener("click", () => {
      modal.classList.add("hidden");
      applySpatialFocus();
    });
    document.getElementById("btnPluginConsentConfirm")?.addEventListener("click", async () => {
      try {
        await rpc("setPluginEnabled", { pluginId: plugin.id, enabled: true, consentAccepted: true });
        modal.classList.add("hidden");
        showToast(`已启用插件：${plugin.name}`, "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });
    state.focusIndex = 0;
    applySpatialFocus();
  }

  async function openPluginLogsModal(pluginId, pluginName) {
    try {
      const res = await rpc("getPluginLogs", { pluginId });
      const modal = document.getElementById("modalBackdrop");
      const title = document.getElementById("modalTitle");
      const sub = document.getElementById("modalSubtitle");
      const body = document.getElementById("modalBody");
      if (!modal || !title || !sub || !body) return;
      title.textContent = `插件后端日志 · ${pluginName || pluginId}`;
      sub.textContent = res?.running ? "独立后端进程运行中" : "后端进程当前未运行（按需懒启动）";
      const lines = Array.isArray(res?.logs) && res.logs.length ? res.logs.join("\n") : "（暂无 stderr 调试输出）";
      body.innerHTML = `<pre class="log-viewer">${esc(lines)}</pre>`;
      modal.classList.remove("hidden");
      localizeSubtree(modal);
    } catch (err) {
      showToast(err.message, "error");
    }
  }

  function openPluginDetailModal(item) {
    const modal = document.getElementById("modalBackdrop");
    const title = document.getElementById("modalTitle");
    const sub = document.getElementById("modalSubtitle");
    const body = document.getElementById("modalBody");
    if (!modal || !title || !sub || !body || !item) return;

    const perms = Array.isArray(item.permissions) ? item.permissions : [];
    const repoUrl = item.sourceRepo || item.homepage || "";
    const commitSha = item.sourceCommit || "";
    const commitUrl = repoUrl && commitSha ? `${repoUrl.replace(/\/$/, "")}/commit/${commitSha}` : "";

    title.textContent = `${item.name} · v${item.version}`;
    sub.textContent = `${item.id} · ${item.isOfficialSource ? "官方纯净商店" : (item.sourceName || "第三方社区源")}`;
    body.innerHTML = `
      <div class="plugin-detail-box">
        <div class="plugin-detail-head">
          ${item.isOfficialSource
            ? `<span class="plugin-source-badge is-official">官方纯净</span>`
            : item.isCommunityIndex
              ? `<span class="plugin-source-badge is-community">社区第三方 · 非官方</span>`
              : ""}
          ${renderPluginTrustBadge(item)}
          <span class="hh-card-badge">作者：${esc(item.author || "社区")}</span>
          ${item.isInstalled ? `<span class="hh-card-badge live">已安装 v${esc(item.installedVersion || item.version)}</span>` : ""}
        </div>
        ${item.isCommunityIndex && item.communityWarning ? `<div class="plugin-community-card-warn">⚠ ${esc(item.communityWarning)}</div>` : ""}
        <p class="plugin-detail-desc">${esc(item.description || "暂无说明")}</p>

        <div class="plugin-detail-meta">
          <div class="plugin-detail-row">
            <span>开源仓库</span>
            ${repoUrl ? `<button class="bento-link-pill" data-open-ext-url="${esc(repoUrl)}" data-focusable="true">${esc(repoUrl)} ↗</button>` : `<span class="cw-row-sub">未提供</span>`}
          </div>
          <div class="plugin-detail-row">
            <span>锁定 Commit</span>
            ${commitSha ? (commitUrl ? `<button class="bento-link-pill" data-open-ext-url="${esc(commitUrl)}" data-focusable="true"><code>${esc(commitSha.slice(0, 12))}</code> ↗</button>` : `<code>${esc(commitSha)}</code>`) : `<span class="cw-row-sub">未锁定</span>`}
          </div>
          <div class="plugin-detail-row">
            <span>SHA-256 校验</span>
            ${item.sha256 ? `<code class="plugin-detail-sha">${esc(item.sha256)}</code>` : `<span class="cw-row-sub">未声明（仅 HTTPS 传输）</span>`}
          </div>
        </div>

        <div class="plugin-detail-perms">
          <div style="font-size:12px;font-weight:700;margin-bottom:6px;">申请权限逐条解读（共 ${perms.length} 项）</div>
          ${perms.length === 0 ? `<div class="cw-row-sub">无需任何特殊系统权限（纯展示沙箱）。</div>` : perms.map((p) => {
            const meta = PLUGIN_PERM_META[p] || { label: p, tier: "t2", desc: "插件自定义权限声明。" };
            return `
              <div class="plugin-detail-perm-item">
                <span class="plugin-perm-pill ${meta.tier}">${esc(meta.label)}</span>
                <span class="cw-row-sub">${esc(meta.desc || "")}</span>
              </div>
            `;
          }).join("")}
        </div>

        <div class="modal-actions" style="margin-top:12px;">
          ${!item.isRevoked && (!item.isInstalled || item.hasUpdate) ? `<button id="btnDetailInstallPlugin" class="btn btn-primary" data-focusable="true">${item.hasUpdate ? `立即更新至 v${esc(item.version)}` : `安装 v${esc(item.version)}`}</button>` : ""}
          <button id="btnDetailClose" class="btn" data-i18n-en="Close" data-focusable="true">关闭</button>
        </div>
      </div>
    `;
    modal.classList.remove("hidden");
    localizeSubtree(modal);

    body.querySelectorAll("[data-open-ext-url]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        try {
          await rpc("openExternalUrl", { url: btn.dataset.openExtUrl });
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.getElementById("btnDetailInstallPlugin")?.addEventListener("click", async () => {
      modal.classList.add("hidden");
      try {
        const res = await rpc("installPluginFromUrl", {
          url: item.zipUrl,
          sha256: item.sha256 || "",
          name: item.name
        });
        showToast(res?.message || "插件安装完成", "success");
        await ensurePluginStoreLoaded(true);
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnDetailClose")?.addEventListener("click", () => {
      modal.classList.add("hidden");
    });
  }

  function bindPluginViewEvents() {
    const iframe = document.getElementById("activePluginFrame");
    if (iframe) {
      iframe.addEventListener("load", () => pushThemeToActivePluginFrame(true));
      document.getElementById("btnPluginBack")?.addEventListener("click", () => {
        state.activePluginId = null;
        state.focusIndex = 0;
        render();
      });
      document.getElementById("btnPluginFrameReload")?.addEventListener("click", () => {
        state.pluginReloadNonce++;
        render();
      });
      document.getElementById("btnPluginFrameRestartBackend")?.addEventListener("click", async () => {
        const p = (state.snapshot?.plugins || []).find((x) => x.id === state.activePluginId);
        if (!p) return;
        try {
          const res = await rpc("restartPluginBackend", { pluginId: p.id });
          showToast(res?.message || "已重启插件后端", "info");
          state.pluginReloadNonce++;
          render();
        } catch (err) {
          showToast(err.message, "error");
        }
      });
      document.getElementById("btnPluginFrameLogs")?.addEventListener("click", () => {
        const p = (state.snapshot?.plugins || []).find((x) => x.id === state.activePluginId);
        if (p) openPluginLogsModal(p.id, p.name);
      });
      return;
    }

    document.getElementById("btnTogglePluginDevMode")?.addEventListener("click", async () => {
      const next = !state.snapshot?.settings?.pluginDeveloperMode;
      try {
        await rpc("updatePluginPreferences", { pluginDeveloperMode: next });
        showToast(next ? "已开启插件开发者模式（显示目录直导、重启后端与源码目录入口）" : "已关闭插件开发者模式", "info");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnInstallPluginFolder")?.addEventListener("click", async () => {
      try {
        const res = await rpc("installPluginFolder", {});
        if (res?.cancelled) return;
        showToast(res?.message || "已从本地目录同步插件", "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.querySelectorAll("[data-plugin-open-dir]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        try {
          await rpc("openPluginDirectory", { pluginId: btn.dataset.pluginOpenDir });
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-plugin-restart-backend]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        try {
          const res = await rpc("restartPluginBackend", { pluginId: btn.dataset.pluginRestartBackend });
          showToast(res?.message || "已重启插件后端", "info");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-store-category]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.pluginStoreCategory = btn.dataset.storeCategory || "all";
        state.focusIndex = 0;
        render();
      });
    });

    document.querySelectorAll("[data-store-detail]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const id = btn.dataset.storeDetail;
        const item = (state.pluginStoreData?.items || []).find((x) => x.id === id);
        if (item) openPluginDetailModal(item);
      });
    });

    document.getElementById("btnUpdateAllPlugins")?.addEventListener("click", async () => {
      try {
        const res = await rpc("updateAllPlugins", {});
        showToast(res?.message || "批量更新完成", res?.ok ? "success" : "warn");
        await ensurePluginStoreLoaded(true);
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("pluginMirrorPrefixInput")?.addEventListener("input", (e) => {
      state.pluginMirrorDraft = e.target.value || "";
    });

    document.getElementById("btnSavePluginMirror")?.addEventListener("click", async () => {
      const prefix = (document.getElementById("pluginMirrorPrefixInput")?.value || "").trim();
      try {
        await rpc("updatePluginPreferences", { pluginDownloadMirrorPrefix: prefix });
        state.pluginMirrorDraft = null;
        showToast(prefix ? `已保存 GitHub 镜像加速前缀：${prefix}` : "已切换为 GitHub 直连下载", "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnClearPluginMirror")?.addEventListener("click", async () => {
      try {
        await rpc("updatePluginPreferences", { pluginDownloadMirrorPrefix: "" });
        state.pluginMirrorDraft = null;
        showToast("已恢复 GitHub 直连下载", "info");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnPluginsGoMirror")?.addEventListener("click", () => navigateToSettings("about"));
    document.getElementById("btnPluginsGoMirrorUrl")?.addEventListener("click", () => navigateToSettings("about"));

    document.getElementById("btnInstallPluginZip")?.addEventListener("click", async () => {
      try {
        const res = await rpc("installPluginZip", {});
        if (res?.cancelled) return;
        showToast(res?.message || "插件导入成功", "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnOpenPluginsFolder")?.addEventListener("click", async () => {
      try {
        await rpc("openPluginsFolder", {});
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnRefreshPlugins")?.addEventListener("click", async () => {
      try {
        const list = await rpc("listPlugins", {});
        if (state.snapshot) state.snapshot.plugins = list || [];
        if (state.pluginsSubTab === "store") {
          await ensurePluginStoreLoaded(true);
        } else {
          render();
        }
        showToast(`已刷新插件列表（已安装 ${(list || []).length} 个）`, "info");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.querySelectorAll("[data-plugin-subtab]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.pluginsSubTab = btn.dataset.pluginSubtab || "installed";
        state.focusIndex = 0;
        render();
        if (state.pluginsSubTab === "store" && !state.pluginStoreData) {
          ensurePluginStoreLoaded(false);
        }
      });
    });

    document.querySelectorAll("[data-qam-plugin-subtab]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.qamPluginSubTab = btn.dataset.qamPluginSubtab || "enabled";
        state.activePluginId = null;
        state.focusIndex = 0;
        render();
        if (state.qamPluginSubTab === "store" && !state.pluginStoreData) {
          ensurePluginStoreLoaded(false);
        }
      });
    });

    document.getElementById("pluginStoreSearchInput")?.addEventListener("input", (e) => {
      state.pluginStoreSearch = e.target.value || "";
      render();
      const el = document.getElementById("pluginStoreSearchInput");
      if (el) { el.focus(); el.setSelectionRange(el.value.length, el.value.length); }
    });

    document.getElementById("btnRefreshPluginStore")?.addEventListener("click", () => ensurePluginStoreLoaded(true));

    document.getElementById("btnToggleCommunityIndex")?.addEventListener("click", async () => {
      const current = state.pluginStoreData?.communityIndexEnabled !== undefined
        ? !!state.pluginStoreData.communityIndexEnabled
        : !!state.snapshot?.settings?.enableCommunityPluginIndex;
      const next = !current;
      try {
        await rpc("setCommunityPluginIndex", { enabled: next });
        if (state.snapshot?.settings) {
          state.snapshot.settings.enableCommunityPluginIndex = next;
        }
        if (state.pluginStoreData) {
          state.pluginStoreData.communityIndexEnabled = next;
        }
        showToast(
          next
            ? "已开启社区第三方插件源检索（非官方，请自行核验风险）"
            : "已关闭社区第三方插件源，仅显示官方纯净商店与手动订阅源",
          next ? "warn" : "info"
        );
        await ensurePluginStoreLoaded(true);
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("pluginAddSourceInput")?.addEventListener("input", (e) => {
      state.pluginCustomSourceDraft = e.target.value || "";
    });

    document.getElementById("btnAddPluginStoreUrl")?.addEventListener("click", async () => {
      const url = (document.getElementById("pluginAddSourceInput")?.value || state.pluginCustomSourceDraft || "").trim();
      if (!url) { showToast("请输入第三方 store.json 地址", "warn"); return; }
      try {
        await rpc("addPluginStoreUrl", { url });
        state.pluginCustomSourceDraft = "";
        showToast("已订阅第三方插件源，正在拉取目录...", "success");
        await ensurePluginStoreLoaded(true);
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.querySelectorAll("[data-remove-store-url]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        const url = btn.dataset.removeStoreUrl;
        try {
          await rpc("removePluginStoreUrl", { url });
          showToast("已移除第三方商店源", "info");
          await ensurePluginStoreLoaded(true);
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-store-install]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        const url = btn.dataset.storeInstall;
        const sha256 = btn.dataset.storeSha || "";
        const name = btn.dataset.storeName || url;
        try {
          const res = await rpc("installPluginFromUrl", { url, sha256, name });
          showToast(res?.message || "插件安装完成", "success");
          await ensurePluginStoreLoaded(true);
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.getElementById("pluginDirectUrlInput")?.addEventListener("input", (e) => {
      state.pluginDirectUrlDraft = e.target.value || "";
    });

    document.getElementById("btnInstallPluginFromUrl")?.addEventListener("click", async () => {
      const url = (document.getElementById("pluginDirectUrlInput")?.value || state.pluginDirectUrlDraft || "").trim();
      if (!url) { showToast("请输入插件 .zip 链接或 GitHub owner/repo", "warn"); return; }
      try {
        const res = await rpc("installPluginFromUrl", { url, name: url });
        state.pluginDirectUrlDraft = "";
        state.pluginsSubTab = "installed";
        showToast(res?.message || "插件安装完成", "success");
        render();
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnQamOpenPluginCenter")?.addEventListener("click", () => {
      const subtab = state.qamPluginSubTab === "store" ? "store" : "installed";
      rpc("showConsole", { tab: "plugins", subtab });
    });

    document.querySelectorAll("[data-plugin-open]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.activePluginId = btn.dataset.pluginOpen || null;
        state.focusIndex = 0;
        render();
      });
    });

    document.querySelectorAll("[data-plugin-logs]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const pid = btn.dataset.pluginLogs;
        const p = (state.snapshot?.plugins || []).find((x) => x.id === pid);
        openPluginLogsModal(pid, p?.name || pid);
      });
    });

    document.querySelectorAll("[data-plugin-uninstall]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        const pid = btn.dataset.pluginUninstall;
        try {
          await rpc("uninstallPlugin", { pluginId: pid, deleteData: false });
          if (state.activePluginId === pid) state.activePluginId = null;
          if (state.pluginStoreData?.items) {
            state.pluginStoreData.items = state.pluginStoreData.items.map((it) =>
              it.id === pid ? { ...it, isInstalled: false, hasUpdate: false } : it
            );
          }
          showToast(`已卸载插件 ${pid}（私有数据已保留在 plugin_data）`, "info");
          render();
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-plugin-toggle]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        const pid = btn.dataset.pluginToggle;
        const p = (state.snapshot?.plugins || []).find((x) => x.id === pid);
        if (!p || !p.isValid) return;
        if (!p.enabled && !p.consentAccepted) {
          openPluginConsentModal(p);
          return;
        }
        try {
          await rpc("setPluginEnabled", { pluginId: p.id, enabled: !p.enabled, consentAccepted: true });
          showToast(!p.enabled ? `已启用插件：${p.name}` : `已停用插件：${p.name}`, "info");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    (state.snapshot?.plugins || []).forEach((p) => {
      if (!p.isValid) return;
      document.getElementById(`swPlugin_${p.id}`)?.addEventListener("click", async () => {
        if (!p.enabled && !p.consentAccepted) {
          openPluginConsentModal(p);
          return;
        }
        try {
          await rpc("setPluginEnabled", { pluginId: p.id, enabled: !p.enabled, consentAccepted: true });
          showToast(!p.enabled ? `已启用插件：${p.name}` : `已停用插件：${p.name}`, "info");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });
  }

  // Strict sandboxed iframe <-> HaloDeck host bridge (only trusts the currently mounted activePluginFrame)
  window.addEventListener("message", async (event) => {
    const msg = event.data;
    if (!msg || !msg.__halodeckPlugin) return;

    const iframe = document.getElementById("activePluginFrame");
    if (!iframe || event.source !== iframe.contentWindow || !state.activePluginId) {
      return;
    }

    if (msg.action === "sdkLoaded") {
      pushThemeToActivePluginFrame(true);
      return;
    }

    if (msg.action === "toast") {
      showToast(msg.args?.message || "", msg.args?.kind || "info");
      return;
    }

    const pluginId = state.activePluginId;
    try {
      const result = await rpc("pluginHostApi", {
        pluginId,
        action: msg.action,
        args: msg.args || {}
      });
      if (msg.id && iframe.contentWindow) {
        iframe.contentWindow.postMessage({ __halodeckPluginReply: true, id: msg.id, ok: true, result }, "*");
      }
    } catch (err) {
      if (msg.id && iframe.contentWindow) {
        iframe.contentWindow.postMessage({
          __halodeckPluginReply: true,
          id: msg.id,
          ok: false,
          error: err?.message || String(err)
        }, "*");
      }
    }
  });

  function armKillGame() {
    if (state.killArmed) {
      state.killArmed = false;
      if (state.killArmTimer) clearTimeout(state.killArmTimer);
      state.killArmTimer = null;
      return true;
    }
    state.killArmed = true;
    if (state.killArmTimer) clearTimeout(state.killArmTimer);
    state.killArmTimer = setTimeout(() => {
      state.killArmed = false;
      state.killArmTimer = null;
      render();
    }, 3500);
    render();
    showToast("再次点击「确认关闭」将在 3.5 秒内结束当前游戏进程", "warn");
    return false;
  }

  const controlCoalescers = new Map();

  function scheduleCoalescedControl(key, rpcFactory, minIntervalMs = 45, immediate = false) {
    let entry = controlCoalescers.get(key);
    if (!entry) {
      entry = { inFlight: false, hasPending: false, pendingFactory: null, timer: null, lastSentAt: 0 };
      controlCoalescers.set(key, entry);
    }
    entry.pendingFactory = rpcFactory;
    entry.hasPending = true;
    if (entry.timer) {
      clearTimeout(entry.timer);
      entry.timer = null;
    }

    const pump = () => {
      if (entry.inFlight || !entry.hasPending) return;
      const elapsed = Date.now() - entry.lastSentAt;
      if (!immediate && elapsed < minIntervalMs) {
        entry.timer = setTimeout(() => {
          entry.timer = null;
          pump();
        }, minIntervalMs - elapsed);
        return;
      }
      const fn = entry.pendingFactory;
      entry.hasPending = false;
      entry.pendingFactory = null;
      entry.inFlight = true;
      entry.lastSentAt = Date.now();
      Promise.resolve()
        .then(() => fn())
        .catch((err) => {
          if (err?.message) showToast(err.message, "error");
        })
        .finally(() => {
          entry.inFlight = false;
          if (entry.hasPending) {
            immediate = false;
            pump();
          }
        });
    };

    pump();
  }

  function updateTdpUiImmediate(watts) {
    const w = Math.max(8, Math.min(120, Math.round(Number(watts) || 40)));
    if (state.snapshot?.settings) {
      state.snapshot.settings.currentTdpWatts = w;
    }
    const rangeEl = document.getElementById("tdpRangeInput");
    if (rangeEl && document.activeElement !== rangeEl) rangeEl.value = String(w);
    const numEl = document.getElementById("tdpNumberInput");
    if (numEl && document.activeElement !== numEl) numEl.value = String(w);
    const heroVal = document.getElementById("bentoTdpHeroVal");
    if (heroVal) heroVal.textContent = String(w);
    const trackFill = document.getElementById("tdpTrackFill");
    if (trackFill) {
      const pct = Math.max(0, Math.min(100, ((w - 8) / (120 - 8)) * 100));
      trackFill.style.width = `${pct.toFixed(1)}%`;
    }

    const hw = state.snapshot?.systemControl?.hardwareService || {};
    const consoleBadge = document.getElementById("consoleTdpBadge");
    if (consoleBadge) {
      const isCockpit = state.snapshot?.settings?.uiLayout === "cockpit";
      consoleBadge.textContent = tr(isCockpit
        ? (hw.smuReady ? `目标 ${w}W` : `设定 ${w}W`)
        : resolveTdpSceneLabel(w));
    }
    const qamReadout = document.getElementById("qamTdpReadout");
    if (qamReadout) {
      qamReadout.textContent = `${w}W · ${tr(resolveTdpSceneLabel(w))}`;
    }
    const apuNow = state.snapshot?.systemControl?.apuPowerWatts;
    const qamStripApu = document.getElementById("qamStripApu");
    if (qamStripApu && apuNow != null) {
      qamStripApu.textContent = `${apuNow.toFixed(1)}W / ${w}W`;
    }
    const kpiApuSub = document.getElementById("kpiApuSub");
    if (kpiApuSub) {
      kpiApuSub.textContent = tr(`设定 ${w}W · ${state.snapshot?.systemControl?.adlAvailable ? "ADL2 采样" : "待命"}`);
    }
    const pmLine = document.getElementById("pmReadbackLine");
    const flatNow = !!state.snapshot?.settings?.flatPowerLock;
    if (pmLine && (flatNow || !state.snapshot?.settings?.unlockThreeStagePower)) {
      const fastTarget = flatNow ? w : Math.min(140, w + 2);
      pmLine.textContent = tr(`SMU 目标：SPL ${w}W · sPPT ${w}W · fPPT ${fastTarget}W`);
    }
    document.querySelectorAll("[data-tdp-watt]").forEach((btn) => {
      const isMatch = Number(btn.dataset.tdpWatt) === w;
      btn.classList.toggle("active", isMatch);
      if (!isMatch && document.activeElement === btn) {
        btn.blur();
      }
      if (!isMatch && state.lastInputModality !== "gamepad") {
        btn.classList.remove("gp-focused");
      }
    });
  }

  function updateBrightnessUiImmediate(pct) {
    const p = Math.max(5, Math.min(100, Math.round(Number(pct) || 70)));
    if (state.snapshot?.systemControl) {
      state.snapshot.systemControl.brightnessPercent = p;
    }
    const fill = document.getElementById("brightFill");
    if (fill) fill.style.width = `${p}%`;
    const valEl = document.getElementById("brightVal");
    if (valEl) {
      const supported = state.snapshot?.systemControl?.brightnessSupported !== false;
      valEl.textContent = tr(supported ? `亮度 ${p}%` : "外接屏不支持");
    }
    const rangeEl = document.getElementById("brightRange");
    if (rangeEl && state.activeSliderDrag !== "bright") rangeEl.value = String(p);
  }

  function updateVolumeUiImmediate(pct, isMuted = false) {
    const p = Math.max(0, Math.min(100, Math.round(Number(pct) || 0)));
    if (state.snapshot?.systemControl) {
      state.snapshot.systemControl.volumePercent = p;
      state.snapshot.systemControl.isMuted = !!isMuted;
    }
    const fill = document.getElementById("volFill");
    if (fill) fill.style.width = `${isMuted ? 0 : p}%`;
    const valEl = document.getElementById("volVal");
    if (valEl) valEl.textContent = tr(isMuted ? "静音" : `${p}%`);
    const rangeEl = document.getElementById("volRange");
    if (rangeEl && state.activeSliderDrag !== "vol") rangeEl.value = String(p);
    const muteBtn = document.getElementById("btnToggleMute");
    if (muteBtn) {
      muteBtn.classList.toggle("active", !!isMuted);
      muteBtn.textContent = tr(isMuted ? "静音" : "🔊");
    }
  }

  function bindViewEvents() {
    const viewRoot = document.getElementById("mainView") || document;
    const applySys = async (method, payload, okMsg = null) => {
      try {
        const updated = await rpc(method, payload);
        if (state.snapshot && updated) state.snapshot.systemControl = updated;
        render();
        if (okMsg) showToast(okMsg, "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    };

    const setTdpWatts = (watts, showFeedback = false) => {
      const clamped = Math.max(8, Math.min(120, Math.round(watts)));
      updateTdpUiImmediate(clamped);
      scheduleCoalescedControl("tdp", async () => {
        const res = await rpc("setTdp", { watts: clamped });
        if (showFeedback) {
          showToast(res?.message || `目标 TDP 已设为 ${clamped}W`, res?.hardwareApplied ? "success" : "info");
        }
      }, 0, true);
    };

    // Handheld Open Power, 3-Stage PPT, Fan Direct % & Curves, Toolbox
    document.querySelectorAll("[data-tdp-watt]").forEach((el) => {
      el.addEventListener("click", () => {
        const watts = Number(el.dataset.tdpWatt);
        if (watts > 0) setTdpWatts(watts, true);
      });
    });

    document.getElementById("btnAddTdpPreset")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings || {};
      const curW = s.currentTdpWatts || 40;
      const list = Array.isArray(s.customTdpPresets) ? [...s.customTdpPresets] : [15, 25, 35, 45, 60, 80, 100];
      if (!list.includes(curW)) list.push(curW);
      list.sort((a, b) => a - b);
      await rpc("savePowerConfig", { customTdpPresets: list });
      showToast(`已将 ${curW}W 添加到自定义档位组`, "success");
    });

    document.getElementById("btnDelTdpPreset")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings || {};
      const curW = s.currentTdpWatts || 40;
      const list = (s.customTdpPresets || []).filter((w) => w !== curW);
      if (list.length > 0) {
        await rpc("savePowerConfig", { customTdpPresets: list });
        showToast(`已从档位组移除 ${curW}W`, "info");
      }
    });

    document.getElementById("btnOpenSettingsJson")?.addEventListener("click", async () => {
      try {
        const res = await rpc("openSettingsJson", {});
        showToast(res?.message || "已在记事本打开 settings.json", "info");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnReloadSettingsJson")?.addEventListener("click", async () => {
      try {
        const res = await rpc("reloadSettingsJson", {});
        showToast(res?.message || "已重载 settings.json", "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    const tdpRange = document.getElementById("tdpRangeInput");
    const tdpNum = document.getElementById("tdpNumberInput");
    tdpRange?.addEventListener("input", () => {
      const val = Number(tdpRange.value);
      updateTdpUiImmediate(val);
      scheduleCoalescedControl("tdp", () => rpc("setTdp", { watts: val, silent: true }), 45);
    });
    tdpRange?.addEventListener("change", () => setTdpWatts(Number(tdpRange.value), false));
    tdpNum?.addEventListener("change", () => setTdpWatts(Number(tdpNum.value), true));

    document.getElementById("btnTdpDec")?.addEventListener("click", () => {
      setTdpWatts((state.snapshot?.settings?.currentTdpWatts || 40) - 1, false);
    });
    document.getElementById("btnTdpInc")?.addEventListener("click", () => {
      setTdpWatts((state.snapshot?.settings?.currentTdpWatts || 40) + 1, false);
    });

    const toggleFlatPowerLock = async () => {
      const s = state.snapshot?.settings || {};
      const next = !s.flatPowerLock;
      await rpc("savePowerConfig", { flatPowerLock: next, applyNow: true });
      showToast(next ? `已启用稳态功耗锁：SPL = sPPT = fPPT = ${s.currentTdpWatts || 40}W` : "已恢复默认平滑双段功耗", next ? "success" : "info");
    };
    document.getElementById("swFlatLock")?.addEventListener("click", toggleFlatPowerLock);
    document.getElementById("btnFlatLockQuick")?.addEventListener("click", toggleFlatPowerLock);

    document.getElementById("swUnlockThreeStage")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings || {};
      const next = !s.unlockThreeStagePower;
      await rpc("savePowerConfig", { unlockThreeStagePower: next, applyNow: true });
      showToast(next ? "已解锁独立三段功耗 (SPL / sPPT / fPPT)" : "已恢复联动双段功耗", "info");
    });

    const slowRange = document.getElementById("slowPptRange");
    const fastRange = document.getElementById("fastPptRange");
    slowRange?.addEventListener("input", () => {
      const el = document.getElementById("slowPptVal");
      if (el) el.textContent = `${slowRange.value} W`;
    });
    slowRange?.addEventListener("change", () => rpc("savePowerConfig", { slowPptWatts: Number(slowRange.value), applyNow: true }));
    fastRange?.addEventListener("input", () => {
      const el = document.getElementById("fastPptVal");
      if (el) el.textContent = `${fastRange.value} W`;
    });
    fastRange?.addEventListener("change", () => rpc("savePowerConfig", { fastPptWatts: Number(fastRange.value), applyNow: true }));
    document.querySelectorAll("[data-stage-step]").forEach((el) => {
      el.addEventListener("click", async () => {
        const [kind, dStr] = el.dataset.stageStep.split(":");
        const delta = Number(dStr);
        const s = state.snapshot?.settings || {};
        if (kind === "slow") {
          const next = Math.max(8, Math.min(130, (s.slowPptWatts || 45) + delta));
          await rpc("savePowerConfig", { slowPptWatts: next, applyNow: true });
        } else {
          const next = Math.max(8, Math.min(140, (s.fastPptWatts || 50) + delta));
          await rpc("savePowerConfig", { fastPptWatts: next, applyNow: true });
        }
      });
    });

    document.getElementById("btnEditPowerLinkage")?.addEventListener("click", () => {
      navigateToSettings("system");
    });

    document.getElementById("swPowerLinkage")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings || {};
      const nextEnabled = !s.powerLinkageEnabled;
      const batW = s.batteryTdpWatts || 25;
      const acW = s.acTdpWatts || 55;
      await rpc("setPowerLinkage", {
        enabled: nextEnabled,
        batteryWatts: batW,
        acWatts: acW
      });
      showToast(nextEnabled ? `已开启插拔电自动切（离电 ${batW}W / 插电 ${acW}W，点左侧文字可改档）` : "已关闭插拔电自动切换", "info");
    });

    const stepLinkage = async (isAc, delta) => {
      const s = state.snapshot?.settings || {};
      const bat = isAc ? (s.batteryTdpWatts || 25) : Math.max(8, Math.min(120, (s.batteryTdpWatts || 25) + delta));
      const ac = isAc ? Math.max(8, Math.min(120, (s.acTdpWatts || 55) + delta)) : (s.acTdpWatts || 55);
      await rpc("setPowerLinkage", { enabled: !!s.powerLinkageEnabled, batteryWatts: bat, acWatts: ac });
    };
    document.getElementById("btnBatTdpDec")?.addEventListener("click", () => stepLinkage(false, -1));
    document.getElementById("btnBatTdpInc")?.addEventListener("click", () => stepLinkage(false, 1));
    document.getElementById("btnAcTdpDec")?.addEventListener("click", () => stepLinkage(true, -1));
    document.getElementById("btnAcTdpInc")?.addEventListener("click", () => stepLinkage(true, 1));

    document.querySelectorAll("[data-fan-mode]").forEach((el) => {
      el.addEventListener("click", async () => {
        try {
          const mode = el.dataset.fanMode;
          const hw = state.snapshot?.systemControl?.hardwareService || {};
          if (isBiosAutoFanMode(hw) && mode !== "auto") {
            showToast("当前主板已安全保持 BIOS 自动温控，可在「设置 → 更新与诊断」复制诊断提交风扇适配", "info");
            return;
          }
          const s = state.snapshot?.settings || {};
          const res = await rpc("setFanMode", {
            mode,
            manualPercent: s.manualFanPercent || 55,
            curveId: s.activeFanCurveId || "linear_60"
          });
          showToast(res?.message || `风扇模式已切换为 ${formatFanModeLabel(mode)}`, res?.gpdConflict ? "warn" : (res?.hardwareApplied ? "success" : "info"));
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    const applyDirectFanPct = async (pct) => {
      const hw = state.snapshot?.systemControl?.hardwareService || {};
      if (isBiosAutoFanMode(hw)) {
        showToast("当前主板已安全保持 BIOS 自动温控，可在「设置 → 更新与诊断」复制诊断提交风扇适配", "info");
        return;
      }
      const clamped = Math.max(20, Math.min(100, Math.round(pct)));
      try {
        const res = await rpc("setFanMode", { mode: "manual", manualPercent: clamped });
        showToast(res?.message || `风扇直接百分比已设为 ${clamped}%`, res?.gpdConflict ? "warn" : (res?.hardwareApplied ? "success" : "info"));
      } catch (err) {
        showToast(err.message, "error");
      }
    };

    const fanRange = document.getElementById("fanManualRange");
    const beginFanDrag = () => {
      state.isDraggingRange = true;
      state.dragCooldownUntil = Date.now() + 900;
    };
    const endFanDrag = () => {
      state.isDraggingRange = false;
      state.dragCooldownUntil = Date.now() + 250;
      if (state.pendingSnapshot) {
        const nextSnap = state.pendingSnapshot;
        state.pendingSnapshot = null;
        applySnapshot(nextSnap);
      }
    };
    fanRange?.addEventListener("pointerdown", beginFanDrag);
    fanRange?.addEventListener("mousedown", beginFanDrag);
    fanRange?.addEventListener("touchstart", beginFanDrag, { passive: true });
    fanRange?.addEventListener("input", () => {
      state.isDraggingRange = true;
      state.dragCooldownUntil = Date.now() + 600;
      const val = document.getElementById("fanManualVal");
      if (val) val.textContent = `${fanRange.value}%`;
    });
    fanRange?.addEventListener("change", async () => {
      const targetVal = Number(fanRange.value);
      state.isDraggingRange = false;
      state.dragCooldownUntil = Date.now() + 250;
      await applyDirectFanPct(targetVal);
    });
    fanRange?.addEventListener("pointerup", endFanDrag);
    fanRange?.addEventListener("touchend", endFanDrag);
    document.getElementById("btnFanPctDec")?.addEventListener("click", () => applyDirectFanPct((state.snapshot?.settings?.manualFanPercent || 55) - 5));
    document.getElementById("btnFanPctInc")?.addEventListener("click", () => applyDirectFanPct((state.snapshot?.settings?.manualFanPercent || 55) + 5));
    document.querySelectorAll("[data-fan-quick-pct]").forEach((el) => {
      el.addEventListener("click", () => applyDirectFanPct(Number(el.dataset.fanQuickPct)));
    });

    document.querySelectorAll("[data-select-fan-curve]").forEach((el) => {
      el.addEventListener("click", async () => {
        try {
          const curveId = el.dataset.selectFanCurve;
          const res = await rpc("setFanMode", { mode: "curve", curveId });
          showToast(res?.message || "已应用所选风扇温度曲线", res?.hardwareApplied ? "success" : "info");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-fan-curve-delay]").forEach((el) => {
      el.addEventListener("click", async () => {
        try {
          const seconds = Number(el.dataset.fanCurveDelay);
          const res = await rpc("setFanCurveResponseDelay", { seconds });
          showToast(res?.message || `风扇响应延迟已设为 ${seconds}s`, "success");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.getElementById("btnAddFanCurve")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings || {};
      const curves = (s.fanCurves && s.fanCurves.length ? s.fanCurves : getDefaultFanCurves()).map((c) => ({
        ...c,
        points: (c.points || []).map((p) => ({ ...p }))
      }));
      const base = getActiveFanCurve(s);
      const newId = `custom_${Date.now().toString(36).slice(-4)}`;
      const nextCurve = {
        id: newId,
        name: `自定义曲线 ${curves.length + 1}`,
        points: (base.points || []).map((p) => ({ ...p }))
      };
      curves.push(nextCurve);
      await rpc("saveFanCurves", { curves, activeCurveId: newId, activate: true });
      showToast(`已新建并启用「${nextCurve.name}」`, "success");
    });

    document.getElementById("btnDelFanCurve")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings || {};
      const curves = (s.fanCurves || []).filter((c) => c.id !== s.activeFanCurveId);
      if (curves.length === 0) return;
      await rpc("saveFanCurves", { curves, activeCurveId: curves[0].id, activate: s.fanMode === "curve" });
      showToast("已删除当前风扇曲线", "info");
    });

    document.querySelectorAll("[data-curve-node-adj]").forEach((el) => {
      el.addEventListener("click", async () => {
        const [idxStr, field, deltaStr] = el.dataset.curveNodeAdj.split(":");
        const idx = Number(idxStr);
        const delta = Number(deltaStr);
        const s = state.snapshot?.settings || {};
        const curves = (s.fanCurves && s.fanCurves.length ? s.fanCurves : getDefaultFanCurves()).map((c) => ({
          ...c,
          points: (c.points || []).map((p) => ({ ...p }))
        }));
        const cur = curves.find((c) => c.id === s.activeFanCurveId) || curves[0];
        if (!cur || !cur.points[idx]) return;
        if (field === "tempC") {
          cur.points[idx].tempC = Math.max(25, Math.min(95, cur.points[idx].tempC + delta));
        } else {
          cur.points[idx].fanPercent = Math.max(20, Math.min(100, cur.points[idx].fanPercent + delta));
        }
        cur.points.sort((a, b) => a.tempC - b.tempC);
        await rpc("saveFanCurves", { curves, activeCurveId: cur.id, activate: false });
      });
    });

    document.getElementById("btnTogglePowerAdv")?.addEventListener("click", () => {
      state.powerAdvancedOpen = !state.powerAdvancedOpen;
      render();
    });
    document.getElementById("btnToggleCurveNodes")?.addEventListener("click", () => {
      state.fanNodesOpen = !state.fanNodesOpen;
      render();
    });
    document.getElementById("btnToggleCpuAdv")?.addEventListener("click", () => {
      state.cpuAdvancedOpen = !state.cpuAdvancedOpen;
      render();
    });

    document.querySelectorAll("[data-ui-layout]").forEach((el) => {
      el.addEventListener("click", async () => {
        const layoutId = el.dataset.uiLayout === "cockpit" ? "cockpit" : "bento";
        syncLayoutDom(layoutId);
        if (state.snapshot?.settings) state.snapshot.settings.uiLayout = layoutId;
        render();
        await rpc("setUiLayout", { layout: layoutId });
        const meta = UI_LAYOUTS.find((l) => l.id === layoutId);
        showToast(`已切换布局风格：${meta?.label || layoutId}`, "info");
      });
    });

    document.querySelectorAll("[data-ui-theme]").forEach((el) => {
      el.addEventListener("click", async () => {
        const themeId = el.dataset.uiTheme || "aurora";
        syncThemeDom(themeId);
        if (state.snapshot?.settings) state.snapshot.settings.uiTheme = themeId;
        render();
        await rpc("setUiTheme", { theme: themeId });
        const meta = UI_THEMES.find((t) => t.id === themeId);
        showToast(`已切换界面皮肤：${meta?.label || themeId}`, "info");
      });
    });

    document.querySelectorAll("[data-ui-lang]").forEach((el) => {
      el.addEventListener("click", async () => {
        const nextPref = window.HD_I18N
          ? window.HD_I18N.normalizePref(el.dataset.uiLang || "auto")
          : (el.dataset.uiLang || "auto");
        if (state.snapshot?.settings) {
          state.snapshot.settings.uiLanguage = nextPref;
        }
        const effective = syncLanguageDom(nextPref, state.snapshot?.systemLanguage);
        render();
        pushThemeToActivePluginFrame(true);
        try {
          if (state.snapshot?.settings) {
            await rpc("saveSettings", { ...state.snapshot.settings, uiLanguage: nextPref });
          } else {
            await rpc("setUiLanguage", { language: nextPref });
          }
        } catch (err) {
          showToast(err.message || "操作失败", "error");
          return;
        }
        const toastMsg = nextPref === "auto"
          ? (effective === "en-US" ? "Language: System Default (English)" : "已切换界面语言：跟随系统 (简体中文)")
          : (nextPref === "en-US" ? "Interface language set to English" : "已切换界面语言：简体中文");
        showToast(toastMsg, "info");
      });
    });

    viewRoot.querySelectorAll("[data-exp-mode]").forEach((el) => {
      el.addEventListener("click", async () => {
        const mode = el.dataset.expMode || "auto";
        try {
          const res = await rpc("setAppExperienceMode", { mode });
          if (mode === "desktop" || mode === "coexist") {
            state.audioMixerOpen = true;
            state._audioAutoFetched = true;
            refreshAudioSessions(true);
          }
          showToast(res?.message || "已切换设备运行模式", "success");
        } catch (err) {
          showToast(err.message || "切换运行模式失败", "error");
        }
      });
    });

    document.getElementById("btnSwitchExpMode")?.addEventListener("click", () => {
      navigateToSettings("system");
    });

    document.getElementById("btnQamOpenModeSettings")?.addEventListener("click", () => {
      rpc("showConsole", { tab: "controls", subtab: "system" });
    });

    document.getElementById("btnQamToDesktopHotkeys")?.addEventListener("click", () => {
      rpc("showConsole", { tab: "controls", subtab: "gamepad" });
    });

    document.getElementById("btnCoexistGoGyro")?.addEventListener("click", () => {
      navigateToSettings("gamepad");
    });

    document.getElementById("btnDesktopQuickFridge")?.addEventListener("click", async () => {
      try {
        const res = await rpc("runToolboxAction", { action: "toggle_fridge", fromQam: false });
        if (res?.message) showToast(res.message, res.ok ? "success" : "warn");
      } catch (err) {
        showToast(err.message || "游戏冰箱操作失败", "error");
      }
    });

    document.getElementById("swGameFridgeHotkey")?.addEventListener("click", async () => {
      const cur = state.snapshot?.settings?.enableGameFridgeHotkey !== false;
      try {
        const res = await rpc("setEnableGameFridgeHotkey", { enabled: !cur });
        showToast(res?.message || "已更新游戏冰箱快捷键设置", "info");
      } catch (err) {
        showToast(err.message || "操作失败", "error");
      }
    });

    document.querySelectorAll("[data-power-btn-hibernate]").forEach((el) => {
      el.addEventListener("click", async () => {
        const hibernate = el.dataset.powerBtnHibernate === "true";
        try {
          const res = await rpc("setPowerButtonHibernate", { hibernate });
          showToast(res?.message || "已更新电源键动作", "success");
        } catch (err) {
          showToast(err.message || "修改电源键行为失败", "error");
        }
      });
    });

    document.getElementById("btnToggleStandbyNet")?.addEventListener("click", async () => {
      const currentlyOff = state.snapshot?.powerStandbySettings?.standbyNetworkEnabled === false;
      try {
        const res = await rpc("setStandbyNetworkEnabled", { enabled: currentlyOff });
        showToast(res?.message || "已更新待机联网策略", "success");
      } catch (err) {
        showToast(err.message || "修改待机联网策略失败", "error");
      }
    });

    const saveBatteryCarePatch = async (patch) => {
      try {
        const res = await rpc("setBatteryCareSettings", patch);
        showToast(res?.message || "已保存电池养护设置", "success");
      } catch (err) {
        showToast(err.message || "保存电池养护设置失败", "error");
      }
    };

    document.getElementById("swBatteryReminder")?.addEventListener("click", () => {
      const cur = !!state.snapshot?.settings?.batteryChargeReminderEnabled;
      saveBatteryCarePatch({ reminderEnabled: !cur });
    });

    viewRoot.querySelectorAll("[data-batt-reminder-pct]").forEach((el) => {
      el.addEventListener("click", () => {
        const pct = Number(el.dataset.battReminderPct || 80);
        saveBatteryCarePatch({ reminderEnabled: true, reminderPercent: pct });
      });
    });

    document.getElementById("swBatteryPlayProtect")?.addEventListener("click", () => {
      const cur = !!state.snapshot?.settings?.batteryPlayProtectEnabled;
      saveBatteryCarePatch({ playProtectEnabled: !cur });
    });

    viewRoot.querySelectorAll("[data-batt-protect-temp]").forEach((el) => {
      el.addEventListener("click", () => {
        const tempC = Number(el.dataset.battProtectTemp || 82);
        saveBatteryCarePatch({ playProtectEnabled: true, playProtectMaxTempC: tempC });
      });
    });

    document.getElementById("btnGoBatteryCare")?.addEventListener("click", () => {
      state.tab = "monitor";
      state.focusIndex = 0;
      render();
      setTimeout(() => {
        document.querySelector(".battery-care-card")?.scrollIntoView({ behavior: "smooth", block: "center" });
      }, 60);
    });

    document.getElementById("btnBatteryRebootBios")?.addEventListener("click", () => {
      const modal = document.getElementById("modalBackdrop");
      const title = document.getElementById("modalTitle");
      const sub = document.getElementById("modalSubtitle");
      const body = document.getElementById("modalBody");
      if (!modal || !title || !sub || !body) return;

      title.textContent = "重启进入 BIOS 设置 80% 硬件限充";
      sub.textContent = "GPD Win 5 的硬件级充电截止上限与旁路直供由主板 BIOS 固件直接管理";
      body.innerHTML = `
        <div style="display:flex;flex-direction:column;gap:12px;">
          <div class="cw-group" style="padding:12px 14px;display:flex;flex-direction:column;gap:6px;font-size:12px;line-height:1.6;">
            <strong>操作路径（进入 BIOS 后仅需 3 步）：</strong>
            <span>1. 切换到顶部 <code>Main</code> 标签页</span>
            <span>2. 找到 <code>Battery Full Charge Settings</code>（电池满充上限）并选择 <strong>80%</strong></span>
            <span>3. 按 <code>F4</code> 保存退出并重启进入 Windows，此后插电充到 80% 自动切换硬件旁路直供</span>
          </div>
          <div style="font-size:11.5px;color:var(--text-secondary);">⚠️ 请先保存所有未保存的游戏存档与文档再点击下方确认重启。</div>
          <div style="display:flex;justify-content:flex-end;gap:8px;">
            <button id="btnBiosCancel" class="btn btn-sm" data-focusable="true">暂不重启</button>
            <button id="btnBiosConfirmReboot" class="btn btn-sm btn-primary" data-focusable="true">确认重启进 BIOS</button>
          </div>
        </div>
      `;
      body.querySelector("#btnBiosCancel")?.addEventListener("click", () => {
        modal.classList.add("hidden");
        applySpatialFocus();
      });
      body.querySelector("#btnBiosConfirmReboot")?.addEventListener("click", async () => {
        try {
          const res = await rpc("rebootToBiosForChargeLimit", { confirmed: true });
          showToast(res?.message || "正在重启进入 BIOS...", res?.ok ? "success" : "warn");
          if (res?.ok) modal.classList.add("hidden");
        } catch (err) {
          showToast(err.message || "重启进入 BIOS 失败", "error");
        }
      });
      localizeSubtree(modal);
      modal.classList.remove("hidden");
    });

    document.getElementById("btnApplyGameCompat")?.addEventListener("click", async () => {
      const active = getActiveGame();
      if (!active) return;
      try {
        const res = await rpc("applyGameCompatPreset", { gameId: active.id });
        if (res?.config) {
          state.config = { ...state.config, ...res.config };
          state.selectedPresetId = res.presetId || "custom";
          state._userModifiedConfig = true;
          render();
        }
        showToast(res?.message || "已套用社区实测参数", "success");
      } catch (err) {
        showToast(err.message || "套用实测参数失败", "error");
      }
    });

    document.getElementById("btnToggleAudioMixer")?.addEventListener("click", () => {
      state.audioMixerOpen = !state.audioMixerOpen;
      if (state.audioMixerOpen) {
        refreshAudioSessions(false);
      } else {
        render();
      }
    });

    document.getElementById("btnRefreshAudioMixer")?.addEventListener("click", () => {
      refreshAudioSessions(false);
    });

    document.querySelectorAll("[data-app-mute-pid]").forEach((el) => {
      el.addEventListener("click", async () => {
        const pid = Number(el.dataset.appMutePid);
        const nextMuted = el.dataset.appMuted !== "1";
        const item = (state.audioSessions || []).find((s) => s.pid === pid);
        if (item) item.isMuted = nextMuted;
        render();
        try {
          await rpc("setAudioSessionMute", { pid, muted: nextMuted });
        } catch {
          refreshAudioSessions(true);
        }
      });
    });

    document.querySelectorAll("[data-app-vol-pid]").forEach((el) => {
      const pid = Number(el.dataset.appVolPid);
      const onSlide = (flush) => {
        const val = Math.max(0, Math.min(100, Number(el.value) || 0));
        const lbl = document.querySelector(`[data-app-vol-label="${pid}"]`);
        if (lbl) lbl.textContent = `${val}%`;
        const item = (state.audioSessions || []).find((s) => s.pid === pid);
        if (item) item.volumePercent = val;
        scheduleCoalescedControl(`appvol_${pid}`, () => rpc("setAudioSessionVolume", { pid, volumePercent: val }), flush ? 0 : 40, flush);
      };
      el.addEventListener("pointerdown", () => { state.isDraggingRange = true; });
      el.addEventListener("pointerup", () => { state.isDraggingRange = false; state.dragCooldownUntil = Date.now() + 260; });
      el.addEventListener("input", () => onSlide(false));
      el.addEventListener("change", () => onSlide(true));
    });

    const installHwSvcHandler = async () => {
      try {
        showToast("正在请求一次性管理员授权并检查 PawnIO 驱动...");
        const res = await rpc("installHardwareService", {});
        showToast(res?.message || "底层硬件服务已启用", res?.ok === false ? "warn" : "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    };
    document.getElementById("btnInstallHwSvc")?.addEventListener("click", installHwSvcHandler);
    document.getElementById("btnRetryPawnIoSvc")?.addEventListener("click", installHwSvcHandler);
    document.getElementById("btnOpenPawnIo")?.addEventListener("click", async () => {
      try {
        await rpc("openPawnIoDownload", {});
        showToast("已打开官方 PawnIO 驱动下载页，安装后重启电脑即可直控功耗", "info");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.getElementById("btnToggleGpdSvc")?.addEventListener("click", async () => {
      try {
        const running = !!state.snapshot?.systemControl?.hardwareService?.gpdServiceRunning;
        const res = await rpc("toggleGpdService", { paused: running });
        showToast(res?.message || "已完成服务切换", "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.querySelectorAll("[data-cpu-max-mhz]").forEach((el) => {
      el.addEventListener("click", async () => {
        const mhz = Number(el.dataset.cpuMaxMhz);
        await applySys("setCpuMaxFreq", { mhz }, mhz === 0 ? "CPU 频率上限已恢复不限" : `CPU 最大频率已限为 ${(mhz / 1000).toFixed(1)} GHz`);
      });
    });

    const patchSteadyEco = async (patch, showFeedback = true) => {
      try {
        const res = await rpc("setSteadyEco", patch);
        if (showFeedback && res?.message) {
          showToast(res.message, res.steadyEcoActive ? "success" : "info");
        }
      } catch (err) {
        showToast(err.message, "error");
      }
    };

    document.querySelectorAll("[data-steady-mode]").forEach((el) => {
      el.addEventListener("click", () => {
        patchSteadyEco({ mode: el.dataset.steadyMode }, true);
      });
    });

    document.querySelectorAll("[data-steady-epp]").forEach((el) => {
      el.addEventListener("click", () => {
        const epp = Number(el.dataset.steadyEpp);
        patchSteadyEco({ cpuEpp: epp }, false);
        showToast(`稳帧净空 EPP 能效偏置已设为 ${epp}`, "info");
      });
    });

    document.getElementById("swSteadyCpu")?.addEventListener("click", () => {
      const s = state.snapshot?.settings || {};
      patchSteadyEco({ cpuEnabled: !(s.steadyEcoCpuEnabled !== false) }, false);
    });
    document.getElementById("swSteadyBg")?.addEventListener("click", () => {
      const s = state.snapshot?.settings || {};
      patchSteadyEco({ backgroundEnabled: !(s.steadyEcoBackgroundEnabled !== false) }, false);
    });
    document.getElementById("swSteadyPer")?.addEventListener("click", () => {
      const s = state.snapshot?.settings || {};
      patchSteadyEco({ peripheralEnabled: !(s.steadyEcoPeripheralEnabled !== false) }, false);
    });

    document.querySelectorAll("[data-steady-sub]").forEach((el) => {
      el.addEventListener("click", () => {
        const key = el.dataset.steadySub;
        const s = state.snapshot?.settings || {};
        if (key === "cpuEnabled") {
          patchSteadyEco({ cpuEnabled: !(s.steadyEcoCpuEnabled !== false) }, false);
        } else if (key === "backgroundEnabled") {
          patchSteadyEco({ backgroundEnabled: !(s.steadyEcoBackgroundEnabled !== false) }, false);
        } else if (key === "peripheralEnabled") {
          patchSteadyEco({ peripheralEnabled: !(s.steadyEcoPeripheralEnabled !== false) }, false);
        }
      });
    });

    document.getElementById("btnToggleOfflineWifi")?.addEventListener("click", async () => {
      try {
        const res = await rpc("toggleOfflineWifi", {});
        showToast(res?.message || "已切换离线 Wi-Fi 状态", res?.wifiRadioOff ? "success" : "info");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.querySelectorAll("[data-toolbox]").forEach((el) => {
      el.addEventListener("click", async () => {
        try {
          const res = await rpc("runToolboxAction", { action: el.dataset.toolbox, fromQam: IS_QAM });
          showToast(res?.message || "操作完成", "info");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-custom-app]").forEach((el) => {
      el.addEventListener("click", async () => {
        const id = el.dataset.customApp;
        if (!id) return;
        try {
          const res = await rpc("launchCustomAction", { id, fromQam: IS_QAM });
          showToast(res?.message || "已启动自定义程序", "success");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-open-custom-apps]").forEach((el) => {
      el.addEventListener("click", () => {
        openCustomActionsModal();
      });
    });

    document.querySelectorAll("[data-rtss-limit]").forEach((el) => {
      el.addEventListener("click", async () => {
        const limit = Number(el.dataset.rtssLimit || 0);
        const sysNow = state.snapshot?.systemControl || {};
        if (limit > 0 && sysNow.rtssInstalled && !sysNow.rtssRunning) {
          showToast("正在自动启动 RTSS 并应用全局锁帧...", "info");
        }
        try {
          const res = await rpc("setRtssFpsLimit", { limit, allowInstall: false });
          showToast(
            res?.message || (limit > 0 ? `已开启 RTSS 全局锁帧：${limit} FPS` : "已关闭 RTSS 全局锁帧"),
            res?.ok ? "success" : "warn"
          );
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-rtss-custom]").forEach((el) => {
      el.addEventListener("click", () => {
        openCustomRtssModal();
      });
    });

    document.querySelectorAll("[data-rtss-install]").forEach((el) => {
      el.addEventListener("click", async () => {
        const sysNow = state.snapshot?.systemControl || {};
        showToast(sysNow.rtssInstalled
          ? "正在启动本机 RTSS..."
          : "正在通过 winget 自动安装并启动 RTSS（请留意系统授权弹窗）...", "info");
        try {
          const res = await rpc("ensureRtssReady", {});
          showToast(res?.message || (res?.rtssRunning ? "RTSS 已启动就绪" : "RTSS 暂未就绪"), res?.rtssRunning ? "success" : "warn");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.querySelectorAll("[data-resume-pid]").forEach((el) => {
      el.addEventListener("click", async () => {
        try {
          const res = await rpc("runToolboxAction", { action: "toggle_fridge", pid: Number(el.dataset.resumePid) });
          showToast(res?.message || "已唤醒挂起游戏", "success");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    document.getElementById("btnKillGame")?.addEventListener("click", async () => {
      if (!armKillGame()) return;
      try {
        const res = await rpc("runToolboxAction", { action: "kill_game" });
        showToast(res?.message || "已强关游戏", "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    const toggleMouseMode = async () => {
      const enabled = !state.snapshot?.settings?.gamepadMouseModeEnabled;
      await rpc("setGamepadMouseMode", { enabled });
      showToast(enabled ? "已开启手柄桌面鼠标模式" : "已关闭手柄桌面鼠标模式", enabled ? "success" : "info");
    };
    document.getElementById("btnToolboxMouse")?.addEventListener("click", toggleMouseMode);
    document.getElementById("swMouseMode")?.addEventListener("click", toggleMouseMode);

    // Per-game performance profile (adjusting Watts or Hz automatically enables & persists the profile)
    const resolveGamePerfTarget = () => (IS_QAM || state.tab === "handheld") ? getRunningGame() : getActiveGame();
    const saveGamePerf = async (patch) => {
      const active = resolveGamePerfTarget();
      if (!active) return;
      const curMap = state.snapshot?.settings?.perGameProfiles || {};
      const existing = curMap[active.id] || {
        gameId: active.id,
        gameName: active.title,
        enabled: false,
        tdpWatts: state.snapshot?.settings?.currentTdpWatts || 25,
        refreshRateHz: 0,
        cpuMaxFreqMhz: 0,
        gyroModeOverride: "",
        gyroSensitivityScale: 1.0
      };
      await rpc("saveGamePerfProfile", { ...existing, ...patch, gameId: active.id, gameName: active.title });
    };
    document.getElementById("swGamePerfEnabled")?.addEventListener("click", () => {
      const active = resolveGamePerfTarget();
      const cur = state.snapshot?.settings?.perGameProfiles?.[active?.id]?.enabled;
      saveGamePerf({ enabled: !cur });
    });
    document.getElementById("btnGamePerfTdpDec")?.addEventListener("click", () => {
      const active = resolveGamePerfTarget();
      const curW = state.snapshot?.settings?.perGameProfiles?.[active?.id]?.tdpWatts || state.snapshot?.settings?.currentTdpWatts || 40;
      saveGamePerf({ enabled: true, tdpWatts: Math.max(8, curW - 1) });
    });
    document.getElementById("btnGamePerfTdpInc")?.addEventListener("click", () => {
      const active = resolveGamePerfTarget();
      const curW = state.snapshot?.settings?.perGameProfiles?.[active?.id]?.tdpWatts || state.snapshot?.settings?.currentTdpWatts || 40;
      saveGamePerf({ enabled: true, tdpWatts: Math.min(120, curW + 1) });
    });
    document.querySelectorAll("[data-game-perf-hz]").forEach((el) => {
      el.addEventListener("click", () => saveGamePerf({ enabled: true, refreshRateHz: Number(el.dataset.gamePerfHz) }));
    });
    document.querySelectorAll("[data-game-perf-gyro]").forEach((el) => {
      el.addEventListener("click", () => saveGamePerf({ enabled: true, gyroModeOverride: el.dataset.gamePerfGyro || "" }));
    });
    viewRoot.querySelectorAll("[data-go-opti], #btnHomeGoOpti").forEach((el) => {
      el.addEventListener("click", () => {
        state.tab = "opti";
        state.optiSubTab = "tune";
        state.focusIndex = 0;
        render();
      });
    });
    document.getElementById("btnHomeGoLibrary")?.addEventListener("click", () => {
      state.tab = "opti";
      state.optiSubTab = "library";
      state.focusIndex = 0;
      render();
    });
    document.getElementById("btnHomeScanGames")?.addEventListener("click", async () => {
      showToast("正在扫描 Steam 与本地游戏库...");
      await rpc("scanGames");
      showToast("游戏库扫描完成", "success");
    });
    document.querySelectorAll("[data-ql-launch]").forEach((el) => {
      el.addEventListener("click", async () => {
        const gameId = el.dataset.qlLaunch;
        const g = (state.snapshot?.games || []).find((x) => x.id === gameId);
        if (!gameId) return;
        try {
          await rpc("launchGame", { gameId });
          showToast(`正在启动 ${g?.title || "游戏"}`, "info");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });

    // Monitor & OSD events
    document.getElementById("btnCycleOsdPos")?.addEventListener("click", async () => {
      const order = ["top-left", "top-center", "top-right"];
      const cur = state.snapshot?.settings?.overlayPosition || "top-center";
      const next = order[(order.indexOf(cur) + 1) % order.length];
      await rpc("setOverlayHud", { position: next });
    });
    document.querySelectorAll("[data-osd-level]").forEach((el) => {
      el.addEventListener("click", async () => {
        await rpc("setOverlayHud", { level: Number(el.dataset.osdLevel) });
      });
    });
    document.querySelectorAll("[data-osd-pos]").forEach((el) => {
      el.addEventListener("click", async () => {
        await rpc("setOverlayHud", { position: el.dataset.osdPos });
      });
    });
    document.querySelectorAll("[data-osd-opacity]").forEach((el) => {
      el.addEventListener("click", async () => {
        await rpc("setOverlayHud", { opacity: Number(el.dataset.osdOpacity) });
      });
    });
    document.querySelectorAll("[data-osd-renderer]").forEach((el) => {
      el.addEventListener("click", async () => {
        const mode = el.dataset.osdRenderer;
        const sysNow = state.snapshot?.systemControl || {};
        if (mode !== "native" && !sysNow.rtssRunning) {
          showToast(sysNow.rtssInstalled
            ? "检测到已安装 RTSS，正在自动启动并接入共享内存..."
            : "未检测到 RTSS，正在自动下载安装并启动（请留意系统授权弹窗）...", "info");
        }
        try {
          const res = await rpc("setOverlayHud", { renderer: mode, autoPrepareRtss: true });
          if (mode === "native") {
            showToast("OSD 已切换为原生悬浮窗模式", "info");
          } else if (res?.rtssRunning) {
            const prefix = mode === "auto_rtss"
              ? "智能回退已就绪（独占全屏自动切 RTSS）"
              : "RTSS 共享内存穿透已启用";
            showToast(res?.launched || res?.installedNow ? `${res.message}` : prefix, "success");
          } else {
            showToast(res?.message || "未检测到 RTSS 运行，暂以原生悬浮窗兜底", "warn");
          }
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });
    document.getElementById("btnEnsureRtss")?.addEventListener("click", async () => {
      const sysNow = state.snapshot?.systemControl || {};
      showToast(sysNow.rtssInstalled
        ? "正在启动本机 RTSS..."
        : "正在通过 winget 自动安装并启动 RTSS（请留意系统授权弹窗）...", "info");
      try {
        const res = await rpc("ensureRtssReady", {});
        showToast(res?.message || (res?.rtssRunning ? "RTSS 已启动就绪" : "RTSS 暂未就绪"), res?.rtssRunning ? "success" : "warn");
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    // Controls & GPD V2 events
    document.getElementById("btnReadGpd")?.addEventListener("click", async () => {
      try {
        const res = await rpc("getGpdController", { forceRefresh: true });
        if (state.snapshot && res) {
          state.snapshot.gpdController = res;
          syncGpdDraft(res);
          state.gpdLoaded = true;
        }
        showToast(res?.statusMessage || "已刷新 GPD 手柄配置", res?.connected ? "success" : "warn");
        render();
      } catch (err) {
        showToast(err.message, "error");
      }
    });
    document.getElementById("btnPickL4")?.addEventListener("click", () => openBackKeyPickerModal("l4"));
    document.getElementById("btnPickR4")?.addEventListener("click", () => openBackKeyPickerModal("r4"));
    document.getElementById("btnToggleControlsAdv")?.addEventListener("click", () => {
      state.controlsAdvancedOpen = !state.controlsAdvancedOpen;
      render();
    });
    document.querySelectorAll("[data-gpd-rumble]").forEach((el) => {
      el.addEventListener("click", () => {
        state.gpdDraft.rumble = Number(el.dataset.gpdRumble);
        render();
      });
    });
    document.getElementById("btnGpdLdzDec")?.addEventListener("click", () => {
      state.gpdDraft.leftDeadzone = Math.max(-10, state.gpdDraft.leftDeadzone - 1);
      render();
    });
    document.getElementById("btnGpdLdzInc")?.addEventListener("click", () => {
      state.gpdDraft.leftDeadzone = Math.min(10, state.gpdDraft.leftDeadzone + 1);
      render();
    });
    document.getElementById("btnGpdRdzDec")?.addEventListener("click", () => {
      state.gpdDraft.rightDeadzone = Math.max(-10, state.gpdDraft.rightDeadzone - 1);
      render();
    });
    document.getElementById("btnGpdRdzInc")?.addEventListener("click", () => {
      state.gpdDraft.rightDeadzone = Math.min(10, state.gpdDraft.rightDeadzone + 1);
      render();
    });
    document.getElementById("swInterceptOsk")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings;
      if (!s) return;
      const next = !(s.interceptPhysicalOskButton !== false);
      await rpc("saveSettings", { ...s, interceptPhysicalOskButton: next });
      showToast(next ? "已开启机身键盘键 (Ctrl+Win+O) 接管" : "已恢复系统默认键盘键响应", "info");
    });
    document.getElementById("swMuteGameGamepad")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings;
      if (!s) return;
      const next = !s.muteGameGamepadInOverlay;
      await rpc("saveSettings", { ...s, muteGameGamepadInOverlay: next });
      showToast(next ? "已开启侧栏期间屏蔽游戏后台手柄输入" : "已关闭游戏后台手柄屏蔽（更兼容《剑星》等游戏）", "info");
    });
    const togglePhysicalMenuQam = async () => {
      const s = state.snapshot?.settings;
      if (!s) return;
      const curOn = s.interceptPhysicalMenuButton !== false;
      const next = !curOn;
      await rpc("saveSettings", { ...s, interceptPhysicalMenuButton: next });
      showToast(next ? "已开启机身切换鼠标键短按呼出快捷侧栏" : "已关闭机身切换鼠标键呼出侧栏", "info");
    };
    document.getElementById("swPhysicalMenuQam")?.addEventListener("click", togglePhysicalMenuQam);
    document.getElementById("swInterceptMenuBtn")?.addEventListener("click", togglePhysicalMenuQam);
    document.getElementById("swInterceptGuideBtn")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings;
      if (!s) return;
      const next = !s.interceptGuideMenuButton;
      await rpc("saveSettings", { ...s, interceptGuideMenuButton: next });
      showToast(next ? "已开启手柄 Menu / Guide 键短按呼出侧栏" : "已关闭手柄 Menu / Guide 键接管", "info");
    });

    // Built-in IMU Gyroscope events (Console + QAM Tab 4)
    const commitGyroPatch = async (patch, deferSave = false, toastMsg = null) => {
      if (!state.snapshot) state.snapshot = {};
      if (!state.snapshot.settings) state.snapshot.settings = {};
      const nextGyro = { ...getGyroSettings(), ...patch };
      state.snapshot.settings.gyro = nextGyro;
      try {
        const res = await rpc("updateGyroSettings", { ...patch, deferSave });
        if (res?.gyro && state.snapshot?.settings) state.snapshot.settings.gyro = res.gyro;
        if (res?.gyroStatus && state.snapshot) state.snapshot.gyroStatus = res.gyroStatus;
        if (toastMsg) showToast(toastMsg, "info");
        if (!deferSave && !state.isDraggingRange) render();
      } catch (err) {
        showToast(err.message || "保存陀螺仪设置失败", "error");
      }
    };
    const scheduleGyroSliderPatch = (patch) => {
      if (state.gyroSaveTimer) clearTimeout(state.gyroSaveTimer);
      state.gyroSaveTimer = setTimeout(() => {
        state.gyroSaveTimer = null;
        commitGyroPatch(patch, true);
      }, 45);
    };
    const updateGyroRangeCssPct = (el) => {
      if (!el) return;
      const min = Number(el.min) || 0;
      const max = Number(el.max) || 100;
      const val = Number(el.value) || 0;
      const pct = max > min ? ((val - min) / (max - min)) * 100 : 0;
      el.style.setProperty("--pct", `${Math.max(0, Math.min(100, pct)).toFixed(1)}%`);
    };

    const toggleGyroMouse = async () => {
      const cur = getGyroSettings();
      const nextMouse = !cur.mouseEnabled;
      const mode = composeGyroMode(nextMouse, cur.dsuEnabled);
      const label = formatGyroTargetLabel(cur.aimOutputTarget);
      await commitGyroPatch({ mouseEnabled: nextMouse, mode }, false, nextMouse ? `已开启体感模拟（${label}）` : "已关闭体感模拟");
      syncGyroLivePolling();
    };
    const toggleGyroDsu = async () => {
      const cur = getGyroSettings();
      const nextDsu = !cur.dsuEnabled;
      const mode = composeGyroMode(cur.mouseEnabled, nextDsu);
      await commitGyroPatch({ dsuEnabled: nextDsu, mode }, false, nextDsu ? `已开启模拟器 DSU 服务 (UDP ${cur.dsuPort})` : "已关闭模拟器 DSU 服务");
      syncGyroLivePolling();
    };
    document.getElementById("swGyroMouse")?.addEventListener("click", toggleGyroMouse);
    document.getElementById("swQamGyroMouse")?.addEventListener("click", toggleGyroMouse);
    document.getElementById("swGyroDsu")?.addEventListener("click", toggleGyroDsu);
    document.getElementById("swQamGyroDsu")?.addEventListener("click", toggleGyroDsu);

    document.querySelectorAll("[data-gyro-target]").forEach((el) => {
      el.addEventListener("click", () => {
        const target = el.dataset.gyroTarget || "mouse";
        commitGyroPatch({ aimOutputTarget: target }, false, `体感输出目标已切换为：${formatGyroTargetLabel(target)}`);
      });
    });
    document.getElementById("btnGyroStickPassthrough")?.addEventListener("click", () => {
      const next = !getGyroSettings().stickPassthrough;
      commitGyroPatch({ stickPassthrough: next }, false, next ? "已开启虚拟手柄融合实体按键" : "已切换为轻量仅输出摇杆模式");
    });
    document.getElementById("btnInstallViGEmBus")?.addEventListener("click", async () => {
      if (state.vigemInstalling) return;
      state.vigemInstalling = true;
      render();
      showToast("正在下载官方 ViGEmBus v1.22.0 虚拟手柄驱动...", "info");
      try {
        const res = await rpc("installViGEmBus");
        showToast(res?.message || "已启动 ViGEmBus 安装向导", "success");
      } catch (err) {
        showToast(err.message || "下载 ViGEmBus 驱动失败", "error");
      } finally {
        state.vigemInstalling = false;
        render();
      }
    });
    document.getElementById("btnRefreshViGEm")?.addEventListener("click", async () => {
      try {
        const res = await rpc("refreshViGEmStatus");
        if (res?.gyroStatus && state.snapshot) state.snapshot.gyroStatus = res.gyroStatus;
        showToast(res?.message || "已刷新驱动状态", res?.gyroStatus?.viGEmInstalled ? "success" : "warn");
        render();
      } catch (err) {
        showToast(err.message || "刷新驱动状态失败", "error");
      }
    });
    document.getElementById("btnOpenHidHide")?.addEventListener("click", async () => {
      try {
        const res = await rpc("openHidHideClient");
        showToast(res?.message || "已打开 HidHide", "info");
      } catch (err) {
        showToast(err.message || "打开 HidHide 失败", "error");
      }
    });

    document.querySelectorAll("[data-gyro-behavior]").forEach((el) => {
      el.addEventListener("click", () => commitGyroPatch({ triggerBehavior: el.dataset.gyroBehavior || "hold" }, false));
    });
    document.getElementById("btnQamCycleGyroBehavior")?.addEventListener("click", () => {
      const order = ["hold", "hold_pause", "toggle"];
      const cur = getGyroSettings().triggerBehavior;
      const next = order[(order.indexOf(cur) + 1) % order.length];
      commitGyroPatch({ triggerBehavior: next }, false, `触发方式已切换为：${formatGyroBehaviorLabel(next)}`);
    });
    document.getElementById("btnRecordGyroTrigger")?.addEventListener("click", async () => {
      if (state.gyroRecordingTrigger) {
        state.gyroRecordingTrigger = false;
        await rpc("cancelRecordGyroTrigger").catch(() => {});
        render();
        showToast("已取消体感触发键录制", "info");
        return;
      }
      state.gyroRecordingTrigger = true;
      render();
      showToast("请按下任意手柄按键、L4/R4 或键盘按键作为体感触发键（按 Esc 取消）", "info");
      try {
        await rpc("beginRecordGyroTrigger");
      } catch (err) {
        state.gyroRecordingTrigger = false;
        render();
        showToast(err.message || "无法启动按键录制", "error");
      }
    });
    document.getElementById("btnResetGyroTrigger")?.addEventListener("click", () => {
      commitGyroPatch({ activation: "lt" }, false, "已恢复默认触发键 LT");
    });
    document.querySelectorAll("[data-gyro-act]").forEach((el) => {
      el.addEventListener("click", () => commitGyroPatch({ activation: el.dataset.gyroAct || "lt" }, false));
    });
    document.querySelectorAll("[data-gyro-axis]").forEach((el) => {
      el.addEventListener("click", () => commitGyroPatch({ horizontalAxis: el.dataset.gyroAxis || "yaw" }, false));
    });
    document.getElementById("btnGyroInvertX")?.addEventListener("click", () => {
      commitGyroPatch({ invertX: !getGyroSettings().invertX }, false);
    });
    document.getElementById("btnGyroInvertY")?.addEventListener("click", () => {
      commitGyroPatch({ invertY: !getGyroSettings().invertY }, false);
    });
    document.getElementById("btnGyroSwapXY")?.addEventListener("click", () => {
      commitGyroPatch({ swapXY: !getGyroSettings().swapXY }, false);
    });

    const wireGyroRange = (id, computePatch, updateLabel) => {
      const el = document.getElementById(id);
      if (!el) return;
      const begin = () => {
        state.isDraggingRange = true;
        state.activeSliderDrag = id;
        state.dragCooldownUntil = Date.now() + 900;
      };
      el.addEventListener("pointerdown", begin);
      el.addEventListener("mousedown", begin);
      el.addEventListener("touchstart", begin, { passive: true });
      el.addEventListener("input", () => {
        state.isDraggingRange = true;
        state.activeSliderDrag = id;
        state.dragCooldownUntil = Date.now() + 600;
        const patch = computePatch(Number(el.value));
        updateGyroRangeCssPct(el);
        updateLabel(Number(el.value), patch);
        if (state.snapshot?.settings) {
          state.snapshot.settings.gyro = { ...getGyroSettings(), ...patch };
        }
        scheduleGyroSliderPatch(patch);
      });
      el.addEventListener("change", async () => {
        if (state.gyroSaveTimer) {
          clearTimeout(state.gyroSaveTimer);
          state.gyroSaveTimer = null;
        }
        const patch = computePatch(Number(el.value));
        updateGyroRangeCssPct(el);
        updateLabel(Number(el.value), patch);
        state.isDraggingRange = false;
        state.activeSliderDrag = null;
        state.dragCooldownUntil = Date.now() + 260;
        await commitGyroPatch(patch, false);
      });
    };

    wireGyroRange(
      "gyroSensRange",
      (v) => {
        const cur = getGyroSettings();
        const ratio = cur.sensitivityY / Math.max(0.1, cur.sensitivityX);
        const sx = Math.max(0.2, Math.min(10.0, Math.round(v * 20) / 20));
        const sy = Math.max(0.1, Math.min(15.0, Math.round(sx * ratio * 100) / 100));
        return { sensitivityX: sx, sensitivityY: sy };
      },
      (v) => {
        const valEl = document.getElementById("gyroSensVal");
        if (valEl) valEl.textContent = `${v.toFixed(2)}×`;
      }
    );
    wireGyroRange(
      "gyroRatioRange",
      (v) => {
        const cur = getGyroSettings();
        const ratio = Math.max(0.4, Math.min(1.6, v));
        const sy = Math.max(0.1, Math.min(15.0, Math.round(cur.sensitivityX * ratio * 100) / 100));
        return { sensitivityY: sy };
      },
      (v) => {
        const valEl = document.getElementById("gyroRatioVal");
        if (valEl) valEl.textContent = `${Math.round(v * 100)}%`;
      }
    );
    wireGyroRange(
      "gyroSmoothRange",
      (v) => ({ smoothing: Math.max(0, Math.min(0.85, Math.round(v * 20) / 20)) }),
      (v) => {
        const valEl = document.getElementById("gyroSmoothVal");
        if (valEl) valEl.textContent = `${Math.round(v * 100)}%`;
      }
    );
    wireGyroRange(
      "gyroDeadzoneRange",
      (v) => ({ deadzoneDegPerSec: Math.max(0, Math.min(5.0, Math.round(v * 10) / 10)) }),
      (v) => {
        const valEl = document.getElementById("gyroDeadzoneVal");
        if (valEl) valEl.textContent = `${v.toFixed(1)} °/s`;
      }
    );
    wireGyroRange(
      "gyroAntiDzRange",
      (v) => ({ stickAntiDeadzone: Math.max(0, Math.min(0.45, Math.round(v * 100) / 100)) }),
      (v) => {
        const valEl = document.getElementById("gyroAntiDzVal");
        if (valEl) valEl.textContent = `${Math.round(v * 100)}%`;
      }
    );

    const applyGyroDsuPort = async () => {
      const input = document.getElementById("gyroDsuPortInput");
      if (!input) return;
      const port = Math.max(1024, Math.min(65535, Math.round(Number(input.value) || 26760)));
      input.value = String(port);
      await commitGyroPatch({ dsuPort: port }, false, `Cemuhook DSU 端口已设为 UDP ${port}`);
    };
    document.getElementById("btnGyroDsuApply")?.addEventListener("click", applyGyroDsuPort);
    document.getElementById("gyroDsuPortInput")?.addEventListener("keydown", (e) => {
      if (e.key === "Enter") applyGyroDsuPort();
    });

    document.getElementById("btnGyroCalibrate")?.addEventListener("click", async () => {
      if (state.gyroCalibrating) return;
      state.gyroCalibrating = true;
      render();
      showToast("请将掌机平放桌面保持静止 2 秒，正在采集零漂基准...", "info");
      try {
        const res = await rpc("calibrateGyro");
        if (res?.gyroStatus && state.snapshot) state.snapshot.gyroStatus = res.gyroStatus;
        showToast(res?.message || "陀螺仪零漂校准完成", "success");
      } catch (err) {
        showToast(err.message || "零漂校准失败", "error");
      } finally {
        state.gyroCalibrating = false;
        render();
      }
    });
    document.getElementById("btnMenuKeyDiag")?.addEventListener("click", async () => {
      if (state.menuKeyDiagRunning) return;
      state.menuKeyDiagRunning = true;
      state.menuKeyDiagSecLeft = 5;
      state.menuKeyDiagReport = null;
      render();
      showToast("开始 5 秒抓包：请立即按下需要排查的物理按键（背键 / 手柄 / 键盘 / 切鼠键）", "info");
      const timer = setInterval(() => {
        if (!state.menuKeyDiagRunning) {
          clearInterval(timer);
          return;
        }
        state.menuKeyDiagSecLeft = Math.max(1, (state.menuKeyDiagSecLeft || 1) - 1);
        const btn = document.getElementById("btnMenuKeyDiag");
        if (btn) btn.textContent = `抓包中 (${state.menuKeyDiagSecLeft}s)... 请按待测按键`;
        const ttl = document.querySelector("#menuKeyDiagPanel .diag-capture-title");
        if (ttl) ttl.textContent = `正在监听物理按键原始信号（剩余 ${state.menuKeyDiagSecLeft}s）...`;
      }, 1000);
      try {
        const rep = await rpc("runMenuKeyDiagnostic", { durationMs: 5000 });
        state.menuKeyDiagReport = rep;
        const cnt = rep?.events?.length ?? 0;
        showToast(cnt > 0 ? `抓包完成：共捕获 ${cnt} 条硬件信号` : "抓包完成：5 秒内未检测到信号，请查看状态或复制报告", cnt > 0 ? "success" : "warn");
      } catch (err) {
        showToast(err.message || "信号抓包诊断失败", "error");
      } finally {
        clearInterval(timer);
        state.menuKeyDiagRunning = false;
        state.menuKeyDiagSecLeft = 0;
        render();
      }
    });
    document.getElementById("btnCopyMenuKeyDiag")?.addEventListener("click", async () => {
      const txt = state.menuKeyDiagReport?.copyableReport;
      if (!txt) return;
      try {
        if (navigator.clipboard?.writeText) {
          await navigator.clipboard.writeText(txt);
        } else {
          const ta = document.createElement("textarea");
          ta.value = txt;
          ta.style.position = "fixed";
          ta.style.opacity = "0";
          document.body.appendChild(ta);
          ta.select();
          document.execCommand("copy");
          ta.remove();
        }
        showToast("已复制实体按键诊断报告到剪贴板", "success");
      } catch (err) {
        showToast(`复制失败: ${err.message || err}`, "error");
      }
    });
    document.getElementById("btnClearMenuKeyDiag")?.addEventListener("click", () => {
      state.menuKeyDiagReport = null;
      render();
    });
    document.getElementById("btnTogglePrereleaseCheck")?.addEventListener("click", () => {
      state.appUpdateIncludePrerelease = !state.appUpdateIncludePrerelease;
      render();
    });

    // Settings Center Navigation, Global Download Mirror, Update & Diagnostics, Community
    document.querySelectorAll("[data-settings-sub]").forEach((el) => {
      el.addEventListener("click", () => {
        const nextSub = el.dataset.settingsSub;
        if (SETTINGS_SUB_TABS.includes(nextSub)) {
          state.settingsSubTab = nextSub;
          state.mirrorDropdownOpen = false;
          state.focusIndex = 0;
          render();
        }
      });
    });

    document.getElementById("btnOptiGoSettingsComps")?.addEventListener("click", () => navigateToSettings("components"));

    document.getElementById("btnMirrorSelect")?.addEventListener("click", (e) => {
      e.stopPropagation();
      state.mirrorDropdownOpen = !state.mirrorDropdownOpen;
      render();
    });

    document.querySelectorAll("[data-mirror-preset]").forEach((el) => {
      el.addEventListener("click", async (e) => {
        e.stopPropagation();
        const presetId = el.dataset.mirrorPreset;
        const preset = MIRROR_PRESETS.find((p) => p.id === presetId);
        state.mirrorDropdownOpen = false;
        if (!preset) {
          render();
          return;
        }
        if (preset.id === "custom") {
          state.mirrorCustomOpen = true;
          state.mirrorCustomDraft = state.snapshot?.settings?.pluginDownloadMirrorPrefix || "";
          render();
          return;
        }
        state.mirrorCustomOpen = false;
        try {
          await rpc("setDownloadMirror", { prefix: preset.prefix, preset: preset.id });
          if (state.snapshot?.settings) state.snapshot.settings.pluginDownloadMirrorPrefix = preset.prefix;
          showToast(`下载加速线路已切换为：${preset.label}`, "success");
          render();
        } catch (err) {
          showToast(err.message || "保存下载线路失败", "error");
        }
      });
    });

    document.getElementById("settingsMirrorCustomInput")?.addEventListener("input", (e) => {
      state.mirrorCustomDraft = e.target.value || "";
    });

    document.getElementById("btnSaveSettingsMirror")?.addEventListener("click", async () => {
      const raw = (document.getElementById("settingsMirrorCustomInput")?.value || state.mirrorCustomDraft || "").trim();
      const normalized = raw ? (raw.endsWith("/") ? raw : `${raw}/`) : "";
      try {
        await rpc("setDownloadMirror", { prefix: normalized });
        if (state.snapshot?.settings) state.snapshot.settings.pluginDownloadMirrorPrefix = normalized;
        state.mirrorCustomOpen = false;
        state.mirrorCustomDraft = "";
        showToast(normalized ? `已保存自定义镜像前缀：${normalized}` : "已切换为 GitHub 官方直连", "success");
        render();
      } catch (err) {
        showToast(err.message || "保存镜像前缀失败", "error");
      }
    });

    document.getElementById("btnCancelSettingsMirror")?.addEventListener("click", () => {
      state.mirrorCustomOpen = false;
      state.mirrorCustomDraft = "";
      render();
    });

    document.querySelectorAll("[data-update-channel]").forEach((el) => {
      el.addEventListener("click", () => {
        state.appUpdateIncludePrerelease = el.dataset.updateChannel === "prerelease";
        render();
      });
    });

    document.getElementById("swAutoCheckUpdates")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings;
      if (!s) return;
      const next = s.autoCheckUpdatesOnStartup === false;
      await rpc("saveSettings", { ...s, autoCheckUpdatesOnStartup: next });
      showToast(next ? "已开启启动时自动检测更新" : "已关闭启动时自动检测更新", "info");
    });

    const fetchSanitizedDiagnosticReport = async () => {
      try {
        const res = await rpc("getDiagnosticReport", {});
        if (res?.report) return res.report;
      } catch {
        // Fallback when offline or bridge unavailable
      }
      return buildDiagnosticSummaryText();
    };

    document.getElementById("btnCopyFullDiag")?.addEventListener("click", async () => {
      try {
        const report = await fetchSanitizedDiagnosticReport();
        await copyTextToClipboard(report);
        showToast("已复制完整脱敏诊断信息到剪贴板", "success");
      } catch (err) {
        showToast(`复制失败：${err.message || err}`, "error");
      }
    });

    document.querySelectorAll("[data-run-hw-probe]").forEach((el) => {
      el.addEventListener("click", () => openHardwareCompatProbeModal());
    });

    document.getElementById("btnCopyCompatDiag")?.addEventListener("click", async () => {
      try {
        const report = await fetchSanitizedDiagnosticReport();
        await copyTextToClipboard(report);
        showToast("已复制设备诊断信息，欢迎提交至 GitHub Issues 帮助适配本机背键与风扇", "success");
      } catch (err) {
        showToast(`复制失败：${err.message || err}`, "error");
      }
    });

    document.getElementById("btnLearnQamKey")?.addEventListener("click", async () => {
      if (state.learningQamKey) {
        stopLearnQamCountdown();
        await rpc("cancelLearnQamKey").catch(() => {});
        render();
        showToast("已取消侧栏快捷键学习", "info");
        return;
      }
      stopLearnQamCountdown();
      state.learningQamKey = true;
      state.learnQamSecLeft = 6;
      render();
      showToast("请在 6 秒内按下机身快捷键或键盘组合键（按 Esc 取消）", "info");
      state.learnQamTimer = setInterval(() => {
        if (!state.learningQamKey) {
          stopLearnQamCountdown();
          return;
        }
        state.learnQamSecLeft = Math.max(1, (state.learnQamSecLeft || 1) - 1);
        const btn = document.getElementById("btnLearnQamKey");
        if (btn) btn.textContent = tr(`请按快捷键 (${state.learnQamSecLeft}s)...`);
      }, 1000);
      try {
        await rpc("beginLearnQamKey");
      } catch (err) {
        stopLearnQamCountdown();
        render();
        showToast(err.message || "无法启动快捷键学习", "error");
      }
    });

    document.getElementById("btnResetQamKey")?.addEventListener("click", async () => {
      if (state.learningQamKey) {
        stopLearnQamCountdown();
        await rpc("cancelLearnQamKey").catch(() => {});
      }
      const s = state.snapshot?.settings;
      if (!s) return;
      const def = { modifiers: 3, virtualKey: 0x4F, displayText: "Ctrl + Alt + O" };
      await rpc("saveSettings", { ...s, qamHotkey: def });
      showToast("已恢复默认侧栏快捷键：Ctrl + Alt + O", "success");
    });

    document.getElementById("btnReportIssue")?.addEventListener("click", async () => {
      try {
        const report = await fetchSanitizedDiagnosticReport();
        await copyTextToClipboard(report);
        showToast("已复制脱敏诊断摘要，正在打开 GitHub Issues...", "success");
      } catch {
        // Non-fatal clipboard failure
      }
      try {
        await rpc("openExternalUrl", { url: "https://github.com/Lokilankaaa/HaloDeck/issues/new" });
      } catch (err) {
        showToast(err.message || "无法打开外部链接", "error");
      }
    });

    document.getElementById("btnOpenLogsDir")?.addEventListener("click", async () => {
      try {
        const res = await rpc("openLogsDirectory", {});
        showToast(res?.path ? `已打开日志目录：${res.path}` : "已打开运行日志目录", "info");
      } catch (err) {
        showToast(err.message || "无法打开日志目录", "error");
      }
    });

    document.getElementById("btnOpenUserDataDir")?.addEventListener("click", async () => {
      try {
        const res = await rpc("openUserDataDirectory", {});
        showToast(res?.path ? `已打开用户数据目录：${res.path}` : "已打开用户数据目录", "info");
      } catch (err) {
        showToast(err.message || "无法打开用户数据目录", "error");
      }
    });

    document.getElementById("btnOpenComponentsDir")?.addEventListener("click", async () => {
      try {
        const res = await rpc("openComponentsDirectory", {});
        showToast(res?.path ? `已打开组件目录：${res.path}` : "已打开组件目录", "info");
      } catch (err) {
        showToast(err.message || "无法打开组件目录", "error");
      }
    });

    document.querySelectorAll("[data-open-url]").forEach((el) => {
      el.addEventListener("click", async () => {
        const url = el.dataset.openUrl;
        if (!url) return;
        try {
          await rpc("openExternalUrl", { url });
        } catch (err) {
          showToast(err.message || "无法打开外部链接", "error");
        }
      });
    });
    document.getElementById("btnCheckAppUpdate")?.addEventListener("click", async () => {
      if (state.appUpdateChecking) return;
      state.appUpdateChecking = true;
      render();
      try {
        const res = await rpc("checkAppUpdate", { includePrerelease: !!state.appUpdateIncludePrerelease });
        showToast(res?.message || "检查更新完成", res?.update?.hasUpdate ? "success" : "info");
      } catch (err) {
        showToast(err.message || "检查更新失败", "error");
      } finally {
        state.appUpdateChecking = false;
        render();
      }
    });
    document.getElementById("btnApplyAppUpdate")?.addEventListener("click", async () => {
      if (state.appUpdateProgress) return;
      const upd = state.snapshot?.latestUpdate;
      const targetVer = upd?.latestVersion || "";
      state.appUpdateProgress = { version: targetVer, percent: 0, status: "downloading" };
      render();
      showToast(
        targetVer
          ? `已在后台开始下载 v${targetVer}，下载期间可自由切换页面`
          : "已在后台开始下载更新，下载期间可自由切换页面",
        "info"
      );
      try {
        const res = await rpc("downloadAndApplyAppUpdate", { includePrerelease: !!state.appUpdateIncludePrerelease });
        if (res && res.ok === false) {
          state.appUpdateProgress = null;
          render();
        }
        showToast(res?.message || "正在重启并应用更新...", res?.ok ? "success" : "warn");
      } catch (err) {
        state.appUpdateProgress = null;
        showToast(err.message || "下载或应用更新失败", "error");
        render();
      }
    });
    document.getElementById("btnOpenUpdateNotes")?.addEventListener("click", async () => {
      const url = state.snapshot?.latestUpdate?.htmlUrl || "https://github.com/Lokilankaaa/HaloDeck/releases";
      try {
        await rpc("openExternalUrl", { url });
      } catch (err) {
        showToast(err.message, "error");
      }
    });
    document.getElementById("swBackButtonHotkeys")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings;
      if (!s) return;
      const next = !s.enableBackButtonHotkeys;
      await rpc("saveSettings", { ...s, enableBackButtonHotkeys: next });
      showToast(next ? "已开启背键 F14–F16 快捷呼出接管" : "已释放背键 F14–F16，游戏可直接使用原生背键", "info");
    });
    document.getElementById("btnResetGamepadCombos")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings;
      if (!s) return;
      if (state.recordingTarget) {
        state.recordingTarget = null;
        await rpc("cancelRecordGamepadCombo");
      }
      await rpc("saveSettings", {
        ...s,
        consoleGamepadCombo: { buttons: ["BACK", "LB"] },
        qamGamepadCombo: { buttons: ["BACK", "RB"] },
        osdGamepadCombo: { buttons: ["BACK", "Y"] },
        insertGamepadCombo: { buttons: ["BACK", "START"] },
        consoleHotkey: { modifiers: 6, virtualKey: 0x4F, displayText: "Ctrl + Shift + O" },
        qamHotkey: { modifiers: 3, virtualKey: 0x4F, displayText: "Ctrl + Alt + O" },
        osdHotkey: { modifiers: 3, virtualKey: 0x4D, displayText: "Ctrl + Alt + M" },
        insertHotkey: { modifiers: 3, virtualKey: 0x49, displayText: "Ctrl + Alt + I" }
      });
      showToast("已恢复默认手柄组合键（Select+LB 主界面 / Select+RB 侧栏）与键盘热键", "success");
    });
    document.getElementById("btnTestOsk")?.addEventListener("click", async () => {
      try {
        const res = await rpc("runToolboxAction", { action: "osk", fromQam: IS_QAM });
        showToast(res?.message || "已切换屏幕键盘", "info");
      } catch (err) {
        showToast(err.message, "error");
      }
    });
    document.getElementById("btnQamToConsoleControls")?.addEventListener("click", () => {
      rpc("showConsole", { tab: "controls" });
    });
    document.getElementById("btnResetGpdFactory")?.addEventListener("click", async () => {
      if (state.gpdSaving) return;
      state.gpdSaving = true;
      render();
      try {
        const res = await rpc("saveGpdController", {
          l4Key: 0,
          r4Key: 0,
          l4Combo: null,
          r4Combo: null,
          rumble: 1,
          leftDeadzone: 0,
          rightDeadzone: 0
        });
        if (res && state.snapshot) {
          state.snapshot.gpdController = res;
          syncGpdDraft(res);
        }
        showToast("已恢复背键原厂默认（L4/R4 清空为 NC，震动=弱，死区=0）", "success");
      } catch (err) {
        showToast(err.message, "error");
      } finally {
        state.gpdSaving = false;
        render();
      }
    });
    document.getElementById("btnUpgradeLegacyFnBackKeys")?.addEventListener("click", async () => {
      if (state.gpdSaving) return;
      if (state.gpdDraft.l4Key === 0x0069 && (!state.gpdDraft.l4Combo || state.gpdDraft.l4Combo.length === 0)) state.gpdDraft.l4Key = 0x006D;
      if (state.gpdDraft.l4Key === 0x006A && (!state.gpdDraft.l4Combo || state.gpdDraft.l4Combo.length === 0)) state.gpdDraft.l4Key = 0x006E;
      if (state.gpdDraft.r4Key === 0x0069 && (!state.gpdDraft.r4Combo || state.gpdDraft.r4Combo.length === 0)) state.gpdDraft.r4Key = 0x006D;
      if (state.gpdDraft.r4Key === 0x006A && (!state.gpdDraft.r4Combo || state.gpdDraft.r4Combo.length === 0)) state.gpdDraft.r4Key = 0x006E;
      document.getElementById("btnSaveGpd")?.click();
    });
    document.getElementById("btnSaveGpd")?.addEventListener("click", async () => {
      if (state.gpdSaving) return;
      state.gpdSaving = true;
      render();
      try {
        const l4Combo = Array.isArray(state.gpdDraft.l4Combo) ? normalizeComboCodesList(state.gpdDraft.l4Combo) : [];
        const r4Combo = Array.isArray(state.gpdDraft.r4Combo) ? normalizeComboCodesList(state.gpdDraft.r4Combo) : [];
        const l4Single = l4Combo.length === 1 ? l4Combo[0] : (l4Combo.length >= 2 ? null : (state.gpdDraft.l4Key >= 0 ? state.gpdDraft.l4Key : null));
        const r4Single = r4Combo.length === 1 ? r4Combo[0] : (r4Combo.length >= 2 ? null : (state.gpdDraft.r4Key >= 0 ? state.gpdDraft.r4Key : null));
        const res = await rpc("saveGpdController", {
          l4Key: l4Single,
          r4Key: r4Single,
          l4Combo: l4Combo.length >= 2 ? l4Combo : null,
          r4Combo: r4Combo.length >= 2 ? r4Combo : null,
          rumble: state.gpdDraft.rumble,
          leftDeadzone: state.gpdDraft.leftDeadzone,
          rightDeadzone: state.gpdDraft.rightDeadzone
        });
        if (res && state.snapshot) {
          state.snapshot.gpdController = res;
          syncGpdDraft(res);
        }
        showToast(res?.statusMessage || "已应用背键与震动到手柄", "success");
      } catch (err) {
        showToast(err.message, "error");
      } finally {
        state.gpdSaving = false;
        render();
      }
    });

    // Hotkeys & Settings
    document.getElementById("btnRecordConsoleCombo")?.addEventListener("click", () => startRecordCombo("console"));
    document.getElementById("btnRecordQamCombo")?.addEventListener("click", () => startRecordCombo("qam"));
    document.getElementById("btnRecordOsdCombo")?.addEventListener("click", () => startRecordCombo("osd"));
    document.getElementById("btnRecordInsCombo")?.addEventListener("click", () => startRecordCombo("insert"));
    document.getElementById("btnClearConsoleCombo")?.addEventListener("click", () => clearGamepadCombo("console"));
    document.getElementById("btnClearQamCombo")?.addEventListener("click", () => clearGamepadCombo("qam"));
    document.getElementById("btnClearOsdCombo")?.addEventListener("click", () => clearGamepadCombo("osd"));
    document.getElementById("btnClearInsCombo")?.addEventListener("click", () => clearGamepadCombo("insert"));

    document.getElementById("btnHotkeyConsole")?.addEventListener("click", async () => {
      const choices = [
        { modifiers: 6, virtualKey: 0x4F, displayText: "Ctrl + Shift + O" },
        { modifiers: 3, virtualKey: 0x48, displayText: "Ctrl + Alt + H" },
        { modifiers: 0, virtualKey: 0x7B, displayText: "F12" },
        { modifiers: 0, virtualKey: 0, displayText: "已关闭" }
      ];
      const s = state.snapshot.settings;
      const curIdx = choices.findIndex((c) => c.displayText === s.consoleHotkey?.displayText);
      const next = choices[(curIdx + 1) % choices.length];
      await rpc("saveSettings", { ...s, consoleHotkey: next });
      showToast(next.virtualKey === 0 ? "已取消前端主界面键盘热键" : `前端主界面键盘热键已切换为 ${next.displayText}`, next.virtualKey === 0 ? "info" : "success");
    });

    document.getElementById("btnHotkeyQam")?.addEventListener("click", async () => {
      const choices = [
        { modifiers: 3, virtualKey: 0x4F, displayText: "Ctrl + Alt + O" },
        { modifiers: 6, virtualKey: 0x4F, displayText: "Ctrl + Shift + O" },
        { modifiers: 3, virtualKey: 0x51, displayText: "Ctrl + Alt + Q" },
        { modifiers: 0, virtualKey: 0, displayText: "已关闭" }
      ];
      const s = state.snapshot.settings;
      const curIdx = choices.findIndex((c) => c.displayText === s.qamHotkey?.displayText);
      const next = choices[(curIdx + 1) % choices.length];
      await rpc("saveSettings", { ...s, qamHotkey: next });
      showToast(next.virtualKey === 0 ? "已取消快捷侧栏键盘热键" : `QAM 键盘热键已切换为 ${next.displayText}`, next.virtualKey === 0 ? "info" : "success");
    });

    document.getElementById("btnHotkeyOsd")?.addEventListener("click", async () => {
      const choices = [
        { modifiers: 3, virtualKey: 0x4D, displayText: "Ctrl + Alt + M" },
        { modifiers: 6, virtualKey: 0x4D, displayText: "Ctrl + Shift + M" },
        { modifiers: 0, virtualKey: 0x79, displayText: "F10" },
        { modifiers: 0, virtualKey: 0, displayText: "已关闭" }
      ];
      const s = state.snapshot.settings;
      const curIdx = choices.findIndex((c) => c.displayText === s.osdHotkey?.displayText);
      const next = choices[(curIdx + 1) % choices.length];
      await rpc("saveSettings", { ...s, osdHotkey: next });
      showToast(next.virtualKey === 0 ? "已取消 OSD 键盘热键" : `OSD 键盘热键已切换为 ${next.displayText}`, next.virtualKey === 0 ? "info" : "success");
    });

    document.getElementById("btnHotkeyIns")?.addEventListener("click", async () => {
      const choices = [
        { modifiers: 3, virtualKey: 0x49, displayText: "Ctrl + Alt + I" },
        { modifiers: 6, virtualKey: 0x49, displayText: "Ctrl + Shift + I" },
        { modifiers: 0, virtualKey: 0x7A, displayText: "F11" },
        { modifiers: 0, virtualKey: 0, displayText: "已关闭" }
      ];
      const s = state.snapshot.settings;
      const curIdx = choices.findIndex((c) => c.displayText === s.insertHotkey?.displayText);
      const next = choices[(curIdx + 1) % choices.length];
      await rpc("saveSettings", { ...s, insertHotkey: next });
      showToast(next.virtualKey === 0 ? "已取消菜单键盘热键" : `菜单键盘热键已切换为 ${next.displayText}`, next.virtualKey === 0 ? "info" : "success");
    });

    document.getElementById("setFullscreenBoot")?.addEventListener("click", async () => {
      const s = state.snapshot.settings;
      await rpc("saveSettings", { ...s, launchConsoleFullscreen: !s.launchConsoleFullscreen });
    });
    document.getElementById("setAutoInject")?.addEventListener("click", async () => {
      const s = state.snapshot.settings;
      await rpc("saveSettings", { ...s, backgroundAutoInjectEnabled: !s.backgroundAutoInjectEnabled });
    });
    document.getElementById("setStartup")?.addEventListener("click", async () => {
      const s = state.snapshot.settings;
      await rpc("saveSettings", { ...s, launchAtWindowsStartup: !s.launchAtWindowsStartup });
    });
    document.getElementById("swRunAsAdmin")?.addEventListener("click", async () => {
      const s = state.snapshot?.settings;
      if (!s) return;
      const next = !s.runAsAdministrator;
      await rpc("saveSettings", { ...s, runAsAdministrator: next });
      if (next && !state.snapshot?.isElevated) {
        showToast("已开启默认管理员权限运行；点击「立即提权重启」即可立即生效", "info");
      } else {
        showToast(next ? "已开启默认管理员权限运行（开机自启将自动使用免 UAC 计划任务）" : "已关闭默认管理员权限运行，下次启动恢复普通权限", "info");
      }
    });
    document.getElementById("btnRelaunchAdmin")?.addEventListener("click", async () => {
      try {
        // On-demand single-session elevation (persist: false) so normal launches remain non-elevated and Steam Big Picture friendly.
        const res = await rpc("relaunchAsAdmin", { persist: false });
        if (res?.message) showToast(res.message, res.ok ? "success" : "warn");
      } catch (err) {
        showToast(err.message, "error");
      }
    });
    document.getElementById("btnRunAutoInject")?.addEventListener("click", async () => {
      const ev = await rpc("runAutoInjectNow");
      showToast(`后台自动注入检查完成（处理 ${ev?.length || 0} 项）`, "success");
    });

    // Display / Audio / CPU system controls (used across Handheld & QAM)
    document.querySelectorAll("[data-refresh-hz]").forEach((el) => {
      el.addEventListener("click", () => {
        const raw = el.dataset.refreshHz;
        if (raw === "drr") {
          const ceilingHz = state.snapshot?.systemControl?.dynamicCeilingHz || 120;
          const baseHz = Math.round(ceilingHz / 2);
          applySys("setRefreshRate", { hz: ceilingHz, dynamic: true }, `已开启系统动态刷新率 (${baseHz}–${ceilingHz}Hz · VRR 自适应)`);
          return;
        }
        const hz = Number(raw);
        const supportsDrr = !!(state.snapshot?.systemControl?.dynamicRefreshSupported);
        const toastMsg = supportsDrr && hz >= 100
          ? `已锁定固定 ${hz}Hz（点选「动态」可恢复系统 DRR）`
          : `屏幕刷新率已切换为 ${hz}Hz`;
        applySys("setRefreshRate", { hz, dynamic: false }, toastMsg);
      });
    });
    document.querySelectorAll("[data-res-mode]").forEach((el) => {
      el.addEventListener("click", () => {
        const resolution = el.dataset.resMode;
        applySys("setResolution", { resolution }, `系统分辨率已切换为 ${formatResShort(resolution)}`);
      });
    });
    document.querySelectorAll("[data-cpu-boost]").forEach((el) => {
      el.addEventListener("click", () => {
        const mode = el.dataset.cpuBoost;
        const label = mode === "off" ? "关睿频省电" : mode === "efficient" ? "高效平衡" : "满血积极";
        applySys("setCpuBoost", { mode }, `CPU 睿频已切换为 ${label}`);
      });
    });
    const setBrightnessSmooth = (pct, immediateFlush = false) => {
      const clamped = Math.max(5, Math.min(100, Math.round(pct)));
      updateBrightnessUiImmediate(clamped);
      scheduleCoalescedControl("bright", () => rpc("setBrightness", { percent: clamped }), immediateFlush ? 0 : 35, immediateFlush);
    };
    const setVolumeSmooth = (pct, immediateFlush = false) => {
      const clamped = Math.max(0, Math.min(100, Math.round(pct)));
      updateVolumeUiImmediate(clamped, false);
      scheduleCoalescedControl("vol", () => rpc("setVolume", { percent: clamped }), immediateFlush ? 0 : 35, immediateFlush);
    };

    const brightRange = document.getElementById("brightRange");
    brightRange?.addEventListener("input", () => setBrightnessSmooth(Number(brightRange.value), false));
    brightRange?.addEventListener("change", () => setBrightnessSmooth(Number(brightRange.value), true));
    document.getElementById("brightDec")?.addEventListener("click", () => {
      const cur = state.snapshot?.systemControl?.brightnessPercent ?? 70;
      setBrightnessSmooth(cur - 5, true);
    });
    document.getElementById("brightInc")?.addEventListener("click", () => {
      const cur = state.snapshot?.systemControl?.brightnessPercent ?? 70;
      setBrightnessSmooth(cur + 5, true);
    });

    const volRange = document.getElementById("volRange");
    volRange?.addEventListener("input", () => setVolumeSmooth(Number(volRange.value), false));
    volRange?.addEventListener("change", () => setVolumeSmooth(Number(volRange.value), true));
    document.getElementById("volDec")?.addEventListener("click", () => {
      const cur = state.snapshot?.systemControl?.volumePercent ?? 50;
      setVolumeSmooth(cur - 5, true);
    });
    document.getElementById("volInc")?.addEventListener("click", () => {
      const cur = state.snapshot?.systemControl?.volumePercent ?? 50;
      setVolumeSmooth(cur + 5, true);
    });
    document.getElementById("btnToggleMute")?.addEventListener("click", () => {
      const muted = !!state.snapshot?.systemControl?.isMuted;
      applySys("setMute", { muted: !muted });
    });
    document.getElementById("btnSysEnableVrr")?.addEventListener("click", async () => {
      try {
        const res = await rpc("enableWindowedVrr");
        if (state.snapshot) state.snapshot.vrrWindowedEnabled = true;
        showToast(res?.message || "已开启 Win11 窗口化 VRR 优化", "success");
        render();
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    // OptiScaler Sub-navigation
    document.querySelectorAll("[data-opti-sub]").forEach((el) => {
      el.addEventListener("click", () => {
        state.optiSubTab = el.dataset.optiSub;
        state.focusIndex = 0;
        render();
      });
    });

    // OptiScaler Tune / Library / Components events
    document.querySelectorAll("[data-preset]").forEach((el) => {
      el.addEventListener("click", () => applyPreset(el.dataset.preset));
    });
    document.querySelectorAll("[data-sr-mode]").forEach((el) => {
      el.addEventListener("click", () => {
        syncSrModeConfig(el.dataset.srMode);
        render();
      });
    });
    document.querySelectorAll("[data-fg-type]").forEach((el) => {
      el.addEventListener("click", () => {
        state.selectedPresetId = "custom";
        state._userModifiedConfig = true;
        state.config.fgType = el.dataset.fgType;
        render();
      });
    });
    document.querySelectorAll("[data-xefg-mult]").forEach((el) => {
      el.addEventListener("click", () => {
        state.selectedPresetId = "custom";
        state._userModifiedConfig = true;
        state.config.xeFgMultiplier = Math.min(4, Math.max(2, parseInt(el.dataset.xefgMult, 10) || 2));
        render();
      });
    });
    document.getElementById("swXeFgDmfg")?.addEventListener("click", () => {
      state.selectedPresetId = "custom";
      state._userModifiedConfig = true;
      state.config.xeFgDynamicMfg = !state.config.xeFgDynamicMfg;
      render();
    });
    document.querySelectorAll("[data-xefg-dmfg-fps]").forEach((el) => {
      el.addEventListener("click", () => {
        state.selectedPresetId = "custom";
        state._userModifiedConfig = true;
        const val = parseInt(el.dataset.xefgDmfgFps, 10) || 0;
        state.config.xeFgDynamicTargetFps = val >= 10 ? val : 0;
        render();
      });
    });
    document.getElementById("btnInstallMissingComps")?.addEventListener("click", () => {
      installMissingComponentsForCurrentConfig();
    });
    document.getElementById("btnGoMissingComps")?.addEventListener("click", () => {
      navigateToSettings("components");
    });
    document.getElementById("btnQamGoMissingComps")?.addEventListener("click", () => {
      rpc("showConsole", { tab: "controls", subtab: "components" });
    });
    document.querySelectorAll("[data-fps-limit]").forEach((el) => {
      el.addEventListener("click", async () => {
        const lim = parseInt(el.dataset.fpsLimit, 10) || 0;
        state.selectedPresetId = "custom";
        state._userModifiedConfig = true;
        state.config.framerateLimit = lim;
        render();

        const active = getActiveGame();
        if (active && active.isInjected) {
          try {
            const res = await rpc("applyOptiFramerateLimit", { gameId: active.id, limit: lim });
            showToast(res?.message || (lim > 0 ? `已写入 OptiScaler.ini 锁帧 ${lim} FPS` : "已关闭超分锁帧"), res?.ok ? "success" : "warn");
          } catch (err) {
            showToast(err.message, "error");
          }
        } else {
          showToast(
            lim > 0 ? `已预设超分锁帧 ${lim} FPS，点击「一键注入」写入游戏后生效` : "已关闭超分锁帧（不限帧）",
            "info"
          );
        }
      });
    });
    document.querySelectorAll("[data-opti-fps-custom]").forEach((el) => {
      el.addEventListener("click", () => {
        openCustomOptiFpsModal(el.dataset.optiFpsCustom || "framerateLimit");
      });
    });
    document.getElementById("btnOpenCompatBrowser")?.addEventListener("click", () => {
      openCompatCatalogModal();
    });
    document.querySelectorAll("[data-open-wiki-url]").forEach((el) => {
      el.addEventListener("click", async () => {
        const url = el.dataset.openWikiUrl || "";
        if (!url) return;
        try { await rpc("openExternalUrl", { url }); } catch (err) { showToast(err.message, "error"); }
      });
    });
    document.querySelectorAll("[data-vsync-mode]").forEach((el) => {
      el.addEventListener("click", () => {
        state.selectedPresetId = "custom";
        state._userModifiedConfig = true;
        state.config.vsyncMode = el.dataset.vsyncMode;
        render();
      });
    });
    document.getElementById("btnEnableVrr")?.addEventListener("click", async () => {
      try {
        const res = await rpc("enableWindowedVrr", {});
        if (state.snapshot) state.snapshot.vrrWindowedEnabled = true;
        showToast(res?.message || "已开启窗口化 VRR", "success");
        render();
      } catch (err) {
        showToast(err.message, "error");
      }
    });
    document.querySelectorAll("[data-fg-input]").forEach((el) => {
      el.addEventListener("click", () => {
        state.selectedPresetId = "custom";
        state._userModifiedConfig = true;
        state.config.fgInputMode = el.dataset.fgInput;
        render();
      });
    });
    document.querySelectorAll("[data-proxy-dll]").forEach((el) => {
      el.addEventListener("click", () => {
        const val = el.dataset.proxyDll;
        state.selectedPresetId = "custom";
        state._userModifiedConfig = true;
        state.config.proxyDllName = val === "dxgi" ? "dxgi.dll" : val === "version" ? "version.dll" : val;
        render();
      });
    });
    document.getElementById("swFakenvapi")?.addEventListener("click", () => {
      state.selectedPresetId = "custom";
      state._userModifiedConfig = true;
      state.config.enableFakenvapi = !state.config.enableFakenvapi;
      render();
    });
    document.getElementById("swWatermark")?.addEventListener("click", () => {
      state.selectedPresetId = "custom";
      state._userModifiedConfig = true;
      state.config.fsr4Watermark = !state.config.fsr4Watermark;
      render();
    });
    document.getElementById("swOptiPatcher")?.addEventListener("click", () => {
      state.selectedPresetId = "custom";
      state._userModifiedConfig = true;
      state.config.enableOptiPatcher = !state.config.enableOptiPatcher;
      render();
    });
    document.getElementById("swSpoofDxgi")?.addEventListener("click", () => {
      state.selectedPresetId = "custom";
      state._userModifiedConfig = true;
      state.config.spoofDxgi = !state.config.spoofDxgi;
      render();
    });
    document.getElementById("btnToggleAdvanced")?.addEventListener("click", () => {
      state.advancedOpen = !state.advancedOpen;
      render();
      if (state.advancedOpen) {
        requestAnimationFrame(() => {
          const tr = document.querySelector(".tune-right");
          if (tr) tr.scrollTop = tr.scrollHeight;
        });
      }
    });
    document.getElementById("btnExpandPagefile")?.addEventListener("click", async () => {
      try {
        const res = await rpc("expandPagefile", {});
        if (res?.memoryHealth && state.snapshot) state.snapshot.memoryHealth = res.memoryHealth;
        showToast(res?.message || "已扩容虚拟内存分页文件，请重启后生效", "success");
        render();
      } catch (err) {
        showToast(err.message, "error");
      }
    });

    document.querySelectorAll("[data-select-game]").forEach((el) => {
      el.addEventListener("click", async (e) => {
        if (e.target?.closest?.("[data-remove-custom-game], [data-edit-cover]")) return;
        state._userModifiedConfig = false;
        await rpc("selectRunningFallback", { gameId: el.dataset.selectGame });
        if (IS_QAM) {
          state.qamTab = "opti";
          state.qamOptiSubView = "tune";
          state.focusIndex = 0;
        }
        syncConfigFromActiveGame(state.snapshot);
        render();
      });
    });

    document.getElementById("btnOpenConsoleGamePicker")?.addEventListener("click", () => {
      state.tab = "opti";
      state.optiSubTab = "library";
      state.focusIndex = 0;
      render();
    });

    document.getElementById("btnLibBackToTune")?.addEventListener("click", () => {
      state.tab = "opti";
      state.optiSubTab = "tune";
      state.focusIndex = 0;
      render();
    });

    document.querySelectorAll("[data-lib-layout]").forEach((el) => {
      el.addEventListener("click", () => {
        state.libraryLayout = el.dataset.libLayout || "posters";
        state.focusIndex = 0;
        render();
      });
    });

    document.getElementById("btnQamOpenGamePicker")?.addEventListener("click", () => {
      state.qamOptiSubView = "games";
      state.focusIndex = 0;
      render();
    });

    document.getElementById("btnQamBackToTune")?.addEventListener("click", () => {
      state.qamOptiSubView = "tune";
      state.focusIndex = 0;
      render();
    });

    document.getElementById("btnQamRescan")?.addEventListener("click", async () => {
      showToast("正在扫描已安装游戏...");
      await rpc("scanGames");
      showToast("游戏列表已刷新", "success");
    });

    document.getElementById("btnInject")?.addEventListener("click", () => executeInject(false));
    document.getElementById("btnInjectRestart")?.addEventListener("click", () => executeInject(true));
    document.getElementById("btnRestore")?.addEventListener("click", () => executeRestore());
    document.getElementById("btnSendInsert")?.addEventListener("click", () => rpc("sendInsertKey"));
    document.getElementById("btnToggleLiveFg")?.addEventListener("click", () => rpc("toggleLiveFg"));

    document.getElementById("btnLaunchGame")?.addEventListener("click", async () => {
      const g = getActiveGame();
      if (!g) return;
      try {
        await rpc("launchGame", { gameId: g.id });
        showToast(`正在启动 ${g.title}`, "info");
      } catch (err) {
        showToast(err.message, "error");
      }
    });
    document.getElementById("btnOpenFolder")?.addEventListener("click", () => {
      const g = getActiveGame();
      if (g) rpc("openFolder", { path: g.targetRenderDirectory });
    });
    document.getElementById("btnInspectLog")?.addEventListener("click", openDiagnosticsModal);

    // Library
    const searchInput = document.getElementById("libSearchInput");
    searchInput?.addEventListener("input", (e) => {
      state.searchQuery = e.target.value;
      const cursor = searchInput.selectionStart;
      render();
      const nextInput = document.getElementById("libSearchInput");
      if (nextInput) {
        nextInput.focus();
        nextInput.setSelectionRange(cursor, cursor);
      }
    });
    document.querySelectorAll("[data-lib-filter]").forEach((el) => {
      el.addEventListener("click", () => {
        state.libraryFilter = el.dataset.libFilter;
        state.focusIndex = 0;
        render();
      });
    });
    document.querySelectorAll("[data-open-game]").forEach((el) => {
      el.addEventListener("click", async (e) => {
        if (e.target?.closest?.("[data-edit-cover], [data-remove-custom-game]")) return;
        state._userModifiedConfig = false;
        await rpc("selectRunningFallback", { gameId: el.dataset.openGame });
        state.tab = "opti";
        state.optiSubTab = "tune";
        state.focusIndex = 0;
        syncConfigFromActiveGame(state.snapshot);
        render();
      });
    });
    document.querySelectorAll("[data-edit-cover]").forEach((el) => {
      el.addEventListener("click", (e) => {
        e.stopPropagation();
        const gid = el.dataset.editCover;
        if (gid) openGameCoverModal(gid);
      });
    });
    document.querySelectorAll("[data-remove-custom-game]").forEach((el) => {
      el.addEventListener("click", (e) => {
        e.stopPropagation();
        const gid = el.dataset.removeCustomGame;
        if (gid) openRemoveCustomGameModal(gid);
      });
    });
    document.getElementById("btnEditGameCover")?.addEventListener("click", () => {
      const g = getActiveGame();
      if (g) openGameCoverModal(g.id);
    });
    document.getElementById("btnRemoveActiveCustomGame")?.addEventListener("click", () => {
      const g = getActiveGame();
      if (g && isCustomGame(g)) openRemoveCustomGameModal(g.id);
    });
    document.getElementById("btnScanGames")?.addEventListener("click", async () => {
      showToast("正在扫描 Steam 与本地游戏目录...");
      await rpc("scanGames");
      showToast("游戏库扫描完成", "success");
    });
    const addExeHandler = async () => {
      const entry = await rpc("addCustomGameByBrowse", { pickFolder: false });
      if (entry?.id) {
        await rpc("selectRunningFallback", { gameId: entry.id });
        state.tab = "opti";
        state.optiSubTab = "tune";
        render();
        showToast(`已添加 ${entry.title}，正在自动刮削封面...`, "success");
      }
    };
    document.getElementById("btnAddExeInline")?.addEventListener("click", addExeHandler);
    document.getElementById("btnAddExeLib")?.addEventListener("click", addExeHandler);

    // Components
    document.querySelectorAll("[data-active-slot]").forEach((el) => {
      el.addEventListener("click", async () => {
        const nextSettings = { ...state.snapshot.settings, activeOptiScalerSlot: el.dataset.activeSlot };
        await rpc("saveSettings", nextSettings);
        showToast(`默认核心已切换为 ${el.dataset.activeSlot}`, "success");
      });
    });
    document.getElementById("btnRefreshComps")?.addEventListener("click", async () => {
      showToast("正在从 GitHub 获取最新组件版本...");
      await rpc("refreshComponents");
      const snap = await rpc("getSnapshot");
      applySnapshot(snap);
      showToast("组件目录已刷新", "success");
    });
    document.querySelectorAll("[data-install-comp]").forEach((el) => {
      el.addEventListener("click", async () => {
        const slot = el.dataset.installComp;
        try {
          showToast(`正在下载并校验 ${slot}...`);
          await rpc("installComponent", { slot });
          showToast(`${slot} 安装更新完成`, "success");
        } catch (err) {
          showToast(err.message, "error");
        }
      });
    });
    document.querySelectorAll("[data-import-comp]").forEach((el) => {
      el.addEventListener("click", async () => {
        const slot = el.dataset.importComp;
        const info = await rpc("importComponentFile", { slot });
        if (info) showToast(`已导入 ${slot} 离线包`, "success");
      });
    });
    document.getElementById("btnImportExt")?.addEventListener("click", async () => {
      const ext = await rpc("importCustomExtension");
      if (ext) showToast(`已导入扩展 ${ext.fileName}`, "success");
    });
    (state.snapshot?.customExtensions || []).forEach((ext) => {
      document.getElementById(`ext_${ext.fileName}`)?.addEventListener("click", async () => {
        await rpc("toggleCustomExtension", { fileName: ext.fileName, enabled: !ext.enabled });
      });
    });
    document.querySelectorAll("[data-delete-ext]").forEach((el) => {
      el.addEventListener("click", async () => {
        await rpc("deleteCustomExtension", { fileName: el.dataset.deleteExt });
        showToast("已移除自定义扩展");
      });
    });

    // QAM Footer
    document.getElementById("btnQamShowConsole")?.addEventListener("click", () => rpc("showConsole"));
    document.getElementById("btnQamClose")?.addEventListener("click", () => rpc("hideQam"));
  }

  async function executeInject(restartRunning) {
    const active = getActiveGame();
    if (!active || state.busy) return;
    if (active.antiCheat?.riskLevel === "HighRisk") {
      showToast(`该游戏检测到内核反作弊 (${active.antiCheat.detectedSystems?.join(", ")})，已安全拦截`, "error");
      return;
    }

    const missing = getMissingComponentsForConfig(state.config);
    if (missing.hasMissingCore) {
      showToast("尚未安装 OptiScaler 超分内核，已为你打开「设置 → 组件与许可」", "warn");
      if (IS_QAM) {
        rpc("showConsole", { tab: "controls", subtab: "components" });
      } else {
        navigateToSettings("components");
      }
      return;
    }

    state.busy = true;
    render();
    try {
      const method = restartRunning ? "injectAndRestartGame" : "injectGame";
      const res = await rpc(method, {
        gameId: active.id,
        presetId: state.selectedPresetId,
        config: state.config
      });
      if (res?.success) {
        state._userModifiedConfig = false;
        syncConfigFromActiveGame(state.snapshot);
      }
      showToast(res?.message || "注入完成", res?.success ? "success" : "error");
    } catch (err) {
      showToast(err.message, "error");
    } finally {
      state.busy = false;
      render();
    }
  }

  async function executeRestore() {
    const active = getActiveGame();
    if (!active || state.busy) return;
    state.busy = true;
    render();
    try {
      const res = await rpc("restoreGame", { gameId: active.id });
      if (res?.success) {
        state._userModifiedConfig = false;
        syncConfigFromActiveGame(state.snapshot);
      }
      showToast(res?.message || "已还原至纯净原版", res?.success ? "success" : "info");
    } catch (err) {
      showToast(err.message, "error");
    } finally {
      state.busy = false;
      render();
    }
  }

  async function openDiagnosticsModal() {
    const active = getActiveGame();
    if (!active) return;
    try {
      const data = await rpc("readGameConfigAndLog", { gameId: active.id });
      document.getElementById("modalTitle").textContent = `${active.title} · 注入配置与运行日志`;
      document.getElementById("modalSubtitle").textContent = `渲染目录：${active.targetRenderDirectory}`;
      const body = document.getElementById("modalBody");
      const deployed = data?.manifest?.createdFiles || data?.manifest?.deployedFiles || [];
      const filesLine = deployed.length
        ? `已部署文件 (${deployed.length})：${deployed.join(", ")}`
        : "当前尚未通过 HaloDeck 写入注入清单。";
      body.innerHTML = `
        <div class="pill-badge ${data?.iniExists ? "blue" : ""}" style="align-self:flex-start">${esc(filesLine)}</div>
        <div class="section-label" style="margin-top:4px;"><span>OptiScaler.ini 内容预览</span></div>
        <pre class="code-block">${esc(data?.iniPreview || "尚未生成 OptiScaler.ini（请先点击「一键注入推荐配置」）")}</pre>
        <div class="section-label"><span>OptiScaler.log 最近输出</span></div>
        <pre class="code-block">${esc(data?.logSnippet || "未发现 OptiScaler.log（注入后进入游戏一次即可产生诊断日志）")}</pre>
      `;
      const modal = document.getElementById("modalBackdrop");
      modal.classList.remove("hidden");
      localizeSubtree(modal);
      applySpatialFocus();
    } catch (err) {
      showToast(err.message, "error");
    }
  }

  const activeRecordKeySet = new Set();
  let burstRecordKeySet = new Set();

  function cleanupBackModal() {
    const wasRecording = state.backModal.recordingActive || state.backModal.tab === "record";
    state.backModal.open = false;
    state.backModal.recordingActive = false;
    activeRecordKeySet.clear();
    burstRecordKeySet.clear();
    window.__hoRefreshBackModal = null;
    if (wasRecording) {
      rpc("cancelRecordBackButton").catch(() => {});
    }
    document.getElementById("modalBackdrop")?.classList.add("hidden");
  }

  function applyBackSlotSingle(slot, singleCode) {
    if (slot === "l4") {
      state.gpdDraft.l4Key = singleCode;
      state.gpdDraft.l4Combo = [];
    } else {
      state.gpdDraft.r4Key = singleCode;
      state.gpdDraft.r4Combo = [];
    }
    cleanupBackModal();
    render();
    applySpatialFocus();
    showToast(`已暂存${slot === "l4" ? " L4 " : " R4 "}映射，请点击「应用修改到手柄」写入芯片`, "info");
  }

  function applyBackSlotCombo(slot, codes) {
    const norm = normalizeComboCodesList(codes);
    if (norm.length === 1) {
      applyBackSlotSingle(slot, norm[0]);
      return;
    }
    if (norm.length >= 2) {
      if (slot === "l4") {
        state.gpdDraft.l4Key = 0;
        state.gpdDraft.l4Combo = norm;
      } else {
        state.gpdDraft.r4Key = 0;
        state.gpdDraft.r4Combo = norm;
      }
      cleanupBackModal();
      render();
      applySpatialFocus();
      showToast(`已暂存${slot === "l4" ? " L4 " : " R4 "}组合键（${norm.map(resolveShortHidLabel).join(" + ")}），请点击「应用修改到手柄」写入芯片`, "info");
    }
  }

  function openBackKeyPickerModal(slot) {
    const slotTitle = slot === "l4" ? "L4 左背键" : "R4 右背键";
    const curSingle = slot === "l4" ? state.gpdDraft.l4Key : state.gpdDraft.r4Key;
    const curCombo = slot === "l4" ? [...(state.gpdDraft.l4Combo || [])] : [...(state.gpdDraft.r4Combo || [])];
    const curDesc = resolveBackSlotLabel(curSingle, curCombo);

    activeRecordKeySet.clear();
    burstRecordKeySet.clear();
    state.backModal = {
      open: true,
      slot,
      tab: "single",
      recordingActive: false,
      recordedCodes: curCombo.length ? [...curCombo] : [],
      comboCodes: curCombo.length ? [...curCombo] : (curSingle > 0 ? [curSingle] : [])
    };

    const gpdHw = state.snapshot?.gpdController;
    const hwLabel = slot === "l4" ? (gpdHw?.l4KeyLabel || "未映射") : (gpdHw?.r4KeyLabel || "未映射");
    document.getElementById("modalTitle").textContent = `配置${slotTitle}映射`;
    document.getElementById("modalSubtitle").textContent = `芯片当前：${hwLabel} · 草稿：${curDesc}（选中后请点击「应用到手柄」写入 Flash）`;
    const body = document.getElementById("modalBody");

    const startLiveRecording = () => {
      activeRecordKeySet.clear();
      burstRecordKeySet.clear();
      state.backModal.recordingActive = true;
      state.backModal.recordedCodes = [];
      rpc("beginRecordBackButton").catch(() => {});
      renderModalContent();
    };

    const stopLiveRecording = () => {
      state.backModal.recordingActive = false;
      activeRecordKeySet.clear();
      rpc("cancelRecordBackButton").catch(() => {});
      renderModalContent();
    };

    const quickComboPresets = [
      { label: "Alt + F4 (关闭窗口)", codes: [0x00E2, 0x003D] },
      { label: "Alt + Tab (切换窗口)", codes: [0x00E2, 0x002B] },
      { label: "Win + D (返回桌面)", codes: [0x00E3, 0x0007] },
      { label: "Ctrl + Shift + Esc (任务管理)", codes: [0x00E0, 0x00E1, 0x0029] },
      { label: "Win + Alt + B (HDR 开关)", codes: [0x00E3, 0x00E2, 0x0005] }
    ];

    const renderQuickPresetsRow = () => `
      <div class="gpd-key-group-label" style="margin-top:8px;">掌机常用组合快捷键（一键选用）</div>
      <div class="backkey-picker-grid" style="margin-bottom:6px;">
        ${quickComboPresets.map((p, idx) => `
          <button class="pill-btn small" data-quick-back-combo="${idx}" data-focusable="true">${esc(p.label)}</button>
        `).join("")}
      </div>
    `;

    const renderModalContent = () => {
      const bm = state.backModal;
      const singleSelectedVal = curCombo.length >= 2 ? -999 : curSingle;
      const tabsHtml = `
        <div class="backkey-modal-tabs">
          <button class="pill-btn small ${bm.tab === "single" ? "active" : ""}" data-back-modal-tab="single" data-focusable="true">单键点选</button>
          <button class="pill-btn small ${bm.tab === "record" ? "active" : ""}" data-back-modal-tab="record" data-focusable="true">录制按键 / 组合键</button>
          <button class="pill-btn small ${bm.tab === "combo" ? "active" : ""}" data-back-modal-tab="combo" data-focusable="true">手动组合键</button>
        </div>
      `;

      let tabBody = "";
      if (bm.tab === "single") {
        tabBody = `
          <div class="backkey-picker-section">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:4px;">
              <div class="gpd-key-group-label" style="margin:0;">手柄按键</div>
              <button class="pill-btn small ${singleSelectedVal === 0 ? "active" : ""}" data-pick-back-key="0" data-pick-slot="${slot}" data-focusable="true">恢复原厂 / 清空背键 (NC)</button>
            </div>
            <div class="backkey-picker-grid">
              ${GPD_BACK_GAMEPAD_OPTIONS.map((opt) => `
                <button class="pill-btn small ${singleSelectedVal === opt.value ? "active" : ""}" data-pick-back-key="${opt.value}" data-pick-slot="${slot}" data-focusable="true">${esc(opt.label)}</button>
              `).join("")}
            </div>
          </div>
          ${GPD_FULL_KEYBOARD_GROUPS.map((grp) => `
            <div class="backkey-picker-section">
              <div class="gpd-key-group-label">${esc(grp.title)}</div>
              <div class="full-kb-grid">
                ${grp.keys.map((opt) => `
                  <button class="pill-btn small kb-key-btn ${opt.special ? "is-special-fn" : ""} ${singleSelectedVal === opt.value ? "active" : ""}" data-pick-back-key="${opt.value}" data-pick-slot="${slot}" data-focusable="true">${esc(opt.label)}</button>
                `).join("")}
              </div>
            </div>
          `).join("")}
        `;
      } else if (bm.tab === "record") {
        const recChips = bm.recordedCodes.length
          ? bm.recordedCodes.map((c) => `<span class="combo-chip-pill">${esc(resolveShortHidLabel(c))}</span>`).join(`<span class="keycap-plus">+</span>`)
          : `<span style="font-size:12px;color:var(--text-muted);">${bm.recordingActive ? "等待按键中：可直接同时按下手柄键或键盘组合键..." : "点击下方「开始录制」，按下单键或最多 4 个组合键后松开"}</span>`;
        tabBody = `
          <div class="backkey-picker-section">
            <div class="gpd-key-group-label">实时录制手柄组合或键盘快捷键（最多 4 键）</div>
            <div id="recordStageBox" class="record-stage-box ${bm.recordingActive ? "recording" : ""}">
              <div class="combo-preview-bar">${recChips}</div>
              <div style="font-size:11px;color:${bm.recordingActive ? "#8dc7ff" : "var(--text-muted)"};">
                ${bm.recordingActive ? "● 正在监听物理手柄与键盘输入（按下全部目标键后松开即可自动完成）" : (bm.recordedCodes.length ? `已捕获 ${bm.recordedCodes.length} 键，点击右侧按钮确认使用` : "支持手柄按键/扳机与全键盘按键自由录制")}
              </div>
            </div>
            <div style="display:flex;gap:8px;justify-content:flex-end;flex-wrap:wrap;margin-top:6px;">
              <button id="btnToggleBackRecord" class="btn btn-sm ${bm.recordingActive ? "btn-armed-danger" : ""}" data-focusable="true">${bm.recordingActive ? "停止录制" : (bm.recordedCodes.length ? "重新录制" : "开始录制")}</button>
              <button id="btnApplyRecordedBack" class="btn btn-sm btn-primary" data-focusable="true" ${bm.recordedCodes.length ? "" : "disabled"}>确认录制结果 (${bm.recordedCodes.length} 键)</button>
            </div>
            ${renderQuickPresetsRow()}
          </div>
        `;
      } else {
        const cList = bm.comboCodes || [];
        const comboChips = cList.length
          ? cList.map((c, idx) => `<button class="combo-chip-pill interactive" data-combo-remove-idx="${idx}" title="点击移除" data-focusable="true">${esc(resolveShortHidLabel(c))} ×</button>`).join(`<span class="keycap-plus">+</span>`)
          : `<span style="font-size:11.5px;color:var(--text-muted);">依次点选下方手柄键或全键盘按键，自由拼接最多 4 键组合宏</span>`;
        tabBody = `
          <div class="backkey-picker-section">
            <div class="gpd-key-group-label">自由组合构建器（已选 ${cList.length}/4 键）</div>
            <div id="comboPreviewBar" class="combo-preview-bar">${comboChips}</div>
            <div style="display:flex;gap:8px;justify-content:flex-end;margin-bottom:4px;">
              <button id="btnClearManualCombo" class="btn btn-sm" data-focusable="true" ${cList.length ? "" : "disabled"}>清空已选</button>
              <button id="btnApplyManualCombo" class="btn btn-sm btn-primary" data-focusable="true" ${cList.length ? "" : "disabled"}>确认组合 (${cList.length} 键)</button>
            </div>
            ${renderQuickPresetsRow()}
            <div class="gpd-key-group-label">手柄按键</div>
            <div class="backkey-picker-grid">
              ${GPD_BACK_GAMEPAD_OPTIONS.map((opt) => `
                <button class="pill-btn small ${cList.includes(opt.value) ? "active" : ""}" data-combo-toggle-code="${opt.value}" data-focusable="true">${esc(opt.label)}</button>
              `).join("")}
            </div>
            ${GPD_FULL_KEYBOARD_GROUPS.map((grp) => `
              <div class="gpd-key-group-label" style="margin-top:6px;">${esc(grp.title)}</div>
              <div class="full-kb-grid">
                ${grp.keys.map((opt) => `
                  <button class="pill-btn small kb-key-btn ${opt.special ? "is-special-fn" : ""} ${cList.includes(opt.value) ? "active" : ""}" data-combo-toggle-code="${opt.value}" data-focusable="true">${esc(opt.label)}</button>
                `).join("")}
              </div>
            `).join("")}
          </div>
        `;
      }

      body.innerHTML = tabsHtml + tabBody;

      body.querySelectorAll("[data-back-modal-tab]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const nextTab = btn.dataset.backModalTab;
          if (!nextTab || nextTab === bm.tab) return;
          if (bm.recordingActive) {
            bm.recordingActive = false;
            rpc("cancelRecordBackButton").catch(() => {});
          }
          bm.tab = nextTab;
          if (nextTab === "record") {
            startLiveRecording();
          } else {
            renderModalContent();
          }
        });
      });

      body.querySelectorAll("[data-pick-back-key]").forEach((btn) => {
        btn.addEventListener("click", () => {
          applyBackSlotSingle(slot, Number(btn.dataset.pickBackKey));
        });
      });

      body.querySelectorAll("[data-quick-back-combo]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const preset = quickComboPresets[Number(btn.dataset.quickBackCombo)];
          if (preset?.codes?.length) {
            applyBackSlotCombo(slot, preset.codes);
          }
        });
      });

      document.getElementById("btnToggleBackRecord")?.addEventListener("click", () => {
        if (state.backModal.recordingActive) stopLiveRecording();
        else startLiveRecording();
      });
      document.getElementById("btnApplyRecordedBack")?.addEventListener("click", () => {
        if (state.backModal.recordedCodes.length) {
          applyBackSlotCombo(slot, state.backModal.recordedCodes);
        }
      });

      body.querySelectorAll("[data-combo-remove-idx]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const idx = Number(btn.dataset.comboRemoveIdx);
          if (idx >= 0 && idx < bm.comboCodes.length) {
            bm.comboCodes.splice(idx, 1);
            renderModalContent();
          }
        });
      });

      body.querySelectorAll("[data-combo-toggle-code]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const code = Number(btn.dataset.comboToggleCode);
          const pos = bm.comboCodes.indexOf(code);
          if (pos >= 0) {
            bm.comboCodes.splice(pos, 1);
          } else if (bm.comboCodes.length < 4) {
            bm.comboCodes = normalizeComboCodesList([...bm.comboCodes, code]);
          } else {
            showToast("单个背键最多支持 4 键同时触发", "warn");
          }
          renderModalContent();
        });
      });

      document.getElementById("btnClearManualCombo")?.addEventListener("click", () => {
        bm.comboCodes = [];
        renderModalContent();
      });
      document.getElementById("btnApplyManualCombo")?.addEventListener("click", () => {
        if (bm.comboCodes.length) {
          applyBackSlotCombo(slot, bm.comboCodes);
        }
      });

      localizeSubtree(document.getElementById("modalBackdrop"));
      applySpatialFocus();
    };

    window.__hoRefreshBackModal = renderModalContent;
    document.getElementById("modalBackdrop").classList.remove("hidden");
    state.focusIndex = 0;
    renderModalContent();
  }

  async function startRecordCombo(target) {
    if (state.recordingTarget === target) {
      state.recordingTarget = null;
      await rpc("cancelRecordGamepadCombo");
      render();
      showToast("已取消组合键录制", "info");
      return;
    }
    state.recordingTarget = target;
    render();
    await rpc("beginRecordGamepadCombo");
    showToast("请在手柄上同时按下目标组合键后松开...", "info");
  }

  async function clearGamepadCombo(target) {
    if (!state.snapshot?.settings) return;
    if (state.recordingTarget === target) {
      state.recordingTarget = null;
      await rpc("cancelRecordGamepadCombo");
    }
    const next = { ...state.snapshot.settings };
    const labels = {
      console: "打开主界面",
      qam: "呼出快捷侧栏",
      osd: "切换帧率悬浮窗",
      mouse: "手柄鼠标模式",
      insert: "呼出超分菜单"
    };
    if (target === "console") next.consoleGamepadCombo = { buttons: [] };
    else if (target === "qam") next.qamGamepadCombo = { buttons: [] };
    else if (target === "osd") next.osdGamepadCombo = { buttons: [] };
    else if (target === "mouse") next.mouseModeGamepadCombo = { buttons: [] };
    else if (target === "insert") next.insertGamepadCombo = { buttons: [] };
    await rpc("saveSettings", next);
    const backHint = next.enableBackButtonHotkeys && target !== "mouse"
      ? "（若背键仍触发 F14/F15，请关闭上方「接管背键 F14–F16」开关，或点击「应用到手柄」以新版 V2 协议重写背键）"
      : "";
    showToast(`已取消「${labels[target] || target}」手柄快捷键${backHint}`, "info");
  }

  async function finishGamepadComboRecord(buttons) {
    const target = state.recordingTarget;
    state.recordingTarget = null;
    if (target && buttons?.length && buttons.length < 2) {
      render();
      showToast("为避免占用游戏内单键（如 Start/A/B），全局快捷键请至少同时按下 2 个按键组合", "warn");
      return;
    }
    if (target && buttons?.length >= 2 && state.snapshot?.settings) {
      const next = { ...state.snapshot.settings };
      if (target === "console") next.consoleGamepadCombo = { buttons };
      else if (target === "qam") next.qamGamepadCombo = { buttons };
      else if (target === "osd") next.osdGamepadCombo = { buttons };
      else if (target === "mouse") next.mouseModeGamepadCombo = { buttons };
      else if (target === "insert") next.insertGamepadCombo = { buttons };
      await rpc("saveSettings", next);
      showToast(`已保存手柄组合键：${buttons.join(" + ")}`, "success");
    } else {
      render();
    }
  }

  // ---------------- Spatial Controller & Keyboard Navigation ----------------
  function getFocusableItems() {
    const modal = document.getElementById("modalBackdrop");
    const root = modal && !modal.classList.contains("hidden") ? modal : document;
    return Array.from(root.querySelectorAll('[data-focusable="true"]')).filter((el) => {
      if (el.disabled || el.offsetParent === null) return false;
      const rect = el.getBoundingClientRect();
      return rect.width > 0 && rect.height > 0;
    });
  }

  function applySpatialFocus(shouldScroll = false) {
    document.querySelectorAll(".gp-focused").forEach((el) => el.classList.remove("gp-focused"));
    if (state.lastInputModality !== "gamepad") return;
    const items = getFocusableItems();
    if (!items.length) return;
    if (state.focusIndex >= items.length) state.focusIndex = 0;
    if (state.focusIndex < 0) state.focusIndex = items.length - 1;
    const target = items[state.focusIndex];
    target.classList.add("gp-focused");
    if (shouldScroll) {
      target.scrollIntoView({ block: "nearest", inline: "nearest" });
    }
  }

  function moveSpatial(dir) {
    state.lastInputModality = "gamepad";
    const items = getFocusableItems();
    if (!items.length) return;

    const curr = items[state.focusIndex] || items[0];
    const cr = curr.getBoundingClientRect();
    const cx = cr.left + cr.width / 2;
    const cy = cr.top + cr.height / 2;

    if (dir === "UP" || dir === "DOWN") {
      const inQamBody = IS_QAM && cx > 52;
      const candidates = [];
      items.forEach((cand, idx) => {
        if (idx === state.focusIndex) return;
        const r = cand.getBoundingClientRect();
        const x = r.left + r.width / 2;
        const y = r.top + r.height / 2;
        const dy = y - cy;
        if (dir === "DOWN" && dy <= 8) return;
        if (dir === "UP" && dy >= -8) return;
        const dx = Math.abs(x - cx);
        candidates.push({
          idx,
          samePane: !inQamBody || x > 52,
          score: Math.abs(dy) * 2.2 + dx * 0.75
        });
      });

      const paneCandidates = candidates.filter((c) => c.samePane);
      const pool = paneCandidates.length ? paneCandidates : candidates;
      if (pool.length) {
        pool.sort((a, b) => a.score - b.score);
        state.focusIndex = pool[0].idx;
      } else {
        state.focusIndex = dir === "DOWN" ? 0 : items.length - 1;
      }
      applySpatialFocus(true);
      return;
    }

    const rowTolerance = Math.max(cr.height, 28) * 0.9;
    let sameRowBest = -1;
    let sameRowScore = Infinity;
    let anyBest = -1;
    let anyScore = Infinity;

    items.forEach((cand, idx) => {
      if (idx === state.focusIndex) return;
      const r = cand.getBoundingClientRect();
      const x = r.left + r.width / 2;
      const y = r.top + r.height / 2;
      const dx = x - cx;
      const dy = Math.abs(y - cy);
      if (dir === "RIGHT" && dx <= 4) return;
      if (dir === "LEFT" && dx >= -4) return;
      const score = Math.abs(dx) + dy * 2.4;
      if (dy <= rowTolerance && score < sameRowScore) {
        sameRowScore = score;
        sameRowBest = idx;
      }
      if (score < anyScore) {
        anyScore = score;
        anyBest = idx;
      }
    });

    const bestIdx = sameRowBest !== -1 ? sameRowBest : anyBest;
    if (bestIdx !== -1) state.focusIndex = bestIdx;
    else state.focusIndex = (state.focusIndex + (dir === "RIGHT" ? 1 : -1) + items.length) % items.length;
    applySpatialFocus(true);
  }

  function handleGamepadAction(action) {
    state.lastInputModality = "gamepad";
    const modal = document.getElementById("modalBackdrop");
    const modalOpen = modal && !modal.classList.contains("hidden");

    switch (action) {
      case "UP":
      case "DOWN":
      case "LEFT":
      case "RIGHT":
        if (!modalOpen && state.activePluginId && document.getElementById("activePluginFrame")) {
          forwardGamepadToPluginFrame(action);
        } else {
          moveSpatial(action);
        }
        break;
      case "A": {
        if (!modalOpen && state.activePluginId && document.getElementById("activePluginFrame")) {
          forwardGamepadToPluginFrame("A");
        } else {
          const items = getFocusableItems();
          items[state.focusIndex]?.click();
        }
        break;
      }
      case "B":
        if (modalOpen) {
          if (state.backModal.open) {
            cleanupBackModal();
          } else {
            modal.classList.add("hidden");
          }
          applySpatialFocus();
        } else if (state.mirrorDropdownOpen) {
          state.mirrorDropdownOpen = false;
          render();
        } else if (state.activePluginId) {
          state.activePluginId = null;
          state.focusIndex = 0;
          render();
        } else if (!IS_QAM && state.tab === "plugins") {
          state.tab = "handheld";
          state.focusIndex = 0;
          render();
        } else if (!IS_QAM && state.tab === "opti" && state.optiSubTab === "library") {
          state.optiSubTab = "tune";
          state.focusIndex = 0;
          render();
        } else if (state.advancedOpen && !IS_QAM) {
          state.advancedOpen = false;
          render();
        } else if (IS_QAM && state.qamTab === "opti" && state.qamOptiSubView === "games") {
          state.qamOptiSubView = "tune";
          state.focusIndex = 0;
          render();
        } else if (IS_QAM) {
          rpc("hideQam");
        }
        break;
      case "X":
        if (!modalOpen && ((state.tab === "opti" && state.optiSubTab === "tune") || (IS_QAM && state.qamTab === "opti"))) {
          executeInject(false);
        }
        break;
      case "Y":
        if (!modalOpen) rpc("sendInsertKey");
        break;
      case "LB":
      case "RB":
        if (!modalOpen) {
          const step = action === "RB" ? 1 : -1;
          if (IS_QAM) {
            state.qamTab = QAM_TABS[(QAM_TABS.indexOf(state.qamTab) + step + QAM_TABS.length) % QAM_TABS.length];
            state.focusIndex = Math.max(0, QAM_TABS.indexOf(state.qamTab));
          } else {
            state.tab = CONSOLE_TABS[(CONSOLE_TABS.indexOf(state.tab) + step + CONSOLE_TABS.length) % CONSOLE_TABS.length];
            state.focusIndex = Math.max(0, CONSOLE_TABS.indexOf(state.tab));
          }
          render();
        }
        break;
      case "START":
        if (IS_QAM) rpc("showConsole");
        break;
    }
  }

  // ---------------- Global Static Listeners & Boot ----------------
  document.querySelectorAll(".tab-btn").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.tab = btn.dataset.nav || "handheld";
      state.activePluginId = null;
      state.focusIndex = Math.max(0, CONSOLE_TABS.indexOf(state.tab));
      render();
    });
  });

  document.querySelectorAll(".qam-rail-btn").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.qamTab = btn.dataset.qamTab || "handheld";
      if (state.qamTab !== "opti") {
        state.qamOptiSubView = "tune";
      }
      if (state.qamTab !== "plugins") {
        state.activePluginId = null;
      }
      state.focusIndex = 0;
      render();
    });
  });

  document.getElementById("topApuChip")?.addEventListener("click", () => {
    state.tab = "monitor";
    state.focusIndex = Math.max(0, CONSOLE_TABS.indexOf("monitor"));
    render();
  });

  document.getElementById("topSysChip")?.addEventListener("click", () => {
    state.tab = "handheld";
    state.focusIndex = 0;
    render();
  });

  document.getElementById("btnLayoutSwitch")?.addEventListener("click", async () => {
    const cur = state.snapshot?.settings?.uiLayout || document.body.dataset.layout || "bento";
    const next = cur === "cockpit" ? "bento" : "cockpit";
    syncLayoutDom(next);
    if (state.snapshot?.settings) state.snapshot.settings.uiLayout = next;
    render();
    await rpc("setUiLayout", { layout: next });
    const meta = UI_LAYOUTS.find((l) => l.id === next);
    showToast(`已切换布局风格：${meta?.label || next}`, "info");
  });

  document.getElementById("btnThemeSwitch")?.addEventListener("click", async () => {
    const cur = state.snapshot?.settings?.uiTheme || document.body.dataset.theme || "aurora";
    const idx = UI_THEMES.findIndex((t) => t.id === cur);
    const next = UI_THEMES[(idx + 1) % UI_THEMES.length];
    syncThemeDom(next.id);
    if (state.snapshot?.settings) state.snapshot.settings.uiTheme = next.id;
    render();
    pushThemeToActivePluginFrame();
    await rpc("setUiTheme", { theme: next.id });
    showToast(`已切换界面皮肤：${next.label}`, "info");
  });

  function renderAppUpdateModalBody() {
    const modal = document.getElementById("modalBackdrop");
    const title = document.getElementById("modalTitle");
    const sub = document.getElementById("modalSubtitle");
    const body = document.getElementById("modalBody");
    if (!modal || !title || !sub || !body) return;

    const curVer = state.snapshot?.appVersion || "0.6.3";
    const upd = state.snapshot?.latestUpdate;
    const hasUpd = !!(upd && upd.hasUpdate);
    const prog = state.appUpdateProgress;
    const includePre = !!state.appUpdateIncludePrerelease;

    title.textContent = "HaloDeck 在线检查与自我更新";
    sub.textContent = `当前版本 v${curVer} · GitHub Releases 安全更新通道（支持断点续传、镜像加速与 SHA-256 校验）`;
    const cachedMb = upd?.cachedPartialBytes > 0 ? (upd.cachedPartialBytes / 1048576).toFixed(1) : null;

    body.innerHTML = `
      <div class="update-modal-layout">
        <div class="plugin-detail-head">
          <span class="hh-card-badge">当前版本：v${esc(curVer)}</span>
          ${upd ? `<span class="hh-card-badge ${hasUpd ? "live" : ""}">${hasUpd ? `发现新版：v${esc(upd.latestVersion)}${upd.isPrerelease ? " (测试版)" : ""}` : `最新版本：v${esc(upd.latestVersion)}（已是最新）`}</span>` : `<span class="hh-card-badge">尚未检查</span>`}
          <button id="btnModalTogglePre" class="pill-btn small ${includePre ? "active" : ""}" data-focusable="true">${includePre ? "通道：含测试版 (-rc)" : "通道：仅正式版"}</button>
        </div>

        <div id="appUpdateModalProg" class="plugin-dl-banner ${prog ? "" : "hidden"}">
          ${prog ? (prog.status === "applying" ? "SHA-256 校验通过，正在重启原地更新..." : `正在下载 v${esc(prog.version)} · ${Math.round(prog.percent || 0)}%`) : ""}
        </div>

        ${upd?.releaseNotes ? `
          <div class="update-notes-card">
            <div class="update-notes-title">${esc(upd.title || `v${upd.latestVersion}`)} 更新说明</div>
            <pre class="update-notes-pre">${esc(upd.releaseNotes)}</pre>
          </div>
        ` : `
          <div class="update-notes-card">
            <div class="cw-row-sub">点击下方「立即检查更新」即可获取最新版本；如需切换下载加速线路，可前往「设置 → 更新与诊断」配置全局镜像。</div>
          </div>
        `}

        <div class="update-modal-footer">
          <button id="btnModalCheckAppUpdate" class="btn" data-focusable="true" ${state.appUpdateChecking ? "disabled" : ""}>${state.appUpdateChecking ? "检查中..." : "立即检查更新"}</button>
          ${hasUpd && upd.downloadUrl ? `<button id="btnModalApplyAppUpdate" class="btn btn-primary" data-focusable="true" ${prog ? "disabled" : ""}>${prog ? "更新中..." : (cachedMb ? `继续下载并更新 v${esc(upd.latestVersion)} (已缓存 ${cachedMb} MB)` : `一键下载并更新 v${esc(upd.latestVersion)}`)}</button>` : ""}
          <button id="btnModalOpenReleases" class="btn" data-focusable="true">前往 Release 页面 ↗</button>
        </div>
      </div>
    `;
    body.scrollTop = 0;
    localizeSubtree(modal);

    document.getElementById("btnModalTogglePre")?.addEventListener("click", async () => {
      state.appUpdateIncludePrerelease = !state.appUpdateIncludePrerelease;
      renderAppUpdateModalBody();
      await runAppUpdateCheck(true);
    });
    document.getElementById("btnModalCheckAppUpdate")?.addEventListener("click", () => runAppUpdateCheck(true));
    document.getElementById("btnModalApplyAppUpdate")?.addEventListener("click", async () => {
      if (state.appUpdateProgress) return;
      const upd = state.snapshot?.latestUpdate;
      const targetVer = upd?.latestVersion || "";
      state.appUpdateProgress = { version: targetVer, percent: 0, status: "downloading" };
      syncTopAppVersionChip();
      renderAppUpdateModalBody();
      showToast(
        targetVer
          ? `已在后台开始下载 v${targetVer}，下载期间可自由切换页面`
          : "已在后台开始下载更新，下载期间可自由切换页面",
        "info"
      );
      try {
        const res = await rpc("downloadAndApplyAppUpdate", { includePrerelease: !!state.appUpdateIncludePrerelease });
        if (res && res.ok === false) {
          state.appUpdateProgress = null;
          syncTopAppVersionChip();
          renderAppUpdateModalBody();
        }
        showToast(res?.message || "正在重启并应用更新...", res?.ok ? "success" : "warn");
      } catch (err) {
        state.appUpdateProgress = null;
        syncTopAppVersionChip();
        showToast(err.message || "下载或应用更新失败", "error");
        renderAppUpdateModalBody();
      }
    });
    document.getElementById("btnModalOpenReleases")?.addEventListener("click", async () => {
      const url = state.snapshot?.latestUpdate?.htmlUrl || "https://github.com/Lokilankaaa/HaloDeck/releases";
      try { await rpc("openExternalUrl", { url }); } catch (err) { showToast(err.message, "error"); }
    });
  }

  async function runAppUpdateCheck(refreshModal = false) {
    if (state.appUpdateChecking) return;
    state.appUpdateChecking = true;
    if (refreshModal) renderAppUpdateModalBody();
    else render();
    try {
      const res = await rpc("checkAppUpdate", { includePrerelease: !!state.appUpdateIncludePrerelease });
      if (res?.update && state.snapshot) {
        state.snapshot.latestUpdate = res.update;
      }
      showToast(res?.message || "检查更新完成", res?.update?.hasUpdate ? "success" : "info");
    } catch (err) {
      showToast(err.message || "检查更新失败", "error");
    } finally {
      state.appUpdateChecking = false;
      render();
      if (refreshModal) renderAppUpdateModalBody();
    }
  }

  function buildMonitorQuickFpsChips(sys) {
    const mon = getMonitorRefreshProfile(sys);
    const base = [40, 60, 75, 90, 116, 120, 140, 144, 157, 162, 180, 200, 233, 240, 300, 310, 320, 360];
    const set = new Set(base);
    if (mon.vrrCap >= 30 && mon.vrrCap <= 500) set.add(mon.vrrCap);
    if (mon.activeHz >= 30 && mon.activeHz <= 500) set.add(mon.activeHz);
    if (mon.maxVrrCap >= 30 && mon.maxVrrCap <= 500) set.add(mon.maxVrrCap);
    if (mon.maxHz >= 30 && mon.maxHz <= 500) set.add(mon.maxHz);
    return Array.from(set).sort((a, b) => a - b);
  }

  function openCustomOptiFpsModal(mode = "framerateLimit") {
    const modal = document.getElementById("modalBackdrop");
    if (!modal) return;
    const isDmfg = mode === "dmfg";
    const sysNow = state.snapshot?.systemControl || {};
    const mon = getMonitorRefreshProfile(sysNow);
    const curRaw = isDmfg
      ? (Number(state.config.xeFgDynamicTargetFps) || 0)
      : (Number(state.config.framerateLimit) || 0);
    let val = curRaw >= 15 && curRaw <= 500 ? curRaw : (mon.vrrCap || mon.activeHz || 120);

    const applyCap = async (targetLimit) => {
      const lim = targetLimit <= 0 ? 0 : Math.min(500, Math.max(15, Math.round(targetLimit)));
      state.selectedPresetId = "custom";
      state._userModifiedConfig = true;
      if (isDmfg) {
        state.config.xeFgDynamicTargetFps = lim;
      } else {
        state.config.framerateLimit = lim;
      }
      modal.classList.add("hidden");
      render();
      if (!isDmfg) {
        const active = getActiveGame();
        if (active && active.isInjected) {
          try {
            const res = await rpc("applyOptiFramerateLimit", { gameId: active.id, limit: lim });
            showToast(res?.message || (lim > 0 ? `已写入 OptiScaler.ini 锁帧 ${lim} FPS` : "已关闭超分锁帧"), res?.ok ? "success" : "warn");
            return;
          } catch (err) {
            showToast(err.message, "error");
            return;
          }
        }
      }
      showToast(
        isDmfg
          ? (lim > 0 ? `已设置 DMFG 目标帧率：${lim} FPS（记得点击「一键注入」生效）` : "已恢复 DMFG 自动贴合屏幕刷新率")
          : (lim > 0 ? `已设置游戏平滑限帧：${lim} FPS（点击「一键注入」写入游戏后生效）` : "已关闭游戏内平滑限帧（不限帧）"),
        "success"
      );
    };

    const quickList = buildMonitorQuickFpsChips(sysNow);
    const monSummary = mon.name
      ? `主显示器：${mon.name}（当前 ${mon.activeHz}Hz，VRR 推荐 ${mon.vrrCap} FPS）`
      : `当前主屏：${mon.activeHz}Hz（VRR 推荐 ${mon.vrrCap} FPS）`;

    document.getElementById("modalTitle").textContent = isDmfg ? "自定义 DMFG 目标帧率" : "自定义平滑帧率上限 (Reflex / XeLL)";
    document.getElementById("modalSubtitle").textContent = `${monSummary} · 支持 15–500 FPS（降低分辨率可设更高刷新上限）`;
    const body = document.getElementById("modalBody");
    body.innerHTML = `
      <div class="rtss-custom-modal">
        <div class="rtss-custom-hero">
          <button id="btnOptiFpsDec5" class="step-btn" data-focusable="true">−5</button>
          <button id="btnOptiFpsDec1" class="step-btn" data-focusable="true">−1</button>
          <div class="rtss-custom-num-wrap">
            <input id="inpOptiFpsVal" class="rtss-custom-input" type="number" min="15" max="500" step="1" value="${val}" />
            <span class="rtss-custom-unit">FPS</span>
          </div>
          <button id="btnOptiFpsInc1" class="step-btn" data-focusable="true">+1</button>
          <button id="btnOptiFpsInc5" class="step-btn" data-focusable="true">+5</button>
        </div>

        <div class="rtss-custom-slider-wrap">
          <span>15</span>
          <input id="rngOptiFpsVal" class="hh-range" type="range" min="15" max="500" step="1" value="${val}" style="flex:1;" />
          <span>500</span>
        </div>

        <div class="rtss-custom-chips">
          ${quickList.map((n) => `
            <button class="pill-btn small ${val === n ? "active" : ""}" data-opti-chip="${n}" data-focusable="true">${n === mon.vrrCap ? `${n} (VRR)` : n}</button>
          `).join("")}
        </div>

        <div class="custom-app-modal-foot">
          <button id="btnOptiFpsZero" class="btn btn-sm" data-focusable="true">${isDmfg ? "自动贴合 (0)" : "不限帧 (0)"}</button>
          <div style="display:flex;gap:8px;align-items:center;">
            <button id="btnOptiFpsCancel" class="btn btn-sm" data-focusable="true">取消</button>
            <button id="btnOptiFpsApply" class="btn btn-sm btn-primary" data-focusable="true">确定</button>
          </div>
        </div>
      </div>
    `;

    const inp = body.querySelector("#inpOptiFpsVal");
    const rng = body.querySelector("#rngOptiFpsVal");
    const syncUi = (next, updateInput = true) => {
      val = Math.min(500, Math.max(15, Math.round(next)));
      if (updateInput && inp) inp.value = String(val);
      if (rng) rng.value = String(val);
      body.querySelectorAll("[data-opti-chip]").forEach((c) => {
        c.classList.toggle("active", Number(c.dataset.optiChip) === val);
      });
    };

    body.querySelector("#btnOptiFpsDec5")?.addEventListener("click", () => syncUi(val - 5));
    body.querySelector("#btnOptiFpsDec1")?.addEventListener("click", () => syncUi(val - 1));
    body.querySelector("#btnOptiFpsInc1")?.addEventListener("click", () => syncUi(val + 1));
    body.querySelector("#btnOptiFpsInc5")?.addEventListener("click", () => syncUi(val + 5));
    rng?.addEventListener("input", () => syncUi(Number(rng.value)));
    inp?.addEventListener("input", () => {
      const parsed = Number(inp.value);
      if (Number.isFinite(parsed) && parsed >= 15 && parsed <= 500) syncUi(parsed, false);
    });
    inp?.addEventListener("keydown", (e) => {
      if (e.key === "Enter") {
        e.preventDefault();
        const parsed = Number(inp.value);
        applyCap(Number.isFinite(parsed) && parsed > 0 ? parsed : val);
      }
    });
    body.querySelectorAll("[data-opti-chip]").forEach((c) => {
      c.addEventListener("click", () => syncUi(Number(c.dataset.optiChip)));
    });
    body.querySelector("#btnOptiFpsZero")?.addEventListener("click", () => applyCap(0));
    body.querySelector("#btnOptiFpsCancel")?.addEventListener("click", () => {
      modal.classList.add("hidden");
      applySpatialFocus();
    });
    body.querySelector("#btnOptiFpsApply")?.addEventListener("click", () => {
      const parsed = Number(inp?.value);
      applyCap(Number.isFinite(parsed) && parsed >= 15 ? parsed : val);
    });

    localizeSubtree(modal);
    modal.classList.remove("hidden");
  }

  async function openCompatCatalogModal() {
    const modal = document.getElementById("modalBackdrop");
    if (!modal) return;
    const hp = getHwProfile();
    const isNvidiaGpu = hp.gpuVendor === "NVIDIA";

    let catalog = [];
    let curatedCount = 0;
    let wikiCount = 0;
    let updatedAt = "";
    let installedMatchedIds = new Set();
    let filterMode = "all"; // "all" | "installed" | "curated" | "wiki"
    let query = "";
    let pageLimit = 80;
    let syncing = false;

    const body = document.getElementById("modalBody");
    document.getElementById("modalTitle").textContent = "社区实测配置库";
    document.getElementById("modalSubtitle").textContent = "正在加载本地与 OptiScaler 官方 Wiki 兼容列表...";
    body.innerHTML = `<div class="audio-mixer-empty" style="padding:28px;">正在读取配置库...</div>`;
    modal.classList.remove("hidden");

    const loadPayload = (res) => {
      catalog = Array.isArray(res?.entries) ? res.entries : [];
      curatedCount = Number(res?.curatedCount) || 0;
      wikiCount = Number(res?.wikiCount) || 0;
      updatedAt = res?.updatedAt || "";
      installedMatchedIds = new Set(Array.isArray(res?.installedMatchedIds) ? res.installedMatchedIds : []);
    };

    try {
      const res = await rpc("getCompatCatalog", {});
      loadPayload(res);
    } catch (err) {
      showToast(err.message || "读取社区配置库失败", "error");
    }

    const updateHeader = () => {
      document.getElementById("modalTitle").textContent = `社区实测配置库 (${catalog.length} 款)`;
      document.getElementById("modalSubtitle").textContent =
        `精选中文 ${curatedCount} 款 · OptiScaler 官方 Wiki ${wikiCount} 款${updatedAt ? ` · 上次同步 ${updatedAt}` : " · 点击右侧可同步 720+ 官方列表"}`;
    };

    const renderList = () => {
      updateHeader();
      const q = query.trim().toLowerCase();
      let pool = catalog;
      if (filterMode === "installed") {
        pool = catalog.filter((e) => installedMatchedIds.has(e.id));
      } else if (filterMode === "curated") {
        pool = catalog.filter((e) => e.source !== "optiscaler-wiki");
      } else if (filterMode === "wiki") {
        pool = catalog.filter((e) => e.source === "optiscaler-wiki");
      }

      const filtered = q
        ? pool.filter((e) =>
            (e.title || "").toLowerCase().includes(q) ||
            (e.id || "").toLowerCase().includes(q) ||
            (e.recommendedProxyDll || "").toLowerCase().includes(q) ||
            (e.supportedInputs || "").toLowerCase().includes(q) ||
            (e.note || "").toLowerCase().includes(q))
        : pool;

      body.querySelectorAll("[data-compat-filter]").forEach((btn) => {
        btn.classList.toggle("active", btn.dataset.compatFilter === filterMode);
      });
      const countAll = body.querySelector("#compatFilterAll");
      const countInst = body.querySelector("#compatFilterInstalled");
      const countCur = body.querySelector("#compatFilterCurated");
      const countWiki = body.querySelector("#compatFilterWiki");
      if (countAll) countAll.textContent = `全部 (${catalog.length})`;
      if (countInst) countInst.textContent = `已安装匹配 (${installedMatchedIds.size})`;
      if (countCur) countCur.textContent = `精选中文 (${curatedCount})`;
      if (countWiki) countWiki.textContent = `官方 Wiki (${wikiCount})`;

      const listEl = body.querySelector("#compatBrowserList");
      if (!listEl) return;
      if (!filtered.length) {
        listEl.innerHTML = `<div class="audio-mixer-empty">${q ? `未找到匹配「${esc(query)}」的社区词条` : "当前筛选分类暂无条目"}</div>`;
        return;
      }

      const slice = filtered.slice(0, pageLimit);
      const remaining = filtered.length - slice.length;
      listEl.innerHTML = slice.map((e) => {
        const isCaution = e.status === "caution";
        const isNotWorking = e.status === "not_working";
        const isWiki = e.source === "optiscaler-wiki";
        const isInstalled = installedMatchedIds.has(e.id);
        return `
          <div class="compat-browser-card ${isCaution ? "is-caution" : ""}">
            <div class="compat-browser-copy">
              <div class="compat-browser-title">
                <span>${esc(e.title)}</span>
                ${isInstalled ? `<span class="hh-card-badge live">已安装</span>` : ""}
                <span class="hh-card-badge ${isNotWorking || isCaution ? "" : "live"}">${isNotWorking ? "❌ 不兼容" : (isCaution ? "⚠️ 联机注意" : "✅ 已实测")}</span>
                <span class="hh-card-badge">${isWiki ? "官方 Wiki" : "精选中文"}</span>
              </div>
              <div class="compat-param-chips">
                <span class="compat-param-chip accent">代理: ${esc(e.recommendedProxyDll || "dxgi.dll")}</span>
                ${e.supportedInputs ? `<span class="compat-param-chip">输入: ${esc(e.supportedInputs)}</span>` : ""}
                <span class="compat-param-chip">插帧源: ${esc(formatFgInputBadge(e.recommendedFgInput))}</span>
                <span class="compat-param-chip">OptiPatcher: ${isNvidiaGpu ? "N 卡跳过" : (e.enableOptiPatcher === false ? "关" : "开")}</span>
              </div>
              <div class="compat-browser-note">${esc(e.note || "")}</div>
            </div>
            <div style="display:flex;flex-direction:column;gap:5px;flex-shrink:0;">
              <button class="btn btn-sm btn-primary" data-apply-compat-id="${esc(e.id)}" data-focusable="true">参考套用</button>
              ${e.wikiUrl ? `<button class="btn btn-sm" data-modal-wiki-url="${esc(e.wikiUrl)}" data-focusable="true">Wiki ↗</button>` : ""}
            </div>
          </div>
        `;
      }).join("") + (remaining > 0 ? `
        <button id="btnCompatLoadMore" class="btn btn-sm" style="width:100%;" data-focusable="true">加载更多（剩余 ${remaining} 款）</button>
      ` : "");

      listEl.querySelectorAll("[data-apply-compat-id]").forEach((btn) => {
        btn.addEventListener("click", async () => {
          const entryId = btn.dataset.applyCompatId || "";
          try {
            const res = await rpc("applyGameCompatById", { entryId });
            if (res?.config) {
              state.config = { ...DEFAULT_CONFIG, ...res.config };
              state.selectedPresetId = res.presetId || "custom";
              state._userModifiedConfig = true;
            }
            modal.classList.add("hidden");
            render();
            showToast(res?.message || "已参考套用社区实测参数", "success");
          } catch (err) {
            showToast(err.message || "套用失败", "error");
          }
        });
      });

      listEl.querySelectorAll("[data-modal-wiki-url]").forEach((btn) => {
        btn.addEventListener("click", async () => {
          const url = btn.dataset.modalWikiUrl || "";
          if (!url) return;
          try { await rpc("openExternalUrl", { url }); } catch (err) { showToast(err.message, "error"); }
        });
      });

      listEl.querySelector("#btnCompatLoadMore")?.addEventListener("click", () => {
        pageLimit += 120;
        renderList();
      });
    };

    body.innerHTML = `
      <div class="compat-browser-modal">
        <div class="compat-browser-search">
          <input id="inpCompatSearch" class="plugin-text-input" type="text" placeholder="搜索 750+ 游戏名 / 代理 DLL / 输入源（如 DLSS、winmm、Cyberpunk、红色沙漠）..." style="flex:1;" />
          <button id="btnSyncCompatWiki" class="btn btn-sm btn-primary" data-focusable="true">↻ 同步官方 Wiki</button>
          <button id="btnCompatClose" class="btn btn-sm" data-focusable="true">关闭</button>
        </div>
        <div class="compat-filter-bar">
          <button id="compatFilterAll" class="pill-btn small active" data-compat-filter="all" data-focusable="true">全部 (${catalog.length})</button>
          <button id="compatFilterInstalled" class="pill-btn small" data-compat-filter="installed" data-focusable="true">已安装匹配 (${installedMatchedIds.size})</button>
          <button id="compatFilterCurated" class="pill-btn small" data-compat-filter="curated" data-focusable="true">精选中文 (${curatedCount})</button>
          <button id="compatFilterWiki" class="pill-btn small" data-compat-filter="wiki" data-focusable="true">官方 Wiki (${wikiCount})</button>
        </div>
        <div id="compatBrowserList" class="compat-browser-list"></div>
      </div>
    `;

    body.querySelector("#inpCompatSearch")?.addEventListener("input", (e) => {
      query = e.target.value || "";
      pageLimit = 80;
      renderList();
    });
    body.querySelectorAll("[data-compat-filter]").forEach((btn) => {
      btn.addEventListener("click", () => {
        filterMode = btn.dataset.compatFilter || "all";
        pageLimit = 80;
        renderList();
      });
    });
    body.querySelector("#btnSyncCompatWiki")?.addEventListener("click", async () => {
      if (syncing) return;
      syncing = true;
      const syncBtn = body.querySelector("#btnSyncCompatWiki");
      if (syncBtn) {
        syncBtn.disabled = true;
        syncBtn.textContent = "同步中...";
      }
      try {
        const res = await rpc("syncCompatCatalog", {});
        loadPayload(res);
        showToast(res?.message || "同步完成", res?.ok ? "success" : "warn");
        renderList();
      } catch (err) {
        showToast(err.message || "同步官方 Wiki 失败", "error");
      } finally {
        syncing = false;
        if (syncBtn) {
          syncBtn.disabled = false;
          syncBtn.textContent = "↻ 同步官方 Wiki";
        }
      }
    });
    body.querySelector("#btnCompatClose")?.addEventListener("click", () => {
      modal.classList.add("hidden");
      applySpatialFocus();
    });

    renderList();
    localizeSubtree(modal);
  }

  function openCustomRtssModal() {
    const modal = document.getElementById("modalBackdrop");
    if (!modal) return;
    const sysNow = state.snapshot?.systemControl || {};
    const mon = getMonitorRefreshProfile(sysNow);
    const curRaw = Number(sysNow.rtssFpsLimit ?? state.snapshot?.settings?.rtssFpsLimit ?? 0);
    let val = curRaw >= 15 && curRaw <= 500 ? curRaw : (mon.vrrCap || mon.activeHz || 60);

    const applyLimit = async (targetLimit) => {
      const lim = targetLimit <= 0 ? 0 : Math.min(500, Math.max(15, Math.round(targetLimit)));
      if (lim > 0 && sysNow.rtssInstalled && !sysNow.rtssRunning) {
        showToast("正在自动启动 RTSS 并应用全局锁帧...", "info");
      }
      try {
        const res = await rpc("setRtssFpsLimit", { limit: lim, allowInstall: false });
        showToast(
          res?.message || (lim > 0 ? `已开启 RTSS 全局锁帧：${lim} FPS` : "已关闭 RTSS 全局锁帧"),
          res?.ok ? "success" : "warn"
        );
        if (res?.ok) {
          modal.classList.add("hidden");
          applySpatialFocus();
        }
      } catch (err) {
        showToast(err.message || "设置 RTSS 锁帧失败", "error");
      }
    };

    const quickList = buildMonitorQuickFpsChips(sysNow);
    const monInfo = mon.name
      ? `主显示器：${mon.name} · 当前 ${mon.activeHz}Hz（VRR 推荐 ${mon.vrrCap} FPS）`
      : `当前主屏：${mon.activeHz}Hz（VRR 推荐 ${mon.vrrCap} FPS）`;

    document.getElementById("modalTitle").textContent = "自定义 RTSS 锁帧";
    document.getElementById("modalSubtitle").textContent = `${monInfo} · 支持 15–500 FPS 任意上限，实时生效无需重启游戏`;
    const body = document.getElementById("modalBody");
    body.innerHTML = `
      <div class="rtss-custom-modal">
        <div class="rtss-custom-hero">
          <button id="btnRtssDec5" class="step-btn" data-focusable="true">−5</button>
          <button id="btnRtssDec1" class="step-btn" data-focusable="true">−1</button>
          <div class="rtss-custom-num-wrap">
            <input id="inpRtssCustomVal" class="rtss-custom-input" type="number" min="15" max="500" step="1" value="${val}" />
            <span class="rtss-custom-unit">FPS</span>
          </div>
          <button id="btnRtssInc1" class="step-btn" data-focusable="true">+1</button>
          <button id="btnRtssInc5" class="step-btn" data-focusable="true">+5</button>
        </div>

        <div class="rtss-custom-slider-wrap">
          <span>15</span>
          <input id="rngRtssCustomVal" class="hh-range" type="range" min="15" max="500" step="1" value="${val}" style="flex:1;" />
          <span>500</span>
        </div>

        <div class="rtss-custom-chips">
          ${quickList.map((n) => `
            <button class="pill-btn small ${val === n ? "active" : ""}" data-rtss-chip="${n}" data-focusable="true">${n === mon.vrrCap ? `${n} (VRR)` : n}</button>
          `).join("")}
        </div>

        <div class="custom-app-modal-foot">
          <button id="btnRtssUnlimited" class="btn btn-sm" data-focusable="true">不限帧 (0)</button>
          <div style="display:flex;gap:8px;align-items:center;">
            <button id="btnRtssCancel" class="btn btn-sm" data-focusable="true">取消</button>
            <button id="btnRtssApply" class="btn btn-sm btn-primary" data-focusable="true">应用锁帧</button>
          </div>
        </div>
      </div>
    `;

    const inp = body.querySelector("#inpRtssCustomVal");
    const rng = body.querySelector("#rngRtssCustomVal");
    const syncUi = (next, updateInput = true) => {
      val = Math.min(500, Math.max(15, Math.round(next)));
      if (updateInput && inp) inp.value = String(val);
      if (rng) rng.value = String(val);
      body.querySelectorAll("[data-rtss-chip]").forEach((c) => {
        c.classList.toggle("active", Number(c.dataset.rtssChip) === val);
      });
    };

    body.querySelector("#btnRtssDec5")?.addEventListener("click", () => syncUi(val - 5));
    body.querySelector("#btnRtssDec1")?.addEventListener("click", () => syncUi(val - 1));
    body.querySelector("#btnRtssInc1")?.addEventListener("click", () => syncUi(val + 1));
    body.querySelector("#btnRtssInc5")?.addEventListener("click", () => syncUi(val + 5));
    rng?.addEventListener("input", () => syncUi(Number(rng.value)));
    inp?.addEventListener("input", () => {
      const parsed = Number(inp.value);
      if (Number.isFinite(parsed) && parsed >= 15 && parsed <= 500) {
        syncUi(parsed, false);
      }
    });
    inp?.addEventListener("keydown", (e) => {
      if (e.key === "Enter") {
        e.preventDefault();
        const parsed = Number(inp.value);
        applyLimit(Number.isFinite(parsed) && parsed > 0 ? parsed : val);
      }
    });
    body.querySelectorAll("[data-rtss-chip]").forEach((c) => {
      c.addEventListener("click", () => syncUi(Number(c.dataset.rtssChip)));
    });
    body.querySelector("#btnRtssUnlimited")?.addEventListener("click", () => applyLimit(0));
    body.querySelector("#btnRtssCancel")?.addEventListener("click", () => {
      modal.classList.add("hidden");
      applySpatialFocus();
    });
    body.querySelector("#btnRtssApply")?.addEventListener("click", () => {
      const parsed = Number(inp?.value);
      applyLimit(Number.isFinite(parsed) && parsed >= 15 ? parsed : val);
    });

    localizeSubtree(modal);
    modal.classList.remove("hidden");
  }

  function openCustomActionsModal() {
    const modal = document.getElementById("modalBackdrop");
    if (!modal) return;
    const saved = state.snapshot?.settings?.customQuickActions || [];
    let draft = saved.map((a) => ({
      id: a.id || "",
      name: a.name || "",
      path: a.path || "",
      arguments: a.arguments || ""
    }));
    if (draft.length === 0) {
      draft.push({ id: "", name: "", path: "", arguments: "" });
    }

    const renderBody = () => {
      document.getElementById("modalTitle").textContent = "自定义快捷程序";
      document.getElementById("modalSubtitle").textContent = "最多添加 4 个常用程序（.exe / .lnk / 脚本 / 协议 URI），主控与侧栏同步生效";
      const body = document.getElementById("modalBody");
      body.innerHTML = `
        <div class="custom-app-modal-list">
          ${draft.map((item, idx) => `
            <div class="custom-app-modal-row" data-ca-idx="${idx}">
              <div class="custom-app-modal-top">
                <span class="custom-app-slot-tag">#${idx + 1}</span>
                <input class="hh-input custom-app-name-inp" data-ca-field="name" data-ca-idx="${idx}" maxlength="18" placeholder="按钮名称（如 记事本 / 浏览器）" value="${esc(item.name)}" />
                <button class="btn btn-sm" data-ca-test="${idx}" data-focusable="true" title="立即试运行该程序">试运行</button>
                <button class="btn btn-sm custom-app-del-btn" data-ca-del="${idx}" data-focusable="true">删除</button>
              </div>
              <div class="custom-app-modal-path">
                <input class="hh-input custom-app-path-inp" data-ca-field="path" data-ca-idx="${idx}" placeholder="程序路径（.exe / .lnk / .bat）或协议（如 ms-settings:）" value="${esc(item.path)}" />
                <button class="btn btn-sm btn-primary" data-ca-browse="${idx}" data-focusable="true">浏览...</button>
              </div>
              <div class="custom-app-modal-args">
                <input class="hh-input custom-app-args-inp" data-ca-field="arguments" data-ca-idx="${idx}" placeholder="启动参数（可选，如 --fullscreen）" value="${esc(item.arguments)}" />
              </div>
            </div>
          `).join("")}
        </div>
        <div class="custom-app-modal-foot">
          <button id="btnCustomAppAdd" class="btn btn-sm" data-focusable="true" ${draft.length >= 4 ? "disabled" : ""}>+ 添加程序 (${draft.length}/4)</button>
          <div style="display:flex;gap:8px;align-items:center;">
            <button id="btnCustomAppCancel" class="btn btn-sm" data-focusable="true">取消</button>
            <button id="btnCustomAppSave" class="btn btn-sm btn-primary" data-focusable="true">保存生效</button>
          </div>
        </div>
      `;

      body.querySelectorAll("[data-ca-field]").forEach((inp) => {
        inp.addEventListener("input", () => {
          const i = Number(inp.dataset.caIdx);
          const f = inp.dataset.caField;
          if (draft[i]) draft[i][f] = inp.value;
        });
      });

      body.querySelectorAll("[data-ca-browse]").forEach((btn) => {
        btn.addEventListener("click", async () => {
          const i = Number(btn.dataset.caBrowse);
          try {
            const res = await rpc("pickCustomActionFile", {});
            if (res?.ok && res.path && draft[i]) {
              draft[i].path = res.path;
              if (!draft[i].name.trim() && res.suggestedName) {
                draft[i].name = res.suggestedName;
              }
              renderBody();
            }
          } catch (err) {
            showToast(err.message || "打开文件选择器失败", "error");
          }
        });
      });

      body.querySelectorAll("[data-ca-test]").forEach((btn) => {
        btn.addEventListener("click", async () => {
          const i = Number(btn.dataset.caTest);
          const item = draft[i];
          if (!item?.path?.trim()) {
            showToast("请先选择或填写程序路径", "warn");
            return;
          }
          try {
            const res = await rpc("launchCustomAction", {
              path: item.path.trim(),
              arguments: (item.arguments || "").trim(),
              fromQam: false
            });
            showToast(res?.message || "已启动程序", "success");
          } catch (err) {
            showToast(err.message || "启动失败", "error");
          }
        });
      });

      body.querySelectorAll("[data-ca-del]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const i = Number(btn.dataset.caDel);
          draft.splice(i, 1);
          renderBody();
        });
      });

      body.querySelector("#btnCustomAppAdd")?.addEventListener("click", () => {
        if (draft.length >= 4) return;
        draft.push({ id: "", name: "", path: "", arguments: "" });
        renderBody();
      });

      body.querySelector("#btnCustomAppCancel")?.addEventListener("click", () => {
        modal.classList.add("hidden");
        applySpatialFocus();
      });

      body.querySelector("#btnCustomAppSave")?.addEventListener("click", async () => {
        const cleaned = draft
          .map((item) => ({
            id: (item.id || "").trim(),
            name: (item.name || "").trim(),
            path: (item.path || "").trim(),
            arguments: (item.arguments || "").trim()
          }))
          .filter((item) => item.path.length > 0);
        try {
          const res = await rpc("saveCustomQuickActions", { actions: cleaned });
          showToast(res?.message || `已保存 ${cleaned.length} 个自定义快捷程序`, "success");
          modal.classList.add("hidden");
          applySpatialFocus();
        } catch (err) {
          showToast(err.message || "保存失败", "error");
        }
      });

      localizeSubtree(modal);
    };

    renderBody();
    modal.classList.remove("hidden");
  }

  async function openHardwareCompatProbeModal() {
    const modal = document.getElementById("modalBackdrop");
    if (!modal) return;
    document.getElementById("modalTitle").textContent = "多机型硬件只读适配探针";
    document.getElementById("modalSubtitle").textContent = "Zero-Write 只读安全采集：绝不向 EC 或手柄 Flash 写入任何字节";
    const body = document.getElementById("modalBody");
    body.innerHTML = `<div style="padding:18px;text-align:center;color:var(--text-secondary);">正在执行只读硬件探针（DMI / EC / HID / SMU / IMU）...</div>`;
    modal.classList.remove("hidden");

    try {
      const res = await rpc("runHardwareCompatProbe", {});
      const p = res?.probe || {};
      const ec = p.ecProbe || {};
      const hids = Array.isArray(p.hidDevices) ? p.hidDevices : [];
      const report = res?.report || "";

      const ecBadge = ec.readSucceeded
        ? `Chip ${ec.superIoChipIdHex || "--"} · ${ec.observedRpm ?? 0} RPM`
        : (ec.matchedModelId ? `已匹配 ${ec.matchedModelId}` : "未收录主板");
      const hidBadge = hids.length > 0
        ? hids.map((h) => `${h.pidHex}`).filter((v, i, a) => a.indexOf(v) === i).join(", ")
        : "未检测到 2F24";

      body.innerHTML = `
        <div style="display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px;margin-bottom:10px;">
          <div class="mon-smu-pill" style="text-align:left;padding:8px 10px;">
            <span>主板 DMI / 版本</span>
            <strong>${esc(p.dmiBaseBoardProduct || p.dmiProductName || "--")} ${p.dmiBaseBoardVersion ? `(${esc(p.dmiBaseBoardVersion)})` : ""}</strong>
          </div>
          <div class="mon-smu-pill" style="text-align:left;padding:8px 10px;">
            <span>EC 只读探测 (${esc(ec.controlLevel || "Unsupported")})</span>
            <strong>${esc(ecBadge)}</strong>
          </div>
          <div class="mon-smu-pill" style="text-align:left;padding:8px 10px;">
            <span>GPD 手柄 HID (VID_2F24)</span>
            <strong>${esc(hidBadge)}</strong>
          </div>
          <div class="mon-smu-pill" style="text-align:left;padding:8px 10px;">
            <span>SMU / 陀螺仪 IMU</span>
            <strong>SMU ${p.smuReady ? "就绪" : "未就绪"} · IMU ${p.gyroSensorAvailable ? "可用" : "无"}</strong>
          </div>
        </div>
        ${ec.note ? `<div class="bios-fan-note" style="margin-bottom:10px;">${esc(ec.note)}</div>` : ""}
        <pre class="code-block" style="max-height:240px;overflow:auto;white-space:pre-wrap;font-size:11.5px;user-select:text;">${esc(report)}</pre>
        <div style="display:flex;justify-content:flex-end;gap:8px;margin-top:10px;">
          <button id="btnProbeReRun" class="btn btn-sm" data-focusable="true">重新探测</button>
          <button id="btnProbeCopyReport" class="btn btn-sm btn-primary" data-focusable="true">一键复制探针报告 (提交 GitHub Issue)</button>
        </div>
      `;

      body.querySelector("#btnProbeReRun")?.addEventListener("click", () => openHardwareCompatProbeModal());
      body.querySelector("#btnProbeCopyReport")?.addEventListener("click", async () => {
        try {
          await copyTextToClipboard(report);
          showToast("已复制只读硬件探针报告，欢迎贴到 GitHub Issues 帮助适配本机型！", "success");
        } catch (err) {
          showToast(`复制失败：${err.message || err}`, "error");
        }
      });
      localizeSubtree(modal);
    } catch (err) {
      body.innerHTML = `<div style="padding:14px;color:#f87171;">探针运行失败：${esc(err?.message || String(err))}</div>`;
    }
  }

  function openRemoveCustomGameModal(gameId) {
    const game = findGameById(gameId);
    if (!game || !isCustomGame(game)) return;

    const modal = document.getElementById("modalBackdrop");
    const titleEl = document.getElementById("modalTitle");
    const subEl = document.getElementById("modalSubtitle");
    const body = document.getElementById("modalBody");
    if (!modal || !titleEl || !subEl || !body) return;

    titleEl.textContent = "移除自定义游戏";
    subEl.textContent = game.title;
    body.innerHTML = `
      <div class="cover-modal-confirm">
        <p style="margin:0 0 8px;font-size:13px;color:var(--text-primary);">
          确定要将 <strong>${esc(game.title)}</strong> 从 HaloDeck 游戏库中移除吗？
        </p>
        <p style="margin:0 0 12px;font-size:11.5px;color:var(--text-secondary);line-height:1.5;">
          仅删除 HaloDeck 的自定义列表记录与本地封面缓存，<strong>绝不会删除或修改你的游戏本体文件</strong>。<br />
          路径：${esc(game.mainExecutablePath || game.installDirectory)}
        </p>
        <div style="display:flex;justify-content:flex-end;gap:8px;">
          <button id="btnCancelRemoveCustom" class="btn btn-sm" data-focusable="true">取消</button>
          <button id="btnConfirmRemoveCustom" class="btn btn-sm btn-danger-soft" data-focusable="true">确认移除</button>
        </div>
      </div>
    `;
    modal.classList.remove("hidden");
    localizeSubtree(modal);

    body.querySelector("#btnCancelRemoveCustom")?.addEventListener("click", () => {
      modal.classList.add("hidden");
      applySpatialFocus();
    });
    body.querySelector("#btnConfirmRemoveCustom")?.addEventListener("click", async () => {
      try {
        await rpc("removeCustomGame", { gameId: game.id });
        modal.classList.add("hidden");
        showToast(`已移除自定义游戏：${game.title}`, "success");
        render();
      } catch (err) {
        showToast(err?.message || String(err), "error");
      }
    });
  }

  function openGameCoverModal(gameId) {
    const game = findGameById(gameId);
    if (!game) return;
    const custom = isCustomGame(game);

    const modal = document.getElementById("modalBackdrop");
    const titleEl = document.getElementById("modalTitle");
    const subEl = document.getElementById("modalSubtitle");
    const body = document.getElementById("modalBody");
    if (!modal || !titleEl || !subEl || !body) return;

    const renderCoverModal = (curGame, busyMsg = "") => {
      titleEl.textContent = custom ? "封面刮削与自定义游戏管理" : "封面刮削与自定义海报";
      subEl.textContent = curGame.mainExecutablePath || curGame.installDirectory;

      body.innerHTML = `
        <div class="cover-modal-grid">
          <div class="cover-modal-preview">
            ${curGame.coverImageUrl
              ? `<img src="${esc(curGame.coverImageUrl)}" alt="${esc(curGame.title)}" onerror="this.style.display='none';this.nextElementSibling.style.display='flex';" />
                 <div class="poster-fallback" style="display:none"><span>${esc(curGame.title)}</span></div>`
              : `<div class="poster-fallback"><span>暂无封面</span></div>`}
          </div>
          <div class="cover-modal-form">
            ${custom ? `
              <div class="cover-field">
                <label for="inpCustomGameTitle">游戏显示名称</label>
                <div class="cover-input-row">
                  <input id="inpCustomGameTitle" type="text" value="${esc(curGame.title)}" placeholder="如 鸣潮 / Wuthering Waves" />
                  <button id="btnSaveCustomTitle" class="btn btn-sm" data-focusable="true" ${busyMsg ? "disabled" : ""}>改名并刮削</button>
                </div>
              </div>
            ` : ""}

            <div class="cover-field">
              <label for="inpCoverSearchQuery">在线刮削关键词（支持 Steam / 国产二游中英文名）</label>
              <div class="cover-input-row">
                <input id="inpCoverSearchQuery" type="text" value="${esc(curGame.title)}" placeholder="输入中英文游戏名，如 鸣潮 / Wuthering Waves / 原神" />
                <button id="btnScrapeCoverNow" class="btn btn-sm btn-primary" data-focusable="true" ${busyMsg ? "disabled" : ""}>在线刮削</button>
              </div>
            </div>

            ${busyMsg ? `<div class="cover-modal-status">${esc(busyMsg)}</div>` : ""}

            <div class="cover-modal-actions">
              <button id="btnPickLocalCover" class="btn btn-sm" data-focusable="true" ${busyMsg ? "disabled" : ""}>选择本地图片...</button>
              ${custom ? `<button id="btnDeleteFromCoverModal" class="btn btn-sm btn-danger-soft" data-focusable="true" ${busyMsg ? "disabled" : ""}>移除此自定义游戏</button>` : ""}
            </div>
          </div>
        </div>
      `;
      localizeSubtree(modal);

      body.querySelector("#btnScrapeCoverNow")?.addEventListener("click", async () => {
        const q = (body.querySelector("#inpCoverSearchQuery")?.value || "").trim();
        renderCoverModal(curGame, "正在从 Steam / 在线库匹配高清封面...");
        try {
          const res = await rpc("scrapeGameCover", { gameId: curGame.id, query: q || curGame.title });
          const refreshed = findGameById(curGame.id) || {
            ...curGame,
            coverImageUrl: res?.coverImageUrl || curGame.coverImageUrl,
            heroImageUrl: res?.heroImageUrl || curGame.heroImageUrl
          };
          if (res?.found) {
            showToast(res.message || "封面刮削成功", "success");
          } else {
            showToast(res?.message || "未匹配到在线封面，可更换关键词或导入本地图片", "warn");
          }
          renderCoverModal(refreshed);
        } catch (err) {
          showToast(err?.message || String(err), "error");
          renderCoverModal(curGame);
        }
      });

      body.querySelector("#btnSaveCustomTitle")?.addEventListener("click", async () => {
        const nextTitle = (body.querySelector("#inpCustomGameTitle")?.value || "").trim();
        if (!nextTitle) {
          showToast("游戏名称不能为空", "warn");
          return;
        }
        renderCoverModal(curGame, "正在保存名称并刮削封面...");
        try {
          const res = await rpc("renameCustomGame", { gameId: curGame.id, title: nextTitle, rescrape: true });
          const refreshed = findGameById(curGame.id) || { ...curGame, title: nextTitle };
          showToast(res?.scraped?.found ? `已重命名为「${nextTitle}」并更新封面` : `已重命名为「${nextTitle}」`, "success");
          renderCoverModal(refreshed);
        } catch (err) {
          showToast(err?.message || String(err), "error");
          renderCoverModal(curGame);
        }
      });

      body.querySelector("#btnPickLocalCover")?.addEventListener("click", async () => {
        try {
          const res = await rpc("pickGameCoverFile", { gameId: curGame.id });
          if (res?.found) {
            const refreshed = findGameById(curGame.id) || { ...curGame, coverImageUrl: res.coverImageUrl };
            showToast(res.message || "已应用本地封面", "success");
            renderCoverModal(refreshed);
          } else if (res && !res.found && res.message) {
            showToast(res.message, "warn");
          }
        } catch (err) {
          showToast(err?.message || String(err), "error");
        }
      });

      body.querySelector("#btnDeleteFromCoverModal")?.addEventListener("click", () => {
        openRemoveCustomGameModal(curGame.id);
      });
    };

    modal.classList.remove("hidden");
    renderCoverModal(game);
  }

  function openAppUpdateModal() {
    const modal = document.getElementById("modalBackdrop");
    if (!modal) return;
    renderAppUpdateModalBody();
    modal.classList.remove("hidden");
    if (!state.snapshot?.latestUpdate) {
      runAppUpdateCheck(true);
    }
  }

  document.getElementById("topModeChip")?.addEventListener("click", () => navigateToSettings("system"));
  document.getElementById("btnTopAppVersion")?.addEventListener("click", () => navigateToSettings("about"));
  document.getElementById("btnOpenQam")?.addEventListener("click", () => rpc("toggleQam"));
  document.getElementById("btnMinimize")?.addEventListener("click", () => rpc("minimizeToTray"));
  document.getElementById("btnFullscreen")?.addEventListener("click", () => rpc("toggleFullscreen"));
  document.getElementById("btnCloseApp")?.addEventListener("click", () => rpc("minimizeToTray"));

  // Borderless WindowChrome drag support on empty top-bar area (double-click toggles fullscreen)
  if (!IS_QAM) {
    const topBarEl = document.querySelector(".top-bar");
    topBarEl?.addEventListener("mousedown", (e) => {
      if (e.button !== 0) return;
      if (e.target?.closest?.("button, input, a, select, .tab-btn, .top-pill-btn, .gp-status-chip, .win-btn, .brand-ver-chip")) return;
      rpc("startWindowDrag");
    });
    topBarEl?.addEventListener("dblclick", (e) => {
      if (e.target?.closest?.("button, input, a, select, .tab-btn, .top-pill-btn, .gp-status-chip, .win-btn, .brand-ver-chip")) return;
      rpc("toggleFullscreen");
    });
  }
  document.getElementById("btnCloseModal")?.addEventListener("click", () => {
    if (state.backModal.open) {
      cleanupBackModal();
    } else {
      document.getElementById("modalBackdrop").classList.add("hidden");
    }
    applySpatialFocus();
  });

  window.addEventListener("pointerdown", (e) => {
    state.lastInputModality = "pointer";
    document.querySelectorAll(".gp-focused").forEach((el) => el.classList.remove("gp-focused"));
    const t = e.target;
    if (t && t.tagName === "INPUT" && t.type === "range") {
      state.isDraggingRange = true;
      if (t.id === "tdpRangeInput") state.activeSliderDrag = "tdp";
      else if (t.id === "brightRange") state.activeSliderDrag = "bright";
      else if (t.id === "volRange") state.activeSliderDrag = "vol";
      else state.activeSliderDrag = t.id || "range";
    }
    const focusEl = t?.closest?.('[data-focusable="true"]');
    if (focusEl) {
      const items = getFocusableItems();
      const idx = items.indexOf(focusEl);
      if (idx >= 0) state.focusIndex = idx;
    }
  }, true);

  window.addEventListener("wheel", () => {
    state.lastInputModality = "pointer";
    document.querySelectorAll(".gp-focused").forEach((el) => el.classList.remove("gp-focused"));
  }, { passive: true, capture: true });

  document.addEventListener("click", (e) => {
    if (!state.mirrorDropdownOpen) return;
    if (e.target?.closest?.(".custom-select-wrap")) return;
    state.mirrorDropdownOpen = false;
    render();
  });

  const endRangeDrag = () => {
    if (!state.isDraggingRange) return;
    state.isDraggingRange = false;
    state.activeSliderDrag = null;
    state.dragCooldownUntil = Date.now() + 280;
    setTimeout(() => {
      if (!state.isDraggingRange && Date.now() >= state.dragCooldownUntil && state.pendingSnapshot) {
        const pending = state.pendingSnapshot;
        state.pendingSnapshot = null;
        applySnapshot(pending);
      }
    }, 300);
  };
  window.addEventListener("pointerup", endRangeDrag, true);
  window.addEventListener("pointercancel", endRangeDrag, true);

  window.addEventListener("keydown", (e) => {
    if (state.backModal.open && state.backModal.tab === "record" && state.backModal.recordingActive) {
      if (e.code === "ControlLeft" && e.getModifierState?.("AltGraph")) {
        e.preventDefault();
        return;
      }
      const hid = CODE_TO_HID_MAP[e.code];
      if (hid) {
        const gpd = state.snapshot?.gpdController;
        if (gpd?.connected && (hid === 0x0069 || hid === 0x006A)) {
          const l4Has = gpd.l4KeyCode === hid || (Array.isArray(gpd.l4ComboCodes) && gpd.l4ComboCodes.includes(hid));
          const r4Has = gpd.r4KeyCode === hid || (Array.isArray(gpd.r4ComboCodes) && gpd.r4ComboCodes.includes(hid));
          if ((hid === 0x0069 && !l4Has) || (hid === 0x006A && !r4Has)) {
            e.preventDefault();
            return;
          }
        }
        e.preventDefault();
        e.stopPropagation();
        e.stopImmediatePropagation();
        activeRecordKeySet.add(hid);
        if (burstRecordKeySet.size < 4) burstRecordKeySet.add(hid);
        state.backModal.recordedCodes = normalizeComboCodesList(Array.from(burstRecordKeySet));
        if (typeof window.__hoRefreshBackModal === "function") window.__hoRefreshBackModal();
        return;
      }
    }
  }, true);

  window.addEventListener("keyup", (e) => {
    if (state.backModal.open && state.backModal.tab === "record" && state.backModal.recordingActive) {
      const hid = CODE_TO_HID_MAP[e.code];
      if (hid) {
        const gpd = state.snapshot?.gpdController;
        if (gpd?.connected && (hid === 0x0069 || hid === 0x006A)) {
          const l4Has = gpd.l4KeyCode === hid || (Array.isArray(gpd.l4ComboCodes) && gpd.l4ComboCodes.includes(hid));
          const r4Has = gpd.r4KeyCode === hid || (Array.isArray(gpd.r4ComboCodes) && gpd.r4ComboCodes.includes(hid));
          if ((hid === 0x0069 && !l4Has) || (hid === 0x006A && !r4Has)) {
            e.preventDefault();
            return;
          }
        }
        e.preventDefault();
        e.stopPropagation();
        e.stopImmediatePropagation();
        activeRecordKeySet.delete(hid);
        if (activeRecordKeySet.size === 0 && burstRecordKeySet.size > 0) {
          state.backModal.recordedCodes = normalizeComboCodesList(Array.from(burstRecordKeySet));
          state.backModal.recordingActive = false;
          rpc("cancelRecordBackButton").catch(() => {});
          if (typeof window.__hoRefreshBackModal === "function") window.__hoRefreshBackModal();
        }
      }
    }
  }, true);

  window.addEventListener("keydown", (e) => {
    if (e.target && (e.target.tagName === "INPUT" || e.target.tagName === "TEXTAREA")) return;
    if (e.key === "ArrowDown") { e.preventDefault(); moveSpatial("DOWN"); }
    else if (e.key === "ArrowUp") { e.preventDefault(); moveSpatial("UP"); }
    else if (e.key === "ArrowLeft") { e.preventDefault(); moveSpatial("LEFT"); }
    else if (e.key === "ArrowRight") { e.preventDefault(); moveSpatial("RIGHT"); }
    else if (e.key === "Escape") handleGamepadAction("B");
  });

  document.addEventListener("visibilitychange", () => syncGyroLivePolling());

  (async function boot() {
    try {
      const snap = await rpc("getSnapshot");
      applySnapshot(snap);
    } catch {
      render();
    }
  })();
})();
