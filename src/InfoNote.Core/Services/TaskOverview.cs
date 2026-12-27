using InfoNote.Core.Models;

namespace InfoNote.Core.Services;

public sealed record TaskSection(string Key, string Title, IReadOnlyList<TaskItem> Items);

/// <summary>Разбиение дел на секции для экрана «Дела».</summary>
public static class TaskOverview
{
    public static List<TaskSection> BuildSections(IEnumerable<TaskItem> tasks, DateOnly today, int maxDone = 25)
    {
        var all = tasks.ToList();
        var active = all.Where(t => !t.IsDone).ToList();

        // Просроченные (если перенос ещё не был выполнен) показываем в «Сегодня».
        var todayItems = active.Where(t => t.PlannedDate <= today).ToList();
        var tomorrowItems = active.Where(t => t.PlannedDate == today.AddDays(1)).ToList();
        var laterItems = active.Where(t => t.PlannedDate > today.AddDays(1)).ToList();

        var done = all.Where(t => t.IsDone)
            .OrderByDescending(t => t.DoneAt ?? t.UpdatedAt)
            .Take(maxDone)
            .ToList();

        var sections = new List<TaskSection>();

        sections.Add(new TaskSection("today", "Сегодня", Order(todayItems)));
        sections.Add(new TaskSection("tomorrow", "Завтра", Order(tomorrowItems)));
        foreach (var group in laterItems.GroupBy(t => t.PlannedDate).OrderBy(g => g.Key))
        {
            var date = group.Key;
            var title = date.Year != today.Year
                ? date.ToString("d MMMM yyyy")
                : date.ToString("d MMMM");
            sections.Add(new TaskSection("date:" + date.ToString("yyyy-MM-dd"), title, Order(group)));
        }
        sections.Add(new TaskSection("done", "Выполнено", done));
        return sections;
    }

    /// <summary>Сортировка: сначала важные, затем по времени напоминания, затем по дате создания.</summary>
    public static List<TaskItem> Order(IEnumerable<TaskItem> tasks) => tasks
        .OrderByDescending(t => (int)t.Priority)
        .ThenBy(t => t.ReminderTime ?? TimeSpan.MaxValue)
        .ThenBy(t => t.CreatedAt)
        .ToList();

    public static (int Active, int DoneToday, int RolledOver) Stats(IEnumerable<TaskItem> tasks, DateOnly today)
    {
        var list = tasks.ToList();
        var active = list.Count(t => !t.IsDone && t.PlannedDate <= today);
        var doneToday = list.Count(t => t.IsDone && t.DoneAt is DateTime d && DateOnly.FromDateTime(d) == today);
        var rolled = list.Count(t => !t.IsDone && t.RolloverCount > 0 && t.PlannedDate <= today);
        return (active, doneToday, rolled);
    }
}
