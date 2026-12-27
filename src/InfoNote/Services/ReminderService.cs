using InfoNote.Core.Models;
using InfoNote.Core.Services;

namespace InfoNote.Services;

/// <summary>
/// Связывает данные о делах с системными напоминаниями и следит за наступившими напоминаниями,
/// пока приложение открыто (раз в 10 секунд).
/// </summary>
public sealed class ReminderService
{
    private readonly InfoNoteStore _store;
    private readonly IReminderPlatform _platform;
    private IDispatcherTimer? _timer;
    private bool _pumpBusy;
    private bool _foreground;

    public ReminderService(InfoNoteStore store, IReminderPlatform platform)
    {
        _store = store;
        _platform = platform;
    }

    public IReminderPlatform Platform => _platform;

    /// <summary>Событие: пора показать напоминание. Обработчик показывает диалог и решает, что делать с делом.</summary>
    public event Func<TaskItem, Task>? ReminderDue;

    /// <summary>Запускает периодическую проверку напоминаний (вызывается при показе главного экрана).</summary>
    public void Start()
    {
        _foreground = true;
        if (_timer is null)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null) return;
            _timer = dispatcher.CreateTimer();
            _timer.Interval = TimeSpan.FromSeconds(10);
            _timer.IsRepeating = true;
            _timer.Tick += OnTick;
        }
        _timer.Start();
        _ = PumpAsync();
    }

    /// <summary>
    /// Приложение ушло в фон (Android): встроенные диалоги больше не показываем —
    /// напоминания в фоне доставляет системное уведомление.
    /// </summary>
    public void Stop()
    {
        _foreground = false;
        _timer?.Stop();
    }

    /// <summary>Перепланировать напоминание одного дела (после сохранения, выполнения, откладывания).</summary>
    public void Refresh(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);
        _platform.Cancel(task.Id);
        var next = ReminderMath.NextFutureReminderAt(task, DateTime.Now);
        if (next is DateTime when) _platform.Schedule(task, when);
    }

    public void Cancel(string taskId) => _platform.Cancel(taskId);

    /// <summary>Заново разложить все будущие напоминания (после запуска, смены дня, импорта).</summary>
    public void RescheduleAll()
    {
        var now = DateTime.Now;
        foreach (var task in _store.Tasks.ToList())
        {
            _platform.Cancel(task.Id);
            var next = ReminderMath.NextFutureReminderAt(task, now);
            if (next is DateTime when) _platform.Schedule(task, when);
        }
    }

    public Task<bool> EnsurePermissionAsync() => _platform.EnsurePermissionAsync();

    private async void OnTick(object? sender, EventArgs e)
    {
        try
        {
            await PumpAsync();
        }
        catch
        {
            // Фоновый таймер не должен ронять приложение.
        }
    }

    /// <summary>Проверяет наступившие напоминания и последовательно показывает их.</summary>
    public async Task PumpAsync()
    {
        if (!_foreground || _pumpBusy) return;
        _pumpBusy = true;
        try
        {
            var now = DateTime.Now;
            var dueIds = _store.Tasks.Where(t => ReminderMath.IsReminderDue(t, now)).Select(t => t.Id).ToList();
            foreach (var id in dueIds)
            {
                var task = _store.MarkReminderFired(id, DateTime.Now);
                if (task is null) continue;
                Refresh(task);

                var handlers = ReminderDue;
                if (handlers is null) continue;
                foreach (var handler in handlers.GetInvocationList().Cast<Func<TaskItem, Task>>())
                {
                    try
                    {
                        await handler(task);
                    }
                    catch
                    {
                        // Ошибка одного обработчика не должна мешать остальным.
                    }
                }
            }
        }
        finally
        {
            _pumpBusy = false;
        }
    }
}
