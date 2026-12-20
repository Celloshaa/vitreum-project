import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, expect, it, vi } from "vitest";

import InstagramPublishingPage from "./InstagramPublishingPage";

const publish = vi.hoisted(() =>
  vi.fn<(request: unknown) => Promise<{ state: string }>>().mockResolvedValue({ state: "succeeded" })
);
const researchHashtag = vi.hoisted(() => vi.fn().mockResolvedValue({
  name: "تست", recentlySearchedCount: 3, weeklySearchLimit: 30,
  top: [{ id: "post-1", caption: "Public Instagram post" }], recent: []
}));
const reelSound = vi.hoisted(() => ({ audioId: "123", title: "Catalog track" }));
const listSounds = vi.hoisted(() => vi.fn().mockResolvedValue([reelSound]));
const refreshSound = vi.hoisted(() => vi.fn().mockResolvedValue({ ...reelSound, artist: "An artist" }));
const respondToInvite = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));
const checkMedia = vi.hoisted(() => vi.fn().mockResolvedValue({ valid: false, errorCode: "unreachable" }));
const startMediaPreparation = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded", jobId: "prepare-story" }));
const readMediaPreparation = vi.hoisted(() => vi.fn().mockResolvedValue({
  status: "succeeded", done: 1, total: 1, changed: true, mediaType: "image", url: "https://example.test/prepared.jpg"
}));
const listPosts = vi.hoisted(() => vi.fn().mockResolvedValue({
  items: [{ id: "post_456", status: "published", text: "Published QA caption" }]
}));
const readCaptionPoll = vi.hoisted(() => vi.fn().mockResolvedValue({
  poll: { totalVotes: 4, choices: [{ text: "First choice", voteShare: 0.75 }] }
}));
const validatePost = vi.hoisted(() => vi.fn().mockResolvedValue({
  valid: false, characters: 44, characterLimit: 2200,
  issues: [{ severity: "error", message: "Media could not be published." }]
}));
const createMediaUpload = vi.hoisted(() => vi.fn().mockResolvedValue({
  id: "upload_1", uploadUrl: "https://uploads.example.test/direct/1",
  url: "https://media.example.test/photo.jpg", expiresIn: 3600
}));
const completeMediaUpload = vi.hoisted(() => vi.fn().mockResolvedValue({
  id: "upload_1", url: "https://media.example.test/photo.jpg", status: "completed"
}));
const createUploadLink = vi.hoisted(() => vi.fn().mockResolvedValue({
  id: "upload_link_1", uploadUrl: "https://uploads.example.test/link/1", status: "pending", files: [],
  expiresAt: "2026-12-14T12:30:00Z", createdAt: "2026-12-14T12:00:00Z", completedAt: null
}));
const readUploadLink = vi.hoisted(() => vi.fn().mockResolvedValue({
  id: "upload_link_1", uploadUrl: "https://uploads.example.test/link/1", status: "completed",
  files: [{ type: "image", url: "https://media.example.test/photo.jpg", filename: "photo.jpg", size: 123, mimeType: "image/jpeg" }],
  expiresAt: "2026-12-14T12:30:00Z", createdAt: "2026-12-14T12:00:00Z", completedAt: "2026-12-14T12:05:00Z"
}));
const changePost = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));
const publishedMedia = vi.hoisted(() => vi.fn().mockResolvedValue({
  items: [{ id: "native-id", caption: "Native Instagram media" }], nextCursor: "next-native"
}));
const externalPosts = vi.hoisted(() => ({
  list: vi.fn().mockResolvedValue({ items: [{ id: "external-1", caption: "Published on Instagram", platformPostId: "123" }], total: 1 }),
  sync: vi.fn().mockResolvedValue({ state: "succeeded", jobId: "external-sync-1" }),
  job: vi.fn().mockResolvedValue({ state: "succeeded", found: true, postsFound: 1, postsSynced: 1 })
}));

vi.mock("@/api/queries", async () => (await import("@/test/connectedInstagramQueries")).connectedInstagramQueries);
vi.mock("@/api/instagramPublishedMedia", () => ({ listInstagramPublishedMedia: publishedMedia }));

vi.mock("@/api/instagramExternalPosts", () => ({
  listInstagramExternalPosts: externalPosts.list,
  syncInstagramExternalPosts: externalPosts.sync,
  getInstagramExternalSync: externalPosts.job
}));

vi.mock("@/api/instagramPublishing", async importOriginal => ({
  ...await importOriginal<typeof import("@/api/instagramPublishing")>(),
  listInstagramPosts: listPosts,
  publishInstagramPost: publish,
  validateInstagramPost: validatePost,
  researchInstagramHashtag: researchHashtag,
  listInstagramReelSounds: listSounds,
  getInstagramReelSound: refreshSound,
  checkInstagramMedia: checkMedia,
  startInstagramMediaPreparation: startMediaPreparation,
  readInstagramMediaPreparation: readMediaPreparation,
  readInstagramPostPoll: readCaptionPoll,
  createInstagramMediaUpload: createMediaUpload,
  completeInstagramMediaUpload: completeMediaUpload,
  createInstagramMediaUploadLink: createUploadLink,
  getInstagramMediaUploadLink: readUploadLink,
  changeInstagramPost: changePost
}));

vi.mock("@/api/instagramCollaborations", () => ({
  listCollaborationInvites: vi.fn().mockResolvedValue({
    items: [{ mediaId: "123", ownerUsername: "creator", caption: "Invited post" }]
  }),
  listCollaborationPosts: vi.fn().mockResolvedValue({ items: [{ id: "456", caption: "Published on Instagram" }] }),
  listPostCollaborators: vi.fn().mockResolvedValue([]),
  respondToCollaborationInvite: respondToInvite
}));

afterEach(() => {
  cleanup();
  publish.mockClear();
  listPosts.mockClear();
  vi.restoreAllMocks();
});

it("filters publishing history within the requested date window", async () => {
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>);
  fireEvent.change(await screen.findByLabelText("Status"), { target: { value: "1" } });
  fireEvent.click(screen.getByRole("button", { name: "Filter posts" }));
  expect(screen.getByText("Choose a date range of up to 31 days to filter by status.")).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText("From (UTC)"), { target: { value: "2026-12-01" } });
  fireEvent.change(screen.getByLabelText("Through (UTC)"), { target: { value: "2026-12-07" } });
  fireEvent.change(screen.getByLabelText("Post history order"), { target: { value: "oldest" } });
  fireEvent.click(screen.getByRole("button", { name: "Filter posts" }));
  await waitFor(() => expect(listPosts).toHaveBeenLastCalledWith(undefined, {
    status: 1, from: "2026-12-01T00:00:00Z", to: "2026-12-07T23:59:59.999Z", oldestFirst: true
  }));
});

it("publishes immediately without scheduling or workflow options", async () => {
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>);
  fireEvent.change(await screen.findByLabelText("Public HTTPS media URLs, one per line"), {
    target: { value: "https://example.com/image.jpg" }
  });
  fireEvent.change(screen.getByLabelText("Caption"), { target: { value: "Immediate post" } });
  fireEvent.click(screen.getByRole("button", { name: "Submit post" }));
  await waitFor(() => expect(publish.mock.calls[0]?.[0]).toEqual({
    requestId: expect.any(String),
    post: { text: "Immediate post", kind: 0, media: [{ url: "https://example.com/image.jpg", contentType: "image/jpeg" }] }
  }));
  expect(screen.queryByLabelText("When to publish")).toBeNull();
  expect(screen.queryByLabelText("Scheduled time")).toBeNull();
});

it("lists native Instagram media and passes photo-tag pagination back to the provider", async () => {
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>);
  const media = (await screen.findByText("Live Instagram posts and photo tags")).closest("details");
  if (!media) throw new Error("Missing published media disclosure");
  media.open = true;
  fireEvent(media, new Event("toggle"));
  expect(await screen.findByText("Native Instagram media")).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText("Instagram media feed"), { target: { value: "photo-tags" } });
  fireEvent.click(await screen.findByRole("button", { name: "Next media page" }));
  await waitFor(() => expect(publishedMedia).toHaveBeenLastCalledWith("photo-tags", 25, "next-native"));
});

it("lists external Instagram posts and reads the job for an explicitly requested single-post sync", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>
  );
  const disclosure = (await screen.findByText("Posts published outside Vitreum")).closest("details");
  if (!disclosure) throw new Error("Missing external posts disclosure");
  disclosure.open = true;
  fireEvent(disclosure, new Event("toggle"));
  expect(await screen.findByText("Instagram post ID 123")).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText("Sync target"), { target: { value: "link" } });
  fireEvent.change(screen.getByLabelText("Instagram post link"), { target: { value: "instagram.com/p/example/" } });
  fireEvent.click(screen.getByRole("button", { name: "Sync Instagram posts" }));
  expect(await screen.findByText("Posts synced 1")).toBeInTheDocument();
  expect(externalPosts.sync).toHaveBeenLastCalledWith({ requestId: expect.any(String), url: "instagram.com/p/example/" });
  expect(externalPosts.job).toHaveBeenLastCalledWith("external-sync-1");
});

it("checks a media item without publishing it", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>
  );
  fireEvent.change(await screen.findByLabelText("Public HTTPS media URLs, one per line"), {
    target: { value: "https://example.test/photo.jpg" }
  });
  fireEvent.click(screen.getByText("Individual media settings"));
  fireEvent.click(screen.getByRole("button", { name: "Check media item 1" }));
  expect(await screen.findByText("The media URL could not be reached.")).toBeInTheDocument();
  expect(checkMedia).toHaveBeenLastCalledWith("https://example.test/photo.jpg");
});

it("applies prepared Story media to the existing publishing form", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>
  );
  fireEvent.change(await screen.findByLabelText("Post type"), { target: { value: "story" } });
  fireEvent.change(screen.getByLabelText("Public HTTPS media URLs, one per line"), {
    target: { value: "https://example.test/original.png" }
  });
  fireEvent.click(screen.getByText("Individual media settings"));
  fireEvent.click(screen.getByRole("button", { name: "Prepare media item 1 for Instagram" }));
  fireEvent.click(await screen.findByLabelText("Use prepared file for media item 1"));
  expect(startMediaPreparation).toHaveBeenLastCalledWith({
    requestId: expect.any(String), kind: 2, url: "https://example.test/original.png"
  });
  expect(readMediaPreparation).toHaveBeenLastCalledWith("prepare-story");
  fireEvent.click(screen.getByRole("button", { name: "Submit post" }));
  await waitFor(() => expect(publish.mock.calls[0]?.[0]).toEqual(expect.objectContaining({
    post: expect.objectContaining({ kind: 2, media: [{ url: "https://example.test/prepared.jpg", contentType: "image/jpeg" }] })
  })));
});

it("reports validation issues from the current composer without publishing", async () => {
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>);
  fireEvent.change(await screen.findByLabelText("Public HTTPS media URLs, one per line"), {
    target: { value: "https://example.test/photo.jpg" }
  });
  fireEvent.change(screen.getByLabelText("Caption"), { target: { value: "Check this" } });
  const options = screen.getByText("Instagram post options").closest("details");
  if (!options) throw new Error("Missing Instagram post options");
  const composer = within(options);
  fireEvent.change(composer.getByLabelText("Publishing title"), { target: { value: "Winter launch" } });
  fireEvent.change(composer.getByLabelText("Publication tags (comma-separated)"), { target: { value: "Campaign, Winter" } });
  fireEvent.change(composer.getByLabelText("Hashtag labels (comma-separated)"), { target: { value: "snow" } });
  fireEvent.change(composer.getByLabelText("Mention labels (comma-separated)"), { target: { value: "creator" } });
  fireEvent.click(screen.getByRole("button", { name: "Validate post" }));
  expect(await screen.findByText("error Media could not be published.")).toBeInTheDocument();
  expect(screen.getByText("Caption length 44 of 2200")).toBeInTheDocument();
  expect(validatePost.mock.calls[0]?.[0]).toEqual(expect.objectContaining({
    text: "Check this",
    options: expect.objectContaining({ title: "Winter launch", tags: ["Campaign", "Winter"], hashtags: ["snow"], mentions: ["creator"] })
  }));
  expect(publish).not.toHaveBeenCalled();
});

it("publishes a caption poll and reads vote shares for a published post", async () => {
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>);
  fireEvent.change(await screen.findByLabelText("Public HTTPS media URLs, one per line"), {
    target: { value: "https://example.test/photo.jpg" }
  });
  fireEvent.change(screen.getByLabelText("Caption"), { target: { value: "Pick one" } });
  fireEvent.change(screen.getByLabelText("Poll choice 1"), { target: { value: "First choice" } });
  fireEvent.change(screen.getByLabelText("Poll choice 2"), { target: { value: "Second choice" } });
  fireEvent.click(screen.getByLabelText("Keep the poll open longer"));
  fireEvent.click(screen.getByRole("button", { name: "Submit post" }));
  await waitFor(() => expect(publish.mock.calls[0]?.[0]).toEqual(expect.objectContaining({
    post: expect.objectContaining({ text: "Pick one", options: expect.objectContaining({
      poll: { options: ["First choice", "Second choice"], extendedDuration: true }
    }) })
  })));
  const post = screen.getByText("published", { exact: true }).closest("li");
  if (!post) throw new Error("Missing published post");
  const actions = within(post).getByText("Manage post");
  fireEvent.click(actions);
  fireEvent.click(within(post).getByRole("button", { name: "Read caption poll" }));
  expect(await within(post).findByText("First choice 75%")).toBeInTheDocument();
  expect(readCaptionPoll).toHaveBeenLastCalledWith("post_456");
});

it("uploads a local file directly and adds the completed public URL to the composer", async () => {
  const uploadFetch = vi.spyOn(globalThis, "fetch").mockResolvedValue({ ok: true } as Response);
  render(
    <QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>
  );

  const file = new File(["photo"], "photo.jpg", { type: "image/jpeg" });
  fireEvent.change(await screen.findByLabelText("Media file to upload"), { target: { files: [file] } });
  fireEvent.click(screen.getByRole("button", { name: "Upload selected file" }));

  await waitFor(() => expect(createMediaUpload).toHaveBeenLastCalledWith({
    requestId: expect.any(String),
    filename: "photo.jpg",
    contentType: "image/jpeg",
    size: file.size
  }));
  expect(uploadFetch).toHaveBeenLastCalledWith("https://uploads.example.test/direct/1", {
    method: "PUT",
    headers: { "Content-Type": "image/jpeg" },
    body: file,
    credentials: "omit",
    redirect: "error",
    referrerPolicy: "no-referrer"
  });
  await waitFor(() => expect(completeMediaUpload).toHaveBeenLastCalledWith("upload_1", expect.any(String)));
  expect(screen.getByLabelText("Public HTTPS media URLs, one per line"))
    .toHaveValue("https://media.example.test/photo.jpg");
  expect(await screen.findByText("Upload complete.")).toBeInTheDocument();
});

it("creates a temporary upload page and adds completed files to the composer", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>
  );
  fireEvent.click(await screen.findByRole("button", { name: "Create temporary upload page" }));
  const uploadPage = await screen.findByRole("link", { name: "Open temporary upload page" });
  expect(uploadPage).toHaveAttribute("href", "https://uploads.example.test/link/1");
  expect(createUploadLink).toHaveBeenLastCalledWith(expect.any(String));

  fireEvent.click(screen.getByRole("button", { name: "Use uploaded files" }));
  await waitFor(() => expect(readUploadLink).toHaveBeenLastCalledWith("upload_link_1"));
  expect(screen.getByLabelText("Public HTTPS media URLs, one per line"))
    .toHaveValue("https://media.example.test/photo.jpg");
  expect(await screen.findByText(/Upload page status: completed/)).toBeInTheDocument();
});

it("changes published Instagram comment settings through the post action", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}><MemoryRouter><InstagramPublishingPage /></MemoryRouter></QueryClientProvider>
  );
  const manage = await screen.findByText("Manage post");
  const details = manage.closest("details");
  if (!details) throw new Error("Published post controls are missing");
  fireEvent.click(manage);
  const post = within(details);
  fireEvent.change(post.getByLabelText("Post action"), { target: { value: "2" } });
  fireEvent.click(post.getByRole("button", { name: "Apply post action" }));
  expect(await post.findByText("Post action accepted.")).toBeInTheDocument();
  expect(changePost).toHaveBeenLastCalledWith("post_456", 2, expect.any(String));
});

it("shows bound collaboration invites and posts and submits the customer's confirmed decision", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><InstagramPublishingPage /></MemoryRouter>
    </QueryClientProvider>
  );
  fireEvent.click(screen.getByText("Instagram collaborations"));
  fireEvent.click(screen.getByRole("button", { name: "Load invites" }));
  expect(await screen.findByText("@creator")).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Accept invitation" }));
  expect(respondToInvite).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole("button", { name: "Confirm decision" }));
  expect(await screen.findByText("Invitation accepted.")).toBeInTheDocument();
  expect(respondToInvite).toHaveBeenCalledWith("123", expect.any(String), true);

  fireEvent.click(screen.getByRole("button", { name: "Load Instagram posts" }));
  expect(await screen.findByText("Published on Instagram")).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "View collaborators" }));
  expect(await screen.findByText("No collaborators listed.")).toBeInTheDocument();
});

it("searches Instagram hashtags from the publishing surface only after submission", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><InstagramPublishingPage /></MemoryRouter>
    </QueryClientProvider>
  );
  expect(researchHashtag).not.toHaveBeenCalled();
  fireEvent.click(screen.getByText("Hashtag research"));
  fireEvent.change(screen.getByLabelText("Instagram hashtag"), { target: { value: "#تست" } });
  const form = screen.getByLabelText("Instagram hashtag").closest("form");
  if (!form) throw new Error("Missing hashtag research form");
  fireEvent.submit(form);

  expect(await screen.findByText("Public Instagram post")).toBeInTheDocument();
  expect(screen.getByText(/3 of 30 unique searches/)).toBeInTheDocument();
  expect(researchHashtag).toHaveBeenCalledWith("#تست", 24);
});

it("submits Reel publishing options through the existing Instagram product API", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><InstagramPublishingPage /></MemoryRouter>
    </QueryClientProvider>
  );

  fireEvent.change(screen.getByLabelText("Post type"), { target: { value: "story" } });
  expect(screen.queryByLabelText("First comment")).toBeNull();
  fireEvent.change(screen.getByLabelText("Post type"), { target: { value: "reel" } });
  fireEvent.change(screen.getByLabelText("First comment"), { target: { value: "More about this Reel" } });
  fireEvent.change(screen.getByLabelText("Collaborator usernames (up to three)"), { target: { value: "@creator, @editor" } });
  fireEvent.change(screen.getByLabelText("Sponsor usernames or professional account IDs (up to two)"), {
    target: { value: "@sponsor, 12345" }
  });
  fireEvent.change(screen.getByLabelText("Original Reel audio name"), { target: { value: "Studio track" } });
  fireEvent.click(screen.getByText("Tag people and products"));
  fireEvent.click(screen.getByRole("button", { name: "Add tag" }));
  fireEvent.change(screen.getByLabelText("Tagged username"), { target: { value: "@featured" } });
  fireEvent.click(screen.getByText("Instagram Reel audio catalog"));
  fireEvent.change(screen.getByLabelText("Audio type"), { target: { value: "original" } });
  fireEvent.change(screen.getByLabelText("Search audio or leave blank for trending"), { target: { value: "catalog" } });
  fireEvent.click(screen.getByRole("button", { name: "Find audio" }));
  await screen.findByText("Catalog track");
  expect(listSounds).toHaveBeenCalledWith(1, "catalog");
  fireEvent.click(screen.getByRole("button", { name: "Refresh details and preview" }));
  await screen.findByText(/An artist/);
  expect(refreshSound.mock.calls[0]?.[0]).toBe("123");
  fireEvent.click(screen.getByRole("button", { name: "Use for Reel" }));
  fireEvent.change(screen.getByLabelText("Original video volume"), { target: { value: "35" } });
  fireEvent.change(screen.getByLabelText("Public HTTPS media URLs, one per line"), {
    target: { value: "https://example.com/reel.mp4" }
  });
  fireEvent.change(screen.getByLabelText("Media format"), { target: { value: "video/mp4" } });
  fireEvent.click(screen.getByText("Individual media settings"));
  fireEvent.change(screen.getByLabelText("Video duration in seconds"), { target: { value: "30" } });
  fireEvent.change(screen.getByLabelText("File name"), { target: { value: "my-reel.mp4" } });
  fireEvent.change(screen.getByLabelText("Trial Reel"), { target: { value: "manual" } });
  fireEvent.change(screen.getByLabelText("Reel cover image (public HTTPS JPEG or PNG URL)"), {
    target: { value: "https://example.com/cover.jpg" }
  });
  fireEvent.click(screen.getByLabelText("Show only in the Reels tab"));
  fireEvent.click(screen.getByLabelText("Request comments off after publishing"));
  fireEvent.click(screen.getByLabelText("Label AI-generated media"));
  fireEvent.click(screen.getByLabelText("Remove audio from video"));
  fireEvent.click(screen.getByRole("button", { name: "Submit post" }));

  await waitFor(() => expect(publish.mock.calls[0]?.[0]).toEqual(expect.objectContaining({
    post: expect.objectContaining({
      kind: 3,
      media: [{ url: "https://example.com/reel.mp4", contentType: "video/mp4",
        details: { filename: "my-reel.mp4", duration: 30 } }],
      options: {
        trialGraduation: 0,
        firstComment: "More about this Reel",
        collaborators: ["creator", "editor"],
        brandedContentSponsors: ["sponsor", "12345"],
        isPaidPartnership: true,
        audioName: "Studio track",
        userTags: [{ username: "featured" }],
        coverImageUrl: "https://example.com/cover.jpg",
        shareReelToFeed: false,
        commentsEnabled: false,
        isAiGenerated: true,
        muteAudio: true,
        catalogAudio: { audioId: "123", audioVolume: 100, videoVolume: 35 }
      }
    })
  })));
});
