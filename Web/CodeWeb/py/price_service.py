"""price_service.py - Module quản lý và đọc bảng giá in theo thời gian thực (Hot-reload).
Tự động theo dõi file cấu hình text (price_config.txt) qua os.path.getmtime.
Nếu file bị sửa và lưu, hệ thống tự động tải lại giá mới mà không cần restart server.
"""

import os
import re
import threading
from pathlib import Path

# Thư mục gốc chứa file cấu hình bảng giá
APP_DIR = Path(__file__).resolve().parent

def _find_project_root() -> Path:
    current = APP_DIR
    for p in [current, *current.parents]:
        if (p / "price_config.txt").is_file() or (p / "Data").is_dir():
            return p
    return current.parents[-1]

PROJECT_ROOT = _find_project_root()
BASE_DIR = PROJECT_ROOT
DATA_DIR = Path(os.environ.get("DATA_DIR", PROJECT_ROOT / "Data"))
DEFAULT_CONFIG_PATH = Path(os.environ.get("PRICE_CONFIG_PATH", PROJECT_ROOT / "price_config.txt"))

# Danh sách đầy đủ các biến giá cần hỗ trợ
CONFIG_KEYS = [
    # Môn cơ bản
    "Toan",
    "Van",
    "Anh",
    # Môn có phân loại Chỉnh sửa (CS) và Nguyên bản (NB)
    "LyCS",
    "LyNB",
    "HoaCS",
    "HoaNB",
    "SinhCS",
    "SinhNB",
    "SuCS",
    "SuNB",
    "DiaCS",
    "DiaNB",
    "CnCS",
    "CnNB",
    "GdCS",
    "GdNB",
    "TinCS",
    "TinNB",
]

# Ánh xạ tên môn học trong hệ thống sang biến cấu hình tương ứng
SUBJECT_KEY_MAP = {
    "Toán": {"NB": "Toan", "CS": "Toan"},
    "Văn": {"NB": "Van", "CS": "Van"},
    "Anh": {"NB": "Anh", "CS": "Anh"},
    "Lý": {"CS": "LyCS", "NB": "LyNB"},
    "Hóa": {"CS": "HoaCS", "NB": "HoaNB"},
    "Sinh": {"CS": "SinhCS", "NB": "SinhNB"},
    "Sử": {"CS": "SuCS", "NB": "SuNB"},
    "Địa": {"CS": "DiaCS", "NB": "DiaNB"},
    "Công nghệ": {"CS": "CnCS", "NB": "CnNB"},
    "GDCD": {"CS": "GdCS", "NB": "GdNB"},
    "Tin học": {"CS": "TinCS", "NB": "TinNB"},
}

SAMPLE_TEMPLATE = """# ===================================================
# BẢNG GIÁ IN TÀI LIỆU (Đơn vị: VNĐ / bản)
# Định dạng mỗi dòng: <TênBiến>: <Giá>
# Tự động cập nhật theo thời gian thực (Real-time Hot-Reload)
# ===================================================

# Môn cơ bản
Toan: 0
Van: 0
Anh: 0

# Vật lý
LyCS: 0
LyNB: 0

# Hóa học
HoaCS: 0
HoaNB: 0

# Sinh học
SinhCS: 0
SinhNB: 0

# Lịch sử
SuCS: 0
SuNB: 0

# Địa lý
DiaCS: 0
DiaNB: 0

# Công nghệ
CnCS: 0
CnNB: 0

# Giáo dục công dân
GdCS: 0
GdNB: 0

# Tin học
TinCS: 0
TinNB: 0
"""

_lock = threading.Lock()
_cached_prices: dict[str, int] = {}
_cached_mtime: float = -1.0


def get_config_file_path() -> Path:
    """Xác định đường dẫn file price_config.txt (ưu tiên thư mục gốc project hoặc Data/)."""
    env_path = os.environ.get("PRICE_CONFIG_PATH", "").strip()
    if env_path and Path(env_path).is_file():
        return Path(env_path)
    if DEFAULT_CONFIG_PATH.is_file():
        return DEFAULT_CONFIG_PATH
    data_path = DATA_DIR / "price_config.txt"
    if data_path.is_file():
        return data_path
    py_path = APP_DIR / "price_config.txt"
    if py_path.is_file():
        return py_path
    return DEFAULT_CONFIG_PATH


def ensure_config_file() -> Path:
    """Tự sinh file mẫu nếu chưa tìm thấy price_config.txt với tất cả biến mang giá trị 0."""
    target = get_config_file_path()
    if not target.is_file():
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(SAMPLE_TEMPLATE, encoding="utf-8")
    return target


def format_vnd(val: int | float | None) -> str:
    """Định dạng số nguyên sang tiền tệ VND (ví dụ: 1000 -> 1.000 đ)."""
    try:
        n = int(val or 0)
    except (ValueError, TypeError):
        n = 0
    return f"{n:,}".replace(",", ".") + " đ"


def load_prices(force_reload: bool = False) -> dict[str, int]:
    """Đọc cấu hình bảng giá từ file text với cơ chế kiểm tra mtime (Real-time Hot-Reload).

    Tự động cập nhật ngay lập tức nếu file vừa được lưu mà không cần restart server.
    """
    global _cached_prices, _cached_mtime
    cfg_file = ensure_config_file()

    try:
        current_mtime = os.path.getmtime(cfg_file)
    except OSError:
        current_mtime = 0.0

    if not force_reload and _cached_mtime == current_mtime and _cached_prices:
        return _cached_prices

    with _lock:
        if not force_reload and _cached_mtime == current_mtime and _cached_prices:
            return _cached_prices

        # Khởi tạo giá trị mặc định 0 cho tất cả 19 biến
        prices: dict[str, int] = {k: 0 for k in CONFIG_KEYS}

        try:
            content = cfg_file.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            try:
                content = cfg_file.read_text(encoding="latin-1")
            except OSError:
                content = ""
        except OSError:
            content = ""

        # Parse từng dòng an toàn: strip khoảng trắng, bỏ qua dòng trống hoặc comment
        for raw_line in content.splitlines():
            line = raw_line.strip()
            if not line or line.startswith("#") or line.startswith("//") or line.startswith(";"):
                continue
            if ":" not in line:
                continue

            k_part, v_part = line.split(":", 1)
            var_name = k_part.strip()
            val_clean = re.sub(r"[^\d\-]", "", v_part.strip())

            try:
                val = int(val_clean) if val_clean else 0
            except ValueError:
                val = 0

            # Khớp không phân biệt hoa thường với danh sách key chuẩn
            matched_key = None
            for key in CONFIG_KEYS:
                if key.casefold() == var_name.casefold():
                    matched_key = key
                    break

            if matched_key:
                prices[matched_key] = max(0, val)
            else:
                # Vẫn lưu các key mở rộng nếu người dùng thêm vào
                prices[var_name] = max(0, val)

        _cached_prices = prices
        _cached_mtime = current_mtime
        return _cached_prices


def get_price_for_subject(subject: str, item_type: str = "NB") -> int:
    """Lấy đơn giá của một môn học cụ thể theo loại (CS hoặc NB).

    Trả về số nguyên từ file price_config.txt.
    """
    prices = load_prices()
    mapping = SUBJECT_KEY_MAP.get(subject)
    if mapping:
        var_name = mapping.get(item_type, mapping.get("NB"))
        if var_name and var_name in prices:
            return prices[var_name]

    # Tra cứu dự phòng theo tên kết hợp
    candidate = f"{subject}{item_type}"
    for k, v in prices.items():
        if k.casefold() == candidate.casefold():
            return v
    return 0


def get_all_prices_payload() -> dict:
    """Trả về dictionary đầy đủ chứa cả giá số nguyên và chuỗi format VND cho API."""
    prices = load_prices()
    formatted = {k: format_vnd(v) for k, v in prices.items()}
    return {
        "ok": True,
        "prices": prices,
        "formatted": formatted,
    }

