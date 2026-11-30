<div align="center">
  <h1>📚 Kho Học Liệu THCS Bến Tre</h1>
  <p><b>Hệ thống lưu trữ tài liệu học tập, đề thi và dịch vụ in ấn tài liệu tự động đa nền tảng</b></p>

  <p>
    <a href="https://github.com/Hetcuulan1/KhohoclieuTHCSBenTre/releases">
      <img src="https://img.shields.io/github/v/release/Hetcuulan1/KhohoclieuTHCSBenTre?style=flat-square&color=0078D4&label=Release" alt="Release">
    </a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20%7C%20Web-blue?style=flat-square" alt="Platform">
    <img src="https://img.shields.io/badge/.NET-8.0%20WinUI%203-512BD4?style=flat-square" alt="WinUI 3">
    <img src="https://img.shields.io/badge/Backend-Python-3776AB?style=flat-square" alt="Python">
    <img src="https://img.shields.io/github/license/Hetcuulan1/KhohoclieuTHCSBenTre?style=flat-square" alt="License">
  </p>
</div>

---

## ✨ Giới thiệu

**Kho Học Liệu THCS Bến Tre** là giải pháp thứ 2 đồng bộ giữa nền tảng Web và ứng dụng Desktop trên Windows, giúp học sinh dễ dàng tìm kiếm, tải về tài liệu ôn tập cũng như đặt in tài liệu trực tiếp mà không cần thao tác rườm rà.
Thay vì phải dùng hệ thống LMS, hệ thống này sẽ được cập nhật gần như ngay lập tức những tài liệu được gửi trên LMS về hệ thống.

## 🚀 Tính năng nổi bật

* **Tra cứu & Tải tài liệu tốc độ cao:** Phân loại khoa học theo từng môn học, khối lớp và bộ đề thi.
* **Ứng dụng Windows Native (`AppWindows`):** Giao diện hiện đại chuẩn Windows 11 (Mica), tối ưu hiệu năng khi duyệt và tải hàng loạt tài liệu.
* **Dịch vụ Thuê In tích hợp:** Gửi lệnh in tài liệu trực tiếp từ hệ thống, tự động tính toán số trang và theo dõi trạng thái đơn in.
* **Đồng bộ thời gian thực:** Dữ liệu giữa phiên bản Web (`Web/CodeWeb`) và ứng dụng Windows luôn được cập nhật liền mạch qua cơ sở dữ liệu dùng chung.
* **Đồng bộ tài khoản và dữ liệu:** Chỉ cần tạo tài khoản ở nền tảng App Windows hoặc Web, là có thể dùng cho cả nền tảng còn lại.

## 📸 Giao diện ứng dụng

| Giao diện Windows App | Giao diện Web |
| :---: | :---: |
| ![Windows App](link-anh-app-windows.png) | ![Web App](link-anh-web.png) |

## 📥 Tải về & Cài đặt

### I. Phiên bản Web

1. Truy cập server [**Discord**](https://discord.gg/hAf8Nju4u) tại đây.
2. Sau khi tham gia server, tại khu trò chuyện **notification**. Ở đây, mỗi khi có link server thì sẽ ưu tiên gửi vào đây trước, sau đó sẽ gửi lần lượt cho các cá nhân ở các nền tảng khác.

### II. Phiên bản local Web (không khuyến khích)

1. Tải Tailscale về máy tính, liên hệ [**Zalo**](https://zalo.me/0978033152) để lấy api key.
2. Tải Source code WebCode từ Github để có dự án.
3. Dùng Tailscale song song với web với địa chỉ `127.0.0.1:2342`.

> **Lưu ý:** Cách II chưa được nghiên cứu và đưa vào sử dụng một cách hiệu quả. Nếu phương án này không hoạt động, người dùng nên chuyển qua dùng bản web hoặc Windows App.

### III. Phiên bản Windows App

1. Truy cập mục [**Releases**](https://github.com/Hetcuulan1/KhohoclieuTHCSBenTre/releases/latest) để tải bản cài đặt mới nhất của **Kho Học Liệu Windows**.
2. Sau khi tải file `.msi` về máy, tiến hành cài đặt như một ứng dụng bình thường.
3. Mở app, đăng nhập và bắt đầu sử dụng.

### IV. Phiên bản Android (beta)

1. Truy cập mục [**Releases**](https://github.com/Hetcuulan1/KhohoclieuTHCSBenTre/releases/latest) để tải bản cài đặt mới nhất của **Kho Học Liệu Android**.
2. Khi cài đặt file `.apk`, tiến hành cài đặt như một ứng dụng apk bình thường.
3. Mở app và bắt đầu sử dụng.

## 🏗️ Cấu trúc mã nguồn

```text
KhohoclieuTHCSBenTre/
├── AppWindows/     # Mã nguồn ứng dụng Desktop (C# / WinUI 3 / .NET 8)
├── Web/CodeWeb/    # Mã nguồn nền tảng Web (Python / HTML / CSS / JS)
├── LICENSE         # Giấy phép mã nguồn mở MIT
└── README.md       # Tài liệu hướng dẫn
```

## ⚖️ Bản quyền sản phẩm

1. **Giấy phép sử dụng:** Dự án hoạt động phi lợi nhuận. Nếu sử dụng lại hoặc thương mại hóa các tệp tin từ dự án, bắt buộc ghi rõ `Copyright (c) 2026 Furinam-VN` ở cuối mỗi tệp.
2. **Đóng góp & Xây dựng:** Mã nguồn ứng dụng/website có trên 95% được tạo bởi Trí tuệ nhân tạo (AI), trong khi 100% tệp tin học liệu được tác giả trực tiếp tinh chỉnh thủ công.
3. **Bản quyền tài liệu:** Nội dung kiến thức thuộc bản quyền của giáo viên Trường THCS Bến Tre; phần thiết kế, định dạng tệp tin thuộc về Quản trị viên.
