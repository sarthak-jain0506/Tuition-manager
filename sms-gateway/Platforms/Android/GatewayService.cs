using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Telephony;
using Microsoft.AspNetCore.SignalR.Client;

namespace SmsGateway.Platforms.Android;

/// Foreground service that stays connected to the API's /hubs/device.
/// The API calls "SendSms"; parents' SMS replies are sent back with "IncomingSms".
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeRemoteMessaging)]
public class GatewayService : Service
{
    public const string PrefServer = "server";
    public const string PrefKey = "deviceKey";
    private const string ChannelId = "gateway";
    private const string SentAction = "com.tuitiondesk.smsgateway.SMS_SENT";

    public static GatewayService? Instance { get; private set; }
    public static string LastStatus { get; private set; } = "Not started";
    public static event Action<string>? StatusChanged;

    private HubConnection? _hub;
    private SentReceiver? _sentReceiver;

    public static void Start(Context ctx)
    {
        var intent = new Intent(ctx, typeof(GatewayService));
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O) ctx.StartForegroundService(intent);
        else ctx.StartService(intent);
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        Instance = this;
        ShowForegroundNotification();

        if (_sentReceiver is null)
        {
            _sentReceiver = new SentReceiver();
            var filter = new IntentFilter(SentAction);
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
                RegisterReceiver(_sentReceiver, filter, ReceiverFlags.NotExported);
            else
                RegisterReceiver(_sentReceiver, filter);
        }

        _ = ConnectAsync();
        return StartCommandResult.Sticky; // Android restarts it if killed
    }

    private async Task ConnectAsync()
    {
        if (_hub is not null) await _hub.DisposeAsync();

        var server = Preferences.Get(PrefServer, "");
        var key = Preferences.Get(PrefKey, "");
        _hub = new HubConnectionBuilder()
            .WithUrl($"{server}/hubs/device?key={Uri.EscapeDataString(key)}")
            .WithAutomaticReconnect(new ForeverRetry())
            .Build();

        _hub.On<int, string, string>("SendSms", (id, phone, text) => SendSms(this, id, phone, text));
        _hub.Reconnecting += _ => { SetStatus("Reconnecting…"); return Task.CompletedTask; };
        _hub.Reconnected += _ => { SetStatus("Connected ✓"); return Task.CompletedTask; };
        _hub.Closed += async _ =>
        {
            SetStatus("Disconnected, retrying in 30s");
            await Task.Delay(30_000);
            await ConnectAsync();
        };

        while (true)
        {
            try
            {
                await _hub.StartAsync();
                SetStatus("Connected ✓");
                return;
            }
            catch (Exception ex)
            {
                SetStatus("Can't reach server: " + ex.Message);
                await Task.Delay(30_000);
            }
        }
    }

    /// Sends one SMS (split into parts if long). Result is reported to the API by SentReceiver.
    public static void SendSms(Context ctx, int messageId, string phone, string text)
    {
        try
        {
            var sms = Build.VERSION.SdkInt >= BuildVersionCodes.S
                ? (SmsManager)ctx.GetSystemService(Java.Lang.Class.FromType(typeof(SmsManager)))!
                : SmsManager.Default!;

            var parts = sms.DivideMessage(text)!;
            var sentIntents = new List<PendingIntent>();
            for (var i = 0; i < parts.Count; i++)
            {
                var intent = new Intent(SentAction).SetPackage(ctx.PackageName)
                    .PutExtra("id", messageId).PutExtra("last", i == parts.Count - 1);
                sentIntents.Add(PendingIntent.GetBroadcast(ctx, messageId * 100 + i, intent,
                    PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!);
            }
            sms.SendMultipartTextMessage(phone, null, parts, sentIntents, null);
            SetStatus($"Sending SMS to {phone}…");
        }
        catch (Exception ex)
        {
            SetStatus("SMS failed: " + ex.Message);
            _ = Instance?.Report(messageId, false, ex.Message);
        }
    }

    public async Task Report(int messageId, bool ok, string? error)
    {
        if (messageId < 0 || _hub?.State != HubConnectionState.Connected) return; // -1 = test SMS
        try { await _hub.InvokeAsync("ReportSms", messageId, ok, error); } catch { /* server will show it as queued */ }
    }

    public async Task ForwardIncoming(string from, string body)
    {
        if (_hub?.State != HubConnectionState.Connected) return;
        try { await _hub.InvokeAsync("IncomingSms", from, body); } catch { /* ignore */ }
    }

    private static void SetStatus(string s)
    {
        LastStatus = $"{DateTime.Now:hh:mm tt} · {s}";
        StatusChanged?.Invoke(LastStatus);
    }

    private void ShowForegroundNotification()
    {
        var nm = (NotificationManager)GetSystemService(NotificationService)!;
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
            nm.CreateNotificationChannel(new NotificationChannel(ChannelId, "SMS gateway", NotificationImportance.Low));

        var notification = new Notification.Builder(this, ChannelId)
            .SetContentTitle("Tuition SMS is running")
            .SetContentText("Sends fee reminders and reads parents' replies")
            .SetSmallIcon(global::Android.Resource.Drawable.StatSysUpload)
            .SetOngoing(true)
            .Build();

        if (Build.VERSION.SdkInt >= BuildVersionCodes.UpsideDownCake)
            StartForeground(1, notification, ForegroundService.TypeRemoteMessaging);
        else
            StartForeground(1, notification);
    }

    public override void OnDestroy()
    {
        if (_sentReceiver is not null) UnregisterReceiver(_sentReceiver);
        Instance = null;
        base.OnDestroy();
    }

    private class ForeverRetry : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext ctx) =>
            TimeSpan.FromSeconds(Math.Min(60, 2 + ctx.PreviousRetryCount * 5));
    }

    private class SentReceiver : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent is null) return;
            var id = intent.GetIntExtra("id", -1);
            var last = intent.GetBooleanExtra("last", true);
            var ok = ResultCode == Result.Ok;
            if (!ok || last)
            {
                SetStatus(ok ? "SMS sent ✓" : $"SMS failed (code {(int)ResultCode})");
                _ = Instance?.Report(id, ok, ok ? null : $"Android result {(int)ResultCode}");
            }
        }
    }
}
