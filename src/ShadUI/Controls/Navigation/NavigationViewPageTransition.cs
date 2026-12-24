using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShadUI.Extensions;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Transitions between two pages whose root controls are split-mode <see cref="NavigationView"/>
/// instances by smoothly animating the shared divider surface with elastic overshoot while
/// independently transitioning the left panes and right content panels without re-laying out
/// either page. Falls back to <see cref="FallbackTransition"/> for non-<see cref="NavigationView"/>
/// pages or compact mode.
/// </summary>
public class NavigationViewPageTransition : IPageTransition
{
    /// <summary>
    /// Gets or sets the total duration of the split transition.
    /// </summary>
    public TimeSpan Duration { get; set; } = TimeSpan.FromMilliseconds(380);

    /// <summary>
    /// Gets or sets whether pane and content bodies temporarily use <see cref="BitmapCache"/>
    /// during the transition so per-frame translate and opacity updates composite cached GPU
    /// textures instead of re-rasterizing complex page subtrees every frame.
    /// </summary>
    public bool UseBitmapCache { get; set; } = true;

    /// <summary>
    /// Gets or sets the easing function applied to the moving split divider.
    /// </summary>
    public Easing DividerEasing { get; set; } = EaseOutBack.Normal;

    /// <summary>
    /// Gets or sets the easing function applied to the incoming right content slide.
    /// </summary>
    public Easing ContentEnterEasing { get; set; } = EaseOutBack.Soft;

    /// <summary>
    /// Gets or sets the easing function applied to fade and exit motion curves.
    /// </summary>
    public Easing FadeEasing { get; set; } = new CubicEaseOut();

    /// <summary>
    /// Gets or sets the horizontal offset (in pixels) by which outgoing right content slides right while exiting.
    /// </summary>
    public double ContentExitOffset { get; set; } = 24d;

    /// <summary>
    /// Gets or sets the horizontal offset (in pixels) from the right from which incoming content slides in.
    /// </summary>
    public double ContentEnterOffset { get; set; } = 28d;

    /// <summary>
    /// Gets or sets the subtle horizontal drift (in pixels) applied to outgoing and incoming panes.
    /// </summary>
    public double PaneSlideOffset { get; set; } = 8d;

    /// <summary>
    /// Gets or sets the normalized progress in (0, 1] at which outgoing content finishes fading out.
    /// </summary>
    public double ExitEndFraction { get; set; } = 0.48;

    /// <summary>
    /// Gets or sets the normalized progress in [0, 1) at which incoming content begins fading in.
    /// </summary>
    public double EnterStartFraction { get; set; } = 0.22;

    /// <summary>
    /// Gets or sets the fallback page transition used when either side is not a split-mode <see cref="NavigationView"/>.
    /// </summary>
    public IPageTransition? FallbackTransition { get; set; } = new CrossFade
    {
        Duration = TimeSpan.FromMilliseconds(350),
        FadeInEasing = new CubicEaseInOut(),
        FadeOutEasing = new CubicEaseInOut(),
        FillMode = FillMode.None,
    };

    private static readonly CrossFade ReducedMotionTransition = new()
    {
        Duration = MotionAssist.ReducedFadeDuration,
        FadeInEasing = MotionAssist.ReducedFadeEasing,
        FadeOutEasing = MotionAssist.ReducedFadeEasing,
        FillMode = FillMode.None,
    };

    private ActiveTransitionSession? _activeSession;
    private double? _interruptedDividerX;

    /// <inheritdoc />
    public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        // Synchronously tear down any still-active transition BEFORE touching presenters for the
        // incoming switch. TransitioningContentControl cancels the previous CTS and immediately
        // starts the next transition on the same UI turn before async continuations resume.
        CompleteActiveSession(isInterrupted: true);

        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if ((to ?? from) is { } target && MotionAssist.GetIsReducedMotion(target))
        {
            _interruptedDividerX = null;
            await ((IPageTransition)ReducedMotionTransition).Start(from, to, forward, cancellationToken);
            return;
        }

        if (from is null || to is null)
        {
            _interruptedDividerX = null;
            await RunFallbackAsync(from, to, forward, cancellationToken);
            return;
        }

        var fromNav = FindRootNavigationView(from);
        if (fromNav is not { IsSplitTransitionReady: true })
        {
            _interruptedDividerX = null;
            await RunFallbackAsync(from, to, forward, cancellationToken);
            return;
        }

        var toNav = await ResolveIncomingNavigationViewAsync(to, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            to.Opacity = 1d;
            return;
        }

        if (toNav is not { IsSplitTransitionReady: true })
        {
            _interruptedDividerX = null;
            to.Opacity = 1d;
            await RunFallbackAsync(from, to, forward, cancellationToken);
            return;
        }

        var topLevel = TopLevel.GetTopLevel(to) ?? TopLevel.GetTopLevel(from);
        if (topLevel is null || Duration <= TimeSpan.Zero)
        {
            _interruptedDividerX = null;
            from.IsVisible = false;
            to.IsVisible = true;
            to.Opacity = 1d;
            return;
        }

        await RunSplitToSplitTransitionAsync(topLevel, from, to, fromNav, toNav, cancellationToken);
    }

    private async Task RunSplitToSplitTransitionAsync(
        TopLevel topLevel,
        Visual from,
        Visual to,
        NavigationView fromNav,
        NavigationView toNav,
        CancellationToken cancellationToken)
    {
        var splitWidth = Math.Max(fromNav.GetSplitWidth(), toNav.GetSplitWidth());
        var startDividerX = _interruptedDividerX is { } interrupted
            ? Math.Clamp(interrupted, 0d, splitWidth)
            : fromNav.GetDividerOffset();
        var endDividerX = toNav.GetDividerOffset();
        var minDividerX = Math.Min(startDividerX, endDividerX);
        var maxDividerX = Math.Max(startDividerX, endDividerX);
        var hasDividerMotion = Math.Abs(endDividerX - startDividerX) > 0.5d;

        var exitEnd = Math.Clamp(ExitEndFraction, 0.1d, 1d);
        var enterStart = Math.Clamp(EnterStartFraction, 0d, 0.9d);
        var enterSpan = Math.Max(0.1d, 1d - enterStart);

        var originalFromZIndex = from.ZIndex;
        var originalToZIndex = to.ZIndex;

        // Paint order: `to` (Z=0) hosts the single moving card surface below both content layers;
        // `from` (Z=1) hides its own card surface and fades out cleanly above `to`'s surface.
        to.ZIndex = 0;
        from.ZIndex = 1;
        to.IsVisible = true;
        from.IsVisible = true;
        to.Opacity = 1d;
        from.Opacity = 1d;

        var useBitmapCache = UseBitmapCache;
        fromNav.BeginPageTransition(showSurface: false, useBitmapCache);
        toNav.BeginPageTransition(showSurface: true, useBitmapCache);

        var session = BeginSession(
            startDividerX,
            isInterrupted =>
            {
                fromNav.EndPageTransition();
                toNav.EndPageTransition();

                from.ZIndex = originalFromZIndex;
                to.ZIndex = originalToZIndex;
                from.Opacity = 1d;
                to.Opacity = 1d;

                if (isInterrupted)
                {
                    return;
                }

                from.IsVisible = false;
                to.IsVisible = true;
            });

        var isFromHidden = false;
        var hasAppliedToHidden = false;

        void ApplyFrame(double progress)
        {
            var clampedProgress = Math.Clamp(progress, 0d, 1d);
            var dividerT = hasDividerMotion ? DividerEasing.Ease(clampedProgress) : 1d;
            var currentDividerX = hasDividerMotion
                ? Lerp(startDividerX, endDividerX, dividerT)
                : endDividerX;
            session.CurrentDividerX = currentDividerX;

            var paneClipWidth = Math.Max(0d, currentDividerX);
            toNav.UpdateTransitionSurface(currentDividerX);

            if (!isFromHidden)
            {
                var exitLinear = Math.Clamp(clampedProgress / exitEnd, 0d, 1d);
                var exitEased = FadeEasing.Ease(exitLinear);
                var fromOpacity = 1d - exitEased;
                var fromPaneOffset = -PaneSlideOffset * exitEased;
                var fromContentOffset = ContentExitOffset * exitEased;

                fromNav.UpdatePaneTransition(paneClipWidth, fromOpacity, fromPaneOffset);
                fromNav.UpdateContentTransition(currentDividerX, fromOpacity, fromContentOffset);

                if (fromOpacity <= 0d)
                {
                    isFromHidden = true;
                }
            }

            var enterLinear = Math.Clamp((clampedProgress - enterStart) / enterSpan, 0d, 1d);
            if (enterLinear <= 0d)
            {
                if (!hasAppliedToHidden)
                {
                    toNav.UpdatePaneTransition(paneClipWidth, 0d, PaneSlideOffset);
                    toNav.UpdateContentTransition(currentDividerX, 0d, ContentEnterOffset);
                    hasAppliedToHidden = true;
                }

                return;
            }

            var enterFadeEased = FadeEasing.Ease(enterLinear);
            var enterSlideEased = ContentEnterEasing.Ease(enterLinear);
            var toPaneOffset = PaneSlideOffset * (1d - enterFadeEased);

            var overshootX = currentDividerX < minDividerX
                ? currentDividerX - minDividerX
                : currentDividerX > maxDividerX
                    ? currentDividerX - maxDividerX
                    : 0d;
            var toContentOffset = ContentEnterOffset * (1d - enterSlideEased) + overshootX;

            toNav.UpdatePaneTransition(paneClipWidth, enterFadeEased, toPaneOffset);
            toNav.UpdateContentTransition(currentDividerX, enterFadeEased, toContentOffset);
        }

        await RunSessionFramesAsync(topLevel, session, ApplyFrame, cancellationToken);
    }

    private ActiveTransitionSession BeginSession(double initialDividerX, Action<bool> cleanup)
    {
        var session = new ActiveTransitionSession(initialDividerX, cleanup);
        _activeSession = session;
        return session;
    }

    private void CompleteActiveSession(bool isInterrupted)
    {
        if (_activeSession is { } session)
        {
            CompleteSession(session, isInterrupted);
        }
    }

    private void CompleteSession(ActiveTransitionSession session, bool isInterrupted)
    {
        if (session.IsCompleted)
        {
            return;
        }

        session.IsCompleted = true;
        if (ReferenceEquals(_activeSession, session))
        {
            _activeSession = null;
        }

        _interruptedDividerX = isInterrupted ? session.CurrentDividerX : null;
        session.Cleanup(isInterrupted);
    }

    private async Task RunSessionFramesAsync(
        TopLevel topLevel,
        ActiveTransitionSession session,
        Action<double> applyFrame,
        CancellationToken cancellationToken)
    {
        var durationMs = Duration.TotalMilliseconds;

        // Apply initial frame synchronously before the first vsync tick to prevent a 1-frame flash.
        applyFrame(0d);

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        TimeSpan? startTime = null;

        // Tear down synchronously when already on the UI thread so rapid consecutive switches never
        // race with an asynchronously scheduled finally block; marshal back to UIThread otherwise.
        await using var cancellationRegistration = cancellationToken.Register(
            () => Dispatcher.UIThread.PostOnDemand(
                () =>
                {
                    CompleteSession(session, isInterrupted: true);
                    tcs.TrySetResult();
                }));

        void OnFrame(TimeSpan timestamp)
        {
            if (session.IsCompleted || cancellationToken.IsCancellationRequested || tcs.Task.IsCompleted)
            {
                tcs.TrySetResult();
                return;
            }

            startTime ??= timestamp;
            var elapsedMs = (timestamp - startTime.Value).TotalMilliseconds;
            var progress = Math.Clamp(elapsedMs / durationMs, 0d, 1d);

            applyFrame(progress);

            if (progress >= 1d)
            {
                CompleteSession(session, isInterrupted: false);
                tcs.TrySetResult();
                return;
            }

            topLevel.RequestAnimationFrame(OnFrame);
        }

        try
        {
            topLevel.RequestAnimationFrame(OnFrame);
            await tcs.Task;
        }
        finally
        {
            CompleteSession(session, isInterrupted: cancellationToken.IsCancellationRequested);
        }
    }

    private async Task RunFallbackAsync(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        if (FallbackTransition is { } fallback)
        {
            await fallback.Start(from, to, forward, cancellationToken);
            return;
        }

        from?.IsVisible = false;

        if (to is not null)
        {
            to.IsVisible = true;
            to.Opacity = 1d;
        }
    }

    private static async Task<NavigationView?> ResolveIncomingNavigationViewAsync(
        Visual to,
        CancellationToken cancellationToken)
    {
        if (to is ContentPresenter { Child: null } presenter)
        {
            presenter.UpdateChild();
        }

        var toNav = FindRootNavigationView(to);
        if (toNav is { IsSplitTransitionReady: true })
        {
            return toNav;
        }

        // Newly materialized pages inside TransitioningContentControl may not have completed their
        // first layout pass when Start() is invoked. Keep `to` hidden until its initial layout settles.
        to.IsVisible = true;
        to.Opacity = 0d;

        if (to is Layoutable layoutable)
        {
            await WaitForLayoutTickAsync(layoutable, cancellationToken);
        }

        return cancellationToken.IsCancellationRequested ? null : FindRootNavigationView(to);
    }

    private static async Task WaitForLayoutTickAsync(Layoutable target, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void Complete() => tcs.TrySetResult();
        void OnLayoutUpdated(object? sender, EventArgs e) => Complete();

        target.LayoutUpdated += OnLayoutUpdated;
        await using var cancellationRegistration = cancellationToken.Register(Complete);
        Dispatcher.UIThread.Post(Complete, DispatcherPriority.Render);

        try
        {
            await tcs.Task;
        }
        finally
        {
            target.LayoutUpdated -= OnLayoutUpdated;
        }
    }

    private static NavigationView? FindRootNavigationView(Visual? root)
    {
        var current = root;
        for (var depth = 0; depth < 5 && current is not null; depth++)
        {
            if (current is NavigationView navigationView)
            {
                return navigationView;
            }

            if (current is ContentPresenter presenter)
            {
                if (presenter.Child is null)
                {
                    presenter.UpdateChild();
                }

                current = presenter.Child;
                continue;
            }

            var children = current.GetVisualChildren();
            Visual? singleChild = null;
            var childCount = 0;

            foreach (var child in children)
            {
                singleChild = child;
                childCount++;
                if (childCount > 1)
                {
                    return null;
                }
            }

            current = childCount == 1 ? singleChild : null;
        }

        return null;
    }

    private static double Lerp(double from, double to, double t) => from + (to - from) * t;

    private sealed class ActiveTransitionSession(double initialDividerX, Action<bool> cleanup)
    {
        public double CurrentDividerX { get; set; } = initialDividerX;

        public bool IsCompleted { get; set; }

        public Action<bool> Cleanup { get; } = cleanup;
    }
}
