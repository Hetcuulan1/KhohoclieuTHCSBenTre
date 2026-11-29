import os
import re
import subprocess
import sys
import time
from pathlib import Path

import pyautogui
import pyperclip
from pywinauto import Application, Desktop

pyautogui.FAILSAFE = False


def normalize_vn_phone(phone_number: str) -> str:
    """Chuẩn hóa số điện thoại Việt Nam về dạng 0xxxxxxxxx để tìm kiếm trên Zalo PC."""
    cleaned = re.sub(r"[\s.\-()]+", "", (phone_number or "").strip())
    if cleaned.startswith("+84") and len(cleaned) >= 12:
        cleaned = "0" + cleaned[3:]
    elif cleaned.startswith("84") and len(cleaned) >= 11 and cleaned[2] in "35789":
        cleaned = "0" + cleaned[2:]
    return cleaned


def _get_zalo_pids() -> set[int]:
    """Lấy danh sách PID của tiến trình Zalo.exe đang chạy trên Windows."""
    try:
        out = subprocess.check_output(
            ["tasklist", "/FI", "IMAGENAME eq Zalo.exe", "/FO", "CSV", "/NH"],
            text=True,
            encoding="utf-8",
            errors="replace",
        )
        pids: set[int] = set()
        for line in out.strip().splitlines():
            parts = [p.strip('"') for p in line.split(",")]
            if len(parts) > 1 and parts[1].isdigit():
                pids.add(int(parts[1]))
        return pids
    except Exception:
        return set()


def _find_zalo_executable() -> str | None:
    """Tìm đường dẫn Zalo.exe trên máy để kích hoạt cửa sổ nếu đang ẩn ở khay hệ thống."""
    local_app = os.environ.get("LOCALAPPDATA", "")
    if local_app:
        zalo_root = Path(local_app) / "Programs" / "Zalo"
        if zalo_root.is_dir():
            direct = zalo_root / "Zalo.exe"
            if direct.is_file():
                return str(direct)
            for sub in sorted(zalo_root.glob("Zalo-*"), reverse=True):
                cand = sub / "Zalo.exe"
                if cand.is_file():
                    return str(cand)
    return None


def _connect_zalo_window():
    """Kết nối đúng cửa sổ Zalo PC (ưu tiên khớp PID của Zalo.exe, tránh nhầm tab trình duyệt)."""
    zalo_pids = _get_zalo_pids()
    if zalo_pids:
        for w in Desktop(backend="uia").windows():
            if w.process_id() in zalo_pids and (w.window_text() or "").strip():
                return w

    # Nếu Zalo đang chạy ngầm trong tray (chưa có cửa sổ hiển thị), gọi Zalo.exe để mở lại cửa sổ
    zalo_exe = _find_zalo_executable()
    if zalo_exe:
        subprocess.Popen([zalo_exe], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        for _ in range(15):
            time.sleep(0.35)
            zalo_pids = _get_zalo_pids()
            for w in Desktop(backend="uia").windows():
                if w.process_id() in zalo_pids and (w.window_text() or "").strip():
                    return w

    # Fallback theo tiêu đề chính xác của Zalo PC
    app = Application(backend="uia").connect(title_re=r"^Zalo.*")
    return app.window(title_re=r"^Zalo.*")


def send_zalo_otp(phone_number: str, otp_code: str) -> bool:
    target_phone = normalize_vn_phone(phone_number)
    if not target_phone:
        print("Số điện thoại không hợp lệ.")
        return False

    # 1. Kết nối và đưa cửa sổ Zalo PC lên màn hình
    try:
        win = _connect_zalo_window()
        if win.is_minimized():
            win.restore()
        win.set_focus()
        time.sleep(0.35)
    except Exception as e:
        print(f"Không tìm thấy cửa sổ Zalo PC (hãy mở và đăng nhập Zalo PC trước): {e}")
        return False

    # 2. Mở thanh tìm kiếm của Zalo (Ctrl + F), xóa text cũ và dán số điện thoại
    pyautogui.hotkey("ctrl", "f")
    time.sleep(0.25)
    pyautogui.hotkey("ctrl", "a")
    pyautogui.press("backspace")
    time.sleep(0.1)

    pyperclip.copy(target_phone)
    pyautogui.hotkey("ctrl", "v")
    # Đợi 1.0–1.2 giây để Zalo PC tải kết quả tìm kiếm (cả Liên hệ lẫn Tìm bạn qua số điện thoại)
    time.sleep(1.1)

    # Nhấn Down rồi Enter để chọn đúng kết quả đầu tiên và mở khung chat
    pyautogui.press("down")
    time.sleep(0.2)
    pyautogui.press("enter")
    time.sleep(0.5)

    # 3. Nhập nội dung OTP bằng Clipboard (giữ chuẩn tiếng Việt có dấu)
    message = f"Mã OTP của bạn là {otp_code}, vui lòng không chia sẻ mã này cho bất kỳ ai"
    pyperclip.copy(message)
    pyautogui.hotkey("ctrl", "v")
    time.sleep(0.25)

    # Nhấn Enter để tự động gửi tin nhắn đi ngay lập tức
    pyautogui.press("enter")
    time.sleep(0.2)
    print(f"Đã gửi tin nhắn OTP cho số [{target_phone}]!")
    return True


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        try:
            sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        except Exception:
            pass
    recipient = sys.argv[1] if len(sys.argv) > 1 else "My Documents"
    otp = sys.argv[2] if len(sys.argv) > 2 else "x"
    ok = send_zalo_otp(recipient, otp)
    sys.exit(0 if ok else 1)
