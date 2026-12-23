using System.Text.Json;

namespace WASDNav.Core;

public sealed class AppSettings
{
    public const int MinHoldMs = 50;
    public const int MaxHoldMs = 500;
    public const int DefaultHoldMs = 150;
    public const int MinTolerancePx = 1;
    public const int MaxTolerancePx = 20;
    public const int DefaultTolerancePx = 4;

    private static readonly object Gate = new();
    private volatile bool _enabled = true;
    private volatile int _holdMs = DefaultHoldMs;
    private volatile int _tolerancePx = DefaultTolerancePx;
    private volatile bool _runAtStartup;
    private volatile bool _mouseTriggerEnabled = true;
    private volatile int _triggerKeyVk;

    public static string DirectoryPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WASDNav");

    public static string FilePath { get; } = Path.Combine(DirectoryPath, "settings.json");

    /// <summary>Master switch for the WASD -> arrows remapping.</summary>
    public bool Enabled
    {
        get => _enabled;
        set { if (_enabled != value) { _enabled = value; Save(); } }
    }

    /// <summary>How long the left button must be held still before navigation mode arms.</summary>
    public int HoldThresholdMs
    {
        get => _holdMs;
        set
        {
            int v = Math.Clamp(value, MinHoldMs, MaxHoldMs);
            if (_holdMs != v) { _holdMs = v; Save(); }
        }
    }

    /// <summary>Cursor movement (px) that cancels a press as a drag.</summary>
    public int MoveTolerancePx
    {
        get => _tolerancePx;
        set
        {
            int v = Math.Clamp(value, MinTolerancePx, MaxTolerancePx);
            if (_tolerancePx != v) { _tolerancePx = v; Save(); }
        }
    }

    /// <summary>Whether holding the left mouse button still triggers navigation mode.</summary>
    public bool MouseTriggerEnabled
    {
        get => _mouseTriggerEnabled;
        set { if (_mouseTriggerEnabled != value) { _mouseTriggerEnabled = value; Save(); } }
    }

    /// <summary>Optional hold-key trigger (virtual-key code); 0 = not set.</summary>
    public int TriggerKeyVk
    {
        get => _triggerKeyVk;
        set
        {
            int v = value is >= 0 and <= 0xFF ? value : 0;
            if (_triggerKeyVk != v) { _triggerKeyVk = v; Save(); }
        }
    }

    public bool RunAtStartup
    {
        get => _runAtStartup;
        set
        {
            if (_runAtStartup != value)
            {
                _runAtStartup = value;
                try { StartupManager.SetEnabled(value); }
                catch (Exception ex) { Log.Write("RunAtStartup failed: " + ex.Message); }
                Save();
            }
        }
    }

    private sealed class Dto
    {
        public bool Enabled { get; set; } = true;
        public int HoldThresholdMs { get; set; } = DefaultHoldMs;
        public int MoveTolerancePx { get; set; } = DefaultTolerancePx;
        public bool RunAtStartup { get; set; }
        public bool MouseTriggerEnabled { get; set; } = true;
        public int TriggerKeyVk { get; set; }
    }

    public static AppSettings Load()
    {
        var s = new AppSettings();
        try
        {
            if (File.Exists(FilePath))
            {
                var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(FilePath)) ?? new Dto();
                s._enabled = dto.Enabled;
                s._holdMs = Math.Clamp(dto.HoldThresholdMs, MinHoldMs, MaxHoldMs);
                s._tolerancePx = Math.Clamp(dto.MoveTolerancePx, MinTolerancePx, MaxTolerancePx);
                // Reflect the real registry state rather than the stored flag.
                s._runAtStartup = StartupManager.IsEnabled();
                s._mouseTriggerEnabled = dto.MouseTriggerEnabled;
                s._triggerKeyVk = dto.TriggerKeyVk is >= 0 and <= 0xFF ? dto.TriggerKeyVk : 0;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Failed to load settings: " + ex.Message);
        }
        return s;
    }

    public void Save()
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(DirectoryPath);
                var dto = new Dto
                {
                    Enabled = _enabled,
                    HoldThresholdMs = _holdMs,
                    MoveTolerancePx = _tolerancePx,
                    RunAtStartup = _runAtStartup,
                    MouseTriggerEnabled = _mouseTriggerEnabled,
                    TriggerKeyVk = _triggerKeyVk,
                };
                File.WriteAllText(FilePath, JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        catch (Exception ex)
        {
            Log.Write("Failed to save settings: " + ex.Message);
        }
    }
}
