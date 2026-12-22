namespace SplitWireTurkey.Core.Config;

public sealed record ZapretPreset(string Name, string Arguments, bool IsUserProfile = false);

/// <summary>
/// Linux nfqws için hazır İSS önayarları, Discord hostlist'i ve XDG profil deposu.
/// </summary>
public static class ZapretPresetManager
{
    public const string DiscordHostlistPath = "/etc/splitwire-turkey/discord-hosts.txt";

    public static readonly string[] DiscordHosts =
    {
        "discord.com",
        "discord.gg",
        "discordapp.com",
        "discordapp.net",
        "discord.media",
        "discordcdn.com",
        "gateway.discord.gg",
        "updates.discord.com"
    };

    public static string BuildDiscordHostlistContent() =>
        string.Join(Environment.NewLine, DiscordHosts) + Environment.NewLine;

    public static IReadOnlyList<ZapretPreset> BuiltInPresets { get; } = new[]
    {
        new ZapretPreset(
            "Standart (Discord Hostlist - Fake+Split2)",
            $"--filter-tcp=80,443 --hostlist={DiscordHostlistPath} --dpi-desync=fake,split2 --dpi-desync-ttl=5 --dpi-desync-fooling=md5sig --new --filter-udp=443,50000-65535 --dpi-desync=fake --dpi-desync-repeats=6"),
        new ZapretPreset(
            "Türk Telekom (Multisplit + UDP Fake)",
            $"--filter-tcp=80,443 --hostlist={DiscordHostlistPath} --dpi-desync=multisplit --dpi-desync-split-pos=1,midsld --dpi-desync-repeats=2 --new --filter-udp=443,50000-65535 --dpi-desync=fake --dpi-desync-repeats=8"),
        new ZapretPreset(
            "Superonline / Turkcell (Split2 + Badsum)",
            $"--filter-tcp=80,443 --hostlist={DiscordHostlistPath} --dpi-desync=fake,split2 --dpi-desync-fooling=badsum --dpi-desync-repeats=4 --new --filter-udp=443,50000-65535 --dpi-desync=fake --dpi-desync-repeats=6"),
        new ZapretPreset(
            "Vodafone / Kablonet (Disorder2)",
            $"--filter-tcp=80,443 --hostlist={DiscordHostlistPath} --dpi-desync=fake,disorder2 --dpi-desync-ttl=4 --dpi-desync-fooling=md5sig --new --filter-udp=443,50000-65535 --dpi-desync=fake --dpi-desync-repeats=6")
    };

    public static string GetUserProfilesFilePath()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "splitwire-turkey",
            "profiles");
        return Path.Combine(dir, "zapret-profiles.txt");
    }

    public static List<ZapretPreset> LoadUserProfiles()
    {
        var path = GetUserProfilesFilePath();
        if (!File.Exists(path))
            return new List<ZapretPreset>();

        var list = new List<ZapretPreset>();
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                continue;

            var idx = line.IndexOf(':');
            if (idx <= 0) continue;

            var name = line[..idx].Trim();
            var args = line[(idx + 1)..].Trim();
            if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(args))
                list.Add(new ZapretPreset(name, args, IsUserProfile: true));
        }
        return list;
    }

    public static void SaveUserProfile(string name, string arguments)
    {
        var path = GetUserProfilesFilePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var profiles = LoadUserProfiles()
            .Where(p => !string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            .ToList();
        profiles.Add(new ZapretPreset(name.Trim(), arguments.Trim(), IsUserProfile: true));

        var lines = profiles.Select(p => $"{p.Name}:{p.Arguments}");
        File.WriteAllLines(path, lines);
    }
}
