import {
  closeSync,
  existsSync,
  fsyncSync,
  mkdirSync,
  openSync,
  readFileSync,
  renameSync,
  rmSync,
  writeSync,
} from "node:fs";
import { dirname } from "node:path";
import type { InboundEvent } from "./webhook.js";

export interface QueueRecord {
  wamid: string;
  accountId: string;
  receivedAt: string;
  payload: InboundEvent;
}

/**
 * Plugin-owned durable ingress (P0): append-only JSONL, one record per admitted
 * message event, fsynced BEFORE the webhook route may return 200.
 * Crash-safety invariants (see Task 11 header; each is tested):
 * durability-first admit; atomic temp+rename+dir-fsync compaction; torn FINAL
 * line skipped, mid-file corruption fails loud; pending wamids never evicted.
 * ponytail: single-process, synchronous fs — fine for one gateway; move to a
 * write-ahead worker only if webhook throughput ever makes fsync latency visible.
 */
export class IngressStore {
  private fd: number;
  private seenProcessed = new Set<string>(); // insertion-ordered => oldest evicted first
  private pending = new Map<string, QueueRecord>(); // exempt from eviction
  private writesSinceCompact = 0;

  constructor(
    private readonly filePath: string,
    // A Set<string> of wamids is cheap (tens of bytes each) — bumped from 5000 well past any
    // plausible Meta webhook retry backlog. A full time-based retention window would close the
    // gap completely but is a heavier redesign than this dedupe-window bump.
    // ponytail: still a hard count ceiling, not time-based — revisit if retry windows ever
    // plausibly exceed 100k messages between a delivery and its latest retry.
    private readonly maxSeen = 100_000,
    private readonly warn: (message: string) => void = console.warn,
    // Runtime compaction cadence: rewrites the JSONL file to just {seenSnapshot, pending} every
    // N durable writes, so a long-lived gateway process doesn't grow the file unbounded between
    // restarts (previously: only compacted once, at startup — reported: PR #1 review).
    private readonly compactEveryNWrites = 1000,
  ) {
    mkdirSync(dirname(this.filePath), { recursive: true });
    // Leftover temp file = crash BEFORE the atomic rename: the live file is intact — discard the temp.
    rmSync(this.tmpPath(), { force: true });
    this.load();
    this.compact();
    this.fd = openSync(this.filePath, "a");
  }

  private tmpPath(): string {
    return `${this.filePath}.compact.tmp`;
  }

  private load(): void {
    if (!existsSync(this.filePath)) return;
    const lines = readFileSync(this.filePath, "utf8").split("\n");
    for (let i = 0; i < lines.length; i++) {
      const line = lines[i];
      if (!line.trim()) continue;
      let parsed: unknown;
      try {
        parsed = JSON.parse(line);
      } catch {
        if (lines.slice(i + 1).every((rest) => rest.trim() === "")) {
          this.warn(`[hookmyapp-whatsapp] dropping truncated tail line of ${this.filePath} (crash mid-write)`);
          return; // ONLY the torn FINAL line is tolerated
        }
        throw new Error(
          `[hookmyapp-whatsapp] corrupt ingress queue: malformed line ${i + 1} of ${this.filePath} is not the final line — refusing to silently drop events; inspect or restore the file`,
        );
      }
      const entry = parsed as { wamid?: string; processed?: string; seenSnapshot?: string[] };
      if (Array.isArray(entry.seenSnapshot)) {
        for (const wamid of entry.seenSnapshot) this.rememberProcessed(wamid);
      } else if (typeof entry.processed === "string") {
        this.pending.delete(entry.processed);
        this.rememberProcessed(entry.processed);
      } else if (typeof entry.wamid === "string") {
        this.pending.set(entry.wamid, entry as QueueRecord);
      } else {
        // Parses as JSON but matches none of the known record shapes — same fail-loud
        // treatment as mid-file corruption; silently discarding it would be data loss.
        throw new Error(
          `[hookmyapp-whatsapp] corrupt ingress queue: unrecognized record at line ${i + 1} of ${this.filePath} — refusing to silently drop events; inspect or restore the file`,
        );
      }
    }
  }

  /** Throws if the platform performs a short write, before any state is registered as durable. */
  private writeAll(fd: number, content: string): void {
    const written = writeSync(fd, content);
    const expected = Buffer.byteLength(content, "utf8");
    if (written !== expected) {
      throw new Error(
        `[hookmyapp-whatsapp] short write to ${this.filePath} (fd ${fd}): wrote ${written} of ${expected} bytes`,
      );
    }
  }

  /** Atomic rewrite: snapshot + pending -> same-dir temp -> fsync -> rename -> fsync directory. */
  private compact(): void {
    if (!existsSync(this.filePath)) return; // fresh store, nothing to compact yet
    const lines = [JSON.stringify({ seenSnapshot: [...this.seenProcessed] })];
    for (const record of this.pending.values()) lines.push(JSON.stringify(record));
    let tmpFd: number | undefined;
    let dirFd: number | undefined;
    try {
      tmpFd = openSync(this.tmpPath(), "w");
      this.writeAll(tmpFd, lines.join("\n") + "\n");
      fsyncSync(tmpFd);
      closeSync(tmpFd);
      tmpFd = undefined;
      renameSync(this.tmpPath(), this.filePath); // atomic; the live file is never opened with "w"
      dirFd = openSync(dirname(this.filePath), "r");
      fsyncSync(dirFd); // persist the rename itself
      closeSync(dirFd);
      dirFd = undefined;
    } finally {
      if (tmpFd !== undefined) closeSync(tmpFd);
      if (dirFd !== undefined) closeSync(dirFd);
    }
  }

  /**
   * Runtime-only compaction: the constructor's compact() runs before `this.fd` is opened, but
   * here `this.fd` is already open for append — rewriting the file out from under an open append
   * fd would leave subsequent writes going to the now-unlinked old inode (invisible on disk), so
   * this closes the append fd first and reopens it against the freshly-renamed file afterward.
   */
  private maybeCompact(): void {
    this.writesSinceCompact += 1;
    if (this.writesSinceCompact < this.compactEveryNWrites) return;
    this.writesSinceCompact = 0;
    closeSync(this.fd);
    this.compact();
    this.fd = openSync(this.filePath, "a");
  }

  private rememberProcessed(wamid: string): void {
    this.seenProcessed.add(wamid);
    while (this.seenProcessed.size > this.maxSeen) {
      const oldest = this.seenProcessed.values().next().value;
      if (oldest === undefined) break;
      this.seenProcessed.delete(oldest); // only PROCESSED entries evict; pending is untouchable
    }
  }

  /**
   * Durably admit one event. false = replay (already admitted).
   * ORDER MATTERS: write + fsync FIRST, register in memory ONLY afterwards.
   * A write/fsync throw propagates (route answers 500) with the wamid unregistered,
   * so the sender's retry is re-attempted — never deduped into a false 200.
   */
  admit(record: QueueRecord): boolean {
    if (this.pending.has(record.wamid) || this.seenProcessed.has(record.wamid)) return false;
    this.writeAll(this.fd, JSON.stringify(record) + "\n");
    fsyncSync(this.fd); // durable BEFORE the route handler may return 200
    this.pending.set(record.wamid, record);
    this.maybeCompact();
    return true;
  }

  /**
   * Call ONLY after agent dispatch completed. fsynced so restarts don't re-dispatch.
   * Guarded: a wamid not currently pending is a caller bug (wrong id, double-call, replay
   * dispatched twice) — writing a processed marker for it would durably (and silently)
   * make that wamid un-admittable forever, which is the exact false-dedupe/message-loss
   * failure this store exists to prevent. Warn and return without writing anything.
   */
  markProcessed(wamid: string): void {
    if (!this.pending.has(wamid)) {
      this.warn(`[hookmyapp-whatsapp] markProcessed called for unknown/non-pending wamid ${wamid} in ${this.filePath} — ignoring`);
      return;
    }
    this.writeAll(this.fd, JSON.stringify({ processed: wamid }) + "\n");
    fsyncSync(this.fd);
    this.pending.delete(wamid);
    this.rememberProcessed(wamid);
    this.maybeCompact();
  }

  /** Unprocessed records in admission order — the startup replay set. */
  unprocessed(): QueueRecord[] {
    return [...this.pending.values()];
  }

  close(): void {
    closeSync(this.fd);
  }
}
