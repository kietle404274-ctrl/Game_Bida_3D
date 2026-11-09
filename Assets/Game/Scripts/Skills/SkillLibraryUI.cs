using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Core;

namespace Game.Billiards.Skills
{
    /// <summary>
    /// Thư viện 12 lá bài Tuyệt Kỹ: lưới 6 x 2 có bộ lọc theo thời điểm dùng, click lá bài để phóng to đọc chi tiết.
    /// Phím mũi tên / nút &lt; &gt; chuyển lá, ESC hoặc click ra ngoài để đóng lá phóng to.
    /// Hỗ trợ đa ngôn ngữ 7 thứ tiếng (VI, EN, FR, ES, JA, KO, ZH).
    /// </summary>
    public class SkillLibraryUI : MonoBehaviour
    {
        private enum Filter { All, OwnTurn, EndOfTurn }

        private RectTransform root;
        private RectTransform gridRoot;
        private RectTransform zoomRoot;
        private Image zoomCard;
        private Text titleText;
        private Text subText;
        private Text zoomCaption;
        private Button closeButton;
        private readonly List<GameObject> cardButtons = new List<GameObject>();
        private readonly List<SkillId> visibleIds = new List<SkillId>();
        private readonly Dictionary<Filter, Button> tabButtons = new Dictionary<Filter, Button>();
        private Filter currentFilter = Filter.All;
        private int zoomIndex = -1;

        public static bool IsOpen { get; private set; }

        public static SkillLibraryUI Open(Transform canvasParent)
        {
            if (canvasParent == null) canvasParent = SkillUiKit.FindRootCanvas();
            if (canvasParent == null) return null;
            var rt = SkillUiKit.NewOverlayRoot("SkillLibraryOverlay", canvasParent, 900);
            var ui = rt.gameObject.AddComponent<SkillLibraryUI>();
            ui.root = rt;
            ui.Build();
            IsOpen = true;
            return ui;
        }

        private void Awake()
        {
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
            LocalizationManager.OnLanguageChanged += RefreshLocalizedTexts;
        }

        private void OnDestroy()
        {
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
            IsOpen = false;
        }

        private string GetTabLabel(Filter f)
        {
            switch (f)
            {
                case Filter.OwnTurn: return SkillLocalization.Get("lib_tab_own");
                case Filter.EndOfTurn: return SkillLocalization.Get("lib_tab_trap");
                default: return SkillLocalization.Get("lib_tab_all");
            }
        }

        private void RefreshLocalizedTexts()
        {
            if (titleText != null) titleText.text = SkillLocalization.Get("lib_title");
            if (subText != null) subText.text = SkillLocalization.Get("lib_sub");
            if (zoomCaption != null) zoomCaption.text = SkillLocalization.Get("lib_zoom_hint");
            if (closeButton != null)
            {
                var lbl = closeButton.transform.Find("Label")?.GetComponent<Text>();
                if (lbl != null) lbl.text = SkillLocalization.Get("lib_close");
            }
            foreach (var kv in tabButtons)
            {
                SkillUiKit.SetButtonSelected(kv.Value, kv.Key == currentFilter, GetTabLabel(kv.Key));
            }
            if (zoomIndex >= 0 && zoomIndex < visibleIds.Count && zoomCard != null)
            {
                SkillLocalization.AttachOrUpdateCardOverlay(zoomCard, visibleIds[zoomIndex]);
            }
        }

        private void Build()
        {
            var dim = SkillUiKit.NewImage("Dim", root, new Color(0.03f, 0.02f, 0.01f, 0.86f), null, true);
            SkillUiKit.Stretch(dim.rectTransform);

            var panel = SkillUiKit.NewImage("Panel", root, SkillUiKit.DarkBrown, null, true);
            SkillUiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 740f));
            SkillUiKit.AddFrame(panel, SkillUiKit.Amber, 3f);

            titleText = SkillUiKit.NewText("Title", panel.transform, SkillLocalization.Get("lib_title"), 28, SkillUiKit.Cream);
            SkillUiKit.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(1000f, 40f));

            subText = SkillUiKit.NewText("Sub", panel.transform, SkillLocalization.Get("lib_sub"), 15, SkillUiKit.AmberBright, FontStyle.Normal);
            SkillUiKit.Place(subText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -68f), new Vector2(1000f, 24f));

            // Bộ lọc
            AddTab(panel.transform, Filter.All, -250f);
            AddTab(panel.transform, Filter.OwnTurn, 0f);
            AddTab(panel.transform, Filter.EndOfTurn, 250f);

            gridRoot = SkillUiKit.NewRect("Grid", panel.transform);
            SkillUiKit.Place(gridRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(1120f, 540f));

            closeButton = SkillUiKit.NewButton("BtnClose", panel.transform, SkillLocalization.Get("lib_close"),
                new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(220f, 44f),
                new Color(0.36f, 0.08f, 0.09f, 1f), new Color(1f, 0.45f, 0.42f, 1f), Close, 17);

            BuildZoomLayer();
            ApplyFilter(Filter.All);
        }

        private void AddTab(Transform parent, Filter f, float x)
        {
            string label = GetTabLabel(f);
            var btn = SkillUiKit.NewButton("Tab_" + f, parent, label, new Vector2(0.5f, 1f), new Vector2(x, -108f), new Vector2(236f, 36f),
                new Color(0.18f, 0.09f, 0.04f, 1f), SkillUiKit.Amber, () => ApplyFilter(f), 14);
            tabButtons[f] = btn;
        }

        private void ApplyFilter(Filter f)
        {
            currentFilter = f;
            foreach (var kv in tabButtons)
            {
                SkillUiKit.SetButtonSelected(kv.Value, kv.Key == f, GetTabLabel(kv.Key));
            }

            foreach (var go in cardButtons) if (go != null) Destroy(go);
            cardButtons.Clear();
            visibleIds.Clear();

            foreach (var def in SkillDefinitions.All)
            {
                if (f == Filter.OwnTurn && !def.CanUseOwnTurn) continue;
                if (f == Filter.EndOfTurn && !def.CanUseEndOfTurn) continue;
                visibleIds.Add(def.Id);
            }

            const float cw = 166f, ch = 239f, gx = 16f, gy = 22f;
            const int cols = 6;
            int rows = Mathf.CeilToInt(visibleIds.Count / (float)cols);
            float totalH = rows * ch + (rows - 1) * gy;
            for (int i = 0; i < visibleIds.Count; i++)
            {
                int r = i / cols, c = i % cols;
                int countInRow = Mathf.Min(cols, visibleIds.Count - r * cols);
                float rowW = countInRow * cw + (countInRow - 1) * gx;
                float x = -rowW * 0.5f + cw * 0.5f + c * (cw + gx);
                float y = totalH * 0.5f - ch * 0.5f - r * (ch + gy);

                int captured = i;
                SkillId skillId = visibleIds[i];
                var img = SkillUiKit.NewImage("Card_" + (int)skillId, gridRoot, Color.white, SkillDefinitions.CardSprite(skillId), true);
                SkillUiKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(cw, ch));
                SkillLocalization.AttachOrUpdateCardOverlay(img, skillId);

                var btn = img.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                img.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();
                btn.onClick.AddListener(() => OpenZoom(captured));
                img.gameObject.AddComponent<SkillHoverScale>().hoverScale = 1.07f;
                cardButtons.Add(img.gameObject);
            }
        }

        private void BuildZoomLayer()
        {
            zoomRoot = SkillUiKit.NewRect("Zoom", root);
            SkillUiKit.Stretch(zoomRoot);
            var dim = SkillUiKit.NewImage("ZoomDim", zoomRoot, new Color(0.02f, 0.01f, 0.01f, 0.84f), null, true);
            SkillUiKit.Stretch(dim.rectTransform);
            var dimBtn = dim.gameObject.AddComponent<Button>();
            dimBtn.transition = Selectable.Transition.None;
            dim.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();
            dimBtn.onClick.AddListener(CloseZoom);

            zoomCard = SkillUiKit.NewImage("ZoomCard", zoomRoot, Color.white, null, true);
            SkillUiKit.Place(zoomCard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(430f, 618f));

            zoomCaption = SkillUiKit.NewText("ZoomHint", zoomRoot, SkillLocalization.Get("lib_zoom_hint"), 15, SkillUiKit.AmberBright, FontStyle.Normal);
            SkillUiKit.Place(zoomCaption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(960f, 28f));

            var btnPrev = SkillUiKit.NewButton("BtnPrev", zoomRoot, "<", new Vector2(0.5f, 0.5f), new Vector2(-310f, 12f), new Vector2(74f, 64f),
                new Color(0.18f, 0.09f, 0.04f, 1f), SkillUiKit.Amber, () => StepZoom(-1), 34);
            btnPrev.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();
            var btnNext = SkillUiKit.NewButton("BtnNext", zoomRoot, ">", new Vector2(0.5f, 0.5f), new Vector2(310f, 12f), new Vector2(74f, 64f),
                new Color(0.18f, 0.09f, 0.04f, 1f), SkillUiKit.Amber, () => StepZoom(1), 34);
            btnNext.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();

            zoomRoot.gameObject.SetActive(false);
        }

        private void OpenZoom(int index)
        {
            if (index < 0 || index >= visibleIds.Count) return;
            zoomIndex = index;
            SkillId skillId = visibleIds[index];
            zoomCard.sprite = SkillDefinitions.CardSprite(skillId);
            zoomCard.preserveAspect = true;
            SkillLocalization.AttachOrUpdateCardOverlay(zoomCard, skillId);
            zoomRoot.gameObject.SetActive(true);
            zoomRoot.SetAsLastSibling();
            zoomCard.rectTransform.localScale = Vector3.one * 0.6f;
            SkillAudio.PlayCardSelectFlip(1.02f);
        }

        private void StepZoom(int dir)
        {
            if (visibleIds.Count == 0) return;
            OpenZoom((zoomIndex + dir + visibleIds.Count) % visibleIds.Count);
        }

        private void CloseZoom()
        {
            zoomIndex = -1;
            if (zoomRoot != null) zoomRoot.gameObject.SetActive(false);
        }

        public void Close()
        {
            if (root != null) Destroy(root.gameObject);
        }

        private void Update()
        {
            if (zoomRoot != null && zoomRoot.gameObject.activeSelf)
            {
                zoomCard.rectTransform.localScale = Vector3.Lerp(zoomCard.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
                if (UnityEngine.Input.GetKeyDown(KeyCode.Escape)) CloseZoom();
                else if (UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow)) StepZoom(-1);
                else if (UnityEngine.Input.GetKeyDown(KeyCode.RightArrow)) StepZoom(1);
            }
            else if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }
    }
}
