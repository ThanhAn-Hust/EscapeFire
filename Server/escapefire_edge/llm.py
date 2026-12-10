"""LLM backends. Default: local Ollama (Gemma). A scripted fake is provided for tests and offline demos."""

from __future__ import annotations

import os
from typing import Protocol

import httpx


class LLMClient(Protocol):
    async def complete(self, system: str, user: str) -> str: ...


class OllamaClient:
    def __init__(
        self,
        model: str | None = None,
        base_url: str | None = None,
        timeout_s: float = 8.0,
        num_predict: int = 400,
    ) -> None:
        self.model = model or os.getenv("ESCAPEFIRE_LLM_MODEL", "gemma3:4b")
        self.base_url = (base_url or os.getenv("OLLAMA_HOST", "http://127.0.0.1:11434")).rstrip("/")
        self.timeout_s = timeout_s
        self.num_predict = num_predict

    async def complete(self, system: str, user: str) -> str:
        """Director call: Ollama JSON mode so the reply parses as a directive."""
        return await self._chat(system, user, json_mode=True)

    async def complete_structured(self, system: str, user: str, format_schema: dict) -> str:
        """Structured output call: Ollama >= 0.5 JSON Schema in `format`."""
        return await self._chat(system, user, json_mode=True, format_schema=format_schema)

    async def complete_text(self, system: str, user: str) -> str:
        """Free-text call (AAR debrief). JSON mode here makes Gemma emit JSON or stall until the timeout."""
        return await self._chat(system, user, json_mode=False)

    async def _chat(self, system: str, user: str, json_mode: bool, format_schema: dict | None = None) -> str:
        payload = {
            "model": self.model,
            "stream": False,
            "options": {"temperature": 0.2, "num_predict": self.num_predict},
            "keep_alive": "30m",
            "messages": [
                {"role": "system", "content": system},
                {"role": "user", "content": user},
            ],
        }
        if format_schema is not None:
            payload["format"] = format_schema
        elif json_mode:
            payload["format"] = "json"
        async with httpx.AsyncClient(timeout=self.timeout_s) as client:
            response = await client.post(f"{self.base_url}/api/chat", json=payload)
            response.raise_for_status()
            return response.json().get("message", {}).get("content", "")


class ScriptedLLM:
    """Returns canned outputs in order (last one repeats). Used by tests and `--fake-llm` demos."""

    def __init__(self, outputs: list[str]) -> None:
        if not outputs:
            raise ValueError("ScriptedLLM needs at least one output")
        self._outputs = outputs
        self._index = 0
        self.calls = 0

    async def complete(self, system: str, user: str) -> str:
        self.calls += 1
        output = self._outputs[min(self._index, len(self._outputs) - 1)]
        self._index += 1
        return output
