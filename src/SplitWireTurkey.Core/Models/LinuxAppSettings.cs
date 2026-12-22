namespace SplitWireTurkey.Core.Models;

public enum TunnelEngine
{
    None,
    SingBoxWarp,
    ZapretNfqws
}

public sealed class LinuxAppSettings
{
    public string Language { get; set; } = "TR";
    public bool IsDarkMode { get; set; } = true;
    public TunnelEngine PreferredEngine { get; set; } = TunnelEngine.SingBoxWarp;
    public bool IncludeBrowsers { get; set; }
    public string WarpPlusLicenseKey { get; set; } = string.Empty;
    public string SelectedZapretPreset { get; set; } = string.Empty;
    public List<string> CustomProcessNames { get; set; } = new();
}
