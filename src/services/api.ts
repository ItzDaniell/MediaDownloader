import { invoke } from "@tauri-apps/api/core";

export interface ValidateUrlResponse {
  isValid: boolean;
  platform: "YouTube" | "X" | "Desconocida";
  cleanedUrl: string;
}

export interface ToolsStatusResponse {
  ytDlpInstalled: boolean;
  ytDlpPath?: string;
  ytDlpVersion?: string;
  ffmpegInstalled: boolean;
  ffmpegPath?: string;
}

export interface DownloadStartResponse {
  jobId: string;
  status: string;
  platform: string;
}

export interface DownloadProgressEvent {
  jobId: string;
  progress: number;
  status: "running" | "completed" | "error" | "cancelled";
  message: string;
  errorMessage?: string;
  targetPath?: string;
}

let cachedBackendUrl: string | null = null;

export async function getBackendUrl(): Promise<string> {
  if (cachedBackendUrl) return cachedBackendUrl;

  try {
    const url = await invoke<string>("get_backend_url");
    cachedBackendUrl = url;
    return url;
  } catch {
    cachedBackendUrl = "http://127.0.0.1:5123";
    return cachedBackendUrl;
  }
}

export async function checkBackendHealth(): Promise<boolean> {
  try {
    const baseUrl = await getBackendUrl();
    const res = await fetch(`${baseUrl}/health`, { method: "GET" });
    return res.ok;
  } catch {
    return false;
  }
}

export async function getDefaultDownloadPath(): Promise<string> {
  try {
    const baseUrl = await getBackendUrl();
    const res = await fetch(`${baseUrl}/api/default-path`);
    if (res.ok) {
      const data = await res.json();
      return data.path;
    }
  } catch {
    // Fallback silencioso
  }
  return "Downloads\\MediaDownloader";
}

export async function getToolsStatus(): Promise<ToolsStatusResponse | null> {
  try {
    const baseUrl = await getBackendUrl();
    const res = await fetch(`${baseUrl}/api/tools/status`);
    if (res.ok) {
      return await res.json();
    }
  } catch {
    // Silencioso
  }
  return null;
}

export async function ensureTools(): Promise<{ ytDlp: boolean; ffmpeg: boolean; success: boolean }> {
  const baseUrl = await getBackendUrl();
  const res = await fetch(`${baseUrl}/api/tools/ensure`, { method: "POST" });
  if (!res.ok) {
    throw new Error("No se pudo verificar/instalar las herramientas.");
  }
  return await res.json();
}

export async function validateUrl(url: string): Promise<ValidateUrlResponse> {
  try {
    const baseUrl = await getBackendUrl();
    const res = await fetch(`${baseUrl}/api/validate-url`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ url }),
    });

    if (res.ok) {
      return await res.json();
    }
  } catch {
    // Fallback cliente
  }

  const lower = url.toLowerCase();
  const isYt = lower.includes("youtube.com") || lower.includes("youtu.be");
  const isX = lower.includes("twitter.com") || lower.includes("x.com");

  return {
    isValid: isYt || isX,
    platform: isYt ? "YouTube" : isX ? "X" : "Desconocida",
    cleanedUrl: url,
  };
}

export async function startDownload(
  url: string,
  format: "mp3" | "mp4",
  downloadPath: string
): Promise<DownloadStartResponse> {
  const baseUrl = await getBackendUrl();
  const res = await fetch(`${baseUrl}/api/download/start`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ url, format, downloadPath }),
  });

  if (!res.ok) {
    const errData = await res.json().catch(() => ({}));
    throw new Error(errData.error || `Error ${res.status}: Fallo al iniciar descarga`);
  }

  return await res.json();
}

export async function cancelDownload(jobId: string): Promise<boolean> {
  try {
    const baseUrl = await getBackendUrl();
    const res = await fetch(`${baseUrl}/api/download/${jobId}/cancel`, {
      method: "POST",
    });
    return res.ok;
  } catch {
    return false;
  }
}

export function subscribeToProgress(
  baseUrl: string,
  jobId: string,
  onEvent: (event: DownloadProgressEvent) => void,
  onError?: (err: unknown) => void
): () => void {
  const eventSource = new EventSource(`${baseUrl}/api/download/${jobId}/progress`);

  eventSource.onmessage = (e) => {
    try {
      const data: DownloadProgressEvent = JSON.parse(e.data);
      onEvent(data);
      if (data.status === "completed" || data.status === "error" || data.status === "cancelled") {
        eventSource.close();
      }
    } catch (err) {
      onError?.(err);
    }
  };

  eventSource.onerror = (err) => {
    onError?.(err);
    eventSource.close();
  };

  return () => {
    eventSource.close();
  };
}
