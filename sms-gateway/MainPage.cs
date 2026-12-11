using Android.Content;
using Android.OS;
using Android.Provider;
using SmsGateway.Platforms.Android;

namespace SmsGateway;

/// One simple screen: server address, device key, start button and status.
public class MainPage : ContentPage
{
    private readonly Entry _server = new() { Placeholder = "https://your-server.example.com", Keyboard = Keyboard.Url };
    private readonly Entry _key = new() { Placeholder = "Device key (Sms:DeviceKey)", IsPassword = true };
    private readonly Entry _testPhone = new() { Placeholder = "Test number, e.g. 9876543210", Keyboard = Keyboard.Telephone };
    private readonly Label _status = new() { Text = "Not started", FontSize = 16 };

    public MainPage()
    {
        Title = "Tuition SMS";
        _server.Text = Preferences.Get(GatewayService.PrefServer, "");
        _key.Text = Preferences.Get(GatewayService.PrefKey, "");

        var start = new Button { Text = "Save and start", BackgroundColor = Color.FromArgb("#0F766E"), TextColor = Colors.White };
        start.Clicked += async (_, _) => await SaveAndStart();

        var battery = new Button { Text = "Allow running in background" };
        battery.Clicked += (_, _) => OpenBatterySettings();

        var test = new Button { Text = "Send test SMS" };
        test.Clicked += (_, _) =>
        {
            var phone = (_testPhone.Text ?? "").Trim();
            if (phone.Length >= 10) GatewayService.SendSms(Platform.AppContext, -1, "+91" + phone[^10..], "Tuition Desk test SMS ✓");
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 24,
                Spacing = 14,
                Children =
                {
                    new Label { Text = "Tuition SMS gateway", FontSize = 24, FontAttributes = FontAttributes.Bold },
                    new Label { Text = "Keep this phone on, charged and online during the day. The server sends at most a few SMS a day from this SIM.", FontSize = 14 },
                    new Label { Text = "Server address" }, _server,
                    new Label { Text = "Device key" }, _key,
                    start, battery,
                    new Label { Text = "Status", FontAttributes = FontAttributes.Bold }, _status,
                    new Label { Text = "Test", FontAttributes = FontAttributes.Bold }, _testPhone, test,
                }
            }
        };

        GatewayService.StatusChanged += s => MainThread.BeginInvokeOnMainThread(() => _status.Text = s);
        _status.Text = GatewayService.LastStatus;
    }

    private async Task SaveAndStart()
    {
        var server = (_server.Text ?? "").Trim().TrimEnd('/');
        var key = (_key.Text ?? "").Trim();
        if (!server.StartsWith("http") || key.Length < 8)
        {
            await DisplayAlert("Check settings", "Enter the server address (https://…) and the device key.", "OK");
            return;
        }

        var status = await Permissions.RequestAsync<SmsPermissions>();
        if (status != PermissionStatus.Granted)
        {
            await DisplayAlert("Permission needed", "Allow SMS and notifications, otherwise reminders can't be sent.", "OK");
            return;
        }

        Preferences.Set(GatewayService.PrefServer, server);
        Preferences.Set(GatewayService.PrefKey, key);
        GatewayService.Start(Platform.AppContext);
    }

    private static void OpenBatterySettings()
    {
        var ctx = Platform.AppContext;
        var intent = new Intent(Settings.ActionRequestIgnoreBatteryOptimizations,
            Android.Net.Uri.Parse("package:" + ctx.PackageName));
        intent.AddFlags(ActivityFlags.NewTask);
        ctx.StartActivity(intent);
    }
}

public class SmsPermissions : Permissions.BasePlatformPermission
{
    public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
        Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu
            ? [(Android.Manifest.Permission.SendSms, true), (Android.Manifest.Permission.ReceiveSms, true), (Android.Manifest.Permission.PostNotifications, true)]
            : [(Android.Manifest.Permission.SendSms, true), (Android.Manifest.Permission.ReceiveSms, true)];
}
