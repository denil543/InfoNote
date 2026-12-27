using Android.App;
using Android.Content;
using AndroidX.Core.App;
using InfoNote.Core.Services;

namespace InfoNote.Services;

/// <summary>Приёмник будильника: показывает системное уведомление с напоминанием о деле.</summary>
[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class ReminderReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent is null) return;
        if (intent.Action != AndroidReminderScheduler.ActionFire) return;

        try
        {
            var taskId = intent.GetStringExtra(AndroidReminderScheduler.ExtraTaskId) ?? string.Empty;
            var title = intent.GetStringExtra(AndroidReminderScheduler.ExtraTitle);
            var details = intent.GetStringExtra(AndroidReminderScheduler.ExtraDetails);
            if (string.IsNullOrWhiteSpace(title)) title = "Напоминание";
            var body = string.IsNullOrWhiteSpace(details) ? "Пора сделать дело из InfoNote" : details;

            NotificationHelper.EnsureChannel(context);

            Intent? launch = context.PackageManager?.GetLaunchIntentForPackage(context.PackageName ?? string.Empty);
            if (launch is null) launch = new Intent(context, typeof(MainActivity));
            launch.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop | ActivityFlags.NewTask);

            var contentIntent = PendingIntent.GetActivity(
                context,
                AndroidReminderScheduler.RequestCode(taskId),
                launch,
                PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

            var builder = new NotificationCompat.Builder(context, NotificationHelper.ChannelId);
            builder.SetSmallIcon(Resource.Drawable.ic_stat_bell);
            builder.SetContentTitle(title);
            builder.SetContentText(body);
            builder.SetStyle(new NotificationCompat.BigTextStyle().BigText(body));
            builder.SetPriority(NotificationCompat.PriorityHigh);
            builder.SetCategory(NotificationCompat.CategoryReminder);
            builder.SetAutoCancel(true);
            builder.SetContentIntent(contentIntent);

            var notification = builder.Build();
            var manager = NotificationManagerCompat.From(context);
            if (notification is not null && manager is not null)
                manager.Notify(AndroidReminderScheduler.RequestCode(taskId), notification);

            // Помечаем напоминание отработавшим в хранилище, чтобы при открытии приложения
            // не показать его повторно тем же диалогом.
            try
            {
                if (context.FilesDir?.AbsolutePath is string filesDir)
                {
                    var store = new InfoNoteStore(Path.Combine(filesDir, InfoNoteStore.DefaultFileName));
                    store.Load();
                    store.MarkReminderFired(taskId, DateTime.Now);
                }
            }
            catch
            {
                // Если не удалось обновить файл — приложение само разберётся при запуске.
            }
        }
        catch
        {
            // Уведомление не должно ронять процесс приёмника.
        }
    }
}
