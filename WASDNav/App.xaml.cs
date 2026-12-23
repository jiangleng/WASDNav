using Microsoft.UI.Xaml;
using WASDNav.Core;
using WASDNav.Native;
using WASDNav.Services;

namespace WASDNav;

public partial class App : Application
{
    private static Mutex? _instanceMutex;
    private MainWindow? _window;
    private TrayIcon? _tray;
    private bool _exiting;

    public static AppSettings Settings { get; private set; } = null!;
    public static InputService Input { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => Log.Write("UnhandledException: " + e.Exception);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Single instance: a second launch just exits.
        _instanceMutex = new Mutex(true, "Local\\WASDNav_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            Log.Write("Another instance is already running; exiting.");
            Environment.Exit(0);
            return;
        }

        Settings = AppSettings.Load();
        Input = new InputService(Settings);
        Input.Start();

        _window = new MainWindow(Input, Settings);

        _tray = new TrayIcon();
        _tray.OnShow += () => _window.DispatcherQueue.TryEnqueue(ShowWindow);
        _tray.OnToggleEnabled += () => _window.DispatcherQueue.TryEnqueue(() => Settings.Enabled = !Settings.Enabled);
        _tray.OnExit += () => _window.DispatcherQueue.TryEnqueue(ExitApp);
        _tray.Create();

        bool minimized = Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
        if (!minimized) _window.Activate();
        UpdateTrayTip();
        Log.Write("Started.");
    }

    public void ShowWindow()
    {
        _window?.ShowFromTray();
    }

    public void UpdateTrayTip()
    {
        if (_tray == null) return;
        var state = !Settings.Enabled ? "已关闭" : (Input.IsArmed ? "导航中 (按住左键)" : "已启用");
        _tray.SetTooltip($"WASDNav - {state}");
    }

    public void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        try { Input.Dispose(); } catch { }
        try { _tray?.Dispose(); } catch { }
        _instanceMutex?.ReleaseMutex();
        Application.Current.Exit();
        Environment.Exit(0);
    }
}
