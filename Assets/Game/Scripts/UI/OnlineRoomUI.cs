using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using Game.Billiards.Core;
using Game.Billiards.Network;

namespace Game.Billiards.UI
{
    public class OnlineRoomUI : MonoBehaviour
    {
        [Header("Root Panels")]
        [SerializeField] private GameObject onlineRootPanel;
        [SerializeField] private GameObject lobbySubPanel;
        [SerializeField] private GameObject roomSubPanel;

        [Header("Lobby SubPanel Elements")]
        [SerializeField] private InputField playerNameInput;
        [SerializeField] private Text connectionStatusText;
        [SerializeField] private Button connectButton;
        [SerializeField] private Dropdown raceTargetDropdown;
        [SerializeField] private Dropdown shotTimerDropdown;
        [SerializeField] private Button createRoomButton;
        [SerializeField] private InputField joinRoomCodeInput;
        [SerializeField] private Button joinRoomButton;
        [SerializeField] private Button backToMainMenuButton;

        [Header("Inside Room SubPanel Elements")]
        [SerializeField] private Text roomIdDisplayTitle;
        [SerializeField] private Button copyRoomIdButton;
        [SerializeField] private Text roomSettingsInfoText;
        [SerializeField] private Text player1NameText;
        [SerializeField] private Text player1ReadyBadgeText;
        [SerializeField] private Text player2NameText;
        [SerializeField] private Text player2ReadyBadgeText;
        [SerializeField] private Button toggleReadyButton;
        [SerializeField] private Text toggleReadyButtonText;
        [SerializeField] private Button startMatchButton;
        [SerializeField] private Button leaveRoomButton;
        [SerializeField] private Text roomStatusMessageText;

        private readonly RaceTarget[] raceOptions = new[] { RaceTarget.RaceTo3, RaceTarget.RaceTo5, RaceTarget.RaceTo7, RaceTarget.RaceTo9 };
        private readonly ShotTimerOption[] timerOptions = new[] { ShotTimerOption.Unlimited, ShotTimerOption.Seconds30, ShotTimerOption.Seconds45, ShotTimerOption.Seconds60 };

        private OnlineRoomView roomView;
        private int lastReadyButtonState = -1; // -1: chưa đặt, 0: chưa sẵn sàng (xanh lá), 1: đã sẵn sàng (đỏ)

        private static readonly Color ReadyBody = new Color(0.07f, 0.40f, 0.22f, 0.98f);
        private static readonly Color ReadyFrame = new Color(0.25f, 0.95f, 0.50f, 1f);
        private static readonly Color ReadyHover = new Color(0.13f, 0.60f, 0.33f, 1f);
        private static readonly Color ReadyHoverFrame = new Color(0.60f, 1f, 0.72f, 1f);
        private static readonly Color CancelBody = new Color(0.58f, 0.11f, 0.13f, 0.98f);
        private static readonly Color CancelFrame = new Color(1f, 0.45f, 0.42f, 1f);
        private static readonly Color CancelHover = new Color(0.86f, 0.20f, 0.20f, 1f);
        private static readonly Color CancelHoverFrame = new Color(1f, 0.68f, 0.62f, 1f);

        private void Start()
        {
            SetupDropdowns();
            SetupListeners();
            SubscribeNetworkEvents();

            LocalizationManager.OnLanguageChanged -= RefreshAllLocalizedTexts;
            LocalizationManager.OnLanguageChanged += RefreshAllLocalizedTexts;
            PlayerProfile.OnChanged -= RefreshProfileName;
            PlayerProfile.OnChanged += RefreshProfileName;

            RefreshProfileName();
            RefreshAllLocalizedTexts();
        }

        /// <summary>Ô tên chỉ hiển thị (không cho sửa) - tên được đổi trong Cài đặt ở sảnh.</summary>
        private void RefreshProfileName()
        {
            if (playerNameInput == null) return;
            playerNameInput.text = PlayerProfile.Name;
            playerNameInput.interactable = false;
        }

        /// <summary>Dựng giao diện phòng mới (thẻ người chơi, thanh nút ngang). Gọi từ LobbyUIController sau khi tạo nút cấu hình.</summary>
        public void SetupRoomView(Button configButton)
        {
            if (roomSubPanel == null) return;
            roomView = OnlineRoomView.Build((RectTransform)roomSubPanel.transform, roomIdDisplayTitle, copyRoomIdButton, roomSettingsInfoText,
                configButton, toggleReadyButton, startMatchButton, leaveRoomButton, roomStatusMessageText);
        }

        private void OnDestroy()
        {
            LocalizationManager.OnLanguageChanged -= RefreshAllLocalizedTexts;
            PlayerProfile.OnChanged -= RefreshProfileName;
            UnsubscribeNetworkEvents();
        }

        private void SetupDropdowns()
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

        private void SetupListeners()
        {
            // Nút "Kết nối" không còn cần thiết: game tự kết nối khi mở phòng online (có màn hình chờ + tự thử lại)
            if (connectButton != null) connectButton.gameObject.SetActive(false);
            if (createRoomButton != null) createRoomButton.onClick.AddListener(OnCreateRoomClicked);
            if (joinRoomButton != null) joinRoomButton.onClick.AddListener(OnJoinRoomClicked);
            if (copyRoomIdButton != null) copyRoomIdButton.onClick.AddListener(OnCopyRoomIdClicked);
            if (toggleReadyButton != null) toggleReadyButton.onClick.AddListener(OnToggleReadyClicked);
            if (startMatchButton != null) startMatchButton.onClick.AddListener(OnStartMatchClicked);
            if (leaveRoomButton != null) leaveRoomButton.onClick.AddListener(OnLeaveRoomClicked);
            if (backToMainMenuButton != null) backToMainMenuButton.onClick.AddListener(CloseOnlinePanel);
        }

        private void SubscribeNetworkEvents()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnConnectedToMasterServer += UpdateConnectionStatusUI;
                NetworkManager.Instance.OnRoomCreated += HandleRoomJoined;
                NetworkManager.Instance.OnRoomJoined += HandleRoomJoined;
                NetworkManager.Instance.OnRoomJoinFailed += HandleRoomJoinFailed;
                NetworkManager.Instance.OnRoomModeMismatchDetected += ShowRoomModeMismatchPopup;
                NetworkManager.Instance.OnRoomCreateFailed += HandleRoomCreateFailed;
                NetworkManager.Instance.OnLeftCurrentRoom += HandleRoomLeft;
                NetworkManager.Instance.OnRemotePlayerJoined += HandleRemotePlayerChanged;
                NetworkManager.Instance.OnRemotePlayerLeft += HandleRemotePlayerChanged;
                NetworkManager.Instance.OnRoomPropertiesChanged += RefreshRoomUI;
                NetworkManager.Instance.OnDisconnectedFromServer += HandleDisconnectedFromServer;
            }
        }

        private void UnsubscribeNetworkEvents()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnConnectedToMasterServer -= UpdateConnectionStatusUI;
                NetworkManager.Instance.OnRoomCreated -= HandleRoomJoined;
                NetworkManager.Instance.OnRoomJoined -= HandleRoomJoined;
                NetworkManager.Instance.OnRoomJoinFailed -= HandleRoomJoinFailed;
                NetworkManager.Instance.OnRoomModeMismatchDetected -= ShowRoomModeMismatchPopup;
                NetworkManager.Instance.OnRoomCreateFailed -= HandleRoomCreateFailed;
                NetworkManager.Instance.OnLeftCurrentRoom -= HandleRoomLeft;
                NetworkManager.Instance.OnRemotePlayerJoined -= HandleRemotePlayerChanged;
                NetworkManager.Instance.OnRemotePlayerLeft -= HandleRemotePlayerChanged;
                NetworkManager.Instance.OnRoomPropertiesChanged -= RefreshRoomUI;
                NetworkManager.Instance.OnDisconnectedFromServer -= HandleDisconnectedFromServer;
            }
        }

        public void OpenOnlinePanel()
        {
            if (!NetworkManager.HasInternet)
            {
                if (onlineRootPanel != null) onlineRootPanel.SetActive(false);
                if (PhotonNetwork.NetworkClientState != ClientState.Disconnected)
                {
                    PhotonNetwork.Disconnect();
                }
                OnConnectionBlocked?.Invoke(NetworkAlertReason.NoInternet);
                return;
            }

            if (onlineRootPanel != null) onlineRootPanel.SetActive(true);
            ShowLobbySubPanel();

            RefreshProfileName();
            string name = PlayerProfile.Name;

            wasConnectedDuringSession = NetworkManager.Instance != null && NetworkManager.Instance.IsConnected;

            BuildConnectOverlay();
            connectWaitTime = 0f;
            connectRetryTimer = 0f;
            if (connectCancelButton != null) connectCancelButton.SetActive(true);
            if (connectOverlay != null && NetworkManager.Instance != null && !NetworkManager.Instance.IsConnected)
            {
                connectOverlay.SetActive(true);
                connectOverlay.transform.SetAsLastSibling();
            }
            if (connectionStatusText != null) connectionStatusText.gameObject.SetActive(false);

            if (NetworkManager.Instance != null && !NetworkManager.Instance.IsConnected)
            {
                // (trạng thái kết nối được thể hiện bằng màn hình chờ, không hiển thị dòng chữ)
                NetworkManager.Instance.Connect(name);
            }
            else
            {
                UpdateConnectionStatusUI();
            }
        }

        public void CloseOnlinePanel()
        {
            if (NetworkManager.Instance != null && NetworkManager.Instance.IsInRoom)
            {
                NetworkManager.Instance.LeaveRoom();
            }
            if (onlineRootPanel != null) onlineRootPanel.SetActive(false);
        }

        private void ShowLobbySubPanel()
        {
            if (lobbySubPanel != null) lobbySubPanel.SetActive(true);
            if (roomSubPanel != null) roomSubPanel.SetActive(false);
            UpdateConnectionStatusUI();
        }

        private void ShowRoomSubPanel()
        {
            if (lobbySubPanel != null) lobbySubPanel.SetActive(false);
            if (roomSubPanel != null) roomSubPanel.SetActive(true);
            RefreshRoomUI();
        }

        private void UpdateConnectionStatusUI()
        {
            bool connected = NetworkManager.Instance != null && NetworkManager.Instance.IsConnected;
            if (connectionStatusText != null)
            {
                connectionStatusText.text = connected
                    ? $"<color=#2ecc71>{LocalizationManager.Get("online_connected")}</color>"
                    : $"<color=#e74c3c>{LocalizationManager.Get("online_disconnected")}</color>";
            }

            if (createRoomButton != null) createRoomButton.interactable = connected;
            if (joinRoomButton != null) joinRoomButton.interactable = connected;
        }

        // ---- Màn hình chờ kết nối Photon (chặn mọi thao tác cho đến khi kết nối xong) ----

        public event Action<NetworkAlertReason> OnConnectionBlocked;

        private const float ConnectTimeoutSeconds = 8f;
        private GameObject connectOverlay;
        private Text connectOverlayText;
        private Image[] connectDots;
        private GameObject connectCancelButton;
        private float connectWaitTime;
        private float connectRetryTimer;
        private bool wasConnectedDuringSession;
        private bool isClosingForAlert;

        private void CancelConnectingAndClose()
        {
            if (connectOverlay != null) connectOverlay.SetActive(false);
            CloseOnlinePanel();
            if (PhotonNetwork.NetworkClientState != ClientState.Disconnected &&
                (NetworkManager.Instance == null || !NetworkManager.Instance.IsConnected))
            {
                PhotonNetwork.Disconnect();
            }
        }

        private void TriggerConnectionBlocked(NetworkAlertReason reason)
        {
            if (isClosingForAlert || onlineRootPanel == null || !onlineRootPanel.activeInHierarchy) return;
            isClosingForAlert = true;
            try
            {
                if (connectOverlay != null) connectOverlay.SetActive(false);
                if (mismatchPopupRoot != null) mismatchPopupRoot.SetActive(false);
                CloseOnlinePanel();
                if (PhotonNetwork.NetworkClientState != ClientState.Disconnected)
                {
                    PhotonNetwork.Disconnect();
                }
                OnConnectionBlocked?.Invoke(reason);
            }
            finally
            {
                isClosingForAlert = false;
            }
        }

        private void BuildConnectOverlay()
        {
            if (connectOverlay != null || onlineRootPanel == null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            connectOverlay = new GameObject("ConnectOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            connectOverlay.transform.SetParent(onlineRootPanel.transform, false);
            RectTransform rt = connectOverlay.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(6000f, 4000f);
            connectOverlay.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.08f, 0.92f);

            GameObject ring = new GameObject("Spinner", typeof(RectTransform));
            ring.transform.SetParent(connectOverlay.transform, false);
            RectTransform rr = ring.GetComponent<RectTransform>();
            rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 0.5f);
            rr.anchoredPosition = new Vector2(0f, 30f);
            rr.sizeDelta = new Vector2(10f, 10f);
            connectDots = new Image[10];
            for (int i = 0; i < connectDots.Length; i++)
            {
                GameObject d = new GameObject("Dot" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                d.transform.SetParent(ring.transform, false);
                RectTransform dr = d.GetComponent<RectTransform>();
                dr.sizeDelta = new Vector2(14f, 14f);
                float a = i / (float)connectDots.Length * Mathf.PI * 2f;
                dr.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 34f;
                Image im = d.GetComponent<Image>();
                im.sprite = AvatarLibrary.DotSprite;
                im.color = new Color(0.40f, 0.85f, 1f, 1f);
                im.raycastTarget = false;
                connectDots[i] = im;
            }

            GameObject tg = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            tg.transform.SetParent(connectOverlay.transform, false);
            RectTransform tr = tg.GetComponent<RectTransform>();
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
            tr.anchoredPosition = new Vector2(0f, -55f);
            tr.sizeDelta = new Vector2(600f, 40f);
            connectOverlayText = tg.GetComponent<Text>();
            connectOverlayText.font = font;
            connectOverlayText.fontSize = 22;
            connectOverlayText.fontStyle = FontStyle.Bold;
            connectOverlayText.alignment = TextAnchor.MiddleCenter;
            connectOverlayText.color = Color.white;
            connectOverlayText.raycastTarget = false;

            // Nút hủy luôn hiện ngay để người chơi có thể thoát tức thì nếu không muốn chờ hoặc mất mạng
            connectCancelButton = new GameObject("BtnCancelConnect", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            connectCancelButton.transform.SetParent(connectOverlay.transform, false);
            RectTransform cr = connectCancelButton.GetComponent<RectTransform>();
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.anchoredPosition = new Vector2(0f, -120f);
            cr.sizeDelta = new Vector2(200f, 40f);
            connectCancelButton.GetComponent<Image>().color = new Color(0.20f, 0.28f, 0.40f, 0.95f);
            connectCancelButton.GetComponent<Button>().onClick.AddListener(CancelConnectingAndClose);
            GameObject cl = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            cl.transform.SetParent(connectCancelButton.transform, false);
            RectTransform clr = cl.GetComponent<RectTransform>();
            clr.anchorMin = Vector2.zero; clr.anchorMax = Vector2.one; clr.offsetMin = Vector2.zero; clr.offsetMax = Vector2.zero;
            Text clt = cl.GetComponent<Text>();
            clt.font = font; clt.fontSize = 16; clt.fontStyle = FontStyle.Bold;
            clt.alignment = TextAnchor.MiddleCenter; clt.color = Color.white; clt.raycastTarget = false;
            clt.text = LocalizationManager.Get("online_btn_back");
            connectCancelButton.SetActive(true);

            connectOverlay.SetActive(false);
        }

        private void Update()
        {
            if (mismatchPopupRoot != null && mismatchPopupRoot.activeSelf)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Return) || UnityEngine.Input.GetKeyDown(KeyCode.KeypadEnter) || UnityEngine.Input.GetKeyDown(KeyCode.Escape))
                {
                    CloseRoomModeMismatchPopup();
                    return;
                }
            }

            if (onlineRootPanel == null || !onlineRootPanel.activeInHierarchy) return;

            // Nếu thiết bị rớt mạng đột ngột khi đang ở Sảnh Online hoặc Phòng Chờ -> thoát về Menu và báo ngay
            if (!NetworkManager.HasInternet)
            {
                TriggerConnectionBlocked(wasConnectedDuringSession ? NetworkAlertReason.LostInLobby : NetworkAlertReason.NoInternet);
                return;
            }

            if (connectOverlay == null) return;

            ClientState state = PhotonNetwork.NetworkClientState;
            bool isTransitioningToRoom = state == ClientState.Joining
                || state == ClientState.Authenticating
                || state == ClientState.ConnectingToGameServer
                || state == ClientState.DisconnectingFromMasterServer;

            bool connected = NetworkManager.Instance == null || NetworkManager.Instance.IsConnected || isTransitioningToRoom;
            if (connected)
            {
                if (NetworkManager.Instance != null && NetworkManager.Instance.IsConnected)
                {
                    wasConnectedDuringSession = true;
                }
                if (connectOverlay.activeSelf) { connectOverlay.SetActive(false); UpdateConnectionStatusUI(); }
                connectWaitTime = 0f;
                connectRetryTimer = 0f;
                return;
            }

            if (!connectOverlay.activeSelf)
            {
                connectOverlay.SetActive(true);
                connectOverlay.transform.SetAsLastSibling();
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
            {
                CancelConnectingAndClose();
                return;
            }

            connectWaitTime += Time.unscaledDeltaTime;
            connectRetryTimer += Time.unscaledDeltaTime;

            if (connectWaitTime >= ConnectTimeoutSeconds)
            {
                TriggerConnectionBlocked(wasConnectedDuringSession ? NetworkAlertReason.LostInLobby : NetworkAlertReason.ServerUnreachable);
                return;
            }

            // Tự kết nối lại nếu đã bị ngắt tạm thời trong thời gian chờ
            if (connectRetryTimer > 3f && PhotonNetwork.NetworkClientState == ClientState.Disconnected)
            {
                connectRetryTimer = 0f;
                NetworkManager.Instance.Connect(PlayerProfile.Name);
            }

            int dots = 1 + (int)(Time.unscaledTime * 2.5f) % 3;
            connectOverlayText.text = LocalizationManager.Get("online_connecting").TrimEnd('.', '…', ' ') + new string('.', dots);

            float t = Time.unscaledTime * 9f;
            for (int i = 0; i < connectDots.Length; i++)
            {
                float f = Mathf.Repeat(i - t, connectDots.Length) / connectDots.Length;
                Color c = connectDots[i].color;
                c.a = Mathf.Lerp(0.12f, 1f, 1f - f);
                connectDots[i].color = c;
            }

            if (connectCancelButton != null && !connectCancelButton.activeSelf) connectCancelButton.SetActive(true);
        }

        private void OnConnectClicked()
        {
            string name = PlayerProfile.Name;
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.Connect(name);
            }
        }

        private void OnCreateRoomClicked()
        {
            if (NetworkManager.Instance != null) NetworkManager.Instance.ApplyLocalProfile();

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

            MatchSettings settings = new MatchSettings
            {
                raceTarget = race,
                shotTimer = timer,
                useWpaRules = true,
                firstBreakMethod = GameSession.SavedFirstBreakMethod
            };

            if (connectionStatusText != null)
            {
                connectionStatusText.gameObject.SetActive(true);
                connectionStatusText.text = LocalizationManager.Get("online_creating");
            }
            NetworkManager.Instance.CreateRoom("", settings);
        }

        private void OnJoinRoomClicked()
        {
            string rawCode = (joinRoomCodeInput != null) ? joinRoomCodeInput.text.Trim() : "";
            string code = NetworkManager.NormalizeRoomId(rawCode);
            bool inSkillLobby = GameSession.LobbySkillModeSelected;

            // Kiểm tra nếu người chơi chỉ gõ chữ số (VD: "4829")
            string digits = rawCode.Trim();
            bool allDigits = digits.Length > 0;
            foreach (char ch in digits) { if (!char.IsDigit(ch)) { allDigits = false; break; } }

            // Popup Đấu Tuyệt Kỹ: chỉ nhập số thì tự thêm tiền tố "SKILL-"
            if (inSkillLobby && allDigits)
            {
                code = $"{NetworkConstants.SKILL_ROOM_PREFIX}-{digits}";
            }

            if (string.IsNullOrEmpty(code))
            {
                if (connectionStatusText != null)
                {
                    connectionStatusText.gameObject.SetActive(true);
                    connectionStatusText.text = $"<color=red>{LocalizationManager.Get("online_id_invalid")}</color>";
                }
                return;
            }

            // 1. Chặn ngay lập tức nếu nhập mã phòng của chế độ kia (VD: nhập SKILL-xxxx ở sảnh Thường hoặc POOL-xxxx ở sảnh Tuyệt Kỹ)
            if (!inSkillLobby && code.StartsWith("SKILL-", StringComparison.OrdinalIgnoreCase))
            {
                if (connectionStatusText != null) connectionStatusText.gameObject.SetActive(false);
                ShowRoomModeMismatchPopup(code, roomIsSkill: true);
                return;
            }
            if (inSkillLobby && code.StartsWith("POOL-", StringComparison.OrdinalIgnoreCase))
            {
                if (connectionStatusText != null) connectionStatusText.gameObject.SetActive(false);
                ShowRoomModeMismatchPopup(code, roomIsSkill: false);
                return;
            }

            // 2. Nếu người chơi chỉ nhập 4 chữ số nhưng phòng mang 4 số đó đang mở ở chế độ đối diện -> Chặn ngay & hiện Popup!
            if (allDigits && NetworkManager.Instance != null &&
                NetworkManager.Instance.TryFindOppositeModeRoom(digits, inSkillLobby, out string oppRoomCode))
            {
                if (connectionStatusText != null) connectionStatusText.gameObject.SetActive(false);
                ShowRoomModeMismatchPopup(oppRoomCode, roomIsSkill: !inSkillLobby);
                return;
            }

            if (joinRoomCodeInput != null)
            {
                joinRoomCodeInput.SetTextWithoutNotify(code);
            }

            if (NetworkManager.Instance != null) NetworkManager.Instance.ApplyLocalProfile();

            if (connectionStatusText != null)
            {
                connectionStatusText.gameObject.SetActive(true);
                connectionStatusText.text = LocalizationManager.Format("online_joining", code);
            }
            NetworkManager.Instance.JoinRoom(code);
        }

        // ---- Popup Thông Báo Nhập Nhầm Chế Độ Phòng (POOL- <-> SKILL-) ----

        private GameObject mismatchPopupRoot;
        private Text mismatchTitleText;
        private Text mismatchBodyText;
        private Text mismatchHintText;
        private Button mismatchOkButton;
        private string lastMismatchRoomCode = "";
        private bool lastMismatchIsSkill;

        public void ShowRoomModeMismatchPopup(string roomCode, bool roomIsSkill)
        {
            if (onlineRootPanel == null) return;
            if (connectionStatusText != null) connectionStatusText.gameObject.SetActive(false);

            lastMismatchRoomCode = string.IsNullOrEmpty(roomCode) ? "????" : roomCode.ToUpperInvariant();
            lastMismatchIsSkill = roomIsSkill;

            EnsureMismatchPopupBuilt();
            RefreshMismatchPopupTexts();
            mismatchPopupRoot.SetActive(true);
            mismatchPopupRoot.transform.SetAsLastSibling();
        }

        public void CloseRoomModeMismatchPopup()
        {
            if (mismatchPopupRoot != null) mismatchPopupRoot.SetActive(false);
        }

        private void EnsureMismatchPopupBuilt()
        {
            if (mismatchPopupRoot != null || onlineRootPanel == null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            mismatchPopupRoot = new GameObject("RoomModeMismatchModal", typeof(RectTransform));
            mismatchPopupRoot.layer = onlineRootPanel.layer;
            mismatchPopupRoot.transform.SetParent(onlineRootPanel.transform, false);
            RectTransform rootRt = mismatchPopupRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.anchoredPosition = Vector2.zero;
            rootRt.sizeDelta = new Vector2(660f, 340f);

            // Lớp nền tối chặn click phía dưới
            GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            dim.layer = onlineRootPanel.layer;
            dim.transform.SetParent(mismatchPopupRoot.transform, false);
            dim.GetComponent<RectTransform>().sizeDelta = new Vector2(6000f, 4000f);
            dim.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.06f, 0.84f);
            dim.GetComponent<Button>().transition = Selectable.Transition.None;
            dim.GetComponent<Button>().onClick.AddListener(CloseRoomModeMismatchPopup);

            // Thẻ Hình Bình Hành vát góc
            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            card.layer = onlineRootPanel.layer;
            card.transform.SetParent(mismatchPopupRoot.transform, false);
            RectTransform cr = card.GetComponent<RectTransform>();
            cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = Vector2.zero; cr.offsetMax = Vector2.zero;
            SkewedPanelGraphic cardG = card.GetComponent<SkewedPanelGraphic>();
            cardG.color = new Color(0.07f, 0.09f, 0.16f, 0.99f);
            cardG.SetInsets(0f, 26f, 26f, 0f);
            cardG.SetBottomDarken(0.45f);
            cardG.raycastTarget = true;

            GameObject frame = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            frame.layer = onlineRootPanel.layer;
            frame.transform.SetParent(mismatchPopupRoot.transform, false);
            RectTransform fr = frame.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;
            BorderProgressGraphic frameG = frame.GetComponent<BorderProgressGraphic>();
            frameG.SetInsets(0f, 26f, 26f, 0f);
            frameG.SetBaseColor(new Color(1f, 0.72f, 0.22f, 1f));
            frameG.raycastTarget = false;

            // Huy hiệu chấm than cảnh báo (!)
            GameObject badge = new GameObject("WarnBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            badge.layer = onlineRootPanel.layer;
            badge.transform.SetParent(mismatchPopupRoot.transform, false);
            RectTransform brt = badge.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0f, -54f);
            brt.sizeDelta = new Vector2(58f, 58f);
            Image bImg = badge.GetComponent<Image>();
            bImg.sprite = AvatarLibrary.DotSprite;
            bImg.color = new Color(0.96f, 0.65f, 0.12f, 1f);
            bImg.raycastTarget = false;

            GameObject bangGo = new GameObject("Bang", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            bangGo.layer = onlineRootPanel.layer;
            bangGo.transform.SetParent(badge.transform, false);
            RectTransform bangRt = bangGo.GetComponent<RectTransform>();
            bangRt.anchorMin = Vector2.zero; bangRt.anchorMax = Vector2.one; bangRt.offsetMin = Vector2.zero; bangRt.offsetMax = Vector2.zero;
            Text bangTxt = bangGo.GetComponent<Text>();
            bangTxt.font = font; bangTxt.text = "!"; bangTxt.fontSize = 38; bangTxt.fontStyle = FontStyle.Bold;
            bangTxt.alignment = TextAnchor.MiddleCenter; bangTxt.color = new Color(0.10f, 0.06f, 0.02f, 1f); bangTxt.raycastTarget = false;

            // Tiêu đề
            GameObject tGo = new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            tGo.layer = onlineRootPanel.layer;
            tGo.transform.SetParent(mismatchPopupRoot.transform, false);
            RectTransform trt = tGo.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0f, -108f);
            trt.sizeDelta = new Vector2(590f, 36f);
            mismatchTitleText = tGo.GetComponent<Text>();
            mismatchTitleText.font = font; mismatchTitleText.fontSize = 23; mismatchTitleText.fontStyle = FontStyle.Bold;
            mismatchTitleText.alignment = TextAnchor.MiddleCenter; mismatchTitleText.color = new Color(1f, 0.84f, 0.30f, 1f);
            mismatchTitleText.raycastTarget = false;

            // Nội dung giải thích
            GameObject bGo = new GameObject("Body", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            bGo.layer = onlineRootPanel.layer;
            bGo.transform.SetParent(mismatchPopupRoot.transform, false);
            RectTransform bodyRt = bGo.GetComponent<RectTransform>();
            bodyRt.anchorMin = bodyRt.anchorMax = new Vector2(0.5f, 0.5f);
            bodyRt.pivot = new Vector2(0.5f, 0.5f);
            bodyRt.anchoredPosition = new Vector2(0f, -6f);
            bodyRt.sizeDelta = new Vector2(580f, 68f);
            mismatchBodyText = bGo.GetComponent<Text>();
            mismatchBodyText.font = font; mismatchBodyText.fontSize = 16; mismatchBodyText.fontStyle = FontStyle.Normal;
            mismatchBodyText.alignment = TextAnchor.MiddleCenter; mismatchBodyText.color = new Color(0.92f, 0.96f, 1f, 1f);
            mismatchBodyText.lineSpacing = 1.25f;
            mismatchBodyText.raycastTarget = false;

            // Dòng gợi ý hành động
            GameObject hGo = new GameObject("Hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            hGo.layer = onlineRootPanel.layer;
            hGo.transform.SetParent(mismatchPopupRoot.transform, false);
            RectTransform hrt = hGo.GetComponent<RectTransform>();
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0f);
            hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.anchoredPosition = new Vector2(0f, 96f);
            hrt.sizeDelta = new Vector2(590f, 32f);
            mismatchHintText = hGo.GetComponent<Text>();
            mismatchHintText.font = font; mismatchHintText.fontSize = 15; mismatchHintText.fontStyle = FontStyle.Bold;
            mismatchHintText.alignment = TextAnchor.MiddleCenter; mismatchHintText.color = new Color(0.35f, 0.88f, 1f, 1f);
            mismatchHintText.raycastTarget = false;

            // Nút ĐÃ HIỂU [ENTER / ESC]
            mismatchOkButton = Skills.SkillUiKit.NewButton("BtnMismatchOk", mismatchPopupRoot.transform,
                Skills.SkillLocalization.Get("mismatch_btn_ok"),
                new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(260f, 44f),
                new Color(0.84f, 0.52f, 0.08f, 1f), new Color(1f, 0.88f, 0.42f, 1f),
                CloseRoomModeMismatchPopup, 15, new Color(0.10f, 0.05f, 0.01f, 1f));
        }

        private void RefreshMismatchPopupTexts()
        {
            if (mismatchPopupRoot == null) return;
            if (mismatchTitleText != null) mismatchTitleText.text = Skills.SkillLocalization.Get("mismatch_title");
            if (mismatchBodyText != null)
            {
                mismatchBodyText.text = lastMismatchIsSkill
                    ? Skills.SkillLocalization.Format("mismatch_skill_in_normal", lastMismatchRoomCode)
                    : Skills.SkillLocalization.Format("mismatch_normal_in_skill", lastMismatchRoomCode);
            }
            if (mismatchHintText != null)
            {
                mismatchHintText.text = lastMismatchIsSkill
                    ? Skills.SkillLocalization.Get("mismatch_hint_go_skill")
                    : Skills.SkillLocalization.Get("mismatch_hint_go_normal");
            }
            if (mismatchOkButton != null)
            {
                SetBtnText(mismatchOkButton, Skills.SkillLocalization.Get("mismatch_btn_ok"));
            }
        }

        private void OnCopyRoomIdClicked()
        {
            if (NetworkManager.Instance != null && NetworkManager.Instance.IsInRoom)
            {
                GUIUtility.systemCopyBuffer = NetworkManager.Instance.CurrentRoomName;
                if (roomStatusMessageText != null) roomStatusMessageText.text = $"<color=#2ecc71>{LocalizationManager.Get("online_copied")}</color>";
            }
        }

        private void OnToggleReadyClicked()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.ToggleReady();
            }
        }

        private void OnStartMatchClicked()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.StartMatch();
            }
        }

        private void OnLeaveRoomClicked()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.LeaveRoom();
            }
        }

        private void HandleRoomJoined(string roomName)
        {
            if (connectionStatusText != null) connectionStatusText.gameObject.SetActive(false);
            ShowRoomSubPanel();
        }

        private void HandleRoomJoinFailed(string msg)
        {
            if (connectionStatusText != null)
            {
                connectionStatusText.gameObject.SetActive(true);
                connectionStatusText.text = $"<color=red>{LocalizationManager.Format("online_join_failed", msg)}</color>";
            }
        }

        private void HandleRoomCreateFailed(string msg)
        {
            if (connectionStatusText != null)
            {
                connectionStatusText.gameObject.SetActive(true);
                connectionStatusText.text = $"<color=red>{LocalizationManager.Format("online_create_failed", msg)}</color>";
            }
        }

        private void HandleRoomLeft()
        {
            ShowLobbySubPanel();
        }

        private void HandleDisconnectedFromServer(DisconnectCause cause)
        {
            if (onlineRootPanel == null || !onlineRootPanel.activeInHierarchy || isClosingForAlert)
            {
                UpdateConnectionStatusUI();
                return;
            }

            if (cause == DisconnectCause.None ||
                cause == DisconnectCause.DisconnectByClientLogic ||
                cause == DisconnectCause.ApplicationQuit)
            {
                ShowLobbySubPanel();
                UpdateConnectionStatusUI();
                return;
            }

            if (cause == DisconnectCause.MaxCcuReached)
            {
                TriggerConnectionBlocked(NetworkAlertReason.ServerFull);
                return;
            }

            NetworkAlertReason reason = !NetworkManager.HasInternet
                ? (wasConnectedDuringSession ? NetworkAlertReason.LostInLobby : NetworkAlertReason.NoInternet)
                : (wasConnectedDuringSession ? NetworkAlertReason.LostInLobby : NetworkAlertReason.ServerUnreachable);
            TriggerConnectionBlocked(reason);
        }

        private void HandleRemotePlayerChanged(Player p)
        {
            RefreshRoomUI();
        }

        public void RefreshRoomUI()
        {
            if (NetworkManager.Instance == null || !NetworkManager.Instance.IsInRoom) return;

            string roomId = NetworkManager.Instance.CurrentRoomName;
            if (roomIdDisplayTitle != null)
            {
                roomIdDisplayTitle.text = LocalizationManager.Format("online_room_title", roomId);
            }

            MatchSettings settings = NetworkManager.Instance.ExtractSettingsFromRoomProperties();
            if (roomSettingsInfoText != null)
            {
                string timerStr = settings.shotTimer == ShotTimerOption.Unlimited ? LocalizationManager.Get("opt_timer_unlimited") : $"{(int)settings.shotTimer}s";
                string breakMethodStr = settings.firstBreakMethod == FirstBreakMethod.LagShot
                    ? LocalizationManager.Get("opt_break_lag")
                    : LocalizationManager.Get("opt_break_wheel");
                roomSettingsInfoText.text = $"{LocalizationManager.Format("online_settings_info", (int)settings.raceTarget, timerStr)}  |  {breakMethodStr}";
            }

            if (PhotonNetwork.InRoom &&
                PhotonNetwork.CurrentRoom != null &&
                PhotonNetwork.CurrentRoom.CustomProperties != null &&
                PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(NetworkConstants.PROP_TABLE_THEME, out object rawTheme))
            {
                int val = System.Convert.ToInt32(rawTheme);
                if (val >= 0 && val <= (int)TableTheme.Grey)
                {
                    TableThemeApplier.ApplyThemeToCurrentScene((TableTheme)val);
                }
            }

            // Player 1 (Host)
            string p1Name = NetworkManager.Instance.GetPlayer1Name();
            bool p1Ready = NetworkManager.Instance.IsPlayer1Ready();
            if (player1NameText != null) player1NameText.text = LocalizationManager.Format("online_host_name", p1Name);
            if (player1ReadyBadgeText != null)
            {
                player1ReadyBadgeText.text = p1Ready
                    ? $"<color=#2ecc71>{LocalizationManager.Get("online_ready")}</color>"
                    : $"<color=#e67e22>{LocalizationManager.Get("online_not_ready")}</color>";
            }

            // Player 2 (Khách)
            string p2Name = NetworkManager.Instance.GetPlayer2Name();
            bool p2Ready = NetworkManager.Instance.IsPlayer2Ready();
            if (player2NameText != null) player2NameText.text = LocalizationManager.Format("online_guest_name", p2Name);
            if (player2ReadyBadgeText != null)
            {
                player2ReadyBadgeText.text = p2Ready
                    ? $"<color=#2ecc71>{LocalizationManager.Get("online_ready")}</color>"
                    : $"<color=#95a5a6>{LocalizationManager.Get("online_not_ready")}</color>";
            }

            bool amIHost = NetworkManager.Instance.IsMaster;
            bool hasP2 = PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.PlayerCount >= 2;

            // Thẻ người chơi giao diện mới
            if (roomView == null && roomSubPanel != null) roomView = roomSubPanel.GetComponent<OnlineRoomView>();
            if (roomView != null)
            {
                roomView.Apply(p1Name, p1Ready, NetworkManager.Instance.GetPlayerAvatar(true),
                    hasP2, p2Name, p2Ready, NetworkManager.Instance.GetPlayerAvatar(false), amIHost);
            }

            // Nút sẵn sàng: "SẴN SÀNG" (xanh lá) khi chưa sẵn sàng, "HỦY SẴN SÀNG" (đỏ) khi đã sẵn sàng
            bool amIReady = amIHost ? p1Ready : p2Ready;
            if (toggleReadyButtonText != null)
            {
                toggleReadyButtonText.text = amIReady ? LocalizationManager.Get("online_cancel_ready") : LocalizationManager.Get("online_btn_ready");
            }
            ApplyReadyButtonStyle(amIReady);

            // Start match button interactability (chỉ hiển thị cho Host và khi cả 2 đã ready)
            bool isHost = NetworkManager.Instance.IsMaster;
            bool canStart = NetworkManager.Instance.CanStartMatch();
            if (startMatchButton != null)
            {
                startMatchButton.gameObject.SetActive(isHost);
                startMatchButton.interactable = canStart;
            }

            if (roomStatusMessageText != null)
            {
                if (!isHost)
                {
                    roomStatusMessageText.text = canStart
                        ? $"<color=#2ecc71>{LocalizationManager.Get("online_msg_both_ready_wait")}</color>"
                        : LocalizationManager.Get("online_msg_click_ready");
                }
                else
                {
                    roomStatusMessageText.text = canStart
                        ? $"<color=#2ecc71>{LocalizationManager.Get("online_msg_both_ready_start")}</color>"
                        : LocalizationManager.Get("online_msg_wait_opponent");
                }
            }
        }

        /// <summary>Nút sẵn sàng: xanh lá khi chưa sẵn sàng, đỏ khi đã sẵn sàng (bấm để hủy). Chỉ cập nhật khi trạng thái đổi.</summary>
        private void ApplyReadyButtonStyle(bool amIReady)
        {
            if (toggleReadyButton == null) return;
            int state = amIReady ? 1 : 0;
            if (state == lastReadyButtonState) return;
            lastReadyButtonState = state;

            LobbyModalStyler.TintHudButton(toggleReadyButton, amIReady ? CancelBody : ReadyBody, amIReady ? CancelFrame : ReadyFrame);
            UIHoverEffect fx = toggleReadyButton.GetComponent<UIHoverEffect>();
            if (fx == null) fx = UIHoverEffect.Attach(toggleReadyButton.gameObject, true, null, null, 0f, 1.04f);
            fx.Recolor(amIReady ? CancelBody : ReadyBody, amIReady ? CancelFrame : ReadyFrame,
                amIReady ? CancelHover : ReadyHover, amIReady ? CancelHoverFrame : ReadyHoverFrame);
            if (roomView != null) roomView.SetReadyIcon(amIReady);
        }

        public void RefreshAllLocalizedTexts()
        {
            SetupDropdowns();
            UpdateConnectionStatusUI();
            if (onlineRootPanel != null)
            {
                Transform title = onlineRootPanel.transform.Find("Title");
                if (title != null && title.GetComponent<Text>() != null)
                {
                    title.GetComponent<Text>().text = GameSession.LobbySkillModeSelected
                        ? Skills.SkillLocalization.Get("skill_online_title")
                        : LocalizationManager.Get("online_panel_title");
                }
            }
            RefreshMismatchPopupTexts();
            if (joinRoomCodeInput != null && joinRoomCodeInput.placeholder is Text joinPh)
            {
                joinPh.text = LocalizationManager.Get("online_join_code_hint");
            }
            if (connectCancelButton != null)
            {
                Text clt = connectCancelButton.GetComponentInChildren<Text>(true);
                if (clt != null) clt.text = LocalizationManager.Get("online_btn_back");
            }
            if (createRoomButton != null) SetBtnText(createRoomButton, LocalizationManager.Get("online_btn_create"));
            if (joinRoomButton != null) SetBtnText(joinRoomButton, LocalizationManager.Get("online_btn_join"));
            if (connectButton != null) SetBtnText(connectButton, LocalizationManager.Get("online_btn_connect"));
            if (copyRoomIdButton != null) SetBtnText(copyRoomIdButton, LocalizationManager.Get("online_btn_copy"));
            if (startMatchButton != null) SetBtnText(startMatchButton, LocalizationManager.Get("online_btn_start"));
            if (leaveRoomButton != null) SetBtnText(leaveRoomButton, LocalizationManager.Get("online_btn_leave"));
            if (backToMainMenuButton != null) SetBtnText(backToMainMenuButton, LocalizationManager.Get("online_btn_back"));
            if (toggleReadyButton != null && (NetworkManager.Instance == null || !NetworkManager.Instance.IsInRoom))
            {
                SetBtnText(toggleReadyButton, LocalizationManager.Get("online_btn_ready"));
            }
            if (NetworkManager.Instance != null && NetworkManager.Instance.IsInRoom)
            {
                RefreshRoomUI();
            }
        }

        private static void SetBtnText(Button b, string text)
        {
            if (b == null || string.IsNullOrEmpty(text)) return;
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
            if (t != null) t.text = text;
        }
    }
}
