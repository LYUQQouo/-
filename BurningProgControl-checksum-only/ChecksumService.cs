using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using BurningProgControl.Native;

namespace BurningProgControl;

/// <summary>
/// 只算 checksum：StartServiceSimple → 載入/建立工程 → GetChecksum → StopService。
/// 絕不呼叫 StartProject。
/// </summary>
internal sealed class ChecksumService
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetDllDirectory(string? lpPathName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibrary(string lpFileName);

    public void Run(
        string dllDirectory,
        string input,
        bool create,
        string chipInfo,
        string output,
        Action<string> log)
    {
        log("本工具只計算 checksum；絕不呼叫 StartProject。請先確認原廠服務無其他使用者。");
        log("");

        if (string.IsNullOrWhiteSpace(input))
            throw new ArgumentException("請先選擇輸入檔（APR / 韌體）。");

        input = input.Trim();
        if (!File.Exists(input))
        {
            throw new FileNotFoundException(
                "輸入檔案不存在。請用「瀏覽」重新選取實際存在的 APR／BIN／HEX。\n" +
                "常見原因：路徑在別台電腦（如 D:\\ClaudeProject\\…）、資料夾已搬移、或 OneDrive 未完成同步。\n" +
                $"檔案名稱: '{input}'",
                input);
        }

        var dllDir = NormalizeDir(dllDirectory);
        var dllPath = Path.Combine(dllDir, ProgCtrlNative.DllFileName);
        if (!Directory.Exists(dllDir) || !File.Exists(dllPath))
            throw new FileNotFoundException($"找不到 ProgCtrl.dll。請確認 DLL 目錄：{dllDir}", dllPath);

        if (!SetDllDirectory(dllDir))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "SetDllDirectory 失敗");
        if (LoadLibrary(dllPath) == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"LoadLibrary 失敗：{dllPath}");

        log($"DLL：{dllPath}");

        bool startedByUs = false;
        try
        {
            if (!ProgCtrlNative.CheckService())
            {
                log("啟動 StartServiceSimple（不掃描編程器）…");
                if (!ProgCtrlNative.StartServiceSimple())
                {
                    throw new InvalidOperationException(
                        "StartServiceSimple 失敗。請關閉其他 MultiAprog／Demo／本工具殘留程序後重試（工作管理員結束 MultiAprog.exe）。");
                }
                startedByUs = true;
            }
            else
            {
                log("偵測到原廠服務已在執行，沿用現有服務（不重複啟動）。");
            }

            if (create)
                CreateThenChecksum(input, chipInfo, output, log);
            else
                LoadExistingThenChecksum(input, chipInfo, output, log);
        }
        finally
        {
            if (startedByUs)
            {
                log("停止本次啟動的服務…");
                try { ProgCtrlNative.StopService(); } catch { /* ignore */ }
            }
        }
    }

    private static void LoadExistingThenChecksum(string aprPath, string chipInfo, string outputHint, Action<string> log)
    {
        log($"--- 載入 APR：{aprPath} ---");
        log("離線載入現有 Aprog 工程…");

        // 1) Aprog 工程優先 LoadProjectWithLot
        if (ProgCtrlNative.LoadProjectWithLot(aprPath))
        {
            WaitResultOk("LoadProjectWithLot", log);
            DumpChecksum(log);
            return;
        }

        var lotDetail = PeekResult();
        log($"LoadProjectWithLot 未受理（回傳 0）。GetResult={lotDetail}");

        // 2) 回退 LoadProject（僅適用 CreateProject 產出的工程）
        log("改試 LoadProject…");
        if (ProgCtrlNative.LoadProject(aprPath))
        {
            WaitResultOk("LoadProject", log);
            DumpChecksum(log);
            return;
        }

        var loadDetail = PeekResult();
        log($"LoadProject 亦失敗。GetResult={loadDetail}");

        // 3) 同目錄找韌體，必要時用 CreateProject 建暫存工程再取 checksum（不改原 APR）
        var firmware = FindSiblingFirmware(aprPath);
        var chip = string.IsNullOrWhiteSpace(chipInfo) ? GuessChipFromAprName(aprPath) : chipInfo.Trim();

        if (firmware == null)
        {
            throw new InvalidOperationException(
                "LoadProjectWithLot 未受理（回傳 0）。APR 可能引用舊 BIN 路徑，或裝置型號比對限制離線載入；不會自行修改原廠設定。\n\n" +
                "請任選一項後重試：\n" +
                "A. 把 APR 旁邊放上原始 BIN/HEX（與製作工程時相同檔名），或在 UI 改用「從韌體建立暫存工程算 checksum」。\n" +
                "B. 用 Aprog 在本機重新開啟該 APR，確認韌體路徑有效後另存。\n" +
                "C. 勾選 MultiAprog → Settings → MES → DemoEnable，再開一次本工具。\n" +
                $"同目錄未找到韌體。APR={aprPath}");
        }

        if (string.IsNullOrWhiteSpace(chip))
        {
            throw new InvalidOperationException(
                "LoadProjectWithLot 失敗，且無法自動推斷晶片資訊。\n" +
                $"已找到旁邊韌體：{firmware}\n" +
                "請在「晶片資訊」填入例如 {ChipName}{AdapterName}，再勾選「從韌體建立暫存工程」。");
        }

        log($"離線載入失敗；改以同目錄韌體建暫存工程取 checksum（不修改原 APR）。");
        log($"韌體：{firmware}");
        log($"晶片：{chip}");

        var tempApr = string.IsNullOrWhiteSpace(outputHint)
            ? Path.Combine(Path.GetTempPath(), "BurningProgControl_checksum_" + Guid.NewGuid().ToString("N") + ".apr")
            : outputHint.Trim();

        CreateThenChecksum(firmware, chip, tempApr, log);
    }

    private static void CreateThenChecksum(string dataFile, string chipInfo, string outputApr, Action<string> log)
    {
        if (!File.Exists(dataFile))
            throw new FileNotFoundException("韌體／資料檔不存在。", dataFile);
        if (string.IsNullOrWhiteSpace(chipInfo))
            throw new ArgumentException("建立工程需要晶片資訊，格式：{ChipName}{AdapterName}");

        if (string.IsNullOrWhiteSpace(outputApr))
            outputApr = Path.Combine(Path.GetTempPath(), "BurningProgControl_checksum_" + Guid.NewGuid().ToString("N") + ".apr");

        var outDir = Path.GetDirectoryName(outputApr);
        if (!string.IsNullOrEmpty(outDir))
            Directory.CreateDirectory(outDir);

        log($"--- 建立暫存工程：{outputApr} ---");
        log($"韌體：{dataFile}");
        log($"晶片：{chipInfo}");

        if (!ProgCtrlNative.CreateProject(outputApr, chipInfo.Trim(), dataFile, 1, 3 /* Program */))
            throw new InvalidOperationException("CreateProject 未受理（回傳 0）。");

        WaitResultOk("CreateProject", log);
        DumpChecksum(log);
    }

    private static void DumpChecksum(Action<string> log)
    {
        var buf = new byte[8];
        if (!ProgCtrlNative.GetChecksum(buf))
            throw new InvalidOperationException("GetChecksum 失敗。");

        ulong value = 0;
        for (int i = 0; i < 8; i++)
            value |= (ulong)buf[i] << (8 * i);

        // 常見顯示為低位有效的 hex（去掉前導 0）
        var compact = value.ToString("X").TrimStart('0');
        if (string.IsNullOrEmpty(compact)) compact = "0";

        log($"Checksum (8-byte LE) = 0x{value:X16}");
        log($"Checksum (顯示常用) = {compact}");

        var ext = new StringBuilder(4096);
        if (ProgCtrlNative.GetChecksumExtJson(ext, ext.Capacity))
            log("ChecksumExt: " + Truncate(ext.ToString(), 800));

        var info = new StringBuilder(8192);
        if (ProgCtrlNative.GetProjectInfoJson(info, info.Capacity, out _))
            log("ProjectInfo: " + Truncate(info.ToString(), 800));
    }

    private static void WaitResultOk(string step, Action<string> log)
    {
        var sb = new StringBuilder(256);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromMinutes(3))
        {
            sb.Clear();
            if (!ProgCtrlNative.GetResult(sb, sb.Capacity))
                throw new InvalidOperationException($"{step}: GetResult 呼叫失敗。");

            var r = sb.ToString().Trim();
            log($"{step} GetResult = {r}");
            if (r.Equals("OK", StringComparison.OrdinalIgnoreCase))
                return;
            if (r.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"{step} 失敗：{r}");
            Thread.Sleep(200);
        }
        throw new TimeoutException($"{step} 逾時仍未完成。");
    }

    private static string PeekResult()
    {
        try
        {
            var sb = new StringBuilder(256);
            if (ProgCtrlNative.GetResult(sb, sb.Capacity))
                return sb.ToString().Trim();
        }
        catch { /* ignore */ }
        return "(無)";
    }

    private static string? FindSiblingFirmware(string aprPath)
    {
        var dir = Path.GetDirectoryName(aprPath);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            return null;

        var baseName = Path.GetFileNameWithoutExtension(aprPath);
        string[] exts = [".bin", ".hex", ".s19", ".mot", ".srec"];

        // 同名優先
        foreach (var ext in exts)
        {
            var p = Path.Combine(dir, baseName + ext);
            if (File.Exists(p)) return p;
        }

        // APR 名稱常含料號；找目錄內唯一韌體
        var files = Directory.EnumerateFiles(dir)
            .Where(f => exts.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (files.Count == 1) return files[0];

        // 檔名包含料號前綴（括號前）
        var prefix = baseName.Split('(')[0];
        var hits = files.Where(f => Path.GetFileName(f).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
        if (hits.Count == 1) return hits[0];

        return null;
    }

    private static string GuessChipFromAprName(string aprPath)
    {
        // 無法可靠從檔名推 Adapter；回傳空讓呼叫端要求使用者填
        return "";
    }

    private static string NormalizeDir(string directory)
    {
        var dir = string.IsNullOrWhiteSpace(directory) ? @"C:\ACROVIEW\MultiAprog\" : directory.Trim();
        if (!dir.EndsWith(Path.DirectorySeparatorChar) && !dir.EndsWith(Path.AltDirectorySeparatorChar))
            dir += Path.DirectorySeparatorChar;
        return dir;
    }

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..max] + "…";
}
