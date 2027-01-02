import "../open.js";
const parser = new DOMParser();
const pageAddress = () => location.pathname + location.search;
const scriptRoot = new URL("../", document.currentScript.src);
const themePath = new URL("../theme/", scriptRoot).pathname;
let shownAddress = pageAddress(),
  answeredAddress = shownAddress;
let stream = null,
  streamedUrl,
  connection = null,
  pushes = 0,
  answeredPushes = 0,
  reopenTimer = 0,
  reopenWanted = false,
  reopenAttempt = 0;
let morphDepth = 0;
let heldPlaces = new Map();
function holdingFocus(update) {
  if (morphDepth++) try {
    return update();
  } finally {
    morphDepth--;
  }
  sortModule && sortModule.u();
  const a = document.activeElement,
    held = a && a !== document.body ? a : null,
    name = held && held.name,
    range = name && typeof a.selectionStart === "number" ? [a.selectionStart, a.selectionEnd] : null,
    place = held && placeOf(held),
    stop = held && held.hasAttribute("tabindex");
  try {
    return update();
  } finally {
    morphDepth--;
    const named = name && !a.isConnected && currentForm()?.querySelector(`[name="${CSS.escape(name)}"]`),
      lost = held && !named && (!document.activeElement || document.activeElement === document.body),
      n = named || lost && (held.isConnected ? held : held.id ? document.getElementById(held.id) : placed(place, held));
    if (n && n !== document.activeElement) {
      stop && !n.hasAttribute("tabindex") && n.setAttribute("tabindex", "-1");
      n.focus({
        preventScroll: true
      });
      range && n.setSelectionRange && n.setSelectionRange(...range);
    }
  }
}
function placeOf(e) {
  const path = [];
  for (; e.parentElement && !e.id; e = e.parentElement) path.unshift([...e.parentElement.children].indexOf(e));
  return [e.id, path];
}
function placed([id, path], was) {
  let e = id ? document.getElementById(id) : document.documentElement;
  for (const i of path) e = e?.children[i];
  return e && e.tagName === was.tagName && e.getAttribute("role") === was.getAttribute("role") ? e : null;
}
const morph = (current, next) => holdingFocus(() => morphNode(current, next));
function morphNode(current, next) {
  let flagChanged, tr;
  if (current.nodeType !== next.nodeType || current.nodeName !== next.nodeName) {
    const x = next.cloneNode(true);
    current.replaceWith(x);
    initMorphed(x);
    return;
  }
  if (current.nodeType === 3) {
    if (current.data !== next.data) current.data = next.data;
    return;
  }
  if (current.nodeName === "TEMPLATE") {
    current.outerHTML !== next.outerHTML && current.replaceWith(next.cloneNode(true));
    return;
  }
  if (current.nodeType === 1) {
    if (current.tagName === "DIALOG" && current.hasAttribute("data-aioros-modal") && next.hasAttribute("data-aioros-known")) {
      const s = next.hasAttribute("open");
      s && !current.open ? current.showModal() : !s && current.open && current.close();
    }
    if (current.tagName === "DETAILS") {
      const s = next.hasAttribute("open");
      current.so !== void 0 && s !== current.so && (current.open = s);
      current.so = s;
    }
    if (current.hasAttribute("data-aioros-flag")) {
      const s = next.hasAttribute("data-aioros-on");
      current.fo !== void 0 && s !== current.fo && (current.toggleAttribute("data-aioros-on", s), flagChanged = s);
      current.fo = s;
    }
    if (current.tagName === "SELECT") current.kp = reloading && chosen(current) === chosen(next) && current.value !== chosen(current);
    const was = reloading && current.tagName === "INPUT" ? current.hasAttribute("checked") : null,
      prior = current.tagName === "TEXTAREA" ? current.defaultValue : current.getAttribute("value"),
      k = t => (current.tagName === "DETAILS" || current.tagName === "DIALOG" && (current.hasAttribute("data-aioros-modal") || current.hasAttribute("data-aioros-sheet"))) && t.name === "open" || t.name === "data-chosen" || t.name === "data-aioros-revealed" || t.name === "data-aioros-morphing" || t.name === "data-aioros-sized" || t.name === "data-aioros-unsnapped" || t.name === "data-off" && current.classList.contains("tip") || t.name === "style" && current.css !== undefined && current.hasAttribute("data-aioros-tip-at") || t.name === "data-editing" && current.tagName === "TD" || t.name === "data-aioros-on" && current.hasAttribute("data-aioros-flag") || t.name === "aria-expanded" && current.hasAttribute("data-aioros-flips") || t.name === "style" && (current.hasAttribute("data-aioros-sized") || chosenMenu && current.id === chosenMenu) || t.name === "aria-busy" && current.tagName === "FORM" && formBusy() || t.name === "value" && (current.type === "radio" || current.type === "checkbox") && pendingFields.includes(current.name) || t.name === "name" && current.hasAttribute("data-aioros-head"),
      o = morphModule && morphModule.o(current, next);
    tr = transitionModule && current.hasAttribute("data-aioros-transition") ? transitionModule.b(current, next, retiredStyles) : null;
    for (const t of next.attributes) if (!k(t) && current.getAttribute(t.name) !== t.value) current.setAttribute(t.name, t.value);
    for (const t of [...current.attributes]) if (!k(t) && !next.hasAttribute(t.name)) current.removeAttribute(t.name);
    o && morphModule.v(current, o);
    pointerModule && pointerModule.k(current);
    morphValue(current, next, was, prior);
  }
  morphChildren(current, next);
  tr && transitionModule.a(current, tr);
  flagChanged !== void 0 && syncFlips(current, flagChanged);
}
function syncFlips(panel, on) {
  panel.querySelectorAll(`button[data-aioros-flips="${CSS.escape(panel.dataset.aiorosFlag)}"]`).forEach(x => x.closest("[data-aioros-flag]") === panel && x.setAttribute("aria-expanded", on));
  const cookieName = panel.dataset.aiorosCookie;
  cookieName && (document.cookie = cookieName + "=" + on + ";path=/;max-age=604800;samesite=lax" + (isSecureContext ? ";secure" : ""));
}
let askedWindow = "",
  typedInPost = new Set(),
  sentFields = new Map(),
  reloading = 0,
  navigating = 0,
  changing = null,
  queueRunning = 0,
  recovering = 0,
  leaving = 0;
const pendingFields = [],
  textTypes = /^(text|search|email|url|tel|password|number|date|time|datetime-local|month|week|)$/;
const chosen = x => (x.querySelector("option[selected]") || x.querySelector("option") || {}).value;
function forgetFiles(input) {
  input.value = "";
  const l = input.closest("label") || input.labels && input.labels[0];
  l && l.removeAttribute("data-chosen");
}
function morphValue(current, next, was, prior) {
  if (livePush) current.pw = pushes;
  const tag = current.nodeName,
    field = tag === "OPTION" ? current.closest("select") : current;
  if (field && pendingFields.includes(field.name) || current.dl || current.tl || current === heldRange || tag === "INPUT" && (current.hasAttribute("data-aioros-fold") || current.hasAttribute("data-aioros-head") && current.checked)) return;
  if (tag === "OPTION") {
    const s = next.hasAttribute("selected");
    if (current.selected !== s && !(field && field.kp)) current.selected = s;
    return;
  }
  if (current.type === "file") {
    current.files.length && (next.hasAttribute("data-empty") ? forgetFiles(current) : showChosen(current));
    return;
  }
  if (tag !== "INPUT" && tag !== "TEXTAREA") return;
  if (tag === "TEXTAREA" || textTypes.test(current.type)) {
    const written = tag === "TEXTAREA" ? next.textContent : next.getAttribute("value") ?? "";
    if (!navigating && (changing === null || typedInPost.has(current.name) || current === document.activeElement && !changing.includes(current.name) && written === (prior ?? ""))) return;
  }
  if (current.type === "checkbox" || current.type === "radio") {
    const k = next.hasAttribute("checked");
    if (current.checked !== k && was !== k) current.checked = k;
    return;
  }
  const nextValue = tag === "TEXTAREA" ? next.textContent : next.getAttribute("value") ?? "";
  if (current.value !== nextValue) current.value = nextValue;
}
let livePush = false;
const morphChildren = (current, next) => holdingFocus(() => morphNodes(current, next));
function morphNodes(current, next) {
  const isDeck = n => n.nodeType === 1 && n.matches(".notice[data-aioros-deck]"),
    isKept = n => isDeck(n) || n.nodeType === 1 && (n.matches(".aioros-editor,.aioros-edited") || livePush && n.matches(".notice")),
    currentNodes = [...current.childNodes].filter(n => !isKept(n) && !(transitionModule && transitionModule.l(n))),
    nextNodes = [...next.childNodes].filter(n => !isKept(n)),
    cl = currentNodes.length,
    nl = nextNodes.length,
    m = Math.min(cl, nl),
    same = (a, b) => a.nodeType === b.nodeType && (a.nodeType === 1 ? a.outerHTML === b.outerHTML : a.nodeType === 3 && a.data === b.data);
  let p = 0,
    s = 0;
  if (cl !== nl) {
    while (p < m && same(currentNodes[p], nextNodes[p])) p++;
    while (s < m - p && same(currentNodes[cl - 1 - s], nextNodes[nl - 1 - s])) s++;
  }
  const anchor = s ? currentNodes[cl - s] : null;
  for (let i = 0; i < nl - s; i++) i < cl - s ? morph(currentNodes[i], nextNodes[i]) : initMorphed(current.insertBefore(nextNodes[i].cloneNode(true), anchor));
  for (let i = nl - s; i < cl - s; i++) currentNodes[i].remove();
  for (let i = 0; i < s; i++) morph(currentNodes[cl - s + i], nextNodes[nl - s + i]);
  next.childNodes.forEach(n => isDeck(n) && (swipeModule ? swipeModule.a(current, n) : current.appendChild(n.cloneNode(true))));
}
const moduleLoads = [];
let sortModule, gridModule, tileModule, fitModule, shareModule, transitionModule, morphModule, pointerModule, overlayModule, keysModule, splitModule, carouselModule, filterModule, flagsModule, scrollModule, copyModule, choiceModule, modalModule, rangeModule, scrollerModule, swipeModule, answerModule, draftModule, revealModule, eventsModule;
let earlyMenu = 0,
  chosenMenu = 0;
document.addEventListener("contextmenu", e => {
  const row = e.target.closest?.("[data-aioros-grid]>table>tbody>tr"),
    g = row?.cells[0]?.hidden && row.cells[0].querySelector("input"),
    r = g || e.target.closest?.("label")?.querySelector(":scope>input[type=radio]");
  if (!r || r.checked || r.disabled) return;
  chosenMenu = e.target.closest("[data-aioros-context]")?.dataset.aiorosContext || 0;
  g || r.click();
}, true);
document.addEventListener("contextmenu", e => {
  if (overlayModule || !e.target.closest?.("[data-aioros-context]")) return;
  e.preventDefault();
  earlyMenu = [e.target, e.clientX, e.clientY];
}, true);
let retiredStyles = [];
const retireStyles = styles => {
    styles.forEach(o => o.remove());
    styles.length && (retiredStyles = styles);
  },
  styleSelector = "style[data-aioros-style]",
  styleKey = e => e.dataset.aiorosStyle.split(":")[0],
  adoptStyles = n => {
    const c2 = [...document.querySelectorAll(".notice[data-aioros-deck]>.nt")],
      gone = [];
    n.querySelectorAll(styleSelector).forEach(e => {
      document.head.querySelectorAll(styleSelector).forEach(o => styleKey(o) === styleKey(e) && (c2.some(x => x._y?.includes(o)) ? o.setAttribute("data-aioros-kept", "") : gone.push(o)));
      document.head.appendChild(e);
    });
    retireStyles(gone);
    return n;
  },
  parseFragment = h => adoptStyles(parser.parseFromString("<div>" + h + "</div>", "text/html").body.firstChild),
  initMorphed = x => morphModule && morphModule.i(x),
  importWhenPresent = (s, u, f2) => document.querySelector(s) && moduleLoads.push(import(u).then(x => (f2(x.default), ""), () => u)),
  moreObserver = "IntersectionObserver" in window && new IntersectionObserver(es => es.forEach(e => {
    const s = e.target,
      form = currentForm();
    if (!e.isIntersecting || !form || !form.contains(s)) return;
    moreObserver.unobserve(s);
    askedWindow = s.dataset.aiorosMore;
    queueField("_win");
  }), {
    rootMargin: "1200px"
  }),
  stayPut = p => {
    const a = p.style.positionAnchor,
      at = heldPlaces.get(p.id),
      s = p.style;
    if (!a || !at || [...document.querySelectorAll("[style*=anchor-name]")].some(x => x.style.anchorName === a && x.checkVisibility())) {
      p.pin !== undefined && (s.cssText = p.pin, p.pin = undefined);
      return;
    }
    p.pin ??= s.cssText;
    s.positionArea = "none";
    s.position = "fixed";
    s.left = at.left + "px";
    s.top = at.top + "px";
  },
  loadModules = () => {
    moreObserver && document.querySelectorAll("[data-aioros-more]").forEach(s => moreObserver.observe(s));
    document.querySelectorAll("details").forEach(d => d.so ??= d.open);
    document.querySelectorAll("[data-aioros-flag]").forEach(p => p.fo ??= p.hasAttribute("data-aioros-on"));
    document.querySelectorAll("[popover]").forEach(p => {
      const v = p.hasAttribute("data-aioros-open");
      if (v !== !!p.ao) {
        p.ao = v;
        try {
          v ? p.showPopover() : p.hidePopover();
        } catch {}
      }
      v && stayPut(p);
    });
    pointerModule || importWhenPresent("[data-aioros-pointer]", "/_aioros/pointer.js", x => pointerModule = x);
    morphModule || importWhenPresent("[data-aioros-morph]", "/_aioros/morph.js", x => morphModule = x);
    overlayModule || importWhenPresent("[data-aioros-overlay],[data-aioros-outside]", "/_aioros/overlay.js", x => {
      overlayModule = x;
      const [t, cx, cy] = earlyMenu || [];
      earlyMenu = 0;
      t?.isConnected && t.dispatchEvent(new MouseEvent("contextmenu", { bubbles: true, cancelable: true, clientX: cx, clientY: cy }));
    });
    keysModule ? keysModule.i() : importWhenPresent("[data-aioros-tabs],[data-aioros-key],[data-aioros-keys],[data-aioros-calendar],[data-aioros-tree],[data-aioros-spin]", "/_aioros/keys.js", x => keysModule = x);
    splitModule ? splitModule.i() : importWhenPresent("[data-aioros-split]", "/_aioros/split.js", x => splitModule = x);
    carouselModule ? carouselModule.i() : importWhenPresent("[data-aioros-carousel]", "/_aioros/carousel.js", x => carouselModule = x);
    filterModule ? filterModule.i() : importWhenPresent("[data-aioros-filter]", "/_aioros/filter.js", x => filterModule = x);
    flagsModule ? flagsModule.i() : importWhenPresent("[data-aioros-flips]", "/_aioros/flags.js", x => flagsModule = x);
    scrollModule ? scrollModule.i() : importWhenPresent("[data-aioros-scrolls],[data-aioros-offset],[data-aioros-into-view],[data-aioros-autoscroll],[data-aioros-follows],.vo", "/_aioros/scroll.js", x => scrollModule = x);
    copyModule || importWhenPresent("[data-aioros-copies]", "/_aioros/copy.js", x => copyModule = x);
    choiceModule || importWhenPresent("[data-aioros-chooses]", "/_aioros/choice.js", x => choiceModule = x);
    modalModule ? modalModule.i() : importWhenPresent("[data-aioros-modal]", "/_aioros/modal.js", x => modalModule = x);
    draftModule ? draftModule.i() : importWhenPresent("form :is(input:not([type=hidden],[type=file],[type=submit],[type=button]),textarea,select)", "/_aioros/draft.js", x => draftModule = x);
    rangeModule || importWhenPresent("[data-aioros-range]", "/_aioros/range.js", x => rangeModule = x);
    scrollerModule || importWhenPresent("[data-aioros-scroller]", "/_aioros/scroller.js", x => scrollerModule = x);
    swipeModule ? swipeModule.i() : importWhenPresent("[data-aioros-deck],[data-aioros-swipe]", "/_aioros/swipe.js", x => swipeModule = x);
    answerModule ? answerModule.i() : importWhenPresent("[data-aioros-needs-answer]", "/_aioros/answer.js", x => answerModule = x);
    transitionModule ? transitionModule.i() : importWhenPresent("[data-aioros-transition]", "/_aioros/transition.js", x => transitionModule = x);
    fitModule ? fitModule.i() : importWhenPresent("[data-aioros-fit],[data-aioros-shrink],[data-aioros-dock]", "/_aioros/fit.js", x => fitModule = x);
    shareModule ? shareModule.i() : importWhenPresent("[data-aioros-shares]", "/_aioros/share.js", x => shareModule = x);
    tileModule ? tileModule.i() : importWhenPresent("[data-aioros-tile]", "/_aioros/tile.js", x => tileModule = x);
    sortModule ? sortModule.i() : importWhenPresent("[data-aioros-sort]", "/_aioros/sort.js", x => sortModule = x);
    gridModule ? gridModule.i() : importWhenPresent("[data-aioros-grid]", "/_aioros/grid.js", x => gridModule = x);
    eventsModule ? eventsModule.i() : importWhenPresent("[data-aioros-events],[data-aioros-repeat]", "/_aioros/events.js", x => eventsModule = x);
    revealModule ? revealModule.i() : importWhenPresent("[data-aioros-reveal],[data-aioros-count],[data-aioros-spotlight],[data-aioros-parallax]", "/_aioros/reveal.js", x => revealModule = x);
  };
const currentForm = () => document.querySelector("form");
const reopenLiveStream = () => {
    reopenTimer = 0;
    document.hidden ? reopenWanted = true : openLiveStream();
  },
  reopenLater = () => {
    reopenTimer = setTimeout(reopenLiveStream, Math.random() * Math.min(3e4, 1e3 * 2 ** reopenAttempt++));
  },
  reopenNow = () => (reopenTimer || reopenWanted) && !document.hidden && openLiveStream();
function openLiveStream() {
  clearTimeout(reopenTimer);
  reopenTimer = 0;
  reopenWanted = false;
  stream && stream.close();
  stream = null;
  connection = null;
  delete document.documentElement.dataset.aiorosLive;
  streamedUrl = location.href;
  if (!document.querySelector("meta[name=aioros-live]")) return;
  const p = planFingerprint(),
    t = templates.get(p);
  const q2 = new URLSearchParams(location.search);
  if (t) q2.set("plan", p);
  const at = document.querySelector("meta[name=aioros-live-at]");
  if (at) q2.set("_at", at.content);
  const qs = q2.toString();
  const opened = stream = new EventSource(location.pathname.replace(/\/$/, "") + "/live" + (qs ? "?" + qs : ""));
  opened.onerror = () => opened === stream && opened.readyState === EventSource.CLOSED && reopenLater();
  stream.addEventListener("connection", e => {
    reopenAttempt = 0;
    connection = e.data;
    pushes = answeredPushes = 0;
    document.documentElement.dataset.aiorosLive = "";
  });
  stream.onmessage = e => {
    if (++pushes <= answeredPushes) return;
    let h = e.data;
    if (h[0] === "{") {
      const j = JSON.parse(h);
      if (!t) return;
      document.title = j.t;
      shownDynamics = j.d;
      h = fillPage(t, ahead && ahead.shown && patched(j.d, ahead.p) || j.d);
      j.s && parseFragment(j.s);
    }
    livePush = true;
    try {
      morphChildren(document.querySelector(".aioros-body"), parseFragment(h));
    } finally {
      livePush = false;
    }
    setSlotsKey();
    loadModules();
  };
  stream.addEventListener("views", e => {
    if (++pushes <= answeredPushes) return;
    setSlotsKey();
    livePush = true;
    try {
      [...adoptStyles(parser.parseFromString(e.data, "text/html")).body.children].forEach(n => {
        const x = document.querySelector('[data-aioros-view="' + CSS.escape(n.getAttribute("data-aioros-view") || "") + '"]');
        if (x) morph(x, n);
      });
    } finally {
      livePush = false;
    }
  });
}
const templates = new Map(),
  wantedTemplates = new Set(),
  planFingerprint = () => {
    const m2 = document.querySelector("meta[name=aioros-plan]");
    return m2 ? m2.content : "";
  };
function fetchTemplate() {
  const p = planFingerprint();
  if (!p || wantedTemplates.has(p)) return;
  wantedTemplates.add(p);
  fetch(new URL("plan/" + p, scriptRoot)).then(x => x.ok ? x.json() : null).then(t => {
    if (t) {
      templates.set(p, t);
      if (stream && !stream.url.includes("plan=")) openLiveStream();
    }
  }).catch(() => wantedTemplates.delete(p));
}
function navigationHeaders(anew) {
  const headers = {
      "X-Aioros-Navigation": "1"
    },
    from = stepFrom,
    fingerprint = planFingerprint(),
    layout = document.querySelector("meta[name=aioros-layout]");
  if (from) headers["X-Aioros-From"] = from;
  if (!anew) {
    if (templates.has(fingerprint)) headers["X-Aioros-Plan"] = fingerprint;
    if (layout) headers["X-Aioros-Layout"] = layout.content;
  }
  return headers;
}
function markCurrentLinks() {
  const path = location.pathname.replace(/(.)\/$/, "$1"),
    query = new URLSearchParams(location.search);
  document.querySelectorAll("a[data-nav]").forEach(a => {
    const u = new URL(a.getAttribute("href"), location),
      l = u.pathname.replace(/(.)\/$/, "$1");
    let on = l === "/" || a.hasAttribute("data-exact") ? path === l : path === l || path.startsWith(l + "/");
    for (const [k, v] of u.searchParams) if (!query.getAll(k).includes(v)) on = false;
    if (a.hasAttribute("data-exact-query") && [...query].length !== [...u.searchParams].length) on = false;
    on ? a.setAttribute("aria-current", "page") : a.removeAttribute("aria-current");
  });
}
function fillTemplate(template, dynamics) {
  let html = template.s[0];
  for (let i = 0; i < dynamics.length; i++) {
    const k = "" + i,
      v = dynamics[i],
      a = template.c && template.c[k],
      b = template.r && template.r[k];
    template.i && template.i.includes(i) && instantTokens.add(v);
    html += (a ? v ? fillTemplate(a, v) : "" : b ? v.map(x => fillTemplate(b, x)).join("") : v) + template.s[i + 1];
  }
  return html;
}
let shownDynamics = null,
  ahead = null,
  warming = null,
  hovered = 0,
  hoveredButton = null;
const instantTokens = new Set(),
  warmed = new Map(),
  fillPage = (t, d) => {
    instantTokens.clear();
    return fillTemplate(t, d);
  },
  patched = (d, p) => {
    const x = structuredClone(d);
    for (const [path, v] of p) {
      let o = x;
      for (let i = 0; i < path.length - 1; i++) {
        o = o && o[path[i]];
        if (!Array.isArray(o)) return null;
      }
      if (!path.length) return v;
      if (!Array.isArray(o) || path[path.length - 1] >= o.length) return null;
      o[path[path.length - 1]] = v;
    }
    return x;
  },
  showDynamics = d => {
    const t = templates.get(planFingerprint());
    if (!t || !d) return false;
    morphChildren(document.querySelector(".aioros-body"), parseFragment(fillPage(t, d)));
    return true;
  },
  instantButton = b => b && b.name === "_btn" && b.form === currentForm() && instantTokens.has(b.value.slice(0, b.value.indexOf("|"))),
  warmUp = b => {
    const form = currentForm(),
      v = b.value,
      w = warmed.get(v);
    if (w && Date.now() - w.t < 3e3 || posting || queueRunning || pendingFields.length || typedFields(form).length || !shownDynamics) return;
    if (warming) {
      warming.c.abort();
      warmed.get(warming.v) === warming && warmed.delete(warming.v);
    }
    const data = new FormData(form, b);
    if ([...data.values()].some(x => x instanceof File)) return;
    const h = navigationHeaders(),
      y = [...document.head.querySelectorAll(styleSelector)].map(e => e.dataset.aiorosStyle).join(" "),
      e = epoch,
      o = {
        t: Date.now(),
        r: null,
        v,
        c: new AbortController()
      };
    if (!h["X-Aioros-Plan"]) return;
    h["X-Aioros-Instant"] = "1";
    if (y) h["X-Aioros-Styles"] = y;
    if (connection) h["X-Aioros-Live"] = connection;
    o.p = fetch(location.href, {
      method: "POST",
      body: new URLSearchParams(data),
      headers: h,
      signal: o.c.signal
    }).then(x => x.status === 200 ? x.json() : null).catch(() => null).then(r => {
      warming === o && (warming = null);
      return e === epoch ? o.r = r : null;
    });
    warming = o;
    warmed.set(v, o);
  },
  holdPlaces = () => heldPlaces = new Map([...document.querySelectorAll("[popover]")].filter(p => p.id && p.matches(":popover-open")).map(p => [p.id, p.getBoundingClientRect()])),
  showAhead = (v, r) => {
    if (!r || !shownDynamics || !ahead || ahead.v !== v || ahead.shown) return;
    const d = patched(shownDynamics, r.p);
    if (!d) return;
    posting || holdPlaces();
    r.s && parseFragment(r.s);
    ahead.p = r.p;
    ahead.shown = 1;
    showDynamics(d);
    loadModules();
  },
  settleAhead = () => {
    const a = ahead;
    ahead = null;
    a && a.shown && showDynamics(shownDynamics) && loadModules();
  };
["pointerdown", "pointerover", "pointerout"].forEach(n => document.addEventListener(n, e => {
  const b = e.target.closest && e.target.closest("button[name=_btn]");
  if (n === "pointerout") {
    b && b === hoveredButton && !b.contains(e.relatedTarget) && (clearTimeout(hovered), hoveredButton = null);
    return;
  }
  if (n === "pointerover" && (e.pointerType !== "mouse" || b === hoveredButton)) return;
  clearTimeout(hovered);
  hoveredButton = null;
  if (!instantButton(b) || b.disabled) return;
  if (n === "pointerdown") return warmUp(b);
  hoveredButton = b;
  hovered = setTimeout(() => {
    hoveredButton = null;
    b.isConnected && instantButton(b) && !b.disabled && warmUp(b);
  }, 65);
}, true));
const isPageAnswer = ct => ct.includes("text/html") || ct.includes("application/json");
const prefetched = new Map();
const reportFault = r => {
    if (r.fault && window.aiorosFault) aiorosFault(JSON.parse(r.text));
    return r;
  },
  fetchPage = (address, anew, ahead) => fetch(address, {
    headers: ahead ? {
      ...navigationHeaders(anew),
      "X-Aioros-Prefetch": "1"
    } : navigationHeaders(anew)
  }).then(async x => ({
    ok: x.ok,
    left: x.status === 204,
    ct: x.headers.get("content-type") || "",
    url: x.url,
    part: x.headers.get("X-Aioros-Partial") === "1",
    k: x.headers.get("X-Aioros-Slots"),
    kp: x.headers.get("X-Aioros-Keep"),
    layout: x.headers.get("X-Aioros-Layout"),
    fault: x.headers.has("X-Aioros-Fault"),
    text: await x.text()
  }));
function prefetch(url) {
  if (!prefetched.has(url)) prefetched.set(url, {
    t: Date.now(),
    p: fetchPage(url, 0, 1).catch(() => null)
  });
}
function showFromTop() {
  scrollTo(0, 0);
  const g = document.querySelector("[data-aioros-page]");
  document.querySelectorAll(".vs,.vsx").forEach(x => (!g || x.contains(g)) && (x.scrollTop = 0));
  const f = document.querySelector(".aioros-body [autofocus]:not(dialog [autofocus])");
  f && f.focus({ preventScroll: true });
}
async function go(url, push, keep, z, d) {
  const hit = prefetched.get(url);
  prefetched.delete(url);
  let r = hit && Date.now() - hit.t < 3e4 ? await hit.p : null;
  if (!r || r.left) {
    try {
      r = await fetchPage(url, z);
    } catch {
      location.href = url;
      return;
    }
  }
  if (z) push = r.url !== location.href;
  if (r.fault) {
    reportFault(r);
    return;
  }
  if (!r.ok || !isPageAnswer(r.ct)) {
    location.href = url;
    return;
  }
  reloading = d ? 1 : 0;
  navigating = !keep;
  try {
    await showAnswer(r, push, keep);
  } finally {
    reloading = 0;
    navigating = 0;
  }
}
function showSources(o) {
  let m = document.querySelector("meta[name=aioros-sources]");
  if (!m) {
    m = document.createElement("meta");
    m.name = "aioros-sources";
    document.head.appendChild(m);
  }
  m.content = JSON.stringify(o);
}
async function showAnswer(r, push, keep) {
  if (r.ct.includes("application/json")) {
    const j = JSON.parse(r.text),
      t = templates.get(planFingerprint());
    if (!t) {
      location.href = r.url;
      return;
    }
    document.title = j.t;
    setSlotsKey(r.k);
    setLayoutSignature(r.layout);
    j.o && showSources(j.o);
    j.s && parseFragment(j.s);
    ahead = null;
    shownDynamics = j.d;
    await swapOutlets(keep, () => morphChildren(document.querySelector(".aioros-body"), parseFragment(fillPage(t, j.d))));
    if (push) {
      history.pushState({ aiorosIndex: ++historyIndex, aiorosFrom: location.href }, "", r.url);
      shownAddress = pageAddress();
    }
    if (!keep) showFromTop();
    leaveModals();
    reloading || resetPopovers();
    openPrompts();
    streamedUrl !== location.href && openLiveStream();
    loadModules();
    return;
  }
  const d = parser.parseFromString(r.text, "text/html");
  if (!d.querySelector("form") || !currentForm()) {
    location.href = r.url;
    return;
  }
  document.title = d.title;
  ahead = shownDynamics = null;
  instantTokens.clear();
  warmed.clear();
  const dropStylesheets = await adoptStylesheets(d);
  for (const n of ["aioros-live", "aioros-live-at", "aioros-plan", "aioros-layout", "aioros-slots", "aioros-sources"]) {
    const o = document.querySelector("meta[name=" + n + "]"),
      x = d.querySelector("meta[name=" + n + "]");
    if (o) o.remove();
    if (x) document.head.appendChild(x.cloneNode());
  }
  fetchTemplate();
  const pg = r.part && document.querySelector("[data-aioros-page]");
  await swapOutlets(keep, () => {
    dropStylesheets();
    document.body.style.cssText = d.body.style.cssText;
    if (pg) {
      document.querySelectorAll("dialog.prompt:not([data-aioros-modal]),.notice").forEach(x => x.remove());
      morphChildren(pg, parser.parseFromString("<div><!--p-->" + d.querySelector(".aioros-body").innerHTML + "<!--/p--></div>", "text/html").body.firstChild);
    } else morph(currentForm(), d.querySelector("form"));
  });
  if (pg) keepState(r.kp);
  if (push) {
    pendingFields.length = 0;
    history.pushState({ aiorosIndex: ++historyIndex, aiorosFrom: location.href }, "", r.url);
    shownAddress = pageAddress();
  }
  if (pg) markCurrentLinks();
  if (!keep) showFromTop();
  leaveModals();
  reloading || resetPopovers();
  openPrompts();
  r.kept || openLiveStream();
  loadModules();
}
let historyIndex = history.state?.aiorosIndex ?? 0,
  goingBack = false,
  stepFrom = null;
if (history.state?.aiorosFrom === undefined && document.referrer && new URL(document.referrer).origin === location.origin && document.referrer !== location.href) history.replaceState({ ...history.state, aiorosIndex: historyIndex, aiorosFrom: document.referrer }, "");
const reducedOutletMotion = matchMedia("(prefers-reduced-motion: reduce)");
function swapOutlets(keep, update) {
  const outlets = keep || reducedOutletMotion.matches || !document.startViewTransition ? [] : [...document.querySelectorAll("[data-aioros-outlet]")].map(o => [getComputedStyle(o).viewTransitionName, o.getAttribute("data-aioros-outlet"), o.getBoundingClientRect()]),
    back = goingBack;
  goingBack = false;
  if (!outlets.length) return update();
  const t = document.startViewTransition(update);
  t.ready.then(() => {
    const played = outlets.flatMap(o => playOutlet(o, back));
    t.finished.finally(() => played.forEach(a => a.cancel()));
  }, () => {});
  return t.updateCallbackDone;
}
function playOutlet([name, spec, box], back) {
  const played = [];
  for (const part of spec.split(";")) {
    const [kind, duration, out, into, forward, depth] = part.trim().split(" "),
      side = (forward === "0") === back ? 1 : -1;
    let leaving, entering;
    if (kind === "fade") [leaving, entering] = [[{ opacity: 1 }, { opacity: 0 }], [{ opacity: 0 }, { opacity: 1 }]];
    else if (kind.startsWith("turn")) {
      const across = kind === "turn-x",
        length = across ? box.width : box.height,
        turn = a => `perspective(${depth === "_" ? length : +depth}px) translateZ(${-length / 2}px) rotate${across ? "Y" : "X"}(${a}deg) translateZ(${length / 2}px)`;
      [leaving, entering] = [[{ transform: turn(0) }, { transform: turn(-90 * side) }], [{ transform: turn(90 * side) }, { transform: turn(0) }]];
    } else {
      const axis = kind === "slide-y" ? "Y" : "X";
      [leaving, entering] = [[{ transform: `translate${axis}(0)` }, { transform: `translate${axis}(${-100 * side}%)` }], [{ transform: `translate${axis}(${100 * side}%)` }, { transform: `translate${axis}(0)` }]];
    }
    played.push(document.documentElement.animate(leaving, { duration: +duration, easing: out, fill: "both", pseudoElement: `::view-transition-old(${name})` }));
    played.push(document.documentElement.animate(entering, { duration: +duration, easing: into, fill: "both", pseudoElement: `::view-transition-new(${name})` }));
  }
  return played;
}
function leaveModals() {
  const a = pageAddress();
  a !== answeredAddress && document.querySelectorAll("dialog[data-aioros-modal][open]:not([data-aioros-known]),dialog[data-aioros-sheet][open]").forEach(closeAtOnce);
  answeredAddress = a;
}
function closeAtOnce(d) {
  d.close();
  d.getAnimations({ subtree: true }).forEach(n => n.finish());
}
function resetPopovers() {
  const kept = chosenMenu;
  chosenMenu = 0;
  document.querySelectorAll("[popover]:not([data-aioros-deck])").forEach(p => {
    if (p.id === kept) return;
    if (p.matches(":popover-open")) p.ao = false;
    try {
      p.hidePopover();
    } catch {}
  });
}
function openPrompts() {
  document.querySelectorAll("dialog.prompt[open]").forEach(d => {
    if (!d.matches(":modal")) {
      d.removeAttribute("open");
      d.showModal();
    }
  });
  document.querySelectorAll(".notice[popover]").forEach(p => {
    try {
      p.showPopover();
    } catch {}
  });
}
const isPromptEvent = e => e.target.matches && e.target.matches("dialog.prompt:not([data-aioros-modal])");
const dismissPrompt = v => {
  const form = currentForm();
  if (!form || posting) return;
  const data = new FormData(form);
  data.set("_dismiss", v);
  send(form, data).then(r => r && !r.left && !failed(r) && applyAnswer(r)).then(loadModules);
};
document.addEventListener("cancel", e => {
  if (isPromptEvent(e)) {
    e.preventDefault();
    dismissPrompt("escape");
  }
}, true);
document.addEventListener("click", e => {
  if (e.target.matches && e.target.matches("dialog.prompt>.pm")) dismissPrompt("outside");
}, true);
document.addEventListener("click", e => {
  const l = e.target.closest && e.target.closest("label[data-aioros-for]"),
    t = l && document.getElementById(l.dataset.aiorosFor);
  t && (t.matches(":is(input,select,textarea,button,[tabindex])") ? t : t.querySelector("input,select,textarea,button,[tabindex]") || t).focus();
});
const suggesting = new WeakSet(),
  suggests = (i, v) => {
    const [least, mode] = i.dataset.aiorosSuggest.split(" "), t = v.toLowerCase();
    return +least >= 0 && v.length >= +least && [...(i.list?.options || [])].some(o => {
      const x = o.value.toLowerCase();
      return mode === "n" || (mode === "c" ? x.includes(t) : x.startsWith(t));
    });
  };
document.addEventListener("input", e => {
  const i = e.target;
  if (!i.matches?.("input[data-aioros-suggest]")) return;
  /^(insert|delete)/.test(e.inputType || "") && e.inputType !== "insertReplacementText" && suggests(i, i.value) ? suggesting.add(i) : suggesting.delete(i);
}, true);
document.addEventListener("focusout", e => suggesting.delete(e.target), true);
document.addEventListener("keydown", e => {
  const i = e.target;
  if (!suggesting.has(i) || e.key !== "Enter" && e.key !== "Escape") return;
  suggesting.delete(i);
  if (e.key !== "Enter") return;
  e.preventDefault();
  const l = i.getAttribute("list");
  i.removeAttribute("list");
  requestAnimationFrame(() => i.setAttribute("list", l));
}, true);
document.addEventListener("close", e => {
  if (isPromptEvent(e) && !e.target.open) e.target.remove();
}, true);
document.addEventListener("click", e => {
  const n = e.target.closest && e.target.closest(".notice[popover]:not([data-replay]):not([data-aioros-deck])");
  if (n && e.target.closest("button")) {
    e.preventDefault();
    n.hidePopover();
  }
}, true);
async function adoptStylesheets(d) {
  const q2 = "[data-css]",
    o = [...document.head.querySelectorAll(q2)],
    k = new Set(),
    w = [],
    a = [];
  for (const n of d.head.querySelectorAll(q2)) {
    const e = o.find(x => x.outerHTML === n.outerHTML);
    if (e) {
      k.add(e);
      continue;
    }
    const y = document.importNode(n, true),
      m = y.getAttribute("media");
    y.media = "not all";
    document.head.appendChild(y);
    k.add(y);
    a.push(() => m === null ? y.removeAttribute("media") : y.setAttribute("media", m));
    if (y.tagName === "LINK") w.push(new Promise(r => {
      y.onload = y.onerror = r;
    }));
  }
  await Promise.all(w);
  return () => {
    a.forEach(f => f());
    const c2 = [...document.querySelectorAll(".notice[data-aioros-deck]>.nt")];
    const gone = [];
    o.forEach(x => k.has(x) || (c2.some(y => y._y?.includes(x)) ? x.setAttribute("data-aioros-kept", "") : gone.push(x)));
    retireStyles(gone);
  };
}
window.aioros = {
  go,
  modules: () => Promise.all(moduleLoads).then(f => f.filter(u => u))
};
const isSamePage = (a, u) => u.pathname === location.pathname && u.search === location.search && (u.hash !== "" || a.getAttribute("href").startsWith("#"));
const sameOriginUrl = a => {
  if (!a || a.target || a.hasAttribute("download")) return null;
  const u = new URL(a.href, location);
  return u.origin === location.origin && !u.pathname.startsWith(themePath) && u.href !== location.href && !isSamePage(a, u) ? u : null;
};
document.addEventListener("pointerover", e => {
  const u = sameOriginUrl(e.target.closest && e.target.closest("a[href]"));
  if (u) prefetch(u.href);
});
document.addEventListener("click", e => {
  const a = e.target.closest("a[href]");
  if (!a || a.target || a.hasAttribute("download") || e.defaultPrevented || e.button || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
  const u = new URL(a.href, location);
  if (u.origin !== location.origin) return;
  if (isSamePage(a, u)) return;
  e.preventDefault();
  const th = u.pathname.startsWith("/theme/");
  if (th || u.href !== location.href) {
    if (!th && hasUnsavedChanges() && !confirm("Leave this page? Changes you made may not be saved.")) return;
    th || leave();
    go(u.href, !th, th, th);
  } else {
    const s = a.closest("dialog[data-aioros-sheet][open]");
    s && closeAtOnce(s);
  }
});
const rovingSelector = "[data-aioros-roving]",
  tabbableSelector = "[tabindex]";
const followTouch = e => {
  const t = e.touches[0],
    r = t && e.target.closest && e.target.closest("[data-aioros-follow]"),
    x = r && document.elementFromPoint(t.clientX, t.clientY),
    y = x && x.closest(tabbableSelector);
  if (y && y !== r && r.contains(y)) y.focus({
    preventScroll: 1
  });
};
["touchstart", "touchmove"].forEach(n => document.addEventListener(n, followTouch, {
  passive: 1
}));
const keepsRovingTabs = r => r.dataset.aiorosRovingTabs == "keep",
  rovingItems = r => keepsRovingTabs(r) ? [...r.querySelectorAll("a[href],button,input,select,textarea,[tabindex]")].filter(x => !x.disabled && x.getClientRects().length && !(x.closest("[popover]") && r.contains(x.closest("[popover]")))) : [...r.querySelectorAll(tabbableSelector)];
document.addEventListener("focusin", e => {
  const t = e.target,
    r = t.closest && t.closest(rovingSelector);
  if (r && !keepsRovingTabs(r) && t !== r && t.matches(tabbableSelector)) r.querySelectorAll(tabbableSelector).forEach(x => x.tabIndex = x === t ? 0 : -1);
});
document.addEventListener("keydown", e => {
  const t = e.target,
    r = t.closest && t.closest(rovingSelector);
  if (!r || e.defaultPrevented || e.altKey || e.ctrlKey || e.metaKey) return;
  const k = e.key,
    v = r.dataset.aiorosRoving,
    xs = rovingItems(r),
    i = xs.indexOf(t),
    h = v != "vertical",
    w = v != "horizontal",
    n = r.dataset.aiorosRovingEnds != "off",
    d = {
      Home: n && -1e9,
      End: n && 1e9,
      ArrowLeft: h && -1,
      ArrowRight: +h,
      ArrowUp: w && -1,
      ArrowDown: +w
    }[k];
  if (i < 0 && t !== r) return;
  if (k === "Escape" && r.hasAttribute("data-aioros-roving-escape")) t.blur();
  if (!d) return;
  e.preventDefault();
  xs[Math.max(0, Math.min(i + d, xs.length - 1))]?.focus();
});
let posting = false,
  heldPress = null,
  epoch = 0;
const leave = () => {
  epoch++;
  posting = false;
  queueRunning = 0;
  heldPress = null;
};
const slotsMeta = () => document.querySelector("meta[name=aioros-slots]");
function setSlotsKey(v) {
  const o = slotsMeta();
  if (!v) {
    if (o) o.remove();
    return;
  }
  if (o) {
    o.content = v;
    return;
  }
  const n = document.createElement("meta");
  n.name = "aioros-slots";
  n.content = v;
  document.head.appendChild(n);
}
async function send(form, data) {
  prefetched.clear();
  data.has("_btn") && form.querySelectorAll("[data-aioros-selection][name]").forEach(x => typeof x.selectionStart === "number" && data.set(x.name + "!s", x.selectionStart + "," + x.selectionEnd));
  typedInPost.clear();
  sentFields = new Map([...data].filter(([, v]) => typeof v === "string"));
  ahead && ahead.shown || holdPlaces();
  posting = true;
  const e = epoch;
  form.setAttribute("aria-busy", "true");
  let r = null;
  stepFrom = history.state?.aiorosFrom || null;
  const h = navigationHeaders(),
    k = slotsMeta(),
    y = [...document.head.querySelectorAll(styleSelector)].map(e => e.dataset.aiorosStyle).join(" ");
  if (k && !(ahead && ahead.shown)) h["X-Aioros-Slots"] = k.content;
  if (y) h["X-Aioros-Styles"] = y;
  const c = connection;
  if (c) h["X-Aioros-Live"] = c;
  stepFrom = null;
  try {
    const x = await fetch(location.href, {
      method: "POST",
      body: [...data.values()].some(v => v instanceof File) ? data : new URLSearchParams(data),
      headers: h
    });
    const copied = x.headers.get("X-Aioros-Copy");
    if (copied !== null && e === epoch) navigator.clipboard?.writeText(decodeURIComponent(copied)).catch(() => {});
    r = {
      ok: x.ok,
      ct: x.headers.get("content-type") || "",
      url: x.url,
      redirected: x.redirected,
      part: x.headers.get("X-Aioros-Partial") === "1",
      to: x.headers.get("X-Aioros-Redirect"),
      back: x.headers.get("X-Aioros-Back"),
      v: x.headers.get("X-Aioros-View"),
      s: x.headers.get("X-Aioros-Slot"),
      k: x.headers.get("X-Aioros-Slots"),
      kp: x.headers.get("X-Aioros-Keep"),
      layout: x.headers.get("X-Aioros-Layout"),
      kept: x.headers.has("X-Aioros-Live-Kept"),
      at: +x.headers.get("X-Aioros-Live-Kept"),
      c,
      fault: x.headers.has("X-Aioros-Fault"),
      lang: x.headers.get("Content-Language"),
      text: await x.text()
    };
    prefetched.clear();
    if (e === epoch) reportFault(r);
  } catch (x) {
    e === epoch && console.error(x);
  }
  if (e !== epoch) return {
    left: 1
  };
  posting = false;
  return r;
}
const shapeMarks = form => [...form.querySelectorAll("input[name^=_shape]")].map(x => x.name + "=" + x.value).join("&"),
  releasePress = form => {
  if (!heldPress || posting) return;
  const [n, v, m] = heldPress,
    b = form === currentForm() && shapeMarks(form) === m && [...form.elements].find(x => x.type === "submit" && x.name === n && x.value === v && !x.disabled);
  heldPress = null;
  b && form.requestSubmit(b);
};
const formBusy = () => posting || queueRunning || pendingFields.length && !retryTimer,
  markBusy = form => {
  if (form) formBusy() ? form.setAttribute("aria-busy", "true") : form.removeAttribute("aria-busy");
};
const sameAddress = to => {
    const u = new URL(to, location);
    return u.origin === location.origin && u.pathname + u.search === location.pathname + location.search;
  },
  typedFields = form => form ? [...form.elements].filter(e => e.name && e.hasAttribute("data-change") && (e.tagName === "TEXTAREA" || e.tagName === "INPUT" && textTypes.test(e.type)) && e.value !== e.defaultValue) : [];
async function recoverTyped(to) {
  const c = changing;
  changing = null;
  try {
    await go(new URL(to, location).href, false, true, 0, 1);
  } finally {
    changing = c;
  }
  recovering++;
  pendingFields.length || typedFields(currentForm()).forEach(e => pendingFields.includes(e.name) || pendingFields.push(e.name));
}
const outsidePage = e => {
    const g = document.querySelector("[data-aioros-page]");
    return !!g && !g.contains(e);
  },
  setLayoutSignature = v => {
    const m = document.querySelector("meta[name=aioros-layout]");
    if (!m) return;
    v ? m.setAttribute("content", v) : m.remove();
  };
const failed = r => !r || !r.to && !r.back && (!r.ok || !isPageAnswer(r.ct));
const keepState = v => {
  const f = currentForm();
  if (v === null || !f) return;
  let e = [...f.elements].find(x => x.name === "_k");
  if (!e) {
    e = document.createElement("input");
    e.type = "hidden";
    e.name = "_k";
    f.append(e);
  }
  e.value = e.defaultValue = v;
};
const endsBefore = () => [...document.querySelectorAll("[data-aioros-follow]")].map(v => [v, v.scrollHeight]),
  toEnd = v => v.scrollTop = v.hasAttribute("data-aioros-follow") ? 0 : v.scrollHeight,
  namedViewer = (b, n) => {
    const q = `[data-aioros-scroll-name="${CSS.escape(n)}"]`;
    for (let p = b.isConnected ? b.parentElement : null; p; p = p.parentElement) {
      const v = p.querySelector(q);
      if (v) return v;
    }
    return document.querySelector(q);
  },
  endsAfter = (ends, s) => {
    ends.forEach(([v, h]) => v.isConnected && v.scrollHeight > h && toEnd(v));
    const n = s && s.dataset.aiorosScrollsAfter,
      v = n && namedViewer(s, n);
    v && toEnd(v);
  };
const textField = e => e.tagName === "TEXTAREA" || e.tagName === "INPUT" && textTypes.test(e.type),
  writtenValue = x => x.tagName === "TEXTAREA" ? x.textContent : x.getAttribute("value") ?? "",
  answered = r => {
    const t = r.ct && r.ct.includes("application/json") && templates.get(planFingerprint());
    return parser.parseFromString(t ? fillTemplate(t, JSON.parse(r.text).d) : r.text, "text/html");
  },
  takeSent = (r, stale) => {
    const f = r.ok && currentForm(),
      d = stale && answered(r);
    f && sentFields.forEach((v, n) => {
      const e = [...f.elements].find(x => x.name === n && textField(x) && !x.hasAttribute("data-aioros-local"));
      if (!e || e.value !== v) return;
      const x = d && !(e.pw > r.at) && d.querySelector(`[name="${CSS.escape(n)}"]`),
        w = x && textField(x) ? writtenValue(x) : e.defaultValue;
      e.defaultValue = w;
      e.value !== w && (e.value = w);
    });
    sentFields = new Map();
  };
async function applyAnswer(r) {
  if (r.lang && r.ok) document.documentElement.lang = r.lang;
  if (r.back) {
    const f = history.state?.aiorosFrom,
      to = new URL(r.back, location).href;
    f && new URL(f, location).href === to ? history.back() : go(to, true);
    return;
  }
  if (r.to) {
    if (!r.ok && recovering < 3 && sameAddress(r.to)) return recoverTyped(r.to);
    leaving = !r.ok;
    location.href = r.to;
    return;
  }
  recovering = 0;
  if (r.kept && r.c === connection) {
    if (pushes > r.at) {
      takeSent(r, true);
      return settleAhead();
    }
    answeredPushes = r.at;
  }
  if (r.s !== null) {
    const o = slotsMeta(),
      n = o ? o.content.split(":")[0] : "",
      xs = [...document.querySelectorAll("[data-aioros-slot]")].filter(e => e.getAttribute("data-aioros-slot") === n),
      x = n && xs[+r.s];
    if (!x) {
      go(location.href, false, true);
      return;
    }
    morphChildren(x, parseFragment("<!--s-->" + r.text + "<!--/s-->"));
    outsidePage(x) && setLayoutSignature(r.layout);
    keepState(r.kp);
    const k = (r.k || "").split(":")[0];
    xs.forEach(e => e.setAttribute("data-aioros-slot", k));
    setSlotsKey(r.k);
    takeSent(r);
    return;
  }
  if (r.v) {
    const ns = [...adoptStyles(parser.parseFromString(r.text, "text/html")).body.children],
      xs = ns.map(n => document.querySelector('[data-aioros-view="' + CSS.escape(n.getAttribute("data-aioros-view") || "") + '"]'));
    if (!ns.length || xs.some(e => !e)) {
      go(location.href, false, true);
      return;
    }
    setSlotsKey();
    ns.forEach((n, i) => morph(xs[i], n));
    xs.some(outsidePage) && setLayoutSignature(r.layout);
    keepState(r.kp);
    takeSent(r);
    return;
  }
  const moved = r.redirected && r.url !== location.href;
  await showAnswer(r, moved, !moved || new URL(r.url).pathname === location.pathname);
  moved || takeSent(r);
}
let enterField = null;
window.addEventListener("keydown", () => enterField = null, true);
window.addEventListener("keydown", e => {
  const t = e.target;
  enterField = e.key === "Enter" && !e.defaultPrevented && !e.isComposing && t.matches && t.matches("input:not([type=checkbox],[type=radio],[type=button],[type=submit],[type=reset],[type=image],[type=file]),textarea[data-aioros-line]") ? t : null;
  enterField?.matches("textarea") && (e.preventDefault(), t.form?.requestSubmit());
});
document.addEventListener("beforeinput", e => {
  const t = e.target;
  if (!t.matches?.("textarea[data-aioros-line]")) return;
  const text = e.inputType === "insertFromPaste" || e.inputType === "insertFromDrop" ? e.data ?? e.dataTransfer?.getData("text/plain") ?? "" : "",
    cut = text.split(/[\r\n]/)[0];
  if (e.inputType !== "insertLineBreak" && e.inputType !== "insertParagraph" && cut === text) return;
  e.preventDefault();
  if (!cut) return;
  t.setRangeText(cut, t.selectionStart, t.selectionEnd, "end");
  t.dispatchEvent(new Event("input", { bubbles: true }));
});
window.addEventListener("keyup", () => enterField = null);
document.addEventListener("submit", async e => {
  const form = e.target,
    entered = enterField && form === currentForm(),
    s = entered ? form.querySelector("[data-aioros-default]:not(:disabled)") : e.submitter;
  enterField = null;
  if (entered && !s) {
    e.preventDefault();
    return;
  }
  if (form !== currentForm() || e.defaultPrevented || s && s.getAttribute("formmethod") === "get") return;
  chosenMenu = 0;
  if (posting) {
    e.preventDefault();
    if ((queueRunning || instantButton(s)) && s && s.name && !heldPress) heldPress = [s.name, s.value, shapeMarks(form)];
    return;
  }
  e.preventDefault();
  const ends = endsBefore(),
    w = instantButton(s) && !typedFields(form).length && !pendingFields.length && warmed.get(s.value),
    data = new FormData(form, s),
    nr = s && s.closest(".notice [data-replay],.notice[data-replay]");
  if (nr) data.set("_prompt", nr.dataset.replay);
  if (s && s.name[0] === "f" && s.hasAttribute("data-change")) data.set("_chg", s.name.slice(1));
  warmed.clear();
  if (w) {
    ahead = {
      v: s.value
    };
    w.r ? showAhead(s.value, w.r) : w.p.then(r => showAhead(s.value, r));
  }
  const r = await send(form, data);
  if (r && r.left) return;
  if (!r || failed(r) || r.fault) settleAhead();
  if (!r || r.left) {
    markSync(form, "unsaved");
    markBusy(form);
    return;
  }
  if (r.fault) {
    markBusy(form);
    return;
  }
  changing = [s && s.name];
  if (failed(r)) {
    changing = null;
    if (s && s.name) {
      const h = document.createElement("input");
      h.type = "hidden";
      h.name = s.name;
      h.value = s.value;
      form.append(h);
    }
    HTMLFormElement.prototype.submit.call(form);
    return;
  }
  await applyAnswer(r);
  endsAfter(ends, s);
  ahead = null;
  changing = null;
  loadModules();
  postPendingFields();
  markBusy(form);
});
let heldRange = null;
const snapTick = (t, x) => {
    const f = +t.dataset.aiorosTick,
      lo = +t.min,
      hi = +t.max,
      p = lo + Math.floor((x - lo) / f) * f,
      q = Math.min(hi, p + f);
    return x >= (p + q) / 2 ? q : p;
  },
  nextTick = (t, by) => {
    const v = +t.value,
      lo = +t.min,
      hi = +t.max,
      n = snapTick(t, Math.min(hi, Math.max(lo, v + by)));
    return Math.abs(n - v) > 1e-9 || (by > 0 ? v >= hi : v <= lo) ? n : Math.min(hi, Math.max(lo, lo + (Math.round((v - lo) / +t.dataset.aiorosTick) + Math.sign(by)) * +t.dataset.aiorosTick));
  };
document.addEventListener("keydown", e => {
  const t = e.target,
    c = t.dataset && t.type === "range" && t.dataset.aiorosSmall,
    d = c && {
      ArrowRight: 1,
      ArrowUp: 1,
      ArrowLeft: -1,
      ArrowDown: -1
    }[e.key],
    p = c && {
      PageUp: 1,
      PageDown: -1
    }[e.key],
    by = d ? d * +c : p ? p * +t.dataset.aiorosLarge : 0;
  if (!by || e.defaultPrevented || e.altKey || e.ctrlKey || e.metaKey) return;
  e.preventDefault();
  const x = t.dataset.aiorosTick ? nextTick(t, by) : Math.min(+t.max, Math.max(+t.min, +t.value + by));
  if (x === +t.value) return;
  t.value = x;
  t.dispatchEvent(new Event("input", {
    bubbles: true
  }));
  t.dispatchEvent(new Event("change", {
    bubbles: true
  }));
});
document.addEventListener("pointerdown", e => {
  const t = e.target;
  if (t.type === "range") heldRange = t;
}, true);
["pointerup", "pointercancel"].forEach(n => document.addEventListener(n, () => heldRange = null, true));
const queueField = n => {
  pendingFields.includes(n) || pendingFields.push(n);
  posting || queueRunning || postPendingFields();
};
document.addEventListener("aioros-more", e => {
  askedWindow = e.detail;
  queueField("_win");
});
document.addEventListener("input", e => {
  const t = e.target,
    d = t.dataset && t.dataset.delay,
    th = t.dataset && t.dataset.throttle;
  if (t.type === "range" && t.dataset.aiorosTick && +t.value !== snapTick(t, +t.value)) t.value = snapTick(t, +t.value);
  if (t.type === "range") t.style.setProperty("--v", t.value);
  if (th && t.name && !t.tl) t.tl = setTimeout(() => {
    t.tl = 0;
    queueField(t.name);
  }, +th);
  if (posting && t.name) typedInPost.add(t.name);
  if (d && t.name) {
    clearTimeout(t.dl);
    t.dl = setTimeout(() => {
      t.dl = 0;
      pendingFields.includes(t.name) || pendingFields.push(t.name);
      posting || queueRunning || postPendingFields();
    }, +d);
  }
});
const slotsInputOf = l => {
    for (let p = l.parentElement; p; p = p.parentElement) {
      const i = p.querySelector("[data-aioros-slots-input]");
      if (i) return i;
    }
    return null;
  },
  fillSlots = (i, f2) => document.querySelectorAll("[data-aioros-slots]").forEach(l => {
    if (slotsInputOf(l) !== i) return;
    const v = i.value || "",
      bs = [...l.querySelectorAll("[data-aioros-slot-box]")],
      a = f2 ? Math.min(v.length, bs.length - 1) : -1;
    l.querySelectorAll("[data-aioros-slot-text]").forEach((t, k) => t.textContent = v[k] || "");
    bs.forEach((b, k) => b.toggleAttribute("data-aioros-active", k === a));
  });
["input", "focusin", "focusout"].forEach(n => document.addEventListener(n, e => {
  const t = e.target;
  t.matches && t.matches("[data-aioros-slots-input]") && fillSlots(t, e.type !== "focusout");
}));
function showChosen(t) {
  const l = t.type === "file" && (t.closest("label") || t.labels && t.labels[0]);
  if (!l) return;
  const c2 = [...t.files].map(x => x.name).join(", "),
    f2 = l.querySelector("[data-aioros-file-name]");
  l.dataset.chosen = c2;
  if (f2 && c2) f2.textContent = c2;
}
document.addEventListener("change", e => {
  const t = e.target,
    b = t.type === "checkbox" && t.nextElementSibling;
  showChosen(t);
  b && b.matches("button[data-aioros-presses]") && !b.disabled && currentForm().requestSubmit(b);
});
document.addEventListener("toggle", e => {
  const d = e.target,
    c2 = d.tagName === "DETAILS" && d.hasAttribute("data-change") && d.querySelector(":scope>input[type=checkbox][hidden]");
  if (c2 && c2.checked !== d.open) {
    c2.checked = d.open;
    c2.dispatchEvent(new Event("change", {
      bubbles: true
    }));
  }
}, true);
document.addEventListener("change", e => {
  const t = e.target,
    form = currentForm(),
    owns = g => (g.querySelector(":scope>input[type=checkbox][hidden]") || t) !== t;
  let g = t.closest && t.closest("[data-change]");
  while (g && owns(g)) g = g.parentElement.closest("[data-change]");
  if (!g || !form || !form.contains(g) || !t.name || t.dataset.delay || t.nextElementSibling?.matches("button[data-aioros-presses]")) return;
  clearTimeout(t.tl);
  t.tl = 0;
  queueField(t.name);
});
document.addEventListener("keydown", e => {
  if (e.key !== "Escape" || e.defaultPrevented) return;
  for (let p = e.target instanceof Element ? e.target : null; p; p = p.parentElement) {
    const l = p.firstElementChild,
      c2 = l && l.matches("label[data-aioros-dismiss]") && getComputedStyle(l).display !== "none" && l.querySelector(":scope>input[type=checkbox][hidden]");
    if (c2 && c2.checked) {
      e.preventDefault();
      c2.checked = false;
      c2.dispatchEvent(new Event("change", {
        bubbles: true
      }));
      return;
    }
  }
});
async function postPendingFields() {
  const form = currentForm();
  queueRunning = 1;
  while (pendingFields.length && !posting && form === currentForm()) {
    const n = pendingFields.shift(),
      data = new FormData(form),
      ends = endsBefore();
    n === "_win" ? data.set("_more", askedWindow) : data.set("_chg", n.slice(1));
    const r = await send(form, data);
    if (r && r.left) return;
    if (!r || r.left) {
      pendingFields.includes(n) || pendingFields.unshift(n);
      markSync(form, "offline");
      scheduleRetry();
      break;
    }
    retryDelay = 0;
    changing = [n];
    if (!failed(r)) {
      await applyAnswer(r);
      endsAfter(ends);
    }
    changing = null;
    chosenMenu = 0;
    loadModules();
  }
  queueRunning = 0;
  if (!pendingFields.length) {
    markSync(currentForm(), null);
    draftModule && draftModule.c();
  }
  releasePress(form);
  markBusy(form);
}
let retryDelay = 0,
  retryTimer = 0;
const markSync = (form, v) => form && (v ? form.setAttribute("data-aioros-sync", v) : form.removeAttribute("data-aioros-sync")),
  scheduleRetry = () => {
    clearTimeout(retryTimer);
    retryTimer = setTimeout(() => {
      retryTimer = 0;
      posting || queueRunning || postPendingFields();
    }, Math.min(3e4, 1e3 * 2 ** retryDelay++));
  };
addEventListener("online", () => {
  reopenNow();
  if (pendingFields.length) {
    clearTimeout(retryTimer);
    retryDelay = 0;
    posting || queueRunning || postPendingFields();
  }
});
const hasUnsavedChanges = () => {
  const form = currentForm();
  if (!form) return false;
  if (pendingFields.length || form.hasAttribute("data-aioros-sync")) return true;
  const lo = new Set([...form.querySelectorAll("[data-aioros-local]")].map(x => x.name));
  for (const e of form.elements) {
    if (!e.name || e.disabled || lo.has(e.name) || /^(hidden|file|submit|button|reset|image)$/.test(e.type)) continue;
    if (e.type === "checkbox" || e.type === "radio") {
      if (e.checked !== e.defaultChecked) return true;
    } else if (e.tagName === "SELECT") {
      for (const o of e.options) if (o.selected !== o.defaultSelected) return true;
    } else if (e.value !== e.defaultValue) return true;
  }
  return false;
};
addEventListener("beforeunload", e => {
  if (!leaving && hasUnsavedChanges()) {
    e.preventDefault();
    e.returnValue = "unsaved";
  }
});
const dropSelector = "[data-drop]",
  dragSelector = "[data-drag]";
let dragging = null,
  pressed = null,
  swallowClick = false,
  announcer = null;
const itemHolder = b => {
    const xs = [...b.querySelectorAll(dragSelector)].filter(x => x.closest(dropSelector) === b);
    let c2 = xs.length > 1 ? xs[0].parentElement : b;
    while (c2 !== b && !xs.every(x => c2.contains(x))) c2 = c2.parentElement;
    return c2;
  },
  itemRows = h => [...h.children].filter(x => x.matches(dragSelector) || x.querySelector(dragSelector)),
  dropLists = () => [...document.querySelectorAll(dropSelector)],
  itemRect = x => (x.matches(dragSelector) ? x : x.querySelector(dragSelector)).getBoundingClientRect(),
  isBusy = b => posting || b.hasAttribute("aria-busy"),
  itemName = x => x.getAttribute("aria-label") || (x.innerText || "").trim().split("\n")[0],
  announce = t => {
    if (!announcer) {
      announcer = document.createElement("div");
      announcer.setAttribute("aria-live", "assertive");
      announcer.className = "aioros-live";
      document.body.append(announcer);
    }
    announcer.textContent = t;
  };
function liftItem(item) {
  const holder = itemHolder(item.closest(dropSelector));
  let row = item;
  while (row.parentElement !== holder) row = row.parentElement;
  item.setAttribute("data-dragging", "");
  return {
    it: item,
    el: row,
    from: holder,
    next: row.nextSibling
  };
}
function putBack(drag) {
  drag.it.removeAttribute("data-dragging");
  drag.from.insertBefore(drag.el, drag.next && drag.next.parentNode === drag.from ? drag.next : null);
  settleCopy(drag);
}
const reducedMotion = () => matchMedia("(prefers-reduced-motion: reduce)").matches;
function liftCopy(drag, pointerX, pointerY) {
  const box = drag.it.getBoundingClientRect(),
    copy = drag.it.cloneNode(true);
  ["data-dragging", "data-drag", "id", "tabindex"].forEach(a => copy.removeAttribute(a));
  copy.querySelectorAll("[name],[id]").forEach(n => {
    n.removeAttribute("name");
    n.removeAttribute("id");
  });
  copy.setAttribute("data-aioros-drag-overlay", "");
  copy.setAttribute("aria-hidden", "true");
  Object.assign(copy.style, {
    position: "fixed",
    left: box.left + "px",
    top: box.top + "px",
    width: box.width + "px",
    height: box.height + "px",
    margin: "0",
    pointerEvents: "none",
    zIndex: "2147483646",
    boxSizing: "border-box",
    transition: "none",
    boxShadow: "0 12px 28px rgba(0,0,0,.18),0 2px 6px rgba(0,0,0,.12)"
  });
  document.body.append(copy);
  Object.assign(drag, {
    o: copy,
    dx: pointerX - box.left,
    dy: pointerY - box.top,
    ox: box.left,
    oy: box.top
  });
  followPointer(drag, pointerX, pointerY);
}
function followPointer(drag, pointerX, pointerY) {
  if (drag.o) drag.o.style.transform = "translate(" + (pointerX - drag.dx - drag.ox) + "px," + (pointerY - drag.dy - drag.oy) + "px)" + (reducedMotion() ? "" : " rotate(1.5deg) scale(1.02)");
}
function settleCopy(drag) {
  const copy = drag.o;
  if (!copy) return;
  drag.o = null;
  if (reducedMotion()) {
    copy.remove();
    return;
  }
  const box = drag.it.getBoundingClientRect(),
    animation = copy.animate([{
      transform: copy.style.transform
    }, {
      transform: "translate(" + (box.left - drag.ox) + "px," + (box.top - drag.oy) + "px)"
    }], {
      duration: 180,
      easing: "cubic-bezier(.2,0,0,1)"
    });
  animation.onfinish = animation.oncancel = () => copy.remove();
}
function placeDragged(list, index) {
  const holder = itemHolder(list),
    from = dragging.el.parentElement,
    others = itemRows(holder).filter(x => x !== dragging.el);
  if (from === holder && itemRows(holder).indexOf(dragging.el) === index) return;
  const moved = [...new Set([...itemRows(holder), ...itemRows(from)])],
    boxes = new Map(moved.map(x => [x, x.getBoundingClientRect()]));
  others[index] ? others[index].before(dragging.el) : others.length ? others[others.length - 1].after(dragging.el) : holder.append(dragging.el);
  if (!reducedMotion()) moved.forEach(x => {
    const p = boxes.get(x),
      q2 = x.getBoundingClientRect(),
      dx = p.left - q2.left,
      dy2 = p.top - q2.top;
    if (dx || dy2) x.animate([{
      transform: "translate(" + dx + "px," + dy2 + "px)"
    }, {
      transform: "none"
    }], {
      duration: 150,
      easing: "ease-out"
    });
  });
}
function describePosition() {
  const holder = dragging.el.parentElement,
    list = holder.closest(dropSelector),
    rows = itemRows(holder);
  return itemName(dragging.it) + ", position " + (rows.indexOf(dragging.el) + 1) + " of " + rows.length + " in " + (list.getAttribute("aria-label") || "list " + (dropLists().indexOf(list) + 1));
}
async function dropDragged(drag) {
  drag.it.removeAttribute("data-dragging");
  settleCopy(drag);
  const h = drag.el.parentElement,
    b = h.closest(dropSelector),
    form = currentForm();
  if (h === drag.from && drag.el.nextSibling === drag.next) return;
  const bs = [...new Set([drag.from.closest(dropSelector), b])],
    data = new FormData(form);
  bs.forEach(x => x.setAttribute("aria-busy", "true"));
  data.set("_btn", b.getAttribute("data-drop") + "|" + itemRows(h).indexOf(drag.el) + "|" + drag.it.getAttribute("data-drag"));
  const r = await send(form, data);
  if (r && r.left) return;
  bs.forEach(x => x.removeAttribute("aria-busy"));
  if (failed(r)) {
    putBack(drag);
    announce("The move failed. " + itemName(drag.it) + " is back in its place.");
  } else await applyAnswer(r);
  postPendingFields();
  markBusy(form);
}
document.addEventListener("pointerdown", e => {
  swallowClick = false;
  const it = !e.button && e.target.closest && e.target.closest(dragSelector),
    b = it && it.closest(dropSelector);
  if (!b || dragging || isBusy(b) || e.target.closest("button,a,input,select,textarea")) return;
  pressed = {
    it,
    x: e.clientX,
    y: e.clientY,
    id: e.pointerId,
    t: e.pointerType === "touch" ? Date.now() + 200 : 0
  };
});
document.addEventListener("touchmove", e => {
  if (dragging || pressed && pressed.t && Date.now() >= pressed.t) e.preventDefault();
}, {
  passive: false
});
document.addEventListener("pointermove", e => {
  if (pressed && e.pointerId === pressed.id && !dragging) {
    if (Math.hypot(e.clientX - pressed.x, e.clientY - pressed.y) < 5) return;
    if (Date.now() < pressed.t) {
      pressed = null;
      return;
    }
    dragging = liftItem(pressed.it);
    dragging.id = pressed.id;
    pressed = null;
    liftCopy(dragging, e.clientX, e.clientY);
  }
  if (!dragging || e.pointerId !== dragging.id) return;
  e.preventDefault();
  followPointer(dragging, e.clientX, e.clientY);
  const t = document.elementFromPoint(e.clientX, e.clientY),
    b = t && t.closest(dropSelector);
  if (!b || isBusy(b)) return;
  const s = getComputedStyle(itemHolder(b)),
    row = s.display.includes("flex") && s.flexDirection.startsWith("row"),
    xs = itemRows(itemHolder(b)).filter(x => x !== dragging.el),
    i = xs.findIndex(x => {
      const q2 = itemRect(x);
      return row ? e.clientX < q2.left + q2.width / 2 : e.clientY < q2.top + q2.height / 2;
    });
  placeDragged(b, i < 0 ? xs.length : i);
});
document.addEventListener("pointerup", e => {
  pressed = null;
  if (!dragging || e.pointerId !== dragging.id) return;
  const d = dragging;
  dragging = null;
  swallowClick = true;
  dropDragged(d);
});
document.addEventListener("pointercancel", () => {
  pressed = null;
  if (dragging && dragging.id !== void 0) {
    putBack(dragging);
    dragging = null;
  }
});
document.addEventListener("click", e => {
  if (swallowClick) {
    swallowClick = false;
    e.preventDefault();
    e.stopPropagation();
  }
}, true);
document.addEventListener("keydown", e => {
  const it = e.target,
    k = e.key;
  if (!it.matches || !it.matches(dragSelector) || !it.closest(dropSelector)) return;
  if (!dragging) {
    if ((k === " " || k === "Enter") && !isBusy(it.closest(dropSelector))) {
      e.preventDefault();
      dragging = liftItem(it);
      announce("Picked up " + itemName(it) + ". Use the arrow keys to move, Space to drop, Escape to cancel.");
    }
    return;
  }
  if (dragging.it !== it || dragging.id !== void 0) return;
  e.preventDefault();
  if (k === " " || k === "Enter") {
    const d = dragging,
      w = describePosition();
    dragging = null;
    announce("Dropped " + w + ".");
    dropDragged(d);
    return;
  }
  if (k === "Escape") {
    putBack(dragging);
    dragging = null;
    it.focus();
    announce("Movement cancelled. " + itemName(it) + " is back in its place.");
    return;
  }
  const o = dragging.el.parentElement,
    b = o.closest(dropSelector),
    i = itemRows(o).indexOf(dragging.el),
    ls = dropLists(),
    h = k === "ArrowLeft" ? -1 : k === "ArrowRight" ? 1 : 0,
    t = h && ls[ls.indexOf(b) + h];
  if (k === "ArrowUp") placeDragged(b, Math.max(0, i - 1));else if (k === "ArrowDown") placeDragged(b, i + 1);else if (t && !isBusy(t)) placeDragged(t, i);else return;
  it.focus();
  announce(describePosition());
});
const darkScheme = matchMedia("(prefers-color-scheme: dark)");
function syncSystemTheme() {
  const v = darkScheme.matches ? "dark" : "light",
    k = document.cookie;
  if (!k.includes("theme-system=" + v)) document.cookie = "theme-system=" + v + ";path=/;max-age=31536000;samesite=lax" + (isSecureContext ? ";secure" : "");
  if (/(^|; )theme=system/.test(k) && getComputedStyle(document.documentElement).colorScheme !== v) go(location.href, false, true, 1);
}
darkScheme.addEventListener("change", syncSystemTheme);
syncSystemTheme();
addEventListener("popstate", () => {
  if (pageAddress() === shownAddress) return;
  const index = history.state?.aiorosIndex ?? 0;
  goingBack = index < historyIndex;
  historyIndex = index;
  shownAddress = pageAddress();
  pendingFields.length = 0;
  leave();
  stepFrom = history.state?.aiorosFrom || null;
  go(location.href, false).finally(() => stepFrom = null);
});
document.addEventListener("visibilitychange", reopenNow);
addEventListener("pagehide", () => {
  clearTimeout(reopenTimer);
  reopenTimer = 0;
  reopenWanted = false;
  stream && stream.close();
  stream = null;
  streamedUrl = null;
});
addEventListener("pageshow", e => {
  e.persisted && openLiveStream();
});
openPrompts();
openLiveStream();
loadModules();
(window.requestIdleCallback || setTimeout)(fetchTemplate);
