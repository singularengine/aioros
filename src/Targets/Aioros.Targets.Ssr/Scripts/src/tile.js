const tileAttribute = "data-aioros-tile",
  watched = new WeakSet(),
  observer = new ResizeObserver(entries => entries.forEach(e => draw(e.target)));
const length = v => String(Math.round(v * 100) / 100);
function draw(box) {
  const [destination, tiled, variant, tile] = box.getAttribute(tileAttribute).split(" "),
    image = /^url\("?([^"]*)"?\)$/.exec(getComputedStyle(box).backgroundImage);
  if (!image || image[1].startsWith("data:")) return;
  const style = getComputedStyle(box),
    bounds = box.getBoundingClientRect(),
    width = bounds.width - parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth),
    height = bounds.height - parseFloat(style.borderTopWidth) - parseFloat(style.borderBottomWidth),
    [x, y, w, h] = destination.slice(1).split(",").map((share, i) => share * (i % 2 ? height : width));
  if (!(w > 0 && h > 0 && w <= 4096 && h <= 4096)) return;
  const query = [variant === "-" ? null : variant, `t=${length(w)}x${length(h)}`, tile].filter(Boolean).join("&"),
    flipX = /(^|&)f=x/.test(variant),
    flipY = /(^|&)f=x?y/.test(variant);
  box.style.backgroundImage = `url("${image[1].split("?")[0]}?${query}")`;
  box.style.backgroundPosition = tiled === "1" ? `${-x}px ${-y}px` : `${x}px ${y}px`;
  box.style.backgroundSize = `${flipX ? 2 * w : w}px ${flipY ? 2 * h : h}px`;
}
function init() {
  document.querySelectorAll(`[${tileAttribute}]`).forEach(box => {
    draw(box);
    watched.has(box) || (watched.add(box), observer.observe(box));
  });
}
init();
export default { i: init };
