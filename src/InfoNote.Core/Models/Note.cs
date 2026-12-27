using System.Text.Json.Serialization;

namespace InfoNote.Core.Models;

/// <summary>Обычная текстовая заметка.</summary>
public sealed class Note
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public bool IsPinned { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    [JsonIgnore]
    public bool IsEmpty => string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(Text);

    [JsonIgnore]
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? "Без названия" : Title.Trim();

    [JsonIgnore]
    public string Snippet
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Text)) return "Пустая заметка";
            var collapsed = string.Join(' ', Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return collapsed.Length <= 160 ? collapsed : collapsed[..157] + "…";
        }
    }

    public Note Clone() => (Note)MemberwiseClone();
}
