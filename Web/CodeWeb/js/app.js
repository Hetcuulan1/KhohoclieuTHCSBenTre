/* Lucian UX/UI Prompt #219 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#219 */
/* Lucian UX/UI Prompt #321 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#321 */
/* Lucian UX/UI Prompt #208 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#208 */
/* Lucian UX/UI Prompt #269 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#269 */
/* Lucian UX/UI Prompt #270 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#270 */
/* app.js - tiện ích dùng chung cho Auth / ThueIn / Settings / AdminDashboard */
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];

// Bọc localStorage: không làm vỡ trang khi dữ liệu hỏng hoặc bị chặn

/* ---- Quản lý Giao diện Sáng / Tối (Light / Dark Mode) + Lucian #219 Circular-reveal ---- */
const Theme = (() => {
  const getTheme = () => {
    try {
      return localStorage.getItem("siteTheme") || "dark";
    } catch {
      return "dark";
    }
  };
  const setTheme = (mode) => {
    const t = mode === "light" ? "light" : "dark";
    try {
      localStorage.setItem("siteTheme", t);
    } catch {}
    document.documentElement.dataset.theme = t;
    document.documentElement.style.colorScheme = t;
    const meta = document.querySelector('meta[name="color-scheme"]');
    if (meta) meta.content = t;
    window.dispatchEvent(new CustomEvent("themechange", { detail: { theme: t } }));
  };
  const toggleWithReveal = (origin) => {
    const next = getTheme() === "light" ? "dark" : "light";
    const rm = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const perfOn = document.documentElement.dataset.perf === "on";
    if (rm || perfOn) {
      setTheme(next);
      return next;
    }
    let cx = window.innerWidth - 36;
    let cy = 36;
    if (origin && typeof origin.getBoundingClientRect === "function") {
      const r = origin.getBoundingClientRect();
      cx = r.left + r.width / 2;
      cy = r.top + r.height / 2;
    } else if (origin && typeof origin.clientX === "number" && (origin.clientX || origin.clientY)) {
      cx = origin.clientX;
      cy = origin.clientY;
    }
    const maxR = Math.hypot(Math.max(cx, window.innerWidth - cx), Math.max(cy, window.innerHeight - cy));
    document.documentElement.style.setProperty("--u219-cx", cx + "px");
    document.documentElement.style.setProperty("--u219-cy", cy + "px");
    document.documentElement.style.setProperty("--u219-r", maxR + "px");

    if (typeof document.startViewTransition === "function") {
      const vt = document.startViewTransition(() => setTheme(next));
      vt.ready.then(() => {
        document.documentElement.animate(
          { clipPath: [`circle(0px at ${cx}px ${cy}px)`, `circle(${maxR}px at ${cx}px ${cy}px)`] },
          { duration: 700, easing: "cubic-bezier(.65,0,.35,1)", pseudoElement: "::view-transition-new(root)" }
        );
      }).catch(() => {});
    } else {
      // Fallback circular veil khi trình duyệt không hỗ trợ View Transitions API
      const veil = document.createElement("div");
      veil.className = "u219-veil";
      veil.style.setProperty("--u219-cx", cx + "px");
      veil.style.setProperty("--u219-cy", cy + "px");
      veil.style.setProperty("--u219-r", maxR + "px");
      veil.style.background = next === "dark" ? "#0d0e14" : "#f7f7fa";
      document.body.appendChild(veil);
      requestAnimationFrame(() => veil.classList.add("is-expand"));
      setTimeout(() => {
        setTheme(next);
        veil.classList.add("is-fade");
        setTimeout(() => veil.remove(), 260);
      }, 420);
    }
    return next;
  };
  // Áp dụng ngay khi khởi tạo script
  setTheme(getTheme());
  return {
    get: getTheme,
    set: setTheme,
    isLight: () => getTheme() === "light",
    toggle: () => {
      const next = getTheme() === "light" ? "dark" : "light";
      setTheme(next);
      return next;
    },
    toggleWithReveal
  };
})();
window.Theme = Theme;
const store = {
  get(key, fallback) {
    try { const v = JSON.parse(localStorage.getItem(key)); return v ?? fallback; }
    catch { return fallback; }
  },
  set(key, value) {
    try { localStorage.setItem(key, JSON.stringify(value)); return true; }
    catch { return false; }
  },
};

{ const u = store.get("currentUser", null); if (u && !u.token) localStorage.removeItem("currentUser"); }

/* ---- Thiết bị & Chế độ tối ưu hiệu năng (Performance Mode) ----
   - Nhận diện Điện thoại / Máy tính -> html[data-device="mobile|desktop"]
   - html[data-perf="on|off"]: "on" tắt blur, acrylic, shadow và toàn bộ animation (xem pages.css)
   - store "perfMode": true/false = người dùng tự chọn; chưa có = tự động (bật trên điện thoại / máy yếu) */
const Device = (() => {
  const nav = navigator;
  const uaMobile = nav.userAgentData && typeof nav.userAgentData.mobile === "boolean"
    ? nav.userAgentData.mobile
    : /Android|iPhone|iPad|iPod|Mobile|Opera Mini|IEMobile/i.test(nav.userAgent || "");
  const touchOnly = matchMedia("(pointer: coarse)").matches && !matchMedia("(hover: hover)").matches;
  const isMobile = Boolean(uaMobile || touchOnly);
  const lowEnd = (nav.deviceMemory && nav.deviceMemory <= 2) || (nav.hardwareConcurrency && nav.hardwareConcurrency <= 2);
  const autoPerf = Boolean(isMobile || lowEnd);
  const choice = () => { const v = store.get("perfMode", null); return typeof v === "boolean" ? v : null; };
  const perfOn = () => { const c = choice(); return c === null ? autoPerf : c; };
  const apply = () => {
    const root = document.documentElement;
    root.dataset.device = isMobile ? "mobile" : "desktop";
    root.dataset.perf = perfOn() ? "on" : "off";
  };
  apply();
  return {
    isMobile, lowEnd, autoPerf, apply, perfOn, choice,
    label: isMobile ? "Điện thoại / Máy tính bảng" : "Máy tính (PC / Laptop)",
    setPerf(on) {
      if (on === null) {
        localStorage.removeItem("perfMode");
        /* intro auto-skipped removed */
      } else {
        store.set("perfMode", Boolean(on));
        /* intro auto-skipped removed */
      }
      apply();
    },
  };
})();
// Thời lượng animation: 0 khi bật Performance Mode hoặc người dùng chọn giảm chuyển động
const isPerf = () => document.documentElement.dataset.perf === "on" || matchMedia("(prefers-reduced-motion: reduce)").matches;
const dur = (ms) => (isPerf() ? 0 : ms);

// Đơn giá mặc định (đồng/bản)

const PRICES = { NB: 1000, CS: 1500 };

/**
 * Hàm helper tự động format số nguyên từ API bảng giá sang định dạng tiền tệ (ví dụ 1000 -> 1.000 đ)
 * @param {number|string} value - Giá trị cần format
 * @returns {string} Chuỗi định dạng tiền tệ VND (ví dụ: 1.000 đ)
 */
function formatVND(value) {
  const n = parseInt(value, 10);
  if (isNaN(n) || n == null) return "0 đ";
  return n.toLocaleString("vi-VN") + " đ";
}
window.formatVND = formatVND;
const fmt = formatVND;

// Bảng ánh xạ môn học và phân loại sang biến giá tương ứng trong price_config.txt
const PRICE_MAP = {
  "Toán": "Toan", "Văn": "Van", "Anh": "Anh",
  "Lý": { CS: "LyCS", NB: "LyNB" },
  "Hóa": { CS: "HoaCS", NB: "HoaNB" },
  "Sinh": { CS: "SinhCS", NB: "SinhNB" },
  "Sử": { CS: "SuCS", NB: "SuNB" },
  "Địa": { CS: "DiaCS", NB: "DiaNB" },
  "Công nghệ": { CS: "CnCS", NB: "CnNB" },
  "GDCD": { CS: "GdCS", NB: "GdNB" },
  "Tin học": { CS: "TinCS", NB: "TinNB" }
};
let dynamicPrices = {};

function getSubjectPrice(subject, type = "NB") {
  const m = PRICE_MAP[subject];
  const key = typeof m === "object" ? m[type] : m;
  if (key && dynamicPrices[key] != null && dynamicPrices[key] > 0) {
    return dynamicPrices[key];
  }
  return PRICES[type] || 1000;
}
window.getSubjectPrice = getSubjectPrice;
window.dynamicPrices = dynamicPrices;

// Tải bảng giá thời gian thực từ API
async function loadDynamicPrices() {
  try {
    const res = await api("/api/prices");
    if (res && res.prices) {
      dynamicPrices = res.prices;
      window.dynamicPrices = res.prices;
    }
  } catch (e) {
    // Không chặn giao diện nếu offline
  }
}
loadDynamicPrices();

// Tạo phần tử an toàn (dùng textContent, chống chèn HTML từ dữ liệu người dùng)
function h(tag, cls, text) {
  const el = document.createElement(tag);
  if (cls) el.className = cls;
  if (text != null) el.textContent = text;
  return el;
}

// Nút tăng/giảm: <button data-step="1|-1"> đứng cạnh <input type="number">
document.addEventListener("click", (e) => {
  const btn = e.target.closest(".stepper button[data-step]");
  if (!btn) return;
  const input = btn.parentElement ? btn.parentElement.querySelector("input") : null;
  if (!input) return;
  const min = input.min === "" ? -Infinity : +input.min;
  const max = input.max === "" ? Infinity : +input.max;
  input.value = Math.min(max, Math.max(min, (parseInt(input.value, 10) || 0) + +btn.dataset.step));
  input.dispatchEvent(new Event("input", { bubbles: true }));
});

// Kiểm tra trạng thái đăng nhập
function isUserLoggedIn() {
  const u = store.get("currentUser", null);
  return Boolean(u && (u.username || u.token));
}

// Hiệu ứng Fluent Reveal Glow: cập nhật tọa độ con trỏ (--mx, --my) trên các khung kính mờ Mica
document.addEventListener("pointermove", (e) => {
  const el = e.target && e.target.closest
    ? e.target.closest(".card, .destination, .o-block, .item, .s-row:not(.head), .setting, .file-card, .a-card, .summary, .tile, .win-dialog, .code-dialog")
    : null;
  if (!el) return;
  const r = el.getBoundingClientRect();
  el.style.setProperty("--mx", `${(e.clientX - r.left).toFixed(0)}px`);
  el.style.setProperty("--my", `${(e.clientY - r.top).toFixed(0)}px`);
}, { passive: true });

// Hộp thoại phong cách Windows dùng chung (giữ design cũ + thanh tiến trình thời gian đếm lùi tự đóng mượt mà)
function showWinDialog({
  title = "Thông báo",
  desc = "",
  icon,
  type,
  okText = "Đồng ý",
  cancelText = "",
  dangerOk = false,
  autoCloseMs,
  onOk = null,
  onCancel = null,
} = {}) {
  const old = $(".win-dialog-overlay");
  if (old) old.remove();

  const rawIcon = icon || type || "error";
  const normIcon = (rawIcon === "warn" || rawIcon === "warning") ? "warning" : (rawIcon === "info" ? "info" : "error");
  // Mặc định bật thanh tiến trình tự đóng 6.5s cho các pop-up thông báo 1 nút (trừ khi truyền autoCloseMs: 0)
  const durationMs = autoCloseMs !== undefined ? autoCloseMs : (cancelText ? 0 : 6500);

  const overlay = h("div", "win-dialog-overlay");

  const dialog = h("div", "win-dialog");

  const titlebar = h("div", "win-dialog-titlebar");
  const appTitle = h("span", "win-dialog-apptitle", "Kho Học Liệu & Thuê In");
  const closeBtn = h("button", "win-dialog-close-btn", "✕");
  closeBtn.type = "button";
  closeBtn.setAttribute("aria-label", "Đóng");
  titlebar.append(appTitle, closeBtn);

  const body = h("div", "win-dialog-body");
  const iconWrap = h("div", "win-dialog-icon");
  if (normIcon === "warning") {
    iconWrap.innerHTML = `

      <svg viewBox="0 0 32 32" width="36" height="36" fill="none" aria-hidden="true">

        <circle cx="16" cy="16" r="15" fill="#D88B00"/>

        <path d="M16 9v9M16 22.5h.01" stroke="#FFFFFF" stroke-width="2.8" stroke-linecap="round"/>

      </svg>`;
  } else if (normIcon === "info") {
    iconWrap.innerHTML = `

      <svg viewBox="0 0 32 32" width="36" height="36" fill="none" aria-hidden="true">

        <circle cx="16" cy="16" r="15" fill="#0067C0"/>

        <path d="M16 14v9M16 9.5h.01" stroke="#FFFFFF" stroke-width="2.8" stroke-linecap="round"/>

      </svg>`;
  } else {
    iconWrap.innerHTML = `

      <svg viewBox="0 0 32 32" width="36" height="36" fill="none" aria-hidden="true">

        <circle cx="16" cy="16" r="15" fill="#C42B1C"/>

        <path d="M10.5 10.5L21.5 21.5M21.5 10.5L10.5 21.5" stroke="#FFFFFF" stroke-width="2.6" stroke-linecap="round"/>

      </svg>`;
  }

  const textWrap = h("div", "win-dialog-text");
  const titleEl = h("div", "win-dialog-title", title);
  const desEl = h("div", "win-dialog-des", desc);
  textWrap.append(titleEl, desEl);
  body.append(iconWrap, textWrap);

  const footer = h("div", "win-dialog-footer");
  let timerNote = null;
  if (durationMs > 0) {
    timerNote = h("span", "win-dialog-timer-note", `Tự đóng sau ${Math.ceil(durationMs / 1000)}s`);
    footer.append(timerNote);
  }
  let cancelBtn = null;
  if (cancelText) {
    cancelBtn = h("button", "win-dialog-cancel-btn", cancelText);
    cancelBtn.type = "button";
    footer.append(cancelBtn);
  }
  const okBtn = h("button", "win-dialog-ok-btn" + (dangerOk ? " danger" : ""), okText);
  okBtn.type = "button";
  footer.append(okBtn);

  dialog.append(titlebar, body, footer);

  // Thanh tiến trình thời gian đếm lùi mượt mà (tạm dừng khi di chuột vào pop-up)
  let autoTimer = null;
  let tickTimer = null;
  let remainingMs = durationMs;
  let startedAt = performance.now();
  let progBar = null;

  const clearTimers = () => {
    if (autoTimer) { clearTimeout(autoTimer); autoTimer = null; }
    if (tickTimer) { clearInterval(tickTimer); tickTimer = null; }
  };

  if (durationMs > 0) {
    const progWrap = h("div", "win-dialog-progress");
    progBar = h("div", `win-dialog-progress-bar ${normIcon}`);
    progBar.style.animationDuration = `${durationMs}ms`;
    progWrap.append(progBar);
    dialog.append(progWrap);

    const startCountdown = () => {
      startedAt = performance.now();
      if (progBar) progBar.classList.remove("paused");
      autoTimer = setTimeout(() => {
        close();
        if (onCancel) onCancel();
      }, remainingMs);
      tickTimer = setInterval(() => {
        const left = Math.max(0, remainingMs - (performance.now() - startedAt));
        if (timerNote) timerNote.textContent = `Tự đóng sau ${Math.max(1, Math.ceil(left / 1000))}s`;
      }, 200);
    };

    const pauseCountdown = () => {
      if (!autoTimer) return;
      remainingMs = Math.max(200, remainingMs - (performance.now() - startedAt));
      clearTimers();
      if (progBar) progBar.classList.add("paused");
      if (timerNote) timerNote.textContent = "Đã tạm dừng đếm lùi";
    };

    dialog.addEventListener("pointerenter", pauseCountdown);
    dialog.addEventListener("pointerleave", startCountdown);
    startCountdown();
  }

  overlay.append(dialog);

  document.body.append(overlay);

  const close = () => {
    clearTimers();
    window.removeEventListener("keydown", onKey);
    dialog.classList.add("out");
    setTimeout(() => overlay.remove(), 160);
  };

  const handleCancel = () => {
    close();
    if (onCancel) onCancel();
  };

  closeBtn.addEventListener("click", handleCancel);
  if (cancelBtn) cancelBtn.addEventListener("click", handleCancel);
  overlay.addEventListener("click", (e) => { if (e.target === overlay) handleCancel(); });
  const onKey = (e) => {
    if (e.key === "Escape") handleCancel();
    else if (e.key === "Enter") okBtn.click();
  };
  window.addEventListener("keydown", onKey);

  okBtn.addEventListener("click", () => {
    close();
    if (onOk) onOk();
  });
  okBtn.focus();
}

// Hộp thoại phong cách Windows khi chưa đăng nhập
function showAuthRequiredDialog(redirectUrl = "/dang-nhap") {
  showWinDialog({
    title: "Hiện không thể thao tác",
    desc: "Vui lòng đăng nhập để mở tính năng này.",
    icon: "error",
    okText: "Đồng ý",
    autoCloseMs: 6000,
    onOk: () => { location.href = redirectUrl; },
  });
}

// Chặn truy cập vào trang Thuê in khi chưa đăng nhập
document.addEventListener("click", (e) => {
  const link = e.target.closest('a[href="/thue-in"], a[href="/ThueIn.html"], a[href="ThueIn.html"]');
  if (link && !isUserLoggedIn()) {
    e.preventDefault();
    showAuthRequiredDialog();
  }
});

/* ---- Phase 3: gọi API, hộp thoại nhập mã ---- */

const fmtDate = (iso) => new Date(iso).toLocaleString("vi-VN");

// Gọi API, luôn ném Error có thông báo tiếng Việt (err.status = mã HTTP)
const authHeader = () => { const u = store.get("currentUser", null); return u && u.token ? { "X-Auth-Token": u.token } : {}; };
async function api(path, options = {}) {
  options = { ...options, headers: { "ngrok-skip-browser-warning": "true", ...authHeader(), ...(options.headers || {}) } };
  let res;
  try { res = await fetch(path, options); }
  catch { throw new Error("Không kết nối được máy chủ. Vui lòng kiểm tra lại server.py (cổng 5500) hoặc mạng."); }
  let body = null;
  try { body = await res.json(); } catch { /* không phải JSON */ }
  if (!res.ok) {
    const d = body && body.detail;
    let msg = "";
    if (typeof d === "string") {
      msg = d;
    } else if (d && typeof d === "object" && !Array.isArray(d) && d.message) {
      msg = d.message;
    } else if (Array.isArray(d) && d.length > 0) {
      const first = d[0];
      const field = Array.isArray(first.loc) ? first.loc[first.loc.length - 1] : "";
      const fieldNames = {
        username: "Tên tài khoản",
        fullname: "Họ tên",
        grade: "Khối lớp",
        class_no: "Số thứ tự lớp",
        email: "Email",
        phone: "Số điện thoại",
        password: "Mật khẩu",
        passcode: "Passcode",
        code: "Mã",
      };
      const label = fieldNames[field] || field || "Thông tin";
      if (first.type === "string_pattern_mismatch") {
        if (field === "username") msg = "Tên tài khoản gồm 3-30 ký tự (chữ cái, số, dấu ., -, _ hoặc tiếng Việt).";
        else if (field === "passcode") msg = "Passcode phải gồm từ 4 đến 8 chữ số.";
        else if (field === "email") msg = "Định dạng email không hợp lệ.";
        else if (field === "phone") msg = "Số điện thoại không hợp lệ (8-15 chữ số).";
        else msg = `${label} không đúng định dạng.`;
      } else if (first.type === "string_too_short") {
        msg = `${label} quá ngắn (tối thiểu ${first.ctx?.min_length || 1} ký tự).`;
      } else if (first.type === "string_too_long") {
        msg = `${label} quá dài (tối đa ${first.ctx?.max_length || 100} ký tự).`;
      } else if (first.type === "missing") {
        msg = `Vui lòng nhập ${label.toLowerCase()}.`;
      } else {
        msg = first.msg ? `${label}: ${first.msg}` : "Dữ liệu không hợp lệ.";
      }
    }
    if (!msg) {
      if (res.status === 401) msg = "Mật khẩu hoặc mã xác thực không đúng.";
      else if (res.status === 403) msg = "Bạn không có quyền thực hiện thao tác này.";
      else if (res.status === 404) msg = "Không tìm thấy dữ liệu hoặc API.";
      else if (res.status === 409) msg = "Tên tài khoản hoặc email đã tồn tại.";
      else if (res.status >= 500) msg = "Máy chủ gặp sự cố xử lý (" + res.status + ").";
      else msg = "Dữ liệu không hợp lệ (mã lỗi " + res.status + ").";
    }
    const err = new Error(msg);
    err.status = res.status;
    err.detail = d;
    throw err;
  }
  return body;
}
const postJSON = (path, data) => api(path, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(data) });
const verifyCode = (scope) => async (code) => { await postJSON("/api/verify", { scope, code }); };

// Pop-up nhập mật khẩu. verify(code) ném lỗi nếu sai. Trả về true nếu xác thực thành công.
function askCode({ title, desc, verify }) {
  return new Promise((resolve) => {
    const dlg = h("dialog", "code-dialog"), form = h("form"), input = h("input"), msg = h("p", "form-msg");
    input.type = "password"; input.required = true; input.autocomplete = "off"; input.setAttribute("aria-label", "Mật khẩu");
    const cancel = h("button", "btn", "Hủy"), ok = h("button", "btn primary", "Xác nhận"), actions = h("div", "dlg-actions");
    cancel.type = "button"; ok.type = "submit";
    actions.append(cancel, ok);
    form.append(h("h2", null, title), h("p", "muted", desc), input, msg, actions);
    dlg.append(form);
    document.body.append(dlg);
    dlg.showModal();
    input.focus();
    const close = (value) => { dlg.close(); dlg.remove(); resolve(value); };
    cancel.addEventListener("click", () => close(false));
    dlg.addEventListener("cancel", (e) => { e.preventDefault(); close(false); });
    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      ok.disabled = true; msg.textContent = "";
      try { await verify(input.value.trim()); close(true); }
      catch (err) { msg.textContent = err.message; ok.disabled = false; input.select(); }
    });
  });
}

// Pop-up "Đóng góp ý kiến": nhập nội dung và gửi về hệ thống (POST /api/feedback). Trả về true nếu đã gửi.
function openFeedback() {
  return new Promise((resolve) => {
    const MAX = 2000;
    const dlg = h("dialog", "code-dialog feedback-dialog"), form = h("form"), msg = h("p", "form-msg");
    const area = h("textarea"), contact = h("input"), counter = h("small", "muted fb-count", `0/${MAX}`);
    area.maxLength = MAX; area.required = true; area.rows = 6; area.id = "fb-message";
    area.placeholder = "Bạn muốn góp ý điều gì? (lỗi gặp phải, tính năng mong muốn, cảm nhận khi dùng...)";
    contact.id = "fb-contact"; contact.maxLength = 120; contact.autocomplete = "off";
    contact.placeholder = "Email / số điện thoại để liên hệ lại (không bắt buộc)";
    const lblMsg = h("label", null, "Nội dung góp ý"), lblContact = h("label", null, "Thông tin liên hệ");
    lblMsg.htmlFor = area.id; lblContact.htmlFor = contact.id;
    const f1 = h("div", "field"), f2 = h("div", "field");
    f1.append(lblMsg, area, counter); f2.append(lblContact, contact);
    const cancel = h("button", "btn", "Hủy"), ok = h("button", "btn primary", "Gửi góp ý"), actions = h("div", "dlg-actions");
    cancel.type = "button"; ok.type = "submit";
    actions.append(cancel, ok);
    form.append(h("h2", null, "Đóng góp ý kiến"), h("p", "muted", "Ý kiến của bạn sẽ được gửi trực tiếp về hệ thống để chúng tôi cải thiện."), f1, f2, msg, actions);
    dlg.append(form);
    document.body.append(dlg);
    dlg.showModal();
    area.focus();
    const close = (value) => { dlg.close(); dlg.remove(); resolve(value); };
    area.addEventListener("input", () => { counter.textContent = `${area.value.length}/${MAX}`; msg.textContent = ""; });
    cancel.addEventListener("click", () => close(false));
    dlg.addEventListener("cancel", (e) => { e.preventDefault(); close(false); });
    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      const text = area.value.trim();
      if (text.length < 3) { msg.className = "form-msg"; msg.textContent = "Vui lòng nhập nội dung góp ý (tối thiểu 3 ký tự)."; return; }
      ok.disabled = true; msg.className = "form-msg"; msg.textContent = "";
      try {
        await postJSON("/api/feedback", { message: text, contact: contact.value.trim(), page: (location.pathname.split("/").pop() || "").slice(0, 60) });
        close(true);
        showWinDialog({ title: "Đã gửi góp ý", desc: "Cảm ơn bạn đã đóng góp ý kiến cho Kho Học Liệu & Thuê In!", icon: "info", autoCloseMs: 4000 });
      } catch (err) { msg.textContent = err.message; ok.disabled = false; }
    });
  });
}

/* ---- Phase 5: viên thuốc dùng chung (tab + thanh điều hướng) ---- */
function pillState(pill) {
  const t = getComputedStyle(pill).transform;
  const m = new DOMMatrix(t === "none" ? undefined : t);
  return { x: m.m41, w: pill.offsetWidth * m.m11 };
}
async function morphPill(pill, target, duration = 380) {
  const { x, w } = pillState(pill), to = { x: target.offsetLeft, w: target.offsetWidth };
  pill.getAnimations().forEach((a) => a.cancel());
  pill.style.width = (w || to.w) + "px";
  pill.style.transform = `translateX(${x}px)`;
  if (!w) { pill.style.transform = `translateX(${to.x}px)`; return; }
  if (isPerf()) { pill.style.width = to.w + "px"; pill.style.transform = `translateX(${to.x}px)`; return; }
  const anim = pill.animate(
    [{ transform: `translateX(${x}px) scaleX(1)` }, { transform: `translateX(${to.x}px) scaleX(${to.w / w})` }],
    { duration, easing: "cubic-bezier(.4, 0, .1, 1)", fill: "forwards" });
  try { await anim.finished; } catch { return; }
  anim.cancel();
  pill.style.width = to.w + "px";
  pill.style.transform = `translateX(${to.x}px)`;
}

// Thanh điều hướng trên cùng: bấm sang trang khác thì viên thuốc chạy trước rồi mới chuyển trang
(function navPill() {
  const nav = $(".primary-nav");
  if (!nav) return;
  const cur = $("a[aria-current=page]", nav), pill = $(".nav-pill", nav) || h("span", "nav-pill");
  if (!pill.parentElement) nav.prepend(pill);
  const place = (instant = false) => {
    pill.style.display = cur ? "" : "none";
    if (!cur) return;
    if (instant) pill.style.transition = "none";
    pill.style.width = cur.offsetWidth + "px";
    pill.style.transform = `translateX(${cur.offsetLeft}px)`;
    if (instant) {
      void pill.offsetHeight;
      pill.style.transition = "";
    }
    nav.scrollLeft = cur.offsetLeft - (nav.clientWidth - cur.offsetWidth) / 2;
  };
  place(true);
  document.fonts && document.fonts.ready.then(() => place(true));
  addEventListener("resize", () => place(true));
  addEventListener("pageshow", (e) => { if (e.persisted) place(true); });
  nav.addEventListener("click", async (e) => {
    const a = e.target.closest("a[href]");
    if (!a || a === cur || a.getAttribute("href") === "#" || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || e.button !== 0) return;
    const href = a.getAttribute("href") || "";
    if ((href === "/thue-in" || href === "ThueIn.html" || href === "/ThueIn.html" || href.endsWith("/ThueIn.html")) && !isUserLoggedIn()) {
      e.preventDefault();
      showAuthRequiredDialog();
      return;
    }
    if (isPerf()) return;
    e.preventDefault();
    if (cur) cur.removeAttribute("aria-current");
    a.setAttribute("aria-current", "page");
    pill.style.display = "";
    pill.style.width = a.offsetWidth + "px";
    pill.style.transform = `translateX(${a.offsetLeft}px)`;
    await new Promise((r) => setTimeout(r, 220));
    location.href = a.href;
  });
})();

/* ---- Phase 6: đơn in (3 khung), nhóm theo ngày, cập nhật trực tiếp, tab, đổi mật khẩu ---- */
const STATUS = { pending: "Đang xử lý", done: "Đã hoàn thành" };
const TYPES = { NB: "Nguyên bản", CS: "Chỉnh sửa" };
const pad2 = (n) => String(n).padStart(2, "0");
const fmtDay = (iso) => { const d = new Date(iso); return `${pad2(d.getDate())}/${pad2(d.getMonth() + 1)}/${d.getFullYear()}`; };

// Toán / Văn / Anh chỉ có bản Nguyên bản: không hiển thị lựa chọn "Nguyên bản / Chỉnh sửa" cho 3 môn này
const NO_TYPE_SUBJECTS = new Set(["Toán", "Văn", "Anh"]);
const hasTypeChoice = (subject) => !NO_TYPE_SUBJECTS.has(subject);
// Nhãn loại file trong dòng mô tả (rỗng nếu môn không có lựa chọn loại và là bản gốc)
const typeLabel = (subject, type) => (!hasTypeChoice(subject) && type !== "CS" ? "" : TYPES[type] || "");

// Hiệu ứng khung xương (Skeleton Loading Demo) khi tải danh sách đơn / tài liệu / hồ sơ hoặc đổi tab
function renderSkeleton(box, { type = "orders", count = 2 } = {}) {
  if (!box) return;
  box.replaceChildren();
  const wrap = h("div", "sk-wrap");
  const bone = (cls) => h("div", `sk-bone ${cls}`);

  if (type === "files") {
    for (let i = 0; i < count; i++) {
      const row = h("div", "sk-file-item");
      const left = h("div", "sk-row left");
      left.style.flex = "1";
      left.append(bone("sk-circle"), bone(`sk-line ${i % 2 === 0 ? "sk-w50" : "sk-w65"}`));
      const right = h("div", "sk-row");
      right.append(bone("sk-btn"), bone("sk-btn"));
      row.append(left, right);
      wrap.append(row);
    }
  } else if (type === "users") {
    for (let i = 0; i < count; i++) {
      const row = h("div", "a-card");
      row.append(bone(`sk-line ${i % 2 === 0 ? "sk-w40" : "sk-w50"}`), bone("sk-btn"));
      wrap.append(row);
    }
  } else if (type === "profile") {
    const idCard = h("div", "sk-block");
    const r1 = h("div", "sk-row left");
    const col = h("div", "sk-wrap");
    col.style.flex = "1";
    col.append(bone("sk-line lg sk-w50"), bone("sk-line sk-w65"), bone("sk-line sm sk-w40"));
    r1.append(bone("sk-circle lg"), col);
    idCard.append(r1);
    const tiles = h("div", "stat-tiles");
    for (let k = 0; k < 4; k++) {
      const t = h("div", "tile");
      t.append(bone("sk-line sm sk-w65"), bone("sk-line lg sk-w80"));
      tiles.append(t);
    }
    const formSk = h("div", "sk-block");
    formSk.append(bone("sk-line sk-w40"), bone("sk-line lg"), bone("sk-line lg"), bone("sk-line lg"));
    wrap.append(idCard, tiles, formSk);
  } else {
    // Mặc định: khung xương 3 khối giống hệt thẻ đơn in (.o-card)
    for (let i = 0; i < count; i++) {
      const card = h("article", "sk-order-card");
      const b1 = h("section", "sk-block");
      const top = h("div", "sk-row left");
      top.append(bone("sk-line lg sk-w30"), bone("sk-pill"));
      b1.append(top, bone("sk-line sk-w65"), bone("sk-line sm sk-w40"));

      const b2 = h("section", "sk-block");

      b2.append(bone("sk-line sm sk-w30"), bone("sk-line sk-w80"), bone("sk-line sk-w50"));

      const b3 = h("section", "sk-block");
      const act = h("div", "sk-row left");
      act.append(bone("sk-btn"), bone("sk-btn"));
      b3.append(bone("sk-line lg sk-w40"), act);

      card.append(b1, b2, b3);
      wrap.append(card);
    }
  }
  box.append(wrap);
}

// Vẽ danh sách đơn, mỗi ngày cách nhau bằng đường kẻ có ghi ngày tháng (orders đã sắp mới -> cũ)
function renderByDay(box, orders, cardFn, emptyText) {
  box.replaceChildren();
  if (!orders.length) return box.append(h("p", "muted sk-reveal", emptyText));
  let last = null;
  orders.forEach((o) => {
    const day = fmtDay(o.createdAt);
    if (day !== last) { box.append(h("div", "day-divider sk-reveal", day)); last = day; }
    box.append(cardFn(o));
  });
}

// Zalo Admin & helper sao chép / tóm tắt đơn in
const ADMIN_ZALO_PHONE = "0978033152";
const ADMIN_ZALO_URL = `https://zalo.me/${ADMIN_ZALO_PHONE}`;
window.ADMIN_ZALO_URL = ADMIN_ZALO_URL;

async function copyToClipboard(text) {
  const val = String(text || "");
  if (!val) return false;
  try {
    if (navigator.clipboard && navigator.clipboard.writeText) {
      await navigator.clipboard.writeText(val);
      return true;
    }
  } catch {}
  try {
    const ta = document.createElement("textarea");
    ta.value = val;
    ta.style.position = "fixed";
    ta.style.opacity = "0";
    document.body.appendChild(ta);
    ta.select();
    const ok = document.execCommand("copy");
    ta.remove();
    return !!ok;
  } catch {
    return false;
  }
}
window.copyToClipboard = copyToClipboard;

function formatOrderSummary(o) {
  if (!o) return "";
  const totalText = o.total != null ? fmt(o.total) : "Chờ báo giá theo số trang";
  const docParts = [];
  if (o.kind === "custom") {
    const names = (o.files || []).map((f) => f.name).filter(Boolean).join(", ");
    docParts.push(`Tài liệu riêng (${o.qty || 1} bản)${names ? `: ${names}` : ""}`);
  } else {
    (o.items || []).forEach((i) => {
      docParts.push(`${i.subject} × ${i.qty}${typeLabel(i.subject, i.type) ? ` (${typeLabel(i.subject, i.type)})` : ""}`);
    });
    if ((o.libFiles || []).length) {
      docParts.push(`Tệp từ kho: ${o.libFiles.join(", ")}`);
    }
  }
  return [
    `Xác nhận đơn in ${o.code}${o.forTomorrow ? " (Hẹn in ngày mai)" : ""}`,
    `Họ tên: ${o.name || ""} - Lớp ${o.cls || ""}`,
    docParts.length ? `Tài liệu: ${docParts.join("; ")}` : "",
    `Tổng tạm tính: ${totalText}`,
    o.note ? `Ghi chú: ${o.note}` : "",
  ].filter(Boolean).join("\n");
}
window.formatOrderSummary = formatOrderSummary;

// Thẻ đơn in tinh gọn (1 khung thống nhất kiểu Admin DB)
function orderCard(o, { admin = false, onDone, onDownload, onReorder, onEdit, onDelete } = {}) {
  const status = o.status === "done" ? "done" : "pending";
  const card = h("article", "o-card o-card-flat sk-reveal");

  // Header: Mã đơn + nút sao chép nhanh + Trạng thái (trái) | Thành tiền (phải)
  const top = h("div", "o-top");
  const headLeft = h("div", "o-head");
  const codeBtn = document.createElement("button");
  codeBtn.type = "button";
  codeBtn.className = "o-code-copy";
  codeBtn.title = `Sao chép mã đơn ${o.code}`;
  codeBtn.setAttribute("aria-label", `Sao chép mã đơn ${o.code}`);
  codeBtn.innerHTML = `<strong class="o-code">${o.code}</strong><svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><rect x="9" y="9" width="13" height="13" rx="2"/><path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"/></svg>`;
  codeBtn.addEventListener("click", async () => {
    const ok = await copyToClipboard(o.code);
    if (window.showToast) {
      window.showToast(ok ? `Đã sao chép mã đơn ${o.code}` : `Mã đơn: ${o.code}`, ok ? "success" : "info");
    }
  });
  headLeft.append(codeBtn, h("span", `badge ${status}`, STATUS[status]));
  if (o.forTomorrow) headLeft.append(h("span", "badge tomorrow", "Hẹn mai"));

  const totalText = o.total == null ? "Chờ báo giá" : fmt(o.total);
  const priceEl = h("strong", "o-price" + (o.total == null ? " is-wait" : ""), totalText);
  top.append(headLeft, priceEl);

  // Meta: 1 dòng gọn thông tin người đặt + thời gian
  const whoParts = [o.name, o.cls ? `Lớp ${o.cls}` : ""].filter(Boolean).join(" · ");
  const userTag = o.username ? ` (@${o.username}${o.userId ? ` · ${o.userId}` : ""})` : "";
  const timePart = o.doneAt
    ? `${fmtDate(o.createdAt)} → Xong ${fmtDate(o.doneAt)}`
    : fmtDate(o.createdAt);
  const metaLine = h("div", "o-meta muted", `${whoParts}${userTag} · ${timePart}`);

  // Tiến trình 1 dòng gọn (tối giản thay cho hộp stepper cồng kềnh)
  const isReady = status === "done" || o.ready || (o.step && Number(o.step) >= 2);
  const prog = h("div", "o-progress" + (isReady ? " is-done" : ""));
  prog.setAttribute("aria-label", isReady ? "Đã hoàn thành / Sẵn sàng nhận" : "Đã tiếp nhận, đang chờ in");
  prog.innerHTML = isReady
    ? '<span class="o-prog-dot is-done"></span><span>Đã tiếp nhận</span><span class="o-prog-sep">→</span><span class="o-prog-end is-done">✓ Sẵn sàng nhận</span>'
    : '<span class="o-prog-dot is-cur"></span><span>Đã tiếp nhận</span><span class="o-prog-sep">→</span><span class="o-prog-end">Chờ in</span>';

  // Chi tiết tài liệu
  const itemsBox = h("div", "o-items");
  if (o.kind === "custom") {
    itemsBox.append(h("div", "o-item-line", `Tài liệu in riêng · ${o.qty} bản`));
    (o.files || []).forEach((f, i) => {
      const row = h("div", "o-file");
      row.append(h("span", null, `${f.name} (${(f.size / 1024).toFixed(1)} KB)`));
      if (onDownload) {
        const b = h("button", "link-btn", "Tải về");
        b.type = "button";
        b.addEventListener("click", () => onDownload(o, i, f));
        row.append(b);
      }
      itemsBox.append(row);
    });
  } else {
    (o.items || []).forEach((i) => {
      itemsBox.append(h("div", "o-item-line", [`${i.subject} · ${i.qty} bản`, typeLabel(i.subject, i.type), fmt(i.qty * i.price)].filter(Boolean).join(" · ")));
    });
    if ((o.libFiles || []).length) {
      itemsBox.append(h("div", "o-item-line", `Tệp từ kho: ${o.libFiles.join(", ")}`));
    }
  }
  if (o.phao) itemsBox.append(h("div", "o-note-line", "In phao (font nhỏ, chia cột)"));
  if (o.note) itemsBox.append(h("div", "o-note-line muted", `Ghi chú: ${o.note}`));
  card.append(top, metaLine, prog, itemsBox);
  // Footer: Voucher / Actions (chỉ hiện khi có thông tin thêm hoặc nút thao tác)
  const actions = h("div", "o-actions");
  if (admin && status === "pending" && onDone) {
    const b = h("button", "btn sm cyan", "Hoàn thành");
    b.type = "button";
    b.addEventListener("click", () => onDone(o, b));
    actions.append(b);
  }
  if (!admin && status === "pending") {
    const zaloBtn = h("button", "btn sm o-zalo-btn", "Nhắn Zalo");
    zaloBtn.type = "button";
    zaloBtn.title = `Copy thông tin đơn ${o.code} & mở Zalo Admin`;
    zaloBtn.addEventListener("click", async () => {
      const ok = await copyToClipboard(formatOrderSummary(o));
      if (window.showToast) {
        window.showToast(ok ? `Đã copy thông tin đơn ${o.code}. Dán vào Zalo để xác nhận!` : `Mã đơn: ${o.code}`, ok ? "success" : "info", 4000);
      }
      window.open(ADMIN_ZALO_URL, "_blank", "noopener");
    });
    actions.append(zaloBtn);
  }
  if (onEdit && (admin || status === "pending")) {
    const editBtn = h("button", "btn sm edit-btn", "Chỉnh sửa");
    editBtn.type = "button";
    editBtn.addEventListener("click", () => onEdit(o));
    actions.append(editBtn);
  }
  if (onDelete && (admin || status === "pending")) {
    const delBtn = h("button", "btn sm danger del-btn", "Xoá");
    delBtn.type = "button";
    delBtn.addEventListener("click", () => onDelete(o));
    actions.append(delBtn);
  }
  if (onReorder) {
    const b = h("button", "btn sm", "In lại đơn");
    b.type = "button";
    b.addEventListener("click", () => onReorder(o));
    actions.append(b);
  }

  if (o.discount || actions.children.length) {
    const foot = h("div", "o-foot");
    const disc = o.discount
      ? h("div", "o-discount muted", `Tạm tính ${fmt(o.subtotal)} · Voucher −${fmt(o.discount)}`)
      : h("div", "o-discount");
    foot.append(disc);
    if (actions.children.length) foot.append(actions);
    card.append(foot);
  }

  return card;
}

const ALL_SUBJECTS = ["Toán", "Văn", "Anh", "Lý", "Hóa", "Sinh", "Sử", "Địa", "GDCD", "Công nghệ", "Tin học"];

// Xác nhận và xoá đơn in (hỗ trợ cả người dùng và Admin)
function confirmDeleteOrder(order, { admin = false, isAdmin = false, adminHeaders = {}, onDeleted } = {}) {
  const adm = admin || isAdmin;
  showWinDialog({
    title: `Xoá đơn ${order.code}`,
    desc: `Bạn có chắc chắn muốn xoá đơn ${order.code} của "${order.name}" không? Thao tác này không thể hoàn tác.`,
    icon: "warning",
    okText: "Xoá đơn",
    cancelText: "Hủy",
    dangerOk: true,
    onOk: async () => {
      try {
        const rawCode = order.code.replace(/^#/, "");
        const url = adm ? `/api/admin/orders/${rawCode}` : `/api/me/orders/${rawCode}`;
        await api(url, { method: "DELETE", headers: adminHeaders });
        if (onDeleted) onDeleted(order);
      } catch (err) {
        showWinDialog({ title: "Không thể xoá đơn", desc: err.message, icon: "error" });
      }
    },
  });
}

// Pop-up chỉnh sửa đơn có từng tab nhỏ dạng Expand / Collapse (Accordion)
function openEditOrderModal(initialOrder, {
  allEditableOrders = [],
  admin = false,
  isAdmin = false,
  adminHeaders = {},
  voucher = 0,
  devOn = false,
  onSaved = null,
  onDeleted = null,
} = {}) {
  const adm = admin || isAdmin;
  const old = $(".edit-order-overlay");
  if (old) old.remove();

  const ordersList = allEditableOrders.length ? allEditableOrders : [initialOrder];

  let currentOrder = ordersList.find((x) => x.code === initialOrder.code) || initialOrder;

  const overlay = h("div", "win-dialog-overlay edit-order-overlay");

  const modal = h("div", "win-dialog edit-order-modal");

  const titlebar = h("div", "win-dialog-titlebar");
  const appTitle = h("span", "win-dialog-apptitle", "Chỉnh sửa đơn in · Kho Học Liệu & Thuê In");
  const closeBtn = h("button", "win-dialog-close-btn", "✕");
  closeBtn.type = "button";
  titlebar.append(appTitle, closeBtn);

  const contentWrap = h("div", "edit-modal-content");

  const footer = h("div", "win-dialog-footer edit-modal-footer");

  modal.append(titlebar, contentWrap, footer);
  overlay.append(modal);
  document.body.append(overlay);

  const close = () => {
    modal.classList.add("out");
    setTimeout(() => overlay.remove(), 160);
  };
  closeBtn.addEventListener("click", close);
  overlay.addEventListener("click", (e) => { if (e.target === overlay) close(); });

  function renderOrderEditor(order) {
    currentOrder = order;
    contentWrap.replaceChildren();
    footer.replaceChildren();

    if (ordersList.length > 1) {
      const switcher = h("div", "edit-order-switcher");
      switcher.append(h("span", "switcher-label", "Chọn đơn cần sửa:"));
      const pills = h("div", "switcher-pills");
      ordersList.forEach((ord) => {
        const kindTag = ord.kind === "custom" ? "In riêng" : "Có sẵn";
        const b = h("button", "switcher-pill" + (ord.code === order.code ? " active" : ""), `${ord.code} (${kindTag})`);
        b.type = "button";
        b.addEventListener("click", () => renderOrderEditor(ord));
        pills.append(b);
      });
      switcher.append(pills);
      contentWrap.append(switcher);
    }

    const headRow = h("div", "edit-order-head");
    const kindName = order.kind === "custom" ? "Đơn tài liệu in riêng" : "Đơn tài liệu có sẵn";
    headRow.append(
      h("div", "edit-order-title", `${kindName} ${order.code}`),
      h("span", "muted", `Đặt lúc: ${fmtDate(order.createdAt)}`)
    );
    contentWrap.append(headRow);

    const accContainer = h("div", "acc-list");

    function makeAccTab(titleText, subtitleText, openByDefault = false) {
      const item = h("section", "acc-item" + (openByDefault ? " open" : ""));
      const header = h("button", "acc-header");
      header.type = "button";
      header.setAttribute("aria-expanded", String(openByDefault));
      const left = h("div", "acc-header-left");
      const tSpan = h("span", "acc-title", titleText);
      const subSpan = h("span", "acc-sub", subtitleText);
      left.append(tSpan, subSpan);
      const arrow = h("span", "acc-arrow", "▾");
      header.append(left, arrow);

      const bodyWrap = h("div", "acc-body-wrap");
      const bodyInner = h("div", "acc-body");
      bodyWrap.append(bodyInner);
      item.append(header, bodyWrap);

      header.addEventListener("click", () => {
        const isOpen = item.classList.toggle("open");
        header.setAttribute("aria-expanded", String(isOpen));
      });
      return { item, body: bodyInner, subSpan };
    }

    let editLibFiles = [...(order.libFiles || [])];
    let keptIndices = (order.files || []).map((_, idx) => idx);
    let newCustomFiles = [];
    const itemMap = {};
    (order.items || []).forEach((i) => { itemMap[i.subject] = { qty: i.qty, type: i.type }; });

    // TAB NHỎ 1: Tài liệu & Số lượng
    const tab1 = makeAccTab(
      "1. Tài liệu & Số lượng in",
      order.kind === "custom" ? `${(order.files || []).length} tệp · ${order.qty} bản` : `${(order.items || []).length} môn · ${editLibFiles.length} tệp kho`,
      true
    );

    const subjRows = [];

    let customQtyInput = null;

    if (order.kind === "general") {
      const sTable = h("div", "subjects edit-subjects");
      const sHead = h("div", "s-row head");
      sHead.innerHTML = "<span>Môn học</span><span>Số lượng</span><span>Loại file</span>";
      sTable.append(sHead);

      ALL_SUBJECTS.forEach((subj) => {
        const cur = itemMap[subj];
        const row = h("div", "s-row");
        row.dataset.subject = subj;
        const checked = cur && cur.qty > 0 ? "checked" : "";
        const val = cur ? cur.qty : 0;
        const tp = cur ? cur.type : "NB";
        row.innerHTML = `

          <label class="s-name"><input type="checkbox" ${checked}><span>${subj}</span></label>

          <div class="stepper">

            <button type="button" data-step="-1" aria-label="Giảm">−</button>

            <input type="number" min="0" max="99" value="${val}" aria-label="Số lượng ${subj}">

            <button type="button" data-step="1" aria-label="Tăng">+</button>

          </div>

          <select aria-label="Loại file ${subj}"${hasTypeChoice(subj) ? "" : " hidden"}>

            <option value="NB" ${tp === "NB" ? "selected" : ""}>Nguyên bản</option>

            <option value="CS" ${tp === "CS" ? "selected" : ""}>Chỉnh sửa</option>

          </select>`;
        sTable.append(row);
        subjRows.push(row);
      });

      sTable.addEventListener("change", (e) => {
        const row = e.target.closest(".s-row[data-subject]");
        if (!row) return;
        const box = $("input[type=checkbox]", row), qty = $("input[type=number]", row);
        if (e.target === box) qty.value = box.checked ? Math.max(1, parseInt(qty.value, 10) || 0) : 0;
        updateLiveSummary();
      });
      sTable.addEventListener("input", (e) => {
        if (e.target.type !== "number") return;
        const row = e.target.closest(".s-row[data-subject]");
        if (row) $("input[type=checkbox]", row).checked = (parseInt(e.target.value, 10) || 0) > 0;
        updateLiveSummary();
      });

      tab1.body.append(sTable);

      const libBox = h("div", "edit-lib-box");
      const renderEditLib = () => {
        libBox.replaceChildren();
        const queuedFromStore = store.get("printRequestFiles", []);
        if (editLibFiles.length || (Array.isArray(queuedFromStore) && queuedFromStore.length)) {
          libBox.append(h("div", "o-title", "Tệp từ Kho học liệu"));
          editLibFiles.forEach((fname, idx) => {
            const r = h("div", "o-file");
            const del = h("button", "link-btn", "Xóa");
            del.type = "button";
            del.addEventListener("click", () => { editLibFiles.splice(idx, 1); renderEditLib(); updateLiveSummary(); });
            r.append(h("span", null, fname), del);
            libBox.append(r);
          });
          if (Array.isArray(queuedFromStore)) {
            queuedFromStore.forEach((qf) => {
              if (qf && qf.name && !editLibFiles.includes(qf.name)) {
                const addBtn = h("button", "btn cyan sm-btn", `+ Thêm "${qf.name}" từ giỏ Kho học liệu`);
                addBtn.type = "button";
                addBtn.addEventListener("click", () => {
                  editLibFiles.push(qf.name);
                  renderEditLib();
                  updateLiveSummary();
                });
                libBox.append(addBtn);
              }
            });
          }
        }
      };
      renderEditLib();
      tab1.body.append(libBox);
    } else {
      const filesListWrap = h("div", "edit-custom-files");
      const filePicker = h("input");
      filePicker.type = "file";
      filePicker.accept = ".pdf,.doc,.docx";
      filePicker.multiple = true;
      filePicker.hidden = true;

      const renderCustomFilesList = () => {
        filesListWrap.replaceChildren();
        filesListWrap.append(h("div", "o-title", "Danh sách tệp đính kèm"));
        keptIndices.forEach((origIdx, pos) => {
          const f = (order.files || [])[origIdx];
          if (!f) return;
          const r = h("div", "o-file");
          const del = h("button", "link-btn", "Xóa tệp");
          del.type = "button";
          del.addEventListener("click", () => { keptIndices.splice(pos, 1); renderCustomFilesList(); updateLiveSummary(); });
          r.append(h("span", null, `📄 ${f.name} (${(f.size / 1024).toFixed(1)} KB)`), del);
          filesListWrap.append(r);
        });
        newCustomFiles.forEach((nf, pos) => {
          const r = h("div", "o-file");
          const del = h("button", "link-btn", "Xóa tệp mới");
          del.type = "button";
          del.addEventListener("click", () => { newCustomFiles.splice(pos, 1); renderCustomFilesList(); updateLiveSummary(); });
          r.append(h("span", null, `🆕 ${nf.name} (${(nf.size / 1024).toFixed(1)} KB)`), del);
          filesListWrap.append(r);
        });
        if (!keptIndices.length && !newCustomFiles.length) {
          filesListWrap.append(h("p", "muted", "Chưa có tệp nào. Vui lòng thêm ít nhất 1 tệp PDF/Word."));
        }
        const addFileBtn = h("button", "btn cyan sm-btn", "+ Thêm tệp (PDF, Word)");
        addFileBtn.type = "button";
        addFileBtn.addEventListener("click", () => filePicker.click());
        filesListWrap.append(addFileBtn);
      };

      filePicker.addEventListener("change", () => {
        for (const f of [...filePicker.files]) {
          if (!/\.(pdf|docx?)$/i.test(f.name)) continue;
          if (keptIndices.length + newCustomFiles.length < 10) newCustomFiles.push(f);
        }
        filePicker.value = "";
        renderCustomFilesList();
        updateLiveSummary();
      });

      renderCustomFilesList();

      const qtyField = h("div", "field edit-qty-field");
      qtyField.innerHTML = `

        <label>Số lượng bản in</label>

        <div class="stepper">

          <button type="button" data-step="-1" aria-label="Giảm">−</button>

          <input type="number" min="1" max="99" value="${order.qty || 1}" aria-label="Số lượng bản in">

          <button type="button" data-step="1" aria-label="Tăng">+</button>

        </div>`;
      customQtyInput = $("input", qtyField);
      customQtyInput.addEventListener("input", () => updateLiveSummary());

      tab1.body.append(filesListWrap, filePicker, qtyField);

    }

    // TAB NHỎ 2: Thông tin người nhận
    const tab2 = makeAccTab("2. Thông tin người nhận", `${order.name} · Lớp ${order.cls}`, false);
    const infoGrid = h("div", "info-grid");
    const nameField = h("div", "field"), nameInput = h("input");
    nameInput.value = order.name || "";
    nameField.append(h("label", null, "Họ tên"), nameInput);

    const clsField = h("div", "field"), clsInput = h("input");
    clsInput.value = order.cls || "";
    clsField.append(h("label", null, "Lớp"), clsInput);

    infoGrid.append(nameField, clsField);
    tab2.body.append(infoGrid);
    const updateTab2Sub = () => {
      tab2.subSpan.textContent = `${nameInput.value.trim() || "(Chưa nhập)"} · Lớp ${clsInput.value.trim() || "?"}`;
    };
    nameInput.addEventListener("input", updateTab2Sub);
    clsInput.addEventListener("input", updateTab2Sub);

    // TAB NHỎ 3: Yêu cầu riêng & Ghi chú
    const tab3 = makeAccTab("3. Yêu cầu riêng & Ghi chú", order.note ? order.note.slice(0, 36) : "Không có ghi chú", false);
    const noteField = h("div", "field"), noteInput = h("textarea");
    noteInput.value = order.note || "";
    noteInput.placeholder = "Yêu cầu riêng (in 2 mặt, bấm ghim, ghi chú thêm...)";
    noteField.append(h("label", null, "Ghi chú thêm"), noteInput);
    tab3.body.append(noteField);

    const phaoLabel = h("label", "phao-opt");
    phaoLabel.hidden = !(devOn || adm || order.phao);
    const phaoCheck = h("input");
    phaoCheck.type = "checkbox";
    phaoCheck.checked = Boolean(order.phao);
    phaoLabel.append(phaoCheck, h("span", null, "In phao (Font nhỏ, chia cột)"));
    tab3.body.append(phaoLabel);

    noteInput.addEventListener("input", () => {
      tab3.subSpan.textContent = noteInput.value.trim() ? noteInput.value.trim().slice(0, 36) : "Không có ghi chú";
    });

    // TAB NHỎ 4: Tóm tắt & Thành tiền
    const tab4 = makeAccTab("4. Tóm tắt & Thành tiền", order.total == null ? "Chờ báo giá" : fmt(order.total), false);
    const sumBox = h("div", "edit-sum-box");
    tab4.body.append(sumBox);

    function collectEditedGeneralItems() {
      return subjRows.flatMap((row) => {
        const qty = Math.max(0, parseInt($("input[type=number]", row).value, 10) || 0);
        if (!$("input[type=checkbox]", row).checked || !qty) return [];
        const type = $("select", row).value;
        return [{ subject: row.dataset.subject, qty, type, price: getSubjectPrice(row.dataset.subject, type) }];
      });
    }

    function updateLiveSummary() {
      sumBox.replaceChildren();
      if (order.kind === "general") {
        const items = collectEditedGeneralItems();
        items.forEach((i) => {
          const r = h("div", "sum-line");
          r.append(h("span", null, `${i.subject} × ${i.qty}${typeLabel(i.subject, i.type) ? ` (${typeLabel(i.subject, i.type)})` : ""}`), h("span", null, fmt(i.qty * i.price)));
          sumBox.append(r);
        });
        if (editLibFiles.length) {
          const r = h("div", "sum-line");
          r.append(h("span", null, `${editLibFiles.length} tệp từ Kho học liệu`), h("span", null, "chờ báo giá"));
          sumBox.append(r);
        }
        const subtotal = items.reduce((s, i) => s + i.qty * i.price, 0);
        const availVoucher = voucher + Math.floor((order.discount || 0) / 100);
        const discount = Math.min(availVoucher * 100, Math.floor(subtotal / 100) * 100);
        const total = subtotal - discount;
        if (discount) {
          const r = h("div", "sum-line");
          r.append(h("span", null, `Voucher (−${discount / 100})`), h("span", null, `−${fmt(discount)}`));
          sumBox.append(r);
        }
        const totRow = h("div", "total");
        totRow.append(h("span", null, "Thành tiền sau chỉnh sửa"), h("span", null, fmt(total)));
        sumBox.append(totRow);

        tab1.subSpan.textContent = `${items.length} môn · ${editLibFiles.length} tệp kho`;
        tab4.subSpan.textContent = fmt(total);
      } else {
        const totalFiles = keptIndices.length + newCustomFiles.length;
        const q = Math.max(1, parseInt(customQtyInput ? customQtyInput.value : order.qty, 10) || 1);
        sumBox.append(h("div", null, `Tổng số tệp: ${totalFiles} tệp · Số lượng in: ${q} bản`));
        sumBox.append(h("div", "o-sum", "Thành tiền: chờ báo giá"));
        tab1.subSpan.textContent = `${totalFiles} tệp · ${q} bản`;
        tab4.subSpan.textContent = "Chờ báo giá";
      }
    }
    updateLiveSummary();

    accContainer.append(tab1.item, tab2.item, tab3.item, tab4.item);

    contentWrap.append(accContainer);

    const errMsg = h("p", "form-msg");

    contentWrap.append(errMsg);

    const delBtn = h("button", "win-dialog-cancel-btn danger-outline", "🗑️ Xoá đơn này");
    delBtn.type = "button";
    delBtn.addEventListener("click", () => {
      close();
      confirmDeleteOrder(order, { admin: adm, adminHeaders, onDeleted });
    });

    const cancelBtn = h("button", "win-dialog-cancel-btn", "Đóng");
    cancelBtn.type = "button";
    cancelBtn.addEventListener("click", close);

    const saveBtn = h("button", "win-dialog-ok-btn", "💾 Lưu chỉnh sửa");
    saveBtn.type = "button";
    saveBtn.addEventListener("click", async () => {
      const name = nameInput.value.trim(), cls = clsInput.value.trim();
      if (!name || !cls) {
        errMsg.textContent = "Vui lòng nhập đầy đủ họ tên và lớp ở mục 2.";
        tab2.item.classList.add("open");
        return;
      }
      const rawCode = order.code.replace(/^#/, "");
      saveBtn.disabled = true;
      errMsg.textContent = "";
      try {
        let res;
        if (order.kind === "general") {
          const items = collectEditedGeneralItems();
          if (!items.length && !editLibFiles.length) {
            errMsg.textContent = "Đơn phải có ít nhất 1 môn học hoặc tệp từ kho ở mục 1.";
            tab1.item.classList.add("open");
            saveBtn.disabled = false;
            return;
          }
          const url = adm ? `/api/admin/orders/${rawCode}` : `/api/me/orders/${rawCode}`;
          res = await api(url, {
            method: "PUT",
            headers: { "Content-Type": "application/json", ...adminHeaders },
            body: JSON.stringify({
              name,
              cls,
              note: noteInput.value.trim(),
              phao: phaoCheck.checked,
              items: items.map(({ subject, qty, type }) => ({ subject, qty, type })),
              libFiles: editLibFiles,
            }),
          });
        } else {
          const totalFiles = keptIndices.length + newCustomFiles.length;
          if (!totalFiles) {
            errMsg.textContent = "Đơn in riêng phải có ít nhất 1 tệp PDF/Word ở mục 1.";
            tab1.item.classList.add("open");
            saveBtn.disabled = false;
            return;
          }
          const fd = new FormData();
          fd.append("name", name);
          fd.append("cls", cls);
          fd.append("qty", Math.max(1, parseInt(customQtyInput.value, 10) || 1));
          fd.append("note", noteInput.value.trim());
          fd.append("phao", phaoCheck.checked);
          fd.append("keep_indices", JSON.stringify(keptIndices));
          newCustomFiles.forEach((f) => fd.append("files", f, f.name));
          const url = adm ? `/api/admin/orders/${rawCode}/custom` : `/api/me/orders/${rawCode}/custom`;
          res = await api(url, { method: "PUT", headers: adminHeaders, body: fd });
        }
        close();
        if (onSaved) onSaved((res && res.order) || res);
      } catch (err) {
        errMsg.textContent = err.message;
        saveBtn.disabled = false;
      }
    });

    footer.append(delBtn, cancelBtn, saveBtn);

  }

  renderOrderEditor(currentOrder);

}

// Cập nhật trực tiếp: nghe WebSocket /ws của server, kèm tải lại định kỳ phòng khi WebSocket bị chặn
function onLive(cb) {
  const connect = () => {
    try {
      const ws = new WebSocket(`${location.protocol === "https:" ? "wss:" : "ws:"}//${location.host}/ws`);
      ws.addEventListener("message", (e) => {
        try {
          if (JSON.parse(e.data).type === "orders") {
            cb();
            if (store.get("dashOrderAlert", true) !== false && window.showToast) {
              window.showToast("Trạng thái đơn in vừa được cập nhật", "info");
            }
          }
        } catch { /* bỏ qua */ }
      });
      ws.addEventListener("close", () => setTimeout(connect, 3000));
    } catch { setTimeout(connect, 3000); }
  };
  if (location.host) connect();
  setInterval(() => { if (!document.hidden) cb(); }, 20000);
}

// Tab viên thuốc dùng chung. seg = <div class="seg"><span class="pill"></span><button role="tab">...</button>...</div>
function initSeg(seg, panels = [], start = 0, onSelect = () => {}) {
  const pill = $(".pill", seg), tabs = $$("[role=tab]", seg);
  let now = start;
  const place = () => { const t = tabs[now]; pill.style.width = t.offsetWidth + "px"; pill.style.transform = `translateX(${t.offsetLeft}px)`; };
  const mark = () => tabs.forEach((t, k) => { t.setAttribute("aria-selected", String(k === now)); t.tabIndex = k === now ? 0 : -1; });
  const run = (el, frames, opts) => el.animate(frames, opts).finished.catch(() => {});
  async function select(i) {
    if (i === now) return;
    const dir = i > now ? 1 : -1, out = panels[now], inn = panels[i];
    now = i; mark(); morphPill(pill, tabs[i]); onSelect(i);
    if (!out || !inn) return;
    await run(out, [{ opacity: 1, transform: "none", filter: "blur(0)" }, { opacity: 0, transform: `translateX(${-28 * dir}px)`, filter: "blur(6px)" }], { duration: dur(170), easing: "ease-in" });
    if (now !== i) return;
    out.hidden = true; inn.hidden = false;
    run(inn, [{ opacity: 0, transform: `translateX(${28 * dir}px)`, filter: "blur(6px)" }, { opacity: 1, transform: "none", filter: "blur(0)" }], { duration: dur(340), easing: "cubic-bezier(.2,.8,.2,1)" });
  }
  tabs.forEach((t, k) => {
    t.addEventListener("click", () => select(k));
    t.addEventListener("keydown", (e) => {
      if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
      const n = (k + (e.key === "ArrowRight" ? 1 : -1) + tabs.length) % tabs.length;
      select(n); tabs[n].focus();
    });
  });
  panels.forEach((p, k) => { p.hidden = k !== now; });
  mark(); place();
  document.fonts && document.fonts.ready.then(place);
  addEventListener("resize", () => { pill.getAnimations().forEach((a) => a.cancel()); place(); });
  return { select, place };
}

// Popup bắt buộc đổi mật khẩu (sau khi admin reset)
function askNewPassword() {
  return new Promise((resolve) => {
    const dlg = h("dialog", "code-dialog"), form = h("form"), msg = h("p", "form-msg"), inputs = {};
    const field = (label, name, required) => {
      const wrap = h("div", "field"), lab = h("label", null, label + (required ? "" : " (không bắt buộc)")), input = h("input");
      input.type = "password"; input.id = "np-" + name; input.required = required; input.autocomplete = "new-password";
      if (name.startsWith("code")) input.inputMode = "numeric";
      lab.htmlFor = input.id; inputs[name] = input; wrap.append(lab, input);
      return wrap;
    };
    const out = h("button", "btn logout", "Đăng xuất"), ok = h("button", "btn primary", "Lưu mật khẩu"), actions = h("div", "dlg-actions");
    out.type = "button"; ok.type = "submit"; actions.append(out, ok);
    form.append(h("h2", null, "Đặt mật khẩu mới"), h("p", "muted", "Tài khoản của bạn vừa được đặt lại. Hãy tạo mật khẩu mới để tiếp tục."),
      field("Mật khẩu mới", "pw", true), field("Xác nhận mật khẩu", "pw2", true),
      field("Nhập Passcode (4-8 chữ số)", "code", false), field("Xác nhận Passcode", "code2", false), msg, actions);
    dlg.append(form);
    document.body.append(dlg);
    dlg.showModal();
    inputs.pw.focus();
    dlg.addEventListener("cancel", (e) => e.preventDefault());
    out.addEventListener("click", () => confirmLogout({
      host: dlg,
      onConfirm: () => { postJSON("/api/logout", {}).catch(() => {}); localStorage.removeItem("currentUser"); location.reload(); },
      onCancel: () => { if (!dlg.open) dlg.showModal(); },
    }));
    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      const v = (n) => inputs[n].value.trim();
      if (v("pw").length < 6) return void (msg.textContent = "Mật khẩu tối thiểu 6 ký tự.");
      if (v("pw") !== v("pw2")) return void (msg.textContent = "Mật khẩu xác nhận không khớp.");
      if (v("code") || v("code2")) {
        if (!/^\d{4,8}$/.test(v("code"))) return void (msg.textContent = "Passcode gồm 4-8 chữ số.");
        if (v("code") !== v("code2")) return void (msg.textContent = "Passcode xác nhận không khớp.");
      }
      ok.disabled = true;
      try { await postJSON("/api/me/password", { password: v("pw"), passcode: v("code") }); dlg.close(); dlg.remove(); resolve(true); }
      catch (err) { msg.textContent = err.message; ok.disabled = false; }
    });
  });
}

// Kiểm tra phiên đăng nhập mỗi lần mở trang
const meReady = (async function checkSession() {
  const u = store.get("currentUser", null);
  if (!u || !u.token || /Auth\.html$/i.test(location.pathname)) return null;
  try {
    const me = await api("/api/me");
    store.set("currentUser", {
      ...u,
      id: me.id || me.uid,
      uid: me.uid || me.id,
      username: me.username,
      fullname: me.fullname,
      class: me.class,

      avatar: me.avatar,
      avatarUrl: me.avatarUrl,
      spent: me.spent ?? me.totalDonated ?? 0,
    });
    if (me.mustChangePassword) { await askNewPassword(); me.mustChangePassword = false; }
    return me;
  } catch (err) {
    if (err.status === 401) { localStorage.removeItem("currentUser"); location.reload(); }
    return null;
  }
})();

/* ---- Phase 7: Avatar (hỗ trợ cả ảnh PNG/JPG trong Data/Ava lẫn 6 màu nền), chip trên nav, trang cá nhân ---- */
const AVATARS = [
  "linear-gradient(135deg,#1f5eff,#26c6e0)", "linear-gradient(135deg,#7c3aed,#4b93ff)", "linear-gradient(135deg,#0ea5a4,#34d399)",
  "linear-gradient(135deg,#f59e0b,#ef4444)", "linear-gradient(135deg,#ec4899,#8b5cf6)", "linear-gradient(135deg,#334155,#64748b)",
];
function initials(u) {
  const words = String(u.fullname || u.username || "?").trim().split(/\s+/);
  return (words.length > 1 ? words[0][0] + words[words.length - 1][0] : words[0].slice(0, 2)).toUpperCase();
}
function avatarEl(u, size = "", forceGradient = false) {
  const a = h("span", `avatar ${size}`.trim());
  a.style.background = AVATARS[u.avatar] || AVATARS[0];
  if (!forceGradient && u.avatarUrl) {
    const img = h("img", "avatar-img");
    img.src = u.avatarUrl;
    img.alt = u.fullname || u.username || "Avatar";
    img.addEventListener("error", () => {
      img.remove();
      a.textContent = initials(u);
    });
    a.append(img);
  } else {
    a.textContent = initials(u);
  }
  return a;
}
function logout() {
  postJSON("/api/logout", {}).catch(() => {});
  localStorage.removeItem("currentUser");
  location.href = "/";
}

// Hộp thoại xác nhận trước khi đăng xuất (tránh bấm nhầm).
// host: <dialog> đang mở (hộp thoại modal nằm ở top-layer nên phải đóng tạm để hộp xác nhận hiện lên trên);
// onCancel: chạy khi người dùng chọn ở lại (dùng để mở lại hộp thoại cũ).
function confirmLogout({ host = null, onConfirm = logout, onCancel = null } = {}) {
  if (host && host.open) host.close();
  showWinDialog({
    title: "Đăng xuất",
    desc: "Bạn có chắc chắn muốn đăng xuất khỏi tài khoản này không?",
    icon: "warning",
    okText: "Đăng xuất",
    cancelText: "Ở lại",
    dangerOk: true,
    onOk: onConfirm,
    onCancel,
  });
}

// Trang cá nhân (User Dashboard): thẻ học sinh, tải ảnh đại diện PNG/JPG, tổng chi tiêu, chỉnh sửa toàn bộ thông tin
async function openProfile(onChange = () => {}) {
  const dlg = h("dialog", "code-dialog profile-dialog"), body = h("div");
  dlg.append(body);
  document.body.append(dlg);
  dlg.addEventListener("close", () => dlg.remove());
  dlg.showModal();
  renderSkeleton(body, { type: "profile" });
  let me;
  try { me = await api("/api/me"); } catch (err) { body.replaceChildren(h("p", "form-msg", err.message)); return; }

  function render(me, note = "") {
    const card = h("div", "id-card"), main = h("div", "id-main"), who = h("div");
    who.append(
      h("h3", null, me.fullname),
      h("div", null, `Lớp ${me.class} · @${me.username}`),
      h("div", null, `Mã định danh: ${me.id || me.uid}`)
    );
    main.append(avatarEl(me, "lg"), who);
    card.append(main, h("div", "id-foot", `Tham gia: ${fmtDay(me.createdAt)}`));

    const tiles = h("div", "stat-tiles");
    [["Đã quyên góp", fmt(me.spent)], ["Đơn đã in", me.ordersDone], ["Đang chờ", me.ordersPending], ["Voucher", me.voucher]].forEach(([k, v]) => {
      const t = h("div", "tile"); t.append(h("small", null, k), h("b", null, String(v))); tiles.append(t);
    });

    const [grade, classNo] = String(me.class || "9/1").split("/");
    const form = h("form", "p-form"), msg = h("p", note ? "form-msg ok" : "form-msg", note);
    let avatar = me.avatar || 0;
    const fld = (label, name, value, attrs = {}) => {
      const w = h("div", "field"), l = h("label", null, label), i = h("input");
      i.id = "pf-" + name; i.name = name; i.value = value ?? ""; Object.assign(i, attrs); l.htmlFor = i.id; w.append(l, i);
      return w;
    };
    const step = (name, min, max, val, label) => `<div><small>${label}</small><div class="stepper"><button type="button" data-step="-1" aria-label="Giảm">−</button><input name="${name}" type="number" min="${min}" max="${max}" value="${val || min}" required><button type="button" data-step="1" aria-label="Tăng">+</button></div></div>`;
    const klass = h("div", "field");
    klass.innerHTML = `<span class="lbl">Lớp</span><div class="class-grid">${step("grade", 1, 12, grade || 9, "Khối lớp")}${step("classNo", 1, 20, classNo || 1, "Số thứ tự lớp")}</div>`;

    // Khu vực tải ảnh đại diện PNG/JPG (lưu vào files/Data/Ava/Uxxxx.png) + chọn màu nền
    const avaSection = h("div", "field");
    avaSection.append(h("span", "lbl", "Ảnh đại diện (PNG/JPG) & Màu nền"));
    const uploadRow = h("div", "ava-upload-row");
    const avaInput = h("input");
    avaInput.type = "file";
    avaInput.accept = ".png,.jpg,.jpeg,.webp,.gif";
    avaInput.hidden = true;
    const upBtn = h("button", "btn sm cyan", "📷 Tải ảnh PNG/JPG lên");
    upBtn.type = "button";
    upBtn.addEventListener("click", () => avaInput.click());
    uploadRow.append(upBtn, avaInput);

    if (me.avatarUrl) {
      const rmAvaBtn = h("button", "btn sm danger", "Xoá ảnh");
      rmAvaBtn.type = "button";
      rmAvaBtn.addEventListener("click", async () => {
        rmAvaBtn.disabled = true;
        try {
          const res = await api("/api/me/avatar", { method: "DELETE" });
          const updated = res.user;
          store.set("currentUser", { ...store.get("currentUser", {}), ...updated });
          onChange(updated);
          render(updated, "Đã xoá ảnh đại diện.");
        } catch (err) {
          msg.className = "form-msg";
          msg.textContent = err.message;
          rmAvaBtn.disabled = false;
        }
      });
      uploadRow.append(rmAvaBtn);
    }

    avaInput.addEventListener("change", async () => {
      const f = avaInput.files && avaInput.files[0];
      if (!f) return;
      upBtn.disabled = true;
      upBtn.textContent = "Đang tải ảnh...";
      try {
        const fd = new FormData();
        fd.append("file", f, f.name);
        const res = await api("/api/me/avatar", { method: "POST", body: fd });
        const updated = res.user;
        store.set("currentUser", { ...store.get("currentUser", {}), ...updated });
        onChange(updated);
        render(updated, "Đã cập nhật ảnh đại diện mới!");
      } catch (err) {
        msg.className = "form-msg";
        msg.textContent = err.message;
        upBtn.disabled = false;
        upBtn.textContent = "📷 Tải ảnh PNG/JPG lên";
      }
    });

    const picker = h("div", "avatar-picker");
    AVATARS.forEach((_, k) => {
      const b = h("button", "av-opt"); b.type = "button"; b.setAttribute("aria-label", `Màu avatar ${k + 1}`);
      b.append(avatarEl({ ...me, avatar: k }, "", true));
      b.setAttribute("aria-pressed", String(k === avatar));
      b.addEventListener("click", () => { avatar = k; $$(".av-opt", picker).forEach((x, j) => x.setAttribute("aria-pressed", String(j === k))); });
      picker.append(b);
    });
    avaSection.append(uploadRow, picker);

    const save = h("button", "btn primary", "Lưu thay đổi"), out = h("button", "btn logout", "Đăng xuất"), close = h("button", "btn", "Đóng"), actions = h("div", "dlg-actions wrap");
    save.type = "submit"; out.type = "button"; close.type = "button";
    const accId = me.account_id || me.uid || me.id;
    if (accId) {
      const toDash = h("a", "btn cyan", "Mở Dashboard");
      toDash.href = `/user/${accId}/dashboard`;
      actions.append(toDash);
    }
    out.addEventListener("click", () => confirmLogout({ host: dlg, onCancel: () => openProfile(onChange) })); close.addEventListener("click", () => dlg.close());
    actions.append(save, out, close);

    form.append(
      h("h3", "p-title", "Chỉnh sửa thông tin cá nhân"),
      avaSection,
      fld("Tên đăng nhập (Username)", "username", me.username, { required: true, maxLength: 30 }),
            fld("Họ tên", "fullname", me.fullname, { required: true, maxLength: 60 }),
      klass,
      fld("Số điện thoại (không bắt buộc)", "phone", me.phone, { type: "tel" }),
      fld("Email", "email", me.email, { type: "email", required: true }),
      fld("Mật khẩu mới (để trống nếu giữ nguyên)", "password", "", { type: "password", autocomplete: "new-password", placeholder: "Tối thiểu 6 ký tự..." }),
      fld("Passcode mới 4-8 số (để trống nếu giữ nguyên)", "passcode", "", { type: "password", inputMode: "numeric", autocomplete: "new-password", placeholder: "4-8 chữ số..." }),
      msg,
      actions
    );

    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      const v = (n) => form.elements[n].value.trim();
      if (v("phone") && !/^[0-9+\s]{8,15}$/.test(v("phone"))) return void (msg.className = "form-msg", msg.textContent = "Số điện thoại không hợp lệ.");
      if (v("password") && v("password").length < 6) return void (msg.className = "form-msg", msg.textContent = "Mật khẩu mới tối thiểu 6 ký tự.");
      if (v("passcode") && !/^\d{4,8}$/.test(v("passcode"))) return void (msg.className = "form-msg", msg.textContent = "Passcode mới phải gồm 4-8 chữ số.");
      save.disabled = true;
      try {
        const m = await postJSON("/api/me/profile", {
          username: v("username"),
                    fullname: v("fullname"),
          grade: parseInt(v("grade"), 10),
          class_no: parseInt(v("classNo"), 10),
          email: v("email"),
          phone: v("phone"),
          avatar,
          password: v("password"),
          passcode: v("passcode"),
        });
        store.set("currentUser", {
          ...store.get("currentUser", {}),
          id: m.id || m.uid,
          uid: m.uid || m.id,
          username: m.username,
          fullname: m.fullname,
          class: m.class,
                    avatar: m.avatar,
          avatarUrl: m.avatarUrl,
          spent: m.spent,
        });
        onChange(m);
        render(m, "Đã lưu thay đổi thông tin cá nhân.");
      } catch (err) { msg.className = "form-msg"; msg.textContent = err.message; save.disabled = false; }
    });
    body.replaceChildren(card, tiles, form);
  }
  render(me);
}

// Thanh điều hướng: tích hợp Lucian #208 Cursor-magnified app dock trên cả Desktop & Mobile

function createLucianDock208(extraClass = "") {
  const root = h("div", ("ux u208 " + extraClass).trim());
  const dk = h("div", "u208-dk");
  dk.setAttribute("role", "toolbar");
  dk.setAttribute("aria-label", "Điều hướng chính");
  const tip = h("div", "u208-tip");
  tip.setAttribute("aria-hidden", "true");
  root.append(dk, tip);

  const rm = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const rawPath = location.pathname.toLowerCase();
  const NM = ["Trang chủ", "Kho học liệu", "Thuê in", "Cài đặt", "Điều khoản"];
  const HR = ["/", "/kho-hoc-lieu", "/thue-in", "/cai-dat", "/terms"];
  const MATCH = [
    ["/", "/home", "/home.html"],
    ["/kho-hoc-lieu", "/khohoclieu.html"],
    ["/thue-in", "/thuein.html"],
    ["/cai-dat", "/settings.html"],
    ["/terms", "/dieu-khoan", "/terms.html", "/dieukhoan.html"]
  ];
  const IC = [
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m3 9.5 9-7 9 7v10a1.5 1.5 0 0 1-1.5 1.5h-4.5v-6h-6v6H4.5A1.5 1.5 0 0 1 3 19.5z"/></svg>',
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3.5 6.5A1.5 1.5 0 0 1 5 5h4.5l2 2H19a1.5 1.5 0 0 1 1.5 1.5v9A1.5 1.5 0 0 1 19 19H5a1.5 1.5 0 0 1-1.5-1.5z"/></svg>',
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 8V4.5h10V8M7 17H5a2 2 0 0 1-2-2v-4a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v4a2 2 0 0 1-2 2h-2"/><path d="M7 14h10v6H7z"/></svg>',
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09a1.65 1.65 0 0 0-1.08-1.51 1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09a1.65 1.65 0 0 0 1.51-1.08 1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9c.26.6.77 1 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/></svg>',
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><path d="M14 2v6h6M16 13H8M16 17H8M10 9H8"/></svg>'
  ];

  let mx = null, fi = -1, raf = 0;
  const BASE = 36, MAX = 52, SPREAD = 64, GAP = 6;

  const A = IC.map(function (ic, i) {
    const b = document.createElement("button");
    b.type = "button";
    b.className = "u208-a";
    b.setAttribute("aria-label", NM[i]);
    const isCur = MATCH[i].includes(rawPath);
    if (isCur) {
      b.classList.add("is-run");
      b.setAttribute("aria-current", "page");
    }
    b.innerHTML = ic;
    b.addEventListener("click", function () {
      b.classList.remove("is-hop");
      void b.offsetWidth;
      b.classList.add("is-hop");
      if (HR[i] === "/thue-in" && !isUserLoggedIn()) {
        showAuthRequiredDialog();
        return;
      }
      dk.querySelectorAll(".u208-a").forEach((el) => el.classList.remove("is-run"));
      b.classList.add("is-run");
      if (isCur) return;
      setTimeout(function () {
        location.href = HR[i];
      }, rm ? 0 : 240);
    });
    b.addEventListener("focus", function () { mx = null; fi = i; run(); });
    b.addEventListener("blur", function () { fi = -1; run(); });
    dk.appendChild(b);
    return { el: b, s: BASE };
  });

  function frame() {
    raf = 0;
    if (!root.isConnected) return;
    let busy = false, best = -1, bestS = 0;
    A.forEach(function (a, i) {
      const c = (i - (A.length - 1) / 2) * (BASE + GAP);
      let tg = BASE;
      if (mx !== null) {
        const d = (mx - c) / SPREAD;
        tg = BASE + (MAX - BASE) * Math.exp(-d * d * 1.6);
      } else if (fi === i) {
        tg = MAX * 0.8;
      }
      a.s += (tg - a.s) * (rm ? 1 : 0.28);
      if (Math.abs(tg - a.s) > 0.1) busy = true; else a.s = tg;
      a.el.style.setProperty("--s", a.s.toFixed(2) + "px");
      a.el.style.setProperty("--lift", ((a.s - BASE) * 0.25).toFixed(2) + "px");
      if (a.s > bestS) { bestS = a.s; best = i; }
    });
    if ((mx !== null || fi >= 0) && bestS > BASE + 8) {
      const el = A[best].el, er = el.getBoundingClientRect(), rr = root.getBoundingClientRect(), kk = root.offsetWidth / (rr.width || 1);
      tip.textContent = NM[best];
      tip.style.left = ((er.left + er.width / 2 - rr.left) * kk).toFixed(1) + "px";
      if (er.top < 34) {
        tip.style.bottom = "-28px";
      } else {
        tip.style.bottom = ((rr.bottom - er.top) * kk + 10).toFixed(1) + "px";
      }
      tip.classList.add("is-on");
    } else {
      tip.classList.remove("is-on");
    }
    if (busy) raf = requestAnimationFrame(frame);
  }
  function run() { if (!raf) raf = requestAnimationFrame(frame); }
  root.addEventListener("pointermove", function (e) {
    const rr = root.getBoundingClientRect(), dr = dk.getBoundingClientRect(), k = root.offsetWidth / (rr.width || 1), y = (e.clientY - dr.bottom) * k;
    mx = y > -130 && y < 10 ? (e.clientX - rr.left) * k - root.offsetWidth / 2 : null;
    run();
  });
  root.addEventListener("pointerleave", function () { mx = null; run(); });
  root.addEventListener("pointerup", function (e) { if (e && e.pointerType === "touch") { mx = null; run(); } });
  return root;
}
(function mountAccount() {
  const nav = $(".primary-nav");
  if (!nav) return;
  nav.classList.add("has-u208");
  if (!$(".u208", nav)) {
    nav.prepend(createLucianDock208());
  }

  // Lucian UX/UI Prompt #219 · Circular-reveal dark mode toggle button
  if (!$(".u219-tg", nav)) {
    const SUN_SVG = '<svg viewBox="0 0 16 16" aria-hidden="true"><circle cx="8" cy="8" r="3" fill="currentColor"/><g stroke="currentColor" stroke-width="1.5" stroke-linecap="round"><path d="M8 1.5v1.4M8 13.1v1.4M1.5 8h1.4M13.1 8h1.4M3.4 3.4l1 1M11.6 11.6l1 1M3.4 12.6l1-1M11.6 4.4l1-1"/></g></svg>';
    const MOON_SVG = '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M13.5 9.8A5.6 5.6 0 0 1 6.2 2.5a5.6 5.6 0 1 0 7.3 7.3z" fill="currentColor"/></svg>';
    const tgBtn = document.createElement("button");
    tgBtn.type = "button";
    tgBtn.className = "ux u219-tg";
    const paintTg = () => {
      const dark = !Theme.isLight();
      tgBtn.innerHTML = dark ? MOON_SVG : SUN_SVG;
      tgBtn.classList.toggle("is-dark", dark);
      tgBtn.setAttribute("aria-label", dark ? "Chuyển sang giao diện Sáng" : "Chuyển sang giao diện Tối");
      tgBtn.title = dark ? "Chế độ Tối · Bấm để chuyển Sáng" : "Chế độ Sáng · Bấm để chuyển Tối";
      tgBtn.setAttribute("aria-pressed", String(dark));
    };
    paintTg();
    tgBtn.addEventListener("click", () => {
      Theme.toggleWithReveal(tgBtn);
    });
    window.addEventListener("themechange", paintTg);
    nav.append(tgBtn);
  }
  if (!document.body.classList.contains("dashboard-page")) {
    const u = store.get("currentUser", null);
    const sep = h("span", "nav-divider");
    if (!u) {
      const a = h("a", "nav-login-btn", "Đăng nhập");
      a.href = "/dang-nhap";
      nav.append(sep, a);
    } else {
      const chip = h("button", "nav-user");
      chip.type = "button";
      chip.setAttribute("aria-label", "Mở trang cá nhân");
      const paint = (x) => {
        const text = h("span", "nu-text");
        const roleText = (x.role === "admin" || x.isAdmin) ? "Quản trị viên" : (x.role || "Học sinh");
        text.append(
          h("b", null, x.fullname || x.username),
          h("small", null, roleText)
        );
        chip.replaceChildren(avatarEl(x), text);
      };
      paint(u);
      chip.addEventListener("click", () => {
        const accId = u.account_id || u.uid || u.id;
        if (accId) {
          location.href = `/user/${accId}/dashboard`;
        } else {
          openProfile((m) => paint({ ...u, ...m }));
        }
      });
      nav.append(sep, chip);
      meReady.then((me) => { if (me) paint({ ...u, ...me }); });
    }
  }
  // Khởi tạo thanh Bottom Navigation Bar nổi trên Mobile bằng Lucian #208
  (function mountMobileBottomNav() {
    if ($(".mobile-bottom-nav")) return;
    const dock = createLucianDock208("mobile-bottom-nav");
    dock.setAttribute("aria-label", "Điều hướng di động");
    document.body.append(dock);
  })();

})();

// Khung xem trước tài liệu (Desktop: chia 2 cột theo Sketch 1; Mobile: toàn màn hình + thanh công cụ đáy theo Sketch 2)
function openPdfPreview({ name = "Tài liệu", path = "", size = 0, mtime = 0, blob = null, saved = null, onSave = null, onPrint = null, onDownload = null } = {}) {
  const dlg = h("dialog", "code-dialog pdf-preview-dialog");
  const isPdf = (name || "").toLowerCase().endsWith(".pdf");
  const extMatch = /\.([^.]+)$/.exec(name || "");
  const ext = extMatch ? extMatch[1].toUpperCase() : (isPdf ? "PDF" : "DOCX");
  const sizeStr = typeof size === "number" && size > 0
    ? (size >= 1048576 ? (size / 1048576).toFixed(1) + " MB" : Math.max(1, Math.round(size / 1024)) + " KB")
    : "";

  const split = h("div", "preview-split");
  const mobileClose = h("button", "preview-mobile-close", "✕");
  mobileClose.type = "button";
  mobileClose.setAttribute("aria-label", "Đóng xem trước");

  // Cột trái (Desktop) / Thanh đáy (Mobile)
  const side = h("aside", "preview-side");
  const metaBox = h("div", "preview-meta-box");

  const iconBox = h("div", "preview-icon-box");
  iconBox.innerHTML = isPdf
    ? `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><path d="M8 15h8"/><path d="M8 11h3"/></svg>`
    : `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><line x1="16" y1="13" x2="8" y2="13"/><line x1="16" y1="17" x2="8" y2="17"/><polyline points="10 9 9 9 8 9"/></svg>`;

  const metaText = h("div", "preview-meta-text");
  const fileTitle = h("div", "preview-file-title", name);
  const mobileSub = h("div", "preview-mobile-sub", sizeStr ? `${ext} · ${sizeStr}` : ext);

  const badges = h("div", "preview-badges");
  badges.append(h("span", "doc-chip format", ext));
  if (sizeStr) badges.append(h("span", "doc-chip size", sizeStr));
  badges.append(h("span", "doc-chip kind", "Ôn thi"));

  metaText.append(fileTitle, mobileSub, badges);
  metaBox.append(iconBox, metaText);

  // 4 nút: Lưu, Tải về, Thuê in, Đóng (Desktop: dọc bên trái; Mobile: ★ / In / ↓ ở thanh đáy + X góc phải trên)
  const actions = h("div", "preview-side-actions");

  const checkSavedFallback = () => {
    try {
      const a = JSON.parse(localStorage.getItem("savedDocs") || "[]");
      const b = JSON.parse(localStorage.getItem("userBookmarks") || "[]");
      return (Array.isArray(a) && a.some((d) => d && d.path === path))
        || (Array.isArray(b) && b.some((d) => d && d.path === path));
    } catch {
      return false;
    }
  };
  const toggleSavedFallback = () => {
    try {
      const a = JSON.parse(localStorage.getItem("savedDocs") || "[]");
      const list = Array.isArray(a) ? a : [];
      const idx = list.findIndex((d) => d && d.path === path);
      if (idx >= 0) list.splice(idx, 1);
      else list.unshift({ name, path, savedAt: Date.now() });
      const raw = JSON.stringify(list);
      localStorage.setItem("savedDocs", raw);
      localStorage.setItem("userBookmarks", raw);
      return idx < 0;
    } catch {
      return false;
    }
  };

  let isNowSaved = typeof saved === "boolean" ? saved : checkSavedFallback();
  const saveBtn = h("button", "btn preview-act-btn preview-act-save");
  saveBtn.type = "button";
  const paintSaveBtn = () => {
    saveBtn.classList.toggle("is-saved", isNowSaved);
    saveBtn.setAttribute("aria-pressed", String(isNowSaved));
    saveBtn.innerHTML = `<span class="pact-ic" aria-hidden="true">${isNowSaved ? "★" : "☆"}</span><span class="pact-lb">${isNowSaved ? "Đã lưu" : "Lưu"}</span>`;
  };
  paintSaveBtn();
  saveBtn.addEventListener("click", () => {
    isNowSaved = onSave ? Boolean(onSave()) : toggleSavedFallback();
    paintSaveBtn();
  });
  actions.append(saveBtn);

  const dlBtn = h("button", "btn preview-act-btn preview-act-dl");
  dlBtn.type = "button";
  dlBtn.innerHTML = `<span class="pact-ic" aria-hidden="true">↓</span><span class="pact-lb">Tải về</span>`;
  dlBtn.addEventListener("click", () => {
    if (onDownload) onDownload();
    else if (path) location.href = `/api/download?path=${encodeURIComponent(path)}`;
  });
  actions.append(dlBtn);

  const prBtn = h("button", "btn cyan preview-act-btn preview-act-print");
  prBtn.type = "button";
  prBtn.innerHTML = `<span class="pact-ic" aria-hidden="true">+</span><span class="pact-lb">Thuê in</span><span class="pact-mb" aria-hidden="true">In</span>`;
  prBtn.addEventListener("click", () => {
    if (onPrint) onPrint();
    shutdown();
  });
  actions.append(prBtn);

  const closeBtn = h("button", "btn preview-act-btn preview-act-close");
  closeBtn.type = "button";
  closeBtn.innerHTML = `<span class="pact-lb">Đóng</span>`;
  actions.append(closeBtn);

  side.append(metaBox, actions);

  // Cột phải: Nội dung xem trước tài liệu
  const main = h("div", "preview-main");
  let url = "";
  let createdObjectUrl = false;
  let aborted = false;

  if (isPdf) {
    const iframe = h("iframe", "pdf-preview-frame");
    iframe.title = `Xem trước ${name}`;
    if (blob) {
      url = URL.createObjectURL(blob);
      createdObjectUrl = true;
      iframe.src = `${url}#toolbar=0&navpanes=0`;
      main.append(iframe);
    } else if (path) {
      const statusBox = h("div", "doc-preview-status", "Đang tải bản xem trước PDF...");
      main.append(statusBox);
      fetch(`/api/preview?path=${encodeURIComponent(path)}`, {
        headers: { ...authHeader(), "ngrok-skip-browser-warning": "true" },
      })
        .then(async (res) => {
          if (!res.ok) {
            let msg = "Không thể tải bản xem trước PDF.";
            try {
              const errJson = await res.json();
              if (errJson && typeof errJson.detail === "string") msg = errJson.detail;
            } catch {}
            throw new Error(msg);
          }
          const buf = await res.arrayBuffer();
          if (aborted) return;
          const pdfBlob = new Blob([buf], { type: "application/pdf" });
          url = URL.createObjectURL(pdfBlob);
          createdObjectUrl = true;
          iframe.src = `${url}#toolbar=0&navpanes=0`;
          statusBox.replaceWith(iframe);
        })
        .catch((err) => {
          if (aborted) return;
          statusBox.className = "doc-preview-status is-err";
          statusBox.textContent = err.message || "Không thể hiển thị tài liệu PDF.";
        });
    } else {
      main.append(iframe);
    }
  } else {
    const contentBox = h("div", "doc-preview-content");
    const statusBox = h("div", "doc-preview-status", "Đang tải nội dung tài liệu...");
    contentBox.append(statusBox);
    main.append(contentBox);

    if (path) {
      fetch(`/api/preview-doc?path=${encodeURIComponent(path)}`, {
        headers: { ...authHeader(), "ngrok-skip-browser-warning": "true" },
      })
        .then(async (res) => {
          if (!res.ok) {
            let msg = "Không thể tải nội dung xem trước.";
            try {
              const errJson = await res.json();
              if (errJson && typeof errJson.detail === "string") msg = errJson.detail;
            } catch {}
            throw new Error(msg);
          }
          return res.json();
        })
        .then((data) => {
          if (aborted) return;
          contentBox.replaceChildren();
          const blocks = Array.isArray(data && data.blocks) ? data.blocks : [];
          if (!blocks.length) {
            contentBox.append(h("div", "doc-preview-status", (data && data.note) || "Tài liệu chưa có nội dung văn bản để hiển thị."));
            return;
          }
          blocks.forEach((blk) => {
            if (blk.type === "heading") {
              contentBox.append(h("h4", "doc-preview-h", blk.text || ""));
            } else if (blk.type === "table" && Array.isArray(blk.rows)) {
              const wrap = h("div", "doc-preview-tbl-wrap");
              const tbl = h("table", "doc-preview-table");
              blk.rows.forEach((row) => {
                const tr = document.createElement("tr");
                row.forEach((cell) => {
                  const td = document.createElement("td");
                  td.textContent = cell || "";
                  tr.appendChild(td);
                });
                tbl.appendChild(tr);
              });
              wrap.append(tbl);
              contentBox.append(wrap);
            } else {
              contentBox.append(h("p", "doc-preview-p", blk.text || ""));
            }
          });
        })
        .catch((err) => {
          if (aborted) return;
          contentBox.replaceChildren(h("div", "doc-preview-status is-err", err.message || "Không thể hiển thị nội dung tài liệu."));
        });
    } else {
      statusBox.textContent = "Chưa có đường dẫn tệp để xem trước.";
    }
  }

  split.append(side, main);
  dlg.append(mobileClose, split);
  document.body.append(dlg);
  dlg.showModal();

  function shutdown() {
    aborted = true;
    if (createdObjectUrl && url) URL.revokeObjectURL(url);
    dlg.close();
    dlg.remove();
  }

  mobileClose.addEventListener("click", shutdown);
  closeBtn.addEventListener("click", shutdown);
  dlg.addEventListener("click", (e) => {
    if (e.target === dlg) shutdown();
  });
  dlg.addEventListener("cancel", (e) => { e.preventDefault(); shutdown(); });
}
window.openDocPreview = openPdfPreview;

// Lucian UX/UI Prompt #270 · Cursor-parallax floating UI hero (Hiệu ứng Parallax cho 2 nút hành động lớn)
function bindLucianParallax270(root, amounts) {
  if (!root || root.dataset.u270Bound === "1") return;
  root.dataset.u270Bound = "1";
  const L = Array.prototype.slice.call(root.querySelectorAll(".u270-l"));
  const amt = root.querySelector(".u270-amt");
  const rm = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const AM = amounts || ["120+ đề ôn", "8 môn học", "Tải tức thì", "Cập nhật mới"];
  let k = 0, vis = true;

  function move(nx, ny) {
    if (rm) return;
    L.forEach(function (l) {
      const z = +l.dataset.z || 0.5;
      l.style.transform = "translate(" + (-nx * 16 * z).toFixed(1) + "px," + (-ny * 12 * z).toFixed(1) + "px)";
    });
  }

  root.addEventListener("pointermove", function (e) {
    const r = root.getBoundingClientRect();
    move((e.clientX - r.left) / (r.width || 1) - 0.5, (e.clientY - r.top) / (r.height || 1) - 0.5);
  });
  root.addEventListener("pointerleave", function () { move(0, 0); });
  if ("IntersectionObserver" in window) {
    new IntersectionObserver(function (es) { vis = es[0].isIntersecting; }).observe(root);
  }
  if (amt) {
    function tick() {
      if (!root.isConnected) return;
      setTimeout(tick, 3200);
      if (!vis) return;
      k = (k + 1) % AM.length;
      amt.textContent = AM[k];
      if (!rm && amt.animate) {
        amt.animate(
          [{ transform: "translateY(6px)", opacity: 0 }, { transform: "none", opacity: 1 }],
          { duration: 350, easing: "ease-out" }
        );
      }
    }
    setTimeout(tick, 3200);
  }
}

(function initLucianParallax270() {
  $$(".destination.u270").forEach(function (el) {
    const isPrint = (el.getAttribute("href") || "").toLowerCase().includes("thuein");
    const list = isPrint
      ? ["In 2 mặt", "Đóng ghim", "Theo dõi đơn", "Tài liệu riêng"]
      : ["120+ đề ôn", "8 môn học", "Tải tức thì", "NB & CS"];
    bindLucianParallax270(el, list);
  });
})();

// Lucian UX/UI Prompt #269 · Type-the-name delete confirmation (Modal xác nhận xóa tài khoản bằng họ tên)
function openLucianDeleteAccountModal({ fullname = "", username = "", onConfirm = null } = {}) {
  const targetName = (fullname && fullname.trim()) || (username && username.trim()) || "Người dùng";
  const wrap = h("div", "ux u269 is-m");
  wrap.style.cssText = "position:fixed;inset:0;z-index:10050;background:transparent;box-shadow:none;padding:0;pointer-events:auto;";
  const uid = "u269" + Math.random().toString(36).slice(2, 7);
  wrap.innerHTML =
    '<div class="u269-dim" aria-hidden="true"></div>' +
    '<div class="u269-md" role="alertdialog" aria-modal="true" aria-labelledby="' + uid + '">' +
    '<h4 class="u269-ht" id="' + uid + '"><i aria-hidden="true">!</i>Xóa tài khoản này?</h4>' +
    "<p>Hành động này không thể hoàn tác. Nhập chính xác họ tên bên dưới để mở khóa nút xóa.</p>" +
    '<div class="u269-nm" aria-hidden="true"></div>' +
    '<input class="u269-in" aria-label="Nhập chính xác họ tên để xác nhận xóa" autocomplete="off" spellcheck="false">' +
    '<div class="u269-bs"><button type="button" class="u269-cx">Hủy</button><button type="button" class="u269-go" disabled>Xóa vĩnh viễn</button></div>' +
    "</div>";
  document.body.append(wrap);

  const rm = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const nm = wrap.querySelector(".u269-nm");
  const inp = wrap.querySelector(".u269-in");
  const go = wrap.querySelector(".u269-go");
  const cx = wrap.querySelector(".u269-cx");
  const dim = wrap.querySelector(".u269-dim");

  const L = targetName.split("").map(function (ch) {
    const s = document.createElement("span");
    s.textContent = ch;
    nm.appendChild(s);
    return s;
  });

  let lastLen = 0;
  function sync() {
    const v = inp.value;
    let k = 0;
    while (k < v.length && v[k] === targetName[k]) k++;
    L.forEach(function (s, i) { s.classList.toggle("is-ok", i < k); });
    if (v.length > lastLen && k < v.length && !rm) {
      inp.classList.remove("is-shake");
      void inp.offsetWidth;
      inp.classList.add("is-shake");
    }
    lastLen = v.length;
    go.disabled = v !== targetName;
  }

  function close() {
    wrap.classList.remove("is-m");
    setTimeout(function () { wrap.remove(); }, rm ? 0 : 220);
  }

  inp.addEventListener("input", sync);
  cx.addEventListener("click", close);
  dim.addEventListener("click", close);
  wrap.addEventListener("keydown", function (e) {
    if (e.key === "Escape") close();
    if (e.key === "Enter" && document.activeElement === inp && !go.disabled) go.click();
  });
  go.addEventListener("click", async function () {
    if (go.disabled) return;
    go.disabled = true;
    go.textContent = "Đang xóa...";
    try {
      if (onConfirm) await onConfirm();
      close();
    } catch (err) {
      go.textContent = "Xóa vĩnh viễn";
      sync();
    }
  });

  setTimeout(function () { inp.focus({ preventScroll: true }); }, rm ? 0 : 120);
}
window.openLucianDeleteAccountModal = openLucianDeleteAccountModal;

// Cảnh báo trình duyệt trong app (Zalo / Messenger / Facebook) để tránh lỗi tải file & xem PDF
(function mountInAppBrowserBanner() {
  const ua = navigator.userAgent || "";
  const isInApp = /Zalo|FBAN|FBAV|Messenger|Line|Instagram/i.test(ua);
  if (!isInApp) return;
  try {
    if (sessionStorage.getItem("dismissInAppBanner") === "1") return;
  } catch {}
  const mount = () => {
    if (document.getElementById("inapp-browser-banner")) return;
    const bar = document.createElement("div");
    bar.id = "inapp-browser-banner";
    bar.className = "inapp-banner";
    bar.setAttribute("role", "status");
    bar.innerHTML =
      '<span class="inapp-banner-text">Đang mở trong ứng dụng (Zalo/Messenger). Chọn <b>⋯ → Mở bằng Chrome/Safari</b> nếu không tải được file.</span>' +
      '<button type="button" class="inapp-banner-close" aria-label="Đóng thông báo">✕</button>';
    bar.querySelector(".inapp-banner-close").addEventListener("click", () => {
      bar.remove();
      try { sessionStorage.setItem("dismissInAppBanner", "1"); } catch {}
    });
    document.body.prepend(bar);
  };
  if (document.body) mount();
  else document.addEventListener("DOMContentLoaded", mount, { once: true });
})();

// Hệ thống thông báo nổi (Toast Notification) gọn nhẹ cho mọi trang
function showToast(message, type = "info", duration = 3000) {
  if (!message) return;
  let stack = document.getElementById("toast-stack");
  if (!stack) {
    stack = document.createElement("div");
    stack.id = "toast-stack";
    stack.className = "toast-stack";
    stack.setAttribute("aria-live", "polite");
    (document.body || document.documentElement).appendChild(stack);
  }
  while (stack.children.length >= 3) stack.firstElementChild.remove();
  const item = document.createElement("div");
  item.className = `toast-item is-${type}`;
  const dot = document.createElement("span");
  dot.className = "toast-dot";
  const txt = document.createElement("span");
  txt.className = "toast-msg";
  txt.textContent = String(message);
  item.append(dot, txt);
  stack.appendChild(item);
  requestAnimationFrame(() => item.classList.add("is-in"));
  let timer = setTimeout(() => close(), duration);
  const close = () => {
    clearTimeout(timer);
    item.classList.remove("is-in");
    setTimeout(() => item.remove(), 220);
  };
  item.addEventListener("click", close);
}
window.showToast = showToast;

// Đăng ký Service Worker PWA
if ("serviceWorker" in navigator && location.protocol !== "file:") {
  window.addEventListener("load", () => {
    navigator.serviceWorker.register("/sw.js").catch(() => {});
  }, { once: true });
}

/* Lucian UX/UI Prompt #321 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#321 */
// Hiệu ứng rèm che chuyển trang / chuyển tab mượt mà (Curtain page transitions)
(function () {
  let busy = false;
  let curtainEl = null;

  function ensureCurtain() {
    if (curtainEl) return curtainEl;
    curtainEl = document.createElement("div");
    curtainEl.className = "ux u321-cu";
    curtainEl.setAttribute("aria-hidden", "true");
    const span = document.createElement("span");
    curtainEl.appendChild(span);
    document.body.appendChild(curtainEl);
    return curtainEl;
  }

  window.playLucianCurtain321 = function (label, onCovered) {
    const rm = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const perfOn = document.documentElement.dataset.perf === "on";
    if (rm || perfOn) {
      if (typeof onCovered === "function") onCovered();
      return Promise.resolve();
    }
    const cu = ensureCurtain();
    const span = cu.querySelector("span");
    if (busy) {
      if (typeof onCovered === "function") onCovered();
      return Promise.resolve();
    }
    busy = true;
    span.textContent = label || "";
    cu.classList.remove("is-lift");
    // Force reflow so transform restarts from translateY(101%)
    void cu.offsetWidth;
    cu.classList.add("is-cover");

    return new Promise((resolve) => {
      setTimeout(() => {
        if (typeof onCovered === "function") onCovered();
        setTimeout(() => {
          cu.classList.remove("is-cover");
          cu.classList.add("is-lift");
          setTimeout(() => {
            cu.classList.remove("is-lift");
            busy = false;
            resolve();
          }, 550);
        }, 220);
      }, 420);
    });
  };
})();
