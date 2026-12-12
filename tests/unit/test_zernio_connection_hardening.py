from __future__ import annotations

import os
import subprocess
import sys
from pathlib import Path
from types import SimpleNamespace

import pytest

ROOT = Path(__file__).resolve().parents[2]
POC = ROOT / "poc" / "zernio_connection"
sys.path.insert(0, str(POC))

from operator_ui import render_provider_control_center  # noqa: E402
from provider_catalog import AUTOMATION_PRIMITIVES, OPERATOR_CAPABILITY_GROUPS  # noqa: E402
from ui import VITREUM_ADMIN_HTML  # noqa: E402
from instagram_recovery_ui import INSTAGRAM_RECOVERY_INJECTION  # noqa: E402
from zernio_client import ZernioClient  # noqa: E402


def _import_app_with_environment(
    tmp_path: Path,
    environment: str,
    public_base: str,
) -> subprocess.CompletedProcess[str]:
    env = os.environ.copy()
    env.update(
        {
            "PYTHONPATH": str(POC),
            "VITREUM_ENVIRONMENT": environment,
            "VITREUM_STATE_DIR": str(tmp_path / environment),
            "ZERNIO_PUBLIC_BASE": public_base,
            "ZERNIO_REGISTER_WEBHOOK": "0",
        }
    )
    code = (
        "import app;"
        "print(app.ENVIRONMENT);"
        "print(app.PUBLIC_BASE);"
        "print(app.STATE);"
        "print(app.WEBHOOK_NAME)"
    )
    return subprocess.run(
        [sys.executable, "-c", code],
        env=env,
        capture_output=True,
        text=True,
        check=False,
    )


def test_zernio_environment_contract_separates_dev_and_production(tmp_path):
    dev = _import_app_with_environment(
        tmp_path,
        "development",
        "https://vitreum-dev.7x0.ir",
    )
    prod = _import_app_with_environment(
        tmp_path,
        "production",
        "https://vitreum.7x0.ir",
    )

    assert dev.returncode == 0, dev.stderr
    assert prod.returncode == 0, prod.stderr

    dev_lines = dev.stdout.strip().splitlines()
    prod_lines = prod.stdout.strip().splitlines()

    assert dev_lines[0] == "development"
    assert dev_lines[1] == "https://vitreum-dev.7x0.ir"
    assert dev_lines[2] != prod_lines[2]
    assert dev_lines[3] == "Vitreum Development Instagram"

    assert prod_lines[0] == "production"
    assert prod_lines[1] == "https://vitreum.7x0.ir"
    assert prod_lines[3] == "Vitreum Production Instagram"


def test_zernio_environment_contract_rejects_cross_environment_public_base(tmp_path):
    result = _import_app_with_environment(
        tmp_path,
        "production",
        "https://vitreum-dev.7x0.ir",
    )

    assert result.returncode != 0
    assert "production must use ZERNIO_PUBLIC_BASE=https://vitreum.7x0.ir" in result.stderr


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


def test_app_keeps_identity_mapping_local_and_guarded_reconnect():
    source = (POC / "app.py").read_text(encoding="utf-8")

    assert "user_index[platform_user_id] = user_id" in source
    assert "bind_account(fresh_account_id, user_id, fresh_profile_id)" in source
    assert "async def sync_profile_metadata(" in source
    assert '"external_id"' not in source
    assert 'expected_platform_user_id = str(user.get("instagramId") or "") or None' in source
    assert "brand_name=ZERNIO_CONNECT_BRAND_NAME if ZERNIO_CONNECT_WELCOME else None" in source
    assert "language=None" in source
    assert "oauth_app_id=ZERNIO_OAUTH_APP_ID" not in source
    assert "force_reauth=True" not in source
    assert "expected_platform_user_id=expected_platform_user_id" not in source
    assert "expected_username=expected_username" not in source

    assert '@app.post("/api/admin/instagram/connect/recover")' in source
    assert "async def find_bound_account_by_username(" in source
    assert 'reconnect_account_id=account_id' in source
    assert '"connectExpectedAccountId": account_id' in source
    assert '"connectExpectedPlatformUserId": expected_platform_user_id' in source
    assert '"connectExpectedUsername": expected_username' in source
    assert 'expected_account_id = str(state.get("connectExpectedAccountId") or "")' in source
    assert "account_id != expected_account_id" in source
    assert "actual_platform_user_id != expected_platform_user_id" in source
    assert "normalize_instagram_username(actual_username)" in source
    assert 'INSTAGRAM_RECOVERY_INJECTION + COMMUNITY_BROWSER_INJECTION' in source


def test_operator_provider_control_center_renders_full_catalog_and_stays_gated():
    html = render_provider_control_center()

    assert "Provider Control Center" in html
    assert "Access gate not mounted yet." in html
    for group in OPERATOR_CAPABILITY_GROUPS:
        assert group["label"] in html
        assert group["id"] in html
