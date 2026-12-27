import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useRef, useState, type FormEvent } from "react";

import {
  handoffsQueryKey,
  replyHandoff,
  resumeHandoff,
  type HandoffItem
} from "@/api/handoffs";
import { getErrorMessage } from "@/api/errors";
import { useHandoffs, useSession } from "@/api/queries";
import { signedInGate } from "@/features/session/routeState";
import { readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingIndicator, LoadingScreen } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";

import {
  getHandoffsStrings,
  readHandoffsLocale,
  type HandoffsStrings
} from "./handoffsStrings";

function formatHandedOffAt(locale: string, value: string) {
  const instant = new Date(value);
  if (Number.isNaN(instant.getTime())) return value;
  try {
    return new Intl.DateTimeFormat(locale === "fa" ? "fa-IR" : "en-US", {
      dateStyle: "medium",
      timeStyle: "short"
    }).format(instant);
  } catch {
    return value;
  }
}

function channelLabel(item: HandoffItem, strings: HandoffsStrings) {
  if (item.interactionType === "dm") return strings.channels.dm;
  if (item.interactionType === "comment") return strings.channels.comment;
  return strings.channels.other;
}

function createRequestId() {
  return crypto.randomUUID();
}

export default function HandoffsPage() {
  const session = useSession();
  const sessionState = readSessionState(session);
  const locale = readHandoffsLocale();
  const strings = getHandoffsStrings(locale);
  const signedIn = sessionState === "signed_in";
  const handoffs = useHandoffs(signedIn);
  const queryClient = useQueryClient();
  const [drafts, setDrafts] = useState<Record<string, string>>({});
  const [localError, setLocalError] = useState<unknown>(null);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const attempts = useRef(new Map<string, { fingerprint: string; requestId: string }>());

  const reply = useMutation({
    mutationFn: replyHandoff,
    onSuccess: (result, input) => {
      if (!result.sent) {
        setLocalError(strings.replyFailed);
        return;
      }
      setLocalError(null);
      setStatusMessage(strings.replySent);
      setDrafts((current) => {
        const next = { ...current };
        delete next[input.conversationId];
        return next;
      });
      attempts.current.delete(input.conversationId);
      void queryClient.invalidateQueries({ queryKey: handoffsQueryKey });
    },
    onError: (cause) => {
      setStatusMessage(null);
      setLocalError(getErrorMessage(cause, strings.genericError));
    }
  });

  const resume = useMutation({
    mutationFn: resumeHandoff,
    onSuccess: (_, conversationId) => {
      setLocalError(null);
      setStatusMessage(strings.resumed);
      setDrafts((current) => {
        const next = { ...current };
        delete next[conversationId];
        return next;
      });
      attempts.current.delete(conversationId);
      void queryClient.invalidateQueries({ queryKey: handoffsQueryKey });
    },
    onError: (cause) => {
      setStatusMessage(null);
      setLocalError(getErrorMessage(cause, strings.genericError));
    }
  });

  const gate = signedInGate(sessionState);
  if (gate) return gate ?? <LoadingScreen />;

  function submitReply(event: FormEvent<HTMLFormElement>, item: HandoffItem) {
    event.preventDefault();
    const text = (drafts[item.conversationId] ?? "").trim();
    if (!text) return;
    const previous = attempts.current.get(item.conversationId);
    const requestId = previous?.fingerprint === text
      ? previous.requestId
      : createRequestId();
    attempts.current.set(item.conversationId, { fingerprint: text, requestId });
    setLocalError(null);
    setStatusMessage(null);
    reply.mutate({ conversationId: item.conversationId, requestId, text });
  }

  const displayedError = localError ?? handoffs.error;

  return (
    <ProductShell>
      <div className="mx-auto max-w-2xl space-y-6" dir={locale === "fa" ? "rtl" : "ltr"}>
        <header className="flex items-center justify-between gap-4">
          <div>
            <p className="text-sm font-semibold tracking-[0.18em] text-accent">VITREUM</p>
            <h1 className="mt-2 text-3xl font-semibold tracking-tight">{strings.title}</h1>
          </div>
          <ActionButton
            disabled={handoffs.isFetching}
            onClick={() => void handoffs.refetch()}
            quiet
          >
            {strings.refresh}
          </ActionButton>
        </header>

        <p className="vitreum-inset rounded-2xl p-4 text-sm leading-6 text-foreground/75">
          {strings.directReplyNotice}
        </p>

        {displayedError ? (
          <p className="text-sm text-danger" role="alert">
            {getErrorMessage(
              displayedError,
              displayedError === handoffs.error ? strings.loadError : strings.genericError
            )}
          </p>
        ) : null}
        {statusMessage ? (
          <p className="vitreum-inset rounded-2xl p-4 text-sm leading-6" role="status">
            {statusMessage}
          </p>
        ) : null}

        {handoffs.isPending ? (
          <div className="flex min-h-40 items-center justify-center" role="status">
            <LoadingIndicator message={strings.loading} />
          </div>
        ) : handoffs.isError ? (
          <div className="vitreum-inset space-y-3 rounded-2xl p-4">
            <p className="text-sm text-danger">{strings.loadError}</p>
            <ActionButton onClick={() => void handoffs.refetch()} quiet>
              {strings.retry}
            </ActionButton>
          </div>
        ) : (handoffs.data ?? []).length === 0 ? (
          <p className="vitreum-inset rounded-2xl p-4 text-sm leading-6 text-foreground/75">
            {strings.empty}
          </p>
        ) : (
          <div className="space-y-4">
            {(handoffs.data ?? []).map((item) => {
              const replyBusy = reply.isPending && reply.variables?.conversationId === item.conversationId;
              const resumeBusy = resume.isPending && resume.variables === item.conversationId;
              const draft = drafts[item.conversationId] ?? "";
              const inputId = `handoff-reply-${item.conversationId}`;
              return (
                <SurfaceCard key={item.conversationId}>
                  <SurfaceCard.Content className="space-y-4 p-4">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div>
                        <h2 className="text-base font-semibold">{channelLabel(item, strings)}</h2>
                        <p className="mt-1 text-xs text-foreground/60">
                          {strings.contactLabel}: <span dir="ltr">{item.contactId}</span>
                        </p>
                      </div>
                      <p className="text-xs text-foreground/55">
                        {strings.handedOffLabel}: {formatHandedOffAt(locale, item.handedOffAt)}
                      </p>
                    </div>

                    <div>
                      <p className="text-xs font-medium uppercase tracking-wide text-foreground/55">
                        {strings.reasonLabel}
                      </p>
                      <p className="mt-1 whitespace-pre-line text-sm leading-6">{item.reason}</p>
                    </div>

                    {item.latestCustomerMessage ? (
                      <div className="rounded-xl border border-white/10 bg-white/[0.04] p-3">
                        <p className="text-xs font-medium text-foreground/55">
                          {strings.latestMessageLabel}
                        </p>
                        <p className="mt-1 whitespace-pre-line text-sm leading-6">
                          {item.latestCustomerMessage}
                        </p>
                      </div>
                    ) : null}

                    <form className="space-y-3" onSubmit={(event) => submitReply(event, item)}>
                      <label className="block text-sm font-medium" htmlFor={inputId}>
                        {strings.replyLabel}
                      </label>
                      <textarea
                        className="vitreum-field min-h-24 w-full resize-y"
                        disabled={replyBusy || resumeBusy}
                        id={inputId}
                        onChange={(event) => setDrafts((current) => ({
                          ...current,
                          [item.conversationId]: event.target.value
                        }))}
                        placeholder={strings.replyPlaceholder}
                        value={draft}
                      />
                      <div className="flex flex-wrap items-center justify-between gap-3">
                        <ActionButton
                          disabled={replyBusy || resumeBusy || !draft.trim()}
                          type="submit"
                        >
                          {replyBusy ? strings.sending : strings.send}
                        </ActionButton>
                        <ActionButton
                          disabled={replyBusy || resumeBusy}
                          onClick={() => {
                            setLocalError(null);
                            setStatusMessage(null);
                            resume.mutate(item.conversationId);
                          }}
                          quiet
                        >
                          {resumeBusy ? strings.resuming : strings.resume}
                        </ActionButton>
                      </div>
                    </form>
                  </SurfaceCard.Content>
                </SurfaceCard>
              );
            })}
          </div>
        )}
      </div>
    </ProductShell>
  );
}
