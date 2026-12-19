using Luna.Core.Monitoring;
using Luna.Core.Process;

namespace Luna.Desktop;

internal static class NativeNotifications
{
    // Do not interpolate repository or PR data into the PowerShell program.
    private const string Balloon = """
        Add-Type -AssemblyName System.Windows.Forms
        $icon = New-Object System.Windows.Forms.NotifyIcon
        try {
            $icon.Icon = [System.Drawing.SystemIcons]::Information
            $icon.Visible = $true
            $icon.ShowBalloonTip(4000, 'Luna', [Console]::In.ReadToEnd(), 'Info')
            Start-Sleep -Seconds 5
        } finally { $icon.Dispose() }
        """;

    public static async Task SendAsync(string repo, List<ReviewAlert> alerts, CancellationToken token)
    {
        if (alerts.Count == 0) return;
        var summary = string.Join(", ", alerts.Take(5).Select(a => $"#{a.Number} {(a.Updated ? "updated" : "new")}"));
        var body = $"{repo}: {summary}" + (alerts.Count > 5 ? $" and {alerts.Count - 5} more" : "");
        var runner = new ProcessRunner();
        var result = OperatingSystem.IsWindows()
            ? await runner.RunAsync("powershell.exe", ["-NoProfile", "-NonInteractive", "-WindowStyle", "Hidden",
                "-Command", Balloon], Path.GetTempPath(), body, TimeSpan.FromSeconds(15), token)
            : await runner.RunAsync("notify-send", ["--app-name=Luna", "--", "Luna", body],
                Path.GetTempPath(), "", TimeSpan.FromSeconds(10), token);
        if (result.ExitCode != 0) throw new IOException("Desktop notification failed.");
    }
}
