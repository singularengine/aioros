const marks = "data-aioros-events",
  tokenOf = e => e.getAttribute("data-aioros-event"),
  handles = (e, k) => (e.getAttribute(marks) || "").includes(k),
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
  }), { threshold: steps });
const num = v => String(Math.round(v * 100) / 100),
  modifiers = e => (e.altKey ? 1 : 0) | (e.ctrlKey ? 2 : 0) | (e.shiftKey ? 4 : 0) | (e.metaKey ? 8 : 0),
  kindOf = e => e.pointerType === "touch" ? "t" : e.pointerType === "pen" ? "p" : "m",
  at = (el, x, y) => {
    const r = el.getBoundingClientRect();
    return num(x - r.left) + "," + num(y - r.top);
  },
  pointer = (el, e) => at(el, e.clientX, e.clientY) + "," + modifiers(e) + "," + kindOf(e),
  viewport = el => {
    const r = el.getBoundingClientRect(),
      d = document.documentElement;
    return [-r.left, -r.top, d.clientWidth, d.clientHeight].map(num).join(",");
  };
let drag = null;
function post(el, kind, args, coalesce) {
  const form = el.closest("form");
  if (!form || !handles(el, kind)) return;
  const value = tokenOf(el) + "|" + kind + "|" + args;
  if (form.getAttribute("aria-busy") === "true") {
    if (coalesce) pending.set(el, kind);
    return;
  }
  const b = document.createElement("button");
  b.type = "submit";
  b.name = "_evt";
  b.value = value;
  b.hidden = true;
  form.append(b);
  form.requestSubmit(b);
  b.remove();
}
function dropOn(target, x, y) {
  const d = drag;
  drag = null;
  if (!d || !target || !d.el.isConnected) return;
  const form = d.el.closest("form");
  form && handles(d.el, "g") && post(d.el, "g", d.at + "|" + tokenOf(target) + "|" + at(target, x, y));
}
const target = (x, y) => {
  const e = document.elementFromPoint(x, y);
  return e && e.closest(`[${marks}*="o"]`);
};
function bind(el) {
  bound.add(el);
  el.addEventListener("pointerenter", e => post(el, "e", pointer(el, e)));
  el.addEventListener("pointerleave", e => post(el, "x", pointer(el, e)));
  el.addEventListener("click", e => e.detail <= 1 && e.button === 0 && post(el, "t", pointer(el, e)));
  el.addEventListener("dblclick", e => post(el, "d", pointer(el, e)));
  el.addEventListener("contextmenu", e => {
    if (!handles(el, "c")) return;
    e.preventDefault();
    post(el, "c", at(el, e.clientX, e.clientY) + "," + modifiers(e) + ",m");
  });
  el.addEventListener("keyup", e => post(el, "k", modifiers(e) + "|" + e.code + "|" + e.key));
  el.addEventListener("dragstart", e => {
    if (!handles(el, "g") || e.target !== el && !el.contains(e.target)) return;
    e.stopPropagation();
    drag = { el, at: pointer(el, e) };
    e.dataTransfer.effectAllowed = "all";
    e.dataTransfer.setData("text/plain", "");
  });
  el.addEventListener("dragover", e => {
    if (!drag || !handles(el, "o")) return;
    e.preventDefault();
    e.stopPropagation();
  });
  el.addEventListener("drop", e => {
    if (!drag || !handles(el, "o")) return;
    e.preventDefault();
    e.stopPropagation();
    dropOn(el, e.clientX, e.clientY);
  });
  el.addEventListener("pointerdown", e => {
    if (e.pointerType !== "touch" || !handles(el, "g") || !document.querySelector(`[${marks}*="o"]`)) return;
    drag = { el, at: pointer(el, e), touch: e.pointerId };
  });
}
document.addEventListener("pointerup", e => drag && drag.touch === e.pointerId && dropOn(target(e.clientX, e.clientY), e.clientX, e.clientY));
document.addEventListener("pointercancel", e => drag && drag.touch === e.pointerId && (drag = null));
document.addEventListener("dragend", () => drag = null);
function init() {
  const drops = !!document.querySelector(`[${marks}*="o"]`);
  document.querySelectorAll(`[${marks}]`).forEach(el => {
    bound.has(el) || bind(el);
    if (handles(el, "g") && drops && !el.draggable) {
      el.draggable = true;
      el.style.touchAction = "none";
    }
    if (handles(el, "v")) {
      if (!seen.has(el)) observer.observe(el);
    } else if (seen.has(el)) {
      observer.unobserve(el);
      seen.delete(el);
    }
  });
  const waiting = [...pending];
  pending.clear();
  waiting.forEach(([el, kind]) => el.isConnected && handles(el, kind) && post(el, kind, viewport(el), 1));
}
init();
export default { i: init };
