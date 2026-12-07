"""Launch four rendering benchmark peers and retain their raw output."""

import argparse
import csv
import ctypes
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time


ROLES = ("host", "client", "client2", "client3")
SEED_BASE = 20261120
WARMUP_SECONDS = 30
MEASURE_SECONDS = 60
RENDER_ARGS = [
    "-screen-width", "960", "-screen-height", "540", "-screen-fullscreen", "0",
    "-force-d3d11", "-timestamps",
]


class Memory(ctypes.Structure):
    _fields_ = [("length", ctypes.c_ulong), ("load", ctypes.c_ulong)] + [
        (name, ctypes.c_ulonglong) for name in
        ("total", "available", "pageTotal", "pageAvailable", "virtualTotal", "virtualAvailable", "extended")
    ]


def machine_sample():
    state = Memory()
    state.length = ctypes.sizeof(state)
    kernel32 = ctypes.windll.kernel32
    if not kernel32.GlobalMemoryStatusEx(ctypes.byref(state)):
        raise ctypes.WinError()
    idle, kernel, user = ctypes.c_ulonglong(), ctypes.c_ulonglong(), ctypes.c_ulonglong()
    if not kernel32.GetSystemTimes(ctypes.byref(idle), ctypes.byref(kernel), ctypes.byref(user)):
        raise ctypes.WinError()
    return state.available / 1048576, state.load, idle.value, kernel.value + user.value


def read_manifest(player, allow_dirty):
    path = player.with_name("manifest.json")
    if not path.is_file():
        if allow_dirty:
            return None
        raise ValueError(f"{path} is missing. Use --allow-dirty to run without provenance.")

    with path.open(encoding="utf-8-sig") as source:
        manifest = json.load(source)
    if not isinstance(manifest, dict):
        raise ValueError(f"{path} must contain a JSON object.")
    identity = manifest.get("buildId")
    dirty = manifest.get("dirty")
    if not isinstance(identity, str) or not identity.strip() or type(dirty) is not bool:
        raise ValueError(f"{path} needs a buildId and a Boolean dirty flag.")
    if dirty != identity.endswith("-dirty"):
        raise ValueError(f"{path} has conflicting buildId and dirty values.")
    if dirty and not allow_dirty:
        raise ValueError(f"Build {identity} is dirty. Use --allow-dirty to run it.")

    digest = hashlib.sha256()
    with player.open("rb") as executable:
        for chunk in iter(lambda: executable.read(1024 * 1024), b""):
            digest.update(chunk)
    expected_hash = manifest.get("playerSha256")
    if not isinstance(expected_hash, str) or expected_hash.lower() != digest.hexdigest():
        raise ValueError(f"{player} does not match its manifest SHA-256.")
    return path


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")


def check_peers(folder, peers):
    failure = next(folder.glob("*-failed.txt"), None)
    if failure is None and (folder / "failed.txt").exists():
        failure = folder / "failed.txt"
    if failure is not None:
        raise RuntimeError(f"{failure.name}: {failure.read_text(encoding='utf-8-sig')}")
    for role, peer in peers.items():
        if peer.poll() is not None:
            if not (folder / "finished.txt").is_file() or peer.returncode != 0:
                raise RuntimeError(f"{role} exited early with code {peer.returncode}")


def stop_peers(peers):
    for peer in peers.values():
        if peer.poll() is None:
            peer.terminate()
    for peer in peers.values():
        try:
            peer.wait(timeout=5)
        except subprocess.TimeoutExpired:
            peer.kill()
            peer.wait()


def run_once(player, folder, config, manifest, repeat):
    folder.mkdir()
    if manifest is not None:
        shutil.copyfile(manifest, folder / "manifest.json")
    write_json(folder / "config.json", config)

    peers = {}
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = subprocess.SW_HIDE
    started = time.monotonic()
    utc = dt.datetime.now(dt.timezone.utc).isoformat()
    try:
        for role in ROLES:
            command = [
                str(player), "-directorBenchmark",
                "-directorRole", role, "-directorParty", str(len(ROLES)),
                "-directorRun", str(folder), "-benchmarkWarmup", str(config["warmupSeconds"]),
                "-benchmarkDuration", str(config["measureSeconds"]), "-benchmarkRuns", str(config["runs"]),
                "-benchmarkPopulations", ",".join(map(str, config["populations"])),
                *RENDER_ARGS, "-logFile", str(folder / f"{role}-player.log"),
            ]
            peers[role] = subprocess.Popen(
                command, cwd=player.parent, startupinfo=startup, creationflags=subprocess.CREATE_NO_WINDOW,
            )
            write_json(folder / "launch.json", {
                "utc": utc, "run": repeat, "executable": str(player),
                "pids": {name: peer.pid for name, peer in peers.items()},
            })

            # The benchmark build shares a PlayerPrefs store across peers. Let each profile sign in
            # before starting another process that sets the profile preference.
            authenticated = folder / f"{role}-authenticated.txt"
            deadline = time.monotonic() + 90
            while not authenticated.is_file():
                check_peers(folder, peers)
                if time.monotonic() >= deadline:
                    raise TimeoutError(f"{role} authentication timed out")
                time.sleep(0.25)

        timeout = 660 + len(config["populations"]) * (30 + config["warmupSeconds"] + config["measureSeconds"])
        last_status = ""
        _, _, previous_idle, previous_total = machine_sample()
        with (folder / "machine-monitor.csv").open("w", newline="", encoding="utf-8") as monitor:
            writer = csv.writer(monitor)
            writer.writerow(["elapsedSeconds", "availableRamMB", "memoryLoadPercent", "runningPlayers", "totalCpuPercent"])
            while True:
                check_peers(folder, peers)
                if (folder / "finished.txt").is_file():
                    break
                elapsed = time.monotonic() - started
                if elapsed >= timeout:
                    raise TimeoutError(f"no complete result within {timeout} seconds")
                progress = folder / "progress.txt"
                status = progress.read_text(encoding="utf-8").strip() if progress.exists() else "connecting"
                if status and status != last_status:
                    print(f"{folder.name}  {status}", flush=True)
                    last_status = status
                available, load, idle, total = machine_sample()
                cpu = 100 * (1 - (idle - previous_idle) / max(1, total - previous_total))
                writer.writerow([round(elapsed, 2), round(available, 1), load,
                                 sum(peer.poll() is None for peer in peers.values()), round(cpu, 1)])
                monitor.flush()
                previous_idle, previous_total = idle, total
                time.sleep(5)

        deadline = time.monotonic() + 30
        for peer in peers.values():
            peer.wait(timeout=max(0, deadline - time.monotonic()))
        check_peers(folder, peers)
        print(f"{folder.name} complete", flush=True)
    except (Exception, KeyboardInterrupt) as error:
        (folder / "runner-failed.txt").write_text(str(error) or "Interrupted", encoding="utf-8")
        raise
    finally:
        stop_peers(peers)


def positive_int(text):
    try:
        value = int(text)
    except ValueError as error:
        raise argparse.ArgumentTypeError("expected a positive integer") from error
    if not 1 <= value <= 2147483647:
        raise argparse.ArgumentTypeError("expected a positive 32-bit integer")
    return value


def parse_populations(text):
    populations = [positive_int(part) for part in text.split(",")]
    if len(set(populations)) != len(populations) or max(populations) > 2147483647 - SEED_BASE:
        raise argparse.ArgumentTypeError("populations must be unique and fit a 32-bit population seed")
    return populations


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--runs", type=positive_int, default=3)
    parser.add_argument("--populations", type=parse_populations, default="10,30,70")
    parser.add_argument("--allow-dirty", action="store_true")
    args = parser.parse_args()

    player = args.player.resolve()
    if not player.is_file():
        parser.error(f"{player} does not exist")
    try:
        manifest = read_manifest(player, args.allow_dirty)
        if os.name != "nt":
            raise ValueError("The benchmark player requires Windows.")
        args.out.mkdir(parents=True, exist_ok=True)
        batch = Path(tempfile.mkdtemp(prefix="benchmark-", dir=args.out.resolve()))
        config = {
            "populations": args.populations,
            "seeds": [SEED_BASE + population for population in args.populations],
            "warmupSeconds": WARMUP_SECONDS,
            "measureSeconds": MEASURE_SECONDS,
            "runs": args.runs,
            "party": len(ROLES),
            "roles": ROLES,
            "difficulty": "Medium",
            "adaptive": True,
            "observeOnly": False,
            "quality": "Very Low",
            "graphicsApi": "Direct3D11",
            "width": 960,
            "height": 540,
            "targetFps": 60,
            "vSync": 0,
            "allowDirty": args.allow_dirty,
        }
        print(f"Output folder  {batch}", flush=True)
        for repeat in range(1, args.runs + 1):
            folder = batch / f"run-{repeat:02d}"
            try:
                run_once(player, folder, config, manifest, repeat)
            except (OSError, RuntimeError, subprocess.SubprocessError) as error:
                raise RuntimeError(f"{folder}: {error}") from error
    except (OSError, RuntimeError, ValueError) as error:
        parser.exit(1, f"{error}\n")
    except KeyboardInterrupt:
        parser.exit(130, "Benchmark interrupted.\n")


if __name__ == "__main__":
    main()
