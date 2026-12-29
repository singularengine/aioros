const sortAttribute = "data-aioros-sort",
  keyAttribute = sortAttribute + "-key",
  doc = document,
  sorts = new WeakMap(),
  watched = new WeakSet(),
  collator = new Intl.Collator(doc.documentElement.lang || void 0),
  whole = /^-?\d+$/,
  headsOf = t => [...t.querySelectorAll(":scope>thead>tr>th")],
  groupOf = (h, i) => h.getAttribute(sortAttribute + "-as") ?? "#" + i,
  shiftOf = r => r.cells[0]?.hidden ? 1 : 0,
  keyOf = (r, i) => r.cells[i + shiftOf(r)]?.getAttribute(keyAttribute) ?? "",
  detailAttribute = "data-aioros-detail",
  headAttribute = "data-aioros-group",
  observer = new MutationObserver(rs => rs.forEach(changed));
function changed(r) {
  const n = r.target.nodeType === 1 ? r.target : r.target.parentElement,
    b = n && n.closest("tbody");
  b && (b.m = 1);
}
function compare(kind, a, b) {
  if (a === b) return 0;
  if (a === "" || b === "") return a === "" ? -1 : 1;
  if (kind !== "n") return collator.compare(a, b);
  if (whole.test(a) && whole.test(b)) {
    const x = BigInt(a),
      y = BigInt(b);
    return x < y ? -1 : x > y ? 1 : 0;
  }
  return Math.sign(+a - +b);
}
function stateOf(t) {
  let s = sorts.get(t);
  if (!s) {
    s = [];
    headsOf(t).forEach((h, i) => {
      const d = h.getAttribute("aria-sort"),
        g = groupOf(h, i);
      h.hasAttribute(sortAttribute) && (d === "ascending" || d === "descending") && !s.some(x => x[0] === g) && s.push([g, d === "descending" ? -1 : 1, i]);
    });
    sorts.set(t, s);
  }
  return s;
}
function apply(t) {
  const s = stateOf(t),
    hs = headsOf(t);
  hs.forEach((h, i) => {
    const x = s.find(y => y[0] === groupOf(h, i));
    x ? h.setAttribute("aria-sort", x[1] > 0 ? "ascending" : "descending") : h.removeAttribute("aria-sort");
  });
  const more = s.length && t.parentElement && t.parentElement.querySelector(":scope>[data-aioros-more]");
  if (more) {
    more.remove();
    t.dispatchEvent(new CustomEvent("aioros-more", { bubbles: true, detail: "100000" }));
  }
  observer.takeRecords().forEach(changed);
  const kinds = hs.map(h => h.getAttribute(sortAttribute));
  [...t.tBodies].forEach(b => order(b, s, kinds));
  observer.takeRecords();
}
function insertAt(list, r, by) {
  let min = 0,
    max = list.length - 1;
  while (min <= max) {
    const i = (min + max) >> 1,
      c = by(r, list[i]);
    if (!c) return i;
    c > 0 ? (min = i + 1) : (max = i - 1);
  }
  return min;
}
function placeAt(list, r, by) {
  const i = Math.min(r.o, list.length);
  return (i > 0 && by(r, list[i - 1]) < 0) || (i < list.length - 1 && by(r, list[i]) > 0) ? insertAt(list, r, by) : i;
}
function refilled(rows, held, by) {
  const source = [...rows].sort((x, y) => x.o - y.o),
    list = source.slice(0, held).sort((x, y) => by(x, y) || x.o - y.o);
  source.slice(held).forEach(r => list.splice(placeAt(list, r, by), 0, r));
  return list;
}
function kept(rows, before, by) {
  const pool = new Map(),
    old = [],
    fresh = [];
  before.forEach((k, i) => (pool.get(k) ?? pool.set(k, []).get(k)).push(i));
  rows.forEach(r => {
    const q = pool.get(r.textContent);
    q && q.length ? ((r.q = q.shift()), old.push(r)) : fresh.push(r);
  });
  old.sort((x, y) => by(x, y) || x.q - y.q);
  fresh.forEach(r => old.splice(placeAt(old, r, by), 0, r));
  return old;
}
function order(b, s, kinds) {
  const all = [...b.rows],
    head = all.filter(r => r.hasAttribute(headAttribute)),
    rows = all.filter(r => !r.hasAttribute(headAttribute) && !r.hasAttribute(detailAttribute)),
    changed = b.m && b.p && s.length,
    held = b.z;
  b.z = void 0;
  if (rows.some(r => r.o === void 0) || !b.s && (b.m || !watched.has(b))) rows.forEach((r, i) => r.o = i);
  b.m = 0;
  watched.has(b) || (watched.add(b), observer.observe(b, { childList: true, subtree: true, characterData: true, attributes: true }));
  const by = (x, y) => {
      for (const [, d, i] of s) {
        const c = compare(kinds[i], keyOf(x, i), keyOf(y, i));
        if (c) return c * d;
      }
      return 0;
    },
    ordered = held !== void 0 && s.length ? refilled(rows, held, by) : changed ? kept(rows, b.p, by) : [...rows].sort((x, y) => by(x, y) || x.o - y.o);
  b.p = s.length ? ordered.map(r => r.textContent) : null;
  const placed = head.concat(ordered.flatMap(r => r.nextElementSibling && r.nextElementSibling.hasAttribute(detailAttribute) ? [r, r.nextElementSibling] : [r]));
  if (placed.some((r, i) => r !== all[i])) placed.forEach(r => place(b, r));
  b.s = s.length > 0;
}
function place(b, r) {
  b.moveBefore ? b.moveBefore(r, null) : b.appendChild(r);
}
function unsort() {
  doc.querySelectorAll(`table:has(>thead>tr>th[${sortAttribute}])`).forEach(t => sorts.get(t)?.length && [...t.tBodies].forEach(b => {
    b.s = 0;
    const all = [...b.rows],
      rows = all.filter(r => !r.hasAttribute(detailAttribute));
    if (rows.some(r => r.hasAttribute(headAttribute) || r.o === void 0)) return;
    const placed = [...rows].sort((x, y) => x.o - y.o).flatMap(r => r.nextElementSibling && r.nextElementSibling.hasAttribute(detailAttribute) ? [r, r.nextElementSibling] : [r]);
    if (placed.some((r, i) => r !== all[i])) placed.forEach(r => place(b, r));
    observer.takeRecords();
  }));
}
function viewed(t, n) {
  t.dispatchEvent(new CustomEvent("aioros-view", { bubbles: true, detail: n }));
}
function init() {
  doc.querySelectorAll(`table[data-aioros-unsort]`).forEach(t => (t.removeAttribute("data-aioros-unsort"), sorts.set(t, []), viewed(t, -1)));
  doc.querySelectorAll(`table[data-aioros-reset]`).forEach(t => {
    const n = +t.getAttribute("data-aioros-reset");
    t.removeAttribute("data-aioros-reset");
    [...t.tBodies].forEach(b => (b.z = n));
    viewed(t, n);
  });
  doc.querySelectorAll(`table:has(>thead>tr>th[${sortAttribute}])`).forEach(apply);
}
doc.addEventListener("click", e => {
  const h = e.target.closest?.(`th[${sortAttribute}]`),
    t = h && h.closest("table");
  if (!t || e.button || e.defaultPrevented) return;
  const s = stateOf(t),
    i = headsOf(t).indexOf(h),
    g = groupOf(h, i),
    had = s.find(x => x[0] === g);
  if (!e.shiftKey || !s.length) s.length = 0;
  if (!(e.ctrlKey || e.metaKey)) {
    const j = had ? s.indexOf(had) : -1,
      next = [g, had ? -had[1] : 1, i];
    j >= 0 ? s.splice(j, 1, next) : s.push(next);
  }
  apply(t);
  t.dispatchEvent(new CustomEvent("aioros-sorted", { bubbles: true }));
});
init();
export default { i: init, u: unsort };
