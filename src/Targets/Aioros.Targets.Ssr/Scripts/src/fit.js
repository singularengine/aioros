const fitAttribute = "data-aioros-fit",
  watched = new WeakSet(),
  sized = new WeakMap(),
  observer = new ResizeObserver(entries => entries.forEach(e => fit(e.target.closest(`[${fitAttribute}]`))));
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
    const most = parseFloat(getComputedStyle(box)[axis === "width" ? "maxWidth" : "maxHeight"]);
    return most > 0 ? most : Infinity;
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
function fit(box) {
  const content = box && box.firstElementChild;
  if (!content) return;
  content.style.transform = "none";
  const [stretch, direction, across, unstacked, alignX, alignY, below, stacked] = box.getAttribute(fitAttribute).split(" "),
    down = below && matchMedia(`(max-width:${below - 0.02}px)`).matches ? stacked : unstacked;
  const own = sized.get(box);
  if ((down === "g" || down === "r") && own && box.style.height === own.set) box.style.height = own.was;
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
  const left = across === "g" || across === "r" ? Math.max(0, width - wide) * +alignX : 0,
    top = down === "g" || down === "r" ? Math.max(0, height - high) * +alignY : 0;
  content.style.transform = `translate(${left}px,${top}px) scale(${x},${y})`;
}
const breakpoints = new Set();
function init() {
  document.querySelectorAll(`[${fitAttribute}]`).forEach(box => {
    const below = box.getAttribute(fitAttribute).split(" ")[6];
    below && !breakpoints.has(below) && (breakpoints.add(below), matchMedia(`(max-width:${below - 0.02}px)`).addEventListener("change", () => document.querySelectorAll(`[${fitAttribute}]`).forEach(fit)));
    fit(box);
    [box, box.firstElementChild].forEach(e => e && !watched.has(e) && (watched.add(e), observer.observe(e)));
  });
}
init();
export default { i: init };
