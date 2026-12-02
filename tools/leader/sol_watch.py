"""Follow the newest Sol/Astra run in readable Japanese lines.

usage: python tools/leader/sol_watch.py [--once N]   (repo root is found from this file)
"""
import json
import sys
import time
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8")
ROOT = Path(__file__).resolve().parents[2]
ONCE = int(sys.argv[sys.argv.index("--once") + 1]) if "--once" in sys.argv else 0
ORCH = ROOT / "artifacts" / "orchestra"
C = {"say": "\033[96m", "think": "\033[95m", "run": "\033[90m", "unity": "\033[93m",
     "edit": "\033[92m", "web": "\033[94m", "warn": "\033[91m", "end": "\033[0m"}


def newest_run():
    runs = [p for p in ORCH.glob("*/*/events.jsonl")]
    return max(runs, key=lambda p: p.stat().st_mtime) if runs else None


def short(text, n=150):
    text = " ".join(str(text).split())
    return text if len(text) <= n else text[: n - 1] + "…"


def strip_shell(cmd):
    for marker in ("-Command '", '-Command "'):
        if marker in cmd:
            cmd = cmd.split(marker, 1)[1].rstrip("'\"")
    return cmd


def line(kind, label, text):
    stamp = time.strftime("%H:%M:%S")
    return f"{C[kind]}{stamp} {label} {text}{C['end']}"


def render(event):
    kind, item = event.get("type"), event.get("item") or {}
    t = item.get("type")
    if t == "agent_message" and kind == "item.completed":
        return line("say", "話  ", item.get("text", "").strip())
    if t == "reasoning" and kind == "item.completed":
        text = item.get("text") or " ".join(s.get("text", "") for s in item.get("summary", []) if isinstance(s, dict))
        return line("think", "考え", short(text, 400)) if text.strip() else None
    if t == "command_execution":
        if kind == "item.started":
            return line("run", "実行", short(strip_shell(item.get("command", ""))))
        code = item.get("exit_code")
        return line("warn", "失敗", f"exit {code}: {short(strip_shell(item.get('command', '')), 100)}") if code not in (0, None) else None
    if t == "mcp_tool_call" and kind == "item.started":
        args = item.get("arguments") or {}
        detail = args.get("action") or args.get("uri") or args.get("menu_path") or ""
        code = args.get("code")
        if code:
            detail = f"{detail} {short(code, 90)}"
        return line("unity", "Unity", short(f"{item.get('tool')} {detail}"))
    if t == "file_change" and kind == "item.completed":
        paths = [str(Path(c.get("path", "")).relative_to(ROOT)) if str(c.get("path", "")).startswith(str(ROOT)) else c.get("path", "")
                 for c in item.get("changes", [])]
        return line("edit", "変更", ", ".join(paths))
    if t == "web_search" and kind == "item.completed":
        return line("web", "検索", short(item.get("query") or (item.get("action") or {}).get("query", "")))
    if t == "error":
        return line("warn", "注意", short(item.get("message", ""), 200))
    return None


def follow(path):
    print(f"--- {path.parent.parent.name} / {path.parent.name} ---", flush=True)
    lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    start = max(0, len(lines) - (ONCE or 40))
    for raw in lines[start:]:
        show(raw)
    if ONCE:
        return
    with path.open(encoding="utf-8", errors="replace") as f:
        f.seek(0, 2)
        idle = 0
        while True:
            raw = f.readline()
            if raw:
                show(raw)
                idle = 0
                continue
            time.sleep(1)
            idle += 1
            if idle % 30 == 0 and not (ORCH / ".sol.lock").exists():
                print(line("say", "終了", "実行が終わりました（ロックなし）"), flush=True)
                return


def show(raw):
    try:
        out = render(json.loads(raw))
    except json.JSONDecodeError:
        return
    if out:
        print(out, flush=True)


run = newest_run()
if run is None:
    print("実行の記録が見つかりません")
else:
    follow(run)
