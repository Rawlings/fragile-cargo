#!/usr/bin/env python3
"""Stop-hook gate: a work turn may not end until the `director` subagent has been consulted.

Reads the hook payload on stdin ({"transcript_path", "stop_hook_active", ...}). If this turn (everything since the last real user message)
edited files or committed but never called the `director` subagent, it prints a block decision so Claude Code keeps going and runs the director.
Fails open on any error and never blocks twice in a row (stop_hook_active). Set FRAGILE_NO_DIRECTOR=1 to switch it off.
Standard library only.
"""
import json
import os
import sys


def _blocks(entry):
    content = (entry.get("message") or {}).get("content")
    if isinstance(content, str):
        return [{"type": "text", "text": content}]
    return content if isinstance(content, list) else []


def _is_real_user_message(entry):
    if entry.get("type") != "user" or entry.get("isSidechain"):
        return False
    blocks = _blocks(entry)
    return bool(blocks) and not all(b.get("type") == "tool_result" for b in blocks if isinstance(b, dict))


def turn_summary(path):
    """Returns (did_work, consulted_director) for the current turn."""
    entries = []
    with open(path, "r", encoding="utf-8") as handle:
        for line in handle:
            line = line.strip()
            if line:
                try:
                    entries.append(json.loads(line))
                except ValueError:
                    continue
    start = 0
    for index, entry in enumerate(entries):
        if _is_real_user_message(entry):
            start = index + 1
    did_work = consulted = False
    for entry in entries[start:]:
        if entry.get("type") != "assistant":
            continue
        for block in _blocks(entry):
            if not isinstance(block, dict) or block.get("type") != "tool_use":
                continue
            name, tool_input = block.get("name", ""), block.get("input") or {}
            if name in ("Edit", "Write", "NotebookEdit"):
                did_work = True
            elif name == "Bash" and "git commit" in str(tool_input.get("command", "")):
                did_work = True
            elif name in ("Agent", "Task") and (tool_input.get("subagent_type") == "director"
                                                 or ".claude/agents/director.md" in str(tool_input.get("prompt", ""))):
                # The second form covers a session that started before the agent file existed (agent definitions load at session start):
                # a general-purpose subagent told to follow director.md counts.
                consulted = True
    return did_work, consulted


def main():
    if os.environ.get("FRAGILE_NO_DIRECTOR") == "1":
        return 0
    try:
        payload = json.load(sys.stdin)
        if payload.get("stop_hook_active"):
            return 0
        path = payload.get("transcript_path")
        if not path or not os.path.exists(path):
            return 0
        did_work, consulted = turn_summary(path)
    except Exception:
        return 0  # never trap the session because the gate itself is broken
    if did_work and not consulted:
        reason = (
            "Before you finish this turn, consult the director: call the Agent tool with subagent_type \"director\". "
            "Point it at the files, logs and newest screenshots to LOOK at (not at your own conclusion), answer its questions, "
            "then act on its one next move. See AGENTS.md > Director checkpoints."
        )
        print(json.dumps({"decision": "block", "reason": reason}))
    return 0


if __name__ == "__main__":
    sys.exit(main())
