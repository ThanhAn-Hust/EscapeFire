# Cơ sở lý thuyết EdTech của EscapeFire

Theo góp ý của thầy ngày 19/11 (`docs/Feedback_19_11_Transcript.md`): xuất phát từ 8–10 lý thuyết, bỏ những cái không hợp với bài toán, nghĩ xem cái hợp sẽ đưa vào **bài dập lửa** thế nào, rồi chọn **2–3 cái khả thi nhất** để cài đặt.

## 1. Sàng lọc 10 lý thuyết

| # | Lý thuyết (tác giả) | Ý chính | Hợp với bài dập lửa VR? | Kết luận |
| :-: | :--- | :--- | :--- | :--- |
| 1 | **Học qua trải nghiệm** (Kolb, 1984) | Trải nghiệm → nhìn lại → rút ra quy tắc → thử lại | Rất hợp: ván diễn tập là trải nghiệm, AAR là nhìn lại | **Chọn** |
| 2 | **Giàn giáo trong vùng phát triển gần** (Vygotsky, 1978; Wood, Bruner & Ross, 1976) | Hỗ trợ vừa đủ ở mức người học gần làm được, rồi rút dần | Rất hợp: người mới không biết bắt đầu từ đâu | **Chọn** |
| 3 | **Học đến thành thạo + truy vết tri thức** (Bloom, 1968; Corbett & Anderson, 1994) | Chỉ học tiếp khi đã thành thạo phần trước; ước lượng mức thành thạo từng kỹ năng từ hành vi | Hợp: 12 kỹ năng PCCC quan sát được trong VR | **Chọn** |
| 4 | Tự nhớ lại (Roediger & Karpicke, 2006) | Tự nhớ lại thông tin thì nhớ lâu hơn đọc lại | Hợp, nhưng là kỹ thuật hỗ trợ trong lý thuyết 1–2 | Dùng như kỹ thuật phụ |
| 5 | Tải nhận thức (Sweller, 1988) | Trí nhớ làm việc có hạn, nên mỗi lần một việc | Hợp, là nguyên tắc thiết kế giao diện | Dùng như ràng buộc thiết kế |
| 6 | Luyện tập có chủ đích (Ericsson và cộng sự, 1993) | Luyện đúng điểm yếu, có phản hồi ngay | Hợp, nhưng trùng ý với lý thuyết 3 | Gộp vào 3 |
| 7 | Luyện chịu áp lực (Meichenbaum, 1985) | Tiếp xúc với áp lực tăng dần, có kiểm soát | Hợp với cháy thật, nhưng cần đo sinh lý (nhịp tim) mới chứng minh được | Không cài đặt |
| 8 | Trạng thái dòng chảy (Csikszentmihalyi, 1990) | Độ khó vừa sức thì người học tập trung, say mê | Thầy cũng nói "phù hợp" rất khó đo; game hiện có CF điều chỉnh độ khó | Không làm lý thuyết chính |
| 9 | Học từ thất bại (Kapur, 2008) | Thất bại có hướng dẫn rồi mới dạy thì hiểu sâu hơn | Hợp một phần: hậu quả khi sai (dầu bùng, điện giật) | Dùng như kỹ thuật phụ |
| 10 | Học đặt trong bối cảnh (Lave & Wenger, 1991) | Học trong bối cảnh thật thì dễ chuyển giao | Đúng là lý do dùng VR, nhưng khó cài đặt thành cơ chế riêng | Dùng để giải thích vì sao chọn VR |

Ba lý thuyết được chọn bổ trợ cho nhau thành một vòng học khép kín:
- **Kolb** cho biết **vòng học** gồm những gì.
- **Giàn giáo** cho biết **hỗ trợ bao nhiêu** trong mỗi vòng.
- **Học đến thành thạo** cho biết **khi nào được đi tiếp** sang vòng khó hơn.

## 2. Ba lý thuyết cài đặt vào bài dập lửa

### 2.1 Học qua trải nghiệm (Kolb, 1984)

| Giai đoạn của Kolb | Trong EscapeFire | Đã có trong code |
| :--- | :--- | :--- |
| Trải nghiệm cụ thể | Ván diễn tập VR: dập lửa bằng PASS, ngắt điện, cứu người, thoát nạn | `LabProgressiveScenarioController`, khoá học 6 màn |
| Quan sát phản tư | AAR: điểm từng mục, đường đi trên bản đồ (đỏ là chỗ đứng trong khói), ĐẠT/CHƯA từng kỹ năng | `AARController`, `TrajectoryView` |
| Khái quát hoá | Mỗi lỗi gắn với một luật PCCC có nguồn; nhận xét gợi mở (Socratic) | `PcccRules.json`, `AfterActionReport` |
| Thử nghiệm chủ động | Làm lại, màn tiếp theo, phòng lạ (giảng viên mô tả hoặc phòng mẫu) | `AARController.Retry` / `NextLevel`, `TeacherRoom` |

**Tự đánh giá (đã thêm 07/12):** trước khi xem điểm, người học chọn bước mình nghĩ làm chưa đúng; điểm, nút, biểu đồ và bản đồ ẩn cho tới lúc đó. Sau đó hiện mức khớp với kết quả thật và lưu lại (`SelfAssessment`, `SelfAssessmentStore`).

### 2.2 Giàn giáo trong vùng phát triển gần (Vygotsky, 1978; Wood, Bruner & Ross, 1976)

| Thành phần | Trong EscapeFire | Đã có trong code |
| :--- | :--- | :--- |
| Hỗ trợ vừa đủ, tăng dần khi người học kẹt | Thang gợi ý: hỏi (0 s) → nói việc cần làm (8 s) → làm sáng vật cần dùng (16 s) → mũi tên dẫn đường (24 s) | `GuidedCoach` |
| Chia nhỏ nhiệm vụ | Mỗi lần một việc, phụ đề trước mắt | `GuidedCoach`, `ViewSubtitle` |
| Rút dần hỗ trợ | Bài giảng → Có hướng dẫn → Sát hạch (không gợi ý); khoá học từ thùng rác cháy tới sát hạch tổng hợp | `Course.json`, `TrainingMode` |

**Theo từng người (đã thêm 07/12):** kỹ năng vừa làm sai được gợi ý sau 4/8/12 giây, bình thường 8/16/24, đã thành thạo 24/48/72 (không tắt hẳn để không ai bị kẹt). Làm đúng sau gợi ý là bằng chứng yếu hơn trong mô hình kỹ năng; mức gợi ý đã cần được ghi vào AAR (`Scaffolding`). Các con số là giả định thiết kế, chưa hiệu chỉnh bằng dữ liệu.

### 2.3 Học đến thành thạo + truy vết tri thức (Bloom, 1968; Corbett & Anderson, 1994)

| Thành phần | Trong EscapeFire | Đã có trong code |
| :--- | :--- | :--- |
| Mục tiêu chia thành kỹ năng nhỏ | 12 kỹ năng PCCC R01–R12, mỗi kỹ năng có luật và nguồn | `PcccRules.json` |
| Ước lượng mức thành thạo từ hành vi | Mô hình BKT, cập nhật từ diễn tập, trắc nghiệm, phòng sinh (bài giảng chưa ghi vào mô hình) | `SkillModel`, `SkillStore`, `SkillEvidence` |
| Luyện bổ sung đúng chỗ yếu | AI đạo diễn ưu tiên thử thách luyện kỹ năng yếu; trắc nghiệm chỉ ra cần ôn ở đâu | `MicroAIGovernor`, Challenge Composer, `FinalQuizController` |
| Chỉ đi tiếp khi đạt chuẩn | Màn sau mở khi qua màn trước và thành thạo các kỹ năng đo được của màn đó; xếp sao | `Course.Unlocked` |

**Mở màn theo kỹ năng (đã thêm 07/12):** ngưỡng 0,85, chỉ xét kỹ năng màn đó đo được (phòng sinh: R03; ván Lab: R01–R04, R07–R10); chưa đạt thì game nói rõ cần làm đúng thêm gì và ôn trạm nào; đã mở thì không khoá lại. Chưa có người học thật nào thử, nên chưa biết ngưỡng này có quá khắt khe không.

## 3. Cách chứng minh lý thuyết có tác dụng

Theo giao thức `docs/evaluation_protocol.md`, so hai nhóm: kịch bản cố định và đầy đủ cơ chế.

| Lý thuyết | Chỉ số đo |
| :--- | :--- |
| Kolb | Điểm lần 2 so với lần 1 sau AAR; mức khớp giữa tự đánh giá và kết quả thật |
| Giàn giáo | Số gợi ý cần đến giảm dần qua các màn; kết quả màn Sát hạch (không gợi ý) |
| Học đến thành thạo | Mức thành thạo BKT tăng qua các buổi; trắc nghiệm sau 1 tuần; hành vi đúng trong phòng lạ |

## Tài liệu tham khảo

- Kolb, D. A. (1984). *Experiential Learning: Experience as the Source of Learning and Development*. Prentice-Hall.
- Vygotsky, L. S. (1978). *Mind in Society: The Development of Higher Psychological Processes*. Harvard University Press.
- Wood, D., Bruner, J. S., & Ross, G. (1976). The role of tutoring in problem solving. *Journal of Child Psychology and Psychiatry, 17*(2), 89–100.
- Bloom, B. S. (1968). Learning for mastery. *Evaluation Comment, 1*(2), 1–12.
- Corbett, A. T., & Anderson, J. R. (1994). Knowledge tracing: Modeling the acquisition of procedural knowledge. *User Modeling and User-Adapted Interaction, 4*(4), 253–278.
- Roediger, H. L., & Karpicke, J. D. (2006). Test-enhanced learning. *Psychological Science, 17*(3), 249–255.
- Sweller, J. (1988). Cognitive load during problem solving. *Cognitive Science, 12*(2), 257–285.
- Ericsson, K. A., Krampe, R. T., & Tesch-Römer, C. (1993). The role of deliberate practice in the acquisition of expert performance. *Psychological Review, 100*(3), 363–406.
- Meichenbaum, D. (1985). *Stress Inoculation Training*. Pergamon.
- Csikszentmihalyi, M. (1990). *Flow: The Psychology of Optimal Experience*. Harper & Row.
- Kapur, M. (2008). Productive failure. *Cognition and Instruction, 26*(3), 379–424.
- Lave, J., & Wenger, E. (1991). *Situated Learning: Legitimate Peripheral Participation*. Cambridge University Press.
