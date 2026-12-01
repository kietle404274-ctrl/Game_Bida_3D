using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Game.Billiards.Core;
using Game.Billiards.Network;

namespace Game.Billiards.UI
{
    /// <summary>
    /// Huy hiệu chỉ số hệ thống [⚡ FPS] (Offline) / [⚡ FPS | 📶 Ping] (Online) cố định tại Góc Trên Trái (Vị trí A).
    /// - Luôn hiển thị mặc định trong trận, không cần bật/tắt.
    /// - Chỉ dùng để quan sát (raycastTarget = false, blocksRaycasts = false, không click, không phóng to).
    /// - Giữ kích thước gọn <= 156px để không bao giờ chạm vào khung PlayerLeftPanel (x = 184px),
    ///   khi mạng yếu thì hiển thị nhãn cảnh báo phụ ngay bên dưới viên thuốc chính.
    /// </summary>
    public class NetworkStatusIndicatorUI : MonoBehaviour
    {
        private const float OfflinePillWidth = 102f;
        private const float OnlinePillWidth = 160f;
        private const float PillHeight = 32f;

        private RectTransform pillRt;
        private CanvasGroup rootCanvasGroup;
        private SkewedPanelGraphic bodyGraphic;
        private BorderProgressGraphic borderGraphic;

        private FpsBoltGraphic fpsBoltIcon;
        private Text fpsText;
        private RectTransform fpsTextRt;

        private GameObject onlineGroupGo;
        private Image dividerImage;
        private WifiSignalGraphic wifiIcon;
        private Text pingText;

        private GameObject warningSubGo;
        private SkewedPanelGraphic warningSubBody;
        private BorderProgressGraphic warningSubBorder;
        private Text warningSubText;

        private NetworkMatchManager netMatchManager;
        private float nextSearchTime;

        // Bộ đo FPS trung bình trượt 0.5s (0 GC Alloc)
        private int fpsFrameAccum;
        private float fpsTimeAccum;
        private float nextFpsRefreshTime;
        private int currentFps = 60;
        private int lastDisplayedFps = -1;

        private int lastDisplayedPing = -1;
        private bool lastOnlineState = false;
        private bool lastDelayingState = false;
        private bool lastConnectionLostState = false;
        private bool initializedOnce = false;
        private float nextPingTextRefreshTime = 0f;

        private static readonly Color BodyNormal = new Color(0.05f, 0.11f, 0.20f, 0.90f);
        private static readonly Color BodyWarning = new Color(0.34f, 0.07f, 0.09f, 0.96f);
        private static readonly Color BorderNormal = new Color(0.25f, 0.70f, 0.95f, 0.52f);

        private static readonly Color ColorGood = new Color(0.18f, 0.88f, 0.48f, 1f);   // Tốt: FPS >= 45 / Ping <= 120ms
        private static readonly Color ColorFair = new Color(0.98f, 0.68f, 0.18f, 1f);   // Khá: FPS 28-44 / Ping 121-220ms
        private static readonly Color ColorWeak = new Color(1.00f, 0.30f, 0.30f, 1f);   // Kém: FPS < 28 / Ping > 220ms

        public static NetworkStatusIndicatorUI Ensure(GameplayHUD hud)
        {
            Canvas canvas = FindGameplayCanvas(hud);
            if (canvas == null) return null;

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer < 0) uiLayer = canvas.gameObject.layer;

            var existing = canvas.GetComponentInChildren<NetworkStatusIndicatorUI>(true);
            if (existing == null) existing = FindObjectOfType<NetworkStatusIndicatorUI>(true);

            if (existing != null)
            {
                if (existing.transform.parent != canvas.transform)
                {
                    existing.transform.SetParent(canvas.transform, false);
                }
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                SetLayerRecursive(existing.gameObject, uiLayer);
                PlaceBeforeModals(existing.transform, canvas.transform);
                existing.EnsureBuilt();
                return existing;
            }

            var go = new GameObject("NetworkStatusIndicator", typeof(RectTransform), typeof(CanvasGroup));
            go.layer = uiLayer;
            go.transform.SetParent(canvas.transform, false);
            PlaceBeforeModals(go.transform, canvas.transform);

            var indicator = go.AddComponent<NetworkStatusIndicatorUI>();
            indicator.EnsureBuilt();
            SetLayerRecursive(go, uiLayer);
            return indicator;
        }

        private static void PlaceBeforeModals(Transform indicatorTrans, Transform canvasTrans)
        {
            if (indicatorTrans == null || canvasTrans == null) return;
            Transform modals = canvasTrans.Find("ModalsContainer");
            if (modals != null)
            {
                int modalIdx = modals.GetSiblingIndex();
                indicatorTrans.SetSiblingIndex(Mathf.Max(0, modalIdx));
            }
            else
            {
                indicatorTrans.SetAsLastSibling();
            }
        }

        private static void SetLayerRecursive(GameObject obj, int layer)
        {
            if (obj == null || layer < 0) return;
            obj.layer = layer;
            Transform tr = obj.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                SetLayerRecursive(tr.GetChild(i).gameObject, layer);
            }
        }

        private static Canvas FindGameplayCanvas(GameplayHUD hud)
        {
            if (hud != null)
            {
                if (hud.PlayerLeftPanel != null)
                {
                    var c = hud.PlayerLeftPanel.GetComponentInParent<Canvas>();
                    if (c != null && c.renderMode != RenderMode.WorldSpace) return c.rootCanvas != null ? c.rootCanvas : c;
                }
                if (hud.PowerBar != null)
                {
                    var c = hud.PowerBar.GetComponentInParent<Canvas>();
                    if (c != null && c.renderMode != RenderMode.WorldSpace) return c.rootCanvas != null ? c.rootCanvas : c;
                }
                var parentCanvas = hud.GetComponentInParent<Canvas>();
                if (parentCanvas != null && parentCanvas.renderMode != RenderMode.WorldSpace) return parentCanvas.rootCanvas != null ? parentCanvas.rootCanvas : parentCanvas;
            }

            var canvases = FindObjectsOfType<Canvas>(true);
            foreach (var c in canvases)
            {
                if (c != null && c.name == "GameplayCanvas" && c.renderMode != RenderMode.WorldSpace)
                {
                    return c;
                }
            }

            foreach (var c in canvases)
            {
                if (c != null && c.renderMode != RenderMode.WorldSpace)
                {
                    return c;
                }
            }

            return null;
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged()
        {
            lastDisplayedPing = -1;
            if (pillRt != null) RefreshState(true);
        }

        public void EnsureBuilt()
        {
            if (pillRt != null)
            {
                ApplyTopLeftAnchor();
                DisableAllRaycasts();
                return;
            }

            Build();
        }

        private void ApplyTopLeftAnchor()
        {
            var rootRt = (RectTransform)transform;
            // Vị trí [A]: Góc Trên Trái, đối xứng gương với cụm nút Hướng dẫn / Luật / Menu góc trên phải
            rootRt.anchorMin = new Vector2(0f, 1f);
            rootRt.anchorMax = new Vector2(0f, 1f);
            rootRt.pivot = new Vector2(0f, 1f);
            rootRt.anchoredPosition = new Vector2(14f, -14f);
            rootRt.sizeDelta = new Vector2(OnlinePillWidth, 64f);

            rootCanvasGroup = GetComponent<CanvasGroup>();
            if (rootCanvasGroup == null) rootCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            rootCanvasGroup.alpha = 1f;
            rootCanvasGroup.blocksRaycasts = false;
            rootCanvasGroup.interactable = false;
        }

        private void DisableAllRaycasts()
        {
            foreach (var g in GetComponentsInChildren<Graphic>(true))
            {
                if (g != null) g.raycastTarget = false;
            }
            foreach (var cg in GetComponentsInChildren<CanvasGroup>(true))
            {
                if (cg != null)
                {
                    cg.blocksRaycasts = false;
                    cg.interactable = false;
                }
            }
        }

        private void Build()
        {
            // Dọn các con cũ nếu nâng cấp từ prefab/scene cũ
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            ApplyTopLeftAnchor();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. Viên thuốc chính [⚡ 60 FPS] hoặc [⚡ 60 FPS | 📶 36 ms]
            var pillGo = new GameObject("Pill", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            pillGo.layer = gameObject.layer;
            pillGo.transform.SetParent(transform, false);
            pillRt = (RectTransform)pillGo.transform;
            pillRt.anchorMin = new Vector2(0f, 1f);
            pillRt.anchorMax = new Vector2(0f, 1f);
            pillRt.pivot = new Vector2(0f, 1f);
            pillRt.anchoredPosition = Vector2.zero;
            pillRt.sizeDelta = new Vector2(OfflinePillWidth, PillHeight);

            bodyGraphic = pillGo.GetComponent<SkewedPanelGraphic>();
            bodyGraphic.SetInsets(0f, 6f, 6f, 0f);
            bodyGraphic.SetBottomDarken(0.35f);
            bodyGraphic.color = BodyNormal;
            bodyGraphic.raycastTarget = false;

            var borderGo = new GameObject("Border", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            borderGo.layer = gameObject.layer;
            borderGo.transform.SetParent(pillRt, false);
            var borderRt = (RectTransform)borderGo.transform;
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = Vector2.zero;
            borderRt.offsetMax = Vector2.zero;

            borderGraphic = borderGo.GetComponent<BorderProgressGraphic>();
            borderGraphic.SetInsets(0f, 6f, 6f, 0f);
            borderGraphic.SetBaseColor(BorderNormal);
            borderGraphic.ClearProgress();
            borderGraphic.raycastTarget = false;

            // 1A. Cụm FPS bên trái: [⚡] + [60 FPS]
            var boltGo = new GameObject("FpsBoltIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(FpsBoltGraphic));
            boltGo.layer = gameObject.layer;
            boltGo.transform.SetParent(pillRt, false);
            var boltRt = (RectTransform)boltGo.transform;
            boltRt.anchorMin = new Vector2(0f, 0.5f);
            boltRt.anchorMax = new Vector2(0f, 0.5f);
            boltRt.pivot = new Vector2(0.5f, 0.5f);
            boltRt.anchoredPosition = new Vector2(15f, 0f);
            boltRt.sizeDelta = new Vector2(12f, 14f);

            fpsBoltIcon = boltGo.GetComponent<FpsBoltGraphic>();
            fpsBoltIcon.raycastTarget = false;

            var fpsTextGo = new GameObject("FpsText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            fpsTextGo.layer = gameObject.layer;
            fpsTextGo.transform.SetParent(pillRt, false);
            fpsTextRt = (RectTransform)fpsTextGo.transform;
            fpsTextRt.anchorMin = new Vector2(0f, 0f);
            fpsTextRt.anchorMax = new Vector2(0f, 1f);
            fpsTextRt.pivot = new Vector2(0f, 0.5f);
            fpsTextRt.anchoredPosition = new Vector2(22f, 0f);
            fpsTextRt.sizeDelta = new Vector2(68f, 0f);

            fpsText = fpsTextGo.GetComponent<Text>();
            fpsText.font = font;
            fpsText.fontSize = 12;
            fpsText.fontStyle = FontStyle.Bold;
            fpsText.alignment = TextAnchor.MiddleCenter;
            fpsText.color = ColorGood;
            fpsText.horizontalOverflow = HorizontalWrapMode.Overflow;
            fpsText.verticalOverflow = VerticalWrapMode.Overflow;
            fpsText.raycastTarget = false;

            // 1B. Cụm Ping bên phải (chỉ bật khi Online): [|] + [📶] + [36 ms]
            onlineGroupGo = new GameObject("OnlinePingGroup", typeof(RectTransform));
            onlineGroupGo.layer = gameObject.layer;
            onlineGroupGo.transform.SetParent(pillRt, false);
            var onlineRt = (RectTransform)onlineGroupGo.transform;
            onlineRt.anchorMin = Vector2.zero;
            onlineRt.anchorMax = Vector2.one;
            onlineRt.offsetMin = Vector2.zero;
            onlineRt.offsetMax = Vector2.zero;

            var divGo = new GameObject("Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            divGo.layer = gameObject.layer;
            divGo.transform.SetParent(onlineRt, false);
            var divRt = (RectTransform)divGo.transform;
            divRt.anchorMin = new Vector2(0f, 0.5f);
            divRt.anchorMax = new Vector2(0f, 0.5f);
            divRt.pivot = new Vector2(0.5f, 0.5f);
            divRt.anchoredPosition = new Vector2(82f, 0f);
            divRt.sizeDelta = new Vector2(1.2f, 14f);
            dividerImage = divGo.GetComponent<Image>();
            dividerImage.color = new Color(1f, 1f, 1f, 0.22f);
            dividerImage.raycastTarget = false;

            var wifiGo = new GameObject("WifiIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(WifiSignalGraphic));
            wifiGo.layer = gameObject.layer;
            wifiGo.transform.SetParent(onlineRt, false);
            var wifiRt = (RectTransform)wifiGo.transform;
            wifiRt.anchorMin = new Vector2(0f, 0.5f);
            wifiRt.anchorMax = new Vector2(0f, 0.5f);
            wifiRt.pivot = new Vector2(0.5f, 0.5f);
            wifiRt.anchoredPosition = new Vector2(96f, 0f);
            wifiRt.sizeDelta = new Vector2(18f, 14f);

            wifiIcon = wifiGo.GetComponent<WifiSignalGraphic>();
            wifiIcon.raycastTarget = false;

            var pingTextGo = new GameObject("PingText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            pingTextGo.layer = gameObject.layer;
            pingTextGo.transform.SetParent(onlineRt, false);
            var pingTextRt = (RectTransform)pingTextGo.transform;
            pingTextRt.anchorMin = new Vector2(0f, 0f);
            pingTextRt.anchorMax = new Vector2(1f, 1f);
            pingTextRt.offsetMin = new Vector2(106f, 0f);
            pingTextRt.offsetMax = new Vector2(-6f, 0f);

            pingText = pingTextGo.GetComponent<Text>();
            pingText.font = font;
            pingText.fontSize = 12;
            pingText.fontStyle = FontStyle.Bold;
            pingText.alignment = TextAnchor.MiddleCenter;
            pingText.color = ColorGood;
            pingText.horizontalOverflow = HorizontalWrapMode.Overflow;
            pingText.verticalOverflow = VerticalWrapMode.Overflow;
            pingText.raycastTarget = false;

            // 2. Viên thuốc phụ báo mạng yếu xổ gọn ngay bên dưới (y = -32) — không phình ngang đè vào PlayerLeftPanel
            warningSubGo = new GameObject("WarningSubPill", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            warningSubGo.layer = gameObject.layer;
            warningSubGo.transform.SetParent(transform, false);
            var warnRt = (RectTransform)warningSubGo.transform;
            warnRt.anchorMin = new Vector2(0f, 1f);
            warnRt.anchorMax = new Vector2(0f, 1f);
            warnRt.pivot = new Vector2(0f, 1f);
            warnRt.anchoredPosition = new Vector2(0f, -36f);
            warnRt.sizeDelta = new Vector2(OnlinePillWidth, 22f);

            warningSubBody = warningSubGo.GetComponent<SkewedPanelGraphic>();
            warningSubBody.SetInsets(0f, 5f, 5f, 0f);
            warningSubBody.SetBottomDarken(0.30f);
            warningSubBody.color = BodyWarning;
            warningSubBody.raycastTarget = false;

            var warnBorderGo = new GameObject("Border", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            warnBorderGo.layer = gameObject.layer;
            warnBorderGo.transform.SetParent(warnRt, false);
            var wbRt = (RectTransform)warnBorderGo.transform;
            wbRt.anchorMin = Vector2.zero;
            wbRt.anchorMax = Vector2.one;
            wbRt.offsetMin = Vector2.zero;
            wbRt.offsetMax = Vector2.zero;

            warningSubBorder = warnBorderGo.GetComponent<BorderProgressGraphic>();
            warningSubBorder.SetInsets(0f, 5f, 5f, 0f);
            warningSubBorder.SetBaseColor(ColorWeak);
            warningSubBorder.ClearProgress();
            warningSubBorder.raycastTarget = false;

            var warnTxtGo = new GameObject("WarningText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            warnTxtGo.layer = gameObject.layer;
            warnTxtGo.transform.SetParent(warnRt, false);
            var wtRt = (RectTransform)warnTxtGo.transform;
            wtRt.anchorMin = Vector2.zero;
            wtRt.anchorMax = Vector2.one;
            wtRt.offsetMin = new Vector2(6f, 1f);
            wtRt.offsetMax = new Vector2(-6f, -1f);

            warningSubText = warnTxtGo.GetComponent<Text>();
            warningSubText.font = font;
            warningSubText.fontSize = 10;
            warningSubText.resizeTextForBestFit = true;
            warningSubText.resizeTextMinSize = 8;
            warningSubText.resizeTextMaxSize = 10;
            warningSubText.fontStyle = FontStyle.Bold;
            warningSubText.alignment = TextAnchor.MiddleCenter;
            warningSubText.color = Color.white;
            warningSubText.raycastTarget = false;

            warningSubGo.SetActive(false);

            DisableAllRaycasts();
            SampleFps(true);
            RefreshState(true);
        }

        private void Update()
        {
            if (pillRt == null) return;
            SampleFps(false);
            RefreshState(false);
        }

        private void SampleFps(bool immediate)
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f && dt < 1f)
            {
                fpsFrameAccum++;
                fpsTimeAccum += dt;
            }

            if (immediate)
            {
                int target = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60;
                currentFps = dt > 0.0005f ? Mathf.Clamp(Mathf.RoundToInt(1f / dt), 1, 240) : target;
                nextFpsRefreshTime = Time.unscaledTime + 0.5f;
            }
            else if (Time.unscaledTime >= nextFpsRefreshTime && fpsTimeAccum > 0.05f)
            {
                currentFps = Mathf.Clamp(Mathf.RoundToInt(fpsFrameAccum / fpsTimeAccum), 1, 999);
                fpsFrameAccum = 0;
                fpsTimeAccum = 0f;
                nextFpsRefreshTime = Time.unscaledTime + 0.5f;
            }

            if (currentFps != lastDisplayedFps || immediate)
            {
                lastDisplayedFps = currentFps;
                Color fpsCol = currentFps >= 45 ? ColorGood : (currentFps >= 28 ? ColorFair : ColorWeak);
                if (fpsText != null)
                {
                    fpsText.text = $"{currentFps} FPS";
                    fpsText.color = fpsCol;
                }
                if (fpsBoltIcon != null)
                {
                    fpsBoltIcon.SetAccent(fpsCol);
                }
            }
        }

        private void RefreshState(bool forceUpdate)
        {
            var session = GameSession.Instance;
            bool isOnline = (session != null && session.CurrentGameMode == GameMode.OnlinePvP) || PhotonNetwork.InRoom;

            if (!pillRt.gameObject.activeSelf) pillRt.gameObject.SetActive(true);

            bool modeChanged = !initializedOnce || forceUpdate || (isOnline != lastOnlineState);
            initializedOnce = true;
            lastOnlineState = isOnline;

            if (modeChanged)
            {
                if (onlineGroupGo != null && onlineGroupGo.activeSelf != isOnline)
                {
                    onlineGroupGo.SetActive(isOnline);
                }

                pillRt.sizeDelta = new Vector2(isOnline ? OnlinePillWidth : OfflinePillWidth, PillHeight);
                if (fpsTextRt != null)
                {
                    fpsTextRt.sizeDelta = new Vector2(isOnline ? 56f : 68f, 0f);
                }
            }

            if (!isOnline)
            {
                if (warningSubGo != null && warningSubGo.activeSelf) warningSubGo.SetActive(false);
                if (modeChanged || lastDelayingState)
                {
                    bodyGraphic.color = BodyNormal;
                    borderGraphic.SetBaseColor(BorderNormal);
                }
                lastDelayingState = false;
                lastConnectionLostState = false;
                return;
            }

            if (netMatchManager == null && Time.unscaledTime >= nextSearchTime)
            {
                nextSearchTime = Time.unscaledTime + 0.5f;
                netMatchManager = FindObjectOfType<NetworkMatchManager>();
            }

            int ping = netMatchManager != null
                ? netMatchManager.CurrentPingMs
                : (PhotonNetwork.IsConnected ? PhotonNetwork.GetPing() : 999);

            bool connectionLost = netMatchManager != null
                ? netMatchManager.IsConnectionLostPending
                : (!PhotonNetwork.IsConnected || Application.internetReachability == NetworkReachability.NotReachable);

            bool isDelaying = netMatchManager != null
                ? netMatchManager.IsExperiencingNetworkDelay
                : (connectionLost || ping > 220);

            int bars;
            Color accent;
            if (connectionLost)
            {
                bars = 0;
                accent = ColorWeak;
            }
            else if (ping > 220 || isDelaying)
            {
                bars = 1;
                accent = ColorWeak;
            }
            else if (ping > 120)
            {
                bars = 2;
                accent = ColorFair;
            }
            else
            {
                bars = 3;
                accent = ColorGood;
            }

            if (wifiIcon != null) wifiIcon.SetSignal(bars, isDelaying, accent);

            int clampedPing = Mathf.Clamp(ping, 1, 999);
            bool stateChanged = modeChanged || (lastDelayingState != isDelaying) || (lastConnectionLostState != connectionLost);
            bool shouldUpdatePingText = stateChanged || (clampedPing != lastDisplayedPing && Time.unscaledTime >= nextPingTextRefreshTime);

            if (shouldUpdatePingText && pingText != null)
            {
                lastDisplayedPing = clampedPing;
                nextPingTextRefreshTime = Time.unscaledTime + 0.5f;
                pingText.text = connectionLost ? "---" : $"{clampedPing} ms";
            }

            if (pingText != null && pingText.color != accent)
            {
                pingText.color = accent;
            }

            if (warningSubGo != null && warningSubGo.activeSelf != isDelaying)
            {
                warningSubGo.SetActive(isDelaying);
            }

            if (isDelaying)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
                Color warnBodyPulse = Color.Lerp(BodyWarning, new Color(0.48f, 0.09f, 0.12f, 0.98f), pulse);
                Color warnBorderPulse = Color.Lerp(new Color(1f, 0.30f, 0.30f, 0.65f), new Color(1f, 0.45f, 0.45f, 1f), pulse);

                bodyGraphic.color = warnBodyPulse;
                borderGraphic.SetBaseColor(warnBorderPulse);

                if (warningSubBody != null) warningSubBody.color = warnBodyPulse;
                if (warningSubBorder != null) warningSubBorder.SetBaseColor(warnBorderPulse);

                if (stateChanged && warningSubText != null)
                {
                    warningSubText.text = connectionLost
                        ? LocalizationManager.Get("net_connection_unstable")
                        : LocalizationManager.Get("net_weak_syncing");
                }
                if (warningSubText != null)
                {
                    warningSubText.color = Color.Lerp(new Color(1f, 0.84f, 0.84f, 1f), Color.white, pulse);
                }
            }
            else
            {
                if (stateChanged)
                {
                    bodyGraphic.color = BodyNormal;
                }
                borderGraphic.SetBaseColor(new Color(accent.r, accent.g, accent.b, 0.52f));
            }

            lastDelayingState = isDelaying;
            lastConnectionLostState = connectionLost;
        }
    }

    /// <summary>
    /// Vẽ biểu tượng tia sét vector sắc nét cho chỉ số FPS (0 texture ngoài, raycastTarget = false).
    /// </summary>
    public class FpsBoltGraphic : MaskableGraphic
    {
        private Color boltColor = new Color(0.18f, 0.88f, 0.48f, 1f);

        public void SetAccent(Color c)
        {
            if (boltColor == c) return;
            boltColor = c;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float cx = r.center.x;
            float cy = r.center.y;
            float hw = r.width * 0.46f;
            float hh = r.height * 0.48f;

            // Tia sét 2 tam giác đan chéo sắc nét
            UIVertex v = UIVertex.simpleVert;
            v.color = boltColor;

            // Tam giác trên: đỉnh trên-phải -> giữa-trái -> giữa-tâm
            int baseIdx = vh.currentVertCount;
            v.position = new Vector2(cx + hw * 0.35f, cy + hh); vh.AddVert(v);
            v.position = new Vector2(cx - hw, cy - hh * 0.08f); vh.AddVert(v);
            v.position = new Vector2(cx + hw * 0.12f, cy - hh * 0.08f); vh.AddVert(v);
            vh.AddTriangle(baseIdx, baseIdx + 1, baseIdx + 2);

            // Tam giác dưới: đỉnh dưới-trái -> giữa-phải -> giữa-tâm
            baseIdx = vh.currentVertCount;
            v.position = new Vector2(cx - hw * 0.35f, cy - hh); vh.AddVert(v);
            v.position = new Vector2(cx + hw, cy + hh * 0.08f); vh.AddVert(v);
            v.position = new Vector2(cx - hw * 0.12f, cy + hh * 0.08f); vh.AddVert(v);
            vh.AddTriangle(baseIdx, baseIdx + 1, baseIdx + 2);
        }
    }

    /// <summary>
    /// Vẽ biểu tượng sóng Wi-Fi vector (chấm tròn gốc + 3 cung tròn đồng tâm + dấu chấm than '!' khi sóng yếu/mất mạng).
    /// </summary>
    public class WifiSignalGraphic : MaskableGraphic
    {
        private int activeBars = 3;
        private bool showWarningExclamation = false;
        private Color activeColor = new Color(0.18f, 0.88f, 0.48f, 1f);
        private static readonly Color DimBarColor = new Color(1f, 1f, 1f, 0.18f);

        public void SetSignal(int bars, bool warning, Color sigColor)
        {
            bars = Mathf.Clamp(bars, 0, 3);
            if (activeBars == bars && showWarningExclamation == warning && activeColor == sigColor) return;
            activeBars = bars;
            showWarningExclamation = warning;
            activeColor = sigColor;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect r = rectTransform.rect;
            float cx = r.center.x - (showWarningExclamation ? 2.2f : 0f);
            float baseY = r.yMin + 2.2f;

            // 1. Chấm tròn gốc của cột sóng Wi-Fi
            Color dotCol = activeBars >= 1 ? activeColor : DimBarColor;
            AddDisc(vh, new Vector2(cx, baseY), 1.6f, dotCol, 10);

            // 2. Ba cung sóng Wi-Fi (từ thấp lên cao)
            float[] radii = { 4.5f, 7.6f, 10.7f };
            float thickness = 1.55f;
            float halfAngleRad = 44f * Mathf.Deg2Rad;

            for (int i = 0; i < 3; i++)
            {
                Color arcCol = (i < activeBars) ? activeColor : DimBarColor;
                AddArc(vh, new Vector2(cx, baseY), radii[i], thickness,
                    Mathf.PI * 0.5f - halfAngleRad,
                    Mathf.PI * 0.5f + halfAngleRad,
                    arcCol, 12);
            }

            // 3. Dấu chấm than cảnh báo (!) bên phải khi mạng yếu / nghẽn gói
            if (showWarningExclamation)
            {
                float exX = r.xMax - 2.0f;
                Color warnCol = new Color(1f, 0.32f, 0.32f, 1f);
                AddQuad(vh,
                    new Vector2(exX - 1.0f, baseY + 3.2f),
                    new Vector2(exX + 1.0f, baseY + 3.2f),
                    new Vector2(exX + 1.0f, baseY + 10.0f),
                    new Vector2(exX - 1.0f, baseY + 10.0f),
                    warnCol);
                AddDisc(vh, new Vector2(exX, baseY + 0.9f), 1.15f, warnCol, 8);
            }
        }

        private static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color col, int segments)
        {
            int centerIdx = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = col;
            v.position = center;
            vh.AddVert(v);

            for (int i = 0; i <= segments; i++)
            {
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                v.position = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius;
                vh.AddVert(v);
            }

            for (int i = 1; i <= segments; i++)
            {
                vh.AddTriangle(centerIdx, centerIdx + i, centerIdx + i + 1);
            }
        }

        private static void AddArc(VertexHelper vh, Vector2 center, float radius, float thickness, float startAngle, float endAngle, Color col, int segments)
        {
            float rIn = radius - thickness * 0.5f;
            float rOut = radius + thickness * 0.5f;
            int baseIdx = vh.currentVertCount;

            UIVertex v = UIVertex.simpleVert;
            v.color = col;

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float ang = Mathf.Lerp(startAngle, endAngle, t);
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));

                v.position = center + dir * rIn;
                vh.AddVert(v);

                v.position = center + dir * rOut;
                vh.AddVert(v);
            }

            for (int i = 0; i < segments; i++)
            {
                int k = baseIdx + i * 2;
                vh.AddTriangle(k, k + 1, k + 3);
                vh.AddTriangle(k, k + 3, k + 2);
            }
        }

        private static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int idx = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = col;
            v.position = a; vh.AddVert(v);
            v.position = b; vh.AddVert(v);
            v.position = c; vh.AddVert(v);
            v.position = d; vh.AddVert(v);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }
}
