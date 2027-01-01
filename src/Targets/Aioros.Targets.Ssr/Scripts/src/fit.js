const fitAttribute = "data-aioros-fit",
  watched = new WeakSet(),
  sized = new WeakMap(),
  observer = new ResizeObserver(entries => entries.forEach(e => fit(e.target.closest(`[${fitAttribute}]`)))),
  changes = new MutationObserver(records => new Set(records.filter(r => r.attributeName !== "style" || !r.target.matches(".vbf")).map(r => r.target.parentElement?.closest(`[${fitAttribute}]`))).forEach(fit));
function laid(e, axis) {
  const length = parseFloat(getComputedStyle(e)[axis]);
  return length > 0 ? length : 0;
}
function scaling(stretch, direction, width, height, natural, tall) {
  let x = 1,
    y = 1;
  const across = width !== Infinity,
    down = height !== Infinity;
  if (stretch !== "n" && (across || down)) {
    x = natural === 0 ? 0 : width / natural;
    y = tall === 0 ? 0 : height / tall;
    if (!across) x = y;
    else if (!down) y = x;
    else if (stretch === "u") x = y = Math.min(x, y);
    else if (stretch === "c") x = y = Math.max(x, y);
    if (direction === "u") (x = Math.max(x, 1)), (y = Math.max(y, 1));
    if (direction === "d") (x = Math.min(x, 1)), (y = Math.min(y, 1));
  }
  return [x, y];
}
function room(box, mode, axis, natural, down) {
  if (mode === "f") {
    const c = getComputedStyle(box),
      limit = c[axis === "width" ? "maxWidth" : "maxHeight"],
      most = limit.endsWith("px") ? parseFloat(limit) : 0;
    return most > 0 ? Math.max(most, parseFloat(c[axis === "width" ? "minWidth" : "minHeight"]) || 0) : Infinity;
  }
  if (down && axis === "width" && (mode === "a" || mode === "r")) {
    let spacer = box.querySelector(":scope>svg.vbs");
    if (!spacer) {
      spacer = document.createElementNS("http://www.w3.org/2000/svg", "svg");
      spacer.setAttribute("class", "vbs");
      spacer.setAttribute("aria-hidden", "true");
      spacer.style.cssText = "display:block;height:0;max-width:100%";
      box.append(spacer);
    }
    spacer.setAttribute("width", natural);
    box.style.width = "";
    box.style.maxWidth = "100%";
    mode === "r" && (getComputedStyle(box.parentElement).display.includes("flex") ? box.style.alignSelf = "center" : box.style.justifySelf = "center");
    return laid(box, "width");
  }
  if (mode === "a") box.style[axis] = "100%";
  return laid(box, axis);
}
function spec(box) {
  const own = box.getAttribute(fitAttribute);
  return (own === "v" ? getComputedStyle(box).getPropertyValue("--aioros-fit").trim() : own).split(" ");
}
function fit(box) {
  const content = box && box.firstElementChild;
  if (!content) return;
  content.style.transform = "scale(0)";
  content.style.width = content.style.height = "";
  const [stretch, direction, across, unstacked, alignX, alignY, below, stacked] = spec(box),
    down = below && matchMedia(`(max-width:${below - 0.02}px)`).matches ? stacked : unstacked;
  const own = sized.get(box);
  if (own && box.style.height === own.set) box.style.height = own.was;
  const natural = Math.ceil(laid(content, "width") - 0.001),
    tall = Math.ceil(laid(content, "height") - 0.001),
    width = room(box, across, "width", natural, direction === "d"),
    height = room(box, down, "height", tall, false),
    [x, y] = scaling(stretch, direction, width, height, natural, tall),
    wide = natural * x,
    high = tall * y;
  if (across === "f" || across === "a" && direction !== "d") box.style.width = Math.min(wide, width) + "px";
  if (down === "f" || down === "a") {
    const was = own && box.style.height === own.set ? own.was : box.style.height;
    box.style.height = Math.min(high, height) + "px";
    sized.set(box, { set: box.style.height, was });
  }
  const boxed = laid(box, "width"),
    lofty = laid(box, "height"),
    [kx, tx] = wide < boxed - 0.01 ? [wide / boxed, (boxed - wide) * (alignX - 0.5)] : [1, 0],
    [ky, ty] = high < lofty - 0.01 ? [high / lofty, (lofty - high) * (alignY - 0.5)] : [1, 0];
  box.style.scale = kx === 1 && ky === 1 ? "" : `${kx} ${ky}`;
  box.style.translate = tx === 0 && ty === 0 ? "" : `${tx}px ${ty}px`;
  content.style.width = natural + "px";
  content.style.height = tall + "px";
  content.style.transform = kx && ky ? `scale(${x / kx},${y / ky})` : "scale(0)";
}
const shrinkAttribute = "data-aioros-shrink";
let resizing = false;
function frame(c) {
  return parseFloat(c.paddingLeft) + parseFloat(c.paddingRight) + parseFloat(c.borderLeftWidth) + parseFloat(c.borderRightWidth);
}
function stretched(c, own) {
  if (c.display === "block") return true;
  if (!c.display.includes("flex") || !c.flexDirection.startsWith("column")) return false;
  const align = own.alignSelf === "auto" ? c.alignItems : own.alignSelf;
  return align === "stretch" || align === "normal";
}
function margined(c) {
  const r = c.getBoundingClientRect(), s = getComputedStyle(c), left = r.left - parseFloat(s.marginLeft), right = r.right + parseFloat(s.marginRight);
  return { left, right, top: r.top, width: r.width && right - left };
}
function lines(e) {
  if (e.getAttribute(shrinkAttribute) === "items") return [...e.children].map(margined).filter(r => r.width > 0);
  const range = document.createRange();
  range.selectNodeContents(e);
  return [...range.getClientRects()].filter(r => r.width > 0);
}
function count(rects) {
  return new Set(rects.map(r => Math.round(r.top))).size;
}
const ownMaxWidths = new WeakMap();
function cap(e, width) {
  const own = ownMaxWidths.get(e);
  e.style.maxWidth = width === "" || !own ? width || own : `min(${own},${width})`;
}
function shrink() {
  const texts = [...document.querySelectorAll(`[${shrinkAttribute}]`)];
  texts.forEach(e => (ownMaxWidths.has(e) || ownMaxWidths.set(e, e.style.maxWidth), cap(e, "")));
  const widest = texts.map(e => {
    const rects = lines(e), many = count(rects);
    if (many < 2) return 0;
    const c = getComputedStyle(e), outer = c.boxSizing === "border-box", most = e.getBoundingClientRect().width - (outer ? 0 : frame(c));
    return { many, most, wide: Math.min(most, Math.ceil(Math.max(...rects.map(r => r.right)) - Math.min(...rects.map(r => r.left))) + (outer ? frame(c) : 0)) };
  });
  texts.forEach((e, i) => widest[i] && cap(e, widest[i].wide + "px"));
  texts.forEach((e, i) => {
    if (!widest[i] || count(lines(e)) <= widest[i].many) return;
    widest[i].wide = widest[i].most;
    cap(e, "");
  });
  const rooms = texts.map((e, i) => {
    const p = e.parentElement, c = p && getComputedStyle(p), own = getComputedStyle(e);
    if (!widest[i] || !c || !stretched(c, own)) return 0;
    return p.clientWidth - parseFloat(c.paddingLeft) - parseFloat(c.paddingRight) - parseFloat(own.marginLeft) - parseFloat(own.marginRight);
  });
  texts.forEach((e, i) => {
    if (rooms[i] > widest[i].wide + 0.5) cap(e, Math.min(rooms[i], widest[i].most) + "px");
  });
}
const dockAttribute = "data-aioros-dock";
function share(panel, horizontal, starts, ends) {
  const [template, start, end, length] = horizontal ? ["gridTemplateColumns", "gridColumnStart", "gridColumnEnd", "offsetWidth"] : ["gridTemplateRows", "gridRowStart", "gridRowEnd", "offsetHeight"];
  panel.style[template] = "";
  if (starts + ends < 2) return;
  const free = starts + 1, count = starts + ends + 1, tracks = Array(count).fill("max-content");
  const docked = [...panel.children].map(c => [c, getComputedStyle(c)])
    .filter(([, s]) => s.display !== "none" && s.position !== "absolute" && +s[end] - +s[start] === 1 && +s[start] !== free)
    .map(([c, s]) => ({ c, track: +s[start] - 1, margins: horizontal ? parseFloat(s.marginLeft) + parseFloat(s.marginRight) : parseFloat(s.marginTop) + parseFloat(s.marginBottom) }));
  tracks[free - 1] = "0px";
  panel.style[template] = tracks.join(" ");
  const wants = docked.map(d => d.c[length] + d.margins), p = getComputedStyle(panel),
    gap = parseFloat(horizontal ? p.columnGap : p.rowGap) || 0;
  let room = (horizontal ? panel.clientWidth - parseFloat(p.paddingLeft) - parseFloat(p.paddingRight) : panel.clientHeight - parseFloat(p.paddingTop) - parseFloat(p.paddingBottom)) - gap * (count - 1);
  if (wants.reduce((sum, want) => sum + want, 0) <= room + 0.5) {
    panel.style[template] = "";
    return;
  }
  const sizes = Array(count).fill("0px");
  sizes[free - 1] = "minmax(0,1fr)";
  docked.forEach((d, i) => {
    const taken = Math.max(0, Math.min(wants[i], room));
    sizes[d.track] = taken + "px";
    room -= taken;
  });
  panel.style[template] = sizes.join(" ");
}
function docks() {
  document.querySelectorAll(`[${dockAttribute}]`).forEach(panel => {
    const [left, right, top, bottom] = panel.getAttribute(dockAttribute).split(" ").map(Number);
    share(panel, true, left, right);
    share(panel, false, top, bottom);
  });
}
const breakpoints = new Set();
function init() {
  docks();
  shrink();
  if (!resizing) {
    resizing = true;
    const again = () => requestAnimationFrame(() => (docks(), shrink()));
    addEventListener("resize", again);
    const refit = () => document.querySelectorAll(`[${fitAttribute}]`).forEach(fit);
    document.fonts && (document.fonts.addEventListener("loadingdone", again), document.fonts.ready.then(again), document.fonts.addEventListener("loadingdone", refit), document.fonts.ready.then(refit));
  }
  document.querySelectorAll(`[${fitAttribute}]`).forEach(box => {
    const below = spec(box)[6];
    below && !breakpoints.has(below) && (breakpoints.add(below), matchMedia(`(max-width:${below - 0.02}px)`).addEventListener("change", () => document.querySelectorAll(`[${fitAttribute}]`).forEach(fit)));
    fit(box);
    [box, box.firstElementChild].forEach(e => e && !watched.has(e) && (watched.add(e), observer.observe(e), e === box || changes.observe(e, { subtree: true, childList: true, characterData: true, attributes: true })));
  });
}
init();
export default { i: init };
