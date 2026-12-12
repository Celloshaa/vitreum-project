from __future__ import annotations

import json
import os
import sqlite3
import threading
import time
from pathlib import Path
from typing import Any

from secure_state import SecretBox


class EventStore:
    """Durable, deduplicated event outbox for the Instagram connection worker."""

    def __init__(self, path: Path, *, secret_box: SecretBox | None = None) -> None:
        self.path = Path(path)
        self.path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
        self.secret_box = secret_box
        self._lock = threading.Lock()
        self._init_db()
        try:
            os.chmod(self.path, 0o600)
        except OSError:
            pass

    def _encode_payload(self, payload: dict[str, Any]) -> str:
        plain = json.dumps(payload, separators=(",", ":"), ensure_ascii=False)
        if not self.secret_box:
            return plain
        return "enc:v1:" + self.secret_box.seal_text(plain)

    def _decode_payload(self, value: str) -> dict[str, Any]:
        raw = value
        if raw.startswith("enc:v1:"):
            if not self.secret_box:
                raise ValueError("Encrypted event payload requires a secret box")
            raw = self.secret_box.open_text(raw.removeprefix("enc:v1:"))
        data = json.loads(raw)
        return data if isinstance(data, dict) else {}

    def _connect(self) -> sqlite3.Connection:
        con = sqlite3.connect(self.path, timeout=30)
        con.row_factory = sqlite3.Row
        con.execute("PRAGMA journal_mode=WAL")
        con.execute("PRAGMA synchronous=NORMAL")
        return con

    def _init_db(self) -> None:
        with self._lock, self._connect() as con:
            con.executescript(
                """
                CREATE TABLE IF NOT EXISTS events (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    account_key TEXT NOT NULL,
                    event_type TEXT NOT NULL,
                    provider_key TEXT NOT NULL,
                    payload_json TEXT NOT NULL,
                    created_at INTEGER NOT NULL,
                    status TEXT NOT NULL DEFAULT 'pending',
                    processed_at INTEGER,
                    UNIQUE(account_key, event_type, provider_key)
                );

                CREATE INDEX IF NOT EXISTS idx_events_status_created
                ON events(status, created_at, id);

                CREATE TABLE IF NOT EXISTS seen (
                    account_key TEXT NOT NULL,
                    source TEXT NOT NULL,
                    provider_key TEXT NOT NULL,
                    seen_at INTEGER NOT NULL,
                    PRIMARY KEY(account_key, source, provider_key)
                );

                CREATE TABLE IF NOT EXISTS cursors (
                    account_key TEXT NOT NULL,
                    source TEXT NOT NULL,
                    value_json TEXT NOT NULL,
                    updated_at INTEGER NOT NULL,
                    PRIMARY KEY(account_key, source)
                );
                """
            )
            if self.secret_box:
                rows = con.execute(
                    "SELECT id,payload_json FROM events"
                ).fetchall()
                for row in rows:
                    raw = str(row["payload_json"] or "")
                    if raw.startswith("enc:v1:"):
                        continue
                    try:
                        payload = json.loads(raw)
                    except Exception:
                        continue
                    if not isinstance(payload, dict):
                        continue
                    con.execute(
                        "UPDATE events SET payload_json=? WHERE id=?",
                        (self._encode_payload(payload), int(row["id"])),
                    )

    def is_seen(self, account_key: str, source: str, provider_key: str) -> bool:
        with self._lock, self._connect() as con:
            row = con.execute(
                "SELECT 1 FROM seen WHERE account_key=? AND source=? AND provider_key=?",
                (account_key, source, provider_key),
            ).fetchone()
            return row is not None

    def mark_seen(self, account_key: str, source: str, provider_key: str) -> None:
        with self._lock, self._connect() as con:
            con.execute(
                """
                INSERT OR IGNORE INTO seen(account_key, source, provider_key, seen_at)
                VALUES(?,?,?,?)
                """,
                (account_key, source, provider_key, int(time.time())),
            )

    def get_cursor(self, account_key: str, source: str) -> dict[str, Any] | None:
        with self._lock, self._connect() as con:
            row = con.execute(
                "SELECT value_json FROM cursors WHERE account_key=? AND source=?",
                (account_key, source),
            ).fetchone()
        if not row:
            return None
        try:
            value = json.loads(row["value_json"])
            return value if isinstance(value, dict) else None
        except Exception:
            return None

    def set_cursor(self, account_key: str, source: str, value: dict[str, Any]) -> None:
        encoded = json.dumps(value, separators=(",", ":"), ensure_ascii=False)
        now = int(time.time())
        with self._lock, self._connect() as con:
            con.execute(
                """
                INSERT INTO cursors(account_key, source, value_json, updated_at)
                VALUES(?,?,?,?)
                ON CONFLICT(account_key, source)
                DO UPDATE SET value_json=excluded.value_json, updated_at=excluded.updated_at
                """,
                (account_key, source, encoded, now),
            )

    def emit(
        self,
        *,
        account_key: str,
        event_type: str,
        provider_key: str,
        payload: dict[str, Any],
        source: str,
    ) -> bool:
        encoded = self._encode_payload(payload)
        now = int(time.time())
        inserted = False
        with self._lock, self._connect() as con:
            cur = con.execute(
                """
                INSERT OR IGNORE INTO events(
                    account_key,event_type,provider_key,payload_json,created_at,status
                ) VALUES(?,?,?,?,?,'pending')
                """,
                (account_key, event_type, provider_key, encoded, now),
            )
            inserted = cur.rowcount == 1
            con.execute(
                """
                INSERT OR IGNORE INTO seen(account_key, source, provider_key, seen_at)
                VALUES(?,?,?,?)
                """,
                (account_key, source, provider_key, now),
            )
        return inserted

    def list_pending(self, limit: int = 50) -> list[dict[str, Any]]:
        limit = max(1, min(int(limit), 500))
        with self._lock, self._connect() as con:
            rows = con.execute(
                """
                SELECT id,account_key,event_type,provider_key,payload_json,created_at,status
                FROM events
                WHERE status='pending'
                ORDER BY id ASC
                LIMIT ?
                """,
                (limit,),
            ).fetchall()
        items: list[dict[str, Any]] = []
        for row in rows:
            try:
                payload = self._decode_payload(str(row["payload_json"]))
            except Exception:
                payload = {}
            items.append(
                {
                    "id": row["id"],
                    "account_key": row["account_key"],
                    "event_type": row["event_type"],
                    "provider_key": row["provider_key"],
                    "payload": payload,
                    "created_at": row["created_at"],
                    "status": row["status"],
                }
            )
        return items

    def ack(self, event_id: int) -> bool:
        now = int(time.time())
        with self._lock, self._connect() as con:
            cur = con.execute(
                """
                UPDATE events
                SET status='processed', processed_at=?
                WHERE id=? AND status='pending'
                """,
                (now, int(event_id)),
            )
            return cur.rowcount == 1

    def delete_account(self, account_key: str) -> None:
        with self._lock, self._connect() as con:
            con.execute("DELETE FROM events WHERE account_key=?", (account_key,))
            con.execute("DELETE FROM seen WHERE account_key=?", (account_key,))
            con.execute("DELETE FROM cursors WHERE account_key=?", (account_key,))

    def pending_count(self, account_key: str | None = None) -> int:
        with self._lock, self._connect() as con:
            if account_key:
                row = con.execute(
                    "SELECT COUNT(*) AS c FROM events WHERE status='pending' AND account_key=?",
                    (account_key,),
                ).fetchone()
            else:
                row = con.execute(
                    "SELECT COUNT(*) AS c FROM events WHERE status='pending'"
                ).fetchone()
        return int(row["c"] if row else 0)
