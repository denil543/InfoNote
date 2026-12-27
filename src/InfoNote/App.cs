using InfoNote.Services;
using InfoNote.Views;

namespace InfoNote;

public sealed class App : Application
{
    private readonly MainPage _mainPage;
    private readonly ReminderService _reminders;

    public App(MainPage mainPage, ReminderService reminders)
    {
        _mainPage = mainPage;
        _reminders = reminders;
        UserAppTheme = AppTheme.Dark;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_mainPage) { Title = "InfoNote" };

#if WINDOWS
        // На ПК окно по умолчанию компактное, как на телефоне; его можно растянуть.
        window.Width = 480;
        window.Height = 860;
        window.MinimumWidth = 400;
        window.MinimumHeight = 560;
        try
        {
            var display = DeviceDisplay.Current.MainDisplayInfo;
            var width = display.Width / display.Density;
            var height = display.Height / display.Density;
            window.X = Math.Max(0, (width - 480) / 2);
            window.Y = Math.Max(0, (height - 860) / 2);
        }
        catch
        {
            // Если не удалось получить размер экрана — окно откроется по центру по умолчанию.
        }
#endif

        window.Resumed += (_, _) => _mainPage.OnAppResumed();
        window.Activated += (_, _) => _mainPage.OnAppResumed();
#if ANDROID
        // В фоне напоминания показывает системное уведомление (AlarmManager), а не диалог приложения.
        window.Stopped += (_, _) => _reminders.Stop();
#endif
        return window;
    }
}
