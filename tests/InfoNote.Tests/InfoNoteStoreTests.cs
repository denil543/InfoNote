using System.Text.Json;
using InfoNote.Core.Models;
using InfoNote.Core.Services;

namespace InfoNote.Tests;

public sealed class InfoNoteStoreTests : IDisposable
{
    private readonly string _dir;
    private readonly string _file;
    private static readonly DateTime Now = new(2026, 12, 26, 12, 0, 0);
    private static readonly DateOnly Today = new(2026, 12, 26);

    public InfoNoteStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "infonote-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _file = Path.Combine(_dir, "infonote.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private InfoNoteStore NewStore() => new(_file);

    private static TaskItem Task(string title, DateOnly date, TaskPriority p = TaskPriority.Normal, TimeSpan? reminder = null) => new()
    {
        Title = title,
        PlannedDate = date,
        OriginalDate = date,
        Priority = p,
        ReminderTime = reminder,
    };

    [Fact]
    public void Load_MissingFile_ReturnsEmpty()
    {
        var store = NewStore();
        store.Load();
        Assert.Empty(store.Tasks);
        Assert.Empty(store.Notes);
        Assert.False(store.LastLoadRecoveredFromCorruption);
    }

    [Fact]
    public void AddTask_Saves_AndReloads()
    {
        var store = NewStore();
        store.Load();
        var added = store.AddTask("  Сделать отчёт  ", Today, TaskPriority.High, Now, new TimeSpan(18, 30, 0), " подробности ");

        Assert.Equal("Сделать отчёт", added.Title);
        Assert.Equal("подробности", added.Details);
        Assert.Equal(Today, added.OriginalDate);

        var reloaded = NewStore();
        reloaded.Load();
        var t = Assert.Single(reloaded.Tasks);
        Assert.Equal(added.Id, t.Id);
        Assert.Equal("Сделать отчёт", t.Title);
        Assert.Equal(TaskPriority.High, t.Priority);
        Assert.Equal(Today, t.PlannedDate);
        Assert.Equal(new TimeSpan(18, 30, 0), t.ReminderTime);
        Assert.Equal(Now, t.CreatedAt);
        Assert.False(File.Exists(_file + ".tmp"));
    }

    [Fact]
    public void Rollover_MovesOverdueActiveTasks_ToToday()
    {
        var store = NewStore();
        store.Load();
        var overdue = store.AddTask("просрочено", Today.AddDays(-2), TaskPriority.Normal, Now);
        var overdueHigh = store.AddTask("важное просроченное", Today.AddDays(-1), TaskPriority.High, Now);
        var future = store.AddTask("будущее", Today.AddDays(3), TaskPriority.Normal, Now);
        var todayTask = store.AddTask("на сегодня", Today, TaskPriority.Normal, Now);
        var doneOverdue = store.AddTask("сделано вчера", Today.AddDays(-1), TaskPriority.Normal, Now);
        store.SetDone(doneOverdue.Id, true, Now);

        var moved = store.RolloverOverdue(Today, Now);

        Assert.Equal(2, moved);
        Assert.Equal(Today, overdue.PlannedDate);
        Assert.Equal(1, overdue.RolloverCount);
        Assert.Equal(Today.AddDays(-2), overdue.OriginalDate);
        Assert.Equal(Today, overdueHigh.PlannedDate);
        Assert.Equal(1, overdueHigh.RolloverCount);
        Assert.Equal(Today.AddDays(-1), overdueHigh.OriginalDate);
        Assert.True(overdueHigh.IsRolledOver);
        Assert.Equal(Today.AddDays(3), future.PlannedDate);
        Assert.Equal(0, future.RolloverCount);
        Assert.Equal(Today, todayTask.PlannedDate);
        Assert.Equal(0, todayTask.RolloverCount);
        Assert.Equal(Today.AddDays(-1), doneOverdue.PlannedDate);
        Assert.Equal(0, doneOverdue.RolloverCount);

        // Второй перенос на следующий день: исходная дата сохраняется, счётчик растёт.
        var nextDay = Today.AddDays(1);
        var movedAgain = store.RolloverOverdue(nextDay, Now.AddDays(1));
        Assert.Equal(3, movedAgain); // два просроченных + «на сегодня», которое тоже перешло на завтра
        Assert.Equal(nextDay, overdue.PlannedDate);
        Assert.Equal(2, overdue.RolloverCount);
        Assert.Equal(Today.AddDays(-2), overdue.OriginalDate);

        var reloaded = NewStore();
        reloaded.Load();
        Assert.Equal(2, reloaded.Tasks.Single(t => t.Id == overdue.Id).RolloverCount);
    }

    [Fact]
    public void Rollover_NoOverdue_DoesNotRewriteFile()
    {
        var store = NewStore();
        store.Load();
        store.AddTask("сегодня", Today, TaskPriority.Normal, Now);
        var before = File.GetLastWriteTimeUtc(_file);
        Thread.Sleep(30);

        Assert.Equal(0, store.RolloverOverdue(Today, Now.AddHours(1)));
        Assert.Equal(before, File.GetLastWriteTimeUtc(_file));
    }

    [Fact]
    public void SetDone_MarksAndUnmarks_AndUndoingOldTaskRollsItToToday()
    {
        var store = NewStore();
        store.Load();
        var task = store.AddTask("дело", Today.AddDays(-3), TaskPriority.Normal, Now);

        store.SetDone(task.Id, true, Now.AddHours(1));
        Assert.True(task.IsDone);
        Assert.Equal(Now.AddHours(1), task.DoneAt);

        store.SetDone(task.Id, false, Now.AddDays(1));
        Assert.False(task.IsDone);
        Assert.Null(task.DoneAt);
        Assert.Equal(Today.AddDays(1), task.PlannedDate);
        Assert.Equal(1, task.RolloverCount);
        Assert.Equal(Today.AddDays(-3), task.OriginalDate);
    }

    [Fact]
    public void SaveTask_ManualDateChange_ResetsRolloverAndReminder()
    {
        var store = NewStore();
        store.Load();
        var task = store.AddTask("дело", Today, TaskPriority.Normal, Now, new TimeSpan(10, 0, 0));
        task.RolloverCount = 2;
        task.OriginalDate = Today.AddDays(-2);
        task.LastReminderFiredAt = Today.ToDateTime(new TimeOnly(10, 0));
        store.Save(); // сохраняем подготовленное состояние

        var edited = task.Clone();
        edited.Title = "  новое название ";
        edited.Details = "детали";
        edited.Priority = TaskPriority.High;
        edited.PlannedDate = Today.AddDays(5);

        var saved = store.SaveTask(edited, Now.AddHours(1));

        Assert.Equal("новое название", saved.Title);
        Assert.Equal("детали", saved.Details);
        Assert.Equal(TaskPriority.High, saved.Priority);
        Assert.Equal(Today.AddDays(5), saved.PlannedDate);
        Assert.Equal(Today.AddDays(5), saved.OriginalDate);
        Assert.Equal(0, saved.RolloverCount);
        Assert.Null(saved.LastReminderFiredAt);
        Assert.Null(saved.SnoozeUntil);
        Assert.Equal(new TimeSpan(10, 0, 0), saved.ReminderTime);
    }

    [Fact]
    public void SaveTask_OnlyTitleChange_KeepsRollover()
    {
        var store = NewStore();
        store.Load();
        var task = store.AddTask("дело", Today.AddDays(-2), TaskPriority.Normal, Now, new TimeSpan(10, 0, 0));
        Assert.Equal(1, store.RolloverOverdue(Today, Now));
        task.LastReminderFiredAt = Today.ToDateTime(new TimeOnly(10, 0));
        store.Save();

        var edited = task.Clone();
        edited.Title = "переименовано";
        var saved = store.SaveTask(edited, Now.AddHours(1));

        Assert.Equal(1, saved.RolloverCount);
        Assert.Equal(Today.AddDays(-2), saved.OriginalDate);
        Assert.Equal(Today.ToDateTime(new TimeOnly(10, 0)), saved.LastReminderFiredAt);
    }

    [Fact]
    public void SaveTask_ReminderTimeChange_ResetsReminderState()
    {
        var store = NewStore();
        store.Load();
        var task = store.AddTask("дело", Today, TaskPriority.Normal, Now, new TimeSpan(10, 0, 0));
        task.LastReminderFiredAt = Today.ToDateTime(new TimeOnly(10, 0));
        task.SnoozeUntil = Now.AddHours(11);
        store.Save();

        var edited = task.Clone();
        edited.ReminderTime = new TimeSpan(15, 0, 0);
        var saved = store.SaveTask(edited, Now.AddHours(1));

        Assert.Null(saved.LastReminderFiredAt);
        Assert.Null(saved.SnoozeUntil);
        Assert.Equal(new TimeSpan(15, 0, 0), saved.ReminderTime);
    }

    [Fact]
    public void DeleteTask_RemovesAndPersists()
    {
        var store = NewStore();
        store.Load();
        var task = store.AddTask("удалить", Today, TaskPriority.Normal, Now);
        Assert.True(store.DeleteTask(task.Id));
        Assert.False(store.DeleteTask(task.Id));

        var reloaded = NewStore();
        reloaded.Load();
        Assert.Empty(reloaded.Tasks);
    }

    [Fact]
    public void ReminderState_IsPersisted()
    {
        var store = NewStore();
        store.Load();
        var task = store.AddTask("дело", Today, TaskPriority.Normal, Now, new TimeSpan(10, 0, 0));

        store.SnoozeReminder(task.Id, Now, 10);
        Assert.Equal(Now.AddMinutes(10), task.SnoozeUntil);

        store.MarkReminderFired(task.Id, Now.AddMinutes(10));
        Assert.Null(task.SnoozeUntil);
        Assert.Equal(Today.ToDateTime(new TimeOnly(10, 0)), task.LastReminderFiredAt);

        var reloaded = NewStore();
        reloaded.Load();
        var t = Assert.Single(reloaded.Tasks);
        Assert.Equal(Today.ToDateTime(new TimeOnly(10, 0)), t.LastReminderFiredAt);
        Assert.Null(t.SnoozeUntil);
    }

    [Fact]
    public void Notes_CrudAndPin()
    {
        var store = NewStore();
        store.Load();

        var note = store.SaveNote(new Note { Title = "Список", Text = "Молоко\nХлеб" }, Now);
        Assert.Equal(Now, note.CreatedAt);
        Assert.Equal(Now, note.UpdatedAt);

        var edited = note.Clone();
        edited.Title = "Список покупок";
        edited.Text = "Молоко, хлеб, сыр";
        store.SaveNote(edited, Now.AddHours(2));
        var reloaded0 = NewStore();
        reloaded0.Load();
        var n = Assert.Single(reloaded0.Notes);
        Assert.Equal("Список покупок", n.Title);
        Assert.Equal("Молоко, хлеб, сыр", n.Text);
        Assert.Equal(Now.AddHours(2), n.UpdatedAt);
        Assert.Equal(Now, n.CreatedAt);

        store.ToggleNotePin(note.Id);
        Assert.True(note.IsPinned);
        Assert.Equal(Now.AddHours(2), note.UpdatedAt); // закрепление не меняет дату изменения
        store.ToggleNotePin(note.Id);
        Assert.False(note.IsPinned);

        Assert.True(store.DeleteNote(note.Id));
        Assert.False(store.DeleteNote(note.Id));

        var reloaded = NewStore();
        reloaded.Load();
        Assert.Empty(reloaded.Notes);
    }

    [Fact]
    public void Note_DisplayHelpers()
    {
        var n = new Note { Title = "  ", Text = "  первая   строка\n\nвторая  " };
        Assert.Equal("Без названия", n.DisplayTitle);
        Assert.Equal("первая строка вторая", n.Snippet);
        Assert.False(n.IsEmpty);

        Assert.True(new Note().IsEmpty);
        Assert.Equal("Пустая заметка", new Note().Snippet);
    }

    [Fact]
    public void Load_CorruptFile_RecoversAndBacksUp()
    {
        File.WriteAllText(_file, "{ это не json ]]");
        var store = NewStore();

        store.Load();

        Assert.Empty(store.Tasks);
        Assert.Empty(store.Notes);
        Assert.True(store.LastLoadRecoveredFromCorruption);
        Assert.NotNull(store.LastCorruptBackupPath);
        Assert.True(File.Exists(store.LastCorruptBackupPath));
        Assert.Equal("{ это не json ]]", File.ReadAllText(store.LastCorruptBackupPath!));
    }

    [Fact]
    public void Load_NullCollections_AreNormalized()
    {
        File.WriteAllText(_file, "{\"version\":1,\"tasks\":null,\"notes\":null}");
        var store = NewStore();
        store.Load();
        Assert.NotNull(store.Tasks);
        Assert.NotNull(store.Notes);
        Assert.False(store.LastLoadRecoveredFromCorruption);
    }

    [Fact]
    public void ClearCompleted_RemovesOnlyDone()
    {
        var store = NewStore();
        store.Load();
        var a = store.AddTask("a", Today, TaskPriority.Normal, Now);
        var b = store.AddTask("b", Today, TaskPriority.Normal, Now);
        store.SetDone(a.Id, true, Now);

        Assert.Equal(1, store.ClearCompleted());
        Assert.Equal(b.Id, Assert.Single(store.Tasks).Id);
        Assert.Equal(0, store.ClearCompleted());
    }

    [Fact]
    public void Export_And_Merge_AddsMissing_AndUpdatesNewer()
    {
        var storeA = NewStore();
        storeA.Load();
        var shared = storeA.AddTask("общее", Today, TaskPriority.Normal, Now);
        var onlyA = storeA.AddTask("только A", Today, TaskPriority.Normal, Now);
        var noteA = storeA.SaveNote(new Note { Title = "заметка A", Text = "текст" }, Now);
        var export = storeA.ExportJson();

        var fileB = Path.Combine(_dir, "b.json");
        var storeB = new InfoNoteStore(fileB);
        storeB.Load();
        var bTask = storeB.AddTask("только B", Today, TaskPriority.Normal, Now);

        var (added, updated) = storeB.MergeJson(export, Now.AddHours(1));
        Assert.Equal(3, added);
        Assert.Equal(0, updated);
        Assert.Equal(3, storeB.Tasks.Count);
        Assert.Single(storeB.Notes);
        Assert.Contains(storeB.Notes, n => n.Id == noteA.Id);
        Assert.Contains(storeB.Tasks, t => t.Id == onlyA.Id);
        Assert.Contains(storeB.Tasks, t => t.Id == bTask.Id);

        // Повторный импорт ничего не дублирует.
        var (added2, updated2) = storeB.MergeJson(export, Now.AddHours(2));
        Assert.Equal(0, added2);
        Assert.Equal(0, updated2);

        // Более новая версия общего дела обновляет запись.
        shared.Title = "общее (изменено в A)";
        shared.UpdatedAt = Now.AddHours(3);
        storeA.Save();
        var (added3, updated3) = storeB.MergeJson(storeA.ExportJson(), Now.AddHours(4));
        Assert.Equal(0, added3);
        Assert.Equal(1, updated3);
        Assert.Equal("общее (изменено в A)", storeB.Tasks.Single(t => t.Id == shared.Id).Title);
    }

    [Fact]
    public void MergeJson_InvalidJson_Throws()
    {
        var store = NewStore();
        store.Load();
        Assert.Throws<InvalidDataException>(() => store.MergeJson("не json", Now));
        Assert.Throws<ArgumentException>(() => store.MergeJson("   ", Now));
    }

    [Fact]
    public void Save_WritesReadableCyrillicJson()
    {
        var store = NewStore();
        store.Load();
        store.AddTask("Позвонить маме", Today, TaskPriority.Normal, Now);
        var json = File.ReadAllText(_file);
        Assert.Contains("Позвонить маме", json);
        Assert.Contains("\"Title\"", json);
    }
}
