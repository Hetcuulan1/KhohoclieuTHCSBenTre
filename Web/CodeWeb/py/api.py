"""api.py - API tài khoản / đơn in / admin.



Dữ liệu đơn in lưu trong data.json; mỗi tài khoản lưu riêng tại files/Data/Datausers/Uxxxx.json;



ảnh đại diện lưu tại files/Data/Ava/.







Gắn vào server.py bằng: app.include_router(router)



"""
import hashlib
import io
import json
import os
import re
import secrets
import shutil
import subprocess
import sys
import threading
import time
import uuid
import zipfile
import unicodedata

def _vietnamese_to_ascii(text: str) -> str:
    s = unicodedata.normalize("NFD", text)
    s = "".join(ch for ch in s if unicodedata.category(ch) != "Mn")
    return s.replace("đ", "d").replace("Đ", "D")

from datetime import datetime, timedelta, timezone
from pathlib import Path

from fastapi import APIRouter, BackgroundTasks, File, Form, Header, HTTPException, Request, UploadFile
from fastapi.responses import FileResponse, Response
from pydantic import BaseModel, ConfigDict, Field
from price_service import get_all_prices_payload, get_price_for_subject
from backup_service import BackupService

APP_DIR = Path(__file__).resolve().parent
CODE_DIR = Path(__file__).resolve().parents[1]
HTML_DIR = CODE_DIR / "html"
JS_DIR = CODE_DIR / "js"

def _find_project_root() -> Path:
    current = APP_DIR
    for p in [current, *current.parents]:
        if (p / "Data").is_dir() or (p / "price_config.txt").is_file():
            return p
    return current.parents[-1]

PROJECT_ROOT = _find_project_root()
BASE_DIR = PROJECT_ROOT
DATA_DIR = Path(os.environ.get("DATA_DIR", PROJECT_ROOT / "Data"))
DATA_FILE = JS_DIR / "data.json"
UPLOAD_DIR = DATA_DIR / "uploads"
USERS_DIR = DATA_DIR / "Datausers"
AVA_DIR = DATA_DIR / "Ava"
DEFAULT_AVATAR = DATA_DIR / "default_avatar.png"
DASHBOARD_TEMPLATE = HTML_DIR / "dashboard_template.html"
OTP_STORE_FILE = DATA_DIR / "otp_sessions.json"
SEND_ZALO_OTP_SCRIPT = APP_DIR / "send_zalo_otp.py"
_GDRIVE_ROOT = Path(r"G:\My Drive\Web ctn\TAI LIEU\ON THI")
DOCS_ROOT = _GDRIVE_ROOT if _GDRIVE_ROOT.is_dir() else (DATA_DIR / "TAI LIEU" / "ON THI")
OTP_TTL_SECONDS = 300
OTP_VERIFIED_TTL_SECONDS = 600
OTP_MAX_ATTEMPTS = 5
VN_PHONE_RE = re.compile(r"^0(3|5|7|8|9)\d{8}$")
_otp_lock = threading.Lock()
_zalo_gui_lock = threading.Lock()
backup_service = BackupService(DATA_FILE, USERS_DIR, DATA_DIR / "Backups")

# Mã bí mật nằm ở SERVER (ghi đè bằng biến môi trường ADMIN_CODE / DEV_CODE)
ADMIN_CODE = os.environ.get("ADMIN_CODE", "856769363")
DEV_CODE = os.environ.get("DEV_CODE", "09871234")

PRICES = {"NB": 1000, "CS": 1500}  # đồng/bản - phải khớp PRICES trong app.js
SUBJECTS = {"Toán", "Văn", "Anh", "Lý", "Hóa", "Sinh", "Sử", "Địa", "GDCD", "Công nghệ", "Tin học"}
ALLOWED_EXT = {".pdf", ".docx"}
ALLOWED_AVA_EXT = {".png", ".jpg", ".jpeg", ".webp", ".gif"}
MAX_FILE_BYTES = 15 * 1024 * 1024
MAX_AVA_BYTES = 5 * 1024 * 1024
MAX_FILES = 10
VOUCHER_VALUE = 100          # 1 voucher = 100đ
DEFAULT_PASSWORD = "0"       # mật khẩu sau khi admin reset
MAX_LOG = 100                # số dòng lịch sử đăng nhập / tải file giữ lại
ETA_BASE_MIN = 5             # phút chuẩn bị cho mỗi đơn (ước tính hàng đợi)
ETA_PER_COPY_MIN = 1         # thêm 1 phút cho mỗi bản in
BATCH_MAX_BYTES = 200 * 1024 * 1024   # giới hạn tổng dung lượng 1 lần tải hàng loạt
VN_TZ = timezone(timedelta(hours=7))   # giờ Việt Nam (không cần gói tzdata trên Windows)
PENDING, DONE = "pending", "done"
CODE_RE = r"(DI\d{6}|\d{6}-\d{5})"     # mã đơn (không có dấu #): mới 031126-00001, cũ DI123456
UID_RE = r"^U\d{4,}$"                  # mã định danh người dùng: U0001, U0002,...

router = APIRouter()
_lock = threading.Lock()  # tránh 2 request ghi data.json / Datausers cùng lúc

# ---------- Lưu trữ data.json & Workspace người dùng (Data/Datausers/{account_id}/) ----------

def ensure_data_dirs() -> None:
    """Đảm bảo các thư mục lưu trữ Data, Datausers, Ava và uploads luôn tồn tại."""
    USERS_DIR.mkdir(parents=True, exist_ok=True)
    AVA_DIR.mkdir(parents=True, exist_ok=True)
    UPLOAD_DIR.mkdir(parents=True, exist_ok=True)

def now_iso() -> str:
    return datetime.now(timezone.utc).isoformat(timespec="seconds")

def _parse_uid_seq(uid: str | None) -> int:
    if not uid or not isinstance(uid, str):
        return 0
    m = re.fullmatch(r"U(\d+)", uid.strip().upper())
    return int(m.group(1)) if m else 0

def _normalize_user(u: dict) -> dict:
    """Chuẩn hóa các trường dữ liệu của tài khoản người dùng (đồng bộ id, uid, account_id - ĐÃ BỎ NICKNAME)."""
    raw_id = u.get("account_id") or u.get("uid") or u.get("id")
    if isinstance(raw_id, str) and re.fullmatch(UID_RE, raw_id.strip().upper()):
        uid = raw_id.strip().upper()
    else:
        uid = None
    u["uid"] = uid
    u["id"] = uid
    u["account_id"] = uid
    u.setdefault("username", "")
    # Bỏ hoàn toàn trường nickname
    u.pop("nickname", None)
    u.setdefault("fullname", u.get("username", ""))
    u.setdefault("role", "Quản trị viên" if u.get("isAdmin") else "Học sinh")
    u.setdefault("class", "")
    u.setdefault("email", "")
    u.setdefault("phone", "")
    u.setdefault("phoneVerified", False)
    u.setdefault("verifiedAt", None)
    u.setdefault("createdAt", now_iso())
    u.setdefault("voucher", 0)
    u.setdefault("mustChangePassword", False)
    u.setdefault("loginHistory", [])
    u.setdefault("downloadHistory", [])
    u.setdefault("config", {})

    raw_ava = u.get("avatar")
    if isinstance(raw_ava, int) and 0 <= raw_ava <= 5:
        u["avatar"] = raw_ava
    else:
        u["avatar"] = 0

    if uid:
        u["avatar_path"] = "./avatar.png"
        u["avatarFile"] = "avatar.png"
        u["avatarUrl"] = f"/user/{uid}/avatar"
        u["dashboardUrl"] = f"/user/{uid}/dashboard"
    else:
        u.setdefault("avatarFile", "avatar.png")
        u.setdefault("avatar_path", "./avatar.png")
        u.setdefault("avatarUrl", None)
        u.setdefault("dashboardUrl", None)

    return u

def next_user_uid(db: dict) -> str:
    """Sinh mã định danh duy nhất tiếp theo: U0001, U0002,... tự động tăng."""
    ensure_data_dirs()
    max_seq = int(db.get("lastUserSeq") or 0)
    for u in db.get("users", []):
        max_seq = max(max_seq, _parse_uid_seq(u.get("account_id") or u.get("uid") or u.get("id")))
    for p in USERS_DIR.glob("U*.json"):
        max_seq = max(max_seq, _parse_uid_seq(p.stem))
    for d in USERS_DIR.iterdir():
        if d.is_dir() and re.fullmatch(UID_RE, d.name):
            max_seq = max(max_seq, _parse_uid_seq(d.name))
    nxt = max_seq + 1
    db["lastUserSeq"] = nxt
    return f"U{nxt:04d}"

def init_user_workspace(user: dict, db: dict | None = None) -> None:
    """Tự động khởi tạo thư mục riêng biệt Data/Datausers/{account_id}/



    gồm đủ 3 thành phần riêng:



    1. dashboard.html: Bản sao từ dashboard_template.html



    2. user_data.json: Dữ liệu cá nhân (Account ID, Họ tên, Role, avatar cục bộ, config... - ĐÃ BỎ NICKNAME)



    3. avatar.png: Copy từ Data/default_avatar.png



    """
    ensure_data_dirs()
    uid = user.get("account_id") or user.get("uid") or user.get("id")
    if not uid:
        return
    user_dir = USERS_DIR / uid
    user_dir.mkdir(parents=True, exist_ok=True)

    # 1. avatar.png
    ava_file = user_dir / "avatar.png"
    if not ava_file.is_file():
        if DEFAULT_AVATAR.is_file():
            shutil.copyfile(DEFAULT_AVATAR, ava_file)
        else:
            # Fallback nếu default_avatar chưa có: tìm trong AVA_DIR
            for ext in (".png", ".jpg", ".jpeg", ".webp"):
                old_cand = AVA_DIR / f"{uid}{ext}"
                if old_cand.is_file():
                    shutil.copyfile(old_cand, ava_file)
                    break

    # 2. dashboard.html
    dash_file = user_dir / "dashboard.html"
    if not dash_file.is_file() and DASHBOARD_TEMPLATE.is_file():
        shutil.copyfile(DASHBOARD_TEMPLATE, dash_file)

    # 3. user_data.json
    save_user_workspace_json(user, db)

_USER_WS_LOCK = threading.Lock()

def save_user_workspace_json(user: dict, db: dict | None = None) -> None:
    """Ghi dữ liệu cá nhân vào files/Data/Datausers/{account_id}/user_data.json (ĐÃ BỎ NICKNAME)."""
    uid = user.get("account_id") or user.get("uid") or user.get("id")
    if not uid:
        return
    user_dir = USERS_DIR / uid
    user_dir.mkdir(parents=True, exist_ok=True)

    uname = user.get("username", "")
    spent = 0
    orders_done = 0
    orders_pending = 0
    if uname and db and "orders" in db:
        for o in db.get("orders", []):
            if o.get("username") == uname:
                if o.get("status") == DONE:
                    orders_done += 1
                    spent += int(o.get("total") or 0)
                elif o.get("status") == PENDING:
                    orders_pending += 1
    else:
        spent = user.get("spent") or user.get("totalDonated") or 0
        orders_done = user.get("ordersDone", 0)
        orders_pending = user.get("ordersPending", 0)

    cls_str = user.get("class", "")
    grade = user.get("grade")
    class_no = user.get("class_no")
    if (grade is None or class_no is None) and "/" in cls_str:
        try:
            g, c = cls_str.split("/", 1)
            grade = int(g)
            class_no = int(c)
        except (ValueError, TypeError):
            pass

    role = user.get("role")
    if not role:
        role = "Quản trị viên" if user.get("isAdmin") else "Học sinh"

    data = {
        "account_id": uid,
        "uid": uid,
        "id": uid,
        "username": uname,
        "fullname": user.get("fullname") or uname,
        "role": role,
        "isAdmin": bool(user.get("isAdmin", False)),
        "class": cls_str,
        "grade": grade if grade is not None else 9,
        "class_no": class_no if class_no is not None else 1,
        "email": user.get("email", ""),
        "phone": user.get("phone", ""),
        "phoneVerified": bool(user.get("phoneVerified", False)),
        "verifiedAt": user.get("verifiedAt"),
        "avatar_path": "./avatar.png",
        "avatarUrl": f"/user/{uid}/avatar",
        "dashboardUrl": f"/user/{uid}/dashboard",
        "voucher": user.get("voucher", 0),
        "spent": spent,
        "totalDonated": spent,
        "ordersDone": orders_done,
        "ordersPending": orders_pending,
        "createdAt": user.get("createdAt", now_iso()),
        "config": user.get("config") or {},
        "mustChangePassword": user.get("mustChangePassword", False),
        "loginHistory": user.get("loginHistory", []),
        "downloadHistory": user.get("downloadHistory", []),
        "password": user.get("password"),
        "passcode": user.get("passcode"),
    }
    data.pop("nickname", None)

    target = user_dir / "user_data.json"
    content = json.dumps(data, ensure_ascii=False, indent=2)
    with _USER_WS_LOCK:
        tmp = user_dir / f".user_data.{uuid.uuid4().hex[:8]}.tmp"
        try:
            tmp.write_text(content, encoding="utf-8")
            os.replace(tmp, target)
        finally:
            if tmp.exists():
                try:
                    tmp.unlink()
                except OSError:
                    pass

def save_user_file(user: dict, db: dict | None = None) -> None:
    """Ghi nguyên tử dữ liệu người dùng vào workspace và file tương thích ngược."""
    ensure_data_dirs()
    _normalize_user(user)
    uid = user.get("account_id") or user.get("uid") or user.get("id")
    if not uid or not re.fullmatch(UID_RE, uid):
        raise ValueError(f"Mã người dùng không hợp lệ: {uid}")

    init_user_workspace(user, db)

    # File json tương thích ngược
    target = USERS_DIR / f"{uid}.json"
    tmp = target.with_suffix(".json.tmp")
    tmp.write_text(json.dumps(user, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(tmp, target)

def delete_user_files(user: dict) -> None:
    """Xóa toàn bộ thư mục workspace riêng Datausers/{account_id}/ và file liên quan khi xóa user."""
    uid = user.get("account_id") or user.get("uid") or user.get("id")
    if not uid:
        return
    user_dir = USERS_DIR / uid
    if user_dir.is_dir():
        try:
            shutil.rmtree(user_dir, ignore_errors=True)
        except OSError:
            pass
    ufile = USERS_DIR / f"{uid}.json"
    if ufile.is_file():
        try:
            ufile.unlink()
        except OSError:
            pass
    for ava in AVA_DIR.glob(f"{uid}*"):
        if ava.is_file():
            try:
                ava.unlink()
            except OSError:
                pass

def load_db() -> dict:
    ensure_data_dirs()
    try:
        db = json.loads(DATA_FILE.read_text(encoding="utf-8"))
    except FileNotFoundError:
        db = {}
    except json.JSONDecodeError as error:
        if backup_service.restore_latest():
            try:
                db = json.loads(DATA_FILE.read_text(encoding="utf-8"))
            except (OSError, json.JSONDecodeError) as retry_err:
                raise HTTPException(status_code=500, detail="data.json bị lỗi định dạng.") from retry_err
        else:
            raise HTTPException(status_code=500, detail="data.json bị lỗi định dạng.") from error

    legacy_users = db.get("users") or []
    db.setdefault("orders", [])
    db.setdefault("sessions", {})
    db.setdefault("lastUserSeq", 0)

    user_records: dict[str, dict] = {}

    # 1. Quét từ các thư mục workspace riêng: Data/Datausers/Uxxxx/user_data.json
    for user_folder in USERS_DIR.iterdir():
        if user_folder.is_dir() and re.fullmatch(UID_RE, user_folder.name):
            u_json = user_folder / "user_data.json"
            if u_json.is_file():
                try:
                    u = json.loads(u_json.read_text(encoding="utf-8"))
                    if isinstance(u, dict) and u.get("username"):
                        u["uid"] = user_folder.name
                        u["id"] = user_folder.name
                        u["account_id"] = user_folder.name
                        user_records[user_folder.name] = u
                except (OSError, json.JSONDecodeError):
                    pass

    # 2. Quét từ các file người dùng tương thích: Data/Datausers/Uxxxx.json
    for ufile in USERS_DIR.glob("U*.json"):
        if ufile.stem not in user_records and re.fullmatch(UID_RE, ufile.stem):
            try:
                u = json.loads(ufile.read_text(encoding="utf-8"))
                if isinstance(u, dict) and u.get("username"):
                    u["uid"] = ufile.stem
                    u["id"] = ufile.stem
                    u["account_id"] = ufile.stem
                    user_records[ufile.stem] = u
            except (OSError, json.JSONDecodeError):
                pass

    loaded_users: list[dict] = []
    seen_uids: set[str] = set()
    seen_usernames: set[str] = set()

    for uid_key in sorted(user_records.keys(), key=lambda k: (_parse_uid_seq(k), k)):
        u = user_records[uid_key]
        _normalize_user(u)
        seen_uids.add(u["uid"])
        db["lastUserSeq"] = max(int(db["lastUserSeq"]), _parse_uid_seq(u["uid"]))
        seen_usernames.add(u["username"].casefold())
        init_user_workspace(u, db)
        loaded_users.append(u)

    needs_migration_save = False
    for lu in legacy_users:
        if not isinstance(lu, dict) or not lu.get("username"):
            continue
        uname_key = lu["username"].casefold()
        if uname_key in seen_usernames:
            needs_migration_save = True
            continue
        _normalize_user(lu)
        if not lu.get("uid") or lu["uid"] in seen_uids:
            max_seq = max(
                int(db.get("lastUserSeq") or 0),
                max((_parse_uid_seq(x.get("uid")) for x in loaded_users), default=0),
            )
            nxt = max_seq + 1
            db["lastUserSeq"] = nxt
            lu["uid"] = f"U{nxt:04d}"
            lu["id"] = lu["uid"]
            lu["account_id"] = lu["uid"]
        seen_uids.add(lu["uid"])
        seen_usernames.add(uname_key)
        loaded_users.append(lu)
        save_user_file(lu, db)
        needs_migration_save = True

    db["users"] = loaded_users
    ids = {u["username"]: u["uid"] for u in db["users"]}

    for o in db["orders"]:
        if o.get("status") not in (PENDING, DONE):
            o["status"] = PENDING
        o.setdefault("username", None)
        o.setdefault("doneAt", None)
        o.setdefault("discount", 0)
        o.setdefault("subtotal", o.get("total"))
        o.setdefault("libPaths", [])
        if not o.get("userId"):
            o["userId"] = ids.get(o["username"]) if o.get("username") else None

    if needs_migration_save:
        save_db(db)

    return db

def save_db(db: dict) -> None:
    """Lưu đồng bộ người dùng vào workspace và data.json."""
    ensure_data_dirs()
    active_uids: set[str] = set()
    for u in db.get("users", []):
        _normalize_user(u)
        if not u.get("uid"):
            uid = next_user_uid(db)
            u["uid"] = uid
            u["id"] = uid
            u["account_id"] = uid
        else:
            db["lastUserSeq"] = max(int(db.get("lastUserSeq") or 0), _parse_uid_seq(u["uid"]))
        active_uids.add(u["uid"])
        save_user_file(u, db)

    # Dọn dẹp các file user thừa không còn trong active_uids
    for existing_file in USERS_DIR.glob("U*.json"):
        if existing_file.stem not in active_uids:
            try:
                existing_file.unlink()
            except OSError:
                pass

    root_data = {
        "lastUserSeq": int(db.get("lastUserSeq") or 0),
        "users": [],
        "orders": db.get("orders", []),
        "sessions": db.get("sessions", {}),
    }
    tmp = DATA_FILE.with_suffix(".tmp")
    tmp.write_text(json.dumps(root_data, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(tmp, DATA_FILE)

# ---------- Mã đơn, hàng đợi ETA & giới hạn đơn theo ngày ----------

def new_order_code(db: dict) -> str:
    """Mã đơn dạng #DDMMYY-XXXXX (vd #031126-00001). Số thứ tự tăng dần và bắt đầu lại từ 00001 mỗi ngày."""
    prefix = datetime.now(VN_TZ).strftime("%d%m%y")
    seqs = [int(o["code"].split("-")[1]) for o in db["orders"] if o["code"].startswith(f"#{prefix}-")]
    return f"#{prefix}-{max(seqs, default=0) + 1:05d}"

def order_minutes(o: dict) -> int:
    """Ước tính số phút xử lý 1 đơn = thời gian chuẩn bị + số bản in."""
    if o.get("kind") == "custom":
        copies = o.get("qty", 1) * len(o.get("files", []))
    else:
        copies = sum(i["qty"] for i in o.get("items", []))
    return ETA_BASE_MIN + ETA_PER_COPY_MIN * max(copies, 1)

def queue_map(db: dict) -> dict:
    """Với mỗi đơn đang chờ: có bao nhiêu đơn đứng trước và dự kiến xong lúc nào (tính cộng dồn từ bây giờ)."""
    t, result = datetime.now(timezone.utc), {}
    for ahead, o in enumerate(x for x in db["orders"] if x["status"] == PENDING):
        t += timedelta(minutes=order_minutes(o))
        result[o["code"]] = {"ahead": ahead, "etaAt": t.isoformat(timespec="seconds")}
    return result

def annotate(orders: list, qmap: dict) -> list:
    return [{**o, "queue": qmap.get(o["code"])} for o in orders]

def get_print_day(dt_vn: datetime | None = None) -> tuple[str, bool]:
    """Trả về (ngày_tạo_YYYY-MM-DD, là_đơn_ngày_mai). Sau 21:30 đánh dấu đơn cho ngày mai."""
    dt_vn = dt_vn or datetime.now(VN_TZ)
    for_tomorrow = (dt_vn.hour, dt_vn.minute) >= (21, 30)
    return dt_vn.date().isoformat(), for_tomorrow

def order_print_day(o: dict) -> str:
    """Lấy ngày của đơn theo giờ Việt Nam."""
    try:
        dt = datetime.fromisoformat(o["createdAt"]).astimezone(VN_TZ)
        return dt.date().isoformat()
    except Exception:
        return o.get("printDay") or datetime.now(VN_TZ).date().isoformat()

def check_order_quota(db: dict, username: str, kind: str) -> tuple[str, bool]:
    """Kiểm tra giới hạn đơn/ngày: tối đa 1 đơn tài liệu có sẵn (general) và 2 đơn in riêng (custom).



    Nếu đã có đơn hoàn thành (status == done) trong ngày thì được làm thêm 1 đơn nữa."""
    print_day, for_tomorrow = get_print_day()
    day_orders = [
        o for o in db["orders"]
        if o.get("username") == username and o.get("kind") == kind and order_print_day(o) == print_day
    ]
    pending_orders = [o for o in day_orders if o.get("status") != DONE]
    done_orders = [o for o in day_orders if o.get("status") == DONE]

    base_limit = 1 if kind == "general" else 2
    bonus = 1 if len(done_orders) > 0 else 0
    max_allowed = base_limit + bonus

    if len(day_orders) >= max_allowed:
        if pending_orders:
            latest_pending = pending_orders[-1]
            kind_label = "tài liệu có sẵn (1 đơn/ngày)" if kind == "general" else "tài liệu in riêng (2 đơn/ngày)"
            raise HTTPException(
                status_code=409,
                detail={
                    "code": "LIMIT_EDIT",
                    "kind": kind,
                    "orderCode": latest_pending["code"],
                    "pendingCodes": [o["code"] for o in pending_orders],
                    "message": f"Bạn đã đạt giới hạn tạo đơn {kind_label}. Vui lòng chỉnh sửa lại trong đơn vừa tạo ({latest_pending['code']})!",
                },
            )
        raise HTTPException(
            status_code=409,
            detail={
                "code": "LIMIT_MAX",
                "kind": kind,
                "message": "Bạn đã sử dụng hết lượt tạo đơn trong ngày (bao gồm cả 1 lượt thêm sau khi đơn đã in).",
            },
        )
    return print_day, for_tomorrow

# ---------- Mật khẩu & phiên đăng nhập ----------

def hash_secret(secret: str, salt: str | None = None) -> dict:
    salt = salt or secrets.token_hex(16)
    digest = hashlib.pbkdf2_hmac("sha256", secret.encode(), bytes.fromhex(salt), 200_000)
    return {"salt": salt, "hash": digest.hex()}

def check_secret(secret: str, record: dict) -> bool:
    return secrets.compare_digest(hash_secret(secret, record["salt"])["hash"], record["hash"])

def same_code(given: str, expected: str) -> bool:
    return secrets.compare_digest(given.encode(), expected.encode())

def _token_key(token: str) -> str:
    return hashlib.sha256(token.encode()).hexdigest()

def start_session(db: dict, username: str) -> str:
    token = secrets.token_urlsafe(32)
    db["sessions"][_token_key(token)] = username
    return token

def drop_sessions(db: dict, username: str) -> None:
    db["sessions"] = {k: v for k, v in db["sessions"].items() if v != username}

def user_from_token(db: dict, token: str) -> dict | None:
    name = db["sessions"].get(_token_key(token)) if token else None
    return next((u for u in db["users"] if u["username"] == name), None) if name else None

def require_user(db: dict, token: str) -> dict:
    user = user_from_token(db, token)
    if not user:
        raise HTTPException(status_code=401, detail="Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.")
    return user

def find_user(db: dict, identity: str) -> dict:
    key = identity.casefold()
    user = next(
        (
            u for u in db["users"]
            if u["username"].casefold() == key
            or (u.get("uid") or "").casefold() == key
            or (u.get("id") or "").casefold() == key
        ),
        None,
    )
    if not user:
        raise HTTPException(status_code=404, detail="Không tìm thấy tài khoản.")
    return user

def calc_user_spent(db: dict | None, username: str) -> int:
    """Tổng tiền các đơn đã hoàn thành ("Đã quyên góp")."""
    if not db or not username:
        return 0
    return sum(int(o.get("total") or 0) for o in db.get("orders", []) if o.get("username") == username and o.get("status") == DONE)

def public_user(user: dict, db: dict | None = None) -> dict:
    _normalize_user(user)
    spent = calc_user_spent(db, user["username"])
    uid = user.get("account_id") or user.get("uid") or user.get("id") or ""
    return {
        "account_id": uid,
        "id": uid,
        "uid": uid,
        "username": user["username"],
        "fullname": user["fullname"],
        "role": user.get("role") or ("Quản trị viên" if user.get("isAdmin") else "Học sinh"),
        "class": user["class"],
        "email": user.get("email", ""),
        "phone": user.get("phone", ""),
        "phoneVerified": bool(user.get("phoneVerified", False)),
        "avatar": user.get("avatar", 0),
        "avatar_path": "./avatar.png",
        "avatarUrl": user.get("avatarUrl") or f"/user/{uid}/avatar",
        "dashboardUrl": f"/user/{uid}/dashboard",
        "voucher": user.get("voucher", 0),
        "spent": spent,
        "totalDonated": spent,
    }

def me_payload(db: dict, u: dict) -> dict:
    mine = [o for o in db["orders"] if o.get("username") == u["username"]]
    done = [o for o in mine if o.get("status") == DONE]
    spent = sum(int(o.get("total") or 0) for o in done)
    return {
        **public_user(u, db),
        "createdAt": u.get("createdAt"),
        "mustChangePassword": u.get("mustChangePassword", False),
        "spent": spent,
        "totalDonated": spent,
        "ordersDone": len(done),
        "ordersPending": len(mine) - len(done),
        "config": u.get("config", {}),
    }

def push_log(user: dict, key: str, entry) -> None:
    user[key] = (user[key] + [entry])[-MAX_LOG:]

# ---------- Giới hạn thử sai (chống dò mật khẩu khi public qua Internet) ----------
_fails: dict[str, list[float]] = {}
RATE_WINDOW = 300  # giây
RATE_LIMITS = (8, 40)  # tối đa 8 lần sai/IP và 40 lần sai tổng cộng mỗi 5 phút

def _rate_keys(request: Request, bucket: str) -> list[tuple[str, int]]:
    forwarded = request.headers.get("x-forwarded-for", "")
    ip = forwarded.split(",")[-1].strip() or (request.client.host if request.client else "?")
    return [(f"{bucket}:{ip}", RATE_LIMITS[0]), (f"{bucket}:all", RATE_LIMITS[1])]

def check_rate(request: Request, bucket: str) -> None:
    now = time.time()
    for key, limit in _rate_keys(request, bucket):
        recent = [t for t in _fails.get(key, []) if now - t < RATE_WINDOW]
        _fails[key] = recent
        if len(recent) >= limit:
            raise HTTPException(status_code=429, detail="Thử sai quá nhiều lần. Vui lòng đợi vài phút.")

def record_fail(request: Request, bucket: str) -> None:
    for key, _ in _rate_keys(request, bucket):
        _fails.setdefault(key, []).append(time.time())
# Chống spam đặt in: tối đa 4 đơn / IP / 10 phút
ORDER_RATE_WINDOW = 600
ORDER_RATE_LIMIT = 4
_order_rate_hits: dict[str, list[float]] = {}
_order_rate_lock = threading.Lock()

def _client_ip(request: Request) -> str:
    forwarded = request.headers.get("x-forwarded-for", "")
    if forwarded:
        ip = forwarded.split(",")[-1].strip()
        if ip:
            return ip
    return request.client.host if request.client else "?"

def check_order_rate(request: Request) -> None:
    ip = _client_ip(request)
    now = time.time()
    with _order_rate_lock:
        recent = [t for t in _order_rate_hits.get(ip, []) if now - t < ORDER_RATE_WINDOW]
        if len(recent) >= ORDER_RATE_LIMIT:
            _order_rate_hits[ip] = recent
            raise HTTPException(
                status_code=429,
                detail="Bạn đã gửi quá nhiều đơn in trong 10 phút. Vui lòng đợi một lát rồi thử lại.",
            )
        recent.append(now)
        _order_rate_hits[ip] = recent

def _resolve_upload_path(folder: Path, fmeta: dict, idx: int) -> Path:
    stored = (fmeta.get("stored") or "").strip()
    if stored:
        cand = folder / Path(stored).name
        if cand.is_file():
            return cand
    ext = Path(fmeta.get("name", "")).suffix.lower()
    return folder / f"{idx}{ext}"

def require_admin(code: str, request: Request, x_auth_token: str = "") -> None:
    if x_auth_token:
        try:
            db = load_db()
            u = user_from_token(db, x_auth_token)
            if u and (u.get("isAdmin") or (u.get("role") or "").lower() == "admin"):
                return
        except Exception:
            pass
    check_rate(request, "admin")
    if not code or not same_code(code, ADMIN_CODE):
        record_fail(request, "admin")
        raise HTTPException(status_code=403, detail="Chỉ tài khoản có quyền Admin mới được phép truy cập.")

# ---------- Báo thời gian thực qua WebSocket /ws của server.py ----------

async def notify(app) -> None:
    """Báo cho mọi trang đang mở rằng đơn in vừa thay đổi (trang tự tải lại danh sách)."""
    clients = getattr(app.state, "clients", set())
    for client in tuple(clients):
        try:
            await client.send_json({"type": "orders"})
        except Exception:
            clients.discard(client)

# ---------- Schema ----------

class Strict(BaseModel):
    model_config = ConfigDict(str_strip_whitespace=True)

class Verify(Strict):
    scope: str = Field(pattern=r"^(admin|dev)$")
    code: str = Field(min_length=1, max_length=64)

class Register(Strict):
    username: str = Field(default="", max_length=30)
    fullname: str = Field(min_length=1, max_length=60)
    grade: int = Field(default=9, ge=1, le=12)
    class_no: int = Field(default=1, ge=1, le=50)
    email: str = Field(default="", max_length=100)
    phone: str | None = Field(default="", max_length=20)
    password: str = Field(min_length=6, max_length=100)
    passcode: str = Field(default="", pattern=r"^(\d{4,8})?$")
    otp_code: str = Field(default="", max_length=10)
    verification_token: str = Field(default="", max_length=128)


class OtpGenerateIn(Strict):
    phone: str = Field(min_length=9, max_length=20)
    email: str = Field(default="", max_length=100)


class OtpVerifyIn(Strict):
    phone: str = Field(min_length=9, max_length=20)
    code: str = Field(min_length=4, max_length=10)

class Login(Strict):
    identity: str = Field(min_length=1, max_length=100)
    secret: str = Field(min_length=1, max_length=100)

class ChangePassword(Strict):
    password: str = Field(min_length=6, max_length=100)
    passcode: str = Field(default="", pattern=r"^(\d{4,8})?$")

class DownloadLog(Strict):
    name: str = Field(min_length=1, max_length=200)
    path: str = Field(default="", max_length=500)

class ProfileIn(Strict):
    username: str | None = Field(default=None, min_length=3, max_length=30, pattern=r"^[A-Za-z0-9_\.\-À-ỹ\s]+$")
    fullname: str | None = Field(default=None, min_length=1, max_length=60)
    cls: str | None = Field(default=None, min_length=1, max_length=20)
    grade: int | None = Field(default=None, ge=1, le=12)
    class_no: int | None = Field(default=None, ge=1, le=20)
    email: str | None = Field(default=None, pattern=r"^\S+@\S+\.\S+$", max_length=100)
    phone: str | None = Field(default=None, pattern=r"^[0-9+\s]{8,15}$|^$")
    avatar: int | None = Field(default=None, ge=0, le=5)
    password: str = Field(default="", max_length=100)
    passcode: str = Field(default="", pattern=r"^(\d{4,8})?$")

class NavStateIn(Strict):
    state: str = Field(pattern=r"^(collapse|expand)$")

class BatchIn(Strict):
    codes: list[str] = Field(default_factory=list, max_length=500)

class StatusIn(Strict):
    codes: list[str] = Field(max_length=100)

class RoleIn(Strict):
    role: str = Field(default="admin", max_length=50)
    isAdmin: bool | None = None

class VoucherIn(Strict):
    amount: int = Field(ge=1, le=100000)

class Item(Strict):
    subject: str
    qty: int = Field(ge=1, le=99)
    type: str = Field(pattern=r"^(NB|CS)$")

class OrderIn(Strict):
    name: str = Field(min_length=1, max_length=60)
    cls: str = Field(min_length=1, max_length=20)
    phone: str | None = Field(default="", max_length=20)
    note: str = Field(default="", max_length=500)
    phao: bool = False
    items: list[Item] = Field(default_factory=list, max_length=20)
    libFiles: list[str] = Field(default_factory=list, max_length=50)
    libPaths: list[str] = Field(default_factory=list, max_length=50)
    pickupTime: str = Field(default="", max_length=100)

# ---------- Xác thực mã admin / dev ----------

@router.post("/api/verify")

def verify(body: Verify, request: Request):
    check_rate(request, "admin")
    expected = ADMIN_CODE if body.scope == "admin" else DEV_CODE
    if not same_code(body.code, expected):
        record_fail(request, "admin")
        raise HTTPException(status_code=401, detail="Mã không đúng.")
    return {"ok": True}

# ---------- Xác thực OTP qua Zalo PC ----------

def normalize_vn_phone(raw: str) -> str:
    """Chuẩn hóa và kiểm tra định dạng số điện thoại Việt Nam (03, 05, 07, 08, 09)."""
    cleaned = re.sub(r"[\s.\-()]+", "", (raw or "").strip())
    if cleaned.startswith("+84") and len(cleaned) >= 12:
        cleaned = "0" + cleaned[3:]
    elif cleaned.startswith("84") and len(cleaned) >= 11 and cleaned[2] in "35789":
        cleaned = "0" + cleaned[2:]
    if not VN_PHONE_RE.fullmatch(cleaned):
        raise HTTPException(
            status_code=422,
            detail="Số điện thoại không đúng định dạng Việt Nam (10 chữ số, bắt đầu bằng 03, 05, 07, 08 hoặc 09).",
        )
    return cleaned


def _find_otp_python() -> str:
    """Tìm trình thông dịch Python 3.15 có cài sẵn pywinauto/pyautogui/pyperclip."""
    candidates = [
        os.environ.get("ZALO_OTP_PYTHON", ""),
        r"C:\Users\Admin\AppData\Local\Programs\Python\Python315\python.exe",
        r"C:\Python315\python.exe",
        shutil.which("python3.15") or "",
        shutil.which("python") or "",
        sys.executable,
    ]
    for cand in candidates:
        if cand and Path(cand).is_file():
            return cand
    return sys.executable


def _send_zalo_otp_subprocess(phone: str, otp_code: str) -> tuple[bool, str]:
    """Gọi send_zalo_otp.py bằng Python 3.15 để tự động gửi mã OTP qua Zalo PC.
    
    Sử dụng _zalo_gui_lock để xếp hàng tuần tự (Queue/Lock), chống xung đột
    khi nhiều người cùng bấm Generate Code cùng lúc.
    """
    if not SEND_ZALO_OTP_SCRIPT.is_file():
        return False, "Không tìm thấy script send_zalo_otp.py."
    py_exe = _find_otp_python()
    acquired = _zalo_gui_lock.acquire(timeout=35)
    if not acquired:
        return False, "Hệ thống đang bận gửi tin nhắn Zalo cho người khác. Vui lòng thử lại sau giây lát."
    try:
        proc = subprocess.run(
            [py_exe, str(SEND_ZALO_OTP_SCRIPT), phone, otp_code],
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=25,
        )
        output = (proc.stdout or proc.stderr or "").strip()
        if proc.returncode != 0:
            return False, output or f"send_zalo_otp.py thoát với mã {proc.returncode}."
        return True, output
    except subprocess.TimeoutExpired:
        return False, "Quá thời gian chờ Zalo PC phản hồi."
    except Exception as exc:
        return False, str(exc)
    finally:
        _zalo_gui_lock.release()


def _load_otp_store() -> dict:
    ensure_data_dirs()
    try:
        data = json.loads(OTP_STORE_FILE.read_text(encoding="utf-8"))
        if not isinstance(data, dict):
            data = {}
    except (FileNotFoundError, json.JSONDecodeError, OSError):
        data = {}
    now = time.time()
    return {
        k: v
        for k, v in data.items()
        if isinstance(v, dict)
        and max(float(v.get("expires_at") or 0), float(v.get("verified_expires_at") or 0)) > now
    }


def _save_otp_store(store: dict) -> None:
    ensure_data_dirs()
    tmp = OTP_STORE_FILE.with_suffix(".tmp")
    tmp.write_text(json.dumps(store, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(tmp, OTP_STORE_FILE)


def _verify_or_consume_registration_otp(phone: str, otp_code: str, verification_token: str) -> None:
    """Kiểm tra mã OTP hoặc verificationToken trước khi hoàn tất đăng ký và xóa sau khi dùng."""
    code_clean = (otp_code or "").strip()
    token_clean = (verification_token or "").strip()
    now = time.time()

    with _otp_lock:
        store = _load_otp_store()
        rec = store.get(phone)
        if not rec:
            raise HTTPException(
                status_code=400,
                detail="Chưa tạo mã OTP hoặc mã đã hết hạn. Vui lòng bấm Generate Code để nhận mã qua Zalo.",
            )

        verified_ok = (
            bool(token_clean)
            and bool(rec.get("verified"))
            and bool(rec.get("verification_token"))
            and now <= float(rec.get("verified_expires_at") or 0)
            and secrets.compare_digest(token_clean, rec["verification_token"])
        )

        if not verified_ok:
            if not code_clean:
                raise HTTPException(
                    status_code=400,
                    detail="Vui lòng nhập mã OTP 6 chữ số đã gửi qua Zalo để xác minh.",
                )
            if now > float(rec.get("expires_at") or 0):
                store.pop(phone, None)
                _save_otp_store(store)
                raise HTTPException(status_code=400, detail="Mã OTP đã hết hạn. Vui lòng bấm Generate Code lại.")
            if int(rec.get("attempts") or 0) >= OTP_MAX_ATTEMPTS:
                raise HTTPException(
                    status_code=429,
                    detail="Bạn đã nhập sai mã OTP quá số lần quy định. Vui lòng tạo mã mới.",
                )
            otp_hash = rec.get("otp_hash")
            if not isinstance(otp_hash, dict) or not check_secret(code_clean, otp_hash):
                rec["attempts"] = int(rec.get("attempts") or 0) + 1
                store[phone] = rec
                _save_otp_store(store)
                raise HTTPException(status_code=400, detail="Mã OTP không chính xác. Vui lòng kiểm tra lại.")

        store.pop(phone, None)
        _save_otp_store(store)


@router.post("/api/otp/generate")
def generate_zalo_otp(body: OtpGenerateIn, request: Request):
    check_rate(request, "otp_gen")
    norm_phone = normalize_vn_phone(body.phone)
    otp_code = f"{secrets.randbelow(1000000):06d}"

    with _otp_lock:
        store = _load_otp_store()
        prev = store.get(norm_phone)
        if prev and time.time() - float(prev.get("created_at") or 0) < 5:
            raise HTTPException(status_code=429, detail="Vui lòng đợi vài giây trước khi gửi lại mã OTP.")

    ok, detail_msg = _send_zalo_otp_subprocess(norm_phone, otp_code)
    if not ok:
        raise HTTPException(
            status_code=503,
            detail=f"Không thể gửi mã OTP qua Zalo PC ({detail_msg}). Hãy mở và đăng nhập Zalo PC rồi thử lại.",
        )

    now = time.time()
    with _otp_lock:
        store = _load_otp_store()
        store[norm_phone] = {
            "phone": norm_phone,
            "email": body.email or "",
            "otp_hash": hash_secret(otp_code),
            "created_at": now,
            "expires_at": now + OTP_TTL_SECONDS,
            "attempts": 0,
            "verified": False,
            "verification_token": None,
            "verified_expires_at": 0,
        }
        _save_otp_store(store)

    return {
        "ok": True,
        "phone": norm_phone,
        "expiresIn": OTP_TTL_SECONDS,
        "message": f"Đã gửi mã OTP 6 chữ số qua Zalo tới số {norm_phone}.",
    }


@router.post("/api/otp/verify")
def verify_zalo_otp(body: OtpVerifyIn, request: Request):
    check_rate(request, "otp_verify")
    norm_phone = normalize_vn_phone(body.phone)
    code_clean = body.code.strip()
    now = time.time()

    with _otp_lock:
        store = _load_otp_store()
        rec = store.get(norm_phone)
        if not rec:
            raise HTTPException(
                status_code=400,
                detail="Chưa tạo mã OTP hoặc mã đã hết hạn. Vui lòng bấm Generate Code lại.",
            )
        if now > float(rec.get("expires_at") or 0):
            store.pop(norm_phone, None)
            _save_otp_store(store)
            raise HTTPException(status_code=400, detail="Mã OTP đã hết hạn. Vui lòng bấm Generate Code lại.")
        if int(rec.get("attempts") or 0) >= OTP_MAX_ATTEMPTS:
            raise HTTPException(
                status_code=429,
                detail="Bạn đã nhập sai OTP quá nhiều lần. Vui lòng bấm Generate Code để lấy mã mới.",
            )

        otp_hash = rec.get("otp_hash")
        if not isinstance(otp_hash, dict) or not check_secret(code_clean, otp_hash):
            rec["attempts"] = int(rec.get("attempts") or 0) + 1
            store[norm_phone] = rec
            _save_otp_store(store)
            record_fail(request, "otp_verify")
            raise HTTPException(status_code=400, detail="Mã OTP không chính xác. Vui lòng kiểm tra lại.")

        v_token = secrets.token_urlsafe(32)
        rec["verified"] = True
        rec["verification_token"] = v_token
        rec["verified_expires_at"] = now + OTP_VERIFIED_TTL_SECONDS
        store[norm_phone] = rec
        _save_otp_store(store)

    return {
        "ok": True,
        "verified": True,
        "phone": norm_phone,
        "verificationToken": v_token,
        "message": "Xác minh OTP Zalo thành công!",
    }


# ---------- Tài khoản người dùng ----------

@router.post("/api/register", status_code=201)

def register(body: Register):
    raw_phone = (body.phone or "").strip()
    if raw_phone:
        norm_phone = normalize_vn_phone(raw_phone)
        _verify_or_consume_registration_otp(norm_phone, body.otp_code, body.verification_token)
        phone_verified = True
        verified_at = now_iso()
    else:
        norm_phone = ""
        phone_verified = False
        verified_at = None
    with _lock:
        db = load_db()
        if not body.username:
            if body.email and "@" in body.email:
                base_user = re.sub(r"[^A-Za-z0-9_]", "", body.email.split("@")[0])[:20]
            else:
                raw_ascii = _vietnamese_to_ascii(body.fullname)
                clean_name = re.sub(r"[^a-zA-Z0-9_]", "", raw_ascii).lower()[:18]
                base_user = clean_name or "user"
            if len(base_user) < 3:
                base_user = f"user_{base_user}"[:20]
            test_name = base_user
            counter = 1
            while any(u["username"].casefold() == test_name.casefold() for u in db["users"]):
                test_name = f"{base_user}{counter}"[:30]
                counter += 1
            body.username = test_name

        body.passcode = (body.passcode or "").strip()

        for u in db["users"]:
            if u["username"].casefold() == body.username.casefold():
                raise HTTPException(status_code=409, detail="Tên tài khoản đã tồn tại.")
            if body.email and (u.get("email") or "").casefold() == body.email.casefold():
                raise HTTPException(status_code=409, detail="Email đã tồn tại.")
        uid = next_user_uid(db)
        created_at = now_iso()
        user = {
            "account_id": uid,
            "id": uid, "uid": uid,
            "username": body.username, "fullname": body.fullname,
            "role": "Học sinh",
            "class": f"{body.grade}/{body.class_no}",
            "grade": body.grade, "class_no": body.class_no,
            "email": body.email, "phone": norm_phone,
            "phoneVerified": phone_verified, "verifiedAt": verified_at,
            "createdAt": created_at,
            "password": hash_secret(body.password), "passcode": hash_secret(body.passcode) if body.passcode else "",
            "voucher": 0, "mustChangePassword": False, "loginHistory": [created_at], "downloadHistory": [],
            "avatar": 0, "avatarFile": "avatar.png", "avatar_path": "./avatar.png",
            "avatarUrl": f"/user/{uid}/avatar", "dashboardUrl": f"/user/{uid}/dashboard",
            "config": {},
        }
        db["users"].append(user)
        token = start_session(db, user["username"])
        save_db(db)
        init_user_workspace(user, db)
    return {**me_payload(db, user), "token": token, "mustChangePassword": False}

@router.post("/api/login")

def login(body: Login, request: Request):
    check_rate(request, "login")
    key = body.identity.casefold()
    with _lock:
        db = load_db()
        for u in db["users"]:
            if key in (u["username"].casefold(), u["email"].casefold(), (u.get("uid") or "").casefold()):
                if check_secret(body.secret, u["password"]) or (u.get("passcode") and check_secret(body.secret, u["passcode"])):
                    push_log(u, "loginHistory", now_iso())
                    token = start_session(db, u["username"])
                    save_db(db)
                    return {**me_payload(db, u), "token": token, "mustChangePassword": u["mustChangePassword"]}
                break
    record_fail(request, "login")
    raise HTTPException(status_code=401, detail="Sai tài khoản hoặc mật khẩu.")

@router.post("/api/logout")

def logout(x_auth_token: str = Header(default="")):
    with _lock:
        db = load_db()
        if db["sessions"].pop(_token_key(x_auth_token), None) is not None:
            save_db(db)
    return {"ok": True}

@router.get("/api/me")

def me(x_auth_token: str = Header(default="")):
    db = load_db()
    return me_payload(db, require_user(db, x_auth_token))

def _apply_profile_update(body: ProfileIn, x_auth_token: str) -> dict:
    """Cập nhật thông tin cá nhân trực tiếp vào file JSON tương ứng (Data/Datausers/Uxxxx.json)."""
    with _lock:
        db = load_db()
        u = require_user(db, x_auth_token)
        old_username = u["username"]
        need_full_save = False

        if body.username is not None and body.username != old_username:
            for other in db["users"]:
                if other is not u and other["username"].casefold() == body.username.casefold():
                    raise HTTPException(status_code=409, detail="Tên tài khoản đã tồn tại.")
            u["username"] = body.username
            for tok, uname in list(db["sessions"].items()):
                if uname == old_username:
                    db["sessions"][tok] = body.username
            for o in db["orders"]:
                if o.get("username") == old_username:
                    o["username"] = body.username
            need_full_save = True

        if body.email is not None and body.email.casefold() != (u.get("email") or "").casefold():
            if any(o is not u and (o.get("email") or "").casefold() == body.email.casefold() for o in db["users"]):
                raise HTTPException(status_code=409, detail="Email này đã được dùng bởi tài khoản khác.")
            u["email"] = body.email

        u.pop("nickname", None)

        if body.fullname is not None:
            u["fullname"] = body.fullname

        if body.cls is not None:
            u["class"] = body.cls
        elif body.grade is not None and body.class_no is not None:
            u["class"] = f"{body.grade}/{body.class_no}"

        if body.phone is not None:
            u["phone"] = body.phone

        if body.avatar is not None:
            u["avatar"] = body.avatar

        if body.password:
            if len(body.password) < 6:
                raise HTTPException(status_code=400, detail="Mật khẩu mới phải có tối thiểu 6 ký tự.")
            u["password"] = hash_secret(body.password)
            u["mustChangePassword"] = False

        if body.passcode:
            u["passcode"] = hash_secret(body.passcode)

        u["updatedAt"] = now_iso()
        if need_full_save:
            save_db(db)
        else:
            save_user_file(u)
        return me_payload(db, u)

@router.post("/api/me/profile")

def update_profile_post(body: ProfileIn, x_auth_token: str = Header(default="")):
    return _apply_profile_update(body, x_auth_token)

@router.put("/api/me/profile")

def update_profile_put(body: ProfileIn, x_auth_token: str = Header(default="")):
    return _apply_profile_update(body, x_auth_token)

@router.post("/api/me/nav-state")
@router.put("/api/me/nav-state")
def update_nav_state(body: NavStateIn, x_auth_token: str = Header(default="")):
    """Lưu trạng thái thu gọn/mở rộng của thanh điều hướng trái vào file JSON người dùng."""
    with _lock:
        db = load_db()
        u = require_user(db, x_auth_token)
        cfg = u.get("config")
        if not isinstance(cfg, dict):
            cfg = {}
            u["config"] = cfg
        cfg["nav_state"] = body.state
        u["updatedAt"] = now_iso()
        save_user_file(u, db)
        return {"ok": True, "nav_state": body.state, "config": cfg}

@router.delete("/api/me")
def delete_my_account(x_auth_token: str = Header(default="")):
    """Người dùng tự xóa vĩnh viễn tài khoản của chính mình."""
    with _lock:
        db = load_db()
        u = require_user(db, x_auth_token)
        db["users"] = [x for x in db["users"] if x is not u]
        drop_sessions(db, u["username"])
        delete_user_files(u)
        save_db(db)
    return {"ok": True}

@router.post("/api/me/password")

def change_password(body: ChangePassword, x_auth_token: str = Header(default="")):
    """Đổi mật khẩu (bắt buộc sau khi admin reset). Passcode mới là tùy chọn."""
    with _lock:
        db = load_db()
        u = require_user(db, x_auth_token)
        u["password"] = hash_secret(body.password)
        if body.passcode:
            u["passcode"] = hash_secret(body.passcode)
        u["mustChangePassword"] = False
        save_user_file(u)
    return {"ok": True}

# ---------- Upload & Quản lý Avatar trong Workspace riêng Data/Datausers/{account_id}/avatar.png ----------

async def _handle_avatar_upload(file: UploadFile, x_auth_token: str) -> dict:
    """Nhận file ảnh đại diện và lưu trực tiếp vào thư mục riêng của user (Datausers/{account_id}/avatar.png)."""
    ensure_data_dirs()
    original = re.split(r"[\\/]", file.filename or "")[-1][:150] or "avatar.png"
    ext = Path(original).suffix.lower()
    if not ext and file.content_type and file.content_type.startswith("image/"):
        ctype_ext = "." + file.content_type.split("/")[-1].lower().replace("jpeg", "jpg")
        if ctype_ext in ALLOWED_AVA_EXT:
            ext = ctype_ext
    if ext not in ALLOWED_AVA_EXT:
        raise HTTPException(status_code=400, detail="Chỉ chấp nhận ảnh định dạng PNG, JPG, JPEG, WEBP hoặc GIF.")

    data = await file.read(MAX_AVA_BYTES + 1)
    if not data:
        raise HTTPException(status_code=400, detail="Tệp ảnh trống.")
    if len(data) > MAX_AVA_BYTES:
        raise HTTPException(status_code=413, detail="Ảnh đại diện vượt quá giới hạn 5 MB.")

    with _lock:
        db = load_db()
        u = require_user(db, x_auth_token)
        uid = u.get("account_id") or u.get("uid") or u.get("id")
        if not uid:
            uid = next_user_uid(db)
            u["uid"] = uid
            u["id"] = uid
            u["account_id"] = uid

        user_dir = USERS_DIR / uid
        user_dir.mkdir(parents=True, exist_ok=True)
        ava_target = user_dir / "avatar.png"

        # Chuẩn hóa ảnh sang PNG bằng Pillow
        try:
            from PIL import Image
            img = Image.open(io.BytesIO(data))
            if img.mode not in ("RGB", "RGBA"):
                img = img.convert("RGBA")
            tmp = user_dir / "avatar.png.tmp"
            img.save(tmp, format="PNG")
            os.replace(tmp, ava_target)
        except Exception:
            tmp = user_dir / "avatar.png.tmp"
            tmp.write_bytes(data)
            os.replace(tmp, ava_target)

        # Lưu bản sao tương thích sang AVA_DIR
        legacy_ava = AVA_DIR / f"{uid}.png"
        try:
            shutil.copyfile(ava_target, legacy_ava)
        except OSError:
            pass

        u["avatarFile"] = "avatar.png"
        u["avatar_path"] = "./avatar.png"
        u["avatarUrl"] = f"/user/{uid}/avatar?v={int(time.time())}"
        u["updatedAt"] = now_iso()
        save_user_file(u, db)
        return {
            "ok": True,
            "avatarUrl": u["avatarUrl"],
            "avatarFile": "avatar.png",
            "avatar_path": "./avatar.png",
            "user": me_payload(db, u),
        }

@router.post("/api/me/avatar")

async def upload_avatar_post(file: UploadFile = File(...), x_auth_token: str = Header(default="")):
    return await _handle_avatar_upload(file, x_auth_token)

@router.put("/api/me/avatar")

async def upload_avatar_put(file: UploadFile = File(...), x_auth_token: str = Header(default="")):
    return await _handle_avatar_upload(file, x_auth_token)

@router.delete("/api/me/avatar")

def delete_avatar(x_auth_token: str = Header(default="")):
    """Khôi phục avatar mặc định từ default_avatar.png vào thư mục cá nhân của user."""
    ensure_data_dirs()
    with _lock:
        db = load_db()
        u = require_user(db, x_auth_token)
        uid = u.get("account_id") or u.get("uid") or u.get("id")
        if uid:
            user_dir = USERS_DIR / uid
            ava_target = user_dir / "avatar.png"
            if DEFAULT_AVATAR.is_file():
                try:
                    shutil.copyfile(DEFAULT_AVATAR, ava_target)
                except OSError:
                    pass
            for old_ava in AVA_DIR.glob(f"{uid}*"):
                if old_ava.is_file():
                    try:
                        old_ava.unlink()
                    except OSError:
                        pass
        u["avatarFile"] = "avatar.png"
        u["avatar_path"] = "./avatar.png"
        u["avatarUrl"] = f"/user/{uid}/avatar?v={int(time.time())}"
        u["updatedAt"] = now_iso()
        save_user_file(u, db)
        return {"ok": True, "user": me_payload(db, u)}

@router.get("/api/ava/{ident}")

def get_avatar(ident: str):
    """Phục vụ file ảnh đại diện từ workspace riêng hoặc AVA_DIR theo mã Uxxxx hoặc username."""
    ensure_data_dirs()
    clean = re.sub(r"[^A-Za-z0-9_\.\-À-ỹ\s]", "", ident).strip()
    if not clean:
        raise HTTPException(status_code=404, detail="Không tìm thấy ảnh đại diện.")

    # 1. Tra cứu theo mã UID/Account ID trong workspace
    if re.fullmatch(UID_RE, clean.upper()):
        uid = clean.upper()
        user_ava = USERS_DIR / uid / "avatar.png"
        if user_ava.is_file():
            return FileResponse(user_ava, media_type="image/png", headers={"Cache-Control": "no-cache"})
        for ext in (".png", ".jpg", ".jpeg", ".webp", ".gif"):
            cand = AVA_DIR / f"{uid}{ext}"
            if cand.is_file():
                return FileResponse(cand, headers={"Cache-Control": "no-cache"})

    # 2. Tra cứu theo username
    db = load_db()
    u = next(
        (x for x in db["users"] if x["username"].casefold() == clean.casefold() or (x.get("uid") or "").casefold() == clean.casefold()),
        None,
    )
    if u:
        uid = u.get("account_id") or u.get("uid") or u.get("id")
        if uid:
            user_ava = USERS_DIR / uid / "avatar.png"
            if user_ava.is_file():
                return FileResponse(user_ava, media_type="image/png", headers={"Cache-Control": "no-cache"})
        if u.get("avatarFile"):
            path = AVA_DIR / u["avatarFile"]
            if path.is_file():
                return FileResponse(path, headers={"Cache-Control": "no-cache"})

    if DEFAULT_AVATAR.is_file():
        return FileResponse(DEFAULT_AVATAR, media_type="image/png", headers={"Cache-Control": "no-cache"})
    raise HTTPException(status_code=404, detail="Không tìm thấy ảnh đại diện.")

# ---------- Định tuyến Workspace người dùng (/user/{account_id}/...) ----------

@router.get("/user/{account_id}/avatar")

def get_user_workspace_avatar(account_id: str):
    """Phục vụ file avatar.png trong thư mục của user Data/Datausers/{account_id}/avatar.png."""
    ensure_data_dirs()
    clean = re.sub(r"[^A-Za-z0-9_\-]", "", account_id).strip().upper()
    user_ava = USERS_DIR / clean / "avatar.png"
    if user_ava.is_file():
        return FileResponse(user_ava, media_type="image/png", headers={"Cache-Control": "no-cache"})
    if DEFAULT_AVATAR.is_file():
        return FileResponse(DEFAULT_AVATAR, media_type="image/png", headers={"Cache-Control": "no-cache"})
    raise HTTPException(status_code=404, detail="Không tìm thấy ảnh đại diện.")

@router.get("/user/{account_id}/avatar.png")

def get_user_workspace_avatar_png(account_id: str):
    return get_user_workspace_avatar(account_id)

@router.get("/user/{account_id}/user_data.json")

def get_user_workspace_json_route(account_id: str):
    """Phục vụ file user_data.json trực tiếp từ thư mục riêng của user (loại bỏ mật khẩu/passcode bảo mật)."""
    clean = re.sub(r"[^A-Za-z0-9_\-]", "", account_id).strip().upper()
    target = USERS_DIR / clean / "user_data.json"
    if not target.is_file():
        # Thử tự động khởi tạo nếu user tồn tại trong hệ thống
        db = load_db()
        u = next((x for x in db.get("users", []) if (x.get("account_id") or x.get("uid") or x.get("id")) == clean), None)
        if u:
            init_user_workspace(u, db)
        if not target.is_file():
            raise HTTPException(status_code=404, detail="Workspace không tồn tại.")
    try:
        data = json.loads(target.read_text(encoding="utf-8"))
        data.pop("password", None)
        data.pop("passcode", None)
        return Response(content=json.dumps(data, ensure_ascii=False, indent=2), media_type="application/json", headers={"Cache-Control": "no-cache"})
    except Exception as e:
        raise HTTPException(status_code=500, detail="Không thể đọc user_data.json") from e

@router.get("/user/{account_id}/dashboard")

def get_user_workspace_dashboard(account_id: str):
    """Phục vụ trực tiếp file dashboard.html nằm trong thư mục riêng Data/Datausers/{account_id}/dashboard.html."""
    clean = re.sub(r"[^A-Za-z0-9_\-]", "", account_id).strip().upper()
    target = USERS_DIR / clean / "dashboard.html"
    if not target.is_file():
        db = load_db()
        u = next((x for x in db.get("users", []) if (x.get("account_id") or x.get("uid") or x.get("id")) == clean), None)
        if u:
            init_user_workspace(u, db)
        if not target.is_file():
            raise HTTPException(status_code=404, detail="Dashboard không tồn tại.")
    if DASHBOARD_TEMPLATE.is_file():
        return FileResponse(DASHBOARD_TEMPLATE, media_type="text/html", headers={"Cache-Control": "no-cache"})
    return FileResponse(target, media_type="text/html", headers={"Cache-Control": "no-cache"})

@router.get("/Terms.html")
@router.get("/DieuKhoan.html")
def terms_page_route():
    terms_file = HTML_DIR / "Terms.html"
    if not terms_file.exists():
        raise HTTPException(status_code=404, detail="File Terms.html không tồn tại.")
    return FileResponse(terms_file, media_type="text/html", headers={"Cache-Control": "no-cache"})

@router.get("/user/{account_id}/dashboard.html")

def get_user_workspace_dashboard_html(account_id: str):
    return get_user_workspace_dashboard(account_id)

# ---------- Bảng giá in (Real-time Hot-Reload từ price_config.txt) ----------

@router.get("/api/prices")

def get_prices():
    """Lấy bảng giá in mới nhất được theo dõi theo thời gian thực (Hot-reload từ price_config.txt)."""
    return get_all_prices_payload()

@router.get("/api/price-config")

def get_price_config():
    return get_prices()

# ---------- Đơn in của người dùng ----------

@router.get("/api/me/orders")

def my_orders(x_auth_token: str = Header(default="")):
    db = load_db()
    u = require_user(db, x_auth_token)
    mine = [o for o in reversed(db["orders"]) if o.get("username") == u["username"]]
    return {"orders": annotate(mine, queue_map(db))}

@router.post("/api/log-download")

def log_download(body: DownloadLog, x_auth_token: str = Header(default="")):
    """Ghi lịch sử tải file từ Kho học liệu (chỉ khi đã đăng nhập)."""
    with _lock:
        db = load_db()
        u = user_from_token(db, x_auth_token)
        if u:
            push_log(u, "downloadHistory", {"at": now_iso(), "name": body.name, "path": body.path})
            save_user_file(u)
    return {"ok": True}

class FeedbackIn(Strict):
    message: str = Field(min_length=3, max_length=2000)
    contact: str = Field(default="", max_length=120)
    page: str = Field(default="", max_length=60)

FEEDBACK_FILE = DATA_DIR / "feedback.jsonl"

@router.post("/api/feedback", status_code=201)

def send_feedback(body: FeedbackIn, x_auth_token: str = Header(default="")):
    """Nhận góp ý từ người dùng (khách cũng gửi được), lưu mỗi dòng 1 JSON vào Data/feedback.jsonl."""
    with _lock:
        db = load_db()
        u = user_from_token(db, x_auth_token)
        entry = {
            "at": now_iso(),
            "message": body.message,
            "contact": body.contact,
            "page": body.page,
            "username": u["username"] if u else "",
            "uid": (u.get("uid") or u.get("id") or "") if u else "",
        }
        DATA_DIR.mkdir(parents=True, exist_ok=True)
        with FEEDBACK_FILE.open("a", encoding="utf-8") as f:
            f.write(json.dumps(entry, ensure_ascii=False) + "\n")
    return {"ok": True}

@router.post("/api/orders/status")

def orders_status(body: StatusIn):
    """Khách xem trạng thái đơn của mình."""
    wanted, db = set(body.codes), load_db()
    mine = [o for o in db["orders"] if o["code"] in wanted]
    qmap = queue_map(db)
    return {"statuses": {o["code"]: o["status"] for o in mine}, "queues": {o["code"]: qmap.get(o["code"]) for o in mine}}

@router.post("/api/orders", status_code=201)

def create_order(body: OrderIn, request: Request, bg: BackgroundTasks, x_auth_token: str = Header(default="")):
    check_order_rate(request)
    items = []
    for i in body.items:
        if i.subject not in SUBJECTS:
            raise HTTPException(status_code=400, detail=f"Môn không hợp lệ: {i.subject}")
        price = get_price_for_subject(i.subject, i.type)
        if price <= 0:
            price = PRICES.get(i.type, 1000)
        items.append({"subject": i.subject, "qty": i.qty, "type": i.type, "price": price})
    if not items and not body.libFiles:
        raise HTTPException(status_code=400, detail="Đơn chưa có tài liệu nào.")
    subtotal = sum(i["qty"] * i["price"] for i in items)
    with _lock:
        db = load_db()
        user = user_from_token(db, x_auth_token)
        if not user:
            raise HTTPException(status_code=401, detail="Vui lòng đăng nhập để mở tính năng này.")
        print_day, for_tomorrow = check_order_quota(db, user["username"], "general")
        units = min(user["voucher"], subtotal // VOUCHER_VALUE)
        user["voucher"] -= units
        order = {
            "code": new_order_code(db), "kind": "general", "createdAt": now_iso(), "status": PENDING, "doneAt": None,
            "printDay": print_day, "forTomorrow": for_tomorrow,
            "username": user["username"], "userId": user["uid"],
            "name": body.name, "cls": body.cls, "phone": body.phone.strip(), "note": body.note, "phao": body.phao,
            "items": items, "libFiles": [n[:200] for n in body.libFiles], "libPaths": [p[:500] for p in body.libPaths],
            "pickupTime": body.pickupTime,
            "subtotal": subtotal, "discount": units * VOUCHER_VALUE, "total": subtotal - units * VOUCHER_VALUE,
        }
        db["orders"].append(order)
        save_db(db)
    bg.add_task(notify, request.app)
    return {"order": {**order, "queue": queue_map(db).get(order["code"])}}

@router.post("/api/orders/custom", status_code=201)

async def create_custom_order(
    request: Request,
    bg: BackgroundTasks,
    name: str = Form(..., min_length=1, max_length=60),
    cls: str = Form(..., min_length=1, max_length=20),
    phone: str = Form("", max_length=20),
    qty: int = Form(1, ge=1, le=99),
    note: str = Form("", max_length=500),
    phao: bool = Form(False),
    pickup_time: str = Form("", max_length=100),
    files: list[UploadFile] = File(...),
    x_auth_token: str = Header(default=""),
):
    check_order_rate(request)
    if not 1 <= len(files) <= MAX_FILES:
        raise HTTPException(status_code=400, detail=f"Chọn từ 1 đến {MAX_FILES} tệp.")
    blobs = []
    for f in files:
        original = re.split(r"[\\/]", f.filename or "")[-1][:150] or "tai-lieu"
        ext = Path(original).suffix.lower()
        if ext not in ALLOWED_EXT:
            raise HTTPException(status_code=400, detail=f"Chỉ nhận tệp .pdf hoặc .docx: {original}")
        data = await f.read(MAX_FILE_BYTES + 1)
        if len(data) > MAX_FILE_BYTES:
            raise HTTPException(status_code=413, detail=f"{original} vượt quá 15 MB.")
        blobs.append((original, ext, data))

    with _lock:
        db = load_db()
        user = user_from_token(db, x_auth_token)
        if not user:
            raise HTTPException(status_code=401, detail="Vui lòng đăng nhập để mở tính năng này.")
        print_day, for_tomorrow = check_order_quota(db, user["username"], "custom")
        code = new_order_code(db)
        folder = UPLOAD_DIR / code[1:]
        folder.mkdir(parents=True, exist_ok=True)
        meta = []
        for idx, (original, ext, data) in enumerate(blobs):
            stored = f"{uuid.uuid4().hex}{ext}"
            (folder / stored).write_bytes(data)
            meta.append({"name": original, "stored": stored, "size": len(data)})
        order = {
            "code": code, "kind": "custom", "createdAt": now_iso(), "status": PENDING, "doneAt": None,
            "printDay": print_day, "forTomorrow": for_tomorrow,
            "username": user["username"], "userId": user["uid"],
            "name": name, "cls": cls, "phone": phone.strip(), "note": note, "phao": phao, "qty": qty, "files": meta, "pickupTime": pickup_time,
            "subtotal": None, "discount": 0, "total": None,
        }
        db["orders"].append(order)
        save_db(db)
    bg.add_task(notify, request.app)
    return {"order": {**order, "queue": queue_map(db).get(order["code"])}}

@router.put("/api/me/orders/{code}")

def update_my_general_order(
    code: str,
    body: OrderIn,
    request: Request,
    bg: BackgroundTasks,
    x_auth_token: str = Header(default=""),
):
    """Chỉnh sửa đơn tài liệu có sẵn (chỉ khi đơn đang chờ in)."""
    if not re.fullmatch(CODE_RE, code):
        raise HTTPException(status_code=400, detail="Mã đơn không hợp lệ.")
    items = []
    for i in body.items:
        if i.subject not in SUBJECTS:
            raise HTTPException(status_code=400, detail=f"Môn không hợp lệ: {i.subject}")
        price = get_price_for_subject(i.subject, i.type)
        if price <= 0:
            price = PRICES.get(i.type, 1000)
        items.append({"subject": i.subject, "qty": i.qty, "type": i.type, "price": price})
    if not items and not body.libFiles:
        raise HTTPException(status_code=400, detail="Đơn chưa có tài liệu nào.")
    subtotal = sum(i["qty"] * i["price"] for i in items)

    with _lock:
        db = load_db()
        user = require_user(db, x_auth_token)
        order = next((o for o in db["orders"] if o["code"] == "#" + code and o.get("username") == user["username"]), None)
        if not order:
            raise HTTPException(status_code=404, detail="Không tìm thấy đơn in.")
        if order.get("status") == DONE:
            raise HTTPException(status_code=400, detail="Đơn đã in xong, không thể chỉnh sửa.")
        if order.get("kind") != "general":
            raise HTTPException(status_code=400, detail="Loại đơn không khớp.")

        old_units = (order.get("discount") or 0) // VOUCHER_VALUE
        user["voucher"] += old_units
        new_units = min(user["voucher"], subtotal // VOUCHER_VALUE)
        user["voucher"] -= new_units

        order["name"] = body.name
        order["cls"] = body.cls
        order["note"] = body.note
        order["phao"] = body.phao
        order["items"] = items
        order["libFiles"] = [n[:200] for n in body.libFiles]
        if body.libPaths:
            order["libPaths"] = [p[:500] for p in body.libPaths]
        order["subtotal"] = subtotal
        order["discount"] = new_units * VOUCHER_VALUE
        order["total"] = subtotal - new_units * VOUCHER_VALUE
        order["updatedAt"] = now_iso()
        save_db(db)
    bg.add_task(notify, request.app)
    return {"order": {**order, "queue": queue_map(db).get(order["code"])}, "voucher": user["voucher"]}

@router.put("/api/me/orders/{code}/custom")

async def update_my_custom_order(
    code: str,
    request: Request,
    bg: BackgroundTasks,
    name: str = Form(..., min_length=1, max_length=60),
    cls: str = Form(..., min_length=1, max_length=20),
    qty: int = Form(1, ge=1, le=99),
    note: str = Form("", max_length=500),
    phao: bool = Form(False),
    keep_indices: str = Form("[]"),
    files: list[UploadFile] = File(default=[]),
    x_auth_token: str = Header(default=""),
):
    """Chỉnh sửa đơn tài liệu in riêng (giữ/xoá tệp cũ, tải thêm tệp mới, đổi số lượng/ghi chú)."""
    if not re.fullmatch(CODE_RE, code):
        raise HTTPException(status_code=400, detail="Mã đơn không hợp lệ.")
    try:
        kept_idx_list = [int(x) for x in json.loads(keep_indices)]
    except Exception as err:
        raise HTTPException(status_code=400, detail="Danh sách tệp giữ lại không hợp lệ.") from err

    new_blobs = []
    for f in files:
        if not f.filename:
            continue
        original = re.split(r"[\\/]", f.filename or "")[-1][:150] or "tai-lieu"
        ext = Path(original).suffix.lower()
        if ext not in ALLOWED_EXT:
            raise HTTPException(status_code=400, detail=f"Chỉ nhận tệp .pdf hoặc .docx: {original}")
        data = await f.read(MAX_FILE_BYTES + 1)
        if len(data) > MAX_FILE_BYTES:
            raise HTTPException(status_code=413, detail=f"{original} vượt quá 15 MB.")
        new_blobs.append((original, ext, data))

    with _lock:
        db = load_db()
        user = require_user(db, x_auth_token)
        order = next((o for o in db["orders"] if o["code"] == "#" + code and o.get("username") == user["username"]), None)
        if not order:
            raise HTTPException(status_code=404, detail="Không tìm thấy đơn in.")
        if order.get("status") == DONE:
            raise HTTPException(status_code=400, detail="Đơn đã in xong, không thể chỉnh sửa.")
        if order.get("kind") != "custom":
            raise HTTPException(status_code=400, detail="Loại đơn không khớp.")

        old_files = order.get("files") or []
        folder = UPLOAD_DIR / code
        combined_blobs: list[tuple[str, str, bytes]] = []
        for idx in kept_idx_list:
            if 0 <= idx < len(old_files):
                fmeta = old_files[idx]
                ext = Path(fmeta["name"]).suffix.lower()
                fpath = _resolve_upload_path(folder, fmeta, idx)
                data = fpath.read_bytes() if fpath.is_file() else b""
                combined_blobs.append((fmeta["name"], ext, data))

        combined_blobs.extend(new_blobs)
        if not 1 <= len(combined_blobs) <= MAX_FILES:
            raise HTTPException(status_code=400, detail=f"Đơn phải có từ 1 đến {MAX_FILES} tệp.")

        if folder.exists():
            shutil.rmtree(folder, ignore_errors=True)
        folder.mkdir(parents=True, exist_ok=True)
        meta = []
        for idx, (original, ext, data) in enumerate(combined_blobs):
            stored = f"{uuid.uuid4().hex}{ext}"
            (folder / stored).write_bytes(data)
            meta.append({"name": original, "stored": stored, "size": len(data)})

        order["name"] = name
        order["cls"] = cls
        order["qty"] = qty
        order["note"] = note
        order["phao"] = phao
        order["files"] = meta
        order["updatedAt"] = now_iso()
        save_db(db)
    bg.add_task(notify, request.app)
    return {"order": {**order, "queue": queue_map(db).get(order["code"])}}

@router.delete("/api/me/orders/{code}")

def delete_my_order(
    code: str,
    request: Request,
    bg: BackgroundTasks,
    x_auth_token: str = Header(default=""),
):
    """Xoá đơn in đang chờ xử lý (hoàn lại voucher nếu có và xoá tệp tải lên)."""
    if not re.fullmatch(CODE_RE, code):
        raise HTTPException(status_code=400, detail="Mã đơn không hợp lệ.")
    with _lock:
        db = load_db()
        user = require_user(db, x_auth_token)
        order = next((o for o in db["orders"] if o["code"] == "#" + code and o.get("username") == user["username"]), None)
        if not order:
            raise HTTPException(status_code=404, detail="Không tìm thấy đơn in.")
        if order.get("status") == DONE:
            raise HTTPException(status_code=400, detail="Đơn đã in xong, không thể xoá.")

        refund_units = (order.get("discount") or 0) // VOUCHER_VALUE
        user["voucher"] += refund_units

        if order.get("kind") == "custom":
            folder = UPLOAD_DIR / code
            if folder.exists():
                shutil.rmtree(folder, ignore_errors=True)

        db["orders"] = [o for o in db["orders"] if o is not order]
        save_db(db)
    bg.add_task(notify, request.app)
    return {"ok": True, "voucher": user["voucher"]}

# ---------- Admin (cần header X-Admin-Code hoặc quyền Admin) ----------

@router.get("/api/admin/check-access")

def check_admin_access(request: Request, x_admin_code: str = Header(default=""), x_auth_token: str = Header(default="")):
    require_admin(x_admin_code, request, x_auth_token)
    return {"ok": True, "isAdmin": True}

@router.post("/api/admin/users/{username}/role")

def admin_set_user_role(
    username: str,
    body: RoleIn,
    request: Request,
    x_admin_code: str = Header(default=""),
    x_auth_token: str = Header(default=""),
):
    require_admin(x_admin_code, request, x_auth_token)
    with _lock:
        db = load_db()
        u = find_user(db, username)
        is_adm = body.isAdmin if body.isAdmin is not None else (body.role.lower() == "admin")
        u["isAdmin"] = is_adm
        u["role"] = "admin" if is_adm else "Học sinh"
        save_user_file(u, db)
        save_db(db)
    return {"ok": True, "username": u["username"], "role": u["role"], "isAdmin": u["isAdmin"]}

@router.get("/api/admin/data")

def admin_data(request: Request, x_admin_code: str = Header(default=""), x_auth_token: str = Header(default="")):
    require_admin(x_admin_code, request, x_auth_token)
    db = load_db()
    return {
        "users": [
            {
                "id": u["uid"],
                "uid": u["uid"],
                "username": u["username"],
                "account_id": u.get("account_id") or u["uid"],
                "fullname": u.get("fullname", ""),
                "class": u.get("class", ""),
                "avatar": u.get("avatar", 0),
                "avatarUrl": u.get("avatarUrl"),
                "role": u.get("role") or ("admin" if u.get("isAdmin") else "Học sinh"),
                "isAdmin": bool(u.get("isAdmin") or (u.get("role") or "").lower() == "admin"),
                "spent": calc_user_spent(db, u["username"]),
            }
            for u in reversed(db["users"])
        ],
        "orders": annotate(list(reversed(db["orders"])), queue_map(db)),
    }

@router.get("/api/admin/users/{username}")

def admin_user(username: str, request: Request, x_admin_code: str = Header(default="")):
    """Chi tiết 1 tài khoản. TUYỆT ĐỐI không trả về mật khẩu / passcode."""
    require_admin(x_admin_code, request)
    db = load_db()
    u = find_user(db, username)
    keys = ("id", "uid", "account_id", "username", "fullname", "class", "email", "phone", "avatar", "avatarUrl", "createdAt", "voucher", "mustChangePassword")
    profile = {k: u.get(k) for k in keys}
    profile["spent"] = calc_user_spent(db, u["username"])
    return {
        "profile": profile,
        "loginHistory": list(reversed(u["loginHistory"])),
        "downloadHistory": list(reversed(u["downloadHistory"])),
        "orders": annotate([o for o in reversed(db["orders"]) if o.get("username") == u["username"]], queue_map(db)),
    }

@router.post("/api/admin/users/{username}/voucher")

def admin_add_voucher(username: str, body: VoucherIn, request: Request, x_admin_code: str = Header(default="")):
    require_admin(x_admin_code, request)
    with _lock:
        db = load_db()
        u = find_user(db, username)
        u["voucher"] += body.amount
        save_user_file(u)
    return {"voucher": u["voucher"]}

@router.post("/api/admin/users/{username}/reset-password")

def admin_reset_password(username: str, request: Request, x_admin_code: str = Header(default="")):
    """Mật khẩu về "0", bắt đổi mật khẩu ở lần đăng nhập tới, đăng xuất mọi thiết bị."""
    require_admin(x_admin_code, request)
    with _lock:
        db = load_db()
        u = find_user(db, username)
        u["password"] = hash_secret(DEFAULT_PASSWORD)
        u["mustChangePassword"] = True
        drop_sessions(db, u["username"])
        save_db(db)
    return {"ok": True}

@router.post("/api/admin/users/{username}/reset-account")

def admin_reset_account(username: str, request: Request, x_admin_code: str = Header(default="")):
    """Đặt lại tài khoản: voucher về 0, xóa lịch sử đăng nhập/tải file, đăng xuất mọi thiết bị."""
    require_admin(x_admin_code, request)
    with _lock:
        db = load_db()
        u = find_user(db, username)
        u["voucher"] = 0
        u["loginHistory"] = []
        u["downloadHistory"] = []
        drop_sessions(db, u["username"])
        save_db(db)
    return {"ok": True}

@router.delete("/api/admin/users/{username}")

def admin_delete_user(username: str, request: Request, x_admin_code: str = Header(default="")):
    require_admin(x_admin_code, request)
    with _lock:
        db = load_db()
        u = find_user(db, username)
        db["users"] = [x for x in db["users"] if x is not u]
        drop_sessions(db, u["username"])
        delete_user_files(u)
        save_db(db)
    return {"ok": True}

@router.post("/api/admin/orders/{code}/done")

def admin_order_done(code: str, request: Request, bg: BackgroundTasks, x_admin_code: str = Header(default="")):
    """Hoàn thành đơn: chuyển từ "Chờ in" sang "Lịch sử", trang người dùng tự cập nhật qua WebSocket."""
    require_admin(x_admin_code, request)
    if not re.fullmatch(CODE_RE, code):
        raise HTTPException(status_code=400, detail="Mã đơn không hợp lệ.")
    with _lock:
        db = load_db()
        order = next((o for o in db["orders"] if o["code"] == "#" + code), None)
        if not order:
            raise HTTPException(status_code=404, detail="Không tìm thấy đơn.")
        if order["status"] != DONE:
            order["status"], order["doneAt"] = DONE, now_iso()
            save_db(db)
    bg.add_task(notify, request.app)
    return {"order": order}

@router.put("/api/admin/orders/{code}")

def admin_update_general_order(
    code: str,
    body: OrderIn,
    request: Request,
    bg: BackgroundTasks,
    x_admin_code: str = Header(default=""),
):
    """Admin chỉnh sửa đơn tài liệu có sẵn."""
    require_admin(x_admin_code, request)
    if not re.fullmatch(CODE_RE, code):
        raise HTTPException(status_code=400, detail="Mã đơn không hợp lệ.")
    items = []
    for i in body.items:
        if i.subject not in SUBJECTS:
            raise HTTPException(status_code=400, detail=f"Môn không hợp lệ: {i.subject}")
        price = get_price_for_subject(i.subject, i.type)
        if price <= 0:
            price = PRICES.get(i.type, 1000)
        items.append({"subject": i.subject, "qty": i.qty, "type": i.type, "price": price})
    if not items and not body.libFiles:
        raise HTTPException(status_code=400, detail="Đơn chưa có tài liệu nào.")
    subtotal = sum(i["qty"] * i["price"] for i in items)

    with _lock:
        db = load_db()
        order = next((o for o in db["orders"] if o["code"] == "#" + code), None)
        if not order:
            raise HTTPException(status_code=404, detail="Không tìm thấy đơn in.")
        if order.get("kind") != "general":
            raise HTTPException(status_code=400, detail="Loại đơn không khớp.")

        owner = next((u for u in db["users"] if u["username"] == order.get("username")), None)
        if owner:
            old_units = (order.get("discount") or 0) // VOUCHER_VALUE
            owner["voucher"] += old_units
            new_units = min(owner["voucher"], subtotal // VOUCHER_VALUE)
            owner["voucher"] -= new_units
            discount = new_units * VOUCHER_VALUE
        else:
            discount = min(order.get("discount") or 0, subtotal)

        order["name"] = body.name
        order["cls"] = body.cls
        order["note"] = body.note
        order["phao"] = body.phao
        order["items"] = items
        order["libFiles"] = [n[:200] for n in body.libFiles]
        order["subtotal"] = subtotal
        order["discount"] = discount
        order["total"] = subtotal - discount
        order["updatedAt"] = now_iso()
        save_db(db)
    bg.add_task(notify, request.app)
    return {"order": order}

@router.put("/api/admin/orders/{code}/custom")

async def admin_update_custom_order(
    code: str,
    request: Request,
    bg: BackgroundTasks,
    name: str = Form(..., min_length=1, max_length=60),
    cls: str = Form(..., min_length=1, max_length=20),
    qty: int = Form(1, ge=1, le=99),
    note: str = Form("", max_length=500),
    phao: bool = Form(False),
    keep_indices: str = Form("[]"),
    files: list[UploadFile] = File(default=[]),
    x_admin_code: str = Header(default=""),
):
    """Admin chỉnh sửa đơn tài liệu in riêng."""
    require_admin(x_admin_code, request)
    if not re.fullmatch(CODE_RE, code):
        raise HTTPException(status_code=400, detail="Mã đơn không hợp lệ.")
    try:
        kept_idx_list = [int(x) for x in json.loads(keep_indices)]
    except Exception as err:
        raise HTTPException(status_code=400, detail="Danh sách tệp giữ lại không hợp lệ.") from err

    new_blobs = []
    for f in files:
        if not f.filename:
            continue
        original = re.split(r"[\\/]", f.filename or "")[-1][:150] or "tai-lieu"
        ext = Path(original).suffix.lower()
        if ext not in ALLOWED_EXT:
            raise HTTPException(status_code=400, detail=f"Chỉ nhận tệp .pdf hoặc .docx: {original}")
        data = await f.read(MAX_FILE_BYTES + 1)
        if len(data) > MAX_FILE_BYTES:
            raise HTTPException(status_code=413, detail=f"{original} vượt quá 15 MB.")
        new_blobs.append((original, ext, data))

    with _lock:
        db = load_db()
        order = next((o for o in db["orders"] if o["code"] == "#" + code), None)
        if not order:
            raise HTTPException(status_code=404, detail="Không tìm thấy đơn in.")
        if order.get("kind") != "custom":
            raise HTTPException(status_code=400, detail="Loại đơn không khớp.")

        old_files = order.get("files") or []
        folder = UPLOAD_DIR / code
        combined_blobs: list[tuple[str, str, bytes]] = []
        for idx in kept_idx_list:
            if 0 <= idx < len(old_files):
                fmeta = old_files[idx]
                ext = Path(fmeta["name"]).suffix.lower()
                fpath = _resolve_upload_path(folder, fmeta, idx)
                data = fpath.read_bytes() if fpath.is_file() else b""
                combined_blobs.append((fmeta["name"], ext, data))

        combined_blobs.extend(new_blobs)
        if not 1 <= len(combined_blobs) <= MAX_FILES:
            raise HTTPException(status_code=400, detail=f"Đơn phải có từ 1 đến {MAX_FILES} tệp.")

        if folder.exists():
            shutil.rmtree(folder, ignore_errors=True)
        folder.mkdir(parents=True, exist_ok=True)
        meta = []
        for idx, (original, ext, data) in enumerate(combined_blobs):
            stored = f"{uuid.uuid4().hex}{ext}"
            (folder / stored).write_bytes(data)
            meta.append({"name": original, "stored": stored, "size": len(data)})

        order["name"] = name
        order["cls"] = cls
        order["qty"] = qty
        order["note"] = note
        order["phao"] = phao
        order["files"] = meta
        order["updatedAt"] = now_iso()
        save_db(db)
    bg.add_task(notify, request.app)
    return {"order": order}

@router.delete("/api/admin/orders/{code}")

def admin_delete_order(
    code: str,
    request: Request,
    bg: BackgroundTasks,
    x_admin_code: str = Header(default=""),
):
    """Admin xoá đơn in (hoàn lại voucher nếu đơn chưa hoàn thành)."""
    require_admin(x_admin_code, request)
    if not re.fullmatch(CODE_RE, code):
        raise HTTPException(status_code=400, detail="Mã đơn không hợp lệ.")
    with _lock:
        db = load_db()
        order = next((o for o in db["orders"] if o["code"] == "#" + code), None)
        if not order:
            raise HTTPException(status_code=404, detail="Không tìm thấy đơn in.")
        if order.get("status") != DONE:
            owner = next((u for u in db["users"] if u["username"] == order.get("username")), None)
            if owner:
                owner["voucher"] += (order.get("discount") or 0) // VOUCHER_VALUE
        if order.get("kind") == "custom":
            folder = UPLOAD_DIR / code
            if folder.exists():
                shutil.rmtree(folder, ignore_errors=True)
        db["orders"] = [o for o in db["orders"] if o is not order]
        save_db(db)
    bg.add_task(notify, request.app)
    return {"ok": True}

def _order_file(db: dict, code: str, index: int) -> tuple[Path, str, dict]:
    if not re.fullmatch(CODE_RE, code):
        raise HTTPException(status_code=400, detail="Mã đơn không hợp lệ.")
    order = next((o for o in db["orders"] if o["code"] == "#" + code), None)
    if not order or order.get("kind") != "custom" or not 0 <= index < len(order["files"]):
        raise HTTPException(status_code=404, detail="Không tìm thấy tệp.")
    fmeta = order["files"][index]
    name = fmeta["name"]
    path = _resolve_upload_path(UPLOAD_DIR / code, fmeta, index)
    if not path.is_file():
        raise HTTPException(status_code=404, detail="Tệp không còn trên máy chủ.")
    return path, name, order

@router.get("/api/admin/files/{code}/{index}")

def admin_file(code: str, index: int, request: Request, x_admin_code: str = Header(default="")):
    require_admin(x_admin_code, request)
    path, name, _ = _order_file(load_db(), code, index)
    return FileResponse(path, filename=name)

@router.get("/api/me/files/{code}/{index}")

def my_file(code: str, index: int, x_auth_token: str = Header(default="")):
    """Chủ đơn tải lại tệp của chính mình (dùng cho "In lại đơn này")."""
    db = load_db()
    u = require_user(db, x_auth_token)
    path, name, order = _order_file(db, code, index)
    if order["username"] != u["username"]:
        raise HTTPException(status_code=404, detail="Không tìm thấy tệp.")
    return FileResponse(path, filename=name)

@router.post("/api/admin/batch-download")

def admin_batch_download(body: BatchIn, request: Request, x_admin_code: str = Header(default=""), x_auth_token: str = Header(default="")):
    """Tải file đơn hàng hàng loạt dạng ZIP, cấu trúc nghiêm ngặt: {Môn} / {Số lượng} / {Tên người đặt} / {File tài liệu}"""
    require_admin(x_admin_code, request, x_auth_token)
    db = load_db()
    wanted = set(body.codes) if body.codes else set()
    orders = [o for o in db["orders"] if not wanted or o["code"] in wanted]
    if not orders:
        orders = [o for o in db["orders"] if o["status"] == PENDING]
    if not orders:
        raise HTTPException(status_code=404, detail="Không có đơn hàng nào để đóng gói ZIP.")

    buf = io.BytesIO()
    total_size = 0
    lines = []

    # Sử dụng zipfile.ZIP_STORED để giữ nguyên 100% chất lượng gốc không nén
    with zipfile.ZipFile(buf, "w", zipfile.ZIP_STORED) as zf:
        for o in orders:
            code_str = o.get("code", "#000000").replace("#", "")
            raw_name = o.get("name") or o.get("username") or "Khach"
            safe_person = re.sub(r'[\\/:*?"<>|]', "_", raw_name).strip() or "Khach"

            if o.get("kind") == "custom":
                mon = "In riêng"
                qty_str = f"{o.get('qty', 1)} bản"
                detail_str = f"In riêng x{o.get('qty', 1)}: " + ", ".join(f.get("name", "") for f in o.get("files", []))
                lines.append(f"#{code_str} | {o.get('createdAt', '')} | {safe_person} | Lớp {o.get('cls', '?')} | {detail_str}")

                for i, f in enumerate(o.get("files", [])):
                    fpath = _resolve_upload_path(UPLOAD_DIR / code_str, f, i)
                    safe_fname = re.sub(r'[\\/:*?"<>|]', "_", f["name"])
                    zip_entry_path = f"{mon}/{qty_str}/{safe_person}/{safe_fname}"

                    if fpath.is_file():
                        total_size += fpath.stat().st_size
                        if total_size > BATCH_MAX_BYTES:
                            raise HTTPException(status_code=413, detail="Tổng dung lượng quá lớn, hãy lọc bớt đơn rồi tải lại.")
                        zf.write(fpath, zip_entry_path)
                    else:
                        info_content = f"Tài liệu: {f['name']}\nMã đơn: #{code_str}\nNgười đặt: {safe_person}\nLớp: {o.get('cls')}\nSố lượng: {qty_str}\nGhi chú: {o.get('note', '')}\nHẹn lấy: {o.get('pickupTime', '')}\n"
                        zf.writestr(f"{mon}/{qty_str}/{safe_person}/{safe_fname}.txt", info_content)
            else:
                items = o.get("items") or []
                mon = items[0]["subject"] if items else "Tài liệu chung"
                qty_val = items[0]["qty"] if items else 1
                qty_str = f"{qty_val} bản"
                detail_parts = [f"{it['subject']} x{it['qty']} ({it['type']})" for it in items]
                if o.get("libFiles"):
                    detail_parts.extend(o.get("libFiles"))
                detail_str = ", ".join(detail_parts)
                lines.append(f"#{code_str} | {o.get('createdAt', '')} | {safe_person} | Lớp {o.get('cls', '?')} | {detail_str}")

                written_files = 0
                for idx, lib_path in enumerate(o.get("libPaths") or []):
                    rel = lib_path.lstrip("/\\")
                    cand = DOCS_ROOT / rel
                    fname = Path(rel).name or f"Tai_lieu_{idx+1}.pdf"
                    safe_fname = re.sub(r'[\\/:*?"<>|]', "_", fname)
                    zip_entry_path = f"{mon}/{qty_str}/{safe_person}/{safe_fname}"
                    if cand.is_file():
                        total_size += cand.stat().st_size
                        if total_size > BATCH_MAX_BYTES:
                            raise HTTPException(status_code=413, detail="Tổng dung lượng quá lớn, hãy lọc bớt đơn rồi tải lại.")
                        zf.write(cand, zip_entry_path)
                        written_files += 1

                if written_files == 0:
                    info_content = (
                        f"THÔNG TIN ĐƠN IN #{code_str}\n"
                        f"====================================\n"
                        f"Người nhận: {safe_person}\n"
                        f"Lớp: {o.get('cls', '?')}\n"
                        f"Môn học: {mon}\n"
                        f"Số lượng: {qty_str}\n"
                        f"Chi tiết: {detail_str}\n"
                        f"Hẹn giờ lấy: {o.get('pickupTime', 'Sớm nhất có thể')}\n"
                        f"Ghi chú: {o.get('note', '')}\n"
                        f"Thời gian tạo: {o.get('createdAt', '')}\n"
                    )
                    zf.writestr(f"{mon}/{qty_str}/{safe_person}/Phieu_in_#{code_str}.txt", info_content)

        zf.writestr("danh-sach-don-hang.txt", "\n".join(lines))

    stamp = datetime.now(VN_TZ).strftime("%d%m%y-%H%M")
    return Response(
        buf.getvalue(),
        media_type="application/zip",
        headers={"Content-Disposition": f'attachment; filename="don-in-{stamp}.zip"'}
    )

@router.post("/api/admin/backup")
def admin_trigger_backup(request: Request, x_admin_code: str = Header(default=""), x_auth_token: str = Header(default="")):
    """Admin kích hoạt sao lưu dữ liệu thủ công ngay lập tức."""
    require_admin(x_admin_code, request, x_auth_token)
    target = backup_service.run_backup(reason="manual")
    if not target:
        raise HTTPException(status_code=500, detail="Sao lưu thất bại.")
    return {"ok": True, "file": target.name, "dir": str(backup_service.backup_dir)}
