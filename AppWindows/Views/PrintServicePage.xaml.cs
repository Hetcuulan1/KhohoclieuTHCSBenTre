using Kho_Học_Liệu.Models;
using Kho_Học_Liệu.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace Kho_Học_Liệu.Views;

public sealed class LibCartRowViewModel
{
    public PrintCartFileItem Model { get; }

    public LibCartRowViewModel(PrintCartFileItem model)
    {
        Model = model;
    }

    public string Name => Model.Name;
    public string Path => Model.Path;

    public double QtyDouble
    {
        get => Model.Qty;
        set => Model.Qty = double.IsNaN(value) ? 1 : Math.Clamp((int)Math.Round(value), 1, 99);
    }

    public string Sides
    {
        get => Model.Sides;
        set => Model.Sides = value;
    }

    public string Finish
    {
        get => Model.Finish;
        set => Model.Finish = value;
    }

    public string Type
    {
        get => Model.Type;
        set => Model.Type = value;
    }
}

public sealed class SubjectOrderRowViewModel : INotifyPropertyChanged
{
    private bool _isSelected;
    private double _qty = 1;
    private string _docType = "NB";
    private string _unitPriceLabel = "0 đ";

    public string Subject { get; }
    public string PriceKeyPrefix { get; }
    public bool SupportsModifiedType { get; }

    public SubjectOrderRowViewModel(string subject, string priceKeyPrefix, bool supportsModifiedType)
    {
        Subject = subject;
        PriceKeyPrefix = priceKeyPrefix;
        SupportsModifiedType = supportsModifiedType;
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }
    }

    public double Qty
    {
        get => _qty;
        set
        {
            var clamped = double.IsNaN(value) ? 1 : Math.Clamp(Math.Round(value), 1, 99);
            if (Math.Abs(_qty - clamped) > 0.01)
            {
                _qty = clamped;
                OnPropertyChanged(nameof(Qty));
            }
        }
    }

    public string DocType
    {
        get => SupportsModifiedType ? _docType : "NB";
        set
        {
            var normalized = SupportsModifiedType && string.Equals(value, "CS", StringComparison.OrdinalIgnoreCase)
                ? "CS"
                : "NB";
            if (_docType != normalized)
            {
                _docType = normalized;
                OnPropertyChanged(nameof(DocType));
            }
        }
    }

    public string UnitPriceLabel
    {
        get => _unitPriceLabel;
        set
        {
            if (_unitPriceLabel != value)
            {
                _unitPriceLabel = value;
                OnPropertyChanged(nameof(UnitPriceLabel));
            }
        }
    }

    public Visibility TypeSelectorVisibility => SupportsModifiedType ? Visibility.Visible : Visibility.Collapsed;

    public string ResolvePriceKey()
    {
        if (!SupportsModifiedType)
        {
            return PriceKeyPrefix;
        }

        return $"{PriceKeyPrefix}{DocType}";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class CustomUploadFileViewModel
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    public string SizeText => SizeBytes < 1024 * 1024
        ? $"{SizeBytes / 1024.0:0.#} KB"
        : $"{SizeBytes / (1024.0 * 1024.0):0.##} MB";
}

public sealed class OrderCardViewModel
{
    public PrintOrder Order { get; }

    public OrderCardViewModel(PrintOrder order)
    {
        Order = order;
    }

    public Visibility TomorrowVisibility => Order.ForTomorrow ? Visibility.Visible : Visibility.Collapsed;
    public Visibility PendingActionsVisibility => Order.IsPending ? Visibility.Visible : Visibility.Collapsed;

    public Brush StatusFgBrush => App.CurrentApp.GetThemeBrush(
        Order.IsDone ? "StatusSuccessForegroundBrush" : "StatusWarningForegroundBrush");

    public Brush StatusBgBrush => App.CurrentApp.GetThemeBrush(
        Order.IsDone ? "StatusSuccessBackgroundBrush" : "StatusWarningBackgroundBrush");

    public Brush StatusBorderBrush => App.CurrentApp.GetThemeBrush(
        Order.IsDone ? "StatusSuccessBorderBrush" : "StatusWarningBorderBrush");

    public string MetaSummary
    {
        get
        {
            var created = FormatIsoDate(Order.CreatedAt);
            var cls = string.IsNullOrWhiteSpace(Order.Cls) ? string.Empty : $" · Lớp {Order.Cls}";
            return $"{Order.Name}{cls} · @{Order.Username} · Tạo lúc {created}";
        }
    }

    public string ItemsSummary
    {
        get
        {
            var parts = new List<string>();
            if (Order.Items is { Count: > 0 })
            {
                parts.AddRange(Order.Items.Select(i => $"{i.Subject} x{i.Qty} ({i.Type})"));
            }
            if (Order.LibFiles is { Count: > 0 })
            {
                parts.Add($"Kho học liệu: {string.Join(", ", Order.LibFiles)}");
            }
            if (Order.Files is { Count: > 0 })
            {
                parts.Add($"In riêng ({Order.Qty ?? 1} bản): {string.Join(", ", Order.Files.Select(f => f.Name))}");
            }
            return parts.Count > 0 ? string.Join(" · ", parts) : "Đơn đặt in";
        }
    }

    public string QueueAndNoteSummary
    {
        get
        {
            var segments = new List<string>();
            if (Order.IsPending && Order.Queue is not null)
            {
                segments.Add($"Hàng đợi: còn {Order.Queue.Ahead} đơn phía trước");
            }
            if (Order.Discount > 0)
            {
                segments.Add($"Đã giảm Voucher: {Order.Discount:N0} đ");
            }
            if (Order.Phao)
            {
                segments.Add("Chế độ In phao");
            }
            if (!string.IsNullOrWhiteSpace(Order.Note))
            {
                segments.Add($"Ghi chú: {Order.Note}");
            }
            return string.Join(" · ", segments);
        }
    }

    public Visibility QueueNoteVisibility => string.IsNullOrEmpty(QueueAndNoteSummary)
        ? Visibility.Collapsed
        : Visibility.Visible;

    private static string FormatIsoDate(string? iso)
    {
        if (DateTimeOffset.TryParse(iso, out var dto))
        {
            return dto.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        }
        return iso ?? string.Empty;
    }
}

public sealed partial class PrintServicePage : Page
{
    private readonly ObservableCollection<SubjectOrderRowViewModel> _subjectRows = new();
    private readonly ObservableCollection<LibCartRowViewModel> _libCartRows = new();
    private readonly ObservableCollection<CustomUploadFileViewModel> _customFiles = new();
    private readonly ObservableCollection<OrderCardViewModel> _displayedHistory = new();
    private readonly DispatcherTimer _cutoffTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private Dictionary<string, int> _prices = new(StringComparer.OrdinalIgnoreCase);
    private List<PrintOrder> _allOrders = new();
    private string _activeMainTab = "general";
    private string _activeHistorySubTab = "pending";
    private int _generalStep = 1;
    private bool _suppressDraft;

    public PrintServicePage()
    {
        InitializeComponent();
        InitializeSubjectDefinitions();
        SubjectsItemsControl.ItemsSource = _subjectRows;
        LibCartItemsControl.ItemsSource = _libCartRows;
        CustomFilesListView.ItemsSource = _customFiles;
        HistoryOrdersItemsControl.ItemsSource = _displayedHistory;

        _cutoffTimer.Tick += (_, _) => UpdateCutoffClock();
        Loaded += PrintServicePage_Loaded;
        Unloaded += (_, _) => _cutoffTimer.Stop();
        ActualThemeChanged += (_, _) =>
        {
            UpdateMainTabVisuals();
            UpdateHistorySubTabVisuals();
            RenderHistoryOrders();
        };
    }

    private void InitializeSubjectDefinitions()
    {
        _subjectRows.Clear();
        _subjectRows.Add(new SubjectOrderRowViewModel("Toán", "Toan", supportsModifiedType: false));
        _subjectRows.Add(new SubjectOrderRowViewModel("Văn", "Van", supportsModifiedType: false));
        _subjectRows.Add(new SubjectOrderRowViewModel("Anh", "Anh", supportsModifiedType: false));
        _subjectRows.Add(new SubjectOrderRowViewModel("Lý", "Ly", supportsModifiedType: true));
        _subjectRows.Add(new SubjectOrderRowViewModel("Hóa", "Hoa", supportsModifiedType: true));
        _subjectRows.Add(new SubjectOrderRowViewModel("Sinh", "Sinh", supportsModifiedType: true));
        _subjectRows.Add(new SubjectOrderRowViewModel("Sử", "Su", supportsModifiedType: true));
        _subjectRows.Add(new SubjectOrderRowViewModel("Địa", "Dia", supportsModifiedType: true));
        _subjectRows.Add(new SubjectOrderRowViewModel("GDCD", "Gd", supportsModifiedType: true));
        _subjectRows.Add(new SubjectOrderRowViewModel("Công nghệ", "Cn", supportsModifiedType: true));
        _subjectRows.Add(new SubjectOrderRowViewModel("Tin học", "Tin", supportsModifiedType: true));
    }

    private async void PrintServicePage_Loaded(object sender, RoutedEventArgs e)
    {
        _cutoffTimer.Start();
        UpdateCutoffClock();
        UpdateMainTabVisuals();
        UpdateHistorySubTabVisuals();

        var storage = App.CurrentApp.Storage;
        var devVisible = storage.GetDevMode() ? Visibility.Visible : Visibility.Collapsed;
        GenPhaoCheck.Visibility = devVisible;
        CustomPhaoCheck.Visibility = devVisible;

        LoadLibCartFromStorage();
        PrefillUserFieldsAndDraft();
        await RefreshDataFromServerAsync();
    }

    private void UpdateCutoffClock()
    {
        var now = DateTime.Now;
        var cutoff = new DateTime(now.Year, now.Month, now.Day, 21, 30, 0);
        if (now >= cutoff)
        {
            CutoffCountdownText.Text = "Đã quá 21:30 — đơn sẽ chuyển sang ngày mai";
            CutoffCountdownText.Foreground = App.CurrentApp.GetThemeBrush("StatusErrorForegroundBrush");
        }
        else
        {
            var remaining = cutoff - now;
            CutoffCountdownText.Text = $"Còn {(int)remaining.TotalHours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
            CutoffCountdownText.Foreground = App.CurrentApp.GetThemeBrush("StatusWarningForegroundBrush");
        }
    }

    private void LoadLibCartFromStorage()
    {
        _libCartRows.Clear();
        foreach (var item in App.CurrentApp.Storage.GetPrintRequestFiles())
        {
            _libCartRows.Add(new LibCartRowViewModel(item));
        }
        LibCartSectionBorder.Visibility = _libCartRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PrefillUserFieldsAndDraft()
    {
        _suppressDraft = true;
        try
        {
            var storage = App.CurrentApp.Storage;
            var user = storage.GetCurrentUser();
            var draft = storage.GetPrintDraft();

            if (user is not null)
            {
                if (string.IsNullOrWhiteSpace(GenNameBox.Text)) GenNameBox.Text = user.DisplayName;
                if (string.IsNullOrWhiteSpace(GenClassBox.Text)) GenClassBox.Text = user.ClassName;
                if (string.IsNullOrWhiteSpace(GenPhoneBox.Text)) GenPhoneBox.Text = user.Phone;
                if (string.IsNullOrWhiteSpace(CustomNameBox.Text)) CustomNameBox.Text = user.DisplayName;
                if (string.IsNullOrWhiteSpace(CustomClassBox.Text)) CustomClassBox.Text = user.ClassName;
                if (string.IsNullOrWhiteSpace(CustomPhoneBox.Text)) CustomPhoneBox.Text = user.Phone;
                VoucherBalanceText.Text = $"{user.Voucher:N0} voucher ({user.Voucher * 100L:N0} đ)";
            }

            if (draft is not null)
            {
                if (!string.IsNullOrWhiteSpace(draft.G.Name)) GenNameBox.Text = draft.G.Name;
                if (!string.IsNullOrWhiteSpace(draft.G.Cls)) GenClassBox.Text = draft.G.Cls;
                GenNoteBox.Text = draft.G.Note ?? string.Empty;
                GenPhaoCheck.IsChecked = draft.G.Phao;

                foreach (var row in _subjectRows)
                {
                    if (draft.Subjects.TryGetValue(row.Subject, out var subDraft))
                    {
                        row.IsSelected = subDraft.On;
                        row.Qty = int.TryParse(subDraft.Qty, out var q) ? q : 1;
                        row.DocType = subDraft.Type;
                    }
                }
            }
        }
        finally
        {
            _suppressDraft = false;
        }
    }

    public async Task RefreshDataFromServerAsync()
    {
        PrintInfoBar.IsOpen = false;
        try
        {
            var pricesTask = App.CurrentApp.Api.GetPricesAsync();
            var ordersTask = App.CurrentApp.Api.GetMyOrdersAsync();
            Task? meTask = App.CurrentApp.Storage.IsUserLoggedIn()
                ? App.CurrentApp.Api.GetMeAsync()
                : null;

            await Task.WhenAll(pricesTask, ordersTask);
            if (meTask is not null)
            {
                await meTask;
            }

            _prices = pricesTask.Result.Prices ?? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            UpdateSubjectPriceLabels();

            var user = App.CurrentApp.Storage.GetCurrentUser();
            if (user is not null)
            {
                VoucherBalanceText.Text = $"{user.Voucher:N0} voucher ({user.Voucher * 100L:N0} đ)";
            }

            _allOrders = ordersTask.Result.Orders ?? new List<PrintOrder>();
            UpdateOrderSummaryAndQuickStrip();
            RenderHistoryOrders();
            UpdateLivePriceSummary();
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Warning);
        }
    }

    private void UpdateSubjectPriceLabels()
    {
        foreach (var row in _subjectRows)
        {
            var key = row.ResolvePriceKey();
            var unit = _prices.TryGetValue(key, out var p) ? p : 0;
            row.UnitPriceLabel = unit > 0 ? $"{unit:N0} đ / bản" : "Miễn phí / Chờ báo giá";
        }
    }

    private void UpdateOrderSummaryAndQuickStrip()
    {
        var pending = _allOrders.Where(o => o.IsPending).ToList();
        var doneCount = _allOrders.Count(o => o.IsDone);
        OrdersSummaryText.Text = $"{_allOrders.Count} đơn ({pending.Count} chờ in · {doneCount} xong)";

        SubTabPendingBtn.Content = $"Chờ in ({pending.Count})";
        SubTabDoneBtn.Content = $"Lịch sử hoàn thành ({doneCount})";

        PendingQuickChipsControl.ItemsSource = pending;
        PendingStripBorder.Visibility = pending.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RenderHistoryOrders()
    {
        _displayedHistory.Clear();
        var filtered = _activeHistorySubTab == "pending"
            ? _allOrders.Where(o => o.IsPending).OrderBy(o => o.CreatedAt).ToList()
            : _allOrders.Where(o => o.IsDone).OrderByDescending(o => o.DoneAt ?? o.CreatedAt).ToList();

        foreach (var order in filtered)
        {
            _displayedHistory.Add(new OrderCardViewModel(order));
        }

        HistoryEmptyText.Visibility = _displayedHistory.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SaveDraftNow()
    {
        if (_suppressDraft)
        {
            return;
        }

        var draft = new PrintDraft
        {
            At = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            G = new GeneralOrderDraft
            {
                Name = GenNameBox.Text,
                Cls = GenClassBox.Text,
                Note = GenNoteBox.Text,
                Phao = GenPhaoCheck.IsChecked == true
            },
            C = new CustomOrderDraft
            {
                Name = CustomNameBox.Text,
                Cls = CustomClassBox.Text,
                Qty = ((int)(double.IsNaN(CustomQtyBox.Value) ? 1 : CustomQtyBox.Value)).ToString(),
                Note = CustomNoteBox.Text,
                Phao = CustomPhaoCheck.IsChecked == true
            }
        };

        foreach (var row in _subjectRows)
        {
            draft.Subjects[row.Subject] = new SubjectDraftItem
            {
                On = row.IsSelected,
                Qty = ((int)row.Qty).ToString(),
                Type = row.DocType
            };
        }

        App.CurrentApp.Storage.SetPrintDraft(draft);
        DraftStatusText.Text = $"Đã tự lưu nháp lúc {DateTime.Now:HH:mm:ss}";
    }

    private void UpdateMainTabVisuals()
    {
        GeneralTabPanel.Visibility = _activeMainTab == "general" ? Visibility.Visible : Visibility.Collapsed;
        CustomTabPanel.Visibility = _activeMainTab == "custom" ? Visibility.Visible : Visibility.Collapsed;
        HistoryTabPanel.Visibility = _activeMainTab == "history" ? Visibility.Visible : Visibility.Collapsed;

        var accentBg = App.CurrentApp.GetThemeBrush("BrandAccentBrush");
        var accentFg = App.CurrentApp.GetThemeBrush("BrandAccentInkBrush");
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var defaultFg = App.CurrentApp.GetThemeBrush("TextFillColorSecondaryBrush");

        Button[] tabs = { TabGeneralButton, TabCustomButton, TabHistoryButton };
        foreach (var btn in tabs)
        {
            var isSelected = string.Equals(btn.Tag as string, _activeMainTab, StringComparison.Ordinal);
            btn.Background = isSelected ? accentBg : transparent;
            btn.Foreground = isSelected ? accentFg : defaultFg;
        }
    }

    private void UpdateHistorySubTabVisuals()
    {
        var accentBg = App.CurrentApp.GetThemeBrush("BrandAccentBrush");
        var accentFg = App.CurrentApp.GetThemeBrush("BrandAccentInkBrush");
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var defaultFg = App.CurrentApp.GetThemeBrush("TextFillColorSecondaryBrush");

        Button[] tabs = { SubTabPendingBtn, SubTabDoneBtn };
        foreach (var btn in tabs)
        {
            var isSelected = string.Equals(btn.Tag as string, _activeHistorySubTab, StringComparison.Ordinal);
            btn.Background = isSelected ? accentBg : transparent;
            btn.Foreground = isSelected ? accentFg : defaultFg;
        }
    }

    private void GoToGeneralStep(int step)
    {
        _generalStep = Math.Clamp(step, 1, 3);
        GeneralStep1Panel.Visibility = _generalStep == 1 ? Visibility.Visible : Visibility.Collapsed;
        GeneralStep2Panel.Visibility = _generalStep == 2 ? Visibility.Visible : Visibility.Collapsed;
        GeneralStep3Panel.Visibility = _generalStep == 3 ? Visibility.Visible : Visibility.Collapsed;

        GeneralStepProgress.Value = _generalStep switch
        {
            1 => 33,
            2 => 66,
            _ => 100
        };
        GeneralStepTitleText.Text = _generalStep switch
        {
            1 => "Bước 1 / 3 — Chọn tài liệu theo môn hoặc từ Kho",
            2 => "Bước 2 / 3 — Cấu hình thông tin đơn in",
            _ => "Bước 3 / 3 — Xác nhận & Tính tiền"
        };

        if (_generalStep == 3)
        {
            UpdateLivePriceSummary();
        }
    }

    private void UpdateLivePriceSummary()
    {
        var selectedSubjects = _subjectRows.Where(r => r.IsSelected).ToList();
        long subtotal = 0;
        var summaryParts = new List<string>();

        foreach (var r in selectedSubjects)
        {
            var priceKey = r.ResolvePriceKey();
            var unit = _prices.TryGetValue(priceKey, out var p) ? p : 0;
            var qty = (int)r.Qty;
            subtotal += (long)unit * qty;
            summaryParts.Add($"{r.Subject} x{qty} ({r.DocType})");
        }

        if (_libCartRows.Count > 0)
        {
            summaryParts.Add($"Tệp từ Kho ({_libCartRows.Count}): {string.Join(", ", _libCartRows.Select(x => $"{x.Name} x{x.Model.Qty}"))}");
        }

        var voucherCount = App.CurrentApp.Storage.GetCurrentUser()?.Voucher ?? 0;
        var usableVoucher = (int)Math.Min(voucherCount, subtotal / 100L);
        var discountVnd = usableVoucher * 100L;
        var total = Math.Max(0, subtotal - discountVnd);

        ConfirmRecipientText.Text = $"Người nhận: {GenNameBox.Text.Trim()} · Lớp {GenClassBox.Text.Trim()} · Lấy: {(string.IsNullOrWhiteSpace(GenPickupBox.Text) ? "Sớm nhất có thể" : GenPickupBox.Text.Trim())}";
        ConfirmItemsSummaryText.Text = summaryParts.Count > 0 ? string.Join(" | ", summaryParts) : "Chưa chọn tài liệu";
        ConfirmNoteText.Text = string.IsNullOrWhiteSpace(GenNoteBox.Text)
            ? (GenPhaoCheck.IsChecked == true ? "Tùy chọn: In phao" : string.Empty)
            : $"Ghi chú: {GenNoteBox.Text.Trim()}";

        LiveSubtotalText.Text = $"{subtotal:N0} đ";
        LiveDiscountText.Text = $"-{discountVnd:N0} đ ({usableVoucher} voucher)";
        LiveTotalText.Text = $"{total:N0} đ";
        LivePriceHintText.Text = _libCartRows.Count > 0
            ? $"Còn lại {Math.Max(0, voucherCount - usableVoucher):N0} voucher · Tệp từ Kho Học Liệu sẽ được Admin báo giá bổ sung."
            : $"Còn lại sau đơn: {Math.Max(0, voucherCount - usableVoucher):N0} voucher.";
    }

    // ==================== EVENT HANDLERS ====================

    private void MainTabButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tab)
        {
            _activeMainTab = tab;
            UpdateMainTabVisuals();
        }
    }

    private void HistorySubTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string sub)
        {
            _activeHistorySubTab = sub;
            UpdateHistorySubTabVisuals();
            RenderHistoryOrders();
        }
    }

    private void JumpToHistory_Click(object sender, RoutedEventArgs e)
    {
        _activeMainTab = "history";
        _activeHistorySubTab = "pending";
        UpdateMainTabVisuals();
        UpdateHistorySubTabVisuals();
        RenderHistoryOrders();
    }

    private async void RefreshAllButton_Click(object sender, RoutedEventArgs e)
    {
        LoadLibCartFromStorage();
        await RefreshDataFromServerAsync();
    }

    private void ClearLibCartButton_Click(object sender, RoutedEventArgs e)
    {
        _libCartRows.Clear();
        App.CurrentApp.Storage.SetPrintRequestFiles(new List<PrintCartFileItem>());
        LibCartSectionBorder.Visibility = Visibility.Collapsed;
    }

    private void RemoveLibCartItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string path)
        {
            var match = _libCartRows.FirstOrDefault(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                _libCartRows.Remove(match);
                App.CurrentApp.Storage.SetPrintRequestFiles(_libCartRows.Select(r => r.Model).ToList());
                LibCartSectionBorder.Visibility = _libCartRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    private void ClearSubjectsButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in _subjectRows)
        {
            row.IsSelected = false;
            row.Qty = 1;
        }
        SaveDraftNow();
    }

    private void SubjectOption_Changed(object sender, RoutedEventArgs e)
    {
        UpdateSubjectPriceLabels();
        SaveDraftNow();
    }

    private void SubjectQty_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        SaveDraftNow();
    }

    private void SubjectType_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateSubjectPriceLabels();
        SaveDraftNow();
    }

    private void GeneralDraftInput_Changed(object sender, TextChangedEventArgs e) => SaveDraftNow();

    private void GeneralPhao_Click(object sender, RoutedEventArgs e) => SaveDraftNow();

    private void GeneralStep1Next_Click(object sender, RoutedEventArgs e)
    {
        PrintInfoBar.IsOpen = false;
        if (!_subjectRows.Any(r => r.IsSelected) && _libCartRows.Count == 0)
        {
            ShowBanner("Vui lòng chọn ít nhất 1 môn học hoặc 1 tệp từ Kho Học Liệu.", InfoBarSeverity.Warning);
            return;
        }
        GoToGeneralStep(2);
    }

    private void GeneralStep2Back_Click(object sender, RoutedEventArgs e) => GoToGeneralStep(1);

    private void GeneralStep2Next_Click(object sender, RoutedEventArgs e)
    {
        PrintInfoBar.IsOpen = false;
        if (string.IsNullOrWhiteSpace(GenNameBox.Text))
        {
            ShowBanner("Vui lòng nhập Họ và tên người nhận.", InfoBarSeverity.Error);
            return;
        }
        if (string.IsNullOrWhiteSpace(GenClassBox.Text))
        {
            ShowBanner("Vui lòng nhập Lớp.", InfoBarSeverity.Error);
            return;
        }
        GoToGeneralStep(3);
    }

    private void GeneralStep3Back_Click(object sender, RoutedEventArgs e) => GoToGeneralStep(2);

    private async void BtnSubmitGeneralOrder_Click(object sender, RoutedEventArgs e)
    {
        PrintInfoBar.IsOpen = false;
        BtnSubmitGeneralOrder.IsEnabled = false;

        try
        {
            var req = new CreateOrderRequest
            {
                Name = GenNameBox.Text.Trim(),
                Cls = GenClassBox.Text.Trim(),
                Phone = GenPhoneBox.Text.Trim(),
                Note = GenNoteBox.Text.Trim(),
                Phao = GenPhaoCheck.IsChecked == true,
                PickupTime = GenPickupBox.Text.Trim(),
                Items = _subjectRows.Where(r => r.IsSelected).Select(r => new OrderItem
                {
                    Subject = r.Subject,
                    Qty = (int)r.Qty,
                    Type = r.DocType
                }).ToList(),
                LibFiles = _libCartRows.Select(f => $"{f.Name} (x{f.Model.Qty}, {f.Sides} mặt, {f.Finish}, {f.Type})").ToList(),
                LibPaths = _libCartRows.Select(f => f.Path).ToList()
            };

            var res = await App.CurrentApp.Api.CreateOrderAsync(req);

            App.CurrentApp.Storage.SetPrintRequestFiles(new List<PrintCartFileItem>());
            App.CurrentApp.Storage.SetPrintDraft(null);
            LoadLibCartFromStorage();
            ClearSubjectsButton_Click(sender, e);
            GoToGeneralStep(1);
            await RefreshDataFromServerAsync();

            var code = res.Order?.Code ?? string.Empty;
            var msg = res.Order?.ForTomorrow == true
                ? $"Đã tạo đơn {code} (hẹn in ngày mai do đã qua 21:30)."
                : $"Đã gửi đơn in {code} thành công.";
            ShowBanner(msg, InfoBarSeverity.Success);
            JumpToHistory_Click(sender, e);
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, ex.StatusCode == HttpStatusCode.Conflict ? InfoBarSeverity.Warning : InfoBarSeverity.Error);
        }
        finally
        {
            BtnSubmitGeneralOrder.IsEnabled = true;
        }
    }

    // ==================== TAB 2: CUSTOM FILES ====================

    private async void PickCustomFilesButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            ViewMode = PickerViewMode.List
        };
        picker.FileTypeFilter.Add(".pdf");
        picker.FileTypeFilter.Add(".docx");

        var hwnd = App.CurrentApp.MainAppWindow?.WindowHandle ?? IntPtr.Zero;
        if (hwnd != IntPtr.Zero)
        {
            InitializeWithWindow.Initialize(picker, hwnd);
        }

        var files = await picker.PickMultipleFilesAsync();
        if (files is null || files.Count == 0)
        {
            return;
        }

        foreach (var file in files)
        {
            if (_customFiles.Count >= 10)
            {
                ShowBanner("Tối đa 10 tệp cho mỗi đơn in riêng.", InfoBarSeverity.Warning);
                break;
            }

            var info = new FileInfo(file.Path);
            if (info.Length > 15 * 1024 * 1024)
            {
                ShowBanner($"{file.Name} vượt quá giới hạn 15 MB.", InfoBarSeverity.Error);
                continue;
            }

            if (!_customFiles.Any(f => string.Equals(f.FullPath, file.Path, StringComparison.OrdinalIgnoreCase)))
            {
                _customFiles.Add(new CustomUploadFileViewModel
                {
                    Name = file.Name,
                    FullPath = file.Path,
                    SizeBytes = info.Length
                });
            }
        }
    }

    private void RemoveCustomFile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string path)
        {
            var match = _customFiles.FirstOrDefault(f => string.Equals(f.FullPath, path, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                _customFiles.Remove(match);
            }
        }
    }

    private async void BtnSubmitCustomOrder_Click(object sender, RoutedEventArgs e)
    {
        PrintInfoBar.IsOpen = false;
        if (_customFiles.Count == 0)
        {
            ShowBanner("Vui lòng chọn ít nhất 1 tệp (.pdf hoặc .docx).", InfoBarSeverity.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(CustomNameBox.Text) || string.IsNullOrWhiteSpace(CustomClassBox.Text))
        {
            ShowBanner("Vui lòng nhập đầy đủ Họ và tên và Lớp.", InfoBarSeverity.Error);
            return;
        }

        BtnSubmitCustomOrder.IsEnabled = false;
        try
        {
            var qty = double.IsNaN(CustomQtyBox.Value) ? 1 : Math.Clamp((int)CustomQtyBox.Value, 1, 99);
            var res = await App.CurrentApp.Api.CreateCustomOrderAsync(
                CustomNameBox.Text.Trim(),
                CustomClassBox.Text.Trim(),
                CustomPhoneBox.Text.Trim(),
                qty,
                CustomNoteBox.Text.Trim(),
                CustomPhaoCheck.IsChecked == true,
                string.Empty,
                _customFiles.Select(f => f.FullPath));

            _customFiles.Clear();
            CustomNoteBox.Text = string.Empty;
            CustomQtyBox.Value = 1;
            await RefreshDataFromServerAsync();

            ShowBanner($"Đã gửi đơn in riêng {res.Order?.Code} thành công.", InfoBarSeverity.Success);
            JumpToHistory_Click(sender, e);
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            BtnSubmitCustomOrder.IsEnabled = true;
        }
    }

    // ==================== TAB 3: HISTORY ACTIONS ====================

    private async void ZaloContactOrder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string code) return;
        var order = _allOrders.FirstOrDefault(o => o.Code == code);
        if (order is null) return;

        var pkg = new DataPackage();
        pkg.SetText($"Đơn {order.Code} - {order.Name} (Lớp {order.Cls}) - {order.DisplayTotal}");
        Clipboard.SetContent(pkg);

        await Launcher.LaunchUriAsync(new Uri("https://zalo.me/0978033152"));
        ShowBanner($"Đã sao chép tóm tắt đơn {code} vào Clipboard và mở Zalo Admin (0978033152).", InfoBarSeverity.Informational);
    }

    private void ReorderButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string code) return;
        var order = _allOrders.FirstOrDefault(o => o.Code == code);
        if (order is null) return;

        if (order.IsCustom)
        {
            CustomNameBox.Text = order.Name;
            CustomClassBox.Text = order.Cls;
            CustomQtyBox.Value = order.Qty ?? 1;
            CustomNoteBox.Text = order.Note;
            _activeMainTab = "custom";
            UpdateMainTabVisuals();
            ShowBanner($"Đã điền lại thông tin đơn {code}. Vui lòng chọn lại tệp để gửi.", InfoBarSeverity.Informational);
        }
        else
        {
            foreach (var row in _subjectRows)
            {
                var found = order.Items?.FirstOrDefault(i => string.Equals(i.Subject, row.Subject, StringComparison.OrdinalIgnoreCase));
                row.IsSelected = found is not null;
                row.Qty = found?.Qty ?? 1;
                row.DocType = found?.Type ?? "NB";
            }
            GenNameBox.Text = order.Name;
            GenClassBox.Text = order.Cls;
            GenNoteBox.Text = order.Note;
            _activeMainTab = "general";
            GoToGeneralStep(1);
            UpdateMainTabVisuals();
            ShowBanner($"Đã nạp lại danh sách môn từ đơn {code}.", InfoBarSeverity.Success);
        }
    }

    private async void EditOrderButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string code || XamlRoot is null) return;
        var order = _allOrders.FirstOrDefault(o => o.Code == code);
        if (order is null || !order.IsPending) return;

        var nameBox = new TextBox { Header = "Họ và tên", Text = order.Name, CornerRadius = new CornerRadius(4) };
        var clsBox = new TextBox { Header = "Lớp", Text = order.Cls, CornerRadius = new CornerRadius(4) };
        var noteBox = new TextBox { Header = "Ghi chú", Text = order.Note, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 80, CornerRadius = new CornerRadius(4) };
        var stack = new StackPanel { Spacing = 10, MinWidth = 360 };
        stack.Children.Add(nameBox);
        stack.Children.Add(clsBox);
        stack.Children.Add(noteBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.CurrentApp.CurrentElementTheme,
            Title = $"Chỉnh sửa đơn {order.Code}",
            Content = stack,
            PrimaryButtonText = "Lưu thay đổi",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            if (order.IsCustom)
            {
                var keep = Enumerable.Range(0, order.Files?.Count ?? 0).ToList();
                await App.CurrentApp.Api.UpdateMyCustomOrderAsync(
                    order.Code,
                    nameBox.Text.Trim(),
                    clsBox.Text.Trim(),
                    order.Qty ?? 1,
                    noteBox.Text.Trim(),
                    order.Phao,
                    keep,
                    Array.Empty<string>());
            }
            else
            {
                await App.CurrentApp.Api.UpdateMyOrderAsync(order.Code, new CreateOrderRequest
                {
                    Name = nameBox.Text.Trim(),
                    Cls = clsBox.Text.Trim(),
                    Phone = order.Phone,
                    Note = noteBox.Text.Trim(),
                    Phao = order.Phao,
                    Items = order.Items ?? new List<OrderItem>(),
                    LibFiles = order.LibFiles ?? new List<string>(),
                    LibPaths = order.LibPaths ?? new List<string>(),
                    PickupTime = order.PickupTime ?? string.Empty
                });
            }

            await RefreshDataFromServerAsync();
            ShowBanner($"Đã cập nhật đơn {order.Code}.", InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void DeleteOrderByTag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string code || XamlRoot is null) return;

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.CurrentApp.CurrentElementTheme,
            Title = "Xóa đơn đặt in",
            Content = $"Bạn có chắc chắn muốn xóa đơn {code}? Voucher đã trừ sẽ được hoàn lại.",
            PrimaryButtonText = "Xóa đơn",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            await App.CurrentApp.Api.DeleteMyOrderAsync(code);
            await RefreshDataFromServerAsync();
            ShowBanner($"Đã xóa đơn {code} và hoàn voucher.", InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
    }

    private void ShowBanner(string message, InfoBarSeverity severity)
    {
        PrintInfoBar.Message = message;
        PrintInfoBar.Severity = severity;
        PrintInfoBar.IsOpen = true;
    }
}
