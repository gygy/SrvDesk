using Microsoft.Win32;

namespace SrvDesk;

/// <summary>
/// 把「文档 / 图片 / 下载」改到指定盘符，或恢复 %USERPROFILE% 默认位置。
/// 不移动已有文件；只改 User Shell Folders 并按需创建目录。
/// </summary>
internal static class UserShellFoldersHelper
{
    private const string UserShellFolders = @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders";
    private const string ShellFolders = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders";

    internal sealed class Snapshot
    {
        public string Documents { get; set; } = "";
        public string Pictures { get; set; } = "";
        public string Downloads { get; set; } = "";
        public bool IsProfileDefault { get; set; }
    }

    /// <summary>文档 / 图片 / 下载 对应的 User Shell Folders 值名。</summary>
    private static readonly (string Name, string Relative)[] Relocatable =
    [
        ("Personal", "Documents"),
        ("{F42EE2D3-909F-4907-8871-4C22FC0BF756}", "Documents"),
        ("My Pictures", "Pictures"),
        ("{0DDD015D-B06C-45D5-8C4C-F59713854639}", "Pictures"),
        ("{374DE290-123F-4565-9164-39C4925E467B}", "Downloads"),
        ("{7D83EE9B-2244-4E70-B1F5-5393042AF1E4}", "Downloads"),
    ];

    /// <summary>与恢复 .reg 一致的全部库文件夹（含音乐/视频）。</summary>
    internal static readonly (string Name, string Relative)[] AllDefaultEntries =
    [
        ("Personal", "Documents"),
        ("My Pictures", "Pictures"),
        ("My Video", "Videos"),
        ("My Music", "Music"),
        ("{374DE290-123F-4565-9164-39C4925E467B}", "Downloads"),
        ("{35286A68-3C57-41A1-BBB1-0EAE73D76C95}", "Videos"),
        ("{0DDD015D-B06C-45D5-8C4C-F59713854639}", "Pictures"),
        ("{F42EE2D3-909F-4907-8871-4C22FC0BF756}", "Documents"),
        ("{7D83EE9B-2244-4E70-B1F5-5393042AF1E4}", "Downloads"),
        ("{A0C69A99-21C8-4671-8703-7934162FCF1D}", "Music"),
    ];

    public static Snapshot Read()
    {
        var docs = ReadFolder("Personal", "Documents");
        var pics = ReadFolder("My Pictures", "Pictures");
        var dl = ReadFolder("{374DE290-123F-4565-9164-39C4925E467B}", "Downloads");
        return new Snapshot
        {
            Documents = docs,
            Pictures = pics,
            Downloads = dl,
            IsProfileDefault = MatchesProfile("Documents", docs)
                && MatchesProfile("Pictures", pics)
                && MatchesProfile("Downloads", dl),
        };
    }

    public static bool IsAllProfileDefault()
    {
        foreach (var (name, relative) in AllDefaultEntries)
        {
            if (!FolderMatchesProfile(name, relative))
                return false;
        }
        return true;
    }

    public static void RestoreProfileDefaults(bool includeMusicVideos)
    {
        var entries = includeMusicVideos ? AllDefaultEntries : Relocatable;
        foreach (var (name, relative) in entries)
            WriteExpand(name, @"%USERPROFILE%\" + relative);
        DesktopQuickActions.NotifyShellChanged();
        ApplyLog.Write(AppLang.L("用户文件夹已恢复到用户目录默认位置。", "User folders restored to profile defaults."));
    }

    public static void ApplyToDrive(string driveRoot, bool createFolders)
    {
        var root = NormalizeDriveRoot(driveRoot);
        var docs = root + "Documents";
        var pics = root + "Pictures";
        var dl = root + "Downloads";
        if (createFolders)
        {
            Directory.CreateDirectory(docs);
            Directory.CreateDirectory(pics);
            Directory.CreateDirectory(dl);
        }

        foreach (var (name, relative) in Relocatable)
        {
            var path = relative switch
            {
                "Documents" => docs,
                "Pictures" => pics,
                _ => dl,
            };
            WriteExpand(name, path);
        }

        DesktopQuickActions.NotifyShellChanged();
        ApplyLog.Write(AppLang.L(
            "文档/图片/下载已改到：" + root,
            "Documents/Pictures/Downloads moved to: " + root));
    }

    public static string PreviewDocuments(string driveRoot) => NormalizeDriveRoot(driveRoot) + "Documents";
    public static string PreviewPictures(string driveRoot) => NormalizeDriveRoot(driveRoot) + "Pictures";
    public static string PreviewDownloads(string driveRoot) => NormalizeDriveRoot(driveRoot) + "Downloads";

    private static string ReadFolder(string name, string relativeFallback)
    {
        var raw = GetExpandRaw(UserShellFolders, name);
        if (string.IsNullOrWhiteSpace(raw))
            return Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\" + relativeFallback);
        var path = raw!;
        return Environment.ExpandEnvironmentVariables(path.Trim());
    }

    private static bool FolderMatchesProfile(string name, string relative)
    {
        var raw = GetExpandRaw(UserShellFolders, name);
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var path = raw!;
        return MatchesProfile(relative, Environment.ExpandEnvironmentVariables(path.Trim()))
            || string.Equals(path.Trim(), @"%USERPROFILE%\" + relative, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesProfile(string relative, string actualPath)
    {
        var expected = Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\" + relative);
        return PathsEqual(actualPath, expected);
    }

    private static void WriteExpand(string name, string value)
    {
        using var cu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
        using var userKey = cu.CreateSubKey(UserShellFolders, true)
            ?? throw new InvalidOperationException(AppLang.L("无法写入注册表。", "Cannot write registry."));
        var old = userKey.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        ApplyLog.RegistryString("HKCU", UserShellFolders, name, old, value);
        userKey.SetValue(name, value, RegistryValueKind.ExpandString);

        using var shellKey = cu.CreateSubKey(ShellFolders, true);
        if (shellKey is not null)
        {
            var expanded = Environment.ExpandEnvironmentVariables(value);
            shellKey.SetValue(name, expanded, RegistryValueKind.String);
        }
    }

    private static string? GetExpandRaw(string subKey, string name)
    {
        using var cu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
        using var k = cu.OpenSubKey(subKey);
        return k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }

    private static string NormalizeDriveRoot(string driveRoot)
    {
        if (string.IsNullOrWhiteSpace(driveRoot))
            throw new ArgumentException("driveRoot");
        var root = Path.GetPathRoot(driveRoot.Trim());
        if (string.IsNullOrEmpty(root))
            throw new InvalidOperationException(AppLang.L("无法识别磁盘根路径。", "Cannot parse drive root."));
        return root.TrimEnd('\\') + @"\";
    }

    private static bool PathsEqual(string a, string b)
    {
        a = (a ?? "").TrimEnd('\\', '/');
        b = (b ?? "").TrimEnd('\\', '/');
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
