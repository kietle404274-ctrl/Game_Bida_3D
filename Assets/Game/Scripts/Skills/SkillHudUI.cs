using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Core;
using Game.Billiards.UI;

namespace Game.Billiards.Skills
{
    /// <summary>
    /// Giao diện Tuyệt Kỹ trong trận:
    /// - Ô lá bài của mình ở cạnh phải (khung bo tròn mềm mại R=14px; tiêu đề [F] TUYỆT KỸ và nhãn trạng thái nằm trong Hình Bình Hành).
    /// - Thẻ nhỏ cạnh thanh tên đối thủ và thanh tên mình hiển thị Tuyệt Kỹ + trạng thái Hình Bình Hành.
    /// - Banner pha bày bẫy 6 giây cuối lượt, thanh hướng dẫn khi đang đặt chiêu, hiệu ứng lật lá bài khi kích hoạt.
    /// - Hỗ trợ đa ngôn ngữ 7 thứ tiếng (VI, EN, FR, ES, JA, KO, ZH).
    /// </summary>
    public class SkillHudUI : MonoBehaviour
    {
        public static SkillHudUI Instance { get; private set; }

        private SkillMatchController ctrl;
        private RectTransform root;

        // Ô kỹ năng của mình (cạnh phải, khung bo tròn + trạng thái hình bình hành)
        private Image slotRoot;
        private Image slotBorder;
        private SkewedPanelGraphic slotHeaderBg;
        private BorderProgressGraphic slotHeaderBorder;
        private Text slotHeaderText;
        private Image slotCard;
        private Image slotCooldownMask;
        private Text slotCooldownNum;
        private SkewedPanelGraphic slotStateBg;
        private BorderProgressGraphic slotStateBorder;
        private Text slotState;

        // Chip Tuyệt Kỹ của đối thủ & của mình trên thanh tên
        private SkewedPanelGraphic oppChipRoot;
        private BorderProgressGraphic oppChipBorder;
        private Image oppIcon;
        private Text oppName;
        private SkewedPanelGraphic oppStateBg;
        private BorderProgressGraphic oppStateBorder;
        private Text oppState;

        private SkewedPanelGraphic selfChipRoot;
        private BorderProgressGraphic selfChipBorder;
        private Image selfIcon;
        private Text selfName;
        private SkewedPanelGraphic selfStateBg;
        private BorderProgressGraphic selfStateBorder;
        private Text selfState;

        // Lớp Khiên Đa Giác 3D Xanh-Trắng Công Nghệ trong suốt (Hình Bình Hành) phủ đè trực tiếp lên thẻ tên người chơi khi bật Khiên Miễn Phạt
        private AegisParallelogramShieldGraphic selfNameCardShield;
        private AegisParallelogramShieldGraphic oppNameCardShield;

        // Thẻ bài phóng to khi rê chuột vào chip trên thanh tên hoặc click vào ô Tuyệt Kỹ bên phải
        private RectTransform chipCardPopup;
        private Image chipCardPopupImg;
        private Text chipCardPopupCaption;
        private SkillId hoveredChipSkill = SkillId.None;
        private bool hoveredChipIsOpponent;
        private bool pinnedBySlotClick;

        // Banner pha bày bẫy cuối lượt
        private RectTransform trapBar;
        private SkewedPanelGraphic trapBarBg;
        private BorderProgressGraphic trapBarBorder;
        private Text trapBarTitle;
        private Text trapBarSub;
        private Image trapBarFill;

        // Thanh hướng dẫn đặt chiêu
        private RectTransform hintBar;
        private Text hintText;

        // Thanh HUD Chiến Thuật Hình Bình Hành ở cạnh dưới (dành cho Phanh Từ Trường #06 & Mắt Thần Tiên Tri #07)
        private RectTransform tacticalBottomBar;
        private SkewedPanelGraphic tacticalBarBg;
        private BorderProgressGraphic tacticalBarBorder;
        private SkewedPanelGraphic tacticalLeftStrip1;
        private SkewedPanelGraphic tacticalLeftStrip2;
        private SkewedPanelGraphic tacticalRightStrip1;
        private SkewedPanelGraphic tacticalRightStrip2;
        private Image tacticalIcon;
        private Text tacticalText;

        // Cảnh báo trúng Màn Sương Ảo Ảnh & Lớp phủ tầm nhìn màu tím nhạt kèm sương mù trôi
        private RectTransform mirageBar;
        private Text mirageText;
        private MirageVisionOverlayGraphic mirageVisionOverlay;

        // Banner kích hoạt giữa màn hình (3D Card Spin Showcase)
        private RectTransform activateBanner;
        private CanvasGroup bannerGroup;
        private Image bannerBackdrop;
        private RectTransform bannerCardHolder;
        private Image bannerCardGlow;
        private Image bannerCard;
        private Image bannerShockwave;
        private RectTransform bannerPlaque;
        private SkewedPanelGraphic bannerPlaqueBg;
        private BorderProgressGraphic bannerPlaqueBorder;
        private SkewedPanelGraphic bannerBadgeBg;
        private BorderProgressGraphic bannerBadgeBorder;
        private Text bannerBadgeText;
        private Text bannerTitle;
        private Text bannerSub;
        private Text bannerDesc;
        private Coroutine bannerRoutine;
        private float nextAutoRefreshTime;
        private int lastSkillTimerTickSec = -1;

        public static SkillHudUI Create(SkillMatchController controller)
        {
            if (Instance != null && Instance.gameObject != null)
            {
                Destroy(Instance.gameObject);
            }
            var canvas = SkillUiKit.FindRootCanvas();
            if (canvas == null) return null;
            var rt = SkillUiKit.NewOverlayRoot("SkillHudOverlay", canvas, 75);
            var ui = rt.gameObject.AddComponent<SkillHudUI>();
            Instance = ui;
            ui.ctrl = controller;
            ui.root = rt;
            ui.Build();
            controller.OnStateChanged += ui.Refresh;
            LocalizationManager.OnLanguageChanged -= ui.Refresh;
            LocalizationManager.OnLanguageChanged += ui.Refresh;
            ui.Refresh();
            return ui;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (lastSkillTimerTickSec != -1 && Audio.AudioManager.Instance != null)
            {
                Audio.AudioManager.Instance.StopTimerTick();
                lastSkillTimerTickSec = -1;
            }
            LocalizationManager.OnLanguageChanged -= Refresh;
            if (ctrl != null) ctrl.OnStateChanged -= Refresh;
            if (selfChipRoot != null && selfChipRoot.gameObject != null) Destroy(selfChipRoot.gameObject);
            if (oppChipRoot != null && oppChipRoot.gameObject != null) Destroy(oppChipRoot.gameObject);
            if (selfNameCardShield != null && selfNameCardShield.gameObject != null) Destroy(selfNameCardShield.gameObject);
            if (oppNameCardShield != null && oppNameCardShield.gameObject != null) Destroy(oppNameCardShield.gameObject);
        }

        private void Build()
        {
            BuildSlot();
            BuildOpponentChip();
            BuildTrapPhaseBar();
            BuildPlacementHintBar();
            BuildTacticalBottomBar();
            BuildMirageWarning();
            BuildActivationBanner();
            BuildOracleEyeEmblem();
            BuildOracleOverheadBanner();
        }

        // =====================================================================
        // Biểu tượng Mắt Thần Tiên Tri (phía trên ô Tuyệt Kỹ) + băng chữ Thiên Nhãn
        // =====================================================================
        private RectTransform oracleEmblem, oracleEyeGroup, oracleIrisRt, oraclePupilRt, oracleRaysRt, oracleRingRt;
        private Image oracleRaysImg, oracleRingImg, oracleOutlineImg, oracleIrisImg, oraclePupilImg;
        private Text oracleTitleText, oracleCtrlText;
        private UI.SkewedPanelGraphic oracleCtrlBg;
        private CanvasGroup oracleEmblemGroup;
        private float oracleEmblemOpenTime = -10f;
        private float oracleNextBlinkTime;
        private Vector2 oraclePupilOffset;
        private RectTransform overheadBanner;
        private Text overheadBannerText;
        private Match.BallManager oracleBm;

        private void BuildOracleEyeEmblem()
        {
            oracleEmblem = SkillUiKit.NewRect("OracleEyeEmblem", root);
            // Ô Tuyệt Kỹ: x=-30, y=444, cao 212 -> biểu tượng đặt ngay phía trên (y = 664)
            SkillUiKit.Place(oracleEmblem, new Vector2(1f, 0f), new Vector2(-30f, 664f), new Vector2(180f, 158f), new Vector2(1f, 0f));
            oracleEmblemGroup = oracleEmblem.gameObject.AddComponent<CanvasGroup>();
            oracleEmblemGroup.blocksRaycasts = false;
            oracleEmblemGroup.interactable = false;

            Vector2 eyeCenter = new Vector2(0f, 26f);

            oracleRaysImg = SkillUiKit.NewImage("Rays", oracleEmblem, new Color(1f, 0.85f, 0.40f, 0.55f), SkillFx.OracleEyeRaysSprite());
            oracleRaysRt = oracleRaysImg.rectTransform;
            SkillUiKit.Place(oracleRaysRt, new Vector2(0.5f, 0.5f), eyeCenter, new Vector2(190f, 190f));

            oracleRingImg = SkillUiKit.NewImage("RuneRing", oracleEmblem, new Color(0.75f, 1f, 0.90f, 0.75f), SkillFx.OracleEyeRingSprite());
            oracleRingRt = oracleRingImg.rectTransform;
            SkillUiKit.Place(oracleRingRt, new Vector2(0.5f, 0.5f), eyeCenter, new Vector2(132f, 132f));

            oracleEyeGroup = SkillUiKit.NewRect("Eye", oracleEmblem);
            SkillUiKit.Place(oracleEyeGroup, new Vector2(0.5f, 0.5f), eyeCenter, new Vector2(150f, 84f));

            var fill = SkillUiKit.NewImage("EyeFill", oracleEyeGroup, Color.white, SkillFx.OracleEyeFillSprite());
            fill.preserveAspect = false;
            SkillUiKit.Stretch(fill.rectTransform);
            var mask = fill.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;

            oracleIrisImg = SkillUiKit.NewImage("Iris", fill.transform, Color.white, SkillFx.OracleEyeIrisSprite());
            oracleIrisRt = oracleIrisImg.rectTransform;
            SkillUiKit.Place(oracleIrisRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62f, 62f));

            oraclePupilImg = SkillUiKit.NewImage("Pupil", oracleIrisRt, Color.white, SkillFx.OracleEyePupilSprite());
            oraclePupilImg.preserveAspect = false;
            oraclePupilRt = oraclePupilImg.rectTransform;
            SkillUiKit.Place(oraclePupilRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 44f));

            oracleOutlineImg = SkillUiKit.NewImage("EyeOutline", oracleEyeGroup, Color.white, SkillFx.OracleEyeOutlineSprite());
            oracleOutlineImg.preserveAspect = false;
            SkillUiKit.Stretch(oracleOutlineImg.rectTransform, -9f);

            // Bảng tên "MẮT THẦN TIÊN TRI"
            var plaque = SkillUiKit.NewParallelogram("TitlePlaque", oracleEmblem,
                new Color(0.05f, 0.12f, 0.16f, 0.94f), new Color(1f, 0.82f, 0.30f, 0.95f), 8f, true, out _);
            SkillUiKit.Place(plaque.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(170f, 22f));
            oracleTitleText = SkillUiKit.NewText("Title", plaque.transform, SkillLocalization.Get("hud_oracle_eye_title"), 11, new Color(1f, 0.90f, 0.45f));
            oracleTitleText.resizeTextForBestFit = true;
            oracleTitleText.resizeTextMinSize = 8;
            oracleTitleText.resizeTextMaxSize = 11;
            SkillUiKit.Stretch(oracleTitleText.rectTransform, 3f);

            // Nhãn phím "[CTRL] THIÊN NHÃN"
            oracleCtrlBg = SkillUiKit.NewParallelogram("CtrlChip", oracleEmblem,
                new Color(0.04f, 0.20f, 0.17f, 0.94f), new Color(0.30f, 1f, 0.78f, 0.95f), 6f, true, out _);
            SkillUiKit.Place(oracleCtrlBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(128f, 18f));
            oracleCtrlText = SkillUiKit.NewText("Ctrl", oracleCtrlBg.transform, SkillLocalization.Get("hud_oracle_eye_ctrl"), 10, new Color(0.62f, 1f, 0.88f));
            oracleCtrlText.resizeTextForBestFit = true;
            oracleCtrlText.resizeTextMinSize = 7;
            oracleCtrlText.resizeTextMaxSize = 10;
            SkillUiKit.Stretch(oracleCtrlText.rectTransform, 2f);

            oracleEmblem.gameObject.SetActive(false);
        }

        private void BuildOracleOverheadBanner()
        {
            overheadBanner = SkillUiKit.NewRect("OracleOverheadBanner", root);
            SkillUiKit.Place(overheadBanner, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(460f, 30f));
            var bg = SkillUiKit.NewParallelogram("Bg", overheadBanner, new Color(0.04f, 0.14f, 0.15f, 0.92f), new Color(1f, 0.84f, 0.32f, 1f), 10f, true, out _);
            SkillUiKit.Stretch(bg.rectTransform);
            overheadBannerText = SkillUiKit.NewText("Text", overheadBanner, SkillLocalization.Get("hud_oracle_overhead_banner"), 12, new Color(0.70f, 1f, 0.90f));
            SkillUiKit.Stretch(overheadBannerText.rectTransform, 6f);
            overheadBanner.gameObject.SetActive(false);
        }

        private void UpdateOracleEyeEmblem()
        {
            if (oracleEmblem == null || ctrl == null) return;
            bool active = ctrl.IsLocalOracleSightArmed && !ctrl.PlacementActive;
            bool overhead = AimGuide.OracleOverheadActive && active;

            if (overheadBanner != null && overheadBanner.gameObject.activeSelf != overhead)
            {
                overheadBanner.gameObject.SetActive(overhead);
                if (overhead) overheadBannerText.text = SkillLocalization.Get("hud_oracle_overhead_banner");
            }

            if (!active)
            {
                if (oracleEmblem.gameObject.activeSelf) oracleEmblem.gameObject.SetActive(false);
                return;
            }
            float now = Time.unscaledTime;
            if (!oracleEmblem.gameObject.activeSelf)
            {
                oracleEmblem.gameObject.SetActive(true);
                oracleEmblemOpenTime = now;
                oracleNextBlinkTime = now + 3.5f;
                oracleTitleText.text = SkillLocalization.Get("hud_oracle_eye_title");
                oracleCtrlText.text = SkillLocalization.Get("hud_oracle_eye_ctrl");
            }

            bool locked = AimGuide.OracleTargetPocketed;
            bool near = AimGuide.OracleNearMiss;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (locked ? 9f : 3f));

            // Mí mắt mở ra lúc vừa bật chiêu (0.35s) + thỉnh thoảng chớp nhẹ
            float open = Mathf.SmoothStep(0.04f, 1f, Mathf.Clamp01((now - oracleEmblemOpenTime) / 0.35f));
            if (now >= oracleNextBlinkTime)
            {
                float bt = now - oracleNextBlinkTime;
                if (bt < 0.18f) open *= Mathf.Lerp(1f, 0.08f, Mathf.Sin(bt / 0.18f * Mathf.PI));
                else oracleNextBlinkTime = now + UnityEngine.Random.Range(3.5f, 6.5f);
            }
            oracleEyeGroup.localScale = new Vector3(1f, open, 1f);
            oracleEmblemGroup.alpha = Mathf.Clamp01((now - oracleEmblemOpenTime) / 0.2f);

            // Tia sáng & vòng cổ ngữ xoay chậm
            oracleRaysRt.localRotation = Quaternion.Euler(0f, 0f, now * 10f);
            oracleRingRt.localRotation = Quaternion.Euler(0f, 0f, -now * 22f);
            oracleIrisRt.localRotation = Quaternion.Euler(0f, 0f, now * 35f);
            oraclePupilRt.localRotation = Quaternion.Euler(0f, 0f, -now * 35f); // giữ đồng tử luôn thẳng đứng

            // Đồng tử liếc theo hướng cơ đang ngắm (chiếu hướng ngắm lên màn hình)
            Vector2 look = Vector2.zero;
            var cam = UnityEngine.Camera.main;
            if (oracleBm == null) oracleBm = UnityEngine.Object.FindObjectOfType<Match.BallManager>();
            var bm = oracleBm;
            if (cam != null && bm != null && bm.CueBall != null)
            {
                Vector3 a = cam.WorldToScreenPoint(bm.CueBall.transform.position);
                Vector3 b = cam.WorldToScreenPoint(bm.CueBall.transform.position + AimGuide.OracleAimDir * 0.5f);
                Vector2 d = new Vector2(b.x - a.x, b.y - a.y);
                if (a.z > 0f && b.z > 0f && d.sqrMagnitude > 1f) look = d.normalized;
            }
            oraclePupilOffset = Vector2.Lerp(oraclePupilOffset, new Vector2(look.x * 22f, look.y * 6f), Time.unscaledDeltaTime * 8f);
            oracleIrisRt.anchoredPosition = oraclePupilOffset;

            // Màu: Lục Bảo bình thường, Hổ Phách khi suýt vào, Hoàng Kim rực khi chắc chắn vào lỗ
            Color irisCol = locked ? Color.Lerp(new Color(1f, 0.86f, 0.35f), Color.white, pulse * 0.3f)
                          : near ? new Color(1f, 0.70f, 0.40f) : Color.white;
            oracleIrisImg.color = irisCol;
            oracleRaysImg.color = locked ? new Color(1f, 0.85f, 0.30f, 0.65f + 0.3f * pulse) : new Color(1f, 0.85f, 0.40f, 0.30f + 0.15f * pulse);
            oracleRingImg.color = locked ? new Color(1f, 0.92f, 0.55f, 0.9f) : new Color(0.75f, 1f, 0.90f, 0.55f + 0.2f * pulse);
            oracleOutlineImg.color = locked ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 0.95f, 0.85f, 0.85f + 0.15f * pulse);
            oracleEmblem.localScale = Vector3.one * (locked ? 1f + 0.03f * pulse : 1f);

            // Nhãn [CTRL] sáng lên khi đang ở Thiên Nhãn
            oracleCtrlText.color = overhead ? new Color(1f, 0.95f, 0.55f) : new Color(0.62f, 1f, 0.88f);
            oracleCtrlBg.color = overhead ? new Color(0.30f, 0.22f, 0.04f, 0.96f) : new Color(0.04f, 0.20f, 0.17f, 0.94f);
        }

        private void BuildSlot()
        {
            // Khung Tuyệt Kỹ bo góc mềm mại (R=14px) ở cạnh phải màn hình, ngay trên khung nhảy bi (ElevationPanel tại x=-30, y=262, cao 170)
            slotRoot = SkillUiKit.NewImage("SkillSlot", root, new Color(0.06f, 0.09f, 0.16f, 0.95f), SkillUiKit.GetRoundedRectSprite(), true);
            slotRoot.type = Image.Type.Sliced;
            slotRoot.preserveAspect = false;
            SkillUiKit.Place(slotRoot.rectTransform, new Vector2(1f, 0f), new Vector2(-30f, 444f), new Vector2(180f, 212f), new Vector2(1f, 0f));

            slotBorder = SkillUiKit.NewImage("RoundedBorder", slotRoot.transform, SkillUiKit.AmberBright, SkillUiKit.GetRoundedBorderSprite(), false);
            slotBorder.type = Image.Type.Sliced;
            slotBorder.preserveAspect = false;
            SkillUiKit.Stretch(slotBorder.rectTransform);

            // Tiêu đề [F] TUYỆT KỸ nằm trong Hình Bình Hành phía trên
            slotHeaderBg = SkillUiKit.NewParallelogram("HeaderBadge", slotRoot.transform,
                new Color(0.11f, 0.16f, 0.27f, 0.96f), new Color(1f, 0.82f, 0.28f, 0.90f), 7f, true, out slotHeaderBorder);
            SkillUiKit.Place(slotHeaderBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(146f, 22f));
            slotHeaderText = SkillUiKit.NewText("Header", slotHeaderBg.transform, SkillLocalization.Get("hud_slot_header"), 11, new Color(1f, 0.88f, 0.35f));
            SkillUiKit.Stretch(slotHeaderText.rectTransform, 2f);

            // Lá bài ở giữa
            slotCard = SkillUiKit.NewImage("Card", slotRoot.transform, Color.white, null, true);
            SkillUiKit.Place(slotCard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(104f, 149f));

            slotCooldownMask = SkillUiKit.NewImage("CdMask", slotCard.transform, new Color(0.02f, 0.03f, 0.06f, 0.78f));
            SkillUiKit.Stretch(slotCooldownMask.rectTransform);
            slotCooldownNum = SkillUiKit.NewText("CdNum", slotCooldownMask.transform, "", 40, new Color(1f, 0.86f, 0.32f));
            SkillUiKit.Stretch(slotCooldownNum.rectTransform);

            // Thanh trạng thái (SẴN SÀNG / ĐANG HOẠT ĐỘNG / ĐANG ĐẶT CHIÊU / BẪY / HỒI CHIÊU) nằm trong Hình Bình Hành ở đáy
            slotStateBg = SkillUiKit.NewParallelogram("StateBadge", slotRoot.transform,
                new Color(0.06f, 0.27f, 0.18f, 0.96f), new Color(0.28f, 0.94f, 0.58f, 1f), 8f, true, out slotStateBorder);
            SkillUiKit.Place(slotStateBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(162f, 24f));
            slotState = SkillUiKit.NewText("State", slotStateBg.transform, SkillLocalization.Get("hud_state_ready"), 11, new Color(0.55f, 1f, 0.75f));
            slotState.resizeTextForBestFit = true;
            slotState.resizeTextMinSize = 8;
            slotState.resizeTextMaxSize = 11;
            SkillUiKit.Stretch(slotState.rectTransform, 4f);

            var btn = slotRoot.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            slotRoot.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();
            btn.onClick.AddListener(ToggleSlotCardInspectPopup);
            slotRoot.gameObject.AddComponent<SkillHoverScale>().hoverScale = 1.04f;
        }

        private void ToggleSlotCardInspectPopup()
        {
            if (ctrl == null || chipCardPopup == null) return;
            // Nếu đang lăn bi và Phanh Từ Trường đang chờ bấm [F], click vào ô kỹ năng sẽ kích hoạt Phanh Khẩn Cấp ngay lập tức!
            if (ctrl.IsLocalMagneticAnchorManualStopReady)
            {
                ctrl.TriggerLocalManualAnchorStop();
                return;
            }
            if (chipCardPopup.gameObject.activeSelf && pinnedBySlotClick)
            {
                pinnedBySlotClick = false;
                chipCardPopup.gameObject.SetActive(false);
                SkillAudio.PlayCardSelectFlip(0.92f);
                return;
            }

            int idx = ctrl.LocalPlayerIndex;
            var p = ctrl.GetPlayer(idx);
            var def = SkillDefinitions.Get(p.Skill);
            if (def == null) return;

            pinnedBySlotClick = true;
            hoveredChipSkill = p.Skill;
            hoveredChipIsOpponent = false;
            SkillAudio.PlayCardSelectFlip(1.04f);

            chipCardPopup.sizeDelta = new Vector2(316f, 488f);
            chipCardPopupImg.rectTransform.sizeDelta = new Vector2(292f, 419f);
            chipCardPopupCaption.rectTransform.sizeDelta = new Vector2(296f, 44f);
            chipCardPopupImg.sprite = SkillDefinitions.CardSprite(p.Skill);
            SkillLocalization.AttachOrUpdateCardOverlay(chipCardPopupImg, p.Skill);

            int trapRem = ctrl.TrapRemainingOf(idx);
            bool buffActive = ctrl.ArmedOwner == idx && ctrl.ArmedBuff == p.Skill && p.Skill != SkillId.None;
            bool placing = ctrl.IsPlayerPlacing(idx);
            string st = placing ? SkillLocalization.Get("hud_state_placing")
                      : buffActive ? SkillLocalization.Get("hud_state_active")
                      : trapRem > 0 ? SkillLocalization.Format("hud_state_trap_turns", trapRem)
                      : (p.Cooldown > 0 ? SkillLocalization.Format("hud_state_cooldown_turns", p.Cooldown) : SkillLocalization.Get("hud_state_ready"));

            chipCardPopupCaption.text = $"{SkillLocalization.SkillName(p.Skill)} • {st}\n<size=11><color=#9EE8FF>[F] {SkillLocalization.Get("hud_slot_header")} • ESC / Click</color></size>";

            Vector3 worldLeft = slotRoot.rectTransform.TransformPoint(new Vector3(-slotRoot.rectTransform.rect.width * 0.5f - 18f, slotRoot.rectTransform.rect.height * 0.5f, 0f));
            Vector2 localPt = root.InverseTransformPoint(worldLeft);
            chipCardPopup.anchorMin = chipCardPopup.anchorMax = new Vector2(0.5f, 0.5f);
            chipCardPopup.pivot = new Vector2(1f, 0.5f);
            chipCardPopup.anchoredPosition = new Vector2(localPt.x, Mathf.Clamp(localPt.y + 40f, -180f, 180f));
            chipCardPopup.gameObject.SetActive(true);
            chipCardPopup.SetAsLastSibling();
        }

        private void BuildOpponentChip()
        {
            // Gắn trực tiếp vào PlayerLeftPanel / PlayerRightPanel để ăn khớp 100% với vị trí thanh tên 2 bên
            var hud = GameplayHUD.Instance != null ? GameplayHUD.Instance : FindObjectOfType<GameplayHUD>();
            Transform selfParent = hud != null && hud.PlayerLeftPanel != null ? hud.PlayerLeftPanel.transform : root;
            Transform oppParent = hud != null && hud.PlayerRightPanel != null ? hud.PlayerRightPanel.transform : root;

            // Dọn các chip & khiên cũ nếu từng tồn tại từ ván trước để tránh đè chồng
            if (selfParent != null)
            {
                for (int i = selfParent.childCount - 1; i >= 0; i--)
                {
                    var ch = selfParent.GetChild(i);
                    if (ch != null && (ch.name == "LocalSkillChip" || ch.name == "AegisParallelogramShield")) Destroy(ch.gameObject);
                }
            }
            if (oppParent != null)
            {
                for (int i = oppParent.childCount - 1; i >= 0; i--)
                {
                    var ch = oppParent.GetChild(i);
                    if (ch != null && (ch.name == "OpponentSkillChip" || ch.name == "AegisParallelogramShield")) Destroy(ch.gameObject);
                }
            }

            Vector2 anchor = hud != null ? new Vector2(0.5f, 0f) : new Vector2(1f, 1f);
            Vector2 selfPos = hud != null ? new Vector2(0f, -6f) : new Vector2(-30f, -158f);
            Vector2 oppPos = hud != null ? new Vector2(0f, -6f) : new Vector2(-30f, -158f);
            Vector2 pivot = new Vector2(0.5f, 1f);

            selfChipRoot = BuildSkillChip("LocalSkillChip", selfParent, anchor, selfPos, pivot, true,
                out selfChipBorder, out selfIcon, out selfName, out selfStateBg, out selfStateBorder, out selfState, isOpponent: false);

            oppChipRoot = BuildSkillChip("OpponentSkillChip", oppParent, anchor, oppPos, pivot, false,
                out oppChipBorder, out oppIcon, out oppName, out oppStateBg, out oppStateBorder, out oppState, isOpponent: true);

            // Tạo Lớp Khiên Đa Giác 3D Xanh-Trắng Công Nghệ trong suốt (Hình Bình Hành) phủ đè trực tiếp lên thẻ tên Trái & Phải
            if (hud != null && hud.PlayerLeftPanel != null)
            {
                selfNameCardShield = AegisParallelogramShieldGraphic.CreateOverlay(hud.PlayerLeftPanel.transform, isLeftCard: true);
                var leftEmoji = hud.PlayerLeftPanel.transform.Find("EmojiReactionBubble");
                if (leftEmoji != null) leftEmoji.SetAsLastSibling();
            }
            if (hud != null && hud.PlayerRightPanel != null)
            {
                oppNameCardShield = AegisParallelogramShieldGraphic.CreateOverlay(hud.PlayerRightPanel.transform, isLeftCard: false);
                var rightEmoji = hud.PlayerRightPanel.transform.Find("EmojiReactionBubble");
                if (rightEmoji != null) rightEmoji.SetAsLastSibling();
            }

            // Popup lá bài lớn khi rê chuột vào chip hoặc click vào khung kỹ năng bên phải
            chipCardPopup = SkillUiKit.NewRect("ChipCardHoverPopup", root);
            SkillUiKit.Place(chipCardPopup, new Vector2(0.5f, 1f), new Vector2(0f, -175f), new Vector2(270f, 412f), new Vector2(0.5f, 1f));
            var bg = SkillUiKit.NewImage("Bg", chipCardPopup, new Color(0.05f, 0.03f, 0.02f, 0.96f), SkillUiKit.GetRoundedRectSprite(), true);
            bg.type = Image.Type.Sliced;
            bg.preserveAspect = false;
            SkillUiKit.Stretch(bg.rectTransform);
            var bgBtn = bg.gameObject.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bg.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();
            bgBtn.onClick.AddListener(() =>
            {
                pinnedBySlotClick = false;
                if (chipCardPopup != null) chipCardPopup.gameObject.SetActive(false);
            });
            var bgBorder = SkillUiKit.NewImage("Border", chipCardPopup, SkillUiKit.AmberBright, SkillUiKit.GetRoundedBorderSprite());
            bgBorder.type = Image.Type.Sliced;
            bgBorder.preserveAspect = false;
            SkillUiKit.Stretch(bgBorder.rectTransform);

            chipCardPopupImg = SkillUiKit.NewImage("Card", chipCardPopup, Color.white);
            SkillUiKit.Place(chipCardPopupImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(250f, 359f), new Vector2(0.5f, 1f));
            chipCardPopupImg.preserveAspect = true;
            chipCardPopupCaption = SkillUiKit.NewText("Caption", chipCardPopup, "", 13, SkillUiKit.AmberBright);
            chipCardPopupCaption.supportRichText = true;
            SkillUiKit.Place(chipCardPopupCaption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(254f, 34f));
            chipCardPopup.gameObject.SetActive(false);
        }

        private SkewedPanelGraphic BuildSkillChip(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 pivot, bool leanRight,
            out BorderProgressGraphic border, out Image icon, out Text title,
            out SkewedPanelGraphic stateBadgeBg, out BorderProgressGraphic stateBadgeBorder, out Text state, bool isOpponent)
        {
            var chip = SkillUiKit.NewParallelogram(name, parent,
                new Color(0.06f, 0.10f, 0.18f, 0.95f), SkillUiKit.Amber, 14f, leanRight, out border, true);
            SkillUiKit.Place(chip.rectTransform, anchor, pos, new Vector2(304f, 48f), pivot);

            icon = SkillUiKit.NewImage("Icon", chip.transform, Color.white);
            SkillUiKit.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(36f, 36f));

            title = SkillUiKit.NewText("Name", chip.transform, "", 12, SkillUiKit.Cream, FontStyle.Bold, TextAnchor.MiddleLeft);
            SkillUiKit.Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(114f, 9f), new Vector2(124f, 18f));
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 9;
            title.resizeTextMaxSize = 12;

            // Khung Hình Bình Hành bọc quanh trạng thái (SẴN SÀNG / ĐANG HOẠT ĐỘNG / BẪY / HỒI)
            stateBadgeBg = SkillUiKit.NewParallelogram("StateBadge", chip.transform,
                new Color(0.06f, 0.27f, 0.18f, 0.96f), new Color(0.28f, 0.94f, 0.58f, 1f), 6f, leanRight, out stateBadgeBorder);
            SkillUiKit.Place(stateBadgeBg.rectTransform, new Vector2(0f, 0.5f), new Vector2(138f, -10f), new Vector2(168f, 19f));

            state = SkillUiKit.NewText("State", stateBadgeBg.transform, "", 10, new Color(0.55f, 1f, 0.7f), FontStyle.Bold, TextAnchor.MiddleCenter);
            state.resizeTextForBestFit = true;
            state.resizeTextMinSize = 8;
            state.resizeTextMaxSize = 10;
            SkillUiKit.Stretch(state.rectTransform, 3f);

            var hover = chip.gameObject.AddComponent<SkillHoverScale>();
            hover.hoverScale = 1.04f;
            hover.onEnter = () => ShowChipPopup(chip.rectTransform, isOpponent);
            hover.onExit = () => { if (chipCardPopup != null && !pinnedBySlotClick) chipCardPopup.gameObject.SetActive(false); };
            return chip;
        }

        private void ShowChipPopup(RectTransform chipRt, bool isOpponent)
        {
            if (ctrl == null || chipCardPopup == null) return;
            int idx = isOpponent ? 1 - ctrl.LocalPlayerIndex : ctrl.LocalPlayerIndex;
            var p = ctrl.GetPlayer(idx);
            var def = SkillDefinitions.Get(p.Skill);
            if (def == null) return;

            pinnedBySlotClick = false;
            hoveredChipSkill = p.Skill;
            hoveredChipIsOpponent = isOpponent;
            chipCardPopup.sizeDelta = new Vector2(270f, 412f);
            chipCardPopupImg.rectTransform.sizeDelta = new Vector2(250f, 359f);
            chipCardPopupCaption.rectTransform.sizeDelta = new Vector2(254f, 34f);
            chipCardPopupImg.sprite = SkillDefinitions.CardSprite(p.Skill);
            SkillLocalization.AttachOrUpdateCardOverlay(chipCardPopupImg, p.Skill);
            int trapRem = ctrl.TrapRemainingOf(idx);
            bool buffActive = ctrl.ArmedOwner == idx && ctrl.ArmedBuff == p.Skill && p.Skill != SkillId.None;
            string st = buffActive ? SkillLocalization.Get("hud_state_active")
                      : trapRem > 0 ? SkillLocalization.Format("hud_state_trap_turns", trapRem)
                      : (p.Cooldown > 0 ? SkillLocalization.Format("hud_state_cooldown_turns", p.Cooldown) : SkillLocalization.Get("hud_state_ready"));
            string who = isOpponent ? SkillLocalization.Get("hud_opp_prefix") : SkillLocalization.Get("hud_you_prefix");
            chipCardPopupCaption.text = $"{who}{SkillLocalization.SkillName(p.Skill)} • {st}";

            Vector3 worldBottom = chipRt.TransformPoint(new Vector3(0f, -chipRt.rect.height * 0.5f - 8f, 0f));
            Vector2 localPt = root.InverseTransformPoint(worldBottom);
            chipCardPopup.anchorMin = chipCardPopup.anchorMax = new Vector2(0.5f, 0.5f);
            chipCardPopup.pivot = new Vector2(0.5f, 1f);
            chipCardPopup.anchoredPosition = new Vector2(Mathf.Clamp(localPt.x, -620f, 620f), localPt.y);
            chipCardPopup.gameObject.SetActive(true);
            chipCardPopup.SetAsLastSibling();
        }

        private void BuildTrapPhaseBar()
        {
            trapBar = SkillUiKit.NewRect("TrapPhaseBar", root);
            // Hạ thấp xuống y = -194f để nằm hoàn toàn bên dưới Thẻ Tên Cơ Thủ, Bảng Tỉ Số và 2 Thẻ Tuyệt Kỹ (LocalSkillChip / OpponentSkillChip)
            SkillUiKit.Place(trapBar, new Vector2(0.5f, 1f), new Vector2(0f, -194f), new Vector2(660f, 64f));
            trapBarBg = SkillUiKit.NewParallelogram("Bg", trapBar, new Color(0.08f, 0.05f, 0.14f, 0.95f), new Color(1f, 0.72f, 0.2f, 1f), 16f, true, out trapBarBorder);
            SkillUiKit.Stretch(trapBarBg.rectTransform);

            trapBarTitle = SkillUiKit.NewText("Title", trapBar, "", 16, new Color(1f, 0.86f, 0.32f));
            SkillUiKit.Place(trapBarTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(640f, 24f));

            trapBarSub = SkillUiKit.NewText("Sub", trapBar, "", 12, new Color(0.86f, 0.92f, 1f), FontStyle.Normal);
            SkillUiKit.Place(trapBarSub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(640f, 20f));

            var fillBg = SkillUiKit.NewImage("FillBg", trapBar, new Color(0f, 0f, 0f, 0.5f));
            SkillUiKit.Place(fillBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 7f), new Vector2(610f, 6f));
            trapBarFill = SkillUiKit.NewImage("Fill", fillBg.transform, new Color(1f, 0.75f, 0.18f, 1f));
            trapBarFill.rectTransform.anchorMin = new Vector2(0f, 0f);
            trapBarFill.rectTransform.anchorMax = new Vector2(1f, 1f);
            trapBarFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            trapBarFill.rectTransform.offsetMin = Vector2.zero;
            trapBarFill.rectTransform.offsetMax = Vector2.zero;
            trapBar.gameObject.SetActive(false);
        }

        private void BuildPlacementHintBar()
        {
            hintBar = SkillUiKit.NewRect("PlacementHintBar", root);
            SkillUiKit.Place(hintBar, new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(820f, 44f));
            var bg = SkillUiKit.NewParallelogram("Bg", hintBar, new Color(0.05f, 0.11f, 0.2f, 0.95f), new Color(0.28f, 0.88f, 1f, 1f), 12f, true, out _);
            SkillUiKit.Stretch(bg.rectTransform);
            hintText = SkillUiKit.NewText("Text", hintBar, "", 14, Color.white);
            SkillUiKit.Stretch(hintText.rectTransform, 8f);
            hintBar.gameObject.SetActive(false);
        }

        private void BuildTacticalBottomBar()
        {
            // Thanh HUD Chiến Thuật Hình Bình Hành ở cạnh dưới màn hình (dành riêng cho Phanh Từ Trường #06 & Mắt Thần Tiên Tri #07)
            tacticalBottomBar = SkillUiKit.NewRect("TacticalBottomBar", root);
            SkillUiKit.Place(tacticalBottomBar, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(860f, 46f));

            // 2 dải chéo kim loại // ở hai đầu thanh (matching 100% hình minh họa)
            tacticalLeftStrip1 = SkillUiKit.NewParallelogram("LeftStrip1", tacticalBottomBar,
                new Color(1f, 0.22f, 0.38f, 0.96f), new Color(0.92f, 0.96f, 1f, 0.9f), 13f, true, out _);
            SkillUiKit.Place(tacticalLeftStrip1.rectTransform, new Vector2(0f, 0.5f), new Vector2(-22f, 0f), new Vector2(10f, 44f));

            tacticalLeftStrip2 = SkillUiKit.NewParallelogram("LeftStrip2", tacticalBottomBar,
                new Color(0.88f, 0.95f, 1f, 0.94f), new Color(1f, 0.35f, 0.52f, 0.9f), 13f, true, out _);
            SkillUiKit.Place(tacticalLeftStrip2.rectTransform, new Vector2(0f, 0.5f), new Vector2(-9f, 0f), new Vector2(8f, 44f));

            tacticalRightStrip1 = SkillUiKit.NewParallelogram("RightStrip1", tacticalBottomBar,
                new Color(0.88f, 0.95f, 1f, 0.94f), new Color(1f, 0.35f, 0.52f, 0.9f), 13f, true, out _);
            SkillUiKit.Place(tacticalRightStrip1.rectTransform, new Vector2(1f, 0.5f), new Vector2(9f, 0f), new Vector2(8f, 44f));

            tacticalRightStrip2 = SkillUiKit.NewParallelogram("RightStrip2", tacticalBottomBar,
                new Color(1f, 0.22f, 0.38f, 0.96f), new Color(0.92f, 0.96f, 1f, 0.9f), 13f, true, out _);
            SkillUiKit.Place(tacticalRightStrip2.rectTransform, new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(10f, 44f));

            tacticalBarBg = SkillUiKit.NewParallelogram("Bg", tacticalBottomBar,
                new Color(0.24f, 0.04f, 0.10f, 0.96f), new Color(1f, 0.28f, 0.44f, 1f), 14f, true, out tacticalBarBorder, true);
            SkillUiKit.Stretch(tacticalBarBg.rectTransform);

            tacticalIcon = SkillUiKit.NewImage("SkillIcon", tacticalBottomBar, Color.white);
            SkillUiKit.Place(tacticalIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(34f, 34f));

            tacticalText = SkillUiKit.NewText("TelemetryText", tacticalBottomBar, "", 13, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            tacticalText.supportRichText = true;
            tacticalText.resizeTextForBestFit = true;
            tacticalText.resizeTextMinSize = 10;
            tacticalText.resizeTextMaxSize = 14;
            SkillUiKit.Place(tacticalText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(772f, 38f));

            var btn = tacticalBarBg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            tacticalBarBg.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();
            btn.onClick.AddListener(() =>
            {
                if (ctrl != null && ctrl.IsLocalMagneticAnchorManualStopReady)
                {
                    ctrl.TriggerLocalManualAnchorStop();
                }
            });

            tacticalBottomBar.gameObject.SetActive(false);
        }

        private void BuildMirageWarning()
        {
            // Lớp phủ tầm nhìn màu tím nhạt + mây sương mù ảo ảnh trôi lượn lờ toàn màn hình
            mirageVisionOverlay = MirageVisionOverlayGraphic.CreateOverlay(root);

            mirageBar = SkillUiKit.NewRect("MirageWarning", root);
            SkillUiKit.Place(mirageBar, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(620f, 34f));
            var bg = SkillUiKit.NewParallelogram("Bg", mirageBar, new Color(0.20f, 0.08f, 0.32f, 0.92f), new Color(0.76f, 0.52f, 1f, 1f), 10f, true, out _);
            SkillUiKit.Stretch(bg.rectTransform);
            mirageText = SkillUiKit.NewText("Text", mirageBar, SkillLocalization.Get("hud_mirage_warning"), 12, new Color(0.92f, 0.82f, 1f));
            SkillUiKit.Stretch(mirageText.rectTransform, 6f);
            mirageBar.gameObject.SetActive(false);
        }

        private void BuildActivationBanner()
        {
            activateBanner = SkillUiKit.NewRect("SkillActivateBanner", root);
            SkillUiKit.Stretch(activateBanner);
            bannerGroup = activateBanner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;

            // Lớp nền tối nhẹ ở trung tâm màn hình để tôn bật lá bài xoay 3D
            bannerBackdrop = SkillUiKit.NewImage("CenterBackdrop", activateBanner, new Color(0.02f, 0.04f, 0.09f, 0.56f), SkillUiKit.GetRoundedRectSprite());
            bannerBackdrop.type = Image.Type.Sliced;
            SkillUiKit.Place(bannerBackdrop.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(760f, 520f));

            // Vòng sóng xung kích (Shockwave Ring) bùng nổ khi thẻ bài lật ngửa hoàn tất
            bannerShockwave = SkillUiKit.NewImage("ShockwaveRing", activateBanner, SkillUiKit.AmberBright, SkillUiKit.GetRoundedBorderSprite());
            bannerShockwave.type = Image.Type.Sliced;
            SkillUiKit.Place(bannerShockwave.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 64f), new Vector2(260f, 368f));

            // Cụm giữ lá bài trung tâm (xoay 3D quanh trục Y)
            bannerCardHolder = SkillUiKit.NewRect("CardHolder3D", activateBanner);
            SkillUiKit.Place(bannerCardHolder, new Vector2(0.5f, 0.5f), new Vector2(0f, 64f), new Vector2(248f, 356f));

            bannerCardGlow = SkillUiKit.NewImage("CardGlow", bannerCardHolder, SkillUiKit.AmberBright, SkillUiKit.GetRoundedBorderSprite());
            bannerCardGlow.type = Image.Type.Sliced;
            SkillUiKit.Stretch(bannerCardGlow.rectTransform, -10f);

            bannerCard = SkillUiKit.NewImage("Card", bannerCardHolder, Color.white);
            SkillUiKit.Stretch(bannerCard.rectTransform);
            bannerCard.preserveAspect = true;

            // Cụm bảng thông tin Hình Bình Hành kép phía dưới lá bài
            bannerPlaque = SkillUiKit.NewRect("InfoPlaque", activateBanner);
            SkillUiKit.Place(bannerPlaque, new Vector2(0.5f, 0.5f), new Vector2(0f, -168f), new Vector2(650f, 108f));

            bannerPlaqueBg = SkillUiKit.NewParallelogram("Bg", bannerPlaque,
                new Color(0.05f, 0.09f, 0.17f, 0.97f), SkillUiKit.AmberBright, 20f, true, out bannerPlaqueBorder);
            SkillUiKit.Stretch(bannerPlaqueBg.rectTransform);

            bannerBadgeBg = SkillUiKit.NewParallelogram("SkillBadge", bannerPlaque,
                new Color(0.28f, 0.16f, 0.03f, 0.98f), SkillUiKit.AmberBright, 10f, true, out bannerBadgeBorder);
            SkillUiKit.Place(bannerBadgeBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 2f), new Vector2(260f, 26f));
            bannerBadgeText = SkillUiKit.NewText("BadgeText", bannerBadgeBg.transform, "", 12, SkillUiKit.AmberBright, FontStyle.Bold, TextAnchor.MiddleCenter);
            SkillUiKit.Stretch(bannerBadgeText.rectTransform, 4f);

            bannerTitle = SkillUiKit.NewText("Title", bannerPlaque, "", 24, SkillUiKit.Cream, FontStyle.Bold, TextAnchor.MiddleCenter);
            SkillUiKit.Place(bannerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -29f), new Vector2(590f, 30f));
            bannerTitle.resizeTextForBestFit = true;
            bannerTitle.resizeTextMinSize = 15;
            bannerTitle.resizeTextMaxSize = 24;

            bannerSub = SkillUiKit.NewText("Sub", bannerPlaque, "", 13, SkillUiKit.AmberBright, FontStyle.Bold, TextAnchor.MiddleCenter);
            SkillUiKit.Place(bannerSub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(590f, 22f));

            bannerDesc = SkillUiKit.NewText("Desc", bannerPlaque, "", 12, new Color(0.84f, 0.92f, 1f, 0.95f), FontStyle.Normal, TextAnchor.MiddleCenter);
            SkillUiKit.Place(bannerDesc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -81f), new Vector2(590f, 22f));
            bannerDesc.resizeTextForBestFit = true;
            bannerDesc.resizeTextMinSize = 10;
            bannerDesc.resizeTextMaxSize = 12;

            activateBanner.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (ctrl == null) return;
            if (slotHeaderText != null) slotHeaderText.text = SkillLocalization.Get("hud_slot_header");
            if (mirageText != null) mirageText.text = SkillLocalization.Get("hud_mirage_warning");

            int local = ctrl.LocalPlayerIndex;
            var me = ctrl.GetPlayer(local);
            var def = SkillDefinitions.Get(me.Skill);
            if (def != null)
            {
                slotRoot.gameObject.SetActive(true);
                slotCard.sprite = SkillDefinitions.CardSprite(me.Skill);
                slotCard.preserveAspect = true;
                SkillLocalization.AttachOrUpdateCardOverlay(slotCard, me.Skill);
                // Đảm bảo lớp tối hồi chiêu + số lượt màu vàng luôn nằm TRÊN CÙNG (không bị LocalizedCardOverlay che mất!)
                if (slotCooldownMask != null) slotCooldownMask.transform.SetAsLastSibling();

                int myTrapRem = ctrl.TrapRemainingOf(local);
                bool usable = ctrl.CanLocalActivateNow();
                bool placing = ctrl.PlacementActive;
                bool armed = ctrl.ArmedBuff == me.Skill && ctrl.ArmedOwner == local && me.Skill != SkillId.None;

                slotCooldownMask.gameObject.SetActive(me.Cooldown > 0 && myTrapRem <= 0 && !armed);
                slotCooldownNum.text = me.Cooldown > 0 ? me.Cooldown.ToString() : "";

                if (placing)
                {
                    SetSlotBadgeStyle(
                        SkillLocalization.Get("hud_state_placing"),
                        new Color(0.05f, 0.23f, 0.33f, 0.96f),
                        new Color(0.22f, 0.86f, 1f, 1f),
                        new Color(0.65f, 0.95f, 1f, 1f),
                        new Color(0.22f, 0.86f, 1f, 1f));
                }
                else if (armed)
                {
                    if (me.Skill == SkillId.MagneticAnchor)
                    {
                        SetSlotBadgeStyle(
                            SkillLocalization.Get("hud_state_brake_now"),
                            new Color(0.45f, 0.05f, 0.14f, 0.98f),
                            new Color(1f, 0.28f, 0.44f, 1f),
                            new Color(1f, 0.92f, 0.96f, 1f),
                            new Color(1f, 0.28f, 0.44f, 1f));
                    }
                    else
                    {
                        SetSlotBadgeStyle(
                            SkillLocalization.Get("hud_state_active"),
                            new Color(0.32f, 0.20f, 0.04f, 0.96f),
                            new Color(1f, 0.84f, 0.26f, 1f),
                            new Color(1f, 0.93f, 0.52f, 1f),
                            new Color(1f, 0.84f, 0.26f, 1f));
                    }
                }
                else if (myTrapRem > 0)
                {
                    SetSlotBadgeStyle(
                        SkillLocalization.Format("hud_state_trap_turns", myTrapRem),
                        new Color(0.21f, 0.09f, 0.34f, 0.96f),
                        new Color(0.76f, 0.45f, 1f, 1f),
                        new Color(0.92f, 0.78f, 1f, 1f),
                        new Color(0.76f, 0.45f, 1f, 1f));
                }
                else if (me.Cooldown > 0)
                {
                    SetSlotBadgeStyle(
                        SkillLocalization.Format("hud_state_cooldown_turns", me.Cooldown),
                        new Color(0.11f, 0.14f, 0.20f, 0.96f),
                        new Color(0.45f, 0.52f, 0.65f, 0.9f),
                        new Color(0.74f, 0.80f, 0.88f, 1f),
                        new Color(0.32f, 0.38f, 0.48f, 0.85f));
                }
                else if (usable)
                {
                    SetSlotBadgeStyle(
                        SkillLocalization.Get("hud_state_ready"),
                        new Color(0.06f, 0.27f, 0.18f, 0.96f),
                        new Color(0.28f, 0.94f, 0.58f, 1f),
                        new Color(0.58f, 1f, 0.78f, 1f),
                        def.Color);
                }
                else
                {
                    string waitLabel = def.CanUseEndOfTurn && !def.CanUseOwnTurn
                        ? SkillLocalization.Get("hud_state_wait_end")
                        : SkillLocalization.Get("hud_state_wait_turn");
                    SetSlotBadgeStyle(
                        waitLabel,
                        new Color(0.14f, 0.16f, 0.24f, 0.96f),
                        new Color(0.52f, 0.62f, 0.78f, 0.9f),
                        new Color(0.80f, 0.86f, 0.95f, 1f),
                        new Color(0.45f, 0.55f, 0.72f, 0.85f));
                }
            }
            else
            {
                slotRoot.gameObject.SetActive(false);
            }

            RefreshSkillChip(local, selfChipRoot, selfChipBorder, selfIcon, selfName, selfStateBg, selfStateBorder, selfState);
            RefreshSkillChip(1 - local, oppChipRoot, oppChipBorder, oppIcon, oppName, oppStateBg, oppStateBorder, oppState);

            bool selfAegis = ctrl.ArmedBuff == SkillId.AegisShield && ctrl.ArmedOwner == local;
            bool oppAegis = ctrl.ArmedBuff == SkillId.AegisShield && ctrl.ArmedOwner == (1 - local);
            if (selfNameCardShield != null) selfNameCardShield.SetShieldActive(selfAegis);
            if (oppNameCardShield != null) oppNameCardShield.SetShieldActive(oppAegis);

            bool blindingLocal = ctrl.IsMirageBlindingLocal();
            bool mirageOnTable = ctrl.IsMirageActiveOnTable();
            bool oraclePiercing = ctrl.IsLocalOracleSightArmed;
            mirageBar.gameObject.SetActive(blindingLocal && !oraclePiercing);
            if (mirageVisionOverlay != null)
            {
                mirageVisionOverlay.SetTargetIntensity(blindingLocal ? (oraclePiercing ? 0.45f : 1.0f) : (mirageOnTable ? 0.68f : 0f));
            }
        }

        public static void TriggerAegisCardShatter(int owner)
        {
            if (Instance == null || Instance.ctrl == null) return;
            int local = Instance.ctrl.LocalPlayerIndex;
            var targetShield = (owner == local) ? Instance.selfNameCardShield : Instance.oppNameCardShield;
            if (targetShield != null)
            {
                targetShield.PlayShatterAndHide();
            }
        }

        private void SetSlotBadgeStyle(string label, Color badgeFill, Color badgeBorder, Color textColor, Color outerBorderColor)
        {
            if (slotState != null)
            {
                slotState.text = label;
                slotState.color = textColor;
            }
            if (slotStateBg != null)
            {
                slotStateBg.color = badgeFill;
                slotStateBg.SetAllDirty();
            }
            if (slotStateBorder != null)
            {
                slotStateBorder.SetBaseColor(badgeBorder);
                slotStateBorder.SetAllDirty();
            }
            if (slotBorder != null)
            {
                slotBorder.color = outerBorderColor;
            }
        }

        private void RefreshSkillChip(int playerIdx, SkewedPanelGraphic chipRoot, BorderProgressGraphic chipBorder,
            Image icon, Text title, SkewedPanelGraphic stateBg, BorderProgressGraphic stateBorder, Text state)
        {
            if (chipRoot == null) return;
            var p = ctrl.GetPlayer(playerIdx);
            var def = SkillDefinitions.Get(p.Skill);
            if (def == null)
            {
                chipRoot.gameObject.SetActive(false);
                return;
            }

            chipRoot.gameObject.SetActive(true);
            icon.sprite = SkillDefinitions.IconSprite(p.Skill);
            title.text = SkillLocalization.SkillShortName(p.Skill);

            int trapRem = ctrl.TrapRemainingOf(playerIdx);
            bool armed = ctrl.ArmedOwner == playerIdx && ctrl.ArmedBuff == p.Skill && p.Skill != SkillId.None;
            bool placing = ctrl.IsPlayerPlacing(playerIdx);

            if (placing)
            {
                state.text = SkillLocalization.Get("hud_state_placing");
                state.color = new Color(0.65f, 0.95f, 1f, 1f);
                stateBg.color = new Color(0.05f, 0.23f, 0.33f, 0.96f);
                stateBorder.SetBaseColor(new Color(0.22f, 0.86f, 1f, 1f));
                chipBorder.SetBaseColor(new Color(0.22f, 0.86f, 1f, 1f));
            }
            else if (armed)
            {
                state.text = SkillLocalization.Get("hud_state_active");
                state.color = new Color(1f, 0.93f, 0.52f, 1f);
                stateBg.color = new Color(0.32f, 0.20f, 0.04f, 0.96f);
                stateBorder.SetBaseColor(new Color(1f, 0.84f, 0.26f, 1f));
                chipBorder.SetBaseColor(new Color(1f, 0.84f, 0.26f, 1f));
            }
            else if (trapRem > 0)
            {
                state.text = SkillLocalization.Format("hud_state_trap_turns", trapRem);
                state.color = new Color(0.92f, 0.78f, 1f, 1f);
                stateBg.color = new Color(0.21f, 0.09f, 0.34f, 0.96f);
                stateBorder.SetBaseColor(new Color(0.76f, 0.45f, 1f, 1f));
                chipBorder.SetBaseColor(def.Color);
            }
            else if (p.Cooldown > 0)
            {
                state.text = SkillLocalization.Format("hud_state_cooldown_turns", p.Cooldown);
                state.color = new Color(0.76f, 0.82f, 0.90f, 1f);
                stateBg.color = new Color(0.11f, 0.14f, 0.20f, 0.96f);
                stateBorder.SetBaseColor(new Color(0.45f, 0.52f, 0.65f, 0.9f));
                chipBorder.SetBaseColor(new Color(0.42f, 0.46f, 0.55f, 1f));
            }
            else
            {
                state.text = SkillLocalization.Get("hud_state_ready");
                state.color = new Color(0.58f, 1f, 0.78f, 1f);
                stateBg.color = new Color(0.06f, 0.27f, 0.18f, 0.96f);
                stateBorder.SetBaseColor(new Color(0.28f, 0.94f, 0.58f, 1f));
                chipBorder.SetBaseColor(def.Color);
            }
            stateBg.SetAllDirty();
            stateBorder.SetAllDirty();
            chipBorder.SetAllDirty();
        }

        private void Update()
        {
            if (ctrl == null) return;

            if (pinnedBySlotClick && chipCardPopup != null && chipCardPopup.gameObject.activeSelf)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Escape) || UnityEngine.Input.GetKeyDown(KeyCode.F))
                {
                    pinnedBySlotClick = false;
                    chipCardPopup.gameObject.SetActive(false);
                }
            }

            if (Time.unscaledTime >= nextAutoRefreshTime)
            {
                nextAutoRefreshTime = Time.unscaledTime + 0.25f;
                Refresh();
            }

            if (ctrl.PlacementActive)
            {
                trapBar.gameObject.SetActive(true);
                string sName = SkillLocalization.SkillName(ctrl.PlacementSkill);
                float rem = ctrl.PlacementRemaining;
                int sec = Mathf.Max(1, Mathf.CeilToInt(rem));
                trapBarTitle.text = SkillLocalization.Format("hud_place_your_title", sec, sName);
                trapBarSub.text = SkillLocalization.Get("hud_place_your_sub");
                trapBarFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(rem / 15f), 1f, 1f);
                UpdateSkillTimerTickAudio(rem, sec);
            }
            else if (ctrl.RemotePlacementActive)
            {
                trapBar.gameObject.SetActive(true);
                string sName = SkillLocalization.SkillName(ctrl.RemotePlacementSkill);
                float rem = ctrl.RemotePlacementRemaining;
                int sec = Mathf.Max(1, Mathf.CeilToInt(rem));
                trapBarTitle.text = SkillLocalization.Format("hud_place_opp_title", sec, sName);
                trapBarSub.text = SkillLocalization.Get("hud_place_opp_sub");
                trapBarFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(rem / 15f), 1f, 1f);
                UpdateSkillTimerTickAudio(rem, sec);
            }
            else if (ctrl.TrapPhaseActive)
            {
                trapBar.gameObject.SetActive(true);
                bool mine = ctrl.TrapPhaseOwner == ctrl.LocalPlayerIndex;
                var def = SkillDefinitions.Get(ctrl.GetPlayer(ctrl.TrapPhaseOwner).Skill);
                string sName = def != null ? SkillLocalization.SkillName(def.Id) : "";
                float rem = ctrl.TrapPhaseRemaining;
                int sec = Mathf.Max(1, Mathf.CeilToInt(rem));
                trapBarTitle.text = mine
                    ? SkillLocalization.Format("hud_trap_your_title", sec, sName)
                    : SkillLocalization.Format("hud_trap_opp_title", sec);
                trapBarSub.text = mine
                    ? SkillLocalization.Get("hud_trap_your_sub")
                    : SkillLocalization.Get("hud_trap_opp_sub");
                trapBarFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(rem / 6f), 1f, 1f);
                UpdateSkillTimerTickAudio(rem, sec);
            }
            else
            {
                trapBar.gameObject.SetActive(false);
                if (lastSkillTimerTickSec != -1)
                {
                    lastSkillTimerTickSec = -1;
                    if (Audio.AudioManager.Instance != null) Audio.AudioManager.Instance.StopTimerTick();
                }
            }

            if (mirageBar != null && mirageBar.gameObject.activeSelf)
            {
                float targetMirageY = (trapBar != null && trapBar.gameObject.activeSelf) ? -252f : -190f;
                mirageBar.anchoredPosition = new Vector2(0f, targetMirageY);
            }

            if (ctrl.PlacementActive)
            {
                hintBar.gameObject.SetActive(true);
                hintText.text = ctrl.PlacementHint;
            }
            else
            {
                hintBar.gameObject.SetActive(false);
            }

            UpdateTacticalBottomBar();
            UpdateOracleEyeEmblem();
        }

        private void UpdateSkillTimerTickAudio(float remaining, int wholeSec)
        {
            if (wholeSec != lastSkillTimerTickSec)
            {
                lastSkillTimerTickSec = wholeSec;
                if (remaining > 0f && remaining <= 5f && Audio.AudioManager.Instance != null)
                {
                    Audio.AudioManager.Instance.PlayTimerTick();
                }
            }
        }

        private void UpdateTacticalBottomBar()
        {
            if (tacticalBottomBar == null || ctrl == null) return;

            bool anchorActive = ctrl.IsLocalMagneticAnchorArmed && !ctrl.PlacementActive;
            bool oracleActive = ctrl.IsLocalOracleSightArmed && !ctrl.PlacementActive;

            if (!anchorActive && !oracleActive)
            {
                if (tacticalBottomBar.gameObject.activeSelf)
                    tacticalBottomBar.gameObject.SetActive(false);
                return;
            }

            if (!tacticalBottomBar.gameObject.activeSelf)
                tacticalBottomBar.gameObject.SetActive(true);

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);

            if (anchorActive)
            {
                bool rollingReady = ctrl.IsLocalMagneticAnchorManualStopReady;
                tacticalIcon.sprite = SkillDefinitions.IconSprite(SkillId.MagneticAnchor);
                tacticalText.text = rollingReady
                    ? SkillLocalization.Get("hud_tactical_anchor_roll")
                    : SkillLocalization.Get(SkillMatchController.AnchorManualBrakeMode
                        ? "hud_tactical_anchor_aim_manual" : "hud_tactical_anchor_aim");

                Color bgCol = rollingReady
                    ? Color.Lerp(new Color(0.38f, 0.04f, 0.12f, 0.97f), new Color(0.58f, 0.08f, 0.20f, 0.98f), pulse)
                    : new Color(0.24f, 0.04f, 0.10f, 0.96f);
                Color borderCol = Color.Lerp(new Color(1f, 0.22f, 0.38f, 1f), new Color(0.92f, 0.96f, 1f, 1f), pulse * 0.5f);
                Color stripCrimson = new Color(1f, 0.20f, 0.36f, 0.98f);
                Color stripSilver = new Color(0.90f, 0.96f, 1f, 0.96f);

                tacticalBarBg.color = bgCol;
                tacticalBarBg.SetAllDirty();
                tacticalBarBorder.SetBaseColor(borderCol);
                tacticalBarBorder.SetAllDirty();
                tacticalText.color = Color.Lerp(new Color(1f, 0.92f, 0.95f, 1f), Color.white, pulse);

                SetStripColors(stripCrimson, stripSilver);
            }
            else if (oracleActive)
            {
                tacticalIcon.sprite = SkillDefinitions.IconSprite(SkillId.OracleSight);
                bool locked = AimGuide.OracleTargetPocketed;
                int ballNum = AimGuide.OracleTargetBallNumber;
                int bounces = AimGuide.OracleTotalBounces;

                if (locked && ballNum > 0)
                {
                    tacticalText.text = SkillLocalization.Format("hud_tactical_oracle_locked", ballNum, bounces);
                }
                else if (ballNum > 0)
                {
                    tacticalText.text = SkillLocalization.Format("hud_tactical_oracle_scan_ball", ballNum, bounces);
                }
                else
                {
                    tacticalText.text = SkillLocalization.Format("hud_tactical_oracle_scan", bounces);
                }

                Color bgCol = locked
                    ? Color.Lerp(new Color(0.05f, 0.24f, 0.18f, 0.97f), new Color(0.20f, 0.18f, 0.04f, 0.97f), pulse * 0.6f)
                    : new Color(0.04f, 0.18f, 0.16f, 0.96f);
                Color borderCol = locked
                    ? Color.Lerp(new Color(1f, 0.86f, 0.26f, 1f), new Color(0.20f, 1f, 0.68f, 1f), pulse)
                    : Color.Lerp(new Color(0.16f, 0.92f, 0.68f, 1f), new Color(1f, 0.82f, 0.28f, 1f), pulse * 0.45f);
                Color stripGold = new Color(1f, 0.84f, 0.26f, 0.98f);
                Color stripEmerald = new Color(0.16f, 0.96f, 0.68f, 0.96f);

                tacticalBarBg.color = bgCol;
                tacticalBarBg.SetAllDirty();
                tacticalBarBorder.SetBaseColor(borderCol);
                tacticalBarBorder.SetAllDirty();
                tacticalText.color = locked
                    ? Color.Lerp(new Color(1f, 0.95f, 0.55f, 1f), new Color(0.55f, 1f, 0.82f, 1f), pulse)
                    : new Color(0.86f, 1f, 0.94f, 1f);

                SetStripColors(stripGold, stripEmerald);
            }
        }

        private void SetStripColors(Color primary, Color secondary)
        {
            if (tacticalLeftStrip1 != null) { tacticalLeftStrip1.color = primary; tacticalLeftStrip1.SetAllDirty(); }
            if (tacticalLeftStrip2 != null) { tacticalLeftStrip2.color = secondary; tacticalLeftStrip2.SetAllDirty(); }
            if (tacticalRightStrip1 != null) { tacticalRightStrip1.color = secondary; tacticalRightStrip1.SetAllDirty(); }
            if (tacticalRightStrip2 != null) { tacticalRightStrip2.color = primary; tacticalRightStrip2.SetAllDirty(); }
        }

        public static void ShowToast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            var hud = GameplayHUD.Instance != null ? GameplayHUD.Instance : FindObjectOfType<GameplayHUD>();
            if (hud != null && hud.EventToast != null)
            {
                hud.EventToast.ShowToast(SkillLocalization.Get("hud_slot_header"), msg, SkillUiKit.AmberBright, 2.2f);
            }
        }

        public static void ShowActivationBanner(int owner, SkillId id, bool isLocal)
        {
            if (Instance != null) Instance.ShowActivationBannerInstance(owner, id, null);
        }

        public void ShowActivationBannerInstance(int owner, SkillId id, string playerName)
        {
            var def = SkillDefinitions.Get(id);
            if (def == null) return;
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(PlayBanner(owner == ctrl.LocalPlayerIndex, def, playerName));
        }

        private IEnumerator PlayBanner(bool isLocal, SkillDef def, string playerName)
        {
            if (chipCardPopup != null)
            {
                pinnedBySlotClick = false;
                chipCardPopup.gameObject.SetActive(false);
            }
            activateBanner.gameObject.SetActive(true);
            activateBanner.SetAsLastSibling();
            if (bannerGroup != null) bannerGroup.alpha = 1f;

            string who = string.IsNullOrEmpty(playerName)
                ? (isLocal ? SkillLocalization.Get("hud_You") : SkillLocalization.Get("hud_Opponent"))
                : playerName.ToUpper();

            Color accent = def.Color;
            if (bannerCardGlow != null) bannerCardGlow.color = new Color(accent.r, accent.g, accent.b, 0.92f);
            if (bannerPlaqueBorder != null) { bannerPlaqueBorder.SetBaseColor(accent); bannerPlaqueBorder.SetAllDirty(); }
            if (bannerBadgeBorder != null) { bannerBadgeBorder.SetBaseColor(accent); bannerBadgeBorder.SetAllDirty(); }
            if (bannerBadgeBg != null)
            {
                bannerBadgeBg.color = isLocal ? new Color(0.05f, 0.24f, 0.34f, 0.98f) : new Color(0.32f, 0.14f, 0.04f, 0.98f);
                bannerBadgeBg.SetAllDirty();
            }
            if (bannerBadgeText != null)
            {
                bannerBadgeText.text = $"★ {SkillLocalization.Get("hud_badge_skill")} ★";
                bannerBadgeText.color = isLocal ? new Color(0.55f, 0.96f, 1f, 1f) : SkillUiKit.AmberBright;
            }
            if (bannerTitle != null)
            {
                bannerTitle.text = SkillLocalization.SkillName(def.Id).ToUpper();
                bannerTitle.color = accent;
            }
            if (bannerSub != null)
            {
                bannerSub.text = SkillLocalization.Format("hud_banner_sub", who);
                bannerSub.color = SkillUiKit.AmberBright;
            }
            if (bannerDesc != null)
            {
                bannerDesc.text = SkillLocalization.SkillDescription(def.Id);
            }

            // Pha 1 (0.00 -> 0.58s): Lá bài phóng ra giữa màn hình và xoay 3D 2.5 vòng quanh trục Y (CardBack <-> CardFront)
            Vector2 cardCenterPos = new Vector2(0f, 64f);
            bannerCardHolder.anchoredPosition = cardCenterPos;
            bannerCardHolder.localRotation = Quaternion.identity;
            bannerCardHolder.localScale = Vector3.one * 0.25f;

            if (bannerShockwave != null)
            {
                bannerShockwave.gameObject.SetActive(false);
            }
            if (bannerPlaque != null)
            {
                bannerPlaque.anchoredPosition = new Vector2(0f, -210f);
                bannerPlaque.localScale = new Vector3(0.85f, 0.85f, 1f);
            }

            const float spinDuration = 0.58f;
            const float totalHalfTurns = 5f; // 2.5 vòng (5 nửa vòng): bắt đầu mặt úp -> kết thúc mặt ngửa
            int lastHalfTurnIdx = -1;
            float t = 0f;
            while (t < spinDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / spinDuration);
                float easeOut = 1f - Mathf.Pow(1f - u, 3f);

                float angle = easeOut * totalHalfTurns * 180f;
                float cosA = Mathf.Cos(angle * Mathf.Deg2Rad);
                int halfTurnIdx = Mathf.FloorToInt((angle + 90f) / 180f);
                if (halfTurnIdx != lastHalfTurnIdx)
                {
                    lastHalfTurnIdx = halfTurnIdx;
                    SkillAudio.PlayCardSpinWhoosh(1f - u * 0.6f);
                }

                bool showFront = (halfTurnIdx % 2) == 1;
                bannerCard.sprite = showFront ? SkillDefinitions.CardSprite(def.Id) : SkillDefinitions.CardBackSprite();
                SkillLocalization.AttachOrUpdateCardOverlay(bannerCard, showFront ? def.Id : SkillId.None);

                float scalePop = Mathf.Lerp(0.32f, 1.08f, Mathf.Min(1f, u * 1.35f));
                if (u > 0.75f) scalePop = Mathf.Lerp(1.08f, 1.0f, (u - 0.75f) / 0.25f);

                float xWidth = Mathf.Max(0.04f, Mathf.Abs(cosA));
                bannerCardHolder.localScale = new Vector3(xWidth * scalePop, scalePop, 1f);
                bannerCardHolder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 2f) * 4f * (1f - u));

                if (bannerPlaque != null)
                {
                    float pu = Mathf.Clamp01((u - 0.25f) / 0.75f);
                    float pEase = 1f - Mathf.Pow(1f - pu, 3f);
                    bannerPlaque.anchoredPosition = Vector2.Lerp(new Vector2(0f, -215f), new Vector2(0f, -168f), pEase);
                    bannerPlaque.localScale = Vector3.Lerp(new Vector3(0.86f, 0.86f, 1f), Vector3.one, pEase);
                }
                yield return null;
            }

            // Pha 2: Khóa mặt ngửa + bùng nổ vòng Shockwave ánh sáng
            bannerCard.sprite = SkillDefinitions.CardSprite(def.Id);
            SkillLocalization.AttachOrUpdateCardOverlay(bannerCard, def.Id);
            bannerCardHolder.localScale = Vector3.one;
            bannerCardHolder.localRotation = Quaternion.identity;
            SkillAudio.PlayCardRevealStopSnap();

            if (bannerShockwave != null)
            {
                bannerShockwave.gameObject.SetActive(true);
                bannerShockwave.color = new Color(accent.r, accent.g, accent.b, 0.95f);
                bannerShockwave.rectTransform.localScale = Vector3.one;
            }

            var hud = GameplayHUD.Instance != null ? GameplayHUD.Instance : FindObjectOfType<GameplayHUD>();
            if (hud != null && hud.EventToast != null)
            {
                string whoToast = string.IsNullOrEmpty(playerName)
                    ? (isLocal ? SkillLocalization.Get("hud_You") : SkillLocalization.Get("hud_Opponent"))
                    : playerName;
                hud.EventToast.ShowToast($"[TUYỆT KỸ] {SkillLocalization.SkillName(def.Id)}",
                    SkillLocalization.Format("hud_toast_used", whoToast, def.CooldownTurns), def.Color, 2.5f);
            }

            // Pha 3: Giữ lá bài tỏa sáng giữa màn hình + lan rộng vòng Shockwave (ngắn hơn nếu đang trong pha đặt vị trí trên bàn)
            float hold = 0f;
            float holdDuration = (ctrl != null && ctrl.PlacementActive) ? 0.90f : 1.35f;
            while (hold < holdDuration)
            {
                hold += Time.unscaledDeltaTime;
                float hu = Mathf.Clamp01(hold / holdDuration);
                float pulse = 1f + 0.03f * Mathf.Sin(hold * 7f);
                bannerCardHolder.localScale = new Vector3(pulse, pulse, 1f);

                if (bannerShockwave != null && bannerShockwave.gameObject.activeSelf)
                {
                    float sw = Mathf.Clamp01(hold / 0.48f);
                    float swScale = Mathf.Lerp(1.0f, 1.85f, 1f - Mathf.Pow(1f - sw, 2f));
                    bannerShockwave.rectTransform.localScale = new Vector3(swScale, swScale, 1f);
                    bannerShockwave.color = new Color(accent.r, accent.g, accent.b, (1f - sw) * 0.9f);
                    if (sw >= 1f) bannerShockwave.gameObject.SetActive(false);
                }
                yield return null;
            }

            // Pha 4 (0.32s): Thu nhỏ mượt về phía khung thẻ bài bên phải (nếu là mình) hoặc chip đối thủ (nếu là đối thủ)
            Vector2 targetPos = isLocal ? new Vector2(520f, -20f) : new Vector2(420f, 360f);
            float outro = 0f;
            const float outroDuration = 0.32f;
            while (outro < outroDuration)
            {
                outro += Time.unscaledDeltaTime;
                float ou = Mathf.Clamp01(outro / outroDuration);
                float oEase = ou * ou;
                bannerCardHolder.anchoredPosition = Vector2.Lerp(cardCenterPos, targetPos, oEase);
                bannerCardHolder.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.25f, oEase);
                if (bannerGroup != null) bannerGroup.alpha = 1f - oEase;
                yield return null;
            }

            bannerCardHolder.anchoredPosition = cardCenterPos;
            bannerCardHolder.localScale = Vector3.one;
            if (bannerGroup != null) bannerGroup.alpha = 1f;
            activateBanner.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Lớp Khiên Đa Giác 3D Xanh-Trắng Công Nghệ trong suốt (Hình Bình Hành) phủ đè trực tiếp lên toàn bộ Thẻ Tên người chơi
    /// khi kích hoạt Khiên Miễn Phạt (AegisShield):
    /// - Tự động đọc độ nghiêng hình bình hành của PlayerPanelUI để bao kín 100% thẻ tên.
    /// - Vẽ lưới ô đa giác/lục giác 3D nổi khối (gờ trắng bạc vát cạnh 3D + rãnh năng lượng Xanh Trắng Công Nghệ + lõi kính trong suốt)
    ///   trải đều khắp mặt thẻ tên và cắt chuẩn theo 4 cạnh xiên của hình bình hành.
    /// - Tự động biến mất khi hết hiệu lực (hoặc lóe sáng Xanh-Trắng rồi bung vỡ khi vừa đỡ đòn phạt).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class AegisParallelogramShieldGraphic : MaskableGraphic
    {
        private bool isLeftCard = true;
        private SkewedPanelGraphic hostSkewPanel;
        private bool shieldActive;
        private bool shattering;
        private float shatterTimer;
        private const float ShatterDuration = 0.62f;

        public static AegisParallelogramShieldGraphic CreateOverlay(Transform playerPanelTransform, bool isLeftCard)
        {
            if (playerPanelTransform == null) return null;
            var go = new GameObject("AegisParallelogramShield", typeof(RectTransform), typeof(CanvasRenderer), typeof(AegisParallelogramShieldGraphic));
            go.layer = playerPanelTransform.gameObject.layer;
            go.transform.SetParent(playerPanelTransform, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            // Bao phủ trọn vẹn và nhô nhẹ 4px ra ngoài viền hình bình hành của thẻ tên
            rt.offsetMin = new Vector2(-4f, -4f);
            rt.offsetMax = new Vector2(4f, 4f);
            rt.SetAsLastSibling();

            var shield = go.GetComponent<AegisParallelogramShieldGraphic>();
            shield.isLeftCard = isLeftCard;
            shield.hostSkewPanel = playerPanelTransform.GetComponent<SkewedPanelGraphic>();
            if (shield.hostSkewPanel == null)
            {
                shield.hostSkewPanel = playerPanelTransform.GetComponentInChildren<SkewedPanelGraphic>(true);
            }
            shield.raycastTarget = false;
            go.SetActive(false);
            return shield;
        }

        public void SetShieldActive(bool active)
        {
            if (active)
            {
                shattering = false;
                shatterTimer = 0f;
                shieldActive = true;
                if (!gameObject.activeSelf)
                {
                    gameObject.SetActive(true);
                }
                transform.SetAsLastSibling();
                SetVerticesDirty();
            }
            else if (shieldActive && !shattering)
            {
                shieldActive = false;
                if (gameObject.activeSelf)
                {
                    gameObject.SetActive(false);
                }
            }
        }

        public void PlayShatterAndHide()
        {
            shieldActive = false;
            shattering = true;
            shatterTimer = 0f;
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
            transform.SetAsLastSibling();
            SetVerticesDirty();
        }

        private void Update()
        {
            if (!shieldActive && !shattering) return;
            if (shattering)
            {
                shatterTimer += Time.unscaledDeltaTime;
                if (shatterTimer >= ShatterDuration)
                {
                    shattering = false;
                    gameObject.SetActive(false);
                    return;
                }
            }
            SetVerticesDirty();
        }

        private void ResolveParallelogramInsets(Rect r, out float tl, out float tr, out float bl, out float br)
        {
            if (hostSkewPanel != null &&
                (hostSkewPanel.TopLeftInset > 0.1f || hostSkewPanel.TopRightInset > 0.1f ||
                 hostSkewPanel.BottomLeftInset > 0.1f || hostSkewPanel.BottomRightInset > 0.1f))
            {
                tl = hostSkewPanel.TopLeftInset;
                tr = hostSkewPanel.TopRightInset;
                bl = hostSkewPanel.BottomLeftInset;
                br = hostSkewPanel.BottomRightInset;
                return;
            }
            float defaultSkew = Mathf.Clamp(r.height * 0.34f, 18f, 36f);
            tl = isLeftCard ? 0f : defaultSkew;
            tr = isLeftCard ? defaultSkew : 0f;
            bl = isLeftCard ? defaultSkew : 0f;
            br = isLeftCard ? 0f : defaultSkew;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width < 10f || r.height < 10f) return;

            ResolveParallelogramInsets(r, out float tlInset, out float trInset, out float blInset, out float brInset);

            float tNow = Time.unscaledTime;
            float shatter01 = shattering ? Mathf.Clamp01(shatterTimer / ShatterDuration) : 0f;
            float masterAlpha = shattering ? Mathf.Clamp01(1f - Mathf.Pow(shatter01, 1.5f)) : 1f;
            float flashBoost = shattering ? Mathf.Sin(Mathf.Min(1f, shatter01 * 2.5f) * Mathf.PI) * 0.45f : 0f;

            // 4 đỉnh của Hình Bình Hành bao trọn thẻ tên
            Vector2 pBL = new Vector2(r.xMin + blInset, r.yMin);
            Vector2 pTL = new Vector2(r.xMin + tlInset, r.yMax);
            Vector2 pTR = new Vector2(r.xMax - trInset, r.yMax);
            Vector2 pBR = new Vector2(r.xMax - brInset, r.yMin);

            // 1. Lớp nền kính năng lượng trong suốt phủ đè lên thẻ tên (để vẫn đọc rõ chữ và avatar bên dưới)
            Color fieldTop = new Color(0.28f, 0.96f, 1.0f, (0.09f + flashBoost * 0.25f) * masterAlpha);
            Color fieldBot = new Color(0.10f, 0.78f, 0.92f, (0.05f + flashBoost * 0.20f) * masterAlpha);
            AddQuad(vh, pBL, pTL, pTR, pBR, fieldBot, fieldTop, fieldTop, fieldBot);

            // 2. Lưới Ô Đa Giác / Lục Giác 3D Nổi Khối (3D Extruded Beveled Honeycomb Cells) trải khắp mặt Hình Bình Hành
            //    Mỗi ô gồm:
            //    - Rãnh năng lượng Xanh Trắng Công Nghệ (#32FAFF / #52FFE2)
            //    - Gờ nổi 3D màu Trắng Bạc (#FFFFFF ở cạnh đón sáng trên-trái, #9CC2D8 ở cạnh đổ bóng dưới-phải)
            //    - Bậc vát chìm bên trong (Inner Recessed Chamfer) tạo chiều sâu 3D nổi khối trong suốt
            float cellR = Mathf.Clamp(r.height * 0.23f, 18.5f, 25f);
            float colStep = cellR * 1.52f;
            float rowStep = cellR * 1.74f;

            Vector2 center = r.center;
            int cols = Mathf.CeilToInt(r.width / colStep) + 2;
            int rows = Mathf.CeilToInt(r.height / rowStep) + 2;

            Vector2 lightDir = new Vector2(-0.62f, 0.78f).normalized;

            for (int col = -cols / 2; col <= cols / 2; col++)
            {
                for (int row = -rows / 2; row <= rows / 2; row++)
                {
                    float cx = center.x + col * colStep;
                    float cy = center.y + row * rowStep + ((col & 1) != 0 ? rowStep * 0.5f : 0f);
                    Vector2 cellCenter = new Vector2(cx, cy);

                    // Khi khiên vỡ (shattering), các ô đa giác bung nhẹ ra khỏi tâm thẻ tên
                    if (shattering)
                    {
                        Vector2 fromCenter = cellCenter - center;
                        if (fromCenter.sqrMagnitude > 1f)
                        {
                            cellCenter += fromCenter.normalized * (shatter01 * 26f);
                        }
                    }

                    // Kiểm tra tâm ô nằm trong (hoặc sát biên) hình bình hành
                    if (!IsInsideParallelogram(cellCenter, r, tlInset, trInset, blInset, brInset, cellR * 0.32f))
                        continue;

                    // Sóng ánh sáng công nghệ quét chéo qua các ô đa giác
                    float wavePhase = (cx - r.xMin) * 0.014f + (cy - r.yMin) * 0.018f - tNow * 2.6f;
                    float scanWave = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(wavePhase), 3f);
                    float cellAlpha = (0.44f + 0.34f * scanWave + flashBoost) * masterAlpha;

                    float rOuterGroove = cellR * (0.96f - shatter01 * 0.18f);
                    float rWhiteOuter = cellR * (0.87f - shatter01 * 0.16f);
                    float rWhiteInner = cellR * (0.69f - shatter01 * 0.14f);
                    float rInnerBevel = cellR * (0.61f - shatter01 * 0.12f);

                    Draw3DBeveledHexCell(vh, cellCenter, rOuterGroove, rWhiteOuter, rWhiteInner, rInnerBevel,
                        lightDir, scanWave, cellAlpha, r, tlInset, trInset, blInset, brInset);
                }
            }

            // 3. Khung Hình Bình Hành 3D Kép bao trọn viền ngoài thẻ tên (Trắng Bạc 3D + Rãnh Xanh Trắng Công Nghệ)
            Color frameCyan = new Color(0.22f, 0.98f, 1.0f, (0.90f + flashBoost * 0.1f) * masterAlpha);
            Color frameWhiteTop = new Color(0.98f, 1.0f, 1.0f, 0.92f * masterAlpha);
            Color frameSilverBot = new Color(0.70f, 0.88f, 0.96f, 0.85f * masterAlpha);

            // Viền phát sáng Xanh Trắng ngoài cùng
            AddParallelogramBorder(vh, pBL, pTL, pTR, pBR, 4.8f, frameCyan, frameCyan);
            // Gờ nổi 3D Trắng Bạc chính giữa viền
            AddParallelogramBorder(vh,
                LerpInward(pBL, center, 2.2f),
                LerpInward(pTL, center, 2.2f),
                LerpInward(pTR, center, 2.2f),
                LerpInward(pBR, center, 2.2f),
                2.6f, frameWhiteTop, frameSilverBot);

            // 4. Huy hiệu Khiên Công Nghệ 3D ở góc trên của Hình Bình Hành
            Vector2 emblemPos = isLeftCard
                ? new Vector2(pTL.x + 18f, pTL.y - 6f)
                : new Vector2(pTR.x - 18f, pTR.y - 6f);
            DrawCornerShieldEmblem(vh, emblemPos, 13.5f, frameWhiteTop, frameCyan, masterAlpha);
        }

        private static void Draw3DBeveledHexCell(
            VertexHelper vh,
            Vector2 center,
            float rGroove,
            float rWhiteOut,
            float rWhiteIn,
            float rChamferIn,
            Vector2 lightDir,
            float scanWave,
            float alpha,
            Rect bounds,
            float tlInset, float trInset, float blInset, float brInset)
        {
            const int sides = 6;
            Color cyanGroove = Color.Lerp(
                new Color(0.14f, 0.94f, 0.86f, alpha * 0.72f),
                new Color(0.45f, 1.0f, 0.98f, Mathf.Min(1f, alpha * 0.95f)),
                scanWave);

            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector2 dir0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 dir1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Vector2 edgeNormal = (dir0 + dir1).normalized;

                // Tính độ đón sáng 3D của từng cạnh trong 6 cạnh ô lục giác
                float lit = Vector2.Dot(edgeNormal, lightDir); // -1 .. +1
                Color white3D = lit >= 0f
                    ? Color.Lerp(new Color(0.88f, 0.96f, 1.0f, alpha * 0.76f), new Color(1.0f, 1.0f, 1.0f, Mathf.Min(1f, alpha * 0.92f)), lit)
                    : Color.Lerp(new Color(0.88f, 0.96f, 1.0f, alpha * 0.76f), new Color(0.58f, 0.78f, 0.90f, alpha * 0.68f), -lit);

                // Bậc vát trong (Inner Recessed Chamfer) ngược sáng với gờ ngoài để tạo hốc 3D sâu giống hình mẫu
                Color innerChamfer = lit >= 0f
                    ? new Color(0.18f, 0.86f, 0.94f, alpha * 0.58f)
                    : new Color(0.92f, 0.99f, 1.0f, alpha * 0.66f);

                Vector2 g0 = ClampToParallelogram(center + dir0 * rGroove, bounds, tlInset, trInset, blInset, brInset);
                Vector2 g1 = ClampToParallelogram(center + dir1 * rGroove, bounds, tlInset, trInset, blInset, brInset);
                Vector2 wOut0 = ClampToParallelogram(center + dir0 * rWhiteOut, bounds, tlInset, trInset, blInset, brInset);
                Vector2 wOut1 = ClampToParallelogram(center + dir1 * rWhiteOut, bounds, tlInset, trInset, blInset, brInset);
                Vector2 wIn0 = ClampToParallelogram(center + dir0 * rWhiteIn, bounds, tlInset, trInset, blInset, brInset);
                Vector2 wIn1 = ClampToParallelogram(center + dir1 * rWhiteIn, bounds, tlInset, trInset, blInset, brInset);
                Vector2 cIn0 = ClampToParallelogram(center + dir0 * rChamferIn, bounds, tlInset, trInset, blInset, brInset);
                Vector2 cIn1 = ClampToParallelogram(center + dir1 * rChamferIn, bounds, tlInset, trInset, blInset, brInset);

                // Lớp 1: Rãnh năng lượng Xanh Trắng Công Nghệ giữa các ô
                AddQuad(vh, wOut0, g0, g1, wOut1, cyanGroove, cyanGroove, cyanGroove, cyanGroove);
                // Lớp 2: Gờ khung nổi 3D màu Trắng Bạc
                AddQuad(vh, wIn0, wOut0, wOut1, wIn1, white3D, white3D, white3D, white3D);
                // Lớp 3: Bậc vát chìm bên trong (Inner 3D Bevel)
                AddQuad(vh, cIn0, wIn0, wIn1, cIn1, innerChamfer, innerChamfer, innerChamfer, innerChamfer);
            }
        }

        private static void DrawCornerShieldEmblem(VertexHelper vh, Vector2 center, float radius, Color whiteCol, Color cyanCol, float alpha)
        {
            // Huy hiệu khiên 5 cạnh ở góc trên hình bình hành
            Vector2[] outer = new Vector2[5];
            Vector2[] inner = new Vector2[5];
            float[] angs = { 90f, 20f, -45f, -90f, -135f };
            outer[0] = center + new Vector2(0f, radius);
            outer[1] = center + new Vector2(radius * 0.85f, radius * 0.35f);
            outer[2] = center + new Vector2(radius * 0.62f, -radius * 0.45f);
            outer[3] = center + new Vector2(0f, -radius);
            outer[4] = center + new Vector2(-radius * 0.62f, -radius * 0.45f);
            Vector2 outerLeftTop = center + new Vector2(-radius * 0.85f, radius * 0.35f);

            Vector2[] ptsOut = { outer[0], outer[1], outer[2], outer[3], outer[4], outerLeftTop };
            Color fillCol = new Color(0.10f, 0.72f, 0.90f, 0.65f * alpha);
            for (int i = 0; i < ptsOut.Length; i++)
            {
                Vector2 a = ptsOut[i];
                Vector2 b = ptsOut[(i + 1) % ptsOut.Length];
                Vector2 ia = Vector2.Lerp(center, a, 0.62f);
                Vector2 ib = Vector2.Lerp(center, b, 0.62f);
                AddQuad(vh, center, ia, ib, center, cyanCol, fillCol, fillCol, cyanCol);
                AddQuad(vh, ia, a, b, ib, whiteCol, whiteCol, whiteCol, whiteCol);
            }
        }

        private static bool IsInsideParallelogram(Vector2 pt, Rect r, float tl, float tr, float bl, float br, float margin)
        {
            if (pt.y < r.yMin + margin || pt.y > r.yMax - margin) return false;
            float u = Mathf.InverseLerp(r.yMin, r.yMax, pt.y);
            float leftX = Mathf.Lerp(r.xMin + bl, r.xMin + tl, u);
            float rightX = Mathf.Lerp(r.xMax - br, r.xMax - tr, u);
            return pt.x >= leftX + margin && pt.x <= rightX - margin;
        }

        private static Vector2 ClampToParallelogram(Vector2 pt, Rect r, float tl, float tr, float bl, float br)
        {
            float cy = Mathf.Clamp(pt.y, r.yMin + 1.5f, r.yMax - 1.5f);
            float u = Mathf.InverseLerp(r.yMin, r.yMax, cy);
            float leftX = Mathf.Lerp(r.xMin + bl, r.xMin + tl, u) + 1.5f;
            float rightX = Mathf.Lerp(r.xMax - br, r.xMax - tr, u) - 1.5f;
            float cx = Mathf.Clamp(pt.x, leftX, rightX);
            return new Vector2(cx, cy);
        }

        private static Vector2 LerpInward(Vector2 corner, Vector2 center, float px)
        {
            Vector2 dir = center - corner;
            float d = dir.magnitude;
            return d > 0.001f ? corner + (dir / d) * px : corner;
        }

        private static void AddParallelogramBorder(VertexHelper vh, Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br,
            float thickness, Color topColor, Color botColor)
        {
            Vector2 center = (bl + tl + tr + br) * 0.25f;
            Vector2 ibl = LerpInward(bl, center, thickness);
            Vector2 itl = LerpInward(tl, center, thickness);
            Vector2 itr = LerpInward(tr, center, thickness);
            Vector2 ibr = LerpInward(br, center, thickness);

            AddQuad(vh, ibl, itl, tl, bl, botColor, topColor, topColor, botColor);
            AddQuad(vh, itl, itr, tr, tl, topColor, topColor, topColor, topColor);
            AddQuad(vh, ibr, itr, tr, br, botColor, topColor, topColor, botColor);
            AddQuad(vh, ibl, ibr, br, bl, botColor, botColor, botColor, botColor);
        }

        private static void AddQuad(VertexHelper vh, Vector2 v0, Vector2 v1, Vector2 v2, Vector2 v3,
            Color32 c0, Color32 c1, Color32 c2, Color32 c3)
        {
            int idx = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.position = v0; v.color = c0; vh.AddVert(v);
            v.position = v1; v.color = c1; vh.AddVert(v);
            v.position = v2; v.color = c2; vh.AddVert(v);
            v.position = v3; v.color = c3; vh.AddVert(v);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx + 2, idx + 3, idx);
        }
    }

    /// <summary>
    /// Lớp Phủ Tầm Nhìn Màu Tím Nhạt &amp; Mây Sương Mù Ảo Ảnh Trôi Lượn Lờ (MirageFog Vision Overlay):
    /// - Khi Màn Sương Ảo Ảnh đang hoạt động, phủ toàn bộ tầm nhìn bằng sắc Tím Nhạt Huyền Ảo (Lavender-Violet Tint)
    ///   kèm viền sương mù tím 4 cạnh và 14 đám mây sương mù tím mềm mại trôi ngang qua màn hình.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class MirageVisionOverlayGraphic : MaskableGraphic
    {
        private float targetIntensity;
        private float currentIntensity;

        public static MirageVisionOverlayGraphic CreateOverlay(RectTransform parentRoot)
        {
            if (parentRoot == null) return null;
            var go = new GameObject("MiragePurpleVisionOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(MirageVisionOverlayGraphic));
            go.layer = parentRoot.gameObject.layer;
            go.transform.SetParent(parentRoot, false);
            go.transform.SetAsFirstSibling();

            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var comp = go.GetComponent<MirageVisionOverlayGraphic>();
            comp.raycastTarget = false;
            go.SetActive(false);
            return comp;
        }

        public void SetTargetIntensity(float intensity)
        {
            targetIntensity = Mathf.Clamp01(intensity);
            if (targetIntensity > 0.001f && !gameObject.activeSelf)
            {
                gameObject.SetActive(true);
                transform.SetAsFirstSibling();
            }
        }

        private void Update()
        {
            currentIntensity = Mathf.MoveTowards(currentIntensity, targetIntensity, Time.unscaledDeltaTime * 2.2f);
            if (currentIntensity <= 0.001f && targetIntensity <= 0.001f)
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (currentIntensity <= 0.001f) return;

            Rect r = GetPixelAdjustedRect();
            if (r.width < 10f || r.height < 10f) return;

            float t = Time.unscaledTime;
            float breathe = 0.92f + 0.08f * Mathf.Sin(t * 1.9f);
            float w = currentIntensity * breathe;

            // 1. Lớp phủ tầm nhìn Màu Tím Nhạt toàn màn hình (Lavender-Purple Vision Tint)
            Color topTint = new Color(0.74f, 0.44f, 0.99f, 0.24f * w);
            Color botTint = new Color(0.66f, 0.34f, 0.95f, 0.22f * w);
            Vector2 bl = new Vector2(r.xMin, r.yMin);
            Vector2 tl = new Vector2(r.xMin, r.yMax);
            Vector2 tr = new Vector2(r.xMax, r.yMax);
            Vector2 br = new Vector2(r.xMax, r.yMin);
            AddQuad(vh, bl, tl, tr, br, botTint, topTint, topTint, botTint);

            // 2. Bốn dải sương mù tím nhạt ôm dọc 4 cạnh màn hình (Soft Purple Vignette Banks)
            float edgeH = r.height * 0.26f;
            float edgeW = r.width * 0.22f;
            Color edgeOuter = new Color(0.60f, 0.26f, 0.92f, 0.36f * w);
            Color edgeClear = new Color(0.72f, 0.42f, 0.98f, 0f);

            // Cạnh trên & cạnh dưới
            AddQuad(vh, new Vector2(r.xMin, r.yMax - edgeH), tl, tr, new Vector2(r.xMax, r.yMax - edgeH),
                edgeClear, edgeOuter, edgeOuter, edgeClear);
            AddQuad(vh, bl, new Vector2(r.xMin, r.yMin + edgeH), new Vector2(r.xMax, r.yMin + edgeH), br,
                edgeOuter, edgeClear, edgeClear, edgeOuter);

            // Cạnh trái & cạnh phải
            AddQuad(vh, bl, tl, new Vector2(r.xMin + edgeW, r.yMax), new Vector2(r.xMin + edgeW, r.yMin),
                edgeOuter, edgeOuter, edgeClear, edgeClear);
            AddQuad(vh, new Vector2(r.xMax - edgeW, r.yMin), new Vector2(r.xMax - edgeW, r.yMax), tr, br,
                edgeClear, edgeClear, edgeOuter, edgeOuter);

            // 3. 14 Đám Mây Sương Mù Ảo Ảnh Tím Nhạt (Drifting Volumetric Mist Clouds) trôi lượn lờ qua màn hình
            const int cloudCount = 14;
            for (int i = 0; i < cloudCount; i++)
            {
                float dir = (i % 2 == 0) ? 1f : -1f;
                float speed = 0.032f + (i % 4) * 0.011f;
                float uX = Mathf.Repeat(i * 0.173f + t * speed * dir, 1.36f) - 0.18f;
                float baseV = 0.08f + ((i * 37) % 100) / 100f * 0.84f;
                float waveY = Mathf.Sin(t * (0.9f + (i % 3) * 0.35f) + i * 1.7f) * 0.045f;

                float cx = Mathf.Lerp(r.xMin, r.xMax, uX);
                float cy = Mathf.Lerp(r.yMin, r.yMax, Mathf.Clamp01(baseV + waveY));

                float rx = r.width * (0.18f + (i % 3) * 0.055f);
                float ry = r.height * (0.075f + (i % 4) * 0.024f);

                float pulse = 0.78f + 0.22f * Mathf.Sin(t * 1.6f + i * 2.1f);
                Color coreCol = (i % 3 == 0)
                    ? new Color(0.88f, 0.66f, 1.0f, 0.16f * w * pulse)
                    : new Color(0.75f, 0.44f, 0.98f, 0.14f * w * pulse);

                AddSoftMistCloud(vh, new Vector2(cx, cy), rx, ry, coreCol);
            }
        }

        private static void AddSoftMistCloud(VertexHelper vh, Vector2 center, float rx, float ry, Color coreColor)
        {
            const int segs = 16;
            Color midColor = new Color(coreColor.r, coreColor.g, coreColor.b, coreColor.a * 0.48f);
            Color outerColor = new Color(coreColor.r, coreColor.g, coreColor.b, 0f);

            int baseIdx = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;

            // Tâm đám sương
            v.position = center;
            v.color = coreColor;
            vh.AddVert(v);

            // Vòng giữa (52% bán kính) và vòng ngoài (100% bán kính mờ dần về 0)
            for (int s = 0; s < segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);

                v.position = new Vector2(center.x + ca * rx * 0.52f, center.y + sa * ry * 0.52f);
                v.color = midColor;
                vh.AddVert(v);

                v.position = new Vector2(center.x + ca * rx, center.y + sa * ry);
                v.color = outerColor;
                vh.AddVert(v);
            }

            for (int s = 0; s < segs; s++)
            {
                int next = (s + 1) % segs;
                int m0 = baseIdx + 1 + s * 2;
                int o0 = m0 + 1;
                int m1 = baseIdx + 1 + next * 2;
                int o1 = m1 + 1;

                // Tam giác lõi -> vòng giữa
                vh.AddTriangle(baseIdx, m0, m1);
                // Tứ giác vòng giữa -> vòng ngoài
                vh.AddTriangle(m0, o0, o1);
                vh.AddTriangle(m0, o1, m1);
            }
        }

        private static void AddQuad(VertexHelper vh, Vector2 v0, Vector2 v1, Vector2 v2, Vector2 v3,
            Color32 c0, Color32 c1, Color32 c2, Color32 c3)
        {
            int idx = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.position = v0; v.color = c0; vh.AddVert(v);
            v.position = v1; v.color = c1; vh.AddVert(v);
            v.position = v2; v.color = c2; vh.AddVert(v);
            v.position = v3; v.color = c3; vh.AddVert(v);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx + 2, idx + 3, idx);
        }
    }
}
