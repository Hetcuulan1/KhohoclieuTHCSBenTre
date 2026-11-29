using Kho_Học_Liệu.Models;
using Kho_Học_Liệu.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Storage.Pickers;
using Windows.UI;
using WinRT.Interop;

namespace Kho_Học_Liệu.Views;

public sealed partial class UserDashboardPage : Page
{
    public event Action? ProfileUpdated;

    public UserDashboardPage()
    {
        InitializeComponent();
        Loaded += UserDashboardPage_Loaded;
    }

    private async void UserDashboardPage_Loaded(object sender, RoutedEventArgs e)
    {
        BindUserFromStorage();
        ApplyCardAccentColor();
        await RefreshFromServerAsync();
    }

    private async Task RefreshFromServerAsync()
    {
        if (!App.CurrentApp.Storage.IsUserLoggedIn())
        {
            return;
        }

        try
        {
            await App.CurrentApp.Api.GetMeAsync();
            BindUserFromStorage();
            ProfileUpdated?.Invoke();
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Warning);
        }
    }

    private void BindUserFromStorage()
    {
        var storage = App.CurrentApp.Storage;
        var user = storage.GetCurrentUser();
        OrderAlertSwitch.IsOn = storage.GetDashOrderAlert();

        if (user is null)
        {
            return;
        }

        AvatarInitialsText.Text = user.Initials;
        ProfileFullnameHeading.Text = user.DisplayName;
        ProfileRoleBadge.Text = user.IsAdminRole ? "Admin" : user.Role;
        ProfileUidBadge.Text = user.EffectiveUid;
        ProfileMetaLineText.Text = $"Lớp {user.ClassName} · @{user.Username}";

        KpiSpentText.Text = $"{user.EffectiveTotalDonated:N0} đ";
        KpiDoneText.Text = user.OrdersDone.ToString();
        KpiPendingText.Text = user.OrdersPending.ToString();
        KpiVoucherText.Text = $"{user.Voucher:N0} ({user.Voucher * 100L:N0} đ)";

        EditUsernameBox.Text = user.Username;
        EditFullnameBox.Text = user.Fullname;
        EditPhoneBox.Text = user.Phone;
        EditEmailBox.Text = user.Email;
        EditNewPasswordBox.Password = string.Empty;
        EditNewPasscodeBox.Password = string.Empty;

        var parsedGrade = user.Grade ?? 9;
        var parsedClassNo = user.ClassNo ?? 1;
        if (!string.IsNullOrWhiteSpace(user.ClassName) && user.ClassName.Contains('/'))
        {
            var parts = user.ClassName.Split('/', 2);
            if (int.TryParse(parts[0], out var g)) parsedGrade = g;
            if (int.TryParse(parts[1], out var c)) parsedClassNo = c;
        }
        EditGradeBox.Value = parsedGrade;
        EditClassNoBox.Value = parsedClassNo;

        _ = LoadAvatarPhotoAsync(user.EffectiveUid);
    }

    private async Task LoadAvatarPhotoAsync(string uid)
    {
        if (string.IsNullOrWhiteSpace(uid))
        {
            AvatarPhotoEllipse.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            var bytes = await App.CurrentApp.Api.GetAvatarBytesAsync(uid);
            if (bytes.Length == 0)
            {
                AvatarPhotoEllipse.Visibility = Visibility.Collapsed;
                return;
            }

            using var stream = new MemoryStream(bytes);
            var ras = stream.AsRandomAccessStream();
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(ras);
            AvatarPhotoBrush.ImageSource = bitmap;
            AvatarPhotoEllipse.Visibility = Visibility.Visible;
        }
        catch
        {
            AvatarPhotoEllipse.Visibility = Visibility.Collapsed;
        }
    }

    private void ApplyCardAccentColor()
    {
        var idx = App.CurrentApp.Storage.GetDashCardColor();
        Color solidColor = idx switch
        {
            1 => Color.FromArgb(255, 16, 185, 129),
            2 => Color.FromArgb(255, 245, 158, 11),
            3 => Color.FromArgb(255, 225, 29, 72),
            _ => Color.FromArgb(255, 31, 94, 255)
        };
        IdCardAccentCircle.Background = new SolidColorBrush(solidColor);
    }

    private void CardColorSwatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tagStr && int.TryParse(tagStr, out var idx))
        {
            App.CurrentApp.Storage.SetDashCardColor(idx);
            ApplyCardAccentColor();
        }
    }

    private async void RefreshProfileButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshFromServerAsync();
    }

    private void RevertFormButton_Click(object sender, RoutedEventArgs e)
    {
        ProfileInfoBar.IsOpen = false;
        BindUserFromStorage();
    }

    private async void SaveProfileButton_Click(object sender, RoutedEventArgs e)
    {
        ProfileInfoBar.IsOpen = false;

        var username = EditUsernameBox.Text.Trim();
        var fullname = EditFullnameBox.Text.Trim();
        var phone = EditPhoneBox.Text.Trim();
        var email = EditEmailBox.Text.Trim();
        var pw = EditNewPasswordBox.Password;
        var passcode = EditNewPasscodeBox.Password.Trim();

        if (fullname.Length < 1)
        {
            ShowBanner("Họ và tên không được để trống.", InfoBarSeverity.Error);
            return;
        }
        if (username.Length < 3)
        {
            ShowBanner("Tên đăng nhập phải có ít nhất 3 ký tự.", InfoBarSeverity.Error);
            return;
        }
        if (!string.IsNullOrEmpty(phone) && !Regex.IsMatch(phone, @"^[0-9+\s]{8,15}$"))
        {
            ShowBanner("Số điện thoại không hợp lệ (8-15 chữ số hoặc để trống).", InfoBarSeverity.Error);
            return;
        }
        if (!string.IsNullOrEmpty(email) && !Regex.IsMatch(email, @"^\S+@\S+\.\S+$"))
        {
            ShowBanner("Email không đúng định dạng.", InfoBarSeverity.Error);
            return;
        }
        if (!string.IsNullOrEmpty(pw) && pw.Length < 8)
        {
            ShowBanner("Mật khẩu mới phải có ít nhất 8 ký tự.", InfoBarSeverity.Error);
            return;
        }
        if (!string.IsNullOrEmpty(passcode) && !Regex.IsMatch(passcode, @"^\d{4,8}$"))
        {
            ShowBanner("Passcode mới phải gồm 4 đến 8 chữ số.", InfoBarSeverity.Error);
            return;
        }

        var grade = double.IsNaN(EditGradeBox.Value) ? 9 : Math.Clamp((int)EditGradeBox.Value, 1, 12);
        var classNo = double.IsNaN(EditClassNoBox.Value) ? 1 : Math.Clamp((int)EditClassNoBox.Value, 1, 20);

        App.CurrentApp.Storage.SetDashOrderAlert(OrderAlertSwitch.IsOn);

        try
        {
            await App.CurrentApp.Api.UpdateProfileAsync(new ProfileUpdateRequest
            {
                Username = username,
                Fullname = fullname,
                Grade = grade,
                ClassNo = classNo,
                Cls = $"{grade}/{classNo}",
                Phone = phone,
                Email = string.IsNullOrEmpty(email) ? null : email,
                Password = pw,
                Passcode = passcode
            });

            BindUserFromStorage();
            ProfileUpdated?.Invoke();
            ShowBanner("Đã lưu cập nhật hồ sơ thành công.", InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void UploadAvatarButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            ViewMode = PickerViewMode.Thumbnail
        };
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");

        var hwnd = App.CurrentApp.MainAppWindow?.WindowHandle ?? IntPtr.Zero;
        if (hwnd != IntPtr.Zero)
        {
            InitializeWithWindow.Initialize(picker, hwnd);
        }

        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        try
        {
            await App.CurrentApp.Api.UploadAvatarAsync(file.Path);
            BindUserFromStorage();
            ProfileUpdated?.Invoke();
            ShowBanner("Đã cập nhật ảnh đại diện mới.", InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void ResetAvatarButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await App.CurrentApp.Api.DeleteAvatarAsync();
            BindUserFromStorage();
            ProfileUpdated?.Invoke();
            ShowBanner("Đã khôi phục ảnh đại diện mặc định.", InfoBarSeverity.Success);
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        await App.CurrentApp.Api.LogoutAsync();
        App.CurrentApp.Storage.SetAdminCode(null);
        App.CurrentApp.MainAppWindow?.NavigateToLogin();
    }

    private async void DeleteAccountButton_Click(object sender, RoutedEventArgs e)
    {
        var user = App.CurrentApp.Storage.GetCurrentUser();
        if (user is null || XamlRoot is null)
        {
            return;
        }

        var confirmBox = new TextBox
        {
            Header = $"Nhập chính xác họ tên \"{user.Fullname}\" để xác nhận xóa vĩnh viễn",
            PlaceholderText = user.Fullname,
            CornerRadius = new CornerRadius(4)
        };

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = App.CurrentApp.CurrentElementTheme,
            Title = "Xóa vĩnh viễn tài khoản",
            Content = confirmBox,
            PrimaryButtonText = "Xóa vĩnh viễn",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        if (!string.Equals(confirmBox.Text.Trim(), user.Fullname.Trim(), StringComparison.Ordinal))
        {
            ShowBanner("Họ tên xác nhận chưa khớp. Đã hủy thao tác xóa tài khoản.", InfoBarSeverity.Warning);
            return;
        }

        try
        {
            await App.CurrentApp.Api.DeleteMeAsync();
            App.CurrentApp.Storage.SetAdminCode(null);
            App.CurrentApp.MainAppWindow?.NavigateToLogin();
        }
        catch (ApiException ex)
        {
            ShowBanner(ex.Message, InfoBarSeverity.Error);
        }
    }

    private void ShowBanner(string message, InfoBarSeverity severity)
    {
        ProfileInfoBar.Message = message;
        ProfileInfoBar.Severity = severity;
        ProfileInfoBar.IsOpen = true;
    }
}
