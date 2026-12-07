### Prompt → ScenarioSpec — 20 prompt, LLM: gemma3:4b, 2026-12-07 17:59

- Hợp lệ ngay lần đầu: 8/20; sau 1 lần sửa: 3/20; rơi về mẫu: 9/20
- Đúng mô tả (chỉ tính 11 phòng do AI viết): loại phòng 11/11, loại cháy 11/11, cả hai 11/11; tính trên cả 20 câu mô tả: 11/20
- Trễ TB 7313 ms, p95 9993 ms
- Loại phòng: {'lab': 6, 'library': 4, 'canteen': 3, 'workshop': 3, 'office': 4}; bộ đồ đạc khác nhau: 16/20
- Lỗi validator gặp nhiều nhất: {'no_suitable_extinguisher': 7, 'bad_count': 1, 'no_learning_goal': 1, 'needs_two_exits': 1}

| Prompt | Nguồn | Mong đợi | Nhận được | Đúng mô tả | Tiêu đề | Lỗi lần trước |
| :--- | :-: | :-: | :-: | :-: | :--- | :--- |
| Phòng máy tính 30 chỗ, tủ server ở góc bị chập điện bốc cháy | template | lab / E | lab / E | mẫu | Phòng máy tính — cháy tủ server | bad_count:chair |
| Thư viện tầng 2 nhiều giá sách, cháy từ thùng rác, có sinh viên hoảng loạn | template | library / A | library / A | mẫu | Thư viện — cháy giá sách | no_suitable_extinguisher |
| Căng-tin trường, chảo dầu trong bếp bén lửa giờ ăn trưa | llm | canteen / B | canteen / B | đúng | Canteen — Chảo dầu bén lửa |  |
| Xưởng thực hành có tủ hóa chất bị rò rỉ và bắt lửa, một người ngất | llm | workshop / B | workshop / B | đúng | Xưởng Thực Hành — Cháy Chất Lỏng |  |
| Văn phòng khoa, máy photocopy chập điện cháy, hai cán bộ còn trong phòng | llm | office / E | office / E | đúng | Văn phòng khoa — Cháy máy photocopy |  |
| Phòng thí nghiệm nhỏ, ổ cắm dưới bàn máy tính cháy âm ỉ | llm | lab / E | lab / E | đúng | Phòng thí nghiệm PCCC nhỏ |  |
| Thư viện yên tĩnh, cháy giá sách gần lối ra chính | template | library / A | library / A | mẫu | Thư viện — cháy giá sách | no_suitable_extinguisher |
| Căng-tin đông người, cháy tủ lạnh và quầy bếp | llm_repaired | canteen / B | canteen / B | đúng | Căng-tin — Cháy tủ lạnh và quầy bếp |  |
| Phòng họp lớn với bàn hội nghị, máy in cạnh cửa sổ bốc khói | llm | office / E | office / E | đúng | Phòng họp lớn — Cháy máy in |  |
| Xưởng cơ khí nhiều thùng các-tông, cháy đống thùng giấy | template | workshop / A | workshop / B | mẫu | Xưởng — cháy tủ hóa chất | no_suitable_extinguisher;no_learning_goal |
| Phòng server nhỏ không cửa sổ, cháy tủ rack | llm_repaired | lab / E | lab / E | đúng | Phòng Server — Cháy Tủ Rack |  |
| Văn phòng nhiều vách ngăn, thùng giấy vụn bắt lửa | template | office / A | office / E | mẫu | Văn phòng — cháy máy in | no_suitable_extinguisher |
| Thư viện có khu sofa đọc sách, cháy sofa | template | library / A | library / A | mẫu | Thư viện — cháy giá sách | no_suitable_extinguisher |
| Phòng lab dạy học, có một sinh viên yếu không tự đi được | llm | lab / bất kỳ | lab / E | đúng | Lab — Cháy thiết bị |  |
| Căng-tin nhỏ một cửa, cháy bếp dầu | template | canteen / B | canteen / B | mẫu | Căng-tin — cháy bếp | needs_two_exits |
| Xưởng vẽ kỹ thuật với bàn vẽ, cháy tủ hóa chất pha sơn | llm_repaired | workshop / B | workshop / B | đúng | Xưởng vẽ kỹ thuật — Cháy tủ hóa chất |  |
| Văn phòng mở, cháy máy tính để bàn | llm | office / E | office / E | đúng | Văn phòng mở — Cháy máy tính để bàn |  |
| Phòng máy tầng cao, khói dày, có người bất tỉnh | llm | lab / bất kỳ | lab / E | đúng | Phòng Máy Tầng Cao — Cháy Thiết Bị |  |
| Thư viện rất rộng 16x14m, cháy giữa phòng | template | library / A | library / A | mẫu | Thư viện — cháy giá sách | no_suitable_extinguisher |
| Phòng làm việc giảng viên, cháy thùng rác cạnh bàn | template | office / A | lab / E | mẫu | Phòng máy tính — cháy tủ server | no_suitable_extinguisher |

## Đọc kết quả (07/12/2026)

- **AI viết được phòng hợp lệ cho 11/20 mô tả**, cả 11 đúng loại phòng và loại cháy. 9/20 phải dùng phòng mẫu.
- **Cháy loại A (giấy, gỗ, vải, rác): 0/7.** Xem câu trả lời đầu tiên của cả 7 mô tả: Gemma viết đúng loại phòng, nguồn cháy và lớp A, nhưng luôn chọn bình CO2, nên bị kiểm duyệt chặn (`no_suitable_extinguisher`).
- Hai mô tả còn lại rơi về mẫu vì `bad_count:chair` và `needs_two_exits`.
- **Phòng mẫu thay thế có khi sai hẳn ý giảng viên** (3 câu: xưởng thùng giấy → tủ hóa chất; văn phòng thùng giấy → máy in; phòng giảng viên → phòng máy). Trang `/teacher` có báo rõ đó là phòng mẫu.
- Chỉ chấm loại phòng và loại cháy; chưa chấm số cửa, kích thước, người cần cứu. Đáp án mong đợi chốt trước khi chạy. Mỗi câu chạy một lần.
- Chưa sửa prompt sau khi xem kết quả. Nếu sửa, nên đo lại bằng một bộ câu mô tả mới để không chỉnh theo chính bộ đã đo.
