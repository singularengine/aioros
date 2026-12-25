const transitionAttribute = "data-aioros-transition",
  leavingAttribute = "data-aioros-leaving",
  reducedMotion = matchMedia("(prefers-reduced-motion: reduce)"),
  written = new WeakMap();
const leaving = n => n.nodeType === 1 && n.hasAttribute(leavingAttribute);
function init() {
  document.querySelectorAll(`[${transitionAttribute}]`).forEach(e => written.has(e) || written.set(e, e.innerHTML));
}
function before(current, next, retired) {
  const was = written.has(current) ? written.get(current) : current.innerHTML,
    now = next.innerHTML;
  written.set(current, now);
  if (was === now || reducedMotion.matches || !next.getAttribute(transitionAttribute)) return null;
  const layer = document.createElement("div");
  layer.setAttribute(leavingAttribute, "");
  layer.inert = true;
  layer.className = current.className;
  layer.style.cssText = "position:absolute;inset:0;width:auto;height:auto;margin:0;pointer-events:none";
  current.childNodes.forEach(n => leaving(n) || layer.appendChild(n.cloneNode(true)));
  layer.querySelectorAll("[name],[id],[form]").forEach(x => ["name", "id", "form"].forEach(a => x.removeAttribute(a)));
  layer._s = retired || [];
  return layer;
}
function after(current, layer) {
  const entering = [...current.children].filter(n => !leaving(n)),
    runs = [];
  const held = layer._s.filter(s => !s.isConnected).map(s => {
    const c = s.cloneNode(true);
    c.removeAttribute("data-aioros-style");
    c.setAttribute("data-aioros-held", "");
    return document.head.appendChild(c);
  }),
    gone = () => {
      layer.remove();
      held.forEach(s => s.remove());
    };
  current.appendChild(layer);
  for (const part of current.getAttribute(transitionAttribute).split(";")) {
    const [kind, duration, out, into, forward, depth] = part.trim().split(" "),
      d = +duration;
    if (kind === "turn-x" || kind === "turn-y") {
      const across = kind === "turn-x",
        box = current.getBoundingClientRect(),
        length = across ? box.width : box.height,
        side = forward === "0" ? -90 : 90,
        turn = angle => `perspective(${depth === "_" ? length : +depth}px) translateZ(${-length / 2}px) rotate${across ? "Y" : "X"}(${angle}deg) translateZ(${length / 2}px)`;
      runs.push(layer.animate([{ transform: turn(0) }, { transform: turn(-side) }], { duration: d, easing: out, fill: "forwards" }));
      entering.forEach(n => n.animate([{ transform: turn(side) }, { transform: turn(0) }], { duration: d, easing: into }));
    } else if (kind === "fade") {
      runs.push(layer.animate([{ opacity: 1 }, { opacity: 0 }], { duration: d, easing: out, fill: "forwards" }));
      entering.forEach(n => n.animate([{ opacity: 0 }, { opacity: 1 }], { duration: d, easing: into }));
    } else {
      const axis = kind === "slide-y" ? "Y" : "X",
        side = forward === "0" ? -100 : 100;
      runs.push(layer.animate([{ transform: `translate${axis}(0)` }, { transform: `translate${axis}(${-side}%)` }], { duration: d, easing: out, fill: "forwards" }));
      entering.forEach(n => n.animate([{ transform: `translate${axis}(${side}%)` }, { transform: `translate${axis}(0)` }], { duration: d, easing: into }));
    }
  }
  Promise.all(runs.map(a => a.finished)).then(gone, gone);
}
init();
export default { i: init, b: before, a: after, l: leaving };
