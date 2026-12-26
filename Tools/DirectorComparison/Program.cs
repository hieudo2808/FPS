// Compares AI Director pacing with fixed-timer spawning on a simulated squad.
// The pacing, pressure, difficulty, spawn-interval and overload rules are the game's own compiled
// classes (FPS.dll). The squad and the enemies are a simplified model: no map, no special infected.
//   dotnet run -c Release --project Tools/DirectorComparison -p:UnityManaged=<Editor>/Data/Managed/UnityEngine -- <mode> <outDir>
//   modes: calibrate | main | sweep | lull. Run it from the project folder.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text;
using FPS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
string mode = args.Length > 0 ? args[0] : "main";
string outDir = args.Length > 1 ? args[1] : ".";
Directory.CreateDirectory(outDir);
if (mode == "calibrate") Experiments.Calibrate();
else if (mode == "sweep") Experiments.Sweep(outDir);
else if (mode == "lull") Experiments.Lull(outDir);
else Experiments.Report(outDir);

enum Pacing { Timer, TimerMatched, HealthGate, DirectorFixed, Director }

sealed record Config(DifficultyLevel Level, int Players, float Dps, float HitChance, bool Resupply = true, bool Admission = true, float LaneGap = Experiments.LaneGap, bool WaitsForLull = false)
{
    public float TimerRate = Sim.CycleMeanRate;
}

sealed class Result
{
    public bool Wiped;
    public double Seconds, CrisisShare, QuietShare, PeakShare, LongestGap, RelaxShare, MeanIntensity, FinalMultiplier;
    public int Spawns, Kills, Downs, Deaths, Protections, Crises, CrisesContained, CrisisSpawns, Lulls;
}

static class Sim
{
    public const float Dt = 0.1f, Horizon = 900f;
    static readonly DirectorPolicy P = ReadPolicy();
    // Unity cannot create the policy asset here, so its fields are filled from the authored file.
    static DirectorPolicy ReadPolicy()
    {
        var policy = (DirectorPolicy)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(DirectorPolicy));
        var values = File.ReadLines("Assets/FPS/Features/AI/Content/AdaptiveDirectorPolicy.asset").Select(line => line.Trim().Split(": "))
            .Where(pair => pair.Length == 2).ToDictionary(pair => pair[0], pair => pair[1]);
        foreach (var field in typeof(DirectorPolicy).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly))
            field.SetValue(policy, Convert.ChangeType(values[field.Name], field.FieldType, CultureInfo.InvariantCulture));
        return policy;
    }
    // Mean spawn-rate multiplier over one uninterrupted Calm-to-Relax cycle: gives the timer the same budget.
    public static readonly float CycleMeanRate =
        (P.CalmDurationSeconds * P.CalmSpawnRateMultiplier + P.BuildUpDurationSeconds * P.BuildUpSpawnRateMultiplier
         + P.CombatDurationSeconds * P.CombatSpawnRateMultiplier + P.PeakDurationSeconds * P.PeakSpawnRateMultiplier)
        / (P.CalmDurationSeconds + P.BuildUpDurationSeconds + P.CombatDurationSeconds + P.PeakDurationSeconds + P.RelaxDurationSeconds);

    // EnemyScalingProfile.asset. A ScriptableObject cannot be created outside Unity.
    static readonly float[] PartyHealth = { 1f, 1.35f, 1.7f, 2.05f }, PartyDamage = { 1f, 1.08f, 1.15f, 1.2f }, PartySpawn = { 1f, 1.48f, 1.765f, 1.95f };

    sealed class Player
    {
        public ulong Id; public float Hp = 100, Skill, Bleed, Revive, Heal, Invulnerable, BusyLeft, NextBusy;
        public bool Down, Dead; public int Kits = 2, Helper = -1;
        public float WindowDamage, WindowExposure; public int WindowDowns;
        public double LastHit = -99; public Random Focus;
        public bool Up => !Down && !Dead;
    }
    sealed class Enemy { public int Target; public float Distance, Hp, Cooldown; }

    // The match reads its difficulty numbers from the same assets.
    static readonly DifficultyStats[] Stats = Array.ConvertAll(Enum.GetNames<DifficultyLevel>(), ReadStats);
    static DifficultyStats ReadStats(string level)
    {
        string path = Path.Combine("Assets/FPS/Features/AI/Content/Difficulty", $"StaticDifficulty_{level}.asset");
        var values = File.ReadLines(path).Select(line => line.Trim().Split(": ")).Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0]).ToDictionary(group => group.Key, group => group.Last()[1]);
        float Number(string name) => float.Parse(values[name], CultureInfo.InvariantCulture);
        return new DifficultyStats
        {
            hpMultiplier = Number("hpMultiplier"), damageMultiplier = Number("damageMultiplier"), speedMultiplier = Number("speedMultiplier"),
            maxConcurrentAttackers = (int)Number("maxConcurrentAttackers"), spawnIntervalMultiplier = Number("spawnIntervalMultiplier"),
            maxAliveMultiplier = Number("maxAliveMultiplier"), specialSpawnChance = Number("specialSpawnChance"), enableRubberBanding = values["enableRubberBanding"] == "1"
        };
    }

    static (float min, float max) Bounds(DifficultyLevel l) => l switch
    { DifficultyLevel.Easy => (.7f, 1f), DifficultyLevel.Hard => (.9f, 1.1f), DifficultyLevel.Pandemonium => (.95f, 1.1f), _ => (.85f, 1.1f) };

    public static Result Run(Config c, Pacing pacing, int seed)
    {
        // Separate streams, so every pacing rule meets the same squad and the same distractions.
        var squad = new Random(seed * 7919 + 1); var spawnRng = new Random(seed * 7919 + 2); var hitRng = new Random(seed * 7919 + 3);
        var stats = Stats[(int)c.Level];
        var (min, max) = Bounds(c.Level);
        var players = new Player[c.Players];
        for (int i = 0; i < players.Length; i++)
        {
            double g = Math.Sqrt(-2 * Math.Log(1 - squad.NextDouble())) * Math.Cos(2 * Math.PI * squad.NextDouble());
            players[i] = new Player { Id = (ulong)i + 1, Skill = (float)Math.Exp(.25 * g), Focus = new Random(seed * 7919 + 10 + i) };
            players[i].NextBusy = (float)(-32 * Math.Log(1 - players[i].Focus.NextDouble()));
        }
        var enemies = new List<Enemy>(64);
        var machine = new DirectorStateMachine(P);
        var pressure = new DirectorPressure(P);
        var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
        var spawner = new SpawnController();
        var snaps = new ActorPressureSnapshot[c.Players];
        bool isDirector = pacing is Pacing.Director or Pacing.DirectorFixed;
        float m = 1, spawnTimer = 0, idle = 0, separation = .3f, retryAt = -1; bool retried = false, rosterChanged = false;
        double t = 0, lastSpawn = -9, lastCrisis = -99, quietFor = 0; bool crisisOpen = false; int crisisDowns = 0;
        var r = new Result();
        int steps = (int)(Horizon / Dt), sampled = 0;
        var up = new List<int>(4);

        Span<int> attackers = stackalloc int[4], near = stackalloc int[4], soon = stackalloc int[4], coming = stackalloc int[4], assigned = stackalloc int[4];
        for (int step = 1; step <= steps; step++)
        {
            attackers.Clear(); near.Clear(); soon.Clear(); coming.Clear(); assigned.Clear();
            t = step * Dt;
            up.Clear(); for (int i = 0; i < players.Length; i++) if (players[i].Up) up.Add(i);

            // --- Enemies advance, retarget and attack, limited by the difficulty's concurrent attackers.
            float speed = 5.5f * stats.speedMultiplier;
            foreach (var e in enemies)
            {
                if (!players[e.Target].Up && up.Count > 0) { e.Target = up[spawnRng.Next(up.Count)]; e.Distance = Math.Max(e.Distance, 8); }
                e.Distance = Math.Max(1.5f, e.Distance - speed * Dt);
                e.Cooldown -= Dt;
                var p = players[e.Target]; int k = e.Target;
                assigned[k]++;
                if (e.Distance <= P.PressureThreatRadiusMetres) near[k]++;
                else if (e.Distance / speed <= 3) soon[k]++;
                if (e.Distance > P.PressureThreatRadiusMetres && e.Distance / speed <= 6) coming[k]++;
                if (e.Distance > 2 || !p.Up || attackers[k] >= stats.maxConcurrentAttackers) continue;
                attackers[k]++;
                if (e.Cooldown > 0) continue;
                e.Cooldown = 1.5f;
                if (p.Invulnerable > 0 || hitRng.NextDouble() >= c.HitChance) continue;
                float dmg = Math.Min(p.Hp, 10 * stats.damageMultiplier * PartyDamage[c.Players - 1]);
                p.Hp -= dmg; p.LastHit = t; p.Heal = 0; p.Revive = 0; p.WindowDamage += dmg / 100;
                pressure.RecordDamage(p.Id, t, dmg, 100);
                if (p.Hp > 0.01f) continue;
                p.Hp = 0; p.WindowDowns++; r.Downs++; crisisDowns++;
                pressure.RecordDown(p.Id, t);
                if (c.Players == 1) p.Dead = true; else { p.Down = true; p.Bleed = 30; }
            }

            // --- Players: distracted, reviving, healing or shooting the closest threat.
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                p.Invulnerable -= Dt;
                if (p.Dead) continue;
                if (p.Down)
                {
                    p.Bleed -= Dt;
                    if (p.Bleed <= 0) { p.Dead = true; p.Down = false; r.Deaths++; rosterChanged = true; }
                    continue;
                }
                p.NextBusy -= Dt;
                if (p.NextBusy <= 0 && p.BusyLeft <= 0 && (!c.WaitsForLull || quietFor >= 3)) p.BusyLeft = 8;            // reads a file or works a device
                if (p.BusyLeft > 0)
                {
                    p.BusyLeft -= Dt;
                    if (p.BusyLeft <= 0) p.NextBusy = (float)(-32 * Math.Log(1 - p.Focus.NextDouble()));
                }
                if (c.Resupply && step % 1200 == 0) p.Kits = Math.Min(2, p.Kits + 1);
                bool acted = false;
                if (attackers[i] == 0)
                {
                    int help = -1;
                    for (int j = 0; j < players.Length; j++)
                        if (players[j].Down && (players[j].Helper == i || players[j].Helper < 0 || !players[players[j].Helper].Up)) { help = j; break; }
                    if (help >= 0)
                    {
                        players[help].Helper = i; p.Revive += Dt; acted = true;
                        if (p.Revive >= 4 + 4)                                   // 4 s to get there, 4 s holding the key
                        { var q = players[help]; q.Down = false; q.Hp = 30; q.Invulnerable = 2; q.Helper = -1; p.Revive = 0; }
                    }
                    else if (p.Hp <= 50 && p.Kits > 0 && near[i] == 0)
                    {
                        p.Heal += Dt; acted = true;
                        if (p.Heal >= 3) { p.Hp = Math.Min(100, p.Hp + 50); p.Kits--; p.Heal = 0; }
                    }
                }
                else p.Revive = 0;
                if (acted) continue;
                Enemy best = null;
                foreach (var e in enemies)
                    if (e.Hp > 0 && e.Distance <= 30 && (e.Target == i || e.Distance > 2 || attackers[i] == 0)
                        && (best == null || (e.Target == i ? e.Distance : e.Distance + 6) < (best.Target == i ? best.Distance : best.Distance + 6))) best = e;
                if (best == null || p.BusyLeft > 0 && attackers[i] == 0) continue;
                pressure.RecordShot(p.Id, t);
                best.Hp -= c.Dps * p.Skill * Dt;
            }
            r.Kills += enemies.RemoveAll(e => e.Hp <= 0);

            // --- The same pressure sample is taken for every rule; only the Director acts on it.
            float weakest = 1, team = 0, recentDown = -1; bool protect = false, safe = true, busy = false; int participants = 0, fighters = 0;
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p.Dead) continue;
                participants++; if (p.Up) fighters++;
                float age = pressure.SecondsSinceDown(p.Id, t);
                if (age >= 0 && (recentDown < 0 || age < recentDown)) recentDown = age;
                var s = snaps[i] = pressure.Sample(p.Id, t, p.Hp / 100, near[i], p.Down, true);
                p.WindowExposure += s.ExposureSeconds;
                weakest = Math.Min(weakest, s.Health01); team = Math.Max(team, s.Intensity); protect |= s.Protect;
                safe &= s.RecoverySafe && near[i] == 0 && soon[i] == 0;
                busy |= s.ExposureSeconds > 0 || near[i] > 0 || p.Down;
            }
            if (fighters == 0) { r.Wiped = true; break; }
            idle = busy ? 0 : idle + Dt;

            DirectorDecision decision;
            if (isDirector)
            {
                var res = machine.Advance(Dt, new DirectorInput(weakest, c.Players > 1 ? separation : 0, idle, recentDown, enemies.Count, team, protect, safe, participants), DirectorRunState.Active, t);
                decision = res.Decision;
                if (res.PhaseChanged) { spawnTimer = 0; retryAt = -1; retried = false; }
                if (res.EnteredRelax)
                {
                    bool guarded = res.Reason == DirectorDecisionReason.Protection;
                    if (guarded) r.Protections++;
                    if (pacing == Pacing.Director)
                    {
                        var samples = players.Where(p => !p.Dead).Select(p => new PlayerPerformanceSample(p.Id, p.WindowDowns, p.WindowExposure, p.WindowDamage)).ToList();
                        bool allow = !guarded && !rosterChanged;
                        m = controller.Propose(m, samples, allow, min, max).Multiplier;
                    }
                    foreach (var p in players) { p.WindowDamage = p.WindowExposure = 0; p.WindowDowns = 0; }
                    rosterChanged = false;
                }
                if (res.Phase == DirectorPhase.Relax) r.RelaxShare += Dt;
            }
            else
            {
                bool gate = pacing == Pacing.HealthGate && (weakest <= P.WeakestHealthFloor01 || recentDown >= 0 && participants > fighters);
                decision = new DirectorDecision(DirectorPhase.Combat, gate ? 0 : c.TimerRate, false, false, 0, 0);
            }

            // --- Spawn request: same interval formula, population cap and overload rule for every pacing rule.
            float party = PartySpawn[Math.Clamp(participants, 1, 4) - 1];
            var spawn = spawner.Decide(decision, stats, m, enemies.Count, 30, participants, 2f / party, .5f, false, 1);
            if (!spawn.CanSpawn) { retryAt = -1; retried = false; if (isDirector && decision.SpawnRateMultiplier <= 0) spawnTimer = 0; }
            else
            {
                spawnTimer += Dt;
                if (spawnTimer >= spawn.IntervalSeconds * Math.Max(1f, participants / (float)fighters) && t >= retryAt)
                {
                    int target = -1; float bestCost = float.MaxValue;
                    // Shared doorways: the match admitted about 0.4 spawns/s in every spawning phase. Solo play has no such rule.
                    bool laneBusy = c.Admission && participants > 1 && t - lastSpawn < c.LaneGap;
                    for (int i = 0; i < players.Length; i++)
                    {
                        if (!players[i].Up || laneBusy) continue;
                        if (c.Admission && participants > 1 && DirectorLoad.Saturated(near[i], soon[i], coming[i] + soon[i], assigned[i], snaps[i].Damage3Seconds)) continue;
                        float cost = assigned[i] + (float)spawnRng.NextDouble();
                        if (cost < bestCost) { bestCost = cost; target = i; }
                    }
                    if (target < 0 && !retried) { retried = true; retryAt = (float)t + .5f; }
                    else
                    {
                        if (target >= 0)
                        {
                            enemies.Add(new Enemy { Target = target, Distance = (28 + 67 * (float)spawnRng.NextDouble()) * 1.3f, Hp = 100 * stats.hpMultiplier * PartyHealth[Math.Clamp(participants, 1, 4) - 1] });
                            r.Spawns++; if (t - lastCrisis <= 20) r.CrisisSpawns++;
                            r.LongestGap = Math.Max(r.LongestGap, t - Math.Max(0, lastSpawn)); lastSpawn = t;
                        }
                        spawnTimer = 0; retried = false; retryAt = -1;
                    }
                }
            }

            // --- Outcomes. "Crisis" uses its own thresholds, not the Director's protection flag.
            bool critical = weakest <= .3f; // includes anyone down
            if (critical) r.CrisisShare += Dt;
            if (critical && !crisisOpen && t - lastCrisis > 30) { r.Crises++; lastCrisis = t; crisisOpen = true; crisisDowns = 0; }
            if (crisisOpen && t - lastCrisis >= 30) { crisisOpen = false; if (crisisDowns == 0) r.CrisesContained++; }
            int nearby = 0; for (int i = 0; i < 4; i++) nearby += near[i];
            if (nearby == 0) { r.QuietShare += Dt; quietFor += Dt; if (quietFor >= 10 && quietFor - Dt < 10) r.Lulls++; } else quietFor = 0;
            if (team >= 50) r.PeakShare += Dt;
            r.MeanIntensity += team; sampled++;
        }
        r.LongestGap = Math.Max(r.LongestGap, t - Math.Max(0, lastSpawn));
        r.Seconds = t; r.FinalMultiplier = m; r.MeanIntensity /= Math.Max(1, sampled);
        r.CrisisShare /= t; r.QuietShare /= t; r.PeakShare /= t; r.RelaxShare /= t;
        return r;
    }
}

static class Experiments
{
    // Lowest calibration error against the match of 23/12/2026, see the calibrate mode.
    public const float Dps = 35, Hit = .7f, LaneGap = 2f;
    static Result[] Batch(Config c, Pacing p, int runs, int from = 0)
    {
        var o = new Result[runs];
        Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 4) }, i => o[i] = Sim.Run(c, p, from + i));
        return o;
    }
    static double Rate(Result[] r) => r.Sum(x => x.Spawns) / r.Sum(x => x.Seconds) * 60;

    // A constant timer whose achieved spawns per minute equal the Director's, on seeds not used for reporting.
    static Config Match(Config c, int runs)
    {
        double goal = Rate(Batch(c, Pacing.Director, runs, 1_000_000)); float lo = .02f, hi = 3f;
        for (int i = 0; i < 9; i++) { float mid = (lo + hi) / 2; if (Rate(Batch(c with { TimerRate = mid }, Pacing.Timer, runs, 1_000_000)) < goal) lo = mid; else hi = mid; }
        return c with { TimerRate = (lo + hi) / 2 };
    }

    public static void Calibrate()
    {
        Console.WriteLine("match 23/12 (Pandemonium, 4 players, ~15 active min): spawns/min 15.6 kills/min 13.7 protections 5 downs 6 seen on three of four machines, about 8 relax 31% mean max intensity 28, ended in a wipe");
        var fits = new List<(double error, string line)>();
        foreach (float gap in new[] { 1.5f, 2f, 2.5f }) foreach (float dps in new[] { 20f, 25, 30, 35, 40, 50, 60 }) foreach (float hit in new[] { .2f, .3f, .4f, .5f, .7f })
        {
            var r = Batch(new Config(DifficultyLevel.Pandemonium, 4, dps, hit, LaneGap: gap), Pacing.Director, 200, 2_000_000);
            double min = r.Sum(x => x.Seconds) / 60, spawn = r.Sum(x => x.Spawns) / min, kill = r.Sum(x => x.Kills) / min, prot = r.Sum(x => x.Protections) / min * 15,
                downs = r.Sum(x => x.Downs) / min * 15, relax = r.Average(x => x.RelaxShare), inten = r.Average(x => x.MeanIntensity);
            double E(double v, double goal) => Math.Pow(Math.Log(Math.Max(v, 1e-3) / goal), 2);
            fits.Add((E(spawn, 15.6) + E(kill, 13.7) + E(prot, 5) + E(downs, 8) + E(relax, .31) + E(inten, 28),
                $"gap {gap} dps {dps,3} hit {hit:F1} | spawn/min {spawn,5:F1} kill/min {kill,5:F1} prot/15m {prot,4:F1} downs/15m {downs,5:F1} relax {relax:F2} intensity {inten,4:F0} wiped {r.Average(x => x.Wiped ? 1 : 0):F2} t {r.Average(x => x.Seconds),4:F0}"));
        }
        foreach (var f in fits.OrderBy(f => f.error).Take(14)) Console.WriteLine($"{f.error:F3} {f.line}");
    }

    static readonly string Header = "level,players,dps,hit,resupply,admission,pacing,runs,wipe,wipe_lo,wipe_hi,survived_min,downs10,crisis_share,crises,contained,crisis_spawns,spawns_min,quiet_share,lulls10,peak_share,gap_median,gap_p95,stall60,intensity,relax_share,prot10,mult,timer_rate";
    static string Row(Config c, Pacing p, Result[] r)
    {
        int n = r.Length; double min = r.Sum(x => x.Seconds) / 60, w = r.Count(x => x.Wiped) / (double)n, z = 1.96, d = 1 + z * z / n;
        double mid = (w + z * z / (2 * n)) / d, half = z * Math.Sqrt(w * (1 - w) / n + z * z / (4.0 * n * n)) / d;
        var gaps = r.Select(x => x.LongestGap).OrderBy(x => x).ToArray(); double crises = Math.Max(1, r.Sum(x => x.Crises));
        // Crises cut off by a wipe count as not contained.
        return string.Join(",", c.Level, c.Players, c.Dps, c.HitChance, c.Resupply, c.Admission, p, n, w.ToString("F4"), (mid - half).ToString("F4"), (mid + half).ToString("F4"),
            (min / n).ToString("F2"), (r.Sum(x => x.Downs) / min * 10).ToString("F2"), r.Average(x => x.CrisisShare).ToString("F4"), (crises / n).ToString("F2"),
            (r.Sum(x => x.CrisesContained) / crises).ToString("F4"), (r.Sum(x => x.CrisisSpawns) / crises).ToString("F2"), (r.Sum(x => x.Spawns) / min).ToString("F2"),
            r.Average(x => x.QuietShare).ToString("F4"), (r.Sum(x => x.Lulls) / min * 10).ToString("F2"), r.Average(x => x.PeakShare).ToString("F4"),
            gaps[n / 2].ToString("F1"), gaps[(int)(n * .95)].ToString("F1"), r.Average(x => x.LongestGap > 60 ? 1 : 0).ToString("F4"),
            r.Average(x => x.MeanIntensity).ToString("F1"), r.Average(x => x.RelaxShare).ToString("F4"), (r.Sum(x => x.Protections) / min * 10).ToString("F2"),
            r.Average(x => x.FinalMultiplier).ToString("F3"), c.TimerRate.ToString("F3"));
    }

    static void All(Config c, int runs, StringBuilder csv)
    {
        var matched = Match(c, runs >= 1000 ? 300 : 100);
        foreach (Pacing p in Enum.GetValues<Pacing>())
        {
            var used = p == Pacing.TimerMatched ? matched : c;
            string row = Row(used, p, Batch(used, p, runs));
            csv.AppendLine(row); Console.WriteLine(row);
        }
    }

    public static void Report(string dir)
    {
        var csv = new StringBuilder(Header + "\n"); Console.WriteLine(Header);
        All(new Config(DifficultyLevel.Pandemonium, 4, Dps, Hit), 2000, csv);
        All(new Config(DifficultyLevel.Medium, 1, Dps, Hit), 2000, csv);
        File.WriteAllText(Path.Combine(dir, "main.csv"), csv.ToString());
    }

    // Same squad, but nobody starts reading until three quiet seconds have passed.
    public static void Lull(string dir)
    {
        var csv = new StringBuilder(Header + "\n");
        All(new Config(DifficultyLevel.Pandemonium, 4, Dps, Hit, WaitsForLull: true), 1000, csv);
        All(new Config(DifficultyLevel.Medium, 4, Dps, Hit, WaitsForLull: true), 1000, csv);
        All(new Config(DifficultyLevel.Medium, 4, Dps, Hit), 1000, csv);
        File.WriteAllText(Path.Combine(dir, "lull.csv"), csv.ToString());
    }

    public static void Sweep(string dir)
    {
        var csv = new StringBuilder(Header + "\n");
        foreach (var level in Enum.GetValues<DifficultyLevel>()) foreach (int n in new[] { 1, 2, 4 }) foreach (float s in new[] { .7f, 1f, 1.4f })
            All(new Config(level, n, Dps * s, Hit), 300, csv);
        // The next-best calibrations, then the two assumptions the model leans on most.
        foreach (var (gap, dps, hit) in new[] { (2f, 30f, .4f), (2f, 30f, .5f), (2.5f, 30f, .7f), (2.5f, 30f, .5f), (1.5f, 40f, .3f) })
            All(new Config(DifficultyLevel.Pandemonium, 4, dps, hit, LaneGap: gap), 300, csv);
        All(new Config(DifficultyLevel.Pandemonium, 4, Dps, Hit, Resupply: false), 300, csv);
        All(new Config(DifficultyLevel.Pandemonium, 4, Dps, Hit, Admission: false), 300, csv);
        File.WriteAllText(Path.Combine(dir, "sweep.csv"), csv.ToString());
    }
}
