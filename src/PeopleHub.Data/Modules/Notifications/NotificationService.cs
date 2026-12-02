using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Notifications;

public interface INotificationService
{
    /// <summary>Persists a notification. Throws on invalid input or a missing recipient; callers that must not fail use <see cref="INotificationPublisher"/>.</summary>
    Task<NotificationDto> CreateAsync(NotificationRequest request, CancellationToken cancellationToken = default);

    Task<PagedResult<NotificationDto>> ListAsync(Guid recipientId, bool unreadOnly, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Marks one of the recipient's notifications read; idempotent. Other recipients' ids look like missing ones.</summary>
    Task<NotificationDto> MarkReadAsync(Guid recipientId, Guid notificationId, CancellationToken cancellationToken = default);

    /// <summary>Marks every unread notification of the recipient read and returns how many changed.</summary>
    Task<int> MarkAllReadAsync(Guid recipientId, CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(Guid recipientId, CancellationToken cancellationToken = default);
}

public sealed class NotificationService : INotificationService
{
    private const int MaxTypeLength = 100;
    private const int MaxTitleLength = 250;
    private const int MaxMessageLength = 2000;

    private readonly PeopleHubDbContext _db;

    public NotificationService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<NotificationDto> CreateAsync(NotificationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Validate(request);

        if (!await _db.Employees.AnyAsync(e => e.Id == request.RecipientId, cancellationToken))
        {
            throw new EntityNotFoundException(nameof(Employee), request.RecipientId);
        }

        var notification = new Notification
        {
            RecipientId = request.RecipientId,
            Type = request.Type.Trim(),
            Title = request.Title.Trim(),
            Message = request.Message,
            Payload = NotificationPayloadSanitizer.Sanitize(request.Payload).Json,
        };
        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(notification);
    }

    public async Task<PagedResult<NotificationDto>> ListAsync(Guid recipientId, bool unreadOnly, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);

        IQueryable<Notification> query = _db.Notifications.AsNoTracking().Where(n => n.RecipientId == recipientId);
        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        int total = await query.CountAsync(cancellationToken);
        List<Notification> rows = await query
            .OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<NotificationDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    public async Task<NotificationDto> MarkReadAsync(Guid recipientId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        // Notification rows are not audited (see AuditSaveChangesInterceptor), so a conditional bulk update loses nothing
        // and keeps the first ReadAt when two requests race.
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await _db.Notifications
            .Where(n => n.Id == notificationId && n.RecipientId == recipientId && !n.IsRead)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAt, now)
                .SetProperty(n => n.UpdatedAt, now), cancellationToken);

        Notification notification = await _db.Notifications.AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.RecipientId == recipientId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Notification), notificationId);
        return ToDto(notification);
    }

    public Task<int> MarkAllReadAsync(Guid recipientId, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return _db.Notifications
            .Where(n => n.RecipientId == recipientId && !n.IsRead)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAt, now)
                .SetProperty(n => n.UpdatedAt, now), cancellationToken);
    }

    public Task<int> GetUnreadCountAsync(Guid recipientId, CancellationToken cancellationToken = default)
        => _db.Notifications.AsNoTracking().CountAsync(n => n.RecipientId == recipientId && !n.IsRead, cancellationToken);

    private static void Validate(NotificationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Type) || request.Type.Trim().Length > MaxTypeLength)
        {
            throw new InvalidNotificationException($"Notification type is required and may be at most {MaxTypeLength} characters.");
        }
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > MaxTitleLength)
        {
            throw new InvalidNotificationException($"Notification title is required and may be at most {MaxTitleLength} characters.");
        }
        if (request.Message is not null && request.Message.Length > MaxMessageLength)
        {
            throw new InvalidNotificationException($"Notification message may be at most {MaxMessageLength} characters; got {request.Message.Length}.");
        }
    }

    private static NotificationDto ToDto(Notification n) =>
        new(n.Id, n.RecipientId, n.Type, n.Title, n.Message, n.IsRead, n.ReadAt, n.Payload, n.CreatedAt);
}
