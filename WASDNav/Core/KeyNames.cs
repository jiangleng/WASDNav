namespace WASDNav.Core;

/// <summary>Human-friendly names for virtual-key codes (used by the trigger-key setting).</summary>
public static class KeyNames
{
    public const int VkEscape = 0x1B;

    public static string GetName(int vk) => vk switch
    {
        0 => "未设置",
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x13 => "Pause",
        0x14 => "CapsLock",
        0x1B => "Esc",
        0x20 => "Space",
        0x21 => "PageUp",
        0x22 => "PageDown",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "←",
        0x26 => "↑",
        0x27 => "→",
        0x28 => "↓",
        0x2C => "PrintScreen",
        0x2D => "Insert",
        0x2E => "Delete",
        0x5B => "左 Win",
        0x5C => "右 Win",
        0x5D => "Menu",
        0x5F => "Sleep",
        0x90 => "NumLock",
        0x91 => "ScrollLock",
        0xA0 => "左 Shift",
        0xA1 => "右 Shift",
        0xA2 => "左 Ctrl",
        0xA3 => "右 Ctrl",
        0xA4 => "左 Alt",
        0xA5 => "右 Alt",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        0xE2 => "OEM 102",
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => "小键盘 " + (vk - 0x60),
        >= 0x6A and <= 0x6F => "小键盘 " + ((vk - 0x6A) switch
        {
            0 => "*",
            1 => "+",
            2 => "-",
            3 => ".",
            4 => "/",
            _ => "键",
        }),
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
        _ => $"VK 0x{vk:X2}",
    };
}
