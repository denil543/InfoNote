using Path = Microsoft.Maui.Controls.Shapes.Path;
using Microsoft.Maui.Controls.Shapes;

namespace InfoNote.Ui;

/// <summary>Небольшие фабрики часто используемых элементов интерфейса.</summary>
public static class UiKit
{
    public static Path Icon(string data, double size, Color color)
    {
        var geometry = (Geometry)new PathGeometryConverter().ConvertFromInvariantString(data)!;
        return new Path
        {
            Data = geometry,
            Fill = new SolidColorBrush(color),
            WidthRequest = size,
            HeightRequest = size,
            Aspect = Stretch.Uniform,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true,
        };
    }

    public static Border Box(int radius, Color bg, View? content = null, Color? stroke = null,
        double strokeThickness = 0, Thickness? padding = null)
    {
        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = radius },
            BackgroundColor = bg,
            Stroke = stroke is not null ? new SolidColorBrush(stroke) : null,
            StrokeThickness = strokeThickness,
            Padding = padding ?? 0,
            Content = content,
        };
    }

    public static Label Lbl(string text, double size = 14, Color? color = null, bool semibold = false,
        bool wrap = true, TextAlignment align = TextAlignment.Start, int maxLines = -1)
    {
        return new Label
        {
            Text = text,
            FontSize = size,
            TextColor = color ?? Theme.Text,
            FontFamily = semibold ? Theme.FontSemiBold : Theme.FontRegular,
            LineBreakMode = maxLines > 0 ? LineBreakMode.TailTruncation : LineBreakMode.WordWrap,
            MaxLines = maxLines > 0 ? maxLines : -1,
            HorizontalTextAlignment = align,
            VerticalTextAlignment = TextAlignment.Center,
        };
    }

    public static Border RoundButton(string iconData, double box, Color bg, Color iconColor, Action onTap,
        double iconSize = 22, int radius = 14, Color? stroke = null, double strokeThickness = 0, string? semantic = null)
    {
        var border = Box(radius, bg, Icon(iconData, iconSize, iconColor), stroke, strokeThickness);
        border.WidthRequest = box;
        border.HeightRequest = box;
        border.HorizontalOptions = LayoutOptions.End;
        border.VerticalOptions = LayoutOptions.Center;
        border.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(onTap) });
        if (semantic is not null) SemanticProperties.SetDescription(border, semantic);
        return border;
    }

    public static Border Pill(string text, Color fg, Color bg, string? iconData = null, double fontSize = 11.5)
    {
        var row = new HorizontalStackLayout { Spacing = 4, VerticalOptions = LayoutOptions.Center };
        if (iconData is not null)
        {
            row.Add(Icon(iconData, fontSize + 1, fg));
        }
        row.Add(Lbl(text, fontSize, fg, semibold: true, wrap: false));
        return Box(8, bg, row, padding: new Thickness(8, 3));
    }

    public static Entry Input(string placeholder, double fontSize = 15)
    {
        return new Entry
        {
            Placeholder = placeholder,
            PlaceholderColor = Theme.Faint,
            TextColor = Theme.Text,
            FontSize = fontSize,
            FontFamily = Theme.FontRegular,
            BackgroundColor = Colors.Transparent,
            ClearButtonVisibility = ClearButtonVisibility.Never,
            VerticalOptions = LayoutOptions.Center,
            ReturnType = ReturnType.Done,
        };
    }

    public static Editor MultiInput(string placeholder, double fontSize = 15)
    {
        return new Editor
        {
            Placeholder = placeholder,
            PlaceholderColor = Theme.Faint,
            TextColor = Theme.Text,
            FontSize = fontSize,
            FontFamily = Theme.FontRegular,
            BackgroundColor = Colors.Transparent,
            AutoSize = EditorAutoSizeOption.Disabled,
        };
    }

    public static void Tap(View view, Action onTap)
    {
        view.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(onTap) });
    }

    public static BoxView Divider() => new() { HeightRequest = 1, Color = Theme.BorderSoft, VerticalOptions = LayoutOptions.Center };

    public static void SetEnabledVisual(Border border, bool enabled)
    {
        border.Opacity = enabled ? 1 : 0.45;
        border.InputTransparent = !enabled;
    }
}
