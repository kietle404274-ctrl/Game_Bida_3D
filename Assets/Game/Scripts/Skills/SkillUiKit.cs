using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Billiards.Skills
{
    /// <summary>Bộ dựng uGUI dùng chung cho các giao diện Tuyệt Kỹ (thư viện lá bài, rút bài, ô kỹ năng).</summary>
    public static class SkillUiKit
    {
        public static readonly Color Amber = new Color(0.88f, 0.48f, 0.13f, 1f);
        public static readonly Color AmberBright = new Color(0.99f, 0.70f, 0.31f, 1f);
        public static readonly Color DarkBrown = new Color(0.09f, 0.05f, 0.03f, 0.97f);
        public static readonly Color Cream = new Color(1f, 0.93f, 0.78f, 1f);

        private static Font cachedFont;
        private static Sprite roundedRectSprite;
        private static Sprite roundedBorderSprite;

        /// <summary>Số giao diện Tuyệt Kỹ đang cần hiện con trỏ chuột (rút bài, đặt bẫy, thư viện...).</summary>
        public static int CursorRequests;

        /// <summary>Tạo Sprite hình chữ nhật bo góc mềm (9-slice) chống răng cưa cho khung chứa lá bài bên phải.</summary>
        public static Sprite GetRoundedRectSprite()
        {
            if (roundedRectSprite != null) return roundedRectSprite;
            const int size = 64;
            const float radius = 14f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = SignedDistanceRoundedBox(x + 0.5f, y + 0.5f, size, size, radius);
                    float a = Mathf.Clamp01(0.5f - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            int b = Mathf.CeilToInt(radius + 2f);
            roundedRectSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            return roundedRectSprite;
        }

        /// <summary>Tạo Sprite viền bo góc mềm (9-slice) chống răng cưa cho khung chứa lá bài bên phải.</summary>
        public static Sprite GetRoundedBorderSprite()
        {
            if (roundedBorderSprite != null) return roundedBorderSprite;
            const int size = 64;
            const float radius = 14f;
            const float thickness = 2.8f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = SignedDistanceRoundedBox(x + 0.5f, y + 0.5f, size, size, radius);
                    float outerA = Mathf.Clamp01(0.5f - d);
                    float innerA = Mathf.Clamp01(0.5f - (d + thickness));
                    float borderA = Mathf.Clamp01(outerA - innerA);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(borderA * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            int b = Mathf.CeilToInt(radius + 2f);
            roundedBorderSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            return roundedBorderSprite;
        }

        private static float SignedDistanceRoundedBox(float px, float py, float w, float h, float r)
        {
            float hx = w * 0.5f - r - 1f;
            float hy = h * 0.5f - r - 1f;
            float dx = Mathf.Abs(px - w * 0.5f) - hx;
            float dy = Mathf.Abs(py - h * 0.5f) - hy;
            float outDist = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
            float inDist = Mathf.Min(Mathf.Max(dx, dy), 0f);
            return outDist + inDist - r;
        }

        public static Font DefaultFont
        {
            get
            {
                if (cachedFont == null) cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return cachedFont;
            }
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static Image NewImage(string name, Transform parent, Color color, Sprite sprite = null, bool raycast = false)
        {
            var rt = NewRect(name, parent);
            rt.gameObject.AddComponent<CanvasRenderer>();
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.preserveAspect = sprite != null;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text NewText(string name, Transform parent, string content, int size, Color color,
            FontStyle style = FontStyle.Bold, TextAnchor anchor = TextAnchor.MiddleCenter, Font font = null)
        {
            var rt = NewRect(name, parent);
            rt.gameObject.AddComponent<CanvasRenderer>();
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font != null ? font : DefaultFont;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static void AddFrame(Graphic g, Color color, float width = 2f)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(width, -width);
            var o2 = g.gameObject.AddComponent<Outline>();
            o2.effectColor = color;
            o2.effectDistance = new Vector2(-width, width);
        }

        /// <summary>
        /// Khung bình hành phong cách HUD (thân SkewedPanelGraphic có gradient + viền BorderProgressGraphic đi theo cạnh xiên).
        /// slantRight = true: nghiêng "/" (vát góc trên-trái và dưới-phải... theo quy ước insets: TL 0, TR skew, BL skew, BR 0).
        /// </summary>
        public static UI.SkewedPanelGraphic NewParallelogram(string name, Transform parent, Color body, Color frame, float skew,
            bool leaningRight, out UI.BorderProgressGraphic border, bool raycast = false)
        {
            var rt = NewRect(name, parent);
            rt.gameObject.AddComponent<CanvasRenderer>();
            var bg = rt.gameObject.AddComponent<UI.SkewedPanelGraphic>();
            bg.color = body;
            float tl = leaningRight ? 0f : skew, tr = leaningRight ? skew : 0f;
            float bl = leaningRight ? skew : 0f, br = leaningRight ? 0f : skew;
            bg.SetInsets(tl, tr, bl, br);
            bg.SetBottomDarken(0.62f);
            bg.raycastTarget = raycast;

            var brt = NewRect("Border", rt);
            Stretch(brt);
            brt.gameObject.AddComponent<CanvasRenderer>();
            border = brt.gameObject.AddComponent<UI.BorderProgressGraphic>();
            border.SetInsets(tl, tr, bl, br);
            border.SetBaseColor(frame);
            border.raycastTarget = false;
            return bg;
        }

        /// <summary>Nút bình hành phong cách HUD (tab, ĐÓNG, KHÓA, &lt; &gt;).</summary>
        public static Button NewButton(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size,
            Color body, Color frame, Action onClick, int fontSize = 16, Color? textColor = null)
        {
            float skew = Mathf.Clamp(size.y * 0.42f, 8f, 18f);
            var bg = NewParallelogram(name, parent, body, frame, skew, true, out var border, true);
            Place(bg.rectTransform, anchor, pos, size);

            // Dải sáng mảnh ở cạnh dưới (chỉ hiện khi tab được chọn)
            var strip = NewRect("SelectedStrip", bg.rectTransform);
            strip.anchorMin = new Vector2(0f, 0f);
            strip.anchorMax = new Vector2(1f, 0f);
            strip.pivot = new Vector2(0.5f, 0f);
            strip.anchoredPosition = new Vector2(0f, 2f);
            strip.sizeDelta = new Vector2(-6f, 4f);
            strip.gameObject.AddComponent<CanvasRenderer>();
            var stripG = strip.gameObject.AddComponent<UI.SkewedPanelGraphic>();
            stripG.color = new Color(1f, 0.82f, 0.18f, 1f);
            stripG.SetInsets(0f, 2f, 2f, 0f);
            stripG.raycastTarget = false;
            strip.gameObject.SetActive(false);

            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.colorMultiplier = 1.4f;
            btn.colors = colors;
            var t = NewText("Label", bg.transform, label, fontSize, textColor ?? Cream);
            Stretch(t.rectTransform, 4f);
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            bg.gameObject.AddComponent<SkillHoverScale>().hoverScale = 1.04f;
            return btn;
        }

        /// <summary>Đổi trạng thái chọn của nút tab bình hành (thân sáng, viền vàng, dải vàng dưới, dấu ●).</summary>
        public static void SetButtonSelected(Button btn, bool selected, string label)
        {
            if (btn == null) return;
            var bg = btn.GetComponent<UI.SkewedPanelGraphic>();
            if (bg != null) bg.color = selected ? new Color(0.62f, 0.31f, 0.07f, 1f) : new Color(0.18f, 0.09f, 0.04f, 1f);
            var border = btn.GetComponentInChildren<UI.BorderProgressGraphic>(true);
            if (border != null) border.SetBaseColor(selected ? new Color(1f, 0.84f, 0.43f, 1f) : Amber);
            var strip = btn.transform.Find("SelectedStrip");
            if (strip != null) strip.gameObject.SetActive(selected);
            var t = btn.transform.Find("Label")?.GetComponent<Text>();
            if (t != null) t.text = selected ? "● " + label : label;
        }

        /// <summary>Canvas phủ riêng có thứ tự vẽ cao để luôn nằm trên mọi HUD.</summary>
        public static RectTransform NewOverlayRoot(string name, Transform parent, int sortingOrder)
        {
            var rt = NewRect(name, parent);
            Stretch(rt);
            var canvas = rt.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            rt.gameObject.AddComponent<GraphicRaycaster>();
            return rt;
        }

        public static Transform FindRootCanvas()
        {
            Canvas gameplayOrLobby = null;
            Canvas fallback = null;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>(true))
            {
                if (c == null || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
                string n = c.gameObject.name;
                // Tuyệt đối không gắn vào các Canvas overlay tạm thời (sẽ bị Destroy hoặc không có GraphicRaycaster)
                if (n == "RackIntroOverlay" || n == "FoulPopup" || n == "LoadingScreenCanvas" || n == "BootCanvas")
                    continue;

                if (n == "GameplayCanvas" || n == "LobbyCanvas")
                {
                    if (!c.gameObject.activeSelf) c.gameObject.SetActive(true);
                    if (!c.enabled) c.enabled = true;
                    gameplayOrLobby = c;
                    if (n == "GameplayCanvas") break;
                }
                else if (c.gameObject.activeInHierarchy)
                {
                    if (fallback == null || c.sortingOrder > fallback.sortingOrder)
                        fallback = c;
                }
            }
            if (gameplayOrLobby != null) return gameplayOrLobby.transform;
            return fallback != null ? fallback.transform : null;
        }
    }

    /// <summary>Phóng to nhẹ khi rê chuột.</summary>
    public class SkillHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float hoverScale = 1.06f;
        public Action onEnter;
        public Action onExit;
        private bool hovered;
        private Vector3 baseScale = Vector3.one;
        private bool baseCaptured;

        private void OnEnable()
        {
            if (!baseCaptured) { baseScale = transform.localScale; baseCaptured = true; }
        }

        public void OnPointerEnter(PointerEventData eventData) { hovered = true; onEnter?.Invoke(); }
        public void OnPointerExit(PointerEventData eventData) { hovered = false; onExit?.Invoke(); }

        private void OnDisable()
        {
            hovered = false;
            if (baseCaptured) transform.localScale = baseScale;
        }

        private void Update()
        {
            Vector3 target = hovered ? baseScale * hoverScale : baseScale;
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        }
    }
}
