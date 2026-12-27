using InfoNote.Core.Models;

namespace InfoNote.Core.Services;

/// <summary>
/// Чистые правила работы с напоминаниями: когда напомнить и когда напоминание уже пора показать.
/// Не зависит от платформы и легко тестируется.
/// </summary>
public static class ReminderMath
{
    /// <summary>Пора ли показать напоминание по делу прямо сейчас.</summary>
    public static bool IsReminderDue(TaskItem task, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (task.IsDone || task.ReminderTime is null) return false;

        if (task.SnoozeUntil is DateTime snooze && snooze > DateTime.MinValue)
            return snooze <= now;

        var occurrence = task.ReminderOccurrence;
        return occurrence <= now && (task.LastReminderFiredAt is null || task.LastReminderFiredAt < occurrence);
    }

    /// <summary>
    /// Ближайший момент, когда нужно напомнить (включая «уже пора» — тогда возвращается now).
    /// null — напоминание не нужно (выключено, дело выполнено или уже отработало).
    /// </summary>
    public static DateTime? NextReminderAt(TaskItem task, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (task.IsDone || task.ReminderTime is null) return null;

        if (task.SnoozeUntil is DateTime snooze && snooze > DateTime.MinValue)
            return snooze > now ? snooze : now;

        var occurrence = task.ReminderOccurrence;
        if (task.LastReminderFiredAt is DateTime fired && fired >= occurrence)
            return null;

        return occurrence > now ? occurrence : now;
    }

    /// <summary>Момент напоминания, который ещё в будущем (для системного планировщика ОС).</summary>
    public static DateTime? NextFutureReminderAt(TaskItem task, DateTime now)
    {
        var next = NextReminderAt(task, now);
        return next is DateTime t && t > now ? t : null;
    }

    /// <summary>Переносит напоминание на указанное число минут вперёд.</summary>
    public static void Snooze(TaskItem task, DateTime now, int minutes)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (task.ReminderTime is null) return;
        task.SnoozeUntil = now.AddMinutes(Math.Max(1, minutes));
        task.UpdatedAt = now;
    }

    /// <summary>Отмечает, что напоминание по текущему вхождению уже обработано.</summary>
    public static void MarkFired(TaskItem task, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (task.ReminderTime is null) return;
        task.LastReminderFiredAt = task.ReminderOccurrence;
        task.SnoozeUntil = null;
        task.UpdatedAt = now;
    }
}
