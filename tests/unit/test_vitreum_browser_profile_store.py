from pathlib import Path

from goose_video_studio.vitreum_browser.profile_store import PortableProfileStore


def test_portable_profile_excludes_chromium_runtime_caches_but_keeps_session_data() -> None:
    excluded = [
        Path("component_crx_cache/item"),
        Path("optimization_guide_model_store/model.tflite"),
        Path("Safe Browsing/store"),
        Path("WasmTtsEngine/bindings_main.wasm"),
        Path("Default/Cache/Cache_Data/file"),
        Path("Default/Code Cache/js/file"),
    ]
    preserved = [
        Path("Default/Cookies"),
        Path("Default/Local Storage/leveldb/000003.log"),
        Path("Default/IndexedDB/https_www.instagram.com_0.indexeddb.leveldb/000003.log"),
        Path("Default/Preferences"),
    ]

    for path in excluded:
        assert not PortableProfileStore._should_archive(path), path
    for path in preserved:
        assert PortableProfileStore._should_archive(path), path
