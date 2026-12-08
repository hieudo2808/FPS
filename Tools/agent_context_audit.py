"""Inventory FPS instructions and verify evidence for the A/B/C pilot."""

import argparse
import hashlib
import json
import statistics
import subprocess
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
EVIDENCE = ROOT / "Reports" / "agent-context-ablation-evaluation.json"


def digest(blob):
    return hashlib.sha256(blob).hexdigest()


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args])


def describe(base, path, exposure, status):
    blob = path.read_bytes()
    return {"path": path.relative_to(base).as_posix(), "bytes": len(blob),
            "sha256": digest(blob), "exposure": exposure, "status": status}


def inventory(root, home):
    tracked = set(git(root, "ls-files", "-z").decode().split("\0"))
    instruction_names = {"AGENTS.md", "AGENTS.override.md", "CLAUDE.md", "CLAUDE.local.md"}
    sources = {
        "AGENTS.md": "instruction-loader", "AGENTS.override.md": "instruction-loader",
        "CLAUDE.md": "instruction-loader", "CLAUDE.local.md": "instruction-loader",
        ".cursorrules": "conditional-rule", ".cursor/rules/**/*.mdc": "conditional-rule",
        ".cursor/rules/**/*.md": "conditional-rule", ".claude/rules/**/*.md": "conditional-rule",
        ".agents/skills/**/*.md": "skill", ".claude/skills/**/*.md": "skill",
        "GameThesisDoc/.agents/**/*.md": "skill", ".github/**/*instructions.md": "conditional-rule",
        "Documents/**/*.md": "reference", "openspec/specs/**/*.md": "reference",
        "README.md": "reference",
    }
    for name in tracked:
        if Path(name).name in instruction_names:
            sources[name] = "instruction-loader"
    global_sources = {
        ".codex/AGENTS*.md": "instruction-loader", ".agents/AGENTS*.md": "instruction-loader",
        ".claude/CLAUDE*.md": "instruction-loader", ".claude/rules/**/*.md": "conditional-rule",
        ".claude/projects/E--Unity-Project-FPS/memory/*.md": "project-memory",
        ".codex/skills/**/SKILL.md": "skill", ".agents/skills/**/SKILL.md": "skill",
        ".gemini/antigravity/skills/**/SKILL.md": "skill",
        ".gemini/config/plugins/universal-dev-kit/**/*.md": "managed-plugin",
        ".codex/hooks.json": "hook-config", ".codex/config.toml": "host-config",
        ".claude/settings.json": "hook-config", ".cursor/rules/**/*.mdc": "conditional-rule",
    }
    alias = home / ".claude/skills"
    shared = home / ".agents/skills"
    aliases = {}
    if alias.is_dir():
        if shared.is_dir() and alias.samefile(shared):
            aliases[".claude/skills"] = ".agents/skills"
        else:
            global_sources[".claude/skills/**/SKILL.md"] = "skill"
    project = {}
    for pattern, exposure in sources.items():
        for path in sorted(root.glob(pattern)):
            if path.is_file():
                name = path.relative_to(root).as_posix()
                project[name] = describe(root, path, exposure, "tracked" if name in tracked else "local")
    for name in sorted(tracked):
        if name.lower().endswith(".md") and name.startswith(("Documents/", "openspec/specs/")) and name not in project:
            previous = git(root, "show", ":" + name)
            project[name] = {"path": name, "bytes": len(previous), "sha256": digest(previous),
                             "exposure": "absent", "status": "missing-from-worktree"}
    global_files = {entry["path"]: entry for pattern, exposure in global_sources.items()
                    for path in home.glob(pattern) if path.is_file()
                    for entry in (describe(home, path, exposure, "user-local"),)}
    return {"commit": git(root, "rev-parse", "HEAD").decode().strip(),
            "project": sorted(project.values(), key=lambda entry: entry["path"]),
            "global": sorted(global_files.values(), key=lambda entry: entry["path"]), "aliases": aliases}


def choose_package(runs, cases):
    passing = {}
    for arm in "CBA":
        medians = []
        for case in cases:
            group = [r for r in runs if r["case"] == case and r["condition"] == arm]
            if len(group) != 3 or not all(r["compile"] and r["primary"] for r in group):
                break
            medians.append(statistics.median(2 * sum(r["probes"]) + r["judge"] for r in group))
        else:
            passing[arm] = medians
    selected = None
    previous_medians = []
    for arm, medians in passing.items():
        for prior in previous_medians:
            delta = [a - b for a, b in zip(medians, prior, strict=True)]
            if min(delta) < 0 < max(delta):
                return None
        previous_medians.append(medians)
        if selected is None:
            selected = arm
        else:
            delta = [a - b for a, b in zip(medians, passing[selected], strict=True)]
            if min(delta) >= 0 and max(delta) >= 2:
                selected = arm
    return selected


def verify_evidence(path):
    data = json.loads(path.read_text(encoding="utf-8"))
    if data.get("status") != "scored":
        raise ValueError(f"No scored ablation: {data.get('blocker', 'missing status')}")
    if not data["worker_model"] or not data["judge_model"] or data["worker_model"] == data["judge_model"]:
        raise ValueError("Worker and judge must use distinct models")
    cases = data["cases"]
    if cases not in (["campaign"], ["campaign", "hud"]) or (len(cases) == 1 and not data.get("hud_exclusion")):
        raise ValueError("Expected two cases or a preregistered HUD exclusion")
    if any(data["calibration"][case] != {"parent": False, "known_fix": True} for case in cases):
        raise ValueError("Cases must be calibrated against both historical revisions")
    expected = {(case, arm, trial) for case in cases for arm in "ABC" for trial in range(1, 4)}
    observed = set()
    used = set()

    def check_artifact(item):
        artifact = (path.parent / item["path"]).resolve()
        if not artifact.is_relative_to(path.parent.resolve()) or artifact in used:
            raise ValueError(f"Unsafe or reused evidence path: {item['path']}")
        used.add(artifact)
        if digest(artifact.read_bytes()) != item["sha256"]:
            raise ValueError(f"Evidence hash mismatch: {artifact.name}")

    check_artifact(data["preregistration"])
    for run in data["runs"]:
        key = (run["case"], run["condition"], run["replicate"])
        if key in observed or key not in expected:
            raise ValueError(f"Unexpected or duplicate run: {key}")
        observed.add(key)
        if run["leak"] is not False or run["blind"] is not True:
            raise ValueError(f"Contaminated or unblinded run: {key}")
        if len(run["probes"]) != 4 or any(type(value) is not bool for value in run["probes"]):
            raise ValueError(f"Invalid probe scores: {key}")
        if any(type(run[field]) is not bool for field in ("compile", "primary")):
            raise ValueError(f"Invalid mandatory scores: {key}")
        if type(run["judge"]) is not int or not 0 <= run["judge"] <= 2:
            raise ValueError(f"Invalid judge score: {key}")
        for name in ("transcript", "judge_packet", "probe_result"):
            check_artifact(run[name])
    if observed != expected or data["selected"] != choose_package(data["runs"], cases):
        raise ValueError("Missing replicates or decision differs from the preregistered rule")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=("inventory", "verify-evidence"))
    options = parser.parse_args()
    if options.command == "inventory":
        print(json.dumps(inventory(ROOT, Path.home()), indent=2))
    else:
        verify_evidence(EVIDENCE)
        print("Ablation evidence and decision verified")


if __name__ == "__main__":
    try:
        main()
    except (KeyError, OSError, TypeError, ValueError) as error:
        raise SystemExit(str(error)) from error
