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
- Các số trên là của prompt cũ. Prompt đã được sửa sau đó; xem mục dưới.

## Sửa prompt chọn bình và đo lại (07/12/2026)

**Sửa:** prompt ghi rõ loại bình bắt buộc cho từng lớp cháy (sinh từ danh mục), bỏ câu chỉ nhắc "cháy điện E: chỉ CO2"; ở lượt sửa lỗi `no_suitable_extinguisher` thì nói thẳng loại bình cần dùng. Không đổi kiểm duyệt.

**Cách đo:** viết 20 câu mô tả mới (`heldout`) trước khi sửa, đo prompt cũ rồi prompt mới trên cùng bộ đó, mỗi câu 3 lượt, `gemma3:4b`.

| Bộ `heldout` (60 lượt) | Prompt cũ | Prompt mới |
| :--- | :-: | :-: |
| Phòng do AI viết và đúng mô tả | 21 | **48** |
| Rơi về phòng mẫu | 36 | 8 |
| Cháy loại A (30 lượt) | 0 | **29** |
| Cháy loại B (18 lượt) | 12 | 10 |
| Cháy loại E (12 lượt) | 9 | 9 |
| AI viết nhưng sai loại phòng | 3 | 4 |
| Trễ trung bình / p95 | 6,9 / 9,3 s | 6,4 / 9,3 s |

Trên bộ cũ, prompt mới cho 52/60 phòng đúng mô tả (trước đó 11/20, chỉ đo một lượt và đây là bộ đã xem lỗi, nên chỉ để tham khảo).

**Còn sai (chưa sửa, để không chỉnh theo bộ đo):**
- `bad_count:chair`: số ghế vượt giới hạn, hay gặp ở căng-tin và phòng đông chỗ. Đây cũng là lý do loại B giảm 2 lượt.
- "Phòng thực hành tin học" 0/3: dùng đồ không có trong loại phòng model chọn.
- "Phòng thí nghiệm hóa" 0/3: AI viết phòng hợp lệ nhưng sai loại phòng.
- "Căng-tin nhỏ một cửa" 0/3: `needs_two_exits`.

### Dựng trong game phòng do Gemma thật viết

- Gemma viết thêm một lượt cho 40 câu mô tả (hai bộ): 35 phòng của AI, 5 phòng mẫu.
- **35/35 phòng dựng được** trong scene thật (`V7RealRoomsTests`, đặt `ESCAPEFIRE_ROOMS_DIR`). 4 phòng đông đồ bị bộ xếp bố cục bỏ bớt vài món (còn 24/32, 25/35, 31/36, 17/22) để còn lối đi.
- **Đầu-cuối đạt:** gõ mô tả trên `/teacher` → Gemma viết → gửi → bấm nút 4 mở đúng phòng, đi ra lối thoát thì thắng (`V7TeacherRoomTests` với `ESCAPEFIRE_E2E_SERVER`). Một phòng, chạy trên máy tính với kính giả lập.
- **Phát hiện:** cả 35 phòng đều có người cần giúp, 31 phòng có từ 2 người; 22 phòng đúng cặp "bất tỉnh + yếu", dù đa số mô tả không nhắc tới ai. Bảng điểm ở trên không chấm mục này. Giảng viên nên xem trước khi gửi.

### Prompt → ScenarioSpec — bộ `heldout`, 20 mô tả × 3 lượt, LLM: gemma3:4b, 2026-12-07 20:30 — prompt cũ

- Hợp lệ ngay lần đầu: 21/60; sau 1 lần sửa: 3/60; rơi về mẫu: 36/60
- Đúng mô tả (chỉ tính 24 phòng do AI viết): loại phòng 21/24, loại cháy 24/24, cả hai 21/24; tính trên cả 60 lượt: 21/60
- Phòng AI đúng mô tả theo lớp cháy được yêu cầu: A: 0/30, B: 12/18, E: 9/12
- Trễ TB 6937 ms, p95 9281 ms
- Loại phòng: {'lab': 18, 'workshop': 15, 'library': 9, 'office': 12, 'canteen': 6}; bộ đồ đạc khác nhau: 17/60
- Lỗi validator gặp nhiều nhất: {'no_suitable_extinguisher': 30, 'category_not_in_room': 3, 'fire_source_not_in_room': 3, 'bad_count': 3, 'no_learning_goal': 1}

| Mô tả | Mong đợi | AI đúng | AI sai | Phòng mẫu | Lỗi dẫn đến phòng mẫu |
| :--- | :-: | :-: | :-: | :-: | :--- |
| Phòng thực hành tin học, một dàn máy tính ở dãy cuối bị đoản mạch tóe lửa | lab / E | 0 | 0 | 3 | category_not_in_room:computer_desk ×3; fire_source_not_in_room:computer_desk ×3 |
| Phòng đặt máy chủ của trường quá nhiệt rồi phát cháy, có kỹ thuật viên bị ngạt nằm bất động | lab / E | 3 | 0 | 0 |  |
| Phòng thí nghiệm, tàn thuốc làm cháy giấy trong sọt rác | lab / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |
| Phòng thí nghiệm hóa, chai dung môi trong tủ hóa chất bốc cháy | lab / B | 0 | 3 | 0 |  |
| Phòng đọc có người vứt diêm vào thùng rác đầy giấy | library / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |
| Kho sách cũ của thư viện bén lửa, hai bạn đọc đang hoảng sợ | library / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |
| Ghế sofa ở góc đọc của thư viện bị cháy âm ỉ | library / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |
| Thư viện khoa, một kệ tài liệu bốc cháy, thủ thư lớn tuổi đi chậm | library / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |
| Văn phòng khoa, máy in laser kẹt giấy rồi chập điện | office / E | 3 | 0 | 0 |  |
| Phòng giáo vụ, màn hình và CPU trên bàn nhân viên bốc khói do chập điện | office / E | 3 | 0 | 0 |  |
| Kho hồ sơ của văn phòng, các thùng các-tông đựng giấy tờ bị cháy | office / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |
| Phòng tiếp khách của văn phòng, ghế đệm sofa bắt lửa | office / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |
| Bếp căng-tin, dầu chiên quá nóng bùng lên | canteen / B | 3 | 0 | 0 |  |
| Khu nấu của nhà ăn sinh viên, cồn đổ ra quầy bếp và cháy | canteen / B | 3 | 0 | 0 |  |
| Giờ cao điểm ở căng-tin, mỡ trên quầy chế biến bén lửa, đông người chen chúc | canteen / B | 0 | 0 | 3 | bad_count:chair ×3 |
| Căng-tin, thùng rác đựng khăn giấy ở gần cửa bốc cháy | canteen / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |
| Xưởng thực hành, xăng thơm trong tủ hóa chất bắt lửa | workshop / B | 3 | 0 | 0 |  |
| Xưởng sơn, dung môi cất trong tủ bị cháy, một sinh viên ngất xỉu | workshop / B | 3 | 0 | 0 |  |
| Xưởng mộc, đống hộp bìa các-tông chứa phoi gỗ bị cháy | workshop / A | 0 | 0 | 3 | no_suitable_extinguisher ×3; no_learning_goal ×1 |
| Xưởng thực hành, giẻ lau và giấy vụn trong sọt rác bốc cháy | workshop / A | 0 | 0 | 3 | no_suitable_extinguisher ×3 |

### Prompt → ScenarioSpec — bộ `heldout`, 20 mô tả × 3 lượt, LLM: gemma3:4b, 2026-12-07 20:37 — prompt mới

- Hợp lệ ngay lần đầu: 31/60; sau 1 lần sửa: 21/60; rơi về mẫu: 8/60
- Đúng mô tả (chỉ tính 52 phòng do AI viết): loại phòng 48/52, loại cháy 52/52, cả hai 48/52; tính trên cả 60 lượt: 48/60
- Phòng AI đúng mô tả theo lớp cháy được yêu cầu: A: 29/30, B: 10/18, E: 9/12
- Trễ TB 6367 ms, p95 9268 ms
- Loại phòng: {'lab': 11, 'workshop': 16, 'library': 12, 'office': 12, 'canteen': 9}; bộ đồ đạc khác nhau: 31/60
- Lỗi validator gặp nhiều nhất: {'bad_count': 5, 'category_not_in_room': 4, 'fire_source_not_in_room': 3}

| Mô tả | Mong đợi | AI đúng | AI sai | Phòng mẫu | Lỗi dẫn đến phòng mẫu |
| :--- | :-: | :-: | :-: | :-: | :--- |
| Phòng thực hành tin học, một dàn máy tính ở dãy cuối bị đoản mạch tóe lửa | lab / E | 0 | 0 | 3 | category_not_in_room:computer_desk ×3; fire_source_not_in_room:computer_desk ×3; category_not_in_room:server_rack ×1 |
| Phòng đặt máy chủ của trường quá nhiệt rồi phát cháy, có kỹ thuật viên bị ngạt nằm bất động | lab / E | 3 | 0 | 0 |  |
| Phòng thí nghiệm, tàn thuốc làm cháy giấy trong sọt rác | lab / A | 2 | 1 | 0 |  |
| Phòng thí nghiệm hóa, chai dung môi trong tủ hóa chất bốc cháy | lab / B | 0 | 3 | 0 |  |
| Phòng đọc có người vứt diêm vào thùng rác đầy giấy | library / A | 3 | 0 | 0 |  |
| Kho sách cũ của thư viện bén lửa, hai bạn đọc đang hoảng sợ | library / A | 3 | 0 | 0 |  |
| Ghế sofa ở góc đọc của thư viện bị cháy âm ỉ | library / A | 3 | 0 | 0 |  |
| Thư viện khoa, một kệ tài liệu bốc cháy, thủ thư lớn tuổi đi chậm | library / A | 3 | 0 | 0 |  |
| Văn phòng khoa, máy in laser kẹt giấy rồi chập điện | office / E | 3 | 0 | 0 |  |
| Phòng giáo vụ, màn hình và CPU trên bàn nhân viên bốc khói do chập điện | office / E | 3 | 0 | 0 |  |
| Kho hồ sơ của văn phòng, các thùng các-tông đựng giấy tờ bị cháy | office / A | 3 | 0 | 0 |  |
| Phòng tiếp khách của văn phòng, ghế đệm sofa bắt lửa | office / A | 3 | 0 | 0 |  |
| Bếp căng-tin, dầu chiên quá nóng bùng lên | canteen / B | 3 | 0 | 0 |  |
| Khu nấu của nhà ăn sinh viên, cồn đổ ra quầy bếp và cháy | canteen / B | 1 | 0 | 2 | bad_count:chair ×2 |
| Giờ cao điểm ở căng-tin, mỡ trên quầy chế biến bén lửa, đông người chen chúc | canteen / B | 0 | 0 | 3 | bad_count:chair ×3 |
| Căng-tin, thùng rác đựng khăn giấy ở gần cửa bốc cháy | canteen / A | 3 | 0 | 0 |  |
| Xưởng thực hành, xăng thơm trong tủ hóa chất bắt lửa | workshop / B | 3 | 0 | 0 |  |
| Xưởng sơn, dung môi cất trong tủ bị cháy, một sinh viên ngất xỉu | workshop / B | 3 | 0 | 0 |  |
| Xưởng mộc, đống hộp bìa các-tông chứa phoi gỗ bị cháy | workshop / A | 3 | 0 | 0 |  |
| Xưởng thực hành, giẻ lau và giấy vụn trong sọt rác bốc cháy | workshop / A | 3 | 0 | 0 |  |

### Prompt → ScenarioSpec — bộ `original`, 20 mô tả × 3 lượt, LLM: gemma3:4b, 2026-12-07 20:44 — prompt mới

- Hợp lệ ngay lần đầu: 34/60; sau 1 lần sửa: 18/60; rơi về mẫu: 8/60
- Đúng mô tả (chỉ tính 52 phòng do AI viết): loại phòng 52/52, loại cháy 52/52, cả hai 52/52; tính trên cả 60 lượt: 52/60
- Phòng AI đúng mô tả theo lớp cháy được yêu cầu: bất kỳ: 6/6, A: 20/21, B: 11/15, E: 15/18
- Trễ TB 6714 ms, p95 10362 ms
- Loại phòng: {'lab': 15, 'library': 12, 'canteen': 9, 'workshop': 9, 'office': 15}; bộ đồ đạc khác nhau: 32/60
- Lỗi validator gặp nhiều nhất: {'bad_count': 4, 'needs_two_exits': 3, 'fire_source_not_in_room': 1}

| Mô tả | Mong đợi | AI đúng | AI sai | Phòng mẫu | Lỗi dẫn đến phòng mẫu |
| :--- | :-: | :-: | :-: | :-: | :--- |
| Phòng máy tính 30 chỗ, tủ server ở góc bị chập điện bốc cháy | lab / E | 0 | 0 | 3 | bad_count:chair ×3 |
| Thư viện tầng 2 nhiều giá sách, cháy từ thùng rác, có sinh viên hoảng loạn | library / A | 3 | 0 | 0 |  |
| Căng-tin trường, chảo dầu trong bếp bén lửa giờ ăn trưa | canteen / B | 2 | 0 | 1 | bad_count:chair ×1 |
| Xưởng thực hành có tủ hóa chất bị rò rỉ và bắt lửa, một người ngất | workshop / B | 3 | 0 | 0 |  |
| Văn phòng khoa, máy photocopy chập điện cháy, hai cán bộ còn trong phòng | office / E | 3 | 0 | 0 |  |
| Phòng thí nghiệm nhỏ, ổ cắm dưới bàn máy tính cháy âm ỉ | lab / E | 3 | 0 | 0 |  |
| Thư viện yên tĩnh, cháy giá sách gần lối ra chính | library / A | 3 | 0 | 0 |  |
| Căng-tin đông người, cháy tủ lạnh và quầy bếp | canteen / B | 3 | 0 | 0 |  |
| Phòng họp lớn với bàn hội nghị, máy in cạnh cửa sổ bốc khói | office / E | 3 | 0 | 0 |  |
| Xưởng cơ khí nhiều thùng các-tông, cháy đống thùng giấy | workshop / A | 3 | 0 | 0 |  |
| Phòng server nhỏ không cửa sổ, cháy tủ rack | lab / E | 3 | 0 | 0 |  |
| Văn phòng nhiều vách ngăn, thùng giấy vụn bắt lửa | office / A | 3 | 0 | 0 |  |
| Thư viện có khu sofa đọc sách, cháy sofa | library / A | 3 | 0 | 0 |  |
| Phòng lab dạy học, có một sinh viên yếu không tự đi được | lab / bất kỳ | 3 | 0 | 0 |  |
| Căng-tin nhỏ một cửa, cháy bếp dầu | canteen / B | 0 | 0 | 3 | needs_two_exits ×3 |
| Xưởng vẽ kỹ thuật với bàn vẽ, cháy tủ hóa chất pha sơn | workshop / B | 3 | 0 | 0 |  |
| Văn phòng mở, cháy máy tính để bàn | office / E | 3 | 0 | 0 |  |
| Phòng máy tầng cao, khói dày, có người bất tỉnh | lab / bất kỳ | 3 | 0 | 0 |  |
| Thư viện rất rộng 16x14m, cháy giữa phòng | library / A | 2 | 0 | 1 | fire_source_not_in_room:computer_desk ×1 |
| Phòng làm việc giảng viên, cháy thùng rác cạnh bàn | office / A | 3 | 0 | 0 |  |
