"""FastAPI app: GET /health and WebSocket /session (one connection per headset session).

Run:  uv run python -m escapefire_edge.app            (Ollama on localhost:11434)
      uv run python -m escapefire_edge.app --fake-llm (scripted LLM, no GPU needed)
"""

from __future__ import annotations

import argparse
import json
import logging
from pathlib import Path

import re

from fastapi import FastAPI, HTTPException, Request, Response, WebSocket, WebSocketDisconnect
from fastapi.responses import HTMLResponse
from pydantic import BaseModel, Field, ValidationError

from . import catalog
from .aar import DebriefRequest, DebriefResponse, generate_debrief
from .director import MODES, Director
from .rooms import PublishRequest, RoomStore
from .scenario import (ExtractRequest, ExtractResponse, ScenarioRequest, ScenarioResponse,
                       extract_form, generate_scenario, normalize, validate_scenario)
from .llm import LLMClient, OllamaClient, ScriptedLLM
from .schema import DirectiveResultMessage, TelemetryMessage
from .tts import PiperSpeaker, Speaker, line_key


class TtsRequest(BaseModel):
    text: str = Field(min_length=1, max_length=600)

log = logging.getLogger("escapefire.edge")
_SAFE_ID = re.compile(r"[A-Za-z0-9-]{1,64}")
_TEACHER_PAGE = Path(__file__).with_name("teacher.html")
# a whole room is much longer than a directive: its own reply limit (the director keeps 400 tokens)
SCENARIO_MAX_TOKENS = 1200

DEMO_OUTPUTS = [  # one challenge per tier, in order (scripted stand-in for the LLM)
    '{"directive": "TRIGGER_CO2_PIN_JAM", "target_object": "CO2_Extinguisher", '
    '"pccc_rule_reference": "TCVN 3890", "pedagogical_reason": "Rèn phản xạ xử lý thiết bị kẹt."}',
    '{"directive": "TRIGGER_BLACKOUT", "target_object": "LabLighting", '
    '"pccc_rule_reference": "NFPA 101", "pedagogical_reason": "Định hướng theo đèn khẩn cấp và biển EXIT."}',
    '{"directive": "ESCALATE_SECONDARY_FIRE", "target_object": "ChemicalTray", '
    '"pccc_rule_reference": "LIFE SAFETY INVARIANT", "pedagogical_reason": "Kiểm tra khả năng đánh giá lại tình huống."}',
    '{"directive": "ESCALATE_FM200_COUNTDOWN", "target_object": "ServerRoom", '
    '"pccc_rule_reference": "NFPA 2001 / TCVN 7161", "pedagogical_reason": "Buộc chuyển từ dập lửa sang sơ tán."}',
]


def create_app(llm: LLMClient | None = None, log_dir: Path | None = Path("logs"),
               min_observation_s: float | None = None, llm_timeout_s: float = 6.0,
               debrief_timeout_s: float = 8.0, director_mode: str = "enum",
               scenario_timeout_s: float = 30.0, speaker: Speaker | None = None,
               scenario_llm: LLMClient | None = None) -> FastAPI:
    app = FastAPI(title="EscapeFire Edge AI Director")
    director = Director(llm or OllamaClient(), log_dir=log_dir, timeout_s=llm_timeout_s, mode=director_mode,
                        **({} if min_observation_s is None else {"min_observation_s": min_observation_s}))
    app.state.director = director
    if scenario_llm is None:
        scenario_llm = llm or OllamaClient(timeout_s=scenario_timeout_s + 2.0, num_predict=SCENARIO_MAX_TOKENS)
    app.state.scenario_llm = scenario_llm
    rooms = RoomStore(None if log_dir is None else log_dir / "rooms")
    voice = speaker or PiperSpeaker()

    @app.get("/health")
    async def health() -> dict:
        return {"status": "ok", "llm": type(director.llm).__name__, "director_mode": director.mode,
                "tts": voice.available}

    @app.post("/tts")
    async def tts(req: TtsRequest) -> Response:
        """Mentor line -> Vietnamese speech (WAV, Piper on this laptop). 503 when no voice model is installed."""
        if not voice.available:
            raise HTTPException(status_code=503, detail="no TTS voice installed")
        import asyncio
        data = await asyncio.get_running_loop().run_in_executor(None, voice.wav, req.text)
        return Response(content=data, media_type="audio/wav", headers={"X-Line-Key": line_key(req.text)})

    @app.get("/catalog")
    async def get_catalog() -> dict:
        """Shared V4/V8 catalog so the teacher form never hardcodes room types, fire sources or rules."""
        return catalog.catalog()

    @app.post("/rooms/extract", response_model=ExtractResponse)
    async def rooms_extract(req: ExtractRequest) -> ExtractResponse:
        """V8: extract structured form fields from a spoken/typed description (slot-filling)."""
        return await extract_form(scenario_llm, req.text, timeout_s=scenario_timeout_s)

    @app.post("/scenario/generate", response_model=ScenarioResponse)
    async def scenario_generate(req: ScenarioRequest) -> ScenarioResponse:
        """V4: teacher prompt -> validated ScenarioSpec (LLM, one repair round, template fallback)."""
        return await generate_scenario(scenario_llm, req, timeout_s=scenario_timeout_s)

    @app.get("/teacher", response_class=HTMLResponse)
    async def teacher() -> str:
        """The teacher's page: describe a room, preview it, send it to the headsets."""
        return _TEACHER_PAGE.read_text(encoding="utf-8")

    @app.post("/rooms")
    async def publish_room(req: PublishRequest) -> dict:
        errors = validate_scenario(req.spec)
        if errors:
            raise HTTPException(status_code=422, detail=errors[:6])
        room = rooms.add(normalize(req.spec), req.prompt, req.source)
        return {"id": room["id"]}

    @app.get("/rooms")
    async def list_rooms() -> dict:
        return {"rooms": rooms.summaries()}

    @app.get("/rooms/latest")
    async def latest_room() -> dict:
        room = rooms.latest()
        if room is None:
            raise HTTPException(status_code=404, detail="no room published yet")
        return room

    @app.post("/aar/debrief", response_model=DebriefResponse)
    async def aar_debrief(req: DebriefRequest) -> DebriefResponse:
        return await generate_debrief(director.llm, req, timeout_s=debrief_timeout_s)

    # Local mock of the LMS (daotao.ai) contract so demos work without the real LMS.
    @app.post("/api/v1/sessions/{session_id}/complete")
    async def lms_complete(session_id: str, request: Request) -> dict:
        if not _SAFE_ID.fullmatch(session_id):
            raise HTTPException(status_code=400, detail="invalid session id")
        try:
            report = await request.json()
        except json.JSONDecodeError:
            raise HTTPException(status_code=400, detail="invalid json")
        if log_dir is not None:
            lms_dir = log_dir / "lms"
            lms_dir.mkdir(parents=True, exist_ok=True)
            (lms_dir / f"{session_id}.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
        return {"status": "stored", "session_id": session_id}

    @app.websocket("/session")
    async def session(ws: WebSocket) -> None:
        await ws.accept()
        session_id = ""
        try:
            while True:
                text = await ws.receive_text()
                try:
                    data = json.loads(text)
                except json.JSONDecodeError:
                    await ws.send_json({"type": "error", "error": "invalid_json"})
                    continue

                kind = data.get("type")
                try:
                    if kind == "telemetry":
                        telemetry = TelemetryMessage.model_validate(data)
                        session_id = telemetry.session_id or session_id
                        decision = await director.decide(telemetry)
                        await ws.send_text(decision.model_dump_json())
                    elif kind == "directive_result":
                        result = DirectiveResultMessage.model_validate(data)
                        director.log_result(session_id, result.directive, result.result)
                    else:
                        await ws.send_json({"type": "error", "error": f"unknown_type:{kind}"})
                except ValidationError as exc:
                    await ws.send_json({"type": "error", "error": "schema", "detail": exc.errors()[:3]})
        except WebSocketDisconnect:
            log.info("headset disconnected (session %s)", session_id)

    return app


def main() -> None:
    import uvicorn

    parser = argparse.ArgumentParser(description="EscapeFire edge AI Director")
    parser.add_argument("--host", default="0.0.0.0", help="0.0.0.0 so the Quest 2 can reach it over LAN")
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--fake-llm", action="store_true", help="use scripted directives instead of Ollama")
    parser.add_argument("--min-observation", type=float, default=None,
                        help="seconds of emergency to observe before any escalation (default 15)")
    parser.add_argument("--llm-timeout", type=float, default=6.0,
                        help="seconds the director waits for the LLM before falling back (default 6)")
    parser.add_argument("--director-mode", choices=MODES, default="enum",
                        help="rules = fixed if-else, rules_weak = if-else with weak skills first, enum = LLM picks one of 7 "
                             "(baseline), composer = LLM composes pieces (V4)")
    parser.add_argument("--debrief-timeout", type=float, default=8.0,
                        help="seconds the AAR debrief waits for the LLM before using the template (default 8)")
    parser.add_argument("--scenario-timeout", type=float, default=30.0,
                        help="seconds a room generation attempt may take (default 30)")
    args = parser.parse_args()

    logging.basicConfig(level=logging.INFO)
    http_timeout = max(args.llm_timeout, args.debrief_timeout) + 2.0
    llm: LLMClient = ScriptedLLM(DEMO_OUTPUTS) if args.fake_llm else OllamaClient(timeout_s=http_timeout)
    # room generation gets its own client: the director's 10 s / 400 token limits cut a room off half way
    scenario_llm: LLMClient = (ScriptedLLM(["{}"]) if args.fake_llm else
                               OllamaClient(timeout_s=args.scenario_timeout + 2.0, num_predict=SCENARIO_MAX_TOKENS))
    if args.fake_llm:
        log.warning("--fake-llm: /scenario/generate always returns a ready-made template room")
    uvicorn.run(create_app(llm, min_observation_s=args.min_observation, llm_timeout_s=args.llm_timeout,
                           debrief_timeout_s=args.debrief_timeout, director_mode=args.director_mode,
                           scenario_timeout_s=args.scenario_timeout, scenario_llm=scenario_llm),
                host=args.host, port=args.port)


if __name__ == "__main__":
    main()
