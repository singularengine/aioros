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
