using YomiGui.Models;

namespace YomiGui.Services.Notifications;

/// <summary>The on-disk document backing the notification center.</summary>
internal sealed record NotificationsDocument(IReadOnlyList<Notification> Items);
