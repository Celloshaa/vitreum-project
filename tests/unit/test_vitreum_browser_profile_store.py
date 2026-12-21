from pathlib import Path

from vitreum.browser.profile_store import PortableProfileStore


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


def test_profile_artifact_cannot_be_restored_under_another_identity(tmp_path: Path) -> None:
    import pytest
    from cryptography.fernet import Fernet

    from vitreum.browser.profile_store import ProfileArtifactError

    store = PortableProfileStore(tmp_path / "artifacts", key=Fernet.generate_key())
    source = tmp_path / "profile"
    cookies = source / "Default" / "Cookies"
    cookies.parent.mkdir(parents=True)
    cookies.write_text("session-marker", encoding="utf-8")
    (source / "Default" / "Preferences").write_text("{}", encoding="utf-8")
    artifact = store.checkpoint("tenant-a", source)
    store.artifact_path("scout-a").write_bytes(artifact.read_bytes())

    restore = tmp_path / "restored-scout"
    with pytest.raises(ProfileArtifactError, match="identity"):
        store.restore("scout-a", restore)
    assert not restore.exists()
