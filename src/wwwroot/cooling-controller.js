const fanPresets = { quiet: [[30, 35], [45, 40], [60, 55], [75, 80], [85, 100]], balanced: [[30, 40], [45, 45], [60, 65], [75, 85], [85, 100]], performance: [[30, 50], [45, 60], [60, 75], [75, 95], [85, 100]] };
function createCoolingController({ getState, $, $$, escapeHtml, api, toast, refresh, canvasContext, grid, fanRpmSensors, getRoleNames }) {
  let state = getState(), selectedFan = null;
  let coolingFanSignature = "";
  function renderFans() {
    const fans = state.fans.filter((f2) => $("#fan-show-headers").checked || f2.connected !== false), select = $("#cooling-fan-select");
    if (selectedFan && !fans.some((f2) => f2.id === selectedFan)) {
      selectedFan = null;
      $("#fan-title").textContent = "Select a fan control";
      $("#fan-mode-badge").textContent = "Firmware";
    }
    const signature = JSON.stringify(fans.map((f2) => [f2.id, f2.name, f2.hardware, f2.role]));
    if (signature !== coolingFanSignature) {
      coolingFanSignature = signature;
      select.innerHTML = '<option value="">' + (fans.length ? "Select a fan" : "No fan controls detected") + "</option>" + Object.entries(getRoleNames()).map(([role, label]) => {
        const group = fans.filter((f2) => (f2.role || "unknown") === role);
        return group.length ? '<optgroup label="' + label + '">' + group.map((f2) => '<option value="' + escapeHtml(f2.id) + '">' + escapeHtml(f2.name) + " \xB7 " + escapeHtml(f2.hardware) + "</option>").join("") + "</optgroup>" : "";
      }).join("");
    }
    select.value = selectedFan || "";
    select.disabled = !fans.length;
    const f = state.fans.find((f2) => f2.id === selectedFan);
    $("#apply-fan").disabled = !f || !state.isAdmin || ["unknown", "pump"].includes(f.role) || $("#fan-mode").value === "rpm" && !f.feedbackConfirmed;
    $("#confirm-fan-feedback").disabled = !f || !$("#fan-rpm-sensor").value;
  }
  $("#cooling-fan-select").onchange = (event) => {
    if (event.target.value) selectFan(event.target.value);
    else {
      selectedFan = null;
      $("#fan-title").textContent = "Select a fan control";
      renderFans();
    }
  };
  $("#fan-show-headers").onchange = renderFans;
  $("#confirm-fan-feedback").onclick = async () => {
    try {
      if (!selectedFan) throw Error("Select a fan first.");
      await api("fan/feedback", { id: selectedFan, sensor: $("#fan-rpm-sensor").value });
      await refresh();
      selectFan(selectedFan);
      toast("RPM sensor confirmed.");
    } catch (error) {
      toast(error.message);
    }
  };
  const presets = fanPresets;
  function points() {
    return $$("#curve-points>div").map((d) => ({ temperature: Number(d.querySelector(".point-temp").value), speed: Number(d.querySelector(".point-speed").value) }));
  }
  function setPoints(ps) {
    $("#curve-points").innerHTML = ps.map((p, i) => `<div><label>Point ${i + 1} \xB7 \xB0C<input class="point-temp" type="number" min="0" max="110" value="${p.temperature}" aria-label="Point ${i + 1} temperature"></label><label>Output %<input class="point-speed" type="number" min="0" max="100" value="${p.speed}" aria-label="Point ${i + 1} output"></label></div>`).join("");
    $$("#curve-points input").forEach((i) => i.oninput = drawCurve);
    drawCurve();
  }
  function renderFanSources(source) {
    const select = $("#fan-source"), ts = (state.temperatureSources || state.sensors).filter((s) => s.type === "Temperature" && s.value != null && !/limit|resolution|warning|critical|threshold/i.test(s.name)), signature = JSON.stringify(ts.map((s) => [s.id, s.hardware, s.name]));
    if (select.dataset.signature !== signature) {
      select.dataset.signature = signature;
      select.innerHTML = '<option value="max">Hottest CPU / GPU sensor</option><option value="cpu">Hottest CPU sensor</option><option value="gpu">Hottest GPU sensor</option>' + ts.map((s) => `<option value="${escapeHtml(s.id)}">${escapeHtml(s.hardware + " \xB7 " + s.name)}</option>`).join("");
    }
    if (source && !Array.from(select.options).some((o) => o.value === source)) {
      const option = document.createElement("option");
      option.value = source;
      option.textContent = "Unavailable source \xB7 " + source;
      select.add(option);
    }
    if (select.value !== source) select.value = source;
  }
  function selectFan(id) {
    selectedFan = id;
    const f = state.fans.find((f2) => f2.id === id);
    if (!f) return;
    const r = f.rule || state.presets[id];
    $("#fan-title").textContent = f.name + " \xB7 " + f.hardware;
    $("#fan-mode-badge").textContent = f.rule?.mode || "Firmware";
    $("#fan-mode").value = r?.mode === "auto" ? "curve" : r?.mode || "curve";
    renderFanSources(r?.source || "max");
    $("#fan-min").min = f.minimum;
    $("#fan-min").value = Math.max(f.minimum, r?.minimum ?? f.minimum);
    $("#fan-speed").min = f.minimum;
    $("#fan-target-rpm").min = f.role === "cpu" ? 200 : 0;
    $("#fan-critical").value = r?.critical || 85;
    $("#fan-speed").value = r?.speed ?? 60;
    $("#fan-target-rpm").value = r?.targetRpm ?? 1e3;
    $("#fan-rpm-sensor").innerHTML = fanRpmSensors(f).map((s) => `<option value="${escapeHtml(s.id)}">${escapeHtml(s.name)}</option>`).join("");
    $("#fan-rpm-sensor").value = r?.rpmSensor || f.rpmSensor || "";
    setFanModeVisibility();
    setPoints(r?.points || presets.balanced.map(([temperature2, speed]) => ({ temperature: temperature2, speed })));
    renderFans();
  }
  $$("[data-preset]").forEach((b) => b.onclick = () => {
    $$("[data-preset]").forEach((x) => x.classList.toggle("selected", x === b));
    setPoints(presets[b.dataset.preset].map(([temperature2, speed]) => ({ temperature: temperature2, speed })));
  });
  setPoints(presets.balanced.map(([temperature2, speed]) => ({ temperature: temperature2, speed })));
  function setFanModeVisibility() {
    const rpm = $("#fan-mode").value === "rpm";
    $("#fan-rpm-fields").hidden = !rpm;
    $("#curve-chart").hidden = rpm;
    $("#curve-points").hidden = rpm;
    $(".preset-row").hidden = rpm;
    if (state) renderFans();
  }
  ["#fan-min", "#fan-critical", "#fan-speed", "#fan-mode"].forEach((id) => $(id).oninput = () => {
    setFanModeVisibility();
    drawCurve();
  });
  $("#apply-fan").onclick = async () => {
    try {
      if (!selectedFan) throw Error("Select a fan first.");
      await api("fan", { id: selectedFan, rule: { mode: $("#fan-mode").value, source: $("#fan-source").value, speed: Number($("#fan-speed").value), points: points(), minimum: Number($("#fan-min").value), critical: Number($("#fan-critical").value), targetRpm: Number($("#fan-target-rpm").value), rpmSensor: $("#fan-rpm-sensor").value || null } });
      toast("Fan control updated.");
      await refresh();
      selectFan(selectedFan);
    } catch (e) {
      toast(e.message);
    }
  };
  $("#release-all").onclick = async () => {
    try {
      await api("release", {});
      await refresh();
      toast(state.fans.some((f) => f.rule) ? "A fan could not be released. Check sensor status." : "All managed fans restored to firmware control.");
    } catch (e) {
      toast(e.message);
    }
  };
  function drawCurve() {
    const c = canvasContext("#curve-chart");
    if (!c) return;
    const { ctx, w, h } = c;
    grid(ctx, w, h);
    const ps = points(), minimum = Number($("#fan-min").value), fixed = Number($("#fan-speed").value), mode = $("#fan-mode").value;
    ctx.lineWidth = 2;
    ctx.strokeStyle = "#b09af2";
    ctx.fillStyle = "#b09af2";
    ctx.beginPath();
    ps.forEach((p, i) => {
      const x = 35 + p.temperature / 110 * (w - 43), y = 12 + (1 - (mode === "manual" ? fixed : Math.max(minimum, p.speed)) / 100) * (h - 30);
      i ? ctx.lineTo(x, y) : ctx.moveTo(x, y);
    });
    ctx.stroke();
    ps.forEach((p) => {
      const x = 35 + p.temperature / 110 * (w - 43), y = 12 + (1 - (mode === "manual" ? fixed : Math.max(minimum, p.speed)) / 100) * (h - 30);
      ctx.beginPath();
      ctx.arc(x, y, 4, 0, Math.PI * 2);
      ctx.fill();
    });
    ctx.strokeStyle = "#c7898080";
    ctx.setLineDash([4, 5]);
    const cx = 35 + Number($("#fan-critical").value) / 110 * (w - 43);
    ctx.beginPath();
    ctx.moveTo(cx, 12);
    ctx.lineTo(cx, h - 18);
    ctx.stroke();
    ctx.setLineDash([]);
  }
  return {
    render() {
      state = getState();
      if (!state) return;
      renderFans();
      if (selectedFan) renderFanSources($("#fan-source").value);
    },
    draw: drawCurve
  };
}
export {
  createCoolingController,
  fanPresets
};
