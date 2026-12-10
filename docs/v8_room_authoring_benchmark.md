# Benchmark tạo phòng V8: So sánh A / B / C

Mục tiêu: so sánh 3 cách tạo phòng trên cùng bộ 20 kịch bản (`Server/bench/scenario_benchmark.py`):
- **A:** Câu tự do (hiện tại).
- **B:** Form có cấu trúc + LLM với JSON Schema (`format`).
- **C:** Nói/gõ → trích ra form (`POST /rooms/extract`) → (giả lập) giáo viên sửa ô sai → tạo phòng.

## Kết quả chạy với LLM thật (Gemma 3 4B, 3 lượt)

> Chưa chạy LLM thật ở mốc M1 (theo quy ước chỉ chạy LLM thật khi chủ dự án yêu cầu). Các ô dưới đây giữ nguyên trạng thái **chưa đo**.

| Cách | Phòng đúng ý | JSON hợp lệ ngay lần đầu | Số ô phải sửa (TB) | Thời gian phản hồi TB |
|---|---:|---:|---:|---:|
| A: Câu tự do | chưa đo (tham khảo V7: 48/60) | chưa đo | — | chưa đo |
| B: Form + LLM có schema | chưa đo | chưa đo | — | chưa đo |
| C: Trích ra form → sửa → tạo | chưa đo | chưa đo | chưa đo | chưa đo |

## Kiểm tra công cụ (`--dry-run` với LLM giả)

- Lệnh kiểm tra: `cd Server && uv run python bench/room_authoring_benchmark.py --dry-run`
- Kết quả: chạy thông suốt, không lỗi, xác nhận đường ống A / B / C và công thức tính số ô phải sửa. (Số liệu `--dry-run` dùng LLM giả, không dùng để báo cáo hiệu quả mô hình.)
