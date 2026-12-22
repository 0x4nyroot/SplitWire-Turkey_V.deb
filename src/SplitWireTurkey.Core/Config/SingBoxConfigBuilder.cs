using System.Text.Json;

namespace SplitWireTurkey.Core.Config;

/// <summary>
/// Yalnızca Discord'u (ve isteğe bağlı tarayıcıları) WARP'a yönlendiren,
/// oyunları ve genel interneti kesinlikle direct çıkışında tutan sing-box 1.14+ konfigürasyonu üretir.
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
                    new { type = "https", tag = "dns-doh", server = "1.1.1.1", detour = "warp-out" },
                    new { type = "local", tag = "dns-local" }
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
                    address = new[] { "172.19.0.1/30" },
                    mtu = 1280,
                    auto_route = true,
                    strict_route = false,
                    route_address = routeAddresses,
                    stack = "system"
                }
            },
            endpoints = new object[]
            {
                new
                {
                    type = "wireguard",
                    tag = "warp-out",
                    address = localAddresses,
                    private_key = profile.PrivateKey,
                    mtu = 1280,
                    peers = new object[]
                    {
                        new
                        {
                            address = profile.EndpointHost,
                            port = profile.EndpointPort,
                            public_key = profile.PeerPublicKey,
                            allowed_ips = new[] { "0.0.0.0/0", "::/0" }
                        }
                    }
                }
            },
            outbounds = new object[]
            {
                new { type = "direct", tag = "direct-out" }
            },
            route = new
            {
                auto_detect_interface = true,
                default_domain_resolver = "dns-local",
                rules = new object[]
                {
                    new { action = "sniff" },
                    new { protocol = "dns", action = "hijack-dns" },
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
