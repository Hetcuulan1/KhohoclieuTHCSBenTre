/* ==========================================================================
   Floating Pill Left Navigation (All Pages)
   ========================================================================== */
(function initFloatingNav() {
  if (typeof document === "undefined" || document.getElementById("fnav")) return;

  const ICONS = {
    toggle:
      '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 17l5-5-5-5"/><path d="M13 17l5-5-5-5"/></svg>',
    home:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3.5 10.5L12 3.5l8.5 7v9a1.5 1.5 0 0 1-1.5 1.5h-4.5v-6h-5v6H5A1.5 1.5 0 0 1 3.5 19.5z"/></svg>',
    khl:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3.5 6.5A1.5 1.5 0 0 1 5 5h5l2 2h7A1.5 1.5 0 0 1 20.5 8.5v9A1.5 1.5 0 0 1 19 19H5a1.5 1.5 0 0 1-1.5-1.5z"/></svg>',
    ti:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M7 8V4.5h10V8"/><path d="M7 17H5a2 2 0 0 1-2-2v-4a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v4a2 2 0 0 1-2 2h-2"/><path d="M7 14h10v6.5H7z"/></svg>',
    download:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3.5v12"/><path d="m7.5 11.5 4.5 4.5 4.5-4.5"/><path d="M4.5 19.5h15"/></svg>',
    user:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="8.5" r="3.6"/><path d="M5 19.5a7 7 0 0 1 14 0"/></svg>',
    settings:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="3.2"/><path d="M19.4 15a1.6 1.6 0 0 0 .33 1.76l.06.06a1.9 1.9 0 1 1-2.69 2.69l-.06-.06a1.6 1.6 0 0 0-1.76-.33 1.6 1.6 0 0 0-.97 1.47V21a1.9 1.9 0 1 1-3.8 0v-.09a1.6 1.6 0 0 0-1.05-1.47 1.6 1.6 0 0 0-1.76.33l-.06.06a1.9 1.9 0 1 1-2.69-2.69l.06-.06a1.6 1.6 0 0 0 .33-1.76 1.6 1.6 0 0 0-1.47-.97H3a1.9 1.9 0 1 1 0-3.8h.09a1.6 1.6 0 0 0 1.47-1.05 1.6 1.6 0 0 0-.33-1.76l-.06-.06a1.9 1.9 0 1 1 2.69-2.69l.06.06a1.6 1.6 0 0 0 1.76.33h.08a1.6 1.6 0 0 0 .97-1.47V3a1.9 1.9 0 1 1 3.8 0v.09a1.6 1.6 0 0 0 .97 1.47 1.6 1.6 0 0 0 1.76-.33l.06-.06a1.9 1.9 0 1 1 2.69 2.69l-.06.06a1.6 1.6 0 0 0-.33 1.76v.08a1.6 1.6 0 0 0 1.47.97H21a1.9 1.9 0 1 1 0 3.8h-.09a1.6 1.6 0 0 0-1.47.97z"/></svg>',
    chevron:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6.5 9.5l5.5 5.5 5.5-5.5"/></svg>',
    sun:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="4"/><path d="M12 2.5v2M12 19.5v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2.5 12h2M19.5 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/></svg>',
    moon:
      '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20.5 14.5A8.5 8.5 0 0 1 9.5 3.5a8.5 8.5 0 1 0 11 11z"/></svg>',
  };

  function readUser() {
    try {
      const raw = localStorage.getItem("currentUser");
      const u = raw ? JSON.parse(raw) : null;
      return u && u.token ? u : null;
    } catch {
      return null;
    }
  }

  function writeUser(next) {
    try {
      localStorage.setItem("currentUser", JSON.stringify(next));
    } catch {}
  }

  function getUid(u) {
    return (u && (u.account_id || u.uid || u.id)) || "";
  }

  function stateCacheKey(u) {
    const uid = getUid(u);
    return uid ? `fnavState:${uid}` : "fnavState:guest";
  }

  function readLocalState(u) {
    const cfgState = u && u.config && u.config.nav_state;
    if (cfgState === "expand" || cfgState === "collapse") return cfgState;
    try {
      const cached = localStorage.getItem(stateCacheKey(u));
      if (cached === "expand" || cached === "collapse") return cached;
    } catch {}
    return "collapse";
  }

  function fmtMoney(n) {
    return `${new Intl.NumberFormat("vi-VN").format(Number(n) || 0)}đ`;
  }

  function getInitials(u) {
    const name = String((u && (u.fullname || u.username)) || "?").trim();
    const parts = name.split(/\s+/).filter(Boolean);
    if (parts.length > 1) return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
    return name.slice(0, 2).toUpperCase() || "?";
  }

  function activeKey() {
    const p = (location.pathname || "/").toLowerCase();
    if (p === "/" || p === "/home" || p === "/home.html") return "home";
    if (p.startsWith("/kho-hoc-lieu") || p === "/khohoclieu.html") return "khl";
    if (p.startsWith("/thue-in") || p === "/thuein.html") return "ti";
    if (p.startsWith("/tai-xuong") || p === "/taixuong.html" || p.startsWith("/download") || p === "/download.html") return "download";
    if (/^\/user\/[^/]+\/dashboard/.test(p) || p === "/auth" || p === "/dang-nhap" || p === "/auth.html") return "acc";
    if (p.startsWith("/cai-dat") || p === "/settings.html") return "settings";
    if (p.startsWith("/dieu-khoan") || p.startsWith("/terms") || p === "/terms.html" || p === "/dieukhoan.html") return "terms";
    return "";
  }

  function el(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined && text !== null) node.textContent = text;
    return node;
  }

  function makeLink(key, href, label, iconHtml, curKey) {
    const a = el("a", `fnav-item${curKey === key ? " is-active" : ""}`);
    a.href = href;
    a.dataset.fnavKey = key;
    a.dataset.tip = label;
    a.setAttribute("aria-label", label);
    if (curKey === key) a.setAttribute("aria-current", "page");

    const ico = el("span", "fnav-ico");
    ico.innerHTML = iconHtml;
    const txt = el("span", "fnav-text", label);
    a.append(ico, txt);
    return a;
  }

  const cur = activeKey();
  let currentUser = readUser();
  let currentState = readLocalState(currentUser);

  const backdrop = el("div", "fnav-backdrop");
  backdrop.setAttribute("aria-hidden", "true");

  const nav = el("nav", "fnav");
  nav.id = "fnav";
  nav.setAttribute("aria-label", "Điều hướng chính");
  nav.dataset.state = currentState;

  const inner = el("div", "fnav-inner");

  // Header + Logo dự án (ẩn trên mobile) + Expand / Collapse Toggle
  const head = el("div", "fnav-head");
  const logoLink = el("a", "fnav-logo");
  logoLink.href = "/";
  logoLink.dataset.tip = "Kho học liệu";
  logoLink.setAttribute("aria-label", "Kho học liệu");
  const logoImg = document.createElement("img");
  logoImg.src = "/assets/logo.png";
  logoImg.alt = "Kho học liệu";
  const brandSpan = el("span", "fnav-brand", "Kho học liệu");
  logoLink.append(logoImg, brandSpan);

  const toggleBtn = el("button", "fnav-toggle");
  toggleBtn.type = "button";
  toggleBtn.innerHTML = ICONS.toggle;
  head.append(logoLink, toggleBtn);

  // Nhóm 1: Home - KHL - Thuê in (kèm dropdown TLCS & IR)
  const g1 = el("div", "fnav-group");
  const tiDrop = el("div", "fnav-drop");
  if (cur === "ti") tiDrop.classList.add("is-open");

  const tiRow = el("div", "fnav-drop-row");
  const tiLink = makeLink("ti", "/thue-in", "Thuê in", ICONS.ti, cur);
  const tiDropBtn = el("button", "fnav-drop-btn");
  tiDropBtn.type = "button";
  tiDropBtn.innerHTML = ICONS.chevron;
  tiDropBtn.setAttribute("aria-label", "Mở rộng mục Thuê in");
  tiDropBtn.setAttribute("aria-expanded", String(cur === "ti"));
  tiRow.append(tiLink, tiDropBtn);

  const tiSubmenu = el("div", "fnav-submenu");
  const tiSubInner = el("div", "fnav-submenu-inner");
  const subTlcs = el("a", "fnav-subitem", "Tài liệu có sẵn");
  subTlcs.href = "/thue-in#general";
  const subIr = el("a", "fnav-subitem", "In riêng");
  subIr.href = "/thue-in#custom";
  [subTlcs, subIr].forEach((sub) => {
    sub.addEventListener("click", () => {
      if (cur === "ti") {
        window.scrollTo({ top: 0, behavior: "smooth" });
      }
    });
  });
  tiSubInner.append(subTlcs, subIr);
  tiSubmenu.append(tiSubInner);

  tiDropBtn.addEventListener("click", (e) => {
    e.preventDefault();
    e.stopPropagation();
    const open = tiDrop.classList.toggle("is-open");
    tiDropBtn.setAttribute("aria-expanded", String(open));
  });

  tiDrop.append(tiRow, tiSubmenu);

  g1.append(
    makeLink("home", "/", "Trang chủ", ICONS.home, cur),
    makeLink("khl", "/kho-hoc-lieu", "Kho học liệu", ICONS.khl, cur),
    tiDrop,
    makeLink("download", "/tai-xuong", "Tải xuống", ICONS.download, cur)
  );

  // Nhóm cuối neo dưới cùng: Tài khoản - Giao diện Sáng/Tối - Cài đặt
  const bottomWrap = el("div", "fnav-bottom");
  const divider = el("span", "fnav-divider");
  divider.setAttribute("role", "separator");
  divider.setAttribute("aria-hidden", "true");

  const g2 = el("div", "fnav-group");
  const accLink = el("a", `fnav-item fnav-acc${cur === "acc" ? " is-active" : ""}`);
  accLink.dataset.fnavKey = "acc";
  const accAva = el("span", "fnav-acc-ava");
  const accBody = el("span", "fnav-acc-body");
  const accTop = el("span", "fnav-acc-top");
  const accSub = el("span", "fnav-acc-sub");
  accBody.append(accTop, accSub);
  accLink.append(accAva, accBody);

  // Nút chuyển đổi Sáng / Tối (Lucian #219)
  const themeBtn = el("button", "fnav-item fnav-theme-btn");
  themeBtn.type = "button";
  themeBtn.dataset.fnavKey = "theme";
  const themeIco = el("span", "fnav-ico");
  const themeTxt = el("span", "fnav-text");
  themeBtn.append(themeIco, themeTxt);

  function syncThemeBtn() {
    const isLight = typeof Theme !== "undefined" ? Theme.isLight() : document.documentElement.getAttribute("data-theme") === "light";
    themeIco.innerHTML = isLight ? ICONS.sun : ICONS.moon;
    const label = isLight ? "Giao diện: Sáng" : "Giao diện: Tối";
    themeTxt.textContent = label;
    themeBtn.dataset.tip = label;
    themeBtn.setAttribute("aria-label", "Chuyển đổi giao diện Sáng / Tối");
  }
  syncThemeBtn();
  themeBtn.addEventListener("click", () => {
    if (typeof Theme !== "undefined" && typeof Theme.toggleWithReveal === "function") {
      Theme.toggleWithReveal(themeBtn);
    } else {
      const next = document.documentElement.getAttribute("data-theme") === "light" ? "dark" : "light";
      document.documentElement.setAttribute("data-theme", next);
      try { localStorage.setItem("siteTheme", next); } catch {}
    }
    syncThemeBtn();
  });
  window.addEventListener("themechange", syncThemeBtn);

  g2.append(
    accLink,
    themeBtn,
    makeLink("settings", "/cai-dat", "Cài đặt", ICONS.settings, cur)
  );
  bottomWrap.append(divider, g2);

  const tip = el("span", "fnav-tip");
  tip.setAttribute("aria-hidden", "true");

  inner.append(head, g1, bottomWrap);
  nav.append(inner, tip);

  function renderAccount(u) {
    const uid = getUid(u);
    if (u && uid) {
      const displayName = u.fullname || u.username || "Tài khoản";
      const cls = String(u.class || "").trim();
      const donated = u.totalDonated ?? u.spent ?? 0;

      accLink.href = u.dashboardUrl || `/user/${uid}/dashboard`;
      accLink.dataset.tip = cls ? `${displayName} (${cls})` : displayName;
      accLink.setAttribute("aria-label", `Tài khoản ${displayName}`);

      accAva.replaceChildren();
      if (u.avatarUrl) {
        const img = document.createElement("img");
        img.src = u.avatarUrl;
        img.alt = displayName;
        img.onerror = () => {
          accAva.textContent = getInitials(u);
        };
        accAva.append(img);
      } else {
        accAva.textContent = getInitials(u);
      }

      accTop.replaceChildren();
      accTop.append(el("span", "fnav-acc-name", displayName));
      if (cls) {
        accTop.append(el("span", "fnav-acc-sep", "|"), el("span", "fnav-acc-cls", cls));
      }
      accSub.textContent = `Tổng quyên góp: ${fmtMoney(donated)}`;
    } else {
      accLink.href = "/auth";
      accLink.dataset.tip = "Đăng nhập";
      accLink.setAttribute("aria-label", "Đăng nhập");
      accAva.innerHTML = ICONS.user;
      accTop.replaceChildren(el("span", "fnav-acc-name", "Đăng nhập"));
      accSub.textContent = "Nhấn để đăng nhập / đăng ký";
    }
  }

  function syncToggleAttrs(state) {
    const expanded = state === "expand";
    nav.dataset.state = state;
    toggleBtn.setAttribute("aria-expanded", String(expanded));
    toggleBtn.setAttribute("aria-label", expanded ? "Thu gọn thanh điều hướng" : "Mở rộng thanh điều hướng");
    toggleBtn.dataset.tip = expanded ? "Thu gọn" : "Mở rộng";
    backdrop.classList.toggle("is-on", expanded);
    if (expanded) tip.classList.remove("is-show");
  }

  async function saveNavStateToUserJson(state) {
    const u = readUser();
    if (!u || !u.token) return;
    try {
      await fetch("/api/me/nav-state", {
        method: "POST",
        keepalive: true,
        headers: {
          "Content-Type": "application/json",
          "X-Auth-Token": u.token,
          "ngrok-skip-browser-warning": "true",
        },
        body: JSON.stringify({ state }),
      });
    } catch {}
  }

  function applyState(nextState, { persistServer = false } = {}) {
    const normalized = nextState === "expand" ? "expand" : "collapse";
    currentState = normalized;
    syncToggleAttrs(normalized);
    const u = readUser();
    try {
      localStorage.setItem(stateCacheKey(u), normalized);
    } catch {}
    if (u) {
      u.config = { ...(u.config || {}), nav_state: normalized };
      writeUser(u);
    }
    if (persistServer) {
      saveNavStateToUserJson(normalized);
    }
  }

  // Tooltip cho desktop khi đang thu nhỏ
  function showTipFor(target) {
    if (nav.dataset.state !== "collapse" || window.innerWidth <= 768) return;
    const label = target && target.dataset && target.dataset.tip;
    if (!label) return;
    const navRect = nav.getBoundingClientRect();
    const targetRect = target.getBoundingClientRect();
    tip.textContent = label;
    tip.style.top = `${targetRect.top - navRect.top + targetRect.height / 2}px`;
    tip.classList.add("is-show");
  }

  function hideTip() {
    tip.classList.remove("is-show");
  }

  [logoLink, toggleBtn, ...nav.querySelectorAll(".fnav-item")].forEach((btn) => {
    btn.addEventListener("mouseenter", () => showTipFor(btn));
    btn.addEventListener("focus", () => showTipFor(btn));
    btn.addEventListener("mouseleave", hideTip);
    btn.addEventListener("blur", hideTip);
  });

  toggleBtn.addEventListener("click", () => {
    const next = nav.dataset.state === "expand" ? "collapse" : "expand";
    applyState(next, { persistServer: true });
  });

  backdrop.addEventListener("click", () => {
    if (nav.dataset.state === "expand") {
      applyState("collapse", { persistServer: true });
    }
  });

  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && window.innerWidth <= 768 && nav.dataset.state === "expand") {
      applyState("collapse", { persistServer: true });
    }
  });

  // Render tức thì từ cache local
  renderAccount(currentUser);
  syncToggleAttrs(currentState);
  document.body.classList.add("has-fnav");
  document.body.append(backdrop, nav);

  // Đồng bộ dữ liệu thật + trạng thái nav trong file JSON người dùng từ /api/me
  async function syncFromServer() {
    const u = readUser();
    if (!u || !u.token) return;
    let me = null;
    try {
      if (typeof meReady !== "undefined" && meReady) {
        me = await meReady;
      }
    } catch {}
    if (!me) {
      try {
        const res = await fetch("/api/me", {
          headers: {
            "X-Auth-Token": u.token,
            "ngrok-skip-browser-warning": "true",
          },
        });
        if (res.ok) me = await res.json();
      } catch {}
    }
    if (!me) return;

    const latest = readUser() || u;
    const merged = {
      ...latest,
      account_id: me.account_id || me.uid || me.id || latest.account_id,
      uid: me.uid || me.id || latest.uid,
      id: me.id || me.uid || latest.id,
      username: me.username || latest.username,
      fullname: me.fullname || latest.fullname,
      class: me.class !== undefined ? me.class : latest.class,
      avatar: me.avatar !== undefined ? me.avatar : latest.avatar,
      avatarUrl: me.avatarUrl || latest.avatarUrl,
      dashboardUrl: me.dashboardUrl || latest.dashboardUrl,
      spent: me.spent ?? me.totalDonated ?? 0,
      totalDonated: me.totalDonated ?? me.spent ?? 0,
      config: me.config && typeof me.config === "object" ? me.config : {},
    };
    writeUser(merged);
    currentUser = merged;
    renderAccount(merged);

    const jsonState = merged.config.nav_state === "expand" ? "expand" : "collapse";
    applyState(jsonState, { persistServer: false });
  }

  syncFromServer();
})();
