import { vi } from "vitest";

export const connectedInstagramQueries = {
  useSession: () => ({ isPending: false, data: { authenticated: true } }),
  useCurrentUser: () => ({ isPending: false, data: { authenticated: true, platformOwner: false } }),
  useInstagramStatus: () => ({ isPending: false, data: { state: "connected" } }),
  useLogout: () => ({ isPending: false, mutateAsync: vi.fn() })
};
