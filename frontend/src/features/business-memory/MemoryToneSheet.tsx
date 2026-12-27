import { useEffect, useRef, useState } from "react";

import type {
  Personalization,
  UpdatePersonalizationInput
} from "@/api/businessMemory";
import { ActionButton } from "@/shared/ActionButton";

import type { BusinessMemoryStrings } from "./businessMemoryStrings";

type ChannelDraft = {
  responsePolicy: string;
  toneKey: string;
  allowedCapabilities: string[];
};

function sameCapabilities(left: string[], right: string[]) {
  if (left.length !== right.length) return false;
  const sortedLeft = [...left].sort();
  const sortedRight = [...right].sort();
  return sortedLeft.every((value, index) => value === sortedRight[index]);
}

function buildInitialChannels(personalization: Personalization) {
  return Object.fromEntries(personalization.channels.map((channel) => [
    channel.channelKey,
    {
      responsePolicy: channel.responsePolicy ?? "",
      toneKey: channel.toneKey ?? "",
      allowedCapabilities: channel.allowedCapabilities
    } satisfies ChannelDraft
  ]));
}

function buildInitialNodes(personalization: Personalization) {
  return Object.fromEntries(personalization.nodeInstructions.map((node) => [
    node.nodeKey,
    node.overrideText ?? ""
  ]));
}

type MemoryToneSheetProps = {
  open: boolean;
  personalization: Personalization | undefined;
  strings: BusinessMemoryStrings;
  saving: boolean;
  error: string | undefined;
  direction: "rtl" | "ltr";
  onSave: (input: UpdatePersonalizationInput) => Promise<boolean>;
  onClose: () => void;
};

export function MemoryToneSheet(props: MemoryToneSheetProps) {
  if (!props.open) return null;
  return (
    <MemoryToneSheetDialog
      key={props.personalization ? "ready" : "loading"}
      {...props}
    />
  );
}

function MemoryToneSheetDialog({
  personalization,
  strings,
  saving,
  error,
  direction,
  onSave,
  onClose
}: Omit<MemoryToneSheetProps, "open">) {
  const sheetRef = useRef<HTMLElement | null>(null);
  const onCloseRef = useRef(onClose);
  const initialToneKey = personalization?.toneKey ?? "match";
  const [responseInstruction, setResponseInstruction] = useState(personalization?.responseInstruction ?? "");
  const [toneKey, setToneKey] = useState(initialToneKey);
  const [toneText, setToneText] = useState(
    personalization?.tones.find((tone) => tone.key === initialToneKey)?.text ?? ""
  );
  const [warmth, setWarmth] = useState(personalization?.warmth ?? "");
  const [enthusiasm, setEnthusiasm] = useState(personalization?.enthusiasm ?? "");
  const [headersAndLists, setHeadersAndLists] = useState(personalization?.headersAndLists ?? "");
  const [emoji, setEmoji] = useState(personalization?.emoji ?? "");
  const [channels, setChannels] = useState<Record<string, ChannelDraft>>(() =>
    personalization ? buildInitialChannels(personalization) : {}
  );
  const [nodes, setNodes] = useState<Record<string, string>>(() =>
    personalization ? buildInitialNodes(personalization) : {}
  );

  useEffect(() => {
    onCloseRef.current = onClose;
  }, [onClose]);

  useEffect(() => {
    function handleKey(event: KeyboardEvent) {
      if (event.key === "Escape") onCloseRef.current();
    }
    document.addEventListener("keydown", handleKey);
    sheetRef.current?.querySelector<HTMLButtonElement>('[aria-checked="true"]')?.focus();
    return () => document.removeEventListener("keydown", handleKey);
  }, []);

  const titleId = "business-memory-tone-title";

  function selectTone(nextToneKey: string) {
    setToneKey(nextToneKey);
    setToneText(personalization?.tones.find((tone) => tone.key === nextToneKey)?.text ?? "");
  }

  function toggleCapability(channelKey: string, capability: string, serverCapabilities: string[]) {
    setChannels((current) => {
      const existing = current[channelKey] ?? {
        responsePolicy: "",
        toneKey: "",
        allowedCapabilities: serverCapabilities
      };
      const selected = existing.allowedCapabilities.includes(capability)
        ? existing.allowedCapabilities.filter((item) => item !== capability)
        : [...existing.allowedCapabilities, capability];
      return {
        ...current,
        [channelKey]: { ...existing, allowedCapabilities: selected }
      };
    });
  }

  function updateChannel(channelKey: string, patch: Partial<ChannelDraft>) {
    setChannels((current) => ({
      ...current,
      [channelKey]: {
        responsePolicy: current[channelKey]?.responsePolicy ?? "",
        toneKey: current[channelKey]?.toneKey ?? "",
        allowedCapabilities: current[channelKey]?.allowedCapabilities ?? [],
        ...patch
      }
    }));
  }

  function buildPatch(current: Personalization): UpdatePersonalizationInput {
    const input: UpdatePersonalizationInput = {};
    if (responseInstruction.trim() !== (current.responseInstruction ?? "").trim()) {
      input.responseInstruction = responseInstruction.trim();
    }
    if (toneKey !== current.toneKey) {
      input.toneKey = toneKey;
    }
    const selectedToneText = current.tones.find((tone) => tone.key === toneKey)?.text ?? "";
    if (toneText.trim() !== selectedToneText.trim()) {
      input.toneText = toneText.trim();
    }
    if (warmth.trim() !== (current.warmth ?? "").trim()) {
      input.warmth = warmth.trim();
    }
    if (enthusiasm.trim() !== (current.enthusiasm ?? "").trim()) {
      input.enthusiasm = enthusiasm.trim();
    }
    if (headersAndLists.trim() !== (current.headersAndLists ?? "").trim()) {
      input.headersAndLists = headersAndLists.trim();
    }
    if (emoji.trim() !== (current.emoji ?? "").trim()) {
      input.emoji = emoji.trim();
    }

    const channelPatches: NonNullable<UpdatePersonalizationInput["channels"]> = [];
    for (const channel of current.channels) {
      const draft = channels[channel.channelKey];
      if (!draft) continue;
      const patch: NonNullable<UpdatePersonalizationInput["channels"]>[number] = {
        channelKey: channel.channelKey
      };
      if (draft.responsePolicy.trim() !== (channel.responsePolicy ?? "").trim()) {
        patch.responsePolicy = draft.responsePolicy.trim();
      }
      if (draft.toneKey !== (channel.toneKey ?? "")) {
        patch.toneKey = draft.toneKey || null;
      }
      if (!sameCapabilities(draft.allowedCapabilities, channel.allowedCapabilities)) {
        patch.allowedCapabilities = draft.allowedCapabilities;
      }
      if (Object.keys(patch).length > 1) {
        channelPatches.push(patch);
      }
    }
    if (channelPatches.length > 0) {
      input.channels = channelPatches;
    }

    const nodePatches: NonNullable<UpdatePersonalizationInput["nodeInstructions"]> = [];
    for (const node of current.nodeInstructions) {
      const draft = nodes[node.nodeKey] ?? "";
      if (draft.trim() !== (node.overrideText ?? "").trim()) {
        nodePatches.push({ nodeKey: node.nodeKey, text: draft.trim() });
      }
    }
    if (nodePatches.length > 0) {
      input.nodeInstructions = nodePatches;
    }
    return input;
  }

  async function save() {
    if (!personalization) return;
    const patch = buildPatch(personalization);
    if (Object.keys(patch).length === 0) {
      onClose();
      return;
    }
    const saved = await onSave(patch);
    if (saved) onClose();
  }

  const fieldClass = "w-full rounded-2xl border border-white/10 bg-white/[0.04] px-3 py-2 text-sm text-white placeholder:text-white/30 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50";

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
        className="absolute inset-x-0 bottom-0 mx-auto max-h-[88dvh] w-full max-w-[430px] overflow-y-auto rounded-t-[2rem] border border-white/10 bg-[#18181b] px-4 pb-8 pt-3 text-white shadow-2xl"
        ref={sheetRef}
        role="dialog"
      >
        <div aria-hidden="true" className="mx-auto mb-5 h-1 w-14 rounded-full bg-white/20" />
        <h2 className="mb-4 text-xl font-semibold" id={titleId}>{strings.toneTitle}</h2>
        {!personalization ? (
          <p className="text-sm text-white/50">{strings.personalizationSaving}</p>
        ) : (
          <div className="space-y-5">
            <div aria-label={strings.toneTitle} className="space-y-1" role="radiogroup">
              {personalization.tones.map((option) => {
                const selected = option.key === toneKey;
                return (
                  <button
                    aria-checked={selected}
                    className={`flex w-full items-center justify-between rounded-2xl px-4 py-3 text-start text-lg transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#63d7a6]/50 ${selected ? "bg-white/[0.06]" : "hover:bg-white/[0.04]"}`}
                    disabled={saving}
                    key={option.key}
                    onClick={() => selectTone(option.key)}
                    role="radio"
                    type="button"
                  >
                    <span>{strings.tones[option.key] ?? option.displayNameFa}</span>
                    {selected ? (
                      <svg aria-hidden="true" className="size-5 text-[#63d7a6]" fill="none" viewBox="0 0 24 24">
                        <path d="m5 12.5 4.2 4.2L19 7" stroke="currentColor" strokeLinecap="round" strokeLinejoin="round" strokeWidth="2.2" />
                      </svg>
                    ) : null}
                  </button>
                );
              })}
            </div>

            <label className="block space-y-1">
              <span className="text-sm text-white/70">{strings.personalizationToneText}</span>
              <textarea
                className={fieldClass}
                disabled={saving}
                onChange={(event) => setToneText(event.target.value)}
                rows={3}
                value={toneText}
              />
            </label>

            <label className="block space-y-1">
              <span className="text-sm text-white/70">{strings.personalizationResponseInstruction}</span>
              <textarea
                className={fieldClass}
                disabled={saving}
                onChange={(event) => setResponseInstruction(event.target.value)}
                placeholder={strings.personalizationResponseInstructionHint}
                rows={3}
                value={responseInstruction}
              />
            </label>

            <div className="grid grid-cols-2 gap-3">
              <label className="block space-y-1">
                <span className="text-sm text-white/70">{strings.personalizationWarmth}</span>
                <input className={fieldClass} disabled={saving} onChange={(event) => setWarmth(event.target.value)} value={warmth} />
              </label>
              <label className="block space-y-1">
                <span className="text-sm text-white/70">{strings.personalizationEnthusiasm}</span>
                <input className={fieldClass} disabled={saving} onChange={(event) => setEnthusiasm(event.target.value)} value={enthusiasm} />
              </label>
              <label className="block space-y-1">
                <span className="text-sm text-white/70">{strings.personalizationHeadersAndLists}</span>
                <input className={fieldClass} disabled={saving} onChange={(event) => setHeadersAndLists(event.target.value)} value={headersAndLists} />
              </label>
              <label className="block space-y-1">
                <span className="text-sm text-white/70">{strings.personalizationEmoji}</span>
                <input className={fieldClass} disabled={saving} onChange={(event) => setEmoji(event.target.value)} value={emoji} />
              </label>
            </div>

            <div className="space-y-4">
              <h3 className="text-base font-semibold">{strings.personalizationChannels}</h3>
              {personalization.channels.map((channel) => {
                const draft = channels[channel.channelKey] ?? {
                  responsePolicy: "",
                  toneKey: "",
                  allowedCapabilities: channel.allowedCapabilities
                };
                return (
                  <div className="space-y-3 rounded-2xl border border-white/10 p-3" key={channel.channelKey}>
                    <div className="text-sm font-medium">
                      {strings.channels[channel.channelKey] ?? channel.channelKey}
                    </div>
                    <label className="block space-y-1">
                      <span className="text-xs text-white/60">{strings.personalizationChannelTone}</span>
                      <select
                        className={fieldClass}
                        disabled={saving}
                        onChange={(event) => updateChannel(channel.channelKey, { toneKey: event.target.value })}
                        value={draft.toneKey}
                      >
                        <option value="">{strings.personalizationInherit}</option>
                        {personalization.tones.map((tone) => (
                          <option key={tone.key} value={tone.key}>
                            {strings.tones[tone.key] ?? tone.displayNameFa}
                          </option>
                        ))}
                      </select>
                    </label>
                    <div className="space-y-1">
                      <span className="text-xs text-white/60">{strings.personalizationCapabilities}</span>
                      <div className="flex flex-wrap gap-2">
                        {channel.serverCapabilities.map((capability) => {
                          const selected = draft.allowedCapabilities.includes(capability);
                          return (
                            <button
                              aria-pressed={selected}
                              className={`rounded-full border px-3 py-1 text-xs transition ${selected ? "border-[#63d7a6]/60 bg-[#63d7a6]/15 text-[#a9f0d1]" : "border-white/15 text-white/60"}`}
                              disabled={saving}
                              key={capability}
                              onClick={() => toggleCapability(channel.channelKey, capability, channel.serverCapabilities)}
                              type="button"
                            >
                              {strings.capabilities[capability] ?? capability}
                            </button>
                          );
                        })}
                      </div>
                    </div>
                    <label className="block space-y-1">
                      <span className="text-xs text-white/60">{strings.personalizationChannelPolicy}</span>
                      <textarea
                        className={fieldClass}
                        disabled={saving}
                        onChange={(event) => updateChannel(channel.channelKey, { responsePolicy: event.target.value })}
                        rows={3}
                        value={draft.responsePolicy}
                      />
                    </label>
                  </div>
                );
              })}
            </div>

            <div className="space-y-3">
              <h3 className="text-base font-semibold">{strings.personalizationNodeInstructions}</h3>
              {personalization.nodeInstructions.map((node) => (
                <label className="block space-y-1" key={node.nodeKey}>
                  <span className="text-sm text-white/70">{strings.nodes[node.nodeKey] ?? node.displayNameFa}</span>
                  <textarea
                    className={fieldClass}
                    disabled={saving}
                    onChange={(event) => setNodes((current) => ({ ...current, [node.nodeKey]: event.target.value }))}
                    placeholder={strings.personalizationNodePlaceholder}
                    rows={2}
                    value={nodes[node.nodeKey] ?? ""}
                  />
                  <details className="text-xs text-white/40">
                    <summary className="cursor-pointer">{node.displayNameFa}</summary>
                    <p className="mt-1 whitespace-pre-wrap leading-5">{node.defaultText}</p>
                  </details>
                </label>
              ))}
            </div>

            {error ? <p className="text-sm text-danger" role="alert">{error}</p> : null}
            <div className="flex justify-end">
              <ActionButton disabled={saving} onClick={() => void save()} type="button">
                {saving ? strings.personalizationSaving : strings.personalizationSave}
              </ActionButton>
            </div>
          </div>
        )}
      </section>
    </div>
  );
}
