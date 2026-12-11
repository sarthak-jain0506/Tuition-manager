using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TuitionDesk.Api.Services;

namespace TuitionDesk.Api.Hubs;

/// Every family phone connects here. The server pushes "changed" events so all screens refresh.
[Authorize]
public class SyncHub : Hub { }

/// The Android SMS app connects here with the device key. It sends SMS for the server
/// and forwards SMS replies from parents.
public class DeviceHub(IConfiguration config, IServiceScopeFactory scopes, ILogger<DeviceHub> log) : Hub
{
    public static readonly ConcurrentDictionary<string, DateTime> Connected = new();

    public override Task OnConnectedAsync()
    {
        var key = Context.GetHttpContext()?.Request.Query["key"].ToString();
        if (string.IsNullOrEmpty(key) || key != config["Sms:DeviceKey"])
        {
            log.LogWarning("SMS device rejected: bad key");
            Context.Abort();
            return Task.CompletedTask;
        }
        Connected[Context.ConnectionId] = DateTime.UtcNow;
        log.LogInformation("SMS device connected");
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        Connected.TryRemove(Context.ConnectionId, out _);
        return base.OnDisconnectedAsync(exception);
    }

    /// Called by the phone after it tries to send an SMS.
    public async Task ReportSms(int messageId, bool ok, string? error)
    {
        using var scope = scopes.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<MessageDispatcher>();
        await dispatcher.OnSmsResult(messageId, ok, error);
    }

    /// Called by the phone when a parent replies by SMS.
    public async Task IncomingSms(string from, string body)
    {
        using var scope = scopes.CreateScope();
        var detector = scope.ServiceProvider.GetRequiredService<ReplyHandler>();
        await detector.HandleReply(from, body, "SMS");
    }
}
