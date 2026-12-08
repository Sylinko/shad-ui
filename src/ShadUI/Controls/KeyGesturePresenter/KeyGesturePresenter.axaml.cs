using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;

// ReSharper disable once CheckNamespace
namespace ShadUI;

/// <summary>
/// Displays a <see cref="KeyGesture"/> (or subclass-supplied shortcut) as one text flow
/// without participating in focus or keyboard capture. Apply the <c>Compact</c> class for
/// a smaller presentation. Padding and CornerRadius apply to the whole gesture pill.
/// </summary>
[TemplatePart(TextBlockPartName, typeof(TextBlock), IsRequired = true)]
public class KeyGesturePresenter : TemplatedControl
{
    /// <summary>
    /// Identifies the text block that hosts the gesture's inline content.
    /// </summary>
    public const string TextBlockPartName = "PART_TextBlock";

    /// <summary>
    /// Defines the <see cref="Gesture"/> property.
    /// </summary>
    public static readonly StyledProperty<KeyGesture?> GestureProperty =
        AvaloniaProperty.Register<KeyGesturePresenter, KeyGesture?>(nameof(Gesture));

    /// <summary>
    /// Defines the <see cref="LineHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LineHeightProperty =
        TextBlock.LineHeightProperty.AddOwner<KeyGesturePresenter>();

    /// <summary>
    /// Defines the <see cref="HasGesture"/> property.
    /// </summary>
    public static readonly DirectProperty<KeyGesturePresenter, bool> HasGestureProperty =
        AvaloniaProperty.RegisterDirect<KeyGesturePresenter, bool>(nameof(HasGesture), o => o.HasGesture);

    /// <summary>
    /// Gets or sets the delegate used to convert a <see cref="Key"/> into its display text.
    /// </summary>
    public static Func<Key, string> KeyNameTransformer { get; set; } = DefaultKeyNameTransformer;

    /// <summary>
    /// Gets or sets the <see cref="KeyGesture"/> to display.
    /// </summary>
    public KeyGesture? Gesture
    {
        get => GetValue(GestureProperty);
        set => SetValue(GestureProperty, value);
    }

    /// <summary>
    /// Gets or sets the line height of the gesture's text flow.
    /// </summary>
    public double LineHeight
    {
        get => GetValue(LineHeightProperty);
        set => SetValue(LineHeightProperty, value);
    }

    /// <summary>
    /// Gets whether a non-empty shortcut or key gesture is currently available to render.
    /// </summary>
    public bool HasGesture
    {
        get;
        private set => SetAndRaise(HasGestureProperty, ref field, value);
    }

    private static readonly Geometry WindowsIcon = StreamGeometry.Parse(
        "M17 0V17H0V0H17Zm0 38H0V21H17V38ZM21 0H38V17H21V0ZM38 21V38H21V21H38Z");

    private static readonly Geometry CopilotIcon = StreamGeometry.Parse(
        "m564 110c43 0 82 26 98 66l2 6 20 61c4 13 17 22 31 22 30 0 59 7 82 27 22 20 32 46 35 75 6 56-12 132-46 223-15 40-41 84-60 116-23 38-64 60-107 63h-8-223a105 105 0 01-98-66l-2-6-20-61a32 32 0 00-31-22c-30 0-59-7-82-27-22-20-32-46-35-75-6-56 12-132 46-223 15-40 41-84 60-116 23-38 64-60 107-63h8zm153 228h-31c-35 0-66 22-78 54l-2 6-85 283-2 7-3 7h96c22 0 42-11 52-28 19-30 41-70 54-104l9-24a921 921 0 0017-53l5-19c10-40 13-70 11-92-2-17-7-25-12-29-4-4-11-7-25-8zM466 610c-6 1-12 2-19 3h-10-99l20 60a32 32 0 0027 22h4 15c20 0 38-12 46-31l2-5zm-29-427h-96c-22 0-42 11-52 28-19 30-41 70-54 104l-9 24a886 886 0 00-17 53l-5 19c-10 40-13 70-11 92 2 17 7 25 12 29 4 4 11 7 25 8h6 31c35 0 66-22 78-54l2-6 85-283 2-7zm117 155h-38c-29 0-55 19-64 48l-35 116a159 159 0 01-18 39h38c29 0 55-19 64-48l35-116a159 159 0 0118-39m10-155h-15c-20 0-38 12-46 31l-2 5-15 49c6-1 12-2 19-3h10 100l-20-60a32 32 0 00-27-22z");

    private TextBlock? _textBlock;
    private List<PathIcon>? _icons;

    /// <summary>
    /// Converts a <see cref="Key"/> into its default readable display name.
    /// </summary>
    public static string DefaultKeyNameTransformer(Key key) => key switch
    {
        Key.Enter => "Enter",
        Key.Space => "Space",
        Key.Back => "Backspace",
        Key.Delete => "Del",
        Key.Escape => "Esc",
        Key.OemPlus or Key.Add => "Plus",
        Key.OemMinus or Key.Subtract => "Minus",
        >= Key.D0 and <= Key.D9 => ((int)key - (int)Key.D0).ToString(),
        _ => key.ToString()
    };

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _textBlock = e.NameScope.Get<TextBlock>(TextBlockPartName);
        _textBlock.Inlines = new InlineCollection();
        UpdatePresentation();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == GestureProperty)
        {
            UpdatePresentation();
        }
        else if (change.Property == FontSizeProperty || change.Property == ForegroundProperty)
        {
            UpdateIconsAppearance();
        }
    }

    /// <summary>
    /// Returns the key and modifier flags to render. Subclasses may override this to source
    /// shortcuts from a property other than <see cref="Gesture"/>.
    /// </summary>
    protected virtual (Key Key, KeyModifiers Modifiers) GetDisplayedShortcut() =>
        Gesture is { } gesture ? (gesture.Key, gesture.KeyModifiers) : (Key.None, KeyModifiers.None);

    /// <summary>
    /// Creates the inline element representing a non-modifier <see cref="Key"/>.
    /// </summary>
    protected virtual Inline CreateKeyInline(Key key) => new Run(KeyNameTransformer(key));

    /// <summary>
    /// Called immediately before clearing existing inline elements so subclasses can release bindings.
    /// </summary>
    protected virtual void OnClearInlines() { }

    /// <summary>
    /// Rebuilds the rendered inline elements for the current shortcut or gesture.
    /// </summary>
    protected void UpdatePresentation()
    {
        var (key, modifiers) = GetDisplayedShortcut();
        HasGesture = key != Key.None || modifiers != KeyModifiers.None;

        if (_textBlock?.Inlines is not { } inlines)
        {
            return;
        }

        OnClearInlines();
        _icons?.Clear();
        inlines.Clear();

        if (!HasGesture)
        {
            return;
        }

        var isMacOs = OperatingSystem.IsMacOS();
        if (isMacOs)
        {
            if (modifiers.HasFlag(KeyModifiers.Meta))
            {
                AddPart(inlines, new Run("⌘"), isMacOs: true);
            }

            if (modifiers.HasFlag(KeyModifiers.Control))
            {
                AddPart(inlines, new Run("⌃"), isMacOs: true);
            }

            if (modifiers.HasFlag(KeyModifiers.Alt))
            {
                AddPart(inlines, new Run("⌥"), isMacOs: true);
            }

            if (modifiers.HasFlag(KeyModifiers.Shift))
            {
                AddPart(inlines, new Run("⇧"), isMacOs: true);
            }
        }
        else
        {
            if (modifiers == (KeyModifiers.Shift | KeyModifiers.Meta) && key == Key.F23)
            {
                AddPart(inlines, CreateIcon(CopilotIcon), isMacOs: false);
                return;
            }

            if (modifiers.HasFlag(KeyModifiers.Meta))
            {
                AddPart(inlines, CreateIcon(WindowsIcon), isMacOs: false);
            }

            if (modifiers.HasFlag(KeyModifiers.Control))
            {
                AddPart(inlines, new Run("Ctrl"), isMacOs: false);
            }

            if (modifiers.HasFlag(KeyModifiers.Alt))
            {
                AddPart(inlines, new Run("Alt"), isMacOs: false);
            }

            if (modifiers.HasFlag(KeyModifiers.Shift))
            {
                AddPart(inlines, new Run("Shift"), isMacOs: false);
            }
        }

        if (key != Key.None)
        {
            AddPart(inlines, CreateKeyInline(key), isMacOs);
        }
    }

    private static void AddPart(InlineCollection inlines, Inline part, bool isMacOs)
    {
        if (!isMacOs && inlines.Count > 0)
        {
            inlines.Add(new Run("+"));
        }

        inlines.Add(part);
    }

    private InlineUIContainer CreateIcon(Geometry geometry)
    {
        var icon = new PathIcon
        {
            Data = geometry,
            Width = FontSize,
            Height = FontSize,
            Foreground = Foreground
        };
        (_icons ??= new List<PathIcon>(1)).Add(icon);
        return new InlineUIContainer(icon) { BaselineAlignment = BaselineAlignment.Center };
    }

    private void UpdateIconsAppearance()
    {
        if (_icons is null)
        {
            return;
        }

        foreach (var icon in _icons)
        {
            icon.Width = FontSize;
            icon.Height = FontSize;
            icon.Foreground = Foreground;
        }
    }
}
