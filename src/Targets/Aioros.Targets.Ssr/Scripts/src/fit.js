const fitAttribute = "data-aioros-fit",
  watched = new WeakSet(),
  observer = new ResizeObserver(entries => entries.forEach(e => fit(e.target.closest(`[${fitAttribute}]`))));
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
function fit(box) {
  const content = box && box.firstElementChild;
  if (!content) return;
  content.style.transform = "none";
  const [stretch, direction, axes, alignX, alignY] = box.getAttribute(fitAttribute).split(" "),
    measured = content.getBoundingClientRect(),
    natural = Math.ceil(measured.width - 0.001),
    tall = Math.ceil(measured.height - 0.001),
    room = box.getBoundingClientRect(),
    [x, y] = scaling(stretch, direction, axes.includes("w") ? room.width : Infinity, axes.includes("h") ? room.height : Infinity, natural, tall);
  axes.includes("w") || (box.style.width = natural * x + "px");
  axes.includes("h") || (box.style.height = tall * y + "px");
  const shown = box.getBoundingClientRect(),
    left = Math.max(0, shown.width - natural * x) * +alignX,
    top = Math.max(0, shown.height - tall * y) * +alignY;
  content.style.transform = `translate(${left}px,${top}px) scale(${x},${y})`;
}
function init() {
  document.querySelectorAll(`[${fitAttribute}]`).forEach(box => {
    fit(box);
    [box, box.firstElementChild].forEach(e => e && !watched.has(e) && (watched.add(e), observer.observe(e)));
  });
}
init();
export default { i: init };
