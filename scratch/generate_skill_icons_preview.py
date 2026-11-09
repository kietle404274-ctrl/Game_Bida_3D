import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT_PATH = r"C:/Users/kietl/.gemini/antigravity/brain/9d5928bb-c7f4-4193-b402-fd025536877b/skill_icons_audit_and_redesign_preview.png"
OLD_DIR = r"d:/TAI_LIEU_HOC_TAP/DoAnTotNghiep/Code/Game_Bida_3D/Assets/Resources/Skills"


def get_font(size, bold=True):
    candidates = [
        r"C:\Windows\Fonts\segoeuib.ttf" if bold else r"C:\Windows\Fonts\segoeui.ttf",
        r"C:\Windows\Fonts\arialbd.ttf" if bold else r"C:\Windows\Fonts\arial.ttf",
    ]
    for c in candidates:
        if os.path.exists(c):
            return ImageFont.truetype(c, size)
    return ImageFont.load_default()


def draw_glow_circle(draw, cx, cy, r, color, width=3):
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=color, width=width)


def render_new_icon(skill_id, size=220):
    """Render high-res 220x220 proposed emblem icon matching the upgraded 3D VFX."""
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    glow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    d = ImageDraw.Draw(img)
    cx, cy = size // 2, size // 2
    R = size // 2 - 10

    # Dark cosmic medallion base
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=(10, 14, 24, 255))

    if skill_id == 3:
        # #03 Bẫy Trọng Trường: Composite real 1024x1024 Singularity Vortex textures!
        tex_dir = r"d:/TAI_LIEU_HOC_TAP/DoAnTotNghiep/Code/Game_Bida_3D/Assets/Resources/Textures/Skills"
        t1 = os.path.join(tex_dir, "gw_base_abyss_and_nebula.png")
        t2 = os.path.join(tex_dir, "gw_inner_photon_swirl.png")
        t3 = os.path.join(tex_dir, "gw_runic_outer_rim.png")
        if os.path.exists(t1) and os.path.exists(t2) and os.path.exists(t3):
            s_tex = size - 16
            im1 = Image.open(t1).convert("RGBA").resize((s_tex, s_tex), Image.LANCZOS)
            im2 = Image.open(t2).convert("RGBA").resize((s_tex, s_tex), Image.LANCZOS)
            im3 = Image.open(t3).convert("RGBA").resize((s_tex, s_tex), Image.LANCZOS)
            comp = Image.alpha_composite(Image.alpha_composite(im1, im2), im3)
            img.paste(comp, (8, 8), comp)
        d.ellipse([cx - R, cy - R, cx + R, cy + R], outline=(26, 235, 255, 240), width=3)
        return img

    elif skill_id == 4:
        # #04 Cú Đánh Siêu Thanh: Composite real 1024x1024 Hyper-Railgun Plasma Halo + Dual Barrel + Cue Ball & Sparks
        tex_dir = r"d:/TAI_LIEU_HOC_TAP/DoAnTotNghiep/Code/Game_Bida_3D/Assets/Resources/Textures/Skills"
        t_od = os.path.join(tex_dir, "od_railgun_plasma_halo.png")
        if os.path.exists(t_od):
            s_tex = size - 12
            im_od = Image.open(t_od).convert("RGBA").resize((s_tex, s_tex), Image.LANCZOS)
            img.paste(im_od, (6, 6), im_od)
        # Dual Railgun Barrel + >>>> chevrons + Cue ball & Fire/Lightning sparks
        gd.line([(cx - 58, cy + 28), (cx + 48, cy - 24)], fill=(255, 40, 82, 230), width=16)
        d.line([(cx - 60, cy + 16), (cx + 42, cy - 34)], fill=(255, 225, 100, 255), width=3)
        d.line([(cx - 50, cy + 38), (cx + 52, cy - 12)], fill=(255, 225, 100, 255), width=3)
        for g in range(3):
            gx = cx - 20 + g * 22
            gy = cy + 8 - g * 11
            pts = [(gx - 11, gy - 9), (gx + 5, gy - 7), (gx - 2, gy + 9)]
            col_g = (140, 250, 255, 255) if g % 2 == 1 else (255, 230, 110, 255)
            gd.line(pts, fill=(0, 200, 255, 220) if g % 2 == 1 else (255, 45, 85, 220), width=6)
            d.line(pts, fill=col_g, width=3)
        bx, by = cx + 26, cy - 13
        gd.ellipse([bx - 24, by - 24, bx + 24, by + 24], fill=(255, 60, 90, 220))
        d.ellipse([bx - 17, by - 17, bx + 17, by + 17], fill=(255, 252, 242, 255), outline=(255, 215, 80, 255), width=3)
        bolt = [(cx - 58, cy + 30), (cx - 38, cy + 10), (cx - 22, cy + 20), (cx - 4, cy - 2), (bx - 12, by + 6)]
        gd.line(bolt, fill=(0, 215, 255, 255), width=6)
        d.line(bolt, fill=(220, 255, 255, 255), width=2)

    elif skill_id == 6:
        # #06 Phanh Từ Trường: Crimson-Red Double-Octagon Brake Lock Reticle + 4 Silver Clamps locking Cue Ball
        oct_out = [(cx + math.cos(math.radians(45 * i + 22.5)) * (R - 8),
                    cy + math.sin(math.radians(45 * i + 22.5)) * (R - 8)) for i in range(8)]
        oct_in = [(cx + math.cos(math.radians(45 * i + 22.5)) * (R - 28),
                   cy + math.sin(math.radians(45 * i + 22.5)) * (R - 28)) for i in range(8)]
        gd.polygon(oct_out, outline=(255, 38, 82, 240), width=8)
        d.polygon(oct_out, outline=(255, 80, 115, 255), width=3)
        gd.polygon(oct_in, outline=(255, 38, 82, 210), width=6)
        d.polygon(oct_in, outline=(255, 160, 180, 255), width=2)
        # Laser crosshairs
        gd.line([(cx - R + 14, cy), (cx + R - 14, cy)], fill=(255, 38, 82, 200), width=5)
        gd.line([(cx, cy - R + 14), (cx, cy + R - 14)], fill=(255, 38, 82, 200), width=5)
        d.line([(cx - R + 14, cy), (cx + R - 14, cy)], fill=(255, 190, 205, 240), width=2)
        d.line([(cx, cy - R + 14), (cx, cy + R - 14)], fill=(255, 190, 205, 240), width=2)
        # 4 Metallic Silver Clamps at 45 deg
        for k in range(4):
            ang = math.radians(45 + k * 90)
            ux, uy = math.cos(ang), math.sin(ang)
            px, py = -uy, ux
            p0 = (cx + ux * 58 + px * 16, cy + uy * 58 + py * 16)
            p1 = (cx + ux * 32 + px * 12, cy + uy * 32 + py * 12)
            p2 = (cx + ux * 32 - px * 12, cy + uy * 32 - py * 12)
            p3 = (cx + ux * 58 - px * 16, cy + uy * 58 - py * 16)
            gd.line([p0, p1, p2, p3], fill=(160, 230, 255, 230), width=7)
            d.line([p0, p1, p2, p3], fill=(240, 250, 255, 255), width=4)
        # Locked Cue Ball center
        gd.ellipse([cx - 26, cy - 26, cx + 26, cy + 26], fill=(255, 38, 82, 200))
        d.ellipse([cx - 22, cy - 22, cx + 22, cy + 22], fill=(248, 252, 255, 255), outline=(255, 55, 95, 255), width=3)

    elif skill_id == 7:
        # #07 Mắt Thần Tiên Tri: Golden-Emerald All-Seeing Eye (Thiên Nhãn) + 5-Cushion Laser Trajectory
        # Golden Sunburst Rays
        for i in range(16):
            ang = math.radians(i * 22.5)
            r1 = R - 8 if i % 2 == 0 else R - 20
            gd.line([(cx + math.cos(ang) * 32, cy + math.sin(ang) * 32),
                     (cx + math.cos(ang) * r1, cy + math.sin(ang) * r1)], fill=(255, 210, 75, 160), width=4)
        gd.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(60, 255, 165, 220), width=6)
        d.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(255, 220, 95, 255), width=3)
        # Eye Almond Contour
        eye_pts = []
        for i in range(24):
            t = i / 24.0 * math.pi * 2
            ex = cx + math.cos(t) * 64
            ey = cy + math.sin(t) * 34 * (1.0 - 0.25 * math.cos(t) ** 2)
            eye_pts.append((ex, ey))
        gd.polygon(eye_pts, fill=(10, 45, 38, 240), outline=(65, 255, 175, 255), width=7)
        d.polygon(eye_pts, fill=(8, 28, 26, 255), outline=(255, 228, 110, 255), width=3)
        # Emerald-Gold Iris & Slit Pupil
        gd.ellipse([cx - 26, cy - 26, cx + 26, cy + 26], fill=(40, 255, 170, 230))
        d.ellipse([cx - 22, cy - 22, cx + 22, cy + 22], fill=(25, 215, 145, 255), outline=(255, 235, 120, 255), width=3)
        d.polygon([(cx, cy - 17), (cx + 6, cy), (cx, cy + 17), (cx - 6, cy)], fill=(255, 252, 220, 255))
        # Multi-cushion laser bounce line
        laser = [(cx - 52, cy + 48), (cx + 56, cy + 22), (cx - 46, cy - 42), (cx + 38, cy - 54)]
        gd.line(laser, fill=(50, 255, 160, 220), width=6)
        d.line(laser, fill=(210, 255, 235, 255), width=2)

    elif skill_id == 8:
        # #08 Lỗ Hút Từ Tính: Indigo-Violet (#4729EB) + Electric Blue (#1E90FF) + Ice Cyan (#73F5FF) Electromagnetic Pocket Vortex
        gd.ellipse([cx - R + 5, cy - R + 5, cx + R - 5, cy + R - 5], outline=(30, 144, 255, 230), width=8)
        d.ellipse([cx - R + 5, cy - R + 5, cx + R - 5, cy + R - 5], outline=(115, 245, 255, 255), width=3)
        d.ellipse([cx - R + 16, cy - R + 16, cx + R - 16, cy + R - 16], outline=(71, 41, 235, 240), width=3)
        # Deep pocket abyss
        gd.ellipse([cx - 40, cy - 40, cx + 40, cy + 40], fill=(30, 144, 255, 200))
        d.ellipse([cx - 34, cy - 34, cx + 34, cy + 34], fill=(4, 6, 14, 255), outline=(115, 245, 255, 255), width=3)
        # 6 Spiral Lightning Arcs pulling into the pocket
        for k in range(6):
            base = math.radians(k * 60)
            pts = []
            for s in range(10):
                u = s / 9.0
                r = 34 + u * (R - 42)
                a = base + u * 0.85 + math.sin(s * 1.9) * 0.08
                pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
            gd.line(pts, fill=(30, 144, 255, 240), width=6)
            d.line(pts, fill=(200, 250, 255, 255), width=2)
        # Object ball being pulled in
        bx, by = cx + 42, cy - 26
        gd.ellipse([bx - 18, by - 18, bx + 18, by + 18], fill=(115, 245, 255, 220))
        d.ellipse([bx - 14, by - 14, bx + 14, by + 14], fill=(255, 215, 60, 255), outline=(255, 255, 255, 255), width=2)

    elif skill_id == 9:
        # #09 Xung Kích Nổ Khuôn: Octagonal EMP Shockwave Starburst + Electric Cyan & Amber Blast scattering balls
        oct_pts = [(cx + math.cos(math.radians(45 * i + 22.5)) * (R - 8),
                    cy + math.sin(math.radians(45 * i + 22.5)) * (R - 8)) for i in range(8)]
        gd.polygon(oct_pts, outline=(255, 165, 30, 230), width=8)
        d.polygon(oct_pts, outline=(255, 220, 95, 255), width=3)
        # 8-pointed EMP starburst
        star_pts = []
        for i in range(16):
            ang = math.radians(i * 22.5)
            rad = (R - 14) if i % 2 == 0 else 28
            star_pts.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
        gd.polygon(star_pts, fill=(255, 140, 20, 180), outline=(60, 240, 255, 240), width=6)
        d.polygon(star_pts, fill=(255, 200, 60, 210), outline=(220, 252, 255, 255), width=2)
        # Scattered balls flying outward
        for ang_deg, col_b in [(35, (255, 70, 70)), (155, (60, 160, 255)), (275, (255, 210, 50))]:
            a = math.radians(ang_deg)
            bx, by = cx + math.cos(a) * 56, cy + math.sin(a) * 56
            d.ellipse([bx - 11, by - 11, bx + 11, by + 11], fill=col_b + (255,), outline=(255, 255, 255, 255), width=2)
        d.ellipse([cx - 18, cy - 18, cx + 18, cy + 18], fill=(255, 252, 235, 255), outline=(60, 240, 255, 255), width=3)

    elif skill_id == 10:
        # #10 Màn Sương Ảo Ảnh: Swirling Violet Mirage Clouds + Crossed-Out Blinded Aim Reticle + -40% Sandglass
        gd.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(175, 95, 255, 230), width=7)
        d.ellipse([cx - R + 6, cy - R + 6, cx + R - 6, cy + R - 6], outline=(225, 180, 255, 255), width=3)
        # Swirling fog clouds
        for fy, fw, col_f in [(-24, 52, (150, 80, 245, 190)), (4, 64, (190, 120, 255, 210)), (30, 48, (130, 65, 225, 190))]:
            gd.rounded_rectangle([cx - fw, cy + fy - 14, cx + fw, cy + fy + 14], radius=14, fill=col_f)
            d.rounded_rectangle([cx - fw + 6, cy + fy - 9, cx + fw - 6, cy + fy + 9], radius=10, fill=(225, 195, 255, 180))
        # Broken / Blinded Aim Reticle + Slash
        d.ellipse([cx - 34, cy - 34, cx + 34, cy + 34], outline=(255, 235, 255, 240), width=3)
        gd.line([(cx - 48, cy + 48), (cx + 48, cy - 48)], fill=(255, 60, 120, 240), width=9)
        d.line([(cx - 48, cy + 48), (cx + 48, cy - 48)], fill=(255, 210, 230, 255), width=4)

    elif skill_id == 12:
        # #12 Khiên Miễn Phạt: 3D Geodesic Hexagonal Energy Dome (Ice-Cyan #38F5FF + Holy Gold #FFDC52 + Octagram Star)
        # Outer Octagram Sacred Ring
        for k in range(2):
            sq = [(cx + math.cos(math.radians(90 * i + k * 45)) * (R - 10),
                   cy + math.sin(math.radians(90 * i + k * 45)) * (R - 10)) for i in range(4)]
            gd.polygon(sq, outline=(255, 210, 70, 210), width=5)
            d.polygon(sq, outline=(255, 235, 130, 255), width=2)
        # Radiant Shield Crest + 3D Hex Geodesic Lattice
        shield = [
            (cx, cy - 62),
            (cx + 54, cy - 34),
            (cx + 44, cy + 26),
            (cx, cy + 64),
            (cx - 44, cy + 26),
            (cx - 54, cy - 34),
        ]
        gd.polygon(shield, fill=(20, 120, 160, 210), outline=(56, 245, 255, 255), width=8)
        d.polygon(shield, fill=(16, 68, 96, 240), outline=(255, 225, 95, 255), width=4)
        # Geodesic hex lines inside shield
        for i in range(6):
            ang = math.radians(i * 60 + 30)
            p_edge = (cx + math.cos(ang) * 44, cy + math.sin(ang) * 44)
            d.line([(cx, cy), p_edge], fill=(120, 248, 255, 210), width=2)
        # Protected Cue Ball inside Aegis Dome
        gd.ellipse([cx - 24, cy - 24, cx + 24, cy + 24], fill=(56, 245, 255, 220))
        d.ellipse([cx - 19, cy - 19, cx + 19, cy + 19], fill=(255, 255, 255, 255), outline=(255, 220, 90, 255), width=3)

    glow = glow.filter(ImageFilter.GaussianBlur(radius=4))
    return Image.alpha_composite(glow, img)


def main():
    W, H = 1860, 1180
    canvas = Image.new("RGBA", (W, H), (11, 15, 26, 255))
    cd = ImageDraw.Draw(canvas)

    f_title = get_font(30, True)
    f_sub = get_font(18, False)
    f_card_title = get_font(20, True)
    f_badge = get_font(14, True)
    f_desc = get_font(15, False)

    cd.text((40, 24), "ĐÁNH GIÁ & ĐỀ XUẤT NÂNG CẤP HÌNH ẢNH BIỂU TƯỢNG / THẺ BÀI TUYỆT KỸ (8 CHIÊU LỆCH NHIỀU NHẤT)", fill=(255, 230, 120), font=f_title)
    cd.text((40, 64), "So sánh trực tiếp Hình Cũ (Prototype 128px phẳng, lệch màu/số liệu) vs. Hình Đề Xuất Mới (HD 3D Neon-Glow đồng bộ 100% với hiệu ứng 3D mới trong bàn đấu)", fill=(185, 215, 245), font=f_sub)

    items = [
        (3, "#03. BẪY TRỌNG TRƯỜNG", "MỨC ĐỘ LỆCH: RẤT CAO",
         "• Cũ: 3 vạch cong màu tím nhạt như sóng Wi-Fi.\n• Mới: Hố Đen Không Gian + Xoáy Tinh Vân Hồng-Xanh\n  (#FF3CF8 / #1AEBFF) & Vành Cổ Ngữ Vàng-Cyan."),
        (4, "#04. CÚ ĐÁNH SIÊU THANH", "MỨC ĐỘ LỆCH: RẤT CAO (CẢ HÌNH & CHỮ)",
         "• Cũ: Chấm trắng đuôi cam phẳng; chữ ghi nhầm '+45%, đẩy bi'.\n• Mới: Pháo Điện Từ Siêu Thanh (Lục giác Sét-Lửa, 2 thanh\n  ray Vàng-Đỏ & Cyan, cổng >>>>>, tia lửa & sét cao thế)."),
        (6, "#06. PHANH TỪ TRƯỜNG", "MỨC ĐỘ LỆCH: RẤT CAO (SAI MÀU)",
         "• Cũ: Khung vuông màu vàng đơn điệu.\n• Mới: Khóa Phanh Bát Giác Kép Laser Đỏ Hồng Ngọc\n  (#FF2956) + 4 Ngàm Kẹp Bạc khóa chặt bi cái."),
        (7, "#07. MẮT THẦN TIÊN TRI", "MỨC ĐỘ LỆCH: RẤT CAO",
         "• Cũ: Chỉ có đường gấp khúc chữ Z xanh lá, thiếu hẳn 'Con Mắt'.\n• Mới: Biểu tượng Thiên Nhãn Hoàng Kim - Lục Bảo tỏa\n  hào quang cổ ngữ + tia laser phản xạ 5 băng."),
        (8, "#08. LỖ HÚT TỪ TÍNH", "MỨC ĐỘ LỆCH: RẤT CAO (SAI MÀU & SỐ LIỆU)",
         "• Cũ: Vòng màu hồng phấn với 6 que thẳng; chữ ghi '+8cm'.\n• Mới: Bão Sấm Điện Từ (Tím Indigo #4729EB + Xanh Điện\n  #1E90FF + 6 nhánh sét xoắn ốc hút bi vào tâm lỗ 22cm)."),
        (9, "#09. XUNG KÍCH NỔ KHUÔN", "MỨC ĐỘ LỆCH: CAO (CẢ HÌNH & SỐ LIỆU)",
         "• Cũ: 3 vòng tròn đồng tâm tĩnh giống bia bắn; chữ ghi '25cm'.\n• Mới: Vụ Nổ EMP Bát Giác Sao 8 Cánh Cam-Vàng & Sét\n  Cyan (bán kính 38cm) hất văng các bi xung quanh."),
        (10, "#10. MÀN SƯƠNG ẢO ẢNH", "MỨC ĐỘ LỆCH: CAO",
         "• Cũ: 3 thanh ngang tím trông giống nút Menu (≡).\n• Mới: Mây Sương Mù Ảo Ảnh Tím Huyền Bí cuốn ngang\n  tâm ngắm bị gạch chéo (khóa AimGuide + giảm 40% giờ)."),
        (12, "#12. KHIÊN MIỄN PHẠT", "MỨC ĐỘ LỆCH: CAO",
         "• Cũ: Hình ngũ giác màu nâu xỉn tối, thiếu sức sống.\n• Mới: Vòm Khiên Lục Giác 3D Băng Điện Cyan (#38F5FF)\n  & Hoàng Kim (#FFDC52) + Pháp Trận Sao 8 Cánh bảo vệ bi cái."),
    ]

    cols = 4
    card_w, card_h = 430, 500
    start_x, start_y = 36, 115
    gap_x, gap_y = 22, 26

    for idx, (sid, title, badge, desc) in enumerate(items):
        r = idx // cols
        c = idx % cols
        x0 = start_x + c * (card_w + gap_x)
        y0 = start_y + r * (card_h + gap_y)

        # Panel background
        cd.rounded_rectangle([x0, y0, x0 + card_w, y0 + card_h], radius=18,
                             fill=(18, 25, 42, 255), outline=(65, 95, 145, 255), width=2)

        # Title & severity badge
        cd.text((x0 + 18, y0 + 14), title, fill=(255, 242, 195), font=f_card_title)
        cd.rounded_rectangle([x0 + 18, y0 + 44, x0 + card_w - 18, y0 + 70], radius=8,
                             fill=(85, 24, 42, 255), outline=(255, 90, 120, 255), width=1)
        cd.text((x0 + 28, y0 + 48), badge, fill=(255, 185, 200), font=f_badge)

        # Old Icon Box (Left)
        old_box_x = x0 + 22
        old_box_y = y0 + 86
        cd.rounded_rectangle([old_box_x, old_box_y, old_box_x + 150, old_box_y + 195], radius=12,
                             fill=(12, 16, 26, 255), outline=(90, 95, 115, 255), width=1)
        cd.text((old_box_x + 28, old_box_y + 8), "HÌNH CŨ", fill=(180, 185, 205), font=f_badge)

        old_path = os.path.join(OLD_DIR, f"SkillIcon_{sid:02d}.png")
        if os.path.exists(old_path):
            old_img = Image.open(old_path).convert("RGBA").resize((124, 124), Image.NEAREST)
            canvas.paste(old_img, (old_box_x + 13, old_box_y + 42), old_img)

        # Vector Arrow
        ay = old_box_y + 105
        cd.line([(x0 + 178, ay), (x0 + 204, ay)], fill=(255, 215, 80), width=4)
        cd.polygon([(x0 + 208, ay), (x0 + 196, ay - 8), (x0 + 196, ay + 8)], fill=(255, 215, 80))

        # New Icon Box (Right)
        new_box_x = x0 + 214
        new_box_y = y0 + 86
        cd.rounded_rectangle([new_box_x, new_box_y, new_box_x + 196, new_box_y + 195], radius=12,
                             fill=(12, 22, 38, 255), outline=(60, 210, 255, 255), width=2)
        cd.text((new_box_x + 34, new_box_y + 8), "ĐỀ XUẤT MỚI", fill=(110, 240, 255), font=f_badge)

        new_icon = render_new_icon(sid, 220).resize((152, 152), Image.LANCZOS)
        canvas.paste(new_icon, (new_box_x + 22, new_box_y + 34), new_icon)

        # Description text
        cd.rounded_rectangle([x0 + 16, y0 + 296, x0 + card_w - 16, y0 + card_h - 16], radius=12,
                             fill=(13, 19, 32, 255), outline=(45, 65, 100, 255), width=1)
        y_line = y0 + 308
        for line in desc.split("\n"):
            cd.text((x0 + 26, y_line), line, fill=(215, 230, 248), font=f_desc)
            y_line += 24

    canvas.save(OUT_PATH)
    print("Saved preview to:", OUT_PATH)


if __name__ == "__main__":
    main()
