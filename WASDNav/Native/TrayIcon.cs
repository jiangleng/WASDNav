using System.Runtime.InteropServices;
using WASDNav.Core;

namespace WASDNav.Native;

/// <summary>
/// Tray icon on its own thread with a hidden window:
/// left click = show settings, right click = popup menu (open / toggle / exit).
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const uint TrayIconId = 1;
    private const uint CmdShow = 1001;
    private const uint CmdToggle = 1002;
    private const uint CmdExit = 1003;
    private const uint WmRefreshTip = Win32.WM_APP + 2;
    private const uint WmShutdown = Win32.WM_APP + 3;

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new(false);
    private readonly Win32.WndProc _wndProc;
    private readonly string _className = "WASDNavTrayWindow_" + Guid.NewGuid().ToString("N");
    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private IntPtr _hInstance;
    private uint _taskbarCreatedMsg;
    private volatile string _tooltip = "WASDNav";
    private bool _disposed;

    public event Action? OnShow;
    public event Action? OnToggleEnabled;
    public event Action? OnExit;
    public Func<bool>? IsEnabled { get; set; }

    public TrayIcon()
    {
        _wndProc = WndProc;
        _thread = new Thread(Run) { IsBackground = true, Name = "WASDNav.Tray" };
    }

    public void Create()
    {
        _thread.Start();
        if (!_ready.Wait(3000))
            Log.Write("Tray icon thread did not become ready.");
    }

    public void SetTooltip(string text)
    {
        _tooltip = text;
        var hwnd = _hwnd;
        if (hwnd != IntPtr.Zero) Win32.PostMessageW(hwnd, WmRefreshTip, IntPtr.Zero, IntPtr.Zero);
    }

    private void Run()
    {
        _hInstance = Win32.GetModuleHandleW(null);
        _taskbarCreatedMsg = Win32.RegisterWindowMessageW("TaskbarCreated");

        var wc = new Win32.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<Win32.WNDCLASSEX>(),
            style = 0,
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = _hInstance,
            lpszClassName = _className,
        };
        ushort atom = Win32.RegisterClassExW(ref wc);
        if (atom == 0)
        {
            Log.Write("RegisterClassEx failed: " + Marshal.GetLastWin32Error());
            _ready.Set();
            return;
        }

        _hwnd = Win32.CreateWindowExW(0, _className, "WASDNav", 0, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, _hInstance, IntPtr.Zero);
        if (_hwnd == IntPtr.Zero)
        {
            Log.Write("CreateWindowEx failed: " + Marshal.GetLastWin32Error());
            _ready.Set();
            return;
        }

        _hIcon = LoadAppIcon();
        if (_hIcon == IntPtr.Zero) _hIcon = Win32.LoadIconW(IntPtr.Zero, Win32.IDI_APPLICATION);
        if (!AddIcon()) Log.Write("Shell_NotifyIcon NIM_ADD failed: " + Marshal.GetLastWin32Error());

        _ready.Set();

        while (Win32.GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            Win32.TranslateMessage(ref msg);
            Win32.DispatchMessageW(ref msg);
        }

        Log.Write("Tray thread exited.");
    }

    private static IntPtr LoadAppIcon()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "WASDNav.ico");
            if (!File.Exists(path)) return IntPtr.Zero;
            int cx = Win32.GetSystemMetrics(Win32.SM_CXSMICON);
            int cy = Win32.GetSystemMetrics(Win32.SM_CYSMICON);
            var h = Win32.LoadImageW(IntPtr.Zero, path, Win32.IMAGE_ICON, cx, cy, Win32.LR_LOADFROMFILE);
            if (h == IntPtr.Zero) Log.Write("LoadImageW(Assets/WASDNav.ico) failed: " + Marshal.GetLastWin32Error());
            return h;
        }
        catch (Exception ex)
        {
            Log.Write("LoadAppIcon failed: " + ex.Message);
            return IntPtr.Zero;
        }
    }

    private Win32.NOTIFYICONDATA BuildData(uint flags)
    {
        return new Win32.NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<Win32.NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = TrayIconId,
            uFlags = flags,
            uCallbackMessage = Win32.WM_TRAYICON,
            hIcon = _hIcon,
            szTip = _tooltip,
            szInfo = "",
            szInfoTitle = "",
        };
    }

    private bool AddIcon()
    {
        var data = BuildData(Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP);
        return Win32.Shell_NotifyIconW(Win32.NIM_ADD, ref data);
    }

    private void RemoveIcon()
    {
        if (_hwnd == IntPtr.Zero) return;
        var data = BuildData(0);
        Win32.Shell_NotifyIconW(Win32.NIM_DELETE, ref data);
    }

    private void RefreshTip()
    {
        var data = BuildData(Win32.NIF_TIP);
        Win32.Shell_NotifyIconW(Win32.NIM_MODIFY, ref data);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (msg == Win32.WM_TRAYICON)
            {
                int mouseMsg = (int)(lParam.ToInt64() & 0xFFFF);
                if (mouseMsg == Win32.WM_LBUTTONUP)
                {
                    OnShow?.Invoke();
                }
                else if (mouseMsg == Win32.WM_RBUTTONUP || mouseMsg == Win32.WM_CONTEXTMENU)
                {
                    ShowMenu(hWnd);
                }
                return IntPtr.Zero;
            }

            if (msg == Win32.WM_COMMAND)
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                switch (id)
                {
                    case CmdShow: OnShow?.Invoke(); break;
                    case CmdToggle: OnToggleEnabled?.Invoke(); break;
                    case CmdExit: OnExit?.Invoke(); break;
                }
                return IntPtr.Zero;
            }

            if (msg == WmRefreshTip)
            {
                RefreshTip();
                return IntPtr.Zero;
            }

            if (msg == WmShutdown)
            {
                RemoveIcon();
                Win32.DestroyWindow(hWnd);
                Win32.PostMessageW(hWnd, Win32.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                return IntPtr.Zero;
            }

            if (_taskbarCreatedMsg != 0 && msg == _taskbarCreatedMsg)
            {
                AddIcon();
                return IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Tray WndProc error: " + ex);
        }
        return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void ShowMenu(IntPtr hWnd)
    {
        Win32.GetCursorPos(out var pt);
        IntPtr menu = Win32.CreatePopupMenu();
        if (menu == IntPtr.Zero) return;

        bool enabled = IsEnabled?.Invoke() ?? true;
        Win32.AppendMenuW(menu, Win32.MF_STRING, (UIntPtr)CmdShow, "打开设置");
        Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, UIntPtr.Zero, null);
        Win32.AppendMenuW(menu, Win32.MF_STRING | (enabled ? Win32.MF_CHECKED : 0), (UIntPtr)CmdToggle, "启用 WASD 导航");
        Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, UIntPtr.Zero, null);
        Win32.AppendMenuW(menu, Win32.MF_STRING, (UIntPtr)CmdExit, "退出");

        Win32.SetForegroundWindow(hWnd);
        Win32.TrackPopupMenu(menu, Win32.TPM_RIGHTBUTTON | Win32.TPM_BOTTOMALIGN, pt.X, pt.Y, 0, hWnd, IntPtr.Zero);
        Win32.PostMessageW(hWnd, Win32.WM_NULL, IntPtr.Zero, IntPtr.Zero);
        Win32.DestroyMenu(menu);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var hwnd = _hwnd;
        if (hwnd != IntPtr.Zero)
        {
            Win32.PostMessageW(hwnd, WmShutdown, IntPtr.Zero, IntPtr.Zero);
            _thread.Join(1500);
        }
    }
}
