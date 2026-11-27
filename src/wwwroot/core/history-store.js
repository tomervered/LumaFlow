function mergeHistory(previous, incoming, limit = 600) {
  const rows = new Map(previous.map((row) => [row.time, row]));
  for (const row of incoming) rows.set(row.time, row);
  return [...rows.values()].sort((a, b) => Date.parse(a.time) - Date.parse(b.time)).slice(-limit);
}
export {
  mergeHistory
};
