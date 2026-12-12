"""Remote YuNet face detection with deterministic local crop creation."""

from __future__ import annotations

import json
import tempfile
import zipfile
from collections.abc import Sequence
from dataclasses import dataclass
from pathlib import Path

from PIL import Image

from goose_video_studio.errors import ExternalToolFailed, ModelOutputInvalid
from goose_video_studio.remote.colab import (
    RESULT_PREFIX,
    ColabController,
    parse_result,
    unload_state_source,
)

YUNET_COMMIT = "47534e27c9851bb1128ccc0102f1145e27f23f98"
YUNET_FILENAME = "face_detection_yunet_2023mar.onnx"
YUNET_SHA256 = "8f2383e4dd3cfbb4553ea8718107fc0423210dc964f9f4280604804ed2552fa4"
YUNET_URL = (
    "https://media.githubusercontent.com/media/opencv/opencv_zoo/"
    f"{YUNET_COMMIT}/models/face_detection_yunet/{YUNET_FILENAME}"
)
_YUNET_STATE = "_gvs_yunet_state"


@dataclass(frozen=True)
class FaceCrop:
    x: int
    y: int
    width: int
    height: int
    score: float


class YuNetFaceDetector:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(("opencv-python-headless",))
        self._bootstrapped = True

    def detect_many(self, image_paths: Sequence[Path]) -> list[list[FaceCrop]]:
        if not image_paths:
            return []
        self.bootstrap()
        with tempfile.TemporaryDirectory(prefix="gvs-yunet-") as temp_dir:
            archive = Path(temp_dir) / "frames.zip"
            manifest: list[str] = []
            with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_STORED) as bundle:
                for index, image_path in enumerate(image_paths):
                    suffix = image_path.suffix.lower() or ".jpg"
                    name = f"{index:06d}{suffix}"
                    bundle.write(image_path, arcname=name)
                    manifest.append(name)
            remote_archive = "/content/gvs-yunet-frames.zip"
            self.controller.upload(archive, remote_archive)
            envelope = parse_result(
                self.controller.exec(_detection_source(remote_archive, manifest)).stdout
            )

        return _parse_detection_batches(envelope.get("detections"), len(image_paths))

    def detect(self, image_path: Path) -> list[FaceCrop]:
        return self.detect_many([image_path])[0]

    def detect_remote_paths(self, image_paths: Sequence[str]) -> list[list[FaceCrop]]:
        """Detect faces in Colab-resident frames without media transfer to the host."""
        if not image_paths:
            return []
        if any(not path for path in image_paths):
            raise ValueError("remote image paths must not be empty")
        self.bootstrap()
        envelope = parse_result(
            self.controller.exec(_remote_path_detection_source(image_paths)).stdout
        )
        return _parse_detection_batches(envelope.get("detections"), len(image_paths))

    def crop_remote_paths(
        self,
        image_paths: Sequence[str],
        detections: Sequence[Sequence[FaceCrop]],
    ) -> list[list[str]]:
        """Create face crops next to Colab-resident analysis frames."""
        if len(image_paths) != len(detections):
            raise ValueError("image paths and detection batches must have equal length")
        if not image_paths:
            return []
        payload = [
            [
                {
                    "x": crop.x,
                    "y": crop.y,
                    "width": crop.width,
                    "height": crop.height,
                    "score": crop.score,
                }
                for crop in batch
            ]
            for batch in detections
        ]
        envelope = parse_result(
            self.controller.exec(_remote_crop_source(image_paths, payload)).stdout
        )
        raw = envelope.get("paths")
        if (
            not isinstance(raw, list)
            or len(raw) != len(image_paths)
            or any(
                not isinstance(batch, list)
                or any(not isinstance(path, str) for path in batch)
                for batch in raw
            )
        ):
            raise ModelOutputInvalid("remote face crop paths have invalid batch shape")
        return raw

    def unload(self) -> None:
        source = unload_state_source(_YUNET_STATE, ("detector",))
        parse_result(self.controller.exec(source).stdout)


def write_face_crop(image_path: Path, crop: FaceCrop, destination: Path) -> Path:
    destination.parent.mkdir(parents=True, exist_ok=True)
    try:
        with Image.open(image_path) as image:
            width, height = image.size
            x0 = max(0, crop.x)
            y0 = max(0, crop.y)
            x1 = min(width, crop.x + crop.width)
            y1 = min(height, crop.y + crop.height)
            if x1 <= x0 or y1 <= y0:
                raise ExternalToolFailed("YuNet returned an empty face crop")
            image.crop((x0, y0, x1, y1)).save(destination)
    except OSError as exc:
        raise ExternalToolFailed(f"failed to crop face from {image_path}") from exc
    return destination


def _detection_source(remote_archive: str, manifest: Sequence[str]) -> str:
    template = """\
import hashlib
import json
import shutil
import urllib.request
import zipfile
from pathlib import Path

import cv2

MODEL_PATH = Path("/content/gvs-models/__YUNET_FILENAME__")
MODEL_URL = __MODEL_URL__
MODEL_SHA256 = __MODEL_SHA256__
STATE_KEY = __STATE_KEY__
ARCHIVE = Path(__ARCHIVE__)
MANIFEST = __MANIFEST__
EXTRACT_DIR = Path("/content/gvs-yunet-frames")

if STATE_KEY not in globals():
    MODEL_PATH.parent.mkdir(parents=True, exist_ok=True)
    valid = False
    if MODEL_PATH.is_file():
        valid = hashlib.sha256(MODEL_PATH.read_bytes()).hexdigest() == MODEL_SHA256
    if not valid:
        MODEL_PATH.unlink(missing_ok=True)
        urllib.request.urlretrieve(MODEL_URL, MODEL_PATH)
        digest = hashlib.sha256(MODEL_PATH.read_bytes()).hexdigest()
        if digest != MODEL_SHA256:
            MODEL_PATH.unlink(missing_ok=True)
            raise RuntimeError("YuNet model checksum mismatch")
    globals()[STATE_KEY] = cv2.FaceDetectorYN.create(
        str(MODEL_PATH),
        "",
        (320, 320),
    )
detector = globals()[STATE_KEY]

if EXTRACT_DIR.exists():
    shutil.rmtree(EXTRACT_DIR)
EXTRACT_DIR.mkdir(parents=True)
with zipfile.ZipFile(ARCHIVE) as bundle:
    bundle.extractall(EXTRACT_DIR)

all_detections = []
for name in MANIFEST:
    image = cv2.imread(str(EXTRACT_DIR / name))
    if image is None:
        raise RuntimeError(f"OpenCV could not read {name}")
    height, width = image.shape[:2]
    detector.setInputSize((width, height))
    _, faces = detector.detect(image)
    items = []
    if faces is not None:
        for face in faces:
            x, y, w, h = (int(round(value)) for value in face[:4])
            x0, y0 = max(0, x), max(0, y)
            x1, y1 = min(width, x + max(1, w)), min(height, y + max(1, h))
            if x1 <= x0 or y1 <= y0:
                continue
            items.append({
                "x": x0,
                "y": y0,
                "width": x1 - x0,
                "height": y1 - y0,
                "score": float(face[-1]),
            })
    all_detections.append(items)

print(__RESULT_PREFIX__ + json.dumps({"detections": all_detections}))
"""
    return (
        template.replace("__YUNET_FILENAME__", YUNET_FILENAME)
        .replace("__MODEL_URL__", json.dumps(YUNET_URL))
        .replace("__MODEL_SHA256__", json.dumps(YUNET_SHA256))
        .replace("__STATE_KEY__", json.dumps(_YUNET_STATE))
        .replace("__ARCHIVE__", json.dumps(remote_archive))
        .replace("__MANIFEST__", json.dumps(list(manifest)))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )


def _parse_detection_batches(raw: object, expected_count: int) -> list[list[FaceCrop]]:
    if not isinstance(raw, list) or len(raw) != expected_count:
        raise ModelOutputInvalid("YuNet remote response has invalid detection batch shape")
    batches: list[list[FaceCrop]] = []
    for items in raw:
        if not isinstance(items, list):
            raise ModelOutputInvalid("YuNet detections must be grouped by input image")
        detections: list[FaceCrop] = []
        for item in items:
            if not isinstance(item, dict):
                raise ModelOutputInvalid("YuNet detection must be a JSON object")
            try:
                crop = FaceCrop(
                    x=int(item["x"]),
                    y=int(item["y"]),
                    width=int(item["width"]),
                    height=int(item["height"]),
                    score=float(item["score"]),
                )
            except (KeyError, TypeError, ValueError) as exc:
                raise ModelOutputInvalid("YuNet detection fields are invalid") from exc
            if crop.width <= 0 or crop.height <= 0:
                raise ModelOutputInvalid("YuNet detection dimensions must be positive")
            detections.append(crop)
        batches.append(detections)
    return batches


def _remote_path_detection_source(image_paths: Sequence[str]) -> str:
    template = """\
import hashlib
import json
import urllib.request
from pathlib import Path

import cv2

MODEL_PATH = Path("/content/gvs-models/__YUNET_FILENAME__")
MODEL_URL = __MODEL_URL__
MODEL_SHA256 = __MODEL_SHA256__
STATE_KEY = __STATE_KEY__
IMAGE_PATHS = __IMAGE_PATHS__

if STATE_KEY not in globals():
    MODEL_PATH.parent.mkdir(parents=True, exist_ok=True)
    valid = False
    if MODEL_PATH.is_file():
        valid = hashlib.sha256(MODEL_PATH.read_bytes()).hexdigest() == MODEL_SHA256
    if not valid:
        MODEL_PATH.unlink(missing_ok=True)
        urllib.request.urlretrieve(MODEL_URL, MODEL_PATH)
        digest = hashlib.sha256(MODEL_PATH.read_bytes()).hexdigest()
        if digest != MODEL_SHA256:
            MODEL_PATH.unlink(missing_ok=True)
            raise RuntimeError("YuNet model checksum mismatch")
    globals()[STATE_KEY] = cv2.FaceDetectorYN.create(str(MODEL_PATH), "", (320, 320))
detector = globals()[STATE_KEY]

all_detections = []
for image_path in IMAGE_PATHS:
    image = cv2.imread(image_path)
    if image is None:
        raise RuntimeError(f"OpenCV could not read {image_path}")
    height, width = image.shape[:2]
    detector.setInputSize((width, height))
    _, faces = detector.detect(image)
    items = []
    if faces is not None:
        for face in faces:
            x, y, w, h = (int(round(value)) for value in face[:4])
            x0, y0 = max(0, x), max(0, y)
            x1, y1 = min(width, x + max(1, w)), min(height, y + max(1, h))
            if x1 <= x0 or y1 <= y0:
                continue
            items.append({
                "x": x0, "y": y0, "width": x1 - x0, "height": y1 - y0,
                "score": float(face[-1]),
            })
    all_detections.append(items)
print(__RESULT_PREFIX__ + json.dumps({"detections": all_detections}))
"""
    return (
        template.replace("__YUNET_FILENAME__", YUNET_FILENAME)
        .replace("__MODEL_URL__", json.dumps(YUNET_URL))
        .replace("__MODEL_SHA256__", json.dumps(YUNET_SHA256))
        .replace("__STATE_KEY__", json.dumps(_YUNET_STATE))
        .replace("__IMAGE_PATHS__", json.dumps(list(image_paths)))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )


def _remote_crop_source(
    image_paths: Sequence[str],
    detections: Sequence[Sequence[dict[str, int | float]]],
) -> str:
    template = """\
import json
from pathlib import Path

import cv2

IMAGE_PATHS = __IMAGE_PATHS__
DETECTIONS = __DETECTIONS__
all_paths = []
for image_path, detections in zip(IMAGE_PATHS, DETECTIONS):
    image = cv2.imread(image_path)
    if image is None:
        raise RuntimeError(f"OpenCV could not read {image_path}")
    source = Path(image_path)
    face_dir = source.parent.parent / "faces"
    face_dir.mkdir(parents=True, exist_ok=True)
    batch_paths = []
    for index, crop in enumerate(detections):
        x0 = int(crop["x"])
        y0 = int(crop["y"])
        x1 = x0 + int(crop["width"])
        y1 = y0 + int(crop["height"])
        face = image[y0:y1, x0:x1]
        if face.size == 0:
            raise RuntimeError("YuNet returned an empty face crop")
        destination = face_dir / f"{source.stem}-face-{index}.jpg"
        if not cv2.imwrite(str(destination), face):
            raise RuntimeError(f"failed to write {destination}")
        batch_paths.append(str(destination))
    all_paths.append(batch_paths)
print(__RESULT_PREFIX__ + json.dumps({"paths": all_paths}))
"""
    return (
        template.replace("__IMAGE_PATHS__", json.dumps(list(image_paths)))
        .replace("__DETECTIONS__", json.dumps([list(batch) for batch in detections]))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )
