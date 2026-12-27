using InfoNote.Core.Models;
using InfoNote.Core.Services;

namespace InfoNote.Tests;

public class TaskOverviewTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);

    private static TaskItem New(string title, DateOnly date, TaskPriority p = TaskPriority.Normal, TimeSpan? reminder = null, DateTime? created = null) => new()
    {
        Title = title,
        PlannedDate = date,
        OriginalDate = date,
        Priority = p,
        ReminderTime = reminder,
        CreatedAt = created ?? new DateTime(2026, 12, 26, 9, 0, 0),
    };

    [Fact]
    public void Sections_GoInOrder_Today_Tomorrow_LaterDates_Done()
    {
        var tasks = new[]
        {
            New("сегодня", Today),
            New("завтра", Today.AddDays(1)),
            New("через 3 дня", Today.AddDays(3)),
            New("через 2 дня", Today.AddDays(2)),
            new TaskItem { Title = "готово", PlannedDate = Today, IsDone = true, DoneAt = new DateTime(2026, 12, 26, 10, 0, 0) },
        };

        var sections = TaskOverview.BuildSections(tasks, Today);

        Assert.Equal(new[] { "today", "tomorrow", "date:2026-12-28", "date:2026-12-29", "done" },
            sections.Select(s => s.Key).ToArray());
        Assert.Equal("Сегодня", sections[0].Title);
        Assert.Equal("Завтра", sections[1].Title);
        Assert.Equal("28 декабря", sections[2].Title);
        Assert.Equal("Выполнено", sections[^1].Title);
    }

    [Fact]
    public void OverdueActiveTasks_AreShownInToday()
    {
        var tasks = new[] { New("вчера", Today.AddDays(-1)), New("позавчера", Today.AddDays(-2)) };
        var sections = TaskOverview.BuildSections(tasks, Today);
        var today = sections.Single(s => s.Key == "today");
        Assert.Equal(2, today.Items.Count);
    }

    [Fact]
    public void Ordering_ByPriority_ThenReminder_ThenCreation()
    {
        var created = new DateTime(2026, 12, 26, 9, 0, 0);
        var tasks = new[]
        {
            New("обычное без времени", Today, TaskPriority.Normal, null, created),
            New("обычное 12:00", Today, TaskPriority.Normal, new TimeSpan(12, 0, 0), created),
            New("важное 20:00", Today, TaskPriority.High, new TimeSpan(20, 0, 0), created),
            New("важное 08:00", Today, TaskPriority.High, new TimeSpan(8, 0, 0), created),
            New("важное 08:00 (раньше создано)", Today, TaskPriority.High, new TimeSpan(8, 0, 0), created.AddMinutes(-5)),
            New("низкое", Today, TaskPriority.Low, new TimeSpan(7, 0, 0), created),
        };

        var ordered = TaskOverview.Order(tasks).Select(t => t.Title).ToArray();

        Assert.Equal(new[]
        {
            "важное 08:00 (раньше создано)",
            "важное 08:00",
            "важное 20:00",
            "обычное 12:00",
            "обычное без времени",
            "низкое",
        }, ordered);
    }

    [Fact]
    public void Done_OrderedByDoneAtDescending_AndLimited()
    {
        var tasks = Enumerable.Range(0, 5).Select(i => new TaskItem
        {
            Title = "d" + i,
            PlannedDate = Today,
            IsDone = true,
            DoneAt = new DateTime(2026, 12, 26, 10, i, 0),
        }).ToList();

        var sections = TaskOverview.BuildSections(tasks, Today, maxDone: 2);
        var done = sections.Single(s => s.Key == "done");
        Assert.Equal(new[] { "d4", "d3" }, done.Items.Select(t => t.Title).ToArray());
    }

    [Fact]
    public void Stats_CountsTodayActive_DoneToday_AndRolledOver()
    {
        var rolledTask = New("b", Today);
        rolledTask.RolloverCount = 2;
        rolledTask.OriginalDate = Today.AddDays(-2);
        var tasks = new[]
        {
            New("a", Today),
            rolledTask,
            New("c", Today.AddDays(1)),
            new TaskItem { Title = "d", PlannedDate = Today, IsDone = true, DoneAt = new DateTime(2026, 12, 26, 12, 0, 0) },
            new TaskItem { Title = "e", PlannedDate = Today, IsDone = true, DoneAt = new DateTime(2026, 12, 25, 12, 0, 0) },
        };

        var (active, doneToday, rolled) = TaskOverview.Stats(tasks, Today);
        Assert.Equal(2, active);
        Assert.Equal(1, doneToday);
        Assert.Equal(1, rolled);
    }
}
