using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SrvDesk;

/// <summary>
/// 把 C:\Program Files 下已安装目录搬到其它盘，并在原路径建目录联接（junction），
/// 多数软件仍按原路径运行，无需改注册表。
/// </summary>
internal static class ProgramFilesMigrateHelper
{
    private const int FileAttributeReparsePoint = 0x400;

    private static readonly HashSet<string> SkipNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "WindowsApps",
        "ModifiableWindowsApps",
        "Windows Defender",
        "Windows Defender Advanced Threat Protection",
        "Windows NT",
        "WindowsPowerShell",
        "Windows Mail",
        "Windows Media Player",
        "Windows Photo Viewer",
        "Windows Portable Devices",
        "Windows Sidebar",
        "Windows Multimedia Platform",
        "Internet Explorer",
        "Reference Assemblies",
        "MSBuild",
        "Microsoft.NET",
        "dotnet",
        "PackageManagement",
        "Application Verifier",
        "Uninstall Information",
        "Common Files",
        "Common Files (x86)",
    };

    internal sealed class FolderItem
    {
        public string Source { get; set; } = "";
        public string Name { get; set; } = "";
        public string RootLabel { get; set; } = "";
        public long Bytes { get; set; }
        public bool IsJunction { get; set; }
        public bool SkipSuggested { get; set; }
    }

    internal sealed class MoveResult
    {
        public int Moved;
        public int Skipped;
        public int Failed;
        public List<string> Errors { get; } = new();
    }

    public static IReadOnlyList<FolderItem> ListOnSystemDrive()
    {
        var list = new List<FolderItem>();
        var sys = DefaultInstallPathHelper.SystemDriveRoot;
        AddChildren(list, Path.Combine(sys, "Program Files"), "Program Files");
        AddChildren(list, Path.Combine(sys, "Program Files (x86)"), "Program Files (x86)");
        list.Sort((a, b) =>
        {
            var c = string.Compare(a.RootLabel, b.RootLabel, StringComparison.OrdinalIgnoreCase);
            return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return list;
    }

    public static string DestinationFor(string source, string targetDriveRoot)
    {
        var sys = DefaultInstallPathHelper.SystemDriveRoot.TrimEnd('\\');
        var src = Path.GetFullPath(source);
        if (!src.StartsWith(sys + "\\", StringComparison.OrdinalIgnoreCase) &&
            !src.Equals(sys, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(AppLang.L("只能迁移系统盘上的目录。", "Only folders on the system drive can be moved."));
        var rel = src.Substring(sys.Length).TrimStart('\\');
        var destRoot = Path.GetPathRoot(targetDriveRoot)?.TrimEnd('\\') + @"\";
        return destRoot + rel;
    }

    public static MoveResult MoveSelected(IEnumerable<FolderItem> items, string targetDriveRoot, Action<string>? progress)
    {
        if (DefaultInstallPathHelper.IsSystemDrive(targetDriveRoot))
            throw new InvalidOperationException(AppLang.L("请选择非系统盘作为目标。", "Pick a non-system drive as the target."));

        var result = new MoveResult();
        foreach (var item in items)
        {
            try
            {
                if (item.IsJunction || item.SkipSuggested)
                {
                    result.Skipped++;
                    continue;
                }

                progress?.Invoke(item.Name);
                var dest = DestinationFor(item.Source, targetDriveRoot);
                MoveOne(item.Source, dest);
                result.Moved++;
                ApplyLog.Write(AppLang.L("已迁移：", "Moved: ") + item.Source + " → " + dest);
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.Errors.Add(item.Name + "：" + ex.Message);
                ApplyLog.Write(AppLang.L("迁移失败：", "Move failed: ") + item.Source + "：" + ex.Message);
            }
        }

        try { DesktopQuickActions.NotifyShellChanged(); } catch { /* ignore */ }
        return result;
    }

    private static void AddChildren(List<FolderItem> list, string parent, string label)
    {
        if (!Directory.Exists(parent)) return;
        string[] dirs;
        try { dirs = Directory.GetDirectories(parent); }
        catch { return; }

        foreach (var dir in dirs)
        {
            var name = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(name)) continue;
            var reparse = IsReparsePoint(dir);
            var skip = SkipNames.Contains(name) ||
                       (name.StartsWith("Windows ", StringComparison.OrdinalIgnoreCase) &&
                        !name.Equals("Windows Terminal", StringComparison.OrdinalIgnoreCase));
            long size = 0;
            try { if (!reparse) size = DirSize(dir); } catch { /* ignore */ }
            list.Add(new FolderItem
            {
                Source = dir,
                Name = name,
                RootLabel = label,
                Bytes = size,
                IsJunction = reparse,
                SkipSuggested = skip || reparse,
            });
        }
    }

    /// <summary>
    /// 跨盘迁移：先完整复制（含 ACL）→ 校验 → 删除源 → 建联接。
    /// 建联接失败时尽量把目录搬回原路径，避免快捷方式断掉。
    /// </summary>
    private static void MoveOne(string source, string dest)
    {
        if (IsReparsePoint(source))
            throw new InvalidOperationException(AppLang.L("已是联接，跳过。", "Already a junction."));
        if (!Directory.Exists(source))
            throw new InvalidOperationException(AppLang.L("源目录不存在。", "Source folder is missing."));

        var destParent = Path.GetDirectoryName(dest);
        if (!string.IsNullOrEmpty(destParent))
            Directory.CreateDirectory(destParent);

        if (Directory.Exists(dest) && DirHasEntries(dest))
            throw new InvalidOperationException(AppLang.L("目标已存在且非空。", "Destination already exists and is not empty."));

        // 1) 完整复制（含安全描述符），不用 /MOVE：避免半删半留
        RobocopyCopy(source, dest);
        if (!Directory.Exists(dest) || !DirHasEntries(dest))
            throw new InvalidOperationException(AppLang.L("复制到目标失败。", "Copy to destination failed."));

        // 2) 删除源（必须先空出来才能在同名路径建联接）
        try
        {
            Directory.Delete(source, recursive: true);
        }
        catch (Exception ex)
        {
            // 源删不掉：保留目标副本，原路径仍可用，不算致命
            throw new InvalidOperationException(AppLang.L(
                "文件仍被占用，未能搬走（原位置保留，目标盘有一份副本）：",
                "Files in use; left original in place (a copy exists on the target drive): ") + ex.Message);
        }

        if (Directory.Exists(source))
            throw new InvalidOperationException(AppLang.L(
                "源目录未清空（文件被占用）。请退出该软件后重试。",
                "Source folder is not empty (files in use). Close the app and retry."));

        // 3) 建联接；失败则把数据搬回原路径，避免快捷方式失效
        try
        {
            CreateJunction(source, dest);
        }
        catch (Exception jex)
        {
            try
            {
                if (Directory.Exists(dest))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(source) ?? ".");
                    RobocopyCopy(dest, source);
                    try { Directory.Delete(dest, recursive: true); } catch { /* best effort */ }
                }
            }
            catch (Exception rex)
            {
                throw new InvalidOperationException(AppLang.L(
                    "联接创建失败，且回滚也失败。数据可能在：",
                    "Junction failed and rollback failed. Data may be at: ") + dest + " — " + jex.Message + " / " + rex.Message);
            }

            throw new InvalidOperationException(AppLang.L(
                "联接创建失败，已回滚到原路径：",
                "Junction failed; rolled back to the original path: ") + jex.Message);
        }

        if (!IsReparsePoint(source) || !Directory.Exists(dest))
            throw new InvalidOperationException(AppLang.L("联接校验失败。", "Junction verification failed."));
    }

    private static void RobocopyCopy(string source, string dest)
    {
        // /COPY:DATSOU = 数据+属性+时间+安全+所有者+审核；跨盘必须带 ACL，否则部分软件无法写自身目录
        var psi = new ProcessStartInfo
        {
            FileName = "robocopy.exe",
            Arguments = "\"" + source + "\" \"" + dest + "\" /E /COPY:DATSOU /DCOPY:DAT /R:2 /W:2 /NFL /NDL /NJH /NJS /NP",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var p = Process.Start(psi)
            ?? throw new InvalidOperationException("robocopy 启动失败。");
        p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        // robocopy: 0–7 成功；≥8 失败
        if (p.ExitCode >= 8)
            throw new InvalidOperationException("robocopy " + p.ExitCode);
    }

    private static void CreateJunction(string linkPath, string targetPath)
    {
        var parent = Path.GetDirectoryName(linkPath);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c mklink /J \"" + linkPath + "\" \"" + targetPath + "\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var p = Process.Start(psi)
            ?? throw new InvalidOperationException("mklink 启动失败。");
        var output = (p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd()).Trim();
        p.WaitForExit();
        if (p.ExitCode != 0 || !IsReparsePoint(linkPath))
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(output) ? "mklink 失败。" : output);
    }

    private static bool IsReparsePoint(string path)
    {
        try
        {
            var attr = GetFileAttributes(path);
            if (attr == unchecked((uint)-1)) return false;
            return (attr & FileAttributeReparsePoint) != 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool DirHasEntries(string path)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(path).Any();
        }
        catch
        {
            return true;
        }
    }

    private static long DirSize(string path)
    {
        long n = 0;
        try
        {
            foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly))
            {
                try { n += new FileInfo(f).Length; } catch { /* skip */ }
            }
            foreach (var d in Directory.EnumerateDirectories(path))
            {
                if (IsReparsePoint(d)) continue;
                n += DirSize(d);
            }
        }
        catch { /* skip */ }
        return n;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFileAttributes(string lpFileName);
}
