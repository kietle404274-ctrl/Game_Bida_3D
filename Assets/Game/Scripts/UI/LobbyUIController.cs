using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.AI;
using Game.Billiards.Core;
using Game.Billiards.Network;

namespace Game.Billiards.UI
{
    public class LobbyUIController : MonoBehaviour
    {
        [Header("Main Menu Buttons")]
        [SerializeField] private Button playVsAIButton;
        [SerializeField] private Button playOnlineButton;
        [SerializeField] private Button rulesButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitGameButton;

        [Header("Offline Difficulty Modal")]
        [SerializeField] private GameObject difficultyModalRoot;
        [SerializeField] private Button diffEasyButton;
        [SerializeField] private Button diffNormalButton;
        [SerializeField] private Button diffHardButton;
        [SerializeField] private Image diffEasyHighlight;
        [SerializeField] private Image diffNormalHighlight;
        [SerializeField] private Image diffHardHighlight;
        [SerializeField] private Dropdown raceTargetDropdown;
        [SerializeField] private Dropdown shotTimerDropdown;
        [SerializeField] private InputField playerNameInput;
        [SerializeField] private Button startOfflineMatchButton;
        [SerializeField] private Button closeDifficultyModalButton;
        [Tooltip("Công tắc bật/tắt thước ngắm. Nếu để trống, sẽ tự tạo trong bảng cấu hình khi chạy.")]
        [SerializeField] private Toggle aimGuideToggle;

        [Header("Online 1v1 Modal")]
        [SerializeField] private GameObject onlineModalRoot;
        [SerializeField] private OnlineRoomUI onlineRoomUI;
        [SerializeField] private Button createRoomButton;
        [SerializeField] private InputField roomCodeInput;
        [SerializeField] private Button joinRoomButton;
        [SerializeField] private Button closeOnlineModalButton;
        [SerializeField] private Text onlineStatusText;

        [Header("Settings Modal")]
        [SerializeField] private GameObject settingsModalRoot;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Button closeSettingsModalButton;

        [Header("Rules Modal")]
        [SerializeField] private GameObject rulesModalRoot;
        [SerializeField] private Button closeRulesModalButton;

        [Header("Quit Confirm Modal")]
        [SerializeField] private GameObject quitConfirmModalRoot;
        [SerializeField] private Button quitConfirmYesButton;
        [SerializeField] private Button quitConfirmNoButton;

        private AIDifficulty selectedDifficulty = AIDifficulty.Normal;
        private readonly RaceTarget[] raceOptions = new[] { RaceTarget.RaceTo3, RaceTarget.RaceTo5, RaceTarget.RaceTo7, RaceTarget.RaceTo9 };
        private readonly ShotTimerOption[] timerOptions = new[] { ShotTimerOption.Unlimited, ShotTimerOption.Seconds30, ShotTimerOption.Seconds45, ShotTimerOption.Seconds60 };

        public AIDifficulty SelectedDifficulty => selectedDifficulty;

        private void Start()
        {
            Time.timeScale = 1f;
            HudModalState.Reset();
            CursorToggle.SetCursorToggled(false);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            EnsureLanguageDropdown();
            EnsureProfileSettings();
            SetupDropdowns();
            EnsureAimGuideToggle();
            EnsureRulesModalTabs();
            StyleModals();
            SetupTableSelectorForModals();
            SetupOnlineConfigPopup();
            if (onlineRoomUI != null)
            {
                onlineRoomUI.SetupRoomView(roomConfigButton);
                onlineRoomUI.OnConnectionBlocked -= HandleOnlineConnectionBlocked;
                onlineRoomUI.OnConnectionBlocked += HandleOnlineConnectionBlocked;
            }
            EnsureNetworkAlertModal();
            StyleQuitButtons();
            SetupButtonListeners();
            ApplyHoverEffects();
            LoadAudioSettings();
            SelectDifficulty(AIDifficulty.Normal);
            HideAllModals();

            LocalizationManager.OnLanguageChanged -= RefreshAllLocalizedTexts;
            LocalizationManager.OnLanguageChanged += RefreshAllLocalizedTexts;
            RefreshAllLocalizedTexts();
        }

        private void OnDestroy()
        {
            if (onlineRoomUI != null)
            {
                onlineRoomUI.OnConnectionBlocked -= HandleOnlineConnectionBlocked;
            }
            LocalizationManager.OnLanguageChanged -= RefreshAllLocalizedTexts;
            PlayerProfile.OnChanged -= RefreshProfileViews;
            DisplayGraphicsSettings.OnSettingsChanged -= HandleDisplayGraphicsSettingsChanged;
        }

        private DifficultyCardUI[] difficultyCards;
        private TableSelectorPopupUI tableSelectorUI;

        private void SetupTableSelectorForModals()
        {
            tableSelectorUI = GetComponent<TableSelectorPopupUI>();
            if (tableSelectorUI == null) tableSelectorUI = gameObject.AddComponent<TableSelectorPopupUI>();
            tableSelectorUI.OnTableThemeChanged -= HandleTableThemeChanged;
            tableSelectorUI.OnTableThemeChanged += HandleTableThemeChanged;

            if (difficultyModalRoot != null)
            {
                tableSelectorUI.AttachConfigRow(difficultyModalRoot.transform, -80f, -114f, 520f);
            }
        }

        private void HandleTableThemeChanged(TableTheme theme)
        {
            RefreshOnlineConfigSummary();
            if (NetworkManager.Instance != null && NetworkManager.Instance.IsInRoom && NetworkManager.Instance.IsMaster)
            {
                ApplyOnlineRoomSettings();
            }
        }

        private void StyleModals()
        {
            difficultyCards = LobbyModalStyler.StyleDifficultyModal(difficultyModalRoot, diffEasyButton, diffNormalButton, diffHardButton);
            LobbyModalStyler.StyleModal(onlineModalRoot, LobbyModalStyler.AccentBlue);
            LobbyModalStyler.StyleModal(settingsModalRoot, LobbyModalStyler.Accent);
            LobbyModalStyler.StyleModal(rulesModalRoot, new Color(0.96f, 0.62f, 0.04f, 1f));
            LobbyModalStyler.StyleModal(quitConfirmModalRoot, LobbyModalStyler.AccentRed);
        }

        // ---- Hiệu ứng UI nâng cấp: nút Thoát đỏ + hover ----

        private static readonly Color QuitBase = new Color(0.62f, 0.13f, 0.15f, 0.96f);
        private static readonly Color QuitFrame = new Color(1f, 0.45f, 0.42f, 1f);
        private static readonly Color QuitHover = new Color(0.96f, 0.24f, 0.22f, 1f);
        private static readonly Color QuitHoverFrame = new Color(1f, 0.65f, 0.6f, 1f);

        private void StyleQuitButtons()
        {
            Button[] quitButtons = { quitGameButton, quitConfirmYesButton, quitConfirmNoButton };
            foreach (Button b in quitButtons)
            {
                if (b == null) continue;
                b.transition = Selectable.Transition.None;
                if (b == quitConfirmNoButton) continue;
                if (b.targetGraphic != null) b.targetGraphic.color = QuitBase;
                BorderProgressGraphic frame = b.GetComponentInChildren<BorderProgressGraphic>(true);
                if (frame != null) frame.SetBaseColor(QuitFrame);
            }

            ApplyRedesignedLobbyIcons();
        }

        /// <summary>
        /// Gán bộ Icon Vector 64x64 sắc nét mới cho các nút ở Sảnh Chính và Modal Online / Đấu Tuyệt Kỹ.
        /// </summary>
        private void ApplyRedesignedLobbyIcons()
        {
            // 1. Nút Thoát Game ở Menu Chính -> Nút Nguồn Công Nghệ + Mũi Tên Xuất (PowerExit)
            if (quitGameButton != null)
            {
                UiIconLibrary.ApplyButtonIcon(quitGameButton, UiIconLibrary.PowerExit, new Color(1f, 0.84f, 0.86f, 1f), 25f, 30f);
            }

            // 2. Các nút trong Modal Online / Đấu Tuyệt Kỹ
            if (createRoomButton != null)
            {
                UiIconLibrary.ApplyButtonIcon(createRoomButton, UiIconLibrary.CreateRoomBadge, new Color(0.75f, 1f, 0.88f, 1f), 26f, 32f);
            }
            if (joinRoomButton != null)
            {
                UiIconLibrary.ApplyButtonIcon(joinRoomButton, UiIconLibrary.JoinRoomArrow, new Color(0.80f, 0.94f, 1f, 1f), 22f, 24f);
            }

            if (onlineModalRoot != null)
            {
                Transform lobbySub = onlineModalRoot.transform.Find("LobbySubPanel");
                if (lobbySub != null)
                {
                    Button backMenuBtn = lobbySub.Find("BtnBackMenu")?.GetComponent<Button>();
                    if (backMenuBtn != null)
                    {
                        UiIconLibrary.ApplyButtonIcon(backMenuBtn, UiIconLibrary.HomeLobby, new Color(0.82f, 0.94f, 1f, 1f), 24f, 30f);
                    }
                }
            }
        }

        private void ApplyHoverEffects()
        {
            foreach (Button b in FindObjectsOfType<Button>(true))
            {
                if (b == null) continue;

                if (b == diffEasyButton || b == diffNormalButton || b == diffHardButton || b == networkAlertRetryButton || b == networkAlertCloseButton || b.GetComponentInParent<MusicTrackCarouselUI>() != null || b.GetComponentInParent<OptionCarouselUI>() != null || b.gameObject.name == "SelectedTableBox" || b.gameObject.name == "TabWheel" || b.gameObject.name == "TabLag" || (b.transform.parent != null && b.transform.parent.name == "TabsBar"))
                {
                    continue; // thẻ độ khó / nút mũi tên chọn nhạc / tab chọn chế độ phá bi / tab luật chơi tự xử lý màu selected & hover
                }

                if (b == quitGameButton || b == quitConfirmYesButton)
                {
                    UIHoverEffect.Attach(b.gameObject, true, QuitHover, QuitHoverFrame);
                }
                else if (b == quitConfirmNoButton)
                {
                    UIHoverEffect.Attach(b.gameObject, true, new Color(0.20f, 0.40f, 0.65f, 1f), new Color(0.40f, 0.85f, 1f, 1f));
                }
                else if (b.targetGraphic is SkewedPanelGraphic)
                {
                    // Nút kiểu HUD vát góc: phóng to, dịch phải, chuyển vàng cam
                    UIHoverEffect.Attach(b.gameObject, true);
                }
                else
                {
                    // Các nút khác (thẻ độ khó...): chỉ phóng to nhẹ để không xung đột màu chọn
                    UIHoverEffect.Attach(b.gameObject, false, null, null, 0f, 1.05f);
                }
            }

            if (aimGuideToggle != null)
            {
                UIHoverEffect.Attach(aimGuideToggle.gameObject, false, null, null, 6f, 1.03f);
            }
        }

        // ---- Công tắc thước ngắm ----

        private GameObject aimGuideCheckRoot;
        private Outline aimGuideOutline;
        private Image aimGuideBox;

        private static readonly Color TickGreen = new Color(0.20f, 0.90f, 0.42f, 1f);
        private static readonly Color BoxOff = new Color(0.10f, 0.15f, 0.24f, 1f);
        private static readonly Color BoxOn = new Color(0.07f, 0.22f, 0.17f, 1f);
        private static readonly Color OutlineOff = new Color(0.42f, 0.56f, 0.74f, 0.9f);

        private Toggle rackIntroToggle;
        private GameObject introCheckRoot;
        private Outline introOutline;
        private Image introBox;

        private GameObject onlineConfigPopup;
        private Text onlineConfigSummary;
        private Dropdown onlineRaceDropdown;
        private Dropdown onlineTimerDropdown;
        private FirstBreakMethod selectedOnlineBreakMethod = FirstBreakMethod.RandomWheel;
        private SkewedPanelGraphic breakTabWheelBg, breakTabLagBg;
        private SkewedPanelGraphic breakTabWheelStrip, breakTabLagStrip;
        private BorderProgressGraphic breakTabWheelFrame, breakTabLagFrame;
        private Text breakTabWheelText, breakTabLagText;
        private Toggle popupIntroToggle;
        private Toggle popupAimToggle;
        private GameObject popupIntroCheck, popupAimCheck;
        private Outline popupIntroOutline, popupAimOutline;
        private Image popupIntroBox, popupAimBox;

        /// <summary>Đồng bộ các ô tick với PlayerPrefs (vì cùng một cài đặt xuất hiện ở 2 popup).</summary>
        private void SyncTickToggles()
        {
            bool aim = GameSession.AimGuideEnabled;
            bool intro = GameSession.RackIntroEnabled;
            if (aimGuideToggle != null) { aimGuideToggle.SetIsOnWithoutNotify(aim); RefreshTickVisual(aimGuideCheckRoot, aimGuideOutline, aimGuideBox, aim); }
            if (rackIntroToggle != null) { rackIntroToggle.SetIsOnWithoutNotify(intro); RefreshTickVisual(introCheckRoot, introOutline, introBox, intro); }
            if (popupAimToggle != null) { popupAimToggle.SetIsOnWithoutNotify(aim); RefreshTickVisual(popupAimCheck, popupAimOutline, popupAimBox, aim); }
            if (popupIntroToggle != null) { popupIntroToggle.SetIsOnWithoutNotify(intro); RefreshTickVisual(popupIntroCheck, popupIntroOutline, popupIntroBox, intro); }
        }

        private static string ShortCaption(Dropdown d)
        {
            if (d == null || d.captionText == null) return "";
            string s = d.captionText.text ?? "";
            int cut = s.IndexOfAny(new[] { '(', '/' });
            return (cut > 0 ? s.Substring(0, cut) : s).Trim();
        }

        private void RefreshOnlineConfigSummary()
        {
            if (onlineConfigSummary == null) return;
            onlineConfigSummary.text = LocalizationManager.Get("online_config_summary") + "  •  " + ShortCaption(onlineRaceDropdown) + "  •  " + ShortCaption(onlineTimerDropdown);
        }

        private static void ReplaceHudButtonIcon(Button b, string label, int fontSize)
        {
            foreach (Transform child in b.transform)
            {
                if (child.name == "Icon") child.gameObject.SetActive(false);
            }
            foreach (Text t in b.GetComponentsInChildren<Text>(true))
            {
                if (t.gameObject.name == "Label")
                {
                    t.text = label;
                    t.fontSize = fontSize;
                    t.rectTransform.offsetMin = b.transform.Find("Glyph") != null ? new Vector2(44f, t.rectTransform.offsetMin.y) : Vector2.zero;
                }
            }
        }

        /// <summary>
        /// Phòng online: thay 2 dropdown Race/Timer bằng nút "Cấu hình trận đấu" mở popup cùng phong cách popup cấu hình AI.
        /// Hai dropdown được chuyển vào popup nên OnlineRoomUI vẫn đọc đúng giá trị khi tạo phòng.
        /// </summary>
        private void SetupOnlineConfigPopup()
        {
            if (onlineModalRoot == null || startOfflineMatchButton == null) return;
            Transform lobbySub = onlineModalRoot.transform.Find("LobbySubPanel");
            if (lobbySub == null) return;
            onlineRaceDropdown = lobbySub.Find("OnlineRaceDrop")?.GetComponent<Dropdown>();
            onlineTimerDropdown = lobbySub.Find("OnlineTimerDrop")?.GetComponent<Dropdown>();
            Button source = onlineModalRoot.transform.Find("RoomSubPanel/BtnToggleReady")?.GetComponent<Button>();
            if (onlineRaceDropdown == null || onlineTimerDropdown == null || source == null) return;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // --- Khung popup (nền mờ + thẻ vát góc + viền) ---
            GameObject popup = new GameObject("OnlineConfigModal", typeof(RectTransform));
            popup.transform.SetParent(onlineModalRoot.transform, false);
            RectTransform pr = popup.GetComponent<RectTransform>();
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.pivot = new Vector2(0.5f, 0.5f);
            pr.anchoredPosition = Vector2.zero;
            pr.sizeDelta = new Vector2(580f, 595f);

            GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dim.transform.SetParent(popup.transform, false);
            dim.GetComponent<RectTransform>().sizeDelta = new Vector2(6000f, 4000f);
            dim.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.08f, 0.78f);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            card.transform.SetParent(popup.transform, false);
            RectTransform cr = card.GetComponent<RectTransform>();
            cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = Vector2.zero; cr.offsetMax = Vector2.zero;
            SkewedPanelGraphic cardG = card.GetComponent<SkewedPanelGraphic>();
            cardG.color = new Color(0.06f, 0.10f, 0.18f, 0.99f);
            cardG.SetInsets(0f, 30f, 30f, 0f);
            cardG.raycastTarget = true;

            GameObject frame = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            frame.transform.SetParent(popup.transform, false);
            RectTransform fr = frame.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;
            BorderProgressGraphic frameG = frame.GetComponent<BorderProgressGraphic>();
            frameG.SetInsets(0f, 30f, 30f, 0f);
            frameG.SetBaseColor(new Color(0.42f, 0.56f, 0.74f, 1f));
            frameG.raycastTarget = false;

            // --- Chữ: tiêu đề + nhãn (tên đặt để LobbyModalStyler tự nhận diện) ---
            Text title = NewConfigText(popup.transform, "Title", LocalizationManager.Get("online_config_title"), font);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -25f);
            title.rectTransform.sizeDelta = new Vector2(0f, 40f);
            Text raceLabel = NewConfigText(popup.transform, "RaceLabel", LocalizationManager.Get("diff_race"), font);
            PlaceCfg(raceLabel.rectTransform, 192f, 24f);
            Text timerLabel = NewConfigText(popup.transform, "TimerLabel", LocalizationManager.Get("diff_timer"), font);
            PlaceCfg(timerLabel.rectTransform, 112f, 24f);
            Text breakMethodLabel = NewConfigText(popup.transform, "BreakMethodLabel", LocalizationManager.Get("cfg_first_break"), font);
            PlaceCfg(breakMethodLabel.rectTransform, 32f, 24f);

            // --- Hai tick cài đặt dùng chung ---
            popupIntroToggle = CreateTickToggle(popup.transform, "PopupIntroToggle", LocalizationManager.Get("diff_rack_intro"), GameSession.RackIntroEnabled,
                out popupIntroCheck, out popupIntroOutline, out popupIntroBox);
            popupIntroToggle.onValueChanged.AddListener(v =>
            {
                GameSession.RackIntroEnabled = v;
                SyncTickToggles();
            });
            popupAimToggle = CreateTickToggle(popup.transform, "PopupAimToggle", LocalizationManager.Get("diff_aim_guide"), GameSession.AimGuideEnabled,
                out popupAimCheck, out popupAimOutline, out popupAimBox);
            popupAimToggle.onValueChanged.AddListener(v =>
            {
                GameSession.AimGuideEnabled = v;
                SyncTickToggles();
            });
            PlaceCfg((RectTransform)popupIntroToggle.transform, -132f, 32f);
            PlaceCfg((RectTransform)popupAimToggle.transform, -168f, 32f);

            // --- Nút Xác nhận (nhân bản từ nút Bắt đầu của popup AI để giữ đúng phong cách xanh lá) ---
            Button confirm = Instantiate(startOfflineMatchButton, popup.transform);
            confirm.name = "BtnConfirmConfig";
            confirm.onClick.RemoveAllListeners();
            ReplaceHudButtonIcon(confirm, LocalizationManager.Get("btn_confirm"), 18);
            PlaceCfg((RectTransform)confirm.transform, -232f, 54f);

            // Style chung (tiêu đề, nhãn mục, hiệu ứng mở) khi chưa có dropdown
            LobbyModalStyler.StyleModal(popup, LobbyModalStyler.AccentBlue);

            // --- Thanh Tab chọn chế độ phá bi đầu (Vòng quay ngẫu nhiên <-> Đua bi băng ngắn) theo phong cách HUD ---
            BuildBreakMethodTabSelector(popup.transform, font, -4f);

            // --- Mục chọn bàn thi đấu trong popup Online ---
            if (tableSelectorUI != null)
            {
                tableSelectorUI.AttachConfigRow(popup.transform, -48f, -82f, 520f);
            }

            // --- Chuyển 2 dropdown vào popup ---
            MoveDropdownInto(onlineRaceDropdown, popup.transform, 158f);
            MoveDropdownInto(onlineTimerDropdown, popup.transform, 78f);

            // --- Nút mở popup nằm trong màn hình PHÒNG (chỉ chủ phòng thấy) ---
            Transform roomSub = onlineModalRoot.transform.Find("RoomSubPanel");
            Button openBtn = Instantiate(source, roomSub);
            openBtn.name = "BtnOnlineConfig";
            openBtn.onClick.RemoveAllListeners();
            ReplaceHudButtonIcon(openBtn, LocalizationManager.Get("online_config_summary"), 16);
            roomConfigButton = openBtn;

            // Sắp lại các nút trong phòng để có chỗ cho nút cấu hình
            SetRoomRow(roomSub, "BtnToggleReady", -32f, 44f);
            SetRoomRow(roomSub, "BtnOnlineConfig", -84f, 44f);
            SetRoomRow(roomSub, "BtnStartMatch", -136f, 44f);
            SetRoomRow(roomSub, "BtnLeaveRoom", -188f, 42f);
            SetRoomRow(roomSub, "RoomStatusMsg", -234f, 25f);

            onlineConfigPopup = popup;
            popup.SetActive(false);
            popup.transform.SetAsLastSibling();

            openBtn.onClick.AddListener(() =>
            {
                // Đồng bộ dropdown theo thuộc tính phòng hiện tại trước khi mở
                if (NetworkManager.Instance != null && NetworkManager.Instance.IsInRoom)
                {
                    MatchSettings current = NetworkManager.Instance.ExtractSettingsFromRoomProperties();
                    int ri = Array.IndexOf(raceOptions, current.raceTarget);
                    int ti = Array.IndexOf(timerOptions, current.shotTimer);
                    if (ri >= 0) onlineRaceDropdown.SetValueWithoutNotify(ri);
                    if (ti >= 0) onlineTimerDropdown.SetValueWithoutNotify(ti);
                    onlineRaceDropdown.RefreshShownValue();
                    onlineTimerDropdown.RefreshShownValue();
                    selectedOnlineBreakMethod = current.firstBreakMethod;
                }
                SyncTickToggles();
                if (popupAimToggle != null)
                {
                    popupAimToggle.gameObject.SetActive(!GameSession.LobbySkillModeSelected);
                }
                if (tableSelectorUI != null) tableSelectorUI.RefreshAllDisplays();
                popup.SetActive(true);
                popup.transform.SetAsLastSibling();
                SelectOnlineBreakMethod(selectedOnlineBreakMethod);
            });
            confirm.onClick.AddListener(() =>
            {
                popup.SetActive(false);
                ApplyOnlineRoomSettings();
            });
        }

        private void BuildBreakMethodTabSelector(Transform parent, Font font, float yPos)
        {
            var barGo = new GameObject("BreakMethodTabBar", typeof(RectTransform));
            barGo.transform.SetParent(parent, false);
            var barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = barRt.anchorMax = new Vector2(0.5f, 0.5f);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.sizeDelta = new Vector2(500f, 42f);
            barRt.anchoredPosition = new Vector2(0f, yPos);

            Button btnWheel = CreateBreakTabButton(barGo.transform, "TabWheel", LocalizationManager.Get("opt_break_wheel"), font,
                new Vector2(-128f, 0f), new Vector2(244f, 40f),
                out breakTabWheelBg, out breakTabWheelFrame, out breakTabWheelStrip, out breakTabWheelText);
            btnWheel.onClick.AddListener(() => SelectOnlineBreakMethod(FirstBreakMethod.RandomWheel, true));

            Button btnLag = CreateBreakTabButton(barGo.transform, "TabLag", LocalizationManager.Get("opt_break_lag"), font,
                new Vector2(128f, 0f), new Vector2(244f, 40f),
                out breakTabLagBg, out breakTabLagFrame, out breakTabLagStrip, out breakTabLagText);
            btnLag.onClick.AddListener(() => SelectOnlineBreakMethod(FirstBreakMethod.LagShot, true));

            selectedOnlineBreakMethod = GameSession.SavedFirstBreakMethod;
            SelectOnlineBreakMethod(selectedOnlineBreakMethod, false);
        }

        private static Button CreateBreakTabButton(Transform parent, string name, string label, Font font, Vector2 pos, Vector2 size,
            out SkewedPanelGraphic bg, out BorderProgressGraphic frame, out SkewedPanelGraphic bottomStrip, out Text txt)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            bg = go.GetComponent<SkewedPanelGraphic>();
            bg.SetInsets(0f, 12f, 12f, 0f);
            bg.SetBottomDarken(0.28f);
            bg.raycastTarget = true;

            var stripGo = new GameObject("SelectedStrip", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            stripGo.transform.SetParent(go.transform, false);
            var sRt = stripGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0f);
            sRt.pivot = new Vector2(0.5f, 0f);
            sRt.anchoredPosition = new Vector2(0f, 1f);
            sRt.sizeDelta = new Vector2(-8f, 4.5f);
            bottomStrip = stripGo.GetComponent<SkewedPanelGraphic>();
            bottomStrip.SetInsets(0f, 4f, 4f, 0f);
            bottomStrip.raycastTarget = false;

            var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            frameGo.transform.SetParent(go.transform, false);
            var fRt = frameGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            frame = frameGo.GetComponent<BorderProgressGraphic>();
            frame.SetInsets(0f, 12f, 12f, 0f);
            frame.raycastTarget = false;

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            txtGo.transform.SetParent(go.transform, false);
            var tRt = txtGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(10f, 3f);
            tRt.offsetMax = new Vector2(-10f, -2f);
            txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 13;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
            txt.raycastTarget = false;

            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = bg;

            UIHoverEffect.Attach(go, false, null, null, 0f, 1.035f);
            return btn;
        }

        private void SelectOnlineBreakMethod(FirstBreakMethod method, bool savePreference = false)
        {
            selectedOnlineBreakMethod = method;
            if (savePreference)
            {
                GameSession.SavedFirstBreakMethod = method;
            }
            bool isWheel = (method == FirstBreakMethod.RandomWheel);

            Color activeBg = new Color(0.06f, 0.48f, 0.82f, 1.00f);
            Color activeFrame = new Color(0.00f, 0.96f, 1.00f, 1.00f);
            Color activeStrip = new Color(1.00f, 0.82f, 0.18f, 1.00f);
            Color activeText = new Color(1.00f, 0.98f, 0.88f, 1.00f);

            Color inactiveBg = new Color(0.05f, 0.08f, 0.14f, 0.88f);
            Color inactiveFrame = new Color(0.24f, 0.34f, 0.48f, 0.42f);
            Color inactiveStrip = new Color(0f, 0f, 0f, 0f);
            Color inactiveText = new Color(0.48f, 0.60f, 0.74f, 0.75f);

            if (breakTabWheelBg != null)
            {
                breakTabWheelBg.color = isWheel ? activeBg : inactiveBg;
                breakTabWheelBg.SetAllDirty();
                breakTabWheelBg.transform.localScale = isWheel ? new Vector3(1.02f, 1.02f, 1f) : Vector3.one;
            }
            if (breakTabWheelFrame != null)
            {
                breakTabWheelFrame.SetBaseColor(isWheel ? activeFrame : inactiveFrame);
                breakTabWheelFrame.SetAllDirty();
            }
            if (breakTabWheelStrip != null)
            {
                breakTabWheelStrip.color = isWheel ? activeStrip : inactiveStrip;
                breakTabWheelStrip.SetAllDirty();
            }
            if (breakTabWheelText != null)
            {
                string wheelLbl = LocalizationManager.Get("opt_break_wheel");
                breakTabWheelText.text = isWheel ? $"● {wheelLbl}" : wheelLbl;
                breakTabWheelText.color = isWheel ? activeText : inactiveText;
            }

            if (breakTabLagBg != null)
            {
                breakTabLagBg.color = !isWheel ? activeBg : inactiveBg;
                breakTabLagBg.SetAllDirty();
                breakTabLagBg.transform.localScale = !isWheel ? new Vector3(1.02f, 1.02f, 1f) : Vector3.one;
            }
            if (breakTabLagFrame != null)
            {
                breakTabLagFrame.SetBaseColor(!isWheel ? activeFrame : inactiveFrame);
                breakTabLagFrame.SetAllDirty();
            }
            if (breakTabLagStrip != null)
            {
                breakTabLagStrip.color = !isWheel ? activeStrip : inactiveStrip;
                breakTabLagStrip.SetAllDirty();
            }
            if (breakTabLagText != null)
            {
                string lagLbl = LocalizationManager.Get("opt_break_lag");
                breakTabLagText.text = !isWheel ? $"● {lagLbl}" : lagLbl;
                breakTabLagText.color = !isWheel ? activeText : inactiveText;
            }
        }

        private Button roomConfigButton;

        private static void SetRoomRow(Transform roomSub, string childName, float y, float height)
        {
            Transform t = roomSub != null ? roomSub.Find(childName) : null;
            if (t == null) return;
            RectTransform rt = (RectTransform)t;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, height);
            rt.anchoredPosition = new Vector2(0f, y);
        }

        /// <summary>Chủ phòng áp dụng Race/Timer/BreakMethod đã chọn trong popup lên phòng (khách nhận qua thuộc tính phòng).</summary>
        private void ApplyOnlineRoomSettings()
        {
            GameSession.SavedFirstBreakMethod = selectedOnlineBreakMethod;
            if (NetworkManager.Instance == null || !NetworkManager.Instance.IsInRoom || !NetworkManager.Instance.IsMaster) return;

            MatchSettings s = NetworkManager.Instance.ExtractSettingsFromRoomProperties();
            if (onlineRaceDropdown.value < raceOptions.Length) s.raceTarget = raceOptions[onlineRaceDropdown.value];
            if (onlineTimerDropdown.value < timerOptions.Length) s.shotTimer = timerOptions[onlineTimerDropdown.value];
            s.firstBreakMethod = selectedOnlineBreakMethod;
            NetworkManager.Instance.UpdateRoomSettings(s);
        }

        private const float IdlePhotonDisconnectDelay = 20f;
        private float idlePhotonCcuTimer;

        private void Update()
        {
            // Nút cấu hình chỉ hiện cho chủ phòng khi đang ở trong phòng
            if (roomConfigButton != null && NetworkManager.Instance != null)
            {
                bool show = NetworkManager.Instance.IsInRoom && NetworkManager.Instance.IsMaster;
                if (roomConfigButton.gameObject.activeSelf != show) roomConfigButton.gameObject.SetActive(show);
            }

            // Thu hồi thông minh slot CCU Photon khi người chơi đã đóng bảng Online ở sảnh quá 20 giây (không ở trong phòng)
            bool isOnlineUiOpen = onlineModalRoot != null && onlineModalRoot.activeInHierarchy;
            if (!isOnlineUiOpen &&
                !Photon.Pun.PhotonNetwork.InRoom &&
                Photon.Pun.PhotonNetwork.NetworkClientState != Photon.Realtime.ClientState.Disconnected &&
                Photon.Pun.PhotonNetwork.NetworkClientState != Photon.Realtime.ClientState.Disconnecting)
            {
                idlePhotonCcuTimer += Time.unscaledDeltaTime;
                if (idlePhotonCcuTimer >= IdlePhotonDisconnectDelay)
                {
                    idlePhotonCcuTimer = 0f;
                    if (NetworkManager.Instance != null)
                    {
                        NetworkManager.Instance.DisconnectIfIdle("LobbyIdle20s");
                    }
                    else
                    {
                        Photon.Pun.PhotonNetwork.Disconnect();
                    }
                }
            }
            else
            {
                idlePhotonCcuTimer = 0f;
            }

            if (networkAlertShakeTimer > 0f && networkAlertCardRt != null)
            {
                networkAlertShakeTimer = Mathf.Max(0f, networkAlertShakeTimer - Time.unscaledDeltaTime);
                float phase = (0.28f - networkAlertShakeTimer) * 52f;
                float amp = (networkAlertShakeTimer / 0.28f) * 10f;
                networkAlertCardRt.anchoredPosition = new Vector2(Mathf.Sin(phase) * amp, 0f);
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
            {
                if (networkAlertModal != null && networkAlertModal.activeSelf)
                {
                    CloseNetworkAlertModal();
                }
                else if (avatarPicker != null && avatarPicker.activeSelf)
                {
                    CloseAvatarPicker();
                }
            }
        }

        private static Text NewConfigText(Transform parent, string objName, string content, Font font)
        {
            GameObject go = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = 14;
            t.alignment = TextAnchor.MiddleLeft;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (objName == "Title") t.alignment = TextAnchor.MiddleCenter;
            return t;
        }

        private static void PlaceCfg(RectTransform rt, float y, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(500f, height);
            rt.anchoredPosition = new Vector2(0f, y);
        }

        private static void MoveDropdownInto(Dropdown d, Transform parent, float y)
        {
            d.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)d.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(500f, 44f);
            rt.anchoredPosition = new Vector2(0f, y);
        }

        private void EnsureAimGuideToggle()
        {
            if (aimGuideToggle == null && difficultyModalRoot != null)
            {
                aimGuideToggle = CreateTickToggle(difficultyModalRoot.transform, "AimGuideToggle", LocalizationManager.Get("diff_aim_guide"),
                    GameSession.AimGuideEnabled, out aimGuideCheckRoot, out aimGuideOutline, out aimGuideBox);
            }

            if (aimGuideToggle != null)
            {
                aimGuideToggle.SetIsOnWithoutNotify(GameSession.AimGuideEnabled);
                RefreshTickVisual(aimGuideCheckRoot, aimGuideOutline, aimGuideBox, GameSession.AimGuideEnabled);
                aimGuideToggle.onValueChanged.AddListener(value =>
                {
                    GameSession.AimGuideEnabled = value;
                    RefreshTickVisual(aimGuideCheckRoot, aimGuideOutline, aimGuideBox, value);
                });
            }

            if (rackIntroToggle == null && difficultyModalRoot != null)
            {
                rackIntroToggle = CreateTickToggle(difficultyModalRoot.transform, "RackIntroToggle", LocalizationManager.Get("diff_rack_intro"),
                    GameSession.RackIntroEnabled, out introCheckRoot, out introOutline, out introBox);
                rackIntroToggle.onValueChanged.AddListener(value =>
                {
                    GameSession.RackIntroEnabled = value;
                    SyncTickToggles();
                });
                UIHoverEffect.Attach(rackIntroToggle.gameObject, false, null, null, 6f, 1.03f);
            }
        }

        private static void RefreshTickVisual(GameObject checkRoot, Outline outline, Image box, bool on)
        {
            if (checkRoot != null) checkRoot.SetActive(on);
            if (outline != null) outline.effectColor = on ? TickGreen : OutlineOff;
            if (box != null) box.color = on ? BoxOn : BoxOff;
        }

        private Image CreateStroke(Transform parent, string strokeName, Vector2 pos, Vector2 size, float angle)
        {
            GameObject go = new GameObject(strokeName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            r.localRotation = Quaternion.Euler(0f, 0f, angle);
            Image img = go.GetComponent<Image>();
            img.color = TickGreen;
            img.raycastTarget = false;
            return img;
        }

        private Toggle CreateTickToggle(Transform parent, string objName, string labelString, bool initial, out GameObject checkRoot, out Outline outline, out Image box)
        {
            Text sampleText = parent.GetComponentInChildren<Text>(true);
            Font font = sampleText != null ? sampleText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject root = new GameObject(objName, typeof(RectTransform), typeof(Toggle));
            root.transform.SetParent(parent, false);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.5f, 0.5f);
            rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.anchoredPosition = new Vector2(0f, -122f);
            rootRt.sizeDelta = new Vector2(480f, 32f);

            // Ô vuông (nền tối + viền đổi màu theo trạng thái)
            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image), typeof(Outline));
            bg.transform.SetParent(root.transform, false);
            RectTransform bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.5f);
            bgRt.anchorMax = new Vector2(0f, 0.5f);
            bgRt.pivot = new Vector2(0f, 0.5f);
            bgRt.anchoredPosition = new Vector2(2f, 0f);
            bgRt.sizeDelta = new Vector2(28f, 28f);

            Image boxImg = bg.GetComponent<Image>();
            boxImg.color = initial ? BoxOn : BoxOff;
            Outline boxOutline = bg.GetComponent<Outline>();
            boxOutline.effectDistance = new Vector2(2f, -2f);
            boxOutline.effectColor = initial ? TickGreen : OutlineOff;
            box = boxImg;
            outline = boxOutline;

            // Dấu tick ✓ vẽ bằng 2 nét xoay: nét ngắn đi xuống, nét dài đi lên
            GameObject check = new GameObject("Checkmark", typeof(RectTransform));
            check.transform.SetParent(bg.transform, false);
            checkRoot = check;
            RectTransform ckRt = check.GetComponent<RectTransform>();
            ckRt.anchorMin = Vector2.zero;
            ckRt.anchorMax = Vector2.one;
            ckRt.offsetMin = Vector2.zero;
            ckRt.offsetMax = Vector2.zero;
            CreateStroke(check.transform, "ShortStroke", new Vector2(-5.5f, -1.5f), new Vector2(10f, 4.5f), -45f);
            CreateStroke(check.transform, "LongStroke", new Vector2(3f, 1.5f), new Vector2(19f, 4.5f), 52f);
            check.SetActive(initial);

            GameObject label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(root.transform, false);
            RectTransform labelRt = label.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(42f, 0f);
            labelRt.offsetMax = Vector2.zero;
            Text labelText = label.GetComponent<Text>();
            labelText.font = font;
            labelText.fontSize = 15;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.color = new Color(0.85f, 0.90f, 0.97f, 1f);
            labelText.text = labelString;
            labelText.raycastTarget = true; // bấm vào chữ cũng bật/tắt được

            Toggle toggle = root.GetComponent<Toggle>();
            toggle.transition = Selectable.Transition.None;
            toggle.targetGraphic = boxImg;
            toggle.graphic = null; // Dấu tick được ẩn/hiện bằng RefreshTickVisual
            toggle.SetIsOnWithoutNotify(initial);
            return toggle;
        }

        private Dropdown languageDropdown;
        private Text languageLabel;
        private MusicTrackCarouselUI musicTrackCarousel;
        private Text graphicsQualityLabel;
        private OptionCarouselUI graphicsQualityCarousel;

        private void EnsureLanguageDropdown()
        {
            if (settingsModalRoot == null) return;

            // Mở rộng chiều cao SettingsModal từ 520 lên 600
            RectTransform modalRt = settingsModalRoot.GetComponent<RectTransform>();
            if (modalRt != null && modalRt.sizeDelta.y < 580f)
            {
                modalRt.sizeDelta = new Vector2(modalRt.sizeDelta.x, 600f);
            }

            // Dịch nút Đóng (BtnCloseSettings) xuống dưới cùng
            if (closeSettingsModalButton != null)
            {
                RectTransform closeRt = closeSettingsModalButton.GetComponent<RectTransform>();
                if (closeRt != null)
                {
                    closeRt.anchoredPosition = new Vector2(0f, -225f);
                }
            }

            // Kiểm tra hoặc tạo nhãn LblLanguage
            Transform existingLbl = settingsModalRoot.transform.Find("LblLanguage");
            if (existingLbl == null)
            {
                GameObject lblGo = new GameObject("LblLanguage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                lblGo.transform.SetParent(settingsModalRoot.transform, false);
                RectTransform rt = lblGo.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, -112f);
                rt.sizeDelta = new Vector2(440f, 25f);

                Text txt = lblGo.GetComponent<Text>();
                Text sample = settingsModalRoot.GetComponentInChildren<Text>(true);
                txt.font = sample != null ? sample.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                txt.fontSize = 13;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleLeft;
                txt.color = new Color(0.58f, 0.72f, 0.92f, 1f);
                txt.text = LocalizationManager.Get("settings_language");
                languageLabel = txt;

                LobbyModalStyler.StyleSectionLabel(txt);
            }
            else
            {
                languageLabel = existingLbl.GetComponent<Text>();
            }

            // Kiểm tra hoặc tạo LanguageDropdown
            Transform existingDrop = settingsModalRoot.transform.Find("LanguageDropdown");
            if (existingDrop == null)
            {
                if (raceTargetDropdown != null)
                {
                    GameObject dropGo = Instantiate(raceTargetDropdown.gameObject, settingsModalRoot.transform);
                    dropGo.name = "LanguageDropdown";

                    RectTransform dropRt = dropGo.GetComponent<RectTransform>();
                    dropRt.anchorMin = dropRt.anchorMax = new Vector2(0.5f, 0.5f);
                    dropRt.pivot = new Vector2(0.5f, 0.5f);
                    dropRt.anchoredPosition = new Vector2(0f, -155f);
                    dropRt.sizeDelta = new Vector2(440f, 42f);

                    languageDropdown = dropGo.GetComponent<Dropdown>();
                    languageDropdown.ClearOptions();
                    languageDropdown.AddOptions(new List<string>(LocalizationManager.LanguageNames));
                    languageDropdown.SetValueWithoutNotify(LocalizationManager.CurrentLanguageIndex);
                    if (languageDropdown.captionText != null)
                    {
                        languageDropdown.captionText.text = LocalizationManager.LanguageNames[LocalizationManager.CurrentLanguageIndex];
                    }

                    languageDropdown.onValueChanged.RemoveAllListeners();
                    languageDropdown.onValueChanged.AddListener((int index) =>
                    {
                        LocalizationManager.SetLanguageByIndex(index);
                        if (languageDropdown.captionText != null)
                        {
                            languageDropdown.captionText.text = LocalizationManager.LanguageNames[index];
                        }
                    });
                }
            }
            else
            {
                languageDropdown = existingDrop.GetComponent<Dropdown>();
            }
        }

        // ---- Hồ sơ người chơi (tên + avatar) trong Cài đặt ----

        private InputField profileNameInput;
        private Text profileNameLabel;
        private Image avatarPreview;
        private Button changeAvatarButton;
        private Button closePickerButton;
        private Text avatarPickerTitle;
        private GameObject avatarPicker;
        private Image[] avatarImages;
        private Image[] avatarRings;

        private static readonly Color AvatarRingColor = new Color(0.25f, 0.95f, 0.50f, 1f);

        private static void SetAnchoredY(Transform parent, string childName, float y)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            RectTransform rt = (RectTransform)t;
            Vector2 p = rt.anchoredPosition;
            p.y = y;
            rt.anchoredPosition = p;
        }

        private static void PlaceCenter(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private Text EnsureSettingsLabel(Transform root, string objName, float y, string locKey)
        {
            Transform existing = root.Find(objName);
            if (existing != null) return existing.GetComponent<Text>();

            GameObject go = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(root, false);
            PlaceCenter(go.GetComponent<RectTransform>(), new Vector2(0f, y), new Vector2(440f, 25f));

            Text txt = go.GetComponent<Text>();
            Text sample = root.GetComponentInChildren<Text>(true);
            txt.font = sample != null ? sample.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 13;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.color = new Color(0.58f, 0.72f, 0.92f, 1f);
            txt.text = LocalizationManager.Get(locKey);
            txt.raycastTarget = false;
            LobbyModalStyler.StyleSectionLabel(txt);
            return txt;
        }

        /// <summary>
        /// Thêm khu vực Hồ sơ vào modal Cài đặt: ô nhập tên (ngắn) + ảnh đại diện đang chọn + nút "ĐỔI ẢNH" mở popup chọn avatar.
        /// Đây là nơi duy nhất để đổi tên/avatar; các ô tên ở modal độ khó và sảnh online chỉ hiển thị.
        /// </summary>
        private Text EnsureSettingsLabelAt(Transform root, string objName, Vector2 pos, Vector2 size, string locKey)
        {
            Transform existing = root.Find(objName);
            if (existing != null)
            {
                PlaceCenter((RectTransform)existing, pos, size);
                return existing.GetComponent<Text>();
            }

            GameObject go = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root, false);
            PlaceCenter(go.GetComponent<RectTransform>(), pos, size);

            Text txt = go.GetComponent<Text>();
            Text sample = root.GetComponentInChildren<Text>(true);
            txt.font = sample != null ? sample.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 13;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.color = new Color(0.58f, 0.72f, 0.92f, 1f);
            txt.text = LocalizationManager.Get(locKey);
            txt.raycastTarget = false;
            LobbyModalStyler.StyleSectionLabel(txt);
            return txt;
        }

        private void EnsureProfileSettings()
        {
            if (settingsModalRoot == null) return;
            Transform root = settingsModalRoot.transform;

            const float modalHeight = 720f;
            RectTransform modalRt = settingsModalRoot.GetComponent<RectTransform>();
            if (modalRt != null) modalRt.sizeDelta = new Vector2(modalRt.sizeDelta.x, modalHeight);

            Transform accentTop = root.Find("AccentTop");
            if (accentTop is RectTransform atRt && Mathf.Approximately(atRt.anchorMin.y, 0.5f) && Mathf.Approximately(atRt.anchorMax.y, 0.5f))
            {
                atRt.anchoredPosition = new Vector2(0f, (modalHeight - 4f) * 0.5f);
            }

            // Sắp lại bố cục cân đối cho Hồ sơ + Âm thanh + Đồ họa & Hiển thị + Độ phân giải & Ngôn ngữ
            SetAnchoredY(root, "Title", 312f);
            SetAnchoredY(root, "LblMaster", 146f);
            SetAnchoredY(root, "SldMaster", 114f);
            SetAnchoredY(root, "LblMusic", 74f);
            SetAnchoredY(root, "SldMusic", 42f);
            SetAnchoredY(root, "LblSFX", 2f);
            SetAnchoredY(root, "SldSFX", -30f);

            // Nút [ĐÓNG] căn giữa cân đối ở hàng cuối
            if (closeSettingsModalButton != null)
            {
                PlaceCenter((RectTransform)closeSettingsModalButton.transform, new Vector2(0f, -292f), new Vector2(260f, 45f));
                ConfigureCompactHudButton(closeSettingsModalButton, LocalizationManager.Get("settings_close"), 15);
            }
            Transform oldCreditsBtn = root.Find("BtnCredits");
            if (oldCreditsBtn != null) oldCreditsBtn.gameObject.SetActive(false);
            Transform oldCreditsModal = root.Find("CreditsModal");
            if (oldCreditsModal != null) oldCreditsModal.gameObject.SetActive(false);

            // Thu gọn thanh âm lượng nhạc bên trái (-220..+56) và đặt bộ chọn Nhạc nền 1 / Nhạc nền 2 kế bên (+68..+220)
            Transform sldMusicT = root.Find("SldMusic");
            if (sldMusicT != null)
            {
                PlaceCenter((RectTransform)sldMusicT, new Vector2(-82f, 42f), new Vector2(276f, 25f));
            }
            EnsureMusicTrackDropdown(root, 42f);

            // Hàng Chất lượng hình ảnh (Thấp / Trung bình / Cao) & Chế độ hiển thị (2 cột song song từ -220 đến +220)
            EnsureDisplayAndGraphicsControls(root);

            // Hàng dưới căn giữa toàn chiều rộng: Ngôn ngữ (440px thoáng đẹp, dễ đọc)
            Transform lblLangT = root.Find("LblLanguage");
            if (lblLangT is RectTransform lblLangRt)
            {
                PlaceCenter(lblLangRt, new Vector2(0f, -150f), new Vector2(440f, 24f));
            }
            Transform langDropT = root.Find("LanguageDropdown");
            if (langDropT is RectTransform langDropRt)
            {
                PlaceCenter(langDropRt, new Vector2(0f, -188f), new Vector2(440f, 42f));
            }

            profileNameLabel = EnsureSettingsLabel(root, "LblPlayerName", 258f, "settings_player_name");
            if (profileNameLabel != null) SetAnchoredY(root, "LblPlayerName", 258f);

            // Ô nhập tên (ngắn): nhân bản từ ô tên chưa được làm đẹp ở modal độ khó (được style cùng các popup sau đó)
            Transform existingInput = root.Find("ProfileNameInput");
            if (existingInput != null)
            {
                PlaceCenter((RectTransform)existingInput, new Vector2(-110f, 204f), new Vector2(220f, 44f));
                profileNameInput = existingInput.GetComponent<InputField>();
            }
            else if (playerNameInput != null)
            {
                GameObject go = Instantiate(playerNameInput.gameObject, root);
                go.name = "ProfileNameInput";
                PlaceCenter(go.GetComponent<RectTransform>(), new Vector2(-110f, 204f), new Vector2(220f, 44f));

                profileNameInput = go.GetComponent<InputField>();
                profileNameInput.interactable = true;
                profileNameInput.characterLimit = PlayerProfile.MaxNameLength;
                profileNameInput.onValueChanged.RemoveAllListeners();
                profileNameInput.onEndEdit.RemoveAllListeners();
                profileNameInput.onEndEdit.AddListener(OnProfileNameEdited);
                if (profileNameInput.placeholder is Text ph) ph.text = LocalizationManager.Get("settings_player_name_hint");
            }

            // Ảnh đại diện đang chọn (bấm vào cũng mở popup)
            if (root.Find("AvatarPreview") == null)
            {
                GameObject pv = new GameObject("AvatarPreview", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                pv.transform.SetParent(root, false);
                PlaceCenter(pv.GetComponent<RectTransform>(), new Vector2(66f, 204f), new Vector2(84f, 84f));
                avatarPreview = pv.GetComponent<Image>();
                avatarPreview.preserveAspect = true;
                avatarPreview.sprite = AvatarLibrary.Get(PlayerProfile.AvatarIndex);
                avatarPreview.raycastTarget = false; // chỉ hiển thị, không bấm được

                GameObject ringGo = new GameObject("Ring", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                ringGo.transform.SetParent(pv.transform, false);
                RectTransform rr = ringGo.GetComponent<RectTransform>();
                rr.anchorMin = Vector2.zero;
                rr.anchorMax = Vector2.one;
                rr.offsetMin = new Vector2(-7f, -7f);
                rr.offsetMax = new Vector2(7f, 7f);
                Image ring = ringGo.GetComponent<Image>();
                ring.sprite = AvatarLibrary.RingSprite;
                ring.color = new Color(0.40f, 0.85f, 1f, 1f);
                ring.raycastTarget = false;

                Button pb = pv.GetComponent<Button>();
                pb.interactable = false;
                pb.transition = Selectable.Transition.None;
                pb.navigation = new Navigation { mode = Navigation.Mode.None };
            }
            else
            {
                Transform pvT = root.Find("AvatarPreview");
                PlaceCenter((RectTransform)pvT, new Vector2(66f, 204f), new Vector2(84f, 84f));
                avatarPreview = pvT.GetComponent<Image>();
            }

            // Nút ĐỔI ẢNH (nhân bản từ nút Đóng để giữ đúng phong cách HUD)
            if (closeSettingsModalButton != null && root.Find("BtnChangeAvatar") == null)
            {
                changeAvatarButton = Instantiate(closeSettingsModalButton, root);
                changeAvatarButton.name = "BtnChangeAvatar";
                changeAvatarButton.onClick.RemoveAllListeners();
                PlaceCenter((RectTransform)changeAvatarButton.transform, new Vector2(170f, 204f), new Vector2(92f, 34f));
                ReplaceHudButtonIcon(changeAvatarButton, LocalizationManager.Get("settings_change_avatar"), 12);
                changeAvatarButton.onClick.AddListener(OpenAvatarPicker);
            }
            else if (root.Find("BtnChangeAvatar") != null)
            {
                PlaceCenter((RectTransform)root.Find("BtnChangeAvatar"), new Vector2(170f, 204f), new Vector2(92f, 34f));
            }

            BuildAvatarPicker(root);
            if (avatarPicker != null) avatarPicker.transform.SetAsLastSibling();

            PlayerProfile.OnChanged -= RefreshProfileViews;
            PlayerProfile.OnChanged += RefreshProfileViews;
            DisplayGraphicsSettings.OnSettingsChanged -= HandleDisplayGraphicsSettingsChanged;
            DisplayGraphicsSettings.OnSettingsChanged += HandleDisplayGraphicsSettingsChanged;
            RefreshProfileViews();
        }

        private void EnsureMusicTrackDropdown(Transform settingsRoot, float yPos = 42f)
        {
            if (settingsRoot == null) return;
            Text sample = settingsRoot.GetComponentInChildren<Text>(true);
            Font font = sample != null ? sample.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            musicTrackCarousel = MusicTrackCarouselUI.Create(settingsRoot, "MusicTrackDropdown", font, new Vector2(144f, yPos), new Vector2(152f, 34f));
            if (musicTrackCarousel != null)
            {
                PlaceCenter((RectTransform)musicTrackCarousel.transform, new Vector2(144f, yPos), new Vector2(152f, 34f));
            }
        }

        private void EnsureDisplayAndGraphicsControls(Transform settingsRoot)
        {
            if (settingsRoot == null) return;
            Text sample = settingsRoot.GetComponentInChildren<Text>(true);
            Font font = sample != null ? sample.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Ẩn các thành phần Độ phân giải / Chế độ hiển thị cũ nếu từng tồn tại trong cây đối tượng
            string[] deprecatedNames = { "LblResolution", "ResolutionCarousel", "LblDisplayMode", "DisplayModeCarousel" };
            for (int i = 0; i < deprecatedNames.Length; i++)
            {
                Transform oldNode = settingsRoot.Find(deprecatedNames[i]);
                if (oldNode != null) oldNode.gameObject.SetActive(false);
            }

            graphicsQualityLabel = EnsureSettingsLabelAt(settingsRoot, "LblGraphicsQuality", new Vector2(0f, -72f), new Vector2(440f, 24f), "settings_graphics");

            Transform existingCarousel = settingsRoot.Find("GraphicsQualityCarousel");
            if (existingCarousel != null)
            {
                PlaceCenter((RectTransform)existingCarousel, new Vector2(0f, -106f), new Vector2(440f, 38f));
            }

            graphicsQualityCarousel = OptionCarouselUI.Create(
                settingsRoot,
                "GraphicsQualityCarousel",
                font,
                new Vector2(0f, -106f),
                new Vector2(440f, 38f),
                () => DisplayGraphicsSettings.QualityTierCount,
                () => DisplayGraphicsSettings.QualityTier,
                DisplayGraphicsSettings.GetQualityLabel,
                DisplayGraphicsSettings.SetQualityTier);
        }

        private void HandleDisplayGraphicsSettingsChanged()
        {
            RefreshDisplayAndGraphicsOptions(false);
        }

        private void RefreshDisplayAndGraphicsOptions(bool syncWindowMode = true)
        {
            if (graphicsQualityCarousel != null)
            {
                graphicsQualityCarousel.RefreshLocalization();
                graphicsQualityCarousel.SyncFromSource(false);
            }
        }

        private void RefreshMusicTrackDropdownOptions()
        {
            if (musicTrackCarousel == null) return;
            musicTrackCarousel.RefreshLocalization();
            musicTrackCarousel.SyncFromSettings(false);
        }

        /// <summary>Khung popup kiểu HUD (nền mờ + thẻ vát góc + viền) dùng chung cho các popup con.</summary>
        private static GameObject CreatePopupFrame(Transform parent, string objName, Vector2 size)
        {
            GameObject popup = new GameObject(objName, typeof(RectTransform));
            popup.transform.SetParent(parent, false);
            PlaceCenter(popup.GetComponent<RectTransform>(), Vector2.zero, size);

            GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dim.transform.SetParent(popup.transform, false);
            dim.GetComponent<RectTransform>().sizeDelta = new Vector2(6000f, 4000f);
            dim.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.08f, 0.78f);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            card.transform.SetParent(popup.transform, false);
            RectTransform cr = card.GetComponent<RectTransform>();
            cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = Vector2.zero; cr.offsetMax = Vector2.zero;
            SkewedPanelGraphic cardG = card.GetComponent<SkewedPanelGraphic>();
            cardG.color = new Color(0.06f, 0.10f, 0.18f, 0.99f);
            cardG.SetInsets(0f, 30f, 30f, 0f);
            cardG.raycastTarget = true;

            GameObject frame = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            frame.transform.SetParent(popup.transform, false);
            RectTransform fr = frame.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;
            BorderProgressGraphic frameG = frame.GetComponent<BorderProgressGraphic>();
            frameG.SetInsets(0f, 30f, 30f, 0f);
            frameG.SetBaseColor(new Color(0.42f, 0.56f, 0.74f, 1f));
            frameG.raycastTarget = false;
            return popup;
        }

        /// <summary>Popup chọn ảnh đại diện (lưới avatar 9 cột x 3 hàng) cùng phong cách các popup ở sảnh.</summary>
        private void BuildAvatarPicker(Transform settingsRoot)
        {
            if (settingsRoot.Find("AvatarPickerModal") != null)
            {
                avatarPicker = settingsRoot.Find("AvatarPickerModal").gameObject;
                return;
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject popup = CreatePopupFrame(settingsRoot, "AvatarPickerModal", new Vector2(720f, 460f));

            avatarPickerTitle = NewConfigText(popup.transform, "Title", LocalizationManager.Get("avatar_picker_title"), font);
            avatarPickerTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            avatarPickerTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            avatarPickerTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            avatarPickerTitle.rectTransform.anchoredPosition = new Vector2(0f, -25f);
            avatarPickerTitle.rectTransform.sizeDelta = new Vector2(0f, 40f);

            avatarImages = new Image[AvatarLibrary.Count];
            avatarRings = new Image[AvatarLibrary.Count];
            for (int i = 0; i < AvatarLibrary.Count; i++)
            {
                int row = i / 9;
                int col = i % 9;
                CreateAvatarButton(popup.transform, i, new Vector2((col - 4) * 74f, 65f - row * 84f));
            }

            if (closeSettingsModalButton != null)
            {
                closePickerButton = Instantiate(closeSettingsModalButton, popup.transform);
                closePickerButton.name = "BtnClosePicker";
                closePickerButton.onClick.RemoveAllListeners();
                PlaceCenter((RectTransform)closePickerButton.transform, new Vector2(0f, -178f), new Vector2(260f, 46f));
                ReplaceHudButtonIcon(closePickerButton, LocalizationManager.Get("settings_close"), 15);
                foreach (Transform ch in closePickerButton.transform)
                {
                    if (ch.name == "Icon" || ch.name == "Q" || ch.name == "Glyph") ch.gameObject.SetActive(false); // ẩn icon/phím tắt thừa lòi ra ngoài
                }
                closePickerButton.onClick.AddListener(CloseAvatarPicker);
            }

            LobbyModalStyler.StyleModal(popup, LobbyModalStyler.AccentBlue);
            avatarPicker = popup;
            popup.SetActive(false);
        }

        private void OpenAvatarPicker()
        {
            if (avatarPicker == null) return;
            RefreshProfileViews();
            avatarPicker.SetActive(true);
            avatarPicker.transform.SetAsLastSibling();
        }

        private void CloseAvatarPicker()
        {
            if (avatarPicker != null) avatarPicker.SetActive(false);
        }

        private static void ConfigureCompactHudButton(Button b, string label, int fontSize)
        {
            if (b == null) return;
            foreach (Transform ch in b.transform)
            {
                if (ch.name == "Icon" || ch.name == "Q" || ch.name == "Glyph")
                {
                    ch.gameObject.SetActive(false);
                }
            }
            foreach (Text t in b.GetComponentsInChildren<Text>(true))
            {
                if (t.gameObject.name == "Label")
                {
                    t.text = label;
                    t.fontSize = fontSize;
                    t.alignment = TextAnchor.MiddleCenter;
                    t.rectTransform.offsetMin = new Vector2(0f, t.rectTransform.offsetMin.y);
                    t.rectTransform.offsetMax = new Vector2(0f, t.rectTransform.offsetMax.y);
                }
            }
        }

        private void CreateAvatarButton(Transform parent, int index, Vector2 pos)
        {
            GameObject go = new GameObject("Avatar_" + index, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            PlaceCenter(go.GetComponent<RectTransform>(), pos, new Vector2(60f, 60f));

            Image img = go.GetComponent<Image>();
            img.sprite = AvatarLibrary.Get(index);
            img.preserveAspect = true;
            avatarImages[index] = img;

            GameObject ringGo = new GameObject("Ring", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ringGo.transform.SetParent(go.transform, false);
            RectTransform rr = ringGo.GetComponent<RectTransform>();
            rr.anchorMin = Vector2.zero;
            rr.anchorMax = Vector2.one;
            rr.offsetMin = new Vector2(-8f, -8f);
            rr.offsetMax = new Vector2(8f, 8f);
            Image ring = ringGo.GetComponent<Image>();
            ring.sprite = AvatarLibrary.RingSprite;
            ring.color = AvatarRingColor;
            ring.raycastTarget = false;
            avatarRings[index] = ring;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            int captured = index;
            btn.onClick.AddListener(() => OnAvatarPicked(captured));
        }

        private void OnProfileNameEdited(string value)
        {
            PlayerProfile.SetName(value);
            if (profileNameInput != null) profileNameInput.SetTextWithoutNotify(PlayerProfile.Name);
        }

        private void OnAvatarPicked(int index)
        {
            PlayerProfile.SetAvatar(index);
        }

        /// <summary>Đồng bộ mọi nơi hiển thị tên/avatar (Cài đặt, popup chọn, modal độ khó) theo PlayerProfile.</summary>
        private void RefreshProfileViews()
        {
            string n = PlayerProfile.Name;
            if (profileNameInput != null && !profileNameInput.isFocused) profileNameInput.SetTextWithoutNotify(n);
            if (playerNameInput != null)
            {
                playerNameInput.SetTextWithoutNotify(n);
                playerNameInput.interactable = false; // chỉ hiển thị; đổi tên trong Cài đặt
            }

            int selected = AvatarLibrary.Wrap(PlayerProfile.AvatarIndex);
            if (avatarPreview != null) avatarPreview.sprite = AvatarLibrary.Get(selected);

            if (avatarImages == null || avatarRings == null) return;
            for (int i = 0; i < avatarImages.Length; i++)
            {
                if (avatarImages[i] == null) continue;
                bool on = i == selected;
                avatarImages[i].color = on ? Color.white : new Color(0.72f, 0.72f, 0.72f, 1f);
                if (avatarRings[i] != null) avatarRings[i].gameObject.SetActive(on);
            }
        }

        private void SetupDropdowns()
        {
            PopulateDropdownsLocalized();
            if (raceTargetDropdown != null) raceTargetDropdown.value = 1; // Mặc định Race to 5
            if (shotTimerDropdown != null) shotTimerDropdown.value = 1; // Mặc định 30 giây

            RefreshProfileViews();
        }

        private void PopulateDropdownsLocalized()
        {
            if (raceTargetDropdown != null)
            {
                int cur = raceTargetDropdown.value;
                raceTargetDropdown.ClearOptions();
                raceTargetDropdown.AddOptions(new List<string> {
                    LocalizationManager.Get("opt_race_3"),
                    LocalizationManager.Get("opt_race_5"),
                    LocalizationManager.Get("opt_race_7"),
                    LocalizationManager.Get("opt_race_9")
                });
                raceTargetDropdown.value = Mathf.Clamp(cur, 0, 3);
                raceTargetDropdown.RefreshShownValue();
            }

            if (shotTimerDropdown != null)
            {
                int cur = shotTimerDropdown.value;
                shotTimerDropdown.ClearOptions();
                shotTimerDropdown.AddOptions(new List<string> {
                    LocalizationManager.Get("opt_timer_unlimited"),
                    LocalizationManager.Get("opt_timer_30"),
                    LocalizationManager.Get("opt_timer_45"),
                    LocalizationManager.Get("opt_timer_60")
                });
                shotTimerDropdown.value = Mathf.Clamp(cur, 0, 3);
                shotTimerDropdown.RefreshShownValue();
            }
        }

        private void RefreshAllLocalizedTexts()
        {
            // Menu chính & Tiêu đề Game trên HeaderPanel
            if (playVsAIButton != null && playVsAIButton.transform.parent != null && playVsAIButton.transform.parent.parent != null)
            {
                Transform menuCard = playVsAIButton.transform.parent.parent;
                SetChildText(menuCard, "MenuHeader", LocalizationManager.Get("menu_header"));
                Transform canvasRoot = menuCard.parent;
                if (canvasRoot != null)
                {
                    Transform headerPanel = canvasRoot.Find("HeaderPanel");
                    if (headerPanel != null)
                    {
                        BrandLogoUI.AttachToLobbyHeader(headerPanel);
                    }
                    AgeRatingBadgeUI.AttachToCanvas(canvasRoot);
                    SupportDonateUI.AttachToCanvas(canvasRoot);
                }
            }
            SetButtonText(playVsAIButton, LocalizationManager.Get("menu_play_ai"));
            SetButtonText(playOnlineButton, LocalizationManager.Get("menu_play_online"));
            SetButtonText(rulesButton, LocalizationManager.Get("menu_rules"));
            SetButtonText(settingsButton, LocalizationManager.Get("menu_settings"));
            SetButtonText(quitGameButton, LocalizationManager.Get("menu_quit"));

            // Settings Modal
            if (settingsModalRoot != null)
            {
                SetChildText(settingsModalRoot.transform, "Title", LocalizationManager.Get("settings_title"));
                SetChildText(settingsModalRoot.transform, "LblMaster", LocalizationManager.Get("settings_master"));
                SetChildText(settingsModalRoot.transform, "LblMusic", LocalizationManager.Get("settings_music"));
                SetChildText(settingsModalRoot.transform, "LblSFX", LocalizationManager.Get("settings_sfx"));
                if (languageLabel != null)
                {
                    languageLabel.text = LocalizationManager.Get("settings_language");
                    LobbyModalStyler.StyleSectionLabel(languageLabel);
                }
                if (graphicsQualityLabel != null)
                {
                    graphicsQualityLabel.text = LocalizationManager.Get("settings_graphics");
                    LobbyModalStyler.StyleSectionLabel(graphicsQualityLabel);
                }
                if (profileNameLabel != null) profileNameLabel.text = LocalizationManager.Get("settings_player_name");
                if (changeAvatarButton != null) ReplaceHudButtonIcon(changeAvatarButton, LocalizationManager.Get("settings_change_avatar"), 13);
                if (avatarPickerTitle != null) avatarPickerTitle.text = LocalizationManager.Get("avatar_picker_title");
                if (closePickerButton != null) SetButtonText(closePickerButton, LocalizationManager.Get("settings_close"));
                if (profileNameInput != null && profileNameInput.placeholder is Text namePh) namePh.text = LocalizationManager.Get("settings_player_name_hint");
                ConfigureCompactHudButton(closeSettingsModalButton, LocalizationManager.Get("settings_close"), 15);
                if (languageDropdown != null)
                {
                    languageDropdown.SetValueWithoutNotify(LocalizationManager.CurrentLanguageIndex);
                    if (languageDropdown.captionText != null)
                    {
                        languageDropdown.captionText.text = LocalizationManager.LanguageNames[LocalizationManager.CurrentLanguageIndex];
                    }
                }
                RefreshMusicTrackDropdownOptions();
                RefreshDisplayAndGraphicsOptions(false);
            }

            // Difficulty Modal
            if (difficultyModalRoot != null)
            {
                SetChildText(difficultyModalRoot.transform, "Title", LocalizationManager.Get("diff_title"));
                SetButtonText(diffEasyButton, LocalizationManager.Get("diff_easy"));
                SetButtonText(diffNormalButton, LocalizationManager.Get("diff_normal"));
                SetButtonText(diffHardButton, LocalizationManager.Get("diff_hard"));
                SetChildText(difficultyModalRoot.transform, "NameLabel", LocalizationManager.Get("diff_player_name"));
                SetChildText(difficultyModalRoot.transform, "LblPlayerName", LocalizationManager.Get("diff_player_name"));
                SetChildText(difficultyModalRoot.transform, "DiffLabel", LocalizationManager.Get("diff_level_header"));
                SetChildText(difficultyModalRoot.transform, "RaceLabel", LocalizationManager.Get("diff_race"));
                SetChildText(difficultyModalRoot.transform, "LblRace", LocalizationManager.Get("diff_race"));
                SetChildText(difficultyModalRoot.transform, "TimerLabel", LocalizationManager.Get("diff_timer"));
                SetChildText(difficultyModalRoot.transform, "LblTimer", LocalizationManager.Get("diff_timer"));
                SetButtonText(startOfflineMatchButton, LocalizationManager.Get("diff_start"));
                SetButtonText(closeDifficultyModalButton, LocalizationManager.Get("settings_close"));

                Transform aimToggleTrans = difficultyModalRoot.transform.Find("AimGuideToggle");
                if (aimToggleTrans != null) SetChildText(aimToggleTrans, "Label", LocalizationManager.Get("diff_aim_guide"));

                Transform introToggleTrans = difficultyModalRoot.transform.Find("RackIntroToggle");
                if (introToggleTrans != null) SetChildText(introToggleTrans, "Label", LocalizationManager.Get("diff_rack_intro"));
            }

            // Online Modal
            if (onlineModalRoot != null)
            {
                SetChildText(onlineModalRoot.transform, "Title", LocalizationManager.Get("online_panel_title"));
            }
            if (onlineRoomUI != null)
            {
                onlineRoomUI.RefreshAllLocalizedTexts();
            }

            // Quit Confirm Modal
            if (quitConfirmModalRoot != null)
            {
                SetChildText(quitConfirmModalRoot.transform, "Title", LocalizationManager.Get("quit_title"));
                SetChildText(quitConfirmModalRoot.transform, "ConfirmText", LocalizationManager.Get("quit_msg"));
                SetChildText(quitConfirmModalRoot.transform, "Message", LocalizationManager.Get("quit_msg"));
                SetButtonText(quitConfirmYesButton, LocalizationManager.Get("btn_yes"));
                SetButtonText(quitConfirmNoButton, LocalizationManager.Get("btn_no"));
            }

            // Rules Modal
            if (rulesModalRoot != null)
            {
                SetChildText(rulesModalRoot.transform, "Title", LocalizationManager.Get("rules_title"));
                SetButtonText(closeRulesModalButton, LocalizationManager.Get("rules_close_btn"));
                RefreshRulesModalTabsLocalized();
            }

            // Cập nhật Difficulty Cards nếu đã tạo
            if (difficultyCards != null && difficultyCards.Length == 3)
            {
                if (difficultyCards[0] != null) difficultyCards[0].SetTitle(LocalizationManager.Get("diff_easy"));
                if (difficultyCards[1] != null) difficultyCards[1].SetTitle(LocalizationManager.Get("diff_normal"));
                if (difficultyCards[2] != null) difficultyCards[2].SetTitle(LocalizationManager.Get("diff_hard"));
            }

            PopulateDropdownsLocalized();
            RefreshOnlineConfigSummary();
            RefreshProfileViews();

            if (onlineConfigPopup != null)
            {
                SetChildText(onlineConfigPopup.transform, "Title", LocalizationManager.Get("online_config_title"));
                SetChildText(onlineConfigPopup.transform, "RaceLabel", LocalizationManager.Get("diff_race"));
                SetChildText(onlineConfigPopup.transform, "TimerLabel", LocalizationManager.Get("diff_timer"));
                SetChildText(onlineConfigPopup.transform, "BreakMethodLabel", LocalizationManager.Get("cfg_first_break"));
                SelectOnlineBreakMethod(selectedOnlineBreakMethod);
                Transform intro = onlineConfigPopup.transform.Find("PopupIntroToggle");
                if (intro != null) SetChildText(intro, "Label", LocalizationManager.Get("diff_rack_intro"));
                Transform aim = onlineConfigPopup.transform.Find("PopupAimToggle");
                if (aim != null) SetChildText(aim, "Label", LocalizationManager.Get("diff_aim_guide"));
                Button conf = onlineConfigPopup.transform.Find("BtnConfirmConfig")?.GetComponent<Button>();
                if (conf != null) ReplaceHudButtonIcon(conf, LocalizationManager.Get("btn_confirm"), 18);
            }
            if (roomConfigButton != null)
            {
                ReplaceHudButtonIcon(roomConfigButton, LocalizationManager.Get("online_config_summary"), 16);
            }
            if (tableSelectorUI != null)
            {
                tableSelectorUI.RefreshAllDisplays();
            }
            if (skillModeMenuButton != null)
            {
                SetButtonText(skillModeMenuButton, Skills.SkillLocalization.Get("skill_mode_btn"));
            }
            if (skillInfoButton != null)
            {
                SetButtonText(skillInfoButton, Skills.SkillLocalization.Get("skill_info_btn"));
            }
            RefreshNetworkAlertTexts();
        }

        private static void SetButtonText(Button b, string val)
        {
            if (b == null || string.IsNullOrEmpty(val)) return;
            Transform lbl = b.transform.Find("Label");
            Text t = lbl != null ? lbl.GetComponent<Text>() : null;
            if (t == null)
            {
                foreach (var candidate in b.GetComponentsInChildren<Text>(true))
                {
                    if (candidate != null && candidate.gameObject.name != "Q")
                    {
                        t = candidate;
                        break;
                    }
                }
            }
            if (t == null) t = b.GetComponentInChildren<Text>(true);
            if (t != null) t.text = val;
        }

        private static void SetChildText(Transform parent, string childName, string val)
        {
            if (parent == null || string.IsNullOrEmpty(childName) || string.IsNullOrEmpty(val)) return;
            Transform c = parent.Find(childName);
            if (c != null)
            {
                Text t = c.GetComponent<Text>();
                if (t != null) t.text = val;
            }
        }

        private void SetupButtonListeners()
        {
            // Main menu
            if (playVsAIButton != null) playVsAIButton.onClick.AddListener(ShowDifficultyModal);
            if (playOnlineButton != null) playOnlineButton.onClick.AddListener(ShowOnlineModal);
            EnsureSkillModeEntry();
            if (settingsButton != null) settingsButton.onClick.AddListener(ShowSettingsModal);
            if (rulesButton != null) rulesButton.onClick.AddListener(ShowRulesModal);
            if (quitGameButton != null) quitGameButton.onClick.AddListener(ShowQuitModal);

            // Difficulty buttons
            if (diffEasyButton != null) diffEasyButton.onClick.AddListener(() => SelectDifficulty(AIDifficulty.Easy));
            if (diffNormalButton != null) diffNormalButton.onClick.AddListener(() => SelectDifficulty(AIDifficulty.Normal));
            if (diffHardButton != null) diffHardButton.onClick.AddListener(() => SelectDifficulty(AIDifficulty.Hard));
            if (startOfflineMatchButton != null) startOfflineMatchButton.onClick.AddListener(OnStartOfflineMatchClicked);
            if (closeDifficultyModalButton != null) closeDifficultyModalButton.onClick.AddListener(HideAllModals);

            // Online modal (chỉ gắn fallback khi không có OnlineRoomUI để tránh ghi đè text trạng thái)
            if (onlineRoomUI == null)
            {
                if (createRoomButton != null) createRoomButton.onClick.AddListener(OnCreateRoomClicked);
                if (joinRoomButton != null) joinRoomButton.onClick.AddListener(OnJoinRoomClicked);
            }
            if (closeOnlineModalButton != null) closeOnlineModalButton.onClick.AddListener(HideAllModals);

            // Settings modal
            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
            if (closeSettingsModalButton != null) closeSettingsModalButton.onClick.AddListener(HideAllModals);

            // Rules modal
            if (closeRulesModalButton != null) closeRulesModalButton.onClick.AddListener(HideAllModals);

            // Quit modal
            if (quitConfirmYesButton != null) quitConfirmYesButton.onClick.AddListener(OnConfirmQuitClicked);
            if (quitConfirmNoButton != null) quitConfirmNoButton.onClick.AddListener(HideAllModals);
        }

        public void SelectDifficulty(AIDifficulty diff)
        {
            selectedDifficulty = diff;
            Debug.Log($"[LobbyUI] Người chơi chọn độ khó: {diff}");

            if (difficultyCards != null && difficultyCards.Length == 3)
            {
                if (difficultyCards[0] != null) difficultyCards[0].SetSelected(diff == AIDifficulty.Easy);
                if (difficultyCards[1] != null) difficultyCards[1].SetSelected(diff == AIDifficulty.Normal);
                if (difficultyCards[2] != null) difficultyCards[2].SetSelected(diff == AIDifficulty.Hard);
                return;
            }

            // Phương án dự phòng khi chưa dựng thẻ: đổi màu nền nút như cũ
            Color activeColor = new Color(0.2f, 0.8f, 0.4f, 1f);
            Color inactiveColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);

            if (diffEasyHighlight != null) diffEasyHighlight.color = (diff == AIDifficulty.Easy) ? activeColor : inactiveColor;
            if (diffNormalHighlight != null) diffNormalHighlight.color = (diff == AIDifficulty.Normal) ? activeColor : inactiveColor;
            if (diffHardHighlight != null) diffHardHighlight.color = (diff == AIDifficulty.Hard) ? activeColor : inactiveColor;
        }

        public void ShowDifficultyModal()
        {
            HideAllModals();
            SyncTickToggles();
            RefreshProfileViews();
            if (tableSelectorUI != null) tableSelectorUI.RefreshAllDisplays();
            if (difficultyModalRoot != null) difficultyModalRoot.SetActive(true);
        }

        public void ShowOnlineModal()
        {
            OpenOnlineModalInMode(false);
        }

        /// <summary>Mở popup Đấu Tuyệt Kỹ: dùng chung popup Online, đổi tiêu đề và hiện nút "Thông tin kỹ năng".</summary>
        public void ShowSkillOnlineModal()
        {
            OpenOnlineModalInMode(true);
        }

        private void OpenOnlineModalInMode(bool skillMode)
        {
            GameSession.LobbySkillModeSelected = skillMode;
            HideAllModals();

            // Chốt chặn ngay từ cửa khi thiết bị không có kết nối mạng:
            // Không mở sảnh Online / không xoay chờ vô ích, bật ngay Popup thông báo chuẩn HUD.
            if (!NetworkManager.HasInternet)
            {
                if (Photon.Pun.PhotonNetwork.NetworkClientState != Photon.Realtime.ClientState.Disconnected)
                {
                    Photon.Pun.PhotonNetwork.Disconnect();
                }
                ShowNetworkAlertModal(NetworkAlertReason.NoInternet, skillMode);
                return;
            }

            RefreshOnlineConfigSummary();
            if (onlineRoomUI != null)
            {
                onlineRoomUI.OpenOnlinePanel();
                if (onlineModalRoot != null && onlineModalRoot.activeSelf)
                {
                    onlineRoomUI.RefreshAllLocalizedTexts();
                }
            }
            else
            {
                if (onlineModalRoot != null) onlineModalRoot.SetActive(true);
                if (onlineStatusText != null) onlineStatusText.text = LocalizationManager.Get("online_status_ready");
            }
            if (skillInfoButton != null) skillInfoButton.gameObject.SetActive(skillMode);
            if (popupAimToggle != null) popupAimToggle.gameObject.SetActive(!skillMode);
        }

        // ---- Popup Cảnh Báo Không Có Kết Nối Mạng / Không Thể Kết Nối Máy Chủ (HUD Cyberpunk) ----

        private GameObject networkAlertModal;
        private RectTransform networkAlertCardRt;
        private BorderProgressGraphic networkAlertFrameG;
        private Image networkAlertBadgeImg;
        private Text networkAlertBangTxt;
        private Text networkAlertTitleText;
        private Text networkAlertBodyText;
        private Text networkAlertHintText;
        private Button networkAlertRetryButton;
        private Button networkAlertCloseButton;
        private NetworkAlertReason lastAlertReason = NetworkAlertReason.NoInternet;
        private bool lastAlertSkillMode;
        private float networkAlertShakeTimer;

        private void HandleOnlineConnectionBlocked(NetworkAlertReason reason)
        {
            ShowNetworkAlertModal(reason, GameSession.LobbySkillModeSelected);
        }

        private void ShowNetworkAlertModal(NetworkAlertReason reason, bool skillMode)
        {
            lastAlertReason = reason;
            lastAlertSkillMode = skillMode;
            EnsureNetworkAlertModal();
            if (networkAlertModal == null) return;

            RefreshNetworkAlertTexts();
            if (networkAlertCardRt != null) networkAlertCardRt.anchoredPosition = Vector2.zero;
            networkAlertShakeTimer = 0f;
            networkAlertModal.SetActive(true);
            networkAlertModal.transform.SetAsLastSibling();
        }

        private void CloseNetworkAlertModal()
        {
            if (networkAlertModal != null && networkAlertModal.activeSelf)
            {
                networkAlertModal.SetActive(false);
            }
        }

        private void OnRetryNetworkAlertClicked()
        {
            if (!NetworkManager.HasInternet)
            {
                lastAlertReason = NetworkAlertReason.NoInternet;
                RefreshNetworkAlertTexts();
                networkAlertShakeTimer = 0.28f;
                return;
            }

            if (networkAlertModal != null) networkAlertModal.SetActive(false);
            OpenOnlineModalInMode(lastAlertSkillMode);
        }

        private void EnsureNetworkAlertModal()
        {
            if (networkAlertModal != null) return;

            Transform modalsContainer = settingsModalRoot != null && settingsModalRoot.transform.parent != null
                ? settingsModalRoot.transform.parent
                : (onlineModalRoot != null && onlineModalRoot.transform.parent != null ? onlineModalRoot.transform.parent : transform);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            networkAlertModal = new GameObject("NetworkAlertModal", typeof(RectTransform));
            networkAlertModal.layer = modalsContainer.gameObject.layer;
            networkAlertModal.transform.SetParent(modalsContainer, false);
            PlaceCenter(networkAlertModal.GetComponent<RectTransform>(), Vector2.zero, new Vector2(680f, 360f));

            // Lớp nền tối chặn click phía dưới
            GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            dim.layer = networkAlertModal.layer;
            dim.transform.SetParent(networkAlertModal.transform, false);
            dim.GetComponent<RectTransform>().sizeDelta = new Vector2(6000f, 4000f);
            dim.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.06f, 0.85f);
            dim.GetComponent<Button>().transition = Selectable.Transition.None;
            dim.GetComponent<Button>().onClick.AddListener(CloseNetworkAlertModal);

            // Container thân thẻ để hỗ trợ hiệu ứng rung nhẹ khi bấm Thử lại mà vẫn chưa bật mạng
            GameObject cardHolder = new GameObject("CardHolder", typeof(RectTransform));
            cardHolder.layer = networkAlertModal.layer;
            cardHolder.transform.SetParent(networkAlertModal.transform, false);
            networkAlertCardRt = cardHolder.GetComponent<RectTransform>();
            PlaceCenter(networkAlertCardRt, Vector2.zero, new Vector2(680f, 360f));

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            card.layer = networkAlertModal.layer;
            card.transform.SetParent(cardHolder.transform, false);
            RectTransform cr = card.GetComponent<RectTransform>();
            cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = Vector2.zero; cr.offsetMax = Vector2.zero;
            SkewedPanelGraphic cardG = card.GetComponent<SkewedPanelGraphic>();
            cardG.color = new Color(0.07f, 0.09f, 0.16f, 0.99f);
            cardG.SetInsets(0f, 26f, 26f, 0f);
            cardG.SetBottomDarken(0.45f);
            cardG.raycastTarget = true;

            GameObject frame = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            frame.layer = networkAlertModal.layer;
            frame.transform.SetParent(cardHolder.transform, false);
            RectTransform fr = frame.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;
            networkAlertFrameG = frame.GetComponent<BorderProgressGraphic>();
            networkAlertFrameG.SetInsets(0f, 26f, 26f, 0f);
            networkAlertFrameG.SetBaseColor(new Color(1f, 0.42f, 0.36f, 1f));
            networkAlertFrameG.raycastTarget = false;

            // Huy hiệu chấm than cảnh báo (!)
            GameObject badge = new GameObject("WarnBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            badge.layer = networkAlertModal.layer;
            badge.transform.SetParent(cardHolder.transform, false);
            RectTransform brt = badge.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0f, -54f);
            brt.sizeDelta = new Vector2(58f, 58f);
            networkAlertBadgeImg = badge.GetComponent<Image>();
            networkAlertBadgeImg.sprite = AvatarLibrary.DotSprite;
            networkAlertBadgeImg.color = new Color(0.95f, 0.32f, 0.28f, 1f);
            networkAlertBadgeImg.raycastTarget = false;

            GameObject bangGo = new GameObject("Bang", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            bangGo.layer = networkAlertModal.layer;
            bangGo.transform.SetParent(badge.transform, false);
            RectTransform bangRt = bangGo.GetComponent<RectTransform>();
            bangRt.anchorMin = Vector2.zero; bangRt.anchorMax = Vector2.one; bangRt.offsetMin = Vector2.zero; bangRt.offsetMax = Vector2.zero;
            networkAlertBangTxt = bangGo.GetComponent<Text>();
            networkAlertBangTxt.font = font; networkAlertBangTxt.text = "!"; networkAlertBangTxt.fontSize = 38; networkAlertBangTxt.fontStyle = FontStyle.Bold;
            networkAlertBangTxt.alignment = TextAnchor.MiddleCenter; networkAlertBangTxt.color = Color.white; networkAlertBangTxt.raycastTarget = false;

            // Tiêu đề
            GameObject tGo = new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            tGo.layer = networkAlertModal.layer;
            tGo.transform.SetParent(cardHolder.transform, false);
            RectTransform trt = tGo.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0f, -110f);
            trt.sizeDelta = new Vector2(610f, 36f);
            networkAlertTitleText = tGo.GetComponent<Text>();
            networkAlertTitleText.font = font; networkAlertTitleText.fontSize = 23; networkAlertTitleText.fontStyle = FontStyle.Bold;
            networkAlertTitleText.alignment = TextAnchor.MiddleCenter; networkAlertTitleText.color = new Color(1f, 0.52f, 0.45f, 1f);
            networkAlertTitleText.raycastTarget = false;

            // Nội dung giải thích
            GameObject bGo = new GameObject("Body", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            bGo.layer = networkAlertModal.layer;
            bGo.transform.SetParent(cardHolder.transform, false);
            RectTransform bodyRt = bGo.GetComponent<RectTransform>();
            bodyRt.anchorMin = bodyRt.anchorMax = new Vector2(0.5f, 0.5f);
            bodyRt.pivot = new Vector2(0.5f, 0.5f);
            bodyRt.anchoredPosition = new Vector2(0f, -4f);
            bodyRt.sizeDelta = new Vector2(600f, 76f);
            networkAlertBodyText = bGo.GetComponent<Text>();
            networkAlertBodyText.font = font; networkAlertBodyText.fontSize = 16; networkAlertBodyText.fontStyle = FontStyle.Normal;
            networkAlertBodyText.alignment = TextAnchor.MiddleCenter; networkAlertBodyText.color = new Color(0.92f, 0.96f, 1f, 1f);
            networkAlertBodyText.lineSpacing = 1.28f;
            networkAlertBodyText.raycastTarget = false;

            // Dòng gợi ý hành động (có thể chơi với AI ngoại tuyến)
            GameObject hGo = new GameObject("Hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            hGo.layer = networkAlertModal.layer;
            hGo.transform.SetParent(cardHolder.transform, false);
            RectTransform hrt = hGo.GetComponent<RectTransform>();
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0f);
            hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.anchoredPosition = new Vector2(0f, 102f);
            hrt.sizeDelta = new Vector2(610f, 34f);
            networkAlertHintText = hGo.GetComponent<Text>();
            networkAlertHintText.font = font; networkAlertHintText.fontSize = 14; networkAlertHintText.fontStyle = FontStyle.Bold;
            networkAlertHintText.alignment = TextAnchor.MiddleCenter; networkAlertHintText.color = new Color(0.35f, 0.88f, 1f, 1f);
            networkAlertHintText.raycastTarget = false;

            // 2 nút hành động: [THỬ LẠI] và [QUAY LẠI [ESC]]
            networkAlertRetryButton = Skills.SkillUiKit.NewButton("BtnNetworkRetry", cardHolder.transform,
                LocalizationManager.Get("net_btn_retry"),
                new Vector2(0.5f, 0f), new Vector2(-128f, 42f), new Vector2(228f, 44f),
                new Color(0.14f, 0.54f, 0.34f, 1f), new Color(0.35f, 0.96f, 0.62f, 1f),
                OnRetryNetworkAlertClicked, 15, Color.white);

            networkAlertCloseButton = Skills.SkillUiKit.NewButton("BtnNetworkClose", cardHolder.transform,
                LocalizationManager.Get("net_btn_close"),
                new Vector2(0.5f, 0f), new Vector2(128f, 42f), new Vector2(228f, 44f),
                new Color(0.18f, 0.27f, 0.42f, 1f), new Color(0.45f, 0.78f, 1f, 1f),
                CloseNetworkAlertModal, 15, Color.white);

            networkAlertModal.SetActive(false);
        }

        private void RefreshNetworkAlertTexts()
        {
            if (networkAlertModal == null) return;

            string modeLabel = lastAlertSkillMode
                ? Skills.SkillLocalization.Get("skill_mode_btn")
                : LocalizationManager.Get("menu_play_online");

            bool isServerFull = lastAlertReason == NetworkAlertReason.ServerFull;
            if (networkAlertFrameG != null)
            {
                networkAlertFrameG.SetBaseColor(isServerFull
                    ? new Color(1f, 0.72f, 0.22f, 1f)
                    : new Color(1f, 0.42f, 0.36f, 1f));
            }
            if (networkAlertBadgeImg != null)
            {
                networkAlertBadgeImg.color = isServerFull
                    ? new Color(0.96f, 0.65f, 0.12f, 1f)
                    : new Color(0.95f, 0.32f, 0.28f, 1f);
            }
            if (networkAlertBangTxt != null)
            {
                networkAlertBangTxt.color = isServerFull
                    ? new Color(0.10f, 0.06f, 0.02f, 1f)
                    : Color.white;
            }
            if (networkAlertTitleText != null)
            {
                networkAlertTitleText.color = isServerFull
                    ? new Color(1f, 0.84f, 0.30f, 1f)
                    : new Color(1f, 0.52f, 0.45f, 1f);

                switch (lastAlertReason)
                {
                    case NetworkAlertReason.ServerFull:
                        networkAlertTitleText.text = LocalizationManager.Get("net_server_full_title");
                        break;
                    case NetworkAlertReason.ServerUnreachable:
                        networkAlertTitleText.text = LocalizationManager.Get("net_server_unreachable_title");
                        break;
                    case NetworkAlertReason.LostInLobby:
                        networkAlertTitleText.text = LocalizationManager.Get("net_lost_lobby_title");
                        break;
                    default:
                        networkAlertTitleText.text = LocalizationManager.Get("net_offline_title");
                        break;
                }
            }

            if (networkAlertBodyText != null)
            {
                switch (lastAlertReason)
                {
                    case NetworkAlertReason.ServerFull:
                        networkAlertBodyText.text = LocalizationManager.Format("net_server_full_body", modeLabel);
                        break;
                    case NetworkAlertReason.ServerUnreachable:
                        networkAlertBodyText.text = LocalizationManager.Format("net_server_unreachable_body", modeLabel);
                        break;
                    case NetworkAlertReason.LostInLobby:
                        networkAlertBodyText.text = LocalizationManager.Format("net_lost_lobby_body", modeLabel);
                        break;
                    default:
                        networkAlertBodyText.text = LocalizationManager.Format("net_offline_body", modeLabel);
                        break;
                }
            }

            if (networkAlertHintText != null)
            {
                networkAlertHintText.text = isServerFull
                    ? LocalizationManager.Get("net_server_full_hint")
                    : LocalizationManager.Get("net_offline_hint");
            }

            if (networkAlertRetryButton != null) SetButtonText(networkAlertRetryButton, LocalizationManager.Get("net_btn_retry"));
            if (networkAlertCloseButton != null) SetButtonText(networkAlertCloseButton, LocalizationManager.Get("net_btn_close"));
        }

        private Button skillModeMenuButton;
        private Button skillInfoButton;

        /// <summary>
        /// Thêm nút "ĐẤU TUYỆT KỸ" ngay dưới nút Đấu Online trên menu chính (nhân bản kiểu dáng nút Online, tông cam)
        /// và nút "THÔNG TIN KỸ NĂNG" trong popup Online (chỉ hiện khi mở ở chế độ Tuyệt Kỹ).
        /// </summary>
        private void EnsureSkillModeEntry()
        {
            if (playOnlineButton != null && skillModeMenuButton == null)
            {
                Transform container = playOnlineButton.transform.parent;
                GameObject clone = Instantiate(playOnlineButton.gameObject, container);
                clone.name = "BtnPlaySkillMode";
                clone.transform.SetSiblingIndex(playOnlineButton.transform.GetSiblingIndex() + 1);
                skillModeMenuButton = clone.GetComponent<Button>();
                skillModeMenuButton.onClick.RemoveAllListeners();
                skillModeMenuButton.onClick.AddListener(ShowSkillOnlineModal);
                TintToAmber(clone);
                UiIconLibrary.ApplyButtonIcon(skillModeMenuButton, UiIconLibrary.SkillCards, new Color(1f, 0.90f, 0.65f, 1f), 25f, 30f);
                SetButtonText(skillModeMenuButton, Skills.SkillLocalization.Get("skill_mode_btn"));

                // Nới khung menu chính để chứa thêm 1 nút
                RectTransform card = container != null ? container.parent as RectTransform : null;
                if (card != null) card.sizeDelta = new Vector2(card.sizeDelta.x, card.sizeDelta.y + 71f);
            }

            if (onlineModalRoot != null && skillInfoButton == null)
            {
                Transform lobbySub = onlineModalRoot.transform.Find("LobbySubPanel");
                Transform backBtn = lobbySub != null ? lobbySub.Find("BtnBackMenu") : null;
                if (lobbySub != null && backBtn != null)
                {
                    GameObject info = Instantiate(backBtn.gameObject, lobbySub);
                    info.name = "BtnSkillInfo";
                    RectTransform rt = (RectTransform)info.transform;
                    rt.anchoredPosition = new Vector2(0f, -10f);
                    rt.sizeDelta = new Vector2(600f, 44f);
                    skillInfoButton = info.GetComponent<Button>();
                    skillInfoButton.onClick.RemoveAllListeners();
                    skillInfoButton.onClick.AddListener(() =>
                    {
                        Skills.SkillLibraryUI.Open(null);
                    });
                    TintToAmber(info);
                    UiIconLibrary.ApplyButtonIcon(skillInfoButton, UiIconLibrary.SkillCards, new Color(1f, 0.90f, 0.65f, 1f), 25f, 30f);
                    SetButtonText(skillInfoButton, Skills.SkillLocalization.Get("skill_info_btn"));
                    info.SetActive(false);
                }
            }
        }

        /// <summary>Chuyển các màu nhấn (đủ bão hòa) của nút sang tông cam sẫm của chế độ Tuyệt Kỹ.</summary>
        private static void TintToAmber(GameObject go)
        {
            foreach (var g in go.GetComponentsInChildren<Graphic>(true))
            {
                if (g is Text) continue;
                Color c = g.color;
                Color.RGBToHSV(c, out float h, out float s, out float v);
                if (s < 0.25f) continue;
                Color n = Color.HSVToRGB(0.075f, Mathf.Clamp01(s * 1.05f), v);
                n.a = c.a;
                g.color = n;
            }
            // Gỡ hiệu ứng hover nhân bản (đang giữ màu gốc xanh) để ApplyHoverEffects gắn lại theo màu cam mới
            foreach (var hover in go.GetComponentsInChildren<UIHoverEffect>(true))
            {
                DestroyImmediate(hover);
            }
        }

        public void ShowSettingsModal()
        {
            HideAllModals();
            CloseAvatarPicker();
            RefreshProfileViews();
            LoadAudioSettings();
            RefreshMusicTrackDropdownOptions();
            RefreshDisplayAndGraphicsOptions(true);
            if (settingsModalRoot != null) settingsModalRoot.SetActive(true);
        }

        public void ShowRulesModal()
        {
            HideAllModals();
            if (rulesModalRoot != null)
            {
                rulesModalRoot.SetActive(true);
                ShowRulesTab(currentRulesTabIndex);
            }
        }

        private readonly Button[] rulesTabButtons = new Button[5];
        private Text rulesHeadTitleText;
        private Text rulesBodyContentText;
        private int currentRulesTabIndex;

        /// <summary>
        /// Nâng cấp bảng Luật Thi Đấu ở sảnh thành giao diện 5 Tab (Khai Cuộc, Bàn Mở, Phạm Quy, Bi Số 8, Thắng/Thua)
        /// đồng bộ 100% với bảng RulesUI trong trận đấu.
        /// </summary>
        private void EnsureRulesModalTabs()
        {
            if (rulesModalRoot == null) return;

            RectTransform modalRt = rulesModalRoot.GetComponent<RectTransform>();
            if (modalRt != null)
            {
                modalRt.sizeDelta = new Vector2(820f, 600f);
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Transform titleTr = rulesModalRoot.transform.Find("Title");
            if (titleTr is RectTransform titleRt)
            {
                titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 0.5f);
                titleRt.pivot = new Vector2(0.5f, 0.5f);
                titleRt.anchoredPosition = new Vector2(0f, 250f);
                titleRt.sizeDelta = new Vector2(760f, 40f);
            }

            // Tạo hoặc lấy thanh TabsBar chứa 5 nút Tab kiểu HUD
            Transform tabsBarTr = rulesModalRoot.transform.Find("TabsBar");
            if (tabsBarTr == null)
            {
                GameObject tabsBarGo = new GameObject("TabsBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                tabsBarGo.layer = rulesModalRoot.layer;
                tabsBarGo.transform.SetParent(rulesModalRoot.transform, false);
                tabsBarTr = tabsBarGo.transform;

                RectTransform tabRt = tabsBarGo.GetComponent<RectTransform>();
                tabRt.anchorMin = tabRt.anchorMax = new Vector2(0.5f, 0.5f);
                tabRt.pivot = new Vector2(0.5f, 0.5f);
                tabRt.anchoredPosition = new Vector2(0f, 195f);
                tabRt.sizeDelta = new Vector2(760f, 40f);

                HorizontalLayoutGroup tabHz = tabsBarGo.GetComponent<HorizontalLayoutGroup>();
                tabHz.spacing = 8f;
                tabHz.childAlignment = TextAnchor.MiddleCenter;
                tabHz.childControlWidth = true;
                tabHz.childControlHeight = true;
                tabHz.childForceExpandWidth = true;
                tabHz.childForceExpandHeight = true;
            }

            string[] tabNames = { "TabBreak", "TabOpen", "TabFoul", "TabEight", "TabWinLose" };
            string[] tabKeys = { "rules_tab_1_btn", "rules_tab_2_btn", "rules_tab_3_btn", "rules_tab_4_btn", "rules_tab_5_btn" };

            for (int i = 0; i < 5; i++)
            {
                Transform existingTab = tabsBarTr.Find(tabNames[i]);
                Button tabBtn = existingTab != null
                    ? existingTab.GetComponent<Button>()
                    : CreateRulesTabHudButton(tabsBarTr, tabNames[i], LocalizationManager.Get(tabKeys[i]), font);

                rulesTabButtons[i] = tabBtn;
                int capturedIndex = i;
                tabBtn.onClick.RemoveAllListeners();
                tabBtn.onClick.AddListener(() => ShowRulesTab(capturedIndex));
            }

            if (tabsBarTr is RectTransform tbRt)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(tbRt);
            }

            // Tiêu đề chi tiết mục đang chọn (RuleHeadText)
            Transform headTr = rulesModalRoot.transform.Find("RuleHeadText");
            if (headTr == null)
            {
                GameObject headGo = new GameObject("RuleHeadText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                headGo.layer = rulesModalRoot.layer;
                headGo.transform.SetParent(rulesModalRoot.transform, false);
                headTr = headGo.transform;
            }
            RectTransform headRt = headTr.GetComponent<RectTransform>();
            headRt.anchorMin = headRt.anchorMax = new Vector2(0.5f, 0.5f);
            headRt.pivot = new Vector2(0.5f, 0.5f);
            headRt.anchoredPosition = new Vector2(0f, 140f);
            headRt.sizeDelta = new Vector2(760f, 30f);

            rulesHeadTitleText = headTr.GetComponent<Text>();
            rulesHeadTitleText.font = font;
            rulesHeadTitleText.fontSize = 18;
            rulesHeadTitleText.fontStyle = FontStyle.Bold;
            rulesHeadTitleText.alignment = TextAnchor.MiddleLeft;
            rulesHeadTitleText.color = new Color(0.13f, 0.83f, 0.93f, 1f);
            rulesHeadTitleText.raycastTarget = false;

            // Nội dung chi tiết điều luật (RulesBody / RuleBodyText)
            Transform bodyTr = rulesModalRoot.transform.Find("RulesBody") ?? rulesModalRoot.transform.Find("RuleBodyText");
            if (bodyTr == null)
            {
                GameObject bodyGo = new GameObject("RulesBody", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                bodyGo.layer = rulesModalRoot.layer;
                bodyGo.transform.SetParent(rulesModalRoot.transform, false);
                bodyTr = bodyGo.transform;
            }
            RectTransform bodyRt = bodyTr.GetComponent<RectTransform>();
            bodyRt.anchorMin = bodyRt.anchorMax = new Vector2(0.5f, 0.5f);
            bodyRt.pivot = new Vector2(0.5f, 0.5f);
            bodyRt.anchoredPosition = new Vector2(-4f, -26f);
            bodyRt.sizeDelta = new Vector2(690f, 270f);

            rulesBodyContentText = bodyTr.GetComponent<Text>();
            if (rulesBodyContentText.font == null) rulesBodyContentText.font = font;
            rulesBodyContentText.fontSize = 15;
            rulesBodyContentText.fontStyle = FontStyle.Normal;
            rulesBodyContentText.alignment = TextAnchor.UpperLeft;
            rulesBodyContentText.color = Color.white;
            rulesBodyContentText.horizontalOverflow = HorizontalWrapMode.Wrap;
            rulesBodyContentText.verticalOverflow = VerticalWrapMode.Overflow;
            rulesBodyContentText.lineSpacing = 1.35f;
            rulesBodyContentText.supportRichText = true;
            rulesBodyContentText.raycastTarget = false;

            if (closeRulesModalButton != null)
            {
                RectTransform closeRt = closeRulesModalButton.GetComponent<RectTransform>();
                if (closeRt != null)
                {
                    closeRt.anchorMin = closeRt.anchorMax = new Vector2(0.5f, 0.5f);
                    closeRt.pivot = new Vector2(0.5f, 0.5f);
                    closeRt.anchoredPosition = new Vector2(0f, -235f);
                    closeRt.sizeDelta = new Vector2(380f, 44f);
                }
            }

            ShowRulesTab(0);
        }

        private static Button CreateRulesTabHudButton(Transform parent, string name, string label, Font font)
        {
            const float s = 12f;
            const float w = 140f;
            const float h = 38f;
            Color frameColor = new Color(0.42f, 0.56f, 0.74f, 1f);

            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic), typeof(Button), typeof(LayoutElement));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(w, h);

            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;

            SkewedPanelGraphic g = go.GetComponent<SkewedPanelGraphic>();
            g.color = new Color(0.16f, 0.27f, 0.44f, 0.96f);
            g.raycastTarget = true;
            g.SetInsets(0f, s, s, 0f);
            g.SetBottomDarken(0.5f);

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = g;
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.82f, 0.86f, 0.92f, 1f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.60f, 0.66f, 0.76f, 1f);
            cb.selectedColor = cb.normalColor;
            cb.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            GameObject frameGo = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            frameGo.layer = go.layer;
            frameGo.transform.SetParent(go.transform, false);
            RectTransform fr = frameGo.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = Vector2.one;
            fr.offsetMin = Vector2.zero;
            fr.offsetMax = Vector2.zero;
            BorderProgressGraphic bpg = frameGo.GetComponent<BorderProgressGraphic>();
            bpg.raycastTarget = false;
            bpg.SetInsets(0f, s, s, 0f);
            bpg.SetBaseColor(frameColor);

            float tStrip = 3f / h;
            GameObject stripGo = new GameObject("AccentBottom", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            stripGo.layer = go.layer;
            stripGo.transform.SetParent(go.transform, false);
            RectTransform sr = stripGo.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0f, 0f);
            sr.anchorMax = new Vector2(1f, 0f);
            sr.pivot = new Vector2(0.5f, 0f);
            sr.anchoredPosition = Vector2.zero;
            sr.sizeDelta = new Vector2(0f, 3f);
            SkewedPanelGraphic sg = stripGo.GetComponent<SkewedPanelGraphic>();
            sg.raycastTarget = false;
            sg.color = new Color(frameColor.r, frameColor.g, frameColor.b, 0.55f);
            sg.SetInsets(Mathf.Lerp(s, 0f, tStrip), Mathf.Lerp(0f, s, tStrip), s, 0f);

            GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            lblGo.layer = go.layer;
            lblGo.transform.SetParent(go.transform, false);
            RectTransform lr = lblGo.GetComponent<RectTransform>();
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = Vector2.zero;
            lr.offsetMax = Vector2.zero;
            Text txt = lblGo.GetComponent<Text>();
            txt.font = font;
            txt.text = label;
            txt.fontSize = 13;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.raycastTarget = false;

            return btn;
        }

        private void RefreshRulesModalTabsLocalized()
        {
            if (rulesModalRoot == null) return;

            Transform headTr = rulesModalRoot.transform.Find("RuleHeadText");
            if (headTr != null && headTr.GetComponent<Text>() != null)
            {
                // Giữ đồng bộ với RulesUI trong trận
            }

            SetButtonText(rulesTabButtons[0], LocalizationManager.Get("rules_tab_1_btn"));
            SetButtonText(rulesTabButtons[1], LocalizationManager.Get("rules_tab_2_btn"));
            SetButtonText(rulesTabButtons[2], LocalizationManager.Get("rules_tab_3_btn"));
            SetButtonText(rulesTabButtons[3], LocalizationManager.Get("rules_tab_4_btn"));
            SetButtonText(rulesTabButtons[4], LocalizationManager.Get("rules_tab_5_btn"));

            ShowRulesTab(currentRulesTabIndex);
        }

        public void ShowRulesTab(int tabIndex)
        {
            currentRulesTabIndex = Mathf.Clamp(tabIndex, 0, 4);

            for (int i = 0; i < rulesTabButtons.Length; i++)
            {
                if (rulesTabButtons[i] == null) continue;
                var fx = rulesTabButtons[i].GetComponent<UIHoverEffect>();
                if (fx == null) fx = UIHoverEffect.Attach(rulesTabButtons[i].gameObject, true, null, null, 0f, 1.05f);
                fx.SetSelected(i == currentRulesTabIndex);
            }

            string titleKey = $"rules_tab_{currentRulesTabIndex + 1}_title";
            string descKey = $"rules_tab_{currentRulesTabIndex + 1}_desc";

            if (rulesHeadTitleText != null) rulesHeadTitleText.text = LocalizationManager.Get(titleKey);
            if (rulesBodyContentText != null) rulesBodyContentText.text = LocalizationManager.Get(descKey);
        }

        public void ShowQuitModal()
        {
            HideAllModals();
            if (quitConfirmModalRoot != null) quitConfirmModalRoot.SetActive(true);
        }

        public void HideAllModals()
        {
            if (tableSelectorUI != null) tableSelectorUI.CloseSelectorModal();
            if (onlineConfigPopup != null) onlineConfigPopup.SetActive(false);
            if (difficultyModalRoot != null) difficultyModalRoot.SetActive(false);
            if (onlineRoomUI != null) onlineRoomUI.CloseOnlinePanel();
            if (onlineModalRoot != null) onlineModalRoot.SetActive(false);
            if (avatarPicker != null) avatarPicker.SetActive(false);
            if (networkAlertModal != null) networkAlertModal.SetActive(false);
            if (settingsModalRoot != null) settingsModalRoot.SetActive(false);
            if (rulesModalRoot != null) rulesModalRoot.SetActive(false);
            if (quitConfirmModalRoot != null) quitConfirmModalRoot.SetActive(false);
        }

        private void OnStartOfflineMatchClicked()
        {
            RaceTarget race = RaceTarget.RaceTo5;
            if (raceTargetDropdown != null && raceTargetDropdown.value < raceOptions.Length)
            {
                race = raceOptions[raceTargetDropdown.value];
            }

            ShotTimerOption timer = ShotTimerOption.Seconds30;
            if (shotTimerDropdown != null && shotTimerDropdown.value < timerOptions.Length)
            {
                timer = timerOptions[shotTimerDropdown.value];
            }

            string name = PlayerProfile.Name;

            GameSession session = GameSession.GetOrCreateInstance();
            session.StartOfflineMatch(selectedDifficulty, race, timer, name);
        }

        private void OnCreateRoomClicked()
        {
            if (onlineStatusText != null)
            {
                onlineStatusText.text = LocalizationManager.Get("online_connecting");
            }
            Debug.Log("[LobbyUI] Tạo phòng Online (chuẩn bị kết nối)");
        }

        private void OnJoinRoomClicked()
        {
            string code = (roomCodeInput != null) ? roomCodeInput.text.Trim() : "";
            if (string.IsNullOrEmpty(code))
            {
                if (onlineStatusText != null)
                {
                    onlineStatusText.text = $"<color=red>{LocalizationManager.Get("online_id_invalid")}</color>";
                }
                return;
            }

            if (onlineStatusText != null)
            {
                onlineStatusText.text = LocalizationManager.Format("online_searching_room", code);
            }
            Debug.Log($"[LobbyUI] Tham gia phòng {code}");
        }

        private void LoadAudioSettings()
        {
            float master = PlayerPrefs.GetFloat("Volume_Master", 1.0f);
            float music = PlayerPrefs.GetFloat("Volume_Music", 0.8f);
            float sfx = PlayerPrefs.GetFloat("Volume_SFX", 1.0f);

            if (masterVolumeSlider != null) masterVolumeSlider.value = master;
            if (musicVolumeSlider != null) musicVolumeSlider.value = music;
            if (sfxVolumeSlider != null) sfxVolumeSlider.value = sfx;
        }

        private void OnMasterVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat("Volume_Master", val);
            AudioListener.volume = val;
            if (Audio.AudioManager.Instance != null) Audio.AudioManager.Instance.SetMasterVolume(val);
        }

        private void OnMusicVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat("Volume_Music", val);
            if (Audio.AudioManager.Instance != null) Audio.AudioManager.Instance.SetMusicVolume(val);
        }

        private void OnSfxVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat("Volume_SFX", val);
            if (Audio.AudioManager.Instance != null) Audio.AudioManager.Instance.SetSFXVolume(val);
        }

        private void OnConfirmQuitClicked()
        {
            GameSession session = GameSession.GetOrCreateInstance();
            session.QuitGame();
        }
    }
}
