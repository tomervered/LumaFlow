let chartPreferences = { hidden: {}, vrm: "auto" };
try {
  const saved = JSON.parse(localStorage.getItem("lumaflow-temperature-charts"));
  if (saved && typeof saved === "object") chartPreferences = { hidden: saved.hidden && typeof saved.hidden === "object" ? saved.hidden : {}, vrm: typeof saved.vrm === "string" ? saved.vrm : "auto" };
} catch {
}
const mainTemperatures = [{ key: "cpu", label: "CPU", color: "#af9cf8", defaultOn: true }, { key: "gpu", label: "GPU", color: "#66d9c5", defaultOn: true }, { key: "vram", label: "VRAM", color: "#e9b768", defaultOn: false }, { key: "hotspot", label: "GPU hotspot", color: "#e77ca0", defaultOn: false }];
const componentColors = ["#6daee8", "#e9b768", "#85c87c", "#db91de", "#e48267", "#72c9c2", "#b7a467", "#b597ee"];
const chartLegendSignatures = /* @__PURE__ */ new Map();
let vrmOptionsSignature = "";
function chartEnabled(channel) {
  return Object.hasOwn(chartPreferences.hidden, channel.key) ? !chartPreferences.hidden[channel.key] : channel.defaultOn !== false;
}
function chartValue(row, channel) {
  return channel.sensor ? row.components?.[channel.key] : row[channel.key];
}
function saveChartPreferences() {
  try {
    localStorage.setItem("lumaflow-temperature-charts", JSON.stringify(chartPreferences));
  } catch {
  }
}
function componentChannels() {
  chartPreferences.vrm = state?.vrmSensor || "auto";
  const sensors = state?.chartSensors || [], mapped = sensors.find((s) => s.id === chartPreferences.vrm);
  const channels = sensors.filter((s) => ["ram", "ssd"].includes(s.group) || s.group === "vrm" && chartPreferences.vrm === "auto").map((s) => ({ key: s.id, label: (s.group === "ram" ? "RAM" : s.group === "ssd" ? "Drive" : "VRM") + " \xB7 " + s.label, title: s.hardware, sensor: true }));
  if (mapped && ["board", "vrm"].includes(mapped.group)) channels.push({ key: mapped.id, label: "VRM \xB7 " + mapped.label, title: mapped.hardware, sensor: true });
  return channels.map((s, i) => ({ ...s, color: componentColors[i % componentColors.length] }));
}
function renderChartLegend(id, channels) {
  const host = $(id);
  if (!host) return;
  const signature = JSON.stringify(channels.map((c) => [c.key, c.label, c.title, historyData.some((r) => chartValue(r, c) != null)]));
  if (chartLegendSignatures.get(id) !== signature) {
    chartLegendSignatures.set(id, signature);
    host.innerHTML = channels.map((c) => {
      const available = historyData.some((r) => chartValue(r, c) != null);
      return `<label class="temperature-toggle" title="${escapeHtml(c.title || c.label)}${available ? "" : " \xB7 Not exposed"}"><input type="checkbox" data-temperature-key="${escapeHtml(c.key)}" ${chartEnabled(c) ? "checked" : ""} ${available ? "" : "disabled"}><i style="background:${c.color}"></i><span>${escapeHtml(c.label)}</span><output></output></label>`;
    }).join("");
  }
  const last = historyData.at(-1), fresh = last && Date.now() - Date.parse(last.time) < 6e3;
  [...host.querySelectorAll("output")].forEach((output, i) => {
    const value = fresh ? chartValue(last, channels[i]) : null;
    output.textContent = value == null ? "\u2014" : temperature(value) + "\xB0" + unit;
  });
}
function renderVrmMapping() {
  const choices = (state?.chartSensors || []).filter((s) => ["board", "vrm"].includes(s.group)), select = $("#vrm-chart-sensor");
  const signature = JSON.stringify(choices.map((s) => [s.id, s.label, s.hardware]));
  if (signature !== vrmOptionsSignature) {
    vrmOptionsSignature = signature;
    select.innerHTML = '<option value="auto">Automatic (named VRM sensors)</option>' + choices.map((s) => `<option value="${escapeHtml(s.id)}">${escapeHtml(s.hardware)} \xB7 ${escapeHtml(s.label)}</option>`).join("");
    if (chartPreferences.vrm !== "auto" && !choices.some((s) => s.id === chartPreferences.vrm)) select.innerHTML += `<option value="${escapeHtml(chartPreferences.vrm)}">Saved sensor unavailable</option>`;
  }
  select.value = chartPreferences.vrm;
  $("#vrm-chart-status").hidden = choices.some((s) => s.id === chartPreferences.vrm) || chartPreferences.vrm === "auto" && choices.some((s) => s.group === "vrm");
}
function drawTemperatureChart(canvasId, channels) {
  const c = canvasContext(canvasId);
  if (!c) return;
  const { ctx, w, h } = c, enabled = channels.filter(chartEnabled), maxC = 150, ceiling = unit === "F" ? 302 : maxC;
  const floor = unit === "F" ? 32 : 0, range = ceiling - floor;
  ctx.font = "9px Segoe UI";
  ctx.strokeStyle = "#79778755";
  ctx.fillStyle = document.documentElement.dataset.theme === "classic" ? "#404040" : "#9695a8";
  for (let y = 0; y <= 4; y++) {
    const py = 12 + y * (h - 30) / 4;
    ctx.beginPath();
    ctx.moveTo(35, py);
    ctx.lineTo(w - 8, py);
    ctx.stroke();
    ctx.fillText(Math.round(ceiling - y * range / 4) + "", 3, py + 3);
  }
  const end = Date.now(), start = end - 6e5;
  let hasReadings = false;
  for (const channel of enabled) {
    ctx.beginPath();
    ctx.strokeStyle = channel.color;
    ctx.lineWidth = 2;
    let pen = false, previousTime = 0;
    for (const row of historyData) {
      const t = Date.parse(row.time);
      if (t < start) continue;
      const value = chartValue(row, channel);
      if (value == null || t - previousTime > 5e3) pen = false;
      previousTime = t;
      if (value == null) continue;
      hasReadings = true;
      const v = unit === "F" ? value * 9 / 5 + 32 : value, x = 35 + (t - start) / 6e5 * (w - 43), y = 12 + (1 - (v - floor) / range) * (h - 30);
      if (pen) ctx.lineTo(x, y);
      else ctx.moveTo(x, y);
      pen = true;
    }
    ctx.stroke();
  }
  if (!hasReadings) {
    ctx.font = "12px Segoe UI";
    ctx.fillText(!enabled.length ? "Select sensors above" : "Waiting for readings\u2026", Math.max(40, w / 2 - 75), h / 2);
  }
}
function drawThermal() {
  if (page !== "overview" || !state) return;
  const components = componentChannels();
  renderChartLegend("#main-temperature-toggles", mainTemperatures);
  renderChartLegend("#component-temperature-toggles", components);
  renderVrmMapping();
  drawTemperatureChart("#thermal-chart", mainTemperatures);
  drawTemperatureChart("#component-thermal-chart", components);
}
for (const id of ["#main-temperature-toggles", "#component-temperature-toggles"]) $(id).addEventListener("change", (event) => {
  if (!event.target.matches("input[data-temperature-key]")) return;
  chartPreferences.hidden[event.target.dataset.temperatureKey] = !event.target.checked;
  saveChartPreferences();
  drawThermal();
});
$("#vrm-chart-sensor").addEventListener("change", async (event) => {
  try {
    await api("sensors/vrm", { id: event.target.value === "auto" ? null : event.target.value });
    await refresh();
    drawThermal();
  } catch (error) {
    toast(error.message);
  }
});
