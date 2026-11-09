using UnityEngine;
using UnityEngine.UI;

namespace Game.Billiards.UI
{
    /// <summary>Biểu tượng nút dạng vector vẽ bằng code (trắng, nền trong suốt, khử răng cưa) - dùng cho các nút ở sảnh, phòng online và trong trận.</summary>
    public static class UiIconLibrary
    {
        private static Sprite check, cross, play, exit, copy, gear;
        private static Sprite skillCards, createRoomBadge, joinRoomArrow, homeLobby, powerExit, leavePortal;

        public static Sprite Check => check != null ? check : (check = AvatarLibrary.CreateShapeSprite((x, y) =>
            SegDist(x, y, -0.5f, 0f, -0.15f, -0.4f) <= 0.14f || SegDist(x, y, -0.15f, -0.4f, 0.55f, 0.42f) <= 0.14f));

        public static Sprite Cross => cross != null ? cross : (cross = AvatarLibrary.CreateShapeSprite((x, y) =>
            SegDist(x, y, -0.45f, -0.45f, 0.45f, 0.45f) <= 0.13f || SegDist(x, y, -0.45f, 0.45f, 0.45f, -0.45f) <= 0.13f));

        private static readonly Vector2[] PlayPoly = { new Vector2(-0.35f, 0.58f), new Vector2(-0.35f, -0.58f), new Vector2(0.62f, 0f) };
        public static Sprite Play => play != null ? play : (play = AvatarLibrary.CreateShapeSprite((x, y) => InPoly(PlayPoly, x, y)));

        /// <summary>
        /// Cổng thoát kiêm Rời Phòng (LeavePortal): Khung cổng vát cạnh công nghệ bên trái kèm mũi tên phóng thoát sắc nét sang phải.
        /// </summary>
        public static Sprite LeavePortal => leavePortal != null ? leavePortal : (leavePortal = AvatarLibrary.CreateShapeSprite((x, y) =>
        {
            // Khung cổng vòm chữ C vát góc bên trái
            bool portalFrame =
                SegDist(x, y, -0.50f, 0.62f, 0.02f, 0.62f) <= 0.075f ||
                SegDist(x, y, -0.50f, -0.62f, 0.02f, -0.62f) <= 0.075f ||
                SegDist(x, y, -0.64f, 0.46f, -0.64f, -0.46f) <= 0.08f ||
                SegDist(x, y, -0.64f, 0.46f, -0.50f, 0.62f) <= 0.075f ||
                SegDist(x, y, -0.64f, -0.46f, -0.50f, -0.62f) <= 0.075f;

            // Thân mũi tên và đầu mũi tên chevron phóng ra ngoài bên phải
            bool arrowShaft = SegDist(x, y, -0.22f, 0f, 0.54f, 0f) <= 0.085f;
            bool arrowWings =
                SegDist(x, y, 0.24f, 0.34f, 0.64f, 0f) <= 0.085f ||
                SegDist(x, y, 0.24f, -0.34f, 0.64f, 0f) <= 0.085f;

            return portalFrame || arrowShaft || arrowWings;
        }));

        // Giữ tương thích với code gọi UiIconLibrary.Exit bằng thiết kế cổng thoát sắc nét mới
        public static Sprite Exit => exit != null ? exit : (exit = LeavePortal);

        /// <summary>
        /// Icon 1 — Bộ Thẻ Bài Tuyệt Kỹ Xòe Quạt (SkillCards):
        /// Hai lá bài bo góc xếp xòe quạt (-14° và +10°), lá bài trước có viền kép + Ngôi Sao Kim Cương 4 Cánh ở tâm.
        /// </summary>
        public static Sprite SkillCards => skillCards != null ? skillCards : (skillCards = AvatarLibrary.CreateShapeSprite((x, y) =>
        {
            // Tọa độ cục bộ của lá bài trước (xoay nghiêng +8 độ, dịch nhẹ sang phải)
            RotatePoint(x - 0.10f, y - 0.02f, -8f * Mathf.Deg2Rad, out float fx, out float fy);
            float fDist = RoundedBoxSdf(fx, fy, 0.40f, 0.56f, 0.09f);

            // Lá bài trước: khung viền dày + 4 chấm kim cương góc + Ngôi Sao 4 Cánh ở tâm
            bool inFrontCardSilhouette = fDist <= 0.03f;
            bool frontCardBorder = fDist <= 0f && fDist >= -0.105f;
            bool frontInnerTrim = Mathf.Abs(fDist + 0.155f) <= 0.018f;

            // Ngôi sao kim cương 4 cánh ở tâm lá bài trước
            float ax = Mathf.Abs(fx), ay = Mathf.Abs(fy);
            bool centerStar = (ax / 0.23f + Mathf.Pow(ay / 0.31f, 0.68f) <= 1f) ||
                              (ay / 0.23f + Mathf.Pow(ax / 0.31f, 0.68f) <= 1f);
            // Bốn chấm góc lá bài trước
            bool cornerGems = (ax >= 0.22f && ax <= 0.29f && ay >= 0.36f && ay <= 0.43f);

            bool frontCardPixel = frontCardBorder || frontInnerTrim || centerStar || cornerGems;

            // Tọa độ cục bộ của lá bài sau (xoay nghiêng -16 độ, dịch sang trái, bị che khuất bởi lá bài trước)
            RotatePoint(x + 0.20f, y + 0.03f, 16f * Mathf.Deg2Rad, out float bx, out float by);
            float bDist = RoundedBoxSdf(bx, by, 0.38f, 0.54f, 0.09f);
            bool backCardBorder = !inFrontCardSilhouette && (bDist <= 0f && bDist >= -0.105f);
            bool backCardDetail = !inFrontCardSilhouette && (Mathf.Abs(bDist + 0.16f) <= 0.022f);

            return frontCardPixel || backCardBorder || backCardDetail;
        }));

        /// <summary>
        /// Icon 2 — Tạo Phòng Đấu Mới (CreateRoomBadge):
        /// Khiên Đấu Trường Lục Giác + 2 Cây Cơ Giao Chéo phía sau + Dấu Cộng (+) Lớn Phát Sáng ở chính tâm.
        /// </summary>
        public static Sprite CreateRoomBadge => createRoomBadge != null ? createRoomBadge : (createRoomBadge = AvatarLibrary.CreateShapeSprite((x, y) =>
        {
            // Dấu cộng (+) lớn ở chính tâm (có quầng khoảng trống bảo vệ xung quanh để nổi bật)
            bool plusSign =
                (Mathf.Abs(x) <= 0.095f && Mathf.Abs(y) <= 0.30f) ||
                (Mathf.Abs(y) <= 0.095f && Mathf.Abs(x) <= 0.30f);
            bool plusCutout =
                (Mathf.Abs(x) <= 0.165f && Mathf.Abs(y) <= 0.37f) ||
                (Mathf.Abs(y) <= 0.165f && Mathf.Abs(x) <= 0.37f);

            if (plusSign) return true;
            if (plusCutout) return false;

            // Khung khiên lục giác công nghệ (Hexagonal Arena Shield)
            float hx = Mathf.Abs(x);
            float hy = Mathf.Abs(y);
            float hexMetric = Mathf.Max(hx * 0.88f + hy * 0.50f, hy * 0.92f);
            bool hexOuter = hexMetric <= 0.64f && hexMetric >= 0.53f;

            // Hai cây cơ bida giao chéo ở 4 góc ngoài khung khiên
            bool crossedCues =
                (SegDist(x, y, -0.68f, -0.68f, 0.68f, 0.68f) <= 0.055f ||
                 SegDist(x, y, -0.68f, 0.68f, 0.68f, -0.68f) <= 0.055f) &&
                (hexMetric >= 0.42f && hexMetric <= 0.82f);

            return hexOuter || crossedCues;
        }));

        /// <summary>
        /// Icon phụ — Vào Phòng (JoinRoomArrow):
        /// Khung cổng lục giác bên phải kèm mũi tên tiến vào phòng.
        /// </summary>
        public static Sprite JoinRoomArrow => joinRoomArrow != null ? joinRoomArrow : (joinRoomArrow = AvatarLibrary.CreateShapeSprite((x, y) =>
        {
            bool arch =
                SegDist(x, y, -0.05f, 0.60f, 0.52f, 0.60f) <= 0.08f ||
                SegDist(x, y, 0.52f, 0.60f, 0.66f, 0f) <= 0.08f ||
                SegDist(x, y, 0.66f, 0f, 0.52f, -0.60f) <= 0.08f ||
                SegDist(x, y, -0.05f, -0.60f, 0.52f, -0.60f) <= 0.08f;

            bool arrow =
                SegDist(x, y, -0.64f, 0f, 0.24f, 0f) <= 0.085f ||
                SegDist(x, y, -0.04f, 0.32f, 0.32f, 0f) <= 0.085f ||
                SegDist(x, y, -0.04f, -0.32f, 0.32f, 0f) <= 0.085f;

            return arch || arrow;
        }));

        /// <summary>
        /// Icon 3 — Về Sảnh Chờ / Quay Lại Menu (HomeLobby):
        /// Mái vòm sảnh Esports góc cạnh hiện đại + hai trụ cổng và cửa vòm phát sáng ở giữa.
        /// </summary>
        public static Sprite HomeLobby => homeLobby != null ? homeLobby : (homeLobby = AvatarLibrary.CreateShapeSprite((x, y) =>
        {
            // Mái vòm đôi góc cạnh (Esports Roof Chevron)
            bool outerRoof =
                SegDist(x, y, -0.68f, 0.08f, 0f, 0.68f) <= 0.085f ||
                SegDist(x, y, 0f, 0.68f, 0.68f, 0.08f) <= 0.085f;
            bool roofPeakGem = (Mathf.Abs(x) + Mathf.Abs(y - 0.34f)) <= 0.13f;

            // Thân sảnh và hai trụ cổng đối xứng
            bool leftPillar = Box(x, y, -0.50f, -0.30f, -0.58f, 0.10f);
            bool rightPillar = Box(x, y, 0.30f, 0.50f, -0.58f, 0.10f);
            bool topBeam = Box(x, y, -0.50f, 0.50f, -0.02f, 0.12f);
            bool baseFloor = SegDist(x, y, -0.62f, -0.58f, 0.62f, -0.58f) <= 0.075f;

            // Viền khung cổng sảnh ở giữa
            bool portalDoor =
                SegDist(x, y, -0.16f, -0.58f, -0.16f, -0.14f) <= 0.055f ||
                SegDist(x, y, 0.16f, -0.58f, 0.16f, -0.14f) <= 0.055f ||
                SegDist(x, y, -0.16f, -0.14f, 0.16f, -0.14f) <= 0.055f;

            return outerRoof || roofPeakGem || leftPillar || rightPillar || topBeam || baseFloor || portalDoor;
        }));

        /// <summary>
        /// Icon 4 — Thoát Game (PowerExit):
        /// Biểu tượng Nút Nguồn Công Nghệ (Vòng tròn hở đỉnh + thanh nguồn dọc sắc nét + mũi tên xuất bên phải).
        /// </summary>
        public static Sprite PowerExit => powerExit != null ? powerExit : (powerExit = AvatarLibrary.CreateShapeSprite((x, y) =>
        {
            float cx = x + 0.08f;
            float r = Mathf.Sqrt(cx * cx + y * y);
            float angDeg = Mathf.Atan2(cx, y) * Mathf.Rad2Deg; // 0 độ ở đỉnh trên (12h)

            // Vòng cung nguồn (hở ở đỉnh trên +-36 độ và hở nhẹ bên phải cho mũi tên)
            bool inRingRadius = r >= 0.42f && r <= 0.58f;
            bool topGap = Mathf.Abs(angDeg) < 36f;
            bool rightArrowGap = angDeg > 68f && angDeg < 112f;
            bool powerRing = inRingRadius && !topGap && !rightArrowGap;

            // Thanh nguồn dọc ở đỉnh 12h
            bool powerBar = SegDist(cx, y, 0f, 0.12f, 0f, 0.68f) <= 0.085f;

            // Mũi tên xuất nhỏ gọn hướng sang phải
            bool exitArrow =
                SegDist(x, y, 0.10f, 0f, 0.66f, 0f) <= 0.075f ||
                SegDist(x, y, 0.42f, 0.24f, 0.68f, 0f) <= 0.075f ||
                SegDist(x, y, 0.42f, -0.24f, 0.68f, 0f) <= 0.075f;

            return powerRing || powerBar || exitArrow;
        }));

        public static Sprite Copy => copy != null ? copy : (copy = AvatarLibrary.CreateShapeSprite((x, y) =>
            // thẻ phía trước (khung)
            (Box(x, y, -0.2f, 0.58f, -0.58f, 0.2f) && !Box(x, y, -0.08f, 0.46f, -0.46f, 0.08f)) ||
            // thẻ phía sau (chỉ góc trái - trên)
            Box(x, y, -0.58f, -0.46f, -0.2f, 0.58f) || Box(x, y, -0.58f, 0.1f, 0.46f, 0.58f)));

        public static Sprite Gear => gear != null ? gear : (gear = AvatarLibrary.CreateShapeSprite((x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r < 0.2f) return false;
            if (r <= 0.42f) return true;
            if (r > 0.6f) return false;
            float ang = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            float m = Mathf.Repeat(ang, 45f);
            return m < 11f || m > 34f;
        }));

        /// <summary>
        /// Gắn hoặc thay thế icon vector sắc nét cho một Button (tự động ẩn đối tượng "Icon" ghép bằng khối thô cũ).
        /// </summary>
        public static Image ApplyButtonIcon(Button b, Sprite icon, Color iconColor, float size = 24f, float leftOffset = 28f)
        {
            if (b == null || icon == null) return null;

            Transform oldIcon = b.transform.Find("Icon");
            if (oldIcon != null)
            {
                // Nếu button vốn có "Icon" ở vị trí cụ thể (như nút menu chính), kế thừa toạ độ nhưng ẩn các mảnh ghép cũ
                oldIcon.gameObject.SetActive(false);
            }

            Transform existing = b.transform.Find("Glyph");
            Image img;
            if (existing != null)
            {
                img = existing.GetComponent<Image>();
            }
            else
            {
                GameObject go = new GameObject("Glyph", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = b.gameObject.layer;
                go.transform.SetParent(b.transform, false);
                img = go.GetComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
            }

            RectTransform gr = img.rectTransform;
            if (oldIcon is RectTransform oldRt && oldRt.anchorMin == new Vector2(0.5f, 0.5f) && oldRt.anchorMax == new Vector2(0.5f, 0.5f) && Mathf.Abs(oldRt.anchoredPosition.x) > 10f)
            {
                gr.anchorMin = oldRt.anchorMin;
                gr.anchorMax = oldRt.anchorMax;
                gr.pivot = oldRt.pivot;
                gr.anchoredPosition = oldRt.anchoredPosition;
            }
            else
            {
                gr.anchorMin = gr.anchorMax = new Vector2(0f, 0.5f);
                gr.pivot = new Vector2(0.5f, 0.5f);
                gr.anchoredPosition = new Vector2(leftOffset, 0f);
            }

            gr.sizeDelta = new Vector2(size, size);
            img.sprite = icon;
            img.color = iconColor;
            img.gameObject.SetActive(true);
            return img;
        }

        private static void RotatePoint(float x, float y, float rad, out float rx, out float ry)
        {
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            rx = x * c - y * s;
            ry = x * s + y * c;
        }

        private static float RoundedBoxSdf(float px, float py, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(px) - (halfW - radius);
            float qy = Mathf.Abs(py) - (halfH - radius);
            float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outDist + inDist - radius;
        }

        private static bool Box(float x, float y, float x0, float x1, float y0, float y1)
        {
            return x >= x0 && x <= x1 && y >= y0 && y <= y1;
        }

        private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby));
            float dx = px - (ax + abx * t), dy = py - (ay + aby * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static bool InPoly(Vector2[] p, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                if (((p[i].y > y) != (p[j].y > y)) &&
                    (x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }
    }
}
