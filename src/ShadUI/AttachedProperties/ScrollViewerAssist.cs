using Avalonia;
using Avalonia.Controls;

namespace ShadUI;

public static class ScrollViewerAssist
{
    public static readonly AttachedProperty<bool> IsScrollEdgeFadeEnabledProperty =
        AvaloniaProperty.RegisterAttached<ScrollViewer, ScrollViewer, bool>("IsScrollEdgeFadeEnabled", true);

    public static void SetIsScrollEdgeFadeEnabled(ScrollViewer obj, bool value) => obj.SetValue(IsScrollEdgeFadeEnabledProperty, value);

    public static bool GetIsScrollEdgeFadeEnabled(ScrollViewer obj) => obj.GetValue(IsScrollEdgeFadeEnabledProperty);
}
