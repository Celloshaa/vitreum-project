"""Small persistent job boundary for the unified Director-facing Reel workflow."""

from __future__ import annotations

import hashlib
import json
import os
from datetime import UTC, datetime
from pathlib import Path
from uuid import uuid4

from goose_video_studio import config
from goose_video_studio.contracts import EditorialIntent, ReelJob, SemanticDAG, SourceManifestEntry
from goose_video_studio.errors import InvalidMedia
from goose_video_studio.planning.dag import initial_evidence_dag


class ReelJobStore:
    """Persist compact Reel job state; media bytes never enter this store."""

    def __init__(self, root: Path | None = None) -> None:
        self.root = (root or config.DATA_DIR / "jobs").expanduser()
        self.root.mkdir(parents=True, exist_ok=True)

    def create(self, folder: str | Path, brief: str, intent: EditorialIntent) -> ReelJob:
        source_folder = Path(folder).expanduser().resolve(strict=True)
        if not source_folder.is_dir():
            raise InvalidMedia(f"source folder is not a directory: {source_folder}")
        if not brief.strip():
            raise ValueError("brief must not be empty")

        sources = tuple(_manifest_folder(source_folder))
        if not sources:
            raise InvalidMedia(f"source folder contains no regular source files: {source_folder}")

        now = datetime.now(UTC)
        job = ReelJob(
            job_id=f"reel-{uuid4().hex}",
            source_folder=source_folder,
            brief=brief.strip(),
            intent=intent,
            sources=sources,
            dag=initial_evidence_dag(source.source_id for source in sources),
            created_at=now,
            updated_at=now,
        )
        self.save(job)
        return job

    def get(self, job_id: str) -> ReelJob:
        path = self._path(job_id)
        if not path.is_file():
            raise KeyError(f"unknown Reel job: {job_id}")
        return ReelJob.model_validate_json(path.read_text(encoding="utf-8"))

    def plan(self, job_id: str, dag: SemanticDAG) -> ReelJob:
        current = self.get(job_id)
        _validate_baseline(current, dag)
        planned = current.model_copy(
            update={
                "dag": dag,
                "status": "planned",
                "updated_at": datetime.now(UTC),
                "last_error": None,
            }
        )
        self.save(planned)
        return planned

    def save(self, job: ReelJob) -> None:
        path = self._path(job.job_id)
        temporary = path.with_suffix(".json.tmp")
        temporary.write_text(job.model_dump_json(indent=2), encoding="utf-8")
        os.replace(temporary, path)

    def _path(self, job_id: str) -> Path:
        if not job_id or any(character not in "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_" for character in job_id):
            raise ValueError("invalid job_id")
        return self.root / f"{job_id}.json"


def _manifest_folder(folder: Path) -> list[SourceManifestEntry]:
    entries: list[SourceManifestEntry] = []
    for path in sorted(folder.iterdir(), key=lambda item: item.name.casefold()):
        if path.name.startswith(".") or not path.is_file():
            continue
        stat = path.stat()
        if stat.st_size <= 0:
            continue
        identity = f"{path.resolve()}\0{stat.st_size}\0{stat.st_mtime_ns}".encode()
        source_id = f"source-{hashlib.sha256(identity).hexdigest()[:24]}"
        entries.append(
            SourceManifestEntry(
                source_id=source_id,
                absolute_path=path.resolve(),
                byte_size=stat.st_size,
                mtime_ns=stat.st_mtime_ns,
            )
        )
    return entries


def _validate_baseline(current: ReelJob, proposed: SemanticDAG) -> None:
    expected = initial_evidence_dag(source.source_id for source in current.sources)
    expected_by_id = {node.node_id: node for node in expected.nodes}
    proposed_by_id = {node.node_id: node for node in proposed.nodes}
    for node_id, node in expected_by_id.items():
        if proposed_by_id.get(node_id) != node:
            raise ValueError(f"plan must preserve baseline node unchanged: {node_id}")
