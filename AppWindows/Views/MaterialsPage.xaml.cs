using Kho_Học_Liệu.Models;
using Kho_Học_Liệu.Services;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI.Core;
using WinRT.Interop;

namespace Kho_Học_Liệu.Views;

public sealed class FolderTreeNodeData : INotifyPropertyChanged
{
    private bool _hasUnrealizedChildren = true;
    private bool _isExpanded;

    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool ChildrenLoaded { get; set; }
    public ObservableCollection<FolderTreeNodeData> Children { get; } = new();

    public bool HasUnrealizedChildren
    {
        get => _hasUnrealizedChildren;
        set
        {
            if (_hasUnrealizedChildren != value)
            {
                _hasUnrealizedChildren = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasUnrealizedChildren)));
            }
        }
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded != value)
            {
                _isExpanded = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class DocumentRowViewModel : INotifyPropertyChanged
{
    private bool _isSaved;
    private bool _isInPrintCart;

    public Document Entry { get; }

    public DocumentRowViewModel(Document entry, bool isSaved, bool isInPrintCart)
    {
        Entry = entry;
        _isSaved = isSaved;
        _isInPrintCart = isInPrintCart;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsSaved
    {
        get => _isSaved;
        set
        {
            if (_isSaved != value)
            {
                _isSaved = value;
                OnPropertyChanged(nameof(IsSaved));
                OnPropertyChanged(nameof(SavedStarVisibility));
                OnPropertyChanged(nameof(SaveGlyph));
                OnPropertyChanged(nameof(SaveText));
                OnPropertyChanged(nameof(SaveBrush));
            }
        }
    }

    public bool IsInPrintCart
    {
        get => _isInPrintCart;
        set
        {
            if (_isInPrintCart != value)
            {
                _isInPrintCart = value;
                OnPropertyChanged(nameof(IsInPrintCart));
                OnPropertyChanged(nameof(PrintText));
                OnPropertyChanged(nameof(PrintBrush));
            }
        }
    }

    public string IconGlyph => Entry.IconGlyph;

    public Brush IconBrush
    {
        get
        {
            var key = Entry.Extension switch
            {
                "" when Entry.IsDir => "DocFolderBrush",
                ".pdf" => "DocPdfBrush",
                ".doc" or ".docx" => "DocWordBrush",
                _ => "DocOtherBrush"
            };
            return App.CurrentApp.GetThemeBrush(key);
        }
    }

    public Visibility FileActionsVisibility => Entry.IsDir ? Visibility.Collapsed : Visibility.Visible;
    public Visibility SavedStarVisibility => !Entry.IsDir && _isSaved ? Visibility.Visible : Visibility.Collapsed;
    public string SaveGlyph => _isSaved ? "\uE735" : "\uE734";
    public string SaveText => _isSaved ? "Đã lưu" : "Lưu";

    public Brush SaveBrush => App.CurrentApp.GetThemeBrush(
        _isSaved ? "StatusWarningForegroundBrush" : "TextFillColorPrimaryBrush");

    public string PrintText => _isInPrintCart ? "Đã thêm" : "Thuê in";

    public Brush PrintBrush => App.CurrentApp.GetThemeBrush(
        _isInPrintCart ? "StatusSuccessForegroundBrush" : "BrandAccentTextBrush");

    public void RefreshStateFromStorage()
    {
        IsSaved = App.CurrentApp.Storage.IsDocSaved(Entry.Path);
        IsInPrintCart = App.CurrentApp.Storage.IsDocInPrintCart(Entry.Path);
    }

    private void OnPropertyChanged(string propName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
}

public sealed class FeaturedDocViewModel : INotifyPropertyChanged
{
    private bool _isSaved;
    private bool _isInPrintCart;

    public Document Entry { get; }
    public bool IsSpeedCrashCourse { get; }

    public FeaturedDocViewModel(Document entry, bool isSpeedCrashCourse, bool isSaved, bool isInPrintCart)
    {
        Entry = entry;
        IsSpeedCrashCourse = isSpeedCrashCourse;
        _isSaved = isSaved;
        _isInPrintCart = isInPrintCart;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string BadgeGlyph => IsSpeedCrashCourse ? "\uE945" : "\uEA80";
    public string BadgeLabel => IsSpeedCrashCourse ? "Ôn thi cấp tốc" : "Tài liệu Hot";

    public Brush BadgeFgBrush => App.CurrentApp.GetThemeBrush(
        IsSpeedCrashCourse ? "BrandAccentTextBrush" : "StatusWarningForegroundBrush");

    public Brush BadgeBgBrush => App.CurrentApp.GetThemeBrush(
        IsSpeedCrashCourse ? "BrandAccentSoftBrush" : "StatusWarningBackgroundBrush");

    public Brush BadgeBorderBrush => App.CurrentApp.GetThemeBrush(
        IsSpeedCrashCourse ? "BrandAccentTextBrush" : "StatusWarningBorderBrush");

    public string SaveGlyph => _isSaved ? "\uE735" : "\uE734";
    public string SaveText => _isSaved ? "Đã lưu" : "Lưu";

    public Brush SaveBrush => App.CurrentApp.GetThemeBrush(
        _isSaved ? "StatusWarningForegroundBrush" : "TextFillColorPrimaryBrush");

    public void RefreshStateFromStorage()
    {
        var saved = App.CurrentApp.Storage.IsDocSaved(Entry.Path);
        var inCart = App.CurrentApp.Storage.IsDocInPrintCart(Entry.Path);
        if (_isSaved != saved)
        {
            _isSaved = saved;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SaveGlyph)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SaveText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SaveBrush)));
        }

        _isInPrintCart = inCart;
    }
}

public sealed partial class MaterialsPage : Page
{
    private static readonly StringComparer ViStringComparer = StringComparer.Create(new CultureInfo("vi-VN"), ignoreCase: true);

    private readonly ObservableCollection<DocumentRowViewModel> _displayedRows = new();
    private readonly ObservableCollection<FeaturedDocViewModel> _featuredRows = new();
    private readonly Dictionary<string, List<Document>> _treeCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _history = new();
    private int _historyIndex = -1;

    private List<Document> _rawEntries = new();
    private string _currentPath = string.Empty;
    private string _activeFilter = "all";
    private string _sortBy = "name";
    private bool _sortAscending = true;
    private bool _treeInitialized;
    private bool _suppressTreeSelection;
    private FolderTreeNodeData? _rootTreeData;

    public ObservableCollection<FolderTreeNodeData> TreeRoots { get; } = new();

    public MaterialsPage()
    {
        InitializeComponent();
        FilesListView.ItemsSource = _displayedRows;
        FeaturedItemsControl.ItemsSource = _featuredRows;
        Loaded += MaterialsPage_Loaded;
        ActualThemeChanged += (_, _) =>
        {
            UpdateFilterButtonVisuals();
            RefreshAllItemStates();
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is string initialFolder && !string.IsNullOrEmpty(initialFolder))
        {
            if (_treeInitialized)
            {
                await OpenFolderAsync(initialFolder, pushHistory: true);
            }
            else
            {
                _currentPath = initialFolder;
            }
        }
    }

    private async void MaterialsPage_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateFilterButtonVisuals();
        UpdateSortHeaderVisuals();
        UpdatePrintCartBadge();

        if (!_treeInitialized)
        {
            _treeInitialized = true;
            InitializeTreeRoot();
            await OpenFolderAsync(_currentPath, pushHistory: true);
        }
        else
        {
            RefreshAllItemStates();
        }
    }

    private void InitializeTreeRoot()
    {
        TreeRoots.Clear();
        _rootTreeData = new FolderTreeNodeData
        {
            Name = "ON THI",
            Path = string.Empty,
            ChildrenLoaded = false,
            HasUnrealizedChildren = true,
            IsExpanded = true
        };
        TreeRoots.Add(_rootTreeData);
    }

    private void UpdatePrintCartBadge()
    {
        var count = App.CurrentApp.Storage.GetPrintCartCount();
        PrintCartCountText.Text = $"Giỏ thuê in: {count} tài liệu";
    }

    public async Task RefreshCurrentFolderAsync()
    {
        _treeCache.Remove(_currentPath);
        await OpenFolderAsync(_currentPath, pushHistory: false);
    }

    private async Task OpenFolderAsync(string relPath, bool pushHistory)
    {
        var normalized = NormalizeRelPath(relPath);
        MaterialsInfoBar.IsOpen = false;
        ExplorerLoadingPanel.Visibility = Visibility.Visible;
        ExplorerEmptyPanel.Visibility = Visibility.Collapsed;

        try
        {
            var data = await App.CurrentApp.Api.GetFilesAsync(normalized);
            _currentPath = NormalizeRelPath(data.Path);
            _rawEntries = data.Entries ?? new List<Document>();
            _treeCache[_currentPath] = _rawEntries.Where(e => e.IsDir).ToList();

            if (pushHistory)
            {
                if (_historyIndex < _history.Count - 1)
                {
                    _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
                }

                if (_history.Count == 0 || !string.Equals(_history[^1], _currentPath, StringComparison.OrdinalIgnoreCase))
                {
                    _history.Add(_currentPath);
                    _historyIndex = _history.Count - 1;
                }
            }

            SetSyncStatus(online: true);
            UpdateNavigationButtons();
            RenderBreadcrumbs();
            RenderFeaturedDocs();
            RenderFileList();
            await SyncTreeToCurrentPathAsync();
        }
        catch (ApiException ex)
        {
            SetSyncStatus(online: false);
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            ExplorerLoadingPanel.Visibility = Visibility.Collapsed;
        }
    }

    private static string NormalizeRelPath(string? path)
    {
        return (path ?? string.Empty).Replace('\\', '/').Trim('/');
    }

    private void SetSyncStatus(bool online)
    {
        SyncStatusDot.Fill = App.CurrentApp.GetThemeBrush(
            online ? "StatusSuccessForegroundBrush" : "StatusErrorForegroundBrush");
        SyncStatusText.Text = online ? "Đồng bộ trực tiếp" : "Mất kết nối máy chủ";
    }

    private void UpdateNavigationButtons()
    {
        NavBackButton.IsEnabled = _historyIndex > 0;
        NavForwardButton.IsEnabled = _historyIndex >= 0 && _historyIndex < _history.Count - 1;
        NavUpButton.IsEnabled = !string.IsNullOrEmpty(_currentPath);
    }

    private void RenderBreadcrumbs()
    {
        BreadcrumbPanel.Children.Clear();
        BreadcrumbPanel.Children.Add(CreateBreadcrumbButton("ON THI", string.Empty));

        if (string.IsNullOrEmpty(_currentPath))
        {
            return;
        }

        var parts = _currentPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var accum = string.Empty;
        foreach (var part in parts)
        {
            BreadcrumbPanel.Children.Add(new FontIcon
            {
                Glyph = "\uE76C",
                FontSize = 10,
                Foreground = App.CurrentApp.GetThemeBrush("TextFillColorTertiaryBrush"),
                VerticalAlignment = VerticalAlignment.Center
            });

            accum = string.IsNullOrEmpty(accum) ? part : $"{accum}/{part}";
            BreadcrumbPanel.Children.Add(CreateBreadcrumbButton(part, accum));
        }
    }

    private Button CreateBreadcrumbButton(string label, string targetPath)
    {
        var btn = new Button
        {
            Content = label,
            Tag = targetPath,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 2, 6, 2),
            CornerRadius = new CornerRadius(4),
            VerticalAlignment = VerticalAlignment.Center
        };
        btn.Click += async (s, _) =>
        {
            if (s is Button b && b.Tag is string path)
            {
                await OpenFolderAsync(path, pushHistory: true);
            }
        };
        return btn;
    }

    private async Task SyncTreeToCurrentPathAsync()
    {
        if (_rootTreeData is null)
        {
            return;
        }

        _suppressTreeSelection = true;
        try
        {
            await EnsureTreeDataPopulatedAsync(_rootTreeData);
            _rootTreeData.IsExpanded = true;
            var currentNode = _rootTreeData;

            if (!string.IsNullOrEmpty(_currentPath))
            {
                var segments = _currentPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                var running = string.Empty;
                foreach (var seg in segments)
                {
                    running = string.IsNullOrEmpty(running) ? seg : $"{running}/{seg}";
                    await EnsureTreeDataPopulatedAsync(currentNode);
                    currentNode.IsExpanded = true;

                    var match = currentNode.Children.FirstOrDefault(
                        c => string.Equals(NormalizeRelPath(c.Path), running, StringComparison.OrdinalIgnoreCase));
                    if (match is null)
                    {
                        break;
                    }
                    currentNode = match;
                }
            }

            FolderTreeView.SelectedItem = currentNode;
        }
        finally
        {
            _suppressTreeSelection = false;
        }
    }

    private async Task EnsureTreeDataPopulatedAsync(FolderTreeNodeData data)
    {
        if (data.ChildrenLoaded)
        {
            return;
        }

        var path = NormalizeRelPath(data.Path);
        if (!_treeCache.TryGetValue(path, out var subDirs))
        {
            try
            {
                var res = await App.CurrentApp.Api.GetFilesAsync(path);
                subDirs = (res.Entries ?? new List<Document>()).Where(e => e.IsDir).ToList();
                _treeCache[path] = subDirs;
            }
            catch
            {
                subDirs = new List<Document>();
            }
        }

        data.Children.Clear();
        foreach (var dir in subDirs.OrderBy(d => d.Name, Comparer<string>.Create(CompareNaturalVietnamese)))
        {
            data.Children.Add(new FolderTreeNodeData
            {
                Name = dir.Name,
                Path = NormalizeRelPath(dir.Path),
                ChildrenLoaded = false,
                HasUnrealizedChildren = true
            });
        }

        data.HasUnrealizedChildren = false;
        data.ChildrenLoaded = true;
    }

    private async void FolderTreeView_Expanding(TreeView sender, TreeViewExpandingEventArgs args)
    {
        var data = args.Item as FolderTreeNodeData ?? args.Node?.Content as FolderTreeNodeData;
        if (data is not null)
        {
            await EnsureTreeDataPopulatedAsync(data);
        }
    }

    private async void FolderTreeView_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (_suppressTreeSelection)
        {
            return;
        }

        var data = args.InvokedItem as FolderTreeNodeData
            ?? (args.InvokedItem as TreeViewNode)?.Content as FolderTreeNodeData;
        if (data is not null)
        {
            await OpenFolderAsync(data.Path, pushHistory: true);
        }
    }

    private void RenderFeaturedDocs()
    {
        _featuredRows.Clear();
        var storage = App.CurrentApp.Storage;
        var customHot = storage.GetCustomHotDocs();

        foreach (var entry in _rawEntries)
        {
            if (entry.IsDir)
            {
                continue;
            }

            var tag = ClassifyFeaturedDoc(entry.Name, customHot);
            if (tag == FeaturedTagKind.None)
            {
                continue;
            }

            _featuredRows.Add(new FeaturedDocViewModel(
                entry,
                tag == FeaturedTagKind.CrashCourse,
                storage.IsDocSaved(entry.Path),
                storage.IsDocInPrintCart(entry.Path)));
        }

        if (_featuredRows.Count == 0)
        {
            FeaturedSectionBorder.Visibility = Visibility.Collapsed;
        }
        else
        {
            FeaturedSectionBorder.Visibility = Visibility.Visible;
            FeaturedCountText.Text = $"{_featuredRows.Count} tài liệu ưu tiên";
        }
    }

    private enum FeaturedTagKind
    {
        None,
        Hot,
        CrashCourse
    }

    private static FeaturedTagKind ClassifyFeaturedDoc(string name, List<string> customHotDocs)
    {
        var norm = ApiService.RemoveVietnameseDiacritics(name);
        if (norm.Contains("cap toc", StringComparison.Ordinal) ||
            norm.Contains("on thi cap toc", StringComparison.Ordinal) ||
            norm.Contains("cap_toc", StringComparison.Ordinal))
        {
            return FeaturedTagKind.CrashCourse;
        }

        if (norm.Contains("hot", StringComparison.Ordinal) ||
            norm.Contains("trong tam", StringComparison.Ordinal) ||
            norm.Contains("de thi", StringComparison.Ordinal) ||
            norm.Contains("de cuong", StringComparison.Ordinal) ||
            norm.Contains("bo de", StringComparison.Ordinal) ||
            norm.Contains("thi thu", StringComparison.Ordinal) ||
            norm.Contains("giua ki", StringComparison.Ordinal) ||
            norm.Contains("cuoi ki", StringComparison.Ordinal) ||
            norm.Contains("de on tap", StringComparison.Ordinal) ||
            customHotDocs.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return FeaturedTagKind.Hot;
        }

        return FeaturedTagKind.None;
    }

    private void RenderFileList()
    {
        var storage = App.CurrentApp.Storage;
        var query = ApiService.RemoveVietnameseDiacritics(SearchBox.Text.Trim());

        var filtered = _rawEntries.Where(entry =>
        {
            var okQuery = string.IsNullOrEmpty(query) ||
                          ApiService.RemoveVietnameseDiacritics(entry.Name).Contains(query, StringComparison.Ordinal);
            if (!okQuery)
            {
                return false;
            }

            if (entry.IsDir || _activeFilter == "all")
            {
                return true;
            }

            return (entry.Name ?? string.Empty).Contains($"({_activeFilter})", StringComparison.OrdinalIgnoreCase);
        }).ToList();

        var dirMultiplier = _sortAscending ? 1 : -1;
        filtered.Sort((a, b) =>
        {
            if (a.IsDir != b.IsDir)
            {
                return a.IsDir ? -1 : 1;
            }

            if (_sortBy == "date")
            {
                var ta = a.Mtime > 0 ? a.Mtime : a.Ctime;
                var tb = b.Mtime > 0 ? b.Mtime : b.Ctime;
                if (Math.Abs(ta - tb) > 0.001)
                {
                    return (ta < tb ? -1 : 1) * dirMultiplier;
                }
            }

            return CompareNaturalVietnamese(a.Name, b.Name) * dirMultiplier;
        });

        _displayedRows.Clear();
        foreach (var entry in filtered)
        {
            _displayedRows.Add(new DocumentRowViewModel(
                entry,
                storage.IsDocSaved(entry.Path),
                storage.IsDocInPrintCart(entry.Path)));
        }

        StatusCountText.Text = $"{_displayedRows.Count} mục";
        if (_displayedRows.Count == 0)
        {
            ExplorerEmptyPanel.Visibility = Visibility.Visible;
            ExplorerEmptyText.Text = (!string.IsNullOrEmpty(query) || _activeFilter != "all")
                ? "Không tìm thấy tệp hoặc thư mục phù hợp."
                : "Thư mục này trống.";
        }
        else
        {
            ExplorerEmptyPanel.Visibility = Visibility.Collapsed;
        }

        UpdateCommandBar();
    }

    private static int CompareNaturalVietnamese(string a, string b)
    {
        var i = 0;
        var j = 0;
        while (i < a.Length && j < b.Length)
        {
            var isDigitA = char.IsDigit(a[i]);
            var isDigitB = char.IsDigit(b[j]);
            if (isDigitA && isDigitB)
            {
                var startA = i;
                while (i < a.Length && char.IsDigit(a[i])) i++;
                var startB = j;
                while (j < b.Length && char.IsDigit(b[j])) j++;

                if (long.TryParse(a[startA..i], out var numA) &&
                    long.TryParse(b[startB..j], out var numB) &&
                    numA != numB)
                {
                    return numA.CompareTo(numB);
                }
            }
            else
            {
                var startA = i;
                while (i < a.Length && !char.IsDigit(a[i])) i++;
                var startB = j;
                while (j < b.Length && !char.IsDigit(b[j])) j++;

                var cmp = ViStringComparer.Compare(a[startA..i], b[startB..j]);
                if (cmp != 0)
                {
                    return cmp;
                }
            }
        }

        return a.Length.CompareTo(b.Length);
    }

    private DocumentRowViewModel? GetSelectedRow() =>
        FilesListView.SelectedItem as DocumentRowViewModel;

    private void UpdateCommandBar()
    {
        var row = GetSelectedRow();
        var isFile = row is not null && !row.Entry.IsDir;

        CmdPreviewButton.IsEnabled = isFile;
        CmdSaveButton.IsEnabled = isFile;
        CmdDownloadButton.IsEnabled = isFile;
        CmdAddPrintButton.IsEnabled = isFile;

        if (isFile && row is not null)
        {
            CmdSaveIcon.Glyph = row.IsSaved ? "\uE735" : "\uE734";
            CmdSaveIcon.Foreground = row.SaveBrush;
            CmdSaveLabel.Text = row.IsSaved ? "Đã lưu" : "Lưu";
            CmdAddPrintLabel.Text = row.IsInPrintCart ? "Đã có trong thuê in" : "Thêm vào thuê in";
            CommandHintText.Text = row.Entry.Name;
            StatusSelectedText.Text = $"Đã chọn 1 tệp · {row.Entry.Name}";
        }
        else
        {
            CmdSaveIcon.Glyph = "\uE734";
            CmdSaveIcon.Foreground = App.CurrentApp.GetThemeBrush("TextFillColorPrimaryBrush");
            CmdSaveLabel.Text = "Lưu";
            CmdAddPrintLabel.Text = "Thêm vào thuê in";
            CommandHintText.Text = row is not null
                ? "Bấm đúp để mở thư mục"
                : "Chọn một tệp để thao tác";
            StatusSelectedText.Text = row is not null ? $"Đã chọn thư mục · {row.Entry.Name}" : string.Empty;
        }
    }

    private void RefreshAllItemStates()
    {
        foreach (var row in _displayedRows)
        {
            row.RefreshStateFromStorage();
        }
        foreach (var feat in _featuredRows)
        {
            feat.RefreshStateFromStorage();
        }
        UpdateCommandBar();
        UpdatePrintCartBadge();
    }

    private void UpdateFilterButtonVisuals()
    {
        var accentBg = App.CurrentApp.GetThemeBrush("BrandAccentBrush");
        var accentFg = App.CurrentApp.GetThemeBrush("BrandAccentInkBrush");
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var defaultFg = App.CurrentApp.GetThemeBrush("TextFillColorSecondaryBrush");

        Button[] buttons = { FilterAllButton, FilterNbButton, FilterCsButton };
        foreach (var btn in buttons)
        {
            var isSelected = string.Equals(btn.Tag as string, _activeFilter, StringComparison.OrdinalIgnoreCase);
            btn.Background = isSelected ? accentBg : transparent;
            btn.Foreground = isSelected ? accentFg : defaultFg;
        }
    }

    private void UpdateSortHeaderVisuals()
    {
        var arrowGlyph = _sortAscending ? "\uE70E" : "\uE70D";
        SortNameArrowIcon.Visibility = _sortBy == "name" ? Visibility.Visible : Visibility.Collapsed;
        SortDateArrowIcon.Visibility = _sortBy == "date" ? Visibility.Visible : Visibility.Collapsed;
        SortNameArrowIcon.Glyph = arrowGlyph;
        SortDateArrowIcon.Glyph = arrowGlyph;
    }

    // ==================== EVENT HANDLERS ====================

    private void FilterButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string filter)
        {
            _activeFilter = filter;
            UpdateFilterButtonVisuals();
            RenderFileList();
        }
    }

    private void SortNameButton_Click(object sender, RoutedEventArgs e)
    {
        if (_sortBy == "name")
        {
            _sortAscending = !_sortAscending;
        }
        else
        {
            _sortBy = "name";
            _sortAscending = true;
        }

        UpdateSortHeaderVisuals();
        RenderFileList();
    }

    private void SortDateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_sortBy == "date")
        {
            _sortAscending = !_sortAscending;
        }
        else
        {
            _sortBy = "date";
            _sortAscending = false;
        }

        UpdateSortHeaderVisuals();
        RenderFileList();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ClearSearchButton.Visibility = string.IsNullOrEmpty(SearchBox.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;
        RenderFileList();
    }

    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        SearchBox.Focus(FocusState.Programmatic);
    }

    private async void NavBackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_historyIndex > 0)
        {
            _historyIndex--;
            await OpenFolderAsync(_history[_historyIndex], pushHistory: false);
        }
    }

    private async void NavForwardButton_Click(object sender, RoutedEventArgs e)
    {
        if (_historyIndex < _history.Count - 1)
        {
            _historyIndex++;
            await OpenFolderAsync(_history[_historyIndex], pushHistory: false);
        }
    }

    private async void NavUpButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentPath))
        {
            return;
        }

        var lastSlash = _currentPath.LastIndexOf('/');
        var parentPath = lastSlash > 0 ? _currentPath[..lastSlash] : string.Empty;
        await OpenFolderAsync(parentPath, pushHistory: true);
    }

    private async void NavRefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshCurrentFolderAsync();
    }

    private void FilesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateCommandBar();
    }

    private async void FilesListView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (GetSelectedRow() is { } row)
        {
            await OpenOrPreviewEntryAsync(row.Entry);
        }
    }

    private async Task OpenOrPreviewEntryAsync(Document entry)
    {
        if (entry.IsDir)
        {
            SearchBox.Text = string.Empty;
            await OpenFolderAsync(entry.Path, pushHistory: true);
            return;
        }

        await OpenPreviewDialogAsync(entry);
    }

    private async Task OpenPreviewDialogAsync(Document entry)
    {
        if (!await EnsureLoggedInAsync("Vui lòng đăng nhập để xem trước tài liệu."))
        {
            return;
        }

        if (XamlRoot is null)
        {
            return;
        }

        var dialog = new PreviewDialog(entry) { XamlRoot = XamlRoot };
        dialog.StateMutated += RefreshAllItemStates;
        await dialog.ShowAsync();
        RefreshAllItemStates();
    }

    private void ToggleSaveDocument(Document entry)
    {
        var saved = App.CurrentApp.Storage.ToggleSavedDoc(entry.Name, entry.Path);
        RefreshAllItemStates();
        ShowBanner(
            saved ? $"Đã lưu \"{entry.Name}\" vào danh sách yêu thích." : $"Đã bỏ lưu \"{entry.Name}\".",
            InfoBarSeverity.Success);
    }

    private async Task DownloadDocumentAsync(Document entry)
    {
        if (!await EnsureLoggedInAsync("Vui lòng đăng nhập để tải tài liệu về máy."))
        {
            return;
        }

        ShowBanner($"Đang tải \"{entry.Name}\"...", InfoBarSeverity.Informational);
        try
        {
            var bytes = await App.CurrentApp.Api.DownloadFileAsync(entry.Path);
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.Downloads,
                SuggestedFileName = Path.GetFileNameWithoutExtension(entry.Name)
            };

            var ext = string.IsNullOrEmpty(entry.Extension) ? ".bin" : entry.Extension;
            picker.FileTypeChoices.Add($"Tệp ({ext})", new List<string> { ext });

            var hwnd = App.CurrentApp.MainAppWindow?.WindowHandle ?? IntPtr.Zero;
            if (hwnd != IntPtr.Zero)
            {
                InitializeWithWindow.Initialize(picker, hwnd);
            }

            var targetFile = await picker.PickSaveFileAsync();
            if (targetFile is null)
            {
                MaterialsInfoBar.IsOpen = false;
                return;
            }

            await FileIO.WriteBytesAsync(targetFile, bytes);
            _ = LogDownloadSafeAsync(entry.Name, entry.Path);
            ShowBanner($"Đã tải thành công \"{targetFile.Name}\".", InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            ShowBanner($"Không thể lưu tệp: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private static async Task LogDownloadSafeAsync(string name, string path)
    {
        try
        {
            await App.CurrentApp.Api.LogDownloadAsync(name, path);
        }
        catch
        {
            // Keep file download UX smooth even if log endpoint fails.
        }
    }

    private async Task AddDocumentToPrintCartAsync(Document entry)
    {
        if (!await EnsureLoggedInAsync("Vui lòng đăng nhập để thêm tài liệu vào Thuê in."))
        {
            return;
        }

        var added = App.CurrentApp.Storage.AddDocToPrintCart(entry.Name, entry.Path);
        RefreshAllItemStates();
        ShowBanner(
            added
                ? $"Đã thêm \"{entry.Name}\" vào danh sách chờ in."
                : $"\"{entry.Name}\" đã có sẵn trong danh sách chờ in.",
            added ? InfoBarSeverity.Success : InfoBarSeverity.Informational);
    }

    // Command Bar Button Clicks
    private async void CmdPreviewButton_Click(object sender, RoutedEventArgs e)
    {
        if (GetSelectedRow() is { } row && !row.Entry.IsDir)
        {
            await OpenPreviewDialogAsync(row.Entry);
        }
    }

    private void CmdSaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (GetSelectedRow() is { } row && !row.Entry.IsDir)
        {
            ToggleSaveDocument(row.Entry);
        }
    }

    private async void CmdDownloadButton_Click(object sender, RoutedEventArgs e)
    {
        if (GetSelectedRow() is { } row && !row.Entry.IsDir)
        {
            await DownloadDocumentAsync(row.Entry);
        }
    }

    private async void CmdAddPrintButton_Click(object sender, RoutedEventArgs e)
    {
        if (GetSelectedRow() is { } row && !row.Entry.IsDir)
        {
            await AddDocumentToPrintCartAsync(row.Entry);
        }
    }

    // Inline Row Button Clicks
    private void RowSaveButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is DocumentRowViewModel row)
        {
            ToggleSaveDocument(row.Entry);
        }
    }

    private async void RowDownloadButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is DocumentRowViewModel row)
        {
            await DownloadDocumentAsync(row.Entry);
        }
    }

    private async void RowAddPrintButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is DocumentRowViewModel row)
        {
            await AddDocumentToPrintCartAsync(row.Entry);
        }
    }

    // Featured Card Button Clicks
    private async void FeaturedPreview_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FeaturedDocViewModel feat)
        {
            await OpenPreviewDialogAsync(feat.Entry);
        }
    }

    private void FeaturedSave_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FeaturedDocViewModel feat)
        {
            ToggleSaveDocument(feat.Entry);
        }
    }

    private async void FeaturedDownload_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FeaturedDocViewModel feat)
        {
            await DownloadDocumentAsync(feat.Entry);
        }
    }

    private async void FeaturedAddPrint_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FeaturedDocViewModel feat)
        {
            await AddDocumentToPrintCartAsync(feat.Entry);
        }
    }

    private async void MaterialsPage_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        var focusedIsTextBox = FocusManager.GetFocusedElement(XamlRoot) is TextBox;
        var altDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu)
            .HasFlag(CoreVirtualKeyStates.Down);

        if (e.Key == VirtualKey.F5)
        {
            e.Handled = true;
            await RefreshCurrentFolderAsync();
            return;
        }

        if (altDown && e.Key == VirtualKey.Left && NavBackButton.IsEnabled)
        {
            e.Handled = true;
            NavBackButton_Click(sender, e);
            return;
        }

        if (altDown && e.Key == VirtualKey.Right && NavForwardButton.IsEnabled)
        {
            e.Handled = true;
            NavForwardButton_Click(sender, e);
            return;
        }

        if (focusedIsTextBox)
        {
            return;
        }

        // '/' key (OEM2 on US keyboard = 191) focuses search box
        if ((int)e.Key == 191)
        {
            e.Handled = true;
            SearchBox.Focus(FocusState.Programmatic);
            return;
        }

        if (e.Key == VirtualKey.Back && NavUpButton.IsEnabled)
        {
            e.Handled = true;
            NavUpButton_Click(sender, e);
            return;
        }

        if (e.Key == VirtualKey.Enter && GetSelectedRow() is { } row)
        {
            e.Handled = true;
            await OpenOrPreviewEntryAsync(row.Entry);
        }
    }

    private void ShowBanner(string message, InfoBarSeverity severity)
    {
        MaterialsInfoBar.Message = message;
        MaterialsInfoBar.Severity = severity;
        MaterialsInfoBar.IsOpen = true;
    }

    private async Task<bool> EnsureLoggedInAsync(string message)
    {
        if (App.CurrentApp.Storage.IsUserLoggedIn())
        {
            return true;
        }

        if (XamlRoot is null)
        {
            return false;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.CurrentApp.CurrentElementTheme,
            Title = "Hiện không thể thao tác",
            Content = message,
            PrimaryButtonText = "Đăng nhập",
            CloseButtonText = "Đóng",
            DefaultButton = ContentDialogButton.Primary
        };

        var res = await dialog.ShowAsync();
        if (res == ContentDialogResult.Primary)
        {
            App.CurrentApp.MainAppWindow?.NavigateToLogin();
        }
        return false;
    }
}
