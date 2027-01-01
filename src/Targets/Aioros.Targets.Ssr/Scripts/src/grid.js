const doc = document,
  gridSelector = "[data-aioros-grid]",
  currentAttribute = "data-current",
  serverAttribute = "data-aioros-current",
  editAttribute = "data-aioros-edit",
  remembered = new WeakMap(),
  asked = new WeakMap(),
  key = at => at.r + "," + at.c,
  ask = (g, at) => (asked.get(g) || asked.set(g, new Set()).get(g)).add(key(at)),
  scrolled = new WeakMap(),
  radioOf = r => r && r.cells[0] && r.cells[0].hidden ? r.cells[0].querySelector("input") : null,
  indexOf = r => +radioOf(r).value.split(",")[0],
  rowsOf = g => [...g.querySelectorAll(":scope>table>tbody>tr")].filter(r => radioOf(r) && r.getClientRects().length),
  cellOf = (r, c) => r && r.cells[c + 1],
  columnsOf = g => [...g.querySelectorAll(":scope>table>colgroup>col:not([data-fill])")],
  editable = (g, c) => !!columnsOf(g)[c]?.hasAttribute(editAttribute),
  rowAt = (g, i) => rowsOf(g).find(r => indexOf(r) === i),
  posts = g => g.hasAttribute("data-change"),
  currencies = new WeakMap(),
  itemsOf = g => [...g.querySelectorAll(":scope>table>tbody>tr")].filter(radioOf),
  chosenOf = g => itemsOf(g).find(r => radioOf(r).checked),
  interactive = "button,a[href],input,select,textarea,label,[contenteditable],[tabindex]:not(td)";
const frozenSizes = new WeakMap(),
  frozenObserver = new ResizeObserver(entries => {
    const grids = new Set();
    entries.forEach(e => {
      frozenSizes.set(e.target, e.borderBoxSize[0].inlineSize);
      const g = e.target.closest(gridSelector);
      g && grids.add(g);
    });
    grids.forEach(hold);
  });
let editing = null;
doc.head.appendChild(Object.assign(doc.createElement("style"), {
  textContent: "[data-aioros-grid] td[data-editing]{position:relative}[data-aioros-grid] td[data-editing]>:not(.aioros-editor,.aioros-edited){visibility:hidden}.aioros-edited{position:absolute;inset:0;width:100%;height:100%;box-sizing:border-box;margin:0}.aioros-editor{position:absolute;inset:0;width:100%;height:100%;box-sizing:border-box;margin:0;border:0;padding:0 8px;font:inherit;color:inherit;background:Canvas;outline:none}"
}));
function current(g) {
  const td = g.querySelector(`:scope>table>tbody>tr>td[${currentAttribute}]`);
  return td ? { r: indexOf(td.parentElement), c: td.cellIndex - 1 } : remembered.get(g);
}
function written(g, had) {
  const r = g.querySelector(`:scope>table>tbody>tr[${serverAttribute}]`),
    v = r && r.getAttribute(serverAttribute);
  return r && radioOf(r) ? { r: indexOf(r), c: v ? +v : had && had.r === indexOf(r) ? had.c : 0 } : null;
}
function mark(g, at, focus) {
  g.querySelectorAll(`:scope>table>tbody>tr>td[${currentAttribute}]`).forEach(td => td.removeAttribute(currentAttribute));
  const td = at && cellOf(rowAt(g, at.r), at.c);
  if (!td) return null;
  remembered.set(g, at);
  td.setAttribute(currentAttribute, "");
  focus && doc.activeElement !== g && g.focus({ preventScroll: true });
  focus && reveal(g, td);
  return td;
}
function reveal(g, td) {
  const head = g.querySelector(":scope>table>thead"),
    frozen = [...td.parentElement.cells].filter(c => c !== td && getComputedStyle(c).position === "sticky" && c.cellIndex < td.cellIndex);
  g.style.scrollPaddingTop = (head ? head.offsetHeight : 0) + "px";
  g.style.scrollPaddingLeft = frozen.reduce((w, c) => w + c.offsetWidth, 0) + "px";
  td.scrollIntoView({ block: "nearest", inline: "nearest" });
}
function send(g, at, tail) {
  const r = rowAt(g, at.r),
    radio = radioOf(r);
  if (!radio) return;
  ask(g, at);
  const value = key(at) + (tail ?? ""),
    changed = !radio.checked || radio.value !== value;
  radio.checked = true;
  radio.value = value;
  if (changed && posts(g)) radio.dispatchEvent(new Event("change", { bubbles: true }));
}
function move(g, at, focus) {
  if (!at) return;
  mark(g, at, focus);
  send(g, at);
}
function step(g, at, dr, dc, key) {
  const rows = rowsOf(g),
    columns = columnsOf(g).length,
    i = rows.findIndex(r => indexOf(r) === at.r),
    page = Math.max(1, Math.floor(g.clientHeight / (rows[0] ? rows[0].offsetHeight : 32)) - 1),
    to = key === "first" ? 0 : key === "last" ? rows.length - 1 : key === "page" ? i + dr * page : i + dr;
  const r = rows[Math.max(0, Math.min(rows.length - 1, to))];
  return r ? { r: indexOf(r), c: Math.max(0, Math.min(columns - 1, dc === "home" ? 0 : dc === "end" ? columns - 1 : at.c + (dc || 0))) } : at;
}
function begin(g, at, caretAtEnd) {
  const td = cellOf(rowAt(g, at.r), at.c);
  if (!td || !editable(g, at.c) || editing) return;
  const text = td.getAttribute(editAttribute) ?? td.textContent.trim(),
    made = g.querySelector(`:scope>template[data-aioros-editor="${at.c}"]`)?.content.firstElementChild?.cloneNode(true),
    field = made && (made.matches("input,textarea") ? made : made.querySelector("input,textarea")),
    input = field || Object.assign(doc.createElement("input"), { className: "aioros-editor", type: "text" }),
    box = field ? made : input;
  field && made.classList.add("aioros-edited");
  [box, ...box.querySelectorAll("*")].forEach(e => ["name", "id", "data-change", "data-delay"].forEach(a => e.removeAttribute(a)));
  input.value = text;
  input.setAttribute("aria-label", td.closest("table").querySelectorAll(":scope>thead>tr>th")[at.c]?.textContent ?? "");
  editing = { g, at, td, input, box, text };
  td.setAttribute("data-editing", "");
  td.appendChild(box);
  input.focus({ preventScroll: true });
  caretAtEnd && td.hasAttribute(editAttribute) === false ? input.setSelectionRange(text.length, text.length) : input.select();
}
function end(commit, key) {
  const e = editing;
  if (!e) return;
  editing = null;
  e.box.remove();
  e.td.removeAttribute("data-editing");
  const { g, at } = e,
    columns = columnsOf(g).length;
  let next = at;
  if (commit && key === "d") next = step(g, at, 1);
  if (commit && (key === "r" || key === "l")) {
    const rows = rowsOf(g),
      d = key === "r" ? 1 : -1;
    for (let k = rows.findIndex(r => indexOf(r) === at.r) * columns + at.c + d; k >= 0 && k < rows.length * columns; k += d) {
      if (editable(g, k % columns)) {
        next = { r: indexOf(rows[Math.floor(k / columns)]), c: k % columns };
        break;
      }
    }
  }
  if (commit && e.input.value !== e.text) {
    const radio = radioOf(rowAt(g, at.r));
    if (radio) {
      radio.checked = true;
      ask(g, at);
      ask(g, next);
      radio.value = at.r + "," + at.c + "," + key + "," + e.input.value;
      e.td.hasAttribute(editAttribute) && e.td.setAttribute(editAttribute, e.input.value);
      mark(g, next, key !== "n");
      radio.dispatchEvent(new Event("change", { bubbles: true }));
      return;
    }
  }
  key === "n" ? mark(g, at, false) : move(g, next, true);
}
doc.addEventListener("click", e => {
  const td = e.target.closest && e.target.closest("td"),
    g = td && td.closest(gridSelector),
    r = td && td.parentElement;
  if (!g || !radioOf(r) || td.cellIndex === 0 || td.hasAttribute("data-fill") || e.button || e.defaultPrevented || td.hasAttribute("data-editing")) return;
  const inner = e.target.closest(interactive);
  if (inner && td.contains(inner) && inner !== td) return;
  const at = { r: indexOf(r), c: td.cellIndex - 1 },
    was = current(g),
    selected = radioOf(r).checked;
  if (selected && was && was.r === at.r && was.c === at.c) begin(g, at, false);
  else move(g, at, true);
});
doc.addEventListener("contextmenu", e => {
  const td = e.target.closest && e.target.closest("td"),
    g = td && td.closest(gridSelector),
    r = td && td.parentElement,
    radio = radioOf(r);
  if (!g || !radio || radio.checked || radio.disabled || td.cellIndex === 0 || td.hasAttribute("data-fill") || td.hasAttribute("data-editing") || e.shiftKey || e.ctrlKey || e.metaKey) return;
  move(g, { r: indexOf(r), c: td.cellIndex - 1 }, false);
}, true);
doc.addEventListener("keydown", e => {
  if (editing && e.target === editing.input) {
    const k = e.key;
    if (k === "Enter" || k === "Tab" || k === "Escape") {
      e.preventDefault();
      e.stopPropagation();
      k === "Escape" ? end(false, "n") : end(true, k === "Enter" ? "d" : e.shiftKey ? "l" : "r");
    }
    return;
  }
  const g = e.target.matches && e.target.matches(gridSelector) ? e.target : null,
    at = g && current(g),
    first = g && !at && rowsOf(g)[0];
  if (first && /^(Arrow|Home|End|Page|Enter)/.test(e.key)) {
    e.preventDefault();
    move(g, { r: indexOf(first), c: 0 }, true);
  }
  if (!at || e.altKey) return;
  const ctrl = e.ctrlKey || e.metaKey,
    keys = {
      ArrowDown: () => step(g, at, 1),
      ArrowUp: () => step(g, at, -1),
      ArrowRight: () => step(g, at, 0, 1),
      ArrowLeft: () => step(g, at, 0, -1),
      Home: () => step(g, at, 0, "home", ctrl ? "first" : void 0),
      End: () => step(g, at, 0, "end", ctrl ? "last" : void 0),
      PageDown: () => step(g, at, 1, 0, "page"),
      PageUp: () => step(g, at, -1, 0, "page"),
      Enter: () => step(g, at, 1)
    };
  if (e.key === "F2") {
    e.preventDefault();
    begin(g, at, true);
  } else if (keys[e.key]) {
    e.preventDefault();
    move(g, keys[e.key](), true);
  }
});
doc.addEventListener("change", e => {
  const t = e.target,
    head = t.hasAttribute && t.hasAttribute("data-aioros-fold") && t.closest("tr.dgh"),
    g = head && head.closest(gridSelector),
    radio = g && head.querySelector("input[data-aioros-head]"),
    row = g && rowsOf(g).map(radioOf).find(r => r.name);
  if (!radio || !row) return;
  editing && editing.g === g && end(false, "n");
  mark(g, null, false);
  remembered.delete(g);
  const changed = !radio.checked;
  radio.name = row.name;
  radio.checked = true;
  if (changed && posts(g)) radio.dispatchEvent(new Event("change", { bubbles: true }));
});
doc.addEventListener("focusout", e => {
  editing && e.target === editing.input && !editing.box.contains(e.relatedTarget) && end(true, "n");
});
function follow(g) {
  const was = currencies.get(g);
  currencies.set(g, chosenOf(g) ? "chosen" : was === "chosen" ? null : was === void 0 ? (itemsOf(g).length ? "first" : null) : was);
}
doc.addEventListener("aioros-view", e => {
  const g = e.target.parentElement;
  if (!g || !g.matches(gridSelector) || e.detail > 0) return;
  currencies.set(g, chosenOf(g) ? "chosen" : e.detail < 0 && itemsOf(g).length ? "first" : null);
});
doc.addEventListener("aioros-sorted", e => {
  const g = e.target.parentElement;
  if (!g || !g.matches(gridSelector) || chosenOf(g) || currencies.get(g) !== "first") return;
  const r = itemsOf(g).reduce((a, b) => (a && indexOf(a) <= indexOf(b) ? a : b), null);
  r && move(g, { r: indexOf(r), c: 0 }, true);
});
function hold(g) {
  const t = g.querySelector(":scope>table"),
    head = t && t.querySelector(":scope>thead>tr"),
    row = head || rowsOf(g)[0],
    from = head ? 0 : 1;
  if (!row) return;
  let at = 0;
  [...row.cells].slice(from, from + +g.dataset.aiorosFrozen - 1).forEach((c, i) => {
    frozenObserver.observe(c);
    at += frozenSizes.has(c) ? frozenSizes.get(c) : c.offsetWidth;
    t.style.setProperty("--dgf" + (i + 1), at + "px");
  });
}
function init() {
  doc.querySelectorAll(`${gridSelector}[data-aioros-frozen]`).forEach(hold);
  doc.querySelectorAll(gridSelector).forEach(follow);
  doc.querySelectorAll(gridSelector).forEach(g => {
    if (editing && editing.g === g && editing.input.isConnected || g.querySelector("input[data-aioros-head]:checked")) return;
    const had = remembered.get(g),
      server = written(g, had),
      ours = asked.get(g),
      moved = server && !(ours && ours.has(key(server))) && (!had || key(had) !== key(server)),
      at = moved || !had ? server : had,
      focused = doc.activeElement === g;
    if (server && had && key(server) === key(had)) ours && ours.clear();
    const td = at && mark(g, at, false);
    if (moved && !focused && td) reveal(g, td);
    const top = g.dataset.aiorosTop;
    if (top !== void 0 && scrolled.get(g) !== top) {
      scrolled.set(g, top);
      const r = rowAt(g, +top),
        head = g.querySelector(":scope>table>thead");
      r && (g.scrollTop = r.offsetTop - (head ? head.offsetHeight : 0));
      td && reveal(g, td);
    }
  });
}
init();
export default { i: init };
