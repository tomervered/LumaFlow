let studioCanvasMode = "arrange";
let studioMotionSpeed = 40;
let studio, draftScene, draftMap, pieceIndex = 0, layerIndex = 0, studioPoints = [], studioBusy = false, studioDirty = false, studioLoading = false, previewSignature = "";
const studioId = () => Array.from(crypto.getRandomValues(new Uint8Array(16)), (v) => v.toString(16).padStart(2, "0")).join("");
const clone = (v) => JSON.parse(JSON.stringify(v));
const option = (v, n) => `<option value="${escapeHtml(v)}">${escapeHtml(n)}</option>`;
function field(key, label, value, type = "number", extra = "") {
  return `<label>${escapeHtml(label)}<input data-key="${key}" type="${type}" ${type === "checkbox" ? value ? "checked" : "" : `value="${escapeHtml(value)}"`} ${extra}></label>`;
}
function selectField(key, label, value, items) {
  return `<label>${escapeHtml(label)}<select data-key="${key}">${items.map(([v, n]) => `<option value="${escapeHtml(v)}" ${v === value ? "selected" : ""}>${escapeHtml(n)}</option>`).join("")}</select></label>`;
}
function bindFields(id, obj, after = () => {
}) {
  $$(id + " [data-key]").forEach((el) => el.oninput = () => {
    obj[el.dataset.key] = el.type === "checkbox" ? el.checked : el.type === "number" || typeof obj[el.dataset.key] === "number" ? Number(el.value) : el.value;
    studioDirty = true;
    after(el.dataset.key);
  });
}
async function loadStudio() {
  if (studioLoading) return;
  studioLoading = true;
  if (studioDirty && studio) {
    studioLoading = false;
    drawStudio();
    return;
  }
  try {
    studio = await api("studio");
    draftScene = clone(studio.scene);
    studioMotionSpeed = state.lighting.speed;
    draftMap = clone(studio.layout);
    pieceIndex = 0;
    layerIndex = 0;
    $("#studio-preset").innerHTML = studio.presets.map((p) => option(p.id, p.name)).join("");
    previewSignature = "";
    renderStudio();
    await previewStudio();
  } catch (e) {
    toast(e.message);
  } finally {
    studioLoading = false;
  }
}
function renderStudio() {
  renderPieces();
  renderLayers();
  const s = draftScene, r = s.region || { x: 0, y: 0, width: 1, height: 1 };
  s.region = r;
  $("#studio-global").innerHTML = field("name", "Scene name", s.name, "text", 'maxlength="80"') + field("brightness", "Brightness %", state.lighting.brightness, "number", 'min="0" max="100"') + field("motionSpeed", "Motion speed %", studioMotionSpeed, "number", 'min="1" max="100"') + field("smoothing", "Smoothing (ms)", s.smoothing, "number", 'min="0" max="2000"') + field("gamma", "Gamma", s.gamma, "number", 'min="0.5" max="3" step="0.1"') + selectField("monitor", "Screen display", s.monitor, studio.monitors.map((m) => [m.id, m.name + " \xB7 " + m.width + "\xD7" + m.height])) + field("honorOverrides", "Keep individual LED colors", s.honorOverrides, "checkbox");
  bindFields("#studio-global", s);
  $("#studio-global [data-key=brightness]").oninput = () => {
    studioDirty = true;
  };
  $("#studio-global [data-key=motionSpeed]").oninput = (event) => {
    studioMotionSpeed = Number(event.target.value);
    studioDirty = true;
  };
  const crop = document.createElement("div");
  crop.className = "span-two studio-form";
  crop.innerHTML = '<span class="span-two studio-note">Screen crop \xB7 normalized 0\u20131 (full display: 0, 0, 1, 1)</span>' + ["x", "y", "width", "height"].map((k) => field(k, k, r[k], "number", 'min="0" max="1" step="0.01"')).join("");
  $("#studio-global").append(crop);
  crop.querySelectorAll("input").forEach((el) => el.oninput = () => {
    r[el.dataset.key] = Number(el.value);
    studioDirty = true;
  });
}
function renderPieces() {
  const gs = draftMap.groups;
  pieceIndex = Math.max(0, Math.min(pieceIndex, gs.length - 1));
  $("#studio-piece").innerHTML = gs.map((g2, i) => option(i, g2.name)).join("");
  $("#studio-piece").value = pieceIndex;
  const g = gs[pieceIndex];
  renderHeaderCount(g);
  if (!g) {
    $("#piece-form").innerHTML = '<p class="studio-note">No pieces. Detected zones receive automatic mapping.</p>';
    return;
  }
  const zones = state.rgb.devices.flatMap((d) => d.zoneDetails.map((z) => [d.key + "|" + z.index, d.name + " / " + z.name + " \xB7 " + z.count + " LEDs"]));
  $("#piece-form").innerHTML = field("name", "Piece name", g.name, "text", 'maxlength="80"') + selectField("target", "Device / header", g.deviceKey + "|" + g.zone, zones) + selectField("shape", "Shape", g.shape, [["line", "Line / dots"], ["ring", "Ring / dots"], ["fan", "Ring / segments"], ["grid", "Grid / dots"], ["point", "Point"]]) + field("start", "First LED (0 based)", g.start, "number", 'min="0"') + field("count", "Count (0 = all remaining)", g.count, "number", 'min="0"') + field("reverse", "Reverse LED order", g.reverse, "checkbox") + ["x", "y", "width", ...["fan", "ring"].includes(g.shape) ? [] : ["height"]].map((k) => field(k, ["fan", "ring"].includes(g.shape) && k === "width" ? "Diameter (0\u20131)" : k + " (0\u20131)", g[k], "number", 'min="0" max="2" step="0.01"')).join("") + field("rotation", "Rotation \xB0", g.rotation, "number", 'step="5"') + field("columns", "Grid columns", g.columns, "number", 'min="1" max="1000"') + field("serpentine", "Serpentine grid wiring", g.serpentine, "checkbox");
  bindFields("#piece-form", g, (key) => {
    if (key === "shape") {
      if (["fan", "ring"].includes(g.shape)) g.width = g.height = 0.32;
      renderPieces();
    }
    if (key === "target") {
      const [dk, z] = g.target.split("|");
      g.deviceKey = dk;
      g.zone = Number(z);
      delete g.target;
      renderHeaderCount(g);
    }
    if (key === "name") $("#studio-piece").options[pieceIndex].textContent = g.name;
  });
}
function renderLayers() {
  const ls = draftScene.layers;
  layerIndex = Math.max(0, Math.min(layerIndex, ls.length - 1));
  $("#studio-layer").innerHTML = ls.map((l2, i) => option(i, i + 1 + ". " + (studio.effects.find((e) => e.id === l2.effect)?.name || l2.effect))).join("");
  $("#studio-layer").value = layerIndex;
  const l = ls[layerIndex];
  $("#layer-form").innerHTML = selectField("effect", "Effect", l.effect, studio.effects.map((e) => [e.id, e.name])) + selectField("groupId", "Apply to", l.groupId || "", [["", "Every mapped LED"], ...draftMap.groups.map((g) => [g.id, g.name])]) + field("color", l.effect === "spectrum" ? "Bass color" : "Color", l.color, "color") + field("color2", l.effect === "spectrum" ? "Treble color" : "Second color", l.color2, "color") + (["audio", "spectrum"].includes(l.effect) ? field("audioGain", "Audio sensitivity", l.audioGain ?? 1, "number", 'min="0.1" max="8" step="0.1"') : "") + (l.effect === "spectrum" ? selectField("audioResponse", "Frequency response", l.audioResponse ?? "level", [["level", "Band level"], ["changes", "Changes within each band"], ["hybrid", "Level + changes"]]) + field("bassGain", "Bass gain", l.bassGain ?? 1, "number", 'min="0" max="8" step="0.1"') + field("midGain", "Mid gain", l.midGain ?? 1, "number", 'min="0" max="8" step="0.1"') + field("trebleGain", "Treble gain", l.trebleGain ?? 1, "number", 'min="0" max="8" step="0.1"') : "") + selectField("space", "Coordinates", l.space, [["layout", "Canvas positions"], ["path", "LED order in each piece"], ["radial", "Distance from center"]]) + selectField("blend", "Blend", l.blend, ["replace", "add", "screen", "multiply", "max"].map((x) => [x, x])) + field("opacity", "Opacity %", l.opacity, "number", 'min="0" max="100"') + field("speed", "Speed multiplier", l.speed, "number", 'min="0" max="8" step="0.1"') + field("scale", "Repeats / scale", l.scale, "number", 'min="0.1" max="20" step="0.1"') + field("direction", "Direction \xB0", l.direction, "number", 'step="5"') + field("width", "Trail width", l.width, "number", 'min="0.005" max="1" step="0.01"') + field("density", "Sparkle density", l.density, "number", 'min="0" max="1" step="0.05"') + field("enabled", "Layer enabled", l.enabled, "checkbox");
  const help = () => $("#layer-help").textContent = studio.effects.find((e) => e.id === l.effect)?.description || "";
  bindFields("#layer-form", l, (key) => {
    if (key === "effect") {
      const i = layerIndex;
      renderLayers();
      layerIndex = i;
    }
    help();
  });
  help();
}
async function previewStudio() {
  if (page !== "lighting" || !$("#lighting-studio").open || !draftScene || studioBusy || document.hidden) return;
  studioBusy = true;
  try {
    const signature = JSON.stringify([draftScene, draftMap, state.rgb.devices.map((d) => [d.key, d.zoneDetails])]);
    const p = await api("studio/preview", { scene: draftScene, layout: draftMap, time: performance.now() / 1e3 * studioMotionSpeed / 40, compact: signature === previewSignature });
    if (p.points) studioPoints = p.points;
    else if (p.colors?.length === studioPoints.length) for (let i = 0; i < studioPoints.length; i++) studioPoints[i].color = p.colors[i];
    else {
      previewSignature = "";
      return;
    }
    previewSignature = signature;
    $("#studio-count").textContent = studioPoints.length + " mapped LEDs";
    $("#studio-status").textContent = (studioDirty ? "Unsaved draft \xB7 " : "") + (studioCanvasMode === "select" ? "LED selection \xB7 output " : "Software preview \xB7 output ") + (state?.lighting.enabled ? "active" : "paused") + (draftScene.layers.some((l) => ["screen", "audio", "spectrum"].includes(l.effect) && l.enabled) ? " \xB7 live inputs require an applied scene" : "");
    renderOverrideControls();
    drawStudio();
  } catch (e) {
    $("#studio-status").textContent = e.message;
  } finally {
    studioBusy = false;
  }
}
function drawStudio() {
  const c = canvasContext("#studio-canvas");
  if (!c) return;
  const { ctx, w, h } = c, pad = 20;
  ctx.strokeStyle = "#282435";
  for (let i = 0; i <= 10; i++) {
    ctx.beginPath();
    ctx.moveTo(pad + (w - 2 * pad) * i / 10, pad);
    ctx.lineTo(pad + (w - 2 * pad) * i / 10, h - pad);
    ctx.moveTo(pad, pad + (h - 2 * pad) * i / 10);
    ctx.lineTo(w - pad, pad + (h - 2 * pad) * i / 10);
    ctx.stroke();
  }
  const chosen = draftMap?.groups[pieceIndex];
  const fanGroups = /* @__PURE__ */ new Set();
  for (const g of draftMap?.groups || []) {
    if (g.shape === "fan") {
      fanGroups.add(g.id);
      drawLedRing(ctx, g, studioPoints.filter((p) => p.groupId === g.id), w, h, pad);
    }
  }
  for (const p of studioPoints) {
    if (fanGroups.has(p.groupId)) continue;
    const x = pad + p.x * (w - pad * 2), y = pad + p.y * (h - pad * 2);
    const selected = studioCanvasMode === "select" && p.deviceKey === ledDeviceKey && selectedLeds.has(p.led);
    ctx.fillStyle = studioCanvasMode === "select" ? state?.rgb.frames?.[p.deviceKey]?.[p.led] || p.color : p.color;
    ctx.beginPath();
    ctx.arc(x, y, Math.max(2, Math.min(6, 240 / Math.sqrt(studioPoints.length || 1))), 0, Math.PI * 2);
    ctx.fill();
    if (selected) {
      ctx.strokeStyle = "#66d9c5";
      ctx.lineWidth = 3;
      ctx.stroke();
    } else if (studioCanvasMode === "arrange" && p.groupId === chosen?.id) {
      ctx.strokeStyle = "#ddd0ff";
      ctx.lineWidth = 1;
      ctx.stroke();
    }
  }
  if (chosen) {
    ctx.fillStyle = "#cabbff";
    ctx.font = "11px Segoe UI";
    ctx.fillText(chosen.name, Math.min(w - 100, Math.max(10, pad + chosen.x * (w - 40))), Math.max(12, pad + chosen.y * (h - 40) - 15));
  }
}
$("#studio-piece").onchange = () => {
  pieceIndex = Number($("#studio-piece").value);
  renderPieces();
  drawStudio();
};
$("#studio-layer").onchange = () => {
  layerIndex = Number($("#studio-layer").value);
  renderLayers();
};
$("#studio-load").onclick = () => {
  draftScene = clone(studio.presets.find((p) => p.id === $("#studio-preset").value).scene);
  layerIndex = 0;
  studioDirty = true;
  renderStudio();
  previewStudio();
};
$("#piece-add").onclick = () => {
  if (draftMap.groups.length >= 128) return toast("Up to 128 pieces.");
  const first = state.rgb.devices.find((d) => d.zoneDetails.length);
  if (!first) return toast("Connect a device first.");
  draftMap.groups.push({ id: studioId(), name: "New piece", deviceKey: first.key, zone: first.zoneDetails[0].index, start: 0, count: 0, shape: "line", x: 0.5, y: 0.5, width: 0.7, height: 0.2, rotation: 0, reverse: false, columns: 8, serpentine: true });
  pieceIndex = draftMap.groups.length - 1;
  studioDirty = true;
  renderPieces();
  toast("Choose its header and range. Split existing ranges to avoid overlap.");
};
$("#piece-remove").onclick = () => {
  const g = draftMap.groups[pieceIndex];
  if (!g) return;
  draftMap.groups.splice(pieceIndex, 1);
  draftScene.layers.forEach((l) => {
    if (l.groupId === g.id) l.groupId = null;
  });
  studioDirty = true;
  renderPieces();
  renderLayers();
};
$("#layer-add").onclick = () => {
  if (draftScene.layers.length >= 12) return toast("Up to 12 layers.");
  draftScene.layers.push({ id: studioId(), effect: "comet", color: "#ffffff", color2: "#66d9c5", opacity: 100, blend: "add", space: "path", groupId: null, speed: 1, scale: 1, direction: 0, width: 0.15, density: 0.4, enabled: true });
  layerIndex = draftScene.layers.length - 1;
  studioDirty = true;
  renderLayers();
};
$("#layer-remove").onclick = () => {
  if (draftScene.layers.length === 1) return toast("Keep at least one layer.");
  draftScene.layers.splice(layerIndex, 1);
  studioDirty = true;
  renderLayers();
};
for (const [id, offset] of [["layer-up", -1], ["layer-down", 1]]) $("#" + id).onclick = () => {
  const ls = draftScene.layers, j = layerIndex + offset;
  if (j < 0 || j >= ls.length) return;
  [ls[j], ls[layerIndex]] = [ls[layerIndex], ls[j]];
  layerIndex = j;
  studioDirty = true;
  renderLayers();
};
$("#mapping-save").onclick = async () => {
  try {
    await api("studio/mapping", draftMap);
    toast("Map saved.");
  } catch (e) {
    toast(e.message);
  }
};
let studioSaving = false;
async function saveStudio(enabled) {
  if (studioSaving) return;
  studioSaving = true;
  try {
    await api("studio/preview", { scene: draftScene, layout: draftMap, time: 0 });
    // Mapping and scene are committed together so a rejected scene cannot leave a half-saved map.
    await api("studio/scene", { scene: draftScene, layout: draftMap, enabled, brightness: Number($("#studio-global [data-key=brightness]").value), speed: studioMotionSpeed });
    studioDirty = false;
    toast(enabled ? "Mapped scene applied." : "Scene saved. Output paused.");
    await refresh();
  } catch (e) {
    toast(e.message);
  } finally {
    studioSaving = false;
  }
}
$("#studio-apply").onclick = () => saveStudio(true);
$("#studio-save").onclick = () => saveStudio(false);
$("#studio-pause").onclick = async () => {
  try {
    await api("lighting", { ...state.lighting, enabled: false });
    await refresh();
    toast("Lighting paused.");
  } catch (e) {
    toast(e.message);
  }
};
$("#studio-export").onclick = () => {
  const blob = new Blob([JSON.stringify({ version: 1, layout: draftMap, scene: draftScene }, null, 2)], { type: "application/json" }), url = URL.createObjectURL(blob), a = document.createElement("a");
  a.href = url;
  a.download = "LumaFlow-scene.json";
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1e3);
};
$("#studio-import").onchange = async (e) => {
  try {
    const f = e.target.files[0];
    if (!f) return;
    if (f.size > 131072) throw Error("Layout file is too large.");
    const v = JSON.parse(await f.text());
    if (v.version !== 1 || !v.scene || !v.layout) throw Error("Choose an exported LumaFlow scene.");
    await api("studio/preview", { scene: v.scene, layout: v.layout, time: 0 });
    draftScene = v.scene;
    draftMap = v.layout;
    pieceIndex = layerIndex = 0;
    studioDirty = true;
    renderStudio();
    toast("Draft imported. Map device headers before applying on another PC.");
  } catch (err) {
    toast(err.message);
  } finally {
    e.target.value = "";
  }
};
let studioDrag = null;
$("#studio-canvas").onpointerdown = (e) => {
  if (!draftMap) return;
  const r = e.currentTarget.getBoundingClientRect(), x = (e.clientX - r.left - 20) / (r.width - 40), y = (e.clientY - r.top - 20) / (r.height - 40);
  if (studioCanvasMode === "select") {
    let picked = null, distance = 18;
    for (const p of studioPoints) {
      const delta = Math.hypot((p.x - x) * (r.width - 40), (p.y - y) * (r.height - 40));
      if (delta < distance) {
        picked = p;
        distance = delta;
      }
    }
    if (picked) selectCanvasLed(picked.deviceKey, picked.led);
    return;
  }
  const nearest = studioPoints.reduce((a, p) => Math.hypot(p.x - x, p.y - y) < (a?.distance ?? 0.09) ? { id: p.groupId, distance: Math.hypot(p.x - x, p.y - y) } : a, null);
  if (nearest) {
    const i = draftMap.groups.findIndex((g2) => g2.id === nearest.id);
    if (i >= 0) {
      pieceIndex = i;
      renderPieces();
    }
  }
  const g = draftMap.groups[pieceIndex];
  if (!g) return;
  studioDrag = { x, y, gx: g.x, gy: g.y };
  e.currentTarget.setPointerCapture(e.pointerId);
};
$("#studio-canvas").onpointermove = (e) => {
  if (!studioDrag) return;
  const r = e.currentTarget.getBoundingClientRect(), g = draftMap.groups[pieceIndex];
  g.x = Math.max(0, Math.min(1, studioDrag.gx + (e.clientX - r.left - 20) / (r.width - 40) - studioDrag.x));
  g.y = Math.max(0, Math.min(1, studioDrag.gy + (e.clientY - r.top - 20) / (r.height - 40) - studioDrag.y));
  studioDirty = true;
  for (const key of ["x", "y"]) {
    const input = $("#piece-form [data-key=" + key + "]");
    if (input) input.value = g[key].toFixed(3);
  }
};
$("#studio-canvas").onpointerup = () => {
  studioDrag = null;
  previewStudio();
};
$("#studio-canvas").onpointercancel = () => studioDrag = null;
window.addEventListener("resize", () => {
  if (page === "lighting" && $("#lighting-studio").open) drawStudio();
});
let studioPreviewTimer;
function scheduleStudioPreview() {
  clearTimeout(studioPreviewTimer);
  if (document.hidden || page !== "lighting" || !$("#lighting-studio").open) return;
  studioPreviewTimer = setTimeout(async () => { await previewStudio(); scheduleStudioPreview(); }, 350);
}
document.addEventListener("visibilitychange", scheduleStudioPreview);
$("#lighting-studio").addEventListener("toggle", scheduleStudioPreview);
function setStudioCanvasMode(mode) {
  studioCanvasMode = mode;
  studioDrag = null;
  $("#studio-led-tools").hidden = mode !== "select";
  for (const kind of ["arrange", "select"]) {
    const b = $("#studio-mode-" + kind);
    b.classList.toggle("active", mode === kind);
    b.setAttribute("aria-pressed", String(mode === kind));
  }
  $("#studio-canvas-help").textContent = mode === "select" ? "Tap lights to select them, then set a color or Identify below. Use numbers or zones for dense or overlapping LEDs." : "Drag a piece to position it. Switch to Select LEDs to color or locate lights on this same canvas.";
  if (mode === "select") renderLedMap();
  drawStudio();
  previewStudio();
}
$("#studio-mode-arrange").onclick = () => setStudioCanvasMode("arrange");
$("#studio-mode-select").onclick = () => setStudioCanvasMode("select");
function drawLedRing(ctx, g, points, w, h, pad) {
  if (!points.length) return;
  ctx.save();
  ctx.translate(pad + g.x * (w - 2 * pad), pad + g.y * (h - 2 * pad));
  ctx.scale(w - 2 * pad, h - 2 * pad);
  ctx.rotate(g.rotation * Math.PI / 180);
  ctx.scale(Math.max(1e-3, g.width / 2), Math.max(1e-3, g.width / 2));
  const step = 2 * Math.PI / points.length;
  for (const p of points) {
    const angle = p.path * 2 * Math.PI - Math.PI / 2;
    const selected = studioCanvasMode === "select" && p.deviceKey === ledDeviceKey && selectedLeds.has(p.led);
    ctx.strokeStyle = studioCanvasMode === "select" ? state?.rgb.frames?.[p.deviceKey]?.[p.led] || p.color : p.color;
    ctx.lineWidth = 0.15;
    ctx.beginPath();
    ctx.arc(0, 0, 1, angle - step * 0.44, angle + step * 0.44);
    ctx.stroke();
    if (selected) {
      ctx.strokeStyle = "#66d9c5";
      ctx.lineWidth = 0.035;
      ctx.beginPath();
      ctx.arc(0, 0, 1.12, angle - step * 0.44, angle + step * 0.44);
      ctx.stroke();
    }
  }
  if (studioCanvasMode === "arrange" && draftMap.groups[pieceIndex]?.id === g.id) {
    ctx.strokeStyle = "#ddd0ff";
    ctx.lineWidth = 0.025;
    ctx.beginPath();
    ctx.arc(0, 0, 1.18, 0, Math.PI * 2);
    ctx.stroke();
  }
  ctx.restore();
}
function renderHeaderCount(g) {
  renderHeaderOverrides(g);
  const d = state?.rgb.devices.find((d2) => d2.key === g?.deviceKey), z = d?.zoneDetails.find((z2) => z2.index === g.zone), input = $("#header-led-count"), button = $("#header-count-save");
  input.disabled = !z?.configurable;
  input.value = z && z.countSource !== "unknown" ? z.count : "";
  input.placeholder = "Enter LED count";
  button.disabled = !z?.configurable;
  button.textContent = state.lighting.enabled ? "Pause & save header count" : "Save header count";
  $("#header-count-source").textContent = !z ? "Choose a connected header." : z.configurable ? z.countSource === "unknown" ? "Count unknown. Enter 0 for an unused header." : "Saved configuration: " + z.count + " LEDs. This header does not report its physical LED count." : "Device-reported fixed count: " + z.count + " LEDs.";
}
$("#header-count-save").onclick = async () => {
  const button = $("#header-count-save");
  try {
    const g = draftMap?.groups[pieceIndex], d = state.rgb.devices.find((d2) => d2.key === g?.deviceKey), z = d?.zoneDetails.find((z2) => z2.index === g.zone), input = $("#header-led-count");
    if (!z?.configurable || !input.value.trim() || !input.checkValidity()) throw Error("Enter a whole LED count from 0 to 500.");
    const counts = d.zoneDetails.map((zone) => zone.index === z.index ? Number(input.value) : zone.count);
    button.disabled = true;
    if (state.lighting.enabled) await api("lighting", { ...state.lighting, enabled: false });
    await api("rgb/layout", { deviceId: d.id, counts });
    selectedLeds.clear();
    ledMapSignature = "";
    previewSignature = "";
    await refresh();
    renderPieces();
    await previewStudio();
    toast("Header count saved. Output paused.");
  } catch (e) {
    toast(e.message);
  } finally {
    button.disabled = false;
  }
};
function headerOverrideSelection(g) {
  const d = state?.rgb.devices.find((d2) => d2.key === g?.deviceKey), z = d?.zoneDetails.find((z2) => z2.index === g.zone);
  return { d, z, leds: z ? Object.keys(state.rgb.ledOverrides?.[d.key] || {}).map(Number).filter((i) => i >= z.offset && i < z.offset + z.count) : [] };
}
function renderHeaderOverrides(g) {
  const { leds } = headerOverrideSelection(g);
  $("#header-override-note").textContent = leds.length ? leds.length + " LEDs on this header have saved individual colors." : "";
  $("#header-clear-overrides").hidden = !leds.length;
}
function renderOverrideControls() {
  if (draftScene) renderHeaderOverrides(draftMap?.groups[pieceIndex]);
}
$("#header-clear-overrides").onclick = async () => {
  try {
    const { d, leds } = headerOverrideSelection(draftMap?.groups[pieceIndex]);
    if (!leds.length) return;
    await api("rgb/leds", { deviceId: d.id, leds, color: null });
    await refresh();
    renderOverrideControls();
    await previewStudio();
    toast("Header returned to scene.");
  } catch (e) {
    toast(e.message);
  }
};
