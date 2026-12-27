using InfoNote.Core.Models;
using InfoNote.Core.Services;

namespace InfoNote.Tests;

public class ReminderMathTests
{
    private static readonly DateOnly Day = new(2026, 12, 26);

    private static TaskItem TaskAt(TimeSpan? reminder, DateOnly? date = null) => new()
    {
        Title = "Позвонить",
        PlannedDate = date ?? Day,
        OriginalDate = date ?? Day,
        ReminderTime = reminder,
    };

    [Fact]
    public void NoReminder_IsNeverDue()
    {
        var t = TaskAt(null);
        var now = Day.ToDateTime(new TimeOnly(23, 0));
        Assert.False(ReminderMath.IsReminderDue(t, now));
        Assert.Null(ReminderMath.NextReminderAt(t, now));
    }

    [Fact]
    public void FutureReminder_IsNotDue_ButScheduled()
    {
        var t = TaskAt(new TimeSpan(18, 0, 0));
        var now = Day.ToDateTime(new TimeOnly(12, 0));
        Assert.False(ReminderMath.IsReminderDue(t, now));
        Assert.Equal(Day.ToDateTime(new TimeOnly(18, 0)), ReminderMath.NextReminderAt(t, now));
        Assert.Equal(Day.ToDateTime(new TimeOnly(18, 0)), ReminderMath.NextFutureReminderAt(t, now));
    }

    [Fact]
    public void AtExactTime_AndAfter_ReminderIsDue()
    {
        var t = TaskAt(new TimeSpan(18, 0, 0));
        var exact = Day.ToDateTime(new TimeOnly(18, 0));
        Assert.True(ReminderMath.IsReminderDue(t, exact));
        Assert.Equal(exact, ReminderMath.NextReminderAt(t, exact));

        var later = Day.ToDateTime(new TimeOnly(19, 30));
        Assert.True(ReminderMath.IsReminderDue(t, later));
        Assert.Equal(later, ReminderMath.NextReminderAt(t, later));
        // Для системного планировщика «уже пора» не ставим в будущее.
        Assert.Null(ReminderMath.NextFutureReminderAt(t, later));
    }

    [Fact]
    public void AfterFired_ReminderIsNotDueAgain()
    {
        var t = TaskAt(new TimeSpan(18, 0, 0));
        var now = Day.ToDateTime(new TimeOnly(18, 5));
        ReminderMath.MarkFired(t, now);

        Assert.Equal(Day.ToDateTime(new TimeOnly(18, 0)), t.LastReminderFiredAt);
        Assert.False(ReminderMath.IsReminderDue(t, now));
        Assert.Null(ReminderMath.NextReminderAt(t, now));
    }

    [Fact]
    public void DoneTask_HasNoReminder()
    {
        var t = TaskAt(new TimeSpan(18, 0, 0));
        t.IsDone = true;
        var now = Day.ToDateTime(new TimeOnly(18, 5));
        Assert.False(ReminderMath.IsReminderDue(t, now));
        Assert.Null(ReminderMath.NextReminderAt(t, now));
        Assert.Null(ReminderMath.NextFutureReminderAt(t, now));
    }

    [Fact]
    public void RolledOverTask_FiresAtNewDayTime()
    {
        var t = TaskAt(new TimeSpan(10, 0, 0), new DateOnly(2026, 12, 25));
        // Вчера напоминание не сработало; дело перенесли на сегодня.
        t.PlannedDate = Day;

        var before = Day.ToDateTime(new TimeOnly(9, 30));
        Assert.False(ReminderMath.IsReminderDue(t, before));
        Assert.Equal(Day.ToDateTime(new TimeOnly(10, 0)), ReminderMath.NextReminderAt(t, before));

        var after = Day.ToDateTime(new TimeOnly(10, 1));
        Assert.True(ReminderMath.IsReminderDue(t, after));
    }

    [Fact]
    public void RolledOverTask_ThatAlreadyFiredYesterday_FiresAgainToday()
    {
        var t = TaskAt(new TimeSpan(10, 0, 0), new DateOnly(2026, 12, 25));
        ReminderMath.MarkFired(t, new DateTime(2026, 12, 25, 10, 0, 0));
        t.PlannedDate = Day;

        var now = Day.ToDateTime(new TimeOnly(10, 1));
        Assert.True(ReminderMath.IsReminderDue(t, now));

        ReminderMath.MarkFired(t, now);
        Assert.False(ReminderMath.IsReminderDue(t, now));
    }

    [Fact]
    public void Snooze_DelaysReminder()
    {
        var t = TaskAt(new TimeSpan(18, 0, 0));
        var now = Day.ToDateTime(new TimeOnly(18, 1));
        Assert.True(ReminderMath.IsReminderDue(t, now));

        ReminderMath.Snooze(t, now, 10);
        var until = now.AddMinutes(10);
        Assert.Equal(until, t.SnoozeUntil);

        Assert.False(ReminderMath.IsReminderDue(t, now.AddMinutes(5)));
        Assert.Equal(until, ReminderMath.NextReminderAt(t, now.AddMinutes(5)));

        Assert.True(ReminderMath.IsReminderDue(t, until));
        Assert.Equal(until, ReminderMath.NextReminderAt(t, until));
    }

    [Fact]
    public void MarkFiredAfterSnooze_ClearsSnooze()
    {
        var t = TaskAt(new TimeSpan(18, 0, 0));
        var now = Day.ToDateTime(new TimeOnly(18, 1));
        ReminderMath.Snooze(t, now, 10);
        var firedAt = now.AddMinutes(10);
        ReminderMath.MarkFired(t, firedAt);

        Assert.Null(t.SnoozeUntil);
        Assert.False(ReminderMath.IsReminderDue(t, firedAt.AddMinutes(1)));
        Assert.Null(ReminderMath.NextReminderAt(t, firedAt.AddMinutes(1)));
    }
}
