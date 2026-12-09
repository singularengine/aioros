(() => {
  let s = null, o = null, l = 0;
  const dz = (d) => {
    if (!window.aiorosDesign) return 0;
    dispatchEvent(new CustomEvent("aioros:failure", { detail: d }));
    parent !== window && parent.postMessage({ type: "aioros:failure", detail: d }, "*");
    return 1;
  }, bx = () => {
    if (!o) {
      o = document.body.appendChild(document.createElement("pre"));
      o.setAttribute("data-aioros-fault", "");
      o.style.cssText = "position:fixed;left:16px;right:16px;bottom:16px;z-index:9999;margin:0;padding:12px 16px;border-radius:8px;background:#7f1d1d;color:#fff;font:12px/1.5 ui-monospace,monospace;white-space:pre-wrap;max-height:70vh;overflow:auto";
    }
    o.textContent = "";
    o.removeAttribute("data-aioros-build");
    return o;
  }, sc = (e) => {
    let r = null;
    try {
      r = JSON.parse(e.data);
    } catch {
      return 1;
    }
    const m = document.querySelector("meta[name=aioros-sources]");
    return !r || !r.scoped || !m || JSON.parse(m.content).includes(r.source);
  }, rl = (e) => {
    if (e && e.data !== undefined && !sc(e)) return;
    o && o.remove();
    o = null;
    window.aioros && aioros.go ? aioros.go(location.href, false, true, 0, 1) : location.reload();
  }, op = () => {
    s = new EventSource("/_aioros/dev");
    s.onerror = () => {
      l = 1;
    };
    s.onopen = () => {
      l && rl();
      l = 0;
    };
    s.addEventListener("reload", rl);
    s.addEventListener("failure", (e) => {
      const f = JSON.parse(e.data);
      dz(f) || (bx().textContent = f.message);
    });
    s.addEventListener("build", (e) => bd(e));
  };
  const t = (p, n, x) => {
    const e = p.appendChild(document.createElement(n));
    e.textContent = x;
    return e;
  }, at = (b, file, line, column, code) => {
    t(b, "div", file + ":" + line + (column ? ":" + column : ""));
    for (const c of code) {
      const e = t(b, "div", (c.line === line ? ">" : " ") + String(c.line).padStart(5) + " | " + c.text);
      if (c.line === line) e.style.background = "#991b1b";
    }
  };
  window.aiorosFault = (f) => {
    if (dz(f)) return;
    const b = bx();
    t(b, "strong", f.type + ": " + f.message);
    if (f.file) at(b, f.file, f.line, f.column, f.code);
    else if (f.at) t(b, "div", "at " + f.at);
    const d = b.appendChild(document.createElement("details"));
    t(d, "summary", "Stack");
    t(d, "div", f.stack);
  };
  const bd = (e) => {
    const r = JSON.parse(e.data);
    if (r.errors.length && dz({ build: r.errors })) return;
    if (!r.errors.length) {
      if (o && o.hasAttribute("data-aioros-build")) {
        o.remove();
        o = null;
      }
      return;
    }
    const b = bx();
    b.setAttribute("data-aioros-build", "");
    t(b, "strong", "Build failed");
    for (const x of r.errors) {
      t(b, "div", " ");
      t(b, "div", x.code + ": " + x.message);
      at(b, x.file, x.line, x.column, x.source);
    }
  };
  addEventListener("pagehide", () => {
    s && s.close();
    s = null;
  });
  addEventListener("pageshow", (e) => {
    e.persisted && !s && op();
  });
  (navigator.webdriver || !/HeadlessChrome/.test(navigator.userAgent)) && op();
})();
