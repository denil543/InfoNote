using InfoNote.Core.Models;
using InfoNote.Core.Services;
using InfoNote.Ui;

namespace InfoNote.Views;

/// <summary>Экран «Заметки»: поиск, закреплённые сверху, карточки заметок.</summary>
public sealed class NotesView : ContentView
{
    private readonly InfoNoteStore _store;
    private readonly VerticalStackLayout _list = new() { Spacing = 10 };
    private readonly Entry _search;
    private readonly Label _subtitle;

    public NotesView(InfoNoteStore store)
    {
        _store = store;

        var titles = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        titles.Add(UiKit.Lbl("Заметки", 32, Theme.Text, semibold: true, wrap: false));
        _subtitle = UiKit.Lbl("", 13.5, Theme.Muted, maxLines: 1);
        titles.Add(_subtitle);

        var header = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12,
        };
        header.Add(titles, 0, 0);
        header.Add(UiKit.RoundButton(Icons.Plus, 48, Theme.Accent, Colors.White, () => _ = OpenEditorAsync(null),
            26, 16, semantic: "Новая заметка"), 1, 0);

        _search = UiKit.Input("Поиск по заметкам…");
        _search.TextChanged += (_, _) => Refresh();
        _search.ReturnType = ReturnType.Search;
        var searchRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 10,
            Padding = new Thickness(14, 4, 10, 4),
        };
        searchRow.Add(UiKit.Icon(Icons.Search, 19, Theme.Muted), 0, 0);
        searchRow.Add(_search, 1, 0);
        var searchBox = UiKit.Box(16, Theme.Surface, searchRow, Theme.Border, 1);

        var content = new VerticalStackLayout { Spacing = 16 };
        content.Add(header);
        content.Add(searchBox);
        content.Add(_list);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 16, 20, 28),
                Children = { content },
            },
        };
    }

    public void OnActivated() => Refresh();

    public void Refresh()
    {
        var now = DateTime.Now;
        var notes = _store.Notes.ToList();
        _subtitle.Text = notes.Count == 0
            ? "Мысли, конспекты и списки — всё в одном месте"
            : $"{notes.Count} {Fmt.Plural(notes.Count, "заметка", "заметки", "заметок")}"
              + (notes.Any(n => n.IsPinned) ? $" · закреплено: {notes.Count(n => n.IsPinned)}" : string.Empty);

        var query = (_search.Text ?? string.Empty).Trim();
        var filtered = notes
            .Where(n => query.Length == 0
                        || n.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || n.Text.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(n => n.IsPinned)
            .ThenByDescending(n => n.UpdatedAt)
            .ToList();

        _list.Children.Clear();
        if (filtered.Count == 0)
        {
            _list.Add(BuildEmptyState(query.Length > 0));
            return;
        }

        foreach (var note in filtered)
            _list.Add(BuildCard(note, now));
    }

    private View BuildEmptyState(bool hasQuery)
    {
        var stack = new VerticalStackLayout { Spacing = 10, HorizontalOptions = LayoutOptions.Center, Padding = new Thickness(12, 40, 12, 20) };
        stack.Add(UiKit.Box(84, Theme.AccentSoft, UiKit.Icon(hasQuery ? Icons.Search : Icons.Notes, 38, Theme.Accent), Theme.AccentBorder, 1, new Thickness(22)).Center());
        stack.Add(UiKit.Lbl(hasQuery ? "Ничего не найдено" : "Заметок пока нет", 19, Theme.Text, semibold: true, wrap: false, align: TextAlignment.Center).Center());
        stack.Add(UiKit.Lbl(
            hasQuery ? "Попробуйте изменить запрос или очистите строку поиска." : "Нажмите «+», чтобы записать мысль, конспект или список. Заметки сохраняются автоматически.",
            13.5, Theme.Muted, align: TextAlignment.Center).Center());
        return stack;
    }

    private View BuildCard(Note note, DateTime now)
    {
        var body = new VerticalStackLayout { Spacing = 6 };

        var titleRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8,
        };
        titleRow.Add(new Label
        {
            Text = note.DisplayTitle,
            FontSize = 16.5,
            FontFamily = Theme.FontSemiBold,
            TextColor = string.IsNullOrWhiteSpace(note.Title) ? Theme.Muted : Theme.Text,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1,
        }, 0, 0);
        if (note.IsPinned)
            titleRow.Add(UiKit.Icon(Icons.Pin, 16, Theme.Accent), 1, 0);
        body.Add(titleRow);

        body.Add(new Label
        {
            Text = note.Snippet,
            FontSize = 13.5,
            FontFamily = Theme.FontRegular,
            TextColor = Theme.TextSoft,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2,
        });

        body.Add(UiKit.Lbl("Изменено " + Fmt.RelativeDateTime(note.UpdatedAt, now), 12, Theme.Faint, maxLines: 1));

        var card = UiKit.Box(18, Theme.Surface, body, note.IsPinned ? Theme.AccentBorder : Theme.Border, 1, new Thickness(16, 14));
        UiKit.Tap(card, () => _ = OpenEditorAsync(note));
        return card;
    }

    private async Task OpenEditorAsync(Note? note)
    {
        try
        {
            await Navigation.PushModalAsync(new NoteEditorPage(_store, note, Refresh), animated: true);
        }
        catch
        {
            // Навигация недоступна.
        }
    }
}
