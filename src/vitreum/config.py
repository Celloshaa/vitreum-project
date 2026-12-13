"""Frozen execution profile for Goose Video Studio."""

from __future__ import annotations

import os
from pathlib import Path

PYTHON_VERSION = "3.11"

REMOTE_PROVIDER = "colab"
VIDEO_GPU_SESSION = "video-studio-gpu"
SEMANTIC_MODEL = "Qwen/Qwen3.5-9B"
SEMANTIC_PRECISION = "8bit"
TEMPORAL_MODEL = "MCG-NJU/TimeLens2-4B"
# One compatible HF/Transformers runtime prevents persistent-kernel module/disk skew
# when later specialist installs share the same Colab VM.
HF_HUB_PACKAGE = "huggingface-hub>=1.5.0,<2.0"
TRANSFORMERS_PACKAGE = "transformers==5.16.1"
WHISPERX_PACKAGE = "whisperx==3.8.7rc1"

CACHE_DIR = Path(
    os.environ.get(
        "GOOSE_VIDEO_STUDIO_CACHE_DIR",
        str(Path.home() / ".cache" / "goose-video-studio"),
    )
)
DATA_DIR = Path(
    os.environ.get(
        "GOOSE_VIDEO_STUDIO_DATA_DIR",
        str(Path.home() / ".local" / "share" / "goose-video-studio"),
    )
)
