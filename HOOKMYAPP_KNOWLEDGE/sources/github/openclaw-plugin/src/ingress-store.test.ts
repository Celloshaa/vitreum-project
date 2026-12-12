import { appendFileSync, closeSync, existsSync, mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { describe, expect, it, vi } from "vitest";
import { IngressStore, type QueueRecord } from "./ingress-store.js";
import type { InboundEvent } from "./webhook.js";

// Toggle to make the next writeSync() lie about how many bytes it wrote, simulating a
// short write (MINOR-1) without needing a real disk-full condition. Off by default so
// every other test in this file exercises the real fs.
let forceShortWrite = false;
const openedFds: number[] = [];
const closedFds: number[] = [];
vi.mock("node:fs", async (importOriginal) => {
  const actual = await importOriginal<typeof import("node:fs")>();
  return {
    ...actual,
    writeSync: (...args: Parameters<typeof actual.writeSync>) => {
      const n = actual.writeSync(...args);
      return forceShortWrite ? (n as number) - 1 : n;
    },
    openSync: (...args: Parameters<typeof actual.openSync>) => {
      const fd = actual.openSync(...args);
      openedFds.push(fd);
      return fd;
    },
    closeSync: (fd: number) => {
      closedFds.push(fd);
      return actual.closeSync(fd);
    },
  };
});

const event = (wamid: string): InboundEvent => ({ wamid, from: "14155552671", timestamp: 1, text: "hi", raw: {} });
const rec = (wamid: string): QueueRecord => ({ wamid, accountId: "default", receivedAt: "2026-07-19T00:00:00Z", payload: event(wamid) });
const freshPath = () => join(mkdtempSync(join(tmpdir(), "ingress-")), "ingress.jsonl");

describe("IngressStore", () => {
  it("admits fresh wamids and dedupes replays", () => {
    const store = new IngressStore(freshPath());
    expect(store.admit(rec("wamid.A"))).toBe(true);
    expect(store.admit(rec("wamid.A"))).toBe(false); // replay
    expect(store.unprocessed().map((r) => r.wamid)).toEqual(["wamid.A"]);
    store.close();
  });

  it("crash before processing: restart re-exposes BOTH events exactly once, in order", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    store.admit(rec("wamid.A"));
    store.admit(rec("wamid.B"));
    // simulated crash: no markProcessed, no close — records are already fsynced by admit()
    const restarted = new IngressStore(path);
    expect(restarted.unprocessed().map((r) => r.wamid)).toEqual(["wamid.A", "wamid.B"]);
    expect(restarted.admit(rec("wamid.A"))).toBe(false); // dedupe survives restart — no double dispatch
    restarted.close();
  });

  it("markProcessed survives restart: only unprocessed records replay", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    store.admit(rec("wamid.A"));
    store.admit(rec("wamid.B"));
    store.markProcessed("wamid.A");
    const restarted = new IngressStore(path);
    expect(restarted.unprocessed().map((r) => r.wamid)).toEqual(["wamid.B"]);
    expect(restarted.admit(rec("wamid.A"))).toBe(false); // processed wamid still deduped
    restarted.close();
  });

  it("a failed write/fsync THROWS without registering the wamid — the retry is treated as new", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    closeSync((store as unknown as { fd: number }).fd); // force the next write to fail
    expect(() => store.admit(rec("wamid.F"))).toThrow();
    const recovered = new IngressStore(path);
    expect(recovered.admit(rec("wamid.F"))).toBe(true); // NOT deduped into a false 200
    recovered.close();
  });

  it("crash mid-compaction (leftover temp file) loses nothing on restart", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    store.admit(rec("wamid.A"));
    store.close();
    writeFileSync(`${path}.compact.tmp`, '{"seenSnapshot":[]}\n'); // crash BEFORE the atomic rename
    const restarted = new IngressStore(path);
    expect(restarted.unprocessed().map((r) => r.wamid)).toEqual(["wamid.A"]); // live file untouched
    expect(existsSync(`${path}.compact.tmp`)).toBe(false); // temp discarded
    restarted.close();
  });

  it("tolerates (skip + warn) ONLY a truncated FINAL line from a mid-write crash", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    store.admit(rec("wamid.A"));
    store.close();
    appendFileSync(path, '{"wamid":"wamid.TORN","accountId":"de'); // torn tail
    const restarted = new IngressStore(path);
    expect(restarted.unprocessed().map((r) => r.wamid)).toEqual(["wamid.A"]);
    restarted.close();
  });

  it("a malformed line in the MIDDLE of the file is corruption: startup throws naming the file", () => {
    const path = freshPath();
    writeFileSync(path, "{corrupt\n" + JSON.stringify(rec("wamid.A")) + "\n");
    expect(() => new IngressStore(path)).toThrow(/malformed line 1/);
    expect(() => new IngressStore(path)).toThrow(/ingress\.jsonl/);
  });

  it("startup compaction drops processed records but keeps their wamids deduped", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    store.admit(rec("wamid.A"));
    store.markProcessed("wamid.A");
    store.close();
    const restarted = new IngressStore(path); // compacts on load
    expect(restarted.unprocessed()).toEqual([]);
    expect(restarted.admit(rec("wamid.A"))).toBe(false);
    restarted.close();
  });

  it("eviction NEVER drops a wamid that is still pending", () => {
    const store = new IngressStore(freshPath(), 3);
    store.admit(rec("wamid.PENDING"));
    for (let i = 0; i < 10; i++) {
      store.admit(rec(`wamid.${i}`));
      store.markProcessed(`wamid.${i}`); // eviction pressure from processed entries only
    }
    expect(store.admit(rec("wamid.PENDING"))).toBe(false); // pending is exempt from eviction
    expect(store.unprocessed().map((r) => r.wamid)).toEqual(["wamid.PENDING"]);
    store.close();
  });

  it("the PROCESSED dedupe window is bounded: oldest processed wamids age out", () => {
    const store = new IngressStore(freshPath(), 2);
    for (const id of ["wamid.1", "wamid.2", "wamid.3"]) {
      store.admit(rec(id));
      store.markProcessed(id);
    }
    expect(store.admit(rec("wamid.1"))).toBe(true); // aged out of the processed window
    store.close();
  });

  it("markProcessed on an unknown wamid warns and writes nothing durable", () => {
    const path = freshPath();
    const warnings: string[] = [];
    const store = new IngressStore(path, 5000, (msg) => warnings.push(msg));
    store.markProcessed("wamid.GHOST"); // never admitted
    expect(warnings).toHaveLength(1);
    expect(warnings[0]).toMatch(/wamid\.GHOST/);
    store.close();
    const restarted = new IngressStore(path); // fresh instance on the same file
    expect(restarted.unprocessed()).toEqual([]);
    expect(restarted.admit(rec("wamid.GHOST"))).toBe(true); // not falsely deduped as processed
    restarted.close();
  });

  it("a line that parses as JSON but matches no known record shape is corruption: startup throws", () => {
    const path = freshPath();
    writeFileSync(path, JSON.stringify({ unrelated: "field" }) + "\n");
    expect(() => new IngressStore(path)).toThrow(/unrecognized record/);
    expect(() => new IngressStore(path)).toThrow(/line 1/);
    expect(() => new IngressStore(path)).toThrow(/ingress\.jsonl/);
  });

  it("admit throws on a short write and does not register the wamid", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    forceShortWrite = true;
    try {
      expect(() => store.admit(rec("wamid.SHORT"))).toThrow(/short write/);
    } finally {
      forceShortWrite = false;
    }
    expect(store.admit(rec("wamid.SHORT"))).toBe(true); // failed attempt registered nothing
    store.close();
  });

  it("markProcessed throws on a short write and leaves the wamid pending", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    store.admit(rec("wamid.SHORT2"));
    forceShortWrite = true;
    try {
      expect(() => store.markProcessed("wamid.SHORT2")).toThrow(/short write/);
    } finally {
      forceShortWrite = false;
    }
    expect(store.unprocessed().map((r) => r.wamid)).toEqual(["wamid.SHORT2"]); // still pending
    store.close();
  });

  it("compact throws on a short write of the temp file and still closes the temp fd (no leak)", () => {
    const path = freshPath();
    const store = new IngressStore(path);
    store.admit(rec("wamid.A"));
    store.close();
    openedFds.length = 0;
    closedFds.length = 0;
    forceShortWrite = true;
    try {
      expect(() => new IngressStore(path)).toThrow(/short write/);
    } finally {
      forceShortWrite = false;
    }
    expect(openedFds).toHaveLength(1); // only the temp fd was opened before the throw
    expect(closedFds).toEqual(openedFds); // and it was still closed via try/finally
  });

  it("a fresh store with no existing file skips the compaction cycle entirely", () => {
    const path = freshPath();
    openedFds.length = 0;
    const store = new IngressStore(path); // load is a no-op; compact should skip (no file yet)
    // Only the final `openSync(filePath, "a")` should have run — a real compact() would
    // additionally open a temp fd (write) and a directory fd (fsync the rename).
    expect(openedFds).toHaveLength(1);
    store.close();
  });

  it("compacts periodically at runtime, not only at startup (PR #1 review)", () => {
    const path = freshPath();
    // compactEveryNWrites=3: forces a runtime compaction well before any real deployment would.
    const store = new IngressStore(path, 5000, () => {}, 3);
    store.admit(rec("wamid.1"));
    store.admit(rec("wamid.2"));
    store.admit(rec("wamid.3")); // 3rd durable write triggers maybeCompact()
    // A live append fd survives the runtime compaction's close+rename+reopen — the store keeps working.
    expect(store.admit(rec("wamid.4"))).toBe(true);
    store.markProcessed("wamid.1");
    store.close();

    const restarted = new IngressStore(path);
    expect(restarted.unprocessed().map((r) => r.wamid).sort()).toEqual(["wamid.2", "wamid.3", "wamid.4"]);
    expect(restarted.admit(rec("wamid.1"))).toBe(false); // processed wamid survived the runtime compaction
    restarted.close();
  });
});
