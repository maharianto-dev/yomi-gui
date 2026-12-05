using System.Diagnostics;
using System.Text.RegularExpressions;

namespace YomiGui.Services;

public static partial class ProcessRunner
{
    /// <summary>
    /// Runs a process to completion, reporting each output line (carriage returns count as line ends).
    /// Cancellation kills the whole process tree, including players and relays started by the script.
    /// </summary>
    public static async Task<int> RunAsync(
        ProcessStartInfo startInfo,
        Action<string> onOutput,
        Action<string> onError,
        CancellationToken cancellationToken)
    {
        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.RedirectStandardInput = true;

        using var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) onOutput(StripAnsi(e.Data)); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) onError(StripAnsi(e.Data)); };

        cancellationToken.ThrowIfCancellationRequested();
        process.Start();
        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            throw;
        }

        return process.ExitCode;
    }

    public static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The process ended on its own in the meantime.
        }
    }

    public static string StripAnsi(string text) => AnsiSequence().Replace(text, string.Empty);

    [GeneratedRegex(@"\x1B(\[[0-9;?]*[A-Za-z]|\([A-Za-z0-9]|[78=>])")]
    private static partial Regex AnsiSequence();
}
