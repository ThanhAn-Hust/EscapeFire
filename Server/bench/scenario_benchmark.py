"""V4.6 benchmark: teacher prompt -> ScenarioSpec with the real LLM.

For 20 Vietnamese prompts: share valid on the first answer, after the one repair round, template fallbacks, whether
the AI's room has the room type and fire class the prompt asked for (EXPECTED; template fallbacks do not count), the
validator errors seen, latency and diversity (room types, furniture sets). Writes a table for the report.
Usage (Ollama running):  uv run python bench/scenario_benchmark.py --out ../docs/v4_scenario_benchmark.md
                         uv run python bench/scenario_benchmark.py --model gemma3:12b ...
Dry run (template-only fake, tool check):  --dry-run
Prompt sets:  --set original|heldout (default original); --runs N repeats the set.
"""

from __future__ import annotations

import argparse
import asyncio
import json
import statistics
import sys
import time
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from escapefire_edge.app import SCENARIO_MAX_TOKENS  # noqa: E402
from escapefire_edge.llm import OllamaClient  # noqa: E402
from escapefire_edge.scenario import TEMPLATES, ScenarioRequest, generate_scenario  # noqa: E402

PROMPTS = [
    "Phòng máy tính 30 chỗ, tủ server ở góc bị chập điện bốc cháy",
    "Thư viện tầng 2 nhiều giá sách, cháy từ thùng rác, có sinh viên hoảng loạn",
    "Căng-tin trường, chảo dầu trong bếp bén lửa giờ ăn trưa",
    "Xưởng thực hành có tủ hóa chất bị rò rỉ và bắt lửa, một người ngất",
    "Văn phòng khoa, máy photocopy chập điện cháy, hai cán bộ còn trong phòng",
    "Phòng thí nghiệm nhỏ, ổ cắm dưới bàn máy tính cháy âm ỉ",
    "Thư viện yên tĩnh, cháy giá sách gần lối ra chính",
    "Căng-tin đông người, cháy tủ lạnh và quầy bếp",
    "Phòng họp lớn với bàn hội nghị, máy in cạnh cửa sổ bốc khói",
    "Xưởng cơ khí nhiều thùng các-tông, cháy đống thùng giấy",
    "Phòng server nhỏ không cửa sổ, cháy tủ rack",
    "Văn phòng nhiều vách ngăn, thùng giấy vụn bắt lửa",
    "Thư viện có khu sofa đọc sách, cháy sofa",
    "Phòng lab dạy học, có một sinh viên yếu không tự đi được",
    "Căng-tin nhỏ một cửa, cháy bếp dầu",
    "Xưởng vẽ kỹ thuật với bàn vẽ, cháy tủ hóa chất pha sơn",
    "Văn phòng mở, cháy máy tính để bàn",
    "Phòng máy tầng cao, khói dày, có người bất tỉnh",
    "Thư viện rất rộng 16x14m, cháy giữa phòng",
    "Phòng làm việc giảng viên, cháy thùng rác cạnh bàn",
]

# What a teacher means by each prompt above, in the same order: (room type, fire class). None = the prompt does not say
# which fire, so any class counts. Written down on 2026-12-07, before any run with a real model.
EXPECTED: list[tuple[str, str | None]] = [
    ("lab", "E"), ("library", "A"), ("canteen", "B"), ("workshop", "B"), ("office", "E"),
    ("lab", "E"), ("library", "A"), ("canteen", "B"), ("office", "E"), ("workshop", "A"),
    ("lab", "E"), ("office", "A"), ("library", "A"), ("lab", None), ("canteen", "B"),
    ("workshop", "B"), ("office", "E"), ("lab", None), ("library", "A"), ("office", "A"),
]


# A second set, written on 2026-12-07 before the extinguisher fix to the room prompt, so the fix is measured on
# descriptions it was not tuned on. (description, room type, fire class)
HELD_OUT = [
    ("Phòng thực hành tin học, một dàn máy tính ở dãy cuối bị đoản mạch tóe lửa", "lab", "E"),
    ("Phòng đặt máy chủ của trường quá nhiệt rồi phát cháy, có kỹ thuật viên bị ngạt nằm bất động", "lab", "E"),
    ("Phòng thí nghiệm, tàn thuốc làm cháy giấy trong sọt rác", "lab", "A"),
    ("Phòng thí nghiệm hóa, chai dung môi trong tủ hóa chất bốc cháy", "lab", "B"),
    ("Phòng đọc có người vứt diêm vào thùng rác đầy giấy", "library", "A"),
    ("Kho sách cũ của thư viện bén lửa, hai bạn đọc đang hoảng sợ", "library", "A"),
    ("Ghế sofa ở góc đọc của thư viện bị cháy âm ỉ", "library", "A"),
    ("Thư viện khoa, một kệ tài liệu bốc cháy, thủ thư lớn tuổi đi chậm", "library", "A"),
    ("Văn phòng khoa, máy in laser kẹt giấy rồi chập điện", "office", "E"),
    ("Phòng giáo vụ, màn hình và CPU trên bàn nhân viên bốc khói do chập điện", "office", "E"),
    ("Kho hồ sơ của văn phòng, các thùng các-tông đựng giấy tờ bị cháy", "office", "A"),
    ("Phòng tiếp khách của văn phòng, ghế đệm sofa bắt lửa", "office", "A"),
    ("Bếp căng-tin, dầu chiên quá nóng bùng lên", "canteen", "B"),
    ("Khu nấu của nhà ăn sinh viên, cồn đổ ra quầy bếp và cháy", "canteen", "B"),
    ("Giờ cao điểm ở căng-tin, mỡ trên quầy chế biến bén lửa, đông người chen chúc", "canteen", "B"),
    ("Căng-tin, thùng rác đựng khăn giấy ở gần cửa bốc cháy", "canteen", "A"),
    ("Xưởng thực hành, xăng thơm trong tủ hóa chất bắt lửa", "workshop", "B"),
    ("Xưởng sơn, dung môi cất trong tủ bị cháy, một sinh viên ngất xỉu", "workshop", "B"),
    ("Xưởng mộc, đống hộp bìa các-tông chứa phoi gỗ bị cháy", "workshop", "A"),
    ("Xưởng thực hành, giẻ lau và giấy vụn trong sọt rác bốc cháy", "workshop", "A"),
]

SETS = {"original": list(zip(PROMPTS, EXPECTED)), "heldout": [(p, (r, f)) for p, r, f in HELD_OUT]}


def matches(spec: dict, expected: tuple[str, str | None]) -> tuple[bool, bool]:
    """(right room type, right fire class) of a spec against what the prompt asked for."""
    room, fire = expected
    return spec["room_type"] == room, fire is None or spec["fire"]["class"] == fire


class TemplateLLM:
    """Dry run: answers with the matching template (always valid) — exercises the tool, measures nothing."""

    async def complete(self, system: str, user: str) -> str:
        from escapefire_edge.scenario import template_for
        return json.dumps(template_for(user), ensure_ascii=False)


async def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")  # Vietnamese tables on a Windows console
    ap = argparse.ArgumentParser()
    ap.add_argument("--model", default=None)
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--out", type=Path, default=None)
    ap.add_argument("--set", choices=sorted(SETS), default="original")
    ap.add_argument("--runs", type=int, default=1)
    args = ap.parse_args()
    # the same limits as the server: 30 s per attempt, room-sized replies
    llm = TemplateLLM() if args.dry_run else OllamaClient(model=args.model, timeout_s=32.0, num_predict=SCENARIO_MAX_TOKENS)
    if not args.dry_run:
        await llm.complete("Trả lời JSON.", "{}")  # load the model before timing
    cases = SETS[args.set]
    sources, errors, rooms, latencies, sets = Counter(), Counter(), Counter(), [], set()
    by_class, class_total = Counter(), Counter()
    per_prompt = [{"right": 0, "wrong": 0, "template": 0, "errors": Counter()} for _ in cases]
    ai = room_ok = fire_ok = both_ok = 0
    for _ in range(args.runs):
        for row, (prompt, expected) in zip(per_prompt, cases):
            started = time.perf_counter()
            r = await generate_scenario(llm, ScenarioRequest(prompt=prompt), timeout_s=30.0)
            latencies.append((time.perf_counter() - started) * 1000.0)
            sources[r.source] += 1
            for e in r.errors:
                errors[e.split(":")[0]] += 1
            row["errors"].update(r.errors[:3])
            rooms[r.spec["room_type"]] += 1
            sets.add(tuple(sorted((f["category"], f["count"]) for f in r.spec.get("furniture", []))))
            right_room, right_fire = matches(r.spec, expected)
            class_total[expected[1] or "bất kỳ"] += 1
            if r.source == "template":
                row["template"] += 1
                continue
            ai += 1
            room_ok += right_room
            fire_ok += right_fire
            both_ok += right_room and right_fire
            by_class[expected[1] or "bất kỳ"] += right_room and right_fire
            row["right" if right_room and right_fire else "wrong"] += 1
    n = len(cases) * args.runs
    model = "FAKE (dry run — không phải kết quả)" if args.dry_run else llm.model
    classes = ", ".join(f"{c}: {by_class[c]}/{class_total[c]}" for c in sorted(class_total))
    out = [f"### Prompt → ScenarioSpec — bộ `{args.set}`, {len(cases)} mô tả × {args.runs} lượt, LLM: {model}, "
           f"{time.strftime('%Y-%m-%d %H:%M')}", "",
           f"- Hợp lệ ngay lần đầu: {sources['llm']}/{n}; sau 1 lần sửa: {sources['llm_repaired']}/{n}; rơi về mẫu: {sources['template']}/{n}",
           f"- Đúng mô tả (chỉ tính {ai} phòng do AI viết): loại phòng {room_ok}/{ai}, loại cháy {fire_ok}/{ai}, cả hai {both_ok}/{ai}; "
           f"tính trên cả {n} lượt: {both_ok}/{n}",
           f"- Phòng AI đúng mô tả theo lớp cháy được yêu cầu: {classes}",
           f"- Trễ TB {statistics.mean(latencies):.0f} ms, p95 {sorted(latencies)[int(0.95 * (n - 1))]:.0f} ms",
           f"- Loại phòng: {dict(rooms)}; bộ đồ đạc khác nhau: {len(sets)}/{n}",
           f"- Lỗi validator gặp nhiều nhất: {dict(errors.most_common(6))}", "",
           "| Mô tả | Mong đợi | AI đúng | AI sai | Phòng mẫu | Lỗi dẫn đến phòng mẫu |",
           "| :--- | :-: | :-: | :-: | :-: | :--- |"]
    for row, (prompt, (room, fire)) in zip(per_prompt, cases):
        seen = "; ".join(f"{e} ×{c}" for e, c in row["errors"].most_common(3))
        out.append(f"| {prompt} | {room} / {fire or 'bất kỳ'} | {row['right']} | {row['wrong']} | {row['template']} | {seen} |")
    text = "\n".join(out) + "\n"
    print(text)
    if args.out:
        args.out.write_text(text, encoding="utf-8")


if __name__ == "__main__":
    assert len(PROMPTS) == len(EXPECTED) == len(HELD_OUT) == 20 and TEMPLATES
    asyncio.run(main())
