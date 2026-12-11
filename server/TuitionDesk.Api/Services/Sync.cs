using Microsoft.AspNetCore.SignalR;
using TuitionDesk.Api.Data;
using TuitionDesk.Api.Hubs;
using TuitionDesk.Api.Models;

namespace TuitionDesk.Api.Services;

/// Writes the audit log and tells every connected phone what changed.
public class Sync(AppDbContext db, IHubContext<SyncHub> hub)
{
    /// area: students | fees | attendance | reminders | notifications | batches | settings
    public async Task Changed(string area, string who, string action, string detail = "")
    {
        db.AuditLogs.Add(new AuditLog { Who = who, Action = action, Detail = detail, At = DateTime.UtcNow });
        await db.SaveChangesAsync();
        await hub.Clients.All.SendAsync("changed", new { area, who, action, at = DateTime.UtcNow });
    }

    public async Task Notify(NotificationKind kind, string title, string body, int? feeRecordId = null)
    {
        db.Notifications.Add(new Notification
        {
            Kind = kind, Title = title, Body = body, FeeRecordId = feeRecordId, CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await hub.Clients.All.SendAsync("changed", new { area = "notifications", who = "System", action = kind.ToString(), at = DateTime.UtcNow });
        await hub.Clients.All.SendAsync("notify", new { kind = kind.ToString(), title, body, feeRecordId });
    }
}
