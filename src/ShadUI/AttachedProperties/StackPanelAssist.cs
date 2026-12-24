using Avalonia;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
///     Useful extension methods for <see cref="Avalonia.Controls.StackPanel" />
/// </summary>
public static class StackPanelAssist
{
    /// <summary>
    ///     Gets or sets if scroll is animated.
    /// </summary>
    public static readonly AttachedProperty<bool> AnimatedScrollProperty =
        AvaloniaProperty.RegisterAttached<StackPanel, bool>("AnimatedScroll",
            typeof(StackPanel));

    static StackPanelAssist()
    {
        AnimatedScrollProperty.Changed.AddClassHandler<StackPanel>(HandleAnimatedScrollChanged);
        MotionAssist.IsReducedMotionProperty.Changed.AddClassHandler<StackPanel>(HandleReducedMotionChanged);
    }

    private static void HandleAnimatedScrollChanged(StackPanel interactElem,
        AvaloniaPropertyChangedEventArgs args)
    {
        interactElem.AttachedToVisualTree -= HandleAttachedToVisualTree;
        if (GetAnimatedScroll(interactElem))
        {
            interactElem.AttachedToVisualTree += HandleAttachedToVisualTree;
        }
        else
        {
            ElementComposition.GetElementVisual(interactElem).ClearScrollable();
        }
    }

    private static void HandleReducedMotionChanged(StackPanel interactElem, AvaloniaPropertyChangedEventArgs args)
    {
        if (GetAnimatedScroll(interactElem))
        {
            ApplyScrollAnimation(interactElem);
        }
    }

    private static void HandleAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is StackPanel interactElem)
        {
            ApplyScrollAnimation(interactElem);
        }
    }

    private static void ApplyScrollAnimation(StackPanel interactElem)
    {
        var visual = ElementComposition.GetElementVisual(interactElem);
        if (MotionAssist.GetIsReducedMotion(interactElem))
        {
            visual.ClearScrollable();
        }
        else
        {
            visual.MakeScrollable();
        }
    }

    /// <summary>
    ///     Gets the value of <see cref="AnimatedScrollProperty" />
    /// </summary>
    /// <param name="wrap"></param>
    /// <returns></returns>
    public static bool GetAnimatedScroll(StackPanel wrap) => wrap.GetValue(AnimatedScrollProperty);

    /// <summary>
    ///     Sets the value of <see cref="AnimatedScrollProperty" />
    /// </summary>
    /// <param name="wrap"></param>
    /// <param name="value"></param>
    public static void SetAnimatedScroll(StackPanel wrap, bool value) => wrap.SetValue(AnimatedScrollProperty, value);
}