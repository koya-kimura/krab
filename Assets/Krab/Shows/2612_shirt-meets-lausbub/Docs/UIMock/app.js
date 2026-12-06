// Krab VJ UI mock — behaviour only. Everything here is mock data for layout and feel;
// the real assignments live in the Unity side (MPD218 / Camerawork / World).
(() => {
  "use strict";

  // ===================================================================
  // Mock data
  // ===================================================================
  const WORLDS = [
    { id: "city",   name: "街",   sub: "Skyline",         c: "--fg",     from: 0,  to: 8 },
    { id: "sento",  name: "銭湯", sub: "Sento",           c: "--orange", from: 8,  to: 15 },
    { id: "sea",    name: "海",   sub: "Sento / 湯船の中", c: "--cyan",   from: 15, to: 22 },
    { id: "forest", name: "森",   sub: "Arbor",           c: "--green",  from: 22, to: 30 },
  ];
  const SHOTS = [
    { id: "Walk",   h: "62%" }, { id: "Low", h: "85%" }, { id: "Truck", h: "45%" },
    { id: "Canopy", h: "25%" }, { id: "Orbit", h: "55%" },
  ];
  const IDS = [
    ["人", "--blue"], ["木", "--green"], ["建物", "--fg"], ["車", "--yellow"],
    ["湯船", "--orange"], ["魚", "--cyan"], ["空", "--purple"], ["地面", "--fg-dim"],
  ];
  const FILLS = ["--accent", "--orange", "--cyan", "--green", "--purple", "--red", "#FFFFFF", "#000000"];
  const LAYERS = [
    { name: "Overlay / Logo", c: "--purple", v: 0.0, on: false },
    { name: "Matte (Cutout)", c: "--accent", v: 1.0, on: true },
    { name: "World Camera",   c: "--blue",   v: 1.0, on: true },
    { name: "Sky / Fog",      c: "--teal",   v: 0.8, on: true },
  ];

  // Continuous parameters. Several knobs may bind to the same key (MPD knob ⇄ panel knob).
  const PARAMS = {
    zoom:    { label: "Zoom",    v: 0.5,  c: "--blue",   fmt: v => "×" + Math.pow(2.3, 1 - 2 * v).toFixed(2) },
    fstop:   { label: "F値",     v: 0.3,  c: "--blue",   fmt: v => "f/" + Math.pow(22, v).toFixed(1) },
    blend:   { label: "Blend",   v: 0.25, c: "--teal",   fmt: v => (v * 8).toFixed(1) + "s" },
    hand:    { label: "手持ち",  v: 0.1,  c: "--teal",   fmt: v => v.toFixed(2) },
    fill:    { label: "Fill",    v: 0.7,  c: "--accent", fmt: v => Math.round(v * 100) + "%" },
    feather: { label: "Feather", v: 0.2,  c: "--accent", fmt: v => Math.round(v * 32) + "px" },
    master:  { label: "Master",  v: 1.0,  c: "--red",    fmt: v => Math.round(v * 100) + "%" },
  };

  // MPD218 pads. Index 0 = pad 1 (bottom-left). Notes per bank start at 36 / 52 / 68.
  const PAD_BANKS = {
    A: [
      ["街へ", "--fg", () => setWorld("city")], ["銭湯へ", "--orange", () => setWorld("sento")],
      ["海へ", "--cyan", () => setWorld("sea")], ["森へ", "--green", () => setWorld("forest")],
      ["Walk 移る", "--blue", () => setShot("Walk", false)], ["Low 移る", "--blue", () => setShot("Low", false)],
      ["Truck 移る", "--blue", () => setShot("Truck", false)], ["Canopy 移る", "--blue", () => setShot("Canopy", false)],
      ["Walk カット", "--cyan", () => setShot("Walk", true)], ["Low カット", "--cyan", () => setShot("Low", true)],
      ["Truck カット", "--cyan", () => setShot("Truck", true)], ["Canopy カット", "--cyan", () => setShot("Canopy", true)],
      ["Orbit 移る", "--blue", () => setShot("Orbit", false)], ["Cutout 切替", "--purple", () => cycleMatte()],
      ["Fill フラッシュ", "--yellow", () => { state.flash = 1; }], ["Blackout", "--red", () => toggleBlackout()],
    ],
    B: [
      ...FILLS.slice(0, 4).map((c, i) => ["Fill " + (i + 1), c, () => setFill(i)]),
      ...IDS.slice(0, 4).map(([n, c], i) => ["ID " + n, c, () => toggleId(i)]),
      ...IDS.slice(4, 8).map(([n, c], i) => ["ID " + n, c, () => toggleId(i + 4)]),
      ["", null, null], ["", null, null], ["", null, null], ["White", "#FFFFFF", () => { state.white = 1; }],
    ],
    C: Array.from({ length: 16 }, () => ["", null, null]),
  };
  const BANK_NOTE = { A: 36, B: 52, C: 68 };
  const MPD_KNOBS = ["zoom", "fstop", "blend", "hand", "fill", "master"];

  const ALL_PANELS = ["program", "worlds", "camera", "cutout", "mpd", "layers", "master", "monitor"];
  const PRESETS = {
    perform: { cols: [
      { w: 1.7, panels: [{ id: "program", h: 3 }, { id: "worlds", h: 1.3 }] },
      { w: 1,   panels: [{ id: "camera", h: 1.3 }, { id: "cutout", h: 1.2 }, { id: "master", h: 0.8 }] },
      { w: 1,   panels: [{ id: "mpd", h: 2 }, { id: "layers", h: 0.8 }, { id: "monitor", h: 0.9 }] },
    ] },
    edit: { cols: [
      { w: 1,   panels: [{ id: "worlds", h: 1 }, { id: "layers", h: 1 }, { id: "monitor", h: 1 }] },
      { w: 1.5, panels: [{ id: "program", h: 2 }, { id: "cutout", h: 1 }] },
      { w: 1,   panels: [{ id: "camera", h: 1 }, { id: "mpd", h: 1.6 }, { id: "master", h: 0.7 }] },
    ] },
    compact: { cols: [
      { w: 1.4, panels: [{ id: "program", h: 2 }, { id: "worlds", h: 1 }] },
      { w: 1,   panels: [{ id: "mpd", h: 2 }, { id: "master", h: 0.8 }] },
    ] },
  };
  const LAYOUT_KEY = "krab-vj-layout-v1";

  // ===================================================================
  // State
  // ===================================================================
  const state = {
    bpm: 128, beatT0: performance.now(), taps: [],
    world: "city", prevWorld: null, worldT: 0,
    shot: "Walk", camMode: "move",
    matte: "Cutout", fill: 0, ids: new Set([0]),
    join: "walk", joinBeats: 8,
    blackout: false, flash: 0, white: 0,
    timerRun: false, elapsed: 0,
    bank: "A",
  };
  let layout = load() || clone(PRESETS.perform);
  let layoutName = (layout && layout.name) || "perform";

  // ===================================================================
  // Helpers
  // ===================================================================
  const $ = s => document.querySelector(s);
  const h = (tag, cls, html) => { const e = document.createElement(tag); if (cls) e.className = cls; if (html != null) e.innerHTML = html; return e; };
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
  function clone(o) { return JSON.parse(JSON.stringify(o)); }
  const cssVar = c => (c && c.startsWith("--")) ? `var(${c})` : c;
  let styleCache = null;
  const color = c => {
    if (!c) return "#888";
    if (!c.startsWith("--")) return c;
    styleCache = styleCache || getComputedStyle(document.documentElement);
    return styleCache.getPropertyValue(c).trim();
  };

  function log(src, msg) {
    const ol = $("#log"); if (!ol || !src) return;
    const t = new Date();
    const li = h("li", null,
      `<span class="t">${t.toTimeString().slice(0, 8)}</span><span class="src ${src}">${src}</span><span class="msg">${msg}</span>`);
    ol.prepend(li);
    while (ol.children.length > 120) ol.lastChild.remove();
  }

  // ===================================================================
  // Panels: wrap template sections with a header
  // ===================================================================
  const panels = {};
  const stash = h("div"); stash.hidden = true; document.body.append(stash);
  const frag = document.importNode($("#tpl-panels").content, true);
  frag.querySelectorAll(".panel").forEach(el => {
    const id = el.dataset.panel;
    const body = h("div", "panel-body");
    while (el.firstChild) body.append(el.firstChild);
    const head = h("div", "panel-head",
      `<span class="ico">${el.dataset.icon || "·"}</span><span class="ttl">${el.dataset.title}</span>
       <span class="tools"><button data-tool="collapse" title="折りたたむ">▾</button><button data-tool="close" title="閉じる">×</button></span>`);
    el.append(head, body);
    panels[id] = el;
    stash.append(el);
    head.addEventListener("pointerdown", e => startPanelDrag(e, id));
    head.querySelector("[data-tool=collapse]").onclick = () => { const p = findPanel(id); if (p) { p.ref.collapsed = !p.ref.collapsed; render(); } };
    head.querySelector("[data-tool=close]").onclick = () => removePanel(id);
    head.addEventListener("dblclick", e => { if (!e.target.closest(".tools")) head.querySelector("[data-tool=collapse]").click(); });
  });

  // ===================================================================
  // Layout model: columns of stacked panels
  // ===================================================================
  const dock = $("#dock");

  function findPanel(id) {
    for (let ci = 0; ci < layout.cols.length; ci++) {
      const pi = layout.cols[ci].panels.findIndex(p => p.id === id);
      if (pi >= 0) return { ci, pi, ref: layout.cols[ci].panels[pi] };
    }
    return null;
  }
  function removePanel(id, keepEmpty) {
    const f = findPanel(id); if (!f) return null;
    const [ref] = layout.cols[f.ci].panels.splice(f.pi, 1);
    if (!keepEmpty) prune();
    render();
    return ref;
  }
  function prune() { layout.cols = layout.cols.filter(c => c.panels.length); if (!layout.cols.length) layout.cols.push({ w: 1, panels: [] }); }
  function addPanel(id) {
    if (findPanel(id)) return;
    const col = layout.cols.reduce((a, c) => (c.panels.length < a.panels.length ? c : a), layout.cols[0]);
    col.panels.push({ id, h: 1 });
    render();
  }

  function render() {
    dock.textContent = "";
    layout.cols.forEach((col, ci) => {
      if (ci > 0) dock.append(splitter("v", ci));
      const c = h("div", "col");
      c.dataset.ci = ci;
      c.style.flex = `${col.w} 1 0`;
      col.panels.forEach((p, pi) => {
        if (pi > 0) c.append(splitter("h", ci, pi));
        const el = panels[p.id];
        el.style.flex = `${p.h} 1 0`;
        el.classList.toggle("collapsed", !!p.collapsed);
        c.append(el);
      });
      if (!col.panels.length) c.append(h("div", "col-empty", "ここへパネルをドロップ"));
      dock.append(c);
    });
    ALL_PANELS.forEach(id => { if (!findPanel(id)) stash.append(panels[id]); });
    save();
    buildViewMenu();
    $("#sbLayout").textContent = "Layout: " + (layoutName ? layoutName[0].toUpperCase() + layoutName.slice(1) : "Custom");
    document.querySelectorAll("#layoutPresets button").forEach(b => b.classList.toggle("on", b.dataset.layout === layoutName));
  }
  function markCustom() { layoutName = null; }
  function save() { try { localStorage.setItem(LAYOUT_KEY, JSON.stringify({ ...layout, name: layoutName })); } catch (_) { /* storage unavailable */ } }
  function load() {
    try {
      const l = JSON.parse(localStorage.getItem(LAYOUT_KEY));
      if (l && Array.isArray(l.cols)) return l;
    } catch (_) { /* ignore */ }
    return null;
  }
  function applyPreset(name) { layout = clone(PRESETS[name]); layoutName = name; render(); log("ui", `layout → <em>${name}</em>`); }

  // ----- splitters -----
  function splitter(dir, ci, pi) {
    const s = h("div", "splitter " + dir);
    s.addEventListener("pointerdown", e => {
      e.preventDefault();
      s.setPointerCapture(e.pointerId);
      s.classList.add("drag");
      const items = dir === "v"
        ? [layout.cols[ci - 1], layout.cols[ci]]
        : [layout.cols[ci].panels[pi - 1], layout.cols[ci].panels[pi]];
      const els = dir === "v" ? [s.previousElementSibling, s.nextElementSibling] : [s.previousElementSibling, s.nextElementSibling];
      const key = dir === "v" ? "w" : "h";
      const size = el => dir === "v" ? el.getBoundingClientRect().width : el.getBoundingClientRect().height;
      const a0 = size(els[0]), b0 = size(els[1]), total = a0 + b0, sum = items[0][key] + items[1][key];
      const start = dir === "v" ? e.clientX : e.clientY;
      const min = dir === "v" ? 240 : 60;
      const move = ev => {
        const d = (dir === "v" ? ev.clientX : ev.clientY) - start;
        const a = clamp(a0 + d, min, total - min);
        items[0][key] = sum * a / total;
        items[1][key] = sum - items[0][key];
        els[0].style.flex = `${items[0][key]} 1 0`;
        els[1].style.flex = `${items[1][key]} 1 0`;
      };
      const up = () => { s.classList.remove("drag"); s.removeEventListener("pointermove", move); markCustom(); render(); };
      s.addEventListener("pointermove", move);
      s.addEventListener("pointerup", up, { once: true });
    });
    return s;
  }

  // ----- drag panels between / into columns -----
  function startPanelDrag(e, id) {
    if (e.button !== 0 || e.target.closest(".tools")) return;
    const sx = e.clientX, sy = e.clientY;
    let ghost = null, ind = null, drop = null;
    const el = panels[id];

    const move = ev => {
      if (!ghost) {
        if (Math.hypot(ev.clientX - sx, ev.clientY - sy) < 5) return;
        ghost = h("div", "drag-ghost", el.dataset.title);
        ind = h("div", "drop-indicator");
        document.body.append(ghost, ind);
        el.classList.add("dragging");
      }
      ghost.style.left = ev.clientX + 12 + "px";
      ghost.style.top = ev.clientY + 8 + "px";
      drop = hitTest(ev.clientX, ev.clientY, id);
      if (!drop) { ind.style.display = "none"; return; }
      const r = drop.rect;
      Object.assign(ind.style, { display: "block", left: r.left + "px", top: r.top + "px", width: r.width + "px", height: r.height + "px" });
    };
    const up = () => {
      window.removeEventListener("pointermove", move);
      if (!ghost) return;
      ghost.remove(); ind.remove(); el.classList.remove("dragging");
      if (drop) performDrop(id, drop);
    };
    window.addEventListener("pointermove", move);
    window.addEventListener("pointerup", up, { once: true });
  }

  function hitTest(x, y, dragId) {
    const target = document.elementFromPoint(x, y);
    if (!target) return null;
    const col = target.closest(".col");
    if (!col) return null;
    const ci = +col.dataset.ci;
    const cr = col.getBoundingClientRect();
    const edge = Math.min(36, cr.width * 0.15);
    const narrow = window.innerWidth <= 820;
    if (!narrow && x < cr.left + edge) return { type: "newcol", ci, rect: { left: cr.left, top: cr.top, width: edge, height: cr.height } };
    if (!narrow && x > cr.right - edge) return { type: "newcol", ci: ci + 1, rect: { left: cr.right - edge, top: cr.top, width: edge, height: cr.height } };
    const p = target.closest(".panel");
    if (p && p.dataset.panel !== dragId) {
      const pr = p.getBoundingClientRect();
      const before = y < pr.top + pr.height / 2;
      const pi = layout.cols[ci].panels.findIndex(q => q.id === p.dataset.panel);
      return { type: "insert", ci, pi: before ? pi : pi + 1,
        rect: { left: pr.left, top: before ? pr.top : pr.top + pr.height / 2, width: pr.width, height: pr.height / 2 } };
    }
    if (!p && target.closest(".col-empty")) return { type: "insert", ci, pi: 0, rect: cr };
    return null;
  }

  function performDrop(id, drop) {
    const f = findPanel(id);
    const ref = layout.cols[f.ci].panels.splice(f.pi, 1)[0];
    // Keep indices valid when moving inside the same column.
    let { ci, pi } = drop;
    if (drop.type === "insert" && ci === f.ci && pi > f.pi) pi--;
    if (drop.type === "newcol") layout.cols.splice(ci, 0, { w: 1, panels: [ref] });
    else layout.cols[ci].panels.splice(pi, 0, ref);
    prune();
    markCustom();
    render();
    log("ui", `move panel <em>${id}</em>`);
  }

  // ----- View menu -----
  function buildViewMenu() {
    const m = $("#viewMenu");
    m.textContent = "";
    ALL_PANELS.forEach(id => {
      const lb = h("label", null, `<input type="checkbox" ${findPanel(id) ? "checked" : ""}> ${panels[id].dataset.title}`);
      lb.querySelector("input").onchange = ev => { markCustom(); ev.target.checked ? addPanel(id) : removePanel(id); };
      m.append(lb);
    });
    m.append(h("hr"));
    const reset = h("button", "menu-item", "レイアウトを初期化");
    reset.onclick = () => applyPreset("perform");
    m.append(reset);
  }
  $("#viewMenuBtn").onclick = e => { e.stopPropagation(); $("#viewMenu").classList.toggle("open"); };
  document.addEventListener("pointerdown", e => { if (!e.target.closest(".menu")) $("#viewMenu").classList.remove("open"); });
  document.querySelectorAll("#layoutPresets button").forEach(b => b.onclick = () => applyPreset(b.dataset.layout));

  // ===================================================================
  // Widgets
  // ===================================================================
  const knobEls = {};
  function arc(r, a0, a1) {
    const p = a => [24 + r * Math.sin(a * Math.PI / 180), 24 - r * Math.cos(a * Math.PI / 180)];
    const [x0, y0] = p(a0), [x1, y1] = p(a1);
    return `M${x0} ${y0} A${r} ${r} 0 ${a1 - a0 > 180 ? 1 : 0} 1 ${x1} ${y1}`;
  }
  function knob(key, label) {
    const P = PARAMS[key];
    const k = h("div", "knob");
    k.style.setProperty("--c", cssVar(P.c));
    k.innerHTML = `<svg viewBox="0 0 48 48"><path class="track" d="${arc(18, -135, 135)}" fill="none" stroke-width="4" stroke-linecap="round"/>
      <path class="val" fill="none" stroke-width="4" stroke-linecap="round"/><line class="needle" x1="24" y1="24" x2="24" y2="12" stroke-width="2" stroke-linecap="round"/></svg>
      <span class="num"></span><span class="lbl">${label || P.label}</span>`;
    k.addEventListener("pointerdown", e => {
      e.preventDefault();
      k.setPointerCapture(e.pointerId);
      const y0 = e.clientY, v0 = P.v;
      const mv = ev => setParam(key, clamp(v0 + (y0 - ev.clientY) / (ev.shiftKey ? 600 : 150), 0, 1), "ui");
      k.addEventListener("pointermove", mv);
      k.addEventListener("pointerup", () => k.removeEventListener("pointermove", mv), { once: true });
    });
    k.addEventListener("wheel", e => { e.preventDefault(); setParam(key, clamp(P.v - e.deltaY / 1000, 0, 1), "ui"); }, { passive: false });
    (knobEls[key] = knobEls[key] || []).push(k);
    drawKnob(k, P);
    return k;
  }
  function drawKnob(k, P) {
    const a = -135 + 270 * P.v;
    k.querySelector(".val").setAttribute("d", P.v > 0.001 ? arc(18, -135, a) : "");
    k.querySelector(".needle").setAttribute("transform", `rotate(${a} 24 24)`);
    k.querySelector(".num").textContent = P.fmt(P.v);
  }
  let knobLogT = {};
  function setParam(key, v, src) {
    const P = PARAMS[key];
    P.v = v;
    (knobEls[key] || []).forEach(k => { drawKnob(k, P); k.classList.add("touched"); });
    if (key === "master") { $("#masterFader").value = Math.round(v * 100); $("#masterOut").textContent = Math.round(v * 100); }
    const now = performance.now();
    if (src && (!knobLogT[key] || now - knobLogT[key] > 250)) {
      knobLogT[key] = now;
      const cc = 3 + MPD_KNOBS.indexOf(key);
      log(src === "ui" ? "ui" : "midi", `${MPD_KNOBS.includes(key) ? `CC${cc} ` : ""}${P.label} = <em>${P.fmt(v)}</em>`);
    }
  }

  function segment(sel, onPick) {
    const root = $(sel);
    root.querySelectorAll("button").forEach(b => b.onclick = () => {
      root.querySelectorAll("button").forEach(x => x.classList.toggle("on", x === b));
      onPick(b.dataset.v);
    });
  }
  function setSegment(sel, v) { $(sel).querySelectorAll("button").forEach(x => x.classList.toggle("on", x.dataset.v === v)); }

  // ===================================================================
  // Panel contents
  // ===================================================================
  // Worlds
  const worldEls = {};
  WORLDS.forEach((w, i) => {
    const el = h("div", "world", `<span class="badge"></span><div class="n">${String(i + 1).padStart(2, "0")} · ${w.from}–${w.to}min</div>
      <div class="name">${w.name}</div><div class="sub">${w.sub}</div><div class="bar"></div>`);
    el.style.setProperty("--c", cssVar(w.c));
    el.onclick = () => setWorld(w.id, "ui");
    worldEls[w.id] = el;
    $("#worldList").append(el);
  });
  segment("#joinMode", v => { state.join = v; log("ui", `つなぎ → <em>${v}</em>`); });
  $("#joinBeats").oninput = e => { state.joinBeats = +e.target.value; $("#joinBeatsOut").textContent = state.joinBeats + " beats"; };

  function setWorld(id, src = "midi") {
    if (id === state.world) return;
    state.prevWorld = state.world;
    state.world = id;
    state.worldT = performance.now();
    const w = WORLDS.find(x => x.id === id);
    $("#pgmWorld").textContent = w.name;
    $("#sbWorld").textContent = "World: " + w.name;
    refreshWorlds();
    log(src, `world → <em>${w.name}</em> (${state.join}, ${state.join === "cut" ? 0 : state.joinBeats} beats)`);
  }
  function refreshWorlds() {
    const i = WORLDS.findIndex(w => w.id === state.world);
    WORLDS.forEach((w, j) => {
      const el = worldEls[w.id];
      el.classList.toggle("live", j === i);
      el.classList.toggle("next", j === (i + 1) % WORLDS.length);
      el.querySelector(".badge").textContent = j === i ? "LIVE" : j === (i + 1) % WORLDS.length ? "NEXT" : "";
    });
  }

  // Camera
  const shotEls = {};
  SHOTS.forEach((s, i) => {
    const b = h("button", "shot", `<div class="thumb" style="--h:${s.h}"></div><span class="nm">${s.id}</span><span class="key">${i + 5}</span>`);
    b.onclick = () => setShot(s.id, state.camMode === "cut", "ui");
    shotEls[s.id] = b;
    $("#shotList").append(b);
  });
  segment("#camMode", v => { state.camMode = v; });
  ["zoom", "fstop", "blend", "hand"].forEach(k => $("#camKnobs").append(knob(k)));

  function setShot(id, cut, src = "midi") {
    state.shot = id;
    Object.entries(shotEls).forEach(([k, b]) => b.classList.toggle("on", k === id));
    $("#pgmShot").textContent = id;
    log(src, `shot → <em>${id}</em> ${cut ? "(カット)" : `(移る ${PARAMS.blend.fmt(PARAMS.blend.v)})`}`);
  }

  // Cutout
  segment("#matteMode", v => setMatte(v, "ui"));
  FILLS.forEach((c, i) => {
    const s = h("div", "swatch");
    s.style.setProperty("--c", cssVar(c));
    s.onclick = () => setFill(i, "ui");
    $("#fillSwatches").append(s);
  });
  IDS.forEach(([n, c], i) => {
    const chip = h("div", "id-chip", `<i></i>${n}<span class="num">#${i}</span>`);
    chip.style.setProperty("--c", cssVar(c));
    chip.onclick = () => toggleId(i, "ui");
    $("#idList").append(chip);
  });
  ["fill", "feather"].forEach(k => $("#matteKnobs").append(knob(k)));

  function setMatte(v, src = "midi") {
    state.matte = v; setSegment("#matteMode", v); $("#pgmMatte").textContent = v;
    log(src, `matte → <em>${v}</em>`);
  }
  function cycleMatte() { const m = ["Cutout", "SplitMatte", "Join"]; setMatte(m[(m.indexOf(state.matte) + 1) % m.length]); }
  function setFill(i, src = "midi") {
    state.fill = i;
    document.querySelectorAll(".swatch").forEach((s, j) => s.classList.toggle("on", j === i));
    if (src) log(src, `fill → <em>${FILLS[i]}</em>`);
  }
  function toggleId(i, src = "midi") {
    state.ids.has(i) ? state.ids.delete(i) : state.ids.add(i);
    document.querySelectorAll(".id-chip").forEach((c, j) => c.classList.toggle("on", state.ids.has(j)));
    log(src, `ID ${IDS[i][0]} ${state.ids.has(i) ? "<em>on</em>" : "off"}`);
  }

  // MPD218
  function buildPads() {
    const root = $("#pads");
    root.textContent = "";
    const bank = PAD_BANKS[state.bank];
    // Visual order: top row = pads 13–16, bottom row = pads 1–4.
    for (let row = 3; row >= 0; row--) {
      for (let col = 0; col < 4; col++) {
        const idx = row * 4 + col;
        const [fn, c, act] = bank[idx];
        const note = BANK_NOTE[state.bank] + idx;
        const p = h("div", "pad" + (act ? "" : " empty"),
          `<span class="no">${idx + 1}</span><span class="note">${note}</span><span class="fn">${fn || "未割り当て"}</span>`);
        if (c) p.style.setProperty("--c", cssVar(c));
        p.addEventListener("pointerdown", () => hitPad(idx, "ui"));
        root.append(p);
      }
    }
  }
  function hitPad(idx, src = "midi") {
    const bank = PAD_BANKS[state.bank];
    const [fn, , act] = bank[idx];
    const el = $("#pads").children[(3 - Math.floor(idx / 4)) * 4 + idx % 4];
    el.classList.add("hit");
    setTimeout(() => el.classList.remove("hit"), 90);
    log("midi", `NoteOn ch10 n${BANK_NOTE[state.bank] + idx} v127 → <em>${fn || "—"}</em>`);
    if (act) act();
  }
  segment("#padBank", v => { state.bank = v; buildPads(); });
  buildPads();
  MPD_KNOBS.forEach((k, i) => $("#mpdKnobs").append(knob(k, `K${i + 1} ${PARAMS[k].label}`)));

  // Layers
  LAYERS.forEach(L => {
    const li = h("li", "layer" + (L.on ? "" : " off"),
      `<button class="eye">${L.on ? "●" : "○"}</button><i></i><span class="nm">${L.name}</span>
       <input type="range" min="0" max="100" value="${L.v * 100}"><output>${Math.round(L.v * 100)}</output>`);
    li.style.setProperty("--c", cssVar(L.c));
    li.querySelector(".eye").onclick = e => { L.on = !L.on; li.classList.toggle("off", !L.on); e.target.textContent = L.on ? "●" : "○"; log("ui", `layer ${L.name} ${L.on ? "on" : "off"}`); };
    li.querySelector("input").oninput = e => { L.v = e.target.value / 100; li.querySelector("output").textContent = e.target.value; };
    $("#layerList").append(li);
  });

  // Master
  $("#masterFader").oninput = e => setParam("master", e.target.value / 100, "ui");
  function toggleBlackout() {
    state.blackout = !state.blackout;
    $("#blackoutBtn").classList.toggle("on", state.blackout);
    $("#blackoutVeil").classList.toggle("on", state.blackout);
    log("key", `blackout <em>${state.blackout ? "ON" : "off"}</em>`);
  }

  // ===================================================================
  // Transport: BPM, tap, timer
  // ===================================================================
  function setBpm(v) { state.bpm = clamp(v, 40, 240); $("#bpmValue").textContent = state.bpm.toFixed(1); }
  function tap() {
    const now = performance.now();
    state.taps = state.taps.filter(t => now - t < 2000);
    state.taps.push(now);
    if (state.taps.length >= 2) {
      const iv = (state.taps[state.taps.length - 1] - state.taps[0]) / (state.taps.length - 1);
      setBpm(60000 / iv);
    }
    state.beatT0 = now;
    log("key", `tap → <em>${state.bpm.toFixed(1)} BPM</em>`);
  }

  const actions = {
    "bpm-down": () => setBpm(Math.round(state.bpm) - 1),
    "bpm-up":   () => setBpm(Math.round(state.bpm) + 1),
    tap,
    "timer-toggle": () => { state.timerRun = !state.timerRun; $("#timerBtn").textContent = state.timerRun ? "❚❚" : "▶"; },
    theme: () => {
      const r = document.documentElement;
      r.dataset.theme = r.dataset.theme === "dark" ? "mirage" : "dark";
      styleCache = null;
      log("ui", `theme → <em>${r.dataset.theme}</em>`);
    },
    blackout: toggleBlackout,
    white: () => { state.white = 1; log("ui", "white flash"); },
    panic: () => {
      if (!state.blackout) toggleBlackout();
      state.ids.clear();
      document.querySelectorAll(".id-chip").forEach(c => c.classList.remove("on"));
      log("key", "<em>全消し</em> — blackout, IDs cleared");
    },
  };
  document.addEventListener("click", e => { const b = e.target.closest("[data-act]"); if (b && actions[b.dataset.act]) actions[b.dataset.act](); });

  document.addEventListener("keydown", e => {
    if (e.target.matches("input, textarea")) return;
    const k = e.key.toLowerCase();
    if (k >= "1" && k <= "4") setWorld(WORLDS[+k - 1].id, "key");
    else if (k === "t") tap();
    else if (k === "b") toggleBlackout();
    else if (k === " ") { e.preventDefault(); const i = SHOTS.findIndex(s => s.id === state.shot); setShot(SHOTS[(i + 1) % SHOTS.length].id, true, "key"); }
  });

  // ===================================================================
  // Program canvas (stand-in for the Syphon output)
  // ===================================================================
  const cv = $("#programCanvas"), g = cv.getContext("2d");
  const W = cv.width, H = cv.height;

  const draw = {
    city(t, beat) {
      g.fillStyle = "#D9D7D0"; g.fillRect(0, 0, W, H);
      for (let layer = 0; layer < 3; layer++) {
        const speed = 20 + layer * 40, base = H * (0.55 + layer * 0.15), shade = 235 - layer * 25;
        g.fillStyle = `rgb(${shade},${shade},${shade - 4})`;
        for (let i = -1; i < 14; i++) {
          const x = ((i * 130 - t * speed) % (W + 260) + W + 260) % (W + 260) - 130;
          const bh = 80 + ((i * 97 + layer * 31) % 7) * 40 * (1 + layer * 0.3);
          g.fillRect(x, base - bh, 100 - layer * 10, bh + H);
        }
      }
      g.fillStyle = `rgba(0,0,0,${0.05 + 0.05 * (1 - beat)})`; g.fillRect(0, 0, W, H);
    },
    sento(t, beat) {
      g.fillStyle = "#3A2418"; g.fillRect(0, 0, W, H);
      g.strokeStyle = "rgba(255,180,120,.18)"; g.lineWidth = 2;
      for (let x = 0; x < W; x += 48) { g.beginPath(); g.moveTo(x, H * 0.45); g.lineTo(x + (x - W / 2) * 0.8, H); g.stroke(); }
      for (let y = H * 0.45; y < H; y += 30 + (y - H * 0.45) * 0.25) { g.beginPath(); g.moveTo(0, y); g.lineTo(W, y); g.stroke(); }
      g.fillStyle = color("--orange"); g.globalAlpha = 0.85; g.fillRect(W * 0.2, H * 0.55, W * 0.6, H * 0.18); g.globalAlpha = 1;
      for (let i = 0; i < 18; i++) {
        const x = (i * 97 + Math.sin(t * 0.5 + i) * 40) % W, y = H * 0.55 - ((t * 30 + i * 53) % (H * 0.6));
        g.fillStyle = `rgba(255,240,220,${0.08 + 0.06 * beat})`;
        g.beginPath(); g.arc(x, y, 30 + (i % 4) * 14, 0, Math.PI * 2); g.fill();
      }
    },
    sea(t, beat) {
      const gr = g.createLinearGradient(0, 0, 0, H); gr.addColorStop(0, "#0E3D5C"); gr.addColorStop(1, "#04121F");
      g.fillStyle = gr; g.fillRect(0, 0, W, H);
      g.strokeStyle = `rgba(149,230,203,${0.18 + 0.2 * beat})`; g.lineWidth = 2;
      for (let k = 0; k < 10; k++) {
        g.beginPath();
        for (let x = 0; x <= W; x += 16) g.lineTo(x, 40 + k * 18 + Math.sin(x * 0.012 + t * 1.5 + k) * 10);
        g.stroke();
      }
      for (let i = 0; i < 9; i++) {
        const x = ((i * 170 + t * (40 + i * 6)) % (W + 120)) - 60, y = H * 0.45 + Math.sin(t + i) * 60 + i * 22;
        g.fillStyle = color("--cyan");
        g.beginPath(); g.ellipse(x, y, 22, 8, 0, 0, Math.PI * 2); g.fill();
        g.beginPath(); g.moveTo(x - 20, y); g.lineTo(x - 34, y - 9); g.lineTo(x - 34, y + 9); g.fill();
      }
    },
    forest(t, beat) {
      g.fillStyle = "#0F1A12"; g.fillRect(0, 0, W, H);
      for (let layer = 0; layer < 4; layer++) {
        const s = 0.4 + layer * 0.3, sp = 10 + layer * 25;
        g.fillStyle = `rgba(${40 + layer * 25},${70 + layer * 35},${40 + layer * 15},1)`;
        for (let i = -1; i < 12; i++) {
          const x = ((i * 150 * s - t * sp) % (W + 300) + W + 300) % (W + 300) - 150;
          g.fillRect(x, 0, 18 * s * 2, H);
          g.beginPath(); g.arc(x + 18 * s, H * 0.2 + layer * 30, 70 * s, 0, Math.PI * 2); g.fill();
        }
      }
      g.fillStyle = `rgba(170,217,76,${0.04 + 0.08 * beat})`; g.fillRect(0, 0, W, H);
    },
  };

  function drawMatte(t, beat) {
    const fc = color(FILLS[state.fill]);
    const amt = PARAMS.fill.v;
    g.save();
    g.globalAlpha = amt;
    g.fillStyle = fc;
    if (state.matte === "Cutout") {
      // a person-like silhouette, as if ID "人" were cut out and filled
      if (state.ids.size) {
        const x = W / 2 + Math.sin(t * 0.6) * 60, y = H * 0.62, s = 1 + 0.04 * beat;
        g.beginPath(); g.arc(x, y - 210 * s, 46 * s, 0, Math.PI * 2); g.fill();
        g.beginPath(); g.roundRect(x - 62 * s, y - 155 * s, 124 * s, 250 * s, 50 * s); g.fill();
      }
    } else if (state.matte === "SplitMatte") {
      const k = Math.sin(t * 0.4) * 120;
      g.beginPath(); g.moveTo(W * 0.5 + k - 200, 0); g.lineTo(W, 0); g.lineTo(W, H); g.lineTo(W * 0.5 + k + 200, H); g.closePath(); g.fill();
    } else {
      g.globalCompositeOperation = "destination-in";
      g.globalAlpha = 1;
      g.beginPath(); g.arc(W / 2, H / 2, H * (0.35 + 0.08 * beat), 0, Math.PI * 2); g.fill();
    }
    g.restore();
  }

  let last = performance.now(), frames = 0, fpsT = last, lastBeat = -1;
  function frame(now) {
    const dt = (now - last) / 1000; last = now;
    const beatLen = 60000 / state.bpm;
    const beats = (now - state.beatT0) / beatLen;
    const bi = Math.floor(beats), phase = beats - bi;
    const pulse = Math.pow(1 - phase, 3);
    if (bi !== lastBeat) {
      lastBeat = bi;
      document.querySelectorAll("#beats i").forEach((d, i) => d.classList.toggle("on", i === ((bi % 4) + 4) % 4));
    }

    // timer
    if (state.timerRun) state.elapsed += dt;
    const remain = Math.max(0, 1800 - state.elapsed);
    $("#showTimer").textContent = `${String(Math.floor(remain / 60)).padStart(2, "0")}:${String(Math.floor(remain % 60)).padStart(2, "0")}`;
    const min = state.elapsed / 60;
    WORLDS.forEach(w => { worldEls[w.id].querySelector(".bar").style.width = clamp((min - w.from) / (w.to - w.from), 0, 1) * 100 + "%"; });

    // program
    const t = now / 1000;
    const trans = state.join === "cut" || !state.prevWorld ? 1 : clamp((now - state.worldT) / (beatLen * Math.max(1, state.joinBeats)), 0, 1);
    g.save();
    g.globalAlpha = 1;
    if (trans < 1) draw[state.prevWorld](t, pulse);
    g.globalAlpha = trans;
    draw[state.world](t, pulse);
    g.restore();
    drawMatte(t, pulse);
    if (state.flash > 0.01) { g.fillStyle = color(FILLS[state.fill]); g.globalAlpha = state.flash; g.fillRect(0, 0, W, H); g.globalAlpha = 1; state.flash *= 0.88; }
    if (state.white > 0.01) { g.fillStyle = "#fff"; g.globalAlpha = state.white; g.fillRect(0, 0, W, H); g.globalAlpha = 1; state.white *= 0.85; }
    if (PARAMS.master.v < 1) { g.fillStyle = "#000"; g.globalAlpha = 1 - PARAMS.master.v; g.fillRect(0, 0, W, H); g.globalAlpha = 1; }

    frames++;
    if (now - fpsT > 500) { $("#sbFps").textContent = Math.round(frames * 1000 / (now - fpsT)) + " fps"; frames = 0; fpsT = now; }
    requestAnimationFrame(frame);
  }

  // ===================================================================
  // Boot
  // ===================================================================
  render();
  refreshWorlds();
  setShot("Walk", true, null);
  setFill(0, null);
  document.querySelectorAll(".id-chip").forEach((c, j) => c.classList.toggle("on", state.ids.has(j)));
  $("#log").textContent = "";
  log("ui", "Krab VJ UI mock ready — <em>パネルの見出しをドラッグで組み替え</em>");
  requestAnimationFrame(frame);
})();
