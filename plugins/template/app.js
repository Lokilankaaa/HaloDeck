(function () {
  "use strict";

  const I18N = {
    "zh-CN": {
      title: "HaloDeck 插件模板",
      sub: "双主题 · 中英双语 · 440px QAM · JSON-RPC 2.0 后端",
      badgeReady: "已就绪",
      placeholder: "输入一条测试备忘，保存到插件 KV...",
      save: "保存",
      ping: "测试后端 Ping",
      openData: "打开数据目录",
      savedToast: "已保存到隔离 KV 存储",
      pinging: "正在调用后端 worker.ps1...",
      idle: "等待操作：可保存备忘或测试后端连通性。"
    },
    "en-US": {
      title: "HaloDeck Plugin Starter",
      sub: "Dual Theme · Bilingual · 440px QAM · JSON-RPC 2.0 Backend",
      badgeReady: "Ready",
      placeholder: "Type a note to save into plugin storage...",
      save: "Save",
      ping: "Ping Backend",
      openData: "Open Data Folder",
      savedToast: "Saved to isolated KV storage",
      pinging: "Calling backend worker.ps1...",
      idle: "Ready: save a note or test backend connectivity."
    }
  };

  let lang = "zh-CN";
  const $ = (id) => document.getElementById(id);

  function resolveLang(raw) {
    return String(raw || "").toLowerCase().startsWith("en") ? "en-US" : "zh-CN";
  }

  function t(key) {
    return (I18N[lang] && I18N[lang][key]) || I18N["zh-CN"][key] || key;
  }

  function applyTranslations() {
    $("titleText").textContent = t("title");
    $("subText").textContent = t("sub");
    $("statusBadge").textContent = t("badgeReady");
    $("noteInput").placeholder = t("placeholder");
    $("btnSave").textContent = t("save");
    $("btnPing").textContent = t("ping");
    $("btnOpenData").textContent = t("openData");
    if (!$("outputBox").dataset.hasOutput) {
      $("outputBox").textContent = t("idle");
    }
  }

  function setOutput(text) {
    $("outputBox").dataset.hasOutput = "1";
    $("outputBox").textContent = text;
  }

  async function init() {
    const sdk = window.HaloDeckPlugin;
    lang = resolveLang(sdk ? sdk.getLanguage() : document.documentElement.lang);
    applyTranslations();

    if (!sdk) return;

    sdk.onLanguageChange((nextLang) => {
      lang = resolveLang(nextLang);
      applyTranslations();
    });

    sdk.on("progress", (data) => {
      if (data && data.text) {
        setOutput(`[event] ${data.text} (${data.percent || 0}%)`);
      }
    });

    try {
      const ctx = await sdk.ready();
      if (ctx && ctx.language) {
        lang = resolveLang(ctx.language);
        applyTranslations();
      }
      const saved = await sdk.storage.get("note");
      if (typeof saved === "string") {
        $("noteInput").value = saved;
      }
    } catch {
      // Allow standalone preview outside HaloDeck host
    }
  }

  $("btnSave").addEventListener("click", async () => {
    const val = $("noteInput").value.trim();
    if (!window.HaloDeckPlugin) {
      setOutput(`storage.set("note", ${JSON.stringify(val)})`);
      return;
    }
    try {
      await window.HaloDeckPlugin.storage.set("note", val);
      setOutput(`storage.set("note") OK -> ${JSON.stringify(val)}`);
      window.HaloDeckPlugin.ui.toast(t("savedToast"), "success");
    } catch (err) {
      setOutput(`Error: ${err.message}`);
      window.HaloDeckPlugin.ui.toast(err.message, "error");
    }
  });

  $("btnPing").addEventListener("click", async () => {
    setOutput(t("pinging"));
    if (!window.HaloDeckPlugin) {
      setOutput('{"pong":true,"mock":true}');
      return;
    }
    try {
      const res = await window.HaloDeckPlugin.backend.call("ping", {
        message: $("noteInput").value.trim() || "hello"
      });
      setOutput(JSON.stringify(res, null, 2));
    } catch (err) {
      setOutput(`Error: ${err.message}`);
      window.HaloDeckPlugin.ui.toast(err.message, "error");
    }
  });

  $("btnOpenData").addEventListener("click", async () => {
    if (!window.HaloDeckPlugin) return;
    try {
      await window.HaloDeckPlugin.shell.openDataFolder();
    } catch (err) {
      window.HaloDeckPlugin.ui.toast(err.message, "error");
    }
  });

  init();
})();
