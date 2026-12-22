using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text.Json;

namespace SplitWireTurkey.Core.Diagnostics;

public enum TlsResult
{
    Ok,
    Reset,
    Timeout,
    Error
}

public sealed record HostDiagnosis(
    string Host,
    string[] SystemIps,
    string[] DohIps,
    bool DnsPoisoned,
    TlsResult Tls,
    TlsResult Effective,
    string[] SystemIpv6,
    bool Ipv6Poisoned);

/// <summary>
/// Sistem DNS'i ile DoH (1.1.1.1 / 8.8.8.8) cevaplarını karşılaştırır ve
/// gerçek Discord IP'lerine TLS el sıkışmasını test eder.
/// </summary>
public static class DiscordConnectionTester
{
    public static readonly string[] DiagnosedHosts =
    {
        "discord.com",
        "updates.discord.com",
        "gateway.discord.gg"
    };

    public static bool IsDiscordCloudflareIp(string ip) =>
        IPAddress.TryParse(ip, out var a) &&
        a.AddressFamily == AddressFamily.InterNetwork &&
        a.GetAddressBytes() is var b &&
        b[0] == 162 && b[1] == 159;

    public static bool IsFakeDiscordIpv6(string ip) =>
        IPAddress.TryParse(ip, out var a) &&
        a.AddressFamily == AddressFamily.InterNetworkV6 &&
        a.GetAddressBytes() is var b &&
        !(b[0] == 0x26 && b[1] == 0x06 && b[2] == 0x47 && b[3] == 0x00);

    public static async Task<(string[] V4, string[] V6)> ResolveSystemAsync(string host)
    {
        try
        {
            var all = await Dns.GetHostAddressesAsync(host);
            return (
                all.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).ToArray(),
                all.Where(a => a.AddressFamily == AddressFamily.InterNetworkV6).Select(a => a.ToString()).ToArray()
            );
        }
        catch
        {
            return (Array.Empty<string>(), Array.Empty<string>());
        }
    }

    public static async Task<string[]> ResolveDohAsync(string host)
    {
        foreach (var server in new[] { "https://1.1.1.1/dns-query", "https://8.8.8.8/resolve" })
        {
            var ips = await ResolveDohViaAsync(server, host);
            if (ips.Length > 0) return ips;
        }
        return Array.Empty<string>();
    }

    public static async Task<string[]> ResolveDohViaAsync(string serverUrl, string host, int timeoutSeconds = 8)
    {
        try
        {
            using var handler = new HttpClientHandler { UseProxy = false };
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{serverUrl}?name={Uri.EscapeDataString(host)}&type=A");
            req.Headers.Accept.ParseAdd("application/dns-json");
            using var resp = await http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return Array.Empty<string>();

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            if (!doc.RootElement.TryGetProperty("Answer", out var answers)) return Array.Empty<string>();

            return answers.EnumerateArray()
                .Where(a => a.TryGetProperty("type", out var t) && t.GetInt32() == 1)
                .Select(a => a.GetProperty("data").GetString() ?? string.Empty)
                .Where(x => x.Length > 0)
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public static async Task<TlsResult> TestTlsAsync(string host, string ip, int timeoutMs = 8000)
    {
        try
        {
            var addr = IPAddress.Parse(ip);
            using var tcp = new TcpClient(addr.AddressFamily);
            var connect = tcp.ConnectAsync(addr, 443);
            if (await Task.WhenAny(connect, Task.Delay(timeoutMs)) != connect) return TlsResult.Timeout;
            await connect;

            using var ssl = new SslStream(tcp.GetStream(), false, (_, _, _, _) => true);
            var auth = ssl.AuthenticateAsClientAsync(host);
            if (await Task.WhenAny(auth, Task.Delay(timeoutMs)) != auth) return TlsResult.Timeout;
            await auth;

            return ssl.IsAuthenticated ? TlsResult.Ok : TlsResult.Error;
        }
        catch (Exception ex) when (IsReset(ex))
        {
            return TlsResult.Reset;
        }
        catch
        {
            return TlsResult.Error;
        }
    }

    public static async Task<HostDiagnosis> DiagnoseHostAsync(string host)
    {
        var (sysV4, sysV6) = await ResolveSystemAsync(host);
        var doh = await ResolveDohAsync(host);

        bool dnsPoisoned = (sysV4.Length > 0 && !sysV4.Any(IsDiscordCloudflareIp)) ||
                           (sysV4.Length == 0 && doh.Length > 0);
        bool ipv6Poisoned = sysV6.Any(IsFakeDiscordIpv6);

        var testIp = doh.FirstOrDefault() ?? sysV4.FirstOrDefault();
        var tls = testIp != null ? await TestTlsAsync(host, testIp) : TlsResult.Error;

        var effective = dnsPoisoned && sysV4.FirstOrDefault() is { } poisonedIp
            ? await TestTlsAsync(host, poisonedIp, 4000)
            : tls;

        return new HostDiagnosis(host, sysV4, doh, dnsPoisoned, tls, effective, sysV6, ipv6Poisoned);
    }

    private static bool IsReset(Exception? ex)
    {
        for (; ex != null; ex = ex.InnerException)
        {
            if (ex is SocketException se &&
                (se.SocketErrorCode == SocketError.ConnectionReset || se.SocketErrorCode == SocketError.ConnectionAborted))
                return true;
            if (ex is IOException && ex.InnerException == null &&
                ex.Message.Contains("0 bytes", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
