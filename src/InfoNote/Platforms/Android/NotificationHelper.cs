using Android.App;
using Android.Content;
using Android.OS;

namespace InfoNote.Services;

/// <summary>Канал уведомлений для напоминаний (Android 8+).</summary>
internal static class NotificationHelper
{
    public const string ChannelId = "infonote_reminders";

    public static void EnsureChannel(Context context)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return;

        var manager = (NotificationManager?)context.GetSystemService(Context.NotificationService);
        if (manager is null) return;
        if (manager.GetNotificationChannel(ChannelId) is not null) return;

        var channel = new NotificationChannel(ChannelId, "Напоминания", NotificationImportance.High)
        {
            Description = "Напоминания о делах из InfoNote",
        };
        channel.EnableVibration(true);
        manager.CreateNotificationChannel(channel);
    }
}
