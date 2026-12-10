using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

namespace BotZone.Admin.WinForms;

internal static class DocumentLauncher
{
    internal static string Open(string filename) => Open(filename, FindInstalledApplication, info => Process.Start(info)?.Dispose());

    // Keep the Windows association first; a removed WPS/reader must not prevent
    // opening a valid export with another installed application.
    internal static string Open(string filename, Func<string, string?> findApplication, Action<ProcessStartInfo> start)
    {
        var path = Path.GetFullPath(filename);
        var directory = Directory.Exists(path);
        if (!directory && !File.Exists(path)) throw new FileNotFoundException("Không tìm thấy tệp đã lưu. Hãy lưu lại tệp trước khi mở.", path);
        Exception? failure = null;
        try
        {
            start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = directory ? path : Path.GetDirectoryName(path)! });
            return "ứng dụng mặc định";
        }
        catch (Exception ex) when (LaunchFailure(ex)) { failure = ex; }

        var applications = directory ? new[] { "explorer.exe" } : Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".xlsx" => ["excel.exe", "et.exe", "soffice.exe"],
            ".pdf" => ["msedge.exe", "chrome.exe", "AcroRd32.exe"],
            _ => Array.Empty<string>()
        };
        foreach (var application in applications)
        {
            var executable = findApplication(application);
            if (executable is null) continue;
            try
            {
                var info = new ProcessStartInfo(executable) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! };
                info.ArgumentList.Add(path);
                start(info);
                return application == "excel.exe" ? "Microsoft Excel" : Path.GetFileNameWithoutExtension(application);
            }
            catch (Exception ex) when (LaunchFailure(ex)) { failure = ex; }
        }
        throw new InvalidOperationException("Tệp đã lưu thành công, nhưng Windows chưa mở được ứng dụng đọc tệp. Mở tệp từ Excel hoặc trình duyệt; nếu ứng dụng quản trị đang chạy với quyền bị giới hạn, hãy đóng và mở lại từ Windows Explorer.", failure);
    }

    private static bool LaunchFailure(Exception ex) => ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException;

    private static string? FindInstalledApplication(string name)
    {
        if (name == "explorer.exe") return Existing(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), name));
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + name);
                if (key?.GetValue(null) is string registered && Existing(registered.Trim('"')) is string application) return application;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException) { }
        }
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
        {
            var relative = name.ToLowerInvariant() switch
            {
                "excel.exe" => @"Microsoft Office\root\Office16\EXCEL.EXE",
                "msedge.exe" => @"Microsoft\Edge\Application\msedge.exe",
                "chrome.exe" => @"Google\Chrome\Application\chrome.exe",
                _ => null
            };
            if (relative is not null && Existing(Path.Combine(root, relative)) is string application) return application;
        }
        return null;
    }
    private static string? Existing(string path) => File.Exists(path) ? path : null;
}
