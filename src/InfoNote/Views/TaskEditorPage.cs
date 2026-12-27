using Path = Microsoft.Maui.Controls.Shapes.Path;
using InfoNote.Core.Models;
using InfoNote.Core.Services;
using InfoNote.Services;
using InfoNote.Ui;
using Microsoft.Maui.Controls.Shapes;

namespace InfoNote.Views;

/// <summary>Редактор дела: название, важность, дата, напоминание, подробности.</summary>
public sealed class TaskEditorPage : ContentPage
{
    private readonly InfoNoteStore _store;
    private readonly ReminderService _reminders;
    private readonly TaskItem? _existing;
    private readonly Action _onChanged;
    private readonly DateOnly _today;

    private readonly Entry _titleEntry;
    private readonly Editor _detailsEditor;
    private readonly Label _errorLabel;
    private readonly Label _reminderHint;
    private readonly DatePicker _datePicker;
    private readonly TimePicker _timePicker;
    private readonly Switch _reminderSwitch;
    private readonly Border _reminderDetailsBox;
    private readonly List<(TaskPriority Priority, Border Chip, Label Text, Path Icon)> _priorityChips = new();
    private readonly List<(int Kind, Border Chip, Label Text)> _dateChips = new();

    private TaskPriority _priority;
    private DateOnly _date;
    private TimeSpan _reminderTime;
    private bool _reminderOn;
    private bool _suppressEvents;

    public TaskEditorPage(InfoNoteStore store, ReminderService reminders, TaskItem? task, Action onChanged)
    {
        _store = store;
        _reminders = reminders;
        _existing = task;
        _onChanged = onChanged;

        var now = DateTime.Now;
        _today = DateOnly.FromDateTime(now);
        _priority = task?.Priority ?? TaskPriority.Normal;
        _date = task?.PlannedDate ?? _today;
        if (_date < _today) _date = _today;
        _reminderTime = task?.ReminderTime ?? NextHalfHour(now);
        _reminderOn = task?.ReminderTime is not null;

        BackgroundColor = Theme.Bg;
        Title = task is null ? "Новое дело" : "Дело";

        // ---------------- верхняя панель ----------------
        var topBar = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
            },
            Padding = new Thickness(16, 10, 16, 4),
        };
        var closeBtn = UiKit.RoundButton(Icons.Close, 40, Theme.Surface2, Theme.TextSoft, () => _ = CloseAsync(), 20, 13, semantic: "Закрыть");
        closeBtn.HorizontalOptions = LayoutOptions.Start;
        topBar.Add(closeBtn, 0, 0);
        topBar.Add(UiKit.Lbl(task is null ? "Новое дело" : "Редактирование", 16.5, Theme.Text, semibold: true, wrap: false, align: TextAlignment.Center), 1, 0);
        topBar.Add(new BoxView { WidthRequest = 40, Color = Colors.Transparent }, 2, 0);

        // ---------------- поля ----------------
        var form = new VerticalStackLayout { Spacing = 18, Padding = new Thickness(20, 8, 20, 20) };

        // название
        _titleEntry = UiKit.Input("Например, сдать отчёт", 16);
        _titleEntry.Text = task?.Title ?? string.Empty;
        _titleEntry.TextChanged += (_, _) => HideError();
        form.Add(Field("НАЗВАНИЕ", UiKit.Box(14, Theme.Surface, new ContentView { Content = _titleEntry, Padding = new Thickness(14, 2) }, Theme.Border, 1)));

        // важность
        var priorityGrid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 8,
        };
        AddPriorityChip(priorityGrid, 0, TaskPriority.Low, "Низкая", Theme.Low, Theme.LowSoft);
        AddPriorityChip(priorityGrid, 1, TaskPriority.Normal, "Обычная", Theme.Accent, Theme.AccentSoft);
        AddPriorityChip(priorityGrid, 2, TaskPriority.High, "Важная", Theme.High, Theme.HighSoft);
        form.Add(Field("ВАЖНОСТЬ", priorityGrid));

        // дата
        var dateStack = new VerticalStackLayout { Spacing = 10 };
        var quickDates = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 8,
        };
        AddDateChip(quickDates, 0, 0, "Сегодня");
        AddDateChip(quickDates, 1, 1, "Завтра");
        dateStack.Add(quickDates);

        _datePicker = new DatePicker
        {
            Format = "dd.MM.yyyy",
            Date = _date.ToDateTime(TimeOnly.MinValue),
            MinimumDate = _today.ToDateTime(TimeOnly.MinValue),
            TextColor = Theme.Text,
            BackgroundColor = Colors.Transparent,
            FontFamily = Theme.FontRegular,
            FontSize = 14,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center,
        };
        _datePicker.DateSelected += OnDatePicked;
        var dateRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10,
        };
        dateRow.Add(UiKit.Icon(Icons.Calendar, 19, Theme.Muted), 0, 0);
        dateRow.Add(UiKit.Lbl("Другая дата", 14, Theme.TextSoft), 1, 0);
        dateRow.Add(_datePicker, 2, 0);
        dateStack.Add(UiKit.Box(14, Theme.Surface, dateRow, Theme.Border, 1, new Thickness(14, 6, 8, 6)));
        form.Add(Field("ДАТА", dateStack));

        // напоминание
        var reminderStack = new VerticalStackLayout { Spacing = 10 };
        var bell = UiKit.Icon(Icons.Bell, 20, Theme.Muted);
        _reminderSwitch = new Switch
        {
            IsToggled = _reminderOn,
            OnColor = Theme.Accent,
            ThumbColor = Colors.White,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.End,
        };
        _reminderSwitch.Toggled += OnReminderToggled;
        var reminderRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12,
        };
        reminderRow.Add(bell, 0, 0);
        var reminderTexts = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
        reminderTexts.Add(UiKit.Lbl("Напомнить", 15, Theme.Text));
        reminderTexts.Add(UiKit.Lbl("Пришлём уведомление в выбранное время", 12, Theme.Muted));
        reminderRow.Add(reminderTexts, 1, 0);
        reminderRow.Add(_reminderSwitch, 2, 0);
        reminderStack.Add(UiKit.Box(14, Theme.Surface, reminderRow, Theme.Border, 1, new Thickness(14, 8, 10, 8)));

        _timePicker = new TimePicker
        {
            Format = "HH:mm",
            Time = _reminderTime,
            TextColor = Theme.Text,
            BackgroundColor = Colors.Transparent,
            FontFamily = Theme.FontRegular,
            FontSize = 15,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center,
        };
        _timePicker.PropertyChanged += OnTimeChanged;
        var timeRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10,
        };
        timeRow.Add(UiKit.Icon(Icons.Clock, 19, Theme.Muted), 0, 0);
        timeRow.Add(UiKit.Lbl("Время", 14, Theme.TextSoft), 1, 0);
        timeRow.Add(_timePicker, 2, 0);
        _reminderDetailsBox = UiKit.Box(14, Theme.Surface, timeRow, Theme.Border, 1, new Thickness(14, 6, 8, 6));
        reminderStack.Add(_reminderDetailsBox);

        _reminderHint = UiKit.Lbl(string.Empty, 12.5, Theme.Muted);
        _reminderHint.Margin = new Thickness(4, 0, 4, 0);
        reminderStack.Add(_reminderHint);
        form.Add(Field("НАПОМИНАНИЕ", reminderStack));

        // подробности
        _detailsEditor = UiKit.MultiInput("Заметки к делу: ссылки, детали, шаги…", 14.5);
        _detailsEditor.Text = task?.Details ?? string.Empty;
        _detailsEditor.HeightRequest = 96;
        form.Add(Field("ПОДРОБНОСТИ", UiKit.Box(14, Theme.Surface, new ContentView { Content = _detailsEditor, Padding = new Thickness(12, 6) }, Theme.Border, 1)));

        // информация о переносах
        if (task is not null)
        {
            var meta = $"Создано {Fmt.FullDateTime(task.CreatedAt)}";
            if (task.RolloverCount > 0)
            {
                var times = Fmt.Plural(task.RolloverCount, "раз", "раза", "раз");
                meta += $" · перенесено {task.RolloverCount} {times}, впервые с {Fmt.LongDate(task.OriginalDate)}";
            }
            form.Add(UiKit.Lbl(meta, 12, Theme.Faint));
        }

        _errorLabel = UiKit.Lbl(string.Empty, 13, Theme.Danger, semibold: true);
        _errorLabel.IsVisible = false;
        _errorLabel.Margin = new Thickness(4, 0, 4, 0);

        // ---------------- нижняя панель ----------------
        var saveLabel = UiKit.Lbl(task is null ? "Добавить дело" : "Сохранить", 16, Colors.White, semibold: true, wrap: false, align: TextAlignment.Center);
        var saveButton = UiKit.Box(16, Theme.Accent, saveLabel, padding: new Thickness(16, 15));
        SemanticProperties.SetDescription(saveButton, "Сохранить дело");
        UiKit.Tap(saveButton, () => _ = SaveAsync());

        var bottom = new VerticalStackLayout { Spacing = 6, Padding = new Thickness(20, 10, 20, 16) };
        bottom.Add(_errorLabel);
        bottom.Add(saveButton);
        if (task is not null)
        {
            var deleteRow = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, Padding = new Thickness(0, 8, 0, 0) };
            deleteRow.Add(UiKit.Icon(Icons.Trash, 17, Theme.Danger));
            deleteRow.Add(UiKit.Lbl("Удалить дело", 14, Theme.Danger, semibold: true, wrap: false));
            var deleteBtn = new ContentView { Content = deleteRow };
            UiKit.Tap(deleteBtn, () => _ = DeleteAsync());
            bottom.Add(deleteBtn);
        }

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto),
            },
        };
        root.Add(topBar, 0, 0);
        root.Add(new ScrollView { Content = form }, 0, 1);
        root.Add(bottom, 0, 2);
        Content = root;

        UpdatePriorityChips();
        UpdateDateUi();
        UpdateReminderUi();
    }

    private static View Field(string label, View control)
    {
        var stack = new VerticalStackLayout { Spacing = 7 };
        stack.Add(UiKit.Lbl(label, 12, Theme.Muted, semibold: true).WithMargin(new Thickness(2, 0, 0, 0)));
        stack.Add(control);
        return stack;
    }

    private static TimeSpan NextHalfHour(DateTime now)
    {
        // Ближайшее получасовое время не раньше чем через 30 минут; глубокой ночью — 09:00.
        var t = now.AddMinutes(30);
        if (t.Date != now.Date) return new TimeSpan(9, 0, 0);
        var total = t.Hour * 60 + t.Minute;
        var rounded = ((total + 29) / 30) * 30;
        return rounded >= 24 * 60 ? new TimeSpan(9, 0, 0) : TimeSpan.FromMinutes(rounded);
    }

    private void AddPriorityChip(Grid grid, int column, TaskPriority priority, string text, Color accent, Color soft)
    {
        var icon = UiKit.Icon(Icons.Flag, 15, Theme.Muted);
        var label = UiKit.Lbl(text, 13, Theme.TextSoft, semibold: true, wrap: false);
        var row = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        row.Add(icon);
        row.Add(label);
        var chip = UiKit.Box(14, Theme.Surface, row, Theme.Border, 1, new Thickness(8, 12));
        SemanticProperties.SetDescription(chip, "Важность: " + text);
        UiKit.Tap(chip, () =>
        {
            _priority = priority;
            UpdatePriorityChips();
            HideError();
        });
        grid.Add(chip, column, 0);
        _priorityChips.Add((priority, chip, label, icon));
    }

    private void UpdatePriorityChips()
    {
        var (low, normal, high) = (Theme.Low, Theme.Accent, Theme.High);
        var (lowSoft, normalSoft, highSoft) = (Theme.LowSoft, Theme.AccentSoft, Theme.HighSoft);
        var (lowBorder, normalBorder, highBorder) = (Theme.LowBorder, Theme.AccentBorder, Theme.HighBorder);

        foreach (var (priority, chip, text, icon) in _priorityChips)
        {
            var selected = priority == _priority;
            var (accent, soft, border) = priority switch
            {
                TaskPriority.Low => (low, lowSoft, lowBorder),
                TaskPriority.High => (high, highSoft, highBorder),
                _ => (normal, normalSoft, normalBorder),
            };
            chip.BackgroundColor = selected ? soft : Theme.Surface;
            chip.Stroke = new SolidColorBrush(selected ? border : Theme.Border);
            chip.StrokeThickness = selected ? 1.5 : 1;
            text.TextColor = selected ? Theme.Text : Theme.Muted;
            icon.Fill = new SolidColorBrush(selected ? accent : Theme.Faint);
        }
    }

    private void AddDateChip(Grid grid, int column, int kind, string text)
    {
        var label = UiKit.Lbl(text, 13.5, Theme.TextSoft, semibold: true, wrap: false, align: TextAlignment.Center);
        var chip = UiKit.Box(14, Theme.Surface, label, Theme.Border, 1, new Thickness(8, 11));
        SemanticProperties.SetDescription(chip, "Дата: " + text);
        UiKit.Tap(chip, () =>
        {
            _date = kind == 0 ? _today : _today.AddDays(1);
            SyncDatePicker();
            UpdateDateUi();
            UpdateReminderUi();
        });
        grid.Add(chip, column, 0);
        _dateChips.Add((kind, chip, label));
    }

    private void UpdateDateUi()
    {
        foreach (var (kind, chip, label) in _dateChips)
        {
            var selected = _date == (kind == 0 ? _today : _today.AddDays(1));
            chip.BackgroundColor = selected ? Theme.AccentSoft : Theme.Surface;
            chip.Stroke = new SolidColorBrush(selected ? Theme.AccentBorder : Theme.Border);
            chip.StrokeThickness = selected ? 1.5 : 1;
            label.TextColor = selected ? Theme.Text : Theme.Muted;
        }
    }

    private void SyncDatePicker()
    {
        _suppressEvents = true;
        try
        {
            _datePicker.Date = _date.ToDateTime(TimeOnly.MinValue);
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void OnDatePicked(object? sender, DateChangedEventArgs e)
    {
        if (_suppressEvents) return;
        var picked = e.NewDate is DateTime dt ? DateOnly.FromDateTime(dt) : _today;
        if (picked < _today)
        {
            picked = _today;
            SyncDatePicker();
        }
        if (_date == picked) return;
        _date = picked;
        UpdateDateUi();
        UpdateReminderUi();
        HideError();
    }

    private void OnReminderToggled(object? sender, ToggledEventArgs e)
    {
        _reminderOn = e.Value;
        UpdateReminderUi();
        HideError();
    }

    private void OnTimeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TimePicker.Time)) return;
        var t = _timePicker.Time;
        if (t is TimeSpan ts && ts != _reminderTime)
        {
            _reminderTime = ts;
            UpdateReminderUi();
            HideError();
        }
    }

    private void UpdateReminderUi()
    {
        _reminderDetailsBox.IsVisible = _reminderOn;
        _reminderHint.IsVisible = _reminderOn;
        if (!_reminderOn)
        {
            _reminderHint.Text = string.Empty;
            return;
        }

        var now = DateTime.Now;
        var when = _date.ToDateTime(TimeOnly.FromTimeSpan(new TimeSpan(_reminderTime.Hours, _reminderTime.Minutes, 0)));
        if (when <= now)
        {
            _reminderHint.Text = "Это время уже прошло. Выберите время позже или перенесите дело на завтра.";
            _reminderHint.TextColor = Theme.Danger;
        }
        else
        {
            _reminderHint.Text = _date == _today
                ? $"Напомним сегодня в {Fmt.Time(_reminderTime)}"
                : $"Напомним {Fmt.MonthDay(_date, _today)} в {Fmt.Time(_reminderTime)}";
            _reminderHint.TextColor = Theme.Muted;
        }
    }

    private void ShowError(string text)
    {
        _errorLabel.Text = text;
        _errorLabel.IsVisible = true;
    }

    private void HideError()
    {
        _errorLabel.IsVisible = false;
        _errorLabel.Text = string.Empty;
    }

    private async Task SaveAsync()
    {
        var title = (_titleEntry.Text ?? string.Empty).Trim();
        if (title.Length == 0)
        {
            ShowError("Введите название дела.");
            _titleEntry.Focus();
            return;
        }

        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var planned = _date < today ? today : _date;
        if (_reminderOn)
        {
            var when = planned.ToDateTime(TimeOnly.FromTimeSpan(_reminderTime));
            if (when <= now)
            {
                ShowError("Время напоминания уже прошло. Выберите время позже или перенесите дело на завтра.");
                return;
            }
            await _reminders.EnsurePermissionAsync();
        }

        var task = _existing?.Clone() ?? new TaskItem();
        task.Title = title;
        task.Details = (_detailsEditor.Text ?? string.Empty).Trim();
        task.Priority = _priority;
        task.PlannedDate = planned;
        if (_existing is null) task.OriginalDate = planned;
        task.ReminderTime = _reminderOn ? new TimeSpan(_reminderTime.Hours, _reminderTime.Minutes, 0) : null;

        var saved = _store.SaveTask(task, now);
        _reminders.Refresh(saved);
        _onChanged();
        await Navigation.PopModalAsync(animated: true);
    }

    private async Task DeleteAsync()
    {
        if (_existing is null) return;
        var confirmed = await DisplayAlertAsync("Удалить дело?", "Дело будет удалено без возможности восстановления.", "Удалить", "Отмена");
        if (!confirmed) return;

        _reminders.Cancel(_existing.Id);
        _store.DeleteTask(_existing.Id);
        _onChanged();
        await Navigation.PopModalAsync(animated: true);
    }

    private async Task CloseAsync()
    {
        await Navigation.PopModalAsync(animated: true);
    }
}

internal static class MarginExtensions
{
    public static T WithMargin<T>(this T view, Thickness margin) where T : View
    {
        view.Margin = margin;
        return view;
    }
}
