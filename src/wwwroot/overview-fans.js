let overviewFanSignature = "", overviewFanId = "", quickFanBusy = false;
const quickFanDrafts = /* @__PURE__ */ new Map();
const fanRoleNames = { cpu: "CPU fans", case: "Case fans", gpu: "GPU fans", unknown: "Unassigned fans", pump: "Pumps" };
function fanRpmSensors(f) {
  const prefix = f.id.slice(0, f.id.lastIndexOf("/control/")) + "/fan/";
  return state.sensors.filter((s) => s.type === "Fan" && s.id.startsWith(prefix));
}
function quickFanDraft(f) {
  if (!quickFanDrafts.has(f.id)) quickFanDrafts.set(f.id, { target: f.rule?.targetRpm ?? Math.max(200, Math.min(6e3, Math.round((f.rpm || 1e3) / 50) * 50)), sensor: f.rpmSensor || "", mode: f.rule?.mode === "curve" ? "curve" : f.rule ? "rpm" : "auto", dirty: false });
  return quickFanDrafts.get(f.id);
}
function visibleOverviewFans() {
  return state.fans.filter((f) => f.connected ?? (f.rpm > 0 || fanRpmSensors(f).some((s) => s.max > 0) || f.id.startsWith("/gpu")));
}
function renderOverviewFans() {
  const host = $("#overview-fans"), fans = visibleOverviewFans(), fresh = state.updated && Date.now() - Date.parse(state.updated) < 6e3;
  if (!fans.some((f2) => f2.id === overviewFanId)) overviewFanId = fans.find((f2) => f2.role === "cpu")?.id || fans[0]?.id || "";
  const f = fans.find((f2) => f2.id === overviewFanId), signature = JSON.stringify([overviewFanId, fans.map((f2) => [f2.id, f2.name, f2.role])]);
  if (signature !== overviewFanSignature) {
    overviewFanSignature = signature;
    if (!f) {
      host.innerHTML = '<article class="panel compact-fan"><h3>Fans</h3><p class="muted">No connected fans with RPM feedback detected.</p></article>';
      return;
    }
    const role = f.role || "unknown";
    host.innerHTML = `<article class="panel compact-fan"><div class="fan-picker"><label for="overview-fan-select">Fan</label><select id="overview-fan-select">${Object.entries(fanRoleNames).map(([key, name]) => {
      const group = fans.filter((f2) => (f2.role || "unknown") === key);
      return group.length ? `<optgroup label="${name}">${group.map((f2) => `<option value="${escapeHtml(f2.id)}">${escapeHtml(f2.name)} \xB7 ${escapeHtml(f2.hardware)}</option>`).join("")}</optgroup>` : "";
    }).join("")}</select><span class="pill">${fans.length} detected</span></div><div class="fan-summary"><div><strong id="overview-fan-role"></strong><p class="fan-duty" id="overview-fan-state"></p></div><div class="fan-rpm"><strong id="overview-fan-rpm">\u2014</strong><span>RPM</span></div></div><div class="fan-quick-controls"><select id="quick-fan-mode" aria-label="Selected fan control mode"><option value="rpm">Manual RPM</option><option value="curve">Automatic curve</option><option value="auto">Firmware</option></select><label>RPM target <output id="quick-fan-target-output"></output><input id="quick-fan-target" type="range" min="200" max="6000" step="50" aria-label="Selected fan target RPM"></label><button class="primary" id="quick-fan-apply">Apply</button></div><p id="quick-fan-help" class="fine-print"></p><details class="fan-identity"><summary>Fan type</summary><div class="fan-role-editor"><label for="overview-fan-role-select">Role</label><select id="overview-fan-role-select">${Object.entries(fanRoleNames).map(([key, name]) => `<option value="${key}">${name}</option>`).join("")}</select><button class="secondary" id="overview-fan-role-save">Save type</button></div><p class="fine-print">Label generic headers once. CPU and case fan labels are shared with your phone.</p></details></article>`;
    $("#overview-fan-select").value = f.id;
    $("#overview-fan-role-select").value = role;
  }
  if (!f) return;
  const draft = quickFanDraft(f), input = $("#quick-fan-target");
  if (!draft.dirty) {
    draft.mode = f.rule?.mode === "curve" ? "curve" : f.rule ? "rpm" : "auto";
    if (f.rule?.mode === "rpm") {
      draft.target = f.rule.targetRpm;
      draft.sensor = f.rule.rpmSensor || f.rpmSensor;
    }
  }
  $("#quick-fan-mode").value = draft.mode;
  input.min = f.role === "cpu" ? 200 : 0;
  if (document.activeElement !== input) input.value = draft.target;
  $("#quick-fan-target-output").textContent = draft.target + " RPM";
  $("#overview-fan-rpm").textContent = !fresh || f.rpm == null ? "\u2014" : Math.round(f.rpm).toLocaleString();
  $("#overview-fan-role").textContent = { cpu: "CPU fan", case: "Case fan", gpu: "GPU fan", pump: "Pump", unknown: "Unassigned fan" }[f.role || "unknown"];
  $("#overview-fan-state").textContent = (f.rule?.mode === "rpm" ? "RPM target" : f.rule?.mode === "curve" ? "Curve" : f.rule?.mode === "manual" ? "Fixed output" : "Firmware") + (f.value == null ? "" : " \xB7 " + Math.round(f.value) + "% output");
  const confirmed = f.feedbackConfirmed === true;
  const feedback = state.sensors.find((s) => s.id === draft.sensor && s.type === "Fan"), ready = confirmed && fresh && feedback?.value != null && Number.isFinite(feedback.value) && feedback.value >= 0 && state.isAdmin && !["pump", "unknown"].includes(f.role) && !/pump/i.test(f.name);
  const canApply = fresh && state.isAdmin && f.role !== "pump" && !/pump/i.test(f.name) && (draft.mode !== "rpm" || ready);
  input.disabled = draft.mode !== "rpm" || !ready || quickFanBusy;
  $("#quick-fan-apply").disabled = !canApply || quickFanBusy;
  $("#quick-fan-mode").disabled = quickFanBusy;
  $("#overview-fan-select").disabled = quickFanBusy;
  $("#overview-fan-role-save").disabled = quickFanBusy;
  const floor = Math.max(f.minimum, f.rule?.minimum ?? state.presets[f.id]?.minimum ?? f.minimum);
  const limit = f.rule?.mode === "rpm" && f.value <= floor + 1 && f.rpm > f.rule.targetRpm * 1.05 ? " Minimum output reached." : f.rule?.mode === "rpm" && f.value >= f.maximum - 1 && f.rpm < f.rule.targetRpm * 0.95 ? " Maximum output reached." : "";
  $("#quick-fan-help").textContent = f.role === "unknown" ? "Set Fan type before enabling control." : f.role === "pump" ? "Pump control stays with firmware." : draft.mode === "rpm" && !confirmed ? "Confirm this header\u2019s RPM sensor in Cooling." : draft.mode === "curve" ? "Uses this fan\u2019s saved curve, or Balanced. Press Apply to enable." : draft.mode === "auto" ? "Firmware controls this fan. Press Apply to restore." : !fresh ? "Readings unavailable; quick control disabled." : f.rule?.mode === "rpm" && f.rule.targetRpm === 0 ? "Fan stop requested." : !(f.rpm > 0) ? "Stopped or no RPM signal. Positive RPM targets restart the fan." : !ready ? "No usable RPM feedback; check Cooling." : "Minimum " + floor + "% output; " + (f.role === "cpu" ? "CPU fan cannot be stopped." : "zero RPM stops this fan.") + limit;
}
$("#overview-fans").addEventListener("change", (event) => {
  if (event.target.id === "overview-fan-select") {
    overviewFanId = event.target.value;
    overviewFanSignature = "";
    renderOverviewFans();
  } else if (event.target.id === "quick-fan-mode") {
    const f = state.fans.find((f2) => f2.id === overviewFanId);
    if (!f) return;
    const draft = quickFanDraft(f);
    draft.mode = event.target.value;
    draft.dirty = true;
    renderOverviewFans();
  }
});
$("#overview-fans").addEventListener("input", (event) => {
  if (event.target.id !== "quick-fan-target") return;
  const f = state.fans.find((f2) => f2.id === overviewFanId);
  if (!f) return;
  const draft = quickFanDraft(f);
  draft.target = Number(event.target.value);
  if (draft.target > 0 && draft.target < 200) draft.target = 200;
  draft.dirty = true;
  $("#quick-fan-target-output").textContent = draft.target + " RPM";
});
$("#overview-fans").addEventListener("click", async (event) => {
  const button = event.target.closest("#quick-fan-apply,#overview-fan-role-save");
  if (!button || quickFanBusy) return;
  const f = state.fans.find((f2) => f2.id === overviewFanId);
  if (!f) return;
  const draft = quickFanDraft(f), saved = f.rule || state.presets[f.id];
  try {
    quickFanBusy = true;
    button.disabled = true;
    if (button.id === "overview-fan-role-save") {
      await api("fan/role", { id: f.id, role: $("#overview-fan-role-select").value });
      overviewFanSignature = "";
      await refresh();
      toast("Fan type saved.");
    } else {
      await api("fan", { id: f.id, rule: { mode: draft.mode, source: saved?.source || "max", speed: Math.max(f.minimum, Math.min(100, saved?.speed ?? 60)), points: saved?.points || presets.balanced.map(([temperature, speed]) => ({ temperature, speed })), minimum: draft.mode === "rpm" && draft.target === 0 ? f.minimum : Math.max(f.minimum, saved?.minimum ?? f.minimum), critical: saved?.critical || 85, targetRpm: draft.target, rpmSensor: draft.sensor || null } });
      draft.dirty = false;
      await refresh();
      toast(draft.mode === "auto" ? "Firmware control restored." : draft.mode === "curve" ? "Automatic curve applied." : "Manual RPM locked.");
    }
  } catch (error) {
    toast(error.message);
  } finally {
    quickFanBusy = false;
    renderOverviewFans();
  }
});
