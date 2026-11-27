let ledDeviceKey = null, selectedLeds = /* @__PURE__ */ new Set(), ledMapSignature = "";
const ledDevice = () => state?.rgb.devices.find((d) => d.key === ledDeviceKey);
function renderLedMap() {
  if (!state) return;
  const devices = state.rgb.devices;
  if (!devices.some((d2) => d2.key === ledDeviceKey)) {
    ledDeviceKey = devices[0]?.key || null;
    selectedLeds.clear();
    ledMapSignature = "";
  }
  const d = ledDevice();
  const deviceSignature = JSON.stringify(devices.map((v) => [v.key, v.name, v.leds]));
  if ($("#led-device-buttons").dataset.signature !== deviceSignature) {
    $("#led-device-buttons").dataset.signature = deviceSignature;
    $("#led-device-buttons").innerHTML = devices.map((v) => `<button class="led-device-button" data-led-device="${escapeHtml(v.key)}">${escapeHtml(v.name)}<small>${v.leds} LEDs</small></button>`).join("");
    $$("#led-device-buttons button").forEach((b) => b.onclick = () => {
      ledDeviceKey = b.dataset.ledDevice;
      selectedLeds.clear();
      ledMapSignature = "";
      renderLedMap();
      drawStudio();
    });
  }
  $$("#led-device-buttons button").forEach((b) => b.classList.toggle("active", b.dataset.ledDevice === ledDeviceKey));
  const signature = JSON.stringify(d && [d.key, d.zoneDetails]);
  if (signature !== ledMapSignature) {
    ledMapSignature = signature;
    selectedLeds.clear();
    $("#studio-led-zone").innerHTML = d ? d.zoneDetails.map((z) => `<option value="${z.index}">${escapeHtml(z.name)} \xB7 ${z.count} LEDs</option>`).join("") : "";
    $("#studio-led-number").max = d?.leds || 1;
    $("#studio-led-number").value = 1;
  }
  $("#led-device-title").textContent = d?.name || "No RGB device connected";
  $("#led-count-label").textContent = d ? d.leds + " LEDs" : "";
  const active = !!(state.lighting.enabled && d && (state.lighting.devices == null || state.lighting.devices.includes(d.id)));
  $("#led-output-badge").textContent = active ? "Output active" : d && state.rgb.frames?.[d.key] ? "Last sent \xB7 paused" : "Output paused";
  $("#led-output-title").textContent = active ? "Individual colors are available" : "Start lighting to control your LEDs";
  $("#led-output-help").textContent = active ? "Saved colors overlay the running scene when Keep individual LED colors is enabled." : "Start the current scene, or apply a scene below. Header counts can be edited while output is paused.";
  $("#start-led-output").hidden = active;
  $("#start-led-output").disabled = !d || !d.leds;
  $("#studio-led-pick").disabled = !d || !d.leds;
  $("#studio-led-zone-pick").disabled = !d || !d.leds;
  updateLedSelection();
}
function updateLedSelection() {
  const d = ledDevice(), n = selectedLeds.size, active = !!(d && state?.lighting.enabled && (state.lighting.devices == null || state.lighting.devices.includes(d.id)));
  $("#led-selection-title").textContent = n === 0 ? "Select LEDs on the canvas" : n === 1 ? "One LED selected" : n + " LEDs selected";
  if (n === 1 && d) {
    const index = [...selectedLeds][0], z = d.zoneDetails.find((z2) => index >= z2.offset && index < z2.offset + z2.count);
    $("#led-selection-detail").textContent = (z?.name || d.name) + " \xB7 LED " + (z ? index - z.offset + 1 : index + 1);
    $("#studio-led-number").value = index + 1;
  } else $("#led-selection-detail").textContent = n ? "Color these LEDs together or return them to the effect." : "Tap lights above, or choose a number or zone.";
  $("#set-led-color").disabled = !n || !active;
  $("#clear-led-color").disabled = !n;
  $("#identify-led").disabled = n !== 1 || !active;
  $("#led-select-all").disabled = !d || !d.leds;
}
function selectCanvasLed(key, index) {
  if (ledDeviceKey !== key) {
    ledDeviceKey = key;
    selectedLeds.clear();
    ledMapSignature = "";
    renderLedMap();
  }
  selectedLeds.has(index) ? selectedLeds.delete(index) : selectedLeds.add(index);
  updateLedSelection();
  drawStudio();
}
$("#led-select-all").onclick = () => {
  const d = ledDevice();
  if (d) for (let i = 0; i < d.leds; i++) selectedLeds.add(i);
  updateLedSelection();
  drawStudio();
};
$("#led-clear-selection").onclick = () => {
  selectedLeds.clear();
  updateLedSelection();
  drawStudio();
};
$("#studio-led-pick").onclick = () => {
  const d = ledDevice(), index = Number($("#studio-led-number").value) - 1;
  if (!d || !Number.isInteger(index) || index < 0 || index >= d.leds) return toast("Choose a valid LED number.");
  selectedLeds.add(index);
  updateLedSelection();
  drawStudio();
};
$("#studio-led-zone-pick").onclick = () => {
  const d = ledDevice(), z = d?.zoneDetails.find((z2) => z2.index === Number($("#studio-led-zone").value));
  if (z) for (let i = 0; i < z.count; i++) selectedLeds.add(z.offset + i);
  updateLedSelection();
  drawStudio();
};
$("#led-swatches").innerHTML = ["#a99aff", "#ff4d78", "#ffab52", "#ffe68a", "#66d9c5", "#59b9ff", "#ffffff", "#000000"].map((color) => `<button style="background:${color}" data-led-color="${color}" aria-label="Choose ${color}"></button>`).join("");
$$("[data-led-color]").forEach((b) => b.onclick = () => $("#individual-color").value = b.dataset.ledColor);
$("#set-led-color").onclick = async () => {
  try {
    await api("rgb/leds", { deviceId: ledDevice().id, leds: [...selectedLeds], color: $("#individual-color").value });
    toast("Individual LED colors applied.");
    await refresh();
    drawStudio();
  } catch (e) {
    toast(e.message);
  }
};
$("#clear-led-color").onclick = async () => {
  try {
    await api("rgb/leds", { deviceId: ledDevice().id, leds: [...selectedLeds], color: null });
    toast("Selected LEDs returned to the effect.");
    await refresh();
    drawStudio();
  } catch (e) {
    toast(e.message);
  }
};
$("#identify-led").onclick = async () => {
  try {
    await api("rgb/identify", { deviceId: ledDevice().id, led: [...selectedLeds][0] });
    toast("Flashing the selected LED for 3 seconds.");
  } catch (e) {
    toast(e.message);
  }
};
$("#start-led-output").onclick = async () => {
  try {
    const d = ledDevice(), devices = state.lighting.devices == null ? state.rgb.devices.filter((d2) => d2.leds > 0).map((d2) => d2.id) : [.../* @__PURE__ */ new Set([...state.lighting.devices, d.id])];
    await api("lighting", { ...state.lighting, enabled: true, devices });
    await refresh();
    toast("Lighting started.");
  } catch (e) {
    toast(e.message);
  }
};
