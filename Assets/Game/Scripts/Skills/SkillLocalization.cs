using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Core;

namespace Game.Billiards.Skills
{
    /// <summary>
    /// Bộ từ điển đa ngôn ngữ (7 thứ tiếng: VI, EN, FR, ES, JA, KO, ZH) cho toàn bộ chế độ Đấu Tuyệt Kỹ:
    /// - Sảnh, Phòng chờ, Popup báo sai chế độ phòng, Màn hình tải trận
    /// - Thư viện 12 lá bài, Màn hình rút bài đầu mỗi ván, Màn hình đối đầu
    /// - Khung HUD bên phải, Chip trạng thái, Pha bày bẫy, Hướng dẫn đặt chiêu
    /// - Lớp phủ dịch trực tiếp nội dung trên 12 lá bài khi chuyển sang ngôn ngữ ngoài tiếng Việt.
    /// </summary>
    public static class SkillLocalization
    {
        private static int Lang => Mathf.Clamp(LocalizationManager.CurrentLanguageIndex, 0, 6);

        private static readonly Dictionary<string, string[]> uiTable = new Dictionary<string, string[]>
        {
            // Sảnh & Phòng chờ
            { "skill_mode_btn", new[] {
                "ĐẤU TUYỆT KỸ", "SKILL DUEL", "DUEL DE COMPÉTENCES", "DUELO DE HABILIDADES", "スキル対決", "스킬 대전", "绝技对决"
            }},
            { "skill_online_title", new[] {
                "ĐẤU TUYỆT KỸ (ONLINE 1V1)", "SKILL DUEL (ONLINE 1V1)", "DUEL DE COMPÉTENCES (1V1)", "DUELO DE HABILIDADES (1V1)", "スキル対決 (オンライン 1V1)", "스킬 대전 (온라인 1V1)", "绝技对决 (在线 1V1)"
            }},
            { "skill_info_btn", new[] {
                "THÔNG TIN KỸ NĂNG", "SKILL LIBRARY", "BIBLIOTHÈQUE", "BIBLIOTECA", "スキル図鑑", "스킬 도감", "绝技图鉴"
            }},

            // Popup báo sai chế độ phòng
            { "mismatch_title", new[] {
                "SAI CHẾ ĐỘ PHÒNG ĐẤU!", "WRONG ROOM MODE!", "MAUVAIS MODE DE SALON !", "¡MODO DE SALA INCORRECTO!", "ルームモードが異なります！", "방 모드가 일치하지 않습니다!", "房间模式不匹配！"
            }},
            { "mismatch_skill_in_normal", new[] {
                "Mã phòng [{0}] thuộc chế độ ĐẤU TUYỆT KỸ,\nkhông thể tham gia từ sảnh ĐẤU ONLINE THƯỜNG.",
                "Room [{0}] belongs to SKILL DUEL mode,\ncannot join from the Standard Online lobby.",
                "Le salon [{0}] appartient au mode DUEL DE COMPÉTENCES,\nimpossible de rejoindre depuis le salon Classique.",
                "La sala [{0}] pertenece al modo DUELO DE HABILIDADES,\nno se puede unir desde la sala Clásica.",
                "ルーム [{0}] は「スキル対決」モード専用です。\n通常オンラインロビーからは参加できません。",
                "방 코드 [{0}]번은 [스킬 대전] 전용 방입니다.\n일반 온라인 로비에서는 입장할 수 없습니다.",
                "房间 [{0}] 属于【绝技对决】模式，\n无法从普通在线大厅加入。"
            }},
            { "mismatch_normal_in_skill", new[] {
                "Mã phòng [{0}] thuộc chế độ ĐẤU ONLINE THƯỜNG,\nkhông thể tham gia từ sảnh ĐẤU TUYỆT KỸ.",
                "Room [{0}] belongs to STANDARD ONLINE mode,\ncannot join from the Skill Duel lobby.",
                "Le salon [{0}] appartient au mode CLASSIQUE,\nimpossible de rejoindre depuis le salon Compétences.",
                "La sala [{0}] pertenece al modo CLÁSICO,\nno se puede unir desde la sala de Habilidades.",
                "ルーム [{0}] は「通常オンライン」専用です。\nスキル対決ロビーからは参加できません。",
                "방 코드 [{0}]번은 [일반 온라인] 전용 방입니다.\n스킬 대전 로비에서는 입장할 수 없습니다.",
                "房间 [{0}] 属于【普通在线】模式，\n无法从绝技对决大厅加入。"
            }},
            { "mismatch_hint_go_skill", new[] {
                "Vui lòng quay lại Menu chính và chọn mục [ĐẤU TUYỆT KỸ]!",
                "Please return to the Main Menu and select [SKILL DUEL]!",
                "Veuillez retourner au menu principal et choisir [DUEL DE COMPÉTENCES] !",
                "¡Vuelve al menú principal y selecciona [DUELO DE HABILIDADES]!",
                "メインメニューに戻り「スキル対決」を選択してください！",
                "메인 메뉴로 돌아가 [스킬 대전]을 선택해 주세요!",
                "请返回主菜单并选择【绝技对决】！"
            }},
            { "mismatch_hint_go_normal", new[] {
                "Vui lòng quay lại Menu chính và chọn mục [ĐẤU ONLINE]!",
                "Please return to the Main Menu and select [PLAY ONLINE]!",
                "Veuillez retourner au menu principal et choisir [JOUER EN LIGNE] !",
                "¡Vuelve al menú principal y selecciona [JUGAR EN LÍNEA]!",
                "メインメニューに戻り「オンライン対戦」を選択してください！",
                "메인 메뉴로 돌아가 [온라인 대전]을 선택해 주세요!",
                "请返回主菜单并选择【在线对战】！"
            }},
            { "mismatch_btn_ok", new[] {
                "ĐÃ HIỂU [ENTER / ESC]", "GOT IT [ENTER / ESC]", "COMPRIS [ENTRÉE / ÉCHAP]", "ENTENDIDO [ENTER / ESC]", "了解 [ENTER / ESC]", "확인 [ENTER / ESC]", "知道了 [ENTER / ESC]"
            }},

            // Màn hình tải trận Tuyệt Kỹ
            { "loading_skill_title", new[] {
                "ĐẤU TUYỆT KỸ 1v1", "SKILL DUEL 1v1", "DUEL DE COMPÉTENCES 1v1", "DUELO DE HABILIDADES 1v1", "スキル対決 1v1", "스킬 대전 1v1", "绝技对决 1v1"
            }},
            { "loading_skill_hint", new[] {
                "Đang triệu hồi bàn đấu và chuẩn bị 12 lá bài Tuyệt Kỹ...",
                "Summoning the arena and preparing the 12 Skill Cards...",
                "Invocation de la table et préparation des 12 cartes de compétence...",
                "Preparando la mesa y barajando las 12 cartas de habilidad...",
                "アリーナを召喚し、12枚のスキルカードを準備中...",
                "경기장을 소환하고 12장의 스킬 카드를 준비하는 중...",
                "正在召唤球台并准备12张绝技卡牌..."
            }},

            // Thư viện lá bài
            { "lib_title", new[] {
                "THƯ VIỆN TUYỆT KỸ", "SKILL LIBRARY", "BIBLIOTHÈQUE DE COMPÉTENCES", "BIBLIOTECA DE HABILIDADES", "スキル図鑑", "스킬 도감", "绝技图鉴"
            }},
            { "lib_sub", new[] {
                "Click vào lá bài để phóng to đọc chi tiết", "Click a card to zoom in and read details", "Cliquez sur une carte pour l'agrandir", "Haz clic en una carta para ampliarla", "カードをクリックして詳細を拡大表示", "카드를 클릭하면 크게 확대하여 볼 수 있습니다", "点击卡牌放大查看详细说明"
            }},
            { "lib_tab_all", new[] {
                "TẤT CẢ", "ALL CARDS", "TOUTES", "TODAS", "すべて", "전체", "全部"
            }},
            { "lib_tab_own", new[] {
                "DÙNG TRONG LƯỢT", "OWN TURN", "PENDANT LE TOUR", "EN TU TURNO", "自分ターン中", "내 턴 사용", "回合内使用"
            }},
            { "lib_tab_trap", new[] {
                "BÀY BẪY CUỐI LƯỢT", "END-OF-TURN TRAP", "PIÈGE FIN DE TOUR", "TRAMPA FIN DE TURNO", "ターン終了時罠", "턴 종료 함정", "回合结束设伏"
            }},
            { "lib_close", new[] {
                "ĐÓNG", "CLOSE", "FERMER", "CERRAR", "閉じる", "닫기", "关闭"
            }},
            { "lib_zoom_hint", new[] {
                "Click ra ngoài hoặc ESC để đóng • Phím mũi tên < > để chuyển lá",
                "Click outside or press ESC to close • Arrow keys < > to switch card",
                "Cliquez dehors ou ÉCHAP pour fermer • Flèches < > pour changer",
                "Clic fuera o ESC para cerrar • Flechas < > para cambiar de carta",
                "外側クリックまたはESCで閉じる • 矢印キー < > でカード切替",
                "바깥 클릭 또는 ESC로 닫기 • 방향키 < > 로 카드 이동",
                "点击外部或按 ESC 关闭 • 方向键 < > 切换卡牌"
            }},

            // Màn hình rút bài đầu mỗi ván
            { "draft_title", new[] {
                "CHỌN TUYỆT KỸ VÁN NÀY (1 TRONG 3 LÁ)", "DRAFT YOUR SKILL FOR THIS RACK (PICK 1 OF 3)", "CHOISISSEZ VOTRE COMPÉTENCE (1 SUR 3)", "ELIGE TU HABILIDAD DE LA PARTIDA (1 DE 3)", "このラックのスキルを選択 (3枚から1枚)", "이번 세트 스킬 카드 선택 (3장 중 1장)", "选择本局绝技卡牌（三选一）"
            }},
            { "draft_dealing", new[] {
                "Đang rút bài định mệnh...", "Drawing destiny cards...", "Tirage des cartes du destin...", "Robando cartas del destino...", "運命のカードをドロー中...", "운명의 카드를 뽑는 중...", "正在抽取命运卡牌..."
            }},
            { "draft_timer", new[] {
                "Thời gian chọn: {0}s", "Time remaining: {0}s", "Temps restant : {0}s", "Tiempo restante: {0}s", "選択残り時間: {0}秒", "선택 남은 시간: {0}초", "选择剩余时间：{0}秒"
            }},
            { "draft_selected_tag", new[] {
                "[{0}] ĐANG CHỌN", "[{0}] SELECTED", "[{0}] SÉLECTIONNÉ", "[{0}] SELECCIONADA", "[{0}] 選択中", "[{0}] 선택됨", "[{0}] 已选中"
            }},
            { "draft_lock_btn", new[] {
                "KHÓA TUYỆT KỸ [SPACE]", "LOCK IN SKILL [SPACE]", "VERROUILLER [ESPACE]", "FIJAR HABILIDAD [ESPACIO]", "スキル確定 [SPACE]", "스킬 확정 [SPACE]", "锁定绝技 [SPACE]"
            }},
            { "draft_locked_waiting", new[] {
                "Đã khóa Tuyệt Kỹ • Đang chờ đối thủ chọn...", "Skill locked • Waiting for opponent...", "Compétence verrouillée • En attente de l'adversaire...", "Habilidad fijada • Esperando al rival...", "スキル確定済み • 相手の選択を待っています...", "스킬 확정 완료 • 상대방의 선택을 기다리는 중...", "已锁定绝技 • 等待对手选择..."
            }},
            { "draft_opp_locked", new[] {
                "● ĐỐI THỦ: ĐÃ KHÓA TUYỆT KỸ", "● OPPONENT: SKILL LOCKED", "● ADVERSAIRE : VERROUILLÉ", "● RIVAL: HABILIDAD FIJADA", "● 相手: スキル確定済み", "● 상대방: 스킬 확정 완료", "● 对手：已锁定绝技"
            }},
            { "draft_opp_picking", new[] {
                "○ Đối thủ đang chọn...", "○ Opponent is choosing...", "○ L'adversaire choisit...", "○ El rival está eligiendo...", "○ 相手が選択中...", "○ 상대방이 선택하는 중...", "○ 对手正在选择..."
            }},
            { "draft_faceoff_title", new[] {
                "ĐỐI ĐẦU TUYỆT KỸ", "SKILL FACE-OFF", "DUEL DE COMPÉTENCES", "CARA A CARA DE HABILIDADES", "スキル対決開幕", "스킬 맞대결", "绝技正面对决"
            }},

            // Khung HUD & Trạng thái
            { "hud_slot_header", new[] {
                "[F] TUYỆT KỸ", "[F] SKILL", "[F] COMPÉTENCE", "[F] HABILIDAD", "[F] スキル", "[F] 스킬", "[F] 绝技"
            }},
            { "hud_state_ready", new[] {
                "SẴN SÀNG", "READY", "PRÊT", "LISTO", "発動可能", "사용 가능", "准备就绪"
            }},
            { "hud_state_active", new[] {
                "ĐANG HOẠT ĐỘNG", "ACTIVE", "ACTIF", "ACTIVO", "発動中", "작동 중", "生效中"
            }},
            { "hud_state_brake_now", new[] {
                "[F] BẤM PHANH NGAY", "[F] BRAKE NOW!", "[F] FREINER !", "¡[F] FRENAR YA!", "[F] 急停止発動", "[F] 즉시 급제동", "[F] 立即急停"
            }},
            { "hud_tactical_anchor_aim", new[] {
                "[F] PHANH KHẨN CẤP : DỪNG ĐỨNG TỨC THÌ KHI CHẠM BI MỤC TIÊU  •  HOẶC ẤN [F] LÚC BI ĐANG LĂN!",
                "[F] EMERGENCY BRAKE : STOPS DEAD ON FIRST BALL IMPACT  •  OR PRESS [F] MID-ROLL!",
                "[F] FREIN D'URGENCE : ARRÊT NET AU CONTACT  •  OU APPUYEZ SUR [F] EN ROULANT !",
                "[F] FRENO DE EMERGENCIA : PARADA EN SECO AL IMPACTO  •  ¡O PULSA [F] EN MARCHA!",
                "[F] 緊急電磁ブレーキ：第一球衝突時に即座に停止 • または転がり中に [F] で急停止！",
                "[F] 긴급 전자기 브레이크 : 목적구 충돌 즉시 정지 • 또는 구르는 도중 [F] 급제동!",
                "[F] 紧急电磁急停：触碰目标球瞬间立即定住 • 或在滚动中按 [F] 急停！"
            }},
            { "hud_tactical_anchor_aim_manual", new[] {
                "[F] PHANH TỪ TRƯỜNG ĐÃ NẠP : ĐÁNH CƠ RỒI NHẤN [F] LẦN NỮA KHI BI CÁI ĐANG LĂN ĐỂ PHANH ĐỨNG TẠI CHỖ!",
                "[F] MAGNETIC BRAKE ARMED : SHOOT, THEN PRESS [F] AGAIN MID-ROLL TO STOP THE CUE BALL DEAD!",
                "[F] FREIN MAGNÉTIQUE ARMÉ : TIREZ, PUIS APPUYEZ À NOUVEAU SUR [F] EN ROULANT POUR L'ARRÊTER !",
                "[F] FRENO MAGNÉTICO LISTO : TIRA Y PULSA [F] OTRA VEZ EN MARCHA PARA DETENER LA BLANCA!",
                "[F] 電磁ブレーキ装填：ショット後、転がり中に再度 [F] で手球をその場で急停止！",
                "[F] 자기장 브레이크 장전 : 샷 후 구르는 도중 [F]를 다시 눌러 수구를 즉시 정지!",
                "[F] 电磁急停已就绪：击球后，在母球滚动时再按 [F] 原地急停！"
            }},
            { "hud_oracle_eye_title", new[] {
                "MẮT THẦN TIÊN TRI", "ORACLE SIGHT", "ŒIL DE L'ORACLE", "OJO DEL ORÁCULO", "神眼の予言", "예언의 신안", "先知神眼"
            }},
            { "hud_oracle_eye_ctrl", new[] {
                "[CTRL] THIÊN NHÃN", "[CTRL] HEAVEN'S EYE", "[CTRL] ŒIL CÉLESTE", "[CTRL] OJO CELESTIAL", "[CTRL] 天眼", "[CTRL] 천안", "[CTRL] 天眼"
            }},
            { "hud_oracle_overhead_banner", new[] {
                "THIÊN NHÃN • NHẤN [CTRL] ĐỂ TRỞ LẠI",
                "HEAVEN'S EYE • PRESS [CTRL] TO RETURN",
                "ŒIL CÉLESTE • [CTRL] POUR REVENIR",
                "OJO CELESTIAL • [CTRL] PARA VOLVER",
                "天眼 • [CTRL] で戻る",
                "천안 • [CTRL]로 돌아가기",
                "天眼 • 按 [CTRL] 返回"
            }},
            { "hud_tactical_anchor_roll", new[] {
                "[F] BẤM PHANH KHẨN CẤP NGAY! — KÍCH HOẠT ĐĨA PHANH TỪ TRƯỜNG DỪNG ĐỨNG BI CÁI TỨC THÌ!",
                "[F] PRESS EMERGENCY BRAKE NOW! — LOCK MAGNETIC ROTOR TO STOP CUE BALL INSTANTLY!",
                "[F] FREINEZ MAINTENANT ! — VERROUILLEZ LE DISQUE MAGNÉTIQUE IMMÉDIATEMENT !",
                "¡[F] PULSA FRENO AHORA! — ¡BLOQUEA EL DISCO MAGNÉTICO AL INSTANTE!",
                "[F] 今すぐ緊急ブレーキ発動！ — 電磁ローターをロックして手球を即座に急停止！",
                "[F] 지금 즉시 급제동 발동! — 전자기 디스크를 잠가 수구를 즉시 정지시킵니다!",
                "[F] 立即按下紧急制动！— 锁死电磁刹车盘让母球瞬间定住！"
            }},
            { "hud_tactical_oracle_locked", new[] {
                "MẮT THẦN TIÊN TRI : ĐÃ KHÓA ĐƯỜNG VÀO LỖ BI #{0} (PHẢN XẠ {1} BĂNG CHUẨN VẬT LÝ)",
                "ORACLE SIGHT : POCKET LOCKED FOR BALL #{0} ({1}-CUSHION TRUE PHYSICS PATH)",
                "ŒIL DE L'ORACLE : POCHE VERROUILLÉE BILLE #{0} ({1} BANDES PHYSIQUES)",
                "OJO DEL ORÁCULO : TRONERA FIJADA BOLA #{0} ({1} BANDAS FÍSICAS)",
                "千里眼オラクル：#{0}番ボールのポケット軌道をロック（物理{1}クッション反射）",
                "천리안 예언 : #{0}번 공 포켓 궤적 잠금 완료 ({1}쿠션 물리 반사)",
                "全知天眼：已锁定 #{0} 号球进袋轨迹（{1}库真实物理反射）"
            }},
            { "hud_tactical_oracle_scan_ball", new[] {
                "MẮT THẦN TIÊN TRI : ĐANG QUÉT QUỸ ĐẠO BI #{0} ({1} BĂNG CHUẨN VẬT LÝ) — RÊ CƠ ĐỂ KHÓA LỖ",
                "ORACLE SIGHT : SCANNING BALL #{0} ({1}-CUSHION TRUE PHYSICS) — ADJUST AIM TO LOCK POCKET",
                "ŒIL DE L'ORACLE : SCAN BILLE #{0} ({1} BANDES) — AJUSTEZ POUR VERROUILLER LA POCHE",
                "OJO DEL ORÁCULO : ESCANEANDO BOLA #{0} ({1} BANDAS) — AJUSTA PARA FIJAR TRONERA",
                "千里眼オラクル：#{0}番ボールの軌道を解析中（{1}クッション）— 照準を合わせてポケットをロック",
                "천리안 예언 : #{0}번 공 궤적 스캔 중 ({1}쿠션) — 조준을 조절하여 포켓을 잠그세요",
                "全知天眼：正在扫描 #{0} 号球轨迹（{1}库物理反射）— 微调瞄准以锁定球袋"
            }},
            { "hud_tactical_oracle_scan", new[] {
                "MẮT THẦN TIÊN TRI : ĐANG QUÉT QUỸ ĐẠO PHẢN XẠ 5 BĂNG CHUẨN VẬT LÝ ({0} BĂNG)",
                "ORACLE SIGHT : SCANNING 5-CUSHION TRUE PHYSICS TRAJECTORY ({0} BOUNCES)",
                "ŒIL DE L'ORACLE : SCAN TRAJECTOIRE 5 BANDES PHYSIQUES ({0} REBONDS)",
                "OJO DEL ORÁCULO : ESCANEANDO TRAYECTORIA 5 BANDAS FÍSICAS ({0} REBOTES)",
                "千里眼オラクル：最大5クッション物理反射軌道をスキャン中（{0}クッション）",
                "천리안 예언 : 5쿠션 실제 물리 반사 궤적 스캔 중 ({0}쿠션)",
                "全知天眼：正在扫描5库真实物理反射轨迹（当前{0}库）"
            }},
            { "hud_state_placing", new[] {
                "ĐANG ĐẶT CHIÊU", "PLACING...", "PLACEMENT...", "COLOCANDO...", "配置中...", "배치 중...", "正在放置..."
            }},
            { "hud_state_trap_turns", new[] {
                "BẪY: CÒN {0} LƯỢT", "TRAP: {0}T LEFT", "PIÈGE : {0}T", "TRAMPA: {0}T", "罠: 残り{0}T", "함정: {0}턴 남음", "陷阱：剩{0}回合"
            }},
            { "hud_state_cooldown_turns", new[] {
                "HỒI: {0} LƯỢT", "CD: {0} TURNS", "RECH. : {0}T", "ENFR.: {0}T", "冷却: {0}T", "쿨타임: {0}턴", "冷却：{0}回合"
            }},
            { "hud_state_wait_turn", new[] {
                "CHỜ LƯỢT", "WAIT TURN", "ATTENTE TOUR", "ESPERA TURNO", "ターン待機", "턴 대기", "等待回合"
            }},
            { "hud_state_wait_end", new[] {
                "CUỐI LƯỢT", "END OF TURN", "FIN DE TOUR", "FIN DE TURNO", "ターン終了時", "턴 종료 시", "回合结束可用"
            }},
            { "hud_opp_prefix", new[] {
                "ĐỐI THỦ: ", "OPPONENT: ", "ADVERSAIRE : ", "RIVAL: ", "相手: ", "상대: ", "对手："
            }},
            { "hud_you_prefix", new[] {
                "BẠN: ", "YOU: ", "VOUS : ", "TÚ: ", "あなた: ", "나: ", "你："
            }},
            { "hud_badge_skill", new[] {
                "TUYỆT KỸ KÍCH HOẠT", "SKILL ACTIVATED", "COMPÉTENCE ACTIVÉE", "HABILIDAD ACTIVADA", "スキル発動", "스킬 발동", "绝技发动"
            }},
            { "hud_trap_your_title", new[] {
                "PHA BÀY BẪY ({0}s) — [F] DÙNG [{1}]", "TRAP PHASE ({0}s) — [F] USE [{1}]", "PHASE DE PIÈGE ({0}s) — [F] [{1}]", "FASE DE TRAMPA ({0}s) — [F] [{1}]", "罠設置フェーズ ({0}秒) — [F] [{1}]", "함정 설치 단계 ({0}초) — [F] [{1}]", "设伏阶段 ({0}秒) — [F] 使用 [{1}]"
            }},
            { "hud_trap_your_sub", new[] {
                "Nhấn [SPACE] để bỏ qua và nhường lượt ngay", "Press [SPACE] to skip and pass turn immediately", "Appuyez sur [ESPACE] pour passer", "Pulsa [ESPACIO] para omitir y ceder turno", "[SPACE]キーでスキップしてターンを渡す", "[SPACE] 키를 눌러 건너뛰고 턴 넘기기", "按 [SPACE] 跳过并立即移交回合"
            }},
            { "hud_trap_opp_title", new[] {
                "ĐỐI THỦ ĐANG CÂN NHẮC BÀY BẪY ({0}s)...", "OPPONENT CONSIDERING A TRAP ({0}s)...", "L'ADVERSAIRE PRÉPARE UN PIÈGE ({0}s)...", "EL RIVAL ESTÁ PREPARANDO UNA TRAMPA ({0}s)...", "相手が罠の設置を検討中 ({0}秒)...", "상대방이 함정 설치를 고민 중 ({0}초)...", "对手正在考虑设伏 ({0}秒)..."
            }},
            { "hud_trap_opp_sub", new[] {
                "Đang ở chế độ người xem — Chờ đối thủ quyết định trước khi đến lượt bạn",
                "Spectator mode — Waiting for opponent before your turn starts",
                "Mode spectateur — En attente de l'adversaire avant votre tour",
                "Modo espectador — Esperando al rival antes de tu turno",
                "観戦モード中 — あなたのターンが始まるまでお待ちください",
                "관전 모드 — 내 턴이 시작될 때까지 기다려 주세요",
                "观战模式中 — 请等待对手决定后再开始你的回合"
            }},
            { "hud_place_your_title", new[] {
                "ĐANG SỬ DỤNG [{1}] — CÒN {0}s",
                "USING SKILL [{1}] — {0}s LEFT",
                "COMPÉTENCE [{1}] EN COURS — {0}s",
                "USANDO [{1}] — QUEDAN {0}s",
                "スキル [{1}] 使用中 — 残り {0}秒",
                "스킬 [{1}] 사용 중 — {0}초 남음",
                "正在施放 [{1}] — 剩余 {0}秒"
            }},
            { "hud_place_your_sub", new[] {
                "Click chuột trái lên bàn để đặt • Hết 15s chưa đặt sẽ mất hiệu lực, vào hồi chiêu & chuyển lượt!",
                "Left-click on table to place • If 15s expires, skill loses effect, goes on cooldown & passes turn!",
                "Clic gauche sur la table • Après 15s, compétence annulée, en recharge et tour cédé !",
                "Clic izq. en la mesa • ¡Si pasan 15s, pierde efecto, entra en enfriamiento y cede el turno!",
                "左クリックで配置 • 15秒経過で無効化＆クールダウンに入り相手ターンへ移行！",
                "테이블 좌클릭으로 배치 • 15초 초과 시 무효화 및 쿨타임 적용 후 상대 턴으로 전환!",
                "左键点击球台放置 • 超过15秒未放置将失效、进入冷却并移交回合！"
            }},
            { "hud_place_opp_title", new[] {
                "ĐỐI THỦ ĐANG SỬ DỤNG KỸ NĂNG: [{1}] ({0}s)",
                "OPPONENT IS USING SKILL: [{1}] ({0}s)",
                "L'ADVERSAIRE UTILISE : [{1}] ({0}s)",
                "EL RIVAL ESTÁ USANDO: [{1}] ({0}s)",
                "相手がスキルを使用中: [{1}] ({0}秒)",
                "상대방이 스킬 사용 중: [{1}] ({0}초)",
                "对手正在使用绝技：[{1}] ({0}秒)"
            }},
            { "hud_place_opp_sub", new[] {
                "Bạn đang ở chế độ người xem — Lượt đánh sẽ chuyển về bạn sau khi đối thủ đặt xong (tối đa 15s)",
                "You are in Spectator Mode — Your turn begins once opponent finishes placing (max 15s)",
                "Mode spectateur — Votre tour commencera après le placement adverse (max 15s)",
                "Estás en modo espectador — Tu turno comenzará cuando el rival termine (máx. 15s)",
                "観戦モード中 — 相手の配置完了後にあなたのターンへ切り替わります（最大15秒）",
                "관전 모드 대기 중 — 상대방이 배치를 마치면 내 턴으로 전환됩니다 (최대 15초)",
                "当前处于观战视角 — 对手放置完毕后将切换至你的回合（最多15秒）"
            }},
            { "hud_place_timeout_self", new[] {
                "HẾT 15 GIÂY! [{0}] mất hiệu lực, chuyển sang hồi chiêu ({1} lượt) và nhường lượt cho đối phương!",
                "15s EXPIRED! [{0}] lost effect, entered cooldown ({1}T) and turn passed to opponent!",
                "15s ÉCOULÉES ! [{0}] annulée, en recharge ({1}T) et tour cédé à l'adversaire !",
                "¡15s AGOTADOS! [{0}] perdió efecto, entró en enfriamiento ({1}T) y pasó el turno al rival!",
                "15秒経過！[{0}] は無効化され冷却 ({1}T) に入り、相手ターンへ移行しました！",
                "15초 시간 초과! [{0}] 무효화 및 쿨타임({1}턴) 적용, 상대방에게 턴이 넘어갑니다!",
                "15秒已到！[{0}] 已失效并进入冷却（{1}回合），回合移交对手！"
            }},
            { "hud_place_timeout_opp", new[] {
                "ĐỐI THỦ HẾT 15 GIÂY ĐẶT KỸ NĂNG! [{0}] đã mất hiệu lực & chờ hồi chiêu — ĐẾN LƯỢT CỦA BẠN!",
                "OPPONENT 15s SKILL TIMEOUT! [{0}] lost effect & went on cooldown — IT'S YOUR TURN!",
                "TEMPS ÉCOULÉ POUR L'ADVERSAIRE ! [{0}] annulée — C'EST VOTRE TOUR !",
                "¡TIEMPO AGOTADO DEL RIVAL! [{0}] perdió efecto — ¡ES TU TURNO!",
                "相手のスキル配置15秒時間切れ！[{0}] は無効化されました — あなたのターンです！",
                "상대방 스킬 사용 15초 초과! [{0}] 스킬이 무효화되었습니다 — 당신의 턴입니다!",
                "对手15秒未完成施放！[{0}] 已失效并进入冷却 — 轮到你的回合！"
            }},
            { "hud_mirage_warning", new[] {
                "ĐANG TRÚNG MÀN SƯƠNG ẢO ẢNH — THƯỚC NGẮM TẮT & GIẢM 40% THỜI GIAN LƯỢT",
                "BLINDED BY MIRAGE FOG — AIM GUIDE DISABLED & SHOT CLOCK -40%",
                "BROUILLARD MIRAGE ACTIF — VISEUR DÉSACTIVÉ & TEMPS -40%",
                "NIEBLA ESPEJISMO ACTIVA — GUÍA DESACTIVADA Y TIEMPO -40%",
                "幻影の霧が発動中 — 照準ガイド無効＆制限時間40%短縮",
                "환영 안개 적용 중 — 조준선 비활성화 및 턴 시간 40% 감소",
                "处于幻影迷雾中 — 瞄准线已关闭且回合时间缩短40%"
            }},
            { "hud_banner_sub", new[] {
                "{0} KÍCH HOẠT TUYỆT KỸ!", "{0} ACTIVATED A SKILL!", "{0} A ACTIVÉ UNE COMPÉTENCE !", "¡{0} ACTIVÓ UNA HABILIDAD!", "{0} がスキルを発動！", "{0} 님이 스킬을 발동했습니다!", "{0} 发动了绝技！"
            }},
            { "hud_toast_used", new[] {
                "{0} đã tung chiêu (hồi {1} lượt)", "{0} used skill (CD: {1} turns)", "{0} a utilisé la compétence (Rech. {1}T)", "{0} usó habilidad (Enfr. {1}T)", "{0} がスキルを使用 (冷却 {1}T)", "{0} 스킬 사용 (쿨타임 {1}턴)", "{0} 施放了绝技（冷却 {1} 回合）"
            }},
            { "hud_You", new[] {
                "BẠN", "YOU", "VOUS", "TÚ", "あなた", "나", "你"
            }},
            { "hud_Opponent", new[] {
                "ĐỐI THỦ", "OPPONENT", "ADVERSAIRE", "RIVAL", "相手", "상대방", "对手"
            }},

            // Hướng dẫn đặt chiêu & Thông báo lỗi
            { "hint_pocket_seal", new[] {
                "Rê chuột tới 1 trong 6 lỗ đấu • Click chuột trái để PHONG ẤN • Chuột phải/ESC để hủy",
                "Hover over any of the 6 pockets • Left Click to SEAL • Right Click/ESC to cancel",
                "Survolez une des 6 poches • Clic gauche pour SCELLER • Clic droit/ÉCHAP pour annuler",
                "Apunta a una de las 6 troneras • Clic izq. para SELLAR • Clic der./ESC para cancelar",
                "6つのポケットのいずれかに合わせ • 左クリックで封印 • 右クリック/ESCでキャンセル",
                "6개 포켓 중 하나에 마우스를 올리고 • 좌클릭으로 봉인 • 우클릭/ESC로 취소",
                "将鼠标移至任意球袋 • 左键点击封印 • 右键/ESC 取消"
            }},
            { "hint_swap_first", new[] {
                "Click chọn BẤT KỲ 1 BI MỤC TIÊU (bi bạn hoặc đối thủ) để hoán vị • Chuột phải/ESC để hủy",
                "Left Click ANY OBJECT BALL (yours or opponent's) to swap • Right Click/ESC to cancel",
                "Cliquez sur UNE BILLE (la vôtre ou adverse) à échanger • Clic droit/ÉCHAP pour annuler",
                "Haz clic en CUALQUIER BOLA (tuya o del rival) para intercambiar • Clic der./ESC para cancelar",
                "入れ替えるボール（自分または相手）を1つクリック • 右クリック/ESCでキャンセル",
                "교환할 목적구(내 공 또는 상대 공) 1개를 좌클릭하세요 • 우클릭/ESC로 취소",
                "左键点击任意1颗目标球（己方或对手）进行换位 • 右键/ESC 取消"
            }},
            { "hint_swap_second", new[] {
                "Đã chọn bi #{0} của bạn • Click chọn 1 BI CỦA ĐỐI THỦ để đổi chỗ • Chuột phải/ESC để hủy",
                "Selected your ball #{0} • Left Click 1 OPPONENT BALL to swap • Right Click/ESC to cancel",
                "Votre bille #{0} choisie • Cliquez sur 1 BILLE ADVERSE • Clic droit/ÉCHAP pour annuler",
                "Tu bola #{0} elegida • Haz clic en 1 BOLA DEL RIVAL • Clic der./ESC para cancelar",
                "自分の#{0}番を選択中 • 相手のボールを1つクリックして交換 • 右クリック/ESCでキャンセル",
                "내 #{0}번 공 선택됨 • 교환할 상대방 목적구 1개를 클릭하세요 • 우클릭/ESC로 취소",
                "已选己方 #{0} 号球 • 左键点击1颗对手目标球互换位置 • 右键/ESC 取消"
            }},
            { "hint_swap_second_own", new[] {
                "Đã chọn bi #{0} của đối thủ • Click chọn 1 BI CỦA BẠN để đổi chỗ • Chuột phải/ESC để hủy",
                "Selected opponent ball #{0} • Left Click 1 OF YOUR BALLS to swap • Right Click/ESC to cancel",
                "Bille adverse #{0} choisie • Cliquez sur 1 DE VOS BILLES • Clic droit/ÉCHAP pour annuler",
                "Bola rival #{0} elegida • Haz clic en 1 DE TUS BOLAS • Clic der./ESC para cancelar",
                "相手の#{0}番を選択中 • 自分のボールを1つクリックして交換 • 右クリック/ESCでキャンセル",
                "상대 #{0}번 공 선택됨 • 교환할 내 목적구 1개를 클릭하세요 • 우클릭/ESC로 취소",
                "已选对手 #{0} 号球 • 左键点击1颗己方目标球互换位置 • 右键/ESC 取消"
            }},
            { "hint_ice_wall", new[] {
                "Rê chuột chọn vị trí • [Q]/[E] hoặc con lăn chuột để xoay góc • Click trái để ĐẶT TƯỜNG BĂNG • Chuột phải/ESC để hủy",
                "Move mouse to position • [Q]/[E] or Scroll to rotate • Left Click to PLACE ICE WALL • Right Click/ESC to cancel",
                "Déplacez la souris • [Q]/[E] ou molette pour pivoter • Clic gauche pour PLACER • Clic droit/ÉCHAP pour annuler",
                "Mueve el ratón • [Q]/[E] o rueda para girar • Clic izq. para COLOCAR MURO • Clic der./ESC para cancelar",
                "マウスで位置指定 • [Q]/[E]またはホイールで回転 • 左クリックで氷壁設置 • 右クリック/ESCでキャンセル",
                "마우스로 위치 지정 • [Q]/[E] 또는 휠로 회전 • 좌클릭으로 얼음벽 설치 • 우클릭/ESC로 취소",
                "移动鼠标选位 • [Q]/[E] 或滚轮旋转角度 • 左键放置寒冰墙 • 右键/ESC 取消"
            }},
            { "hint_gravity", new[] {
                "Rê chuột chọn vị trí trên mặt bàn • Click trái để ĐẶT BẪY TRỌNG TRƯỜNG • Chuột phải/ESC để hủy",
                "Move mouse on the table • Left Click to PLACE GRAVITY WELL • Right Click/ESC to cancel",
                "Déplacez la souris sur la table • Clic gauche pour PLACER LE PUITS • Clic droit/ÉCHAP pour annuler",
                "Mueve el ratón sobre la mesa • Clic izq. para COLOCAR POZO • Clic der./ESC para cancelar",
                "テーブル上で位置を指定 • 左クリックで重力罠を設置 • 右クリック/ESCでキャンセル",
                "테이블 위 위치 지정 • 좌클릭으로 중력 함정 설치 • 우클릭/ESC로 취소",
                "在球面上移动鼠标选位 • 左键放置引力陷阱 • 右键/ESC 取消"
            }},
            { "err_no_group", new[] {
                "Chưa phân nhóm bi (Bàn Mở) — chưa thể dùng Hoán Vị Không Gian!",
                "Groups not assigned yet (Open Table) — cannot use Quantum Swap!",
                "Groupes non attribués (Table ouverte) — Échange quantique indisponible !",
                "Grupos aún no asignados (Mesa abierta) — ¡no puedes usar Intercambio Cuántico!",
                "グループ未確定（オープンテーブル）のため空間置換は使用できません！",
                "아직 공 그룹이 정해지지 않아(오픈 테이블) 공간 치환을 사용할 수 없습니다!",
                "尚未确定花色分组（开放球局）— 无法使用空间换位！"
            }},
            { "err_pick_own", new[] {
                "Hãy chọn một bi thuộc nhóm của bạn!", "Please select a ball from your own group!", "Sélectionnez une bille de votre groupe !", "¡Selecciona una bola de tu propio grupo!", "自分のグループのボールを選択してください！", "내 그룹에 속한 공을 선택해 주세요!", "请选择一颗属于你自己花色组的球！"
            }},
            { "err_pick_opp", new[] {
                "Hãy chọn một bi thuộc nhóm của đối thủ!", "Please select a ball from the opponent's group!", "Sélectionnez une bille du groupe adverse !", "¡Selecciona una bola del grupo rival!", "相手のグループのボールを選択してください！", "상대방 그룹에 속한 공을 선택해 주세요!", "请选择一颗属于对手花色组的球！"
            }},
            { "toast_aegis_title", new[] {
                "KHIÊN MIỄN PHẠT", "AEGIS SHIELD", "BOUCLIER ÉGIDE", "ESCUDO ÉGIDA", "イージスの盾", "이지스 방패", "免罚圣盾"
            }},
            { "toast_aegis_sub", new[] {
                "Đã hóa giải lỗi! Đối thủ không được đặt bi tự do",
                "Foul negated! Opponent does not get Ball-in-Hand",
                "Faute annulée ! Pas de bille en main pour l'adversaire",
                "¡Falta anulada! El rival no obtiene bola en mano",
                "ファウル無効化！相手にフリーボールを与えません",
                "파울 무효화! 상대에게 자유구(Ball-in-Hand)를 주지 않습니다",
                "已抵消犯规！对手无法获得自由球权"
            }},

            // Nhãn trên thẻ bài (Card Overlay)
            { "card_timing_own", new[] {
                "DÙNG TRONG LƯỢT", "USE ON YOUR TURN", "PENDANT VOTRE TOUR", "USAR EN TU TURNO", "自分ターンに使用", "내 턴에 사용", "己方回合使用"
            }},
            { "card_timing_end", new[] {
                "BÀY BẪY CUỐI LƯỢT", "END-OF-TURN TRAP", "PIÈGE FIN DE TOUR", "TRAMPA FIN DE TURNO", "ターン終了時に設置", "턴 종료 시 함정 설치", "回合结束设伏"
            }},
            { "card_timing_both", new[] {
                "BÀY BẪY CUỐI LƯỢT / ĐẦU LƯỢT", "END OF TURN / OWN TURN", "FIN DE TOUR / VOTRE TOUR", "FIN DE TURNO / TU TURNO", "ターン終了時 / 自分ターン", "턴 종료 / 내 턴 사용", "回合结束 / 己方回合"
            }},
            { "card_cd", new[] {
                "HỒI CHIÊU: {0} LƯỢT", "COOLDOWN: {0} TURNS", "RECHARGE : {0} TOURS", "ENFRIAMIENTO: {0} TURNOS", "クールダウン: {0}ターン", "쿨타임: {0}턴", "冷却时间：{0}回合"
            }},
        };

        private static readonly Dictionary<SkillId, string[][]> skillTexts = new Dictionary<SkillId, string[][]>
        {
            { SkillId.IceWall, new[] {
                // Name (7 langs)
                new[] { "Tường Băng Hàn Băng", "Jagged Ice Wall", "Mur de Glace", "Muro de Hielo", "極寒の氷壁", "혹한의 얼음벽", "寒冰壁垒" },
                // ShortName
                new[] { "TƯỜNG BĂNG", "ICE WALL", "MUR DE GLACE", "MURO HIELO", "氷壁", "얼음벽", "寒冰墙" },
                // Description
                new[] {
                    "Đặt tảng băng 3D dài 28cm (Q/E xoay). Mặt va chạm phẳng tuyệt đối như băng bàn. Tồn tại 2 lượt.",
                    "Place a 28cm 3D ice barrier (Q/E to rotate) with a flat cushion-like rebound face. Lasts 2 turns.",
                    "Placez un mur de glace 3D de 28 cm (Q/E pour tourner). Rebond franc comme une bande. Dure 2 tours.",
                    "Coloca un muro de hielo 3D de 28 cm (Q/E para girar) con rebote plano. Dura 2 turnos.",
                    "長さ28cmの3D氷壁を設置（Q/Eで回転）。クッションのように正確に反射。2ターン持続。",
                    "28cm 길이의 3D 얼음 장벽 설치 (Q/E 회전). 쿠션처럼 매끄럽게 반사되며 2턴 동안 유지됩니다.",
                    "放置28厘米3D寒冰障壁（Q/E旋转），碰撞面平整如库边。持续2回合。"
                }
            }},
            { SkillId.PocketSeal, new[] {
                new[] { "Phong Ấn Lỗ Đấu", "Pocket Rune Seal", "Sceau de Poche", "Sello de Tronera", "ポケット封印", "포켓 봉인진", "球袋封印" },
                new[] { "PHONG ẤN LỖ", "POCKET SEAL", "SCEAU POCHE", "SELLO TRONERA", "ポケット封印", "포켓 봉인", "球袋封印" },
                new[] {
                    "Khóa 1 lỗ bằng ấn chú cổ ngữ trong lượt đối thủ. Bi chạm miệng lỗ bị bật ngược ra. Tồn tại 1 lượt.",
                    "Seal 1 pocket with ancient runes during the opponent's turn. Balls hitting the jaw bounce back out. Lasts 1 turn.",
                    "Scellez 1 poche pendant le tour adverse. Les billes touchant l'entrée rebondissent. Dure 1 tour.",
                    "Sella 1 tronera en el turno rival. Las bolas que toquen la entrada rebotan hacia afuera. Dura 1 turno.",
                    "相手ターン中、1つのポケットを古代ルーンで封印。入り口に触れた球を弾き返す。1ターン持続。",
                    "상대 턴 동안 포켓 1개를 고대 룬으로 봉인합니다. 입구에 닿은 공을 튕겨내며 1턴간 유지됩니다.",
                    "在对手回合用符文封印1个球袋，触碰袋口的球会被弹回。持续1回合。"
                }
            }},
            { SkillId.GravityWell, new[] {
                new[] { "Bẫy Trọng Trường", "Gravity Vortex", "Puits de Gravité", "Pozo Gravitatorio", "重力トラップ", "중력장 함정", "引力漩涡" },
                new[] { "BẪY TRỌNG TRƯỜNG", "GRAVITY WELL", "PUITS GRAVITÉ", "POZO GRAVEDAD", "重力罠", "중력 함정", "引力陷阱" },
                new[] {
                    "Đặt vòng xoáy bán kính 22cm bẻ cong quỹ đạo mọi viên bi lăn qua. Tồn tại 2 lượt.",
                    "Deploy a 22cm radius vortex that bends the trajectory of any ball rolling through it. Lasts 2 turns.",
                    "Placez un vortex de 22 cm de rayon qui courbe la trajectoire des billes. Dure 2 tours.",
                    "Coloca un vórtice de 22 cm de radio que curva la trayectoria de las bolas. Dura 2 turnos.",
                    "半径22cmの重力渦を設置し、通過するすべてのボールの軌道を曲げる。2ターン持続。",
                    "반경 22cm의 중력 소용돌이를 설치하여 지나가는 모든 공의 궤적을 휘게 합니다. 2턴 유지.",
                    "放置半径22厘米的引力漩涡，使经过的所有台球轨迹发生偏转。持续2回合。"
                }
            }},
            { SkillId.Overdrive, new[] {
                new[] { "Cú Đánh Siêu Thanh", "Supersonic Overdrive", "Frappe Supersonique", "Golpe Supersónico", "超音速ショット", "초음속 타격", "超音速击球" },
                new[] { "SIÊU THANH", "OVERDRIVE", "SUPERSONIQUE", "SUPERSÓNICO", "超音速", "초음속", "超音速" },
                new[] {
                    "Cú đánh này: +65% tốc độ bi cái, truyền +52% lực xuyên phá và giảm 75% ma sát lăn cho cả bi cái lẫn bi mục tiêu đầu tiên.",
                    "This shot: +65% cue ball speed, +52% breakthrough boost, and -75% rolling friction for both cue ball and first struck ball.",
                    "Ce tir : +65 % vitesse blanche, +52 % d'impulsion et -75 % de friction pour la blanche et la 1re bille touchée.",
                    "Este tiro: +65% velocidad blanca, +52% impulso y -75% de fricción tanto en la blanca como en la 1ra bola golpeada.",
                    "このショットのみ：手球初速+65%、最初の的球へ+52%突破加速、さらに手球と最初の的球の転がり摩擦-75%。",
                    "이번 샷 한정: 수구 속도 +65%, 첫 충돌 목적구 돌파 가속 +52% 및 수구·첫 목적구 모두 마찰 -75% 감소.",
                    "本次击球：母球初速+65%，首颗目标球突破速度+52%，且母球与首颗目标球滚动摩擦均降低75%。"
                }
            }},
            { SkillId.PhantomCue, new[] {
                new[] { "Bi Cái Bóng Ma", "Phantom Cue Ball", "Bille Blanche Fantôme", "Bola Blanca Fantasma", "ファントムキュー", "유령 수구", "幽灵母球" },
                new[] { "BÓNG MA", "PHANTOM CUE", "FANTÔME", "FANTASMA", "ファントム", "유령 수구", "幽灵母球" },
                new[] {
                    "Cú đánh này: bi cái đi xuyên qua toàn bộ bi đối thủ và bi số 8, chỉ va chạm với bi nhóm mình.",
                    "This shot: the cue ball phases through all opponent balls and the 8-ball, colliding only with your group.",
                    "Ce tir : la bille blanche traverse les billes adverses et la 8, ne touchant que votre groupe.",
                    "Este tiro: la bola blanca atraviesa las bolas rivales y la 8, chocando solo con tu grupo.",
                    "このショットのみ：手球が相手ボールと8番ボールをすり抜け、自分のグループのみに当たる。",
                    "이번 샷 한정: 수구가 상대 목적구와 8번 공을 통과하며 내 그룹 공에만 충돌합니다.",
                    "本次击球：母球直接穿过所有对手目标球与8号球，仅与己方花色球碰撞。"
                }
            }},
            { SkillId.MagneticAnchor, new[] {
                new[] { "Phanh Từ Trường", "Magnetic Anchor", "Ancre Magnétique", "Freno Magnético", "電磁アンカー", "자기장 브레이크", "电磁急停" },
                new[] { "PHANH TỪ", "MAG ANCHOR", "ANCRE MAG.", "FRENO MAG.", "電磁ブレーキ", "자기 브레이크", "电磁急停" },
                new[] {
                    "Cú đánh này: bi cái lăn bình thường; bấm [F] lần nữa bất kỳ lúc nào khi bi cái đang lăn để phanh đứng tại chỗ.",
                    "This shot: the cue ball rolls freely; press [F] again at any moment mid-roll to stop it dead.",
                    "Ce tir : la blanche roule librement ; appuyez à nouveau sur [F] à tout moment pour l'arrêter net.",
                    "Este tiro: la blanca rueda libre; pulsa [F] otra vez en cualquier momento para detenerla en seco.",
                    "このショットのみ：手球は自然に転がり、転がり中いつでも[F]を再度押すとその場で急停止。",
                    "이번 샷 한정: 수구는 자유롭게 구르며, 구르는 도중 언제든 [F]를 다시 누르면 즉시 정지합니다.",
                    "本次击球：母球正常滚动，滚动途中随时再按 [F] 即可原地急停。"
                }
            }},
            { SkillId.OracleSight, new[] {
                new[] { "Mắt Thần Tiên Tri", "Oracle All-Seeing Eye", "Œil de l'Oracle", "Ojo del Oráculo", "千里眼オラクル", "천리안 예언", "全知天眼" },
                new[] { "MẮT THẦN", "ORACLE SIGHT", "ORACLE", "ORÁCULO", "千里眼", "천리안", "全知天眼" },
                new[] {
                    "Lượt này: thước ngắm bật tối đa 5 băng, hiện bi ảo tại điểm chạm và đường bật băng của bi mục tiêu tới lỗ.",
                    "This turn: Aim Guide predicts up to 5 cushion bounces, ghost ball at contact, and target ball bank path.",
                    "Ce tour : le viseur prédit jusqu'à 5 bandes, la bille fantôme et la trajectoire de la bille visée.",
                    "Este turno: la guía predice hasta 5 bandas, bola fantasma y trayectoria completa de la bola objetivo.",
                    "このターン中：照準ガイドが最大5クッション反射、ゴーストボール、的球の反射軌道を完全予測。",
                    "이번 턴 한정: 조준선이 최대 5쿠션 반사, 고스트 볼 및 목적구의 쿠션 궤적까지 완벽히 표시합니다.",
                    "本回合：瞄准线升级至最多5库反弹预测，显示幽灵接触球及目标球折线轨迹。"
                }
            }},
            { SkillId.MagneticPocket, new[] {
                new[] { "Lỗ Hút Từ Tính", "Magnetic Pockets", "Poches Magnétiques", "Troneras Magnéticas", "磁力ポケット", "자력 포켓", "磁吸球袋" },
                new[] { "LỖ HÚT", "MAG POCKET", "POCHE MAG.", "TRONERA MAG.", "磁力ポケット", "자력 포켓", "磁吸球袋" },
                new[] {
                    "Cú đánh này: cả 6 lỗ phát lực từ trường hút mạnh các bi mục tiêu lăn gần miệng lỗ (không hút bi cái).",
                    "This shot: all 6 pockets emit a magnetic pull that draws nearby object balls in (ignores cue ball).",
                    "Ce tir : les 6 poches attirent magnétiquement les billes cibles proches (ignore la bille blanche).",
                    "Este tiro: las 6 troneras atraen magnéticamente las bolas objetivo cercanas (no afecta a la blanca).",
                    "このショットのみ：全6ポケットが近くの的球を磁力で吸い込む（手球は吸わない）。",
                    "이번 샷 한정: 6개 포켓 모두 입구 근처를 지나는 목적구를 자력으로 끌어당깁니다 (수구 제외).",
                    "本次击球：全部6个球袋产生强磁力，将滚近袋口的目标球吸入袋中（不吸母球）。"
                }
            }},
            { SkillId.ShockwaveNova, new[] {
                new[] { "Xung Kích Nổ Khuôn", "Shockwave Nova", "Onde de Choc Nova", "Onda de Choque Nova", "ショックウェーブ", "충격파 폭발", "震荡新星" },
                new[] { "XUNG KÍCH", "SHOCKWAVE", "ONDE DE CHOC", "ONDA CHOQUE", "衝撃波", "충격파", "震荡波" },
                new[] {
                    "Cú đánh này: ngay khi bi cái chạm bi đầu tiên, sóng xung kích từ trường 38cm nổ tung hất văng mạnh các bi xung quanh.",
                    "This shot: on first contact, a powerful 38cm EMP shockwave blast erupts and scatters surrounding balls.",
                    "Ce tir : au premier impact, une puissante onde de choc de 38 cm disperse violemment les billes autour.",
                    "Este tiro: al primer contacto, una potente onda expansiva de 38 cm dispersa con fuerza las bolas cercanas.",
                    "このショットのみ：最初の衝突時に半径38cmの強力電磁衝撃波が爆発し、周囲の球を激しく弾き飛ばす。",
                    "이번 샷 한정: 첫 충돌 순간 반경 38cm 강력 전자기 충격파가 폭발하여 주변 공들을 강하게 튕겨냅니다.",
                    "本次击球：母球首次触球瞬间爆发38厘米强力电磁冲击波，猛烈震飞周围所有球群。"
                }
            }},
            { SkillId.MirageFog, new[] {
                new[] { "Màn Sương Ảo Ảnh", "Mirage Fog", "Brouillard Mirage", "Niebla Espejismo", "幻影の霧", "환영의 안개", "幻影迷雾" },
                new[] { "SƯƠNG ẢO ẢNH", "MIRAGE FOG", "MIRAGE", "ESPEJISMO", "幻影の霧", "환영 안개", "幻影迷雾" },
                new[] {
                    "Lượt kế tiếp của đối thủ: tắt hoàn toàn thước ngắm và cắt giảm 40% thời gian suy nghĩ. Tồn tại 1 lượt.",
                    "Opponent's next turn: completely disables their Aim Guide and cuts their shot clock by 40%. Lasts 1 turn.",
                    "Prochain tour adverse : désactive totalement le viseur et réduit le temps de tir de 40 %. Dure 1 tour.",
                    "Siguiente turno rival: desactiva por completo su guía de tiro y reduce su tiempo un 40%. Dura 1 turno.",
                    "相手の次ターン：照準ガイドを完全無効化し、思考時間を40%短縮する。1ターン持続。",
                    "상대의 다음 턴 동안: 조준선을 완전히 끄고 샷 제한 시간을 40% 단축시킵니다. 1턴 유지.",
                    "对手下一回合：完全关闭其瞄准辅助线，并削减40%出杆思考时间。持续1回合。"
                }
            }},
            { SkillId.QuantumSwap, new[] {
                new[] { "Hoán Vị Không Gian", "Quantum Teleport Swap", "Échange Quantique", "Intercambio Cuántico", "空間テレポ置換", "공간 치환", "空间换位" },
                new[] { "HOÁN VỊ", "QUANTUM SWAP", "ÉCHANGE", "INTERCAMBIO", "空間置換", "공간 치환", "空间换位" },
                new[] {
                    "Chọn 1 bi của bạn và 1 bi của đối thủ (bất kỳ bi nào trước) để đổi chỗ tức thì (trừ bi cái & bi 8). Cần chọn nhóm bi mới được sử dụng.",
                    "Select 1 of your balls and 1 opponent ball (in any order) to swap instantly (excludes cue & 8-ball). Requires ball groups to be assigned first.",
                    "Choisissez 1 de vos billes et 1 bille adverse (dans tout ordre) pour échanger (hors blanche et 8). Groupes de billes requis.",
                    "Elige 1 bola tuya y 1 del rival (en cualquier orden) para intercambiar (excepto blanca y 8). Requiere tener grupo de bolas asignado.",
                    "自分の球1つと相手の球1つ（順不同）の位置を瞬時に入れ替える（手球・8番除外）。※グループ決定後に使用可能。",
                    "내 목적구 1개와 상대 목적구 1개(순서 무관)의 위치를 즉시 맞바꿉니다 (수구·8번 제외). • 그룹 결정 후 사용 가능.",
                    "选择1颗己方球与1颗对手球（任意顺序）瞬间互换位置（不含母球与8号球）。• 需确定花色分组后方可使用。"
                }
            }},
            { SkillId.AegisShield, new[] {
                new[] { "Khiên Miễn Phạt", "Aegis Foul Shield", "Bouclier Égide", "Escudo Égida", "イージス免罰盾", "이지스 면책 방패", "免罚圣盾" },
                new[] { "KHIÊN MIỄN PHẠT", "AEGIS SHIELD", "BOUCLIER", "ESCUDO", "イージス盾", "면책 방패", "免罚圣盾" },
                new[] {
                    "Cú đánh này: nếu chẳng may phạm lỗi (Foul), bi cái tự hồi sinh và đối thủ không được đặt bi tự do.",
                    "This shot: if you commit a foul, the cue ball respawns and the opponent does NOT get Ball-in-Hand.",
                    "Ce tir : en cas de faute, la bille blanche réapparaît et l'adversaire n'obtient PAS la bille en main.",
                    "Este tiro: si cometes falta, la blanca reaparece y el rival NO obtiene bola en mano.",
                    "このショットのみ：ファウルしても手球が復活し、相手にフリーボール（手球フリー）を与えない。",
                    "이번 샷 한정: 파울을 범하더라도 수구가 복구되며 상대에게 자유구(Ball-in-Hand)를 주지 않습니다.",
                    "本次击球：若不慎犯规，母球将自动复位且对手不会获得自由球放置权。"
                }
            }},
        };

        public static string Get(string key)
        {
            if (uiTable.TryGetValue(key, out var arr) && arr != null && arr.Length > 0)
            {
                int idx = Mathf.Clamp(Lang, 0, arr.Length - 1);
                return arr[idx];
            }
            return key;
        }

        public static string Format(string key, params object[] args)
        {
            string pattern = Get(key);
            try
            {
                return string.Format(pattern, args);
            }
            catch
            {
                return pattern;
            }
        }

        public static string SkillName(SkillId id)
        {
            if (skillTexts.TryGetValue(id, out var arr) && arr.Length > 0)
            {
                return arr[0][Mathf.Clamp(Lang, 0, arr[0].Length - 1)];
            }
            var d = SkillDefinitions.Get(id);
            return d != null ? d.Name : id.ToString();
        }

        public static string SkillShortName(SkillId id)
        {
            if (skillTexts.TryGetValue(id, out var arr) && arr.Length > 1)
            {
                return arr[1][Mathf.Clamp(Lang, 0, arr[1].Length - 1)];
            }
            var d = SkillDefinitions.Get(id);
            return d != null ? d.ShortName : id.ToString();
        }

        public static string SkillDescription(SkillId id)
        {
            if (skillTexts.TryGetValue(id, out var arr) && arr.Length > 2)
            {
                return arr[2][Mathf.Clamp(Lang, 0, arr[2].Length - 1)];
            }
            var d = SkillDefinitions.Get(id);
            return d != null ? d.Description : "";
        }

        public static string SkillTimingLabel(SkillDef def)
        {
            if (def == null) return "";
            switch (def.Timing)
            {
                case SkillTiming.OwnTurn: return Get("card_timing_own");
                case SkillTiming.EndOfTurn: return Get("card_timing_end");
                default: return Get("card_timing_both");
            }
        }

        /// <summary>
        /// Gắn hoặc cập nhật lớp phủ dịch trực tiếp lên lá bài (Image) khi ngôn ngữ hiện tại không phải tiếng Việt.
        /// </summary>
        public static void AttachOrUpdateCardOverlay(Image cardImage, SkillId id)
        {
            if (cardImage == null) return;
            var overlay = cardImage.GetComponent<SkillCardLocalizationOverlay>();
            if (overlay == null)
            {
                overlay = cardImage.gameObject.AddComponent<SkillCardLocalizationOverlay>();
            }
            overlay.SetSkill(id);
        }
    }

    /// <summary>
    /// Tự động phủ 4 ô văn bản đã dịch (Thời điểm dùng, Hồi chiêu, Tên lá bài, Mô tả) khớp khít vào khung lá bài
    /// khi người chơi chọn ngôn ngữ khác tiếng Việt (EN, FR, ES, JA, KO, ZH). Ở tiếng Việt thì ẩn để giữ nguyên ảnh gốc.
    /// </summary>
    public class SkillCardLocalizationOverlay : MonoBehaviour
    {
        private SkillId skillId = SkillId.None;
        private GameObject overlayRoot;
        private Text timingText;
        private Text cdText;
        private Text titleText;
        private Text descText;

        private void Awake()
        {
            LocalizationManager.OnLanguageChanged -= Refresh;
            LocalizationManager.OnLanguageChanged += Refresh;
        }

        private void OnDestroy()
        {
            LocalizationManager.OnLanguageChanged -= Refresh;
        }

        public void SetSkill(SkillId id)
        {
            skillId = id;
            Refresh();
        }

        public void Refresh()
        {
            bool needOverlay = (skillId != SkillId.None) && (LocalizationManager.CurrentLanguageIndex != 0);
            if (!needOverlay)
            {
                if (overlayRoot != null) overlayRoot.SetActive(false);
                return;
            }

            EnsureBuilt();
            var def = SkillDefinitions.Get(skillId);
            if (def == null)
            {
                overlayRoot.SetActive(false);
                return;
            }

            overlayRoot.SetActive(true);
            timingText.text = SkillLocalization.SkillTimingLabel(def);
            cdText.text = SkillLocalization.Format("card_cd", def.CooldownTurns);
            titleText.text = $"#{(int)skillId:00}. {SkillLocalization.SkillName(skillId).ToUpper()}";
            descText.text = SkillLocalization.SkillDescription(skillId);
        }

        private void EnsureBuilt()
        {
            if (overlayRoot != null) return;

            overlayRoot = new GameObject("LocalizedCardOverlay", typeof(RectTransform));
            overlayRoot.transform.SetParent(transform, false);
            // Luôn xếp làm con đầu tiên để mọi lớp phủ trạng thái (như CdMask / số hồi chiêu vàng) hiển thị đè lên trên
            overlayRoot.transform.SetAsFirstSibling();
            var rt = (RectTransform)overlayRoot.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // 1. Ô thời điểm dùng (y: 0.896 .. 0.935, x: 0.150 .. 0.850)
            timingText = CreateBox("TimingBox", rt,
                new Vector2(0.150f, 0.896f), new Vector2(0.850f, 0.935f),
                new Color(0.094f, 0.047f, 0.031f, 1f), SkillUiKit.AmberBright, 4, 14, FontStyle.Bold);

            // 2. Ô hồi chiêu (y: 0.516 .. 0.565, x: 0.335 .. 0.665)
            cdText = CreateBox("CdBox", rt,
                new Vector2(0.335f, 0.516f), new Vector2(0.665f, 0.565f),
                new Color(0.145f, 0.065f, 0.024f, 1f), SkillUiKit.Cream, 4, 13, FontStyle.Bold);

            // 3. Ô tên lá bài (y: 0.390 .. 0.480, x: 0.106 .. 0.894)
            titleText = CreateBox("TitleBox", rt,
                new Vector2(0.106f, 0.390f), new Vector2(0.894f, 0.480f),
                new Color(0.215f, 0.082f, 0.027f, 1f), Color.white, 5, 21, FontStyle.Bold);

            // 4. Ô mô tả chi tiết (y: 0.080 .. 0.340, x: 0.108 .. 0.892)
            descText = CreateBox("DescBox", rt,
                new Vector2(0.108f, 0.080f), new Vector2(0.892f, 0.340f),
                new Color(0.075f, 0.031f, 0.014f, 1f), new Color(0.98f, 0.96f, 0.92f, 1f), 5, 20, FontStyle.Bold);
        }

        private static Text CreateBox(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax,
            Color bgCol, Color txtCol, int minSize, int maxSize, FontStyle style)
        {
            var boxGo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            boxGo.transform.SetParent(parent, false);
            var brt = (RectTransform)boxGo.transform;
            brt.anchorMin = anchorMin;
            brt.anchorMax = anchorMax;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            var img = boxGo.GetComponent<Image>();
            img.color = bgCol;
            img.raycastTarget = false;

            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            txtGo.transform.SetParent(brt, false);
            var trt = (RectTransform)txtGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(2f, 1f);
            trt.offsetMax = new Vector2(-2f, -1f);

            var t = txtGo.GetComponent<Text>();
            t.font = SkillUiKit.DefaultFont;
            t.color = txtCol;
            t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = minSize;
            t.resizeTextMaxSize = maxSize;
            t.raycastTarget = false;
            return t;
        }
    }
}

