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
  update = () => {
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
  offsets = () => doc.querySelectorAll("[data-aioros-offset]").forEach(s => {
    const o = s.dataset.aiorosOffset;
    if (s._o === o) return;
    s._o = o;
    const [x, y] = o.split(",").map(Number);
    s.scrollTo(x, y);
  }),
  init = () => {
    offsets();
    doc.querySelectorAll("[data-aioros-scroll-name]").forEach(s => {
      resizes.observe(s);
      s.firstElementChild && resizes.observe(s.firstElementChild);
    });
    update();
  };
doc.addEventListener("scroll", update, true);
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
