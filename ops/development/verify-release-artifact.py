#!/usr/bin/env python3
"""Verify the canonical release artifact contract shared by build and deployment."""

import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import sys
import tarfile


MAX_MANIFEST_BYTES = 1024 * 1024
REQUIRED_ARCHIVE_ROOTS = ("backend", "frontend", "runtime", "deployment", "postgres")


class ArtifactVerificationError(ValueError):
    pass


def _checksum_archive(archive_path: Path) -> str:
    digest = hashlib.sha256()
    with archive_path.open("rb") as archive_file:
        for chunk in iter(lambda: archive_file.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def _read_expected_checksum(checksum_path: Path, archive_name: str) -> str:
    if not checksum_path.is_file():
        raise ArtifactVerificationError(f"checksum file is missing: {checksum_path}")
    if checksum_path.stat().st_size > 4096:
        raise ArtifactVerificationError("checksum file is unexpectedly large")
    try:
        content = checksum_path.read_text(encoding="utf-8")
    except UnicodeDecodeError as error:
        raise ArtifactVerificationError(f"checksum file is not valid UTF-8: {error}") from error
    lines = content.splitlines()
    if len(lines) != 1:
        raise ArtifactVerificationError("checksum file must contain exactly one entry")
    match = re.fullmatch(r"([0-9a-fA-F]{64}) [ *]([^\r\n]+)", lines[0])
    if not match:
        raise ArtifactVerificationError("checksum file has an invalid sha256sum entry")
    expected_digest, referenced_name = match.groups()
    if referenced_name != archive_name:
        raise ArtifactVerificationError(
            f"checksum file references {referenced_name!r}, expected bare archive name {archive_name!r}"
        )
    return expected_digest.lower()


def _read_root_manifest(archive_path: Path) -> dict:
    manifest_data = None
    manifest_seen = False
    present_roots = set()
    try:
        with tarfile.open(archive_path, mode="r:gz") as archive:
            for member in archive:
                name = member.name
                path = PurePosixPath(name)
                if not name or path.is_absolute() or name.startswith("/") or ".." in path.parts:
                    raise ArtifactVerificationError(f"unsafe archive member path: {name!r}")
                present_roots.add(path.parts[0])
                if name != "manifest.json":
                    continue
                if manifest_seen:
                    raise ArtifactVerificationError("archive contains duplicate manifest.json entries")
                if not member.isfile():
                    raise ArtifactVerificationError("archive manifest.json must be a regular file")
                if member.size > MAX_MANIFEST_BYTES:
                    raise ArtifactVerificationError("archive manifest.json is unexpectedly large")
                extracted = archive.extractfile(member)
                if extracted is None:
                    raise ArtifactVerificationError("archive manifest.json cannot be read")
                with extracted:
                    manifest_data = extracted.read(MAX_MANIFEST_BYTES + 1)
                if len(manifest_data) > MAX_MANIFEST_BYTES:
                    raise ArtifactVerificationError("archive manifest.json is unexpectedly large")
                manifest_seen = True
    except (EOFError, OSError, tarfile.TarError) as error:
        raise ArtifactVerificationError(f"cannot read gzip tar archive: {error}") from error

    if manifest_data is None:
        raise ArtifactVerificationError("archive root manifest.json is missing")
    missing_roots = [root for root in REQUIRED_ARCHIVE_ROOTS if root not in present_roots]
    if missing_roots:
        raise ArtifactVerificationError(
            f"archive is missing required root entries: {', '.join(missing_roots)}"
        )
    try:
        manifest = json.loads(manifest_data.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as error:
        raise ArtifactVerificationError(f"archive manifest.json is not valid UTF-8 JSON: {error}") from error
    if not isinstance(manifest, dict):
        raise ArtifactVerificationError("archive manifest.json must contain a JSON object")
    return manifest


def verify_release_artifact(
    archive_path: Path,
    checksum_path: Path,
    expected_sha: str,
    expected_environment: str,
) -> None:
    if not re.fullmatch(r"[0-9a-f]{40}", expected_sha):
        raise ArtifactVerificationError(f"invalid expected Git SHA: {expected_sha!r}")
    if not re.fullmatch(r"[a-z][a-z0-9-]*", expected_environment):
        raise ArtifactVerificationError(f"invalid expected environment: {expected_environment!r}")

    expected_archive_name = f"vitreum-{expected_sha}.tar.gz"
    if archive_path.name != expected_archive_name:
        raise ArtifactVerificationError(
            f"archive name {archive_path.name!r} does not match {expected_archive_name!r}"
        )
    if not archive_path.is_file():
        raise ArtifactVerificationError(f"archive is missing: {archive_path}")
    if archive_path.stat().st_size == 0:
        raise ArtifactVerificationError("archive is empty")

    expected_digest = _read_expected_checksum(checksum_path, archive_path.name)
    actual_digest = _checksum_archive(archive_path)
    if actual_digest != expected_digest:
        raise ArtifactVerificationError(
            f"archive checksum mismatch: expected {expected_digest}, got {actual_digest}"
        )

    manifest = _read_root_manifest(archive_path)
    if manifest.get("git_sha") != expected_sha:
        raise ArtifactVerificationError(
            f"artifact manifest git_sha mismatch: expected {expected_sha}, got {manifest.get('git_sha')!r}"
        )
    if manifest.get("environment_target") != expected_environment:
        raise ArtifactVerificationError(
            "artifact manifest environment_target mismatch: "
            f"expected {expected_environment!r}, got {manifest.get('environment_target')!r}"
        )


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("checksum_file", type=Path)
    parser.add_argument("expected_git_sha")
    parser.add_argument("expected_environment")
    args = parser.parse_args(argv)
    try:
        verify_release_artifact(
            args.archive,
            args.checksum_file,
            args.expected_git_sha,
            args.expected_environment,
        )
    except (ArtifactVerificationError, OSError) as error:
        print(f"Artifact verification failed: {error}", file=sys.stderr)
        return 65
    print(
        f"Verified release artifact {args.archive.name} for {args.expected_environment} "
        f"at {args.expected_git_sha}"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
