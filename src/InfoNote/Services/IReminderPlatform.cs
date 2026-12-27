using InfoNote.Core.Models;

namespace InfoNote.Services;

/// <summary>Платформенная часть напоминаний: системные уведомления и их планирование.</summary>
public interface IReminderPlatform
{
    /// <summary>Можно ли запросить разрешение на уведомления из приложения.</summary>
    bool RequiresPermissionRequest { get; }

    /// <summary>Есть ли сейчас разрешение на уведомления.</summary>
    bool HasPermission { get; }

    /// <summary>Человекочитаемый статус для экрана настроек.</summary>
    string StatusText { get; }

    /// <summary>Подпись кнопки запроса разрешения (null — кнопка не нужна).</summary>
    string? ActionTitle { get; }

    /// <summary>Запросить разрешение (если платформа это умеет).</summary>
    Task<bool> EnsurePermissionAsync();

    /// <summary>Запланировать системное уведомление на указанный момент.</summary>
    void Schedule(TaskItem task, DateTime when);

    /// <summary>Отменить запланированное уведомление по делу.</summary>
    void Cancel(string taskId);
}
