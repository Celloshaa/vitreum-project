import { useState } from "react";

import { useSession } from "@/api/queries";
import { signedInGate } from "@/features/session/routeState";
import { readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingIndicator } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";

import { MemoryChat } from "./MemoryChat";
import { MemoryComposer } from "./MemoryComposer";
import { MemoryItems } from "./MemoryItems";
import { MemoryToneSheet } from "./MemoryToneSheet";
import {
  getBusinessMemoryStrings,
  readBusinessMemoryLocale
} from "./businessMemoryStrings";
import { useBusinessMemory, useVoiceCapture } from "./useBusinessMemory";

type MemoryTab = "chat" | "memory";

export default function BusinessMemoryPage() {
  const session = useSession();
  const sessionState = readSessionState(session);
  const locale = readBusinessMemoryLocale();
  const strings = getBusinessMemoryStrings(locale);
  const memory = useBusinessMemory(sessionState === "signed_in", strings);
  const [tab, setTab] = useState<MemoryTab>("chat");
  const [toneOpen, setToneOpen] = useState(false);
  const voice = useVoiceCapture(strings, memory.sending, (text) => {
    memory.clearSendError();
    memory.setDraft((current) => current.trim() ? `${current.trim()}\n${text}` : text);
  });

  const gate = signedInGate(sessionState);
  if (gate) return gate;

  const switchingDisabled = memory.sending || voice.state !== "idle";

  return (
    <ProductShell onAssistantTone={() => {
      memory.clearPersonalizationError();
      setToneOpen(true);
    }}>
      <div
        className="mx-auto flex min-h-[calc(100dvh-9rem)] max-w-[430px] flex-col overflow-hidden bg-[#08080a] text-white shadow-2xl sm:rounded-[2rem] sm:border sm:border-white/10"
        dir={locale === "fa" ? "rtl" : "ltr"}
      >
        <header className="flex shrink-0 items-center justify-center px-3 py-3">
          <div
            aria-label={strings.panelLabel}
            className="inline-flex rounded-full border border-white/10 bg-[#111113] p-1"
            role="tablist"
          >
            <button
              aria-selected={tab === "chat"}
              className={`rounded-full px-5 py-2 text-sm transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50 disabled:opacity-50 ${tab === "chat" ? "bg-[#252528] text-white" : "text-white/45 hover:text-white/70"}`}
              disabled={switchingDisabled}
              onClick={() => setTab("chat")}
              role="tab"
              type="button"
            >
              {strings.tabs.chat}
            </button>
            <button
              aria-selected={tab === "memory"}
              className={`rounded-full px-5 py-2 text-sm transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50 disabled:opacity-50 ${tab === "memory" ? "bg-[#252528] text-white" : "text-white/45 hover:text-white/70"}`}
              disabled={switchingDisabled}
              onClick={() => setTab("memory")}
              role="tab"
              type="button"
            >
              {strings.tabs.memory}
            </button>
          </div>
        </header>

        {tab === "memory" ? (
          <MemoryItems
            error={memory.items.isError}
            items={memory.items.data ?? []}
            onRetry={() => void memory.items.refetch()}
            pending={memory.items.isPending}
            strings={strings}
          />
        ) : memory.conversation.isPending ? (
          <div className="flex flex-1 items-center justify-center" role="status">
            <LoadingIndicator message={`${strings.tabs.chat}…`} />
          </div>
        ) : memory.conversation.isError ? (
          <div className="flex flex-1 flex-col items-center justify-center gap-3 px-6 text-center">
            <p className="text-sm leading-6 text-danger" role="alert">{strings.errors.generic}</p>
            <ActionButton quiet onClick={() => void memory.conversation.refetch()}>{strings.tryAgain}</ActionButton>
          </div>
        ) : (
          <>
            <MemoryChat
              pending={memory.pendingMessage}
              strings={strings}
              turnErrorText={memory.turnErrorText}
              turns={memory.conversation.data?.turns ?? []}
            />
            <MemoryComposer
              attachments={memory.attachments}
              draft={memory.draft}
              elapsedSeconds={voice.elapsedSeconds}
              onAddImages={memory.addImages}
              onCancelVoice={() => {
                voice.clearError();
                voice.cancel();
              }}
              onDraftChange={(value) => {
                memory.clearSendError();
                memory.setDraft(value);
              }}
              onRemoveAttachment={memory.removeAttachment}
              onStartVoice={() => {
                memory.clearSendError();
                voice.clearError();
                void voice.start();
              }}
              onStop={memory.stopSending}
              onStopVoice={voice.stop}
              onSubmit={() => void memory.submit()}
              sendError={memory.sendError}
              sending={memory.sending}
              strings={strings}
              voiceError={voice.error}
              voiceState={voice.state}
            />
          </>
        )}
      </div>
      <MemoryToneSheet
        direction={locale === "fa" ? "rtl" : "ltr"}
        error={memory.personalizationError}
        onClose={() => setToneOpen(false)}
        onSave={memory.savePersonalization}
        open={toneOpen}
        personalization={memory.personalization.data}
        saving={memory.personalizationSaving}
        strings={strings}
      />
    </ProductShell>
  );
}
