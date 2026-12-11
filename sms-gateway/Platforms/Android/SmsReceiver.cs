using Android.App;
using Android.Content;
using Android.Provider;

namespace SmsGateway.Platforms.Android;

/// Forwards incoming SMS to the API, which checks if a parent said "agle mahine" etc.
[BroadcastReceiver(Exported = true, Enabled = true, Permission = "android.permission.BROADCAST_SMS")]
[IntentFilter(new[] { "android.provider.Telephony.SMS_RECEIVED" }, Priority = 999)]
public class SmsReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent is null) return;
        var messages = Telephony.Sms.Intents.GetMessagesFromIntent(intent);
        if (messages is null || messages.Length == 0) return;

        // Long SMS arrive in parts: join them per sender.
        foreach (var group in messages.GroupBy(m => m.OriginatingAddress ?? ""))
        {
            var body = string.Concat(group.Select(m => m.MessageBody));
            _ = GatewayService.Instance?.ForwardIncoming(group.Key, body);
        }
    }
}

/// Starts the gateway again after the phone restarts.
[BroadcastReceiver(Exported = true, Enabled = true)]
[IntentFilter(new[] { Intent.ActionBootCompleted })]
public class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || string.IsNullOrEmpty(Microsoft.Maui.Storage.Preferences.Get(GatewayService.PrefServer, ""))) return;
        GatewayService.Start(context);
    }
}
