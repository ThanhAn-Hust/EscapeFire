### Ablation AI Director — 20 ván × 4 lượt, LLM: gemma3:4b, 2026-12-07 17:57

| Chế độ | Nhắm đúng kỹ năng yếu | Hợp lệ Tier-1 | Thử thách / ván | Thử thách khác nhau | Chuỗi khác nhau / ván | Entropy thử thách đầu (bit) | Trễ TB (ms) | Trễ p95 (ms) |
| :--- | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: |
| rules | 23% | 100% | 4.0 | 4 | 1/20 | 0.0 | 0.2 | 0.1 |
| rules_weak | 42% | 100% | 4.0 | 7 | 14/20 | 0.88 | 0.0 | 0.1 |
| enum | 28% | 81% | 3.2 | 6 | 10/20 | 0.61 | 2132.9 | 2563.9 |
| composer | 45% | 14% | 0.6 | 2 | 2/20 | 0.0 | 2954.7 | 3589.8 |

```json
[
  {
    "mode": "rules",
    "validity": 1.0,
    "challenges_per_drill": 4,
    "distinct_challenges": 4,
    "distinct_sequences": 1,
    "drills": 20,
    "first_challenge_entropy_bits": 0.0,
    "latency_ms_mean": 0.2,
    "latency_ms_p95": 0.1,
    "weak_skill_targeted": 0.23
  },
  {
    "mode": "rules_weak",
    "validity": 1.0,
    "challenges_per_drill": 4,
    "distinct_challenges": 7,
    "distinct_sequences": 14,
    "drills": 20,
    "first_challenge_entropy_bits": 0.88,
    "latency_ms_mean": 0.0,
    "latency_ms_p95": 0.1,
    "weak_skill_targeted": 0.42
  },
  {
    "mode": "enum",
    "validity": 0.8125,
    "challenges_per_drill": 3.25,
    "distinct_challenges": 6,
    "distinct_sequences": 10,
    "drills": 20,
    "first_challenge_entropy_bits": 0.61,
    "latency_ms_mean": 2132.9,
    "latency_ms_p95": 2563.9,
    "weak_skill_targeted": 0.28
  },
  {
    "mode": "composer",
    "validity": 0.1375,
    "challenges_per_drill": 0.55,
    "distinct_challenges": 2,
    "distinct_sequences": 2,
    "drills": 20,
    "first_challenge_entropy_bits": 0.0,
    "latency_ms_mean": 2954.7,
    "latency_ms_p95": 3589.8,
    "weak_skill_targeted": 0.45
  }
]
```

## Đọc kết quả (07/12/2026)

- **LLM không hơn luật đơn giản ở việc nhắm kỹ năng yếu.** `enum` 28 % so với `rules_weak` (if-else ưu tiên kỹ năng yếu) 42 %, trong khi `rules` thường được 23 %.
- **`composer` gần như không dùng được:** chỉ 14 % hợp lệ. Một lần chạy lại để đếm lỗi: 31 lần lặp `SMOKE_SURGE`, 34 lần vượt cấp độ cho phép. Tỉ lệ nhắm 45 % của nó chỉ tính trên 11 thử thách hợp lệ.
- **`enum`:** đầu ra không hợp lệ gần như đều là chọn FM-200 khi chưa tới cấp 4. Tầng 1 chặn được, người học không bị ảnh hưởng ngoài việc lượt đó không có thử thách.
- Entropy và số chuỗi khác nhau không nói lên chất lượng sư phạm.

## Prompt cũ so với prompt có kỹ năng yếu (chế độ `enum`, cùng telemetry, 20 ván × 4 lượt mỗi seed)

| Prompt | Seed | Nhắm đúng kỹ năng yếu | Hợp lệ Tier-1 | Thử thách / ván | `rules_weak` cùng seed |
| :--- | :-: | :-: | :-: | :-: | :-: |
| Cũ (commit `1e31e01`) | 7 | 23 % | 100 % | 3,0 | 42 % |
| Cũ | 11 | 21 % | 100 % | 2,9 | 39 % |
| Mới | 7 | 30 % | 86 % | 3,45 | 42 % |
| Mới | 11 | 23 % | 88 % | 3,5 | 39 % |

Đưa kỹ năng yếu vào prompt chỉ tăng tỉ lệ nhắm trung bình khoảng 4 điểm phần trăm (với cỡ mẫu này chưa phân biệt được với ngẫu nhiên), và làm tỉ lệ hợp lệ giảm khoảng 13 điểm vì model chọn FM-200 quá sớm.

Giới hạn: telemetry và kỹ năng yếu là mô phỏng ngẫu nhiên, một model (`gemma3:4b`), temperature 0,2; không đo được việc người học có học tốt hơn không.
