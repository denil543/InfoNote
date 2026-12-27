using InfoNote.Core.Services;
using InfoNote.Services;
using InfoNote.Views;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Handlers;

namespace InfoNote;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // ---------- данные ----------
        builder.Services.AddSingleton(_ =>
        {
            var path = Path.Combine(FileSystem.AppDataDirectory, InfoNoteStore.DefaultFileName);
            var store = new InfoNoteStore(path);
            store.Load();
            var now = DateTime.Now;
            store.RolloverOverdue(DateOnly.FromDateTime(now), now);
            return store;
        });

        // ---------- напоминания ----------
#if ANDROID
        builder.Services.AddSingleton<IReminderPlatform, AndroidReminderPlatform>();
#else
        builder.Services.AddSingleton<IReminderPlatform, WindowsReminderPlatform>();
#endif
        builder.Services.AddSingleton<ReminderService>();

        // ---------- страницы ----------
        builder.Services.AddSingleton<MainPage>();
        builder.Services.AddSingleton<App>();

        ConfigureInputAppearance();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }

    /// <summary>Делает поля ввода прозрачными и без рамки — рамку рисует наш собственный контейнер.</summary>
    private static void ConfigureInputAppearance()
    {
        EntryHandler.Mapper.AppendToMapping("InfoNoteBorderless", (handler, _) => ApplyBorderless(handler.PlatformView));
        EditorHandler.Mapper.AppendToMapping("InfoNoteBorderless", (handler, _) => ApplyBorderless(handler.PlatformView));
    }

#if ANDROID
    private static void ApplyBorderless(Android.Views.View? view)
    {
        if (view is null) return;
        view.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
    }
#elif WINDOWS
    private static void ApplyBorderless(Microsoft.UI.Xaml.Controls.TextBox? textBox)
    {
        if (textBox is null) return;
        var transparent = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
        textBox.Padding = new Microsoft.UI.Xaml.Thickness(0);
        textBox.MinHeight = 0;
        textBox.FocusVisualPrimaryThickness = new Microsoft.UI.Xaml.Thickness(0);
        textBox.FocusVisualSecondaryThickness = new Microsoft.UI.Xaml.Thickness(0);
        textBox.Resources["TextControlBackground"] = transparent;
        textBox.Resources["TextControlBackgroundPointerOver"] = transparent;
        textBox.Resources["TextControlBackgroundFocused"] = transparent;
        textBox.Resources["TextControlBackgroundDisabled"] = transparent;
        textBox.Resources["TextControlBorderBrush"] = transparent;
        textBox.Resources["TextControlBorderBrushPointerOver"] = transparent;
        textBox.Resources["TextControlBorderBrushFocused"] = transparent;
        textBox.Resources["TextControlBorderBrushDisabled"] = transparent;
        textBox.Resources["TextControlBorderThemeThickness"] = new Microsoft.UI.Xaml.Thickness(0);
        textBox.Resources["TextControlBorderThemeThicknessFocused"] = new Microsoft.UI.Xaml.Thickness(0);
    }
#else
    private static void ApplyBorderless(object? view)
    {
    }
#endif
}
