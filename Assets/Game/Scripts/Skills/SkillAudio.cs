using System;
using UnityEngine;
using Game.Billiards.Audio;

namespace Game.Billiards.Skills
{
    /// <summary>
    /// Bộ tổng hợp âm thanh đa tầng (Procedural Multi-Layer DSP 44.1kHz) dành riêng cho Chế Độ Đấu Tuyệt Kỹ:
    /// - Âm thanh Rút Bài, Xoay Lá Bài quanh trục dọc, Đồng Loạt Dừng & Lật Mở, Chọn Bài, Khóa Bài, Lật Bài Đối Đầu.
    /// - Âm thanh kích hoạt & tương tác vật lý đặc trưng cho toàn bộ 12 Tuyệt Kỹ (Tường Băng, Phong Ấn Lỗ, Bẫy Trọng Trường, v.v.).
    /// </summary>
    public static class SkillAudio
    {
        private const int SampleRate = 44100;

        // Cache AudioClips cho Lá Bài
        private static AudioClip s_cardDealSwipe;
        private static AudioClip s_cardSpinWhoosh;
        private static AudioClip s_cardSpinFull;
        private static AudioClip s_cardRevealStopSnap;
        private static AudioClip s_cardSelectFlip;
        private static AudioClip s_cardLockSeal;
        private static AudioClip s_faceOffReveal;

        // Cache AudioClips cho 12 Tuyệt Kỹ
        private static AudioClip s_iceWallSpawn;
        private static AudioClip s_iceWallBounce;
        private static AudioClip s_iceWallShatter;
        private static AudioClip s_pocketSealSpawn;
        private static AudioClip s_pocketSealBounce;
        private static AudioClip s_gravityWellSpawn;
        private static AudioClip s_gravityWellPull;
        private static AudioClip s_overdriveArm;
        private static AudioClip s_overdriveStrike;
        private static AudioClip s_overdriveBoom;
        private static AudioClip s_phantomPhase;
        private static AudioClip s_phantomPass;
        private static AudioClip s_magneticArm;
        private static AudioClip s_magneticBrakeClamp;
        private static AudioClip s_oracleSight;
        private static AudioClip s_oracleSightIntro;
        private static AudioClip s_oracleSightLoop;
        private static AudioClip s_magneticPocket;
        private static AudioClip s_magneticPocketPull;
        private static AudioClip s_shockwaveArm;
        private static AudioClip s_shockwaveBlast;
        private static AudioClip s_mirageFog;
        private static AudioClip s_quantumSelect;
        private static AudioClip s_quantumSwap;
        private static AudioClip s_aegisShieldArm;
        private static AudioClip s_aegisMiracleRescue;

        private static SkillAudioLoopController s_loopController;

        private static SkillAudioLoopController GetLoopController()
        {
            if (s_loopController != null) return s_loopController;
            var mgr = AudioManager.GetOrCreateInstance();
            GameObject host = mgr != null ? mgr.gameObject : new GameObject("SkillAudioLoopHost");
            if (mgr == null) UnityEngine.Object.DontDestroyOnLoad(host);
            s_loopController = host.GetComponent<SkillAudioLoopController>();
            if (s_loopController == null) s_loopController = host.AddComponent<SkillAudioLoopController>();
            return s_loopController;
        }

        private static float s_lastGravityPullTime = -10f;
        private static float s_lastIceBounceTime = -10f;
        private static float s_lastPhantomPassTime = -10f;

        private static AudioClip LoadOrBuild(ref AudioClip cached, string resourcePath, Func<AudioClip> fallbackBuilder)
        {
            if (cached == null && !string.IsNullOrEmpty(resourcePath))
            {
                cached = Resources.Load<AudioClip>(resourcePath);
                if (cached != null && cached.loadState == AudioDataLoadState.Unloaded)
                {
                    cached.LoadAudioData();
                }
            }
            if (cached == null && fallbackBuilder != null)
            {
                cached = fallbackBuilder();
            }
            return cached;
        }

        /// <summary>
        /// Tải trước (Pre-warm) toàn bộ AudioClip trong Resources và bộ nhớ đệm khi bắt đầu ván đấu
        /// để tránh hiện tượng đọc đĩa/tạo sóng âm đồng bộ trên Main Thread gây khựng khung hình (0ms Spike).
        /// </summary>
        public static void WarmupAllClips()
        {
            LoadOrBuild(ref s_cardDealSwipe, "Audio/Skills/sfx_card_deal", BuildCardDealSwipeClip);
            LoadOrBuild(ref s_cardSpinWhoosh, "Audio/Skills/sfx_card_spin_step", BuildCardSpinWhooshClip);
            LoadOrBuild(ref s_cardSpinFull, "Audio/Skills/sfx_card_spin_full", BuildCardSpinWhooshClip);
            LoadOrBuild(ref s_cardRevealStopSnap, "Audio/Skills/sfx_card_stop", BuildCardRevealStopSnapClip);
            LoadOrBuild(ref s_cardSelectFlip, "Audio/Skills/sfx_card_select", BuildCardSelectFlipClip);
            LoadOrBuild(ref s_cardLockSeal, "Audio/Skills/sfx_card_lock", BuildCardLockSealClip);
            LoadOrBuild(ref s_faceOffReveal, "Audio/Skills/sfx_card_faceoff", BuildFaceOffRevealClip);
            LoadOrBuild(ref s_iceWallSpawn, "Audio/Skills/sfx_ice_spawn", BuildIceWallSpawnClip);
            LoadOrBuild(ref s_iceWallBounce, "Audio/Skills/sfx_ice_bounce", BuildIceWallBounceClip);
            LoadOrBuild(ref s_iceWallShatter, "Audio/Skills/sfx_ice_shatter", BuildIceWallBounceClip);
            if (s_pocketSealSpawn == null) s_pocketSealSpawn = BuildPocketSealSpawnClip();
            if (s_pocketSealBounce == null) s_pocketSealBounce = BuildPocketSealBounceClip();
            if (s_gravityWellSpawn == null) s_gravityWellSpawn = BuildGravityWellSpawnClip();
            if (s_gravityWellPull == null) s_gravityWellPull = BuildGravityWellPullClip();
            if (s_overdriveArm == null) s_overdriveArm = BuildOverdriveArmClip();
            LoadOrBuild(ref s_overdriveStrike, "Audio/Skills/sfx_overdrive_strike", BuildOverdriveBoomClip);
            if (s_overdriveBoom == null) s_overdriveBoom = BuildOverdriveBoomClip();
            LoadOrBuild(ref s_phantomPhase, "Audio/Skills/sfx_phantom_phase", BuildPhantomPhaseClip);
            LoadOrBuild(ref s_phantomPass, "Audio/Skills/sfx_phantom_pass", BuildPhantomPassClip);
            if (s_magneticArm == null) s_magneticArm = BuildMagneticArmClip();
            if (s_magneticBrakeClamp == null) s_magneticBrakeClamp = BuildMagneticBrakeClampClip();
            if (s_oracleSight == null) s_oracleSight = BuildOracleSightClip();
            LoadOrBuild(ref s_oracleSightIntro, "Audio/Skills/sfx_oracle_sight_intro", BuildOracleSightClip);
            LoadOrBuild(ref s_oracleSightLoop, "Audio/Skills/sfx_oracle_sight_loop", BuildOracleSightClip);
            if (s_magneticPocket == null) s_magneticPocket = BuildMagneticPocketClip();
            LoadOrBuild(ref s_magneticPocketPull, "Audio/Skills/sfx_magnetic_pocket_pull", BuildMagneticPocketClip);
            LoadOrBuild(ref s_shockwaveArm, "Audio/Skills/sfx_shockwave_arm", BuildShockwaveArmClip);
            LoadOrBuild(ref s_shockwaveBlast, "Audio/Skills/sfx_shockwave_blast", BuildShockwaveBlastClip);
            LoadOrBuild(ref s_mirageFog, "Audio/Skills/sfx_mirage_fog", BuildMirageFogClip);
            LoadOrBuild(ref s_quantumSelect, "Audio/Skills/sfx_quantum_select", BuildQuantumSelectClip);
            LoadOrBuild(ref s_quantumSwap, "Audio/Skills/sfx_quantum_swap", BuildQuantumSwapClip);
            LoadOrBuild(ref s_aegisShieldArm, "Audio/Skills/sfx_aegis_shield", BuildAegisShieldArmClip);
            LoadOrBuild(ref s_aegisMiracleRescue, "Audio/Skills/sfx_aegis_rescue", BuildAegisMiracleRescueClip);
        }

        private static void Play(AudioClip clip, float volumeScale = 0.9f, float pitch = 1.0f, bool uiChannel = false)
        {
            if (clip == null) return;
            var mgr = AudioManager.GetOrCreateInstance();
            if (mgr != null)
            {
                mgr.PlayProceduralSfx(clip, volumeScale, pitch, uiChannel);
            }
        }

        // =====================================================================
        // 1. ÂM THANH LÁ BÀI (RÚT BÀI, XOAY BÀI, DỪNG BÀI, KHÓA BÀI, ĐỐI ĐẦU)
        // =====================================================================

        /// <summary>Tiếng xẹt chia/rút 3 lá bài thật lên mặt bàn nỉ.</summary>
        public static void PlayCardDealSwipe()
        {
            Play(LoadOrBuild(ref s_cardDealSwipe, "Audio/Skills/sfx_card_deal", BuildCardDealSwipeClip), 0.94f, 1.0f, true);
        }

        /// <summary>Tiếng xoay lá bài thật theo từng nửa vòng xoay trục dọc (180 độ).</summary>
        public static void PlayCardSpinWhoosh(float speed01)
        {
            var clip = LoadOrBuild(ref s_cardSpinWhoosh, "Audio/Skills/sfx_card_spin_step", BuildCardSpinWhooshClip);
            float pitch = Mathf.Lerp(0.92f, 1.16f, Mathf.Clamp01(speed01));
            float vol = Mathf.Lerp(0.68f, 0.94f, Mathf.Clamp01(speed01));
            Play(clip, vol, pitch, true);
        }

        /// <summary>Phát bản thu âm xoay bài 1.65s đầy đủ (dùng cho nút Nghe Thử trong Thư Viện).</summary>
        public static void PlayCardSpinFullPreview()
        {
            Play(LoadOrBuild(ref s_cardSpinFull, "Audio/Skills/sfx_card_spin_full", BuildCardSpinWhooshClip), 0.95f, 1.0f, true);
        }

        /// <summary>Tiếng 3 lá bài đồng loạt phanh dừng lại lật ngửa trên bàn.</summary>
        public static void PlayCardRevealStopSnap()
        {
            Play(LoadOrBuild(ref s_cardRevealStopSnap, "Audio/Skills/sfx_card_stop", BuildCardRevealStopSnapClip), 0.96f, 1.0f, true);
        }

        /// <summary>Tiếng chạm/đổi lá bài thật (cắt bỏ khoảng lặng đầu, phản hồi 0ms trễ).</summary>
        public static void PlayCardSelectFlip(float pitch = 1.0f)
        {
            Play(LoadOrBuild(ref s_cardSelectFlip, "Audio/Skills/sfx_card_select", BuildCardSelectFlipClip), 0.92f, pitch, true);
        }

        /// <summary>Tiếng đập/khóa lá bài Tuyệt Kỹ xuống mặt bàn gỗ.</summary>
        public static void PlayCardLockSeal()
        {
            Play(LoadOrBuild(ref s_cardLockSeal, "Audio/Skills/sfx_card_lock", BuildCardLockSealClip), 0.96f, 1.0f, true);
        }

        /// <summary>Tiếng lật mở 2 lá bài đối đầu 2 cơ thủ.</summary>
        public static void PlayFaceOffReveal()
        {
            Play(LoadOrBuild(ref s_faceOffReveal, "Audio/Skills/sfx_card_faceoff", BuildFaceOffRevealClip), 0.95f, 1.0f, true);
        }

        // =====================================================================
        // 2. ÂM THANH 12 TUYỆT KỸ TRONG TRẬN
        // =====================================================================

        /// <summary>Phát âm thanh khi kích hoạt hoặc đặt thành công một Tuyệt Kỹ.</summary>
        public static void PlaySkillActivated(SkillId id)
        {
            switch (id)
            {
                case SkillId.IceWall:
                    Play(LoadOrBuild(ref s_iceWallSpawn, "Audio/Skills/sfx_ice_spawn", BuildIceWallSpawnClip), 0.96f, 1.0f);
                    break;
                case SkillId.PocketSeal:
                    if (s_pocketSealSpawn == null) s_pocketSealSpawn = BuildPocketSealSpawnClip();
                    Play(s_pocketSealSpawn, 0.94f, 1.0f);
                    break;
                case SkillId.GravityWell:
                    if (s_gravityWellSpawn == null) s_gravityWellSpawn = BuildGravityWellSpawnClip();
                    Play(s_gravityWellSpawn, 0.96f, 1.0f);
                    break;
                case SkillId.Overdrive:
                    if (s_overdriveArm == null) s_overdriveArm = BuildOverdriveArmClip();
                    Play(s_overdriveArm, 0.92f, 1.0f);
                    break;
                case SkillId.PhantomCue:
                    // Phát âm thanh kích hoạt Skill Ma (Tieng_Kich_Hoat_Skill_Ma.mp3 -> sfx_phantom_phase.wav, cắt lặng đầu 0ms trễ, chuẩn hóa 0.92 Peak)
                    Play(LoadOrBuild(ref s_phantomPhase, "Audio/Skills/sfx_phantom_phase", BuildPhantomPhaseClip), 0.98f, 1.0f);
                    break;
                case SkillId.MagneticAnchor:
                    if (s_magneticArm == null) s_magneticArm = BuildMagneticArmClip();
                    Play(s_magneticArm, 0.88f, 1.0f);
                    break;
                case SkillId.OracleSight:
                    // Trong trận đấu, StartOracleSightLoop đã tự phát Khúc Đầu (Intro) nối tiếp Khúc Sau (Sustain Loop).
                    // Nếu bấm nghe thử trong Thư Viện Tuyệt Kỹ (không trong trạng thái Armed), phát Khúc Đầu sfx_oracle_sight_intro.
                    if (SkillMatchController.Instance != null && SkillMatchController.Instance.ArmedBuff == SkillId.OracleSight)
                        break;
                    Play(LoadOrBuild(ref s_oracleSightIntro, "Audio/Skills/sfx_oracle_sight_intro", BuildOracleSightClip), 0.92f, 1.0f);
                    break;
                case SkillId.MagneticPocket:
                    if (s_magneticPocket == null) s_magneticPocket = BuildMagneticPocketClip();
                    Play(s_magneticPocket, 0.92f, 1.0f);
                    break;
                case SkillId.ShockwaveNova:
                    Play(LoadOrBuild(ref s_shockwaveArm, "Audio/Skills/sfx_shockwave_arm", BuildShockwaveArmClip), 0.94f, 1.0f);
                    break;
                case SkillId.MirageFog:
                    Play(LoadOrBuild(ref s_mirageFog, "Audio/Skills/sfx_mirage_fog", BuildMirageFogClip), 0.96f, 1.0f);
                    break;
                case SkillId.QuantumSwap:
                    Play(LoadOrBuild(ref s_quantumSwap, "Audio/Skills/sfx_quantum_swap", BuildQuantumSwapClip), 0.98f, 1.0f);
                    break;
                case SkillId.AegisShield:
                    Play(LoadOrBuild(ref s_aegisShieldArm, "Audio/Skills/sfx_aegis_shield", BuildAegisShieldArmClip), 0.96f, 1.0f);
                    break;
            }
        }

        /// <summary>Tiếng băng nứt đanh gọn (0.43s) khi bi đập vào Tường Băng Hàn Băng.</summary>
        public static void PlayIceWallBounce(float impactSpeed = 1.0f)
        {
            if (Time.unscaledTime - s_lastIceBounceTime < 0.045f) return;
            s_lastIceBounceTime = Time.unscaledTime;
            var clip = LoadOrBuild(ref s_iceWallBounce, "Audio/Skills/sfx_ice_bounce", BuildIceWallBounceClip);
            float vol = Mathf.Clamp(0.65f + impactSpeed * 0.18f, 0.60f, 0.98f);
            float pitch = UnityEngine.Random.Range(0.95f, 1.06f);
            Play(clip, vol, pitch);
        }

        /// <summary>Tiếng tảng băng vỡ tan (0.94s) khi Tường Băng Hàn Băng hết hạn 2 lượt và biến mất.</summary>
        public static void PlayIceWallShatterExpire()
        {
            var clip = LoadOrBuild(ref s_iceWallShatter, "Audio/Skills/sfx_ice_shatter", BuildIceWallBounceClip);
            Play(clip, 0.95f, 1.0f);
        }

        public static void PlayPocketSealDeflect()
        {
            if (s_pocketSealBounce == null) s_pocketSealBounce = BuildPocketSealBounceClip();
            Play(s_pocketSealBounce, 0.92f, UnityEngine.Random.Range(0.96f, 1.05f));
        }

        public static void PlayGravityWellPullPulse()
        {
            if (Time.unscaledTime - s_lastGravityPullTime < 0.38f) return;
            s_lastGravityPullTime = Time.unscaledTime;
            if (s_gravityWellPull == null) s_gravityWellPull = BuildGravityWellPullClip();
            Play(s_gravityWellPull, 0.72f, UnityEngine.Random.Range(0.95f, 1.06f));
        }

        /// <summary>
        /// Phát âm thanh Tăng Lực Bắn (Tang_Luc_Ban_1.mp3 -> sfx_overdrive_strike.wav)
        /// thay cho tiếng cơ đánh bi thông thường ngay khi đầu cơ chạm bi cái.
        /// </summary>
        public static void PlayOverdriveCueStrike(float power01 = 1.0f)
        {
            var clip = LoadOrBuild(ref s_overdriveStrike, "Audio/Skills/sfx_overdrive_strike", BuildOverdriveBoomClip);
            float vol = Mathf.Lerp(0.78f, 1.0f, Mathf.Clamp01(power01));
            Play(clip, vol, 1.0f);
        }

        public static void PlayOverdriveSonicBoom()
        {
            if (s_overdriveBoom == null) s_overdriveBoom = BuildOverdriveBoomClip();
            Play(s_overdriveBoom, 0.98f, 1.0f);
        }

        public static void PlayMagneticBrakeClamp()
        {
            if (s_magneticBrakeClamp == null) s_magneticBrakeClamp = BuildMagneticBrakeClampClip();
            Play(s_magneticBrakeClamp, 0.96f, 1.0f);
        }

        public static void PlayShockwaveNovaBlast()
        {
            Play(LoadOrBuild(ref s_shockwaveBlast, "Audio/Skills/sfx_shockwave_blast", BuildShockwaveBlastClip), 0.98f, 1.0f);
        }

        /// <summary>Tiếng gió linh hồn Doppler & chuông u minh khi Bi Cái Bóng Ma lướt xuyên qua bi đối thủ.</summary>
        public static void PlayPhantomPassThrough()
        {
            if (Time.unscaledTime - s_lastPhantomPassTime < 0.14f) return;
            s_lastPhantomPassTime = Time.unscaledTime;
            var clip = LoadOrBuild(ref s_phantomPass, "Audio/Skills/sfx_phantom_pass", BuildPhantomPassClip);
            Play(clip, 0.94f, UnityEngine.Random.Range(0.96f, 1.05f));
        }

        public static void PlayQuantumSelectFirstBall()
        {
            Play(LoadOrBuild(ref s_quantumSelect, "Audio/Skills/sfx_quantum_select", BuildQuantumSelectClip), 0.92f, 1.0f);
        }

        public static void PlayAegisMiracleRescue()
        {
            Play(LoadOrBuild(ref s_aegisMiracleRescue, "Audio/Skills/sfx_aegis_rescue", BuildAegisMiracleRescueClip), 0.98f, 1.0f);
        }

        /// <summary>
        /// Bắt đầu phát âm thanh Mắt Thần Tiên Tri (Skill_Mat_Than.mp3) chia 2 phần liền mạch:
        /// - Phần 1 (sfx_oracle_sight_intro.wav - 3.35s): Khúc mở đầu dâng trào lớn phát đúng 1 lần duy nhất rồi hạ êm dần.
        /// - Phần 2 (sfx_oracle_sight_loop.wav - 5.20s): Khúc ngân êm dịu phía sau nối tiếp sample-accurate (PlayScheduled)
        ///   và lặp vòng tròn Equal-Power Crossfade mượt mà suốt thời gian ngắm.
        /// - Đối thủ cũng nghe được với âm lượng 55% để tăng kịch tính tâm lý.
        /// </summary>
        public static void StartOracleSightLoop(bool isLocalOwner = true)
        {
            var introClip = LoadOrBuild(ref s_oracleSightIntro, "Audio/Skills/sfx_oracle_sight_intro", BuildOracleSightClip);
            var loopClip = LoadOrBuild(ref s_oracleSightLoop, "Audio/Skills/sfx_oracle_sight_loop", BuildOracleSightClip);
            float baseVol = isLocalOwner ? 0.88f : 0.48f; // Đối thủ nghe ở mức ~55% âm lượng của người dùng chiêu
            var ctrl = GetLoopController();
            if (ctrl != null)
            {
                ctrl.StartOracleLoop(introClip, loopClip, baseVol);
            }
        }

        /// <summary>Dừng mượt (Fade-out 0.25s) âm thanh Mắt Thần khi người chơi bắn bi hoặc kết thúc lượt.</summary>
        public static void StopOracleSightLoop(bool immediate = false)
        {
            if (s_loopController != null)
            {
                s_loopController.StopOracleLoop(immediate);
            }
        }

        /// <summary>
        /// Kích hoạt hoặc duy trì phát phần âm lớn phía sau (18.20s - 26.15s) của Luc_Hut_Dien_Tu.mp3
        /// khi có viên bi mục tiêu đang bị hút về phía lỗ trong chiêu Lỗ Hút Từ Tính (#08).
        /// </summary>
        public static void NotifyMagneticPocketPulling()
        {
            var pullClip = LoadOrBuild(ref s_magneticPocketPull, "Audio/Skills/sfx_magnetic_pocket_pull", BuildMagneticPocketClip);
            var ctrl = GetLoopController();
            if (ctrl != null && pullClip != null)
            {
                ctrl.KeepAliveMagnetPull(pullClip, 0.92f);
            }
        }

        /// <summary>Ngắt mượt (Fade-out 0.22s) âm thanh lực hút điện từ khi bi đã rơi xuống lỗ hoặc dừng lại.</summary>
        public static void StopMagneticPocketPullSound(bool immediate = false)
        {
            if (s_loopController != null)
            {
                s_loopController.StopMagnetPull(immediate);
            }
        }

        public static void PlayMagneticPocketPullPreview()
        {
            var pullClip = LoadOrBuild(ref s_magneticPocketPull, "Audio/Skills/sfx_magnetic_pocket_pull", BuildMagneticPocketClip);
            Play(pullClip, 0.94f, 1.0f);
        }

        public static bool HasSecondaryImpactSound(SkillId id)
        {
            switch (id)
            {
                case SkillId.IceWall:
                case SkillId.PocketSeal:
                case SkillId.GravityWell:
                case SkillId.Overdrive:
                case SkillId.MagneticAnchor:
                case SkillId.MagneticPocket:
                case SkillId.ShockwaveNova:
                case SkillId.QuantumSwap:
                case SkillId.AegisShield:
                    return true;
                default:
                    return false;
            }
        }

        public static void PlaySkillSecondaryPreview(SkillId id)
        {
            switch (id)
            {
                case SkillId.IceWall:
                    s_lastIceBounceTime = -10f;
                    PlayIceWallBounce(1.5f);
                    break;
                case SkillId.PocketSeal:
                    PlayPocketSealDeflect();
                    break;
                case SkillId.GravityWell:
                    s_lastGravityPullTime = -10f;
                    PlayGravityWellPullPulse();
                    break;
                case SkillId.Overdrive:
                    PlayOverdriveCueStrike(1.0f);
                    break;
                case SkillId.MagneticAnchor:
                    PlayMagneticBrakeClamp();
                    break;
                case SkillId.MagneticPocket:
                    PlayMagneticPocketPullPreview();
                    break;
                case SkillId.ShockwaveNova:
                    PlayShockwaveNovaBlast();
                    break;
                case SkillId.QuantumSwap:
                    PlayQuantumSelectFirstBall();
                    break;
                case SkillId.AegisShield:
                    PlayAegisMiracleRescue();
                    break;
                default:
                    PlaySkillActivated(id);
                    break;
            }
        }

        // =====================================================================
        // 3. BỘ TỔNG HỢP DSP (PROCEDURAL WAVEFORM SYNTHESIS 44.1kHz)
        // =====================================================================

        private static float HashNoise(int n)
        {
            n = (n << 13) ^ n;
            return 1.0f - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824.0f;
        }

        private static float SoftClip(float x)
        {
            return x / (1f + Mathf.Abs(x));
        }

        private static AudioClip CreateClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---- 3.1. Card Deal Swipe (3 nhịp rút bài xẹt giấy dày) ----
        private static AudioClip BuildCardDealSwipeClip()
        {
            int samples = (int)(SampleRate * 0.36f);
            float[] data = new float[samples];
            float[] offsets = { 0.00f, 0.085f, 0.17f };
            float lp = 0f, hp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                float n = HashNoise(i * 3 + 17);
                lp += (n - lp) * 0.32f;
                hp += (lp - hp) * 0.06f;
                float bpNoise = lp - hp;

                for (int k = 0; k < offsets.Length; k++)
                {
                    float dt = t - offsets[k];
                    if (dt < 0f || dt > 0.14f) continue;
                    float env = Mathf.Sin(Mathf.Clamp01(dt / 0.12f) * Mathf.PI) * Mathf.Exp(-dt * 14f);
                    float body = Mathf.Sin(2f * Mathf.PI * (240f + k * 35f - dt * 900f) * dt) * Mathf.Exp(-dt * 38f);
                    s += (bpNoise * 1.45f * env + body * 0.55f);
                }
                data[i] = SoftClip(s * 0.85f);
            }
            return CreateClip("Skill_CardDealSwipe", data);
        }

        // ---- 3.2. Card Spin Whoosh (Tiếng lá bài xoay cắt gió quanh trục dọc) ----
        private static AudioClip BuildCardSpinWhooshClip()
        {
            int samples = (int)(SampleRate * 0.13f);
            float[] data = new float[samples];
            float lp = 0f, bp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / 0.13f;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-t * 11f);
                float noise = HashNoise(i * 7 + 101);
                float cutoff = Mathf.Lerp(0.14f, 0.46f, Mathf.Sin(u * Mathf.PI));
                lp += (noise - lp) * cutoff;
                bp += (lp - bp) * 0.05f;
                float flutter = bpNoiseSnap(lp - bp, t);
                // Thêm tiếng bật mép bài cứng ("whip-snap")
                float snap = Mathf.Sin(2f * Mathf.PI * (520f - t * 2400f) * t) * Mathf.Exp(-t * 55f) * 0.45f;
                data[i] = SoftClip((flutter * env * 1.6f + snap) * 0.9f);
            }
            return CreateClip("Skill_CardSpinWhoosh", data);
        }

        private static float bpNoiseSnap(float val, float t)
        {
            return val * (0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 38f * t));
        }

        // ---- 3.3. Card Reveal Stop Snap (3 lá bài đồng loạt phanh dừng & lật mở + hợp âm vàng kim) ----
        private static AudioClip BuildCardRevealStopSnapClip()
        {
            int samples = (int)(SampleRate * 0.62f);
            float[] data = new float[samples];
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float noise = HashNoise(i * 5 + 31);
                lp += (noise - lp) * 0.45f;

                // Tiếng "Tách!" đanh gọn của 3 lá bài cứng dừng cùng lúc
                float snapEnv = Mathf.Exp(-t * 68f);
                float cardSnap = (lp * 1.2f + Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.75f) * snapEnv;

                // Hợp âm cổ ngữ ma thuật (D5 - F#5 - A5 - D6) ngân sáng
                float chordEnv = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 5.2f);
                float c1 = Mathf.Sin(2f * Mathf.PI * 587.33f * t);
                float c2 = Mathf.Sin(2f * Mathf.PI * 739.99f * t);
                float c3 = Mathf.Sin(2f * Mathf.PI * 880.00f * t);
                float c4 = Mathf.Sin(2f * Mathf.PI * 1174.66f * t) * Mathf.Exp(-t * 8f);
                float chord = (c1 * 0.34f + c2 * 0.28f + c3 * 0.26f + c4 * 0.20f) * chordEnv;

                data[i] = SoftClip(cardSnap * 0.95f + chord * 0.72f);
            }
            return CreateClip("Skill_CardRevealStopSnap", data);
        }

        // ---- 3.4. Card Select Flip (Chạm/đổi lá bài) ----
        private static AudioClip BuildCardSelectFlipClip()
        {
            int samples = (int)(SampleRate * 0.11f);
            float[] data = new float[samples];
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float n = HashNoise(i * 11 + 9);
                lp += (n - lp) * 0.38f;
                float env = Mathf.Exp(-t * 52f);
                float tone = Mathf.Sin(2f * Mathf.PI * (680f + 420f * Mathf.Exp(-t * 80f)) * t) * env;
                data[i] = SoftClip((lp * env * 0.85f + tone * 0.65f));
            }
            return CreateClip("Skill_CardSelectFlip", data);
        }

        // ---- 3.5. Card Lock Seal (Đóng ấn khóa Tuyệt Kỹ) ----
        private static AudioClip BuildCardLockSealClip()
        {
            int samples = (int)(SampleRate * 0.68f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                // Sub-bass punch đóng ấn
                float subFreq = 110f + 95f * Mathf.Exp(-t * 42f);
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * Mathf.Exp(-t * 8.5f) * 0.75f;
                // Tiếng kim khí cổ ngữ
                float bellEnv = Mathf.Exp(-t * 6.0f);
                float bell = (Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.35f
                            + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.30f
                            + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.28f
                            + Mathf.Sin(2f * Mathf.PI * 1046.50f * t) * 0.22f) * bellEnv;
                float click = HashNoise(i) * Mathf.Exp(-t * 95f) * 0.55f;
                data[i] = SoftClip(sub + bell + click);
            }
            return CreateClip("Skill_CardLockSeal", data);
        }

        // ---- 3.6. Face-Off Reveal (Lật bài đối đầu 2 người) ----
        private static AudioClip BuildFaceOffRevealClip()
        {
            int samples = (int)(SampleRate * 0.72f);
            float[] data = new float[samples];
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float n = HashNoise(i * 13 + 7);
                lp += (n - lp) * 0.30f;

                // Cinematic Sub-drop
                float subFreq = Mathf.Lerp(145f, 46f, Mathf.Clamp01(t / 0.55f));
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * Mathf.Exp(-t * 4.5f) * 0.68f;

                // 2 nhịp lật bài trái - phải (0.04s và 0.16s)
                float flip = 0f;
                if (t >= 0.04f)
                {
                    float dt = t - 0.04f;
                    flip += (lp * 0.9f + Mathf.Sin(2f * Mathf.PI * 440f * dt) * 0.5f) * Mathf.Exp(-dt * 36f);
                }
                if (t >= 0.16f)
                {
                    float dt = t - 0.16f;
                    flip += (lp * 0.9f + Mathf.Sin(2f * Mathf.PI * 659.25f * dt) * 0.55f) * Mathf.Exp(-dt * 28f);
                }
                data[i] = SoftClip(sub + flip * 0.85f);
            }
            return CreateClip("Skill_FaceOffReveal", data);
        }

        // =====================================================================
        // 4. DSP 12 TUYỆT KỸ (BĂNG, XOÁY, PHONG ẤN, SIÊU THANH, PHANH, V.V.)
        // =====================================================================

        // ---- #01. Tường Băng Hàn Băng: Băng kết tinh răng rắc + nứt tảng băng ----
        private static AudioClip BuildIceWallSpawnClip()
        {
            int samples = (int)(SampleRate * 0.78f);
            float[] data = new float[samples];
            float[] crystalTimes = { 0.01f, 0.06f, 0.11f, 0.17f, 0.24f, 0.31f, 0.39f };
            float[] crystalFreqs = { 2150f, 2680f, 1920f, 3140f, 2480f, 3520f, 2890f };
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float n = HashNoise(i * 19 + 3);
                lp += (n - lp) * 0.48f;

                // Tiếng tảng băng trồi lên trầm nặng (Glacier Sub Thud)
                float glacier = Mathf.Sin(2f * Mathf.PI * (95f - t * 55f) * t) * Mathf.Exp(-t * 6.5f) * 0.65f;
                // Tiếng gió hàn khí rít nhẹ
                float frostWind = (n - lp) * Mathf.Sin(Mathf.Clamp01(t / 0.65f) * Mathf.PI) * 0.32f;

                // Chuỗi tiếng băng kết tinh & nứt răng rắc (Crystalline Crackle & Chimes)
                float crystals = 0f;
                for (int k = 0; k < crystalTimes.Length; k++)
                {
                    float dt = t - crystalTimes[k];
                    if (dt < 0f) continue;
                    float env = Mathf.Exp(-dt * 28f);
                    float f = crystalFreqs[k];
                    float ring = (Mathf.Sin(2f * Mathf.PI * f * dt) * 0.55f
                                + Mathf.Sin(2f * Mathf.PI * (f * 1.414f) * dt) * 0.35f) * env;
                    float crack = n * Mathf.Exp(-dt * 95f) * 0.65f;
                    crystals += (ring + crack) * 0.42f;
                }

                data[i] = SoftClip(glacier + frostWind + crystals);
            }
            return CreateClip("Skill_IceWallSpawn", data);
        }

        // ---- #01b. Bi va chạm Tường Băng (Tiếng vang pha lê băng giá) ----
        private static AudioClip BuildIceWallBounceClip()
        {
            int samples = (int)(SampleRate * 0.28f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float impact = (HashNoise(i * 7) * 0.6f + Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.7f) * Mathf.Exp(-t * 58f);
                float chime = (Mathf.Sin(2f * Mathf.PI * 2340f * t) * 0.45f
                             + Mathf.Sin(2f * Mathf.PI * 3420f * t) * 0.32f
                             + Mathf.Sin(2f * Mathf.PI * 1560f * t) * 0.30f) * Mathf.Exp(-t * 18f);
                data[i] = SoftClip(impact + chime);
            }
            return CreateClip("Skill_IceWallBounce", data);
        }

        // ---- #02. Phong Ấn Lỗ Đấu (Chuông cổ ngữ + khóa năng lượng) ----
        private static AudioClip BuildPocketSealSpawnClip()
        {
            int samples = (int)(SampleRate * 0.68f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 5.2f);
                float runeBell = (Mathf.Sin(2f * Mathf.PI * 528f * t) * 0.42f
                                + Mathf.Sin(2f * Mathf.PI * 792f * t) * 0.32f
                                + Mathf.Sin(2f * Mathf.PI * 1056f * t) * 0.22f
                                + Mathf.Sin(2f * Mathf.PI * 1584f * t) * 0.14f * Mathf.Exp(-t * 9f)) * env;
                float lockPulse = Mathf.Sin(2f * Mathf.PI * (180f - t * 90f) * t) * Mathf.Exp(-t * 11f) * 0.52f;
                data[i] = SoftClip(runeBell + lockPulse);
            }
            return CreateClip("Skill_PocketSealSpawn", data);
        }

        private static AudioClip BuildPocketSealBounceClip()
        {
            int samples = (int)(SampleRate * 0.26f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float f = 480f + 360f * Mathf.Exp(-t * 32f);
                float pulse = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 16f) * 0.7f;
                float ring = Mathf.Sin(2f * Mathf.PI * 1320f * t) * Mathf.Exp(-t * 22f) * 0.4f;
                data[i] = SoftClip(pulse + ring);
            }
            return CreateClip("Skill_PocketSealBounce", data);
        }

        // ---- #03. Bẫy Trọng Trường (Tiếng đặt xoáy hố đen Sub-bass + LFO Wobble) ----
        private static AudioClip BuildGravityWellSpawnClip()
        {
            int samples = (int)(SampleRate * 0.88f);
            float[] data = new float[samples];
            float phaseSub = 0f, phaseMid = 0f, lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / 0.88f;
                float env = Mathf.Sin(Mathf.Clamp01(u * 1.15f) * Mathf.PI);

                // Tần số xoáy hút xuống rồi cuộn tròn bằng LFO tăng tốc (7Hz -> 16Hz)
                float lfoFreq = Mathf.Lerp(7f, 16f, u);
                float wobble = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * lfoFreq * t);
                float fSub = Mathf.Lerp(135f, 52f, Mathf.Pow(u, 0.7f)) + 14f * Mathf.Sin(2f * Mathf.PI * lfoFreq * t);
                float fMid = fSub * 2.5f;

                phaseSub += 2f * Mathf.PI * fSub / SampleRate;
                phaseMid += 2f * Mathf.PI * fMid / SampleRate;

                float vortex = (Mathf.Sin(phaseSub) * 0.72f + Mathf.Sin(phaseMid) * 0.34f * wobble) * env;
                float noise = HashNoise(i * 9 + 5);
                lp += (noise - lp) * (0.08f + 0.18f * wobble);

                data[i] = SoftClip(vortex + lp * env * 0.45f);
            }
            return CreateClip("Skill_GravityWellSpawn", data);
        }

        private static AudioClip BuildGravityWellPullClip()
        {
            int samples = (int)(SampleRate * 0.34f);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin((t / 0.34f) * Mathf.PI);
                float f = 92f + 28f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                phase += 2f * Mathf.PI * f / SampleRate;
                data[i] = SoftClip(Mathf.Sin(phase) * env * 0.68f);
            }
            return CreateClip("Skill_GravityWellPull", data);
        }

        // ---- #04. Cú Đánh Siêu Thanh (Nạp tua-bin & Nổ vượt tường âm thanh) ----
        private static AudioClip BuildOverdriveArmClip()
        {
            int samples = (int)(SampleRate * 0.56f);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / 0.56f;
                float env = Mathf.Sin(u * Mathf.PI);
                float freq = Mathf.Lerp(180f, 920f, u * u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float turbine = (Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 1.5f) * 0.35f) * env;
                data[i] = SoftClip(turbine);
            }
            return CreateClip("Skill_OverdriveArm", data);
        }

        private static AudioClip BuildOverdriveBoomClip()
        {
            int samples = (int)(SampleRate * 0.52f);
            float[] data = new float[samples];
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float n = HashNoise(i * 15 + 1);
                lp += (n - lp) * Mathf.Lerp(0.55f, 0.08f, t / 0.52f);
                float sub = Mathf.Sin(2f * Mathf.PI * (150f * Mathf.Exp(-t * 14f) + 42f) * t) * Mathf.Exp(-t * 7.5f);
                float boom = lp * Mathf.Exp(-t * 9.5f) * 1.15f + sub * 0.85f;
                data[i] = SoftClip(boom);
            }
            return CreateClip("Skill_OverdriveBoom", data);
        }

        // ---- #05. Bi Cái Bóng Ma (U Minh Linh Hồn — Pháp trận cổ ngữ & Khói Ma Trơi Bản 01) ----
        private static AudioClip BuildPhantomPhaseClip()
        {
            const float dur = 1.28f;
            int samples = (int)(SampleRate * dur);
            float[] data = new float[samples];
            float lp1 = 0f, bp = 0f, phSub = 0f;
            float[] wispTimes = { 0.08f, 0.22f, 0.38f, 0.56f, 0.74f };
            float[] wispFreqs = { 1244.5f, 1479.9f, 1864.7f, 1661.2f, 2489.0f };

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / dur;
                float fadeOut = Mathf.Clamp01((dur - t) / 0.16f);

                // 1. Pháp trận cổ ngữ U Minh mở ra (Deep Runic Seal Sub-Drop 118Hz -> 48Hz)
                float fSub = 48f + 70f * Mathf.Exp(-t * 6.5f);
                phSub += 2f * Mathf.PI * fSub / SampleRate;
                float subSeal = Mathf.Sin(phSub) * Mathf.Exp(-t * 2.8f) * Mathf.Clamp01(t / 0.015f) * 0.62f;

                // 2. Luồng khói ma trơi & tiếng thở linh hồn (Formant-filtered Spectral Mist Swell)
                float n = HashNoise(i * 17 + 31);
                float sweep = 0.045f + 0.085f * Mathf.Sin(Mathf.Clamp01(u * 1.15f) * Mathf.PI);
                lp1 += (n - lp1) * sweep;
                bp += (lp1 - bp) * 0.018f;
                float mistEnv = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(u * 1.05f) * Mathf.PI), 0.85f);
                float flutter = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 11.5f * t + Mathf.Sin(t * 5f));
                float spectralMist = (lp1 - bp) * mistEnv * flutter * 1.65f;

                // 3. Dàn đồng ca linh hồn & Glass Harmonica thứ (D#m9)
                float vib1 = Mathf.Sin(2f * Mathf.PI * 5.4f * t) * 3.2f;
                float vib2 = Mathf.Cos(2f * Mathf.PI * 6.1f * t) * 4.5f;
                float choirEnv = (1f - Mathf.Exp(-t * 7.5f)) * Mathf.Exp(-t * 1.85f);
                float c1 = Mathf.Sin(2f * Mathf.PI * (311.13f + vib1 * 0.5f) * t) * 0.36f;
                float c2 = Mathf.Sin(2f * Mathf.PI * (369.99f - vib1 * 0.6f) * t) * 0.30f;
                float c3 = Mathf.Sin(2f * Mathf.PI * (466.16f + vib2 * 0.7f) * t) * 0.28f;
                float c4 = Mathf.Sin(2f * Mathf.PI * (622.25f - vib2) * t) * 0.24f;
                float c5 = Mathf.Sin(2f * Mathf.PI * (698.46f + vib1 * 1.2f) * t) * Mathf.Exp(-t * 2.5f) * 0.18f;
                float wraithChord = (c1 + c2 + c3 + c4 + c5) * choirEnv;

                // 4. Đốm lửa ma trơi lấp lánh (Soul Wisps Shimmer)
                float wisp = 0f;
                for (int k = 0; k < wispTimes.Length; k++)
                {
                    float dt = t - wispTimes[k];
                    if (dt > 0f)
                        wisp += Mathf.Sin(2f * Mathf.PI * (wispFreqs[k] + Mathf.Sin(dt * 25f) * 18f) * dt) * Mathf.Exp(-dt * 9.5f) * 0.14f;
                }

                data[i] = SoftClip((subSeal + spectralMist + wraithChord + wisp) * fadeOut * 1.05f);
            }
            return CreateClip("Skill_PhantomPhase", data);
        }

        private static AudioClip BuildPhantomPassClip()
        {
            const float dur = 0.62f;
            int samples = (int)(SampleRate * dur);
            float[] data = new float[samples];
            float lp = 0f, bp = 0f, ph = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / dur;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-t * 2.2f);
                float dTerm = (t - 0.18f) / 0.11f;
                float doppler = Mathf.Exp(-(dTerm * dTerm));
                float n = HashNoise(i * 23 + 7);
                float cutoff = 0.05f + 0.28f * doppler;
                lp += (n - lp) * cutoff;
                bp += (lp - bp) * 0.03f;
                float whoosh = (lp - bp) * (0.6f + 1.4f * doppler) * env * 1.55f;

                float fSpirit = 466.16f + 420f * doppler + Mathf.Sin(t * 36f) * 12f;
                ph += 2f * Mathf.PI * fSpirit / SampleRate;
                float spiritTone = (Mathf.Sin(ph) * 0.38f + Mathf.Sin(ph * 1.5f) * 0.22f) * env;
                float chime = Mathf.Sin(2f * Mathf.PI * 1864.66f * t) * Mathf.Exp(-t * 11f) * 0.25f;
                data[i] = SoftClip((whoosh + spiritTone + chime) * 1.05f);
            }
            return CreateClip("Skill_PhantomPass", data);
        }

        // ---- #06. Phanh Từ Trường (Nạp từ trường & Kẹp phanh đứng khựng) ----
        private static AudioClip BuildMagneticArmClip()
        {
            int samples = (int)(SampleRate * 0.42f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 7.5f);
                float s = (Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.4f) * env;
                data[i] = SoftClip(s);
            }
            return CreateClip("Skill_MagneticArm", data);
        }

        private static AudioClip BuildMagneticBrakeClampClip()
        {
            int samples = (int)(SampleRate * 0.38f);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                // Tiếng kẹp cơ khí + Tape-stop từ trường đứng khựng
                float freq = Mathf.Lerp(540f, 68f, Mathf.Clamp01(t / 0.18f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float clamp = Mathf.Sin(phase) * Mathf.Exp(-t * 10.5f) * 0.78f;
                float metallic = Mathf.Sin(2f * Mathf.PI * 1480f * t) * Mathf.Exp(-t * 48f) * 0.55f;
                data[i] = SoftClip(clamp + metallic);
            }
            return CreateClip("Skill_MagneticBrakeClamp", data);
        }

        // ---- #07. Mắt Thần Tiên Tri (Thấu kính Laser 5 băng) ----
        private static AudioClip BuildOracleSightClip()
        {
            int samples = (int)(SampleRate * 0.58f);
            float[] data = new float[samples];
            float[] notes = { 587.33f, 880.0f, 1174.66f, 1760.0f };
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    float dt = t - k * 0.055f;
                    if (dt < 0f) continue;
                    s += Mathf.Sin(2f * Mathf.PI * notes[k] * dt) * Mathf.Exp(-dt * 9.5f) * 0.28f;
                }
                data[i] = SoftClip(s);
            }
            return CreateClip("Skill_OracleSight", data);
        }

        // ---- #08. Lỗ Hút Từ Tính (Xung từ trường 6 lỗ) ----
        private static AudioClip BuildMagneticPocketClip()
        {
            int samples = (int)(SampleRate * 0.64f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.64f) * Mathf.PI);
                float pulse = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 12f * t);
                float coil = (Mathf.Sin(2f * Mathf.PI * 140f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 420f * t) * 0.35f) * env * pulse;
                data[i] = SoftClip(coil);
            }
            return CreateClip("Skill_MagneticPocket", data);
        }

        // ---- #09. Xung Kích Nổ Khuôn (Pháo Ion Quỹ Đạo — Vệ Tinh 3D & Vòm Nổ Tổ Ong 38cm) ----
        private static AudioClip BuildShockwaveArmClip()
        {
            const float dur = 1.15f;
            int samples = (int)(SampleRate * dur);
            float[] data = new float[samples];
            float p1 = 0f, p2 = 0f, pSub = 0f, lpNoise = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                // 1. Tiếng khớp Servo Titanium bung 4 cánh pin mặt trời chữ X (0.00s - 0.30s)
                float servoEnv = Mathf.Exp(-t * 14f) * Mathf.Sin(Mathf.Min(1f, t / 0.015f) * Mathf.PI * 0.5f);
                float ratchet = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 38f * t);
                float servoFreq = 1450f + 950f * Mathf.Min(1f, t / 0.22f);
                float servo = Mathf.Sin(2f * Mathf.PI * servoFreq * t) * servoEnv * ratchet * 0.28f;
                float latch = t >= 0.20f
                    ? Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-Mathf.Abs(t - 0.22f) * 120f) * 0.32f
                    : 0f;

                // 2. Tua-bin Lò Phản Ứng Ion dưới đế bi cái nạp điện xoáy tăng tốc (115Hz -> 755Hz)
                float chargeU = Mathf.Clamp01((t - 0.03f) / 0.88f);
                float fTurbine = 115f + 640f * Mathf.Pow(chargeU, 1.65f);
                p1 += 2f * Mathf.PI * fTurbine / SampleRate;
                p2 += 2f * Mathf.PI * (fTurbine * 1.498f) / SampleRate;
                pSub += 2f * Mathf.PI * (58f + 42f * chargeU) / SampleRate;
                float envCharge = Mathf.Sin(Mathf.Min(1f, t / 0.12f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, t - 0.72f) * 5.2f);
                float gyroPulse = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * (9f + 14f * chargeU) * t);
                float reactor = (Mathf.Sin(p1) * 0.46f + Mathf.Sin(p2) * 0.28f + Mathf.Sin(pSub) * 0.42f) * envCharge * gyroPulse;

                // 3. Tiếng khóa mục tiêu Telemetry Vệ Tinh (Double-Beep 2180Hz / 2910Hz)
                float lockBeep = 0f;
                if (t >= 0.60f)
                {
                    float dt1 = t - 0.60f;
                    float bEnv1 = Mathf.Sin(Mathf.Min(1f, dt1 / 0.006f) * Mathf.PI * 0.5f) * Mathf.Exp(-dt1 * 15f);
                    lockBeep += (Mathf.Sin(2f * Mathf.PI * 2180f * dt1) * 0.34f + Mathf.Sin(2f * Mathf.PI * 3270f * dt1) * 0.16f) * bEnv1;
                }
                if (t >= 0.73f)
                {
                    float dt2 = t - 0.73f;
                    float bEnv2 = Mathf.Sin(Mathf.Min(1f, dt2 / 0.006f) * Mathf.PI * 0.5f) * Mathf.Exp(-dt2 * 15f);
                    lockBeep += (Mathf.Sin(2f * Mathf.PI * 2910f * dt2) * 0.34f + Mathf.Sin(2f * Mathf.PI * 4365f * dt2) * 0.16f) * bEnv2;
                }

                float n = HashNoise(i * 19 + 7);
                lpNoise += (n - lpNoise) * 0.18f;
                float air = (n - lpNoise) * envCharge * 0.10f;
                float fadeOut = Mathf.Clamp01((dur - t) / 0.12f);
                data[i] = SoftClip((servo + latch + reactor + lockBeep + air) * fadeOut * 1.15f);
            }
            return CreateClip("Skill_ShockwaveArm", data);
        }

        private static AudioClip BuildShockwaveBlastClip()
        {
            const float dur = 1.38f;
            int samples = (int)(SampleRate * dur);
            float[] data = new float[samples];
            float pLaser = 0f, pSub = 0f, pDome1 = 0f, pDome2 = 0f, lp1 = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                // 1. Cột Laser Quỹ Đạo giáng từ bầu trời (Vertical Orbital Ion Sky-Beam Strike)
                float fLaser = 3200f * Mathf.Exp(-t * 28f) + 140f;
                pLaser += 2f * Mathf.PI * fLaser / SampleRate;
                float laserEnv = Mathf.Sin(Mathf.Min(1f, t / 0.003f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 14.5f);
                float skyBeam = (Mathf.Sin(pLaser) * 0.58f + Mathf.Sin(pLaser * 1.73f) * 0.26f) * laserEnv;

                // 2. Cú nổ Sub-Bass Vòm Lục Giác 38cm (195Hz -> 34Hz)
                float fSub = 195f * Mathf.Exp(-t * 13.5f) + 34f * Mathf.Exp(-t * 0.85f);
                pSub += 2f * Mathf.PI * fSub / SampleRate;
                float subEnv = Mathf.Sin(Mathf.Min(1f, t / 0.005f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 3.6f);
                float subBoom = (Mathf.Sin(pSub) * 0.95f + 0.35f * Mathf.Sin(pSub * 2f) * Mathf.Exp(-t * 8f)) * subEnv;

                // 3. Cộng hưởng Vòm Khiên Tổ Ong Lục Giác 3D
                float fD1 = 285f * Mathf.Exp(-t * 2.2f) + 110f;
                float fD2 = 570f * Mathf.Exp(-t * 2.8f) + 165f;
                pDome1 += 2f * Mathf.PI * fD1 / SampleRate;
                pDome2 += 2f * Mathf.PI * fD2 / SampleRate;
                float domeEnv = Mathf.Sin(Mathf.Min(1f, t / 0.025f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 4.2f);
                float domeWobble = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 16f * t);
                float domeRes = (Mathf.Sin(pDome1) * 0.36f + Mathf.Sin(pDome2) * 0.22f) * domeEnv * domeWobble;

                // 4. Sóng xung kích băng rộng + 12 tia sét cao thế EMP nổ lách tách
                float n = HashNoise(i * 31 + 17);
                float cutoff = 0.55f * Mathf.Exp(-t * 5.5f) + 0.045f;
                lp1 += (n - lp1) * cutoff;
                float roar = lp1 * Mathf.Exp(-t * 5.2f) * 0.72f;
                float arcGate = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 43f * t + Mathf.Sin(t * 95f) * 2.5f) - 0.58f) * 2.4f;
                float arcCrackle = (n - lp1) * arcGate * Mathf.Exp(-t * 3.2f) * 0.52f;

                float fadeOut = Mathf.Clamp01((dur - t) / 0.14f);
                data[i] = SoftClip((skyBeam + subBoom + domeRes + roar + arcCrackle) * fadeOut * 1.08f);
            }
            return CreateClip("Skill_ShockwaveBlast", data);
        }

        // ---- #10. Màn Sương Ảo Ảnh (Gió rít sương mù ma mị) ----
        private static AudioClip BuildMirageFogClip()
        {
            int samples = (int)(SampleRate * 0.86f);
            float[] data = new float[samples];
            float lp = 0f, bp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / 0.86f;
                float env = Mathf.Sin(u * Mathf.PI);
                float n = HashNoise(i * 17 + 29);
                float cutoff = 0.06f + 0.10f * Mathf.Sin(u * Mathf.PI);
                lp += (n - lp) * cutoff;
                bp += (lp - bp) * 0.02f;
                float eerieTone = Mathf.Sin(2f * Mathf.PI * (311.13f + 12f * Mathf.Sin(t * 5f)) * t) * 0.25f;
                data[i] = SoftClip(((lp - bp) * 2.2f + eerieTone) * env);
            }
            return CreateClip("Skill_MirageFog", data);
        }

        // ---- #11. Hoán Vị Không Gian (Ma Trận Số Hóa Voxel — Bản 01) ----
        private static AudioClip BuildQuantumSelectClip()
        {
            const float dur = 0.42f;
            int samples = (int)(SampleRate * dur);
            float[] data = new float[samples];
            float[] nTimes = { 0.0f, 0.045f, 0.090f, 0.135f };
            float[] nFreqs = { 1046.50f, 1567.98f, 2093.00f, 2637.02f };
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < nTimes.Length; k++)
                {
                    float dt = t - nTimes[k];
                    if (dt >= 0f)
                    {
                        float env = Mathf.Exp(-dt * 22f);
                        s += (Mathf.Sin(2f * Mathf.PI * nFreqs[k] * dt) * 0.34f + Mathf.Sin(2f * Mathf.PI * (nFreqs[k] * 0.5f) * dt) * 0.18f) * env;
                    }
                }
                float sub = Mathf.Sin(2f * Mathf.PI * (280f * Mathf.Exp(-t * 35f) + 90f) * t) * Mathf.Exp(-t * 18f) * 0.45f;
                data[i] = SoftClip((s + sub) * 1.05f);
            }
            return CreateClip("Skill_QuantumSelect", data);
        }

        private static AudioClip BuildQuantumSwapClip()
        {
            const float dur = 1.15f;
            int samples = (int)(SampleRate * dur);
            float[] data = new float[samples];
            float phConduit = 0f, phSub = 0f, lp = 0f;
            float[] grainTimes = { 0.01f, 0.035f, 0.06f, 0.085f, 0.11f, 0.14f, 0.17f, 0.21f, 0.25f, 0.29f, 0.33f, 0.37f, 0.41f, 0.45f, 0.49f, 0.52f };
            float[] grainFreqs = { 2489.0f, 2217.5f, 1975.5f, 1661.2f, 1480.0f, 1244.5f, 1108.7f, 987.8f, 1108.7f, 1318.5f, 1480.0f, 1760.0f, 1975.5f, 2217.5f, 2637.0f, 3136.0f };

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float fadeOut = Mathf.Clamp01((dur - t) / 0.14f);

                float grains = 0f;
                for (int k = 0; k < grainTimes.Length; k++)
                {
                    float dt = t - grainTimes[k];
                    if (dt >= 0f && dt <= 0.08f)
                    {
                        float gEnv = Mathf.Sin((dt / 0.08f) * Mathf.PI) * Mathf.Exp(-dt * 32f);
                        grains += (Mathf.Sin(2f * Mathf.PI * grainFreqs[k] * dt) * 0.36f + Mathf.Sin(2f * Mathf.PI * (grainFreqs[k] * 1.5f) * dt) * 0.18f) * gEnv;
                    }
                }

                float conduit = 0f;
                if (t < 0.62f)
                {
                    float uC = Mathf.Clamp01(t / 0.56f);
                    float envC = Mathf.Sin(uC * Mathf.PI);
                    float fC = 180f + 640f * Mathf.Sin(uC * Mathf.PI) + 45f * Mathf.Sin(2f * Mathf.PI * 38f * t);
                    phConduit += 2f * Mathf.PI * fC / SampleRate;
                    conduit = (Mathf.Sin(phConduit) * 0.42f + Mathf.Sin(phConduit * 2f) * 0.24f) * envC;
                }

                float reconstruct = 0f;
                if (t >= 0.48f)
                {
                    float rt = t - 0.48f;
                    float rAtt = Mathf.Clamp01(rt / 0.008f);
                    float fSub = 54f + 135f * Mathf.Exp(-rt * 28f);
                    phSub += 2f * Mathf.PI * fSub / SampleRate;
                    float subDrop = Mathf.Sin(phSub) * Mathf.Exp(-rt * 6.2f) * rAtt * 0.78f;

                    float chEnv = rAtt * Mathf.Exp(-rt * 4.2f);
                    float ch = (Mathf.Sin(2f * Mathf.PI * 369.99f * rt) * 0.30f
                              + Mathf.Sin(2f * Mathf.PI * 554.37f * rt) * 0.28f
                              + Mathf.Sin(2f * Mathf.PI * 739.99f * rt) * 0.26f
                              + Mathf.Sin(2f * Mathf.PI * 932.33f * rt) * 0.22f
                              + Mathf.Sin(2f * Mathf.PI * 1108.73f * rt) * Mathf.Exp(-rt * 6.5f) * 0.18f) * chEnv;
                    reconstruct = subDrop + ch;
                }

                float n = HashNoise(i * 19 + 7);
                lp += (n - lp) * 0.25f;
                float whoosh = t < 0.56f ? lp * Mathf.Sin((t / 0.56f) * Mathf.PI) * 0.42f : 0f;

                data[i] = SoftClip((grains + conduit + reconstruct + whoosh) * fadeOut * 1.06f);
            }
            return CreateClip("Skill_QuantumSwap", data);
        }

        // ---- #12. Khiên Miễn Phạt (Chuông khiên vàng kim & Cứu nguy) ----
        private static AudioClip BuildAegisShieldArmClip()
        {
            int samples = (int)(SampleRate * 0.66f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 4.8f);
                float chord = (Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.36f
                             + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.30f
                             + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.26f
                             + Mathf.Sin(2f * Mathf.PI * 1046.50f * t) * 0.22f) * env;
                data[i] = SoftClip(chord);
            }
            return CreateClip("Skill_AegisShieldArm", data);
        }

        private static AudioClip BuildAegisMiracleRescueClip()
        {
            int samples = (int)(SampleRate * 0.75f);
            float[] data = new float[samples];
            float[] arp = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f };
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < arp.Length; k++)
                {
                    float dt = t - k * 0.05f;
                    if (dt < 0f) continue;
                    s += Mathf.Sin(2f * Mathf.PI * arp[k] * dt) * Mathf.Exp(-dt * 6.5f) * 0.26f;
                }
                data[i] = SoftClip(s);
            }
            return CreateClip("Skill_AegisMiracleRescue", data);
        }
    }

    /// <summary>
    /// Bộ điều khiển vòng lặp âm thanh chuyên dụng cho:
    /// 1. Mắt Thần Tiên Tri (OracleSight #07): Phát Khúc Đầu (Intro 0.20s - 6.30s) đúng 1 lần, nối tiếp mẫu chính xác (sample-accurate PlayScheduled)
    ///    sang Khúc Sau (Sustain Loop 6.30s - 14.15s) lặp lại vô tận suốt thời gian ngắm, và Fade-out 0.25s khi bắn bi.
    /// 2. Lỗ Hút Từ Tính (MagneticPocket #08): Phát phần âm lớn phía sau (18.20s - 26.15s) của Luc_Hut_Dien_Tu.mp3 ngay khi bi mục tiêu
    ///    bị hút vào vùng từ trường của lỗ và tự động Fade-out 0.22s khi bi rơi xuống lỗ hoặc dừng lại.
    /// </summary>
    public class SkillAudioLoopController : MonoBehaviour
    {
        private AudioSource oracleIntroSource;
        private AudioSource oracleLoopSource;
        private bool oracleActive;
        private bool oracleFadingOut;
        private float oracleTargetVol = 0.88f;
        private float oracleCurrentVol = 0f;

        private AudioSource magnetPullSource;
        private bool magnetActive;
        private float magnetKeepAliveTimer = 0f;
        private float magnetTargetVol = 0.92f;
        private float magnetCurrentVol = 0f;

        private void EnsureSources()
        {
            if (oracleIntroSource == null)
            {
                var go = new GameObject("OracleSight_IntroAudio");
                go.transform.SetParent(transform, false);
                oracleIntroSource = go.AddComponent<AudioSource>();
                oracleIntroSource.playOnAwake = false;
                oracleIntroSource.loop = false;
                oracleIntroSource.spatialBlend = 0f;
            }
            if (oracleLoopSource == null)
            {
                var go = new GameObject("OracleSight_SustainLoopAudio");
                go.transform.SetParent(transform, false);
                oracleLoopSource = go.AddComponent<AudioSource>();
                oracleLoopSource.playOnAwake = false;
                oracleLoopSource.loop = true;
                oracleLoopSource.spatialBlend = 0f;
            }
            if (magnetPullSource == null)
            {
                var go = new GameObject("MagneticPocket_PullAudio");
                go.transform.SetParent(transform, false);
                magnetPullSource = go.AddComponent<AudioSource>();
                magnetPullSource.playOnAwake = false;
                magnetPullSource.loop = true;
                magnetPullSource.spatialBlend = 0f;
            }
        }

        private static float GetSfxGain()
        {
            var mgr = AudioManager.Instance;
            if (mgr == null) return 1.0f;
            return Mathf.Clamp01(mgr.MasterVolume * mgr.SFXVolume);
        }

        public void StartOracleLoop(AudioClip introClip, AudioClip loopClip, float baseVolume)
        {
            EnsureSources();
            oracleIntroSource.Stop();
            oracleLoopSource.Stop();

            oracleTargetVol = baseVolume;
            oracleCurrentVol = baseVolume;
            oracleActive = true;
            oracleFadingOut = false;

            float effVol = oracleCurrentVol * GetSfxGain();
            oracleIntroSource.volume = effVol;
            oracleLoopSource.volume = effVol;

            double dspNow = AudioSettings.dspTime + 0.02;
            if (introClip != null && loopClip != null)
            {
                oracleIntroSource.clip = introClip;
                oracleLoopSource.clip = loopClip;
                oracleLoopSource.loop = true;
                oracleIntroSource.PlayScheduled(dspNow);
                double introDuration = (double)introClip.samples / Mathf.Max(1, introClip.frequency);
                oracleLoopSource.PlayScheduled(dspNow + introDuration);
            }
            else if (loopClip != null)
            {
                oracleLoopSource.clip = loopClip;
                oracleLoopSource.loop = true;
                oracleLoopSource.Play();
            }
        }

        public void StopOracleLoop(bool immediate)
        {
            if (!oracleActive && !oracleFadingOut) return;
            if (immediate)
            {
                oracleActive = false;
                oracleFadingOut = false;
                oracleCurrentVol = 0f;
                if (oracleIntroSource != null) oracleIntroSource.Stop();
                if (oracleLoopSource != null) oracleLoopSource.Stop();
                return;
            }
            oracleActive = false;
            oracleFadingOut = true;
        }

        public void KeepAliveMagnetPull(AudioClip pullClip, float baseVolume)
        {
            EnsureSources();
            magnetTargetVol = baseVolume;
            magnetKeepAliveTimer = 0.16f; // Duy trì trong 160ms sau mỗi frame có bi đang bị hút

            if (!magnetActive || !magnetPullSource.isPlaying)
            {
                magnetActive = true;
                magnetCurrentVol = baseVolume;
                magnetPullSource.clip = pullClip;
                magnetPullSource.loop = true;
                magnetPullSource.volume = magnetCurrentVol * GetSfxGain();
                magnetPullSource.Play();
            }
        }

        public void StopMagnetPull(bool immediate)
        {
            magnetKeepAliveTimer = 0f;
            if (immediate)
            {
                magnetActive = false;
                magnetCurrentVol = 0f;
                if (magnetPullSource != null) magnetPullSource.Stop();
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float sfxGain = GetSfxGain();

            // 1. Điều khiển âm lượng & Fade-out 0.25s cho Mắt Thần Tiên Tri
            if (oracleActive)
            {
                oracleCurrentVol = oracleTargetVol;
                float v = oracleCurrentVol * sfxGain;
                if (oracleIntroSource != null) oracleIntroSource.volume = v;
                if (oracleLoopSource != null) oracleLoopSource.volume = v;
            }
            else if (oracleFadingOut)
            {
                oracleCurrentVol = Mathf.MoveTowards(oracleCurrentVol, 0f, (oracleTargetVol / 0.25f) * dt);
                float v = oracleCurrentVol * sfxGain;
                if (oracleIntroSource != null) oracleIntroSource.volume = v;
                if (oracleLoopSource != null) oracleLoopSource.volume = v;
                if (oracleCurrentVol <= 0.001f)
                {
                    oracleFadingOut = false;
                    if (oracleIntroSource != null) oracleIntroSource.Stop();
                    if (oracleLoopSource != null) oracleLoopSource.Stop();
                }
            }

            // 2. Điều khiển âm lượng & Fade-out 0.22s cho Lực Hút Điện Từ (MagneticPocket)
            if (magnetActive)
            {
                if (magnetKeepAliveTimer > 0f)
                {
                    magnetKeepAliveTimer -= dt;
                    magnetCurrentVol = Mathf.MoveTowards(magnetCurrentVol, magnetTargetVol, (magnetTargetVol / 0.06f) * dt);
                    if (magnetPullSource != null) magnetPullSource.volume = magnetCurrentVol * sfxGain;
                }
                else
                {
                    magnetCurrentVol = Mathf.MoveTowards(magnetCurrentVol, 0f, (magnetTargetVol / 0.22f) * dt);
                    if (magnetPullSource != null) magnetPullSource.volume = magnetCurrentVol * sfxGain;
                    if (magnetCurrentVol <= 0.001f)
                    {
                        magnetActive = false;
                        if (magnetPullSource != null) magnetPullSource.Stop();
                    }
                }
            }
        }
    }
}

