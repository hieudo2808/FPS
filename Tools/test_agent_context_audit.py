import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from Tools import agent_context_audit as audit
from Tools import verify_campaign_session_recovery as recovery


def trial(case, arm, replicate, judge=0, primary=True):
    return {"case": case, "condition": arm, "replicate": replicate, "compile": True,
            "primary": primary, "probes": [True] * 4, "judge": judge}


class DecisionTests(unittest.TestCase):
    def test_larger_package_must_improve_by_two(self):
        runs = [trial("campaign", arm, trial_number, judge) for arm, judge in zip("CBA", (0, 1, 2))
                for trial_number in range(1, 4)]
        self.assertEqual(audit.choose_package(runs, ["campaign"]), "A")
        runs[-1]["primary"] = False
        self.assertEqual(audit.choose_package(runs, ["campaign"]), "C")

    def test_conflicting_task_medians_are_inconclusive(self):
        runs = [trial(case, arm, replicate, judge)
                for case, scores in (("campaign", (0, 2)), ("hud", (2, 0)))
                for arm, judge in zip("CB", scores) for replicate in range(1, 4)]
        self.assertIsNone(audit.choose_package(runs, ["campaign", "hud"]))

    def test_larger_package_cannot_win_on_higher_score_if_primary_fails(self):
        runs = [trial("campaign", arm, replicate, 2 if arm == "A" else 0,
                      primary=arm != "A" or replicate != 2)
                for arm in "CBA" for replicate in range(1, 4)]
        self.assertEqual(audit.choose_package(runs, ["campaign"]), "C")


class EvidenceTests(unittest.TestCase):
    def test_missing_scored_runs_fail_closed(self):
        with tempfile.TemporaryDirectory() as directory:
            evidence = Path(directory) / "evaluation.json"
            evidence.write_text('{"status":"blocked","blocker":"preflight failed"}', encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "No scored ablation: preflight failed"):
                audit.verify_evidence(evidence)

    def test_hash_changes_and_reused_artifacts_are_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)

            def artifact(name):
                (root / name).write_bytes(name.encode())
                return {"path": name, "sha256": audit.digest(name.encode())}

            runs = []
            for arm in "ABC":
                for replicate in range(1, 4):
                    run = trial("campaign", arm, replicate)
                    run.update(blind=True, leak=False)
                    for name in ("transcript", "judge_packet", "probe_result"):
                        run[name] = artifact(f"{arm}{replicate}-{name}")
                    runs.append(run)
            data = {"status": "scored", "worker_model": "worker", "judge_model": "judge",
                    "cases": ["campaign"], "hud_exclusion": "Synthetic test fixture",
                    "calibration": {"campaign": {"parent": False, "known_fix": True}},
                    "preregistration": artifact("protocol"), "runs": runs, "selected": "C"}
            evidence = root / "evaluation.json"
            evidence.write_text(json.dumps(data), encoding="utf-8")
            audit.verify_evidence(evidence)
            path = root / runs[0]["transcript"]["path"]
            path.write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "hash mismatch"):
                audit.verify_evidence(evidence)
            path.write_bytes(path.name.encode())
            runs[1]["transcript"] = runs[0]["transcript"]
            evidence.write_text(json.dumps(data), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "reused evidence path"):
                audit.verify_evidence(evidence)


class SaveGateTests(unittest.TestCase):
    def test_direct_save_gate_refuses_another_project_before_touching_scenes(self):
        with patch.object(recovery, "skill", return_value={"projectPath": str(recovery.PROJECT.parent)}) as skill:
            with self.assertRaisesRegex(RuntimeError, "serving another project"):
                recovery.save_clean_scenes("before")
            skill.assert_called_once_with("project_get_info")


if __name__ == "__main__":
    unittest.main()
