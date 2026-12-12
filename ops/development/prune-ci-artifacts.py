"""Keep the latest successful application build per environment in Actions."""
import json
import os
import re
import subprocess


CANONICAL = re.compile(r"vitreum-[0-9a-f]{40}$")
DIAGNOSTIC = re.compile(r"(?:backend-openapi|backend-lockfiles|frontend-lockfile|refreshed-backend-lockfiles|refreshed-frontend-lockfile)-[0-9a-f]{40}$")


def obsolete_artifacts(artifacts, runs, current_run=None):
    runs = {run["id"]: run for run in runs}
    keep = set()
    shas = set()
    for branch in ("dev", "main"):
        candidates = [a for a in artifacts if CANONICAL.fullmatch(a["name"])
                      and (run := runs.get(a["workflow_run"]["id"]))
                      and run["head_branch"] == branch
                      and (run["conclusion"] == "success" or run["id"] == current_run)]
        if candidates:
            latest = max(candidates, key=lambda a: (runs[a["workflow_run"]["id"]]["created_at"], a["created_at"], a["id"]))
            keep.add(latest["id"])
            shas.add(latest["workflow_run"]["head_sha"])
    obsolete = []
    for artifact in artifacts:
        run = runs.get(artifact.get("workflow_run", {}).get("id"))
        if not run or run["status"] != "completed" or run["id"] == current_run:
            continue
        if CANONICAL.fullmatch(artifact["name"]):
            remove = artifact["id"] not in keep
        else:
            remove = bool(DIAGNOSTIC.fullmatch(artifact["name"])) and artifact["workflow_run"]["head_sha"] not in shas
        if remove:
            obsolete.append(artifact)
    return obsolete


def pages(endpoint, key):
    output = subprocess.check_output(["gh", "api", "--paginate", endpoint], text=True).lstrip()
    decoder = json.JSONDecoder()
    items = []
    while output:
        page, end = decoder.raw_decode(output)
        items.extend(page[key])
        output = output[end:].lstrip()
    return items


if __name__ == "__main__":
    repo = os.environ["GITHUB_REPOSITORY"]
    artifacts = pages(f"repos/{repo}/actions/artifacts?per_page=100", "artifacts")
    runs = pages(f"repos/{repo}/actions/workflows/verify.yml/runs?per_page=100", "workflow_runs")
    obsolete = obsolete_artifacts(artifacts, runs, int(os.environ.get("GITHUB_RUN_ID", "0")))
    for artifact in obsolete:
        subprocess.run(["gh", "api", "--method", "DELETE", f"repos/{repo}/actions/artifacts/{artifact['id']}"], check=True)
    print(json.dumps({"removed": len(obsolete), "bytes_removed": sum(a["size_in_bytes"] for a in obsolete)}))
