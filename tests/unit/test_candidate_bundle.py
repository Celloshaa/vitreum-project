from __future__ import annotations

import subprocess
from pathlib import Path

from goose_video_studio.contracts import MomentHit, Shot
from goose_video_studio.media.probe import probe_source
from goose_video_studio.retrieval.bundle import CandidateBundler
from goose_video_studio.retrieval.quality import QualityScore


class FakeIndex:
    def __init__(self, source, shots):
        self.source = source
        self.shots = shots

    def get_source(self, source_id):
        return self.source if source_id == self.source.source_id else None

    def get_shots(self, source_id):
        return self.shots if source_id == self.source.source_id else []


class FakeRanker:
    _bootstrapped = True

    def __init__(self):
        self.scored_ids = set()
        self.scored_paths = []
        self.unload_calls = 0

    def score(self, clips):
        self.scored_ids = set(clips)
        self.scored_paths = list(clips.values())
        return {cid: QualityScore(cid, 0.5, 0.5, float(i + 1)) for i, cid in enumerate(clips)}

    def unload(self):
        self.unload_calls += 1


def make_video(path: Path):
    subprocess.run(
        [
            "ffmpeg",
            "-v",
            "error",
            "-y",
            "-f",
            "lavfi",
            "-i",
            "testsrc2=size=160x120:rate=24:duration=6",
            "-c:v",
            "libx264",
            "-pix_fmt",
            "yuv420p",
            str(path),
        ],
        check=True,
    )


def test_bundle_natural_shots_overlap_merge_slot_coverage_and_exact_maps(tmp_path: Path) -> None:
    path = tmp_path / "source.mp4"
    make_video(path)
    source = probe_source(path)
    third = source.duration_pts // 3
    bounds = [
        source.start_pts,
        source.start_pts + third,
        source.start_pts + 2 * third,
        source.start_pts + source.duration_pts,
    ]
    shots = [
        Shot(
            shot_id=f"shot-{i}",
            source_id=source.source_id,
            start_pts=bounds[i],
            end_pts=bounds[i + 1],
            time_base=source.time_base,
        )
        for i in range(3)
    ]

    def hit(hid, slot, i, score, offset=1):
        shot = shots[i]
        return MomentHit(
            hit_id=hid,
            source_id=source.source_id,
            slot_label=slot,
            start_pts=shot.start_pts + offset,
            end_pts=shot.end_pts - offset,
            time_base=source.time_base,
            semantic_score=score,
            evidence=("siglip-frame",),
        )

    hits = [
        hit("h1", "reveal", 0, 0.95),
        hit("h2", "reveal", 0, 0.9, 2),
        hit("h3", "reveal", 1, 0.85),
        hit("h4", "closing", 2, 0.8),
    ]
    ranker = FakeRanker()
    bundle = CandidateBundler(FakeIndex(source, shots), tmp_path / "cache", ranker).build(hits)
    assert len(bundle.windows) == 3
    assert {w.slot_label for w in bundle.windows[:2]} == {"reveal", "closing"}
    reveals = [w for w in bundle.windows if w.slot_label == "reveal"]
    assert {(w.start_pts, w.end_pts) for w in reveals} == {
        (shots[0].start_pts, shots[0].end_pts),
        (shots[1].start_pts, shots[1].end_pts),
    }
    assert len(ranker.scored_ids) == 2 and all(
        p != source.path and p.is_file() for p in ranker.scored_paths
    )
    maps = {m.candidate_id: m for m in bundle.time_maps}
    for w in bundle.windows:
        m = maps[w.candidate_id]
        assert (m.start_pts, m.end_pts, m.time_base) == (w.start_pts, w.end_pts, source.time_base)
        assert m.proxy_start_seconds == 0.0
        assert (
            m.proxy_end_seconds
            == (w.end_pts - w.start_pts) * source.time_base.numerator / source.time_base.denominator
        )
