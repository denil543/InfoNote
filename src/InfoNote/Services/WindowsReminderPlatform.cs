using InfoNote.Core.Models;

namespace InfoNote.Services;

/// <summary>
/// Напоминания на Windows: пока приложение открыто, ReminderService показывает всплывающий диалог.
/// (Системные уведомления Windows для неподписанного unpackaged-приложения требуют отдельной регистрации.)
/// </summary>
public sealed class WindowsReminderPlatform : IReminderPlatform
{
    public bool RequiresPermissionRequest => false;
    public bool HasPermission => true;

    public string StatusText =>
        "Пока InfoNote открыт, напоминание появляется на экране. Если закрыть приложение, напоминания на ПК не сработают.";

    public string? ActionTitle => null;

    public Task<bool> EnsurePermissionAsync() => Task.FromResult(true);

    public void Schedule(TaskItem task, DateTime when)
    {
        // Диалог показывает ReminderService по таймеру, пока приложение запущено.
    }

    public void Cancel(string taskId)
    {
    }
}
