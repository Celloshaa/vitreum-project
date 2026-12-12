from __future__ import annotations

import sys
import unittest
from pathlib import Path
from types import SimpleNamespace

POC = Path(__file__).resolve().parent
if str(POC) not in sys.path:
    sys.path.insert(0, str(POC))

from account_profile import AccountProfileError  # noqa: E402
from instagrapi.exceptions import LoginRequired  # noqa: E402
from narrow_fallback_adapter import NarrowFallbackAdapter  # noqa: E402


KEY = "351e4b24df6a07d70088"


class FakeSessionStore:
    def __init__(self, client=None, exists=True):
        self.client = client
        self.present = exists
        self.saved = []

    def exists(self, key):
        return self.present

    def load_client(self, key):
        return self.client

    def save_client(self, key, client):
        self.saved.append((key, client))


class FakeClient:
    def __init__(self):
        self.user_id = "111"
        self.follow_states = []
        self.follow_calls = []
        self.unfollow_calls = []
        self.media_states = []
        self.media_like_calls = []
        self.media_unlike_calls = []
        self.comments_sequences = []
        self.comment_calls = []
        self.comment_delete_calls = []
        self.account = SimpleNamespace(pk="111", username="vitreum_1")
        self.settings = {"user_id": "111"}

    def get_settings(self):
        return dict(self.settings)

    def account_info(self):
        return self.account

    def user_friendship_v1(self, target):
        value = self.follow_states.pop(0)
        if isinstance(value, Exception):
            raise value
        return value

    def user_follow(self, target):
        self.follow_calls.append(target)
        return True

    def user_unfollow(self, target):
        self.unfollow_calls.append(target)
        return True

    def media_info(self, media_pk, use_cache=False):
        return self.media_states.pop(0)

    def media_like(self, media_id):
        self.media_like_calls.append(media_id)
        return True

    def media_unlike(self, media_id):
        self.media_unlike_calls.append(media_id)
        return True

    def media_comments(self, media_id, amount=20):
        return self.comments_sequences.pop(0)

    def media_comment(self, media_id, text):
        self.comment_calls.append((media_id, text))
        return SimpleNamespace(
            pk="123",
            text=text,
            user=SimpleNamespace(pk="111"),
        )

    def comment_bulk_delete(self, media_id, pks):
        self.comment_delete_calls.append((media_id, pks))
        return True


def rel(*, following=False, outgoing_request=False):
    return SimpleNamespace(following=following, outgoing_request=outgoing_request)


def media(*, liked, media_id="m1"):
    return SimpleNamespace(has_liked=liked, id=media_id)


def comment(pk, text, user_id="111"):
    return SimpleNamespace(pk=str(pk), text=text, user=SimpleNamespace(pk=str(user_id)))


class NarrowFallbackAdapterTests(unittest.TestCase):
    def adapter(self, client=None, *, exists=True, profile_configurer=None):
        store = FakeSessionStore(client=client, exists=exists)
        adapter = NarrowFallbackAdapter(
            session_store=store,
            profile_configurer=profile_configurer or (lambda key, cl: None),
        )
        return adapter, store

    def test_missing_session_fails_closed_without_login(self):
        adapter, store = self.adapter(exists=False)
        result = adapter.follow(KEY, "222")
        self.assertFalse(result.ok)
        self.assertEqual("SESSION_MISSING", result.code)
        self.assertEqual("reconnect_required", result.state)
        self.assertEqual([], store.saved)

    def test_profile_drift_fails_before_write(self):
        client = FakeClient()

        def drift(key, cl):
            raise AccountProfileError("drift")

        adapter, store = self.adapter(client, profile_configurer=drift)
        result = adapter.follow(KEY, "222")
        self.assertFalse(result.ok)
        self.assertEqual("PROFILE_DRIFT", result.code)
        self.assertEqual([], client.follow_calls)
        self.assertEqual([], store.saved)

    def test_login_required_is_typed_hard_stop(self):
        client = FakeClient()
        client.follow_states = [LoginRequired("expired")]
        adapter, store = self.adapter(client)
        result = adapter.follow(KEY, "222")
        self.assertFalse(result.ok)
        self.assertEqual("LOGIN_REQUIRED", result.code)
        self.assertEqual("reconnect_required", result.state)
        self.assertEqual([], client.follow_calls)
        self.assertEqual([], store.saved)

    def test_follow_idempotent_noop(self):
        client = FakeClient()
        client.follow_states = [rel(following=True)]
        adapter, store = self.adapter(client)
        result = adapter.follow(KEY, "222")
        self.assertTrue(result.ok)
        self.assertTrue(result.idempotent_noop)
        self.assertEqual("FOLLOW_ALREADY_SET", result.code)
        self.assertEqual([], client.follow_calls)
        self.assertEqual([], store.saved)

    def test_follow_write_and_readback(self):
        client = FakeClient()
        client.follow_states = [rel(), rel(following=True)]
        adapter, store = self.adapter(client)
        result = adapter.follow(KEY, "222")
        self.assertTrue(result.ok)
        self.assertFalse(result.idempotent_noop)
        self.assertEqual("FOLLOW_OK", result.code)
        self.assertEqual(["222"], client.follow_calls)
        self.assertEqual(1, len(store.saved))

    def test_like_idempotent_noop(self):
        client = FakeClient()
        client.media_states = [media(liked=True)]
        adapter, store = self.adapter(client)
        result = adapter.like(KEY, "999")
        self.assertTrue(result.ok)
        self.assertTrue(result.idempotent_noop)
        self.assertEqual("LIKE_ALREADY_SET", result.code)
        self.assertEqual([], client.media_like_calls)
        self.assertEqual([], store.saved)

    def test_like_write_and_readback(self):
        client = FakeClient()
        client.media_states = [media(liked=False), media(liked=True)]
        adapter, store = self.adapter(client)
        result = adapter.like(KEY, "999")
        self.assertTrue(result.ok)
        self.assertEqual("LIKE_OK", result.code)
        self.assertEqual(["m1"], client.media_like_calls)
        self.assertEqual(1, len(store.saved))

    def test_comment_write_readback_and_cleanup(self):
        client = FakeClient()
        client.media_states = [media(liked=False)]
        client.comments_sequences = [
            [],
            [comment("123", "qa-comment")],
            [],
        ]
        adapter, store = self.adapter(client)
        result = adapter.comment(KEY, "999", "qa-comment", cleanup=True)
        self.assertTrue(result.ok)
        self.assertEqual("COMMENT_OK", result.code)
        self.assertEqual("deleted_after_readback", result.state)
        self.assertEqual([("m1", "qa-comment")], client.comment_calls)
        self.assertEqual([("m1", [123])], client.comment_delete_calls)
        self.assertEqual(1, len(store.saved))

    def test_comment_idempotent_noop(self):
        client = FakeClient()
        client.media_states = [media(liked=False)]
        client.comments_sequences = [[comment("444", "qa-comment")]]
        adapter, store = self.adapter(client)
        result = adapter.comment(KEY, "999", "qa-comment")
        self.assertTrue(result.ok)
        self.assertTrue(result.idempotent_noop)
        self.assertEqual("COMMENT_ALREADY_SET", result.code)
        self.assertEqual([], client.comment_calls)
        self.assertEqual([], store.saved)

    def test_per_account_lock_is_stable(self):
        adapter, _ = self.adapter(FakeClient())
        self.assertIs(adapter._lock_for(KEY), adapter._lock_for(KEY))


if __name__ == "__main__":
    unittest.main()
