using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Core;

namespace Game.Billiards.UI
{
    /// <summary>
    /// Bảng Hướng Dẫn Điều Khiển [H]:
    /// Hiển thị đầy đủ 22 phím tắt cơ bản, Online &amp; Đấu Tuyệt Kỹ trong khung cuộn dọc (ScrollRect + Scrollbar) mượt mà.
    /// Hỗ trợ đa ngôn ngữ 7 thứ tiếng (VI, EN, FR, ES, JA, KO, ZH).
    /// </summary>
    public class HelpUI : MonoBehaviour
    {
        [Header("UI Containers")]
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text helpContentText;

        private struct HelpEntry
        {
            public string KeyLabelOrToken;
            public string DescToken;
            public bool IsSkillOrHighlight;

            public HelpEntry(string k, string d, bool highlight = false)
            {
                KeyLabelOrToken = k;
                DescToken = d;
                IsSkillOrHighlight = highlight;
            }
        }

        private static readonly HelpEntry[] Entries =
        {
            // Cột trái (11 mục cơ bản)
            new HelpEntry("@help_k_mouse",  "help_aim"),
            new HelpEntry("@help_k_scroll", "help_power"),
            new HelpEntry("@help_k_click",  "help_shoot"),
            new HelpEntry("@help_k_rclick", "@help_cancel_skill"),
            new HelpEntry("J",              "help_spin"),
            new HelpEntry("K",              "help_elev"),
            new HelpEntry("V",              "help_camera"),
            new HelpEntry("WASD",           "help_place"),
            new HelpEntry("ENTER",          "help_confirm"),
            new HelpEntry("ALT",            "help_cursor"),
            new HelpEntry("TAB",            "help_stats"),

            // Cột phải (11 mục Tuyệt Kỹ & Online & Hệ thống)
            new HelpEntry("F",              "@help_skill_f",     true),
            new HelpEntry("Q / E",          "@help_skill_qe",    true),
            new HelpEntry("1 / 2 / 3",      "@help_skill_123",   true),
            new HelpEntry("SPACE",          "@help_skill_space", true),
            new HelpEntry("G",              "@help_emoji_g",     true),
            new HelpEntry("C",              "help_chat"),
            new HelpEntry("M",              "help_mic"),
            new HelpEntry("N",              "help_speaker"),
            new HelpEntry("R",              "help_rules"),
            new HelpEntry("H",              "help_help"),
            new HelpEntry("ESC",            "help_settings"),
        };

        private static readonly Dictionary<string, string[]> ExtraHelpTranslations = new Dictionary<string, string[]>
        {
            { "help_k_rclick", new[] {
                "CHUỘT PHẢI", "R-CLICK", "CLIC DROIT", "CLIC DER.", "右クリック", "우클릭", "右键"
            }},
            { "help_cancel_skill", new[] {
                "Hủy đặt Tuyệt Kỹ trên bàn", "Cancel skill placement", "Annuler le placement", "Cancelar colocación", "スキル配置をキャンセル", "스킬 배치 취소", "取消放置绝技"
            }},
            { "help_skill_f", new[] {
                "Dùng Tuyệt Kỹ / Phanh Từ Trường", "Use Skill / Magnetic Brake", "Utiliser Compétence / Frein", "Usar Habilidad / Freno", "スキル発動 / 電磁ブレーキ", "스킬 발동 / 자기장 브레이크", "发动绝技 / 电磁急停"
            }},
            { "help_skill_qe", new[] {
                "Xoay góc Tường Băng Hàn Băng", "Rotate Jagged Ice Wall", "Pivoter le Mur de Glace", "Girar Muro de Hielo", "氷壁の角度を回転", "얼음벽 각도 회전", "旋转寒冰墙角度"
            }},
            { "help_skill_123", new[] {
                "Chọn lá bài Tuyệt Kỹ đầu mỗi ván", "Select Skill Card each rack", "Choisir carte à chaque manche", "Elegir carta cada partida", "毎ラックのカード選択", "매 세트 스킬 카드 선택", "每局初选择绝技卡牌"
            }},
            { "help_skill_space", new[] {
                "Khóa lá bài / Bỏ qua bày bẫy", "Lock card / Skip trap phase", "Verrouiller / Passer piège", "Fijar carta / Omitir trampa", "カード確定 / 罠スキップ", "카드 확정 / 함정 건너뛰기", "锁定卡牌 / 跳过设伏"
            }},
            { "help_emoji_g", new[] {
                "Mở khay biểu cảm (Emoji 1-9)", "Open Emoji tray (1-9)", "Ouvrir les Émojis (1-9)", "Abrir Emojis (1-9)", "エモートを開く (1-9)", "이모티콘 열기 (1-9)", "打开表情盘 (1-9)"
            }},
        };

        private const int RowsPerColumn = 11;
        private const float ModalWidth = 820f;
        private const float ModalHeight = 550f;
        private const float ModalSlantRatio = 0.14f; // Độ dốc cạnh xiên hình bình hành (dx / dy)
        private const float ScrollCenterY = 6f;
        private const float ViewHeight = 352f;
        private const float ColumnWidth = 324f;
        private const float ColumnGap = 14f;
        private const float RowHeight = 42f;
        private const float KeySlotWidth = 116f;
        private const int LabelFontSize = 17;
        private const int KeyFontSize = 15;
        private const float SlantRatio = 0.18f;

        private static readonly Color NeonCyan = new Color(0.10f, 0.82f, 1f, 1f);
        private static readonly Color KeyFaceColor = new Color(0.10f, 0.20f, 0.34f, 1f);
        private static readonly Color KeyGlossColor = new Color(0.55f, 0.90f, 1f, 0.16f);
        private static readonly Color KeyShadowColor = new Color(0f, 0.02f, 0.06f, 0.65f);
        private static readonly Color KeyTextColor = new Color(0.82f, 0.97f, 1f, 1f);
        private static readonly Color LabelColor = new Color(0.90f, 0.95f, 1f, 1f);
        private static readonly Color RowBgColor = new Color(0.07f, 0.13f, 0.23f, 0.92f);

        // Màu nhấn vàng hổ phách cho nhóm phím Tuyệt Kỹ & Emoji
        private static readonly Color AmberEdge = new Color(1f, 0.78f, 0.24f, 1f);
        private static readonly Color AmberFace = new Color(0.32f, 0.18f, 0.05f, 1f);
        private static readonly Color AmberRowBg = new Color(0.18f, 0.11f, 0.05f, 0.92f);
        private static readonly Color AmberText = new Color(1f, 0.92f, 0.65f, 1f);

        private struct RowItem
        {
            public RectTransform Rect;
            public int Col;
            public int RowIdx;
        }

        private readonly List<RowItem> rowItems = new List<RowItem>();
        private RectTransform scrollRoot;
        private RectTransform rowsRoot;
        private ScrollRect scrollRect;

        private void Awake()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Hide);
            }

            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
            LocalizationManager.OnLanguageChanged += RefreshLocalizedTexts;

            RefreshLocalizedTexts();
        }

        private static string ResolveToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return "";
            if (token.StartsWith("@"))
            {
                string key = token.Substring(1);
                if (ExtraHelpTranslations.TryGetValue(key, out var arr))
                {
                    int idx = Mathf.Clamp(LocalizationManager.CurrentLanguageIndex, 0, arr.Length - 1);
                    return arr[idx];
                }
                return LocalizationManager.Get(key);
            }
            return LocalizationManager.Get(token);
        }

        private void RefreshLocalizedTexts()
        {
            BuildRows();

            if (modalRoot != null)
            {
                Transform title = modalRoot.transform.Find("Title");
                if (title != null && title.GetComponent<Text>() != null)
                    title.GetComponent<Text>().text = LocalizationManager.Get("help_title");
            }

            if (closeButton != null)
            {
                Text t = closeButton.transform.Find("Label")?.GetComponent<Text>() ?? closeButton.GetComponentInChildren<Text>();
                if (t != null) t.text = LocalizationManager.Get("rules_close_btn");
            }
        }

        // ------------------------------------------------------------------ Dựng danh sách phím trong ScrollRect

        private void BuildRows()
        {
            if (modalRoot == null) return;

            if (helpContentText != null) helpContentText.gameObject.SetActive(false);

            EnsureScrollViewBuilt();

            rowItems.Clear();
            for (int i = rowsRoot.childCount - 1; i >= 0; i--)
                Destroy(rowsRoot.GetChild(i).gameObject);

            Font font = helpContentText != null ? helpContentText.font : null;
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            float contentHeight = RowsPerColumn * RowHeight + 8f;
            rowsRoot.sizeDelta = new Vector2(ColumnWidth * 2f + ColumnGap, contentHeight);

            for (int i = 0; i < Entries.Length; i++)
            {
                int col = i < RowsPerColumn ? 0 : 1;
                int rowIdx = col == 0 ? i : i - RowsPerColumn;

                string keyText = Entries[i].KeyLabelOrToken.StartsWith("@")
                    ? ResolveToken(Entries[i].KeyLabelOrToken)
                    : Entries[i].KeyLabelOrToken;
                string label = ResolveToken(Entries[i].DescToken);

                CreateRow(col, rowIdx, keyText, label, Entries[i].IsSkillOrHighlight, font);
            }

            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 1f;
            }
            UpdateSlantedRowPositions();
        }

        private void ApplyModalParallelogramGeometry()
        {
            if (modalRoot == null) return;
            RectTransform modalRt = modalRoot.GetComponent<RectTransform>();
            if (modalRt != null)
            {
                modalRt.sizeDelta = new Vector2(ModalWidth, ModalHeight);
            }

            float modalCut = Mathf.Round(ModalHeight * ModalSlantRatio);
            Transform cardTr = modalRoot.transform.Find("Card");
            if (cardTr != null && cardTr.TryGetComponent<SkewedPanelGraphic>(out var cardSkew))
            {
                cardSkew.SetInsets(0f, modalCut, modalCut, 0f);
            }

            Transform frameTr = modalRoot.transform.Find("Frame");
            if (frameTr != null && frameTr.TryGetComponent<BorderProgressGraphic>(out var frameBorder))
            {
                frameBorder.SetInsets(0f, modalCut, modalCut, 0f);
            }

            Transform accentTr = modalRoot.transform.Find("AccentBottom");
            if (accentTr != null && accentTr.TryGetComponent<SkewedPanelGraphic>(out var accentSkew))
            {
                float t = 4f / ModalHeight;
                accentSkew.SetInsets(Mathf.Lerp(modalCut, 0f, t), Mathf.Lerp(0f, modalCut, t), modalCut, 0f);
            }

            Transform titleTr = modalRoot.transform.Find("Title");
            if (titleTr != null && titleTr.TryGetComponent<RectTransform>(out var titleRt))
            {
                float ty = 222f;
                titleRt.anchoredPosition = new Vector2(-ty * ModalSlantRatio, ty);
            }

            if (closeButton != null && closeButton.TryGetComponent<RectTransform>(out var closeRt))
            {
                float cy = -212f;
                closeRt.anchoredPosition = new Vector2(-cy * ModalSlantRatio, cy);
            }
        }

        private void EnsureScrollViewBuilt()
        {
            ApplyModalParallelogramGeometry();
            if (scrollRoot != null && rowsRoot != null) return;

            float colsWidth = ColumnWidth * 2f + ColumnGap;
            // Mở rộng bề ngang Viewport để không cắt mất 2 góc xéo trên-trái và dưới-phải khi các thẻ đổ nghiêng
            float slantMarginX = ViewHeight * ModalSlantRatio + 44f;
            float viewWidth = colsWidth + slantMarginX;

            var svGo = new GameObject("HelpScrollView", typeof(RectTransform), typeof(ScrollRect));
            svGo.layer = modalRoot.layer;
            svGo.transform.SetParent(modalRoot.transform, false);
            scrollRoot = svGo.GetComponent<RectTransform>();
            scrollRoot.anchorMin = scrollRoot.anchorMax = new Vector2(0.5f, 0.5f);
            scrollRoot.pivot = new Vector2(0.5f, 0.5f);
            scrollRoot.sizeDelta = new Vector2(viewWidth, ViewHeight);
            scrollRoot.anchoredPosition = new Vector2(0f, ScrollCenterY);

            // Nền lót hình bình hành mờ bên dưới vùng danh sách phím
            var vpBgGo = new GameObject("SlantedViewportBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            vpBgGo.layer = modalRoot.layer;
            vpBgGo.transform.SetParent(scrollRoot, false);
            var vpBgRt = vpBgGo.GetComponent<RectTransform>();
            vpBgRt.anchorMin = vpBgRt.anchorMax = new Vector2(0.5f, 0.5f);
            vpBgRt.pivot = new Vector2(0.5f, 0.5f);
            float vpCut = Mathf.Round((ViewHeight + 8f) * ModalSlantRatio);
            vpBgRt.sizeDelta = new Vector2(colsWidth + 36f + vpCut, ViewHeight + 8f);
            vpBgRt.anchoredPosition = new Vector2(-ScrollCenterY * ModalSlantRatio, 0f);
            var vpBgSkew = vpBgGo.GetComponent<SkewedPanelGraphic>();
            vpBgSkew.SetInsets(0f, vpCut, vpCut, 0f);
            vpBgSkew.SetBottomDarken(0.75f);
            vpBgSkew.color = new Color(0.03f, 0.06f, 0.12f, 0.42f);
            vpBgSkew.raycastTarget = false;

            // Viewport có RectMask2D cắt gọn đỉnh & đáy + Image trong suốt nhận sự kiện lăn chuột
            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            vpGo.layer = modalRoot.layer;
            vpGo.transform.SetParent(scrollRoot, false);
            var vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = new Vector2(0f, 0f);
            vpRt.anchorMax = new Vector2(1f, 1f);
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            var vpImg = vpGo.GetComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.005f);
            vpImg.raycastTarget = true;

            // Content chứa các dòng phím
            var contentGo = new GameObject("HelpRows", typeof(RectTransform));
            contentGo.layer = modalRoot.layer;
            contentGo.transform.SetParent(vpRt, false);
            rowsRoot = contentGo.GetComponent<RectTransform>();
            rowsRoot.anchorMin = new Vector2(0.5f, 1f);
            rowsRoot.anchorMax = new Vector2(0.5f, 1f);
            rowsRoot.pivot = new Vector2(0.5f, 1f);
            rowsRoot.anchoredPosition = Vector2.zero;
            rowsRoot.sizeDelta = new Vector2(colsWidth, RowsPerColumn * RowHeight);

            // Thanh cuộn xéo (Slanted Scrollbar) nghiêng song song theo cạnh phải của khung hình bình hành
            float angleRad = Mathf.Atan(ModalSlantRatio);
            float angleDeg = angleRad * Mathf.Rad2Deg;
            float slantedLength = ViewHeight / Mathf.Cos(angleRad);
            float sbCenterX = (colsWidth * 0.5f) + 6f - (ScrollCenterY * ModalSlantRatio);

            var sbGo = new GameObject("ScrollbarVertical", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline), typeof(Scrollbar));
            sbGo.layer = modalRoot.layer;
            sbGo.transform.SetParent(scrollRoot, false);
            var sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = sbRt.anchorMax = new Vector2(0.5f, 0.5f);
            sbRt.pivot = new Vector2(0.5f, 0.5f);
            sbRt.anchoredPosition = new Vector2(sbCenterX, 0f);
            sbRt.sizeDelta = new Vector2(12f, slantedLength);
            sbRt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            var sbTrack = sbGo.GetComponent<Image>();
            sbTrack.color = new Color(0.04f, 0.09f, 0.17f, 0.95f);
            var sbOutline = sbGo.GetComponent<Outline>();
            sbOutline.effectColor = new Color(0.12f, 0.78f, 1f, 0.45f);
            sbOutline.effectDistance = new Vector2(1f, -1f);

            var slideArea = new GameObject("SlidingArea", typeof(RectTransform));
            slideArea.layer = modalRoot.layer;
            slideArea.transform.SetParent(sbRt, false);
            var saRt = slideArea.GetComponent<RectTransform>();
            saRt.anchorMin = Vector2.zero;
            saRt.anchorMax = Vector2.one;
            saRt.offsetMin = new Vector2(2f, 2f);
            saRt.offsetMax = new Vector2(-2f, -2f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            handleGo.layer = modalRoot.layer;
            handleGo.transform.SetParent(saRt, false);
            var hRt = handleGo.GetComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero;
            hRt.anchorMax = Vector2.one;
            hRt.offsetMin = Vector2.zero;
            hRt.offsetMax = Vector2.zero;
            var hImg = handleGo.GetComponent<Image>();
            hImg.color = new Color(0.16f, 0.86f, 1f, 0.94f);
            var hOutline = handleGo.GetComponent<Outline>();
            hOutline.effectColor = new Color(0.75f, 0.98f, 1f, 0.70f);
            hOutline.effectDistance = new Vector2(1f, -1f);

            var sb = sbGo.GetComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = hRt;
            sb.targetGraphic = hImg;

            scrollRect = svGo.GetComponent<ScrollRect>();
            scrollRect.viewport = vpRt;
            scrollRect.content = rowsRoot;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 32f;
            scrollRect.verticalScrollbar = sb;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scrollRect.onValueChanged.AddListener(_ => UpdateSlantedRowPositions());
        }

        private void LateUpdate()
        {
            if (modalRoot != null && modalRoot.activeInHierarchy && rowItems.Count > 0)
            {
                UpdateSlantedRowPositions();
            }
        }

        /// <summary>
        /// Dịch chuyển bậc thang tọa độ X của từng hàng thẻ theo đúng độ dốc hình bình hành của khung HelpModal
        /// dựa trên vị trí Y hiện tại của hàng đó trong Viewport (kể cả khi đang lăn chuột / kéo thanh cuộn).
        /// </summary>
        private void UpdateSlantedRowPositions()
        {
            if (rowsRoot == null || rowItems.Count == 0) return;

            float scrollY = rowsRoot.anchoredPosition.y;
            float topModalY = ScrollCenterY + ViewHeight * 0.5f;
            const float leftShiftForScrollbar = -8f;

            for (int i = 0; i < rowItems.Count; i++)
            {
                RowItem item = rowItems[i];
                if (item.Rect == null) continue;

                float rowLocalY = -item.RowIdx * RowHeight - 2f;
                float rowCenterInContent = rowLocalY - (RowHeight - 4f) * 0.5f;
                float yInModal = topModalY + scrollY + rowCenterInContent;

                float slantShiftX = -yInModal * ModalSlantRatio;
                float baseX = item.Col * (ColumnWidth + ColumnGap) + leftShiftForScrollbar;
                item.Rect.anchoredPosition = new Vector2(baseX + slantShiftX, rowLocalY);
            }
        }

        private void CreateRow(int col, int rowIdx, string keyText, string label, bool highlight, Font font)
        {
            var row = new GameObject("Row", typeof(RectTransform));
            row.layer = modalRoot.layer;
            row.transform.SetParent(rowsRoot, false);
            var rt = row.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(ColumnWidth, RowHeight - 4f);
            rt.anchoredPosition = new Vector2(col * (ColumnWidth + ColumnGap), -rowIdx * RowHeight - 2f);
            rowItems.Add(new RowItem { Rect = rt, Col = col, RowIdx = rowIdx });

            Color bgCol = highlight ? AmberRowBg : RowBgColor;
            Color accentCol = highlight ? AmberEdge : NeonCyan;
            Color txtCol = highlight ? AmberText : LabelColor;

            Vector2 rowSize = rt.sizeDelta;
            // Dùng hệ số nghiêng của khung ngoài cho thẻ Row để mép trái/phải của các hàng xếp thẳng tắp theo đường chéo
            MakeSkew(row.transform, "Bg", Vector2.zero, rowSize, bgCol, 0.65f, ModalSlantRatio / SlantRatio);
            MakeSkew(row.transform, "Line", new Vector2(0f, -(rowSize.y * 0.5f) + 1f), new Vector2(rowSize.x, 2f),
                new Color(accentCol.r, accentCol.g, accentCol.b, 0.50f), 1f, 0.5f);

            float keyW = Mathf.Clamp(34f + keyText.Length * 11f, 56f, KeySlotWidth - 6f);
            CreateKeycap(row.transform, keyText, keyW, highlight, font, new Vector2(KeySlotWidth * 0.5f + 4f, 0f));

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.layer = modalRoot.layer;
            labelGo.transform.SetParent(row.transform, false);
            var lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.offsetMin = new Vector2(KeySlotWidth + 10f, 0f);
            lrt.offsetMax = new Vector2(-10f, 0f);
            var txt = labelGo.GetComponent<Text>();
            txt.font = font;
            txt.text = label;
            txt.fontSize = LabelFontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = txtCol;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 11;
            txt.resizeTextMaxSize = LabelFontSize;
            txt.raycastTarget = false;
        }

        private void CreateKeycap(Transform parent, string text, float width, bool highlight, Font font, Vector2 centerPos)
        {
            const float h = 36f;
            var root = new GameObject("Keycap", typeof(RectTransform));
            root.layer = modalRoot.layer;
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, h + 6f);
            rt.anchoredPosition = centerPos;

            Color edgeCol = highlight ? AmberEdge : NeonCyan;
            Color faceCol = highlight ? AmberFace : KeyFaceColor;
            Color lipCol = highlight ? new Color(1f, 0.92f, 0.55f, 0.9f) : new Color(0.55f, 0.95f, 1f, 0.9f);
            Color keyTxtCol = highlight ? new Color(1f, 0.95f, 0.72f, 1f) : KeyTextColor;

            MakeSkew(root.transform, "Shadow", new Vector2(0f, -3f), new Vector2(width + 2f, h), KeyShadowColor, 1f);
            MakeSkew(root.transform, "Edge", new Vector2(0f, 0f), new Vector2(width, h), edgeCol, 0.55f);
            MakeSkew(root.transform, "Lip", new Vector2(0f, -(h * 0.5f) + 2f), new Vector2(width - 6f, 3.5f), lipCol, 1f);

            Vector2 faceSize = new Vector2(width - 5f, h - 7f);
            Vector2 facePos = new Vector2(0f, 2f);
            MakeSkew(root.transform, "Face", facePos, faceSize, faceCol, 0.55f);
            MakeSkew(root.transform, "Gloss", new Vector2(0f, facePos.y + faceSize.y * 0.24f),
                new Vector2(faceSize.x - 8f, faceSize.y * 0.42f), KeyGlossColor, 0.2f);

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            tgo.layer = modalRoot.layer;
            tgo.transform.SetParent(root.transform, false);
            var trt = tgo.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(width - 10f, faceSize.y);
            trt.anchoredPosition = facePos;
            var t = tgo.GetComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = KeyFontSize;
            t.fontStyle = FontStyle.Bold;
            t.color = keyTxtCol;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 10;
            t.resizeTextMaxSize = KeyFontSize;
            t.raycastTarget = false;

            var glow = tgo.GetComponent<Outline>();
            glow.effectColor = new Color(edgeCol.r, edgeCol.g, edgeCol.b, 0.45f);
            glow.effectDistance = new Vector2(1f, -1f);
        }

        private static SkewedPanelGraphic MakeSkew(Transform parent, string name, Vector2 pos, Vector2 size, Color color,
            float bottomDarken, float slantScale = 1f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewedPanelGraphic));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            var g = go.GetComponent<SkewedPanelGraphic>();
            float inset = Mathf.Round(size.y * SlantRatio * slantScale);
            g.SetInsets(0f, inset, inset, 0f);
            g.SetBottomDarken(bottomDarken);
            g.color = color;
            g.raycastTarget = false;
            return g;
        }

        public void Show()
        {
            if (!HudModalState.TryOpen("help")) return;
            RefreshLocalizedTexts();
            if (modalRoot != null)
            {
                modalRoot.SetActive(true);
            }
        }

        public void Hide()
        {
            HudModalState.Release("help");
            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
            HudModalState.Release("help");
        }

        public void Toggle()
        {
            if (modalRoot != null)
            {
                if (modalRoot.activeSelf) Hide();
                else Show();
            }
        }
    }
}
