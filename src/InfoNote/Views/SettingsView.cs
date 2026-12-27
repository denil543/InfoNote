using System.Text;
using InfoNote.Core.Services;
using InfoNote.Services;
using InfoNote.Ui;

namespace InfoNote.Views;

/// <summary>Экран «Настройки»: напоминания, резервная копия, очистка, информация о приложении.</summary>
public sealed class SettingsView : ContentView
{
    private readonly InfoNoteStore _store;
    private readonly ReminderService _reminders;
    private readonly Action _onDataChanged;
    private readonly Label _statusLabel;
    private readonly Border _permissionButton;
    private readonly Label _permissionButtonLabel;
    private readonly Label _statsLabel;

    public SettingsView(InfoNoteStore store, ReminderService reminders, Action onDataChanged)
    {
        _store = store;
        _reminders = reminders;
        _onDataChanged = onDataChanged;

        var content = new VerticalStackLayout { Padding = new Thickness(20, 16, 20, 28), Spacing = 14 };

        var titles = new VerticalStackLayout { Spacing = 3 };
        titles.Add(UiKit.Lbl("Настройки", 32, Theme.Text, semibold: true, wrap: false));
        titles.Add(UiKit.Lbl("InfoNote 1.0 · дела и заметки", 13.5, Theme.Muted));
        content.Add(titles);

        // ---------------- напоминания ----------------
        var platform = _reminders.Platform;
        content.Add(SectionTitle("НАПОМИНАНИЯ"));

        var remStack = new VerticalStackLayout { Spacing = 12 };
        var remHeader = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 12,
        };
        remHeader.Add(IconTile(Icons.Bell, Theme.Accent, Theme.AccentSoft), 0, 0);
        var remTexts = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        remTexts.Add(UiKit.Lbl("Уведомления", 15.5, Theme.Text, semibold: true));
        _statusLabel = UiKit.Lbl(string.Empty, 12.5, Theme.Muted);
        remTexts.Add(_statusLabel);
        remHeader.Add(remTexts, 1, 0);
        remStack.Add(remHeader);

        _permissionButtonLabel = UiKit.Lbl("Разрешить уведомления", 14, Theme.Accent, semibold: true, wrap: false, align: TextAlignment.Center);
        _permissionButton = UiKit.Box(13, Theme.AccentSoft, _permissionButtonLabel, Theme.AccentBorder, 1, new Thickness(14, 11));
        UiKit.Tap(_permissionButton, () => _ = RequestPermissionAsync());
        remStack.Add(_permissionButton);
        content.Add(Card(remStack));

        // ---------------- данные ----------------
        content.Add(SectionTitle("ДАННЫЕ"));
        var dataStack = new VerticalStackLayout { Spacing = 0 };
        _statsLabel = UiKit.Lbl(string.Empty, 12.5, Theme.Faint);
        _statsLabel.Margin = new Thickness(2, 0, 2, 8);
        dataStack.Add(_statsLabel);

        dataStack.Add(Row(Icons.Export, Theme.Accent, Theme.AccentSoft, "Экспорт резервной копии",
            "Сохранить дела и заметки в JSON-файл", () => _ = ExportAsync()));
        dataStack.Add(DividerRow());
        dataStack.Add(Row(Icons.Import, Theme.Success, Theme.SuccessSoft, "Импорт из копии",
            "Добавить записи из JSON-файла, не удаляя текущие", () => _ = ImportAsync()));
        dataStack.Add(DividerRow());
        dataStack.Add(Row(Icons.Clean, Theme.Warn, Theme.WarnSoft, "Очистить выполненные",
            "Убрать все выполненные дела из списка", () => _ = ClearCompletedAsync()));
        content.Add(Card(dataStack));

        // ---------------- о приложении ----------------
        content.Add(SectionTitle("О ПРИЛОЖЕНИИ"));
        var about = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 12,
        };
        var logo = UiKit.Box(18, Theme.Accent, UiKit.Icon(Icons.Tasks, 26, Colors.White), padding: new Thickness(11));
        logo.VerticalOptions = LayoutOptions.Start;
        about.Add(logo, 0, 0);
        var aboutTexts = new VerticalStackLayout { Spacing = 4 };
        aboutTexts.Add(UiKit.Lbl("InfoNote", 16.5, Theme.Text, semibold: true));
        aboutTexts.Add(UiKit.Lbl("Дела с напоминаниями и заметки. Работает офлайн: данные хранятся только на этом устройстве в файле infonote.json.", 12.5, Theme.Muted));
        aboutTexts.Add(UiKit.Lbl("Версия 1.0 · .NET MAUI · Windows и Android", 12, Theme.Faint));
        about.Add(aboutTexts, 1, 0);
        content.Add(Card(about));

        content.Add(UiKit.Lbl("Незавершённые дела автоматически переносятся на следующий день, пока вы их не выполните.",
            12, Theme.Faint, align: TextAlignment.Center).WithMargin(new Thickness(8, 2, 8, 0)));

        Content = new ScrollView { Content = content };
        Refresh();
    }

    public void OnActivated() => Refresh();

    public void Refresh()
    {
        var platform = _reminders.Platform;
        _statusLabel.Text = platform.StatusText;
        _statusLabel.TextColor = platform.HasPermission ? Theme.Muted : Theme.Danger;

        var actionTitle = platform.ActionTitle;
        _permissionButton.IsVisible = actionTitle is not null;
        if (actionTitle is not null) _permissionButtonLabel.Text = actionTitle;

        var tasks = _store.Tasks;
        var notes = _store.Notes;
        _statsLabel.Text = $"Дел: {tasks.Count} (выполнено {tasks.Count(t => t.IsDone)}) · заметок: {notes.Count}";
    }

    private static Page? HostPage => Application.Current?.Windows.Count > 0 ? Application.Current.Windows[0].Page : null;
    private static Task<bool> AlertAsync(string title, string message, string accept, string cancel) => HostPage!.DisplayAlertAsync(title, message, accept, cancel);
    private static Task AlertAsync(string title, string message, string cancel) => HostPage!.DisplayAlertAsync(title, message, cancel);

    private static Label SectionTitle(string text)
    {
        var lbl = UiKit.Lbl(text, 12, Theme.Muted, semibold: true);
        lbl.Margin = new Thickness(2, 6, 0, 0);
        return lbl;
    }

    private static Border Card(View content) =>
        UiKit.Box(18, Theme.Surface, content, Theme.Border, 1, new Thickness(16, 14));

    private static Border IconTile(string icon, Color fg, Color bg, double iconSize = 20)
    {
        var tile = UiKit.Box(12, bg, UiKit.Icon(icon, iconSize, fg));
        tile.WidthRequest = 42;
        tile.HeightRequest = 42;
        tile.VerticalOptions = LayoutOptions.Start;
        return tile;
    }

    private static BoxView DividerRow()
    {
        var d = UiKit.Divider();
        d.Margin = new Thickness(52, 0, 0, 0);
        return d;
    }

    private View Row(string icon, Color fg, Color bg, string title, string subtitle, Action onTap)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
            },
            ColumnSpacing = 12,
            Padding = new Thickness(0, 10),
        };
        grid.Add(IconTile(icon, fg, bg), 0, 0);
        var texts = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        texts.Add(UiKit.Lbl(title, 15, Theme.Text, semibold: true));
        texts.Add(UiKit.Lbl(subtitle, 12.5, Theme.Muted));
        grid.Add(texts, 1, 0);
        grid.Add(UiKit.Lbl("›", 22, Theme.Faint, wrap: false), 2, 0);
        var host = new ContentView { Content = grid };
        UiKit.Tap(host, onTap);
        return host;
    }

    private async Task RequestPermissionAsync()
    {
        var before = _reminders.Platform.HasPermission;
        var granted = await _reminders.EnsurePermissionAsync();
        _reminders.RescheduleAll();
        Refresh();
        if (granted)
        {
            await AlertAsync("Уведомления разрешены", "Напоминания будут приходить, даже когда приложение закрыто.", "ОК");
        }
        else if (!before)
        {
            await AlertAsync("Уведомления запрещены",
                "Разрешите уведомления для InfoNote в настройках телефона — без этого напоминания не будут показаны.", "ОК");
        }
    }

    private async Task ExportAsync()
    {
        var name = $"infonote-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.json";
        try
        {
            var json = _store.ExportJson();
#if WINDOWS
            // На Windows сохраняем копию в «Документы» и показываем путь к файлу.
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(docs)) throw new InvalidOperationException("Не удалось определить папку «Документы».");
            var path = Path.Combine(docs, name);
            await File.WriteAllTextAsync(path, json, new UTF8Encoding(false));
            await AlertAsync("Резервная копия сохранена", $"Файл: {path}\n\nЕго можно перенести на телефон и импортировать там.", "ОК");
#else
            // На Android открываем системное меню «Поделиться» (Telegram, диск, почта и т.д.).
            var path = Path.Combine(FileSystem.CacheDirectory, name);
            await File.WriteAllTextAsync(path, json, new UTF8Encoding(false));
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Резервная копия InfoNote",
                File = new ShareFile(path, "application/json"),
            });
#endif
        }
        catch (Exception ex)
        {
            await AlertAsync("Не удалось сохранить копию", ex.Message, "ОК");
        }
    }

    private async Task ImportAsync()
    {
        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Выберите резервную копию InfoNote (JSON)",
            });
            if (result is null) return;

            string json;
            using (var stream = await result.OpenReadAsync())
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                json = await reader.ReadToEndAsync();
            }

            var confirmed = await AlertAsync("Импортировать данные?",
                "Записи из файла добавятся к текущим. Совпадающие обновятся, если в файле они новее. Текущие записи не удаляются.",
                "Импортировать", "Отмена");
            if (!confirmed) return;

            var (added, updated) = _store.MergeJson(json, DateTime.Now);
            _onDataChanged();
            Refresh();
            await AlertAsync("Импорт завершён", $"Добавлено: {added}\nОбновлено: {updated}", "ОК");
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            await AlertAsync("Не удалось импортировать", ex.Message, "ОК");
        }
        catch (Exception ex)
        {
            await AlertAsync("Не удалось открыть файл", ex.Message, "ОК");
        }
    }

    private async Task ClearCompletedAsync()
    {
        var done = _store.Tasks.Count(t => t.IsDone);
        if (done == 0)
        {
            await AlertAsync("Нечего очищать", "Выполненных дел пока нет.", "ОК");
            return;
        }

        var confirmed = await AlertAsync("Очистить выполненные?",
            $"Будет удалено выполненных дел: {done}. Это действие нельзя отменить.", "Очистить", "Отмена");
        if (!confirmed) return;

        var removed = _store.ClearCompleted();
        _onDataChanged();
        Refresh();
        await AlertAsync("Готово", $"Удалено дел: {removed}", "ОК");
    }
}
