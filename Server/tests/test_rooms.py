"""Teacher rooms: describe -> preview -> send to the headsets, with limits that fit a whole room."""

import json

from fastapi.testclient import TestClient

from escapefire_edge import app as app_module
from escapefire_edge.app import SCENARIO_MAX_TOKENS, create_app
from escapefire_edge.llm import OllamaClient, ScriptedLLM
from escapefire_edge.scenario import TEMPLATES


def client(tmp_path, *outputs) -> TestClient:
    return TestClient(create_app(ScriptedLLM(list(outputs) or ["{}"]), log_dir=tmp_path))


def test_teacher_page_is_served(tmp_path):
    r = client(tmp_path).get("/teacher")
    assert r.status_code == 200 and "Gửi vào kính" in r.text and "PHÒNG MẪU" in r.text


def test_describe_preview_publish_then_the_headset_gets_that_room(tmp_path):
    room = dict(TEMPLATES["library"], title="Thư viện của thầy")
    c = client(tmp_path, json.dumps(room, ensure_ascii=False))
    assert c.get("/rooms/latest").status_code == 404
    preview = c.post("/scenario/generate", json={"prompt": "thư viện cháy giá sách"}).json()
    assert preview["source"] == "llm"
    assert c.get("/rooms/latest").status_code == 404, "a preview is not sent to the headsets"
    published = c.post("/rooms", json={"spec": preview["spec"], "prompt": "thư viện", "source": preview["source"]})
    assert published.status_code == 200
    latest = c.get("/rooms/latest").json()
    assert latest["spec"]["title"] == "Thư viện của thầy" and latest["id"] == published.json()["id"]


def test_newest_room_wins_and_survives_a_restart(tmp_path):
    c = client(tmp_path)
    c.post("/rooms", json={"spec": TEMPLATES["office"]})
    c.post("/rooms", json={"spec": TEMPLATES["canteen"]})
    (tmp_path / "rooms" / "broken.json").write_text("{", encoding="utf-8")
    again = client(tmp_path)
    assert again.get("/rooms/latest").json()["spec"]["room_type"] == "canteen"
    assert [r["room_type"] for r in again.get("/rooms").json()["rooms"]] == ["canteen", "office"]


def test_an_unsafe_room_cannot_be_published(tmp_path):
    bad = dict(TEMPLATES["lab"], extinguishers=[{"type": "WaterFoam", "count": 1}])  # water on electrical
    c = client(tmp_path)
    r = c.post("/rooms", json={"spec": bad})
    assert r.status_code == 422 and "no_suitable_extinguisher" in r.json()["detail"]
    assert c.get("/rooms/latest").status_code == 404


def test_room_without_furniture_does_not_crash(tmp_path):
    c = client(tmp_path)
    assert c.post("/rooms", json={"spec": dict(TEMPLATES["office"], furniture=None)}).status_code == 200
    assert c.get("/rooms/latest").json()["spec"]["furniture"] == []


def test_room_generation_has_room_sized_limits():
    app = create_app(log_dir=None, scenario_timeout_s=30.0)
    scenario, director = app.state.scenario_llm, app.state.director.llm
    assert scenario.num_predict == SCENARIO_MAX_TOKENS and scenario.timeout_s > 30.0
    assert director.num_predict == 400


def test_main_gives_room_generation_its_own_client(monkeypatch):
    import uvicorn

    seen = {}
    monkeypatch.setattr(app_module, "create_app", lambda llm, **kw: seen.update(llm=llm, **kw))
    monkeypatch.setattr(uvicorn, "run", lambda *a, **k: None)
    monkeypatch.setattr("sys.argv", ["app"])
    app_module.main()
    assert isinstance(seen["scenario_llm"], OllamaClient)
    assert seen["scenario_llm"].timeout_s >= 32.0 and seen["scenario_llm"].num_predict == SCENARIO_MAX_TOKENS
    assert seen["llm"].timeout_s == 10.0
