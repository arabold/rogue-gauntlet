"""Tests for the saved class fights. Run with python -m unittest discover -s scripts/balance."""
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import bot as B
import fights as F
import measured as X
import params as P


def fought(trials):
    return [dict(Lost=50, Health=100, Seconds=3.0, Killed=True) for _ in trials], []


class FightsTest(unittest.TestCase):
    def test_depths_cover_a_span_in_short_steps(self):
        for last in range(1, P.DEPTHS + 1):
            found = F.depths(1, last)
            self.assertEqual(found[0], 1)
            self.assertTrue(all(min(abs(d - f) for f in found) <= F.NEAR for d in range(1, last + 1)), (last, found))

    def test_every_pack_and_gatekeeper_is_fought_by_every_class_on_floors_it_appears_on(self):
        setups = F.setups()
        packs = {key for key, party in B.encounters().items() if any("/packs/" in str(o) for o in party["owners"])}
        for key in {s["party"] for s in setups}:
            self.assertEqual({s["kit"] for s in setups if s["party"] == key and s["move"]}, set(F.KITS))
        self.assertEqual({s["party"] for s in setups if not s["boss"]}, set(F.spans()) & packs)
        ends = [sum(P.REALMS[:i + 1]) for i in range(len(P.REALMS))]
        self.assertEqual(sorted({s["depth"] for s in setups if s["boss"]}), ends)
        self.assertTrue(all(1 <= s["depth"] <= P.DEPTHS for s in setups))

    def test_only_what_is_missing_or_changed_is_fought_again(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(F, "PATH", Path(folder) / "f.json"), \
                mock.patch.object(X, "play_all", side_effect=fought) as play:
            self.assertGreater(F.measure(["bat_flock"], progress=lambda _: None), 0)
            self.assertEqual(F.measure(["bat_flock"], progress=lambda _: None), 0)
            self.assertEqual(play.call_count, 1)
            self.assertEqual(F.load()[0]["fights"][0], [0.5, 3.0, True])
            real = F._hero_fingerprint
            with mock.patch.object(F, "_hero_fingerprint", side_effect=lambda cls: "new" if cls == "mage" else real(cls)):
                self.assertEqual({s["kit"][0] for s in F.missing(["bat_flock"])}, {"mage"})

    def test_immunities_count_against_a_class_hero_only(self):
        ghost = ["res://scenes/enemies/undead/ghost.tscn"]
        before = X.fingerprint(ghost), X.fingerprint(ghost, class_hero=True)
        read = Path.read_text
        with mock.patch.object(Path, "read_text", lambda path, *a, **k: read(path, *a, **k).replace("Immunities = Array[int]([10])", "Immunities = Array[int]([4])")):
            after = X.fingerprint(ghost), X.fingerprint(ghost, class_hero=True)
        self.assertEqual(before[0], after[0])
        self.assertNotEqual(before[1], after[1])

    def test_a_setup_whose_engine_failed_is_fought_again(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(F, "PATH", Path(folder) / "f.json"), \
                mock.patch.object(X, "play_all", side_effect=lambda t: ([None] * len(t), ["it failed"])):
            with self.assertRaises(RuntimeError):
                F.measure(["bat_flock"], progress=lambda _: None)
            self.assertEqual(F.load(), [])
            self.assertTrue(F.missing(["bat_flock"]))


if __name__ == "__main__":
    unittest.main()
