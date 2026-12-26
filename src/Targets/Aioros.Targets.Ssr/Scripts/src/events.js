const marks = "data-aioros-events",
  tokenOf = e => e.getAttribute("data-aioros-event"),
  handles = (e, k) => (e.getAttribute(marks) || "").includes(k),
  marked = (e, k) => e instanceof Element ? e.closest(`[${marks}*="${k}"]`) : null,
  byToken = t => t && document.querySelector(`[data-aioros-event="${CSS.escape(t)}"]`),
  bound = new WeakSet(),
  seen = new WeakMap(),
  pending = new Map(),
  steps = Array.from({ length: 11 }, (_, i) => i / 10),
  observer = new IntersectionObserver(es => es.forEach(e => {
    const was = seen.get(e.target),
      step = e.isIntersecting ? Math.round(e.intersectionRatio * 10) : -1;
    seen.set(e.target, step);
    if (was === undefined && step < 0 || was === step) return;
    post(e.target, "v", viewport(e.target), 1);
  }), { threshold: steps }),
  sized = new ResizeObserver(es => es.forEach(e => redraw(e.target)));
const num = v => String(Math.round(v * 100) / 100),
  modifiers = e => (e.altKey ? 1 : 0) | (e.ctrlKey ? 2 : 0) | (e.shiftKey ? 4 : 0) | (e.metaKey ? 8 : 0),
  kindOf = e => e.pointerType === "touch" ? "t" : e.pointerType === "pen" ? "p" : "m",
  size = el => {
    const r = el.getBoundingClientRect();
    return num(r.width) + "," + num(r.height);
  },
  at = (el, x, y) => {
    const r = el.getBoundingClientRect();
    return num(x - r.left) + "," + num(y - r.top);
  },
  place = (el, x, y) => at(el, x, y) + "," + size(el),
  pointer = (el, e) => at(el, e.clientX, e.clientY) + "," + modifiers(e) + "," + kindOf(e) + "," + size(el),
  viewport = el => {
    const r = el.getBoundingClientRect(),
      d = document.documentElement;
    return [-r.left, -r.top, d.clientWidth, d.clientHeight].map(num).join(",");
  };
const drawnWidth = el => num(el.getBoundingClientRect().width),
  drawnAt = el => {
    const svg = el.tagName.toLowerCase() === "svg" ? el : el.querySelector("svg");
    return svg ? num(svg.width.baseVal.value) : null;
  };
function redraw(el) {
  const at = drawnAt(el), width = drawnWidth(el);
  if (at !== null && width !== "0" && Math.abs(width - at) >= 1) post(el, "w", width, 1);
}
let drag = null,
  later = null;
function submit(form, value) {
  const b = document.createElement("button");
  b.type = "submit";
  b.name = "_evt";
  b.value = value;
  b.hidden = true;
  form.append(b);
  form.requestSubmit(b);
  b.remove();
}
function post(el, kind, args, coalesce) {
  const form = el.closest("form");
  if (!form || !handles(el, kind === "h" ? "g" : kind)) return;
  const value = tokenOf(el) + "|" + kind + "|" + args;
  if (form.getAttribute("aria-busy") === "true") {
    if (coalesce === 1) pending.set(el, kind);
    else if (coalesce === 2) later = value;
    return;
  }
  submit(form, value);
}
function hover(x, y, over) {
  const d = drag,
    el = d && byToken(d.token);
  if (!el || over === d.over) return;
  const left = d.over;
  d.over = over;
  if (!(left && handles(left, "h")) && !(over && handles(over, "h"))) return;
  post(el, "h", d.at + "|" + (left ? tokenOf(left) + "|" + place(left, x, y) : "|") + "|" + (over ? tokenOf(over) + "|" + place(over, x, y) : "|"), 2);
}
function dropOn(target, x, y) {
  const d = drag;
  drag = null;
  const el = d && byToken(d.token);
  if (!el || !target) return;
  post(el, "g", d.at + "|" + tokenOf(target) + "|" + place(target, x, y), 2);
}
const target = (x, y) => marked(document.elementFromPoint(x, y), "o");
function bind(el) {
  bound.add(el);
  if (handles(el, "f")) bindPull(el);
  el.addEventListener("pointerenter", e => post(el, "e", pointer(el, e)));
  el.addEventListener("pointerleave", e => post(el, "x", pointer(el, e)));
  el.addEventListener("dragstart", e => {
    if (!handles(el, "g") || e.target !== el && !el.contains(e.target) || drag) return;
    drag = { token: tokenOf(el), at: pointer(el, e), over: null };
    e.dataTransfer.effectAllowed = "all";
    e.dataTransfer.setData("text/plain", "");
  });
  el.addEventListener("pointerdown", e => {
    if (e.pointerType !== "touch" || !handles(el, "g") || !document.querySelector(`[${marks}*="o"]`)) return;
    drag = { token: tokenOf(el), at: pointer(el, e), touch: e.pointerId, over: null };
  });
}
const holdAfter = 300,
  holdSlop = 4,
  mostSteps = 64,
  busy = form => !form || form.getAttribute("aria-busy") === "true";
let held = null,
  swiping = null,
  pulling = null,
  repeating = null,
  queued = null,
  swallow = 0;
function press(e) {
  swallow = 0;
  if (e.button !== 0) return;
  const h = marked(e.target, "n");
  if (h) {
    const args = pointer(h, e);
    held = { el: h, id: e.pointerId, x: e.clientX, y: e.clientY, args, on: false };
    held.timer = setTimeout(() => {
      if (!held || held.el !== h || held.dead) return;
      held.on = true;
      post(h, "n", "s|" + args);
    }, holdAfter);
  }
  const s = marked(e.target, "s"),
    [axes, mouse, by] = (s && s.getAttribute("data-aioros-swiper") || "").split(" ");
  if (s && axes && (e.pointerType !== "mouse" || mouse === "m"))
    swiping = { el: s, id: e.pointerId, x: e.clientX, y: e.clientY, h: axes.includes("x"), v: axes.includes("y"), by: +by, on: false, steps: [], vx: 0, vy: 0, t: 0 };
  const r = e.target instanceof Element && e.target.closest("[data-aioros-repeat]");
  if (r && !r.disabled) repeat(r);
}
function moveHold(e) {
  const h = held;
  if (!h || h.dead || h.id !== e.pointerId || Math.abs(e.clientX - h.x) < holdSlop && Math.abs(e.clientY - h.y) < holdSlop) return;
  clearTimeout(h.timer);
  h.dead = true;
  if (h.on) post(h.el, "n", "c|" + h.args, 2);
}
function releaseHold(e) {
  const h = held;
  if (!h || h.id !== e.pointerId) return;
  clearTimeout(h.timer);
  held = null;
  const tap = e.pointerType === "mouse" ? 4 : 10;
  if (h.dead && (Math.abs(e.clientX - h.x) > tap || Math.abs(e.clientY - h.y) > tap) || h.on) swallow = 1;
  if (h.on && !h.dead) post(h.el, "n", "e|" + h.args, 2);
}
function moveSwipe(e) {
  const s = swiping;
  if (!s || s.id !== e.pointerId) return;
  if (!s.on) {
    const h = s.h && Math.abs(s.x - e.clientX) > s.by,
      v = s.v && Math.abs(s.y - e.clientY) > s.by;
    if (!h && !v) return;
    s.on = true;
    s.x = h ? s.x - (s.x >= e.clientX ? s.by : -s.by) : e.clientX;
    s.y = v ? s.y - (s.y >= e.clientY ? s.by : -s.by) : e.clientY;
    try {
      s.el.setPointerCapture(e.pointerId);
    } catch {}
  }
  const dx = s.x - e.clientX,
    dy = s.y - e.clientY,
    t = e.timeStamp / 1000;
  if (s.t && t > s.t) {
    s.vx = s.vx * 0.5 + dx / (t - s.t) * 0.5;
    s.vy = s.vy * 0.5 + dy / (t - s.t) * 0.5;
  }
  s.t = t;
  const last = s.steps.length === mostSteps && s.steps[mostSteps - 1];
  if (last) {
    last[0] += dx;
    last[1] += dy;
    last[2] = s.vx;
    last[3] = s.vy;
  } else s.steps.push([dx, dy, s.vx, s.vy]);
  s.x = e.clientX;
  s.y = e.clientY;
}
function endSwipe(e) {
  const s = swiping;
  if (!s || s.id !== e.pointerId) return;
  swiping = null;
  if (!s.on) return;
  swallow = 1;
  post(s.el, "s", s.steps.map(step => step.map(num).join(",")).join(";") + "|" + num(s.vx) + "," + num(s.vy), 2);
}
const pullAxis = d => d === "down" ? [0, 1] : d === "up" ? [0, -1] : d === "right" ? [1, 0] : [-1, 0],
  scrolls = n => {
    const c = getComputedStyle(n);
    return /auto|scroll/.test(c.overflowY + c.overflowX) && (n.scrollHeight > n.clientHeight || n.scrollWidth > n.clientWidth);
  },
  scrollerIn = (el, t) => {
    for (let n = t instanceof Element ? t : null; n && el.contains(n); n = n.parentElement) if (scrolls(n)) return n;
    return null;
  },
  atEdge = (n, [ax, ay]) => !n || (ay > 0 ? n.scrollTop <= 0 : ay < 0 ? n.scrollTop + n.clientHeight >= n.scrollHeight - 1 : ax > 0 ? n.scrollLeft <= 0 : n.scrollLeft + n.clientWidth >= n.scrollWidth - 1);
function pullFrom(el, id, x, y, target) {
  const [d, by] = el.getAttribute("data-aioros-pull").split(" "),
    axis = pullAxis(d),
    scroller = scrollerIn(el, target);
  pulling = atEdge(scroller, axis) ? { el, id, x, y, axis, by: +by, scroller, far: 0 } : null;
}
function pullTo(id, x, y, e) {
  const p = pulling;
  if (!p || p.id !== id) return;
  p.far = (x - p.x) * p.axis[0] + (y - p.y) * p.axis[1];
  if (p.far > 0 && atEdge(p.scroller, p.axis) && e.cancelable) e.preventDefault();
}
function pullEnd(id) {
  const p = pulling;
  if (!p || p.id !== id) return;
  pulling = null;
  if (p.far >= p.by) post(p.el, "f", "", 2);
}
function bindPull(el) {
  const touch = e => e.changedTouches[0];
  el.addEventListener("touchstart", e => e.touches.length === 1 && pullFrom(el, "t" + touch(e).identifier, touch(e).clientX, touch(e).clientY, e.target), { passive: true });
  el.addEventListener("touchmove", e => pullTo("t" + touch(e).identifier, touch(e).clientX, touch(e).clientY, e), { passive: false });
  el.addEventListener("touchend", e => pullEnd("t" + touch(e).identifier));
  el.addEventListener("touchcancel", () => pulling = null);
  el.addEventListener("pointerdown", e => e.pointerType === "mouse" && e.button === 0 && el.getAttribute("data-aioros-pull").endsWith(" m") && pullFrom(el, e.pointerId, e.clientX, e.clientY, e.target));
  el.addEventListener("pointermove", e => e.pointerType === "mouse" && pullTo(e.pointerId, e.clientX, e.clientY, e));
  el.addEventListener("pointerup", e => e.pointerType === "mouse" && pullEnd(e.pointerId));
}
function repeat(b) {
  stopRepeat();
  const [delay, every] = b.getAttribute("data-aioros-repeat").split(" ").map(Number),
    r = repeating = { b };
  const tick = () => {
    if (repeating !== r) return;
    enqueue(b);
    flushRepeat();
    r.timer = setTimeout(tick, every);
  };
  r.timer = setTimeout(tick, delay);
}
function stopRepeat() {
  if (repeating) clearTimeout(repeating.timer);
  repeating = null;
}
function enqueue(b) {
  queued = queued && queued.n === b.name && queued.v === b.value ? queued : { n: b.name, v: b.value, count: 0, form: b.closest("form") };
  queued.count++;
}
function flushRepeat() {
  const q = queued;
  if (!q || !q.count) return;
  const form = q.form && q.form.isConnected ? q.form : document.querySelector("form");
  if (busy(form)) return;
  const b = [...form.elements].find(x => x.name === q.n && x.value === q.v && !x.disabled);
  q.count--;
  if (!q.count) queued = null;
  b && form.requestSubmit(b);
}
new MutationObserver(() => queued && flushRepeat()).observe(document.documentElement, { subtree: true, attributes: true, attributeFilter: ["aria-busy"] });
addEventListener("click", e => {
  const b = e.target instanceof Element && e.target.closest("[data-aioros-repeat]");
  if (b && (queued || busy(b.closest("form")))) {
    e.preventDefault();
    enqueue(b);
    return;
  }
  if (!swallow) return;
  swallow = 0;
  e.preventDefault();
  e.stopImmediatePropagation();
}, true);
document.addEventListener("pointerdown", press);
document.addEventListener("pointermove", e => {
  moveHold(e);
  moveSwipe(e);
});
document.addEventListener("pointerup", e => {
  releaseHold(e);
  endSwipe(e);
  stopRepeat();
});
document.addEventListener("pointercancel", e => {
  if (held && held.id === e.pointerId) {
    clearTimeout(held.timer);
    held.on && !held.dead && post(held.el, "n", "c|" + held.args, 2);
    held = null;
  }
  endSwipe(e);
  stopRepeat();
});
document.addEventListener("contextmenu", e => held && held.on && !held.dead && e.preventDefault(), true);
document.addEventListener("keydown", e => {
  swallow = 0;
  const r = e.key === " " && !e.repeat && e.target instanceof Element && e.target.closest("[data-aioros-repeat]");
  r && !r.disabled && repeat(r);
});
document.addEventListener("keyup", e => e.key === " " && stopRepeat());
function gesture(kind, e) {
  const el = marked(e.target, kind);
  if (!el) return false;
  post(el, kind, pointer(el, e));
  return true;
}
document.addEventListener("click", e => e.detail <= 1 && e.button === 0 && (gesture("t", e) || gesture("p", e)));
document.addEventListener("dblclick", e => gesture("d", e));
document.addEventListener("contextmenu", e => {
  const el = marked(e.target, "c");
  if (!el) return;
  e.preventDefault();
  post(el, "c", at(el, e.clientX, e.clientY) + "," + modifiers(e) + ",m," + size(el));
});
document.addEventListener("keyup", e => {
  const el = marked(e.target, "k");
  if (!el) return;
  const r = (e.target instanceof Element ? e.target : el).getBoundingClientRect();
  post(el, "k", modifiers(e) + "|" + e.code + "|" + e.key + "|" + place(el, r.left + r.width / 2, r.top + r.height / 2));
});
document.addEventListener("dragover", e => {
  if (!drag || drag.touch !== undefined) return;
  const over = marked(e.target, "o");
  if (over) e.preventDefault();
  hover(e.clientX, e.clientY, over);
});
document.addEventListener("drop", e => {
  if (!drag || drag.touch !== undefined) return;
  const over = marked(e.target, "o");
  if (!over) return;
  e.preventDefault();
  dropOn(over, e.clientX, e.clientY);
});
document.addEventListener("pointermove", e => drag && drag.touch === e.pointerId && hover(e.clientX, e.clientY, target(e.clientX, e.clientY)));
document.addEventListener("pointerup", e => drag && drag.touch === e.pointerId && dropOn(target(e.clientX, e.clientY), e.clientX, e.clientY));
document.addEventListener("pointercancel", e => drag && drag.touch === e.pointerId && (drag = null));
document.addEventListener("dragend", () => drag = null);
function init() {
  const drops = !!document.querySelector(`[${marks}*="o"]`);
  if (drag && drag.over && !drag.over.isConnected) drag.over = byToken(tokenOf(drag.over));
  document.querySelectorAll(`[${marks}]`).forEach(el => {
    bound.has(el) || bind(el);
    if (handles(el, "g") && drops && !el.draggable) {
      el.draggable = true;
      el.style.touchAction = "none";
    }
    if (handles(el, "w")) {
      sized.observe(el);
      redraw(el);
    }
    if (handles(el, "v")) {
      if (!seen.has(el)) observer.observe(el);
    } else if (seen.has(el)) {
      observer.unobserve(el);
      seen.delete(el);
    }
  });
  const waiting = [...pending],
    next = later;
  pending.clear();
  later = null;
  if (next) {
    waiting.forEach(([el, kind]) => pending.set(el, kind));
    const form = byToken(next.split("|")[0])?.closest("form");
    form && submit(form, next);
    return;
  }
  waiting.forEach(([el, kind]) => el.isConnected && handles(el, kind) && (kind === "w" ? redraw(el) : post(el, kind, viewport(el), 1)));
}
init();
export default { i: init };
