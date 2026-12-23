import { useEffect, useRef } from "react";

import {
  privateMediaContentUrl,
  type BusinessMemoryTurn
} from "@/api/businessMemory";
import type { BusinessMemoryStrings } from "./businessMemoryStrings";
import type { PendingMemoryMessage } from "./useBusinessMemory";

function Dots({ label }: { label: string }) {
  return (
    <div aria-label={label} className="mt-4 flex w-14 items-center gap-1.5" role="status">
      {[0, 1, 2].map((index) => (
        <span
          aria-hidden="true"
          className="size-1.5 animate-bounce rounded-full bg-white/70 motion-reduce:animate-none"
          key={index}
          style={{ animationDelay: `${index * 140}ms` }}
        />
      ))}
    </div>
  );
}

export function MemoryChat({
  turns,
  pending,
  strings,
  turnErrorText
}: {
  turns: BusinessMemoryTurn[];
  pending: PendingMemoryMessage | null;
  strings: BusinessMemoryStrings;
  turnErrorText: (code: string | null) => string | null;
}) {
  const endRef = useRef<HTMLDivElement | null>(null);
  const latest = turns.at(-1);

  useEffect(() => {
    endRef.current?.scrollIntoView?.({ block: "end" });
  }, [latest?.clientMessageId, pending?.clientMessageId]);

  return (
    <div
      aria-live="polite"
      aria-relevant="additions text"
      className="min-h-0 flex-1 overflow-y-auto px-1 py-5"
      role="log"
    >
      {turns.map((turn) => {
        const failure = turnErrorText(turn.errorCode);
        return (
          <div className="mb-7" key={turn.clientMessageId}>
            {turn.text || turn.images.length > 0 ? (
              <div className="ml-auto w-fit max-w-[88%] rounded-[1.4rem] bg-[#1c1c1f] px-4 py-3">
                {turn.images.length > 0 ? (
                  <div className="mb-2 flex flex-wrap justify-end gap-2">
                    {turn.images.map((image, index) => (
                      <img
                        alt={`${strings.attachedImageAlt} ${index + 1}`}
                        className="max-h-60 max-w-full rounded-2xl object-cover"
                        key={image.mediaId}
                        loading="lazy"
                        src={privateMediaContentUrl(image.mediaId)}
                      />
                    ))}
                  </div>
                ) : null}
                {turn.text ? <p className="whitespace-pre-wrap text-start leading-7">{turn.text}</p> : null}
              </div>
            ) : null}
            {turn.reply ? (
              <p className="max-w-[94%] whitespace-pre-wrap text-start leading-7 text-white/90">{turn.reply}</p>
            ) : null}
            {failure ? <p className="mt-3 text-start text-sm leading-6 text-danger" role="alert">{failure}</p> : null}
          </div>
        );
      })}
      {pending ? (
        <div className="mb-7">
          <div className="ml-auto w-fit max-w-[88%] rounded-[1.4rem] bg-[#1c1c1f] px-4 py-3">
            {pending.images.length > 0 ? (
              <div className="mb-2 flex flex-wrap justify-end gap-2">
                {pending.images.map((image, index) => (
                  <img
                    alt={`${strings.attachedImageAlt} ${index + 1}`}
                    className="max-h-60 max-w-full rounded-2xl object-cover"
                    key={image.id}
                    src={image.previewUrl}
                  />
                ))}
              </div>
            ) : null}
            {pending.text ? <p className="whitespace-pre-wrap text-start leading-7">{pending.text}</p> : null}
          </div>
          <Dots label={strings.pendingReply} />
        </div>
      ) : null}
      <div ref={endRef} />
    </div>
  );
}
