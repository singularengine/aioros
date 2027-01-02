const doc = document,
  singleLine = "input:not([type=checkbox],[type=radio],[type=button],[type=submit],[type=reset],[type=image],[type=file],[type=range],[type=color]),textarea[data-aioros-line]",
  tabSelector = "[role=tab]",
  tabsOf = x => x.closest("[data-aioros-tabs]"),
  tabListOf = x => x.closest("[role=tablist]"),
  tabsIn = l => [...l.querySelectorAll(tabSelector)].filter(t => tabListOf(t) == l),
  panelsOf = b => [...b.querySelectorAll("[role=tabpanel]")].filter(p => tabsOf(p) == b);
let tabsCount = 0;
const init = () => doc.querySelectorAll("[data-aioros-tabs]").forEach(b => {
    const l = b.querySelector("[role=tablist]");
    if (!l) return;
    const xs = tabsIn(l),
      qs = panelsOf(b);
    b.id || (b.id = "aioros-tabs-" + ++tabsCount);
    xs.forEach((t, k) => {
      const p = qs[k];
      t.id || (t.id = b.id + "-t" + k);
      if (p) {
        p.id || (p.id = b.id + "-p" + k);
        t.setAttribute("aria-controls", p.id);
        p.setAttribute("aria-labelledby", t.id);
      }
    });
    xs.some(t => t.tabIndex == 0) || xs.find(t => !t.disabled)?.setAttribute("tabindex", "0");
  }),
  selectTab = t => {
    const l = tabListOf(t),
      xs = tabsIn(l),
      k = xs.indexOf(t);
    if (t.getAttribute("aria-selected") == "true") return;
    xs.forEach((x, j) => {
      x.setAttribute("aria-selected", j == k);
      x.tabIndex = j == k ? 0 : -1;
    });
    panelsOf(tabsOf(t)).forEach((p, j) => p.hidden = j != k);
    const h = l.querySelector("input[type=hidden]");
    if (h) {
      t.prepend(h);
      h.value = k;
      h.dispatchEvent(new Event("change", {
        bubbles: true
      }));
    }
  };
doc.addEventListener("click", e => {
  const t = e.target.closest?.(tabSelector),
    inner = t && e.target.closest("button,a,input,select,textarea");
  t && tabsOf(t) && !t.disabled && t.ariaDisabled != "true" && !(inner && inner != t && t.contains(inner)) && selectTab(t);
});
let lastFocus = null;
doc.addEventListener("focusin", e => lastFocus = e.target, true);
const keyTarget = t => t !== doc.body && t !== doc.documentElement ? t : lastFocus?.isConnected ? lastFocus : doc.querySelector("[data-aioros-scope]+:not([data-aioros-scope])") || t;
doc.addEventListener("keydown", e => {
  const t = e.target,
    m = e.ctrlKey || e.metaKey;
  if (e.defaultPrevented) return;
  const q = '[data-aioros-key="' + (m ? "ctrl+" : "") + (e.altKey ? "alt+" : "") + (e.shiftKey ? "shift+" : "") + e.code + '"]:not(:disabled)',
    S = "[data-aioros-scope]";
  let b;
  for (let x = keyTarget(t); x && x.closest && !b; x = x.parentElement) for (let y = x.previousElementSibling; y?.matches(S) && !b; y = y.previousElementSibling) y.matches(q) && (b = y);
  b = b || doc.querySelector(q + ":not(" + S + ")");
  if (b && (m || e.altKey || e.code == "Escape" || !t.closest?.("input,textarea,select,[contenteditable]") || e.code == "Enter" && t.matches?.(singleLine))) {
    e.preventDefault();
    b.matches("dialog") ? b.open ? b.close() : b.showModal() : b.click();
    return;
  }
  if (!t.matches?.(tabSelector) || !tabsOf(t) || m || e.altKey) return;
  const v = tabListOf(t).getAttribute("aria-orientation") == "vertical",
    xs = tabsIn(tabListOf(t)).filter(x => !x.disabled),
    c = xs.indexOf(t),
    z = xs.length,
    j = {
      Home: 0,
      End: z - 1,
      [v ? "ArrowUp" : "ArrowLeft"]: (c - 1 + z) % z,
      [v ? "ArrowDown" : "ArrowRight"]: (c + 1) % z
    }[e.key];
  if (j == null) return;
  e.preventDefault();
  xs[j].focus();
  selectTab(xs[j]);
});
const calendarButton = e => e.target.closest?.("[data-aioros-calendar] td button");
doc.addEventListener("click", e => {
  const b = calendarButton(e);
  if (!b) return;
  const h = b.closest("[data-aioros-calendar]").querySelector("input[type=hidden]"),
    p = h.value.split("|");
  p[3] = e.ctrlKey || e.metaKey ? "c" : "";
  h.value = p.join("|");
}, true);
doc.addEventListener("keydown", e => {
  const b = calendarButton(e);
  if (!b || e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey) return;
  const xs = [...b.closest("table").querySelectorAll("td button")],
    n2 = b.closest("tr").children.length,
    i2 = xs.indexOf(b),
    o = i2 % n2,
    k = {
      ArrowLeft: -1,
      ArrowRight: 1,
      ArrowUp: -n2,
      ArrowDown: n2,
      Home: -o,
      End: n2 - 1 - o
    }[e.key];
  if (k == null) return;
  e.preventDefault();
  const ok = x => x && !x.disabled && x.getAttribute("aria-hidden") != "true" && !x.closest("tr").hidden;
  let j = i2 + k;
  if (e.key == "Home" || e.key == "End") for (; j != i2 && !ok(xs[j]); j -= Math.sign(k));else for (; xs[j] && !ok(xs[j]); j += k);
  ok(xs[j]) && j != i2 && (xs.forEach(x => x.tabIndex = x == xs[j] ? 0 : -1), xs[j].focus());
});
doc.addEventListener("keydown", e => {
  const t = e.target;
  if (e.key !== "Enter" || e.defaultPrevented || !t.matches?.("[data-aioros-picker] input[data-change]")) return;
  e.preventDefault();
  t.dispatchEvent(new Event("change", {
    bubbles: true
  }));
});
doc.addEventListener("keydown", e => {
  const t = e.target,
    m = e.ctrlKey || e.metaKey,
    s2 = t.closest?.("[data-aioros-keyscope]");
  if (e.defaultPrevented || !s2) return;
  const c = (m ? "ctrl+" : "") + (e.altKey ? "alt+" : "") + (e.shiftKey ? "shift+" : "") + e.code,
    f = t.matches("input:not([type=radio],[type=checkbox],[type=button],[type=submit],[type=reset]),textarea,select,[contenteditable]"),
    ch = t.matches("input[type=radio],input[type=checkbox]"),
    p = !m && !e.altKey,
    b = [...s2.querySelectorAll("[data-aioros-keys]")].find(x => x.closest("[data-aioros-keyscope]") == s2 && !x.disabled && x.checkVisibility() && x.dataset.aiorosKeys.split(" ").includes(c));
  if (!b || p && (e.code == "Enter" ? !ch && !f : f || e.code.startsWith("Arrow") && t.type == "radio")) return;
  e.preventDefault();
  (!p || e.code != "Enter" || (ch ? t.checked : t.value.trim())) && b.click();
});
doc.addEventListener("keydown", e => {
  const t = e.target,
    k = {
      ArrowUp: "increase",
      ArrowDown: "decrease"
    }[e.key];
  if (!k || e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey || !t.matches?.("input[data-aioros-spin]")) return;
  e.preventDefault();
  const b = t.parentElement.querySelector(':scope>button[value="' + k + '"]');
  b && !b.disabled && b.click();
});
const treeItem = t => t.closest?.("[data-aioros-tree] [role=treeitem]"),
  treeRow = li => li.querySelector(":scope>div,:scope>details>summary"),
  treeOpened = li => {
    for (let d = li.parentElement.closest("details"); d; d = d.parentElement.closest("details")) if (!d.open) return false;
    return !li.closest("[hidden]");
  },
  treeShown = tree => [...tree.querySelectorAll("[role=treeitem]")].filter(li => li.closest("[data-aioros-tree]") == tree && treeOpened(li)),
  treeOf = li => li.closest("[data-aioros-tree]"),
  treeStop = li => treeOf(li).querySelectorAll("[role=treeitem]").forEach(x => x.tabIndex = x == li ? 0 : -1),
  treeOpen = (d, open) => {
    d.open = open;
    d.parentElement.setAttribute("aria-expanded", open);
  },
  treeFocus = (li, select) => {
    if (!li) return;
    treeStop(li);
    li.focus();
    const r = select && treeRow(li).querySelector("input[type=radio]");
    r && !r.checked && !r.disabled && r.click();
  },
  initTrees = () => doc.querySelectorAll("[data-aioros-tree]").forEach(tree => {
    const xs = treeShown(tree);
    if (!xs.length) return;
    const stop = xs.find(li => li.tabIndex == 0 && li.hasAttribute("tabindex")) || xs.find(li => li.getAttribute("aria-selected") == "true") || xs[0];
    tree.querySelectorAll("[role=treeitem]").forEach(li => {
      li.tabIndex = li == stop ? 0 : -1;
      const d = li.querySelector(":scope>details");
      d && (li.setAttribute("aria-expanded", d.open), d.querySelector(":scope>summary").tabIndex = -1);
    });
  });
doc.addEventListener("toggle", e => {
  const d = e.target;
  d.matches?.("[data-aioros-tree] [role=treeitem]>details") && d.parentElement.setAttribute("aria-expanded", d.open);
}, true);
doc.addEventListener("focusin", e => {
  const li = treeItem(e.target);
  li && (e.target == li ? treeStop(li) : e.target.matches("summary") && li.focus());
});
doc.addEventListener("keydown", e => {
  const li = e.target;
  if (e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey || treeItem(li) != li) return;
  const xs = treeShown(treeOf(li)),
    i = xs.indexOf(li),
    d = li.querySelector(":scope>details"),
    k = e.key;
  if (k == "ArrowDown" || k == "ArrowRight" && !(d && !d.open)) treeFocus(xs[i + 1], 1);
  else if (k == "ArrowUp") treeFocus(xs[i - 1], 1);
  else if (k == "Home") treeFocus(xs[0], 1);
  else if (k == "End") treeFocus(xs.at(-1), 1);
  else if (k == "ArrowRight") treeOpen(d, true);
  else if (k == "ArrowLeft") d && d.open && treeOpen(d, false);
  else if (k == "Enter") d && treeOpen(d, !d.open);
  else if (k == " ") treeFocus(li, 1);
  else return;
  e.preventDefault();
});
init();
initTrees();
var module = {
  i: () => (init(), initTrees())
};
export { module as default };
