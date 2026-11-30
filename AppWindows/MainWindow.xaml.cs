using Kho_Học_Liệu.Services;
using Kho_Học_Liệu.Views;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Net;
using System.Threading.Tasks;
using Windows.Graphics;
using WinRT.Interop;

namespace Kho_Học_Liệu;

public sealed partial class MainWindow : Window
{
    private bool _startupCompleted;
    private bool _adminPromptOpen;

    public IntPtr WindowHandle => WindowNative.GetWindowHandle(this);

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        if (AppWindow is { } appWindow)
        {
            var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (System.IO.File.Exists(iconPath))
            {
                appWindow.SetIcon(iconPath);
            }
            appWindow.Resize(new SizeInt32(1240, 800));
            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsMaximizable = false;
                presenter.PreferredMinimumWidth = 960;
                presenter.PreferredMinimumHeight = 640;
            }
        }

        RootGrid.Loaded += RootGrid_Loaded;
    }

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (_startupCompleted)
        {
            return;
        }
        _startupCompleted = true;

        App.CurrentApp.ApplyTheme(App.CurrentApp.Storage.GetSiteTheme());
        await InitializeSessionAndNavigateAsync();
    }

    private async Task InitializeSessionAndNavigateAsync()
    {
        var storage = App.CurrentApp.Storage;
        if (!storage.IsUserLoggedIn())
        {
            NavigateToLogin();
            return;
        }

        StartupLoadingOverlay.Visibility = Visibility.Visible;
        try
        {
            var me = await App.CurrentApp.Api.GetMeAsync();
            StartupLoadingOverlay.Visibility = Visibility.Collapsed;

            if (me.MustChangePassword)
            {
                NavigateToLogin(forcePasswordChange: true);
            }
            else
            {
                NavigateToShell();
            }
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            storage.SetCurrentUser(null);
            StartupLoadingOverlay.Visibility = Visibility.Collapsed;
            NavigateToLogin();
        }
        catch
        {
            StartupLoadingOverlay.Visibility = Visibility.Collapsed;
            NavigateToShell();
        }
    }

    public void NavigateToLogin(bool forcePasswordChange = false)
    {
        RootFrame.Navigate(
            typeof(LoginPage),
            forcePasswordChange ? "FORCE_PASSWORD_CHANGE" : null,
            new SuppressNavigationTransitionInfo());
    }

    public void NavigateToShell(string initialPageTag = "Dashboard")
    {
        RootFrame.Navigate(
            typeof(ShellPage),
            initialPageTag,
            new SuppressNavigationTransitionInfo());
    }

    public async Task<bool> PromptMandatoryPasswordChangeAsync(XamlRoot xamlRoot)
    {
        var newPwBox = new PasswordBox
        {
            Header = "Mật khẩu mới (tối thiểu 8 ký tự)",
            PlaceholderText = "Nhập mật khẩu mới...",
            CornerRadius = new CornerRadius(4)
        };
        var confirmPwBox = new PasswordBox
        {
            Header = "Xác nhận mật khẩu mới",
            PlaceholderText = "Nhập lại mật khẩu mới...",
            CornerRadius = new CornerRadius(4)
        };
        var passcodeBox = new PasswordBox
        {
            Header = "Passcode dự phòng mới (Tùy chọn, 4-8 chữ số)",
            PlaceholderText = "Để trống nếu không đổi",
            MaxLength = 8,
            CornerRadius = new CornerRadius(4)
        };
        var errorBanner = new InfoBar
        {
            IsOpen = false,
            Severity = InfoBarSeverity.Error,
            IsClosable = false
        };

        var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
        panel.Children.Add(new TextBlock
        {
            Text = "Quản trị viên đã đặt lại mật khẩu của bạn. Vui lòng thiết lập mật khẩu mới để tiếp tục sử dụng tài khoản.",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(errorBanner);
        panel.Children.Add(newPwBox);
        panel.Children.Add(confirmPwBox);
        panel.Children.Add(passcodeBox);

        while (true)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                RequestedTheme = App.CurrentApp.CurrentElementTheme,
                Title = "Yêu cầu đổi mật khẩu",
                Content = panel,
                PrimaryButtonText = "Lưu mật khẩu mới",
                SecondaryButtonText = "Đăng xuất",
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary)
            {
                await App.CurrentApp.Api.LogoutAsync();
                NavigateToLogin();
                return false;
            }

            var pw = newPwBox.Password;
            var confirm = confirmPwBox.Password;
            var passcode = passcodeBox.Password.Trim();

            if (pw.Length < 8)
            {
                errorBanner.Message = "Mật khẩu mới phải có ít nhất 8 ký tự.";
                errorBanner.IsOpen = true;
                continue;
            }

            if (!string.Equals(pw, confirm, StringComparison.Ordinal))
            {
                errorBanner.Message = "Mật khẩu xác nhận không khớp.";
                errorBanner.IsOpen = true;
                continue;
            }

            if (!string.IsNullOrEmpty(passcode) && (passcode.Length < 4 || passcode.Length > 8 || !long.TryParse(passcode, out _)))
            {
                errorBanner.Message = "Passcode dự phòng phải gồm 4 đến 8 chữ số.";
                errorBanner.IsOpen = true;
                continue;
            }

            try
            {
                await App.CurrentApp.Api.ChangePasswordAsync(pw, passcode);
                await App.CurrentApp.Api.GetMeAsync();
                return true;
            }
            catch (ApiException ex)
            {
                errorBanner.Message = ex.Message;
                errorBanner.IsOpen = true;
            }
        }
    }

    public async Task<bool> PromptAdminUnlockAsync()
    {
        if (_adminPromptOpen || RootGrid.XamlRoot is null)
        {
            return false;
        }

        _adminPromptOpen = true;
        try
        {
            var codeBox = new PasswordBox
            {
                Header = "Mã bí mật Admin (ADMIN_CODE)",
                PlaceholderText = "Nhập mã xác thực quản trị...",
                CornerRadius = new CornerRadius(4)
            };
            var errorBar = new InfoBar
            {
                IsOpen = false,
                Severity = InfoBarSeverity.Error,
                IsClosable = false
            };

            var stack = new StackPanel { Spacing = 10, MinWidth = 340 };
            stack.Children.Add(new TextBlock
            {
                Text = "Nhập mã Admin để mở khóa quyền Admin Dashboard.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = App.CurrentApp.GetThemeBrush("TextFillColorSecondaryBrush")
            });
            stack.Children.Add(errorBar);
            stack.Children.Add(codeBox);

            while (true)
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = RootGrid.XamlRoot,
                    RequestedTheme = App.CurrentApp.CurrentElementTheme,
                    Title = "Xác thực quyền Quản trị",
                    Content = stack,
                    PrimaryButtonText = "Xác nhận",
                    CloseButtonText = "Hủy",
                    DefaultButton = ContentDialogButton.Primary
                };

                var result = await dialog.ShowAsync();
                if (result != ContentDialogResult.Primary)
                {
                    return false;
                }

                var code = codeBox.Password.Trim();
                if (string.IsNullOrEmpty(code))
                {
                    errorBar.Message = "Vui lòng nhập mã xác thực.";
                    errorBar.IsOpen = true;
                    continue;
                }

                try
                {
                    await App.CurrentApp.Api.VerifySecretCodeAsync("admin", code);
                    App.CurrentApp.Storage.SetAdminCode(code);
                    return true;
                }
                catch (ApiException ex)
                {
                    errorBar.Message = ex.Message;
                    errorBar.IsOpen = true;
                }
            }
        }
        finally
        {
            _adminPromptOpen = false;
        }
    }
}
