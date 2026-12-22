using System.Text.Json;

namespace SplitWireTurkey.Core.Config;

/// <summary>
/// Yalnızca Discord'u (ve isteğe bağlı tarayıcıları) WARP'a yönlendiren,
/// oyunları ve genel interneti kesinlikle direct çıkışında tutan sing-box konfigürasyonu üretir.
/// </summary>
public static class SingBoxConfigBuilder
{
    public static readonly string[] DiscordProcessNames =
    {
        "Discord",
        "DiscordPTB",
        "DiscordCanary",
        "vesktop",
        "armcord",
        "webcord"
    };

    public static readonly string[] BrowserProcessNames =
    {
        "chrome",
        "chromium",
        "firefox",
        "firefox-esr",
        "brave",
        "vivaldi-bin",
        "opera",
        "msedge",
        "zen-bin"
    };

    public static readonly string[] DiscordDomains =
    {
        "discord.com",
        "discord.gg",
        "discordapp.com",
        "discordapp.net",
        "discord.media",
        "discordcdn.com"
    };

    public static readonly string[] DiscordIpCidrs =
    {
        "162.159.128.0/17"
    };

    public static readonly string[] DefaultDnsBlockIps =
    {
        "195.175.254.2"
    };

    public static string BuildConfigJson(
        WgcfProfile profile,
        bool includeBrowsers,
        IEnumerable<string>? customProcessNames = null,
        IEnumerable<string>? extraDnsBlockIps = null)
    {
        var processes = new List<string>(DiscordProcessNames);
        if (includeBrowsers)
            processes.AddRange(BrowserProcessNames);
        if (customProcessNames != null)
            processes.AddRange(customProcessNames.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()));

        var routeAddresses = new List<string>(DiscordIpCidrs);
        foreach (var ip in DefaultDnsBlockIps.Concat(extraDnsBlockIps ?? Array.Empty<string>()))
        {
            var cidr = ip.Contains('/') ? ip : $"{ip}/32";
            if (!routeAddresses.Contains(cidr))
                routeAddresses.Add(cidr);
        }

        var localAddresses = new List<string> { profile.AddressV4 };
        if (!string.IsNullOrWhiteSpace(profile.AddressV6))
            localAddresses.Add(profile.AddressV6);

        var config = new
        {
            log = new
            {
                level = "info",
                output = "/var/log/splitwire-turkey/singbox.log",
                timestamp = true
            },
            dns = new
            {
                servers = new object[]
                {
                    new { tag = "dns-doh", address = "https://1.1.1.1/dns-query", detour = "warp-out" },
                    new { tag = "dns-local", address = "local", detour = "direct-out" }
                },
                rules = new object[]
                {
                    new { domain_suffix = DiscordDomains, server = "dns-doh" }
                },
                final = "dns-local"
            },
            inbounds = new object[]
            {
                new
                {
                    type = "tun",
                    tag = "tun-in",
                    interface_name = "sw-tun0",
                    inet4_address = "172.19.0.1/30",
                    mtu = 1280,
                    auto_route = true,
                    strict_route = false,
                    inet4_route_address = routeAddresses,
                    stack = "system",
                    sniff = true
                }
            },
            outbounds = new object[]
            {
                new
                {
                    type = "wireguard",
                    tag = "warp-out",
                    server = profile.EndpointHost,
                    server_port = profile.EndpointPort,
                    local_address = localAddresses,
                    private_key = profile.PrivateKey,
                    peer_public_key = profile.PeerPublicKey,
                    mtu = 1280
                },
                new { type = "direct", tag = "direct-out" },
                new { type = "dns", tag = "dns-out" }
            },
            route = new
            {
                auto_detect_interface = true,
                rules = new object[]
                {
                    new { protocol = "dns", outbound = "dns-out" },
                    new { process_name = processes.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), outbound = "warp-out" },
                    new { domain_suffix = DiscordDomains, outbound = "warp-out" },
                    new { ip_cidr = DiscordIpCidrs, outbound = "warp-out" }
                },
                final = "direct-out"
            }
        };

        return JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
    }
}
