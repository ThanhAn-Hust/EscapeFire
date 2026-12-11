# Định hướng V8 — EscapeFire (10/12/2026, bản sửa)

File này giao việc cho người làm tiếp. Đọc trước: `docs/BAN_GIAO_2026-12-07.md` (hiện trạng, cách chạy, quy ước).

**Hướng chính của V8: kỹ thuật thao tác tay VR thật sự**, cho mọi thứ mượt hơn và giống thật hơn, **thay vì dựng thêm phòng**.

Lý do:
- Người chơi VR đánh giá sản phẩm qua cảm giác tay ngay trong 30 giây đầu.
- Hiện thao tác mới ở mức cơ bản của XRI:
  - đồ cầm lên là "dính" thẳng vào tay;
  - bàn tay không có tư thế ngón;
  - tay xuyên qua tường và đồ đạc;
  - bình chữa cháy nhẹ như cầm bút.
- Phòng và kịch bản mới (chung cư, đám đông...) để sau. Khi làm, chúng dùng lại toàn bộ phần thao tác này.

Bước đầu đã có (commit `b22706a`):
- kéo Nam (Rautek) và dìu Hoa có lọc rung tay (One Euro), có quán tính;
- ragdoll thủ tục cho đầu và tay chân Nam;
- rung tay cầm cho các thao tác cứu người;
- test với tay cầm rung giả lập.

V8 làm tiếp theo đúng tinh thần đó cho mọi thao tác tay.

---

## 0. Quy ước bắt buộc (không được phá)

- **Nhánh:** làm trên `feature/vr-lesson-upgrade`, không merge vào `develop` hay `server`. Commit nhỏ và push.
- **Không đụng vào:** `Server/tools/`, file "Feedback 8.10.m4a", `docs/Feedback_12_11_26_Transcript.md` (file này giữ trên máy, không commit).
- **Không làm:** không build Android/APK, không tách module/UPM. Giữ cơ chế chỉnh độ khó bằng CF hiện có.
- **Model AI** nằm ngoài repo, ở `E:\HUST_2\20261\ProjectIII\EscapeFire_AI\models`. Chỉ chạy LLM thật khi chủ dự án yêu cầu.
- **Tài nguyên:**
  - Không import các gói trong `E:\UnityProject\UAC` (nguồn lậu).
  - Model, hoạt hình hay plugin mới phải có giấy phép rõ ràng. Hỏi chủ dự án trước khi tải bất cứ thứ gì.
  - Tự viết kỹ thuật, không mua hay copy toolkit tay vật lý có sẵn: phần tự viết mới là đóng góp kỹ thuật.
- **Test:**
  - Thao tác của người học phải đi qua `XRInputDriver` (`Assets/Tests/PlayMode/XR/XRInputDriver.cs`).
  - Mọi lối tắt kịch bản trong test phải có comment giải thích.
- **Kiểm tra trước khi commit:**
  - `bash Tools/verify.sh` cho kiểm tra nhanh.
  - `bash Tools/verify.sh --unity` cho toàn bộ (15–25 phút). Unity Editor phải đóng, chỉ chạy 1 instance.
  - Test có hình: `bash Tools/run_playmode.sh "<filter>" <tên>`, ảnh lưu ở `Logs/Demo/`.
- **Không làm vỡ bài diễn tập hiện có:** `V0FullDrillTests`, `V3RescueTests`, `V5FlowTests` phải luôn qua.
- **Trung thực:** báo cáo và CV chỉ ghi những gì có test hoặc số đo chứng minh. Số nào chưa đo thì ghi "chưa đo".

---

## 1. Nguyên tắc chung cho mọi thao tác tay

1. **Mỗi tính năng có số đo thay thế cho "cảm giác"**, vì test mô phỏng không cảm được. Đo bằng test PlayMode, theo mẫu `V3RescueTests.Rautek_ShakyControllers_BodyMovesSmoothly_LimbsHangLimp`:
   - độ rung (cm) khi giữ yên;
   - tốc độ đổi đột ngột giữa hai khung hình;
   - độ trễ so với tay cầm (ms);
   - độ xuyên vào vật (cm);
   - thời gian khung hình (ms).
2. **Tay cầm giả lập phải có rung** (±1–2 cm, seed cố định). Khi đã có dữ liệu thật thì dùng quỹ đạo tay thật (mục 3).
3. **Logic thuần tách khỏi MonoBehaviour** để test EditMode được (ví dụ `HandSmoothing.cs`).
4. **Kiểm code đã có trước khi viết mới:** `SecondHand.cs` (cầm hai tay), `HingeGrab.cs` (bản lề), `ExtinguisherPin.cs`, `ExtinguisherHorn.cs`, `PushBarDoor.cs`, `Handrail.cs`, `ExtinguisherXRBinding.cs` (có rung tay cầm), `RigRealismSetup.cs` (cấu hình grab). Nâng cấp những file này, đừng viết song song.
5. **Hiệu năng:** giữ mục tiêu trong `docs/v5_performance_comfort.md`. Vật lý tay chạy ở `FixedUpdate`; đặt `fixedDeltaTime` theo tần số kính (72/90 Hz).

---

## 2. Các kỹ thuật cần làm, theo thứ tự

### 2.1 Tay vật lý (nền cho mọi thứ khác)

- **Bàn tay là Rigidbody** bám theo tay cầm bằng lực/vận tốc (bộ điều khiển PD cho vị trí và góc quay), không đặt vị trí trực tiếp.
- **Chạm tường, bàn, cửa thì tay dừng lại**, không xuyên qua. Có "bóng tay" mờ chỉ chỗ tay cầm thật khi hai vị trí lệch quá khoảng 3 cm.
- **Tay lệch quá xa** (khoảng 30 cm, kẹt sau tường) thì dịch tay về vị trí thật, không để tay bị kẹt.
- **Đồ đang cầm** đi theo tay vật lý bằng khớp vật lý (ConfigurableJoint) hoặc PD, không đặt vị trí trực tiếp. Nhờ vậy cầm bình chữa cháy đập vào tường thì bình dừng lại.
- **Tương thích XRI:** interactor vẫn là `NearFarInteractor`, chỉ phần hiển thị và phần va chạm của tay là vật lý.
- **Xong khi** có test PlayMode chứng minh:
  - đưa tay vào tường thì tay xuyên dưới 1 cm;
  - giữ yên với tay cầm rung thì tay vật lý rung ít hơn tay cầm;
  - đẩy được cửa (`PushBarDoor`, cửa Lab) bằng lực tay, không cần cầm;
  - các bài diễn tập cũ vẫn qua.

### 2.2 Ngón tay ôm theo vật

- **Khi cầm:** từng ngón cong dần cho tới khi chạm bề mặt vật (dò bằng raycast hoặc spherecast theo cung cong của ngón). Không làm tư thế tay riêng cho từng món đồ.
- **Độ cong theo lực bóp:** độ cong cơ bản theo giá trị grip/trigger dạng analog, để có tư thế thả lỏng, chỉ tay và nắm chặt.
- **Model tay:** dùng model tay có sẵn trong dự án hoặc gói XRI Hands (đã có giấy phép Unity). Hỏi trước nếu cần tải.
- **Xong khi:** test chụp ảnh tay cầm bình, tay nắm cửa, lan can; đầu ngón cách bề mặt vật dưới 1 cm, không ngón nào xuyên vào vật.

### 2.3 Cảm giác nặng và cầm hai tay

- **Vật nặng bám theo tay chậm hơn và khó vung:** lực PD theo khối lượng, giới hạn gia tốc. Tay cầm rung nhẹ khi nhấc lên.
- **Bình chữa cháy (4–8 kg):**
  - một tay xách quai;
  - tay kia cầm vòi (`ExtinguisherHorn`), vòi có quán tính;
  - cầm một tay thì bình chúi xuống và khó nhắm.
- **Xong khi:** test đo được bình nặng trễ tay nhiều hơn vật nhẹ; nhắm trúng gốc lửa bằng hai tay tốt hơn bằng một tay (số đo từ `FireSuppressionModel`).

### 2.4 Thao tác bình chữa cháy chân thật

- **Rút chốt** bằng động tác kéo thật: cầm khoen, kéo ra theo trục chốt, cần lực tối thiểu (tay cầm rung khi chốt bật ra).
- **Bóp cò** mạnh nhẹ theo lực bóp analog (đã có một phần trong `ExtinguisherXRBinding`): lưu lượng, âm thanh và độ rung theo lực bóp.
- **Phun:** có lực giật nhẹ, vòi rung; hết bình thì tay cầm báo.
- **Xong khi:** test qua `XRInputDriver` cho đủ trình tự rút chốt (P) → nhắm (A) → bóp (S) → quét (S), mỗi bước có số đo.

### 2.5 Bò dưới khói bằng tay

- **Ở tư thế thấp,** người học chống tay xuống sàn (nắm grip khi tay chạm sàn) rồi kéo người đi, giống kiểu leo trèo trong game VR.
- **Kết hợp với cúi thật:** đầu thấp và tay chống sàn thì di chuyển bằng tay; đứng lên thì về cách đi bằng thumbstick như cũ.
- **Hợp bài học R07 "luôn giữ thấp"**, ít game PCCC có.
- **Chống chóng mặt:** chuyển động bám sát tay, có vignette tuỳ chọn.
- **Xong khi:** test bò qua một đoạn hành lang có khói chỉ bằng tay (không dùng thumbstick); đầu luôn dưới ngưỡng thấp; tính được R07.

### 2.6 Cửa và tay nắm vật lý

- **Cửa có bản lề và lực cản:** đẩy bằng tay vật lý hoặc kéo bằng tay nắm, có quán tính, tự đóng (cửa chống cháy).
- **Tay nắm:** vặn tay nắm rồi mới mở được (đã có `HingeGrab`, nâng lên vật lý).
- **Chặn cửa:** đẩy cửa bằng vai hoặc thân khi hai tay đang bận (kéo nạn nhân).
- **Xong khi:** các test mở cửa hiện có vẫn qua và chuyển sang dùng tay vật lý; thêm test cửa tự đóng và test chặn cửa bằng thân.

### 2.7 Rung tay cầm theo từng sự kiện

- **Bảng rung thống nhất** (biên độ, thời lượng, mẫu) cho:
  - cầm đồ;
  - chạm tường;
  - rút chốt;
  - phun;
  - cửa nóng (`DoorHeatChecker`);
  - chạm người;
  - tuột tay.
- **Một lớp dùng chung** (mở rộng `HandHaptics` trong `HandSmoothing.cs`), không gọi `SendHapticImpulse` rải rác.
- **Test:** tay cầm giả lập không có rung thật, nên test kiểm rằng đúng sự kiện thì gọi đúng mẫu rung (dùng bản ghi giả).

### 2.8 Avatar toàn thân (làm sau 2.1–2.6)

- **IK từ đầu và hai tay:** nhìn xuống thấy thân mình khi bò hoặc cúi, tay avatar trùng tay vật lý.
- **Không bắt buộc**; làm nếu còn thời gian.

---

## 3. Kiểm trên kính thật: quy trình và ghi quỹ đạo tay

Kính Quest 2 đang hỏng. Khi có kính (sửa xong hoặc mượn được), Claude/agent **không tự đeo kính hay cử động tay cầm được**. Người thật phải đeo kính và chơi; agent chuẩn bị, ghi số liệu và phân tích.

Kết nối Quest Link/Air Link chạy game từ Unity Editor trên PC. Không build APK.

1. **Agent chuẩn bị:** mở cảnh, cài bộ ghi quỹ đạo, chọn danh sách bài thử (mỗi bài 1–2 phút).
2. **Người đeo kính chơi** các bài thử:
   - cầm bình;
   - rút chốt;
   - phun;
   - đẩy cửa;
   - bò;
   - kéo Nam;
   - dìu Hoa.
3. **Bộ ghi quỹ đạo** (việc cần làm, ví dụ `Assets/Scripts/Diagnostics/PoseRecorder.cs`):
   - ghi vị trí và góc quay thật của đầu và hai tay, cùng giá trị nút, mỗi khung hình;
   - ghi thời gian khung hình;
   - lưu ra `Logs/Poses/<thời gian>_<bài>.json`.
4. **Phát lại quỹ đạo thật trong test** (`XRInputDriver` đọc file ghi). Test tự động khi đó dùng rung tay thật thay vì rung giả.
   - Đây là cầu nối giữa kính thật và test tự động.
   - Có thể ghi vào báo cáo: "kiểm thử hồi quy bằng quỹ đạo tay thật".
5. **Người chơi chấm cảm giác** theo thang 1–5 cho từng bài (mượt, giống thật, chóng mặt). Agent ghi kết quả vào `docs/v8_headset_sessions.md`, kèm số đo từ bộ ghi.
6. **Agent đọc log và số đo,** chỉnh tham số (độ cứng PD, cutoff bộ lọc, khối lượng), rồi người chơi thử lại. Lặp cho tới khi điểm cảm giác đạt.

Khi kính kết nối với PC, agent làm được:
- chạy game qua Unity Editor (có MCP Unity);
- đọc console và log;
- chụp màn hình góc nhìn của game;
- đọc file ghi quỹ đạo;
- chạy `adb` nếu bật chế độ nhà phát triển, để quay màn hình kính và đọc log thiết bị.

---

## 4. Tạo phòng bằng form có cấu trúc (giữ, làm gọn: vài ngày)

Đây là phần nghiên cứu có số so sánh, không phải dựng phòng.

- **Form trên `Server/escapefire_edge/teacher.html`:**
  - các ô dropdown, số và thanh trượt: loại phòng có sẵn, nguồn cháy, loại cháy, số người cần cứu, độ khó, kỹ năng muốn luyện;
  - giá trị lấy từ `v4_catalog.json` / `room_types`, không viết cứng hai nơi;
  - ô câu tự do để làm "ghi chú thêm".
- **Ép LLM trả đúng cấu trúc:** gửi JSON Schema qua tham số `format` của Ollama, các trường danh sách là `enum`. Ô nào giáo viên đã chọn thì đặt sẵn.
- **`POST /rooms/extract`:** câu nói hoặc câu gõ → LLM chỉ trích ra các ô của form → giáo viên sửa → bấm tạo.
- **Benchmark:** so sánh A (câu tự do) / B (form + schema) / C (trích ý rồi sửa) trên bộ 20 kịch bản có sẵn (`Server/bench/scenario_benchmark.py`).
  - Chỉ số: phòng đúng ý, JSON hợp lệ ngay lần đầu, số ô phải sửa, thời gian.
  - LLM thật chỉ chạy khi được phép; trước đó ghi "chưa đo".
  - Kết quả vào `docs/v8_room_authoring_benchmark.md`.
- **Xong khi:** pytest cho form, schema và extract (LLM giả); `V7TeacherRoomTests` dựng được phòng tạo từ form.

---

## 5. Để sau (không làm trong V8 trừ khi xong hết mục 2–4)

- Kịch bản chung cư mini (cầu thang duy nhất, xe máy cháy tầng 1, chuồng cọp, trẻ em trốn, chờ cứu ở ban công).
- Khói theo mô hình hai lớp rút gọn kiểu CFAST.
- Đám đông Social Force ở cầu thang.
- Nhân vật:
  - triệu chứng ngạt khói theo liều;
  - mấp máy môi theo giọng Piper;
  - người già, trẻ em, xe lăn;
  - NPC hoảng loạn cần thuyết phục bằng giọng nói.
- Ragdoll chủ động (PD) thay `LimpBody`.
- Mentor trích dẫn QCVN 06 (RAG); director dùng contextual bandit.

---

## 6. Thứ tự và mốc

| Mốc | Việc | Kết quả cần có |
|---|---|---|
| M1 | 2.1 tay vật lý | Test xuyên < 1 cm, đẩy cửa bằng tay, diễn tập cũ vẫn qua |
| M2 | 2.2 ngón tay + 2.7 bảng rung | Ảnh tay cầm 3 loại vật; test sự kiện → mẫu rung |
| M3 | 2.3 + 2.4 bình chữa cháy nặng, hai tay, rút chốt thật | Test PASS đủ 4 bước có số đo |
| M4 | 3. bộ ghi quỹ đạo + phát lại trong test | Phát lại một file ghi mẫu (tự tạo khi chưa có kính) |
| M5 | 2.5 bò bằng tay + 2.6 cửa vật lý | Test bò không dùng thumbstick; test cửa tự đóng |
| M6 | 4. form tạo phòng + benchmark (LLM giả) | pytest + Unity qua |
| M7 | Buổi thử kính thật (khi có kính), chỉnh tham số | `docs/v8_headset_sessions.md` có điểm cảm giác + số đo |

Sau mỗi mốc:
- chạy `bash Tools/verify.sh --unity`;
- cập nhật mục "Cập nhật" đầu file bàn giao (việc đã làm, số đo, việc còn lại);
- commit và push.

## 7. Câu CV có thể viết sau V8 (chỉ khi đã có số chứng minh)

- "Tự xây hệ tương tác tay vật lý cho VR (bàn tay điều khiển PD, ngón tay ôm theo vật thể, vật nặng cầm hai tay, bò bằng tay), kiểm thử tự động bằng quỹ đạo tay thật ghi từ Quest 2; tay xuyên vật < … cm, độ rung giảm …×."
- "Quy trình tạo kịch bản lai: form có cấu trúc, LLM với JSON Schema, kèm validator PCCC; so với nhập tự do trên 20 kịch bản: … % → … %."

Phần "…" chỉ điền khi đã đo xong.
