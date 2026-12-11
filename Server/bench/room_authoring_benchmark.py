"""V8 benchmark: compare A (free-text), B (form + schema), C (extract -> teacher edit -> form + schema).

Usage (Ollama running, only when project owner permits real LLM):
  uv run python bench/room_authoring_benchmark.py --out ../docs/v8_room_authoring_benchmark.md
Dry run (fake LLM, tool check):
  uv run python bench/room_authoring_benchmark.py --dry-run
"""

from __future__ import annotations

import argparse
import asyncio
import json
import statistics
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from bench.scenario_benchmark import SETS, TemplateLLM, matches  # noqa: E402
from escapefire_edge.app import SCENARIO_MAX_TOKENS  # noqa: E402
from escapefire_edge.llm import OllamaClient  # noqa: E402
from escapefire_edge.scenario import (ScenarioForm, ScenarioRequest, extract_form,  # noqa: E402
                                      generate_scenario)


class ExtractDryRunLLM(TemplateLLM):
    """Dry run LLM that handles both extract_form and generate_scenario."""

    async def complete(self, system: str, user: str) -> str:
        if "trích xuất" in system.lower():
            from escapefire_edge.scenario import extract_form_heuristic
            f = extract_form_heuristic(user)
            return json.dumps(f.model_dump(exclude_none=True), ensure_ascii=False)
        return await super().complete(system, user)


def _expected_form(room: str, fire_class: str | None) -> ScenarioForm:
    return ScenarioForm(room_type=room, fire_class=fire_class)


def _simulate_teacher_edits(extracted: ScenarioForm, expected: tuple[str, str | None]) -> tuple[ScenarioForm, int]:
    """Counts how many slots (room_type, fire_class) the teacher had to fix, then returns the corrected form."""
    room, fire = expected
    edits = 0
    if extracted.room_type != room:
        edits += 1
    if fire is not None and extracted.fire_class != fire:
        edits += 1
    fixed = extracted.model_copy(update={"room_type": room, "fire_class": fire})
    return fixed, edits


async def run_benchmark(llm, cases: list[tuple[str, tuple[str, str | None]]], runs: int, dry_run: bool) -> str:
    metrics = {
        "A": {"valid_first": 0, "right_both": 0, "latencies": [], "n": 0},
        "B": {"valid_first": 0, "right_both": 0, "latencies": [], "n": 0},
        "C": {"valid_first": 0, "right_both": 0, "latencies": [], "edits": [], "n": 0},
    }

    for _ in range(runs):
        for prompt, expected in cases:
            # A: free-text
            t0 = time.perf_counter()
            ra = await generate_scenario(llm, ScenarioRequest(prompt=prompt), timeout_s=30.0)
            metrics["A"]["latencies"].append((time.perf_counter() - t0) * 1000.0)
            metrics["A"]["n"] += 1
            if ra.source == "llm":
                metrics["A"]["valid_first"] += 1
            if ra.source != "template" and all(matches(ra.spec, expected)):
                metrics["A"]["right_both"] += 1

            # B: form + JSON schema
            form_b = _expected_form(*expected)
            t0 = time.perf_counter()
            rb = await generate_scenario(llm, ScenarioRequest(prompt=prompt, form=form_b, use_llm=True), timeout_s=30.0)
            metrics["B"]["latencies"].append((time.perf_counter() - t0) * 1000.0)
            metrics["B"]["n"] += 1
            if rb.source == "llm":
                metrics["B"]["valid_first"] += 1
            if rb.source not in ("template", "form_fallback") and all(matches(rb.spec, expected)):
                metrics["B"]["right_both"] += 1

            # C: extract -> teacher edit -> form + JSON schema
            t0 = time.perf_counter()
            ext = await extract_form(llm, prompt, timeout_s=15.0)
            fixed_form, edits = _simulate_teacher_edits(ext.form, expected)
            rc = await generate_scenario(llm, ScenarioRequest(prompt=prompt, form=fixed_form, use_llm=True), timeout_s=30.0)
            metrics["C"]["latencies"].append((time.perf_counter() - t0) * 1000.0)
            metrics["C"]["n"] += 1
            metrics["C"]["edits"].append(edits)
            if rc.source == "llm":
                metrics["C"]["valid_first"] += 1
            if rc.source not in ("template", "form_fallback") and all(matches(rc.spec, expected)):
                metrics["C"]["right_both"] += 1

    model_label = "FAKE (dry run — không phải số đo LLM thật)" if dry_run else getattr(llm, "model", "unknown")
    lines = [
        f"### So sánh A / B / C — {len(cases)} kịch bản × {runs} lượt, LLM: {model_label}, {time.strftime('%Y-%m-%d %H:%M')}",
        "",
        "| Cách | Phòng đúng ý | JSON hợp lệ ngay lần đầu | Số ô phải sửa (TB) | Thời gian phản hồi TB |",
        "|---|---:|---:|---:|---:|",
    ]
    labels = {
        "A": "A: Câu tự do",
        "B": "B: Form + LLM có schema",
        "C": "C: Trích ra form → sửa → tạo",
    }
    for k in ("A", "B", "C"):
        m = metrics[k]
        n = m["n"]
        avg_ms = f"{statistics.mean(m['latencies']):.0f} ms" if m["latencies"] else "—"
        edits_s = f"{statistics.mean(m['edits']):.2f}" if "edits" in m else "—"
        lines.append(f"| {labels[k]} | {m['right_both']}/{n} | {m['valid_first']}/{n} | {edits_s} | {avg_ms} |")
    return "\n".join(lines) + "\n"


async def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser()
    ap.add_argument("--model", default=None)
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--out", type=Path, default=None)
    ap.add_argument("--set", choices=sorted(SETS), default="original")
    ap.add_argument("--runs", type=int, default=1)
    args = ap.parse_args()

    llm = ExtractDryRunLLM() if args.dry_run else OllamaClient(model=args.model, timeout_s=32.0, num_predict=SCENARIO_MAX_TOKENS)
    if not args.dry_run:
        await llm.complete("Trả lời JSON.", "{}")
    text = await run_benchmark(llm, SETS[args.set], args.runs, args.dry_run)
    print(text)
    if args.out:
        args.out.write_text(text, encoding="utf-8")


if __name__ == "__main__":
    asyncio.run(main())
