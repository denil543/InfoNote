using Path = Microsoft.Maui.Controls.Shapes.Path;
using InfoNote.Core.Models;
using InfoNote.Core.Services;
using InfoNote.Ui;
using Microsoft.Maui.Controls.Shapes;

namespace InfoNote.Views;

/// <summary>Редактор заметки с автосохранением, закреплением и удалением.</summary>
public sealed class NoteEditorPage : ContentPage
{
    private readonly InfoNoteStore _store;
    private readonly Action _onChanged;
    private readonly Entry _titleEntry;
    private readonly Editor _bodyEditor;
    private readonly Label _metaLabel;
    private readonly Border _pinButton;
    private readonly Path _pinIcon;
    private readonly Border _deleteButton;
    private readonly Border _backButton;

    private Note _draft;
    private bool _persisted;
    private bool _suppressSave;
    private CancellationTokenSource? _debounce;

    public NoteEditorPage(InfoNoteStore store, Note? note, Action onChanged)
    {
        _store = store;
        _onChanged = onChanged;
        _persisted = note is not null;
        _draft = note?.Clone() ?? new Note();

        BackgroundColor = Theme.Bg;
        Title = "Заметка";

        // ---------------- верхняя панель ----------------
        _backButton = UiKit.RoundButton(Icons.ArrowLeft, 40, Theme.Surface2, Theme.TextSoft, () => _ = CloseAsync(), 20, 13, semantic: "Назад");
        _backButton.HorizontalOptions = LayoutOptions.Start;

        _pinIcon = UiKit.Icon(Icons.PinOutline, 20, Theme.Muted);
        _pinButton = UiKit.Box(13, Theme.Surface2, _pinIcon);
        _pinButton.WidthRequest = 40;
        _pinButton.HeightRequest = 40;
        _pinButton.VerticalOptions = LayoutOptions.Center;
        SemanticProperties.SetDescription(_pinButton, "Закрепить заметку");
        UiKit.Tap(_pinButton, TogglePin);

        _deleteButton = UiKit.Box(13, Theme.Surface2, UiKit.Icon(Icons.Trash, 19, Theme.Danger));
        _deleteButton.WidthRequest = 40;
        _deleteButton.HeightRequest = 40;
        _deleteButton.VerticalOptions = LayoutOptions.Center;
        SemanticProperties.SetDescription(_deleteButton, "Удалить заметку");
        UiKit.Tap(_deleteButton, () => _ = DeleteAsync());

        var topBar = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto),
            },
            ColumnSpacing = 8,
            Padding = new Thickness(14, 10, 14, 2),
        };
        topBar.Add(_backButton, 0, 0);
        topBar.Add(UiKit.Lbl("Заметка", 15.5, Theme.Muted, semibold: true, wrap: false, align: TextAlignment.Center), 1, 0);
        topBar.Add(_pinButton, 2, 0);
        topBar.Add(_deleteButton, 3, 0);

        // ---------------- заголовок и текст ----------------
        _titleEntry = new Entry
        {
            Placeholder = "Заголовок",
            PlaceholderColor = Theme.Faint,
            TextColor = Theme.Text,
            FontFamily = Theme.FontSemiBold,
            FontSize = 25,
            BackgroundColor = Colors.Transparent,
            Text = _draft.Title,
            ClearButtonVisibility = ClearButtonVisibility.Never,
            ReturnType = ReturnType.Next,
        };
        _titleEntry.TextChanged += OnTextChanged;

        _metaLabel = UiKit.Lbl(string.Empty, 12, Theme.Faint, maxLines: 1);
        _metaLabel.Margin = new Thickness(24, 0, 24, 4);

        _bodyEditor = UiKit.MultiInput("Текст заметки…", 15.5);
        _bodyEditor.Text = _draft.Text;
        _bodyEditor.TextChanged += OnTextChanged;
        _bodyEditor.VerticalOptions = LayoutOptions.Fill;
        _bodyEditor.Margin = new Thickness(0);
        var bodyHost = new ContentView { Content = _bodyEditor, Padding = new Thickness(20, 0, 20, 12) };

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star),
            },
        };
        root.Add(topBar, 0, 0);
        root.Add(new ContentView { Content = _titleEntry, Padding = new Thickness(20, 10, 20, 0) }, 0, 1);
        root.Add(_metaLabel, 0, 2);
        root.Add(bodyHost, 0, 3);
        Content = root;

        UpdatePinVisual();
        UpdateMeta();
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_suppressSave) return;
        ScheduleSave();
    }

    private void ScheduleSave()
    {
        _debounce?.Cancel();
        _debounce?.Dispose();
        var cts = new CancellationTokenSource();
        _debounce = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(600, cts.Token);
            }
            catch (TaskCanceledException)
            {
                return;
            }
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (!cts.IsCancellationRequested && !_suppressSave) SaveDraft();
            });
        });
    }

    private void SaveDraft()
    {
        if (_suppressSave) return;

        _draft.Title = _titleEntry.Text ?? string.Empty;
        _draft.Text = _bodyEditor.Text ?? string.Empty;
        if (_draft.IsEmpty)
        {
            UpdateMeta();
            return;
        }

        var wasPersisted = _persisted;
        var stored = _store.SaveNote(_draft, DateTime.Now);
        _draft = stored;
        _persisted = true;
        if (!wasPersisted) _onChanged();
        UpdateMeta();
    }

    private void FlushSave()
    {
        if (_suppressSave) return;
        _debounce?.Cancel();
        SaveDraft();
        if (_persisted) _onChanged();
    }

    private void UpdateMeta()
    {
        if (_persisted)
        {
            _metaLabel.Text = "Изменено " + Fmt.RelativeDateTime(_draft.UpdatedAt, DateTime.Now)
                              + (_draft.IsPinned ? " · закреплена" : string.Empty);
        }
        else
        {
            _metaLabel.Text = "Новая заметка · сохраняется автоматически";
        }
        // Кнопка удаления всегда занимает место (просто скрыта у новой заметки), чтобы кнопка закрепления не прыгала.
        _deleteButton.Opacity = _persisted ? 1 : 0;
        _deleteButton.InputTransparent = !_persisted;
    }

    private void UpdatePinVisual()
    {
        var pinned = _draft.IsPinned;
        _pinIcon.Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString(pinned ? Icons.Pin : Icons.PinOutline)!;
        _pinIcon.Fill = new SolidColorBrush(pinned ? Theme.Accent : Theme.Muted);
        _pinButton.BackgroundColor = pinned ? Theme.AccentSoft : Theme.Surface2;
        _pinButton.Stroke = pinned ? new SolidColorBrush(Theme.AccentBorder) : null;
        _pinButton.StrokeThickness = pinned ? 1 : 0;
        SemanticProperties.SetDescription(_pinButton, pinned ? "Открепить заметку" : "Закрепить заметку");
    }

    private void TogglePin()
    {
        FlushSave();
        if (!_persisted) return;
        var updated = _store.ToggleNotePin(_draft.Id);
        if (updated is not null) _draft = updated;
        UpdatePinVisual();
        UpdateMeta();
        _onChanged();
    }

    private async Task DeleteAsync()
    {
        if (!_persisted)
        {
            _suppressSave = true;
            await Navigation.PopModalAsync(animated: true);
            return;
        }

        var confirmed = await DisplayAlertAsync("Удалить заметку?", "Заметка будет удалена без возможности восстановления.", "Удалить", "Отмена");
        if (!confirmed) return;

        _suppressSave = true;
        _debounce?.Cancel();
        _store.DeleteNote(_draft.Id);
        _onChanged();
        await Navigation.PopModalAsync(animated: true);
    }

    private async Task CloseAsync()
    {
        FlushSave();
        await Navigation.PopModalAsync(animated: true);
    }

    protected override bool OnBackButtonPressed()
    {
        if (_suppressSave) return base.OnBackButtonPressed();
        _ = CloseAsync();
        return true;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (!_suppressSave) FlushSave();
    }
}
