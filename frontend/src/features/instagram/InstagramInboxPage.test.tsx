import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, expect, it, vi } from "vitest";
import InstagramInboxPage from "./InstagramInboxPage";

const listInbox = vi.hoisted(() => vi.fn().mockResolvedValue({
  items: [{ id: "thread", participantUsername: "visitor", unreadCount: 2 }],
  total: { count: 10000, atLeast: true }
}));
const send = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));
const remove = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));
const change = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));
const react = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));
const refresh = vi.hoisted(() => vi.fn().mockResolvedValue({ url: "https://example.test/attachment" }));
const contact = vi.hoisted(() => vi.fn().mockResolvedValue({ username: "contact", isFollower: true, followerCount: 23 }));
const details = vi.hoisted(() => vi.fn().mockResolvedValue({
  status: "active", referral: { kind: "post", headline: "Instagram campaign", sourceUrl: "https://www.instagram.com/p/campaign/" }
}));
const typing = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded", typingSent: false }));
const control = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded", owner: "other", ownerAppId: "1217981644879628" }));
const search = vi.hoisted(() => vi.fn().mockResolvedValue({ items: [
  { conversationId: "thread", username: "found-visitor", text: "Last message", archived: false }
] }));
const mentions = vi.hoisted(() => ({
  list: vi.fn().mockResolvedValue({
    items: [{ id: "mention", type: "caption", mediaId: "native-media", content: "Mention in a caption", author: "visitor" }], nextCursor: "mention-next"
  }),
  reply: vi.fn().mockResolvedValue({ state: "succeeded", resourceId: "reply" }),
  sync: vi.fn(),
  status: vi.fn(),
  live: vi.fn().mockResolvedValue({ id: "native-media", text: "Original caption", username: "visitor", likeCount: 4 })
}));

vi.mock("@/api/queries", async () => (await import("@/test/connectedInstagramQueries")).connectedInstagramQueries);

vi.mock("@/api/instagramMentions", () => ({
  listInstagramMentions: mentions.list, replyToInstagramMention: mentions.reply,
  syncInstagramMentions: mentions.sync, readInstagramMentionSync: mentions.status, readLiveInstagramMention: mentions.live
}));

vi.mock("@/api/instagramInbox", () => ({
  listInstagramInbox: listInbox,
  listInstagramMessages: vi.fn().mockResolvedValue({ items: [
    { id: "message", direction: "incoming", text: "Hello", attachments: [{ name: "photo" }] }
  ] }),
  sendInstagramMessage: send,
  removeInstagramInboxCopy: remove,
  changeInstagramConversation: change,
  reactToInstagramMessage: react,
  refreshInstagramAttachment: refresh,
  readInstagramInboxContact: contact,
  readInstagramConversationDetails: details,
  showInstagramTyping: typing,
  changeInstagramThreadControl: control,
  searchInstagramInbox: search
}));

afterEach(cleanup);

it("reads the conversation referral and reports the real typing and routing outcomes", async () => {
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramInboxPage /></MemoryRouter></QueryClientProvider>);
  fireEvent.click(await screen.findByRole("button", { name: "@visitor" }));
  const disclosure = screen.getByText("Instagram conversation details").closest("details");
  if (!disclosure) throw new Error("Missing Instagram conversation disclosure");
  disclosure.open = true;
  fireEvent.click(screen.getByRole("button", { name: "Read conversation details" }));
  expect(await screen.findByRole("link", { name: "Open referral source" })).toHaveAttribute("href", "https://www.instagram.com/p/campaign/");
  expect(details).toHaveBeenLastCalledWith("thread");
  fireEvent.click(screen.getByRole("button", { name: "Send typing indicator" }));
  expect(await screen.findByText("Instagram did not send the typing indicator.")).toBeInTheDocument();
  expect(typing).toHaveBeenLastCalledWith("thread", expect.any(String));
  fireEvent.change(screen.getByLabelText("Conversation routing"), { target: { value: "2" } });
  fireEvent.change(screen.getByLabelText("Meta app ID"), { target: { value: "1217981644879628" } });
  fireEvent.change(screen.getByLabelText("Routing note (optional)"), { target: { value: "Pass to Instagram inbox" } });
  fireEvent.click(screen.getByRole("button", { name: "Update conversation routing" }));
  expect(await screen.findByText("Instagram reports the current owner as other (1217981644879628).")).toBeInTheDocument();
  expect(control).toHaveBeenLastCalledWith("thread", {
    action: 2, requestId: expect.any(String), targetAppId: "1217981644879628", metadata: "Pass to Instagram inbox"
  });
});

it("loads and refreshes the relationship for the selected Instagram conversation", async () => {
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramInboxPage /></MemoryRouter></QueryClientProvider>);
  fireEvent.click(await screen.findByRole("button", { name: "@visitor" }));
  fireEvent.click(screen.getByRole("button", { name: "Check Instagram contact relationship" }));
  expect(await screen.findByText("Follows your Instagram account")).toBeInTheDocument();
  expect(contact).toHaveBeenLastCalledWith("thread", false);
  fireEvent.click(screen.getByRole("button", { name: "Refresh Instagram contact relationship" }));
  await waitFor(() => expect(contact).toHaveBeenLastCalledWith("thread", true));
});

it("reads the original Instagram mention and replies with the active page scope", async () => {
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramInboxPage /></MemoryRouter></QueryClientProvider>);
  const feed = (await screen.findByText("Instagram caption and comment mentions")).closest("details");
  if (!feed) throw new Error("Missing Instagram mention disclosure");
  feed.open = true;
  fireEvent(feed, new Event("toggle"));
  fireEvent.click(await screen.findByRole("button", { name: "Read original mention" }));
  expect(await screen.findByText("Original caption")).toBeInTheDocument();
  expect(mentions.live).toHaveBeenLastCalledWith("native-media", "media");
  fireEvent.click(await screen.findByRole("button", { name: "Next mentions" }));
  await waitFor(() => expect(mentions.list).toHaveBeenLastCalledWith("mention-next", false, 50));
  fireEvent.change(await screen.findByLabelText("Reply to mention"), { target: { value: "Thanks!" } });
  fireEvent.click(screen.getByRole("button", { name: "Send mention reply" }));
  expect(await screen.findByText("Reply sent.")).toBeInTheDocument();
  expect(mentions.reply).toHaveBeenLastCalledWith("mention", {
    requestId: expect.any(String), text: "Thanks!", oldestFirst: false, limit: 50, cursor: "mention-next"
  });
});

it("filters conversations and distinguishes a lower-bound total", async () => {
  render(<QueryClientProvider client={new QueryClient()}>
    <MemoryRouter><InstagramInboxPage /></MemoryRouter>
  </QueryClientProvider>);
  expect(await screen.findByText("At least 10000 conversations")).toBeInTheDocument();
  expect(screen.getByText("2 unread")).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText("Contact tags (comma-separated)"), { target: { value: "lead, repeat" } });
  fireEvent.click(screen.getByRole("button", { name: "Filter conversations" }));
  fireEvent.click(screen.getByLabelText("Oldest message first"));
  await waitFor(() => expect(listInbox).toHaveBeenLastCalledWith(undefined, false, false, "lead, repeat", true));
});

it("refreshes media on demand and applies a reaction to the selected message", async () => {
  const view = render(<QueryClientProvider client={new QueryClient()}>
    <MemoryRouter><InstagramInboxPage /></MemoryRouter>
  </QueryClientProvider>);
  fireEvent.click(await screen.findByRole("button", { name: "@visitor" }));
  expect(refresh).not.toHaveBeenCalled();
  fireEvent.click(await screen.findByRole("button", { name: "Load photo" }));
  expect(await screen.findByRole("link", { name: "Open photo" })).toHaveAttribute("href", "https://example.test/attachment");
  expect(refresh).toHaveBeenCalledWith("thread", "message", 0);
  fireEvent.click(view.getByText("Message reactions"));
  fireEvent.change(view.getByLabelText("Emoji"), { target: { value: "👍" } });
  fireEvent.click(view.getByRole("button", { name: "Add reaction" }));
  expect(await view.findByText("Reaction updated.")).toBeInTheDocument();
  expect(react).toHaveBeenCalledWith("thread", {
    requestId: expect.any(String), messageId: "message", remove: false, emoji: "👍"
  });
});

it("marks a viewed conversation read and archives it through explicit customer actions", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><InstagramInboxPage /></MemoryRouter>
    </QueryClientProvider>
  );
  fireEvent.click(await screen.findByText("Search Instagram inbox"));
  fireEvent.change(screen.getByLabelText("Search terms"), { target: { value: "found" } });
  fireEvent.click(screen.getByRole("button", { name: "Search" }));
  fireEvent.click(await screen.findByRole("button", { name: "@found-visitor" }));
  expect(search).toHaveBeenCalledWith({ query: "found" });
  expect(change).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole("button", { name: "Mark as read" }));
  expect(await screen.findByText("Conversation marked as read.")).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Archive conversation" }));
  expect(await screen.findByText("Conversation archived.")).toBeInTheDocument();
  expect(change).toHaveBeenNthCalledWith(1, "thread", 0, expect.any(String));
  expect(change).toHaveBeenNthCalledWith(2, "thread", 1, expect.any(String));
});

it("sends a composed message and requires explicit confirmation before removing the provider copy", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><InstagramInboxPage /></MemoryRouter>
    </QueryClientProvider>
  );
  fireEvent.click(await screen.findByRole("button", { name: "@visitor" }));
  expect(await screen.findByText("Hello")).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText("Message"), { target: { value: "Reply" } });
  fireEvent.click(screen.getByText("Interactive options"));
  fireEvent.change(screen.getByLabelText("Message format"), { target: { value: "quick" } });
  fireEvent.change(screen.getByLabelText("Quick reply text"), { target: { value: "More" } });
  fireEvent.change(screen.getByLabelText("Quick reply payload"), { target: { value: "more" } });
  fireEvent.click(screen.getByRole("button", { name: "Send message" }));
  expect(await screen.findByText("Message sent.")).toBeInTheDocument();
  expect(send).toHaveBeenCalledWith("thread", {
    text: "Reply", requestId: expect.any(String),
    options: { interactive: { quickReplies: [{ title: "More", payload: "more" }] } }
  });

  fireEvent.click(screen.getByText("Remove provider inbox copy"));
  fireEvent.click(screen.getByRole("button", { name: "Remove stored copy" }));
  expect(remove).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole("button", { name: "Confirm removal" }));
  expect(await screen.findByText("The stored inbox copy was removed.")).toBeInTheDocument();
  expect(remove).toHaveBeenCalledWith("thread", expect.any(String));
});
