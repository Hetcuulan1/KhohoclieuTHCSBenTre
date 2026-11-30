using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace KHLInstaller;

public partial class MainWindow : Window
{
    private string _targetFolder;
    private string _exePath = string.Empty;
    private static readonly CubicEase AppleEase = new() { EasingMode = EasingMode.EaseOut };

    public MainWindow()
    {
        InitializeComponent();
        _targetFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KhoHocLieu");
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = AppleEase };
        var scaleX = new DoubleAnimation(0.92, 1.0, TimeSpan.FromMilliseconds(380)) { EasingFunction = AppleEase };
        var scaleY = new DoubleAnimation(0.92, 1.0, TimeSpan.FromMilliseconds(380)) { EasingFunction = AppleEase };

        MainPill.BeginAnimation(OpacityProperty, fadeIn);
        PillScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        PillScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void ChangePath_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Chọn thư mục cài đặt Kho Học Liệu",
            InitialDirectory = Directory.Exists(_targetFolder)
                ? _targetFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };
        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            _targetFolder = Path.Combine(dialog.FolderName, "KhoHocLieu");
            ChangePathBtn.ToolTip = $"Thư mục: {_targetFolder}";
        }
    }

    private async Task SwitchStateAsync(UIElement fromEl, UIElement toEl)
    {
        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = AppleEase };
        fromEl.BeginAnimation(OpacityProperty, fadeOut);
        await Task.Delay(180);
        fromEl.Visibility = Visibility.Collapsed;

        toEl.Opacity = 0;
        toEl.Visibility = Visibility.Visible;
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = AppleEase };
        toEl.BeginAnimation(OpacityProperty, fadeIn);

        if (toEl.RenderTransform is TranslateTransform tt)
        {
            var slideUp = new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = AppleEase };
            tt.BeginAnimation(TranslateTransform.YProperty, slideUp);
        }
    }

    private void AnimateProgress(double targetRatio, int durationMs)
    {
        double trackWidth = ProgressTrack.ActualWidth > 0 ? ProgressTrack.ActualWidth - 2 : 468;
        var anim = new DoubleAnimation(trackWidth * targetRatio, TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
        };
        ProgressFill.BeginAnimation(WidthProperty, anim);
    }

    private async void StartInstall_Click(object sender, RoutedEventArgs e)
    {
        await SwitchStateAsync(ReadyState, InstallingState);

        try
        {
            InstallingLabel.Text = "Đang giải nén ứng dụng...";
            AnimateProgress(0.8, 1200);

            await Task.Run(() => ExtractPayload(_targetFolder));

            InstallingLabel.Text = "Đang tạo lối tắt...";
            AnimateProgress(0.95, 400);

            await Task.Run(() =>
            {
                _exePath = Path.Combine(_targetFolder, "Kho Học Liệu.exe");
                var iconPath = Path.Combine(_targetFolder, "Assets", "app.ico");
                CreateShortcuts(_exePath, iconPath);
                RegisterUninstall(_targetFolder, iconPath);
            });

            AnimateProgress(1.0, 300);
            await Task.Delay(320);

            await SwitchStateAsync(InstallingState, DoneState);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi cài đặt: {ex.Message}", "Kho Học Liệu", MessageBoxButton.OK, MessageBoxImage.Error);
            await SwitchStateAsync(InstallingState, ReadyState);
        }
    }

    private static void ExtractPayload(string targetFolder)
    {
        Directory.CreateDirectory(targetFolder);
        var asm = Assembly.GetExecutingAssembly();
        var resName = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("payload.zip", StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException("Không tìm thấy payload.zip trong bộ cài.");

        using var stream = asm.GetManifestResourceStream(resName)!;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        archive.ExtractToDirectory(targetFolder, overwriteFiles: true);
    }

    private static void CreateShortcuts(string exePath, string iconPath)
    {
        string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Kho Học Liệu.lnk");
        string startMenuLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Kho Học Liệu.lnk");

        string Esc(string s) => s.Replace("'", "''");
        string script =
            "$ws = New-Object -ComObject WScript.Shell; " +
            $"foreach ($p in @('{Esc(desktopLnk)}', '{Esc(startMenuLnk)}')) {{ " +
            "  $s = $ws.CreateShortcut($p); " +
            $"  $s.TargetPath = '{Esc(exePath)}'; " +
            $"  $s.WorkingDirectory = '{Esc(Path.GetDirectoryName(exePath) ?? "")}'; " +
            $"  if (Test-Path '{Esc(iconPath)}') {{ $s.IconLocation = '{Esc(iconPath)}'; }} " +
            "  $s.Save(); " +
            "}";

        var psi = new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{script}\"",
            CreateNoWindow = true,
            UseShellExecute = false
        };
        using var p = Process.Start(psi);
        p?.WaitForExit(10000);
    }

    private static void RegisterUninstall(string installDir, string iconPath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\KhoHocLieu");
        key.SetValue("DisplayName", "Kho Học Liệu");
        key.SetValue("DisplayVersion", "0.0.2-beta");
        key.SetValue("Publisher", "Kho Học Liệu THCS Bến Tre");
        key.SetValue("InstallLocation", installDir);
        if (File.Exists(iconPath))
        {
            key.SetValue("DisplayIcon", iconPath);
        }
        key.SetValue("UninstallString", $"powershell -NoProfile -Command \"Remove-Item -Recurse -Force '{installDir}'\"");
    }

    private void OpenApp_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_exePath) && File.Exists(_exePath))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _exePath,
                WorkingDirectory = _targetFolder,
                UseShellExecute = true
            });
        }
        Close();
    }
}
