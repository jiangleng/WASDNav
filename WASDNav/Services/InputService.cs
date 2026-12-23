using WASDNav.Core;
using WASDNav.Native;

namespace WASDNav.Services;

public sealed class InputService : IDisposable
{
    private readonly AppSettings _settings;
    private readonly MouseStateTracker _tracker;
    private readonly KeyboardHook _hook;
    private readonly MouseHook _mouseHook;
    private readonly object _gate = new();
    private readonly object _mouseGate = new();
    private readonly object _captureGate = new();
    private volatile bool _physicalLeftDown;
    private volatile bool _syntheticUpSent;
    private volatile int _triggerKeyDownVk;
    private volatile bool _capturing;
    private Action<int?>? _captureCallback;
    private readonly HashSet<int> _swallowed = new();
    private volatile bool _disposed;

    /// <summary>Mouse-hold mode is armed.</summary>
    public bool IsMouseArmed => _settings.Enabled && _settings.MouseTriggerEnabled && _tracker.IsArmed;

    /// <summary>Hold-key mode is armed (the configured trigger key is physically down).</summary>
    public bool IsKeyArmed
    {
        get
        {
            int k = _settings.TriggerKeyVk;
            return _settings.Enabled && k != 0 && _triggerKeyDownVk == k;
        }
    }

    public bool IsArmed => IsMouseArmed || IsKeyArmed;

    public bool IsCapturing => _capturing;

    /// <summary>Capture the next key press as the trigger key; Esc cancels (callback gets null).</summary>
    public void BeginKeyCapture(Action<int?> onCaptured)
    {
        lock (_captureGate) _captureCallback = onCaptured;
        _capturing = true;
    }

    public InputService(AppSettings settings)
    {
        _settings = settings;
        _mouseHook = new MouseHook { OnLeftDown = HandleLeftDown, OnLeftUp = HandleLeftUp };
        _tracker = new MouseStateTracker(settings, () => _physicalLeftDown);
        _hook = new KeyboardHook { OnKeyDown = HandleKeyDown, OnKeyUp = HandleKeyUp };
    }

    public void Start()
    {
        _mouseHook.Start();
        _tracker.Start();
        _hook.Start();
    }

    private bool HandleLeftDown()
    {
        lock (_mouseGate)
        {
            _physicalLeftDown = true;
            _syntheticUpSent = false;
        }
        return false;
    }

    private bool HandleLeftUp()
    {
        lock (_mouseGate)
        {
            _physicalLeftDown = false;
            if (_syntheticUpSent)
            {
                // We already released the button on the app's behalf; swallow the duplicate physical up
                // so controls don't reset their caret/selection to the mouse position.
                _syntheticUpSent = false;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Lazily inject a left-button release the first time we actually navigate in a hold:
    /// while the left button is physically down, text controls keep mouse capture and ignore arrow keys.
    /// </summary>
    private void ReleaseMouseForNavigation()
    {
        lock (_mouseGate)
        {
            if (!_physicalLeftDown || _syntheticUpSent) return;
            _syntheticUpSent = true;
        }
        InputSender.SendLeftButtonUp();
    }

    private static ArrowKey? MapArrow(int vk) => vk switch
    {
        0x57 => ArrowKey.Up,    // W
        0x41 => ArrowKey.Left,  // A
        0x53 => ArrowKey.Down,  // S
        0x44 => ArrowKey.Right, // D
        _ => null,
    };

    private bool HandleKeyDown(int vk)
    {
        if (_disposed) return false;

        if (_capturing)
        {
            int? captured = vk == KeyNames.VkEscape ? (int?)null : vk;
            Action<int?>? cb;
            lock (_captureGate) { cb = _captureCallback; _captureCallback = null; }
            _capturing = false;
            cb?.Invoke(captured);
            return true;
        }

        // Trigger key: holding it arms navigation. A non-WASD trigger key is swallowed
        // (including auto-repeats) so holding it doesn't type into the foreground app.
        int triggerVk = _settings.TriggerKeyVk;
        bool wasTrigger = false;
        if (_settings.Enabled && triggerVk != 0 && vk == triggerVk)
        {
            _triggerKeyDownVk = vk;
            wasTrigger = true;
            if (MapArrow(vk) == null) return true;
        }

        var arrow = MapArrow(vk);
        if (arrow == null) return false;

        bool already;
        lock (_gate) already = _swallowed.Contains(vk);

        if (already || IsArmed)
        {
            if (!already) ReleaseMouseForNavigation();
            lock (_gate) _swallowed.Add(vk);
            InputSender.SendArrow(arrow.Value, true);
            return true;
        }
        return wasTrigger && !_settings.Enabled;
    }

    private bool HandleKeyUp(int vk)
    {
        if (_capturing) return true;

        int triggerVk = _settings.TriggerKeyVk;
        bool wasTrigger = false;
        if (triggerVk != 0 && vk == triggerVk && _triggerKeyDownVk == vk)
        {
            _triggerKeyDownVk = 0;
            wasTrigger = true;
        }

        var arrow = MapArrow(vk);
        if (arrow == null) return wasTrigger;

        bool was;
        lock (_gate) was = _swallowed.Remove(vk);
        if (was)
        {
            InputSender.SendArrow(arrow.Value, false);
            return true;
        }
        return wasTrigger;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _capturing = false;
        _triggerKeyDownVk = 0;
        _hook.Dispose();
        _mouseHook.Dispose();
        _tracker.Dispose();

        // Release any arrows still held down so none stick.
        lock (_gate)
        {
            foreach (var vk in _swallowed)
            {
                var arrow = MapArrow(vk);
                if (arrow != null) InputSender.SendArrow(arrow.Value, false);
            }
            _swallowed.Clear();
        }
    }
}
