"""Sao lưu tự động dữ liệu đơn in & tài khoản (data.json + Datausers/*/user_data.json).

- Mỗi bản sao lưu là 1 file .zip có dấu thời gian, tự xoay vòng (giữ N bản mới nhất).
- Thư mục đích mặc định: files/Data/Backups (nằm trong thư mục được OneDrive/Google Drive đồng bộ).
  Có thể đổi bằng biến môi trường BACKUP_DIR (ví dụ trỏ thẳng vào thư mục Google Drive).
- Có thể khôi phục bản mới nhất khi data.json bị hỏng (restore_latest).
"""
from __future__ import annotations

import logging
import os
import threading
import time
import zipfile
from datetime import datetime
from pathlib import Path

logger = logging.getLogger("uvicorn.error")

BACKUP_INTERVAL_SEC = 24 * 3600     # tối thiểu 1 bản / ngày
CHECK_EVERY_SEC = 30 * 60           # 30 phút kiểm tra 1 lần
KEEP_BACKUPS = 14                   # giữ 14 bản gần nhất

_lock = threading.Lock()


class BackupService:
    def __init__(self, data_file: Path, users_dir: Path, default_dir: Path) -> None:
        self.data_file = Path(data_file)
        self.users_dir = Path(users_dir)
        env_dir = os.environ.get("BACKUP_DIR", "").strip()
        self.backup_dir = Path(env_dir) if env_dir else Path(default_dir)
        self._thread: threading.Thread | None = None
        self._stop = threading.Event()

    # ---------- tiện ích ----------
    def _zips(self) -> list[Path]:
        if not self.backup_dir.is_dir():
            return []
        return sorted(self.backup_dir.glob("datastore-*.zip"), key=lambda p: p.stat().st_mtime)

    def latest(self) -> Path | None:
        zips = self._zips()
        return zips[-1] if zips else None

    # ---------- tạo bản sao lưu ----------
    def run_backup(self, reason: str = "auto") -> Path | None:
        with _lock:
            try:
                self.backup_dir.mkdir(parents=True, exist_ok=True)
                stamp = datetime.now().strftime("%Y%m%d-%H%M%S")
                target = self.backup_dir / f"datastore-{stamp}.zip"
                tmp = target.with_suffix(".tmp")
                with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as zf:
                    if self.data_file.is_file():
                        zf.write(self.data_file, "data.json")
                    if self.users_dir.is_dir():
                        for f in self.users_dir.rglob("user_data.json"):
                            zf.write(f, f"Datausers/{f.relative_to(self.users_dir).as_posix()}")
                    zf.writestr("BACKUP_INFO.txt", f"reason={reason}\ncreated={datetime.now().isoformat()}\n")
                os.replace(tmp, target)
                self._rotate()
                logger.info("Đã sao lưu dữ liệu (%s): %s", reason, target)
                return target
            except Exception:  # không để lỗi sao lưu làm sập server
                logger.exception("Sao lưu dữ liệu thất bại")
                return None

    def _rotate(self) -> None:
        zips = self._zips()
        for old in zips[:-KEEP_BACKUPS]:
            try:
                old.unlink()
            except OSError:
                pass

    def maybe_backup(self) -> None:
        last = self.latest()
        if last is None or time.time() - last.stat().st_mtime >= BACKUP_INTERVAL_SEC:
            self.run_backup("daily")

    # ---------- khôi phục ----------
    def restore_latest(self) -> bool:
        """Khôi phục data.json từ bản sao lưu gần nhất (giữ lại bản hỏng để tham khảo)."""
        with _lock:
            for z in reversed(self._zips()):
                try:
                    with zipfile.ZipFile(z) as zf:
                        if "data.json" not in zf.namelist():
                            continue
                        raw = zf.read("data.json")
                    import json
                    json.loads(raw.decode("utf-8"))      # chỉ khôi phục khi bản sao lưu hợp lệ
                    if self.data_file.is_file():
                        broken = self.data_file.with_name(f"data.corrupt-{datetime.now():%Y%m%d-%H%M%S}.json")
                        try:
                            os.replace(self.data_file, broken)
                        except OSError:
                            pass
                    tmp = self.data_file.with_suffix(".restore.tmp")
                    tmp.write_bytes(raw)
                    os.replace(tmp, self.data_file)
                    logger.warning("Đã khôi phục data.json từ bản sao lưu: %s", z)
                    return True
                except Exception:
                    logger.exception("Không đọc được bản sao lưu %s", z)
            return False

    # ---------- luồng nền ----------
    def start(self) -> None:
        if self._thread and self._thread.is_alive():
            return

        def loop() -> None:
            self.maybe_backup()
            while not self._stop.wait(CHECK_EVERY_SEC):
                self.maybe_backup()

        self._thread = threading.Thread(target=loop, name="backup-service", daemon=True)
        self._thread.start()

    def stop(self) -> None:
        self._stop.set()
