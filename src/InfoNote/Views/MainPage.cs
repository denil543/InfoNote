using Path = Microsoft.Maui.Controls.Shapes.Path;
using InfoNote.Core.Models;
using InfoNote.Core.Services;
using InfoNote.Services;
using InfoNote.Ui;
using Microsoft.Maui.Controls.Shapes;

namespace InfoNote.Views;

/// <summary>Корневая страница: три вкладки и нижняя навигация.</summary>
public sealed class MainPage : ContentPage
{
    private sealed record NavItem(int Index, Border Container, Path Icon, Label Label);

    private readonly InfoNoteStore _store;
    private readonly ReminderService _reminders;
    private readonly TasksView _tasksView;
    private readonly NotesView _notesView;
    private readonly SettingsView _settingsView;
    private readonly Grid _host = new() { BackgroundColor = Theme.Bg };
    private readonly List<NavItem> _navItems = new();

    private View? _activeView;
    private int _activeTab = -1;
    private DateOnly _currentDay;
    private IDispatcherTimer? _dayTimer;

    public MainPage(InfoNoteStore store, ReminderService reminders)
    {
        _store = store;
        _reminders = reminders;
        _currentDay = DateOnly.FromDateTime(DateTime.Now);

        Title = "InfoNote";
        BackgroundColor = Theme.Bg;

        _tasksView = new TasksView(store, reminders);
        _notesView = new NotesView(store);
        _settingsView = new SettingsView(store, reminders, OnDataChangedExternally);
        _reminders.ReminderDue += HandleReminderAsync;

        var root = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) },
            BackgroundColor = Theme.Bg,
        };
        root.Add(_host, 0, 0);
        root.Add(BuildNavBar(), 0, 1);
        Content = root;

        SelectTab(0);
    }

    private View BuildNavBar()
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
            },
            ColumnSpacing = 6,
            Padding = new Thickness(12, 8, 12, 8),
        };

        var items = new[] { (Icons.Tasks, "Дела"), (Icons.Notes, "Заметки"), (Icons.Settings, "Настройки") };
        for (var i = 0; i < items.Length; i++)
        {
            var index = i;
            var icon = UiKit.Icon(items[i].Item1, 24, Theme.Muted);
            var label = UiKit.Lbl(items[i].Item2, 11.5, Theme.Muted, semibold: true, wrap: false, align: TextAlignment.Center);
            var stack = new VerticalStackLayout
            {
                Spacing = 3,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Children = { icon, label },
            };
            var container = new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = 16 },
                StrokeThickness = 0,
                BackgroundColor = Colors.Transparent,
                Padding = new Thickness(6, 8),
                Content = stack,
            };
            SemanticProperties.SetDescription(container, items[i].Item2);
            UiKit.Tap(container, () => SelectTab(index));
            grid.Add(container, i, 0);
            _navItems.Add(new NavItem(index, container, icon, label));
        }

        return new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = new SolidColorBrush(Theme.Border),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(22, 22, 0, 0) },
            Padding = 0,
            Content = grid,
        };
    }

    private void SelectTab(int index)
    {
        if (_activeTab == index) return;
        _activeTab = index;

        var view = index switch
        {
            0 => (View)_tasksView,
            1 => _notesView,
            _ => _settingsView,
        };
        if (!ReferenceEquals(_activeView, view))
        {
            if (_activeView is not null) _host.Children.Remove(_activeView);
            _activeView = view;
            _host.Children.Add(view);
        }

        foreach (var item in _navItems)
        {
            var active = item.Index == index;
            item.Icon.Fill = new SolidColorBrush(active ? Theme.Accent : Theme.Muted);
            item.Label.TextColor = active ? Theme.Text : Theme.Muted;
            item.Container.BackgroundColor = active ? Theme.AccentSoft : Colors.Transparent;
        }

        if (index == 0) _tasksView.OnActivated();
        else if (index == 1) _notesView.OnActivated();
        else _settingsView.OnActivated();
    }

    private void RefreshActive()
    {
        if (_activeTab == 0) _tasksView.Refresh();
        else if (_activeTab == 1) _notesView.Refresh();
        else if (_activeTab == 2) _settingsView.Refresh();
    }

    private void RefreshAll()
    {
        _tasksView.Refresh();
        _notesView.Refresh();
        _settingsView.Refresh();
    }

    private void OnDataChangedExternally()
    {
        // Импорт или очистка выполненных: перечитать данные и перепланировать напоминания.
        _reminders.RescheduleAll();
        RefreshAll();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        StartDayTimer();
        _reminders.Start();
        CheckDayRollover();
        RefreshActive();
    }

    /// <summary>Вызывается при возвращении к приложению (разблокировка телефона, переключение окна).</summary>
    public void OnAppResumed()
    {
        Dispatcher.Dispatch(() =>
        {
#if ANDROID
            // Фоновое напоминание могло сработать в приёмнике и обновить файл данных —
            // перечитываем его, чтобы не показать напоминание повторно и увидеть свежие изменения.
            _store.Load();
#endif
            _reminders.Start();
            CheckDayRollover();
            RefreshAll();
            _ = _reminders.PumpAsync();
        });
    }

    private void StartDayTimer()
    {
        if (_dayTimer is null)
        {
            _dayTimer = Dispatcher.CreateTimer();
            _dayTimer.Interval = TimeSpan.FromSeconds(20);
            _dayTimer.IsRepeating = true;
            _dayTimer.Tick += (_, _) => CheckDayRollover();
        }
        _dayTimer.Start();
    }

    private void CheckDayRollover()
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        if (today == _currentDay) return;
        _currentDay = today;

        _store.RolloverOverdue(today, now);
        _reminders.RescheduleAll();
        RefreshAll();
    }

    /// <summary>Показывает напоминание и предлагает отметить дело выполненным или отложить.</summary>
    private async Task HandleReminderAsync(TaskItem task)
    {
        var message = string.IsNullOrWhiteSpace(task.Details) ? task.Title : $"{task.Title}\n\n{task.Details}";
        var markDone = await DisplayAlertAsync("Напоминание", message, "Готово", "Напомнить через 10 мин");
        var now = DateTime.Now;

        if (markDone)
        {
            var updated = _store.SetDone(task.Id, true, now);
            if (updated is not null) _reminders.Refresh(updated);
        }
        else
        {
            var snoozed = _store.SnoozeReminder(task.Id, now, 10);
            if (snoozed is not null) _reminders.Refresh(snoozed);
        }
        RefreshAll();
    }
}
