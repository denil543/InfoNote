using Android.App;
using Android.Content;
using Android.OS;
using InfoNote.Core.Models;

namespace InfoNote.Services;

/// <summary>Android-реализация напоминаний: системные уведомления через AlarmManager.</summary>
public sealed class AndroidReminderPlatform : IReminderPlatform
{
    private static Context AppContext => Android.App.Application.Context;

    public bool RequiresPermissionRequest => true;

    public bool HasPermission
    {
        get
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                return AppContext.CheckSelfPermission(Android.Manifest.Permission.PostNotifications)
                       == Android.Content.PM.Permission.Granted;
            }
            return AndroidX.Core.App.NotificationManagerCompat.From(AppContext)?.AreNotificationsEnabled() ?? false;
        }
    }

    public string StatusText => HasPermission
        ? "Уведомления разрешены. Напоминания приходят, даже когда приложение закрыто."
        : "Уведомления запрещены. Разрешите их, чтобы получать напоминания.";

    public string? ActionTitle => HasPermission ? null : "Разрешить уведомления";

    public async Task<bool> EnsurePermissionAsync()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33)) return true;

        var status = await Permissions.CheckStatusAsync<Permissions.PostNotifications>();
        if (status != PermissionStatus.Granted)
            status = await Permissions.RequestAsync<Permissions.PostNotifications>();
        return status == PermissionStatus.Granted;
    }

    public void Schedule(TaskItem task, DateTime when)
    {
        AndroidReminderScheduler.Schedule(AppContext, task.Id, task.Title, task.Details, when);
    }

    public void Cancel(string taskId)
    {
        AndroidReminderScheduler.Cancel(AppContext, taskId);
    }
}
