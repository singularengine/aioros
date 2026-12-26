const shareAttribute = "data-aioros-share",
  membersAttribute = "data-aioros-shares",
  variable = group => "--aioros-share-" + group,
  watched = new WeakSet(),
  pending = new Set();
let queued = false;
const observer = new ResizeObserver(entries => {
  entries.forEach(e => pending.add(scopeOf(e.target.parentElement)));
  queued || (queued = true, requestAnimationFrame(() => {
    queued = false;
    const scopes = [...pending];
    pending.clear();
    scopes.forEach(share);
  }));
});
function scopeOf(grid) {
  return grid.closest(`[${shareAttribute}]`) || document.documentElement;
}
function members(scope) {
  return [...document.querySelectorAll(`[${membersAttribute}]`)].filter(grid => scopeOf(grid) === scope);
}
function share(scope) {
  const grids = members(scope),
    widest = new Map();
  grids.forEach(grid => grid.getAttribute(membersAttribute).split(" ").forEach(group => group !== "-" && scope.style.removeProperty(variable(group))));
  grids.forEach(grid => {
    const tracks = getComputedStyle(grid).gridTemplateColumns.split(" ").map(parseFloat);
    grid.getAttribute(membersAttribute).split(" ").forEach((group, i) => group !== "-" && widest.set(group, Math.max(widest.get(group) || 0, tracks[i] > 0 ? tracks[i] : 0)));
  });
  widest.forEach((width, group) => scope.style.setProperty(variable(group), width + "px"));
}
function init() {
  const scopes = new Set();
  document.querySelectorAll(`[${membersAttribute}]`).forEach(grid => {
    scopes.add(scopeOf(grid));
    [...grid.children].forEach(cell => watched.has(cell) || (watched.add(cell), observer.observe(cell)));
  });
  scopes.forEach(share);
}
init();
export default { i: init };
