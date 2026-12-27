from __future__ import annotations

from types import SimpleNamespace

import pytest

from operator_ui import render_provider_control_center  # noqa: E402
from provider_catalog import AUTOMATION_PRIMITIVES, OPERATOR_CAPABILITY_GROUPS  # noqa: E402
from ui import VITREUM_ADMIN_HTML  # noqa: E402
from instagram_recovery_ui import INSTAGRAM_RECOVERY_INJECTION  # noqa: E402
from zernio_client import ZernioClient  # noqa: E402


class FakeProfiles:
    def __init__(self) -> None:
        self.create_kwargs = None

    async def acreate_profile(self, name, **kwargs):
        self.create_kwargs = {"name": name, **kwargs}
        return {"profile": {"id": "profile-1"}}


class FakeConnect:
    def __init__(self) -> None:
        self.args = None
        self.kwargs = None

    async def aget_connect_url(self, *args, **kwargs):
        self.args = args
        self.kwargs = kwargs
        return {"authUrl": "https://instagram.com/oauth/authorize"}


@pytest.mark.asyncio
async def test_profile_create_matches_current_sdk_contract(tmp_path):
    profiles = FakeProfiles()
    client = ZernioClient.__new__(ZernioClient)
    client.sdk = SimpleNamespace(profiles=profiles)
    client.trace_path = tmp_path / "trace.jsonl"

    result = await client.create_profile(
        "Vitreum customer",
        idempotency_key="idem-1",
    )

    assert result["id"] == "profile-1"
    assert profiles.create_kwargs == {
        "name": "Vitreum customer",
        "idempotency_key": "idem-1",
    }


@pytest.mark.asyncio
async def test_instagram_connect_matches_current_sdk_contract(tmp_path):
    connect = FakeConnect()
    client = ZernioClient.__new__(ZernioClient)
    client.sdk = SimpleNamespace(connect=connect)
    client.trace_path = tmp_path / "trace.jsonl"

    url = await client.instagram_connect_url(
        profile_id="profile-1",
        redirect_url="https://vitreum.example/instagram/connect/success",
        reconnect_account_id="account-1",
        brand_name="Vitreum",
        language="en",
    )

    assert url.startswith("https://instagram.com/")
    assert connect.args == ("instagram", "profile-1")
    assert connect.kwargs == {
        "reconnect_account_id": "account-1",
        "redirect_url": "https://vitreum.example/instagram/connect/success",
        "scopes": "posting,analytics,comments,messaging",
        "login_method": "instagram_login",
        "brand_name": "Vitreum",
        "language": "en",
    }


def test_catalog_contains_requested_automation_primitives_and_operator_surface():
    automation_ids = {item["id"] for item in AUTOMATION_PRIMITIVES}
    assert automation_ids == {
        "comment_to_dm",
        "story_mention",
        "story_reply",
        "live_comment",
        "referral_entry",
        "button_postback",
        "wait_for_reply",
        "repeat_policy",
        "contact_tags",
        "thread_control",
    }

    operator_ids = {item["id"] for item in OPERATOR_CAPABILITY_GROUPS}
    for required in {
        "profiles",
        "accounts",
        "connect",
        "posts",
        "analytics",
        "inbox",
        "comments",
        "contacts",
        "broadcasts",
        "sequences",
        "comment_automations",
        "workflows",
        "webhooks",
        "usage",
        "api_changelog",
        "ads",
        "api_keys",
        "team_users",
        "invites",
        "generated_api_surface",
    }:
        assert required in operator_ids


def test_logged_out_ui_prioritizes_connect_instagram():
    connect_button = '<button class="primaryBtn" type="button" onclick="startConnect()">Connect Instagram</button>'
    sign_in_button = '<button class="secondaryBtn" type="submit">Sign in to Vitreum</button>'

    assert "<h3>Connect Instagram</h3>" in VITREUM_ADMIN_HTML
    assert connect_button in VITREUM_ADMIN_HTML
    assert sign_in_button in VITREUM_ADMIN_HTML
    assert VITREUM_ADMIN_HTML.index(connect_button) < VITREUM_ADMIN_HTML.index(sign_in_button)


def test_logged_out_recovery_ui_separates_provider_recovery_from_product_login():
    assert "Already connected this Instagram before?" in INSTAGRAM_RECOVERY_INJECTION
    assert "Instagram username" in INSTAGRAM_RECOVERY_INJECTION
    assert "Reconnect existing Instagram" in INSTAGRAM_RECOVERY_INJECTION
    assert "Already have a Vitreum login?" in INSTAGRAM_RECOVERY_INJECTION
    assert "This does not use your Instagram password." in INSTAGRAM_RECOVERY_INJECTION
    assert "/api/admin/instagram/connect/recover" in INSTAGRAM_RECOVERY_INJECTION
    assert "username alone never signs you in" in INSTAGRAM_RECOVERY_INJECTION


def test_operator_provider_control_center_renders_full_catalog_and_stays_gated():
    html = render_provider_control_center()

    assert "Provider Control Center" in html
    assert "Access gate not mounted yet." in html
    for group in OPERATOR_CAPABILITY_GROUPS:
        assert group["label"] in html
        assert group["id"] in html
