from __future__ import annotations

import tempfile
import unittest
from pathlib import Path

from account_profile import AccountProfileError, AccountProfileStore


class FakeClient:
    def __init__(self, settings):
        self.settings = settings

    def get_settings(self):
        return self.settings

    def set_settings(self, settings):
        self.settings = settings
        return True


def make_settings(seed: str):
    return {
        "device_settings": {
            "app_version": "448.0.0.0.20",
            "android_version": 34,
            "android_release": "14",
            "manufacturer": "Google/google",
            "device": "husky",
            "model": "Pixel 8 Pro",
        },
        "uuids": {
            "phone_id": f"phone-{seed}",
            "uuid": f"uuid-{seed}",
            "android_device_id": f"android-{seed}",
        },
        "locale": "en_US",
        "country": "US",
        "country_code": 1,
        "timezone_offset": -14400,
        "timezone_name": "GMT-04:00",
    }


class TestProfileStore(AccountProfileStore):
    def __init__(self, state_dir: Path, ip: str = "203.0.113.10"):
        super().__init__(state_dir)
        self.test_ip = ip

    def _egress_ip(self, proxy):
        return self.test_ip


class AccountProfileTests(unittest.TestCase):
    def test_first_attempt_identity_is_reused_on_later_attempt(self):
        with tempfile.TemporaryDirectory() as td:
            store = TestProfileStore(Path(td))
            first = FakeClient(make_settings("first"))
            profile = store.ensure("account", first, None)
            self.assertEqual(profile["version"], 2)

            later = FakeClient(make_settings("different"))
            store.apply_pinned_identity("account", later)
            store.ensure("account", later, None)
            self.assertEqual(
                later.get_settings()["uuids"],
                first.get_settings()["uuids"],
            )

    def test_egress_drift_is_blocked(self):
        with tempfile.TemporaryDirectory() as td:
            store = TestProfileStore(Path(td), "203.0.113.10")
            client = FakeClient(make_settings("stable"))
            store.ensure("account", client, None)
            store.test_ip = "203.0.113.11"
            with self.assertRaises(AccountProfileError):
                store.ensure("account", client, None)

    def test_proxy_route_drift_is_blocked(self):
        with tempfile.TemporaryDirectory() as td:
            store = TestProfileStore(Path(td))
            client = FakeClient(make_settings("stable"))
            store.ensure("account", client, "http://user-a:secret@proxy.example:8080")
            with self.assertRaises(AccountProfileError):
                store.ensure("account", client, "http://user-b:secret@proxy.example:8080")


if __name__ == "__main__":
    unittest.main()
