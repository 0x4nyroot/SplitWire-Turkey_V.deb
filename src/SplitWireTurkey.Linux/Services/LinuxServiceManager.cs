using System.Diagnostics;

namespace SplitWireTurkey.Linux.Services;

public sealed record CommandResult(int ExitCode, string StdOut, string StdErr)
{
    public bool Success => ExitCode == 0;
}

/// <summary>
/// Normal kullanıcı haklarıyla çalışan Avalonia UI'dan root gerektiren systemd/config işlemlerini
/// Polkit (pkexec) üzerinden güvenli biçimde tetikler.
/// </summary>
public static class LinuxServiceManager
{
    public const string SingBoxServiceName = "splitwire-singbox.service";
    public const string ZapretServiceName = "splitwire-zapret.service";

    public static string ResolveCtlScriptPath()
    {
        var candidates = new[]
        {
            "/usr/lib/splitwire-turkey/scripts/sw-ctl.sh",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts", "sw-ctl.sh"),
            Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "packaging", "linux", "scripts", "sw-ctl.sh"))
        };

        return candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException("sw-ctl.sh kontrol betiği bulunamadı.");
    }

    public static string ResolveBinaryPath(string binaryName)
    {
        var candidates = new[]
        {
            $"/usr/lib/splitwire-turkey/bin/{binaryName}",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", binaryName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "splitwire-turkey", "bin", binaryName)
        };

        var found = candidates.FirstOrDefault(File.Exists);
        if (found != null) return found;

        // PATH üzerinde kuruluysa doğrudan adını döndür
        return binaryName;
    }

    public static async Task<bool> IsServiceActiveAsync(string serviceName, CancellationToken ct = default)
    {
        var res = await RunAsync("systemctl", $"is-active --quiet {serviceName}", ct);
        return res.Success;
    }

    public static Task<CommandResult> RunPrivilegedCtlAsync(string arguments, CancellationToken ct = default)
    {
        var ctlPath = ResolveCtlScriptPath();
        return RunAsync("pkexec", $"\"{ctlPath}\" {arguments}", ct);
    }

    public static async Task<CommandResult> RunAsync(string fileName, string arguments, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"{fileName} başlatılamadı.");
        var stdout = await proc.StandardOutput.ReadToEndAsync(ct);
        var stderr = await proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);

        return new CommandResult(proc.ExitCode, stdout.Trim(), stderr.Trim());
    }
}
