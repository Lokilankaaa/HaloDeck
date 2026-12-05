namespace HaloDeck.Core.Services;

public sealed record BatteryCareTickInput(
    bool HasBattery,
    bool IsAcOnline,
    bool IsCharging,
    bool IsBatteryDischarging,
    bool IsBypassPower,
    string PowerRuntimeMode,
    int BatteryPercent,
    double BatteryDesignWh,
    double BatteryFullWh,
    double ChargeWatts,
    double DischargeWatts,
    int ChargeEtaMinutes,
    int BatteryEtaMinutes,
    int CpuTempC,
    int GpuTempC,
    bool ReminderEnabled,
    int ReminderPercent,
    bool PlayProtectEnabled,
    int PlayProtectMaxTempC,
    bool CanManageTdp,
    int CurrentTdpWatts);

public enum BatteryPlayProtectTransition
{
    None = 0,
    ActivatedThermal = 1,
    ActivatedDeficit = 2,
    Recovered = 3
}

public sealed record BatteryCareTickResult(
    bool ShouldTriggerChargeReminder,
    string ChargeReminderMessage,
    BatteryPlayProtectTransition PlayProtectTransition,
    bool IsPlayProtectActive,
    string PlayProtectReason,
    int? RecommendedTdpWatts,
    string PlayProtectMessage,
    double HealthPercent,
    string HealthGrade,
    string ChargingStatusLabel);

/// <summary>
/// Pure, zero-risk state machine for universal battery health grading, one-shot per-cycle charge target reminders,
/// and plugged-in play thermal/power-deficit battery protection with automatic TDP recovery.
/// </summary>
public sealed class BatteryCareEvaluator
{
    private const int TriggerConsecutiveTicks = 3;
    private const int RecoveryTempHysteresisC = 6;
    private const int ReminderResetHysteresisPercent = 4;
    private const int SafeProtectMinTdpWatts = 15;
    private const int SafeProtectStepDownWatts = 5;

    private bool _reminderNotifiedThisCycle;
    private int _stressTicks;
    private int _calmTicks;
    private bool _playProtectActive;
    private string _playProtectReason = string.Empty;
    private int? _savedPreProtectTdpWatts;

    public bool IsReminderNotifiedThisCycle => _reminderNotifiedThisCycle;
    public bool IsPlayProtectActive => _playProtectActive;
    public string PlayProtectReason => _playProtectReason;
    public int? SavedPreProtectTdpWatts => _savedPreProtectTdpWatts;

    public static double ComputeHealthPercent(double designWh, double fullWh)
    {
        if (designWh <= 0.1 || fullWh <= 0.1) return 0;
        double raw = Math.Round((fullWh / designWh) * 100.0, 1);
        return Math.Clamp(raw, 1.0, 115.0);
    }

    public static string ClassifyHealthGrade(double healthPercent)
    {
        if (healthPercent <= 0) return "未知";
        if (healthPercent >= 95.0) return "极佳";
        if (healthPercent >= 85.0) return "良好";
        if (healthPercent >= 75.0) return "轻度损耗";
        return "建议养护";
    }

    public static string DescribeChargingStatus(
        bool hasBattery,
        bool isAcOnline,
        bool isCharging,
        bool isDischarging,
        bool isBypassPower,
        string powerRuntimeMode,
        int batteryPercent,
        double chargeWatts,
        double dischargeWatts,
        int chargeEtaMinutes,
        int batteryEtaMinutes)
    {
        if (!hasBattery) return "外接电源直供";
        if (string.Equals(powerRuntimeMode, "ac_discharging", StringComparison.OrdinalIgnoreCase))
        {
            return dischargeWatts > 0.3
                ? $"充电器功率不足 · 补电 -{dischargeWatts:F1}W"
                : "充电器功率不足（掉电中）";
        }
        if (isAcOnline && !isCharging && !isDischarging)
        {
            if (batteryPercent is >= 70 and <= 96)
            {
                return $"旁路直供（已限充停在 {batteryPercent}%）";
            }
            return isBypassPower ? "旁路直供（满电不伤电池）" : "满电待命（AC 直供）";
        }
        if (string.Equals(powerRuntimeMode, "charging", StringComparison.OrdinalIgnoreCase) || (isAcOnline && isCharging))
        {
            string w = chargeWatts > 0.3 ? $"+{chargeWatts:F1}W" : "涓流";
            string eta = chargeEtaMinutes > 0 ? $" · 约 {FormatEtaShort(chargeEtaMinutes)}" : string.Empty;
            return $"充电中 {w}{eta}";
        }
        string d = dischargeWatts > 0.3 ? $"-{dischargeWatts:F1}W" : "待机";
        string rem = batteryEtaMinutes > 0 ? $" · 续航 {FormatEtaShort(batteryEtaMinutes)}" : string.Empty;
        return $"电池供电 {d}{rem}";
    }

    public BatteryCareTickResult EvaluateTick(BatteryCareTickInput input)
    {
        double healthPct = ComputeHealthPercent(input.BatteryDesignWh, input.BatteryFullWh);
        string healthGrade = ClassifyHealthGrade(healthPct);
        string statusLabel = DescribeChargingStatus(
            input.HasBattery,
            input.IsAcOnline,
            input.IsCharging,
            input.IsBatteryDischarging,
            input.IsBypassPower,
            input.PowerRuntimeMode,
            input.BatteryPercent,
            input.ChargeWatts,
            input.DischargeWatts,
            input.ChargeEtaMinutes,
            input.BatteryEtaMinutes);

        if (!input.HasBattery)
        {
            ResetAll();
            return new BatteryCareTickResult(false, string.Empty, BatteryPlayProtectTransition.None, false, string.Empty, null, string.Empty, healthPct, healthGrade, statusLabel);
        }

        // 1. One-shot per-cycle Charge Target Reminder with hysteresis
        bool triggerReminder = false;
        string reminderMsg = string.Empty;
        int targetPct = Math.Clamp(input.ReminderPercent, 60, 95);

        if (!input.ReminderEnabled || !input.IsAcOnline)
        {
            _reminderNotifiedThisCycle = false;
        }
        else
        {
            if (input.BatteryPercent <= targetPct - ReminderResetHysteresisPercent)
            {
                _reminderNotifiedThisCycle = false;
            }
            else if (input.BatteryPercent >= targetPct && !_reminderNotifiedThisCycle)
            {
                _reminderNotifiedThisCycle = true;
                triggerReminder = true;
                reminderMsg = $"🔋 电池已充至 {input.BatteryPercent}%（达到 {targetPct}% 养护目标），可拔掉电源或在 BIOS 开启 80% 硬件限充";
            }
        }

        // 2. Plugged-in Play Battery Protection (high-heat charging or charger-deficit battery drain)
        BatteryPlayProtectTransition transition = BatteryPlayProtectTransition.None;
        int? recommendedTdp = null;
        string protectMsg = string.Empty;

        int maxCoreTemp = Math.Max(input.CpuTempC, input.GpuTempC);
        int maxTempLimit = Math.Clamp(input.PlayProtectMaxTempC, 75, 92);

        if (!input.PlayProtectEnabled || !input.IsAcOnline)
        {
            if (_playProtectActive)
            {
                int? restore = input.CanManageTdp ? _savedPreProtectTdpWatts : null;
                ResetPlayProtect();
                transition = BatteryPlayProtectTransition.Recovered;
                recommendedTdp = restore;
                protectMsg = restore.HasValue
                    ? $"🛡️ 护电池联动已结束，恢复目标功耗 {restore.Value}W"
                    : "🛡️ 护电池联动已解除";
            }
            else
            {
                _stressTicks = 0;
                _calmTicks = 0;
            }
        }
        else
        {
            bool isDeficitDrain = string.Equals(input.PowerRuntimeMode, "ac_discharging", StringComparison.OrdinalIgnoreCase) &&
                                  input.DischargeWatts >= 2.0;
            bool isHotCharging = input.IsCharging && maxCoreTemp >= maxTempLimit;

            if (isDeficitDrain || isHotCharging)
            {
                _stressTicks++;
                _calmTicks = 0;

                if (!_playProtectActive && _stressTicks >= TriggerConsecutiveTicks)
                {
                    _playProtectActive = true;
                    _playProtectReason = isDeficitDrain ? "deficit" : "thermal";
                    transition = isDeficitDrain
                        ? BatteryPlayProtectTransition.ActivatedDeficit
                        : BatteryPlayProtectTransition.ActivatedThermal;

                    if (input.CanManageTdp && input.CurrentTdpWatts > SafeProtectMinTdpWatts)
                    {
                        _savedPreProtectTdpWatts = input.CurrentTdpWatts;
                        recommendedTdp = Math.Max(SafeProtectMinTdpWatts, input.CurrentTdpWatts - SafeProtectStepDownWatts);
                        protectMsg = isDeficitDrain
                            ? $"🛡️ 检测到充电器供电不足（掉电 -{input.DischargeWatts:F1}W），护电池联动已温和降至 {recommendedTdp.Value}W"
                            : $"🛡️ 边充边玩核心达 {maxCoreTemp}°C，护电池联动已温和降至 {recommendedTdp.Value}W（降温后自动恢复）";
                    }
                    else
                    {
                        _savedPreProtectTdpWatts = null;
                        protectMsg = isDeficitDrain
                            ? $"🛡️ 检测到充电器供电不足（边充边掉电 -{input.DischargeWatts:F1}W），建议换更高瓦数 PD 充电器或适度降画质"
                            : $"🛡️ 边充边玩核心达 {maxCoreTemp}°C，建议待降温或满电旁路后再高负载游玩以保护电池";
                    }
                }
            }
            else
            {
                _stressTicks = 0;
                bool cooledEnough = !input.IsCharging || maxCoreTemp <= maxTempLimit - RecoveryTempHysteresisC;
                if (_playProtectActive && cooledEnough)
                {
                    _calmTicks++;
                    if (_calmTicks >= TriggerConsecutiveTicks)
                    {
                        int? restore = input.CanManageTdp ? _savedPreProtectTdpWatts : null;
                        ResetPlayProtect();
                        transition = BatteryPlayProtectTransition.Recovered;
                        recommendedTdp = restore;
                        protectMsg = restore.HasValue
                            ? $"🛡️ 温度与供电已恢复正常，自动还原目标功耗 {restore.Value}W"
                            : "🛡️ 温度与供电已恢复正常，电池养护警报解除";
                    }
                }
                else
                {
                    _calmTicks = 0;
                }
            }
        }

        return new BatteryCareTickResult(
            triggerReminder,
            reminderMsg,
            transition,
            _playProtectActive,
            _playProtectReason,
            recommendedTdp,
            protectMsg,
            healthPct,
            healthGrade,
            statusLabel);
    }

    public void ResetReminderState() => _reminderNotifiedThisCycle = false;

    private void ResetPlayProtect()
    {
        _playProtectActive = false;
        _playProtectReason = string.Empty;
        _savedPreProtectTdpWatts = null;
        _stressTicks = 0;
        _calmTicks = 0;
    }

    private void ResetAll()
    {
        _reminderNotifiedThisCycle = false;
        ResetPlayProtect();
    }

    private static string FormatEtaShort(int minutes)
    {
        if (minutes <= 0) return string.Empty;
        if (minutes >= 60) return $"{minutes / 60}h {minutes % 60}m";
        return $"{minutes} 分钟";
    }
}
