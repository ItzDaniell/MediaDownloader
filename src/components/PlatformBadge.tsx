import React from "react";
import { motion } from "framer-motion";
import { Badge } from "./ui/badge";

interface PlatformBadgeProps {
  platform: "YouTube" | "X" | "Desconocida";
  hasInput: boolean;
}

export const PlatformBadge: React.FC<PlatformBadgeProps> = ({
  platform,
  hasInput,
}) => {
  if (!hasInput) {
    return (
      <Badge variant="secondary" className="gap-1.5 py-1 px-3">
        <span className="w-2 h-2 rounded-full bg-slate-400 dark:bg-slate-500" />
        Esperando enlace...
      </Badge>
    );
  }

  if (platform === "YouTube") {
    return (
      <motion.div
        initial={{ opacity: 0, scale: 0.9 }}
        animate={{ opacity: 1, scale: 1 }}
        transition={{ type: "spring", stiffness: 400, damping: 25 }}
      >
        <Badge
          variant="destructive"
          className="gap-1.5 py-1 px-3 shadow-[0_0_12px_rgba(248,113,113,0.2)]"
        >
          <span className="w-2 h-2 rounded-full bg-red-500 animate-pulse" />
          YouTube Detectado
        </Badge>
      </motion.div>
    );
  }

  if (platform === "X") {
    return (
      <motion.div
        initial={{ opacity: 0, scale: 0.9 }}
        animate={{ opacity: 1, scale: 1 }}
        transition={{ type: "spring", stiffness: 400, damping: 25 }}
      >
        <Badge
          variant="secondary"
          className="gap-1.5 py-1 px-3 bg-zinc-900 text-zinc-100 border border-zinc-700 shadow-[0_0_12px_rgba(255,255,255,0.1)]"
        >
          <span className="w-2 h-2 rounded-full bg-white" />
          X (Twitter) Detectado
        </Badge>
      </motion.div>
    );
  }

  return (
    <motion.div
      initial={{ opacity: 0, scale: 0.9 }}
      animate={{ opacity: 1, scale: 1 }}
      transition={{ type: "spring", stiffness: 400, damping: 25 }}
    >
      <Badge
        variant="secondary"
        className="gap-1.5 py-1 px-3 bg-amber-100 text-amber-900 border border-amber-300 dark:bg-[#431407] dark:text-orange-300 dark:border-[#9A3412]"
      >
        <span className="w-2 h-2 rounded-full bg-amber-500 dark:bg-orange-500" />
        Enlace no reconocido
      </Badge>
    </motion.div>
  );
};
