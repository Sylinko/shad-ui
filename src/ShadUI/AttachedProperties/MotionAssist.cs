using Avalonia;
using Avalonia.Animation.Easings;
using ShadUI.Themes;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Exposes the global and visual-tree reduced-motion state used by ShadUI controls,
/// animations, and host applications.
/// </summary>
public static class MotionAssist
{
    /// <summary>
    /// Dynamic resource key updated by <see cref="MotionResources"/> whenever <see cref="IsReducedMotion"/> changes.
    /// </summary>
    public const string IsReducedMotionResourceKey = "ShadIsReducedMotion";

    /// <summary>
    /// Standard duration used when spatial transitions degrade to a subtle opacity cross-fade under reduced motion.
    /// </summary>
    public static readonly TimeSpan ReducedFadeDuration = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Standard easing used for subtle opacity fades under reduced motion.
    /// </summary>
    public static readonly Easing ReducedFadeEasing = new CubicEaseOut();

    /// <summary>
    /// Attached, inherited property propagated from <c>TopLevel</c> hosts and readable in AXAML selectors
    /// via <c>[(shadui|MotionAssist.IsReducedMotion)=True]</c>.
    /// </summary>
    public static readonly AttachedProperty<bool> IsReducedMotionProperty =
        AvaloniaProperty.RegisterAttached<StyledElement, bool>(
            "IsReducedMotion",
            typeof(MotionAssist),
            defaultValue: false,
            inherits: true);

    /// <summary>
    /// Raised on the caller thread (normally the UI thread) whenever <see cref="IsReducedMotion"/> changes.
    /// </summary>
    public static event EventHandler<bool>? IsReducedMotionChanged;

    private static bool _isReducedMotion;

    /// <summary>
    /// Gets or sets whether reduced motion is currently active globally across the application.
    /// Updating this property refreshes all active <see cref="MotionResources"/> dictionaries and raises
    /// <see cref="IsReducedMotionChanged"/>.
    /// </summary>
    public static bool IsReducedMotion
    {
        get => _isReducedMotion;
        set
        {
            if (_isReducedMotion == value) return;
            _isReducedMotion = value;
            MotionResources.NotifyChanged(value);
            IsReducedMotionChanged?.Invoke(null, value);
        }
    }

    /// <summary>
    /// Gets the effective <see cref="IsReducedMotionProperty"/> value for the specified element.
    /// </summary>
    public static bool GetIsReducedMotion(StyledElement element) => element.GetValue(IsReducedMotionProperty);

    /// <summary>
    /// Sets the local <see cref="IsReducedMotionProperty"/> value for the specified element and its descendants.
    /// </summary>
    public static void SetIsReducedMotion(StyledElement element, bool value) => element.SetValue(IsReducedMotionProperty, value);

    /// <summary>
    /// Returns <see langword="true"/> when full animations may play for the specified element
    /// (or globally when <paramref name="element"/> is <see langword="null"/>).
    /// </summary>
    public static bool ShouldAnimate(StyledElement? element) =>
        element is not null ? !GetIsReducedMotion(element) : !IsReducedMotion;
}
