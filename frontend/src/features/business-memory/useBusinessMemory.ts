import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import {
  getBusinessMemoryConversation,
  getBusinessMemoryItems,
  getPersonalization,
  businessMemoryQueryKey,
  personalizationQueryKey,
  sendBusinessMemoryMessage,
  transcribeBusinessMemoryAudio,
  updatePersonalization,
  type BusinessMemoryConversation,
  type BusinessMemoryMessageResult,
  type BusinessMemoryTurn,
  type UpdatePersonalizationInput
} from "@/api/businessMemory";
import { AppError } from "@/api/errors";
import {
  requestErrorText,
  storedTurnErrorText,
  type BusinessMemoryStrings
} from "./businessMemoryStrings";

const conversationQueryKey = [...businessMemoryQueryKey, "conversation"] as const;
const itemsQueryKey = [...businessMemoryQueryKey, "items"] as const;

export type ComposerAttachment = {
  id: string;
  file: File;
  previewUrl: string;
};

export type PendingMemoryMessage = {
  clientMessageId: string;
  text: string;
  images: ComposerAttachment[];
};

type ReconcileResult =
  | { checked: true; turn: BusinessMemoryTurn | null }
  | { checked: false };

function mergeTurn(
  current: BusinessMemoryConversation | undefined,
  result: BusinessMemoryMessageResult
): BusinessMemoryConversation {
  const turns = current?.turns ?? [];
  const index = turns.findIndex((turn) => turn.clientMessageId === result.turn.clientMessageId);
  const next = index >= 0
    ? turns.map((turn, turnIndex) => turnIndex === index ? result.turn : turn)
    : [...turns, result.turn];
  next.sort((left, right) => left.sequence - right.sequence);
  return { head: result.head, turns: next };
}

export function useBusinessMemory(enabled: boolean, strings: BusinessMemoryStrings) {
  const queryClient = useQueryClient();
  const conversation = useQuery({
    queryKey: conversationQueryKey,
    queryFn: ({ signal }) => getBusinessMemoryConversation(signal),
    enabled,
    retry: false,
    staleTime: 0
  });
  const items = useQuery({
    queryKey: itemsQueryKey,
    queryFn: ({ signal }) => getBusinessMemoryItems(signal),
    enabled,
    retry: false,
    staleTime: 0
  });
  const personalization = useQuery({
    queryKey: personalizationQueryKey,
    queryFn: ({ signal }) => getPersonalization(signal),
    enabled,
    retry: false,
    staleTime: 0
  });

  const [draft, setDraft] = useState("");
  const [attachments, setAttachments] = useState<ComposerAttachment[]>([]);
  const attachmentsRef = useRef<ComposerAttachment[]>([]);
  const [sending, setSending] = useState(false);
  const [sendError, setSendError] = useState<string>();
  const [pendingMessage, setPendingMessage] = useState<PendingMemoryMessage | null>(null);
  const [personalizationError, setPersonalizationError] = useState<string>();
  const pendingSubmissionRef = useRef<{ fingerprint: string; clientMessageId: string } | null>(null);
  const sendAbortRef = useRef<AbortController | null>(null);

  useEffect(() => {
    attachmentsRef.current = attachments;
  }, [attachments]);

  useEffect(() => () => {
    for (const attachment of attachmentsRef.current) URL.revokeObjectURL(attachment.previewUrl);
    sendAbortRef.current?.abort();
  }, []);

  const send = useMutation({
    mutationFn: (input: {
      clientMessageId: string;
      observedHead: number;
      text: string;
      images: File[];
      signal: AbortSignal;
    }) => sendBusinessMemoryMessage(input, input.signal),
    retry: false
  });
  const personalizationUpdate = useMutation({
    mutationFn: (input: UpdatePersonalizationInput) => updatePersonalization(input),
    retry: false,
    onSuccess: (committed) => {
      queryClient.setQueryData(personalizationQueryKey, committed);
    }
  });

  function addImages(files: File[]) {
    if (files.length === 0) return;
    setSendError(undefined);
    const images = files.filter((file) => file.type.startsWith("image/"));
    if (images.length !== files.length) setSendError(strings.errors.imageType);
    if (images.length === 0) return;
    const next = images.map((file) => ({
      id: crypto.randomUUID(),
      file,
      previewUrl: URL.createObjectURL(file)
    }));
    setAttachments((current) => [...current, ...next]);
  }

  function removeAttachment(id: string) {
    setAttachments((current) => {
      const removed = current.find((attachment) => attachment.id === id);
      if (removed) URL.revokeObjectURL(removed.previewUrl);
      return current.filter((attachment) => attachment.id !== id);
    });
  }

  function clearComposer(committed: ComposerAttachment[]) {
    for (const attachment of committed) URL.revokeObjectURL(attachment.previewUrl);
    setDraft("");
    setAttachments([]);
  }

  async function reconcile(clientMessageId: string): Promise<ReconcileResult> {
    try {
      const fresh = await getBusinessMemoryConversation();
      queryClient.setQueryData(conversationQueryKey, fresh);
      const turn = fresh.turns.find((item) => item.clientMessageId === clientMessageId) ?? null;
      if (turn?.memoryChanged) await queryClient.invalidateQueries({ queryKey: itemsQueryKey });
      return { checked: true, turn };
    } catch {
      return { checked: false };
    }
  }

  async function submit() {
    const text = draft.trim();
    const committedAttachments = attachments;
    if ((!text && committedAttachments.length === 0) || sending) return;

    setSendError(undefined);
    const fingerprint = JSON.stringify([text, committedAttachments.map((attachment) => attachment.id)]);
    const clientMessageId = pendingSubmissionRef.current?.fingerprint === fingerprint
      ? pendingSubmissionRef.current.clientMessageId
      : crypto.randomUUID();
    pendingSubmissionRef.current = { fingerprint, clientMessageId };

    const controller = new AbortController();
    sendAbortRef.current = controller;
    setSending(true);
    setPendingMessage({ clientMessageId, text, images: committedAttachments });

    try {
      const result = await send.mutateAsync({
        clientMessageId,
        observedHead: conversation.data?.head ?? 0,
        text,
        images: committedAttachments.map((attachment) => attachment.file),
        signal: controller.signal
      });
      queryClient.setQueryData<BusinessMemoryConversation>(
        conversationQueryKey,
        (current) => mergeTurn(current, result)
      );
      if (result.memoryChanged) await queryClient.invalidateQueries({ queryKey: itemsQueryKey });
      pendingSubmissionRef.current = null;
      clearComposer(committedAttachments);
    } catch (cause) {
      const reconciled = await reconcile(clientMessageId);
      if (reconciled.checked && reconciled.turn) {
        pendingSubmissionRef.current = null;
        clearComposer(committedAttachments);
        if (reconciled.turn.errorCode) {
          setSendError(undefined);
        } else if (reconciled.turn.clientMessageId === clientMessageId) {
          setSendError(undefined);
        }
      } else {
        const status = cause instanceof AppError ? cause.status : -1;
        const definiteClientFailure = status >= 400 && status < 500 && status !== 408 && status !== 429;
        if (status === 409 || definiteClientFailure) pendingSubmissionRef.current = null;
        setSendError(cause instanceof AppError && cause.code === "network.request_aborted"
          ? strings.errors.stopped
          : requestErrorText(cause, strings));
      }
    } finally {
      if (sendAbortRef.current === controller) sendAbortRef.current = null;
      setPendingMessage(null);
      setSending(false);
    }
  }

  function stopSending() {
    sendAbortRef.current?.abort();
  }

  async function savePersonalization(input: UpdatePersonalizationInput) {
    setPersonalizationError(undefined);
    try {
      await personalizationUpdate.mutateAsync(input);
      return true;
    } catch (cause) {
      setPersonalizationError(requestErrorText(cause, strings));
      return false;
    }
  }

  return {
    conversation,
    items,
    personalization,
    personalizationSaving: personalizationUpdate.isPending,
    personalizationError,
    savePersonalization,
    clearPersonalizationError: () => setPersonalizationError(undefined),
    draft,
    setDraft,
    attachments,
    addImages,
    removeAttachment,
    sending,
    sendError,
    pendingMessage,
    submit,
    stopSending,
    turnErrorText: (code: string | null) => storedTurnErrorText(code, strings),
    clearSendError: () => setSendError(undefined)
  };
}

export type VoiceCaptureState = "idle" | "recording" | "transcribing";

export function useVoiceCapture(
  strings: BusinessMemoryStrings,
  disabled: boolean,
  onTranscript: (text: string) => void
) {
  const [state, setState] = useState<VoiceCaptureState>("idle");
  const [elapsedSeconds, setElapsedSeconds] = useState(0);
  const [error, setError] = useState<string>();
  const recorderRef = useRef<MediaRecorder | null>(null);
  const streamRef = useRef<MediaStream | null>(null);
  const chunksRef = useRef<Blob[]>([]);
  const timerRef = useRef<number | null>(null);
  const discardRef = useRef(false);
  const startingRef = useRef(false);
  const mountedRef = useRef(true);
  const transcribeAbortRef = useRef<AbortController | null>(null);
  const onTranscriptRef = useRef(onTranscript);

  useEffect(() => {
    onTranscriptRef.current = onTranscript;
  }, [onTranscript]);

  function clearTimer() {
    if (timerRef.current !== null) {
      window.clearInterval(timerRef.current);
      timerRef.current = null;
    }
  }

  function stopStream() {
    for (const track of streamRef.current?.getTracks() ?? []) track.stop();
    streamRef.current = null;
  }

  async function start() {
    if (disabled || state !== "idle" || startingRef.current) return;
    startingRef.current = true;
    setError(undefined);
    if (typeof MediaRecorder === "undefined" || !navigator.mediaDevices?.getUserMedia) {
      setError(strings.errors.recordingUnavailable);
      startingRef.current = false;
      return;
    }

    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      if (!mountedRef.current) {
        for (const track of stream.getTracks()) track.stop();
        return;
      }
      streamRef.current = stream;
      const recorder = new MediaRecorder(stream);
      recorderRef.current = recorder;
      chunksRef.current = [];
      discardRef.current = false;
      recorder.ondataavailable = (event) => {
        if (event.data.size > 0) chunksRef.current.push(event.data);
      };
      recorder.onstop = () => {
        void finish(recorder.mimeType);
      };
      setElapsedSeconds(0);
      timerRef.current = window.setInterval(() => {
        setElapsedSeconds((seconds) => seconds + 1);
      }, 1000);
      recorder.start();
      setState("recording");
    } catch {
      stopStream();
      if (mountedRef.current) {
        setState("idle");
        setError(strings.errors.recordingUnavailable);
      }
    } finally {
      startingRef.current = false;
    }
  }

  function stop() {
    if (state !== "recording") return;
    clearTimer();
    const recorder = recorderRef.current;
    if (recorder && recorder.state !== "inactive") recorder.stop();
  }

  function cancel() {
    discardRef.current = true;
    clearTimer();
    const recorder = recorderRef.current;
    if (recorder && recorder.state !== "inactive") {
      recorder.onstop = null;
      recorder.stop();
    }
    recorderRef.current = null;
    chunksRef.current = [];
    stopStream();
    setElapsedSeconds(0);
    setState("idle");
  }

  async function finish(mimeType: string) {
    clearTimer();
    const blob = new Blob(chunksRef.current, { type: mimeType || "audio/webm" });
    chunksRef.current = [];
    recorderRef.current = null;
    stopStream();
    setElapsedSeconds(0);

    if (discardRef.current || blob.size === 0) {
      discardRef.current = false;
      if (mountedRef.current) setState("idle");
      return;
    }

    setState("transcribing");
    const controller = new AbortController();
    transcribeAbortRef.current = controller;
    try {
      const text = await transcribeBusinessMemoryAudio(
        blob,
        `business-memory-${Date.now()}.webm`,
        controller.signal
      );
      if (text) onTranscriptRef.current(text);
      else setError(strings.errors.transcriptionFailed);
    } catch (cause) {
      if (!controller.signal.aborted) setError(requestErrorText(cause, strings));
    } finally {
      if (transcribeAbortRef.current === controller) transcribeAbortRef.current = null;
      setState("idle");
    }
  }

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      discardRef.current = true;
      if (timerRef.current !== null) window.clearInterval(timerRef.current);
      const recorder = recorderRef.current;
      if (recorder && recorder.state !== "inactive") {
        recorder.onstop = null;
        recorder.stop();
      }
      for (const track of streamRef.current?.getTracks() ?? []) track.stop();
      transcribeAbortRef.current?.abort();
    };
  }, []);

  return { state, elapsedSeconds, error, start, stop, cancel, clearError: () => setError(undefined) };
}
