import type { BusinessMemoryItem } from "@/api/businessMemory";
import { ActionButton } from "@/shared/ActionButton";
import type { BusinessMemoryStrings } from "./businessMemoryStrings";

export function MemoryItems({
  items,
  pending,
  error,
  strings,
  onRetry
}: {
  items: BusinessMemoryItem[];
  pending: boolean;
  error: boolean;
  strings: BusinessMemoryStrings;
  onRetry: () => void;
}) {
  if (pending) return <p className="flex-1 py-10 text-center text-white/60" role="status">{strings.tabs.memory}…</p>;
  if (error) {
    return (
      <div className="flex flex-1 flex-col items-center justify-center gap-3 text-center">
        <p className="text-sm text-danger" role="alert">{strings.errors.generic}</p>
        <ActionButton quiet onClick={onRetry}>{strings.tryAgain}</ActionButton>
      </div>
    );
  }
  if (items.length === 0) {
    return <p className="flex-1 px-6 py-10 text-center leading-7 text-white/55">{strings.emptyMemory}</p>;
  }
  return (
    <div className="min-h-0 flex-1 space-y-3 overflow-y-auto px-1 py-3">
      {items.map((item) => (
        <article className="rounded-2xl border border-white/10 bg-[#171719] px-4 py-4" key={item.id}>
          <p className="whitespace-pre-wrap text-start leading-7 text-white/90">{item.text}</p>
        </article>
      ))}
    </div>
  );
}
