import { useState, useEffect, useRef } from "react";
import { motion } from "framer-motion";
import {
  Download,
  Folder,
  FolderOpen,
  Clipboard,
  X,
  Music,
  Video,
  Loader2,
  Sun,
  Moon,
  StopCircle,
} from "lucide-react";
import { open as openDialog } from "@tauri-apps/plugin-dialog";
import { open as openShell } from "@tauri-apps/plugin-shell";
import { PlatformBadge } from "./components/PlatformBadge";
import { NotificationModal, NotificationData } from "./components/NotificationModal";
import { Card, CardContent } from "./components/ui/card";
import { Button } from "./components/ui/button";
import { Progress } from "./components/ui/progress";
import {
  getBackendUrl,
  checkBackendHealth,
  getDefaultDownloadPath,
  validateUrl,
  startDownload,
  cancelDownload,
  subscribeToProgress,
} from "./services/api";

export function App() {
  const [theme, setTheme] = useState<"dark" | "light">(() => {
    return (localStorage.getItem("media_theme") as "dark" | "light") || "dark";
  });

  const [url, setUrl] = useState("");
  const [format, setFormat] = useState<"mp3" | "mp4">("mp3");
  const [downloadPath, setDownloadPath] = useState("");
  const [platform, setPlatform] = useState<"YouTube" | "X" | "Desconocida">("Desconocida");
  const [isDownloading, setIsDownloading] = useState(false);
  const [activeJobId, setActiveJobId] = useState<string | null>(null);
  const [progress, setProgress] = useState(0);
  const [statusMessage, setStatusMessage] = useState(
    "Sistema listo. Pega un enlace para comenzar."
  );
  const [statusType, setStatusType] = useState<"idle" | "running" | "success" | "error">("idle");
  const [backendReady, setBackendReady] = useState(false);

  const [modal, setModal] = useState<NotificationData>({
    isOpen: false,
    type: "info",
    title: "",
    subtitle: "",
    message: "",
  });

  const urlInputRef = useRef<HTMLInputElement>(null);
  const unsubscribeRef = useRef<(() => void) | null>(null);

  // Sincronizar tema Claro / Oscuro
  useEffect(() => {
    if (theme === "dark") {
      document.documentElement.classList.add("dark");
    } else {
      document.documentElement.classList.remove("dark");
    }
    localStorage.setItem("media_theme", theme);
  }, [theme]);

  // Inicializar conexión con backend .NET
  useEffect(() => {
    const init = async () => {
      for (let i = 0; i < 12; i++) {
        const healthy = await checkBackendHealth();
        if (healthy) {
          setBackendReady(true);
          const defaultPath = await getDefaultDownloadPath();
          setDownloadPath(defaultPath);
          break;
        }
        await new Promise((r) => setTimeout(r, 800));
      }
    };

    init();
    return () => {
      if (unsubscribeRef.current) unsubscribeRef.current();
    };
  }, []);

  // Validación reactiva de URL
  useEffect(() => {
    const trimmed = url.trim();
    if (!trimmed) {
      setPlatform("Desconocida");
      return;
    }

    const timer = setTimeout(async () => {
      const res = await validateUrl(trimmed);
      setPlatform(res.platform);
    }, 150);

    return () => clearTimeout(timer);
  }, [url]);

  const toggleTheme = () => setTheme((prev) => (prev === "dark" ? "light" : "dark"));

  const handlePaste = async () => {
    try {
      const text = await navigator.clipboard.readText();
      if (text) {
        setUrl(text.trim());
        urlInputRef.current?.focus();
      }
    } catch (err) {
      console.error("Error leyendo portapapeles:", err);
    }
  };

  const handleClear = () => {
    setUrl("");
    setProgress(0);
    setStatusType("idle");
    setStatusMessage("Sistema listo. Pega un enlace para comenzar.");
  };

  const handleSelectFolder = async () => {
    try {
      const selected = await openDialog({
        directory: true,
        multiple: false,
        title: "Seleccionar Carpeta de Descargas",
        defaultPath: downloadPath || undefined,
      });

      if (selected && typeof selected === "string") {
        setDownloadPath(selected);
        setStatusMessage("Carpeta de destino actualizada.");
      }
    } catch (err) {
      console.error("Error al seleccionar carpeta:", err);
    }
  };

  const handleOpenFolder = async (folderToOpen?: string) => {
    const target = folderToOpen || downloadPath;
    if (!target) return;

    try {
      await openShell(target);
    } catch (err) {
      setModal({
        isOpen: true,
        type: "error",
        title: "Acceso a Disco",
        subtitle: "No se pudo abrir el explorador",
        message: String(err),
      });
    }
  };

  const handleCancelDownload = async () => {
    if (!activeJobId) return;
    await cancelDownload(activeJobId);
    setIsDownloading(false);
    setActiveJobId(null);
    setStatusType("idle");
    setStatusMessage("Descarga cancelada por el usuario.");
  };

  const handleStartDownload = async () => {
    const trimmedUrl = url.trim();

    if (!trimmedUrl) {
      setModal({
        isOpen: true,
        type: "warning",
        title: "URL Requerida",
        subtitle: "Campo de dirección vacío",
        message: "Ingresa o pega un enlace válido de YouTube o X para iniciar la extracción.",
      });
      return;
    }

    const validRes = await validateUrl(trimmedUrl);
    if (!validRes.isValid) {
      setModal({
        isOpen: true,
        type: "warning",
        title: "Enlace No Soportado",
        subtitle: "Plataforma no reconocida",
        message: "La URL introducida no pertenece a YouTube o X (Twitter).",
      });
      return;
    }

    setIsDownloading(true);
    setProgress(0);
    setStatusType("running");
    setStatusMessage(`Iniciando descarga desde ${validRes.platform}...`);

    try {
      const startRes = await startDownload(trimmedUrl, format, downloadPath);
      setActiveJobId(startRes.jobId);
      const baseUrl = await getBackendUrl();

      unsubscribeRef.current = subscribeToProgress(
        baseUrl,
        startRes.jobId,
        (event) => {
          setProgress(Math.round(event.progress ?? 0));
          if (event.message) setStatusMessage(event.message);

          if (event.status === "completed") {
            setIsDownloading(false);
            setActiveJobId(null);
            setProgress(100);
            setStatusType("success");
            setStatusMessage("Extracción completada con éxito.");
            setModal({
              isOpen: true,
              type: "success",
              title: "Descarga Completada",
              subtitle: `${validRes.platform} • ${format.toUpperCase()} listo`,
              message: "El archivo se procesó y guardó correctamente en tu carpeta de destino.",
              targetPath: downloadPath,
            });
            setUrl("");
          } else if (event.status === "error") {
            setIsDownloading(false);
            setActiveJobId(null);
            setStatusType("error");
            const errorDesc = event.errorMessage || event.message || "Error en la descarga";
            setModal({
              isOpen: true,
              type: "error",
              title: "Error en la Extracción",
              subtitle: "El proceso no pudo completarse",
              message: errorDesc,
            });
          }
        },
        (err) => {
          console.error("Error en SSE:", err);
        }
      );
    } catch (err: unknown) {
      setIsDownloading(false);
      setActiveJobId(null);
      setStatusType("error");
      const msg = err instanceof Error ? err.message : String(err);
      setStatusMessage(`Error: ${msg}`);
      setModal({
        isOpen: true,
        type: "error",
        title: "Fallo de Conexión",
        subtitle: "No se pudo comunicar con el motor .NET",
        message: msg,
      });
    }
  };

  return (
    <div className="flex flex-col h-screen w-screen bg-[#F6F8FA] dark:bg-[#0A0C0F] text-zinc-900 dark:text-zinc-100 overflow-hidden select-none">
      {/* Header Minimalista Obsidian */}
      <header className="h-14 px-6 border-b border-zinc-200 dark:border-[#1E232C] bg-white/80 dark:bg-[#0D0F13]/80 backdrop-blur-md flex items-center justify-between shrink-0">
        <div className="flex items-center gap-3">
          <div className="w-8 h-8 rounded-lg bg-emerald-500/15 border border-emerald-500/30 flex items-center justify-center text-emerald-500">
            <Download className="w-4 h-4" />
          </div>
          <div className="leading-tight">
            <h1 className="text-sm font-bold tracking-tight text-zinc-900 dark:text-white">
              MediaDownloader
            </h1>
            <p className="text-[11px] text-zinc-500 dark:text-[#8B949E]">
              YouTube & X • MP3 / MP4
            </p>
          </div>
        </div>

        <div className="flex items-center gap-2.5">
          {/* Indicador minimalista del motor */}
          <div className="flex items-center gap-1.5 px-2.5 py-1 rounded-lg bg-zinc-100 dark:bg-[#14171E] border border-zinc-200 dark:border-[#1E232C] text-[11px] font-medium text-zinc-600 dark:text-[#8B949E]">
            <span
              className={`w-1.5 h-1.5 rounded-full ${
                backendReady ? "bg-emerald-500" : "bg-amber-500 animate-pulse"
              }`}
            />
            <span>{backendReady ? "Motor listo" : "Conectando..."}</span>
          </div>

          {/* Botón Tema Claro / Oscuro */}
          <Button
            variant="outline"
            size="icon"
            onClick={toggleTheme}
            title={theme === "dark" ? "Cambiar a Modo Claro" : "Cambiar a Modo Oscuro"}
          >
            <motion.div
              key={theme}
              initial={{ rotate: -90, opacity: 0 }}
              animate={{ rotate: 0, opacity: 1 }}
              transition={{ duration: 0.2 }}
            >
              {theme === "dark" ? (
                <Sun className="w-4 h-4 text-zinc-300" />
              ) : (
                <Moon className="w-4 h-4 text-zinc-700" />
              )}
            </motion.div>
          </Button>
        </div>
      </header>

      {/* Contenido Principal Amplio y Centrado */}
      <main className="flex-1 overflow-y-auto px-8 lg:px-12 py-8 flex flex-col justify-center">
        <motion.div
          initial={{ opacity: 0, y: 10 }}
          animate={{ opacity: 1, y: 0 }}
          transition={{ duration: 0.22 }}
          className="max-w-5xl w-full mx-auto space-y-5"
        >
          {/* Card 1: Dirección URL */}
          <Card>
            <CardContent className="p-6 space-y-3.5">
              <div className="flex items-center justify-between">
                <span className="text-xs font-semibold uppercase tracking-wider text-zinc-500 dark:text-[#8B949E]">
                  Dirección URL
                </span>
                <PlatformBadge platform={platform} hasInput={url.trim().length > 0} />
              </div>

              <div className="relative flex items-center">
                <input
                  ref={urlInputRef}
                  type="text"
                  value={url}
                  onChange={(e) => setUrl(e.target.value)}
                  disabled={isDownloading}
                  onKeyDown={(e) => {
                    if (e.key === "Enter" && !isDownloading) {
                      handleStartDownload();
                    }
                  }}
                  placeholder="https://www.youtube.com/watch?v=... o https://x.com/..."
                  className="w-full h-12 bg-zinc-50 dark:bg-[#0D0F13] border border-zinc-200 dark:border-[#232833] rounded-xl px-4 pr-28 text-sm text-zinc-900 dark:text-zinc-100 placeholder-zinc-400 dark:placeholder-[#5B6370] focus:outline-none focus:border-emerald-500/70 focus:ring-2 focus:ring-emerald-500/15 transition-all disabled:opacity-50"
                />
                <div className="absolute right-2.5 flex items-center gap-1.5">
                  {url && !isDownloading && (
                    <button
                      onClick={handleClear}
                      className="p-1.5 rounded-md text-zinc-400 hover:text-zinc-700 dark:hover:text-zinc-200 hover:bg-zinc-200/70 dark:hover:bg-[#1E232C] cursor-pointer"
                      title="Limpiar"
                    >
                      <X className="w-4 h-4" />
                    </button>
                  )}
                  <Button
                    variant="secondary"
                    size="sm"
                    onClick={handlePaste}
                    disabled={isDownloading}
                    className="h-8 px-3 text-xs"
                  >
                    <Clipboard className="w-3.5 h-3.5 text-emerald-500" />
                    <span>Pegar</span>
                  </Button>
                </div>
              </div>
            </CardContent>
          </Card>

          {/* Fila 2: Formato y Carpeta */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-5">
            {/* Selector de Formato */}
            <Card>
              <CardContent className="p-6 space-y-3">
                <span className="text-xs font-semibold uppercase tracking-wider text-zinc-500 dark:text-[#8B949E] block">
                  Formato de salida
                </span>
                <div className="p-1.5 rounded-xl bg-zinc-100 dark:bg-[#0D0F13] border border-zinc-200 dark:border-[#1E232C] grid grid-cols-2 gap-1.5">
                  <button
                    type="button"
                    disabled={isDownloading}
                    onClick={() => setFormat("mp3")}
                    className={`relative z-10 flex flex-col items-center justify-center py-3.5 rounded-lg transition-colors cursor-pointer ${
                      format === "mp3"
                        ? "text-zinc-900 dark:text-white"
                        : "text-zinc-500 dark:text-[#8B949E] hover:text-zinc-800 dark:hover:text-zinc-200"
                    }`}
                  >
                    {format === "mp3" && (
                      <motion.div
                        layoutId="minimal-format-pill"
                        className="absolute inset-0 rounded-lg bg-white dark:bg-[#181C24] border border-zinc-200 dark:border-[#2A313E] shadow-xs"
                        transition={{ type: "spring", stiffness: 450, damping: 32 }}
                      />
                    )}
                    <Music className="w-5 h-5 relative z-10 text-emerald-500 mb-1.5" />
                    <span className="text-sm font-semibold relative z-10">MP3 Audio</span>
                    <span className="text-[11px] opacity-70 relative z-10">192 kbps • Alta fidelidad</span>
                  </button>

                  <button
                    type="button"
                    disabled={isDownloading}
                    onClick={() => setFormat("mp4")}
                    className={`relative z-10 flex flex-col items-center justify-center py-3.5 rounded-lg transition-colors cursor-pointer ${
                      format === "mp4"
                        ? "text-zinc-900 dark:text-white"
                        : "text-zinc-500 dark:text-[#8B949E] hover:text-zinc-800 dark:hover:text-zinc-200"
                    }`}
                  >
                    {format === "mp4" && (
                      <motion.div
                        layoutId="minimal-format-pill"
                        className="absolute inset-0 rounded-lg bg-white dark:bg-[#181C24] border border-zinc-200 dark:border-[#2A313E] shadow-xs"
                        transition={{ type: "spring", stiffness: 450, damping: 32 }}
                      />
                    )}
                    <Video className="w-5 h-5 relative z-10 text-emerald-500 mb-1.5" />
                    <span className="text-sm font-semibold relative z-10">MP4 Video</span>
                    <span className="text-[11px] opacity-70 relative z-10">HD • H.264 / AAC</span>
                  </button>
                </div>
              </CardContent>
            </Card>

            {/* Carpeta de destino */}
            <Card>
              <CardContent className="p-6 flex flex-col justify-between h-full space-y-3">
                <div className="flex items-center justify-between">
                  <span className="text-xs font-semibold uppercase tracking-wider text-zinc-500 dark:text-[#8B949E]">
                    Carpeta de destino
                  </span>
                  <button
                    onClick={() => handleOpenFolder()}
                    className="text-xs font-medium text-emerald-600 dark:text-emerald-400 hover:underline flex items-center gap-1 cursor-pointer"
                  >
                    <FolderOpen className="w-3.5 h-3.5" />
                    <span>Abrir carpeta</span>
                  </button>
                </div>

                <div
                  title={downloadPath}
                  className="px-3.5 py-3 rounded-xl bg-zinc-50 dark:bg-[#0D0F13] border border-zinc-200 dark:border-[#1E232C] text-xs font-mono text-zinc-700 dark:text-zinc-300 truncate select-all"
                >
                  {downloadPath || "Cargando directorio..."}
                </div>

                <Button
                  type="button"
                  variant="outline"
                  size="default"
                  onClick={handleSelectFolder}
                  disabled={isDownloading}
                  className="w-full"
                >
                  <Folder className="w-4 h-4 text-emerald-500" />
                  <span>Cambiar carpeta de destino</span>
                </Button>
              </CardContent>
            </Card>
          </div>

          {/* Botón de Acción Principal */}
          <div className="flex items-center gap-3">
            <Button
              onClick={handleStartDownload}
              disabled={isDownloading || !backendReady}
              size="lg"
              className="flex-1 h-13 text-sm font-semibold"
            >
              {isDownloading ? (
                <>
                  <Loader2 className="w-4 h-4 animate-spin" />
                  <span>Extrayendo medios...</span>
                </>
              ) : (
                <>
                  <Download className="w-4 h-4" />
                  <span>Iniciar Descarga</span>
                </>
              )}
            </Button>

            {isDownloading && (
              <Button
                variant="destructive"
                size="lg"
                onClick={handleCancelDownload}
                className="h-13 px-6"
              >
                <StopCircle className="w-4 h-4" />
                <span>Cancelar</span>
              </Button>
            )}
          </div>

          {/* Card de Progreso */}
          <Card>
            <CardContent className="p-5 space-y-3">
              <div className="flex items-center justify-between text-xs">
                <div className="flex items-center gap-2 min-w-0">
                  <span
                    className={`w-2 h-2 rounded-full shrink-0 ${
                      statusType === "running"
                        ? "bg-emerald-500 animate-ping"
                        : statusType === "error"
                        ? "bg-red-500"
                        : "bg-emerald-500"
                    }`}
                  />
                  <span className="text-zinc-600 dark:text-[#8B949E] truncate">
                    {statusMessage}
                  </span>
                </div>
                <span className="font-mono font-semibold text-zinc-900 dark:text-zinc-100 shrink-0 ml-3">
                  {progress}%
                </span>
              </div>

              <Progress value={progress} statusType={statusType} />
            </CardContent>
          </Card>
        </motion.div>
      </main>

      {/* Modal de Notificaciones */}
      <NotificationModal
        data={modal}
        onClose={() => setModal({ ...modal, isOpen: false })}
        onOpenFolder={handleOpenFolder}
      />
    </div>
  );
}

export default App;
