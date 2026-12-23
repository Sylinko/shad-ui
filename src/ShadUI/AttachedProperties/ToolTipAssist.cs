using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Provides attached properties for configuring tooltip appearance and pointer hit testing.
/// </summary>
public static class ToolTipAssist
{
    /// <summary>
    /// Defines whether the tooltip's popup allows pointer input to pass through it.
    /// </summary>
    public static readonly AttachedProperty<bool> IsHitTestVisibleProperty =
        AvaloniaProperty.RegisterAttached<ToolTip, bool>("IsHitTestVisible", typeof(ToolTipAssist), defaultValue: true);

    /// <summary>
    /// Defines the maximum width for a tooltip displayed for the target control.
    /// </summary>
    public static readonly AttachedProperty<double> MaxWidthProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("MaxWidth", typeof(ToolTipAssist), defaultValue: double.NaN);

    /// <summary>
    /// Defines the maximum height for a tooltip displayed for the target control.
    /// </summary>
    public static readonly AttachedProperty<double> MaxHeightProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("MaxHeight", typeof(ToolTipAssist), defaultValue: double.NaN);

    /// <summary>
    /// Defines the content padding for a tooltip displayed for the target control.
    /// </summary>
    public static readonly AttachedProperty<Thickness?> PaddingProperty =
        AvaloniaProperty.RegisterAttached<Control, Thickness?>("Padding", typeof(ToolTipAssist));

    /// <summary>
    /// Defines the content template used to render non-visual tooltip content for the target control.
    /// </summary>
    public static readonly AttachedProperty<IDataTemplate?> ContentTemplateProperty =
        AvaloniaProperty.RegisterAttached<Control, IDataTemplate?>("ContentTemplate", typeof(ToolTipAssist));

    private static readonly AttachedProperty<PopupSubscription?> PopupSubscriptionProperty =
        AvaloniaProperty.RegisterAttached<ToolTip, PopupSubscription?>("PopupSubscription", typeof(ToolTipAssist));

    static ToolTipAssist()
    {
        IsHitTestVisibleProperty.Changed.AddClassHandler<ToolTip>(HandleIsHitTestVisibleChanged);
    }

    /// <summary>
    /// Gets whether the tooltip's popup allows pointer input to pass through it.
    /// </summary>
    public static bool GetIsHitTestVisible(ToolTip toolTip) => toolTip.GetValue(IsHitTestVisibleProperty);

    /// <summary>
    /// Sets whether the tooltip's popup allows pointer input to pass through it.
    /// </summary>
    public static void SetIsHitTestVisible(ToolTip toolTip, bool isHitTestVisible)
    {
        toolTip.SetValue(IsHitTestVisibleProperty, isHitTestVisible);
    }

    /// <summary>
    /// Gets the maximum width override for a tooltip displayed for the target control.
    /// </summary>
    public static double GetMaxWidth(Control control) => control.GetValue(MaxWidthProperty);

    /// <summary>
    /// Sets the maximum width override for a tooltip displayed for the target control.
    /// </summary>
    public static void SetMaxWidth(Control control, double value) => control.SetValue(MaxWidthProperty, value);

    /// <summary>
    /// Gets the maximum height override for a tooltip displayed for the target control.
    /// </summary>
    public static double GetMaxHeight(Control control) => control.GetValue(MaxHeightProperty);

    /// <summary>
    /// Sets the maximum height override for a tooltip displayed for the target control.
    /// </summary>
    public static void SetMaxHeight(Control control, double value) => control.SetValue(MaxHeightProperty, value);

    /// <summary>
    /// Gets the content padding override for a tooltip displayed for the target control.
    /// </summary>
    public static Thickness? GetPadding(Control control) => control.GetValue(PaddingProperty);

    /// <summary>
    /// Sets the content padding override for a tooltip displayed for the target control.
    /// </summary>
    public static void SetPadding(Control control, Thickness? value) => control.SetValue(PaddingProperty, value);

    /// <summary>
    /// Gets the content template used to render non-visual tooltip content for the target control.
    /// </summary>
    public static IDataTemplate? GetContentTemplate(Control control) => control.GetValue(ContentTemplateProperty);

    /// <summary>
    /// Sets the content template used to render non-visual tooltip content for the target control.
    /// </summary>
    public static void SetContentTemplate(Control control, IDataTemplate? value) =>
        control.SetValue(ContentTemplateProperty, value);

    private static void HandleIsHitTestVisibleChanged(ToolTip toolTip, AvaloniaPropertyChangedEventArgs args)
    {
        toolTip.AttachedToVisualTree -= HandleAttachedToVisualTree;
        toolTip.DetachedFromVisualTree -= HandleDetachedFromVisualTree;
        DetachPopup(toolTip);

        if (GetIsHitTestVisible(toolTip)) return;

        toolTip.AttachedToVisualTree += HandleAttachedToVisualTree;
        toolTip.DetachedFromVisualTree += HandleDetachedFromVisualTree;

        if (toolTip.IsAttachedToVisualTree()) AttachPopup(toolTip);
    }

    private static void HandleAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs args)
    {
        if (sender is ToolTip toolTip) AttachPopup(toolTip);
    }

    private static void HandleDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs args)
    {
        if (sender is ToolTip toolTip) DetachPopup(toolTip);
    }

    private static void AttachPopup(ToolTip toolTip)
    {
        if (toolTip.GetValue(PopupSubscriptionProperty) is not null || toolTip.Parent is not Popup popup) return;

        toolTip.SetValue(PopupSubscriptionProperty, new PopupSubscription(toolTip, popup));
    }

    private static void DetachPopup(ToolTip toolTip)
    {
        toolTip.GetValue(PopupSubscriptionProperty)?.Dispose();
        toolTip.ClearValue(PopupSubscriptionProperty);
    }

    private sealed class PopupSubscription : IDisposable
    {
        private readonly ToolTip _toolTip;
        private readonly Popup _popup;
        private IDisposable? _hitTestBinding;

        public PopupSubscription(ToolTip toolTip, Popup popup)
        {
            _toolTip = toolTip;
            _popup = popup;
            _popup.Opened += HandlePopupOpened;
            _toolTip.Loaded += HandleLoaded;

            if (_toolTip.IsLoaded) BindHitTestVisibility();
        }

        public void Dispose()
        {
            _popup.Opened -= HandlePopupOpened;
            _toolTip.Loaded -= HandleLoaded;
            _hitTestBinding?.Dispose();
            _popup.ClearValue(InputElement.IsHitTestVisibleProperty);
        }

        private void HandlePopupOpened(object? sender, EventArgs args) => BindHitTestVisibility();

        private void HandleLoaded(object? sender, RoutedEventArgs args) => BindHitTestVisibility();

        private void BindHitTestVisibility()
        {
            // Visual attachment happens before Popup finishes creating its host. Apply the binding
            // after Opened so the initial value reaches the native window as well as overlay hosts.
            // Loaded also covers enabling this behavior on a popup that has already opened.
            _hitTestBinding ??= _popup.Bind(InputElement.IsHitTestVisibleProperty, _toolTip.GetObservable(IsHitTestVisibleProperty));
        }
    }
}