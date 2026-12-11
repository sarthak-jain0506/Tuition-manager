using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TuitionDesk.Api.Data;
using TuitionDesk.Api.Hubs;
using TuitionDesk.Api.Models;

namespace TuitionDesk.Api.Services;

/// Talks to the Baileys WhatsApp service (wa-service/).
public class WhatsAppClient(HttpClient http, ILogger<WhatsAppClient> log)
{
    public async Task<(bool ok, string? error)> Send(string phone10, string text, CancellationToken ct = default)
    {
        try
        {
            var res = await http.PostAsJsonAsync("/send", new { phone = "91" + phone10, text }, ct);
            if (res.IsSuccessStatusCode) return (true, null);
            var body = await res.Content.ReadAsStringAsync(ct);
            return (false, $"WhatsApp service {(int)res.StatusCode}: {body}");
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "WhatsApp send failed");
            return (false, "WhatsApp service unreachable: " + ex.Message);
        }
    }

    /// Returns { connected, qr } where qr is a data: URL to scan while not linked.
    public async Task<object> Status(CancellationToken ct = default)
    {
        try { return await http.GetFromJsonAsync<object>("/status", ct) ?? new { connected = false }; }
        catch (Exception ex) { return new { connected = false, error = ex.Message }; }
    }
}

/// Sends one ReminderMessage on WhatsApp and/or SMS, and records the results.
public class MessageDispatcher(
    AppDbContext db, WhatsAppClient whatsApp, IHubContext<DeviceHub> devices, Sync sync, ILogger<MessageDispatcher> log)
{
    public static bool SmsDeviceOnline => !DeviceHub.Connected.IsEmpty;

    public async Task Dispatch(ReminderMessage msg, CancellationToken ct = default)
    {
        var sendSms = msg.WantSms;

        if (msg.WantWhatsApp)
        {
            var (ok, error) = await whatsApp.Send(msg.ParentPhone, msg.Text, ct);
            msg.WhatsAppStatus = ok ? MessageStatus.Sent : MessageStatus.Failed;
            if (!ok)
            {
                msg.Error = error;
                sendSms = true; // WhatsApp failed: always fall back to SMS
            }
        }

        if (sendSms)
        {
            msg.WantSms = true;
            if (SmsDeviceOnline)
            {
                // The phone answers later through DeviceHub.ReportSms.
                await devices.Clients.All.SendAsync("SendSms", msg.Id, "+91" + msg.ParentPhone, msg.Text, ct);
            }
            else
            {
                msg.SmsStatus = MessageStatus.Failed;
                msg.Error = (msg.Error is null ? "" : msg.Error + " | ") + "SMS phone is offline";
            }
        }

        msg.SentAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var bothFailed = (!msg.WantWhatsApp || msg.WhatsAppStatus == MessageStatus.Failed)
                         && (!msg.WantSms || msg.SmsStatus == MessageStatus.Failed);
        if (bothFailed)
            await sync.Notify(NotificationKind.SendFailed, "Reminder not sent",
                $"{msg.ParentName} ({msg.ParentPhone}): {msg.Error}");

        await sync.Changed("reminders", "System", "Reminder dispatched", msg.ParentPhone);
    }

    public async Task OnSmsResult(int messageId, bool ok, string? error)
    {
        var msg = await db.ReminderMessages.FirstOrDefaultAsync(m => m.Id == messageId);
        if (msg is null) return;
        msg.SmsStatus = ok ? MessageStatus.Sent : MessageStatus.Failed;
        if (!ok) msg.Error = (msg.Error is null ? "" : msg.Error + " | ") + "SMS: " + error;
        await db.SaveChangesAsync();
        log.LogInformation("SMS {Id} result: {Ok}", messageId, ok);
        await sync.Changed("reminders", "System", ok ? "SMS sent" : "SMS failed", msg.ParentPhone);
    }

    /// One-off message (e.g. payment receipt). Uses the same channel preference.
    public async Task SendDirect(string phone10, string parentName, string text, bool wa, bool sms, CancellationToken ct = default)
    {
        var msg = new ReminderMessage
        {
            ParentPhone = phone10, ParentName = parentName, Text = text, FeeRecordIds = "",
            WantWhatsApp = wa, WantSms = sms, CreatedAt = DateTime.UtcNow
        };
        db.ReminderMessages.Add(msg);
        await db.SaveChangesAsync(ct);
        await Dispatch(msg, ct);
    }
}
