from __future__ import annotations

from pathlib import Path

import numpy as np

from goose_video_studio.contracts import (
    MomentQuery,
    Shot,
    SourceAsset,
    TemporalSample,
    TimeBase,
    TranscriptSegment,
)
from goose_video_studio.retrieval.index import VisualIndex
from goose_video_studio.retrieval.search import MomentSearcher

TB = TimeBase(numerator=1, denominator=1_000)


class FakeTextEmbedder:
    _bootstrapped = True

    def __init__(self) -> None:
        self.unload_calls = 0

    def encode_texts(self, texts):
        assert tuple(texts) == ("reveal",)
        return np.asarray([[1.0, 0.0]], dtype=np.float32)

    def unload(self) -> None:
        self.unload_calls += 1


def source(source_id: str, content_hash: str) -> SourceAsset:
    return SourceAsset(
        source_id=source_id,
        path=Path(f"/media/{content_hash}.mp4"),
        content_hash=content_hash,
        time_base=TB,
        duration_pts=1_000,
        video_codec="h264",
        has_audio=False,
    )


def insert_source(index: VisualIndex, asset: SourceAsset, matrix: np.ndarray) -> None:
    shots = [
        Shot(
            shot_id=f"{asset.source_id}:shot:0",
            source_id=asset.source_id,
            start_pts=0,
            end_pts=100,
            time_base=TB,
        ),
        Shot(
            shot_id=f"{asset.source_id}:shot:1",
            source_id=asset.source_id,
            start_pts=100,
            end_pts=200,
            time_base=TB,
        ),
    ]
    samples = [
        TemporalSample(
            sample_id=f"{asset.source_id}:sample:50",
            source_id=asset.source_id,
            pts=50,
            time_base=TB,
            shot_id=shots[0].shot_id,
            face_present=asset.source_id == "source-a",
        ),
        TemporalSample(
            sample_id=f"{asset.source_id}:sample:150",
            source_id=asset.source_id,
            pts=150,
            time_base=TB,
            shot_id=shots[1].shot_id,
        ),
    ]
    cache = index.cache_dir / asset.content_hash
    cache.mkdir(parents=True)
    np.save(cache / "frame_embeddings.npy", matrix.astype(np.float32), allow_pickle=False)
    with index._connect() as db:
        db.execute(
            "INSERT INTO sources(source_id,content_hash,path,payload_json) VALUES(?,?,?,?)",
            (asset.source_id, asset.content_hash, str(asset.path), asset.model_dump_json()),
        )
        db.executemany(
            "INSERT INTO shots(shot_id,source_id,payload_json) VALUES(?,?,?)",
            [(s.shot_id, asset.source_id, s.model_dump_json()) for s in shots],
        )
        db.executemany(
            """
            INSERT INTO samples(
                sample_id, source_id, pts, frame_path,
                frame_embedding_row, payload_json
            ) VALUES (?, ?, ?, ?, ?, ?)
            """,
            [
                (
                    s.sample_id,
                    asset.source_id,
                    s.pts,
                    f"/frames/{s.sample_id}.jpg",
                    i,
                    s.model_dump_json(),
                )
                for i, s in enumerate(samples)
            ],
        )
        if asset.source_id == "source-a":
            db.execute(
                """
                INSERT INTO faces(
                    face_id, source_id, sample_id, crop_path, x, y,
                    width, height, score, face_embedding_row
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """,
                (
                    "face-a",
                    asset.source_id,
                    samples[0].sample_id,
                    "/faces/a.jpg",
                    0,
                    0,
                    10,
                    10,
                    1.0,
                    0,
                ),
            )
            np.save(
                cache / "face_embeddings.npy",
                np.asarray([[0.6, 0.8]], dtype=np.float32),
                allow_pickle=False,
            )


def test_planted_event_merges_overlap_preserves_close_event_and_source_coverage(
    tmp_path: Path,
) -> None:
    index = VisualIndex(tmp_path / "data", tmp_path / "cache")
    a = source("source-a", "hash-a")
    b = source("source-b", "hash-b")
    insert_source(index, a, np.asarray([[1.0, 0.0], [0.8, 0.2]]))
    insert_source(index, b, np.asarray([[0.9, 0.1], [0.2, 0.8]]))
    index.replace_transcript(
        a.source_id,
        [
            TranscriptSegment(
                source_id=a.source_id, text="reveal now", start_pts=20, end_pts=80, time_base=TB
            ),
            TranscriptSegment(
                source_id=a.source_id, text="reveal again", start_pts=120, end_pts=180, time_base=TB
            ),
        ],
    )
    embedder = FakeTextEmbedder()
    hits = MomentSearcher(index, embedder).search(
        MomentQuery(query_text="reveal", slot_label="reveal", face_centric=True)
    )
    ah = [h for h in hits if h.source_id == a.source_id]
    assert {(h.start_pts, h.end_pts) for h in ah} == {(0, 100), (100, 200)}
    assert any("transcript" in h.evidence for h in ah)
    assert any(h.face_score is not None for h in ah)
    assert len({h.source_id for h in hits[:2]}) == 2
    assert embedder.unload_calls == 1
    assert (
        len(
            MomentSearcher(index, FakeTextEmbedder()).search(
                MomentQuery(query_text="reveal", slot_label="reveal", max_hits=2)
            )
        )
        == 2
    )
