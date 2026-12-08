using YomiGui.Models;

namespace YomiGui.Services.Notifications;

/// <summary>Shows notifications as toasts that disappear after a fixed lifetime.</summary>
public sealed class ToastService : IDisposable
{
    private readonly NotificationCenter _center;
    private readonly TimeProvider _time;

    /// <summary>Starts showing every notification added to <paramref name="center"/> as a toast.</summary>
    public ToastService(NotificationCenter center, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(center);
        ArgumentNullException.ThrowIfNull(time);
        _center = center;
        _time = time;
        _center.Added += OnAdded;
    }
    /// <summary>How long a toast stays visible.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(6);

    private const int MaxVisible = 3;

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, ITimer> _timers = [];
    private readonly List<Notification> _visible = [];

    /// <summary>Raised after the visible toasts change.</summary>
    public event Action? Changed;

    /// <summary>The visible toasts, newest first.</summary>
    public IReadOnlyList<Notification> Visible
    {
        get
        {
            lock (_lock)
            {
                return [.. _visible];
            }
        }
    }

    /// <summary>Removes a toast from the screen before its lifetime has run out.</summary>
    public void Dismiss(Guid id)
    {
        lock (_lock)
        {
            int index = _visible.FindIndex(notification => notification.Id == id);
            if (index < 0)
            {
                return;
            }

            _visible.RemoveAt(index);

            _timers[id].Dispose();
            _timers.Remove(id);
        }

        Changed?.Invoke();
    }

    /// <summary>Unsubscribes from the notification center and stops all timers.</summary>
    public void Dispose()
    {
        _center.Added -= OnAdded;
        lock (_lock)
        {
            foreach (ITimer timer in _timers.Values)
            {
                timer.Dispose();
            }

            _timers.Clear();
            _visible.Clear();
        }
    }

    private void OnAdded(Notification notification)
    {
        lock (_lock)
        {
            _visible.Insert(0, notification);
            while (_visible.Count > MaxVisible)
            {
                Notification oldest = _visible[^1];
                _visible.RemoveAt(_visible.Count - 1);
                _timers[oldest.Id].Dispose();
                _timers.Remove(oldest.Id);
            }

            Guid id = notification.Id;
            _timers[id] = _time.CreateTimer(_ => Dismiss(id), null, Lifetime, Timeout.InfiniteTimeSpan);
        }

        Changed?.Invoke();
    }
}
