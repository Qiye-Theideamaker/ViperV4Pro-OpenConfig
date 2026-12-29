// ============================================================================
// ViperV4Pro-OpenConfig — 非盈利开源研究项目 / Non-Profit Research Project
// Original Author: Qiye-Theideamaker
// Original Repo:   https://github.com/Qiye-Theideamaker/ViperV4Pro-OpenConfig
// Copyright (c) 2026 Qiye-Theideamaker. All Rights Reserved.
//
// 【严禁商用 · 严禁转载 · 允许署名二次开发】
// 1. 本项目为纯非盈利项目，严禁任何形式的商用、售卖、付费代刷或盈利活动；
// 2. 未经作者书面授权，严禁原样转载、搬运或二次分发本源码及文档；
// 3. 允许二次开发，但必须显著注释来源于原作者 Qiye-Theideamaker 及原仓库，
//    且二次开发产物同样严禁商用盈利。详见仓库根目录 LICENSE。
//
// [STRICTLY NON-COMMERCIAL · NO REPOSTING · ATTRIBUTION REQUIRED]
// Commercial use and unauthorized reposting are prohibited. Derivative works
// are permitted ONLY with clear attribution to Qiye-Theideamaker & the repo
// above, and derivative outputs MUST remain non-commercial. See LICENSE.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ViperConfig4
{
    public class DeviceEntry
    {
        public ushort Pid;
        public string Path;
        public string InstanceId;
        public string DisplayName;
        public override string ToString() { return DisplayName; }
    }

    public class DpiStage
    {
        public int Index; // 1..5
        public int X;
        public int Y;
        public ushort Extra;
    }

    public class LiveModeClassification
    {
        public string Code = "UNKNOWN";
        public string Label = "";
        public bool IsValidKnownMode;
        public bool IsAsync;
        public bool Is16K;
        public bool IsLockedHealthy;
        public int SensorFps;
        public int PollingHz;
    }

    public class FirmwareMigrationPlan
    {
        public bool NeedCleanAndRewrite;
        public string Reason = "";
        public bool RewriteToStockEmpty;
        public bool DisableRest = true;
        public bool AngleSnapping;
        public bool CpiDownshift = false;
        public byte Deadzone = 0x28;
        public byte LandA = 0x02;
        public byte LandB = 0x20;
    }

    public class LiveLockRegs
    {
        public bool Valid;
        public byte B24_40;
        public byte B24_41;
        public byte B24_46;
        public byte B6_57;
        public byte B6_53;

        public bool IsStandard8KLock() { return Valid && B24_40 == 0x41 && B24_41 == 0x11 && B24_46 == 0x80 && B6_57 == 0x64 && B6_53 == 0x02; }
        public bool Is16KLock() { return Valid && B24_40 == 0x41 && B24_41 == 0x10 && B24_46 == 0x80 && B6_57 == 0x64 && B6_53 == 0x02; }
        public bool Is8KAsync() { return Valid && B24_40 == 0x00 && B24_41 == 0x11 && B24_46 == 0x00 && B6_57 == 0x64 && B6_53 == 0x01; }
        public bool Is16KAsync() { return Valid && B24_40 == 0x00 && B24_41 == 0x10 && B24_46 == 0x00 && B6_57 == 0x64 && B6_53 == 0x01; }
        public bool Is4KLock() { return Valid && B24_40 == 0x41 && B24_41 == 0x12 && B24_46 == 0x00 && B6_57 == 0x32 && B6_53 == 0x02; }
        public bool Is4KAsync() { return Valid && B24_40 == 0x00 && B24_41 == 0x12 && B24_46 == 0x00 && B6_57 == 0x32 && B6_53 == 0x01; }
        public bool Is2KLock() { return Valid && B24_40 == 0x41 && B24_41 == 0x13 && B24_46 == 0x00 && B6_57 == 0x19 && B6_53 == 0x02; }
        public bool Is2KAsync() { return Valid && B24_40 == 0x00 && B24_41 == 0x13 && B24_46 == 0x00 && B6_57 == 0x19 && B6_53 == 0x01; }
        public bool Is1KLock() { return Valid && B24_40 == 0x41 && B24_41 == 0x14 && B24_46 == 0x00 && B6_57 == 0x19 && B6_53 == 0x02; }
        public bool Is1KAsync() { return Valid && B24_40 == 0x00 && B24_41 == 0x14 && B24_46 == 0x00 && B6_57 == 0x19 && B6_53 == 0x01; }
        public bool IsModeELowPower() { return Valid && B24_40 == 0x41 && B24_41 == 0x14 && B24_46 == 0x00 && B6_57 == 0x0D && B6_53 == 0x02; }

        public string ToShortHex()
        {
            if (!Valid) return "-- -- -- -- --";
            return string.Format("{0:X2} {1:X2} {2:X2} {3:X2} {4:X2}", B24_40, B24_41, B24_46, B6_57, B6_53);
        }

        public string ToLabeledHex()
        {
            if (!Valid) return "b24:40=--  b24:41=--  b24:46=--  b6:57=--  b6:53=--";
            return string.Format("b24:40={0:X2}  b24:41={1:X2}  b24:46={2:X2}  b6:57={3:X2}  b6:53={4:X2}",
                B24_40, B24_41, B24_46, B6_57, B6_53);
        }

        public LiveModeClassification ClassifyInfo(bool zh)
        {
            return ViperTransport.ClassifyLiveRegs(this, zh, 0);
        }

        public LiveModeClassification ClassifyInfo(bool zh, int actualPollingHz)
        {
            return ViperTransport.ClassifyLiveRegs(this, zh, actualPollingHz);
        }

        public string Classify(bool zh)
        {
            return ViperTransport.ClassifyLiveRegs(this, zh, 0).Label;
        }

        public string Classify(bool zh, int actualPollingHz)
        {
            return ViperTransport.ClassifyLiveRegs(this, zh, actualPollingHz).Label;
        }
    }

    public class SensorTelemetry
    {
        public bool Valid;
        public byte ProductId;      // b0:00 (0x5A)
        public byte Reg0_07;        // b0:07 (SQUAL 表面成像质量)
        public byte Reg0_0F;        // b0:0F (分频遥测 A)
        public byte Reg0_10;        // b0:10 (分频遥测 B)
        public byte Reg0_40;        // b0:40 (bit7=DisableRest, bit1:0=perf)
        public byte Reg0_56;        // b0:56 (Angle Snapping: 00/0D)
        public byte Reg5_44;        // b5:44 (bit6=1 关闭 CPI 降档/原厂默认 0x44, bit6=0 开启 CPI 降档/0x04)
        public byte Reg6_53;        // b6:53 (内部帧周期控制: 默认02, 异步01)
        public byte Reg6_57;        // b6:57 (8K=0x64, 4K=0x32, 2K/1K=0x19, 1K-E=0x0D)
        public byte Reg6_6B;        // b6:6B (mask 0x3F=Rest Deadzone)
        public byte Reg7_42;        // b7:42 (0x32)
        public byte Reg7_51;        // b7:51 (8K=0x1C, other=0x21)
        public byte Reg7_53;        // b7:53 (8K=0x00, other=0x01)
        public byte Reg7_7C;        // b7:7C (Frame Sync window A)
        public byte Reg7_7D;        // b7:7D (Frame Sync window B)
        public byte Reg12_4D;       // b12:4D (Landing smooth A)
        public byte Reg12_6B;       // b12:6B (8K=0x2F, 4K=0x18, 2K=0x0C, 1K-E=0x06)
        public byte Reg24_40;       // b24:40 (Frame Sync 运行使能: 0x41=开, 0x00=关)
        public byte Reg24_41;       // b24:41 (Mode/锁相分频: 0x10=16K档, 0x11=8K, 0x12..0x14)
        public byte Reg24_44;       // b24:44 (8K=0x0A, other=0x28)
        public byte Reg24_46;       // b24:46 (8K Frame Sync lock=0x80, 关=0x00)
        public byte Reg24_54;       // b24:54 (Landing smooth B: stock 0x20)

        // v1.06.00+ 板载 Flash 掉电持久化状态
        public bool LiveSpiRead;        // true=已执行真实 SPI 寄存器读取；false=零干扰从板载 RAM 持久化槽推导
        public bool PersistSupported;
        public bool PersistActive;
        public byte PersistFlags;
        public byte PersistDeadzone;
        public byte PersistLandA;
        public byte PersistLandB;
        public byte PersistFpsOverride; // v1.07.00+: 0=同档默认, 1=2000(v1.13.00固件未重定向), 2=4000, 3=8000, 4=16000 FPS

        public SensorTelemetry Clone()
        {
            return (SensorTelemetry)MemberwiseClone();
        }

        public bool DisableRest { get { return (Reg0_40 & 0x80) != 0; } }
        public int AngleSnapping { get { return Reg0_56 == 0x00 ? 0 : (Reg0_56 == 0x0D ? 1 : -1); } }
        // b05:44[6]: 1=关闭 CPI 降档（雷蛇原厂默认 0x44），0=开启 CPI 降档（0x04）
        public bool CpiDownshift { get { return (Reg5_44 & 0x40) == 0; } }
        public int DeadzoneRaw { get { return Reg6_6B & 0x3F; } }
        public bool FrameSyncEnabled { get { return !(Reg24_40 == 0x00 && Reg24_46 == 0x00); } }
        public bool Is16KActive { get { return Reg24_41 == 0x10 && Reg24_46 == 0x80 && Reg24_40 == 0x41; } }
        public bool Is16KAsyncActive { get { return Valid && Reg24_40 == 0x00 && Reg24_41 == 0x10 && Reg24_46 == 0x00 && Reg6_53 == 0x01; } }
        public bool PersistOc16K { get { return PersistActive && (PersistFlags & 0x08) != 0; } }
        public bool PersistFrameSyncOff { get { return PersistActive && (PersistFlags & 0x10) != 0; } }
        public bool Persist16KAsync { get { return PersistActive && (PersistFlags & 0x18) == 0x18; } }

        public int ActualSensorFps()
        {
            if (!Valid) return 0;
            if (Is16KActive || Is16KAsyncActive) return 16000;
            if (Reg24_41 == 0x11 && Reg6_57 == 0x64) return 8000;
            if (Reg24_41 == 0x12 && Reg6_57 == 0x32) return 4000;
            if (Reg24_41 == 0x13 || Reg24_41 == 0x14) return 2000;
            return Reg6_57 == 0x64 ? 8000 : (Reg6_57 == 0x32 ? 4000 : 2000);
        }

        public string ModeSummary(bool zh)
        {
            return ModeSummary(zh, 0);
        }

        public string ModeSummary(bool zh, int actualPollingHz)
        {
            if (!Valid) return zh ? "未读取（需要 Livehook 固件）" : "Unavailable (Livehook required)";
            var live = new LiveLockRegs
            {
                Valid = true,
                B24_40 = Reg24_40,
                B24_41 = Reg24_41,
                B24_46 = Reg24_46,
                B6_57 = Reg6_57,
                B6_53 = Reg6_53
            };
            var cls = ViperTransport.ClassifyLiveRegs(live, zh, actualPollingHz);
            if (cls.IsValidKnownMode) return cls.Label;
            return string.Format("Custom (40={0:X2} 41={1:X2} 46={2:X2} 57={3:X2} 53={4:X2})", Reg24_40, Reg24_41, Reg24_46, Reg6_57, Reg6_53);
        }

        public int LandingPresetIndex()
        {
            if (Reg12_4D == 0x02 && Reg24_54 == 0x20) return 0; // V4 原厂 (02 / 20)
            if (Reg12_4D == 0x02 && Reg24_54 == 0x02) return 1; // 最小平滑 (02 / 02)
            if (Reg12_4D == 0x00 && Reg24_54 == 0x00) return 2; // 零平滑极限 (00 / 00)
            if (Reg12_4D == 0x04 && Reg24_54 == 0x04) return 3; // 轻度平滑 (04 / 04)
            if (Reg12_4D == 0x10 && Reg24_54 == 0x10) return 4; // 强平滑 (10 / 10)
            return 5; // 自定义
        }

        public int ActiveQuickPresetIndex()
        {
            if (!Valid) return -1;
            // 纯死区 + 落地平滑 + 低速 CPI 降档（四档均保持原厂 b05:44[6]=1 关闭降档，与 USB 回报率、传感器 FPS 及帧同步开关 100% 独立解耦）
            if (Reg12_4D == 0x02 && Reg24_54 == 0x20 && DeadzoneRaw == 0x28 && !CpiDownshift) return 0; // ① V4P 原厂柔稳 (40 / 32)
            if (Reg12_4D == 0x02 && Reg24_54 == 0x02 && DeadzoneRaw == 0x20 && !CpiDownshift) return 1; // ② V3P 经典均衡 (32 / 2)
            if (Reg12_4D == 0x02 && Reg24_54 == 0x02 && DeadzoneRaw == 0x00 && !CpiDownshift) return 2; // ③ 零死区微平滑 (0 / 2)
            if (Reg12_4D == 0x00 && Reg24_54 == 0x00 && DeadzoneRaw == 0x00 && !CpiDownshift) return 3; // ④ 零阻尼极限裸感 (0 / 0)
            return -1;
        }
    }

    public class DeviceSnapshot
    {
        public bool Connected;
        public ushort Pid;
        public string FirmwareVersion = "-";
        public string DongleVersion = "-";
        public string DeviceFingerprint = "";
        public bool HookActive;
        public int BatteryPercent = -1;
        public int Charging = -1;
        public int PollingRateHz = 1000;
        public int ActiveStage = 1;
        public List<DpiStage> Stages = new List<DpiStage>();
        public byte[] RawStageTable;

        // LOD
        public bool LodAsymmetric;
        public int LodPreset = 1;   // 0=Low,1=Med,2=High
        public int LodLift = 11;    // 2..26
        public int LodLand = 3;     // 1..25

        // Power & Dongle LEDs (V4 3-LED array via 7/0x95)
        public int SleepSeconds = 300;
        public int LowBatteryPercent = 30;
        public bool HasDongleLeds;
        public byte[] DongleLeds = new byte[3]; // 3 independent LED modes (0..4)

        // Dynamic Sensitivity & Angle
        public bool DynEnabled;
        public int DynMode = 3;      // 0=Classic, 1=Natural, 2=Jump, 3=Custom
        public int DynThreshold = 0; // 0..250
        public int RotationAngle = 0; // -44..44
        public bool CustomCurveValid;
        public float[] CustomCurve = new float[250];

        // Buttons (layer 0 & layer 1)
        public bool ButtonsValid;
        public byte[] ButtonIds = new byte[8];
        public byte[,][] ButtonRecords = new byte[2, 8][];

        // Sensor Livehook Telemetry
        public SensorTelemetry Sensor = new SensorTelemetry();

        public DeviceSnapshot Clone()
        {
            var c = new DeviceSnapshot
            {
                Connected = Connected, Pid = Pid, FirmwareVersion = FirmwareVersion, DongleVersion = DongleVersion,
                DeviceFingerprint = DeviceFingerprint,
                HookActive = HookActive, BatteryPercent = BatteryPercent, Charging = Charging,
                PollingRateHz = PollingRateHz, ActiveStage = ActiveStage,
                LodAsymmetric = LodAsymmetric, LodPreset = LodPreset, LodLift = LodLift, LodLand = LodLand,
                SleepSeconds = SleepSeconds, LowBatteryPercent = LowBatteryPercent, HasDongleLeds = HasDongleLeds,
                DynEnabled = DynEnabled, DynMode = DynMode, DynThreshold = DynThreshold,
                RotationAngle = RotationAngle, CustomCurveValid = CustomCurveValid, ButtonsValid = ButtonsValid,
                Sensor = Sensor != null ? Sensor.Clone() : new SensorTelemetry()
            };
            foreach (var st in Stages)
                c.Stages.Add(new DpiStage { Index = st.Index, X = st.X, Y = st.Y, Extra = st.Extra });
            if (RawStageTable != null) c.RawStageTable = (byte[])RawStageTable.Clone();
            Array.Copy(DongleLeds, c.DongleLeds, 3);
            Array.Copy(CustomCurve, c.CustomCurve, CustomCurve.Length);
            Array.Copy(ButtonIds, c.ButtonIds, 8);
            for (int l = 0; l < 2; l++)
                for (int i = 0; i < 8; i++)
                    if (ButtonRecords[l, i] != null) c.ButtonRecords[l, i] = (byte[])ButtonRecords[l, i].Clone();
            return c;
        }
    }

    /// <summary>V4 Pro 刷机前 6 项原厂正品硬件白名单校验结果（100% 只读零副作用）</summary>
    public class V4HardwareWhitelistResult
    {
        public bool Passed;
        public bool HasWired00E5;
        public bool HasWirelessDonglePlugged;
        public string DetectedFw = "-";
        public string DetectedProduct = "-";
        public string DetectedManufacturer = "-";
        public string DetectedSerialMasked = "-";
        public string DetectedDeviceHash = "";
        public byte DetectedSensorPid;
        public string Headline = "";
        public List<string> Checks = new List<string>();
        public List<string> Failures = new List<string>();

        public string BuildReportText(bool zh)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Headline);
            sb.AppendLine();
            for (int i = 0; i < Checks.Count; i++) sb.AppendLine(Checks[i]);
            if (Failures.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(zh ? "【拦截原因】" : "[Block Reasons]");
                for (int i = 0; i < Failures.Count; i++) sb.AppendLine("  ✗ " + Failures[i]);
            }
            sb.AppendLine();
            sb.AppendLine(zh ? ViperTransport.FLASH_DISCLAIMER_ZH : ViperTransport.FLASH_DISCLAIMER_EN);
            return sb.ToString();
        }
    }

    public class ViperTransport : IDisposable
    {
        public const string FLASH_DISCLAIMER_ZH = "【刷机须知】本工具与方案仅基于原厂正品标准硬件测试验证。市面上部分第三方搬板或魔改鼠标可能存在非原厂硬件差异，强行刷机存在变砖风险；工具已启用原厂硬件特征校验，请务必确认主板来源后再操作。";
        public const string FLASH_DISCLAIMER_EN = "[Flashing Notice] This tool and firmware are verified ONLY on genuine stock factory hardware. Some third-party re-shelled or modified mice may contain non-stock hardware differences that risk bricking if flashed; genuine hardware verification is enabled—please verify your PCB origin before proceeding.";

        public const int REPORT_BYTES = 91;
        public const int ARG_BYTES = 80;
        public const byte MOUSE_TX = 0x1F;
        public const byte RECEIVER_TX = 0xFF;
        public const int CURVE_POINTS = 250;
        public const int DPI_MIN = 100;
        public const int DPI_MAX = 50000;
        public const int DPI_STEP = 1;

        static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);
        readonly object _lock = new object();
        string _devicePath;
        public ushort ActivePid { get; private set; }
        public bool IsOpen { get { return !string.IsNullOrEmpty(_devicePath); } }

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA
        {
            public uint cbSize;
            public Guid InterfaceClassGuid;
            public uint Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct HIDD_ATTRIBUTES
        {
            public uint Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputLen, OutputLen, FeatureLen;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort a, b, c, d, e, f, g, h, i, j;
        }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid hidGuid);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(IntPtr h, ref HIDD_ATTRIBUTES attr);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetManufacturerString(IntPtr h, StringBuilder buf, uint bufLenBytes);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetProductString(IntPtr h, StringBuilder buf, uint bufLenBytes);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(IntPtr h, out IntPtr pp);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr pp);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pp, out HIDP_CAPS caps);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(IntPtr h, byte[] buf, uint len);
        [DllImport("hid.dll")] static extern bool HidD_GetFeature(IntPtr h, byte[] buf, uint len);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g, string e, IntPtr p, uint f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr i, IntPtr d, ref Guid g, uint idx, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr i, ref SP_DEVICE_INTERFACE_DATA d, IntPtr det, uint sz, out uint req, IntPtr dd);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr i);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFileW(string n, uint a, uint s, IntPtr sec, uint d, uint f, IntPtr t);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        public static byte PacketXor(byte[] p)
        {
            byte v = 0;
            for (int j = 3; j <= 88; j++) v ^= p[j];
            return v;
        }

        public static int CodeToHz(byte code)
        {
            switch (code)
            {
                case 1: return 8000;
                case 2: return 4000;
                case 4: return 2000;
                case 8: return 1000;
                case 16: return 500;
                case 32: return 250;
                case 64: return 125;
                default: return 0;
            }
        }

        public static byte HzToCode(int hz)
        {
            switch (hz)
            {
                case 8000: return 1;
                case 4000: return 2;
                case 2000: return 4;
                case 1000: return 8;
                case 500: return 16;
                case 250: return 32;
                case 125: return 64;
                default: return 0;
            }
        }

        public static int NormalizeDpi(int dpi, int step = 1)
        {
            if (dpi < DPI_MIN) dpi = DPI_MIN;
            if (dpi > DPI_MAX) dpi = DPI_MAX;
            if (step <= 1) return dpi;
            int rounded = ((dpi + step / 2) / step) * step;
            if (rounded < DPI_MIN) rounded = DPI_MIN;
            if (rounded > DPI_MAX) rounded = DPI_MAX;
            return rounded;
        }

        public static List<DeviceEntry> Discover()
        {
            var list = new List<DeviceEntry>();
            Guid g;
            HidD_GetHidGuid(out g);
            IntPtr info = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 0x12);
            if (info == INVALID_HANDLE) return list;
            try
            {
                for (uint i = 0; ; i++)
                {
                    var iface = new SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                    if (!SetupDiEnumDeviceInterfaces(info, IntPtr.Zero, ref g, i, ref iface)) break;
                    uint req;
                    SetupDiGetDeviceInterfaceDetailW(info, ref iface, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req < 6 || req > 65536) continue;
                    IntPtr mem = Marshal.AllocHGlobal((int)req);
                    try
                    {
                        Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                        uint dummy;
                        if (!SetupDiGetDeviceInterfaceDetailW(info, ref iface, mem, req, out dummy, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(mem.ToInt64() + 4));
                        string up = path.ToUpperInvariant();
                        if (!up.Contains("VID_1532") || (!up.Contains("PID_00E5") && !up.Contains("PID_00E6"))) continue;
                        IntPtr h = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                        if (h == INVALID_HANDLE) continue;
                        try
                        {
                            var attr = new HIDD_ATTRIBUTES { Size = (uint)Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                            IntPtr pp;
                            if (HidD_GetAttributes(h, ref attr) && attr.VendorID == 0x1532 &&
                                (attr.ProductID == 0x00E5 || attr.ProductID == 0x00E6) &&
                                HidD_GetPreparsedData(h, out pp))
                            {
                                HIDP_CAPS caps;
                                bool ok = HidP_GetCaps(pp, out caps) == 0x00110000 && caps.FeatureLen == REPORT_BYTES;
                                HidD_FreePreparsedData(pp);
                                if (ok)
                                {
                                    string[] parts = path.Split('#');
                                    string inst = parts.Length > 2 ? parts[2] : path;
                                    string mode = attr.ProductID == 0x00E5 ? "USB 有线 (00E5)" : "HyperSpeed 无线 (00E6)";
                                    list.Add(new DeviceEntry
                                    {
                                        Pid = attr.ProductID,
                                        Path = path,
                                        InstanceId = inst,
                                        DisplayName = mode
                                    });
                                }
                            }
                        }
                        finally { CloseHandle(h); }
                    }
                    finally { Marshal.FreeHGlobal(mem); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(info); }

            // 仅当存在多台相同 PID 设备时追加短实例号，单设备保持简洁名称防止窄窗/高缩放下下拉框截断
            for (int i = 0; i < list.Count; i++)
            {
                int samePid = 0;
                for (int j = 0; j < list.Count; j++)
                    if (list[j].Pid == list[i].Pid) samePid++;
                if (samePid > 1 && !string.IsNullOrEmpty(list[i].InstanceId))
                {
                    string inst = list[i].InstanceId;
                    string shortInst = inst.Length > 8 ? inst.Substring(0, 8) : inst;
                    list[i].DisplayName = string.Format("{0} [{1}]", list[i].DisplayName, shortInst);
                }
            }

            // 优先将有线 00E5 排在前面
            list.Sort((a, b) => a.Pid.CompareTo(b.Pid));
            return list;
        }

        static bool IsPlausibleStockSerial(string sn)
        {
            if (string.IsNullOrEmpty(sn) || sn.Length < 10) return false;
            int alnum = 0;
            for (int i = 0; i < sn.Length; i++)
            {
                char ch = sn[i];
                if (ch < 0x21 || ch > 0x7E) return false;
                if ((ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) alnum++;
            }
            return alnum >= 10;
        }

        static string MaskSerial(string sn)
        {
            if (string.IsNullOrEmpty(sn)) return "-";
            if (sn.Length <= 6) return sn;
            return sn.Substring(0, 4) + new string('*', sn.Length - 6) + sn.Substring(sn.Length - 2);
        }

        public static string ComputeDeviceFingerprint(string rawSerial)
        {
            if (string.IsNullOrEmpty(rawSerial)) return "";
            byte[] data = Encoding.UTF8.GetBytes("V4P|" + rawSerial.Trim().ToUpperInvariant());
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] h = sha.ComputeHash(data);
                return "V4P:" + BitConverter.ToString(h, 0, 8).Replace("-", "");
            }
        }

        public string ReadDeviceFingerprint()
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                byte[] oSn;
                if (MouseCmd(0, 0x82, new byte[22], 22, out oSn))
                {
                    int n = 0;
                    while (n < 22 && oSn[n] != 0) n++;
                    string raw = Encoding.ASCII.GetString(oSn, 0, n).Trim();
                    if (IsPlausibleStockSerial(raw)) return ComputeDeviceFingerprint(raw);
                }
                if (attempt < 2) Thread.Sleep(25);
            }
            return "";
        }

        /// <summary>轻量只读探测当前在线 V4 Pro（有线/无线）出厂序列号脱敏指纹，供启动门槛识别换新机。</summary>
        public static bool ProbeConnectedDeviceFingerprint(out string devHash, out bool hasMouseOnline)
        {
            devHash = "";
            hasMouseOnline = false;
            try
            {
                var devs = Discover();
                if (devs == null || devs.Count == 0) return false;
                for (int i = 0; i < devs.Count; i++)
                {
                    using (var tr = new ViperTransport())
                    {
                        if (!tr.Open(devs[i])) continue;
                        byte[] o;
                        if (!tr.MouseCmd(0, 0x87, new byte[4], 4, out o)) continue;
                        hasMouseOnline = true;
                        string fp = tr.ReadDeviceFingerprint();
                        if (!string.IsNullOrEmpty(fp)) { devHash = fp; return true; }
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// 刷机前原厂正品 Viper V4 Pro 6 项硬件白名单硬校验（仅放行通过全部原厂特征的 USB 有线标准主板 0x00E5）。
        /// 100% 只读零副作用；不依赖易误判的未实证指令，绝不误杀原厂正品 V4P。
        /// </summary>
        public static V4HardwareWhitelistResult VerifyGenuineHardwareForFlashing(bool zh = true)
        {
            var res = new V4HardwareWhitelistResult();
            Guid g;
            HidD_GetHidGuid(out g);
            IntPtr info = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 0x12);

            var wiredCands = new List<Tuple<string, ushort, string, string>>();
            var otherRazerPids = new HashSet<ushort>();

            if (info != INVALID_HANDLE)
            {
                try
                {
                    for (uint i = 0; ; i++)
                    {
                        var iface = new SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                        if (!SetupDiEnumDeviceInterfaces(info, IntPtr.Zero, ref g, i, ref iface)) break;
                        uint req;
                        SetupDiGetDeviceInterfaceDetailW(info, ref iface, IntPtr.Zero, 0, out req, IntPtr.Zero);
                        if (req < 6 || req > 65536) continue;
                        IntPtr mem = Marshal.AllocHGlobal((int)req);
                        try
                        {
                            Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                            uint dummy;
                            if (!SetupDiGetDeviceInterfaceDetailW(info, ref iface, mem, req, out dummy, IntPtr.Zero)) continue;
                            string path = Marshal.PtrToStringUni(new IntPtr(mem.ToInt64() + 4));
                            if (!path.ToUpperInvariant().Contains("VID_1532")) continue;
                            IntPtr h = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                            if (h == INVALID_HANDLE) continue;
                            try
                            {
                                var attr = new HIDD_ATTRIBUTES { Size = (uint)Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                                IntPtr pp;
                                if (!HidD_GetAttributes(h, ref attr) || attr.VendorID != 0x1532) continue;
                                if (attr.ProductID == 0x00E6)
                                {
                                    res.HasWirelessDonglePlugged = true;
                                    continue;
                                }
                                if (attr.ProductID != 0x00E5)
                                {
                                    otherRazerPids.Add(attr.ProductID);
                                    continue;
                                }
                                if (!HidD_GetPreparsedData(h, out pp)) continue;
                                HIDP_CAPS caps;
                                bool ok = HidP_GetCaps(pp, out caps) == 0x00110000 && caps.FeatureLen == REPORT_BYTES;
                                HidD_FreePreparsedData(pp);
                                if (!ok) continue;

                                var mfgSb = new StringBuilder(128);
                                var prodSb = new StringBuilder(128);
                                string mfg = HidD_GetManufacturerString(h, mfgSb, 256) ? mfgSb.ToString().Trim() : "";
                                string prod = HidD_GetProductString(h, prodSb, 256) ? prodSb.ToString().Trim() : "";
                                wiredCands.Add(Tuple.Create(path, attr.VersionNumber, mfg, prod));
                            }
                            finally { CloseHandle(h); }
                        }
                        finally { Marshal.FreeHGlobal(mem); }
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(info); }
            }

            if (wiredCands.Count == 0)
            {
                res.Headline = zh ? "⛔ 原厂硬件校验拦截：请使用 USB 有线直连鼠标" : "⛔ Hardware Verification Blocked: Wired USB connection required";
                if (res.HasWirelessDonglePlugged)
                    res.Failures.Add(zh ? "当前仅检测到无线接收器。刷写前请先拔掉无线接收器，并用 USB 数据线直连鼠标本体后重试。（诊断码：HW-E01）" : "Only wireless dongle detected. Unplug the wireless dongle and connect the mouse directly via USB cable. (Code: HW-E01)");
                else if (otherRazerPids.Count > 0)
                    res.Failures.Add(zh ? "当前接入的设备与本驱动支持的原厂 Viper V4 Pro 标准有线型号不匹配，已拦截操作。（诊断码：HW-E01）" : "Connected device does not match standard wired Viper V4 Pro. Operation blocked. (Code: HW-E01)");
                else
                    res.Failures.Add(zh ? "未检测到 USB 有线直连的 Viper V4 Pro。请确认数据线已插稳，且已完全退出雷云（Synapse）等占用软件后重试。（诊断码：HW-E01）" : "No wired Viper V4 Pro detected. Check USB cable and fully exit Razer Synapse before retrying. (Code: HW-E01)");
                return res;
            }

            Tuple<string, ushort, string, string> picked = wiredCands[0];
            using (var tr = new ViperTransport())
            {
                // 优选能打通 00:87 的接口
                for (int i = 0; i < wiredCands.Count; i++)
                {
                    var c = wiredCands[i];
                    if (tr.Open(new DeviceEntry { Pid = 0x00E5, Path = c.Item1 }))
                    {
                        byte[] probeOut;
                        if (tr.MouseCmd(0, 0x87, new byte[4], 4, out probeOut)) { picked = c; break; }
                    }
                }
                res.HasWired00E5 = true;
                res.DetectedManufacturer = string.IsNullOrEmpty(picked.Item3) ? "(空)" : picked.Item3;
                res.DetectedProduct = string.IsNullOrEmpty(picked.Item4) ? "(空)" : picked.Item4;

                // 1. USB 有线直连 & 硬件标识（内部强验，对外仅展示人类可读状态，不暴露协议/寄存器细节）
                bool usbVerOk = (picked.Item2 != 0x0000 && picked.Item2 != 0xFFFF);

                // 2. USB 字符串描述符
                bool prodOk = picked.Item4.IndexOf("Razer", StringComparison.OrdinalIgnoreCase) >= 0
                           && picked.Item4.IndexOf("Viper V4 Pro", StringComparison.OrdinalIgnoreCase) >= 0;
                bool mfgOk = string.IsNullOrWhiteSpace(picked.Item3)
                          || picked.Item3.IndexOf("Razer", StringComparison.OrdinalIgnoreCase) >= 0;
                bool descOk = prodOk && mfgOk;

                if (!tr.Open(new DeviceEntry { Pid = 0x00E5, Path = picked.Item1 }))
                {
                    res.Failures.Add(zh ? "无法与鼠标建立控制通信，请完全退出雷云（Synapse）或其他外设软件后重试。（诊断码：HW-E02）" : "Unable to communicate with mouse. Exit Razer Synapse or conflicting software and retry. (Code: HW-E02)");
                    res.Headline = zh ? "⛔ 原厂硬件校验拦截：设备通信受阻" : "⛔ Hardware Verification Blocked: Device Busy";
                    return res;
                }

                // 3. 原厂版本指令一致性
                byte[] o87, o81;
                bool ok87 = tr.MouseCmd(0, 0x87, new byte[4], 4, out o87);
                bool ok81 = tr.MouseCmd(0, 0x81, new byte[2], 2, out o81);
                bool verRangeOk = ok87 && o87[0] == 1 && o87[1] <= 29;
                bool verMatchOk = ok87 && ok81 && o81[0] == o87[0] && o81[1] == o87[1];
                res.DetectedFw = ok87 ? string.Format("{0}.{1:D2}.{2:D2}", o87[0], o87[1], o87[2]) : (zh ? "无响应" : "No response");
                bool check3 = verRangeOk && verMatchOk;

                // 4. 原厂传感能力签名（兼容 Livehook 态）
                byte livePidByte = 0;
                bool hasLivehook = false;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (tr.SpiRead(0, 0x00, out livePidByte)) { hasLivehook = true; break; }
                    if (attempt == 0) Thread.Sleep(20);
                }

                byte[] o80 = new byte[2];
                bool ok80 = false;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    byte[] tmp80;
                    if (tr.MouseCmd(11, 0x80, new byte[2], 2, out tmp80))
                    {
                        o80 = tmp80;
                        if (o80[0] == 0x01 && o80[1] == 0x04) { ok80 = true; break; }
                    }
                    if (attempt < 2) Thread.Sleep(20);
                }
                byte[] o8e = new byte[6];
                bool ok8e = false;
                if (!hasLivehook)
                {
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        byte[] tmp8e;
                        if (tr.MouseCmd(11, 0x8E, new byte[6], 6, out tmp8e))
                        {
                            o8e = tmp8e;
                            if (o8e[0] == 0x04 && o8e[1] == 0x00 && o8e[2] == 0x00 && o8e[3] == 0x00 && o8e[4] == 0x08 && o8e[5] == 0x12)
                            { ok8e = true; break; }
                        }
                        if (attempt < 2) Thread.Sleep(20);
                    }
                }
                bool check4Sig = hasLivehook ? (ok80 && livePidByte == 0x5A) : (ok80 && ok8e);

                // 5. 原厂核心协议响应
                byte[] dpiReq = new byte[80]; dpiReq[0] = 1;
                byte[] oDpi, oLod, oDyn, oRot;
                bool okDpi = tr.MouseCmd(4, 0x86, dpiReq, 80, out oDpi) && oDpi[0] == 1 && oDpi[2] >= 1 && oDpi[2] <= 5;
                if (okDpi)
                {
                    int cnt = oDpi[2];
                    for (int si = 0; si < cnt; si++)
                    {
                        int off = 3 + 7 * si;
                        int dx = (oDpi[off + 1] << 8) | oDpi[off + 2];
                        int dy = (oDpi[off + 3] << 8) | oDpi[off + 4];
                        if (dx < DPI_MIN || dx > DPI_MAX || dy < DPI_MIN || dy > DPI_MAX) { okDpi = false; break; }
                    }
                }
                bool okLod = tr.MouseCmd(11, 0x8B, new byte[] { 0, 4, 0, 0 }, 4, out oLod);
                bool okDyn = tr.MouseCmd(11, 0x90, new byte[] { 0, 0 }, 2, out oDyn);
                bool okRot = tr.MouseCmd(11, 0x94, new byte[] { 0, 0, 0 }, 3, out oRot);
                bool check5 = okDpi && okLod && okDyn && okRot;

                // 6. 出厂序列号校验
                string snRaw = "";
                bool okSnCmd = false;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    byte[] oSn;
                    if (tr.MouseCmd(0, 0x82, new byte[22], 22, out oSn))
                    {
                        int lenSn = 0;
                        while (lenSn < 22 && oSn[lenSn] != 0) lenSn++;
                        string candSn = Encoding.ASCII.GetString(oSn, 0, lenSn).Trim();
                        okSnCmd = true;
                        snRaw = candSn;
                        if (IsPlausibleStockSerial(candSn)) break;
                    }
                    if (attempt < 2) Thread.Sleep(20);
                }
                bool snOk = okSnCmd && IsPlausibleStockSerial(snRaw);
                res.DetectedSerialMasked = snOk ? MaskSerial(snRaw) : (zh ? "(异常)" : "(Invalid)");
                res.DetectedDeviceHash = snOk ? ComputeDeviceFingerprint(snRaw) : "";

                // 7. 物理传感器校验
                bool chipOk = !hasLivehook || (livePidByte == 0x5A);
                if (hasLivehook) res.DetectedSensorPid = livePidByte;

                // 汇总为简洁、可排查但不泄露底层校验细节的 4 项用户反馈
                bool connOk = usbVerOk && descOk;
                bool hwIntegrityOk = check4Sig && check5 && snOk && chipOk;
                res.Checks.Add(string.Format("{0} {1}{2}",
                    connOk ? "✓" : "✗",
                    zh ? "连接与设备身份：USB 有线直连 · Razer Viper V4 Pro" : "Connection & Device: Wired USB · Razer Viper V4 Pro",
                    res.HasWirelessDonglePlugged ? (zh ? " [⚠ 检测到无线接收器仍在连接，刷写前请先拔掉]" : " [⚠ Wireless dongle still plugged — unplug before flashing]") : ""));
                res.Checks.Add(string.Format("{0} {1}: {2}",
                    snOk ? "✓" : "✗",
                    zh ? "出厂序列号核验" : "Factory Serial",
                    snOk ? res.DetectedSerialMasked : (zh ? "未通过" : "Failed")));
                res.Checks.Add(string.Format("{0} {1}: v{2}",
                    check3 ? "✓" : "✗",
                    zh ? "当前固件状态" : "Firmware Status",
                    res.DetectedFw));
                res.Checks.Add(string.Format("{0} {1}: {2}",
                    hwIntegrityOk ? "✓" : "✗",
                    zh ? "主板与传感器完整性校验" : "PCB & Sensor Integrity",
                    hwIntegrityOk ? (zh ? "通过" : "Passed") : (zh ? "未通过" : "Failed")));

                if (!ok87 && !okDpi && !okSnCmd)
                {
                    res.Failures.Add(zh ? "鼠标未响应控制指令，请唤醒鼠标、完全退出雷云（Synapse）并重新插拔 USB 线后重试。（诊断码：HW-E02）" : "Mouse did not respond. Wake mouse, exit Razer Synapse, replug USB cable and retry. (Code: HW-E02)");
                }
                else
                {
                    if (!connOk)
                        res.Failures.Add(zh ? "当前连接的设备身份与原厂 Viper V4 Pro 有线标准不一致，请确认使用原装线直连正品设备。（诊断码：HW-E01）" : "Connected device identity does not match standard wired Viper V4 Pro. (Code: HW-E01)");
                    if (!check3)
                        res.Failures.Add(zh ? "当前固件状态异常或版本不在支持范围内，请重插 USB 线并退出雷云后重试。（诊断码：HW-E03）" : "Firmware state or version is out of supported range. Replug USB and exit Synapse, then retry. (Code: HW-E03)");
                    if (!hwIntegrityOk)
                        res.Failures.Add(zh ? "检测到主板、序列号或传感器特征与原厂标准硬件不一致（常见于第三方搬板/魔改鼠标），为防变砖已自动拦截。（诊断码：HW-E04）" : "PCB, serial, or sensor hardware signature does not match genuine stock hardware (common on re-shelled/modified units). Blocked to prevent bricking. (Code: HW-E04)");
                }
            }

            res.Passed = (res.Failures.Count == 0);
            res.Headline = res.Passed
                ? (zh ? "✅ 原厂正品 Viper V4 Pro 硬件校验已通过！" : "✅ Genuine Razer Viper V4 Pro hardware verification passed!")
                : (zh ? "⛔ 原厂硬件校验未通过，已拦截刷机以防变砖！" : "⛔ Hardware verification FAILED — flashing blocked!");
            ErrorReporter.Log(res.Passed ? "INFO" : "WARN", "V4 Hardware Check: " + (res.Passed ? "PASS" : "BLOCKED") + " | FW=" + res.DetectedFw + " | Fails=" + res.Failures.Count);
            return res;
        }

        public bool Open(DeviceEntry dev)
        {
            lock (_lock)
            {
                Close();
                if (dev == null || string.IsNullOrEmpty(dev.Path)) return false;
                // 按需短连接探测：验证设备可打开后立即关闭句柄，待机时零 HID 句柄占用
                IntPtr probe = CreateFileW(dev.Path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (probe == INVALID_HANDLE) return false;
                CloseHandle(probe);
                _devicePath = dev.Path;
                ActivePid = dev.Pid;
                return true;
            }
        }

        public void Close()
        {
            lock (_lock)
            {
                _devicePath = null;
                ActivePid = 0;
            }
        }

        public void Dispose() { Close(); }

        public bool Exchange(byte txid, byte cls, byte cmd, byte[] args, int len, out byte[] outBuf, out int status)
        {
            outBuf = new byte[ARG_BYTES];
            status = -1;
            lock (_lock)
            {
                if (string.IsNullOrEmpty(_devicePath)) return false;
                IntPtr h = CreateFileW(_devicePath, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h == INVALID_HANDLE) return false;
                try
                {
                    byte[] t = new byte[REPORT_BYTES];
                    byte[] r = new byte[REPORT_BYTES];
                    if (args != null && len > 0) Array.Copy(args, 0, t, 9, len);
                    t[2] = txid; t[6] = (byte)len; t[7] = cls; t[8] = cmd;
                    t[89] = PacketXor(t);

                    bool readOnly = (cmd & 0x80) != 0;
                    if (cls == 11 && cmd == 0x86 && len >= 1) readOnly = (t[9] == 2 || t[9] == 4);

                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        if (!HidD_SetFeature(h, t, REPORT_BYTES)) return false;
                        Thread.Sleep(attempt == 0 ? 22 : 55);
                        bool matched = false;
                        for (int poll = 0; poll < 8; poll++)
                        {
                            Array.Clear(r, 0, r.Length);
                            if (!HidD_GetFeature(h, r, REPORT_BYTES)) return false;
                            if (r[0] == 0 && r[2] == t[2] && r[7] == t[7] && r[8] == t[8] && r[89] == PacketXor(r))
                            {
                                matched = true;
                                status = r[1];
                                if (status == 2)
                                {
                                    if (cls == 11 && cmd == 0x86)
                                    {
                                        bool validAck = (t[9] == 3 || t[9] == 4)
                                            ? (r[9] == 0xAA)
                                            : (r[9] == 0xAA && r[10] == t[10] && r[11] == t[11]);
                                        if (!validAck)
                                        {
                                            status = 5;
                                            return false;
                                        }
                                    }
                                    Array.Copy(r, 9, outBuf, 0, ARG_BYTES);
                                    return true;
                                }
                                if (status != 1 && status != 0) break;
                            }
                            Thread.Sleep(12);
                        }
                        if (!readOnly) break;
                        if (matched && status != 1 && status != 0 && status != 4) break;
                    }
                    return false;
                }
                finally
                {
                    CloseHandle(h);
                }
            }
        }

        public bool MouseCmd(byte cls, byte cmd, byte[] args, int len, out byte[] outBuf)
        {
            int st;
            return Exchange(MOUSE_TX, cls, cmd, args, len, out outBuf, out st);
        }

        public bool ReceiverCmd(byte cls, byte cmd, byte[] args, int len, out byte[] outBuf)
        {
            int st;
            return Exchange(RECEIVER_TX, cls, cmd, args, len, out outBuf, out st);
        }

        public bool SpiRead(byte bank, byte reg, out byte val)
        {
            val = 0;
            byte[] o; int st;
            bool ok = Exchange(MOUSE_TX, 11, 0x86, new byte[] { 2, bank, reg, 0 }, 4, out o, out st);
            if (ok) val = o[3];
            return ok;
        }

        public bool SpiWrite(byte bank, byte reg, byte val)
        {
            byte[] o; int st;
            return Exchange(MOUSE_TX, 11, 0x86, new byte[] { 1, bank, reg, val }, 4, out o, out st);
        }

        public bool SpiWriteVerified(byte bank, byte reg, byte val)
        {
            byte[] o; int st;
            if (!Exchange(MOUSE_TX, 11, 0x86, new byte[] { 1, bank, reg, val }, 4, out o, out st)) return false;
            byte check;
            return SpiRead(bank, reg, out check) && check == val;
        }

        public bool SpiModifyBits(byte bank, byte reg, byte mask, byte valueBits)
        {
            byte orig;
            if (!SpiRead(bank, reg, out orig)) return false;
            byte desired = (byte)((orig & ~mask) | (valueBits & mask));
            if (desired == orig) return true;
            if (SpiWriteVerified(bank, reg, desired)) return true;
            // 失败自动尝试回滚
            SpiWriteVerified(bank, reg, orig);
            return false;
        }

        public bool WriteLandingSmoothing(byte v12_4d, byte v24_54)
        {
            byte origA, origB;
            if (!SpiRead(12, 0x4D, out origA) || !SpiRead(24, 0x54, out origB)) return false;
            if (!SpiWriteVerified(12, 0x4D, v12_4d)) return false;
            if (!SpiWriteVerified(24, 0x54, v24_54))
            {
                SpiWriteVerified(12, 0x4D, origA);
                return false;
            }
            return true;
        }

        public bool ReadPersistentSensor(out bool active, out byte flags, out byte deadzone, out byte landA, out byte landB)
        {
            byte dummyFps;
            return ReadPersistentSensor(out active, out flags, out deadzone, out landA, out landB, out dummyFps);
        }

        public bool ReadPersistentSensor(out bool active, out byte flags, out byte deadzone, out byte landA, out byte landB, out byte fpsOverride)
        {
            active = false; flags = 0; deadzone = 0; landA = 0; landB = 0; fpsOverride = 0;
            byte[] o; int st;
            if (!Exchange(MOUSE_TX, 11, 0x86, new byte[] { 4, 0, 0, 0, 0, 0, 0 }, 7, out o, out st)) return false;
            active = (o[1] == 0xA5);
            flags = o[2];
            deadzone = o[3];
            landA = o[4];
            landB = o[5];
            fpsOverride = (o.Length > 6 && o[6] <= 4) ? o[6] : (byte)0;
            return true;
        }

        public static bool IsPersistV7(string fwVer)
        {
            if (string.IsNullOrEmpty(fwVer)) return false;
            string[] parts = fwVer.Trim().Split('.');
            int maj, min;
            if (parts.Length >= 2 && int.TryParse(parts[0], out maj) && int.TryParse(parts[1], out min))
                return maj > 1 || (maj == 1 && min >= 7);
            return false;
        }

        public static bool Is16KAsyncFirmware(string fwVer)
        {
            if (string.IsNullOrEmpty(fwVer)) return false;
            return FirmwareManager.CompareVersion(fwVer, "1.09.90") >= 0;
        }

        public static bool IsAllRateAsyncFirmware(string fwVer)
        {
            if (string.IsNullOrEmpty(fwVer)) return false;
            return FirmwareManager.CompareVersion(fwVer, "1.13.00") >= 0;
        }

        /// <summary>
        /// 驱动与 ViperBlackboxLab 共用的唯一权威实时寄存器判定器（op=2 读回 b24:40 / b24:41 / b24:46 / b6:57 / b6:53）：
        /// 完整识别 16K/8K/4K/2K/1K 锁相与异步全部 10 态 + Mode E 低电态。
        /// 2 参数重载保持向后兼容（不传入回报率时仅描述传感器扫描率，不再误写死「8K 回报率」）。
        /// </summary>
        public static LiveModeClassification ClassifyLiveRegs(LiveLockRegs r, bool zh)
        {
            return ClassifyLiveRegs(r, zh, 0);
        }

        /// <summary>
        /// 带实际 USB 回报率感知的实时寄存器判定器：
        /// 当 actualPollingHz &gt; 0 时，按「实际 USB 回报率 + 传感器扫描率（帧同步开/异步 · 5B 寄存器）」精准输出，
        /// 彻底避免低回报率 + 4K/8K/16K 独立刷新率时误把传感器寄存器态写成「8K+16K」。
        /// </summary>
        public static LiveModeClassification ClassifyLiveRegs(LiveLockRegs r, bool zh, int actualPollingHz)
        {
            var c = new LiveModeClassification();
            c.PollingHz = actualPollingHz > 0 ? actualPollingHz : 0;
            if (r == null || !r.Valid)
            {
                c.Code = "UNREAD";
                c.Label = zh ? "未读取（请确认鼠标已唤醒且为补丁固件）" : "Not read (wake mouse & ensure patched FW)";
                return c;
            }

            string scanTag = null;
            string modeTag = null;
            bool isModeE = false;

            if (r.Is16KAsync())
            {
                c.Code = "16K_ASYNC"; c.IsValidKnownMode = true; c.IsAsync = true; c.Is16K = true; c.SensorFps = 16000;
                scanTag = "16K"; modeTag = "Mode A";
            }
            else if (r.Is16KLock())
            {
                c.Code = "16K_LOCK"; c.IsValidKnownMode = true; c.Is16K = true; c.IsLockedHealthy = true; c.SensorFps = 16000;
                scanTag = "16K"; modeTag = "Mode A";
            }
            else if (r.Is8KAsync())
            {
                c.Code = "8K_ASYNC"; c.IsValidKnownMode = true; c.IsAsync = true; c.SensorFps = 8000;
                scanTag = "8K"; modeTag = "Mode A";
            }
            else if (r.IsStandard8KLock())
            {
                c.Code = "8K_LOCK"; c.IsValidKnownMode = true; c.IsLockedHealthy = true; c.SensorFps = 8000;
                scanTag = "8K"; modeTag = "Mode A";
            }
            else if (r.Is4KAsync())
            {
                c.Code = "4K_ASYNC"; c.IsValidKnownMode = true; c.IsAsync = true; c.SensorFps = 4000;
                scanTag = "4K"; modeTag = "Mode B";
            }
            else if (r.Is4KLock())
            {
                c.Code = "4K_LOCK"; c.IsValidKnownMode = true; c.IsLockedHealthy = true; c.SensorFps = 4000;
                scanTag = "4K"; modeTag = "Mode B";
            }
            else if (r.Is2KAsync())
            {
                c.Code = "2K_ASYNC"; c.IsValidKnownMode = true; c.IsAsync = true; c.SensorFps = 2000;
                scanTag = "2K"; modeTag = "Mode C";
            }
            else if (r.Is2KLock())
            {
                c.Code = "2K_LOCK"; c.IsValidKnownMode = true; c.IsLockedHealthy = true; c.SensorFps = 2000;
                scanTag = "2K"; modeTag = "Mode C";
            }
            else if (r.Is1KAsync())
            {
                c.Code = "1K_ASYNC"; c.IsValidKnownMode = true; c.IsAsync = true; c.SensorFps = 1000;
                scanTag = "1K"; modeTag = "Mode D";
            }
            else if (r.Is1KLock())
            {
                c.Code = "1K_LOCK"; c.IsValidKnownMode = true; c.IsLockedHealthy = true; c.SensorFps = 1000;
                scanTag = "1K"; modeTag = "Mode D";
            }
            else if (r.IsModeELowPower())
            {
                c.Code = "1K_LP_MODE_E"; c.IsValidKnownMode = true; c.IsLockedHealthy = true; c.SensorFps = 1000;
                isModeE = true;
            }
            else
            {
                c.Code = "ANOMALY";
                c.Label = actualPollingHz > 0
                    ? string.Format(zh ? "{0} Hz + 异常/非标准寄存器态（{1}）" : "{0} Hz + Abnormal/Other ({1})", actualPollingHz, r.ToShortHex())
                    : string.Format(zh ? "异常/非标准寄存器态（{0}）" : "Abnormal/Other ({0})", r.ToShortHex());
                return c;
            }

            string hex = r.ToShortHex();
            if (isModeE)
            {
                c.Label = actualPollingHz > 0
                    ? string.Format(zh ? "{0} Hz + Mode E 低电/充电原厂帧同步（{1}）" : "{0} Hz + Mode E Low-Power/Charging Stock FS ({1})", actualPollingHz, hex)
                    : string.Format(zh ? "Mode E · 低电/充电原厂帧同步（{0}）" : "Mode E · Low-Power/Charging Stock FS ({0})", hex);
                return c;
            }

            if (actualPollingHz > 0)
            {
                string syncTxt = c.IsAsync
                    ? (zh ? "异步" : "Async")
                    : (zh ? "帧同步开" : "Frame Sync ON");
                c.Label = string.Format(
                    zh ? "{0} Hz + {1} 刷新率（{2} · {3}）" : "{0} Hz + {1} Refresh ({2} · {3})",
                    actualPollingHz, scanTag, syncTxt, hex);
            }
            else
            {
                string syncTxt = c.IsAsync
                    ? (zh ? "异步" : "Async")
                    : (zh ? "帧同步" : "Frame Sync");
                c.Label = string.Format(
                    zh ? "{0} {1}（{2} 传感器扫描 · {3}）" : "{0} {1} ({2} Scan · {3})",
                    scanTag, syncTxt, modeTag, hex);
            }
            return c;
        }

        /// <summary>
        /// 实时读取当前在线鼠标的 USB 回报率（同时返回运行态 selector=0 与持久态 selector=1，失败自动重试 1 次），
        /// 绝不静默回落 8000；若两者皆读取失败则返回 0。
        /// </summary>
        public int ReadLivePollingRateDetail(out int liveHz, out int profHz)
        {
            liveHz = 0;
            profHz = 0;
            byte[] o;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (liveHz <= 0 && MouseCmd(0, 0xC0, new byte[] { 0, 0 }, 2, out o))
                    liveHz = CodeToHz(o[1]);
                if (profHz <= 0 && MouseCmd(0, 0xC0, new byte[] { 1, 0 }, 2, out o))
                    profHz = CodeToHz(o[1]);
                if (liveHz > 0 && profHz > 0) break;
                if (attempt == 0) Thread.Sleep(30);
            }
            int eff = liveHz > 0 ? liveHz : profHz;
            ErrorReporter.Log("INFO", string.Format("ReadLivePollingRateDetail(PID=0x{0:X4}): live={1}Hz, profile={2}Hz -> eff={3}Hz",
                ActivePid, liveHz, profHz, eff));
            return eff;
        }

        /// <summary>
        /// 实时读取当前在线鼠标的 USB 回报率（优先运行态 selector=0，失败则回退持久态 selector=1；均失败返回 0）。
        /// </summary>
        public int ReadLivePollingRateHz()
        {
            int liveHz, profHz;
            return ReadLivePollingRateDetail(out liveHz, out profHz);
        }

        /// <summary>
        /// 统一帧同步关闭门禁（按固件版本与档位分级放行，供 UI 与 --selftest 共用）：
        /// - v1.13.00+ 新固件：1K / 2K / 4K / 8K / 16K 全五档自由开关帧同步；
        /// - v1.09.90~1.12.xx：仅允许 8K / 16K 关帧同步，锁住 1K/2K/4K；
        /// - v1.09.00 及更早旧固件：仅允许 8K 关帧同步，锁住 16K 异步与 1K/2K/4K 关帧同步。
        /// </summary>
        public static bool CanDisableFrameSync(int pollingHz, bool oc16k, bool hookActive, bool persistSupported, string fwVer, bool zh, out string rejectReason)
        {
            rejectReason = "";
            if (!hookActive || !persistSupported)
            {
                rejectReason = zh ? "需要刷入持久化 Livehook 固件（推荐 v1.13.00）后才可关闭帧同步。" : "Persistent Livehook firmware (v1.13.00) required to disable Frame Sync.";
                return false;
            }
            if (oc16k)
            {
                if (pollingHz != 8000)
                {
                    if (!IsAllRateAsyncFirmware(fwVer))
                {
                    rejectReason = zh ? "低回报率 + 16K 关帧同步需要 v1.13.00 固件。" : "Low polling + 16K with Frame Sync OFF requires FW v1.13.00.";
                    return false;
                }
                }
                if (!Is16KAsyncFirmware(fwVer))
                {
                    rejectReason = string.Format(zh
                        ? "当前旧固件 v{0} 不支持 16K 异步（旧版固件帧同步与 16K 互斥），请升级至 v1.13.00 固件解锁。"
                        : "Legacy FW v{0} does not support 16K Async (upgrade to v1.13.00).", fwVer);
                    return false;
                }
                return true;
            }
            if (pollingHz < 8000 && !IsAllRateAsyncFirmware(fwVer))
            {
                rejectReason = string.Format(zh
                    ? "当前旧固件 v{0} 仅支持 8K 关帧同步，1K/2K/4K 关帧同步需升级至 v1.13.00 固件。"
                    : "Legacy FW v{0} only supports Frame Sync OFF at 8K; upgrade to v1.13.00 for 1K/2K/4K async.", fwVer);
                return false;
            }
            return true;
        }

        /// <summary>
        /// 正式版 16K 异步开关门禁（纯函数，可供 --selftest 单测）：
        /// 仅在 8000 Hz + Livehook + 支持 16K 异步的新固件 (>= 1.09.90 / 1.13.00+) 下允许写入 flags &amp; 0x18 == 0x18。
        /// </summary>
        public static bool CanEnable16KAsync(int pollingHz, bool hookActive, bool persistSupported, string fwVer, bool zh, out string rejectReason)
        {
            return CanDisableFrameSync(pollingHz, true, hookActive, persistSupported, fwVer, zh, out rejectReason);
        }

        /// <summary>
        /// 判定板载 8B 持久槽中的 (pollingHz, fpsOverride, oc16k) 是否为用户主动选择的合法独立刷新率组合：
        /// - fpsOverride=0：与回报率同档（1K+1K / 2K+2K / 4K+4K / 8K+8K），或 8000 Hz + 16K（oc16k=1）；
        /// - fpsOverride=2：4K 刷新率（仅允许 pollingHz &lt;= 4000 且 oc16k=0）；
        /// - fpsOverride=3：8K 刷新率（允许 1K/2K/4K/8K 且 oc16k=0）；
        /// - fpsOverride=4：16K 刷新率（允许 1K/2K/4K/8K 且 oc16k=1）；
        /// - fpsOverride=1（v1.13.00 固件中为无操作旧值）或 &gt;4、8K 倒挂 4K、低回报率裸 oc16k 均视为非法残留。
        /// </summary>
        public static bool IsLegalPersistentFpsCombo(int pollingHz, byte fpsOverride, bool oc16k)
        {
            int hz = pollingHz > 0 ? pollingHz : 1000;
            if (fpsOverride == 0) return !(hz < 8000 && oc16k);
            if (fpsOverride == 2) return !oc16k && hz <= 4000;
            if (fpsOverride == 3) return !oc16k && hz <= 8000;
            if (fpsOverride == 4) return oc16k && hz <= 8000;
            return false;
        }

        /// <summary>
        /// 升级安全迁移判定（纯函数，可供 --selftest 单测）：
        /// 仅在板载 8B 持久槽存在非法/高危残留（如倒挂 fpsOverride、低回报率裸 oc16k、无操作 fpsOverride=1、fpsOverride=3 与 oc16k 冲突）时
        /// 计划「清空全 8B 持久槽 + 干净重写安全基线」；对于从 v1.09 升级至 v1.13 且本身合法的 16K / 异步 / 独立刷新率配置完整保留，绝不误洗！
        /// </summary>
        public static FirmwareMigrationPlan PlanFirmwareMigration(string lastSeenFw, string curFw, DeviceSnapshot snap, bool zh)
        {
            var plan = new FirmwareMigrationPlan();
            if (snap == null || !snap.Connected || !snap.HookActive || snap.Sensor == null || !snap.Sensor.PersistSupported)
                return plan;
            if (string.IsNullOrEmpty(curFw) || curFw == "-")
                return plan;

            bool verChanged = !string.IsNullOrEmpty(lastSeenFw) && FirmwareManager.CompareVersion(lastSeenFw, curFw) != 0;
            bool hasLegacyHazard = snap.Sensor.PersistActive &&
                !IsLegalPersistentFpsCombo(snap.PollingRateHz, snap.Sensor.PersistFpsOverride, snap.Sensor.PersistOc16K);

            if (!hasLegacyHazard)
                return plan;

            plan.NeedCleanAndRewrite = true;
            plan.Reason = verChanged
                ? string.Format(zh
                    ? "检测到固件版本变更（v{0} → v{1}）且板载持久槽存在不兼容旧残留，已自动清空并安全重写 8B 持久槽。"
                    : "Firmware version changed (v{0} -> v{1}) with incompatible legacy slot flags; cleared & cleanly rewrote 8B slot.", lastSeenFw, curFw)
                : (zh
                    ? "检测到板载 8B 持久槽存在历史旧版高危残留（独立 fpsOverride 或低回报率 16K 冲突标志），已自动清空并安全重写。"
                    : "Detected legacy hazardous flags in 8B persistent slot (conflicting fpsOverride or sub-8K 16K); cleared & cleanly rewrote.");

            if (snap.Sensor.PersistActive)
            {
                plan.DisableRest = (snap.Sensor.PersistFlags & 1) != 0;
                plan.AngleSnapping = (snap.Sensor.PersistFlags & 2) != 0;
                // flags bit2 直接写入 b05:44[6]：1=关闭 CPI 降档（原厂），0=开启 CPI 降档
                plan.CpiDownshift = (snap.Sensor.PersistFlags & 4) == 0;
                plan.Deadzone = (byte)(snap.Sensor.PersistDeadzone & 0x3F);
                plan.LandA = snap.Sensor.PersistLandA;
                plan.LandB = snap.Sensor.PersistLandB;
                // 若手感本身就是纯原厂基线且高危位已归零，直接保持清空态即可
                plan.RewriteToStockEmpty = (plan.DisableRest && !plan.AngleSnapping && !plan.CpiDownshift &&
                    plan.Deadzone == 0x28 && plan.LandA == 0x02 && plan.LandB == 0x20);
            }
            else
            {
                plan.RewriteToStockEmpty = true;
            }
            return plan;
        }

        /// <summary>
        /// 执行固件版本变更后的安全迁移：先清零全 8 字节持久槽，再按 plan 干净写回安全手感基线（fpsOverride=0, oc16k=0, frameSyncOff=0）。
        /// </summary>
        public bool ExecuteFirmwareMigration(FirmwareMigrationPlan plan)
        {
            if (plan == null || !plan.NeedCleanAndRewrite) return true;
            if (!ClearPersistentSensor()) return false;
            if (plan.RewriteToStockEmpty) return true;
            return WritePersistentSensor(plan.DisableRest, plan.AngleSnapping, plan.CpiDownshift, plan.Deadzone, plan.LandA, plan.LandB, false, false, 0);
        }

        /// <summary>
        /// 16K 异步专用持久化写入（独立于默认互斥的 WritePersistentSensor）：
        /// 允许同时写入 flags bit4 (frameSyncOff=1) 与 bit3 (oc16k=1) 即 0x18 到板载 8B 持久槽，并经 op=4 读回核对。
        /// </summary>
        public bool WritePersistentSensor16KAsync(bool disableRest, bool angleSnap, bool downshift, byte deadzone, byte landA, byte landB, byte fpsOverride)
        {
            if (fpsOverride > 4) fpsOverride = 0;
            // flags bit2 (0x04) 直接写入 b05:44[6]：1=关闭 CPI 降档(0x44)，0=开启 CPI 降档(0x04)
            byte flags = (byte)((disableRest ? 1 : 0) | (angleSnap ? 2 : 0) | (!downshift ? 4 : 0) | 0x18);
            byte dz = (byte)(deadzone & 0x3F);
            byte[] o; int st;
            if (!Exchange(MOUSE_TX, 11, 0x86, new byte[] { 3, flags, dz, landA, landB, fpsOverride }, 6, out o, out st))
                return false;
            Thread.Sleep(60);
            bool act; byte rf, rdz, rla, rlb, rfps;
            return ReadPersistentSensor(out act, out rf, out rdz, out rla, out rlb, out rfps) &&
                   act && rf == flags && rdz == dz && rla == landA && rlb == landB;
        }

        /// <summary>
        /// 通过 op=2 真实 SPI 读取 5 个核心帧同步/锁相寄存器（b24:40 / b24:41 / b24:46 / b6:57 / b6:53）。
        /// </summary>
        public bool ReadLiveLockRegs(out LiveLockRegs regs)
        {
            regs = new LiveLockRegs();
            byte b40, b41, b46, b657, b653;
            if (!SpiRead(24, 0x40, out b40) ||
                !SpiRead(24, 0x41, out b41) ||
                !SpiRead(24, 0x46, out b46) ||
                !SpiRead(6, 0x57, out b657) ||
                !SpiRead(6, 0x53, out b653))
            {
                return false;
            }
            regs.Valid = true;
            regs.B24_40 = b40;
            regs.B24_41 = b41;
            regs.B24_46 = b46;
            regs.B6_57 = b657;
            regs.B6_53 = b653;
            return true;
        }

        public bool WritePersistentSensor(bool disableRest, bool angleSnap, bool downshift, byte deadzone, byte landA, byte landB)
        {
            return WritePersistentSensor(disableRest, angleSnap, downshift, deadzone, landA, landB, false, false);
        }

        public bool WritePersistentSensor(bool disableRest, bool angleSnap, bool downshift, byte deadzone, byte landA, byte landB, bool oc16k, bool frameSyncOff)
        {
            return WritePersistentSensor(disableRest, angleSnap, downshift, deadzone, landA, landB, oc16k, frameSyncOff, 0);
        }

        public bool WritePersistentSensor(bool disableRest, bool angleSnap, bool downshift, byte deadzone, byte landA, byte landB, bool oc16k, bool frameSyncOff, byte fpsOverride)
        {
            // 帧同步关闭（自由异步）与 16K 锁相互斥
            if (frameSyncOff) oc16k = false;
            if (fpsOverride > 4) fpsOverride = 0;
            // flags bit2 (0x04) 直接写入 b05:44[6]：1=关闭 CPI 降档(0x44)，0=开启 CPI 降档(0x04)
            byte flags = (byte)((disableRest ? 1 : 0) | (angleSnap ? 2 : 0) | (!downshift ? 4 : 0) | (oc16k ? 8 : 0) | (frameSyncOff ? 16 : 0));
            byte[] o; int st;
            if (!Exchange(MOUSE_TX, 11, 0x86, new byte[] { 3, flags, (byte)(deadzone & 0x3F), landA, landB, fpsOverride }, 6, out o, out st))
                return false;
            Thread.Sleep(60);
            bool act; byte rf, rdz, rla, rlb, rfps;
            return ReadPersistentSensor(out act, out rf, out rdz, out rla, out rlb, out rfps) &&
                   act && rf == flags && rdz == (byte)(deadzone & 0x3F) && rla == landA && rlb == landB;
        }

        public static int FpsModeToHz(byte fpsMode)
        {
            switch (fpsMode)
            {
                case 1: return 2000;
                case 2: return 4000;
                case 3: return 8000;
                case 4: return 16000;
                default: return 0; // 同档默认（不覆写）
            }
        }

        /// <summary>
        /// 返回指定 USB 回报率下的原生同档传感器刷新率：无线模式等于当前 USB 回报率，有线模式原厂固定 Mode A 8000 Hz。
        /// </summary>
        public static int DefaultScanHzForPolling(int usbHz, bool isWired)
        {
            if (isWired) return 8000;
            if (usbHz >= 8000) return 8000;
            if (usbHz >= 4000) return 4000;
            if (usbHz >= 2000) return 2000;
            return 1000;
        }

        // 照搬 v1.09 独立传感器帧率防呆 + 严格对齐 v1.13.00 固件 dispatch_sensor_mode 实证能力：
        // 1) 传感器刷新率严禁低于当前 USB 回报率（如 4K 下禁 2K、8K 下禁 2K/4K）；
        // 2) 固件中 fpsOverride=1 为无操作（1K 下仍进 Mode D 1K），因此仅 2000 Hz 无线原生 Mode C 对应 2K；
        // 3) fpsOverride=2(4K) 支持无线 1K/2K/4K；fpsOverride=3(8K) 与 fpsOverride=4(16K) 支持全四档 1K/2K/4K/8K。
        public static bool IsIndependentFpsAllowed(int pollingRateHz, byte fpsMode)
        {
            int hz = pollingRateHz > 0 ? pollingRateHz : 1000;
            if (fpsMode == 0) return true;
            if (fpsMode > 4) return false;
            int targetFps = FpsModeToHz(fpsMode);
            if (targetFps < hz) return false;
            // v1.13.00 固件 dispatch_sensor_mode 未实现 1K -> Mode C(2K) 重定向（fpsOverride=1 为 No-Op）
            if (fpsMode == 1 && hz != 2000) return false;
            return true;
        }

        /// <summary>
        /// 性能页第二行「传感器刷新率（具体档位：1000 / 2000 / 4000 / 8000 / 16000）」统一防呆与固件能力判定（供 UI 置灰、点击拦截、切回报率自动改档、应用兜底与 --selftest 共用）。
        /// </summary>
        public static bool IsSensorRefreshAllowed(int usbHz, int targetScanHz, bool isWired, bool hookActive, bool persistSupported, string fwVer, bool zh, out string reason)
        {
            reason = "";
            int hz = usbHz > 0 ? usbHz : 1000;
            int nativeHz = DefaultScanHzForPolling(hz, isWired);
            if (targetScanHz != 1000 && targetScanHz != 2000 && targetScanHz != 4000 && targetScanHz != 8000 && targetScanHz != 16000)
            {
                reason = zh ? "未知传感器刷新率档位。" : "Unknown sensor refresh tier.";
                return false;
            }
            // 防呆铁律（照搬 v1.09）：传感器刷新率不能低于当前 USB 回报率
            if (targetScanHz < hz)
            {
                reason = string.Format(
                    zh ? "防呆限制：传感器刷新率 ({0}K) 不能低于当前回报率 ({1} Hz)。"
                       : "Guard: Sensor refresh ({0}K) cannot be lower than polling rate ({1} Hz).",
                    targetScanHz / 1000, hz);
                return false;
            }
            // 有线模式原厂固定运行 Mode A (8K)，固件 dispatch_sensor_mode 对 r0==0 严禁降频到 1K/2K/4K
            if (isWired && targetScanHz < 8000)
            {
                reason = string.Format(
                    zh ? "有线模式下固件固定运行 Mode A (≥8K)，不支持降至 {0}K；请选择 8K 或 16K。"
                       : "USB wired mode always runs Mode A (>=8K) in firmware and cannot drop to {0}K; pick 8K or 16K.",
                    targetScanHz / 1000);
                return false;
            }
            // 原厂/旧固件（未刷持久化 Livehook）仅允许原生同档，不能选更高刷新率
            if (targetScanHz != nativeHz && (!hookActive || !persistSupported || !IsPersistV7(fwVer)))
            {
                reason = zh
                    ? "需要刷入持久化 Livehook 固件（v1.07.00+，推荐 v1.13.00）后才可独立选择高于回报率的传感器刷新率。"
                    : "Persistent Livehook firmware (v1.07.00+, v1.13.00 recommended) is required to select higher sensor refresh.";
                return false;
            }
            // v1.13.00 固件实证：dispatch_sensor_mode 未实现 1K -> Mode C(2K) 重定向（1K 下写 fpsOverride=1 仍走 Mode D 1K）
            if (!isWired && hz == 1000 && targetScanHz == 2000)
            {
                reason = zh
                    ? "v1.13.00 固件未实现 1K→2K 重定向（1000 Hz 下写 fpsOverride=1 仍走 Mode D 1K）；请选 1K，或升选 4K / 8K / 16K。"
                    : "FW v1.13.00 does not redirect 1K to 2K (fpsOverride=1 stays 1K Mode D); select 1K, or choose 4K / 8K / 16K.";
                return false;
            }
            return true;
        }

        /// <summary>
        /// 将 (usbHz, targetScanHz, isWired) 精确映射为写入板载 8B 持久槽的 (fpsOverride, oc16k)。
        /// 统一规则：
        /// - 选到与当前回报率同档（1000+1K / 2000+2K / 4000+4K / 8000+8K）或有线 8K -> 统一写 fpsOverride=0, oc16k=false（不写 2/3）；
        /// - 无线 1000/2000 + 4K -> fpsOverride=2, oc16k=false；
        /// - 无线 1000/2000/4000 + 8K -> fpsOverride=3, oc16k=false；
        /// - 1000/2000/4000 + 16K -> fpsOverride=4, oc16k=true；
        /// - 8000 + 16K -> fpsOverride=0, oc16k=true。
        /// </summary>
        public static void ResolveSensorWriteParams(int usbHz, int targetScanHz, bool isWired, out byte fpsOverride, out bool oc16k)
        {
            int hz = usbHz > 0 ? usbHz : 1000;
            int nativeHz = DefaultScanHzForPolling(hz, isWired);
            if (targetScanHz == 16000)
            {
                fpsOverride = (hz < 8000) ? (byte)4 : (byte)0;
                oc16k = true;
                return;
            }
            // 同档统一写 fpsOverride=0（包含 1000+1K / 2000+2K / 4000+4K / 8000+8K 以及有线任意回报率+8K）
            if (targetScanHz == nativeHz || targetScanHz <= hz)
            {
                fpsOverride = 0;
                oc16k = false;
                return;
            }
            if (targetScanHz == 8000)
            {
                fpsOverride = 3;
                oc16k = false;
                return;
            }
            if (targetScanHz == 4000)
            {
                fpsOverride = 2;
                oc16k = false;
                return;
            }
            fpsOverride = 0;
            oc16k = false;
        }

        // 独立设置传感器内部帧率 (v1.07.00+): 0=同档默认, 1=2000, 2=4000, 3=8000, 4=16000 FPS
        public bool ApplySensorFpsOverride(DeviceSnapshot snap, byte fpsMode, bool zh, out string detail)
        {
            detail = "";
            if (fpsMode > 4) fpsMode = 0;
            var cur = snap.Sensor;
            int curHz = snap.PollingRateHz > 0 ? snap.PollingRateHz : 1000;
            bool isWired = (snap.Pid == 0x00E5);
            int targetScanHz = (fpsMode == 0) ? DefaultScanHzForPolling(curHz, isWired) : FpsModeToHz(fpsMode);
            string rej;
            if (!IsSensorRefreshAllowed(curHz, targetScanHz, isWired, snap.HookActive, cur != null && cur.PersistSupported, snap.FirmwareVersion, zh, out rej))
            {
                detail = rej;
                return false;
            }
            bool disRest = cur.Valid ? cur.DisableRest : true;
            bool angSnap = cur.Valid && cur.AngleSnapping == 1;
            bool downsh  = cur.Valid && cur.CpiDownshift;
            byte dz      = cur.Valid ? (byte)cur.DeadzoneRaw : (byte)0x00;
            byte landA   = cur.Valid ? cur.Reg12_4D : (byte)0x02;
            byte landB   = cur.Valid ? cur.Reg24_54 : (byte)0x02;
            byte writeOv;
            bool oc16k;
            ResolveSensorWriteParams(curHz, targetScanHz, isWired, out writeOv, out oc16k);
            bool fsOff = cur.PersistFrameSyncOff;
            if (fsOff)
            {
                string fsRej;
                if (!CanDisableFrameSync(curHz, oc16k, snap.HookActive, cur.PersistSupported, snap.FirmwareVersion, zh, out fsRej))
                    fsOff = false;
            }

            bool ok = (oc16k && fsOff && Is16KAsyncFirmware(snap.FirmwareVersion))
                ? WritePersistentSensor16KAsync(disRest, angSnap, downsh, dz, landA, landB, writeOv)
                : WritePersistentSensor(disRest, angSnap, downsh, dz, landA, landB, oc16k, fsOff, writeOv);
            if (!ok)
            {
                detail = zh ? "写入板载 Flash 失败" : "Failed to write Flash";
                return false;
            }

            bool liveOk; string liveNote;
            EnsureLiveSensorState(curHz, targetScanHz, fsOff, isWired, zh, out liveOk, out liveNote);
            string scanLabel = (targetScanHz / 1000) + "K";
            detail = liveOk
                ? string.Format(zh ? "已实时生效并写入板载：{0} Hz + {1} 刷新率（真实 SPI 已核验）" : "Live & saved to Flash: {0} Hz + {1} refresh (SPI verified)", curHz, scanLabel)
                : string.Format(zh ? "已写入板载：{0} Hz + {1} 刷新率；{2}" : "Saved to Flash: {0} Hz + {1} refresh; {2}", curHz, scanLabel, liveNote);
            return ok;
        }

        /// <summary>
        /// 按目标 (usbHz, targetScanHz, isWired, wantFsOff) 计算期望的 5 字节真实 SPI 寄存器态（供实时生效核验与 --selftest 共用）。
        /// </summary>
        public static LiveLockRegs BuildExpectedLiveLockRegs(int usbHz, int targetScanHz, bool isWired, bool wantFsOff)
        {
            int hz = usbHz > 0 ? usbHz : 1000;
            int effScan = targetScanHz > 0 ? targetScanHz : DefaultScanHzForPolling(hz, isWired);
            if (isWired && effScan < 8000) effScan = 8000;
            if (effScan < hz) effScan = hz;
            var r = new LiveLockRegs { Valid = true };
            if (effScan >= 16000)
            {
                r.B24_40 = wantFsOff ? (byte)0x00 : (byte)0x41;
                r.B24_41 = 0x10;
                r.B24_46 = wantFsOff ? (byte)0x00 : (byte)0x80;
                r.B6_57  = 0x64;
                r.B6_53  = wantFsOff ? (byte)0x01 : (byte)0x02;
            }
            else if (effScan >= 8000)
            {
                r.B24_40 = wantFsOff ? (byte)0x00 : (byte)0x41;
                r.B24_41 = 0x11;
                r.B24_46 = wantFsOff ? (byte)0x00 : (byte)0x80;
                r.B6_57  = 0x64;
                r.B6_53  = wantFsOff ? (byte)0x01 : (byte)0x02;
            }
            else if (effScan >= 4000)
            {
                r.B24_40 = wantFsOff ? (byte)0x00 : (byte)0x41;
                r.B24_41 = 0x12;
                r.B24_46 = 0x00;
                r.B6_57  = 0x32;
                r.B6_53  = wantFsOff ? (byte)0x01 : (byte)0x02;
            }
            else if (effScan >= 2000)
            {
                r.B24_40 = wantFsOff ? (byte)0x00 : (byte)0x41;
                r.B24_41 = 0x13;
                r.B24_46 = 0x00;
                r.B6_57  = 0x19;
                r.B6_53  = wantFsOff ? (byte)0x01 : (byte)0x02;
            }
            else
            {
                r.B24_40 = wantFsOff ? (byte)0x00 : (byte)0x41;
                r.B24_41 = 0x14;
                r.B24_46 = 0x00;
                r.B6_57  = 0x19;
                r.B6_53  = wantFsOff ? (byte)0x01 : (byte)0x02;
            }
            return r;
        }

        static bool LiveRegsEqual(LiveLockRegs a, LiveLockRegs b)
        {
            return a != null && b != null && a.Valid && b.Valid &&
                   a.B24_40 == b.B24_40 && a.B24_41 == b.B24_41 &&
                   a.B24_46 == b.B24_46 && a.B6_57 == b.B6_57 && a.B6_53 == b.B6_53;
        }

        bool ApplyDirectAsyncRegs(byte targetB24_41)
        {
            bool ok = true;
            ok &= SpiWriteVerified(24, 0x40, 0x00);
            ok &= SpiWriteVerified(24, 0x41, targetB24_41);
            ok &= SpiWriteVerified(24, 0x46, 0x00);
            ok &= SpiWrite(7, 0x40, 0x41);
            ok &= SpiWriteVerified(6, 0x53, 0x01);
            ok &= SpiWrite(7, 0x40, 0x40);
            return ok;
        }

        /// <summary>
        /// 统一实时生效闭环（需先写完 8B 持久槽与目标 USB 回报率）：
        /// 1) 读回真实 op=2 5B 寄存器，若已一致直接放行；
        /// 2) 同 Mode 下 8K↔16K 锁相、任何锁相→异步（含 16K 锁相→16K/8K 异步）、8K↔16K 异步直接走零扰动 SPI 写入并读回验证；
        /// 3) 无线模式下若需跨 Mode（如 1K/2K/4K→8K/16K 超采，或异步→恢复锁相），触发一次邻近轮询率重分发并强制用 op=2 5B 验真；
        /// 4) 绝不虚报生效：仅当真实 op=2 5B 寄存器完全匹配期望态才返回 liveVerified=true，否则明确提示拔线/断电重启。
        /// </summary>
        public bool EnsureLiveSensorState(int targetUsbHz, int targetScanHz, bool wantFsOff, bool isWired, bool zh, out bool liveVerified, out string liveNote)
        {
            liveVerified = false;
            liveNote = "";
            int usbHz = targetUsbHz > 0 ? targetUsbHz : 1000;
            LiveLockRegs exp = BuildExpectedLiveLockRegs(usbHz, targetScanHz, isWired, wantFsOff);

            LiveLockRegs cur;
            if (!ReadLiveLockRegs(out cur) || !cur.Valid)
            {
                liveNote = zh ? "读取实时寄存器失败，请唤醒鼠标或断电 5 秒重启生效" : "Failed reading live registers; wake mouse or power-cycle OFF 5+s";
                return false;
            }
            if (LiveRegsEqual(cur, exp))
            {
                liveVerified = true;
                ErrorReporter.Log("INFO", "EnsureLiveSensorState: already matched " + cur.ToShortHex());
                return true;
            }

            // 快速通道 A：同在 Mode A 锁相态下切换 8K <-> 16K（零切档、零相位扰动）
            if (!wantFsOff && exp.B6_57 == 0x64 && cur.B24_40 == 0x41 && cur.B24_46 == 0x80 && cur.B6_57 == 0x64 && cur.B6_53 == 0x02)
            {
                SpiWriteVerified(24, 0x41, exp.B24_41);
                if (ReadLiveLockRegs(out cur) && LiveRegsEqual(cur, exp))
                {
                    liveVerified = true;
                    ErrorReporter.Log("INFO", "EnsureLiveSensorState: direct 8K/16K lock switch OK -> " + cur.ToShortHex());
                    return true;
                }
            }

            // 快速通道 B：目标为异步且当前 b6:57 已处于目标 Mode（完美绕过固件 v1.13.00 从 16K 锁相 0x10 切异步被跳过的门禁）
            bool sameBaseModeForAsync = (cur.B6_57 == exp.B6_57) && (exp.B6_57 != 0x19 || cur.B24_41 == exp.B24_41);
            if (wantFsOff && sameBaseModeForAsync)
            {
                if (cur.B24_40 == 0x00 && cur.B24_46 == 0x00 && cur.B6_53 == 0x01)
                    SpiWriteVerified(24, 0x41, exp.B24_41);
                else
                    ApplyDirectAsyncRegs(exp.B24_41);

                if (ReadLiveLockRegs(out cur) && LiveRegsEqual(cur, exp))
                {
                    liveVerified = true;
                    ErrorReporter.Log("INFO", "EnsureLiveSensorState: direct async switch OK -> " + cur.ToShortHex());
                    return true;
                }
            }

            // 无线通道 C：需要跨 Mode 重分发（如低回报率升 4K/8K/16K 刷新率，或异步切回锁相）-> 无线邻近档触发 MCU 重走 dispatch_sensor_mode + apply_persistent_cfg
            if (!isWired)
            {
                int tmpHz = (usbHz == 8000) ? 4000 : ((usbHz == 4000) ? 2000 : ((usbHz == 2000) ? 1000 : 2000));
                ErrorReporter.Log("INFO", string.Format("EnsureLiveSensorState: wireless mode re-dispatch {0}->{1}->{0}Hz (cur={2}, exp={3})",
                    usbHz, tmpHz, cur.ToShortHex(), exp.ToShortHex()));
                SetPollingRate(tmpHz);
                Thread.Sleep(180);
                SetPollingRate(usbHz);
                Thread.Sleep(240);

                if (ReadLiveLockRegs(out cur) && cur.Valid)
                {
                    if (LiveRegsEqual(cur, exp))
                    {
                        liveVerified = true;
                        ErrorReporter.Log("INFO", "EnsureLiveSensorState: wireless re-dispatch verified OK -> " + cur.ToShortHex());
                        return true;
                    }
                    // 兜底补写：若重分发已切入目标 Mode 的锁相/异步态仅差最终 b24:41 或异步序列，再做一次精准对齐
                    if (!wantFsOff && exp.B6_57 == 0x64 && cur.B24_40 == 0x41 && cur.B24_46 == 0x80 && cur.B6_57 == 0x64 && cur.B6_53 == 0x02)
                    {
                        SpiWriteVerified(24, 0x41, exp.B24_41);
                    }
                    else if (wantFsOff && cur.B6_57 == exp.B6_57 && (exp.B6_57 != 0x19 || cur.B24_41 == exp.B24_41))
                    {
                        ApplyDirectAsyncRegs(exp.B24_41);
                    }
                    if (ReadLiveLockRegs(out cur) && LiveRegsEqual(cur, exp))
                    {
                        liveVerified = true;
                        ErrorReporter.Log("INFO", "EnsureLiveSensorState: wireless re-dispatch + align OK -> " + cur.ToShortHex());
                        return true;
                    }
                }
            }

            ErrorReporter.Log("WARN", string.Format("EnsureLiveSensorState: pending power-cycle (wired={0}, cur={1}, exp={2})",
                isWired, cur != null ? cur.ToShortHex() : "N/A", exp.ToShortHex()));
            liveNote = isWired
                ? (zh ? "有线模式无法热恢复锁相/跨档，请拔插一次 USB 线（或断电 5 秒）立即生效" : "USB wired cannot hot-relock; replug USB cable (or power-cycle 5+s) to take effect")
                : (zh ? "实时寄存器尚未切入目标态，请将底部开关拨至 OFF 断电 5 秒重启生效" : "Live registers pending; power-cycle bottom switch OFF 5+s to take effect");
            return false;
        }

        public bool ClearPersistentSensor()
        {
            byte[] o; int st;
            if (!Exchange(MOUSE_TX, 11, 0x86, new byte[] { 3, 0xFF, 0, 0, 0 }, 5, out o, out st))
                return false;
            Thread.Sleep(60);
            bool act; byte rf, rdz, rla, rlb;
            return ReadPersistentSensor(out act, out rf, out rdz, out rla, out rlb) && !act;
        }

        public bool RestoreStock8kSensorBaseline(int curPollingHz = 8000)
        {
            // 若为 v1.06.00+，清除板载 Flash 持久化标志，恢复纯原厂基线寄存器
            bool dummyAct; byte a, b, c, d;
            if (ReadPersistentSensor(out dummyAct, out a, out b, out c, out d)) ClearPersistentSensor();
            bool isWired = (ActivePid == 0x00E5);
            int hz = curPollingHz > 0 ? curPollingHz : 8000;
            bool liveOk; string liveNote;
            EnsureLiveSensorState(hz, DefaultScanHzForPolling(hz, isWired), false, isWired, true, out liveOk, out liveNote);
            bool ok = true;
            if (hz >= 8000 || isWired) ok &= SpiWriteVerified(24, 0x41, 0x11);
            ok &= SpiModifyBits(0, 0x40, 0x80, 0x80); // DisableRest = ON
            ok &= SpiWriteVerified(0, 0x56, 0x00);    // AngleSnapping = OFF
            ok &= SpiModifyBits(5, 0x44, 0x40, 0x40); // b05:44[6]=1: 关闭 CPI 降档（原厂默认 0x44）
            ok &= SpiModifyBits(6, 0x6B, 0x3F, 0x28); // RestDeadzone = 0x28 (stock)
            ok &= WriteLandingSmoothing(0x02, 0x20);  // LandingSmooth = stock (02 / 20)
            return ok;
        }

        // 严格按原厂 Mode A–D 反汇编出处核验锁相状态：
        //   ModeA (8K, 0x08079DE8): b6:53=0x02(9E88), b6:57=0x64(9E9C), b24:46=0x80(9F50), b24:41=0x11(A044, 16K=0x10), b24:40=0x41(A04E)
        //   ModeB (4K, 0x0807A09C): b6:53=0x02(A13C), b6:57=0x32(A150), b24:46=0x00(A204), b24:41=0x12(A2E2), b24:40=0x41(A2EC)
        //   ModeC (2K, 0x0807A340): b6:53=0x02(A3E0), b6:57=0x19(A3F4), b24:46=0x00(A4A8), b24:41=0x13(A588), b24:40=0x41(A592)
        //   ModeD (1K, 0x0807A5E4): b6:53=0x02(A684), b6:57=0x19(A698), b24:46=0x00(A74C), b24:41=0x14(A82C), b24:40=0x41(A836)
        public static bool IsLockHealthy(int effectiveHz, byte b40, byte b41, byte b46, byte b657, byte b653)
        {
            if (b40 != 0x41 || b653 == 0x01) return false;
            if (effectiveHz >= 16000)
                return b41 == 0x10 && b46 == 0x80 && b657 == 0x64;
            if (effectiveHz >= 8000)
                return (b41 == 0x11 || b41 == 0x10) && b46 == 0x80 && b657 == 0x64;
            if (effectiveHz >= 4000)
                return b41 == 0x12 && b46 == 0x00 && b657 == 0x32;
            if (effectiveHz >= 2000)
                return b41 == 0x13 && b46 == 0x00 && b657 == 0x19;
            return b41 == 0x14 && b46 == 0x00;
        }

        // 纯只读锁相健康检查（3 参数向后兼容入口：期望档位 == 实际档位）
        public bool CheckLockHealthy(int targetHz, int expectedFps, out string note, bool zh = true)
        {
            return CheckLockHealthy(targetHz, expectedFps, expectedFps, out note, zh);
        }

        // 纯只读锁相健康检查：严格按「当前实际生效档位 actualActiveFps」判定 healthy，并在日志同时打印期望档位与实际档位。
        // 绝不在运行中切档重训，避免将锁相相位推入坏窗口；若异常或目标档位需重启生效，仅提示用户断电 5 秒以上重启后生效。
        public bool CheckLockHealthy(int targetHz, int desiredFps, int actualActiveFps, out string note, bool zh = true)
        {
            note = "";
            if (targetHz <= 0) targetHz = 8000;
            int effDesired = (desiredFps > 0) ? desiredFps : targetHz;
            int effActual = (actualActiveFps > 0) ? actualActiveFps : targetHz;

            byte b40, b41, b46, b657, b653;
            if (!SpiRead(24, 0x40, out b40) || !SpiRead(24, 0x41, out b41) || !SpiRead(24, 0x46, out b46) ||
                !SpiRead(6, 0x57, out b657) || !SpiRead(6, 0x53, out b653))
            {
                note = zh ? "读取锁相状态失败" : "Failed to read phase-lock registers";
                return false;
            }
            bool healthy = IsLockHealthy(effActual, b40, b41, b46, b657, b653);
            ErrorReporter.Log("INFO", string.Format(
                "LockCheck(hz={0}, desiredFps={1}, actualFps={2}): b24:40={3:X2} 41={4:X2} 46={5:X2} b6:57={6:X2} 53={7:X2} healthy={8}",
                targetHz, effDesired, effActual, b40, b41, b46, b657, b653, healthy));
            if (healthy)
            {
                if (effDesired != effActual)
                {
                    note = (ActivePid == 0x00E5)
                        ? string.Format(
                            zh ? "当前实际 {0} FPS 锁相正常，目标 {1} FPS 请拔线并断电 5 秒以上重启后生效"
                               : "Active {0} FPS lock healthy; unplug USB & power-cycle OFF 5+ seconds for {1} FPS",
                            effActual, effDesired)
                        : string.Format(
                            zh ? "当前实际 {0} FPS 锁相正常，目标 {1} FPS 请断电 5 秒以上重启后生效"
                               : "Active {0} FPS lock healthy; power-cycle OFF 5+ seconds for {1} FPS",
                            effActual, effDesired);
                }
                return true;
            }

            note = (ActivePid == 0x00E5)
                ? (zh ? "请拔掉 USB 线并将底部开关拨至 OFF 断电 5 秒以上重启后生效（恢复原厂最佳锁相）"
                      : "Unplug USB and power-cycle OFF for 5+ seconds to take effect (restore stock phase lock)")
                : (zh ? "请将底部电源开关拨至 OFF 断电 5 秒以上重启后生效（恢复原厂最佳锁相）"
                      : "Switch bottom power OFF for 5+ seconds and back ON to take effect (restore stock phase lock)");
            return false;
        }

        // 四档纯平滑+死区组合切换（与 USB 回报率、传感器 FPS、帧同步开关完全无关，绝不触碰频率与锁相！）
        // 四档均保持原厂 b05:44[6]=1 (0x44, 关闭低速 CPI 降档)
        // 0 = ① V4P 原厂柔稳 (死区40 + 平滑32 + 关降档)
        // 1 = ② V3P 经典均衡 (死区32 + 平滑2  + 关降档)
        // 2 = ③ 零死区微平滑 (死区0  + 平滑2  + 关降档)
        // 3 = ④ 零阻尼极限裸感 (死区0  + 平滑0  + 关降档)
        public bool ApplyQuickPreset(int presetIdx, bool persistSupported, out string detail, int curPollingHz = 8000)
        {
            detail = "";
            if (presetIdx < 0 || presetIdx > 3) { detail = "未知组合"; return false; }

            byte targetDz;
            byte landA, landB;
            bool downshift = false; // false = 关闭 CPI 降档 (b05:44[6]=1 -> 0x44, 雷蛇原厂默认)
            string desc;
            switch (presetIdx)
            {
                case 0:
                    targetDz = 0x28; landA = 0x02; landB = 0x20;
                    desc = "已切至 ① V4P 原厂柔稳组合（死区 40 · 平滑 32 · 不改回报率与帧率）";
                    break;
                case 1:
                    targetDz = 0x20; landA = 0x02; landB = 0x02;
                    desc = "已切至 ② V3P 经典均衡组合（死区 32 · 平滑 2 · 已存入板载）";
                    break;
                case 2:
                    targetDz = 0x00; landA = 0x02; landB = 0x02;
                    desc = "已切至 ③ 零死区微平滑组合（死区 0 · 平滑 2 · 已存入板载）";
                    break;
                default:
                    targetDz = 0x00; landA = 0x00; landB = 0x00;
                    desc = "已切至 ④ 零阻尼极限裸感组合（死区 0 · 平滑 0 · 已存入板载）";
                    break;
            }

            bool ok = true;
            if (persistSupported)
            {
                // 完整保留用户当前的直线修正、16K、帧同步开关和独立传感器 FPS 状态，仅更新死区/落地平滑/静置降档！
                bool pAct; byte pf, pdz, pla, plb, pfps;
                bool keepAngle = false, keepOc16k = false, keepFsOff = false;
                byte keepFps = 0;
                if (ReadPersistentSensor(out pAct, out pf, out pdz, out pla, out plb, out pfps) && pAct)
                {
                    keepAngle = (pf & 0x02) != 0;
                    keepOc16k = (pf & 0x08) != 0;
                    keepFsOff = (pf & 0x10) != 0;
                    keepFps   = pfps;
                }
                if (presetIdx == 0 && !keepAngle && !keepOc16k && !keepFsOff && keepFps == 0)
                {
                    // 所有附加项均为原厂默认时，直接清空持久化槽还原纯原厂状态并同步当前寄存器
                    ok &= ClearPersistentSensor();
                    ok &= SpiModifyBits(0, 0x40, 0x80, 0x80);
                    ok &= SpiWriteVerified(0, 0x56, 0x00);
                    ok &= SpiModifyBits(5, 0x44, 0x40, 0x40);
                    ok &= SpiModifyBits(6, 0x6B, 0x3F, 0x28);
                    ok &= WriteLandingSmoothing(0x02, 0x20);
                }
                else
                {
                    if (keepOc16k && keepFsOff)
                        ok &= WritePersistentSensor16KAsync(true, keepAngle, downshift, targetDz, landA, landB, keepFps);
                    else
                        ok &= WritePersistentSensor(true, keepAngle, downshift, targetDz, landA, landB, keepOc16k, keepFsOff, keepFps);
                }
            }
            else
            {
                ok &= SpiModifyBits(0, 0x40, 0x80, 0x80);
                ok &= SpiModifyBits(5, 0x44, 0x40, downshift ? (byte)0x00 : (byte)0x40);
                ok &= SpiModifyBits(6, 0x6B, 0x3F, targetDz);
                ok &= WriteLandingSmoothing(landA, landB);
            }
            detail = ok ? desc : "写入失败：当前设备未响应或已拔插切换连接，请等待自动刷新或点击右上角「刷新」";
            return ok;
        }

        /// <summary>
        /// 供 ViperBlackboxLab 与驱动共享的实时锁相/异步寄存器快照读回（直接复用 ReadLiveLockRegs + ClassifyLiveRegs）。
        /// </summary>
        public bool TryReadLockRegsSnapshot(out string formatted, out bool healthy, int targetHz = 0, int desiredFps = 0, int actualFps = 0)
        {
            formatted = "N/A (stock or unreadable)";
            healthy = false;
            try
            {
                LiveLockRegs regs;
                if (!ReadLiveLockRegs(out regs) || !regs.Valid) return false;
                var cls = ClassifyLiveRegs(regs, true);
                int hz = targetHz > 0 ? targetHz : 8000;
                int act = actualFps > 0 ? actualFps : hz;
                int des = desiredFps > 0 ? desiredFps : act;
                healthy = cls.IsAsync ? cls.IsValidKnownMode : IsLockHealthy(act, regs.B24_40, regs.B24_41, regs.B24_46, regs.B6_57, regs.B6_53);
                formatted = string.Format("b24:40={0:X2} 41={1:X2} 46={2:X2} b6:57={3:X2} 53={4:X2} [{5}]",
                    regs.B24_40, regs.B24_41, regs.B24_46, regs.B6_57, regs.B6_53, cls.Code);
                ErrorReporter.Log("INFO", string.Format(
                    "PostPowerCycleLockCheck(hz={0}, desiredFps={1}, actualFps={2}): {3} mode={4} healthy={5}",
                    hz, des, act, formatted, cls.Code, healthy));
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 轻量探测在线 Viper V4 Pro 鼠标本体固件版本（优先有线 00E5，再无线 00E6），供断电重连检测复用。
        /// </summary>
        public static bool TryProbeMouseFirmwareVersion(out ushort pid, out string fwVersion)
        {
            pid = 0;
            fwVersion = "";
            List<DeviceEntry> devs;
            try { devs = Discover(); }
            catch { return false; }
            if (devs == null || devs.Count == 0) return false;
            devs.Sort((a, b) => (a.Pid == 0x00E5 ? 0 : 1).CompareTo(b.Pid == 0x00E5 ? 0 : 1));
            for (int i = 0; i < devs.Count; i++)
            {
                using (var t = new ViperTransport())
                {
                    if (!t.Open(devs[i])) continue;
                    byte[] o;
                    if (t.MouseCmd(0, 0x81, new byte[4], 4, out o))
                    {
                        pid = devs[i].Pid;
                        fwVersion = string.Format("{0}.{1:D2}.{2:D2}", o[0], o[1], o[2]);
                        return true;
                    }
                }
            }
            return false;
        }

        // 独立切换帧同步与传感器刷新率（v1.13.00+ 全组合自由开关帧同步；保留合法 fpsOverride=2/3/4；写完即走实时生效+op=2验真）
        public bool ApplyFrameSyncAnd16K(SensorTelemetry cur, bool frameSyncOn, bool oc16k, bool isV7, bool zh, out string detail, int curPollingHz = 8000, bool supports16KAsync = false, byte fpsOverride = 0)
        {
            bool liveVerified;
            return ApplyFrameSyncAnd16K(cur, frameSyncOn, oc16k, isV7, zh, out detail, out liveVerified, curPollingHz, supports16KAsync, fpsOverride);
        }

        public bool ApplyFrameSyncAnd16K(SensorTelemetry cur, bool frameSyncOn, bool oc16k, bool isV7, bool zh, out string detail, out bool liveVerified, int curPollingHz = 8000, bool supports16KAsync = false, byte fpsOverride = 0)
        {
            detail = "";
            liveVerified = false;
            if (!frameSyncOn && !supports16KAsync) oc16k = false;
            int usbHz = curPollingHz > 0 ? curPollingHz : 8000;
            bool isWired = (ActivePid == 0x00E5);
            bool low16 = oc16k && usbHz < 8000 && fpsOverride == 4;
            if (usbHz < 8000 && !low16 && !isWired) oc16k = false;
            byte safeFpsOv = 0;
            if (low16) safeFpsOv = 4;
            else if (!oc16k && (fpsOverride == 2 || fpsOverride == 3) && IsIndependentFpsAllowed(usbHz, fpsOverride))
                safeFpsOv = fpsOverride;
            int targetScanHz = oc16k ? 16000 : (safeFpsOv > 0 ? FpsModeToHz(safeFpsOv) : DefaultScanHzForPolling(usbHz, isWired));
            int effectiveHz = Math.Max(usbHz, targetScanHz == 16000 ? 8000 : targetScanHz);
            string comboTag = string.Format(zh ? "{0} Hz + {1}K 刷新率" : "{0} Hz + {1}K refresh", usbHz, targetScanHz / 1000);

            bool ok = true;
            bool disRest = cur.Valid ? cur.DisableRest : true;
            bool angSnap = cur.Valid && cur.AngleSnapping == 1;
            bool downsh  = cur.Valid && cur.CpiDownshift;
            byte dz      = cur.Valid ? (byte)cur.DeadzoneRaw : (byte)0x00;
            byte landA   = cur.Valid ? cur.Reg12_4D : (byte)0x02;
            byte landB   = cur.Valid ? cur.Reg24_54 : (byte)0x02;

            if (frameSyncOn)
            {
                if (cur.PersistSupported)
                    ok &= WritePersistentSensor(disRest, angSnap, downsh, dz, landA, landB, oc16k, false, safeFpsOv);
                string liveNote;
                EnsureLiveSensorState(usbHz, targetScanHz, false, isWired, zh, out liveVerified, out liveNote);
                string tail = isV7 ? (zh ? "（已实时生效并写入板载）" : " (live & saved to Flash)")
                                   : (zh ? "（当前 v1.06 仅本次有效，刷入新版固件可重启保持）" : " (live only on v1.06; update FW to persist)");
                if (!liveVerified)
                    detail = string.Format(zh ? "{0}（帧同步开）已写入板载；{1}" : "{0} (Frame Sync ON) saved to Flash; {1}", comboTag, liveNote);
                else if (oc16k)
                    detail = string.Format(zh ? "帧同步已开 · {0} 已激活" : "Frame Sync ON · {0} Active", comboTag) + tail;
                else
                    detail = string.Format(zh ? "帧同步已开启（{0} 锁相）" : "Frame Sync ON ({0} Lock)", comboTag) + tail;
            }
            else if (oc16k && supports16KAsync)
            {
                if (cur.PersistSupported)
                    ok &= WritePersistentSensor16KAsync(disRest, angSnap, downsh, dz, landA, landB, safeFpsOv);
                else
                    ok = false;
                if (ok)
                {
                    string liveNote;
                    EnsureLiveSensorState(usbHz, targetScanHz, true, isWired, zh, out liveVerified, out liveNote);
                    detail = liveVerified
                        ? string.Format(zh ? "{0}（16K 异步）已实时生效并写入板载（真实 SPI 已核验）！" : "{0} (16K Async) is LIVE & saved to Flash (SPI verified)!", comboTag)
                        : string.Format(zh ? "{0}（16K 异步）已写入板载；{1}" : "{0} (16K Async) saved to Flash; {1}", comboTag, liveNote);
                }
                else
                {
                    detail = zh ? "写入 16K 异步持久槽失败，请唤醒鼠标后重试。" : "Failed writing 16K Async persistent slot.";
                }
            }
            else
            {
                if (cur.PersistSupported)
                {
                    ok &= WritePersistentSensor(disRest, angSnap, downsh, dz, landA, landB, false, true, safeFpsOv);
                }
                else if (effectiveHz >= 8000)
                {
                    ok &= ApplyDirectAsyncRegs(0x11);
                }
                string liveNote = "";
                if (ok) EnsureLiveSensorState(usbHz, targetScanHz, true, isWired, zh, out liveVerified, out liveNote);
                string tail = isV7
                    ? (liveVerified ? (zh ? "（已实时生效并写入板载）" : " (live & saved to Flash)")
                                    : (zh ? "（已写入板载；" + liveNote + "）" : " (saved to Flash; " + liveNote + ")"))
                    : (zh ? "（当前 v1.06 仅本次有效，刷入新版固件可重启保持）" : " (live only on v1.06; update FW to persist)");
                detail = string.Format(zh ? "帧同步已关闭（{0} 异步）" : "Frame Sync OFF ({0} Async)", comboTag) + tail;
            }
            return ok;
        }

        // 按目标快照差量还原全部配置（供全局 Undo / Redo 使用）
        public bool ApplySnapshotDiff(DeviceSnapshot cur, DeviceSnapshot target, out string summary)
        {
            var ops = new List<string>();
            bool allOk = true;
            if (target.PollingRateHz > 0 && target.PollingRateHz != cur.PollingRateHz)
            {
                bool ok = SetPollingRate(target.PollingRateHz);
                allOk &= ok; ops.Add("轮询率:" + target.PollingRateHz + "Hz");
            }
            bool dpiDiff = target.ActiveStage != cur.ActiveStage || target.Stages.Count != cur.Stages.Count;
            if (!dpiDiff)
                for (int i = 0; i < target.Stages.Count; i++)
                    if (target.Stages[i].X != cur.Stages[i].X || target.Stages[i].Y != cur.Stages[i].Y) dpiDiff = true;
            if (dpiDiff && target.Stages.Count > 0)
            {
                bool ok = SetDpiStages(target.Stages, target.ActiveStage);
                allOk &= ok; ops.Add("DPI");
            }
            if (target.LodAsymmetric != cur.LodAsymmetric || target.LodPreset != cur.LodPreset ||
                target.LodLift != cur.LodLift || target.LodLand != cur.LodLand)
            {
                bool ok = SetLod(target.LodAsymmetric, target.LodPreset, target.LodLift, target.LodLand);
                allOk &= ok; ops.Add("LOD");
            }
            if (target.SleepSeconds != cur.SleepSeconds)
            {
                bool ok = SetSleep(target.SleepSeconds);
                allOk &= ok; ops.Add("休眠");
            }
            if (target.LowBatteryPercent != cur.LowBatteryPercent)
            {
                bool ok = SetLowBattery(target.LowBatteryPercent);
                allOk &= ok; ops.Add("低电");
            }
            if (cur.HasDongleLeds && target.HasDongleLeds &&
                (target.DongleLeds[0] != cur.DongleLeds[0] || target.DongleLeds[1] != cur.DongleLeds[1] || target.DongleLeds[2] != cur.DongleLeds[2]))
            {
                bool ok = SetDongleLeds(target.DongleLeds[0], target.DongleLeds[1], target.DongleLeds[2]);
                allOk &= ok; ops.Add("LED");
            }
            if (target.RotationAngle != cur.RotationAngle)
            {
                bool ok = SetRotationAngle(target.RotationAngle);
                allOk &= ok; ops.Add("角度");
            }
            if (target.DynEnabled != cur.DynEnabled || target.DynMode != cur.DynMode || target.DynThreshold != cur.DynThreshold)
            {
                bool ok = SetDynSensitivity(target.DynEnabled, target.DynMode, target.DynThreshold);
                allOk &= ok; ops.Add("动态灵敏度");
            }
            if (target.CustomCurveValid)
            {
                bool curveDiff = !cur.CustomCurveValid;
                if (!curveDiff)
                    for (int i = 0; i < CURVE_POINTS; i++)
                        if (Math.Abs(target.CustomCurve[i] - cur.CustomCurve[i]) > 0.005f) { curveDiff = true; break; }
                if (curveDiff)
                {
                    bool ok = WriteCustomCurve(target.CustomCurve);
                    allOk &= ok; ops.Add("曲线");
                }
            }
            if (cur.HookActive && cur.Sensor.Valid && target.Sensor.Valid)
            {
                var cs = cur.Sensor; var ts = target.Sensor;
                bool syncDiff = cs.Reg24_40 != ts.Reg24_40 || cs.Reg24_41 != ts.Reg24_41 || cs.Reg24_46 != ts.Reg24_46 || cs.Reg6_53 != ts.Reg6_53;
                bool sensDiff = cs.DisableRest != ts.DisableRest || cs.AngleSnapping != ts.AngleSnapping ||
                                cs.CpiDownshift != ts.CpiDownshift || cs.DeadzoneRaw != ts.DeadzoneRaw ||
                                cs.Reg12_4D != ts.Reg12_4D || cs.Reg24_54 != ts.Reg24_54 ||
                                cs.PersistActive != ts.PersistActive || cs.PersistFpsOverride != ts.PersistFpsOverride || syncDiff;
                if (sensDiff)
                {
                    bool ok = true;
                    if (cs.PersistSupported)
                    {
                        if (!ts.PersistActive)
                        {
                            ok &= ClearPersistentSensor();
                        }
                        else
                        {
                            if (ts.Persist16KAsync || ts.Is16KAsyncActive)
                                ok &= WritePersistentSensor16KAsync(ts.DisableRest, ts.AngleSnapping == 1, ts.CpiDownshift,
                                    (byte)ts.DeadzoneRaw, ts.Reg12_4D, ts.Reg24_54, ts.PersistFpsOverride);
                            else
                                ok &= WritePersistentSensor(ts.DisableRest, ts.AngleSnapping == 1, ts.CpiDownshift,
                                    (byte)ts.DeadzoneRaw, ts.Reg12_4D, ts.Reg24_54, ts.Is16KActive, !ts.FrameSyncEnabled, ts.PersistFpsOverride);
                        }
                    }
                    if (!cs.PersistSupported || !ts.PersistActive)
                    {
                        ok &= SpiModifyBits(0, 0x40, 0x80, ts.DisableRest ? (byte)0x80 : (byte)0x00);
                        ok &= SpiWriteVerified(0, 0x56, ts.AngleSnapping == 1 ? (byte)0x0D : (byte)0x00);
                        ok &= SpiModifyBits(5, 0x44, 0x40, ts.CpiDownshift ? (byte)0x00 : (byte)0x40);
                        ok &= SpiModifyBits(6, 0x6B, 0x3F, (byte)ts.DeadzoneRaw);
                        ok &= WriteLandingSmoothing(ts.Reg12_4D, ts.Reg24_54);
                    }
                    if (ts.Reg24_40 == 0x00 && ts.Reg24_46 == 0x00)
                    {
                        ok &= SpiWriteVerified(24, 0x40, 0x00);
                        ok &= SpiWriteVerified(24, 0x41, ts.Reg24_41);
                        ok &= SpiWriteVerified(24, 0x46, 0x00);
                        ok &= SpiWrite(7, 0x40, 0x41);
                        ok &= SpiWriteVerified(6, 0x53, ts.Reg6_53);
                        ok &= SpiWrite(7, 0x40, 0x40);
                    }
                    else if (ts.Reg24_41 == 0x10 || ts.Reg24_41 == 0x11)
                    {
                        ok &= SpiWriteVerified(24, 0x41, ts.Reg24_41);
                    }
                    allOk &= ok; ops.Add("高级传感器/帧同步");
                }
            }
            summary = ops.Count > 0 ? string.Join("、", ops) : "无变更";
            return allOk;
        }

        public DeviceSnapshot ReadFullSnapshot()
        {
            var snap = new DeviceSnapshot { Pid = ActivePid };
            byte[] o;
            if (!MouseCmd(0, 0x87, new byte[4], 4, out o))
            {
                // 无线接收器侧可能在线但鼠标休眠，尝试读接收器版本和 LED
                if (ActivePid == 0x00E6)
                {
                    if (ReceiverCmd(0, 0x87, new byte[4], 4, out o))
                        snap.DongleVersion = string.Format("{0}.{1:D2}.{2:D2}", o[0], o[1], o[2]);
                    if (ReceiverCmd(7, 0x95, new byte[3], 3, out o))
                    {
                        snap.HasDongleLeds = true;
                        byte l1, l2, l3;
                        MapWireLedsToLogical(o[0], o[1], o[2], out l1, out l2, out l3);
                        snap.DongleLeds[0] = l1; snap.DongleLeds[1] = l2; snap.DongleLeds[2] = l3;
                    }
                }
                return snap;
            }

            snap.Connected = true;
            snap.FirmwareVersion = string.Format("{0}.{1:D2}.{2:D2}", o[0], o[1], o[2]);
            snap.DeviceFingerprint = ReadDeviceFingerprint();

            if (ActivePid == 0x00E6)
            {
                if (ReceiverCmd(0, 0x87, new byte[4], 4, out o))
                    snap.DongleVersion = string.Format("{0}.{1:D2}.{2:D2}", o[0], o[1], o[2]);
                if (ReceiverCmd(7, 0x95, new byte[3], 3, out o))
                {
                    snap.HasDongleLeds = true;
                    byte l1, l2, l3;
                    MapWireLedsToLogical(o[0], o[1], o[2], out l1, out l2, out l3);
                    snap.DongleLeds[0] = l1; snap.DongleLeds[1] = l2; snap.DongleLeds[2] = l3;
                }
            }

            // 电量/充电
            if (MouseCmd(7, 0x80, new byte[2], 2, out o)) snap.BatteryPercent = (o[1] * 100 + 127) / 255;
            if (MouseCmd(7, 0x84, new byte[2], 2, out o)) snap.Charging = o[1] != 0 ? 1 : 0;

            // 轮询率（同时读取持久态 selector=1 与运行态 selector=0，发现半同步立即记入诊断日志）
            int profHz = 0, liveHz = 0;
            if (MouseCmd(0, 0xC0, new byte[] { 1, 0 }, 2, out o)) profHz = CodeToHz(o[1]);
            if (MouseCmd(0, 0xC0, new byte[] { 0, 0 }, 2, out o)) liveHz = CodeToHz(o[1]);
            if (profHz > 0 && liveHz > 0 && profHz != liveHz)
                ErrorReporter.Log("WARN", string.Format("Polling rate mismatch: live={0}Hz, profile={1}Hz (PID=0x{2:X4})", liveHz, profHz, ActivePid));
            if (liveHz > 0) snap.PollingRateHz = liveHz;
            else if (profHz > 0) snap.PollingRateHz = profHz;

            // DPI 档位
            byte[] dpiReq = new byte[80]; dpiReq[0] = 1;
            if (MouseCmd(4, 0x86, dpiReq, 80, out o) && o[0] == 1 && o[2] >= 1 && o[2] <= 5)
            {
                snap.ActiveStage = o[1];
                int cnt = o[2];
                snap.RawStageTable = new byte[38];
                Array.Copy(o, 0, snap.RawStageTable, 0, Math.Min(38, 3 + 7 * cnt));
                for (int i = 0; i < cnt; i++)
                {
                    int off = 3 + 7 * i;
                    snap.Stages.Add(new DpiStage
                    {
                        Index = o[off],
                        X = (o[off + 1] << 8) | o[off + 2],
                        Y = (o[off + 3] << 8) | o[off + 4],
                        Extra = (ushort)((o[off + 5] << 8) | o[off + 6])
                    });
                }
            }

            // LOD
            if (MouseCmd(11, 0x8B, new byte[] { 0, 4, 0, 0 }, 4, out o))
            {
                snap.LodAsymmetric = (o[2] == 4);
                if (!snap.LodAsymmetric && o[3] <= 2) snap.LodPreset = o[3];
            }
            if (MouseCmd(11, 0x85, new byte[] { 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, 11, out o) && o[3] <= 25 && o[4] <= 25)
            {
                snap.LodLift = o[3] + 1;
                snap.LodLand = o[4] + 1;
            }

            // 休眠 / 低电
            if (MouseCmd(7, 0x83, new byte[2], 2, out o)) snap.SleepSeconds = (o[0] << 8) | o[1];
            if (MouseCmd(7, 0x81, new byte[1], 1, out o)) snap.LowBatteryPercent = (o[0] * 100 + 127) / 255;

            // 动态灵敏度 & 角度
            if (MouseCmd(11, 0x90, new byte[] { 0, 0 }, 2, out o)) snap.DynEnabled = (o[1] != 0);
            if (MouseCmd(11, 0x91, new byte[] { 0, 0 }, 2, out o) && o[1] <= 3) snap.DynMode = o[1];
            if (MouseCmd(11, 0x92, new byte[] { 0, (byte)snap.DynMode, 0 }, 3, out o)) snap.DynThreshold = o[2];
            if (MouseCmd(11, 0x94, new byte[] { 0, 0, 0 }, 3, out o))
                snap.RotationAngle = (o[1] != 0) ? (sbyte)o[2] : 0;

            // 250 点自定义曲线
            bool curveOk = true;
            bool anyNonZero = false;
            for (int start = 0; start < CURVE_POINTS; start += 16)
            {
                int chunk = Math.Min(16, CURVE_POINTS - start);
                byte[] req = new byte[69];
                req[0] = 0; req[1] = 3; req[2] = CURVE_POINTS; req[3] = (byte)start; req[4] = (byte)chunk;
                if (!MouseCmd(11, 0x93, req, 5 + chunk * 4, out o)) { curveOk = false; break; }
                for (int i = 0; i < chunk; i++)
                {
                    float fv = BitConverter.ToSingle(o, 5 + i * 4);
                    if (float.IsNaN(fv) || float.IsInfinity(fv)) { curveOk = false; break; }
                    if (fv >= 0.10f && fv <= 5.00f) anyNonZero = true;
                    snap.CustomCurve[start + i] = fv;
                }
                if (!curveOk) break;
            }
            if (!curveOk || !anyNonZero)
            {
                for (int i = 0; i < CURVE_POINTS; i++) snap.CustomCurve[i] = 1.0f;
                snap.CustomCurveValid = false;
            }
            else snap.CustomCurveValid = true;

            // 按键双层读取
            if (MouseCmd(2, 0x84, new byte[80], 80, out o) && o[0] == 8)
            {
                Array.Copy(o, 1, snap.ButtonIds, 0, 8);
                bool mapOk = true;
                for (int layer = 0; layer < 2 && mapOk; layer++)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        byte[] ba = new byte[80];
                        ba[0] = 1; ba[1] = snap.ButtonIds[i]; ba[2] = (byte)layer;
                        if (!MouseCmd(2, 0x8C, ba, 80, out o)) { mapOk = false; break; }
                        byte[] rec = new byte[7];
                        Array.Copy(o, 3, rec, 0, 7);
                        snap.ButtonRecords[layer, i] = rec;
                    }
                }
                snap.ButtonsValid = mapOk;
            }

            // Livehook 探测：优先通过 op=4 读取 MCU RAM 中的板载持久化槽（0 次 SPI 唤醒/休眠，绝对零传感器手感干扰！）
            // 仅在老版 v1.05（不支持 op=4）时才回退走 SpiRead；开发者可在「高级/寄存器」面板按需手动读取实时 SPI 寄存器。
            bool pAct; byte pf, pdz, pla, plb, pfps;
            if (ReadPersistentSensor(out pAct, out pf, out pdz, out pla, out plb, out pfps))
            {
                snap.HookActive = true;
                var t = snap.Sensor;
                t.Valid = true;
                t.LiveSpiRead = false;
                t.ProductId = 0x5A;
                t.PersistSupported = true;
                t.PersistActive = pAct;
                t.PersistFlags = pf;
                t.PersistDeadzone = pdz;
                t.PersistLandA = pla;
                t.PersistLandB = plb;
                t.PersistFpsOverride = pfps;
                PopulateTelemetryFromPersist(t, snap.PollingRateHz, snap.FirmwareVersion, snap.Pid == 0x00E5);
            }
            else
            {
                byte pidByte;
                if (SpiRead(0, 0x00, out pidByte))
                {
                    snap.HookActive = true;
                    snap.Sensor.ProductId = pidByte;
                    ReadLiveSensorRegisters(snap.Sensor);
                }
            }
            return snap;
        }

        // 从板载 RAM 持久化槽 + 当前轮询率无侵入推导 SensorTelemetry（零 SPI 访问，不触发 WAKE/SLEEP）
        public static void PopulateTelemetryFromPersist(SensorTelemetry t, int pollingHz)
        {
            PopulateTelemetryFromPersist(t, pollingHz, "1.13.00", false);
        }

        public static void PopulateTelemetryFromPersist(SensorTelemetry t, int pollingHz, string fwVer, bool isWired)
        {
            if (t.PersistActive)
            {
                t.Reg0_40 = (byte)(((t.PersistFlags & 1) != 0 ? 0x80 : 0x00) | 0x03);
                t.Reg0_56 = (byte)((t.PersistFlags & 2) != 0 ? 0x0D : 0x00);
                t.Reg5_44 = (byte)((t.PersistFlags & 4) != 0 ? 0x44 : 0x04);
                t.Reg6_6B = (byte)(t.PersistDeadzone & 0x3F);
                t.Reg12_4D = t.PersistLandA;
                t.Reg24_54 = t.PersistLandB;
            }
            else
            {
                // 纯原厂默认基线
                t.Reg0_40 = 0x83;
                t.Reg0_56 = 0x00;
                t.Reg5_44 = 0x44;
                t.Reg6_6B = 0x28;
                t.Reg12_4D = 0x02;
                t.Reg24_54 = 0x20;
            }

            // 推导当前传感器内部帧率模式（严格对齐固件 dispatch_sensor_mode：
            // 有线固定 Mode A；无线按回报率分 Mode A..D；仅 fpsOverride=2(4K)/3(8K)/4(16K) 会向上重定向，fpsOverride=1 为无操作）
            int baseFps = (isWired || pollingHz >= 8000) ? 8000 : ((pollingHz >= 4000) ? 4000 : (pollingHz >= 2000 ? 2000 : 1000));
            int effFps = baseFps;
            if (t.PersistActive && t.PersistFpsOverride >= 2 && t.PersistFpsOverride <= 4)
            {
                int ovFps = FpsModeToHz(t.PersistFpsOverride);
                if (ovFps > effFps) effFps = ovFps;
            }

            bool fsOff = t.PersistActive && (t.PersistFlags & 0x10) != 0;
            bool oc16k = t.PersistActive && (t.PersistFlags & 0x08) != 0;
            bool allowAllAsync = IsAllRateAsyncFirmware(fwVer);
            bool allow16KAsync = Is16KAsyncFirmware(fwVer);
            bool modeAAllows16k = (pollingHz >= 8000 || isWired || t.PersistFpsOverride == 4);

            if (effFps >= 8000)
            {
                if (fsOff && oc16k && allow16KAsync && modeAAllows16k)
                {
                    t.Reg24_40 = 0x00; t.Reg24_41 = 0x10; t.Reg24_46 = 0x00; t.Reg6_53 = 0x01; t.Reg6_57 = 0x64;
                }
                else if (fsOff)
                {
                    t.Reg24_40 = 0x00; t.Reg24_41 = 0x11; t.Reg24_46 = 0x00; t.Reg6_53 = 0x01; t.Reg6_57 = 0x64;
                }
                else if (oc16k && modeAAllows16k)
                {
                    t.Reg24_40 = 0x41; t.Reg24_41 = 0x10; t.Reg24_46 = 0x80; t.Reg6_53 = 0x02; t.Reg6_57 = 0x64;
                }
                else
                {
                    t.Reg24_40 = 0x41; t.Reg24_41 = 0x11; t.Reg24_46 = 0x80; t.Reg6_53 = 0x02; t.Reg6_57 = 0x64;
                }
            }
            else if (effFps >= 4000)
            {
                if (fsOff && allowAllAsync)
                {
                    t.Reg24_40 = 0x00; t.Reg24_41 = 0x12; t.Reg24_46 = 0x00; t.Reg6_53 = 0x01; t.Reg6_57 = 0x32;
                }
                else
                {
                    t.Reg24_40 = 0x41; t.Reg24_41 = 0x12; t.Reg24_46 = 0x00; t.Reg6_53 = 0x02; t.Reg6_57 = 0x32;
                }
            }
            else
            {
                byte r41 = (byte)(pollingHz == 2000 ? 0x13 : 0x14);
                if (fsOff && allowAllAsync)
                {
                    t.Reg24_40 = 0x00; t.Reg24_41 = r41; t.Reg24_46 = 0x00; t.Reg6_53 = 0x01; t.Reg6_57 = 0x19;
                }
                else
                {
                    t.Reg24_40 = 0x41; t.Reg24_41 = r41; t.Reg24_46 = 0x00; t.Reg6_53 = 0x02; t.Reg6_57 = 0x19;
                }
            }
        }

        // 按需执行底层 21 项实时 SPI 寄存器读取（仅在老固件或开发者面板手动点击时调用）
        public bool ReadLiveSensorRegisters(SensorTelemetry t)
        {
            if (t == null) return false;
            bool ok = true;
            ok &= SpiRead(0, 0x00, out t.ProductId);
            ok &= SpiRead(0, 0x07, out t.Reg0_07);
            ok &= SpiRead(0, 0x0F, out t.Reg0_0F);
            ok &= SpiRead(0, 0x10, out t.Reg0_10);
            ok &= SpiRead(0, 0x40, out t.Reg0_40);
            ok &= SpiRead(0, 0x56, out t.Reg0_56);
            ok &= SpiRead(5, 0x44, out t.Reg5_44);
            ok &= SpiRead(6, 0x53, out t.Reg6_53);
            ok &= SpiRead(6, 0x57, out t.Reg6_57);
            ok &= SpiRead(6, 0x6B, out t.Reg6_6B);
            ok &= SpiRead(7, 0x42, out t.Reg7_42);
            ok &= SpiRead(7, 0x51, out t.Reg7_51);
            ok &= SpiRead(7, 0x53, out t.Reg7_53);
            ok &= SpiRead(7, 0x7C, out t.Reg7_7C);
            ok &= SpiRead(7, 0x7D, out t.Reg7_7D);
            ok &= SpiRead(12, 0x4D, out t.Reg12_4D);
            ok &= SpiRead(12, 0x6B, out t.Reg12_6B);
            ok &= SpiRead(24, 0x40, out t.Reg24_40);
            ok &= SpiRead(24, 0x41, out t.Reg24_41);
            ok &= SpiRead(24, 0x44, out t.Reg24_44);
            ok &= SpiRead(24, 0x46, out t.Reg24_46);
            ok &= SpiRead(24, 0x54, out t.Reg24_54);
            t.Valid = ok;
            t.LiveSpiRead = ok;
            return ok;
        }

        // === 原生写入 API（全部读回验证） ===
        public bool SetPollingRate(int hz)
        {
            byte code = HzToCode(hz);
            if (code == 0) return false;
            byte[] o;
            int st;
            ErrorReporter.Log("INFO", string.Format("SetPollingRate({0} Hz, code={1}, PID=0x{2:X4})", hz, code, ActivePid));

            // 必须先发 selector=1（持久+运行态同步）；先发 selector=0 会导致固件 0x08053fb0
            // 判定 curLive==target 而跳过 Flash 落盘，造成读回 Profile1 永远是旧值！
            Exchange(MOUSE_TX, 0, 0x40, new byte[] { 1, code }, 2, out o, out st);

            byte pCode = 0, lCode = 0;
            if (WaitPollingRate(code, 6, 150, out pCode, out lCode))
                return true;

            // 自动脱困：若运行态已被旧版 bug 设为 code 但持久态仍是旧值，先短暂切一次邻近档打破相等再写 selector=1
            byte bump = (byte)(code == 4 ? 2 : 4); // 2000Hz 或 4000Hz
            ErrorReporter.Log("WARN", string.Format("SetPollingRate retry via bump={0} (live={1}, profile={2}, target={3})", bump, lCode, pCode, code));
            Exchange(MOUSE_TX, 0, 0x40, new byte[] { 0, bump }, 2, out o, out st);
            Thread.Sleep(220);
            Exchange(MOUSE_TX, 0, 0x40, new byte[] { 1, code }, 2, out o, out st);

            if (WaitPollingRate(code, 8, 160, out pCode, out lCode))
                return true;

            ErrorReporter.Log("ERR", string.Format("SetPollingRate FAILED target={0} (live={1}, profile={2}, lastSt={3}, PID=0x{4:X4})", code, lCode, pCode, st, ActivePid));
            return false;
        }

        bool WaitPollingRate(byte targetCode, int maxTries, int delayMs, out byte profileCode, out byte liveCode)
        {
            profileCode = 0;
            liveCode = 0;
            byte[] o;
            for (int i = 0; i < maxTries; i++)
            {
                Thread.Sleep(delayMs);
                if (MouseCmd(0, 0xC0, new byte[] { 1, 0 }, 2, out o)) profileCode = o[1];
                if (MouseCmd(0, 0xC0, new byte[] { 0, 0 }, 2, out o)) liveCode = o[1];
                if (profileCode == targetCode && (liveCode == targetCode || liveCode == 0))
                    return true;
            }
            return false;
        }

        public bool SetDpiStages(List<DpiStage> stages, int activeStage)
        {
            if (stages == null || stages.Count < 1 || stages.Count > 5) return false;
            if (activeStage < 1 || activeStage > stages.Count) activeStage = 1;
            int[] factory = new[] { 400, 800, 1600, 3200, 6400 };
            byte[] req = new byte[80];
            req[0] = 1;
            req[1] = (byte)activeStage;
            req[2] = (byte)stages.Count;
            for (int i = 0; i < stages.Count; i++)
            {
                int x = NormalizeDpi(stages[i].X);
                int y = NormalizeDpi(stages[i].Y);
                ushort ex = stages[i].Extra != 0 ? stages[i].Extra : (ushort)factory[i];
                int off = 3 + 7 * i;
                req[off] = (byte)(i + 1);
                req[off + 1] = (byte)(x >> 8); req[off + 2] = (byte)(x & 0xFF);
                req[off + 3] = (byte)(y >> 8); req[off + 4] = (byte)(y & 0xFF);
                req[off + 5] = (byte)(ex >> 8); req[off + 6] = (byte)(ex & 0xFF);
            }
            byte[] o;
            if (!MouseCmd(4, 0x06, req, 80, out o)) return false;
            // 读回核对
            byte[] rd = new byte[80]; rd[0] = 1;
            if (!MouseCmd(4, 0x86, rd, 80, out o)) return false;
            return o[1] == activeStage && o[2] == stages.Count;
        }

        public bool SetLod(bool asymmetric, int preset, int lift, int land)
        {
            byte[] o;
            if (!asymmetric)
            {
                if (preset < 0 || preset > 2) return false;
                if (!MouseCmd(11, 0x03, new byte[] { 0, 4, 1 }, 3, out o)) return false;
                if (!MouseCmd(11, 0x0B, new byte[] { 0, 4, 1, (byte)preset }, 4, out o)) return false;
                return MouseCmd(11, 0x8B, new byte[] { 0, 4, 0, 0 }, 4, out o) && o[2] == 1 && o[3] == preset;
            }
            else
            {
                if (lift < 2 || lift > 26 || land < 1 || land >= lift) return false;
                if (!MouseCmd(11, 0x03, new byte[] { 0, 4, 1 }, 3, out o)) return false;
                if (!MouseCmd(11, 0x0B, new byte[] { 0, 4, 4, 0 }, 4, out o)) return false;
                if (!MouseCmd(11, 0x05, new byte[] { 0, 4, (byte)(lift - 1), (byte)(land - 1) }, 4, out o)) return false;
                return MouseCmd(11, 0x85, new byte[] { 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, 11, out o) &&
                       o[3] == (lift - 1) && o[4] == (land - 1);
            }
        }

        public bool SetSleep(int sec)
        {
            if (sec < 0 || sec > 65535) return false;
            byte[] o;
            if (!MouseCmd(7, 0x03, new byte[] { (byte)(sec >> 8), (byte)(sec & 0xFF) }, 2, out o)) return false;
            return MouseCmd(7, 0x83, new byte[2], 2, out o) && (((o[0] << 8) | o[1]) == sec);
        }

        public bool SetLowBattery(int pct)
        {
            if (pct < 5 || pct > 100) return false;
            byte raw = (byte)((pct * 255 + 50) / 100);
            byte[] o;
            if (!MouseCmd(7, 0x01, new byte[] { raw }, 1, out o)) return false;
            return MouseCmd(7, 0x81, new byte[1], 1, out o) && ((o[0] * 100 + 127) / 255 == pct);
        }

        /// <summary>
        /// V4P 接收器 7/0x95 与 7/0x15 线序实测为 [物理灯2, 物理灯1, 物理灯3]。
        /// 统一在协议层做逻辑灯位 [LED1, LED2, LED3] ↔ 线序 [wire0, wire1, wire2] 互转。
        /// </summary>
        public static void MapWireLedsToLogical(byte wire0, byte wire1, byte wire2, out byte led1, out byte led2, out byte led3)
        {
            led1 = wire1;
            led2 = wire0;
            led3 = wire2;
        }

        public static byte[] MapLogicalLedsToWire(byte led1, byte led2, byte led3)
        {
            return new byte[] { led2, led1, led3 };
        }

        public bool SetDongleLeds(byte led1, byte led2, byte led3)
        {
            byte[] wire = MapLogicalLedsToWire(led1, led2, led3);
            byte[] o;
            if (!ReceiverCmd(7, 0x15, wire, 3, out o)) return false;
            return ReceiverCmd(7, 0x95, new byte[3], 3, out o) && o[0] == wire[0] && o[1] == wire[1] && o[2] == wire[2];
        }

        public bool SetDynSensitivity(bool enabled, int mode, int threshold)
        {
            if (mode < 0 || mode > 3 || threshold < 0 || threshold > 250) return false;
            byte[] o;
            if (!MouseCmd(11, 0x10, new byte[] { 1, (byte)(enabled ? 1 : 0) }, 2, out o)) return false;
            if (!MouseCmd(11, 0x11, new byte[] { 1, (byte)mode }, 2, out o)) return false;
            if (!MouseCmd(11, 0x12, new byte[] { 1, (byte)mode, (byte)threshold }, 3, out o)) return false;
            MouseCmd(11, 0x12, new byte[] { 0, (byte)mode, (byte)threshold }, 3, out o);
            return MouseCmd(11, 0x90, new byte[] { 0, 0 }, 2, out o) && (o[1] != 0) == enabled;
        }

        public bool SetRotationAngle(int deg)
        {
            if (deg < -44 || deg > 44) return false;
            byte[] o;
            byte en = (byte)(deg != 0 ? 1 : 0);
            if (!MouseCmd(11, 0x14, new byte[] { 1, en, unchecked((byte)(sbyte)deg) }, 3, out o)) return false;
            return MouseCmd(11, 0x94, new byte[] { 0, 0, 0 }, 3, out o) &&
                   ((o[1] != 0 ? (sbyte)o[2] : 0) == deg);
        }

        public bool WriteCustomCurve(float[] pts)
        {
            if (pts == null || pts.Length != CURVE_POINTS) return false;
            for (int i = 0; i < CURVE_POINTS; i++)
                if (float.IsNaN(pts[i]) || pts[i] < 0.10f || pts[i] > 5.00f) return false;
            byte[] o;
            int prevMode = 3;
            if (MouseCmd(11, 0x91, new byte[] { 0, 0 }, 2, out o)) prevMode = o[1];
            if (!MouseCmd(11, 0x11, new byte[] { 0, 3 }, 2, out o)) return false;
            bool ok = true;
            for (int start = 0; start < CURVE_POINTS; start += 16)
            {
                int chunk = Math.Min(16, CURVE_POINTS - start);
                byte[] req = new byte[69];
                req[0] = 1; req[1] = 3; req[2] = CURVE_POINTS; req[3] = (byte)start; req[4] = (byte)chunk;
                for (int i = 0; i < chunk; i++)
                    Array.Copy(BitConverter.GetBytes(pts[start + i]), 0, req, 5 + i * 4, 4);
                if (!MouseCmd(11, 0x13, req, 5 + chunk * 4, out o)) { ok = false; break; }
            }
            if (prevMode != 3) MouseCmd(11, 0x11, new byte[] { 0, (byte)prevMode }, 2, out o);
            return ok;
        }

        // === 6 键板载自定义（基于 Suit2.bin 实证：Class 0x02 cmd 0x0C/0x8C, 10B） ===
        // 注意：固件中 0x0C 的 button_id 查找循环无越界检查，必须严格校验白名单！
        public static readonly byte[] SixButtonIds = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x60 };
        public static readonly byte[] ValidButtonIds = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x60, 0x09, 0x0A };

        public static bool IsValidButtonId(byte id)
        {
            for (int i = 0; i < ValidButtonIds.Length; i++)
                if (ValidButtonIds[i] == id) return true;
            return false;
        }

        public static byte[] GetDefaultButtonRecord(byte buttonId)
        {
            if (buttonId == 0x60) return new byte[] { 0x06, 0x01, 0x06, 0, 0, 0, 0 }; // 底部 DPI 键：循环
            if (IsValidButtonId(buttonId)) return new byte[] { 0x01, 0x01, buttonId, 0, 0, 0, 0 };
            return new byte[] { 0x00, 0x00, 0x00, 0, 0, 0, 0 };
        }

        // Bug ②：判断按键动作记录是否属于 DPI 类功能（action type == 0x06），用于保护底部键 0x60 的关机功能
        public static bool IsDpiButtonRecord(byte[] rec)
        {
            return rec != null && rec.Length >= 1 && rec[0] == 0x06;
        }

        public static bool HasLeftClickBinding(byte[] buttonIds, byte[][] records)
        {
            if (buttonIds == null || records == null) return false;
            int n = Math.Min(buttonIds.Length, records.Length);
            for (int i = 0; i < n; i++)
            {
                var r = records[i];
                if (r != null && r.Length >= 3 && r[0] == 0x01 && r[2] == 0x01)
                    return true;
            }
            return false;
        }

        public bool SetButtonRecord(byte buttonId, byte layer, byte[] rec7, bool persistToProfile1)
        {
            if (!IsValidButtonId(buttonId) || rec7 == null || rec7.Length != 7) return false;
            byte lyr = (byte)(layer != 0 ? 1 : 0);
            byte[] o;
            bool ok = true;
            if (persistToProfile1)
            {
                byte[] ba = new byte[10];
                ba[0] = 1; ba[1] = buttonId; ba[2] = lyr;
                Array.Copy(rec7, 0, ba, 3, 7);
                ok &= MouseCmd(2, 0x0C, ba, 10, out o);
            }
            byte[] baLive = new byte[10];
            baLive[0] = 0; baLive[1] = buttonId; baLive[2] = lyr;
            Array.Copy(rec7, 0, baLive, 3, 7);
            ok &= MouseCmd(2, 0x0C, baLive, 10, out o);
            return ok;
        }

        public bool SetSixButtons(byte[][] records, bool zh, out string err)
        {
            err = "";
            if (records == null || records.Length != SixButtonIds.Length)
            {
                err = zh ? "按键记录数量不正确（需 6 个）。" : "Expected 6 button records.";
                return false;
            }
            if (!HasLeftClickBinding(SixButtonIds, records))
            {
                err = zh ? "为防止鼠标无法点击，至少需要保留一个「鼠标左键」！" : "At least one button must remain mapped to Left Click.";
                return false;
            }
            for (int i = 0; i < SixButtonIds.Length; i++)
            {
                if (!SetButtonRecord(SixButtonIds[i], 0, records[i], true))
                {
                    err = string.Format(zh ? "写入按键 0x{0:X2} 失败，请确认鼠标已连接。" : "Failed writing button 0x{0:X2}.", SixButtonIds[i]);
                    return false;
                }
            }
            return true;
        }

        // === .v4p 配置文件序列化 / 反序列化（带 step-50 校验） ===
        public static string SerializeProfile(DeviceSnapshot snap)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ViperProfile4 1");
            sb.AppendLine("PollingRate=" + snap.PollingRateHz);
            sb.AppendLine("ActiveStage=" + snap.ActiveStage);
            sb.AppendLine("StageCount=" + snap.Stages.Count);
            for (int i = 0; i < snap.Stages.Count; i++)
                sb.AppendLine(string.Format("Stage{0}={1},{2}", i + 1, NormalizeDpi(snap.Stages[i].X), NormalizeDpi(snap.Stages[i].Y)));
            sb.AppendLine("LodAsymmetric=" + (snap.LodAsymmetric ? 1 : 0));
            sb.AppendLine("LodPreset=" + snap.LodPreset);
            sb.AppendLine("LodLift=" + snap.LodLift);
            sb.AppendLine("LodLand=" + snap.LodLand);
            sb.AppendLine("SleepSeconds=" + snap.SleepSeconds);
            sb.AppendLine("LowBattery=" + snap.LowBatteryPercent);
            sb.AppendLine("DynEnabled=" + (snap.DynEnabled ? 1 : 0));
            sb.AppendLine("DynMode=" + snap.DynMode);
            sb.AppendLine("DynThreshold=" + snap.DynThreshold);
            sb.AppendLine("RotationAngle=" + snap.RotationAngle);
            if (snap.HasDongleLeds)
                sb.AppendLine(string.Format("DongleLeds={0},{1},{2}", snap.DongleLeds[0], snap.DongleLeds[1], snap.DongleLeds[2]));
            if (snap.CustomCurveValid)
            {
                var c = new StringBuilder();
                for (int i = 0; i < CURVE_POINTS; i++)
                {
                    if (i > 0) c.Append(',');
                    c.Append(snap.CustomCurve[i].ToString("0.000", CultureInfo.InvariantCulture));
                }
                sb.AppendLine("CustomCurve250=" + c);
            }
            return sb.ToString();
        }

        public static DeviceSnapshot ParseProfile(string text)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n');
            if (lines.Length == 0 || !lines[0].Trim().StartsWith("ViperProfile4 "))
                throw new FormatException("无效的 .v4p 配置文件头");
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                int eq = l.IndexOf('=');
                if (eq > 0) map[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
            }
            var snap = new DeviceSnapshot();
            int tmp;
            if (map.ContainsKey("PollingRate") && int.TryParse(map["PollingRate"], out tmp) && HzToCode(tmp) != 0)
                snap.PollingRateHz = tmp;
            if (map.ContainsKey("ActiveStage") && int.TryParse(map["ActiveStage"], out tmp))
                snap.ActiveStage = Math.Max(1, Math.Min(5, tmp));
            int sc = 1;
            if (map.ContainsKey("StageCount") && int.TryParse(map["StageCount"], out tmp))
                sc = Math.Max(1, Math.Min(5, tmp));
            for (int i = 1; i <= sc; i++)
            {
                string key = "Stage" + i;
                int x = 1600, y = 1600;
                if (map.ContainsKey(key))
                {
                    var p = map[key].Split(',');
                    if (p.Length >= 2)
                    {
                        int.TryParse(p[0], out x);
                        int.TryParse(p[1], out y);
                    }
                }
                snap.Stages.Add(new DpiStage { Index = i, X = NormalizeDpi(x), Y = NormalizeDpi(y) });
            }
            if (map.ContainsKey("LodAsymmetric")) snap.LodAsymmetric = map["LodAsymmetric"] == "1";
            if (map.ContainsKey("LodPreset") && int.TryParse(map["LodPreset"], out tmp)) snap.LodPreset = Math.Max(0, Math.Min(2, tmp));
            if (map.ContainsKey("LodLift") && int.TryParse(map["LodLift"], out tmp)) snap.LodLift = Math.Max(2, Math.Min(26, tmp));
            if (map.ContainsKey("LodLand") && int.TryParse(map["LodLand"], out tmp)) snap.LodLand = Math.Max(1, Math.Min(snap.LodLift - 1, tmp));
            if (map.ContainsKey("SleepSeconds") && int.TryParse(map["SleepSeconds"], out tmp)) snap.SleepSeconds = Math.Max(0, Math.Min(65535, tmp));
            if (map.ContainsKey("LowBattery") && int.TryParse(map["LowBattery"], out tmp)) snap.LowBatteryPercent = Math.Max(5, Math.Min(100, tmp));
            if (map.ContainsKey("DynEnabled")) snap.DynEnabled = map["DynEnabled"] == "1";
            if (map.ContainsKey("DynMode") && int.TryParse(map["DynMode"], out tmp)) snap.DynMode = Math.Max(0, Math.Min(3, tmp));
            if (map.ContainsKey("DynThreshold") && int.TryParse(map["DynThreshold"], out tmp)) snap.DynThreshold = Math.Max(0, Math.Min(250, tmp));
            if (map.ContainsKey("RotationAngle") && int.TryParse(map["RotationAngle"], out tmp)) snap.RotationAngle = Math.Max(-44, Math.Min(44, tmp));
            if (map.ContainsKey("DongleLeds"))
            {
                var p = map["DongleLeds"].Split(',');
                if (p.Length == 3)
                {
                    snap.HasDongleLeds = true;
                    byte.TryParse(p[0], out snap.DongleLeds[0]);
                    byte.TryParse(p[1], out snap.DongleLeds[1]);
                    byte.TryParse(p[2], out snap.DongleLeds[2]);
                }
            }
            if (map.ContainsKey("CustomCurve250"))
            {
                var p = map["CustomCurve250"].Split(',');
                if (p.Length == CURVE_POINTS)
                {
                    bool ok = true;
                    for (int i = 0; i < CURVE_POINTS; i++)
                    {
                        float fv;
                        if (!float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out fv) || fv < 0.10f || fv > 5.00f)
                        { ok = false; break; }
                        snap.CustomCurve[i] = fv;
                    }
                    snap.CustomCurveValid = ok;
                }
            }
            return snap;
        }
    }
}
