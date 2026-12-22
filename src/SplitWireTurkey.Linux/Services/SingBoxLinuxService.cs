using SplitWireTurkey.Core.Config;

namespace SplitWireTurkey.Linux.Services;

/// <summary>
/// Motor 1 (sing-box + wgcf) kurulum, başlatma ve durdurma işlemlerini yönetir.
/// </summary>
public static class SingBoxLinuxService
{
    public static string GetUserConfigDir() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "splitwire-turkey");

    public static async Task<CommandResult> InstallAndStartAsync(
        bool includeBrowsers,
        string? warpPlusLicenseKey,
        IEnumerable<string>? customProcessNames = null,
        CancellationToken ct = default)
    {
        var userDir = GetUserConfigDir();
        var wgcfDir = Path.Combine(userDir, "wgcf");
        var wgcfBin = LinuxServiceManager.ResolveBinaryPath("wgcf");

        var profile = await WgcfManager.EnsureProfileAsync(wgcfBin, wgcfDir, warpPlusLicenseKey, ct);
        var json = SingBoxConfigBuilder.BuildConfigJson(profile, includeBrowsers, customProcessNames);

        Directory.CreateDirectory(userDir);
        var tempConfigPath = Path.Combine(userDir, "singbox.pending.json");
        await File.WriteAllTextAsync(tempConfigPath, json, ct);

        return await LinuxServiceManager.RunPrivilegedCtlAsync($"singbox-start \"{tempConfigPath}\"", ct);
    }

    public static Task<CommandResult> StopAsync(CancellationToken ct = default) =>
        LinuxServiceManager.RunPrivilegedCtlAsync("singbox-stop", ct);

    public static Task<bool> IsRunningAsync(CancellationToken ct = default) =>
        LinuxServiceManager.IsServiceActiveAsync(LinuxServiceManager.SingBoxServiceName, ct);
}
