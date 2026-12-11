"""V8 Milestone M1 tests: structured form, JSON Schema, /rooms/extract, no-LLM builder, building_type & floor."""

from __future__ import annotations

import asyncio
import json
import subprocess
import sys
from pathlib import Path

import httpx
from fastapi.testclient import TestClient

from escapefire_edge import catalog
from escapefire_edge.app import create_app
from escapefire_edge.llm import OllamaClient, ScriptedLLM
from escapefire_edge.scenario import (
    TEMPLATES,
    ScenarioForm,
    ScenarioRequest,
    extract_json_schema,
    generate_scenario,
    scenario_json_schema,
    validate_scenario,
)


def _client(tmp_path, *outputs) -> TestClient:
    return TestClient(create_app(ScriptedLLM(list(outputs) or ["{}"]), log_dir=tmp_path))


def test_catalog_endpoint_exposes_building_types_and_rules(tmp_path):
    r = _client(tmp_path).get("/catalog")
    assert r.status_code == 200
    data = r.json()
    assert "mini_apartment" in data["scenario"]["building_types"]
    assert "room_types" in data["scenario"]
    assert "fire_sources" in data["scenario"]
    assert data["rules"] == catalog.rules()


def test_schemas_contain_catalog_enums():
    sc = catalog.scenario()
    s_schema = scenario_json_schema("office")
    assert s_schema["properties"]["room_type"]["enum"] == ["office"]
    assert set(s_schema["properties"]["building_type"]["enum"]) == set(sc["building_types"].keys())
    assert set(s_schema["properties"]["fire"]["properties"]["class"]["enum"]) == set(sc["fire_classes"].keys())
    assert s_schema["properties"]["learning_goals"]["items"]["enum"] == catalog.rules()

    e_schema = extract_json_schema()
    assert set(sc["room_types"].keys()).issubset(set(e_schema["properties"]["room_type"]["enum"]))
    assert set(sc["building_types"].keys()).issubset(set(e_schema["properties"]["building_type"]["enum"]))


def test_ollama_complete_structured_sends_schema_in_format(monkeypatch):
    captured = {}

    class FakeResponse:
        def raise_for_status(self):
            pass

        def json(self):
            return {"message": {"content": '{"room_type":"office"}'}}

    class FakeAsyncClient:
        def __init__(self, *args, **kwargs):
            pass

        async def __aenter__(self):
            return self

        async def __aexit__(self, *args):
            return False

        async def post(self, url, json):
            captured["url"] = url
            captured["payload"] = json
            return FakeResponse()

    monkeypatch.setattr(httpx, "AsyncClient", FakeAsyncClient)
    schema = scenario_json_schema("office")
    out = asyncio.run(OllamaClient().complete_structured("sys", "usr", schema))
    assert out == '{"room_type":"office"}'
    assert captured["payload"]["format"] == schema


def test_generate_from_form_without_llm_produces_valid_spec():
    form = ScenarioForm(
        building_type="mini_apartment",
        room_type="office",
        floor=4,
        fire_source="printer",
        npc_counts={"weak": 1, "panic": 1},
        level=2,
        learning_goals=["R01_ALARM_EARLY", "R02_POWER_OFF_FIRST"],
    )
    req = ScenarioRequest(prompt="", form=form, use_llm=False)
    llm = ScriptedLLM(["{}"])
    res = asyncio.run(generate_scenario(llm, req))
    assert res.ok and res.source == "form" and res.attempts == 0
    assert llm.calls == 0
    assert res.spec["building_type"] == "mini_apartment"
    assert res.spec["floor"] == 4
    assert res.spec["room_type"] == "office"
    assert res.spec["fire"] == {"source": "printer", "class": "E"}
    assert len(res.spec["npcs"]) == 2
    assert validate_scenario(res.spec) == []


def test_generate_with_form_pins_teacher_choices_over_llm_output():
    # Fake LLM tries to change room_type to canteen, fire.source to kitchen_counter, and add 3 unconscious NPCs.
    drifted = dict(
        TEMPLATES["canteen"],
        room_type="library",
        fire={"source": "bookshelf", "class": "A"},
        extinguishers=[{"type": "WaterFoam", "count": 1}],
        npcs=[{"role": "unconscious"}, {"role": "unconscious"}, {"role": "unconscious"}],
    )
    form = ScenarioForm(
        building_type="mini_apartment",
        floor=5,
        room_type="office",
        fire_source="printer",
        npc_counts={"weak": 1},
        level=1,
    )
    req = ScenarioRequest(prompt="", form=form, use_llm=True)
    res = asyncio.run(generate_scenario(ScriptedLLM([json.dumps(drifted, ensure_ascii=False)]), req))
    assert res.ok
    assert res.spec["building_type"] == "mini_apartment"
    assert res.spec["floor"] == 5
    assert res.spec["room_type"] == "office"
    assert res.spec["fire"] == {"source": "printer", "class": "E"}
    assert res.spec["npcs"] == [{"role": "weak"}]
    assert res.spec["extinguishers"][0]["type"] == "CO2"
    assert validate_scenario(res.spec) == []


def test_rooms_extract_endpoint_with_fake_llm_and_heuristic_fallback(tmp_path):
    extracted = {
        "building_type": "mini_apartment",
        "room_type": "office",
        "floor": 4,
        "fire_source": "printer",
        "fire_class": "E",
        "npc_counts": {"weak": 1},
        "level": 2,
    }
    c_ok = _client(tmp_path, json.dumps(extracted, ensure_ascii=False))
    r1 = c_ok.post("/rooms/extract", json={"text": "Chung cư mini tầng 4 cháy máy in"})
    assert r1.status_code == 200
    d1 = r1.json()
    assert d1["source"] == "llm"
    assert d1["form"]["building_type"] == "mini_apartment"
    assert d1["form"]["floor"] == 4
    assert d1["form"]["fire_source"] == "printer"

    c_bad = _client(tmp_path, "not valid json at all")
    r2 = c_bad.post("/rooms/extract", json={"text": "Thư viện tầng 2 cháy giá sách, có người hoảng loạn"})
    assert r2.status_code == 200
    d2 = r2.json()
    assert d2["source"] == "heuristic"
    assert d2["form"]["room_type"] == "library"
    assert d2["form"]["floor"] == 2
    assert d2["form"]["fire_source"] == "bookshelf"
    assert d2["form"]["npc_counts"] == {"panic": 1}


def test_validate_scenario_building_type_and_floor():
    good = dict(TEMPLATES["office"], building_type="mini_apartment", floor=5)
    assert validate_scenario(good) == []
    bad_bt = dict(TEMPLATES["office"], building_type="spaceship")
    assert validate_scenario(bad_bt) == ["unknown_building_type:spaceship"]
    bad_fl = dict(TEMPLATES["office"], floor=0)
    assert validate_scenario(bad_fl) == ["bad_floor"]


def test_room_authoring_benchmark_dry_run_exits_zero():
    server_dir = Path(__file__).resolve().parents[1]
    proc = subprocess.run(
        [sys.executable, "bench/room_authoring_benchmark.py", "--dry-run"],
        cwd=str(server_dir),
        capture_output=True,
        text=True,
        encoding="utf-8",
    )
    assert proc.returncode == 0, proc.stderr
    assert "A: Câu tự do" in proc.stdout and "B: Form + LLM có schema" in proc.stdout
