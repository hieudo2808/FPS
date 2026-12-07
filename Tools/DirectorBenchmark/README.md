# Director benchmark

## Build

In Unity, save authored scenes and assets, select the Windows x64 target, then use
**Tools > FPS > Director > Build Benchmark Player**. The Development player uses
Mono and includes MainMenu, LobbyScene and GameScene. Find the player and its
manifest in `Builds/DirectorBenchmark/<build-id>/`. The build temporarily sets a
separate product name for benchmark preferences and campaign saves.

## Run

Wait until the machine is free. Each run uses four rendering player windows in
the background, with one Relay host and three clients on the same machine.
Online Services must be available. Save and close Unity before collecting
comparable runs. Use one runner at a time.

```powershell
python Tools/DirectorBenchmark/run_bench.py --player "Builds/DirectorBenchmark/<build-id>/FPS.exe" --out output/DirectorBenchmark
```

Defaults are three runs at populations 10, 30 and 70. Use `--runs` and
`--populations` to override them. `--allow-dirty` permits a dirty build or an
executable without a manifest. The runner prints a new batch directory for each
invocation and stores the per-run manifest when available, effective config,
player logs, machine monitoring, and raw fixture output together.

The workload uses Medium difficulty, adaptive applied, Very Low quality, D3D11,
960x540, a 60 FPS cap and vSync off. Each population warms up for 30 seconds
before 60 seconds of frame capture. Each run ends with 20 protection trials.

## Analyze

```powershell
python Tools/DirectorBenchmark/analyze_bench.py --self-test
python Tools/DirectorBenchmark/analyze_bench.py "output/DirectorBenchmark/<batch-directory>"
```

The analyzer writes `summary.json` in the batch directory. It reports nearest-rank
p95 per run and the median of those p95s. Every run must satisfy the Director p95
budget of 0.5 ms and the observed protection p95 budget of 200 ms. Each
protection trial must finish within 300 ms. A budget failure returns exit code 1.
Per-run CSVs retain the Director, pressure and whole-frame allocation counters.

The original V2 before/after result and methodology are in
[Reports/DirectorBenchmark-2026-11-20/v2](../../Reports/DirectorBenchmark-2026-11-20/v2/phuong-phap.md).
