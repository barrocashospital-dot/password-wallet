using System.Windows.Threading;

namespace Vault.App.Services;

public sealed class IdleLockService
{
    private readonly DispatcherTimer _timer;
    private readonly TimeSpan _defaultTimeout;

    public event Action? Idle;

    public TimeSpan Timeout => _timer.Interval;

    public IdleLockService(TimeSpan timeout)
    {
        _defaultTimeout = timeout;
        _timer = new DispatcherTimer { Interval = timeout };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Idle?.Invoke();
        };
    }

    public void Reset()
    {
        _timer.Stop();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    public void UseTimeout(TimeSpan? timeout)
    {
        var next = timeout ?? _defaultTimeout;
        if (_timer.Interval != next) _timer.Interval = next;
    }
}
