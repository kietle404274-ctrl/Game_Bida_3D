using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.PUN;
using Photon.Voice.Unity;
using Photon.Voice.Unity.UtilityScripts;
using POpusCodec.Enums;
using Game.Billiards.Audio;

namespace Game.Billiards.Network
{
    /// <summary>
    /// Hệ thống Đàm thoại Giọng nói Thời gian thực (Realtime Voice Chat) cho chế độ Online PvP
    /// vận hành trên lõi Photon Voice 2 (Opus Fullband 48 kHz / 64 kbps + WebRTC Audio DSP):
    /// - PunVoiceClient tự động kết nối cùng vùng (asia) và tự vào/rời phòng Voice tương ứng phòng đấu PUN ({RoomName}_voice_).
    /// - Recorder thu âm qua chuẩn Native WASAPI (MicType.Photon + tự động dự phòng MicType.Unity),
    ///   nén Opus 48 kHz / 64 kbps / khung 20 ms cho chất âm trong trẻo chuẩn Discord với độ trễ cực thấp.
    /// - WebRtcAudioDsp tích hợp sẵn AEC3 (khử vọng âm loa/nhạc nền), HighPass, NoiseSuppression mức High
    ///   (lọc tiếng quạt gió/phím/chuột), AGC + Limiter (tự cân bằng âm lượng không vỡ tiếng) và VAD.
    /// - MicAmplifier + Speaker 2D gắn liền trực tiếp với thanh trượt Âm lượng Mic/Loa và phím tắt [M]/[N],
    ///   đồng thời giữ nguyên 100% API công khai cho OnlineChatUI, PlayerPanelUI, SettingsUI và Auto-Ducking.
    /// </summary>
    public class OnlineVoiceChatManager : MonoBehaviour
    {
        public const string PrefsMicEnabled = "Voice_MicEnabled";
        public const string PrefsSpeakerEnabled = "Voice_SpeakerEnabled";
        public const string PrefsMicVolume = "Voice_MicVolume";
        public const string PrefsSpeakerVolume = "Voice_SpeakerVolume";

        private const int OpusBitrateBps = 64000;          // 64 kbps Opus Fullband (chuẩn Discord)
        private const int SpeakerPlayDelayMs = 120;        // Jitter buffer thích ứng 120 ms mượt mà, độ trễ thấp
        private const int VoiceDetectionDelayMs = 450;     // Giữ cổng truyền 450 ms giữa các âm tiết để không hụt chữ
        private const float VoiceDetectionThreshold = 0.008f;

        public static OnlineVoiceChatManager Instance { get; private set; }

        /// <summary>Sự kiện phát ra khi trạng thái Bật/Tắt hoặc Âm lượng Mic/Loa thay đổi.</summary>
        public event Action OnVoiceSettingsChanged;

        private NetworkMatchManager networkMatchManager;
        private PunVoiceClient punVoiceClient;
        private Recorder voiceRecorder;
        private WebRtcAudioDsp webRtcDsp;
        private MicAmplifier micAmplifier;
        private AudioChangesHandler audioChangesHandler;
        private GameObject speakerTemplateGo;

        private readonly List<Speaker> activeSpeakers = new List<Speaker>();
        private readonly HashSet<RemoteVoiceLink> subscribedRemoteVoices = new HashSet<RemoteVoiceLink>();

        private string[] cachedMicDevices = Array.Empty<string>();
        private float nextMicDevicesRefreshTime = -10f;
        private float nextBindRetryTime = 0f;
        private float nextStateSyncTime = 0f;
        private float nextDiagnosticLogTime = 0f;
        private float currentDuckingFactor = 0f;
        private float leftRoomAtTime = -1f;
        private bool wasOnlineLastFrame = false;
        private bool isQuitting = false;

        private bool isMicEnabled = true;
        private bool isSpeakerEnabled = true;
        private float micVolume = 1.0f;
        private float speakerVolume = 1.0f;

        private bool remoteMicEnabled = true;
        private bool remoteSpeakerEnabled = true;
        private int remoteAvatarIndex = -1;

        private float localVoiceLevel01;
        private float remoteVoiceLevel01;
        private float remoteTargetLevel01;
        private float lastRemoteFrameTime = -10f;
        private float simulatedLocalLevel01;
        private float simulatedRemoteLevel01;

        // Cập nhật an toàn đa luồng từ callback giải mã Opus của RemoteVoiceLink
        private volatile float pendingRemoteLevel01;
        private volatile bool hasPendingRemoteFrame;

        public bool IsMicEnabled => isMicEnabled;
        public bool IsSpeakerEnabled => isSpeakerEnabled;
        public float MicVolume => micVolume;
        public float SpeakerVolume => speakerVolume;

        public bool RemoteMicEnabled => remoteMicEnabled;
        public bool RemoteSpeakerEnabled => remoteSpeakerEnabled;
        public int RemoteAvatarIndex => remoteAvatarIndex;
        public bool HasMicrophoneDevice => GetCachedMicrophoneDevices().Length > 0;

        /// <summary>Biên độ giọng nói của người chơi cục bộ (0..1) để điều khiển icon Mic nhấp nháy lên xuống.</summary>
        public float LocalVoiceLevel01 => isMicEnabled
            ? Mathf.Clamp01(Mathf.Max(localVoiceLevel01, simulatedLocalLevel01))
            : 0f;

        /// <summary>Biên độ giọng nói của đối thủ (0..1) để điều khiển icon Mic của đối thủ nhấp nháy lên xuống.</summary>
        public float RemoteVoiceLevel01 => (remoteMicEnabled && isSpeakerEnabled)
            ? Mathf.Clamp01(Mathf.Max(remoteVoiceLevel01, simulatedRemoteLevel01))
            : (remoteMicEnabled ? Mathf.Clamp01(simulatedRemoteLevel01) : 0f);

        public bool IsLocalSpeaking => IsMicEnabled && LocalVoiceLevel01 > 0.04f;
        public bool IsRemoteSpeaking => RemoteMicEnabled && RemoteVoiceLevel01 > 0.04f;

        public void SetRemoteAvatarIndex(int avatarIdx)
        {
            remoteAvatarIndex = avatarIdx;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public static OnlineVoiceChatManager Ensure()
        {
            if (Instance != null) return Instance;

            var existing = FindObjectOfType<OnlineVoiceChatManager>(true);
            if (existing != null)
            {
                Instance = existing;
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                return existing;
            }

            var go = new GameObject("OnlineVoiceChatManager");
            Instance = go.AddComponent<OnlineVoiceChatManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            // Chạy nền để vừa Alt-Tab hoặc mở 2 cửa sổ test trên 1 máy vẫn thu/phát ổn định
            Application.runInBackground = true;
            AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorUtility.audioMasterMute = false;
#endif

            LoadSettings();
            SetupPhotonVoice();
            BindNetworkManager();

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnEnable()
        {
            Application.runInBackground = true;
            AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorUtility.audioMasterMute = false;
#endif
            BindNetworkManager();
            SyncRecorderAndAmplifier();
            ApplySpeakerVolumeToAll();
        }

        private void OnApplicationQuit()
        {
            isQuitting = true;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnbindNetworkManager();

            if (!isQuitting)
            {
                if (punVoiceClient != null)
                {
                    punVoiceClient.SpeakerLinked -= HandleSpeakerLinked;
                    punVoiceClient.RemoteVoiceAdded -= HandleRemoteVoiceAdded;
                    if (voiceRecorder != null)
                    {
                        punVoiceClient.RemoveRecorder(voiceRecorder);
                    }
                }

                foreach (var link in subscribedRemoteVoices)
                {
                    if (link != null)
                    {
                        link.FloatFrameDecoded -= OnRemoteFloatFrameDecoded;
                    }
                }
                subscribedRemoteVoices.Clear();
                activeSpeakers.Clear();

                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.SetVoiceDuckingFactor(0f);
                }
            }

            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            networkMatchManager = null;
            nextBindRetryTime = 0f;
            BindNetworkManager();

            // Gắn lại bộ thu tín hiệu loa (AudioOutCapture) cho WebRTC AEC3 trên AudioListener của scene mới
            if (webRtcDsp != null && webRtcDsp.AEC)
            {
                webRtcDsp.AEC = false;
                webRtcDsp.AEC = true;
            }

            ApplySpeakerVolumeToAll();
        }

        private void SetupPhotonVoice()
        {
            // 1. Tạo Template Speaker 2D (để ở trạng thái active để bản sao Instantiate chạy Update() ngay lập tức)
            if (speakerTemplateGo == null)
            {
                speakerTemplateGo = new GameObject("VoiceSpeakerTemplate");
                speakerTemplateGo.transform.SetParent(transform, false);

                var src = speakerTemplateGo.AddComponent<AudioSource>();
                ConfigureSpeakerAudioSource(src);

                var templateSpeaker = speakerTemplateGo.AddComponent<Speaker>();
                templateSpeaker.PlayDelay = SpeakerPlayDelayMs;
                templateSpeaker.RestartOnDeviceChange = true;
            }

            // 2. Gắn hoặc tái sử dụng PunVoiceClient để tự động đồng bộ phòng Voice theo phòng PUN 2
            punVoiceClient = GetComponent<PunVoiceClient>();
            if (punVoiceClient == null)
            {
                var existingClient = FindObjectOfType<PunVoiceClient>();
                if (existingClient != null && existingClient.gameObject != gameObject)
                {
                    punVoiceClient = existingClient;
                }
                else
                {
                    punVoiceClient = gameObject.AddComponent<PunVoiceClient>();
                }
            }

            punVoiceClient.UsePunAppSettings = true;
            punVoiceClient.UsePunAuthValues = true;
            punVoiceClient.AutoConnectAndJoin = true;
            punVoiceClient.ApplyDontDestroyOnLoad = true;
            punVoiceClient.SpeakerPrefab = speakerTemplateGo;

            punVoiceClient.SpeakerLinked -= HandleSpeakerLinked;
            punVoiceClient.SpeakerLinked += HandleSpeakerLinked;
            punVoiceClient.RemoteVoiceAdded -= HandleRemoteVoiceAdded;
            punVoiceClient.RemoteVoiceAdded += HandleRemoteVoiceAdded;

            // 3. Tạo đối tượng con chứa chuỗi thu âm: Recorder (Opus 48kHz/64kbps) -> WebRtcAudioDsp -> MicAmplifier
            Transform recTf = transform.Find("PhotonVoiceRecorder");
            GameObject recorderGo = recTf != null ? recTf.gameObject : new GameObject("PhotonVoiceRecorder");
            recorderGo.transform.SetParent(transform, false);

            voiceRecorder = recorderGo.GetComponent<Recorder>();
            if (voiceRecorder == null) voiceRecorder = recorderGo.AddComponent<Recorder>();

            voiceRecorder.SourceType = Recorder.InputSourceType.Microphone;
            voiceRecorder.MicrophoneType = Recorder.MicType.Photon;          // Native Windows WASAPI AudioIn.dll
            voiceRecorder.UseMicrophoneTypeFallback = true;                  // Tự chuyển sang Unity Mic nếu driver từ chối
            voiceRecorder.SamplingRate = SamplingRate.Sampling48000;         // 48 kHz Fullband trong trẻo chuẩn Discord
            voiceRecorder.FrameDuration = OpusCodec.FrameDuration.Frame20ms; // Khung 20 ms độ trễ cực thấp
            voiceRecorder.Bitrate = OpusBitrateBps;                          // 64 kbps Opus
            voiceRecorder.RecordWhenJoined = true;                           // Chỉ mở Mic khi ở trong phòng Online
            voiceRecorder.RecordingEnabled = false;
            voiceRecorder.TransmitEnabled = false;
            voiceRecorder.StopRecordingWhenPaused = false;                   // Vẫn nói/nghe được khi Alt-Tab hoặc 2 cửa sổ
            voiceRecorder.VoiceDetection = true;
            voiceRecorder.VoiceDetectionThreshold = VoiceDetectionThreshold;
            voiceRecorder.VoiceDetectionDelayMs = VoiceDetectionDelayMs;
            voiceRecorder.UserData = null;                                   // Cho phép PunVoiceClient tự tạo Speaker 2D

            // WebRTC Audio DSP phải nằm cùng GameObject với Recorder và được thêm trước AddRecorder
            webRtcDsp = recorderGo.GetComponent<WebRtcAudioDsp>();
            if (webRtcDsp == null) webRtcDsp = recorderGo.AddComponent<WebRtcAudioDsp>();

            webRtcDsp.AEC = true;                                            // WebRTC AEC3 khử vọng loa + BGM/SFX
            webRtcDsp.AecHighPass = true;
            webRtcDsp.HighPass = true;                                       // Cắt tiếng ù điện 50/60Hz & gió trầm
            webRtcDsp.NoiseSuppression = true;
            webRtcDsp.NoiseSuppressionLevel = WebRTCAudioProcessor.NSLevel.High;
            webRtcDsp.AGC = true;                                            // Tự cân bằng âm lượng giọng nói
            webRtcDsp.AgcCompressionGain = 9;
            webRtcDsp.AgcTargetLevel = 3;                                    // -3 dBFS rõ nét, không vỡ tiếng
            webRtcDsp.AgcLimiter = true;
            webRtcDsp.VAD = true;                                            // WebRTC VAD thông minh
            webRtcDsp.VadLikelihood = WebRTCAudioProcessor.VADLikelihood.Moderate;
            webRtcDsp.ReverseStreamDelayMs = 120;

            // MicAmplifier chạy sau WebRTC DSP để thanh trượt MicVolume điều chỉnh độ lớn truyền đi mượt mà
            micAmplifier = recorderGo.GetComponent<MicAmplifier>();
            if (micAmplifier == null) micAmplifier = recorderGo.AddComponent<MicAmplifier>();
            micAmplifier.AmplificationFactor = ComputeMicAmplification(micVolume);

            // Tự động khởi động lại thu âm khi người chơi rút/cắm tai nghe hoặc đổi thiết bị mặc định Windows
            audioChangesHandler = recorderGo.GetComponent<AudioChangesHandler>();
            if (audioChangesHandler == null) audioChangesHandler = recorderGo.AddComponent<AudioChangesHandler>();
            audioChangesHandler.HandleDeviceChange = true;

            punVoiceClient.PrimaryRecorder = voiceRecorder;
            punVoiceClient.AddRecorder(voiceRecorder);

            SyncRecorderAndAmplifier();
            Debug.Log("[OnlineVoiceChatManager] Đã khởi tạo Photon Voice 2 (Opus 48kHz / 64kbps / 20ms + WebRTC AEC3/NS/AGC/VAD).");
        }

        private static void ConfigureSpeakerAudioSource(AudioSource src)
        {
            if (src == null) return;
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;         // 2D Stereo trong trẻo
            src.priority = 64;             // Không tranh ưu tiên với nhạc nền BGM
            src.bypassEffects = false;
            src.bypassListenerEffects = true;
            src.bypassReverbZones = true;
            src.volume = 1.0f;
            src.mute = false;
        }

        private void HandleRemoteVoiceAdded(RemoteVoiceLink remoteVoice)
        {
            if (remoteVoice == null) return;
            if (subscribedRemoteVoices.Add(remoteVoice))
            {
                remoteVoice.FloatFrameDecoded += OnRemoteFloatFrameDecoded;
                remoteVoice.RemoteVoiceRemoved += () =>
                {
                    remoteVoice.FloatFrameDecoded -= OnRemoteFloatFrameDecoded;
                    subscribedRemoteVoices.Remove(remoteVoice);
                };
            }
        }

        private void HandleSpeakerLinked(Speaker speaker)
        {
            if (speaker == null) return;
            if (!speaker.gameObject.activeSelf) speaker.gameObject.SetActive(true);

            var src = speaker.GetComponent<AudioSource>();
            ConfigureSpeakerAudioSource(src);

            if (!activeSpeakers.Contains(speaker))
            {
                activeSpeakers.Add(speaker);
            }

            speaker.OnRemoteVoiceRemoveAction += HandleSpeakerRemoved;
            ApplySpeakerVolumeToAll();

            Debug.Log($"[OnlineVoiceChatManager] Đã kết nối Speaker cho luồng thoại đối thủ: {speaker.RemoteVoice}");
        }

        private void HandleSpeakerRemoved(Speaker speaker)
        {
            if (speaker != null)
            {
                speaker.OnRemoteVoiceRemoveAction -= HandleSpeakerRemoved;
                activeSpeakers.Remove(speaker);
            }
        }

        /// <summary>
        /// Tính biên độ sóng âm thanh từ khung PCM đã giải mã Opus của đối thủ để điều khiển đèn nháy Mic đối thủ.
        /// Thiết kế thread-safe hoàn toàn bằng trường volatile (không gọi Unity API trong callback này).
        /// </summary>
        private void OnRemoteFloatFrameDecoded(FrameOut<float> frame)
        {
            float[] buf = frame.Buf;
            if (buf == null || buf.Length == 0) return;

            int len = buf.Length;
            int stride = len >= 256 ? 4 : 1;
            float sumSq = 0f;
            float peak = 0f;
            int count = 0;

            for (int i = 0; i < len; i += stride)
            {
                float s = buf[i];
                float abs = s >= 0f ? s : -s;
                if (abs > peak) peak = abs;
                sumSq += s * s;
                count++;
            }

            if (count <= 0) return;
            float rms = (float)Math.Sqrt(sumSq / count);
            float lvl = rms * 2.8f + peak * 0.45f;
            if (lvl > 1f) lvl = 1f;
            else if (lvl < 0f) lvl = 0f;

            pendingRemoteLevel01 = lvl;
            hasPendingRemoteFrame = true;
        }

        private string[] GetCachedMicrophoneDevices(bool forceRefresh = false)
        {
            if (forceRefresh || cachedMicDevices == null || Time.unscaledTime >= nextMicDevicesRefreshTime)
            {
                nextMicDevicesRefreshTime = Time.unscaledTime + 5.0f;
                cachedMicDevices = Microphone.devices ?? Array.Empty<string>();
            }
            return cachedMicDevices;
        }

        public void LoadSettings()
        {
            isMicEnabled = PlayerPrefs.GetInt(PrefsMicEnabled, 1) == 1;
            isSpeakerEnabled = PlayerPrefs.GetInt(PrefsSpeakerEnabled, 1) == 1;
            micVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsMicVolume, 1.0f));
            speakerVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsSpeakerVolume, 1.0f));

            SyncRecorderAndAmplifier();
            ApplySpeakerVolumeToAll();
        }

        public void SetMicEnabled(bool enabled)
        {
            if (isMicEnabled == enabled) return;
            isMicEnabled = enabled;
            PlayerPrefs.SetInt(PrefsMicEnabled, isMicEnabled ? 1 : 0);
            PlayerPrefs.Save();

            if (!isMicEnabled)
            {
                localVoiceLevel01 = 0f;
            }

            SyncRecorderAndAmplifier();
            BroadcastLocalVoiceState();
            OnVoiceSettingsChanged?.Invoke();
        }

        public void ToggleMic()
        {
            SetMicEnabled(!isMicEnabled);
        }

        public void SetSpeakerEnabled(bool enabled)
        {
            if (isSpeakerEnabled == enabled) return;
            isSpeakerEnabled = enabled;
            PlayerPrefs.SetInt(PrefsSpeakerEnabled, isSpeakerEnabled ? 1 : 0);
            PlayerPrefs.Save();

            if (!isSpeakerEnabled)
            {
                remoteVoiceLevel01 = 0f;
                remoteTargetLevel01 = 0f;
            }

            ApplySpeakerVolumeToAll();
            BroadcastLocalVoiceState();
            OnVoiceSettingsChanged?.Invoke();
        }

        public void ToggleSpeaker()
        {
            SetSpeakerEnabled(!isSpeakerEnabled);
        }

        public void SetMicVolume(float volume01)
        {
            float clamped = Mathf.Clamp01(volume01);
            if (Mathf.Approximately(micVolume, clamped)) return;
            micVolume = clamped;
            PlayerPrefs.SetFloat(PrefsMicVolume, micVolume);
            PlayerPrefs.Save();

            if (micVolume <= 0.001f && isMicEnabled)
            {
                localVoiceLevel01 = 0f;
            }

            SyncRecorderAndAmplifier();
            OnVoiceSettingsChanged?.Invoke();
        }

        public void SetSpeakerVolume(float volume01)
        {
            float clamped = Mathf.Clamp01(volume01);
            if (Mathf.Approximately(speakerVolume, clamped)) return;
            speakerVolume = clamped;
            PlayerPrefs.SetFloat(PrefsSpeakerVolume, speakerVolume);
            PlayerPrefs.Save();

            ApplySpeakerVolumeToAll();
            OnVoiceSettingsChanged?.Invoke();
        }

        public void SetSimulatedVoiceLevels(float localLevel01, float remoteLevel01, bool remoteMicOn = true, bool remoteSpeakerOn = true)
        {
            simulatedLocalLevel01 = Mathf.Clamp01(localLevel01);
            simulatedRemoteLevel01 = Mathf.Clamp01(remoteLevel01);
            remoteMicEnabled = remoteMicOn;
            remoteSpeakerEnabled = remoteSpeakerOn;
        }

        private static float ComputeMicAmplification(float vol01)
        {
            // WebRTC AGC đã chuẩn hóa giọng nói về -3 dBFS, nên 100% tương ứng hệ số 1.0f tự nhiên không vỡ tiếng
            return Mathf.Clamp(vol01, 0f, 1.25f);
        }

        private void SyncRecorderAndAmplifier()
        {
            bool online = IsOnlineVoiceActive();
            bool wantTransmit = online && isMicEnabled && micVolume > 0.001f;

            if (micAmplifier != null)
            {
                micAmplifier.AmplificationFactor = ComputeMicAmplification(micVolume);
            }

            if (voiceRecorder != null)
            {
                voiceRecorder.TransmitEnabled = wantTransmit;
                // Đảm bảo bật ghi âm nếu đã vào phòng Voice nhưng Recorder chưa tự bật
                if (wantTransmit
                    && punVoiceClient != null
                    && punVoiceClient.Client != null
                    && punVoiceClient.Client.InRoom
                    && !voiceRecorder.RecordingEnabled)
                {
                    voiceRecorder.RecordingEnabled = true;
                }
            }
        }

        private void ApplySpeakerVolumeToAll()
        {
            float master = AudioManager.Instance != null
                ? AudioManager.Instance.MasterVolume
                : PlayerPrefs.GetFloat("Volume_Master", 1.0f);

            bool speakerActive = IsOnlineVoiceActive() && isSpeakerEnabled && speakerVolume > 0.001f;
            float effectiveMaster = Mathf.Max(master, 0.72f);
            float finalVolume = speakerActive ? Mathf.Clamp01(effectiveMaster * speakerVolume) : 0f;

            for (int i = activeSpeakers.Count - 1; i >= 0; i--)
            {
                Speaker spk = activeSpeakers[i];
                if (spk == null)
                {
                    activeSpeakers.RemoveAt(i);
                    continue;
                }

                AudioSource src = spk.GetComponent<AudioSource>();
                if (src != null)
                {
                    src.mute = !speakerActive;
                    src.volume = finalVolume;
                }
            }
        }

        private void BindNetworkManager()
        {
            if (networkMatchManager == null)
            {
                if (Time.unscaledTime < nextBindRetryTime) return;
                nextBindRetryTime = Time.unscaledTime + 1.0f;
                networkMatchManager = FindObjectOfType<NetworkMatchManager>();
            }
            if (networkMatchManager != null)
            {
                networkMatchManager.OnVoiceStateReceived -= HandleVoiceStateReceived;
                networkMatchManager.OnVoiceStateReceived += HandleVoiceStateReceived;
            }
        }

        private void UnbindNetworkManager()
        {
            if (networkMatchManager != null)
            {
                networkMatchManager.OnVoiceStateReceived -= HandleVoiceStateReceived;
            }
        }

        private bool IsOnlineVoiceActive()
        {
            if (UI.OnlineChatUI.ForceEnableForTest) return true;
            if (PhotonNetwork.InRoom) return true;
            if (networkMatchManager != null && networkMatchManager.IsOnlineMatch) return true;
            return false;
        }

        private void Update()
        {
            bool online = IsOnlineVoiceActive();

            if (!online)
            {
                if (wasOnlineLastFrame)
                {
                    wasOnlineLastFrame = false;
                    leftRoomAtTime = Time.unscaledTime;
                    remoteMicEnabled = true;
                    remoteSpeakerEnabled = true;
                    remoteAvatarIndex = -1;
                }

                if (voiceRecorder != null)
                {
                    voiceRecorder.TransmitEnabled = false;
                    if (voiceRecorder.RecordingEnabled)
                    {
                        voiceRecorder.RecordingEnabled = false;
                    }
                }

                // Giải phóng slot CCU Photon Voice sau khi đã rời phòng đấu (không tốn CCU khi ở sảnh hoặc chơi với AI)
                if (leftRoomAtTime > 0f
                    && Time.unscaledTime - leftRoomAtTime > 1.5f
                    && punVoiceClient != null
                    && punVoiceClient.Client != null
                    && punVoiceClient.Client.IsConnected
                    && !punVoiceClient.Client.InRoom
                    && punVoiceClient.ClientState == ClientState.ConnectedToMasterServer)
                {
                    leftRoomAtTime = -1f;
                    punVoiceClient.Disconnect();
                }

                localVoiceLevel01 = 0f;
                remoteVoiceLevel01 = 0f;
                remoteTargetLevel01 = 0f;
                hasPendingRemoteFrame = false;

                if (currentDuckingFactor > 0f)
                {
                    currentDuckingFactor = 0f;
                    if (AudioManager.Instance != null) AudioManager.Instance.SetVoiceDuckingFactor(0f);
                }

                ApplySpeakerVolumeToAll();
                return;
            }

            wasOnlineLastFrame = true;
            leftRoomAtTime = -1f;

            if (networkMatchManager == null) BindNetworkManager();

            SyncRecorderAndAmplifier();
            ApplySpeakerVolumeToAll();

            // Đồng bộ trạng thái icon Bật/Tắt Mic & Loa cho đối thủ mỗi 2 giây
            if (Time.unscaledTime >= nextStateSyncTime)
            {
                nextStateSyncTime = Time.unscaledTime + 2.0f;
                BroadcastLocalVoiceState();
            }

            // 1. Cập nhật biên độ giọng nói cục bộ từ Photon Voice LevelMeter & trạng thái truyền thực tế
            if (isMicEnabled && micVolume > 0.001f && voiceRecorder != null && voiceRecorder.IsCurrentlyTransmitting)
            {
                var meter = voiceRecorder.LevelMeter;
                float peak = meter != null ? meter.CurrentPeakAmp : 0.25f;
                float avg = meter != null ? meter.CurrentAvgAmp : 0.12f;
                float targetLocal = Mathf.Clamp01(Mathf.Max(peak * 1.45f + avg * 1.20f, 0.14f) * Mathf.Max(micVolume, 0.25f));
                float localSpeed = targetLocal > localVoiceLevel01 ? 26f : 10f;
                localVoiceLevel01 = Mathf.MoveTowards(localVoiceLevel01, targetLocal, Time.unscaledDeltaTime * localSpeed);
            }
            else
            {
                localVoiceLevel01 = Mathf.MoveTowards(localVoiceLevel01, 0f, Time.unscaledDeltaTime * 12f);
            }

            // 2. Cập nhật biên độ giọng nói đối thủ từ khung Opus đã giải mã
            if (hasPendingRemoteFrame)
            {
                hasPendingRemoteFrame = false;
                float decodedLvl = pendingRemoteLevel01;
                remoteTargetLevel01 = decodedLvl;
                lastRemoteFrameTime = Time.unscaledTime;
                if (decodedLvl > 0.03f && !remoteMicEnabled)
                {
                    remoteMicEnabled = true;
                }
            }

            if (Time.unscaledTime - lastRemoteFrameTime > 0.18f)
            {
                remoteTargetLevel01 = 0f;
            }
            float remoteSpeed = remoteTargetLevel01 > remoteVoiceLevel01 ? 28f : 10f;
            remoteVoiceLevel01 = Mathf.MoveTowards(remoteVoiceLevel01, remoteTargetLevel01, Time.unscaledDeltaTime * remoteSpeed);

            // 3. Auto-Ducking: hạ nhẹ nhạc nền BGM/SFX khi bật Mic hoặc khi đang đàm thoại
            if (AudioManager.Instance != null)
            {
                bool anyoneSpeaking = IsLocalSpeaking || IsRemoteSpeaking;
                float targetDuck = anyoneSpeaking ? 1.0f : (isMicEnabled ? 0.55f : 0f);
                float duckSpeed = targetDuck > currentDuckingFactor ? 12f : 4f;
                currentDuckingFactor = Mathf.MoveTowards(currentDuckingFactor, targetDuck, Time.unscaledDeltaTime * duckSpeed);
                AudioManager.Instance.SetVoiceDuckingFactor(currentDuckingFactor);
            }

            // 4. Nhật ký chẩn đoán định kỳ mỗi 10 giây khi đang trong phòng Voice
            if (Time.unscaledTime >= nextDiagnosticLogTime)
            {
                nextDiagnosticLogTime = Time.unscaledTime + 10.0f;
                if (punVoiceClient != null && punVoiceClient.Client != null)
                {
                    Debug.Log($"[OnlineVoiceChatManager] PhotonVoice State={punVoiceClient.ClientState} | InRoom={punVoiceClient.Client.InRoom} | Rec={voiceRecorder != null && voiceRecorder.RecordingEnabled} | Tx={voiceRecorder != null && voiceRecorder.IsCurrentlyTransmitting} | Speakers={activeSpeakers.Count} | FpsRx={punVoiceClient.FramesReceivedPerSecond:F1} | Lost={punVoiceClient.FramesLostPercent:F1}%");
                }
            }
        }

        private void BroadcastLocalVoiceState()
        {
            if (networkMatchManager != null)
            {
                networkMatchManager.SendVoiceState(isMicEnabled, isSpeakerEnabled);
            }
        }

        private void HandleVoiceStateReceived(int senderIndex, bool micOn, bool speakerOn)
        {
            bool changed = (remoteMicEnabled != micOn) || (remoteSpeakerEnabled != speakerOn);
            remoteMicEnabled = micOn;
            remoteSpeakerEnabled = speakerOn;
            if (!remoteMicEnabled)
            {
                remoteTargetLevel01 = 0f;
                remoteVoiceLevel01 = 0f;
            }

            if (changed)
            {
                OnVoiceSettingsChanged?.Invoke();
            }
        }
    }
}
