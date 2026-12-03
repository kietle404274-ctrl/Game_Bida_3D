# TÀI LIỆU KỸ THUẬT & HƯỚNG DẪN TOÀN TẬP DỰ ÁN GAME 3D
# **"CƠ THỦ ĐẠI CHIẾN — CUE CLASH 3D" (8-BALL BILLIARDS ARENA)**

- **Tên đề tài / Sản phẩm**: Game Bida 8 Bi 3D Trực Tuyến, Tuyệt Kỹ Siêu Năng Lực & Trí Tuệ Nhân Tạo — **Cơ Thủ Đại Chiến (Cue Clash 3D)**
- **Tác giả / MSSV / Đơn vị**: **Lê Vũ Kiệt** — MSSV `1150080100` — **Trường Đại học Tài nguyên và Môi trường TP. Hồ Chí Minh**
- **Phiên bản & Định danh phát hành**: `v1.0.0` (`com.CueClashStudio.CueClash3D` — ProductName `Cue Clash 3D` — Windows Desktop 64-bit / **IL2CPP Master + Incremental GC** / Đã phát hành chính thức trên `itch.io` / Nhãn độ tuổi `12+`)
- **Nền tảng phát triển**: Unity 2022.3.62f3 LTS (High Definition Render Pipeline — HDRP) — Biên dịch mã máy Native C++ (`GameAssembly.dll` — cấu hình **IL2CPP Master**)
- **Ngôn ngữ lập trình**: C# (.NET Standard 2.1)
- **Công nghệ mạng & Đàm thoại**: **Photon Unity Networking 2 (PUN 2)**, **Photon Voice 2 v2.65 (Opus 48 kHz / 64 kbps + WebRTC Audio DSP)** & **Photon Realtime Cloud** (Tách riêng 2 môi trường 20 CCU độc lập: Public itch.io & Demo Bảo Vệ Đồ Án)
- **Đường dẫn mã nguồn**: `D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\Code\Game_Bida_3D`
- **Đường dẫn tài liệu dự án**: `D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\TaiLieu`
- **Đường dẫn bản Build Public (itch.io)**: `D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\Game_Build\Cue_Clash_3D.exe` (`193.61 MB`)
- **Đường dẫn bản Build Bảo Vệ Đồ Án**: `D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\Game_Build_Baove_Demo\Cue_Clash_3D.exe` (`193.61 MB`)
- **Trang phát hành chính thức (`itch.io`)**: `https://kietle404274gmailcom.itch.io/cue-clash`
- **Video Trailer chính thức (`1080p 60fps`)**: `https://youtu.be/nlqTPiNkDMA`

---

## MỤC LỤC TỔNG QUAN
1. **PHẦN 1: TOÀN BỘ CHỨC NĂNG TRONG GAME**
2. **PHẦN 2: CÁC THÀNH PHẦN & CÁCH THỨC TẠO TỪNG CHỨC NĂNG (HƯỚNG DẪN TÁI HIỆN TỪNG BƯỚC)**
3. **PHẦN 3: CÁC CÔNG NGHỆ SỬ DỤNG TRONG GAME**
4. **PHẦN 4: KIẾN TRÚC PHẦN MỀM TRONG GAME**
5. **PHẦN 5: CÁC LUỒNG XỬ LÝ TRONG GAME (EXECUTION WORKFLOWS)**
6. **PHẦN 6: DANH MỤC TOÀN BỘ MÃ NGUỒN, KIỂM THỬ & CÂU HỎI BẢO VỆ ĐỒ ÁN TỐT NGHIỆP**

---

# PHẦN 1: TOÀN BỘ CHỨC NĂNG TRONG GAME

Game **Cơ Thủ Đại Chiến (Cue Clash 3D)** là một trò chơi mô phỏng bộ môn Bida Lỗ 8 Bi (WPA 8-Ball Pool) dưới góc nhìn 3D chân thực, kết hợp đầy đủ các chế độ đấu máy AI, tập luyện, đấu trực tuyến chuẩn quốc tế và đặc biệt là **Chế độ Đấu Tuyệt Kỹ Online (12 Siêu Năng Lực)**. Toàn bộ hệ thống chức năng của game được chia thành **13 phân hệ chức năng chính** dưới đây:

---

### 1.1. Phân hệ Khởi động (Boot Splash Screen) & Khởi tạo Hệ thống
- **Màn hình chào, Logo Thương Hiệu 3D & Nhãn Độ Tuổi `12+` (`BootSplashUI`, `BrandLogoUI`, `AgeRatingBadgeUI`, `LoadingScreen`)**:
  - Hiển thị biểu tượng **Logo 3D chân thực mẫu 2A** (`brand_logo_vi.png`: **CƠ THỦ – ĐẠI CHIẾN** cho tiếng Việt; `brand_logo_intl.png`: **CUE – CLASH 3D** cho 6 ngôn ngữ quốc tế, độ phân giải `1280×236` sắc nét không nén, bỏ thanh phụ phía dưới để tối giản hiện đại; `BrandLogoUI` tái sử dụng trực tiếp đối tượng `LogoArtwork` và `ClashCoreAura` sẵn có nhằm chống chồng chữ khi chuyển ngôn ngữ VI ↔ EN), kèm thanh tiến trình nạp dữ liệu (`LoadingBar`) mượt mà.
  - Hiển thị **Huy hiệu Phân loại Độ tuổi `12+`** (`AgeRatingBadgeUI` + `age_badge_12plus.png`) trên màn hình khởi động và Sảnh chính, đồng bộ với biểu tượng ứng dụng `AppIcon.png` (`1024×1024`, Kiểu A2 gắn nhãn `12+` ở góc dưới-phải).
  - Tự động chuẩn hóa thương hiệu qua `BrandingSanitizer` và `LocalizationManager` (loại bỏ hoàn toàn chữ `"WPA"` khỏi chuỗi giao diện người chơi trên cả 7 ngôn ngữ để đảm bảo an toàn nhãn hiệu khi phát hành quốc tế trên `itch.io`).
  - Màn hình chuyển cảnh bất đồng bộ giữa Sảnh và Trận đấu (`ShowForLobby`, `ShowForOfflineMatch`, `ShowForOnlineMatch`) đồng bộ tiến độ nạp Scene giữa cả 2 máy khi đấu Online.
- **Tự động nạp cấu hình Đồ họa, Hiển thị & Dịch vụ nền (`GameBootstrap` & `DisplayGraphicsSettings`)**:
  - Tự động áp dụng ngay từ lúc khởi chạy (`[RuntimeInitializeOnLoadMethod]`) các thiết lập đã lưu trong `PlayerPrefs`: **Chất lượng đồ họa HDRP (`Thấp / Trung bình / Cao`)**, **Chế độ hiển thị (`Toàn màn hình / Cửa sổ`)**, **Độ phân giải màn hình**, âm lượng BGM/SFX, màu bàn, phương thức chọn quyền phá bi và ngôn ngữ.
  - Khởi tạo các dịch vụ tồn tại xuyên suốt vòng đời ứng dụng (`DontDestroyOnLoad`): Quản lý âm thanh (`AudioManager`), Quản lý phiên đấu (`GameSession`), Quản lý đa ngôn ngữ (`LocalizationManager`) và Quản lý kết nối mạng (`NetworkManager`).

---

### 1.2. Phân hệ Sảnh Chính 3D (Interactive 3D Lobby), Cài đặt Đồ họa HDRP & Đa ngôn ngữ 7 Thứ Tiếng
- **Không gian nền 3D sống động (`LobbyCameraOrbit`)**:
  - Thay vì dùng ảnh nền 2D tĩnh, sảnh chính sử dụng chính căn phòng Bida 3D HDRP với góc máy quay quỹ đạo tròn mềm mại (`Orbit Camera`) kết hợp dao động hình sin theo phương đứng quanh bàn Bida.
- **Quản lý Hồ sơ Cơ thủ (`PlayerProfile`)**:
  - Cho phép người chơi đặt và lưu tên nhân vật (Nickname) tối đa 18 ký tự, chọn ảnh đại diện (Avatar) từ thư viện chân dung cơ thủ (`AvatarLibrary`).
- **Tùy biến Bàn thi đấu (`TableSelectorPopupUI` & `TableThemeApplier`)**:
  - Cho phép người chơi chọn **5 màu thảm nỉ bàn Bida VIP** có ảnh xem trước trực quan:
    1. **Xanh Dương (Tournament Blue)**
    2. **Tím Hoàng Gia (Royal Purple)**
    3. **Xanh Lá (Classic Green)**
    4. **Đỏ Rượu Vang (Burgundy Red)**
    5. **Xám Tro Hiện Đại (Slate Grey)**
  - Tự động áp dụng màu vải nỉ cho cả bàn 3D ở sảnh chờ và bàn thi đấu trong trận (đồng bộ màu bàn của Chủ phòng sang máy Khách khi đấu Online qua thuộc tính `PROP_TABLE_THEME`).
- **Tùy chỉnh Chất lượng Đồ họa HDRP, Chế độ Hiển thị & Độ phân giải Động (`DisplayGraphicsSettings` & `OptionCarouselUI`)**:
  - Đồng bộ tức thời trên cả **Bảng Cài đặt ở Sảnh chính (`LobbyUIController`)** và **Bảng Cài đặt Tạm dừng trong trận (`SettingsUI`)**:
    - **Chất lượng Đồ họa (`Thấp / Trung bình / Cao`)**: Chuyển đổi trực tiếp giữa 3 cấu hình kết xuất HDRP (`Performant` / `Balanced` / `High Fidelity`), giúp tăng mạnh tốc độ khung hình (FPS) cho các dòng laptop sinh viên sử dụng card đồ họa tích hợp (Onboard / iGPU).
    - **Chế độ Hiển thị**: Chuyển đổi linh hoạt giữa **Toàn màn hình (`FullScreenWindow`)** và **Cửa sổ (`Windowed` — hỗ trợ kéo giãn kích thước tự do)**.
    - **Độ phân giải Màn hình**: Tự động quét danh sách độ phân giải phần cứng của màn hình người chơi (`Screen.resolutions`, tối thiểu `1024×576`, lọc trùng lặp tần số quét) để áp dụng ngay lập tức.
- **Trình phát Nhạc nền Đa bài hát, Thông tin Bản quyền & Ủng Hộ Tác Giả (`MusicTrackCarouselUI`, `CreditsModal`, `SupportDonateUI`)**:
  - Cho phép chuyển đổi qua lại giữa **5 bản nhạc nền BGM đầy đủ lặp liền mạch (Seamless Loop)** (`Nhac_nen.mp3` → `Nhac_nen_5.mp3`, dịch tên đầy đủ 7 ngôn ngữ) hoặc tắt/bật nhạc ngay trong Cài đặt.
  - Tích hợp nút **Bản quyền (`CREDITS`)** ngay trong bảng Cài đặt, mở hộp thoại vinh danh thông tin Đồ án, Công nghệ Engine/Mạng, Tài nguyên 3D thương mại (Unity Asset Store EULA) và Âm nhạc/SFX bản quyền hợp lệ (Pixabay Content License).
  - Tích hợp nút **Ủng Hộ Tác Giả (`DONATE` / `ỦNG HỘ TÁC GIẢ`)** hình bình hành nghiêng nổi bật tại góc dưới-phải Sảnh chính (`SupportDonateUI`), dịch đầy đủ **7 ngôn ngữ**. Khi bấm mở hộp thoại hình bình hành đồng bộ phong cách Esports hiển thị thông tin tác giả (**Lê Vũ Kiệt**), **Mã VietQR Vietcombank** thực (`qr_vcb_donate.png`, STK `1032886439` — CN Thủ Thiêm) và thông tin **PayPal quốc tế** (`kietle404274@gmail.com`) kèm nút **Sao chép Email 1 chạm** & **Mở trang PayPal**.
- **Hỗ trợ Đa ngôn ngữ Tức thì 7 Thứ Tiếng — Mặc định Tiếng Anh Quốc Tế (`LocalizationManager` & `SkillLocalization`)**:
  - Khởi chạy lần đầu mặc định **Tiếng Anh (`GameLanguage.English`)** chuẩn phát hành toàn cầu trên `itch.io`, đồng thời cho phép chuyển đổi tức thì giữa **7 ngôn ngữ** (`395` khóa dịch không trùng lặp) cho toàn bộ giao diện Sảnh, Luật chơi, Cài đặt, Bản quyền, Ủng hộ tác giả, Giấy chứng nhận tác quyền, Cảnh báo mạng, Thư viện Tuyệt Kỹ, Bảng thống kê, Bảng chọn tâm bi (`CueBallSpinWidgetUI` — `ĐIỂM CƠ [J]` / `CUE SPIN [J]`) và HUD trong trận mà không cần khởi động lại game:
    1. **Tiếng Anh (`EN - English` — Mặc định)**
    2. **Tiếng Việt (`VI - Tiếng Việt`)**
    3. **Tiếng Pháp (`FR - Français`)**
    4. **Tiếng Tây Ban Nha (`ES - Español`)**
    5. **Tiếng Nhật (`JA - 日本語`)**
    6. **Tiếng Hàn (`KO - 한국어`)**
    7. **Tiếng Trung (`ZH - 中文`)**
  - Tích hợp hệ thống **Tự động nạp phông chữ dự phòng CJK (`EnsureCjkFallbackFonts`)** từ hệ điều hành (`Yu Gothic`, `Malgun Gothic`, `Microsoft YaHei`) gắn vào `TMP_FontAsset.fallbackFontAssetTable` để hiển thị hoàn hảo chữ Nhật, Hàn, Trung không bị lỗi ô vuông.

---

### 1.3. Các Chế độ Chơi Chính (`GameMode` & `SkillMode`)
1. **Đấu với Máy — PvE vs AI (`GameMode.OfflineVsAI`)**:
   - Hoạt động hoàn toàn ngoại tuyến (không yêu cầu Internet), người chơi đối đầu với AI thông minh ở 3 cấp độ khó có thẻ bài minh họa riêng (`DifficultyCardUI`), tùy chọn số ván thắng (`Race to 1 / 3 / 5`) và thời gian suy nghĩ mỗi lượt (`15s / 30s / 60s / Không giới hạn`):
     - **Dễ (Easy)**: AI có sai số góc ngắm `±2.5°`, sai số lực `±18%`, chỉ tính toán ăn bi đơn giản.
     - **Trung Bình (Normal)**: AI có sai số góc `±0.9°`, sai số lực `±8%`, biết tính đường chạy bi cái sang bi tiếp theo và biết đánh bi an toàn (Safety).
     - **Khó (Hard / Master)**: AI có độ chính xác cao (`±0.18°`), sử dụng đầy đủ kỹ thuật áp-phê điều bi (`PositionPlayPredictor`), đánh giấu cái (`SafetyShotGenerator`) và đánh bật băng (`KickShotPlanner`) khi bị che đường ngắm.
2. **Đấu Trực Tuyến Chuẩn Quốc Tế — PvP Online 1v1 (`GameMode.OnlinePvP` - Standard)**:
   - Kết nối tới máy chủ đám mây **Photon Cloud** với chỉ báo trạng thái mạng thời gian thực (`NetworkStatusIndicatorUI`).
   - Hỗ trợ tìm trận nhanh (Quick Match), tạo phòng riêng với mã `POOL-XXXX`, hoặc nhập mã phòng để vào thẳng bàn của bạn bè (`OnlineRoomUI`).
   - Cho phép Chủ phòng tùy chỉnh: Số ván thắng (`Race Target`), Thời gian lượt (`Shot Timer`), Màu bàn (`Table Theme`), Bật/tắt Intro xếp khuôn (`Rack Intro`), và Phương thức chọn người phá bi đầu tiên (**Vòng quay ngẫu nhiên** hoặc **Đua bi vào băng — Lag Shot**).
3. **Đấu Tuyệt Kỹ Online — PvP Skill Mode 1v1 (`GameMode.OnlinePvP` + `IsSkillModeMatch = true`)**:
   - Chế độ đấu trường siêu năng lực trực tuyến với mã phòng riêng `SKILL-XXXX` (ngăn chặn ghép nhầm giữa phòng thường và phòng Tuyệt Kỹ).
   - Đầu trận đấu, mỗi cơ thủ được rút ngẫu nhiên tất định **3 thẻ bài Tuyệt Kỹ** từ bộ 12 Tuyệt Kỹ để chọn 1 Tuyệt Kỹ đồng hành suốt trận (`SkillDraftUI`).
4. **Tập Luyện Tự Do — Free Practice (`GameMode.LocalPractice`)**:
   - Chế độ ngoại tuyến không giới hạn thời gian lượt, cho phép tự do luyện tập các thế bi khó, kỹ thuật trô/cu-lê/nhảy bi/massé.

---

### 1.4. Hệ thống 12 Tuyệt Kỹ Siêu Năng Lực (`Game.Billiards.Skills`)
Hệ thống Tuyệt Kỹ là điểm nhấn sáng tạo đột phá của dự án, bao gồm **Thư Viện Tuyệt Kỹ (`SkillLibraryUI`)** ngay tại Sảnh chờ, **Rút Bài Đầu Trận (`SkillDraftUI`)**, **Thẻ Kỹ Năng & HUD (`SkillHudUI`)** trong trận và **Bộ Điều Phối Tuyệt Kỹ (`SkillMatchController`)** đồng bộ qua mạng Photon (`EventCode 123..129`):

| Mã | Tên Tuyệt Kỹ | Nhóm & Thời điểm | Hồi chiêu | Cơ chế Hoạt động & Hiệu ứng Kỹ thuật Chi tiết |
| :---: | :--- | :---: | :---: | :--- |
| **#01** | **Tường Băng Hàn Băng**<br>(`IceWall`) | Bẫy mặt bàn<br>(Trong lượt / Cuối lượt) | 3 lượt<br>*(Tồn tại 2 lượt)* | Đặt một khối tinh thể băng gồ ghề dài `28cm` lên mặt bàn (xoay góc bằng phím `Q`/`E`, giới hạn 15 giây đặt bẫy). Mặt bên của tường băng hoạt động như một đoạn thành băng phẳng vật lý thực thụ, phản xạ mọi viên bi lao vào kèm âm thanh băng vỡ. |
| **#02** | **Phong Ấn Lỗ Đấu**<br>(`PocketSeal`) | Bẫy lỗ bida<br>(Cuối lượt) | 3 lượt<br>*(Tồn tại 1 lượt)* | Chọn khóa 1 trong 6 lỗ bida bằng pháp trận ấn chú cổ ngữ nổi phía trên thành băng trong lượt kế tiếp của đối thủ. Mọi viên bi lăn tới miệng lỗ đang bị phong ấn sẽ bị trường lực đẩy bật ngược trở lại mặt bàn. |
| **#03** | **Bẫy Trọng Trường**<br>(`GravityWell`) | Bẫy mặt bàn<br>(Cuối lượt) | 3 lượt<br>*(Tồn tại 2 lượt)* | Đặt vòng xoáy hố đen lượng tử bán kính `22cm` trên mặt bàn. Khi bất kỳ viên bi nào của đối thủ lăn qua vùng xoáy, lực hút hướng tâm và lực xoáy tiếp tuyến sẽ bẻ cong quỹ đạo viên bi. |
| **#04** | **Cú Đánh Siêu Thanh**<br>(`Overdrive`) | Cường hóa lượt đánh<br>(Trước khi bắn) | 2 lượt | Cường hóa cú đánh hiện tại: tăng `+65%` tốc độ bi cái, giảm `-70%` ma sát lăn trên mặt nỉ và truyền `+45%` xung lực xuyên phá sang viên bi mục tiêu đầu tiên, đi kèm **thước ngắm tia năng lượng plasma kép cam–vàng**, chuỗi mũi tên dẫn hướng động và vòng sóng âm bùng nổ. |
| **#05** | **Bi Cái Bóng Ma**<br>(`PhantomCue`) | Cường hóa lượt đánh<br>(Trước khi bắn) | 4 lượt | Bi cái chuyển sang trạng thái bán trong suốt phát sáng xanh lam kèm làn khói ma mị và âm thanh kích hoạt đặc trưng, tạm thời tắt va chạm vật lý với toàn bộ bi của đối thủ và bi số 8 (`Physics.IgnoreCollision`), giúp bi cái đi xuyên qua bi chắn để chạm thẳng vào bi mục tiêu của mình. |
| **#06** | **Phanh Từ Trường**<br>(`MagneticAnchor`) | Điều khiển bi cái<br>(Trước & Trong khi lăn) | 2 lượt | • **Bước 1**: Bấm phím **`F`** (hoặc click thẻ bài) khi đang ngắm để nạp từ trường.<br>• **Bước 2**: Sau khi đánh, bi cái **không** tự dừng khi chạm bi đầu tiên mà tiếp tục lăn tự do; người chơi **bấm phím `F` lần 2 bất kỳ lúc nào khi bi cái đang lăn** để kích hoạt xung phanh từ trường khóa cứng bi cái đứng yên ngay lập tức tại vị trí mong muốn (đồng bộ vị trí dừng chính xác tuyệt đối sang máy đối thủ qua `EVENT_SKILL_MANUAL_STOP = 126`). |
| **#07** | **Mắt Thần Tiên Tri**<br>(`OracleSight`) | Nhãn thuật & Camera<br>(Trước khi bắn) | 2 lượt | • **Mô phỏng Vật lý Tất định Chống Xuyên Thấu (`SimulateOracleShot`)**: Chạy mô phỏng bước `dt = 0.01s` kết hợp **chia bước con động chống xuyên thấu (`2..6` substeps, mỗi bước `≤ 0.45R`)**, giải phương trình bậc 2 tìm thời điểm va chạm liên tục (**Continuous TOI**) cho cả va chạm bi–bi lẫn bi–băng, đồng bộ cả lực hút **Bẫy Trọng Trường (`GravityWell`)**, hệ số ma sát lăn kỹ năng (`SkillRollingFrictionScale`) và ma sát trượt sát thành băng — hiển thị đường ngắm bật tối đa **5 băng**, quả cầu Ghost Ball và đường chạy thực tế của bi mục tiêu tới lỗ.<br>• **Pháp Trận Khóa Lỗ 3D — 3 Trạng Thái Tách Biệt Rõ Ràng (Nổi trên mặt băng `+6.4cm`)**: Kiểm chứng độ chắc chắn bằng phép thử nhiễu `±0.25°`, `±3%` lực và vùng bắt lỗ `92%`, hiển thị 3 màu riêng biệt không pha trộn: **Xanh Ngọc – Hoàng Kim** (chắc chắn 100% vào lỗ), **Cam Hổ Phách thuần** (mỏng mép — có nguy cơ chạm hàm bật ra), và **Đỏ Tươi Nhấp Nháy (`#FF0F0A`)** cảnh báo **Chết Bi Cái / Scratch** (hiển thị **đồng thời** tại lỗ bi cái kể cả khi bi mục tiêu cũng vào lỗ).<br>• **Biểu tượng Thần Nhãn (`OracleEyeEmblem`) & Thẻ HUD Sạch Lớp Cooldown**: Hiển thị con mắt thần phát sáng phía trên thẻ kỹ năng bên phải HUD (mống mắt đảo theo hướng ngắm và chớp tự nhiên); lớp đếm lượt hồi chiêu luôn đặt cao hơn lớp phủ dịch thẻ bài để không bao giờ bị che số lượt hồi chiêu.<br>• **Góc nhìn Thiên Nhãn (`[Ctrl]`)**: Nhấn phím **`Ctrl`** để bật/tắt góc nhìn thẳng đứng từ trần xuống toàn mặt bàn (bàn nằm ngang màn hình) với **Tâm Ngắm Ảo (`OracleReticle`)** di chuyển theo chuột ẩn, giúp căn các đường a-băng nhiều băng cực kỳ chuẩn xác. |
| **#08** | **Lỗ Hút Từ Tính**<br>(`MagneticPocket`) | Cường hóa 6 lỗ<br>(Trước khi bắn) | 3 lượt | • Kích hoạt **Bão Sấm Điện Từ (Electric Storm)** đồng thời trên cả **6 lỗ bida** trong suốt lượt đánh.<br>• **Vùng Quạt Từ Trường Động (`24cm`) dưới mặt nỉ**: Bao gồm vành biên kép kết hợp **hồ quang điện bò dọc vành `23.2cm`**, **4 tia sét xuyên tâm phóng liên tục trên mặt nỉ**, **tia quét Radar xoay tròn**, **3 đường sức từ xoắn ốc**, **6 vòng sóng hút gia tốc** và **2 làn mũi tên `>>>`** chỉ hướng hút về họng lỗ.<br>• **Vòng Nhẫn Năng Lượng Nổi (`+6.4cm`) & Sét 3D**: Vòng nhẫn tím–lam nổi trên mặt băng có 3 tia hồ quang bò quanh nhẫn và **2 kênh tia sét 3D đánh từ trên không xuống miệng lỗ**.<br>• **Tia Sét Bắt Giữ & Lồng Điện Ôm Bi**: Khi bi mục tiêu lăn vào vùng `24cm`, lỗ phóng **chùm 6 nhánh tia sét động** khóa vào bi và bao bọc bi bằng **lồng điện 4 vòng xoay 3D** kéo thẳng bi vào rọ (tuyệt đối **không hút bi cái**). |
| **#09** | **Xung Kích Nổ Khuôn**<br>(`ShockwaveNova`) | Phá thế bi<br>(Trước khi bắn) | 3 lượt | Hiển thị **vòm cầu năng lượng bán nguyệt 3D** dự báo bán kính nổ `38cm` ngay tại tâm chạm Ghost Ball khi đang ngắm; ngay khoảnh khắc bi cái chạm viên bi đầu tiên, một vụ nổ vòm cầu xung kích đa tầng bùng phát đẩy văng các viên bi xung quanh để phá vỡ các cụm bi dính nhau. |
| **#10** | **Màn Sương Ảo Ảnh**<br>(`MirageFog`) | Chế áp đối thủ<br>(Cuối lượt) | 3 lượt<br>*(Tồn tại 1 lượt)* | Bao phủ toàn bộ mặt bàn bida bằng lớp sương mù tím huyền ảo trong lượt kế tiếp của đối thủ, làm **tắt hoàn toàn thước ngắm Ghost Ball** của đối thủ và **giảm 40% thời gian suy nghĩ** của lượt đó. |
| **#11** | **Hoán Vị Không Gian**<br>(`QuantumSwap`) | Thao túng vị trí<br>(Trước khi bắn) | 4 lượt | Cho phép click chọn 1 viên bi thuộc nhóm của mình và 1 viên bi thuộc nhóm của đối thủ trên mặt bàn để **hoán đổi tọa độ của chúng tức thì** kèm hiệu ứng cổng dịch chuyển lượng tử (không áp dụng cho bi cái và bi số 8). |
| **#12** | **Khiên Miễn Phạt**<br>(`AegisShield`) | Phòng thủ bảo hộ<br>(Trước khi bắn) | 3 lượt | Bao bọc bi cái bằng **vòm khiên lục giác hoàng kim công nghệ cao**. Nếu cú đánh bị phạm quy (như chết bi cái, chạm sai bi mục tiêu, không chạm băng), Khiên Miễn Phạt kích hoạt cột sáng **hóa giải lỗi phạt**, hồi sinh bi cái về lại vị trí trước cú đánh an toàn và đối thủ chỉ được đánh tiếp tại chỗ chứ **không** nhận quyền đặt bi tự do (`Ball-In-Hand`). |

---

### 1.5. Nghi thức Đầu trận: Xếp Khuôn Bi, Vòng Quay Phá Bi & Đua Bi Giành Quyền Đề-pa
- **Hoạt ảnh Xếp Khuôn Tam Giác (`RackIntroSequence`)**:
  - Đầu trận đấu (hoặc mỗi ván mới), khuôn tam giác gỗ đặt 15 quả bi mục tiêu từ từ được nhấc lên mượt mà kèm âm thanh đặt khuôn, trong khi bi số 1 nằm ở đỉnh khuôn trên điểm Foot Spot và bi số 8 bắt buộc nằm ở chính giữa khuôn (có thể bật/tắt nhanh trong Cài đặt).
- **Hai phương thức chọn cơ thủ Đề-pa đầu trận (`FirstBreakMethod`)**:
  1. **Vòng Quay Phá Bi Ngẫu Nhiên (`BreakTossWheelUI`)**:
     - Hiển thị vòng quay 2 nửa màu đại diện cho 2 cơ thủ với kim chỉ và hiệu ứng giảm tốc mượt mà (đồng bộ cùng một hạt giống `PROP_SPIN_SEED` giữa 2 máy Online để vòng quay dừng ở đúng một người thắng duy nhất).
  2. **Đua Bi Giành Quyền Đề-pa Chuẩn WPA (`LagForBreakController`)**:
     - Hai cơ thủ đặt bi dọc đường bếp (Head String), cùng ngắm và chốt lực đánh (`EVENT_LAG_SHOT_LOCK`) để 2 bi xuất phát đồng thời lao tới chạm băng cuối bàn (Foot Cushion) rồi dội ngược về gần băng đầu bàn (Head Cushion).
     - Tự động kiểm tra các lỗi phạm quy khi đua bi và hiển thị **nhãn đo khoảng cách thời gian thực (`cm`)** lơ lửng phía trên từng viên bi (`BuildFloatingDistancePill`), trao quyền đề-pa cho người có bi dừng gần băng đầu bàn hơn.

---

### 1.6. Điều khiển Cơ 3D, Ngắm Bắn Ghost Ball, Thanh Lực, Áp-phê & Nâng Cơ
- **Xoay góc ngắm 360° chuẩn xác & Chế độ Ngắm Gần (`PlayerInputController` & `CameraDirector`)**:
  - Giữ chuột trái kéo ngang trên bàn hoặc nhấn phím `A`/`D` (Mũi tên Trái/Phải) để xoay cơ.
  - Giữ phím **`Shift`** khi xoay để bật chế độ **Ngắm Vi Chỉnh (Fine Aim)** giảm tốc độ xoay giúp căn các đường cắt mỏng ở khoảng cách xa.
  - Nhấn phím **`V`** để chuyển đổi nhanh giữa **Góc ngắm tiêu chuẩn (`1.15m`)** và **Góc ngắm cận cảnh (`0.55m`)**.
- **Đường Ngắm Tia Laser & Bóng Ma Ghost Ball (`AimGuide`)**:
  - Tự động quét hình cầu (`SphereCast`) dọc hướng ngắm để hiển thị đường đi của bi cái tới điểm chạm, quả cầu **Ghost Ball**, véc-tơ tách hướng của bi mục tiêu và véc-tơ lệch hướng tiếp tuyến của bi cái sau va chạm.
  - Đổi màu cảnh báo trực quan (Trắng/Xanh hợp lệ, hoặc **Đỏ cảnh báo** kèm biểu tượng cấm khi ngắm vào bi của đối thủ hoặc bi 8 khi chưa dọn hết nhóm bi).
- **Thanh Lực Kéo Cơ (`PowerBarUI` & `CueController`)**:
  - Kéo thanh trượt lực bên trái màn hình hoặc giữ phím `Space` để kéo lùi cây cơ 3D ra sau theo tỷ lệ lực `0% → 100%`, thả ra để cây cơ lao tới truyền xung lực vào bi cái.
- **Chỉnh Tâm Đánh Áp-phê 2D (`CueBallContactSelector` & `CueBallSpinWidgetUI`)**:
  - Bấm vào biểu tượng bi cái góc dưới phải (hoặc phím tắt **`[J]`**, bản địa hóa đầy đủ **7 ngôn ngữ** gồm `ĐIỂM CƠ [J]` / `CUE SPIN [J]`, tiêu đề popup & gợi ý thao tác) để mở bảng chọn điểm chạm đầu cơ trên mặt bi cái trong vòng tròn bán kính an toàn (`maxOffset = 0.8f`): **Topspin (Cu-lê)**, **Backspin (Trô)**, **Left/Right English (Áp-phê trái/phải)**.
- **Chỉnh Góc Nâng Cơ 3D (`CueElevationSelector` & `CueElevationUI`)**:
  - Cho phép nâng đuôi cơ từ **`0°` đến `75°`** để thực hiện **Cú Nhảy Bi (Jump Shot)** vượt qua bi chắn hoặc **Cú Đánh Cong (Massé Shot)** uốn cong quỹ đạo bi cái trên mặt bàn.

---

### 1.7. Hệ thống Vật lý Bida 3D Chuyên sâu (`100Hz`) & Thời Điểm Va Chạm Liên Tục (Continuous TOI)
- **Mô phỏng ma sát kép (Trượt → Lăn)**:
  - Khi bi mới bị đánh, vận tốc tiếp xúc tại đáy bi khác 0 nên bi chịu **ma sát trượt (`μ_s = 0.20`)** làm thay đổi đồng thời vận tốc tịnh tiến và vận tốc góc cho đến khi đạt trạng thái lăn không trượt, sau đó chuyển sang **ma sát lăn (`μ_r = 0.015`)**.
- **Va chạm Băng Đa Giác 18 Đoạn & Xung Lượng 3D Có Ma Sát (`TableWrapper` & `BallController`)**:
  - Bàn Bida được trích xuất biên dạng thành **6 đường gấp khúc đa giác 2D** (gồm mũi băng vát góc và thành băng phẳng).
  - Khi bi chạm băng, hệ thống giải **Phương trình bậc 2 Thời điểm va chạm liên tục (Continuous Time-Of-Impact — `TryComputeCushionToiPosition`)** để đưa tâm bi về đúng vị trí cách mặt băng `1` bán kính tại thời điểm chạm `tHit ∈ [0, dt]`, áp dụng xung lượng 3D có ma sát Coulomb tại mũi băng (`ComputeCushionBounceImpulseStatic`), rồi cho bi lăn tiếp phần thời gian còn lại `dt - tHit`. Cơ chế này giúp đường bật băng (a-băng) không bị sai số phụ thuộc khung hình và khớp 100% với thước ngắm của **Mắt Thần Tiên Tri**.
  - **Chống lỗi bi lăn sát băng không dừng (`HandleCushionCollisionResponse` & `ApplyRailSlidingDragIfTouching`)**: Tách biệt hoàn toàn phản hồi giữa `OnCollisionEnter` và `OnCollisionStay` (không ghi đè lại `rb.velocity = prevVelocity` khi vận tốc pháp tuyến `vn < 0.02f` lúc bi trượt dọc mép băng), bổ sung khôi phục vận tốc sau va chạm cạnh ảo (`RestoreVelocityAfterGhostEdgeHit`) và lực cản ma sát trượt sát thành băng để bi lăn nhẹ men theo băng giảm tốc rồi dừng tự nhiên giống thực tế 100%.
- **Hiệu ứng Vật lý Lỗ Bida (`PocketDetector`)**:
  - Tự động phát hiện khi tâm bi vượt qua mép lỗ, tạo lực hút trọng trường kéo bi rơi nghiêng vào lòng rọ thay vì biến mất đột ngột.

---

### 1.8. Bộ Luật Bida 8 Bi Quốc Tế WPA (`Wpa8BallRuleEngine`), Gọi Lỗ Bi 8 & Xử Lý Treo Máy (AFK)
- **Thực thi đầy đủ các quy tắc WPA 8-Ball**:
  - **Luật Cú Đề-pa (Break Shot)**: Phải có ít nhất 1 bi mục tiêu rơi xuống lỗ hoặc ít nhất **4 bi mục tiêu chạm băng**, nếu không sẽ tính là cú phá bi phạm quy (`foul_illegal_break`). Nếu ăn bi số 8 ngay trong cú đề-pa thì không bị xử thua mà bi số 8 được **đặt lại lên điểm Foot Spot** (`respotEightBall`).
  - **Luật Bàn Mở (Open Table)**: Sau cú đề-pa, bàn ở trạng thái Mở cho đến khi một cơ thủ đánh rơi hợp lệ một viên bi Trơn (`1–7`) hoặc Khoang (`9–15`) trong lượt đánh thường để xác lập nhóm bi.
  - **Luật Đánh Hợp Lệ & Các Lỗi Phạm Quy (Fouls)**:
    - Lỗi không chạm bi nào (`NoBallContact` — `"BI CÁI KHÔNG CHẠM BI NÀO"`).
    - Lỗi đánh sai bi mục tiêu (`WrongBallFirst` — **`"ĐÁNH SAI BI MỤC TIÊU"`**, thống kê trong bảng chỉ số là **`"Chạm sai bi mục tiêu"`**).
    - Lỗi không chạm băng sau va chạm (`NoRailAfterContact` — `"KHÔNG CÓ BI CHẠM BĂNG"`).
    - Lỗi chết bi cái (`Scratch` — `"CHẾT BI CÁI (RƠI LỖ)"`).
    - Lỗi bi văng khỏi bàn (`CueBallOffTable` / `ObjectBallOffTable`).
    - Lỗi hết thời gian suy nghĩ (`ShotClockExpired` — `"HẾT THỜI GIAN SUY NGHĨ"`).
  - **Luật Gọi Lỗ Bi Số 8 (`CallShotUI` & `EightBallPocketPredictor`)**:
    - Khi cơ thủ đã ăn hết 7 bi nhóm của mình và đến lượt đánh bi số 8, hệ thống tự động dự đoán lỗ mục tiêu theo hướng ngắm (`EightBallPocketPredictor`) hoặc cho phép click chọn trực tiếp vào 1 trong 6 lỗ trên bàn (`CallShotUI`).
    - Ăn bi 8 đúng lỗ đã gọi và không phạm lỗi → **Thắng ván đấu**; Ăn bi 8 khi chưa dọn hết nhóm bi, ăn bi 8 sai lỗ gọi, hoặc vừa ăn bi 8 vừa phạm lỗi → **Thua ván đấu ngay lập tức**.
- **Đồng hồ Lượt Chạy Tức Thì Khi Đặt Bi & Cơ Chế Chống Treo Máy (3-Strike AFK Forfeit)**:
  - Bộ đếm giờ mỗi lượt (`TurnManager` & `TurnTimerUI`) bắt đầu đếm ngược **ngay từ giây đầu tiên của pha Đặt Bi Cái (`BallInHand`)** trong mọi trường hợp (kể cả lúc đặt bi cái trong vùng Bếp để phá bi đầu ván, không chờ người chơi xác nhận đặt bi mới tính giờ).
  - Nếu một cơ thủ để hết thời gian suy nghĩ **3 lượt liên tiếp (`ConsecutiveTimeouts >= 3`)**, hệ thống tự động xử thua trận đấu vì treo máy (AFK) đồng bộ trên cả hai chế độ **Đấu Online Chuẩn Quốc Tế** và **Đấu Tuyệt Kỹ Online**.

---

### 1.9. Hệ thống Đặt Bi Cái Trong Tay (`BallInHandController`)
- Khi đối phương phạm lỗi (và không có Khiên Miễn Phạt bảo vệ), cơ thủ hiện tại nhận quyền **Đặt Bi Trong Tay (Ball In Hand)**:
  - **Trong vùng Bếp (Behind Head String)**: Áp dụng khi lỗi xảy ra ở cú đề-pa (hoặc đầu ván đấu).
  - **Toàn mặt bàn (Full Table)**: Áp dụng cho các lỗi trong lượt đấu thông thường.
- Hỗ trợ kéo thả bi cái bằng chuột trực tiếp trên mặt bàn 3D (đồng bộ vị trí xem trước thời gian thực qua `EVENT_BALL_IN_HAND_PREVIEW = 113`), tự động kiểm tra khoảng cách tối thiểu tới các bi khác (`> 2 × BallRadius`), đổi màu vòng tròn chỉ báo và tự động đặt bi tại vị trí hợp lệ nếu hết giờ suy nghĩ.

---

### 1.10. Hệ thống Giao tiếp Trực tuyến (Text Chat, Emoji Động & Voice Chat)
- **Chat Văn bản & Biểu tượng cảm xúc động (`OnlineChatUI` & `OnlineEmojiController`)**:
  - Khung chat thu gọn/mở rộng trong trận đấu trực tuyến với thông báo tin nhắn chưa đọc (`EVENT_CHAT_MESSAGE = 116`), hỗ trợ gõ tiếng Việt và bảng phóng **Emoji hoạt ảnh động** (`EVENT_EMOJI_REACTION = 122`) bay lên từ khung Avatar của người chơi.
- **Đàm thoại Giọng nói Thời gian thực Chuẩn Discord bằng Photon Voice 2 (`OnlineVoiceChatManager` & `VoiceUIWidgets`)**:
  - Vận hành trên bộ SDK **Photon Voice 2 (v2.65)** tách luồng âm thanh độc lập với phòng đấu PUN thông qua `PunVoiceClient` (tự động vào phòng `{RoomName}_voice_` cùng khu vực `asia` khi đấu Online và tự động `Disconnect()` giải phóng slot CCU Voice khi rời phòng về Sảnh hoặc đấu AI).
  - **Thu âm Native & Mã hóa Opus Fullband (`Recorder`)**: Thu âm trực tiếp qua thư viện Windows WASAPI (`AudioIn.dll` — `MicType.Photon` có tự động dự phòng `MicType.Unity`), nén bằng **Opus v1.6.1 ở chuẩn `48 kHz / 64 kbps / khung 20 ms`** (`opus_egpv.dll`) cho độ trong trẻo ngang Discord với độ trễ cực thấp; giữ kết nối ổn định cả khi chạy nền (`StopRecordingWhenPaused = false`) và tự phục hồi khi cắm/rút tai nghe (`AudioChangesHandler`).
  - **Bộ xử lý WebRTC Audio DSP (`webrtc-audio.dll`)**: Tích hợp sẵn **AEC3** (khử vọng âm loa & nhạc nền, tự gắn lại `AudioOutCapture` lên `AudioListener` mỗi khi chuyển scene `Lobby ↔ Gameplay`), **HighPass**, **NoiseSuppression mức High** (lọc tiếng quạt gió, phím, chuột), **AGC + Limiter (`-3 dBFS`)** tự cân bằng âm lượng chống vỡ tiếng và **VAD (`Moderate`)**.
  - **Điều khiển trực quan & Auto-Ducking**: Giữ trọn phím tắt `[M]` (Mic) / `[N]` (Loa), thanh trượt âm lượng Mic (`MicAmplifier`) và Loa (`Speaker` 2D với jitter buffer `120 ms`), đo biên độ sóng âm an toàn đa luồng (`volatile`) cho đèn nháy icon Mic của cả hai cơ thủ, đồng bộ trạng thái Bật/Tắt (`EVENT_VOICE_STATE = 118`) và tự động hạ nhẹ nhạc nền BGM/SFX khi đàm thoại.

---

### 1.11. Hệ thống Camera 9 Trạng Thái, HUD Esports, Bảng Thống Kê Chuyên Sâu & Bảng Điểm TV 3D
- **9 Trạng Thái Camera Thông Minh (`CameraDirector.CameraState`)**:
  1. `Aim`: Góc ngắm chuẩn sau lưng cơ (hỗ trợ phím `V` chuyển đổi Xa `1.15m` / Gần `0.55m`).
  2. `ShotFollow`: Góc máy lùi nhẹ bám theo hướng đánh ngay sau khi thả cơ.
  3. `ShotWide`: Góc máy truyền hình toàn cảnh khi các bi đang lăn.
  4. `OpponentView`: Góc máy cố định từ đầu bàn quan sát toàn cảnh khi đến lượt đối thủ hoặc AI.
  5. `BallInHand` / `TopDown`: Góc nhìn từ trên cao hỗ trợ đặt bi cái.
  6. `PocketCloseup`: Góc máy điện ảnh đặt bên trong họng lỗ khi cơ thủ thực hiện cú đánh quyết định vào bi số 8.
  7. `OracleOverhead`: **Góc nhìn Thiên Nhãn (`[Ctrl]`)** dành riêng cho tuyệt kỹ **Mắt Thần Tiên Tri**, nhìn thẳng đứng từ trần xuống với bàn nằm ngang màn hình và tâm ngắm ảo `OracleReticle`.
  8. `Cinematic`: Góc máy quay chậm giới thiệu bàn đấu.
- **Huy hiệu Trạng thái Mạng Ping & FPS Thời gian thực (`NetworkStatusIndicatorUI`)**:
  - Gắn trực tiếp vào `GameplayCanvas` (góc trên-trái, đối xứng `ActionBar` ở góc trên-phải) hiển thị tốc độ khung hình (FPS) và độ trễ mạng (Ping ms) đổi màu trực quan (Xanh / Vàng / Đỏ) trong suốt trận đấu Online.
- **Bảng Thống Kê Trận Đấu Chuyên Sâu (`MatchStats`, `MatchStatsTracker`, `StatsPanelUI`)**:
  - Tự động ghi nhận và đồng bộ 29 chỉ số chuyên sâu cho cả **Ván hiện tại (Current Rack)** và **Toàn trận (Full Match)**: Tỷ lệ ăn bi (`Pot %`), Tỷ lệ gọi lỗ bi 8 (`Called Shot %`), Chuỗi ăn bi dài nhất (`Longest Run`), Dọn bàn (`Run Outs` / `Break & Runs`), Tỷ lệ tận dụng Ball-In-Hand, Lực đánh trung bình, Thời gian suy nghĩ trung bình, và thống kê chi tiết từng loại lỗi (Chết cái, **Chạm sai bi mục tiêu**, Không chạm băng, Văng khỏi bàn, Hết giờ).

---

### 1.12. Hệ thống Bảo vệ Mất Mạng (`No-Internet Guard`) & Quản Lý Thông Minh 20 CCU Photon (`Smart CCU Release`)
Để đảm bảo trải nghiệm mượt mà khi phát hành rộng rãi trên nền tảng `itch.io` với gói **Photon PUN 2 Free (giới hạn 20 người kết nối đồng thời — 20 CCU)**, dự án tích hợp kiến trúc bảo vệ và điều tiết kết nối 3 lớp:
- **Lớp 1 — Chặn Sớm Không Có Mạng Từ Cửa Sảnh (`No-Internet Guard`)**:
  - Các chế độ **Đấu với Máy (AI)** và **Tập Luyện** hoạt động độc lập 100% không cần mạng.
  - Khi người chơi nhấn vào **Đấu Trực Tuyến** hoặc **Đấu Tuyệt Kỹ Online**, hệ thống kiểm tra tức thì `NetworkManager.HasInternet`. Nếu thiết bị đang ngoại tuyến (`NotReachable`), Sảnh chính bật ngay hộp thoại cảnh báo **`KHÔNG CÓ KẾT NỐI MẠNG`** (giao diện Đỏ thẫm Esports, hỗ trợ đủ 7 ngôn ngữ) kèm hướng dẫn người chơi vẫn có thể đấu với AI bình thường, cùng 2 nút **`[THỬ LẠI]`** và **`[QUAY LẠI [ESC]]`** — loại bỏ hoàn toàn lỗi treo ở dòng chữ *"Đang kết nối máy chủ..."*.
- **Lớp 2 — Chống Treo Kết Nối `10 Giây` & Tự Bắt Rớt Mạng Tại Phòng Chờ (`OnlineRoomUI`)**:
  - Trường hợp máy có Wi-Fi nội bộ nhưng rớt đường truyền Internet quốc tế hoặc bị tường lửa chặn cổng UDP/TCP của Photon, bộ canh giờ (`ConnectionTimeoutSeconds = 10f`) sẽ tự động ngắt phiên treo, đóng sảnh chờ và hiển thị cảnh báo `ServerUnreachable` hoặc `LostInLobby`.
- **Lớp 3 — Giải Phóng CCU Thông Minh (`Smart CCU Release`) & Cảnh Báo Đầy Máy Chủ (`MaxCcuReached`)**:
  - **Giải phóng tức thì (`0 giây`) khi vào Đấu AI / Tập luyện**: Ngay khi gọi `GameSession.StartOfflineMatch`, hệ thống thực thi `NetworkManager.Instance.DisconnectIfIdle` ngắt kết nối Photon nền ngay lập tức để nhường lại slot CCU cho người chơi trực tuyến khác.
  - **Tự ngắt sau `20 giây` nhàn rỗi ở Sảnh chính (`IdlePhotonDisconnectDelay = 20f`)**: Khi người chơi đóng bảng phòng chờ Online quay ra Menu chính và không vào phòng trong `20 giây`, kết nối Photon ngầm được thu hồi êm ái (không bật báo lỗi giả) và tự động kết nối lại trong `~1 giây` ngay khi người chơi bấm mở lại mục Online.
  - **Cảnh báo Đầy Máy Chủ Thân Thiện (`DisconnectCause.MaxCcuReached`)**: Khi đủ 20/20 người chơi đang thi đấu trực tuyến thực sự, người chơi thứ 21 sẽ nhận được hộp thoại thông báo màu **Vàng Hổ Phách (Amber)** **`MÁY CHỦ TRỰC TUYẾN ĐANG ĐẦY!`** giải thích rõ máy chủ đang phục vụ tối đa công suất (`20/20`), gợi ý đấu tạm với AI hoặc bấm **`[THỬ LẠI]`** sau ít phút.

---

### 1.13. Bảo Vệ Bản Quyền 3 Lớp (Chống Đạo Nhái IL2CPP Master), Đóng Gói 2 Môi Trường (Public / Bảo Vệ) & Tối Ưu Bộ Nhớ (`Incremental GC` + `Zero Mesh Leak`)
- **Hệ thống Bảo vệ Bản quyền & Chống Đạo Nhái 3 Lớp (`AuthorCopyrightGuard.cs` & `IL2CPP Master`)**:
  - **Lớp 1 — Biên dịch Mã Máy Native C++ Tối Ưu Cao Nhất (`IL2CPP Master`)**: Chuyển đổi toàn bộ mã nguồn C# sang mã máy nhị phân `GameAssembly.dll` (`~38.74 MB`, mức tối ưu **Master** + bật **Incremental GC** chống giật khung hình GC spike, đồng thời dọn sạch `53.7 MB` demo/thư viện SDK thừa và khử cấp phát bộ nhớ trên hot-path), loại bỏ hoàn toàn `Assembly-CSharp.dll` dạng IL nên **không thể dịch ngược mã nguồn bằng `dnSpy` hay `ILSpy`**. Tích hợp tệp bảo vệ phản chiếu [`Assets/Game/link.xml`](Assets/Game/link.xml) bảo toàn trọn vẹn các assembly `Assembly-CSharp`, `PhotonUnityNetworking`, `PhotonRealtime`, `Photon3Unity3D`, `PhotonVoice`, `PhotonVoice.API`, `PhotonVoice.Unity`, `PhotonVoice.PUN`.
  - **Lớp 2 — Mã Hóa Metadata (XOR + Salt) & Kiểm Tra Toàn Vẹn Runtime (`Integrity Guard`)**: Lưu ẩn danh tính tác giả (**Lê Vũ Kiệt** | MSSV `1150080100` | **Trường Đại học Tài nguyên và Môi trường TP. Hồ Chí Minh**, `productName = "Cue Clash 3D"`, vân tay `SHA-256: 36B12126...`) dưới dạng mảng byte mã hóa; tự động kiểm tra toàn vẹn `companyName`, `productName` và chữ ký ảnh logo `brand_logo_vi`/`intl` (`1280×236`) lúc khởi chạy — tự động khóa chế độ Online PvP nếu bị sửa đổi/đổi tên trái phép và đính kèm vân tay `1.0.0-36b12126` vào `PhotonNetwork.GameVersion`.
  - **Lớp 3 — Giấy Chứng Nhận Tác Quyền Chính Chủ Bí Mật (`Ctrl + Shift + Alt + K`)**: Tổ hợp phím bí mật mở popup hình bình hành viền vàng kim (hỗ trợ đủ 7 ngôn ngữ) chứng minh trực tiếp quyền tác giả và trạng thái toàn vẹn ngay trong bản `.exe` trước hội đồng bảo vệ.
- **Chiến Lược Đóng Gói 2 Môi Trường Độc Lập (`BuildScript.cs` — Public itch.io vs Demo Bảo Vệ Đồ Án)**:
  - Để đảm bảo buổi bảo vệ đồ án **không bao giờ bị ảnh hưởng bởi giới hạn 20 CCU** ngay cả khi bản `itch.io` đông người chơi cùng lúc, kịch bản [`BuildScript.cs`](Assets/Game/Scripts/Editor/BuildScript.cs) hỗ trợ 2 lệnh đóng gói riêng biệt với 2 cặp AppId Photon (PUN + Voice) hoàn toàn tách biệt (đồng bộ tên sản phẩm quốc tế `Cue Clash 3D` và App ID `com.CueClashStudio.CueClash3D`):
    1. **Bản Public (`itch.io`)** — `Tools → Game → Build Windows Standalone Player (x64)` → xuất vào `D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\Game_Build\Cue_Clash_3D.exe` (`193.61 MB` sạch — đã chính thức phát hành tại `https://kietle404274gmailcom.itch.io/cue-clash`).
    2. **Bản Demo Bảo Vệ Đồ Án (`Defense Build`)** — `Tools → Game → Build Defense Demo (Bao Ve Do An)` → tự động chuyển tạm sang cặp AppId riêng 20 CCU trống 100%, đóng gói vào `D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\Game_Build_Baove_Demo\Cue_Clash_3D.exe` (`193.61 MB` sạch) và tự động khôi phục `PhotonServerSettings.asset` về cặp Public trong khối `finally`.
  - Trước khi build, `BuildScript` tự động kiểm tra tính hợp lệ của cả `AppIdRealtime` và `AppIdVoice`, tự dọn sạch file tên cũ (`Game_Bida_3D*`, `Co_Thu_Dai_Chien*`) và thư mục thừa (`MonoBleedingEdge`, `*_BackUpThisFolder_ButDontShipItWithYourGame`, `*_BurstDebugInformation_DoNotShip`) rồi xuất kèm `CREDITS_AND_LICENSES.txt`.
- **Quản lý vòng đời bộ nhớ Hình học Thủ tục (`SkillFx.sharedMeshCache` & `ProceduralMeshOwner`) & Ổn định IL2CPP**:
  - Các lưới hình học cơ bản (`RingMesh`, `DiscMesh`, `QuadMesh`) được lưu trữ tái sử dụng qua bộ nhớ đệm tĩnh `sharedMeshCache`, trong khi các lưới biến thiên ngẫu nhiên (như khối tinh thể băng `IceWall`) được gắn thành phần `ProceduralMeshOwner` tự động giải phóng tài nguyên Native `Destroy(mesh)` trong `OnDestroy()`, đảm bảo không rò rỉ VRAM/RAM dù thi đấu liên tục hàng chục ván.
  - Toàn bộ luồng đổi lượt và cập nhật HUD sử dụng tham chiếu tĩnh đã cache (`NetworkMatchManager.Instance`, `GameplayHUD.Instance`), đồng thời toàn bộ tham chiếu `fileID` trong 3 Scene (`Boot.unity`, `Lobby.unity`, `Gameplay.unity`) đã được kiểm toán sạch 100% (`0` sai lệch kiểu) để vận hành tuyệt đối ổn định trên nền mã máy IL2CPP.

---

# PHẦN 2: CÁC THÀNH PHẦN & CÁCH THỨC TẠO TỪNG CHỨC NĂNG (HƯỚNG DẪN TÁI HIỆN TỪNG BƯỚC)

Phần này trình bày chi tiết từng bước (Step-by-Step) để tái hiện lại toàn bộ các chức năng cốt lõi của game từ con số 0, bao gồm các lớp (Class), thuộc tính, công thức toán học và cách kết nối trong Unity.

---

## 2.1. Cách tái hiện Hệ thống Bàn Bida 3D, Đa Giác Băng, Va Chạm Băng TOI & Lỗ Bida

### A. Các thành phần tham gia
1. [`PhysicsConfig.cs`](Assets/Game/Scripts/Physics/PhysicsConfig.cs): `ScriptableObject` lưu trữ toàn bộ hằng số vật lý (bán kính bi `0.028575m`, khối lượng `0.17kg`, ma sát trượt `0.20`, ma sát lăn `0.015`, độ nảy băng `0.75`).
2. [`TableWrapper.cs`](Assets/Game/Scripts/Physics/TableWrapper.cs): Quản lý hình học bàn, 6 đa giác băng 2D (`CushionPolygons`), điểm đặt bi cái (`HeadSpot`), điểm xếp khuôn (`FootSpot`) và 6 lỗ.
3. [`PocketDetector.cs`](Assets/Game/Scripts/Physics/PocketDetector.cs): Gắn trên 6 lỗ (`Pocket_0` → `Pocket_5`) để phát hiện và hút bi rơi xuống lỗ.
4. [`BallController.cs`](Assets/Game/Scripts/Physics/BallController.cs) & [`BallManager.cs`](Assets/Game/Scripts/Match/BallManager.cs): Quản lý 16 viên bi (`BallId = 0..15`).

### B. Các bước thực hiện chi tiết
- **Bước 1: Khởi tạo thông số vật lý chuẩn (`PhysicsConfig`)**:
  - Tạo lớp `PhysicsConfig : ScriptableObject` với các thông số chuẩn quốc tế WPA:
    - Đường kính bi chuẩn `2.25 inch` → Bán kính bi `BallRadius = 0.028575 m`.
    - Khối lượng bi `BallMass = 0.17 kg`.
    - Nhịp cập nhật vật lý cố định `dt = 0.01 giây` (`100Hz`).
- **Bước 2: Trích xuất biên dạng 6 băng đa giác 2D (`TableWrapper`)**:
  - Thay vì dùng `MeshCollider` của mô hình 3D (dễ gây lỗi góc phản xạ sai do lưới tam giác trang trí), ta trích xuất biên dạng ngang `(X, Z)` của 6 thành băng ở đúng độ cao tâm bi (`Y = 0.805 m`).
  - Mỗi thành băng (`TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`, `Left`, `Right`) được biểu diễn bằng một mảng 4 đỉnh `Vector2[]` tạo thành 3 đoạn thẳng: **Mũi băng vát góc 1 → Mặt băng phẳng chính → Mũi băng vát góc 2** (tổng cộng `6 × 3 = 18` đoạn thẳng).
- **Bước 3: Thuật toán giải Thời điểm va chạm liên tục (Continuous TOI) và Xung lượng 3D khi Bi chạm Băng (`BallController.CheckBoundaryAndPocket` & `ComputeCushionBounceImpulseStatic`)**:

![Công thức 1: Va chạm & Phản xạ Bi với Đoạn băng Đa giác 2D](cong_thuc/formula_1_cushion.png)

  - Trong mỗi chu kỳ `FixedUpdate(dt)`, nếu tích hợp vị trí rời rạc `P_end = P_start + V * dt` rồi mới đẩy bi ra khỏi băng thì điểm nảy sẽ bị dịch dọc theo mặt băng một đoạn phụ thuộc vào vận tốc, làm cú đánh a-băng lệch khỏi đường ngắm lý thuyết. Dự án giải quyết triệt để bằng **Continuous TOI (`TryComputeCushionToiPosition`)**:
    1. **Giải phương trình bậc 2 tìm thời điểm chạm chính xác `tHit ∈ [0, dt]`**:
       - Xét quỹ đạo tâm bi `P(t) = P_start + V * t` với đoạn thẳng băng `AB` (hoặc đỉnh mũi băng `A`, `B`).
       - Giải thời điểm `tHit` nhỏ nhất mà khoảng cách từ `P(tHit)` tới đoạn băng `AB` bằng đúng bán kính bi `R = BallRadius`.
    2. **Đặt bi về đúng điểm chạm và tính Xung lượng 3D có ma sát (`ComputeCushionBounceImpulseStatic`)**:
       - Đưa bi tới vị trí `P_contact = P_start + V * tHit` (cách mặt băng đúng `R`).
       - Tính điểm tiếp xúc trên mũi băng ở độ cao `h = R * CushionNoseHeightRatio` (`~0.27 * R` phía trên tâm bi), tạo véc-tơ cánh tay đòn `r = -R * cos(θ) * n + h * Up`.
       - Tính xung lượng pháp tuyến `J_n = -(1 + e_eff) * v_n / (1/m)` và xung lượng tiếp tuyến giới hạn bởi định luật ma sát Coulomb `|J_t| <= μ_c * J_n` để cập nhật đồng thời cả vận tốc dài `V` (hiệu ứng **Spin Throw / Áp-phê ngang ăn băng**) và vận tốc góc `Omega`.
    3. **Bước tiếp phần thời gian còn lại của khung hình**:
       - Cho bi di chuyển tiếp theo vận tốc mới trong khoảng thời gian `tRemain = dt - tHit`: `P_final = P_contact + V_new * tRemain`.
- **Bước 4: Tạo 6 vùng nhận diện lỗ (`PocketDetector`)**:
  - Tại mỗi lỗ (`0..5`), kiểm tra khoảng cách ngang từ tâm bi tới tâm hút của lỗ (`PocketDropRadius`). Khi tâm bi vượt qua ngưỡng rơi, gọi `BallController.SinkIntoPocket(pocketCenter, pocketIndex)` để diễn hoạt bi rơi xuống lòng rọ và phát sự kiện `OnBallPocketed`.

---

## 2.2. Cách tái hiện Hệ thống Vật lý Chuyển động Bi & Xoáy 3 Chiều (Áp-phê)

### A. Các thành phần tham gia
1. [`ShotExecutor.cs`](Assets/Game/Scripts/Physics/ShotExecutor.cs): Tính toán và truyền xung lực từ đầu cơ vào bi cái dựa trên `ShotCommand`.
2. [`BallController.cs`](Assets/Game/Scripts/Physics/BallController.cs): Mô phỏng chuyển động trượt, lăn, ma sát và suy giảm xoáy trong `FixedUpdate`.
3. [`BallMovementMonitor.cs`](Assets/Game/Scripts/Physics/BallMovementMonitor.cs): Giám sát toàn bộ 16 bi để phát hiện thời điểm tất cả bi đã dừng hẳn (`OnAllBallsStopped`).

### B. Các bước thực hiện chi tiết
- **Bước 1: Truyền xung lực và vận tốc góc ban đầu trong `ShotExecutor.ExecuteShot(ShotCommand cmd)`**:

![Công thức 2: Truyền xung lực cơ, Áp-phê xoáy 3 chiều & Nhảy bi](cong_thuc/formula_2_spin_impulse.png)

  - Gọi `AimDirection` là hướng ngắm đơn vị trên mặt bàn, `ShotForce` là lực đánh, `(SpinX, SpinY)` nằm trong khoảng `[-0.8, 0.8]` là độ lệch tâm đánh ngang/dọc, và `ElevationAngleDeg` là góc nâng cơ:
    - **Vận tốc bay thẳng ban đầu của bi cái (`V0`)**:
      - `V0 = AimDirection * (ShotForce / BallMass) * Cos(ElevationRad)`
    - **Vận tốc góc xoáy Cu-lê / Trô (`Omega_RollDraw`) & Áp-phê ngang (`Omega_SideSpin`)**:
      - Tính từ mô-men xung lượng `L = r × J` với mô-men quán tính cầu đặc `I = (2/5) * m * R^2`, suy ra `Omega = (5 / (2 * m * R^2)) * (r × J)`.
  - Nếu góc nâng cơ `ElevationAngleDeg >= 12°` và lực đủ lớn, bổ sung thành phần vận tốc nảy dọc `Vy > 0` (Jump Shot) hoặc thành phần xoáy trục nghiêng tạo quỹ đạo cong **Massé**.

- **Bước 2: Cập nhật ma sát Trượt – Lăn trong `BallController.StepPhysics(float dt)`**:

![Công thức 3: Mô hình Ma sát kép Trượt (Sliding) chuyển sang Lăn (Rolling)](cong_thuc/formula_3_friction.png)

  - Tính vận tốc tương đối tại điểm tiếp xúc giữa đáy bi với mặt vải nỉ bàn Bida:
    - `V_contact = V_planar + Cross(Omega, -BallRadius * Up)`
  - **Trạng thái Trượt (Sliding — khi `Length(V_contact) > SlipThreshold`)**:
    - Bi vừa bay tới vừa trượt trên mặt vải nỉ. Lực ma sát trượt ngược chiều `V_contact` có hệ số lớn (`Mu_Slide = 0.20`):
      - `slideDir = Normalize(V_contact)`
      - `V = V - (Mu_Slide * Gravity * dt) * slideDir`
      - `Omega = Omega + ((5.0f * Mu_Slide * Gravity) / (2.0f * BallRadius)) * Cross( -Up, -slideDir ) * dt`
    - Chính cơ chế này làm cho cú đánh **Trô (Backspin)** ban đầu lao về phía trước, sau khi chạm bi mục tiêu thì vận tốc tiến giảm xuống còn vận tốc xoáy ngược kéo viên bi cái giật lùi về sau!
  - **Trạng thái Lăn thuần túy (Rolling — khi `Length(V_contact) <= SlipThreshold`)**:
    - Bi lăn êm không trượt với hệ số cản lăn nhỏ (`Mu_Roll = 0.015`), giảm dần vận tốc và khóa vận tốc góc đồng bộ với vận tốc dài (`Omega = Cross(Up, V) / BallRadius`) cho đến khi `Length(V) < StopThreshold` thì đưa bi về trạng thái đứng yên hoàn toàn (`StopImmediately()`).
  - **Xử lý bi lăn chậm áp sát thành băng (`OnCollisionEnter` vs `OnCollisionStay`)**:
    - Khi bi lăn cực nhẹ dọc sát băng (`vn < 0.02f`), `OnCollisionStay` **không** ghi đè `rb.velocity = prevVelocity` (tránh vòng lặp khôi phục vận tốc vô hạn khiến bi lăn mãi không dừng), đồng thời áp dụng lực cản trượt sát mép băng (`ApplyRailSlidingDragIfTouching`) và khôi phục chuẩn sau va chạm cạnh ảo (`RestoreVelocityAfterGhostEdgeHit`).

---

## 2.3. Cách tái hiện Cơ Bida, Đường Ngắm Ghost Ball & Bộ Tiên Tri Quỹ Đạo Mắt Thần (`OracleSight`)

### A. Các thành phần tham gia
1. [`PlayerInputController.cs`](Assets/Game/Scripts/Input/PlayerInputController.cs): Thu nhận thao tác chuột/bàn phím để xoay hướng ngắm, bật tắt góc nhìn Thiên Nhãn (`[Ctrl]`), kích hoạt Tuyệt Kỹ (`[F]`).
2. [`CueController.cs`](Assets/Game/Scripts/Physics/CueController.cs): Điều khiển vị trí, góc xoay 3D và độ thụt lùi của cây cơ quanh bi cái.
3. [`AimGuide.cs`](Assets/Game/Scripts/UI/AimGuide.cs): Vẽ tia ngắm `LineRenderer`, quả cầu Ghost Ball, đường tiên tri 5 băng của Mắt Thần và Pháp Trận Khóa Lỗ 3D.
4. [`EightBallPocketPredictor.cs`](Assets/Game/Scripts/Physics/EightBallPocketPredictor.cs): Chứa thuật toán dự đoán lỗ bi số 8 và thuật toán mô phỏng tất định `SimulateOracleShot`.

### B. Các bước thực hiện chi tiết
- **Bước 1: Tính toán đường ngắm Ghost Ball cơ bản (`AimGuide.UpdateAimGuide`)**:

![Công thức 4: Hình học Quả cầu Ghost Ball & Góc tách tiếp tuyến 90 độ](cong_thuc/formula_4_ghostball.png)

  - Quét hình cầu dọc theo `AimDir` tìm điểm chạm đầu tiên. Tâm của quả cầu **Ghost Ball** tại thời điểm va chạm: `GhostBallPos = CueBallPos + (AimDir * hitDistance)`.
  - Hướng bay ban đầu của bi mục tiêu là pháp tuyến nối tâm `TargetFlyDir = Normalize(TargetPos - GhostBallPos)`, còn hướng tách tiếp tuyến của bi cái vuông góc 90° với `TargetFlyDir`.
- **Bước 2: Mô phỏng vật lý tất định cho Mắt Thần Tiên Tri (`EightBallPocketPredictor.SimulateOracleShot`)**:
  - Khi người chơi bật **Mắt Thần Tiên Tri (`#07 - OracleSight`)**, nếu chỉ dùng tia phản xạ gương hình học đơn giản thì khi đánh mạnh hoặc đánh a-băng có ma sát và xoáy, bi thực tế sẽ đi lệch khỏi tia ngắm.
  - Do đó, `SimulateOracleShot` khởi tạo một bản sao trạng thái vật lý ảo (`SimBall`) của bi cái và các bi trên bàn, truyền đúng vận tốc `V0` và vận tốc góc `Omega0` từ `ShotExecutor.ComputeInitialCueBallMotion` (có tính cả hệ số tăng lực nếu bật kèm `Overdrive`) rồi lặp từng bước thời gian `dt = Time.fixedDeltaTime (0.01s)` kết hợp **chia bước con động chống xuyên thấu (`2..6` substeps, mỗi bước dịch chuyển `≤ 0.45R`)**:
    1. Trong mỗi bước con, giải phương trình bậc 2 tìm thời điểm va chạm sớm nhất với 15 bi mục tiêu (`Continuous Ball-Ball TOI`) và với 18 đoạn băng (`TryComputeCushionToiPosition`).
    2. Cập nhật ma sát trượt/lăn, áp-phê xoáy, phản xạ mặt băng bằng **chính các hàm tĩnh dùng chung với `BallController`** (`ComputeCushionBounceImpulseStatic`), đồng thời đồng bộ cả lực hút **Bẫy Trọng Trường (`GravityWell`)**, `SkillRollingFrictionScale` và lực cản trượt sát băng.
    3. Ghi lại chuỗi tọa độ đường đi của bi cái (tối đa **5 lần bật băng**), vị trí chạm bi mục tiêu đầu tiên, quỹ đạo bi mục tiêu chạy tới lỗ (`ObjectBallPocketIndex`, `ObjectBallPocketMargin`), kiểm chứng độ chắc chắn `oracleCertain` bằng phép thử nhiễu `±0.25°` góc / `±3%` lực / vùng bắt lỗ `92%`, và tách riêng cảnh báo **Chết Bi Cái (`CueBallScratch`, `CueBallScratchPocketIndex`)** hiển thị đồng thời màu đỏ nhấp nháy ngay cả khi bi mục tiêu cũng rơi lỗ.
    4. Hiển thị **3 trạng thái Pháp Trận Khóa Lỗ 3D tách biệt hoàn toàn**: **Xanh Ngọc – Hoàng Kim** (Chắc chắn 100%), **Cam Hổ Phách thuần** (Mỏng mép / Nguy cơ trượt), và **Đỏ Tươi Cảnh Báo (`#FF0F0A`)** (Chết Bi Cái). Nhờ dùng chung 100% công thức, chia bước chống xuyên thấu và lực kỹ năng với `BallController`, đường ngắm Mắt Thần đạt độ tin cậy tuyệt đối ở mọi mức lực và mọi góc đánh a-băng!

---

## 2.4. Cách tái hiện Hệ thống 12 Tuyệt Kỹ, Quản Lý Bộ Nhớ VFX & Đồng Bộ Mạng (`SkillMatchController`)

### A. Các thành phần tham gia
1. [`SkillDefinitions.cs`](Assets/Game/Scripts/Skills/SkillDefinitions.cs) & [`SkillLocalization.cs`](Assets/Game/Scripts/Skills/SkillLocalization.cs): Định nghĩa thông số, thời gian hồi chiêu, thời gian tồn tại bẫy và bản dịch 7 ngôn ngữ của 12 Tuyệt Kỹ.
2. [`SkillDraftUI.cs`](Assets/Game/Scripts/Skills/SkillDraftUI.cs) & [`SkillLibraryUI.cs`](Assets/Game/Scripts/Skills/SkillLibraryUI.cs): Giao diện chọn 1 trong 3 thẻ bài đầu trận và cửa sổ tra cứu 12 Tuyệt Kỹ ở Sảnh chờ.
3. [`SkillMatchController.cs`](Assets/Game/Scripts/Skills/SkillMatchController.cs): Trung tâm điều phối toàn bộ logic kích hoạt, đặt bẫy trên bàn, tác động vật lý trong lượt lăn và đồng bộ mạng Photon.
4. [`SkillHudUI.cs`](Assets/Game/Scripts/Skills/SkillHudUI.cs), [`SkillFx.cs`](Assets/Game/Scripts/Skills/SkillFx.cs), [`SkillAudio.cs`](Assets/Game/Scripts/Skills/SkillAudio.cs): Hiển thị thẻ bài góc dưới phải HUD, biểu tượng **Thần Nhãn (`OracleEyeEmblem`)**, dựng hiệu ứng 3D/Shader thủ tục có quản lý vòng đời bộ nhớ (`sharedMeshCache` + `ProceduralMeshOwner`) và âm thanh SFX chuyên biệt.

### B. Các bước thực hiện chi tiết
- **Bước 1: Rút thẻ bài tất định đầu trận (`SkillDefinitions.DraftOptions`)**:
  - Dựa trên hạt giống ngẫu nhiên của phòng (`seed = PROP_SPIN_SEED`) và chỉ số người chơi (`playerIndex = 0 hoặc 1`), hàm `DraftOptions(seed, playerIndex)` sinh ra đúng 3 lá bài không trùng nhau. Khi người chơi chọn 1 lá bài, máy gửi `EVENT_SKILL_DRAFT_PICK (Code 123)` để cả 2 máy khóa thẻ bài và bắt đầu trận đấu.
- **Bước 2: Xử lý đặt bẫy có giới hạn thời gian 15 giây (`EVENT_SKILL_PLACEMENT_START = 127`)**:
  - Với các kỹ năng cần chọn vị trí trên bàn (`IceWall`, `PocketSeal`, `GravityWell`, `QuantumSwap`), khi bấm kích hoạt, hệ thống mở đồng hồ đếm ngược 15 giây. Nếu người chơi xác nhận vị trí, máy gửi `EVENT_SKILL_ACTIVATE (Code 124)` kèm tọa độ `(posX, posZ, angle, targetPocket, ballA, ballB)` sang máy đối thủ để dựng vật thể bẫy 3D giống hệt nhau.
- **Bước 3: Xử lý Phanh Từ Trường chủ động khi bi đang lăn (`MagneticAnchor #06`)**:
  - Khi người chơi bật `MagneticAnchor` trước cú đánh (`anchorArmedForShot = true`) và đánh bi đi, hệ thống chuyển sang trạng thái chờ phanh `anchorBrakePending = true`.
  - Ngay khi người chơi nhấn phím **`F`** lần thứ 2 trong lúc bi cái đang lăn (`TryTriggerManualAnchorStop`), máy đang cầm cơ gọi `TriggerAnchorBrake(cueBall)` khóa vận tốc bi cái về `0` tại tọa độ `stopPos`, phát hiệu ứng lồng từ trường đỏ thẫm, và gửi tức thì gói tin `EVENT_SKILL_MANUAL_STOP (Code 126)` chứa tọa độ `stopPos` sang máy đối thủ để đặt bi cái dừng ở đúng tọa độ đó (`NotifyCueBallManualStop`), đảm bảo không bao giờ bị lệch vị trí giữa 2 máy.
- **Bước 4: Dựng hiệu ứng Bão Sấm Điện Từ (`MagneticPocket #08`) & Khử Rò Rỉ Bộ Nhớ Lưới Thủ Tục (`SkillFx`)**:
  - Khi kích hoạt `MagneticPocket`, cả 6 lỗ bida được gắn thành phần `SkillPocketMagnetVortex` vẽ vùng quạt từ trường `24cm` dưới mặt nỉ, vòng nhẫn năng lượng nổi `+6.4cm` trên mặt băng và phóng chùm 6 nhánh tia sét động ôm lấy bi mục tiêu đi vào vùng hút.
  - Để ngăn chặn rò rỉ bộ nhớ Native của Unity khi sinh hàng trăm hiệu ứng `Mesh` bằng code trong nhiều ván liên tiếp:
    - Các lưới hình học chuẩn hóa (`RingMesh`, `DiscMesh`, `QuadMesh`) được lưu khóa tĩnh trong `Dictionary<string, Mesh> sharedMeshCache` để tái sử dụng chung giữa mọi hiệu ứng mà không cấp phát lại.
    - Các lưới biến thiên ngẫu nhiên (như khối tinh thể băng `BuildJaggedIceMesh` của `IceWall`) được gắn tự động component `ProceduralMeshOwner` gọi `Destroy(ownedMesh)` ngay trong sự kiện `OnDestroy()`.

---

## 2.5. Cách tái hiện Bộ Luật Quốc Tế WPA 8-Ball, Gọi Lỗ Bi 8 & Kiểm Soát AFK

### A. Các thành phần tham gia
1. [`ShotEventCollector.cs`](Assets/Game/Scripts/Rules/ShotEventCollector.cs): Lắng nghe toàn bộ va chạm trong suốt lượt đánh để tổng hợp thành đối tượng `ShotData`.
2. [`Wpa8BallRuleEngine.cs`](Assets/Game/Scripts/Rules/Wpa8BallRuleEngine.cs): Lớp C# thuần túy (`IRuleEngine`) nhận `ShotData` và trả về `RuleEvaluation`.
3. [`TurnManager.cs`](Assets/Game/Scripts/Match/TurnManager.cs) & [`MatchStateManager.cs`](Assets/Game/Scripts/Match/MatchStateManager.cs): Điều phối đồng hồ lượt đánh ngay từ pha đặt bi cái và kiểm tra vi phạm treo máy (AFK).

### B. Các bước thực hiện chi tiết
- **Bước 1: Thu thập dữ liệu sự kiện trong một lượt cơ (`ShotEventCollector`)**:
  - Ghi nhận viên bi đầu tiên bi cái chạm vào (`FirstContactBallId`), danh sách bi rơi lỗ kèm mã lỗ (`PocketedBalls`), các bi chạm băng sau va chạm (`CushionContactsAfterFirstHit`), lỗi chết cái (`CueBallPocketed`) hoặc bi văng khỏi bàn.
- **Bước 2: Chấm luật theo cây quyết định WPA (`Wpa8BallRuleEngine.EvaluateShot`)**:
  - Kiểm tra đầy đủ luật Cú Đề-pa, luật Bàn Mở, luật chạm đúng bi mục tiêu đầu tiên (nếu chạm sai nhóm bi báo lỗi `FoulType.WrongBallFirst` — hiển thị **"ĐÁNH SAI BI MỤC TIÊU"**), luật chạm băng sau va chạm và luật gọi lỗ Bi Số 8.
  - Nếu người chơi đang kích hoạt **Khiên Miễn Phạt (`AegisShield #12`)** và phạm lỗi thông thường (không phải lỗi làm rơi bi số 8 trái phép), `SkillMatchController` can thiệp sau bước chấm luật để hủy cờ `Foul`, hồi sinh bi cái tại chỗ bằng cột sáng hoàng kim và chuyển lượt bình thường không kèm `BallInHand`.
- **Bước 3: Đếm giờ xuyên suốt pha Đặt Bi Cái & Xử thua AFK 3 lượt liên tiếp (`TurnManager`)**:
  - Đồng hồ đếm ngược lượt được kích hoạt ngay khi bước vào `BallInHand` (bao gồm cả cú Đề-pa đầu ván) và nối tiếp liền mạch sang pha `Aiming`. Nếu hết giờ khi đang cầm bi cái, hệ thống tự động hạ bi tại vị trí hợp lệ hiện tại và ghi nhận lỗi `ShotClockExpired`. Đủ 3 lần hết giờ liên tiếp sẽ kích hoạt xử thua AFK đồng bộ trên cả hai máy.

---

## 2.6. Cách tái hiện Trí Tuệ Nhân Tạo Bida 3D (AI System)

### A. Các thành phần tham gia
1. [`AIController.cs`](Assets/Game/Scripts/AI/AIController.cs), [`TableStateAnalyzer.cs`](Assets/Game/Scripts/AI/TableStateAnalyzer.cs), [`PathClearanceChecker.cs`](Assets/Game/Scripts/AI/PathClearanceChecker.cs).
2. [`ShotCandidateGenerator.cs`](Assets/Game/Scripts/AI/ShotCandidateGenerator.cs), [`UtilityEvaluator.cs`](Assets/Game/Scripts/AI/UtilityEvaluator.cs), [`PositionPlayPredictor.cs`](Assets/Game/Scripts/AI/PositionPlayPredictor.cs).
3. [`KickShotPlanner.cs`](Assets/Game/Scripts/AI/KickShotPlanner.cs), [`SafetyShotGenerator.cs`](Assets/Game/Scripts/AI/SafetyShotGenerator.cs), [`BallInHandPlanner.cs`](Assets/Game/Scripts/AI/BallInHandPlanner.cs).

### B. Các bước thực hiện chi tiết

![Công thức 5: Hàm chấm điểm lợi ích (Utility Score) của Trí tuệ Nhân tạo](cong_thuc/formula_5_ai_utility.png)

- Quét toàn bộ cặp `(Bi mục tiêu hợp lệ, Lỗ 0..5)`, kiểm tra góc cắt `< 78°` và hành lang không bị chắn (`PathClearanceChecker`).
- **Tính lực đánh chuẩn theo vật lý 2 pha (`ShotCandidateGenerator.ComputeRequiredPotPower`)**: Thay vì ước lượng tuyến tính thô dễ làm AI đánh thiếu lực, hệ thống giải trực tiếp vận tốc cần thiết từ pha trượt → pha lăn, tính đủ suy hao góc cắt `cos(cutAngle)`, ảnh hưởng của độ xoáy trô (`Backspin`) và suy hao lệch tâm `offsetSpeedLoss` để đảm bảo bi mục tiêu luôn đủ lực lăn gọn tới họng lỗ.
- **Giải điểm nảy băng vật lý 4 vòng lặp cho Bank Shot & Kick Shot (`SolveCushionBouncePoint` & `KickShotPlanner`)**: Chuẩn hóa dấu khoảng cách tới thành băng `distToRail` trong `GenerateBankCandidates` và tinh chỉnh điểm chạm băng qua 4 vòng lặp vật lý (tính tới hệ số đàn hồi & góc bật thực) thay vì phản xạ gương thuần túy.
- Chấm điểm `TotalUtility` cho từng tổ hợp `(Lực, Tâm áp-phê)` dựa trên độ thẳng góc cắt, khoảng cách, độ rộng miệng lỗ, khả năng điều bi cái ra vị trí thuận lợi cho bi tiếp theo (`PositionPlayPredictor`) và phạt nặng nếu đường tách của bi cái có nguy cơ rơi xuống lỗ.
- **Cơ chế dự phòng thông minh (`GenerateFallbackShot`)**: Khi không tìm được đường ăn lỗ rõ ràng, AI ưu tiên đánh chạm trực tiếp bi mục tiêu hợp lệ ở dải lực an toàn (`0.34–0.56`) rồi mới dùng `SafetyShotGenerator` hoặc `KickShotPlanner` đánh bật 1 băng khi bị che chắn hoàn toàn (Snookered) — loại bỏ tình trạng AI đánh quá nhẹ hoặc bỏ lỡ bi mở.

---

## 2.7. Cách tái hiện Hệ thống Cài Đặt Đồ Họa HDRP, Bảo Vệ Mất Mạng & Quản Lý Thông Minh 20 CCU Photon

### A. Các thành phần tham gia
1. [`DisplayGraphicsSettings.cs`](Assets/Game/Scripts/Core/DisplayGraphicsSettings.cs) & [`OptionCarouselUI.cs`](Assets/Game/Scripts/UI/OptionCarouselUI.cs): Quản lý cấu hình Chất lượng đồ họa HDRP, Chế độ cửa sổ và Độ phân giải động.
2. [`NetworkManager.cs`](Assets/Game/Scripts/Network/NetworkManager.cs): Chứa thuộc tính kiểm tra mạng `HasInternet`, enum `NetworkAlertReason` (`NoInternet`, `ServerUnreachable`, `LostInLobby`, `ServerFull`) và hàm giải phóng kết nối nhàn rỗi `DisconnectIfIdle`.
3. [`LobbyUIController.cs`](Assets/Game/Scripts/UI/LobbyUIController.cs) & [`OnlineRoomUI.cs`](Assets/Game/Scripts/UI/OnlineRoomUI.cs): Giao diện hộp thoại cảnh báo `NetworkAlertModal`, bộ đếm nhàn rỗi `20s` ở sảnh và bộ bắt sự kiện `DisconnectCause.MaxCcuReached`.

### B. Các bước thực hiện chi tiết
- **Bước 1: Ánh xạ Chất lượng Đồ họa HDRP & Độ phân giải Động (`DisplayGraphicsSettings`)**:
  - Đọc danh sách `QualitySettings.names` của dự án HDRP (`Performant = 0`, `Balanced = 1`, `High Fidelity = 2`) và ánh xạ sang 3 mức `Thấp / Trung bình / Cao` qua `QualitySettings.SetQualityLevel(levelIndex, applyExpensiveChanges: true)`.
  - Duyệt mảng `Screen.resolutions`, lọc các độ phân giải có chiều rộng `>= 1024` và khử trùng lặp `(width, height)` để nạp vào `OptionCarouselUI`, gọi `Screen.SetResolution(w, h, fullScreenMode)` ngay khi người chơi bấm mũi tên chuyển đổi.
- **Bước 2: Chặn sớm mất mạng (`No-Internet Guard`) & Canh thời gian chờ kết nối (`10s Watchdog`)**:
  - Trước khi mở `OnlineRoomUI` tại Sảnh, kiểm tra `if (!NetworkManager.HasInternet)` (tương đương `Application.internetReachability == NetworkReachability.NotReachable`). Nếu không có mạng, hiển thị ngay `ShowNetworkAlert(NetworkAlertReason.NoInternet)` thay vì gọi `PhotonNetwork.ConnectUsingSettings()`.
  - Trong `OnlineRoomUI.Update()`, nếu đang ở trạng thái chờ kết nối quá `10 giây` mà chưa vào được `MasterServer`, tự động gọi `PhotonNetwork.Disconnect()` và bật cảnh báo `NetworkAlertReason.ServerUnreachable`.
- **Bước 3: Thu hồi kết nối nhàn rỗi tiết kiệm 20 CCU & Xử lý Đầy Máy Chủ (`MaxCcuReached`)**:
  - Tạo hàm `NetworkManager.DisconnectIfIdle(string reason)` gắn cờ `isIntentionalIdleDisconnect = true` trước khi gọi `PhotonNetwork.Disconnect()` (chỉ ngắt khi `!PhotonNetwork.InRoom`).
  - Gọi `DisconnectIfIdle` **ngay lập tức (`0s`)** trong `GameSession.StartOfflineMatch()` khi người chơi bấm vào Đấu AI / Tập luyện, và gọi tự động sau **`20 giây`** trong `LobbyUIController.UpdateIdlePhotonRelease()` khi người chơi đứng ở Menu chính mà đã đóng bảng Online.
  - Trong `OnlineRoomUI.OnDisconnected(DisconnectCause cause)`, bắt riêng nhánh `cause == DisconnectCause.MaxCcuReached` để hiển thị hộp thoại chủ đề Vàng Hổ Phách `NetworkAlertReason.ServerFull` thông báo máy chủ đạt tối đa `20/20` người chơi.

---

## 2.8. Cách tái hiện Hệ thống Đàm thoại Photon Voice 2, Bảo vệ Bản quyền 3 Lớp (IL2CPP) & Đóng gói 2 Môi trường

### A. Các thành phần tham gia
1. [`OnlineVoiceChatManager.cs`](Assets/Game/Scripts/Network/OnlineVoiceChatManager.cs) & SDK **Photon Voice 2 v2.65** (`PunVoiceClient`, `Recorder`, `WebRtcAudioDsp`, `MicAmplifier`, `AudioChangesHandler`, `Speaker`) + 3 DLL native x64 (`AudioIn.dll`, `opus_egpv.dll`, `webrtc-audio.dll`).
2. [`AuthorCopyrightGuard.cs`](Assets/Game/Scripts/Core/AuthorCopyrightGuard.cs), [`Assets/Game/link.xml`](Assets/Game/link.xml) & [`BuildScript.cs`](Assets/Game/Scripts/Editor/BuildScript.cs): Hệ thống chống đạo nhái 3 lớp, biên dịch mã máy IL2CPP Master + Incremental GC và cơ chế tách 2 cặp AppId (Public itch.io vs Demo Bảo Vệ Đồ Án).
3. [`BrandLogoUI.cs`](Assets/Game/Scripts/UI/BrandLogoUI.cs), [`AgeRatingBadgeUI.cs`](Assets/Game/Scripts/UI/AgeRatingBadgeUI.cs) & [`SupportDonateUI.cs`](Assets/Game/Scripts/UI/SupportDonateUI.cs): Nhận diện thương hiệu 3D mẫu 2A, huy hiệu `12+` và hộp thoại Ủng hộ tác giả (VietQR VCB + PayPal) 7 ngôn ngữ.

### B. Các bước thực hiện chi tiết
- **Bước 1: Cấu hình chuỗi thu/phát Photon Voice 2 (`OnlineVoiceChatManager.SetupPhotonVoice`)**:
  - Khai báo `AppIdVoice` riêng (loại app **Voice** trên Photon Dashboard) trong `PhotonServerSettings.asset`.
  - Tạo đối tượng persistent (`DontDestroyOnLoad`) gắn `PunVoiceClient` (`UsePunAppSettings = true`, `UsePunAuthValues = true`, `AutoConnectAndJoin = true`) và gắn `SpeakerPrefab` là một GameObject template 2D ở trạng thái active (`AudioSource.spatialBlend = 0f`, `Speaker.PlayDelay = 120 ms`).
  - Tạo đối tượng con `PhotonVoiceRecorder` gắn lần lượt theo đúng thứ tự: `Recorder` (`Sampling48000`, `Frame20ms`, `Bitrate = 64000`, `MicType.Photon` + `UseMicrophoneTypeFallback = true`, `RecordWhenJoined = true`, `StopRecordingWhenPaused = false`) → `WebRtcAudioDsp` (`AEC = true`, `AecHighPass = true`, `HighPass = true`, `NoiseSuppressionLevel = High`, `AGC = true`, `AgcTargetLevel = 3`, `AgcLimiter = true`, `VAD = true`, `VadLikelihood = Moderate`) → `MicAmplifier` → `AudioChangesHandler`, sau đó đăng ký bằng `punVoiceClient.AddRecorder(voiceRecorder)`.
  - Đăng ký `SceneManager.sceneLoaded` để tự gắn lại `AudioOutCapture` cho AEC3 khi chuyển cảnh `Lobby ↔ Gameplay`; đăng ký `RemoteVoiceLink.FloatFrameDecoded` tính RMS/Peak qua trường `volatile` (thread-safe) cho đèn nháy icon Mic và tự gọi `punVoiceClient.Disconnect()` sau khi rời phòng để giải phóng slot CCU Voice.
- **Bước 2: Thiết lập Bảo vệ Tác quyền 3 Lớp (`AuthorCopyrightGuard` & `IL2CPP Master`)**:
  - Mã hóa chuỗi tác giả, MSSV, trường, `productName = "Cue Clash 3D"` và vân tay `SHA-256` (`36B12126...`) bằng khóa XOR + Salt trong `AuthorCopyrightGuard.cs`, kiểm tra toàn vẹn lúc khởi động (`companyName`, `productName`, `brand_logo_vi`/`intl` `1280×236`), gắn tổ hợp phím bí mật `Ctrl + Shift + Alt + K` hiển thị popup hình bình hành viền vàng kim (khớp góc chéo bằng công thức `delta = skew * (headerH / modalH)`).
  - Trong `BuildScript.ConfigureScriptingBackendForSecurity()`, tự động phát hiện module Windows IL2CPP + MSVC C++ và chuyển sang `ScriptingImplementation.IL2CPP` + `Il2CppCompilerConfiguration.Master` kết hợp **Incremental GC**, đi kèm tệp `Assets/Game/link.xml` giữ nguyên các assembly PUN 2 và Photon Voice 2 khỏi IL2CPP stripping.
- **Bước 3: Đóng gói tách biệt 2 môi trường Public (`itch.io`) & Bảo Vệ Đồ Án (`BuildDefenseDemo`)**:
  - Giữ cặp AppId **Public** làm mặc định trong `PhotonServerSettings.asset` khi chạy `BuildWindowsStandalone()` (`Game_Build\Cue_Clash_3D.exe`).
  - Khi chạy `BuildDefenseDemo()` (`Game_Build_Baove_Demo\Cue_Clash_3D.exe`), tạm hoán đổi `AppIdRealtime` và `AppIdVoice` sang cặp AppId riêng (trống 20/20 CCU), thực hiện build IL2CPP Master, tự dọn sạch file tên cũ (`Co_Thu_Dai_Chien*`, `Game_Bida_3D*`) rồi tự động khôi phục cặp AppId Public ngay trong khối `finally`.

---

# PHẦN 3: CÁC CÔNG NGHỆ SỬ DỤNG TRONG GAME

Dự án **Cơ Thủ Đại Chiến (Cue Clash 3D)** tích hợp đồng bộ các công nghệ hiện đại trong phát triển game 3D thời gian thực:

| Nhóm công nghệ | Công nghệ / Thư viện cụ thể | Vai trò và Ứng dụng trong dự án |
| :--- | :--- | :--- |
| **1. Game Engine & Ngôn ngữ** | **Unity 2022.3.62f3 LTS** + **C# (.NET Standard 2.1)** + **IL2CPP Master + Incremental GC (`GameAssembly.dll`)** | Nền tảng lõi vận hành vòng đời game, biên dịch mã máy Native C++ mức tối ưu cao nhất (`Master`) chống dịch ngược (`dnSpy`/`ILSpy`) và bật **Incremental GC** chống giật khung hình. |
| **2. Công nghệ Đồ họa 3D Đa cấu hình** | **High Definition Render Pipeline (HDRP 14.0.12)** + **Dynamic 3-Tier Quality Scaling** | Kết xuất ánh sáng vật lý PBR, phản xạ bóng gương trên 16 viên bi và đổ bóng mềm; tích hợp chuyển đổi nóng 3 mức `Performant / Balanced / High Fidelity` kèm độ phân giải động tối ưu cho cả PC Gaming lẫn Laptop iGPU. |
| **3. Công nghệ Vật lý & Dự đoán** | **Unity PhysX (`100Hz`)** + **Continuous TOI Cushion/Ball Solver** + **Anti-Tunneling Sub-Step Oracle Simulator** | Kết hợp mô phỏng `100Hz` (`dt = 0.01s`), giải phương trình bậc 2 Continuous TOI cho bi–bi và bi–băng, chống lăn sát băng vô hạn (`ApplyRailSlidingDragIfTouching`), xung lượng 3D ma sát Coulomb và bộ mô phỏng Mắt Thần chia bước con động (`2..6` substeps) 3 trạng thái lỗ tách biệt. |
| **4. Công nghệ Mạng & Điều tiết Đám mây** | **Photon Unity Networking 2 (PUN 2)** + **Smart 20-CCU Lifecycle & Dual-Environment AppId** | Quản lý ghép trận phòng thường (`POOL-XXXX`) và phòng Tuyệt Kỹ (`SKILL-XXXX`), truyền 29 mã sự kiện (`EventCode 101..129`), chặn sớm mất mạng (`No-Internet Guard`), tự thu hồi slot nhàn rỗi (`0s/20s`), xử lý đầy tải `MaxCcuReached` và tách riêng 2 cặp AppId (Public itch.io vs Demo Bảo Vệ Đồ Án). |
| **5. Công nghệ Đàm thoại Giọng nói** | **Photon Voice 2 v2.65** + **Opus v1.6.1 (`48 kHz / 64 kbps / 20 ms`)** + **WebRTC Audio DSP (`AEC3 / NS / AGC / VAD`)** + **Native WASAPI (`AudioIn.dll`)** | Truyền giọng nói chất lượng cao ngang Discord qua phòng Voice độc lập (`{RoomName}_voice_`), khử vọng loa/nhạc nền bằng AEC3, lọc ồn quạt/phím mức High, cân bằng âm lượng có Limiter chống vỡ tiếng và tự giải phóng slot CCU Voice khi rời phòng. |
| **6. Công nghệ Trí tuệ Nhân tạo (AI)** | **Physics-Based Utility AI** + **4-Iteration Bank/Kick Solver** + **Lookahead Position Predictor** | AI tính lực chuẩn theo vật lý 2 pha trượt–lăn (`ComputeRequiredPotPower`), quét hành lang va chạm hình học, giải điểm nảy băng vật lý 4 vòng lặp cho Bank/Kick Shot, điều bi cái cho lượt sau và ưu tiên đánh chạm trực tiếp dự phòng (`GenerateFallbackShot`). |
| **7. Công nghệ VFX Thủ tục An toàn Bộ nhớ** | **Procedural Mesh/Texture Generator (`SkillFx`)** + **Shared Mesh Cache & `ProceduralMeshOwner`** | Tự động sinh tinh thể băng 3D (`IceWall`), ấn chú cổ ngữ, bão sấm điện từ 6 lỗ (`MagneticPocket`), vòm cầu xung kích (`ShockwaveNova`) và âm thanh tổng hợp (`SkillAudio`) hoàn toàn bằng C# với cơ chế chống rò rỉ Native Mesh 100%. |
| **8. Công nghệ Giao diện, Thương hiệu & Đa ngôn ngữ** | **Unity uGUI** + **TextMeshPro** + **7-Language Engine (Mặc định Tiếng Anh + CJK Fallback)** + **Logo 3D / Nhãn `12+` / Donate Modal** | Thiết kế giao diện Esports hình bình hành khớp góc chính xác (`SkewedPanelGraphic`, `SlantedBarGraphic`, `CardShapeGraphic`, `OptionCarouselUI`), hỗ trợ 7 ngôn ngữ, huy hiệu Ping/FPS HUD, nhãn độ tuổi `12+` và hộp thoại Ủng hộ tác giả (VietQR VCB + PayPal). |
| **9. Công nghệ Bảo mật, Tự động hóa & Đóng gói** | **AuthorCopyrightGuard (3-Layer Anti-Plagiarism)** + **`link.xml`** + **Unity Editor Scripting (`BuildScript`)** | Bảo vệ tác quyền 3 lớp (IL2CPP + XOR/Salt Integrity Check + Chứng nhận bí mật `Ctrl+Shift+Alt+K`), kiểm tra trước build (`AppIdRealtime` & `AppIdVoice`), tự đóng gói tách biệt 2 bản **Public (`itch.io`)** và **Bảo Vệ Đồ Án** kèm `CREDITS_AND_LICENSES.txt`. |

---

# PHẦN 4: KIẾN TRÚC PHẦN MỀM TRONG GAME (SOFTWARE ARCHITECTURE)

Hệ thống phần mềm của **Cơ Thủ Đại Chiến (Cue Clash 3D)** được thiết kế theo **7 mô hình kiến trúc cốt lõi** nhằm đảm bảo tính tách biệt trách nhiệm (Separation of Concerns), dễ kiểm thử, an toàn bộ nhớ và vận hành bền bỉ trên môi trường thực tế:

---

### 4.1. Kiến trúc Phân Tầng Mô-đun (Layered Modular Architecture)
Toàn bộ mã nguồn được tổ chức dưới không gian tên gốc `Game.Billiards.*` và chia thành **5 tầng kiến trúc** từ thấp lên cao:

```
+---------------------------------------------------------------------------------------+
|                         TẦNG 5: GIAO DIỆN & TRÌNH DIỄN (VIEW)                         |
|   Game.Billiards.UI  |  Game.Billiards.Camera  |  Game.Billiards.Audio  |  VFX / FX   |
+---------------------------------------------------------------------------------------+
                                           |
                                           v (Events, Inputs & Skill Actions)
+---------------------------------------------------------------------------------------+
|                 TẦNG 4: ĐIỀU KHIỂN ĐẦU VÀO, TUYỆT KỸ & TÁC NHÂN (AGENTS)              |
|   PlayerInputController  |  AIController  |  NetworkMatchManager  |  SkillMatchCtrl   |
+---------------------------------------------------------------------------------------+
                                           |
                                           v (ShotCommand / Placement / Trap Modifiers)
+---------------------------------------------------------------------------------------+
|              TẦNG 3: ĐIỀU PHỐI TRẬN ĐẤU, THỐNG KÊ & LUẬT CHƠI (ORCHESTRATION)         |
|   MatchStateManager  |  TurnManager  |  LagForBreak  |  MatchStatsTracker | WpaEngine |
+---------------------------------------------------------------------------------------+
                                           |
                                           v (Physics Execution, TOI & Collision Events)
+---------------------------------------------------------------------------------------+
|                   TẦNG 2: MÔ PHỎNG VẬT LÝ & TIÊN ĐOÁN 3D (PHYSICS CORE)               |
|   ShotExecutor | BallController | TableWrapper | PocketDetector | EightBallPredictor  |
+---------------------------------------------------------------------------------------+
                                           |
                                           v (Data Models & Persistent Services)
+---------------------------------------------------------------------------------------+
|                     TẦNG 1: DỮ LIỆU CỐT LÕI & DỊCH VỤ NỀN (CORE)                      |
|   GameSession | DisplayGraphicsSettings | MatchStats | LocalizationMgr | SkillDefs    |
+---------------------------------------------------------------------------------------+
```

- **Ưu điểm nổi bật của kiến trúc này**:
  - Cả 3 tác nhân điều khiển (**Người chơi thật**, **Máy AI**, và **Đối thủ Online qua mạng**) đều xuất ra chung một cấu trúc dữ liệu duy nhất là `ShotCommand` để truyền xuống `ShotExecutor`. Do đó, tầng Vật lý và tầng Luật chơi hoàn toàn không cần biết cú đánh đến từ chuột, từ AI hay từ gói tin mạng Photon!

---

### 4.2. Kiến trúc Máy Trạng Thái Hữu Hạn (Finite State Machine — FSM)
Trận đấu được điều khiển chặt chẽ bởi [`MatchStateManager.cs`](Assets/Game/Scripts/Match/MatchStateManager.cs) kết hợp [`SkillMatchController.cs`](Assets/Game/Scripts/Skills/SkillMatchController.cs):

```
 [Initializing]
       |
       v
 [SkillDraft] (Nếu ở chế độ Đấu Tuyệt Kỹ Online: Mỗi người chọn 1 trong 3 lá bài Tuyệt Kỹ)
       |
       v
  [RackIntro]  --(Hoạt ảnh nhấc khuôn tam giác)-->  [BreakTossWheel / LagForBreak] (Chọn người phá bi đầu)
                                                               |
       +-------------------------------------------------------+
       |
       v
 [BallInHand] (Đếm giờ ngay lập tức; đặt bi cái trong vùng Bếp hoặc toàn bàn nếu có lỗi trước đó)
       |
       v
   [Aiming]   --(Ngắm cơ, dùng Tuyệt Kỹ OwnTurn, bật Thiên Nhãn [Ctrl] & kéo lực)--> [ExecutingShot]
       ^                                                                                    |
       |                                                                                    v
 [SwitchTurn] <--(Pha bày bẫy EndOfTurn / Kiểm tra AFK 3 lượt)-- [EvaluatingRules] <--(Bi dừng / Phanh [F])-- [BallsRolling]
                                                         |
                                                         +--(Đủ số ván thắng RaceTarget / Xử thua AFK)--> [MatchOver]
```

---

### 4.3. Kiến trúc Hướng Sự Kiện (Observer / Event-Driven Pattern)
Thay vì để các lớp gọi trực tiếp lẫn nhau (Tight Coupling), dự án sử dụng hệ thống sự kiện C# `event Action<...>` kết hợp Singleton Cache O(1) để giao tiếp một chiều hiệu năng cao:
- `BallController.OnAnyBallCollided` / `OnAnyCushionCollided` / `OnAnyBallPocketed` → `ShotEventCollector` ghi biên bản va chạm, `SkillMatchController` kích hoạt hiệu ứng Tuyệt Kỹ (như `ShockwaveNova`), và `AudioManager` phát âm thanh tương ứng với vận tốc va chạm.
- `BallMovementMonitor.OnAllBallsStopped` → đánh thức `MatchStateManager` chuyển từ pha `BallsRolling` sang `EvaluatingRules`.
- `LocalizationManager.OnLanguageChanged` → tất cả các bảng UI, HUD, Cài đặt đồ họa, Hộp thoại cảnh báo mạng và thẻ Tuyệt Kỹ tự động cập nhật lại văn bản sang ngôn ngữ mới ngay lập tức.

---

### 4.4. Kiến trúc Luật Thuần Khiết (Pure Domain Rule Engine — Strategy Pattern)
- Giao diện [`IRuleEngine.cs`](Assets/Game/Scripts/Rules/IRuleEngine.cs) và lớp thực thi [`Wpa8BallRuleEngine.cs`](Assets/Game/Scripts/Rules/Wpa8BallRuleEngine.cs) được viết bằng **C# thuần túy (POCO)**, hoàn toàn không phụ thuộc `MonoBehaviour`.
- Đầu vào duy nhất của bộ luật là bản ghi sự kiện `ShotData` và đầu ra là `RuleEvaluation`, cho phép kiểm thử tự động 100% các kịch bản biên bằng bộ test Editor.

---

### 4.5. Kiến trúc Đồng Bộ Mạng Lai: Active-Shooter Command + Post-Shot Snapshot Reconciliation + Deterministic Skill Sync
Dự án giải quyết bài toán đồng bộ vật lý Bida 3D và 12 Tuyệt Kỹ qua mạng Internet bằng **kiến trúc đồng bộ 3 lớp**:
1. **Lớp 1 — Đồng bộ Lệnh Tức Thì (`EVENT_SHOT_COMMAND - Code 101`)**:
   - Ngay khi người chơi đang cầm cơ (Active Shooter) thả cơ, gói tin `ShotCommand` được gửi ngay sang máy đối thủ. Máy đối thủ thực thi cú đánh trên bộ vật lý cục bộ của mình ngay lập tức, mang lại chuyển động mượt mà ở `60 FPS`.
2. **Lớp 2 — Đồng bộ Sự Kiện Tuyệt Kỹ Thời Gian Thực (`EventCode 123..129`)**:
   - Mọi thao tác chọn bài (`123`), tung chiêu/đặt bẫy (`124`), bỏ qua pha bẫy (`125`), **bấm `F` phanh bi cái giữa chừng kèm tọa độ dừng chính xác (`126`)**, đếm ngược 15s đặt kỹ năng (`127`, `128`) và kích hoạt Khiên Miễn Phạt (`129`) đều được đồng bộ tức thời với cờ `SendReliable`.
3. **Lớp 3 — Đối Chiếu Bản Chụp Cuối Lượt (`EVENT_BALLS_SYNC - Code 102` & `EVENT_TURN_RESULT - Code 103`)**:
   - Khi toàn bộ bi dừng hẳn, máy điều phối gửi mảng `BallState[16]` cùng kết quả chấm luật và bảng thống kê `MatchStats` (`EVENT_STATS_SYNC - Code 107`) sang máy đối thủ, đảm bảo cả hai máy nhìn thấy mặt bàn giống hệt nhau 100% trước khi bước sang lượt tiếp theo.

---

### 4.6. Kiến trúc Tái Sử Dụng Không Gian 3D (Shared 3D Scene Architecture)
- Cả [`Lobby.unity`](Assets/Game/Scenes/Lobby.unity) và [`Gameplay.unity`](Assets/Game/Scenes/Gameplay.unity) đều chia sẻ chung mô hình phòng Bida 3D HDRP.
- Lớp [`GameplayInitializer.cs`](Assets/Game/Scripts/Core/GameplayInitializer.cs) tự động nhận diện tên Scene đang chạy để tắt vật lý 16 bi khi ở `Lobby` (tiết kiệm CPU) và bật nhịp vật lý `100Hz` khi vào `Gameplay`.

---

### 4.7. Kiến trúc Điều Tiết Kết Nối Đám Mây Co Giãn & Quản Lý Bộ Nhớ Thủ Tục (Elastic CCU & Zero-Leak Resource Architecture)
- **Kết nối theo nhu cầu (On-Demand Cloud Connectivity)**: Thay vì giữ kết nối WebSocket/UDP tới Photon Cloud xuyên suốt toàn bộ thời gian mở ứng dụng (gây lãng phí hạn mức 20 CCU khi người chơi đang đấu với AI hoặc treo máy ở Menu), hệ thống chỉ duy trì phiên Photon khi người chơi đang mở sảnh chờ Online hoặc đang ở trong phòng thi đấu trực tuyến, tự động thu hồi kết nối sau `0s` (khi vào đấu Offline) hoặc `20s` (khi đóng bảng Online ở Sảnh).
- **Quản lý bộ nhớ Mesh hai tầng (`Shared Cache` + `RAII Owner Component`)**: Đảm bảo các hiệu ứng kỹ năng sinh bằng code không để lại rác bộ nhớ không thuộc quyền quản lý của Garbage Collector (`Unmanaged Unity Object Leak`).

---

# PHẦN 5: CÁC LUỒNG XỬ LÝ TRONG GAME (DETAILED EXECUTION FLOWS)

Dưới đây là sơ đồ và diễn giải chi tiết **5 luồng xử lý quan trọng nhất** vận hành bên trong trò chơi:

---

## 5.1. Luồng Khởi Động Ứng Dụng, Áp Dụng Đồ Họa HDRP & Điều Hướng Sảnh Chính

```
[Khởi chạy Cue_Clash_3D.exe]
       |
       v
1. Khởi tạo Hệ thống & Nạp Scene "Boot.unity"
       |-- DisplayGraphicsSettings.ApplySavedSettingsOnStartup() tự động áp dụng:
       |     + Mức đồ họa HDRP (Performant / Balanced / High Fidelity)
       |     + Chế độ hiển thị (Toàn màn hình / Cửa sổ) & Độ phân giải màn hình đã lưu
       |-- BootSplashUI hiển thị logo thương hiệu & thanh LoadingBar (0% -> 100%)
       |-- GameBootstrap khởi tạo:
       |     + LocalizationManager (Đọc 1 trong 7 ngôn ngữ VI/EN/FR/ES/JA/KO/ZH & nạp font CJK dự phòng)
       |     + AudioManager (Nạp AudioLibrary, phát nhạc nền BGM)
       |     + GameSession & NetworkManager (Khởi tạo phiên chơi, khóa 60 FPS, bật runInBackground)
       |
       v
2. Chuyển sang Scene "Lobby.unity"
       |-- GameplayInitializer.DisableGameplayForLobby() tắt vật lý 16 bi & ẩn cây cơ thừa
       |-- TableThemeApplier áp dụng màu vải nỉ bàn đã lưu (Xanh Dương / Tím / Xanh Lá / Đỏ / Xám)
       |-- LobbyCameraOrbit xoay camera 360° quanh bàn Bida 3D
       |-- LobbyUIController hiển thị Sảnh chính & vận hành bộ đếm thu hồi Photon sau 20s nhàn rỗi:
       |     + Chế độ Offline (Chơi ngay không cần mạng): Đấu với Máy (Vs AI) | Tập Luyện
       |     + Chế độ Online (Kiểm tra No-Internet Guard trước khi mở): Đấu Online Thường | Đấu Tuyệt Kỹ
       |     + Tiện ích: Thư Viện 12 Tuyệt Kỹ | Chọn Bàn | Luật Chơi 5 Tab | Cài Đặt Đồ Họa & Bản Quyền
       |
       v
3. Người chơi chọn Chế độ & Bấm Bắt Đầu
       +-- [Nếu chọn Đấu với Máy / Tập Luyện]:
       |     |-- GameSession.StartOfflineMatch() gọi DisconnectIfIdle() nhả ngay slot Photon (0s)
       |     |-- LoadingScreen nạp Scene "Gameplay.unity"
       +-- [Nếu chọn Đấu Trực Tuyến / Đấu Tuyệt Kỹ]:
             |-- Kiểm tra NetworkManager.HasInternet -> Nếu mất mạng: Hiện NetworkAlertModal (Đỏ)
             |-- Nếu có mạng -> Kết nối Photon & mở OnlineRoomUI
```

---

## 5.2. Luồng Khởi Tạo Trận Đấu, Chọn Bài Tuyệt Kỹ, Xếp Khuôn & Chọn Quyền Đề-pa

```
[Vào Scene "Gameplay.unity"]
       |
       v
1. GameplayInitializer.Awake() & Start()
       |-- Đặt Time.fixedDeltaTime = 0.01f (100Hz), Physics.bounceThreshold = 0.02f
       |-- Khởi tạo MatchStateManager, TurnManager, BallManager, ShotExecutor,
           BallMovementMonitor, MatchStatsTracker, SkillMatchController
       |
       v
2. Pha Chọn Thẻ Bài Tuyệt Kỹ (Chỉ kích hoạt khi IsSkillModeMatch == true)
       |-- SkillDraftUI hiển thị 3 lá bài Tuyệt Kỹ rút tất định từ hạt giống phòng
       |-- Mỗi cơ thủ chọn 1 Tuyệt Kỹ trong thời gian đếm ngược (gửi EVENT_SKILL_DRAFT_PICK = 123)
       |-- Hiển thị thẻ Tuyệt Kỹ đã chọn lên góc dưới phải HUD (SkillHudUI)
       |
       v
3. Pha RackIntro (Xếp khuôn bi)
       |-- BallManager.SetupStandard8BallRack() xếp 15 bi mục tiêu thành hình tam giác tại FootSpot
       |-- RackIntroSequence diễn hoạt nhấc khuôn tam giác gỗ lên cao và ẩn đi (nếu bật RackIntro)
       |
       v
4. Pha Chọn Người Phá Bi Đầu Tiên (FirstBreakMethod)
       +-- [Nếu chọn Vòng Quay Ngẫu Nhiên (BreakTossWheelUI)]:
       |     |-- Quay vòng quay 2 màu theo hạt giống đồng bộ -> Thông báo người thắng quyền Đề-pa
       |
       +-- [Nếu chọn Đua Bi Vào Băng (LagForBreakController)]:
             |-- 2 cơ thủ cùng ngắm và chốt lực đánh 2 bi dọc bàn tới băng cuối dội về băng đầu
             |-- Đo khoảng cách cm tới băng đầu bàn -> Người gần hơn giành quyền Đề-pa
```

---

## 5.3. Luồng Xử Lý Một Lượt Cơ Hoàn Chỉnh, Đếm Giờ Đặt Bi & Tương Tác Tuyệt Kỹ

```
[Bắt đầu lượt của Cơ thủ hiện tại (ActivePlayerIndex = 0 hoặc 1)]
       |
       v
1. Pha BallInHand (Cú Đề-pa đầu ván hoặc khi lượt trước đối thủ phạm lỗi mà không có Khiên Miễn Phạt)
       |-- TurnManager & TurnTimerUI BẮT ĐẦU ĐẾM NGƯỢC NGAY LẬP TỨC (áp dụng cho cả đặt bi Đề-pa)
       |-- BallInHandController cho phép di chuyển bi cái bằng chuột (đồng bộ xem trước Code 113)
       |-- Nhấp chuột xác nhận vị trí hợp lệ (Code 110) -> Chuyển liền mạch sang pha [Aiming]
       |
       v
2. Pha Aiming (Ngắm bắn, Sử dụng Tuyệt Kỹ OwnTurn & Chuẩn bị cú đánh)
       |-- Đồng hồ TurnTimerUI tiếp tục đếm ngược (giảm 40% thời gian nếu đang dính Màn Sương Ảo Ảnh #10)
       |-- Người chơi có thể bấm [F] kích hoạt Tuyệt Kỹ lượt đánh (OwnTurn):
       |     + Nếu là Mắt Thần Tiên Tri (#07):
       |         * Hiển thị biểu tượng Thần Nhãn (OracleEyeEmblem) trên HUD
       |         * Vẽ đường tiên tri vật lý 5 băng (chia bước con chống xuyên thấu) + 3 trạng thái Pháp trận tách biệt (Xanh Ngọc–Vàng 100% / Cam Thuần mỏng mép / Đỏ #FF0F0A chết cái hiển thị đồng thời)
       |         * Bấm [Ctrl] để chuyển sang góc nhìn Thiên Nhãn (OracleOverhead) ngắm bằng tâm ảo
       |     + Nếu là Lỗ Hút Từ Tính (#08): Kích hoạt Bão Sấm Điện Từ trên cả 6 lỗ bida
       |     + Nếu là Cú Đánh Siêu Thanh (#04): Bật thước ngắm năng lượng plasma kép cam-vàng
       |     + Nếu là Xung Kích Nổ Khuôn (#09): Hiển thị vòm cầu bán nguyệt dự báo vùng nổ 38cm tại Ghost Ball
       |     + Nếu là Phanh Từ Trường (#06): Nạp trạng thái chờ phanh chủ động cho bi cái
       |     + Nếu là Hoán Vị Không Gian (#11) hoặc Tường Băng (#01): Chọn vị trí trong 15s
       |-- Người chơi chỉnh góc ngắm, tâm áp-phê, góc nâng cơ, chọn lỗ bi 8 và kéo thanh lực PowerBarUI
       |-- [Nếu Hết Giờ Suy Nghĩ (Timeout)]:
       |     + Tăng bộ đếm ConsecutiveTimeouts của cơ thủ đó (+1)
       |     + Nếu ConsecutiveTimeouts >= 3 -> Xử thua trận đấu ngay lập tức (AFK Forfeit ở cả Thường & Tuyệt Kỹ)
       |     + Nếu < 3 -> Báo lỗi ShotClockExpired & trao quyền BallInHand cho đối thủ
       |
       v
3. Pha ExecutingShot (Thực thi cú đánh — Reset ConsecutiveTimeouts của cơ thủ về 0)
       |-- Đóng gói thông số thành ShotCommand (gửi EVENT_SHOT_COMMAND = 101 nếu đấu Online)
       |-- ShotEventCollector.BeginMonitoringShot() & MatchStatsTracker ghi nhận thông số cú đánh
       |-- CueController diễn hoạt mũi cơ lao tới chạm bi cái -> ShotExecutor truyền v0 và w0
       |-- Chuyển sang pha [BallsRolling]
       |
       v
4. Pha BallsRolling (Mô phỏng vật lý 100Hz, Tác động Tuyệt Kỹ & Thu thập sự kiện)
       |-- Mỗi FixedUpdate (0.01s):
       |     + BallController cập nhật ma sát Trượt/Lăn và giải va chạm băng Continuous TOI
       |     + SkillMatchController áp dụng lực hút Bẫy Trọng Trường (#03), Lỗ Hút Từ Tính (#08),
       |       phản xạ Tường Băng (#01), bật ngược Phong Ấn Lỗ (#02), nổ vòm cầu Xung Kích (#09)
       |-- Nếu người chơi đang nạp Phanh Từ Trường (#06) và bấm [F] lần 2 khi bi cái đang lăn:
       |     + Bi cái dừng đứng ngay lập tức tại chỗ & gửi EVENT_SKILL_MANUAL_STOP (Code 126)
       |-- Khi cả 16 bi đứng yên đủ 15 frame liên tiếp -> Phát OnAllBallsStopped -> Sang [EvaluatingRules]
       |
       v
5. Pha EvaluatingRules & Pha Bày Bẫy Cuối Lượt (EndOfTurn Trap Phase)
       |-- Wpa8BallRuleEngine.EvaluateShot(ShotData) chấm luật WPA 8-Ball
       |-- Nếu có lỗi nhưng người đánh đã bật Khiên Miễn Phạt (#12):
       |     + Kích hoạt cột sáng Khiên hóa giải lỗi, hồi sinh bi cái tại vị trí an toàn & hủy quyền Ball-In-Hand
       |-- MatchStatsTracker cập nhật 29 chỉ số thống kê (và đồng bộ qua EVENT_STATS_SYNC = 107)
       |-- Nếu người chơi vừa kết thúc lượt và sở hữu Tuyệt Kỹ Bẫy Cuối Lượt (#01, #02, #03, #10) đang sẵn sàng:
       |     + Cho phép đặt bẫy lên bàn trước khi nhường lượt cho đối thủ.
```

---

## 5.4. Luồng Suy Nghĩ & Ra Quyết Định Của Trí Tuệ Nhân Tạo (`AIController`)

```
[Đến lượt của Máy (AI) — MatchStateManager kích hoạt AIController]
       |
       v
1. Kiểm tra quyền Đặt Bi Trong Tay (BallInHandPlanner)
       |-- Quét lưới điểm trên mặt bàn tìm vị trí đặt bi cái có góc ăn thẳng và gần bi mục tiêu nhất
       |
       v
2. Phân tích trạng thái mặt bàn (TableStateAnalyzer)
       |-- Lọc danh sách bi mục tiêu hợp lệ (Trơn 1..7, Khoang 9..15, hoặc Bi số 8)
       |
       v
3. Sinh & Chấm điểm ứng viên cú đánh (ShotCandidateGenerator & UtilityEvaluator)
       +-- [Có đường ăn trực tiếp / Bank Shot]: Tính lực theo vật lý 2 pha (ComputeRequiredPotPower) & giải điểm nảy băng 4 vòng lặp -> Chọn Utility cao nhất
       +-- [Không có đường ăn rõ ràng]: GenerateFallbackShot ưu tiên đánh chạm trực tiếp bi hợp lệ ở lực 0.34–0.56 hoặc SafetyShotGenerator đánh an toàn
       +-- [Bị che khuất hoàn toàn (Snookered)]: KickShotPlanner giải điểm nảy băng vật lý 4 vòng lặp đánh a-băng 1 băng
       |
       v
4. Áp dụng sai số theo cấp độ khó (Dễ / Trung Bình / Khó) & Diễn hoạt kéo cơ thực thi cú đánh
```

---

## 5.5. Luồng Đấu Trực Tuyến 2 Người Qua Photon Cloud & Xử Lý Sự Cố Mạng / Đầy 20 CCU

```
[Người chơi bấm Đấu Online / Đấu Tuyệt Kỹ tại Lobby]
       |
       v
1. Kiểm tra Mạng, Kiểm tra Slot 20 CCU & Ghép Phòng (LobbyUIController, NetworkManager & OnlineRoomUI)
       |-- Kiểm tra NetworkManager.HasInternet:
       |     + Nếu Offline -> Bật NetworkAlertModal (NoInternet) -> Ở lại Sảnh chơi AI bình thường
       |-- Gọi PhotonNetwork.ConnectUsingSettings() kèm đồng hồ canh 10 giây:
       |     + Nếu nhận DisconnectCause.MaxCcuReached (quá 20 CCU) -> Bật Popup Vàng Hổ Phách (ServerFull)
       |     + Nếu quá 10 giây không phản hồi hoặc đứt mạng giữa chừng -> Bật Popup Đỏ (ServerUnreachable / LostInLobby)
       |-- Khi kết nối thành công -> Ghép phòng thường (POOL-XXXX) hoặc phòng Đấu Tuyệt Kỹ (SKILL-XXXX)
       |-- Đồng bộ cài đặt phòng: RaceTarget, ShotTimer, TableTheme, FirstBreakMethod, RackIntro
       |-- Cả 2 máy cùng nạp Scene "Gameplay.unity" qua LoadingScreen.ShowForOnlineMatch()
       |
       v
2. Chọn Thẻ Bài Tuyệt Kỹ (nếu phòng SKILL) & Chọn Quyền Đề-pa (Vòng quay hoặc Đua bi Lag Shot)
       |
       v
3. Trong Lượt Đánh của Người Đang Cầm Cơ (Active Shooter)
       |-- Đồng bộ góc ngắm thời gian thực qua EVENT_AIM_SYNC (Code 109)
       |-- Đồng bộ kích hoạt Tuyệt Kỹ / Đặt bẫy qua EVENT_SKILL_ACTIVATE (Code 124)
       |-- Khi thả cơ đánh bi -> Gửi EVENT_SHOT_COMMAND (Code 101)
       |-- Nếu bấm [F] phanh bi cái giữa chừng -> Gửi EVENT_SKILL_MANUAL_STOP (Code 126) kèm tọa độ dừng
       |
       v
4. Đồng bộ Cuối Lượt & Thống Kê (Post-Shot Reconciliation)
       |-- Gửi bản chụp tọa độ 16 bi EVENT_BALLS_SYNC (Code 102), kết quả chấm luật EVENT_TURN_RESULT (Code 103)
           và bảng thống kê 29 chỉ số EVENT_STATS_SYNC (Code 107) để 2 máy khớp nhau tuyệt đối 100%.
```

---

# PHẦN 6: CẤU TRÚC THƯ MỤC MÃ NGUỒN, DANH MỤC TOÀN BỘ SCRIPT & BỘ CÂU HỎI BẢO VỆ ĐỒ ÁN TỐT NGHIỆP

---

## 6.1. Cấu trúc Thư mục Dự án (`Assets/Game`)

```
Assets/Game/
├── link.xml                    # Bảo toàn assembly PUN 2, Photon Voice 2 & Assembly-CSharp khi biên dịch IL2CPP
├── Audio/                      # Toàn bộ hiệu ứng âm thanh (SFX) và 5 bản nhạc nền đầy đủ (BGM 1..5 lặp liền mạch) bản quyền Pixabay
├── Materials/                  # Vật liệu vải nỉ bàn Bida (5 màu), vật liệu đường ngắm, bóng ma
├── Prefabs/
│   └── Balls/                  # 16 Prefab bi Bida 3D chuẩn HDRP (GameBall_00 đến GameBall_15)
├── Resources/
│   ├── Boot/                   # Logo 3D (brand_logo_vi/intl.png), nhãn 12+ (age_badge_12plus.png), VietQR (qr_vcb_donate.png)
│   ├── Skills/                 # 12 Thẻ bài Tuyệt Kỹ (SkillCard_01..12), Mặt lưng & 12 Icon kỹ năng
│   └── ...                     # AudioLibrary, AvatarLibrary, TableThemeLibrary nạp động lúc chạy
├── Scenes/
│   ├── Boot.unity              # Scene 0: Màn hình khởi động, Logo 3D, nhãn 12+ & nạp dịch vụ nền
│   ├── Lobby.unity             # Scene 1: Sảnh chính 3D, chọn chế độ, thư viện Tuyệt Kỹ, phòng chờ, nút Donate
│   └── Gameplay.unity          # Scene 2: Phòng thi đấu Bida 8 Bi 3D chính thức
├── Scripts/                    # Tổng cộng 143 file mã nguồn C# (.cs) chia thành 13 phân hệ:
│   ├── AI/                     # 11 script Trí tuệ nhân tạo Bida 3D
│   ├── Audio/                  # 2 script Quản lý âm thanh & thư viện Audio đã khử trùng lặp
│   ├── Camera/                 # 2 script Điều khiển 9 chế độ góc máy thi đấu (kể cả Thiên Nhãn) & sảnh chờ
│   ├── Core/                   # 14 script Dữ liệu lõi, Phiên chơi, Đồ họa HDRP, Thống kê, Đa ngôn ngữ 7 thứ tiếng, Bảo vệ bản quyền
│   ├── Editor/                 # 22 script Công cụ dựng UI tự động, Kiểm thử & Build IL2CPP 2 môi trường (Public / Bảo Vệ)
│   ├── Input/                  # 1 script Thu nhận điều khiển Chuột & Bàn phím
│   ├── Match/                  # 7 script Quản lý trạng thái trận đấu, Lượt, Đua bi, Thống kê, Xếp khuôn
│   ├── Network/                # 4 script Kết nối Photon PUN 2, Quản lý 20 CCU, 29 mã sự kiện & Photon Voice 2 (Opus/WebRTC)
│   ├── Physics/                # 8 script Vật lý bi 100Hz, TOI Băng/Bi, Lỗ, Cây cơ, Tiên đoán bi 8 & Mắt Thần
│   ├── Rules/                  # 3 script Bộ luật quốc tế 8-Ball & Thu thập va chạm
│   ├── Skills/                 # 9 script Hệ thống 12 Tuyệt Kỹ, Draft thẻ bài, VFX Zero-Leak, Âm thanh
│   ├── UI/                     # 59 script Giao diện HUD, Sảnh, Logo 3D, Nhãn 12+, Donate Modal, Ping/FPS, Cảnh báo Mạng/CCU
│   └── VFX/                    # 1 script Hiệu ứng hạt va chạm & pháo hoa chiến thắng
└── Textures/
    ├── Avatars/                # Ảnh đại diện cơ thủ & thẻ độ khó AI
    ├── Icon/                   # Biểu tượng ứng dụng AppIcon.png (1024x1024, gắn nhãn 12+ Kiểu A2)
    └── TablePreviews/          # Ảnh xem trước 5 màu bàn Bida
```

---

## 6.2. Bảng Tra Cứu Nhanh Các Script Trọng Tâm Theo Phân Hệ

| Phân hệ | Tên file Script | Chức năng chính |
| :--- | :--- | :--- |
| **Core** | [`GameBootstrap.cs`](Assets/Game/Scripts/Core/GameBootstrap.cs) | Khởi tạo các Manager toàn cục ở Scene `Boot` và điều hướng vào `Lobby`. |
| **Core** | [`GameSession.cs`](Assets/Game/Scripts/Core/GameSession.cs) | Lưu trữ cấu hình trận đấu và tự động gọi `DisconnectIfIdle` giải phóng slot Photon ngay khi bắt đầu trận Offline. |
| **Core** | [`DisplayGraphicsSettings.cs`](Assets/Game/Scripts/Core/DisplayGraphicsSettings.cs) | Quản lý và tự động khôi phục Chất lượng đồ họa HDRP (`Thấp/Trung bình/Cao`), Chế độ hiển thị (`Toàn màn hình/Cửa sổ`) và Độ phân giải động. |
| **Core** | [`AuthorCopyrightGuard.cs`](Assets/Game/Scripts/Core/AuthorCopyrightGuard.cs) | Bảo vệ tác quyền 3 lớp: mã hóa metadata XOR+Salt, kiểm tra toàn vẹn Runtime (khóa Online nếu bị chỉnh sửa) và Giấy chứng nhận tác quyền bí mật (`Ctrl+Shift+Alt+K`) 7 ngôn ngữ. |
| **Core** | [`LocalizationManager.cs`](Assets/Game/Scripts/Core/LocalizationManager.cs) | Từ điển đa ngôn ngữ **7 thứ tiếng** (mặc định Tiếng Anh `EN`, hỗ trợ `VI, FR, ES, JA, KO, ZH`) kèm bộ nạp font dự phòng CJK tự động. |
| **Core** | [`MatchStats.cs`](Assets/Game/Scripts/Core/MatchStats.cs) | Cấu trúc lưu trữ và đóng gói (`Pack`/`Unpack`) 29 chỉ số thống kê theo từng ván và toàn trận. |
| **Physics** | [`BallController.cs`](Assets/Game/Scripts/Physics/BallController.cs) | Mô phỏng chuyển động bi `100Hz`, ma sát trượt/lăn, xoáy 3 trục và giải va chạm băng **Continuous TOI** (`TryComputeCushionToiPosition`, `ComputeCushionBounceImpulseStatic`). |
| **Physics** | [`TableWrapper.cs`](Assets/Game/Scripts/Physics/TableWrapper.cs) | Lưu trữ biên dạng 18 đoạn băng đa giác 2D và thông số hình học mặt bàn. |
| **Physics** | [`ShotExecutor.cs`](Assets/Game/Scripts/Physics/ShotExecutor.cs) | Chuyển đổi `ShotCommand` thành vận tốc tịnh tiến, vận tốc góc xoáy, nhảy bi và Massé (`ComputeInitialCueBallMotion`). |
| **Physics** | [`EightBallPocketPredictor.cs`](Assets/Game/Scripts/Physics/EightBallPocketPredictor.cs) | Tự động dự đoán lỗ gọi bi số 8 và chạy bộ mô phỏng vật lý tất định `SimulateOracleShot` cho **Mắt Thần Tiên Tri**. |
| **Skills** | [`SkillDefinitions.cs`](Assets/Game/Scripts/Skills/SkillDefinitions.cs) | Định nghĩa 12 Tuyệt Kỹ (`SkillId 1..12`), thông số hồi chiêu, thời gian tồn tại bẫy và hàm rút bài tất định `DraftOptions`. |
| **Skills** | [`SkillMatchController.cs`](Assets/Game/Scripts/Skills/SkillMatchController.cs) | Điều phối toàn bộ vòng đời 12 Tuyệt Kỹ trong trận: kích hoạt, đặt bẫy 15s, phanh bi cái bằng phím `F` (`MagneticAnchor`), lồng sét 6 lỗ hút (`MagneticPocket`), Khiên Miễn Phạt (`AegisShield`) và đồng bộ mạng. |
| **Skills** | [`SkillFx.cs`](Assets/Game/Scripts/Skills/SkillFx.cs) | Thư viện dựng VFX thủ tục tích hợp bộ đệm `sharedMeshCache` và `ProceduralMeshOwner` chống rò rỉ bộ nhớ Mesh. |
| **Skills** | [`SkillHudUI.cs`](Assets/Game/Scripts/Skills/SkillHudUI.cs) | Giao diện thẻ bài Tuyệt Kỹ trong trận, biểu tượng **Thần Nhãn (`OracleEyeEmblem`)** đảo mắt theo hướng ngắm và thanh trạng thái góc nhìn Thiên Nhãn `[Ctrl]`. |
| **Skills** | [`SkillDraftUI.cs`](Assets/Game/Scripts/Skills/SkillDraftUI.cs) & [`SkillLibraryUI.cs`](Assets/Game/Scripts/Skills/SkillLibraryUI.cs) | Giao diện rút chọn 1 trong 3 thẻ bài đầu trận và Thư viện tra cứu chi tiết 12 Tuyệt Kỹ tại Sảnh chờ. |
| **Rules** | [`Wpa8BallRuleEngine.cs`](Assets/Game/Scripts/Rules/Wpa8BallRuleEngine.cs) | Bộ xử lý luật Bida 8 Bi quốc tế WPA (Phá bi, Bàn mở, Phân nhóm, Lỗi `"ĐÁNH SAI BI MỤC TIÊU"`, Gọi lỗ bi 8, Thắng/Thua). |
| **Match** | [`MatchStateManager.cs`](Assets/Game/Scripts/Match/MatchStateManager.cs) & [`TurnManager.cs`](Assets/Game/Scripts/Match/TurnManager.cs) | Máy trạng thái trung tâm điều phối trận đấu, đếm giờ ngay từ pha Đặt Bi Cái và xử thua AFK 3 lượt liên tiếp. |
| **Camera** | [`CameraDirector.cs`](Assets/Game/Scripts/Camera/CameraDirector.cs) | Quản lý 9 trạng thái camera, bao gồm góc ngắm Xa/Gần (`[V]`), góc nhìn trong miệng lỗ bi 8 (`PocketCloseup`) và góc nhìn **Thiên Nhãn (`[Ctrl]` — `OracleOverhead`)**. |
| **Network** | [`NetworkManager.cs`](Assets/Game/Scripts/Network/NetworkManager.cs) | Quản lý kết nối Photon Cloud, kiểm tra mạng `HasInternet`, enum `NetworkAlertReason` và thu hồi kết nối nhàn rỗi `DisconnectIfIdle`. |
| **Network** | [`NetworkConstants.cs`](Assets/Game/Scripts/Network/NetworkConstants.cs) & [`NetworkMatchManager.cs`](Assets/Game/Scripts/Network/NetworkMatchManager.cs) | Quản lý 29 mã sự kiện Photon (`EventCode 101..129`) đồng bộ cú đánh, trạng thái 16 bi, thống kê trận đấu và 12 Tuyệt Kỹ. |
| **Network** | [`OnlineVoiceChatManager.cs`](Assets/Game/Scripts/Network/OnlineVoiceChatManager.cs) | Hệ thống đàm thoại **Photon Voice 2** (`PunVoiceClient`, `Recorder` Opus `48 kHz / 64 kbps / 20 ms`, `WebRtcAudioDsp` AEC3/NS/AGC/VAD, `MicAmplifier`, `Speaker` 2D, tự giải phóng CCU Voice). |
| **UI** | [`BrandLogoUI.cs`](Assets/Game/Scripts/UI/BrandLogoUI.cs), [`AgeRatingBadgeUI.cs`](Assets/Game/Scripts/UI/AgeRatingBadgeUI.cs) & [`SupportDonateUI.cs`](Assets/Game/Scripts/UI/SupportDonateUI.cs) | Hiển thị Logo 3D mẫu 2A theo ngôn ngữ, huy hiệu phân loại độ tuổi `12+` và nút/hộp thoại Ủng Hộ Tác Giả (VietQR Vietcombank + PayPal) 7 ngôn ngữ. |
| **UI** | [`NetworkStatusIndicatorUI.cs`](Assets/Game/Scripts/UI/NetworkStatusIndicatorUI.cs) | Huy hiệu hiển thị Ping (ms) & FPS thời gian thực trực tiếp trên `GameplayCanvas` góc trên-trái. |
| **UI** | [`LobbyUIController.cs`](Assets/Game/Scripts/UI/LobbyUIController.cs) & [`OnlineRoomUI.cs`](Assets/Game/Scripts/UI/OnlineRoomUI.cs) | Điều khiển Sảnh chính, bộ đếm 20s nhả CCU, hộp thoại `NetworkAlertModal` (Mất mạng / Timeout 10s / Đầy 20 CCU `MaxCcuReached`) và bảng `CreditsModal`. |
| **UI** | [`OptionCarouselUI.cs`](Assets/Game/Scripts/UI/OptionCarouselUI.cs) & [`SettingsUI.cs`](Assets/Game/Scripts/UI/SettingsUI.cs) | Thanh chọn vòng lặp tùy chỉnh Đồ họa HDRP, Chế độ cửa sổ, Độ phân giải và âm lượng Mic/Loa ngay ở Sảnh và trong trận. |
| **Editor** | [`BuildScript.cs`](Assets/Game/Scripts/Editor/BuildScript.cs) | Kịch bản xuất bản **IL2CPP Master + Incremental GC** tự kiểm tra `AppIdRealtime` & `AppIdVoice`, đồng bộ tên `Cue Clash 3D` (`Cue_Clash_3D.exe`), tách riêng 2 lệnh build **Public (`itch.io`)** và **Bảo Vệ Đồ Án (`Game_Build_Baove_Demo`)**, tự dọn file tên cũ/thư mục thừa và sinh `CREDITS_AND_LICENSES.txt`. |

---

## 6.3. Bộ Câu Hỏi & Trả Lời Mẫu Khi Bảo Vệ Đồ Án Tốt Nghiệp Trước Hội Đồng

### Câu hỏi 1: Tại sao em không dùng hoàn toàn vật lý mặc định của Unity (PhysX MeshCollider) cho bàn Bida mà phải xây dựng hệ thống đa giác băng 2D (`TableWrapper`), ma sát kép và giải phương trình Thời điểm va chạm liên tục (Continuous TOI) trong `BallController`?
- **Trả lời**:
  - Vật lý mặc định của Unity (`Rigidbody` + `MeshCollider`) chỉ hỗ trợ một hệ số ma sát động duy nhất và không mô phỏng được sự chuyển tiếp từ **Ma sát trượt (`Mu_Slide = 0.20`)** sang **Ma sát lăn (`Mu_Roll = 0.015`)** tại điểm tiếp xúc đáy bi. Nếu dùng mặc định, bi cái sẽ không thể thực hiện được kỹ thuật **Trô (Backspin — giật lùi lại sau va chạm)** hoặc **Cu-lê (Topspin — chạy đuổi theo sau va chạm)**.
  - Hơn nữa, nếu chỉ cập nhật vị trí rời rạc theo từng bước `dt = 0.01s` rồi đẩy bi ra khỏi băng khi phát hiện chồng lấp, điểm nảy trên mặt băng sẽ bị dịch đi một đoạn phụ thuộc vào tốc độ đánh (đánh càng mạnh sai số càng lớn khi bắn a-băng). Do đó, em đã xây dựng thuật toán giải phương trình bậc 2 tìm **Thời điểm va chạm liên tục (`TryComputeCushionToiPosition`)** để đưa tâm bi về đúng vị trí cách mặt băng `1` bán kính tại thời điểm chạm `tHit`, áp dụng xung lượng 3D có ma sát Coulomb tại mũi băng (`ComputeCushionBounceImpulseStatic`), rồi cho bi di chuyển tiếp phần thời gian `dt - tHit`. Đồng thời em tách riêng phản hồi `OnCollisionEnter`/`OnCollisionStay` và bổ sung ma sát trượt sát thành băng (`ApplyRailSlidingDragIfTouching`) để khi bi lăn rất nhẹ sát băng sẽ giảm tốc và dừng tự nhiên giống thực tế, không bao giờ lăn mãi không dừng.

### Câu hỏi 2: Làm thế nào tuyệt kỹ "Mắt Thần Tiên Tri" (`OracleSight #07`) có thể vẽ trước đường đi của bi cái bật 5 băng và đường bi mục tiêu chạy vào lỗ khớp 100% với thực tế sau khi bắn, kể cả khi người chơi dùng áp-phê hoặc đánh a-băng lực mạnh?
- **Trả lời**:
  - Thay vì dùng phép lấy đối xứng gương hình học đơn giản (vốn bỏ qua ma sát trượt/lăn, độ xoáy áp-phê và hiệu ứng ăn băng Spin Throw), em xây dựng bộ mô phỏng vật lý tất định **`EightBallPocketPredictor.SimulateOracleShot`**.
  - Mỗi khung hình khi người chơi đang ngắm và bật Mắt Thần, hệ thống tạo bản sao trạng thái của 16 viên bi, lấy đúng vận tốc đầu `v0` và vận tốc góc `w0` từ `ShotExecutor.ComputeInitialCueBallMotion` (theo đúng lực kéo cơ và tâm áp-phê hiện tại), rồi chạy vòng lặp mô phỏng từng bước `dt = 0.01s` kết hợp **chia bước con động chống xuyên thấu (`2..6` substeps, mỗi bước `≤ 0.45R`)**, đồng bộ cả lực hút **Bẫy Trọng Trường (`GravityWell`)**, hệ số ma sát kỹ năng và ma sát sát băng bằng **chính các hàm toán học va chạm TOI và phản xạ băng dùng chung với `BallController`**.
  - Để đảm bảo người chơi không bị đánh hụt khi thấy dấu hiệu "vào lỗ", hệ thống còn chạy phép kiểm chứng nhiễu chặt (`±0.25°` góc, `±3%` lực, `92%` vùng bắt lỗ) và tách biệt rõ **3 trạng thái Pháp Trận miệng lỗ**: **Xanh Ngọc – Hoàng Kim** (chắc chắn 100%), **Cam Hổ Phách thuần** (mỏng mép có nguy cơ trượt), và **Đỏ Tươi Nhấp Nháy (`#FF0F0A`)** cảnh báo chết bi cái hiển thị **đồng thời** ngay cả khi bi mục tiêu cũng rơi lỗ.

### Câu hỏi 3: Trong chế độ Đấu Tuyệt Kỹ Online, tuyệt kỹ "Phanh Từ Trường" (`MagneticAnchor #06`) cho phép người chơi bấm phím `F` lần 2 bất kỳ lúc nào khi bi cái đang lăn để phanh đứng tại chỗ. Em làm sao để 2 máy tính qua mạng Internet dừng bi cái ở cùng một tọa độ chính xác mà không bị lệch do độ trễ mạng (Latency)?
- **Trả lời**:
  - Khi người chơi đang giữ lượt đánh bấm phím `F` lần 2 trong lúc bi cái đang lăn, máy của người đánh thực thi hàm `TriggerAnchorBrake(cueBall)` khóa vận tốc bi cái về `0` ngay tại tọa độ hiện tại `stopPos = cueBall.transform.position`.
  - Đồng thời, máy đó gửi ngay sự kiện mạng tin cậy `EVENT_SKILL_MANUAL_STOP (EventCode 126)` đính kèm chính xác véc-tơ tọa độ `stopPos` sang máy đối thủ.
  - Khi máy đối thủ nhận được gói tin `EventCode 126`, hàm `NotifyCueBallManualStop(stopPos)` không chỉ dừng bi cái mà còn dịch chuyển tâm bi cái về đúng tọa độ `stopPos` của máy người đánh rồi phát hiệu ứng lồng phanh từ trường tại đó. Nhờ truyền tọa độ dừng xác định (`Deterministic Stop Coordinate`), cả hai máy luôn có vị trí bi cái giống hệt nhau tới từng milimét.

### Câu hỏi 4: Trong chế độ Đấu Online qua Photon, hai máy tính có tốc độ khung hình (FPS) và CPU khác nhau có thể tính toán vật lý lệch nhau một vài milimet. Em giải quyết vấn đề lệch vị trí bi (Desync) giữa hai máy như thế nào?
- **Trả lời**:
  - Em áp dụng cơ chế **Hybrid Command + Post-Shot Snapshot Reconciliation** trong `NetworkMatchManager`:
    1. Khi người chơi đến lượt đánh thả cơ, máy đó gửi gói tin `ShotCommand` (`EVENT_SHOT_COMMAND = 101`) sang máy đối thủ để cả hai máy cùng chạy mô phỏng vật lý ngay lập tức mà không bị trễ hình.
    2. Sau khi toàn bộ 16 bi dừng hẳn, hệ thống đóng gói tọa độ `(x, y, z)` và trạng thái rơi lỗ của cả 16 viên bi (`BallState[16]`) gửi qua `EVENT_BALLS_SYNC (Code 102)` cùng kết quả chấm luật `EVENT_TURN_RESULT (Code 103)` và thống kê `EVENT_STATS_SYNC (Code 107)`.
    3. Máy đối thủ áp dụng bản chụp này trước khi bắt đầu lượt mới, nhờ đó hai máy luôn đồng bộ 100% trạng thái mặt bàn sau mỗi lượt cơ và chỉ tốn vài trăm byte băng thông mỗi lượt.

### Câu hỏi 5: Trí tuệ nhân tạo (AI) trong game làm thế nào để biết chọn viên bi nào dễ ăn nhất và làm sao để điều bi cái cho viên bi tiếp theo?
- **Trả lời**:
  - Hệ thống AI được thiết kế theo mô hình **Utility-Based AI** gồm 4 bước:
    1. **Quét ứng viên & Tính lực chuẩn vật lý (`ShotCandidateGenerator`)**: Với mỗi viên bi hợp lệ của AI và mỗi lỗ trong 6 lỗ, AI tính tọa độ quả cầu **Ghost Ball**, dùng `PathClearanceChecker` kiểm tra hành lang thông thoáng và tính lực tối ưu theo mô hình vật lý 2 pha trượt–lăn (`ComputeRequiredPotPower`, tính đủ góc cắt `cos(cut)`, độ xoáy trô và suy hao lệch tâm `offsetSpeedLoss`) để không bao giờ đánh thiếu lực.
    2. **Chấm điểm lợi ích (`UtilityEvaluator` & `PositionPlayPredictor`)**: Với mỗi đường ăn hợp lệ, AI thử nhiều mức lực và độ xoáy áp-phê khác nhau, tính điểm dựa trên: độ thẳng của góc cắt (`Cos(CutAngle)`), khoảng cách ngắn, độ rộng cửa lỗ, khả năng bi cái sau khi tách hướng sẽ dừng ở vị trí nhìn thấy viên bi tiếp theo, và trừ điểm nặng nếu đường chạy của bi cái có nguy cơ rơi xuống lỗ (Scratch).
    3. **Xử lý tình huống khó (`SolveCushionBouncePoint`, `KickShotPlanner`, `GenerateFallbackShot` & `SafetyShotGenerator`)**: Sử dụng bộ giải điểm nảy băng vật lý **4 vòng lặp** cho cả Bank Shot lẫn Kick Shot; khi không có đường ăn lỗ rõ ràng, AI ưu tiên đánh chạm trực tiếp bi hợp lệ ở lực vừa phải (`0.34–0.56`) hoặc đánh an toàn trước khi dùng Kick Shot 1 băng khi bị che khuất hoàn toàn.
    4. **Phân cấp độ khó (`AIDifficulty`)**: Áp dụng sai số góc ngắm và lực đánh theo phân phối chuẩn tương ứng với 3 mức Dễ / Trung Bình / Khó.

### Câu hỏi 6: Gói miễn phí của Photon PUN 2 giới hạn tối đa 20 người kết nối đồng thời (20 CCU), và khi phát hành thực tế sẽ có trường hợp người chơi mất kết nối Internet hoặc máy chủ đầy. Em đã xử lý bài toán này như thế nào?
- **Trả lời**:
  - Em thiết kế cơ chế **No-Internet Guard** kết hợp **Smart CCU Release** trong `NetworkManager`, `LobbyUIController` và `OnlineRoomUI`:
    1. ** Tách biệt hoàn toàn Offline và Online**: Khi người chơi mất mạng (`!NetworkManager.HasInternet`), chế độ Đấu AI và Tập luyện vẫn hoạt động bình thường; nếu bấm vào Đấu Online hoặc Đấu Tuyệt Kỹ sẽ có hộp thoại cảnh báo tiếng Việt (và 6 ngôn ngữ khác) chặn ngay tại cửa Sảnh kèm đồng hồ canh lỗi kết nối 10 giây, không bao giờ làm treo giao diện.
    2. **Thu hồi slot CCU nhàn rỗi tự động**: Thay vì giữ kết nối Photon ngầm khi người chơi đang đấu với AI hoặc treo máy ở Sảnh, game tự động gọi `DisconnectIfIdle` ngắt kết nối Photon ngay lập tức (`0 giây`) khi vào trận Offline và sau `20 giây` nếu đóng bảng Online ở Menu chính, giúp 20 CCU chỉ phục vụ đúng 10 cặp đấu trực tuyến thực tế (phục vụ được hàng trăm người mở game cùng lúc).
    3. **Xử lý người chơi thứ 21 (`DisconnectCause.MaxCcuReached`)**: Khi cả 20/20 slot đang thi đấu thực sự, hệ thống bắt mã `MaxCcuReached` từ Photon và hiển thị hộp thoại thông báo thân thiện màu Vàng Hổ Phách mời người chơi đấu tạm với AI hoặc bấm **Thử lại** sau ít phút.

### Câu hỏi 7: Game sử dụng đồ họa cao cấp HDRP và rất nhiều hiệu ứng Tuyệt Kỹ sinh thủ tục bằng code (`Procedural Mesh`). Em làm thế nào để game vừa không bị rò rỉ bộ nhớ khi chơi lâu, vừa chạy mượt trên các máy laptop chỉ có card đồ họa tích hợp (Onboard)?
- **Trả lời**:
  - **Về tối ưu hiệu năng GPU trên máy cấu hình thấp**: Em xây dựng lớp `DisplayGraphicsSettings` kết hợp `OptionCarouselUI` ngay trong bảng Cài đặt (cả ở Sảnh và trong trận), cho phép chuyển đổi tức thời giữa 3 profile HDRP (`Thấp — Performant`, `Trung bình — Balanced`, `Cao — High Fidelity`), chế độ Toàn màn hình / Cửa sổ và hạ độ phân giải kết xuất động theo màn hình thực tế; đồng thời ở Sảnh chờ `GameplayInitializer` tự động tắt mô phỏng vật lý `100Hz` của 16 viên bi để giải phóng CPU.
  - **Về chống rò rỉ bộ nhớ & tối ưu GC (`Incremental GC` + `Zero Mesh Leak`)**: Trong Unity, đối tượng `new Mesh()` nằm trên vùng nhớ Native C++ nên không được Garbage Collector của C# tự thu gom khi `Destroy(gameObject)`. Trong `SkillFx`, em lưu các lưới hình học chuẩn (`RingMesh`, `DiscMesh`, `QuadMesh`) vào bộ đệm tĩnh `sharedMeshCache` để dùng chung vĩnh viễn, còn các lưới biến thiên ngẫu nhiên (như khối băng `IceWall`) được gắn component `ProceduralMeshOwner` tự động gọi `Destroy(mesh)` trong hàm `OnDestroy()`, đồng thời bật **Incremental GC**, khử cấp phát rác trên hot-path, dọn `53.7 MB` demo SDK thừa và cache toàn bộ các Singleton Runtime (`O(1)`) thay cho `FindObjectOfType`.

### Câu hỏi 8: Em đã xây dựng hệ thống Đàm thoại Giọng nói (Mic & Loa) trong trận đấu trực tuyến như thế nào để giọng nói vừa rõ nét, không bị vọng tiếng nhạc/loa và không làm ảnh hưởng đến băng thông trận đấu?
- **Trả lời**:
  - Thay vì tự gửi dữ liệu âm thanh thô qua kênh sự kiện PUN (dễ nghẽn gói tin vật lý và dễ bị vọng tiếng quạt/loa), em tích hợp bộ SDK chuẩn công nghiệp **Photon Voice 2 (v2.65)** trong `OnlineVoiceChatManager`:
    1. **Tách luồng mạng riêng biệt (`PunVoiceClient`)**: Âm thanh chạy trên một phòng Voice độc lập (`{RoomName}_voice_`) tách khỏi luồng đồng bộ bi PUN 2, tự động nối cùng khu vực `asia` khi vào trận và tự động gọi `Disconnect()` trả lại slot CCU Voice khi người chơi rời phòng.
    2. **Chất lượng âm thanh chuẩn Discord (`Opus 48 kHz / 64 kbps / 20 ms`)**: Thu âm bằng thư viện Windows WASAPI gốc (`AudioIn.dll` — có cơ chế dự phòng `Unity Mic`) và nén bằng **Opus v1.6.1** (`opus_egpv.dll`) vừa đạt độ trong trẻo fullband 48 kHz, độ trễ chỉ 20 ms, vừa tiết kiệm băng thông tối đa (~8 KB/giây).
    3. **Xử lý tín hiệu WebRTC Audio DSP (`webrtc-audio.dll`)**: Bật trọn bộ **AEC3** (lấy tín hiệu đầu ra từ `AudioOutCapture` gắn trên `AudioListener` — tự động gắn lại khi chuyển cảnh Lobby ↔ Gameplay — để triệt tiêu hoàn toàn tiếng vọng loa và nhạc nền), lọc thông cao **HighPass**, lọc tiếng ồn quạt/phím **NoiseSuppression (High)**, tự cân bằng âm lượng có **AGC + Limiter (`-3 dBFS`)** chống vỡ tiếng và nhận diện giọng nói **VAD (`Moderate`)**.

### Câu hỏi 9: Khi công bố sản phẩm lên nền tảng `itch.io`, làm thế nào em vừa bảo vệ mã nguồn/bản quyền đồ án chống đạo nhái, vừa đảm bảo buổi bảo vệ trước hội đồng không bị đầy 20 CCU nếu game có đông người chơi cùng lúc?
- **Trả lời**:
  - **Bảo vệ bản quyền & chống đạo nhái 3 lớp**:
    1. **Biên dịch mã máy Native C++ (`IL2CPP Master`)**: Toàn bộ C# được biên dịch mức tối ưu cao nhất thành thư viện nhị phân `GameAssembly.dll` (không còn `Assembly-CSharp.dll` dạng IL) khiến các công cụ dịch ngược như `dnSpy`/`ILSpy` không thể đọc được mã nguồn, kết hợp `Assets/Game/link.xml` bảo toàn phản chiếu cho Photon PUN 2 & Voice 2.
    2. **Mã hóa Metadata & Kiểm tra toàn vẹn (`AuthorCopyrightGuard`)**: Thông tin tác giả (**Lê Vũ Kiệt — MSSV 1150080100 — Trường ĐH Tài nguyên và Môi trường TP.HCM** — sản phẩm `Cue Clash 3D`, vân tay `SHA-256: 36B12126...`) được mã hóa XOR+Salt; khi khởi động game tự đối chiếu `companyName`, `productName` và chữ ký ảnh logo `brand_logo_vi`/`intl` — nếu bị sửa/đổi tên trái phép sẽ tự khóa Online PvP.
    3. **Giấy Chứng Nhận Tác Quyền Bí Mật (`Ctrl + Shift + Alt + K`)**: Cho phép bật trực tiếp chứng nhận chính chủ (7 ngôn ngữ) ngay trong file `Cue_Clash_3D.exe` trước hội đồng.
  - **Chiến lược tách 2 môi trường độc lập (`Staging/Defense` vs `Production/itch.io`)**:
    - Trong `BuildScript.cs`, em cấu hình 2 hồ sơ đóng gói với 2 cặp AppId Photon (PUN + Voice) hoàn toàn tách biệt: bản **Public (`Game_Build\Cue_Clash_3D.exe`)** đã chính thức phát hành tại `https://kietle404274gmailcom.itch.io/cue-clash` và bản **Demo Bảo Vệ (`Game_Build_Baove_Demo\Cue_Clash_3D.exe`)** dùng cặp AppId riêng luôn trống nguyên `20/20` slot CCU (và tự động khôi phục về AppId Public sau khi build xong). Nhờ đó dù bản `itch.io` có đông người chơi cùng lúc thì phần trình diễn trực tiếp trước hội đồng vẫn đảm bảo kết nối 100%.

---
*Tài liệu được biên soạn đầy đủ và đồng bộ 100% với mã nguồn thực tế phiên bản phát hành `v1.0.0` (IL2CPP Master + Incremental GC + Photon Voice 2 — `Cue_Clash_3D.exe`, cập nhật `03/12/2026`) của dự án **Cơ Thủ Đại Chiến (Cue Clash 3D)**.*
