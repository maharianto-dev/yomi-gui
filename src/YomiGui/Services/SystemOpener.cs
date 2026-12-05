using System.Diagnostics;

namespace YomiGui.Services;

/// <summary>Opens an address or a folder with whatever the machine running the app uses for it.</summary>
public static class SystemOpener
{
    public static bool Open(string target)
    {
        try
        {
            ProcessStartInfo startInfo;
            if (OperatingSystem.IsWindows())
            {
                startInfo = new ProcessStartInfo(target) { UseShellExecute = true };
            }
            else
            {
                // explorer.exe covers WSL, where xdg-open is often missing.
                if (ExecutableFinder.Find("xdg-open", "open", "explorer.exe") is not { } opener) return false;
                // The opener must not write over the terminal launcher.
                startInfo = new ProcessStartInfo(opener) { RedirectStandardOutput = true, RedirectStandardError = true };
                startInfo.ArgumentList.Add(target);
            }

            var process = Process.Start(startInfo);
            if (process is not null && startInfo.RedirectStandardOutput)
            {
                _ = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
                _ = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
