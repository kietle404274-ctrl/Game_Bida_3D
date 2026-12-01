using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Core;

namespace Game.Billiards.UI
{
    /// <summary>
    /// Nút "TÁC GIẢ & ỦNG HỘ" (About &amp; Support) hình bình hành ở góc Dưới-Phải Sảnh chính (LobbyCanvas)
    /// cùng Popup Hình Bình Hành hiển thị thông tin tác giả Lê Vũ Kiệt, mã VietQR Vietcombank thật (1032886439)
    /// và thẻ Email PayPal quốc tế (kietle404274@gmail.com) kèm nút Sao chép 1 click + Mở trang PayPal.
    /// - Hỗ trợ đầy đủ 7 ngôn ngữ qua LocalizationManager.
    /// - Chỉ tồn tại ở Sảnh chính, tự hủy khi chuyển sang trận đấu (Gameplay), không ảnh hưởng chức năng khác.
    /// </summary>
    public sealed class SupportDonateUI : MonoBehaviour
    {
        private const string VcbAccountNumber = "1032886439";
        private const string VcbAccountHolder = "LE VU KIET";
        private const string PayPalEmail = "kietle404274@gmail.com";
        private const string PayPalSendUrl = "https://www.paypal.com/myaccount/transfer/homepage";

        private static Sprite cachedVcbQrSprite;

        private Text lobbyButtonText;
        private GameObject modalRootGo;

        private Text modalTitleText;
        private Text authorLineText;
        private Text thanksDescText;
        private Text vcbTitleText;
        private Text vcbBranchText;
        private Text copyVcbBtnText;
        private Text paypalTitleText;
        private Text paypalHintText;
        private Text copyPaypalBtnText;
        private Text openPaypalBtnText;
        private Text closeBtnText;

        private float vcbCopiedUntil = -10f;
        private float paypalCopiedUntil = -10f;
        private bool vcbShowingCopied;
        private bool paypalShowingCopied;

        public static SupportDonateUI AttachToCanvas(Transform canvasRoot)
        {
            if (canvasRoot == null) return null;

            SupportDonateUI existing = canvasRoot.GetComponentInChildren<SupportDonateUI>(true);
            if (existing != null)
            {
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                existing.RefreshLocalization();
                return existing;
            }

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer < 0) uiLayer = canvasRoot.gameObject.layer;

            GameObject go = new GameObject("SupportDonateButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic), typeof(Button));
            go.layer = uiLayer;
            go.transform.SetParent(canvasRoot, false);

            // Đặt trước ModalsRoot để mọi popup cài đặt/chọn chế độ khác luôn phủ lên trên nút này
            Transform modalsRoot = canvasRoot.Find("ModalsRoot") ?? canvasRoot.Find("ModalsContainer");
            if (modalsRoot != null)
            {
                go.transform.SetSiblingIndex(Mathf.Max(0, modalsRoot.GetSiblingIndex()));
            }
            else
            {
                go.transform.SetAsLastSibling();
            }

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-24f, 22f);
            rt.sizeDelta = new Vector2(236f, 44f);

            SupportDonateUI ui = go.AddComponent<SupportDonateUI>();
            ui.BuildLobbyButton(go, uiLayer);
            ui.RefreshLocalization();
            return ui;
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged -= RefreshLocalization;
            LocalizationManager.OnLanguageChanged += RefreshLocalization;
            RefreshLocalization();
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= RefreshLocalization;
        }

        private void OnDestroy()
        {
            if (modalRootGo != null)
            {
                Destroy(modalRootGo);
                modalRootGo = null;
            }
        }

        private void Update()
        {
            if (modalRootGo != null && modalRootGo.activeSelf)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
                {
                    CloseModal();
                    return;
                }

                if (vcbShowingCopied && Time.unscaledTime >= vcbCopiedUntil)
                {
                    vcbShowingCopied = false;
                    if (copyVcbBtnText != null)
                        copyVcbBtnText.text = LocalizationManager.Get("donate_copy_stk", "COPY ACCOUNT NUMBER");
                }

                if (paypalShowingCopied && Time.unscaledTime >= paypalCopiedUntil)
                {
                    paypalShowingCopied = false;
                    if (copyPaypalBtnText != null)
                        copyPaypalBtnText.text = LocalizationManager.Get("donate_copy_email", "COPY PAYPAL EMAIL");
                }
            }
        }

        private void BuildLobbyButton(GameObject btnGo, int uiLayer)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            SkewedPanelGraphic body = btnGo.GetComponent<SkewedPanelGraphic>();
            body.color = new Color(0.72f, 0.44f, 0.06f, 0.94f);
            body.SetInsets(0f, 13f, 13f, 0f);
            body.SetBottomDarken(0.30f);

            GameObject borderGo = new GameObject("Border", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            borderGo.layer = uiLayer;
            borderGo.transform.SetParent(btnGo.transform, false);
            Stretch(borderGo.GetComponent<RectTransform>());
            BorderProgressGraphic border = borderGo.GetComponent<BorderProgressGraphic>();
            border.SetInsets(0f, 13f, 13f, 0f);
            border.SetBaseColor(new Color(1f, 0.85f, 0.34f, 0.96f));
            border.ClearProgress();
            border.raycastTarget = false;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = body;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.08f, 0.98f, 1f);
            cb.pressedColor = new Color(0.86f, 0.82f, 0.76f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(OpenModal);

            lobbyButtonText = CreateLabel(btnGo.transform, "Label", "", font, 14, FontStyle.Bold,
                new Color(1f, 0.98f, 0.90f, 1f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(204f, 36f),
                new Vector2(0.5f, 0.5f));
            lobbyButtonText.resizeTextForBestFit = true;
            lobbyButtonText.resizeTextMinSize = 11;
            lobbyButtonText.resizeTextMaxSize = 14;
        }

        private void OpenModal()
        {
            if (modalRootGo == null)
            {
                BuildModal();
            }

            vcbShowingCopied = false;
            paypalShowingCopied = false;
            RefreshLocalization();
            modalRootGo.SetActive(true);
        }

        private void CloseModal()
        {
            if (modalRootGo != null)
            {
                modalRootGo.SetActive(false);
            }
        }

        private void CopyVcbAccount()
        {
            GUIUtility.systemCopyBuffer = VcbAccountNumber;
            vcbShowingCopied = true;
            vcbCopiedUntil = Time.unscaledTime + 2.0f;
            if (copyVcbBtnText != null)
            {
                copyVcbBtnText.text = LocalizationManager.Get("donate_copied", "✓ COPIED!");
            }
        }

        private void CopyPayPalEmail()
        {
            GUIUtility.systemCopyBuffer = PayPalEmail;
            paypalShowingCopied = true;
            paypalCopiedUntil = Time.unscaledTime + 2.0f;
            if (copyPaypalBtnText != null)
            {
                copyPaypalBtnText.text = LocalizationManager.Get("donate_copied", "✓ COPIED!");
            }
        }

        private void OpenPayPalWeb()
        {
            GUIUtility.systemCopyBuffer = PayPalEmail;
            Application.OpenURL(PayPalSendUrl);
        }

        private void BuildModal()
        {
            int uiLayer = gameObject.layer;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Dùng Canvas Overlay riêng sortingOrder = 250 (nằm trên LobbyCanvas, tự hủy cùng Lobby khi vào Gameplay)
            modalRootGo = new GameObject("SupportDonateModalCanvas");
            modalRootGo.layer = uiLayer;

            Canvas canvas = modalRootGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 250;

            CanvasScaler scaler = modalRootGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            modalRootGo.AddComponent<GraphicRaycaster>();

            // 1. Nền tối mờ phủ màn hình (click ngoài để đóng)
            GameObject dimGo = new GameObject("DimBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            dimGo.transform.SetParent(modalRootGo.transform, false);
            Stretch(dimGo.GetComponent<RectTransform>());
            dimGo.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.09f, 0.80f);
            dimGo.GetComponent<Button>().onClick.AddListener(CloseModal);

            // 2. Khung Popup Hình Bình Hành (860 x 548, nghiêng chuẩn 30px)
            const float modalW = 860f;
            const float modalH = 548f;
            const float skew = 30f;

            GameObject popupGo = new GameObject("DonateParallelogramModal", typeof(RectTransform));
            popupGo.transform.SetParent(modalRootGo.transform, false);
            RectTransform popRt = popupGo.GetComponent<RectTransform>();
            popRt.anchorMin = popRt.anchorMax = new Vector2(0.5f, 0.5f);
            popRt.pivot = new Vector2(0.5f, 0.5f);
            popRt.sizeDelta = new Vector2(modalW, modalH);

            GameObject cardGo = new GameObject("CardBody", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            cardGo.transform.SetParent(popupGo.transform, false);
            Stretch(cardGo.GetComponent<RectTransform>());
            SkewedPanelGraphic cardG = cardGo.GetComponent<SkewedPanelGraphic>();
            cardG.color = new Color(0.055f, 0.095f, 0.175f, 0.99f);
            cardG.SetInsets(0f, skew, skew, 0f);
            cardG.SetBottomDarken(0.36f);
            cardG.raycastTarget = true;

            const float headerH = 66f;
            float headerDelta = skew * (headerH / modalH);
            GameObject headerGo = new GameObject("HeaderBand", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            headerGo.transform.SetParent(popupGo.transform, false);
            RectTransform hdrRt = headerGo.GetComponent<RectTransform>();
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.anchoredPosition = new Vector2(0f, -2f);
            hdrRt.sizeDelta = new Vector2(-4f, headerH);
            SkewedPanelGraphic hdrG = headerGo.GetComponent<SkewedPanelGraphic>();
            hdrG.color = new Color(0.09f, 0.18f, 0.31f, 0.98f);
            hdrG.SetInsets(0f, skew, headerDelta, skew - headerDelta);
            hdrG.SetBottomDarken(0.20f);
            hdrG.raycastTarget = false;

            GameObject topStripGo = new GameObject("GoldTopAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            topStripGo.transform.SetParent(popupGo.transform, false);
            RectTransform tsRt = topStripGo.GetComponent<RectTransform>();
            tsRt.anchorMin = new Vector2(0f, 1f);
            tsRt.anchorMax = new Vector2(1f, 1f);
            tsRt.pivot = new Vector2(0.5f, 1f);
            tsRt.anchoredPosition = new Vector2(-skew * 0.5f, 0f);
            tsRt.sizeDelta = new Vector2(-skew - 4f, 4f);
            Image tsImg = topStripGo.GetComponent<Image>();
            tsImg.color = new Color(1f, 0.82f, 0.28f, 1f);
            tsImg.raycastTarget = false;

            GameObject frameGo = new GameObject("CyanBorderFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            frameGo.transform.SetParent(popupGo.transform, false);
            Stretch(frameGo.GetComponent<RectTransform>());
            BorderProgressGraphic frameG = frameGo.GetComponent<BorderProgressGraphic>();
            frameG.SetInsets(0f, skew, skew, 0f);
            frameG.SetBaseColor(new Color(0.32f, 0.84f, 1f, 0.92f));
            frameG.ClearProgress();
            frameG.raycastTarget = false;

            modalTitleText = CreateLabel(headerGo.transform, "Title", "", font, 22, FontStyle.Bold,
                new Color(1f, 0.85f, 0.34f, 1f), TextAnchor.MiddleCenter, new Vector2(-skew * 0.5f, 0f), new Vector2(740f, 50f),
                new Vector2(0.5f, 0.5f));

            // 3. Dòng giới thiệu tác giả & lời cảm ơn
            authorLineText = CreateLabel(popupGo.transform, "AuthorLine", "", font, 17, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, new Vector2(4f, 178f), new Vector2(740f, 28f), new Vector2(0.5f, 0.5f));
            authorLineText.supportRichText = true;

            thanksDescText = CreateLabel(popupGo.transform, "ThanksDesc", "", font, 14, FontStyle.Normal,
                new Color(0.75f, 0.87f, 0.98f, 0.95f), TextAnchor.MiddleCenter, new Vector2(2f, 150f), new Vector2(740f, 34f), new Vector2(0.5f, 0.5f));
            thanksDescText.resizeTextForBestFit = true;
            thanksDescText.resizeTextMinSize = 11;
            thanksDescText.resizeTextMaxSize = 14;

            // =========================================================================
            // 4A. THẺ TRÁI: VIETCOMBANK (VIETQR THẬT + NÚT SAO CHÉP SỐ TÀI KHOẢN)
            // =========================================================================
            GameObject vcbCard = CreateSubCard(popupGo.transform, "VcbCard", new Vector2(-180f, -20f), new Vector2(334f, 294f),
                new Color(0.04f, 0.11f, 0.14f, 0.96f), new Color(0.18f, 0.84f, 0.52f, 0.86f));

            vcbTitleText = CreateLabel(vcbCard.transform, "VcbTitle", "", font, 15, FontStyle.Bold,
                new Color(0.28f, 0.95f, 0.60f, 1f), TextAnchor.MiddleCenter, new Vector2(0f, 124f), new Vector2(310f, 26f), new Vector2(0.5f, 0.5f));

            // Khung trắng chứa mã QR Vietcombank 160x160 sắc nét
            EnsureVcbQrLoaded();
            GameObject qrBg = new GameObject("QrWhiteBacking", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            qrBg.transform.SetParent(vcbCard.transform, false);
            RectTransform qrBgRt = qrBg.GetComponent<RectTransform>();
            qrBgRt.anchorMin = qrBgRt.anchorMax = new Vector2(0.5f, 0.5f);
            qrBgRt.pivot = new Vector2(0.5f, 0.5f);
            qrBgRt.anchoredPosition = new Vector2(0f, 26f);
            qrBgRt.sizeDelta = new Vector2(160f, 160f);
            Image qrBgImg = qrBg.GetComponent<Image>();
            qrBgImg.color = Color.white;
            qrBgImg.raycastTarget = false;

            GameObject qrImgGo = new GameObject("QrImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            qrImgGo.transform.SetParent(qrBg.transform, false);
            Stretch(qrImgGo.GetComponent<RectTransform>(), 4f);
            Image qrImg = qrImgGo.GetComponent<Image>();
            qrImg.sprite = cachedVcbQrSprite;
            qrImg.preserveAspect = true;
            qrImg.color = Color.white;
            qrImg.raycastTarget = false;

            CreateLabel(vcbCard.transform, "VcbAccountLine", $"{VcbAccountHolder}  •  {VcbAccountNumber}", font, 14, FontStyle.Bold,
                new Color(0.96f, 0.98f, 1f, 1f), TextAnchor.MiddleCenter, new Vector2(0f, -68f), new Vector2(314f, 22f), new Vector2(0.5f, 0.5f));

            vcbBranchText = CreateLabel(vcbCard.transform, "VcbBranch", "", font, 12, FontStyle.Normal,
                new Color(0.68f, 0.90f, 0.78f, 0.92f), TextAnchor.MiddleCenter, new Vector2(0f, -88f), new Vector2(314f, 20f), new Vector2(0.5f, 0.5f));

            copyVcbBtnText = CreateSkewedActionButton(vcbCard.transform, "BtnCopyVcb", new Vector2(0f, -120f), new Vector2(246f, 34f),
                new Color(0.08f, 0.48f, 0.29f, 1f), new Color(0.30f, 0.95f, 0.62f, 0.88f), font, 12, CopyVcbAccount);

            // =========================================================================
            // 4B. THẺ PHẢI: PAYPAL QUỐC TẾ (EMAIL + SAO CHÉP + MỞ TRANG CHUYỂN TIỀN)
            // =========================================================================
            GameObject ppCard = CreateSubCard(popupGo.transform, "PayPalCard", new Vector2(180f, -20f), new Vector2(334f, 294f),
                new Color(0.05f, 0.09f, 0.19f, 0.96f), new Color(0.28f, 0.70f, 1f, 0.86f));

            paypalTitleText = CreateLabel(ppCard.transform, "PayPalTitle", "", font, 15, FontStyle.Bold,
                new Color(0.42f, 0.82f, 1f, 1f), TextAnchor.MiddleCenter, new Vector2(0f, 124f), new Vector2(310f, 26f), new Vector2(0.5f, 0.5f));

            // Huy hiệu tròn chữ P xanh đặc trưng PayPal
            GameObject ppBadge = new GameObject("PayPalEmblem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ppBadge.transform.SetParent(ppCard.transform, false);
            RectTransform pbRt = ppBadge.GetComponent<RectTransform>();
            pbRt.anchorMin = pbRt.anchorMax = new Vector2(0.5f, 0.5f);
            pbRt.pivot = new Vector2(0.5f, 0.5f);
            pbRt.anchoredPosition = new Vector2(0f, 66f);
            pbRt.sizeDelta = new Vector2(68f, 68f);
            Image pbImg = ppBadge.GetComponent<Image>();
            pbImg.sprite = AvatarLibrary.DotSprite;
            pbImg.color = new Color(0.08f, 0.28f, 0.62f, 1f);
            pbImg.raycastTarget = false;

            CreateLabel(ppBadge.transform, "P1", "P", font, 34, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, new Vector2(-5f, 2f), new Vector2(60f, 60f), new Vector2(0.5f, 0.5f));
            CreateLabel(ppBadge.transform, "P2", "P", font, 30, FontStyle.Bold,
                new Color(0.32f, 0.84f, 1f, 0.92f), TextAnchor.MiddleCenter, new Vector2(7f, -4f), new Vector2(60f, 60f), new Vector2(0.5f, 0.5f));

            paypalHintText = CreateLabel(ppCard.transform, "PayPalHint", "", font, 13, FontStyle.Normal,
                new Color(0.78f, 0.89f, 0.98f, 0.95f), TextAnchor.MiddleCenter, new Vector2(0f, 14f), new Vector2(308f, 24f), new Vector2(0.5f, 0.5f));

            // Ô nổi bật hiển thị email PayPal
            GameObject emailBox = CreateSubCard(ppCard.transform, "EmailBox", new Vector2(0f, -18f), new Vector2(296f, 36f),
                new Color(0.025f, 0.055f, 0.115f, 0.98f), new Color(0.32f, 0.76f, 1f, 0.78f));
            CreateLabel(emailBox.transform, "EmailText", PayPalEmail, font, 14, FontStyle.Bold,
                new Color(1f, 0.88f, 0.42f, 1f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(284f, 30f), new Vector2(0.5f, 0.5f));

            copyPaypalBtnText = CreateSkewedActionButton(ppCard.transform, "BtnCopyPayPal", new Vector2(0f, -72f), new Vector2(256f, 36f),
                new Color(0.10f, 0.38f, 0.68f, 1f), new Color(0.42f, 0.84f, 1f, 0.90f), font, 13, CopyPayPalEmail);

            openPaypalBtnText = CreateSkewedActionButton(ppCard.transform, "BtnOpenPayPal", new Vector2(0f, -118f), new Vector2(256f, 34f),
                new Color(0.07f, 0.25f, 0.49f, 1f), new Color(0.36f, 0.74f, 0.96f, 0.80f), font, 12, OpenPayPalWeb);

            // 5. Nút Đóng Hình Bình Hành dưới cùng
            closeBtnText = CreateSkewedActionButton(popupGo.transform, "BtnCloseDonate", new Vector2(-12f, -216f), new Vector2(246f, 44f),
                new Color(0.12f, 0.39f, 0.66f, 1f), new Color(0.42f, 0.84f, 1f, 0.88f), font, 16, CloseModal);

            SetLayerRecursive(modalRootGo, uiLayer);
            RefreshLocalization();
            modalRootGo.SetActive(false);
        }

        public void RefreshLocalization()
        {
            if (lobbyButtonText != null)
                lobbyButtonText.text = LocalizationManager.Get("donate_btn_lobby", "DONATE");

            if (modalRootGo == null) return;

            if (modalTitleText != null)
                modalTitleText.text = LocalizationManager.Get("donate_modal_title", "DONATE & SUPPORT THE DEVELOPER");
            if (authorLineText != null)
                authorLineText.text = LocalizationManager.Get("donate_author_line", "Developer: <color=#FFD966><b>Le Vu Kiet</b></color>  •  Cue Clash 3D");
            if (thanksDescText != null)
                thanksDescText.text = LocalizationManager.Get("donate_thanks_desc", "This game is 100% free! Any voluntary support helps keep Online servers running & fund new updates.");
            if (vcbTitleText != null)
                vcbTitleText.text = LocalizationManager.Get("donate_vcb_title", "VIETCOMBANK (VIETNAM QR)");
            if (vcbBranchText != null)
                vcbBranchText.text = LocalizationManager.Get("donate_vcb_branch", "Vietcombank — Thu Thiem Branch");
            if (copyVcbBtnText != null && !vcbShowingCopied)
                copyVcbBtnText.text = LocalizationManager.Get("donate_copy_stk", "COPY ACCOUNT NUMBER");
            if (paypalTitleText != null)
                paypalTitleText.text = LocalizationManager.Get("donate_paypal_title", "PAYPAL (INTERNATIONAL)");
            if (paypalHintText != null)
                paypalHintText.text = LocalizationManager.Get("donate_paypal_hint", "Send support directly via PayPal Email:");
            if (copyPaypalBtnText != null && !paypalShowingCopied)
                copyPaypalBtnText.text = LocalizationManager.Get("donate_copy_email", "COPY PAYPAL EMAIL");
            if (openPaypalBtnText != null)
                openPaypalBtnText.text = LocalizationManager.Get("donate_open_paypal", "OPEN PAYPAL SEND PAGE");
            if (closeBtnText != null)
                closeBtnText.text = LocalizationManager.Get("cert_btn_close", "CLOSE  (ESC)");
        }

        private static GameObject CreateSubCard(Transform parent, string name, Vector2 pos, Vector2 size, Color bodyColor, Color borderColor)
        {
            GameObject borderGo = new GameObject(name + "_Border", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            borderGo.transform.SetParent(parent, false);
            RectTransform brt = borderGo.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = pos;
            brt.sizeDelta = size;
            Image bImg = borderGo.GetComponent<Image>();
            bImg.color = borderColor;
            bImg.raycastTarget = false;

            GameObject innerGo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            innerGo.transform.SetParent(borderGo.transform, false);
            Stretch(innerGo.GetComponent<RectTransform>(), 2f);
            Image iImg = innerGo.GetComponent<Image>();
            iImg.color = bodyColor;
            iImg.raycastTarget = false;
            return innerGo;
        }

        private static Text CreateSkewedActionButton(Transform parent, string name, Vector2 pos, Vector2 size,
            Color fillCol, Color borderCol, Font font, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            float sk = Mathf.Clamp(size.y * 0.28f, 8f, 13f);
            SkewedPanelGraphic g = go.GetComponent<SkewedPanelGraphic>();
            g.color = fillCol;
            g.SetInsets(0f, sk, sk, 0f);
            g.SetBottomDarken(0.24f);

            GameObject bGo = new GameObject("Border", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            bGo.transform.SetParent(go.transform, false);
            Stretch(bGo.GetComponent<RectTransform>());
            BorderProgressGraphic bg = bGo.GetComponent<BorderProgressGraphic>();
            bg.SetInsets(0f, sk, sk, 0f);
            bg.SetBaseColor(borderCol);
            bg.ClearProgress();
            bg.raycastTarget = false;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = g;
            btn.onClick.AddListener(onClick);

            Text lbl = CreateLabel(go.transform, "Label", "", font, fontSize, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(size.x - sk * 2f - 8f, size.y - 4f), new Vector2(0.5f, 0.5f));
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 10;
            lbl.resizeTextMaxSize = fontSize;
            return lbl;
        }

        private static Text CreateLabel(Transform parent, string name, string content, Font font, int size, FontStyle style,
            Color color, TextAnchor align, Vector2 pos, Vector2 sizeDelta, Vector2 anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;

            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = content;
            return t;
        }

        private static void EnsureVcbQrLoaded()
        {
            if (cachedVcbQrSprite != null) return;
            Texture2D tex = Resources.Load<Texture2D>("Boot/qr_vcb_donate");
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                cachedVcbQrSprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }
        }

        private static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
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
    }
}
