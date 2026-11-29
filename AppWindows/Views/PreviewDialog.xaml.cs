using Kho_Học_Liệu.Models;
using Kho_Học_Liệu.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace Kho_Học_Liệu.Views;

public sealed partial class PreviewDialog : ContentDialog
{
    private readonly Document _document;
    private PdfDocument? _pdfDocument;
    private double _zoomFactor = 1.0;

    public event Action? StateMutated;

    public PreviewDialog(Document document)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
        InitializeComponent();
        RequestedTheme = App.CurrentApp.CurrentElementTheme;
        Opened += PreviewDialog_Opened;
        PopulateMetadata();
    }

    private void PopulateMetadata()
    {
        FileNameText.Text = _document.Name;
        FilePathText.Text = $"ON THI / {_document.Path.Replace('\\', '/')}";

        var ext = _document.Extension;
        var extUpper = string.IsNullOrEmpty(ext) ? "FILE" : ext.TrimStart('.').ToUpperInvariant();
        FormatChipText.Text = extUpper;
        SizeChipText.Text = string.IsNullOrEmpty(_document.FormattedSize) ? "Không rõ" : _document.FormattedSize;
        TagChipText.Text = _document.Name.Contains("CS", StringComparison.OrdinalIgnoreCase)
            ? "Chỉnh sửa (CS)"
            : "Nguyên bản (NB)";

        DocTypeIcon.Glyph = _document.IconGlyph;
        var brushKey = ext switch
        {
            ".pdf" => "DocPdfBrush",
            ".doc" or ".docx" => "DocWordBrush",
            _ => "DocOtherBrush"
        };
        DocTypeTile.Background = App.CurrentApp.GetThemeBrush(brushKey);

        RefreshActionButtons();
    }

    private void RefreshActionButtons()
    {
        var storage = App.CurrentApp.Storage;
        var isSaved = storage.IsDocSaved(_document.Path);
        SaveDocIcon.Glyph = isSaved ? "\uE735" : "\uE734";
        SaveDocIcon.Foreground = App.CurrentApp.GetThemeBrush(
            isSaved ? "StatusWarningForegroundBrush" : "TextFillColorPrimaryBrush");
        SaveDocText.Text = isSaved ? "Đã lưu tài liệu" : "Lưu tài liệu";

        var inCart = storage.IsDocInPrintCart(_document.Path);
        AddPrintText.Text = inCart ? "Đã có trong thuê in" : "Thêm vào thuê in";
        AddPrintIcon.Foreground = App.CurrentApp.GetThemeBrush(
            inCart ? "StatusSuccessForegroundBrush" : "TextFillColorPrimaryBrush");
    }

    private async void PreviewDialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        await LoadPreviewAsync();
    }

    private async Task LoadPreviewAsync()
    {
        LoadingOverlay.Visibility = Visibility.Visible;
        FallbackPanel.Visibility = Visibility.Collapsed;
        PreviewBlocksHost.Children.Clear();
        PdfZoomToolbar.Visibility = Visibility.Collapsed;

        try
        {
            var ext = _document.Extension;
            if (ext == ".pdf")
            {
                ViewerStatusTitle.Text = "Xem trước tài liệu PDF";
                var bytes = await App.CurrentApp.Api.PreviewFileBytesAsync(_document.Path);
                var memStream = new InMemoryRandomAccessStream();
                using (var writer = new DataWriter(memStream.GetOutputStreamAt(0)))
                {
                    writer.WriteBytes(bytes);
                    await writer.StoreAsync();
                    await writer.FlushAsync();
                    writer.DetachStream();
                }

                memStream.Seek(0);
                _pdfDocument = await PdfDocument.LoadFromStreamAsync(memStream);
                PdfPageCountText.Text = $"{_pdfDocument.PageCount} trang";
                PdfZoomToolbar.Visibility = Visibility.Visible;
                await RenderPdfPagesAsync();
            }
            else if (ext == ".docx")
            {
                ViewerStatusTitle.Text = "Xem trước tài liệu Word (.docx)";
                var res = await App.CurrentApp.Api.PreviewDocxAsync(_document.Path);
                if (res.Blocks.Count == 0 && !string.IsNullOrWhiteSpace(res.Note))
                {
                    ShowFallback(res.Note);
                }
                else
                {
                    RenderDocxBlocks(res.Blocks);
                }
            }
            else
            {
                ViewerStatusTitle.Text = "Xem trước tài liệu";
                var res = await App.CurrentApp.Api.PreviewDocxAsync(_document.Path);
                if (res.Blocks.Count > 0)
                {
                    RenderDocxBlocks(res.Blocks);
                }
                else
                {
                    ShowFallback(!string.IsNullOrWhiteSpace(res.Note)
                        ? res.Note
                        : $"Định dạng {ext.ToUpperInvariant()} chưa hỗ trợ xem trước trực tiếp. Vui lòng bấm Tải về.");
                }
            }
        }
        catch (ApiException ex)
        {
            ShowFallback(ex.Message);
        }
        catch (Exception ex)
        {
            ShowFallback($"Không thể dựng nội dung xem trước: {ex.Message}");
        }
        finally
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private async Task RenderPdfPagesAsync()
    {
        if (_pdfDocument is null)
        {
            return;
        }

        PreviewBlocksHost.Children.Clear();
        ZoomPercentText.Text = $"{(int)Math.Round(_zoomFactor * 100)}%";

        var pageCount = _pdfDocument.PageCount;
        var baseRenderWidth = (uint)Math.Clamp((int)Math.Round(760 * _zoomFactor), 380, 1800);

        for (uint i = 0; i < pageCount; i++)
        {
            using var page = _pdfDocument.GetPage(i);
            using var imageStream = new InMemoryRandomAccessStream();
            var aspect = page.Size.Height / Math.Max(1.0, page.Size.Width);
            var options = new PdfPageRenderOptions
            {
                DestinationWidth = baseRenderWidth,
                DestinationHeight = (uint)Math.Max(100, Math.Round(baseRenderWidth * aspect))
            };

            await page.RenderToStreamAsync(imageStream, options);
            imageStream.Seek(0);

            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(imageStream);

            var pageImage = new Image
            {
                Source = bitmap,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var pageCard = new Border
            {
                Background = new SolidColorBrush(Microsoft.UI.Colors.White),
                BorderBrush = App.CurrentApp.GetThemeBrush("CardStrokeColorDefaultBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = pageImage
            };

            var pageCaption = new TextBlock
            {
                Text = $"Trang {i + 1} / {pageCount}",
                HorizontalAlignment = HorizontalAlignment.Center,
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                Foreground = App.CurrentApp.GetThemeBrush("TextFillColorTertiaryBrush"),
                Margin = new Thickness(0, 2, 0, 8)
            };

            PreviewBlocksHost.Children.Add(pageCard);
            PreviewBlocksHost.Children.Add(pageCaption);
        }
    }

    private void RenderDocxBlocks(List<DocxBlock> blocks)
    {
        PreviewBlocksHost.Children.Clear();

        var docContainer = new StackPanel
        {
            Spacing = 10,
            MaxWidth = 680,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var cardWrapper = new Border
        {
            Background = App.CurrentApp.GetThemeBrush("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = App.CurrentApp.GetThemeBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(24),
            Child = docContainer
        };

        foreach (var block in blocks)
        {
            if (string.Equals(block.Type, "heading", StringComparison.OrdinalIgnoreCase))
            {
                docContainer.Children.Add(new TextBlock
                {
                    Text = block.Text ?? string.Empty,
                    Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                    Margin = new Thickness(0, 6, 0, 2)
                });
            }
            else if (string.Equals(block.Type, "paragraph", StringComparison.OrdinalIgnoreCase))
            {
                docContainer.Children.Add(new TextBlock
                {
                    Text = block.Text ?? string.Empty,
                    Style = (Style)Application.Current.Resources["BodyTextBlockStyle"],
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true
                });
            }
            else if (string.Equals(block.Type, "table", StringComparison.OrdinalIgnoreCase) &&
                     block.Rows is { Count: > 0 })
            {
                docContainer.Children.Add(BuildDocxTableElement(block.Rows));
            }
        }

        if (docContainer.Children.Count == 0)
        {
            ShowFallback("Tệp không có nội dung văn bản để hiển thị.");
            return;
        }

        PreviewBlocksHost.Children.Add(cardWrapper);
    }

    private UIElement BuildDocxTableElement(List<List<string>> rows)
    {
        var maxCols = 0;
        foreach (var r in rows)
        {
            if (r.Count > maxCols) maxCols = r.Count;
        }

        if (maxCols == 0)
        {
            return new Border();
        }

        var tableGrid = new Grid();
        for (var c = 0; c < maxCols; c++)
        {
            tableGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        var borderBrush = App.CurrentApp.GetThemeBrush("CardStrokeColorDefaultBrush");
        var headerBg = App.CurrentApp.GetThemeBrush("LayerFillColorDefaultBrush");

        for (var rIdx = 0; rIdx < rows.Count; rIdx++)
        {
            tableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var row = rows[rIdx];
            for (var cIdx = 0; cIdx < maxCols; cIdx++)
            {
                var cellText = cIdx < row.Count ? row[cIdx] : string.Empty;
                var cellBorder = new Border
                {
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(0.5),
                    Padding = new Thickness(8, 6, 8, 6),
                    Background = rIdx == 0 ? headerBg : null,
                    Child = new TextBlock
                    {
                        Text = cellText,
                        TextWrapping = TextWrapping.Wrap,
                        IsTextSelectionEnabled = true,
                        FontWeight = rIdx == 0 ? FontWeights.SemiBold : FontWeights.Normal
                    }
                };
                Grid.SetRow(cellBorder, rIdx);
                Grid.SetColumn(cellBorder, cIdx);
                tableGrid.Children.Add(cellBorder);
            }
        }

        return new Border
        {
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 6, 0, 6),
            Child = tableGrid
        };
    }

    private void ShowFallback(string message)
    {
        FallbackMessageText.Text = message;
        FallbackPanel.Visibility = Visibility.Visible;
    }

    private void ShowActionStatus(string message, InfoBarSeverity severity)
    {
        ActionInfoBar.Message = message;
        ActionInfoBar.Severity = severity;
        ActionInfoBar.IsOpen = true;
    }

    private async void ZoomOutButton_Click(object sender, RoutedEventArgs e)
    {
        if (_pdfDocument is null || _zoomFactor <= 0.6)
        {
            return;
        }

        _zoomFactor = Math.Max(0.6, Math.Round(_zoomFactor - 0.15, 2));
        await RenderPdfPagesAsync();
    }

    private async void ZoomInButton_Click(object sender, RoutedEventArgs e)
    {
        if (_pdfDocument is null || _zoomFactor >= 1.8)
        {
            return;
        }

        _zoomFactor = Math.Min(1.8, Math.Round(_zoomFactor + 0.15, 2));
        await RenderPdfPagesAsync();
    }

    private void SaveDocButton_Click(object sender, RoutedEventArgs e)
    {
        var isNowSaved = App.CurrentApp.Storage.ToggleSavedDoc(_document.Name, _document.Path);
        RefreshActionButtons();
        StateMutated?.Invoke();
        ShowActionStatus(
            isNowSaved ? "Đã lưu tài liệu vào danh sách yêu thích." : "Đã bỏ lưu tài liệu.",
            InfoBarSeverity.Success);
    }

    private async void DownloadDocButton_Click(object sender, RoutedEventArgs e)
    {
        await SaveFileToDiskAsync(_document);
    }

    public async Task<bool> SaveFileToDiskAsync(Document doc)
    {
        DownloadDocButton.IsEnabled = false;
        DownloadDocText.Text = "Đang tải...";
        try
        {
            var bytes = await App.CurrentApp.Api.DownloadFileAsync(doc.Path);
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.Downloads,
                SuggestedFileName = Path.GetFileNameWithoutExtension(doc.Name)
            };

            var ext = string.IsNullOrEmpty(doc.Extension) ? ".bin" : doc.Extension;
            picker.FileTypeChoices.Add($"Tệp ({ext})", new List<string> { ext });

            var hwnd = App.CurrentApp.MainAppWindow?.WindowHandle ?? IntPtr.Zero;
            if (hwnd != IntPtr.Zero)
            {
                InitializeWithWindow.Initialize(picker, hwnd);
            }

            var file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                return false;
            }

            await FileIO.WriteBytesAsync(file, bytes);
            _ = LogDownloadSafeAsync(doc.Name, doc.Path);
            ShowActionStatus($"Đã lưu tệp: {file.Name}", InfoBarSeverity.Success);
            return true;
        }
        catch (ApiException ex)
        {
            ShowActionStatus(ex.Message, InfoBarSeverity.Error);
            return false;
        }
        catch (Exception ex)
        {
            ShowActionStatus($"Không thể lưu tệp: {ex.Message}", InfoBarSeverity.Error);
            return false;
        }
        finally
        {
            DownloadDocButton.IsEnabled = true;
            DownloadDocText.Text = "Tải về máy";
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
            // History logging failure should not interrupt file download UX.
        }
    }

    private void AddPrintDocButton_Click(object sender, RoutedEventArgs e)
    {
        var added = App.CurrentApp.Storage.AddDocToPrintCart(_document.Name, _document.Path);
        RefreshActionButtons();
        StateMutated?.Invoke();
        ShowActionStatus(
            added ? "Đã thêm tài liệu vào giỏ Thuê in." : "Tài liệu đã có sẵn trong giỏ Thuê in.",
            added ? InfoBarSeverity.Success : InfoBarSeverity.Informational);
    }

    private void CloseDialogButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }
}
