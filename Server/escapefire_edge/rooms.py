"""Rooms a teacher has sent to the headsets: one JSON file per room, newest wins (kept in memory without a folder)."""

from __future__ import annotations

import json
import time
from pathlib import Path
from typing import Literal

from pydantic import BaseModel, Field

SOURCES = Literal["llm", "llm_repaired", "template"]


class PublishRequest(BaseModel):
    spec: dict
    prompt: str = Field(default="", max_length=500)
    source: SOURCES = "llm"


class RoomStore:
    def __init__(self, directory: Path | None) -> None:
        self.directory = directory
        self._rooms: list[dict] = []
        if directory is not None and directory.is_dir():
            for path in sorted(directory.glob("*.json")):
                try:
                    room = json.loads(path.read_text(encoding="utf-8"))
                    room["id"], room["spec"]["title"]  # a damaged file must not take the server down
                except (OSError, ValueError, KeyError, TypeError):
                    continue
                self._rooms.append(room)
            self._rooms.sort(key=lambda r: str(r["id"]))

    def add(self, spec: dict, prompt: str, source: str) -> dict:
        number = time.time_ns()
        if self._rooms:
            number = max(number, int(self._rooms[-1]["id"]) + 1)
        room = {"id": str(number), "created": time.strftime("%Y-%m-%d %H:%M:%S"), "prompt": prompt, "source": source,
                "spec": spec}
        if self.directory is not None:
            self.directory.mkdir(parents=True, exist_ok=True)
            (self.directory / f"{room['id']}.json").write_text(
                json.dumps(room, ensure_ascii=False, indent=2), encoding="utf-8")
        self._rooms.append(room)
        return room

    def latest(self) -> dict | None:
        return self._rooms[-1] if self._rooms else None

    def summaries(self) -> list[dict]:
        return [{"id": r["id"], "created": r.get("created", ""), "source": r.get("source", ""),
                 "title": r["spec"]["title"], "room_type": r["spec"].get("room_type", "")}
                for r in reversed(self._rooms)]
