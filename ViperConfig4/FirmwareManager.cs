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
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Resources;
using System.Threading;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ViperConfig4
{
    public class FirmwareRelease
    {
        public string Version = "";
        public string Title = "";
        public string Date = "";
        public string Type = "custom";
        public string FileName = "";
        public string ExpectedSha256 = "";
        public List<string> Notes = new List<string>();
        public string ResolvedPath = "";
        public bool FileExists;
        public bool Sha256Valid;

        public override string ToString()
        {
            return string.Format("{0}  —  {1}", Version, Title);
        }
    }

    public class FirmwareManifest
    {
        public string Channel = "";
        public string OfficialSupportUrl = "https://mysupport.razer.com/app/answers/detail/a_id/20803/";
        public string OfficialStockVersion = "1.04.01";
        public string SourceDesc = "";
        public List<FirmwareRelease> Releases = new List<FirmwareRelease>();
        public FirmwareRelease Rollback;
    }

    public enum ReturnToPreviousAction
    {
        Unavailable = 0,
        Blocked = 1,
        AlreadyTarget = 2,
        SkipRollbackFlashTarget = 3,
        DirectUpgradeTarget = 4,
        FullThreeStep = 5
    }

    public class ReturnToPreviousPlan
    {
        public ReturnToPreviousAction Action = ReturnToPreviousAction.Unavailable;
        public string Message = "";
        public FirmwareRelease RollbackToStock;
        public FirmwareRelease TargetStable;
    }

    /// <summary>
    /// V4P 私有加密固件容器 (.vfw)：Magic "QYV4FW01" + 8B 明文长 + 16B 随机 IV + 32B 明文 SHA-256 + AES-256-CBC 密文
    /// </summary>
    public static class VfwCryptoV4
    {
        static readonly byte[] MAGIC = Encoding.ASCII.GetBytes("QYV4FW01");
        const string KEY_SEED = "Qiye-ViperConfig4-Livehook-SealedFirmware-2026#V4P";

        static byte[] DeriveKey()
        {
            using (var sha = SHA256.Create())
                return sha.ComputeHash(Encoding.UTF8.GetBytes(KEY_SEED));
        }

        public static bool IsValidVfwFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
                var fi = new FileInfo(path);
                if (fi.Length < 80) return false;
                using (var fs = File.OpenRead(path))
                {
                    byte[] hdr = new byte[8];
                    if (fs.Read(hdr, 0, 8) != 8) return false;
                    for (int i = 0; i < 8; i++) if (hdr[i] != MAGIC[i]) return false;
                    return true;
                }
            }
            catch { return false; }
        }

        public static void EncryptBytesToVfw(byte[] plainExe, string outVfwPath)
        {
            if (plainExe == null || plainExe.Length < 1024 || plainExe[0] != (byte)'M' || plainExe[1] != (byte)'Z')
                throw new Exception("无效的固件可执行镜像（缺少 MZ 头）");

            byte[] plainSha;
            using (var sha = SHA256.Create()) plainSha = sha.ComputeHash(plainExe);

            byte[] iv = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(iv);

            byte[] cipher;
            using (var aes = new AesManaged())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = DeriveKey();
                aes.IV = iv;
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(plainExe, 0, plainExe.Length);
                        cs.FlushFinalBlock();
                    }
                    cipher = ms.ToArray();
                }
            }

            string dir = Path.GetDirectoryName(outVfwPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var fs = new FileStream(outVfwPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(MAGIC, 0, 8);
                byte[] lenB = BitConverter.GetBytes((long)plainExe.Length);
                fs.Write(lenB, 0, 8);
                fs.Write(iv, 0, 16);
                fs.Write(plainSha, 0, 32);
                fs.Write(cipher, 0, cipher.Length);
            }
        }

        public static string DecryptVfwToHiddenTempExe(string vfwPath, out string err)
        {
            err = "";
            try
            {
                byte[] all = File.ReadAllBytes(vfwPath);
                if (all.Length < 80) { err = "加密固件包损坏或长度异常。"; return null; }
                for (int i = 0; i < 8; i++)
                    if (all[i] != MAGIC[i]) { err = "非法或非本型号的加密固件容器（魔数不匹配）。"; return null; }

                long plainLen = BitConverter.ToInt64(all, 8);
                if (plainLen < 1024 || plainLen > 64 * 1024 * 1024) { err = "加密固件长度头异常。"; return null; }

                byte[] iv = new byte[16];
                Array.Copy(all, 16, iv, 0, 16);
                byte[] expSha = new byte[32];
                Array.Copy(all, 32, expSha, 0, 32);

                byte[] plain;
                using (var aes = new AesManaged())
                {
                    aes.KeySize = 256;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = DeriveKey();
                    aes.IV = iv;
                    using (var inMs = new MemoryStream(all, 64, all.Length - 64, false))
                    using (var cs = new CryptoStream(inMs, aes.CreateDecryptor(), CryptoStreamMode.Read))
                    using (var outMs = new MemoryStream((int)plainLen))
                    {
                        cs.CopyTo(outMs);
                        plain = outMs.ToArray();
                    }
                }

                if (plain.Length != plainLen) { err = "加密固件解密长度不一致，文件可能已损坏。"; return null; }
                byte[] actSha;
                using (var sha = SHA256.Create()) actSha = sha.ComputeHash(plain);
                for (int i = 0; i < 32; i++)
                    if (actSha[i] != expSha[i]) { err = "加密固件 SHA-256 完整性校验失败，已阻止运行！"; return null; }

                string tmpExe = Path.Combine(Path.GetTempPath(), "vc4_fw_" + Guid.NewGuid().ToString("N").Substring(0, 10) + ".exe");
                File.WriteAllBytes(tmpExe, plain);
                try { File.SetAttributes(tmpExe, FileAttributes.Hidden | FileAttributes.Temporary); } catch { }
                return tmpExe;
            }
            catch (Exception ex)
            {
                err = "解密加密固件失败：" + ex.Message;
                return null;
            }
        }
    }

    public static class FirmwareManager
    {
        public static int CompareVersion(string a, string b)
        {
            int[] pa = ParseVer(a), pb = ParseVer(b);
            for (int i = 0; i < 3; i++)
                if (pa[i] != pb[i]) return pa[i].CompareTo(pb[i]);
            return 0;
        }

        static int[] ParseVer(string v)
        {
            int[] res = new int[3];
            if (string.IsNullOrEmpty(v)) return res;
            var m = Regex.Match(v, @"(\d+)\.(\d+)\.(\d+)");
            if (m.Success)
            {
                res[0] = int.Parse(m.Groups[1].Value);
                res[1] = int.Parse(m.Groups[2].Value);
                res[2] = int.Parse(m.Groups[3].Value);
            }
            return res;
        }

        public static string FindDefaultPatchDir()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = new[] {
                Path.Combine(exeDir, "patched"),
                Path.GetFullPath(Path.Combine(exeDir, @"..\patched")),
                exeDir
            };
            foreach (string c in candidates)
                if (Directory.Exists(c) && File.Exists(Path.Combine(c, "firmware_manifest.json")))
                    return c;
            foreach (string c in candidates)
                if (Directory.Exists(c)) return c;
            return exeDir;
        }

        public static FirmwareManifest LoadManifest(string customUrlOrPath)
        {
            string json = null;
            string baseDir = FindDefaultPatchDir();
            string srcDesc = "";

            if (!string.IsNullOrWhiteSpace(customUrlOrPath))
            {
                string trimmed = customUrlOrPath.Trim();
                if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
                    using (var wc = new WebClient { Encoding = Encoding.UTF8 })
                    {
                        wc.Headers.Add("User-Agent", "ViperConfig4/1.0");
                        json = wc.DownloadString(trimmed);
                        srcDesc = "在线更新源: " + trimmed;
                    }
                }
                else if (File.Exists(trimmed))
                {
                    json = File.ReadAllText(trimmed, Encoding.UTF8);
                    baseDir = Path.GetDirectoryName(trimmed);
                    srcDesc = "本地清单: " + trimmed;
                }
            }

            if (json == null)
            {
                string localManifest = Path.Combine(baseDir, "firmware_manifest.json");
                if (File.Exists(localManifest))
                {
                    json = File.ReadAllText(localManifest, Encoding.UTF8);
                    srcDesc = "本地固件仓库: " + baseDir;
                }
            }

            var mf = new FirmwareManifest { SourceDesc = srcDesc };
            if (json == null)
            {
                // 即使无 manifest，也自动扫描本地 patched\*.vfw（严格只认加密 .vfw 容器）
                try
                {
                    if (Directory.Exists(baseDir))
                    {
                        foreach (string f in Directory.GetFiles(baseDir, "*.vfw", SearchOption.TopDirectoryOnly))
                        {
                            if (!VfwCryptoV4.IsValidVfwFile(f)) continue;
                            string fn = Path.GetFileName(f);
                            bool isRb = fn.IndexOf("Rollback", StringComparison.OrdinalIgnoreCase) >= 0;
                            if (isRb)
                            {
                                mf.Rollback = new FirmwareRelease { Version = "1.04.01", Title = "一键无损回滚原厂 v1.04.01", Type = "rollback", FileName = fn, ResolvedPath = f, FileExists = true, Sha256Valid = true };
                                mf.Rollback.Notes.Add("内嵌与雷蛇官方 v1.04.01_r1 逐字节一致的原厂固件，随时可一键无损恢复。");
                            }
                            else
                            {
                                var vm = Regex.Match(fn, @"v?(\d+\.\d+\.\d+)");
                                string ver = vm.Success ? vm.Groups[1].Value : V4EmbeddedPatchBuilder.FW_VER_STR;
                                var rel = new FirmwareRelease { Version = ver, Title = "v" + ver + " 持久化 Livehook 固件", Type = "custom", FileName = fn, ResolvedPath = f, FileExists = true, Sha256Valid = true };
                                rel.Notes.Add("支持 1K / 2K / 4K / 8K / 16K 全五档帧同步自由开关与板载掉电持久化。");
                                mf.Releases.Add(rel);
                            }
                        }
                        mf.Releases.Sort((a, b) => CompareVersion(b.Version, a.Version));
                    }
                }
                catch { }
                return mf;
            }

            mf.Channel = ExtractJsonString(json, "channel");
            string sup = ExtractJsonString(json, "officialSupportUrl");
            if (!string.IsNullOrEmpty(sup)) mf.OfficialSupportUrl = sup;
            string stk = ExtractJsonString(json, "officialStockVersion");
            if (!string.IsNullOrEmpty(stk)) mf.OfficialStockVersion = stk;

            // 解析 releases 数组中的对象
            int relIdx = json.IndexOf("\"releases\"", StringComparison.Ordinal);
            int rbIdx = json.IndexOf("\"rollback\"", StringComparison.Ordinal);
            if (relIdx >= 0)
            {
                string relPart = (rbIdx > relIdx) ? json.Substring(relIdx, rbIdx - relIdx) : json.Substring(relIdx);
                foreach (Match m in Regex.Matches(relPart, @"\{[^{}]*""version""[^{}]*\}"))
                {
                    var r = ParseReleaseObj(m.Value, baseDir);
                    if (!string.IsNullOrEmpty(r.Version)) mf.Releases.Add(r);
                }
                mf.Releases.Sort((a, b) => CompareVersion(b.Version, a.Version));
            }
            if (rbIdx >= 0)
            {
                var m = Regex.Match(json.Substring(rbIdx), @"\{[^{}]*""targetStockVersion""[^{}]*\}");
                if (m.Success)
                {
                    var rb = ParseReleaseObj(m.Value, baseDir);
                    rb.Version = ExtractJsonString(m.Value, "targetStockVersion");
                    rb.Type = "rollback";
                    mf.Rollback = rb;
                }
            }
            return mf;
        }

        static FirmwareRelease ParseReleaseObj(string obj, string baseDir)
        {
            var r = new FirmwareRelease
            {
                Version = ExtractJsonString(obj, "version"),
                Title = ExtractJsonString(obj, "title"),
                Date = ExtractJsonString(obj, "date"),
                Type = ExtractJsonString(obj, "type"),
                FileName = ExtractJsonString(obj, "file"),
                ExpectedSha256 = ExtractJsonString(obj, "sha256")
            };
            var nm = Regex.Match(obj, @"""notes""\s*:\s*\[([^\]]*)\]");
            if (nm.Success)
            {
                foreach (Match sm in Regex.Matches(nm.Groups[1].Value, @"""((?:\\.|[^""])*)"""))
                    r.Notes.Add(Regex.Unescape(sm.Groups[1].Value));
            }
            if (!string.IsNullOrEmpty(r.FileName))
            {
                string p = Path.Combine(baseDir, r.FileName);
                r.ResolvedPath = p;
                bool isVfw = r.FileName.EndsWith(".vfw", StringComparison.OrdinalIgnoreCase) && VfwCryptoV4.IsValidVfwFile(p);
                r.FileExists = isVfw;
                if (isVfw)
                {
                    if (!string.IsNullOrEmpty(r.ExpectedSha256))
                        r.Sha256Valid = ComputeSha256(p).Equals(r.ExpectedSha256, StringComparison.OrdinalIgnoreCase);
                    else
                        r.Sha256Valid = true;
                }
            }
            return r;
        }

        static string ExtractJsonString(string json, string key)
        {
            var m = Regex.Match(json, @"""" + Regex.Escape(key) + @"""\s*:\s*""((?:\\.|[^""])*)""");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : "";
        }

        public static string ComputeSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(filePath))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
        }

        /// <summary>
        /// 从 manifest.Releases 中查找“上一正式稳定版”（严格低于最新条目且文件存在、SHA-256 校验通过的最高版本）。
        /// 常规单版本清单仅含当前最新版时返回 null，固件页自动隐藏可选回退按钮，不占用包体。
        /// </summary>
        public static FirmwareRelease FindPreviousStableRelease(FirmwareManifest mf)
        {
            if (mf == null || mf.Releases == null || mf.Releases.Count < 2) return null;
            FirmwareRelease latest = mf.Releases[0];
            FirmwareRelease best = null;
            for (int i = 1; i < mf.Releases.Count; i++)
            {
                var r = mf.Releases[i];
                if (r == null || string.IsNullOrEmpty(r.Version)) continue;
                if (CompareVersion(r.Version, latest.Version) >= 0) continue;
                if (best == null || CompareVersion(r.Version, best.Version) > 0)
                    best = r;
            }
            return best;
        }

        /// <summary>
        /// 通用「回到上一正式版」纯函数状态机（manifest 驱动，幂等可断点续接）：
        /// 仅当 manifest 附带上一正式版且安装包 SHA-256 有效时激活；每步失败停在安全态。
        /// </summary>
        public static ReturnToPreviousPlan PlanReturnToPreviousStable(
            string curFwVer,
            bool connected,
            ushort pid,
            FirmwareManifest mf,
            bool zh)
        {
            var plan = new ReturnToPreviousPlan();
            if (mf == null)
            {
                plan.Action = ReturnToPreviousAction.Unavailable;
                return plan;
            }
            var target = FindPreviousStableRelease(mf);
            var rb = mf.Rollback;
            plan.TargetStable = target;
            plan.RollbackToStock = rb;

            if (target == null || !target.FileExists || !target.Sha256Valid)
            {
                plan.Action = ReturnToPreviousAction.Unavailable;
                plan.Message = zh
                    ? "当前固件包未附带上一正式版安装包（如需回退，请先用「撤销更新」回滚至原厂 1.04.01，再刷入目标版本）。"
                    : "No previous stable updater bundled in manifest (use Stock Rollback to 1.04.01 first).";
                return plan;
            }
            if (!connected || string.IsNullOrEmpty(curFwVer) || curFwVer == "-")
            {
                plan.Action = ReturnToPreviousAction.Blocked;
                plan.Message = zh
                    ? "未检测到在线鼠标。请用 USB 有线直连鼠标（PID 0x00E5）并点击右上角「刷新」后重试。"
                    : "No online mouse detected. Connect via USB cable (00E5) and click Scan.";
                return plan;
            }
            int cmpTarget = CompareVersion(curFwVer, target.Version);
            if (cmpTarget == 0)
            {
                plan.Action = ReturnToPreviousAction.AlreadyTarget;
                plan.Message = string.Format(zh
                    ? "当前鼠标已经是目标正式版固件 v{0}，无需再刷。"
                    : "Mouse is already running v{0}.", target.Version);
                return plan;
            }
            if (pid != 0x00E5)
            {
                plan.Action = ReturnToPreviousAction.Blocked;
                plan.Message = zh
                    ? "当前检测到的是无线接收器 (00E6)。刷写鼠标固件必须使用 USB 有线直连 (00E5)。"
                    : "Wireless dongle (00E6) detected. Connect via USB cable (00E5) first.";
                return plan;
            }
            if (CompareVersion(curFwVer, "1.04.01") == 0)
            {
                plan.Action = ReturnToPreviousAction.SkipRollbackFlashTarget;
                plan.Message = string.Format(zh
                    ? "检测到鼠标已在原厂 v1.04.01，将自动跳过回滚步骤，直接启动 v{0} 更新器。"
                    : "Mouse is already on stock v1.04.01 — launching v{0} directly.", target.Version);
                return plan;
            }
            if (cmpTarget < 0)
            {
                plan.Action = ReturnToPreviousAction.DirectUpgradeTarget;
                plan.Message = string.Format(zh
                    ? "当前固件 v{0} 低于 v{1}，将清槽后直接升级至 v{1}。"
                    : "Current FW v{0} < v{1} — clearing slot and upgrading directly.", curFwVer, target.Version);
                return plan;
            }
            if (rb == null || !rb.FileExists || !rb.Sha256Valid)
            {
                plan.Action = ReturnToPreviousAction.Blocked;
                plan.Message = zh
                    ? "缺少原厂回滚包或其 SHA-256 校验未通过，无法执行降级回归。"
                    : "Stock rollback updater missing or SHA-256 invalid.";
                return plan;
            }
            plan.Action = ReturnToPreviousAction.FullThreeStep;
            plan.Message = string.Format(zh
                ? "将从 v{0} 安全回归至上一正式版 v{1}：① 清空 8B 持久槽 → ② 回滚原厂 1.04.01 → ③ 核实读到 1.04.01 后刷入 v{1}。"
                : "Safe 3-step return from v{0} to v{1}: 1) Clear 8B slot -> 2) Rollback to 1.04.01 -> 3) Verify 1.04.01 & flash v{1}.",
                curFwVer, target.Version);
            return plan;
        }

        public static bool LaunchUpdaterElevated(FirmwareRelease rel, out string err)
        {
            return LaunchUpdaterElevated(rel, null, out err);
        }

        /// <summary>
        /// 仅限 7/7 原厂正品硬件白名单通过后调用：将 .vfw 解密释放至 %TEMP% 隐藏临时文件并管理员提权启动，
        /// 后台等待更新器退出后立刻销毁临时明文 .exe，并通过回调触发刷后自动销毁新固件包只留回滚包。
        /// </summary>
        public static bool LaunchUpdaterElevated(FirmwareRelease rel, Action<bool, int, double, string> onClosed, out string err)
        {
            err = "";
            if (rel == null || string.IsNullOrEmpty(rel.ResolvedPath) || !File.Exists(rel.ResolvedPath))
            {
                err = "找不到加密固件包 (.vfw)，请点击「导入官方包生成固件」生成后再刷写。";
                return false;
            }
            if (!rel.ResolvedPath.EndsWith(".vfw", StringComparison.OrdinalIgnoreCase) || !VfwCryptoV4.IsValidVfwFile(rel.ResolvedPath))
            {
                err = "安全拦截：仅允许通过驱动启动受保护的加密固件包 (.vfw)！";
                return false;
            }
            if (!string.IsNullOrEmpty(rel.ExpectedSha256))
            {
                string actual = ComputeSha256(rel.ResolvedPath);
                if (!actual.Equals(rel.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    err = "安全拦截：加密固件包 SHA-256 校验不匹配，已阻止运行！";
                    return false;
                }
            }
            int removed, remaining;
            CleanAllUpdaterTempResidue(null, out removed, out remaining);

            string tmpExe = VfwCryptoV4.DecryptVfwToHiddenTempExe(rel.ResolvedPath, out err);
            if (string.IsNullOrEmpty(tmpExe)) return false;

            string runDir;
            Process proc;
            DateTime tStart = DateTime.UtcNow;
            if (!ExtractInnerUpdaterAndLaunch(tmpExe, "vc4_run_", out runDir, out proc, out err))
            {
                SecureDeleteFileWithRetry(tmpExe);
                return false;
            }

            string capturedDir = runDir;
            string capturedTmp = tmpExe;
            string capturedSrc = rel.ResolvedPath;
            bool isRollback = string.Equals(rel.Type, "rollback", StringComparison.OrdinalIgnoreCase);

            ThreadPool.QueueUserWorkItem(_ => {
                int exitCode = -1;
                double elapsedSec = 0;
                try
                {
                    if (proc != null)
                    {
                        proc.WaitForExit();
                        try { exitCode = proc.ExitCode; } catch { }
                        try { proc.Dispose(); } catch { }
                    }
                    elapsedSec = (DateTime.UtcNow - tStart).TotalSeconds;
                }
                catch { }
                finally
                {
                    ShredAndDeleteDirectory(capturedDir);
                    SecureDeleteFileWithRetry(capturedTmp);
                    int c1, c2;
                    CleanAllUpdaterTempResidue(capturedTmp, out c1, out c2);
                }
                if (onClosed != null)
                {
                    try { onClosed(!isRollback, exitCode, elapsedSec, capturedSrc); } catch { }
                }
            });
            return true;
        }

        /// <summary>
        /// 刷完新固件后彻底销毁所有自定义新固件包（.vfw 及遗留裸 .exe），严格保留原厂无损回滚包 (.vfw) 并刷新 manifest。
        /// </summary>
        public static int DeleteCustomFirmwareKeepRollback(string hintFileOrDir)
        {
            int deleted = 0;
            var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!string.IsNullOrEmpty(hintFileOrDir))
                {
                    if (File.Exists(hintFileOrDir))
                    {
                        string fn = Path.GetFileName(hintFileOrDir);
                        if (fn.IndexOf("Rollback", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            if (SecureDeleteFileWithRetry(hintFileOrDir)) deleted++;
                        }
                        dirs.Add(Path.GetDirectoryName(hintFileOrDir));
                    }
                    else if (Directory.Exists(hintFileOrDir)) dirs.Add(hintFileOrDir);
                }
                string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "patched");
                if (Directory.Exists(p)) dirs.Add(p);
            }
            catch { }

            foreach (string d in dirs)
            {
                if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) continue;
                string rbVfwFound = null;
                try
                {
                    foreach (string f in Directory.GetFiles(d, "*.vfw", SearchOption.TopDirectoryOnly))
                    {
                        string fn = Path.GetFileName(f);
                        if (fn.IndexOf("Rollback", StringComparison.OrdinalIgnoreCase) >= 0) { rbVfwFound = f; continue; }
                        if (SecureDeleteFileWithRetry(f)) deleted++;
                    }
                    foreach (string f in Directory.GetFiles(d, "*livehook*.exe", SearchOption.TopDirectoryOnly))
                    {
                        if (Path.GetFileName(f).IndexOf("Rollback", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (SecureDeleteFileWithRetry(f)) deleted++;
                    }
                    if (!string.IsNullOrEmpty(rbVfwFound) && File.Exists(rbVfwFound))
                    {
                        V4EmbeddedPatchBuilder.WriteSealedManifest(d, null, rbVfwFound);
                    }
                }
                catch { }
            }
            return deleted;
        }

        public static int AutoPurgeInstalledFirmwareIfCurrent(string curFwVer, FirmwareManifest mf)
        {
            if (string.IsNullOrEmpty(curFwVer) || curFwVer == "-" || mf == null || mf.Releases == null) return 0;
            int deleted = 0;
            for (int i = 0; i < mf.Releases.Count; i++)
            {
                var r = mf.Releases[i];
                if (r == null || !r.FileExists || string.Equals(r.Type, "rollback", StringComparison.OrdinalIgnoreCase)) continue;
                if (CompareVersion(curFwVer, r.Version) >= 0)
                    deleted += DeleteCustomFirmwareKeepRollback(r.ResolvedPath);
            }
            return deleted;
        }

        /// <summary>
        /// 绕过雷蛇外层 SFX.exe（既强制 UAC 提权，又在 %TEMP% 根目录自删崩溃）的缺陷：
        /// 直接提取内嵌 ZIP 到独立子目录并启动内层免管理员 (asInvoker) 官方更新器 WirelessCustomerFWUNew.exe。
        /// </summary>
        static bool ExtractInnerUpdaterAndLaunch(string sfxExePath, string runDirPrefix, out string runDir, out Process proc, out string err)
        {
            runDir = "";
            proc = null;
            err = "";
            try
            {
                byte[] sfxBytes = File.ReadAllBytes(sfxExePath);
                int zipOff = FindEmbeddedZipOffset(sfxBytes);
                runDir = Path.Combine(Path.GetTempPath(), runDirPrefix + Guid.NewGuid().ToString("N").Substring(0, 10));
                Directory.CreateDirectory(runDir);
                string rootWithSep = Path.GetFullPath(runDir);
                if (!rootWithSep.EndsWith("\\", StringComparison.Ordinal)) rootWithSep += "\\";

                string innerExe = null;
                if (zipOff >= 0 && zipOff < sfxBytes.Length - 32)
                {
                    using (var ms = new MemoryStream(sfxBytes, zipOff, sfxBytes.Length - zipOff, false))
                    using (var za = new ZipArchive(ms, ZipArchiveMode.Read))
                    {
                        foreach (var entry in za.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.FullName)) continue;
                            if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal)) continue;
                            string relPath = entry.FullName.Replace('/', '\\').TrimStart('\\');
                            string outPath = Path.GetFullPath(Path.Combine(runDir, relPath));
                            if (!outPath.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase)) continue;
                            string parent = Path.GetDirectoryName(outPath);
                            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                            using (var src = entry.Open())
                            using (var dst = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None))
                            {
                                src.CopyTo(dst);
                            }
                            if (string.Equals(Path.GetFileName(outPath), "WirelessCustomerFWUNew.exe", StringComparison.OrdinalIgnoreCase))
                                innerExe = outPath;
                        }
                    }
                    if (string.IsNullOrEmpty(innerExe))
                    {
                        foreach (string cand in Directory.GetFiles(runDir, "*.exe", SearchOption.TopDirectoryOnly))
                        {
                            if (!string.Equals(Path.GetFileName(cand), "SFX.exe", StringComparison.OrdinalIgnoreCase))
                            {
                                innerExe = cand;
                                break;
                            }
                        }
                    }
                }

                if (!string.IsNullOrEmpty(innerExe) && File.Exists(innerExe))
                {
                    ShredAndDeleteFile(sfxExePath);
                    try
                    {
                        proc = Process.Start(new ProcessStartInfo
                        {
                            FileName = innerExe,
                            WorkingDirectory = runDir,
                            UseShellExecute = false
                        });
                        return true;
                    }
                    catch (System.ComponentModel.Win32Exception wex)
                    {
                        if (wex.NativeErrorCode == 740)
                        {
                            proc = Process.Start(new ProcessStartInfo
                            {
                                FileName = innerExe,
                                WorkingDirectory = runDir,
                                Verb = "runas",
                                UseShellExecute = true
                            });
                            return true;
                        }
                        throw;
                    }
                }

                string fallbackExe = Path.Combine(runDir, Path.GetFileName(sfxExePath));
                File.Copy(sfxExePath, fallbackExe, true);
                ShredAndDeleteFile(sfxExePath);
                try
                {
                    proc = Process.Start(new ProcessStartInfo
                    {
                        FileName = fallbackExe,
                        WorkingDirectory = runDir,
                        UseShellExecute = true
                    });
                    return true;
                }
                catch (System.ComponentModel.Win32Exception wex)
                {
                    if (wex.NativeErrorCode == 740)
                    {
                        proc = Process.Start(new ProcessStartInfo
                        {
                            FileName = fallbackExe,
                            WorkingDirectory = runDir,
                            Verb = "runas",
                            UseShellExecute = true
                        });
                        return true;
                    }
                    throw;
                }
            }
            catch (Exception ex)
            {
                ShredAndDeleteDirectory(runDir);
                runDir = "";
                err = "启动更新程序失败：" + ex.Message;
                return false;
            }
        }

        static int FindEmbeddedZipOffset(byte[] data)
        {
            if (data == null || data.Length < 64) return -1;
            int start = data.Length > 0x10000 ? 0x10000 : 0;
            for (int i = start; i <= data.Length - 4; i++)
                if (data[i] == 0x50 && data[i + 1] == 0x4B && data[i + 2] == 0x03 && data[i + 3] == 0x04)
                    return i;
            for (int i = 0; i < start && i <= data.Length - 4; i++)
                if (data[i] == 0x50 && data[i + 1] == 0x4B && data[i + 2] == 0x03 && data[i + 3] == 0x04)
                    return i;
            return -1;
        }

        public static void ShredAndDeleteDirectory(string dirPath)
        {
            if (string.IsNullOrEmpty(dirPath) || !Directory.Exists(dirPath)) return;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                try
                {
                    if (!Directory.Exists(dirPath)) return;
                    foreach (string f in Directory.GetFiles(dirPath, "*", SearchOption.AllDirectories))
                    {
                        string ext = Path.GetExtension(f);
                        if (string.Equals(ext, ".resources", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ext, ".bin", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ext, ".hex", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ext, ".enc", StringComparison.OrdinalIgnoreCase))
                        {
                            ShredAndDeleteFile(f);
                        }
                        else
                        {
                            try { ClearReadOnly(f); File.Delete(f); } catch { }
                        }
                    }
                    foreach (string subDir in Directory.GetDirectories(dirPath, "*", SearchOption.AllDirectories))
                        ClearDirReadOnly(subDir);
                    ClearDirReadOnly(dirPath);
                    Directory.Delete(dirPath, true);
                    return;
                }
                catch { Thread.Sleep(250); }
            }
        }

        /// <summary>
        /// 一键无痕刷机：直接解包并拉起内层免管理员官方更新器，关闭瞬间立刻随机字节覆写粉碎销毁运行目录，完全无痕不可读！
        /// </summary>
        public static bool LaunchOneShotTempUpdaterAndShred(string tempExePath, Action<int, double> onClosed, out string err)
        {
            err = "";
            if (string.IsNullOrEmpty(tempExePath) || !File.Exists(tempExePath))
            {
                err = "更新程序准备失败，请重试。";
                return false;
            }
            int removed, remaining;
            CleanAllUpdaterTempResidue(null, out removed, out remaining, tempExePath);

            string runDir;
            Process proc;
            DateTime tStart = DateTime.UtcNow;
            if (!ExtractInnerUpdaterAndLaunch(tempExePath, "vc4_run_", out runDir, out proc, out err))
            {
                ShredAndDeleteFile(tempExePath);
                return false;
            }

            string capturedDir = runDir;
            string capturedTmp = tempExePath;
            ThreadPool.QueueUserWorkItem(_ => {
                int exitCode = -1;
                double elapsedSec = 0;
                try
                {
                    if (proc != null)
                    {
                        proc.WaitForExit();
                        try { exitCode = proc.ExitCode; } catch { }
                        try { proc.Dispose(); } catch { }
                    }
                    elapsedSec = (DateTime.UtcNow - tStart).TotalSeconds;
                }
                catch { }
                finally
                {
                    ShredAndDeleteDirectory(capturedDir);
                    ShredAndDeleteFile(capturedTmp);
                    int c1, c2;
                    CleanAllUpdaterTempResidue(capturedTmp, out c1, out c2);
                }
                if (onClosed != null) { try { onClosed(exitCode, elapsedSec); } catch { } }
            });
            return true;
        }

        /// <summary>随机字节全覆盖 + 截断 0B + 随机改名 + 删除（防数据恢复，完全无痕不可读）。</summary>
        public static bool ShredAndDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                try
                {
                    if (!File.Exists(path)) return true;
                    ClearReadOnly(path);
                    File.SetAttributes(path, FileAttributes.Normal);
                    long len = new FileInfo(path).Length;
                    if (len > 0 && len <= 64 * 1024 * 1024)
                    {
                        byte[] noise = new byte[65536];
                        using (var rng = RandomNumberGenerator.Create())
                        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
                        {
                            long left = len;
                            while (left > 0)
                            {
                                int chunk = (int)Math.Min(noise.Length, left);
                                rng.GetBytes(noise);
                                fs.Write(noise, 0, chunk);
                                left -= chunk;
                            }
                            fs.Flush(true);
                            fs.SetLength(0);
                        }
                    }
                    string dir = Path.GetDirectoryName(path);
                    string deadPath = Path.Combine(dir ?? Path.GetTempPath(), "del_" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".tmp");
                    try { File.Move(path, deadPath); File.Delete(deadPath); }
                    catch { File.Delete(path); }
                    return true;
                }
                catch { Thread.Sleep(250); }
            }
            return !File.Exists(path);
        }

        static bool SecureDeleteFileWithRetry(string path)
        {
            return ShredAndDeleteFile(path);
        }

        /// <summary>
        /// 清理雷蛇固件 SFX 更新器在 %TEMP% 的全部只读残留（.exe / .zip / 临时目录），
        /// 并清除程序目录、patched 目录、桌面及指定路径下更新器源文件的只读属性，避免下次副本再次继承只读。
        /// </summary>
        public static void CleanAllUpdaterTempResidue(string extraTargetPath, out int removedCount, out int remainingCount)
        {
            CleanAllUpdaterTempResidue(extraTargetPath, out removedCount, out remainingCount, null);
        }

        public static void CleanAllUpdaterTempResidue(string extraTargetPath, out int removedCount, out int remainingCount, string preserveFilePath)
        {
            removedCount = 0;
            remainingCount = 0;
            string keepFull = string.IsNullOrEmpty(preserveFilePath) ? "" : Path.GetFullPath(preserveFilePath);
            try
            {
                // 1. 清除源更新器 .exe 的只读属性（避免 SFX 复制到 %TEMP% 时继承 ReadOnly）
                var sourceDirs = new List<string>();
                try
                {
                    string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                    if (!string.IsNullOrEmpty(exeDir))
                    {
                        sourceDirs.Add(exeDir);
                        string patchedDir = Path.Combine(exeDir, "patched");
                        if (Directory.Exists(patchedDir)) sourceDirs.Add(patchedDir);
                    }
                }
                catch { }
                try
                {
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    if (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop)) sourceDirs.Add(desktop);
                }
                catch { }

                if (!string.IsNullOrEmpty(extraTargetPath) && File.Exists(extraTargetPath))
                {
                    ClearReadOnly(extraTargetPath);
                }
                foreach (string sdir in sourceDirs)
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(sdir, "ViperV4Pro_00E600E5_FirmwareUpdater_*.exe", SearchOption.TopDirectoryOnly))
                            ClearReadOnly(f);
                    }
                    catch { }
                }

                // 2. 清理 %TEMP% 下所有 ViperV4Pro_00E600E5_FirmwareUpdater_* 及 extraTargetPath 同名临时残留
                string tempDir = Path.GetTempPath();
                var targetFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var targetDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                try
                {
                    foreach (string f in Directory.GetFiles(tempDir, "vc4_fw_*.exe")) targetFiles.Add(f);
                    foreach (string f in Directory.GetFiles(tempDir, "vc4_fw_*.zip")) targetFiles.Add(f);
                    foreach (string f in Directory.GetFiles(tempDir, "vc4_oneshot_*.exe")) targetFiles.Add(f);
                    foreach (string f in Directory.GetFiles(tempDir, "vc4_oneshot_*.zip")) targetFiles.Add(f);
                    foreach (string d in Directory.GetDirectories(tempDir, "vc4_*")) targetDirs.Add(d);
                    foreach (string f in Directory.GetFiles(tempDir, "ViperV4Pro_00E600E5_FirmwareUpdater_*.exe")) targetFiles.Add(f);
                    foreach (string f in Directory.GetFiles(tempDir, "ViperV4Pro_00E600E5_FirmwareUpdater_*.zip")) targetFiles.Add(f);
                    foreach (string d in Directory.GetDirectories(tempDir, "ViperV4Pro_00E600E5_FirmwareUpdater_*")) targetDirs.Add(d);
                }
                catch { }

                if (!string.IsNullOrEmpty(extraTargetPath))
                {
                    string baseName = Path.GetFileNameWithoutExtension(extraTargetPath);
                    if (!string.IsNullOrEmpty(baseName))
                    {
                        string fExe = Path.Combine(tempDir, baseName + ".exe");
                        string fZip = Path.Combine(tempDir, baseName + ".zip");
                        string dDir = Path.Combine(tempDir, baseName);
                        if (File.Exists(fExe)) targetFiles.Add(fExe);
                        if (File.Exists(fZip)) targetFiles.Add(fZip);
                        if (Directory.Exists(dDir)) targetDirs.Add(dDir);
                    }
                }

                foreach (string f in targetFiles)
                {
                    if (!File.Exists(f)) continue;
                    if (!string.IsNullOrEmpty(keepFull) && string.Equals(Path.GetFullPath(f), keepFull, StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        ClearReadOnly(f);
                        File.Delete(f);
                        removedCount++;
                    }
                    catch
                    {
                        if (File.Exists(f)) remainingCount++;
                    }
                }

                foreach (string d in targetDirs)
                {
                    if (!Directory.Exists(d)) continue;
                    if (!string.IsNullOrEmpty(keepFull) && string.Equals(Path.GetFullPath(d), keepFull, StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        ShredAndDeleteDirectory(d);
                        if (!Directory.Exists(d)) removedCount++; else remainingCount++;
                    }
                    catch
                    {
                        if (Directory.Exists(d)) remainingCount++;
                    }
                }
            }
            catch { }
        }

        static void ClearReadOnly(string filePath)
        {
            try
            {
                var attr = File.GetAttributes(filePath);
                if ((attr & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(filePath, attr & ~FileAttributes.ReadOnly);
            }
            catch { }
        }

        static void ClearDirReadOnly(string dirPath)
        {
            try
            {
                var di = new DirectoryInfo(dirPath);
                if ((di.Attributes & FileAttributes.ReadOnly) != 0)
                    di.Attributes = di.Attributes & ~FileAttributes.ReadOnly;
            }
            catch { }
        }
    }

    /// <summary>
    /// 驱动内置 V4 Pro 离线加密固件生成器（零黑框、原厂 Suit2.bin SHA-256 强验 + 静态反汇编验真 + 加密输出 .vfw）
    /// </summary>
    public static class V4EmbeddedPatchBuilder
    {
        public const string FW_VER_STR = "1.13.00";
        const byte FW_VER_MAJOR = 1;
        const byte FW_VER_MINOR = 13;
        const byte FW_VER_PATCH = 0;
        public const string RB_VER_STR = "1.99.00";
        const string STOCK_SUIT2_SHA256 = "C12937F2C9CFBE85CE1775F900EB80E029B213A07C1CA299E132245C03CE6BB4";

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

        /// <summary>
        /// 一步式无痕直刷打包：新固件绝不落地任何用户目录，直接写入 %TEMP% 一次性隐藏临时文件待运行后随机覆写焚烧；
        /// 同时仅将 100% 原厂无损回滚包加密保存为 .vfw 并更新精简 manifest（只留回滚包）。
        /// </summary>
        public static void BuildOneShotFlashAndSealRollback(string stockExe, string rollbackDir, out string tempFlashExe, out string rbVfwPath)
        {
            if (string.IsNullOrEmpty(stockExe) || !File.Exists(stockExe))
                throw new Exception("未找到所选的雷蛇官方 v1.04.01_r1 原厂更新器。");

            Directory.CreateDirectory(rollbackDir);
            string tmpDir = Path.Combine(Path.GetTempPath(), "vc4_bld_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tmpDir);
            try
            {
                string stockRes = Path.Combine(tmpDir, "DeviceUpdater.resources");
                string stockSuit2 = Path.Combine(tmpDir, "Suit2.bin");
                string patchedSuit2 = Path.Combine(tmpDir, "Suit2_v" + FW_VER_STR + "_persist.bin");
                string patchedRes = Path.Combine(tmpDir, "DeviceUpdater_v" + FW_VER_STR + ".resources");
                string rollbackRes = Path.Combine(tmpDir, "DeviceUpdater_v" + RB_VER_STR + "_Rollback.resources");
                string tmpRbExe = Path.Combine(tmpDir, "rb.exe");

                ExtractFromStockUpdater(stockExe, stockRes, stockSuit2);
                byte[] suit2 = File.ReadAllBytes(stockSuit2);
                VerifyStockSuit2(suit2);

                uint applyAndSleepRt;
                uint[] modeDispatchRts;
                byte[] payload = AssemblePayload(PAYLOAD_RT_ADDR, out applyAndSleepRt, out modeDispatchRts);
                if ((payload.Length & 3) != 0) throw new Exception("Payload must be 4-byte aligned");

                suit2[CMD86_TBH_OFF] = 0x94;
                suit2[CMD86_TBH_OFF + 1] = 0x00;

                byte[] tramp = EncodeBW(CMD8E_RT_ADDR, PAYLOAD_RT_ADDR);
                Array.Copy(tramp, 0, suit2, CMD8E_OFF, 4);
                for (int i = 4; i < 12; i += 2) { suit2[CMD8E_OFF + i] = 0x00; suit2[CMD8E_OFF + i + 1] = 0xBF; }

                foreach (uint callRt in MODE_SLEEP_CALLS)
                {
                    int off = (int)(callRt - FLASH_BASE);
                    bool isBl;
                    uint origTgt = DecodeBranch32(callRt, BitConverter.ToUInt16(suit2, off), BitConverter.ToUInt16(suit2, off + 2), out isBl);
                    if (!isBl || origTgt != ADDR_SENSOR_SLEEP)
                        throw new Exception(string.Format("Expected bl sensor_sleep at 0x{0:X8}, got 0x{1:X8}", callRt, origTgt));
                    Array.Copy(EncodeBL(callRt, applyAndSleepRt), 0, suit2, off, 4);
                }

                for (int ci = 0; ci < MODE_CALL_SITES.GetLength(0); ci++)
                {
                    uint callRt = MODE_CALL_SITES[ci, 0];
                    int mIdx = (int)MODE_CALL_SITES[ci, 1];
                    int off = (int)(callRt - FLASH_BASE);
                    bool isBl;
                    uint origTgt = DecodeBranch32(callRt, BitConverter.ToUInt16(suit2, off), BitConverter.ToUInt16(suit2, off + 2), out isBl);
                    if (!isBl || origTgt != MODE_ENTRIES[mIdx])
                        throw new Exception(string.Format("Expected bl Mode[{0}] at 0x{1:X8}", mIdx, callRt));
                    Array.Copy(EncodeBL(callRt, modeDispatchRts[mIdx]), 0, suit2, off, 4);
                }

                suit2[DEVVER_OFF + 0] = FW_VER_MAJOR;
                suit2[DEVVER_OFF + 1] = FW_VER_MINOR;
                suit2[DEVVER_OFF + 2] = FW_VER_PATCH;
                suit2[DEVVER_OFF + 3] = 0x00;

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
                VerifyPatchedSuit2(suit2, payload.Length, applyAndSleepRt, modeDispatchRts);

                BuildResources(stockRes, patchedSuit2, patchedRes, FW_VER_STR);
                BuildResources(stockRes, stockSuit2, rollbackRes, RB_VER_STR);

                tempFlashExe = Path.Combine(Path.GetTempPath(), "vc4_oneshot_" + Guid.NewGuid().ToString("N").Substring(0, 10) + ".exe");
                RepackUpdater(stockExe, patchedRes, tempFlashExe);
                VerifyUpdater(stockExe, tempFlashExe, patchedSuit2, FW_VER_STR);
                try { File.SetAttributes(tempFlashExe, FileAttributes.Hidden | FileAttributes.Temporary); } catch { }

                RepackUpdater(stockExe, rollbackRes, tmpRbExe);
                VerifyUpdater(stockExe, tmpRbExe, stockSuit2, RB_VER_STR);
                rbVfwPath = Path.Combine(rollbackDir, "ViperV4Pro_v" + RB_VER_STR + "_StockRollback.vfw");
                VfwCryptoV4.EncryptBytesToVfw(File.ReadAllBytes(tmpRbExe), rbVfwPath);

                // 仅登记原厂回滚包，绝不留任何新固件文件在用户目录
                WriteSealedManifest(rollbackDir, null, rbVfwPath);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tmpDir))
                    {
                        foreach (string f in Directory.GetFiles(tmpDir, "*", SearchOption.AllDirectories))
                            FirmwareManager.ShredAndDeleteFile(f);
                        Directory.Delete(tmpDir, true);
                    }
                }
                catch { }
            }
        }

        public static void BuildEncryptedPackages(string stockExe, string outDir, out string fwVfwPath, out string rbVfwPath)
        {
            if (string.IsNullOrEmpty(stockExe) || !File.Exists(stockExe))
                throw new Exception("未找到所选的雷蛇官方 v1.04.01_r1 原厂更新器。");

            Directory.CreateDirectory(outDir);
            string tmpDir = Path.Combine(Path.GetTempPath(), "vc4_bld_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tmpDir);
            try
            {
                string stockRes = Path.Combine(tmpDir, "DeviceUpdater.resources");
                string stockSuit2 = Path.Combine(tmpDir, "Suit2.bin");
                string patchedSuit2 = Path.Combine(tmpDir, "Suit2_v" + FW_VER_STR + "_persist.bin");
                string patchedRes = Path.Combine(tmpDir, "DeviceUpdater_v" + FW_VER_STR + ".resources");
                string rollbackRes = Path.Combine(tmpDir, "DeviceUpdater_v" + RB_VER_STR + "_Rollback.resources");
                string tmpLiveExe = Path.Combine(tmpDir, "live.exe");
                string tmpRbExe = Path.Combine(tmpDir, "rb.exe");

                ExtractFromStockUpdater(stockExe, stockRes, stockSuit2);
                byte[] suit2 = File.ReadAllBytes(stockSuit2);
                VerifyStockSuit2(suit2);

                uint applyAndSleepRt;
                uint[] modeDispatchRts;
                byte[] payload = AssemblePayload(PAYLOAD_RT_ADDR, out applyAndSleepRt, out modeDispatchRts);
                if ((payload.Length & 3) != 0) throw new Exception("Payload must be 4-byte aligned");

                suit2[CMD86_TBH_OFF] = 0x94;
                suit2[CMD86_TBH_OFF + 1] = 0x00;

                byte[] tramp = EncodeBW(CMD8E_RT_ADDR, PAYLOAD_RT_ADDR);
                Array.Copy(tramp, 0, suit2, CMD8E_OFF, 4);
                for (int i = 4; i < 12; i += 2) { suit2[CMD8E_OFF + i] = 0x00; suit2[CMD8E_OFF + i + 1] = 0xBF; }

                foreach (uint callRt in MODE_SLEEP_CALLS)
                {
                    int off = (int)(callRt - FLASH_BASE);
                    bool isBl;
                    uint origTgt = DecodeBranch32(callRt, BitConverter.ToUInt16(suit2, off), BitConverter.ToUInt16(suit2, off + 2), out isBl);
                    if (!isBl || origTgt != ADDR_SENSOR_SLEEP)
                        throw new Exception(string.Format("Expected bl sensor_sleep at 0x{0:X8}, got 0x{1:X8}", callRt, origTgt));
                    Array.Copy(EncodeBL(callRt, applyAndSleepRt), 0, suit2, off, 4);
                }

                for (int ci = 0; ci < MODE_CALL_SITES.GetLength(0); ci++)
                {
                    uint callRt = MODE_CALL_SITES[ci, 0];
                    int mIdx = (int)MODE_CALL_SITES[ci, 1];
                    int off = (int)(callRt - FLASH_BASE);
                    bool isBl;
                    uint origTgt = DecodeBranch32(callRt, BitConverter.ToUInt16(suit2, off), BitConverter.ToUInt16(suit2, off + 2), out isBl);
                    if (!isBl || origTgt != MODE_ENTRIES[mIdx])
                        throw new Exception(string.Format("Expected bl Mode[{0}] at 0x{1:X8}", mIdx, callRt));
                    Array.Copy(EncodeBL(callRt, modeDispatchRts[mIdx]), 0, suit2, off, 4);
                }

                suit2[DEVVER_OFF + 0] = FW_VER_MAJOR;
                suit2[DEVVER_OFF + 1] = FW_VER_MINOR;
                suit2[DEVVER_OFF + 2] = FW_VER_PATCH;
                suit2[DEVVER_OFF + 3] = 0x00;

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
                VerifyPatchedSuit2(suit2, payload.Length, applyAndSleepRt, modeDispatchRts);

                BuildResources(stockRes, patchedSuit2, patchedRes, FW_VER_STR);
                BuildResources(stockRes, stockSuit2, rollbackRes, RB_VER_STR);
                RepackUpdater(stockExe, patchedRes, tmpLiveExe);
                RepackUpdater(stockExe, rollbackRes, tmpRbExe);
                VerifyUpdater(stockExe, tmpLiveExe, patchedSuit2, FW_VER_STR);
                VerifyUpdater(stockExe, tmpRbExe, stockSuit2, RB_VER_STR);

                fwVfwPath = Path.Combine(outDir, "ViperV4Pro_v" + FW_VER_STR + "_Persist.vfw");
                rbVfwPath = Path.Combine(outDir, "ViperV4Pro_v" + RB_VER_STR + "_StockRollback.vfw");
                VfwCryptoV4.EncryptBytesToVfw(File.ReadAllBytes(tmpLiveExe), fwVfwPath);
                VfwCryptoV4.EncryptBytesToVfw(File.ReadAllBytes(tmpRbExe), rbVfwPath);

                WriteSealedManifest(outDir, fwVfwPath, rbVfwPath);
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }

        public static void WriteSealedManifest(string outDir, string liveVfwPath, string rbVfwPath)
        {
            string liveSha = (!string.IsNullOrEmpty(liveVfwPath) && File.Exists(liveVfwPath)) ? Sha256Hex(File.ReadAllBytes(liveVfwPath)) : "";
            string rbSha   = (!string.IsNullOrEmpty(rbVfwPath) && File.Exists(rbVfwPath)) ? Sha256Hex(File.ReadAllBytes(rbVfwPath)) : "";
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string relJson = "";
            if (!string.IsNullOrEmpty(liveSha))
            {
                relJson =
                    "    {\n" +
                    "      \"version\": \"" + FW_VER_STR + "\",\n" +
                    "      \"title\": \"v" + FW_VER_STR + " 全五档帧同步自由开关 + 16K 异步 + 掉电持久版\",\n" +
                    "      \"date\": \"" + today + "\",\n" +
                    "      \"type\": \"custom\",\n" +
                    "      \"file\": \"" + Path.GetFileName(liveVfwPath) + "\",\n" +
                    "      \"sha256\": \"" + liveSha + "\",\n" +
                    "      \"notes\": [\n" +
                    "        \"v1.13.00 统一帧同步架构：1K / 2K / 4K / 8K / 16K 全五档自由开关帧同步；\",\n" +
                    "        \"支持 16K 超频、独立传感器刷新率覆盖、死区/落地平滑微调与 8 字节板载掉电持久化；\",\n" +
                    "        \"严格保持 Mode E 原厂低功耗/充电状态机，拔线切换无线稳定零断触。\"\n" +
                    "      ]\n" +
                    "    }\n";
            }
            string json =
                "{\n" +
                "  \"channel\": \"ViperV4Pro-OpenConfig\",\n" +
                "  \"officialSupportUrl\": \"https://mysupport.razer.com/app/answers/detail/a_id/20803/\",\n" +
                "  \"officialStockVersion\": \"1.04.01\",\n" +
                "  \"releases\": [\n" +
                relJson +
                "  ],\n" +
                "  \"rollback\": {\n" +
                "    \"version\": \"" + RB_VER_STR + "\",\n" +
                "    \"targetStockVersion\": \"1.04.01\",\n" +
                "    \"title\": \"一键无损回滚雷蛇原厂 v1.04.01\",\n" +
                "    \"date\": \"" + today + "\",\n" +
                "    \"type\": \"rollback\",\n" +
                "    \"file\": \"" + (!string.IsNullOrEmpty(rbVfwPath) ? Path.GetFileName(rbVfwPath) : "ViperV4Pro_v1.99.00_StockRollback.vfw") + "\",\n" +
                "    \"sha256\": \"" + rbSha + "\",\n" +
                "    \"notes\": [\n" +
                "      \"内嵌与雷蛇官方 v1.04.01_r1 逐字节完全一致的原厂 Suit2.bin 鼠标固件镜像。\",\n" +
                "      \"随时可在驱动固件页一键无损恢复至出厂状态。\"\n" +
                "    ]\n" +
                "  }\n" +
                "}\n";
            File.WriteAllText(Path.Combine(outDir, "firmware_manifest.json"), json, new UTF8Encoding(false));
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
            emit16(0x602B); // str  r3, [r5, #0] (清零 0x04008BE4..8BE7: magic/flags/deadzone/landA)
            emit16(0x606B); // str  r3, [r5, #4] (清零 0x04008BE8..8BEB: landB/fpsOverride/reserved)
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
    
            // 6b) v1.13.00: 全五档（1K/2K/4K/8K/16K）帧同步关闭 (flags bit4 = 0x10) 与 16K 高频 (flags bit3 = 0x08)
            // 当前已在 bank 24；先检查 frameSyncOff，再严格核验 (b24:40==0x41, b24:41, b6:57) 配对，写入各档对应异步值
            emit16(0x2310); // movs r3, #0x10 (frameSyncOff)
            emit16(0x4233); // tst r3, r6
            br16("beq", "apc_chk_16k");
            emit16(0x4620); emit16(0x2140); emit16(0x466A); emitBL(ADDR_SENSOR_READ); // read b24:0x40
            emit16(0x9800); // ldr r0, [sp, #0]
            emit16(0xB2C0); // uxtb r0, r0
            emit16(0x2841); // cmp r0, #0x41 (仅在活动锁相运行态下切换为异步)
            br16("bne", "apc_fsoff_bail");
            emit16(0x4620); emit16(0x2141); emit16(0x466A); emitBL(ADDR_SENSOR_READ); // read b24:0x41
            emit16(0x9800); // ldr r0, [sp, #0]
            emit16(0xB2C7); // uxtb r7, r0 (暂存原 b24:41 档位: 0x11=8K, 0x12=4K, 0x13=2K, 0x14=1K)
            // 切到 bank 6 读 b6:0x57 核验与 Mode A..D 的精确配对（天然排除 Mode E 低电 0x0D 与异常态！）
            emit16(0x4620); emit16(0x217F); emit16(0x2206); emitBL(ADDR_SENSOR_WRITE); // bank 6
            emit16(0x4620); emit16(0x2157); emit16(0x466A); emitBL(ADDR_SENSOR_READ);  // read b6:0x57
            emit16(0x9800); // ldr r0, [sp, #0]
            emit16(0xB2C0); // uxtb r0, r0 (r0 = b6:0x57)
    
            // 核验 Mode A: b24:41==0x11 && b6:57==0x64（若 flags & 0x08 则升为 16K 异步 0x10）
            emit16(0x2F11); // cmp r7, #0x11
            br16("bne", "apc_fs_chk4k");
            emit16(0x2864); // cmp r0, #0x64
            br16("bne", "apc_fsoff_bail");
            emit16(0x2308); // movs r3, #0x08 (oc16k bit3)
            emit16(0x4233); // tst r3, r6
            br16("beq", "apc_fs_apply");
            emit16(0x2710); // movs r7, #0x10 (16K 异步：仅在 Mode A 8K 入口生效)
            br16("b", "apc_fs_apply");
    
            // 核验 Mode B: b24:41==0x12 && b6:57==0x32 (无线 4K)
            label("apc_fs_chk4k");
            emit16(0x2F12); // cmp r7, #0x12
            br16("bne", "apc_fs_chk2k");
            emit16(0x2832); // cmp r0, #0x32
            br16("bne", "apc_fsoff_bail");
            br16("b", "apc_fs_apply");
    
            // 核验 Mode C (0x13) / Mode D (0x14): 均要求 b6:57==0x19（严格区分 Mode E 的 0x0D）
            label("apc_fs_chk2k");
            emit16(0x2F13); // cmp r7, #0x13
            br16("beq", "apc_fs_chk19");
            emit16(0x2F14); // cmp r7, #0x14
            br16("bne", "apc_fsoff_bail");
            label("apc_fs_chk19");
            emit16(0x2819); // cmp r0, #0x19
            br16("bne", "apc_fsoff_bail");
    
            // 门禁通过：切回 bank 24，按标准异步序列写入本档位精确值（保留原 b6:57 不动）
            label("apc_fs_apply");
            emit16(0x4620); emit16(0x217F); emit16(0x2218); emitBL(ADDR_SENSOR_WRITE); // bank 24
            emit16(0x4620); emit16(0x2140); emit16(0x2200); emitBL(ADDR_SENSOR_WRITE); // b24:0x40 = 0x00
            emit16(0x4620); emit16(0x2141); emit16(0x463A); emitBL(ADDR_SENSOR_WRITE); // b24:0x41 = r7 (0x10/11/12/13/14)
            emit16(0x4620); emit16(0x2146); emit16(0x2200); emitBL(ADDR_SENSOR_WRITE); // b24:0x46 = 0x00
            emit16(0x4620); emit16(0x217F); emit16(0x2207); emitBL(ADDR_SENSOR_WRITE); // bank 7
            emit16(0x4620); emit16(0x2140); emit16(0x2241); emitBL(ADDR_SENSOR_WRITE); // b7:0x40 = 0x41
            emit16(0x4620); emit16(0x217F); emit16(0x2206); emitBL(ADDR_SENSOR_WRITE); // bank 6
            emit16(0x4620); emit16(0x2153); emit16(0x2201); emitBL(ADDR_SENSOR_WRITE); // b6:0x53 = 0x01
            emit16(0x4620); emit16(0x217F); emit16(0x2207); emitBL(ADDR_SENSOR_WRITE); // bank 7
            emit16(0x4620); emit16(0x2140); emit16(0x2240); emitBL(ADDR_SENSOR_WRITE); // b7:0x40 = 0x40
            label("apc_fsoff_bail");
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
    
            // Literal pool (4-byte aligned)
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
            Console.WriteLine("=== Static Verification of Suit2_v" + FW_VER_STR + "_persist.bin ===");
            foreach (uint callRt in MODE_SLEEP_CALLS)
            {
                int off = (int)(callRt - FLASH_BASE);
                bool isBl;
                uint tgt = DecodeBranch32(callRt, BitConverter.ToUInt16(s2, off), BitConverter.ToUInt16(s2, off + 2), out isBl);
                if (!isBl || tgt != modeHookRt) throw new Exception("Mode hook verify fail at 0x" + callRt.ToString("X8"));
            }
            Console.WriteLine("  All {0} Mode A..D exit hooks verified -> BL 0x{1:X8} (Mode E untouched)", MODE_SLEEP_CALLS.Length, modeHookRt);
    
            // 校验 payload 内的所有 32-bit BL/B.W 指向已知合法函数或内部标签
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
                                 tgt == ADDR_FLASH_SAVE || tgt == ADDR_MODE_A_8K || tgt == ADDR_MODE_B_4K ||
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
            if (p1 != ADDR_HANDLE_PTR || p2 != ADDR_PERSIST_SLOT) throw new Exception("Literal pool mismatch");
    
            uint imgSz = BitConverter.ToUInt32(s2, 12);
            int tlvOff = HDR_SIZE + (int)imgSz;
            byte[] sha256;
            using (var sha = SHA256.Create()) sha256 = sha.ComputeHash(s2, 0, tlvOff);
            for (int k = 0; k < 32; k++) if (s2[tlvOff + 8 + k] != sha256[k]) throw new Exception("TLV SHA mismatch");
            Console.WriteLine("  Payload verified: {0} bytes, {1} 32-bit branches, pool=[0x{2:X8}, 0x{3:X8}], MCUboot img_size=0x{4:X} TLV OK",
                payloadLen, extCalls, p1, p2, imgSz);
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
    
        // ======================== 6 项原厂正品 Viper V4 Pro 硬件白名单校验 ========================
    }
}
