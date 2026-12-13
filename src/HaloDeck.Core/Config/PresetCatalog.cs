using HaloDeck.Core.Injection;
using HaloDeck.Core.Models;

namespace HaloDeck.Core.Config;

public static class PresetCatalog
{
    public static IReadOnlyList<InjectionPreset> GetPresets() => new List<InjectionPreset>
    {
        new()
        {
            Id = "strix-halo-quality",
            Name = "FSR 4.1.2 INT8 + XeFG",
            Subtitle = "2026 主流推荐 · RDNA 3 / 3.5",
            Description = "默认启用 FSR 4.1.2 INT8 超分搭配 Intel XeSS 帧生成 (XeFG)，并启用 Anti-Lag 2 与智能 DLSS-G 接管，兼顾画质与流畅度。",
            RecommendedFor = "AMD RDNA 3 / 3.5（8060S / 890M / 780M / RX 7000）主流 DX12 单机",
            TargetVendors = ["AMD"],
            TargetTiers = ["AmdRdna3_35"],
            Badge = "AMD 推荐",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "fsr4_int8",
                Dx12Upscaler = "ffx",
                Dx11Upscaler = "ffx_12",
                VulkanUpscaler = "ffx_12",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = true,
                EnableFakenvapi = true,
                EnableCustomDlls = true,
                SpoofDxgi = true,
                StreamlineSpoofing = true,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = true,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "handheld-lite-xefg",
            Name = "FSR 4.1.2 Lite + XeFG",
            Subtitle = "掌机高帧省电 · RDNA 3 / 3.5",
            Description = "切换至开销更低的 FSR 4.1.2 INT8 Lite 轻量模型配合 XeFG 帧生成，在掌机功耗墙下换取更高基础帧率与更低渲染耗时。",
            RecommendedFor = "高负载虚幻 5 新作 / 需要稳定高帧率或省电续航",
            TargetVendors = ["AMD"],
            TargetTiers = ["AmdRdna3_35"],
            Badge = "高帧省电",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "fsr4_int8_lite",
                Dx12Upscaler = "ffx",
                Dx11Upscaler = "ffx_12",
                VulkanUpscaler = "ffx_12",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = true,
                EnableFakenvapi = true,
                EnableCustomDlls = true,
                SpoofDxgi = true,
                StreamlineSpoofing = true,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = true,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "low-latency-upscale",
            Name = "FSR 4.1.2 纯超分 (无插帧)",
            Subtitle = "动作 / 魂类低延迟",
            Description = "仅启用 FSR 4.1.2 INT8 超分与 Anti-Lag 2 管线，关闭帧生成以消除额外输入延迟与 UI 伪影。",
            RecommendedFor = "动作格斗 / 魂类 / 竞技及对跟手度要求极高的场景",
            TargetVendors = ["AMD"],
            TargetTiers = ["AmdRdna3_35"],
            Badge = "超低延迟",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "fsr4_int8",
                Dx12Upscaler = "ffx",
                Dx11Upscaler = "ffx_12",
                VulkanUpscaler = "ffx_12",
                FgType = "nofg",
                FgInputMode = "upscaler",
                EnableOptiPatcher = true,
                EnableFakenvapi = true,
                EnableCustomDlls = true,
                SpoofDxgi = true,
                StreamlineSpoofing = true,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = true,
                Fsr4Watermark = false,
                VsyncMode = "auto"
            }
        },
        new()
        {
            Id = "xess-antishimmer",
            Name = "XeSS 2.0 + XeFG 稳态方案",
            Subtitle = "全卡通用 · 抗闪烁",
            Description = "使用 Intel XeSS 2.0 超分配合 XeFG 帧生成，有效缓解部分游戏远景栅栏、草地与细小粒子闪烁。",
            RecommendedFor = "UE5 远景多闪烁游戏 / 偏好稳态抗锯齿场景",
            TargetVendors = ["AMD", "Intel"],
            TargetTiers = ["AmdRdna3_35", "AmdRdna2Older", "IntelArc"],
            Badge = "稳态抗闪",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "xess",
                Dx12Upscaler = "xess",
                Dx11Upscaler = "xess_12",
                VulkanUpscaler = "xess_12",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = true,
                EnableFakenvapi = true,
                EnableCustomDlls = true,
                SpoofDxgi = true,
                StreamlineSpoofing = true,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "nvidia-rtx20-30-xefg",
            Name = "DLSS 超分 + XeFG 帧生成",
            Subtitle = "NVIDIA RTX 20/30 推荐 · 免额外组件",
            Description = "保留原生 NVIDIA DLSS 超分画质，并通过 OptiScaler 内置 XeFG 为 RTX 20/30 系免费解锁 2X/多倍帧生成；自动关闭假 N 卡伪装与 Fakenvapi 防止驱动冲突。",
            RecommendedFor = "RTX 20 / 30 系台式机与游戏本（开箱即用解锁帧生成）",
            TargetVendors = ["NVIDIA"],
            TargetTiers = ["NvidiaRtx20_30"],
            Badge = "老 N 卡救星",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "dlss",
                Dx12Upscaler = "dlss",
                Dx11Upscaler = "dlss",
                VulkanUpscaler = "dlss",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = false,
                EnableFakenvapi = false,
                EnableCustomDlls = true,
                SpoofDxgi = false,
                StreamlineSpoofing = false,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "nvidia-rtx20-30-fsrfg",
            Name = "DLSS 超分 + FSR 帧生成 (OptiFG)",
            Subtitle = "NVIDIA RTX 20/30 通用兼容",
            Description = "原生 DLSS 超分搭配 AMD FSR 3.1 帧生成 (OptiFG)，零额外组件即可让老 N 卡在无原生帧生成的 DX12 单机里帧率翻倍。",
            RecommendedFor = "RTX 20 / 30 系 · 部分游戏 XeFG 不兼容时的首选替代",
            TargetVendors = ["NVIDIA"],
            TargetTiers = ["NvidiaRtx20_30"],
            Badge = "高兼容 FG",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "dlss",
                Dx12Upscaler = "dlss",
                Dx11Upscaler = "dlss",
                VulkanUpscaler = "dlss",
                FgType = "optifg",
                FgInputMode = "auto",
                EnableOptiPatcher = false,
                EnableFakenvapi = false,
                EnableCustomDlls = true,
                SpoofDxgi = false,
                StreamlineSpoofing = false,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "nvidia-rtx20-30-nukem",
            Name = "DLSS 超分 + Nukem 帧生成",
            Subtitle = "NVIDIA RTX 20/30 · 原生 DLSS-G 替换",
            Description = "调用 Nukem9 dlssg-to-fsr3 将游戏内置 DLSS 3 帧生成无缝替换为 FSR3 FG，零 UI 鬼影（需在组件页导入 Nukem 离线包）。",
            RecommendedFor = "自带 DLSS 3 开关的 3A 大作（赛博朋克、黑神话、巫师 3 等）",
            TargetVendors = ["NVIDIA"],
            TargetTiers = ["NvidiaRtx20_30"],
            Badge = "零 UI 鬼影",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "dlss",
                Dx12Upscaler = "dlss",
                Dx11Upscaler = "dlss",
                VulkanUpscaler = "dlss",
                FgType = "nukems",
                FgInputMode = "dlssg",
                EnableOptiPatcher = false,
                EnableFakenvapi = false,
                EnableCustomDlls = true,
                SpoofDxgi = false,
                StreamlineSpoofing = false,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "nvidia-rtx40-50-dlss",
            Name = "DLSS 原生 + XeFG 多倍插帧",
            Subtitle = "无原生 DLSS-G 游戏用 XeSS 3 解锁 2X–4X 多帧",
            Description = "保持 NVIDIA 原生 DLSS 超分与 Reflex 低延迟；适合本身没有原生 DLSS 帧生成、或想通过 OptiScaler 开启 XeFG (XeSS 3) 2X–4X 多倍帧生成的单机游戏。",
            RecommendedFor = "无原生 DLSS-G 的 DX12 单机游戏",
            TargetVendors = ["NVIDIA"],
            TargetTiers = ["NvidiaRtx40Plus"],
            Badge = "跨卡多帧",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "dlss",
                Dx12Upscaler = "dlss",
                Dx11Upscaler = "dlss",
                VulkanUpscaler = "dlss",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = false,
                EnableFakenvapi = false,
                EnableCustomDlls = true,
                SpoofDxgi = false,
                StreamlineSpoofing = false,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "nvidia-rtx40-50-dlss-mfg",
            Name = "DLSS 原生 + 原生 DLSS 4 MFG",
            Subtitle = "直通游戏原生 DLSS 插帧 / RTX 50 系 2X–4X 多倍帧",
            Description = "不劫持或替换游戏内置的 NVIDIA DLSS-G，完整保留 RTX 40/50 硬件原生 DLSS 帧生成与 50 系 DLSS 4 2X–4X 多倍帧生成（支持在游戏内或 NVIDIA App 调倍率）。",
            RecommendedFor = "自带原生 DLSS 3/4 帧生成的 3A 大作（如红色沙漠、赛博朋克、黑神话）",
            TargetVendors = ["NVIDIA"],
            TargetTiers = ["NvidiaRtx40Plus"],
            Badge = "RTX 40/50 原生",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "dlss",
                Dx12Upscaler = "dlss",
                Dx11Upscaler = "dlss",
                VulkanUpscaler = "dlss",
                FgType = "dlssg_native",
                FgInputMode = "auto",
                EnableOptiPatcher = false,
                EnableFakenvapi = false,
                EnableCustomDlls = true,
                SpoofDxgi = false,
                StreamlineSpoofing = false,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "nvidia-rtx40-50-optifg",
            Name = "DLSS 原生 + OptiFG 高兼容",
            Subtitle = "原生 DLSS 搭 FSR 3.1 插帧，XeFG 不兼容时首选",
            Description = "保留原生 DLSS 超分，帧生成切换为 AMD FSR 3.1 (OptiFG) 管线，适合老游戏或 XeFG 出现闪屏/不生效时的稳妥替代。",
            RecommendedFor = "无原生 DLSS-G 或 XeFG 不兼容的 DX12 单机",
            TargetVendors = ["NVIDIA"],
            TargetTiers = ["NvidiaRtx40Plus"],
            Badge = "高兼容 FG",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "dlss",
                Dx12Upscaler = "dlss",
                Dx11Upscaler = "dlss",
                VulkanUpscaler = "dlss",
                FgType = "optifg",
                FgInputMode = "auto",
                EnableOptiPatcher = false,
                EnableFakenvapi = false,
                EnableCustomDlls = true,
                SpoofDxgi = false,
                StreamlineSpoofing = false,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "nvidia-rtx40-50-pure",
            Name = "DLSS 纯超分（零插帧）",
            Subtitle = "关闭插帧消除额外延迟，动作 / 魂类 / 竞技首选",
            Description = "仅保留原生 NVIDIA DLSS 超分与微调能力，完全关闭帧生成以获得最低输入延迟与零 UI 鬼影。",
            RecommendedFor = "动作格斗 / 魂类弹反 / 对跟手度要求极高的游戏",
            TargetVendors = ["NVIDIA"],
            TargetTiers = ["NvidiaRtx40Plus"],
            Badge = "超低延迟",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "dlss",
                Dx12Upscaler = "dlss",
                Dx11Upscaler = "dlss",
                VulkanUpscaler = "dlss",
                FgType = "nofg",
                FgInputMode = "auto",
                EnableOptiPatcher = false,
                EnableFakenvapi = false,
                EnableCustomDlls = true,
                SpoofDxgi = false,
                StreamlineSpoofing = false,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false,
                VsyncMode = "auto"
            }
        },
        new()
        {
            Id = "nvidia-rtx40-50-xess",
            Name = "XeSS 2 / 3 + XeFG 抗闪烁",
            Subtitle = "改用 Intel XeSS 2 / 3 超分，减轻 UE5 草木栅栏闪烁",
            Description = "在仅支持旧版 FSR 或 DLSS 锐化/闪烁异常的游戏中，将超分替换为稳态抗锯齿更佳的 Intel XeSS 2 / 3，并配合 XeFG 帧生成。",
            RecommendedFor = "原生无 DLSS 的老游戏或 UE5 远景细线闪烁场景",
            TargetVendors = ["NVIDIA"],
            TargetTiers = ["NvidiaRtx40Plus"],
            Badge = "稳态抗闪",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "xess",
                Dx12Upscaler = "xess",
                Dx11Upscaler = "xess_12",
                VulkanUpscaler = "xess_12",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = false,
                EnableFakenvapi = false,
                EnableCustomDlls = true,
                SpoofDxgi = false,
                StreamlineSpoofing = false,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "amd-rdna4-fsr4",
            Name = "FSR 4 原生 FP8 + XeFG",
            Subtitle = "AMD RX 9000 (RDNA 4) 推荐",
            Description = "针对 RX 9070 / 9060 系列 RDNA 4 硬件启用原生 FP8 FSR 4 管线，搭配 XeFG 帧生成与 Anti-Lag 2，释放最高 AI 超分画质。",
            RecommendedFor = "AMD RX 9000 系列 RDNA 4 独显台式机",
            TargetVendors = ["AMD"],
            TargetTiers = ["AmdRdna4"],
            Badge = "RDNA 4 原生",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "fsr4_native",
                Dx12Upscaler = "ffx",
                Dx11Upscaler = "ffx_12",
                VulkanUpscaler = "ffx_12",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = true,
                EnableFakenvapi = true,
                EnableCustomDlls = true,
                SpoofDxgi = true,
                StreamlineSpoofing = true,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "amd-rdna2-fsr31",
            Name = "FSR 3.1 + XeFG 通用加速",
            Subtitle = "AMD RX 6000 / 680M / 老 A 卡推荐",
            Description = "避开老架构高开销的 INT8 模型，采用稳定轻量的 FSR 3.1 超分配合 XeFG 帧生成，兼顾帧率稳定性与广泛游戏兼容性。",
            RecommendedFor = "RX 6000 / 5000 / 680M / Steam Deck 及 GTX 老卡",
            TargetVendors = ["AMD", "NVIDIA"],
            TargetTiers = ["AmdRdna2Older", "NvidiaGtxLegacy"],
            Badge = "通用高兼容",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "fsr31",
                Dx12Upscaler = "ffx",
                Dx11Upscaler = "ffx_12",
                VulkanUpscaler = "ffx_12",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = true,
                EnableFakenvapi = true,
                EnableCustomDlls = true,
                SpoofDxgi = true,
                StreamlineSpoofing = true,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        },
        new()
        {
            Id = "intel-arc-xess2",
            Name = "XeSS 2 (XMX) + 原生 XeFG",
            Subtitle = "Intel Arc / Core Ultra 推荐",
            Description = "直连 Intel Arc 硬件 XMX 矩阵引擎运行 XeSS 2 超分与原生 XeFG 帧生成，通过 Fakenvapi 将游戏内 DLSS 选项直接转接给 XeSS 2。",
            RecommendedFor = "Intel Arc B/A 系独显与 MSI Claw / 酷睿 Ultra 核显",
            TargetVendors = ["Intel"],
            TargetTiers = ["IntelArc"],
            Badge = "Intel XMX",
            Config = new OptiScalerConfig
            {
                ProxyDllName = "auto",
                SrMode = "xess",
                Dx12Upscaler = "xess",
                Dx11Upscaler = "xess_12",
                VulkanUpscaler = "xess_12",
                FgType = "xefg",
                FgInputMode = "auto",
                EnableOptiPatcher = true,
                EnableFakenvapi = true,
                EnableCustomDlls = true,
                SpoofDxgi = true,
                StreamlineSpoofing = true,
                ShortcutKeyHex = "0x2D",
                EnableFsr4Int8Hint = false,
                Fsr4Watermark = false
            }
        }
    };

    public static string GetDefaultPresetIdForGpu(GpuAdapterProfile? gpu)
    {
        if (gpu is null) return "strix-halo-quality";
        return gpu.Tier switch
        {
            GpuArchitectureTier.NvidiaRtx40Plus => "nvidia-rtx40-50-dlss",
            GpuArchitectureTier.NvidiaRtx20_30 => "nvidia-rtx20-30-xefg",
            GpuArchitectureTier.NvidiaGtxLegacy => "amd-rdna2-fsr31",
            GpuArchitectureTier.AmdRdna4 => "amd-rdna4-fsr4",
            GpuArchitectureTier.AmdRdna2Older => "amd-rdna2-fsr31",
            GpuArchitectureTier.IntelArc => "intel-arc-xess2",
            _ => "strix-halo-quality"
        };
    }

    /// <summary>
    /// Returns presets ranked for the active GPU so NVIDIA / AMD RDNA4 / RDNA3.5 / RDNA2 / Intel users
    /// immediately see their safest, best-performing presets first.
    /// </summary>
    public static IReadOnlyList<InjectionPreset> GetPresetsForGpu(GpuAdapterProfile? gpu)
    {
        var all = GetPresets();
        if (gpu is null || gpu.Vendor == GpuVendor.Unknown)
        {
            return all;
        }

        string tierKey = gpu.Tier.ToString();
        string vendorKey = gpu.VendorName;

        int Rank(InjectionPreset p)
        {
            if (string.Equals(p.Id, GetDefaultPresetIdForGpu(gpu), StringComparison.OrdinalIgnoreCase)) return -1;
            if (p.TargetTiers.Contains(tierKey, StringComparer.OrdinalIgnoreCase)) return 0;
            if (p.TargetVendors.Contains(vendorKey, StringComparer.OrdinalIgnoreCase)) return 1;
            return 2;
        }

        return all
            .Select((p, idx) => (Preset: p, Score: Rank(p), Index: idx))
            .OrderBy(x => x.Score)
            .ThenBy(x => x.Index)
            .Select(x => x.Preset)
            .ToList();
    }

    public static InjectionPreset GetById(string? id)
    {
        var all = GetPresets();
        return all.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? all[0];
    }

    public static int NormalizeXeFgMultiplier(int multiplier) => multiplier switch
    {
        <= 2 => 2,
        3 => 3,
        _ => 4
    };

    public static int NormalizeXeFgDynamicTargetFps(int targetFps) => targetFps >= 10 ? targetFps : 0;

    private static string NormalizeUpscaler(string? value, bool isV10)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "auto";
        }

        var lower = value.Trim().ToLowerInvariant();
        if (isV10)
        {
            return lower switch
            {
                "fsr31" => "ffx",
                "fsr31_12" => "ffx_12",
                _ => value.Trim()
            };
        }

        return lower switch
        {
            "ffx" => "fsr31",
            "ffx_12" => "fsr31_12",
            _ => value.Trim()
        };
    }

    private static string ResolveEffectiveSrMode(OptiScalerConfig config)
    {
        var sr = (config.SrMode ?? string.Empty).Trim().ToLowerInvariant();
        if (sr is "fsr4_int8" or "fsr4_int8_lite" or "fsr4_native" or "xess" or "fsr31" or "dlss")
        {
            return sr;
        }

        var dx12 = (config.Dx12Upscaler ?? string.Empty).Trim().ToLowerInvariant();
        if (dx12 is "dlss")
        {
            return "dlss";
        }
        if (dx12 is "xess" or "xess_12")
        {
            return "xess";
        }

        if (config.EnableFsr4Int8Hint)
        {
            return "fsr4_int8";
        }

        return dx12 is "ffx" or "fsr31" ? "fsr31" : "custom";
    }

    public static void ApplyToIni(IniDocument ini, OptiScalerConfig config, bool gameHasNativeDlssG = false)
    {
        // v10.0.0+ (Nightly) uses [FSR] Fsr4GpuSupport + Fsr4Model and Dx12Upscaler=ffx;
        // v0.9.4 Stable uses [FSR] Fsr4ForceEnableInt8 and Dx12Upscaler=fsr31.
        bool isV10 = ini.Get("FSR", "Fsr4GpuSupport") is not null;
        string srMode = ResolveEffectiveSrMode(config);

        switch (srMode)
        {
            case "fsr4_int8":
                ini.Set("Upscalers", "Dx12Upscaler", isV10 ? "ffx" : "fsr31");
                ini.Set("Upscalers", "Dx11Upscaler", isV10 ? "ffx_12" : "fsr31_12");
                ini.Set("Upscalers", "VulkanUpscaler", isV10 ? "ffx_12" : "fsr31_12");
                if (isV10)
                {
                    ini.Set("FSR", "UpscalerIndex", "0");
                    ini.Set("FSR", "Fsr4GpuSupport", "2");
                    ini.Set("FSR", "Fsr4Model", "1");
                    ini.Set("FSR", "FsrAgilitySDKUpgrade", "true");
                }
                else
                {
                    ini.Set("FSR", "Fsr4ForceEnableInt8", "true");
                }
                break;

            case "fsr4_int8_lite":
                ini.Set("Upscalers", "Dx12Upscaler", isV10 ? "ffx" : "fsr31");
                ini.Set("Upscalers", "Dx11Upscaler", isV10 ? "ffx_12" : "fsr31_12");
                ini.Set("Upscalers", "VulkanUpscaler", isV10 ? "ffx_12" : "fsr31_12");
                if (isV10)
                {
                    ini.Set("FSR", "UpscalerIndex", "0");
                    ini.Set("FSR", "Fsr4GpuSupport", "4");
                    ini.Set("FSR", "Fsr4Model", "3");
                    ini.Set("FSR", "FsrAgilitySDKUpgrade", "true");
                }
                else
                {
                    ini.Set("FSR", "Fsr4ForceEnableInt8", "true");
                }
                break;

            case "fsr4_native":
                ini.Set("Upscalers", "Dx12Upscaler", isV10 ? "ffx" : "fsr31");
                ini.Set("Upscalers", "Dx11Upscaler", isV10 ? "ffx_12" : "fsr31_12");
                ini.Set("Upscalers", "VulkanUpscaler", isV10 ? "ffx_12" : "fsr31_12");
                if (isV10)
                {
                    ini.Set("FSR", "UpscalerIndex", "0");
                    ini.Set("FSR", "Fsr4GpuSupport", "auto");
                    ini.Set("FSR", "Fsr4Model", "auto");
                    ini.Set("FSR", "FsrAgilitySDKUpgrade", "true");
                }
                else
                {
                    ini.Set("FSR", "Fsr4ForceEnableInt8", "false");
                }
                break;

            case "dlss":
                ini.Set("Upscalers", "Dx12Upscaler", "dlss");
                ini.Set("Upscalers", "Dx11Upscaler", "dlss");
                ini.Set("Upscalers", "VulkanUpscaler", "dlss");
                if (isV10)
                {
                    ini.Set("FSR", "Fsr4GpuSupport", "0");
                    ini.Set("FSR", "Fsr4Model", "auto");
                }
                else
                {
                    ini.Set("FSR", "Fsr4ForceEnableInt8", "false");
                }
                break;

            case "xess":
                ini.Set("Upscalers", "Dx12Upscaler", "xess");
                ini.Set("Upscalers", "Dx11Upscaler", "xess_12");
                ini.Set("Upscalers", "VulkanUpscaler", "xess_12");
                if (isV10)
                {
                    ini.Set("FSR", "Fsr4GpuSupport", "0");
                    ini.Set("FSR", "Fsr4Model", "auto");
                }
                else
                {
                    ini.Set("FSR", "Fsr4ForceEnableInt8", "false");
                }
                break;

            case "fsr31":
                ini.Set("Upscalers", "Dx12Upscaler", isV10 ? "ffx" : "fsr31");
                ini.Set("Upscalers", "Dx11Upscaler", isV10 ? "ffx_12" : "fsr31_12");
                ini.Set("Upscalers", "VulkanUpscaler", isV10 ? "ffx_12" : "fsr31_12");
                if (isV10)
                {
                    ini.Set("FSR", "UpscalerIndex", "0");
                    ini.Set("FSR", "Fsr4GpuSupport", "0");
                    ini.Set("FSR", "Fsr4Model", "auto");
                }
                else
                {
                    ini.Set("FSR", "Fsr4ForceEnableInt8", "false");
                }
                break;

            default:
                ini.Set("Upscalers", "Dx11Upscaler", NormalizeUpscaler(config.Dx11Upscaler, isV10));
                ini.Set("Upscalers", "Dx12Upscaler", NormalizeUpscaler(config.Dx12Upscaler, isV10));
                ini.Set("Upscalers", "VulkanUpscaler", NormalizeUpscaler(config.VulkanUpscaler, isV10));
                break;
        }

        if (isV10)
        {
            ini.Set("FSR", "Fsr4EnableWatermark", config.Fsr4Watermark ? "true" : "false");
        }

        // Resolve FGInput: prefer native dlssg when game ships nvngx_dlssg.dll (zero HUD ghosting),
        // or honour explicit user override ("dlssg" / "upscaler").
        var fgInputMode = (config.FgInputMode ?? "auto").Trim().ToLowerInvariant();
        string effectiveFgInput = fgInputMode switch
        {
            "dlssg" => "dlssg",
            "upscaler" => "upscaler",
            _ => gameHasNativeDlssG ? "dlssg" : "upscaler"
        };

        var fg = (config.FgType ?? "xefg").Trim().ToLowerInvariant();
        bool needsXeFgMfgOverride = isV10 && fg == "xefg" &&
                                    (NormalizeXeFgMultiplier(config.XeFgMultiplier) > 2 || config.XeFgDynamicMfg);
        switch (fg)
        {
            case "nofg":
            case "dlssg_native":
                // "dlssg_native" leaves game's native NVIDIA DLSS-G / RTX 50 DLSS 4 MFG untouched by OptiScaler FG hooks.
                ini.Set("FrameGen", "Enabled", "false");
                ini.Set("FrameGen", "FGInput", "nofg");
                ini.Set("FrameGen", "FGOutput", "nofg");
                break;
            case "nukems":
                ini.Set("FrameGen", "Enabled", "true");
                ini.Set("FrameGen", "FGInput", "nukems");
                ini.Set("FrameGen", "FGOutput", "nukems");
                break;
            case "xefg":
                // On native DLSS-G games, Enabled=auto triggers Config::FGFollowsGame() which overrides
                // [XeFG] InterpolationCount with the game's 2X multiplier. Force Enabled=true when MFG/DMFG is active.
                ini.Set("FrameGen", "Enabled", effectiveFgInput == "dlssg" && !needsXeFgMfgOverride ? "auto" : "true");
                ini.Set("FrameGen", "FGInput", effectiveFgInput);
                ini.Set("FrameGen", "FGOutput", "xefg");
                break;
            case "optifg":
            case "fsrfg":
                ini.Set("FrameGen", "Enabled", effectiveFgInput == "dlssg" ? "auto" : "true");
                ini.Set("FrameGen", "FGInput", effectiveFgInput);
                ini.Set("FrameGen", "FGOutput", "fsrfg");
                break;
            default:
                ini.Set("FrameGen", "Enabled", "true");
                ini.Set("FrameGen", "FGInput", "auto");
                ini.Set("FrameGen", "FGOutput", "auto");
                break;
        }

        bool needHudFix = (fg is "xefg" or "optifg" or "fsrfg") && effectiveFgInput == "upscaler";
        ini.Set("OptiFG", "HUDFix", needHudFix ? "true" : "auto");

        if (isV10)
        {
            if (fg == "xefg")
            {
                var multiplier = NormalizeXeFgMultiplier(config.XeFgMultiplier);
                var interpCount = (multiplier - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                ini.Set("XeFG", "InterpolationCount", interpCount);
                ini.Set("XeFG", "DynamicMFG", config.XeFgDynamicMfg ? "true" : "false");
                var dmfgTarget = config.XeFgDynamicMfg ? NormalizeXeFgDynamicTargetFps(config.XeFgDynamicTargetFps) : 0;
                ini.Set("XeFG", "FramerateTargetDMFG",
                    dmfgTarget >= 10
                        ? dmfgTarget.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : "auto");
            }
            else
            {
                ini.Set("XeFG", "InterpolationCount", "auto");
                ini.Set("XeFG", "DynamicMFG", "auto");
                ini.Set("XeFG", "FramerateTargetDMFG", "auto");
            }

            var vsync = (config.VsyncMode ?? "on").Trim().ToLowerInvariant();
            switch (vsync)
            {
                case "on":
                    ini.Set("V-Sync", "OverrideVsync", "true");
                    ini.Set("V-Sync", "ForceVsync", "true");
                    ini.Set("V-Sync", "SyncInterval", "1");
                    break;
                case "off":
                    ini.Set("V-Sync", "OverrideVsync", "true");
                    ini.Set("V-Sync", "ForceVsync", "false");
                    ini.Set("V-Sync", "SyncInterval", "0");
                    break;
                default:
                    ini.Set("V-Sync", "OverrideVsync", "auto");
                    ini.Set("V-Sync", "ForceVsync", "auto");
                    ini.Set("V-Sync", "SyncInterval", "auto");
                    break;
            }
        }

        if (config.FramerateLimit > 0)
        {
            ini.Set("Framerate", "FramerateLimit",
                config.FramerateLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            // OptiScaler's [Framerate] FramerateLimit relies on the Reflex / Low-Latency pipeline (XeLL / AntiLag 2 / Fakenvapi).
            // Setting ForceReflex=2 ensures the limiter actively engages even when the game has no in-game Reflex toggle enabled.
            ini.Set("fakenvapi", "ForceReflex", "2");
            if (config.EnableFakenvapi)
            {
                ini.Set("fakenvapi", "UseFakenvapi", "true");
            }
        }
        else
        {
            ini.Set("Framerate", "FramerateLimit", "auto");
            ini.Set("fakenvapi", "ForceReflex", "auto");
        }

        ini.Set("Menu", "ShortcutKey", string.IsNullOrWhiteSpace(config.ShortcutKeyHex) ? "0x2D" : config.ShortcutKeyHex);

        ini.Set("Plugins", "LoadAsiPlugins", config.EnableOptiPatcher ? "true" : "false");

        ini.Set("NvApi", "OverrideNvapiDll", config.EnableFakenvapi ? "true" : "false");

        ini.Set("Log", "LogToFile", "true");
        ini.Set("Log", "LogLevel", "2");

        ini.Set("Spoofing", "StreamlineSpoofing", config.StreamlineSpoofing ? "true" : "false");

        if (!config.SpoofDxgi)
        {
            ini.Set("Spoofing", "Dxgi", "false");
            ini.Set("Spoofing", "DxgiVRAM", "auto");
        }
        else
        {
            var vendor = config.SpoofedVendorId?.Trim();
            bool hasExplicitVendor = !string.IsNullOrWhiteSpace(vendor) &&
                                     !string.Equals(vendor, "auto", StringComparison.OrdinalIgnoreCase);

            ini.Set("Spoofing", "Dxgi", hasExplicitVendor ? "true" : "auto");

            ini.Set("Spoofing", "DxgiVRAM",
                config.DxgiVramGb > 0
                    ? config.DxgiVramGb.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : "auto");

            if (hasExplicitVendor)
            {
                ini.Set("Spoofing", "SpoofedVendorId", vendor!);
                var device = config.SpoofedDeviceId?.Trim();
                ini.Set("Spoofing", "SpoofedDeviceId",
                    string.IsNullOrWhiteSpace(device) || string.Equals(device, "auto", StringComparison.OrdinalIgnoreCase)
                        ? "0x2684"
                        : device!);
                if (!string.IsNullOrWhiteSpace(config.SpoofedGpuName))
                {
                    ini.Set("Spoofing", "SpoofedGPUName", config.SpoofedGpuName.Trim());
                }
            }
        }
    }

    public static OptiScalerConfig ReadConfigFromIni(IniDocument ini, OptiScalerConfig? seed = null)
    {
        var cfg = seed?.Clone() ?? new OptiScalerConfig();

        var dx12 = ini.Get("Upscalers", "Dx12Upscaler")?.Trim();
        var dx11 = ini.Get("Upscalers", "Dx11Upscaler")?.Trim();
        var vk = ini.Get("Upscalers", "VulkanUpscaler")?.Trim();
        if (!string.IsNullOrWhiteSpace(dx12)) cfg.Dx12Upscaler = dx12;
        if (!string.IsNullOrWhiteSpace(dx11)) cfg.Dx11Upscaler = dx11;
        if (!string.IsNullOrWhiteSpace(vk)) cfg.VulkanUpscaler = vk;

        var dx12Lower = (dx12 ?? cfg.Dx12Upscaler).Trim().ToLowerInvariant();
        var fsr4Support = ini.Get("FSR", "Fsr4GpuSupport")?.Trim().ToLowerInvariant();
        var fsr4Model = ini.Get("FSR", "Fsr4Model")?.Trim().ToLowerInvariant();
        var fsr4ForceInt8 = ini.Get("FSR", "Fsr4ForceEnableInt8")?.Trim().ToLowerInvariant();

        if (dx12Lower == "dlss")
        {
            cfg.SrMode = "dlss";
            cfg.EnableFsr4Int8Hint = false;
        }
        else if (dx12Lower is "xess" or "xess_12")
        {
            cfg.SrMode = "xess";
            cfg.EnableFsr4Int8Hint = false;
        }
        else if (dx12Lower is "ffx" or "ffx_12" or "fsr31" or "fsr31_12" or "auto" or "")
        {
            if (fsr4Support is not null)
            {
                if (fsr4Support is "0" or "false")
                {
                    cfg.SrMode = "fsr31";
                    cfg.EnableFsr4Int8Hint = false;
                }
                else if (fsr4Model == "3" || fsr4Support == "4")
                {
                    cfg.SrMode = "fsr4_int8_lite";
                    cfg.EnableFsr4Int8Hint = true;
                }
                else if (fsr4Support is "1" or "2" or "3" or "true" ||
                         fsr4Model is "0" or "1" or "2" or "4" or "5")
                {
                    cfg.SrMode = "fsr4_int8";
                    cfg.EnableFsr4Int8Hint = true;
                }
                else if (fsr4Support == "auto" && (dx12Lower is "ffx" or "fsr31"))
                {
                    cfg.SrMode = "fsr4_native";
                    cfg.EnableFsr4Int8Hint = false;
                }
            }
            else if (fsr4ForceInt8 is not null)
            {
                if (fsr4ForceInt8 == "true")
                {
                    cfg.SrMode = string.Equals(cfg.SrMode, "fsr4_int8_lite", StringComparison.OrdinalIgnoreCase)
                        ? "fsr4_int8_lite"
                        : "fsr4_int8";
                    cfg.EnableFsr4Int8Hint = true;
                }
                else if (fsr4ForceInt8 == "false")
                {
                    cfg.SrMode = "fsr31";
                    cfg.EnableFsr4Int8Hint = false;
                }
            }
        }
        else
        {
            cfg.SrMode = dx12Lower;
        }

        if (TryParseIniBool(ini.Get("FSR", "Fsr4EnableWatermark"), out var watermark))
        {
            cfg.Fsr4Watermark = watermark;
        }

        var fgEnabled = ini.Get("FrameGen", "Enabled")?.Trim().ToLowerInvariant();
        var fgInput = ini.Get("FrameGen", "FGInput")?.Trim().ToLowerInvariant();
        var fgOutput = ini.Get("FrameGen", "FGOutput")?.Trim().ToLowerInvariant();

        if (fgEnabled == "false" || fgOutput == "nofg" || fgInput == "nofg")
        {
            cfg.FgType = "nofg";
        }
        else if (fgOutput == "nukems" || fgInput == "nukems")
        {
            cfg.FgType = "nukems";
        }
        else if (fgOutput == "xefg")
        {
            cfg.FgType = "xefg";
        }
        else if (fgOutput is "fsrfg" or "optifg")
        {
            cfg.FgType = "optifg";
        }

        if (fgInput is "dlssg" or "upscaler" &&
            (seed is null || !string.Equals(seed.FgInputMode, "auto", StringComparison.OrdinalIgnoreCase)))
        {
            cfg.FgInputMode = fgInput;
        }

        var xeInterp = ini.Get("XeFG", "InterpolationCount")?.Trim();
        if (string.Equals(xeInterp, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.XeFgMultiplier = 2;
        }
        else if (int.TryParse(xeInterp, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var interpCount) && interpCount >= 1)
        {
            cfg.XeFgMultiplier = NormalizeXeFgMultiplier(interpCount + 1);
        }

        var xeDynamic = ini.Get("XeFG", "DynamicMFG")?.Trim();
        if (string.Equals(xeDynamic, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.XeFgDynamicMfg = false;
        }
        else if (TryParseIniBool(xeDynamic, out var dynamicMfg))
        {
            cfg.XeFgDynamicMfg = dynamicMfg;
        }

        var xeDmfgTarget = ini.Get("XeFG", "FramerateTargetDMFG")?.Trim();
        if (string.Equals(xeDmfgTarget, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.XeFgDynamicTargetFps = 0;
        }
        else if (double.TryParse(xeDmfgTarget, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dmfgTargetFps))
        {
            cfg.XeFgDynamicTargetFps = dmfgTargetFps >= 10.0 ? (int)Math.Round(dmfgTargetFps) : 0;
        }

        var overrideVsync = ini.Get("V-Sync", "OverrideVsync")?.Trim().ToLowerInvariant();
        var forceVsync = ini.Get("V-Sync", "ForceVsync")?.Trim().ToLowerInvariant();
        if (overrideVsync == "true" && forceVsync == "true")
        {
            cfg.VsyncMode = "on";
        }
        else if (overrideVsync == "true" && forceVsync == "false")
        {
            cfg.VsyncMode = "off";
        }
        else if (overrideVsync is not null)
        {
            cfg.VsyncMode = "auto";
        }

        var fpsStr = ini.Get("Framerate", "FramerateLimit")?.Trim();
        if (double.TryParse(fpsStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var fpsFloat) && fpsFloat >= 0)
        {
            cfg.FramerateLimit = (int)Math.Round(fpsFloat);
        }
        else if (string.Equals(fpsStr, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.FramerateLimit = 0;
        }

        var shortcutKey = ini.Get("Menu", "ShortcutKey")?.Trim();
        if (!string.IsNullOrWhiteSpace(shortcutKey) && !string.Equals(shortcutKey, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.ShortcutKeyHex = shortcutKey;
        }

        if (TryParseIniBool(ini.Get("Plugins", "LoadAsiPlugins"), out var asiPlugins))
        {
            cfg.EnableOptiPatcher = asiPlugins;
        }

        if (TryParseIniBool(ini.Get("NvApi", "OverrideNvapiDll"), out var nvapi))
        {
            cfg.EnableFakenvapi = nvapi;
        }

        if (TryParseIniBool(ini.Get("Spoofing", "StreamlineSpoofing"), out var streamline))
        {
            cfg.StreamlineSpoofing = streamline;
        }

        var dxgi = ini.Get("Spoofing", "Dxgi")?.Trim().ToLowerInvariant();
        if (dxgi == "false")
        {
            cfg.SpoofDxgi = false;
        }
        else if (dxgi is "true" or "auto")
        {
            cfg.SpoofDxgi = true;
        }

        var vramStr = ini.Get("Spoofing", "DxgiVRAM")?.Trim();
        if (string.Equals(vramStr, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.DxgiVramGb = 0;
        }
        else if (int.TryParse(vramStr, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var vram) && vram > 0)
        {
            cfg.DxgiVramGb = vram;
        }

        var vendor = ini.Get("Spoofing", "SpoofedVendorId")?.Trim();
        if (!string.IsNullOrWhiteSpace(vendor) && !string.Equals(vendor, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.SpoofedVendorId = vendor;
        }

        var device = ini.Get("Spoofing", "SpoofedDeviceId")?.Trim();
        if (!string.IsNullOrWhiteSpace(device) && !string.Equals(device, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.SpoofedDeviceId = device;
        }

        var gpuName = ini.Get("Spoofing", "SpoofedGPUName")?.Trim();
        if (!string.IsNullOrWhiteSpace(gpuName) && !string.Equals(gpuName, "auto", StringComparison.OrdinalIgnoreCase))
        {
            cfg.SpoofedGpuName = gpuName;
        }

        return cfg;
    }

    public static string MatchPresetId(OptiScalerConfig config)
    {
        var effectiveSr = ResolveEffectiveSrMode(config);
        var fg = (config.FgType ?? "xefg").Trim().ToLowerInvariant();
        if (fg == "fsrfg") fg = "optifg";
        var vsync = (config.VsyncMode ?? "on").Trim().ToLowerInvariant();
        var vendor = (config.SpoofedVendorId ?? "auto").Trim().ToLowerInvariant();

        var effectiveXeFgMult = fg == "xefg" ? NormalizeXeFgMultiplier(config.XeFgMultiplier) : 2;
        var effectiveXeFgDmfg = fg == "xefg" && config.XeFgDynamicMfg;
        var effectiveXeFgTarget = effectiveXeFgDmfg ? NormalizeXeFgDynamicTargetFps(config.XeFgDynamicTargetFps) : 0;

        foreach (var preset in GetPresets())
        {
            var pc = preset.Config;
            var presetFg = pc.FgType.Trim().ToLowerInvariant();
            var presetXeFgMult = presetFg == "xefg" ? NormalizeXeFgMultiplier(pc.XeFgMultiplier) : 2;
            var presetXeFgDmfg = presetFg == "xefg" && pc.XeFgDynamicMfg;
            var presetXeFgTarget = presetXeFgDmfg ? NormalizeXeFgDynamicTargetFps(pc.XeFgDynamicTargetFps) : 0;

            if (effectiveSr == ResolveEffectiveSrMode(pc) &&
                fg == presetFg &&
                effectiveXeFgMult == presetXeFgMult &&
                effectiveXeFgDmfg == presetXeFgDmfg &&
                effectiveXeFgTarget == presetXeFgTarget &&
                vsync == pc.VsyncMode.Trim().ToLowerInvariant() &&
                config.FramerateLimit == pc.FramerateLimit &&
                config.EnableOptiPatcher == pc.EnableOptiPatcher &&
                config.EnableFakenvapi == pc.EnableFakenvapi &&
                config.SpoofDxgi == pc.SpoofDxgi &&
                config.DxgiVramGb == pc.DxgiVramGb &&
                vendor == pc.SpoofedVendorId.Trim().ToLowerInvariant() &&
                string.IsNullOrWhiteSpace(config.SpoofedGpuName) &&
                config.StreamlineSpoofing == pc.StreamlineSpoofing &&
                config.Fsr4Watermark == pc.Fsr4Watermark)
            {
                return preset.Id;
            }
        }

        return "custom";
    }

    private static bool TryParseIniBool(string? raw, out bool value)
    {
        var normalized = raw?.Trim().ToLowerInvariant();
        if (normalized is "true" or "1")
        {
            value = true;
            return true;
        }
        if (normalized is "false" or "0")
        {
            value = false;
            return true;
        }
        value = false;
        return false;
    }
}
