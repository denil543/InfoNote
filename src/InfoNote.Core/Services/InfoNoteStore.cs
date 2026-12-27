using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using InfoNote.Core.Models;

namespace InfoNote.Core.Services;

/// <summary>
/// Локальное хранилище приложения: один JSON-файл, атомарная запись, восстановление после повреждения.
/// Все операции изменения данных сами сохраняют файл.
/// </summary>
public sealed class InfoNoteStore
{
    public const string DefaultFileName = "infonote.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly object _gate = new();

    public InfoNoteStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Путь к файлу не задан.", nameof(filePath));
        FilePath = filePath;
    }

    public string FilePath { get; }
    public AppData Data { get; private set; } = new();
    public IReadOnlyList<TaskItem> Tasks => Data.Tasks;
    public IReadOnlyList<Note> Notes => Data.Notes;

    /// <summary>true, если при последней загрузке файл был повреждён и данные начаты заново.</summary>
    public bool LastLoadRecoveredFromCorruption { get; private set; }
    public string? LastCorruptBackupPath { get; private set; }

    // ---------------------------------------------------------------- load / save

    public void Load()
    {
        lock (_gate)
        {
            LastLoadRecoveredFromCorruption = false;
            LastCorruptBackupPath = null;

            if (!File.Exists(FilePath))
            {
                Data = new AppData();
                return;
            }

            try
            {
                var json = File.ReadAllText(FilePath, Encoding.UTF8);
                var parsed = JsonSerializer.Deserialize<AppData>(json, JsonOptions);
                if (parsed is null) throw new JsonException("Пустой файл данных.");

                parsed.Tasks ??= new List<TaskItem>();
                parsed.Notes ??= new List<Note>();
                parsed.Tasks.RemoveAll(t => t is null);
                parsed.Notes.RemoveAll(n => n is null);
                foreach (var t in parsed.Tasks)
                {
                    t.Id = string.IsNullOrWhiteSpace(t.Id) ? Guid.NewGuid().ToString("N") : t.Id;
                    t.Title ??= string.Empty;
                    t.Details ??= string.Empty;
                    if (t.OriginalDate == default) t.OriginalDate = t.PlannedDate;
                    if (t.CreatedAt == default) t.CreatedAt = DateTime.Now;
                    if (t.UpdatedAt == default) t.UpdatedAt = t.CreatedAt;
                }
                foreach (var n in parsed.Notes)
                {
                    n.Id = string.IsNullOrWhiteSpace(n.Id) ? Guid.NewGuid().ToString("N") : n.Id;
                    n.Title ??= string.Empty;
                    n.Text ??= string.Empty;
                    if (n.CreatedAt == default) n.CreatedAt = DateTime.Now;
                    if (n.UpdatedAt == default) n.UpdatedAt = n.CreatedAt;
                }
                if (parsed.Version <= 0) parsed.Version = 1;
                Data = parsed;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or DecoderFallbackException)
            {
                // Файл повреждён — сохраняем копию и начинаем с чистых данных, чтобы приложение не падало.
                Data = new AppData();
                LastLoadRecoveredFromCorruption = true;
                try
                {
                    var backup = FilePath + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bak";
                    File.Copy(FilePath, backup, overwrite: true);
                    LastCorruptBackupPath = backup;
                }
                catch
                {
                    // Резервная копия — не критично.
                }
            }
        }
    }

    public void Save()
    {
        lock (_gate)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var tmp = FilePath + ".tmp";
            var json = JsonSerializer.Serialize(Data, JsonOptions);
            File.WriteAllText(tmp, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tmp, FilePath, overwrite: true);
        }
    }

    // ---------------------------------------------------------------- tasks

    public TaskItem AddTask(string title, DateOnly plannedDate, TaskPriority priority, DateTime now,
        TimeSpan? reminderTime = null, string details = "")
    {
        lock (_gate)
        {
            var task = new TaskItem
            {
                Title = (title ?? string.Empty).Trim(),
                Details = (details ?? string.Empty).Trim(),
                Priority = priority,
                PlannedDate = plannedDate,
                OriginalDate = plannedDate,
                ReminderTime = reminderTime,
                CreatedAt = now,
                UpdatedAt = now,
            };
            Data.Tasks.Add(task);
            Save();
            return task;
        }
    }

    /// <summary>
    /// Сохраняет изменения дела из редактора. Если пользователь вручную сменил дату — счётчик переносов
    /// сбрасывается; если сменилось время напоминания — напоминание считается новым.
    /// </summary>
    public TaskItem SaveTask(TaskItem incoming, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        lock (_gate)
        {
            var existing = Data.Tasks.FirstOrDefault(t => t.Id == incoming.Id);
            if (existing is null)
            {
                incoming.Title = (incoming.Title ?? string.Empty).Trim();
                incoming.Details = (incoming.Details ?? string.Empty).Trim();
                if (incoming.CreatedAt == default) incoming.CreatedAt = now;
                if (incoming.OriginalDate == default) incoming.OriginalDate = incoming.PlannedDate;
                incoming.UpdatedAt = now;
                Data.Tasks.Add(incoming);
                Save();
                return incoming;
            }

            var dateChanged = existing.PlannedDate != incoming.PlannedDate;
            var timeChanged = existing.ReminderTime != incoming.ReminderTime;

            existing.Title = (incoming.Title ?? string.Empty).Trim();
            existing.Details = (incoming.Details ?? string.Empty).Trim();
            existing.Priority = incoming.Priority;

            if (dateChanged)
            {
                existing.PlannedDate = incoming.PlannedDate;
                existing.OriginalDate = incoming.PlannedDate;
                existing.RolloverCount = 0;
            }
            if (timeChanged) existing.ReminderTime = incoming.ReminderTime;

            if (dateChanged || timeChanged)
            {
                existing.LastReminderFiredAt = null;
                existing.SnoozeUntil = null;
            }

            existing.IsDone = incoming.IsDone;
            existing.DoneAt = incoming.IsDone ? incoming.DoneAt ?? existing.DoneAt ?? now : null;
            existing.UpdatedAt = now;
            Save();
            return existing;
        }
    }

    public TaskItem? SetDone(string id, bool isDone, DateTime now)
    {
        lock (_gate)
        {
            var task = Data.Tasks.FirstOrDefault(t => t.Id == id);
            if (task is null) return null;
            if (task.IsDone == isDone) return task;

            task.IsDone = isDone;
            task.DoneAt = isDone ? now : null;
            task.SnoozeUntil = null;
            task.UpdatedAt = now;
            if (!isDone && task.PlannedDate < DateOnly.FromDateTime(now))
            {
                // Вернули к жизни старое выполненное дело — оно снова актуально сегодня.
                if (task.RolloverCount == 0) task.OriginalDate = task.PlannedDate;
                task.PlannedDate = DateOnly.FromDateTime(now);
                task.RolloverCount++;
            }
            Save();
            return task;
        }
    }

    public bool DeleteTask(string id)
    {
        lock (_gate)
        {
            var removed = Data.Tasks.RemoveAll(t => t.Id == id) > 0;
            if (removed) Save();
            return removed;
        }
    }

    /// <summary>
    /// Переносит все невыполненные дела с прошедших дат на today. Возвращает количество перенесённых.
    /// Исходная дата сохраняется в OriginalDate, счётчик RolloverCount растёт.
    /// </summary>
    public int RolloverOverdue(DateOnly today, DateTime now)
    {
        lock (_gate)
        {
            var count = 0;
            foreach (var task in Data.Tasks)
            {
                if (task.IsDone || task.PlannedDate >= today) continue;

                if (task.RolloverCount == 0) task.OriginalDate = task.PlannedDate;
                task.PlannedDate = today;
                task.RolloverCount++;
                task.SnoozeUntil = null;
                task.UpdatedAt = now;
                count++;
            }
            if (count > 0) Save();
            return count;
        }
    }

    /// <summary>Отмечает сработавшее напоминание (чтобы не показать его повторно).</summary>
    public TaskItem? MarkReminderFired(string taskId, DateTime now)
    {
        lock (_gate)
        {
            var task = Data.Tasks.FirstOrDefault(t => t.Id == taskId);
            if (task is null) return null;
            ReminderMath.MarkFired(task, now);
            Save();
            return task;
        }
    }

    /// <summary>Откладывает напоминание дела на несколько минут.</summary>
    public TaskItem? SnoozeReminder(string taskId, DateTime now, int minutes)
    {
        lock (_gate)
        {
            var task = Data.Tasks.FirstOrDefault(t => t.Id == taskId);
            if (task is null || task.ReminderTime is null) return null;
            ReminderMath.Snooze(task, now, minutes);
            Save();
            return task;
        }
    }

    public int ClearCompleted()
    {
        lock (_gate)
        {
            var removed = Data.Tasks.RemoveAll(t => t.IsDone);
            if (removed > 0) Save();
            return removed;
        }
    }

    // ---------------------------------------------------------------- notes

    public Note SaveNote(Note incoming, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        lock (_gate)
        {
            var existing = Data.Notes.FirstOrDefault(n => n.Id == incoming.Id);
            if (existing is null)
            {
                incoming.Title ??= string.Empty;
                incoming.Text ??= string.Empty;
                if (incoming.CreatedAt == default) incoming.CreatedAt = now;
                incoming.UpdatedAt = now;
                Data.Notes.Add(incoming);
                Save();
                return incoming;
            }

            existing.Title = incoming.Title ?? string.Empty;
            existing.Text = incoming.Text ?? string.Empty;
            existing.IsPinned = incoming.IsPinned;
            existing.UpdatedAt = now;
            Save();
            return existing;
        }
    }

    public bool DeleteNote(string id)
    {
        lock (_gate)
        {
            var removed = Data.Notes.RemoveAll(n => n.Id == id) > 0;
            if (removed) Save();
            return removed;
        }
    }

    public Note? ToggleNotePin(string id)
    {
        lock (_gate)
        {
            var note = Data.Notes.FirstOrDefault(n => n.Id == id);
            if (note is null) return null;
            note.IsPinned = !note.IsPinned;
            Save();
            return note;
        }
    }

    // ---------------------------------------------------------------- backup / merge

    public string ExportJson() => JsonSerializer.Serialize(Data, JsonOptions);

    /// <summary>
    /// Объединяет данные из резервной копии с текущими: новые записи добавляются,
    /// совпадающие по Id обновляются, если в импорте они новее. Ничего не удаляется.
    /// </summary>
    public (int Added, int Updated) MergeJson(string json, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Пустой файл резервной копии.", nameof(json));
        AppData? other;
        try
        {
            other = JsonSerializer.Deserialize<AppData>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Файл не похож на резервную копию InfoNote.", ex);
        }
        if (other is null) throw new InvalidDataException("Файл не похож на резервную копию InfoNote.");

        int added = 0, updated = 0;
        lock (_gate)
        {
            other.Tasks ??= new List<TaskItem>();
            other.Notes ??= new List<Note>();
            other.Tasks.RemoveAll(t => t is null);
            other.Notes.RemoveAll(n => n is null);

            foreach (var t in other.Tasks)
            {
                if (string.IsNullOrWhiteSpace(t.Id)) t.Id = Guid.NewGuid().ToString("N");
                t.Title ??= string.Empty;
                t.Details ??= string.Empty;
                if (t.OriginalDate == default) t.OriginalDate = t.PlannedDate;

                var mine = Data.Tasks.FirstOrDefault(x => x.Id == t.Id);
                if (mine is null)
                {
                    Data.Tasks.Add(t);
                    added++;
                }
                else if (t.UpdatedAt > mine.UpdatedAt)
                {
                    mine.Title = t.Title;
                    mine.Details = t.Details;
                    mine.Priority = t.Priority;
                    mine.PlannedDate = t.PlannedDate;
                    mine.OriginalDate = t.OriginalDate;
                    mine.ReminderTime = t.ReminderTime;
                    mine.SnoozeUntil = t.SnoozeUntil;
                    mine.LastReminderFiredAt = t.LastReminderFiredAt;
                    mine.IsDone = t.IsDone;
                    mine.DoneAt = t.DoneAt;
                    mine.RolloverCount = t.RolloverCount;
                    mine.UpdatedAt = t.UpdatedAt;
                    updated++;
                }
            }

            foreach (var n in other.Notes)
            {
                if (string.IsNullOrWhiteSpace(n.Id)) n.Id = Guid.NewGuid().ToString("N");
                n.Title ??= string.Empty;
                n.Text ??= string.Empty;

                var mine = Data.Notes.FirstOrDefault(x => x.Id == n.Id);
                if (mine is null)
                {
                    Data.Notes.Add(n);
                    added++;
                }
                else if (n.UpdatedAt > mine.UpdatedAt)
                {
                    mine.Title = n.Title;
                    mine.Text = n.Text;
                    mine.IsPinned = n.IsPinned;
                    mine.UpdatedAt = n.UpdatedAt;
                    updated++;
                }
            }

            if (added > 0 || updated > 0) Save();
        }
        return (added, updated);
    }
}
