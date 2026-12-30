#!/usr/bin/env python3
"""Deterministic scenario-harness checks; no product/provider/platform execution."""
import contextlib
import importlib.util
import io
import json
from pathlib import Path
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch


spec = importlib.util.spec_from_file_location("scenarios", Path(__file__).with_name("run-conversation-scenarios.py"))
scenarios = importlib.util.module_from_spec(spec)
spec.loader.exec_module(scenarios)


class ScenarioFixtures(unittest.TestCase):
    def test_address_acceptance_rejects_observed_false_positive_and_missing_facts(self):
        good = "سلام عزیزم. آدرس سالن عمارت طوبی، جنب کبار و دیبگان است. ساعت کاری ثابتی نداریم؛ قبل از مراجعه برای هماهنگی پیام بدهید."

        def accepted(text, **overrides):
            response = dict(state="succeeded", sent=True, outbound=[{"text": text}], replyText=text)
            response.update(overrides)
            checks = []
            scenarios.evaluate_address_hours(response, checks, [{}] * 13)
            return all(check["passed"] for check in checks)

        self.assertTrue(accepted(good))
        self.assertFalse(accepted("سلام عزیزم، وقتتون بخیر 🫶🏻 آدرس سالن عمارت طوبی، کنار کبار و دیبگان است. برای مشاوره حضوری و ثبت وقت پیام بدهید تا زمان مناسبیMPTYMPTY"))
        self.assertFalse(accepted(good + " MPTYMPTY"))
        self.assertFalse(accepted("آدرس عمارت طوبی، کنار کبار و دیبگان است؛ برای مشاوره پیام بدهید."))
        self.assertFalse(accepted(good.replace("دیبگان", "")))
        self.assertFalse(accepted(good, sent=False))
        self.assertFalse(accepted(good, outbound=[{}, {}]))

    def test_native_customer_identity_isolates_cases_and_runs_but_preserves_replay(self):
        def payload(run="run-a", conversation="address", channel="dm", post=None):
            return scenarios.inbound_payload(run_id=run, channel=channel,
                conversation_id=conversation, contact_id="vitreum_scout",
                messages=[scenarios.message("message-1", "سلام")], post_id=post)

        first = payload()
        self.assertEqual(first["contactId"], payload()["contactId"])
        self.assertNotEqual(first["contactId"], payload(conversation="thanks")["contactId"])
        self.assertNotEqual(first["contactId"], payload(run="run-b")["contactId"])
        comment = payload(conversation="", channel="comment", post="post-a")
        self.assertNotEqual(first["contactId"], comment["contactId"])
        self.assertNotEqual(comment["contactId"],
            payload(conversation="", channel="comment", post="post-b")["contactId"])
    def test_usage_unknown_partial_and_reported_zero(self):
        self.assertIsNone(scenarios.usage_summary({})["totals"]["providerInputTokens"])
        self.assertIsNone(scenarios.usage_summary({"aiUsage": [
            {"providerInputTokens": 7}, {}]})["totals"]["providerInputTokens"])
        self.assertEqual(0, scenarios.usage_summary({"aiUsage": [
            {"providerInputTokens": 0}]})["totals"]["providerInputTokens"])

    def test_selected_replay_has_no_unrelated_dependencies(self):
        calls = []
        def request(client, method, path, **kwargs):
            calls.append((method, path))
            if path == "/api/auth/session":
                return {"authenticated": True}
            self.assertEqual("/api/internal/simulation/turn", path)
            count = sum(item[1] == path for item in calls)
            return {"replyText": "سلام", "outbound": [{}] if count == 1 else [],
                    "state": "succeeded" if count == 1 else "already_sent"}
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            token = root / "session"
            token.write_text("synthetic-token")
            args = SimpleNamespace(only="dm_replay_idempotency", skip_kb_chat=False,
                base_url="http://127.0.0.1:5056", fixture=str(scenarios.DEFAULT_FIXTURE),
                session_file=str(token), report=str(root / "report.json"))
            with patch.object(scenarios.ApiClient, "request_json", request), \
                    patch.object(scenarios, "DEFAULT_MEDIA_DIR", root / "missing"), \
                    contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(0, scenarios.run(args))
            report = json.loads(Path(args.report).read_text())
            self.assertEqual(["dm_replay_idempotency"], report["selected"])
            self.assertEqual([], report["sampleInputs"])
            self.assertEqual(3, len(calls))

    def test_invalid_selection_makes_no_api_call(self):
        with tempfile.TemporaryDirectory() as directory:
            token = Path(directory) / "session"
            token.write_text("synthetic-token")
            for selection in ("", ",", "not_registered", "dm_thanks,typo"):
                args = SimpleNamespace(only=selection, skip_kb_chat=False,
                    base_url="http://localhost", fixture=str(scenarios.DEFAULT_FIXTURE),
                    session_file=str(token), report=str(Path(directory) / "report.json"))
                with patch.object(scenarios.ApiClient, "request_json") as request:
                    with self.assertRaises(scenarios.ScenarioError):
                        scenarios.run(args)
                    request.assert_not_called()

    def test_incremental_private_compact_report_and_empty_checks_fail(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "report.json"
            report = {"scenarios": []}
            with contextlib.redirect_stdout(io.StringIO()):
                first = scenarios.run_scenario(report, "first", lambda: {
                    "checks": [{"passed": True}], "request": {"base64": "c2FtcGxl"}}, path)
                self.assertTrue(first["ok"])
                with self.assertRaises(KeyboardInterrupt):
                    scenarios.run_scenario(report, "interrupted", lambda: (_ for _ in ()).throw(KeyboardInterrupt()), path)
                self.assertEqual(1, len(json.loads(path.read_text())["scenarios"]))
                self.assertFalse(scenarios.run_scenario(report, "empty", lambda: {"checks": []}, path)["ok"])
            stored = json.loads(path.read_text())
            self.assertNotIn("base64", stored["scenarios"][0]["request"])
            self.assertIn("mediaReference", stored["scenarios"][0]["request"])
            self.assertEqual(0o600, path.stat().st_mode & 0o777)


if __name__ == "__main__":
    unittest.main()
