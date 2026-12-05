using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using HaloDeck.Core.Config;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class GyroTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hd_gyro_test_{Guid.NewGuid():N}");

    [Fact]
    public void GyroSettings_DefaultsAndJsonRoundTripAndNormalization_WorkAsExpected()
    {
        var defaults = new GyroSettings();
        Assert.Equal("off", defaults.Mode);
        Assert.Equal("lt", defaults.Activation);
        Assert.Equal("yaw", defaults.HorizontalAxis);
        Assert.Equal(1.0, defaults.SensitivityX);
        Assert.Equal(1.0, defaults.SensitivityY);
        Assert.Equal(0.8, defaults.DeadzoneDegPerSec);
        Assert.Equal(0.25, defaults.Smoothing);
        Assert.False(defaults.InvertX);
        Assert.False(defaults.InvertY);
        Assert.True(defaults.SwapXY);
        Assert.Equal(26760, defaults.DsuPort);

        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        string json = JsonSerializer.Serialize(defaults, opts);
        Assert.Contains("\"dsuPort\":26760", json);
        Assert.Contains("\"horizontalAxis\":\"yaw\"", json);

        var store = new SettingsStore(_tempRoot);
        var appSettings = new AppSettings
        {
            Gyro = new GyroSettings
            {
                Mode = "BOTH",
                Activation = "invalid_act",
                HorizontalAxis = "COMBINED",
                SensitivityX = 99.0,
                SensitivityY = -2.0,
                DeadzoneDegPerSec = 42.0,
                Smoothing = 0.99,
                DsuPort = 80,
                BiasX = double.NaN,
                BiasY = 120.0,
                BiasZ = -120.0
            },
            PerGameProfiles =
            {
                ["steam:123"] = new GamePerformanceProfile
                {
                    GameId = "steam:123",
                    GameName = "Test Game",
                    Enabled = true,
                    GyroModeOverride = "MOUSE",
                    GyroSensitivityScale = 8.5
                }
            }
        };

        store.Save(appSettings);
        var loaded = store.Load();

        Assert.Equal("both", loaded.Gyro.Mode);
        Assert.Equal("lt", loaded.Gyro.Activation);
        Assert.Equal("combined", loaded.Gyro.HorizontalAxis);
        Assert.Equal(15.0, loaded.Gyro.SensitivityX);
        Assert.Equal(0.1, loaded.Gyro.SensitivityY);
        Assert.Equal(5.0, loaded.Gyro.DeadzoneDegPerSec);
        Assert.Equal(0.85, loaded.Gyro.Smoothing);
        Assert.Equal(1024, loaded.Gyro.DsuPort);
        Assert.Equal(0.0, loaded.Gyro.BiasX);
        Assert.Equal(50.0, loaded.Gyro.BiasY);
        Assert.Equal(-50.0, loaded.Gyro.BiasZ);

        Assert.True(loaded.PerGameProfiles.TryGetValue("steam:123", out var prof));
        Assert.Equal("mouse", prof!.GyroModeOverride);
        Assert.Equal(3.0, prof.GyroSensitivityScale);
    }

    [Fact]
    public void GyroSignalProcessor_StationaryCalibration_ComputesMeanBias()
    {
        var proc = new GyroSignalProcessor();
        proc.StartCalibration(durationSeconds: 0.25);
        Assert.True(proc.IsCalibrating);

        GyroCalibrationUpdate last = default;
        for (int i = 0; i < 30; i++)
        {
            last = proc.FeedCalibrationSample(1.2, -0.8, 0.4, 0.01);
            if (last.Completed) break;
        }

        Assert.True(last.Completed);
        Assert.False(proc.IsCalibrating);
        Assert.Equal(1.0, last.Progress, 3);
        Assert.True(last.SampleCount >= 10);
        Assert.Equal(1.2, last.BiasX, 6);
        Assert.Equal(-0.8, last.BiasY, 6);
        Assert.Equal(0.4, last.BiasZ, 6);
    }

    [Fact]
    public void GyroSignalProcessor_DeadzoneSmoothingAxesInvertAndSubPixelCarry_WorkCorrectly()
    {
        var proc = new GyroSignalProcessor();
        var cfg = new GyroSettings
        {
            Mode = "mouse",
            HorizontalAxis = "yaw",
            SensitivityX = 1.0,
            SensitivityY = 1.0,
            DeadzoneDegPerSec = 1.0,
            Smoothing = 0.0,
            SwapXY = false,
            BiasX = 0.2,
            BiasY = -0.3,
            BiasZ = 0.1
        };

        // 1. Inside deadzone after bias removal -> zero output
        var deadOut = proc.ProcessSample(0.9, -1.0, 0.5, 0.01, cfg, mouseOutputActive: true);
        Assert.Equal(0, deadOut.Dx);
        Assert.Equal(0, deadOut.Dy);
        Assert.Equal(0.0, deadOut.FilteredYawDegPerSec, 6);

        // 2. Tiny slow movement above deadzone accumulates sub-pixel remainder without loss
        // Raw Y = -1.5 => -( -1.5 - (-0.3) ) = +1.2 deg/s => after 1.0 deadzone => +0.2 deg/s
        // Per 10ms tick: 0.2 * 0.01 * 14.0 = 0.028 px/tick -> 36 ticks = 1.008 px -> emits dx = 1!
        int totalDx = 0;
        for (int i = 0; i < 40; i++)
        {
            var step = proc.ProcessSample(0.2, -1.5, 0.1, 0.01, cfg, mouseOutputActive: true);
            totalDx += step.Dx;
        }
        Assert.Equal(1, totalDx);

        // 3. Deactivating mouse output resets sub-pixel remainder immediately
        var inactiveOut = proc.ProcessSample(0.2, -50.3, 0.1, 0.01, cfg, mouseOutputActive: false);
        Assert.Equal(0, inactiveOut.Dx);
        Assert.Equal(0, inactiveOut.Dy);

        // 4. Roll & Combined horizontal axes + InvertX/Y
        proc.ResetFilterState();
        cfg.HorizontalAxis = "roll";
        cfg.DeadzoneDegPerSec = 0.0;
        // Raw Z = -10.9 => roll = -(-10.9 - 0.1) = +11.0 deg/s => dx = trunc(11 * 0.01 * 14) = +1
        var rollOut = proc.ProcessSample(0.2, -0.3, -10.9, 0.01, cfg, mouseOutputActive: true);
        Assert.Equal(1, rollOut.Dx);

        proc.ResetFilterState();
        cfg.HorizontalAxis = "combined";
        cfg.InvertX = true;
        cfg.InvertY = true;
        // Raw X = +10.2 => pitch = +10 -> inverted => -10 -> dy = -1
        // Yaw = +10, Roll = +8 => combined = 10 + 6 = +16 -> inverted => -16 -> dx = trunc(-16 * 0.01 * 14) = -2
        var combInv = proc.ProcessSample(10.2, -10.3, -7.9, 0.01, cfg, mouseOutputActive: true);
        Assert.Equal(-2, combInv.Dx);
        Assert.Equal(-1, combInv.Dy);

        // 5. Smoothing dampens step response compared to raw
        proc.ResetFilterState();
        cfg.HorizontalAxis = "yaw";
        cfg.InvertX = false;
        cfg.InvertY = false;
        cfg.Smoothing = 0.5;
        var smOut = proc.ProcessSample(0.2, -20.3, 0.1, 0.01, cfg, mouseOutputActive: true);
        Assert.InRange(smOut.FilteredYawDegPerSec, 9.5, 10.5);
    }

    [Theory]
    [InlineData("always", 0x0000, 0, 0, true)]
    [InlineData("lt", 0x0000, 120, 0, true)]
    [InlineData("lt", 0x0000, 10, 0, false)]
    [InlineData("rt", 0x0000, 0, 120, true)]
    [InlineData("rt", 0x0000, 0, 10, false)]
    [InlineData("lb", 0x0100, 0, 0, true)]
    [InlineData("rb", 0x0200, 0, 0, true)]
    [InlineData("ls", 0x0040, 0, 0, true)]
    [InlineData("rs", 0x0080, 0, 0, true)]
    [InlineData("a", 0x1000, 0, 0, true)]
    [InlineData("b", 0x2000, 0, 0, true)]
    [InlineData("x", 0x4000, 0, 0, true)]
    [InlineData("y", 0x8000, 0, 0, true)]
    [InlineData("start", 0x0010, 0, 0, true)]
    [InlineData("back", 0x0020, 0, 0, true)]
    [InlineData("dpad_up", 0x0001, 0, 0, true)]
    [InlineData("dpad_down", 0x0002, 0, 0, true)]
    [InlineData("dpad_left", 0x0004, 0, 0, true)]
    [InlineData("dpad_right", 0x0008, 0, 0, true)]
    [InlineData("lt_pause", 0x0000, 0, 0, true)]
    [InlineData("lt_pause", 0x0000, 200, 0, false)]
    public void GyroSignalProcessor_EvaluateActivation_CoversAllModes(
        string activation,
        ushort buttons,
        byte lt,
        byte rt,
        bool expected)
    {
        Assert.Equal(expected, GyroSignalProcessor.EvaluateActivation(activation, buttons, lt, rt));
    }

    [Fact]
    public void GyroSettings_SplitModeAndLegacyLtPauseMigration_WorkCorrectly()
    {
        Assert.Equal("off", GyroSignalProcessor.ComposeMode(false, false));
        Assert.Equal("mouse", GyroSignalProcessor.ComposeMode(true, false));
        Assert.Equal("dsu", GyroSignalProcessor.ComposeMode(false, true));
        Assert.Equal("both", GyroSignalProcessor.ComposeMode(true, true));

        Assert.Equal((false, false), GyroSignalProcessor.SplitMode("off"));
        Assert.Equal((true, false), GyroSignalProcessor.SplitMode("mouse"));
        Assert.Equal((false, true), GyroSignalProcessor.SplitMode("dsu"));
        Assert.Equal((true, true), GyroSignalProcessor.SplitMode("both"));

        var defaults = new GyroSettings();
        Assert.Equal("hold", defaults.TriggerBehavior);
        Assert.False(defaults.MouseEnabled);
        Assert.False(defaults.DsuEnabled);

        var migrated = new GyroSettings
        {
            Mode = "mouse",
            Activation = "lt_pause"
        };
        GyroSignalProcessor.NormalizeSettings(migrated);
        Assert.Equal("lt", migrated.Activation);
        Assert.Equal("hold_pause", migrated.TriggerBehavior);
        Assert.True(migrated.MouseEnabled);
        Assert.False(migrated.DsuEnabled);
    }

    [Fact]
    public void GyroSignalProcessor_TriggerBehaviorsAndCustomVkTriggers_WorkCorrectly()
    {
        var proc = new GyroSignalProcessor();

        // 1. Custom VK_F17 (0x80) and VK_RSHIFT (0xA1) normalization, labels, and raw key evaluation
        Assert.Equal("vk:0x80", GyroSignalProcessor.NormalizeActivation("VK:80"));
        Assert.Equal("vk:0xA1", GyroSignalProcessor.NormalizeActivation("vk:0xa1"));
        Assert.Equal("F17 (背键)", GyroSignalProcessor.FormatActivationLabel("vk:0x80"));
        Assert.Equal("RShift", GyroSignalProcessor.FormatActivationLabel("vk:0xA1"));
        Assert.Equal("lt", GyroSignalProcessor.NormalizeActivation("vk:0x01")); // mouse clicks rejected

        Assert.True(GyroSignalProcessor.EvaluateRawTriggerPressed("vk:0x80", 0, 0, 0, vk => vk == 0x80));
        Assert.False(GyroSignalProcessor.EvaluateRawTriggerPressed("vk:0x80", 0, 0, 0, vk => vk == 0x81));
        Assert.True(GyroSignalProcessor.EvaluateRawTriggerPressed("vk:0xA1", 0, 0, 0, vk => vk == 0xA1));

        // 2. Hold behavior
        Assert.False(proc.EvaluateTriggerOutput("vk:0x80", "hold", rawKeyPressed: false));
        Assert.True(proc.EvaluateTriggerOutput("vk:0x80", "hold", rawKeyPressed: true));
        Assert.False(proc.EvaluateTriggerOutput("vk:0x80", "hold", rawKeyPressed: false));

        // 3. Hold-pause behavior
        Assert.True(proc.EvaluateTriggerOutput("lt", "hold_pause", rawKeyPressed: false));
        Assert.False(proc.EvaluateTriggerOutput("lt", "hold_pause", rawKeyPressed: true));
        Assert.True(proc.EvaluateTriggerOutput("lt", "hold_pause", rawKeyPressed: false));

        // 4. Rising-edge Toggle behavior + ResetTriggerState
        proc.ResetTriggerState();
        Assert.False(proc.EvaluateTriggerOutput("vk:0x80", "toggle", rawKeyPressed: false));
        Assert.True(proc.EvaluateTriggerOutput("vk:0x80", "toggle", rawKeyPressed: true));  // press 1 -> latch ON
        Assert.True(proc.EvaluateTriggerOutput("vk:0x80", "toggle", rawKeyPressed: true));  // still held -> stay ON
        Assert.True(proc.EvaluateTriggerOutput("vk:0x80", "toggle", rawKeyPressed: false)); // released -> stay ON
        Assert.True(proc.IsToggleLatched);
        Assert.False(proc.EvaluateTriggerOutput("vk:0x80", "toggle", rawKeyPressed: true)); // press 2 -> latch OFF
        Assert.False(proc.EvaluateTriggerOutput("vk:0x80", "toggle", rawKeyPressed: false));
        Assert.False(proc.IsToggleLatched);

        // 5. Always ignores key release
        Assert.True(proc.EvaluateTriggerOutput("always", "toggle", rawKeyPressed: false));
    }

    [Fact]
    public void GpdV2PacketCodec_BackButtonF17_EncodeDecodeAndLabel_WorkCorrectly()
    {
        Assert.Equal("F17 (体感触发)", GpdV2PacketCodec.ResolveKeyLabel(0x006C));
        Assert.Equal("F17", GpdV2PacketCodec.ResolveShortKeyLabel(0x006C));

        var buf = new byte[GpdV2PacketCodec.ConfigBufferSize];
        buf[0] = 0xAA;
        buf[1] = 0x55;
        GpdV2PacketCodec.UpdateConfigHeaderChecksum(buf);

        GpdV2PacketCodec.ApplyUpdateInPlace(buf, new GpdControllerUpdateRequest
        {
            L4SingleHidCode = 0x006C,
            R4SingleHidCode = 0x0000,
            RumbleLevel = 1
        });

        Assert.True(GpdV2PacketCodec.VerifyChecksum(buf));
        var decoded = GpdV2PacketCodec.Decode(buf, "3.06", "1.08");
        Assert.Equal((ushort)0x006C, decoded.L4KeyCode);
        Assert.Equal("F17 (体感触发)", decoded.L4KeyLabel);
        Assert.Equal((ushort)0x0000, decoded.R4KeyCode);
    }

    [Fact]
    public void GyroSignalProcessor_SelectSampleSource_NeverFreezesWhenCallbacksStopOrNeverFire()
    {
        // Regression for ACPI\BMI0160\1: before callbacks ever arrive, obey brief initial grace then continuously PollGetData
        Assert.Equal(SensorSampleSource.WaitForCallback, GyroSignalProcessor.SelectSampleSource(false, long.MaxValue, 50));
        Assert.Equal(SensorSampleSource.PollGetData, GyroSignalProcessor.SelectSampleSource(false, long.MaxValue, 150));
        Assert.Equal(SensorSampleSource.PollGetData, GyroSignalProcessor.SelectSampleSource(false, long.MaxValue, 1800));

        // When a real OnDataUpdated callback arrives recently (<120ms), use cache
        Assert.Equal(SensorSampleSource.UseCallbackCache, GyroSignalProcessor.SelectSampleSource(true, 10, 500));

        // If callbacks later stop firing (>=120ms stale), drop back to PollGetData instead of freezing the last sample
        Assert.Equal(SensorSampleSource.PollGetData, GyroSignalProcessor.SelectSampleSource(true, 120, 500));
        Assert.Equal(SensorSampleSource.PollGetData, GyroSignalProcessor.SelectSampleSource(true, 1000, 1500));
    }

    [Fact]
    public void GyroSignalProcessor_EvaluateMouseOutputGate_AllowsHoldInUiAndPausesContinuousModes()
    {
        // 1. Disabled / trigger released / recording always suppress output without UI-focus pause badge
        Assert.Equal(new GyroMouseGateResult(false, false), GyroSignalProcessor.EvaluateMouseOutputGate(false, true, false, false, "lt", "hold"));
        Assert.Equal(new GyroMouseGateResult(false, false), GyroSignalProcessor.EvaluateMouseOutputGate(true, false, false, false, "lt", "hold"));
        Assert.Equal(new GyroMouseGateResult(false, false), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, true, true, "lt", "hold"));

        // 2. Hold trigger (LT / custom F17) stays active even inside HaloDeck UI for live sensitivity testing
        Assert.Equal(new GyroMouseGateResult(true, false), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, true, false, "lt", "hold"));
        Assert.Equal(new GyroMouseGateResult(true, false), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, true, false, "vk:0x80", "hold"));

        // 3. Continuous modes (always / hold_pause / toggle) pause cleanly while UI is focused and resume in game/desktop
        Assert.Equal(new GyroMouseGateResult(false, true), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, true, false, "always", "hold"));
        Assert.Equal(new GyroMouseGateResult(false, true), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, true, false, "lt", "hold_pause"));
        Assert.Equal(new GyroMouseGateResult(false, true), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, true, false, "vk:0x80", "toggle"));

        Assert.Equal(new GyroMouseGateResult(true, false), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, false, false, "always", "hold"));
        Assert.Equal(new GyroMouseGateResult(true, false), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, false, false, "lt", "hold_pause"));
        Assert.Equal(new GyroMouseGateResult(true, false), GyroSignalProcessor.EvaluateMouseOutputGate(true, true, false, false, "vk:0x80", "toggle"));
    }

    [Fact]
    public void GyroSignalProcessor_ResolveEffectiveSettings_AppliesPerGameOverrideAndScale()
    {
        var global = new GyroSettings
        {
            Mode = "mouse",
            SensitivityX = 1.5,
            SensitivityY = 2.0,
            DsuPort = 26760
        };

        var disabledProf = new GamePerformanceProfile
        {
            Enabled = false,
            GyroModeOverride = "off",
            GyroSensitivityScale = 0.5
        };
        var effDisabled = GyroSignalProcessor.ResolveEffectiveSettings(global, disabledProf);
        Assert.Equal("mouse", effDisabled.Mode);
        Assert.Equal(1.5, effDisabled.SensitivityX, 4);

        var enabledProf = new GamePerformanceProfile
        {
            Enabled = true,
            GyroModeOverride = "both",
            GyroSensitivityScale = 2.0
        };
        var effEnabled = GyroSignalProcessor.ResolveEffectiveSettings(global, enabledProf);
        Assert.Equal("both", effEnabled.Mode);
        Assert.Equal(3.0, effEnabled.SensitivityX, 4);
        Assert.Equal(4.0, effEnabled.SensitivityY, 4);
    }

    [Fact]
    public void DsuProtocolCodec_Crc32AndPackets_MatchCemuhookSpecification()
    {
        // Standard IEEE 802.3 CRC32 test vector
        uint checkCrc = DsuProtocolCodec.ComputeCrc32("123456789"u8);
        Assert.Equal(0xCBF43926u, checkCrc);

        // Build and verify 0x100000 version response
        byte[] verResp = DsuProtocolCodec.BuildVersionResponse(0x12345678u);
        Assert.Equal(22, verResp.Length);
        Assert.Equal("DSUS", Encoding.ASCII.GetString(verResp, 0, 4));
        Assert.Equal((ushort)1001, BinaryPrimitives.ReadUInt16LittleEndian(verResp.AsSpan(4, 2)));
        Assert.Equal((ushort)6, BinaryPrimitives.ReadUInt16LittleEndian(verResp.AsSpan(6, 2)));
        Assert.Equal(0x00100000u, BinaryPrimitives.ReadUInt32LittleEndian(verResp.AsSpan(16, 4)));
        Assert.Equal((ushort)1001, BinaryPrimitives.ReadUInt16LittleEndian(verResp.AsSpan(20, 2)));
        AssertValidServerCrc(verResp);

        // Build and verify 0x100001 controller info response (connected & disconnected)
        byte[] infoConn = DsuProtocolCodec.BuildControllerInfoResponse(0x12345678u, slot: 0, connected: true);
        Assert.Equal(32, infoConn.Length);
        Assert.Equal((ushort)16, BinaryPrimitives.ReadUInt16LittleEndian(infoConn.AsSpan(6, 2)));
        Assert.Equal(0x00100001u, BinaryPrimitives.ReadUInt32LittleEndian(infoConn.AsSpan(16, 4)));
        Assert.Equal((byte)0, infoConn[20]);
        Assert.Equal((byte)2, infoConn[21]); // connected
        Assert.Equal((byte)2, infoConn[22]); // DS4 model (full gyro)
        Assert.Equal((byte)1, infoConn[23]); // USB
        AssertValidServerCrc(infoConn);

        byte[] infoDisc = DsuProtocolCodec.BuildControllerInfoResponse(0x12345678u, slot: 1, connected: false);
        Assert.Equal((byte)1, infoDisc[20]);
        Assert.Equal((byte)0, infoDisc[21]);
        AssertValidServerCrc(infoDisc);

        // Build and verify 0x100002 motion+pad packet byte offsets
        var motion = new DsuMotionSample(
            TimestampMicroseconds: 123456789UL,
            AccelX: 0.125f,
            AccelY: -0.25f,
            AccelZ: -0.98f,
            GyroPitchDegPerSec: 12.5f,
            GyroYawDegPerSec: -45.25f,
            GyroRollDegPerSec: 3.75f);
        var pad = new DsuPadState(
            ButtonsMask: 0x1110, // Start (0x10) + LB (0x100) + A (0x1000)
            LeftTrigger: 200,
            RightTrigger: 0,
            ThumbLX: 0,
            ThumbLY: 32767,
            ThumbRX: -32768,
            ThumbRY: 0);

        byte[] dataPkt = DsuProtocolCodec.BuildControllerDataPacket(0x12345678u, slot: 0, packetNumber: 77, motion, pad);
        Assert.Equal(100, dataPkt.Length);
        Assert.Equal((ushort)84, BinaryPrimitives.ReadUInt16LittleEndian(dataPkt.AsSpan(6, 2)));
        Assert.Equal(0x00100002u, BinaryPrimitives.ReadUInt32LittleEndian(dataPkt.AsSpan(16, 4)));
        Assert.Equal((byte)1, dataPkt[31]); // isConnected
        Assert.Equal(77u, BinaryPrimitives.ReadUInt32LittleEndian(dataPkt.AsSpan(32, 4)));
        Assert.Equal((byte)0x08, dataPkt[36]); // Start
        Assert.Equal((byte)(0x01 | 0x04 | 0x40), dataPkt[37]); // L2 + L1 + A
        Assert.Equal((byte)255, dataPkt[41]); // LY max
        Assert.Equal((byte)0, dataPkt[42]);   // RX min
        Assert.Equal((byte)200, dataPkt[55]); // L2 analog
        Assert.Equal(123456789UL, BinaryPrimitives.ReadUInt64LittleEndian(dataPkt.AsSpan(68, 8)));
        Assert.Equal(0.125f, BinaryPrimitives.ReadSingleLittleEndian(dataPkt.AsSpan(76, 4)));
        Assert.Equal(-0.25f, BinaryPrimitives.ReadSingleLittleEndian(dataPkt.AsSpan(80, 4)));
        Assert.Equal(-0.98f, BinaryPrimitives.ReadSingleLittleEndian(dataPkt.AsSpan(84, 4)));
        Assert.Equal(12.5f, BinaryPrimitives.ReadSingleLittleEndian(dataPkt.AsSpan(88, 4)));
        Assert.Equal(-45.25f, BinaryPrimitives.ReadSingleLittleEndian(dataPkt.AsSpan(92, 4)));
        Assert.Equal(3.75f, BinaryPrimitives.ReadSingleLittleEndian(dataPkt.AsSpan(96, 4)));
        AssertValidServerCrc(dataPkt);

        // Client packet parsing + bad CRC rejection
        byte[] clientReq = BuildClientDataSubscriptionPacket(slot: 0);
        Assert.True(DsuProtocolCodec.TryParseClientPacket(clientReq, out var parsed));
        Assert.Equal(DsuProtocolCodec.MsgControllerData, parsed.MessageType);
        Assert.Equal((byte)0, parsed.DataRequestSlot);

        clientReq[20] ^= 0xFF; // corrupt payload without updating CRC
        Assert.False(DsuProtocolCodec.TryParseClientPacket(clientReq, out _));
    }

    [Fact]
    public void GyroSignalProcessor_SwapXY_MapsAxesAndPreservesRawSensorBias()
    {
        var proc = new GyroSignalProcessor();
        var cfg = new GyroSettings
        {
            Mode = "mouse",
            HorizontalAxis = "yaw",
            SensitivityX = 1.0,
            SensitivityY = 1.0,
            DeadzoneDegPerSec = 0.0,
            Smoothing = 0.0,
            SwapXY = true,
            BiasX = 0.4,
            BiasY = -0.6,
            BiasZ = 0.2
        };

        // 1. Resting raw sensor reading equals stored raw bias: zero output regardless of SwapXY
        var restSwapped = proc.ProcessSample(0.4, -0.6, 0.2, 0.01, cfg, mouseOutputActive: true);
        Assert.Equal(0, restSwapped.Dx);
        Assert.Equal(0, restSwapped.Dy);
        Assert.Equal(0.0, restSwapped.FilteredPitchDegPerSec, 6);
        Assert.Equal(0.0, restSwapped.FilteredYawDegPerSec, 6);

        proc.ResetFilterState();
        cfg.SwapXY = false;
        var restNative = proc.ProcessSample(0.4, -0.6, 0.2, 0.01, cfg, mouseOutputActive: true);
        Assert.Equal(0, restNative.Dx);
        Assert.Equal(0, restNative.Dy);
        Assert.Equal(0.0, restNative.FilteredPitchDegPerSec, 6);
        Assert.Equal(0.0, restNative.FilteredYawDegPerSec, 6);

        // 2. Pure raw X excitation (adjX = +10, adjY = 0) drives yaw when SwapXY=true and pitch when SwapXY=false
        proc.ResetFilterState();
        cfg.SwapXY = true;
        var swappedX = proc.ProcessSample(10.4, -0.6, 0.2, 0.01, cfg, mouseOutputActive: true);
        Assert.Equal(0.0, swappedX.FilteredPitchDegPerSec, 6);
        Assert.Equal(-10.0, swappedX.FilteredYawDegPerSec, 6);
        Assert.Equal(-1, swappedX.Dx);
        Assert.Equal(0, swappedX.Dy);

        proc.ResetFilterState();
        cfg.SwapXY = false;
        var nativeX = proc.ProcessSample(10.4, -0.6, 0.2, 0.01, cfg, mouseOutputActive: true);
        Assert.Equal(10.0, nativeX.FilteredPitchDegPerSec, 6);
        Assert.Equal(0.0, nativeX.FilteredYawDegPerSec, 6);
        Assert.Equal(0, nativeX.Dx);
        Assert.NotEqual(0, nativeX.Dy);
    }

    [Fact]
    public void GyroSignalProcessor_StickOutput_MapsAxesAntiDeadzoneCircularClampAndHighSensitivity()
    {
        var proc = new GyroSignalProcessor();
        var cfg = new GyroSettings
        {
            Mode = "mouse",
            AimOutputTarget = "right_stick",
            HorizontalAxis = "yaw",
            SensitivityX = 1.0,
            SensitivityY = 1.0,
            DeadzoneDegPerSec = 0.0,
            StickAntiDeadzone = 0.15,
            Smoothing = 0.0,
            SwapXY = false
        };

        // 1. Turn right (rawY = -60 => yaw = +60 deg/s) and tilt top away / look up (rawX = -60 => pitch = -60 deg/s)
        //    In XInput: Right is +X, Up is +Y (opposite of screen-space mouse dy).
        proc.ProcessSample(-60.0, -60.0, 0.0, 0.01, cfg, mouseOutputActive: false);
        var active = proc.ComputeStickOutput(cfg, stickOutputActive: true);
        Assert.True(active.StickX > 15000, $"Expected positive StickX for right turn, got {active.StickX}");
        Assert.True(active.StickY > 15000, $"Expected positive StickY for look-up pitch, got {active.StickY}");
        double radialMag = Math.Sqrt(active.NormalizedX * active.NormalizedX + active.NormalizedY * active.NormalizedY);
        Assert.InRange(radialMag, 0.70, 1.0001);

        // 2. Inactive gate returns exact neutral zero
        var inactive = proc.ComputeStickOutput(cfg, stickOutputActive: false);
        Assert.Equal(0, inactive.StickX);
        Assert.Equal(0, inactive.StickY);

        // 3. Diagonal extreme velocity with high sensitivity (10.0x) circularly clamps to unit disk (never > 32767)
        cfg.SensitivityX = 10.0;
        cfg.SensitivityY = 10.0;
        proc.ResetFilterState();
        proc.ProcessSample(-100.0, -100.0, 0.0, 0.01, cfg, mouseOutputActive: false);
        var highSens = proc.ComputeStickOutput(cfg, stickOutputActive: true);
        double highMag = Math.Sqrt(highSens.NormalizedX * highSens.NormalizedX + highSens.NormalizedY * highSens.NormalizedY);
        Assert.InRange(highMag, 0.99, 1.0001);
        Assert.InRange(highSens.StickX, 23000, 23300); // ~32767 / sqrt(2)
        Assert.InRange(highSens.StickY, 23000, 23300);

        // 4. Anti-deadzone lifts gentle micro-aiming above in-game stick deadzone
        cfg.SensitivityX = 1.0;
        cfg.SensitivityY = 1.0;
        cfg.StickAntiDeadzone = 0.20;
        proc.ResetFilterState();
        proc.ProcessSample(0.0, -12.0, 0.0, 0.01, cfg, mouseOutputActive: false); // 12 deg/s => r = 0.10
        var withAntiDz = proc.ComputeStickOutput(cfg, stickOutputActive: true);
        cfg.StickAntiDeadzone = 0.0;
        var noAntiDz = proc.ComputeStickOutput(cfg, stickOutputActive: true);
        Assert.True(withAntiDz.StickX > noAntiDz.StickX + 5000,
            $"Expected anti-deadzone boost: with={withAntiDz.StickX}, without={noAntiDz.StickX}");

        // 5. Left Stick + Roll steering mode (clockwise roll => rawZ < 0 => StickX > 0)
        cfg.AimOutputTarget = "left_stick";
        cfg.HorizontalAxis = "roll";
        proc.ResetFilterState();
        proc.ProcessSample(0.0, 0.0, -60.0, 0.01, cfg, mouseOutputActive: false);
        var steerRight = proc.ComputeStickOutput(cfg, stickOutputActive: true);
        Assert.True(steerRight.StickX > 15000);
        Assert.Equal(0, steerRight.StickY);

        // 6. InvertX / InvertY flip signs cleanly
        cfg.HorizontalAxis = "yaw";
        cfg.InvertX = true;
        cfg.InvertY = true;
        proc.ResetFilterState();
        proc.ProcessSample(-60.0, -60.0, 0.0, 0.01, cfg, mouseOutputActive: false);
        var inv = proc.ComputeStickOutput(cfg, stickOutputActive: true);
        Assert.True(inv.StickX < -15000);
        Assert.True(inv.StickY < -15000);
    }

    [Fact]
    public void GyroSignalProcessor_MergeStickAxisAndPerGameStickOverride_WorkSafely()
    {
        Assert.Equal(32767, GyroSignalProcessor.MergeStickAxis(25000, 15000));
        Assert.Equal(-32767, GyroSignalProcessor.MergeStickAxis(-25000, -15000));
        Assert.Equal(5000, GyroSignalProcessor.MergeStickAxis(15000, -10000));

        var global = new GyroSettings
        {
            Mode = "dsu",
            AimOutputTarget = "mouse",
            SensitivityX = 6.0,
            SensitivityY = 6.0
        };
        var prof = new GamePerformanceProfile
        {
            GameId = "steam:999",
            GameName = "Forza Horizon",
            Enabled = true,
            GyroModeOverride = "left_stick",
            GyroSensitivityScale = 2.0
        };

        var eff = GyroSignalProcessor.ResolveEffectiveSettings(global, prof);
        Assert.Equal("both", eff.Mode); // preserves global DSU while enabling stick output
        Assert.Equal("left_stick", eff.AimOutputTarget);
        Assert.True(eff.StickEnabled);
        Assert.Equal(12.0, eff.SensitivityX, 4);
        Assert.Equal(12.0, eff.SensitivityY, 4);
    }

    private static byte[] BuildClientDataSubscriptionPacket(byte slot)
    {
        var pkt = new byte[28];
        "DSUC"u8.CopyTo(pkt);
        BinaryPrimitives.WriteUInt16LittleEndian(pkt.AsSpan(4, 2), DsuProtocolCodec.ProtocolVersion);
        BinaryPrimitives.WriteUInt16LittleEndian(pkt.AsSpan(6, 2), 12);
        BinaryPrimitives.WriteUInt32LittleEndian(pkt.AsSpan(12, 4), 0xABCDEF01u);
        BinaryPrimitives.WriteUInt32LittleEndian(pkt.AsSpan(16, 4), DsuProtocolCodec.MsgControllerData);
        pkt[20] = 0x01; // subscribe by slot
        pkt[21] = slot;
        uint crc = DsuProtocolCodec.ComputeCrc32(pkt);
        BinaryPrimitives.WriteUInt32LittleEndian(pkt.AsSpan(8, 4), crc);
        return pkt;
    }

    private static void AssertValidServerCrc(byte[] pkt)
    {
        uint recorded = BinaryPrimitives.ReadUInt32LittleEndian(pkt.AsSpan(8, 4));
        byte[] copy = (byte[])pkt.Clone();
        Array.Clear(copy, 8, 4);
        uint computed = DsuProtocolCodec.ComputeCrc32(copy);
        Assert.Equal(computed, recorded);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
