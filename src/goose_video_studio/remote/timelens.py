"""TimeLens2-4B temporal-grounding runner on the Video Studio Colab session."""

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

_TIMELENS_STATE = "_gvs_timelens_state"


class TimeLensRunner:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(
            (
                "accelerate",
                config.HF_HUB_PACKAGE,
                "qwen-vl-utils[decord]>=0.0.14",
                config.TRANSFORMERS_PACKAGE,
            )
        )
        self._bootstrapped = True

    def ground(
        self,
        video_path: str | Path,
        query: str,
    ) -> tuple[list[tuple[float, float]], dict[str, Any]]:
        self.bootstrap()
        local_video = Path(video_path)
        remote_video = f"/content/gvs-timelens-input{local_video.suffix or '.mp4'}"
        self.controller.upload(local_video, remote_video)
        try:
            envelope = parse_result(
                self.controller.exec(_inference_source(remote_video, query)).stdout
            )
        except ModelOutputInvalid:
            raise
        except Exception as exc:
            raise FrozenModelIncompatible("TimeLens2-4B remote inference failed") from exc

        raw = envelope.get("text")
        if not isinstance(raw, str):
            raise ModelOutputInvalid("TimeLens remote response did not contain text")
        return _parse_intervals(raw), {
            "model_revision": envelope.get("model_revision"),
            "peak_vram_bytes": envelope.get("peak_vram_bytes"),
        }

    def unload(self) -> None:
        source = unload_state_source(
            _TIMELENS_STATE,
            (
                "state",
                "model",
                "processor",
                "prompt",
                "messages",
                "text",
                "images",
                "videos",
                "video_kwargs",
                "video_metadatas",
                "inputs",
                "output_ids",
                "response",
                "result",
            ),
        )
        parse_result(self.controller.exec(source).stdout)


def _parse_intervals(text: str) -> list[tuple[float, float]]:
    stripped = text.strip()
    answer = re.search(
        r"<answer>\s*(.*?)\s*</answer>",
        stripped,
        flags=re.DOTALL | re.IGNORECASE,
    )
    if answer:
        stripped = answer.group(1).strip()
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
        raise ModelOutputInvalid("TimeLens response is not valid interval JSON") from exc
    if not isinstance(value, list):
        raise ModelOutputInvalid("TimeLens response must be a JSON array")

    intervals: list[tuple[float, float]] = []
    for item in value:
        if not isinstance(item, list) or len(item) != 2:
            raise ModelOutputInvalid("TimeLens intervals must be [start, end] pairs")
        start, end = item
        if not isinstance(start, (int, float)) or not isinstance(end, (int, float)):
            raise ModelOutputInvalid("TimeLens interval values must be numeric")
        start_value, end_value = float(start), float(end)
        if start_value < 0 or end_value <= start_value:
            raise ModelOutputInvalid("TimeLens intervals must be positive and ordered")
        intervals.append((start_value, end_value))
    return intervals


def _inference_source(remote_video: str, query: str) -> str:
    return f"""\
import json
import torch
from pathlib import Path
from huggingface_hub import model_info
from qwen_vl_utils import process_vision_info
from transformers import AutoModelForImageTextToText, AutoProcessor

MODEL_ID = {json.dumps(config.TEMPORAL_MODEL)}
STATE_KEY = {json.dumps(_TIMELENS_STATE)}
QUERY = {json.dumps(query)}
if STATE_KEY not in globals():
    revision = model_info(MODEL_ID).sha
    processor = AutoProcessor.from_pretrained(MODEL_ID, revision=revision)
    model = AutoModelForImageTextToText.from_pretrained(
        MODEL_ID,
        revision=revision,
        torch_dtype="auto",
        device_map="auto",
    )
    globals()[STATE_KEY] = {{
        "model": model,
        "processor": processor,
        "revision": revision,
    }}
state = globals()[STATE_KEY]
model = state["model"]
processor = state["processor"]
if torch.cuda.is_available():
    torch.cuda.reset_peak_memory_stats()
prompt = (
    f'Given the query: "{{QUERY}}", return ALL time spans (in seconds) '
    "where the query is relevant.\\n"
    "Output format MUST be a JSON array of [start, end] pairs.\\n"
)
messages = [{{
    "role": "user",
    "content": [
        {{
            "type": "video",
            "video": Path({json.dumps(remote_video)}).resolve().as_uri(),
            "fps": 2.0,
            "min_pixels": 32 * 32,
            "max_pixels": 480 * 480,
            "total_pixels": 128000 * 32 * 32,
        }},
        {{"type": "text", "text": prompt}},
    ],
}}]
text = processor.apply_chat_template(
    messages,
    tokenize=False,
    add_generation_prompt=True,
)
images, videos, video_kwargs = process_vision_info(
    messages,
    image_patch_size=16,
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
    output_ids = model.generate(
        **inputs,
        max_new_tokens=512,
        temperature=0.01,
        top_p=0.001,
        top_k=1,
        repetition_penalty=1.0,
    )
output_ids = [
    output[len(input_ids):]
    for input_ids, output in zip(inputs.input_ids, output_ids, strict=True)
]
response = processor.batch_decode(
    output_ids,
    skip_special_tokens=True,
    clean_up_tokenization_spaces=False,
)[0].strip()
result = {{
    "text": response,
    "model_revision": state["revision"],
    "peak_vram_bytes": int(torch.cuda.max_memory_allocated()) if torch.cuda.is_available() else 0,
}}
print({json.dumps(RESULT_PREFIX)} + json.dumps(result, ensure_ascii=False))
"""
