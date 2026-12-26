const doc = document,
  followed = new WeakMap(),
  atEnd = s => s.hasAttribute("data-aioros-follow") ? s.scrollTop >= -1 : s.scrollHeight - s.clientHeight - s.scrollTop <= 1,
  scrolledBy = b => {
    for (let p = b.parentElement; p; p = p.parentElement) {
      const s = p.querySelector(`[data-aioros-scroll-name="${CSS.escape(b.dataset.aiorosScrolls)}"]`);
      if (s) return s;
    }
    return null;
  },
  follow = () => doc.querySelectorAll("[data-aioros-follows]").forEach(f => {
    const l = doc.querySelector(`[data-aioros-leads="${CSS.escape(f.dataset.aiorosFollows)}"]`),
      a = f.dataset.aiorosFollowsAxes || "";
    if (!l) return;
    a.includes("y") && f.scrollTop !== l.scrollTop && (f.scrollTop = l.scrollTop);
    a.includes("x") && f.scrollLeft !== l.scrollLeft && (f.scrollLeft = l.scrollLeft);
  }),
  update = () => {
    follow();
    doc.querySelectorAll("[data-aioros-scroll-name]").forEach(s => followed.set(s, atEnd(s)));
    doc.querySelectorAll("[data-aioros-scrolls]").forEach(b => {
      const s = scrolledBy(b);
      s && b.toggleAttribute("data-aioros-at-end", atEnd(s));
    });
  },
  keepFollowing = () => {
    doc.querySelectorAll("[data-aioros-follow]").forEach(s => {
      followed.get(s) && !atEnd(s) && (s.scrollTop = 0);
    });
    update();
  },
  resizes = new ResizeObserver(keepFollowing),
  unsnappedAttribute = "data-aioros-unsnapped",
  visitorScrolls = ["wheel", "touchstart", "keydown"],
  unsnapped = (s, x, y) => {
    const axis = getComputedStyle(s).scrollSnapType.split(" ")[0];
    if (!s.hasAttribute(unsnappedAttribute) && axis !== "none") {
      const across = /^(x|inline|both)$/.test(axis),
        along = /^(y|block|both)$/.test(axis),
        back = e => {
          if (e.type === "wheel" && !(across && (e.deltaX || e.shiftKey && e.deltaY) || along && e.deltaY && !e.shiftKey)) return;
          s.removeAttribute(unsnappedAttribute);
          visitorScrolls.forEach(n => s.removeEventListener(n, back, true));
        };
      s.setAttribute(unsnappedAttribute, "");
      visitorScrolls.forEach(n => s.addEventListener(n, back, { capture: true, passive: true }));
    }
    s.scrollTo(x, y);
  },
  offsets = () => doc.querySelectorAll("[data-aioros-offset]").forEach(s => {
    const o = s.dataset.aiorosOffset;
    if (s._o === o) return;
    s._o = o;
    const [x, y] = o.split(",").map(Number);
    unsnapped(s, x, y);
  }),
  scrolls = (s, down) => {
    const o = getComputedStyle(s)[down ? "overflowY" : "overflowX"];
    return (o == "auto" || o == "scroll") && (down ? s.scrollHeight > s.clientHeight : s.scrollWidth > s.clientWidth);
  },
  least = (vs, ve, cs, ce) => {
    const above = cs < vs - .5 && ce < ve - .5,
      below = ce > ve + .5 && cs > vs + .5,
      larger = ce - cs > ve - vs;
    return above && !larger || below && larger ? cs : above || below ? ce - (ve - vs) : vs;
  },
  intoView = e => {
    for (let s = e.parentElement; s; s = s.parentElement) {
      const x = scrolls(s, 0), y = scrolls(s, 1);
      if (!x && !y) continue;
      const r = s.getBoundingClientRect(),
        c = e.getBoundingClientRect(),
        left = c.left - r.left - s.clientLeft + s.scrollLeft,
        top = c.top - r.top - s.clientTop + s.scrollTop,
        nx = x ? least(s.scrollLeft, s.scrollLeft + s.clientWidth, left, left + c.width) : s.scrollLeft,
        ny = y ? least(s.scrollTop, s.scrollTop + s.clientHeight, top, top + c.height) : s.scrollTop,
        before = s.scrollLeft + "," + s.scrollTop;
      if (Math.abs(nx - s.scrollLeft) < .5 && Math.abs(ny - s.scrollTop) < .5) continue;
      unsnapped(s, nx, ny);
      if (before != s.scrollLeft + "," + s.scrollTop) return;
    }
  },
  shown = new Set(),
  anchors = new WeakMap(),
  itemOf = i => i.closest("label,[role=option],[role=treeitem]") || i.parentElement,
  views = () => {
    shown.forEach(e => e.isConnected && e.hasAttribute("data-aioros-into-view") || shown.delete(e));
    doc.querySelectorAll("[data-aioros-into-view]").forEach(e => shown.has(e) || (shown.add(e), intoView(e)));
    doc.querySelectorAll("[data-aioros-autoscroll]").forEach(l => {
      const i = l.querySelector("input:checked"),
        item = i && itemOf(i);
      item && anchors.get(l) != item && (anchors.set(l, item), intoView(item));
    });
  },
  init = () => {
    offsets();
    views();
    doc.querySelectorAll("[data-aioros-scroll-name]").forEach(s => {
      resizes.observe(s);
      s.firstElementChild && resizes.observe(s.firstElementChild);
    });
    update();
  };
doc.head.appendChild(Object.assign(doc.createElement("style"), {
  textContent: "[data-aioros-unsnapped]{scroll-snap-type:none!important}"
}));
doc.addEventListener("scroll", update, true);
doc.addEventListener("change", e => {
  const l = e.target.closest?.("[data-aioros-autoscroll]");
  l && e.target.checked && (anchors.set(l, itemOf(e.target)), intoView(itemOf(e.target)));
});
doc.addEventListener("click", e => {
  const b = e.target.closest?.("[data-aioros-scrolls]"),
    s = b && scrolledBy(b);
  if (!s) return;
  e.preventDefault();
  s.scrollTo({
    top: s.scrollHeight,
    behavior: "smooth"
  });
});
doc.addEventListener("pointerdown", e => {
  const s = e.button || e.pointerType === "touch" ? null : e.target.closest?.(".vo");
  if (!s || !CSS.supports("animation-timeline:scroll()")) return;
  const r = s.getBoundingClientRect(),
    h = s.clientHeight,
    m = s.scrollHeight - h,
    top = r.top + 2 + (s.scrollTop + (getComputedStyle(s).flexDirection === "column-reverse" ? m : 0)) / m * (h - 44);
  if (!(m > 0) || e.clientX < r.right - 10 || e.clientX > r.right) return;
  e.preventDefault();
  if (e.clientY < top || e.clientY > top + 40) {
    s.scrollBy(0, e.clientY < top ? -h : h);
    return;
  }
  const y = e.clientY,
    t = s.scrollTop,
    move = v => s.scrollTop = t + (v.clientY - y) * m / (h - 44),
    end = () => {
      s.removeEventListener("pointermove", move);
      s.removeEventListener("pointerup", end);
      s.removeEventListener("lostpointercapture", end);
      s.removeAttribute("data-aioros-dragging");
    };
  s.setPointerCapture(e.pointerId);
  s.setAttribute("data-aioros-dragging", "");
  s.addEventListener("pointermove", move);
  s.addEventListener("pointerup", end);
  s.addEventListener("lostpointercapture", end);
});
init();
var module = {
  i: init
};
export { module as default };
