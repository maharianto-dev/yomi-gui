using YomiGui.Models;
using YomiGui.Services.Storage;

namespace YomiGui.Services.Notifications;

/// <summary>The user's notifications, saved in notifications.json.</summary>
public sealed class NotificationCenter
{
    private static readonly TimeSpan ReadRetention = TimeSpan.FromDays(30);

    private readonly JsonFileStore<NotificationsDocument> _store;
    private readonly TimeProvider _time;

    /// <summary>Creates the center, reading and writing the notifications at <paramref name="paths"/>.NotificationsFile and timestamping entries with <paramref name="time"/>.</summary>
    public NotificationCenter(AppPaths paths, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _store = new JsonFileStore<NotificationsDocument>(paths.NotificationsFile, () => new([]));
        _store.Changed += () => Changed?.Invoke();
        PruneOldRead();
    }

    /// <summary>Raised after the notification list changes and has been written to disk.</summary>
    public event Action? Changed;

    /// <summary>Raised after a notification has been added and saved.</summary>
    public event Action<Notification>? Added;

    /// <summary>All notifications, newest <see cref="Notification.CreatedAt"/> first.</summary>
    public IReadOnlyList<Notification> All
    {
        get
        {
            List<Notification> ordered = [.. _store.Current.Items];
            ordered.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
            return ordered;
        }
    }

    /// <summary>The number of notifications that have not been read.</summary>
    public int UnreadCount => _store.Current.Items.Count(notification => notification.ReadAt is null);

    /// <summary>Adds a notification and returns the stored entry.</summary>
    public Notification Add(NotificationKind kind, string title, string? body = null, string? link = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(title);
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            Title = title,
            Body = body,
            Link = link,
            CreatedAt = _time.GetUtcNow(),
        };
        _store.Update(document => document with { Items = [.. document.Items, notification] });
        Added?.Invoke(notification);
        return notification;
    }

    /// <summary>Marks one notification as read; does nothing when it is not there or already read.</summary>
    public void MarkRead(Guid id)
    {
        var notification = _store.Current.Items.FirstOrDefault(item => item.Id == id);
        if (notification is null || notification.ReadAt is not null)
        {
            return;
        }

        var now = _time.GetUtcNow();
        _store.Update(document =>
            document with { Items = [.. document.Items.Select(item => item.Id == id ? item with { ReadAt = now } : item)] });
    }

    /// <summary>Marks every notification as read; does not write when nothing is unread.</summary>
    public void MarkAllRead()
    {
        if (UnreadCount == 0)
        {
            return;
        }

        var now = _time.GetUtcNow();
        _store.Update(document =>
            document with { Items = [.. document.Items.Select(item => item.ReadAt is null ? item with { ReadAt = now } : item)] });
    }

    /// <summary>Removes all notifications.</summary>
    public void Clear()
    {
        _store.Update(document => document with { Items = [] });
    }

    private void PruneOldRead()
    {
        var cutoff = _time.GetUtcNow() - ReadRetention;
        if (!_store.Current.Items.Any(item => item.ReadAt is { } readAt && readAt < cutoff))
        {
            return;
        }

        _store.Update(document =>
            document with { Items = [.. document.Items.Where(item => item.ReadAt is not { } readAt || readAt >= cutoff)] });
    }
}
