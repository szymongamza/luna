using Luna.Core.Process;

namespace Luna.Core.Tests;

public class ProcessRunnerTests
{
    [Fact]
    public async Task LaunchesSdkWithoutShell()
    {
        var result = await new ProcessRunner().RunAsync("dotnet", ["--version"],
            Environment.CurrentDirectory, "", TimeSpan.FromSeconds(15));
        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith("11.", result.Output.Trim());
    }

    [Fact]
    public async Task PassesLiteralInputAndDrainsBothPipes()
    {
        if (OperatingSystem.IsWindows()) return;
        var result = await new ProcessRunner().RunAsync("/bin/sh",
            ["-c", "head -c 100000 /dev/zero >&2; cat; printf '%s' \"$1\"", "test", "$(echo unsafe)"],
            Path.GetTempPath(), "private", TimeSpan.FromSeconds(10));
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("private$(echo unsafe)", result.Output);
        Assert.Equal(100000, result.Error.Length);
        Assert.DoesNotContain("private", result.ToString());
    }

    [Fact]
    public async Task DistinguishesTimeoutFromCancellation()
    {
        if (OperatingSystem.IsWindows()) return;
        var runner = new ProcessRunner();
        Task Run(TimeSpan timeout, CancellationToken token = default) =>
            runner.RunAsync("/bin/sh", ["-c", "sleep 30"], Path.GetTempPath(), "", timeout, token);
        await Assert.ThrowsAsync<TimeoutException>(() => Run(TimeSpan.FromMilliseconds(150)));
        using var source = new CancellationTokenSource(150);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(TimeSpan.FromSeconds(10), source.Token));
    }
}
