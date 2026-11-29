using Kho_Học_Liệu.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using Windows.UI;

namespace Kho_Học_Liệu;

public partial class App : Application
{
    public const string OfficialTermsText =
        "ĐIỀU KHOẢN DỊCH VỤ (ToS) & THỎA THUẬN NGƯỜI DÙNG CUỐI (EULA)\n" +
        "Nền tảng: Kho Học Liệu & Thuê In\n" +
        "Phiên bản: 1.0 | Cập nhật lần cuối: Tháng 11/2026\n\n" +
        "Chào mừng bạn đến với Kho Học Liệu & Thuê In. Bằng việc truy cập hệ thống, đăng ký tài khoản, tải học liệu hoặc gửi yêu cầu đặt in, bạn xác nhận đã đọc, hiểu và đồng ý bị ràng buộc bởi toàn bộ các điều khoản dưới đây.\n\n" +
        "ĐIỀU 1: PHẠM VI DỊCH VỤ & ĐỐI TƯỢNG SỬ DỤNG\n" +
        "• Nội dung dịch vụ: Nền tảng cung cấp hai chức năng chính gồm: (a) Lưu trữ và chia sẻ miễn phí tài liệu ôn tập, đề cương học tập; và (b) Dịch vụ hỗ trợ in ấn tài liệu theo yêu cầu.\n" +
        "• Phạm vi đối tượng: Hệ thống mở đăng ký tự do nhưng chỉ phục vụ và áp dụng giao dịch trong phạm vi học sinh trường THCS Bến Tre. Các tài khoản hoặc đơn đặt in đăng ký từ ngoài phạm vi nhà trường sẽ không được hỗ trợ và có thể bị từ chối phục vụ.\n\n" +
        "ĐIỀU 2: THỎA THUẬN CẤP PHÉP SỬ DỤNG TÀI LIỆU (EULA)\n" +
        "• Nguồn gốc & Phân loại tài liệu:\n" +
        "  - Tài liệu trên hệ thống được tổng hợp từ nguồn học liệu nhà trường (LMS) và hoàn toàn miễn phí 100% đối với thao tác xem trực tuyến hoặc tải về.\n" +
        "  - Bản Nguyên bản (NB): Là tệp tài liệu gốc được giữ nguyên vẹn nội dung, định dạng và bố cục ban đầu từ nguồn phát hành.\n" +
        "  - Bản Chỉnh sửa (CS): Là phiên bản đã được Admin tối ưu hóa lại căn lề, khoảng cách dòng và bố cục trang nhằm mục đích thu gọn số trang giấy, giúp người dùng tiết kiệm chi phí khi in ấn mà không làm thay đổi nội dung kiến thức.\n" +
        "• Quyền sử dụng & Sở hữu trí tuệ:\n" +
        "  - Nền tảng cấp cho bạn quyền truy cập, tải về và sử dụng tài liệu cho mục đích học tập, ôn luyện cá nhân. Bạn được phép chia sẻ lại các bản tài liệu công khai trên web với mục đích phi lợi nhuận.\n" +
        "  - Quyền sở hữu mã nguồn, giao diện và cấu trúc vận hành website thuộc về Admin. Nội dung kiến thức trong tài liệu thuộc quyền tác giả của đơn vị/giáo viên biên soạn gốc.\n\n" +
        "ĐIỀU 3: QUY ĐỊNH TÀI KHOẢN & BẢO MẬT THÔNG TIN\n" +
        "• Đăng ký & Bảo mật dữ liệu cá nhân:\n" +
        "  - Khi đăng ký tài khoản, người dùng cần cung cấp chính xác Họ tên và Lớp để phục vụ việc quản lý và bàn giao bản in.\n" +
        "  - Mật khẩu người dùng được hệ thống mã hóa (hash) trong cơ sở dữ liệu. Admin cam kết không chia sẻ hay mua bán thông tin cá nhân của người dùng cho bất kỳ bên thứ ba nào.\n" +
        "• Quy tắc đặt mật khẩu an toàn:\n" +
        "  - Nhằm đảm bảo an toàn tối đa cho dữ liệu cá nhân, người dùng không được sử dụng chung mật khẩu với các tài khoản quan trọng khác (như Google, Facebook, tài khoản ngân hàng...).\n" +
        "  - Ví dụ minh họa: Nếu mật khẩu Google hoặc Facebook của bạn là Deptraibakhiso1thegioi, khi đăng ký trên web bạn bắt buộc phải đặt một mật khẩu hoàn toàn khác, chẳng hạn như Xautrainhamso1alibaba.\n" +
        "  - Người dùng tự chịu trách nhiệm bảo mật thông tin đăng nhập của mình.\n\n" +
        "ĐIỀU 4: QUY TẮC ỨNG XỬ & AN NINH HỆ THỐNG\n" +
        "• Nghiêm cấm can thiệp kỹ thuật: Người dùng tuyệt đối không mở hoặc can thiệp vào Công cụ dành cho nhà phát triển (F12 / Developer Tools), không rà quét API, chỉnh sửa mã nguồn phía client hay khai thác lỗ hổng hệ thống. Do nền tảng vẫn đang trong giai đoạn hoàn thiện các lớp bảo mật, mọi hành vi cố tình tác động kỹ thuật đều bị coi là vi phạm nghiêm trọng.\n" +
        "• Chế tài xử lý: Hệ thống không giới hạn tần suất tải tài liệu hợp lệ, nhưng sẽ khóa tài khoản vĩnh viễn không cần báo trước đối với các hành vi phá hoại, spam đơn đặt in ảo hoặc cố tình vọc phá hệ thống.\n\n" +
        "ĐIỀU 5: QUY ĐỊNH DỊCH VỤ THUÊ IN & THANH TOÁN\n" +
        "• Cách tính phí & Xác nhận đơn:\n" +
        "  - Nền tảng chỉ thu phí đối với dịch vụ in ấn thực tế. Chi phí mỗi đơn hàng được tính tự động dựa trên bảng giá niêm yết công khai trên website tại thời điểm đặt đơn.\n" +
        "  - Tất cả đơn đặt in sau khi gửi lên hệ thống sẽ ở trạng thái chờ và được Admin kiểm tra, duyệt thủ công trước khi tiến hành in.\n" +
        "• Thời hạn hủy/sửa đơn & Chính sách không đổi trả:\n" +
        "  - Người dùng chỉ được phép yêu cầu hủy hoặc thay đổi nội dung đơn hàng trước 21:30 (hoặc trước thời điểm đơn được Admin bấm xác nhận duyệt in).\n" +
        "  - Do đặc thù dịch vụ in ấn theo yêu cầu với chi phí thấp (chỉ từ vài nghìn đồng/tài liệu), các đơn hàng đã được duyệt và tiến hành in sẽ không áp dụng chính sách hoàn hủy hay đổi trả dưới mọi hình thức (bao gồm trường hợp người dùng tự chọn nhầm file hoặc nhầm môn học).\n" +
        "• Giao nhận & Thanh toán:\n" +
        "  - Hình thức thanh toán: Thanh toán tiền mặt trực tiếp khi nhận tài liệu (COD).\n" +
        "  - Địa điểm nhận hàng: Người dùng đến nhận bản in trực tiếp tại lớp 9/13 theo thông tin lớp đã đăng ký trên tài khoản.\n\n" +
        "ĐIỀU 6: HƯỚNG DẪN KỸ THUẬT KHI TỰ IN ẤN\n" +
        "Để đảm bảo chất lượng bản in không bị lỗi hiển thị, người dùng cần tuân thủ quy chuẩn thao tác sau:\n" +
        "• Ưu tiên in trực tiếp từ Google Docs: Một số tệp tin khi tải trực tiếp về máy có thể phát sinh lỗi font chữ, lệch lề hoặc lệch định dạng. Khuyến khích mở và thực hiện lệnh in trực tiếp thông qua giao diện Google Docs.\n" +
        "• Tắt tiêu đề đầu/cuối trang (Headers & Footers): Khi mở hộp thoại in trên trình duyệt, vui lòng thao tác: Tệp (File) → In (Print) → More settings (Cài đặt khác) → Bỏ chọn (tắt) mục Print headers and footers. (Thao tác này giúp loại bỏ 2 dòng thông tin tự động gồm ngày giờ, tên tệp ở mép trên và đường dẫn liên kết ở mép dưới trang giấy).\n\n" +
        "ĐIỀU 7: VẬN HÀNH HỆ THỐNG & HỖ TRỢ NGƯỜI DÙNG\n" +
        "• Tính khả dụng của hệ thống: Website hiện được vận hành thông qua đường hầm kết nối linh hoạt (Ngrok) tùy theo khung giờ hoạt động của máy chủ. Hệ thống có thể tạm ngưng để bảo trì hoặc cập nhật đường dẫn truy cập mà không cần thông báo trước.\n" +
        "• Giới hạn trách nhiệm: Admin không chịu trách nhiệm đối với các sự cố gián đoạn do đường truyền mạng phía người dùng, lỗi hiển thị từ trình duyệt cá nhân hoặc việc người dùng bỏ qua hướng dẫn định dạng trước khi tự in.\n" +
        "• Kênh liên hệ & Giải quyết khiếu nại:\n" +
        "  - Mọi thắc mắc về tài liệu, báo lỗi hệ thống hoặc hỗ trợ đơn đặt in, vui lòng liên hệ trực tiếp qua Zalo Admin: 0978033152.\n" +
        "  - Thời gian phản hồi và xử lý hỗ trợ dự kiến trong vòng 12 giờ kể từ khi tiếp nhận tin nhắn.";

    public static App CurrentApp => (App)Current;

    public LocalStorageService Storage { get; }
    public ApiService Api { get; }
    public MainWindow? MainAppWindow { get; private set; }

    public ElementTheme CurrentElementTheme =>
        string.Equals(Storage.GetSiteTheme(), "light", StringComparison.OrdinalIgnoreCase)
            ? ElementTheme.Light
            : ElementTheme.Dark;

    public App()
    {
        Storage = new LocalStorageService();
        Storage.EnsureInitialized();
        Api = new ApiService(Storage);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainAppWindow = new MainWindow();
        ApplyTheme(Storage.GetSiteTheme());
        MainAppWindow.Activate();
    }

    public void ApplyTheme(string siteTheme)
    {
        var normalized = string.Equals(siteTheme, "light", StringComparison.OrdinalIgnoreCase)
            ? "light"
            : "dark";

        if (!string.Equals(Storage.GetSiteTheme(), normalized, StringComparison.OrdinalIgnoreCase))
        {
            Storage.SetSiteTheme(normalized);
        }

        if (MainAppWindow?.Content is FrameworkElement rootElement)
        {
            var requested = normalized == "light" ? ElementTheme.Light : ElementTheme.Dark;
            rootElement.RequestedTheme = requested;
            UpdateTitleBarCaptionColors(requested);
        }
    }

    public Brush GetThemeBrush(string key)
    {
        var themeKey = CurrentElementTheme == ElementTheme.Light ? "Light" : "Default";

        if (Resources.ThemeDictionaries.TryGetValue(themeKey, out var dictObj) &&
            dictObj is ResourceDictionary themeDict &&
            themeDict.TryGetValue(key, out var val) &&
            val is Brush themeBrush)
        {
            return themeBrush;
        }

        foreach (var merged in Resources.MergedDictionaries)
        {
            if (merged.ThemeDictionaries.TryGetValue(themeKey, out var mergedDictObj) &&
                mergedDictObj is ResourceDictionary mergedDict &&
                mergedDict.TryGetValue(key, out var mergedVal) &&
                mergedVal is Brush mergedBrush)
            {
                return mergedBrush;
            }

            if (merged.TryGetValue(key, out var mDirectVal) && mDirectVal is Brush mDirectBrush)
            {
                return mDirectBrush;
            }
        }

        if (Resources.TryGetValue(key, out var fallback) && fallback is Brush fallbackBrush)
        {
            return fallbackBrush;
        }

        return new SolidColorBrush(themeKey == "Light" ? Colors.Black : Colors.White);
    }

    private void UpdateTitleBarCaptionColors(ElementTheme theme)
    {
        if (MainAppWindow?.AppWindow?.TitleBar is not { } titleBar)
        {
            return;
        }

        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

        if (theme == ElementTheme.Light)
        {
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 26, 28, 35);
            titleBar.ButtonHoverForegroundColor = Colors.Black;
            titleBar.ButtonPressedForegroundColor = Colors.Black;
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(20, 0, 0, 0);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(35, 0, 0, 0);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(140, 26, 28, 35);
        }
        else
        {
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 245, 245, 247);
            titleBar.ButtonHoverForegroundColor = Colors.White;
            titleBar.ButtonPressedForegroundColor = Colors.White;
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(24, 255, 255, 255);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(40, 255, 255, 255);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(140, 245, 245, 247);
        }
    }
}
