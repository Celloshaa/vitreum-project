import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, expect, it, vi } from "vitest";

import InstagramPublishingPage from "./InstagramPublishingPage";

const publish = vi.hoisted(() =>
  vi.fn<(request: unknown) => Promise<{ state: string }>>().mockResolvedValue({ state: "succeeded" })
);

vi.mock("@/api/queries", () => ({
  useSession: () => ({ isPending: false, data: { authenticated: true } }),
  useInstagramStatus: () => ({ isPending: false, data: { state: "connected" } }),
  useLogout: () => ({ isPending: false, mutateAsync: vi.fn() })
}));

vi.mock("@/api/instagramPublishing", async importOriginal => ({
  ...await importOriginal<typeof import("@/api/instagramPublishing")>(),
  listInstagramPosts: async () => ({ items: [] }),
  publishInstagramPost: publish
}));

afterEach(cleanup);

it("submits Reel publishing options through the existing Instagram product API", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><InstagramPublishingPage /></MemoryRouter>
    </QueryClientProvider>
  );

  fireEvent.change(screen.getByLabelText("First comment"), { target: { value: "Feed only" } });
  fireEvent.change(screen.getByLabelText("Post type"), { target: { value: "reel" } });
  expect(screen.queryByLabelText("First comment")).toBeNull();
  fireEvent.change(screen.getByLabelText("Public HTTPS media URLs, one per line"), {
    target: { value: "https://example.com/reel.mp4" }
  });
  fireEvent.change(screen.getByLabelText("Media format"), { target: { value: "video/mp4" } });
  fireEvent.change(screen.getByLabelText("When to publish"), { target: { value: "now" } });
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
      media: [{ url: "https://example.com/reel.mp4", contentType: "video/mp4" }],
      options: {
        trialGraduation: 0,
        coverImageUrl: "https://example.com/cover.jpg",
        shareReelToFeed: false,
        commentsEnabled: false,
        isAiGenerated: true,
        muteAudio: true
      }
    })
  })));
});
