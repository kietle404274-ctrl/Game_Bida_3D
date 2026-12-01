using System;
using UnityEngine;
using Game.Billiards.Core;
using Game.Billiards.Physics;
using Game.Billiards.Rules;

namespace Game.Billiards.Match
{
    public class TurnManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MatchStateManager stateManager;
        [SerializeField] private Wpa8BallRuleEngine ruleEngine;
        [SerializeField] private ShotEventCollector eventCollector;
        [SerializeField] private ShotExecutor shotExecutor;
        [SerializeField] private BallMovementMonitor movementMonitor;
        [SerializeField] private BallManager ballManager;
        [SerializeField] private BallInHandController ballInHandController;

        private Camera.CameraDirector cachedCameraDirector;
        private ShotCommand lastExecutedCommand;
        public ShotResult LastShotResult { get; private set; }

        private float remainingShotTime = 0f;
        private float totalShotTime = 0f;
        private bool isTimerRunning = false;
        private MatchPhase lastHandledPhase = MatchPhase.Initializing;

        public static bool IsTimedTurnPhase(MatchPhase phase)
        {
            return phase == MatchPhase.Aiming
                || phase == MatchPhase.BallInHand
                || phase == MatchPhase.BreakSetup;
        }

        // Theo dõi số lần hết giờ đếm ngược trận đấu liên tiếp mà KHÔNG thao tác gì cả của từng cơ thủ (0 và 1)
        private readonly int[] consecutiveIdleTimeouts = new int[2];
        private bool hasActedInCurrentTurn = false;

        public float RemainingShotTime => remainingShotTime;
        public float TotalShotTime => totalShotTime;
        public bool IsTimerRunning => isTimerRunning;
        public int LastExpiredTimeoutStreak { get; private set; } = 0;
        public int LastAfkForfeitWinner { get; private set; } = -1;

        public int GetConsecutiveIdleTimeouts(int playerIndex) =>
            (playerIndex >= 0 && playerIndex < 2) ? consecutiveIdleTimeouts[playerIndex] : 0;

        public void ResetAllIdleTimeouts()
        {
            consecutiveIdleTimeouts[0] = 0;
            consecutiveIdleTimeouts[1] = 0;
            hasActedInCurrentTurn = false;
            LastExpiredTimeoutStreak = 0;
            LastAfkForfeitWinner = -1;
        }

        /// <summary>
        /// Ghi nhận cơ thủ đang giữ lượt đã thực hiện thao tác điều khiển hợp lệ trong lượt hiện tại
        /// (xoay góc ngắm, chỉnh lực, di chuyển/chốt đặt bi cái, chọn tâm bi/góc nâng/lỗ chỉ định, dùng Tuyệt Kỹ, hoặc bắn bi).
        /// </summary>
        public void NotifyPlayerInputActivity(int playerIndex)
        {
            if (stateManager == null || stateManager.State == null) return;
            if (playerIndex != stateManager.CurrentPlayerIndex) return;
            var phase = stateManager.CurrentPhase;
            if (phase != MatchPhase.Aiming && phase != MatchPhase.BallInHand && phase != MatchPhase.BreakSetup)
                return;

            hasActedInCurrentTurn = true;
            if (playerIndex >= 0 && playerIndex < 2)
            {
                consecutiveIdleTimeouts[playerIndex] = 0;
            }
        }

        public event Action<ShotResult> OnShotEvaluated;
        public event Action<int> OnTurnChanged;
        public event Action<float, float> OnShotTimerTick; // (remaining, total)
        public event Action OnShotClockExpired;

        /// <summary>Bộ lọc kết quả cú đánh (chỉ chạy trên máy quyết định luật: Offline hoặc Master Online). Dùng cho Tuyệt Kỹ.</summary>
        public static Func<ShotResult, ShotResult> ShotResultFilter;

        [SerializeField] private Network.NetworkMatchManager networkMatchManager;

        public void Initialize(MatchStateManager sManager, Wpa8BallRuleEngine rEngine, ShotEventCollector eCollector, ShotExecutor executor, BallMovementMonitor monitor, BallManager bManager, BallInHandController bihCtrl)
        {
            stateManager = sManager;
            ruleEngine = rEngine;
            eventCollector = eCollector;
            shotExecutor = executor;
            movementMonitor = monitor;
            ballManager = bManager;
            ballInHandController = bihCtrl;

            SubscribeEvents();
            if (stateManager != null)
            {
                lastHandledPhase = stateManager.CurrentPhase;
                if (IsTimedTurnPhase(stateManager.CurrentPhase))
                {
                    StartShotTimer();
                }
            }
        }

        public void SetNetworkMatchManager(Network.NetworkMatchManager netMgr)
        {
            networkMatchManager = netMgr;
        }

        public void RaiseTurnChanged(int newPlayerIndex)
        {
            hasActedInCurrentTurn = false;
            OnTurnChanged?.Invoke(newPlayerIndex);
        }

        /// <summary>
        /// Đồng bộ kết quả lỗi / hết giờ từ gói EVENT_TURN_RESULT của Master sang Client trước khi phát OnTurnChanged.
        /// </summary>
        public void SetClientTurnOutcome(FoulType foul, int timeoutStreak, int afkForfeitWinner)
        {
            LastShotResult = new ShotResult { foul = foul };
            LastExpiredTimeoutStreak = timeoutStreak;
            LastAfkForfeitWinner = afkForfeitWinner;
        }

        private void SubscribeEvents()
        {
            if (stateManager != null)
            {
                stateManager.OnPhaseChanged -= HandlePhaseChanged;
                stateManager.OnPhaseChanged += HandlePhaseChanged;

                stateManager.OnRackStarted -= HandleRackStarted;
                stateManager.OnRackStarted += HandleRackStarted;

                stateManager.OnRackEnded -= HandleRackOrMatchEnded;
                stateManager.OnRackEnded += HandleRackOrMatchEnded;
                stateManager.OnMatchWon -= HandleMatchWonCleanup;
                stateManager.OnMatchWon += HandleMatchWonCleanup;
            }

            if (shotExecutor != null)
            {
                shotExecutor.OnShotExecuted -= HandleShotExecuted;
                shotExecutor.OnShotExecuted += HandleShotExecuted;
            }

            if (movementMonitor != null)
            {
                movementMonitor.OnAllBallsSettled -= HandleAllBallsSettled;
                movementMonitor.OnAllBallsSettled += HandleAllBallsSettled;
            }

            if (ballInHandController != null)
            {
                ballInHandController.OnBallInHandConfirmed -= HandleBallInHandConfirmed;
                ballInHandController.OnBallInHandConfirmed += HandleBallInHandConfirmed;
            }
        }

        private bool isQuitting;

        private void OnApplicationQuit()
        {
            isQuitting = true;
        }

        private void OnDestroy()
        {
            if (isQuitting) return;
            try
            {
                if (stateManager != null)
                {
                    stateManager.OnPhaseChanged -= HandlePhaseChanged;
                    stateManager.OnRackStarted -= HandleRackStarted;
                    stateManager.OnRackEnded -= HandleRackOrMatchEnded;
                    stateManager.OnMatchWon -= HandleMatchWonCleanup;
                }

                if (shotExecutor != null)
                    shotExecutor.OnShotExecuted -= HandleShotExecuted;

                if (movementMonitor != null)
                    movementMonitor.OnAllBallsSettled -= HandleAllBallsSettled;

                if (ballInHandController != null)
                    ballInHandController.OnBallInHandConfirmed -= HandleBallInHandConfirmed;
            }
            catch
            {
                // Bỏ qua ngoại lệ nếu đối tượng tham chiếu đã bị hủy khi unload scene
            }
        }

        private void HandleRackStarted()
        {
            hasActedInCurrentTurn = false;
            LastExpiredTimeoutStreak = 0;
            LastAfkForfeitWinner = -1;
            if (stateManager != null && stateManager.State != null &&
                stateManager.State.rackNumber <= 1 &&
                stateManager.State.playerARackWins == 0 &&
                stateManager.State.playerBRackWins == 0)
            {
                ResetAllIdleTimeouts();
            }

            if (stateManager != null)
            {
                lastHandledPhase = stateManager.CurrentPhase;
                if (IsTimedTurnPhase(stateManager.CurrentPhase))
                {
                    StartShotTimer();
                }
            }
        }

        private void HandleMatchWonCleanup(int winnerIndex)
        {
            HandleRackOrMatchEnded(RackOutcome.Continue);
        }

        /// <summary>
        /// Dọn trạng thái dở dang của ván cũ khi ván/trận kết thúc bất kể lý do (thắng, đầu hàng, mất kết nối):
        /// dừng đồng hồ bắn, dừng theo dõi bi, hủy chế độ đặt bi (ball-in-hand) để không ẩn cây cơ ở ván sau.
        /// </summary>
        private void HandleRackOrMatchEnded(RackOutcome outcome)
        {
            StopShotTimer();

            if (movementMonitor != null) movementMonitor.ResetToResting();
            if (eventCollector != null) eventCollector.StopTracking();
            if (ballInHandController != null) ballInHandController.CancelBallInHand();
        }

        /// <summary>Cú đánh vừa được đánh giá có phải cú khai cuộc (tính trước khi turnSequence tăng) — Master gửi kèm cho Client.</summary>
        public bool LastShotWasBreak { get; private set; }

        private void Update()
        {
            if (isTimerRunning && stateManager != null && IsTimedTurnPhase(stateManager.CurrentPhase))
            {
                // Không trừ thời gian đồng hồ trận đấu khi đang chạy Đua Bi (Lag), Rút Bài hoặc Pha Đặt Tuyệt Kỹ (6s/15s)
                if (LagForBreakController.IsRunning || Skills.SkillMatchController.IsGameplayInputLocked)
                    return;

                remainingShotTime -= Time.deltaTime;
                OnShotTimerTick?.Invoke(Mathf.Max(0f, remainingShotTime), totalShotTime);

                if (remainingShotTime <= 0f)
                {
                    HandleShotClockExpired();
                }
            }
        }

        private void HandlePhaseChanged(MatchPhase phase)
        {
            bool isSameTurnPlacementConfirm =
                (lastHandledPhase == MatchPhase.BreakSetup || lastHandledPhase == MatchPhase.BallInHand) &&
                phase == MatchPhase.Aiming &&
                isTimerRunning &&
                remainingShotTime > 0f;
            lastHandledPhase = phase;

            if (IsTimedTurnPhase(phase))
            {
                EightBallPocketPredictor.ClearPrediction();
                if (cachedCameraDirector == null) cachedCameraDirector = FindObjectOfType<Camera.CameraDirector>();
                if (cachedCameraDirector != null)
                {
                    cachedCameraDirector.ClearPocketCameraLock();
                }

                if (isSameTurnPlacementConfirm)
                {
                    OnShotTimerTick?.Invoke(Mathf.Max(0f, remainingShotTime), totalShotTime);
                }
                else
                {
                    StartShotTimer();
                }
            }
            else
            {
                StopShotTimer();
            }
        }

        public void StartShotTimer()
        {
            if (stateManager == null || stateManager.State == null) return;

            int timerSec = (int)stateManager.State.settings.shotTimer;
            if (timerSec > 0)
            {
                totalShotTime = timerSec;
                remainingShotTime = timerSec;
                isTimerRunning = true;
                OnShotTimerTick?.Invoke(remainingShotTime, totalShotTime);
            }
            else
            {
                isTimerRunning = false;
                remainingShotTime = 0f;
                totalShotTime = 0f;
            }
        }

        /// <summary>
        /// Khôi phục đồng hồ lượt đang tạm dừng (ví dụ sau khi hủy/hoàn tất đặt kỹ năng trong lượt)
        /// hoặc khởi động mới hoàn toàn (sau khi hết pha bày bẫy 6s cuối lượt).
        /// </summary>
        public void ResumeOrStartShotTimer(bool resetToFull = false)
        {
            if (stateManager == null || stateManager.State == null) return;
            if (!IsTimedTurnPhase(stateManager.CurrentPhase)) return;

            int timerSec = (int)stateManager.State.settings.shotTimer;
            if (timerSec <= 0)
            {
                StopShotTimer();
                return;
            }

            if (resetToFull || totalShotTime <= 0f || remainingShotTime <= 0.05f)
            {
                StartShotTimer();
            }
            else
            {
                isTimerRunning = true;
                OnShotTimerTick?.Invoke(Mathf.Max(0f, remainingShotTime), totalShotTime);
            }
        }

        public void StopShotTimer()
        {
            isTimerRunning = false;
            if (Audio.AudioManager.Instance != null)
            {
                Audio.AudioManager.Instance.StopTimerTick();
            }
        }

        /// <summary>Trừ thời gian trễ mạng khỏi đồng hồ đang chạy (không bao giờ xuống dưới 1s để tránh hết giờ ngay).</summary>
        public void CompensateShotTimer(float elapsedSeconds)
        {
            if (!isTimerRunning || elapsedSeconds <= 0f) return;
            remainingShotTime = Mathf.Max(1f, remainingShotTime - elapsedSeconds);
            OnShotTimerTick?.Invoke(remainingShotTime, totalShotTime);
        }

        private void HandleShotClockExpired()
        {
            // Trong trận Online: Client không tự ý quyết định hết giờ đánh để tránh lệch pha do ping/fps
            if (networkMatchManager != null && networkMatchManager.IsOnlineMatch && !networkMatchManager.IsMaster)
            {
                StopShotTimer();
                return;
            }

            StopShotTimer();

            // Nếu hết giờ ngay trong lúc đang đặt bi cái (Ball-in-Hand hoặc đặt bi vùng Bếp), hủy chế độ đặt bi để khôi phục vật lý bi cái trên bàn
            if (ballInHandController != null)
            {
                ballInHandController.SetBreakPlacementVisuals(false);
                if (ballInHandController.IsActive)
                {
                    ballInHandController.CancelBallInHand();
                }
            }

            int expiredPlayer = stateManager != null ? stateManager.CurrentPlayerIndex : 0;
            LastAfkForfeitWinner = -1;

            if (!hasActedInCurrentTurn && expiredPlayer >= 0 && expiredPlayer < 2)
            {
                consecutiveIdleTimeouts[expiredPlayer]++;
                LastExpiredTimeoutStreak = consecutiveIdleTimeouts[expiredPlayer];
            }
            else
            {
                if (expiredPlayer >= 0 && expiredPlayer < 2)
                {
                    consecutiveIdleTimeouts[expiredPlayer] = 0;
                }
                LastExpiredTimeoutStreak = 0;
            }

            hasActedInCurrentTurn = false;

            ShotResult timeoutResult = new ShotResult
            {
                foul = FoulType.ShotClockExpired
            };
            LastShotResult = timeoutResult;
            LastShotWasBreak = (stateManager.State.turnSequence == 0);

            // Nếu không thao tác gì cả mà để bộ đếm ngược của trận đấu hết giờ 2 lần liên tiếp -> xử thua toàn trận ngay lập tức!
            if (LastExpiredTimeoutStreak >= 2)
            {
                int winnerIndex = (expiredPlayer == 0) ? 1 : 0;
                LastAfkForfeitWinner = winnerIndex;
                Debug.LogWarning($"[TurnManager] Player {expiredPlayer} không thao tác và để hết giờ 2 lần liên tiếp (2/2)! Xử thua toàn trận ngay lập tức -> Player {winnerIndex} thắng!");

                OnShotClockExpired?.Invoke();
                OnShotEvaluated?.Invoke(timeoutResult);

                stateManager.RecordMatchWon(winnerIndex);

                if (networkMatchManager != null && networkMatchManager.IsOnlineMatch && networkMatchManager.IsMaster)
                {
                    networkMatchManager.BroadcastTurnOutcome(timeoutResult);
                }
                return;
            }

            Debug.LogWarning($"[TurnManager] Hết giờ đánh (Shot Clock Expired, IdleStreak={LastExpiredTimeoutStreak}/2)! Chuyển lượt và đối thủ nhận Ball-in-Hand.");

            OnShotClockExpired?.Invoke();
            OnShotEvaluated?.Invoke(timeoutResult);

            stateManager.State.SwitchTurn();
            OnTurnChanged?.Invoke(stateManager.CurrentPlayerIndex);
            stateManager.SetPhase(MatchPhase.BallInHand);
            lastHandledPhase = MatchPhase.BallInHand;

            // Đảm bảo đồng hồ lượt mới luôn khởi chạy ngay cả khi lượt trước cũng đang ở BallInHand (SetPhase không phát lại OnPhaseChanged)
            if (!Skills.SkillMatchController.IsGameplayInputLocked)
            {
                StartShotTimer();
            }

            if (ballInHandController != null)
            {
                ballInHandController.EnterBallInHand(false);
            }

            // Master Client trong trận Online: Broadcast kết quả hết giờ và snapshot tọa độ bi cho Client
            if (networkMatchManager != null && networkMatchManager.IsOnlineMatch && networkMatchManager.IsMaster)
            {
                networkMatchManager.BroadcastTurnOutcome(timeoutResult);
            }
        }

        private void HandleShotExecuted(ShotCommand command)
        {
            if (stateManager != null)
            {
                NotifyPlayerInputActivity(stateManager.CurrentPlayerIndex);
            }
            StopShotTimer();
            lastExecutedCommand = command;

            if (eventCollector != null)
            {
                eventCollector.StartTracking();
            }

            if (stateManager != null)
            {
                stateManager.SetPhase(MatchPhase.ShotInProgress);
            }
        }

        private void HandleAllBallsSettled()
        {
            if (stateManager == null || ruleEngine == null || eventCollector == null)
                return;

            // Ván/trận đã kết thúc (ví dụ đầu hàng lúc bi đang lăn): bỏ qua kết quả cú đánh cũ
            if (stateManager.CurrentPhase == MatchPhase.RackResult || stateManager.CurrentPhase == MatchPhase.MatchResult)
                return;

            eventCollector.StopTracking();

            // Client trong trận Online: dừng tracking và đợi snapshot authoritative từ Master Client (Rule 119/120)
            if (networkMatchManager != null && networkMatchManager.IsOnlineMatch && !networkMatchManager.IsMaster)
            {
                Debug.Log("[TurnManager] [Client] Toàn bộ bi đã dừng. Đang đợi kết quả authoritative từ Master Client...");
                return;
            }

            stateManager.SetPhase(MatchPhase.ResolveShot);

            // 1. Đánh giá cú đánh qua Wpa8BallRuleEngine độc lập
            ShotResult rawResult = eventCollector.BuildShotResult();
            ShotResult finalResult = ruleEngine.EvaluateShot(lastExecutedCommand, rawResult, stateManager.State, ballManager);
            // Chế độ Tuyệt Kỹ (ví dụ Khiên Miễn Phạt) có thể điều chỉnh kết quả cú đánh trước khi áp dụng
            if (ShotResultFilter != null)
            {
                try { finalResult = ShotResultFilter(finalResult) ?? finalResult; }
                catch (Exception e) { Debug.LogException(e); }
            }
            LastShotResult = finalResult;
            LastShotWasBreak = (stateManager.State.turnSequence == 0);

            OnShotEvaluated?.Invoke(finalResult);

            // 2. Chuyển trạng thái trận đấu dựa trên kết quả luật
            ResolveShotOutcome(finalResult);

            // 3. Nếu là Master Client trong trận Online: Broadcast kết quả và snapshot cho Client (Rule 120)
            if (networkMatchManager != null && networkMatchManager.IsOnlineMatch && networkMatchManager.IsMaster)
            {
                networkMatchManager.BroadcastTurnOutcome(finalResult);
            }
        }

        private void ResolveShotOutcome(ShotResult result)
        {
            bool isBreakShot = (stateManager.State.turnSequence == 0);

            // Trường hợp 1: Rack kết thúc (thắng hoặc thua qua bi 8)
            // Âm thanh thắng/thua ván hoặc thắng/thua cả trận sẽ do GameplayHUD (FoulPopupUI / StatsPanelUI) phát đúng theo phe của người chơi tại máy này
            if (result.rackEnded)
            {
                int winnerIndex = (result.outcome == RackOutcome.PlayerAWins) ? 0 : 1;
                stateManager.RecordRackWin(winnerIndex);
                return;
            }

            // Trường hợp 2: Phạm lỗi (Foul)
            // Âm thanh báo lỗi sẽ được phát thông qua FoulPopupUI khi hiển thị banner lỗi để tránh phát trùng 2 lần
            if (result.HasFoul)
            {
                Debug.Log($"[TurnManager] Phát hiện lỗi: {result.foul}! Đổi lượt và cấp Ball-in-Hand cho đối thủ.");

                hasActedInCurrentTurn = false;
                stateManager.State.SwitchTurn();
                OnTurnChanged?.Invoke(stateManager.CurrentPlayerIndex);

                stateManager.SetPhase(MatchPhase.BallInHand);
                lastHandledPhase = MatchPhase.BallInHand;
                if (!Skills.SkillMatchController.IsGameplayInputLocked)
                {
                    StartShotTimer();
                }

                if (ballInHandController != null)
                {
                    // Mọi lỗi phạm phải (kể cả rơi bi cái hoặc lỗi khai cuộc) đều cấp quyền đặt bi tự do toàn bàn cho đối thủ
                    ballInHandController.EnterBallInHand(false);
                }
                return;
            }

            // Trường hợp 3: Không có lỗi
            if (result.calledShotMade && !lastExecutedCommand.calledSafety)
            {
                // Gọi trúng bi và vào đúng lỗ (hoặc cú khai cuộc ăn bi hợp lệ) -> Giữ lượt, đánh tiếp
                Debug.Log("[TurnManager] Cú đánh thành công! Người chơi tiếp tục lượt.");
                hasActedInCurrentTurn = false;
                stateManager.State.IncrementTurnSequence();
                stateManager.SetPhase(MatchPhase.Aiming);
                lastHandledPhase = MatchPhase.Aiming;
                if (!Skills.SkillMatchController.IsGameplayInputLocked)
                {
                    StartShotTimer();
                }
            }
            else
            {
                // Không đưa được called ball vào lỗ hoặc gọi Safety -> Đổi lượt bình thường (không có foul)
                Debug.Log("[TurnManager] Hết lượt đánh. Đổi lượt cho đối thủ.");
                hasActedInCurrentTurn = false;
                stateManager.State.SwitchTurn();
                OnTurnChanged?.Invoke(stateManager.CurrentPlayerIndex);
                stateManager.SetPhase(MatchPhase.Aiming);
                lastHandledPhase = MatchPhase.Aiming;
                if (!Skills.SkillMatchController.IsGameplayInputLocked)
                {
                    StartShotTimer();
                }
            }
        }

        private void HandleBallInHandConfirmed(Vector3 pos)
        {
            if (stateManager != null)
            {
                NotifyPlayerInputActivity(stateManager.CurrentPlayerIndex);
                stateManager.SetPhase(MatchPhase.Aiming);
            }
        }
    }
}
