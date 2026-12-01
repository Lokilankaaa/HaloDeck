(function () {
  "use strict";

  const I18N = {
    "zh-CN": {
      title: "扫码双向闪传",
      sub: "免装手机 App · 局域网 / 离线热点扫码互传文件与原图截图",
      running: "服务运行中",
      hotspotRunning: "热点运行中",
      stopped: "未启动",
      btnStart: "开启闪传",
      btnStop: "停止服务",
      btnStartHotspot: "开启掌机热点",
      btnStopHotspot: "关闭热点",
      modeLan: "同局域网",
      modeHotspot: "外出离线热点",
      step1: "① 扫 Wi-Fi 连掌机",
      step2: "② 扫传输码开网页",
      step1Tip: "手机相机扫 ① 自动加入热点（离线免流量），连上后切 ② 扫传输码",
      step2Tip: "已连上掌机热点！微信/相机扫 ② 打开传输页",
      stepNext: "已连上 → 下一步 ②",
      stepBack: "← 返回 ① 热点码",
      ssidKey: "热点",
      passKey: "密码",
      scanTip: "手机与掌机连同一 Wi-Fi，扫码即传",
      tokenChip: "安全口令",
      stoppedHint: "点击右上角「开启闪传」，生成局域网二维码与 6 位随机安全口令。",
      hotspotStoppedHint: "无 Wi-Fi 也能传！点击「开启掌机热点」创建直连热点（不影响掌机连网），手机扫两步码即可互传。",
      tabSend: "发给手机",
      tabRecv: "手机传来",
      quickClip: "剪贴板发给手机",
      btnSendClip: "发送掌机剪贴板",
      quickPh: "或输入文字/链接发给手机...",
      btnSend: "发送",
      shotsTitle: "最近掌机原图截图（手机扫码可下原图）",
      btnRefresh: "刷新",
      btnOpenFolder: "打开接收目录",
      autoClipOn: "自动剪贴板：开",
      autoClipOff: "自动剪贴板：关",
      btnClear: "清空记录",
      emptyShots: "暂未发现 Windows / Steam 截图",
      emptyRecv: "等待手机发送文件或文字...",
      dirPrefix: "保存位置：",
      kindFile: "文件",
      kindText: "文字",
      copiedBadge: "已写入剪贴板",
      btnCopy: "复制",
      btnDelete: "移除",
      toastStarted: "LAN Drop 局域网服务已启动",
      toastStopped: "LAN Drop 服务已停止",
      toastHotspotStarted: "掌机直连热点已开启，请先扫 ① 连 Wi-Fi",
      toastHotspotStopped: "掌机直连热点已关闭",
      toastClipSent: "已推送到手机端共享列表",
      toastClipEmpty: "当前剪贴板为空",
      toastCopied: "已复制到剪贴板",
      toastRecvFile: "收到手机文件：",
      toastRecvText: "收到手机文字",
      localhostWarn: "当前非管理员模式，仅监听本机回环；以管理员运行 HaloDeck 可供手机局域网扫码访问。"
    },
    "en-US": {
      title: "LAN Drop",
      sub: "No phone app · Same Wi-Fi or offline hotspot QR transfer",
      running: "Running",
      hotspotRunning: "Hotspot Live",
      stopped: "Stopped",
      btnStart: "Start Drop",
      btnStop: "Stop",
      btnStartHotspot: "Start Hotspot",
      btnStopHotspot: "Stop Hotspot",
      modeLan: "Same Wi-Fi",
      modeHotspot: "Offline Hotspot",
      step1: "① Join Wi-Fi",
      step2: "② Open Drop",
      step1Tip: "Scan ① with phone camera to join hotspot offline, then switch to ②",
      step2Tip: "Connected to hotspot! Scan ② to open transfer page",
      stepNext: "Joined → Step ②",
      stepBack: "← Back to ① Wi-Fi",
      ssidKey: "SSID",
      passKey: "Pass",
      scanTip: "Same Wi-Fi required · Scan QR on phone",
      tokenChip: "PIN",
      stoppedHint: "Click \"Start Drop\" to generate a LAN QR code with a 6-character pairing PIN.",
      hotspotStoppedHint: "Transfer offline without Wi-Fi! Start a direct handheld hotspot and scan two quick QR steps on your phone.",
      tabSend: "Send to Phone",
      tabRecv: "From Phone",
      quickClip: "Push Clipboard to Phone",
      btnSendClip: "Send Clipboard",
      quickPh: "Or type text/URL for phone...",
      btnSend: "Send",
      shotsTitle: "Latest Screenshots (Download Full-Res on Phone)",
      btnRefresh: "Refresh",
      btnOpenFolder: "Open Folder",
      autoClipOn: "Auto-Clipboard: ON",
      autoClipOff: "Auto-Clipboard: OFF",
      btnClear: "Clear",
      emptyShots: "No recent Windows / Steam screenshots found",
      emptyRecv: "Waiting for files or text from your phone...",
      dirPrefix: "Save Folder: ",
      kindFile: "FILE",
      kindText: "TEXT",
      copiedBadge: "Copied",
      btnCopy: "Copy",
      btnDelete: "Remove",
      toastStarted: "LAN Drop server started",
      toastStopped: "LAN Drop server stopped",
      toastHotspotStarted: "Handheld hotspot live — scan ① to join Wi-Fi",
      toastHotspotStopped: "Handheld hotspot stopped",
      toastClipSent: "Shared to phone list",
      toastClipEmpty: "Clipboard is empty",
      toastCopied: "Copied to clipboard",
      toastRecvFile: "File received: ",
      toastRecvText: "Text received from phone",
      localhostWarn: "Non-elevated mode: bound to localhost only. Run HaloDeck as Administrator for LAN phone access."
    }
  };

  let lang = "zh-CN";
  let activeTab = "send";
  let connMode = "lan"; // "lan" | "hotspot"
  let hotspotStep = 1; // 1 = Join Wi-Fi QR, 2 = Open Drop URL QR
  let busy = false;
  let state = {
    running: false,
    port: 0,
    token: "",
    selectedIp: "",
    ips: [],
    url: "",
    bindScope: "stopped",
    firewallHint: "",
    receiveDir: "",
    receivedItems: [],
    sharedTexts: [],
    sharedFiles: [],
    autoClipboard: true,
    hotspot: {
      active: false,
      ssid: "",
      password: "",
      ip: "",
      wifiQr: "",
      error: ""
    }
  };

  const $ = (id) => document.getElementById(id);

  function resolveLang(raw) {
    return String(raw || "").toLowerCase().startsWith("en") ? "en-US" : "zh-CN";
  }

  function t(key) {
    return (I18N[lang] && I18N[lang][key]) || I18N["zh-CN"][key] || key;
  }

  function formatSize(bytes) {
    const n = Number(bytes || 0);
    if (n < 1024) return `${n} B`;
    if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KB`;
    return `${(n / (1024 * 1024)).toFixed(2)} MB`;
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

  function render() {
    const hs = state.hotspot || { active: false };
    const isHotspotMode = connMode === "hotspot";

    $("appTitle").textContent = t("title");
    $("appSub").textContent = t("sub");

    const pill = $("statusPill");
    if (hs.active) {
      pill.textContent = t("hotspotRunning");
      pill.className = "pill running";
    } else if (state.running) {
      pill.textContent = t("running");
      pill.className = "pill running";
    } else {
      pill.textContent = t("stopped");
      pill.className = "pill stopped";
    }

    const btnToggle = $("btnToggleServer");
    if (isHotspotMode) {
      btnToggle.textContent = hs.active ? t("btnStopHotspot") : t("btnStartHotspot");
      btnToggle.className = hs.active ? "btn danger" : "btn primary";
    } else {
      btnToggle.textContent = state.running ? t("btnStop") : t("btnStart");
      btnToggle.className = state.running ? "btn danger" : "btn primary";
    }
    btnToggle.disabled = busy;

    $("btnModeLan").textContent = t("modeLan");
    $("btnModeHotspot").textContent = t("modeHotspot");
    $("btnModeLan").classList.toggle("active", !isHotspotMode);
    $("btnModeHotspot").classList.toggle("active", isHotspotMode);

    $("btnStep1").textContent = t("step1");
    $("btnStep2").textContent = t("step2");
    $("btnStep1").classList.toggle("active", hotspotStep === 1);
    $("btnStep2").classList.toggle("active", hotspotStep === 2);
    $("hotspotSteps").classList.toggle("hidden", !(isHotspotMode && hs.active));

    $("lblTokenChip").textContent = t("tokenChip");
    $("lblSsidKey").textContent = t("ssidKey");
    $("lblPassKey").textContent = t("passKey");

    if (isHotspotMode) {
      if (hs.active && hs.wifiQr) {
        $("qrSection").classList.remove("hidden");
        $("stoppedHint").classList.add("hidden");
        const stepBtn = $("btnStepAction");
        stepBtn.classList.remove("hidden");

        if (hotspotStep === 1) {
          $("lblScanTip").textContent = t("step1Tip");
          $("hotspotCreds").classList.remove("hidden");
          $("lanMetaBlock").classList.add("hidden");
          $("ssidValue").textContent = hs.ssid || "--";
          $("passValue").textContent = hs.password || "--";
          stepBtn.textContent = t("stepNext");
          if (window.HaloDeckQR) {
            $("qrMount").innerHTML = window.HaloDeckQR.toSvg(hs.wifiQr, { quietZone: 2, fg: "#0f172a", bg: "#ffffff" });
          }
        } else {
          $("lblScanTip").textContent = t("step2Tip");
          $("hotspotCreds").classList.add("hidden");
          $("lanMetaBlock").classList.remove("hidden");
          $("tokenValue").textContent = state.token || "------";
          $("urlBox").textContent = state.url || "--";
          $("ipChips").classList.add("hidden");
          stepBtn.textContent = t("stepBack");
          if (window.HaloDeckQR && state.url) {
            $("qrMount").innerHTML = window.HaloDeckQR.toSvg(state.url, { quietZone: 2, fg: "#0f172a", bg: "#ffffff" });
          }
        }
      } else {
        $("qrSection").classList.add("hidden");
        $("stoppedHint").classList.remove("hidden");
        $("stoppedHint").textContent = t("hotspotStoppedHint");
        $("qrMount").innerHTML = "";
      }
    } else {
      $("hotspotCreds").classList.add("hidden");
      $("btnStepAction").classList.add("hidden");
      $("lanMetaBlock").classList.remove("hidden");
      $("ipChips").classList.remove("hidden");
      $("lblScanTip").textContent = t("scanTip");

      if (state.running && state.url) {
        $("qrSection").classList.remove("hidden");
        $("stoppedHint").classList.add("hidden");
        $("tokenValue").textContent = state.token || "------";
        $("urlBox").textContent = state.url;
        if (window.HaloDeckQR) {
          $("qrMount").innerHTML = window.HaloDeckQR.toSvg(state.url, { quietZone: 2, fg: "#0f172a", bg: "#ffffff" });
        }
      } else {
        $("qrSection").classList.add("hidden");
        $("stoppedHint").classList.remove("hidden");
        $("stoppedHint").textContent = t("stoppedHint");
        $("qrMount").innerHTML = "";
      }
    }

    const chips = $("ipChips");
    chips.innerHTML = "";
    const ips = Array.isArray(state.ips) ? state.ips : [];
    ips.forEach((item) => {
      const ipStr = typeof item === "string" ? item : item.ip;
      const b = document.createElement("button");
      b.type = "button";
      b.className = "ip-chip" + (ipStr === state.selectedIp ? " active" : "");
      b.textContent = ipStr;
      b.dataset.focusable = "true";
      b.addEventListener("click", () => selectIp(ipStr));
      chips.appendChild(b);
    });

    const fw = $("firewallBanner");
    if (state.running && state.bindScope === "localhost_only") {
      fw.textContent = t("localhostWarn");
      fw.classList.remove("hidden");
    } else {
      fw.classList.add("hidden");
    }

    $("tabSend").textContent = t("tabSend");
    $("tabRecvLabel").textContent = t("tabRecv");
    $("tabSend").classList.toggle("active", activeTab === "send");
    $("tabRecv").classList.toggle("active", activeTab === "recv");
    $("panelSend").classList.toggle("hidden", activeTab !== "send");
    $("panelRecv").classList.toggle("hidden", activeTab !== "recv");

    const recvItems = Array.isArray(state.receivedItems) ? state.receivedItems : [];
    const badge = $("recvBadge");
    if (recvItems.length > 0) {
      badge.textContent = String(recvItems.length);
      badge.classList.remove("hidden");
    } else {
      badge.classList.add("hidden");
    }

    $("lblQuickClip").textContent = t("quickClip");
    $("btnSendClip").textContent = t("btnSendClip");
    $("quickTextInput").placeholder = t("quickPh");
    $("btnSendQuickText").textContent = t("btnSend");
    $("lblShotsTitle").textContent = t("shotsTitle");
    $("btnRefreshShots").textContent = t("btnRefresh");

    $("btnOpenFolder").textContent = t("btnOpenFolder");
    const autoBtn = $("btnToggleAutoClip");
    autoBtn.textContent = state.autoClipboard ? t("autoClipOn") : t("autoClipOff");
    autoBtn.classList.toggle("is-on", !!state.autoClipboard);
    $("btnClearHistory").textContent = t("btnClear");
    $("receiveDirHint").textContent = state.receiveDir ? `${t("dirPrefix")}${state.receiveDir}` : "";

    renderSharedTexts();
    renderScreenshots();
    renderReceivedItems();
  }

  function renderSharedTexts() {
    const wrap = $("sharedTextsWrap");
    wrap.innerHTML = "";
    const list = Array.isArray(state.sharedTexts) ? state.sharedTexts.slice(0, 3) : [];
    list.forEach((it) => {
      const row = document.createElement("div");
      row.className = "row-item";
      const main = document.createElement("div");
      main.className = "row-main";
      const title = document.createElement("div");
      title.className = "row-title";
      title.textContent = it.text || "";
      const meta = document.createElement("div");
      meta.className = "row-meta";
      meta.textContent = it.time || "";
      main.appendChild(title);
      main.appendChild(meta);
      row.appendChild(main);
      wrap.appendChild(row);
    });
  }

  function renderScreenshots() {
    const wrap = $("shotsList");
    wrap.innerHTML = "";
    const shots = Array.isArray(state.sharedFiles) ? state.sharedFiles : [];
    if (!shots.length) {
      const empty = document.createElement("div");
      empty.className = "empty-state";
      empty.textContent = t("emptyShots");
      wrap.appendChild(empty);
      return;
    }
    shots.slice(0, 6).forEach((s) => {
      const row = document.createElement("div");
      row.className = "row-item";
      const main = document.createElement("div");
      main.className = "row-main";
      const title = document.createElement("div");
      title.className = "row-title";
      title.textContent = s.name || s.id;
      const meta = document.createElement("div");
      meta.className = "row-meta";
      const tag = document.createElement("span");
      tag.className = "tag";
      tag.textContent = s.source || "IMG";
      const info = document.createElement("span");
      info.textContent = `${formatSize(s.size)} · ${s.mtime || ""}`;
      meta.appendChild(tag);
      meta.appendChild(info);
      main.appendChild(title);
      main.appendChild(meta);
      row.appendChild(main);
      wrap.appendChild(row);
    });
  }

  function renderReceivedItems() {
    const wrap = $("receivedList");
    wrap.innerHTML = "";
    const items = Array.isArray(state.receivedItems) ? state.receivedItems : [];
    if (!items.length) {
      const empty = document.createElement("div");
      empty.className = "empty-state";
      empty.textContent = t("emptyRecv");
      wrap.appendChild(empty);
      return;
    }
    items.forEach((it) => {
      const row = document.createElement("div");
      row.className = "row-item";
      const main = document.createElement("div");
      main.className = "row-main";
      const title = document.createElement("div");
      title.className = "row-title";
      title.textContent = it.kind === "file" ? (it.name || "file") : (it.text || "");
      const meta = document.createElement("div");
      meta.className = "row-meta";
      const tag = document.createElement("span");
      tag.className = "tag";
      tag.textContent = it.kind === "file" ? t("kindFile") : t("kindText");
      meta.appendChild(tag);

      const detail = document.createElement("span");
      if (it.kind === "file") {
        detail.textContent = `${formatSize(it.size)} · ${it.time || ""}`;
      } else {
        detail.textContent = `${it.time || ""}${it.copied ? " · " + t("copiedBadge") : ""}`;
      }
      meta.appendChild(detail);
      main.appendChild(title);
      main.appendChild(meta);
      row.appendChild(main);

      if (it.kind === "text") {
        const btnCopy = document.createElement("button");
        btnCopy.type = "button";
        btnCopy.className = "btn sm";
        btnCopy.dataset.focusable = "true";
        btnCopy.textContent = t("btnCopy");
        btnCopy.addEventListener("click", () => {
          if (navigator.clipboard) navigator.clipboard.writeText(it.text || "").catch(() => {});
          toast(t("toastCopied"), "success");
        });
        row.appendChild(btnCopy);
      }

      const btnDel = document.createElement("button");
      btnDel.type = "button";
      btnDel.className = "btn sm";
      btnDel.dataset.focusable = "true";
      btnDel.textContent = t("btnDelete");
      btnDel.addEventListener("click", () => deleteItem(it.id));
      row.appendChild(btnDel);

      wrap.appendChild(row);
    });
  }

  function applyState(next) {
    if (!next || typeof next !== "object") return;
    state = Object.assign({}, state, next);
    if (state.hotspot && state.hotspot.active) {
      connMode = "hotspot";
    }
    render();
  }

  async function togglePrimaryAction() {
    busy = true;
    render();
    try {
      if (connMode === "hotspot") {
        const hs = state.hotspot || { active: false };
        if (hs.active) {
          const res = await rpc("stopHotspot");
          applyState(res);
          toast(t("toastHotspotStopped"), "info");
        } else {
          const res = await rpc("startHotspot", { autoClipboard: state.autoClipboard });
          hotspotStep = 1;
          applyState(res);
          toast(t("toastHotspotStarted"), "success");
        }
      } else if (state.running) {
        const res = await rpc("stopServer");
        applyState(res);
        toast(t("toastStopped"), "info");
      } else {
        const res = await rpc("startServer", { autoClipboard: state.autoClipboard });
        applyState(res);
        toast(t("toastStarted"), "success");
      }
    } catch (err) {
      toast(err.message, "error");
    } finally {
      busy = false;
      render();
    }
  }

  async function selectIp(ip) {
    try {
      const res = await rpc("selectIp", { ip });
      applyState(res);
    } catch (err) {
      toast(err.message, "error");
    }
  }

  async function sendClipboard(customText) {
    try {
      const res = await rpc("sendClipboardText", customText ? { text: customText } : {});
      if (res && res.sharedTexts) {
        state.sharedTexts = res.sharedTexts;
      }
      if (res && res.ok) {
        $("quickTextInput").value = "";
        toast(t("toastClipSent"), "success");
      } else {
        toast(t("toastClipEmpty"), "warn");
      }
      render();
    } catch (err) {
      toast(err.message, "error");
    }
  }

  async function refreshScreenshots() {
    try {
      const res = await rpc("listScreenshots");
      if (res && Array.isArray(res.screenshots)) {
        state.sharedFiles = res.screenshots;
        render();
      }
    } catch (err) {
      toast(err.message, "error");
    }
  }

  async function toggleAutoClipboard() {
    const next = !state.autoClipboard;
    try {
      const res = await rpc("setAutoClipboard", { enabled: next });
      state.autoClipboard = res ? !!res.autoClipboard : next;
      if (window.HaloDeckPlugin && window.HaloDeckPlugin.storage) {
        await window.HaloDeckPlugin.storage.set("autoClipboard", state.autoClipboard).catch(() => {});
      }
      render();
    } catch (err) {
      toast(err.message, "error");
    }
  }

  async function openFolder() {
    try {
      await rpc("openReceiveDir", { openExplorer: true });
    } catch (err) {
      toast(err.message, "error");
    }
  }

  async function deleteItem(id) {
    try {
      const res = await rpc("deleteReceivedItem", { id, deleteFile: false });
      if (res && Array.isArray(res.receivedItems)) {
        state.receivedItems = res.receivedItems;
        render();
      }
    } catch (err) {
      toast(err.message, "error");
    }
  }

  async function clearHistory() {
    try {
      const res = await rpc("clearHistory");
      if (res && Array.isArray(res.receivedItems)) {
        state.receivedItems = res.receivedItems;
        render();
      }
    } catch (err) {
      toast(err.message, "error");
    }
  }

  $("btnToggleServer").addEventListener("click", togglePrimaryAction);
  $("btnModeLan").addEventListener("click", () => { connMode = "lan"; render(); });
  $("btnModeHotspot").addEventListener("click", () => { connMode = "hotspot"; render(); });
  $("btnStep1").addEventListener("click", () => { hotspotStep = 1; render(); });
  $("btnStep2").addEventListener("click", () => { hotspotStep = 2; render(); });
  $("btnStepAction").addEventListener("click", () => { hotspotStep = hotspotStep === 1 ? 2 : 1; render(); });
  $("tabSend").addEventListener("click", () => { activeTab = "send"; render(); });
  $("tabRecv").addEventListener("click", () => { activeTab = "recv"; render(); });
  $("btnSendClip").addEventListener("click", () => sendClipboard(""));
  $("btnSendQuickText").addEventListener("click", () => {
    const v = $("quickTextInput").value.trim();
    if (v) sendClipboard(v);
  });
  $("btnRefreshShots").addEventListener("click", refreshScreenshots);
  $("btnOpenFolder").addEventListener("click", openFolder);
  $("btnToggleAutoClip").addEventListener("click", toggleAutoClipboard);
  $("btnClearHistory").addEventListener("click", clearHistory);

  // Hook for headless preview testing & live state injection
  window.__LAN_DROP_PREVIEW__ = function (mockState, opts) {
    if (opts && opts.lang) lang = resolveLang(opts.lang);
    if (opts && opts.tab) activeTab = opts.tab;
    if (opts && opts.mode) connMode = opts.mode;
    if (opts && opts.step) hotspotStep = opts.step;
    applyState(mockState);
    if (opts && opts.mode) {
      connMode = opts.mode;
      render();
    }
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

    sdk.on("lanDropEvent", (data) => {
      if (!data || !data.item) return;
      state.receivedItems = [data.item].concat((state.receivedItems || []).filter((x) => x.id !== data.item.id)).slice(0, 50);
      render();
      if (data.type === "file") {
        toast(t("toastRecvFile") + (data.item.name || ""), "success");
      } else if (data.type === "text") {
        toast(t("toastRecvText"), "success");
      }
    });

    try {
      const ctx = await sdk.ready();
      if (ctx && ctx.language) lang = resolveLang(ctx.language);
      const savedAuto = await sdk.storage.get("autoClipboard").catch(() => null);
      if (typeof savedAuto === "boolean") state.autoClipboard = savedAuto;
      const st = await rpc("getStatus");
      applyState(st);
      if (!state.running) {
        const shots = await rpc("listScreenshots").catch(() => null);
        if (shots && Array.isArray(shots.screenshots)) {
          state.sharedFiles = shots.screenshots;
          render();
        }
      }
    } catch {
      render();
    }
  }

  init();
})();
