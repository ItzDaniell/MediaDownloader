import React from "react";
import { motion, AnimatePresence } from "framer-motion";
import { CheckCircle2, AlertTriangle, AlertOctagon, Info, FolderOpen, X } from "lucide-react";
import { Button } from "./ui/button";

export type NotificationType = "success" | "warning" | "error" | "info";

export interface NotificationData {
  isOpen: boolean;
  type: NotificationType;
  title: string;
  subtitle: string;
  message: string;
  targetPath?: string;
}

interface NotificationModalProps {
  data: NotificationData;
  onClose: () => void;
  onOpenFolder?: (path: string) => void;
}

export const NotificationModal: React.FC<NotificationModalProps> = ({
  data,
  onClose,
  onOpenFolder,
}) => {
  const renderIcon = () => {
    switch (data.type) {
      case "success":
        return (
          <div className="w-16 h-16 rounded-full bg-emerald-500/10 border border-emerald-500/30 flex items-center justify-center text-emerald-500 shadow-[0_0_25px_rgba(16,185,129,0.25)]">
            <CheckCircle2 className="w-9 h-9" />
          </div>
        );
      case "warning":
        return (
          <div className="w-16 h-16 rounded-full bg-amber-500/10 border border-amber-500/30 flex items-center justify-center text-amber-500 shadow-[0_0_25px_rgba(245,158,11,0.25)]">
            <AlertTriangle className="w-9 h-9" />
          </div>
        );
      case "error":
        return (
          <div className="w-16 h-16 rounded-full bg-red-500/10 border border-red-500/30 flex items-center justify-center text-red-500 shadow-[0_0_25px_rgba(239,68,68,0.25)]">
            <AlertOctagon className="w-9 h-9" />
          </div>
        );
      case "info":
      default:
        return (
          <div className="w-16 h-16 rounded-full bg-blue-500/10 border border-blue-500/30 flex items-center justify-center text-blue-500 shadow-[0_0_25px_rgba(37,99,235,0.25)]">
            <Info className="w-9 h-9" />
          </div>
        );
    }
  };

  const getSubtitleColor = () => {
    switch (data.type) {
      case "success":
        return "text-emerald-600 dark:text-emerald-400";
      case "warning":
        return "text-amber-600 dark:text-amber-400";
      case "error":
        return "text-red-600 dark:text-red-400";
      default:
        return "text-blue-600 dark:text-blue-400";
    }
  };

  return (
    <AnimatePresence>
      {data.isOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4">
          {/* Backdrop con Blur */}
          <motion.div
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            exit={{ opacity: 0 }}
            onClick={onClose}
            className="fixed inset-0 bg-black/60 dark:bg-black/80 backdrop-blur-sm"
          />

          {/* Modal Card */}
          <motion.div
            initial={{ opacity: 0, scale: 0.94, y: 15 }}
            animate={{ opacity: 1, scale: 1, y: 0 }}
            exit={{ opacity: 0, scale: 0.94, y: 15 }}
            transition={{ type: "spring", stiffness: 350, damping: 28 }}
            className="relative w-full max-w-lg bg-white dark:bg-[#12151B] border border-zinc-200 dark:border-[#1E232C] rounded-2xl shadow-2xl overflow-hidden p-6 text-center z-10"
          >
            {/* Botón cerrar */}
            <button
              onClick={onClose}
              className="absolute top-4 right-4 text-slate-400 hover:text-slate-700 dark:hover:text-white p-1 rounded-lg hover:bg-slate-100 dark:hover:bg-slate-800 transition-colors"
            >
              <X className="w-5 h-5" />
            </button>

            {/* Icono animado */}
            <motion.div
              initial={{ scale: 0.5, rotate: -15 }}
              animate={{ scale: 1, rotate: 0 }}
              transition={{ type: "spring", stiffness: 300, damping: 20 }}
              className="flex justify-center mb-5"
            >
              {renderIcon()}
            </motion.div>

            {/* Título & Subtítulo */}
            <h3 className="text-xl font-bold text-slate-900 dark:text-slate-100 mb-1">
              {data.title}
            </h3>
            <p className={`text-sm font-semibold mb-3 ${getSubtitleColor()}`}>
              {data.subtitle}
            </p>

            {/* Mensaje */}
            <p className="text-slate-600 dark:text-slate-300 text-sm leading-relaxed mb-5">
              {data.message}
            </p>

            {/* Ruta destino (si aplica) */}
            {data.targetPath && (
              <div className="mb-6 p-3 bg-slate-50 dark:bg-[#0B0F19] border border-slate-200 dark:border-[#1F2A3E] rounded-xl text-left">
                <span className="text-[11px] font-semibold text-slate-500 dark:text-slate-400 block uppercase tracking-wider mb-1">
                  Carpeta de destino
                </span>
                <div className="text-xs text-slate-800 dark:text-slate-200 font-mono truncate select-all">
                  {data.targetPath}
                </div>
              </div>
            )}

            {/* Acciones con botones Shadcn */}
            <div className="flex items-center gap-3 justify-center">
              {data.type === "success" && data.targetPath && onOpenFolder && (
                <Button
                  variant="outline"
                  onClick={() => {
                    onOpenFolder(data.targetPath!);
                    onClose();
                  }}
                  className="flex-1"
                >
                  <FolderOpen className="w-4 h-4 text-blue-500" />
                  Abrir Carpeta
                </Button>
              )}

              <Button
                variant={data.type === "success" ? "default" : "default"}
                onClick={onClose}
                className={data.type === "success" ? "flex-1" : "w-full"}
              >
                Aceptar
              </Button>
            </div>
          </motion.div>
        </div>
      )}
    </AnimatePresence>
  );
};
