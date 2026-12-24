using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Media;

namespace ShadUI;

/// <summary>
/// A NavigationView contains a ListBox for selecting pages and a ContentControl for displaying the selected page.
/// It displays as a multi-column when there is enough space, and as a single-column with a hamburger menu when space is limited.
/// </summary>
[PseudoClasses(":compact", ":split", ":root", ":detail", ":transitioning")]
[TemplatePart(SplitContainerPartName, typeof(Grid), IsRequired = true)]
[TemplatePart(PaneRootPartName, typeof(DockPanel), IsRequired = true)]
[TemplatePart(PaneBodyPartName, typeof(Control))]
[TemplatePart(ContentRootPartName, typeof(Control), IsRequired = true)]
[TemplatePart(ContentBodyPartName, typeof(Control))]
[TemplatePart(ContentContainerPartName, typeof(TransitioningContentControl), IsRequired = true)]
public class NavigationView : TemplatedControl
{
    private const string SplitContainerPartName = "PART_SplitContainer";
    private const string PaneRootPartName = "PART_PaneRoot";
    private const string PaneBodyPartName = "PART_PaneBody";
    private const string ContentRootPartName = "PART_ContentRoot";
    private const string ContentBodyPartName = "PART_ContentBody";
    private const string ContentContainerPartName = "PART_ContentContainer";
    private static readonly TimeSpan CompactNavigationDuration = TimeSpan.FromMilliseconds(240);
    private static readonly Easing CompactNavigationEasing = new CubicEaseInOut();

    /// <summary>
    /// Defines the <see cref="SelectedItem"/> property.
    /// </summary>
    public static readonly StyledProperty<object?> SelectedItemProperty =
        AvaloniaProperty.Register<NavigationView, object?>(nameof(SelectedItem));

    /// <summary>
    /// Gets or sets the currently selected item in the navigation pane.
    /// </summary>
    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ContentTemplate"/> property.
    /// </summary>
    public static readonly StyledProperty<IDataTemplate?> ContentTemplateProperty =
        AvaloniaProperty.Register<NavigationView, IDataTemplate?>(nameof(ContentTemplate));

    /// <summary>
    /// Gets or sets the content template for the content area.
    /// </summary>
    public IDataTemplate? ContentTemplate
    {
        get => GetValue(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="EmptyContent"/> property.
    /// </summary>
    public static readonly StyledProperty<object?> EmptyContentProperty =
        AvaloniaProperty.Register<NavigationView, object?>(nameof(EmptyContent));

    /// <summary>
    /// Gets or sets the content when no item is selected in the navigation pane.
    /// </summary>
    public object? EmptyContent
    {
        get => GetValue(EmptyContentProperty);
        set => SetValue(EmptyContentProperty, value);
    }

    public static readonly StyledProperty<GridLength> PaneWidthProperty =
        AvaloniaProperty.Register<NavigationView, GridLength>(nameof(PaneWidth), new GridLength(320d, GridUnitType.Pixel));

    public GridLength PaneWidth
    {
        get => GetValue(PaneWidthProperty);
        set => SetValue(PaneWidthProperty, value);
    }

    public static readonly StyledProperty<double> HeaderMaxWidthProperty =
        AvaloniaProperty.Register<NavigationView, double>(nameof(HeaderMaxWidth), double.PositiveInfinity);

    public double HeaderMaxWidth
    {
        get => GetValue(HeaderMaxWidthProperty);
        set => SetValue(HeaderMaxWidthProperty, value);
    }

    public static readonly StyledProperty<Thickness> HeaderPaddingProperty =
        AvaloniaProperty.Register<NavigationView, Thickness>(nameof(HeaderPadding));

    public Thickness HeaderPadding
    {
        get => GetValue(HeaderPaddingProperty);
        set => SetValue(HeaderPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Spacing"/> property.
    /// </summary>
    public static readonly StyledProperty<GridLength> SpacingProperty =
        AvaloniaProperty.Register<NavigationView, GridLength>(nameof(Spacing), new GridLength(16d, GridUnitType.Pixel));

    /// <summary>
    /// Gets or sets the spacing between pane and content area.
    /// </summary>
    public GridLength Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CompactThreshold"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CompactThresholdProperty =
        AvaloniaProperty.Register<NavigationView, double>(nameof(CompactThreshold), 800d);

    /// <summary>
    /// Gets or sets the width threshold below which the NavigationView enters compact mode.
    /// </summary>
    public double CompactThreshold
    {
        get => GetValue(CompactThresholdProperty);
        set => SetValue(CompactThresholdProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsCompact"/> property.
    /// </summary>
    public static readonly DirectProperty<NavigationView, bool> IsCompactProperty =
        AvaloniaProperty.RegisterDirect<NavigationView, bool>(nameof(IsCompact), o => o.IsCompact);

    /// <summary>
    /// Gets a value indicating whether the NavigationView is in compact mode.
    /// </summary>
    public bool IsCompact
    {
        get;
        private set => SetAndRaise(IsCompactProperty, ref field, value);
    }

    /// <summary>
    /// Defines the <see cref="PaneHeader"/> property.
    /// </summary>
    public static readonly StyledProperty<object?> PaneHeaderProperty =
        AvaloniaProperty.Register<NavigationView, object?>(nameof(PaneHeader));

    /// <summary>
    /// Gets or sets the header content for the navigation pane.
    /// </summary>
    public object? PaneHeader
    {
        get => GetValue(PaneHeaderProperty);
        set => SetValue(PaneHeaderProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="PaneHeaderTemplate"/> property.
    /// </summary>
    public static readonly StyledProperty<IDataTemplate?> PaneHeaderTemplateProperty =
        AvaloniaProperty.Register<NavigationView, IDataTemplate?>(nameof(PaneHeaderTemplate));

    /// <summary>
    /// Gets or sets the data template for the navigation pane header.
    /// </summary>
    public IDataTemplate? PaneHeaderTemplate
    {
        get => GetValue(PaneHeaderTemplateProperty);
        set => SetValue(PaneHeaderTemplateProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="PaneContent"/> property.
    /// </summary>
    public static readonly StyledProperty<object?> PaneContentProperty =
        AvaloniaProperty.Register<NavigationView, object?>(nameof(PaneContent));

    /// <summary>
    /// Gets or sets the content for the navigation pane.
    /// </summary>
    public object? PaneContent
    {
        get => GetValue(PaneContentProperty);
        set => SetValue(PaneContentProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Header"/> property.
    /// </summary>
    public static readonly StyledProperty<object?> HeaderProperty =
        AvaloniaProperty.Register<NavigationView, object?>(nameof(Header));

    /// <summary>
    /// Gets or sets the header content for the NavigationView.
    /// </summary>
    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="HeaderTemplate"/> property.
    /// </summary>
    public static readonly StyledProperty<IDataTemplate?> HeaderTemplateProperty =
        AvaloniaProperty.Register<NavigationView, IDataTemplate?>(nameof(HeaderTemplate));

    /// <summary>
    /// Gets or sets the data template for the NavigationView header.
    /// </summary>
    public IDataTemplate? HeaderTemplate
    {
        get => GetValue(HeaderTemplateProperty);
        set => SetValue(HeaderTemplateProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="PageTransition"/> property.
    /// </summary>
    public static readonly StyledProperty<IPageTransition?> PageTransitionProperty =
        AvaloniaProperty.Register<NavigationView, IPageTransition?>(nameof(PageTransition));

    /// <summary>
    /// Gets or sets the page transition animation used when navigating between pages.
    /// </summary>
    public IPageTransition? PageTransition
    {
        get => GetValue(PageTransitionProperty);
        set => SetValue(PageTransitionProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CompactPageTransition"/> property.
    /// </summary>
    public static readonly StyledProperty<IPageTransition?> CompactPageTransitionProperty =
        AvaloniaProperty.Register<NavigationView, IPageTransition?>(nameof(CompactPageTransition));

    /// <summary>
    /// Gets or sets the page transition animation used when navigating between pages in compact mode.
    /// </summary>
    public IPageTransition? CompactPageTransition
    {
        get => GetValue(CompactPageTransitionProperty);
        set => SetValue(CompactPageTransitionProperty, value);
    }

    private Grid? _splitContainer;
    private DockPanel? _paneRoot;
    private Control? _paneBody;
    private Control? _contentRoot;
    private Control? _contentBody;
    private TransitioningContentControl? _contentContainer;
    private TransitionSurfaceLayer? _transitionSurfaceLayer;
    private TranslateTransform? _paneTransitionTransform;
    private TranslateTransform? _contentTransitionTransform;
    private CacheMode? _originalPaneCacheMode;
    private CacheMode? _originalContentCacheMode;
    private Rect _lastPaneClipRect;
    private bool _hasPaneClip;
    private Rect _lastContentClipRect;
    private double _lastContentClipRadius;
    private bool _hasContentClip;
    private double _transitionTopLeftRadius;
    private double _transitionBorderLeft;
    private double _transitionBorderTop;
    private bool _isTransitionActive;
    private Control? _activeCompactRoot;
    private TopLevel? _topLevel;
    private CompactAnimationState? _compactAnimation;
    private bool _clearSelectionAfterCompactBack;
    private int _layoutStateVersion;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _topLevel = TopLevel.GetTopLevel(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelCompactTransition();
        EndPageTransition();
        _topLevel = null;

        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);

        if (e.WidthChanged)
        {
            IsCompact = e.NewSize.Width < CompactThreshold;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsCompactProperty || change.Property == SelectedItemProperty)
        {
            UpdateLayoutState();
        }
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        _splitContainer = e.NameScope.Find<Grid>(SplitContainerPartName);
        _paneRoot = e.NameScope.Find<DockPanel>(PaneRootPartName);
        _paneBody = e.NameScope.Find<Control>(PaneBodyPartName);
        _contentRoot = e.NameScope.Find<Control>(ContentRootPartName);
        _contentBody = e.NameScope.Find<Control>(ContentBodyPartName);
        _contentContainer = e.NameScope.Find<TransitioningContentControl>(ContentContainerPartName);
        _transitionSurfaceLayer = null;

        if (_splitContainer is not null)
        {
            _splitContainer.ColumnDefinitions.Clear();
            _splitContainer.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    [!ColumnDefinition.WidthProperty] = this[!PaneWidthProperty]
                });
            _splitContainer.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    [!ColumnDefinition.WidthProperty] = this[!SpacingProperty]
                });
            _splitContainer.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = new GridLength(1, GridUnitType.Star)
                });

            // Insert a dormant single-child surface layer between the pane and content root so
            // split-page transitions can smoothly move a single rounded backdrop without double
            // alpha stacking or re-laying out page content.
            _transitionSurfaceLayer = new TransitionSurfaceLayer();
            Grid.SetColumn(_transitionSurfaceLayer, 0);
            Grid.SetColumnSpan(_transitionSurfaceLayer, 3);
            var insertIndex = _contentRoot is not null
                ? _splitContainer.Children.IndexOf(_contentRoot)
                : _splitContainer.Children.Count;
            if (insertIndex < 0)
            {
                insertIndex = _splitContainer.Children.Count;
            }

            _splitContainer.Children.Insert(insertIndex, _transitionSurfaceLayer);
        }

        UpdateLayoutState();
    }

    private void UpdateLayoutState()
    {
        if (_splitContainer is null || _paneRoot is null || _contentRoot is null) return;

        var version = ++_layoutStateVersion;
        var wasCompact = _activeCompactRoot is not null;
        var previousCompactRoot = _activeCompactRoot;

        if (_isTransitionActive && IsCompact)
        {
            EndPageTransition();
        }

        CancelCompactTransition();
        ResetRootVisualState(_paneRoot);
        ResetRootVisualState(_contentRoot);

        PseudoClasses.Set(":compact", IsCompact);
        PseudoClasses.Set(":split", !IsCompact);
        PseudoClasses.Set(":root", IsCompact && SelectedItem is null);
        PseudoClasses.Set(":detail", IsCompact && SelectedItem is not null);

        _splitContainer.IsVisible = true;

        if (IsCompact)
        {
            _contentContainer?.PageTransition = null;

            ConfigureCompactRoot(_paneRoot);
            ConfigureCompactRoot(_contentRoot);

            var targetRoot = SelectedItem is not null ? _contentRoot : _paneRoot;
            var fromRoot = previousCompactRoot is not null && previousCompactRoot != targetRoot ? previousCompactRoot : null;

            _activeCompactRoot = targetRoot;

            if (wasCompact && fromRoot is not null)
            {
                StartCompactTransition(_paneRoot, _contentRoot, SelectedItem is not null, version);
            }
            else
            {
                ApplyCompactTarget(targetRoot);
            }
        }
        else
        {
            _activeCompactRoot = null;

            ConfigureSplitRoot(_paneRoot, 0);
            ConfigureSplitRoot(_contentRoot, 2);

            _contentContainer?.PageTransition = PageTransition;
            _paneRoot.IsVisible = true;
            _contentRoot.IsVisible = true;
        }
    }

    private void StartCompactTransition(DockPanel paneRoot, Control contentRoot, bool forward, int version)
    {
        _topLevel ??= TopLevel.GetTopLevel(this);

        paneRoot.IsVisible = true;
        paneRoot.IsHitTestVisible = false;
        contentRoot.IsVisible = true;
        contentRoot.IsHitTestVisible = false;
        paneRoot.ZIndex = 0;
        contentRoot.ZIndex = 1;

        var distance = GetCompactTransitionDistance();
        var paneOffset = -distance * 0.25d;
        var paneTransform = new TranslateTransform(forward ? 0d : paneOffset, 0d);
        var contentTransform = new TranslateTransform(forward ? distance : 0d, 0d);

        paneRoot.RenderTransform = paneTransform;
        contentRoot.RenderTransform = contentTransform;

        _compactAnimation = new CompactAnimationState(
            paneRoot,
            contentRoot,
            paneTransform,
            contentTransform,
            version,
            forward,
            forward ? 0d : paneOffset,
            forward ? paneOffset : 0d,
            forward ? distance : 0d,
            forward ? 0d : distance);

        if (_topLevel is { } topLevel && !MotionAssist.GetIsReducedMotion(this))
        {
            topLevel.RequestAnimationFrame(OnCompactAnimationTick);
            return;
        }

        CompleteCompactTransition(_compactAnimation);
    }

    private double GetCompactTransitionDistance()
    {
        if (_splitContainer is null) return 1d;

        var width = _splitContainer.Bounds.Width;
        return width > 0d ? width : 1d;
    }

    private void OnCompactAnimationTick(TimeSpan time)
    {
        var animation = _compactAnimation;
        if (animation is null || animation.IsCancelled || animation.Version != _layoutStateVersion)
        {
            return;
        }

        animation.StartTime ??= time;

        var elapsed = time - animation.StartTime.Value;
        var rawProgress = elapsed.TotalMilliseconds / CompactNavigationDuration.TotalMilliseconds;
        var progress = Math.Clamp(rawProgress, 0d, 1d);
        var easedProgress = CompactNavigationEasing.Ease(progress);

        animation.PaneTransform.X = Lerp(animation.PaneFrom, animation.PaneTo, easedProgress);
        animation.ContentTransform.X = Lerp(animation.ContentFrom, animation.ContentTo, easedProgress);

        if (progress >= 1d)
        {
            CompleteCompactTransition(animation);
            return;
        }

        if (_topLevel is { } topLevel)
        {
            topLevel.RequestAnimationFrame(OnCompactAnimationTick);
            return;
        }

        CompleteCompactTransition(animation);
    }

    private void CompleteCompactTransition(CompactAnimationState animation)
    {
        if (!ReferenceEquals(_compactAnimation, animation) || animation.IsCancelled)
        {
            return;
        }

        _compactAnimation = null;

        var targetRoot = animation.Forward ? animation.ContentRoot : animation.PaneRoot;
        ResetRootVisualState(animation.PaneRoot);
        ResetRootVisualState(animation.ContentRoot);
        ApplyCompactTarget(targetRoot);

        if (_clearSelectionAfterCompactBack && !animation.Forward)
        {
            _clearSelectionAfterCompactBack = false;
            SelectedItem = null;
        }
    }

    private static double Lerp(double from, double to, double progress)
    {
        return from + ((to - from) * progress);
    }

    private void ApplyCompactTarget(Control targetRoot)
    {
        if (_paneRoot is null || _contentRoot is null) return;

        _paneRoot.IsVisible = ReferenceEquals(targetRoot, _paneRoot);
        _contentRoot.IsVisible = ReferenceEquals(targetRoot, _contentRoot);
        _paneRoot.IsHitTestVisible = _paneRoot.IsVisible;
        _contentRoot.IsHitTestVisible = _contentRoot.IsVisible;
        _paneRoot.ZIndex = ReferenceEquals(targetRoot, _paneRoot) ? 1 : 0;
        _contentRoot.ZIndex = ReferenceEquals(targetRoot, _contentRoot) ? 1 : 0;
    }

    private static void ConfigureSplitRoot(Control root, int column)
    {
        Grid.SetColumn(root, column);
        Grid.SetColumnSpan(root, 1);
        root.IsHitTestVisible = true;
        root.ZIndex = 0;
    }

    private static void ConfigureCompactRoot(Control root)
    {
        Grid.SetColumn(root, 0);
        Grid.SetColumnSpan(root, 3);
    }

    private static void ResetRootVisualState(Control root)
    {
        root.Opacity = 1d;
        root.RenderTransform = null;
        root.IsHitTestVisible = true;
        root.ZIndex = 0;
    }

    private void CancelCompactTransition()
    {
        _clearSelectionAfterCompactBack = false;

        if (_compactAnimation is null) return;

        _compactAnimation.IsCancelled = true;
        _compactAnimation = null;
    }

    public void GoBack()
    {
        if (IsCompact && SelectedItem is not null && _paneRoot is not null && _contentRoot is not null)
        {
            var version = ++_layoutStateVersion;

            CancelCompactTransition();
            ResetRootVisualState(_paneRoot);
            ResetRootVisualState(_contentRoot);
            ConfigureCompactRoot(_paneRoot);
            ConfigureCompactRoot(_contentRoot);

            _activeCompactRoot = _paneRoot;
            _clearSelectionAfterCompactBack = true;

            StartCompactTransition(_paneRoot, _contentRoot, false, version);
            return;
        }

        SelectedItem = null;
    }

    internal bool IsSplitTransitionReady =>
        !IsCompact &&
        _splitContainer is { Bounds: { Width: > 1d, Height: > 1d } } &&
        _paneRoot is not null &&
        _contentRoot is { Bounds.Width: > 0d } &&
        _transitionSurfaceLayer is not null;

    internal double GetSplitWidth() => _splitContainer?.Bounds.Width ?? 0d;

    internal double GetSplitHeight() => _splitContainer?.Bounds.Height ?? 0d;

    internal double GetDividerOffset() => _contentRoot?.Bounds.Left ?? 0d;

    internal void BeginPageTransition(bool showSurface, bool useBitmapCache)
    {
        if (_splitContainer is null || _paneRoot is null || _contentRoot is null || _transitionSurfaceLayer is null)
        {
            return;
        }

        if (_isTransitionActive)
        {
            EndPageTransition();
        }

        if (_contentRoot is SmoothBorder contentSurface)
        {
            _transitionTopLeftRadius = Math.Max(0d, contentSurface.CornerRadius.TopLeft);
            _transitionBorderLeft = Math.Max(0d, contentSurface.BorderThickness.Left);
            _transitionBorderTop = Math.Max(0d, contentSurface.BorderThickness.Top);

            if (showSurface)
            {
                _transitionSurfaceLayer.SyncAppearanceFrom(contentSurface);
                _transitionSurfaceLayer.PrepareSurface(_splitContainer.Bounds.Width, _splitContainer.Bounds.Height);
            }
        }
        else
        {
            _transitionTopLeftRadius = 0d;
            _transitionBorderLeft = 0d;
            _transitionBorderTop = 0d;
        }

        _hasPaneClip = false;
        _hasContentClip = false;
        _isTransitionActive = true;
        PseudoClasses.Set(":transitioning", true);
        _transitionSurfaceLayer.IsVisible = showSurface;

        // Place hardware-scissor RectangleGeometry clips on the outer clip hosts (`_paneRoot` and
        // `_contentRoot`) and optional BitmapCache + TranslateTransform + Opacity on their inner
        // body children. Note: assign a fresh RectangleGeometry instance per frame in Update*,
        // because mutating RectangleGeometry.Rect in place does not notify Visual.ClipProperty on
        // the compositor.
        _paneTransitionTransform = new TranslateTransform();
        _paneRoot.IsHitTestVisible = false;

        var paneBody = _paneBody ?? _paneRoot;
        paneBody.RenderTransform = _paneTransitionTransform;
        _originalPaneCacheMode = paneBody.CacheMode;
        if (useBitmapCache && _paneBody is not null)
        {
            paneBody.CacheMode = CreateTransitionBitmapCache();
        }

        _contentTransitionTransform = new TranslateTransform();
        _contentRoot.IsHitTestVisible = false;

        var contentBody = _contentBody ?? _contentRoot;
        contentBody.RenderTransform = _contentTransitionTransform;
        _originalContentCacheMode = contentBody.CacheMode;
        if (useBitmapCache && _contentBody is not null)
        {
            contentBody.CacheMode = CreateTransitionBitmapCache();
        }
    }

    internal void UpdateTransitionSurface(double dividerX)
    {
        if (_splitContainer is null || _transitionSurfaceLayer is null || !_transitionSurfaceLayer.IsVisible)
        {
            return;
        }

        var splitWidth = _splitContainer.Bounds.Width;
        var clampedX = Math.Clamp(dividerX, 0d, splitWidth);
        _transitionSurfaceLayer.SetDividerOffset(clampedX, splitWidth);
    }

    internal void UpdatePaneTransition(double clipWidth, double opacity, double translateX)
    {
        if (_paneRoot is null || _paneTransitionTransform is null)
        {
            return;
        }

        var paneHeight = Math.Max(_paneRoot.Bounds.Height, GetSplitHeight());
        var localWidth = Math.Max(0d, clipWidth);

        if (_paneBody is not null)
        {
            // Clip is on `_paneRoot`, transform + opacity are on `_paneBody`.
            var paneClipRect = new Rect(0d, 0d, localWidth, paneHeight);
            if (!_hasPaneClip || !RectsClose(_lastPaneClipRect, paneClipRect, 0.05d))
            {
                _paneRoot.Clip = new RectangleGeometry(paneClipRect);
                _lastPaneClipRect = paneClipRect;
                _hasPaneClip = true;
            }

            _paneTransitionTransform.X = translateX;
            _paneBody.Opacity = Math.Clamp(opacity, 0d, 1d);
        }
        else
        {
            var paneClipRect = new Rect(-translateX, 0d, localWidth, paneHeight);
            if (!_hasPaneClip || !RectsClose(_lastPaneClipRect, paneClipRect, 0.05d))
            {
                _paneRoot.Clip = new RectangleGeometry(paneClipRect);
                _lastPaneClipRect = paneClipRect;
                _hasPaneClip = true;
            }

            _paneTransitionTransform.X = translateX;
            _paneRoot.Opacity = Math.Clamp(opacity, 0d, 1d);
        }
    }

    internal void UpdateContentTransition(double dividerX, double opacity, double translateX)
    {
        if (_splitContainer is null || _contentRoot is null || _contentTransitionTransform is null)
        {
            return;
        }

        var splitWidth = _splitContainer.Bounds.Width;
        var splitHeight = _splitContainer.Bounds.Height;
        var clampedDividerX = Math.Clamp(dividerX, 0d, splitWidth);
        var clipWidth = Math.Max(0d, splitWidth - clampedDividerX);
        var localClipLeft = clampedDividerX - _contentRoot.Bounds.Left;

        // Use a native rounded RectangleGeometry extended past the right/bottom edges by `r` so
        // only the top-left corner is rounded while staying on Skia's fast GPU clipRRect path
        // (no StreamGeometry path mask) and keeping full-bleed backgrounds (e.g. RadialGlow)
        // cleanly inside the moving card border.
        var r = Math.Clamp(_transitionTopLeftRadius, 0d, Math.Min(clipWidth, splitHeight) * 0.5);
        var insetLeft = localClipLeft + _transitionBorderLeft;
        var insetTop = _transitionBorderTop;
        var insetWidth = Math.Max(0d, clipWidth - _transitionBorderLeft);
        var insetHeight = Math.Max(0d, splitHeight - _transitionBorderTop);
        var effectiveRadius = r > 0.1d ? r : 0d;
        var contentClipRect = effectiveRadius > 0d
            ? new Rect(insetLeft, insetTop, insetWidth + effectiveRadius, insetHeight + effectiveRadius)
            : new Rect(insetLeft, insetTop, insetWidth, insetHeight);

        if (!_hasContentClip ||
            Math.Abs(_lastContentClipRadius - effectiveRadius) > 0.05d ||
            !RectsClose(_lastContentClipRect, contentClipRect, 0.05d))
        {
            _contentRoot.Clip = effectiveRadius > 0d
                ? new RectangleGeometry(contentClipRect, effectiveRadius, effectiveRadius)
                : new RectangleGeometry(contentClipRect);
            _lastContentClipRect = contentClipRect;
            _lastContentClipRadius = effectiveRadius;
            _hasContentClip = true;
        }

        var contentBody = _contentBody ?? _contentRoot;
        _contentTransitionTransform.X = translateX;
        contentBody.Opacity = Math.Clamp(opacity, 0d, 1d);
    }

    internal void EndPageTransition()
    {
        if (!_isTransitionActive)
        {
            return;
        }

        _isTransitionActive = false;
        _hasPaneClip = false;
        _hasContentClip = false;
        PseudoClasses.Set(":transitioning", false);
        _transitionSurfaceLayer?.Reset();

        if (_paneRoot is not null)
        {
            _paneRoot.Clip = null;
            _paneRoot.Opacity = 1d;
            _paneRoot.IsHitTestVisible = !IsCompact || ReferenceEquals(_activeCompactRoot, _paneRoot);
        }

        if (_paneBody is not null)
        {
            _paneBody.CacheMode = _originalPaneCacheMode;
            _paneBody.RenderTransform = null;
            _paneBody.Opacity = 1d;
        }
        else if (_paneRoot is not null)
        {
            _paneRoot.CacheMode = _originalPaneCacheMode;
            _paneRoot.RenderTransform = null;
        }

        if (_contentRoot is not null)
        {
            _contentRoot.Clip = null;
            _contentRoot.Opacity = 1d;
            _contentRoot.IsHitTestVisible = !IsCompact || ReferenceEquals(_activeCompactRoot, _contentRoot);
        }

        if (_contentBody is not null)
        {
            _contentBody.CacheMode = _originalContentCacheMode;
            _contentBody.RenderTransform = null;
            _contentBody.Opacity = 1d;
        }
        else if (_contentRoot is not null)
        {
            _contentRoot.CacheMode = _originalContentCacheMode;
            _contentRoot.RenderTransform = null;
        }

        _originalPaneCacheMode = null;
        _originalContentCacheMode = null;
        _paneTransitionTransform = null;
        _contentTransitionTransform = null;
    }

    internal static BitmapCache CreateTransitionBitmapCache() =>
        new()
        {
            RenderAtScale = 1d,
            SnapsToDevicePixels = false,
            EnableClearType = false,
        };

    private static bool RectsClose(Rect a, Rect b, double epsilon)
    {
        return Math.Abs(a.X - b.X) <= epsilon &&
            Math.Abs(a.Y - b.Y) <= epsilon &&
            Math.Abs(a.Width - b.Width) <= epsilon &&
            Math.Abs(a.Height - b.Height) <= epsilon;
    }

    /// <summary>
    /// Isolated single-child surface layer arranged once per transition at a fixed width and moved
    /// exclusively via <see cref="TranslateTransform"/> so <see cref="SmoothBorder"/> never rebuilds
    /// its continuous-corner geometry or invalidates layout during animation frames.
    /// </summary>
    private sealed class TransitionSurfaceLayer : Control
    {
        private const double OvershootWidthBuffer = 128d;

        private readonly SmoothBorder _surface;
        private readonly TranslateTransform _transform = new();
        private Size _surfaceSize;

        public TransitionSurfaceLayer()
        {
            IsVisible = false;
            IsHitTestVisible = false;
            ClipToBounds = false;

            _surface = new SmoothBorder
            {
                IsHitTestVisible = false,
                ClipToBounds = false,
                RenderTransform = _transform,
            };

            LogicalChildren.Add(_surface);
            VisualChildren.Add(_surface);
        }

        public void SyncAppearanceFrom(SmoothBorder source)
        {
            _surface.Background = source.Background;
            _surface.BorderBrush = source.BorderBrush;
            _surface.BorderThickness = source.BorderThickness;
            _surface.CornerRadius = source.CornerRadius;
            _surface.CornerSmoothing = source.CornerSmoothing;
            _surface.BoxShadow = source.BoxShadow;
        }

        public void PrepareSurface(double splitWidth, double splitHeight)
        {
            var targetSize = new Size(Math.Max(0d, splitWidth) + OvershootWidthBuffer, Math.Max(0d, splitHeight));
            if (Math.Abs(_surfaceSize.Width - targetSize.Width) > 0.5d ||
                Math.Abs(_surfaceSize.Height - targetSize.Height) > 0.5d)
            {
                _surfaceSize = targetSize;
                InvalidateArrange();
            }

            _surface.IsVisible = true;
        }

        public void SetDividerOffset(double dividerX, double splitWidth)
        {
            var isVisible = splitWidth - dividerX > 0.5d;
            if (_surface.IsVisible != isVisible)
            {
                _surface.IsVisible = isVisible;
            }

            if (isVisible && Math.Abs(_transform.X - dividerX) > 0.05d)
            {
                _transform.X = dividerX;
            }
        }

        public void Reset()
        {
            IsVisible = false;
            _surface.IsVisible = false;
            _transform.X = 0d;
        }

        protected override Size MeasureOverride(Size availableSize) => default;

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (_surfaceSize is not { Width: > 0d, Height: > 0d })
            {
                return finalSize;
            }

            _surface.Measure(_surfaceSize);
            _surface.Arrange(new Rect(_surfaceSize));
            return finalSize;
        }
    }

    private sealed class CompactAnimationState(
        DockPanel paneRoot,
        Control contentRoot,
        TranslateTransform paneTransform,
        TranslateTransform contentTransform,
        int version,
        bool forward,
        double paneFrom,
        double paneTo,
        double contentFrom,
        double contentTo
    )
    {
        public DockPanel PaneRoot { get; } = paneRoot;

        public Control ContentRoot { get; } = contentRoot;

        public TranslateTransform PaneTransform { get; } = paneTransform;

        public TranslateTransform ContentTransform { get; } = contentTransform;

        public int Version { get; } = version;

        public bool Forward { get; } = forward;

        public double PaneFrom { get; } = paneFrom;

        public double PaneTo { get; } = paneTo;

        public double ContentFrom { get; } = contentFrom;

        public double ContentTo { get; } = contentTo;

        public TimeSpan? StartTime { get; set; }

        public bool IsCancelled { get; set; }
    }
}