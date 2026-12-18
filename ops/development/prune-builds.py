"""Remove consumed build copies after the Development runtime is ready.

Retention is based on the ready release boundary: the current ready release
and the optional rollback release remain available for explicit rollback; all
older recognized build staging, transfer and extraction artifacts are removed.
"""
import json
from pathlib import Path
import re
import shutil
import sys

SHA = r"[0-9a-f]{40}"
SHA_PATTERN = re.compile(SHA)
SHA_NAME = re.compile(
    rf"\.?(?P<sha>{SHA})(?:\.(?:download|tmp|tar\.gz|tar\.gz\.sha256))?$"
)
PREFIX_NAME = re.compile(
    rf"(?:artifact-|extracted-|vitreum-)(?P<sha>{SHA})"
    r"(?:\.(?:download|tmp|tar\.gz|tar\.gz\.sha256))?$"
)
STAGING_NAME = re.compile(rf"\.staging-(?P<sha>{SHA})(?:-[A-Za-z0-9._-]+)?$")
TEMP_NAME = re.compile(r"codex\.[A-Za-z0-9_-]+$")
SHORT_ARTIFACT_NAME = re.compile(r"[0-9a-f]{7,40}$")
DIAGNOSTIC_ARTIFACT_NAME = re.compile(r"[0-9a-f]{7,40}-artifact(?:\.tar\.gz)?$")


def _build_sha(name):
    for pattern in (SHA_NAME, PREFIX_NAME, STAGING_NAME):
        match = pattern.fullmatch(name)
        if match:
            return match.group("sha")
    return None


def _is_retained(name, sha, retained):
    if sha is not None:
        return sha in retained
    if len(name) >= 7 and re.fullmatch(r"[0-9a-f]{7,40}", name):
        return any(item.startswith(name) for item in retained)
    if name.endswith("-artifact") or name.endswith("-artifact.tar.gz"):
        prefix = name.split("-", 1)[0]
        return any(item.startswith(prefix) for item in retained)
    return False


def _is_candidate(folder, name):
    if _build_sha(name) is not None:
        return True
    if folder in ("incoming", "downloads") and TEMP_NAME.fullmatch(name):
        return True
    if folder == "artifact-downloads" and SHORT_ARTIFACT_NAME.fullmatch(name):
        return True
    if folder == "diagnostics" and DIAGNOSTIC_ARTIFACT_NAME.fullmatch(name):
        return True
    return False


def _manifest_sha(release):
    return json.loads((release / "manifest.json").read_text(encoding="utf-8"))["git_sha"]


def _validate_previous(root, releases, current):
    previous = root / "previous"
    if not previous.exists() and not previous.is_symlink():
        return set()
    if not previous.is_symlink():
        raise ValueError("Build cleanup requires previous rollback to be a symlink")
    target = previous.resolve(strict=True)
    if target.parent != releases or not SHA_PATTERN.fullmatch(target.name):
        raise ValueError("Build cleanup requires previous rollback to target a release")
    if _manifest_sha(target) != target.name:
        raise ValueError("Build cleanup requires matching previous rollback manifest")
    if target == current:
        return set()
    return {target.name}


def prune_builds(state_root):
    root = Path(state_root).resolve(strict=True)
    releases = root / "releases"
    ready = root / "ready.json"
    current = (root / "current").resolve(strict=True)
    sha = current.name
    if (releases.is_symlink() or current.parent != releases
            or not SHA_PATTERN.fullmatch(sha)
            or json.loads(ready.read_text(encoding="utf-8"))["git_sha"] != sha
            or _manifest_sha(current) != sha):
        raise ValueError("Build cleanup requires matching current and ready release manifests")
    retained = {sha} | _validate_previous(root, releases, current)
    # Readiness is the deployment boundary, not an arbitrary age/TTL. Leave
    # newer transfers alone: they may belong to the next deployment.
    cutoff = ready.stat().st_mtime_ns
    removed = []
    for name in ("releases", "incoming", "downloads", "artifact-downloads", "diagnostics"):
        directory = root / name
        if directory.is_symlink():
            raise ValueError(f"Build directory must not be a symlink: {name}")
        if not directory.exists():
            continue
        for path in directory.iterdir():
            if path == current or path.is_symlink() or not _is_candidate(name, path.name):
                continue
            candidate_sha = _build_sha(path.name)
            if name == "releases" and _is_retained(path.name, candidate_sha, retained):
                continue
            if path.stat(follow_symlinks=False).st_mtime_ns > cutoff:
                continue
            if path.is_dir():
                shutil.rmtree(path)
            elif path.is_file():
                path.unlink()
            else:
                continue
            removed.append(str(path.relative_to(root)))
    return removed


if __name__ == "__main__":
    print(json.dumps({"removed": prune_builds(sys.argv[1])}))
