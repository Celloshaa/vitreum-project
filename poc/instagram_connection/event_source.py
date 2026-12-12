from __future__ import annotations

import hashlib
import json
from dataclasses import asdict, dataclass
from datetime import datetime
from typing import Any, Iterable


@dataclass(frozen=True)
class NormalizedEvent:
    event_id: str
    account_key: str
    type: str
    source: str
    occurred_at: int
    data: dict[str, Any]

    def as_dict(self) -> dict[str, Any]:
        return asdict(self)


def _timestamp(value: Any) -> int:
    if isinstance(value, datetime):
        return int(value.timestamp())
    try:
        ts = int(float(value or 0))
    except (TypeError, ValueError):
        return 0
    if ts > 10_000_000_000:
        ts //= 1000
    return ts


def _stable_event_id(
    account_key: str,
    event_type: str,
    native_id: str,
    occurred_at: int,
    *,
    discriminator: str = "",
) -> str:
    seed = "|".join(
        (account_key, event_type, native_id, str(occurred_at), discriminator)
    )
    return hashlib.sha256(seed.encode()).hexdigest()[:32]


def _media_id(value: Any) -> str | None:
    if isinstance(value, (list, tuple)):
        for item in value:
            found = _media_id(item)
            if found:
                return found
        return None
    if isinstance(value, dict):
        for key in ("id", "pk", "media_id"):
            if value.get(key) not in (None, ""):
                return str(value[key])
        for key in ("media", "items"):
            found = _media_id(value.get(key))
            if found:
                return found
        return None
    if isinstance(value, (str, int)) and value not in (None, ""):
        return str(value)
    return None


def _activity_event_type(notif_name: str) -> str:
    name = (notif_name or "").strip().lower()
    explicit = {
        "comment": "comment.received",
        "comment_like": "comment.liked",
        "post_like": "media.liked",
        "story_like": "story.liked",
        "user_followed": "follower.new",
        "private_user_follow_request": "follow.requested",
        "reply_to_comment_with_threading": "comment.replied",
    }
    if name in explicit:
        return explicit[name]
    if "reply" in name and "comment" in name:
        return "comment.replied"
    if "mention" in name:
        return "mention.received"
    if "tag" in name:
        return "tag.received"
    if "follow" in name:
        return "follower.activity"
    if "like" in name:
        return "reaction.liked"
    return "notification.received"


def activity_events_from_inbox(
    account_key: str,
    payload: dict[str, Any],
    *,
    after_timestamp: int = 0,
) -> list[NormalizedEvent]:
    """Normalize Instagram activity feed items into stable agent-facing events.

    Unknown ``notif_name`` values are intentionally preserved as generic
    notifications instead of being dropped.  This is important because the
    private feed changes independently of the library.
    """
    events: list[NormalizedEvent] = []
    seen: set[str] = set()

    for collection in ("priority_stories", "new_stories", "old_stories", "friend_request_stories"):
        items = payload.get(collection) or []
        if not isinstance(items, list):
            continue
        for item in items:
            if not isinstance(item, dict):
                continue
            args = item.get("args") if isinstance(item.get("args"), dict) else {}
            notif_name = str(item.get("notif_name") or "").strip()
            occurred_at = _timestamp(args.get("timestamp"))
            if occurred_at and occurred_at <= after_timestamp:
                continue

            native_id = str(
                args.get("comment_id")
                or args.get("tuuid")
                or item.get("pk")
                or item.get("ndid")
                or ""
            )
            media_id = _media_id(args.get("media"))
            if not native_id:
                native_id = media_id or ""
            if not native_id:
                continue

            event_type = _activity_event_type(notif_name)
            event_id = _stable_event_id(
                account_key,
                event_type,
                native_id,
                occurred_at,
                discriminator=notif_name,
            )
            if event_id in seen:
                continue
            seen.add(event_id)

            data = {
                "notif_name": notif_name or None,
                "story_type": item.get("story_type"),
                "media_id": media_id,
                "actor_id": str(args.get("profile_id") or "") or None,
                "actor_username": args.get("profile_name") or None,
                "comment_id": str(args.get("comment_id") or "") or None,
                "comment_ids": [
                    str(value) for value in (args.get("comment_ids") or []) if value
                ],
                "reply_to_comment_id": str(args.get("reply_comment_id") or "") or None,
                "comment_text": args.get("comment_text") or None,
            }
            data = {key: value for key, value in data.items() if value not in (None, [], "")}

            events.append(
                NormalizedEvent(
                    event_id=event_id,
                    account_key=account_key,
                    type=event_type,
                    source="news_inbox",
                    occurred_at=occurred_at,
                    data=data,
                )
            )

    events.sort(key=lambda event: (event.occurred_at, event.event_id))
    return events


def direct_messages_from_threads(
    account_key: str,
    threads: Iterable[Any],
    *,
    own_user_id: str | int,
    after_timestamp: int = 0,
    source: str = "direct_sync",
) -> list[NormalizedEvent]:
    """Use Direct HTTP models as the canonical source after an MQTT/FBNS wake-up."""
    own_user_id = str(own_user_id)
    events: list[NormalizedEvent] = []
    seen: set[str] = set()

    for thread in threads:
        thread_id = str(getattr(thread, "id", "") or getattr(thread, "pk", "") or "")
        for message in getattr(thread, "messages", []) or []:
            message_id = str(getattr(message, "id", "") or "")
            if not message_id:
                continue
            sender_id = str(getattr(message, "user_id", "") or "")
            if sender_id == own_user_id or bool(getattr(message, "is_sent_by_viewer", False)):
                continue
            occurred_at = _timestamp(getattr(message, "timestamp", None))
            if occurred_at and occurred_at <= after_timestamp:
                continue
            event_id = _stable_event_id(
                account_key,
                "direct.received",
                message_id,
                occurred_at,
                discriminator=thread_id,
            )
            if event_id in seen:
                continue
            seen.add(event_id)
            events.append(
                NormalizedEvent(
                    event_id=event_id,
                    account_key=account_key,
                    type="direct.received",
                    source=source,
                    occurred_at=occurred_at,
                    data={
                        "thread_id": thread_id or None,
                        "message_id": message_id,
                        "sender_id": sender_id or None,
                        "item_type": getattr(message, "item_type", None),
                        "text": getattr(message, "text", None),
                    },
                )
            )

    events.sort(key=lambda event: (event.occurred_at, event.event_id))
    return events


def direct_wakeup_from_realtime(
    account_key: str,
    payload: dict[str, Any],
) -> NormalizedEvent:
    """Realtime payloads are wake-up hints; canonical content comes from Direct sync."""
    digest = hashlib.sha256(
        json.dumps(payload, sort_keys=True, default=str).encode()
    ).hexdigest()[:24]
    return NormalizedEvent(
        event_id=_stable_event_id(account_key, "direct.wakeup", digest, 0),
        account_key=account_key,
        type="direct.wakeup",
        source="realtime_mqtt",
        occurred_at=0,
        data={},
    )


def direct_wakeup_from_fbns(
    account_key: str,
    payload: dict[str, Any],
) -> NormalizedEvent | None:
    """Treat FBNS as a wake-up hint; fetch/sync Direct before triggering an agent."""
    collapse_key = str(payload.get("collapse_key") or "")
    if collapse_key != "direct_v2_message":
        return None
    occurred_at = _timestamp(
        payload.get("timestamp")
        or payload.get("time")
        or payload.get("sent_time")
    )
    native_id = str(
        payload.get("message_id")
        or payload.get("thread_id")
        or collapse_key
    )
    event_id = _stable_event_id(
        account_key,
        "direct.wakeup",
        native_id,
        occurred_at,
        discriminator=collapse_key,
    )
    return NormalizedEvent(
        event_id=event_id,
        account_key=account_key,
        type="direct.wakeup",
        source="fbns",
        occurred_at=occurred_at,
        data={},
    )
