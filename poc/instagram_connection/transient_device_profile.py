"""Ephemeral, in-memory browser device profiles for one login attempt.

Nothing in this module writes, stores, caches or reuses device details across
attempts. Mode A derives one coherent mobile Chrome profile from the current
request's standard browser descriptor; Mode B is the fixed honest desktop
profile. Callers discard the returned dictionary when the attempt ends.
"""

from __future__ import annotations

import math
import re
from typing import Any


MOBILE_SECOND_LOGIN = "mobile_second_login"
DESKTOP = "desktop"
LAUNCH_MODES = frozenset({MOBILE_SECOND_LOGIN, DESKTOP})

_ORIENTATION_TYPES = frozenset(
    {
        "portrait-primary",
        "portrait-secondary",
        "landscape-primary",
        "landscape-secondary",
    }
)
_ORIENTATION_ANGLES = {
    "portrait-primary": 0,
    "landscape-primary": 90,
    "portrait-secondary": 180,
    "landscape-secondary": 270,
}
_ARCHITECTURES = frozenset({"", "arm", "x86", "arm64", "x64"})
_BITNESS = frozenset({"", "32", "64"})
_DESCRIPTOR_KEYS = frozenset(
    {
        "userAgent",
        "userAgentData",
        "platform",
        "languages",
        "screen",
        "viewport",
        "devicePixelRatio",
        "orientation",
        "pointerCoarse",
        "maxTouchPoints",
    }
)
_UAD_KEYS = frozenset(
    {
        "brands",
        "fullVersionList",
        "mobile",
        "platform",
        "platformVersion",
        "architecture",
        "bitness",
        "model",
    }
)
_ASCII_PRINTABLE = re.compile(r"^[\x20-\x7e]+$")
_BCP47 = re.compile(r"^[A-Za-z]{2,8}(?:-[A-Za-z0-9]{1,8})*$")
_PLATFORM_VERSION = re.compile(r"^[0-9]{1,3}(?:\.[0-9]{1,3}){0,3}$")
_CHROME_VERSION = re.compile(r"^([0-9]{2,3})(?:\.([0-9]{1,5}))?(?:\.([0-9]{1,5}))?(?:\.([0-9]{1,5}))?$")
_ANDROID_UA_VERSION = re.compile(r"Android\s+([0-9]{1,3}(?:\.[0-9]{1,2})?)")
_CHROME_UA_VERSION = re.compile(r"\b(?:Chrome|Chromium)/([0-9]{2,3})(?:\.[0-9]+){0,3}\b")
_MODEL_IN_UA = re.compile(r"Android\s+[^;)]+;\s*([^;)]+)")
_FOREIGN_UA = re.compile(
    r"\b(?:Edg|EdgA|OPR|Opera|SamsungBrowser|Firefox|FxiOS|CriOS|MSIE|Trident)/"
)

_CATALOG: tuple[dict[str, Any], ...] = (
    {
        "model": "Pixel 7a",
        "android": "14",
        "platform_version": "14.0.0",
        "chrome_version": "131.0.0.0",
        "viewport": (412, 915),
        "dpr": 2.625,
    },
    {
        "model": "SM-S911B",
        "android": "14",
        "platform_version": "14.0.0",
        "chrome_version": "131.0.0.0",
        "viewport": (360, 780),
        "dpr": 3.0,
    },
    {
        "model": "Pixel 8 Pro",
        "android": "15",
        "platform_version": "15.0.0",
        "chrome_version": "131.0.0.0",
        "viewport": (448, 998),
        "dpr": 3.0,
    },
)
_DEFAULT_CATALOG_INDEX = 0


class DeviceProfileError(ValueError):
    """Raised when a launch mode or supplied device descriptor is invalid."""


def validate_launch_mode(value: Any) -> str:
    if not isinstance(value, str) or value not in LAUNCH_MODES:
        raise DeviceProfileError("launch mode is invalid")
    return value


def _fail() -> DeviceProfileError:
    # Deliberately value-free: callers never log or return descriptor contents.
    return DeviceProfileError("device descriptor is invalid")


def _printable(value: Any, *, max_length: int, min_length: int = 1) -> str:
    if not isinstance(value, str) or not min_length <= len(value) <= max_length:
        raise _fail()
    if not _ASCII_PRINTABLE.fullmatch(value):
        raise _fail()
    return value


def _optional_printable(value: Any, *, max_length: int, allow_empty: bool = True) -> str:
    if value is None:
        return ""
    if not isinstance(value, str) or len(value) > max_length:
        raise _fail()
    if not value and allow_empty:
        return ""
    if not value or not _ASCII_PRINTABLE.fullmatch(value):
        raise _fail()
    return value


def _int_in(value: Any, *, minimum: int, maximum: int) -> int:
    if isinstance(value, bool) or not isinstance(value, int):
        raise _fail()
    if value < minimum or value > maximum:
        raise _fail()
    return value


def _size(value: Any) -> tuple[int, int] | None:
    if value is None:
        return None
    if not isinstance(value, dict) or set(value) - {"width", "height"}:
        raise _fail()
    if "width" not in value or "height" not in value:
        raise _fail()
    return (
        _int_in(value["width"], minimum=160, maximum=4096),
        _int_in(value["height"], minimum=160, maximum=4096),
    )


def _brand_list(value: Any) -> list[dict[str, str]]:
    if value is None:
        return []
    if not isinstance(value, list) or len(value) > 16:
        raise _fail()
    result: list[dict[str, str]] = []
    for item in value:
        if not isinstance(item, dict) or set(item) != {"brand", "version"}:
            raise _fail()
        result.append(
            {
                "brand": _printable(item["brand"], max_length=64),
                "version": _printable(item["version"], max_length=32),
            }
        )
    return result


def _validate_user_agent_data(value: Any) -> dict[str, Any]:
    if value is None:
        return {}
    if not isinstance(value, dict) or set(value) - _UAD_KEYS:
        raise _fail()
    brands = _brand_list(value.get("brands"))
    full_version_list = _brand_list(value.get("fullVersionList"))
    mobile_value = value.get("mobile")
    if mobile_value is not None and not isinstance(mobile_value, bool):
        raise _fail()
    platform = _optional_printable(value.get("platform"), max_length=64)
    platform_version = _optional_printable(value.get("platformVersion"), max_length=20)
    if platform_version and not _PLATFORM_VERSION.fullmatch(platform_version):
        raise _fail()
    architecture = _optional_printable(value.get("architecture"), max_length=8)
    if architecture not in _ARCHITECTURES:
        raise _fail()
    bitness = _optional_printable(value.get("bitness"), max_length=8)
    if bitness not in _BITNESS:
        raise _fail()
    model = _optional_printable(value.get("model"), max_length=64)
    return {
        "brands": brands,
        "fullVersionList": full_version_list,
        "mobile": mobile_value,
        "platform": platform,
        "platformVersion": platform_version,
        "architecture": architecture,
        "bitness": bitness,
        "model": model,
    }


def _validate_descriptor(raw: Any) -> dict[str, Any] | None:
    if raw is None:
        return None
    if not isinstance(raw, dict) or set(raw) - _DESCRIPTOR_KEYS:
        raise _fail()
    if not raw:
        return None
    if "userAgent" not in raw:
        raise _fail()
    user_agent = _printable(raw.get("userAgent"), max_length=512)
    user_agent_data = _validate_user_agent_data(raw.get("userAgentData"))
    platform = _optional_printable(raw.get("platform"), max_length=64)
    languages_value = raw.get("languages")
    languages: list[str] = []
    if languages_value is not None:
        if not isinstance(languages_value, list) or len(languages_value) > 8:
            raise _fail()
        for item in languages_value:
            if not isinstance(item, str) or len(item) > 35 or not _BCP47.fullmatch(item):
                raise _fail()
            languages.append(item)
    screen = _size(raw.get("screen"))
    viewport = _size(raw.get("viewport"))
    dpr_value = raw.get("devicePixelRatio")
    dpr: float | None = None
    if dpr_value is not None:
        if isinstance(dpr_value, bool) or not isinstance(dpr_value, (int, float)):
            raise _fail()
        dpr = float(dpr_value)
        if not math.isfinite(dpr) or dpr < 0.5 or dpr > 8.0:
            raise _fail()
    orientation_value = raw.get("orientation")
    orientation: dict[str, Any] | None = None
    if orientation_value is not None:
        if not isinstance(orientation_value, dict) or set(orientation_value) - {"type", "angle"}:
            raise _fail()
        if "type" not in orientation_value or "angle" not in orientation_value:
            raise _fail()
        orientation_type = orientation_value["type"]
        if not isinstance(orientation_type, str) or orientation_type not in _ORIENTATION_TYPES:
            raise _fail()
        orientation_angle = _int_in(orientation_value["angle"], minimum=0, maximum=360)
        orientation = {"type": orientation_type, "angle": orientation_angle}
    pointer_coarse = raw.get("pointerCoarse")
    if pointer_coarse is not None and not isinstance(pointer_coarse, bool):
        raise _fail()
    touch_value = raw.get("maxTouchPoints")
    touch_points = None if touch_value is None else _int_in(touch_value, minimum=0, maximum=32)
    return {
        "userAgent": user_agent,
        "userAgentData": user_agent_data,
        "platform": platform,
        "languages": languages,
        "screen": screen,
        "viewport": viewport,
        "devicePixelRatio": dpr,
        "orientation": orientation,
        "pointerCoarse": pointer_coarse,
        "maxTouchPoints": touch_points,
    }


def _evaluate_brand_entries(
    entries: list[dict[str, str]],
) -> tuple[bool, str | None]:
    chrome_names = {"Google Chrome", "Chromium", "Chrome"}
    found_chrome = False
    version: str | None = None
    for entry in entries:
        if entry["brand"] in chrome_names:
            found_chrome = True
            if version is None:
                version = entry["version"]
    return found_chrome, version


def _normalize_chrome_version(value: str | None) -> str | None:
    if not value:
        return None
    match = _CHROME_VERSION.fullmatch(value.strip())
    if not match:
        return None
    major = int(match.group(1))
    if major < 80 or major > 200:
        return None
    minor = int(match.group(2) or 0)
    build = int(match.group(3) or 0)
    patch = int(match.group(4) or 0)
    return f"{major}.{minor}.{build}.{patch}"


def _accept_language(languages: list[str]) -> str:
    if not languages:
        return "en-US,en;q=0.9"
    values = [languages[0]]
    for index, language in enumerate(languages[1:], start=1):
        quality = max(0.1, 1.0 - index * 0.1)
        values.append(f"{language};q={quality:.1f}")
    return ",".join(values)


def _safe_model(value: str, fallback: str) -> str:
    cleaned = "".join(ch for ch in value if ch.isascii() and (ch.isalnum() or ch in " ._-"))
    cleaned = re.sub(r"\s+", " ", cleaned).strip()[:40]
    return cleaned or fallback


def _parse_android_version(user_agent: str, uad: dict[str, Any]) -> tuple[str, str]:
    platform_version = str(uad.get("platformVersion") or "").strip()
    android_version = ""
    if platform_version:
        parts = platform_version.split(".")
        android_version = parts[0]
        if len(parts) > 1 and parts[1] != "0":
            android_version = f"{parts[0]}.{parts[1]}"
    if not android_version:
        match = _ANDROID_UA_VERSION.search(user_agent)
        if match:
            android_version = match.group(1)
    if not android_version:
        android_version = "14"
    if "." not in android_version and not platform_version:
        platform_version = f"{android_version}.0.0"
    elif platform_version and platform_version.count(".") == 0:
        platform_version = f"{platform_version}.0.0"
    elif platform_version and platform_version.count(".") == 1:
        platform_version = f"{platform_version}.0"
    if not _PLATFORM_VERSION.fullmatch(platform_version):
        platform_version = f"{android_version}.0.0"
    return android_version, platform_version


def _build_profile(
    *,
    model: str,
    android_version: str,
    platform_version: str,
    chrome_version: str,
    viewport: tuple[int, int],
    screen: tuple[int, int],
    device_scale_factor: float,
    orientation_type: str,
    touch_points: int,
    accept_language: str,
    architecture: str,
    bitness: str,
) -> dict[str, Any]:
    chrome_match = _CHROME_VERSION.fullmatch(chrome_version)
    if not chrome_match:
        raise _fail()
    major = int(chrome_match.group(1))
    minor = int(chrome_match.group(2) or 0)
    build = int(chrome_match.group(3) or 0)
    patch = int(chrome_match.group(4) or 0)
    full_version = f"{major}.{minor}.{build}.{patch}"
    user_agent = (
        f"Mozilla/5.0 (Linux; Android {android_version}; {model}) "
        "AppleWebKit/537.36 (KHTML, like Gecko) "
        f"Chrome/{major}.0.0.0 Mobile Safari/537.36"
    )
    platform = {
        "x64": "Linux x86_64",
        "x86": "Linux i686",
    }.get(architecture, "Linux armv8l")
    return {
        "mode": MOBILE_SECOND_LOGIN,
        "mobile": True,
        "viewport": {"width": int(viewport[0]), "height": int(viewport[1])},
        "screen": {"width": int(screen[0]), "height": int(screen[1])},
        "deviceScaleFactor": round(float(device_scale_factor), 3),
        "screenOrientation": {
            "type": orientation_type,
            "angle": _ORIENTATION_ANGLES[orientation_type],
        },
        "touchPoints": int(touch_points),
        "userAgent": user_agent,
        "platform": platform,
        "acceptLanguage": accept_language,
        "userAgentMetadata": {
            "brands": [
                {"brand": "Google Chrome", "version": str(major)},
                {"brand": "Chromium", "version": str(major)},
                {"brand": "Not_A Brand", "version": "24"},
            ],
            "fullVersionList": [
                {"brand": "Google Chrome", "version": full_version},
                {"brand": "Chromium", "version": full_version},
                {"brand": "Not_A Brand", "version": "24.0.0.0"},
            ],
            "mobile": True,
            "platform": "Android",
            "platformVersion": platform_version,
            "architecture": architecture,
            "bitness": bitness,
            "model": model,
            "wow64": False,
        },
    }


def _orientation_from_descriptor(
    descriptor: dict[str, Any],
    viewport: tuple[int, int],
) -> str:
    landscape = viewport[0] > viewport[1]
    provided = descriptor.get("orientation")
    if provided is not None:
        provided_type = str(provided["type"])
        provided_landscape = provided_type.startswith("landscape")
        if provided_landscape == landscape:
            return provided_type
    return "landscape-primary" if landscape else "portrait-primary"


def _swap_if_needed(
    size: tuple[int, int],
    landscape: bool,
) -> tuple[int, int]:
    width, height = size
    if landscape and width < height:
        return height, width
    if not landscape and width > height:
        return height, width
    return width, height


def _nearest_catalog(
    descriptor: dict[str, Any],
    orientation_type: str | None,
) -> dict[str, Any]:
    viewport = descriptor.get("viewport")
    screen = descriptor.get("screen")
    geometry = viewport or screen
    if geometry is None:
        landscape = bool(
            orientation_type and orientation_type.startswith("landscape")
        )
        width_short, aspect, dpr = 412, 412 / 915, 2.625
    else:
        width_short = min(geometry)
        height_long = max(geometry)
        landscape = geometry[0] > geometry[1]
        if orientation_type is not None:
            landscape = orientation_type.startswith("landscape")
        aspect = width_short / height_long
        dpr = float(descriptor.get("devicePixelRatio") or 2.625)
    best = _CATALOG[_DEFAULT_CATALOG_INDEX]
    best_score = math.inf
    for entry in _CATALOG:
        entry_w, entry_h = entry["viewport"]
        entry_aspect = entry_w / entry_h
        score = (
            abs(aspect - entry_aspect) * 12.0
            + abs(width_short - entry_w) / 120.0
            + abs(dpr - float(entry["dpr"])) / max(dpr, 1.0) * 0.3
        )
        if score < best_score:
            best = entry
            best_score = score
    base_viewport = tuple(best["viewport"])
    viewport_value = _swap_if_needed(base_viewport, landscape)
    screen_value = _swap_if_needed(base_viewport, landscape)
    chosen_orientation = (
        "landscape-primary" if landscape else "portrait-primary"
    )
    return {
        "model": best["model"],
        "android_version": best["android"],
        "platform_version": best["platform_version"],
        "chrome_version": best["chrome_version"],
        "viewport": viewport_value,
        "screen": screen_value,
        "dpr": float(best["dpr"]),
        "orientation": chosen_orientation,
    }


def normalize_device_descriptor(raw: Any) -> tuple[dict[str, Any], str]:
    """Return one ephemeral coherent mobile Chrome profile and derivation kind."""
    descriptor = _validate_descriptor(raw)
    if descriptor is None:
        catalog = _nearest_catalog({}, None)
        profile = _build_profile(
            model=catalog["model"],
            android_version=catalog["android_version"],
            platform_version=catalog["platform_version"],
            chrome_version=catalog["chrome_version"],
            viewport=catalog["viewport"],
            screen=catalog["screen"],
            device_scale_factor=catalog["dpr"],
            orientation_type=catalog["orientation"],
            touch_points=5,
            accept_language=_accept_language([]),
            architecture="arm",
            bitness="64",
        )
        return profile, "default_fallback"

    user_agent = descriptor["userAgent"]
    uad = descriptor["userAgentData"]
    brands_chrome, brand_version = _evaluate_brand_entries(uad.get("brands", []))
    full_chrome, full_brand_version = _evaluate_brand_entries(
        uad.get("fullVersionList", [])
    )
    foreign_ua = bool(_FOREIGN_UA.search(user_agent))
    ua_android = "Android" in user_agent
    ua_chrome = bool(_CHROME_UA_VERSION.search(user_agent))
    uad_android = (
        uad.get("platform") == "Android"
        and uad.get("mobile") is True
        and (brands_chrome or full_chrome)
    )
    ios_ua = "iPhone" in user_agent or "iPad" in user_agent or "iPod" in user_agent
    android_chrome = not foreign_ua and not ios_ua and (
        (ua_android and ua_chrome) or uad_android
    )

    accept_language = _accept_language(descriptor["languages"])
    if not android_chrome:
        preliminary_orientation = None
        provided_orientation = descriptor.get("orientation")
        if provided_orientation is not None:
            preliminary_orientation = str(provided_orientation["type"])
        geometry = descriptor["viewport"] or descriptor["screen"]
        if geometry is not None:
            preliminary_orientation = (
                "landscape-primary"
                if geometry[0] > geometry[1]
                else "portrait-primary"
            )
        catalog = _nearest_catalog(descriptor, preliminary_orientation)
        profile = _build_profile(
            model=catalog["model"],
            android_version=catalog["android_version"],
            platform_version=catalog["platform_version"],
            chrome_version=catalog["chrome_version"],
            viewport=catalog["viewport"],
            screen=catalog["screen"],
            device_scale_factor=catalog["dpr"],
            orientation_type=catalog["orientation"],
            touch_points=5,
            accept_language=accept_language,
            architecture="arm",
            bitness="64",
        )
        return profile, "catalog_nearest"

    ua_version_match = _CHROME_UA_VERSION.search(user_agent)
    chrome_version = (
        _normalize_chrome_version(full_brand_version)
        or _normalize_chrome_version(brand_version)
        or _normalize_chrome_version(
            ua_version_match.group(1) + ".0.0.0" if ua_version_match else None
        )
    )
    if chrome_version is None:
        chrome_version = _CATALOG[_DEFAULT_CATALOG_INDEX]["chrome_version"]
    android_version, platform_version = _parse_android_version(user_agent, uad)

    model_from_uad = str(uad.get("model") or "").strip()
    ua_model_match = _MODEL_IN_UA.search(user_agent)
    model_from_ua = ""
    if ua_model_match:
        model_from_ua = re.sub(r"\s+Build/.*$", "", ua_model_match.group(1)).strip()
    model = _safe_model(
        model_from_uad or model_from_ua,
        str(_CATALOG[_DEFAULT_CATALOG_INDEX]["model"]),
    )

    viewport = descriptor["viewport"] or descriptor["screen"]
    screen = descriptor["screen"] or descriptor["viewport"]
    if viewport is None or screen is None:
        catalog = _nearest_catalog(descriptor, None)
        viewport = viewport or catalog["viewport"]
        screen = screen or catalog["screen"]
    landscape = viewport[0] > viewport[1]
    viewport = _swap_if_needed(viewport, landscape)
    screen = _swap_if_needed(screen, landscape)
    orientation_type = _orientation_from_descriptor(descriptor, viewport)
    if orientation_type.startswith("landscape") != landscape:
        orientation_type = "landscape-primary" if landscape else "portrait-primary"
    dpr = descriptor["devicePixelRatio"] or float(
        _CATALOG[_DEFAULT_CATALOG_INDEX]["dpr"]
    )
    touch_points = descriptor["maxTouchPoints"] or 5
    touch_points = max(1, min(10, int(touch_points)))
    architecture = str(uad.get("architecture") or "arm")
    bitness = str(uad.get("bitness") or "64")
    if architecture not in _ARCHITECTURES or not architecture:
        architecture = "arm"
    if bitness not in _BITNESS or not bitness:
        bitness = "64"
    profile = _build_profile(
        model=model,
        android_version=android_version,
        platform_version=platform_version,
        chrome_version=chrome_version,
        viewport=viewport,
        screen=screen,
        device_scale_factor=dpr,
        orientation_type=orientation_type,
        touch_points=touch_points,
        accept_language=accept_language,
        architecture=architecture,
        bitness=bitness,
    )
    return profile, "android_current"
