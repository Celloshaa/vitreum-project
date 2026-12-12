from __future__ import annotations

import json
from pathlib import Path

import pytest

from goose_video_studio.contracts import (
    CandidateBundle,
    CandidateWindow,
    EditRequirements,
    TemporalQuery,
    TimeBase,
    TimeMap,
    TranscriptSegment,
)
from goose_video_studio.errors import ModelOutputInvalid
from goose_video_studio.remote.orchestrator import RemoteOrchestrator

TB = TimeBase(numerator=1, denominator=1_000)


class FakeController:
    def __init__(self) -> None:
        self.stop_calls = 0

    def stop(self) -> None:
        self.stop_calls += 1


class FakeQwen:
    _bootstrapped = True

    def __init__(self, controller: FakeController, responses: list[str]) -> None:
        self.controller = controller
        self.responses = iter(responses)
        self.calls: list[tuple[Path, str]] = []
        self.unload_calls = 0

    def infer_text(self, video_path: Path, prompt: str):
        self.calls.append((Path(video_path), prompt))
        return next(self.responses), {}

    def unload(self) -> None:
        self.unload_calls += 1


class FakeTimeLens:
    _bootstrapped = True

    def __init__(
        self,
        controller: FakeController,
        intervals: list[tuple[float, float]],
    ) -> None:
        self.controller = controller
        self.intervals = intervals
        self.calls: list[tuple[Path, str]] = []
        self.unload_calls = 0

    def ground(self, video_path: Path, query: str):
        self.calls.append((Path(video_path), query))
        return list(self.intervals), {}

    def unload(self) -> None:
        self.unload_calls += 1


def make_bundle(tmp_path: Path, count: int = 1) -> CandidateBundle:
    windows = []
    maps = []
    for index in range(count):
        candidate_id = f"c-{index}"
        proxy = tmp_path / f"{candidate_id}.mp4"
        proxy.write_bytes(b"candidate")
        start_pts = 1_000 + index * 2_000
        end_pts = start_pts + 1_000
        slot = "before" if index % 2 == 0 else "reveal"
        windows.append(
            CandidateWindow(
                candidate_id=candidate_id,
                source_id="source-1",
                slot_label=slot,
                start_pts=start_pts,
                end_pts=end_pts,
                time_base=TB,
                proxy_path=proxy,
            )
        )
        maps.append(
            TimeMap(
                candidate_id=candidate_id,
                source_id="source-1",
                start_pts=start_pts,
                end_pts=end_pts,
                time_base=TB,
                proxy_start_seconds=0.0,
                proxy_end_seconds=1.0,
            )
        )
    return CandidateBundle(bundle_id="bundle-1", windows=tuple(windows), time_maps=tuple(maps))


def test_judges_every_candidate_without_fixed_shortlist_and_keeps_session(tmp_path: Path) -> None:
    bundle = make_bundle(tmp_path, count=10)
    responses = [
        json.dumps({"candidate_id": window.candidate_id, "semantic_fit": 0.8})
        for window in [
            *[item for item in bundle.windows if item.slot_label == "before"],
            *[item for item in bundle.windows if item.slot_label == "reveal"],
        ]
    ]
    controller = FakeController()
    qwen = FakeQwen(controller, responses)
    timelens = FakeTimeLens(controller, [])
    orchestrator = RemoteOrchestrator(controller, qwen=qwen, timelens=timelens)

    judgments = orchestrator.judge_candidates(
        bundle,
        EditRequirements(narrative_slots=("before", "reveal")),
    )

    assert len(judgments) == 10
    assert {item.candidate_id for item in judgments} == {
        window.candidate_id for window in bundle.windows
    }
    assert [path.stem for path, _ in qwen.calls[:5]] == ["c-0", "c-2", "c-4", "c-6", "c-8"]
    assert qwen.unload_calls == 1
    assert qwen.controller is timelens.controller is controller
    assert controller.stop_calls == 0


def test_structured_repair_continues_only_while_validation_errors_decrease(
    tmp_path: Path,
) -> None:
    bundle = make_bundle(tmp_path)
    controller = FakeController()
    qwen = FakeQwen(
        controller,
        [
            json.dumps({"story_value": "visible reveal"}),
            json.dumps({"candidate_id": "c-0"}),
            json.dumps({"candidate_id": "c-0", "semantic_fit": 0.9}),
        ],
    )
    orchestrator = RemoteOrchestrator(
        controller,
        qwen=qwen,
        timelens=FakeTimeLens(controller, []),
    )

    result = orchestrator.judge_candidates(
        bundle,
        EditRequirements(narrative_slots=("before",)),
    )

    assert result[0].semantic_fit == 0.9
    assert len(qwen.calls) == 3
    assert "Validation errors:" in qwen.calls[1][1]
    assert "Validation errors:" in qwen.calls[2][1]


def test_structured_repair_fails_when_invalid_shape_stops_improving(tmp_path: Path) -> None:
    bundle = make_bundle(tmp_path)
    controller = FakeController()
    invalid = json.dumps({"candidate_id": "c-0"})
    qwen = FakeQwen(controller, [invalid, invalid])
    orchestrator = RemoteOrchestrator(
        controller,
        qwen=qwen,
        timelens=FakeTimeLens(controller, []),
    )

    with pytest.raises(ModelOutputInvalid, match="no validation progress"):
        orchestrator.judge_candidates(
            bundle,
            EditRequirements(narrative_slots=("before",)),
        )

    assert len(qwen.calls) == 2


def test_timelens_intervals_map_back_to_authoritative_pts_without_stopping_session(
    tmp_path: Path,
) -> None:
    bundle = make_bundle(tmp_path)
    controller = FakeController()
    qwen = FakeQwen(controller, [])
    timelens = FakeTimeLens(controller, [(0.1234, 0.7896)])
    orchestrator = RemoteOrchestrator(controller, qwen=qwen, timelens=timelens)

    refined = orchestrator.refine_ranges(
        bundle,
        [TemporalQuery(candidate_id="c-0", query="reveal onset and end")],
    )

    assert len(refined) == 1
    assert refined[0].source_id == "source-1"
    assert refined[0].candidate_id == "c-0"
    assert refined[0].start_pts == 1_123
    assert refined[0].end_pts == 1_790
    assert refined[0].time_base == TB
    assert refined[0].reason == "reveal onset and end"
    assert qwen.unload_calls == 0
    assert timelens.unload_calls == 1
    assert qwen.controller is timelens.controller is controller
    assert controller.stop_calls == 0


def test_caption_required_temporal_query_attaches_selected_caption_evidence(
    tmp_path: Path,
) -> None:
    bundle = make_bundle(tmp_path)
    controller = FakeController()
    timelens = FakeTimeLens(controller, [(0.1, 0.9)])

    class FakeSpeechPipeline:
        def __init__(self) -> None:
            self.calls = 0

        def captions_for_range(self, refined):
            self.calls += 1
            return [
                TranscriptSegment(
                    source_id=refined.source_id,
                    text="سلام دنیا",
                    language="fa",
                    start_pts=refined.start_pts,
                    end_pts=refined.end_pts,
                    time_base=refined.time_base,
                )
            ]

    speech = FakeSpeechPipeline()
    orchestrator = RemoteOrchestrator(
        controller,
        qwen=FakeQwen(controller, []),
        timelens=timelens,
        speech_pipeline=speech,
    )

    refined = orchestrator.refine_ranges(
        bundle,
        [
            TemporalQuery(
                candidate_id="c-0",
                query="selected speech",
                caption_required=True,
            )
        ],
    )

    assert speech.calls == 1
    assert len(refined) == 1
    assert refined[0].captions[0].text == "سلام دنیا"
