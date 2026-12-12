(function () {
  "use strict";

  const I18N = {
    "zh-CN": {
      title: "小黄鸭侧栏快控",
      sub: "Lossless Scaling · LSFG 补帧与超分快捷控制台",
      stScaling: "⚡ 补帧运行中",
      stRunning: "已安装 · 待命",
      stStopped: "已安装 · 未启动",
      stMissing: "未检测到小黄鸭",
      missingGuide: "未在 Steam 库中找到 Lossless Scaling（AppID 993090）。请先安装并运行一次以生成 Settings.xml。",
      btnRecheck: "重新检测",
      toastRecheckFound: "已检测到 Lossless Scaling",
      toastRecheckMissing: "仍未检测到小黄鸭，请确认已安装",
      btnTrigger: "⚡ 开启补帧",
      btnStopScale: "⏹ 关闭补帧",
      btnLaunch: "启动小黄鸭",
      btnRestart: "重载小黄鸭",
      lblScope: "配置作用域",
      scopeDefault: "全局默认",
      scopeGame: "当前游戏专属",
      scopeGameNew: "当前游戏（新建）",
      lblFrameGen: "帧生成（LSFG）",
      fgOff: "关闭",
      fgLsfg3: "LSFG 3.1",
      fgLsfg23: "LSFG 2.3",
      lblFgMode: "倍率模式",
      modeAdaptive: "自适应",
      lblAdaptiveTarget: "自适应目标帧率",
      lblScaling: "缩放算法",
      scOff: "关闭",
      scInteger: "整数",
      lblFlowScale: "流式缩放比例",
      lblPerfMode: "性能模式",
      lblDrawFps: "显示帧率",
      on: "开",
      off: "关",
      btnApplyReload: "应用并重载生效",
      btnSaveOnly: "仅保存",
      toastTriggered: "已切回游戏并开启补帧：",
      toastStopped: "已关闭小黄鸭补帧",
      toastAlreadyStopped: "当前未开启补帧",
      toastAutoLaunching: "小黄鸭未运行，正在自动启动并等待就绪…",
      toastSaved: "配置已写入 Settings.xml",
      toastApplied: "已保存并重载 Lossless Scaling",
      toastLaunched: "已启动 Lossless Scaling",
      toastRestarted: "已重载 Lossless Scaling",
      errLaunchFailed: "小黄鸭启动失败，请确认安装路径与权限设置",
      errNoGameWindow: "未检测到正在运行的游戏窗口，请先进入游戏后再触发补帧（或在游戏内呼出侧边栏点击）",
      errFocusFailed: "无法将前台焦点切回游戏窗口，请切回游戏后再按补帧快捷键",
      settingsPrefix: "配置文件："
    },
    "en-US": {
      title: "Lossless Scaling",
      sub: "Quick LSFG Frame Gen & Upscaling Side Control",
      stScaling: "⚡ Scaling Active",
      stRunning: "Installed · Ready",
      stStopped: "Installed · Stopped",
      stMissing: "Not Detected",
      missingGuide: "Lossless Scaling (Steam AppID 993090) was not found. Install and launch it once to create Settings.xml.",
      btnRecheck: "Re-check",
      toastRecheckFound: "Lossless Scaling detected",
      toastRecheckMissing: "Still not detected. Please verify installation.",
      btnTrigger: "⚡ Start Scaling",
      btnStopScale: "⏹ Stop Scaling",
      btnLaunch: "Launch LS",
      btnRestart: "Reload LS",
      lblScope: "Profile Scope",
      scopeDefault: "Global Default",
      scopeGame: "Current Game",
      scopeGameNew: "Current Game (New)",
      lblFrameGen: "Frame Generation",
      fgOff: "Off",
      fgLsfg3: "LSFG 3.1",
      fgLsfg23: "LSFG 2.3",
      lblFgMode: "Multiplier Mode",
      modeAdaptive: "Adaptive",
      lblAdaptiveTarget: "Adaptive Target FPS",
      lblScaling: "Scaling Type",
      scOff: "Off",
      scInteger: "Integer",
      lblFlowScale: "Flow Scale",
      lblPerfMode: "Performance",
      lblDrawFps: "Draw FPS",
      on: "ON",
      off: "OFF",
      btnApplyReload: "Apply & Reload",
      btnSaveOnly: "Save Only",
      toastTriggered: "Focused game & started scaling: ",
      toastStopped: "Stopped Lossless Scaling",
      toastAlreadyStopped: "Scaling is already stopped",
      toastAutoLaunching: "Lossless Scaling is not running — starting in background…",
      toastSaved: "Saved to Settings.xml",
      toastApplied: "Saved & reloaded Lossless Scaling",
      toastLaunched: "Lossless Scaling started",
      toastRestarted: "Lossless Scaling reloaded",
      errLaunchFailed: "Failed to launch Lossless Scaling. Verify install path and permissions.",
      errNoGameWindow: "No running game window detected. Launch or switch into a game first, then trigger scaling.",
      errFocusFailed: "Could not return foreground focus to the game window. Switch back to the game and try again.",
      settingsPrefix: "Config: "
    }
  };

  let lang = "zh-CN";
  let busy = false;
  let runningGame = null;
  let state = {
    isInstalled: true,
    isRunning: false,
    isScaling: false,
    installPath: "",
    settingsPath: "",
    hotkey: "Ctrl + Alt + S",
    hasGameProfile: false,
    activeScope: "default",
    frameGeneration: "LSFG3",
    fgMode: "X2",
    adaptiveTargetFps: 60,
    scalingType: "Off",
    performanceMode: false,
    drawFps: true,
    flowScale: 100,
    defaultConfig: null,
    gameConfig: null
  };

  const $ = (id) => document.getElementById(id);

  function resolveLang(raw) {
    return String(raw || "").toLowerCase().startsWith("en") ? "en-US" : "zh-CN";
  }

  function t(key) {
    return (I18N[lang] && I18N[lang][key]) || I18N["zh-CN"][key] || key;
  }

  function toast(msg, kind) {
    if (window.HaloDeckPlugin && window.HaloDeckPlugin.ui) {
      window.HaloDeckPlugin.ui.toast(msg, kind || "info");
    }
  }

  async function rpc(method, params) {
    if (window.HaloDeckPlugin && window.HaloDeckPlugin.backend) {
      return await window.HaloDeckPlugin.backend.call(method, params || {});
    }
    throw new Error("HaloDeck backend unavailable");
  }

  function renderSegGroup(containerId, items, activeVal, onSelect) {
    const el = $(containerId);
    el.innerHTML = "";
    items.forEach((it) => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "seg-btn" + (String(it.value) === String(activeVal) ? " active" : "");
      btn.textContent = it.label;
      btn.dataset.focusable = "true";
      btn.addEventListener("click", () => onSelect(it.value));
      el.appendChild(btn);
    });
  }

  function render() {
    $("appTitle").textContent = t("title");
    $("appSub").textContent = t("sub");
    $("hotkeyChip").textContent = state.hotkey || "Ctrl + Alt + S";

    const pill = $("statusPill");
    if (!state.isInstalled) {
      pill.textContent = t("stMissing");
      pill.className = "pill missing";
    } else if (state.isScaling) {
      pill.textContent = t("stScaling");
      pill.className = "pill scaling";
    } else if (state.isRunning) {
      pill.textContent = t("stRunning");
      pill.className = "pill running";
    } else {
      pill.textContent = t("stStopped");
      pill.className = "pill stopped";
    }

    const guide = $("missingGuide");
    if (!state.isInstalled) {
      $("missingGuideText").textContent = t("missingGuide");
      $("btnRecheck").textContent = t("btnRecheck");
      $("btnRecheck").disabled = busy;
      guide.classList.remove("hidden");
    } else {
      guide.classList.add("hidden");
    }

    const triggerBtn = $("btnTriggerScale");
    triggerBtn.textContent = state.isScaling ? t("btnStopScale") : t("btnTrigger");
    triggerBtn.classList.toggle("danger", !!state.isScaling);
    triggerBtn.classList.toggle("primary", !state.isScaling);
    triggerBtn.disabled = busy || !state.isInstalled;
    $("btnLaunchRestart").textContent = state.isRunning ? t("btnRestart") : t("btnLaunch");
    $("btnLaunchRestart").disabled = busy || !state.isInstalled;

    const scopeCard = $("scopeCard");
    if (runningGame && (runningGame.title || runningGame.mainExecutablePath)) {
      scopeCard.classList.remove("hidden");
      $("lblScope").textContent = t("lblScope");
      $("scopeGameTag").textContent = runningGame.title || runningGame.mainExecutablePath;
      $("btnScopeDefault").textContent = t("scopeDefault");
      $("btnScopeGame").textContent = state.hasGameProfile ? t("scopeGame") : t("scopeGameNew");
      $("btnScopeDefault").classList.toggle("active", state.activeScope !== "game");
      $("btnScopeGame").classList.toggle("active", state.activeScope === "game");
    } else {
      scopeCard.classList.add("hidden");
    }

    $("lblFrameGen").textContent = t("lblFrameGen");
    const fgLabelMap = { Off: t("fgOff"), LSFG3: t("fgLsfg3"), LSFG23: t("fgLsfg23") };
    $("valFrameGen").textContent = fgLabelMap[state.frameGeneration] || state.frameGeneration;
    renderSegGroup(
      "fgGroup",
      [
        { value: "Off", label: t("fgOff") },
        { value: "LSFG3", label: t("fgLsfg3") },
        { value: "LSFG23", label: t("fgLsfg23") }
      ],
      state.frameGeneration,
      (val) => { state.frameGeneration = val; render(); }
    );

    const fgActive = state.frameGeneration !== "Off";
    $("fgModeField").classList.toggle("hidden", !fgActive);
    $("lblFgMode").textContent = t("lblFgMode");
    $("valFgMode").textContent = state.fgMode === "Adaptive" ? t("modeAdaptive") : state.fgMode;
    renderSegGroup(
      "fgModeGroup",
      [
        { value: "X2", label: "2X" },
        { value: "X3", label: "3X" },
        { value: "X4", label: "4X" },
        { value: "Adaptive", label: t("modeAdaptive") }
      ],
      state.fgMode,
      (val) => { state.fgMode = val; render(); }
    );

    const showAdaptive = fgActive && state.fgMode === "Adaptive";
    $("adaptiveField").classList.toggle("hidden", !showAdaptive);
    $("lblAdaptiveTarget").textContent = t("lblAdaptiveTarget");
    $("valAdaptiveTarget").textContent = `${state.adaptiveTargetFps} FPS`;
    renderSegGroup(
      "adaptiveGroup",
      [
        { value: 60, label: "60" },
        { value: 90, label: "90" },
        { value: 120, label: "120" },
        { value: 144, label: "144" }
      ],
      state.adaptiveTargetFps,
      (val) => { state.adaptiveTargetFps = Number(val); render(); }
    );

    $("lblScaling").textContent = t("lblScaling");
    const scLabelMap = { Off: t("scOff"), LS1: "LS1", FSR: "FSR", NIS: "NIS", Integer: t("scInteger") };
    $("valScaling").textContent = scLabelMap[state.scalingType] || state.scalingType;
    renderSegGroup(
      "scalingGroup",
      [
        { value: "Off", label: t("scOff") },
        { value: "LS1", label: "LS1" },
        { value: "FSR", label: "FSR" },
        { value: "NIS", label: "NIS" },
        { value: "Integer", label: t("scInteger") }
      ],
      state.scalingType,
      (val) => { state.scalingType = val; render(); }
    );

    $("lblFlowScale").textContent = t("lblFlowScale");
    $("valFlowScale").textContent = `${state.flowScale}%`;
    $("flowSlider").value = String(state.flowScale);

    $("lblPerfMode").textContent = t("lblPerfMode");
    $("statePerfMode").textContent = state.performanceMode ? t("on") : t("off");
    $("btnPerfMode").classList.toggle("is-on", !!state.performanceMode);

    $("lblDrawFps").textContent = t("lblDrawFps");
    $("stateDrawFps").textContent = state.drawFps ? t("on") : t("off");
    $("btnDrawFps").classList.toggle("is-on", !!state.drawFps);

    $("btnApplyReload").textContent = t("btnApplyReload");
    $("btnSaveOnly").textContent = t("btnSaveOnly");
    $("btnApplyReload").disabled = busy || !state.isInstalled;
    $("btnSaveOnly").disabled = busy || !state.isInstalled;

    $("settingsHint").textContent = state.settingsPath ? `${t("settingsPrefix")}${state.settingsPath}` : "";
  }

  function applyStatus(st) {
    if (!st || typeof st !== "object") return;
    state = Object.assign({}, state, st);
    render();
  }

  function switchScope(nextScope) {
    state.activeScope = nextScope;
    const src = nextScope === "game" ? (state.gameConfig || state.defaultConfig) : state.defaultConfig;
    if (src) {
      state.frameGeneration = src.frameGeneration;
      state.fgMode = src.fgMode;
      state.adaptiveTargetFps = src.adaptiveTargetFps;
      state.scalingType = src.scalingType;
      state.performanceMode = src.performanceMode;
      state.drawFps = src.drawFps;
      state.flowScale = src.flowScale;
    }
    render();
  }

  function buildPatch() {
    return {
      frameGeneration: state.frameGeneration,
      fgMode: state.fgMode,
      adaptiveTargetFps: Number(state.adaptiveTargetFps || 60),
      scalingType: state.scalingType,
      performanceMode: !!state.performanceMode,
      drawFps: !!state.drawFps,
      flowScale: Number(state.flowScale || 100)
    };
  }

  async function saveConfig(andReload) {
    busy = true;
    render();
    try {
      const res = await rpc("saveConfig", {
        scope: state.activeScope,
        activeGameExe: runningGame ? (runningGame.mainExecutablePath || "") : "",
        activeGameName: runningGame ? (runningGame.title || "") : "",
        patch: buildPatch()
      });
      if (res && res.status) applyStatus(res.status);
      if (andReload && state.isInstalled) {
        const launchRes = await rpc("launchOrRestart", { restart: !!state.isRunning });
        if (launchRes) state.isRunning = !!launchRes.isRunning;
        toast(t("toastApplied"), "success");
      } else {
        toast(t("toastSaved"), "success");
      }
    } catch (err) {
      toast(err.message, "error");
    } finally {
      busy = false;
      render();
    }
  }

  async function launchOrRestart() {
    busy = true;
    render();
    try {
      const wasRunning = !!state.isRunning;
      const res = await rpc("launchOrRestart", {
        restart: wasRunning,
        minimizeAfterStart: true,
        waitReadyMs: 4500
      });
      if (res) {
        state.isRunning = !!res.isRunning;
        if (res.installPath) state.installPath = res.installPath;
      }
      toast(wasRunning ? t("toastRestarted") : t("toastLaunched"), "success");
    } catch (err) {
      toast(err.message, "error");
    } finally {
      busy = false;
      render();
    }
  }

  async function toggleScaling() {
    busy = true;
    render();
    try {
      const sdk = window.HaloDeckPlugin;
      if (sdk && sdk.games) {
        runningGame = await sdk.games.getRunning().catch(() => runningGame);
      }
      const st = await rpc("getStatus", {
        activeGameExe: runningGame ? (runningGame.mainExecutablePath || "") : "",
        activeGameName: runningGame ? (runningGame.title || "") : ""
      }).catch(() => null);
      if (st) applyStatus(st);

      // Dedicated STOP path when scaling is currently active (never needs game-window refocus gymnastics)
      if (state.isScaling) {
        if (sdk && sdk.ui && typeof sdk.ui.hideQam === "function") {
          await sdk.ui.hideQam().catch(() => {});
        }
        const stopRes = await rpc("stopScaling", { delayMs: 90 });
        if (stopRes) {
          state.isScaling = !!stopRes.isScaling;
        }
        toast(stopRes && stopRes.alreadyStopped ? t("toastAlreadyStopped") : t("toastStopped"), "success");
        return;
      }

      // 1. Auto-launch Lossless Scaling in background & wait until its hotkey loop is ready
      //    BEFORE handing foreground focus to the game so LS never steals focus back.
      if (!state.isRunning) {
        toast(t("toastAutoLaunching"), "info");
        const launchRes = await rpc("launchOrRestart", {
          restart: false,
          minimizeAfterStart: true,
          waitReadyMs: 4500
        });
        if (launchRes) {
          state.isRunning = !!launchRes.isRunning;
          if (launchRes.installPath) state.installPath = launchRes.installPath;
        }
        if (!state.isRunning) {
          throw new Error(t("errLaunchFailed"));
        }
      }

      // 2. Ask HaloDeck host to hide QAM / minimize Console and focus the actual game window.
      let handoff = null;
      if (sdk && sdk.ui && typeof sdk.ui.hideAndFocusGame === "function") {
        handoff = await sdk.ui.hideAndFocusGame();
        if (!handoff || !handoff.focused) {
          const reason = handoff && handoff.reason ? handoff.reason : "no_game_window";
          toast(reason === "focus_failed" ? t("errFocusFailed") : t("errNoGameWindow"), "warn");
          return;
        }
      } else if (sdk && sdk.ui && typeof sdk.ui.hideQam === "function") {
        await sdk.ui.hideQam();
      }

      // 3. Fire the scale hotkey only after foreground focus is confirmed on the game window.
      const res = await rpc("triggerScaleHotkey", {
        mode: "start",
        delayMs: 120,
        expectedPid: (handoff && handoff.foregroundPid) ? handoff.foregroundPid : 0
      });
      if (res && typeof res.isScaling === "boolean") {
        state.isScaling = res.isScaling;
      } else {
        state.isScaling = true;
      }
      toast(t("toastTriggered") + ((res && res.hotkey) || state.hotkey), "success");
    } catch (err) {
      toast(err.message, "error");
    } finally {
      busy = false;
      render();
    }
  }

  async function recheckStatus() {
    busy = true;
    render();
    try {
      if (window.HaloDeckPlugin && window.HaloDeckPlugin.games) {
        runningGame = await window.HaloDeckPlugin.games.getRunning().catch(() => runningGame);
      }
      const st = await rpc("getStatus", {
        activeGameExe: runningGame ? (runningGame.mainExecutablePath || "") : "",
        activeGameName: runningGame ? (runningGame.title || "") : ""
      });
      applyStatus(st);
      toast(state.isInstalled ? t("toastRecheckFound") : t("toastRecheckMissing"), state.isInstalled ? "success" : "warn");
    } catch (err) {
      toast(err.message, "error");
    } finally {
      busy = false;
      render();
    }
  }

  $("btnTriggerScale").addEventListener("click", toggleScaling);
  $("btnLaunchRestart").addEventListener("click", launchOrRestart);
  $("btnRecheck").addEventListener("click", recheckStatus);
  $("btnScopeDefault").addEventListener("click", () => switchScope("default"));
  $("btnScopeGame").addEventListener("click", () => switchScope("game"));
  $("flowSlider").addEventListener("input", (e) => {
    state.flowScale = Number(e.target.value || 100);
    $("valFlowScale").textContent = `${state.flowScale}%`;
  });
  $("btnPerfMode").addEventListener("click", () => { state.performanceMode = !state.performanceMode; render(); });
  $("btnDrawFps").addEventListener("click", () => { state.drawFps = !state.drawFps; render(); });
  $("btnApplyReload").addEventListener("click", () => saveConfig(true));
  $("btnSaveOnly").addEventListener("click", () => saveConfig(false));

  // Hook for headless dual-theme preview testing
  window.__LS_PREVIEW__ = function (mockState, opts) {
    if (opts && opts.lang) lang = resolveLang(opts.lang);
    if (opts && opts.runningGame !== undefined) runningGame = opts.runningGame;
    applyStatus(mockState);
  };

  async function init() {
    const sdk = window.HaloDeckPlugin;
    lang = resolveLang(sdk ? sdk.getLanguage() : document.documentElement.lang);
    render();

    if (!sdk) return;

    sdk.onLanguageChange((nextLang) => {
      lang = resolveLang(nextLang);
      render();
    });

    let syncInFlight = false;
    async function syncLiveStatusSilently() {
      if (busy || syncInFlight || document.hidden) return;
      syncInFlight = true;
      try {
        runningGame = await sdk.games.getRunning().catch(() => runningGame);
        const st = await rpc("getStatus", {
          activeGameExe: runningGame ? (runningGame.mainExecutablePath || "") : "",
          activeGameName: runningGame ? (runningGame.title || "") : ""
        });
        if (st && (st.isRunning !== state.isRunning || st.isScaling !== state.isScaling || st.isInstalled !== state.isInstalled)) {
          state.isInstalled = !!st.isInstalled;
          state.isRunning = !!st.isRunning;
          state.isScaling = !!st.isScaling;
          if (st.hotkey) state.hotkey = st.hotkey;
          render();
        }
      } catch {
        // Ignore transient background poll errors
      } finally {
        syncInFlight = false;
      }
    }

    window.addEventListener("focus", syncLiveStatusSilently);
    document.addEventListener("visibilitychange", () => {
      if (!document.hidden) syncLiveStatusSilently();
    });
    setInterval(syncLiveStatusSilently, 2500);

    try {
      const ctx = await sdk.ready();
      if (ctx && ctx.language) lang = resolveLang(ctx.language);
      runningGame = await sdk.games.getRunning().catch(() => null);
      const st = await rpc("getStatus", {
        activeGameExe: runningGame ? (runningGame.mainExecutablePath || "") : "",
        activeGameName: runningGame ? (runningGame.title || "") : ""
      });
      applyStatus(st);
    } catch {
      render();
    }
  }

  init();
})();
