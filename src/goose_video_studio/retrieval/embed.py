"""Remote SigLIP2 embeddings through the Video Studio Colab runtime."""

from __future__ import annotations

import json
import tempfile
import zipfile
from collections.abc import Sequence
from pathlib import Path

import numpy as np

from goose_video_studio import config
from goose_video_studio.errors import ModelOutputInvalid
from goose_video_studio.remote.colab import (
    RESULT_PREFIX,
    ColabController,
    parse_result,
    unload_state_source,
)

SIGLIP_REPO = "timm/ViT-SO400M-16-SigLIP2-384"
SIGLIP_REVISION = "fec784dabb3081a5f101fc74eefaf9d1ed08237b"
_SIGLIP_STATE = "_gvs_siglip_state"


class SigLIP2Embedder:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(
            (
                config.HF_HUB_PACKAGE,
                "open-clip-torch>=2.31.0",
                "timm>=1.0.15",
                "pillow",
            )
        )
        self._bootstrapped = True

    def encode_paths(self, paths: Sequence[Path]) -> np.ndarray:
        if not paths:
            return np.empty((0, 0), dtype=np.float32)
        self.bootstrap()

        with tempfile.TemporaryDirectory(prefix="gvs-siglip-") as temp_dir:
            temp = Path(temp_dir)
            archive = temp / "images.zip"
            manifest: list[str] = []
            with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_STORED) as bundle:
                for index, image_path in enumerate(paths):
                    suffix = image_path.suffix.lower() or ".jpg"
                    name = f"{index:06d}{suffix}"
                    bundle.write(image_path, arcname=name)
                    manifest.append(name)

            remote_archive = "/content/gvs-siglip-images.zip"
            remote_output = "/content/gvs-siglip-embeddings.npy"
            local_output = temp / "embeddings.npy"
            self.controller.upload(archive, remote_archive)
            envelope = parse_result(
                self.controller.exec(
                    _embedding_source(remote_archive, remote_output, manifest)
                ).stdout
            )
            self.controller.download(remote_output, local_output)
            matrix = np.load(local_output, allow_pickle=False)

        rows = envelope.get("rows")
        dimension = envelope.get("dimension")
        if (
            not isinstance(rows, int)
            or not isinstance(dimension, int)
            or matrix.ndim != 2
            or matrix.shape != (rows, dimension)
            or rows != len(paths)
        ):
            raise ModelOutputInvalid("SigLIP2 remote embedding metadata does not match matrix")
        return matrix.astype(np.float32, copy=False)

    def encode_remote_paths(self, paths: Sequence[str]) -> np.ndarray:
        """Encode Colab-resident images without downloading/re-uploading media."""
        if not paths:
            return np.empty((0, 0), dtype=np.float32)
        if any(not path for path in paths):
            raise ValueError("remote image paths must not be empty")
        self.bootstrap()

        with tempfile.TemporaryDirectory(prefix="gvs-siglip-remote-") as temp_dir:
            local_output = Path(temp_dir) / "embeddings.npy"
            remote_output = "/content/gvs-siglip-remote-embeddings.npy"
            envelope = parse_result(
                self.controller.exec(
                    _remote_path_embedding_source(remote_output, paths)
                ).stdout
            )
            self.controller.download(remote_output, local_output)
            matrix = np.load(local_output, allow_pickle=False)

        rows = envelope.get("rows")
        dimension = envelope.get("dimension")
        if (
            not isinstance(rows, int)
            or not isinstance(dimension, int)
            or matrix.ndim != 2
            or matrix.shape != (rows, dimension)
            or rows != len(paths)
        ):
            raise ModelOutputInvalid("SigLIP2 remote-path metadata does not match matrix")
        return matrix.astype(np.float32, copy=False)

    def encode_texts(self, texts: Sequence[str]) -> np.ndarray:
        if not texts:
            return np.empty((0, 0), dtype=np.float32)
        if any(not text.strip() for text in texts):
            raise ValueError("text embeddings require non-empty text")
        self.bootstrap()

        with tempfile.TemporaryDirectory(prefix="gvs-siglip-text-") as temp_dir:
            local_output = Path(temp_dir) / "embeddings.npy"
            remote_output = "/content/gvs-siglip-text-embeddings.npy"
            envelope = parse_result(
                self.controller.exec(_text_embedding_source(remote_output, texts)).stdout
            )
            self.controller.download(remote_output, local_output)
            matrix = np.load(local_output, allow_pickle=False)

        rows = envelope.get("rows")
        dimension = envelope.get("dimension")
        if (
            not isinstance(rows, int)
            or not isinstance(dimension, int)
            or matrix.ndim != 2
            or matrix.shape != (rows, dimension)
            or rows != len(texts)
        ):
            raise ModelOutputInvalid("SigLIP2 text embedding metadata does not match matrix")
        return matrix.astype(np.float32, copy=False)

    def unload(self) -> None:
        source = unload_state_source(
            _SIGLIP_STATE,
            (
                "state",
                "model",
                "preprocess",
                "tokenizer",
                "tokens",
                "outputs",
                "batch",
                "embedding",
                "matrix",
            ),
        )
        parse_result(self.controller.exec(source).stdout)


def _embedding_source(
    remote_archive: str,
    remote_output: str,
    manifest: Sequence[str],
) -> str:
    template = """\
import json
import shutil
import zipfile
from pathlib import Path

import numpy as np
import open_clip
import torch
from huggingface_hub import snapshot_download
from PIL import Image

STATE_KEY = __STATE_KEY__
MODEL_REPO = __MODEL_REPO__
MODEL_REVISION = __MODEL_REVISION__
ARCHIVE = Path(__ARCHIVE__)
OUTPUT = Path(__OUTPUT__)
MANIFEST = __MANIFEST__
EXTRACT_DIR = Path("/content/gvs-siglip-images")

if STATE_KEY not in globals():
    snapshot = snapshot_download(
        repo_id=MODEL_REPO,
        revision=MODEL_REVISION,
        allow_patterns=("open_clip_config.json", "open_clip_model.safetensors"),
    )
    model, _, preprocess = open_clip.create_model_and_transforms(
        f"local-dir:{snapshot}",
        device="cuda",
    )
    model.eval()
    globals()[STATE_KEY] = {
        "model": model,
        "preprocess": preprocess,
    }
state = globals()[STATE_KEY]
model = state["model"]
preprocess = state["preprocess"]

if EXTRACT_DIR.exists():
    shutil.rmtree(EXTRACT_DIR)
EXTRACT_DIR.mkdir(parents=True)
with zipfile.ZipFile(ARCHIVE) as bundle:
    bundle.extractall(EXTRACT_DIR)

outputs = []
offset = 0
batch_size = 1
while offset < len(MANIFEST):
    current = min(batch_size, len(MANIFEST) - offset)
    try:
        batch = torch.stack([
            preprocess(Image.open(EXTRACT_DIR / name).convert("RGB"))
            for name in MANIFEST[offset:offset + current]
        ]).to("cuda")
        with torch.inference_mode():
            embedding = model.encode_image(batch, normalize=True)
        outputs.append(embedding.float().cpu().numpy())
        offset += current
        if offset < len(MANIFEST):
            batch_size = min(batch_size * 2, len(MANIFEST) - offset)
    except torch.cuda.OutOfMemoryError:
        if current == 1:
            raise
        torch.cuda.empty_cache()
        batch_size = max(1, current // 2)

matrix = np.concatenate(outputs, axis=0).astype(np.float32, copy=False)
np.save(OUTPUT, matrix, allow_pickle=False)
print(__RESULT_PREFIX__ + json.dumps({
    "rows": int(matrix.shape[0]),
    "dimension": int(matrix.shape[1]),
}))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_SIGLIP_STATE))
        .replace("__MODEL_REPO__", json.dumps(SIGLIP_REPO))
        .replace("__MODEL_REVISION__", json.dumps(SIGLIP_REVISION))
        .replace("__ARCHIVE__", json.dumps(remote_archive))
        .replace("__OUTPUT__", json.dumps(remote_output))
        .replace("__MANIFEST__", json.dumps(list(manifest)))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )


def _text_embedding_source(remote_output: str, texts: Sequence[str]) -> str:
    template = """\
import json
from pathlib import Path

import numpy as np
import open_clip
import torch
from huggingface_hub import snapshot_download

STATE_KEY = __STATE_KEY__
MODEL_REPO = __MODEL_REPO__
MODEL_REVISION = __MODEL_REVISION__
OUTPUT = Path(__OUTPUT__)
TEXTS = __TEXTS__

if STATE_KEY not in globals():
    snapshot = snapshot_download(
        repo_id=MODEL_REPO,
        revision=MODEL_REVISION,
        allow_patterns=("open_clip_config.json", "open_clip_model.safetensors"),
    )
    model, _, preprocess = open_clip.create_model_and_transforms(
        f"local-dir:{snapshot}",
        device="cuda",
    )
    tokenizer = open_clip.get_tokenizer(f"local-dir:{snapshot}")
    model.eval()
    globals()[STATE_KEY] = {
        "model": model,
        "preprocess": preprocess,
        "tokenizer": tokenizer,
    }
state = globals()[STATE_KEY]
model = state["model"]
tokenizer = state["tokenizer"]
tokens = tokenizer(TEXTS).to("cuda")
with torch.inference_mode():
    embedding = model.encode_text(tokens, normalize=True)
matrix = embedding.float().cpu().numpy().astype(np.float32, copy=False)
np.save(OUTPUT, matrix, allow_pickle=False)
print(__RESULT_PREFIX__ + json.dumps({
    "rows": int(matrix.shape[0]),
    "dimension": int(matrix.shape[1]),
}))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_SIGLIP_STATE))
        .replace("__MODEL_REPO__", json.dumps(SIGLIP_REPO))
        .replace("__MODEL_REVISION__", json.dumps(SIGLIP_REVISION))
        .replace("__OUTPUT__", json.dumps(remote_output))
        .replace("__TEXTS__", json.dumps(list(texts)))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )


def _remote_path_embedding_source(remote_output: str, paths: Sequence[str]) -> str:
    template = """\
import json
from pathlib import Path

import numpy as np
import open_clip
import torch
from huggingface_hub import snapshot_download
from PIL import Image

STATE_KEY = __STATE_KEY__
MODEL_REPO = __MODEL_REPO__
MODEL_REVISION = __MODEL_REVISION__
OUTPUT = Path(__OUTPUT__)
PATHS = __PATHS__

if STATE_KEY not in globals():
    snapshot = snapshot_download(
        repo_id=MODEL_REPO,
        revision=MODEL_REVISION,
        allow_patterns=(
            "open_clip_config.json",
            "open_clip_model.safetensors",
            "tokenizer.json",
            "tokenizer_config.json",
            "special_tokens_map.json",
        ),
    )
    model, _, preprocess = open_clip.create_model_and_transforms(
        f"local-dir:{snapshot}",
        device="cuda",
    )
    tokenizer = open_clip.get_tokenizer(f"local-dir:{snapshot}")
    model.eval()
    globals()[STATE_KEY] = {
        "model": model,
        "preprocess": preprocess,
        "tokenizer": tokenizer,
    }
state = globals()[STATE_KEY]
model = state["model"]
preprocess = state["preprocess"]

outputs = []
offset = 0
batch_size = 1
while offset < len(PATHS):
    current = min(batch_size, len(PATHS) - offset)
    try:
        batch = torch.stack([
            preprocess(Image.open(path).convert("RGB"))
            for path in PATHS[offset:offset + current]
        ]).to("cuda")
        with torch.inference_mode():
            embedding = model.encode_image(batch, normalize=True)
        outputs.append(embedding.float().cpu().numpy())
        offset += current
        if offset < len(PATHS):
            batch_size = min(batch_size * 2, len(PATHS) - offset)
    except torch.cuda.OutOfMemoryError:
        if current == 1:
            raise
        torch.cuda.empty_cache()
        batch_size = max(1, current // 2)

matrix = np.concatenate(outputs, axis=0).astype(np.float32, copy=False)
np.save(OUTPUT, matrix, allow_pickle=False)
print(__RESULT_PREFIX__ + json.dumps({
    "rows": int(matrix.shape[0]),
    "dimension": int(matrix.shape[1]),
}))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_SIGLIP_STATE))
        .replace("__MODEL_REPO__", json.dumps(SIGLIP_REPO))
        .replace("__MODEL_REVISION__", json.dumps(SIGLIP_REVISION))
        .replace("__OUTPUT__", json.dumps(remote_output))
        .replace("__PATHS__", json.dumps(list(paths)))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )
