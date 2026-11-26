using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Represents the visual selection indicator rendered by a <see cref="SelectionIndicatorHost"/>.
/// Its appearance can be customized through a <see cref="Avalonia.Styling.ControlTheme"/> assigned
/// to <see cref="SelectionIndicatorHost.IndicatorTheme"/>.
/// </summary>
[PseudoClasses(":moving", ":pressed")]
public class SelectionIndicator : TemplatedControl
{
    /// <summary>
    /// Defines the <see cref="CornerSmoothing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CornerSmoothingProperty =
        SmoothBorder.CornerSmoothingProperty.AddOwner<SelectionIndicator>();

    /// <summary>
    /// Defines the <see cref="BoxShadow"/> property.
    /// </summary>
    public static readonly StyledProperty<BoxShadows> BoxShadowProperty =
        SmoothBorder.BoxShadowProperty.AddOwner<SelectionIndicator>();

    /// <summary>
    /// Defines the <see cref="MotionIntensity"/> property.
    /// </summary>
    public static readonly DirectProperty<SelectionIndicator, double> MotionIntensityProperty =
        AvaloniaProperty.RegisterDirect<SelectionIndicator, double>(
            nameof(MotionIntensity),
            o => o.MotionIntensity);

    /// <summary>
    /// Defines the <c>IsSelected</c> attached property used by selectable items to report their
    /// active state to the nearest ancestor <see cref="SelectionIndicatorHost"/>.
    /// </summary>
    public static readonly AttachedProperty<bool> IsSelectedProperty =
        AvaloniaProperty.RegisterAttached<SelectionIndicator, Control, bool>("IsSelected");

    /// <summary>
    /// Defines the <c>CornerRadius</c> attached property allowing an item to override the corner radius
    /// adopted by the indicator when that item is selected.
    /// </summary>
    public static readonly AttachedProperty<CornerRadius?> TargetCornerRadiusProperty =
        AvaloniaProperty.RegisterAttached<SelectionIndicator, Control, CornerRadius?>("TargetCornerRadius");

    /// <summary>
    /// Defines the <c>Target</c> attached property allowing an item to specify a descendant visual
    /// whose bounds should be tracked instead of the item's full bounds.
    /// </summary>
    public static readonly AttachedProperty<Control?> TargetProperty =
        AvaloniaProperty.RegisterAttached<SelectionIndicator, Control, Control?>("Target");

    private static readonly AttachedProperty<AnchorRegistration?> RegistrationProperty =
        AvaloniaProperty.RegisterAttached<SelectionIndicator, Control, AnchorRegistration?>("Registration");

    /// <summary>
    /// Gets or sets the Figma-style corner smoothing value in [0, 1] forwarded to the indicator surface.
    /// </summary>
    public double CornerSmoothing
    {
        get => GetValue(CornerSmoothingProperty);
        set => SetValue(CornerSmoothingProperty, value);
    }

    /// <summary>
    /// Gets or sets the box shadows rendered by the indicator surface.
    /// </summary>
    public BoxShadows BoxShadow
    {
        get => GetValue(BoxShadowProperty);
        set => SetValue(BoxShadowProperty, value);
    }

    /// <summary>
    /// Gets the normalized kinetic intensity in [0, 1] while the indicator is in motion.
    /// This value is strictly 0 when the indicator is pinned at rest.
    /// </summary>
    public double MotionIntensity
    {
        get;
        internal set
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            SetAndRaise(MotionIntensityProperty, ref field, clamped);
        }
    }

    static SelectionIndicator()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<SelectionIndicator>(false);
        ClipToBoundsProperty.OverrideDefaultValue<SelectionIndicator>(false);
        IsSelectedProperty.Changed.AddClassHandler<Control>(OnIsSelectedChanged);
        TargetCornerRadiusProperty.Changed.AddClassHandler<Control>(OnAnchorMetadataChanged);
        TargetProperty.Changed.AddClassHandler<Control>(OnAnchorMetadataChanged);
    }

    /// <summary>
    /// Gets whether the specified control reports itself as selected to an ancestor <see cref="SelectionIndicatorHost"/>.
    /// </summary>
    public static bool GetIsSelected(Control control) => control.GetValue(IsSelectedProperty);

    /// <summary>
    /// Sets whether the specified control reports itself as selected to an ancestor <see cref="SelectionIndicatorHost"/>.
    /// </summary>
    public static void SetIsSelected(Control control, bool value) => control.SetValue(IsSelectedProperty, value);

    /// <summary>
    /// Gets the optional indicator corner radius override for the specified control.
    /// </summary>
    public static CornerRadius? GetTargetCornerRadius(Control control) => control.GetValue(TargetCornerRadiusProperty);

    /// <summary>
    /// Sets the optional indicator corner radius override for the specified control.
    /// </summary>
    public static void SetTargetCornerRadius(Control control, CornerRadius? value) =>
        control.SetValue(TargetCornerRadiusProperty, value);

    /// <summary>
    /// Gets the optional visual target whose bounds the indicator tracks for the specified control.
    /// </summary>
    public static Control? GetTarget(Control control) => control.GetValue(TargetProperty);

    /// <summary>
    /// Sets the optional visual target whose bounds the indicator tracks for the specified control.
    /// </summary>
    public static void SetTarget(Control control, Control? value) => control.SetValue(TargetProperty, value);

    internal void SetMovingState(bool isMoving) => PseudoClasses.Set(":moving", isMoving);

    internal void SetPressedState(bool isPressed) => PseudoClasses.Set(":pressed", isPressed);

    private static void OnIsSelectedChanged(Control control, AvaloniaPropertyChangedEventArgs change)
    {
        var isSelected = change.GetNewValue<bool>();
        var registration = control.GetValue(RegistrationProperty);

        if (isSelected)
        {
            if (registration is null)
            {
                registration = new AnchorRegistration(control);
                control.SetValue(RegistrationProperty, registration);
            }

            registration.Attach();
            return;
        }

        if (registration is null)
        {
            return;
        }

        registration.Detach();
        control.ClearValue(RegistrationProperty);
    }

    private static void OnAnchorMetadataChanged(Control control, AvaloniaPropertyChangedEventArgs change)
    {
        var registration = control.GetValue(RegistrationProperty);
        registration?.NotifyMetadataChanged();
    }

    private sealed class AnchorRegistration
    {
        private readonly Control _control;
        private SelectionIndicatorHost? _host;
        private bool _isSubscribed;

        public AnchorRegistration(Control control)
        {
            _control = control;
        }

        public void Attach()
        {
            if (!_isSubscribed)
            {
                _control.AttachedToVisualTree += OnAttachedToVisualTree;
                _control.DetachedFromVisualTree += OnDetachedFromVisualTree;
                _control.PropertyChanged += OnControlPropertyChanged;
                _isSubscribed = true;
            }

            if (_control.IsAttachedToVisualTree())
            {
                ConnectHost();
            }
        }

        public void Detach()
        {
            DisconnectHost();

            if (!_isSubscribed)
            {
                return;
            }

            _control.AttachedToVisualTree -= OnAttachedToVisualTree;
            _control.DetachedFromVisualTree -= OnDetachedFromVisualTree;
            _control.PropertyChanged -= OnControlPropertyChanged;
            _isSubscribed = false;
        }

        public void NotifyMetadataChanged()
        {
            _host?.NotifyAnchorMetadataChanged(_control);
        }

        private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (GetIsSelected(_control))
            {
                ConnectHost();
            }
        }

        private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
        {
            DisconnectHost();
        }

        private void OnControlPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == IsVisibleProperty)
            {
                _host?.NotifyAnchorVisibilityChanged(_control);
            }
            else if (e.Property == CornerRadiusProperty ||
                     e.Property == Border.CornerRadiusProperty ||
                     e.Property == SmoothBorder.CornerRadiusProperty)
            {
                _host?.NotifyAnchorMetadataChanged(_control);
            }
        }

        private void ConnectHost()
        {
            var host = _control.FindAncestorOfType<SelectionIndicatorHost>();
            if (ReferenceEquals(_host, host))
            {
                return;
            }

            DisconnectHost();
            _host = host;
            _host?.RegisterSelectedAnchor(_control);
        }

        private void DisconnectHost()
        {
            if (_host is null)
            {
                return;
            }

            var host = _host;
            _host = null;
            host.UnregisterSelectedAnchor(_control);
        }
    }
}
