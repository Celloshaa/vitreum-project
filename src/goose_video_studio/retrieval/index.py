"""SQLite metadata plus NumPy embedding storage for the local visual index."""

from __future__ import annotations

import hashlib
import sqlite3
from collections.abc import Iterable
from pathlib import Path

import numpy as np

from goose_video_studio.contracts import (
    InspectedSource,
    Shot,
    SourceAsset,
    SourceManifestEntry,
    TemporalSample,
    TranscriptSegment,
)
from goose_video_studio.media.faces import FaceCrop, YuNetFaceDetector, write_face_crop
from goose_video_studio.media.frames import extract_frame_at_pts
from goose_video_studio.media.probe import keyframe_pts, nearest_frame_pts, probe_source
from goose_video_studio.media.proxy import create_analysis_proxy
from goose_video_studio.media.sampling import DenseRange, coverage_targets, dense_targets
from goose_video_studio.media.shots import TransNetV2ShotDetector
from goose_video_studio.remote.colab import ColabController
from goose_video_studio.remote.workspace import RemoteMediaWorkspace
from goose_video_studio.retrieval.embed import SigLIP2Embedder


class VisualIndex:
    def __init__(self, data_dir: Path, cache_dir: Path) -> None:
        self.data_dir = data_dir
        self.cache_dir = cache_dir
        self.data_dir.mkdir(parents=True, exist_ok=True)
        self.cache_dir.mkdir(parents=True, exist_ok=True)
        self.db_path = self.data_dir / "visual_index.sqlite3"
        self._init_schema()

    def _connect(self) -> sqlite3.Connection:
        connection = sqlite3.connect(self.db_path)
        connection.row_factory = sqlite3.Row
        connection.execute("PRAGMA foreign_keys = ON")
        return connection

    def _init_schema(self) -> None:
        with self._connect() as connection:
            connection.executescript(
                """
                CREATE TABLE IF NOT EXISTS sources (
                    source_id TEXT PRIMARY KEY,
                    content_hash TEXT NOT NULL UNIQUE,
                    path TEXT NOT NULL,
                    payload_json TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS shots (
                    shot_id TEXT PRIMARY KEY,
                    source_id TEXT NOT NULL REFERENCES sources(source_id) ON DELETE CASCADE,
                    payload_json TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS samples (
                    sample_id TEXT PRIMARY KEY,
                    source_id TEXT NOT NULL REFERENCES sources(source_id) ON DELETE CASCADE,
                    pts INTEGER NOT NULL,
                    frame_path TEXT NOT NULL,
                    frame_embedding_row INTEGER NOT NULL,
                    payload_json TEXT NOT NULL,
                    UNIQUE(source_id, pts)
                );
                CREATE TABLE IF NOT EXISTS faces (
                    face_id TEXT PRIMARY KEY,
                    source_id TEXT NOT NULL REFERENCES sources(source_id) ON DELETE CASCADE,
                    sample_id TEXT NOT NULL REFERENCES samples(sample_id) ON DELETE CASCADE,
                    crop_path TEXT NOT NULL,
                    x INTEGER NOT NULL,
                    y INTEGER NOT NULL,
                    width INTEGER NOT NULL,
                    height INTEGER NOT NULL,
                    score REAL NOT NULL,
                    face_embedding_row INTEGER NOT NULL
                );
                CREATE TABLE IF NOT EXISTS transcript_state (
                    source_id TEXT PRIMARY KEY REFERENCES sources(source_id) ON DELETE CASCADE
                );
                CREATE TABLE IF NOT EXISTS transcript_segments (
                    source_id TEXT NOT NULL REFERENCES sources(source_id) ON DELETE CASCADE,
                    start_pts INTEGER NOT NULL,
                    end_pts INTEGER NOT NULL,
                    payload_json TEXT NOT NULL,
                    PRIMARY KEY(source_id, start_pts, end_pts)
                );
                CREATE TABLE IF NOT EXISTS transcript_words (
                    source_id TEXT NOT NULL,
                    segment_start_pts INTEGER NOT NULL,
                    segment_end_pts INTEGER NOT NULL,
                    word_index INTEGER NOT NULL,
                    payload_json TEXT NOT NULL,
                    PRIMARY KEY(
                        source_id, segment_start_pts, segment_end_pts, word_index
                    ),
                    FOREIGN KEY(source_id, segment_start_pts, segment_end_pts)
                        REFERENCES transcript_segments(source_id, start_pts, end_pts)
                        ON DELETE CASCADE
                );
                CREATE VIRTUAL TABLE IF NOT EXISTS transcript_fts USING fts5(
                    source_id UNINDEXED,
                    start_pts UNINDEXED,
                    end_pts UNINDEXED,
                    text
                );
                """
            )

    @staticmethod
    def _append_matrix(path: Path, rows: np.ndarray) -> int:
        if rows.ndim != 2:
            raise ValueError("embedding matrix must be rank 2")
        if rows.shape[0] == 0:
            return 0
        path.parent.mkdir(parents=True, exist_ok=True)
        if path.is_file():
            existing = np.load(path, allow_pickle=False)
            if existing.ndim != 2 or existing.shape[1] != rows.shape[1]:
                raise ValueError("embedding dimension changed for an existing source")
            start_row = int(existing.shape[0])
            combined = np.concatenate((existing, rows), axis=0)
        else:
            start_row = 0
            combined = rows
        temporary = path.with_suffix(path.suffix + ".tmp.npy")
        np.save(temporary, combined, allow_pickle=False)
        temporary.replace(path)
        return start_row

    def get_source(self, source_id: str) -> SourceAsset | None:
        with self._connect() as connection:
            row = connection.execute(
                "SELECT payload_json FROM sources WHERE source_id = ?",
                (source_id,),
            ).fetchone()
        return SourceAsset.model_validate_json(row["payload_json"]) if row else None

    def get_shots(self, source_id: str) -> list[Shot]:
        with self._connect() as connection:
            rows = connection.execute(
                "SELECT payload_json FROM shots WHERE source_id = ? ORDER BY rowid",
                (source_id,),
            ).fetchall()
        return [Shot.model_validate_json(row["payload_json"]) for row in rows]

    def sample_count(self, source_id: str) -> int:
        with self._connect() as connection:
            row = connection.execute(
                "SELECT COUNT(*) AS count FROM samples WHERE source_id = ?",
                (source_id,),
            ).fetchone()
        return int(row["count"])

    def face_count(self, source_id: str) -> int:
        with self._connect() as connection:
            row = connection.execute(
                "SELECT COUNT(*) AS count FROM faces WHERE source_id = ?",
                (source_id,),
            ).fetchone()
        return int(row["count"])

    def replace_transcript(
        self,
        source_id: str,
        segments: Iterable[TranscriptSegment],
    ) -> None:
        transcript = list(segments)
        if any(segment.source_id != source_id for segment in transcript):
            raise ValueError("transcript segment source_id does not match source")

        with self._connect() as connection:
            connection.execute("DELETE FROM transcript_fts WHERE source_id = ?", (source_id,))
            connection.execute("DELETE FROM transcript_segments WHERE source_id = ?", (source_id,))
            connection.execute(
                "INSERT OR IGNORE INTO transcript_state(source_id) VALUES (?)",
                (source_id,),
            )
            for segment in transcript:
                connection.execute(
                    """
                    INSERT INTO transcript_segments(
                        source_id, start_pts, end_pts, payload_json
                    ) VALUES (?, ?, ?, ?)
                    """,
                    (
                        source_id,
                        segment.start_pts,
                        segment.end_pts,
                        segment.model_dump_json(),
                    ),
                )
                connection.execute(
                    """
                    INSERT INTO transcript_fts(source_id, start_pts, end_pts, text)
                    VALUES (?, ?, ?, ?)
                    """,
                    (source_id, segment.start_pts, segment.end_pts, segment.text),
                )
                connection.executemany(
                    """
                    INSERT INTO transcript_words(
                        source_id, segment_start_pts, segment_end_pts,
                        word_index, payload_json
                    ) VALUES (?, ?, ?, ?, ?)
                    """,
                    [
                        (
                            source_id,
                            segment.start_pts,
                            segment.end_pts,
                            index,
                            word.model_dump_json(),
                        )
                        for index, word in enumerate(segment.words)
                    ],
                )

    def transcript_indexed(self, source_id: str) -> bool:
        with self._connect() as connection:
            row = connection.execute(
                "SELECT 1 FROM transcript_state WHERE source_id = ?",
                (source_id,),
            ).fetchone()
        return row is not None

    def get_transcript(self, source_id: str) -> list[TranscriptSegment]:
        with self._connect() as connection:
            rows = connection.execute(
                """
                SELECT payload_json
                FROM transcript_segments
                WHERE source_id = ?
                ORDER BY start_pts, end_pts
                """,
                (source_id,),
            ).fetchall()
        return [TranscriptSegment.model_validate_json(row["payload_json"]) for row in rows]


class VisualIndexer:
    def __init__(
        self,
        data_dir: Path,
        cache_dir: Path,
        *,
        controller: ColabController | None = None,
        shot_detector: object | None = None,
        face_detector: object | None = None,
        embedder: object | None = None,
    ) -> None:
        self.index = VisualIndex(data_dir, cache_dir)
        self.cache_dir = cache_dir
        if shot_detector is None or face_detector is None or embedder is None:
            controller = controller or ColabController()
        self.shot_detector = shot_detector or TransNetV2ShotDetector(controller)
        self.face_detector = face_detector or YuNetFaceDetector(controller)
        self.embedder = embedder or SigLIP2Embedder(controller)

    def index_sources(self, paths: Iterable[str | Path]) -> list[SourceAsset]:
        source_paths = list(paths)
        if not source_paths:
            return []
        try:
            return [self.index_source(path) for path in source_paths]
        finally:
            for component in (self.shot_detector, self.face_detector, self.embedder):
                unload = getattr(component, "unload", None)
                if callable(unload) and getattr(component, "_bootstrapped", False):
                    unload()

    def index_source(self, path: str | Path) -> SourceAsset:
        source = probe_source(path)
        existing = self.index.get_source(source.source_id)
        if existing is not None:
            return existing

        source_cache = self.cache_dir / source.content_hash
        proxy = create_analysis_proxy(source.path, source_cache / "analysis.mp4")
        shots = self.shot_detector.detect(proxy, source.path, source)
        targets = coverage_targets(shots, keyframe_pts(source.path))

        with self.index._connect() as connection:
            connection.execute(
                """
                INSERT INTO sources(source_id, content_hash, path, payload_json)
                VALUES (?, ?, ?, ?)
                """,
                (
                    source.source_id,
                    source.content_hash,
                    str(source.path),
                    source.model_dump_json(),
                ),
            )
            connection.executemany(
                "INSERT INTO shots(shot_id, source_id, payload_json) VALUES (?, ?, ?)",
                [(shot.shot_id, source.source_id, shot.model_dump_json()) for shot in shots],
            )
        self._add_targets(source, shots, targets)
        return source

    def index_remote_sources(
        self,
        entries: Iterable[tuple[SourceManifestEntry, InspectedSource]],
        workspace: RemoteMediaWorkspace,
    ) -> list[SourceAsset]:
        """Build baseline visual evidence with all media/model work in Colab."""
        pairs = list(entries)
        if not pairs:
            return []

        results: list[SourceAsset] = []
        pending: list[
            tuple[SourceManifestEntry, InspectedSource, SourceAsset, list[Shot]]
        ] = []
        try:
            for manifest, inspected in pairs:
                source = _remote_source_asset(manifest, inspected)
                existing = self.index.get_source(source.source_id)
                if existing is not None:
                    results.append(existing)
                    continue

                analysis_video = workspace.analysis_proxy(manifest)
                shots = self.shot_detector.detect_remote(
                    analysis_video,
                    workspace.source_url(manifest.source_id),
                    workspace.bearer_token,
                    inspected,
                )
                pending.append((manifest, inspected, source, shots))
                results.append(source)

            _unload_component(self.shot_detector)

            for manifest, _inspected, source, shots in pending:
                keyframes = workspace.keyframe_pts(manifest)
                # Keyframes cover continuous spans; exact TransNet shot starts guarantee
                # that even a short shot with no internal keyframe has index evidence.
                sample_pts = sorted(
                    set(keyframes).union(shot.start_pts for shot in shots)
                )
                self._persist_remote_source(source, shots)
                self._add_remote_pts(
                    manifest,
                    source,
                    shots,
                    sample_pts,
                    workspace,
                )
        finally:
            for component in (self.shot_detector, self.face_detector, self.embedder):
                _unload_component(component)
        return results

    def index_remote_source(
        self,
        manifest: SourceManifestEntry,
        inspected: InspectedSource,
        workspace: RemoteMediaWorkspace,
    ) -> SourceAsset:
        """Index one manifest entry through the production remote-media path."""
        return self.index_remote_sources(((manifest, inspected),), workspace)[0]

    def _persist_remote_source(self, source: SourceAsset, shots: list[Shot]) -> None:
        with self.index._connect() as connection:
            connection.execute(
                """
                INSERT INTO sources(source_id, content_hash, path, payload_json)
                VALUES (?, ?, ?, ?)
                """,
                (
                    source.source_id,
                    source.content_hash,
                    str(source.path),
                    source.model_dump_json(),
                ),
            )
            connection.executemany(
                "INSERT INTO shots(shot_id, source_id, payload_json) VALUES (?, ?, ?)",
                [
                    (shot.shot_id, source.source_id, shot.model_dump_json())
                    for shot in shots
                ],
            )

    def _add_remote_pts(
        self,
        manifest: SourceManifestEntry,
        source: SourceAsset,
        shots: list[Shot],
        pts_values: list[int],
        workspace: RemoteMediaWorkspace,
    ) -> None:
        source_cache = self.cache_dir / source.content_hash
        frame_embedding_path = source_cache / "frame_embeddings.npy"
        face_embedding_path = source_cache / "face_embeddings.npy"

        with self.index._connect() as connection:
            existing_pts = {
                int(row["pts"])
                for row in connection.execute(
                    "SELECT pts FROM samples WHERE source_id = ?",
                    (source.source_id,),
                )
            }
        ordered_pts = sorted(
            pts for pts in set(pts_values)
            if pts not in existing_pts
            and source.start_pts <= pts < source.start_pts + source.duration_pts
        )
        if not ordered_pts:
            return

        frame_paths = workspace.extract_frames(manifest, ordered_pts)
        if len(frame_paths) != len(ordered_pts):
            raise ValueError("remote frame count does not match requested PTS")

        detected_batches = self.face_detector.detect_remote_paths(frame_paths)
        if len(detected_batches) != len(frame_paths):
            raise ValueError("remote face detection batches do not match frame count")
        face_path_batches = self.face_detector.crop_remote_paths(
            frame_paths,
            detected_batches,
        )
        if len(face_path_batches) != len(frame_paths):
            raise ValueError("remote face crop batches do not match frame count")

        samples: list[TemporalSample] = []
        face_paths: list[str] = []
        face_records: list[tuple[str, str, FaceCrop, str]] = []
        for pts, frame_path, detected_faces, detected_face_paths in zip(
            ordered_pts,
            frame_paths,
            detected_batches,
            face_path_batches,
            strict=True,
        ):
            if len(detected_faces) != len(detected_face_paths):
                raise ValueError("remote face crops do not match detections")
            shot = next(
                (
                    candidate
                    for candidate in shots
                    if candidate.start_pts <= pts < candidate.end_pts
                ),
                None,
            )
            sample_id = f"{source.source_id}:sample:{pts}"
            samples.append(
                TemporalSample(
                    sample_id=sample_id,
                    source_id=source.source_id,
                    pts=pts,
                    time_base=source.time_base,
                    shot_id=shot.shot_id if shot else None,
                    proxy_path=Path(frame_path),
                    face_present=bool(detected_faces),
                )
            )
            for face_index, (crop, crop_path) in enumerate(
                zip(detected_faces, detected_face_paths, strict=True)
            ):
                face_id = f"{sample_id}:face:{face_index}"
                face_paths.append(crop_path)
                face_records.append((face_id, sample_id, crop, crop_path))

        frame_embeddings = self.embedder.encode_remote_paths(frame_paths)
        if frame_embeddings.shape[0] != len(samples):
            raise ValueError("frame embedding rows do not match sample metadata")
        frame_start = self.index._append_matrix(
            frame_embedding_path,
            frame_embeddings,
        )

        if face_paths:
            face_embeddings = self.embedder.encode_remote_paths(face_paths)
            if face_embeddings.shape[0] != len(face_records):
                raise ValueError("face embedding rows do not match face metadata")
            face_start = self.index._append_matrix(
                face_embedding_path,
                face_embeddings,
            )
        else:
            face_start = 0

        with self.index._connect() as connection:
            for offset, sample in enumerate(samples):
                connection.execute(
                    """
                    INSERT INTO samples(
                        sample_id, source_id, pts, frame_path,
                        frame_embedding_row, payload_json
                    ) VALUES (?, ?, ?, ?, ?, ?)
                    """,
                    (
                        sample.sample_id,
                        source.source_id,
                        sample.pts,
                        frame_paths[offset],
                        frame_start + offset,
                        sample.model_dump_json(),
                    ),
                )
            for offset, (face_id, sample_id, crop, crop_path) in enumerate(face_records):
                connection.execute(
                    """
                    INSERT INTO faces(
                        face_id, source_id, sample_id, crop_path,
                        x, y, width, height, score, face_embedding_row
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """,
                    (
                        face_id,
                        source.source_id,
                        sample_id,
                        crop_path,
                        crop.x,
                        crop.y,
                        crop.width,
                        crop.height,
                        crop.score,
                        face_start + offset,
                    ),
                )

    def resample_range(
        self,
        source_id: str,
        *,
        start_seconds: float,
        end_seconds: float,
        interval_seconds: float,
    ) -> int:
        source = self.index.get_source(source_id)
        if source is None:
            raise KeyError(f"unknown source: {source_id}")
        shots = self.index.get_shots(source_id)
        before = self.index.sample_count(source_id)
        targets = dense_targets(DenseRange(start_seconds, end_seconds, interval_seconds))
        self._add_targets(source, shots, targets)
        return self.index.sample_count(source_id) - before

    def _add_targets(
        self,
        source: SourceAsset,
        shots: list[Shot],
        targets: list[float],
    ) -> None:
        source_cache = self.cache_dir / source.content_hash
        frame_dir = source_cache / "frames"
        face_dir = source_cache / "faces"
        frame_embedding_path = source_cache / "frame_embeddings.npy"
        face_embedding_path = source_cache / "face_embeddings.npy"

        with self.index._connect() as connection:
            existing_pts = {
                int(row["pts"])
                for row in connection.execute(
                    "SELECT pts FROM samples WHERE source_id = ?",
                    (source.source_id,),
                )
            }

        pts_values: list[int] = []
        for target in targets:
            pts = nearest_frame_pts(source.path, target)
            if pts not in existing_pts and pts not in pts_values:
                pts_values.append(pts)
        if not pts_values:
            return

        ordered_pts = sorted(pts_values)
        frame_paths = [
            extract_frame_at_pts(source.path, pts, frame_dir / f"{pts}.jpg") for pts in ordered_pts
        ]
        detected_batches = self.face_detector.detect_many(frame_paths)
        if len(detected_batches) != len(frame_paths):
            raise ValueError("face detection batches do not match frame count")

        samples: list[TemporalSample] = []
        face_paths: list[Path] = []
        face_records: list[tuple[str, str, FaceCrop, Path]] = []

        for pts, frame_path, detected_faces in zip(
            ordered_pts,
            frame_paths,
            detected_batches,
            strict=True,
        ):
            shot = next(
                (
                    candidate
                    for candidate in shots
                    if candidate.start_pts <= pts < candidate.end_pts
                ),
                None,
            )
            sample_id = f"{source.source_id}:sample:{pts}"
            samples.append(
                TemporalSample(
                    sample_id=sample_id,
                    source_id=source.source_id,
                    pts=pts,
                    time_base=source.time_base,
                    shot_id=shot.shot_id if shot else None,
                    proxy_path=frame_path,
                    face_present=bool(detected_faces),
                )
            )
            for face_index, crop in enumerate(detected_faces):
                face_id = f"{sample_id}:face:{face_index}"
                crop_path = write_face_crop(
                    frame_path,
                    crop,
                    face_dir / f"{pts}-{face_index}.jpg",
                )
                face_paths.append(crop_path)
                face_records.append((face_id, sample_id, crop, crop_path))

        frame_embeddings = self.embedder.encode_paths(frame_paths)
        if frame_embeddings.shape[0] != len(samples):
            raise ValueError("frame embedding rows do not match sample metadata")
        frame_start = self.index._append_matrix(
            frame_embedding_path,
            frame_embeddings,
        )

        if face_paths:
            face_embeddings = self.embedder.encode_paths(face_paths)
            if face_embeddings.shape[0] != len(face_records):
                raise ValueError("face embedding rows do not match face metadata")
            face_start = self.index._append_matrix(
                face_embedding_path,
                face_embeddings,
            )
        else:
            face_start = 0

        with self.index._connect() as connection:
            for offset, sample in enumerate(samples):
                connection.execute(
                    """
                    INSERT INTO samples(
                        sample_id, source_id, pts, frame_path,
                        frame_embedding_row, payload_json
                    ) VALUES (?, ?, ?, ?, ?, ?)
                    """,
                    (
                        sample.sample_id,
                        source.source_id,
                        sample.pts,
                        str(frame_paths[offset]),
                        frame_start + offset,
                        sample.model_dump_json(),
                    ),
                )
            for offset, (face_id, sample_id, crop, crop_path) in enumerate(face_records):
                connection.execute(
                    """
                    INSERT INTO faces(
                        face_id, source_id, sample_id, crop_path,
                        x, y, width, height, score, face_embedding_row
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """,
                    (
                        face_id,
                        source.source_id,
                        sample_id,
                        str(crop_path),
                        crop.x,
                        crop.y,
                        crop.width,
                        crop.height,
                        crop.score,
                        face_start + offset,
                    ),
                )


def _unload_component(component: object) -> None:
    unload = getattr(component, "unload", None)
    if callable(unload) and getattr(component, "_bootstrapped", False):
        unload()


def _remote_source_asset(
    manifest: SourceManifestEntry,
    inspected: InspectedSource,
) -> SourceAsset:
    if manifest.source_id != inspected.source_id:
        raise ValueError("manifest and inspected source_id values must match")
    cache_identity = (
        f"{manifest.source_id}\0{manifest.byte_size}\0{manifest.mtime_ns}".encode()
    )
    # Compatibility field for the existing compact index schema. This is a
    # manifest-derived cache key, never a digest that reads the media payload.
    cache_key = hashlib.sha256(cache_identity).hexdigest()
    return SourceAsset(
        source_id=manifest.source_id,
        path=manifest.absolute_path,
        content_hash=cache_key,
        time_base=inspected.time_base,
        start_pts=inspected.start_pts,
        duration_pts=inspected.duration_pts,
        video_codec=inspected.video_codec,
        audio_codec=inspected.audio_codec,
        has_audio=inspected.has_audio,
        rotation_degrees=inspected.rotation_degrees,
    )
