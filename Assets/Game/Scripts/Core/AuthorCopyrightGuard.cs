using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Network;
using Game.Billiards.UI;

namespace Game.Billiards.Core
{
    /// <summary>
    /// Hệ thống Bảo Vệ Tác Quyền Chính Chủ & Kiểm Tra Toàn Vẹn (Anti-Tamper / Anti-Reskin):
    /// - Dữ liệu tác giả được lưu trữ dưới dạng mảng byte mã hóa XOR + khóa xoay vòng (không lộ chuỗi văn bản thô).
    /// - Kiểm tra tính toàn vẹn định danh game & bộ nhận diện thương hiệu lúc khởi động; tạo chữ ký giao thức Photon.
    /// - Ấn tổ hợp phím bí mật [Ctrl + Shift + Alt + K] bất kỳ lúc nào để bật/tắt Giấy Chứng Nhận Tác Quyền Hình Bình Hành
    ///   (đồng bộ 100% phong cách UI game, hỗ trợ 7 ngôn ngữ, bố cục từng hàng rạch ròi không bao giờ tràn chữ).
    /// </summary>
    public sealed class AuthorCopyrightGuard : MonoBehaviour
    {
        private static readonly byte[] XorKey =
        {
            0x5A, 0xA3, 0x3C, 0x71, 0xD9, 0x2E, 0x84, 0x1B, 0x6F, 0xC5, 0x42, 0xE8
        };

        // Chuỗi bản quyền đã mã hóa XOR + Salt xoay vòng (không lưu plain-text)
        private static readonly byte[] AuthorBytes =
        {
            0x0E, 0x48, 0xF5, 0x34, 0xE2, 0x64, 0x81, 0x6E, 0x88, 0x79, 0x2B, 0x0F, 0x51, 0x6B
        };

        private static readonly byte[] StudentIdBytes =
        {
            0x5D, 0xC8, 0x45, 0xA6, 0x2B, 0x70, 0xA2, 0x5D, 0x2E, 0x67
        };

        private static readonly byte[] UniversityBytes =
        {
            0x07, 0xF2, 0x9C, 0x94, 0xA7, 0x34, 0xC6, 0x7E, 0xCF, 0x9D, 0xF0, 0xC2, 0x26, 0xAE, 0x6F, 0xD9,
            0xFA, 0x7B, 0x26, 0x37, 0xB1, 0x4A, 0x80, 0x92, 0x88, 0x38, 0x2B, 0x1C, 0x00, 0x80, 0x06, 0x81,
            0x43, 0x7F, 0x72, 0x9A, 0x89, 0xAF, 0x56, 0x68, 0xAF, 0xA8, 0x4B, 0x1D, 0x34, 0x35, 0xFA, 0xE8,
            0xD3, 0x11, 0xD1, 0x49, 0x18, 0x98, 0x4B, 0xB4, 0xC8, 0xE3, 0x24, 0xEA, 0xF6, 0xFF, 0x0D, 0x40,
            0x49, 0x2B, 0x54, 0xF1, 0xCC, 0x34, 0x99, 0x78, 0xF3
        };

        private static readonly byte[] ProjectBytes =
        {
            0x1B, 0xCB, 0xE5, 0xC2, 0x03, 0xEC, 0xBF, 0x9B, 0xED, 0xA3, 0x93, 0x8C, 0x4D, 0x03, 0x91, 0x3F,
            0xFB, 0x4B, 0xBA, 0xC5, 0x3F, 0xAD, 0x7C, 0xE6, 0x10, 0x16, 0xE8, 0xEA, 0xAD, 0x1C, 0xD2, 0x18,
            0x96, 0x0B, 0xAE, 0xBF, 0x17, 0xF1, 0xDB, 0x3F, 0x9D, 0x40, 0xAE, 0xA5, 0x5D, 0xFE, 0x8F, 0x50,
            0x46, 0x3A, 0xFC, 0x5B, 0x86, 0x4F, 0xE9, 0xA0
        };

        private static readonly byte[] CompanyBytes =
        {
            0x2C, 0x89, 0x03, 0x9B, 0x1E, 0x9A, 0x1C, 0x8C, 0x37, 0x85, 0x0D, 0xFA, 0x7A, 0x2F
        };

        private static readonly byte[] ProductBytes =
        {
            0x80, 0x4E, 0x91, 0x05, 0xF8, 0xA2, 0xAE, 0x27, 0xE1, 0x18, 0x96, 0x0B, 0xAE, 0xBE, 0x25, 0xB8,
            0x38, 0xFD, 0x9B, 0x09, 0x1B, 0xFE, 0x59, 0x01
        };

        private const string ExpectedFingerprintSha256 = "0C18043C77D499D0E0C700071A08C6E657AAC37E882581A0FB3AAD8BC448E5F0";

        private static AuthorCopyrightGuard instance;
        private static bool verifiedOnce;
        private static bool isIntegrityValid = true;
        private static string computedFingerprint = string.Empty;
        private static string integrityFailureReason = string.Empty;

        private GameObject modalCanvasGo;
        private Text titleText;
        private Text[] rowLabels;
        private Text statusText;
        private SkewedPanelGraphic statusBody;
        private BorderProgressGraphic statusBorder;
        private Text closeBtnText;
        private bool isModalOpen;

        public static bool IsIntegrityValid
        {
            get
            {
                EnsureVerified();
                return isIntegrityValid;
            }
        }

        public static string FingerprintSha256
        {
            get
            {
                EnsureVerified();
                return computedFingerprint;
            }
        }

        public static string IntegrityFailureReason
        {
            get
            {
                EnsureVerified();
                return integrityFailureReason;
            }
        }

        /// <summary>
        /// Phiên bản giao thức Photon kèm hậu tố vân tay tác quyền (bảo vệ chống bản sửa đổi/re-skin ghép phòng).
        /// </summary>
        public static string VerifiedAppVersion
        {
            get
            {
                EnsureVerified();
                string tag = (!string.IsNullOrEmpty(computedFingerprint) && computedFingerprint.Length >= 8)
                    ? computedFingerprint.Substring(0, 8).ToLowerInvariant()
                    : "invalid0";
                return $"{NetworkConstants.GAME_VERSION}-{tag}";
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            EnsureVerified();
            if (instance != null) return;

            var go = new GameObject("AuthorCopyrightGuard");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AuthorCopyrightGuard>();
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
            LocalizationManager.OnLanguageChanged += RefreshLocalizedTexts;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
        }

        private static void EnsureVerified()
        {
            if (verifiedOnce) return;
            verifiedOnce = true;

            string author = Decode(AuthorBytes, 3);
            string studentId = Decode(StudentIdBytes, 7);
            string university = Decode(UniversityBytes, 11);
            string expectedCompany = Decode(CompanyBytes, 23);
            string expectedProduct = Decode(ProductBytes, 29);

            string canonical = $"{author}|{studentId}|{university}|{expectedCompany}|{expectedProduct}";
            computedFingerprint = ComputeSha256Hex(canonical);

            bool sigMatch = string.Equals(computedFingerprint, ExpectedFingerprintSha256, StringComparison.OrdinalIgnoreCase);
            bool companyMatch = string.Equals(Application.companyName, expectedCompany, StringComparison.Ordinal);
            bool productMatch = string.Equals(Application.productName, expectedProduct, StringComparison.Ordinal);

            bool logoValid = true;
            Texture2D viLogo = Resources.Load<Texture2D>("Boot/brand_logo_vi");
            Texture2D intlLogo = Resources.Load<Texture2D>("Boot/brand_logo_intl");
            if (viLogo == null || viLogo.width != 1280 || viLogo.height != 236 ||
                intlLogo == null || intlLogo.width != 1280 || intlLogo.height != 236)
            {
                logoValid = false;
            }

            isIntegrityValid = sigMatch && companyMatch && productMatch && logoValid;

            if (!isIntegrityValid)
            {
                var sb = new StringBuilder();
                if (!sigMatch) sb.Append("SIG ");
                if (!companyMatch) sb.Append("COMPANY ");
                if (!productMatch) sb.Append("PRODUCT ");
                if (!logoValid) sb.Append("LOGO ");
                integrityFailureReason = sb.ToString().Trim();
                Debug.LogWarning($"[AuthorCopyrightGuard] Phát hiện bản dựng đã bị chỉnh sửa ({integrityFailureReason}).");
            }
        }

        private void Update()
        {
            bool ctrl = UnityEngine.Input.GetKey(KeyCode.LeftControl) || UnityEngine.Input.GetKey(KeyCode.RightControl);
            bool shift = UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift);
            bool alt = UnityEngine.Input.GetKey(KeyCode.LeftAlt) || UnityEngine.Input.GetKey(KeyCode.RightAlt);

            if (ctrl && shift && alt && UnityEngine.Input.GetKeyDown(KeyCode.K))
            {
                ToggleCertificateModal();
                return;
            }

            if (isModalOpen && UnityEngine.Input.GetKeyDown(KeyCode.Escape))
            {
                CloseCertificateModal();
            }
        }

        private void ToggleCertificateModal()
        {
            if (isModalOpen) CloseCertificateModal();
            else OpenCertificateModal();
        }

        private void OpenCertificateModal()
        {
            EnsureVerified();
            if (modalCanvasGo == null)
            {
                BuildCertificateModal();
            }

            RefreshLocalizedTexts();
            modalCanvasGo.SetActive(true);
            isModalOpen = true;
        }

        private void CloseCertificateModal()
        {
            if (modalCanvasGo != null)
            {
                modalCanvasGo.SetActive(false);
            }
            isModalOpen = false;
        }

        private void RefreshLocalizedTexts()
        {
            if (modalCanvasGo == null) return;

            if (titleText != null)
                titleText.text = LocalizationManager.Get("cert_title", "OFFICIAL AUTHORSHIP CERTIFICATE");

            if (rowLabels != null && rowLabels.Length == 5)
            {
                rowLabels[0].text = LocalizationManager.Get("cert_lbl_project", "Project:");
                rowLabels[1].text = LocalizationManager.Get("cert_lbl_author", "Original Author:");
                rowLabels[2].text = LocalizationManager.Get("cert_lbl_student_id", "Student ID:");
                rowLabels[3].text = LocalizationManager.Get("cert_lbl_university", "University:");
                rowLabels[4].text = LocalizationManager.Get("cert_lbl_version", "Version & Studio:");
            }

            if (statusText != null)
            {
                if (isIntegrityValid)
                {
                    statusText.text = LocalizationManager.Get("cert_status_valid", "INTEGRITY STATUS: VERIFIED AUTHENTIC (100% ORIGINAL)");
                    statusText.color = new Color(0.28f, 0.96f, 0.62f, 1f);
                    if (statusBody != null) statusBody.color = new Color(0.04f, 0.19f, 0.14f, 0.94f);
                    if (statusBorder != null) statusBorder.SetBaseColor(new Color(0.22f, 0.90f, 0.56f, 0.85f));
                }
                else
                {
                    statusText.text = LocalizationManager.Format("cert_status_tampered", integrityFailureReason);
                    statusText.color = new Color(1f, 0.42f, 0.42f, 1f);
                    if (statusBody != null) statusBody.color = new Color(0.26f, 0.06f, 0.08f, 0.96f);
                    if (statusBorder != null) statusBorder.SetBaseColor(new Color(1f, 0.34f, 0.34f, 0.90f));
                }
            }

            if (closeBtnText != null)
                closeBtnText.text = LocalizationManager.Get("cert_btn_close", "CLOSE  (ESC)");
        }

        private void BuildCertificateModal()
        {
            modalCanvasGo = new GameObject("AuthorCertificateCanvas");
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) modalCanvasGo.layer = uiLayer;
            DontDestroyOnLoad(modalCanvasGo);

            Canvas canvas = modalCanvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;

            CanvasScaler scaler = modalCanvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            modalCanvasGo.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. Nền tối mờ phủ toàn màn hình (click ngoài để đóng)
            GameObject bgGo = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            bgGo.transform.SetParent(modalCanvasGo.transform, false);
            Stretch(bgGo.GetComponent<RectTransform>());
            bgGo.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.09f, 0.80f);
            bgGo.GetComponent<Button>().onClick.AddListener(CloseCertificateModal);

            // 2. Khung Popup Hình Bình Hành (860 x 528, nghiêng chuẩn 30px đồng bộ toàn bộ UI game)
            const float modalW = 860f;
            const float modalH = 528f;
            const float skew = 30f;

            GameObject popupGo = new GameObject("CertificateParallelogramModal", typeof(RectTransform));
            popupGo.transform.SetParent(modalCanvasGo.transform, false);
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

            // Dải tiêu đề hình bình hành nghiêng khít tuyệt đối theo đúng độ dốc của khung ngoài
            const float headerH = 68f;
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
            hdrG.color = new Color(0.10f, 0.17f, 0.30f, 0.98f);
            hdrG.SetInsets(0f, skew, headerDelta, skew - headerDelta);
            hdrG.SetBottomDarken(0.20f);
            hdrG.raycastTarget = false;

            // Dải nhấn Hoàng Kim mỏng khít chính xác cạnh trên [xMin .. xMax - skew]
            GameObject topStripGo = new GameObject("GoldTopAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            topStripGo.transform.SetParent(popupGo.transform, false);
            RectTransform tsRt = topStripGo.GetComponent<RectTransform>();
            tsRt.anchorMin = new Vector2(0f, 1f);
            tsRt.anchorMax = new Vector2(1f, 1f);
            tsRt.pivot = new Vector2(0.5f, 1f);
            tsRt.anchoredPosition = new Vector2(-skew * 0.5f, 0f);
            tsRt.sizeDelta = new Vector2(-skew - 4f, 4f);
            Image tsImg = topStripGo.GetComponent<Image>();
            tsImg.color = new Color(1f, 0.84f, 0.32f, 1f);
            tsImg.raycastTarget = false;

            // Viền Hoàng Kim hình bình hành sắc nét
            GameObject frameGo = new GameObject("GoldBorderFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            frameGo.transform.SetParent(popupGo.transform, false);
            Stretch(frameGo.GetComponent<RectTransform>());
            BorderProgressGraphic frameG = frameGo.GetComponent<BorderProgressGraphic>();
            frameG.SetInsets(0f, skew, skew, 0f);
            frameG.SetBaseColor(new Color(0.98f, 0.78f, 0.24f, 0.96f));
            frameG.ClearProgress();
            frameG.raycastTarget = false;

            titleText = CreateLabel(headerGo.transform, "Title", "", font, 23, FontStyle.Bold,
                new Color(1f, 0.85f, 0.34f, 1f), TextAnchor.MiddleCenter, new Vector2(-skew * 0.5f, 0f), new Vector2(740f, 52f),
                new Vector2(0.5f, 0.5f));

            // 3. Năm hàng thông tin tách biệt rạch ròi (KHÔNG bao giờ chồng/tràn chữ!)
            string author = Decode(AuthorBytes, 3);
            string studentId = Decode(StudentIdBytes, 7);
            string university = Decode(UniversityBytes, 11);
            string project = Decode(ProjectBytes, 19);
            string versionLine = $"v{NetworkConstants.GAME_VERSION}  •  {Application.companyName}";

            string[] rowValues = { project, author, studentId, university, versionLine };
            Color[] valColors =
            {
                new Color(0.94f, 0.97f, 1f, 1f),
                new Color(1f, 0.86f, 0.36f, 1f),
                new Color(0.94f, 0.97f, 1f, 1f),
                new Color(0.94f, 0.97f, 1f, 1f),
                new Color(0.84f, 0.92f, 0.99f, 1f)
            };

            rowLabels = new Text[5];
            float startY = 152f;
            float rowStep = 43f;
            for (int i = 0; i < 5; i++)
            {
                float y = startY - i * rowStep;
                rowLabels[i] = CreateLabel(popupGo.transform, $"RowLabel_{i}", "", font, 16, FontStyle.Bold,
                    new Color(0.56f, 0.84f, 1f, 1f), TextAnchor.MiddleLeft, new Vector2(-248f, y), new Vector2(210f, 30f),
                    new Vector2(0.5f, 0.5f));

                Text valTxt = CreateLabel(popupGo.transform, $"RowValue_{i}", rowValues[i], font, 16,
                    i == 1 ? FontStyle.Bold : FontStyle.Normal, valColors[i], TextAnchor.MiddleLeft,
                    new Vector2(118f, y), new Vector2(510f, 30f), new Vector2(0.5f, 0.5f));
                valTxt.resizeTextForBestFit = true;
                valTxt.resizeTextMinSize = 13;
                valTxt.resizeTextMaxSize = 16;

                // Đường kẻ mảnh phân cách từng dòng
                GameObject divGo = new GameObject($"RowDivider_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                divGo.transform.SetParent(popupGo.transform, false);
                RectTransform dRt = divGo.GetComponent<RectTransform>();
                dRt.anchorMin = dRt.anchorMax = new Vector2(0.5f, 0.5f);
                dRt.pivot = new Vector2(0.5f, 0.5f);
                dRt.anchoredPosition = new Vector2(4f, y - 21f);
                dRt.sizeDelta = new Vector2(720f, 1f);
                Image dImg = divGo.GetComponent<Image>();
                dImg.color = new Color(0.32f, 0.52f, 0.72f, 0.28f);
                dImg.raycastTarget = false;
            }

            // 4. Ô hộp hình bình hành riêng cho mã vân tay SHA-256 (y = -78)
            string shortFp = (!string.IsNullOrEmpty(computedFingerprint) && computedFingerprint.Length >= 32)
                ? $"{computedFingerprint.Substring(0, 16)}-{computedFingerprint.Substring(16, 16)}"
                : computedFingerprint;

            GameObject shaGo = new GameObject("Sha256Box", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            shaGo.transform.SetParent(popupGo.transform, false);
            RectTransform shaRt = shaGo.GetComponent<RectTransform>();
            shaRt.anchorMin = shaRt.anchorMax = new Vector2(0.5f, 0.5f);
            shaRt.pivot = new Vector2(0.5f, 0.5f);
            shaRt.anchoredPosition = new Vector2(-4f, -84f);
            shaRt.sizeDelta = new Vector2(720f, 42f);
            SkewedPanelGraphic shaG = shaGo.GetComponent<SkewedPanelGraphic>();
            shaG.color = new Color(0.03f, 0.06f, 0.11f, 0.96f);
            shaG.SetInsets(0f, 12f, 12f, 0f);
            shaG.raycastTarget = false;

            GameObject shaBGo = new GameObject("ShaBorder", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            shaBGo.transform.SetParent(shaGo.transform, false);
            Stretch(shaBGo.GetComponent<RectTransform>());
            BorderProgressGraphic shaBG = shaBGo.GetComponent<BorderProgressGraphic>();
            shaBG.SetInsets(0f, 12f, 12f, 0f);
            shaBG.SetBaseColor(new Color(0.30f, 0.70f, 0.94f, 0.58f));
            shaBG.ClearProgress();
            shaBG.raycastTarget = false;

            CreateLabel(shaGo.transform, "ShaLabel", $"<color=#87CEFA><b>SHA-256:</b></color>   <color=#C6ECFF>{shortFp}</color>",
                font, 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(680f, 34f),
                new Vector2(0.5f, 0.5f)).supportRichText = true;

            // 5. Thanh trạng thái toàn vẹn tách riêng hẳn bên dưới (y = -138, ZERO overlap!)
            GameObject stGo = new GameObject("IntegrityPill", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            stGo.transform.SetParent(popupGo.transform, false);
            RectTransform stRt = stGo.GetComponent<RectTransform>();
            stRt.anchorMin = stRt.anchorMax = new Vector2(0.5f, 0.5f);
            stRt.pivot = new Vector2(0.5f, 0.5f);
            stRt.anchoredPosition = new Vector2(-8f, -138f);
            stRt.sizeDelta = new Vector2(720f, 38f);
            statusBody = stGo.GetComponent<SkewedPanelGraphic>();
            statusBody.SetInsets(0f, 10f, 10f, 0f);
            statusBody.raycastTarget = false;

            GameObject stBGo = new GameObject("StatusBorder", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            stBGo.transform.SetParent(stGo.transform, false);
            Stretch(stBGo.GetComponent<RectTransform>());
            statusBorder = stBGo.GetComponent<BorderProgressGraphic>();
            statusBorder.SetInsets(0f, 10f, 10f, 0f);
            statusBorder.ClearProgress();
            statusBorder.raycastTarget = false;

            statusText = CreateLabel(stGo.transform, "IntegrityStatus", "", font, 14, FontStyle.Bold,
                new Color(0.28f, 0.96f, 0.62f, 1f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(680f, 30f),
                new Vector2(0.5f, 0.5f));
            statusText.resizeTextForBestFit = true;
            statusText.resizeTextMinSize = 11;
            statusText.resizeTextMaxSize = 14;

            // 6. Nút Đóng Hình Bình Hành (y = -204)
            GameObject btnGo = new GameObject("BtnClose", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic), typeof(Button));
            btnGo.transform.SetParent(popupGo.transform, false);
            RectTransform btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.pivot = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = new Vector2(-12f, -204f);
            btnRt.sizeDelta = new Vector2(246f, 44f);
            SkewedPanelGraphic btnG = btnGo.GetComponent<SkewedPanelGraphic>();
            btnG.color = new Color(0.12f, 0.39f, 0.66f, 1f);
            btnG.SetInsets(0f, 12f, 12f, 0f);
            btnG.SetBottomDarken(0.25f);

            GameObject btnBGo = new GameObject("BtnBorder", typeof(RectTransform), typeof(CanvasRenderer), typeof(BorderProgressGraphic));
            btnBGo.transform.SetParent(btnGo.transform, false);
            Stretch(btnBGo.GetComponent<RectTransform>());
            BorderProgressGraphic btnBG = btnBGo.GetComponent<BorderProgressGraphic>();
            btnBG.SetInsets(0f, 12f, 12f, 0f);
            btnBG.SetBaseColor(new Color(0.42f, 0.84f, 1f, 0.88f));
            btnBG.ClearProgress();
            btnBG.raycastTarget = false;

            Button closeBtn = btnGo.GetComponent<Button>();
            closeBtn.targetGraphic = btnG;
            closeBtn.onClick.AddListener(CloseCertificateModal);

            closeBtnText = CreateLabel(btnGo.transform, "Label", "", font, 16, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(210f, 38f), new Vector2(0.5f, 0.5f));

            SetLayerRecursive(modalCanvasGo, uiLayer >= 0 ? uiLayer : 5);
            RefreshLocalizedTexts();
            modalCanvasGo.SetActive(false);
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

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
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

        private static string Decode(byte[] data, int salt)
        {
            byte[] raw = new byte[data.Length];
            for (int i = 0; i < data.Length; i++)
            {
                byte k = (byte)(XorKey[(i + salt) % XorKey.Length] ^ ((i * 31 + salt * 17) & 0xFF));
                raw[i] = (byte)(data[i] ^ k);
            }
            return Encoding.UTF8.GetString(raw);
        }

        private static string ComputeSha256Hex(string input)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("X2"));
                }
                return sb.ToString();
            }
        }
    }
}
