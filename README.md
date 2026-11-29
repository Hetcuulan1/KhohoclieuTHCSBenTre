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

1. Truy cập mục [**Releases**](https://github.com/Hetcuulan1/KhohoclieuTHCSBenTre/releases/latest) để tải bản cài đặt mới nhất của **Kho Học Liệu Windows**.
2. Giải nén (nếu là file `.zip`) và chạy tệp thực thi để bắt đầu sử dụng.

## 🏗️ Cấu trúc mã nguồn

```text
KhohoclieuTHCSBenTre/
├── AppWindows/     # Mã nguồn ứng dụng Desktop (C# / WinUI 3 / .NET 8)
├── Web/CodeWeb/    # Mã nguồn nền tảng Web (Python / HTML / CSS / JS)
├── LICENSE         # Giấy phép mã nguồn mở MIT
└── README.md       # Tài liệu hướng dẫn
