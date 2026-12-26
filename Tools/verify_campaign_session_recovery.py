"""Run the campaign recovery Edit Mode tests in the project's Unity Editor."""

import json
import os
from pathlib import Path
import sys
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen


PROJECT = Path(__file__).resolve().parent.parent
ADDRESS = os.environ.get("FPS_UNITY_SKILLS_URL", "http://127.0.0.1:8090").rstrip("/")
SUITE = "FPS.Tests.CampaignRadio.Editor.CampaignSessionRecoveryTests"
SAVE_GATE = "Tools/FPS/UI/Save Authored Scenes"
RUNTIME_SOURCES = (
    "Characters/Player/Runtime/PlayerHealth.cs",
    "Characters/Player/Runtime/PlayerDamageReceiver.cs",
    "Characters/Player/Runtime/PlayerSnapshots.cs",
    "Missions/Runtime/CampaignCheckpoint.cs",
    "Missions/Runtime/CampaignMissionController.cs",
    "Missions/Runtime/CampaignRoster.cs",
    "Missions/Runtime/CampaignSaves.cs",
    "Networking/Runtime/NetworkGameManager.cs",
    "Networking/Runtime/CampaignOwnerProof.cs",
    "Networking/Runtime/OnlineSignIn.cs",
    "Networking/Runtime/SessionReconnect.cs",
    "Networking/Runtime/ConnectionApproval.cs",
    "Networking/Runtime/SessionCoordinator.cs",
    "Networking/Runtime/PlayerSessionRegistry.cs",
    "Weapons/Runtime/WeaponManager.cs",
    "Weapons/Runtime/PrimaryWeaponSelector.cs",
)


def request(path, payload=None):
    body = None if payload is None else json.dumps(payload).encode()
    req = Request(ADDRESS + path, data=body, headers={"Content-Type": "application/json"})
    with urlopen(req, timeout=12) as response:
        return json.load(response)


def skill(name, **parameters):
    reply = request("/skill/" + name, parameters)
    if reply.get("status") != "success":
        raise RuntimeError(f"{name} failed: {reply}")
    return reply["result"]


def check_stable_editor():
    state = skill("editor_get_state")
    if state["isPlaying"] or state["isCompiling"]:
        raise RuntimeError("The Save Gate requires stable Edit Mode.")


def save_authored_scenes(stage):
    deadline = time.monotonic() + 90
    while True:
        try:
            save_clean_scenes(stage)
            return
        except (URLError, TimeoutError):
            if time.monotonic() >= deadline:
                raise
            time.sleep(2)


def save_clean_scenes(stage):
    check_stable_editor()
    scenes = skill("scene_get_loaded")["scenes"]
    if any(scene["isDirty"] for scene in scenes):
        raise RuntimeError("The Editor has unsaved scene changes. Save Gate stopped.")
    result = skill("editor_execute_menu", menuPath=SAVE_GATE)
    if not result["executed"]:
        raise RuntimeError("The project Save Gate did not execute.")
    scenes = skill("scene_get_loaded")["scenes"]
    if any(scene["isDirty"] for scene in scenes):
        raise RuntimeError("The Save Gate did not leave the loaded scenes clean.")
    print(f"Save Gate {stage}: {json.dumps(scenes, ensure_ascii=False)}", flush=True)


def wait_for_import():
    deadline = time.monotonic() + 300
    quiet_since = None
    while time.monotonic() < deadline:
        try:
            health = request("/health")
            compilation = health["compilation"]
            ready = not any(compilation[key] for key in ("isCompiling", "isUpdating", "domainReloadPending"))
        except (URLError, TimeoutError):
            ready = False
        if ready:
            quiet_since = quiet_since or time.monotonic()
            if time.monotonic() - quiet_since >= 4:
                return
        else:
            quiet_since = None
        time.sleep(1)
    raise RuntimeError("Unity did not finish importing or compiling the changed scripts.")


def run_suite():
    job = skill("test_run_by_name", testName=SUITE, testMode="EditMode")["jobId"]
    print(f"Unity job {job}: {SUITE}", flush=True)
    deadline = time.monotonic() + 720
    while time.monotonic() < deadline:
        try:
            result = skill("test_get_result", jobId=job)
        except (URLError, TimeoutError):
            time.sleep(2)
            continue
        if result["status"] not in ("queued", "running", "pending"):
            print(json.dumps(result, ensure_ascii=False), flush=True)
            if (
                result["status"] == "completed"
                and result.get("totalTests", 0) > 0
                and result.get("passedTests", 0) == result["totalTests"]
                and result.get("failedTests", 0) == 0
            ):
                return
            raise RuntimeError("The focused campaign recovery tests did not all pass.")
        time.sleep(2)
    raise RuntimeError(f"The Unity test job timed out: {job}")


def sources_are_compiled():
    assemblies = PROJECT / "Library" / "ScriptAssemblies"
    runtime = PROJECT / "Assets" / "FPS" / "Features"
    test = PROJECT / "Assets" / "Tests" / "CampaignRadio" / "Editor" / "CampaignSessionRecoveryTests.cs"
    try:
        return (
            (assemblies / "FPS.dll").stat().st_mtime_ns
            >= max((runtime / source).stat().st_mtime_ns for source in RUNTIME_SOURCES)
            and (assemblies / "FPS.CampaignRadio.Tests.Editor.dll").stat().st_mtime_ns >= test.stat().st_mtime_ns
        )
    except FileNotFoundError:
        return False


def main():
    project_info = skill("project_get_info")
    if Path(project_info["projectPath"]).resolve() not in (PROJECT, PROJECT / "Assets"):
        raise RuntimeError(f"Unity Skills is serving another project: {project_info['projectPath']}")
    wait_for_import()
    save_authored_scenes("before")
    try:
        if not sources_are_compiled():
            try:
                skill("asset_refresh")
            except HTTPError as error:
                if error.code != 503:
                    raise
                print("Unity is reloading scripts after refresh.", flush=True)
            wait_for_import()
            save_authored_scenes("after refresh and before tests")
            if not sources_are_compiled():
                raise RuntimeError("Unity did not produce current assemblies for the campaign recovery sources.")
        run_suite()
    finally:
        wait_for_import()
        save_authored_scenes("after")


if __name__ == "__main__":
    try:
        main()
    except (RuntimeError, URLError, TimeoutError) as error:
        print(error, file=sys.stderr)
        sys.exit(1)
