using System.Diagnostics;
using WASDNav.Native;

namespace WASDNav.Core;

/// <summary>
/// Polls the left mouse button (15 ms) and decides when navigation mode is "armed":
/// button held down, cursor not moved beyond tolerance, held for at least HoldThresholdMs.
/// </summary>
public sealed class MouseStateTracker : IDisposable
{
    private const int PollIntervalMs = 15;

    private readonly AppSettings _settings;
    private readonly Func<bool> _isLeftDown;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _stop = new(false);
    private volatile bool _armed;
    private bool _prevDown;
    private long _downAtMs;
    private Win32.POINT _downPos;
    private bool _moved;

    public bool IsArmed => _armed;

    public MouseStateTracker(AppSettings settings, Func<bool> isLeftDown)
    {
        _settings = settings;
        _isLeftDown = isLeftDown;
        _thread = new Thread(Run) { IsBackground = true, Name = "WASDNav.MouseTracker" };
    }

    public void Start() => _thread.Start();

    private void Run()
    {
        var sw = Stopwatch.StartNew();
        while (!_stop.IsSet)
        {
            try
            {
                Poll(sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                Log.Write("Mouse tracker error: " + ex.Message);
            }
            _stop.Wait(PollIntervalMs);
        }
        _armed = false;
    }

    private void Poll(long nowMs)
    {
        // Physical button state from the mouse hook: GetAsyncKeyState would report up after we inject a synthetic release.
        bool down = _isLeftDown();
        Win32.GetCursorPos(out var pt);

        if (!down)
        {
            _prevDown = false;
            _moved = false;
            _armed = false;
            return;
        }

        if (!_prevDown)
        {
            _prevDown = true;
            _moved = false;
            _downAtMs = nowMs;
            _downPos = pt;
            _armed = false;
            return;
        }

        if (!_moved)
        {
            long dx = pt.X - _downPos.X;
            long dy = pt.Y - _downPos.Y;
            long tol = _settings.MoveTolerancePx;
            if (dx * dx + dy * dy > tol * tol) _moved = true;
        }

        _armed = !_moved
                 && _settings.Enabled
                 && (nowMs - _downAtMs >= _settings.HoldThresholdMs);
    }

    public void Dispose()
    {
        _stop.Set();
        _thread.Join(500);
        _armed = false;
    }
}
