# Định hướng V8 — EscapeFire (10/12/2026)

File này giao việc cho người làm tiếp. Đọc trước: `docs/BAN_GIAO_2026-12-07.md` (hiện trạng, cách chạy, quy ước).

**Mục tiêu V8, gồm 3 ý:**
1. Giáo viên tạo phòng chắc chắn hơn: chọn trên form, LLM chỉ điền phần sáng tạo, thay cho việc chỉ gõ câu tự do.
2. Kỹ thuật bên dưới không tầm thường: khói theo mô hình vùng, đám đông Social Force.
3. Nhân vật sống động hơn: triệu chứng ngạt khói, mấp máy môi theo giọng nói, nhiều kiểu người.

Ba ý gom vào **một kịch bản mới: cháy chung cư mini**, sát thực tế Việt Nam (vụ cháy Khương Hạ, Hà Nội, 2023):
- một cầu thang duy nhất;
- xe máy cháy ở tầng 1;
- cửa sổ có "chuồng cọp";
- trẻ em trốn trong phòng;
- phải chờ cứu ở ban công.

---

## 0. Quy ước bắt buộc (không được phá)

- **Nhánh:** làm trên `feature/vr-lesson-upgrade`, không merge vào `develop` hay `server`. Commit nhỏ và push.
- **Không đụng vào:** `Server/tools/`, file "Feedback 8.10.m4a", `docs/Feedback_12_11_26_Transcript.md` (file này giữ trên máy, không commit).
- **Không làm:** không build Android/APK, không tách module/UPM. Giữ cơ chế chỉnh độ khó bằng CF hiện có.
- **Model AI** nằm ngoài repo, ở `E:\HUST_2\20261\ProjectIII\EscapeFire_AI\models`. Chỉ chạy LLM thật khi chủ dự án yêu cầu; test thường dùng LLM giả.
- **Tài nguyên:**
  - Không import các gói trong `E:\UnityProject\UAC` (nguồn lậu).
  - Model nhân vật mới (trẻ em, người già, xe lăn) phải có giấy phép rõ ràng. Hỏi chủ dự án trước khi tải bất cứ thứ gì.
- **Test:**
  - Thao tác của người học phải đi qua `XRInputDriver` (tay cầm mô phỏng).
  - Mọi lối tắt kịch bản trong test phải có comment giải thích.
  - Kính VR thật đang hỏng: kiểm bằng XR mô phỏng và ảnh chụp từ `Tools/run_playmode.sh`.
- **Kiểm tra trước khi commit:**
  - `bash Tools/verify.sh` cho kiểm tra nhanh.
  - `bash Tools/verify.sh --unity` cho toàn bộ (15–25 phút). Unity Editor phải đóng, chỉ chạy 1 instance.
- **Trung thực:** báo cáo và CV chỉ ghi những gì có test hoặc số đo chứng minh. Số nào chưa đo thì ghi "chưa đo".

---

## 1. Tạo phòng bằng form có cấu trúc (ưu tiên 1, làm trước)

### Vì sao

- Hiện giáo viên gõ câu tự do trên `/teacher`, Gemma 3 4B sinh ra JSON phòng.
- Số đo thật (`docs/v4_scenario_benchmark.md`): sau khi sửa prompt chỉ có 48/60 phòng đúng mô tả. Gemma hay tự thêm người cần cứu và chọn sai loại phòng.
- Câu kiểu "phòng trên chung cư" không có trong `room_types`, nên LLM sẽ gán đại sang loại gần nhất.
- Nói bằng giọng còn thêm lỗi nhận dạng tiếng Việt (STT).

### Thiết kế 3 tầng

| Tầng | Ai làm | Nội dung |
|---|---|---|
| ① Khung | Form trên `/teacher`: dropdown, ô số, thanh trượt | Loại công trình (trường / chung cư mini / chung cư cao tầng / văn phòng), loại phòng, tầng (1–30), nguồn cháy (bếp gas, xe máy, ổ điện, tủ server...), loại cháy A/B/C/E, số người cần cứu theo kiểu (người lớn ngất, người già, trẻ em, xe lăn), độ khó, kỹ năng muốn luyện (R01–R10) |
| ② Sáng tạo | LLM, chỉ điền các trường còn trống | Bố trí đồ đạc trong danh mục cho phép, tên và lời thoại NPC, diễn biến cháy |
| ③ Kiểm tra | `validator.py` / `scenario.py` | Ràng buộc PCCC (bình đúng loại cháy, có lối thoát, số ghế trong giới hạn...); sai thì sửa hoặc dùng phòng mẫu |

### Việc cụ thể

1. **Form trên `Server/escapefire_edge/teacher.html`:**
   - Thêm form có cấu trúc; giữ ô câu tự do làm tuỳ chọn ("ghi chú thêm").
   - Các giá trị của form lấy từ `v4_catalog.json` hoặc `room_types`, không viết cứng hai nơi.
2. **Ép LLM trả đúng cấu trúc:**
   - Trong `llm.py`/`scenario.py`, gửi JSON Schema qua tham số `format` của Ollama (Ollama ≥ 0.5 hỗ trợ structured outputs).
   - `room_type`, `fire_class` và các trường danh sách đều là `enum`.
   - Trường nào giáo viên đã chọn trên form thì đặt sẵn, không để LLM sinh lại.
3. **Chế độ "nói rồi sửa form":**
   - Endpoint mới, ví dụ `POST /rooms/extract`: nhận câu nói (đã qua STT) hoặc câu gõ, LLM chỉ **trích ra các ô của form** (slot-filling) rồi trả về form đã điền sẵn.
   - Giáo viên sửa ô sai, bấm "Tạo".
   - Trích ý dễ hơn sinh cả phòng nên model nhỏ làm tốt hơn.
4. **Không có LLM vẫn chạy được:** nếu form đã đủ ô bắt buộc thì builder dựng được phòng mẫu theo tham số. LLM chỉ làm giàu thêm.

### Đo, đây là phần đóng góp nghiên cứu

- So sánh 3 cách trên cùng bộ 20 kịch bản đã có đáp án mong đợi (xem `Server/bench/scenario_benchmark.py`):
  - **A:** câu tự do (hiện tại);
  - **B:** form + LLM có schema;
  - **C:** nói/gõ → trích ra form → (giả lập) giáo viên sửa.
- Chỉ số:
  - tỉ lệ phòng đúng ý;
  - tỉ lệ JSON hợp lệ ngay lần đầu;
  - số ô phải sửa (cho C);
  - thời gian phản hồi.
- Mỗi cách chạy 3 lượt với Gemma thật, **chỉ khi chủ dự án cho phép chạy LLM thật**. Viết kết quả vào `docs/v8_room_authoring_benchmark.md`.

### Xong khi

- Test server (pytest) cho: form, schema, endpoint trích ý (dùng LLM giả), validator với loại công trình mới.
- Test Unity: một phòng tạo từ form được dựng trong game và chơi được (mở rộng `V7TeacherRoomTests`).
- Có bảng so sánh A/B/C. Nếu chưa được chạy LLM thật thì ghi rõ "chưa đo".

---

## 2. Kịch bản chung cư mini (ưu tiên 2)

### Nội dung

- Tòa 6–7 tầng, mỗi tầng 2–4 căn, **một cầu thang bộ duy nhất**, không có thang thoát hiểm ngoài.
- Tầng 1 là chỗ để xe máy: đám cháy bắt đầu ở đây, khói đi lên theo cầu thang (hiệu ứng ống khói).
- Người học ở một căn tầng 4–5. Những quyết định đúng:
  - báo động cả tầng và gọi 114;
  - **không** lao xuống cầu thang đầy khói;
  - đóng cửa căn hộ, chèn khăn ướt vào khe cửa;
  - tìm trẻ em đang trốn (dưới gầm giường, trong tủ);
  - ra ban công hoặc cửa sổ, phá hoặc mở "chuồng cọp" nếu có lối mở, ra hiệu cho lực lượng cứu hộ;
  - hoặc sang căn bên cạnh, hoặc lên mái, nếu kịch bản cho phép.
- Nguồn đúng/sai: đối chiếu `docs/pccc_ground_truth.md`, QCVN 06 và Luật PCCC (các file PDF đã có). Thêm luật mới (R11+) vào `SkillEvidence` nếu cần, kèm nguồn.

### Kỹ thuật

- Builder mới trong `Assets/Editor/EscapeFire/`, ví dụ `ApartmentBuilder.cs`, theo kiểu `BuildingBuilder`/`RescueBuilder`: hình khối dựng bằng code, dùng lại vật liệu và đồ đạc có sẵn.
- Thêm `apartment` / `mini_apartment` vào `room_types` để form ở mục 1 tạo được.

### Xong khi

- Có test PlayMode cho đường đi đúng (ở lại, chặn khói, ra ban công, được cứu) và đường đi sai (xuống cầu thang khói, bị ngạt). Tất cả qua `XRInputDriver`, có ảnh chụp.

---

## 3. Khói theo mô hình vùng (ưu tiên 3, kỹ thuật chính)

### Ý tưởng

- Mỗi không gian (phòng, buồng thang, hành lang) có **2 lớp**: lớp khói nóng ở trên và lớp không khí mát ở dưới. Đây là cách làm của phần mềm CFAST (NIST), rút gọn.
- Biến trạng thái mỗi vùng: chiều cao lớp khói, nhiệt độ lớp trên, nồng độ khói/CO.
- Lượng khói sinh ra phụ thuộc công suất đám cháy (HRR, tăng theo đường cong t²).
- Khói chảy qua cửa và ô thoáng theo chênh lệch chiều cao lớp khói: cửa mở thì khói lan, cửa đóng thì gần như không.
- Buồng thang nối các tầng theo chiều dọc, nên có hiệu ứng ống khói.

### Hệ quả trong game

- "Cúi thấp" trở thành vật lý thật: đầu người học ở trên hay dưới lớp khói quyết định lượng khói hít vào.
- Đóng cửa và chèn khăn ướt thật sự làm khói chậm lại.
- NPC hít khói thì có triệu chứng (mục 5).

### Kỹ thuật

- Viết thành lớp logic thuần (không phụ thuộc MonoBehaviour) để test được ngoài Unity, giống `HandSmoothing.cs`.
- Cập nhật bằng Jobs/Burst nếu nhiều vùng.
- Thay dần phần đang làm trong `SmokeDensityController` / `SmokeZone`, và giữ giao diện hiện có (`Thickness`, `ContainsXZ`) để không vỡ test cũ.
- Phần hiển thị (khói/sương) đọc chiều cao lớp khói để vẽ đúng tầng khói.
- Hiệu năng phải đạt mục tiêu trong `docs/v5_performance_comfort.md`.

### Xong khi

- **Test EditMode:**
  - cửa đóng thì phòng bên cạnh có khói ít hơn hẳn;
  - lớp khói hạ dần theo thời gian;
  - kết quả đúng chiều (định tính) với một ví dụ tính tay hoặc ví dụ trong tài liệu CFAST.
- **Test PlayMode:** người học đứng thẳng hít nhiều khói hơn hẳn khi cúi.
- Ghi rõ trong báo cáo đây là mô hình rút gọn, **không** phải CFAST đầy đủ.

---

## 4. Đám đông Social Force ở cầu thang (ưu tiên 4)

- Mô hình Helbing–Molnár. Mỗi người chịu ba lực:
  - lực kéo về đích;
  - lực đẩy từ người khác;
  - lực đẩy từ tường.
- Có thêm tham số hoảng loạn: hoảng thì đi nhanh hơn, đẩy nhau mạnh hơn, dễ đi theo đám đông.
- **Ứng dụng:** nhiều cư dân cùng đổ xuống cầu thang hẹp sẽ chen nhau, tắc ở cửa. Người học phải chọn chờ, đi đường khác, hoặc hướng dẫn mọi người.
- **Kỹ thuật:** logic thuần có thể test, chạy trên các NPC hiện có (`NPCSimulator`, `PanicRunner`), giới hạn khoảng 20–30 người cho Quest.
- **Xong khi:** test EditMode cho thấy lưu lượng qua cửa giảm khi đông hoặc hoảng loạn (hiệu ứng "nhanh hơn thì chậm hơn"); test PlayMode cho thấy cầu thang tắc khi nhiều người cùng xuống.

---

## 5. Nhân vật sống động hơn (song song với 2–4)

Hiện nhân vật chỉ có tư thế tĩnh và dáng đi thủ tục (`NpcBodyPose`, `ProceduralWalk`), trông "bình thường". Thêm:

1. **Triệu chứng ngạt khói theo liều hít vào** (lấy từ mô hình khói ở mục 3):
   - ho → chảy nước mắt, che mặt → lảo đảo → ngất;
   - mỗi mức là một tư thế hoặc hoạt hình thủ tục, kèm âm thanh.
2. **Mấp máy môi khớp với giọng nói:**
   - Piper (TTS) sinh âm vị → đổi sang hình miệng (viseme) → blendshape hoặc xương hàm của model;
   - nếu model không có blendshape thì xoay xương hàm theo độ lớn âm thanh (phương án dự phòng).
3. **Nhiều kiểu người:**
   - người già đi chậm, cần dìu;
   - trẻ em trốn và phải tìm (đúng hành vi thật của trẻ khi cháy);
   - người ngồi xe lăn không xuống thang bộ được, cần đưa tới chỗ chờ cứu;
   - model mới cần có giấy phép rõ ràng, hỏi trước khi tải.
4. **NPC có tính cách do LLM điều khiển:**
   - có người hoảng loạn không nghe, có người đòi quay lại lấy đồ;
   - người học thuyết phục bằng giọng nói; LLM chấm câu nói theo vài tiêu chí cố định (rõ ràng, có chỉ dẫn hành động, bình tĩnh);
   - có phương án dự phòng không cần LLM (từ khoá).
5. **(Tuỳ chọn) Ragdoll chủ động:**
   - thay `LimpBody` (con lắc thủ tục) bằng thân vật lý có bộ điều khiển PD giữ tư thế, để nạn nhân nửa tỉnh tự gượng dậy hoặc đổ vào người cứu;
   - chỉ làm nếu còn thời gian, và giữ các test kéo Rautek hiện có (`V3RescueTests`).
6. **(Tuỳ chọn) Avatar toàn thân cho người học:** IK từ đầu và hai tay, để nhìn xuống thấy thân mình khi bò hoặc cúi.

---

## 6. Ý tưởng phụ (làm nếu còn thời gian)

- **Mentor trả lời có trích dẫn (RAG):** cho mentor tra QCVN 06 và Luật PCCC, câu trả lời ghi rõ điều khoản để không bịa luật.
- **Director dùng contextual bandit:** so sánh với luật if-else hiện tại (luật đang thắng LLM: 42 % so với 28 %, xem `docs/v4_director_ablation.md`).
- **Bản đồ nhiệt ánh nhìn và đường đi** trong báo cáo sau buổi tập.

---

## 7. Thứ tự đề xuất và mốc

| Mốc | Việc | Kết quả cần có |
|---|---|---|
| M1 | Mục 1: form, schema, `/rooms/extract`, benchmark A/B/C (LLM giả) | Test pytest + Unity qua; bảng benchmark ghi "chưa đo" phần LLM thật |
| M2 | Mục 2: chung cư mini dựng được + đường đi đúng/sai | Test PlayMode + ảnh chụp |
| M3 | Mục 3: khói vùng thay khói cũ, giữ test cũ | Test EditMode/PlayMode, hiệu năng đạt |
| M4 | Mục 5.1–5.3: triệu chứng, mấp máy môi, trẻ em/người già | Test + ảnh/video ngắn (chỉ quay khi chủ dự án yêu cầu) |
| M5 | Mục 4 + 5.4: đám đông cầu thang, NPC thuyết phục | Test |
| M6 | Chạy LLM thật cho benchmark (khi được phép), cập nhật báo cáo và file bàn giao | `docs/v8_*.md` có số thật |

Sau mỗi mốc:
- chạy `bash Tools/verify.sh --unity`;
- cập nhật mục "Cập nhật" đầu file bàn giao (việc đã làm, số đo, việc còn lại);
- commit và push.

## 8. Câu CV có thể viết sau V8 (chỉ khi đã có số chứng minh)

- "Thiết kế quy trình tạo kịch bản lai: form có cấu trúc, LLM với JSON Schema, kèm validator ràng buộc PCCC; so sánh với nhập tự do trên 20 kịch bản (… % → … %)."
- "Mô hình khói hai lớp rút gọn (theo kiểu CFAST) và mô hình đám đông Social Force cho kịch bản cháy chung cư, chạy trên VR độc lập."

Phần "…" chỉ điền khi đã đo xong.
