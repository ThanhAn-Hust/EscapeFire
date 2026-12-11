"""Prompt -> ScenarioSpec (plan V4.1-V4.3): a teacher types a sentence, the LLM writes a room spec from the shared
catalog, the Tier-1 validator checks it against PCCC / layout rules, one repair round, then a safe template fallback.

ScenarioSpec:
  {"title": "...", "room_type": "library", "width_m": 10, "depth_m": 8,
   "exits": [{"wall": "south", "position": 0.5}],
   "furniture": [{"category": "bookshelf", "count": 6}, ...],
   "fire": {"source": "bookshelf", "class": "A"},
   "extinguishers": [{"type": "WaterFoam", "count": 1}],
   "npcs": [{"role": "weak"}],
   "learning_goals": ["R03_RIGHT_AGENT"], "level": 1}

The headset re-checks the spec (ScenarioValidator.cs, same error codes, fixtures in tests/fixtures/scenario_cases.json)
and then the real layout: every free cell, the fire, the NPCs and the extinguishers must reach an exit (grid path).
"""

from __future__ import annotations

import asyncio
import copy
import json
import re
import time
import unicodedata

from pydantic import BaseModel, Field, model_validator

from . import catalog
from .challenge import extract_json
from .llm import LLMClient

TITLE_MAX = 60


def _num(value) -> float | None:
    try:
        return float(value)
    except (TypeError, ValueError):
        return None


def validate_scenario(spec: dict | None) -> list[str]:
    """Returns error codes (empty list = valid). Order matters: the first error is compared with the headset."""
    if not isinstance(spec, dict):
        return ["not_object"]
    cfg = catalog.scenario()
    errors: list[str] = []

    room = str(spec.get("room_type", "")).strip().lower()
    if room not in cfg["room_types"]:
        return [f"unknown_room_type:{room or '<missing>'}"]

    w, d = _num(spec.get("width_m")), _num(spec.get("depth_m"))
    if w is None or not cfg["width_m"]["min"] <= w <= cfg["width_m"]["max"]:
        errors.append("bad_width")
    if d is None or not cfg["depth_m"]["min"] <= d <= cfg["depth_m"]["max"]:
        errors.append("bad_depth")
    area = (w or 0) * (d or 0)

    exits = spec.get("exits")
    if not isinstance(exits, list) or not exits:
        errors.append("no_exit")
        exits = []
    elif len(exits) > cfg["max_exits"]:
        errors.append("too_many_exits")
    seen = set()
    for e in exits:
        wall = str((e or {}).get("wall", "")).lower() if isinstance(e, dict) else ""
        pos = _num(e.get("position")) if isinstance(e, dict) else None
        if wall not in cfg["walls"] or pos is None or not 0.1 <= pos <= 0.9:
            errors.append("bad_exit")
            continue
        if (wall, round(pos, 1)) in seen:
            errors.append("duplicate_exit")
        seen.add((wall, round(pos, 1)))
    if area > cfg["two_exits_above_m2"] and len(exits) < 2:
        errors.append("needs_two_exits")

    allowed = cfg["room_types"][room]["categories"]
    cover = 0.0
    furniture = spec.get("furniture") or []
    if not isinstance(furniture, list):
        errors.append("bad_furniture")
        furniture = []
    for f in furniture:
        cat = str((f or {}).get("category", "")).lower() if isinstance(f, dict) else ""
        count = _num(f.get("count")) if isinstance(f, dict) else None
        if cat not in cfg["categories"]:
            errors.append(f"unknown_category:{cat or '<missing>'}")
            continue
        if cat not in allowed:
            errors.append(f"category_not_in_room:{cat}")
            continue
        if count is None or count < 1 or count > 20 or count != int(count):
            errors.append(f"bad_count:{cat}")
            continue
        c = cfg["categories"][cat]
        cover += c["w"] * c["d"] * count
    if area > 0 and cover > cfg["max_furniture_cover"] * area:
        errors.append("too_crowded")

    fire = spec.get("fire")
    fire_class = ""
    if not isinstance(fire, dict):
        errors.append("no_fire")
    else:
        source = str(fire.get("source", "")).lower()
        fire_class = str(fire.get("class", "")).upper()
        if source not in cfg["fire_sources"]:
            errors.append(f"unknown_fire_source:{source or '<missing>'}")
        elif source not in allowed:
            errors.append(f"fire_source_not_in_room:{source}")
        elif fire_class != cfg["fire_sources"][source]:
            errors.append(f"wrong_fire_class:{source}={cfg['fire_sources'][source]}")

    ext = spec.get("extinguishers")
    if not isinstance(ext, list) or not ext:
        errors.append("no_extinguisher")
        ext = []
    suitable = False
    for x in ext:
        kind = str((x or {}).get("type", "")) if isinstance(x, dict) else ""
        count = _num(x.get("count", 1)) if isinstance(x, dict) else None
        if kind not in cfg["extinguishers"]:
            errors.append(f"unknown_extinguisher:{kind or '<missing>'}")
            continue
        if count is None or not 1 <= count <= 3:
            errors.append(f"bad_count:{kind}")
            continue
        if fire_class in cfg["extinguishers"][kind]["classes"]:
            suitable = True
    if ext and fire_class and not suitable:
        errors.append("no_suitable_extinguisher")

    npcs = spec.get("npcs") or []
    if not isinstance(npcs, list) or len(npcs) > cfg["max_npcs"]:
        errors.append("too_many_npcs")
        npcs = []
    for n in npcs:
        role = str((n or {}).get("role", "")).lower() if isinstance(n, dict) else ""
        if role not in cfg["npc_roles"]:
            errors.append(f"unknown_npc_role:{role or '<missing>'}")

    goals = spec.get("learning_goals") or []
    if not isinstance(goals, list) or not goals:
        errors.append("no_learning_goal")
    else:
        for g in goals:
            if str(g).upper() not in catalog.rules():
                errors.append(f"unknown_rule:{g}")

    level = _num(spec.get("level", 1))
    if level is None or level not in (1, 2, 3):
        errors.append("bad_level")
    title = str(spec.get("title", "")).strip()
    if not title or len(title) > TITLE_MAX:
        errors.append("bad_title")
    if "building_type" in spec and spec["building_type"] is not None:
        bt = str(spec["building_type"]).strip().lower()
        if bt not in cfg.get("building_types", {}):
            errors.append(f"unknown_building_type:{bt or '<missing>'}")
    if "floor" in spec and spec["floor"] is not None:
        fl = _num(spec["floor"])
        fr = cfg.get("floor_range", {"min": 1, "max": 30})
        if fl is None or fl != int(fl) or not fr["min"] <= fl <= fr["max"]:
            errors.append("bad_floor")
    return errors


def normalize(spec: dict) -> dict:
    """Canonical casing so the headset gets exactly what the validator accepted."""
    s = copy.deepcopy(spec)
    s["room_type"] = str(s["room_type"]).lower()
    s["fire"]["source"] = str(s["fire"]["source"]).lower()
    s["fire"]["class"] = str(s["fire"]["class"]).upper()
    s["furniture"] = s.get("furniture") or []
    for f in s["furniture"]:
        f["category"] = str(f["category"]).lower()
        f["count"] = int(f["count"])
    for x in s["extinguishers"]:
        x["count"] = int(x.get("count", 1))
    s["npcs"] = [{"role": str(n["role"]).lower()} for n in s.get("npcs") or []]
    s["learning_goals"] = [str(g).upper() for g in s["learning_goals"]]
    s["level"] = int(s.get("level", 1))
    if "building_type" in s and s["building_type"] is not None:
        s["building_type"] = str(s["building_type"]).strip().lower()
    if "floor" in s and s["floor"] is not None:
        s["floor"] = int(s["floor"])
    return s


# ---------------------------------------------------------------------------------------------------- templates

TEMPLATES: dict[str, dict] = {
    "lab": {"title": "Phòng máy tính — cháy tủ server", "room_type": "lab", "width_m": 10, "depth_m": 8,
            "exits": [{"wall": "south", "position": 0.5}, {"wall": "north", "position": 0.8}],
            "furniture": [{"category": "computer_desk", "count": 6}, {"category": "chair", "count": 6},
                          {"category": "server_rack", "count": 2}, {"category": "cabinet", "count": 1}],
            "fire": {"source": "server_rack", "class": "E"}, "extinguishers": [{"type": "CO2", "count": 1}],
            "npcs": [{"role": "weak"}], "learning_goals": ["R02_POWER_OFF_FIRST", "R03_RIGHT_AGENT"], "level": 1},
    "library": {"title": "Thư viện — cháy giá sách", "room_type": "library", "width_m": 12, "depth_m": 9,
                "exits": [{"wall": "south", "position": 0.3}, {"wall": "east", "position": 0.6}],
                "furniture": [{"category": "bookshelf", "count": 6}, {"category": "table", "count": 3},
                              {"category": "chair", "count": 8}],
                "fire": {"source": "bookshelf", "class": "A"}, "extinguishers": [{"type": "WaterFoam", "count": 1}],
                "npcs": [{"role": "panic"}], "learning_goals": ["R03_RIGHT_AGENT", "R07_STAY_LOW"], "level": 1},
    "office": {"title": "Văn phòng — cháy máy in", "room_type": "office", "width_m": 9, "depth_m": 7,
               "exits": [{"wall": "west", "position": 0.5}, {"wall": "east", "position": 0.5}],
               "furniture": [{"category": "desk", "count": 4}, {"category": "chair", "count": 4},
                             {"category": "printer", "count": 1}, {"category": "cabinet", "count": 2}],
               "fire": {"source": "printer", "class": "E"}, "extinguishers": [{"type": "CO2", "count": 1}],
               "npcs": [], "learning_goals": ["R02_POWER_OFF_FIRST"], "level": 1},
    "canteen": {"title": "Căng-tin — cháy bếp", "room_type": "canteen", "width_m": 12, "depth_m": 10,
                "exits": [{"wall": "south", "position": 0.5}, {"wall": "north", "position": 0.5}],
                "furniture": [{"category": "table", "count": 4}, {"category": "chair", "count": 10},
                              {"category": "kitchen_counter", "count": 2}, {"category": "fridge", "count": 1}],
                "fire": {"source": "kitchen_counter", "class": "B"}, "extinguishers": [{"type": "CO2", "count": 1}],
                "npcs": [{"role": "weak"}], "learning_goals": ["R03_RIGHT_AGENT"], "level": 2},
    "workshop": {"title": "Xưởng — cháy tủ hóa chất", "room_type": "workshop", "width_m": 11, "depth_m": 8,
                 "exits": [{"wall": "south", "position": 0.5}, {"wall": "west", "position": 0.4}],
                 "furniture": [{"category": "drafting_table", "count": 3}, {"category": "chemical_cabinet", "count": 2},
                               {"category": "cardboard_boxes", "count": 3}, {"category": "chair", "count": 3}],
                 "fire": {"source": "chemical_cabinet", "class": "B"}, "extinguishers": [{"type": "CO2", "count": 1}],
                 "npcs": [{"role": "unconscious"}], "learning_goals": ["R03_RIGHT_AGENT", "R09_RESCUE_KEEP_LOW"], "level": 2},
}

_KEYWORDS = {
    "library": ("thu vien", "sach", "library"),
    "canteen": ("can tin", "cang tin", "bep", "nha an", "canteen", "kitchen"),
    "workshop": ("xuong", "hoa chat", "workshop", "co khi"),
    "office": ("van phong", "office", "may in"),
    "lab": ("phong may", "lab", "server", "thi nghiem", "may tinh"),
}


def _plain(text: str) -> str:
    t = unicodedata.normalize("NFD", text.lower().replace("đ", "d"))
    return "".join(c for c in t if unicodedata.category(c) != "Mn")


def template_for(prompt: str) -> dict:
    p = _plain(prompt)
    for room, words in _KEYWORDS.items():
        if any(w in p for w in words):
            return copy.deepcopy(TEMPLATES[room])
    return copy.deepcopy(TEMPLATES["lab"])


# ---------------------------------------------------------------------------------------------------- LLM generation

def _suitable_extinguishers(fire_class: str) -> list[str]:
    return [k for k, v in catalog.scenario()["extinguishers"].items() if fire_class in v["classes"]]


def _extinguisher_rule(fire_class: str) -> str:
    return f"cháy lớp {fire_class} thì extinguishers phải có type {' hoặc '.join(_suitable_extinguishers(fire_class))}"


def _system_prompt() -> str:
    cfg = catalog.scenario()
    rooms = "\n".join(f"- {k} ({v['name']}): đồ đạc được dùng: {', '.join(v['categories'])}" for k, v in cfg["room_types"].items())
    sources = ", ".join(f"{k}={v}" for k, v in cfg["fire_sources"].items())
    ext = "; ".join(_extinguisher_rule(c) for c in cfg["fire_classes"])
    classes = ", ".join(f"{k}: {v}" for k, v in cfg["fire_classes"].items())
    example = TEMPLATES["library"]
    import json as _json
    return f"""Bạn thiết kế PHÒNG DIỄN TẬP PCCC cho thực tế ảo theo mô tả của giảng viên. Chỉ dùng danh mục dưới đây.

LOẠI PHÒNG VÀ ĐỒ ĐẠC:
{rooms}
NGUỒN CHÁY (loại đồ = lớp cháy): {sources}
LỚP CHÁY: {classes}
BÌNH CHỮA CHÁY (chọn theo lớp cháy, chọn sai bị từ chối): {ext}.
NPC: role weak (còn tỉnh, yếu), unconscious (bất tỉnh), panic (hoảng loạn); tối đa {cfg['max_npcs']}.
MỤC TIÊU HỌC (mã luật): {', '.join(catalog.rules())}

RÀNG BUỘC:
- Rộng {cfg['width_m']['min']}-{cfg['width_m']['max']} m, sâu {cfg['depth_m']['min']}-{cfg['depth_m']['max']} m; phòng > {cfg['two_exits_above_m2']} m² phải có >= 2 lối ra; lối ra: wall north|south|east|west, position 0.1-0.9.
- Đồ đạc chiếm tối đa {int(cfg['max_furniture_cover'] * 100)}% diện tích sàn; mỗi loại 1-20 cái; nguồn cháy phải là đồ có trong phòng.
- level 1-3. title <= {TITLE_MAX} ký tự.

Đầu ra là MỘT JSON đúng dạng ví dụ:
{_json.dumps(example, ensure_ascii=False)}"""


SCENARIO_SYSTEM = _system_prompt()


class ScenarioForm(BaseModel):
    building_type: str | None = None
    room_type: str | None = None
    floor: int | None = Field(default=None, ge=1, le=30)
    fire_source: str | None = None
    fire_class: str | None = None
    npc_counts: dict[str, int] | None = None
    level: int | None = Field(default=None, ge=1, le=3)
    learning_goals: list[str] | None = None
    width_m: float | None = None
    depth_m: float | None = None
    title: str | None = None


class ScenarioRequest(BaseModel):
    prompt: str = Field(default="", max_length=500)
    level: int = Field(default=1, ge=1, le=3)
    form: ScenarioForm | None = None
    use_llm: bool = True

    @model_validator(mode="after")
    def _prompt_or_form(self) -> "ScenarioRequest":
        if self.form is None and len(self.prompt.strip()) < 3:
            raise ValueError("prompt must be at least 3 characters when form is not provided")
        return self


class ScenarioResponse(BaseModel):
    ok: bool
    spec: dict
    source: str  # "llm" | "llm_repaired" | "form" | "form_fallback" | "template"
    errors: list[str] = Field(default_factory=list)  # errors of the last rejected LLM attempt
    attempts: int = 0
    latency_ms: float = 0.0


class ExtractRequest(BaseModel):
    text: str = Field(min_length=3, max_length=500)


class ExtractResponse(BaseModel):
    ok: bool
    form: ScenarioForm
    source: str  # "llm" | "heuristic"
    latency_ms: float = 0.0


def scenario_json_schema(room_type: str | None = None) -> dict:
    """JSON Schema for Ollama >= 0.5 structured output (`format` parameter)."""
    cfg = catalog.scenario()
    room_keys = [room_type] if room_type and room_type in cfg["room_types"] else list(cfg["room_types"].keys())
    allowed_cats = (
        list(cfg["room_types"][room_type]["categories"])
        if room_type and room_type in cfg["room_types"]
        else list(cfg["categories"].keys())
    )
    allowed_sources = [s for s in cfg["fire_sources"] if s in allowed_cats] or list(cfg["fire_sources"].keys())
    return {
        "type": "object",
        "required": ["title", "room_type", "width_m", "depth_m", "exits", "furniture", "fire", "extinguishers", "npcs", "learning_goals", "level"],
        "properties": {
            "title": {"type": "string"},
            "building_type": {"type": "string", "enum": list(cfg.get("building_types", {}).keys())},
            "floor": {"type": "integer", "minimum": cfg.get("floor_range", {}).get("min", 1), "maximum": cfg.get("floor_range", {}).get("max", 30)},
            "room_type": {"type": "string", "enum": room_keys},
            "width_m": {"type": "number", "minimum": cfg["width_m"]["min"], "maximum": cfg["width_m"]["max"]},
            "depth_m": {"type": "number", "minimum": cfg["depth_m"]["min"], "maximum": cfg["depth_m"]["max"]},
            "exits": {
                "type": "array",
                "minItems": 1,
                "maxItems": cfg["max_exits"],
                "items": {
                    "type": "object",
                    "required": ["wall", "position"],
                    "properties": {
                        "wall": {"type": "string", "enum": list(cfg["walls"])},
                        "position": {"type": "number", "minimum": 0.1, "maximum": 0.9},
                    },
                },
            },
            "furniture": {
                "type": "array",
                "items": {
                    "type": "object",
                    "required": ["category", "count"],
                    "properties": {
                        "category": {"type": "string", "enum": allowed_cats},
                        "count": {"type": "integer", "minimum": 1, "maximum": 20},
                    },
                },
            },
            "fire": {
                "type": "object",
                "required": ["source", "class"],
                "properties": {
                    "source": {"type": "string", "enum": allowed_sources},
                    "class": {"type": "string", "enum": list(cfg["fire_classes"].keys())},
                },
            },
            "extinguishers": {
                "type": "array",
                "minItems": 1,
                "items": {
                    "type": "object",
                    "required": ["type", "count"],
                    "properties": {
                        "type": {"type": "string", "enum": list(cfg["extinguishers"].keys())},
                        "count": {"type": "integer", "minimum": 1, "maximum": 3},
                    },
                },
            },
            "npcs": {
                "type": "array",
                "maxItems": cfg["max_npcs"],
                "items": {
                    "type": "object",
                    "required": ["role"],
                    "properties": {
                        "role": {"type": "string", "enum": list(cfg["npc_roles"])},
                    },
                },
            },
            "learning_goals": {
                "type": "array",
                "minItems": 1,
                "items": {"type": "string", "enum": catalog.rules()},
            },
            "level": {"type": "integer", "enum": [1, 2, 3]},
        },
    }


def _pick_fire_source(cfg: dict, room_type: str, fire_source: str | None, fire_class: str | None) -> tuple[str, str]:
    allowed = cfg["room_types"][room_type]["categories"]
    sources = cfg["fire_sources"]
    if fire_source:
        src = fire_source.strip().lower()
        if src in sources and src in allowed:
            return src, sources[src]
    if fire_class:
        fc = fire_class.strip().upper()
        for src in allowed:
            if sources.get(src) == fc:
                return src, fc
    for src in allowed:
        if src in sources:
            return src, sources[src]
    return TEMPLATES[room_type]["fire"]["source"], TEMPLATES[room_type]["fire"]["class"]


def _ensure_suitable_extinguishers(cfg: dict, spec: dict) -> None:
    fire_class = spec["fire"]["class"]
    suitable = _suitable_extinguishers(fire_class)
    if not suitable:
        return
    exts = spec.get("extinguishers") or []
    if any(isinstance(x, dict) and x.get("type") in suitable for x in exts):
        return
    spec["extinguishers"] = [{"type": suitable[0], "count": 1}]


def _npcs_from_counts(cfg: dict, counts: dict[str, int]) -> list[dict]:
    roles = cfg["npc_roles"]
    out: list[dict] = []
    for role in roles:
        n = max(0, int(counts.get(role, 0) or 0))
        for _ in range(n):
            if len(out) >= cfg["max_npcs"]:
                return out
            out.append({"role": role})
    return out


def build_from_form(form: ScenarioForm, note: str = "") -> dict:
    """Deterministic no-LLM builder: turns a ScenarioForm into a valid ScenarioSpec."""
    cfg = catalog.scenario()
    room_type = (form.room_type or "").strip().lower()
    if room_type not in cfg["room_types"]:
        room_type = template_for(note)["room_type"]
    spec = copy.deepcopy(TEMPLATES[room_type])

    if form.building_type and form.building_type.strip().lower() in cfg.get("building_types", {}):
        spec["building_type"] = form.building_type.strip().lower()
    if form.floor is not None:
        fr = cfg.get("floor_range", {"min": 1, "max": 30})
        spec["floor"] = max(fr["min"], min(fr["max"], int(form.floor)))
    if form.level in (1, 2, 3):
        spec["level"] = int(form.level)
    if form.width_m is not None:
        spec["width_m"] = max(cfg["width_m"]["min"], min(cfg["width_m"]["max"], float(form.width_m)))
    if form.depth_m is not None:
        spec["depth_m"] = max(cfg["depth_m"]["min"], min(cfg["depth_m"]["max"], float(form.depth_m)))
    if spec["width_m"] * spec["depth_m"] > cfg["two_exits_above_m2"] and len(spec["exits"]) < 2:
        spec["exits"].append({"wall": "north", "position": 0.5})

    src, fc = _pick_fire_source(cfg, room_type, form.fire_source, form.fire_class)
    spec["fire"] = {"source": src, "class": fc}
    _ensure_suitable_extinguishers(cfg, spec)

    if form.npc_counts is not None:
        spec["npcs"] = _npcs_from_counts(cfg, form.npc_counts)
    if form.learning_goals:
        valid_rules = set(catalog.rules())
        goals = [g.strip().upper() for g in form.learning_goals if g and g.strip().upper() in valid_rules]
        if goals:
            spec["learning_goals"] = goals

    if form.title and form.title.strip():
        spec["title"] = form.title.strip()[:TITLE_MAX]
    else:
        room_name = cfg["room_types"][room_type]["name"]
        bt_key = spec.get("building_type")
        bt_name = cfg.get("building_types", {}).get(bt_key, "") if bt_key else ""
        fl_part = f" tầng {spec['floor']}" if "floor" in spec else ""
        prefix = f"{bt_name} — " if bt_name else ""
        spec["title"] = f"{prefix}{room_name}{fl_part} (cháy {fc})"[:TITLE_MAX]

    return normalize(spec)


def _pin_form_fields(spec: dict, form: ScenarioForm) -> dict:
    """Pins teacher-selected form fields onto an LLM-generated spec so the LLM cannot override them."""
    cfg = catalog.scenario()
    s = copy.deepcopy(spec)
    if form.room_type and form.room_type.strip().lower() in cfg["room_types"]:
        s["room_type"] = form.room_type.strip().lower()
    room_type = str(s.get("room_type", "")).strip().lower()
    if form.building_type and form.building_type.strip().lower() in cfg.get("building_types", {}):
        s["building_type"] = form.building_type.strip().lower()
    if form.floor is not None:
        s["floor"] = int(form.floor)
    if form.level in (1, 2, 3):
        s["level"] = int(form.level)
    if form.width_m is not None:
        s["width_m"] = float(form.width_m)
    if form.depth_m is not None:
        s["depth_m"] = float(form.depth_m)
    if form.title and form.title.strip():
        s["title"] = form.title.strip()[:TITLE_MAX]
    if form.npc_counts is not None:
        s["npcs"] = _npcs_from_counts(cfg, form.npc_counts)
    if form.learning_goals:
        valid_rules = set(catalog.rules())
        goals = [g.strip().upper() for g in form.learning_goals if g and g.strip().upper() in valid_rules]
        if goals:
            s["learning_goals"] = goals
    if (form.fire_source or form.fire_class) and room_type in cfg["room_types"]:
        src, fc = _pick_fire_source(cfg, room_type, form.fire_source, form.fire_class)
        s["fire"] = {"source": src, "class": fc}
        _ensure_suitable_extinguishers(cfg, s)
    return s


def _form_prompt(req: ScenarioRequest) -> str:
    if req.form is None:
        return f"Mô tả của giảng viên: {req.prompt}\nCấp độ mong muốn: {req.level}\nHãy viết ScenarioSpec JSON."
    fixed = req.form.model_dump(exclude_none=True)
    if "level" not in fixed:
        fixed["level"] = req.level
    lines = [
        f"Giảng viên đã chọn sẵn các trường cố định sau (KHÔNG được thay đổi): {json.dumps(fixed, ensure_ascii=False)}",
    ]
    if req.prompt.strip():
        lines.append(f"Ghi chú thêm của giảng viên: {req.prompt.strip()}")
    lines.append("Hãy điền đầy đủ ScenarioSpec JSON (bố trí đồ đạc hợp lý trong danh mục, tên phòng, lối thoát, bình chữa cháy phù hợp).")
    return "\n".join(lines)


async def _complete_with_schema(llm: LLMClient, system: str, user: str, schema: dict) -> str:
    if hasattr(llm, "complete_structured"):
        return await llm.complete_structured(system, user, schema)
    return await llm.complete(system, user)


async def generate_scenario(llm: LLMClient, req: ScenarioRequest, timeout_s: float = 30.0) -> ScenarioResponse:
    started = time.perf_counter()
    if req.form is not None and not req.use_llm:
        return ScenarioResponse(
            ok=True,
            spec=build_from_form(req.form, req.prompt),
            source="form",
            attempts=0,
            latency_ms=_ms(started),
        )

    user = _form_prompt(req)
    schema = scenario_json_schema(req.form.room_type if req.form else None)
    errors: list[str] = []
    spec = None
    attempts = 0
    for attempt in range(2):  # first try + one repair round with the validator's errors
        attempts += 1
        prompt = user if attempt == 0 else (
            user + f"\nBản trước bị từ chối vì: {', '.join(errors[:6])}. Sửa đúng các lỗi đó và trả lại JSON đầy đủ."
            + _repair_hint(spec, errors))
        try:
            raw = await asyncio.wait_for(_complete_with_schema(llm, SCENARIO_SYSTEM, prompt, schema), timeout=timeout_s)
        except asyncio.TimeoutError:
            errors = ["llm_timeout"]
            break
        except Exception as exc:  # Ollama down, ...
            errors = [f"llm_error:{type(exc).__name__}"]
            break
        spec = extract_json(raw)
        if spec is not None and req.form is not None:
            spec = _pin_form_fields(spec, req.form)
        errors = validate_scenario(spec) if spec is not None else ["invalid_json"]
        if not errors:
            return ScenarioResponse(ok=True, spec=normalize(spec), source="llm" if attempt == 0 else "llm_repaired",
                                    attempts=attempts, latency_ms=_ms(started))
    if req.form is not None:
        return ScenarioResponse(ok=True, spec=build_from_form(req.form, req.prompt), source="form_fallback",
                                errors=errors, attempts=attempts, latency_ms=_ms(started))
    spec = template_for(req.prompt)
    spec["level"] = req.level
    return ScenarioResponse(ok=True, spec=spec, source="template", errors=errors, attempts=attempts, latency_ms=_ms(started))


def extract_json_schema() -> dict:
    cfg = catalog.scenario()
    return {
        "type": "object",
        "properties": {
            "building_type": {"type": ["string", "null"], "enum": list(cfg.get("building_types", {}).keys()) + [None]},
            "room_type": {"type": ["string", "null"], "enum": list(cfg["room_types"].keys()) + [None]},
            "floor": {"type": ["integer", "null"]},
            "fire_source": {"type": ["string", "null"], "enum": list(cfg["fire_sources"].keys()) + [None]},
            "fire_class": {"type": ["string", "null"], "enum": list(cfg["fire_classes"].keys()) + [None]},
            "npc_counts": {
                "type": ["object", "null"],
                "properties": {r: {"type": "integer", "minimum": 0, "maximum": cfg["max_npcs"]} for r in cfg["npc_roles"]},
            },
            "level": {"type": ["integer", "null"], "enum": [1, 2, 3, None]},
        },
    }


_BUILDING_KEYWORDS = {
    "mini_apartment": ("chung cu mini", "mini"),
    "high_rise_apartment": ("chung cu cao tang", "chung cu", "cao tang"),
    "office_building": ("toa nha van phong", "toa nha"),
    "school": ("truong", "khoa", "sinh vien", "giang vien", "hoc sinh"),
}

_SOURCE_KEYWORDS = {
    "server_rack": ("server", "tu rack", "tu mang"),
    "printer": ("may in", "photocopy", "photo"),
    "computer_desk": ("may tinh", "o cam", "cpu", "man hinh", "dan may"),
    "kitchen_counter": ("bep", "chao dau", "dau chien", "mo", "con", "quay che bien"),
    "chemical_cabinet": ("hoa chat", "dung moi", "xang thom"),
    "cardboard_boxes": ("thung cac-tong", "thung giay", "hop bia", "giay to"),
    "bookshelf": ("gia sach", "ke sach", "ke tai lieu", "kho sach"),
    "couch": ("sofa", "ghe dem"),
    "trash_bin": ("thung rac", "sot rac", "giay vun"),
}


def extract_form_heuristic(text: str) -> ScenarioForm:
    """Keyword + regex fallback for slot-filling when LLM is unavailable or returns invalid output."""
    cfg = catalog.scenario()
    p = _plain(text)
    building_type = None
    for bt, words in _BUILDING_KEYWORDS.items():
        if any(w in p for w in words):
            building_type = bt
            break

    room_type = template_for(text)["room_type"]
    floor = None
    m = re.search(r"tang\s*(\d+)", p)
    if m:
        val = int(m.group(1))
        fr = cfg.get("floor_range", {"min": 1, "max": 30})
        if fr["min"] <= val <= fr["max"]:
            floor = val

    fire_source = None
    for src, words in _SOURCE_KEYWORDS.items():
        if src in cfg["room_types"][room_type]["categories"] and any(w in p for w in words):
            fire_source = src
            break
    fire_class = cfg["fire_sources"][fire_source] if fire_source else None

    npc_counts: dict[str, int] = {}
    if any(w in p for w in ("ngat", "bat tinh", "bat dong")):
        npc_counts["unconscious"] = 1
    if any(w in p for w in ("hoang loan", "hoang so")):
        npc_counts["panic"] = 1
    if any(w in p for w in ("yeu", "cham", "lon tuoi", "tre em")):
        npc_counts["weak"] = 1

    return ScenarioForm(
        building_type=building_type,
        room_type=room_type,
        floor=floor,
        fire_source=fire_source,
        fire_class=fire_class,
        npc_counts=npc_counts or None,
    )


def _sanitize_extracted_form(raw_dict: dict, cfg: dict) -> ScenarioForm:
    bt = raw_dict.get("building_type")
    if isinstance(bt, str):
        bt = bt.strip().lower()
        if bt not in cfg.get("building_types", {}):
            bt = None
    else:
        bt = None

    rt = raw_dict.get("room_type")
    if isinstance(rt, str):
        rt = rt.strip().lower()
        if rt not in cfg["room_types"]:
            rt = None
    else:
        rt = None

    fl = _num(raw_dict.get("floor"))
    fr = cfg.get("floor_range", {"min": 1, "max": 30})
    floor = int(fl) if fl is not None and fl == int(fl) and fr["min"] <= fl <= fr["max"] else None

    fs = raw_dict.get("fire_source")
    if isinstance(fs, str):
        fs = fs.strip().lower()
        if fs not in cfg["fire_sources"]:
            fs = None
    else:
        fs = None

    fc = raw_dict.get("fire_class")
    if isinstance(fc, str):
        fc = fc.strip().upper()
        if fc not in cfg["fire_classes"]:
            fc = None
    else:
        fc = None
    if fs and fs in cfg["fire_sources"]:
        fc = cfg["fire_sources"][fs]

    npc_counts = None
    raw_npcs = raw_dict.get("npc_counts")
    if isinstance(raw_npcs, dict):
        cleaned = {}
        for role in cfg["npc_roles"]:
            v = _num(raw_npcs.get(role))
            if v is not None and int(v) > 0:
                cleaned[role] = min(cfg["max_npcs"], int(v))
        if cleaned:
            npc_counts = cleaned

    lvl = _num(raw_dict.get("level"))
    level = int(lvl) if lvl in (1, 2, 3) else None

    return ScenarioForm(
        building_type=bt,
        room_type=rt,
        floor=floor,
        fire_source=fs,
        fire_class=fc,
        npc_counts=npc_counts,
        level=level,
    )


async def extract_form(llm: LLMClient, text: str, timeout_s: float = 15.0) -> ExtractResponse:
    """Slot-filling endpoint logic: extracts structured form fields from teacher speech/text."""
    started = time.perf_counter()
    cfg = catalog.scenario()
    schema = extract_json_schema()
    sys_prompt = (
        "Bạn trích xuất thông tin phòng diễn tập PCCC từ câu mô tả của giảng viên thành JSON.\n"
        f"- building_type: {list(cfg.get('building_types', {}).keys())}\n"
        f"- room_type: {list(cfg['room_types'].keys())}\n"
        f"- floor: số nguyên 1..30 hoặc null\n"
        f"- fire_source: {list(cfg['fire_sources'].keys())} hoặc null\n"
        f"- fire_class: {list(cfg['fire_classes'].keys())} hoặc null\n"
        f"- npc_counts: object gồm các khóa {cfg['npc_roles']}\n"
        "Trường nào không nhắc tới thì để null."
    )
    user = f"Câu mô tả: {text}"
    try:
        raw = await asyncio.wait_for(_complete_with_schema(llm, sys_prompt, user, schema), timeout=timeout_s)
        parsed = extract_json(raw)
        if isinstance(parsed, dict):
            form = _sanitize_extracted_form(parsed, cfg)
            if form.room_type or form.fire_source or form.building_type or form.floor is not None:
                return ExtractResponse(ok=True, form=form, source="llm", latency_ms=_ms(started))
    except Exception:
        pass
    return ExtractResponse(ok=True, form=extract_form_heuristic(text), source="heuristic", latency_ms=_ms(started))


def _repair_hint(spec: dict | None, errors: list[str]) -> str:
    """A bare error code does not say what to change; for the extinguisher, name the type that is needed."""
    if "no_suitable_extinguisher" not in errors:
        return ""
    fire_class = str(spec["fire"]["class"]).upper()
    return f" Cụ thể: {_extinguisher_rule(fire_class)}." if _suitable_extinguishers(fire_class) else ""


def _ms(started: float) -> float:
    return round((time.perf_counter() - started) * 1000.0, 1)
