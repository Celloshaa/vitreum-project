"""Remote full-DOVER quality scoring for semantically valid candidate clips."""

from __future__ import annotations

import json
import tempfile
import zipfile
from collections.abc import Mapping, Sequence
from dataclasses import dataclass
from pathlib import Path

from goose_video_studio import config
from goose_video_studio.errors import ModelOutputInvalid
from goose_video_studio.remote.colab import (
    RESULT_PREFIX,
    ColabController,
    parse_result,
    unload_state_source,
)

DOVER_REPOSITORY = "https://github.com/VQAssessment/DOVER.git"
DOVER_SOURCE_COMMIT = "f1ddc96215bc7fbcf8f315c65d47905f339c3419"
DOVER_MODEL_REPO = "teowu/DOVER"
DOVER_MODEL_FILENAME = "DOVER.pth"
_DOVER_STATE = "_gvs_dover_state"


@dataclass(frozen=True)
class QualityScore:
    candidate_id: str
    technical: float
    aesthetic: float
    fused: float


class DOVERRanker:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(
            (
                config.HF_HUB_PACKAGE,
                "decord",
                "opencv-python-headless",
                "scikit-video",
                "timm",
                "einops",
                "pyyaml",
                "scipy",
                "torchvision",
                "tqdm",
            )
        )
        self._bootstrapped = True

    def score(self, clips: Mapping[str, Path]) -> dict[str, QualityScore]:
        if not clips:
            return {}
        self.bootstrap()
        ordered = list(clips.items())
        with tempfile.TemporaryDirectory(prefix="gvs-dover-") as temp_dir:
            archive = Path(temp_dir) / "candidates.zip"
            manifest: list[dict[str, str]] = []
            with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_STORED) as bundle:
                for index, (candidate_id, path) in enumerate(ordered):
                    name = f"{index:06d}{path.suffix.lower() or '.mp4'}"
                    bundle.write(path, arcname=name)
                    manifest.append({"candidate_id": candidate_id, "name": name})
            remote_archive = "/content/gvs-dover-candidates.zip"
            self.controller.upload(archive, remote_archive)
            envelope = parse_result(
                self.controller.exec(_ranking_source(remote_archive, manifest)).stdout
            )

        raw_scores = envelope.get("scores")
        if not isinstance(raw_scores, list):
            raise ModelOutputInvalid("DOVER returned no score list")
        scores: dict[str, QualityScore] = {}
        for item in raw_scores:
            if not isinstance(item, dict):
                raise ModelOutputInvalid("DOVER score entry is not an object")
            try:
                score = QualityScore(
                    candidate_id=str(item["candidate_id"]),
                    technical=float(item["technical"]),
                    aesthetic=float(item["aesthetic"]),
                    fused=float(item["fused"]),
                )
            except (KeyError, TypeError, ValueError) as exc:
                raise ModelOutputInvalid("DOVER score entry is invalid") from exc
            if score.candidate_id in scores:
                raise ModelOutputInvalid("DOVER returned duplicate candidate scores")
            scores[score.candidate_id] = score
        if set(scores) != set(clips):
            raise ModelOutputInvalid("DOVER score ids do not match candidate ids")
        return scores

    def unload(self) -> None:
        parse_result(
            self.controller.exec(
                unload_state_source(
                    _DOVER_STATE,
                    ("state", "evaluator", "views", "results", "score"),
                )
            ).stdout
        )


def _ranking_source(remote_archive: str, manifest: Sequence[dict[str, str]]) -> str:
    template = r"""import json
import math
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

import numpy as np
import torch
import yaml
from huggingface_hub import hf_hub_download, model_info

STATE_KEY = __STATE_KEY__
SOURCE_REPOSITORY = __SOURCE_REPOSITORY__
SOURCE_COMMIT = __SOURCE_COMMIT__
MODEL_REPO = __MODEL_REPO__
MODEL_FILENAME = __MODEL_FILENAME__
ARCHIVE = Path(__ARCHIVE__)
MANIFEST = __MANIFEST__
REPO_DIR = Path("/content/gvs-dover-source")
EXTRACT_DIR = Path("/content/gvs-dover-candidates")

if not (REPO_DIR / ".git").is_dir():
    if REPO_DIR.exists():
        shutil.rmtree(REPO_DIR)
    subprocess.check_call(["git", "clone", "--filter=blob:none", SOURCE_REPOSITORY, str(REPO_DIR)])
subprocess.check_call([
    "git",
    "-C",
    str(REPO_DIR),
    "fetch",
    "--depth",
    "1",
    "origin",
    SOURCE_COMMIT,
])
subprocess.check_call(["git", "-C", str(REPO_DIR), "checkout", "--detach", SOURCE_COMMIT])
if str(REPO_DIR) not in sys.path:
    sys.path.insert(0, str(REPO_DIR))

from dover.datasets import UnifiedFrameSampler, spatial_temporal_view_decomposition
from dover.models import DOVER

mean = torch.FloatTensor([123.675, 116.28, 103.53])
std = torch.FloatTensor([58.395, 57.12, 57.375])

if STATE_KEY not in globals():
    opt = yaml.safe_load((REPO_DIR / "dover.yml").read_text())
    evaluator = DOVER(**opt["model"]["args"]).to("cuda")
    model_revision = model_info(MODEL_REPO).sha
    weights = hf_hub_download(
        repo_id=MODEL_REPO,
        filename=MODEL_FILENAME,
        revision=model_revision,
    )
    evaluator.load_state_dict(torch.load(weights, map_location="cuda"))
    evaluator.eval()
    dopt = opt["data"]["val-l1080p"]["args"]
    temporal_samplers = {}
    for sample_type, sample_opt in dopt["sample_types"].items():
        if "t_frag" not in sample_opt:
            temporal_samplers[sample_type] = UnifiedFrameSampler(
                sample_opt["clip_len"],
                sample_opt["num_clips"],
                sample_opt["frame_interval"],
            )
        else:
            temporal_samplers[sample_type] = UnifiedFrameSampler(
                sample_opt["clip_len"] // sample_opt["t_frag"],
                sample_opt["t_frag"],
                sample_opt["frame_interval"],
                sample_opt["num_clips"],
            )
    globals()[STATE_KEY] = {
        "evaluator": evaluator,
        "sample_types": dopt["sample_types"],
        "temporal_samplers": temporal_samplers,
        "model_revision": model_revision,
    }

state = globals()[STATE_KEY]
evaluator = state["evaluator"]
if EXTRACT_DIR.exists():
    shutil.rmtree(EXTRACT_DIR)
EXTRACT_DIR.mkdir(parents=True)
with zipfile.ZipFile(ARCHIVE) as bundle:
    bundle.extractall(EXTRACT_DIR)

if torch.cuda.is_available():
    torch.cuda.reset_peak_memory_stats()
score_rows = []
for item in MANIFEST:
    path = str(EXTRACT_DIR / item["name"])
    views, _ = spatial_temporal_view_decomposition(
        path,
        state["sample_types"],
        state["temporal_samplers"],
    )
    for key, value in views.items():
        num_clips = state["sample_types"][key].get("num_clips", 1)
        views[key] = (
            ((value.permute(1, 2, 3, 0) - mean) / std)
            .permute(3, 0, 1, 2)
            .reshape(value.shape[0], num_clips, -1, *value.shape[2:])
            .transpose(0, 1)
            .to("cuda")
        )
    results = [result.mean().item() for result in evaluator(views)]
    technical, aesthetic = float(results[0]), float(results[1])
    fused_logit = (
        (technical - 0.1107) / 0.07355 * 0.6104
        + (aesthetic + 0.08285) / 0.03774 * 0.3896
    )
    fused = 1.0 / (1.0 + math.exp(-fused_logit))
    score_rows.append({
        "candidate_id": item["candidate_id"],
        "technical": technical,
        "aesthetic": aesthetic,
        "fused": fused,
    })
    del views, results
    if torch.cuda.is_available():
        torch.cuda.empty_cache()

print(__RESULT_PREFIX__ + json.dumps({
    "scores": score_rows,
    "source_commit": SOURCE_COMMIT,
    "model_revision": state["model_revision"],
    "peak_vram_bytes": int(torch.cuda.max_memory_allocated()) if torch.cuda.is_available() else 0,
}))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_DOVER_STATE))
        .replace("__SOURCE_REPOSITORY__", json.dumps(DOVER_REPOSITORY))
        .replace("__SOURCE_COMMIT__", json.dumps(DOVER_SOURCE_COMMIT))
        .replace("__MODEL_REPO__", json.dumps(DOVER_MODEL_REPO))
        .replace("__MODEL_FILENAME__", json.dumps(DOVER_MODEL_FILENAME))
        .replace("__ARCHIVE__", json.dumps(remote_archive))
        .replace("__MANIFEST__", json.dumps(list(manifest)))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )
