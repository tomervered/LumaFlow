let dashboardTimer;
import { createCoolingController, fanPresets } from "./cooling-controller.js";
import { ApiClient } from "./core/api-client.js";
import { mergeHistory } from "./core/history-store.js";
"use strict";
const $ = (s) => document.querySelector(s), $$ = (s) => [...document.querySelectorAll(s)];
const escapeHtml = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
let token = localStorage.getItem("lumaflow-key") || "", state, historyData = [], page = "overview", unit = localStorage.getItem("lumaflow-unit") || "C", chosenEffect = "rainbow", initializedLighting = false, lastDeviceSignature = "", phoneLink = "", toastTimer;
const effectInfo = {
  rainbow: ["Spectrum flow", "", "A moving rainbow travels through the LEDs on each selected device."],
  wave: ["Aurora wave", "", "Two colors move through the LED layout."],
  static: ["Solid color", "", "Sets all selected LEDs to the chosen color."],
  breathing: ["Breathe", "", "Fades the chosen color in and out. Speed sets the pulse rate."],
  temperature: ["Thermal glow", "", "Tracks the hottest CPU/GPU temperature: green at 35\xB0C, red at 85\xB0C. Gray means unavailable."],
  audio: ["Audio pulse", "", "Responds to audio playing on this PC, using Windows loopback capture. No microphone or audio files are used."],
  screen: ["Screen ambience", "", "Samples the mapped position of each LED on the PC display locally. Images are never saved or sent to your phone."]
};
effectInfo.studio = ["Mapped scene", "", "Open Effects studio to edit this scene."];
const pageInfo = { overview: ["Overview"], lighting: ["Lighting"], cooling: ["Cooling"] };
function toast(message) {
  $("#toast").textContent = message;
  $("#toast").classList.add("visible");
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => $("#toast").classList.remove("visible"), 5500);
}
const httpApi = new ApiClient({ getToken: () => token, setToken: (value) => {
  token = value;
  localStorage.setItem("lumaflow-key", value);
}, onUnauthorized: showPairing, isLocal: ["localhost", "127.0.0.1"].includes(location.hostname) });
function api(path, body, method) {
  return httpApi.request(path, body, method);
}
const presets = fanPresets;
const cooling = createCoolingController({ getState: () => state, $, $$, escapeHtml, api, toast, refresh, canvasContext, grid, fanRpmSensors, getRoleNames: () => fanRoleNames });
function setPage(name) {
  const requested = name;
  if (name === "connect") name = "overview";
  if (!["overview", "lighting", "cooling"].includes(name)) name = "overview";
  page = name;
  if (typeof scheduleStudioPreview === "function") scheduleStudioPreview();
  $$(".page").forEach((p) => p.classList.toggle("active", p.id === "page-" + name));
  $$("nav button").forEach((b) => b.classList.toggle("active", b.dataset.page === name));
  $("#breadcrumb").textContent = pageInfo[name][0];
  $("#page-title").textContent = pageInfo[name][0];
  if (name === "lighting") {
    activateLightingTool();
  }
  if (name === "cooling") {
    if (state) cooling.render();
    cooling.draw();
    if ($("#cooling-sensors").open) renderSensors();
  }
  if (name === "overview") {
    drawThermal();
    if (requested === "connect") {
      $("#overview-connect").open = true;
      loadNetwork();
      requestAnimationFrame(() => $("#overview-connect").scrollIntoView({ behavior: "smooth", block: "start" }));
    }
  }
  refresh();
}
$$("[data-page]").forEach((b) => b.addEventListener("click", () => setPage(b.dataset.page)));
$(".brand").addEventListener("click", () => setPage("overview"));
function temperature(v) {
  return v == null ? "\u2014" : Math.round(unit === "F" ? v * 9 / 5 + 32 : v);
}
function setMetric(id, value, suffix) {
  $(id).innerHTML = escapeHtml(value) + "<small>" + escapeHtml(suffix) + "</small>";
}
$("#unit").textContent = "\xB0" + unit;
$("#unit").onclick = () => {
  unit = unit === "C" ? "F" : "C";
  localStorage.setItem("lumaflow-unit", unit);
  $("#unit").textContent = "\xB0" + unit;
  if (state) {
    render();
    renderSensors();
    drawThermal();
  }
};
function showPairing() {
  $("#pairing").hidden = false;
  $("#workspace").hidden = true;
}
$("#pair-form").onsubmit = async (e) => {
  e.preventDefault();
  token = $("#pair-token").value.trim();
  try {
    if (!["localhost", "127.0.0.1"].includes(location.hostname)) await httpApi.claim(token);
    await api("state");
    localStorage.setItem("lumaflow-key", token);
    $("#pairing").hidden = true;
    $("#workspace").hidden = false;
    await refresh();
  } catch (err) {
    $("#pair-error").textContent = err.message;
  }
};
function render() {
  $("#side-machine").textContent = state.machine;
  $("#connection").classList.remove("offline");
  $("#connection").innerHTML = "<i></i> PC connected";
  const fresh = state.updated && Date.now() - Date.parse(state.updated) < 6e3;
  $("#notice").hidden = state.isAdmin && fresh;
  $("#notice").textContent = fresh ? state.status : state.status + " \xB7 Readings are unavailable or stale.";
  if (page === "overview") {
    const sensors = fresh ? state.sensors : [];
    const cpu = fresh ? state.temperatures.cpu : null, gpu = fresh ? state.temperatures.gpu : null;
    setMetric("#cpu-value", temperature(cpu), "\xB0" + unit);
    setMetric("#gpu-value", temperature(gpu), "\xB0" + unit);
    $("#cpu-meter").style.width = Math.min(100, cpu || 0) + "%";
    $("#gpu-meter").style.width = Math.min(100, gpu || 0) + "%";
    $("#cpu-caption").textContent = cpu == null ? "Run as administrator to access CPU sensors" : sensors.find((s) => s.hardwareType === "Cpu")?.hardware || "CPU sensor";
    $("#gpu-caption").textContent = gpu == null ? "No GPU temperature exposed" : state.temperatures.gpuHardware || "GPU sensor";
    renderOverviewFans();
    setMetric("#device-count", state.rgb.connected ? state.rgb.devices.length : "\u2014", "connected");
    $("#device-caption").textContent = state.rgb.connected ? "Native USB drivers online" : "Built-in USB driver discovery";
    const u = fresh ? state.utilization || {} : {};
    $("#pulse-rows").innerHTML = [["CPU utilization", u.cpuLoad == null ? "Unavailable" : Math.round(u.cpuLoad) + "%"], ["GPU utilization", u.gpuLoad == null ? "Unavailable" : Math.round(u.gpuLoad) + "%"], ["RAM usage", u.ramUsed == null || u.ramTotal == null ? "Unavailable" : u.ramUsed.toFixed(1) + " / " + u.ramTotal.toFixed(1) + " GB"], ["Disk activity", u.diskLoad == null ? "Unavailable" : Math.round(u.diskLoad) + "%"]].map(([k, v]) => `<div class="pulse-row"><span>${escapeHtml(k)}</span><strong>${escapeHtml(v)}</strong></div>`).join("");
    renderQuickLighting();
    $("#effect-status").textContent = state.lighting.enabled ? state.rgb.capture === "Idle" ? "Output active" : state.rgb.capture : "Output paused";
  }
  $("#effect-status").textContent = state.lighting.enabled ? state.rgb.capture : "Output paused";
  $("#last-updated").textContent = state.updated ? "Updated " + new Date(state.updated).toLocaleTimeString() : state.status;
  $("#footer-status").textContent = fresh ? "LIVE \xB7 1 SEC SENSORS" : "SENSORS UNAVAILABLE";
  const devices = state.rgb.devices;
  const signature = JSON.stringify(devices);
  if (signature !== lastDeviceSignature || !initializedLighting) {
    lastDeviceSignature = signature;
    renderDevices();
  }
  if (!initializedLighting) {
    const l = state.lighting;
    chosenEffect = l.effect;
    $("#light-color").value = l.color;
    $("#brightness").value = l.brightness;
    $("#speed").value = l.speed;
    initializedLighting = true;
    updateEffect();
  }
  if (page === "cooling") cooling.render();
  $("#apply-light").disabled = !state.rgb.connected || !state.rgb.devices.some((d) => d.direct);
  $("#pause-light").disabled = !state.lighting.enabled;
  if (page === "cooling" && $("#cooling-sensors").open) renderSensors();
  if (page === "lighting" && $("#lighting-studio").open && studioCanvasMode === "select") renderLedMap();
}
function renderDevices() {
  const ds = state.rgb.devices;
  $("#overview-devices").innerHTML = ds.length ? ds.map((d) => `<article class="device-card"><div class="device-glyph">\u2727</div><div><h3>${escapeHtml(d.name)}</h3><p>${d.zoneDetails.some((z) => z.countSource === "unknown") ? "LED count not configured" : d.leds + " " + (d.zoneDetails.some((z) => z.countSource === "configured") ? "configured LEDs" : "LEDs")} \xB7 ${escapeHtml(d.vendor || "Native USB device")}</p></div><span class="device-led">\u25CF</span></article>`).join("") : '<div class="empty-state">Waiting for native USB devices. Close other RGB-control applications to allow direct access.</div>';
  $("#lighting-devices").innerHTML = ds.length ? ds.map((d) => `<label class="device-check"><input type="checkbox" value="${d.id}" ${d.direct ? "" : "disabled"} ${d.direct && (state.lighting.devices == null || state.lighting.devices.includes(d.id)) ? "checked" : ""}><div><strong>${escapeHtml(d.name)}</strong><small>${d.zoneDetails.some((z) => z.countSource === "unknown") ? "Configure header counts" : d.leds + " LEDs"} \xB7 ${d.direct ? "Native control available" : "Unsupported controller"}</small></div></label>`).join("") : '<div class="empty-state">Discovering supported USB lighting controllers.</div>';
}
$("#effect-grid").innerHTML = Object.entries(effectInfo).filter(([key]) => key !== "studio").map(([key, info]) => `<button class="effect-card" data-effect="${key}" aria-pressed="false"><span class="effect-art effect-${key}"></span><strong>${info[0]}</strong></button>`).join("");
$$("[data-effect]").forEach((b) => b.onclick = () => {
  chosenEffect = b.dataset.effect;
  updateEffect();
});
function updateEffect() {
  $$("[data-effect]").forEach((b) => {
    b.classList.toggle("active", b.dataset.effect === chosenEffect);
    b.setAttribute("aria-pressed", String(b.dataset.effect === chosenEffect));
  });
  $("#effect-help").textContent = effectInfo[chosenEffect][2];
  $("#brightness-value").textContent = $("#brightness").value + "%";
  $("#speed-value").textContent = $("#speed").value + "%";
  const strip = $("#preview-strip");
  strip.className = "preview-strip effect-" + chosenEffect;
  strip.style.background = chosenEffect === "static" || chosenEffect === "breathing" ? $("#light-color").value : "";
  strip.style.opacity = 0.25 + Number($("#brightness").value) * 75e-4;
  strip.style.animation = chosenEffect === "rainbow" ? `hue ${120 / Number($("#speed").value) + 1}s linear infinite` : "none";
}
["#brightness", "#speed", "#light-color"].forEach((id) => $(id).oninput = updateEffect);
async function applyLighting(value) {
  await api("lighting", value);
  initializedLighting = false;
  quickDirty = false;
  await refresh();
  toast("Lighting applied.");
}
$("#apply-light").onclick = async () => {
  try {
    const devices = $$("#lighting-devices input:checked").map((x) => Number(x.value));
    if (!devices.length) throw Error("Select at least one device.");
    await applyLighting({ effect: chosenEffect, color: $("#light-color").value, brightness: Number($("#brightness").value), speed: Number($("#speed").value), devices, enabled: true });
  } catch (e) {
    toast(e.message);
  }
};
$("#pause-light").onclick = async () => {
  try {
    await api("lighting", { ...state.lighting, enabled: false });
    toast("Lighting output paused. LEDs keep their last color.");
    await refresh();
  } catch (e) {
    toast(e.message);
  }
};
function canvasContext(id) {
  const canvas = $(id), rect = canvas.getBoundingClientRect();
  if (!rect.width) return null;
  const dpr = window.devicePixelRatio || 1;
  const pw = Math.round(rect.width * dpr), ph = Math.round(rect.height * dpr);
  if (canvas.width !== pw || canvas.height !== ph) {
    canvas.width = pw;
    canvas.height = ph;
  }
  const ctx = canvas.getContext("2d");
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.clearRect(0, 0, rect.width, rect.height);
  ctx.lineWidth = 1;
  ctx.setLineDash([]);
  return { ctx, w: rect.width, h: rect.height };
}
function grid(ctx, w, h, max = 100) {
  ctx.font = "9px Segoe UI";
  ctx.strokeStyle = "#302c3a";
  ctx.lineWidth = 1;
  ctx.fillStyle = "#797287";
  for (let y = 0; y <= 4; y++) {
    let py = 12 + y * (h - 30) / 4;
    ctx.beginPath();
    ctx.moveTo(35, py);
    ctx.lineTo(w - 8, py);
    ctx.stroke();
    const v = max - y * max / 4;
    ctx.fillText(String(Math.round(v)), 3, py + 3);
  }
}
function sensorValue(v, type) {
  if (v == null) return "\u2014";
  if (type === "Temperature") return temperature(v) + " \xB0" + unit;
  return Number(v.toFixed(type === "Fan" ? 0 : 1)).toLocaleString() + ({ Load: " %", Control: " %", Fan: " RPM", Power: " W", Voltage: " V", Clock: " MHz", Data: " GB", SmallData: " MB", Throughput: " B/s" }[type] || "");
}
function renderSensors() {
  if (!state) return;
  const search = $("#sensor-search").value.toLowerCase();
  const sensors = state.sensors.filter((s) => (s.name + " " + s.hardware + " " + s.type).toLowerCase().includes(search));
  $("#sensor-count").textContent = sensors.length + " sensors \xB7 minimum and maximum since engine startup";
  $("#sensor-table").innerHTML = sensors.map((s) => `<tr><td>${escapeHtml(s.name)}</td><td>${escapeHtml(s.hardware)}</td><td>${escapeHtml(s.type)}</td><td>${escapeHtml(sensorValue(s.value, s.type))}</td><td>${escapeHtml(sensorValue(s.min, s.type))}</td><td>${escapeHtml(sensorValue(s.max, s.type))}</td></tr>`).join("") || '<tr><td colspan="6">No matching sensors.</td></tr>';
}
$("#sensor-search").oninput = renderSensors;
async function loadNetwork() {
  if (!token) return;
  try {
    const network = await api("network");
    $("#network-info").innerHTML = `<div>Application port <b>${state.port}</b></div><div>PC hostname <b>${escapeHtml(state?.machine || "")}</b></div>`;
    const local = ["localhost", "127.0.0.1"].includes(location.hostname);
    if (!local) {
      $("#qr-code").textContent = "This phone is paired \u2713";
      $("#phone-links").textContent = "Pair additional devices from the PC dashboard.";
      $("#copy-link").hidden = true;
      return;
    }
    if (!network.lanEnabled) {
      $("#qr-code").textContent = "Phone access disabled";
      $("#phone-links").textContent = "Run setup with LAN access enabled to pair a phone.";
      $("#copy-link").hidden = true;
      return;
    }
    const pair = await api("pair");
    phoneLink = pair.hostname;
    renderPairedBrowsers();
    $("#qr-code").innerHTML = "";
    const image = new Image();
    image.alt = "Scan to pair your phone with LumaFlow";
    image.src = "data:image/svg+xml;base64," + btoa(unescape(encodeURIComponent(pair.qr)));
    $("#qr-code").append(image);
    $("#phone-links").innerHTML = [pair.hostname, ...pair.urls].map((u) => `<a href="${escapeHtml(u)}">${escapeHtml(u.split("#")[0])}</a>`).join("");
  } catch (e) {
    $("#qr-code").textContent = "Pairing unavailable";
    toast(e.message);
  }
}
$("#copy-link").onclick = async () => {
  try {
    if (navigator.clipboard) await navigator.clipboard.writeText(phoneLink);
    else {
      const t = document.createElement("textarea");
      t.value = phoneLink;
      document.body.append(t);
      t.select();
      document.execCommand("copy");
      t.remove();
    }
    toast("Pairing link copied.");
  } catch {
    toast("Open the displayed phone link and copy it from the address bar.");
  }
};
let refreshing = false;
async function refresh() {
  if (!token || refreshing || document.hidden) return;
  refreshing = true;
  try {
    const expanded = page === "cooling" && $("#cooling-sensors").open;
    state = await api("state?view=" + page + "&sensors=" + expanded);
    if (page === "overview") {
      const last = historyData.at(-1)?.time;
      const rows = await api("history" + (last ? "?since=" + encodeURIComponent(last) : ""));
      historyData = mergeHistory(historyData, rows);
    }
    render();
    if (page === "overview") drawThermal();
  } catch (e) {
    console.error("Dashboard refresh failed", e.message);
    $("#connection").classList.add("offline");
    $("#connection").innerHTML = "<i></i> Reconnecting";
    $("#notice").hidden = false;
    $("#notice").textContent = "PC connection lost. Displayed readings are stale. Reconnecting automatically\u2026";
  } finally {
    refreshing = false;
  }
}
document.addEventListener("visibilitychange", () => {
  clearInterval(dashboardTimer);
  if (!document.hidden) { refresh(); dashboardTimer = setInterval(refresh, 2e3); }
});
window.addEventListener("resize", () => {
  drawThermal();
  cooling.draw();
});
async function startDashboard() {
  const hash = new URLSearchParams(location.hash.slice(1));
  if (hash.has("token")) {
    try {
      await httpApi.claim(hash.get("token"));
    } catch (error) {
      toast(error.message);
      showPairing();
      return;
    } finally {
      window.history.replaceState(null, "", location.pathname);
    }
  }
  if (["localhost", "127.0.0.1"].includes(location.hostname)) {
    try {
      const r = await fetch("/api/bootstrap", { signal: AbortSignal.timeout(5e3) });
      if (r.ok) {
        token = (await r.json()).token;
        localStorage.setItem("lumaflow-key", token);
      }
    } catch {
    }
  }
  if (token) await refresh();
  else showPairing();
  if (!document.hidden) dashboardTimer = setInterval(refresh, 2e3);
}
startDashboard();
let quickDirty = false;
$("#quick-effect").innerHTML = Object.entries(effectInfo).map(([key, info]) => `<option value="${key}">${key === "studio" ? "Saved mapped scene" : info[0]}</option>`).join("");
function renderQuickLighting() {
  const l = state.lighting;
  $("#lighting-badge").textContent = l.enabled ? "Output active" : "Output paused";
  if (!quickDirty) {
    $("#quick-effect").value = l.effect;
    $("#quick-color").value = l.color;
    $("#quick-brightness").value = l.brightness;
    $("#quick-brightness-value").textContent = l.brightness + "%";
  }
  $("#quick-pause").disabled = !l.enabled;
  $("#quick-apply").disabled = !state.rgb.connected || !state.rgb.devices.some((d) => d.direct && d.leds > 0);
}
for (const id of ["quick-effect", "quick-color", "quick-brightness"]) $("#" + id).oninput = () => {
  quickDirty = true;
  $("#quick-brightness-value").textContent = $("#quick-brightness").value + "%";
};
$("#quick-apply").onclick = async () => {
  const button = $("#quick-apply");
  button.disabled = true;
  try {
    await applyLighting({ ...state.lighting, effect: $("#quick-effect").value, color: $("#quick-color").value, brightness: Number($("#quick-brightness").value), enabled: true });
  } catch (e) {
    toast(e.message);
  } finally {
    if (state) renderQuickLighting();
  }
};
$("#quick-pause").onclick = () => $("#pause-light").click();
async function renderPairedBrowsers() {
  try {
    const devices = await api("paired-devices");
    $("#paired-browsers").innerHTML = devices.length ? devices.map((d) => `<div class="paired-browser"><span>${escapeHtml(d.name)}</span><button class="secondary" data-revoke="${escapeHtml(d.id)}">Revoke</button></div>`).join("") : "No paired phone browsers.";
  } catch {
  }
}
$("#paired-browsers").addEventListener("click", async (event) => {
  const id = event.target.dataset.revoke;
  if (!id) return;
  try {
    await api("paired-devices/" + encodeURIComponent(id), void 0, "DELETE");
    await renderPairedBrowsers();
    toast("Browser access revoked.");
  } catch (error) {
    toast(error.message);
  }
});
