"""Remove consumed build copies after the Development runtime is ready."""
import json
from pathlib import Path
import re
import shutil
import sys


def prune_builds(state_root):
    root = Path(state_root).resolve(strict=True)
    releases = root / "releases"
    ready = root / "ready.json"
    current = (root / "current").resolve(strict=True)
    sha = current.name
    if (releases.is_symlink() or current.parent != releases
            or not re.fullmatch(r"[0-9a-f]{40}", sha)
            or json.loads(ready.read_text())["git_sha"] != sha
            or json.loads((current / "manifest.json").read_text())["git_sha"] != sha):
        raise ValueError("Build cleanup requires matching current and ready release manifests")
    # Readiness is the deployment boundary, not an arbitrary age/TTL. Leave
    # newer transfers alone: they may belong to the next deployment.
    cutoff = ready.stat().st_mtime_ns
    removed = []
    for name in ("releases", "incoming", "downloads", "artifact-downloads"):
        directory = root / name
        if directory.is_symlink():
            raise ValueError(f"Build directory must not be a symlink: {name}")
        if not directory.exists():
            continue
        for path in directory.iterdir():
            if (path == current or path.is_symlink()
                    or not re.fullmatch(r"\.?[0-9a-f]{40}(?:\.(?:download|tmp))?", path.name)
                    or path.stat().st_mtime_ns > cutoff):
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
