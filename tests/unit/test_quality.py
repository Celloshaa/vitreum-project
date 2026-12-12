from __future__ import annotations

import json
import zipfile
from pathlib import Path
from types import SimpleNamespace

from goose_video_studio.remote.colab import RESULT_PREFIX
from goose_video_studio.retrieval.quality import (
    DOVER_MODEL_FILENAME,
    DOVER_MODEL_REPO,
    DOVER_SOURCE_COMMIT,
    DOVERRanker,
    _ranking_source,
)


class FakeController:
    def __init__(self):
        self.installs = []
        self.members = []
        self.sources = []

    def install(self, packages):
        self.installs.append(tuple(packages))

    def upload(self, local_path, remote_path):
        assert remote_path == "/content/gvs-dover-candidates.zip"
        with zipfile.ZipFile(local_path) as z:
            self.members = z.namelist()

    def exec(self, source):
        self.sources.append(source)
        payload = {
            "scores": [
                {"candidate_id": "c-1", "technical": 0.1, "aesthetic": 0.2, "fused": 0.7},
                {"candidate_id": "c-2", "technical": 0.3, "aesthetic": 0.4, "fused": 0.8},
            ]
        }
        return SimpleNamespace(stdout=RESULT_PREFIX + json.dumps(payload) + "\n")


def test_full_dover_is_pinned_remote_and_candidate_only(tmp_path: Path) -> None:
    source = _ranking_source(
        "/content/candidates.zip", [{"candidate_id": "c-1", "name": "000000.mp4"}]
    )
    compile(source, "<dover-remote>", "exec")
    assert (
        DOVER_SOURCE_COMMIT in source
        and DOVER_MODEL_REPO in source
        and DOVER_MODEL_FILENAME in source
    )
    assert "from dover.models import DOVER" in source and "DOVER-Mobile" not in source
    clips = {}
    for cid in ("c-1", "c-2"):
        p = tmp_path / f"{cid}.mp4"
        p.write_bytes(cid.encode())
        clips[cid] = p
    controller = FakeController()
    scores = DOVERRanker(controller).score(clips)
    assert scores["c-2"].fused > scores["c-1"].fused
    assert controller.members == ["000000.mp4", "000001.mp4"]
