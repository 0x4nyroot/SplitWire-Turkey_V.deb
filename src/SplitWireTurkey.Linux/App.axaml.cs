using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using SplitWireTurkey.Core.Localization;
using SplitWireTurkey.Linux.ViewModels;
using SplitWireTurkey.Linux.Views;

namespace SplitWireTurkey.Linux;

public partial class App : Application
{
    private TrayIcon? _trayIcon;
    private MainWindow? _mainWindow;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        LanguageManager.LoadLanguage("TR");
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            _mainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel()
            };
            desktop.MainWindow = _mainWindow;

            SetupTrayIcon(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetupTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var showItem = new NativeMenuItem("Pencereyi Göster");
        showItem.Click += (_, _) => ShowMainWindow();

        var exitItem = new NativeMenuItem("Çıkış");
        exitItem.Click += (_, _) =>
        {
            if (_mainWindow != null)
            {
                _mainWindow.AllowClose = true;
                _mainWindow.Close();
            }
            _trayIcon?.Dispose();
            desktop.Shutdown();
        };

        var menu = new NativeMenu();
        menu.Items.Add(showItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(exitItem);

        WindowIcon? icon = null;
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://SplitWireTurkey.Linux/Assets/splitwire-logo-128.png"));
            icon = new WindowIcon(stream);
        }
        catch
        {
            // İkon yüklenemezse tepsi ikonu ikonsuz devam eder
        }

        _trayIcon = new TrayIcon
        {
            ToolTipText = "SplitWire-Turkey (Arka Planda Çalışıyor)",
            Icon = icon,
            Menu = menu,
            IsVisible = true
        };
        _trayIcon.Clicked += (_, _) => ShowMainWindow();
    }

    private void ShowMainWindow()
    {
        if (_mainWindow == null) return;
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }
}
