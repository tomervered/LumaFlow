function activateLightingTool() {
  if (page !== "lighting") return;
  if ($("#lighting-studio").open) {
    renderLedMap();
    loadStudio();
  }
}
$$("#page-lighting > .workspace-fold").forEach((fold) => fold.addEventListener("toggle", () => {
  if (!fold.open) return;
  $$("#page-lighting > .workspace-fold").forEach((other) => {
    if (other !== fold) other.open = false;
  });
  activateLightingTool();
}));
$("#cooling-sensors").addEventListener("toggle", () => {
  if ($("#cooling-sensors").open && state) {
    renderSensors();
    refresh();
  }
});
$("#overview-connect").addEventListener("toggle", () => {
  if ($("#overview-connect").open) loadNetwork();
});
