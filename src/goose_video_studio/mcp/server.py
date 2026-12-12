"""Single Director-facing MCP surface for Goose Video Studio."""

from __future__ import annotations

from mcp.server.mcpserver import MCPServer

from goose_video_studio.contracts import EditorialIntent, ReelJob, SemanticDAG
from goose_video_studio.jobs import ReelJobStore

mcp = MCPServer("goose-video-studio")
_job_store: ReelJobStore | None = None


def _get_job_store() -> ReelJobStore:
    global _job_store
    if _job_store is None:
        _job_store = ReelJobStore()
    return _job_store


@mcp.tool()
def create_reel_job(folder: str, brief: str, intent: EditorialIntent) -> ReelJob:
    """Create one Reel job from a local source folder and Director-compiled intent."""
    return _get_job_store().create(folder, brief, intent)


@mcp.tool()
def plan_reel(job_id: str, dag: SemanticDAG) -> ReelJob:
    """Replace the current semantic plan while preserving mandatory baseline evidence nodes."""
    return _get_job_store().plan(job_id, dag)


@mcp.tool()
def get_reel_status(job_id: str) -> ReelJob:
    """Return the persisted authoritative compact state for one Reel job."""
    return _get_job_store().get(job_id)


def main() -> None:
    mcp.run()


if __name__ == "__main__":
    main()
