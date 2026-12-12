from __future__ import annotations

import os
from pathlib import Path
from typing import Any

from account_profile import AccountProfileStore

BASE = Path(__file__).resolve().parent
STATE = BASE / ".state"
PROFILE_STORE = AccountProfileStore(STATE)


def account_proxy(key: str) -> str | None:
    # Only an explicit per-account route is allowed. There is deliberately no
    # shared/default proxy fallback: once an account is bound to a dedicated
    # route, losing that route must stop the account instead of silently
    # changing its network identity.
    return os.getenv(f"INSTAGRAM_PROXY_{key.upper()}")


def configure_account_client(key: str, client) -> dict[str, Any]:
    """Restore, apply and verify the immutable per-account connection profile."""
    existing = PROFILE_STORE.apply_pinned_identity(key, client)
    proxy = account_proxy(key)
    if proxy:
        client.set_proxy(proxy)

    # Environment identity knobs are only seed values for a brand-new profile.
    # Once a profile exists, its encrypted client identity wins permanently.
    if existing is None:
        locale = os.getenv(f"INSTAGRAM_LOCALE_{key.upper()}")
        country = os.getenv(f"INSTAGRAM_COUNTRY_{key.upper()}")
        timezone_name = os.getenv(f"INSTAGRAM_TIMEZONE_{key.upper()}")
        timezone_offset = os.getenv(f"INSTAGRAM_TIMEZONE_OFFSET_{key.upper()}")

        if locale:
            client.set_locale(locale.replace("-", "_"))
        if country:
            client.set_country(country.upper())
        if timezone_offset:
            try:
                client.set_timezone_offset(int(timezone_offset), timezone_name=timezone_name or None)
            except ValueError:
                pass

    return PROFILE_STORE.ensure(key, client, proxy)


def rebind_account_network(key: str, client) -> dict[str, Any]:
    """Explicit operator-only network migration for a paused account."""
    PROFILE_STORE.apply_pinned_identity(key, client)
    proxy = account_proxy(key)
    if proxy:
        client.set_proxy(proxy)
    return PROFILE_STORE.rebind_network(key, client, proxy)
