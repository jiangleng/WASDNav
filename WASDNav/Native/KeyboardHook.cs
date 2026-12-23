using System.Runtime.InteropServices;
using WASDNav.Core;

namespace WASDNav.Native;

/// <summary>
/// Global low-level keyboard hook hosted on its own message-loop thread.
/// Handlers return true to swallow the key.
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private static KeyboardHook? _current;

    private readonly Win32.LowLevelKeyboardProc _proc;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new(false);
    private uint _threadId;
    private volatile bool _disposed;

    public Func<int, bool>? OnKeyDown { get; set; }
    public Func<int, bool>? OnKeyUp { get; set; }

    public KeyboardHook()
    {
        _proc = HookCallback;
        _thread = new Thread(Run) { IsBackground = true, Name = "WASDNav.KeyboardHook" };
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
        IntPtr hook = Win32.SetWindowsHookExW(Win32.WH_KEYBOARD_LL, _proc, hMod, 0);
        if (hook == IntPtr.Zero)
            Log.Write("SetWindowsHookEx failed: " + Marshal.GetLastWin32Error());
        else
            Log.Write("Keyboard hook installed.");

        _ready.Set();

        while (Win32.GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            Win32.TranslateMessage(ref msg);
            Win32.DispatchMessageW(ref msg);
        }

        if (hook != IntPtr.Zero) Win32.UnhookWindowsHookEx(hook);
        Log.Write("Keyboard hook removed.");
    }

    private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        var self = _current;
        if (nCode >= 0 && self != null && !self._disposed)
        {
            try
            {
                var info = Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam);
                int msg = wParam.ToInt32();
                if (msg == Win32.WM_KEYDOWN || msg == Win32.WM_SYSKEYDOWN)
                {
                    if (self.OnKeyDown?.Invoke((int)info.vkCode) == true) return (IntPtr)1;
                }
                else if (msg == Win32.WM_KEYUP || msg == Win32.WM_SYSKEYUP)
                {
                    if (self.OnKeyUp?.Invoke((int)info.vkCode) == true) return (IntPtr)1;
                }
            }
            catch (Exception ex)
            {
                Log.Write("Hook callback error: " + ex);
            }
        }
        return Win32.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // Post WM_QUIT to the hook thread's message loop; retry until it exits.
        var deadline = Environment.TickCount64 + 1000;
        while (_thread.IsAlive && Environment.TickCount64 < deadline)
        {
            if (_threadId != 0) Win32.PostThreadMessageW(_threadId, Win32.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _thread.Join(30);
        }
    }
}
