using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// The running engine is authoritative for control commands. Steam library
// metadata is only used to find local projects, never to select an executable.
static class SteamPaths {
    static bool LocalPath(string path) {
        if (String.IsNullOrWhiteSpace(path) || path.Length < 3 || path[1] != ':' ||
            !Char.IsLetter(path[0]) || (path[2] != '\\' && path[2] != '/')) return false;
        try {
            var drive = new DriveInfo(path.Substring(0, 1));
            return drive.DriveType == DriveType.Fixed || drive.DriveType == DriveType.Removable;
        } catch { return false; }
    }

    public static bool IsRunningEngine(string file) {
        if (!LocalPath(file) || !File.Exists(file)) return false;
        var stem = Path.GetFileName(file);
        var directory = Path.GetDirectoryName(file);
        return (String.Equals(stem, "wallpaper32.exe", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(stem, "wallpaper64.exe", StringComparison.OrdinalIgnoreCase)) &&
            String.Equals(Path.GetFileName(directory), "wallpaper_engine", StringComparison.OrdinalIgnoreCase);
    }

    static void Add(HashSet<string> apps, string path) {
        if (!LocalPath(path)) return;
        try {
            var full = Path.GetFullPath(path).TrimEnd('\\');
            if (Directory.Exists(full)) apps.Add(full);
        } catch (ArgumentException) {} catch (IOException) {} catch (NotSupportedException) {}
    }

    public static IEnumerable<string> Catalogs() {
        var apps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var projects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tray = Native.FindWindow("WPETrayWindow", null);
        if (tray != IntPtr.Zero) {
            string exe = Native.PathOf(tray);
            if (IsRunningEngine(exe)) {
                var root = Path.GetDirectoryName(exe);
                Add(projects, Path.Combine(root, "projects"));
                Add(apps, Path.Combine(root, @"..\.."));
            }
        }
        string steam = null;
        try {
            steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        } catch (System.Security.SecurityException) {} catch (UnauthorizedAccessException) {}
        if (LocalPath(steam)) {
            Add(apps, Path.Combine(steam, "steamapps"));
            string metadata = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            try {
                if (File.Exists(metadata) && new FileInfo(metadata).Length < 4194304) {
                    var pattern = new Regex("^\\s*\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                    foreach (string line in File.ReadLines(metadata)) {
                        var match = pattern.Match(line);
                        if (match.Success) {
                            string library = match.Groups[1].Value.Replace(@"\\", @"\");
                            if (LocalPath(library)) Add(apps, Path.Combine(library, "steamapps"));
                        }
                    }
                }
            } catch (UnauthorizedAccessException) {} catch (IOException) {} catch (ArgumentException) {}
        }
        var all = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in apps) {
            Add(all, Path.Combine(folder, @"workshop\content\431960"));
            Add(projects, Path.Combine(folder, @"common\wallpaper_engine\projects"));
        }
        foreach (string folder in projects) {
            Add(all, Path.Combine(folder, "defaultprojects"));
            Add(all, Path.Combine(folder, "myprojects"));
        }
        return all.OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
    }
}
