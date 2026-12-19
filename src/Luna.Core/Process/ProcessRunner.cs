using System.Diagnostics;
using System.Text;
using ChildProcess = System.Diagnostics.Process;

namespace Luna.Core.Process;

public sealed record ProcessResult(int ExitCode, string Output, string Error)
{
    public override string ToString() => $"Process exited with code {ExitCode}";
}

public sealed class ProcessRunner
{
    private const int Limit = 8 * 1024 * 1024;

    public async Task<ProcessResult> RunAsync(string executable, IEnumerable<string> arguments,
        string directory, string input, TimeSpan timeout, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (input.Length > Limit) throw new ArgumentException("Input exceeds the size limit.");
        if (OperatingSystem.IsWindows() &&
            Path.GetExtension(executable).ToLowerInvariant() is ".cmd" or ".bat")
            throw new NotSupportedException("Configure the native .exe instead of a Windows script shim.");

        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(timeout);
        using var child = ChildProcess.Start(start) ?? throw new IOException("Unable to start process.");
        using var registration = deadline.Token.Register(() =>
        {
            try { child.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { } // Already exited.
            catch (System.ComponentModel.Win32Exception) when (child.HasExited) { }
        });

        var output = DrainAsync(child.StandardOutput, deadline.Token);
        var error = DrainAsync(child.StandardError, deadline.Token);
        try
        {
            await Task.WhenAll(output, error, SendAsync(child.StandardInput, input, deadline.Token),
                child.WaitForExitAsync(deadline.Token));
            deadline.Token.ThrowIfCancellationRequested();
            return new(child.ExitCode, await output, await error);
        }
        catch (Exception) when (deadline.IsCancellationRequested)
        {
            cancellation.ThrowIfCancellationRequested();
            throw new TimeoutException("Process exceeded its time limit.");
        }
    }

    private static async Task SendAsync(StreamWriter writer, string input, CancellationToken token)
    {
        using (writer) await writer.WriteAsync(input.AsMemory(), token);
    }

    private static async Task<string> DrainAsync(StreamReader stream, CancellationToken token)
    {
        var result = new StringBuilder();
        var buffer = new char[8192];
        var overflow = false;
        int count;
        while ((count = await stream.ReadAsync(buffer.AsMemory(), token)) > 0)
        {
            if (result.Length + count > Limit) overflow = true;
            if (!overflow) result.Append(buffer, 0, count);
        }
        if (overflow) throw new InvalidDataException("Process output exceeded the size limit.");
        return result.ToString();
    }
}
