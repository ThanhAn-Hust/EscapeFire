"""The room benchmark's expected answers: one per prompt, each possible in the catalog."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "bench"))

from scenario_benchmark import SETS, matches  # noqa: E402

from escapefire_edge import catalog  # noqa: E402


def test_every_prompt_has_a_reachable_expected_answer():
    cfg = catalog.scenario()
    for prompt, (room, fire) in [case for cases in SETS.values() for case in cases]:
        classes = {c for source, c in cfg["fire_sources"].items() if source in cfg["room_types"][room]["categories"]}
        assert fire is None or fire in classes, prompt


def test_held_out_set_shares_no_prompt_with_the_original():
    assert len(SETS["original"]) == len(SETS["heldout"]) == 20
    assert not {p for p, _ in SETS["original"]} & {p for p, _ in SETS["heldout"]}


def test_matches_judges_room_and_fire_separately():
    spec = {"room_type": "library", "fire": {"class": "A"}}
    assert matches(spec, ("library", "A")) == (True, True)
    assert matches(spec, ("office", "A")) == (False, True)
    assert matches(spec, ("library", "E")) == (True, False)
    assert matches(spec, ("library", None)) == (True, True)
