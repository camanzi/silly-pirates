"""Performance gate hook (see CLAUDE.md -> Workflow -> Performance gate).

Modes (first argument):
  baseline  SessionStart: remember the current state of runtime .cs files, so work that was already
            uncommitted when the session began does not trip the gate.
  reviewed  SubagentStop (matcher: performance-checker): remember the state that was just reviewed.
  stop      Stop: block the end of the turn once if runtime .cs files changed since both the
            baseline and the last review.

State is a fingerprint (hash of `git diff HEAD` on runtime .cs plus the content of untracked runtime
.cs), stored per session under .claude/hooks/state/. Only read-only git commands are used.
Any internal error lets the turn end: a broken gate must never trap the session.
"""
import hashlib
import json
import os
import subprocess
import sys

RUNTIME_DIR = "Assets/Scripts/Runtime"
REVIEWER = "performance-checker"


def project_dir():
    return os.environ.get("CLAUDE_PROJECT_DIR") or os.getcwd()


def git(root, *args):
    return subprocess.run(
        ["git", "-c", "core.quotepath=false", *args],
        cwd=root, capture_output=True, check=True,
    ).stdout


def snapshot(root):
    """Return (fingerprint, changed runtime .cs files) relative to HEAD."""
    spec = RUNTIME_DIR + "/*.cs"
    diff = git(root, "diff", "HEAD", "--", spec)
    changed = git(root, "diff", "--name-only", "HEAD", "--", spec).decode("utf-8").split()
    untracked = [p for p in git(root, "ls-files", "--others", "--exclude-standard", "--", spec)
                 .decode("utf-8").splitlines() if p]
    h = hashlib.sha256(diff)
    for path in sorted(untracked):
        h.update(path.encode("utf-8"))
        try:
            with open(os.path.join(root, path), "rb") as f:
                h.update(f.read())
        except OSError:
            pass
    return h.hexdigest(), sorted(set(changed) | set(untracked))


def state_path(root, session_id):
    folder = os.path.join(root, ".claude", "hooks", "state")
    os.makedirs(folder, exist_ok=True)
    safe = "".join(c for c in (session_id or "default") if c.isalnum() or c in "-_")
    return os.path.join(folder, f"perf-gate-{safe}.json")


def load(path):
    try:
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError):
        return {}


def save(path, state):
    with open(path, "w", encoding="utf-8") as f:
        json.dump(state, f)


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else ""
    try:
        payload = json.loads(sys.stdin.read() or "{}")
    except ValueError:
        payload = {}
    root = project_dir()
    path = state_path(root, payload.get("session_id"))
    state = load(path)
    fingerprint, changed = snapshot(root)

    if mode == "baseline":
        state["baseline"] = fingerprint
        save(path, state)
        return

    if mode == "reviewed":
        agent = payload.get("agent_type")
        if agent and agent != REVIEWER:
            return
        state["reviewed"] = fingerprint
        save(path, state)
        return

    if mode == "stop":
        if "baseline" not in state:
            # Session started before the hook existed: adopt the current state, do not block.
            state["baseline"] = fingerprint
            save(path, state)
            return
        if not changed or fingerprint in (state.get("baseline"), state.get("reviewed")):
            return
        if payload.get("stop_hook_active"):
            return  # one nudge per stop, never a loop
        files = "\n".join(f"  - {p}" for p in changed)
        print(json.dumps({
            "decision": "block",
            "reason": (
                "Performance gate: runtime C# changed since the last @performance-checker review.\n"
                f"Changed runtime files:\n{files}\n"
                "Run @performance-checker on the files you changed (CLAUDE.md -> Workflow -> Performance gate). "
                "If it reports any HIGH, present each one to the user and wait for their decision. "
                "If this stop is legitimate (e.g. a question to the user mid-implementation, or these "
                "changes are not yours and the review is out of scope), say so in one line and stop again."
            ),
        }))


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:  # noqa: BLE001 - never trap the session
        print(json.dumps({"systemMessage": f"perf_review_gate: skipped ({exc})"}))
