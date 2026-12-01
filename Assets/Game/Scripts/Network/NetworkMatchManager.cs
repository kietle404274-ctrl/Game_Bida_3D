using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;
using Game.Billiards.Core;
using Game.Billiards.Input;
using Game.Billiards.Match;
using Game.Billiards.Physics;
using Game.Billiards.Rules;
using Game.Billiards.UI;
using Game.Billiards.Camera;

namespace Game.Billiards.Network
{
    public class NetworkMatchManager : MonoBehaviourPunCallbacks, IOnEventCallback
    {
        public static NetworkMatchManager Instance { get; private set; }

        [Header("Tick Settings")]
        [Tooltip("Tần số đồng bộ tọa độ bi mỗi giây (tick/s)")]
        [SerializeField] private float networkTickRate = 20f; // 20 updates per second (50ms)

        [Header("Component References")]
        [SerializeField] private MatchStateManager matchStateManager;
        [SerializeField] private TurnManager turnManager;
        [SerializeField] private BallManager ballManager;
        [SerializeField] private ShotExecutor shotExecutor;
        [SerializeField] private PlayerInputController inputController;
        [SerializeField] private CueController cueController;
        [SerializeField] private CameraDirector cameraDirector;
        [SerializeField] private BallMovementMonitor movementMonitor;
        [SerializeField] private BallInHandController ballInHandController;

        private bool isOnlineMatch = false;
        private int localPlayerIndex = 0; // 0: Master (Host), 1: Client
        private float tickInterval;
        private float lastTickTime;
        private Coroutine ballInterpolationRoutine;

        private float lastAimSyncTime;
        private Vector3 lastSentAimDir = Vector3.zero;
        private float lastSentPower = -1f;
        private float lastSentElev = -1f;

        public bool IsOnlineMatch => isOnlineMatch;
        public bool IsMaster => PhotonNetwork.IsMasterClient;
        public int LocalPlayerIndex => localPlayerIndex;
        public bool IsMyTurn => !isOnlineMatch || (matchStateManager != null && matchStateManager.CurrentPlayerIndex == localPlayerIndex);

        /// <summary>Đối thủ đã rời phòng (thoát giữa trận hoặc sau khi trận kết thúc). Dùng để ẩn nút Chơi lại.</summary>
        public bool OpponentLeft { get; private set; }
        /// <summary>Tên của đối thủ vừa rời phòng/mất kết nối.</summary>
        public string OpponentLeftName { get; private set; }
        /// <summary>Máy cục bộ bị mất kết nối Photon giữa trận (bị xử thua).</summary>
        public bool LocalDisconnected { get; private set; }

        // Theo dõi chất lượng đường truyền & phát hiện hiện tượng khựng/delay do mạng yếu
        private float lastPacketReceivedTime;
        private float lastBallsSyncReceivedTime;
        private float clientBallsSettledWaitDuration;
        private float highPingDuration;

        /// <summary>Độ trễ mạng hiện tại (ms) tới máy chủ Photon.</summary>
        public int CurrentPingMs => PhotonNetwork.IsConnected ? PhotonNetwork.GetPing() : 999;

        /// <summary>Đang đứt kết nối mạng cục bộ hoặc chờ Photon timeout.</summary>
        public bool IsConnectionLostPending => isOnlineMatch &&
            (LocalDisconnected || !PhotonNetwork.IsConnected || Application.internetReachability == NetworkReachability.NotReachable);

        /// <summary>
        /// Trả về true khi đường truyền đang bị yếu/nghẽn gói tin khiến trận đấu bị khựng hoặc delay
        /// (VD: Ping > 220ms kéo dài, bi đã dừng > 1.1s mà chưa nhận gói kết quả từ Master, hoặc đang lăn bi mà hụt gói đồng bộ > 0.65s).
        /// </summary>
        public bool IsExperiencingNetworkDelay
        {
            get
            {
                if (!isOnlineMatch) return false;
                if (matchStateManager != null && matchStateManager.CurrentPhase == MatchPhase.MatchResult) return false;
                if (IsConnectionLostPending) return true;
                if (highPingDuration >= 1.0f) return true;
                if (clientBallsSettledWaitDuration >= 1.1f) return true;
                if (!IsMaster && matchStateManager != null && matchStateManager.CurrentPhase == MatchPhase.ShotInProgress
                    && clientBallsSettledWaitDuration < 0.2f
                    && (Time.unscaledTime - lastBallsSyncReceivedTime > 0.65f))
                {
                    return true;
                }
                return false;
            }
        }

        /// <summary>Client đã chạy dự đoán cú đánh cục bộ và đang chờ kết quả chính thức từ Master (bỏ qua sự kiện bi dừng cục bộ).</summary>
        public bool AwaitingMasterResult { get; private set; }

        /// <summary>Hạt giống tất định của trận đấu hiện tại để đồng bộ thứ tự 15 quả bi ngay trước khi chạy hoạt cảnh xếp khuôn (RackIntroSequence).</summary>
        public int ActiveMatchSeed { get; private set; } = 123456;

        // Phanh Từ Trường (bấm [F] lần 2): khóa tọa độ bi cái đã phanh trong ~1 RTT để các gói
        // EVENT_BALLS_SYNC cũ (gửi trước khi Master nhận lệnh phanh) không kéo lệch bi cái.
        private float cueManualStopUntil = -100f;
        private Vector3 cueManualStopPos;

        /// <summary>Ghi nhận bi cái vừa bị Phanh Từ Trường dừng tại stopPos (đồng bộ Online).</summary>
        public void NotifyCueBallManualStop(Vector3 stopPos)
        {
            if (!isOnlineMatch) return;
            cueManualStopPos = stopPos;
            cueManualStopUntil = Time.time + 0.45f;
            // Master là máy giữ quyền vật lý: phát ngay trạng thái mới để Client khớp tức thì
            if (IsMaster) BroadcastBallTransforms();
        }

        private bool IsCueManualStopLocked(int ballNum)
        {
            return ballNum == 0 && !IsMaster && Time.time < cueManualStopUntil;
        }

        public void ResetSyncStateForNewRack()
        {
            masterShotAcceptedAt = -100f;
            masterSimActive = false;
            masterSimStep = 0;
            clientLocalStrikeActive = false;
            clientRemoteStrikePending = false;
            AwaitingMasterResult = false;
            predictedBackup = null;
            pendingTurnResultData = null;
            ResetPredictionSim();
        }

        // Client: snapshot vị trí bi trước khi dự đoán, dùng để khôi phục nếu Master từ chối lệnh
        private struct PredictedBallBackup { public BallController ball; public Vector3 pos; public bool pocketed; }
        private PredictedBallBackup[] predictedBackup;

        // Đồng bộ theo BƯỚC VẬT LÝ: cả Master và Client đếm số FixedUpdate kể từ lúc bắt đầu cú đánh.
        // Master gửi kèm số bước; Client so vị trí Master với lịch sử của CHÍNH NÓ ở đúng bước đó => không phụ thuộc độ trễ mạng.
        private int masterSimStep;
        private bool masterSimActive;
        private bool clientSimActive;
        private bool clientRemoteStrikePending;
        private readonly List<Vector3[]> predPosHistory = new List<Vector3[]>();
        private readonly List<Vector3[]> predVelHistory = new List<Vector3[]>();
        private readonly HashSet<int> desyncedBalls = new HashSet<int>();

        // Bộ đệm gói đồng bộ (EVENT_BALLS_SYNC) khi bước vật lý của Master (masterStep) đi trước Client (do Master đánh sớm hơn ~1 lần trễ mạng)
        private readonly List<float[]> pendingSyncPackets = new List<float[]>();

        // Lưu các bi mà Master đã xác nhận rơi lỗ nhưng trên máy Client bi vẫn đang lăn tới miệng lỗ (chưa chạm miệng lỗ)
        // để dẫn hướng bi lăn vào đúng tâm lỗ 3D rồi mới gọi MarkPocketed.
        private struct PendingPocketInfo
        {
            public int pocketId;
            public Vector3 pocketPos;
            public int masterStep;
        }
        private readonly Dictionary<int, PendingPocketInfo> pendingPocketBalls = new Dictionary<int, PendingPocketInfo>();
        private static readonly List<int> pendingPocketRemoveBuffer = new List<int>(16);

        // Bộ đệm kết quả lượt (EVENT_TURN_RESULT) nếu gói kết quả về tới Client khi bi vào lỗ trên Client vẫn đang lăn nốt vài cm cuối tới miệng lỗ
        private ExitGames.Client.Photon.Hashtable pendingTurnResultData;
        private float pendingTurnResultReceivedTime;



        public event Action<string> OnMatchDisconnected;

        /// <summary>Client nhận snapshot thống kê trận từ Master.</summary>
        public event Action<float[]> OnStatsReceived;

        /// <summary>Sự kiện nhận tin nhắn chat thời gian thực: (senderPlayerIndex, senderName, messageText).</summary>
        public event Action<int, string, string> OnChatMessageReceived;

        /// <summary>Sự kiện nhận gói âm thanh đàm thoại (senderPlayerIndex, ulawAudioBytes).</summary>
        public event Action<int, byte[]> OnVoiceDataReceived;

        /// <summary>Sự kiện nhận trạng thái Mic/Loa của đối thủ (senderPlayerIndex, isMicEnabled, isSpeakerEnabled).</summary>
        public event Action<int, bool, bool> OnVoiceStateReceived;

        private float lastChatSendTime = -10f;
        private const float MinChatInterval = 0.30f;
        private const int MaxChatMessageLength = 120;

        public void BroadcastStats(float[] data)
        {
            if (!isOnlineMatch || !IsMaster || data == null) return;
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_STATS_SYNC, data, options, SendOptions.SendReliable);
        }

        private void Awake()
        {
            Instance = this;
        }

        public override void OnEnable()
        {
            Instance = this;
            base.OnEnable();
            PhotonNetwork.AddCallbackTarget(this);
        }

        public override void OnDisable()
        {
            base.OnDisable();
            PhotonNetwork.RemoveCallbackTarget(this);
        }

        public void Initialize(
            MatchStateManager stateMgr,
            TurnManager turnMgr,
            BallManager bMgr,
            ShotExecutor executor,
            PlayerInputController inputCtrl,
            CueController cueCtrl,
            CameraDirector camDir,
            BallMovementMonitor monitor,
            BallInHandController bihCtrl)
        {
            matchStateManager = stateMgr;
            turnManager = turnMgr;
            ballManager = bMgr;
            shotExecutor = executor;
            inputController = inputCtrl;
            cueController = cueCtrl;
            cameraDirector = camDir;
            movementMonitor = monitor;
            ballInHandController = bihCtrl;

            tickInterval = 1f / Mathf.Max(networkTickRate, 30f);

            var session = GameSession.Instance;
            isOnlineMatch = (session != null && session.CurrentGameMode == GameMode.OnlinePvP) || PhotonNetwork.InRoom;
            localPlayerIndex = PhotonNetwork.InRoom
                ? (PhotonNetwork.IsMasterClient ? 0 : 1)
                : ((session != null && session.CurrentGameMode == GameMode.OnlinePvP)
                    ? (session.IsOnlineMaster ? 0 : 1)
                    : 0);

            lastPacketReceivedTime = Time.unscaledTime;
            lastBallsSyncReceivedTime = Time.unscaledTime;
            clientBallsSettledWaitDuration = 0f;
            highPingDuration = 0f;

            if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.CustomProperties != null)
            {
                if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(NetworkConstants.PROP_SPIN_SEED, out object ssObj))
                {
                    try { ActiveMatchSeed = System.Convert.ToInt32(ssObj); } catch { }
                }
            }

            Debug.Log($"[NetworkMatchManager] Khởi tạo trận đấu mạng: IsOnline={isOnlineMatch}, LocalPlayerIndex={localPlayerIndex} ({(localPlayerIndex == 0 ? "Chủ phòng / Master" : "Khách / Client")})");

            if (isOnlineMatch)
            {
                // Đăng ký nhận sự kiện Shot từ PlayerInputController
                if (inputController != null)
                {
                    inputController.OnShotInitiated -= HandleLocalShotInitiated;
                    inputController.OnShotInitiated += HandleLocalShotInitiated;

                    inputController.OnCallShotChanged -= HandleLocalCallShotChanged;
                    inputController.OnCallShotChanged += HandleLocalCallShotChanged;
                }

                if (ballInHandController != null)
                {
                    ballInHandController.OnBallInHandConfirmed -= HandleLocalBallInHandConfirmed;
                    ballInHandController.OnBallInHandConfirmed += HandleLocalBallInHandConfirmed;

                    ballInHandController.OnBallInHandMoved -= HandleLocalBallInHandMoved;
                    ballInHandController.OnBallInHandMoved += HandleLocalBallInHandMoved;
                }

                if (matchStateManager != null)
                {
                    matchStateManager.OnPhaseChanged -= HandlePhaseChanged;
                    matchStateManager.OnPhaseChanged += HandlePhaseChanged;

                    matchStateManager.OnRackStarted -= HandleRackStarted;
                    matchStateManager.OnRackStarted += HandleRackStarted;
                }

                if (turnManager != null)
                {
                    turnManager.OnTurnChanged -= HandleTurnChanged;
                    turnManager.OnTurnChanged += HandleTurnChanged;
                }

                if (shotExecutor != null)
                {
                    shotExecutor.OnShotExecuted -= HandleShotExecutedForSync;
                    shotExecutor.OnShotExecuted += HandleShotExecutedForSync;
                }

                // Đồng bộ khuôn bi ván 1 và cập nhật quyền điều khiển theo lượt hiện tại
                HandleRackStarted();

                // Kiểm tra nếu đã xảy ra mất kết nối trong lúc LoadingScreen hoặc RackIntroSequence (trước khi Initialize chạy)
                if (LocalDisconnected || !PhotonNetwork.IsConnected || !PhotonNetwork.InRoom)
                {
                    ResolveLocalDisconnect("EarlyDisconnectDuringInit");
                }
                else if (OpponentLeft || (PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.PlayerCount < 2))
                {
                    ResolveOpponentDisconnect(OpponentLeftName);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (inputController != null)
            {
                inputController.OnShotInitiated -= HandleLocalShotInitiated;
                inputController.OnCallShotChanged -= HandleLocalCallShotChanged;
            }

            if (ballInHandController != null)
            {
                ballInHandController.OnBallInHandConfirmed -= HandleLocalBallInHandConfirmed;
                ballInHandController.OnBallInHandMoved -= HandleLocalBallInHandMoved;
            }

            if (matchStateManager != null)
            {
                matchStateManager.OnPhaseChanged -= HandlePhaseChanged;
                matchStateManager.OnRackStarted -= HandleRackStarted;
            }

            if (turnManager != null)
                turnManager.OnTurnChanged -= HandleTurnChanged;

            if (shotExecutor != null)
                shotExecutor.OnShotExecuted -= HandleShotExecutedForSync;
        }

        /// <summary>Cả hai máy: bắt đầu đếm bước vật lý ngay khi cú đánh được thực thi (Master: cú thật; Client: cú dự đoán hoặc cú thực thi theo lệnh Master).</summary>
        private void HandleShotExecutedForSync(ShotCommand cmd)
        {
            if (!isOnlineMatch) return;
            if (IsMaster)
            {
                masterSimStep = 0;
                masterSimActive = true;
            }
            else
            {
                predPosHistory.Clear();
                predVelHistory.Clear();
                desyncedBalls.Clear();
                pendingPocketBalls.Clear();
                clientSimActive = true;
            }
        }

        private void ResetPredictionSim()
        {
            clientSimActive = false;
            predPosHistory.Clear();
            predVelHistory.Clear();
            desyncedBalls.Clear();
            pendingSyncPackets.Clear();
            pendingPocketBalls.Clear();
        }

        private void FixedUpdate()
        {
            if (!isOnlineMatch) return;

            if (IsMaster)
            {
                if (!masterSimActive) return;
                if (matchStateManager != null && matchStateManager.CurrentPhase != MatchPhase.ShotInProgress)
                {
                    masterSimActive = false;
                    return;
                }
                masterSimStep++;
                return;
            }

            if (!clientSimActive || ballManager == null || ballManager.AllBalls == null) return;

            // FixedUpdate chạy TRƯỚC bước PhysX: trạng thái đang thấy = sau (history.Count) bước đã hoàn tất
            var balls = ballManager.AllBalls;
            var pos = new Vector3[16];
            var vel = new Vector3[16];
            for (int i = 0; i < balls.Length; i++)
            {
                var b = balls[i];
                if (b == null) continue;
                int n = b.BallNumber;
                if (n < 0 || n >= 16) continue;
                var rb = b.Rigidbody;
                pos[n] = rb != null ? rb.position : b.transform.position;
                vel[n] = rb != null ? rb.velocity : Vector3.zero;
            }
            predPosHistory.Add(pos);
            predVelHistory.Add(vel);

            // Khi Client vừa mô phỏng tới bước masterStep, áp dụng ngay gói đồng bộ tương ứng từ bộ đệm
            if (pendingSyncPackets.Count > 0)
            {
                for (int p = 0; p < pendingSyncPackets.Count; p++)
                {
                    float[] pkt = pendingSyncPackets[p];
                    int step = ExtractMasterStep(pkt);
                    if (step < 0 || step < predPosHistory.Count)
                    {
                        pendingSyncPackets.RemoveAt(p);
                        p--;
                        ApplyBallsSyncPacketImmediate(pkt);
                    }
                }
            }

            // Dẫn hướng & bắt lỗ tự nhiên cho các bi mà Master đã xác nhận rơi lỗ
            UpdatePendingPocketBalls();

            // Nếu gói kết quả lượt (EVENT_TURN_RESULT) đang chờ bi rơi nốt vào miệng lỗ trên Client
            if (pendingTurnResultData != null)
            {
                TryFlushPendingTurnResult();
            }
        }

        private void Update()
        {
            if (!isOnlineMatch) return;

            // Theo dõi thời gian Ping cao & thời gian chờ kết quả đồng bộ khi bi đã dừng
            float dt = Time.unscaledDeltaTime;
            if (CurrentPingMs > 220)
            {
                highPingDuration += dt;
            }
            else
            {
                highPingDuration = Mathf.MoveTowards(highPingDuration, 0f, dt * 2f);
            }

            if (!IsMaster && pendingTurnResultData != null)
            {
                TryFlushPendingTurnResult();
            }

            if (!IsMaster && matchStateManager != null && matchStateManager.CurrentPhase == MatchPhase.ShotInProgress)
            {
                bool ballsStopped = movementMonitor != null && movementMonitor.AreAllBallsResting;
                if (ballsStopped)
                {
                    clientBallsSettledWaitDuration += dt;
                }
                else
                {
                    clientBallsSettledWaitDuration = 0f;
                }
            }
            else
            {
                clientBallsSettledWaitDuration = 0f;
                lastBallsSyncReceivedTime = Time.unscaledTime;
            }

            // Master Client gửi tọa độ bi định kỳ khi các bi đang chuyển động
            if (IsMaster && matchStateManager != null && matchStateManager.CurrentPhase == MatchPhase.ShotInProgress)
            {
                if (Time.time - lastTickTime >= tickInterval)
                {
                    lastTickTime = Time.time;
                    BroadcastBallTransforms();
                }
            }

            // Đồng bộ hướng ngắm và lực kéo của cơ theo thời gian thực tới đối thủ (15 FPS)
            if (IsMyTurn && matchStateManager != null)
            {
                var phase = matchStateManager.CurrentPhase;
                if (phase == MatchPhase.Aiming || phase == MatchPhase.BreakSetup)
                {
                    if (Time.time - lastAimSyncTime >= 0.066f && cameraDirector != null && inputController != null)
                    {
                        Vector3 aim = cameraDirector.AimDirection;
                        float pwr = inputController.CurrentPower01;
                        float elev = cueController != null ? cueController.UserElevationDeg : 0f;

                        if (Vector3.Dot(aim, lastSentAimDir) < 0.9999f || Mathf.Abs(pwr - lastSentPower) > 0.005f || Mathf.Abs(elev - lastSentElev) > 0.1f)
                        {
                            lastAimSyncTime = Time.time;
                            lastSentAimDir = aim;
                            lastSentPower = pwr;
                            lastSentElev = elev;
                            SendAimSync(aim, pwr, elev);
                        }
                    }
                }
            }
        }

        private void HandlePhaseChanged(MatchPhase phase)
        {
            UpdateInputPermissions();
        }

        private void HandleTurnChanged(int newPlayerIndex)
        {
            if (cameraDirector != null) lastSentAimDir = cameraDirector.AimDirection;
            if (inputController != null) lastSentPower = inputController.CurrentPower01;
            if (cueController != null) lastSentElev = cueController.UserElevationDeg;
            UpdateInputPermissions();
        }

        public void UpdateInputPermissions()
        {
            if (!isOnlineMatch || inputController == null || matchStateManager == null) return;
            if (LagForBreakController.IsRunning) return;

            bool isMyTurn = (matchStateManager.CurrentPlayerIndex == localPlayerIndex);
            bool isAimPhase = (matchStateManager.CurrentPhase == MatchPhase.Aiming || 
                               matchStateManager.CurrentPhase == MatchPhase.BreakSetup || 
                               matchStateManager.CurrentPhase == MatchPhase.BallInHand);

            bool canControl = isMyTurn && isAimPhase;

            inputController.SetTurnActive(canControl);

            if (canControl)
            {
                if (ballManager != null && ballManager.CueBall != null)
                {
                    if (cameraDirector != null) cameraDirector.SetCueBallTarget(ballManager.CueBall.transform);
                    if (cueController != null) cueController.SetCueBallTarget(ballManager.CueBall.transform);
                }
                if (cueController != null && matchStateManager.CurrentPhase != MatchPhase.BallInHand)
                {
                    cueController.SetAimingState(true);
                    if (cameraDirector != null)
                    {
                        cueController.UpdateAim(cameraDirector.AimDirection, inputController.CurrentPower01);
                    }
                }
                if (cameraDirector != null && cameraDirector.CurrentState != CameraState.Aim && 
                    matchStateManager.CurrentPhase != MatchPhase.BallInHand)
                {
                    cameraDirector.SwitchToAimCamera();
                }
            }
            else
            {
                if (!isMyTurn)
                {
                    if (cameraDirector != null && cameraDirector.CurrentState != CameraState.OpponentView && 
                        matchStateManager.CurrentPhase != MatchPhase.ShotInProgress)
                    {
                        cameraDirector.SwitchToOpponentCamera();
                    }
                    if (cueController != null)
                    {
                        cueController.SetAimingState(false);
                    }
                }
            }
        }

        #region Shot Execution & Forwarding

        private void HandleLocalShotInitiated(ShotCommand command)
        {
            if (!isOnlineMatch) return;

            if (IsMaster)
            {
                // Master Client thực thi tại local và broadcast cho Client biết để diễn hoạt gậy cơ
                BroadcastShotCommand(command);
            }
            else
            {
                // Client KHÔNG được tự ý chạy vật lý (Rule 114)
                // Gửi ShotCommand tới Master Client để xin cấp phép thực thi (Rule 115)
                SendShotCommandToMaster(command);

                // Hiệu ứng hình ảnh + DỰ ĐOÁN: cơ đánh NGAY trên máy Client và bi lăn ngay bằng vật lý cục bộ.
                // Master vẫn là bên quyết định (kiểm luật, kết quả lượt) và sửa lại vị trí bi bằng gói đồng bộ.
                if (cueController != null)
                {
                    clientLocalStrikeActive = true;
                    cueController.SetAimingState(true);
                    cueController.SetElevation(command.cueElevationDeg);
                    cueController.UpdateAim(command.direction, command.power01);
                    cueController.TriggerStrikeAnimation(() =>
                    {
                        if (!clientLocalStrikeActive) return; // đã bị Master từ chối / kết quả đã về
                        if (cameraDirector != null)
                        {
                            cameraDirector.SwitchToShotFollowCamera(command.direction);
                        }
                        BeginPredictedShot(command);
                    });
                }
            }
        }

        /// <summary>Client: lưu vị trí bi rồi chạy cú đánh dự đoán bằng vật lý cục bộ. Nếu không đánh được thì để Master xử lý như trước.</summary>
        private void BeginPredictedShot(ShotCommand command)
        {
            if (shotExecutor == null || ballManager == null || ballManager.AllBalls == null) return;
            if (!shotExecutor.CanExecuteShot()) return;

            var balls = ballManager.AllBalls;
            predictedBackup = new PredictedBallBackup[balls.Length];
            for (int i = 0; i < balls.Length; i++)
            {
                var b = balls[i];
                predictedBackup[i] = new PredictedBallBackup
                {
                    ball = b,
                    pos = b != null ? b.transform.position : Vector3.zero,
                    pocketed = b != null && b.IsPocketed
                };
            }

            if (shotExecutor.ExecuteShot(command))
            {
                AwaitingMasterResult = true;
            }
            else
            {
                predictedBackup = null;
            }
        }

        /// <summary>Client: Master từ chối lệnh -> đưa các bi về đúng vị trí trước cú đánh dự đoán.</summary>
        private void RestorePredictedBalls()
        {
            if (predictedBackup != null)
            {
                for (int i = 0; i < predictedBackup.Length; i++)
                {
                    var e = predictedBackup[i];
                    if (e.ball == null || e.pocketed) continue;
                    e.ball.ResetTo(e.pos, Quaternion.identity);
                }
                predictedBackup = null;
            }
            if (movementMonitor != null) movementMonitor.ResetToResting();
            if (cameraDirector != null) cameraDirector.ClearPocketCameraLock();
            AwaitingMasterResult = false;
            ResetPredictionSim();
        }

        private void SendShotCommandToMaster(ShotCommand command)
        {
            object[] payload = PackShotCommand(command);
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_SHOT_COMMAND, payload, options, SendOptions.SendReliable);
            Debug.Log("[NetworkMatchManager] [Client] Đã gửi ShotCommand tới Master Client thẩm định.");
        }

        private void BroadcastShotCommand(ShotCommand command)
        {
            object[] payload = PackShotCommand(command);
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_SHOT_COMMAND, payload, options, SendOptions.SendReliable);
            Debug.Log("[NetworkMatchManager] [Master] Đã broadcast ShotCommand tới Client.");
        }

        private object[] PackShotCommand(ShotCommand cmd)
        {
            Vector3 cuePos = (ballManager != null && ballManager.CueBall != null)
                ? ballManager.CueBall.transform.position
                : Vector3.zero;
            return new object[]
            {
                cmd.shooterActorId,
                cmd.direction.x, cmd.direction.y, cmd.direction.z,
                cmd.power01,
                cmd.cueContact01.x, cmd.cueContact01.y,
                cmd.calledBallNumber,
                cmd.calledPocketId,
                cmd.calledSafety,
                matchStateManager != null ? matchStateManager.State.turnSequence : 0,
                cmd.cueElevationDeg,
                cuePos.x, cuePos.y, cuePos.z
            };
        }

        private ShotCommand UnpackShotCommand(object[] data)
        {
            int actor = (int)data[0];
            Vector3 dir = new Vector3((float)data[1], (float)data[2], (float)data[3]);
            float power = (float)data[4];
            Vector2 contact = new Vector2((float)data[5], (float)data[6]);
            int ball = (int)data[7];
            int pocket = (int)data[8];
            bool safety = (bool)data[9];

            // Phần tử 11 = góc nâng cơ (gói cũ không có => 0)
            float elevation = (data.Length > 11 && data[11] is float e) ? e : 0f;

            return new ShotCommand(actor, dir, power, contact, ball, pocket, safety, 0, elevation);
        }

        #endregion

        #region Ball Synchronization (Master -> Client)

        private void BroadcastBallTransforms()
        {
            if (ballManager == null || ballManager.AllBalls == null) return;

            var balls = ballManager.AllBalls;
            // Đóng gói: [count, (ballNum, px, py, pz, vx, vy, vz, pocketed)...]
            List<float> stream = new List<float>(balls.Length * 8 + 1);
            stream.Add(balls.Length);

            for (int i = 0; i < balls.Length; i++)
            {
                var ball = balls[i];
                if (ball == null) continue;

                Vector3 pos = ball.Rigidbody != null ? ball.Rigidbody.position : ball.transform.position;
                Vector3 vel = ball.Rigidbody != null ? ball.Rigidbody.velocity : Vector3.zero;
                stream.Add(ball.BallNumber);
                stream.Add(pos.x);
                stream.Add(pos.y);
                stream.Add(pos.z);
                stream.Add(vel.x);
                stream.Add(vel.y);
                stream.Add(vel.z);
                stream.Add(ball.IsPocketed ? 1f : 0f);
            }

            // Phần tử cuối: số bước vật lý Master đã chạy từ lúc đánh (Client dùng để so sánh đúng bước)
            stream.Add(masterSimStep);

            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_BALLS_SYNC, stream.ToArray(), options, SendOptions.SendUnreliable);
        }

        private static int ExtractMasterStep(float[] stream)
        {
            if (stream == null || stream.Length < 1) return -1;
            int count = Mathf.RoundToInt(stream[0]);
            int stride = 8;
            return stream.Length == 1 + count * stride + 1
                ? Mathf.RoundToInt(stream[1 + count * stride])
                : -1;
        }

        private bool TryFindNearestPocket(Vector3 worldPos, out int pocketId, out Vector3 pocketPos, out float distXZ)
        {
            pocketId = -1;
            pocketPos = worldPos;
            distXZ = float.MaxValue;

            var tw = ballManager != null ? ballManager.TableWrapper : null;
            if (tw == null || tw.Pockets == null || tw.Pockets.Length == 0)
                return false;

            Vector2 pXZ = new Vector2(worldPos.x, worldPos.z);
            for (int i = 0; i < tw.Pockets.Length; i++)
            {
                var p = tw.Pockets[i];
                if (p == null) continue;
                Vector2 pkXZ = new Vector2(p.PocketPosition.x, p.PocketPosition.z);
                float d = Vector2.Distance(pXZ, pkXZ);
                if (d < distXZ)
                {
                    distXZ = d;
                    pocketId = p.PocketId;
                    pocketPos = p.PocketPosition;
                }
            }
            return pocketId >= 0;
        }

        private void UpdatePendingPocketBalls()
        {
            if (pendingPocketBalls.Count == 0 || ballManager == null) return;
            pendingPocketRemoveBuffer.Clear();

            foreach (var kv in pendingPocketBalls)
            {
                int ballNum = kv.Key;
                PendingPocketInfo info = kv.Value;
                var ball = ballManager.GetBall(ballNum);
                if (ball == null || ball.IsPocketed)
                {
                    pendingPocketRemoveBuffer.Add(ballNum);
                    continue;
                }

                Vector2 ballXZ = new Vector2(ball.transform.position.x, ball.transform.position.z);
                Vector2 pocketXZ = new Vector2(info.pocketPos.x, info.pocketPos.z);
                Vector2 toPocket = pocketXZ - ballXZ;
                float dist = toPocket.magnitude;

                if (dist <= 0.115f)
                {
                    ball.MarkPocketed(info.pocketId, info.pocketPos);
                    if (Audio.AudioManager.Instance != null)
                    {
                        Audio.AudioManager.Instance.PlayPocketDrop();
                    }
                    pendingPocketRemoveBuffer.Add(ballNum);
                    continue;
                }

                var rbd = ball.Rigidbody;
                if (rbd != null)
                {
                    if (rbd.isKinematic) rbd.isKinematic = false;
                    Vector3 dir3D = new Vector3(toPocket.x, 0f, toPocket.y).normalized;
                    float curSpeed = new Vector2(rbd.velocity.x, rbd.velocity.z).magnitude;
                    float speedTowardPocket = Vector3.Dot(rbd.velocity, dir3D);
                    float guideSpeed = Mathf.Clamp(Mathf.Max(curSpeed, 4.2f), 3.8f, 11.5f);
                    if (speedTowardPocket < guideSpeed * 0.9f || Vector3.Dot(rbd.velocity.normalized, dir3D) < 0.94f)
                    {
                        rbd.velocity = dir3D * guideSpeed;
                        const float r = 0.02855f;
                        rbd.angularVelocity = new Vector3(rbd.velocity.z / r, 0f, -rbd.velocity.x / r);
                    }
                }
            }

            for (int i = 0; i < pendingPocketRemoveBuffer.Count; i++)
            {
                pendingPocketBalls.Remove(pendingPocketRemoveBuffer[i]);
            }
        }

        private void ApplyBallsSyncPacket(float[] stream)
        {
            if (ballManager == null || stream == null || stream.Length < 1) return;

            int masterStep = ExtractMasterStep(stream);
            // Nếu Client đang trong hoạt ảnh thọc cơ của Master (chưa chạm bi) hoặc bước vật lý của Master
            // đi trước bước vật lý hiện tại của Client -> xếp vào hàng đợi đệm theo bước để không kéo bi sớm
            if (clientRemoteStrikePending || (clientSimActive && masterStep >= 0 && masterStep >= predPosHistory.Count))
            {
                if (pendingSyncPackets.Count >= 24)
                {
                    pendingSyncPackets.RemoveAt(0);
                }
                pendingSyncPackets.Add(stream);
                return;
            }

            ApplyBallsSyncPacketImmediate(stream);
        }

        private void ApplyBallsSyncPacketImmediate(float[] stream)
        {
            if (ballManager == null || stream == null || stream.Length < 1) return;

            int count = Mathf.RoundToInt(stream[0]);
            int stride = 8;
            int idx = 1;
            float lagComp = AwaitingMasterResult
                ? Mathf.Clamp(PhotonNetwork.GetPing() * 0.001f, 0f, 0.4f)
                : Mathf.Clamp(PhotonNetwork.GetPing() * 0.0005f, 0f, 0.15f);

            int masterStep = stream.Length == 1 + count * stride + 1 ? Mathf.RoundToInt(stream[1 + count * stride]) : -1;
            // Bật đối chiếu theo đúng bước vật lý (step-based reconciliation) cho CẢ lượt Master đánh lẫn lượt Client đánh
            bool reconcile = clientSimActive && masterStep >= 0 && masterStep < predPosHistory.Count;

            for (int i = 0; i < count; i++)
            {
                if (idx + stride > stream.Length) break;

                int ballNum = Mathf.RoundToInt(stream[idx]);
                Vector3 targetPos = new Vector3(stream[idx + 1], stream[idx + 2], stream[idx + 3]);
                Vector3 targetVel = new Vector3(stream[idx + 4], stream[idx + 5], stream[idx + 6]);
                bool pocketed = stream[idx + 7] > 0.5f;

                var ball = ballManager.GetBall(ballNum);
                if (ball != null && IsCueManualStopLocked(ballNum) && !ball.IsPocketed)
                {
                    // Giữ bi cái đứng yên tại tọa độ phanh, bỏ qua gói đồng bộ cũ
                    var crb = ball.Rigidbody;
                    if (crb != null && !crb.isKinematic)
                    {
                        crb.position = cueManualStopPos;
                        crb.velocity = Vector3.zero;
                        crb.angularVelocity = Vector3.zero;
                    }
                    ball.transform.position = cueManualStopPos;
                    idx += stride;
                    continue;
                }
                if (ball != null)
                {
                    if (pocketed && !ball.IsPocketed)
                    {
                        if (!TryFindNearestPocket(targetPos, out int nearPid, out Vector3 nearPPos, out _))
                        {
                            TryFindNearestPocket(ball.transform.position, out nearPid, out nearPPos, out _);
                        }

                        float clientDistToPocket = Vector2.Distance(
                            new Vector2(ball.transform.position.x, ball.transform.position.z),
                            new Vector2(nearPPos.x, nearPPos.z));

                        // Chỉ cho bi rơi xuống lỗ khi quả bi trên màn hình Client đã thực sự lăn tới miệng lỗ (<= 12.5cm)
                        if (clientDistToPocket <= 0.125f)
                        {
                            pendingPocketBalls.Remove(ballNum);
                            ball.MarkPocketed(nearPid, nearPPos);
                            if (Audio.AudioManager.Instance != null)
                            {
                                Audio.AudioManager.Instance.PlayPocketDrop();
                            }
                        }
                        else
                        {
                            pendingPocketBalls[ballNum] = new PendingPocketInfo
                            {
                                pocketId = nearPid,
                                pocketPos = nearPPos,
                                masterStep = masterStep
                            };
                            UpdatePendingPocketBalls();
                        }
                    }
                    else if (!ball.IsPocketed)
                    {
                        if (pendingPocketBalls.ContainsKey(ballNum))
                        {
                            idx += stride;
                            continue;
                        }

                        var rbd = ball.Rigidbody;
                        if (rbd != null)
                        {
                            if (rbd.isKinematic) rbd.isKinematic = false;

                            if (reconcile && ballNum >= 0 && ballNum < 16)
                            {
                                Vector3 rerr = targetPos - predPosHistory[masterStep][ballNum];
                                rerr.y = 0f;
                                float e = rerr.magnitude;
                                int stepsAhead = Mathf.Max(0, (predPosHistory.Count - 1) - masterStep);

                                if (e > 0.14f)
                                {
                                    if (stepsAhead == 0)
                                    {
                                        Vector3 sp = new Vector3(targetPos.x, rbd.position.y, targetPos.z);
                                        rbd.position = sp;
                                        ball.transform.position = sp;
                                        rbd.velocity = targetVel;
                                        predPosHistory[masterStep][ballNum] = sp;
                                        predVelHistory[masterStep][ballNum] = targetVel;
                                    }
                                    else
                                    {
                                        Vector3 hv = predVelHistory[masterStep][ballNum];
                                        Vector3 dv = new Vector3(targetVel.x - hv.x, 0f, targetVel.z - hv.z);
                                        rbd.position += rerr;
                                        ball.transform.position += rerr;
                                        rbd.velocity += dv;
                                        for (int h = masterStep; h < predPosHistory.Count; h++)
                                        {
                                            predPosHistory[h][ballNum] += rerr;
                                            predVelHistory[h][ballNum] += dv;
                                        }
                                    }
                                }
                                else if (e > 0.004f && !ball.RecentlyBounced(0.16f))
                                {
                                    Vector3 d = rerr * 0.5f;
                                    Vector3 hv = predVelHistory[masterStep][ballNum];
                                    Vector3 dv = new Vector3(targetVel.x - hv.x, 0f, targetVel.z - hv.z) * 0.5f;
                                    rbd.position += d;
                                    ball.transform.position += d;
                                    rbd.velocity += dv;
                                    for (int h = masterStep; h < predPosHistory.Count; h++)
                                    {
                                        predPosHistory[h][ballNum] += d;
                                        predVelHistory[h][ballNum] += dv;
                                    }
                                }
                                idx += stride;
                                continue;
                            }

                            // Nếu quả bi trên máy Client vừa nảy khỏi băng/bi khác (< 0.16s) mà gói tin cũ của Master
                            // vẫn mang vận tốc hướng ngược lại (trước thời điểm nảy), bỏ qua bước kéo ngược để tránh va chạm đúp.
                            if (ball.RecentlyBounced(0.16f) &&
                                rbd.velocity.sqrMagnitude > 0.01f &&
                                targetVel.sqrMagnitude > 0.01f &&
                                Vector3.Dot(rbd.velocity, targetVel) < 0f)
                            {
                                idx += stride;
                                continue;
                            }

                            // Fallback khi gói không có masterStep hợp lệ
                            Vector3 predictedPos = targetPos + new Vector3(targetVel.x, 0f, targetVel.z) * lagComp;
                            Vector3 err = predictedPos - ball.transform.position;
                            err.y = 0f;

                            if (err.magnitude > 0.25f)
                            {
                                rbd.position = predictedPos;
                                ball.transform.position = predictedPos;
                                rbd.velocity = targetVel;
                            }
                            else if (targetVel.sqrMagnitude < 0.0001f && err.sqrMagnitude < 0.000009f)
                            {
                                // Bi nghỉ và đã gần đích: không động vào để tránh rung vi mô
                            }
                            else
                            {
                                rbd.velocity = targetVel + err * 6f;
                            }
                        }
                    }
                }

                idx += stride;
            }
        }

        #endregion

        #region Turn Result Broadcast (Master -> Client)

        public void BroadcastTurnOutcome(ShotResult result)
        {
            if (!isOnlineMatch || !IsMaster || matchStateManager == null) return;
            masterShotAcceptedAt = -100f; // lượt đã kết thúc: cho phép nhận lệnh đánh mới

            // Đóng gói MatchState delta và kết quả lượt đánh
            var state = matchStateManager.State;
            bool wasBreakShot = turnManager != null && turnManager.LastShotWasBreak;
            bool headStringOnly = false;
            ExitGames.Client.Photon.Hashtable outcomeData = new ExitGames.Client.Photon.Hashtable
            {
                { "phase", (int)state.phase },
                { "currentPlayer", state.currentPlayerIndex },
                { "turnSeq", state.turnSequence },
                { "tableOpen", state.tableOpen },
                { "pAGroup", (int)state.playerAGroup },
                { "pBGroup", (int)state.playerBGroup },
                { "pAWins", state.playerARackWins },
                { "pBWins", state.playerBRackWins },
                { "foul", (int)result.foul },
                { "rackEnded", result.rackEnded },
                { "outcome", (int)result.outcome },
                { "breakPocketed", (result.pocketedBalls != null ? result.pocketedBalls.FindAll(b => b >= 1 && b <= 15).Count : 0) },
                // Cú khai cuộc / đặt bi sau lỗi khai cuộc phải tính TRƯỚC khi turnSequence tăng (SwitchTurn/IncrementTurnSequence đều ++)
                { "wasBreak", wasBreakShot },
                { "headString", headStringOnly },
                { "timeoutStreak", turnManager != null ? turnManager.LastExpiredTimeoutStreak : 0 },
                { "afkForfeitWinner", turnManager != null ? turnManager.LastAfkForfeitWinner : -1 },
                // Thời điểm Master gói gửi (giây mạng Photon) để Client bù trễ cho đồng hồ lượt
                { "tSent", PhotonNetwork.Time }
            };

            // Đóng gói snapshot tọa độ chính xác của 16 bi
            if (ballManager != null && ballManager.AllBalls != null)
            {
                var balls = ballManager.AllBalls;
                List<float> snap = new List<float>(balls.Length * 5);
                for (int i = 0; i < balls.Length; i++)
                {
                    var b = balls[i];
                    if (b == null) continue;
                    snap.Add(b.BallNumber);
                    snap.Add(b.transform.position.x);
                    snap.Add(b.transform.position.y);
                    snap.Add(b.transform.position.z);
                    snap.Add(b.IsPocketed ? 1f : 0f);
                }
                outcomeData.Add("ballSnap", snap.ToArray());
            }

            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_TURN_RESULT, outcomeData, options, SendOptions.SendReliable);
            Debug.Log($"[NetworkMatchManager] [Master] Đã broadcast EVENT_TURN_RESULT (NextPlayer: {state.currentPlayerIndex}, Phase: {state.phase})");
        }

        private void TryFlushPendingTurnResult()
        {
            if (pendingTurnResultData == null) return;
            UpdatePendingPocketBalls();

            bool timedOut = (Time.unscaledTime - pendingTurnResultReceivedTime) >= 0.45f;
            if ((!clientRemoteStrikePending && pendingPocketBalls.Count == 0) || timedOut)
            {
                var data = pendingTurnResultData;
                pendingTurnResultData = null;
                ApplyTurnResultPacketImmediate(data);
            }
        }

        private void ApplyTurnResultPacket(ExitGames.Client.Photon.Hashtable data)
        {
            if (matchStateManager == null || data == null) return;

            // Kiểm tra xem có quả bi nào mà Master báo đã rơi lỗ nhưng trên máy Client vẫn đang trên đường lăn tới miệng lỗ
            if (data.TryGetValue("ballSnap", out object snapCheckObj) && ballManager != null)
            {
                float[] snap = (float[])snapCheckObj;
                int stride = 5;
                for (int i = 0; i < snap.Length; i += stride)
                {
                    int num = Mathf.RoundToInt(snap[i]);
                    Vector3 pos = new Vector3(snap[i + 1], snap[i + 2], snap[i + 3]);
                    bool pocketed = snap[i + 4] > 0.5f;
                    if (!pocketed) continue;

                    var ball = ballManager.GetBall(num);
                    if (ball != null && !ball.IsPocketed)
                    {
                        if (!TryFindNearestPocket(pos, out int nearPid, out Vector3 nearPPos, out _))
                        {
                            TryFindNearestPocket(ball.transform.position, out nearPid, out nearPPos, out _);
                        }
                        float distToPocket = Vector2.Distance(
                            new Vector2(ball.transform.position.x, ball.transform.position.z),
                            new Vector2(nearPPos.x, nearPPos.z));

                        if (distToPocket <= 0.125f)
                        {
                            pendingPocketBalls.Remove(num);
                            ball.MarkPocketed(nearPid, nearPPos);
                            if (Audio.AudioManager.Instance != null)
                            {
                                Audio.AudioManager.Instance.PlayPocketDrop();
                            }
                        }
                        else if (!pendingPocketBalls.ContainsKey(num))
                        {
                            pendingPocketBalls[num] = new PendingPocketInfo
                            {
                                pocketId = nearPid,
                                pocketPos = nearPPos,
                                masterStep = predPosHistory.Count
                            };
                        }
                    }
                }
            }

            if (clientRemoteStrikePending || pendingPocketBalls.Count > 0)
            {
                UpdatePendingPocketBalls();
                pendingTurnResultData = data;
                pendingTurnResultReceivedTime = Time.unscaledTime;
                return;
            }

            ApplyTurnResultPacketImmediate(data);
        }

        private void ApplyTurnResultPacketImmediate(ExitGames.Client.Photon.Hashtable data)
        {
            if (matchStateManager == null || data == null) return;
            pendingTurnResultData = null;

            var state = matchStateManager.State;
            // Hết lượt: xóa marker lỗ đã chỉ định của người vừa đánh trên máy người xem
            if (VFX.VFXManager.Instance != null) VFX.VFXManager.Instance.SetPocketCallMarker(Vector3.zero, false);
            clientLocalStrikeActive = false; // Kết quả lượt đã về: cú đánh cục bộ đã được Master xử lý xong
            clientRemoteStrikePending = false;
            AwaitingMasterResult = false;
            ResetPredictionSim();
            predictedBackup = null;
            MatchPhase targetPhase = (MatchPhase)Convert.ToInt32(data["phase"]);
            state.currentPlayerIndex = Convert.ToInt32(data["currentPlayer"]);
            state.turnSequence = Convert.ToInt32(data["turnSeq"]);
            state.tableOpen = (bool)data["tableOpen"];
            state.playerAGroup = (PlayerGroup)Convert.ToInt32(data["pAGroup"]);
            state.playerBGroup = (PlayerGroup)Convert.ToInt32(data["pBGroup"]);
            state.playerARackWins = Convert.ToInt32(data["pAWins"]);
            state.playerBRackWins = Convert.ToInt32(data["pBWins"]);

            // Snap chính xác vị trí 16 bi
            if (data.TryGetValue("ballSnap", out object snapObj) && ballManager != null)
            {
                float[] snap = (float[])snapObj;
                int stride = 5;
                for (int i = 0; i < snap.Length; i += stride)
                {
                    int num = Mathf.RoundToInt(snap[i]);
                    Vector3 pos = new Vector3(snap[i + 1], snap[i + 2], snap[i + 3]);
                    bool pocketed = snap[i + 4] > 0.5f;

                    var ball = ballManager.GetBall(num);
                    if (ball != null)
                    {
                        if (pocketed)
                        {
                            if (!ball.IsPocketed)
                            {
                                if (!TryFindNearestPocket(pos, out int nearPid, out Vector3 nearPPos, out _))
                                {
                                    TryFindNearestPocket(ball.transform.position, out nearPid, out nearPPos, out _);
                                }
                                ball.transform.position = new Vector3(nearPPos.x, ball.transform.position.y, nearPPos.z);
                                ball.MarkPocketed(nearPid, nearPPos);
                            }
                        }
                        else
                        {
                            if (ball.IsPocketed || !ball.gameObject.activeSelf)
                            {
                                ball.ResetTo(pos, Quaternion.identity);
                            }
                            else
                            {
                                ball.transform.position = pos;
                                if (ball.Rigidbody != null)
                                {
                                    if (ball.Rigidbody.isKinematic)
                                    {
                                        ball.Rigidbody.isKinematic = false;
                                    }
                                    ball.Rigidbody.velocity = Vector3.zero;
                                    ball.Rigidbody.angularVelocity = Vector3.zero;
                                }
                            }
                        }
                    }
                }
            }

            FoulType foul = (FoulType)Convert.ToInt32(data["foul"]);
            bool rackEnded = (bool)data["rackEnded"];
            int timeoutStreak = data.ContainsKey("timeoutStreak") ? Convert.ToInt32(data["timeoutStreak"]) : 0;
            int afkForfeitWinner = data.ContainsKey("afkForfeitWinner") ? Convert.ToInt32(data["afkForfeitWinner"]) : -1;

            if (turnManager != null)
            {
                turnManager.SetClientTurnOutcome(foul, timeoutStreak, afkForfeitWinner);
            }

            if (foul == FoulType.ShotClockExpired && ballInHandController != null)
            {
                ballInHandController.SetBreakPlacementVisuals(false);
                if (ballInHandController.IsActive)
                {
                    ballInHandController.CancelBallInHand();
                }
            }

            if (afkForfeitWinner == 0 || afkForfeitWinner == 1)
            {
                int loserIdx = 1 - afkForfeitWinner;
                bool isLocalLoser = (loserIdx == localPlayerIndex);
                string loserName = GetPlayerDisplayName(loserIdx);
                FoulPopupUI.ShowIdleTimeoutForfeit(isLocalLoser, loserName);
                matchStateManager.RecordMatchWon(afkForfeitWinner);
                var hudForfeit = GameplayHUD.Instance != null ? GameplayHUD.Instance : FindObjectOfType<GameplayHUD>();
                if (hudForfeit != null) hudForfeit.RefreshAllUI();
                UpdateInputPermissions();
                return;
            }

            if (foul != FoulType.None && !rackEnded)
            {
                if (foul == FoulType.ShotClockExpired && timeoutStreak == 1)
                {
                    FoulPopupUI.ShowIdleTimeoutWarning();
                }
                else
                {
                    FoulPopupUI.Show(foul);
                }
            }
            else
            {
                int breakPocketed = data.ContainsKey("breakPocketed") ? Convert.ToInt32(data["breakPocketed"]) : 0;
                bool wasBreakShot = data.ContainsKey("wasBreak") && (bool)data["wasBreak"];
                if (wasBreakShot && breakPocketed > 0)
                {
                    bool isLocalShooter = (state.currentPlayerIndex == localPlayerIndex);
                    string nextTurnSubtitle = isLocalShooter
                        ? LocalizationManager.Get("turn_your_turn")
                        : LocalizationManager.Format("turn_banner_opponent_sub_simple", state.players[state.currentPlayerIndex].displayName);

                    FoulPopupUI.ShowBreakSuccess(
                        LocalizationManager.Get("break_ball_pocketed_title"),
                        nextTurnSubtitle,
                        2.4f
                    );
                }
            }

            if (rackEnded)
            {
                // Master đã gửi tỉ số GỒM ván vừa thắng: chỉ chuyển phase/sự kiện, không cộng điểm lần nữa
                RackOutcome outcome = (RackOutcome)Convert.ToInt32(data["outcome"]);
                matchStateManager.ApplyRackEndFromMaster(outcome == RackOutcome.PlayerAWins ? 0 : 1);
            }
            else
            {
                // Giải phóng trạng thái bắn và trạng thái chuyển động của Client khi nhận kết quả authoritative từ Master
                if (inputController != null)
                {
                    inputController.ResetShotState();
                }
                if (movementMonitor != null)
                {
                    movementMonitor.ResetToResting();
                }

                if (turnManager != null)
                {
                    turnManager.RaiseTurnChanged(state.currentPlayerIndex);
                }

                matchStateManager.SetPhase(targetPhase);
                state.phase = targetPhase;

                if (turnManager != null && TurnManager.IsTimedTurnPhase(targetPhase) && !Skills.SkillMatchController.IsGameplayInputLocked)
                {
                    // Luôn khởi động mới đồng hồ lượt trên Client (kể cả khi phase trước đó đã là BallInHand/Aiming nên SetPhase không phát lại sự kiện)
                    turnManager.StartShotTimer();

                    // Bù độ trễ mạng cho đồng hồ lượt: Client bắt đầu đếm muộn hơn Master ~1 lần trễ gói
                    if (data.ContainsKey("tSent") && data["tSent"] is double tSent)
                    {
                        float elapsed = (float)(PhotonNetwork.Time - tSent);
                        if (elapsed > 0f && elapsed < 3f) turnManager.CompensateShotTimer(elapsed);
                    }
                }

                if (targetPhase == MatchPhase.BallInHand && ballInHandController != null)
                {
                    bool headString = data.ContainsKey("headString") && (bool)data["headString"];
                    ballInHandController.EnterBallInHand(headString);
                }
                else if (targetPhase == MatchPhase.Aiming)
                {
                    if (ballInHandController != null && ballInHandController.IsActive)
                    {
                        ballInHandController.CancelBallInHand();
                    }
                    if (state.currentPlayerIndex == localPlayerIndex)
                    {
                        if (cameraDirector != null && cameraDirector.CurrentState != CameraState.Aim)
                        {
                            cameraDirector.SwitchToAimCamera();
                        }
                        if (cueController != null)
                        {
                            cueController.SetAimingState(true);
                            if (cameraDirector != null)
                            {
                                cueController.UpdateAim(cameraDirector.AimDirection, inputController != null ? inputController.CurrentPower01 : 0.35f);
                            }
                        }
                    }
                }
            }

            // Cập nhật HUD trên Client (nhóm bi, ô bi còn lại, điểm, đèn lượt) vì sự kiện OnShotEvaluated chỉ chạy trên Master
            var hud = GameplayHUD.Instance != null ? GameplayHUD.Instance : FindObjectOfType<GameplayHUD>();
            if (hud != null) hud.RefreshAllUI();

            UpdateInputPermissions();
            Debug.Log($"[NetworkMatchManager] [Client] Đã áp dụng snapshot authoritative từ Master (Lượt: Player {state.currentPlayerIndex}, Phase: {state.phase})");
        }

        #endregion

        #region Photon Event Callback Implementation

        public void OnEvent(EventData photonEvent)
        {
            byte code = photonEvent.Code;
            if (!isOnlineMatch
                && code != NetworkConstants.EVENT_CHAT_MESSAGE
                && code != NetworkConstants.EVENT_VOICE_DATA
                && code != NetworkConstants.EVENT_VOICE_STATE)
            {
                return;
            }

            switch (code)
            {
                case NetworkConstants.EVENT_SHOT_COMMAND:
                    lastPacketReceivedTime = Time.unscaledTime;
                    lastBallsSyncReceivedTime = Time.unscaledTime;
                    HandleReceivedShotCommand(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_SHOT_REJECTED:
                    lastPacketReceivedTime = Time.unscaledTime;
                    HandleReceivedShotRejected();
                    break;

                case NetworkConstants.EVENT_SURRENDER_REQUEST:
                    lastPacketReceivedTime = Time.unscaledTime;
                    HandleReceivedSurrenderRequest(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_BALLS_SYNC:
                    lastPacketReceivedTime = Time.unscaledTime;
                    lastBallsSyncReceivedTime = Time.unscaledTime;
                    // Chỉ nhận khi Client đang trong ShotInProgress; gói trễ sau TURN_RESULT sẽ bị bỏ (không kéo bi lùi)
                    if (!IsMaster && matchStateManager != null && matchStateManager.CurrentPhase == MatchPhase.ShotInProgress)
                    {
                        ApplyBallsSyncPacket((float[])photonEvent.CustomData);
                    }
                    break;

                case NetworkConstants.EVENT_TURN_RESULT:
                    lastPacketReceivedTime = Time.unscaledTime;
                    lastBallsSyncReceivedTime = Time.unscaledTime;
                    clientBallsSettledWaitDuration = 0f;
                    if (!IsMaster)
                    {
                        ApplyTurnResultPacket((ExitGames.Client.Photon.Hashtable)photonEvent.CustomData);
                    }
                    break;

                case NetworkConstants.EVENT_CALL_SHOT:
                    HandleReceivedCallShot(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_SURRENDER:
                    HandleReceivedSurrender(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_STATS_SYNC:
                    if (!IsMaster)
                    {
                        OnStatsReceived?.Invoke(photonEvent.CustomData as float[]);
                    }
                    break;

                case NetworkConstants.EVENT_RACK_SYNC:
                    HandleReceivedRackSync(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_AIM_SYNC:
                    HandleReceivedAimSync(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_BALL_IN_HAND_CONFIRMED:
                    HandleReceivedBallInHandConfirmed(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_BALL_IN_HAND_PREVIEW:
                    HandleReceivedBallInHandPreview(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_NEXT_RACK:
                    HandleReceivedNextRack(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_REMATCH:
                    HandleReceivedRematch(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_CHAT_MESSAGE:
                    HandleReceivedChatMessage(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_VOICE_DATA:
                    HandleReceivedVoiceData(photonEvent.CustomData);
                    break;

                case NetworkConstants.EVENT_VOICE_STATE:
                    HandleReceivedVoiceState(photonEvent.CustomData);
                    break;
            }
        }

        // Master: thời điểm nhận lệnh đánh hợp lệ gần nhất (chống nhận 2 lệnh trong khi giật cơ chưa xong, phase vẫn Aiming)
        private float masterShotAcceptedAt = -100f;

        private void SendShotRejected()
        {
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_SHOT_REJECTED, null, options, SendOptions.SendReliable);
        }

        // Client: đã tự chạy hoạt ảnh đánh cục bộ cho cú đánh đang chờ Master xác nhận
        private bool clientLocalStrikeActive = false;

        private void HandleReceivedShotRejected()
        {
            if (IsMaster) return;
            Debug.LogWarning("[NetworkMatchManager] [Client] Master từ chối lệnh đánh -> mở khóa để đánh lại.");
            bool hadLocalStrike = clientLocalStrikeActive;
            bool hadPrediction = AwaitingMasterResult;
            clientLocalStrikeActive = false;
            if (hadPrediction)
            {
                RestorePredictedBalls(); // bi đã lăn thử cục bộ: đặt lại đúng vị trí cũ
                if (matchStateManager != null && matchStateManager.CurrentPhase == MatchPhase.ShotInProgress && IsMyTurn)
                {
                    matchStateManager.SetPhase(MatchPhase.Aiming);
                }
            }
            if (inputController != null) inputController.ResetShotState();

            // Hoạt ảnh đánh cục bộ đã ẩn cơ/chuyển camera: khôi phục lại trạng thái ngắm
            if (hadLocalStrike)
            {
                if (cameraDirector != null && cameraDirector.CurrentState != CameraState.Aim)
                {
                    cameraDirector.SwitchToAimCamera();
                }
                if (cueController != null)
                {
                    cueController.SetAimingState(true);
                    if (cameraDirector != null)
                    {
                        cueController.UpdateAim(cameraDirector.AimDirection, inputController != null ? inputController.CurrentPower01 : 0.35f);
                    }
                }
            }
            UpdateInputPermissions();
        }

        private void HandleReceivedShotCommand(object rawData)
        {
            if (rawData == null) return;
            object[] dataArr = (object[])rawData;
            ShotCommand cmd = UnpackShotCommand(dataArr);
            bool hasCuePos = dataArr.Length >= 15 && dataArr[12] is float && dataArr[13] is float && dataArr[14] is float;
            Vector3 sentCuePos = hasCuePos
                ? new Vector3((float)dataArr[12], (float)dataArr[13], (float)dataArr[14])
                : Vector3.zero;
            bool isBreakTurn = matchStateManager != null && matchStateManager.State != null &&
                (matchStateManager.State.turnSequence == 0 || matchStateManager.CurrentPhase == MatchPhase.BreakSetup);

            if (IsMaster)
            {
                // Master kiểm tra phase=Aiming/BreakSetup, đúng lượt của Client (gói này chỉ từ Client) và chưa có lệnh đang xử lý
                bool validPhase = matchStateManager != null && 
                    (matchStateManager.CurrentPhase == MatchPhase.Aiming || matchStateManager.CurrentPhase == MatchPhase.BreakSetup);
                bool clientsTurn = matchStateManager != null && matchStateManager.CurrentPlayerIndex != localPlayerIndex;
                bool notDuplicate = Time.time - masterShotAcceptedAt > 6f;

                if (validPhase && clientsTurn && notDuplicate)
                {
                    masterShotAcceptedAt = Time.time;
                    if (turnManager != null)
                    {
                        turnManager.NotifyPlayerInputActivity(matchStateManager.CurrentPlayerIndex);
                        turnManager.StopShotTimer();
                    }

                    // Nếu là cú phá bi và Client đã dịch chuyển bi cái trong vùng Bếp (Kitchen), đồng bộ vị trí bi cái trước khi đánh
                    if (isBreakTurn && hasCuePos && ballInHandController != null)
                    {
                        ballInHandController.PlaceCueBallInKitchen(sentCuePos, false);
                    }

                    Debug.Log($"[NetworkMatchManager] [Master] Phê duyệt ShotCommand từ Client: Power={cmd.power01:F2}, Dir={cmd.direction}. Thực thi authoritative simulation...");
                    
                    // Broadcast cho Client biết để trigger animation
                    BroadcastShotCommand(cmd);

                    // Master hiển thị animation gậy cơ của Client trên màn hình Master
                    if (cameraDirector != null)
                    {
                        cameraDirector.TryActivatePredictedEightBallPocketCamera(cmd, ballManager);
                    }
                    if (cueController != null)
                    {
                        cueController.SetAimingState(true);
                        cueController.SetElevation(cmd.cueElevationDeg);
                        cueController.UpdateAim(cmd.direction, cmd.power01);
                        cueController.TriggerStrikeAnimation(() =>
                        {
                            if (cameraDirector != null)
                            {
                                cameraDirector.SwitchToOpponentCamera();
                            }
                            if (shotExecutor != null)
                            {
                                shotExecutor.ExecuteShot(cmd);
                            }
                        });
                    }
                    else if (shotExecutor != null)
                    {
                        shotExecutor.ExecuteShot(cmd);
                    }
                }
                else
                {
                    Debug.LogWarning("[NetworkMatchManager] [Master] Từ chối ShotCommand (sai phase/lượt hoặc trùng lặp)!");
                    SendShotRejected();
                }
            }
            else
            {
                // Client nhận xác nhận thực thi từ Master -> chuyển sang ShotInProgress và chạy hoạt họa đánh!
                Debug.Log("[NetworkMatchManager] [Client] Nhận lệnh ShotCommand từ Master -> chạy hoạt họa đánh!");
                // Nếu Client đã tự chạy hoạt ảnh đánh ngay khi bấm thì không chạy lại lần 2 (tránh cơ giật 2 lần)
                bool alreadyAnimated = clientLocalStrikeActive || AwaitingMasterResult;

                if (!alreadyAnimated)
                {
                    ResetPredictionSim();
                    pendingTurnResultData = null;
                    clientRemoteStrikePending = true;

                    // Đồng bộ chính xác tọa độ bi cái của Master trước khi đánh (cả lượt phá bi trong Bếp lẫn lượt thường)
                    SyncRemoteCueBallPosition(hasCuePos, sentCuePos, isBreakTurn);

                    if (matchStateManager != null)
                    {
                        matchStateManager.SetPhase(MatchPhase.ShotInProgress);
                    }
                    if (cameraDirector != null)
                    {
                        cameraDirector.TryActivatePredictedEightBallPocketCamera(cmd, ballManager);
                    }

                    if (cueController != null)
                    {
                        cueController.SetAimingState(true);
                        cueController.SetElevation(cmd.cueElevationDeg);
                        cueController.UpdateAim(cmd.direction, cmd.power01);
                        cueController.TriggerStrikeAnimation(() =>
                        {
                            clientRemoteStrikePending = false;
                            if (cameraDirector != null)
                            {
                                if (matchStateManager != null && matchStateManager.CurrentPlayerIndex == localPlayerIndex)
                                {
                                    cameraDirector.SwitchToShotFollowCamera(cmd.direction);
                                }
                                else
                                {
                                    cameraDirector.SwitchToOpponentCamera();
                                }
                            }
                            ExecuteRemoteMasterShot(cmd, hasCuePos, sentCuePos, isBreakTurn);
                        });
                    }
                    else
                    {
                        clientRemoteStrikePending = false;
                        ExecuteRemoteMasterShot(cmd, hasCuePos, sentCuePos, isBreakTurn);
                    }
                }
            }
        }

        private void SyncRemoteCueBallPosition(bool hasCuePos, Vector3 sentCuePos, bool isBreakTurn)
        {
            if (!hasCuePos || ballManager == null || ballManager.CueBall == null || ballManager.CueBall.IsPocketed)
                return;

            if (isBreakTurn && ballInHandController != null)
            {
                ballInHandController.PlaceCueBallInKitchen(sentCuePos, false);
            }
            else if ((ballManager.CueBall.transform.position - sentCuePos).sqrMagnitude > 0.000001f)
            {
                ballManager.CueBall.ResetTo(sentCuePos, ballManager.CueBall.transform.rotation);
            }
        }

        private void ExecuteRemoteMasterShot(ShotCommand cmd, bool hasCuePos, Vector3 sentCuePos, bool isBreakTurn)
        {
            SyncRemoteCueBallPosition(hasCuePos, sentCuePos, isBreakTurn);
            if (movementMonitor != null)
            {
                movementMonitor.ResetToResting();
            }

            if (shotExecutor != null && shotExecutor.ExecuteShot(cmd))
            {
                AwaitingMasterResult = true;
            }
            else
            {
                if (ballManager != null)
                {
                    ballManager.UnlockAllBallsKinematic();
                }
                if (Audio.AudioManager.Instance != null)
                {
                    Audio.AudioManager.Instance.PlayCueHit(cmd.power01, isBreakTurn);
                }
            }
        }

        private void SendAimSync(Vector3 aim, float pwr, float elev)
        {
            if (!PhotonNetwork.InRoom) return;
            float[] payload = new float[] { aim.x, aim.z, pwr, elev };
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_AIM_SYNC, payload, options, SendOptions.SendUnreliable);
        }

        private void HandleReceivedAimSync(object rawData)
        {
            if (LagForBreakController.IsRunning) return;
            if (IsMyTurn) return;
            if (!IsPhaseAllowingRemoteAim()) return; // gói unreliable đến muộn sau khi đã bắn/kết thúc ván
            if (rawData is float[] data && data.Length >= 4)
            {
                if (turnManager != null && matchStateManager != null)
                {
                    turnManager.NotifyPlayerInputActivity(matchStateManager.CurrentPlayerIndex);
                }
                Vector3 aimDir = new Vector3(data[0], 0f, data[1]);
                float power = data[2];
                float elevation = data[3];

                if (cueController != null)
                {
                    cueController.SetAimingState(true);
                    cueController.SetElevation(elevation);
                    cueController.UpdateAim(aimDir, power);
                }
            }
        }

        private float lastPreviewSyncTime;

        private void HandleLocalBallInHandMoved(Vector3 pos)
        {
            if (!isOnlineMatch) return;
            if (Time.time - lastPreviewSyncTime < 0.066f) return; // ~15 FPS
            lastPreviewSyncTime = Time.time;

            float[] payload = new float[] { pos.x, pos.y, pos.z };
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_BALL_IN_HAND_PREVIEW, payload, options, SendOptions.SendUnreliable);
        }

        private bool IsPhaseAllowingRemoteAim()
        {
            if (matchStateManager == null) return true;
            var p = matchStateManager.CurrentPhase;
            return p != MatchPhase.ShotInProgress && p != MatchPhase.RackResult && p != MatchPhase.MatchResult;
        }

        private void HandleReceivedBallInHandPreview(object rawData)
        {
            if (IsMyTurn) return;
            if (!IsPhaseAllowingRemoteAim()) return;
            if (rawData is float[] coords && coords.Length >= 3)
            {
                if (turnManager != null && matchStateManager != null)
                {
                    turnManager.NotifyPlayerInputActivity(matchStateManager.CurrentPlayerIndex);
                }
                Vector3 pos = new Vector3(coords[0], coords[1], coords[2]);
                if (ballManager != null && ballManager.CueBall != null)
                {
                    ballManager.CueBall.transform.position = pos;
                    if (ballManager.CueBall.Rigidbody != null)
                    {
                        ballManager.CueBall.Rigidbody.position = pos;
                    }
                }
            }
        }

        private void HandleLocalBallInHandConfirmed(Vector3 pos)
        {
            if (!isOnlineMatch) return;
            float[] payload = new float[] { pos.x, pos.y, pos.z };
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_BALL_IN_HAND_CONFIRMED, payload, options, SendOptions.SendReliable);
        }

        private void HandleReceivedBallInHandConfirmed(object rawData)
        {
            // Master chỉ chấp nhận đặt bi từ Client khi đang là lượt của Client
            if (IsMaster && IsMyTurn) return;
            if (rawData is float[] coords && coords.Length >= 3)
            {
                if (turnManager != null && matchStateManager != null)
                {
                    turnManager.NotifyPlayerInputActivity(matchStateManager.CurrentPlayerIndex);
                }
                Vector3 pos = new Vector3(coords[0], coords[1], coords[2]);

                // Master thẩm định vị trí Client đặt bi: phải trong mặt bàn và (nếu lỗi khai cuộc hoặc lượt phá bi) sau vạch đầu bàn.
                bool isBreakTurn = matchStateManager != null
                    && matchStateManager.State != null
                    && (matchStateManager.State.turnSequence == 0 || matchStateManager.CurrentPhase == MatchPhase.BreakSetup);
                bool mustBeInKitchen = isBreakTurn || (ballInHandController != null && ballInHandController.IsActive && ballInHandController.BehindHeadStringOnly);

                if (IsMaster && ((ballInHandController != null && ballInHandController.IsActive) || isBreakTurn)
                    && ballManager != null && ballManager.TableWrapper != null)
                {
                    var tw = ballManager.TableWrapper;
                    Vector3 fixedPos = pos;
                    float r = (ballManager.PhysicsConfig != null) ? ballManager.PhysicsConfig.BallRadius : 0.02855f;
                    if (!tw.IsInsidePlayArea(fixedPos, r + 0.01f)) fixedPos = tw.ClampToPlayArea(fixedPos, 0.035f);
                    if (mustBeInKitchen)
                    {
                        float minKitchenX = Mathf.Max(tw.HeadStringX, 0.582f);
                        if (fixedPos.x < minKitchenX) fixedPos.x = minKitchenX;
                    }

                    if ((fixedPos - pos).sqrMagnitude > 0.000001f)
                    {
                        Debug.LogWarning($"[NetworkMatchManager] [Master] Vị trí đặt bi của Client không hợp lệ {pos} -> chỉnh về {fixedPos} và gửi lại.");
                        pos = fixedPos;
                        float[] corrected = new float[] { pos.x, pos.y, pos.z };
                        RaiseEventOptions echoOptions = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
                        PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_BALL_IN_HAND_CONFIRMED, corrected, echoOptions, SendOptions.SendReliable);
                    }
                }
                Debug.Log($"[NetworkMatchManager] Nhận vị trí đặt bi cái từ đối thủ: {pos}");
                if (ballManager != null && ballManager.CueBall != null)
                {
                    ballManager.CueBall.ResetTo(pos, Quaternion.identity);
                    if (cameraDirector != null)
                    {
                        cameraDirector.SetCueBallTarget(ballManager.CueBall.transform);
                    }
                }
                if (ballInHandController != null)
                {
                    ballInHandController.CancelBallInHand();
                }
                if (matchStateManager != null)
                {
                    matchStateManager.SetPhase(MatchPhase.Aiming);
                }
                UpdateInputPermissions();
            }
        }

        private void HandleRackStarted()
        {
            if (!isOnlineMatch) return;
            ResetSyncStateForNewRack();

            if (IsMaster)
            {
                int rackNo = (matchStateManager != null && matchStateManager.State != null) ? matchStateManager.State.rackNumber : 1;
                int[] currentRack = (ballManager != null && ballManager.LastRackBallNumbers != null && ballManager.LastRackBallNumbers.Length == 15)
                    ? ballManager.LastRackBallNumbers
                    : BallManager.GenerateWpaRackBallNumbersStatic(ActiveMatchSeed + rackNo * 9973);

                if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null)
                {
                    var props = new ExitGames.Client.Photon.Hashtable { { NetworkConstants.PROP_RACK_BALLS, currentRack } };
                    PhotonNetwork.CurrentRoom.SetCustomProperties(props);
                }

                RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
                PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_RACK_SYNC, currentRack, options, SendOptions.SendReliable);

                if (ballManager != null && (ballManager.LastRackBallNumbers == null || ballManager.GetActiveObjectBalls().Count < 15))
                {
                    ballManager.ResetRack(currentRack);
                }
            }
            UpdateInputPermissions();
        }

        private void HandleReceivedRackSync(object rawData)
        {
            if (IsMaster) return;
            if (LagForBreakController.IsRunning) return;
            if (rawData is int[] rack && rack.Length == 15)
            {
                if (ballManager != null)
                {
                    bool alreadyMatches = ballManager.LastRackBallNumbers != null
                        && ballManager.LastRackBallNumbers.Length == 15
                        && ballManager.GetActiveObjectBalls().Count == 15;
                    if (alreadyMatches)
                    {
                        for (int i = 0; i < 15; i++)
                        {
                            if (ballManager.LastRackBallNumbers[i] != rack[i])
                            {
                                alreadyMatches = false;
                                break;
                            }
                        }
                    }

                    if (!alreadyMatches)
                    {
                        Debug.Log("[NetworkMatchManager] [Client] Đồng bộ lại dàn bi 15 quả từ Master...");
                        ballManager.ResetRack(rack);
                    }
                }
            }
        }

        private void HandleLocalCallShotChanged(int ballNum, int pocketId, bool isSafety)
        {
            if (!isOnlineMatch) return;
            int[] payload = new int[] { ballNum, pocketId, isSafety ? 1 : 0 };
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_CALL_SHOT, payload, options, SendOptions.SendReliable);
        }

        private void HandleReceivedCallShot(object rawData)
        {
            if (rawData is int[] callData && callData.Length >= 3)
            {
                if (!IsMyTurn && turnManager != null && matchStateManager != null)
                {
                    turnManager.NotifyPlayerInputActivity(matchStateManager.CurrentPlayerIndex);
                }
                int ballNum = callData[0];
                int pocketId = callData[1];
                bool isSafety = callData[2] == 1;

                if (isSafety)
                {
                    Debug.Log("[NetworkMatchManager] Đối thủ chọn đánh An Toàn (Safety).");
                    if (VFX.VFXManager.Instance != null)
                    {
                        VFX.VFXManager.Instance.SetPocketCallMarker(Vector3.zero, false);
                    }
                    FoulPopupUI.ShowBreakSuccess(LocalizationManager.Get("call_safety_opponent"), "", 2.0f);
                }
                else if (ballNum > 0 && pocketId >= 0)
                {
                    Debug.Log($"[NetworkMatchManager] Đối thủ đã chỉ định bi {ballNum} vào lỗ {pocketId}");
                    if (VFX.VFXManager.Instance != null && ballManager != null && ballManager.TableWrapper != null)
                    {
                        var pocket = ballManager.TableWrapper.GetPocket(pocketId);
                        if (pocket != null)
                        {
                            VFX.VFXManager.Instance.SetPocketCallMarker(pocket.PocketPosition, true);
                        }
                    }
                }
                else
                {
                    if (VFX.VFXManager.Instance != null)
                    {
                        VFX.VFXManager.Instance.SetPocketCallMarker(Vector3.zero, false);
                    }
                }
            }
        }

        public void SendCallShot(int ballNumber, int pocketId)
        {
            if (!isOnlineMatch) return;
            int[] data = new int[] { ballNumber, pocketId, 0 };
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_CALL_SHOT, data, options, SendOptions.SendReliable);
        }

        public void BroadcastNextRack()
        {
            if (!isOnlineMatch || !IsMaster) return;
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_NEXT_RACK, null, options, SendOptions.SendReliable);
            Debug.Log("[NetworkMatchManager] [Master] Đã broadcast EVENT_NEXT_RACK.");
        }

        private void HandleReceivedNextRack(object rawData)
        {
            if (IsMaster) return;
            Debug.Log("[NetworkMatchManager] [Client] Nhận lệnh chuyển ván EVENT_NEXT_RACK từ Master.");
            var resultUI = FindObjectOfType<ResultUI>(true);
            if (resultUI != null)
            {
                resultUI.AdvanceToNextRackFromMaster();
            }
        }

        public void BroadcastRematch(int firstBreaker, int spinSeed)
        {
            if (!isOnlineMatch || !IsMaster) return;
            ActiveMatchSeed = spinSeed;
            ResetSyncStateForNewRack();
            if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null)
            {
                var props = new ExitGames.Client.Photon.Hashtable
                {
                    { NetworkConstants.PROP_FIRST_BREAKER, firstBreaker },
                    { NetworkConstants.PROP_SPIN_SEED, spinSeed }
                };
                PhotonNetwork.CurrentRoom.SetCustomProperties(props);
            }
            int[] payload = new int[] { firstBreaker, spinSeed };
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_REMATCH, payload, options, SendOptions.SendReliable);
            Debug.Log($"[NetworkMatchManager] [Master] Đã broadcast EVENT_REMATCH (firstBreaker={firstBreaker}, spinSeed={spinSeed}).");
        }

        private void HandleReceivedRematch(object rawData)
        {
            if (IsMaster) return;
            int firstBreaker = 0;
            int spinSeed = 123456;
            if (rawData is int[] arr && arr.Length >= 2)
            {
                firstBreaker = arr[0] == 1 ? 1 : 0;
                spinSeed = arr[1];
            }
            ActiveMatchSeed = spinSeed;
            ResetSyncStateForNewRack();
            Debug.Log($"[NetworkMatchManager] [Client] Nhận lệnh đấu lại EVENT_REMATCH từ Master (firstBreaker={firstBreaker}, spinSeed={spinSeed}).");
            var statsPanel = FindObjectOfType<StatsPanelUI>(true);
            if (statsPanel != null)
            {
                statsPanel.CloseResult();
            }
            var resultUI = FindObjectOfType<ResultUI>(true);
            if (resultUI != null)
            {
                resultUI.RematchFromMaster(firstBreaker, spinSeed);
            }
        }

        /// <summary>
        /// Gửi tin nhắn chat thời gian thực tới đối thủ qua Photon RaiseEvent (EVENT_CHAT_MESSAGE = 116)
        /// và kích hoạt sự kiện hiển thị ngay lập tức tại máy cục bộ.
        /// </summary>
        public bool SendChatMessage(string rawMessage)
        {
            if (string.IsNullOrWhiteSpace(rawMessage)) return false;
            if (Time.unscaledTime - lastChatSendTime < MinChatInterval) return false;

            string clean = rawMessage.Trim().Replace("\r", " ").Replace("\n", " ");
            if (clean.Length > MaxChatMessageLength)
            {
                clean = clean.Substring(0, MaxChatMessageLength);
            }
            if (string.IsNullOrEmpty(clean)) return false;

            lastChatSendTime = Time.unscaledTime;

            string senderName = GetPlayerDisplayName(localPlayerIndex);

            // Hiển thị ngay trên máy gửi (0ms latency)
            OnChatMessageReceived?.Invoke(localPlayerIndex, senderName, clean);

            // Gửi qua Photon nếu đang ở trong phòng trực tuyến
            if (PhotonNetwork.InRoom)
            {
                object[] payload = new object[] { localPlayerIndex, senderName, clean };
                RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
                PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_CHAT_MESSAGE, payload, options, SendOptions.SendReliable);
            }

            return true;
        }

        private string GetPlayerDisplayName(int playerIdx)
        {
            if (matchStateManager != null && matchStateManager.State != null && matchStateManager.State.players != null)
            {
                if (playerIdx >= 0 && playerIdx < matchStateManager.State.players.Length)
                {
                    string name = matchStateManager.State.players[playerIdx].displayName;
                    if (!string.IsNullOrWhiteSpace(name)) return name;
                }
            }
            if (PhotonNetwork.LocalPlayer != null && !string.IsNullOrWhiteSpace(PhotonNetwork.LocalPlayer.NickName))
            {
                return PhotonNetwork.LocalPlayer.NickName;
            }
            return LocalizationManager.Get("default_player_name", "Cơ Thủ");
        }

        private void HandleReceivedChatMessage(object rawData)
        {
            if (rawData is object[] arr && arr.Length >= 3)
            {
                int senderIdx = arr[0] is int idx ? idx : (localPlayerIndex == 0 ? 1 : 0);
                string senderName = arr[1] as string;
                string message = arr[2] as string;

                if (string.IsNullOrWhiteSpace(message)) return;
                if (message.Length > MaxChatMessageLength)
                {
                    message = message.Substring(0, MaxChatMessageLength);
                }

                if (string.IsNullOrWhiteSpace(senderName))
                {
                    senderName = GetPlayerDisplayName(senderIdx);
                }

                OnChatMessageReceived?.Invoke(senderIdx, senderName, message);
            }
        }

        /// <summary>
        /// Gửi gói âm thanh G.711 μ-law (8000 Hz) qua Photon RaiseEvent (SendUnreliable để đạt độ trễ thấp nhất).
        /// </summary>
        public void SendVoiceData(byte[] ulawBytes)
        {
            if (ulawBytes == null || ulawBytes.Length == 0) return;
            if (!PhotonNetwork.InRoom) return;

            object[] payload = new object[] { localPlayerIndex, ulawBytes };
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_VOICE_DATA, payload, options, SendOptions.SendUnreliable);
        }

        private void HandleReceivedVoiceData(object rawData)
        {
            if (rawData is object[] arr && arr.Length >= 2 && arr[1] is byte[] ulaw && ulaw.Length > 0)
            {
                int senderIdx = arr[0] is int idx ? idx : (localPlayerIndex == 0 ? 1 : 0);
                OnVoiceDataReceived?.Invoke(senderIdx, ulaw);
            }
            else if (rawData is byte[] rawBytes && rawBytes.Length > 0)
            {
                int senderIdx = localPlayerIndex == 0 ? 1 : 0;
                OnVoiceDataReceived?.Invoke(senderIdx, rawBytes);
            }
        }

        /// <summary>
        /// Đồng bộ trạng thái bật/tắt Mic, Loa và chỉ số Avatar của người chơi cục bộ tới đối thủ (SendReliable).
        /// </summary>
        public void SendVoiceState(bool micEnabled, bool speakerEnabled)
        {
            if (!PhotonNetwork.InRoom) return;

            int localAvatar = AvatarLibrary.Wrap(PlayerProfile.AvatarIndex);
            if (PhotonNetwork.LocalPlayer != null)
            {
                if (!PhotonNetwork.LocalPlayer.CustomProperties.TryGetValue(NetworkManager.PLAYER_PROP_AVATAR, out object curAv)
                    || !(curAv is int curIdx) || curIdx != localAvatar)
                {
                    PhotonNetwork.LocalPlayer.SetCustomProperties(new ExitGames.Client.Photon.Hashtable
                    {
                        { NetworkManager.PLAYER_PROP_AVATAR, localAvatar }
                    });
                }
            }

            object[] payload = new object[] { localPlayerIndex, micEnabled, speakerEnabled, localAvatar };
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_VOICE_STATE, payload, options, SendOptions.SendReliable);
        }

        private void HandleReceivedVoiceState(object rawData)
        {
            if (rawData is object[] arr && arr.Length >= 3)
            {
                int senderIdx = arr[0] is int idx ? idx : (localPlayerIndex == 0 ? 1 : 0);
                bool micOn = arr[1] is bool m && m;
                bool speakerOn = arr[2] is bool s ? s : true;
                if (arr.Length >= 4 && arr[3] is int remoteAv && OnlineVoiceChatManager.Instance != null)
                {
                    OnlineVoiceChatManager.Instance.SetRemoteAvatarIndex(remoteAv);
                }
                OnVoiceStateReceived?.Invoke(senderIdx, micOn, speakerOn);
            }
        }

        #endregion

        #region Surrender Sync

        /// <summary>Người chơi cục bộ đầu hàng ván hiện tại: thông báo cho đối thủ và ghi điểm ván cho đối thủ trên cả hai máy.</summary>
        public void Surrender()
        {
            if (!isOnlineMatch || matchStateManager == null) return;
            if (!CanApplySurrender()) return;

            if (IsMaster)
            {
                MasterResolveSurrender(localPlayerIndex);
            }
            else
            {
                // Client chỉ xin đầu hàng; Master quyết định và broadcast kết quả (tránh cộng điểm đôi khi trùng lúc kết thúc ván)
                RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient };
                PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_SURRENDER_REQUEST, new int[] { localPlayerIndex }, options, SendOptions.SendReliable);
                Debug.Log($"[NetworkMatchManager] [Client] Đã gửi EVENT_SURRENDER_REQUEST tới Master.");
            }
        }

        private void HandleReceivedSurrenderRequest(object rawData)
        {
            if (!IsMaster) return;
            if (!(rawData is int[] data) || data.Length < 1) return;
            // Chỉ Client (index 1) mới được gửi yêu cầu tới Master
            MasterResolveSurrender(1);
        }

        /// <summary>Master xác nhận đầu hàng (chỉ 1 lần mỗi ván), ghi điểm rồi gửi tỉ số chính xác cho Client.</summary>
        private void MasterResolveSurrender(int surrenderingIndex)
        {
            if (!IsMaster || matchStateManager == null) return;
            if (!CanApplySurrender()) return;

            ApplySurrender(surrenderingIndex);

            var st = matchStateManager.State;
            int winner = (surrenderingIndex == 0) ? 1 : 0;
            RaiseEventOptions options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_SURRENDER,
                new int[] { surrenderingIndex, winner, st.playerARackWins, st.playerBRackWins }, options, SendOptions.SendReliable);
            Debug.Log($"[NetworkMatchManager] [Master] Player {surrenderingIndex} đầu hàng ván này -> broadcast EVENT_SURRENDER.");
        }

        private void HandleReceivedSurrender(object rawData)
        {
            if (IsMaster) return; // Chỉ Client áp dụng quyết định của Master
            if (!(rawData is int[] data) || data.Length < 4) return;
            int winnerIndex = data[1];
            if (winnerIndex != 0 && winnerIndex != 1) return;
            if (!CanApplySurrender()) return;

            var st = matchStateManager.State;
            st.playerARackWins = data[2];
            st.playerBRackWins = data[3];
            Debug.Log($"[NetworkMatchManager] [Client] Master xác nhận đầu hàng. Người thắng ván: Player {winnerIndex}");
            matchStateManager.ApplyRackEndFromMaster(winnerIndex);
        }

        private bool CanApplySurrender()
        {
            if (matchStateManager == null) return false;
            var phase = matchStateManager.CurrentPhase;
            return phase != MatchPhase.RackResult && phase != MatchPhase.MatchResult;
        }

        private void ApplySurrender(int surrenderingIndex)
        {
            int winnerIndex = (surrenderingIndex == 0) ? 1 : 0;
            matchStateManager.RecordRackWin(winnerIndex);
        }

        #endregion

        #region Disconnect Handling (Rule 124 & 125)

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            var session = GameSession.Instance;
            bool onlineMode = isOnlineMatch || (session != null && session.CurrentGameMode == GameMode.OnlinePvP);
            if (!onlineMode) return;

            string opName = otherPlayer != null && !string.IsNullOrWhiteSpace(otherPlayer.NickName)
                ? otherPlayer.NickName
                : null;
            OpponentLeft = true;
            if (!string.IsNullOrEmpty(opName)) OpponentLeftName = opName;

            if (!isOnlineMatch || matchStateManager == null)
            {
                Debug.LogWarning($"[NetworkMatchManager] Ghi nhận đối thủ ({opName}) thoát sớm trong lúc tải/intro trận đấu.");
                return;
            }

            ResolveOpponentDisconnect(opName);
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            var session = GameSession.Instance;
            bool onlineMode = isOnlineMatch || (session != null && session.CurrentGameMode == GameMode.OnlinePvP);
            if (!onlineMode) return;

            LocalDisconnected = true;
            if (!isOnlineMatch || matchStateManager == null)
            {
                Debug.LogWarning($"[NetworkMatchManager] Ghi nhận mất kết nối sớm ({cause}) trong lúc tải/intro trận đấu.");
                return;
            }

            ResolveLocalDisconnect(cause.ToString());
        }

        private void CleanupOnMatchInterrupted()
        {
            LagForBreakController.AbortIfRunning();

            var wheel = FindObjectOfType<BreakTossWheelUI>(true);
            if (wheel != null)
            {
                wheel.StopAllCoroutines();
                HudModalState.Release("spin_wheel");
                Destroy(wheel.gameObject);
            }

            if (turnManager != null)
            {
                turnManager.StopShotTimer();
            }
            if (Audio.AudioManager.Instance != null)
            {
                Audio.AudioManager.Instance.StopTimerTick();
            }
            var chat = FindObjectOfType<OnlineChatUI>();
            if (chat != null && OnlineChatUI.IsChatOpen)
            {
                chat.SetExpanded(false);
            }
        }

        private void ResolveOpponentDisconnect(string opponentName)
        {
            OpponentLeft = true;
            if (string.IsNullOrWhiteSpace(opponentName))
            {
                int oppIdx = localPlayerIndex == 0 ? 1 : 0;
                opponentName = GetPlayerDisplayName(oppIdx);
            }
            OpponentLeftName = opponentName;

            Debug.LogWarning($"[NetworkMatchManager] Người chơi {opponentName} đã thoát/mất kết nối trong trận đấu (Rule 124)!");
            CleanupOnMatchInterrupted();

            if (matchStateManager == null) return;

            // Trận đã kết thúc (ví dụ người thắng bấm Về sảnh): giữ nguyên kết quả, chỉ ẩn nút Chơi lại
            if (matchStateManager.CurrentPhase == MatchPhase.MatchResult)
            {
                var statsPanel = FindObjectOfType<StatsPanelUI>(true);
                if (statsPanel != null) statsPanel.SetLobbyOnly(true);
                return;
            }

            // Rule 124: Bất kỳ player nào rời/mất kết nối trong match: player đó thua match ngay, player còn lại thắng
            // Rule 125: Không tiếp tục match bằng host migration vì yêu cầu sản phẩm là xử thua khi mất kết nối
            int remainingPlayerIndex = localPlayerIndex;
            matchStateManager.RecordMatchWon(remainingPlayerIndex);

            string winMsg = LocalizationManager.Format("net_win_disconnect", opponentName);
            OnMatchDisconnected?.Invoke(winMsg);
            Debug.Log($"[NetworkMatchManager] {winMsg}");
        }

        private void ResolveLocalDisconnect(string reason)
        {
            Debug.LogWarning($"[NetworkMatchManager] Bạn đã mất kết nối tới máy chủ Photon: {reason}");
            string loseMsg = LocalizationManager.Get("net_lose_disconnect");
            LocalDisconnected = true;
            CleanupOnMatchInterrupted();

            if (matchStateManager == null) return;

            // Nếu trận đã kết thúc (đang xem bảng thống kê cuối trận) mà bị rớt mạng: khóa nút Chơi lại, chỉ giữ nút Về sảnh
            if (matchStateManager.CurrentPhase == MatchPhase.MatchResult)
            {
                var statsPanel = FindObjectOfType<StatsPanelUI>(true);
                if (statsPanel != null) statsPanel.SetLobbyOnly(true);
                OnMatchDisconnected?.Invoke(loseMsg);
                return;
            }

            // Rule 124: người mất kết nối thua cả trận (nếu trận chưa kết thúc và đối thủ chưa thoát trước đó)
            if (!OpponentLeft)
            {
                matchStateManager.RecordMatchWon(localPlayerIndex == 0 ? 1 : 0);
            }
            OnMatchDisconnected?.Invoke(loseMsg);
        }

        #endregion
    }
}
