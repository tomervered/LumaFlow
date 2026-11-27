class ApiClient {
  constructor({ getToken, setToken, onUnauthorized, isLocal, fetcher = (...args) => fetch(...args) }) {
    Object.assign(this, { getToken, setToken, onUnauthorized, isLocal, fetcher });
  }
  async request(path, body, method = body === void 0 ? "GET" : "POST", retried = false) {
    const response = await this.fetcher("/api/" + path, {
      method,
      headers: {
        Authorization: "Bearer " + this.getToken(),
        ...body === void 0 ? {} : { "Content-Type": "application/json" }
      },
      body: body === void 0 ? void 0 : JSON.stringify(body),
      signal: AbortSignal.timeout(12e3)
    });
    if (response.ok) return response.json();
    let error;
    try {
      error = await response.json();
    } catch {
    }
    if (response.status === 401) {
      if (!retried && this.isLocal) {
        const bootstrap = await this.fetcher("/api/bootstrap", { signal: AbortSignal.timeout(5e3) });
        if (bootstrap.ok) {
          this.setToken((await bootstrap.json()).token);
          return this.request(path, body, method, true);
        }
      }
      this.onUnauthorized();
    }
    throw new Error(error?.error || `Request failed (${response.status}).`);
  }
  async claim(key) {
    const response = await this.fetcher("/api/session", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ key, name: "Phone browser" }),
      signal: AbortSignal.timeout(12e3)
    });
    const result = await response.json();
    if (!response.ok) throw new Error(result.error || "Pairing failed. Scan a fresh QR code.");
    this.setToken(result.token);
    return result;
  }
}
export {
  ApiClient
};
