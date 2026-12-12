from __future__ import annotations

import hashlib
import json
import os
import signal
import threading
import time
from pathlib import Path
from typing import Any, Callable

from instagrapi import Client
from instagrapi.exceptions import (
    AccountSuspended,
    ChallengeRequired,
    ClientError,
    ClientThrottledError,
    FeedbackRequired,
    LoginRequired,
    PleaseWaitFewMinutes,
)

from account_profile import AccountProfileError
from account_runtime import configure_account_client
from event_source import activity_events_from_inbox
from event_store import EventStore
from session_store import SessionStore

BASE = Path(__file__).resolve().parent
STATE = BASE / ".state"
EVENT_DB = STATE / "events.sqlite3"
STATUS_FILE = STATE / "event_worker_status.json"
SESSION_STORE = SessionStore(STATE)

# Local account-state reconciliation only. This does not call Instagram.
ACCOUNT_RECONCILE_SECONDS = float(os.getenv("IG_ACCOUNT_RECONCILE_SECONDS", "5"))
REALTIME_RECONNECT_SECONDS = float(os.getenv("IG_REALTIME_RECONNECT_SECONDS", "5"))


def meta_path(key: str) -> Path:
    return STATE / f"{key}.meta.json"


def read_meta(key: str) -> dict[str, Any]:
    path = meta_path(key)
    if not path.exists():
        return {}
    try:
        data = json.loads(path.read_text())
        return data if isinstance(data, dict) else {}
    except Exception:
        return {}


def write_meta(key: str, **changes: Any) -> None:
    path = meta_path(key)
    data = read_meta(key)
    data.update(changes)
    tmp = path.with_suffix(path.suffix + ".tmp")
    tmp.write_text(json.dumps(data, separators=(",", ":"), ensure_ascii=False))
    os.chmod(tmp, 0o600)
    tmp.replace(path)
    os.chmod(path, 0o600)


def set_account_state(key: str, state: str, reason: str | None = None) -> None:
    write_meta(
        key,
        state=state,
        state_updated_at=int(time.time()),
        attention_reason=reason,
    )


def load_client(key: str, *, validate: bool = False) -> Client:
    if not SESSION_STORE.exists(key):
        raise LoginRequired("Saved session missing")
    client = SESSION_STORE.load_client(key)
    configure_account_client(key, client)
    if validate:
        client.account_info()
    return client


def save_client(client: Client, key: str) -> None:
    SESSION_STORE.save_client(key, client)


def scalar_fields(payload: Any, allowed: set[str]) -> dict[str, Any]:
    result: dict[str, Any] = {}

    def walk(value: Any) -> None:
        if isinstance(value, dict):
            for name, child in value.items():
                if (
                    name in allowed
                    and name not in result
                    and isinstance(child, (str, int, float, bool, type(None)))
                ):
                    result[name] = child
                walk(child)
        elif isinstance(value, list):
            for child in value:
                walk(child)

    walk(payload)
    return result


def safe_error_name(exc: BaseException) -> str:
    return type(exc).__name__


class AccountWatcher:
    def __init__(self, key: str, status: dict[str, Any], lock: threading.Lock) -> None:
        self.key = key
        self.status = status
        self.lock = lock
        self.stop_event = threading.Event()
        self.thread: threading.Thread | None = None
        self.client: Client | None = None

    def _set_status(self, **changes: Any) -> None:
        with self.lock:
            self.status.setdefault(self.key, {}).update(changes)

    def _block(self, state: str, reason: str, exc: BaseException, **changes: Any) -> None:
        set_account_state(self.key, state, reason)
        self._set_status(blocked=True, last_error=safe_error_name(exc), **changes)

    def start(self) -> None:
        if self.thread and self.thread.is_alive():
            return
        self.stop_event.clear()
        self.thread = threading.Thread(target=self._run, daemon=True)
        self.thread.start()

    def stop(self) -> None:
        self.stop_event.set()

    def _run(self) -> None:
        raise NotImplementedError


class DirectWatcher(AccountWatcher):
    def __init__(
        self,
        key: str,
        store: EventStore,
        status: dict[str, Any],
        lock: threading.Lock,
        wake_activity: Callable[[str], None] | None = None,
    ) -> None:
        super().__init__(key, status, lock)
        self.store = store
        self.wake_activity = wake_activity

    def start(self) -> None:
        if self.thread and self.thread.is_alive():
            return
        self.stop_event.clear()
        self.thread = threading.Thread(
            target=self._run,
            name=f"ig-direct-{self.key[:8]}",
            daemon=True,
        )
        self.thread.start()

    def stop(self) -> None:
        super().stop()
        if self.client:
            try:
                self.client.realtime_disconnect()
            except Exception:
                pass

    def _handle_message(self, payload: Any) -> None:
        fields = scalar_fields(
            payload,
            {
                "thread_id",
                "item_id",
                "user_id",
                "timestamp",
                "item_type",
                "text",
                "path",
                "op",
                "client_context",
            },
        )
        path = str(fields.get("path") or "")
        parts = [part for part in path.split("/") if part]

        if "reactions" in parts:
            idx = parts.index("reactions")
            target_item_id = parts[idx - 1] if idx >= 1 else None
            reaction_kind = parts[idx + 1] if idx + 1 < len(parts) else None
            reactor_id = parts[idx + 2] if idx + 2 < len(parts) else None
            if self.client is not None and reactor_id == str(self.client.user_id):
                return
            reaction = {
                "thread_id": fields.get("thread_id"),
                "target_item_id": target_item_id,
                "reactor_id": reactor_id,
                "reaction_kind": reaction_kind,
                "op": fields.get("op"),
                "timestamp": fields.get("timestamp"),
            }
            reaction = {k: v for k, v in reaction.items() if v not in (None, "")}
            provider_key = hashlib.sha256(
                json.dumps(reaction, sort_keys=True, separators=(",", ":")).encode()
            ).hexdigest()
            if self.store.emit(
                account_key=self.key,
                event_type="direct.reaction",
                provider_key=provider_key,
                payload=reaction,
                source="direct",
            ):
                self._set_status(last_event_at=int(time.time()), last_event_type="direct.reaction")
            return

        if str(fields.get("item_type") or "") == "action_log":
            return
        sender = fields.get("user_id")
        if sender is not None and self.client is not None and str(sender) == str(self.client.user_id):
            return
        if sender is None and not fields.get("item_id"):
            return

        provider_identity = str(
            fields.get("item_id")
            or fields.get("client_context")
            or json.dumps(fields, sort_keys=True, separators=(",", ":"))
        )
        provider_key = hashlib.sha256(provider_identity.encode()).hexdigest()
        if self.store.emit(
            account_key=self.key,
            event_type="direct.received",
            provider_key=provider_key,
            payload=fields,
            source="direct",
        ):
            self._set_status(last_event_at=int(time.time()), last_event_type="direct.received")

    def _handle_realtime_sub(self, payload: Any) -> None:
        if not self.wake_activity:
            return
        try:
            rendered = json.dumps(payload, sort_keys=True, default=str).lower()
        except Exception:
            return
        if any(
            marker in rendered
            for marker in ("comment", "mention", "user_tag", "tagged", "like", "follow")
        ):
            self._set_status(last_realtime_activity_at=int(time.time()))
            self.wake_activity(self.key)

    def _run(self) -> None:
        while not self.stop_event.is_set():
            client: Client | None = None
            try:
                client = load_client(self.key)
                self.client = client
                client.realtime_on("message", self._handle_message)
                client.realtime_on("realtime_sub", self._handle_realtime_sub)
                realtime = client.realtime_connect()
                realtime.direct_subscribe(amount=1)
                self._set_status(
                    direct_connected=True,
                    direct_connected_at=int(time.time()),
                    last_error=None,
                    blocked=False,
                )
                while not self.stop_event.is_set():
                    try:
                        realtime.read_once()
                    except TimeoutError:
                        if not realtime.ping():
                            raise ConnectionError("Realtime MQTT keepalive failed")
            except AccountProfileError as exc:
                self._block(
                    "degraded",
                    "connection_profile_drift",
                    exc,
                    direct_connected=False,
                )
                return
            except (AccountSuspended, ChallengeRequired) as exc:
                self._block(
                    "attention_required",
                    "official_verification",
                    exc,
                    direct_connected=False,
                )
                return
            except LoginRequired as exc:
                self._block("reconnect_required", "session_expired", exc, direct_connected=False)
                return
            except (PleaseWaitFewMinutes, ClientThrottledError, FeedbackRequired) as exc:
                self._block(
                    "temporarily_limited",
                    "instagram_safety_limit",
                    exc,
                    direct_connected=False,
                )
                return
            except Exception as exc:
                blocked = str(read_meta(self.key).get("state") or "") != "connected"
                self._set_status(
                    direct_connected=False,
                    last_error=safe_error_name(exc),
                    blocked=blocked,
                )
                if blocked or self.stop_event.wait(REALTIME_RECONNECT_SECONDS):
                    return
            finally:
                if client:
                    try:
                        client.realtime_disconnect()
                    except Exception:
                        pass
                self.client = None


class PushWatcher(AccountWatcher):
    """FBNS is a wake-up channel only. Canonical activity is fetched once per push."""

    def __init__(
        self,
        key: str,
        status: dict[str, Any],
        lock: threading.Lock,
        wake_activity: Callable[[str], None],
    ) -> None:
        super().__init__(key, status, lock)
        self.wake_activity = wake_activity

    def start(self) -> None:
        if self.thread and self.thread.is_alive():
            return
        self.stop_event.clear()
        self.thread = threading.Thread(
            target=self._run,
            name=f"ig-push-{self.key[:8]}",
            daemon=True,
        )
        self.thread.start()

    def stop(self) -> None:
        super().stop()
        if self.client:
            try:
                self.client.fbns_disconnect()
            except Exception:
                pass

    def _handle_push(self, payload: Any) -> None:
        collapse_key = ""
        if isinstance(payload, dict):
            collapse_key = str(payload.get("collapse_key") or "")
        self._set_status(
            last_push_at=int(time.time()),
            last_push_collapse_key=collapse_key or None,
        )
        if collapse_key != "direct_v2_message":
            self.wake_activity(self.key)

    def _run(self) -> None:
        while not self.stop_event.is_set():
            client: Client | None = None
            try:
                client = load_client(self.key)
                self.client = client
                client.fbns_on("push", self._handle_push)
                fbns = client.fbns_connect(register=True)
                save_client(client, self.key)
                self._set_status(
                    push_connected=True,
                    push_connected_at=int(time.time()),
                    last_error=None,
                    blocked=False,
                )
                # Repair any activity that may have arrived while FBNS was down.
                self.wake_activity(self.key)
                while not self.stop_event.is_set():
                    try:
                        client.fbns_read_once()
                    except TimeoutError:
                        if not fbns.ping():
                            raise ConnectionError("FBNS keepalive failed")
            except AccountProfileError as exc:
                self._block(
                    "degraded",
                    "connection_profile_drift",
                    exc,
                    push_connected=False,
                )
                return
            except (AccountSuspended, ChallengeRequired) as exc:
                self._block(
                    "attention_required",
                    "official_verification",
                    exc,
                    push_connected=False,
                )
                return
            except LoginRequired as exc:
                self._block("reconnect_required", "session_expired", exc, push_connected=False)
                return
            except (PleaseWaitFewMinutes, ClientThrottledError, FeedbackRequired) as exc:
                self._block(
                    "temporarily_limited",
                    "instagram_safety_limit",
                    exc,
                    push_connected=False,
                )
                return
            except Exception as exc:
                blocked = str(read_meta(self.key).get("state") or "") != "connected"
                self._set_status(
                    push_connected=False,
                    last_error=safe_error_name(exc),
                    blocked=blocked,
                )
                if blocked or self.stop_event.wait(REALTIME_RECONNECT_SECONDS):
                    return
            finally:
                if client:
                    try:
                        client.fbns_disconnect()
                    except Exception:
                        pass
                self.client = None


class EventWorker:
    def __init__(self) -> None:
        STATE.mkdir(parents=True, exist_ok=True, mode=0o700)
        self.store = EventStore(EVENT_DB, secret_box=SESSION_STORE.secrets)
        self.stop_event = threading.Event()
        self.status_lock = threading.Lock()
        self.status: dict[str, dict[str, Any]] = {}
        self.direct: dict[str, DirectWatcher] = {}
        self.push: dict[str, PushWatcher] = {}
        self.activity_wake_lock = threading.Lock()
        self.activity_wake: set[str] = set()
        self.started_at = int(time.time())

    def _connected_accounts(self) -> set[str]:
        keys: set[str] = set()
        for path in STATE.glob("*.meta.json"):
            key = path.name.removesuffix(".meta.json")
            meta = read_meta(key)
            if meta.get("state") == "connected" and SESSION_STORE.exists(key):
                keys.add(key)
        return keys

    def wake_activity(self, key: str) -> None:
        with self.activity_wake_lock:
            self.activity_wake.add(key)

    def _reconcile_accounts(self) -> None:
        active_keys = self._connected_accounts()
        for key in active_keys:
            if key not in self.direct:
                self.direct[key] = DirectWatcher(
                    key,
                    self.store,
                    self.status,
                    self.status_lock,
                    self.wake_activity,
                )
                self.direct[key].start()
            elif self.direct[key].thread and not self.direct[key].thread.is_alive():
                self.direct[key].start()

            if key not in self.push:
                self.push[key] = PushWatcher(key, self.status, self.status_lock, self.wake_activity)
                self.push[key].start()
                # One initial fetch establishes the baseline. No periodic polling follows.
                self.wake_activity(key)
            elif self.push[key].thread and not self.push[key].thread.is_alive():
                self.push[key].start()

        for key in list(self.direct):
            if key not in active_keys:
                self.direct.pop(key).stop()
        for key in list(self.push):
            if key not in active_keys:
                self.push.pop(key).stop()
                with self.status_lock:
                    self.status.pop(key, None)

    def _reconcile_activity(self, key: str) -> None:
        if read_meta(key).get("state") != "connected":
            return
        try:
            client = load_client(key)
            raw = client.news_inbox_v1(mark_as_seen=False)
            events = activity_events_from_inbox(key, raw if isinstance(raw, dict) else {})
            cursor = self.store.get_cursor(key, "activity")
            if cursor is None:
                for event in events:
                    self.store.mark_seen(key, "activity", event.event_id)
                self.store.set_cursor(key, "activity", {"bootstrapped": True, "at": int(time.time())})
            else:
                for event in events:
                    if self.store.is_seen(key, "activity", event.event_id):
                        continue
                    actor_id = str(event.data.get("actor_id") or "")
                    if actor_id and actor_id == str(client.user_id):
                        self.store.mark_seen(key, "activity", event.event_id)
                        continue
                    payload = {"occurred_at": event.occurred_at, **event.data}
                    if self.store.emit(
                        account_key=key,
                        event_type=event.type,
                        provider_key=event.event_id,
                        payload=payload,
                        source="activity",
                    ):
                        with self.status_lock:
                            self.status.setdefault(key, {}).update(
                                last_event_at=int(time.time()),
                                last_event_type=event.type,
                            )
            save_client(client, key)
            with self.status_lock:
                self.status.setdefault(key, {}).update(
                    activity_reconciled_at=int(time.time()),
                    activity_healthy=True,
                    last_error=None,
                    blocked=False,
                )
        except AccountProfileError as exc:
            set_account_state(key, "degraded", "connection_profile_drift")
            with self.status_lock:
                self.status.setdefault(key, {}).update(
                    activity_healthy=False,
                    blocked=True,
                    last_error=safe_error_name(exc),
                )
        except (AccountSuspended, ChallengeRequired) as exc:
            set_account_state(key, "attention_required", "official_verification")
            with self.status_lock:
                self.status.setdefault(key, {}).update(
                    activity_healthy=False,
                    blocked=True,
                    last_error=safe_error_name(exc),
                )
        except LoginRequired as exc:
            set_account_state(key, "reconnect_required", "session_expired")
            with self.status_lock:
                self.status.setdefault(key, {}).update(
                    activity_healthy=False,
                    blocked=True,
                    last_error=safe_error_name(exc),
                )
        except (PleaseWaitFewMinutes, ClientThrottledError, FeedbackRequired) as exc:
            set_account_state(key, "temporarily_limited", "instagram_safety_limit")
            with self.status_lock:
                self.status.setdefault(key, {}).update(
                    activity_healthy=False,
                    blocked=True,
                    last_error=safe_error_name(exc),
                )
        except ClientError as exc:
            with self.status_lock:
                self.status.setdefault(key, {}).update(
                    activity_healthy=False,
                    last_error=safe_error_name(exc),
                )
        except Exception as exc:
            with self.status_lock:
                self.status.setdefault(key, {}).update(
                    activity_healthy=False,
                    last_error=safe_error_name(exc),
                )

    def _drain_activity_wakes(self) -> None:
        with self.activity_wake_lock:
            keys = list(self.activity_wake)
            self.activity_wake.clear()
        for key in keys:
            self._reconcile_activity(key)

    def _write_status(self) -> None:
        with self.status_lock:
            accounts = {
                key: {**value, "pending_events": self.store.pending_count(key)}
                for key, value in self.status.items()
            }
        payload = {
            "running": True,
            "pid": os.getpid(),
            "started_at": self.started_at,
            "updated_at": int(time.time()),
            "event_mode": "event_first",
            "periodic_activity_polling": False,
            "accounts": accounts,
        }
        tmp = STATUS_FILE.with_suffix(".json.tmp")
        tmp.write_text(json.dumps(payload, separators=(",", ":"), ensure_ascii=False))
        os.chmod(tmp, 0o600)
        tmp.replace(STATUS_FILE)
        os.chmod(STATUS_FILE, 0o600)

    def stop(self) -> None:
        self.stop_event.set()
        for watcher in list(self.direct.values()):
            watcher.stop()
        for watcher in list(self.push.values()):
            watcher.stop()
        payload = {
            "running": False,
            "pid": os.getpid(),
            "started_at": self.started_at,
            "updated_at": int(time.time()),
            "event_mode": "event_first",
            "periodic_activity_polling": False,
            "accounts": {},
        }
        tmp = STATUS_FILE.with_suffix(".json.tmp")
        tmp.write_text(json.dumps(payload, separators=(",", ":")))
        os.chmod(tmp, 0o600)
        tmp.replace(STATUS_FILE)

    def run(self) -> None:
        next_accounts = 0.0
        next_status = 0.0
        while not self.stop_event.is_set():
            now = time.monotonic()
            if now >= next_accounts:
                self._reconcile_accounts()
                next_accounts = now + ACCOUNT_RECONCILE_SECONDS
            self._drain_activity_wakes()
            if now >= next_status:
                self._write_status()
                next_status = now + 2
            self.stop_event.wait(0.5)


def main() -> None:
    worker = EventWorker()

    def request_stop(_signum: int, _frame: Any) -> None:
        worker.stop_event.set()

    signal.signal(signal.SIGTERM, request_stop)
    signal.signal(signal.SIGINT, request_stop)
    try:
        worker.run()
    finally:
        worker.stop()


if __name__ == "__main__":
    main()
