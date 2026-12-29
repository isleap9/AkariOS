using System.Diagnostics;
using System.Text;

namespace AkariOS.Foundation.Engine.Settings;

using AkariOS.Core.Settings;


/// <summary>Live process launcher. Guarded so tests can only reach it through the fake launcher.</summary>
public sealed class WindowsProcessLauncher : IProcessLauncher
{
    public WindowsProcessLauncher()
    {
        LiveSystemGuard.ThrowIfUnderTest("launch external processes");
    }

    public async Task<LaunchedProcessResult> RunAsync(
        string fileName,
        string arguments,
        string? standardInput = null,
        CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        if (standardInput is not null)
        {
            startInfo.RedirectStandardInput = true;
            startInfo.StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }

        var output = new StringBuilder();
        var errors = new StringBuilder();
        var gate = new object();

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                return;
            }

            lock (gate)
            {
                output.AppendLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                return;
            }

            lock (gate)
            {
                errors.AppendLine(e.Data);
            }
        };

        if (!process.Start())
        {
            throw new InvalidOperationException($"Could not start '{fileName}'.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (standardInput is not null)
        {
            await process.StandardInput.WriteAsync(standardInput.AsMemory(), cancellationToken).ConfigureAwait(false);
            process.StandardInput.Close();
        }

        using var registration = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception)
            {
                // The process exited between the check and the kill.
            }
        });

        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        // Parameterless WaitForExit flushes the asynchronous output handlers before the buffers are read.
        process.WaitForExit();

        lock (gate)
        {
            return new LaunchedProcessResult(process.ExitCode, output.ToString(), errors.ToString());
        }
    }
}
