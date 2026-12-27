using Android.App;
using Android.Content;
using Android.OS;
using InfoNote.Core.Models;
using InfoNote.Core.Services;

namespace InfoNote.Services;

/// <summary>Планирование будильников Android для напоминаний (AlarmManager + BroadcastReceiver).</summary>
internal static class AndroidReminderScheduler
{
    public const string ActionFire = "com.infonote.app.action.REMINDER";
    public const string ExtraTaskId = "taskId";
    public const string ExtraTitle = "title";
    public const string ExtraDetails = "details";

    /// <summary>Стабильный положительный requestCode из строкового Id (FNV-1a).</summary>
    public static int RequestCode(string id)
    {
        uint hash = 2166136261;
        foreach (var c in id)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return (int)(hash & 0x7FFFFFFF);
    }

    public static void Schedule(Context context, string taskId, string title, string details, DateTime when)
    {
        var app = context.ApplicationContext ?? context;
        var alarm = (AlarmManager?)app.GetSystemService(Context.AlarmService);
        if (alarm is null) return;

        var intent = new Intent(app, typeof(ReminderReceiver));
        intent.SetAction(ActionFire);
        intent.PutExtra(ExtraTaskId, taskId);
        intent.PutExtra(ExtraTitle, title ?? string.Empty);
        intent.PutExtra(ExtraDetails, details ?? string.Empty);

        var flags = PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable;
        var pending = PendingIntent.GetBroadcast(app, RequestCode(taskId), intent, flags);
        if (pending is null) return;

        var millis = new DateTimeOffset(when).ToUnixTimeMilliseconds();
        var nowMillis = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (millis <= nowMillis + 500) millis = nowMillis + 1000;

        var exactForbidden = OperatingSystem.IsAndroidVersionAtLeast(31) && !alarm.CanScheduleExactAlarms();
        if (exactForbidden)
        {
            // Точные будильники запрещены — ставим неточный (может сработать с задержкой).
            alarm.SetAndAllowWhileIdle(AlarmType.RtcWakeup, millis, pending);
        }
        else
        {
            alarm.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, millis, pending);
        }
    }

    public static void Cancel(Context context, string taskId)
    {
        var app = context.ApplicationContext ?? context;
        var alarm = (AlarmManager?)app.GetSystemService(Context.AlarmService);
        if (alarm is null) return;

        var intent = new Intent(app, typeof(ReminderReceiver));
        intent.SetAction(ActionFire);
        var flags = PendingIntentFlags.NoCreate | PendingIntentFlags.Immutable;
        var pending = PendingIntent.GetBroadcast(app, RequestCode(taskId), intent, flags);
        if (pending is null) return;
        alarm.Cancel(pending);
        pending.Cancel();
    }

    public static void RescheduleAll(Context context, IEnumerable<TaskItem> tasks, DateTime now)
    {
        foreach (var task in tasks)
        {
            Cancel(context, task.Id);
            var next = ReminderMath.NextFutureReminderAt(task, now);
            if (next is DateTime when)
                Schedule(context, task.Id, task.Title, task.Details, when);
        }
    }
}
