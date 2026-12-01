param()
$ErrorActionPreference = "Stop"
[Console]::InputEncoding  = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

$receiveDir = if ($env:HALODECK_LANDROP_DIR) {
    $env:HALODECK_LANDROP_DIR
} else {
    Join-Path ([Environment]::GetFolderPath("UserProfile")) "Downloads\HaloDeckDrop"
}
New-Item -ItemType Directory -Force -Path $receiveDir | Out-Null

$stdoutLock = New-Object object

function Write-RpcLine([hashtable]$Payload) {
    $json = ($Payload | ConvertTo-Json -Compress -Depth 10)
    [System.Threading.Monitor]::Enter($stdoutLock)
    try {
        [Console]::Out.WriteLine($json)
        [Console]::Out.Flush()
    } finally {
        [System.Threading.Monitor]::Exit($stdoutLock)
    }
}

$sync = [hashtable]::Synchronized(@{
    Running        = $false
    Port           = 0
    Token          = ""
    SelectedIp     = ""
    Ips            = [System.Collections.ArrayList]::Synchronized((New-Object System.Collections.ArrayList))
    BindScope      = "stopped"
    FirewallHint   = ""
    ReceiveDir     = $receiveDir
    AutoClipboard  = $true
    ReceivedItems  = [System.Collections.ArrayList]::Synchronized((New-Object System.Collections.ArrayList))
    SharedTexts    = [System.Collections.ArrayList]::Synchronized((New-Object System.Collections.ArrayList))
    Screenshots    = [System.Collections.ArrayList]::Synchronized((New-Object System.Collections.ArrayList))
    ScreenshotMap  = [hashtable]::Synchronized(@{})
    Listener       = $null
    DeviceName     = $env:COMPUTERNAME
})

$script:httpRunspace = $null
$script:httpPs = $null
$script:httpAsync = $null

$mobileHtml = @'
<!DOCTYPE html>
<html lang="zh-CN">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0, viewport-fit=cover" />
  <title>HaloDeck LAN Drop</title>
  <style>
    :root {
      --bg: #0e1014;
      --card: #181c23;
      --well: #101319;
      --text: #f2f5fa;
      --sub: #9aa5b8;
      --border: rgba(255,255,255,0.10);
      --accent: #1a8cff;
      --ok: #22c55e;
      --err: #ef4444;
    }
    @media (prefers-color-scheme: light) {
      :root {
        --bg: #edf2f9;
        --card: #ffffff;
        --well: #e3ecf7;
        --text: #0f172a;
        --sub: #475569;
        --border: rgba(15,23,42,0.12);
        --accent: #2563eb;
      }
    }
    * { box-sizing: border-box; margin: 0; padding: 0; }
    body {
      background: var(--bg);
      color: var(--text);
      font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", "PingFang SC", "Microsoft YaHei", sans-serif;
      font-size: 14px;
      line-height: 1.45;
      padding: 14px 14px 32px;
    }
    .wrap { max-width: 560px; margin: 0 auto; display: flex; flex-direction: column; gap: 12px; }
    .top { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
    .brand { font-size: 16px; font-weight: 700; }
    .dev { font-size: 12px; color: var(--sub); }
    .lang-btn {
      padding: 6px 10px; border-radius: 999px; border: 1px solid var(--border);
      background: var(--card); color: var(--text); font-size: 12px; font-weight: 600;
    }
    .card {
      background: var(--card); border: 1px solid var(--border);
      border-radius: 14px; padding: 14px; display: flex; flex-direction: column; gap: 10px;
    }
    .ctitle { font-size: 14px; font-weight: 700; display: flex; justify-content: space-between; align-items: center; }
    .csub { font-size: 12px; color: var(--sub); }
    .dropzone {
      border: 1.5px dashed var(--accent); border-radius: 12px; padding: 18px 12px;
      text-align: center; background: var(--well); cursor: pointer;
    }
    .dropzone input { display: none; }
    .progress-wrap { height: 6px; border-radius: 999px; background: var(--well); overflow: hidden; display: none; }
    .progress-bar { height: 100%; width: 0%; background: var(--accent); transition: width 0.12s linear; }
    textarea {
      width: 100%; min-height: 76px; resize: vertical; padding: 10px; border-radius: 10px;
      border: 1px solid var(--border); background: var(--well); color: var(--text); font: inherit;
    }
    .btn {
      padding: 10px 14px; border-radius: 10px; border: 1px solid var(--border);
      background: var(--well); color: var(--text); font-weight: 600; font-size: 13px; cursor: pointer;
    }
    .btn.primary { background: var(--accent); border-color: transparent; color: #fff; }
    .status { font-size: 12px; color: var(--sub); min-height: 16px; }
    .status.ok { color: var(--ok); }
    .status.err { color: var(--err); }
    .list { display: flex; flex-direction: column; gap: 8px; }
    .item {
      display: flex; align-items: center; justify-content: space-between; gap: 8px;
      padding: 9px 10px; border-radius: 10px; background: var(--well); border: 1px solid var(--border);
    }
    .item-main { min-width: 0; flex: 1; }
    .item-name { font-size: 13px; font-weight: 600; overflow-wrap: anywhere; }
    .item-meta { font-size: 11px; color: var(--sub); margin-top: 2px; }
    .grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px; }
    .shot {
      display: flex; flex-direction: column; background: var(--well); border: 1px solid var(--border);
      border-radius: 10px; overflow: hidden; text-decoration: none; color: inherit;
    }
    .shot img { width: 100%; aspect-ratio: 16 / 10; object-fit: cover; display: block; background: #000; }
    .shot-cap { padding: 6px 8px; font-size: 11px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  </style>
</head>
<body>
  <div class="wrap">
    <div class="top">
      <div>
        <div class="brand">HaloDeck LAN Drop</div>
        <div id="devInfo" class="dev">Connected</div>
      </div>
      <button id="langBtn" class="lang-btn" type="button">EN / 中文</button>
    </div>

    <div class="card">
      <div class="ctitle"><span id="lblUpload"></span><span id="lblMax" class="csub"></span></div>
      <label class="dropzone" for="fileInput">
        <div id="lblDrop" style="font-weight:600;"></div>
        <div id="lblDropSub" class="csub" style="margin-top:4px;"></div>
        <input id="fileInput" type="file" multiple />
      </label>
      <div id="progWrap" class="progress-wrap"><div id="progBar" class="progress-bar"></div></div>
      <div id="uploadStatus" class="status"></div>
    </div>

    <div class="card">
      <div class="ctitle"><span id="lblText"></span></div>
      <textarea id="textInput"></textarea>
      <button id="btnSendText" class="btn primary" type="button"></button>
      <div id="textStatus" class="status"></div>
    </div>

    <div class="card">
      <div class="ctitle">
        <span id="lblShared"></span>
        <button id="btnRefresh" class="btn" type="button" style="padding:5px 10px;font-size:12px;"></button>
      </div>
      <div id="sharedList" class="list"></div>
    </div>

    <div class="card">
      <div class="ctitle"><span id="lblShots"></span></div>
      <div id="shotGrid" class="grid"></div>
    </div>
  </div>

  <script>
    (function () {
      const token = new URLSearchParams(location.search).get("t") || "";
      let lang = (navigator.language || "zh").toLowerCase().startsWith("en") ? "en" : "zh";
      const T = {
        zh: {
          upload: "发文件给掌机", max: "单文件 ≤ 200MB", drop: "点击选择文件 / 照片 / Mod 压缩包",
          dropSub: "支持多选，自动保存到掌机 HaloDeckDrop 目录",
          text: "发文字 / 链接 / 密码给掌机", textPh: "输入或粘贴文字，可自动写入掌机剪贴板...",
          sendText: "发送到掌机", shared: "掌机发来的剪贴板", shots: "掌机原图截图（点击下载）",
          refresh: "刷新", copy: "复制", copied: "已复制", emptyShared: "暂无掌机共享文字",
          emptyShots: "未发现最近截图", uploading: "上传中：", uploaded: "上传成功：",
          sentOk: "已发送到掌机", failed: "失败："
        },
        en: {
          upload: "Send Files to Handheld", max: "Up to 200MB / file", drop: "Tap to pick files / photos / Mod zips",
          dropSub: "Multi-file supported, saved to HaloDeckDrop folder",
          text: "Send Text / URL / Password", textPh: "Type or paste text to send to handheld clipboard...",
          sendText: "Send to Handheld", shared: "From Handheld Clipboard", shots: "Handheld Screenshots (Tap to Save)",
          refresh: "Refresh", copy: "Copy", copied: "Copied", emptyShared: "No shared text yet",
          emptyShots: "No recent screenshots found", uploading: "Uploading: ", uploaded: "Uploaded: ",
          sentOk: "Sent to handheld", failed: "Failed: "
        }
      };
      const $ = (id) => document.getElementById(id);
      const tr = (k) => T[lang][k];

      function renderLabels() {
        $("lblUpload").textContent = tr("upload");
        $("lblMax").textContent = tr("max");
        $("lblDrop").textContent = tr("drop");
        $("lblDropSub").textContent = tr("dropSub");
        $("lblText").textContent = tr("text");
        $("textInput").placeholder = tr("textPh");
        $("btnSendText").textContent = tr("sendText");
        $("lblShared").textContent = tr("shared");
        $("lblShots").textContent = tr("shots");
        $("btnRefresh").textContent = tr("refresh");
      }

      $("langBtn").addEventListener("click", () => {
        lang = lang === "zh" ? "en" : "zh";
        renderLabels();
        loadState();
      });

      function setStatus(id, msg, kind) {
        const el = $(id);
        el.textContent = msg;
        el.className = "status" + (kind ? " " + kind : "");
      }

      function uploadOne(file) {
        return new Promise((resolve, reject) => {
          const xhr = new XMLHttpRequest();
          xhr.open("POST", "/api/upload?t=" + encodeURIComponent(token) + "&name=" + encodeURIComponent(file.name));
          xhr.setRequestHeader("X-Token", token);
          xhr.setRequestHeader("X-Filename", encodeURIComponent(file.name));
          xhr.upload.onprogress = (ev) => {
            if (ev.lengthComputable) {
              const pct = Math.round((ev.loaded / ev.total) * 100);
              $("progWrap").style.display = "block";
              $("progBar").style.width = pct + "%";
              setStatus("uploadStatus", tr("uploading") + file.name + " (" + pct + "%)", "");
            }
          };
          xhr.onload = () => {
            if (xhr.status >= 200 && xhr.status < 300) resolve();
            else reject(new Error("HTTP " + xhr.status));
          };
          xhr.onerror = () => reject(new Error("Network error"));
          xhr.send(file);
        });
      }

      $("fileInput").addEventListener("change", async (e) => {
        const files = Array.from(e.target.files || []);
        if (!files.length) return;
        try {
          for (const f of files) {
            await uploadOne(f);
          }
          setStatus("uploadStatus", tr("uploaded") + files.map((x) => x.name).join(", "), "ok");
        } catch (err) {
          setStatus("uploadStatus", tr("failed") + err.message, "err");
        } finally {
          setTimeout(() => { $("progWrap").style.display = "none"; $("progBar").style.width = "0%"; }, 800);
          e.target.value = "";
        }
      });

      $("btnSendText").addEventListener("click", async () => {
        const val = $("textInput").value.trim();
        if (!val) return;
        try {
          const res = await fetch("/api/text?t=" + encodeURIComponent(token), {
            method: "POST",
            headers: { "Content-Type": "application/json", "X-Token": token },
            body: JSON.stringify({ text: val })
          });
          if (!res.ok) throw new Error("HTTP " + res.status);
          $("textInput").value = "";
          setStatus("textStatus", tr("sentOk"), "ok");
        } catch (err) {
          setStatus("textStatus", tr("failed") + err.message, "err");
        }
      });

      async function loadState() {
        try {
          const res = await fetch("/api/state?t=" + encodeURIComponent(token), { headers: { "X-Token": token } });
          if (!res.ok) return;
          const st = await res.json();
          $("devInfo").textContent = st.deviceName || "HaloDeck";

          const sl = $("sharedList");
          sl.innerHTML = "";
          const texts = Array.isArray(st.sharedTexts) ? st.sharedTexts : [];
          if (!texts.length) {
            const p = document.createElement("div");
            p.className = "csub";
            p.textContent = tr("emptyShared");
            sl.appendChild(p);
          } else {
            texts.forEach((it) => {
              const row = document.createElement("div");
              row.className = "item";
              const main = document.createElement("div");
              main.className = "item-main";
              const nm = document.createElement("div");
              nm.className = "item-name";
              nm.textContent = it.text || "";
              const mt = document.createElement("div");
              mt.className = "item-meta";
              mt.textContent = it.time || "";
              main.appendChild(nm);
              main.appendChild(mt);
              const btn = document.createElement("button");
              btn.className = "btn";
              btn.type = "button";
              btn.textContent = tr("copy");
              btn.onclick = () => {
                if (navigator.clipboard) navigator.clipboard.writeText(it.text || "");
                btn.textContent = tr("copied");
                setTimeout(() => { btn.textContent = tr("copy"); }, 1200);
              };
              row.appendChild(main);
              row.appendChild(btn);
              sl.appendChild(row);
            });
          }

          const sg = $("shotGrid");
          sg.innerHTML = "";
          const shots = Array.isArray(st.screenshots) ? st.screenshots : [];
          if (!shots.length) {
            const p = document.createElement("div");
            p.className = "csub";
            p.textContent = tr("emptyShots");
            sg.appendChild(p);
          } else {
            shots.forEach((s) => {
              const a = document.createElement("a");
              a.className = "shot";
              const url = "/api/screenshot?id=" + encodeURIComponent(s.id) + "&t=" + encodeURIComponent(token);
              a.href = url;
              a.download = s.name || "screenshot.png";
              const img = document.createElement("img");
              img.loading = "lazy";
              img.src = url;
              img.alt = s.name || "";
              const cap = document.createElement("div");
              cap.className = "shot-cap";
              cap.textContent = s.name || s.id;
              a.appendChild(img);
              a.appendChild(cap);
              sg.appendChild(a);
            });
          }
        } catch {}
      }

      $("btnRefresh").addEventListener("click", loadState);
      renderLabels();
      loadState();
      setInterval(loadState, 4000);
    })();
  </script>
</body>
</html>
'@

function Get-LanIpv4List {
    $candidates = New-Object System.Collections.Generic.List[object]
    $virtualPattern = '(?i)(vEthernet|Hyper-V|VMware|VirtualBox|WSL|ZeroTier|Tailscale|Radmin|Loopback|Bluetooth|Npcap|TAP-Windows|OpenVPN|WireGuard|Meta|Clash|Sing-box)'
    try {
        $nics = [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces()
        foreach ($nic in $nics) {
            if ($nic.OperationalStatus -ne [System.Net.NetworkInformation.OperationalStatus]::Up) { continue }
            if ($nic.NetworkInterfaceType -eq [System.Net.NetworkInformation.NetworkInterfaceType]::Loopback) { continue }
            if ($nic.NetworkInterfaceType -eq [System.Net.NetworkInformation.NetworkInterfaceType]::Tunnel) { continue }

            $label = "$($nic.Name) $($nic.Description)"
            $isVirtual = ($label -match $virtualPattern)
            $props = $nic.GetIPProperties()
            foreach ($ua in $props.UnicastAddresses) {
                if ($ua.Address.AddressFamily -ne [System.Net.Sockets.AddressFamily]::InterNetwork) { continue }
                $ipStr = $ua.Address.IPAddressToString
                if ($ipStr.StartsWith("127.") -or $ipStr.StartsWith("169.254.")) { continue }

                $score = 50
                if (-not $isVirtual) { $score += 100 }
                if ($nic.NetworkInterfaceType -eq [System.Net.NetworkInformation.NetworkInterfaceType]::Wireless80211) { $score += 40 }
                elseif ($nic.NetworkInterfaceType -eq [System.Net.NetworkInformation.NetworkInterfaceType]::Ethernet) { $score += 30 }
                if ($ipStr.StartsWith("192.168.") -or $ipStr.StartsWith("10.") -or ($ipStr -match '^172\.(1[6-9]|2[0-9]|3[0-1])\.')) {
                    $score += 20
                }
                if ($props.GatewayAddresses.Count -gt 0) { $score += 15 }

                $candidates.Add([pscustomobject]@{
                    ip    = $ipStr
                    name  = $nic.Name
                    type  = $nic.NetworkInterfaceType.ToString()
                    score = $score
                })
            }
        }
    } catch {
        [Console]::Error.WriteLine("[lan-drop] IP enum warning: $($_.Exception.Message)")
    }

    $sorted = @($candidates | Sort-Object -Property score -Descending | Group-Object ip | ForEach-Object { $_.Group[0] })
    if ($sorted.Count -eq 0) {
        return @(@{ ip = "127.0.0.1"; name = "Loopback"; type = "Loopback" })
    }
    return @($sorted | ForEach-Object { @{ ip = $_.ip; name = $_.name; type = $_.type } })
}

function New-PairingToken {
    $chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] 6
    $rng.GetBytes($bytes)
    $rng.Dispose()
    $sb = New-Object System.Text.StringBuilder
    for ($i = 0; $i -lt 6; $i++) {
        [void]$sb.Append($chars[$bytes[$i] % $chars.Length])
    }
    return $sb.ToString()
}

function Refresh-Screenshots {
    $dirs = New-Object System.Collections.Generic.List[object]
    $winShots = Join-Path ([Environment]::GetFolderPath("MyPictures")) "Screenshots"
    if (Test-Path $winShots) {
        $dirs.Add(@{ Path = $winShots; Source = "Windows" })
    }

    $steamRoots = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
    try {
        $regPath = (Get-ItemProperty -Path "HKCU:\Software\Valve\Steam" -Name "SteamPath" -ErrorAction SilentlyContinue).SteamPath
        if ($regPath) { [void]$steamRoots.Add(($regPath -replace '/', '\')) }
    } catch {}
    foreach ($fallback in @("C:\Program Files (x86)\Steam", "C:\Steam", "D:\Steam")) {
        if (Test-Path $fallback) { [void]$steamRoots.Add($fallback) }
    }
    foreach ($sr in $steamRoots) {
        $ud = Join-Path $sr "userdata"
        if (Test-Path $ud) {
            Get-ChildItem -Path $ud -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                $remote = Join-Path $_.FullName "760\remote"
                if (Test-Path $remote) {
                    Get-ChildItem -Path $remote -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                        $ssDir = Join-Path $_.FullName "screenshots"
                        if (Test-Path $ssDir) {
                            $dirs.Add(@{ Path = $ssDir; Source = "Steam" })
                        }
                    }
                }
            }
        }
    }

    $exts = @(".png", ".jpg", ".jpeg", ".webp")
    $found = New-Object System.Collections.Generic.List[object]
    foreach ($d in $dirs) {
        Get-ChildItem -Path $d.Path -File -ErrorAction SilentlyContinue | Where-Object {
            $exts -contains $_.Extension.ToLowerInvariant()
        } | ForEach-Object {
            $found.Add([pscustomobject]@{
                FullName = $_.FullName
                Name     = $_.Name
                Size     = [long]$_.Length
                MtimeUtc = $_.LastWriteTimeUtc
                Source   = $d.Source
            })
        }
    }

    $top = @($found | Sort-Object MtimeUtc -Descending | Select-Object -First 12)
    $sync.Screenshots.Clear()
    $sync.ScreenshotMap.Clear()
    $idx = 0
    foreach ($item in $top) {
        $idx++
        $sid = "ss_$idx"
        $meta = @{
            id     = $sid
            name   = $item.Name
            size   = $item.Size
            mtime  = $item.MtimeUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
            source = $item.Source
        }
        [void]$sync.Screenshots.Add($meta)
        $sync.ScreenshotMap[$sid] = $item.FullName
    }
    return @($sync.Screenshots)
}

function Get-StatusPayload {
    $url = ""
    if ($sync.Running -and $sync.Port -gt 0 -and $sync.Token) {
        $hostIp = if ($sync.BindScope -eq "localhost_only") { "127.0.0.1" } elseif ($sync.SelectedIp) { $sync.SelectedIp } else { "127.0.0.1" }
        $url = "http://${hostIp}:$($sync.Port)/?t=$($sync.Token)"
    }
    return @{
        running       = [bool]$sync.Running
        port          = [int]$sync.Port
        token         = [string]$sync.Token
        selectedIp    = [string]$sync.SelectedIp
        ips           = @($sync.Ips)
        url           = $url
        bindScope     = [string]$sync.BindScope
        firewallHint  = [string]$sync.FirewallHint
        receiveDir    = [string]$sync.ReceiveDir
        receivedItems = @($sync.ReceivedItems)
        sharedTexts   = @($sync.SharedTexts)
        sharedFiles   = @($sync.Screenshots)
        autoClipboard = [bool]$sync.AutoClipboard
    }
}

function Stop-LanServer {
    $sync.Running = $false
    if ($null -ne $sync.Listener) {
        try { $sync.Listener.Stop() } catch {}
        try { $sync.Listener.Close() } catch {}
        $sync.Listener = $null
    }
    if ($null -ne $script:httpPs) {
        try {
            if ($null -ne $script:httpAsync) {
                [void]$script:httpAsync.AsyncWaitHandle.WaitOne(1200)
            }
        } catch {}
        try { $script:httpPs.Dispose() } catch {}
        $script:httpPs = $null
        $script:httpAsync = $null
    }
    if ($null -ne $script:httpRunspace) {
        try { $script:httpRunspace.Close() } catch {}
        try { $script:httpRunspace.Dispose() } catch {}
        $script:httpRunspace = $null
    }
    $sync.Port = 0
    $sync.Token = ""
    $sync.BindScope = "stopped"
    $sync.FirewallHint = ""
}

$httpWorkerScript = {
    param($sync, $stdoutLock, $mobileHtml)

    function Emit-Event([string]$Type, $Item) {
        $payload = @{
            jsonrpc = "2.0"
            method  = "event"
            params  = @{
                name = "lanDropEvent"
                data = @{
                    type = $Type
                    item = $Item
                }
            }
        }
        $line = ($payload | ConvertTo-Json -Compress -Depth 8)
        [System.Threading.Monitor]::Enter($stdoutLock)
        try {
            [Console]::Out.WriteLine($line)
            [Console]::Out.Flush()
        } finally {
            [System.Threading.Monitor]::Exit($stdoutLock)
        }
    }

    function Send-Bytes($Response, [int]$StatusCode, [string]$ContentType, [byte[]]$Bytes) {
        $Response.StatusCode = $StatusCode
        $Response.ContentType = $ContentType
        $Response.ContentLength64 = $Bytes.LongLength
        $Response.OutputStream.Write($Bytes, 0, $Bytes.Length)
        $Response.OutputStream.Close()
    }

    function Send-JsonResp($Response, [int]$StatusCode, $Obj) {
        $json = ($Obj | ConvertTo-Json -Compress -Depth 8)
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($json)
        Send-Bytes $Response $StatusCode "application/json; charset=utf-8" $bytes
    }

    function Sanitize-FileName([string]$RawName) {
        $decoded = ""
        if ($RawName) {
            try { $decoded = [System.Uri]::UnescapeDataString($RawName) } catch { $decoded = $RawName }
        }
        $leaf = [System.IO.Path]::GetFileName(($decoded -replace '\\', '/'))
        if ([string]::IsNullOrWhiteSpace($leaf)) {
            $leaf = "upload_$(Get-Date -Format 'yyyyMMdd_HHmmss').bin"
        }
        foreach ($ch in [System.IO.Path]::GetInvalidFileNameChars()) {
            $leaf = $leaf.Replace([string]$ch, "_")
        }
        $leaf = ($leaf -replace '\.\.+', '_').Trim().Trim('.')
        if ([string]::IsNullOrWhiteSpace($leaf)) {
            $leaf = "upload_$(Get-Date -Format 'yyyyMMdd_HHmmss').bin"
        }
        if ($leaf.Length -gt 140) {
            $ext = [System.IO.Path]::GetExtension($leaf)
            $base = [System.IO.Path]::GetFileNameWithoutExtension($leaf)
            $keep = [Math]::Max(1, 140 - $ext.Length)
            $leaf = $base.Substring(0, [Math]::Min($base.Length, $keep)) + $ext
        }
        return $leaf
    }

    $listener = $sync.Listener
    $maxUploadBytes = 209715200L # 200 MB

    while ($sync.Running -and $null -ne $listener -and $listener.IsListening) {
        $ctx = $null
        try {
            $ctx = $listener.GetContext()
        } catch {
            break
        }
        if ($null -eq $ctx) { continue }

        $req = $ctx.Request
        $res = $ctx.Response
        try {
            $reqToken = $req.Headers["X-Token"]
            if ([string]::IsNullOrEmpty($reqToken)) {
                $reqToken = $req.QueryString["t"]
            }
            if ([string]::IsNullOrEmpty($reqToken) -or $reqToken -cne $sync.Token) {
                Send-JsonResp $res 401 @{ error = "Unauthorized" }
                continue
            }

            $path = $req.Url.AbsolutePath
            $verb = $req.HttpMethod.ToUpperInvariant()

            if ($verb -eq "GET" -and ($path -eq "/" -or $path -eq "/index.html")) {
                $htmlBytes = [System.Text.Encoding]::UTF8.GetBytes($mobileHtml)
                Send-Bytes $res 200 "text/html; charset=utf-8" $htmlBytes
                continue
            }

            if ($verb -eq "GET" -and $path -eq "/api/state") {
                Send-JsonResp $res 200 @{
                    deviceName    = $sync.DeviceName
                    sharedTexts   = @($sync.SharedTexts)
                    screenshots   = @($sync.Screenshots)
                    receivedCount = $sync.ReceivedItems.Count
                    autoClipboard = [bool]$sync.AutoClipboard
                }
                continue
            }

            if ($verb -eq "GET" -and $path -eq "/api/screenshot") {
                $sid = $req.QueryString["id"]
                if ([string]::IsNullOrWhiteSpace($sid) -or -not $sync.ScreenshotMap.ContainsKey($sid)) {
                    Send-JsonResp $res 404 @{ error = "Screenshot not found" }
                    continue
                }
                $fullPath = [string]$sync.ScreenshotMap[$sid]
                if (-not (Test-Path -LiteralPath $fullPath)) {
                    Send-JsonResp $res 404 @{ error = "File missing" }
                    continue
                }
                $ext = [System.IO.Path]::GetExtension($fullPath).ToLowerInvariant()
                $mime = switch ($ext) {
                    ".jpg"  { "image/jpeg" }
                    ".jpeg" { "image/jpeg" }
                    ".webp" { "image/webp" }
                    default { "image/png" }
                }
                $fileName = [System.IO.Path]::GetFileName($fullPath)
                $res.StatusCode = 200
                $res.ContentType = $mime
                $res.AddHeader("Content-Disposition", "inline; filename=""$($fileName -replace '"', '')""")
                $fs = [System.IO.File]::OpenRead($fullPath)
                try {
                    $res.ContentLength64 = $fs.Length
                    $fs.CopyTo($res.OutputStream)
                } finally {
                    $fs.Dispose()
                    $res.OutputStream.Close()
                }
                continue
            }

            if ($verb -eq "POST" -and $path -eq "/api/text") {
                $reader = New-Object System.IO.StreamReader($req.InputStream, [System.Text.Encoding]::UTF8)
                $body = $reader.ReadToEnd()
                $reader.Dispose()
                if ($body.Length -gt 65536) {
                    Send-JsonResp $res 413 @{ error = "Text too large" }
                    continue
                }
                $parsed = $body | ConvertFrom-Json
                $textVal = [string]$parsed.text
                if ([string]::IsNullOrWhiteSpace($textVal)) {
                    Send-JsonResp $res 400 @{ error = "Empty text" }
                    continue
                }
                $copied = $false
                if ($sync.AutoClipboard) {
                    try {
                        Set-Clipboard -Value $textVal -ErrorAction Stop
                        $copied = $true
                    } catch {}
                }
                $item = @{
                    id     = "txt_" + [Guid]::NewGuid().ToString("N").Substring(0, 8)
                    kind   = "text"
                    text   = $textVal
                    copied = $copied
                    time   = (Get-Date).ToString("HH:mm:ss")
                }
                $sync.ReceivedItems.Insert(0, $item)
                while ($sync.ReceivedItems.Count -gt 50) {
                    $sync.ReceivedItems.RemoveAt($sync.ReceivedItems.Count - 1)
                }
                Emit-Event "text" $item
                Send-JsonResp $res 200 @{ ok = $true; item = $item }
                continue
            }

            if ($verb -eq "POST" -and $path -eq "/api/upload") {
                $rawName = $req.Headers["X-Filename"]
                if ([string]::IsNullOrWhiteSpace($rawName)) { $rawName = $req.QueryString["name"] }
                $safeName = Sanitize-FileName $rawName

                $rootDir = [System.IO.Path]::GetFullPath($sync.ReceiveDir)
                New-Item -ItemType Directory -Force -Path $rootDir | Out-Null
                $rootPrefix = $rootDir.TrimEnd('\', '/') + [System.IO.Path]::DirectorySeparatorChar

                $baseName = [System.IO.Path]::GetFileNameWithoutExtension($safeName)
                $ext = [System.IO.Path]::GetExtension($safeName)
                $finalName = $safeName
                $destPath = [System.IO.Path]::GetFullPath((Join-Path $rootDir $finalName))
                $counter = 1
                while (Test-Path -LiteralPath $destPath) {
                    $finalName = "${baseName}_(${counter})${ext}"
                    $destPath = [System.IO.Path]::GetFullPath((Join-Path $rootDir $finalName))
                    $counter++
                }
                if (-not $destPath.StartsWith($rootPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
                    Send-JsonResp $res 400 @{ error = "Invalid filename" }
                    continue
                }

                $totalWritten = 0L
                $tooLarge = $false
                $buf = New-Object byte[] 65536
                $outFs = [System.IO.File]::Create($destPath)
                try {
                    while (($read = $req.InputStream.Read($buf, 0, $buf.Length)) -gt 0) {
                        $totalWritten += $read
                        if ($totalWritten -gt $maxUploadBytes) {
                            $tooLarge = $true
                            break
                        }
                        $outFs.Write($buf, 0, $read)
                    }
                } finally {
                    $outFs.Dispose()
                }

                if ($tooLarge) {
                    Remove-Item -LiteralPath $destPath -Force -ErrorAction SilentlyContinue
                    Send-JsonResp $res 413 @{ error = "File exceeds 200MB limit" }
                    continue
                }

                $item = @{
                    id   = "file_" + [Guid]::NewGuid().ToString("N").Substring(0, 8)
                    kind = "file"
                    name = $finalName
                    path = $destPath
                    size = $totalWritten
                    time = (Get-Date).ToString("HH:mm:ss")
                }
                $sync.ReceivedItems.Insert(0, $item)
                while ($sync.ReceivedItems.Count -gt 50) {
                    $sync.ReceivedItems.RemoveAt($sync.ReceivedItems.Count - 1)
                }
                Emit-Event "file" $item
                Send-JsonResp $res 200 @{ ok = $true; item = $item }
                continue
            }

            Send-JsonResp $res 404 @{ error = "Not found" }
        } catch {
            [Console]::Error.WriteLine("[lan-drop-http] error: $($_.Exception.Message)")
            try { Send-JsonResp $res 500 @{ error = $_.Exception.Message } } catch {}
        }
    }
}

function Start-LanServer($Params) {
    Stop-LanServer

    $ips = Get-LanIpv4List
    $sync.Ips.Clear()
    foreach ($entry in $ips) { [void]$sync.Ips.Add($entry) }

    $requestedIp = if ($Params -and $Params.ip) { [string]$Params.ip } else { "" }
    if ($requestedIp -and ($ips | Where-Object { $_.ip -eq $requestedIp })) {
        $sync.SelectedIp = $requestedIp
    } else {
        $sync.SelectedIp = [string]$ips[0].ip
    }

    if ($Params -and $null -ne $Params.autoClipboard) {
        $sync.AutoClipboard = [bool]$Params.autoClipboard
    }

    $portsToTry = New-Object System.Collections.Generic.List[int]
    if ($Params -and $Params.port -and [int]$Params.port -ge 1024 -and [int]$Params.port -le 65535) {
        $portsToTry.Add([int]$Params.port)
    }
    foreach ($candidatePort in 54789..54810) {
        if (-not $portsToTry.Contains($candidatePort)) { $portsToTry.Add($candidatePort) }
    }

    $boundListener = $null
    $boundPort = 0
    $bindScope = "lan"
    $firewallHint = ""

    foreach ($p in $portsToTry) {
        $l = New-Object System.Net.HttpListener
        try {
            $l.Prefixes.Add("http://+:${p}/")
            $l.Start()
            $boundListener = $l
            $boundPort = $p
            $bindScope = "lan"
            $firewallHint = ""
            break
        } catch [System.Net.HttpListenerException] {
            $errCode = $_.Exception.ErrorCode
            try { $l.Close() } catch {}
            if ($errCode -eq 5) {
                # Non-elevated process cannot bind http://+:port/ without URLACL; gracefully fall back to localhost
                $l2 = New-Object System.Net.HttpListener
                try {
                    $l2.Prefixes.Add("http://127.0.0.1:${p}/")
                    $l2.Prefixes.Add("http://localhost:${p}/")
                    $l2.Start()
                    $boundListener = $l2
                    $boundPort = $p
                    $bindScope = "localhost_only"
                    $firewallHint = "Non-elevated mode: bound to localhost only. Run HaloDeck as Administrator or run: netsh http add urlacl url=http://+:${p}/ user=Everyone"
                    break
                } catch {
                    try { $l2.Close() } catch {}
                    $l3 = New-Object System.Net.HttpListener
                    try {
                        $l3.Prefixes.Add("http://localhost:${p}/")
                        $l3.Start()
                        $boundListener = $l3
                        $boundPort = $p
                        $bindScope = "localhost_only"
                        $firewallHint = "Non-elevated mode: bound to localhost only. Run HaloDeck as Administrator or run: netsh http add urlacl url=http://+:${p}/ user=Everyone"
                        break
                    } catch {
                        try { $l3.Close() } catch {}
                    }
                }
            }
        } catch {
            try { $l.Close() } catch {}
        }
    }

    if ($null -eq $boundListener) {
        throw "Failed to bind HTTP listener on ports 54789-54810"
    }

    $sync.Listener = $boundListener
    $sync.Port = $boundPort
    $sync.Token = New-PairingToken
    $sync.BindScope = $bindScope
    $sync.FirewallHint = $firewallHint
    $sync.Running = $true

    [void](Refresh-Screenshots)

    $rs = [System.Management.Automation.Runspaces.RunspaceFactory]::CreateRunspace()
    $rs.Open()
    $ps = [powershell]::Create()
    $ps.Runspace = $rs
    [void]$ps.AddScript($httpWorkerScript).AddArgument($sync).AddArgument($stdoutLock).AddArgument($mobileHtml)
    $script:httpRunspace = $rs
    $script:httpPs = $ps
    $script:httpAsync = $ps.BeginInvoke()

    return (Get-StatusPayload)
}

[Console]::Error.WriteLine("[lan-drop] worker started pid=$PID receiveDir=$receiveDir")

try {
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
                "getStatus" {
                    if ($sync.Ips.Count -eq 0) {
                        $ips = Get-LanIpv4List
                        foreach ($entry in $ips) { [void]$sync.Ips.Add($entry) }
                        if (-not $sync.SelectedIp -and $ips.Count -gt 0) { $sync.SelectedIp = [string]$ips[0].ip }
                    }
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = (Get-StatusPayload) }
                }
                "startServer" {
                    $st = Start-LanServer $p
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = $st }
                }
                "stopServer" {
                    Stop-LanServer
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = (Get-StatusPayload) }
                }
                "selectIp" {
                    $targetIp = if ($p -and $p.ip) { [string]$p.ip } else { "" }
                    if ($targetIp) { $sync.SelectedIp = $targetIp }
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = (Get-StatusPayload) }
                }
                "listScreenshots" {
                    $shots = Refresh-Screenshots
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = @{ screenshots = @($shots) } }
                }
                "sendClipboardText" {
                    $txt = ""
                    if ($p -and -not [string]::IsNullOrWhiteSpace([string]$p.text)) {
                        $txt = [string]$p.text
                    } else {
                        try { $txt = [string](Get-Clipboard -Raw -ErrorAction SilentlyContinue) } catch {}
                    }
                    if ([string]::IsNullOrWhiteSpace($txt)) {
                        Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = @{ ok = $false; empty = $true; sharedTexts = @($sync.SharedTexts) } }
                    } else {
                        $entry = @{
                            id   = "sh_" + [Guid]::NewGuid().ToString("N").Substring(0, 8)
                            text = $txt.Trim()
                            time = (Get-Date).ToString("HH:mm:ss")
                        }
                        $sync.SharedTexts.Insert(0, $entry)
                        while ($sync.SharedTexts.Count -gt 20) {
                            $sync.SharedTexts.RemoveAt($sync.SharedTexts.Count - 1)
                        }
                        Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = @{ ok = $true; text = $entry.text; sharedTexts = @($sync.SharedTexts) } }
                    }
                }
                "setAutoClipboard" {
                    $sync.AutoClipboard = if ($p -and $null -ne $p.enabled) { [bool]$p.enabled } else { $true }
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = @{ ok = $true; autoClipboard = [bool]$sync.AutoClipboard } }
                }
                "openReceiveDir" {
                    New-Item -ItemType Directory -Force -Path $sync.ReceiveDir | Out-Null
                    $shouldOpen = if ($p -and $null -ne $p.openExplorer) { [bool]$p.openExplorer } else { $true }
                    if ($shouldOpen) {
                        Start-Process -FilePath "explorer.exe" -ArgumentList $sync.ReceiveDir | Out-Null
                    }
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = @{ ok = $true; path = $sync.ReceiveDir } }
                }
                "deleteReceivedItem" {
                    $targetId = if ($p -and $p.id) { [string]$p.id } else { "" }
                    $deleteFile = if ($p -and $null -ne $p.deleteFile) { [bool]$p.deleteFile } else { $false }
                    $rootPrefix = [System.IO.Path]::GetFullPath($sync.ReceiveDir).TrimEnd('\', '/') + [System.IO.Path]::DirectorySeparatorChar
                    for ($i = $sync.ReceivedItems.Count - 1; $i -ge 0; $i--) {
                        $it = $sync.ReceivedItems[$i]
                        if ($it.id -eq $targetId) {
                            if ($deleteFile -and $it.path) {
                                $full = [System.IO.Path]::GetFullPath([string]$it.path)
                                if ($full.StartsWith($rootPrefix, [System.StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $full)) {
                                    Remove-Item -LiteralPath $full -Force -ErrorAction SilentlyContinue
                                }
                            }
                            $sync.ReceivedItems.RemoveAt($i)
                        }
                    }
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = @{ ok = $true; receivedItems = @($sync.ReceivedItems) } }
                }
                "clearHistory" {
                    $sync.ReceivedItems.Clear()
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; result = @{ ok = $true; receivedItems = @() } }
                }
                default {
                    Write-RpcLine @{ jsonrpc = "2.0"; id = $id; error = @{ code = -32601; message = "Method not found: $method" } }
                }
            }
        } catch {
            [Console]::Error.WriteLine("[lan-drop] rpc error: $($_.Exception.Message)")
            $errId = if ($req -and $null -ne $req.id) { $req.id } else { $null }
            Write-RpcLine @{ jsonrpc = "2.0"; id = $errId; error = @{ code = -32000; message = $_.Exception.Message } }
        }
    }
} finally {
    Stop-LanServer
}
