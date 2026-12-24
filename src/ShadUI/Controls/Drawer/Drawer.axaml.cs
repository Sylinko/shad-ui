using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace ShadUI;

/// <summary>
/// A versatile drawer control that can be placed on any edge of its parent container.
/// Supports inline (push) and overlay (float) display modes, with customizable splitter
/// and overlay backdrop.
/// </summary>
/// <remarks>
/// <para>
/// The drawer provides two display modes:
/// <list type="bullet">
/// <item><see cref="DrawerDisplayMode.Inline"/>: The drawer pushes the main content aside, sharing the available space.</item>
/// <item><see cref="DrawerDisplayMode.Overlay"/>: The drawer overlays on top of the main content.</item>
/// </list>
/// </para>
/// <para>
/// In overlay mode, when <see cref="OverlayBrush"/> is set, a semi-transparent backdrop is rendered
/// behind the drawer and clicking the backdrop will close the drawer.
/// When <see cref="OverlayBrush"/> is <c>null</c>, no backdrop is rendered and pointer events
/// pass through to the underlying content.
/// </para>
/// <para>
/// <see cref="DrawerWidth"/> and <see cref="DrawerHeight"/> are bindable properties that represent
/// the logical drawer size for the current orientation. They persist across open/close cycles,
/// making them suitable for saving user preferences. When the splitter is dragged, these properties
/// are automatically updated to reflect the new size.
/// </para>
/// <para>
/// The splitter appearance can be fully customized via <see cref="SplitterTheme"/>, and works in
/// both <see cref="DrawerDisplayMode.Inline"/> and <see cref="DrawerDisplayMode.Overlay"/> modes.
/// </para>
/// </remarks>
[PseudoClasses(":opened", ":closed", ":left", ":right", ":top", ":bottom", ":inline", ":overlay")]
[TemplatePart(LayoutGridPartName, typeof(Grid), IsRequired = true)]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter), IsRequired = true)]
[TemplatePart(SplitterPartName, typeof(Thumb), IsRequired = true)]
[TemplatePart(OverlayBackdropPartName, typeof(Border), IsRequired = true)]
[TemplatePart(OverlayTitleBarPartName, typeof(Border), IsRequired = false)]
[TemplatePart(DrawerBorderPartName, typeof(Border), IsRequired = true)]
[TemplatePart(DrawerPresenterPartName, typeof(ContentPresenter), IsRequired = true)]
public class Drawer : ContentControl
{
    private const string LayoutGridPartName = "PART_LayoutGrid";
    private const string ContentPresenterPartName = "PART_ContentPresenter";
    private const string SplitterPartName = "PART_Splitter";
    private const string OverlayBackdropPartName = "PART_OverlayBackdrop";
    private const string OverlayTitleBarPartName = "PART_OverlayTitleBar";
    private const string DrawerBorderPartName = "PART_DrawerBorder";
    private const string DrawerPresenterPartName = "PART_DrawerPresenter";

    private static readonly CubicEaseOut DefaultEasing = new();
    private static readonly Cursor HorizontalResizeCursor = new(StandardCursorType.SizeWestEast);
    private static readonly Cursor VerticalResizeCursor = new(StandardCursorType.SizeNorthSouth);

    #region Template Parts

    private Grid? _layoutGrid;
    private ContentPresenter? _contentPresenter;
    private Thumb? _splitter;
    private Border? _overlayBackdrop;
    private Border? _overlayTitleBar;
    private Border? _drawerBorder;

    #endregion

    #region Animation & Grid State

    private TopLevel? _topLevel;
    private bool _isAttachedToVisualTree;
    private bool _isAnimating;
    private bool _frameRequested;
    private TimeSpan? _animationStartedAt;

    private double _slideProgress;
    private double _dockProgress;
    private double _backdropProgress;
    private double _currentVisualSize;

    private double _fromSlideProgress;
    private double _fromDockProgress;
    private double _fromBackdropProgress;
    private double _fromVisualSize;

    private double _targetSlideProgress;
    private double _targetDockProgress;
    private double _targetBackdropProgress;
    private double _targetVisualSize;

    private ColumnDefinition? _drawerColumn;
    private ColumnDefinition? _splitterColumn;
    private ColumnDefinition? _contentColumn;
    private RowDefinition? _drawerRow;
    private RowDefinition? _splitterRow;
    private RowDefinition? _contentRow;

    private bool _isDraggingSplitter;
    private bool _wasOpenedAtDragStart;
    private Point _dragStartPointInGrid;
    private double _dragStartSize;

    #endregion

    #region Properties

    /// <summary>
    /// Defines the <see cref="DrawerContent"/> property.
    /// </summary>
    public static readonly StyledProperty<object?> DrawerContentProperty =
        AvaloniaProperty.Register<Drawer, object?>(nameof(DrawerContent));

    /// <summary>
    /// Gets or sets the content of the drawer.
    /// </summary>
    public object? DrawerContent
    {
        get => GetValue(DrawerContentProperty);
        set => SetValue(DrawerContentProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DrawerContentTemplate"/> property.
    /// </summary>
    public static readonly StyledProperty<IDataTemplate?> DrawerContentTemplateProperty =
        AvaloniaProperty.Register<Drawer, IDataTemplate?>(nameof(DrawerContentTemplate));

    /// <summary>
    /// Gets or sets the data template used to display the content of the drawer.
    /// </summary>
    public IDataTemplate? DrawerContentTemplate
    {
        get => GetValue(DrawerContentTemplateProperty);
        set => SetValue(DrawerContentTemplateProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsOpened"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsOpenedProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(IsOpened));

    /// <summary>
    /// Gets or sets a value indicating whether the drawer is open.
    /// </summary>
    public bool IsOpened
    {
        get => GetValue(IsOpenedProperty);
        set => SetValue(IsOpenedProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Placement"/> property.
    /// </summary>
    public static readonly StyledProperty<DrawerPlacement> PlacementProperty =
        AvaloniaProperty.Register<Drawer, DrawerPlacement>(nameof(Placement), DrawerPlacement.Right);

    /// <summary>
    /// Gets or sets the edge of the parent container where the drawer should appear.
    /// </summary>
    public DrawerPlacement Placement
    {
        get => GetValue(PlacementProperty);
        set => SetValue(PlacementProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DisplayMode"/> property.
    /// </summary>
    public static readonly StyledProperty<DrawerDisplayMode> DisplayModeProperty =
        AvaloniaProperty.Register<Drawer, DrawerDisplayMode>(nameof(DisplayMode));

    /// <summary>
    /// Gets or sets how the drawer content is displayed relative to the main content.
    /// </summary>
    public DrawerDisplayMode DisplayMode
    {
        get => GetValue(DisplayModeProperty);
        set => SetValue(DisplayModeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="OverlayBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> OverlayBrushProperty =
        AvaloniaProperty.Register<Drawer, IBrush?>(nameof(OverlayBrush));

    /// <summary>
    /// Gets or sets the brush used for the overlay backdrop behind the drawer.
    /// When set to a non-null value in overlay mode, a backdrop is rendered behind the drawer
    /// and clicking the backdrop will close the drawer.
    /// When set to <c>null</c>, no backdrop is rendered and pointer events pass through
    /// to the underlying content.
    /// </summary>
    public IBrush? OverlayBrush
    {
        get => GetValue(OverlayBrushProperty);
        set => SetValue(OverlayBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DrawerWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> DrawerWidthProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(DrawerWidth), 300d);

    /// <summary>
    /// Gets or sets the width of the drawer when <see cref="Placement"/> is
    /// <see cref="DrawerPlacement.Left"/> or <see cref="DrawerPlacement.Right"/>.
    /// This value is bindable and persists across open/close cycles, making it suitable
    /// for saving user preferences. The value represents the logical drawer width
    /// for the current orientation, not the real-time rendered width.
    /// When the splitter is dragged, this property is automatically updated.
    /// </summary>
    public double DrawerWidth
    {
        get => GetValue(DrawerWidthProperty);
        set => SetValue(DrawerWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DrawerHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> DrawerHeightProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(DrawerHeight), 300d);

    /// <summary>
    /// Gets or sets the height of the drawer when <see cref="Placement"/> is
    /// <see cref="DrawerPlacement.Top"/> or <see cref="DrawerPlacement.Bottom"/>.
    /// This value is bindable and persists across open/close cycles, making it suitable
    /// for saving user preferences. The value represents the logical drawer height
    /// for the current orientation, not the real-time rendered height.
    /// When the splitter is dragged, this property is automatically updated.
    /// </summary>
    public double DrawerHeight
    {
        get => GetValue(DrawerHeightProperty);
        set => SetValue(DrawerHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DrawerMinWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> DrawerMinWidthProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(DrawerMinWidth));

    /// <summary>
    /// Gets or sets the minimum width of the drawer when <see cref="Placement"/> is
    /// <see cref="DrawerPlacement.Left"/> or <see cref="DrawerPlacement.Right"/>.
    /// </summary>
    public double DrawerMinWidth
    {
        get => GetValue(DrawerMinWidthProperty);
        set => SetValue(DrawerMinWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DrawerMaxWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> DrawerMaxWidthProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(DrawerMaxWidth), double.PositiveInfinity);

    /// <summary>
    /// Gets or sets the maximum width of the drawer when <see cref="Placement"/> is
    /// <see cref="DrawerPlacement.Left"/> or <see cref="DrawerPlacement.Right"/>.
    /// </summary>
    public double DrawerMaxWidth
    {
        get => GetValue(DrawerMaxWidthProperty);
        set => SetValue(DrawerMaxWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DrawerMinHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> DrawerMinHeightProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(DrawerMinHeight));

    /// <summary>
    /// Gets or sets the minimum height of the drawer when <see cref="Placement"/> is
    /// <see cref="DrawerPlacement.Top"/> or <see cref="DrawerPlacement.Bottom"/>.
    /// </summary>
    public double DrawerMinHeight
    {
        get => GetValue(DrawerMinHeightProperty);
        set => SetValue(DrawerMinHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DrawerMaxHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> DrawerMaxHeightProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(DrawerMaxHeight), double.PositiveInfinity);

    /// <summary>
    /// Gets or sets the maximum height of the drawer when <see cref="Placement"/> is
    /// <see cref="DrawerPlacement.Top"/> or <see cref="DrawerPlacement.Bottom"/>.
    /// </summary>
    public double DrawerMaxHeight
    {
        get => GetValue(DrawerMaxHeightProperty);
        set => SetValue(DrawerMaxHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SplitterTheme"/> property.
    /// </summary>
    public static readonly StyledProperty<ControlTheme?> SplitterThemeProperty =
        AvaloniaProperty.Register<Drawer, ControlTheme?>(nameof(SplitterTheme));

    /// <summary>
    /// Gets or sets the template used to render the splitter between the main content and the drawer.
    /// This allows full customization of the splitter's visual appearance while preserving drag resizing
    /// in both <see cref="DrawerDisplayMode.Inline"/> and <see cref="DrawerDisplayMode.Overlay"/> modes.
    /// </summary>
    public ControlTheme? SplitterTheme
    {
        get => GetValue(SplitterThemeProperty);
        set => SetValue(SplitterThemeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SplitterSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> SplitterSizeProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(SplitterSize), 4d);

    /// <summary>
    /// Gets or sets the thickness of the splitter in device-independent pixels.
    /// For left/right placement, this is the splitter width.
    /// For top/bottom placement, this is the splitter height.
    /// </summary>
    public double SplitterSize
    {
        get => GetValue(SplitterSizeProperty);
        set => SetValue(SplitterSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BoxShadow"/> property.
    /// </summary>
    public static readonly StyledProperty<BoxShadow> BoxShadowProperty =
        AvaloniaProperty.Register<Drawer, BoxShadow>(nameof(BoxShadow));

    /// <summary>
    /// Gets or sets the box shadow applied to the overlay drawer border.
    /// </summary>
    public BoxShadow BoxShadow
    {
        get => GetValue(BoxShadowProperty);
        set => SetValue(BoxShadowProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CanAutoCollapse"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> CanAutoCollapseProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(CanAutoCollapse), true);

    /// <summary>
    /// Gets or sets a value indicating whether the drawer can be automatically collapsed
    /// when the user drags the splitter below <see cref="CollapseThreshold"/>.
    /// When <c>true</c>, dragging the splitter so that the drawer size falls below
    /// <see cref="CollapseThreshold"/> will set <see cref="IsOpened"/> to <c>false</c>.
    /// When <c>false</c>, the drawer size is clamped to the minimum and cannot be
    /// collapsed via the splitter.
    /// </summary>
    public bool CanAutoCollapse
    {
        get => GetValue(CanAutoCollapseProperty);
        set => SetValue(CanAutoCollapseProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CollapseThreshold"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CollapseThresholdProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(CollapseThreshold), 20d);

    /// <summary>
    /// Gets or sets the size threshold (in device-independent pixels) below which
    /// the drawer will auto-collapse when <see cref="CanAutoCollapse"/> is <c>true</c>.
    /// The drawer only collapses when the user drags the splitter so that the drawer
    /// size falls below this value, providing a "snap-to-close" feel near zero.
    /// Defaults to 20.
    /// </summary>
    public double CollapseThreshold
    {
        get => GetValue(CollapseThresholdProperty);
        set => SetValue(CollapseThresholdProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ShowSplitterWhenCollapsed"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> ShowSplitterWhenCollapsedProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(ShowSplitterWhenCollapsed));

    /// <summary>
    /// Gets or sets a value indicating whether the splitter remains visible when the drawer
    /// is collapsed (<see cref="IsOpened"/> is <c>false</c>).
    /// When <c>true</c>, the splitter is always visible, allowing the user to drag it
    /// to re-open the drawer.
    /// When <c>false</c>, the splitter is hidden when the drawer is closed.
    /// </summary>
    public bool ShowSplitterWhenCollapsed
    {
        get => GetValue(ShowSplitterWhenCollapsedProperty);
        set => SetValue(ShowSplitterWhenCollapsedProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AnimationDuration"/> property.
    /// </summary>
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty =
        AvaloniaProperty.Register<Drawer, TimeSpan>(nameof(AnimationDuration), TimeSpan.FromMilliseconds(220));

    /// <summary>
    /// Gets or sets the duration used to animate open, close, and display-mode transitions.
    /// Set to <see cref="TimeSpan.Zero"/> to disable transitions.
    /// </summary>
    public TimeSpan AnimationDuration
    {
        get => GetValue(AnimationDurationProperty);
        set => SetValue(AnimationDurationProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CloseOnBackdropClick"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> CloseOnBackdropClickProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(CloseOnBackdropClick), true);

    /// <summary>
    /// Gets or sets a value indicating whether clicking the overlay backdrop closes the drawer.
    /// </summary>
    public bool CloseOnBackdropClick
    {
        get => GetValue(CloseOnBackdropClickProperty);
        set => SetValue(CloseOnBackdropClickProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="OverlayEdgeMargin"/> property.
    /// </summary>
    public static readonly StyledProperty<double> OverlayEdgeMarginProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(OverlayEdgeMargin), 56d);

    /// <summary>
    /// Gets or sets the minimum opposite-edge margin (in device-independent pixels) preserved
    /// in <see cref="DrawerDisplayMode.Overlay"/> mode when the host is wide enough to show a backdrop strip.
    /// </summary>
    public double OverlayEdgeMargin
    {
        get => GetValue(OverlayEdgeMarginProperty);
        set => SetValue(OverlayEdgeMarginProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="OverlayFullWidthThreshold"/> property.
    /// </summary>
    public static readonly StyledProperty<double> OverlayFullWidthThresholdProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(OverlayFullWidthThreshold), 360d);

    /// <summary>
    /// Gets or sets the host dimension threshold (in device-independent pixels) below which
    /// <see cref="DrawerDisplayMode.Overlay"/> mode expands to fill the full host span.
    /// </summary>
    public double OverlayFullWidthThreshold
    {
        get => GetValue(OverlayFullWidthThresholdProperty);
        set => SetValue(OverlayFullWidthThresholdProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="OverlayTitleBarHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> OverlayTitleBarHeightProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(OverlayTitleBarHeight));

    /// <summary>
    /// Gets or sets the height (in device-independent pixels) of the transparent draggable
    /// title-bar strip at the top of the overlay backdrop. Presses inside this strip drag the host
    /// window natively instead of dismissing the overlay drawer.
    /// </summary>
    public double OverlayTitleBarHeight
    {
        get => GetValue(OverlayTitleBarHeightProperty);
        set => SetValue(OverlayTitleBarHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsResizable"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsResizableProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(IsResizable), true);

    /// <summary>
    /// Gets or sets a value indicating whether the user can drag the splitter to resize the drawer.
    /// </summary>
    public bool IsResizable
    {
        get => GetValue(IsResizableProperty);
        set => SetValue(IsResizableProperty, value);
    }

    #endregion

    #region Template Application

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttachedToVisualTree = true;
        AttachTopLevel(TopLevel.GetTopLevel(this));
        if (_layoutGrid is not null)
        {
            SnapToTargetState();
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttachedToVisualTree = false;
        AttachTopLevel(null);
        SnapToTargetState();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        CleanupParts();

        _layoutGrid = e.NameScope.Find<Grid>(LayoutGridPartName);
        _contentPresenter = e.NameScope.Find<ContentPresenter>(ContentPresenterPartName);
        _splitter = e.NameScope.Find<Thumb>(SplitterPartName);
        _overlayBackdrop = e.NameScope.Find<Border>(OverlayBackdropPartName);
        _overlayTitleBar = e.NameScope.Find<Border>(OverlayTitleBarPartName);
        _drawerBorder = e.NameScope.Find<Border>(DrawerBorderPartName);

        if (_overlayBackdrop is not null)
        {
            _overlayBackdrop.PointerPressed += OnOverlayBackdropPointerPressed;
        }

        if (_splitter is not null)
        {
            _splitter.AddHandler(PointerPressedEvent, OnSplitterPointerPressed, RoutingStrategies.Bubble, handledEventsToo: true);
            _splitter.AddHandler(PointerMovedEvent, OnSplitterPointerMoved, RoutingStrategies.Bubble, handledEventsToo: true);
            _splitter.AddHandler(PointerReleasedEvent, OnSplitterPointerReleased, RoutingStrategies.Bubble, handledEventsToo: true);
            _splitter.PointerCaptureLost += OnSplitterPointerCaptureLost;
        }

        UpdatePseudoClasses();
        RebuildGridLayout();
        SnapToTargetState();
    }

    private void CleanupParts()
    {
        _isAnimating = false;
        _isDraggingSplitter = false;
        _animationStartedAt = null;

        if (_overlayBackdrop is not null)
        {
            _overlayBackdrop.PointerPressed -= OnOverlayBackdropPointerPressed;
        }

        if (_splitter is not null)
        {
            _splitter.RemoveHandler(PointerPressedEvent, OnSplitterPointerPressed);
            _splitter.RemoveHandler(PointerMovedEvent, OnSplitterPointerMoved);
            _splitter.RemoveHandler(PointerReleasedEvent, OnSplitterPointerReleased);
            _splitter.PointerCaptureLost -= OnSplitterPointerCaptureLost;
        }

        _overlayTitleBar = null;
    }

    private void AttachTopLevel(TopLevel? topLevel)
    {
        if (ReferenceEquals(_topLevel, topLevel))
        {
            return;
        }

        if (_topLevel is not null)
        {
            _topLevel.PropertyChanged -= HandleTopLevelPropertyChanged;
        }

        _topLevel = topLevel;

        if (_topLevel is not null)
        {
            _topLevel.PropertyChanged += HandleTopLevelPropertyChanged;
        }
    }

    private void HandleTopLevelPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty && _topLevel is { IsVisible: false })
        {
            SnapToTargetState();
        }
    }

    #endregion

    #region Property Changes

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == MotionAssist.IsReducedMotionProperty)
        {
            if (change.NewValue is true && _isAnimating)
            {
                SnapToTargetState();
            }

            return;
        }

        switch (change.Property.Name)
        {
            case nameof(IsOpened):
            case nameof(DisplayMode):
            {
                if (change.Property == DisplayModeProperty)
                {
                    _isDraggingSplitter = false;
                }

                UpdatePseudoClasses();
                TransitionToCurrentState(animate: !_isDraggingSplitter);
                break;
            }
            case nameof(Placement):
            {
                _isDraggingSplitter = false;
                UpdatePseudoClasses();
                RebuildGridLayout();
                SnapToTargetState();
                break;
            }
            case nameof(OverlayBrush):
            {
                TransitionToCurrentState(animate: true);
                break;
            }
            case nameof(OverlayTitleBarHeight):
            case nameof(CloseOnBackdropClick):
            {
                ApplyBackdropState();
                break;
            }
            case nameof(DrawerWidth):
            case nameof(DrawerHeight):
            case nameof(DrawerMinWidth):
            case nameof(DrawerMaxWidth):
            case nameof(DrawerMinHeight):
            case nameof(DrawerMaxHeight):
            case nameof(OverlayEdgeMargin):
            case nameof(OverlayFullWidthThreshold):
            case nameof(Bounds):
            {
                RefreshVisualSizeTarget();
                break;
            }
            case nameof(SplitterTheme):
            case nameof(SplitterSize):
            case nameof(ShowSplitterWhenCollapsed):
            case nameof(IsResizable):
            {
                ApplyCurrentState();
                break;
            }
            case nameof(CanAutoCollapse):
            {
                if (!_isAnimating)
                {
                    ApplyGridTrackSizes(GetEffectiveInlineSize(), isInlineSteadyOpen: DisplayMode == DrawerDisplayMode.Inline && IsOpened);
                }
                break;
            }
        }
    }

    #endregion

    #region Layout & RAF Animation

    private bool IsHorizontal => Placement is DrawerPlacement.Left or DrawerPlacement.Right;

    private void UpdatePseudoClasses()
    {
        var isOpened = IsOpened;
        PseudoClasses.Set(":opened", isOpened);
        PseudoClasses.Set(":closed", !isOpened);

        var placement = Placement;
        PseudoClasses.Set(":left", placement == DrawerPlacement.Left);
        PseudoClasses.Set(":right", placement == DrawerPlacement.Right);
        PseudoClasses.Set(":top", placement == DrawerPlacement.Top);
        PseudoClasses.Set(":bottom", placement == DrawerPlacement.Bottom);

        var displayMode = DisplayMode;
        PseudoClasses.Set(":inline", displayMode == DrawerDisplayMode.Inline);
        PseudoClasses.Set(":overlay", displayMode == DrawerDisplayMode.Overlay);
    }

    /// <summary>
    /// Builds the unified 3-track grid once per template application or placement change.
    /// Switching between Inline and Overlay never destroys or recreates columns or rows.
    /// </summary>
    private void RebuildGridLayout()
    {
        if (_layoutGrid is null)
        {
            return;
        }

        if (IsHorizontal)
        {
            _layoutGrid.RowDefinitions = [new RowDefinition(GridLength.Star)];

            _drawerColumn = new ColumnDefinition();
            _splitterColumn = new ColumnDefinition(GridLength.Auto);
            _contentColumn = new ColumnDefinition(GridLength.Star);

            var isLeft = Placement == DrawerPlacement.Left;
            _layoutGrid.ColumnDefinitions = isLeft
                ? [_drawerColumn, _splitterColumn, _contentColumn]
                : [_contentColumn, _splitterColumn, _drawerColumn];

            SetGridPosition(_contentPresenter, isLeft ? 2 : 0, 0);
            SetGridPosition(_splitter, 1, 0);
            SetGridPosition(_overlayBackdrop, 0, 0, columnSpan: 3);

            _drawerRow = null;
            _splitterRow = null;
            _contentRow = null;
        }
        else
        {
            _layoutGrid.ColumnDefinitions = [new ColumnDefinition(GridLength.Star)];

            _drawerRow = new RowDefinition();
            _splitterRow = new RowDefinition(GridLength.Auto);
            _contentRow = new RowDefinition(GridLength.Star);

            var isTop = Placement == DrawerPlacement.Top;
            _layoutGrid.RowDefinitions = isTop
                ? [_drawerRow, _splitterRow, _contentRow]
                : [_contentRow, _splitterRow, _drawerRow];

            SetGridPosition(_contentPresenter, 0, isTop ? 2 : 0);
            SetGridPosition(_splitter, 0, 1);
            SetGridPosition(_overlayBackdrop, 0, 0, rowSpan: 3);

            _drawerColumn = null;
            _splitterColumn = null;
            _contentColumn = null;
        }
    }

    private static void SetGridPosition(Control? control, int column, int row, int columnSpan = 1, int rowSpan = 1)
    {
        if (control is null)
        {
            return;
        }

        Grid.SetColumn(control, column);
        Grid.SetRow(control, row);
        Grid.SetColumnSpan(control, columnSpan);
        Grid.SetRowSpan(control, rowSpan);
    }

    private double GetHostAxisSize()
    {
        var size = IsHorizontal ? Bounds.Width : Bounds.Height;
        return double.IsFinite(size) && size > 0d ? size : double.NaN;
    }

    private double GetEffectiveInlineSize()
    {
        var min = IsHorizontal ? DrawerMinWidth : DrawerMinHeight;
        var max = Math.Max(min, IsHorizontal ? DrawerMaxWidth : DrawerMaxHeight);
        var raw = IsHorizontal ? DrawerWidth : DrawerHeight;
        return Math.Clamp(raw, min, max);
    }

    private bool IsOverlayFullWidthForced(out double hostSize, out double overlayMax)
    {
        hostSize = GetHostAxisSize();
        var min = IsHorizontal ? DrawerMinWidth : DrawerMinHeight;
        var max = Math.Max(min, IsHorizontal ? DrawerMaxWidth : DrawerMaxHeight);

        if (!double.IsFinite(hostSize))
        {
            overlayMax = max;
            return false;
        }

        var edgeMargin = Math.Max(0d, OverlayEdgeMargin);
        var fullThreshold = Math.Max(0d, OverlayFullWidthThreshold);
        if (hostSize < fullThreshold || hostSize - edgeMargin < min)
        {
            overlayMax = hostSize;
            return true;
        }

        overlayMax = Math.Min(max, Math.Max(min, hostSize - edgeMargin));
        return false;
    }

    private double GetEffectiveOverlaySize()
    {
        if (IsOverlayFullWidthForced(out var hostSize, out var overlayMax))
        {
            return hostSize;
        }

        if (!double.IsFinite(hostSize))
        {
            return GetEffectiveInlineSize();
        }

        var min = IsHorizontal ? DrawerMinWidth : DrawerMinHeight;
        var raw = IsHorizontal ? DrawerWidth : DrawerHeight;
        return Math.Clamp(raw, Math.Min(min, overlayMax), overlayMax);
    }

    private double GetEffectiveTargetVisualSize() =>
        DisplayMode == DrawerDisplayMode.Overlay ? GetEffectiveOverlaySize() : GetEffectiveInlineSize();

    private void ComputeTargets(
        out double targetSlide,
        out double targetDock,
        out double targetBackdrop,
        out double targetVisualSize)
    {
        targetSlide = IsOpened ? 1d : 0d;
        targetDock = DisplayMode == DrawerDisplayMode.Inline && IsOpened ? 1d : 0d;
        targetBackdrop = DisplayMode == DrawerDisplayMode.Overlay && IsOpened && OverlayBrush is not null ? 1d : 0d;
        targetVisualSize = GetEffectiveTargetVisualSize();
    }

    private void RefreshVisualSizeTarget()
    {
        if (_layoutGrid is null)
        {
            return;
        }

        var targetVisualSize = GetEffectiveTargetVisualSize();
        if (_isAnimating)
        {
            _targetVisualSize = targetVisualSize;
            ApplyCurrentState();
            return;
        }

        _currentVisualSize = _fromVisualSize = _targetVisualSize = targetVisualSize;
        ApplyCurrentState();
    }

    private void SnapToTargetState() => TransitionToCurrentState(animate: false);

    private void TransitionToCurrentState(bool animate)
    {
        if (_layoutGrid is null)
        {
            return;
        }

        ComputeTargets(out var targetSlide, out var targetDock, out var targetBackdrop, out var targetVisualSize);

        if (!animate ||
            MotionAssist.GetIsReducedMotion(this) ||
            !_isAttachedToVisualTree ||
            !IsEffectivelyVisible ||
            _topLevel is not { IsVisible: true } ||
            AnimationDuration <= TimeSpan.Zero)
        {
            _isAnimating = false;
            _animationStartedAt = null;
            _slideProgress = _fromSlideProgress = _targetSlideProgress = targetSlide;
            _dockProgress = _fromDockProgress = _targetDockProgress = targetDock;
            _backdropProgress = _fromBackdropProgress = _targetBackdropProgress = targetBackdrop;
            _currentVisualSize = _fromVisualSize = _targetVisualSize = targetVisualSize;
            ApplyCurrentState();
            return;
        }

        var hasDelta =
            Math.Abs(_slideProgress - targetSlide) > 0.001d ||
            Math.Abs(_dockProgress - targetDock) > 0.001d ||
            Math.Abs(_backdropProgress - targetBackdrop) > 0.001d ||
            Math.Abs(_currentVisualSize - targetVisualSize) > 0.5d;

        if (!hasDelta)
        {
            _isAnimating = false;
            _animationStartedAt = null;
            _slideProgress = _fromSlideProgress = _targetSlideProgress = targetSlide;
            _dockProgress = _fromDockProgress = _targetDockProgress = targetDock;
            _backdropProgress = _fromBackdropProgress = _targetBackdropProgress = targetBackdrop;
            _currentVisualSize = _fromVisualSize = _targetVisualSize = targetVisualSize;
            ApplyCurrentState();
            return;
        }

        _fromSlideProgress = _slideProgress;
        _fromDockProgress = _dockProgress;
        _fromBackdropProgress = _backdropProgress;
        _fromVisualSize = _currentVisualSize > 0d ? _currentVisualSize : targetVisualSize;

        _targetSlideProgress = targetSlide;
        _targetDockProgress = targetDock;
        _targetBackdropProgress = targetBackdrop;
        _targetVisualSize = targetVisualSize;

        _animationStartedAt = null;
        _isAnimating = true;
        ApplyCurrentState();
        RequestAnimationFrame();
    }

    private void RequestAnimationFrame()
    {
        if (!_isAnimating || _frameRequested || _topLevel is null)
        {
            return;
        }

        _frameRequested = true;
        _topLevel.RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan time)
    {
        _frameRequested = false;
        if (!_isAnimating)
        {
            return;
        }

        if (MotionAssist.GetIsReducedMotion(this) ||
            !_isAttachedToVisualTree ||
            !IsEffectivelyVisible ||
            _topLevel is not { IsVisible: true } ||
            AnimationDuration <= TimeSpan.Zero)
        {
            SnapToTargetState();
            return;
        }

        _animationStartedAt ??= time;
        var durationSeconds = AnimationDuration.TotalSeconds;
        var progress = durationSeconds > 0d
            ? Math.Clamp((time - _animationStartedAt.Value).TotalSeconds / durationSeconds, 0d, 1d)
            : 1d;
        var eased = Math.Clamp(DefaultEasing.Ease(progress), 0d, 1d);

        _slideProgress = _fromSlideProgress + (_targetSlideProgress - _fromSlideProgress) * eased;
        _dockProgress = _fromDockProgress + (_targetDockProgress - _fromDockProgress) * eased;
        _backdropProgress = _fromBackdropProgress + (_targetBackdropProgress - _fromBackdropProgress) * eased;
        _currentVisualSize = _fromVisualSize + (_targetVisualSize - _fromVisualSize) * eased;

        if (progress >= 1d)
        {
            _slideProgress = _targetSlideProgress;
            _dockProgress = _targetDockProgress;
            _backdropProgress = _targetBackdropProgress;
            _currentVisualSize = _targetVisualSize;
            _isAnimating = false;
            _animationStartedAt = null;
        }

        ApplyCurrentState();
        RequestAnimationFrame();
    }

    private void ApplyCurrentState()
    {
        if (_layoutGrid is null)
        {
            return;
        }

        var inlineSize = GetEffectiveInlineSize();
        var isInlineSteadyOpen = !_isAnimating && DisplayMode == DrawerDisplayMode.Inline && IsOpened;

        ApplyGridTrackSizes(inlineSize, isInlineSteadyOpen);
        ApplyBackdropState();
        ApplyDrawerBorderState(isInlineSteadyOpen);
        ApplySplitterState();
    }

    private void ApplyGridTrackSizes(double inlineSize, bool isInlineSteadyOpen)
    {
        var isSplitterTrackReserved = IsResizable && DisplayMode == DrawerDisplayMode.Inline && !IsOpened && ShowSplitterWhenCollapsed;
        var targetTrackLength = isInlineSteadyOpen
            ? inlineSize
            : Math.Max(0d, inlineSize * _dockProgress);

        if (IsHorizontal)
        {
            if (_drawerColumn is not null)
            {
                var targetMin = isInlineSteadyOpen && !CanAutoCollapse ? DrawerMinWidth : 0d;
                var targetMax = isInlineSteadyOpen ? Math.Max(DrawerMinWidth, DrawerMaxWidth) : double.PositiveInfinity;
                var targetWidth = new GridLength(targetTrackLength);

                if (Math.Abs(_drawerColumn.MinWidth - targetMin) > 0.01d) _drawerColumn.MinWidth = targetMin;
                if (!double.Equals(_drawerColumn.MaxWidth, targetMax)) _drawerColumn.MaxWidth = targetMax;
                if (_drawerColumn.Width != targetWidth) _drawerColumn.Width = targetWidth;
            }

            if (_splitterColumn is not null)
            {
                var targetSplitterWidth = isSplitterTrackReserved ? GridLength.Auto : new GridLength(0);
                if (_splitterColumn.Width != targetSplitterWidth) _splitterColumn.Width = targetSplitterWidth;
            }
        }
        else
        {
            if (_drawerRow is not null)
            {
                var targetMin = isInlineSteadyOpen && !CanAutoCollapse ? DrawerMinHeight : 0d;
                var targetMax = isInlineSteadyOpen ? Math.Max(DrawerMinHeight, DrawerMaxHeight) : double.PositiveInfinity;
                var targetHeight = new GridLength(targetTrackLength);

                if (Math.Abs(_drawerRow.MinHeight - targetMin) > 0.01d) _drawerRow.MinHeight = targetMin;
                if (!double.Equals(_drawerRow.MaxHeight, targetMax)) _drawerRow.MaxHeight = targetMax;
                if (_drawerRow.Height != targetHeight) _drawerRow.Height = targetHeight;
            }

            if (_splitterRow is not null)
            {
                var targetSplitterHeight = isSplitterTrackReserved ? GridLength.Auto : new GridLength(0);
                if (_splitterRow.Height != targetSplitterHeight) _splitterRow.Height = targetSplitterHeight;
            }
        }
    }

    private void ApplySplitterState()
    {
        if (_splitter is null)
        {
            return;
        }

        _splitter.Cursor = IsHorizontal ? HorizontalResizeCursor : VerticalResizeCursor;
        if (IsHorizontal)
        {
            _splitter.Width = SplitterSize;
            _splitter.Height = double.NaN;
        }
        else
        {
            _splitter.Width = double.NaN;
            _splitter.Height = SplitterSize;
        }

        if (!IsResizable)
        {
            _splitter.IsVisible = false;
            _splitter.IsHitTestVisible = false;
            return;
        }

        if (DisplayMode == DrawerDisplayMode.Inline && IsOpened)
        {
            if (IsHorizontal)
            {
                SetGridPosition(_splitter, Placement == DrawerPlacement.Left ? 0 : 2, 0);
                _splitter.HorizontalAlignment = Placement == DrawerPlacement.Left
                    ? HorizontalAlignment.Right
                    : HorizontalAlignment.Left;
                _splitter.VerticalAlignment = VerticalAlignment.Stretch;
            }
            else
            {
                SetGridPosition(_splitter, 0, Placement == DrawerPlacement.Top ? 0 : 2);
                _splitter.HorizontalAlignment = HorizontalAlignment.Stretch;
                _splitter.VerticalAlignment = Placement == DrawerPlacement.Top
                    ? VerticalAlignment.Bottom
                    : VerticalAlignment.Top;
            }

            _splitter.Margin = default;
            _splitter.ZIndex = 3;
            _splitter.IsVisible = true;
            _splitter.IsHitTestVisible = !_isAnimating;
            return;
        }

        if (DisplayMode == DrawerDisplayMode.Inline && ShowSplitterWhenCollapsed)
        {
            SetGridPosition(_splitter, IsHorizontal ? 1 : 0, IsHorizontal ? 0 : 1);
            _splitter.HorizontalAlignment = IsHorizontal ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            _splitter.VerticalAlignment = IsHorizontal ? VerticalAlignment.Stretch : VerticalAlignment.Center;
            _splitter.Margin = default;
            _splitter.ZIndex = 1;
            _splitter.IsVisible = true;
            _splitter.IsHitTestVisible = !_isAnimating;
            return;
        }

        if (!_isAnimating &&
            DisplayMode == DrawerDisplayMode.Overlay &&
            IsOpened &&
            !IsOverlayFullWidthForced(out _, out _))
        {
            var visualSize = Math.Max(0d, _currentVisualSize > 0d ? _currentVisualSize : GetEffectiveTargetVisualSize());
            var edgeOffset = Math.Max(0d, visualSize - SplitterSize);

            if (IsHorizontal)
            {
                SetGridPosition(_splitter, 0, 0, columnSpan: 3);
                _splitter.HorizontalAlignment = Placement == DrawerPlacement.Left
                    ? HorizontalAlignment.Left
                    : HorizontalAlignment.Right;
                _splitter.VerticalAlignment = VerticalAlignment.Stretch;
                _splitter.Margin = Placement == DrawerPlacement.Left
                    ? new Thickness(edgeOffset, 0d, 0d, 0d)
                    : new Thickness(0d, 0d, edgeOffset, 0d);
            }
            else
            {
                SetGridPosition(_splitter, 0, 0, rowSpan: 3);
                _splitter.HorizontalAlignment = HorizontalAlignment.Stretch;
                _splitter.VerticalAlignment = Placement == DrawerPlacement.Top
                    ? VerticalAlignment.Top
                    : VerticalAlignment.Bottom;
                _splitter.Margin = Placement == DrawerPlacement.Top
                    ? new Thickness(0d, edgeOffset, 0d, 0d)
                    : new Thickness(0d, 0d, 0d, edgeOffset);
            }

            _splitter.ZIndex = 3;
            _splitter.IsVisible = true;
            _splitter.IsHitTestVisible = true;
            return;
        }

        _splitter.IsVisible = false;
        _splitter.IsHitTestVisible = false;
    }

    private void ApplyBackdropState()
    {
        if (_overlayBackdrop is null)
        {
            return;
        }

        var hasBrush = OverlayBrush is not null;
        var isOverlayOpened = DisplayMode == DrawerDisplayMode.Overlay && IsOpened;
        _overlayBackdrop.Opacity = _backdropProgress;
        _overlayBackdrop.IsVisible = hasBrush && (_backdropProgress > 0.001d || isOverlayOpened);
        _overlayBackdrop.IsHitTestVisible = hasBrush && isOverlayOpened;
        _overlayBackdrop.ZIndex = 1;

        if (_overlayTitleBar is not null)
        {
            var titleBarHeight = Math.Max(0d, OverlayTitleBarHeight);
            _overlayTitleBar.Height = titleBarHeight;
            _overlayTitleBar.IsVisible = hasBrush && isOverlayOpened && titleBarHeight > 0d;
            _overlayTitleBar.IsHitTestVisible = _overlayTitleBar.IsVisible;
        }
    }

    private void ApplyDrawerBorderState(bool isInlineSteadyOpen)
    {
        if (_drawerBorder is null)
        {
            return;
        }

        var visualSize = Math.Max(0d, _currentVisualSize > 0d ? _currentVisualSize : GetEffectiveTargetVisualSize());

        if (isInlineSteadyOpen)
        {
            if (IsHorizontal)
            {
                SetGridPosition(_drawerBorder, Placement == DrawerPlacement.Left ? 0 : 2, 0);
            }
            else
            {
                SetGridPosition(_drawerBorder, 0, Placement == DrawerPlacement.Top ? 0 : 2);
            }

            _drawerBorder.HorizontalAlignment = HorizontalAlignment.Stretch;
            _drawerBorder.VerticalAlignment = VerticalAlignment.Stretch;
            _drawerBorder.Width = double.NaN;
            _drawerBorder.Height = double.NaN;
            _drawerBorder.ZIndex = 0;
            _drawerBorder.IsVisible = true;
            _drawerBorder.IsHitTestVisible = true;
            SetDrawerTranslation(0d, 0d);
            return;
        }

        if (IsHorizontal)
        {
            SetGridPosition(_drawerBorder, 0, 0, columnSpan: 3);
            _drawerBorder.HorizontalAlignment = Placement == DrawerPlacement.Left
                ? HorizontalAlignment.Left
                : HorizontalAlignment.Right;
            _drawerBorder.VerticalAlignment = VerticalAlignment.Stretch;
            _drawerBorder.Width = visualSize;
            _drawerBorder.Height = double.NaN;
        }
        else
        {
            SetGridPosition(_drawerBorder, 0, 0, rowSpan: 3);
            _drawerBorder.HorizontalAlignment = HorizontalAlignment.Stretch;
            _drawerBorder.VerticalAlignment = Placement == DrawerPlacement.Top
                ? VerticalAlignment.Top
                : VerticalAlignment.Bottom;
            _drawerBorder.Width = double.NaN;
            _drawerBorder.Height = visualSize;
        }

        _drawerBorder.ZIndex = 2;
        _drawerBorder.IsVisible = _slideProgress > 0.001d || IsOpened;
        _drawerBorder.IsHitTestVisible = IsOpened && _slideProgress > 0.01d;

        var offset = visualSize * (1d - _slideProgress);
        switch (Placement)
        {
            case DrawerPlacement.Left:
                SetDrawerTranslation(-offset, 0d);
                break;
            case DrawerPlacement.Right:
                SetDrawerTranslation(offset, 0d);
                break;
            case DrawerPlacement.Top:
                SetDrawerTranslation(0d, -offset);
                break;
            case DrawerPlacement.Bottom:
                SetDrawerTranslation(0d, offset);
                break;
        }
    }

    private void SetDrawerTranslation(double x, double y)
    {
        if (_drawerBorder?.RenderTransform is TranslateTransform translate)
        {
            translate.X = x;
            translate.Y = y;
        }
    }

    #endregion

    #region Splitter Drag Resize

    private void OnSplitterPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsResizable ||
            _isAnimating ||
            _layoutGrid is null ||
            e.GetCurrentPoint(_splitter).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
        {
            return;
        }

        if (DisplayMode == DrawerDisplayMode.Overlay &&
            (!IsOpened || IsOverlayFullWidthForced(out _, out _)))
        {
            return;
        }

        _isDraggingSplitter = true;
        _wasOpenedAtDragStart = IsOpened;
        _dragStartPointInGrid = e.GetPosition(_layoutGrid);
        _dragStartSize = IsOpened ? GetEffectiveTargetVisualSize() : 0d;
    }

    private void OnSplitterPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isDraggingSplitter || _layoutGrid is null)
        {
            return;
        }

        var currentPoint = e.GetPosition(_layoutGrid);
        var delta = Placement switch
        {
            DrawerPlacement.Left => currentPoint.X - _dragStartPointInGrid.X,
            DrawerPlacement.Right => _dragStartPointInGrid.X - currentPoint.X,
            DrawerPlacement.Top => currentPoint.Y - _dragStartPointInGrid.Y,
            DrawerPlacement.Bottom => _dragStartPointInGrid.Y - currentPoint.Y,
            _ => 0d
        };

        var desiredSize = _dragStartSize + delta;
        var min = IsHorizontal ? DrawerMinWidth : DrawerMinHeight;
        double maxAllowed;
        if (DisplayMode == DrawerDisplayMode.Overlay)
        {
            if (IsOverlayFullWidthForced(out _, out var overlayMax))
            {
                return;
            }

            maxAllowed = overlayMax;
        }
        else
        {
            maxAllowed = Math.Max(min, IsHorizontal ? DrawerMaxWidth : DrawerMaxHeight);
        }

        var sizeProperty = IsHorizontal ? DrawerWidthProperty : DrawerHeightProperty;

        if (!_wasOpenedAtDragStart)
        {
            if (desiredSize < CollapseThreshold)
            {
                return;
            }

            var reopenedSize = Math.Clamp(desiredSize, Math.Min(min, maxAllowed), maxAllowed);
            SetCurrentValue(sizeProperty, reopenedSize);
            SetCurrentValue(IsOpenedProperty, true);
            _wasOpenedAtDragStart = true;
            return;
        }

        if (CanAutoCollapse && desiredSize < CollapseThreshold)
        {
            SetCurrentValue(IsOpenedProperty, false);
            _isDraggingSplitter = false;
            return;
        }

        var clamped = Math.Clamp(desiredSize, Math.Min(min, maxAllowed), maxAllowed);
        SetCurrentValue(sizeProperty, clamped);
    }

    private void OnSplitterPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _isDraggingSplitter = false;
    }

    private void OnSplitterPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _isDraggingSplitter = false;
    }

    #endregion

    #region Event Handlers

    private void OnOverlayBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_overlayBackdrop is not null &&
            OverlayTitleBarHeight > 0d &&
            e.GetPosition(_overlayBackdrop).Y < OverlayTitleBarHeight)
        {
            return;
        }

        if (CloseOnBackdropClick &&
            OverlayBrush is not null &&
            DisplayMode == DrawerDisplayMode.Overlay &&
            IsOpened)
        {
            SetCurrentValue(IsOpenedProperty, false);
            e.Handled = true;
        }
    }

    #endregion

}