using System.Diagnostics;
using System.IO;
using PixWright.Core.Services;

namespace PixWright.Services;

public static class ShellHelper
{
    public static void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeMailto)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LogService.Warn("Could not open link: " + ex.Message);
        }
    }

    public static void OpenLocalFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(Path.GetFullPath(path)) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LogService.Warn("Could not open local file: " + ex.Message);
        }
    }

    public static void OpenFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Path.GetFullPath(folder)}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LogService.Warn("Could not open folder: " + ex.Message);
        }
    }

    public static void RevealFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{Path.GetFullPath(filePath)}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LogService.Warn("Could not reveal output file: " + ex.Message);
        }
    }
}

public static class AppInfo
{
    public static string Version
    {
        get
        {
            var version = typeof(AppInfo).Assembly.GetName().Version;
            return version == null ? "1.0.0" : $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }
}
