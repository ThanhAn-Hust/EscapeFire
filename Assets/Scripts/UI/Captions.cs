using System.Collections.Generic;

namespace EscapeFire.UI
{
    /// <summary>A few words and a pictogram that stand for a spoken line.</summary>
    public readonly struct Caption
    {
        public readonly string Icon, Text;
        public Caption(string icon, string text) { Icon = icon; Text = text; }
    }

    /// <summary>
    /// What is shown while the Mentor speaks (playtest 16/12: nobody reads whole sentences in the headset). The voice
    /// says the full line; the eyes get a pictogram and two to six words. Lines nobody reads aloud, such as the 114
    /// operator's, and lines the AI writes during play keep their full text.
    /// </summary>
    public static class Captions
    {
        private static readonly Dictionary<string, Caption> Exact = new Dictionary<string, Caption>();

        // beginning of the line -> what is shown
        private static readonly (string Start, string Icon, string Text)[] Known =
        {
            ("Hoa khuỵu chân", "rescue", "Chờ Hoa một chút"),
            ("Chào mừng sinh viên", "eye", "Nhìn quanh phòng"),
            ("Bình tĩnh, hít thở đều", "question", "Việc đầu tiên cần làm?"),
            ("Bình đã hết", "extinguisher", "Bình đã hết!"),
            ("Chuông không kêu", "bell", "Chuông hỏng! Còn cách nào?"),
            ("Chốt an toàn bị kẹt", "pin", "Chốt kẹt: xoay rồi giật mạnh"),
            ("Cửa nóng!", "door_hot", "Cửa NÓNG!"),
            ("Dừng lại! Không vào thang máy", "lift_no", "Không đi thang máy!"),
            ("Khi cháy, thang máy", "lift_no", "Thang máy dễ kẹt. Lối nào khác?"),
            ("Hoa bị choáng", "rescue", "Hoa bị choáng, cần dìu"),
            ("Hoa đã ra khỏi phòng", "check", "Hoa đã ra ngoài"),
            ("Minh đang dìu Hoa", "rescue", "Minh đang dìu Hoa"),
            ("Hãy áp MU bàn tay", "hand", "Áp MU bàn tay lên cửa"),
            ("Hạ thấp người xuống ngang tầm Hoa", "crouch", "Khom xuống ngang Hoa"),
            ("Đi chậm lại! Hoa", "rescue", "Chậm lại, nắm Hoa!"),
            ("Hệ thống xả khí ngạt FM-200", "exit", "Sắp xả khí: RA NGAY!"),
            ("Khói đen đặc đột ngột", "smoke", "Khói dày! Tư thế nào?"),
            ("Khăn đã ướt", "smoke", "Che khăn lên mũi miệng"),
            ("Kim đồng hồ áp suất", "warn", "Bình CO2 sắp hết"),
            ("Mất điện chiếu sáng! Chỉ còn đèn khẩn cấp. Hãy", "exit", "Tìm biển EXIT xanh"),
            ("Mất điện chiếu sáng", "warn", "Mất điện chiếu sáng!"), // exam: what happened, not what to do
            ("Nhấc bình xuống và giữ chắc", "extinguisher", "Nhấc bình, rồi rút chốt"),
            ("Than hồng bùng cháy lại", "flame", "Lửa bùng lại!"),
            ("Đám cháy đã tắt", "exit", "Lửa đã tắt, ra EXIT"),
            ("Nam đã vào buồng thang an toàn", "check", "Nam đã vào nơi an toàn"),
            ("Nam còn thở", "lungs", "Nam còn thở"),
            ("Tốt! Nam nằm nghiêng, đường thở thông. Đội", "check", "Tốt! Cáng đang lên"),
            ("Tốt! Nam nằm nghiêng", "check", "Tốt! Nam thở được"),
            ("Đã đỡ Nam. Kéo", "drag", "Kéo lùi chậm vào buồng thang"),
            ("Đưa bộ đàm lại gần miệng", "radio", "Đưa gần miệng hơn"),
        };

        /// <summary>Registers the short form of one exact line (the guided coach's steps).</summary>
        public static void Add(string line, string icon, string text) => Exact[line] = new Caption(icon, text);

        public static Caption For(string line)
        {
            if (string.IsNullOrEmpty(line)) return default;
            if (Exact.TryGetValue(line, out var c)) return c;
            foreach (var k in Known) if (line.StartsWith(k.Start)) return new Caption(k.Icon, k.Text);
            if (line.StartsWith("[Bạn]")) return new Caption("mic", line.Substring(5).Trim());
            if (line.StartsWith("[114]")) return new Caption("radio", line.Substring(5).Trim());
            if (line.StartsWith("[Cứu hộ]")) return new Caption("rescue", line.Substring(8).Trim());
            return new Caption(null, line);
        }
    }
}
