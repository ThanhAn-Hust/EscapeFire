# Những điểm còn bất cập — việc cho kỳ sau (ghi ngày 23/12/2026)

Tính tới commit `ee4b2be`. Các mục dưới đây **chưa sửa** trong game.

## 1. Nội dung PCCC (làm trước)

Sát hạch đúng ở các bước chính, nhưng **chưa được cán bộ PCCC thẩm định**. Không gọi là "chuẩn PCCC" cho tới khi xong mục 1.6.

| # | Bất cập | Ở đâu | Việc cần làm |
| :-: | :--- | :--- | :--- |
| 1.1 | Lời nhắc FM-200 nói "xả khí ngạt", "trước khi hết oxy"; khi thua ghi "Ngạt khí FM-200". FM-200 dập lửa chủ yếu bằng làm mát, không phải bằng cách làm hết oxy | `FM200System.cs` | Sửa lời và lý do thua. Vẫn giữ yêu cầu rời phòng trước khi xả |
| 1.2 | Chỉ nói "cầm loa", không cảnh báo bỏng lạnh. Bình CO2 chỉ được cầm ở tay cầm cách nhiệt, không chạm thân loa | `FireOutCheck.cs`, `GuidedCoach.cs`, trạm 3 trong `LessonRoomBuilder.cs` | Sửa lời hướng dẫn. Thêm nhắc nguy cơ thiếu oxy khi phun CO2 trong phòng nhỏ, kín |
| 1.3 | Khăn ướt dễ bị hiểu là chống được khói độc; thực tế không cản khí CO | R07 trong `PcccRules.json`, `WetTowel.cs`, trạm 5 | Nói thêm: khăn không lọc được CO, phải thoát ngay |
| 1.4 | Cách chấm ép phải dập lửa: báo cháy rồi thoát an toàn mà không dùng bình thì mất 30/100 điểm (chọn bình 15, PASS 15). Luật 55/2024, Điều 25 khoản 1, chỉ yêu cầu chữa cháy "trong điều kiện, khả năng cho phép" | `AfterActionReport.BuildScorecard` | Thêm nhánh chấm cho quyết định sơ tán khi cháy lớn. Cần hỏi cán bộ PCCC về ranh giới |
| 1.5 | 113, 114, 115 sẽ gộp thành 113 theo Quyết định 1166/QĐ-TTg ngày 29/6/2026; giai đoạn 1 tới năm 2027, chưa thấy ngày áp dụng chính thức. Luật 55/2024, Điều 6, hiện vẫn ghi 114 | R01, biển báo, giọng đọc, bộ đàm | Theo dõi ngày áp dụng. Đưa số gọi về một chỗ cấu hình để đổi một lần |
| 1.6 | Phần lớn nguồn thao tác là tài liệu Mỹ hoặc bài hướng dẫn, không phải luật Việt Nam. R08 (thử cửa bằng mu bàn tay) chưa có nguồn Việt Nam; R11 chưa có số điều của TCVN 7161 | `pccc_ground_truth.md` | Mở lại từng nguồn, rồi nhờ cán bộ PCCC duyệt 12 quy tắc và thang điểm |

Thang điểm, mốc báo cháy 30 giây, ngưỡng nhắm gốc 60%, quét 50% là lựa chọn thiết kế, không phải quy định.

Nguồn: [Luật 55/2024/QH15](https://ntu.edu.vn/uploads/57/Doc/408/55_2024_qh15_luật-pccc,-cnch.pdf.pdf) (đã đọc Điều 6, 25), [NIST về HFC](https://www.nist.gov/el/fire-research-division-73300/suppressants-hydrofluorocarbons-hfcs), [Hà Tĩnh về bình CO2](https://hatinh.gov.vn/vi/bai-viet/kiem-soat-nguy-co-tinh-dien-khi-su-dung-binh-chua-chay-bang-khi-co), [Quyết định 1166](https://thuvienphapluat.vn/van-ban/Cong-nghe-thong-tin/Quyet-dinh-1166-QD-TTg-2026-phe-duyet-De-an-Tich-hop-cac-so-dich-vu-khan-cap-113-114-115-712985.aspx). Trừ Luật 55 và trang Hà Tĩnh, các nguồn này mới xem qua kết quả tìm kiếm.

## 2. Lý thuyết học tập

- **Chưa có người học thật.** Chỉ nói được là đã cài lý thuyết vào game, chưa nói được là giúp học tốt hơn. Cần so nhóm VR với nhóm xem video và kiểm tra lại sau một tuần (`evaluation_protocol.md`).
- **Con số tự đặt:** mức thành thạo 85%, gợi ý sau 8/16/24 giây, tham số của mô hình kỹ năng. Cần chỉnh lại bằng dữ liệu.
- **Phòng tạo tự động chỉ đo R03.** Màn 1–3 có luyện PASS và cúi thấp nhưng chưa ghi nhận.

## 3. AI tạo phòng (Gemma 3 4B)

- Đúng loại phòng và loại cháy 48/60 lượt; chưa chấm số cửa, kích thước, số người.
- Hay tự thêm người cần cứu dù mô tả không nhắc. Giáo viên phải xem trước.
- Hay hỏng ở căng-tin đông ghế, căng-tin một cửa, phòng thực hành tin học, phòng thí nghiệm hóa.
- Chọn thử thách lúc sát hạch: luật if-else nhắm kỹ năng yếu 42%, LLM 28%. Nên chuyển hẳn sang if-else; server hiện vẫn mặc định dùng LLM.
- Form tạo phòng (V8) chưa đo với LLM thật.

## 4. Kính thật và kiểm thử

- Chưa đóng gói APK; mới chạy qua máy tính.
- Bản `ee4b2be` chỉ thử bằng tay cầm giả lập. Cần thử lại trên Quest 2: cầm bằng tia, kéo cần báo cháy, dìu Hoa, kéo Nam.
- Viền đen chống say đang tắt ở mọi màn (`MovementVignette.On = false`). Nên thành tuỳ chọn trong menu cho người dễ say.
- Đầu ngón tay còn lún 2–5 cm vào bình khi cầm (số đo ngày 10/12).
- Vật đang cầm vẫn xuyên được qua tường.
