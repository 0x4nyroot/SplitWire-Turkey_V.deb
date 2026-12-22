using SplitWireTurkey.Core.Config;
using SplitWireTurkey.Core.Diagnostics;

namespace SplitWireTurkey.Linux.Services;

/// <summary>
/// Motor 2 (Zapret nfqws + nftables) kurulum, otomatik önayar testi ve durdurma servisi.
/// </summary>
public static class ZapretLinuxService
{
    public static async Task<CommandResult> StartWithArgsAsync(string arguments, CancellationToken ct = default)
    {
        var userDir = SingBoxLinuxService.GetUserConfigDir();
        Directory.CreateDirectory(userDir);

        var argsPath = Path.Combine(userDir, "zapret.pending.args");
        var hostlistPath = Path.Combine(userDir, "discord-hosts.pending.txt");

        await File.WriteAllTextAsync(argsPath, arguments.Trim(), ct);
        await File.WriteAllTextAsync(hostlistPath, ZapretPresetManager.BuildDiscordHostlistContent(), ct);

        return await LinuxServiceManager.RunPrivilegedCtlAsync(
            $"zapret-start \"{argsPath}\" \"{hostlistPath}\"", ct);
    }

    public static Task<CommandResult> StopAsync(CancellationToken ct = default) =>
        LinuxServiceManager.RunPrivilegedCtlAsync("zapret-stop", ct);

    public static Task<bool> IsRunningAsync(CancellationToken ct = default) =>
        LinuxServiceManager.IsServiceActiveAsync(LinuxServiceManager.ZapretServiceName, ct);

    public static async Task<(bool Found, ZapretPreset? MatchedPreset, string Message)> AutoSetupAsync(
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var discordIps = await DiscordConnectionTester.ResolveDohAsync("discord.com");
        var gatewayIps = await DiscordConnectionTester.ResolveDohAsync("gateway.discord.gg");

        var discordIp = discordIps.FirstOrDefault();
        var gatewayIp = gatewayIps.FirstOrDefault();
        if (discordIp == null || gatewayIp == null)
        {
            return (false, null, "DoH üzerinden Discord IP adresleri çözülemedi. İnternet bağlantınızı kontrol edin.");
        }

        foreach (var preset in ZapretPresetManager.BuiltInPresets)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"Deneniyor: {preset.Name}...");

            var startRes = await StartWithArgsAsync(preset.Arguments, ct);
            if (!startRes.Success)
            {
                progress?.Report($"Servis başlatılamadı ({preset.Name}): {startRes.StdErr}");
                continue;
            }

            await Task.Delay(1500, ct);

            var webTls = await DiscordConnectionTester.TestTlsAsync("discord.com", discordIp, 5000);
            var gwTls = await DiscordConnectionTester.TestTlsAsync("gateway.discord.gg", gatewayIp, 5000);

            if (webTls == TlsResult.Ok && gwTls == TlsResult.Ok)
            {
                ZapretPresetManager.SaveUserProfile("Otomatik Kurulum Ayarı", preset.Arguments);
                return (true, preset, $"Çalışan ayar bulundu ve kuruldu: {preset.Name}");
            }
        }

        await StopAsync(ct);
        return (false, null, "Hazır Zapret ayarları Discord'a bağlanamadı. WARP (sing-box) modunu deneyebilirsiniz.");
    }
}
