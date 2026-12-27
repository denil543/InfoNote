using Android.App;
using Android.Content;
using InfoNote.Core.Services;

namespace InfoNote.Services;

/// <summary>После перезагрузки телефона или обновления приложения заново ставит будильники напоминаний.</summary>
[BroadcastReceiver(Enabled = true, Exported = true)]
[IntentFilter(new[] { Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced })]
public sealed class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context?.FilesDir is null) return;

        try
        {
            var path = Path.Combine(context.FilesDir.AbsolutePath, InfoNoteStore.DefaultFileName);
            var store = new InfoNoteStore(path);
            store.Load();

            var now = DateTime.Now;
            store.RolloverOverdue(DateOnly.FromDateTime(now), now);
            AndroidReminderScheduler.RescheduleAll(context, store.Tasks, now);
        }
        catch
        {
            // Ничего не делаем: при следующем запуске приложение само перепланирует напоминания.
        }
    }
}
