using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Metadata;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Hosts a shared <see cref="SelectionIndicator"/> underneath its <see cref="Child"/> and animates
/// elastic transitions when the selected anchor changes.
/// </summary>
/// <remarks>
/// The host operates as a strict two-state machine (<c>Pinned</c> vs <c>Transitioning</c>):
/// <list type="bullet">
///   <item>
///     In <c>Pinned</c> state, no animation frames are requested and layout changes (window resize,
///     sidebar expansion, scrolling, DPI changes) snap the indicator synchronously to the active
///     anchor with zero trailing drift.
///   </item>
///   <item>
///     <c>Transitioning</c> is entered only when the logical selected anchor switches from one
///     item to another. Four analytical damped edge springs with leading/trailing stiffness
///     asymmetry and volume-conserving cross-axis squash-and-stretch drive the motion.
///   </item>
/// </list>
/// </remarks>
public class SelectionIndicatorHost : Control
{
    /// <summary>
    /// Defines the <see cref="Child"/> property.
    /// </summary>
    public static readonly StyledProperty<Control?> ChildProperty =
        Decorator.ChildProperty.AddOwner<SelectionIndicatorHost>();

    /// <summary>
    /// Defines the <see cref="IndicatorTheme"/> property.
    /// </summary>
    public static readonly StyledProperty<ControlTheme?> IndicatorThemeProperty =
        AvaloniaProperty.Register<SelectionIndicatorHost, ControlTheme?>(nameof(IndicatorTheme));

    /// <summary>
    /// Defines the <see cref="IsAnimationEnabled"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<SelectionIndicatorHost, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>
    /// Defines the <see cref="LeadingStiffness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LeadingStiffnessProperty =
        AvaloniaProperty.Register<SelectionIndicatorHost, double>(nameof(LeadingStiffness), 520.0);

    /// <summary>
    /// Defines the <see cref="TrailingStiffness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TrailingStiffnessProperty =
        AvaloniaProperty.Register<SelectionIndicatorHost, double>(nameof(TrailingStiffness), 460.0);

    /// <summary>
    /// Defines the <see cref="DampingRatio"/> property.
    /// </summary>
    public static readonly StyledProperty<double> DampingRatioProperty =
        AvaloniaProperty.Register<SelectionIndicatorHost, double>(nameof(DampingRatio), 0.84);

    /// <summary>
    /// Defines the <see cref="SquashIntensity"/> property.
    /// </summary>
    public static readonly StyledProperty<double> SquashIntensityProperty =
        AvaloniaProperty.Register<SelectionIndicatorHost, double>(nameof(SquashIntensity), 0.18);

    /// <summary>
    /// Defines the <see cref="OverflowMargin"/> property.
    /// </summary>
    public static readonly StyledProperty<Thickness> OverflowMarginProperty =
        AvaloniaProperty.Register<SelectionIndicatorHost, Thickness>(nameof(OverflowMargin));

    /// <summary>
    /// Gets or sets the content hosted above the selection indicator layer.
    /// </summary>
    [Content]
    public Control? Child
    {
        get => GetValue(ChildProperty);
        set => SetValue(ChildProperty, value);
    }

    /// <summary>
    /// Gets or sets the <see cref="ControlTheme"/> applied to the hosted <see cref="SelectionIndicator"/>.
    /// </summary>
    public ControlTheme? IndicatorTheme
    {
        get => GetValue(IndicatorThemeProperty);
        set => SetValue(IndicatorThemeProperty, value);
    }

    /// <summary>
    /// Gets or sets whether selection changes animate elastically. When <c>false</c>, changes snap immediately.
    /// </summary>
    public bool IsAnimationEnabled
    {
        get => GetValue(IsAnimationEnabledProperty);
        set => SetValue(IsAnimationEnabledProperty, value);
    }

    /// <summary>
    /// Gets or sets the spring stiffness used by the leading edge during a transition.
    /// </summary>
    public double LeadingStiffness
    {
        get => GetValue(LeadingStiffnessProperty);
        set => SetValue(LeadingStiffnessProperty, value);
    }

    /// <summary>
    /// Gets or sets the spring stiffness used by the trailing edge during a transition.
    /// </summary>
    public double TrailingStiffness
    {
        get => GetValue(TrailingStiffnessProperty);
        set => SetValue(TrailingStiffnessProperty, value);
    }

    /// <summary>
    /// Gets or sets the base spring damping ratio. Smaller values increase elastic overshoot.
    /// </summary>
    public double DampingRatio
    {
        get => GetValue(DampingRatioProperty);
        set => SetValue(DampingRatioProperty, value);
    }

    /// <summary>
    /// Gets or sets the strength of volume-conserving cross-axis squash and stretch during motion.
    /// Set to 0 to disable cross-axis deformation.
    /// </summary>
    public double SquashIntensity
    {
        get => GetValue(SquashIntensityProperty);
        set => SetValue(SquashIntensityProperty, value);
    }

    /// <summary>
    /// Gets or sets the maximum elastic overshoot allowed beyond this host's track bounds on each side.
    /// Overshoot beyond the track is softly cushioned via a rubber-band curve so ancestors with
    /// <c>ClipToBounds="True"</c> do not hard-clip the indicator during motion.
    /// </summary>
    public Thickness OverflowMargin
    {
        get => GetValue(OverflowMarginProperty);
        set => SetValue(OverflowMarginProperty, value);
    }

    private const double PositionEpsilon = 0.15;
    private const double VelocityEpsilon = 1.0;
    private const double AlphaEpsilon = 0.01;
    private const double LayoutSyncEpsilon = 0.05;
    private const double MinFrameDeltaSeconds = 1.0 / 240.0;
    private const double MaxFrameDeltaSeconds = 1.0 / 25.0;
    private const double MinCrossAxisSquash = 0.86;
    private const double MaxCrossAxisBulge = 1.08;
    private const double FadeRatePerSecond = 16.0;
    private const double MotionVelocityScale = 950.0;

    private SelectionIndicator? _indicator;
    private IndicatorLayer? _indicatorLayer;
    private readonly List<Control> _selectedAnchors = [];

    private TopLevel? _topLevel;
    private Control? _activeAnchor;
    private Control? _pressedAnchor;
    private IndicatorState _state;

    private Rect _fromRect;
    private Rect _targetRect;
    private Rect _visualRect;
    private CornerRadius _fromCornerRadius;
    private CornerRadius _targetCornerRadius;

    private Spring1D _leftSpring;
    private Spring1D _topSpring;
    private Spring1D _rightSpring;
    private Spring1D _bottomSpring;
    private double _leftStiffness;
    private double _rightStiffness;
    private double _topStiffness;
    private double _bottomStiffness;
    private double _leftDamping;
    private double _rightDamping;
    private double _topDamping;
    private double _bottomDamping;

    private double _visibilityAlpha;
    private double _targetAlpha;
    private TimeSpan? _lastFrameTime;

    private bool _hasCompletedInitialLayout;
    private bool _hasValidRect;
    private bool _isSelectionDirty;
    private bool _isReconcileQueued;
    private bool _isFrameRequested;
    private bool _isLayoutSubscribed;
    private bool _isArranging;

    private bool ShouldSubscribeLayout =>
        this.IsAttachedToVisualTree() &&
        (_selectedAnchors.Count > 0 || _state != IndicatorState.Dormant || _isSelectionDirty);

    static SelectionIndicatorHost()
    {
        ClipToBoundsProperty.OverrideDefaultValue<SelectionIndicatorHost>(false);
        AffectsMeasure<SelectionIndicatorHost>(ChildProperty);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SelectionIndicatorHost"/> class.
    /// </summary>
    public SelectionIndicatorHost()
    {
    }

    [MemberNotNull(nameof(_indicator), nameof(_indicatorLayer))]
    private void EnsureIndicatorLayer()
    {
        if (_indicator is not null && _indicatorLayer is not null)
        {
            return;
        }

        _indicator = new SelectionIndicator
        {
            Theme = IndicatorTheme,
            IsVisible = false,
            Opacity = 0,
        };
        _indicatorLayer = new IndicatorLayer(_indicator);

        // Always keep the indicator underlay beneath Child even when Child was attached earlier.
        LogicalChildren.Insert(0, _indicatorLayer);
        VisualChildren.Insert(0, _indicatorLayer);

        if (this.IsAttachedToVisualTree() && !_isArranging)
        {
            InvalidateArrange();
        }
    }

    private void UpdateLayoutSubscription()
    {
        var shouldSubscribe = ShouldSubscribeLayout;
        if (shouldSubscribe == _isLayoutSubscribed)
        {
            return;
        }

        if (shouldSubscribe)
        {
            LayoutUpdated += HandleLayoutUpdated;
            _isLayoutSubscribed = true;
        }
        else
        {
            LayoutUpdated -= HandleLayoutUpdated;
            _isLayoutSubscribed = false;
        }
    }

    internal void RegisterSelectedAnchor(Control anchor)
    {
        if (!_selectedAnchors.Contains(anchor))
        {
            _selectedAnchors.Add(anchor);
        }

        MarkSelectionDirty();
    }

    internal void UnregisterSelectedAnchor(Control anchor)
    {
        if (!_selectedAnchors.Remove(anchor))
        {
            return;
        }

        if (ReferenceEquals(_pressedAnchor, anchor))
        {
            DetachPressedAnchor();
        }

        MarkSelectionDirty();
    }

    internal void NotifyAnchorVisibilityChanged(Control anchor)
    {
        if (_selectedAnchors.Contains(anchor))
        {
            MarkSelectionDirty();
        }
    }

    internal void NotifyAnchorMetadataChanged(Control anchor)
    {
        if (!ReferenceEquals(anchor, _activeAnchor))
        {
            return;
        }

        if (_state == IndicatorState.Pinned)
        {
            SyncPinnedLayout();
        }
        else if (_state == IndicatorState.Transitioning)
        {
            RefreshTransitionTarget();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
        {
            _topLevel.PropertyChanged += HandleTopLevelPropertyChanged;
        }

        if (_selectedAnchors.Count > 0)
        {
            MarkSelectionDirty();
        }
        else
        {
            UpdateLayoutSubscription();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        if (_topLevel is not null)
        {
            _topLevel.PropertyChanged -= HandleTopLevelPropertyChanged;
            _topLevel = null;
        }

        DetachPressedAnchor();
        ResetToDormant();
        UpdateLayoutSubscription();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ChildProperty)
        {
            if (change.OldValue is Control oldChild)
            {
                VisualChildren.Remove(oldChild);
                LogicalChildren.Remove(oldChild);
            }

            if (change.NewValue is Control newChild)
            {
                LogicalChildren.Add(newChild);
                VisualChildren.Add(newChild);
            }
        }
        else if (change.Property == IndicatorThemeProperty)
        {
            if (_indicator is not null)
            {
                _indicator.Theme = change.GetNewValue<ControlTheme?>();
            }
        }
        else if (change.Property == IsAnimationEnabledProperty && !IsAnimationEnabled && _state == IndicatorState.Transitioning)
        {
            SnapToActiveAnchor();
        }
        else if (change.Property == MotionAssist.IsReducedMotionProperty && change.NewValue is true && _state == IndicatorState.Transitioning)
        {
            SnapToActiveAnchor();
        }
        else if (change.Property == IsVisibleProperty && !IsVisible)
        {
            ResetForHiddenHost();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _indicatorLayer?.Measure(availableSize);

        var child = Child;
        if (child is null)
        {
            return default;
        }

        child.Measure(availableSize);
        return child.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var bounds = new Rect(finalSize);
        _isArranging = true;
        try
        {
            Child?.Arrange(bounds);

            if (_isSelectionDirty)
            {
                ReconcileSelection();
            }
            else if (_state == IndicatorState.Pinned)
            {
                SyncPinnedLayout();
            }
            else if (_state == IndicatorState.Transitioning)
            {
                RefreshTransitionTarget();
            }

            // Arrange the isolated indicator layer after Child so pinned layout updates take effect
            // in the exact same arrange pass without triggering a second layout cycle.
            if (_indicatorLayer is not null)
            {
                if (!_indicatorLayer.IsMeasureValid)
                {
                    _indicatorLayer.Measure(finalSize);
                }

                _indicatorLayer.Arrange(bounds);
            }

            _hasCompletedInitialLayout = true;
        }
        finally
        {
            _isArranging = false;
        }

        return finalSize;
    }

    private void HandleTopLevelPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsVisibleProperty)
        {
            return;
        }

        // Pooled windows (such as floating tooltips) hide without detaching from the visual tree.
        // Resetting ensures the indicator snaps cleanly when shown again instead of flying in.
        if (_topLevel is { IsVisible: false })
        {
            ResetForHiddenHost();
        }
        else if (_selectedAnchors.Count > 0)
        {
            MarkSelectionDirty();
        }
    }

    private void HandleLayoutUpdated(object? sender, EventArgs e)
    {
        if (!this.IsAttachedToVisualTree() || !IsVisible)
        {
            return;
        }

        // During Transitioning, StepTransition already calls RefreshTransitionTarget() every frame;
        // skipping here prevents redundant TransformToVisual work when the indicator layer arranges.
        if (_isSelectionDirty)
        {
            ReconcileSelection();
        }
        else if (_state == IndicatorState.Pinned)
        {
            SyncPinnedLayout();
        }
    }

    private void MarkSelectionDirty()
    {
        _isSelectionDirty = true;
        UpdateLayoutSubscription();

        if (_isReconcileQueued || !this.IsAttachedToVisualTree())
        {
            return;
        }

        _isReconcileQueued = true;
        Dispatcher.UIThread.Post(HandleQueuedReconcile, DispatcherPriority.Render);
    }

    private void HandleQueuedReconcile()
    {
        _isReconcileQueued = false;
        if (_isSelectionDirty && this.IsAttachedToVisualTree())
        {
            ReconcileSelection();
        }
    }

    private void ReconcileSelection()
    {
        _isSelectionDirty = false;

        var candidate = ResolveSingleVisibleAnchor();
        if (candidate is null)
        {
            DetachPressedAnchor();

            // Multi-select or detached host yields immediately; single-select clearing fades out.
            if (_selectedAnchors.Count > 1 || !_hasValidRect || !IsAnimationEnabled || MotionAssist.GetIsReducedMotion(this) || !IsHostVisible())
            {
                _activeAnchor = null;
                HideImmediately();
                return;
            }

            _activeAnchor = null;
            BeginFadeOut();
            return;
        }

        if (!TryGetAnchorGeometry(candidate, out var targetRect, out var targetRadius))
        {
            // Anchor has not been arranged yet; wait for the upcoming layout pass.
            _isSelectionDirty = true;
            return;
        }

        var previousAnchor = _activeAnchor;
        var hasPreviousRect = _hasValidRect && _indicator is { IsVisible: true } && _visibilityAlpha > AlphaEpsilon;
        _activeAnchor = candidate;
        AttachPressedAnchor(candidate);

        if (ReferenceEquals(previousAnchor, candidate))
        {
            if (_state == IndicatorState.Pinned)
            {
                ApplyPinnedGeometry(targetRect, targetRadius);
            }
            else if (_state == IndicatorState.Transitioning)
            {
                _targetRect = targetRect;
                _targetCornerRadius = targetRadius;
                _targetAlpha = 1.0;
            }
            else
            {
                EnterPinnedState(targetRect, targetRadius);
            }

            return;
        }

        var shouldAnimate =
            IsAnimationEnabled &&
            !MotionAssist.GetIsReducedMotion(this) &&
            _hasCompletedInitialLayout &&
            IsHostVisible() &&
            hasPreviousRect;

        if (!shouldAnimate)
        {
            EnterPinnedState(targetRect, targetRadius);
            return;
        }

        BeginTransition(targetRect, targetRadius);
    }

    private Control? ResolveSingleVisibleAnchor()
    {
        Control? visibleAnchor = null;

        foreach (var anchor in _selectedAnchors)
        {
            if (!anchor.IsAttachedToVisualTree() || !anchor.IsEffectivelyVisible)
            {
                continue;
            }

            if (visibleAnchor is not null)
            {
                // More than one visible anchor is selected (e.g. multi-select ListBox); yield cleanly.
                return null;
            }

            visibleAnchor = anchor;
        }

        return visibleAnchor;
    }

    private bool IsHostVisible() => IsVisible && _topLevel is not { IsVisible: false };

    private void EnterPinnedState(Rect rect, CornerRadius cornerRadius)
    {
        EnsureIndicatorLayer();

        _state = IndicatorState.Pinned;
        _lastFrameTime = null;
        _fromRect = rect;
        _targetRect = rect;
        _visualRect = rect;
        _fromCornerRadius = cornerRadius;
        _targetCornerRadius = cornerRadius;
        _hasValidRect = true;
        _visibilityAlpha = 1.0;
        _targetAlpha = 1.0;

        _leftSpring = new Spring1D(rect.Left);
        _topSpring = new Spring1D(rect.Top);
        _rightSpring = new Spring1D(rect.Right);
        _bottomSpring = new Spring1D(rect.Bottom);

        _indicator.MotionIntensity = 0.0;
        _indicator.SetMovingState(false);
        _indicator.Opacity = 1.0;
        _indicator.IsVisible = true;
        _indicator.CornerRadius = cornerRadius;
        _indicatorLayer.SetIndicatorRect(rect);
        UpdateLayoutSubscription();
    }

    private void ApplyPinnedGeometry(Rect rect, CornerRadius cornerRadius)
    {
        EnsureIndicatorLayer();

        var rectChanged = !RectsApproximatelyEqual(_visualRect, rect, LayoutSyncEpsilon);
        var radiusChanged = _targetCornerRadius != cornerRadius;

        if (!rectChanged && !radiusChanged && _indicator is { IsVisible: true, Opacity: >= 1.0 - AlphaEpsilon })
        {
            return;
        }

        _fromRect = rect;
        _targetRect = rect;
        _visualRect = rect;
        _fromCornerRadius = cornerRadius;
        _targetCornerRadius = cornerRadius;
        _hasValidRect = true;
        _visibilityAlpha = 1.0;
        _targetAlpha = 1.0;

        _leftSpring = new Spring1D(rect.Left);
        _topSpring = new Spring1D(rect.Top);
        _rightSpring = new Spring1D(rect.Right);
        _bottomSpring = new Spring1D(rect.Bottom);

        _indicator.Opacity = 1.0;
        _indicator.IsVisible = true;
        _indicator.CornerRadius = cornerRadius;
        _indicatorLayer.SetIndicatorRect(rect);
    }

    private void SyncPinnedLayout()
    {
        if (_activeAnchor is null)
        {
            return;
        }

        if (!TryGetAnchorGeometry(_activeAnchor, out var rect, out var cornerRadius))
        {
            return;
        }

        ApplyPinnedGeometry(rect, cornerRadius);
    }

    private void RefreshTransitionTarget()
    {
        if (_activeAnchor is null)
        {
            return;
        }

        if (!TryGetAnchorGeometry(_activeAnchor, out var rect, out var cornerRadius))
        {
            return;
        }

        _targetRect = rect;
        _targetCornerRadius = cornerRadius;
    }

    private void BeginTransition(Rect targetRect, CornerRadius targetRadius)
    {
        EnsureIndicatorLayer();

        var startRect = _hasValidRect ? _visualRect : targetRect;
        var startRadius = ClampCornerRadius(_indicator.CornerRadius, startRect);

        // Preserve live spring velocities when interrupting an in-flight transition so rapid
        // consecutive switches reverse smoothly with real momentum.
        if (_state != IndicatorState.Transitioning)
        {
            _leftSpring = new Spring1D(startRect.Left);
            _topSpring = new Spring1D(startRect.Top);
            _rightSpring = new Spring1D(startRect.Right);
            _bottomSpring = new Spring1D(startRect.Bottom);
        }

        _fromRect = startRect;
        _targetRect = targetRect;
        _fromCornerRadius = startRadius;
        _targetCornerRadius = targetRadius;
        _hasValidRect = true;
        _targetAlpha = 1.0;
        if (_visibilityAlpha <= AlphaEpsilon)
        {
            _visibilityAlpha = 1.0;
        }

        ConfigureEdgeSprings(startRect, targetRect);

        _state = IndicatorState.Transitioning;
        _lastFrameTime = null;
        _indicator.IsVisible = true;
        _indicator.SetMovingState(true);
        UpdateLayoutSubscription();
        RequestNextFrame();
    }

    private void BeginFadeOut()
    {
        if (_indicator is null)
        {
            HideImmediately();
            return;
        }

        _state = IndicatorState.FadingOut;
        _targetAlpha = 0.0;
        _lastFrameTime = null;
        _indicator.MotionIntensity = 0.0;
        _indicator.SetMovingState(false);
        UpdateLayoutSubscription();
        RequestNextFrame();
    }

    private void ConfigureEdgeSprings(Rect fromRect, Rect toRect)
    {
        var leadingStiffness = Math.Max(40.0, LeadingStiffness);
        var trailingStiffness = Math.Clamp(TrailingStiffness, 30.0, leadingStiffness);
        var baseDamping = Math.Clamp(DampingRatio, 0.35, 1.5);

        var dx = toRect.Center.X - fromRect.Center.X;
        var dy = toRect.Center.Y - fromRect.Center.Y;
        var avgWidth = Math.Max(16.0, (fromRect.Width + toRect.Width) * 0.5);
        var avgHeight = Math.Max(16.0, (fromRect.Height + toRect.Height) * 0.5);

        // Short adjacent hops stay crisp; longer leaps across multiple items relax damping slightly
        // so the elastic stretch-and-settle reads clearly without feeling loose.
        var normX = dx / avgWidth;
        var normY = dy / avgHeight;
        var normalizedDistance = Math.Sqrt(normX * normX + normY * normY);
        var hopFactor = Math.Clamp((normalizedDistance - 1.0) / 2.5, 0.0, 1.0);

        var leadingDamping = Math.Max(0.45, baseDamping - 0.08 * hopFactor);
        var trailingDamping = Math.Min(1.25, leadingDamping + 0.08);
        var neutralStiffness = (leadingStiffness + trailingStiffness) * 0.5;
        var neutralDamping = (leadingDamping + trailingDamping) * 0.5;

        if (dx > 0.5)
        {
            _rightStiffness = leadingStiffness;
            _rightDamping = leadingDamping;
            _leftStiffness = trailingStiffness;
            _leftDamping = trailingDamping;
        }
        else if (dx < -0.5)
        {
            _leftStiffness = leadingStiffness;
            _leftDamping = leadingDamping;
            _rightStiffness = trailingStiffness;
            _rightDamping = trailingDamping;
        }
        else
        {
            _leftStiffness = neutralStiffness;
            _rightStiffness = neutralStiffness;
            _leftDamping = neutralDamping;
            _rightDamping = neutralDamping;
        }

        if (dy > 0.5)
        {
            _bottomStiffness = leadingStiffness;
            _bottomDamping = leadingDamping;
            _topStiffness = trailingStiffness;
            _topDamping = trailingDamping;
        }
        else if (dy < -0.5)
        {
            _topStiffness = leadingStiffness;
            _topDamping = leadingDamping;
            _bottomStiffness = trailingStiffness;
            _bottomDamping = trailingDamping;
        }
        else
        {
            _topStiffness = neutralStiffness;
            _bottomStiffness = neutralStiffness;
            _topDamping = neutralDamping;
            _bottomDamping = neutralDamping;
        }
    }

    private void RequestNextFrame()
    {
        if (_isFrameRequested || _topLevel is null)
        {
            return;
        }

        _isFrameRequested = true;
        _topLevel.RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan timestamp)
    {
        _isFrameRequested = false;

        if (!this.IsAttachedToVisualTree() ||
            !IsHostVisible() ||
            _state is IndicatorState.Dormant or IndicatorState.Pinned)
        {
            _lastFrameTime = null;
            return;
        }

        var dt = _lastFrameTime.HasValue
            ? Math.Clamp((timestamp - _lastFrameTime.Value).TotalSeconds, MinFrameDeltaSeconds, MaxFrameDeltaSeconds)
            : 1.0 / 60.0;
        _lastFrameTime = timestamp;

        if (_state == IndicatorState.FadingOut)
        {
            StepFadeOut(dt);
            return;
        }

        StepTransition(dt);
    }

    private void StepFadeOut(double dt)
    {
        if (_indicator is null)
        {
            HideImmediately();
            return;
        }

        var decay = Math.Exp(-FadeRatePerSecond * dt);
        _visibilityAlpha = _targetAlpha + (_visibilityAlpha - _targetAlpha) * decay;

        if (_visibilityAlpha <= AlphaEpsilon)
        {
            HideImmediately();
            return;
        }

        _indicator.Opacity = _visibilityAlpha;
        RequestNextFrame();
    }

    private void StepTransition(double dt)
    {
        if (_indicator is null || _indicatorLayer is null)
        {
            HideImmediately();
            return;
        }

        // Keep the target rect fresh in case layout shifted slightly during flight (for example,
        // TabItem switching FontWeight to DemiBold or the window resizing mid-animation).
        RefreshTransitionTarget();

        _leftSpring.Step(_targetRect.Left, _leftStiffness, _leftDamping, dt);
        _topSpring.Step(_targetRect.Top, _topStiffness, _topDamping, dt);
        _rightSpring.Step(_targetRect.Right, _rightStiffness, _rightDamping, dt);
        _bottomSpring.Step(_targetRect.Bottom, _bottomStiffness, _bottomDamping, dt);

        if (Math.Abs(_targetAlpha - _visibilityAlpha) > AlphaEpsilon)
        {
            var decay = Math.Exp(-FadeRatePerSecond * dt);
            _visibilityAlpha = _targetAlpha + (_visibilityAlpha - _targetAlpha) * decay;
        }
        else
        {
            _visibilityAlpha = _targetAlpha;
        }

        var isSettled =
            _leftSpring.IsSettled(_targetRect.Left, PositionEpsilon, VelocityEpsilon) &&
            _topSpring.IsSettled(_targetRect.Top, PositionEpsilon, VelocityEpsilon) &&
            _rightSpring.IsSettled(_targetRect.Right, PositionEpsilon, VelocityEpsilon) &&
            _bottomSpring.IsSettled(_targetRect.Bottom, PositionEpsilon, VelocityEpsilon) &&
            Math.Abs(_targetAlpha - _visibilityAlpha) <= AlphaEpsilon;

        if (isSettled)
        {
            EnterPinnedState(_targetRect, _targetCornerRadius);
            return;
        }

        var visualRect = ComputeDeformedRect();
        var progress = ComputeTravelProgress(visualRect);
        var clampedTargetRadius = ClampCornerRadius(_targetCornerRadius, _targetRect);
        var animatedRadius = LerpCornerRadius(_fromCornerRadius, clampedTargetRadius, progress);
        var kineticIntensity = ComputeMotionIntensity();

        _visualRect = visualRect;
        _indicator.MotionIntensity = kineticIntensity;
        _indicator.Opacity = _visibilityAlpha;
        _indicator.CornerRadius = animatedRadius;
        _indicatorLayer.SetIndicatorRect(visualRect);

        RequestNextFrame();
    }

    private Rect ComputeDeformedRect()
    {
        var minWidth = Math.Min(4.0, Math.Max(0.0, _targetRect.Width));
        var minHeight = Math.Min(4.0, Math.Max(0.0, _targetRect.Height));

        var left = _leftSpring.Position;
        var right = _rightSpring.Position;
        var top = _topSpring.Position;
        var bottom = _bottomSpring.Position;

        if (right - left < minWidth)
        {
            var midX = (left + right) * 0.5;
            left = midX - minWidth * 0.5;
            right = midX + minWidth * 0.5;
        }

        if (bottom - top < minHeight)
        {
            var midY = (top + bottom) * 0.5;
            top = midY - minHeight * 0.5;
            bottom = midY + minHeight * 0.5;
        }

        var rawWidth = right - left;
        var rawHeight = bottom - top;
        var squashIntensity = Math.Clamp(SquashIntensity, 0.0, 0.6);

        if (squashIntensity <= 1e-4)
        {
            return ConstrainToTrackBounds(new Rect(left, top, rawWidth, rawHeight), minWidth, minHeight);
        }

        var centerX = (left + right) * 0.5;
        var centerY = (top + bottom) * 0.5;

        var totalDx = _targetRect.Center.X - _fromRect.Center.X;
        var totalDy = _targetRect.Center.Y - _fromRect.Center.Y;
        var progressX = Math.Abs(totalDx) > 1.0
            ? Math.Clamp((centerX - _fromRect.Center.X) / totalDx, 0.0, 1.0)
            : 1.0;
        var progressY = Math.Abs(totalDy) > 1.0
            ? Math.Clamp((centerY - _fromRect.Center.Y) / totalDy, 0.0, 1.0)
            : 1.0;

        var refWidth = Math.Max(1.0, Lerp(_fromRect.Width, _targetRect.Width, progressX));
        var refHeight = Math.Max(1.0, Lerp(_fromRect.Height, _targetRect.Height, progressY));

        var stretchX = rawWidth / refWidth;
        var stretchY = rawHeight / refHeight;

        var crossScaleY = Math.Clamp(Math.Pow(stretchX, -squashIntensity), MinCrossAxisSquash, MaxCrossAxisBulge);
        var crossScaleX = Math.Clamp(Math.Pow(stretchY, -squashIntensity), MinCrossAxisSquash, MaxCrossAxisBulge);

        var finalWidth = Math.Max(minWidth, rawWidth * crossScaleX);
        var finalHeight = Math.Max(minHeight, rawHeight * crossScaleY);

        var deformed = new Rect(
            centerX - finalWidth * 0.5,
            centerY - finalHeight * 0.5,
            finalWidth,
            finalHeight);

        return ConstrainToTrackBounds(deformed, minWidth, minHeight);
    }

    private Rect ConstrainToTrackBounds(Rect rect, double minWidth, double minHeight)
    {
        if (Bounds.Width <= LayoutSyncEpsilon || Bounds.Height <= LayoutSyncEpsilon)
        {
            return rect;
        }

        // Union the host bounds with the start and target rects so the soft wall never fights
        // an anchor that intentionally lies outside the host's nominal rect.
        var trackLeft = Math.Min(0.0, Math.Min(_fromRect.Left, _targetRect.Left));
        var trackTop = Math.Min(0.0, Math.Min(_fromRect.Top, _targetRect.Top));
        var trackRight = Math.Max(Bounds.Width, Math.Max(_fromRect.Right, _targetRect.Right));
        var trackBottom = Math.Max(Bounds.Height, Math.Max(_fromRect.Bottom, _targetRect.Bottom));

        var overflow = OverflowMargin;
        var left = SoftClampMin(rect.Left, trackLeft, Math.Max(0.0, overflow.Left));
        var top = SoftClampMin(rect.Top, trackTop, Math.Max(0.0, overflow.Top));
        var right = SoftClampMax(rect.Right, trackRight, Math.Max(0.0, overflow.Right));
        var bottom = SoftClampMax(rect.Bottom, trackBottom, Math.Max(0.0, overflow.Bottom));

        if (right - left < minWidth)
        {
            var midX = (left + right) * 0.5;
            left = midX - minWidth * 0.5;
            right = midX + minWidth * 0.5;
        }

        if (bottom - top < minHeight)
        {
            var midY = (top + bottom) * 0.5;
            top = midY - minHeight * 0.5;
            bottom = midY + minHeight * 0.5;
        }

        return new Rect(left, top, right - left, bottom - top);
    }

    private static double SoftClampMin(double value, double limit, double maxOverflow)
    {
        if (value >= limit)
        {
            return value;
        }

        if (maxOverflow <= 1e-4)
        {
            return limit;
        }

        var excess = limit - value;
        return limit - maxOverflow * Math.Tanh(excess / maxOverflow);
    }

    private static double SoftClampMax(double value, double limit, double maxOverflow)
    {
        if (value <= limit)
        {
            return value;
        }

        if (maxOverflow <= 1e-4)
        {
            return limit;
        }

        var excess = value - limit;
        return limit + maxOverflow * Math.Tanh(excess / maxOverflow);
    }

    private double ComputeTravelProgress(Rect currentRect)
    {
        var totalDx = _targetRect.Center.X - _fromRect.Center.X;
        var totalDy = _targetRect.Center.Y - _fromRect.Center.Y;
        var totalDistSq = totalDx * totalDx + totalDy * totalDy;

        if (totalDistSq <= 1.0)
        {
            return 1.0;
        }

        var currentDx = currentRect.Center.X - _fromRect.Center.X;
        var currentDy = currentRect.Center.Y - _fromRect.Center.Y;
        var projected = (currentDx * totalDx + currentDy * totalDy) / totalDistSq;
        return Math.Clamp(projected, 0.0, 1.0);
    }

    private double ComputeMotionIntensity()
    {
        var vx = (_leftSpring.Velocity + _rightSpring.Velocity) * 0.5;
        var vy = (_topSpring.Velocity + _bottomSpring.Velocity) * 0.5;
        var stretchRateX = Math.Abs(_rightSpring.Velocity - _leftSpring.Velocity);
        var stretchRateY = Math.Abs(_bottomSpring.Velocity - _topSpring.Velocity);
        var speed = Math.Sqrt(vx * vx + vy * vy) + 0.35 * (stretchRateX + stretchRateY);

        var normalized = Math.Clamp(speed / MotionVelocityScale, 0.0, 1.0);
        // Smoothstep response so kinetic optics fade cleanly to zero near rest.
        return normalized * normalized * (3.0 - 2.0 * normalized);
    }

    private void SnapToActiveAnchor()
    {
        if (_activeAnchor is not null && TryGetAnchorGeometry(_activeAnchor, out var rect, out var cornerRadius))
        {
            EnterPinnedState(rect, cornerRadius);
        }
        else
        {
            HideImmediately();
        }
    }

    private void HideImmediately()
    {
        _state = IndicatorState.Dormant;
        _lastFrameTime = null;
        _hasValidRect = false;
        _visibilityAlpha = 0.0;
        _targetAlpha = 0.0;

        if (_indicator is not null)
        {
            _indicator.MotionIntensity = 0.0;
            _indicator.SetMovingState(false);
            _indicator.SetPressedState(false);
            _indicator.Opacity = 0.0;
            _indicator.IsVisible = false;
        }

        UpdateLayoutSubscription();
    }

    private void ResetForHiddenHost()
    {
        _hasCompletedInitialLayout = false;
        _activeAnchor = null;
        DetachPressedAnchor();
        HideImmediately();
    }

    private void ResetToDormant()
    {
        _hasCompletedInitialLayout = false;
        _activeAnchor = null;
        _isSelectionDirty = false;
        _selectedAnchors.Clear();
        HideImmediately();
    }

    private void AttachPressedAnchor(Control anchor)
    {
        if (ReferenceEquals(_pressedAnchor, anchor))
        {
            return;
        }

        DetachPressedAnchor();
        _pressedAnchor = anchor;
        _pressedAnchor.AddHandler(PointerPressedEvent, HandleAnchorPointerPressed, handledEventsToo: true);
        _pressedAnchor.AddHandler(PointerReleasedEvent, HandleAnchorPointerReleased, handledEventsToo: true);
        _pressedAnchor.AddHandler(PointerCaptureLostEvent, HandleAnchorPointerCaptureLost, handledEventsToo: true);
    }

    private void DetachPressedAnchor()
    {
        if (_pressedAnchor is null)
        {
            return;
        }

        _pressedAnchor.RemoveHandler(PointerPressedEvent, HandleAnchorPointerPressed);
        _pressedAnchor.RemoveHandler(PointerReleasedEvent, HandleAnchorPointerReleased);
        _pressedAnchor.RemoveHandler(PointerCaptureLostEvent, HandleAnchorPointerCaptureLost);
        _pressedAnchor = null;
        _indicator?.SetPressedState(false);
    }

    private void HandleAnchorPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_state == IndicatorState.Pinned && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _indicator?.SetPressedState(true);
        }
    }

    private void HandleAnchorPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _indicator?.SetPressedState(false);
    }

    private void HandleAnchorPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _indicator?.SetPressedState(false);
    }

    private bool TryGetAnchorGeometry(Control anchor, out Rect rect, out CornerRadius cornerRadius)
    {
        rect = default;
        cornerRadius = default;

        var target = SelectionIndicator.GetTarget(anchor) ?? anchor;
        if (!target.IsAttachedToVisualTree())
        {
            return false;
        }

        var bounds = target.Bounds;
        if (bounds.Width <= LayoutSyncEpsilon || bounds.Height <= LayoutSyncEpsilon)
        {
            return false;
        }

        var transform = target.TransformToVisual(this);
        if (!transform.HasValue)
        {
            return false;
        }

        var matrix = transform.Value;
        var topLeft = matrix.Transform(default);
        var bottomRight = matrix.Transform(new Point(bounds.Width, bounds.Height));

        var left = Math.Min(topLeft.X, bottomRight.X);
        var top = Math.Min(topLeft.Y, bottomRight.Y);
        var width = Math.Abs(bottomRight.X - topLeft.X);
        var height = Math.Abs(bottomRight.Y - topLeft.Y);

        if (width <= LayoutSyncEpsilon || height <= LayoutSyncEpsilon)
        {
            return false;
        }

        rect = new Rect(left, top, width, height);
        cornerRadius = ResolveCornerRadius(anchor, target);
        return true;
    }

    private static CornerRadius ResolveCornerRadius(Control anchor, Control target)
    {
        if (SelectionIndicator.GetTargetCornerRadius(anchor) is { } explicitRadius)
        {
            return explicitRadius;
        }

        if (TryReadControlCornerRadius(target, out var targetRadius))
        {
            return targetRadius;
        }

        if (!ReferenceEquals(target, anchor) && TryReadControlCornerRadius(anchor, out var anchorRadius))
        {
            return anchorRadius;
        }

        return default;
    }

    private static bool TryReadControlCornerRadius(Control control, out CornerRadius cornerRadius)
    {
        switch (control)
        {
            case SmoothBorder smoothBorder:
                cornerRadius = smoothBorder.CornerRadius;
                return true;
            case Border border:
                cornerRadius = border.CornerRadius;
                return true;
            case TemplatedControl templatedControl:
                cornerRadius = templatedControl.CornerRadius;
                return true;
            default:
                cornerRadius = default;
                return false;
        }
    }

    private static CornerRadius ClampCornerRadius(CornerRadius radius, Rect rect)
    {
        var maxRadius = Math.Max(0.0, Math.Min(rect.Width, rect.Height) * 0.5);
        return new CornerRadius(
            Math.Clamp(radius.TopLeft, 0.0, maxRadius),
            Math.Clamp(radius.TopRight, 0.0, maxRadius),
            Math.Clamp(radius.BottomRight, 0.0, maxRadius),
            Math.Clamp(radius.BottomLeft, 0.0, maxRadius));
    }

    private static CornerRadius LerpCornerRadius(CornerRadius from, CornerRadius to, double t)
    {
        return new CornerRadius(
            Lerp(from.TopLeft, to.TopLeft, t),
            Lerp(from.TopRight, to.TopRight, t),
            Lerp(from.BottomRight, to.BottomRight, t),
            Lerp(from.BottomLeft, to.BottomLeft, t));
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static bool RectsApproximatelyEqual(Rect a, Rect b, double epsilon)
    {
        return Math.Abs(a.X - b.X) <= epsilon &&
            Math.Abs(a.Y - b.Y) <= epsilon &&
            Math.Abs(a.Width - b.Width) <= epsilon &&
            Math.Abs(a.Height - b.Height) <= epsilon;
    }

    private static bool SizesApproximatelyEqual(Size a, Size b, double epsilon)
    {
        return Math.Abs(a.Width - b.Width) <= epsilon &&
            Math.Abs(a.Height - b.Height) <= epsilon;
    }

    private enum IndicatorState
    {
        Dormant,
        Pinned,
        Transitioning,
        FadingOut,
    }

    /// <summary>
    /// Isolated single-child underlay layer so translation updates move via <see cref="TranslateTransform"/>
    /// without layout invalidation and size changes never invalidate the host's <see cref="Child"/>.
    /// </summary>
    private sealed class IndicatorLayer : Control
    {
        private readonly SelectionIndicator _indicator;
        private readonly TranslateTransform _transform = new();
        private Size _indicatorSize;

        public IndicatorLayer(SelectionIndicator indicator)
        {
            _indicator = indicator;
            _indicator.RenderTransform = _transform;
            IsHitTestVisible = false;
            ClipToBounds = false;

            LogicalChildren.Add(_indicator);
            VisualChildren.Add(_indicator);
        }

        public void SetIndicatorRect(Rect rect)
        {
            if (Math.Abs(_transform.X - rect.X) > 0.01)
            {
                _transform.X = rect.X;
            }

            if (Math.Abs(_transform.Y - rect.Y) > 0.01)
            {
                _transform.Y = rect.Y;
            }

            if (SizesApproximatelyEqual(_indicatorSize, rect.Size, 0.01) &&
                SizesApproximatelyEqual(_indicator.Bounds.Size, rect.Size, 0.01))
            {
                return;
            }

            _indicatorSize = rect.Size;
            InvalidateArrange();
        }

        protected override Size MeasureOverride(Size availableSize) => default;

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (_indicatorSize is not { Width: > 0, Height: > 0 })
            {
                return finalSize;
            }

            _indicator.Measure(_indicatorSize);
            _indicator.Arrange(new Rect(_indicatorSize));
            return finalSize;
        }
    }

    /// <summary>
    /// Analytical 1D damped harmonic oscillator for framerate-independent spring motion.
    /// </summary>
    private struct Spring1D
    {
        public double Position { get; private set; }

        public double Velocity { get; private set; }

        public Spring1D(double initialPosition)
        {
            Position = initialPosition;
            Velocity = 0.0;
        }

        public void Step(double target, double stiffness, double dampingRatio, double dt)
        {
            var displacement = Position - target;
            var omega = Math.Sqrt(stiffness);

            if (dampingRatio < 1.0 - 1e-4)
            {
                // Underdamped harmonic oscillation with exponential decay.
                var omegaD = omega * Math.Sqrt(1.0 - dampingRatio * dampingRatio);
                var decay = Math.Exp(-dampingRatio * omega * dt);
                var cos = Math.Cos(omegaD * dt);
                var sin = Math.Sin(omegaD * dt);
                var b = (Velocity + dampingRatio * omega * displacement) / omegaD;

                Position = target + decay * (displacement * cos + b * sin);
                Velocity = decay * (
                    (b * omegaD - displacement * dampingRatio * omega) * cos -
                    (displacement * omegaD + b * dampingRatio * omega) * sin);
            }
            else if (dampingRatio <= 1.0 + 1e-4)
            {
                // Critically damped decay.
                var decay = Math.Exp(-omega * dt);
                var b = Velocity + omega * displacement;

                Position = target + decay * (displacement + b * dt);
                Velocity = decay * (b - omega * (displacement + b * dt));
            }
            else
            {
                // Overdamped dual-exponential decay.
                var alpha = omega * Math.Sqrt(dampingRatio * dampingRatio - 1.0);
                var r1 = -dampingRatio * omega + alpha;
                var r2 = -dampingRatio * omega - alpha;
                var c1 = (Velocity - r2 * displacement) / (r1 - r2);
                var c2 = displacement - c1;
                var e1 = Math.Exp(r1 * dt);
                var e2 = Math.Exp(r2 * dt);

                Position = target + c1 * e1 + c2 * e2;
                Velocity = c1 * r1 * e1 + c2 * r2 * e2;
            }
        }

        public readonly bool IsSettled(double target, double positionEpsilon, double velocityEpsilon)
        {
            return Math.Abs(Position - target) <= positionEpsilon &&
                Math.Abs(Velocity) <= velocityEpsilon;
        }
    }
}
