"""Durable single-slot scheduler for Community dry-run directives."""

from __future__ import annotations

import json
import secrets
import sqlite3
from collections.abc import Iterable
from datetime import UTC, datetime, timedelta
from pathlib import Path

from .contracts import (
    ClaimedDirective,
    CommunityDirective,
    CustomerExecutionBinding,
    DirectiveStatus,
)


def _utcnow() -> datetime:
    return datetime.now(UTC)


def _iso(value: datetime) -> str:
    if value.tzinfo is None:
        raise ValueError("datetime must be timezone-aware")
    return value.astimezone(UTC).isoformat()


def _parse(value: str | None) -> datetime | None:
    return datetime.fromisoformat(value) if value else None


class SQLiteCommunityScheduler:
    """One durable runtime lease shared by all queued customer directives."""

    def __init__(self, path: str | Path) -> None:
        self.path = Path(path)
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self._ensure_schema()

    def _connect(self) -> sqlite3.Connection:
        db = sqlite3.connect(self.path)
        db.row_factory = sqlite3.Row
        db.execute("PRAGMA journal_mode=WAL")
        return db

    def _ensure_schema(self) -> None:
        with self._connect() as db:
            db.executescript(
                """
                CREATE TABLE IF NOT EXISTS community_directives (
                    directive_id TEXT PRIMARY KEY,
                    customer_id TEXT NOT NULL,
                    profile_id TEXT NOT NULL,
                    route_id TEXT NOT NULL,
                    directive_json TEXT NOT NULL,
                    binding_json TEXT NOT NULL,
                    coach_rank INTEGER NOT NULL,
                    not_before TEXT NOT NULL,
                    expires_at TEXT,
                    status TEXT NOT NULL,
                    lease_owner TEXT,
                    lease_token TEXT,
                    lease_until TEXT,
                    created_at TEXT NOT NULL,
                    completed_at TEXT,
                    result_json TEXT
                );
                CREATE INDEX IF NOT EXISTS idx_community_directives_due
                    ON community_directives(status, not_before, coach_rank);
                CREATE INDEX IF NOT EXISTS idx_community_directives_customer
                    ON community_directives(customer_id, status);

                CREATE TABLE IF NOT EXISTS community_runtime_lease (
                    slot_id INTEGER PRIMARY KEY CHECK(slot_id = 1),
                    owner TEXT NOT NULL,
                    token TEXT NOT NULL,
                    customer_id TEXT NOT NULL,
                    profile_id TEXT NOT NULL,
                    route_id TEXT NOT NULL,
                    heartbeat_at TEXT NOT NULL,
                    lease_until TEXT NOT NULL
                );
                """
            )

    def enqueue(
        self,
        directive: CommunityDirective,
        binding: CustomerExecutionBinding,
        *,
        now: datetime | None = None,
    ) -> bool:
        if directive.customer_id != binding.customer_id:
            raise ValueError("directive/binding customer mismatch")
        created_at = now or _utcnow()
        payload = directive.model_copy(update={"status": DirectiveStatus.QUEUED})
        with self._connect() as db:
            cursor = db.execute(
                """
                INSERT OR IGNORE INTO community_directives (
                    directive_id, customer_id, profile_id, route_id,
                    directive_json, binding_json, coach_rank,
                    not_before, expires_at, status, created_at
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """,
                (
                    directive.directive_id,
                    directive.customer_id,
                    binding.profile_id,
                    binding.route_id,
                    payload.model_dump_json(),
                    binding.model_dump_json(),
                    directive.coach_rank,
                    _iso(directive.not_before),
                    _iso(directive.expires_at) if directive.expires_at else None,
                    DirectiveStatus.QUEUED.value,
                    _iso(created_at),
                ),
            )
            return cursor.rowcount == 1

    def enqueue_many(
        self,
        items: Iterable[tuple[CommunityDirective, CustomerExecutionBinding]],
        *,
        now: datetime | None = None,
    ) -> int:
        inserted = 0
        for directive, binding in items:
            inserted += int(self.enqueue(directive, binding, now=now))
        return inserted

    @staticmethod
    def _recover_expired_locked(db: sqlite3.Connection, now: datetime) -> None:
        now_iso = _iso(now)
        db.execute(
            """
            UPDATE community_directives
            SET status = ?, lease_owner = NULL, lease_token = NULL, lease_until = NULL
            WHERE status = ? AND lease_until IS NOT NULL AND lease_until <= ?
            """,
            (
                DirectiveStatus.QUEUED.value,
                DirectiveStatus.LEASED.value,
                now_iso,
            ),
        )
        db.execute(
            "DELETE FROM community_runtime_lease WHERE lease_until <= ?",
            (now_iso,),
        )
        db.execute(
            """
            UPDATE community_directives
            SET status = ?
            WHERE status = ? AND expires_at IS NOT NULL AND expires_at <= ?
            """,
            (
                DirectiveStatus.EXPIRED.value,
                DirectiveStatus.QUEUED.value,
                now_iso,
            ),
        )

    def recover_expired(self, *, now: datetime | None = None) -> None:
        current = now or _utcnow()
        with self._connect() as db:
            db.execute("BEGIN IMMEDIATE")
            self._recover_expired_locked(db, current)

    def claim_next(
        self,
        worker_id: str,
        *,
        now: datetime | None = None,
        lease_seconds: int = 120,
    ) -> ClaimedDirective | None:
        if lease_seconds <= 0:
            raise ValueError("lease_seconds must be positive")
        current = now or _utcnow()
        lease_until = current + timedelta(seconds=lease_seconds)

        with self._connect() as db:
            db.execute("BEGIN IMMEDIATE")
            self._recover_expired_locked(db, current)

            runtime = db.execute(
                "SELECT * FROM community_runtime_lease WHERE slot_id = 1"
            ).fetchone()
            if runtime is not None and runtime["owner"] != worker_id:
                return None

            row = db.execute(
                """
                SELECT *
                FROM community_directives
                WHERE status = ?
                  AND not_before <= ?
                  AND (expires_at IS NULL OR expires_at > ?)
                ORDER BY coach_rank DESC, not_before ASC, directive_id ASC
                LIMIT 1
                """,
                (
                    DirectiveStatus.QUEUED.value,
                    _iso(current),
                    _iso(current),
                ),
            ).fetchone()
            if row is None:
                return None

            token = secrets.token_hex(16)
            db.execute(
                """
                INSERT INTO community_runtime_lease (
                    slot_id, owner, token, customer_id, profile_id, route_id,
                    heartbeat_at, lease_until
                ) VALUES (1, ?, ?, ?, ?, ?, ?, ?)
                ON CONFLICT(slot_id) DO UPDATE SET
                    owner = excluded.owner,
                    token = excluded.token,
                    customer_id = excluded.customer_id,
                    profile_id = excluded.profile_id,
                    route_id = excluded.route_id,
                    heartbeat_at = excluded.heartbeat_at,
                    lease_until = excluded.lease_until
                """,
                (
                    worker_id,
                    token,
                    row["customer_id"],
                    row["profile_id"],
                    row["route_id"],
                    _iso(current),
                    _iso(lease_until),
                ),
            )
            db.execute(
                """
                UPDATE community_directives
                SET status = ?, lease_owner = ?, lease_token = ?, lease_until = ?
                WHERE directive_id = ? AND status = ?
                """,
                (
                    DirectiveStatus.LEASED.value,
                    worker_id,
                    token,
                    _iso(lease_until),
                    row["directive_id"],
                    DirectiveStatus.QUEUED.value,
                ),
            )

            directive = CommunityDirective.model_validate_json(row["directive_json"])
            directive = directive.model_copy(update={"status": DirectiveStatus.LEASED})
            binding = CustomerExecutionBinding.model_validate_json(row["binding_json"])
            return ClaimedDirective(
                directive=directive,
                binding=binding,
                lease_token=token,
            )

    def heartbeat(
        self,
        worker_id: str,
        lease_token: str,
        *,
        now: datetime | None = None,
        lease_seconds: int = 120,
    ) -> bool:
        current = now or _utcnow()
        lease_until = current + timedelta(seconds=lease_seconds)
        with self._connect() as db:
            db.execute("BEGIN IMMEDIATE")
            runtime = db.execute(
                """
                UPDATE community_runtime_lease
                SET heartbeat_at = ?, lease_until = ?
                WHERE slot_id = 1 AND owner = ? AND token = ?
                """,
                (_iso(current), _iso(lease_until), worker_id, lease_token),
            )
            if runtime.rowcount != 1:
                return False
            db.execute(
                """
                UPDATE community_directives
                SET lease_until = ?
                WHERE status = ? AND lease_owner = ? AND lease_token = ?
                """,
                (
                    _iso(lease_until),
                    DirectiveStatus.LEASED.value,
                    worker_id,
                    lease_token,
                ),
            )
            return True

    def complete(
        self,
        directive_id: str,
        worker_id: str,
        lease_token: str,
        *,
        result: dict[str, object] | None = None,
        now: datetime | None = None,
    ) -> None:
        current = now or _utcnow()
        with self._connect() as db:
            db.execute("BEGIN IMMEDIATE")
            row = db.execute(
                """
                SELECT status, lease_owner, lease_token
                FROM community_directives
                WHERE directive_id = ?
                """,
                (directive_id,),
            ).fetchone()
            if row is None:
                raise KeyError(directive_id)
            if (
                row["status"] != DirectiveStatus.LEASED.value
                or row["lease_owner"] != worker_id
                or row["lease_token"] != lease_token
            ):
                raise RuntimeError("directive lease mismatch")
            db.execute(
                """
                UPDATE community_directives
                SET status = ?, completed_at = ?, result_json = ?,
                    lease_owner = NULL, lease_token = NULL, lease_until = NULL
                WHERE directive_id = ?
                """,
                (
                    DirectiveStatus.COMPLETED.value,
                    _iso(current),
                    json.dumps(result or {}, sort_keys=True),
                    directive_id,
                ),
            )

    def release_runtime(self, worker_id: str) -> bool:
        with self._connect() as db:
            cursor = db.execute(
                "DELETE FROM community_runtime_lease WHERE slot_id = 1 AND owner = ?",
                (worker_id,),
            )
            return cursor.rowcount == 1

    def next_queued_time(self) -> datetime | None:
        with self._connect() as db:
            row = db.execute(
                """
                SELECT MIN(not_before) AS next_at
                FROM community_directives
                WHERE status = ?
                """,
                (DirectiveStatus.QUEUED.value,),
            ).fetchone()
        return _parse(row["next_at"]) if row and row["next_at"] else None

    def status_counts(self) -> dict[str, int]:
        with self._connect() as db:
            rows = db.execute(
                """
                SELECT status, COUNT(*) AS count
                FROM community_directives
                GROUP BY status
                """
            ).fetchall()
        return {str(row["status"]): int(row["count"]) for row in rows}

    def runtime_owner(self) -> str | None:
        with self._connect() as db:
            row = db.execute(
                "SELECT owner FROM community_runtime_lease WHERE slot_id = 1"
            ).fetchone()
        return str(row["owner"]) if row else None
