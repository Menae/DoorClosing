"""WORK-008: run the implementer (Codex CLI, `codex exec`) non-interactively for the Opus leader.

Each run stores the exact prompt, JSONL events, structured report, git/Unity state, usage and a
machine-checked summary.json under artifacts/orchestra/<task>/<UTC stamp>/ so the leader and the
independent reviewer can audit it. Standard library only.
"""
import argparse
import datetime as dt
import fnmatch
import glob
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
RUNS = ROOT / "artifacts" / "orchestra"
LOCK = RUNS / ".sol.lock"
LEADER_DIRS = ("briefs", "reviews")  # artifacts/orchestra/* the leader may write while Sol runs
DEFAULT_MODEL = "gpt-6.2-sol"  # WORK-008: Sol xhigh by default
HARD_MODEL = "gpt-6.2-astra"  # only when Sol cannot get through a hard problem
DEFAULT_EFFORT = "xhigh"
CLI_TIMEOUT_MIN = 90
# Server-side saturation is transient: resume the same session instead of switching models.
CAPACITY_MARKERS = ("at capacity", "overloaded", "rate limit", "try again later")
# An account limit does not clear in minutes: stop and report instead of retrying.
USAGE_LIMIT_MARKERS = ("usage limit", "hit your limit", "quota")
# The user's Codex config enables a question tool; an unattended exec run has nobody to answer it.
NO_USER_INPUT = ["-c", "features.default_mode_request_user_input=false"]
RESUME_AFTER_CAPACITY = (
    "前のターンはモデルの容量不足（サーバー側）で中断した。作業状態とファイルを確認し直し、"
    "同じタスクを続けて完了させ、最後に指定スキーマのJSONだけで報告すること。")
UNITY_PY = ROOT / "tools" / "unity-agent" / ".venv" / "Scripts" / "python.exe"
UNITY_CLIENT = ROOT / "tools" / "unity-agent" / "client.py"
FULL_REVIEW_PREFIXES = ("Assets/", "ProjectSettings/", "Packages/")
# WORK-008: the independent review is for changes to state progression, input and saving (plus settings).
CRITICAL_GLOBS = ("Assets/_Scripts/Beats/*", "Assets/_Scripts/Player/*", "Assets/_Scripts/Core/*Save*",
                  "Assets/_Scripts/Core/*Persistence*", "Assets/_Scripts/Core/*Campaign*",
                  "Assets/_Scripts/Core/DemoSession.cs", "Assets/_Scripts/Elevator/ElevatorController.cs",
                  "Assets/*.inputactions", "ProjectSettings/*", "Packages/*")
CONTRACT_PROTECTED = ("docs/PROJECT_STATUS.md", "docs/DECISIONS.md")  # Sol must not edit these
RULE_PATHS = (".claude/", "tools/orchestra/", "AGENTS.md")  # the hook, contract and agent rules themselves
TEXT_SUFFIXES = (".cs", ".md", ".json", ".txt", ".py", ".ps1", ".shader", ".hlsl", ".cginc", ".asmdef", ".uss", ".uxml")
# codex reports config notices as error items; they are not failures of Sol's work.
BENIGN_NOTICES = ("Codex is ignoring", "Under-development features enabled")


def now_iso():
    return dt.datetime.now(dt.timezone.utc).isoformat()


def codex_bin(name):
    # The desktop app installs its tools under hash folders that change on update.
    pattern = os.path.join(os.environ.get("LOCALAPPDATA", ""), "OpenAI", "Codex", "bin", "*", name)
    candidates = [Path(p) for p in glob.glob(pattern)]
    return max(candidates, key=lambda p: p.stat().st_mtime) if candidates else None


def find_codex():
    override = os.environ.get("CODEX_CLI_PATH")
    if override and Path(override).is_file():
        return Path(override)
    found = codex_bin("codex.exe")
    if not found:
        raise SystemExit("codex.exe not found. Install/update the Codex desktop app or set CODEX_CLI_PATH.")
    return found


def child_env():
    """Sol's shells inherit this env; the app ships rg.exe in a different bin folder than codex.exe."""
    env = os.environ.copy()
    rg = shutil.which("rg")
    if not rg:
        found = codex_bin("rg.exe")
        if found:
            env["PATH"] = str(found.parent) + os.pathsep + env.get("PATH", "")
            rg = str(found)
    return env, rg


def git(*args):
    result = subprocess.run(["git", *args], cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
    return result.stdout.rstrip("\n")  # keep porcelain's leading status column


def status_entries():
    raw = subprocess.run(["git", "status", "--porcelain=v1", "-z", "-uall"], cwd=ROOT,
                         capture_output=True).stdout.decode("utf-8", errors="replace")
    parts, entries, i = raw.split("\0"), [], 0
    while i < len(parts):
        part = parts[i]
        i += 1
        if not part:
            continue
        entries.append((part[:2], part[3:]))
        if part[0] in "RC" or part[1] in "RC":
            if i < len(parts) and parts[i]:
                entries.append((part[:2], parts[i]))  # the rename/copy source changed too
            i += 1
    return entries


def file_hash(rel):
    path = ROOT / rel
    try:
        return hashlib.sha1(path.read_bytes()).hexdigest() if path.is_file() else None
    except OSError:
        return None


def git_state():
    entries = status_entries()
    return {
        "head": git("rev-parse", "HEAD"),
        "status": git("status", "--porcelain=v1", "-uall").splitlines(),
        "staged": git("diff", "--cached", "--name-only").splitlines(),
        # content hashes of already-dirty paths, so the summary can tell this run's edits apart
        "dirty": {path: file_hash(path) for _, path in entries},
    }


def require_clean(allow_dirty, what):
    entries = status_entries()
    if entries and not allow_dirty:
        listing = "\n".join(f"  {xy} {path}" for xy, path in entries[:20])
        raise SystemExit(
            f"The working tree has changes, so {what} could not be attributed to Sol alone:\n{listing}\n"
            "Commit or set them aside first (ask the user about edits that are not yours), or pass --allow-dirty "
            "for a follow-up on this task's own uncommitted changes.")


# ---- Unity Editor state (MCP via the pinned client) ----

def unity_client(*args, timeout=180):
    if not UNITY_PY.is_file():
        raise RuntimeError("tools/unity-agent/.venv is missing; run tools/UnityAgent.ps1 Setup.")
    result = subprocess.run([str(UNITY_PY), str(UNITY_CLIENT), *args], cwd=ROOT, capture_output=True,
                            text=True, encoding="utf-8", errors="replace", timeout=timeout)
    if result.returncode:
        raise RuntimeError((result.stderr or result.stdout).strip()[-400:] or f"client exit {result.returncode}")
    return json.loads(result.stdout)


def mcp_data(result):
    value = result.get("structuredContent")
    if value is None:
        for block in result.get("contents", result.get("content", [])):
            if "text" in block:
                value = json.loads(block["text"])
                break
    if isinstance(value, dict) and "result" in value:
        value = value["result"]
    if isinstance(value, dict) and value.get("success") is False:
        raise RuntimeError(json.dumps(value, ensure_ascii=False)[:400])
    return value.get("data", value) if isinstance(value, dict) else value


def unity_state(launch):
    """Editor facts the next task depends on; `error` is set when Unity could not be read."""
    state = {"checked_utc": now_iso()}
    try:
        if launch:
            started = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                                      str(ROOT / "tools" / "UnityAgent.ps1"), "Launch"], cwd=ROOT,
                                     capture_output=True, text=True, errors="replace", timeout=1000)
            state["launch"] = (started.stdout + started.stderr).strip()[-600:]
            if started.returncode:
                raise RuntimeError(f"UnityAgent.ps1 Launch failed: {state['launch'][-300:]}")
        instances = mcp_data(unity_client("resource", "mcpforunity://instances")) or {}
        instance = info = None
        for candidate in instances.get("instances", []):
            if candidate.get("name") != ROOT.name:
                continue
            data = mcp_data(unity_client("--instance", candidate["id"], "resource", "mcpforunity://project/info"))
            if Path(data["projectRoot"]).resolve() == ROOT.resolve():
                instance, info = candidate["id"], data
                break
        if not instance:
            raise RuntimeError("No MCP instance reports this projectRoot.")
        editor = mcp_data(unity_client("--instance", instance, "resource", "mcpforunity://editor/state"))
        scene = mcp_data(unity_client("--instance", instance, "call", "manage_scene",
                                      "--arguments", json.dumps({"action": "get_active"})))
        counts = {}
        for kind in ("error", "warning"):
            entries = mcp_data(unity_client("--instance", instance, "call", "read_console", "--arguments",
                                            json.dumps({"action": "get", "types": [kind], "count": 200,
                                                        "format": "plain"})))
            counts[kind] = len(entries) if isinstance(entries, list) else None
        state.update(
            instance=instance, build_target=info.get("platform"), unity_version=info.get("unityVersion"),
            is_playing=editor["editor"]["play_mode"]["is_playing"],
            is_compiling=editor["compilation"]["is_compiling"],
            ready_for_tools=editor["advice"]["ready_for_tools"], blocking=editor["advice"]["blocking_reasons"],
            state_age_ms=(editor.get("staleness") or {}).get("age_ms"),
            active_scene=scene.get("path"), scene_dirty=scene.get("isDirty"),
            console_errors=counts["error"], console_warnings=counts["warning"])
    except Exception as error:  # any unexpected reply means Unity could not be read
        state["error"] = f"{type(error).__name__}: {error}"[:400]
    return state


def unity_preflight():
    print("[sol] checking Unity (Launch + editor state)...", flush=True)
    state = unity_state(launch=True)
    problems = []
    if state.get("error"):
        problems.append(f"Unity could not be read: {state['error']}")
    else:
        if state["is_playing"]:
            problems.append("the Editor is in Play Mode")
        if state["scene_dirty"]:
            problems.append(f"{state['active_scene']} has unsaved changes (ask the user before saving or discarding)")
        # 'stale_status' only means the Editor has not ticked recently (idle in the background); tool calls
        # such as the scene and Console reads above still answer, so it is noted rather than refused.
        busy = [reason for reason in state["blocking"] if reason != "stale_status"]
        if state["is_compiling"] or busy:
            problems.append(f"the Editor is busy ({busy or 'compiling'}); retry shortly")
        elif not state["ready_for_tools"]:
            print(f"[sol] note: Unity reports {state['blocking']}; its scene and Console reads answered.", flush=True)
    if problems:
        raise SystemExit("Unity is not ready for Sol: " + "; ".join(problems) + ".")
    if state["console_errors"]:
        print(f"[sol] note: the Console already has {state['console_errors']} error(s) before the run.", flush=True)
    return state


# ---- locking ----

UNKNOWN = "unknown"  # the process table could not be read: never treat that as "not running"


def process_info(pid):
    """Name, command line and start time (unix seconds) of a live process; None if it is gone; UNKNOWN on failure."""
    script = ("$ErrorActionPreference='Stop'; [Console]::OutputEncoding=[Text.Encoding]::UTF8; "
              f"$p = Get-CimInstance Win32_Process -Filter 'ProcessId={int(pid)}'; if ($p) {{ "
              "[pscustomobject]@{name=$p.Name; cmd=$p.CommandLine; "
              "created=([DateTimeOffset]$p.CreationDate).ToUnixTimeSeconds()} | ConvertTo-Json -Compress }")
    try:
        result = subprocess.run(["powershell", "-NoProfile", "-Command", script], capture_output=True, text=True,
                                encoding="utf-8", errors="replace", timeout=60)
    except (OSError, subprocess.TimeoutExpired):
        return UNKNOWN
    out = result.stdout.strip()
    if result.returncode != 0 or (not out and result.stderr.strip()):
        return UNKNOWN
    try:
        return json.loads(out) if out else None
    except json.JSONDecodeError:
        return UNKNOWN


def is_run_process(pid, kind, since):
    """True only for the sol.py / codex exec process that wrote the lock (not a later process reusing the PID);
    UNKNOWN when the process table could not be read."""
    info = process_info(pid) if pid else None
    if info == UNKNOWN:
        return UNKNOWN
    if not info:
        return False
    if since and isinstance(info.get("created"), int) and info["created"] > since + 5:
        return False  # started after the lock was last written: the PID was reused
    name, cmd = (info.get("name") or "").lower(), (info.get("cmd") or "").lower()
    if kind == "python":
        return name.startswith("python") and "sol.py" in cmd
    return name.startswith("codex") and " exec" in cmd and "report.schema.json" in cmd


def lock_pids(holder):
    python = re.search(r"(?<![a-z_])pid=(\d+)", holder)
    codex = re.search(r"codex_pid=(\d+)", holder)
    return (int(python.group(1)) if python else None), (int(codex.group(1)) if codex else None)


def lock_mtime():
    try:
        return LOCK.stat().st_mtime
    except OSError:
        return None


def holder_alive(holder):
    python, codex = lock_pids(holder)
    since = lock_mtime()
    states = [is_run_process(codex, "codex", since), is_run_process(python, "python", since)]
    if True in states:
        return True
    return UNKNOWN if UNKNOWN in states else False


def acquire_lock(run_dir):
    RUNS.mkdir(parents=True, exist_ok=True)
    token = f"pid={os.getpid()} run={run_dir}"
    for _ in range(3):
        try:
            handle = os.open(LOCK, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
            break
        except FileExistsError:
            try:
                holder = LOCK.read_text(encoding="utf-8").strip()
            except FileNotFoundError:
                continue  # released meanwhile
            if not holder and time.time() - (lock_mtime() or 0) < 60:
                raise SystemExit(f"Another Sol run is taking {LOCK} right now; retry in a minute.")
            alive = holder_alive(holder) if holder else False
            if alive == UNKNOWN:
                raise SystemExit(f"{LOCK} is held ({holder}) and the process table could not be read; check "
                                 "those PIDs by hand before removing it.")
            if alive:
                raise SystemExit(f"Another Sol run holds {LOCK}: {holder}. Wait for it, or end it with "
                                 "`python tools/orchestra/sol.py stop`.")
            try:
                if LOCK.read_text(encoding="utf-8").strip() != holder:
                    continue  # someone replaced it while we checked; look again
            except FileNotFoundError:
                continue
            # Neither the sol.py nor the codex process of that run is alive: a crashed or killed run left it.
            print(f"[sol] removing a stale lock (no live sol.py/codex process of that run): {holder}", flush=True)
            LOCK.unlink(missing_ok=True)
    else:
        raise SystemExit(f"Could not take {LOCK}; another run started at the same moment.")
    with os.fdopen(handle, "w", encoding="utf-8") as lock:
        lock.write(token + "\n")
    return token


def note_codex_pid(token, pid):
    LOCK.write_text(f"{token} codex_pid={pid}\n", encoding="utf-8")


def release_lock(token):
    try:
        if LOCK.read_text(encoding="utf-8").startswith(token):
            LOCK.unlink()
    except FileNotFoundError:
        pass


def ignored_writes(since, run_dir):
    """Files under artifacts/ touched during the run; git status cannot see ignored paths."""
    root = ROOT / "artifacts"
    leader = {RUNS / name for name in LEADER_DIRS}
    touched = []
    for current, dirs, files in os.walk(root):
        here = Path(current)
        if here == root:
            # cache/ and server/ are written by uv and the leader's MCP server, not by Sol.
            dirs[:] = [d for d in dirs if d not in ("cache", "server")]
        if here == RUNS:
            dirs[:] = [d for d in dirs if RUNS / d not in leader]
        if here == run_dir or run_dir in here.parents:
            continue
        for name in files:
            path = here / name
            try:
                if path != LOCK and path.stat().st_mtime >= since:
                    touched.append(path.relative_to(ROOT).as_posix())
            except OSError:
                continue  # removed while scanning
    return sorted(touched)[:500]


# ---- run summary (mechanical checks the reviewer reads first) ----

def clip(text, limit):
    text = str(text or "")
    return text if len(text) <= limit else text[:limit] + "…"


def step_failures(log_path):
    failures = []
    if not log_path.exists():
        return failures
    for line in open(log_path, encoding="utf-8", errors="replace"):
        try:
            record = json.loads(line)
        except json.JSONDecodeError:
            continue
        if record.get("type") == "item.completed":
            item = record.get("item") or {}
            kind = item.get("type")
        else:
            continue
        code = item.get("exitCode", item.get("exit_code"))
        if kind in ("command_execution", "commandExecution") and code not in (0, None):
            command = re.sub(r'^"?[^"]*powershell\.exe"?\s+-Command\s+', "", str(item.get("command") or ""))
            failures.append({"kind": "command", "exit": code, "command": clip(command, 200),
                             "output": clip(item.get("aggregated_output") or item.get("aggregatedOutput"), 300)})
        elif kind in ("mcp_tool_call", "mcpToolCall") and (item.get("error") or item.get("status") == "failed"):
            failures.append({"kind": "mcp", "tool": f"{item.get('server')}.{item.get('tool')}",
                             "error": clip(json.dumps(item.get("error"), ensure_ascii=False), 300)})
        elif kind == "error":
            if not str(item.get("message") or "").startswith(BENIGN_NOTICES):
                failures.append({"kind": "error", "message": clip(item.get("message"), 300)})
        elif item.get("status") == "failed":
            failures.append({"kind": kind, "status": "failed"})
    return failures[:40]


def cli_usage(events):
    turns, total = 0, {}
    if events.exists():
        for line in open(events, encoding="utf-8", errors="replace"):
            try:
                event = json.loads(line)
            except json.JSONDecodeError:
                continue
            if event.get("type") == "turn.completed" and isinstance(event.get("usage"), dict):
                turns += 1
                for key, value in event["usage"].items():
                    if isinstance(value, (int, float)):
                        total[key] = total.get(key, 0) + value
    return {"turns": turns, "total": total}


def normalize(path):
    text = str(path).replace("\\", "/")
    root = ROOT.as_posix().rstrip("/") + "/"
    if text.lower().startswith(root.lower()):
        return text[len(root):]
    while text.startswith("./"):  # a prefix, not a character set: keep .claude/, .gitignore and ../
        text = text[2:]
    return text


def guid_of(text):
    found = re.search(r"^guid:\s*(\w+)", text or "", re.M)
    return found.group(1) if found else None


def base_text(base, rel):
    old = subprocess.run(["git", "show", f"{base}:{rel}"], cwd=ROOT, capture_output=True,
                         text=True, encoding="utf-8", errors="replace")
    return old.stdout if old.returncode == 0 else None


def diff_check(base, touched):
    """`git diff --check` limited to this run's files, plus a whitespace/conflict scan of new text files."""
    raw = subprocess.run(["git", "diff", "--check", base], cwd=ROOT, capture_output=True).stdout
    wanted, keep, found = set(touched), False, []
    for line in raw.decode("utf-8", errors="replace").splitlines():
        located = re.match(r"^(.+?):(\d+): ", line)
        if located:
            keep = located.group(1) in wanted
        if keep:
            found.append(line)
    untracked = {path for xy, path in status_entries() if xy == "??"}  # -z keeps non-ASCII names unquoted
    for rel in touched:
        if rel not in untracked or not rel.lower().endswith(TEXT_SUFFIXES):
            continue  # Unity YAML is written by the Editor; git's own check covers tracked files
        try:
            data = (ROOT / rel).read_bytes()
        except OSError:
            continue
        if len(data) > 1_000_000 or b"\0" in data:
            continue
        for number, text in enumerate(data.decode("utf-8", errors="replace").splitlines(), 1):
            if text != text.rstrip(" \t"):
                found.append(f"{rel}:{number}: trailing whitespace (new file)")
            elif text.startswith(("<<<<<<< ", ">>>>>>> ")) or text == "=======":
                found.append(f"{rel}:{number}: conflict marker (new file)")
    return found[:40]


def meta_issues(touched, base):
    issues, current_guids, removed_guids = set(), set(), {}
    for rel in touched:
        if not rel.startswith("Assets/"):
            continue
        exists = (ROOT / rel).exists()
        if rel.endswith(".meta"):
            asset = rel[:-5]
            if exists and not (ROOT / asset).exists():
                issues.add(f"{rel}: .meta without its asset")
            if not exists and (ROOT / asset).exists():
                issues.add(f"{rel}: .meta removed but the asset remains")
            was = guid_of(base_text(base, rel))
            if exists:
                now = guid_of((ROOT / rel).read_text(encoding="utf-8", errors="replace"))
                current_guids.add(now)
                if was and now and was != now:
                    issues.add(f"{rel}: GUID changed {was} -> {now}")
            elif was:
                removed_guids[was] = rel
        else:
            if exists and not (ROOT / f"{rel}.meta").exists():
                issues.add(f"{rel}: asset without .meta")
            if not exists and (ROOT / f"{rel}.meta").exists():
                issues.add(f"{rel}: asset removed but .meta remains")
        if exists:
            parent = Path(rel).parent
            while parent.as_posix() not in ("Assets", "."):
                if not (ROOT / f"{parent.as_posix()}.meta").exists():
                    issues.add(f"{parent.as_posix()}/: folder without .meta")
                parent = parent.parent
    for guid, rel in removed_guids.items():
        if guid not in current_guids:  # a move that kept the .meta would carry the GUID to the new path
            issues.add(f"{rel}: GUID {guid} no longer exists; if the asset was moved, its references are lost")
    return sorted(issues)


def summarize(run_dir, meta, log_path, report):
    before, after = meta["git_before"], meta["git_after"]
    current = {path: xy for xy, path in status_entries()}
    touched = {p for p in current if before.get("dirty", {}).get(p, "<clean>") != file_hash(p)}
    touched |= {p for p in before.get("dirty", {}) if p not in current}  # reverted to clean during the run
    touched = sorted(touched)
    scope = meta.get("scope") or []
    out_of_scope = [p for p in touched if scope and not any(fnmatch.fnmatchcase(p, pat) for pat in scope)]
    reported = {normalize(f.get("path", "")) for f in (report or {}).get("changed_files", [])}
    ignored = set(meta.get("ignored_writes", []))
    unreported = sorted(set(touched) - reported)
    phantom = sorted(reported - set(touched) - ignored)
    head_changed = after["head"] != before["head"]
    flags = []
    unity_before, unity_after = meta.get("unity_before") or {}, meta.get("unity_after")
    if unity_after:
        if unity_after.get("error"):
            flags.append(f"Unity unreadable after the run: {unity_after['error']}")
        else:
            if unity_after.get("is_playing"):
                flags.append("Editor left in Play Mode")
            if unity_after.get("scene_dirty"):
                flags.append(f"{unity_after.get('active_scene')} left with unsaved changes")
            if (unity_after.get("console_errors") or 0) > (unity_before.get("console_errors") or 0):
                flags.append(f"Console errors rose to {unity_after.get('console_errors')}")
    issues = meta_issues(touched, before["head"])
    unity_paths = [p for p in touched if p.startswith(FULL_REVIEW_PREFIXES) or p.endswith((".cs", ".asmdef", ".unity", ".prefab"))]
    critical = [p for p in touched if any(fnmatch.fnmatchcase(p, pat) for pat in CRITICAL_GLOBS)]
    reasons = []
    for label, bad in (
            ("touches state progression, input, saving or project settings", critical),
            ("edits PROJECT_STATUS/DECISIONS (forbidden by the contract)", [p for p in touched if p in CONTRACT_PROTECTED]),
            ("touches the hook, contract or agent rules", [p for p in touched if p.startswith(RULE_PATHS)]),
            ("head changed (Sol committed?)", head_changed), ("staged files", after["staged"]),
            ("no --scope was declared", touched and not scope), ("out-of-scope files", out_of_scope),
            ("changes differ from the report", unreported or phantom), (".meta/GUID issues", issues),
            ("Unity flags", flags), ("Unity state was not checked (--unity)", unity_paths and not meta.get("unity_before")),
            ("report missing or not completed", (report or {}).get("status") != "completed")):
        if bad:
            reasons.append(label)
    summary = {
        "task": meta["task"], "route": meta.get("route", "cli"), "effort": meta.get("effort"),
        "duration_sec": meta.get("duration_sec"), "usage": meta.get("usage"),
        "report_status": meta.get("report_status"),
        "report_unverified": (report or {}).get("unverified"),
        "questions_for_leader": (report or {}).get("questions_for_leader"),
        "touched": touched, "scope": scope, "out_of_scope": out_of_scope,
        "unreported_changes": unreported, "reported_but_unchanged": phantom,
        "head_changed": head_changed, "staged": after["staged"],
        "meta_issues": issues, "diff_check": diff_check(before["head"], touched) if touched else [],
        "ignored_writes": {"count": len(ignored), "sample": sorted(ignored)[:20]},
        "failed_steps": step_failures(log_path),
        "unity_before": meta.get("unity_before"), "unity_after": unity_after, "unity_flags": flags,
        "suggested_review": "full" if reasons else "light", "review_reasons": reasons,
    }
    (run_dir / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
    return summary


def finish(run_dir, meta, log_path, report, started, unity):
    """Collect the after-state; each failure is recorded instead of hiding the run's own result."""
    meta["duration_sec"] = round(time.time() - started)
    collectors = [("git_after", git_state), ("ignored_writes", lambda: ignored_writes(started, run_dir))]
    if unity:
        collectors.append(("unity_after", lambda: unity_state(launch=False)))
    for key, collect in collectors:
        try:
            meta[key] = collect()
        except Exception as error:
            meta[f"{key}_error"] = repr(error)
    try:
        summary = summarize(run_dir, meta, log_path, report)
    except Exception as error:
        meta["summary_error"] = repr(error)
        summary = None
    write_meta(run_dir, meta)
    return summary


def brief_line(summary):
    if not summary:
        return {"summary": "failed; see meta.summary_error"}
    return {key: summary[key] for key in ("suggested_review", "review_reasons", "touched", "out_of_scope",
                                          "meta_issues", "unity_flags")} | {"failed_steps": len(summary["failed_steps"])}


# ---- CLI route ----

def find_session_id(events_path):
    keys = ("thread_id", "session_id", "conversation_id")

    def search(value):
        if isinstance(value, dict):
            for key in keys:
                if isinstance(value.get(key), str):
                    return value[key]
            for child in value.values():
                found = search(child)
                if found:
                    return found
        elif isinstance(value, list):
            for child in value:
                found = search(child)
                if found:
                    return found
        return None

    with open(events_path, encoding="utf-8", errors="replace") as handle:
        for line in handle:
            try:
                found = search(json.loads(line))
            except json.JSONDecodeError:
                continue
            if found:
                return found
    return None


def last_failure(events_path, offset):
    """Error of the newest turn written after `offset`, or None (completed, or no turn at all)."""
    message = None
    with open(events_path, "rb") as handle:
        handle.seek(offset)
        lines = handle.read().decode("utf-8", errors="replace").splitlines()
    for line in lines:
        try:
            event = json.loads(line)
        except json.JSONDecodeError:
            continue
        if event.get("type") == "turn.failed":
            message = (event.get("error") or {}).get("message") or "turn.failed"
        elif event.get("type") == "turn.completed":
            message = None
    return message


def build_command(codex, args, session, schema, report):
    common = ["-m", args.model, "-c", f'model_reasoning_effort="{args.effort}"', *NO_USER_INPUT,
              "--json", "--output-schema", str(schema), "-o", str(report)]
    if args.speed != "standard":
        # Codex Fast mode: about 1.5x token speed for 2x usage; only when the user has allowed it.
        common[4:4] = ["-c", f'service_tier="{args.speed}"']
    if session:
        # resume accepts neither --sandbox nor --approve-for-me; restate the approved policy as config.
        if args.read_only:
            policy = ["-c", 'sandbox_mode="read-only"']
        else:
            policy = ["-c", 'sandbox_mode="workspace-write"', "-c", 'approval_policy="on-request"',
                      "-c", 'approvals_reviewer="guardian_subagent"']
        return [str(codex), "exec", "resume", session, *common, *policy, "-"]
    # --approve-for-me already implies workspace-write and rejects an explicit --sandbox.
    policy = ["-s", "read-only"] if args.read_only else ["--approve-for-me"]
    return [str(codex), "exec", *policy, *common, "-C", str(ROOT), "-"]


def kill_tree(process):
    if process.poll() is None:
        # codex spawns shells and node_repl; stop the whole tree so no second implementer survives.
        subprocess.run(["taskkill", "/PID", str(process.pid), "/T", "/F"], capture_output=True)


def launch(command, text, events, stderr, timeout_min, on_start, env):
    with open(events, "ab") as out, open(stderr, "ab") as err:
        process = subprocess.Popen(command, cwd=ROOT, stdin=subprocess.PIPE, stdout=out, stderr=err, env=env)
        try:
            on_start(process.pid)
            try:
                process.stdin.write(text.encode("utf-8"))
                process.stdin.close()
            except BrokenPipeError:
                pass  # codex rejected its arguments before reading stdin; stderr.log has the reason
            try:
                return process.wait(timeout=timeout_min * 60 if timeout_min else None)
            except subprocess.TimeoutExpired:
                return "timeout"
        finally:
            kill_tree(process)


def run(args):
    if not TASK_ID.match(args.task):
        raise SystemExit("--task may contain only letters, digits and '-'.")
    brief = Path(args.brief).read_text(encoding="utf-8-sig")
    contract = (HERE / "sol-contract.md").read_text(encoding="utf-8")
    check_clean = not args.resume  # a follow-up continues on this task's own uncommitted changes
    if check_clean:
        require_clean(args.allow_dirty, "this run")  # fail fast, before taking the lock
    stamp = dt.datetime.now(dt.timezone.utc).strftime("%Y%m%d-%H%M%S")
    run_dir = RUNS / args.task / stamp
    # Lock before the Unity checks (Launch can take minutes) so the hook already protects the tree; a refused
    # run leaves no folder because mkdir comes after every check.
    token = acquire_lock(run_dir)
    try:
        unity = unity_preflight() if args.unity else None
        if check_clean:
            require_clean(args.allow_dirty, "this run")  # again: nothing may change while Unity was checked
        started = time.time()
        codex = find_codex()  # before mkdir, like every other refusal
        run_dir.mkdir(parents=True, exist_ok=False)
        prompt = f"{contract}\n\n# タスク {args.task}\n\n{brief}\n"
        (run_dir / "prompt.md").write_text(prompt, encoding="utf-8")
        env, rg = child_env()
        version = subprocess.run([str(codex), "--version"], capture_output=True, text=True).stdout.strip()
        schema = HERE / "report.schema.json"
        report = run_dir / "report.json"
        events = run_dir / "events.jsonl"
        meta = {
            "task": args.task, "route": "cli", "model": args.model, "effort": args.effort, "speed": args.speed,
            "sandbox": "read-only" if args.read_only else "workspace-write", "resume": args.resume,
            "scope": args.scope, "allow_dirty": args.allow_dirty, "timeout_min": args.timeout_min,
            "retries": args.retries, "rg": rg,
            "codex": str(codex), "codex_version": version, "attempts": [],
            "started_utc": now_iso(), "git_before": git_state(), "unity_before": unity,
        }
        write_meta(run_dir, meta)
        print(f"[sol] run dir: {run_dir}", flush=True)
        session, text = args.resume, prompt
        for attempt in range(args.retries + 1):
            command = build_command(codex, args, session, schema, report)
            offset = events.stat().st_size if events.exists() else 0
            current = {"command": command, "started_utc": now_iso(), "codex_pid": None}
            meta["attempts"].append(current)  # written before and during the attempt so a kill keeps the record

            def started_codex(pid):
                current["codex_pid"] = pid
                note_codex_pid(token, pid)
                write_meta(run_dir, meta)

            write_meta(run_dir, meta)
            exit_code = launch(command, text, events, run_dir / "stderr.log", args.timeout_min, started_codex, env)
            session = find_session_id(events) or session
            failure = last_failure(events, offset)
            current.update(exit_code=exit_code, failure=failure, ended_utc=now_iso())
            meta["session_id"] = session
            write_meta(run_dir, meta)
            lowered = (failure or "").lower()
            if exit_code == "timeout":
                meta["stop_reason"] = "timeout"
                print(f"[sol] attempt stopped after {args.timeout_min} min; resume {session} to continue.", flush=True)
                break
            if any(m in lowered for m in USAGE_LIMIT_MARKERS):
                meta["stop_reason"] = "usage_limit"
                print(f"[sol] account usage limit: {failure}. Not retrying.", flush=True)
                break
            retryable = failure and session and any(m in lowered for m in CAPACITY_MARKERS)
            if not retryable or attempt == args.retries:
                break
            wait = args.retry_wait_sec * (attempt + 1)
            print(f"[sol] {failure} -> resume {session} in {wait}s", flush=True)
            time.sleep(wait)
            text = RESUME_AFTER_CAPACITY
        meta.update(ended_utc=now_iso(), exit_code=exit_code, session_id=session, usage=cli_usage(events))
        try:
            parsed = json.loads(report.read_text(encoding="utf-8"))
            meta["report_status"] = parsed.get("status")
        except (OSError, json.JSONDecodeError):
            parsed = None
            meta["report_status"] = "missing_or_invalid"
        summary = finish(run_dir, meta, events, parsed, started, args.unity)
        print(json.dumps({
            "exit_code": exit_code, "session_id": meta["session_id"], "report_status": meta["report_status"],
            "stop_reason": meta.get("stop_reason"), "duration_sec": meta["duration_sec"],
            "usage": meta["usage"]["total"], "run_dir": str(run_dir), "summary": brief_line(summary),
        }, ensure_ascii=False, indent=2))
        return 0 if exit_code == 0 and parsed is not None else 1
    finally:
        release_lock(token)


# ---- shared helpers ----

TASK_ID = re.compile(r"^[A-Za-z0-9-]+$")


def write_meta(run_dir, meta):
    # write-then-replace: a kill during the write (sol.py stop) must not leave a truncated meta.json
    temp = run_dir / f"meta.json.{os.getpid()}.tmp"
    temp.write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(temp, run_dir / "meta.json")


# ---- leader utilities ----

def stop(args):
    """End a CLI run whose sol.py was killed or must stop now (TaskStop alone can leave codex running)."""
    if not LOCK.exists():
        print("No Sol run holds the lock.")
        return 0
    holder = LOCK.read_text(encoding="utf-8").strip()
    python, codex = lock_pids(holder)
    since = lock_mtime()
    survivors = []
    for pid, kind in ((codex, "codex"), (python, "python")):
        # only the processes that wrote this lock: a reused PID may belong to the Codex app or the MCP server
        state = is_run_process(pid, kind, since) if pid else False
        if state == UNKNOWN:
            raise SystemExit(f"Could not read the process table for {kind} PID {pid}; the lock is kept. Check it by hand.")
        if state:
            # codex: its whole tree (shells, node_repl). sol.py: itself only, because during `--unity` checks
            # its children are the Unity Editor and MCP server that UnityAgent.ps1 Launch started.
            tree = ["/T"] if kind == "codex" else []
            subprocess.run(["taskkill", "/PID", str(pid), *tree, "/F"], capture_output=True)
            if is_run_process(pid, kind, since) is not False:
                survivors.append(pid)
            else:
                print(f"[sol] stopped {kind} PID {pid}" + (" and its children" if tree else ""))
    if survivors:
        raise SystemExit(f"PID {survivors} survived taskkill; the lock is kept. Check them before retrying.")
    run = re.search(r"run=(.+?)(?: codex_pid=|$)", holder)
    run_dir = Path(run.group(1)) if run else None
    try:
        meta = json.loads((run_dir / "meta.json").read_text(encoding="utf-8")) if run_dir else None
    except (OSError, json.JSONDecodeError) as error:
        print(f"[sol] could not update {run_dir / 'meta.json'}: {error!r}")
        meta = None
    if meta is not None:
        events = run_dir / "events.jsonl"
        if not meta.get("session_id") and events.exists():
            meta["session_id"] = find_session_id(events)  # lets the leader resume the stopped work
        meta.update(stopped_utc=now_iso(), stop_reason=meta.get("stop_reason") or "sol.py stop")
        write_meta(run_dir, meta)
        for leftover in run_dir.glob("meta.json.*.tmp"):  # a write the kill interrupted
            leftover.unlink(missing_ok=True)
    LOCK.unlink(missing_ok=True)
    print(f"[sol] lock removed: {holder}")
    return 0


def status(args):
    """Lock holder and the newest runs with their cost, result and review count (for resuming work)."""
    if LOCK.exists():
        holder = LOCK.read_text(encoding="utf-8").strip()
        alive = holder_alive(holder)
        state = {True: "running", False: "STALE"}.get(alive, "UNKNOWN (process table unreadable)")
        print(f"lock: {state}: {holder}")
    else:
        print("lock: none")
    metas = sorted(RUNS.glob("*/*/meta.json"), key=lambda p: p.parent.name)
    metas = metas[-args.count:] if args.count > 0 else []  # [-0:] would list every run
    for path in metas:
        summary_path = path.parent / "summary.json"
        try:
            meta = json.loads(path.read_text(encoding="utf-8"))
            summary = json.loads(summary_path.read_text(encoding="utf-8")) if summary_path.exists() else {}
        except (OSError, json.JSONDecodeError) as error:
            print(json.dumps({"run": path.parent.relative_to(RUNS).as_posix(), "unreadable": repr(error)}))
            continue
        usage = (meta.get("usage") or {}).get("total", {})
        tokens = usage.get("input_tokens", meta.get("thread_tokens_delta"))
        row = {
            "run": path.parent.relative_to(RUNS).as_posix(), "route": meta.get("route", "cli"),
            "effort": meta.get("effort"), "result": meta.get("report_status") or meta.get("turn_status"),
            "ended": bool(meta.get("ended_utc")), "stop": meta.get("stop_reason"), "sec": meta.get("duration_sec"),
            "tokens_in": tokens, "tokens_out": usage.get("output_tokens"),
            "review": summary.get("suggested_review"), "reviews": len(list(path.parent.glob("review-*.md"))),
        }
        print(json.dumps(row, ensure_ascii=False))
    return 0


def latest(args):
    runs = sorted((RUNS / args.task).glob("*/meta.json"))
    if not runs:
        raise SystemExit(f"No runs for {args.task}")
    print(runs[-1].read_text(encoding="utf-8"))
    return 0


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)

    def common(p):
        p.add_argument("--task", required=True, help="task id (letters, digits, '-'), e.g. PLAN-001")
        p.add_argument("--brief", required=True, help="UTF-8 markdown brief written by the leader")
        p.add_argument("--scope", action="append", default=[],
                       help="allowed path glob (fnmatch, repeatable), e.g. 'Assets/Scripts/Elevator/*'")
        p.add_argument("--unity", action="store_true", help="Launch/check Unity before and record it after")
        p.add_argument("--allow-dirty", action="store_true", help="accept an existing dirty tree (follow-ups)")

    start = sub.add_parser("run", help="send a brief to Sol and wait for its structured report")
    common(start)
    start.add_argument("--model", default=DEFAULT_MODEL, help=f"{DEFAULT_MODEL} by default; {HARD_MODEL} for hard problems")
    start.add_argument("--effort", default=DEFAULT_EFFORT)
    start.add_argument("--speed", choices=["standard", "fast"], default="standard",
                       help="Codex service tier; fast uses 2x usage and needs the user's permission")
    start.add_argument("--read-only", action="store_true", help="investigation only; no workspace writes")
    start.add_argument("--resume", help="continue an earlier Sol session id (review feedback, follow-ups)")
    start.add_argument("--timeout-min", type=float, default=CLI_TIMEOUT_MIN, help="kill each attempt after N minutes (0 = no limit)")
    start.add_argument("--retries", type=int, default=4, help="resumes after a model-capacity failure")
    start.add_argument("--retry-wait-sec", type=int, default=180, help="base wait; grows linearly per retry")
    sub.add_parser("stop", help="kill the CLI run that holds the lock and remove the lock")
    show = sub.add_parser("status", help="lock holder and the newest runs (cost, result, reviews)")
    show.add_argument("--count", type=int, default=8)
    last = sub.add_parser("latest", help="print the newest run metadata for a task")
    last.add_argument("--task", required=True)
    args = parser.parse_args()
    handlers = {"run": run, "stop": stop, "status": status, "latest": latest}
    return handlers[args.command](args)


if __name__ == "__main__":
    raise SystemExit(main())
