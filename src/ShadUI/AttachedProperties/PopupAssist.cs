using System.Numerics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Provides global open animations, automatic placement-aware slide/scale directions,
/// and transient <see cref="BitmapCache"/> acceleration for <see cref="Popup"/> hosts.
/// </summary>
public static class PopupAssist
{
    /// <summary>
    /// Defines whether the popup automatically plays a placement-aware open animation when opened.
    /// </summary>
    public static readonly AttachedProperty<bool> IsOpenAnimationEnabledProperty =
        AvaloniaProperty.RegisterAttached<Popup, bool>("IsOpenAnimationEnabled", typeof(PopupAssist), defaultValue: true);

    private static readonly AttachedProperty<PopupAnimationController?> AnimationControllerProperty =
        AvaloniaProperty.RegisterAttached<Popup, PopupAnimationController?>("AnimationController", typeof(PopupAssist));

    static PopupAssist()
    {
        Popup.IsOpenProperty.Changed.AddClassHandler<Popup>(HandleIsOpenChanged);
    }

    /// <summary>
    /// Gets whether the popup plays the global open animation when opened.
    /// </summary>
    public static bool GetIsOpenAnimationEnabled(Popup popup) => popup.GetValue(IsOpenAnimationEnabledProperty);

    /// <summary>
    /// Sets whether the popup plays the global open animation when opened.
    /// </summary>
    public static void SetIsOpenAnimationEnabled(Popup popup, bool value) => popup.SetValue(IsOpenAnimationEnabledProperty, value);

    internal static void Initialize()
    {
        // Intentionally empty: invoking this from ShadTheme ensures the static constructor registers the class handler.
    }

    private static void HandleIsOpenChanged(Popup popup, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.NewValue is true)
        {
            if (!GetIsOpenAnimationEnabled(popup) || popup.Child is null or ToolTip) return;

            GetOrCreateController(popup).BeginOpen();
        }
        else if (popup.GetValue(AnimationControllerProperty) is { } controller)
        {
            controller.HandleClosing();
        }
    }

    private static PopupAnimationController GetOrCreateController(Popup popup)
    {
        if (popup.GetValue(AnimationControllerProperty) is { } existing)
        {
            return existing;
        }

        var created = new PopupAnimationController(popup);
        popup.SetValue(AnimationControllerProperty, created);
        return created;
    }

    private enum PopupOpenDirection
    {
        Down,
        Up,
        Right,
        Left,
        Center
    }

    private sealed class PopupAnimationController
    {
        private static readonly TimeSpan OpacityDuration = TimeSpan.FromMilliseconds(140);
        private static readonly TimeSpan MotionDuration = TimeSpan.FromMilliseconds(160);
        private static readonly TimeSpan CacheCleanupDelay = TimeSpan.FromMilliseconds(260);
        private static readonly CubicEaseOut EaseOut = new();

        private readonly Popup _popup;
        private Control? _observedChild;
        private Control? _cachedChild;
        private DispatcherTimer? _cacheCleanupTimer;
        private int _openGeneration;
        private bool _hasStartedForCurrentOpen;
        private bool _appliedCacheMode;

        public PopupAnimationController(Popup popup)
        {
            _popup = popup;
            _popup.Closed += HandleClosed;
        }

        public void BeginOpen()
        {
            if (!_popup.IsOpen || !GetIsOpenAnimationEnabled(_popup) || _popup.Child is null or ToolTip)
            {
                return;
            }

            _openGeneration++;
            _hasStartedForCurrentOpen = false;
            StopPendingObservation();
            StopTimer();
            ClearTransientCache();

            var generation = _openGeneration;
            TryStartFromObserved(generation);
            if (_hasStartedForCurrentOpen || generation != _openGeneration)
            {
                return;
            }

            var child = _popup.Child;
            if (ElementComposition.GetElementVisual(child) is { } visual)
            {
                visual.StopAnimation("Opacity");
                visual.StopAnimation("Translation");
                visual.StopAnimation("Scale");
                visual.Opacity = 0f;
                visual.Translation = Vector3.Zero;
                visual.Scale = Vector3.One;
            }

            ObserveChildUntilArranged(child, generation);
        }

        public void HandleClosing()
        {
            _openGeneration++;
            _hasStartedForCurrentOpen = false;
            StopPendingObservation();
            StopTimer();
            ClearTransientCache();

            if (_popup.Child is { } child && ElementComposition.GetElementVisual(child) is { } visual)
            {
                visual.StopAnimation("Opacity");
                visual.StopAnimation("Translation");
                visual.StopAnimation("Scale");
                visual.Opacity = 1f;
                visual.Translation = Vector3.Zero;
                visual.Scale = Vector3.One;
            }
        }

        private void HandleClosed(object? sender, EventArgs e) => HandleClosing();

        private void ObserveChildUntilArranged(Control child, int generation)
        {
            StopPendingObservation();
            _observedChild = child;
            _observedChild.LayoutUpdated += HandleChildLayoutUpdated;

            Dispatcher.UIThread.Post(
                () =>
                {
                    TryStartFromObserved(generation);
                    if (!_hasStartedForCurrentOpen && generation == _openGeneration)
                    {
                        Dispatcher.UIThread.Post(
                            () => TryStartFromObserved(generation),
                            DispatcherPriority.Render);
                    }
                },
                DispatcherPriority.Normal);
        }

        private void HandleChildLayoutUpdated(object? sender, EventArgs e) => TryStartFromObserved(_openGeneration);

        private void TryStartFromObserved(int generation)
        {
            if (generation != _openGeneration || _hasStartedForCurrentOpen || !_popup.IsOpen)
            {
                return;
            }

            var child = _popup.Child;
            if (child is null or ToolTip || child.Bounds.Width <= 0 || child.Bounds.Height <= 0)
            {
                return;
            }

            var visual = ElementComposition.GetElementVisual(child);
            if (visual is null)
            {
                return;
            }

            _hasStartedForCurrentOpen = true;
            StopPendingObservation();
            StartOpenAnimation(child, visual, generation);
        }

        private void StartOpenAnimation(Control child, CompositionVisual visual, int generation)
        {
            StopTimer();
            var isReducedMotion = MotionAssist.GetIsReducedMotion(_popup) || MotionAssist.GetIsReducedMotion(child);
            var compositor = visual.Compositor;

            visual.StopAnimation("Opacity");
            visual.StopAnimation("Translation");
            visual.StopAnimation("Scale");

            // Base values stay at their settled target so SynchronizeCompositionProperties equality checks
            // never cancel running Composition animations mid-flight.
            visual.Opacity = 1f;
            visual.Translation = Vector3.Zero;
            visual.Scale = Vector3.One;

            var opacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            opacityAnimation.Target = "Opacity";
            opacityAnimation.Duration = isReducedMotion ? MotionAssist.ReducedFadeDuration : OpacityDuration;
            opacityAnimation.InsertKeyFrame(0f, 0f);
            opacityAnimation.InsertKeyFrame(1f, 1f, isReducedMotion ? MotionAssist.ReducedFadeEasing : EaseOut);
            visual.StartAnimation("Opacity", opacityAnimation);

            if (isReducedMotion)
            {
                return;
            }

            if (!_appliedCacheMode && child.CacheMode is null)
            {
                child.CacheMode = new BitmapCache();
                _cachedChild = child;
                _appliedCacheMode = true;
            }

            var direction = ResolveOpenDirection(child);
            var width = (float)child.Bounds.Width;
            var height = (float)child.Bounds.Height;

            var (offsetDelta, centerPoint, fromScale) = direction switch
            {
                PopupOpenDirection.Up => (
                    new Vector3(0f, 12f, 0f),
                    new Vector3(width * 0.5f, height, 0f),
                    new Vector3(0.985f, 0.96f, 1f)),
                PopupOpenDirection.Right => (
                    new Vector3(-12f, 0f, 0f),
                    new Vector3(0f, height * 0.5f, 0f),
                    new Vector3(0.96f, 0.985f, 1f)),
                PopupOpenDirection.Left => (
                    new Vector3(12f, 0f, 0f),
                    new Vector3(width, height * 0.5f, 0f),
                    new Vector3(0.96f, 0.985f, 1f)),
                PopupOpenDirection.Center => (
                    new Vector3(0f, -8f, 0f),
                    new Vector3(width * 0.5f, height * 0.5f, 0f),
                    new Vector3(0.96f, 0.96f, 1f)),
                _ => (
                    new Vector3(0f, -12f, 0f),
                    new Vector3(width * 0.5f, 0f, 0f),
                    new Vector3(0.985f, 0.96f, 1f))
            };

            var translationAnimation = compositor.CreateVector3KeyFrameAnimation();
            translationAnimation.Target = "Translation";
            translationAnimation.Duration = MotionDuration;
            translationAnimation.InsertKeyFrame(0f, offsetDelta);
            translationAnimation.InsertKeyFrame(1f, Vector3.Zero, EaseOut);
            visual.StartAnimation("Translation", translationAnimation);

            visual.CenterPoint = centerPoint;
            var scaleAnimation = compositor.CreateVector3KeyFrameAnimation();
            scaleAnimation.Target = "Scale";
            scaleAnimation.Duration = MotionDuration;
            scaleAnimation.InsertKeyFrame(0f, fromScale);
            scaleAnimation.InsertKeyFrame(1f, Vector3.One, EaseOut);
            visual.StartAnimation("Scale", scaleAnimation);

            _cacheCleanupTimer = new DispatcherTimer { Interval = CacheCleanupDelay };
            _cacheCleanupTimer.Tick += (_, _) =>
            {
                StopTimer();
                if (generation == _openGeneration)
                {
                    ClearTransientCache();
                }
            };
            _cacheCleanupTimer.Start();
        }

        private PopupOpenDirection ResolveOpenDirection(Control child)
        {
            if (_popup.Placement is PlacementMode.Pointer or PlacementMode.Center)
            {
                return PopupOpenDirection.Center;
            }

            if (TryGetComparisonRects(child, out var popupRect, out var targetRect))
            {
                const double tolerance = 4.0;
                if (popupRect.Top >= targetRect.Bottom - tolerance)
                {
                    return PopupOpenDirection.Down;
                }

                if (popupRect.Bottom <= targetRect.Top + tolerance)
                {
                    return PopupOpenDirection.Up;
                }

                if (popupRect.Left >= targetRect.Right - tolerance)
                {
                    return PopupOpenDirection.Right;
                }

                if (popupRect.Right <= targetRect.Left + tolerance)
                {
                    return PopupOpenDirection.Left;
                }
            }

            return _popup.Placement switch
            {
                PlacementMode.Top or PlacementMode.TopEdgeAlignedLeft or PlacementMode.TopEdgeAlignedRight => PopupOpenDirection.Up,
                PlacementMode.Right or PlacementMode.RightEdgeAlignedTop or PlacementMode.RightEdgeAlignedBottom => PopupOpenDirection.Right,
                PlacementMode.Left or PlacementMode.LeftEdgeAlignedTop or PlacementMode.LeftEdgeAlignedBottom => PopupOpenDirection.Left,
                _ => PopupOpenDirection.Down
            };
        }

        private bool TryGetComparisonRects(Control child, out Rect popupRect, out Rect targetRect)
        {
            popupRect = default;
            targetRect = default;

            var target = _popup.PlacementTarget ?? _popup.Parent as Visual;
            if (target is null)
            {
                return false;
            }

            var childTopLevel = TopLevel.GetTopLevel(child);
            if (childTopLevel is PopupRoot popupRoot &&
                TopLevel.GetTopLevel(target) is not null &&
                target.Bounds is { Width: > 0, Height: > 0 })
            {
                try
                {
                    var popupScale = popupRoot.RenderScaling > 0 ? popupRoot.RenderScaling : 1.0;
                    var hostScale = (TopLevel.GetTopLevel(target)?.RenderScaling ?? popupScale);
                    if (hostScale <= 0) hostScale = 1.0;

                    var childOriginScreen = child.PointToScreen(default);
                    popupRect = new Rect(
                        childOriginScreen.X,
                        childOriginScreen.Y,
                        child.Bounds.Width * popupScale,
                        child.Bounds.Height * popupScale);

                    var topLeft = target.PointToScreen(default);
                    targetRect = new Rect(
                        topLeft.X,
                        topLeft.Y,
                        target.Bounds.Width * hostScale,
                        target.Bounds.Height * hostScale);
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            if (childTopLevel is not null &&
                ReferenceEquals(childTopLevel, TopLevel.GetTopLevel(target)) &&
                child.TranslatePoint(default, childTopLevel) is { } childOrigin &&
                target.TranslatePoint(default, childTopLevel) is { } targetOrigin)
            {
                popupRect = new Rect(childOrigin, child.Bounds.Size);
                targetRect = new Rect(targetOrigin, target.Bounds.Size);
                return true;
            }

            return false;
        }

        private void StopPendingObservation()
        {
            if (_observedChild is null) return;
            _observedChild.LayoutUpdated -= HandleChildLayoutUpdated;
            _observedChild = null;
        }

        private void StopTimer()
        {
            if (_cacheCleanupTimer is null) return;
            _cacheCleanupTimer.Stop();
            _cacheCleanupTimer = null;
        }

        private void ClearTransientCache()
        {
            if (!_appliedCacheMode) return;
            if (_cachedChild is not null)
            {
                _cachedChild.CacheMode = null;
                _cachedChild = null;
            }

            _appliedCacheMode = false;
        }
    }
}
