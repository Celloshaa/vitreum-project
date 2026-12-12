"""Semantic judging and temporal grounding on the persistent Video Studio runtime."""

from __future__ import annotations

import json
from collections import defaultdict
from fractions import Fraction
from pathlib import Path

from pydantic import ValidationError

from goose_video_studio.contracts import (
    CandidateBundle,
    CandidateWindow,
    EditRequirements,
    RefinedRange,
    SemanticJudgment,
    TemporalInterval,
    TemporalQuery,
    TimeMap,
)
from goose_video_studio.errors import ModelOutputInvalid
from goose_video_studio.remote.colab import ColabController
from goose_video_studio.remote.qwen import QwenRunner, _parse_json_object
from goose_video_studio.remote.timelens import TimeLensRunner


class RemoteOrchestrator:
    """Run Qwen and TimeLens sequentially without stopping the shared Colab session."""

    def __init__(
        self,
        controller: ColabController,
        *,
        qwen: object | None = None,
        timelens: object | None = None,
        speech_pipeline: object | None = None,
    ) -> None:
        self.controller = controller
        self.qwen = qwen or QwenRunner(controller)
        self.timelens = timelens or TimeLensRunner(controller)
        self.speech_pipeline = speech_pipeline

    def judge_candidates(
        self,
        bundle: CandidateBundle,
        requirements: EditRequirements,
    ) -> list[SemanticJudgment]:
        by_slot: dict[str, list[CandidateWindow]] = defaultdict(list)
        slot_order: list[str] = []
        for window in bundle.windows:
            if window.slot_label not in by_slot:
                slot_order.append(window.slot_label)
            by_slot[window.slot_label].append(window)

        judgments: list[SemanticJudgment] = []
        try:
            for slot in slot_order:
                for window in by_slot[slot]:
                    judgments.append(self._judge_one(window, requirements))
        finally:
            _unload_if_loaded(self.qwen)
        return judgments

    def _judge_one(
        self,
        window: CandidateWindow,
        requirements: EditRequirements,
    ) -> SemanticJudgment:
        video_path = _required_proxy(window)
        base_prompt = _judgment_prompt(window, requirements)
        prompt = base_prompt
        previous_issue_count: int | None = None

        while True:
            raw, _metadata = self.qwen.infer_text(video_path, prompt)
            judgment, issues = _validate_judgment(raw, window.candidate_id)
            if judgment is not None:
                return judgment

            issue_count = len(issues)
            if previous_issue_count is not None and issue_count >= previous_issue_count:
                raise ModelOutputInvalid(
                    "Qwen judgment repair made no validation progress: " + "; ".join(issues)
                )
            previous_issue_count = issue_count
            prompt = _repair_prompt(base_prompt, raw, issues)

    def refine_ranges(
        self,
        bundle: CandidateBundle,
        queries: list[TemporalQuery],
    ) -> list[RefinedRange]:
        if not queries:
            return []

        windows = {window.candidate_id: window for window in bundle.windows}
        time_maps = {time_map.candidate_id: time_map for time_map in bundle.time_maps}

        refined: list[RefinedRange] = []
        try:
            for query in queries:
                window = windows.get(query.candidate_id)
                time_map = time_maps.get(query.candidate_id)
                if window is None or time_map is None:
                    raise ValueError(f"unknown candidate_id: {query.candidate_id}")
                intervals, _metadata = self.timelens.ground(
                    _required_proxy(window),
                    query.query,
                )
                for start, end in intervals:
                    interval = TemporalInterval(
                        candidate_id=query.candidate_id,
                        query=query.query,
                        start_offset_seconds=start,
                        end_offset_seconds=end,
                    )
                    mapped = _map_interval(time_map, interval)
                    if query.caption_required:
                        if self.speech_pipeline is None:
                            raise ValueError("caption evidence requires a speech pipeline")
                        captions = self.speech_pipeline.captions_for_range(mapped)
                        mapped = mapped.model_copy(update={"captions": tuple(captions)})
                    refined.append(mapped)
        finally:
            _unload_if_loaded(self.timelens)
        return refined


def _unload_if_loaded(component: object) -> None:
    unload = getattr(component, "unload", None)
    if callable(unload) and getattr(component, "_bootstrapped", False):
        unload()


def _required_proxy(window: CandidateWindow) -> Path:
    if window.proxy_path is None:
        raise ValueError(f"candidate {window.candidate_id} has no materialized proxy_path")
    return window.proxy_path


def _judgment_prompt(window: CandidateWindow, requirements: EditRequirements) -> str:
    return (
        "Judge this candidate for the requested Reel story. Return one JSON object only.\n"
        f"candidate_id must be exactly {json.dumps(window.candidate_id)}.\n"
        f"candidate slot: {json.dumps(window.slot_label)}\n"
        "Required fields: candidate_id, semantic_fit. semantic_fit must be between 0 and 1.\n"
        "Optional fields, when evidence supports them: subject_consistency_evidence, "
        "expression_action, composition, transition_suitability, story_value, "
        "recommended_hold_seconds. recommended_hold_seconds must be positive when present.\n"
        "Do not invent visual facts that are not visible in the candidate.\n"
        "Edit requirements: "
        + json.dumps(requirements.model_dump(mode="json"), ensure_ascii=False, sort_keys=True)
    )


def _validate_judgment(
    raw: str,
    expected_candidate_id: str,
) -> tuple[SemanticJudgment | None, list[str]]:
    try:
        payload = _parse_json_object(raw)
    except ModelOutputInvalid as exc:
        return None, [str(exc)]

    try:
        judgment = SemanticJudgment.model_validate(payload)
    except ValidationError as exc:
        issues = [
            f"{'.'.join(str(part) for part in error['loc']) or '<root>'}: "
            f"{error['msg']} ({error['type']})"
            for error in exc.errors(include_url=False)
        ]
        return None, issues

    if judgment.candidate_id != expected_candidate_id:
        return None, [
            f"candidate_id: expected {expected_candidate_id!r}, got {judgment.candidate_id!r}"
        ]
    return judgment, []


def _repair_prompt(base_prompt: str, raw: str, issues: list[str]) -> str:
    return (
        base_prompt
        + "\n\nYour previous JSON failed validation. Return the complete corrected "
        "JSON object only.\n"
        + "Validation errors:\n- "
        + "\n- ".join(issues)
        + "\nPrevious response:\n"
        + raw
    )


def _map_interval(time_map: TimeMap, interval: TemporalInterval) -> RefinedRange:
    proxy_start = Fraction(str(time_map.proxy_start_seconds))
    proxy_end = Fraction(str(time_map.proxy_end_seconds))
    start_seconds = Fraction(str(interval.start_offset_seconds))
    end_seconds = Fraction(str(interval.end_offset_seconds))
    if start_seconds < proxy_start or end_seconds > proxy_end:
        raise ModelOutputInvalid(
            f"TimeLens interval for {interval.candidate_id} is outside candidate proxy bounds"
        )

    ticks_per_second = Fraction(
        time_map.time_base.denominator,
        time_map.time_base.numerator,
    )
    start_pts = time_map.start_pts + round((start_seconds - proxy_start) * ticks_per_second)
    end_pts = time_map.start_pts + round((end_seconds - proxy_start) * ticks_per_second)
    if start_pts < time_map.start_pts or end_pts > time_map.end_pts or end_pts <= start_pts:
        raise ModelOutputInvalid(
            f"TimeLens interval for {interval.candidate_id} does not map inside source range"
        )

    return RefinedRange(
        source_id=time_map.source_id,
        candidate_id=interval.candidate_id,
        start_pts=start_pts,
        end_pts=end_pts,
        time_base=time_map.time_base,
        reason=interval.query,
    )
