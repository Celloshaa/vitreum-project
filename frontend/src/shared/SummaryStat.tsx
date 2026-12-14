import type { ReactNode } from "react";

export function SummaryStat({ label, value, detail }: { label: string; value: ReactNode; detail?: ReactNode }) {
  return (
    <div className="min-w-0">
      <p className="text-xs font-medium uppercase tracking-[0.14em] text-foreground/45">{label}</p>
      <p className="mt-1 text-xl font-semibold tracking-tight">{value}</p>
      {detail ? <p className="mt-1 text-xs leading-5 text-foreground/50">{detail}</p> : null}
    </div>
  );
}
