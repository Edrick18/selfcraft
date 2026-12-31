using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Selfcraft.Core.Server;

/// <summary>
/// Windows löscht ohne Rückfrage endgültig, wenn ein Laufwerk keinen Papierkorb hat, er abgeschaltet oder zu klein ist. Eine Welt darf so nie verschwinden,
/// deshalb wird das vorher nachgesehen.
/// </summary>
public static class RecycleBin
{
    /// <summary>Warum dieser Ordner nicht in den Papierkorb passt; null: er passt.</summary>
    public static string? Refusal(string folder, long size)
    {
        if (!OperatingSystem.IsWindows()) return null; // dort meldet das Verschieben selbst, wenn es nicht geht
        string? root = Path.GetPathRoot(Path.GetFullPath(folder));
        if (root is null || root.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(root).DriveType != DriveType.Fixed) return "Dieses Laufwerk hat keinen Papierkorb.";
        var volume = new StringBuilder(64);
        if (!GetVolumeNameForVolumeMountPointW(root, volume, volume.Capacity)) return "Dieses Laufwerk hat keinen Papierkorb.";
        string id = volume.ToString();
        int open = id.IndexOf('{'), close = id.IndexOf('}');
        if (open < 0 || close < open) return "Dieses Laufwerk hat keinen Papierkorb.";
        const string bin = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket";
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoRecycleFiles", 0) is 1
            || Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoRecycleFiles", 0) is 1) return "Der Papierkorb ist abgeschaltet.";
        using var own = Registry.CurrentUser.OpenSubKey($@"{bin}\Volume\{id[open..(close + 1)]}");
        if (own?.GetValue("NukeOnDelete") is 1) return "Der Papierkorb ist abgeschaltet.";
        if (own?.GetValue("MaxCapacity") is int most && size >> 20 >= most) return "Die Welt ist zu groß für den Papierkorb.";
        return null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string mountPoint, StringBuilder name, int length);
}
