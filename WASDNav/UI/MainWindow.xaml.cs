using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WASDNav.Core;
using WASDNav.Native;
using WASDNav.Services;
using Windows.Graphics;
using Windows.UI;

namespace WASDNav;

public sealed partial class MainWindow : Window
{
    private readonly InputService _input;
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _timer;
    private bool _ready;

    private static readonly SolidColorBrush ArmedBrush = new(Color.FromArgb(255, 0x5C, 0xC0, 0x6C));
    private static readonly SolidColorBrush IdleBrush = new(Color.FromArgb(255, 0xC9, 0x8B, 0x2E));
    private static readonly SolidColorBrush OffBrush = new(Color.FromArgb(255, 0x8A, 0x8A, 0x8A));

    public MainWindow(InputService input, AppSettings settings)
    {
        _input = input;
        _settings = settings;

        InitializeComponent();
        Title = "WASD 导航";

        try { SystemBackdrop = new MicaBackdrop(); } catch { }

        SetWindowIcon();
        AppWindow.Resize(new SizeInt32(560, 860));
        CenterOnScreen();
        AppWindow.Closing += OnClosing;

        EnabledSwitch.IsOn = settings.Enabled;
        MouseTriggerSwitch.IsOn = settings.MouseTriggerEnabled;
        HoldSlider.Value = settings.HoldThresholdMs;
        ToleranceSlider.Value = settings.MoveTolerancePx;
        StartupSwitch.IsOn = settings.RunAtStartup;

        UpdateThresholdLabels();
        UpdateTriggerKeyUi();
        UpdateStatus();
        _ready = true;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) =>
        {
            UpdateStatus();
            (Application.Current as App)?.UpdateTrayTip();
        };
        _timer.Start();
    }

    private void SetWindowIcon()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "WASDNav.ico");
            if (File.Exists(path)) AppWindow.SetIcon(path);
        }
        catch (Exception ex)
        {
            Log.Write("SetWindowIcon failed: " + ex.Message);
        }
    }

    private void CenterOnScreen()
    {
        try
        {
            var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            var work = display.WorkArea;
            int w = AppWindow.Size.Width;
            int h = AppWindow.Size.Height;
            AppWindow.Move(new PointInt32(work.X + (work.Width - w) / 2, work.Y + (work.Height - h) / 2));
        }
        catch
        {
            // Centering is cosmetic.
        }
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        // Close = hide to tray; exit is from the tray menu.
        args.Cancel = true;
        sender.Hide();
    }

    public void ShowFromTray()
    {
        try
        {
            AppWindow.Show();
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            Win32.SetForegroundWindow(hwnd);
            Activate();
        }
        catch (Exception ex)
        {
            Log.Write("ShowFromTray failed: " + ex.Message);
        }
    }

    private void EnabledSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _settings.Enabled = EnabledSwitch.IsOn;
        UpdateStatus();
    }

    private void MouseTriggerSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _settings.MouseTriggerEnabled = MouseTriggerSwitch.IsOn;
        UpdateStatus();
    }

    private void CaptureKeyButton_Click(object sender, RoutedEventArgs e)
    {
        CaptureKeyButton.Content = "请按下按键…（Esc 取消）";
        _input.BeginKeyCapture(vk => DispatcherQueue.TryEnqueue(() =>
        {
            if (vk != null) _settings.TriggerKeyVk = vk.Value;
            UpdateTriggerKeyUi();
            UpdateStatus();
            (Application.Current as App)?.UpdateTrayTip();
        }));
    }

    private void ClearKeyButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.TriggerKeyVk = 0;
        UpdateTriggerKeyUi();
        UpdateStatus();
        (Application.Current as App)?.UpdateTrayTip();
    }

    private void UpdateTriggerKeyUi()
    {
        int vk = _settings.TriggerKeyVk;
        if (_input.IsCapturing)
        {
            CaptureKeyButton.Content = "请按下按键…（Esc 取消）";
        }
        else
        {
            CaptureKeyButton.Content = vk == 0
                ? "点击设置触发按键"
                : $"触发按键：{KeyNames.GetName(vk)}（点击重新设置）";
        }
        ClearKeyButton.IsEnabled = vk != 0;
    }

    private void HoldSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!_ready) return;
        _settings.HoldThresholdMs = (int)Math.Round(HoldSlider.Value);
        UpdateThresholdLabels();
    }

    private void ToleranceSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!_ready) return;
        _settings.MoveTolerancePx = (int)Math.Round(ToleranceSlider.Value);
        UpdateThresholdLabels();
    }

    private void StartupSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _settings.RunAtStartup = StartupSwitch.IsOn;
    }

    private void UpdateThresholdLabels()
    {
        HoldValueText.Text = $"按住左键静止 {_settings.HoldThresholdMs} ms 后进入导航模式（范围 {AppSettings.MinHoldMs}–{AppSettings.MaxHoldMs} ms）";
        ToleranceValueText.Text = $"鼠标移动超过 {_settings.MoveTolerancePx} px 视为拖拽、取消本次导航（范围 {AppSettings.MinTolerancePx}–{AppSettings.MaxTolerancePx} px）";
    }

    private void UpdateStatus()
    {
        if (!_settings.Enabled)
        {
            StatusText.Text = "已关闭 — 打开总开关后生效";
            StatusDot.Fill = OffBrush;
        }
        else if (_input.IsKeyArmed)
        {
            StatusText.Text = $"导航中（按住 {KeyNames.GetName(_settings.TriggerKeyVk)}）：WASD → ↑ ← ↓ →";
            StatusDot.Fill = ArmedBrush;
        }
        else if (_input.IsArmed)
        {
            StatusText.Text = "导航中（鼠标按住不动）：WASD → ↑ ← ↓ →";
            StatusDot.Fill = ArmedBrush;
        }
        else
        {
            var parts = new List<string>();
            if (_settings.MouseTriggerEnabled)
                parts.Add($"按住鼠标左键静止 {_settings.HoldThresholdMs} ms");
            if (_settings.TriggerKeyVk != 0)
                parts.Add($"按住 {KeyNames.GetName(_settings.TriggerKeyVk)}");
            StatusText.Text = parts.Count > 0 ? "等待：" + string.Join(" 或 ", parts) : "未设置触发方式";
            StatusDot.Fill = IdleBrush;
        }
    }
}
