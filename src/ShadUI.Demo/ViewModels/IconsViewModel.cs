using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tabler.Avalonia;

namespace ShadUI.Demo.ViewModels;

public sealed record TablerIconItem(TablerIconKind Kind, string Name, int Id, bool HasFilled)
{
    public string EnumLiteral => $"TablerIconKind.{Name}";
}

[Page("icons")]
public sealed partial class IconsViewModel : ViewModelBase, INavigable
{
    private static readonly TablerIconItem[] AllItems = BuildCatalogItems();

    private readonly PageManager _pageManager;

    [ObservableProperty]
    private string _usageDemoCode = string.Empty;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private int _selectedFilterIndex;

    [ObservableProperty]
    private bool _isFilledPreview;

    [ObservableProperty]
    private double _iconSize = 24d;

    [ObservableProperty]
    private double _strokeWidth = 1.8d;

    [ObservableProperty]
    private IReadOnlyList<TablerIconItem> _filteredIcons = AllItems;

    [ObservableProperty]
    private TablerIconItem? _selectedIcon;

    [ObservableProperty]
    private string _selectedOutlineSnippet = string.Empty;

    [ObservableProperty]
    private string _selectedFilledSnippet = string.Empty;

    [ObservableProperty]
    private string _selectedUnifiedSnippet = string.Empty;

    public int TotalCount => AllItems.Length;

    public int FilledSupportedCount { get; } = AllItems.Count(static x => x.HasFilled);

    public IconsViewModel(PageManager pageManager)
    {
        _pageManager = pageManager;

        var path = Path.Combine(AppContext.BaseDirectory, "views", "IconsPage.axaml");
        if (File.Exists(path))
        {
            UsageDemoCode = path.ExtractByLineRange(59, 127).CleanIndentation();
        }

        SelectedIcon = AllItems.FirstOrDefault(static x => x.Kind == TablerIconKind.Heart) ?? AllItems.FirstOrDefault();
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    partial void OnSelectedFilterIndexChanged(int value) => ApplyFilter();

    partial void OnSelectedIconChanged(TablerIconItem? value)
    {
        if (value is null)
        {
            SelectedUnifiedSnippet = string.Empty;
            SelectedOutlineSnippet = string.Empty;
            SelectedFilledSnippet = string.Empty;
            return;
        }

        SelectedUnifiedSnippet = $"<TablerIcon Kind=\"{value.Name}\" IsFilled=\"{value.HasFilled}\" />";
        SelectedOutlineSnippet = $"<TablerOutlineIcon Kind=\"{value.Name}\" />";
        SelectedFilledSnippet = value.HasFilled
            ? $"<TablerFilledIcon Kind=\"{value.Name}\" />"
            : "(Filled variant not available)";
    }

    [RelayCommand]
    private void BackPage() => _pageManager.Navigate<DialogViewModel>();

    [RelayCommand]
    private void NextPage() => _pageManager.Navigate<InputViewModel>();

    [RelayCommand]
    private async Task CopySnippetAsync(string? snippet)
    {
        if (string.IsNullOrWhiteSpace(snippet) || snippet.StartsWith('('))
        {
            return;
        }

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window } &&
            TopLevel.GetTopLevel(window)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(snippet);
            ToastManager.Create("Copied XAML snippet")
                .WithContent(snippet)
                .DismissOnClick()
                .ShowSuccess();
        }
    }

    private void ApplyFilter()
    {
        var query = SearchQuery.Trim();
        var isFilledOnly = SelectedFilterIndex == 1;

        if (string.IsNullOrEmpty(query) && !isFilledOnly)
        {
            FilteredIcons = AllItems;
            return;
        }

        var list = new List<TablerIconItem>(isFilledOnly ? FilledSupportedCount : AllItems.Length);
        foreach (var item in AllItems)
        {
            if (isFilledOnly && !item.HasFilled)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(query) &&
                !item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !item.Id.ToString().Contains(query, StringComparison.Ordinal))
            {
                continue;
            }

            list.Add(item);
        }

        FilteredIcons = list;
    }

    private static TablerIconItem[] BuildCatalogItems()
    {
        var kinds = Enum.GetValues<TablerIconKind>();
        var items = new TablerIconItem[kinds.Length];
        for (var i = 0; i < kinds.Length; i++)
        {
            var kind = kinds[i];
            items[i] = new TablerIconItem(kind, kind.ToString(), (int)kind, kind.HasFilled());
        }

        return items;
    }
}
