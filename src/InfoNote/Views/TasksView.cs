using InfoNote.Core.Models;
using InfoNote.Core.Services;
using InfoNote.Services;
using InfoNote.Ui;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;

namespace InfoNote.Views;

/// <summary>Экран «Дела»: список дел по дням, важность, переносы и быстрое добавление.</summary>
public sealed class TasksView : ContentView
{
    private readonly InfoNoteStore _store;
    private readonly ReminderService _reminders;
    private readonly VerticalStackLayout _dynamicList = new() { Spacing = 0 };
    private readonly Entry _quickEntry;
    private readonly Label _subtitle;
    private bool _bannerDismissed;

    public TasksView(InfoNoteStore store, ReminderService reminders)
    {
        _store = store;
        _reminders = reminders;

        // ---------- шапка ----------
        var titles = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        titles.Add(UiKit.Lbl("Дела", 32, Theme.Text, semibold: true, wrap: false));
        _subtitle = UiKit.Lbl("", 13.5, Theme.Muted, maxLines: 1);
        titles.Add(_subtitle);

        var header = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12,
        };
        header.Add(titles, 0, 0);
        header.Add(UiKit.RoundButton(Icons.Plus, 48, Theme.Accent, Colors.White, () => _ = OpenEditorAsync(null),
            26, 16, semantic: "Новое дело"), 1, 0);

        // ---------- быстрое добавление ----------
        _quickEntry = UiKit.Input("Что нужно сделать?");
        _quickEntry.ReturnType = ReturnType.Done;
        _quickEntry.Completed += (_, _) => AddQuick();
        var quickAddButton = UiKit.RoundButton(Icons.Plus, 40, Theme.Accent, Colors.White, AddQuick, 22, 13,
            semantic: "Добавить дело");
        var quickGrid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8,
        };
        quickGrid.Add(_quickEntry, 0, 0);
        quickGrid.Add(quickAddButton, 1, 0);
        var quickAdd = UiKit.Box(16, Theme.Surface, quickGrid, Theme.Border, 1, new Thickness(16, 6, 8, 6));

        var content = new VerticalStackLayout { Spacing = 16 };
        content.Add(header);
        content.Add(quickAdd);
        content.Add(_dynamicList);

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
        var today = DateOnly.FromDateTime(now);
        var tasks = _store.Tasks.ToList();
        var (active, _, rolled) = TaskOverview.Stats(tasks, today);

        _subtitle.Text = active > 0
            ? $"{Fmt.DayTitle(now)} · осталось {active}"
            : $"{Fmt.DayTitle(now)} · всё выполнено";

        _dynamicList.Children.Clear();

        if (rolled > 0 && !_bannerDismissed)
            _dynamicList.Add(BuildRolledBanner(rolled));

        var sections = TaskOverview.BuildSections(tasks, today)
            .Where(s => s.Items.Count > 0)
            .ToList();

        var hasActive = sections.Any(s => s.Key != "done");
        if (!hasActive)
            _dynamicList.Add(BuildEmptyState(tasks.Count > 0));

        foreach (var section in sections)
            _dynamicList.Add(BuildSection(section, now, today));
    }

    private View BuildRolledBanner(int count)
    {
        var verb = Fmt.Plural(count, "перенесено", "перенесены", "перенесено");
        var text = $"{count} {Fmt.Plural(count, "дело", "дела", "дел")} {verb} на сегодня из прошлых дней";
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
            },
            ColumnSpacing = 8,
        };
        grid.Add(new ContentView { Content = UiKit.Icon(Icons.Rollover, 18, Theme.Warn), VerticalOptions = LayoutOptions.Center }, 0, 0);
        grid.Add(UiKit.Lbl(text, 13, Theme.Warn, wrap: true), 1, 0);
        var close = new ContentView { Content = UiKit.Icon(Icons.Close, 16, Theme.Warn), VerticalOptions = LayoutOptions.Center };
        UiKit.Tap(close, () => { _bannerDismissed = true; Refresh(); });
        grid.Add(close, 2, 0);
        return UiKit.Box(14, Theme.WarnSoft, grid, padding: new Thickness(12, 10)).WithBottomMargin(4);
    }

    private View BuildEmptyState(bool hasCompleted)
    {
        var stack = new VerticalStackLayout { Spacing = 10, HorizontalOptions = LayoutOptions.Center, Padding = new Thickness(12, 34, 12, 26) };
        stack.Add(UiKit.Box(84, Theme.AccentSoft, UiKit.Icon(hasCompleted ? Icons.Check : Icons.Tasks, 38, Theme.Accent), Theme.AccentBorder, 1,
            new Thickness(22)).Center());
        stack.Add(UiKit.Lbl(hasCompleted ? "Все дела выполнены" : "Пока пусто", 19, Theme.Text, semibold: true, wrap: false, align: TextAlignment.Center).Center());
        stack.Add(UiKit.Lbl(
            "Добавьте дело в поле выше. Если не успеете — оно само переедет на завтра, а напоминание не даст забыть.",
            13.5, Theme.Muted, align: TextAlignment.Center).Center());
        return stack;
    }

    private View BuildSection(TaskSection section, DateTime now, DateOnly today)
    {
        var isDone = section.Key == "done";
        var wrap = new VerticalStackLayout { Spacing = 10, Margin = new Thickness(0, 0, 0, 20) };

        var head = new HorizontalStackLayout { Spacing = 8, Margin = new Thickness(2, 0, 0, 0) };
        head.Add(UiKit.Lbl(section.Title.ToUpperInvariant(), 12.5, isDone ? Theme.Faint : Theme.Muted, semibold: true, wrap: false));
        head.Add(UiKit.Lbl(section.Items.Count.ToString(), 12.5, Theme.Faint, semibold: true, wrap: false));
        wrap.Add(head);

        foreach (var task in section.Items)
            wrap.Add(BuildTaskCard(task, now, today));

        return wrap;
    }

    private View BuildTaskCard(TaskItem task, DateTime now, DateOnly today)
    {
        var done = task.IsDone;
        var isHigh = task.Priority == TaskPriority.High && !done;
        var isLow = task.Priority == TaskPriority.Low && !done;

        // Чекбокс
        var box = new Border
        {
            WidthRequest = 26,
            HeightRequest = 26,
            StrokeShape = new RoundRectangle { CornerRadius = 13 },
            BackgroundColor = done ? Theme.Success : Colors.Transparent,
            Stroke = new SolidColorBrush(done ? Theme.Success : isHigh ? Theme.High : Color.FromArgb("#5A6378")),
            StrokeThickness = 2,
            Content = done ? UiKit.Icon(Icons.Check, 15, Color.FromArgb("#0E1015")) : null,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };
        var checkHit = new Grid
        {
            WidthRequest = 38,
            HeightRequest = 38,
            BackgroundColor = Colors.Transparent,
            VerticalOptions = LayoutOptions.Start,
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(-8, -6, 0, 0),
            Children = { box },
        };
        SemanticProperties.SetDescription(checkHit, done ? "Отметить как невыполненное" : "Отметить как выполненное");
        UiKit.Tap(checkHit, () => ToggleDone(task));

        // Содержимое карточки
        var body = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
        body.Add(new Label
        {
            Text = task.Title,
            FontSize = 15,
            FontFamily = Theme.FontSemiBold,
            TextColor = done ? Theme.Muted : Theme.Text,
            TextDecorations = done ? TextDecorations.Strikethrough : TextDecorations.None,
            LineBreakMode = LineBreakMode.WordWrap,
            MaxLines = 4,
        });

        var tags = new FlexLayout
        {
            Direction = FlexDirection.Row,
            Wrap = FlexWrap.Wrap,
            AlignItems = FlexAlignItems.Center,
            JustifyContent = FlexJustify.Start,
            Margin = new Thickness(0, 6, 0, 0),
        };
        void AddTag(View v)
        {
            v.Margin = new Thickness(0, 0, 6, 4);
            tags.Children.Add(v);
        }

        if (done)
        {
            var doneAt = task.DoneAt ?? task.UpdatedAt;
            AddTag(UiKit.Pill("выполнено " + Fmt.RelativeDateTime(doneAt, now), Theme.Muted, Theme.Surface2, Icons.Check));
        }
        else
        {
            if (isHigh) AddTag(UiKit.Pill("Важно", Theme.High, Theme.HighSoft, Icons.Flag));
            if (isLow) AddTag(UiKit.Pill("Низкая важность", Theme.Low, Theme.LowSoft, Icons.Flag));
            if (task.IsRolledOver)
            {
                var from = Fmt.CalendarDate(task.OriginalDate, today);
                var label = task.RolloverCount > 1
                    ? $"перенесено с {from} · {task.RolloverCount}-й день"
                    : $"перенесено с {from}";
                AddTag(UiKit.Pill(label, Theme.Warn, Theme.WarnSoft, Icons.Rollover));
            }
            if (task.ReminderTime is TimeSpan reminder)
            {
                AddTag(UiKit.Pill(Fmt.Time(reminder), Theme.TextSoft, Theme.Surface2, Icons.Bell));
            }
        }
        if (tags.Children.Count > 0) body.Add(tags);

        if (!string.IsNullOrWhiteSpace(task.Details))
        {
            body.Add(new Label
            {
                Text = task.Details.ReplaceLineEndings(" ").Trim(),
                FontSize = 13,
                FontFamily = Theme.FontRegular,
                TextColor = done ? Theme.Faint : Theme.Muted,
                LineBreakMode = LineBreakMode.TailTruncation,
                MaxLines = 1,
                Margin = new Thickness(0, 1, 0, 0),
            });
        }

        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 4,
            Padding = new Thickness(6, 12, 12, 12),
        };
        grid.Add(checkHit, 0, 0);
        grid.Add(body, 1, 0);

        var card = UiKit.Box(18, Theme.Surface, grid, isHigh ? Theme.HighBorder : Theme.Border, 1);
        if (done) card.Opacity = 0.78;
        UiKit.Tap(card, () => _ = OpenEditorAsync(task));
        return card.WithBottomMargin(0);
    }

    private void ToggleDone(TaskItem task)
    {
        var now = DateTime.Now;
        var updated = _store.SetDone(task.Id, !task.IsDone, now);
        if (updated is not null) _reminders.Refresh(updated);
        Refresh();
    }

    private void AddQuick()
    {
        var title = (_quickEntry.Text ?? string.Empty).Trim();
        if (title.Length == 0)
        {
            _quickEntry.Focus();
            return;
        }
        var now = DateTime.Now;
        var task = _store.AddTask(title, DateOnly.FromDateTime(now), TaskPriority.Normal, now);
        _quickEntry.Text = string.Empty;
        _reminders.Refresh(task);
        Refresh();
    }

    private async Task OpenEditorAsync(TaskItem? task)
    {
        try
        {
            await Navigation.PushModalAsync(new TaskEditorPage(_store, _reminders, task, Refresh), animated: true);
        }
        catch
        {
            // Навигация недоступна (например, view ещё не в дереве страницы).
        }
    }
}

internal static class ViewLayoutExtensions
{
    public static T Center<T>(this T view) where T : View
    {
        view.HorizontalOptions = LayoutOptions.Center;
        return view;
    }

    public static View WithBottomMargin(this View view, double bottom)
    {
        if (view is View v) v.Margin = new Thickness(v.Margin.Left, v.Margin.Top, v.Margin.Right, bottom);
        return view;
    }
}
