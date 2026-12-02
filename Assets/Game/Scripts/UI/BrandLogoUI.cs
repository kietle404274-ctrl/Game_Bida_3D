using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Core;

namespace Game.Billiards.UI
{
    /// <summary>
    /// Hiển thị Logo thương hiệu "CƠ THỦ - ĐẠI CHIẾN" (Mẫu Cơ 2A 3D Chân Thực, không khung chữ phụ đề phía dưới):
    /// - Tiếng Việt: "CƠ THỦ" (Băng Lam Chrome) + 2 cây cơ gỗ Cẩm Lai/Maple 3D chéo Bi số 8 + "ĐẠI CHIẾN" (Lửa Hoàng Kim)
    ///   kèm 2 thanh gạch chân đối xứng cân đối tuyệt đối hai bên.
    /// - Đa ngôn ngữ Quốc tế: Tự động chuyển sang bản "CUE - CLASH 3D" đồng bộ Mẫu Cơ 2A (không phụ đề dưới).
    /// - Chỉ hiển thị trực quan (raycastTarget = false, blocksRaycasts = false), không chặn chuột.
    /// </summary>
    public class BrandLogoUI : MonoBehaviour
    {
        private const float NativeWidth = 1280f;
        private const float NativeHeight = 236f;

        private static Sprite cachedViSprite;
        private static Sprite cachedIntlSprite;

        private Image logoImage;
        private Image coreAuraImage;
        private RectTransform coreAuraRt;
        private float animSeed;

        public static BrandLogoUI Create(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
        {
            if (parent == null) return null;

            GameObject go = new GameObject("BrandLogo", typeof(RectTransform), typeof(CanvasGroup));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;

            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            BrandLogoUI ui = go.AddComponent<BrandLogoUI>();
            ui.BuildHierarchy();
            ui.RefreshLocalization();
            return ui;
        }

        /// <summary>
        /// Nâng cấp trực tiếp HeaderPanel ở Sảnh chờ (LobbyCanvas) sang Logo Mẫu Cơ 2A 3D Chân Thực (không phụ đề dưới).
        /// </summary>
        public static BrandLogoUI AttachToLobbyHeader(Transform headerPanel)
        {
            if (headerPanel == null) return null;

            Transform oldTitle = headerPanel.Find("TitleText");
            if (oldTitle != null && oldTitle.gameObject.activeSelf) oldTitle.gameObject.SetActive(false);

            Transform oldSub = headerPanel.Find("SubTitleText");
            if (oldSub != null && oldSub.gameObject.activeSelf) oldSub.gameObject.SetActive(false);

            if (headerPanel is RectTransform headerRt)
            {
                headerRt.anchorMin = new Vector2(0f, 1f);
                headerRt.anchorMax = new Vector2(0f, 1f);
                headerRt.pivot = new Vector2(0f, 1f);
                headerRt.offsetMin = Vector2.zero;
                headerRt.offsetMax = Vector2.zero;
                headerRt.anchoredPosition = new Vector2(46f, -20f);
                headerRt.sizeDelta = new Vector2(980f, 186f);
            }

            BrandLogoUI existing = headerPanel.GetComponentInChildren<BrandLogoUI>(true);
            if (existing != null)
            {
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                existing.StretchToParent();
                existing.RefreshLocalization();
                return existing;
            }

            BrandLogoUI created = Create(headerPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 186f));
            if (created != null) created.StretchToParent();
            return created;
        }

        private void StretchToParent()
        {
            RectTransform rt = transform as RectTransform;
            if (rt == null) return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void Awake()
        {
            animSeed = Random.Range(0f, 6.28f);
            if (logoImage == null) BuildHierarchy();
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

        private void BuildHierarchy()
        {
            if (logoImage != null) return;

            EnsureSpritesLoaded();

            // Tái sử dụng lại con đã lưu sẵn trong Scene (tránh nhân đôi LogoArtwork đè Việt + Anh khi Awake chạy!)
            Transform existingAura = null;
            Transform existingLogo = null;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == "ClashCoreAura")
                {
                    if (existingAura == null) existingAura = child;
                    else DestroyExtraChild(child.gameObject);
                }
                else if (child.name == "LogoArtwork")
                {
                    if (existingLogo == null) existingLogo = child;
                    else DestroyExtraChild(child.gameObject);
                }
            }

            // 1. Quầng sáng nhịp thở Hoàng Kim nhẹ phía sau tâm Bi 8 & 2 cây cơ chéo
            GameObject auraGo;
            if (existingAura != null)
            {
                auraGo = existingAura.gameObject;
                auraGo.SetActive(true);
            }
            else
            {
                auraGo = new GameObject("ClashCoreAura", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                auraGo.layer = gameObject.layer;
                auraGo.transform.SetParent(transform, false);
            }
            coreAuraRt = auraGo.GetComponent<RectTransform>();
            coreAuraRt.anchorMin = new Vector2(573f / NativeWidth, 1f - (114f / NativeHeight));
            coreAuraRt.anchorMax = new Vector2(573f / NativeWidth, 1f - (114f / NativeHeight));
            coreAuraRt.pivot = new Vector2(0.5f, 0.5f);
            coreAuraRt.anchoredPosition = Vector2.zero;
            coreAuraRt.sizeDelta = new Vector2(150f, 150f);

            coreAuraImage = auraGo.GetComponent<Image>() ?? auraGo.AddComponent<Image>();
            coreAuraImage.sprite = AvatarLibrary.DotSprite;
            coreAuraImage.color = new Color(1f, 0.80f, 0.32f, 0.14f);
            coreAuraImage.raycastTarget = false;

            // 2. Lớp ảnh Logo 2x Supersampled RGBA (Mẫu Cơ 2A 3D Chân Thực, không phụ đề dưới)
            GameObject imgGo;
            if (existingLogo != null)
            {
                imgGo = existingLogo.gameObject;
                imgGo.SetActive(true);
            }
            else
            {
                imgGo = new GameObject("LogoArtwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                imgGo.layer = gameObject.layer;
                imgGo.transform.SetParent(transform, false);
            }
            RectTransform imgRt = imgGo.GetComponent<RectTransform>();
            imgRt.anchorMin = Vector2.zero;
            imgRt.anchorMax = Vector2.one;
            imgRt.offsetMin = Vector2.zero;
            imgRt.offsetMax = Vector2.zero;

            logoImage = imgGo.GetComponent<Image>() ?? imgGo.AddComponent<Image>();
            logoImage.preserveAspect = true;
            logoImage.raycastTarget = false;
        }

        private static void DestroyExtraChild(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        public void RefreshLocalization()
        {
            if (logoImage == null) BuildHierarchy();
            EnsureSpritesLoaded();

            bool isVi = LocalizationManager.CurrentLanguage == GameLanguage.Vietnamese;
            Sprite targetSprite = isVi ? cachedViSprite : (cachedIntlSprite != null ? cachedIntlSprite : cachedViSprite);
            if (logoImage != null)
            {
                logoImage.sprite = targetSprite;
                logoImage.enabled = targetSprite != null;

                // Ẩn triệt để mọi đối tượng phụ đề cũ nếu còn sót lại
                Transform legacySub = logoImage.transform.Find("IntlSubtitle");
                if (legacySub != null && legacySub.gameObject.activeSelf)
                {
                    legacySub.gameObject.SetActive(false);
                }
            }

            if (coreAuraRt != null)
            {
                float normX = isVi ? (573f / NativeWidth) : (507f / NativeWidth);
                float normY = 1f - (114f / NativeHeight);
                coreAuraRt.anchorMin = new Vector2(normX, normY);
                coreAuraRt.anchorMax = new Vector2(normX, normY);
            }
        }

        private void Update()
        {
            if (coreAuraImage == null || coreAuraRt == null) return;

            float t = Time.unscaledTime * 2.2f + animSeed;
            float wave = 0.5f + 0.5f * Mathf.Sin(t);
            float scale = Mathf.Lerp(0.93f, 1.10f, wave);
            coreAuraRt.localScale = new Vector3(scale, scale, 1f);

            Color softAmber = new Color(1f, 0.84f, 0.42f, 0.09f);
            Color richGold = new Color(1f, 0.76f, 0.24f, 0.18f);
            coreAuraImage.color = Color.Lerp(softAmber, richGold, wave);
        }

        private static void EnsureSpritesLoaded()
        {
            Texture2D viTex = Resources.Load<Texture2D>("Boot/brand_logo_vi");
            if (viTex != null && (cachedViSprite == null || cachedViSprite.texture != viTex || Mathf.Abs(cachedViSprite.rect.height - viTex.height) > 0.5f))
            {
                viTex.wrapMode = TextureWrapMode.Clamp;
                viTex.filterMode = FilterMode.Bilinear;
                cachedViSprite = Sprite.Create(
                    viTex,
                    new Rect(0f, 0f, viTex.width, viTex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }

            Texture2D intlTex = Resources.Load<Texture2D>("Boot/brand_logo_intl");
            if (intlTex != null && (cachedIntlSprite == null || cachedIntlSprite.texture != intlTex || Mathf.Abs(cachedIntlSprite.rect.height - intlTex.height) > 0.5f))
            {
                intlTex.wrapMode = TextureWrapMode.Clamp;
                intlTex.filterMode = FilterMode.Bilinear;
                cachedIntlSprite = Sprite.Create(
                    intlTex,
                    new Rect(0f, 0f, intlTex.width, intlTex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }
        }
    }
}
