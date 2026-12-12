"""Read-only UDK check for this project's Unity Editor and latest Bee script build."""

import http.client
import json
import os
from pathlib import Path
import re
import sys
import time


ROOT = Path(__file__).resolve().parents[1]
BEE = ROOT / "Library/Bee/tundra.log.json"
PORTS = range(8090, 8101)
UNAVAILABLE = (OSError, http.client.HTTPException, ValueError, KeyError, TypeError)


def request(port, skill=None):
    # Keep closed loopback ports cheap to scan on Windows, but allow a busy Editor to reply.
    conn = http.client.HTTPConnection("127.0.0.1", port, timeout=0.15)
    try:
        conn.connect()
        conn.sock.settimeout(2)
        if skill:
            conn.request("POST", "/skill/" + skill, b"{}", {"Content-Type": "application/json"})
        else:
            conn.request("GET", "/health")
        response = conn.getresponse()
        data = json.load(response)
        if response.status != 200 or not isinstance(data, dict):
            raise ValueError("Invalid UnitySkills response")
        if not skill:
            if data.get("service") != "UnitySkills" or data.get("status") != "ok":
                raise ValueError("UnitySkills unavailable")
            return data
        result = data.get("result")
        if data.get("status") != "success" or not isinstance(result, dict) or result.get("success") is False:
            raise ValueError(f"{skill} did not succeed")
        return result
    finally:
        conn.close()


def find_editor(deadline):
    for port in PORTS:
        if time.monotonic() >= deadline:
            break
        try:
            health = request(port)
            path = request(port, "project_get_info")["projectPath"]
            if Path(path).resolve() == ROOT / "Assets":
                return port, health["instanceId"]
        except UNAVAILABLE:
            continue
    raise ValueError(f"No responsive UnitySkills instance for {ROOT}")


def latest_input():
    newest = max((ROOT / "Packages" / name).stat().st_mtime_ns
                 for name in ("manifest.json", "packages-lock.json"))
    for directory, _, files in os.walk(ROOT / "Assets", onerror=raise_error):
        for name in files:
            if name.endswith((".cs", ".asmdef", ".asmref")):
                newest = max(newest, os.stat(os.path.join(directory, name)).st_mtime_ns)
    return newest


def raise_error(error):
    raise error


def build_errors():
    stamp = BEE.stat().st_mtime_ns
    if latest_input() > stamp:
        raise ValueError("Bee build predates project inputs")
    pending = set()
    errors = []
    completed = False
    with BEE.open(encoding="utf-8") as stream:
        header = json.loads(stream.readline())
        if not isinstance(header, dict) or header.get("targets") != ["ScriptAssemblies"]:
            raise ValueError("Latest Bee log is not an Editor script build")
        for line in stream:
            event = json.loads(line)
            if event["msg"] == "runNodeAction":
                pending.add(event["index"])
            elif event["msg"] == "noderesult":
                pending.discard(event["index"])
                if type(event["exitcode"]) is not int:
                    raise ValueError("Invalid Bee exit code")
                if event["exitcode"]:
                    errors.append(str(event.get("stdout") or event["annotation"])[:800])
                completed = True
    if stamp != BEE.stat().st_mtime_ns or pending or not completed:
        raise ValueError("No complete Bee build results")
    if BEE.with_name("fullprofile.json").stat().st_mtime_ns < stamp:
        raise ValueError("Bee has not finished writing the build profile")
    return errors


def inspect_editor(port, instance):
    state = request(port, "debug_check_compilation")
    if state.get("isCompiling") is not False or state.get("isUpdating") is not False:
        raise ValueError("Editor busy or compilation state unknown")
    console = request(port, "debug_get_errors")
    logs = console["logs"]
    if not isinstance(logs, list) or type(console["count"]) is not int or console["count"] != len(logs):
        raise ValueError("Invalid Console response")
    messages = [entry["message"] for entry in logs]
    errors = [msg for msg in messages if re.search(r"\berror CS\d+", msg)]
    if not errors:
        if len(messages) >= 50:
            raise ValueError("Console error history may be truncated")
        errors = build_errors()
    health = request(port)
    if (not instance or health["instanceId"] != instance or health["domainReloadPending"] is not False
            or any(health["compilation"][key] is not False for key in ("isCompiling", "isUpdating"))):
        raise ValueError("Editor changed or is reloading")
    return errors


def main(timeout=20):
    deadline = time.monotonic() + timeout
    while True:
        try:
            port, instance = find_editor(deadline)
            errors = inspect_editor(port, instance)
        except UNAVAILABLE as error:
            if time.monotonic() + 1 >= deadline:
                print(f"[UNITY] UNVERIFIED: {error}")
                return 2
            time.sleep(1)
            continue
        if errors:
            print("[UNITY] FAIL", *errors[:5], sep="\n")
            return 1
        print(f"[UNITY] PASS: {ROOT} (port {port}), Bee script build and Console checked")
        return 0


if __name__ == "__main__":
    sys.exit(main())
