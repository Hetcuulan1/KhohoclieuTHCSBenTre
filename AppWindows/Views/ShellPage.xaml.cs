using Kho_Học_Liệu.Models;
using Kho_Học_Liệu.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Kho_Học_Liệu.Views;

public sealed partial class ShellPage : Page
{
    private bool _suppressNavPersist = true;
    private bool _suppressSelectionChange;
    private bool _suppressSettingsToggle;
    private string _activeTag = "Dashboard";
    private string? _pendingMaterialsPath;

    public ShellPage()
    {
        InitializeComponent();
        TermsContentTextBlock.Text = App.OfficialTermsText;
        Loaded += ShellPage_Loaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is string tag && !string.IsNullOrWhiteSpace(tag))
        {
            _activeTag = tag;
        }
    }

    private async void ShellPage_Loaded(object sender, RoutedEventArgs e)
    {
        _suppressNavPersist = true;
        try
        {
            RefreshUserAndNavVisibility();
            RootNavView.IsPaneOpen = App.CurrentApp.Storage.GetIsPaneOpen();
            UpdateFooterLayoutForPaneState(RootNavView.IsPaneOpen);
        }
        finally
        {
            _suppressNavPersist = false;
        }

        // Enqueue selection synchronization after initial template pass so FooterMenuItems indicator renders reliably
        DispatcherQueue.TryEnqueue(async () =>
        {
            SelectNavigationItem(_activeTag);
            await ActivateSectionAsync(_activeTag);
        });

        if (App.CurrentApp.Storage.IsUserLoggedIn())
        {
            await RefreshUserProfileFromServerAsync();
        }
    }

    public void RefreshUserAndNavVisibility()
    {
        var storage = App.CurrentApp.Storage;
        var user = storage.GetCurrentUser();
        var isLoggedIn = storage.IsUserLoggedIn();

        // PrintService & AdminDashboard always visible in left nav (PrintService open for both Students and Admins)
        NavPrintItem.Visibility = Visibility.Visible;
        NavAdminItem.Visibility = Visibility.Visible;

        var isLight = string.Equals(storage.GetSiteTheme(), "light", StringComparison.OrdinalIgnoreCase);
        var themeGlyph = isLight ? "\uE706" : "\uE708";
        FooterThemeIcon.Glyph = themeGlyph;
        CollapsedThemeIcon.Glyph = themeGlyph;

        if (isLoggedIn && user is not null)
        {
            var initials = user.Initials;
            FooterAvatarInitials.Text = initials;
            CollapsedAvatarInitials.Text = initials;
            DashAvatarInitials.Text = initials;

            FooterUserNameText.Text = user.DisplayName;
            FooterContributionLineText.Text = $"{user.EffectiveTotalDonated:N0} đ · {user.Voucher:N0} voucher";

            FooterAuthActionIcon.Glyph = "\uE7E8";
            ToolTipService.SetToolTip(FooterAuthActionButton, "Đăng xuất");
            FlyoutAuthMenuItem.Text = "Đăng xuất";
            CollapsedFlyoutAuthItem.Text = "Đăng xuất";

            DashFullnameText.Text = user.DisplayName;
            DashRoleText.Text = user.IsAdminRole ? "Admin" : user.Role;
            DashMetaText.Text = $"Mã tài khoản: {user.EffectiveUid} · Lớp {user.ClassName} · @{user.Username}";
            DashQuickAuthButton.Visibility = Visibility.Collapsed;
            DashManageAccountButton.Visibility = Visibility.Visible;

            StatSpentText.Text = $"{user.EffectiveTotalDonated:N0} đ";
            StatDoneText.Text = user.OrdersDone.ToString();
            StatPendingText.Text = user.OrdersPending.ToString();
            StatVoucherText.Text = $"{user.Voucher:N0}";

            _ = LoadFooterAvatarAsync(user.EffectiveUid);
        }
        else
        {
            FooterAvatarEllipse.Visibility = Visibility.Collapsed;
            FooterAvatarInitials.Text = "KH";
            CollapsedAvatarInitials.Text = "KH";
            DashAvatarInitials.Text = "KH";

            FooterUserNameText.Text = "Khách";
            FooterContributionLineText.Text = "Nhấn để đăng nhập";

            FooterAuthActionIcon.Glyph = "\uE8D7";
            ToolTipService.SetToolTip(FooterAuthActionButton, "Đăng nhập");
            FlyoutAuthMenuItem.Text = "Đăng nhập";
            CollapsedFlyoutAuthItem.Text = "Đăng nhập";

            DashFullnameText.Text = "Khách tham quan";
            DashRoleText.Text = "Khách";
            DashMetaText.Text = "Đăng nhập để tải tài liệu, đặt đơn thuê in và tích điểm đóng góp.";
            DashQuickAuthButton.Visibility = Visibility.Visible;
            DashManageAccountButton.Visibility = Visibility.Collapsed;

            StatSpentText.Text = "0 đ";
            StatDoneText.Text = "0";
            StatPendingText.Text = "0";
            StatVoucherText.Text = "0";
        }
    }

    private async Task LoadFooterAvatarAsync(string uid)
    {
        if (string.IsNullOrWhiteSpace(uid))
        {
            return;
        }

        try
        {
            var bytes = await App.CurrentApp.Api.GetAvatarBytesAsync(uid);
            if (bytes.Length == 0)
            {
                return;
            }

            using var stream = new MemoryStream(bytes);
            var ras = stream.AsRandomAccessStream();
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(ras);
            FooterAvatarImageBrush.ImageSource = bitmap;
            FooterAvatarEllipse.Visibility = Visibility.Visible;
        }
        catch
        {
            FooterAvatarEllipse.Visibility = Visibility.Collapsed;
        }
    }

    private async Task RefreshUserProfileFromServerAsync()
    {
        try
        {
            var me = await App.CurrentApp.Api.GetMeAsync();
            RefreshUserAndNavVisibility();

            if (me.Config?.NavState is "expand" or "collapse")
            {
                var desiredOpen = me.Config.NavState == "expand";
                if (RootNavView.IsPaneOpen != desiredOpen)
                {
                    _suppressNavPersist = true;
                    try
                    {
                        RootNavView.IsPaneOpen = desiredOpen;
                        UpdateFooterLayoutForPaneState(desiredOpen);
                    }
                    finally
                    {
                        _suppressNavPersist = false;
                    }
                }
            }
        }
        catch (ApiException ex)
        {
            ShowShellInfo($"Không thể đồng bộ hồ sơ: {ex.Message}", InfoBarSeverity.Warning);
        }
    }

    private NavigationViewItem ResolveItemByTag(string tag) => tag switch
    {
        "Dashboard" => NavDashboardItem,
        "Materials" => NavMaterialsItem,
        "PrintService" => NavPrintItem,
        "AdminDashboard" => NavAdminItem,
        "UserDashboard" => NavAccountItem,
        "Settings" => NavSettingsItem,
        "Terms" => NavTermsItem,
        _ => NavDashboardItem
    };

    public void SelectNavigationItem(string tag)
    {
        _activeTag = tag;
        var target = ResolveItemByTag(tag);

        if (!ReferenceEquals(RootNavView.SelectedItem, target))
        {
            _suppressSelectionChange = true;
            try
            {
                RootNavView.SelectedItem = target;
            }
            finally
            {
                _suppressSelectionChange = false;
            }
        }
    }

    private async void RootNavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_suppressSelectionChange)
        {
            return;
        }

        if (args.SelectedItemContainer is not NavigationViewItem item || item.Tag is not string tag)
        {
            return;
        }

        var previousTag = _activeTag;

        if ((tag == "PrintService" || tag == "UserDashboard") && !App.CurrentApp.Storage.IsUserLoggedIn())
        {
            var msg = tag == "PrintService"
                ? "Vui lòng đăng nhập để mở tính năng Thuê In Tài Liệu."
                : "Vui lòng đăng nhập để quản lý thông tin tài khoản.";
            SelectNavigationItem(previousTag);
            await PromptLoginRequiredAsync(msg);
            return;
        }

        if (tag == "AdminDashboard" && !App.CurrentApp.Storage.HasAdminAccess())
        {
            var unlocked = App.CurrentApp.MainAppWindow is not null &&
                           await App.CurrentApp.MainAppWindow.PromptAdminUnlockAsync();
            if (!unlocked)
            {
                SelectNavigationItem(previousTag);
                return;
            }
        }

        _activeTag = tag;
        await ActivateSectionAsync(tag);
    }

    private async Task ActivateSectionAsync(string tag)
    {
        ShellInfoBar.IsOpen = false;

        if (tag == "Materials" || tag == "PrintService" || tag == "UserDashboard")
        {
            InlineSectionsScrollViewer.Visibility = Visibility.Collapsed;
            ContentHostFrame.Visibility = Visibility.Visible;

            if (tag == "Materials")
            {
                if (ContentHostFrame.Content is not MaterialsPage || !string.IsNullOrEmpty(_pendingMaterialsPath))
                {
                    ContentHostFrame.Navigate(
                        typeof(MaterialsPage),
                        _pendingMaterialsPath,
                        new SuppressNavigationTransitionInfo());
                }
                _pendingMaterialsPath = null;
            }
            else if (tag == "PrintService")
            {
                ContentHostFrame.Navigate(
                    typeof(PrintServicePage),
                    null,
                    new SuppressNavigationTransitionInfo());
            }
            else if (tag == "UserDashboard")
            {
                ContentHostFrame.Navigate(
                    typeof(UserDashboardPage),
                    null,
                    new SuppressNavigationTransitionInfo());
                if (ContentHostFrame.Content is UserDashboardPage userPage)
                {
                    userPage.ProfileUpdated -= RefreshUserAndNavVisibility;
                    userPage.ProfileUpdated += RefreshUserAndNavVisibility;
                }
            }
            return;
        }

        ContentHostFrame.Visibility = Visibility.Collapsed;
        InlineSectionsScrollViewer.Visibility = Visibility.Visible;
        InlineSectionsScrollViewer.ChangeView(null, 0, null, disableAnimation: true);

        DashboardSection.Visibility = Visibility.Collapsed;
        AdminSection.Visibility = Visibility.Collapsed;
        SettingsSection.Visibility = Visibility.Collapsed;
        TermsSection.Visibility = Visibility.Collapsed;

        switch (tag)
        {
            case "Dashboard":
                SectionEyebrowText.Text = "Không gian học tập";
                SectionTitleText.Text = "Trang chủ / Dashboard";
                SectionRefreshButton.Visibility = Visibility.Visible;
                DashboardSection.Visibility = Visibility.Visible;
                await LoadDashboardDataAsync();
                break;

            case "AdminDashboard":
                SectionEyebrowText.Text = "Quản trị hệ thống";
                SectionTitleText.Text = "Admin Dashboard";
                SectionRefreshButton.Visibility = Visibility.Visible;
                AdminSection.Visibility = Visibility.Visible;
                await LoadAdminOverviewAsync();
                break;

            case "Settings":
                SectionEyebrowText.Text = "Hệ thống";
                SectionTitleText.Text = "Cài đặt";
                SectionRefreshButton.Visibility = Visibility.Collapsed;
                SettingsSection.Visibility = Visibility.Visible;
                LoadSettingsControls();
                break;

            case "Terms":
                SectionEyebrowText.Text = "Pháp lý & Hướng dẫn";
                SectionTitleText.Text = "Điều khoản dịch vụ & Thỏa thuận";
                SectionRefreshButton.Visibility = Visibility.Collapsed;
                TermsSection.Visibility = Visibility.Visible;
                break;
        }
    }

    private async Task LoadDashboardDataAsync()
    {
        if (App.CurrentApp.Storage.IsUserLoggedIn())
        {
            try
            {
                await App.CurrentApp.Api.GetMeAsync();
                RefreshUserAndNavVisibility();
            }
            catch (ApiException ex)
            {
                ShowShellInfo(ex.Message, InfoBarSeverity.Warning);
            }
        }

        try
        {
            var hl = await App.CurrentApp.Api.GetHighlightsAsync(4);
            HighlightsListView.ItemsSource = hl.Entries;
        }
        catch (ApiException ex)
        {
            HighlightsListView.ItemsSource = null;
            ShowShellInfo(ex.Message, InfoBarSeverity.Warning);
        }
    }

    private async Task LoadAdminOverviewAsync()
    {
        try
        {
            var data = await App.CurrentApp.Api.GetAdminDataAsync();
            AdminTotalUsersText.Text = data.Users.Count.ToString();
            AdminTotalOrdersText.Text = data.Orders.Count.ToString();
            AdminOrdersListView.ItemsSource = data.Orders.Take(30).ToList();
        }
        catch (ApiException ex)
        {
            ShowShellInfo(ex.Message, InfoBarSeverity.Error);
        }
    }

    private void LoadSettingsControls()
    {
        _suppressSettingsToggle = true;
        try
        {
            var storage = App.CurrentApp.Storage;
            SettingsThemeSwitch.IsOn = string.Equals(storage.GetSiteTheme(), "light", StringComparison.OrdinalIgnoreCase);
            SettingsPerfSwitch.IsOn = storage.GetPerfMode() == true;
            SettingsDevSwitch.IsOn = storage.GetDevMode();
        }
        finally
        {
            _suppressSettingsToggle = false;
        }
    }

    private void SettingsThemeSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppressSettingsToggle)
        {
            return;
        }

        var nextTheme = SettingsThemeSwitch.IsOn ? "light" : "dark";
        App.CurrentApp.ApplyTheme(nextTheme);
        RefreshUserAndNavVisibility();
    }

    private void SettingsPerfSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppressSettingsToggle)
        {
            return;
        }

        App.CurrentApp.Storage.SetPerfMode(SettingsPerfSwitch.IsOn);
    }

    private async void SettingsDevSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppressSettingsToggle)
        {
            return;
        }

        if (!SettingsDevSwitch.IsOn)
        {
            App.CurrentApp.Storage.SetDevMode(false);
            return;
        }

        var codeBox = new PasswordBox
        {
            Header = "Mã Development Mode (DEV_CODE)",
            PlaceholderText = "Nhập mã xác thực...",
            CornerRadius = new CornerRadius(4)
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.CurrentApp.CurrentElementTheme,
            Title = "Bật Development Mode",
            Content = codeBox,
            PrimaryButtonText = "Xác nhận",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Primary
        };

        var res = await dialog.ShowAsync();
        if (res != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(codeBox.Password))
        {
            _suppressSettingsToggle = true;
            SettingsDevSwitch.IsOn = false;
            _suppressSettingsToggle = false;
            return;
        }

        try
        {
            await App.CurrentApp.Api.VerifySecretCodeAsync("dev", codeBox.Password.Trim());
            App.CurrentApp.Storage.SetDevMode(true);
            ShowShellInfo("Đã bật Development Mode.", InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            _suppressSettingsToggle = true;
            SettingsDevSwitch.IsOn = false;
            _suppressSettingsToggle = false;
            ShowShellInfo(ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void SettingsFeedbackButton_Click(object sender, RoutedEventArgs e)
    {
        var messageBox = new TextBox
        {
            Header = "Nội dung góp ý (tối thiểu 3 ký tự)",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 110,
            CornerRadius = new CornerRadius(4)
        };
        var contactBox = new TextBox
        {
            Header = "Thông tin liên hệ (Tùy chọn)",
            PlaceholderText = "Zalo hoặc Email...",
            CornerRadius = new CornerRadius(4)
        };
        var panel = new StackPanel { Spacing = 10, MinWidth = 360 };
        panel.Children.Add(messageBox);
        panel.Children.Add(contactBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.CurrentApp.CurrentElementTheme,
            Title = "Đóng góp ý kiến",
            Content = panel,
            PrimaryButtonText = "Gửi góp ý",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Primary
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
        {
            return;
        }

        try
        {
            await App.CurrentApp.Api.SubmitFeedbackAsync(
                messageBox.Text.Trim(),
                contactBox.Text.Trim(),
                "WinUI_Settings");
            ShowShellInfo("Cảm ơn bạn! Góp ý đã được gửi thành công.", InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            ShowShellInfo(ex.Message, InfoBarSeverity.Error);
        }
    }

    private void RootNavView_PaneOpened(NavigationView sender, object args)
    {
        UpdateFooterLayoutForPaneState(isOpen: true);
        PersistPaneState(isOpen: true);
    }

    private void RootNavView_PaneClosed(NavigationView sender, object args)
    {
        UpdateFooterLayoutForPaneState(isOpen: false);
        PersistPaneState(isOpen: false);
    }

    private void UpdateFooterLayoutForPaneState(bool isOpen)
    {
        ExpandedFooterPanel.Visibility = isOpen ? Visibility.Visible : Visibility.Collapsed;
        CollapsedFooterPanel.Visibility = isOpen ? Visibility.Collapsed : Visibility.Visible;
    }

    private void PersistPaneState(bool isOpen)
    {
        if (_suppressNavPersist)
        {
            return;
        }

        App.CurrentApp.Storage.SetIsPaneOpen(isOpen);
        if (App.CurrentApp.Storage.IsUserLoggedIn())
        {
            _ = SyncPaneStateToServerAsync(isOpen);
        }
    }

    private static async Task SyncPaneStateToServerAsync(bool isOpen)
    {
        try
        {
            await App.CurrentApp.Api.SaveNavStateAsync(isOpen);
        }
        catch
        {
            // Local preference remains saved even when backend sync fails temporarily.
        }
    }

    private void FooterThemeButton_Click(object sender, RoutedEventArgs e)
    {
        var current = App.CurrentApp.Storage.GetSiteTheme();
        var next = string.Equals(current, "light", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
        App.CurrentApp.ApplyTheme(next);
        RefreshUserAndNavVisibility();

        if (_activeTag == "Settings")
        {
            LoadSettingsControls();
        }
    }

    private async void FooterAuthActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (!App.CurrentApp.Storage.IsUserLoggedIn())
        {
            App.CurrentApp.MainAppWindow?.NavigateToLogin();
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.CurrentApp.CurrentElementTheme,
            Title = "Đăng xuất",
            Content = "Bạn có chắc chắn muốn đăng xuất khỏi tài khoản hiện tại?",
            PrimaryButtonText = "Đăng xuất",
            CloseButtonText = "Ở lại",
            DefaultButton = ContentDialogButton.Close
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await App.CurrentApp.Api.LogoutAsync();
            App.CurrentApp.Storage.SetAdminCode(null);
            App.CurrentApp.MainAppWindow?.NavigateToLogin();
        }
    }

    private async void FlyoutOpenAccount_Click(object sender, RoutedEventArgs e)
    {
        if (!App.CurrentApp.Storage.IsUserLoggedIn())
        {
            App.CurrentApp.MainAppWindow?.NavigateToLogin();
            return;
        }

        SelectNavigationItem("UserDashboard");
        await ActivateSectionAsync("UserDashboard");
    }

    private async void DashManageAccountButton_Click(object sender, RoutedEventArgs e)
    {
        SelectNavigationItem("UserDashboard");
        await ActivateSectionAsync("UserDashboard");
    }

    private void DashQuickAuthButton_Click(object sender, RoutedEventArgs e)
    {
        App.CurrentApp.MainAppWindow?.NavigateToLogin();
    }

    private async void JumpToMaterials_Click(object sender, RoutedEventArgs e)
    {
        SelectNavigationItem("Materials");
        await ActivateSectionAsync("Materials");
    }

    private async void HighlightsListView_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is HighlightEntry entry)
        {
            var normalized = entry.Path.Replace('\\', '/');
            var lastSlash = normalized.LastIndexOf('/');
            _pendingMaterialsPath = lastSlash > 0 ? normalized[..lastSlash] : string.Empty;
            SelectNavigationItem("Materials");
            await ActivateSectionAsync("Materials");
        }
    }

    private async void SectionRefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await ActivateSectionAsync(_activeTag);
    }

    private void ShowShellInfo(string message, InfoBarSeverity severity)
    {
        ShellInfoBar.Message = message;
        ShellInfoBar.Severity = severity;
        ShellInfoBar.IsOpen = true;
    }

    private async Task PromptLoginRequiredAsync(string message)
    {
        if (XamlRoot is null)
        {
            return;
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
    }
}
