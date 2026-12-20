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
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Resources;
using System.Security.Cryptography;
using System.Text;

class PatchBuilderV7
{
    const uint FLASH_BASE = 0x0801C000;
    const int HDR_SIZE = 0x200;
    const int ORIG_IMG_SIZE = 0xC95D8;
    const int PAYLOAD_FILE_OFF = 0xC97D8;
    const uint PAYLOAD_RT_ADDR = FLASH_BASE + PAYLOAD_FILE_OFF; // 0x080E57D8

    const int CMD86_TBH_OFF = 0x395C6;
    const int CMD8E_OFF = 0x396E2;
    const uint CMD8E_RT_ADDR = FLASH_BASE + CMD8E_OFF;
    const int DEVVER_OFF = 0xC2125;

    // 4 处活动模式 Mode A..D 结尾的 bl sensor_sleep (0x08079C3C) 调用点
    // （刻意不挂钩 Mode E 低功耗/充电切换态 0x0807AB0C，避免插线充电再拔线切回无线时干扰原厂状态机导致断触）
    static readonly uint[] MODE_SLEEP_CALLS = new uint[] {
        0x0807A080, 0x0807A31E, 0x0807A5C4, 0x0807A868
    };

    // 5 个纯无参传感器模式函数入口（仅控制传感器内部 FPS，与 USB 轮询率解耦）
    const uint ADDR_MODE_A_8K = 0x08079DE8;
    const uint ADDR_MODE_B_4K = 0x0807A09C;
    const uint ADDR_MODE_C_2K = 0x0807A340;
    const uint ADDR_MODE_D_1K = 0x0807A5E4;
    const uint ADDR_MODE_E_LP = 0x0807A888;
    static readonly uint[] MODE_ENTRIES = new uint[] {
        ADDR_MODE_A_8K, ADDR_MODE_B_4K, ADDR_MODE_C_2K, ADDR_MODE_D_1K, ADDR_MODE_E_LP
    };
    // 6 处活动模式 Mode A..D 调用点（不劫持 Mode E 0x08052B68 / 0x08052B96，保障低功耗/充电切换稳定）
    static readonly uint[,] MODE_CALL_SITES = new uint[,] {
        { 0x08052AA0, 0 }, { 0x08052B00, 0 },
        { 0x08052B38, 1 },
        { 0x08052B4E, 2 },
        { 0x08052B7C, 3 }, { 0x08052BA8, 3 },
    };

    const uint ADDR_SENSOR_WRITE  = 0x08079AE0;
    const uint ADDR_SENSOR_WAKE   = 0x08079B5C;
    const uint ADDR_SENSOR_SLEEP  = 0x08079C3C;
    const uint ADDR_SENSOR_READ   = 0x08079D0C;
    const uint ADDR_FLASH_SAVE    = 0x08055F24;
    const uint ADDR_HANDLE_PTR    = 0x0400AA9C;
    const uint ADDR_PERSIST_SLOT  = 0x04008BE4; // Block_A102 + 0x34 (零引用，CRC16 保护)

    // RISC-V 协处理器 (hid_express) SPI DMA 防撕裂原地补丁坐标 (v1.11.00, 0 额外挂钩, 0 payload 占用)
    const uint RV_FLASH_BASE      = 0x080CF560;
    const uint RV_RAM_BASE        = 0x84064000;
    const uint RV_DMA_PATCH_VA    = 0x84069A9E; // 原地 74B (0x84069A9E..0x84069AE7): 先等 SPIM0 0x421F0034 IDLE (超时返 -8), 再读 status/chk 与单次 32-bit c.lw dx/dy
    const uint RV_DMA_BGEU_VA     = 0x84069B06; // 原: bgeu t1, a4, 0x84069AB4 -> 更新指向新 chk_b7 地址 0x84069ACA (4B)

    static int Main(string[] args)
    {
        try
        {
            string stockExe = null;
            string outDir = null;
            if (args.Length >= 1 && File.Exists(args[0])) stockExe = Path.GetFullPath(args[0]);
            if (args.Length >= 2) outDir = Path.GetFullPath(args[1]);

            if (string.IsNullOrEmpty(stockExe))
            {
                string[] found = Directory.GetFiles(Environment.CurrentDirectory, "ViperV4Pro*1.04.01*.exe");
                if (found.Length == 0) found = Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "ViperV4Pro*1.04.01*.exe");
                if (found.Length > 0) stockExe = found[0];
            }

            if (string.IsNullOrEmpty(stockExe) || !File.Exists(stockExe))
            {
                Console.WriteLine("Razer Viper V4 Pro v1.11.00 Persistent Livehook Offline Patch Builder");
                Console.WriteLine("=====================================================================");
                Console.WriteLine("Usage:");
                Console.WriteLine("  1) Drag & drop official 'ViperV4Pro_00E600E5_FirmwareUpdater_v1.04.01_r1.exe' onto PatchBuilderV7.exe");
                Console.WriteLine("  2) Or run: PatchBuilderV7.exe <stock_v1.04.01_updater.exe> [output_patched_dir]");
                return 1;
            }

            if (string.IsNullOrEmpty(outDir))
                outDir = Path.Combine(Path.GetDirectoryName(stockExe), "patched");
            Directory.CreateDirectory(outDir);

            string tmpDir = Path.Combine(Path.GetTempPath(), "viperv4_patch_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tmpDir);
            try
            {
                string stockRes = Path.Combine(tmpDir, "DeviceUpdater.resources");
                string stockSuit2 = Path.Combine(tmpDir, "Suit2.bin");
                string patchedSuit2 = Path.Combine(tmpDir, "Suit2_v1.11.00_persist.bin");
                string patchedRes = Path.Combine(tmpDir, "DeviceUpdater_v1.11.00.resources");
                string rollbackRes = Path.Combine(tmpDir, "DeviceUpdater_v1.11.01_Rollback.resources");

                string livehookExe = Path.Combine(outDir, "ViperV4Pro_00E600E5_FirmwareUpdater_v1.11.00_livehook_persist.exe");
                string rollbackExe = Path.Combine(outDir, "ViperV4Pro_00E600E5_FirmwareUpdater_v1.11.01_StockRollback.exe");

                Console.WriteLine("Input stock updater: " + stockExe);
                ExtractFromStockUpdater(stockExe, stockRes, stockSuit2);

                byte[] suit2 = File.ReadAllBytes(stockSuit2);
                VerifyStockSuit2(suit2);

                uint applyAndSleepRt;
                uint[] modeDispatchRts;
                byte[] payload = AssemblePayload(PAYLOAD_RT_ADDR, out applyAndSleepRt, out modeDispatchRts);
                Console.WriteLine("Assembled v1.11.00 payload: {0} bytes (0x{0:X}), mode_hook_and_sleep @ 0x{1:X8}", payload.Length, applyAndSleepRt);
                if ((payload.Length & 3) != 0) throw new Exception("Payload must be 4-byte aligned");

                // 1. cmd 0x86 TBH -> 0x0094 (cmd 0x8e slot)
                suit2[CMD86_TBH_OFF] = 0x94;
                suit2[CMD86_TBH_OFF + 1] = 0x00;

                // 2. cmd 0x8e trampoline -> b.w PAYLOAD_RT_ADDR + 4x nop
                byte[] tramp = EncodeBW(CMD8E_RT_ADDR, PAYLOAD_RT_ADDR);
                Array.Copy(tramp, 0, suit2, CMD8E_OFF, 4);
                for (int i = 4; i < 12; i += 2) { suit2[CMD8E_OFF + i] = 0x00; suit2[CMD8E_OFF + i + 1] = 0xBF; }

                // 3. 挂钩 5 处 Mode A..E 结尾的 bl sensor_sleep -> bl applyAndSleepRt
                foreach (uint callRt in MODE_SLEEP_CALLS)
                {
                    int off = (int)(callRt - FLASH_BASE);
                    ushort orig1 = BitConverter.ToUInt16(suit2, off);
                    ushort orig2 = BitConverter.ToUInt16(suit2, off + 2);
                    bool isBl;
                    uint origTgt = DecodeBranch32(callRt, orig1, orig2, out isBl);
                    if (!isBl || origTgt != ADDR_SENSOR_SLEEP)
                        throw new Exception(string.Format("Expected bl sensor_sleep at 0x{0:X8}, got 0x{1:X8}", callRt, origTgt));
                    byte[] newBl = EncodeBL(callRt, applyAndSleepRt);
                    Array.Copy(newBl, 0, suit2, off, 4);
                }

                // 3b. 挂钩 8 处 Mode A..E 调用点，支持传感器内部 FPS 与 USB 轮询率独立解耦（断电持久）
                for (int ci = 0; ci < MODE_CALL_SITES.GetLength(0); ci++)
                {
                    uint callRt = MODE_CALL_SITES[ci, 0];
                    int mIdx = (int)MODE_CALL_SITES[ci, 1];
                    int off = (int)(callRt - FLASH_BASE);
                    bool isBl;
                    uint origTgt = DecodeBranch32(callRt, BitConverter.ToUInt16(suit2, off), BitConverter.ToUInt16(suit2, off + 2), out isBl);
                    if (!isBl || origTgt != MODE_ENTRIES[mIdx])
                        throw new Exception(string.Format("Expected bl Mode[{0}] (0x{1:X8}) at 0x{2:X8}, got 0x{3:X8}", mIdx, MODE_ENTRIES[mIdx], callRt, origTgt));
                    byte[] newBl = EncodeBL(callRt, modeDispatchRts[mIdx]);
                    Array.Copy(newBl, 0, suit2, off, 4);
                }

                // 3c. 原地替换 RISC-V 0x84069A9E..0x84069AE7 (74 字节) + 更新 0x84069B06 回跳 (4 字节):
                //     在首次读 0x0400E2A0 前等待 SPIM0 0x421F0034 bit0 == 0 (超时跳 0x84069B48 返 -8 丢弃本拍)，
                //     随后同包读取 status(+2)、chk(+3)==0xB7，并用单次 32-bit 对齐 c.lw 原子读 dx/dy，根治任何相位下的撕裂瞬移
                {
                    int dmaOff = (int)((RV_FLASH_BASE + (RV_DMA_PATCH_VA - RV_RAM_BASE)) - FLASH_BASE);
                    if (BitConverter.ToUInt32(suit2, dmaOff) != 0x0027C703u ||
                        BitConverter.ToUInt32(suit2, dmaOff + 38) != 0x0047C303u ||
                        BitConverter.ToUInt32(suit2, dmaOff + 70) != 0x00F59023u)
                        throw new Exception("Unexpected original RISC-V bytes at 0x84069A9E");
                    byte[] antiTear = BuildRvAntiTearDmaReadPatch();
                    if (antiTear.Length != 74) throw new Exception("Anti-tear patch must be 74 bytes");
                    Array.Copy(antiTear, 0, suit2, dmaOff, 74);

                    int bgeuOff = (int)((RV_FLASH_BASE + (RV_DMA_BGEU_VA - RV_RAM_BASE)) - FLASH_BASE);
                    if (BitConverter.ToUInt32(suit2, bgeuOff) != 0xFAE377E3u)
                        throw new Exception("Unexpected original RISC-V bgeu at 0x84069B06");
                    uint bgeuNew = EncodeRvB(7, 6, 14, unchecked((int)(0x84069ACAu - RV_DMA_BGEU_VA))); // bgeu t1, a4, 0x84069ACA
                    Array.Copy(BitConverter.GetBytes(bgeuNew), 0, suit2, bgeuOff, 4);
                }

                // 4. 固件版本 -> 1.11.00 (0x01, 0x0B, 0x00)
                suit2[DEVVER_OFF + 0] = 0x01;
                suit2[DEVVER_OFF + 1] = 0x0B;
                suit2[DEVVER_OFF + 2] = 0x00;
                suit2[DEVVER_OFF + 3] = 0x00;

                // 5. 写入 payload 到 0xC97D8，并更新 MCUboot img_size 与 SHA-256 TLV
                Array.Copy(payload, 0, suit2, PAYLOAD_FILE_OFF, payload.Length);
                int newImgSize = ORIG_IMG_SIZE + payload.Length;
                int newTlvOff = HDR_SIZE + newImgSize;
                Array.Copy(BitConverter.GetBytes((uint)newImgSize), 0, suit2, 12, 4);

                byte[] sha256;
                using (var sha = SHA256.Create()) sha256 = sha.ComputeHash(suit2, 0, newTlvOff);

                suit2[newTlvOff + 0] = 0x07; suit2[newTlvOff + 1] = 0x69;
                suit2[newTlvOff + 2] = 0x28; suit2[newTlvOff + 3] = 0x00;
                suit2[newTlvOff + 4] = 0x10; suit2[newTlvOff + 5] = 0x00;
                suit2[newTlvOff + 6] = 0x20; suit2[newTlvOff + 7] = 0x00;
                Array.Copy(sha256, 0, suit2, newTlvOff + 8, 32);

                File.WriteAllBytes(patchedSuit2, suit2);

                // 6. 静态反汇编全面验证
                VerifyPatchedSuit2(suit2, payload.Length, applyAndSleepRt, modeDispatchRts);

                // 7. 打包 1.11.00 更新器与 1.11.01 回滚包
                BuildResources(stockRes, patchedSuit2, patchedRes, "1.11.00");
                BuildResources(stockRes, stockSuit2, rollbackRes, "1.11.01");
                RepackUpdater(stockExe, patchedRes, livehookExe);
                RepackUpdater(stockExe, rollbackRes, rollbackExe);
                VerifyUpdater(stockExe, livehookExe, patchedSuit2, "1.11.00");
                VerifyUpdater(stockExe, rollbackExe, stockSuit2, "1.11.01");

                // 8. 自动生成 ViperConfig4 所需的 firmware_manifest.json
                WriteManifest(outDir, livehookExe, rollbackExe);

                Console.WriteLine("=== v1.11.00 PERSISTENT LIVEHOOK BUILD & VERIFY PASSED ===");
                Console.WriteLine("Output directory: " + outDir);
                return 0;
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERROR: " + ex.Message);
            return 2;
        }
    }

    static void ExtractFromStockUpdater(string stockExePath, string outResPath, string outSuit2Path)
    {
        const int zipStart = 0x1FA45, zipSizeOff = 0x1FA3D;
        byte[] exeBytes = File.ReadAllBytes(stockExePath);
        if (exeBytes.Length < zipStart + 1024) throw new Exception("Input file is not a valid Razer Viper V4 Pro v1.04.01 updater.");
        uint zipSize = BitConverter.ToUInt32(exeBytes, zipSizeOff);
        if (zipStart + zipSize > exeBytes.Length) throw new Exception("Embedded ZIP offset mismatch (only v1.04.01_r1 updater is supported).");

        byte[] resBytes = null;
        using (var ms = new MemoryStream(exeBytes, zipStart, (int)zipSize, false))
        using (var za = new ZipArchive(ms, ZipArchiveMode.Read))
        {
            foreach (var e in za.Entries)
                if (e.FullName.Equals("DeviceUpdater.resources", StringComparison.OrdinalIgnoreCase))
                    using (var s = e.Open()) using (var rms = new MemoryStream()) { s.CopyTo(rms); resBytes = rms.ToArray(); }
        }
        if (resBytes == null) throw new Exception("DeviceUpdater.resources not found inside stock updater.");
        File.WriteAllBytes(outResPath, resBytes);

        var chunks = new byte[920][];
        using (var rr = new ResourceReader(outResPath))
        {
            var en = rr.GetEnumerator();
            while (en.MoveNext())
            {
                string k = (string)en.Key;
                if (k.StartsWith("Suit2FWData")) chunks[int.Parse(k.Substring(11))] = (byte[])en.Value;
            }
        }
        using (var ms = new MemoryStream())
        {
            for (int i = 0; i < 920; i++)
            {
                if (chunks[i] == null) throw new Exception("Missing Suit2FWData chunk " + i);
                ms.Write(chunks[i], 0, chunks[i].Length);
            }
            byte[] s2 = ms.ToArray();
            if (Sha256Hex(s2) != "069B584A7E4D49FBC27CC44CF2704B933694F71C1B8F01006E53BAA1BA7A3472")
                throw new Exception("Stock Suit2.bin SHA-256 mismatch! Only official v1.04.01_r1 firmware is supported.");
            File.WriteAllBytes(outSuit2Path, s2);
        }
        Console.WriteLine("Extracted verified stock v1.04.01 Suit2.bin (942,080 bytes).");
    }

    static void WriteManifest(string outDir, string livehookExe, string rollbackExe)
    {
        string lhSha = Sha256Hex(File.ReadAllBytes(livehookExe));
        string rbSha = Sha256Hex(File.ReadAllBytes(rollbackExe));
        string json = "{\n" +
            "  \"channel\": \"ViperConfig4 Release Channel\",\n" +
            "  \"officialSupportUrl\": \"https://mysupport.razer.com/app/answers/detail/a_id/20803/\",\n" +
            "  \"officialStockVersion\": \"1.04.01\",\n" +
            "  \"releases\": [\n" +
            "    {\n" +
            "      \"version\": \"1.11.00-beta\",\n" +
            "      \"title\": \"v1.11.00-beta Livehook 精简防撕裂版（Beta）\",\n" +
            "      \"date\": \"2026-12-21\",\n" +
            "      \"type\": \"custom\",\n" +
            "      \"file\": \"ViperV4Pro_00E600E5_FirmwareUpdater_v1.11.00_livehook_persist.exe\",\n" +
            "      \"sha256\": \"" + lhSha + "\",\n" +
            "      \"notes\": [\n" +
            "        \"【核心修复】修复 1.10.00 固件横滑上下跳、竖滑左右跳的瞬移问题：原地改造 RISC-V 0x84069A9E 传感器读取，在首次读 0x0400E2A0 前等待 SPIM0 硬件完成标志 (0x421F0034 bit0 == 0，超时返 -8 丢弃本拍)，再用单次 32-bit 对齐 c.lw 原子读 dx/dy。\",\n" +
            "        \"【手感取舍说明】本次改动让启动与微调更加顺滑，但牺牲了一点点响应速度，这一版的响应速度没有上一版快（请按个人手感取舍，旧稳定版 v1.09.00 长期保留）。\",\n" +
            "        \"【精简架构】移除锁定回报率与驱动运行时重训；用过 1.10.00 固件的鼠标请升级到 1.11.00-beta 或断电重启。\"\n" +
            "      ]\n" +
            "    }\n" +
            "  ],\n" +
            "  \"rollback\": {\n" +
            "    \"targetStockVersion\": \"1.04.01\",\n" +
            "    \"updaterCompareVersion\": \"1.11.01\",\n" +
            "    \"title\": \"撤销更新 · 无损回滚至原厂固件 v1.04.01\",\n" +
            "    \"file\": \"ViperV4Pro_00E600E5_FirmwareUpdater_v1.11.01_StockRollback.exe\",\n" +
            "    \"sha256\": \"" + rbSha + "\",\n" +
            "    \"notes\": [\n" +
            "      \"内嵌与雷蛇官方 v1.04.01_r1 逐字节完全一致的原厂 Suit2.bin 鼠标固件镜像。\",\n" +
            "      \"可将任意 <= 1.11.00 的自定义 Livehook 固件一键还原为纯原厂 1.04.01 状态。\",\n" +
            "      \"刷写前请务必切换为 USB 有线直连（PID 0x00E5），过程中切勿拔线。\"\n" +
            "    ]\n" +
            "  }\n" +
            "}\n";
        File.WriteAllText(Path.Combine(outDir, "firmware_manifest.json"), json, new UTF8Encoding(false));
        Console.WriteLine("Wrote patched\\firmware_manifest.json");
    }

    static void VerifyStockSuit2(byte[] s2)
    {
        if (s2.Length != 942080) throw new Exception("Bad Suit2 size");
        if (BitConverter.ToUInt32(s2, 0) != 0x96F3B83D) throw new Exception("Bad MCUboot magic");
        if (BitConverter.ToUInt32(s2, 12) != ORIG_IMG_SIZE) throw new Exception("Bad orig img_size");
        if (BitConverter.ToUInt16(s2, CMD86_TBH_OFF) != 0x001C) throw new Exception("Bad cmd 0x86 TBH");
    }

    static byte[] AssemblePayload(uint baseAddr, out uint modeHookRtAddr, out uint[] modeDispatchRts)
    {
        var code = new List<byte>();
        var labels = new Dictionary<string, int>();
        var fixups = new List<Tuple<int, string, string>>(); // off, kind, targetLabel

        Action<ushort> emit16 = (hw) => { code.Add((byte)(hw & 0xFF)); code.Add((byte)((hw >> 8) & 0xFF)); };
        Action<uint> emitBL = (tgt) => { code.AddRange(EncodeBL(baseAddr + (uint)code.Count, tgt)); };
        Action<uint> emitBW = (tgt) => { code.AddRange(EncodeBW(baseAddr + (uint)code.Count, tgt)); };
        Action<string> label = (n) => { labels[n] = code.Count; };
        Action<string, string> br16 = (kind, tgt) => { fixups.Add(Tuple.Create(code.Count, kind, tgt)); emit16(0xBF00); };
        Action<string> blLocal = (tgt) => { fixups.Add(Tuple.Create(code.Count, "bl_local", tgt)); emit16(0xBF00); emit16(0xBF00); };

        // ============================================================
        // 函数 1: cmd 0x86 handler (op=1 write, 2 read, 3 persist+apply, 4 read persist)
        // r4 = 0x04008670, 栈已由 Class 11 push {r4, r5, r6, lr}
        // ============================================================
        emit16(0x7A20); // ldrb r0, [r4, #8] (op)
        emit16(0x2801); // cmp r0, #1
        br16("beq", "op_rw");
        emit16(0x2802); // cmp r0, #2
        br16("beq", "op_rw");
        emit16(0x2803); // cmp r0, #3
        br16("beq", "op_persist_write");
        emit16(0x2804); // cmp r0, #4
        br16("beq", "op_persist_read");
        emit16(0x2305); // movs r3, #5
        emit16(0x7023); // strb r3, [r4, #0]
        emit16(0xBD70); // pop {r4, r5, r6, pc}

        // --- op == 1 / 2: 实时单寄存器读写 ---
        label("op_rw");
        br16("ldr_r3_pool", "pool_handle_ptr");
        emit16(0x681D); // ldr r5, [r3, #0]
        emit16(0x2D00); // cmp r5, #0
        br16("bne", "rw_handle_ok");
        emit16(0x2303); // movs r3, #3
        emit16(0x7023); // strb r3, [r4, #0]
        emit16(0xBD70); // pop {r4, r5, r6, pc}

        label("rw_handle_ok");
        emitBL(ADDR_SENSOR_WAKE);
        emit16(0x4628); // mov r0, r5
        emit16(0x217F); // movs r1, #0x7f
        emit16(0x7A62); // ldrb r2, [r4, #9] (bank)
        emitBL(ADDR_SENSOR_WRITE);
        emit16(0x4606); // mov r6, r0

        emit16(0x7A23); // ldrb r3, [r4, #8] (op)
        emit16(0x2B01); // cmp r3, #1
        br16("bne", "rw_read");
        emit16(0x4628); // mov r0, r5
        emit16(0x7AA1); // ldrb r1, [r4, #10] (reg)
        emit16(0x7AE2); // ldrb r2, [r4, #11] (val)
        emitBL(ADDR_SENSOR_WRITE);
        emit16(0x4306); // orrs r6, r0
        br16("b", "rw_restore_bank");

        label("rw_read");
        emit16(0x4628); // mov r0, r5
        emit16(0x7AA1); // ldrb r1, [r4, #10] (reg)
        emit16(0x1C22); // adds r2, r4, #0
        emit16(0x320B); // adds r2, #11
        emitBL(ADDR_SENSOR_READ);
        emit16(0x4306); // orrs r6, r0

        label("rw_restore_bank");
        emit16(0x4628); // mov r0, r5
        emit16(0x217F); // movs r1, #0x7f
        emit16(0x2200); // movs r2, #0
        emitBL(ADDR_SENSOR_WRITE);
        emit16(0x4306); // orrs r6, r0
        emitBL(ADDR_SENSOR_SLEEP);
        emit16(0x2E00); // cmp r6, #0
        br16("bne", "rw_fail");
        emit16(0x23AA); // movs r3, #0xAA
        emit16(0x7223); // strb r3, [r4, #8]
        emit16(0xBD70); // pop {r4, r5, r6, pc}
        label("rw_fail");
        emit16(0x2303); // movs r3, #3
        emit16(0x7023); // strb r3, [r4, #0]
        emit16(0xBD70); // pop {r4, r5, r6, pc}

        // --- op == 3: 持久化写入到 Block_A102 +0x34 并调用原厂 Flash 保存 + 立即生效 ---
        label("op_persist_write");
        br16("ldr_r5_pool", "pool_persist_slot");
        emit16(0x7A63); // ldrb r3, [r4, #9] (flags)
        emit16(0x2BFF); // cmp r3, #0xFF (0xFF = 清除持久化恢复原厂)
        br16("bne", "pw_store");
        emit16(0x2300); // movs r3, #0
        emit16(0x702B); // strb r3, [r5, #0] (magic = 0)
        emit16(0x2002); // movs r0, #2 (Block_A102)
        emitBL(ADDR_FLASH_SAVE);
        emit16(0x23AA); // movs r3, #0xAA
        emit16(0x7223); // strb r3, [r4, #8]
        emit16(0xBD70); // pop {r4, r5, r6, pc}

        label("pw_store");
        emit16(0x22A5); // movs r2, #0xA5 (magic)
        emit16(0x702A); // strb r2, [r5, #0]
        emit16(0x706B); // strb r3, [r5, #1] (flags)
        emit16(0x7AA3); // ldrb r3, [r4, #10] (deadzone)
        emit16(0x70AB); // strb r3, [r5, #2]
        emit16(0x7AE3); // ldrb r3, [r4, #11] (land_12_4d)
        emit16(0x70EB); // strb r3, [r5, #3]
        emit16(0x7B23); // ldrb r3, [r4, #12] (land_24_54)
        emit16(0x712B); // strb r3, [r5, #4]
        emit16(0x7B63); // ldrb r3, [r4, #13] (fpsOverride: 0=Auto,1=2K,2=4K,3=8K,4=16K)
        emit16(0x716B); // strb r3, [r5, #5]
        emit16(0x2002); // movs r0, #2 (Block_A102 -> 自动算 CRC16 并写板载 Flash!)
        emitBL(ADDR_FLASH_SAVE);
        emitBL(ADDR_SENSOR_WAKE);
        blLocal("apply_persistent_cfg");
        emitBL(ADDR_SENSOR_SLEEP);
        emit16(0x23AA); // movs r3, #0xAA
        emit16(0x7223); // strb r3, [r4, #8]
        emit16(0xBD70); // pop {r4, r5, r6, pc}

        // --- op == 4: 读取当前持久化配置 ---
        label("op_persist_read");
        br16("ldr_r5_pool", "pool_persist_slot");
        emit16(0x23AA); // movs r3, #0xAA
        emit16(0x7223); // strb r3, [r4, #8]
        emit16(0x782B); // ldrb r3, [r5, #0] (magic)
        emit16(0x7263); // strb r3, [r4, #9]
        emit16(0x786B); // ldrb r3, [r5, #1] (flags)
        emit16(0x72A3); // strb r3, [r4, #10]
        emit16(0x78AB); // ldrb r3, [r5, #2] (deadzone)
        emit16(0x72E3); // strb r3, [r4, #11]
        emit16(0x78EB); // ldrb r3, [r5, #3] (land_12_4d)
        emit16(0x7323); // strb r3, [r4, #12]
        emit16(0x792B); // ldrb r3, [r5, #4] (land_24_54)
        emit16(0x7363); // strb r3, [r4, #13]
        emit16(0x796B); // ldrb r3, [r5, #5] (fpsOverride)
        emit16(0x73A3); // strb r3, [r4, #14]
        emit16(0xBD70); // pop {r4, r5, r6, pc}

        // ============================================================
        // 函数 2: mode_hook_and_sleep (5 个 Mode A..E 结尾调用)
        // ============================================================
        label("mode_hook_and_sleep");
        emit16(0xB508); // push {r3, lr} (8-byte stack align)
        blLocal("apply_persistent_cfg");
        emit16(0xE8BD); emit16(0x4008); // pop.w {r3, lr}
        emitBW(ADDR_SENSOR_SLEEP);

        // ============================================================
        // 函数 3: apply_persistent_cfg (传感器已唤醒时自动写入 5 项持久化配置)
        // ============================================================
        label("apc_early_ret");
        emit16(0xB001); // add sp, #4
        emit16(0xBDF0); // pop {r4, r5, r6, r7, pc}

        label("apply_persistent_cfg");
        emit16(0xB5F0); // push {r4, r5, r6, r7, lr}
        emit16(0xB081); // sub sp, #4 (temp byte @ [sp, #0], 栈 24 字节 8B 对齐!)
        br16("ldr_r5_pool", "pool_persist_slot");
        emit16(0x7828); // ldrb r0, [r5, #0] (magic)
        emit16(0x28A5); // cmp r0, #0xA5
        br16("bne", "apc_early_ret");
        br16("ldr_r3_pool", "pool_handle_ptr");
        emit16(0x681C); // ldr r4, [r3, #0] (sensor handle)
        emit16(0x2C00); // cmp r4, #0
        br16("beq", "apc_early_ret");
        emit16(0x786E); // ldrb r6, [r5, #1] (flags)

        // 1) bank 0 reg 0x40 bit7 = flags & 1
        emit16(0x4620); // mov r0, r4
        emit16(0x217F); // movs r1, #0x7F
        emit16(0x2200); // movs r2, #0
        emitBL(ADDR_SENSOR_WRITE);
        emit16(0x4620); // mov r0, r4
        emit16(0x2140); // movs r1, #0x40
        emit16(0x466A); // mov r2, sp
        emitBL(ADDR_SENSOR_READ);
        emit16(0x9800); // ldr r0, [sp, #0]
        emit16(0x227F); // movs r2, #0x7F
        emit16(0x4002); // ands r2, r0
        emit16(0x2301); // movs r3, #1
        emit16(0x4233); // tst r3, r6
        br16("beq", "apc_40_w");
        emit16(0x2380); // movs r3, #0x80
        emit16(0x431A); // orrs r2, r3
        label("apc_40_w");
        emit16(0x4620); // mov r0, r4
        emit16(0x2140); // movs r1, #0x40
        emitBL(ADDR_SENSOR_WRITE);

        // 2) bank 0 reg 0x56 = (flags & 2) ? 0x0D : 0x00
        emit16(0x2200); // movs r2, #0
        emit16(0x2302); // movs r3, #2
        emit16(0x4233); // tst r3, r6
        br16("beq", "apc_56_w");
        emit16(0x220D); // movs r2, #0x0D
        label("apc_56_w");
        emit16(0x4620); // mov r0, r4
        emit16(0x2156); // movs r1, #0x56
        emitBL(ADDR_SENSOR_WRITE);

        // 3) bank 5 reg 0x44 bit6 = flags & 4
        emit16(0x4620); emit16(0x217F); emit16(0x2205); emitBL(ADDR_SENSOR_WRITE);
        emit16(0x4620); emit16(0x2144); emit16(0x466A); emitBL(ADDR_SENSOR_READ);
        emit16(0x9800); // ldr r0, [sp, #0]
        emit16(0x22BF); // movs r2, #0xBF
        emit16(0x4002); // ands r2, r0
        emit16(0x2304); // movs r3, #4
        emit16(0x4233); // tst r3, r6
        br16("beq", "apc_544_w");
        emit16(0x2340); // movs r3, #0x40
        emit16(0x431A); // orrs r2, r3
        label("apc_544_w");
        emit16(0x4620); emit16(0x2144); emitBL(ADDR_SENSOR_WRITE);

        // 4) bank 6 reg 0x6B low6 = [r5, #2] & 0x3F
        emit16(0x4620); emit16(0x217F); emit16(0x2206); emitBL(ADDR_SENSOR_WRITE);
        emit16(0x4620); emit16(0x216B); emit16(0x466A); emitBL(ADDR_SENSOR_READ);
        emit16(0x9800); // ldr r0, [sp, #0]
        emit16(0x22C0); // movs r2, #0xC0
        emit16(0x4002); // ands r2, r0
        emit16(0x78AB); // ldrb r3, [r5, #2] (deadzone)
        emit16(0x203F); // movs r0, #0x3F
        emit16(0x4003); // ands r3, r0
        emit16(0x431A); // orrs r2, r3
        emit16(0x4620); emit16(0x216B); emitBL(ADDR_SENSOR_WRITE);

        // 5) bank 12 reg 0x4D = [r5, #3]
        emit16(0x4620); emit16(0x217F); emit16(0x220C); emitBL(ADDR_SENSOR_WRITE);
        emit16(0x4620); emit16(0x214D); emit16(0x78EA); emitBL(ADDR_SENSOR_WRITE); // ldrb r2, [r5, #3]

        // 6) bank 24 reg 0x54 = [r5, #4]
        emit16(0x4620); emit16(0x217F); emit16(0x2218); emitBL(ADDR_SENSOR_WRITE);
        emit16(0x4620); emit16(0x2154); emit16(0x792A); emitBL(ADDR_SENSOR_WRITE); // ldrb r2, [r5, #4]

        // 6b) v1.07.00: 帧同步关闭 (flags bit4 = 0x10) 与 16K 高频锁相 (flags bit3 = 0x08)
        // 当前已在 bank 24；先读 b24:0x40（使用 uxtb 屏蔽栈高字节垃圾）
        emit16(0x2310); // movs r3, #0x10 (frameSyncOff)
        emit16(0x4233); // tst r3, r6
        br16("beq", "apc_chk_16k");
        emit16(0x4620); emit16(0x2140); emit16(0x466A); emitBL(ADDR_SENSOR_READ); // read b24:0x40
        emit16(0x9800); // ldr r0, [sp, #0]
        emit16(0xB2C0); // uxtb r0, r0
        emit16(0x2841); // cmp r0, #0x41 (仅在锁相运行态下切换为异步)
        br16("bne", "apc_b0_restore");
        emit16(0x4620); emit16(0x2141); emit16(0x466A); emitBL(ADDR_SENSOR_READ); // read b24:0x41
        emit16(0x9800); // ldr r0, [sp, #0]
        emit16(0xB2C0); // uxtb r0, r0
        emit16(0x2811); // cmp r0, #0x11 (仅在 8K Mode A 下执行自由异步，绝不破坏 4K=0x12 / 2K=0x13 / 1K=0x14!)
        br16("bne", "apc_b0_restore");
        emit16(0x4620); emit16(0x2140); emit16(0x2200); emitBL(ADDR_SENSOR_WRITE); // b24:0x40 = 0x00
        emit16(0x4620); emit16(0x2141); emit16(0x2211); emitBL(ADDR_SENSOR_WRITE); // b24:0x41 = 0x11
        emit16(0x4620); emit16(0x2146); emit16(0x2200); emitBL(ADDR_SENSOR_WRITE); // b24:0x46 = 0x00
        emit16(0x4620); emit16(0x217F); emit16(0x2207); emitBL(ADDR_SENSOR_WRITE); // bank 7
        emit16(0x4620); emit16(0x2140); emit16(0x2241); emitBL(ADDR_SENSOR_WRITE); // b7:0x40 = 0x41
        emit16(0x4620); emit16(0x217F); emit16(0x2206); emitBL(ADDR_SENSOR_WRITE); // bank 6
        emit16(0x4620); emit16(0x2153); emit16(0x2201); emitBL(ADDR_SENSOR_WRITE); // b6:0x53 = 0x01
        emit16(0x4620); emit16(0x217F); emit16(0x2207); emitBL(ADDR_SENSOR_WRITE); // bank 7
        emit16(0x4620); emit16(0x2140); emit16(0x2240); emitBL(ADDR_SENSOR_WRITE); // b7:0x40 = 0x40
        br16("b", "apc_b0_restore");

        label("apc_chk_16k");
        emit16(0x2308); // movs r3, #0x08 (oc16k)
        emit16(0x4233); // tst r3, r6
        br16("beq", "apc_b0_restore");
        emit16(0x4620); emit16(0x2140); emit16(0x466A); emitBL(ADDR_SENSOR_READ); // read b24:0x40
        emit16(0x9800); // ldr r0, [sp, #0]
        emit16(0xB2C0); // uxtb r0, r0
        emit16(0x2841); // cmp r0, #0x41 (必须已处于锁相运行态)
        br16("bne", "apc_b0_restore");
        emit16(0x4620); emit16(0x2141); emit16(0x466A); emitBL(ADDR_SENSOR_READ); // read b24:0x41
        emit16(0x9800); // ldr r0, [sp, #0]
        emit16(0xB2C0); // uxtb r0, r0
        emit16(0x2811); // cmp r0, #0x11 (仅在 8K 锁相下升级到 16K，绝不干扰 1K/2K/4K!)
        br16("bne", "apc_b0_restore");
        emit16(0x4620); emit16(0x2141); emit16(0x2210); emitBL(ADDR_SENSOR_WRITE); // b24:0x41 = 0x10 (16K 锁相)

        label("apc_b0_restore");
        // 7) 恢复 bank 0
        emit16(0x4620); emit16(0x217F); emit16(0x2200); emitBL(ADDR_SENSOR_WRITE);

        label("apc_done");
        emit16(0xB001); // add sp, #4
        emit16(0xBDF0); // pop {r4, r5, r6, r7, pc}

        // ============================================================
        // 函数 4: 传感器内部 FPS 解耦分发（hook_mode_0..4，纯无参尾调用 + 硬件级防呆）
        // 规则：传感器内部 FPS 必须 >= 当前 USB 轮询率（只允许超频升档，绝不允许把 8K/4K 降频到 2K 导致乱跳！）
        // Block_A102 +0x39 ([r5, #5]): 0=自动, 1=2K(保留原 Mode 不降频), 2=4K(仅原 Mode!=8K 时升至 ModeB), 3=8K(ModeA), 4=16K(ModeA+bit3)
        // ============================================================
        for (int mi = 0; mi < 5; mi++)
        {
            label("hook_mode_" + mi);
            emit16((ushort)(0x2000 | mi)); // movs r0, #mi (原目标模式索引: 0=8K, 1=4K, 2=2K, 3=1K)
            br16("b", "dispatch_sensor_mode");
        }
        label("dispatch_sensor_mode");
        br16("ldr_r3_pool", "pool_persist_slot");
        emit16(0x781A); // ldrb r2, [r3, #0] (magic)
        emit16(0x2AA5); // cmp r2, #0xA5
        br16("bne", "dsp_go");
        emit16(0x795A); // ldrb r2, [r3, #5] (fpsOverride)
        // fpsOverride == 1 (2000 FPS)：1K/2K 本来就是 2000 FPS，4K/8K 严禁降频到 2K -> 保持原 r0 不变！
        emit16(0x2A02); // cmp r2, #2 -> 4K (ModeB = 1)
        br16("bne", "dsp_c3");
        emit16(0x2800); // cmp r0, #0 (如果当前 USB 是 8K ModeA，严禁降频到 4K FPS!)
        br16("beq", "dsp_go");
        emit16(0x2001); // movs r0, #1 (4K/2K/1K -> ModeB 4000 FPS)
        br16("b", "dsp_go");
        label("dsp_c3");
        emit16(0x2A03); // cmp r2, #3 -> 8K (ModeA = 0)
        br16("beq", "dsp_8k");
        emit16(0x2A04); // cmp r2, #4 -> 16K (ModeA = 0)
        br16("bne", "dsp_go");
        label("dsp_8k");
        emit16(0x2000); // movs r0, #0 (全轮询率均可安全超采至 8K/16K FPS)

        label("dsp_go");
        emit16(0x2800); br16("bne", "dsp_t1"); emitBW(ADDR_MODE_A_8K);
        label("dsp_t1");
        emit16(0x2801); br16("bne", "dsp_t2"); emitBW(ADDR_MODE_B_4K);
        label("dsp_t2");
        emit16(0x2802); br16("bne", "dsp_t3"); emitBW(ADDR_MODE_C_2K);
        label("dsp_t3");
        emit16(0x2803); br16("bne", "dsp_t4"); emitBW(ADDR_MODE_D_1K);
        label("dsp_t4");
        emitBW(ADDR_MODE_E_LP);

        // Literal pool (4-byte aligned, 仅 8 字节)
        if ((code.Count & 3) != 0) emit16(0xBF00);
        label("pool_handle_ptr");   code.AddRange(BitConverter.GetBytes(ADDR_HANDLE_PTR));
        label("pool_persist_slot"); code.AddRange(BitConverter.GetBytes(ADDR_PERSIST_SLOT));

        // 回填所有标签
        foreach (var f in fixups)
        {
            int off = f.Item1;
            string kind = f.Item2;
            int target = labels[f.Item3];
            if (kind == "bl_local")
            {
                byte[] bl = EncodeBL(baseAddr + (uint)off, baseAddr + (uint)target);
                for (int k = 0; k < 4; k++) code[off + k] = bl[k];
                continue;
            }
            ushort hw;
            if (kind == "ldr_r3_pool" || kind == "ldr_r5_pool")
            {
                int pcAligned = (off + 4) & ~3;
                int diff = target - pcAligned;
                if (diff < 0 || (diff & 3) != 0 || diff > 1020) throw new Exception("pool out of range: " + diff);
                int rt = (kind == "ldr_r3_pool") ? 3 : 5;
                hw = (ushort)(0x4800 | (rt << 8) | (diff >> 2));
            }
            else if (kind == "b")
            {
                int diff = target - (off + 4);
                if ((diff & 1) != 0 || diff < -2048 || diff > 2046) throw new Exception("b out of range");
                hw = (ushort)(0xE000 | ((diff >> 1) & 0x7FF));
            }
            else
            {
                int diff = target - (off + 4);
                if ((diff & 1) != 0 || diff < -256 || diff > 254) throw new Exception("b.cond out of range: " + diff);
                int cond = kind == "beq" ? 0 : (kind == "bne" ? 1 : -1);
                hw = (ushort)(0xD000 | (cond << 8) | ((diff >> 1) & 0xFF));
            }
            code[off] = (byte)(hw & 0xFF);
            code[off + 1] = (byte)((hw >> 8) & 0xFF);
        }

        modeHookRtAddr = baseAddr + (uint)labels["mode_hook_and_sleep"];
        modeDispatchRts = new uint[5];
        for (int mi = 0; mi < 5; mi++) modeDispatchRts[mi] = baseAddr + (uint)labels["hook_mode_" + mi];
        return code.ToArray();
    }

    // ============================================================
    // 最小 RV32IMC 编码器 + 原地 SPIM0 完成标志等待与 32-bit 原子读补丁 (0x84069A9E..0x84069AE7, 74 字节)
    // ============================================================
    static uint EncodeRvLui(int rd, uint upper20) { return (upper20 & 0xFFFFF000u) | ((uint)(rd & 31) << 7) | 0x37u; }
    static uint EncodeRvAuipc(int rd, uint upper20) { return (upper20 & 0xFFFFF000u) | ((uint)(rd & 31) << 7) | 0x17u; }
    static uint EncodeRvI(uint op, int rd, int f3, int rs1, int imm12)
    {
        return (((uint)imm12 & 0xFFFu) << 20) | ((uint)(rs1 & 31) << 15) | ((uint)(f3 & 7) << 12) | ((uint)(rd & 31) << 7) | (op & 0x7Fu);
    }
    static uint EncodeRvS(int f3, int rs1, int rs2, int imm12)
    {
        uint u = (uint)imm12 & 0xFFFu;
        return ((u >> 5) << 25) | ((uint)(rs2 & 31) << 20) | ((uint)(rs1 & 31) << 15) | ((uint)(f3 & 7) << 12) | ((u & 0x1Fu) << 7) | 0x23u;
    }
    static uint EncodeRvB(int f3, int rs1, int rs2, int off)
    {
        if ((off & 1) != 0 || off < -4096 || off > 4094) throw new Exception("RV B-type out of range: " + off);
        uint u = (uint)off;
        return (((u >> 12) & 1u) << 31) | (((u >> 5) & 0x3Fu) << 25) | ((uint)(rs2 & 31) << 20) |
               ((uint)(rs1 & 31) << 15) | ((uint)(f3 & 7) << 12) | (((u >> 1) & 0xFu) << 8) | (((u >> 11) & 1u) << 7) | 0x63u;
    }
    static ushort EncodeRvCJ(int off)
    {
        if ((off & 1) != 0 || off < -2048 || off > 2046) throw new Exception("RV C.J out of range: " + off);
        uint u = (uint)off;
        return (ushort)((5u << 13) | (((u >> 11) & 1u) << 12) | (((u >> 4) & 1u) << 11) | (((u >> 8) & 3u) << 9) |
                        (((u >> 10) & 1u) << 8) | (((u >> 6) & 1u) << 7) | (((u >> 7) & 1u) << 6) |
                        (((u >> 1) & 7u) << 3) | (((u >> 5) & 1u) << 2) | 1u);
    }
    static ushort EncodeRvCBeqz(int rs1Prime, int off)
    {
        if ((off & 1) != 0 || off < -256 || off > 254) throw new Exception("RV C.BEQZ out of range: " + off);
        uint u = (uint)off;
        return (ushort)((6u << 13) | (((u >> 8) & 1u) << 12) | (((u >> 3) & 3u) << 10) | ((uint)(rs1Prime & 7) << 7) |
                        (((u >> 6) & 3u) << 5) | (((u >> 1) & 3u) << 3) | (((u >> 5) & 1u) << 2) | 1u);
    }

    // 原地替换 0x84069A9E..0x84069AE7 (74 字节，0 额外挂钩、0 payload 占用):
    //   1) 首次读 0x0400E2A0 前等待 SPIM0_STATUS1 (0x421F0034) bit0 == 0 (IDLE)，超时 (64次≈25-35us) 跳 0x84069B48 返 -8 丢弃本拍
    //   2) 同包读取 status(+2)、清计数 (0x8406B144)、校验 byte[3]&0xF7==0xB7 (0x84069ACA，同时更新 0x84069B06 回跳至此)
    //   3) 单次 32-bit 对齐 c.lw a4, 4(a5) 原子读出 [dx_lo, dx_hi, dy_lo, dy_hi] 并写入 *a0/*a1，返回 a0=0
    static byte[] BuildRvAntiTearDmaReadPatch()
    {
        const int X0 = 0, T1 = 6, T2 = 7, A0 = 10, A1 = 11, A4 = 14, A5 = 15;
        const uint BASE = RV_DMA_PATCH_VA; // 0x84069A9E
        var buf = new List<byte>();
        Action<ushort> add16 = (h) => { buf.Add((byte)(h & 0xFF)); buf.Add((byte)(h >> 8)); };
        Action<uint> add32 = (w) => { buf.AddRange(BitConverter.GetBytes(w)); };

        // Part 1: 等待 SPIM0 0x421F0034 bit0 == 0 (IDLE)，超时走 0x84069B48 返回 -8 丢弃本拍
        add32(EncodeRvLui(T1, 0x421F0000u));                                // 9A9E: lui t1, 0x421F0000
        add32(EncodeRvI(0x13, T2, 0, X0, 64));                              // 9AA2: addi t2, zero, 64
        add32(EncodeRvI(0x03, A4, 2, T1, 0x34));                            // 9AA6: lw a4, 0x34(t1) (SPIM0_STATUS1)
        add16(0x8B05);                                                      // 9AAA: c.andi a4, 1
        add16(EncodeRvCBeqz(A4 - 8, (int)(0x84069AB6u - 0x84069AACu)));     // 9AAC: c.beqz a4, 0x84069AB6 (IDLE -> 读包)
        add16(0x13FD);                                                      // 9AAE: c.addi t2, -1
        add32(EncodeRvB(1, T2, X0, unchecked((int)(0x84069AA6u - 0x84069AB0u)))); // 9AB0: bne t2, zero, 0x84069AA6
        add16(EncodeRvCJ((int)(0x84069B48u - 0x84069AB4u)));                // 9AB4: c.j 0x84069B48 (超时 -> 返回 -8 丢弃本拍)

        // Part 2: 原厂 status(+2) 读取与有效位校验 (平移 +24B，c.mv a3,a4 替代 andi 省 2B)
        add32(EncodeRvI(0x03, A4, 4, A5, 2));                               // 9AB6: lbu a4, 2(a5) (status)
        add16(0x86BA);                                                      // 9ABA: c.mv a3, a4 (保留 status 给 0x84069AE8)
        add32(EncodeRvI(0x13, A4, 7, A4, 32));                              // 9ABC: andi a4, a4, 32 (motion valid)
        add16(EncodeRvCBeqz(A4 - 8, (int)(0x84069AEEu - 0x84069AC0u)));     // 9AC0: c.beqz a4, 0x84069AEE
        add32(EncodeRvAuipc(A4, 0x00001000u));                              // 9AC2: auipc a4, +0x1000 (0x8406AAC2)
        add32(EncodeRvS(0, A4, X0, (int)(0x8406B144u - 0x8406AAC2u)));      // 9AC6: sb zero, 1666(a4) (清 0x8406B144)

        // Part 3: 原厂 byte[3]&0xF7 == 0xB7 校验 (chk_b7 @ 0x84069ACA)
        add32(EncodeRvI(0x03, A4, 4, A5, 3));                               // 9ACA: lbu a4, 3(a5)
        add32(EncodeRvI(0x13, T1, 0, X0, 183));                             // 9ACE: addi t1, zero, 183 (0xB7)
        add32(EncodeRvI(0x13, A4, 7, A4, 247));                             // 9AD2: andi a4, a4, 247 (& 0xF7)
        add32(EncodeRvB(1, A4, T1, (int)(0x84069B0Au - 0x84069AD6u)));      // 9AD6: bne a4, t1, 0x84069B0A

        // Part 4: 单次 32-bit 对齐读 dx/dy 并返回 0 (紧接原厂 0x84069AE8: sb a3, 0(a2); ret)
        add16(0x43D8);                                                      // 9ADA: c.lw a4, 4(a5) ([dx_lo,dx_hi,dy_lo,dy_hi])
        add32(EncodeRvS(1, A0, A4, 0));                                     // 9ADC: sh a4, 0(a0) (*out_dx)
        add16(0x8341);                                                      // 9AE0: c.srli a4, 16 (dy)
        add32(EncodeRvS(1, A1, A4, 0));                                     // 9AE2: sh a4, 0(a1) (*out_dy)
        add16(0x4501);                                                      // 9AE6: c.li a0, 0
        if (BASE + (uint)buf.Count != 0x84069AE8u) throw new Exception("Anti-tear patch size mismatch: " + buf.Count);
        return buf.ToArray();                                               // 精确 74 字节
    }

    static byte[] EncodeBL(uint pc, uint target)
    {
        int offset = (int)(target - (pc + 4));
        if ((offset & 1) != 0 || offset < -16777216 || offset > 16777214) throw new Exception("BL out of range");
        int s = (offset >> 24) & 1, i1 = (offset >> 23) & 1, i2 = (offset >> 22) & 1;
        int j1 = (~(i1 ^ s)) & 1, j2 = (~(i2 ^ s)) & 1;
        ushort hw1 = (ushort)(0xF000 | (s << 10) | ((offset >> 12) & 0x3FF));
        ushort hw2 = (ushort)(0xD000 | (j1 << 13) | (j2 << 11) | ((offset >> 1) & 0x7FF));
        return new byte[] { (byte)(hw1 & 0xFF), (byte)(hw1 >> 8), (byte)(hw2 & 0xFF), (byte)(hw2 >> 8) };
    }

    static byte[] EncodeBW(uint pc, uint target)
    {
        int offset = (int)(target - (pc + 4));
        if ((offset & 1) != 0 || offset < -16777216 || offset > 16777214) throw new Exception("BW out of range");
        int s = (offset >> 24) & 1, i1 = (offset >> 23) & 1, i2 = (offset >> 22) & 1;
        int j1 = (~(i1 ^ s)) & 1, j2 = (~(i2 ^ s)) & 1;
        ushort hw1 = (ushort)(0xF000 | (s << 10) | ((offset >> 12) & 0x3FF));
        ushort hw2 = (ushort)(0x9000 | (j1 << 13) | (j2 << 11) | ((offset >> 1) & 0x7FF));
        return new byte[] { (byte)(hw1 & 0xFF), (byte)(hw1 >> 8), (byte)(hw2 & 0xFF), (byte)(hw2 >> 8) };
    }

    static uint DecodeBranch32(uint pc, ushort hw1, ushort hw2, out bool isBL)
    {
        isBL = (hw2 & 0x4000) != 0;
        int s = (hw1 >> 10) & 1, imm10 = hw1 & 0x3FF, j1 = (hw2 >> 13) & 1, j2 = (hw2 >> 11) & 1, imm11 = hw2 & 0x7FF;
        int i1 = (~(j1 ^ s)) & 1, i2 = (~(j2 ^ s)) & 1;
        int off = (s << 24) | (i1 << 23) | (i2 << 22) | (imm10 << 12) | (imm11 << 1);
        if (s != 0) off |= unchecked((int)0xFE000000);
        return (uint)((int)(pc + 4) + off);
    }

    static void VerifyPatchedSuit2(byte[] s2, int payloadLen, uint modeHookRt, uint[] modeDispatchRts)
    {
        Console.WriteLine("=== Static Verification of Suit2_v1.11.00_persist.bin ===");
        foreach (uint callRt in MODE_SLEEP_CALLS)
        {
            int off = (int)(callRt - FLASH_BASE);
            bool isBl;
            uint tgt = DecodeBranch32(callRt, BitConverter.ToUInt16(s2, off), BitConverter.ToUInt16(s2, off + 2), out isBl);
            if (!isBl || tgt != modeHookRt) throw new Exception("Mode hook verify fail at 0x" + callRt.ToString("X8"));
        }
        Console.WriteLine("  All {0} Mode A..D exit hooks verified -> BL 0x{1:X8} (Mode E untouched)", MODE_SLEEP_CALLS.Length, modeHookRt);

        // 校验 RISC-V 0x84069A9E 原地 74B 防撕裂补丁与 0x84069B06 回跳修正
        {
            int dmaOff = (int)((RV_FLASH_BASE + (RV_DMA_PATCH_VA - RV_RAM_BASE)) - FLASH_BASE);
            byte[] expectAntiTear = BuildRvAntiTearDmaReadPatch();
            for (int k = 0; k < expectAntiTear.Length; k++)
                if (s2[dmaOff + k] != expectAntiTear[k])
                    throw new Exception("RV anti-tear DMA patch verify fail at 0x84069A9E+" + k);
            int bgeuOff = (int)((RV_FLASH_BASE + (RV_DMA_BGEU_VA - RV_RAM_BASE)) - FLASH_BASE);
            uint expectBgeu = EncodeRvB(7, 6, 14, unchecked((int)(0x84069ACAu - RV_DMA_BGEU_VA)));
            if (BitConverter.ToUInt32(s2, bgeuOff) != expectBgeu)
                throw new Exception("RV bgeu relocation verify fail at 0x84069B06");
            Console.WriteLine("  RISC-V in-place anti-tear verified: 0x{0:X8} (74B, SPIM0 IDLE wait + 32-bit c.lw) + bgeu @ 0x{1:X8} -> 0x84069ACA (0 hooks, 0 payload)",
                RV_DMA_PATCH_VA, RV_DMA_BGEU_VA);
        }

        // 校验 payload 内的所有 ARM 32-bit BL/B.W 指向已知合法函数或内部标签 (末尾 8B literal pool)
        int i = 0, codeEnd = payloadLen - 8;
        int extCalls = 0;
        while (i < codeEnd)
        {
            uint pc = PAYLOAD_RT_ADDR + (uint)i;
            ushort hw1 = BitConverter.ToUInt16(s2, PAYLOAD_FILE_OFF + i);
            if ((hw1 & 0xF800) == 0xF000)
            {
                ushort hw2 = BitConverter.ToUInt16(s2, PAYLOAD_FILE_OFF + i + 2);
                bool isBl;
                uint tgt = DecodeBranch32(pc, hw1, hw2, out isBl);
                bool known = tgt == ADDR_SENSOR_WAKE || tgt == ADDR_SENSOR_SLEEP ||
                             tgt == ADDR_SENSOR_WRITE || tgt == ADDR_SENSOR_READ ||
                             tgt == ADDR_FLASH_SAVE ||
                             tgt == ADDR_MODE_A_8K || tgt == ADDR_MODE_B_4K ||
                             tgt == ADDR_MODE_C_2K || tgt == ADDR_MODE_D_1K || tgt == ADDR_MODE_E_LP ||
                             (tgt >= PAYLOAD_RT_ADDR && tgt < PAYLOAD_RT_ADDR + (uint)codeEnd);
                if (!known) throw new Exception(string.Format("Unknown branch target 0x{0:X8} at 0x{1:X8}", tgt, pc));
                extCalls++;
                i += 4;
            }
            else if (hw1 == 0xE8BD) { i += 4; } // pop.w
            else { i += 2; }
        }
        uint p1 = BitConverter.ToUInt32(s2, PAYLOAD_FILE_OFF + codeEnd);
        uint p2 = BitConverter.ToUInt32(s2, PAYLOAD_FILE_OFF + codeEnd + 4);
        if (p1 != ADDR_HANDLE_PTR || p2 != ADDR_PERSIST_SLOT)
            throw new Exception("Literal pool mismatch");

        uint imgSz = BitConverter.ToUInt32(s2, 12);
        int tlvOff = HDR_SIZE + (int)imgSz;
        byte[] sha256;
        using (var sha = SHA256.Create()) sha256 = sha.ComputeHash(s2, 0, tlvOff);
        for (int k = 0; k < 32; k++) if (s2[tlvOff + 8 + k] != sha256[k]) throw new Exception("TLV SHA mismatch");
        Console.WriteLine("  Payload verified: {0} bytes (ARM+8B pool), {1} 32-bit branches, MCUboot img_size=0x{2:X} TLV OK",
            payloadLen, extCalls, imgSz);
    }

    static void BuildResources(string srcResPath, string suit2Path, string dstResPath, string newVer2)
    {
        byte[] suit2 = File.ReadAllBytes(suit2Path);
        const int chunkSize = 1024;
        var entries = new List<DictionaryEntry>();
        using (var rr = new ResourceReader(srcResPath))
        {
            var en = rr.GetEnumerator();
            while (en.MoveNext()) entries.Add(new DictionaryEntry(en.Key, en.Value));
        }
        using (var rw = new ResourceWriter(dstResPath))
        {
            foreach (var e in entries)
            {
                string k = (string)e.Key;
                if (k == "DevFWVer2") rw.AddResource(k, newVer2);
                else if (k.StartsWith("Suit2FWData"))
                {
                    int idx = int.Parse(k.Substring(11));
                    byte[] c = new byte[chunkSize];
                    Array.Copy(suit2, idx * chunkSize, c, 0, chunkSize);
                    rw.AddResource(k, c);
                }
                else rw.AddResource(k, e.Value);
            }
            rw.Generate();
        }
    }

    static void RepackUpdater(string stockExePath, string newResPath, string outExePath)
    {
        const int zipStart = 0x1FA45, zipSizeOff = 0x1FA3D, secDirOff = 0x118, checksumOff = 0xD8;
        byte[] stockBytes = File.ReadAllBytes(stockExePath);
        uint origZipSize = BitConverter.ToUInt32(stockBytes, zipSizeOff);
        byte[] newResBytes = File.ReadAllBytes(newResPath);
        byte[] newZipBytes;
        using (var origZipStream = new MemoryStream(stockBytes, zipStart, (int)origZipSize, false))
        using (var origZip = new ZipArchive(origZipStream, ZipArchiveMode.Read))
        using (var outZipStream = new MemoryStream())
        {
            using (var outZip = new ZipArchive(outZipStream, ZipArchiveMode.Create, true))
            {
                foreach (var entry in origZip.Entries)
                {
                    var dstEntry = outZip.CreateEntry(entry.FullName, CompressionLevel.Optimal);
                    dstEntry.LastWriteTime = entry.LastWriteTime;
                    using (var dstStream = dstEntry.Open())
                    {
                        if (entry.FullName.Equals("DeviceUpdater.resources", StringComparison.OrdinalIgnoreCase))
                            dstStream.Write(newResBytes, 0, newResBytes.Length);
                        else using (var srcStream = entry.Open()) srcStream.CopyTo(dstStream);
                    }
                }
            }
            newZipBytes = outZipStream.ToArray();
        }
        byte[] outBytes = new byte[zipStart + newZipBytes.Length];
        Array.Copy(stockBytes, 0, outBytes, 0, zipStart);
        Array.Copy(newZipBytes, 0, outBytes, zipStart, newZipBytes.Length);
        Array.Copy(BitConverter.GetBytes((uint)newZipBytes.Length), 0, outBytes, zipSizeOff, 4);
        for (int i = 0; i < 8; i++) outBytes[secDirOff + i] = 0;
        uint newCk = CalcPeChecksum(outBytes, checksumOff);
        Array.Copy(BitConverter.GetBytes(newCk), 0, outBytes, checksumOff, 4);
        File.WriteAllBytes(outExePath, outBytes);
        Console.WriteLine("Packed {0} ({1} bytes, ck=0x{2:X8}) SHA256={3}", Path.GetFileName(outExePath), outBytes.Length, newCk, Sha256Hex(outBytes));
    }

    static void VerifyUpdater(string stockExePath, string targetExePath, string expectedSuit2Path, string expectedVer2)
    {
        byte[] exeBytes = File.ReadAllBytes(targetExePath);
        byte[] expectedSuit2 = File.ReadAllBytes(expectedSuit2Path);
        if (BitConverter.ToUInt32(exeBytes, 0xD8) != CalcPeChecksum(exeBytes, 0xD8)) throw new Exception("PE checksum invalid");
        if (BitConverter.ToUInt64(exeBytes, 0x118) != 0) throw new Exception("SecDir not zeroed");
        const int zipStart = 0x1FA45;
        uint zipSize = BitConverter.ToUInt32(exeBytes, 0x1FA3D);
        if (zipStart + zipSize != exeBytes.Length) throw new Exception("ZIP EOF mismatch");
        byte[] embeddedRes = null;
        using (var ms = new MemoryStream(exeBytes, zipStart, (int)zipSize, false))
        using (var za = new ZipArchive(ms, ZipArchiveMode.Read))
        {
            if (za.Entries.Count != 17) throw new Exception("ZIP entry count != 17");
            foreach (var e in za.Entries)
                if (e.FullName.Equals("DeviceUpdater.resources", StringComparison.OrdinalIgnoreCase))
                    using (var s = e.Open()) using (var rms = new MemoryStream()) { s.CopyTo(rms); embeddedRes = rms.ToArray(); }
        }
        string tmp = Path.GetTempFileName();
        try {
            File.WriteAllBytes(tmp, embeddedRes);
            var chunks = new byte[920][]; string ver2 = null; int total = 0;
            using (var rr = new ResourceReader(tmp))
            {
                var en = rr.GetEnumerator();
                while (en.MoveNext())
                {
                    total++;
                    string k = (string)en.Key;
                    if (k == "DevFWVer2") ver2 = (string)en.Value;
                    else if (k.StartsWith("Suit2FWData")) chunks[int.Parse(k.Substring(11))] = (byte[])en.Value;
                }
            }
            if (total != 1913 || ver2 != expectedVer2) throw new Exception("Resource verify fail");
            using (var ms = new MemoryStream())
            {
                for (int i = 0; i < 920; i++) ms.Write(chunks[i], 0, chunks[i].Length);
                if (Sha256Hex(ms.ToArray()) != Sha256Hex(expectedSuit2)) throw new Exception("Embedded Suit2 mismatch");
            }
            Console.WriteLine("  VERIFIED {0} (DevFWVer2={1}, Suit2 byte-exact)", Path.GetFileName(targetExePath), ver2);
        } finally { File.Delete(tmp); }
    }

    static uint CalcPeChecksum(byte[] data, int checksumOff)
    {
        ulong sum = 0;
        for (int i = 0; i < data.Length; i += 2)
        {
            if (i == checksumOff || i == checksumOff + 2) continue;
            ushort w = (i + 1 < data.Length) ? (ushort)(data[i] | (data[i + 1] << 8)) : data[i];
            sum += w;
            sum = (sum & 0xFFFF) + (sum >> 16);
        }
        sum = (sum & 0xFFFF) + (sum >> 16);
        return (uint)((sum + (ulong)data.Length) & 0xFFFFFFFF);
    }

    static string Sha256Hex(byte[] data)
    {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
    }
}
