import { useRef, type ChangeEvent, type FormEvent, type ReactNode } from "react";

import type { BusinessMemoryStrings } from "./businessMemoryStrings";
import type { ComposerAttachment, VoiceCaptureState } from "./useBusinessMemory";

function formatElapsed(seconds: number) {
  const minutes = Math.floor(seconds / 60).toString().padStart(2, "0");
  const remainder = (seconds % 60).toString().padStart(2, "0");
  return `${minutes}:${remainder}`;
}

function Icon({ children }: { children: ReactNode }) {
  return (
    <svg aria-hidden="true" className="size-5" fill="none" viewBox="0 0 24 24">
      {children}
    </svg>
  );
}

export function MemoryComposer({
  strings,
  draft,
  onDraftChange,
  attachments,
  onAddImages,
  onRemoveAttachment,
  sending,
  sendError,
  onSubmit,
  onStop,
  voiceState,
  elapsedSeconds,
  voiceError,
  onStartVoice,
  onStopVoice,
  onCancelVoice
}: {
  strings: BusinessMemoryStrings;
  draft: string;
  onDraftChange: (value: string) => void;
  attachments: ComposerAttachment[];
  onAddImages: (files: File[]) => void;
  onRemoveAttachment: (id: string) => void;
  sending: boolean;
  sendError: string | undefined;
  onSubmit: () => void;
  onStop: () => void;
  voiceState: VoiceCaptureState;
  elapsedSeconds: number;
  voiceError: string | undefined;
  onStartVoice: () => void;
  onStopVoice: () => void;
  onCancelVoice: () => void;
}) {
  const fileInputRef = useRef<HTMLInputElement | null>(null);
  const hasContent = draft.trim().length > 0 || attachments.length > 0;
  const alert = sendError ?? voiceError;

  function chooseFiles(event: ChangeEvent<HTMLInputElement>) {
    const files = Array.from(event.currentTarget.files ?? []);
    event.currentTarget.value = "";
    onAddImages(files);
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    onSubmit();
  }

  return (
    <div className="shrink-0 px-1 pb-1">
      {alert ? <p className="mb-2 px-2 text-sm leading-6 text-danger" role="alert">{alert}</p> : null}
      {voiceState !== "idle" ? (
        <div className="flex min-h-20 items-center gap-3 rounded-full border border-white/10 bg-[#171719] px-3" dir="ltr">
          <button
            aria-label={strings.cancelRecording}
            className="grid size-11 shrink-0 place-items-center rounded-full bg-white/[0.04] text-white/80 transition hover:bg-white/[0.08] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50 disabled:opacity-40"
            disabled={voiceState === "transcribing"}
            onClick={onCancelVoice}
            type="button"
          >
            <Icon>
              <path d="m7 7 10 10M17 7 7 17" stroke="currentColor" strokeLinecap="round" strokeWidth="2" />
            </Icon>
          </button>
          <div aria-hidden="true" className="flex min-w-0 flex-1 items-center justify-center gap-1">
            {[12, 24, 16, 32, 22, 28, 14, 20, 10].map((height, index) => (
              <span
                className={`w-0.5 rounded-full ${voiceState === "transcribing" ? "bg-white/35" : "bg-[#63d7a6]"}`}
                key={index}
                style={{ height }}
              />
            ))}
          </div>
          <span aria-live="polite" className="min-w-12 text-center text-sm tabular-nums text-white/80">
            {voiceState === "recording" ? formatElapsed(elapsedSeconds) : strings.transcribing}
          </span>
          <button
            aria-label={strings.stopRecording}
            className="grid size-11 shrink-0 place-items-center rounded-full bg-[#63d7a6] text-[#102b21] transition hover:bg-[#77e2b5] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50 disabled:opacity-45"
            disabled={voiceState !== "recording"}
            onClick={onStopVoice}
            type="button"
          >
            <span aria-hidden="true" className="size-4 rounded-[4px] bg-current" />
          </button>
        </div>
      ) : (
        <form
          className="rounded-[1.7rem] border border-white/10 bg-[#171719] px-3 pb-2.5 pt-3"
          onSubmit={submit}
        >
          {!sending && attachments.length > 0 ? (
            <div className="mb-2 flex flex-wrap justify-end gap-2" dir="ltr">
              {attachments.map((attachment) => (
                <div className="relative size-16 overflow-hidden rounded-2xl" key={attachment.id}>
                  <img
                    alt={strings.attachedImageAlt}
                    className="size-full object-cover"
                    src={attachment.previewUrl}
                  />
                  <button
                    aria-label={strings.removeImage}
                    className="absolute right-1 top-1 grid size-6 place-items-center rounded-full bg-black/70 text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50"
                    onClick={() => onRemoveAttachment(attachment.id)}
                    type="button"
                  >
                    <Icon>
                      <path d="m7 7 10 10M17 7 7 17" stroke="currentColor" strokeLinecap="round" strokeWidth="2" />
                    </Icon>
                  </button>
                </div>
              ))}
            </div>
          ) : null}
          <textarea
            aria-label={strings.composerPlaceholder}
            className="max-h-36 min-h-12 w-full resize-none bg-transparent px-2 py-1 text-base leading-7 text-white outline-none placeholder:text-white/40 disabled:opacity-70"
            disabled={sending}
            onChange={(event) => onDraftChange(event.currentTarget.value)}
            placeholder={strings.composerPlaceholder}
            rows={1}
            value={sending ? "" : draft}
          />
          <div className="mt-2 flex items-center justify-between" dir="ltr">
            <button
              aria-label={strings.attachImage}
              className="grid size-11 place-items-center rounded-full bg-white/[0.04] text-white/75 transition hover:bg-white/[0.08] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50 disabled:opacity-40"
              disabled={sending}
              onClick={() => fileInputRef.current?.click()}
              type="button"
            >
              <Icon>
                <path d="M12 5v14M5 12h14" stroke="currentColor" strokeLinecap="round" strokeWidth="2" />
              </Icon>
            </button>
            <input
              accept="image/*"
              className="hidden"
              multiple
              onChange={chooseFiles}
              ref={fileInputRef}
              type="file"
            />
            {sending ? (
              <button
                aria-label={strings.stop}
                className="grid size-11 place-items-center rounded-full bg-[#63d7a6] text-[#102b21] transition hover:bg-[#77e2b5] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50"
                onClick={onStop}
                type="button"
              >
                <span aria-hidden="true" className="size-4 rounded-[4px] bg-current" />
              </button>
            ) : hasContent ? (
              <button
                aria-label={strings.send}
                className="grid size-11 place-items-center rounded-full bg-[#63d7a6] text-[#102b21] transition hover:bg-[#77e2b5] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50"
                type="submit"
              >
                <Icon>
                  <path d="M12 19V5m0 0-6 6m6-6 6 6" stroke="currentColor" strokeLinecap="round" strokeLinejoin="round" strokeWidth="2" />
                </Icon>
              </button>
            ) : (
              <button
                aria-label={strings.recordVoice}
                className="grid size-11 place-items-center rounded-full bg-white/[0.04] text-white/75 transition hover:bg-white/[0.08] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50"
                onClick={onStartVoice}
                type="button"
              >
                <Icon>
                  <rect height="10" rx="5" stroke="currentColor" strokeWidth="2" width="6" x="9" y="4" />
                  <path d="M6 11a6 6 0 0 0 12 0M12 17v3M9 20h6" stroke="currentColor" strokeLinecap="round" strokeWidth="2" />
                </Icon>
              </button>
            )}
          </div>
        </form>
      )}
    </div>
  );
}
