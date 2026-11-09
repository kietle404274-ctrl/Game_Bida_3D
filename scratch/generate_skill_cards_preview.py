import os
import math
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from generate_skill_icons_preview import render_new_icon, get_font

OUT_PATH = r"C:/Users/kietl/.gemini/antigravity/brain/9d5928bb-c7f4-4193-b402-fd025536877b/skill_cards_redesign_preview.png"
OLD_DIR = r"d:/TAI_LIEU_HOC_TAP/DoAnTotNghiep/Code/Game_Bida_3D/Assets/Resources/Skills"


def render_remaining_icon(skill_id, size=220):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    glow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    d = ImageDraw.Draw(img)
    cx, cy = size // 2, size // 2
    R = size // 2 - 10
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=(10, 14, 24, 255))

    if skill_id == 1:
        # #01 Tường Băng Hàn Băng: 7-Crystal Glacial Prism Wall + Frost Runic Base + Rebounding Trajectory
        gd.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(35, 220, 255, 230), width=7)
        d.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(200, 252, 255, 255), width=3)
        peaks = [(-54, 10, -40, -28), (-34, 10, -22, -46), (-14, 10, 0, -60),
                 (8, 10, 22, -44), (28, 10, 44, -26)]
        for x0, y0, px, py in peaks:
            poly = [(cx + x0, cy + y0), (cx + px, cy + py), (cx + x0 + 28, cy + y0)]
            gd.polygon(poly, fill=(25, 195, 255, 210), outline=(180, 250, 255, 255), width=4)
            d.polygon(poly, fill=(85, 225, 255, 230), outline=(240, 255, 255, 255), width=2)
        d.line([(cx - 62, cy + 12), (cx + 62, cy + 12)], fill=(235, 255, 255, 255), width=4)
        # Rebound laser
        reb = [(cx - 48, cy + 52), (cx, cy + 14), (cx + 48, cy + 52)]
        gd.line(reb, fill=(255, 215, 70, 230), width=7)
        d.line(reb, fill=(255, 248, 190, 255), width=3)

    elif skill_id == 2:
        # #02 Phong Ấn Lỗ Đấu: Emerald-Gold Runic Octagram Barrier Seal + Chains Locking Pocket
        gd.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(45, 245, 175, 230), width=7)
        d.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(255, 220, 95, 255), width=3)
        d.ellipse([cx - 52, cy - 52, cx + 52, cy + 52], fill=(6, 12, 16, 255), outline=(60, 250, 185, 255), width=3)
        for k in range(2):
            sq = [(cx + math.cos(math.radians(90 * i + k * 45)) * 46,
                   cy + math.sin(math.radians(90 * i + k * 45)) * 46) for i in range(4)]
            gd.polygon(sq, outline=(45, 245, 175, 220), width=5)
            d.polygon(sq, outline=(200, 255, 230, 255), width=2)
        gd.line([(cx - 34, cy - 34), (cx + 34, cy + 34)], fill=(255, 210, 80, 240), width=9)
        gd.line([(cx - 34, cy + 34), (cx + 34, cy - 34)], fill=(255, 210, 80, 240), width=9)
        d.line([(cx - 34, cy - 34), (cx + 34, cy + 34)], fill=(255, 250, 210, 255), width=4)
        d.line([(cx - 34, cy + 34), (cx + 34, cy - 34)], fill=(255, 250, 210, 255), width=4)

    elif skill_id == 5:
        # #05 Bi Cái Bóng Ma: Spectral Cyan-Blue Phase Cue Ball piercing through translucent ghosted obstacle ball
        gd.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(95, 215, 255, 230), width=7)
        d.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(205, 248, 255, 255), width=3)
        # Ghosted opponent ball (dashed/translucent)
        d.ellipse([cx - 38, cy - 30, cx + 22, cy + 30], fill=(45, 75, 125, 120), outline=(130, 195, 255, 190), width=2)
        # Luminous Spectral Cue Ball + Phase beam piercing right through
        gd.line([(cx - 68, cy), (cx + 68, cy)], fill=(80, 225, 255, 230), width=8)
        d.line([(cx - 68, cy), (cx + 68, cy)], fill=(235, 255, 255, 255), width=3)
        gd.ellipse([cx - 6, cy - 32, cx + 58, cy + 32], fill=(80, 225, 255, 210))
        d.ellipse([cx, cy - 26, cx + 52, cy + 26], fill=(225, 252, 255, 255), outline=(110, 235, 255, 255), width=3)

    elif skill_id == 11:
        # #11 Hoán Vị Không Gian: Dual Quantum Portal Vortexes + Spatial S-Tether swapping Gold & Blue balls
        gd.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(35, 245, 215, 230), width=7)
        d.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(195, 255, 245, 255), width=3)
        # Curved swap portals & arrows
        gd.arc([cx - 52, cy - 48, cx + 52, cy + 48], start=200, end=340, fill=(35, 245, 215, 240), width=7)
        gd.arc([cx - 52, cy - 48, cx + 52, cy + 48], start=20, end=160, fill=(255, 195, 65, 240), width=7)
        d.arc([cx - 52, cy - 48, cx + 52, cy + 48], start=200, end=340, fill=(210, 255, 245, 255), width=3)
        d.arc([cx - 52, cy - 48, cx + 52, cy + 48], start=20, end=160, fill=(255, 240, 175, 255), width=3)
        # Left & Right Portal Balls
        for bx, col_b, col_out in [(cx - 38, (255, 210, 55, 255), (255, 250, 200, 255)),
                                   (cx + 38, (45, 185, 255, 255), (210, 248, 255, 255))]:
            gd.ellipse([bx - 24, cy - 24, bx + 24, cy + 24], fill=col_b[:3] + (180,))
            d.ellipse([bx - 18, cy - 18, bx + 18, cy + 18], fill=col_b, outline=col_out, width=3)

    glow = glow.filter(ImageFilter.GaussianBlur(radius=4))
    return Image.alpha_composite(glow, img)


def render_new_card(skill_id, top_tag, cooldown_txt, title_vi, title_en, desc_lines, accent_rgb):
    w, h = 360, 520
    card = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(card)

    f_top = get_font(13, True)
    f_cd = get_font(14, True)
    f_title = get_font(19, True)
    f_en = get_font(13, True)
    f_desc = get_font(14, False)

    # Outer luxury dark-gold & neon frame
    d.rounded_rectangle([2, 2, w - 3, h - 3], radius=22, fill=(26, 16, 10, 255), outline=(215, 150, 55, 255), width=3)
    d.rounded_rectangle([10, 10, w - 11, h - 11], radius=18, fill=(18, 12, 9, 255), outline=(145, 95, 35, 220), width=2)

    # Top timing tag
    d.rounded_rectangle([34, 22, w - 34, 52], radius=12, fill=(28, 20, 14, 255), outline=(210, 150, 60, 220), width=1)
    tw = d.textlength(top_tag, font=f_top)
    d.text(((w - tw) / 2, 28), top_tag, fill=(255, 220, 130), font=f_top)

    # Center Artwork Window
    d.rounded_rectangle([38, 64, w - 38, 256], radius=18, fill=(10, 12, 20, 255), outline=accent_rgb + (210,), width=2)
    icon_img = (render_new_icon(skill_id, 220) if skill_id in (3, 4, 6, 7, 8, 9, 10, 12)
                else render_remaining_icon(skill_id, 220)).resize((156, 156), Image.LANCZOS)
    card.paste(icon_img, ((w - 156) // 2, 74), icon_img)

    # Cooldown pill
    cd_w = 156
    d.rounded_rectangle([(w - cd_w) // 2, 238, (w + cd_w) // 2, 268], radius=12,
                        fill=(42, 26, 12, 255), outline=(245, 190, 85, 255), width=2)
    cw = d.textlength(cooldown_txt, font=f_cd)
    d.text(((w - cw) / 2, 244), cooldown_txt, fill=(255, 238, 185), font=f_cd)

    # Title banner
    d.rounded_rectangle([24, 280, w - 24, 344], radius=14, fill=(48, 26, 12, 255), outline=(240, 190, 90, 255), width=2)
    vw = d.textlength(title_vi, font=f_title)
    d.text(((w - vw) / 2, 288), title_vi, fill=(255, 250, 240), font=f_title)
    ew = d.textlength(title_en, font=f_en)
    d.text(((w - ew) / 2, 316), title_en, fill=accent_rgb + (255,), font=f_en)

    # Description box with accurate updated stats
    d.rounded_rectangle([26, 356, w - 26, h - 24], radius=14, fill=(14, 10, 8, 255), outline=(120, 82, 36, 200), width=1)
    yy = 370
    for line in desc_lines:
        lw = d.textlength(line, font=f_desc)
        d.text(((w - lw) / 2, yy), line, fill=(228, 224, 218), font=f_desc)
        yy += 22

    return card


def main():
    W, H = 1860, 720
    canvas = Image.new("RGBA", (W, H), (11, 15, 26, 255))
    cd = ImageDraw.Draw(canvas)

    f_title = get_font(28, True)
    f_sub = get_font(17, False)
    cd.text((38, 20), "MINH HỌA THẺ BÀI TUYỆT KỸ (SKILL CARD) SAU KHI ĐỒNG BỘ HÌNH ẢNH 3D & SỐ LIỆU MỚI NHẤT", fill=(255, 230, 120), font=f_title)
    cd.text((38, 58), "Cập nhật cả hình biểu tượng HD phát sáng lẫn thông số mô tả chính xác trên mặt thẻ bài (Overdrive +65%/-75% ma sát, Lỗ Hút 22cm, Xung Kích 38cm...)", fill=(185, 215, 245), font=f_sub)

    cards_spec = [
        (3, "DÙNG CUỐI LƯỢT (CHẶN ĐỊCH)", "HỒI CHIÊU: 3 LƯỢT", "#03. BẪY TRỌNG TRƯỜNG", "SINGULARITY GRAVITY WELL",
         ["Đặt Hố Đen Không Gian bán kính 28cm", "trên mặt bàn. TỒN TẠI 2 LƯỢT.", "Uốn cong quỹ đạo và hút lệch hướng", "mọi viên bi lăn ngang qua."],
         (255, 75, 245)),
        (4, "DÙNG TRƯỚC KHI BẮN (BUFF)", "HỒI CHIÊU: 2 LƯỢT", "#04. CÚ ĐÁNH SIÊU THANH", "HYPER-RAILGUN OVERDRIVE",
         ["Pháo Điện Từ Siêu Thanh: +65% tốc độ", "phóng bi cái, giảm 75% ma sát lăn cho", "cả bi cái lẫn bi mục tiêu đầu tiên,", "truyền +52% động năng xuyên phá."],
         (255, 65, 95)),
        (6, "DÙNG TRƯỚC / TRONG CÚ BẮN", "HỒI CHIÊU: 2 LƯỢT", "#06. PHANH TỪ TRƯỜNG", "CRIMSON MAGNETIC BRAKE",
         ["Khóa đứng bi cái ngay tại điểm chạm", "bi đầu tiên hoặc bấm [F] lần 2 bất kỳ", "lúc nào khi bi cái đang lăn để phanh", "đứng tức thì, chống rơi lỗ cái 100%."],
         (255, 55, 90)),
        (7, "DÙNG TRƯỚC KHI BẮN (BUFF)", "HỒI CHIÊU: 2 LƯỢT", "#07. MẮT THẦN TIÊN TRI", "ORACLE ALL-SEEING EYE",
         ["Khai mở Thiên Nhãn [CTRL]: Thước ngắm", "laser tính chính xác tối đa 5 băng,", "hiện quỹ đạo bi mục tiêu tới lỗ và", "khóa tâm hồng tâm khi chắc chắn ăn."],
         (55, 255, 165)),
        (8, "DÙNG TRƯỚC KHI BẮN (BUFF)", "HỒI CHIÊU: 3 LƯỢT", "#08. LỖ HÚT TỪ TÍNH", "ELECTROMAGNETIC POCKET",
         ["Triệu hồi Bão Sấm Điện Từ ở cả 6 lỗ", "(vùng hút 22cm): Tự động phóng sét", "cuốn các bi mục tiêu lăn gần miệng lỗ", "rơi thẳng vào lòng lỗ (trừ bi cái)."],
         (45, 175, 255)),
    ]

    x = 34
    for spec in cards_spec:
        c_img = render_new_card(*spec)
        canvas.paste(c_img, (x, 108), c_img)
        x += 362

    canvas.save(OUT_PATH)
    print("Saved card preview to:", OUT_PATH)


if __name__ == "__main__":
    main()

