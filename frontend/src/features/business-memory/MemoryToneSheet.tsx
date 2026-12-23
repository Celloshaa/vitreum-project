import { useEffect, useRef } from "react";

import { businessMemoryStyles, type BusinessMemoryStyle } from "@/api/businessMemory";
import type { BusinessMemoryStrings } from "./businessMemoryStrings";

export function MemoryToneSheet({
  open,
  style,
  strings,
  saving,
  error,
  direction,
  onSelect,
  onClose
}: {
  open: boolean;
  style: BusinessMemoryStyle;
  strings: BusinessMemoryStrings;
  saving: boolean;
  error: string | undefined;
  direction: "rtl" | "ltr";
  onSelect: (style: BusinessMemoryStyle) => void;
  onClose: () => void;
}) {
  const sheetRef = useRef<HTMLElement | null>(null);
  const onCloseRef = useRef(onClose);

  useEffect(() => {
    onCloseRef.current = onClose;
  }, [onClose]);

  useEffect(() => {
    if (!open) return;
    function handleKey(event: KeyboardEvent) {
      if (event.key === "Escape") onCloseRef.current();
    }
    document.addEventListener("keydown", handleKey);
    sheetRef.current?.querySelector<HTMLButtonElement>('[aria-checked="true"]')?.focus();
    return () => document.removeEventListener("keydown", handleKey);
  }, [open]);

  if (!open) return null;
  const titleId = "business-memory-tone-title";

  return (
    <div className="fixed inset-0 z-40" dir={direction}>
      <button
        aria-label={strings.closeSheet}
        className="absolute inset-0 size-full bg-black/70"
        onClick={onClose}
        type="button"
      />
      <section
        aria-labelledby={titleId}
        aria-modal="true"
        className="absolute inset-x-0 bottom-0 mx-auto max-h-[85dvh] w-full max-w-[430px] overflow-y-auto rounded-t-[2rem] border border-white/10 bg-[#18181b] px-4 pb-8 pt-3 text-white shadow-2xl"
        ref={sheetRef}
        role="dialog"
      >
        <div aria-hidden="true" className="mx-auto mb-5 h-1 w-14 rounded-full bg-white/20" />
        <h2 className="mb-4 text-xl font-semibold" id={titleId}>{strings.toneTitle}</h2>
        <div aria-labelledby={titleId} className="space-y-1" role="radiogroup">
          {businessMemoryStyles.map((option) => {
            const selected = option === style;
            return (
              <button
                aria-checked={selected}
                className={`flex w-full items-center justify-between rounded-2xl px-4 py-4 text-start text-lg transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50 ${selected ? "bg-white/[0.06]" : "hover:bg-white/[0.04]"}`}
                disabled={saving}
                key={option}
                onClick={() => onSelect(option)}
                role="radio"
                type="button"
              >
                <span>{strings.tones[option]}</span>
                {selected ? (
                  <svg aria-hidden="true" className="size-5 text-[#63d7a6]" fill="none" viewBox="0 0 24 24">
                    <path d="m5 12.5 4.2 4.2L19 7" stroke="currentColor" strokeLinecap="round" strokeLinejoin="round" strokeWidth="2.2" />
                  </svg>
                ) : null}
              </button>
            );
          })}
        </div>
        {error ? <p className="mt-4 text-sm text-danger" role="alert">{error}</p> : null}
      </section>
    </div>
  );
}
