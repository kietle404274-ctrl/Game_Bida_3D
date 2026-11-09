using System;

namespace Game.Billiards.Network
{
    public static class NetworkConstants
    {
        public const string GAME_VERSION = "1.0.0";
        public const byte MAX_PLAYERS = 2;

        // Custom Room Properties Keys
        public const string PROP_GAME_VERSION = "gv";
        public const string PROP_ROOM_STATE = "rs";
        public const string PROP_RACE_TARGET = "rt";
        public const string PROP_SHOT_TIMER = "st";
        public const string PROP_P1_READY = "p1r";
        public const string PROP_P2_READY = "p2r";
        public const string PROP_P1_NAME = "p1n";
        public const string PROP_P2_NAME = "p2n";
        public const string PROP_RACK_BALLS = "rb";
        public const string PROP_TABLE_THEME = "tt";
        public const string PROP_FIRST_BREAKER = "fb";
        public const string PROP_SPIN_SEED = "ss";
        public const string PROP_BREAK_METHOD = "bm";
        public const string PROP_RACK_INTRO = "ri";
        public const string PROP_SKILL_MODE = "sm";       // 1 = phòng chế độ Đấu Tuyệt Kỹ

        // Room States
        public const string STATE_WAITING = "Waiting";
        public const string STATE_READY = "Ready";
        public const string STATE_IN_MATCH = "InMatch";

        // Photon RaiseEvent Codes (Dành cho M8/M9)
        public const byte EVENT_SHOT_COMMAND = 101;
        public const byte EVENT_BALLS_SYNC = 102;
        public const byte EVENT_TURN_RESULT = 103;
        public const byte EVENT_MATCH_ENDED = 104;
        public const byte EVENT_CALL_SHOT = 105;
        public const byte EVENT_SURRENDER = 106;
        public const byte EVENT_STATS_SYNC = 107;
        public const byte EVENT_RACK_SYNC = 108;
        public const byte EVENT_AIM_SYNC = 109;
        public const byte EVENT_BALL_IN_HAND_CONFIRMED = 110;
        public const byte EVENT_NEXT_RACK = 111;
        public const byte EVENT_REMATCH = 112;
        public const byte EVENT_BALL_IN_HAND_PREVIEW = 113;
        public const byte EVENT_SHOT_REJECTED = 114;      // Master -> Client: lệnh đánh bị từ chối
        public const byte EVENT_SURRENDER_REQUEST = 115;  // Client -> Master: xin đầu hàng (Master quyết định)
        public const byte EVENT_CHAT_MESSAGE = 116;       // Gửi / nhận tin nhắn chat thời gian thực trong trận Online
        public const byte EVENT_VOICE_DATA = 117;         // Luồng gói âm thanh G.711 μ-law 8kHz thời gian thực (SendUnreliable)
        public const byte EVENT_VOICE_STATE = 118;        // Đồng bộ trạng thái bật/tắt Mic & Loa giữa 2 cơ thủ (SendReliable)
        public const byte EVENT_LAG_AIM_SYNC = 119;       // Đồng bộ hướng cơ thời gian thực trong pha Đua Băng (SendUnreliable)
        public const byte EVENT_LAG_SHOT_LOCK = 120;      // Chốt cú đánh Đua Băng (hướng + lực) để 2 bi xuất phát cùng lúc (SendReliable)
        public const byte EVENT_LAG_RESULT = 121;         // Master -> Client: Kết quả chấm điểm Đua Băng authoritative (SendReliable)
        public const byte EVENT_EMOJI_REACTION = 122;     // Đồng bộ thả Emoji động thời gian thực trong trận Online (SendReliable)
        public const byte EVENT_SKILL_DRAFT_PICK = 123;   // Chế độ Tuyệt Kỹ: lá bài mỗi người chọn đầu trận
        public const byte EVENT_SKILL_ACTIVATE = 124;     // Chế độ Tuyệt Kỹ: kích hoạt chiêu (kèm tham số đặt bẫy)
        public const byte EVENT_SKILL_TRAP_SKIP = 125;    // Chế độ Tuyệt Kỹ: bỏ qua pha bày bẫy cuối lượt
        public const byte EVENT_SKILL_MANUAL_STOP = 126;  // Chế độ Tuyệt Kỹ: bấm F phanh bi cái (Phanh Từ Trường)
        public const byte EVENT_SKILL_PLACEMENT_START = 127;   // Chế độ Tuyệt Kỹ: bắt đầu 15s đặt kỹ năng (Tường Băng, Bẫy Trọng Trường, Phong Ấn, Hoán Vị)
        public const byte EVENT_SKILL_PLACEMENT_TIMEOUT = 128; // Chế độ Tuyệt Kỹ: hết 15s chưa đặt kỹ năng -> mất hiệu lực, hồi chiêu & chuyển lượt
        public const byte EVENT_SKILL_AEGIS_RESCUE = 129;      // Chế độ Tuyệt Kỹ: Khiên Miễn Phạt kích hoạt hóa giải lỗi & hồi sinh bi cái

        public const string SKILL_ROOM_PREFIX = "SKILL";

        // Helper sinh mã phòng ngẫu nhiên (VD: "POOL-8821")
        public static string GenerateRoomId()
        {
            var rnd = new System.Random();
            int num = rnd.Next(1000, 9999);
            return $"POOL-{num}";
        }

        public static string GenerateSkillRoomId()
        {
            var rnd = new System.Random();
            int num = rnd.Next(1000, 9999);
            return $"{SKILL_ROOM_PREFIX}-{num}";
        }
    }
}
