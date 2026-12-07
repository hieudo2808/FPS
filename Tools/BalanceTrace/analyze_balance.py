"""Summarize the server balance traces emitted by BalanceTrace.cs."""

import argparse
from collections import Counter, defaultdict
import csv
import io
from pathlib import Path
from statistics import median


HEADER = "utc,run,chapter,partySize,event,player,a,b,c,d,text"
AMMO_THRESHOLD = 0.15


class PartyBalance:
    def __init__(self):
        self.killed_ammo = []
        self.factory_killed_ammo = []
        self.durations = {}
        self.implants = Counter()
        self.antidotes = 0
        self.damage = 0.0
        self.outside_damage = 0.0
        self.swaps = Counter()

    def record(self, row):
        event = row["event"]
        run, chapter, player = row["run"], row["chapter"], row["player"]
        player_chapter = (run, chapter, player)
        self.implants.setdefault(player_chapter, 0)

        if event == "tank_end":
            outcome = row["text"]
            if outcome == "killed" and row["a"]:
                ammo = float(row["a"])
                self.killed_ammo.append(ammo)
                if chapter == "Factory":
                    self.factory_killed_ammo.append(ammo)
            if outcome in ("killed", "reset"):
                # Each Tank emits one end row per player, with the same duration and encounter ID.
                self.durations[(run, row["d"])] = float(row["c"])
        elif event == "implant":
            self.implants[player_chapter] += 1
        elif event == "antidote":
            self.antidotes += 1
        elif event == "chapter_damage":
            self.damage += float(row["a"])
            self.outside_damage += float(row["b"])
        elif event == "weapon_swap":
            self.swaps[row["b"]] += 1


def read_trace(source):
    reader = csv.DictReader(source)
    if reader.fieldnames != HEADER.split(","):
        raise ValueError("unexpected balance trace header")
    yield from reader


def summarize(rows):
    parties = defaultdict(PartyBalance)
    for row in rows:
        if row["partySize"]:
            parties[int(row["partySize"])].record(row)
    return parties


def d5_02(ammo):
    return median(ammo) < AMMO_THRESHOLD if ammo else None


def outside_share(parties):
    damage = sum(party.damage for party in parties)
    return sum(party.outside_damage for party in parties) / damage if damage else None


def percent(value):
    return "n/a" if value is None else f"{value:.1%}"


def median_percent(values):
    return percent(median(values) if values else None)


def print_report(parties):
    for size, party in sorted(parties.items()):
        rule = d5_02(party.factory_killed_ammo)
        under_threshold = "n/a" if rule is None else "yes" if rule else "no"
        print(f"Party size {size}")
        print(f"  Median carried ammo at Tank kill: {median_percent(party.killed_ammo)}")
        print(f"  Factory median: {median_percent(party.factory_killed_ammo)} "
              f"(D5-02 under 0.15: {under_threshold})")
        print(f"  Median Tank duration (killed or reset): "
              f"{median(party.durations.values()):.1f} s" if party.durations else
              "  Median Tank duration (killed or reset): n/a")
        print(f"  Antidotes used: {party.antidotes}")
        print(f"  Outside-view share of damage: {percent(outside_share([party]))}")
        print("  Implants per observed player per chapter:")
        for (run, chapter, player), count in sorted(party.implants.items()):
            print(f"    {chapter or 'Unknown chapter'}, run {run}, player {player}: {count}")
        swaps = ", ".join(f"{gun}: {count}" for gun, count in sorted(party.swaps.items()))
        print(f"  Weapon swaps by destination gun: {swaps or 'none'}")

    solo = [party for size, party in parties.items() if size == 1]
    coop = [party for size, party in parties.items() if size > 1]
    print(f"Outside-view share of damage: solo {percent(outside_share(solo))}, "
          f"co-op {percent(outside_share(coop))}")


def self_test():
    sample = """2026-12-07T00:00:00Z,r1,Factory,2,tank_active,1,0.9,Vandal,,fight1,
2026-12-07T00:00:01Z,r1,Factory,2,tank_end,1,0.1,,10,fight1,killed
2026-12-07T00:00:01Z,r1,Factory,2,tank_end,2,0.16,,10,fight1,killed
2026-12-07T00:00:01Z,r1,Factory,2,tank_end,3,,,10,fight1,killed
2026-12-07T00:00:02Z,r1,Factory,2,tank_end,1,0.6,,0,fight2,skipped
2026-12-07T00:00:03Z,r1,Asylum,2,tank_end,1,0.8,,30,fight3,killed
2026-12-07T00:00:04Z,r1,Factory,2,implant,1,35,0,35,,
2026-12-07T00:00:04Z,r1,Factory,2,implant,1,35,35,70,,
2026-12-07T00:00:05Z,r1,Factory,2,antidote,1,40,70,30,,
2026-12-07T00:00:06Z,r1,Factory,2,weapon_swap,1,Vandal,Odin,34,68,"test, swap"
2026-12-07T00:00:07Z,r1,Factory,2,chapter_damage,1,30,6,,,
2026-12-07T00:00:07Z,r1,Factory,2,chapter_damage,2,70,19,,,
2026-12-07T00:00:07Z,r2,Factory,1,chapter_damage,1,10,5,,,
2026-12-07T00:00:07Z,r3,Factory,3,chapter_damage,1,25,0,,,
"""
    parties = summarize(read_trace(io.StringIO(HEADER + "\n" + sample)))
    pair = parties[2]
    assert median(pair.killed_ammo) == 0.16
    assert median(pair.factory_killed_ammo) == 0.13
    assert d5_02(pair.factory_killed_ammo) and d5_02([0.15]) is False and d5_02([]) is None
    assert median(pair.durations.values()) == 20
    assert pair.implants[("r1", "Factory", "1")] == 2
    assert pair.implants[("r1", "Factory", "2")] == 0
    assert pair.antidotes == 1 and pair.swaps == {"Odin": 1}
    assert outside_share([pair]) == 0.25
    assert outside_share([parties[1]]) == 0.5
    assert outside_share([pair, parties[3]]) == 0.2
    print("self-test OK")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("csv_files", metavar="CSV", nargs="*", type=Path)
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return
    if not args.csv_files:
        parser.error("provide one or more trace CSV files, or use --self-test")

    def rows():
        for path in args.csv_files:
            with path.open(encoding="utf-8-sig", newline="") as source:
                yield from read_trace(source)

    try:
        parties = summarize(rows())
    except (OSError, ValueError, csv.Error) as error:
        parser.error(str(error))
    print_report(parties)


if __name__ == "__main__":
    main()
