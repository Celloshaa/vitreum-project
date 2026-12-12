"""Qwen3.5-9B runner on the persistent Video Studio Colab session."""

from __future__ import annotations

import json
import re
from pathlib import Path
from typing import Any

from goose_video_studio import config
from goose_video_studio.errors import FrozenModelIncompatible, ModelOutputInvalid
from goose_video_studio.remote.colab import (
    RESULT_PREFIX,
    ColabController,
    parse_result,
    unload_state_source,
)

_QWEN_STATE = "_gvs_qwen_state"


class QwenRunner:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(
            (
                "accelerate",
                "bitsandbytes>=0.46.1",
                config.HF_HUB_PACKAGE,
                "qwen-vl-utils[decord]>=0.0.14",
                config.TRANSFORMERS_PACKAGE,
            )
        )
        self._bootstrapped = True

    def infer_text(
        self,
        video_path: str | Path,
        prompt: str,
    ) -> tuple[str, dict[str, Any]]:
        self.bootstrap()
        local_video = Path(video_path)
        remote_video = f"/content/gvs-qwen-input{local_video.suffix or '.mp4'}"
        self.controller.upload(local_video, remote_video)
        try:
            envelope = parse_result(
                self.controller.exec(_inference_source(remote_video, prompt)).stdout
            )
        except ModelOutputInvalid:
            raise
        except Exception as exc:
            raise FrozenModelIncompatible("Qwen3.5-9B remote inference failed") from exc

        raw = envelope.get("text")
        if not isinstance(raw, str):
            raise ModelOutputInvalid("Qwen remote response did not contain text")
        return raw, {
            "model_revision": envelope.get("model_revision"),
            "peak_vram_bytes": envelope.get("peak_vram_bytes"),
        }

    def infer_json(
        self,
        video_path: str | Path,
        prompt: str,
    ) -> tuple[dict[str, Any], dict[str, Any]]:
        raw, metadata = self.infer_text(video_path, prompt)
        return _parse_json_object(raw), metadata

    def unload(self) -> None:
        source = unload_state_source(
            _QWEN_STATE,
            (
                "state",
                "model",
                "processor",
                "messages",
                "text",
                "images",
                "videos",
                "video_kwargs",
                "video_metadatas",
                "inputs",
                "outputs",
                "result",
            ),
        )
        parse_result(self.controller.exec(source).stdout)


def _parse_json_object(text: str) -> dict[str, Any]:
    stripped = text.strip()
    fenced = re.fullmatch(
        r"```(?:json)?\s*(.*?)\s*```",
        stripped,
        flags=re.DOTALL | re.IGNORECASE,
    )
    if fenced:
        stripped = fenced.group(1).strip()
    try:
        value = json.loads(stripped)
    except json.JSONDecodeError as exc:
        raise ModelOutputInvalid("Qwen response is not valid JSON") from exc
    if not isinstance(value, dict):
        raise ModelOutputInvalid("Qwen response must be a JSON object")
    return value


def _inference_source(remote_video: str, prompt: str) -> str:
    template = """\
import json
import torch
from pathlib import Path
from huggingface_hub import model_info
from qwen_vl_utils import process_vision_info
from transformers import AutoModelForMultimodalLM, AutoProcessor, BitsAndBytesConfig

MODEL_ID = __MODEL_ID__
STATE_KEY = __STATE_KEY__
if STATE_KEY not in globals():
    revision = model_info(MODEL_ID).sha
    quantization = BitsAndBytesConfig(load_in_8bit=True)
    processor = AutoProcessor.from_pretrained(MODEL_ID, revision=revision)
    model = AutoModelForMultimodalLM.from_pretrained(
        MODEL_ID,
        revision=revision,
        quantization_config=quantization,
        device_map="auto",
    )
    globals()[STATE_KEY] = {
        "model": model,
        "processor": processor,
        "revision": revision,
    }
state = globals()[STATE_KEY]
model = state["model"]
processor = state["processor"]
if torch.cuda.is_available():
    torch.cuda.reset_peak_memory_stats()
messages = [{
    "role": "user",
    "content": [
        {
            "type": "video",
            "video": Path(__REMOTE_VIDEO__).resolve().as_uri(),
        },
        {"type": "text", "text": __PROMPT__},
    ],
}]
text = processor.apply_chat_template(
    messages,
    tokenize=False,
    add_generation_prompt=True,
    enable_thinking=False,
)
images, videos, video_kwargs = process_vision_info(
    messages,
    image_patch_size=processor.image_processor.patch_size,
    return_video_kwargs=True,
    return_video_metadata=True,
)
if videos is not None:
    videos, video_metadatas = zip(*videos)
    videos, video_metadatas = list(videos), list(video_metadatas)
else:
    video_metadatas = None
inputs = processor(
    text=text,
    images=images,
    videos=videos,
    video_metadata=video_metadatas,
    do_resize=False,
    return_tensors="pt",
    **video_kwargs,
).to(model.device)
with torch.inference_mode():
    outputs = model.generate(**inputs, max_new_tokens=192, do_sample=False)
text = processor.decode(
    outputs[0][inputs["input_ids"].shape[-1]:],
    skip_special_tokens=True,
).strip()
result = {
    "text": text,
    "model_revision": state["revision"],
    "peak_vram_bytes": int(torch.cuda.max_memory_allocated()) if torch.cuda.is_available() else 0,
}
print(__RESULT_PREFIX__ + json.dumps(result, ensure_ascii=False))
"""
    return (
        template.replace("__MODEL_ID__", json.dumps(config.SEMANTIC_MODEL))
        .replace("__STATE_KEY__", json.dumps(_QWEN_STATE))
        .replace("__REMOTE_VIDEO__", json.dumps(remote_video))
        .replace("__PROMPT__", json.dumps(prompt))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )
