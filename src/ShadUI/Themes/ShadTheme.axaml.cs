using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using ShadUI.Extensions;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
///     The main theme for the application.
/// </summary>
public class ShadTheme : Styles
{
    static ShadTheme()
    {
        PopupAssist.Initialize();
        ToolTip.ShowDelayProperty.ForceOverrideDefaultValue(typeof(Control), 150);
        ToolTip.PlacementProperty.ForceOverrideDefaultValue(typeof(Control), PlacementMode.Top);
        ToolTip.VerticalOffsetProperty.ForceOverrideDefaultValue(typeof(Control), 0d);
    }

    /// <summary>
    ///     Returns a new instance of the <see cref="ShadTheme" /> class.
    /// </summary>
    public ShadTheme()
    {
        AvaloniaXamlLoader.Load(this);
    }
}