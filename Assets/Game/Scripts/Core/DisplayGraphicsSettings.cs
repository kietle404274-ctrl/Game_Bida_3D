using System;
using UnityEngine;

namespace Game.Billiards.Core
{
    /// <summary>
    /// Quản lý tập trung Chất lượng Hình ảnh HDRP (Thấp / Trung bình / Cao) tại Sảnh chính.
    /// Tự động điều phối cả cấu hình HDRP lẫn độ phân giải kết xuất toàn màn hình không viền (FullScreenWindow),
    /// khôi phục từ PlayerPrefs ngay khi khởi động game.
    /// </summary>
    public static class DisplayGraphicsSettings
    {
        private const string KeyQualityTier = "Graphics_QualityTier";   // 0: Thấp (Performant), 1: Trung bình (Balanced), 2: Cao (High Fidelity)
        private const string LegacyKeyDisplayMode = "Graphics_DisplayMode";

        public const int QualityTierCount = 3;

        public static event Action OnSettingsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyOnBoot()
        {
            if (PlayerPrefs.HasKey(LegacyKeyDisplayMode))
            {
                PlayerPrefs.DeleteKey(LegacyKeyDisplayMode);
            }
            int tier = QualityTier;
            ApplyQualityInternal(tier);
            ApplyResolutionForQualityInternal(tier);
        }

        /// <summary>0 = Thấp (Performant), 1 = Trung bình (Balanced), 2 = Cao (High Fidelity - Mặc định).</summary>
        public static int QualityTier
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeyQualityTier, 2), 0, QualityTierCount - 1);
        }

        public static void SetQualityTier(int tier)
        {
            int clamped = Mathf.Clamp(tier, 0, QualityTierCount - 1);
            PlayerPrefs.SetInt(KeyQualityTier, clamped);
            PlayerPrefs.Save();
            ApplyQualityInternal(clamped);
            ApplyResolutionForQualityInternal(clamped);
            OnSettingsChanged?.Invoke();
        }

        public static string GetQualityLabel(int tier)
        {
            switch (Mathf.Clamp(tier, 0, QualityTierCount - 1))
            {
                case 0: return LocalizationManager.Get("quality_low", "Thấp");
                case 1: return LocalizationManager.Get("quality_medium", "Trung bình");
                default: return LocalizationManager.Get("quality_high", "Cao");
            }
        }

        private static void ApplyQualityInternal(int tier)
        {
            string[] names = QualitySettings.names;
            if (names == null || names.Length == 0) return;

            string targetName = tier == 0 ? "Performant" : (tier == 1 ? "Balanced" : "High Fidelity");
            int foundIdx = -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], targetName, StringComparison.OrdinalIgnoreCase))
                {
                    foundIdx = i;
                    break;
                }
            }

            if (foundIdx < 0)
            {
                // Dự phòng theo thứ tự mặc định trong QualitySettings.asset: 0=High Fidelity, 1=Balanced, 2=Performant
                int fallback = tier == 0 ? 2 : (tier == 1 ? 1 : 0);
                foundIdx = Mathf.Clamp(fallback, 0, names.Length - 1);
            }

            if (QualitySettings.GetQualityLevel() != foundIdx)
            {
                float preservedFixedDelta = Time.fixedDeltaTime;
                QualitySettings.SetQualityLevel(foundIdx, true);
                if (preservedFixedDelta > 0.001f)
                {
                    Time.fixedDeltaTime = preservedFixedDelta;
                }
            }

            // Chống tụt FPS bậc thang 60 -> 30 FPS do Double-Buffered VSync trên máy yếu / laptop card onboard:
            // - Mức Cao (High Fidelity): bật VSync đồng bộ tần số quét màn hình chống xé hình.
            // - Mức Thấp / Trung bình: tắt khóa bậc thang VSync và giới hạn mượt theo tần số quét gốc (>= 60Hz).
            if (tier >= 2)
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
            }
            else
            {
                QualitySettings.vSyncCount = 0;
                int refreshHz = 60;
#if !UNITY_EDITOR
                int sysHz = Screen.currentResolution.refreshRate;
                if (sysHz >= 60 && sysHz <= 240) refreshHz = sysHz;
#endif
                Application.targetFrameRate = refreshHz;
            }
        }

        private static void ApplyResolutionForQualityInternal(int qualityTier)
        {
            Vector2Int native = GetNativeDesktopSize();

            // Tự động điều phối độ phân giải kết xuất theo mức Thấp (70%) / Trung bình (85%) / Cao (100%)
            float scale = qualityTier == 0 ? 0.70f : (qualityTier == 1 ? 0.85f : 1.00f);

            int targetW = Mathf.RoundToInt(native.x * scale);
            int targetH = Mathf.RoundToInt(native.y * scale);

            if (native.x >= 1280 && native.y >= 720)
            {
                if (targetW < 1280 || targetH < 720)
                {
                    float minScale = Mathf.Max(1280f / native.x, 720f / native.y);
                    targetW = Mathf.RoundToInt(native.x * minScale);
                    targetH = Mathf.RoundToInt(native.y * minScale);
                }
            }

            // Làm tròn số chẵn để hình ảnh và chữ UI không bị lệch nửa điểm ảnh
            targetW = Mathf.Clamp((targetW / 2) * 2, 800, native.x);
            targetH = Mathf.Clamp((targetH / 2) * 2, 600, native.y);

#if !UNITY_EDITOR
            const FullScreenMode fsMode = FullScreenMode.FullScreenWindow;
            if (Screen.width != targetW || Screen.height != targetH || Screen.fullScreenMode != fsMode)
            {
                Screen.SetResolution(targetW, targetH, fsMode);
            }
#endif
        }

        private static Vector2Int GetNativeDesktopSize()
        {
#if !UNITY_EDITOR
            if (Display.main != null && Display.main.systemWidth >= 800 && Display.main.systemHeight >= 600)
            {
                return new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
            }
            Resolution cur = Screen.currentResolution;
            if (cur.width >= 800 && cur.height >= 600)
            {
                return new Vector2Int(cur.width, cur.height);
            }
#endif
            return new Vector2Int(1920, 1080);
        }
    }
}
