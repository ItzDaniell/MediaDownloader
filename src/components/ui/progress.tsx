import * as React from "react";
import { motion } from "framer-motion";
import { cn } from "../../lib/utils";

export interface ProgressProps extends React.HTMLAttributes<HTMLDivElement> {
  value?: number;
  statusType?: "idle" | "running" | "success" | "error";
}

export const Progress = React.forwardRef<HTMLDivElement, ProgressProps>(
  ({ className, value = 0, statusType = "idle", ...props }, ref) => {
    const clamped = Math.min(100, Math.max(0, value));

    const getFill = () => {
      if (statusType === "error") return "bg-red-500";
      if (statusType === "success") return "bg-emerald-500";
      return "bg-emerald-500";
    };

    return (
      <div
        ref={ref}
        className={cn(
          "relative h-1.5 w-full overflow-hidden rounded-full bg-zinc-200 dark:bg-[#1E232C]",
          className
        )}
        {...props}
      >
        <motion.div
          className={cn("h-full rounded-full", getFill())}
          initial={{ width: 0 }}
          animate={{ width: `${clamped}%` }}
          transition={{ type: "spring", stiffness: 120, damping: 22 }}
        />
      </div>
    );
  }
);
Progress.displayName = "Progress";
