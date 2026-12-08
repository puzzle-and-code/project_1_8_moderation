const API_PORT = "5009";

export function resolveApiUrl(): string {
  const configured = import.meta.env.VITE_API_URL;
  if (typeof configured === "string" && configured.length > 0) {
    return configured;
  }

  if (typeof window === "undefined") {
    return `http://localhost:${API_PORT}/api`;
  }

  const { protocol, hostname, port } = window.location;
  if (port === "" || port === "80" || port === "443") {
    return `${protocol}//${hostname}/api`;
  }

  return `http://${hostname}:${API_PORT}/api`;
}
