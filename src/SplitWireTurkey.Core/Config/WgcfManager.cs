using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SplitWireTurkey.Core.Config;

public sealed record WgcfProfile(
    string PrivateKey,
    string AddressV4,
    string? AddressV6,
    string PeerPublicKey,
    string EndpointHost,
    int EndpointPort);

/// <summary>
/// Linux'ta wgcf CLI aracını çalıştırarak Cloudflare WARP / WARP+ WireGuard profili üretir.
/// </summary>
public static class WgcfManager
{
    public static async Task<WgcfProfile> EnsureProfileAsync(
        string wgcfBinaryPath,
        string workDir,
        string? warpPlusLicenseKey = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(wgcfBinaryPath))
            throw new FileNotFoundException($"wgcf binary bulunamadı: {wgcfBinaryPath}", wgcfBinaryPath);

        Directory.CreateDirectory(workDir);
        var accountPath = Path.Combine(workDir, "wgcf-account.toml");
        var profilePath = Path.Combine(workDir, "wgcf-profile.conf");

        if (!File.Exists(accountPath))
        {
            await RunWgcfAsync(wgcfBinaryPath, workDir, "register --accept-tos", cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(warpPlusLicenseKey))
        {
            var toml = await File.ReadAllTextAsync(accountPath, cancellationToken);
            var trimmedKey = warpPlusLicenseKey.Trim();
            toml = Regex.IsMatch(toml, @"license_key\s*=\s*'[^']*'")
                ? Regex.Replace(toml, @"license_key\s*=\s*'[^']*'", $"license_key = '{trimmedKey}'")
                : toml + $"{Environment.NewLine}license_key = '{trimmedKey}'{Environment.NewLine}";
            await File.WriteAllTextAsync(accountPath, toml, cancellationToken);
            await RunWgcfAsync(wgcfBinaryPath, workDir, "update", cancellationToken);
        }

        if (!File.Exists(profilePath) || !string.IsNullOrWhiteSpace(warpPlusLicenseKey))
        {
            await RunWgcfAsync(wgcfBinaryPath, workDir, "generate", cancellationToken);
        }

        var content = await File.ReadAllTextAsync(profilePath, cancellationToken);
        return ParseProfile(content);
    }

    public static WgcfProfile ParseProfile(string content)
    {
        string? privateKey = null;
        string? addressV4 = null;
        string? addressV6 = null;
        string? publicKey = null;
        string? endpoint = null;

        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#') || line.StartsWith('['))
                continue;

            var eq = line.IndexOf('=');
            if (eq <= 0) continue;

            var key = line[..eq].Trim();
            var val = line[(eq + 1)..].Trim();

            switch (key)
            {
                case "PrivateKey":
                    privateKey = val;
                    break;
                case "Address":
                    foreach (var addr in val.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (addr.Contains(':')) addressV6 ??= addr;
                        else addressV4 ??= addr;
                    }
                    break;
                case "PublicKey":
                    publicKey = val;
                    break;
                case "Endpoint":
                    endpoint = val;
                    break;
            }
        }

        if (string.IsNullOrEmpty(privateKey) || string.IsNullOrEmpty(addressV4) ||
            string.IsNullOrEmpty(publicKey) || string.IsNullOrEmpty(endpoint))
        {
            throw new InvalidOperationException("wgcf-profile.conf eksik veya geçersiz.");
        }

        var lastColon = endpoint.LastIndexOf(':');
        var host = lastColon > 0 ? endpoint[..lastColon].Trim('[', ']') : "engage.cloudflareclient.com";
        var port = lastColon > 0 && int.TryParse(endpoint[(lastColon + 1)..], out var p) ? p : 2408;

        return new WgcfProfile(privateKey, addressV4, addressV6, publicKey, host, port);
    }

    private static async Task RunWgcfAsync(string binaryPath, string workDir, string args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = binaryPath,
            Arguments = args,
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("wgcf başlatılamadı.");
        var stdout = await proc.StandardOutput.ReadToEndAsync(ct);
        var stderr = await proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);

        if (proc.ExitCode != 0)
            throw new InvalidOperationException($"wgcf {args} hata kodu {proc.ExitCode}: {stderr}\n{stdout}".Trim());
    }
}
