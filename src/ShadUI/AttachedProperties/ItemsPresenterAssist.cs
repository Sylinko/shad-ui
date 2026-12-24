using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Rendering.Composition;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
///     Useful extension methods for <see cref="Avalonia.Controls.Presenters.ItemsPresenter" />.
/// </summary>
public static class ItemsPresenterAssist
{
    /// <summary>
    ///     Gets or sets if scroll is animated.
    /// </summary>
    public static readonly AttachedProperty<bool> AnimatedScrollProperty =
        AvaloniaProperty.RegisterAttached<ItemsPresenter, bool>("AnimatedScroll",
            typeof(ItemsPresenter));

    static ItemsPresenterAssist()
    {
        AnimatedScrollProperty.Changed.AddClassHandler<ItemsPresenter>(HandleAnimatedScrollChanged);
        MotionAssist.IsReducedMotionProperty.Changed.AddClassHandler<ItemsPresenter>(HandleReducedMotionChanged);
    }

    private static void HandleAnimatedScrollChanged(ItemsPresenter interactElem,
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

    private static void HandleReducedMotionChanged(ItemsPresenter interactElem, AvaloniaPropertyChangedEventArgs args)
    {
        if (GetAnimatedScroll(interactElem))
        {
            ApplyScrollAnimation(interactElem);
        }
    }

    private static void HandleAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is ItemsPresenter interactElem)
        {
            ApplyScrollAnimation(interactElem);
        }
    }

    private static void ApplyScrollAnimation(ItemsPresenter interactElem)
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
    public static bool GetAnimatedScroll(ItemsPresenter wrap) => wrap.GetValue(AnimatedScrollProperty);

    /// <summary>
    ///     Sets the value of <see cref="AnimatedScrollProperty" />
    /// </summary>
    /// <param name="wrap"></param>
    /// <param name="value"></param>
    public static void SetAnimatedScroll(ItemsPresenter wrap, bool value) => wrap.SetValue(AnimatedScrollProperty, value);
}