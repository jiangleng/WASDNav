using System.Runtime.InteropServices;

namespace WASDNav.Native;

/// <summary>Scan codes for directional keys (set 1, all extended).</summary>
public enum ArrowKey : ushort
{
    Up = 0x48,
    Left = 0x4B,
    Down = 0x50,
    Right = 0x4D,
}

/// <summary>Emits arrow key events via SendInput (scan code + extended flag).</summary>
internal static class InputSender
{
    public static void SendArrow(ArrowKey key, bool down)
    {
        var input = new Win32.INPUT
        {
            type = Win32.INPUT_KEYBOARD,
            u = new Win32.INPUTUNION
            {
                ki = new Win32.KEYBDINPUT
                {
                    wVk = 0,
                    wScan = (ushort)key,
                    dwFlags = Win32.KEYEVENTF_SCANCODE
                              | Win32.KEYEVENTF_EXTENDEDKEY
                              | (down ? 0u : Win32.KEYEVENTF_KEYUP),
                    time = 0,
                    dwExtraInfo = IntPtr.Zero,
                },
            },
        };
        var arr = new[] { input };
        Win32.SendInput(1, arr, Marshal.SizeOf<Win32.INPUT>());
    }

    /// <summary>
    /// Releases the left mouse button on behalf of the target app while the physical button is still held,
    /// so text controls stop their mouse-capture state and accept arrow keys. Tagged so our own mouse hook
    /// ignores it.
    /// </summary>
    public static void SendLeftButtonUp()
    {
        var input = new Win32.INPUT
        {
            type = 0, // INPUT_MOUSE
            u = new Win32.INPUTUNION
            {
                mi = new Win32.MOUSEINPUT
                {
                    dx = 0,
                    dy = 0,
                    mouseData = 0,
                    dwFlags = Win32.MOUSEEVENTF_LEFTUP,
                    time = 0,
                    dwExtraInfo = Win32.SyntheticMouseTag,
                },
            },
        };
        var arr = new[] { input };
        Win32.SendInput(1, arr, Marshal.SizeOf<Win32.INPUT>());
    }
}
