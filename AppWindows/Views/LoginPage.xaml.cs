using Kho_Học_Liệu.Models;
using Kho_Học_Liệu.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Text.RegularExpressions;
using Windows.System;

namespace Kho_Học_Liệu.Views;

public sealed partial class LoginPage : Page
{
    private bool _isLoginMode = true;
    private int _currentStep = 1;
    private bool _passwordLocked;
    private bool _otpVerified;
    private string _verificationToken = string.Empty;
    private string _verifiedPhoneSnapshot = string.Empty;
    private int _otpCooldownRemaining;
    private readonly DispatcherTimer _otpTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    public LoginPage()
    {
        InitializeComponent();
        _otpTimer.Tick += OtpTimer_Tick;
        Loaded += LoginPage_Loaded;
        Unloaded += LoginPage_Unloaded;
        ActualThemeChanged += (_, _) => SetMode(_isLoginMode);
    }

    private void LoginPage_Unloaded(object sender, RoutedEventArgs e)
    {
        _otpTimer.Stop();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is string param && param == "FORCE_PASSWORD_CHANGE")
        {
            ShowInfo("Tài khoản cần đổi mật khẩu trước khi tiếp tục.", InfoBarSeverity.Warning);
            if (XamlRoot is not null && App.CurrentApp.MainAppWindow is not null)
            {
                var changed = await App.CurrentApp.MainAppWindow.PromptMandatoryPasswordChangeAsync(XamlRoot);
                if (changed)
                {
                    App.CurrentApp.MainAppWindow.NavigateToShell();
                }
            }
        }
    }

    private void LoginPage_Loaded(object sender, RoutedEventArgs e)
    {
        SetMode(isLogin: true);
        UpdateAutoUsernamePreview();
    }

    private void ShowInfo(string message, InfoBarSeverity severity)
    {
        StatusInfoBar.Message = message;
        StatusInfoBar.Severity = severity;
        StatusInfoBar.IsOpen = true;
    }

    private void HideInfo()
    {
        StatusInfoBar.IsOpen = false;
    }

    private void SetMode(bool isLogin)
    {
        _isLoginMode = isLogin;
        HideInfo();
        LoginPanel.Visibility = isLogin ? Visibility.Visible : Visibility.Collapsed;
        RegisterPanel.Visibility = isLogin ? Visibility.Collapsed : Visibility.Visible;

        var accentBg = App.CurrentApp.GetThemeBrush("BrandAccentBrush");
        var accentFg = App.CurrentApp.GetThemeBrush("BrandAccentInkBrush");
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var mutedFg = App.CurrentApp.GetThemeBrush("TextFillColorSecondaryBrush");

        if (isLogin)
        {
            TabLoginButton.Background = accentBg;
            TabLoginButton.Foreground = accentFg;
            TabRegisterButton.Background = transparent;
            TabRegisterButton.Foreground = mutedFg;
        }
        else
        {
            TabRegisterButton.Background = accentBg;
            TabRegisterButton.Foreground = accentFg;
            TabLoginButton.Background = transparent;
            TabLoginButton.Foreground = mutedFg;
            GoToRegisterStep(_currentStep);
        }
    }

    private void TabLoginButton_Click(object sender, RoutedEventArgs e) => SetMode(isLogin: true);

    private void TabRegisterButton_Click(object sender, RoutedEventArgs e)
    {
        _currentStep = 1;
        SetMode(isLogin: false);
    }

    private void LoginInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && LoginSubmitButton.IsEnabled)
        {
            e.Handled = true;
            LoginSubmitButton_Click(sender, e);
        }
    }

    private async void LoginSubmitButton_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        var identity = LoginIdentityBox.Text.Trim();
        var secret = LoginSecretBox.Password;

        if (string.IsNullOrEmpty(identity))
        {
            ShowInfo("Vui lòng nhập Mã tài khoản, Tên đăng nhập hoặc Email.", InfoBarSeverity.Error);
            LoginIdentityBox.Focus(FocusState.Programmatic);
            return;
        }

        if (string.IsNullOrEmpty(secret))
        {
            ShowInfo("Vui lòng nhập Mật khẩu hoặc Passcode dự phòng.", InfoBarSeverity.Error);
            LoginSecretBox.Focus(FocusState.Programmatic);
            return;
        }

        SetLoginBusy(true);
        try
        {
            var user = await App.CurrentApp.Api.LoginAsync(identity, secret);
            if (user.MustChangePassword && App.CurrentApp.MainAppWindow is not null)
            {
                var changed = await App.CurrentApp.MainAppWindow.PromptMandatoryPasswordChangeAsync(XamlRoot);
                if (!changed)
                {
                    return;
                }
            }

            App.CurrentApp.MainAppWindow?.NavigateToShell();
        }
        catch (ApiException ex)
        {
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            SetLoginBusy(false);
        }
    }

    private void SetLoginBusy(bool busy)
    {
        LoginSubmitButton.IsEnabled = !busy;
        GuestContinueButton.IsEnabled = !busy;
        LoginLoadingRing.IsActive = busy;
        LoginLoadingRing.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        LoginButtonIcon.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        LoginButtonText.Text = busy ? "Đang xác thực..." : "Đăng nhập";
    }

    private void ForgotPasswordButton_Click(object sender, RoutedEventArgs e)
    {
        ShowInfo(
            "Tính năng tự khôi phục mật khẩu đang phát triển. Vui lòng liên hệ Zalo Admin (0978033152) để được reset mật khẩu.",
            InfoBarSeverity.Informational);
    }

    private void GuestContinueButton_Click(object sender, RoutedEventArgs e)
    {
        App.CurrentApp.Storage.SetCurrentUser(null);
        App.CurrentApp.MainAppWindow?.NavigateToShell();
    }

    // ==================== REGISTER WIZARD ====================

    private int GetSelectedGrade()
    {
        if (RegGradeCombo.SelectedItem is ComboBoxItem item &&
            item.Tag is string tagStr &&
            int.TryParse(tagStr, out var g))
        {
            return Math.Clamp(g, 6, 12);
        }

        return 9;
    }

    private int GetSelectedClassNo()
    {
        var val = RegClassNoBox.Value;
        return double.IsNaN(val) ? 1 : Math.Clamp((int)val, 1, 20);
    }

    private void UpdateAutoUsernamePreview()
    {
        if (RegAutoUsernamePreview is null || RegFullnameBox is null)
        {
            return;
        }

        var autoUser = ApiService.ComputeAutoUsername(
            RegFullnameBox.Text,
            GetSelectedGrade(),
            GetSelectedClassNo());
        RegAutoUsernamePreview.Text = "@" + autoUser;
    }

    private void RegStep1Input_TextChanged(object sender, TextChangedEventArgs e) => UpdateAutoUsernamePreview();

    private void RegGradeOrClass_Changed(object sender, SelectionChangedEventArgs e) => UpdateAutoUsernamePreview();

    private void RegClassNoBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => UpdateAutoUsernamePreview();

    private void RegPhoneBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var normalized = ApiService.NormalizeVnPhone(RegPhoneBox.Text);
        if (_otpVerified && !string.Equals(normalized, _verifiedPhoneSnapshot, StringComparison.Ordinal))
        {
            _otpVerified = false;
            _verificationToken = string.Empty;
            _verifiedPhoneSnapshot = string.Empty;
            SetOtpStatus("Chưa xác minh", isVerified: false, isWaiting: false);
        }
    }

    private void GoToRegisterStep(int step)
    {
        _currentStep = Math.Clamp(step, 1, 3);
        RegStep1Panel.Visibility = _currentStep == 1 ? Visibility.Visible : Visibility.Collapsed;
        RegStep2Panel.Visibility = _currentStep == 2 ? Visibility.Visible : Visibility.Collapsed;
        RegStep3Panel.Visibility = _currentStep == 3 ? Visibility.Visible : Visibility.Collapsed;

        RegStepTitleText.Text = _currentStep switch
        {
            1 => "Bước 1 / 3 — Thông tin học sinh",
            2 => "Bước 2 / 3 — Thiết lập mật khẩu",
            _ => "Bước 3 / 3 — Xem lại & Hoàn tất"
        };
        RegStepPercentText.Text = $"{_currentStep}/3";
        RegStepProgressBar.Value = _currentStep switch
        {
            1 => 33,
            2 => 66,
            _ => 100
        };

        if (_currentStep == 2)
        {
            UpdateStep2ContinueState();
        }
        else if (_currentStep == 3)
        {
            PopulateStep3Summary();
        }
    }

    private void BtnStep1Next_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        var fullname = RegFullnameBox.Text.Trim();
        if (fullname.Length < 2)
        {
            ShowInfo("Họ và tên phải có ít nhất 2 ký tự.", InfoBarSeverity.Error);
            RegFullnameBox.Focus(FocusState.Programmatic);
            return;
        }

        var rawPhone = RegPhoneBox.Text.Trim();
        if (!string.IsNullOrEmpty(rawPhone) && !ApiService.IsValidVnPhone(rawPhone))
        {
            ShowInfo("Số điện thoại không đúng định dạng Việt Nam (10 chữ số, bắt đầu bằng 03, 05, 07, 08 hoặc 09).", InfoBarSeverity.Error);
            RegPhoneBox.Focus(FocusState.Programmatic);
            return;
        }

        var email = RegEmailBox.Text.Trim();
        if (!string.IsNullOrEmpty(email) && !Regex.IsMatch(email, @"^\S+@\S+\.\S+$"))
        {
            ShowInfo("Địa chỉ Email không đúng định dạng.", InfoBarSeverity.Error);
            RegEmailBox.Focus(FocusState.Programmatic);
            return;
        }

        var passcode = RegPasscodeBox.Password.Trim();
        if (!string.IsNullOrEmpty(passcode) && !Regex.IsMatch(passcode, @"^\d{4,8}$"))
        {
            ShowInfo("Passcode dự phòng phải gồm 4 đến 8 chữ số (hoặc để trống).", InfoBarSeverity.Error);
            RegPasscodeBox.Focus(FocusState.Programmatic);
            return;
        }

        if (RegAgreeTosCheck.IsChecked != true)
        {
            ShowInfo("Vui lòng đọc và đồng ý với Điều khoản dịch vụ (ToS / EULA).", InfoBarSeverity.Warning);
            return;
        }

        UpdateAutoUsernamePreview();
        GoToRegisterStep(2);
    }

    private void RegPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        var pw = RegPasswordBox.Password;
        var (score, label, brushKey) = EvaluatePasswordStrength(pw);
        PwStrengthBar.Value = score;
        PwStrengthLabel.Text = label;

        var brush = App.CurrentApp.GetThemeBrush(brushKey);
        PwStrengthBar.Foreground = brush;
        PwStrengthLabel.Foreground = brush;
        UpdateStep2ContinueState();
    }

    private static (int Score, string Label, string BrushKey) EvaluatePasswordStrength(string pw)
    {
        if (string.IsNullOrEmpty(pw))
        {
            return (0, "Chưa nhập (tối thiểu 8 ký tự)", "TextFillColorSecondaryBrush");
        }
        if (pw.Length < 8)
        {
            return (25, $"Quá ngắn ({pw.Length}/8 ký tự)", "StatusErrorForegroundBrush");
        }

        var score = 50;
        if (pw.Length >= 10) score += 15;
        if (Regex.IsMatch(pw, @"\d")) score += 15;
        if (Regex.IsMatch(pw, @"[A-Z]")) score += 10;
        if (Regex.IsMatch(pw, @"[^A-Za-z0-9]")) score += 10;
        score = Math.Clamp(score, 50, 100);

        if (score <= 65)
        {
            return (score, "Đạt yêu cầu", "StatusWarningForegroundBrush");
        }
        if (score <= 85)
        {
            return (score, "Mạnh", "BrandAccentTextBrush");
        }
        return (100, "Rất mạnh", "StatusSuccessForegroundBrush");
    }

    private void UpdateStep2ContinueState()
    {
        if (BtnStep2Next is null)
        {
            return;
        }

        var pwValid = RegPasswordBox.Password.Length >= 8;
        var matched = _passwordLocked &&
                      pwValid &&
                      string.Equals(RegPasswordBox.Password, RegConfirmPasswordBox.Password, StringComparison.Ordinal);
        BtnStep2Next.IsEnabled = matched;
    }

    private void BtnLockPassword_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        if (RegPasswordBox.Password.Length < 8)
        {
            ShowInfo("Mật khẩu phải có ít nhất 8 ký tự.", InfoBarSeverity.Error);
            RegPasswordBox.Focus(FocusState.Programmatic);
            return;
        }

        _passwordLocked = true;
        RegPwInputGroup.Visibility = Visibility.Collapsed;
        RegPwLockedCard.Visibility = Visibility.Visible;
        RegConfirmPasswordBox.Focus(FocusState.Programmatic);
        UpdateStep2ContinueState();
    }

    private void BtnUnlockPassword_Click(object sender, RoutedEventArgs e)
    {
        _passwordLocked = false;
        RegConfirmPasswordBox.Password = string.Empty;
        RegPwLockedCard.Visibility = Visibility.Collapsed;
        RegPwInputGroup.Visibility = Visibility.Visible;
        RegPasswordBox.Focus(FocusState.Programmatic);
        UpdateStep2ContinueState();
    }

    private void RegConfirmPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        var confirm = RegConfirmPasswordBox.Password;
        if (string.IsNullOrEmpty(confirm))
        {
            PwMatchHintText.Text = "Vui lòng nhập lại mật khẩu để xác nhận.";
            PwMatchHintText.Foreground = App.CurrentApp.GetThemeBrush("TextFillColorSecondaryBrush");
        }
        else if (string.Equals(confirm, RegPasswordBox.Password, StringComparison.Ordinal))
        {
            PwMatchHintText.Text = "Mật khẩu trùng khớp.";
            PwMatchHintText.Foreground = App.CurrentApp.GetThemeBrush("StatusSuccessForegroundBrush");
        }
        else
        {
            PwMatchHintText.Text = "Mật khẩu nhập lại chưa khớp.";
            PwMatchHintText.Foreground = App.CurrentApp.GetThemeBrush("StatusErrorForegroundBrush");
        }

        UpdateStep2ContinueState();
    }

    private void BtnStep2Back_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        GoToRegisterStep(1);
    }

    private void BtnStep2Next_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        if (RegPasswordBox.Password.Length < 8)
        {
            ShowInfo("Mật khẩu phải có ít nhất 8 ký tự.", InfoBarSeverity.Error);
            return;
        }

        if (!_passwordLocked)
        {
            ShowInfo("Vui lòng bấm \"Xác nhận mật khẩu\" và nhập lại mật khẩu để khóa.", InfoBarSeverity.Warning);
            return;
        }

        if (!string.Equals(RegPasswordBox.Password, RegConfirmPasswordBox.Password, StringComparison.Ordinal))
        {
            ShowInfo("Mật khẩu xác nhận không khớp.", InfoBarSeverity.Error);
            RegConfirmPasswordBox.Focus(FocusState.Programmatic);
            return;
        }

        GoToRegisterStep(3);
    }

    private void PopulateStep3Summary()
    {
        var fullname = RegFullnameBox.Text.Trim();
        var grade = GetSelectedGrade();
        var classNo = GetSelectedClassNo();
        var rawPhone = RegPhoneBox.Text.Trim();
        var hasPhone = !string.IsNullOrEmpty(rawPhone);
        var phoneDisplay = hasPhone ? ApiService.NormalizeVnPhone(rawPhone) : "Không cung cấp";
        var autoUsername = ApiService.ComputeAutoUsername(fullname, grade, classNo);
        var hasPasscode = !string.IsNullOrWhiteSpace(RegPasscodeBox.Password);

        var tempUser = new Models.User { Fullname = fullname, Username = autoUsername };
        SumAvatarInitials.Text = tempUser.Initials;
        SumFullnameText.Text = fullname;
        SumClassUsernameText.Text = $"Khối {grade} - Lớp {grade}/{classNo} · @{autoUsername}";
        SumPhonePasscodeText.Text = $"SĐT: {phoneDisplay} · Passcode: {(hasPasscode ? "Đã đặt" : "Không đặt")}";

        RegOtpCardBorder.Visibility = hasPhone ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetOtpStatus(string label, bool isVerified, bool isWaiting)
    {
        OtpStatusText.Text = label;
        string fgKey;
        string bgKey;
        string borderKey;
        if (isVerified)
        {
            fgKey = "StatusSuccessForegroundBrush";
            bgKey = "StatusSuccessBackgroundBrush";
            borderKey = "StatusSuccessBorderBrush";
        }
        else if (isWaiting)
        {
            fgKey = "BrandAccentTextBrush";
            bgKey = "BrandAccentSoftBrush";
            borderKey = "BrandAccentTextBrush";
        }
        else
        {
            fgKey = "StatusWarningForegroundBrush";
            bgKey = "StatusWarningBackgroundBrush";
            borderKey = "StatusWarningBorderBrush";
        }

        OtpStatusText.Foreground = App.CurrentApp.GetThemeBrush(fgKey);
        OtpStatusBadge.Background = App.CurrentApp.GetThemeBrush(bgKey);
        OtpStatusBadge.BorderBrush = App.CurrentApp.GetThemeBrush(borderKey);
    }

    private void OtpTimer_Tick(object? sender, object e)
    {
        _otpCooldownRemaining--;
        if (_otpCooldownRemaining <= 0)
        {
            _otpTimer.Stop();
            BtnGenerateOtp.IsEnabled = true;
            BtnGenerateOtpText.Text = "Gửi lại mã OTP qua Zalo";
        }
        else
        {
            BtnGenerateOtpText.Text = $"Gửi lại sau ({_otpCooldownRemaining}s)";
        }
    }

    private async void BtnGenerateOtp_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        var phone = ApiService.NormalizeVnPhone(RegPhoneBox.Text);
        if (!ApiService.IsValidVnPhone(phone))
        {
            ShowInfo("Số điện thoại không hợp lệ.", InfoBarSeverity.Error);
            return;
        }

        BtnGenerateOtp.IsEnabled = false;
        OtpSendRing.IsActive = true;
        OtpSendRing.Visibility = Visibility.Visible;
        BtnGenerateOtpText.Text = "Đang gửi qua Zalo PC...";

        try
        {
            var res = await App.CurrentApp.Api.GenerateOtpAsync(phone, RegEmailBox.Text.Trim());
            SetOtpStatus("Chờ nhập mã", isVerified: false, isWaiting: true);
            ShowInfo(
                string.IsNullOrWhiteSpace(res.Message) ? $"Đã gửi mã OTP tới Zalo {res.Phone}." : res.Message,
                InfoBarSeverity.Success);

            _otpCooldownRemaining = 30;
            BtnGenerateOtpText.Text = $"Gửi lại sau ({_otpCooldownRemaining}s)";
            _otpTimer.Start();
            RegOtpCodeBox.Focus(FocusState.Programmatic);
        }
        catch (ApiException ex)
        {
            ShowInfo(ex.Message, InfoBarSeverity.Error);
            BtnGenerateOtp.IsEnabled = true;
            BtnGenerateOtpText.Text = "Gửi mã OTP qua Zalo";
        }
        finally
        {
            OtpSendRing.IsActive = false;
            OtpSendRing.Visibility = Visibility.Collapsed;
        }
    }

    private async void BtnVerifyOtp_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        var phone = ApiService.NormalizeVnPhone(RegPhoneBox.Text);
        var code = RegOtpCodeBox.Text.Trim();
        if (code.Length < 4)
        {
            ShowInfo("Vui lòng nhập đầy đủ mã OTP gồm 6 chữ số.", InfoBarSeverity.Error);
            return;
        }

        BtnVerifyOtp.IsEnabled = false;
        try
        {
            var res = await App.CurrentApp.Api.VerifyOtpAsync(phone, code);
            _otpVerified = res.Verified;
            _verificationToken = res.VerificationToken;
            _verifiedPhoneSnapshot = phone;
            SetOtpStatus("Đã xác minh", isVerified: true, isWaiting: false);
            ShowInfo(
                string.IsNullOrWhiteSpace(res.Message) ? "Xác minh OTP Zalo thành công." : res.Message,
                InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            _otpVerified = false;
            _verificationToken = string.Empty;
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            BtnVerifyOtp.IsEnabled = true;
        }
    }

    private void BtnStep3Back_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        GoToRegisterStep(2);
    }

    private async void BtnSubmitRegister_Click(object sender, RoutedEventArgs e)
    {
        HideInfo();
        var rawPhone = RegPhoneBox.Text.Trim();
        var hasPhone = !string.IsNullOrEmpty(rawPhone);
        var otpCode = hasPhone ? RegOtpCodeBox.Text.Trim() : string.Empty;

        if (hasPhone && !_otpVerified && string.IsNullOrEmpty(_verificationToken) && otpCode.Length < 4)
        {
            ShowInfo("Vui lòng gửi và xác nhận mã OTP Zalo trước khi tạo tài khoản.", InfoBarSeverity.Warning);
            return;
        }

        var grade = GetSelectedGrade();
        var classNo = GetSelectedClassNo();
        var fullname = RegFullnameBox.Text.Trim();
        var req = new RegisterRequest
        {
            Username = ApiService.ComputeAutoUsername(fullname, grade, classNo),
            Fullname = fullname,
            Grade = grade,
            ClassNo = classNo,
            Email = RegEmailBox.Text.Trim(),
            Phone = hasPhone ? ApiService.NormalizeVnPhone(rawPhone) : string.Empty,
            Password = RegPasswordBox.Password,
            Passcode = RegPasscodeBox.Password.Trim(),
            OtpCode = otpCode,
            VerificationToken = hasPhone ? _verificationToken : string.Empty
        };

        BtnSubmitRegister.IsEnabled = false;
        RegSubmitRing.IsActive = true;
        RegSubmitRing.Visibility = Visibility.Visible;
        BtnSubmitRegisterText.Text = "Đang tạo tài khoản...";

        try
        {
            await App.CurrentApp.Api.RegisterAsync(req);
            App.CurrentApp.MainAppWindow?.NavigateToShell();
        }
        catch (ApiException ex)
        {
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            BtnSubmitRegister.IsEnabled = true;
            RegSubmitRing.IsActive = false;
            RegSubmitRing.Visibility = Visibility.Collapsed;
            BtnSubmitRegisterText.Text = "Tạo tài khoản";
        }
    }

    private async void ViewTermsDialogButton_Click(object sender, RoutedEventArgs e)
    {
        if (XamlRoot is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.CurrentApp.CurrentElementTheme,
            Title = "Điều khoản dịch vụ (ToS) & Thỏa thuận (EULA)",
            Content = new ScrollViewer
            {
                MaxHeight = 460,
                Padding = new Thickness(0, 0, 12, 0),
                Content = new TextBlock
                {
                    Text = App.OfficialTermsText,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                    LineHeight = 22
                }
            },
            CloseButtonText = "Đóng"
        };

        await dialog.ShowAsync();
    }
}
