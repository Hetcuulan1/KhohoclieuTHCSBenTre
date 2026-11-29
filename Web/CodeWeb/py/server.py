import asyncio
import json
import logging
import mimetypes
import os
import re
import stat
import xml.etree.ElementTree as ET
import zipfile
from contextlib import asynccontextmanager
from pathlib import Path, PureWindowsPath
from urllib.parse import quote, unquote
from api import router as api_router, user_from_token, load_db, backup_service
from fastapi import FastAPI, HTTPException, Query, Header, Request, WebSocket, WebSocketDisconnect
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import FileResponse, Response
from fastapi.staticfiles import StaticFiles
from watchdog.events import FileSystemEvent, FileSystemEventHandler
from watchdog.observers import Observer

APP_DIR = Path(__file__).resolve().parent
CODE_DIR = Path(__file__).resolve().parents[1]
WEB_DIR = CODE_DIR.parent
TEST_DIR = WEB_DIR / "Test"

def _find_project_root() -> Path:
    current = APP_DIR
    for p in [current, *current.parents]:
        if (p / "Data").is_dir() or (p / "price_config.txt").is_file():
            return p
    return current.parents[-1]

PROJECT_ROOT = _find_project_root()
BASE_DIR = PROJECT_ROOT
DATA_DIR = Path(os.environ.get("DATA_DIR", PROJECT_ROOT / "Data"))
_GDRIVE_ROOT = Path(r"G:\My Drive\Web ctn\TAI LIEU\ON THI")
ROOT = _GDRIVE_ROOT if _GDRIVE_ROOT.is_dir() else (DATA_DIR / "TAI LIEU" / "ON THI")
HTML_DIR = CODE_DIR / "html"
CSS_DIR = CODE_DIR / "css"
JS_DIR = CODE_DIR / "js"
ASSETS_DIR = CODE_DIR / "assets"
USERS_DIR = DATA_DIR / "Datausers"
DEFAULT_AVATAR = DATA_DIR / "default_avatar.png"
logger = logging.getLogger("uvicorn.error")

IGNORED_NAMES = {"desktop.ini", "__pycache__", "thumbs.db"}
IGNORED_SUFFIXES = (".tmp.driveupload", ".tmp", ".crdownload")
def is_ignored(name: str) -> bool:
    """True nếu TÊN là file/thư mục rác: file ẩn (.xxx), desktop.ini, __pycache__, .tmp.driveupload..."""
    lowered = name.lower()
    return (
        lowered.startswith(".")
        or lowered in IGNORED_NAMES
        or lowered.endswith(IGNORED_SUFFIXES)
    )
def is_hidden_by_windows(path: Path) -> bool:
    """True nếu file có thuộc tính Hidden/System của Windows (Google Drive hay tạo)."""
    try:
        attrs = getattr(path.stat(), "st_file_attributes", 0)  
    except OSError:
        return False
    return bool(attrs & (stat.FILE_ATTRIBUTE_HIDDEN | stat.FILE_ATTRIBUTE_SYSTEM))
def path_has_ignored_part(path: Path) -> bool:
    """True nếu BẤT KỲ thành phần nào của đường dẫn (tính từ ROOT) là rác.
    Ví dụ: ON THI/__pycache__/abc.pyc -> bị chặn dù tên file 'abc.pyc' hợp lệ."""
    try:
        parts = path.relative_to(ROOT).parts
    except ValueError:
        parts = path.parts
    return any(is_ignored(part) for part in parts)
def resolve_inside_root(relative_path: str) -> Path:
    """Chuyển đường dẫn tương đối từ web thành đường dẫn thật, đảm bảo nằm TRONG ROOT."""
    decoded_path = unquote(relative_path)
    if "\x00" in decoded_path:
        raise HTTPException(status_code=400, detail="Invalid path.")
    normalized = decoded_path.replace("\\", "/")
    parts = normalized.split("/")
    windows_path = PureWindowsPath(decoded_path)
    
    if (
        windows_path.is_absolute()
        or windows_path.drive
        or normalized.startswith("/")
        or any(part == ".." for part in parts)
    ):
        raise HTTPException(status_code=400, detail="Path must stay inside the ON THI folder.")
    candidate = ROOT.joinpath(*[part for part in parts if part and part != "."])
    try:
        resolved_root = ROOT.resolve(strict=True)
        resolved_candidate = candidate.resolve(strict=True)  
        resolved_candidate.relative_to(resolved_root)
    except FileNotFoundError as error:
        raise HTTPException(status_code=404, detail="Path not found.") from error
    except ValueError as error:
        raise HTTPException(status_code=403, detail="Path must stay inside the ON THI folder.") from error
    return resolved_candidate
def relative_path(path: str) -> str:
    try:
        return Path(path).resolve(strict=False).relative_to(ROOT.resolve(strict=True)).as_posix()
    except (OSError, ValueError):
        return ""
class DirectoryChangeHandler(FileSystemEventHandler):
    """Theo dõi thay đổi thư mục và báo cho web tải lại danh sách."""
    def __init__(self, loop: asyncio.AbstractEventLoop, clients: set[WebSocket]) -> None:
        self.loop = loop
        self.clients = clients
    def on_any_event(self, event: FileSystemEvent) -> None:
        if event.event_type not in {"created", "deleted", "moved"}:
            return
        
        paths = [Path(event.src_path)]
        dest = getattr(event, "dest_path", "")
        if dest:
            paths.append(Path(dest))
        if any(path_has_ignored_part(p) for p in paths):
            return
        asyncio.run_coroutine_threadsafe(self.broadcast(), self.loop)
    async def broadcast(self) -> None:
        stale_clients = []
        for client in tuple(self.clients):
            try:
                await client.send_json({"type": "refresh"})
            except Exception:  
                stale_clients.append(client)
        for client in stale_clients:
            self.clients.discard(client)
@asynccontextmanager
async def lifespan(app: FastAPI):
    app.state.clients = set()
    observer = None
    if ROOT.is_dir():
        observer = Observer()
        observer.schedule(
            DirectoryChangeHandler(asyncio.get_running_loop(), app.state.clients),
            str(ROOT),
            recursive=True,
        )
        observer.start()
    else:
        logger.warning("Document root is unavailable: %s", ROOT)
    app.state.observer = observer
    backup_service.start()
    try:
        yield
    finally:
        backup_service.stop()
        if observer is not None:
            observer.stop()
            observer.join()
app = FastAPI(title="Kho Học Liệu & Thuê In", lifespan=lifespan)

_BLOCKED_STATIC_PREFIXES = ("/files/", "/data/", "/js/", "/css/")
_BLOCKED_STATIC_EXTS = (".json", ".py", ".pyc", ".db", ".sqlite", ".sqlite3", ".zip", ".tmp", ".env", ".log")
_BLOCKED_STATIC_SEGMENTS = ("/datausers/", "/backups/", "/uploads/", "/code/py/", "/__pycache__/")


@app.middleware("http")
async def block_sensitive_static_paths(request: Request, call_next):
    raw_path = unquote(request.url.path).replace("\\", "/").lower()
    if raw_path.startswith(_BLOCKED_STATIC_PREFIXES):
        if any(seg in raw_path for seg in _BLOCKED_STATIC_SEGMENTS) or raw_path.endswith(_BLOCKED_STATIC_EXTS):
            return Response(status_code=404, content="Not Found")
    return await call_next(request)
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
    expose_headers=["*"],
)
app.include_router(api_router)

app.mount("/files", StaticFiles(directory=str(BASE_DIR), html=True), name="files")
app.mount("/Data", StaticFiles(directory=str(DATA_DIR)), name="data")
app.mount("/css", StaticFiles(directory=str(CSS_DIR)), name="css")
app.mount("/js", StaticFiles(directory=str(JS_DIR)), name="js")
app.mount("/assets", StaticFiles(directory=str(ASSETS_DIR)), name="assets")

@app.get("/")
@app.get("/home")
@app.get("/Home.html")
async def home():
    return FileResponse(HTML_DIR / "Home.html")
@app.get("/start")
@app.get("/Start.html")
@app.get("/start.html")
async def start_page():
    return FileResponse(HTML_DIR / "Start.html")
@app.get("/kho-hoc-lieu")
@app.get("/KhoHocLieu.html")
async def library_page():
    return FileResponse(HTML_DIR / "KhoHocLieu.html")
@app.get("/thue-in")
@app.get("/ThueIn.html")
async def print_page():
    return FileResponse(HTML_DIR / "ThueIn.html")
@app.get("/cai-dat")
@app.get("/Settings.html")
async def settings_page():
    return FileResponse(HTML_DIR / "Settings.html")
@app.get("/auth")
@app.get("/dang-nhap")
@app.get("/Auth.html")
async def auth_page():
    return FileResponse(HTML_DIR / "Auth.html")
@app.get("/admin")
@app.get("/AdminDashboard.html")
async def admin_page():
    return FileResponse(HTML_DIR / "AdminDashboard.html")
@app.get("/terms")
@app.get("/dieu-khoan")
@app.get("/Terms.html")
@app.get("/DieuKhoan.html")
async def terms_page():
    return FileResponse(HTML_DIR / "Terms.html")
@app.get("/tai-xuong")
@app.get("/TaiXuong.html")
@app.get("/download")
@app.get("/Download.html")
async def download_page():
    return FileResponse(HTML_DIR / "Download.html", media_type="text/html", headers={"Cache-Control": "no-cache, must-revalidate"})


def _find_windows_installer() -> Path | None:
    candidates = [
        PROJECT_ROOT / "Clients" / "AppInstaller" / "KhoHocLieu-Setup.msi",
        ASSETS_DIR / "downloads" / "KhoHocLieu-Setup.msi",
    ]
    for candidate in candidates:
        if candidate.is_file():
            return candidate
    return None


@app.get("/api/app-download/info")
async def app_download_info():
    win_file = _find_windows_installer()
    return {
        "windows": {
            "available": win_file is not None,
            "filename": win_file.name if win_file else "KhoHocLieu-Setup.msi",
            "size_bytes": win_file.stat().st_size if win_file else 0,
            "version": "1.0.0",
            "platform": "Windows 10 / 11 (x64)",
            "download_url": "/download/windows",
        },
        "android": {
            "available": False,
            "status": "developing",
            "platform": "Android",
        },
    }


@app.get("/download/windows")
async def download_windows_installer():
    win_file = _find_windows_installer()
    if not win_file:
        raise HTTPException(status_code=404, detail="Chưa tìm thấy bộ cài đặt Windows (.msi).")
    return FileResponse(
        win_file,
        media_type="application/x-msi",
        filename=win_file.name,
        headers={
            "Content-Disposition": f'attachment; filename="{win_file.name}"',
            "X-Content-Type-Options": "nosniff",
        },
    )
@app.get("/test-explorer")
async def test_explorer_page():
    target = TEST_DIR / "FileExplorer.html"
    if not target.is_file():
        target = PROJECT_ROOT / "Clients" / "Web" / "Test" / "FileExplorer.html"
    if not target.is_file():
        raise HTTPException(status_code=404, detail="FileExplorer.html not found.")
    return FileResponse(target)
@app.get("/style.css")
async def stylesheet():
    return FileResponse(CSS_DIR / "style.css", media_type="text/css", headers={"Cache-Control": "no-cache, must-revalidate"})
@app.get("/pages.css")
async def page_stylesheet():
    return FileResponse(CSS_DIR / "pages.css", media_type="text/css", headers={"Cache-Control": "no-cache, must-revalidate"})
@app.get("/floating-nav.css")
async def floating_nav_stylesheet():
    return FileResponse(CSS_DIR / "floating-nav.css", media_type="text/css", headers={"Cache-Control": "no-cache, must-revalidate"})
@app.get("/unslop.css")
async def unslop_stylesheet():
    return FileResponse(CSS_DIR / "unslop.css", media_type="text/css", headers={"Cache-Control": "no-cache, must-revalidate"})
@app.get("/app.js")
async def shared_script():
    return FileResponse(JS_DIR / "app.js", media_type="application/javascript", headers={"Cache-Control": "no-cache, must-revalidate"})
@app.get("/floating-nav.js")
async def floating_nav_script():
    return FileResponse(JS_DIR / "floating-nav.js", media_type="application/javascript", headers={"Cache-Control": "no-cache, must-revalidate"})
@app.get("/manifest.json")
async def pwa_manifest():
    return FileResponse(ASSETS_DIR / "manifest.json", media_type="application/manifest+json", headers={"Cache-Control": "no-cache"})
@app.get("/sw.js")
async def pwa_sw():
    return FileResponse(JS_DIR / "sw.js", media_type="application/javascript", headers={"Cache-Control": "no-cache, must-revalidate", "Service-Worker-Allowed": "/"})
@app.get("/icon-192.png")
async def pwa_icon_192():
    return FileResponse(ASSETS_DIR / "icon-192.png", media_type="image/png")
@app.get("/icon-512.png")
async def pwa_icon_512():
    return FileResponse(ASSETS_DIR / "icon-512.png", media_type="image/png")
@app.get("/apple-touch-icon.png")
async def pwa_apple_icon():
    return FileResponse(ASSETS_DIR / "apple-touch-icon.png", media_type="image/png")
@app.get("/icon.svg")
async def pwa_icon_svg():
    return FileResponse(ASSETS_DIR / "icon.svg", media_type="image/svg+xml")
@app.get("/favicon.ico", include_in_schema=False)
async def favicon_ico():
    return FileResponse(ASSETS_DIR / "icon-192.png", media_type="image/png")

@app.get("/user/{account_id}/dashboard")
async def user_workspace_dashboard(account_id: str):
    """Phục vụ dashboard_template.html dùng chung để mọi tài khoản luôn nhận giao diện mới nhất."""
    clean = re.sub(r"[^A-Za-z0-9_\-]", "", account_id).strip().upper()
    user_dir = USERS_DIR / clean
    static_target = user_dir / "dashboard.html"
    shared_template = HTML_DIR / "dashboard_template.html"
    if not user_dir.is_dir() and not static_target.is_file():
        raise HTTPException(status_code=404, detail="Workspace dashboard không tồn tại.")
    if shared_template.is_file():
        return FileResponse(shared_template, media_type="text/html", headers={"Cache-Control": "no-cache, must-revalidate"})
    if not static_target.is_file():
        raise HTTPException(status_code=404, detail="Workspace dashboard không tồn tại.")
    return FileResponse(static_target, media_type="text/html", headers={"Cache-Control": "no-cache, must-revalidate"})
@app.get("/user/{account_id}/dashboard.html")
async def user_workspace_dashboard_html(account_id: str):
    return await user_workspace_dashboard(account_id)
@app.get("/user/{account_id}/user_data.json")
async def user_workspace_data_json(account_id: str):
    """Phục vụ file user_data.json trong thư mục riêng của user (loại bỏ hash mật khẩu)."""
    clean = re.sub(r"[^A-Za-z0-9_\-]", "", account_id).strip().upper()
    target = USERS_DIR / clean / "user_data.json"
    if not target.is_file():
        raise HTTPException(status_code=404, detail="Workspace user_data.json không tồn tại.")
    try:
        data = json.loads(target.read_text(encoding="utf-8"))
        data.pop("password", None)
        data.pop("passcode", None)
        return Response(content=json.dumps(data, ensure_ascii=False, indent=2), media_type="application/json", headers={"Cache-Control": "no-cache"})
    except Exception as e:
        raise HTTPException(status_code=500, detail="Không thể đọc user_data.json.") from e
@app.get("/user/{account_id}/avatar")
async def user_workspace_avatar(account_id: str):
    """Phục vụ file avatar.png trong thư mục của user."""
    clean = re.sub(r"[^A-Za-z0-9_\-]", "", account_id).strip().upper()
    target = USERS_DIR / clean / "avatar.png"
    if target.is_file():
        return FileResponse(target, media_type="image/png", headers={"Cache-Control": "no-cache"})
    if DEFAULT_AVATAR.is_file():
        return FileResponse(DEFAULT_AVATAR, media_type="image/png", headers={"Cache-Control": "no-cache"})
    raise HTTPException(status_code=404, detail="Không tìm thấy ảnh đại diện.")
@app.get("/user/{account_id}/avatar.png")
async def user_workspace_avatar_png(account_id: str):
    return await user_workspace_avatar(account_id)
@app.get("/api/files")
async def list_files(path: str = Query(default="", max_length=2048)):
    if not ROOT.is_dir():
        raise HTTPException(status_code=503, detail="Document root is unavailable.")
    folder = resolve_inside_root(path)
    if not folder.is_dir():
        raise HTTPException(status_code=400, detail="Path is not a folder.")
    if folder != ROOT.resolve() and path_has_ignored_part(folder):
        raise HTTPException(status_code=404, detail="Path not found.")
    entries = []
    try:
        for item in folder.iterdir():
            
            if is_ignored(item.name) or is_hidden_by_windows(item):
                continue
            is_dir = item.is_dir()
            entry = {
                "name": item.name,
                "path": item.relative_to(ROOT.resolve()).as_posix(),
                "is_dir": is_dir,
            }
            try:
                st = item.stat()
                entry["mtime"] = st.st_mtime
                entry["ctime"] = st.st_ctime
                if not is_dir:
                    entry["size"] = st.st_size
            except OSError:
                pass
            entries.append(entry)
    except OSError as error:
        logger.exception("Could not read document folder: %s", folder)
        raise HTTPException(status_code=500, detail="Could not read this folder.") from error
    entries.sort(key=lambda entry: (not entry["is_dir"], entry["name"].casefold()))
    return {"path": relative_path(str(folder)), "entries": entries}


@app.get("/api/highlights")
async def list_highlight_files(limit: int = Query(default=4, ge=1, le=12)):
    """Trả về danh sách tài liệu mới cập nhật / nổi bật hiển thị trên Trang chủ."""
    if not ROOT.is_dir():
        return {"entries": []}
    root_resolved = ROOT.resolve()
    items = []
    try:
        for p in root_resolved.rglob("*"):
            if not p.is_file():
                continue
            if is_ignored(p.name) or path_has_ignored_part(p) or is_hidden_by_windows(p):
                continue
            if p.suffix.lower() not in {".pdf", ".docx", ".doc", ".pptx"}:
                continue
            try:
                st = p.stat()
                rel = p.relative_to(root_resolved)
                items.append({
                    "name": p.name,
                    "path": rel.as_posix(),
                    "subject": rel.parts[0] if len(rel.parts) > 1 else "Tài liệu chung",
                    "mtime": st.st_mtime,
                })
            except OSError:
                continue
    except OSError:
        return {"entries": []}
    items.sort(key=lambda x: (-x["mtime"], x["name"].casefold()))
    return {"entries": items[:limit]}
def _extract_docx_blocks(target: Path, max_blocks: int = 400) -> list[dict]:
    """Trích xuất nội dung đoạn văn & bảng biểu từ file .docx bằng thư viện chuẩn Python."""
    ns = {"w": "http://schemas.openxmlformats.org/wordprocessingml/2006/main"}
    w_ns = f"{{{ns['w']}}}"

    def _p_text(p_el) -> str:
        parts: list[str] = []
        for elem in p_el.iter():
            if elem.tag == f"{w_ns}t" and elem.text:
                parts.append(elem.text)
            elif elem.tag == f"{w_ns}tab":
                parts.append("    ")
            elif elem.tag in (f"{w_ns}br", f"{w_ns}cr"):
                parts.append("\n")
        return "".join(parts).strip()

    with zipfile.ZipFile(target, "r") as zf:
        if "word/document.xml" not in zf.namelist():
            return []
        root = ET.fromstring(zf.read("word/document.xml"))

    body = root.find("w:body", ns)
    if body is None:
        return []

    blocks: list[dict] = []
    for child in body:
        if len(blocks) >= max_blocks:
            break
        if child.tag == f"{w_ns}p":
            txt = _p_text(child)
            if not txt:
                continue
            p_style = child.find("./w:pPr/w:pStyle", ns)
            style_val = (p_style.attrib.get(f"{w_ns}val", "") if p_style is not None else "").lower()
            is_heading = "heading" in style_val or "title" in style_val
            blocks.append({"type": "heading" if is_heading else "paragraph", "text": txt})
        elif child.tag == f"{w_ns}tbl":
            rows: list[list[str]] = []
            for tr in child.findall("w:tr", ns):
                row_cells: list[str] = []
                for tc in tr.findall("w:tc", ns):
                    cell_lines = [_p_text(p) for p in tc.findall("w:p", ns)]
                    row_cells.append("\n".join(x for x in cell_lines if x))
                if any(row_cells):
                    rows.append(row_cells)
            if rows:
                blocks.append({"type": "table", "rows": rows})
    return blocks


@app.get("/api/download")
async def download_file(
    path: str = Query(..., min_length=1, max_length=2048),
    token: str = Query(default="", max_length=128),
    inline: int = Query(default=0, ge=0, le=1),
    x_auth_token: str = Header(default=""),
):
    if not ROOT.is_dir():
        raise HTTPException(status_code=503, detail="Document root is unavailable.")
    auth_token = x_auth_token or token
    if not user_from_token(load_db(), auth_token):
        raise HTTPException(status_code=401, detail="Vui lòng đăng nhập để mở tính năng này.")
    target = resolve_inside_root(path)

    if not target.is_file() or path_has_ignored_part(target) or is_hidden_by_windows(target):
        raise HTTPException(status_code=404, detail="File not found.")
    ascii_name = re.sub(r'[^A-Za-z0-9._ -]', "_", target.name).strip() or "document"
    utf8_name = quote(target.name, safe="")
    if inline:
        guessed_type, _ = mimetypes.guess_type(target.name)
        media_type = "application/pdf" if target.suffix.lower() == ".pdf" else (guessed_type or "application/octet-stream")
        disposition = "inline"
    else:
        media_type = "application/octet-stream"
        disposition = "attachment"
    return FileResponse(
        target,
        media_type=media_type,
        headers={
            "Content-Disposition": f'{disposition}; filename="{ascii_name}"; filename*=UTF-8\'\'{utf8_name}',
            "X-Content-Type-Options": "nosniff",
        },
    )


@app.get("/api/preview")
async def preview_file(
    path: str = Query(..., min_length=1, max_length=2048),
    token: str = Query(default="", max_length=128),
    x_auth_token: str = Header(default=""),
):
    if not ROOT.is_dir():
        raise HTTPException(status_code=503, detail="Document root is unavailable.")
    auth_token = x_auth_token or token
    if not user_from_token(load_db(), auth_token):
        raise HTTPException(status_code=401, detail="Vui lòng đăng nhập để xem trước tài liệu.")
    target = resolve_inside_root(path)

    if not target.is_file() or path_has_ignored_part(target) or is_hidden_by_windows(target):
        raise HTTPException(status_code=404, detail="File not found.")
    ascii_name = re.sub(r'[^A-Za-z0-9._ -]', "_", target.name).strip() or "document"
    utf8_name = quote(target.name, safe="")
    guessed_type, _ = mimetypes.guess_type(target.name)
    media_type = "application/pdf" if target.suffix.lower() == ".pdf" else (guessed_type or "application/octet-stream")
    return FileResponse(
        target,
        media_type=media_type,
        headers={
            "Content-Disposition": f'inline; filename="{ascii_name}"; filename*=UTF-8\'\'{utf8_name}',
            "X-Content-Type-Options": "nosniff",
            "Cache-Control": "no-store",
        },
    )


@app.get("/api/preview-doc")
async def preview_doc_content(
    path: str = Query(..., min_length=1, max_length=2048),
    token: str = Query(default="", max_length=128),
    x_auth_token: str = Header(default=""),
):
    if not ROOT.is_dir():
        raise HTTPException(status_code=503, detail="Document root is unavailable.")
    auth_token = x_auth_token or token
    if not user_from_token(load_db(), auth_token):
        raise HTTPException(status_code=401, detail="Vui lòng đăng nhập để xem trước tài liệu.")
    target = resolve_inside_root(path)

    if not target.is_file() or path_has_ignored_part(target) or is_hidden_by_windows(target):
        raise HTTPException(status_code=404, detail="File not found.")

    ext = target.suffix.lower()
    if ext == ".docx":
        try:
            blocks = _extract_docx_blocks(target)
            return {"ok": True, "name": target.name, "blocks": blocks}
        except (zipfile.BadZipFile, ET.ParseError, OSError):
            return {
                "ok": True,
                "name": target.name,
                "blocks": [],
                "note": "Không thể đọc cấu trúc tệp DOCX này. Vui lòng bấm Tải về file để mở trực tiếp.",
            }
    return {
        "ok": True,
        "name": target.name,
        "blocks": [],
        "note": f"Định dạng {ext or 'tài liệu'} chưa hỗ trợ xem trước nội dung trực tiếp. Vui lòng bấm Tải về file.",
    }
@app.websocket("/ws")
async def updates(websocket: WebSocket):
    await websocket.accept()
    clients = websocket.app.state.clients
    clients.add(websocket)
    try:
        while True:
            await websocket.receive_text()
    except WebSocketDisconnect:
        clients.discard(websocket)
if __name__ == "__main__":
    import uvicorn
    
    server_port = int(os.environ.get("PORT", 2342))
    uvicorn.run("server:app", host="0.0.0.0", port=server_port, reload=True, app_dir=str(APP_DIR), proxy_headers=True, forwarded_allow_ips="*")
