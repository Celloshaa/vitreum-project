from __future__ import annotations

import hashlib
import json
import sqlite3
import subprocess
from pathlib import Path

import numpy as np

from goose_video_studio.contracts import (
    InspectedSource,
    Shot,
    SourceAsset,
    SourceManifestEntry,
    TimeBase,
)
from goose_video_studio.media.faces import FaceCrop
from goose_video_studio.retrieval.index import VisualIndexer


class FixtureShotDetector:
    def detect(
        self,
        analysis_video: Path,
        original: Path,
        source: SourceAsset,
    ) -> list[Shot]:
        del analysis_video, original
        midpoint = source.start_pts + source.duration_pts // 2
        return [
            Shot(
                shot_id=f"{source.source_id}:shot:0",
                source_id=source.source_id,
                start_pts=source.start_pts,
                end_pts=midpoint,
                time_base=source.time_base,
            ),
            Shot(
                shot_id=f"{source.source_id}:shot:1",
                source_id=source.source_id,
                start_pts=midpoint,
                end_pts=source.start_pts + source.duration_pts,
                time_base=source.time_base,
            ),
        ]


class FixtureFaceDetector:
    def detect_many(self, image_paths: list[Path]) -> list[list[FaceCrop]]:
        return [[FaceCrop(x=0, y=0, width=4, height=4, score=1.0)] for _ in image_paths]


class FixtureEmbedder:
    def __init__(self) -> None:
        self.calls = 0

    def encode_paths(self, paths: list[Path]) -> np.ndarray:
        self.calls += 1
        rows = []
        for path in paths:
            digest = hashlib.sha256(path.read_bytes()).digest()
            rows.append([byte / 255.0 for byte in digest[:8]])
        return np.asarray(rows, dtype=np.float32)


def _make_vfr_fixture(path: Path) -> None:
    subprocess.run(
        [
            "ffmpeg",
            "-v",
            "error",
            "-y",
            "-f",
            "lavfi",
            "-i",
            "testsrc2=size=160x120:rate=24:duration=2",
            "-f",
            "lavfi",
            "-i",
            "color=c=red:size=160x120:rate=30:duration=2",
            "-filter_complex",
            (
                "[0:v]setpts=PTS-STARTPTS[first];"
                "[1:v]setpts=PTS-STARTPTS[second];"
                "[first][second]concat=n=2:v=1:a=0[v]"
            ),
            "-map",
            "[v]",
            "-fps_mode",
            "vfr",
            "-c:v",
            "libx264",
            "-pix_fmt",
            "yuv420p",
            str(path),
        ],
        check=True,
    )


def _frame_timestamps(path: Path) -> list[float]:
    completed = subprocess.run(
        [
            "ffprobe",
            "-v",
            "error",
            "-select_streams",
            "v:0",
            "-show_frames",
            "-show_entries",
            "frame=best_effort_timestamp_time",
            "-of",
            "json",
            str(path),
        ],
        check=True,
        capture_output=True,
        text=True,
    )
    payload = json.loads(completed.stdout)
    return [
        float(frame["best_effort_timestamp_time"])
        for frame in payload["frames"]
        if "best_effort_timestamp_time" in frame
    ]


def test_index_sources_releases_bootstrapped_remote_visual_models(
    tmp_path: Path,
    monkeypatch,
) -> None:
    class Releasable:
        _bootstrapped = True

        def __init__(self) -> None:
            self.unload_calls = 0

        def unload(self) -> None:
            self.unload_calls += 1

    shot = Releasable()
    face = Releasable()
    embed = Releasable()
    indexer = VisualIndexer(
        data_dir=tmp_path / "data",
        cache_dir=tmp_path / "cache",
        shot_detector=shot,
        face_detector=face,
        embedder=embed,
    )
    monkeypatch.setattr(indexer, "index_source", lambda path: path)

    assert indexer.index_sources(["a.mp4", "b.mp4"]) == ["a.mp4", "b.mp4"]
    assert (shot.unload_calls, face.unload_calls, embed.unload_calls) == (1, 1, 1)


def test_vfr_index_preserves_pts_and_incrementally_adds_dense_samples(
    tmp_path: Path,
) -> None:
    source_path = tmp_path / "vfr-cut.mp4"
    _make_vfr_fixture(source_path)
    original = source_path.read_bytes()
    original_hash = hashlib.sha256(original).hexdigest()

    timestamps = _frame_timestamps(source_path)
    deltas = {
        round(right - left, 6) for left, right in zip(timestamps, timestamps[1:], strict=False)
    }
    assert len(deltas) > 1

    embedder = FixtureEmbedder()
    indexer = VisualIndexer(
        data_dir=tmp_path / "data",
        cache_dir=tmp_path / "cache",
        shot_detector=FixtureShotDetector(),
        face_detector=FixtureFaceDetector(),
        embedder=embedder,
    )

    source = indexer.index_source(source_path)
    assert source.content_hash == original_hash
    assert source_path.read_bytes() == original

    shots = indexer.index.get_shots(source.source_id)
    assert len(shots) == 2
    assert all(shot.start_pts < shot.end_pts for shot in shots)
    assert all(shot.time_base == source.time_base for shot in shots)

    with sqlite3.connect(indexer.index.db_path) as db:
        sample_pts = [
            row[0]
            for row in db.execute(
                "SELECT pts FROM samples WHERE source_id = ? ORDER BY pts",
                (source.source_id,),
            )
        ]
        face_rows = db.execute(
            "SELECT sample_id, face_embedding_row FROM faces WHERE source_id = ?",
            (source.source_id,),
        ).fetchall()

    assert sample_pts == sorted(set(sample_pts))
    assert all(any(shot.start_pts <= pts < shot.end_pts for pts in sample_pts) for shot in shots)
    assert face_rows

    source_cache = tmp_path / "cache" / source.content_hash
    frame_matrix = np.load(source_cache / "frame_embeddings.npy", allow_pickle=False)
    face_matrix = np.load(source_cache / "face_embeddings.npy", allow_pickle=False)
    assert frame_matrix.shape[0] == len(sample_pts)
    assert face_matrix.shape[0] == len(face_rows)

    calls_after_first_index = embedder.calls
    same = indexer.index_source(source_path)
    assert same == source
    assert embedder.calls == calls_after_first_index

    first_shot = shots[0]
    time_base = first_shot.time_base
    start_seconds = first_shot.start_pts * time_base.numerator / time_base.denominator
    end_seconds = first_shot.end_pts * time_base.numerator / time_base.denominator
    added = indexer.resample_range(
        source.source_id,
        start_seconds=start_seconds,
        end_seconds=end_seconds,
        interval_seconds=(end_seconds - start_seconds) / 8,
    )
    assert added > 0
    assert indexer.index.sample_count(source.source_id) > len(sample_pts)
    assert source_path.read_bytes() == original


def test_remote_index_never_executes_local_media_compute(
    tmp_path: Path,
    monkeypatch,
) -> None:
    from goose_video_studio.retrieval import index as index_module

    def local_media_forbidden(*_: object, **__: object) -> object:
        raise AssertionError("remote indexing must not execute local media compute")

    for name in (
        "probe_source",
        "create_analysis_proxy",
        "keyframe_pts",
        "nearest_frame_pts",
        "extract_frame_at_pts",
        "write_face_crop",
    ):
        monkeypatch.setattr(index_module, name, local_media_forbidden)

    manifest = SourceManifestEntry(
        source_id="source-remote",
        absolute_path=Path("/media/huge-source.mp4"),
        byte_size=50_000_000_000,
        mtime_ns=123456789,
    )
    inspected = InspectedSource(
        source_id=manifest.source_id,
        time_base=TimeBase(numerator=1, denominator=1000),
        start_pts=0,
        duration_pts=2000,
        video_codec="h264",
        audio_codec="aac",
        has_audio=True,
    )

    class Workspace:
        bearer_token = "secret"

        def source_url(self, source_id: str) -> str:
            return f"http://127.0.0.1:43210/source/{source_id}"

        def analysis_proxy(self, source: SourceManifestEntry) -> str:
            assert source == manifest
            return "/content/gvs/analysis.mp4"

        def keyframe_pts(self, source: SourceManifestEntry) -> list[int]:
            assert source == manifest
            return [0, 1000]

        def extract_frames(
            self,
            source: SourceManifestEntry,
            pts_values: list[int],
        ) -> list[str]:
            assert source == manifest
            return [f"/content/gvs/frames/{pts}.jpg" for pts in pts_values]

    class RemoteShots:
        _bootstrapped = False

        def detect_remote(
            self,
            analysis_video: str,
            original_url: str,
            bearer_token: str,
            source: InspectedSource,
        ) -> list[Shot]:
            assert analysis_video == "/content/gvs/analysis.mp4"
            assert original_url.endswith("/source/source-remote")
            assert bearer_token == "secret"
            assert source == inspected
            return [
                Shot(
                    shot_id="source-remote:shot:0",
                    source_id=source.source_id,
                    start_pts=0,
                    end_pts=1000,
                    time_base=source.time_base,
                ),
                Shot(
                    shot_id="source-remote:shot:1",
                    source_id=source.source_id,
                    start_pts=1000,
                    end_pts=2000,
                    time_base=source.time_base,
                ),
            ]

    class RemoteFaces:
        _bootstrapped = False

        def detect_remote_paths(self, paths: list[str]) -> list[list[FaceCrop]]:
            return [
                [FaceCrop(x=0, y=0, width=4, height=4, score=1.0)]
                for _ in paths
            ]

        def crop_remote_paths(
            self,
            paths: list[str],
            detections: list[list[FaceCrop]],
        ) -> list[list[str]]:
            assert len(paths) == len(detections)
            return [[f"{path}.face.jpg"] for path in paths]

    class RemoteEmbedder:
        _bootstrapped = False

        def encode_remote_paths(self, paths: list[str]) -> np.ndarray:
            rows = [
                [float(index), float(index + 1), 0.5]
                for index, _path in enumerate(paths)
            ]
            return np.asarray(rows, dtype=np.float32)

    indexer = VisualIndexer(
        data_dir=tmp_path / "data",
        cache_dir=tmp_path / "cache",
        shot_detector=RemoteShots(),
        face_detector=RemoteFaces(),
        embedder=RemoteEmbedder(),
    )
    source = indexer.index_remote_source(
        manifest,
        inspected,
        Workspace(),  # type: ignore[arg-type]
    )

    assert source.source_id == manifest.source_id
    assert source.path == manifest.absolute_path
    assert len(source.content_hash) == 64
    assert indexer.index.sample_count(source.source_id) == 2
    assert indexer.index.face_count(source.source_id) == 2
    assert [shot.shot_id for shot in indexer.index.get_shots(source.source_id)] == [
        "source-remote:shot:0",
        "source-remote:shot:1",
    ]
    assert np.load(
        tmp_path / "cache" / source.content_hash / "frame_embeddings.npy",
        allow_pickle=False,
    ).shape == (2, 3)
