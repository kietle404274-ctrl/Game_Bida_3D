using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Billiards.Skills
{
    /// <summary>Mã 12 Tuyệt Kỹ của chế độ Đấu Tuyệt Kỹ Online.</summary>
    public enum SkillId
    {
        None = 0,
        IceWall = 1,          // Tường Băng Hàn Băng
        PocketSeal = 2,       // Phong Ấn Lỗ Đấu
        GravityWell = 3,      // Bẫy Trọng Trường
        Overdrive = 4,        // Cú Đánh Siêu Thanh
        PhantomCue = 5,       // Bi Cái Bóng Ma
        MagneticAnchor = 6,   // Phanh Từ Trường
        OracleSight = 7,      // Mắt Thần Tiên Tri
        MagneticPocket = 8,   // Lỗ Hút Từ Tính
        ShockwaveNova = 9,    // Xung Kích Nổ Khuôn
        MirageFog = 10,       // Màn Sương Ảo Ảnh
        QuantumSwap = 11,     // Hoán Vị Không Gian
        AegisShield = 12      // Khiên Miễn Phạt
    }

    /// <summary>Thời điểm được phép tung chiêu.</summary>
    public enum SkillTiming
    {
        OwnTurn,     // Dùng trong lượt của mình (trước khi bắn)
        EndOfTurn,   // Dùng sau khi đánh xong lượt (pha bày bẫy)
        Both         // Cả hai
    }

    public sealed class SkillDef
    {
        public SkillId Id;
        public string Name;
        public string ShortName;
        public string Description;
        public int CooldownTurns;
        public int TrapLifetimeTurns;   // 0 = không phải bẫy (chỉ tác dụng cho cú đánh hiện tại)
        public SkillTiming Timing;
        public bool NeedsPlacement;
        public Color Color;

        public bool CanUseOwnTurn => Timing == SkillTiming.OwnTurn || Timing == SkillTiming.Both;
        public bool CanUseEndOfTurn => Timing == SkillTiming.EndOfTurn || Timing == SkillTiming.Both;
        public bool IsTrap => TrapLifetimeTurns > 0;
    }

    public static class SkillDefinitions
    {
        public const int SkillCount = 12;
        public const int DraftOptionCount = 3;

        private static readonly Dictionary<SkillId, SkillDef> defs = new Dictionary<SkillId, SkillDef>
        {
            { SkillId.IceWall, new SkillDef { Id = SkillId.IceWall, Name = "Tường Băng Hàn Băng", ShortName = "TƯỜNG BĂNG",
                Description = "Đặt tảng băng gồ ghề dài 28cm (Q/E xoay). Mặt va chạm phẳng như băng bàn. Tồn tại 2 lượt.",
                CooldownTurns = 3, TrapLifetimeTurns = 2, Timing = SkillTiming.Both, NeedsPlacement = true, Color = new Color(0.22f, 0.86f, 1f) } },
            { SkillId.PocketSeal, new SkillDef { Id = SkillId.PocketSeal, Name = "Phong Ấn Lỗ Đấu", ShortName = "PHONG ẤN LỖ",
                Description = "Khóa 1 lỗ bằng ấn chú cổ ngữ trong lượt đối thủ. Bi chạm miệng lỗ bị bật ra. Tồn tại 1 lượt.",
                CooldownTurns = 3, TrapLifetimeTurns = 1, Timing = SkillTiming.EndOfTurn, NeedsPlacement = true, Color = new Color(0.24f, 0.94f, 0.70f) } },
            { SkillId.GravityWell, new SkillDef { Id = SkillId.GravityWell, Name = "Bẫy Trọng Trường", ShortName = "BẪY TRỌNG TRƯỜNG",
                Description = "Đặt vòng xoáy bán kính 22cm bẻ cong quỹ đạo mọi bi lăn qua. Tồn tại 2 lượt.",
                CooldownTurns = 3, TrapLifetimeTurns = 2, Timing = SkillTiming.EndOfTurn, NeedsPlacement = true, Color = new Color(0.76f, 0.45f, 1f) } },
            { SkillId.Overdrive, new SkillDef { Id = SkillId.Overdrive, Name = "Cú Đánh Siêu Thanh", ShortName = "SIÊU THANH",
                Description = "Cú đánh này: +65% tốc độ bi cái, truyền +52% tốc độ xuyên phá và giảm 75% ma sát lăn cho cả bi cái lẫn bi mục tiêu đầu tiên.",
                CooldownTurns = 2, Timing = SkillTiming.OwnTurn, Color = new Color(1f, 0.57f, 0.14f) } },
            { SkillId.PhantomCue, new SkillDef { Id = SkillId.PhantomCue, Name = "Bi Cái Bóng Ma", ShortName = "BÓNG MA",
                Description = "Cú đánh này: bi cái xuyên qua toàn bộ bi đối thủ và bi số 8, chỉ va chạm bi nhóm mình.",
                CooldownTurns = 4, Timing = SkillTiming.OwnTurn, Color = new Color(0.47f, 0.84f, 1f) } },
            { SkillId.MagneticAnchor, new SkillDef { Id = SkillId.MagneticAnchor, Name = "Phanh Từ Trường", ShortName = "PHANH TỪ",
                Description = "Cú đánh này: bi cái dừng đứng ngay khi chạm bi đầu tiên, hoặc khi bấm F lúc bi đang lăn.",
                CooldownTurns = 2, Timing = SkillTiming.OwnTurn, Color = new Color(1f, 0.20f, 0.32f) } },
            { SkillId.OracleSight, new SkillDef { Id = SkillId.OracleSight, Name = "Mắt Thần Tiên Tri", ShortName = "MẮT THẦN",
                Description = "Lượt này: thước ngắm bật tối đa 5 băng, hiện bi ảo khi gặp bi mục tiêu và đường bật băng của bi mục tiêu tới lỗ.",
                CooldownTurns = 2, Timing = SkillTiming.OwnTurn, Color = new Color(0.29f, 1f, 0.55f) } },
            { SkillId.MagneticPocket, new SkillDef { Id = SkillId.MagneticPocket, Name = "Lỗ Hút Từ Tính", ShortName = "LỖ HÚT",
                Description = "Cú đánh này: 6 lỗ hút bi mục tiêu lăn gần miệng lỗ (không hút bi cái).",
                CooldownTurns = 3, Timing = SkillTiming.OwnTurn, Color = new Color(0.18f, 0.62f, 1.0f) } },
            { SkillId.ShockwaveNova, new SkillDef { Id = SkillId.ShockwaveNova, Name = "Xung Kích Nổ Khuôn", ShortName = "XUNG KÍCH",
                Description = "Cú đánh này: khi bi cái chạm bi đầu tiên, sóng xung kích từ trường 38cm nổ tung hất văng mạnh các bi xung quanh.",
                CooldownTurns = 3, Timing = SkillTiming.OwnTurn, Color = new Color(1f, 0.69f, 0.16f) } },
            { SkillId.MirageFog, new SkillDef { Id = SkillId.MirageFog, Name = "Màn Sương Ảo Ảnh", ShortName = "SƯƠNG ẢO ẢNH",
                Description = "Lượt kế tiếp của đối thủ: tắt thước ngắm và giảm 40% thời gian lượt. Tồn tại 1 lượt.",
                CooldownTurns = 3, TrapLifetimeTurns = 1, Timing = SkillTiming.EndOfTurn, Color = new Color(0.69f, 0.49f, 1f) } },
            { SkillId.QuantumSwap, new SkillDef { Id = SkillId.QuantumSwap, Name = "Hoán Vị Không Gian", ShortName = "HOÁN VỊ",
                Description = "Chọn 1 bi của bạn và 1 bi của đối thủ (bất kỳ bi nào trước) để đổi chỗ tức thì (trừ bi cái, bi 8). Cần chọn nhóm bi mới được sử dụng.",
                CooldownTurns = 4, Timing = SkillTiming.OwnTurn, NeedsPlacement = true, Color = new Color(0.16f, 0.96f, 0.84f) } },
            { SkillId.AegisShield, new SkillDef { Id = SkillId.AegisShield, Name = "Khiên Miễn Phạt", ShortName = "KHIÊN MIỄN PHẠT",
                Description = "Cú đánh này: nếu phạm lỗi, bi cái hồi sinh và đối thủ không được đặt bi tự do.",
                CooldownTurns = 3, Timing = SkillTiming.OwnTurn, Color = new Color(1f, 0.88f, 0.29f) } },
        };

        public static SkillDef Get(SkillId id) => defs.TryGetValue(id, out var d) ? d : null;
        public static SkillDef Get(int id) => Get((SkillId)id);

        public static IEnumerable<SkillDef> All
        {
            get
            {
                for (int i = 1; i <= SkillCount; i++) yield return defs[(SkillId)i];
            }
        }

        /// <summary>Rút tất định 3 lá bài khác nhau cho người chơi (cả 2 máy tính ra cùng kết quả từ hạt giống phòng).</summary>
        public static SkillId[] DraftOptions(int seed, int playerIndex)
        {
            var rnd = new System.Random(unchecked(seed * 7919 + (playerIndex + 1) * 104729));
            var pool = new List<int>();
            for (int i = 1; i <= SkillCount; i++) pool.Add(i);
            var result = new SkillId[DraftOptionCount];
            for (int k = 0; k < DraftOptionCount; k++)
            {
                int pick = rnd.Next(pool.Count);
                result[k] = (SkillId)pool[pick];
                pool.RemoveAt(pick);
            }
            return result;
        }

        // ---- Tài nguyên hình ảnh (xuất sẵn vào Assets/Resources/Skills) ----

        private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

        private static Sprite LoadSprite(string path)
        {
            if (spriteCache.TryGetValue(path, out var s) && s != null) return s;
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            s.name = path;
            spriteCache[path] = s;
            return s;
        }

        public static Sprite CardSprite(SkillId id) => LoadSprite($"Skills/SkillCard_{(int)id:00}");
        public static Sprite CardBackSprite() => LoadSprite("Skills/SkillCard_Back");
        public static Sprite IconSprite(SkillId id) => LoadSprite($"Skills/SkillIcon_{(int)id:00}");
    }
}

