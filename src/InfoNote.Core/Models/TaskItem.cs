using System.Text.Json.Serialization;

namespace InfoNote.Core.Models;

/// <summary>Важность (приоритет) дела.</summary>
public enum TaskPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
}

/// <summary>Дело (задача) со сроком, важностью и напоминанием.</summary>
public sealed class TaskItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public TaskPriority Priority { get; set; } = TaskPriority.Normal;

    /// <summary>День, на который запланировано дело. Просроченные дела переносятся на сегодня.</summary>
    public DateOnly PlannedDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Первый день, на который было запланировано дело (для отметки «перенесено с ...»).</summary>
    public DateOnly OriginalDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Время напоминания в течение запланированного дня (необязательно).</summary>
    public TimeSpan? ReminderTime { get; set; }

    /// <summary>Если пользователь отложил напоминание — до какого момента молчать.</summary>
    public DateTime? SnoozeUntil { get; set; }

    /// <summary>Момент срабатывания напоминания, на который уже реагировали.</summary>
    public DateTime? LastReminderFiredAt { get; set; }

    public bool IsDone { get; set; }
    public DateTime? DoneAt { get; set; }

    /// <summary>Сколько раз дело автоматически переносилось на следующий день.</summary>
    public int RolloverCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    [JsonIgnore]
    public bool HasReminder => ReminderTime.HasValue;

    /// <summary>Запланированный момент напоминания для текущей даты дела.</summary>
    [JsonIgnore]
    public DateTime ReminderOccurrence =>
        PlannedDate.ToDateTime(TimeOnly.FromTimeSpan(ReminderTime ?? TimeSpan.Zero));

    /// <summary>Дело было перенесено автоматически и ещё не выполнено.</summary>
    [JsonIgnore]
    public bool IsRolledOver => RolloverCount > 0 && !IsDone;

    public TaskItem Clone() => (TaskItem)MemberwiseClone();
}
