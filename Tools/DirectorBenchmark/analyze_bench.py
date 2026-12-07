"""Analyze Director benchmark CSVs using nearest-rank percentiles."""

import argparse
from collections import Counter
import csv
import json
import math
from pathlib import Path
import statistics


DIRECTOR_P95_LIMIT_MS = 0.5
PROTECTION_P95_LIMIT_MS = 200
PROTECTION_TRIAL_LIMIT_MS = 300


def require(condition, message):
    if not condition:
        raise ValueError(message)


def percentile(values, q):
    ordered = sorted(values)
    return ordered[max(0, math.ceil(q * len(ordered)) - 1)]


def distribution(values):
    require(values and all(math.isfinite(value) and value >= 0 for value in values),
            "expected nonempty, finite, nonnegative samples")
    return {
        "n": len(values),
        "p50": percentile(values, .50),
        "p95": percentile(values, .95),
        "p99": percentile(values, .99),
        "max": max(values),
        "mean": statistics.fmean(values),
    }


def protection_pass(latency):
    return latency["p95"] <= PROTECTION_P95_LIMIT_MS and latency["max"] <= PROTECTION_TRIAL_LIMIT_MS


def population_summary(entries):
    summary = {
        "runs": len(entries),
        "medianRunP95Ms": {
            key: statistics.median(run[key]["p95"] for run in entries)
            for key in ("frameMs", "directorMs", "pressureMsWhenSampled", "protectionObservedMs")
        },
        "maxRunDirectorP95Ms": max(run["directorMs"]["p95"] for run in entries),
        "maxRunProtectionP95Ms": max(run["protectionObservedMs"]["p95"] for run in entries),
        "maxObservedTrialMs": max(run["protectionObservedMs"]["max"] for run in entries),
    }
    summary["directorBudgetPass"] = summary["maxRunDirectorP95Ms"] <= DIRECTOR_P95_LIMIT_MS
    summary["protectionBudgetPass"] = all(protection_pass(run["protectionObservedMs"]) for run in entries)
    return summary


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def read_csv(path):
    with path.open(newline="", encoding="utf-8-sig") as source:
        return list(csv.DictReader(source))


def keyvalues(path):
    return dict(line.split("=", 1) for line in path.read_text(encoding="utf-8-sig").splitlines() if "=" in line)


def analyze_run(folder, config, manifest, layouts):
    require((folder / "finished.txt").is_file() and not any(folder.glob("*failed.txt")),
            f"{folder}: run is incomplete or failed")
    require(read_json(folder / "config.json") == config, f"{folder}: run configuration changed")
    observed = keyvalues(folder / "machine.txt")
    summary = read_json(folder / "summary.json")
    build_id = summary["buildId"]
    require(build_id and observed["buildId"] == build_id and (manifest is None or manifest["buildId"] == build_id),
            f"{folder}: captured build ID does not match provenance")
    for key in ("populations", "seeds", "party", "runs", "warmupSeconds", "measureSeconds"):
        require(summary[key] == config[key], f"{folder}: workload mismatch in {key}")
    require(observed["party"] == str(config["party"]) and observed["difficulty"] == config["difficulty"]
            and observed["quality"] == config["quality"] and observed["api"] == config["graphicsApi"]
            and observed["resolution"] == f'{config["width"]}x{config["height"]}'
            and observed["targetFPS"] == str(config["targetFps"]) and observed["vSync"] == str(config["vSync"])
            and observed["adaptive"] == "True" and observed["observeOnly"] == "False"
            and observed["development"] == "True" and observed["externalInput"] == "disabled",
            f"{folder}: measured configuration differs from the fixture")

    trials = read_csv(folder / "protection.csv")
    require(summary["protectionTrials"] == len(trials) == 20
            and [int(trial["trial"]) for trial in trials] == list(range(20)),
            f"{folder}: expected 20 protection trials")
    require(all(trial["buildId"] == build_id and int(trial["survivingEnemies"]) == config["populations"][-1]
                and all(trial[key] == "True" for key in ("acceptedDamage", "relax", "protectionReason", "spawnBlocked"))
                for trial in trials), f"{folder}: protection trial invariant failed")
    latency = distribution([float(trial["observedLatencyMs"]) for trial in trials])
    director_latency = distribution([float(trial["directorLatencyMs"]) for trial in trials])

    calibration = {}
    for label in ["empty", *(f"population-{count}" for count in config["populations"])]:
        data = keyvalues(folder / f"allocation-calibration-{label}.txt")
        require(int(data["intentionalAllocationEvents"]) >= 32 and int(data["pressureCalls"]) == 256,
                f"{folder}: allocation calibration failed for {label}")
        calibration[label] = int(data["pressureAllocationEvents"])

    machine = read_csv(folder / "machine-monitor.csv")
    require(len(machine) > 1 and all(int(sample["runningPlayers"]) == config["party"] for sample in machine),
            f"{folder}: incomplete machine monitor trace")

    results = []
    for index, count in enumerate(config["populations"]):
        setup = (folder / f"setup-{count}.txt").read_text(encoding="utf-8-sig").splitlines()
        actors = [line for line in setup if line.startswith("actor=")]
        kinds = Counter(line.split(" position=", 1)[0] for line in setup if line.startswith("enemy="))
        require(len(actors) == config["party"] and sum(kinds.values()) == count,
                f"{folder}: workload setup count mismatch for {count}")
        require(layouts.setdefault(count, (actors, kinds)) == (actors, kinds),
                f"{folder}: actor positions or enemy variants differ among runs for {count}")
        rows = read_csv(folder / f"population-{count}.csv")
        require(len(rows) > 100 and len(rows) == summary["framesPerPopulation"][index],
                f"{folder}: too few or missing frame rows for {count}")
        require(all(row["buildId"] == build_id and int(row["livingEnemies"]) == count
                    and int(row["actors"]) == config["party"] and int(row["runState"]) == 0
                    and 0 <= float(row["actorDriftMetres"]) <= .05 for row in rows),
                f"{folder}: invalid frame workload for {count}")

        span = float(rows[-1]["time"]) - float(rows[0]["time"])
        require(span > 0 and config["measureSeconds"] - 1 <= span <= config["measureSeconds"] + 2,
                f"{folder}: unexpected sample duration for {count}")
        cpu = distribution([int(row["directorNs"]) / 1e6 for row in rows])
        require(cpu["p95"] > 0, f"{folder}: no Director CPU samples for {count}")
        pressure = [int(row["pressureNs"]) / 1e6 for row in rows if int(row["pressureNs"]) > 0]
        results.append({
            "run": folder.name,
            "population": count,
            "seconds": span,
            "frames": len(rows),
            "frameMs": distribution([float(row["frameMs"]) for row in rows]),
            "directorMs": cpu,
            "pressureMsWhenSampled": distribution(pressure),
            "pressureSamplesPerSecond": len(pressure) / span,
            "pressureAllocationEvents": calibration[f"population-{count}"],
            "emptyPressureAllocationEvents": calibration["empty"],
            "pressureAllocationFree": calibration[f"population-{count}"] == calibration["empty"] == 0,
            "globalGcBytesPerFrame": distribution([int(row["gcBytes"]) for row in rows]),
            "threatsMin": min(int(row["threats"]) for row in rows),
            "threatsMax": max(int(row["threats"]) for row in rows),
            "actorHorizontalDriftMaxMetres": max(float(row["actorDriftMetres"]) for row in rows),
            "sessionAvailableRamMinMB": min(float(sample["availableRamMB"]) for sample in machine),
            "sessionTotalCpuP95": percentile([float(sample["totalCpuPercent"]) for sample in machine[1:]], .95),
            "protectionObservedMs": latency,
            "protectionDirectorMs": director_latency,
            "protectionBudgetPass": protection_pass(latency),
        })
    return observed, results


def analyze(batch):
    folders = sorted(path for path in batch.glob("run-*") if path.is_dir())
    require(folders, f"{batch}: no run directories")
    config = read_json(folders[0] / "config.json")
    require(len(folders) == config["runs"], f"{batch}: expected {config['runs']} run directories")
    require(config["populations"] and config["seeds"] == [20261120 + count for count in config["populations"]],
            f"{batch}: population seeds do not match the benchmark seed formula")
    manifest_path = folders[0] / "manifest.json"
    manifest = read_json(manifest_path) if manifest_path.exists() else None
    require(manifest is not None or config.get("allowDirty") is True, f"{batch}: missing manifest")
    runs, layouts = [], {}
    reference = None
    for folder in folders:
        path = folder / "manifest.json"
        require((read_json(path) if path.exists() else None) == manifest, f"{folder}: build manifest changed")
        observed, results = analyze_run(folder, config, manifest, layouts)
        if reference is None:
            reference = observed
        require(reference == observed, f"{folder}: observed settings or machine changed")
        runs.extend(results)

    populations = {
        str(count): population_summary([run for run in runs if run["population"] == count])
        for count in config["populations"]
    }
    passed = all(row["directorBudgetPass"] and row["protectionBudgetPass"] for row in populations.values())
    report = {
        "method": "nearest-rank percentiles, median of per-run p95s",
        "buildId": reference["buildId"],
        "fixtureSha256": manifest.get("fixtureSha256") if manifest else None,
        "configuration": config,
        "observed": reference,
        "runs": runs,
        "populations": populations,
        "passed": passed,
    }
    (batch / "summary.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(populations, indent=2))
    return passed


def self_test():
    assert percentile([4, 1, 3, 2], .50) == 2
    assert percentile(range(1, 101), .95) == 95
    assert percentile([7], .99) == 7
    assert distribution([1, 2, 3])["mean"] == 2
    boundary = distribution([200] * 19 + [300])
    assert boundary["p95"] == 200 and protection_pass(boundary)
    assert not protection_pass(distribution([201] * 19 + [300]))
    assert not protection_pass(distribution([200] * 19 + [301]))

    runs = [{
        "directorMs": distribution([cpu] * 20),
        "frameMs": distribution([cpu * 10] * 20),
        "pressureMsWhenSampled": distribution([cpu / 2]),
        "protectionObservedMs": boundary,
    } for cpu in (.1, .4, .5)]
    summary = population_summary(runs)
    assert summary["medianRunP95Ms"]["directorMs"] == .4
    assert summary["directorBudgetPass"] and summary["protectionBudgetPass"]
    runs[-1]["directorMs"] = distribution([.51] * 20)
    summary = population_summary(runs)
    assert summary["medianRunP95Ms"]["directorMs"] == .4 and not summary["directorBudgetPass"]
    runs[-1]["protectionObservedMs"] = distribution([200] * 19 + [301])
    assert not population_summary(runs)["protectionBudgetPass"]
    print("self-test OK")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("batch", type=Path, nargs="?", help="batch directory printed by run_bench.py")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return 0
    if args.batch is None:
        parser.error("provide the benchmark batch directory or --self-test")
    try:
        return 0 if analyze(args.batch) else 1
    except (KeyError, OSError, ValueError) as error:
        parser.exit(2, f"{error}\n")


if __name__ == "__main__":
    raise SystemExit(main())
