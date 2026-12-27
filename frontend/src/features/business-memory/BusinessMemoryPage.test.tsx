import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AppError } from "@/api/errors";

import BusinessMemoryPage from "./BusinessMemoryPage";

type MemoryMedia = { mediaId: string; contentType: string };
type MemoryTurn = {
  clientMessageId: string;
  sequence: number;
  createdAt: string;
  text: string | null;
  images: MemoryMedia[];
  reply: string | null;
  errorCode: string | null;
  memoryChanged: boolean;
};
type MemoryConversation = { head: number; turns: MemoryTurn[] };
type MemoryMessageResult = { head: number; turn: MemoryTurn; memoryChanged: boolean };
type SendInput = {
  clientMessageId: string;
  observedHead: number;
  text: string;
  images: File[];
  signal: AbortSignal;
};
type MessageOptions = {
  reply?: string | null;
  errorCode?: string | null;
  memoryChanged?: boolean;
  images?: MemoryMedia[];
  sequence?: number;
};

const emptyConversation: MemoryConversation = { head: 0, turns: [] };

const mocks = vi.hoisted(() => ({
  session: { isPending: false, data: { authenticated: true } },
  getConversation: vi.fn(),
  getItems: vi.fn(),
  getPersonalization: vi.fn(),
  send: vi.fn(),
  transcribe: vi.fn(),
  updatePersonalization: vi.fn(),
  logout: vi.fn()
}));

vi.mock("@/api/queries", () => ({
  sessionQueryKey: ["identity", "session"],
  useSession: () => mocks.session,
  useLogout: () => ({ isPending: false, mutateAsync: mocks.logout })
}));

vi.mock("@/api/businessMemory", () => ({
  businessMemoryQueryKey: ["business-memory"],
  personalizationQueryKey: ["personalization"],
  getBusinessMemoryConversation: mocks.getConversation,
  getBusinessMemoryItems: mocks.getItems,
  getPersonalization: mocks.getPersonalization,
  sendBusinessMemoryMessage: mocks.send,
  transcribeBusinessMemoryAudio: mocks.transcribe,
  updatePersonalization: mocks.updatePersonalization,
  privateMediaContentUrl: (mediaId: string) => `/api/media/${mediaId}/content`
}));

const defaultPersonalization = {
  responseInstruction: null,
  toneKey: "match",
  toneText: "Warm tone",
  warmth: null,
  enthusiasm: null,
  headersAndLists: null,
  emoji: null,
  tones: [
    { key: "match", displayNameFa: "مثل خودم", text: "Warm tone", overridden: false },
    { key: "formal", displayNameFa: "رسمی", text: "Formal tone", overridden: false },
    { key: "casual", displayNameFa: "خودمانی", text: "Casual tone", overridden: false },
    { key: "concise", displayNameFa: "کوتاه و مستقیم", text: "Short tone", overridden: false }
  ],
  channels: [
    {
      channelKey: "internal.kb_chat",
      historyScope: "kb_chat",
      allowedCapabilities: ["knowledge.read", "knowledge.update", "calendar", "settings"],
      serverCapabilities: ["knowledge.read", "knowledge.update", "calendar", "settings"],
      responsePolicy: null,
      responsePolicyOverridden: false,
      toneKey: null,
      effectiveToneKey: "match",
      effectiveToneText: "Warm tone"
    }
  ],
  nodeInstructions: [
    {
      nodeKey: "knowledge.read",
      displayNameFa: "خواندن دانش",
      defaultText: "Default read",
      overrideText: null
    }
  ]
};

function messageResult(input: SendInput, options: MessageOptions = {}): MemoryMessageResult {
  const turn: MemoryTurn = {
    clientMessageId: input.clientMessageId,
    sequence: options.sequence ?? 1,
    createdAt: "2026-12-23T12:00:00Z",
    text: input.text,
    images: options.images ?? [],
    reply: options.reply === undefined ? "Saved." : options.reply,
    errorCode: options.errorCode ?? null,
    memoryChanged: options.memoryChanged ?? false
  };
  return { head: turn.sequence, turn, memoryChanged: turn.memoryChanged };
}

function failSendOnce(onCapture: (input: SendInput) => void): void {
  mocks.send.mockImplementationOnce((...args) => {
    onCapture(args[0] as SendInput);
    return Promise.reject(new AppError("network.unreachable", "network unavailable", 0));
  });
}

function failSendAndReconcileOnce(
  reconcile: (captured: SendInput) => MemoryConversation
): void {
  let captured: SendInput | undefined;
  failSendOnce((input) => {
    captured = input;
  });
  mocks.getConversation
    .mockResolvedValueOnce(emptyConversation)
    .mockImplementationOnce(async () => {
      if (!captured) throw new Error("The send input was not captured.");
      return reconcile(captured);
    });
}

let activeQueryClient: QueryClient | undefined;

function renderPage() {
  activeQueryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false }
    }
  });
  return render(
    <QueryClientProvider client={activeQueryClient}>
      <MemoryRouter initialEntries={["/business-memory"]}>
        <Routes>
          <Route element={<BusinessMemoryPage />} path="/business-memory" />
          <Route element={<div>Entry</div>} path="/" />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>
  );
}

function chooseFiles(input: HTMLInputElement, files: File[]) {
  Object.defineProperty(input, "files", { configurable: true, value: files });
  fireEvent.change(input);
}

function pendingUntilAbort(input: SendInput) {
  return new Promise<MemoryMessageResult>((_, reject) => {
    input.signal.addEventListener(
      "abort",
      () => reject(new AppError("network.request_aborted", "aborted", 0)),
      { once: true }
    );
  });
}

function restoreProperty(target: object, key: PropertyKey, descriptor: PropertyDescriptor | undefined) {
  if (descriptor) Object.defineProperty(target, key, descriptor);
  else Reflect.deleteProperty(target, key);
}

const createObjectUrlDescriptor = Object.getOwnPropertyDescriptor(URL, "createObjectURL");
const revokeObjectUrlDescriptor = Object.getOwnPropertyDescriptor(URL, "revokeObjectURL");
const mediaRecorderDescriptor = Object.getOwnPropertyDescriptor(globalThis, "MediaRecorder");
const mediaDevicesDescriptor = Object.getOwnPropertyDescriptor(navigator, "mediaDevices");
const languageDescriptor = Object.getOwnPropertyDescriptor(navigator, "language");

const objectUrls = vi.hoisted(() => ({ create: vi.fn(), revoke: vi.fn() }));

class FakeMediaRecorder {
  static instances: FakeMediaRecorder[] = [];

  state = "inactive";
  mimeType = "audio/webm";
  ondataavailable: ((event: { data: Blob }) => void) | null = null;
  onstop: (() => void) | null = null;

  constructor() {
    FakeMediaRecorder.instances.push(this);
  }

  start() {
    this.state = "recording";
  }

  stop() {
    this.state = "inactive";
    this.ondataavailable?.({ data: new Blob(["voice"], { type: this.mimeType }) });
    this.onstop?.();
  }
}

beforeEach(() => {
  mocks.session = { isPending: false, data: { authenticated: true } };
  mocks.getConversation.mockReset().mockResolvedValue(emptyConversation);
  mocks.getItems.mockReset().mockResolvedValue([]);
  mocks.getPersonalization.mockReset().mockResolvedValue(defaultPersonalization);
  mocks.send.mockReset();
  mocks.transcribe.mockReset();
  mocks.updatePersonalization.mockReset();
  mocks.logout.mockReset().mockResolvedValue(undefined);

  let preview = 0;
  objectUrls.create.mockReset().mockImplementation(() => `blob:preview-${++preview}`);
  objectUrls.revoke.mockReset();
  Object.defineProperty(URL, "createObjectURL", { configurable: true, value: objectUrls.create });
  Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: objectUrls.revoke });
  FakeMediaRecorder.instances = [];
});

afterEach(() => {
  cleanup();
  activeQueryClient?.clear();
  vi.restoreAllMocks();
  restoreProperty(URL, "createObjectURL", createObjectUrlDescriptor);
  restoreProperty(URL, "revokeObjectURL", revokeObjectUrlDescriptor);
  restoreProperty(globalThis, "MediaRecorder", mediaRecorderDescriptor);
  restoreProperty(navigator, "mediaDevices", mediaDevicesDescriptor);
  restoreProperty(navigator, "language", languageDescriptor);
});

describe("BusinessMemoryPage", () => {
  it("teaches a fact, renders the committed reply and refreshes the active memory list", async () => {
    mocks.getItems
      .mockResolvedValueOnce([])
      .mockResolvedValueOnce([{
        id: "item-1",
        text: "A short haircut costs 50 dollars.",
        updatedAt: "2026-12-23T12:00:00Z"
      }]);
    mocks.send.mockImplementationOnce(async (...args) => {
      const input = args[0] as SendInput;
      return messageResult(input, { memoryChanged: true });
    });

    renderPage();
    const composer = await screen.findByRole("textbox", { name: "Message the assistant" });
    fireEvent.change(composer, { target: { value: "A short haircut costs 50 dollars." } });
    fireEvent.click(screen.getByRole("button", { name: "Send" }));

    expect(await screen.findByText("Saved.")).toBeInTheDocument();
    await waitFor(() => expect(mocks.getItems).toHaveBeenCalledTimes(2));
    const input = mocks.send.mock.calls[0]?.[0] as SendInput;
    expect(input.observedHead).toBe(0);
    expect(input.text).toBe("A short haircut costs 50 dollars.");
    expect(input.images).toEqual([]);

    fireEvent.click(screen.getByRole("tab", { name: "Memory" }));
    expect(await screen.findByText("A short haircut costs 50 dollars.")).toBeInTheDocument();
  });

  it("keeps the draft after stop and reuses the unchanged client message id", async () => {
    mocks.send.mockImplementationOnce((...args) => pendingUntilAbort(args[0] as SendInput));
    renderPage();
    const composer = await screen.findByRole("textbox", { name: "Message the assistant" });
    fireEvent.change(composer, { target: { value: "Keep this message" } });
    fireEvent.click(screen.getByRole("button", { name: "Send" }));
    fireEvent.click(await screen.findByRole("button", { name: "Stop" }));

    expect(await screen.findByText("Sending was stopped. Your message is ready to send again.")).toBeInTheDocument();
    expect(screen.getByRole("textbox", { name: "Message the assistant" })).toHaveValue("Keep this message");

    mocks.send.mockImplementationOnce(async (...args) => messageResult(args[0] as SendInput));
    fireEvent.click(screen.getByRole("button", { name: "Send" }));
    expect(await screen.findByText("Saved.")).toBeInTheDocument();

    const first = mocks.send.mock.calls[0]?.[0] as SendInput;
    const second = mocks.send.mock.calls[1]?.[0] as SendInput;
    expect(second.clientMessageId).toBe(first.clientMessageId);
  });

  it("reloads a committed result by client id after a lost response and clears the composer", async () => {
    failSendAndReconcileOnce((captured) => ({
      head: 1,
      turns: [messageResult(captured, { memoryChanged: true }).turn]
    }));

    renderPage();
    const composer = await screen.findByRole("textbox", { name: "Message the assistant" });
    fireEvent.change(composer, { target: { value: "Committed before disconnect" } });
    fireEvent.click(screen.getByRole("button", { name: "Send" }));

    expect(await screen.findByText("Saved.")).toBeInTheDocument();
    expect(screen.getByRole("textbox", { name: "Message the assistant" })).toHaveValue("");
    expect(mocks.getConversation).toHaveBeenCalledTimes(2);
    await waitFor(() => expect(mocks.getItems).toHaveBeenCalledTimes(2));
  });

  it("clears the composer when reconciliation finds a persisted terminal failure", async () => {
    failSendAndReconcileOnce((captured) => ({
      head: 1,
      turns: [messageResult(captured, {
        reply: null,
        errorCode: "business.provider_unavailable"
      }).turn]
    }));

    renderPage();
    const composer = await screen.findByRole("textbox", { name: "Message the assistant" });
    fireEvent.change(composer, { target: { value: "A message that failed on the server" } });
    fireEvent.click(screen.getByRole("button", { name: "Send" }));

    expect(await screen.findByText("The AI service is unavailable right now. Please try again.")).toBeInTheDocument();
    expect(screen.getByRole("textbox", { name: "Message the assistant" })).toHaveValue("");
  });

  it("keeps image order, removes an image and revokes every preview URL", async () => {
    const first = new File(["first"], "first.png", { type: "image/png" });
    const second = new File(["second"], "second.png", { type: "image/png" });
    const third = new File(["third"], "third.png", { type: "image/png" });
    mocks.send.mockImplementationOnce(async (...args) => {
      const input = args[0] as SendInput;
      return messageResult(input, {
        images: input.images.map((file, index) => ({
          mediaId: `media-${index}`,
          contentType: file.type
        }))
      });
    });

    renderPage();
    await screen.findByRole("textbox", { name: "Message the assistant" });
    const fileInput = document.querySelector<HTMLInputElement>('input[type="file"]');
    if (!fileInput) throw new Error("Missing image input.");
    chooseFiles(fileInput, [first, second]);
    expect(screen.getAllByAltText("Attached image")).toHaveLength(2);

    const [removeFirst] = screen.getAllByRole("button", { name: "Remove image" });
    if (!removeFirst) throw new Error("Missing image removal control.");
    fireEvent.click(removeFirst);
    expect(objectUrls.revoke).toHaveBeenCalledWith("blob:preview-1");
    chooseFiles(fileInput, [third]);
    fireEvent.click(screen.getByRole("button", { name: "Send" }));

    expect(await screen.findByText("Saved.")).toBeInTheDocument();
    await waitFor(() => {
      const images = screen.getAllByAltText("Attached image 1");
      expect(images).toHaveLength(1);
      expect(images[0]).toHaveAttribute("src", "/api/media/media-0/content");
    });
    const input = mocks.send.mock.calls[0]?.[0] as SendInput;
    expect(input.images).toEqual([second, third]);
    expect(objectUrls.revoke).toHaveBeenCalledWith("blob:preview-2");
    expect(objectUrls.revoke).toHaveBeenCalledWith("blob:preview-3");
  });

  it("records, transcribes, edits and sends a voice transcript while releasing the microphone", async () => {
    const track = { stop: vi.fn() };
    const getUserMedia = vi.fn(async () => ({
      getTracks: () => [track]
    } as unknown as MediaStream));
    Object.defineProperty(globalThis, "MediaRecorder", { configurable: true, value: FakeMediaRecorder });
    Object.defineProperty(navigator, "mediaDevices", { configurable: true, value: { getUserMedia } });
    mocks.transcribe.mockResolvedValue("Voice transcript");
    mocks.send.mockImplementationOnce(async (...args) => messageResult(args[0] as SendInput));

    renderPage();
    await screen.findByRole("button", { name: "Record voice" });
    fireEvent.click(screen.getByRole("button", { name: "Record voice" }));
    fireEvent.click(await screen.findByRole("button", { name: "Finish recording" }));

    const composer = await screen.findByRole("textbox", { name: "Message the assistant" });
    await waitFor(() => expect(composer).toHaveValue("Voice transcript"));
    expect(getUserMedia).toHaveBeenCalledWith({ audio: true });
    expect(track.stop).toHaveBeenCalledTimes(1);
    expect(mocks.transcribe).toHaveBeenCalledWith(
      expect.any(Blob),
      expect.stringMatching(/^business-memory-\d+\.webm$/),
      expect.any(AbortSignal)
    );

    fireEvent.change(composer, { target: { value: "Edited voice transcript" } });
    fireEvent.click(screen.getByRole("button", { name: "Send" }));
    expect(await screen.findByText("Saved.")).toBeInTheDocument();
    expect((mocks.send.mock.calls[0]?.[0] as SendInput).text).toBe("Edited voice transcript");
  });

  it("releases capture on cancel and on unmount", async () => {
    const tracks: Array<{ stop: ReturnType<typeof vi.fn> }> = [];
    const getUserMedia = vi.fn(async () => {
      const track = { stop: vi.fn() };
      tracks.push(track);
      return { getTracks: () => [track] } as unknown as MediaStream;
    });
    Object.defineProperty(globalThis, "MediaRecorder", { configurable: true, value: FakeMediaRecorder });
    Object.defineProperty(navigator, "mediaDevices", { configurable: true, value: { getUserMedia } });

    const view = renderPage();
    await screen.findByRole("button", { name: "Record voice" });
    fireEvent.click(screen.getByRole("button", { name: "Record voice" }));
    fireEvent.click(await screen.findByRole("button", { name: "Cancel recording" }));
    expect(tracks[0]?.stop).toHaveBeenCalledTimes(1);
    expect(mocks.transcribe).not.toHaveBeenCalled();

    fireEvent.click(await screen.findByRole("button", { name: "Record voice" }));
    await screen.findByRole("button", { name: "Finish recording" });
    view.unmount();
    expect(tracks[1]?.stop).toHaveBeenCalledTimes(1);
  });

  it("persists a selected tone and reports a failed PATCH", async () => {
    mocks.getPersonalization.mockResolvedValue({
      ...defaultPersonalization,
      toneKey: "casual",
      toneText: "Casual tone"
    });
    mocks.updatePersonalization.mockResolvedValueOnce({
      ...defaultPersonalization,
      toneKey: "formal",
      toneText: "Formal tone"
    });
    renderPage();
    await screen.findByRole("textbox", { name: "Message the assistant" });
    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    fireEvent.click(screen.getByRole("button", { name: "Assistant tone" }));

    const casual = await screen.findByRole("radio", { name: "Casual" });
    expect(casual).toHaveAttribute("aria-checked", "true");
    fireEvent.click(screen.getByRole("radio", { name: "Formal" }));
    fireEvent.click(screen.getByRole("button", { name: "Save settings" }));
    await waitFor(() => expect(mocks.updatePersonalization).toHaveBeenCalledWith({ toneKey: "formal" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());

    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    fireEvent.click(screen.getByRole("button", { name: "Assistant tone" }));
    mocks.updatePersonalization.mockRejectedValueOnce(
      new AppError("business.provider_unavailable", "unavailable", 503)
    );
    fireEvent.click(screen.getByRole("radio", { name: "Short and direct" }));
    fireEvent.click(screen.getByRole("button", { name: "Save settings" }));
    expect(await screen.findByText("The AI service is unavailable right now. Please try again.")).toBeInTheDocument();
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("uses the English LTR UI when the browser language is Persian", async () => {
    Object.defineProperty(navigator, "language", { configurable: true, value: "fa-IR" });
    renderPage();

    const composer = await screen.findByRole("textbox", { name: "Message the assistant" });
    const tabs = screen.getByRole("tablist", { name: "Business Memory" });
    expect(tabs.closest('[dir="ltr"]')).not.toBeNull();
    expect(screen.getByRole("tab", { name: "Chat" })).toBeInTheDocument();
    expect(screen.getByRole("tab", { name: "Memory" })).toBeInTheDocument();
    fireEvent.change(composer, { target: { value: "Hello" } });
    expect(screen.getByRole("button", { name: "Send" })).toBeInTheDocument();
  });
});
