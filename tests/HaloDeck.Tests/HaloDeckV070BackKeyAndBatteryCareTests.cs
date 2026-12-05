using HaloDeck.Core.Config;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class HaloDeckV070BackKeyAndBatteryCareTests
{
    [Fact]
    public void GpdBackButton_Issue6CrossSlotR4F14_L4AltF4NeverTriggersOsdWhileR4Does()
    {
        // Exact Issue #6 config: L4 = Alt+F4, R4 = F14 (OSD)
        var cfg = new GpdControllerConfig
        {
            Connected = true,
            L4Mode = 2,
            L4Slots = 2,
            L4KeyCode = 0x00E2,
            L4ComboCodes = [0x00E2, 0x003D],
            R4Mode = 2,
            R4Slots = 1,
            R4KeyCode = 0x0069
        };

        var (supF14, supF15, reqF15ForF14, reqF14ForF15) = GpdV2PacketCodec.ComputeGhostPaddlePolicy(cfg);
        Assert.True(supF14);
        Assert.True(supF15);
        Assert.True(reqF15ForF14);
        Assert.False(reqF14ForF15);

        var filter = new GpdBackButtonGhostFilter();
        filter.UpdateCrossSlotPolicy(reqF15ForF14, reqF14ForF15);

        // 1. User presses L4 (Alt+F4) -> firmware emits lone ghost F14 (no F15). Must NOT trigger OSD!
        var actL4 = filter.ProcessFnKeyDown(0x7D, nowMs: 1000, f14Assigned: true, f15Assigned: false, f16Assigned: false, f18Assigned: false, f19Assigned: false, f20Assigned: false);
        Assert.Equal(BackButtonFnDispatchAction.None, actL4);

        // 2. User presses R4 (F14) -> firmware emits R4 ghost F15 then programmed F14 within 12ms -> triggers OSD!
        var actR4Ghost = filter.ProcessFnKeyDown(0x7E, nowMs: 2000, f14Assigned: true, f15Assigned: false, f16Assigned: false, f18Assigned: false, f19Assigned: false, f20Assigned: false);
        Assert.Equal(BackButtonFnDispatchAction.None, actR4Ghost);
        var actR4Prog = filter.ProcessFnKeyDown(0x7D, nowMs: 2012, f14Assigned: true, f15Assigned: false, f16Assigned: false, f18Assigned: false, f19Assigned: false, f20Assigned: false);
        Assert.Equal(BackButtonFnDispatchAction.CycleOsd, actR4Prog);

        // 3. Dual-channel RawInput echo 2ms later must be ignored inside cooldown window
        var actEcho = filter.ProcessFnKeyDown(0x7D, nowMs: 2014, f14Assigned: true, f15Assigned: false, f16Assigned: false, f18Assigned: false, f19Assigned: false, f20Assigned: false);
        Assert.Equal(BackButtonFnDispatchAction.None, actEcho);

        // 4. Reverse arrival order on R4 (programmed F14 arrives 10ms before ghost F15) still triggers OSD!
        var actR4Rev1 = filter.ProcessFnKeyDown(0x7D, nowMs: 3000, f14Assigned: true, f15Assigned: false, f16Assigned: false, f18Assigned: false, f19Assigned: false, f20Assigned: false);
        Assert.Equal(BackButtonFnDispatchAction.None, actR4Rev1);
        var actR4Rev2 = filter.ProcessFnKeyDown(0x7E, nowMs: 3010, f14Assigned: true, f15Assigned: false, f16Assigned: false, f18Assigned: false, f19Assigned: false, f20Assigned: false);
        Assert.Equal(BackButtonFnDispatchAction.CycleOsd, actR4Rev2);
    }

    [Fact]
    public void GpdBackButton_ZeroConflictF18F19F20_AlwaysSuppressesGhostF14F15AndDispatchesCleanly()
    {
        var cfg = new GpdControllerConfig
        {
            Connected = true,
            L4Mode = 2,
            L4Slots = 2,
            L4KeyCode = 0x00E2,
            L4ComboCodes = [0x00E2, 0x003D], // L4 = Alt+F4
            R4Mode = 2,
            R4Slots = 1,
            R4KeyCode = 0x006D // R4 = F18 (Zero-Conflict OSD)
        };

        var (supF14, supF15, reqF15ForF14, reqF14ForF15) = GpdV2PacketCodec.ComputeGhostPaddlePolicy(cfg);
        Assert.True(supF14);
        Assert.True(supF15);
        Assert.False(reqF15ForF14);
        Assert.False(reqF14ForF15);

        Assert.Equal((ushort)0x006D, GpdV2PacketCodec.MapWindowsVkToHidUsage(0x81, 0, 0));
        Assert.Equal((ushort)0x006E, GpdV2PacketCodec.MapWindowsVkToHidUsage(0x82, 0, 0));
        Assert.Equal((ushort)0x006F, GpdV2PacketCodec.MapWindowsVkToHidUsage(0x83, 0, 0));

        var filter = new GpdBackButtonGhostFilter();
        Assert.Equal(BackButtonFnDispatchAction.CycleOsd,
            filter.ProcessFnKeyDown(0x81, 1000, false, false, false, f18Assigned: true, f19Assigned: false, f20Assigned: false));
        Assert.Equal(BackButtonFnDispatchAction.SendInsert,
            filter.ProcessFnKeyDown(0x82, 1100, false, false, false, f18Assigned: false, f19Assigned: true, f20Assigned: false));
        Assert.Equal(BackButtonFnDispatchAction.ToggleConsole,
            filter.ProcessFnKeyDown(0x83, 1200, false, false, false, f18Assigned: false, f19Assigned: false, f20Assigned: true));
    }

    [Fact]
    public void BatteryCareEvaluator_ComputesHealthGradesAndOneShotHysteresisChargeReminder()
    {
        Assert.Equal(103.8, BatteryCareEvaluator.ComputeHealthPercent(80.0, 83.0), 1);
        Assert.Equal("极佳", BatteryCareEvaluator.ClassifyHealthGrade(98.5));
        Assert.Equal("良好", BatteryCareEvaluator.ClassifyHealthGrade(89.0));
        Assert.Equal("轻度损耗", BatteryCareEvaluator.ClassifyHealthGrade(80.0));
        Assert.Equal("建议养护", BatteryCareEvaluator.ClassifyHealthGrade(70.0));

        var eval = new BatteryCareEvaluator();
        BatteryCareTickInput Make(bool ac, int pct) => new(
            HasBattery: true, IsAcOnline: ac, IsCharging: ac && pct < 100, IsBatteryDischarging: !ac,
            IsBypassPower: false, PowerRuntimeMode: ac ? "charging" : "battery",
            BatteryPercent: pct, BatteryDesignWh: 80.0, BatteryFullWh: 82.0,
            ChargeWatts: ac ? 45.0 : 0, DischargeWatts: ac ? 0 : 18.0,
            ChargeEtaMinutes: 20, BatteryEtaMinutes: 180,
            CpuTempC: 55, GpuTempC: 52,
            ReminderEnabled: true, ReminderPercent: 80,
            PlayProtectEnabled: false, PlayProtectMaxTempC: 82,
            CanManageTdp: true, CurrentTdpWatts: 40);

        // Below 80% -> no alert
        Assert.False(eval.EvaluateTick(Make(true, 79)).ShouldTriggerChargeReminder);
        // Hits 80% -> fires ONCE
        var hit = eval.EvaluateTick(Make(true, 80));
        Assert.True(hit.ShouldTriggerChargeReminder);
        Assert.Contains("80%", hit.ChargeReminderMessage);
        // Continues charging 81%, 82% -> must NOT spam
        Assert.False(eval.EvaluateTick(Make(true, 81)).ShouldTriggerChargeReminder);
        Assert.False(eval.EvaluateTick(Make(true, 82)).ShouldTriggerChargeReminder);
        // Unplug resets cycle -> next AC charge to 80% fires again
        Assert.False(eval.EvaluateTick(Make(false, 78)).ShouldTriggerChargeReminder);
        Assert.True(eval.EvaluateTick(Make(true, 80)).ShouldTriggerChargeReminder);
    }

    [Fact]
    public void BatteryCareEvaluator_PlayProtectStepsDownTdpAfterConsecutiveHotTicksAndRestoresOnCooldown()
    {
        var eval = new BatteryCareEvaluator();
        BatteryCareTickInput Make(int tempC, bool charging, int curTdp, bool ac = true) => new(
            HasBattery: true, IsAcOnline: ac, IsCharging: charging, IsBatteryDischarging: false,
            IsBypassPower: !charging && ac, PowerRuntimeMode: charging ? "charging" : "ac_sustained",
            BatteryPercent: 65, BatteryDesignWh: 80.0, BatteryFullWh: 80.0,
            ChargeWatts: charging ? 42.0 : 0, DischargeWatts: 0,
            ChargeEtaMinutes: 30, BatteryEtaMinutes: 0,
            CpuTempC: tempC, GpuTempC: tempC - 2,
            ReminderEnabled: false, ReminderPercent: 80,
            PlayProtectEnabled: true, PlayProtectMaxTempC: 82,
            CanManageTdp: true, CurrentTdpWatts: curTdp);

        // Ticks 1 & 2 hot while charging -> debounce, not active yet
        Assert.Equal(BatteryPlayProtectTransition.None, eval.EvaluateTick(Make(84, true, 45)).PlayProtectTransition);
        Assert.Equal(BatteryPlayProtectTransition.None, eval.EvaluateTick(Make(85, true, 45)).PlayProtectTransition);
        // Tick 3 -> activates thermal protection and steps down 45W -> 40W
        var act = eval.EvaluateTick(Make(85, true, 45));
        Assert.Equal(BatteryPlayProtectTransition.ActivatedThermal, act.PlayProtectTransition);
        Assert.True(act.IsPlayProtectActive);
        Assert.Equal(40, act.RecommendedTdpWatts);

        // Still warm (79°C > 82-6=76°C) -> stays active
        var warm = eval.EvaluateTick(Make(79, true, 40));
        Assert.Equal(BatteryPlayProtectTransition.None, warm.PlayProtectTransition);
        Assert.True(warm.IsPlayProtectActive);

        // Cooled to 74°C (<= 76°C) for 3 consecutive ticks -> recovers and restores 45W!
        Assert.Equal(BatteryPlayProtectTransition.None, eval.EvaluateTick(Make(74, true, 40)).PlayProtectTransition);
        Assert.Equal(BatteryPlayProtectTransition.None, eval.EvaluateTick(Make(73, true, 40)).PlayProtectTransition);
        var rec = eval.EvaluateTick(Make(72, true, 40));
        Assert.Equal(BatteryPlayProtectTransition.Recovered, rec.PlayProtectTransition);
        Assert.False(rec.IsPlayProtectActive);
        Assert.Equal(45, rec.RecommendedTdpWatts);
    }

    [Fact]
    public void SettingsStore_NormalizesBatteryCareSettings()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"HaloDeck_BattCare_{Guid.NewGuid():N}");
        try
        {
            var store = new SettingsStore(tempRoot);
            var s = store.Load();
            Assert.False(s.BatteryChargeReminderEnabled);
            Assert.Equal(80, s.BatteryChargeReminderPercent);
            Assert.False(s.BatteryPlayProtectEnabled);
            Assert.Equal(82, s.BatteryPlayProtectMaxTempC);

            s.BatteryChargeReminderEnabled = true;
            s.BatteryChargeReminderPercent = 99; // clamps to 95
            s.BatteryPlayProtectEnabled = true;
            s.BatteryPlayProtectMaxTempC = 60; // clamps to 75
            store.Save(s);

            var reloaded = store.Load();
            Assert.True(reloaded.BatteryChargeReminderEnabled);
            Assert.Equal(95, reloaded.BatteryChargeReminderPercent);
            Assert.True(reloaded.BatteryPlayProtectEnabled);
            Assert.Equal(75, reloaded.BatteryPlayProtectMaxTempC);
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }
}
