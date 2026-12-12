from __future__ import annotations

import sqlite3
import tempfile
import threading
import unittest
from pathlib import Path

from event_source import activity_events_from_inbox
from event_store import EventStore
from event_worker import DirectWatcher
from secure_state import SecretBox


class DummyClient:
    user_id = 99


class EventPipelineTests(unittest.TestCase):
    def make_store(self):
        temp = tempfile.TemporaryDirectory()
        root = Path(temp.name)
        box = SecretBox(root)
        store = EventStore(root / "events.sqlite3", secret_box=box)
        return temp, root, store

    def test_activity_notification_mapping_keeps_unknowns(self):
        payload = {
            "priority_stories": [
                {"notif_name": "comment", "pk": "1", "story_type": 12, "args": {"timestamp": 10, "comment_id": "c1"}},
                {"notif_name": "reply_to_comment_with_threading", "pk": "2", "story_type": 109, "args": {"timestamp": 11, "comment_id": "c2"}},
                {"notif_name": "comment_like", "pk": "3", "story_type": 13, "args": {"timestamp": 12, "tuuid": "t3"}},
                {"notif_name": "story_like", "pk": "4", "story_type": 651, "args": {"timestamp": 13, "tuuid": "t4"}},
                {"notif_name": "post_like", "pk": "5", "story_type": 768, "args": {"timestamp": 14, "tuuid": "t5"}},
                {"notif_name": "user_followed", "pk": "6", "story_type": 101, "args": {"timestamp": 15, "tuuid": "t6"}},
                {"notif_name": "future_event_name", "pk": "7", "story_type": 999, "args": {"timestamp": 16, "tuuid": "t7"}},
            ]
        }
        types = {event.type for event in activity_events_from_inbox("account", payload)}
        self.assertEqual(
            types,
            {
                "comment.received",
                "comment.replied",
                "comment.liked",
                "story.liked",
                "media.liked",
                "follower.new",
                "notification.received",
            },
        )

    def test_event_payload_is_encrypted_and_disconnect_cleanup_is_complete(self):
        temp, root, store = self.make_store()
        try:
            self.assertTrue(
                store.emit(
                    account_key="account",
                    event_type="direct.received",
                    provider_key="provider",
                    payload={"text": "secret-message"},
                    source="direct",
                )
            )
            store.set_cursor("account", "activity", {"bootstrapped": True})
            raw = sqlite3.connect(root / "events.sqlite3").execute(
                "SELECT payload_json FROM events"
            ).fetchone()[0]
            self.assertTrue(raw.startswith("enc:v1:"))
            self.assertNotIn("secret-message", raw)
            self.assertEqual(store.list_pending()[0]["payload"]["text"], "secret-message")
            store.delete_account("account")
            self.assertEqual(store.pending_count("account"), 0)
            con = sqlite3.connect(root / "events.sqlite3")
            self.assertEqual(con.execute("SELECT COUNT(*) FROM seen WHERE account_key='account'").fetchone()[0], 0)
            self.assertEqual(con.execute("SELECT COUNT(*) FROM cursors WHERE account_key='account'").fetchone()[0], 0)
            con.close()
        finally:
            temp.cleanup()

    def test_direct_message_and_reaction_are_distinct_and_action_log_is_dropped(self):
        temp, _root, store = self.make_store()
        try:
            status = {}
            watcher = DirectWatcher("account", store, status, threading.Lock())
            watcher.client = DummyClient()

            watcher._handle_message(
                {
                    "message": {
                        "thread_id": "thread",
                        "item_id": "item",
                        "user_id": "10",
                        "timestamp": 100,
                        "item_type": "text",
                        "text": "hello",
                        "path": "/direct_v2/threads/thread/items/item",
                        "op": "add",
                    }
                }
            )
            watcher._handle_message(
                {
                    "path": "/direct_v2/threads/thread/items/target/reactions/likes/10",
                    "thread_id": "thread",
                    "timestamp": 101,
                    "op": "add",
                }
            )
            watcher._handle_message(
                {
                    "message": {
                        "thread_id": "thread",
                        "item_id": "log",
                        "user_id": "10",
                        "timestamp": 101,
                        "item_type": "action_log",
                        "text": "Liked a message",
                        "path": "/direct_v2/threads/thread/items/log",
                        "op": "add",
                    }
                }
            )
            watcher._handle_message(
                {
                    "message": {
                        "thread_id": "thread",
                        "item_id": "own",
                        "user_id": "99",
                        "timestamp": 102,
                        "item_type": "text",
                        "text": "own",
                        "path": "/direct_v2/threads/thread/items/own",
                        "op": "add",
                    }
                }
            )

            types = [item["event_type"] for item in store.list_pending()]
            self.assertEqual(types, ["direct.received", "direct.reaction"])
        finally:
            temp.cleanup()


if __name__ == "__main__":
    unittest.main()
