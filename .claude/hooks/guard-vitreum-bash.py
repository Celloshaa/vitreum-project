#!/usr/bin/env python3
"""Vitreum PreToolUse guard for CI-triggering Bash commands.

Evidence from 2026-12-21: 24 pushes / 25 commits in one long session produced
overlapping and micro-iterated hosted verify runs. Before `git push`,
`gh workflow run`, or `gh run rerun`, this guard queries native GitHub Actions
run state and fails closed when a verify.yml run is still queued/in progress.
"""
import json
import os
import re
import shlex
import subprocess
import sys

WORKFLOW = "verify.yml"
DEFAULT_PROJECT_DIR = "/var/lib/developer/repositories/vitreum"
GH_FIELDS = "databaseId,status,conclusion,headBranch,headSha,event,displayTitle,createdAt,url"
GIT_GLOBAL_VALUE_FLAGS = {
    "-C", "-c", "--git-dir", "--work-tree", "--namespace",
    "--super-prefix", "--config-env",
}
GIT_PUSH_VALUE_FLAGS = {
    "-o", "--push-option", "--receive-pack", "--exec", "--repo",
}
GH_GLOBAL_VALUE_FLAGS = {"-R", "--repo", "--hostname"}
GH_RUN_VALUE_FLAGS = {
    "-r", "--ref", "-R", "--repo", "-f", "--raw-field", "-F", "--field",
}


def deny(reason: str) -> None:
    print(json.dumps({
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "permissionDecision": "deny",
            "permissionDecisionReason": reason,
        }
    }, ensure_ascii=False))
    sys.exit(0)


def split_shell_segments(command: str):
    """Split a shell command on operators outside quotes; keep quoted text intact."""
    segments = []
    buf = []
    quote = None
    escaped = False
    i = 0
    n = len(command)
    while i < n:
        ch = command[i]
        if quote:
            buf.append(ch)
            if escaped:
                escaped = False
            elif ch == "\\" and quote == '"':
                escaped = True
            elif ch == quote:
                quote = None
            i += 1
            continue
        if ch in ("'", '"'):
            quote = ch
            buf.append(ch)
            i += 1
            continue
        if ch == "\\":
            buf.append(ch)
            i += 1
            if i < n:
                buf.append(command[i])
                i += 1
            continue
        if ch == "#" and (i == 0 or command[i - 1].isspace()):
            while i < n and command[i] != "\n":
                i += 1
            continue
        if ch in ";\n|&()":
            # Keep shell redirections (2>&1, &>file) inside the segment.
            if ch == "&" and (
                (buf and buf[-1] == ">")
                or (i + 1 < n and command[i + 1] == ">")
            ):
                buf.append(ch)
                i += 1
                continue
            seg = "".join(buf).strip()
            if seg:
                segments.append(seg)
            buf = []
            i += 1
            while i < n and command[i] in ";\n|&()":
                i += 1
            continue
        buf.append(ch)
        i += 1
    seg = "".join(buf).strip()
    if seg:
        segments.append(seg)
    return segments


def tokenize_segment(segment: str):
    try:
        return shlex.split(segment, posix=True)
    except ValueError:
        return segment.split()


def strip_command_prefix(tokens):
    """Strip leading env assignments and common transparent wrappers."""
    i = 0
    while i < len(tokens):
        tok = tokens[i]
        if re.match(r"^[A-Za-z_][A-Za-z0-9_]*=", tok):
            i += 1
            continue
        base = os.path.basename(tok)
        if base in ("command", "time", "nohup"):
            i += 1
            continue
        if base == "env":
            i += 1
            while i < len(tokens) and (
                tokens[i].startswith("-")
                or re.match(r"^[A-Za-z_][A-Za-z0-9_]*=", tokens[i])
            ):
                i += 1
            continue
        break
    return tokens[i:]


def resolve_path(cwd: str, path: str) -> str:
    path = os.path.expanduser(path)
    if not os.path.isabs(path):
        path = os.path.join(cwd, path)
    return os.path.realpath(path)


def git_output(args, timeout=5):
    try:
        res = subprocess.run(
            ["git"] + args,
            capture_output=True,
            text=True,
            timeout=timeout,
        )
    except Exception:
        return None
    if res.returncode != 0:
        return None
    return res.stdout.strip()


def git_toplevel(cwd: str):
    return git_output(["-C", cwd, "rev-parse", "--show-toplevel"])


def current_branch(repo: str):
    out = git_output(["-C", repo, "symbolic-ref", "--quiet", "--short", "HEAD"])
    if out:
        return out
    out = git_output(["-C", repo, "rev-parse", "--abbrev-ref", "HEAD"])
    if out and out != "HEAD":
        return out
    return None


def branch_from_refspec(refspec: str, current):
    ref = refspec[1:] if refspec.startswith("+") else refspec
    if not ref:
        return None
    if ":" in ref:
        _, dst = ref.split(":", 1)
        target = dst
    else:
        target = ref
    if not target:
        return current if current else "__UNKNOWN__"
    if target in ("HEAD", "@"):
        return current if current else "__UNKNOWN__"
    if target.startswith("refs/heads/"):
        return target[len("refs/heads/"):]
    if target.startswith("refs/"):
        return "__UNKNOWN__"
    return target


def parse_git_push(tokens, cwd):
    """Return (repo_dir, branches) when tokens are a non-dry-run git push."""
    i = 1
    repo_dir = cwd
    subcommand = None
    while i < len(tokens):
        tok = tokens[i]
        if tok in GIT_GLOBAL_VALUE_FLAGS:
            if tok == "-C" and i + 1 < len(tokens):
                repo_dir = resolve_path(cwd, tokens[i + 1])
            i += 2
            continue
        if tok.startswith("-"):
            i += 1
            continue
        subcommand = tok
        args = tokens[i + 1:]
        break
    if subcommand != "push":
        return None

    positionals = []
    dry_run = False
    all_refs = False
    j = 0
    while j < len(args):
        arg = args[j]
        if arg == "--":
            positionals.extend(args[j + 1:])
            break
        if re.match(r"^(?:\d*[<>]|&>)", arg):
            if arg in (">", ">>", "<", "<<", "2>", "2>>", "1>", "1>>", "&>", "&>>") and j + 1 < len(args):
                j += 2
            else:
                j += 1
            continue
        if arg in ("--dry-run", "-n"):
            dry_run = True
            j += 1
            continue
        if arg in ("--all", "--mirror", "--branches"):
            all_refs = True
            j += 1
            continue
        if arg in GIT_PUSH_VALUE_FLAGS:
            j += 2
            continue
        if arg.startswith("--") and "=" in arg:
            j += 1
            continue
        if arg.startswith("-"):
            j += 1
            continue
        positionals.append(arg)
        j += 1
    if dry_run:
        return None

    if all_refs:
        return repo_dir, None
    refspecs = positionals[1:] if len(positionals) >= 2 else []
    if not refspecs:
        cur = current_branch(repo_dir)
        return repo_dir, ([cur] if cur else None)

    cur = current_branch(repo_dir)
    branches = []
    unknown = False
    for refspec in refspecs:
        branch = branch_from_refspec(refspec, cur)
        if not branch or branch == "__UNKNOWN__":
            unknown = True
        else:
            branches.append(branch)
    if unknown:
        return repo_dir, None
    return repo_dir, sorted(set(branches)) or None


def parse_gh_trigger(tokens, cwd):
    """Return (repo_cwd, branches_or_None) for workflow dispatch/rerun triggers."""
    i = 1
    while i < len(tokens):
        tok = tokens[i]
        if tok in GH_GLOBAL_VALUE_FLAGS:
            i += 2
            continue
        if tok.startswith("-"):
            i += 1
            continue
        break
    if i >= len(tokens):
        return None
    sub = tokens[i]
    rest = tokens[i + 1:]

    if sub == "workflow" and rest and rest[0] == "run":
        args = rest[1:]
        ref = None
        j = 0
        while j < len(args):
            arg = args[j]
            if arg in ("-r", "--ref"):
                if j + 1 < len(args):
                    ref = args[j + 1]
                j += 2
                continue
            if arg.startswith("--ref="):
                ref = arg.split("=", 1)[1]
                j += 1
                continue
            if arg in GH_RUN_VALUE_FLAGS:
                j += 2
                continue
            if arg.startswith("-"):
                j += 1
                continue
            j += 1
        if not ref:
            return cwd, None
        ref = ref[len("refs/heads/"):] if ref.startswith("refs/heads/") else ref
        return cwd, [ref]

    if sub == "run" and rest and rest[0] in ("rerun", "rerun-failed"):
        return cwd, None
    return None


def active_runs(repo_root: str, branches):
    cmd = [
        "gh", "run", "list",
        "--workflow", WORKFLOW,
        "--limit", "20",
        "--json", GH_FIELDS,
    ]
    if branches and len(branches) == 1:
        cmd.extend(["--branch", branches[0]])
    try:
        res = subprocess.run(
            cmd,
            cwd=repo_root,
            capture_output=True,
            text=True,
            timeout=12,
        )
    except FileNotFoundError as exc:
        raise RuntimeError("`gh` CLI is not available") from exc
    except subprocess.TimeoutExpired as exc:
        raise RuntimeError("`gh run list` timed out after 12s") from exc
    except Exception as exc:
        raise RuntimeError(f"`gh run list` failed: {type(exc).__name__}") from exc
    if res.returncode != 0:
        raise RuntimeError(f"`gh run list` exited {res.returncode}")
    try:
        runs = json.loads(res.stdout or "[]")
    except Exception as exc:
        raise RuntimeError("`gh run list` returned invalid JSON") from exc
    if not isinstance(runs, list):
        raise RuntimeError("`gh run list` returned an unexpected payload")
    active = []
    for run in runs:
        if not isinstance(run, dict):
            continue
        status = str(run.get("status") or "").lower()
        if status and status != "completed":
            if branches is not None and run.get("headBranch") not in branches:
                continue
            active.append(run)
    return active


def format_active(active):
    parts = []
    for run in active[:3]:
        parts.append(
            f"run {run.get('databaseId', '?')} status={run.get('status', '?')} "
            f"branch={run.get('headBranch', '?')} url={run.get('url', '?')}"
        )
    return "; ".join(parts)


def guard_local_iteration(tokens, cwd):
    """Only the fixed launcher may compile/restore or run focused development tests.

    Applies to the native Bash-shaped hook event. This is a
    command guard, not a sandbox for arbitrary interpreted code.
    """
    base = os.path.basename(tokens[0])
    args = tokens[1:]
    launcher = os.path.join(DEFAULT_PROJECT_DIR, 'ops/development/local-loop.py')
    script_index = next((i for i, a in enumerate(args) if resolve_path(cwd, a) == launcher), None)
    if base in ('python', 'python3') and script_index is not None:
        plain = len(args) == 2 and args[1] in ('prepare', 'start', 'stop', 'status', 'clean')
        configured = (len(args) == 4 and args[1:3] == ['start', '--env-file']
                      and os.path.isabs(args[3]))
        tail = args[6:]
        if tail and tail[-1] == '--restore':
            tail = tail[:-1]
        method = not tail or (len(tail) == 2 and tail[0] == '--method'
                             and re.fullmatch(r'[A-Za-z_]\w*', tail[1]))
        focused = (len(args) in (6, 7, 8, 9) and args[1:3] == ['test', '--project']
                   and args[4] == '--class'
                   and method
                   and resolve_path(cwd, args[3]).startswith(DEFAULT_PROJECT_DIR + '/backend/tests/')
                   and args[3].endswith('.csproj')
                   and re.fullmatch(r'[A-Za-z_][\w]*(?:\.[A-Za-z_][\w]*)+', args[5]))
        if script_index != 0 or not (plain or configured or focused):
            deny('Use local-loop.py prepare|start|stop|status|clean, start --env-file /private/path, or test --project backend/tests/...csproj --class Exact.Class [--method ExactMethod] [--restore]; internal modes require the managed unit.')
        return
    if os.path.commonpath((os.path.realpath(cwd), DEFAULT_PROJECT_DIR)) != DEFAULT_PROJECT_DIR:
        return
    forbidden = False
    if base in ('dotnet', 'dotnet-watch'):
        forbidden = base == 'dotnet-watch' or any(a in ('watch', 'run', 'build', 'test', 'restore', 'publish', 'pack', 'msbuild') for a in args)
        # Native help/version inspection does not compile or start a watcher.
        if (len(args) == 1 and args[0] in ('--help', '-h', '-?', '--version', '--info', '--list-sdks', '--list-runtimes')) or (
                len(args) == 2 and args[0] in ('watch', 'run', 'restore') and args[1] in ('--help', '-h', '-?')):
            forbidden = False
    elif base in ('npm', 'pnpm', 'yarn', 'bun', 'npx', 'vite', 'vitest'):
        forbidden = base in ('npx', 'vite', 'vitest') or any(
            a in ('ci', 'install', 'add', 'exec', 'dlx', 'run', 'run-script', 'dev', 'start', 'serve', 'preview',
                  'build', 'test', 'typecheck', 'verify', 'pack', 'publish') for a in args)
    elif base in ('node', 'nodejs'):
        forbidden = any(os.path.basename(a) in ('npm-cli.js', 'npx-cli.js', 'vite.js', 'vitest.mjs') for a in args)
    if forbidden:
        deny('Canonical gates remain hosted-only. Use the bounded local-loop.py launcher for source observation '
             'or focused development tests: test --project backend/tests/...csproj --class Exact.Class [--restore].')


def main() -> None:
    try:
        data = json.load(sys.stdin)
    except Exception:
        sys.exit(0)
    if data.get("tool_name") != "Bash":
        sys.exit(0)
    tool_input = data.get("tool_input") or {}
    command = tool_input.get("command") or ""
    if not isinstance(command, str) or not command.strip():
        sys.exit(0)

    cwd = os.path.realpath(data.get("cwd") or os.getcwd())
    fallback_repo = os.path.realpath(
        os.environ.get("CLAUDE_PROJECT_DIR") or DEFAULT_PROJECT_DIR
    )

    effective_cwd = cwd
    triggers = []
    for segment in split_shell_segments(command):
        tokens = strip_command_prefix(tokenize_segment(segment))
        if not tokens:
            continue
        cmd_base = os.path.basename(tokens[0])
        if cmd_base == "cd":
            if len(tokens) > 1:
                effective_cwd = resolve_path(effective_cwd, tokens[1])
            continue
        guard_local_iteration(tokens, effective_cwd)
        if cmd_base == "git":
            trigger = parse_git_push(tokens, effective_cwd)
            if trigger:
                triggers.append(trigger)
            continue
        if cmd_base == "gh":
            trigger = parse_gh_trigger(tokens, effective_cwd)
            if trigger:
                triggers.append(trigger)
            continue

    if not triggers:
        sys.exit(0)

    checked = set()
    for trigger_cwd, branches in triggers:
        repo_root = git_toplevel(trigger_cwd)
        if not repo_root:
            repo_root = fallback_repo
        repo_root = os.path.realpath(repo_root)
        workflow_path = os.path.join(repo_root, ".github", "workflows", WORKFLOW)
        if not os.path.isfile(workflow_path):
            continue
        branch_key = tuple(branches) if branches is not None else None
        key = (repo_root, branch_key)
        if key in checked:
            continue
        checked.add(key)
        try:
            active = active_runs(repo_root, branches)
        except RuntimeError as exc:
            deny(
                "Refusing CI-triggering command because active GitHub Actions state could not "
                f"be verified ({exc}). Check `gh auth status`/network, then retry. Never stack "
                "pushes/dispatches while CI state is unknown."
            )
        if active:
            wait_guidance = (
                "one exec_command running `gh run watch <run-id> --exit-status`; "
                "if it yields, wait on the same session handle until completion. "
                if "turn_id" in data else
                "ONE background Bash running `gh run watch <run-id> --exit-status` "
                "(run_in_background=true), then wait for its notification. "
            )
            deny(
                "Blocked overlapping CI trigger: verify.yml is still active "
                f"({format_active(active)}). Wait with {wait_guidance}"
                "Do not push/dispatch/rerun "
                "overlapping runs. After a failure, gather a complete evidence bundle, fix "
                "all demonstrated failures together, then push the complete change."
            )

    sys.exit(0)


if __name__ == "__main__":
    main()
