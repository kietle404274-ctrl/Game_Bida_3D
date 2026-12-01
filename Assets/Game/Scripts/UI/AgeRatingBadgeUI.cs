using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Core;

namespace Game.Billiards.UI
{
    /// <summary>
    /// Huy hiệu phân loại độ tuổi 12+ chuẩn Bộ TT&amp;TT Việt Nam (Thông tư 24 / NĐ 147) đặt tại góc trên-phải
    /// của Màn hình Khởi động (BootSplashUI) và Sảnh chính (LobbyCanvas).
    /// - Tự động chuyển văn bản Việt / Quốc tế khi người chơi đổi ngôn ngữ.
    /// - Chỉ hiển thị trực quan (raycastTarget = false, blocksRaycasts = false), không chặn chuột hay đè UI khác.
    /// - Tự động ẩn khi vào trận đấu (không gắn vào GameplayCanvas).
    /// </summary>
    public sealed class AgeRatingBadgeUI : MonoBehaviour
    {
        private static Sprite cachedBadgeSprite;

        private Text headlineText;
        private Text sublineText;

        public static AgeRatingBadgeUI AttachToCanvas(Transform canvasRoot)
        {
            if (canvasRoot == null) return null;

            AgeRatingBadgeUI existing = canvasRoot.GetComponentInChildren<AgeRatingBadgeUI>(true);
            if (existing != null)
            {
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                existing.RefreshLocalization();
                return existing;
            }

            GameObject go = new GameObject("AgeRatingBadge12Plus", typeof(RectTransform), typeof(CanvasGroup));
            int uiLayer = LayerMask.NameToLayer("UI");
            go.layer = uiLayer >= 0 ? uiLayer : canvasRoot.gameObject.layer;
            go.transform.SetParent(canvasRoot, false);

            // Đặt trước ModalsRoot / ModalsContainer để các popup cài đặt/chọn chế độ luôn phủ lên trên sạch đẹp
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
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, -22f);
            rt.sizeDelta = new Vector2(468f, 62f);

            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.blocksRaycasts = false;
            cg.interactable = false;

            AgeRatingBadgeUI badge = go.AddComponent<AgeRatingBadgeUI>();
            badge.BuildVisuals();
            badge.RefreshLocalization();
            return badge;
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

        private void BuildVisuals()
        {
            if (headlineText != null) return;

            int uiLayer = gameObject.layer;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. Khung viền hổ phách-vàng mảnh bên ngoài
            GameObject borderGo = new GameObject("BorderFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            borderGo.layer = uiLayer;
            borderGo.transform.SetParent(transform, false);
            Stretch(borderGo.GetComponent<RectTransform>(), 0f);
            Image borderImg = borderGo.GetComponent<Image>();
            borderImg.color = new Color(1f, 0.70f, 0.14f, 0.78f);
            borderImg.raycastTarget = false;

            // 2. Nền kính tối mờ Dark Navy
            GameObject bgGo = new GameObject("GlassBody", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.layer = uiLayer;
            bgGo.transform.SetParent(borderGo.transform, false);
            Stretch(bgGo.GetComponent<RectTransform>(), 1.8f);
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.04f, 0.07f, 0.13f, 0.90f);
            bgImg.raycastTarget = false;

            // 3. Biểu tượng vuông bo góc 12+ bên trái
            EnsureBadgeSpriteLoaded();
            GameObject iconGo = new GameObject("Badge12Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGo.layer = uiLayer;
            iconGo.transform.SetParent(bgGo.transform, false);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(8f, 0f);
            iconRt.sizeDelta = new Vector2(46f, 46f);

            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = cachedBadgeSprite;
            iconImg.preserveAspect = true;
            iconImg.color = cachedBadgeSprite != null ? Color.white : new Color(0.98f, 0.55f, 0.06f, 1f);
            iconImg.raycastTarget = false;

            // Fallback chữ "12+" nếu sprite chưa nạp kịp
            if (cachedBadgeSprite == null)
            {
                GameObject fbGo = new GameObject("Fallback12Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                fbGo.layer = uiLayer;
                fbGo.transform.SetParent(iconGo.transform, false);
                Stretch(fbGo.GetComponent<RectTransform>(), 0f);
                Text fb = fbGo.GetComponent<Text>();
                fb.font = font;
                fb.fontSize = 18;
                fb.fontStyle = FontStyle.Bold;
                fb.alignment = TextAnchor.MiddleCenter;
                fb.color = Color.white;
                fb.text = "12+";
                fb.raycastTarget = false;
            }

            // 4. Dòng tiêu đề trên (Vàng kem đậm)
            GameObject hGo = new GameObject("Headline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            hGo.layer = uiLayer;
            hGo.transform.SetParent(bgGo.transform, false);
            RectTransform hRt = hGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 0.5f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.offsetMin = new Vector2(62f, 0f);
            hRt.offsetMax = new Vector2(-10f, -4f);

            headlineText = hGo.GetComponent<Text>();
            headlineText.font = font;
            headlineText.fontSize = 13;
            headlineText.fontStyle = FontStyle.Bold;
            headlineText.alignment = TextAnchor.LowerLeft;
            headlineText.color = new Color(1f, 0.82f, 0.30f, 1f);
            headlineText.horizontalOverflow = HorizontalWrapMode.Overflow;
            headlineText.verticalOverflow = VerticalWrapMode.Overflow;
            headlineText.raycastTarget = false;

            // 5. Dòng khuyến cáo 180 phút bên dưới
            GameObject sGo = new GameObject("Subline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            sGo.layer = uiLayer;
            sGo.transform.SetParent(bgGo.transform, false);
            RectTransform sRt = sGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.offsetMin = new Vector2(62f, 5f);
            sRt.offsetMax = new Vector2(-10f, 0f);

            sublineText = sGo.GetComponent<Text>();
            sublineText.font = font;
            sublineText.fontSize = 12;
            sublineText.fontStyle = FontStyle.Normal;
            sublineText.alignment = TextAnchor.UpperLeft;
            sublineText.color = new Color(0.88f, 0.93f, 0.99f, 0.96f);
            sublineText.horizontalOverflow = HorizontalWrapMode.Overflow;
            sublineText.verticalOverflow = VerticalWrapMode.Overflow;
            sublineText.raycastTarget = false;
        }

        public void RefreshLocalization()
        {
            if (headlineText == null || sublineText == null) return;

            headlineText.text = LocalizationManager.Get("age_12_headline", "SUITABLE FOR AGES 12+ (ONLINE INTERACTIONS)");
            sublineText.text = LocalizationManager.Get("age_12_subline", "Includes online multiplayer & voice chat • Take regular breaks");
        }

        private static void EnsureBadgeSpriteLoaded()
        {
            if (cachedBadgeSprite != null) return;
            Texture2D tex = Resources.Load<Texture2D>("Boot/age_badge_12plus");
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                cachedBadgeSprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
