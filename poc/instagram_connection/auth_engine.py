from __future__ import annotations

import hashlib
import json
import os
import re
import time
from pathlib import Path
from typing import Any, Callable

from instagrapi import Client
from instagrapi.exceptions import (
    AccountSuspended,
    BadPassword,
    ChallengeError,
    ChallengeRequired,
    ClientError,
    LoginRequired,
    PleaseWaitFewMinutes,
)
from instagrapi.mixins.bloks import (
    AP_2SV_CODE_ENTRY,
    AP_2SV_CODE_ENTRY_ASYNC,
    AP_2SV_ENTRYPOINT,
)

from secure_state import SecretBox


class PrivateAuthManager:
    """
    Durable two-stage Instagram CAA authentication.

    Invariants:
    - username/password is submitted at most once per pending attempt;
    - code submission never calls password login;
    - a selected 2FA method is never selected again on code submission;
    - pending challenge state survives backend restarts;
    - pending challenge snapshots and raw verification diagnostics are encrypted
      at rest so parser/continuation bugs can be diagnosed without requesting
      another code or leaving auth material as plaintext.
    """

    def __init__(
        self,
        on_success: Callable[[str, Client], dict[str, Any]],
        *,
        attempt_ttl: int = 900,
        state_dir: Path | None = None,
        configure_client: Callable[[str, Client], None] | None = None,
        seed_settings: Callable[[str], dict[str, Any] | None] | None = None,
    ) -> None:
        self.on_success = on_success
        self.configure_client = configure_client
        self.seed_settings = seed_settings
        self.attempt_ttl = attempt_ttl
        self.state_dir = state_dir or (Path(__file__).resolve().parent / ".state" / "pending_auth")
        self.state_dir.mkdir(parents=True, exist_ok=True, mode=0o700)
        try:
            os.chmod(self.state_dir, 0o700)
        except OSError:
            pass
        self.secret_box = SecretBox(self.state_dir.parent)

    @staticmethod
    def key(username: str) -> str:
        return hashlib.sha256(username.strip().lower().encode()).hexdigest()[:24]

    def _pending_path(self, username: str) -> Path:
        return self.state_dir / f"{self.key(username)}.auth.enc"

    def _legacy_pending_path(self, username: str) -> Path:
        return self.state_dir / f"{self.key(username)}.json"

    def _raw_path(self, username: str) -> Path:
        return self.state_dir / f"{self.key(username)}.verify.enc"

    @staticmethod
    def _json_default(value: Any) -> Any:
        if isinstance(value, (set, tuple)):
            return list(value)
        return str(value)

    def _atomic_json(self, path: Path, data: dict[str, Any]) -> None:
        self.secret_box.write_json(path, data)

    def _drop_pending(self, username: str, *, keep_raw: bool = False) -> None:
        self._pending_path(username).unlink(missing_ok=True)
        self._legacy_pending_path(username).unlink(missing_ok=True)
        if not keep_raw:
            self._raw_path(username).unlink(missing_ok=True)

    def _load_pending(self, username: str) -> dict[str, Any] | None:
        path = self._pending_path(username)
        legacy = self._legacy_pending_path(username)
        if not path.exists() and legacy.exists():
            try:
                data = json.loads(legacy.read_text())
                if isinstance(data, dict):
                    self._atomic_json(path, data)
                    legacy.unlink(missing_ok=True)
            except Exception:
                legacy.unlink(missing_ok=True)
        if not path.exists():
            return None
        try:
            data = self.secret_box.read_json(path)
        except Exception:
            path.unlink(missing_ok=True)
            return None
        created_at = float(data.get("created_at") or 0)
        if created_at <= 0 or time.time() - created_at > self.attempt_ttl:
            path.unlink(missing_ok=True)
            return None
        return data

    def _new_client(self, username: str, settings: dict[str, Any] | None = None) -> Client:
        client = Client()
        if settings:
            client.set_settings(settings)
        client.username = username.strip()
        if self.configure_client:
            self.configure_client(username, client)
        return client

    @staticmethod
    def _snapshot_client(client: Client) -> dict[str, Any]:
        return {
            "settings": client.get_settings(),
            "ephemeral": {
                "caa_aac": getattr(client, "caa_aac", ""),
                "caa_waterfall_id": getattr(client, "caa_waterfall_id", ""),
                "attestation_challenge_nonce": getattr(client, "attestation_challenge_nonce", ""),
                "attestation_key_nonce": getattr(client, "attestation_key_nonce", ""),
            },
        }

    def _restore_client(self, snapshot: dict[str, Any], username: str) -> Client:
        settings = snapshot.get("settings") or {}
        client = self._new_client(username, settings if isinstance(settings, dict) else None)
        extra = snapshot.get("ephemeral") or {}
        for name in (
            "caa_aac",
            "caa_waterfall_id",
            "attestation_challenge_nonce",
            "attestation_key_nonce",
        ):
            if name in extra:
                setattr(client, name, extra.get(name) or "")
        return client

    def _save_pending(
        self,
        username: str,
        client: Client,
        *,
        stage: str,
        method: str,
        context: str,
        diagnostic: dict[str, Any] | None = None,
    ) -> dict[str, Any]:
        state = {
            "version": 1,
            "username": username.strip(),
            "created_at": time.time(),
            "stage": stage,
            "method": method,
            "context": context,
            "client": self._snapshot_client(client),
            "submitted": False,
            "diagnostic": diagnostic or {},
        }
        self._atomic_json(self._pending_path(username), state)
        return state

    @staticmethod
    def _safe_structure(client: Client, payload: Any) -> dict[str, Any]:
        if not isinstance(payload, dict):
            return {"payload_type": type(payload).__name__}

        action = payload.get("layout", {}).get("bloks_payload", {}).get("action", "")
        refs: list[str] = []
        if isinstance(action, str):
            refs = sorted(
                set(re.findall(r"com\.bloks\.www\.[A-Za-z0-9_.-]+", action))
            )[:30]

        status = payload.get("status")
        if not status:
            try:
                status = client._find_login_response_value(payload, "status")
            except Exception:
                status = ""

        return {
            "provider_status": str(status or ""),
            "has_login_response_marker": bool(isinstance(action, str) and "login_response" in action),
            "has_two_step_context_marker": bool(
                isinstance(action, str) and "two_step_verification_context" in action
            ),
            "referenced_apps": refs,
            "has_session_cookie": bool(client.sessionid),
            "has_authorization": bool(getattr(client, "authorization_data", None)),
        }

    @staticmethod
    def _extract_context_tolerant(client: Client, result: dict[str, Any], app_id: str) -> str:
        """Extract context_data from both historical and current CAA Bloks shapes."""
        try:
            context = client.bloks_extract_context_data(result, app_id)
        except Exception:
            context = ""
        if context:
            return context

        strings: list[str] = []
        try:
            client._bloks_collect_strings(result, strings)
        except Exception:
            return ""

        anchor = re.compile(re.escape(app_id) + r"(?![_a-zA-Z])")
        app_reference = re.compile(r"(?<![_a-zA-Z0-9])com\.bloks\.[_a-zA-Z0-9.]+")
        for text in strings:
            for found in anchor.finditer(text):
                boundary = app_reference.search(text, found.end())
                stop = boundary.start() if boundary else min(len(text), found.end() + 16000)
                search_at = found.end()
                while True:
                    context_at = text.find('"context_data"', search_at, stop)
                    if context_at < 0:
                        break
                    group_start = text.rfind("(dkc", found.end(), context_at + 1)
                    if group_start >= 0:
                        try:
                            key_group = client._bloks_parenthesized_expression(text, group_start)
                            keys = client._bloks_string_literals(key_group) if key_group else []
                        except Exception:
                            key_group, keys = "", []
                        if key_group and "context_data" in keys:
                            context_index = keys.index("context_data")
                            value_start = text.find("(dkc", group_start + len(key_group), stop)
                            if value_start >= 0:
                                try:
                                    value_group = client._bloks_parenthesized_expression(text, value_start)
                                    values = client._bloks_string_literals(value_group) if value_group else []
                                except Exception:
                                    values = []
                                if context_index < len(values) and values[context_index]:
                                    return values[context_index]
                    search_at = context_at + len('"context_data"')
        return ""

    @staticmethod
    def _apply_current_response_auth(client: Client) -> bool:
        response = getattr(client, "last_response", None)
        if response is None:
            return bool(client.sessionid or getattr(client, "authorization_data", None))

        headers = getattr(response, "headers", {}) or {}
        authorization = headers.get("IG-Set-Authorization") or headers.get("ig-set-authorization")
        if authorization:
            try:
                client.authorization_data = client.parse_authorization(authorization)
                if client.authorization:
                    client.private.headers["Authorization"] = client.authorization
            except Exception:
                pass

        try:
            response_cookies = response.cookies.get_dict()
        except Exception:
            response_cookies = {}
        for name, value in response_cookies.items():
            try:
                client.private.cookies.set(name, value)
            except Exception:
                pass
        if response_cookies.get("sessionid"):
            try:
                client.public.cookies.set("sessionid", response_cookies["sessionid"])
            except Exception:
                pass

        return bool(client.sessionid or getattr(client, "authorization_data", None))

    @staticmethod
    def _apply_tolerant_action_auth(client: Client, payload: Any) -> bool:
        """
        More tolerant than upstream bloks_extract_login_response(): current Bloks
        payloads can expose auth material directly in an escaped action instead
        of the exact historical login_response JSON wrapper.
        """
        if not isinstance(payload, dict):
            return False
        action = payload.get("layout", {}).get("bloks_payload", {}).get("action", "")
        if not isinstance(action, str):
            return False

        authorization = None
        match = re.search(
            r"IG-Set-Authorization[^A-Za-z0-9]+Bearer\s+(IGT:\d+:[A-Za-z0-9+/=]+)",
            action,
            re.IGNORECASE,
        )
        if match:
            authorization = f"Bearer {match.group(1)}"

        if authorization:
            try:
                client.authorization_data = client.parse_authorization(authorization)
                if client.authorization:
                    client.private.headers["Authorization"] = client.authorization
            except Exception:
                pass

        claim = re.search(
            r"x-ig-set-www-claim[^A-Za-z0-9]+(hmac\.[A-Za-z0-9_.-]+)",
            action,
            re.IGNORECASE,
        )
        if claim:
            try:
                client.set_ig_www_claim(claim.group(1))
                client.private.headers["X-IG-WWW-Claim"] = claim.group(1)
            except Exception:
                pass

        session_match = re.search(r"sessionid=([^;\\\"\s]+)", action, re.IGNORECASE)
        if session_match:
            session_id = session_match.group(1)
            try:
                client.private.cookies.set("sessionid", session_id)
                client.public.cookies.set("sessionid", session_id)
            except Exception:
                pass

        return bool(client.sessionid or getattr(client, "authorization_data", None))

    @staticmethod
    def _direct_ap_profile_submit(client: Client, context: str, code: str) -> dict[str, Any]:
        """Submit a CAA profile-verification code directly to AP entrypoint_async.

        Some current Instagram responses no longer expose the historical
        code_entry -> code_entry_async chain expected by instagrapi. This is
        the current direct continuation shape observed by an independent 2026
        implementation. It reuses the original CAA context and does not repeat
        password login or request a second code.
        """
        client_input_params = {
            "verification_code": str(code).strip(),
            "context_data": context,
            "device_id": client.android_device_id,
            "use_open_instead_of_push": False,
            "use_close_instead_of_back": False,
        }
        server_params = {
            "is_from_logged_out": 0,
            "layered_homepage_experiment_group": "Deploy: Not in Experiment",
            "device_id": client.android_device_id,
            "waterfall_id": getattr(client, "caa_waterfall_id", ""),
            "is_platform_login": 0,
            "family_device_id": client.phone_id,
            "offline_experiment_group": "caa_iteration_v3_perf_ig_4",
            "access_flow_version": "pre_mt_behavior",
            "is_from_logged_in_switcher": 0,
            "qe_device_id": client.uuid,
            "INTERNAL__latency_qpl_marker_id": 36707139,
            "INTERNAL__latency_qpl_instance_id": int(time.time() * 10000),
        }
        return client.bloks_async_action(
            AP_2SV_ENTRYPOINT,
            {
                "client_input_params": client_input_params,
                "server_params": server_params,
            },
            login=True,
        )

    def _authenticated_from_result(self, client: Client, result: dict[str, Any]) -> bool:
        authenticated = False
        try:
            authenticated = client.bloks_apply_login_response(result)
        except Exception:
            authenticated = False
        if not authenticated:
            authenticated = self._apply_current_response_auth(client)
        if not authenticated:
            authenticated = self._apply_tolerant_action_auth(client, result)
        if not authenticated:
            try:
                client.account_info()
                authenticated = True
            except Exception:
                authenticated = False
        return authenticated

    def _finish_authenticated(self, username: str, client: Client, started: float) -> dict[str, Any]:
        try:
            client.login_flow()
        except Exception:
            pass
        account = self.on_success(username, client)
        self._drop_pending(username)
        return {
            "status": "connected",
            "account": account,
            "session_saved": True,
            "elapsed_ms": round((time.perf_counter() - started) * 1000),
        }

    def _error(self, client: Client, exc: Exception) -> dict[str, Any]:
        last = client.last_json if isinstance(getattr(client, "last_json", None), dict) else {}
        return {
            "status": "client_error",
            "error_type": str(
                getattr(exc, "error_type", "")
                or last.get("error_type")
                or type(exc).__name__
            ),
            "message": str(last.get("message") or exc)[:240],
            "diagnostic": self._safe_structure(client, last),
        }

    def start(self, username: str, password: str) -> dict[str, Any]:
        username = username.strip()
        existing = self._load_pending(username)
        if existing:
            return {
                "status": "verification_required",
                "kind": existing.get("stage") or "2fa",
                "method": existing.get("method") or "code",
                "resumed": True,
            }

        started = time.perf_counter()
        seed = self.seed_settings(username) if self.seed_settings else None
        client = self._new_client(username, seed)
        client.password = password

        try:
            if not client.bloks_caa_login_prepare(username=username):
                return {
                    "status": "client_error",
                    "error_type": "CAA_Preflight",
                    "message": "CAA preflight did not return required login state.",
                }

            send_result = client.bloks_caa_login_send_request(
                password,
                username=username,
                auto_prepare=False,
            )

            if self._authenticated_from_result(client, send_result):
                return self._finish_authenticated(username, client, started)

            # CAA profile-code path. We explicitly stop before code submission,
            # persist the exact submit context, and never re-run password login.
            if client.bloks_caa_login_needs_two_step(send_result):
                entry_context = self._extract_context_tolerant(
                    client, send_result, AP_2SV_ENTRYPOINT
                )
                if not entry_context:
                    return {
                        "status": "client_error",
                        "error_type": "ProfileCodeContextMissing",
                        "message": "Instagram requested profile verification without an entry context.",
                        "diagnostic": self._safe_structure(client, send_result),
                    }

                entry_result = client.bloks_ap_two_step_verification_entrypoint(entry_context)
                code_context = self._extract_context_tolerant(
                    client, entry_result, AP_2SV_CODE_ENTRY
                )

                # Newer AP flows can omit the historical code_entry chain.
                # When that happens, persist the ORIGINAL entry context and
                # submit the user code directly to entrypoint_async later.
                if not code_context:
                    self._save_pending(
                        username,
                        client,
                        stage="profile_direct",
                        method="profile_code",
                        context=entry_context,
                        diagnostic=self._safe_structure(client, entry_result),
                    )
                    return {
                        "status": "verification_required",
                        "kind": "profile_code",
                        "method": "profile_code",
                        "direct_continuation": True,
                        "elapsed_ms": round((time.perf_counter() - started) * 1000),
                    }

                code_result = client.bloks_ap_two_step_verification_code_entry(code_context)
                submit_context = self._extract_context_tolerant(
                    client, code_result, AP_2SV_CODE_ENTRY_ASYNC
                )
                if not submit_context:
                    self._save_pending(
                        username,
                        client,
                        stage="profile_direct",
                        method="profile_code",
                        context=entry_context,
                        diagnostic=self._safe_structure(client, code_result),
                    )
                    return {
                        "status": "verification_required",
                        "kind": "profile_code",
                        "method": "profile_code",
                        "direct_continuation": True,
                        "elapsed_ms": round((time.perf_counter() - started) * 1000),
                    }

                self._save_pending(
                    username,
                    client,
                    stage="profile_code",
                    method="profile_code",
                    context=submit_context,
                    diagnostic=self._safe_structure(client, code_result),
                )
                return {
                    "status": "verification_required",
                    "kind": "profile_code",
                    "method": "profile_code",
                    "elapsed_ms": round((time.perf_counter() - started) * 1000),
                }

            # True Bloks 2FA context.
            context = client.bloks_extract_two_step_verification_context(send_result)
            if context:
                method = client._infer_bloks_two_factor_challenge(send_result, "")
                entry_result = client.bloks_two_step_verification_entrypoint(context)
                entry_text = json.dumps(entry_result, ensure_ascii=False, default=self._json_default).lower()
                if "whatsapp_screen_rendered" in entry_text or "check your whatsapp messages" in entry_text:
                    method = "whatsapp"
                client.bloks_two_step_verification_method_picker(context)
                client.bloks_two_step_verification_select_method(
                    context,
                    selected_method=method,
                )
                self._save_pending(
                    username,
                    client,
                    stage="two_factor",
                    method=method,
                    context=context,
                    diagnostic=self._safe_structure(client, send_result),
                )
                return {
                    "status": "verification_required",
                    "kind": "2fa",
                    "method": method,
                    "elapsed_ms": round((time.perf_counter() - started) * 1000),
                }

            markers = client._caa_result_action_markers(
                {
                    "result": send_result,
                }
            )
            return {
                "status": "login_continuation_unknown",
                "message": "CAA login did not return a session or a supported verification context.",
                "diagnostic": {
                    "action_markers": [str(x) for x in markers[:30]],
                    **self._safe_structure(client, send_result),
                },
            }

        except BadPassword:
            return {
                "status": "bad_password",
                "message": "Instagram rejected the credentials.",
            }
        except PleaseWaitFewMinutes:
            return {
                "status": "wait",
                "message": "Instagram asked us to wait before another login attempt.",
            }
        except (AccountSuspended, ChallengeRequired) as exc:
            return {
                "status": "attention_required",
                "reason": "official_verification",
                "message": "Instagram requires confirmation in the official app or website before this account can continue.",
                "error_type": type(exc).__name__,
            }
        except (ChallengeError, ClientError, LoginRequired) as exc:
            return self._error(client, exc)
        except Exception as exc:
            return self._error(client, exc)
        finally:
            client.password = None

    def submit_code(self, username: str, code: str) -> dict[str, Any]:
        username = username.strip()
        pending = self._load_pending(username)
        if not pending:
            return {
                "status": "verification_context_missing",
                "message": "No active verification session. Start login once to request a fresh code.",
            }

        if pending.get("submitted"):
            return {
                "status": "verification_continuation_required",
                "message": "This verification code was already submitted. No new login was started.",
                "diagnostic": pending.get("diagnostic") or {},
            }

        started = time.perf_counter()
        client = self._restore_client(pending.get("client") or {}, username)
        stage = str(pending.get("stage") or "")
        method = str(pending.get("method") or "code")
        context = str(pending.get("context") or "")
        if not context:
            return {
                "status": "verification_context_missing",
                "message": "Saved verification state is incomplete. No new login was started.",
            }

        try:
            if stage == "profile_code":
                verify_result = client.bloks_ap_two_step_verification_submit_code(
                    context,
                    str(code).strip(),
                )
            elif stage == "profile_direct":
                # Recover legacy pending attempts that were saved before the
                # current Bloks context parser understood Instagram's nested
                # code-entry payload. This continues the same login attempt and
                # does not re-submit username/password or request another code.
                entry_result = client.bloks_ap_two_step_verification_entrypoint(context)
                code_context = self._extract_context_tolerant(
                    client, entry_result, AP_2SV_CODE_ENTRY
                )
                if not code_context:
                    return {
                        "status": "verification_continuation_required",
                        "message": "Instagram verification is still in progress.",
                        "diagnostic": self._safe_structure(client, entry_result),
                    }
                code_result = client.bloks_ap_two_step_verification_code_entry(code_context)
                submit_context = self._extract_context_tolerant(
                    client, code_result, AP_2SV_CODE_ENTRY_ASYNC
                )
                if not submit_context:
                    return {
                        "status": "verification_continuation_required",
                        "message": "Instagram verification is still in progress.",
                        "diagnostic": self._safe_structure(client, code_result),
                    }
                verify_result = client.bloks_ap_two_step_verification_submit_code(
                    submit_context,
                    str(code).strip(),
                )
            elif stage == "two_factor":
                verify_code = str(code).strip()
                if method == "backup_codes":
                    verify_code = client._normalize_backup_code(verify_code)
                verify_result = client.bloks_two_step_verification_verify_code(
                    context,
                    verify_code,
                    challenge=method,
                )
            else:
                return {
                    "status": "verification_context_missing",
                    "message": "Unknown saved verification stage. No new login was started.",
                }

            # Save the exact response locally BEFORE parsing. It is excluded from
            # git and never returned to the browser/chat.
            self._atomic_json(self._raw_path(username), verify_result)
            pending["diagnostic"] = self._safe_structure(client, verify_result)
            pending["client"] = self._snapshot_client(client)

            if self._authenticated_from_result(client, verify_result):
                pending["submitted"] = True
                self._atomic_json(self._pending_path(username), pending)
                return self._finish_authenticated(username, client, started)

            # A TOTP value can expire between display and submission. Instagram
            # returns this as an intermediate Bloks response, not an exception.
            # Keep the *same* verification context and allow another code submit;
            # do not restart password login or re-select the 2FA method.
            action = verify_result.get("layout", {}).get("bloks_payload", {}).get("action", "") if isinstance(verify_result, dict) else ""
            code_rejected = isinstance(action, str) and (
                "Please check the security code and try again." in action
                or "security code" in action.lower() and "try again" in action.lower()
            )
            if code_rejected:
                pending["submitted"] = False
                pending["diagnostic"]["code_rejected"] = True
                pending["attempts"] = int(pending.get("attempts") or 0) + 1
                self._atomic_json(self._pending_path(username), pending)
                return {
                    "status": "verification_code_rejected",
                    "message": "Instagram rejected this verification code; the same verification context is still active.",
                    "diagnostic": pending["diagnostic"],
                    "elapsed_ms": round((time.perf_counter() - started) * 1000),
                }

            pending["submitted"] = True
            self._atomic_json(self._pending_path(username), pending)
            return {
                "status": "verification_continuation_required",
                "message": "The code was submitted once; Instagram returned a continuation without a recognized session.",
                "diagnostic": pending["diagnostic"],
                "elapsed_ms": round((time.perf_counter() - started) * 1000),
            }

        except (AccountSuspended, ChallengeError, ChallengeRequired) as exc:
            pending["submitted"] = True
            pending["diagnostic"] = {
                "exception": type(exc).__name__,
                **self._safe_structure(
                    client,
                    client.last_json if isinstance(getattr(client, "last_json", None), dict) else {},
                ),
            }
            pending["client"] = self._snapshot_client(client)
            self._atomic_json(self._pending_path(username), pending)
            return {
                "status": "attention_required",
                "reason": "official_verification",
                "message": "The code was submitted once. Instagram now requires confirmation in the official app or website; no new login or code was requested.",
                "diagnostic": pending["diagnostic"],
            }
        except ClientError as exc:
            pending["submitted"] = True
            pending["diagnostic"] = self._safe_structure(
                client,
                client.last_json if isinstance(getattr(client, "last_json", None), dict) else {},
            )
            pending["client"] = self._snapshot_client(client)
            self._atomic_json(self._pending_path(username), pending)
            last = client.last_json if isinstance(getattr(client, "last_json", None), dict) else {}
            if last.get("message") == "challenge_required":
                return {
                    "status": "attention_required",
                    "reason": "official_verification",
                    "message": "The code was submitted once. Instagram requires confirmation in the official app or website; no new login or code was requested.",
                    "diagnostic": pending["diagnostic"],
                }
            result = self._error(client, exc)
            result["status"] = "verification_continuation_required"
            result["diagnostic"] = pending["diagnostic"]
            return result
        except Exception as exc:
            pending["submitted"] = True
            pending["diagnostic"] = self._safe_structure(
                client,
                client.last_json if isinstance(getattr(client, "last_json", None), dict) else {},
            )
            pending["client"] = self._snapshot_client(client)
            self._atomic_json(self._pending_path(username), pending)
            return {
                "status": "verification_continuation_required",
                "message": f"{type(exc).__name__}: {str(exc)[:200]}",
                "diagnostic": pending["diagnostic"],
            }

    def cancel(self, username: str) -> None:
        self._drop_pending(username)
