using System.Runtime.InteropServices;
using WASDNav.Core;

namespace WASDNav.Native;

/// <summary>
/// Global low-level mouse hook that tracks the physical left button state
/// (down / up / drag) and lets the app swallow a release it already synthesized.
/// Our own injected left-up is tagged with <see cref="Win32.SyntheticMouseTag"/> and ignored here.
/// </summary>
public sealed class MouseHook : IDisposable
{
    private static MouseHook? _current;

    private readonly Win32.LowLevelMouseProc _proc;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new(false);
    private uint _threadId;
    private volatile bool _disposed;

    /// <summary>Physical left button pressed. Return true to swallow.</summary>
    public Func<bool>? OnLeftDown { get; set; }

    /// <summary>Physical left button released. Return true to swallow.</summary>
    public Func<bool>? OnLeftUp { get; set; }

    public MouseHook()
    {
        _proc = HookCallback;
        _thread = new Thread(Run) { IsBackground = true, Name = "WASDNav.MouseHook" };
    }

    public void Start()
    {
        _thread.Start();
        _ready.Wait(3000);
    }

    private void Run()
    {
        _current = this;
        _threadId = Win32.GetCurrentThreadId();
        IntPtr hMod = Win32.GetModuleHandleW(null);
        IntPtr hook = Win32.SetWindowsHookExW(Win32.WH_MOUSE_LL, _proc, hMod, 0);
        if (hook == IntPtr.Zero)
            Log.Write("SetWindowsHookEx(mouse) failed: " + Marshal.GetLastWin32Error());
        else
            Log.Write("Mouse hook installed.");

        _ready.Set();

        while (Win32.GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            Win32.TranslateMessage(ref msg);
            Win32.DispatchMessageW(ref msg);
        }

        if (hook != IntPtr.Zero) Win32.UnhookWindowsHookEx(hook);
        Log.Write("Mouse hook removed.");
    }

    private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        var self = _current;
        if (nCode >= 0 && self != null && !self._disposed)
        {
            try
            {
                var info = Marshal.PtrToStructure<Win32.MSLLHOOKSTRUCT>(lParam);
                if (info.dwExtraInfo != Win32.SyntheticMouseTag)
                {
                    int msg = wParam.ToInt32();
                    if (msg == Win32.WM_LBUTTONDOWN)
                    {
                        if (self.OnLeftDown?.Invoke() == true) return (IntPtr)1;
                    }
                    else if (msg == Win32.WM_LBUTTONUP)
                    {
                        if (self.OnLeftUp?.Invoke() == true) return (IntPtr)1;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("Mouse hook callback error: " + ex);
            }
        }
        return Win32.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var deadline = Environment.TickCount64 + 1000;
        while (_thread.IsAlive && Environment.TickCount64 < deadline)
        {
            if (_threadId != 0) Win32.PostThreadMessageW(_threadId, Win32.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _thread.Join(30);
        }
    }
}
