using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Game.Billiards.Core;

namespace Game.Billiards.UI
{
    /// <summary>
    /// Màn hình khởi động (Boot) dựng hoàn toàn bằng code: ảnh nghệ thuật vừa khít toàn màn hình, logo bi số 8,
    /// thanh tải chạy từ trái sang phải với tốc độ không đều theo tiến độ tải scene thật, bokeh bay.
    /// Canvas được giữ qua scene Lobby rồi mờ dần để không bị giật hình khi chuyển cảnh.
    /// </summary>
    public class BootSplashUI : MonoBehaviour
    {
        private static readonly Color Gold = new Color(1f, 0.78f, 0.25f, 1f);
        private static readonly Color Cyan = new Color(0.40f, 0.85f, 1f, 1f);

        private CanvasGroup group;
        private RectTransform bgRect;
        private LoadingBar bar;
        private ProgressPacer pacer; // tạo trong Build() vì Random.Range không được gọi trong khởi tạo trường của MonoBehaviour
        private RectTransform[] bokeh;
        private Image[] bokehImg;
        private float[] bokehSpeed;
        private float[] bokehPhase;

        private float progress;
        private float startTime;
        private float fade = 0f;
        private bool fadingOut;
        private int lastStatusIdx = -1;
        private int lastDotCount = -1;
        private static readonly string[] DotFrames = { ".", "..", "..." };

        private static readonly string[] StatusVi =
        {
            "Đang khởi tạo hệ thống",
            "Nạp bàn bi và vật lý",
            "Chuẩn bị âm thanh và giao diện",
            "Sắp xong",
            "Sẵn sàng"
        };

        private static readonly string[] StatusEn =
        {
            "Initializing systems",
            "Loading table and physics",
            "Preparing audio and interface",
            "Almost there",
            "Ready"
        };

        // ------------------------------------------------------------------ tạo

        public static BootSplashUI Create()
        {
            GameObject go = new GameObject("BootSplashCanvas");
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<CanvasGroup>();
            DontDestroyOnLoad(go);

            BootSplashUI ui = go.AddComponent<BootSplashUI>();
            ui.Build();
            return ui;
        }

        private static bool Vi => LoadingUiKit.Vi;

        private void Build()
        {
            group = GetComponent<CanvasGroup>();
            pacer = new ProgressPacer();
            group.alpha = 0f;
            group.blocksRaycasts = true;
            startTime = Time.unscaledTime;
            Transform root = transform;

            // ảnh nghệ thuật: vừa khít (thấy toàn bộ ảnh, không cắt/bóp tỉ lệ) + nền mờ phía sau lấp kín đối với mọi tỉ lệ màn hình
            bgRect = LoadingUiKit.BuildArt(root, Resources.Load<Texture2D>("Boot/boot_splash_art"));

            // lớp tối bên trái để chữ nổi bật + lớp tối phía dưới
            Image leftShade = LoadingUiKit.NewImage(root, "LeftShade", LoadingUiKit.MakeGradient(true), Color.white);
            LoadingUiKit.Stretch(leftShade.rectTransform);
            Image bottomShade = LoadingUiKit.NewImage(root, "BottomShade", LoadingUiKit.MakeGradient(false, 0.85f, 0.42f), Color.white);
            LoadingUiKit.Stretch(bottomShade.rectTransform);

            BuildBokeh(root);
            BuildLogo(root);
            AgeRatingBadgeUI.AttachToCanvas(root);

            // thanh tải ở cột trái, dưới logo (tâm thanh = 150 + 380)
            bar = LoadingBar.Build(root, new Vector2(0f, 0.5f), new Vector2(530f, -150f), 760f);
            SetProgress(0f);
        }

        private void BuildLogo(Transform root)
        {
            // Logo thương hiệu Đối Kháng Băng Hỏa Esport (Gợi ý 2) căn thẳng mép trái với thanh tiến trình bên dưới
            BrandLogoUI.Create(root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(114f, 108f), new Vector2(1060f, 225f));
        }

        private void BuildBokeh(Transform root)
        {
            const int n = 22;
            bokeh = new RectTransform[n];
            bokehImg = new Image[n];
            bokehSpeed = new float[n];
            bokehPhase = new float[n];
            Color[] cols = { Cyan, Gold, new Color(1f, 1f, 1f, 1f) };
            for (int i = 0; i < n; i++)
            {
                Image im = LoadingUiKit.NewImage(root, "Bokeh" + i, AvatarLibrary.DotSprite, cols[i % cols.Length]);
                RectTransform r = im.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                float s = Random.Range(8f, 34f);
                r.sizeDelta = new Vector2(s, s);
                r.anchoredPosition = new Vector2(Random.Range(-960f, 960f), Random.Range(-540f, 540f));
                bokeh[i] = r;
                bokehImg[i] = im;
                bokehSpeed[i] = Random.Range(8f, 28f);
                bokehPhase[i] = Random.Range(0f, 6.28f);
            }
        }

        // ------------------------------------------------------------------ chạy

        /// <summary>Bắt đầu tải; coroutine chạy trên chính canvas (DontDestroyOnLoad) nên không bị dừng khi scene Boot bị hủy.</summary>
        public void Begin(string sceneName, float minSeconds)
        {
            StartCoroutine(Run(sceneName, minSeconds));
        }

        /// <summary>Tải scene đích bất đồng bộ; thanh tiến trình bám theo tiến độ thật nhưng chạy không đều (nhanh - chững xen kẽ).</summary>
        private IEnumerator Run(string sceneName, float minSeconds)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null) { Destroy(gameObject); yield break; }
            op.allowSceneActivation = false;

            float elapsed = 0f;
            float shown = 0f;
            while (true)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float real = Mathf.Clamp01(op.progress / 0.9f);
                float paced = pacer.Evaluate(elapsed / Mathf.Max(0.1f, minSeconds));
                shown = Mathf.MoveTowards(shown, Mathf.Min(real, paced), dt * 2.5f);
                SetProgress(shown);
                if (shown >= 0.999f && real >= 1f) break;
                yield return null;
            }

            SetProgress(1f);
            yield return new WaitForSecondsRealtime(0.45f);
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;

            fadingOut = true;
            while (group.alpha > 0.01f) yield return null;
            Destroy(gameObject);
        }

        private void SetProgress(float p)
        {
            progress = Mathf.Clamp01(p);
            if (bar != null) bar.SetProgress(progress);
        }

        private void Update()
        {
            float t = Time.unscaledTime - startTime;

            // mờ vào / mờ ra
            if (fadingOut) fade = Mathf.MoveTowards(fade, 0f, Time.unscaledDeltaTime * 2.2f);
            else fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime * 2.0f);
            if (group != null) group.alpha = fade;

            if (bgRect != null) bgRect.localPosition = new Vector3(Mathf.Sin(t * 0.4f) * 8f, Mathf.Cos(t * 0.3f) * 5f, 0f); // trôi nhẹ, không phóng to nên không mất chi tiết

            if (bar != null)
            {
                bar.Tick(t);
                int idx = progress >= 0.999f ? 4 : Mathf.Min(3, (int)(progress * 4f));
                int dotIdx = idx == 4 ? -1 : (int)(t * 2.5f) % 3;
                if (idx != lastStatusIdx || dotIdx != lastDotCount)
                {
                    lastStatusIdx = idx;
                    lastDotCount = dotIdx;
                    string[] st = Vi ? StatusVi : StatusEn;
                    bar.Status.text = dotIdx < 0 ? st[idx] : (st[idx] + DotFrames[dotIdx]);
                }
            }

            // bokeh bay lên + nhấp nháy
            if (bokeh != null)
            {
                for (int i = 0; i < bokeh.Length; i++)
                {
                    Vector2 p = bokeh[i].anchoredPosition;
                    p.y += bokehSpeed[i] * Time.unscaledDeltaTime;
                    p.x += Mathf.Sin(t * 0.6f + bokehPhase[i]) * 6f * Time.unscaledDeltaTime;
                    if (p.y > 580f) { p.y = -580f; p.x = Random.Range(-960f, 960f); }
                    bokeh[i].anchoredPosition = p;
                    Color c = bokehImg[i].color;
                    c.a = 0.05f + 0.16f * (0.5f + 0.5f * Mathf.Sin(t * 1.4f + bokehPhase[i]));
                    bokehImg[i].color = c;
                }
            }
        }
    }
}
