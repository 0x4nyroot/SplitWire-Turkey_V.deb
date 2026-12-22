using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SplitWireTurkey.Core.Config;
using SplitWireTurkey.Core.Diagnostics;
using SplitWireTurkey.Core.Helpers;
using SplitWireTurkey.Core.Localization;
using SplitWireTurkey.Core.Models;
using SplitWireTurkey.Linux.Services;

namespace SplitWireTurkey.Linux.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly LinuxAppSettings _settings;
    private readonly DispatcherTimer _statusTimer;

    [ObservableProperty]
    private string _appVersion = "v1.6.0";

    [ObservableProperty]
    private string _selectedLanguage = LanguageManager.CurrentLanguage;

    [ObservableProperty]
    private bool _includeBrowsers;

    [ObservableProperty]
    private string _warpPlusKey = string.Empty;

    [ObservableProperty]
    private string _customProcessInput = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "Hazır — Yalnızca Discord tünellemesi (Oyunlar +0 ms doğrudan).";

    [ObservableProperty]
    private string _diagnosticOutput = "Bağlantı testi henüz çalıştırılmadı.";

    [ObservableProperty]
    private string _logOutput = "Logları görmek için 'Logları Yenile' butonuna tıklayın.";

    [ObservableProperty]
    private string _activeEngineBadge = "Durum kontrol ediliyor...";

    [ObservableProperty]
    private string _activeEngineColor = "#9AA4B2";

    [ObservableProperty]
    private bool _isConnected;

    [ObservableProperty]
    private string _glowColor = "#5865F2";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isDarkMode = true;

    public string ThemeButtonLabel => IsDarkMode ? "Açık" : "Koyu";

    [ObservableProperty]
    private ZapretPreset? _selectedZapretPreset;

    [ObservableProperty]
    private string _zapretArguments = string.Empty;

    public IReadOnlyList<string> AvailableLanguages => LanguageManager.SupportedLanguages;

    public IReadOnlyList<ZapretPreset> ZapretPresets { get; }

    public ObservableCollection<string> CustomProcesses { get; } = new();

    public MainWindowViewModel()
    {
        _settings = SettingsStore.Load();
        _selectedLanguage = _settings.Language;
        _includeBrowsers = _settings.IncludeBrowsers;
        _warpPlusKey = _settings.WarpPlusLicenseKey;
        _isDarkMode = _settings.IsDarkMode;
        ApplyTheme(_isDarkMode);

        foreach (var proc in _settings.CustomProcessNames)
            CustomProcesses.Add(proc);

        LanguageManager.LoadLanguage(_selectedLanguage);

        var allPresets = new List<ZapretPreset>(ZapretPresetManager.BuiltInPresets);
        allPresets.AddRange(ZapretPresetManager.LoadUserProfiles());
        ZapretPresets = allPresets;
        SelectedZapretPreset = ZapretPresets.FirstOrDefault(p => p.Name == _settings.SelectedZapretPreset)
            ?? ZapretPresets.FirstOrDefault();

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _statusTimer.Tick += async (_, _) => await RefreshServiceStatusAsync();
        _statusTimer.Start();
        _ = RefreshServiceStatusAsync();
    }

    partial void OnSelectedLanguageChanged(string value)
    {
        if (LanguageManager.LoadLanguage(value))
        {
            _settings.Language = value;
            SettingsStore.Save(_settings);
            StatusMessage = $"Dil değiştirildi: {value}";
        }
    }

    partial void OnIncludeBrowsersChanged(bool value)
    {
        _settings.IncludeBrowsers = value;
        SettingsStore.Save(_settings);
    }

    partial void OnWarpPlusKeyChanged(string value)
    {
        _settings.WarpPlusLicenseKey = value;
        SettingsStore.Save(_settings);
    }

    partial void OnSelectedZapretPresetChanged(ZapretPreset? value)
    {
        if (value == null) return;
        ZapretArguments = value.Arguments;
        _settings.SelectedZapretPreset = value.Name;
        SettingsStore.Save(_settings);
    }

    partial void OnIsDarkModeChanged(bool value)
    {
        OnPropertyChanged(nameof(ThemeButtonLabel));
        ApplyTheme(value);
        _settings.IsDarkMode = value;
        SettingsStore.Save(_settings);
    }

    [RelayCommand]
    private void ToggleTheme() => IsDarkMode = !IsDarkMode;

    private static void ApplyTheme(bool dark)
    {
        if (Application.Current != null)
            Application.Current.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    [RelayCommand]
    private void AddCustomProcess()
    {
        var name = CustomProcessInput.Trim();
        if (string.IsNullOrEmpty(name) || CustomProcesses.Contains(name, StringComparer.OrdinalIgnoreCase))
            return;

        CustomProcesses.Add(name);
        _settings.CustomProcessNames = CustomProcesses.ToList();
        SettingsStore.Save(_settings);
        CustomProcessInput = string.Empty;
    }

    [RelayCommand]
    private void RemoveCustomProcess(string? name)
    {
        if (string.IsNullOrEmpty(name)) return;
        CustomProcesses.Remove(name);
        _settings.CustomProcessNames = CustomProcesses.ToList();
        SettingsStore.Save(_settings);
    }

    [RelayCommand]
    private async Task RefreshServiceStatusAsync()
    {
        try
        {
            var singBoxActive = await SingBoxLinuxService.IsRunningAsync();
            var zapretActive = await ZapretLinuxService.IsRunningAsync();

            if (singBoxActive)
            {
                ActiveEngineBadge = "Aktif: WARP Tüneli";
                ActiveEngineColor = "#22FF88";
                GlowColor = "#6D7BFF";
                IsConnected = true;
            }
            else if (zapretActive)
            {
                ActiveEngineBadge = "Aktif: Zapret";
                ActiveEngineColor = "#00E5FF";
                GlowColor = "#00D4FF";
                IsConnected = true;
            }
            else
            {
                ActiveEngineBadge = "Pasif";
                ActiveEngineColor = "#9AA4B2";
                IsConnected = false;
            }
        }
        catch
        {
            ActiveEngineBadge = "Durum okunamadı";
            ActiveEngineColor = "#F87171";
            IsConnected = false;
        }
    }

    [RelayCommand]
    private async Task StartSingBoxWarpAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = "wgcf ile WARP profili hazırlanıyor ve sing-box başlatılıyor...";

        try
        {
            var res = await SingBoxLinuxService.InstallAndStartAsync(IncludeBrowsers, WarpPlusKey, CustomProcesses);
            StatusMessage = res.Success
                ? "sing-box + WARP aktif! Yalnızca Discord tünelleniyor (Oyunlar +0 ms doğrudan)."
                : $"Hata ({res.ExitCode}): {(string.IsNullOrEmpty(res.StdErr) ? res.StdOut : res.StdErr)}";
            await RefreshServiceStatusAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Başlatma hatası: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task StopSingBoxWarpAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = "sing-box + WARP servisi durduruluyor...";

        try
        {
            var res = await SingBoxLinuxService.StopAsync();
            StatusMessage = res.Success
                ? "sing-box + WARP durduruldu."
                : $"Durdurma hatası ({res.ExitCode}): {(string.IsNullOrEmpty(res.StdErr) ? res.StdOut : res.StdErr)}";
            await RefreshServiceStatusAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Durdurma hatası: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AutoSetupZapretAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = "Zapret otomatik kurulum başlatılıyor...";

        try
        {
            var progress = new Progress<string>(msg => StatusMessage = msg);
            var (found, matched, message) = await ZapretLinuxService.AutoSetupAsync(progress);
            StatusMessage = message;
            if (found && matched != null)
                ZapretArguments = matched.Arguments;
            await RefreshServiceStatusAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Zapret otomatik kurulum hatası: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task StartZapretPresetAsync()
    {
        if (IsBusy || string.IsNullOrWhiteSpace(ZapretArguments)) return;
        IsBusy = true;
        StatusMessage = "Zapret (nfqws + nftables) başlatılıyor...";

        try
        {
            var res = await ZapretLinuxService.StartWithArgsAsync(ZapretArguments);
            StatusMessage = res.Success
                ? "Zapret (0 ms) aktif! Yalnızca Discord trafiği işleniyor."
                : $"Zapret hatası ({res.ExitCode}): {(string.IsNullOrEmpty(res.StdErr) ? res.StdOut : res.StdErr)}";
            await RefreshServiceStatusAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Zapret başlatma hatası: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task StopZapretAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = "Zapret durduruluyor ve nftables kuralları temizleniyor...";

        try
        {
            var res = await ZapretLinuxService.StopAsync();
            StatusMessage = res.Success
                ? "Zapret durduruldu."
                : $"Zapret durdurma hatası ({res.ExitCode}): {(string.IsNullOrEmpty(res.StdErr) ? res.StdOut : res.StdErr)}";
            await RefreshServiceStatusAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Zapret durdurma hatası: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshLogsAsync()
    {
        try
        {
            var sections = new List<string>();
            const string singBoxLog = "/var/log/splitwire-turkey/singbox.log";
            if (File.Exists(singBoxLog))
            {
                var lines = await File.ReadAllLinesAsync(singBoxLog);
                sections.Add("=== sing-box.log (son 40 satır) ===");
                sections.AddRange(lines.TakeLast(40));
            }

            var journal = await LinuxServiceManager.RunAsync(
                "journalctl",
                "-u splitwire-singbox.service -u splitwire-zapret.service -n 50 --no-pager");
            sections.Add("=== systemd journal ===");
            sections.Add(string.IsNullOrWhiteSpace(journal.StdOut) ? "(Kayıt yok)" : journal.StdOut);

            LogOutput = string.Join(Environment.NewLine, sections);
        }
        catch (Exception ex)
        {
            LogOutput = $"Log okunamadı: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RunDiscordDiagnosticAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        DiagnosticOutput = "Discord DNS & TLS testi çalışıyor...";

        try
        {
            var lines = new List<string>();
            bool allTlsOk = true;
            bool anyDnsPoisoned = false;

            foreach (var host in DiscordConnectionTester.DiagnosedHosts)
            {
                var d = await DiscordConnectionTester.DiagnoseHostAsync(host);
                var sys = d.SystemIps.Length > 0 ? string.Join(", ", d.SystemIps) : "çözülemedi";
                var doh = d.DohIps.Length > 0 ? string.Join(", ", d.DohIps) : "yok";
                if (d.Tls != TlsResult.Ok) allTlsOk = false;
                if (d.DnsPoisoned) anyDnsPoisoned = true;

                var dnsTag = d.DnsPoisoned ? "Zehirli/Engelli" : "Temiz";
                var tlsTag = d.Tls == TlsResult.Ok ? "AÇIK" : d.Tls.ToString();
                lines.Add($"{host,-20} | DNS: {dnsTag,-15} ({sys}) | DoH: {doh} | TLS: {tlsTag}");
            }

            lines.Add(string.Empty);
            lines.Add(allTlsOk
                ? "SONUÇ: Discord sunucularına TLS bağlantısı BAŞARILI. (Eğer tarayıcı/uygulama DNS zehirlenmesi yaşıyorsa WARP Tüneli kullanın.)"
                : anyDnsPoisoned
                    ? "SONUÇ: İSS DNS zehirlemesi ve/veya DPI engeli tespit edildi. WARP Tüneli veya Zapret başlatın."
                    : "SONUÇ: Discord TLS bağlantısı engelleniyor. WARP Tüneli veya Zapret başlatın.");

            DiagnosticOutput = string.Join(Environment.NewLine, lines);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
