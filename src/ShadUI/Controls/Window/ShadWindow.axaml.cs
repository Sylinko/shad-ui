using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using CommunityToolkit.Mvvm.Messaging;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
///     A modern window with a customizable title bar.
/// </summary>
[TemplatePart("PART_Root", typeof(Panel))]
[TemplatePart("PART_ContentPresenter", typeof(ContentPresenter))]
[TemplatePart("PART_TitleBar", typeof(Panel))]
[TemplatePart("PART_ToolTipHost", typeof(Panel))]
public class ShadWindow : Window, IRecipient<ThemeChangedMessage>
{
    /// <summary>
    ///     The style key of the window.
    /// </summary>
    protected override Type StyleKeyOverride => typeof(ShadWindow);

    /// <summary>
    ///     The content of the title bar.
    /// </summary>
    public static readonly StyledProperty<object?> TitleBarContentProperty =
        AvaloniaProperty.Register<ShadWindow, object?>(nameof(TitleBarContent));

    /// <summary>
    ///     Gets or sets the value of the <see cref="TitleBarContentProperty" />.
    /// </summary>
    public object? TitleBarContent
    {
        get => GetValue(TitleBarContentProperty);
        set => SetValue(TitleBarContentProperty, value);
    }

    /// <summary>
    ///     Defines the <see cref="IsTitleBarOverlayProperty" /> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsTitleBarOverlayProperty =
        AvaloniaProperty.Register<ShadWindow, bool>(nameof(IsTitleBarOverlay));

    /// <summary>
    ///     Gets or sets a value indicating whether window content extends underneath the title bar area.
    ///     When <c>true</c>, <see cref="Window.WindowDecorationMargin" /> is not applied to
    ///     <c>PART_ContentPresenter</c> and <c>PART_TitleBar</c> becomes non-hit-testable while retaining
    ///     its height for <see cref="DialogHost" />.
    /// </summary>
    public bool IsTitleBarOverlay
    {
        get => GetValue(IsTitleBarOverlayProperty);
        set => SetValue(IsTitleBarOverlayProperty, value);
    }

    /// <summary>
    ///     These controls are displayed above all others and fill the entire window.
    ///     Useful for things like popups.
    /// </summary>
    public static readonly StyledProperty<Avalonia.Controls.Controls> HostsProperty =
        AvaloniaProperty.Register<ShadWindow, Avalonia.Controls.Controls>(nameof(Hosts), []);

    /// <summary>
    ///     These controls are displayed above all others and fill the entire window.
    /// </summary>
    public Avalonia.Controls.Controls Hosts
    {
        get => GetValue(HostsProperty);
        set => SetValue(HostsProperty, value);
    }

    /// <summary>
    ///     The thickness of the resize border.
    /// </summary>
    public static readonly StyledProperty<Thickness> ResizeBorderThicknessProperty = AvaloniaProperty.Register<ShadWindow, Thickness>(
        nameof(ResizeBorderThickness),
        defaultValue: new Thickness(4));

    /// <summary>
    ///     Gets or sets the value of the <see cref="ResizeBorderThicknessProperty" />.
    /// </summary>
    public Thickness ResizeBorderThickness
    {
        get => GetValue(ResizeBorderThicknessProperty);
        set => SetValue(ResizeBorderThicknessProperty, value);
    }

    /// <summary>
    ///     Defines the <see cref="IsMorphingToolTipEnabledProperty" /> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsMorphingToolTipEnabledProperty =
        AvaloniaProperty.Register<ShadWindow, bool>(nameof(IsMorphingToolTipEnabled), defaultValue: true);

    /// <summary>
    ///     Gets or sets a value indicating whether this window hosts the morphing tooltip service.
    /// </summary>
    public bool IsMorphingToolTipEnabled
    {
        get => GetValue(IsMorphingToolTipEnabledProperty);
        set => SetValue(IsMorphingToolTipEnabledProperty, value);
    }

    private Panel? _toolTipHost;
    private MorphingToolTipService? _morphingToolTipService;

    static ShadWindow()
    {
        // Custom chrome owns the title only while it occupies the decoration area.
        // Coercion preserves the caller's button flags and restores the title when the chrome changes.
        WindowDrawnDecorations.TitleBarDecorationsProperty.OverrideMetadata<ShadWindow>(
            new StyledPropertyMetadata<TitleBarDecorations>(coerce: static (window, decorations) =>
                window is ShadWindow { ExtendClientAreaToDecorationsHint: true } shadWindow &&
                (shadWindow.TitleBarContent is not null || shadWindow.IsTitleBarOverlay)
                    ? decorations & ~TitleBarDecorations.Title
                    : decorations));
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ShadWindow" /> class.
    /// </summary>
    protected ShadWindow()
    {
        Hosts = [];
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _toolTipHost = e.NameScope.Find<Panel>("PART_ToolTipHost");
        UpdateMorphingToolTipService();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TitleBarContentProperty ||
            change.Property == IsTitleBarOverlayProperty ||
            change.Property == ExtendClientAreaToDecorationsHintProperty)
        {
            CoerceValue(WindowDrawnDecorations.TitleBarDecorationsProperty);
        }
        else if (change.Property == IsMorphingToolTipEnabledProperty)
        {
            UpdateMorphingToolTipService();
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        DisposeMorphingToolTipService();
        _toolTipHost = null;
        base.OnClosed(e);
    }

    private void UpdateMorphingToolTipService()
    {
        if (IsMorphingToolTipEnabled && _toolTipHost is { } host)
        {
            if (_morphingToolTipService is not null && ReferenceEquals(_morphingToolTipService.HostPanel, host))
            {
                return;
            }

            DisposeMorphingToolTipService();
            _morphingToolTipService = new MorphingToolTipService(this, host);
        }
        else
        {
            DisposeMorphingToolTipService();
        }
    }

    private void DisposeMorphingToolTipService()
    {
        _morphingToolTipService?.Dispose();
        _morphingToolTipService = null;
    }

    /// <summary>
    ///     Called when the window is loaded.
    /// </summary>
    /// <param name="e">The event arguments.</param>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        WeakReferenceMessenger.Default.Register(this);

        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;

        if (desktop.MainWindow is ShadWindow window && window != this) Icon ??= window.Icon;
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        WeakReferenceMessenger.Default.UnregisterAll(this);
    }

    public void Receive(ThemeChangedMessage message)
    {
        RequestedThemeVariant = message.Variant;
    }
}