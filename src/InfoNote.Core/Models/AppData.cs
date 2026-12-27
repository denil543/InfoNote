namespace InfoNote.Core.Models;

/// <summary>Всё содержимое приложения: дела и заметки. Хранится одним JSON-файлом на устройстве.</summary>
public sealed class AppData
{
    public int Version { get; set; } = 1;
    public List<TaskItem> Tasks { get; set; } = new();
    public List<Note> Notes { get; set; } = new();
}
